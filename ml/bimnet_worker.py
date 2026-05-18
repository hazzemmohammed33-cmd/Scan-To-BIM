"""
BIM-Net++ FastAPI sidecar (T1 infrastructure).

Startup (from repository root, with `ml` importable):

    conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000

Or with explicit module path:

    conda run -n scan2bim uvicorn ml.bimnet_worker:app --host 127.0.0.1 --port 8000
"""

from __future__ import annotations

import hashlib
import logging
import os
from contextlib import asynccontextmanager
from pathlib import Path
from typing import Any, Optional

import torch
import torch.nn as nn
import torch.nn.functional as F
from fastapi import FastAPI, HTTPException, Response
from pydantic import BaseModel, Field, field_validator

from .bimnet_model import BIMNet

logger = logging.getLogger("bimnet_worker")

WEIGHTS_REL = Path("weights") / "bim_net_plus_plus_weights.pth"
SHA256SUMS_REL = Path("weights") / "SHA256SUMS"
# Default when checkpoint does not expose ``out.proj.weight`` (HePIC / docs use 8).
DEFAULT_NUM_CLASSES = 8

_model: Optional[nn.Module] = None
_device: torch.device = torch.device("cpu")
_class_names: dict[str, str] = {
    "0": "wall",
    "1": "floor",
    "2": "roof",
    "3": "door",
    "4": "window",
    "5": "beam",
    "6": "column",
    "7": "stair",
}


def _weights_path() -> Path:
    override = os.environ.get("BIMNET_WEIGHTS_PATH")
    if override:
        return Path(override).expanduser().resolve()
    return Path(__file__).resolve().parent / WEIGHTS_REL


def _sha256sums_path() -> Path:
    return Path(__file__).resolve().parent / SHA256SUMS_REL


def _read_expected_digest(weights_path: Path) -> Optional[str]:
    override_digest = os.environ.get("BIMNET_WEIGHTS_SHA256")
    if override_digest:
        return override_digest.strip().lower()

    if os.environ.get("BIMNET_WEIGHTS_PATH"):
        logger.warning(
            "BIMNET_WEIGHTS_PATH override is set for %s; continuing without SHA-256 validation. "
            "Set BIMNET_WEIGHTS_SHA256 to enforce checksum validation.",
            weights_path,
        )
        return None

    sums_path = _sha256sums_path()
    if not sums_path.is_file():
        logger.warning("Checksum metadata missing at %s; continuing without SHA-256 validation.", sums_path)
        return None

    expected_names = {
        weights_path.name,
        WEIGHTS_REL.as_posix(),
        str(WEIGHTS_REL).replace("\\", "/"),
    }
    for raw_line in sums_path.read_text(encoding="utf-8").splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split(maxsplit=1)
        if len(parts) != 2:
            continue
        digest, filename = parts
        filename = filename.lstrip("*").replace("\\", "/")
        if filename in expected_names:
            return digest.lower()

    logger.error("Checksum metadata at %s has no entry for %s.", sums_path, weights_path.name)
    return ""


def _verify_weights_checksum(weights_path: Path) -> bool:
    expected = _read_expected_digest(weights_path)
    if expected is None:
        return True
    if not expected:
        return False

    sha256 = hashlib.sha256()
    with weights_path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            sha256.update(chunk)
    actual = sha256.hexdigest()
    if actual != expected:
        logger.error(
            "SHA-256 mismatch for %s: expected %s, got %s.",
            weights_path,
            expected,
            actual,
        )
        return False

    logger.info("Verified SHA-256 for %s.", weights_path)
    return True


def _strip_dataparallel_prefix(state: dict[str, Any]) -> dict[str, torch.Tensor]:
    out: dict[str, torch.Tensor] = {}
    for k, v in state.items():
        if not isinstance(v, torch.Tensor):
            continue
        nk = k[7:] if k.startswith("module.") else k
        out[nk] = v
    return out


