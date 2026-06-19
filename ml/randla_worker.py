"""
Local RandLA worker.

This worker validates the configured TensorFlow checkpoint bundle and exposes the
scene-level request/response contract expected by the C# pipeline. The validated
learned path is `custom_tf1_xyzrgb_bridge`, while `experimental_geometry_bridge`
remains available as an explicit geometry-based fallback backend.
"""

from __future__ import annotations

import csv
import json
import math
import os
import shutil
import subprocess
import sys

import numpy as np
from contextlib import asynccontextmanager
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Dict, List, Optional, Set, Tuple

from fastapi import FastAPI, HTTPException, Response
from pydantic import BaseModel, Field


CHECKPOINT_ROOT_ENV = "RANDLA_CHECKPOINT_ROOT"
CHECKPOINT_AREA_ENV = "RANDLA_CHECKPOINT_AREA"
CHECKPOINT_SNAPSHOT_ENV = "RANDLA_CHECKPOINT_SNAPSHOT"
LABEL_SPACE_ENV = "RANDLA_LABEL_SPACE"
MAX_POINTS_ENV = "RANDLA_MAX_POINTS_PER_PASS"
BACKEND_ENV = "RANDLA_BACKEND"
TF1_CONDA_EXE_ENV = "RANDLA_TF1_CONDA_EXE"
TF1_ENV_NAME_ENV = "RANDLA_TF1_ENV_NAME"
MULTIBLOCK_COVERAGE_TARGET_ENV = "RANDLA_MULTIBLOCK_COVERAGE_TARGET"
MULTIBLOCK_MAX_BLOCKS_ENV = "RANDLA_MULTIBLOCK_MAX_BLOCKS"
MULTIBLOCK_CENTER_VOXEL_SIZE_ENV = "RANDLA_MULTIBLOCK_CENTER_VOXEL_SIZE"
MULTIBLOCK_MIN_NEW_POINTS_ENV = "RANDLA_MULTIBLOCK_MIN_NEW_POINTS"
MULTIBLOCK_PROFILE_ENV = "RANDLA_MULTIBLOCK_PROFILE"

DEFAULT_CHECKPOINT_ROOT = Path("Trained Model") / "RandLA-Net"
DEFAULT_CHECKPOINT_AREA = "Area_1"
DEFAULT_LABEL_SPACE = "s3dis13"
DEFAULT_MAX_POINTS_PER_PASS = 120000
DEFAULT_BACKEND = "experimental_geometry_bridge"
DEFAULT_TF1_CONDA_EXE = Path("conda")
DEFAULT_TF1_ENV_NAME = "randla-tf1"
DEFAULT_MULTIBLOCK_PROFILE = "balanced"


@dataclass(frozen=True)
class CheckpointBundle:
    root: Path
    area: str
    snapshot: str
    manifest_path: Path
    meta_path: Path
    index_path: Path
    data_paths: Tuple[Path, ...]


class PredictRandLaRequest(BaseModel):
    scene_dir: str = Field(...)
    scene_xyz_path: str = Field(...)
    scene_metadata_path: str = Field(...)
    scene_rgb_path: Optional[str] = Field(default=None)
    label_space: Optional[str] = Field(default=None)
    max_points_per_pass: Optional[int] = Field(default=None)
    checkpoint_area: Optional[str] = Field(default=None)


_checkpoint_bundle: Optional[CheckpointBundle] = None
_health_detail: str = ""


def _env_path(name: str, default: Path) -> Path:
    raw = os.environ.get(name)
    return Path(raw).expanduser() if raw else default


def _env_text(name: str, default: str) -> str:
    raw = os.environ.get(name)
    return raw.strip() if raw and raw.strip() else default


def _env_int(name: str, default: int) -> int:
    raw = os.environ.get(name)
    if not raw:
        return default
    try:
        value = int(raw)
    except ValueError as exc:
        raise RuntimeError(f"{name} must be an integer.") from exc
    if value <= 0:
        raise RuntimeError(f"{name} must be greater than 0.")
    return value


def _env_float(name: str, default: float) -> float:
    raw = os.environ.get(name)
    if not raw:
        return default
    try:
        value = float(raw)
    except ValueError as exc:
        raise RuntimeError(f"{name} must be a float.") from exc
    if not math.isfinite(value) or value <= 0:
        raise RuntimeError(f"{name} must be a finite value greater than 0.")
    return value


