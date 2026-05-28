"""
Phase 3 offline tensor builder for the custom RandLA bridge.

This script stays on the custom bridge path and intentionally avoids:
- the official S3DIS preprocessing chain
- compiled RandLA helper modules
- worker integration
- live TensorFlow inference

Its job is to take the validated phase-1/phase-2 room input and build the
minimum hierarchical tensor structure that the RandLA graph expects:
- query-centered block XYZ
- per-layer kNN neighbor indices
- per-layer subsampling / pooling indices
- per-layer interpolation indices

The implementation is deterministic so repeated runs over the same room produce
the same block and the same hierarchy metadata.
"""

from __future__ import annotations

import argparse
import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Iterable

import numpy as np
from scipy.spatial import cKDTree

from ml.randla_custom_bridge import PreparedFeatureTensor
from ml.randla_custom_bridge import StrictRoomTensor
from ml.randla_custom_bridge import load_strict_xyzrgb_room_txt
from ml.randla_custom_bridge import prepare_checkpoint_xyzrgb_features


DEFAULT_NUM_POINTS = 40960
DEFAULT_K_NEIGHBORS = 16
DEFAULT_SUB_SAMPLING_RATIO = (4, 4, 4, 4, 2)
DEFAULT_CENTER_MODE = "bbox_center_nearest"


@dataclass(frozen=True)
class Phase3Config:
    num_points: int = DEFAULT_NUM_POINTS
    k_neighbors: int = DEFAULT_K_NEIGHBORS
    sub_sampling_ratio: tuple[int, ...] = DEFAULT_SUB_SAMPLING_RATIO
    center_mode: str = DEFAULT_CENTER_MODE

    @property
    def num_layers(self) -> int:
        return len(self.sub_sampling_ratio)


@dataclass(frozen=True)
class QueryBlock:
    center_mode: str
    center_point_absolute: np.ndarray
    center_point_local: np.ndarray
    center_point_index: int
    block_point_indices: np.ndarray
    block_xyz_absolute: np.ndarray
    block_xyz_centered: np.ndarray
    block_rgb_unit: np.ndarray
    block_features: np.ndarray


@dataclass(frozen=True)
class Phase3Hierarchy:
    config: Phase3Config
    query_block: QueryBlock
    xyz_layers: tuple[np.ndarray, ...]
    neigh_idx_layers: tuple[np.ndarray, ...]
    sub_idx_layers: tuple[np.ndarray, ...]
    interp_idx_layers: tuple[np.ndarray, ...]


def _ensure_2d_indices(indices: np.ndarray) -> np.ndarray:
    if indices.ndim == 1:
        return indices[:, np.newaxis]
    return indices


def _pad_neighbor_columns(indices: np.ndarray, target_k: int) -> np.ndarray:
    indices = _ensure_2d_indices(indices).astype(np.int32, copy=False)
    if indices.shape[1] == target_k:
        return indices
    if indices.shape[1] > target_k:
        return indices[:, :target_k]

    pad_count = target_k - indices.shape[1]
    pad_values = np.repeat(indices[:, -1:], pad_count, axis=1)
    return np.concatenate((indices, pad_values), axis=1)


def _repeat_indices_to_length(indices: np.ndarray, target_length: int) -> np.ndarray:
    if indices.shape[0] == target_length:
        return indices.astype(np.int64, copy=False)
    if indices.shape[0] > target_length:
        return indices[:target_length].astype(np.int64, copy=False)
    if indices.shape[0] == 0:
        raise ValueError("Cannot repeat an empty index array.")

    repeat_count = int(np.ceil(target_length / indices.shape[0]))
    tiled = np.tile(indices, repeat_count)
    return tiled[:target_length].astype(np.int64, copy=False)


def _deterministic_shuffle_indices(indices: np.ndarray, seed: int) -> np.ndarray:
    """
    Return a stable permutation of queried point indices.

    The official S3DIS RandLA input pipeline shuffles each KD-tree query result
    before hierarchy construction. Without this, nearest-neighbor queries remain
    distance-sorted and the first subsampling layer over-represents points near
    the block center.
    """

    indices = np.asarray(indices, dtype=np.int64)
    if indices.shape[0] <= 1:
        return indices.astype(np.int64, copy=False)

    rng = np.random.RandomState(int(seed) & 0xFFFFFFFF)
    order = rng.permutation(indices.shape[0])
    return indices[order].astype(np.int64, copy=False)