def _infer_num_classes(state: dict[str, torch.Tensor]) -> int:
    for key in ("out.proj.weight",):
        if key in state:
            return int(state[key].shape[0])
    for k, v in state.items():
        if k.endswith("out.proj.weight"):
            return int(v.shape[0])
    return DEFAULT_NUM_CLASSES


def _class_names_for(num_classes: int) -> dict[str, str]:
    if num_classes == 13:
        return {
            "0": "ceiling",
            "1": "floor",
            "2": "wall",
            "3": "beam",
            "4": "column",
            "5": "window",
            "6": "door",
            "7": "table",
            "8": "chair",
            "9": "sofa",
            "10": "bookcase",
            "11": "board",
            "12": "clutter",
        }

    return {
        "0": "wall",
        "1": "floor",
        "2": "roof",
        "3": "door",
        "4": "window",
        "5": "beam",
        "6": "column",
        "7": "stair",
    }


def _infer_channel_variant(state: dict[str, torch.Tensor]) -> str:
    conv2 = state.get("conv2.proj.weight")
    conv3 = state.get("conv3.proj.weight")
    if conv2 is not None and conv3 is not None:
        if int(conv2.shape[0]) == 16 and int(conv3.shape[0]) == 32:
            return "s3dis"
    return "default"


def _unwrap_checkpoint(raw: Any) -> tuple[Optional[dict[str, torch.Tensor]], Optional[nn.Module]]:
    """Return (state_dict, full_module) if the file contained a saved ``nn.Module``."""
    if isinstance(raw, nn.Module):
        return None, raw
    if isinstance(raw, dict):
        if "state_dict" in raw and isinstance(raw["state_dict"], dict):
            inner = raw["state_dict"]
            if isinstance(inner, dict):
                return _strip_dataparallel_prefix(
                    {k: v for k, v in inner.items() if isinstance(v, torch.Tensor)}
                ), None
        if "model" in raw and isinstance(raw["model"], nn.Module):
            return None, raw["model"]
        flat = {k: v for k, v in raw.items() if isinstance(v, torch.Tensor)}
        if flat:
            return _strip_dataparallel_prefix(flat), None
    return None, None


def _verify_forward(net: nn.Module, device: torch.device) -> bool:
    """Ensure the network accepts 96³ occupancy and returns dense class logits."""
    try:
        x = torch.zeros(1, 1, 96, 96, 96, device=device, dtype=torch.float32)
        with torch.no_grad():
            y = net(x)
        if not isinstance(y, torch.Tensor) or y.dim() != 5:
            logger.error("Model forward must return a 5D tensor (B,C,D,H,W); got %r", type(y))
            return False
        if y.shape[0] != 1 or y.shape[2:] != (96, 96, 96):
            logger.error(
                "Unexpected dense output shape %s (expected spatial 96³).",
                tuple(y.shape),
            )
            return False
        return True
    except Exception as ex:
        logger.exception("Forward sanity check failed: %s", ex)
        return False


def _load_model() -> Optional[nn.Module]:
    global _class_names
    path = _weights_path()
    if not path.is_file():
        logger.warning("Weights file missing at %s — /predict_bimnet will return 503.", path)
        return None

    if not _verify_weights_checksum(path):
        logger.error("Weights checksum validation failed; refusing to serve inference.")
        return None

    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    try:
        raw: Any = torch.load(path, map_location=device, weights_only=False)
    except Exception as ex:
        logger.exception("Failed to torch.load weights from %s: %s", path, ex)
        return None

    state, embedded = _unwrap_checkpoint(raw)

    if embedded is not None:
        net = embedded.to(device)
        net.eval()
        if _verify_forward(net, device):
            logger.info("Loaded BIM-Net checkpoint (embedded nn.Module) from %s on %s", path, device)
            return net
        logger.error("Embedded module failed forward sanity check.")
        return None

    if state is None or not state:
        logger.error("Checkpoint at %s did not contain a tensor state_dict.", path)
        return None

    num_classes = _infer_num_classes(state)
    channel_variant = _infer_channel_variant(state)
    _class_names = _class_names_for(num_classes)
    net = BIMNet(num_classes=num_classes, channel_variant=channel_variant)
    try:
        net.load_state_dict(state, strict=True)
    except RuntimeError as ex:
        logger.warning("strict=True load failed (%s); retrying strict=False.", ex)
        incompatible = net.load_state_dict(state, strict=False)
        if incompatible.missing_keys:
            logger.warning("Missing keys after load: %s", incompatible.missing_keys[:10])
        if incompatible.unexpected_keys:
            logger.warning("Unexpected keys after load: %s", incompatible.unexpected_keys[:10])

    net.eval()
    net.to(device)
    if not _verify_forward(net, device):
        logger.error("Loaded weights but BIMNet forward check failed — refusing to serve inference.")
        return None

    logger.info(
        "Loaded BIM-Net weights from %s on %s (num_classes=%d).",
        path,
        device,
        num_classes,
    )
    logger.info("BIM-Net channel variant: %s.", channel_variant)
    return net