def _env_optional_int(name: str) -> Optional[int]:
    raw = os.environ.get(name)
    if not raw:
        return None
    try:
        value = int(raw)
    except ValueError as exc:
        raise RuntimeError(f"{name} must be an integer.") from exc
    if value <= 0:
        raise RuntimeError(f"{name} must be greater than 0.")
    return value


def _env_optional_float(name: str) -> Optional[float]:
    raw = os.environ.get(name)
    if not raw:
        return None
    try:
        value = float(raw)
    except ValueError as exc:
        raise RuntimeError(f"{name} must be a float.") from exc
    if not math.isfinite(value) or value <= 0:
        raise RuntimeError(f"{name} must be a finite value greater than 0.")
    return value


def _normalize_area_name(value: str) -> str:
    return "".join(ch.lower() for ch in value if ch.isalnum())


def _selected_backend() -> str:
    backend = _env_text(BACKEND_ENV, DEFAULT_BACKEND)
    allowed = {"experimental_geometry_bridge", "custom_tf1_xyzrgb_bridge"}
    if backend not in allowed:
        raise RuntimeError(f"{BACKEND_ENV} must be one of: {', '.join(sorted(allowed))}.")
    return backend


def _selected_multiblock_profile() -> str:
    profile = _env_text(MULTIBLOCK_PROFILE_ENV, DEFAULT_MULTIBLOCK_PROFILE)
    allowed = {"fast", "balanced", "deep"}
    if profile not in allowed:
        raise RuntimeError(f"{MULTIBLOCK_PROFILE_ENV} must be one of: {', '.join(sorted(allowed))}.")
    return profile


def _parse_manifest(manifest_path: Path) -> str:
    if not manifest_path.is_file():
        raise RuntimeError(f"Checkpoint manifest missing: {manifest_path}")

    snapshot = ""
    for line in manifest_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line.startswith("model_checkpoint_path:"):
            _, _, value = line.partition(":")
            snapshot = value.strip().strip('"')
            break

    if not snapshot:
        raise RuntimeError(f"Checkpoint manifest did not declare model_checkpoint_path: {manifest_path}")

    return snapshot


def _resolve_checkpoint_root_dir(root: Path) -> Path:
    if root.is_dir():
        return root

    fallback = _repo_root() / "RandLA Checkpoints"
    if fallback.is_dir():
        return fallback

    return root


def _resolve_checkpoint_area_dir(root: Path, area: str) -> tuple[str, Path]:
    area_dir = (root / area).resolve()
    if area_dir.is_dir():
        return area, area_dir

    normalized = _normalize_area_name(area)
    for child in root.iterdir() if root.is_dir() else []:
        if child.is_dir() and _normalize_area_name(child.name) == normalized:
            return child.name, child.resolve()

    return area, area_dir


def _resolve_checkpoint_bundle() -> CheckpointBundle:
    root = _resolve_checkpoint_root_dir(_env_path(CHECKPOINT_ROOT_ENV, DEFAULT_CHECKPOINT_ROOT).resolve())
    area = _env_text(CHECKPOINT_AREA_ENV, DEFAULT_CHECKPOINT_AREA)
    area, area_dir = _resolve_checkpoint_area_dir(root, area)
    manifest_path = area_dir / "checkpoint"

    if not area_dir.is_dir():
        raise RuntimeError(f"Checkpoint area directory not found: {area_dir}")

    snapshot = _env_text(CHECKPOINT_SNAPSHOT_ENV, "")
    if not snapshot:
        snapshot = _parse_manifest(manifest_path)

    meta_path = area_dir / f"{snapshot}.meta"
    index_path = area_dir / f"{snapshot}.index"
    data_paths = tuple(sorted(area_dir.glob(f"{snapshot}.data-*")))

    missing: List[str] = []
    if not manifest_path.is_file():
        missing.append("checkpoint")
    if not meta_path.is_file():
        missing.append(meta_path.name)
    if not index_path.is_file():
        missing.append(index_path.name)
    if not data_paths:
        missing.append(f"{snapshot}.data-*")

    if missing:
        raise RuntimeError(f"Incomplete TensorFlow checkpoint bundle under {area_dir}: missing {', '.join(missing)}")

    return CheckpointBundle(
        root=root,
        area=area,
        snapshot=snapshot,
        manifest_path=manifest_path,
        meta_path=meta_path,
        index_path=index_path,
        data_paths=data_paths,
    )