def _build_tree(points_xyz: np.ndarray) -> cKDTree:
    return cKDTree(points_xyz.astype(np.float64, copy=False))


def _choose_center_point(room: StrictRoomTensor, prepared: PreparedFeatureTensor, mode: str) -> tuple[int, np.ndarray]:
    if mode != DEFAULT_CENTER_MODE:
        raise ValueError(f"Unsupported center mode '{mode}'.")

    bbox_center_absolute = (room.xyz_min + room.xyz_max) * 0.5
    tree = _build_tree(prepared.absolute_xyz)
    _, nearest_index = tree.query(bbox_center_absolute, k=1)
    center_index = int(np.asarray(nearest_index).item())
    center_point_absolute = prepared.absolute_xyz[center_index].astype(np.float32, copy=True)
    return center_index, center_point_absolute


def _sample_query_block(
    room: StrictRoomTensor,
    prepared: PreparedFeatureTensor,
    config: Phase3Config,
) -> QueryBlock:
    center_index, center_point_absolute = _choose_center_point(room, prepared, config.center_mode)
    center_point_absolute64 = center_point_absolute.astype(np.float64, copy=False)
    room_tree = _build_tree(prepared.absolute_xyz)

    query_count = min(config.num_points, prepared.point_count)
    _, block_indices = room_tree.query(center_point_absolute64, k=query_count)
    block_indices = np.asarray(block_indices, dtype=np.int64).reshape(-1)
    block_indices = _repeat_indices_to_length(block_indices, config.num_points)
    block_indices = _deterministic_shuffle_indices(block_indices, center_index)

    block_xyz_absolute = prepared.absolute_xyz[block_indices].astype(np.float32, copy=False)
    block_xyz_centered = block_xyz_absolute - center_point_absolute.reshape(1, 3)
    block_rgb_unit = prepared.features[block_indices, 3:6].astype(np.float32, copy=False)
    block_features = np.concatenate((block_xyz_centered, block_rgb_unit), axis=1).astype(np.float32, copy=False)
    center_point_local = (center_point_absolute - prepared.xyz_origin_offset).astype(np.float32, copy=False)

    return QueryBlock(
        center_mode=config.center_mode,
        center_point_absolute=center_point_absolute,
        center_point_local=center_point_local,
        center_point_index=center_index,
        block_point_indices=block_indices.astype(np.int64, copy=False),
        block_xyz_absolute=block_xyz_absolute,
        block_xyz_centered=block_xyz_centered.astype(np.float32, copy=False),
        block_rgb_unit=block_rgb_unit,
        block_features=block_features,
    )


def _deterministic_subsample_indices(current_count: int, sub_count: int) -> np.ndarray:
    if sub_count <= 0:
        raise ValueError("sub_count must be positive.")
    if sub_count >= current_count:
        return np.arange(current_count, dtype=np.int32)
    return np.linspace(0, current_count - 1, num=sub_count, dtype=np.int32)


def _build_knn_indices(points_xyz: np.ndarray, k_neighbors: int) -> np.ndarray:
    if points_xyz.shape[0] == 0:
        raise ValueError("Cannot build kNN indices for an empty point set.")

    safe_k = max(1, min(k_neighbors, points_xyz.shape[0]))
    tree = _build_tree(points_xyz)
    _, indices = tree.query(points_xyz.astype(np.float64, copy=False), k=safe_k)
    return _pad_neighbor_columns(np.asarray(indices), k_neighbors)


def _build_interp_indices(coarse_xyz: np.ndarray, fine_xyz: np.ndarray) -> np.ndarray:
    if coarse_xyz.shape[0] == 0 or fine_xyz.shape[0] == 0:
        raise ValueError("Interpolation inputs must be non-empty.")

    tree = _build_tree(coarse_xyz)
    _, indices = tree.query(fine_xyz.astype(np.float64, copy=False), k=1)
    indices = _ensure_2d_indices(np.asarray(indices))
    return indices.astype(np.int32, copy=False)


