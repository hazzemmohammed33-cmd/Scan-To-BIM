"""
Phase 1 and Phase 2 utilities for the custom RandLA bridge.

This module intentionally stays on the custom bridge path described in:

    specs/006-randla-net-review/Implementation Plans/
    Custom Bridge From office_1.txt To RandLA Sidecar Workflow.md

Phase 1 input contract:
- accept only whitespace-delimited ``.txt`` room files for now
- require exactly six columns per row: ``x y z r g b``
- require finite XYZ floats
- require RGB values to be integer-like and within ``0..255``
- reject blank lines, comment lines, and malformed rows so the contract stays frozen

Phase 2 feature contract:
- preserve original point order as the canonical point identity
- translate XYZ to the room-local minimum corner
- normalize RGB to ``0..1``
- emit ``float32`` features in deterministic ``[x, y, z, r, g, b]`` order
- do not reproduce the official S3DIS helper-op stack yet

This differs from the current C# ``scene.xyz`` export because that export is
geometry-only. It also differs from the official S3DIS preprocessing path
because it deliberately stops before KD-tree generation, hierarchical sampling,
or compiled helper modules.
"""

from __future__ import annotations

import argparse
import json
import math
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np


RGB_INTEGER_TOLERANCE = 1e-6


class RoomContractError(ValueError):
    """Raised when a custom-bridge room file violates the frozen input contract."""


@dataclass(frozen=True)
class StrictRoomTensor:
    """Validated phase-1 room tensor with explicit XYZ and RGB views."""

    source_path: Path
    matrix: np.ndarray
    xyz: np.ndarray
    rgb: np.ndarray
    point_count: int
    xyz_min: np.ndarray
    xyz_max: np.ndarray


@dataclass(frozen=True)
class PreparedFeatureTensor:
    """Deterministic phase-2 feature tensor for the future TF1 inference path."""

    source_path: Path
    features: np.ndarray
    point_count: int
    feature_layout: str
    coordinate_mode: str
    rgb_mode: str
    xyz_origin_offset: np.ndarray
    absolute_xyz: np.ndarray
    rgb_uint8: np.ndarray
    point_indices: np.ndarray
    source_point_indices: np.ndarray | None = None


def _raise_contract(path: Path, message: str) -> None:
    raise RoomContractError(f"{path}: {message}")


def _parse_rgb_token(path: Path, token: str, line_number: int, channel_name: str) -> int:
    try:
        value = float(token)
    except ValueError as exc:
        raise RoomContractError(f"{path}: line {line_number} has invalid {channel_name} value '{token}'.") from exc

    if not math.isfinite(value):
        _raise_contract(path, f"line {line_number} has non-finite {channel_name} value '{token}'.")

    rounded = round(value)
    if abs(value - rounded) > RGB_INTEGER_TOLERANCE:
        _raise_contract(
            path,
            f"line {line_number} has non-integer-like {channel_name} value '{token}'; expected 0..255.",
        )

    if rounded < 0 or rounded > 255:
        _raise_contract(path, f"line {line_number} has {channel_name} value {rounded} outside 0..255.")

    return int(rounded)


def load_strict_xyzrgb_room_txt(room_path: str | Path) -> StrictRoomTensor:
    """
    Load one ``office_1.txt``-style room file into a validated ``N x 6`` tensor.

    The custom bridge currently freezes the accepted input to ``.txt`` only so we
    do not accidentally broaden the contract before TF1 inference is stable.
    """

    path = Path(room_path).expanduser().resolve()
    if path.suffix.lower() != ".txt":
        _raise_contract(path, "expected a .txt room file for the current custom bridge path.")
    if not path.is_file():
        _raise_contract(path, "room file does not exist.")

    rows: list[list[float]] = []
    with path.open("r", encoding="utf-8") as handle:
        for line_number, raw in enumerate(handle, start=1):
            line = raw.strip()
            if not line:
                _raise_contract(path, f"line {line_number} is blank; strict room files must contain only XYZRGB rows.")
            if line.startswith("#") or line.startswith("//"):
                _raise_contract(
                    path,
                    f"line {line_number} starts with a comment marker; strict room files must contain only XYZRGB rows.",
                )

            parts = line.split()
            if len(parts) != 6:
                _raise_contract(path, f"line {line_number} has {len(parts)} columns; expected exactly 6: x y z r g b.")

            try:
                x = float(parts[0])
                y = float(parts[1])
                z = float(parts[2])
            except ValueError as exc:
                raise RoomContractError(f"{path}: line {line_number} has invalid XYZ values.") from exc

            if not math.isfinite(x) or not math.isfinite(y) or not math.isfinite(z):
                _raise_contract(path, f"line {line_number} has non-finite XYZ values.")

            r = _parse_rgb_token(path, parts[3], line_number, "red")
            g = _parse_rgb_token(path, parts[4], line_number, "green")
            b = _parse_rgb_token(path, parts[5], line_number, "blue")
            rows.append([x, y, z, float(r), float(g), float(b)])

    if not rows:
        _raise_contract(path, "room file did not contain any valid XYZRGB rows.")

    matrix = np.asarray(rows, dtype=np.float64)
    xyz = matrix[:, 0:3]
    rgb = matrix[:, 3:6].astype(np.uint8, copy=True)
    xyz_min = np.min(xyz, axis=0)
    xyz_max = np.max(xyz, axis=0)

    return StrictRoomTensor(
        source_path=path,
        matrix=matrix,
        xyz=xyz,
        rgb=rgb,
        point_count=int(matrix.shape[0]),
        xyz_min=xyz_min,
        xyz_max=xyz_max,
    )