def _initialize_worker_state() -> None:
    global _checkpoint_bundle, _health_detail
    try:
        _checkpoint_bundle = _resolve_checkpoint_bundle()
        backend = _selected_backend()
        if backend == "custom_tf1_xyzrgb_bridge":
            _health_detail = (
                "validated TensorFlow checkpoint bundle; custom TF1 XYZRGB bridge is selected and "
                "expects an RGB-backed scene bundle before request-time offline multi-block inference"
            )
        else:
            _health_detail = (
                "validated TensorFlow checkpoint bundle; the explicit fallback backend is "
                "experimental_geometry_bridge, which preserves the scene-level contract without learned TF1 inference"
            )
    except Exception as exc:
        _checkpoint_bundle = None
        _health_detail = str(exc)


@asynccontextmanager
async def lifespan(_: FastAPI):
    _initialize_worker_state()
    yield


app = FastAPI(title="RandLA worker", lifespan=lifespan)


@app.get("/health")
def health(response: Response) -> Dict[str, Any]:
    backend = _selected_backend()
    if _checkpoint_bundle is None:
        response.status_code = 503
        return {
            "status": "not_ready",
            "checkpoint_area": _env_text(CHECKPOINT_AREA_ENV, DEFAULT_CHECKPOINT_AREA),
            "checkpoint_snapshot": "",
            "checkpoint_format": "tensorflow_checkpoint",
            "rgb_supported": backend == "custom_tf1_xyzrgb_bridge",
            "backend": backend,
            "detail": _health_detail,
        }

    return {
        "status": "ok",
        "checkpoint_area": _checkpoint_bundle.area,
        "checkpoint_snapshot": _checkpoint_bundle.snapshot,
        "checkpoint_format": "tensorflow_checkpoint",
        "rgb_supported": backend == "custom_tf1_xyzrgb_bridge",
        "backend": backend,
        "detail": _health_detail,
    }


def _load_scene_points(scene_xyz_path: Path) -> List[Tuple[float, float, float]]:
    if not scene_xyz_path.is_file():
        raise HTTPException(status_code=422, detail=f"scene_xyz_path does not exist: {scene_xyz_path}")

    points: List[Tuple[float, float, float]] = []
    with scene_xyz_path.open("r", encoding="utf-8") as handle:
        for line_number, raw in enumerate(handle, start=1):
            line = raw.strip()
            if not line or line.startswith("#") or line.startswith("//"):
                continue
            parts = line.split()
            if len(parts) < 3:
                raise HTTPException(status_code=422, detail=f"Malformed XYZ row at line {line_number}.")
            try:
                x, y, z = (float(parts[0]), float(parts[1]), float(parts[2]))
            except ValueError as exc:
                raise HTTPException(status_code=422, detail=f"Invalid XYZ row at line {line_number}.") from exc
            points.append((x, y, z))
    return points


def _validate_metadata(scene_metadata_path: Path, expected_point_count: int) -> Dict[str, Any]:
    if not scene_metadata_path.is_file():
        raise HTTPException(status_code=422, detail=f"scene_metadata_path does not exist: {scene_metadata_path}")

    try:
        metadata = json.loads(scene_metadata_path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=422, detail=f"Invalid scene metadata JSON: {scene_metadata_path}") from exc

    point_count = metadata.get("point_count")
    if point_count != expected_point_count:
        raise HTTPException(
            status_code=422,
            detail=f"scene metadata point_count {point_count} did not match scene.xyz point count {expected_point_count}",
        )
    return metadata