def build_phase3_hierarchy(
    room: StrictRoomTensor,
    prepared: PreparedFeatureTensor,
    config: Phase3Config | None = None,
) -> Phase3Hierarchy:
    config = config or Phase3Config()
    query_block = _sample_query_block(room, prepared, config)

    xyz_layers: list[np.ndarray] = []
    neigh_idx_layers: list[np.ndarray] = []
    sub_idx_layers: list[np.ndarray] = []
    interp_idx_layers: list[np.ndarray] = []

    current_xyz = query_block.block_xyz_centered.astype(np.float32, copy=False)

    for ratio in config.sub_sampling_ratio:
        current_xyz = current_xyz.astype(np.float32, copy=False)
        xyz_layers.append(current_xyz)

        neigh_idx = _build_knn_indices(current_xyz, config.k_neighbors)
        neigh_idx_layers.append(neigh_idx)

        sub_count = max(1, current_xyz.shape[0] // ratio)
        subsample_indices = _deterministic_subsample_indices(current_xyz.shape[0], sub_count)
        sub_idx_layers.append(neigh_idx[subsample_indices].astype(np.int32, copy=False))

        coarse_xyz = current_xyz[subsample_indices]
        interp_idx = _build_interp_indices(coarse_xyz, current_xyz)
        interp_idx_layers.append(interp_idx)
        current_xyz = coarse_xyz

    return Phase3Hierarchy(
        config=config,
        query_block=query_block,
        xyz_layers=tuple(xyz_layers),
        neigh_idx_layers=tuple(neigh_idx_layers),
        sub_idx_layers=tuple(sub_idx_layers),
        interp_idx_layers=tuple(interp_idx_layers),
    )


def summarize_phase3_hierarchy(
    room: StrictRoomTensor,
    prepared: PreparedFeatureTensor,
    hierarchy: Phase3Hierarchy,
) -> dict[str, Any]:
    layer_summaries: list[dict[str, Any]] = []
    for layer_index, xyz in enumerate(hierarchy.xyz_layers):
        layer_summaries.append(
            {
                "layer": layer_index,
                "xyz_shape": list(xyz.shape),
                "neigh_idx_shape": list(hierarchy.neigh_idx_layers[layer_index].shape),
                "sub_idx_shape": list(hierarchy.sub_idx_layers[layer_index].shape),
                "interp_idx_shape": list(hierarchy.interp_idx_layers[layer_index].shape),
            }
        )

    return {
        "source_path": str(room.source_path),
        "phase": 3,
        "custom_bridge_path": True,
        "worker_integration_done": False,
        "tensorflow_inference_done": False,
        "config": {
            "num_points": hierarchy.config.num_points,
            "k_neighbors": hierarchy.config.k_neighbors,
            "sub_sampling_ratio": list(hierarchy.config.sub_sampling_ratio),
            "num_layers": hierarchy.config.num_layers,
            "center_mode": hierarchy.config.center_mode,
        },
        "room_contract": {
            "point_count": room.point_count,
            "feature_shape": list(prepared.features.shape),
            "feature_dtype": str(prepared.features.dtype),
        },
        "query_block": {
            "center_point_index": hierarchy.query_block.center_point_index,
            "center_point_absolute": hierarchy.query_block.center_point_absolute.tolist(),
            "center_point_local": hierarchy.query_block.center_point_local.tolist(),
            "block_point_indices_shape": list(hierarchy.query_block.block_point_indices.shape),
            "block_xyz_centered_shape": list(hierarchy.query_block.block_xyz_centered.shape),
            "block_features_shape": list(hierarchy.query_block.block_features.shape),
            "block_feature_dtype": str(hierarchy.query_block.block_features.dtype),
        },
        "layers": layer_summaries,
    }


def save_phase3_npz(output_path: str | Path, hierarchy: Phase3Hierarchy) -> Path:
    path = Path(output_path).expanduser().resolve()
    path.parent.mkdir(parents=True, exist_ok=True)

    arrays: dict[str, np.ndarray] = {
        "block_point_indices": hierarchy.query_block.block_point_indices.astype(np.int64, copy=False),
        "block_xyz_absolute": hierarchy.query_block.block_xyz_absolute.astype(np.float32, copy=False),
        "block_xyz_centered": hierarchy.query_block.block_xyz_centered.astype(np.float32, copy=False),
        "block_rgb_unit": hierarchy.query_block.block_rgb_unit.astype(np.float32, copy=False),
        "block_features": hierarchy.query_block.block_features.astype(np.float32, copy=False),
        "center_point_absolute": hierarchy.query_block.center_point_absolute.astype(np.float32, copy=False),
        "center_point_local": hierarchy.query_block.center_point_local.astype(np.float32, copy=False),
    }

    for layer_index, xyz in enumerate(hierarchy.xyz_layers):
        arrays[f"xyz_{layer_index}"] = xyz.astype(np.float32, copy=False)
        arrays[f"neigh_idx_{layer_index}"] = hierarchy.neigh_idx_layers[layer_index].astype(np.int32, copy=False)
        arrays[f"sub_idx_{layer_index}"] = hierarchy.sub_idx_layers[layer_index].astype(np.int32, copy=False)
        arrays[f"interp_idx_{layer_index}"] = hierarchy.interp_idx_layers[layer_index].astype(np.int32, copy=False)

    np.savez_compressed(path, **arrays)
    return path


def _parse_ratio_text(raw: str) -> tuple[int, ...]:
    values = tuple(int(part.strip()) for part in raw.split(",") if part.strip())
    if not values:
        raise argparse.ArgumentTypeError("sub_sampling_ratio must contain at least one integer.")
    if any(value <= 0 for value in values):
        raise argparse.ArgumentTypeError("sub_sampling_ratio values must be positive integers.")
    return values


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Build the phase-3 offline RandLA hierarchy tensors from one office_1.txt-style room."
    )
    parser.add_argument(
        "--input-room",
        required=True,
        help="Path to a whitespace-delimited TXT file containing x y z r g b rows.",
    )
    parser.add_argument(
        "--num-points",
        type=int,
        default=DEFAULT_NUM_POINTS,
        help=f"Block size to sample before hierarchy construction. Default: {DEFAULT_NUM_POINTS}.",
    )
    parser.add_argument(
        "--k-neighbors",
        type=int,
        default=DEFAULT_K_NEIGHBORS,
        help=f"k used for per-layer neighbor lookup. Default: {DEFAULT_K_NEIGHBORS}.",
    )
    parser.add_argument(
        "--sub-sampling-ratio",
        type=_parse_ratio_text,
        default=DEFAULT_SUB_SAMPLING_RATIO,
        help="Comma-separated per-layer ratios such as 4,4,4,4,2.",
    )
    parser.add_argument(
        "--output-npz",
        default=None,
        help="Optional .npz path for saving the built hierarchy tensors.",
    )
    parser.add_argument(
        "--summary-json",
        default=None,
        help="Optional JSON path for saving the phase-3 summary.",
    )
    parser.add_argument(
        "--pretty",
        action="store_true",
        help="Pretty-print the JSON summary to stdout.",
    )
    return parser