def _segment_logits_from_dense(
    logits: torch.Tensor, occupancy: torch.Tensor
) -> tuple[torch.Tensor, torch.Tensor]:
    """
    Reduce per-voxel logits (B,C,D,H,W) to one logit vector per batch item using
    occupancy-weighted spatial averaging (segment / crop classification).
    """
    if logits.dim() != 5:
        raise ValueError("logits must be 5D (B,C,D,H,W)")
    occ = (occupancy > 0.5).to(dtype=logits.dtype)
    if occ.shape[1] != 1:
        occ = occ[:, :1, ...]
    weighted = logits * occ
    denom = occ.sum(dim=(2, 3, 4)).clamp(min=1e-6)
    pooled = weighted.sum(dim=(2, 3, 4)) / denom
    probs = F.softmax(pooled, dim=1)
    conf, pred = torch.max(probs, dim=1)
    return conf, pred


@asynccontextmanager
async def lifespan(app: FastAPI):
    global _model, _device
    _device = torch.device("cuda" if torch.cuda.is_available() else "cpu")
    _model = _load_model()
    yield
    _model = None


app = FastAPI(title="BIM-Net++ sidecar", lifespan=lifespan)


@app.get("/health")
def health(response: Response) -> dict[str, str]:
    """Readiness: succeeds only when official weights are loaded and forward-tested."""
    if _model is None:
        response.status_code = 503
        return {
            "status": "not_ready",
            "detail": f"BIM-Net weights not loaded. Expected: {_weights_path()}",
        }
    return {"status": "ok"}


@app.get("/ready")
def ready(response: Response) -> dict[str, str]:
    """Compatibility alias for readiness checks."""
    return health(response)


class PredictBimNetRequest(BaseModel):
    segment_id: int = Field(..., description="Segment identifier from the C# pipeline.")
    voxel_grid: list[list[list[bool]]] = Field(
        ...,
        description="96×96×96 occupancy / boolean voxel grid.",
    )

    @field_validator("voxel_grid")
    @classmethod
    def grid_is_96_cube(cls, v: list[list[list[bool]]]) -> list[list[list[bool]]]:
        if len(v) != 96:
            raise ValueError("voxel_grid must have outer length 96.")
        for i, plane in enumerate(v):
            if len(plane) != 96:
                raise ValueError(f"voxel_grid plane {i} must have length 96.")
            for j, row in enumerate(plane):
                if len(row) != 96:
                    raise ValueError(f"voxel_grid row [{i}][{j}] must have length 96.")
        return v


class DenseOrigin(BaseModel):
    x: float
    y: float
    z: float