def _load_scene_rgb_rows(scene_rgb_path: Path, expected_point_count: int) -> List[Tuple[int, int, int]]:
    if not scene_rgb_path.is_file():
        raise HTTPException(status_code=422, detail=f"scene_rgb_path does not exist: {scene_rgb_path}")

    rows: List[Optional[Tuple[int, int, int]]] = [None] * expected_point_count
    with scene_rgb_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames is not None:
            reader.fieldnames = [name.lstrip("\ufeff") for name in reader.fieldnames]
        required = {"point_index", "r", "g", "b"}
        if reader.fieldnames is None or not required.issubset(set(reader.fieldnames)):
            raise HTTPException(status_code=422, detail="scene_rgb_path must have header: point_index,r,g,b")

        seen: Set[int] = set()
        for line_number, row in enumerate(reader, start=2):
            try:
                point_index = int(str(row["point_index"]).strip())
                r = int(str(row["r"]).strip())
                g = int(str(row["g"]).strip())
                b = int(str(row["b"]).strip())
            except (TypeError, ValueError) as exc:
                raise HTTPException(status_code=422, detail=f"Invalid RGB CSV row at line {line_number}.") from exc

            if point_index < 0 or point_index >= expected_point_count:
                raise HTTPException(status_code=422, detail=f"scene_rgb point_index {point_index} is outside scene range.")
            if point_index in seen:
                raise HTTPException(status_code=422, detail=f"scene_rgb contains duplicate point_index {point_index}.")
            if min(r, g, b) < 0 or max(r, g, b) > 255:
                raise HTTPException(status_code=422, detail=f"scene_rgb row {point_index} has RGB values outside 0..255.")

            seen.add(point_index)
            rows[point_index] = (r, g, b)

    missing = [index for index, value in enumerate(rows) if value is None]
    if missing:
        raise HTTPException(status_code=422, detail=f"scene_rgb is missing {len(missing)} rows; first missing point_index={missing[0]}.")

    return [row for row in rows if row is not None]


def _repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def _custom_bridge_workdir(scene_dir: Path) -> Path:
    workdir = scene_dir / "_randla_custom_bridge"
    workdir.mkdir(parents=True, exist_ok=True)
    return workdir


def _write_bridge_room_txt(
    workdir: Path,
    points: List[Tuple[float, float, float]],
    rgb_rows: List[Tuple[int, int, int]],
) -> Path:
    room_txt_path = workdir / "scene_xyzrgb.txt"
    with room_txt_path.open("w", encoding="utf-8", newline="") as handle:
        for (x, y, z), (r, g, b) in zip(points, rgb_rows):
            handle.write(f"{x:.6f} {y:.6f} {z:.6f} {r:d} {g:d} {b:d}\n")
    return room_txt_path


def _load_json_file(path: Path) -> Dict[str, Any]:
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        raise HTTPException(status_code=500, detail=f"Generated JSON artifact was invalid: {path}") from exc


def _run_custom_tf1_xyzrgb_bridge(
    *,
    scene_dir: Path,
    room_txt_path: Path,
    label_space: str,
) -> Dict[str, Any]:
    if _checkpoint_bundle is None:
        raise HTTPException(status_code=503, detail=_health_detail or "checkpoint bundle is not ready")

    conda_exe = _env_path(TF1_CONDA_EXE_ENV, DEFAULT_TF1_CONDA_EXE)
    tf1_env = _env_text(TF1_ENV_NAME_ENV, DEFAULT_TF1_ENV_NAME)
    profile = _selected_multiblock_profile()
    coverage_target = _env_optional_float(MULTIBLOCK_COVERAGE_TARGET_ENV)
    max_blocks = _env_optional_int(MULTIBLOCK_MAX_BLOCKS_ENV)
    center_voxel_size = _env_optional_float(MULTIBLOCK_CENTER_VOXEL_SIZE_ENV)
    min_new_points = _env_optional_int(MULTIBLOCK_MIN_NEW_POINTS_ENV)
    workdir = _custom_bridge_workdir(scene_dir)

    checkpoint_path = _checkpoint_bundle.root / _checkpoint_bundle.area / _checkpoint_bundle.snapshot
    merged_phase4_outputs = workdir / "worker_multiblock_phase4_outputs.npz"
    run_summary_json = workdir / "worker_multiblock_run_summary.json"
    scene_prediction_json = workdir / "worker_scene_prediction.json"
    scene_summary_json = workdir / "worker_scene_summary.json"

    command = _build_tf1_bridge_command(conda_exe, tf1_env)
    command.extend(
        [
            "-m",
            "ml.randla_multiblock_room_infer",
            "--input-room",
            str(room_txt_path),
            "--checkpoint",
            str(checkpoint_path),
            "--label-space",
            label_space,
            "--merged-phase4-outputs",
            str(merged_phase4_outputs),
            "--run-summary-json",
            str(run_summary_json),
            "--scene-prediction-json",
            str(scene_prediction_json),
            "--scene-summary-json",
            str(scene_summary_json),
            "--profile",
            profile,
            "--query-order",
            "distance",
        ]
    )

    if coverage_target is not None:
        command.extend(["--coverage-target", str(coverage_target)])
    if max_blocks is not None:
        command.extend(["--max-blocks", str(max_blocks)])
    if center_voxel_size is not None:
        command.extend(["--center-voxel-size", str(center_voxel_size)])
    if min_new_points is not None:
        command.extend(["--min-new-points", str(min_new_points)])

    try:
        result = subprocess.run(
            command,
            cwd=str(_repo_root()),
            capture_output=True,
            text=True,
            timeout=3600,
            check=False,
        )
    except OSError as exc:
        raise HTTPException(status_code=500, detail=f"Failed to start TF1 custom bridge process: {exc}") from exc
    except subprocess.TimeoutExpired as exc:
        raise HTTPException(status_code=504, detail="TF1 custom bridge timed out after 3600 seconds.") from exc

    if result.returncode != 0:
        stderr = (result.stderr or "").strip()
        stdout = (result.stdout or "").strip()
        detail = stderr or stdout or f"custom TF1 bridge exited with code {result.returncode}"
        raise HTTPException(status_code=500, detail=f"Custom TF1 bridge failed: {detail[:4000]}")

    if not scene_prediction_json.is_file():
        raise HTTPException(status_code=500, detail=f"Custom TF1 bridge did not produce: {scene_prediction_json}")

    return _load_json_file(scene_prediction_json)