def _write_json(path: str | Path, payload: dict[str, Any]) -> Path:
    output_path = Path(path).expanduser().resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return output_path


def _print_outputs(npz_path: Path | None, summary_path: Path | None) -> None:
    if npz_path is not None:
        print(f"saved_npz={npz_path}")
    if summary_path is not None:
        print(f"saved_summary={summary_path}")


def main() -> None:
    parser = _build_arg_parser()
    args = parser.parse_args()

    config = Phase3Config(
        num_points=args.num_points,
        k_neighbors=args.k_neighbors,
        sub_sampling_ratio=tuple(args.sub_sampling_ratio),
    )

    room = load_strict_xyzrgb_room_txt(args.input_room)
    prepared = prepare_checkpoint_xyzrgb_features(room)
    hierarchy = build_phase3_hierarchy(room, prepared, config=config)
    summary = summarize_phase3_hierarchy(room, prepared, hierarchy)

    npz_path: Path | None = None
    summary_path: Path | None = None
    if args.output_npz:
        npz_path = save_phase3_npz(args.output_npz, hierarchy)
    if args.summary_json:
        summary_path = _write_json(args.summary_json, summary)

    print(json.dumps(summary, indent=2 if args.pretty else None))
    _print_outputs(npz_path, summary_path)


if __name__ == "__main__":
    main()
