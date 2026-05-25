"""
Project a colored reduced-scene XYZ onto the original full room by nearest point.

This is a visualization helper. It does not create new learned predictions.
Instead, it lets us inspect full-room coloring by assigning each original room
point the RGB color of the nearest point in an already-colored reduced scene.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import numpy as np
from scipy.spatial import cKDTree

from ml.randla_custom_bridge import load_strict_xyzrgb_room_txt


def _load_colored_xyz(path: Path) -> tuple[np.ndarray, np.ndarray]:
    xyz_rows: list[list[float]] = []
    rgb_rows: list[list[int]] = []

    with path.open("r", encoding="utf-8") as handle:
        for line_number, raw in enumerate(handle, start=1):
            line = raw.strip()
            if not line or line.startswith("#") or line.startswith("//"):
                continue
            parts = line.split()
            if len(parts) < 6:
                raise ValueError(f"Colored XYZ row at line {line_number} must have at least 6 columns.")

            try:
                x, y, z = float(parts[0]), float(parts[1]), float(parts[2])
                r, g, b = int(parts[3]), int(parts[4]), int(parts[5])
            except ValueError as exc:
                raise ValueError(f"Invalid colored XYZ row at line {line_number}.") from exc

            if not all(0 <= value <= 255 for value in (r, g, b)):
                raise ValueError(f"RGB values at line {line_number} must be within 0..255.")

            xyz_rows.append([x, y, z])
            rgb_rows.append([r, g, b])

    if not xyz_rows:
        raise ValueError(f"No colored XYZ rows were found in: {path}")

    return (
        np.asarray(xyz_rows, dtype=np.float64),
        np.asarray(rgb_rows, dtype=np.uint8),
    )


def _write_projected_xyz(path: Path, xyz: np.ndarray, rgb: np.ndarray, source_name: str) -> Path:
    path = path.expanduser().resolve()
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as handle:
        handle.write("# X Y Z R G B - projected from reduced colored scene by nearest reduced point\n")
        handle.write(f"# Source reduced colored XYZ: {source_name}\n")
        for (x, y, z), (r, g, b) in zip(xyz, rgb):
            handle.write(f"{x:.6f} {y:.6f} {z:.6f} {int(r)} {int(g)} {int(b)}\n")
    return path


def _write_json(path: Path, payload: dict) -> Path:
    path = path.expanduser().resolve()
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return path


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Project a colored reduced-scene XYZ onto the original full room for visualization."
    )
    parser.add_argument("--input-room", type=Path, required=True)
    parser.add_argument("--colored-xyz", type=Path, required=True)
    parser.add_argument("--output-xyz", type=Path, required=True)
    parser.add_argument("--summary-json", type=Path)
    return parser


def main() -> int:
    args = _build_arg_parser().parse_args()

    room = load_strict_xyzrgb_room_txt(args.input_room)
    colored_xyz, colored_rgb = _load_colored_xyz(args.colored_xyz)

    tree = cKDTree(colored_xyz)
    nearest_distances, nearest_indices = tree.query(room.xyz.astype(np.float64, copy=False), k=1)
    nearest_indices = np.asarray(nearest_indices, dtype=np.int64).reshape(-1)
    projected_rgb = colored_rgb[nearest_indices]

    output_path = _write_projected_xyz(
        args.output_xyz,
        room.xyz.astype(np.float64, copy=False),
        projected_rgb,
        str(args.colored_xyz.expanduser().resolve()),
    )

    summary = {
        "input_room": str(args.input_room.expanduser().resolve()),
        "colored_xyz": str(args.colored_xyz.expanduser().resolve()),
        "output_xyz": str(output_path),
        "point_count": int(room.point_count),
        "reduced_point_count": int(colored_xyz.shape[0]),
        "nearest_distance_stats": {
            "min": float(np.min(nearest_distances)),
            "max": float(np.max(nearest_distances)),
            "mean": float(np.mean(nearest_distances)),
            "p95": float(np.percentile(nearest_distances, 95)),
        },
    }

    if args.summary_json is not None:
        _write_json(args.summary_json, summary)

    print(json.dumps(summary, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
