#!/usr/bin/env python3
"""
Run BIM-Net dense inference directly on a scene.xyz (no C# pipeline).

Example (from repository root):

    $env:BIMNET_WEIGHTS_PATH = "D:\\ITI\\pco data\\trained models\\BIM-Net_S3DIS.pth"
    conda run -n scan2bim python ml/bimnet_infer_xyz.py ^
      --input "D:\\ITI\\pco data\\converted\\s3dis_smoke\\Area_1\\office_1\\scene.xyz" ^
      --output ".\\.tmp\\office_1_bimnet_only.xyz"
"""

from __future__ import annotations

import argparse
import math
import sys
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

import numpy as np
import torch
import torch.nn.functional as F

# Allow `python ml/bimnet_infer_xyz.py` from repo root.
_REPO_ROOT = Path(__file__).resolve().parents[1]
if str(_REPO_ROOT) not in sys.path:
    sys.path.insert(0, str(_REPO_ROOT))

from ml.bimnet_worker import _class_names, _load_model  # noqa: E402


LABEL_COLORS: dict[str, tuple[int, int, int]] = {
    "Wall": (220, 60, 60),
    "Floor": (70, 170, 80),
    "Ceiling": (80, 120, 230),
    "Beam": (240, 150, 40),
    "Column": (150, 80, 200),
    "Door": (230, 80, 180),
    "Window": (230, 220, 60),
    "Stair": (150, 95, 45),
    "Clutter": (150, 150, 150),
    "Unknown": (255, 255, 255),
}


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Dense BIM-Net inference on a single XYZ file.")
    parser.add_argument("--input", required=True, type=Path, help="Input scene.xyz (X Y Z per line).")
    parser.add_argument("--output", required=True, type=Path, help="Output colored XYZ (X Y Z R G B).")
    parser.add_argument("--voxel-size", type=float, default=0.02, help="Voxel size in metres (default 0.02).")
    parser.add_argument("--grid-size", type=int, default=96, help="Occupancy grid edge length (default 96).")
    parser.add_argument(
        "--overlap",
        type=float,
        default=0.5,
        help="Block overlap ratio 0..1 (default 0.5, matches pipeline).",
    )
    parser.add_argument("--max-blocks", type=int, default=0, help="Optional cap for smoke tests (0 = all).")
    return parser.parse_args()


def load_xyz(path: Path) -> np.ndarray:
    rows: list[list[float]] = []
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = line.split()
        if len(parts) < 3:
            continue
        rows.append([float(parts[0]), float(parts[1]), float(parts[2])])
    if not rows:
        raise SystemExit(f"No points found in {path}")
    return np.asarray(rows, dtype=np.float64)


def normalize_label(class_id: int) -> str:
    name = _class_names.get(str(class_id), "").strip().lower()
    mapping = {
        "wall": "Wall",
        "floor": "Floor",
        "roof": "Ceiling",
        "ceiling": "Ceiling",
        "beam": "Beam",
        "column": "Column",
        "door": "Door",
        "window": "Window",
        "stair": "Stair",
        "stairs": "Stair",
        "clutter": "Clutter",
        "table": "Clutter",
        "chair": "Clutter",
        "sofa": "Clutter",
        "bookcase": "Clutter",
        "board": "Clutter",
    }
    return mapping.get(name, "Unknown")


@dataclass
class SceneBlock:
    block_id: str
    origin: np.ndarray
    point_indices: list[int]
    occupancy: np.ndarray


def axis_block_count(axis_size: float, block_size: float, stride: float) -> int:
    if not math.isfinite(axis_size) or axis_size <= block_size:
        return 1
    return max(1, int(math.ceil((axis_size - block_size) / stride)) + 1)


def clamp_index(value: int, grid_size: int) -> int:
    if value < 0:
        return 0
    if value >= grid_size:
        return grid_size - 1
    return value