class PredictDenseBimNetRequest(BaseModel):
    schema_version: str = Field("1.0", description="Dense endpoint contract version.")
    block_id: str = Field(..., description="Stable block identifier from the C# pipeline.")
    voxel_size_m: float = Field(..., gt=0, description="Physical voxel size in metres.")
    origin_world: DenseOrigin = Field(..., description="Minimum world coordinate of the block.")
    voxel_grid: list[list[list[bool]]] = Field(
        ...,
        description="96×96×96 occupancy / boolean voxel grid.",
    )

    @field_validator("schema_version")
    @classmethod
    def schema_version_is_supported(cls, v: str) -> str:
        if v != "1.0":
            raise ValueError("schema_version must be '1.0'.")
        return v

    @field_validator("voxel_size_m")
    @classmethod
    def voxel_size_is_2cm(cls, v: float) -> float:
        if abs(v - 0.02) > 1e-6:
            raise ValueError("voxel_size_m must be 0.02 for the current dense contract.")
        return v

    @field_validator("voxel_grid")
    @classmethod
    def dense_grid_is_96_cube(cls, v: list[list[list[bool]]]) -> list[list[list[bool]]]:
        if len(v) != 96:
            raise ValueError("voxel_grid must have outer length 96.")
        for i, plane in enumerate(v):
            if len(plane) != 96:
                raise ValueError(f"voxel_grid plane {i} must have length 96.")
            for j, row in enumerate(plane):
                if len(row) != 96:
                    raise ValueError(f"voxel_grid row [{i}][{j}] must have length 96.")
        return v


@app.post("/predict_bimnet")
def predict_bimnet(body: PredictBimNetRequest) -> dict[str, Any]:
    if _model is None:
        raise HTTPException(
            status_code=503,
            detail="BIM-Net++ model is not loaded (missing or invalid weights). "
            f"Expected file: {_weights_path()}",
        )

    try:
        t = torch.tensor(body.voxel_grid, dtype=torch.float32, device=_device)
        if t.shape != (96, 96, 96):
            raise HTTPException(status_code=422, detail="voxel_grid must be exactly 96×96×96.")
        x = t.unsqueeze(0).unsqueeze(0)
    except HTTPException:
        raise
    except Exception as ex:
        raise HTTPException(status_code=422, detail=f"Invalid voxel_grid tensor: {ex}") from ex

    with torch.no_grad():
        logits = _model(x)
        if logits.dim() == 2:
            # Saved full model that already exposes segment-level logits (B, C).
            probs = F.softmax(logits, dim=1)
            conf, pred = torch.max(probs, dim=1)
        elif logits.dim() == 5:
            conf, pred = _segment_logits_from_dense(logits, x)
        else:
            raise HTTPException(
                status_code=500,
                detail=f"Unsupported model output rank {logits.dim()} for BIM-Net sidecar.",
            )

    return {
        "segment_id": body.segment_id,
        "labels": [int(pred.item())],
        "confidences": [float(conf.item())],
    }


@app.post("/predict_bimnet_dense")
def predict_bimnet_dense(body: PredictDenseBimNetRequest) -> dict[str, Any]:
    if _model is None:
        raise HTTPException(
            status_code=503,
            detail="BIM-Net++ model is not loaded (missing or invalid weights). "
            f"Expected file: {_weights_path()}",
        )

    try:
        t = torch.tensor(body.voxel_grid, dtype=torch.float32, device=_device)
        if t.shape != (96, 96, 96):
            raise HTTPException(status_code=422, detail="voxel_grid must be exactly 96×96×96.")
        x = t.unsqueeze(0).unsqueeze(0)
    except HTTPException:
        raise
    except Exception as ex:
        raise HTTPException(status_code=422, detail=f"Invalid voxel_grid tensor: {ex}") from ex

    with torch.no_grad():
        logits = _model(x)
        if logits.dim() != 5:
            raise HTTPException(
                status_code=500,
                detail=f"Dense endpoint requires 5D model output (B,C,D,H,W); got rank {logits.dim()}.",
            )
        if tuple(logits.shape[2:]) != (96, 96, 96):
            raise HTTPException(
                status_code=500,
                detail=f"Dense endpoint expected spatial output 96×96×96; got {tuple(logits.shape[2:])}.",
            )

        probs = F.softmax(logits, dim=1)
        conf, pred = torch.max(probs, dim=1)

    return {
        "schema_version": "1.0",
        "block_id": body.block_id,
        "labels": pred.squeeze(0).to(dtype=torch.int64).cpu().tolist(),
        "confidences": conf.squeeze(0).to(dtype=torch.float32).cpu().tolist(),
        "class_names": _class_names,
    }