def _build_tf1_bridge_command(conda_exe: Path, tf1_env: str) -> List[str]:
    current_env = os.environ.get("CONDA_DEFAULT_ENV", "")
    current_executable = Path(sys.executable).resolve()
    executable_parts = {part.lower() for part in current_executable.parts}
    if (
        current_env
        and current_env.lower() == tf1_env.lower()
        and tf1_env.lower() in executable_parts
    ):
        return [sys.executable]

    resolved_conda = conda_exe
    if not resolved_conda.is_file():
        found = shutil.which(str(conda_exe))
        if found:
            resolved_conda = Path(found)

    return [str(resolved_conda), "run", "-n", tf1_env, "python"]


def _percentile(values: List[float], ratio: float) -> float:
    if not values:
        return 0.0
    ordered = sorted(values)
    index = int(round((len(ordered) - 1) * ratio))
    return ordered[max(0, min(index, len(ordered) - 1))]


def _label_ids(label_space: str) -> Dict[str, int]:
    if label_space.lower() == "scan_to_bim8":
        return {
            "wall": 0,
            "floor": 1,
            "ceiling": 2,
            "clutter": 7,
        }

    return {
        "ceiling": 0,
        "floor": 1,
        "wall": 2,
        "clutter": 12,
    }


def _confidence(value: float) -> float:
    return max(0.0, min(0.99, value))


def _predict_points(
    points: List[Tuple[float, float, float]],
    label_space: str,
    max_points_per_pass: int,
) -> Tuple[List[Dict[str, Any]], bool]:
    if not points:
        return [], False

    labels = _label_ids(label_space)
    arr = np.array(points, dtype=np.float64)
    xs, ys, zs = arr[:, 0], arr[:, 1], arr[:, 2]

    x_span = max(float(xs.max() - xs.min()), 1e-6)
    y_span = max(float(ys.max() - ys.min()), 1e-6)
    z_min, z_max = float(zs.min()), float(zs.max())
    z_span = max(z_max - z_min, 1e-6)
    x_center = float(xs.min() + xs.max()) * 0.5
    y_center = float(ys.min() + ys.max()) * 0.5

    floor_band_high = min(z_min + max(0.12, z_span * 0.08), float(np.percentile(zs, 12)))
    ceiling_band_low = max(z_max - max(0.12, z_span * 0.08), float(np.percentile(zs, 88)))

    n = len(points)
    class_ids = np.full(n, labels["clutter"], dtype=np.int32)
    confidences = np.full(n, 0.56, dtype=np.float64)

    floor_mask = zs <= floor_band_high
    class_ids[floor_mask] = labels["floor"]
    confidences[floor_mask] = np.clip(
        0.78 + (floor_band_high - zs[floor_mask]) / z_span * 0.12, 0.0, 0.99
    )

    ceil_mask = zs >= ceiling_band_low
    class_ids[ceil_mask] = labels["ceiling"]
    confidences[ceil_mask] = np.clip(
        0.78 + (zs[ceil_mask] - ceiling_band_low) / z_span * 0.12, 0.0, 0.99
    )

    mid_mask = ~floor_mask & ~ceil_mask
    edge_score = np.maximum(
        np.abs(xs - x_center) / (x_span * 0.5 + 1e-6),
        np.abs(ys - y_center) / (y_span * 0.5 + 1e-6),
    )
    wall_mask = mid_mask & (edge_score >= 0.6)
    class_ids[wall_mask] = labels["wall"]
    confidences[wall_mask] = np.clip(
        0.58 + np.minimum(edge_score[wall_mask], 1.5) * 0.18, 0.0, 0.99
    )

    chunked_internally = n > max_points_per_pass
    predictions: List[Dict[str, Any]] = [
        {
            "point_index": i,
            "class_id": int(class_ids[i]),
            "confidence": round(float(confidences[i]), 6),
        }
        for i in range(n)
    ]
    return predictions, chunked_internally