def prepare_checkpoint_xyzrgb_features(room: StrictRoomTensor) -> PreparedFeatureTensor:
    """
    Produce deterministic ``N x 6`` float32 features for the custom bridge.

    Coordinate rule:
    - subtract the per-axis room minimum so the feature XYZ lives in a stable
      room-local frame while preserving absolute XYZ separately for later
      identity reattachment

    Color rule:
    - divide RGB by 255.0 so the color channels land in ``0..1``
    """

    local_xyz = (room.xyz - room.xyz_min).astype(np.float32, copy=False)
    rgb_unit = (room.rgb.astype(np.float32, copy=False)) / 255.0
    features = np.concatenate((local_xyz, rgb_unit), axis=1).astype(np.float32, copy=False)

    if features.ndim != 2 or features.shape[1] != 6:
        raise RoomContractError(
            f"{room.source_path}: feature preparation emitted shape {features.shape}; expected (N, 6)."
        )
    if not np.isfinite(features).all():
        raise RoomContractError(f"{room.source_path}: feature preparation emitted non-finite values.")

    return PreparedFeatureTensor(
        source_path=room.source_path,
        features=features,
        point_count=room.point_count,
        feature_layout="xyz_local_rgb_unit_interval",
        coordinate_mode="translate_to_room_min_corner",
        rgb_mode="divide_by_255",
        xyz_origin_offset=room.xyz_min.astype(np.float32, copy=True),
        absolute_xyz=room.xyz.astype(np.float32, copy=True),
        rgb_uint8=room.rgb.copy(),
        point_indices=np.arange(room.point_count, dtype=np.int64),
        source_point_indices=None,
    )


def prepare_s3dis_subsampled_room(
    room: StrictRoomTensor,
    grid_size: float = 0.04,
) -> tuple[StrictRoomTensor, np.ndarray]:
    """
    Build a deterministic S3DIS-style subcloud for RandLA inference.

    Official S3DIS RandLA preprocesses each room by translating XYZ to the
    room-local minimum corner, grid-subsampling at 0.04m, running inference on
    the subcloud, then projecting predictions back to original points. This
    local implementation uses the first point in each deterministic voxel as
    the representative so original point identity remains traceable without the
    compiled RandLA subsampling extension.
    """

    if grid_size <= 0:
        raise RoomContractError(f"{room.source_path}: grid_size must be greater than 0.")

    local_xyz = room.xyz - room.xyz_min.reshape(1, 3)
    voxel_keys = np.floor(local_xyz / grid_size).astype(np.int64)
    _, first_indices = np.unique(voxel_keys, axis=0, return_index=True)
    representative_indices = np.sort(first_indices.astype(np.int64, copy=False))

    matrix = room.matrix[representative_indices].astype(np.float64, copy=True)
    xyz = matrix[:, 0:3]
    rgb = matrix[:, 3:6].astype(np.uint8, copy=True)

    sub_room = StrictRoomTensor(
        source_path=room.source_path,
        matrix=matrix,
        xyz=xyz,
        rgb=rgb,
        point_count=int(matrix.shape[0]),
        xyz_min=room.xyz_min.copy(),
        xyz_max=room.xyz_max.copy(),
    )
    return sub_room, representative_indices


def summarize_bridge_contract(room: StrictRoomTensor, prepared: PreparedFeatureTensor) -> dict[str, Any]:
    """Return a compact JSON-safe summary for manual verification."""

    feature_mins = prepared.features.min(axis=0).tolist()
    feature_maxs = prepared.features.max(axis=0).tolist()

    return {
        "source_path": str(room.source_path),
        "point_count": room.point_count,
        "input_contract": {
            "accepted_extension": ".txt",
            "columns": ["x", "y", "z", "r", "g", "b"],
            "matrix_shape": list(room.matrix.shape),
            "xyz_min": room.xyz_min.tolist(),
            "xyz_max": room.xyz_max.tolist(),
            "rgb_min": room.rgb.min(axis=0).astype(int).tolist(),
            "rgb_max": room.rgb.max(axis=0).astype(int).tolist(),
        },
        "feature_contract": {
            "feature_shape": list(prepared.features.shape),
            "feature_dtype": str(prepared.features.dtype),
            "feature_layout": prepared.feature_layout,
            "coordinate_mode": prepared.coordinate_mode,
            "rgb_mode": prepared.rgb_mode,
            "xyz_origin_offset": prepared.xyz_origin_offset.tolist(),
            "feature_min": feature_mins,
            "feature_max": feature_maxs,
        },
    }


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Validate one office_1.txt-style room and emit the phase-1/phase-2 bridge summary."
    )
    parser.add_argument(
        "--input-room",
        required=True,
        help="Path to a whitespace-delimited TXT file containing x y z r g b rows.",
    )
    parser.add_argument(
        "--pretty",
        action="store_true",
        help="Pretty-print the JSON summary.",
    )
    return parser


def main() -> None:
    parser = _build_arg_parser()
    args = parser.parse_args()

    room = load_strict_xyzrgb_room_txt(args.input_room)
    prepared = prepare_checkpoint_xyzrgb_features(room)
    summary = summarize_bridge_contract(room, prepared)
    print(json.dumps(summary, indent=2 if args.pretty else None))


if __name__ == "__main__":
    main()