def enumerate_blocks(
    points: np.ndarray,
    voxel_size: float,
    grid_size: int,
    overlap_ratio: float,
) -> list[SceneBlock]:
    block_size = voxel_size * grid_size
    stride = block_size * (1.0 - overlap_ratio)
    mins = points.min(axis=0)
    maxs = points.max(axis=0)
    sizes = maxs - mins

    nx = axis_block_count(float(sizes[0]), block_size, stride)
    ny = axis_block_count(float(sizes[1]), block_size, stride)
    nz = axis_block_count(float(sizes[2]), block_size, stride)

    blocks: list[SceneBlock] = []
    for ix in range(nx):
        for iy in range(ny):
            for iz in range(nz):
                origin = mins + np.array([ix * stride, iy * stride, iz * stride], dtype=np.float64)
                occ = np.zeros((grid_size, grid_size, grid_size), dtype=np.float32)
                indices: list[int] = []
                for pi, pt in enumerate(points):
                    if not (
                        origin[0] <= pt[0] <= origin[0] + block_size
                        and origin[1] <= pt[1] <= origin[1] + block_size
                        and origin[2] <= pt[2] <= origin[2] + block_size
                    ):
                        continue
                    vx = clamp_index(int(math.floor((pt[0] - origin[0]) / voxel_size)), grid_size)
                    vy = clamp_index(int(math.floor((pt[1] - origin[1]) / voxel_size)), grid_size)
                    vz = clamp_index(int(math.floor((pt[2] - origin[2]) / voxel_size)), grid_size)
                    if not occ[vx, vy, vz]:
                        occ[vx, vy, vz] = 1.0
                    indices.append(pi)
                if indices:
                    blocks.append(
                        SceneBlock(
                            block_id=f"block_{ix:03d}_{iy:03d}_{iz:03d}",
                            origin=origin,
                            point_indices=indices,
                            occupancy=occ,
                        )
                    )
    return blocks


def voxel_index(point: np.ndarray, origin: np.ndarray, voxel_size: float, grid_size: int) -> tuple[int, int, int]:
    x = clamp_index(int(math.floor((point[0] - origin[0]) / voxel_size)), grid_size)
    y = clamp_index(int(math.floor((point[1] - origin[1]) / voxel_size)), grid_size)
    z = clamp_index(int(math.floor((point[2] - origin[2]) / voxel_size)), grid_size)
    return x, y, z


def main() -> None:
    args = parse_args()
    points = load_xyz(args.input)
    print(f"Loaded {len(points)} points from {args.input}")

    model = _load_model()
    if model is None:
        raise SystemExit("Failed to load BIM-Net weights (check BIMNET_WEIGHTS_PATH or ml/weights/).")

    device = next(model.parameters()).device
    print(f"Model on {device}; class map: {_class_names}")

    blocks = enumerate_blocks(points, args.voxel_size, args.grid_size, args.overlap)
    if args.max_blocks > 0:
        blocks = blocks[: args.max_blocks]
    print(f"Running dense inference on {len(blocks)} non-empty blocks...")

    vote_sums: dict[int, dict[int, float]] = defaultdict(lambda: defaultdict(float))

    with torch.no_grad():
        for i, block in enumerate(blocks, start=1):
            x = torch.from_numpy(block.occupancy).to(device=device, dtype=torch.float32)
            x = x.unsqueeze(0).unsqueeze(0)
            logits = model(x)
            if logits.dim() != 5:
                raise RuntimeError(f"Expected 5D logits, got shape {tuple(logits.shape)}")
            probs = F.softmax(logits, dim=1)
            conf, pred = torch.max(probs, dim=1)
            pred_np = pred.squeeze(0).cpu().numpy()
            conf_np = conf.squeeze(0).cpu().numpy()

            for pi in block.point_indices:
                vx, vy, vz = voxel_index(points[pi], block.origin, args.voxel_size, args.grid_size)
                cid = int(pred_np[vx, vy, vz])
                c = float(conf_np[vx, vy, vz])
                if math.isfinite(c):
                    vote_sums[pi][cid] += c

            if i % 25 == 0 or i == len(blocks):
                print(f"  block {i}/{len(blocks)}")

    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("w", encoding="utf-8") as writer:
        writer.write("# X Y Z R G B - direct BIM-Net dense inference (ml/bimnet_infer_xyz.py)\n")
        for pi, pt in enumerate(points):
            class_votes = vote_sums.get(pi)
            if not class_votes:
                label = "Unknown"
            else:
                winner = max(class_votes.items(), key=lambda item: item[1])[0]
                label = normalize_label(winner)
            r, g, b = LABEL_COLORS.get(label, LABEL_COLORS["Unknown"])
            writer.write(f"{pt[0]:.6f} {pt[1]:.6f} {pt[2]:.6f} {r} {g} {b}\n")

    covered = sum(1 for i in range(len(points)) if i in vote_sums)
    print(f"Wrote {args.output} ({covered}/{len(points)} points received block votes)")


if __name__ == "__main__":
    main()