def _predict_with_custom_backend(
    *,
    scene_dir: Path,
    points: List[Tuple[float, float, float]],
    metadata: Dict[str, Any],
    scene_rgb_path: Optional[str],
    label_space: str,
) -> Dict[str, Any]:
    rgb_available = bool(metadata.get("rgb_available"))
    if not rgb_available:
        raise HTTPException(
            status_code=422,
            detail="custom_tf1_xyzrgb_bridge requires rgb_available=true in scene metadata.",
        )
    if not scene_rgb_path:
        raise HTTPException(
            status_code=422,
            detail="custom_tf1_xyzrgb_bridge requires scene_rgb_path.",
        )

    rgb_rows = _load_scene_rgb_rows(Path(scene_rgb_path).expanduser().resolve(), len(points))
    room_txt_path = _write_bridge_room_txt(_custom_bridge_workdir(scene_dir), points, rgb_rows)
    return _run_custom_tf1_xyzrgb_bridge(scene_dir=scene_dir, room_txt_path=room_txt_path, label_space=label_space)


@app.post("/predict_randla")
def predict_randla(body: PredictRandLaRequest) -> Dict[str, Any]:
    if _checkpoint_bundle is None:
        raise HTTPException(status_code=503, detail=_health_detail or "checkpoint bundle is not ready")

    scene_xyz_path = Path(body.scene_xyz_path).expanduser().resolve()
    scene_metadata_path = Path(body.scene_metadata_path).expanduser().resolve()
    scene_dir = Path(body.scene_dir).expanduser().resolve()

    points = _load_scene_points(scene_xyz_path)
    metadata = _validate_metadata(scene_metadata_path, len(points))

    requested_area = body.checkpoint_area.strip() if body.checkpoint_area else _checkpoint_bundle.area
    if _normalize_area_name(requested_area) != _normalize_area_name(_checkpoint_bundle.area):
        raise HTTPException(
            status_code=409,
            detail=f"Worker is running with checkpoint area '{_checkpoint_bundle.area}', but request asked for '{requested_area}'.",
        )

    label_space = (body.label_space or _env_text(LABEL_SPACE_ENV, DEFAULT_LABEL_SPACE)).strip() or DEFAULT_LABEL_SPACE
    backend = _selected_backend()
    if backend == "custom_tf1_xyzrgb_bridge":
        return _predict_with_custom_backend(
            scene_dir=scene_dir,
            points=points,
            metadata=metadata,
            scene_rgb_path=body.scene_rgb_path,
            label_space=label_space,
        )

    max_points_per_pass = body.max_points_per_pass or _env_int(MAX_POINTS_ENV, DEFAULT_MAX_POINTS_PER_PASS)
    predictions, chunked_internally = _predict_points(points, label_space, max_points_per_pass)

    return {
        "schema_version": "1.1.0",
        "label_space": label_space,
        "point_count": len(points),
        "checkpoint_area": _checkpoint_bundle.area,
        "checkpoint_snapshot": _checkpoint_bundle.snapshot,
        "chunked_internally": chunked_internally,
        "predictions": predictions,
    }
