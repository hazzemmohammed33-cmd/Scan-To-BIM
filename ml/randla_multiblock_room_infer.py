"""
Deterministic multi-block offline RandLA coverage runner.

This script extends the current custom bridge from single-block proof-of-concept
to broader room coverage:
- choose multiple deterministic block centers across one room
- build phase-3 hierarchies for each selected block
- run phase-4 TF1 inference for every block with one restored model session
- merge overlapping per-point probabilities by original point index
- package the merged result into the current worker response shape

This still stays offline:
- no worker integration
- no C# pipeline integration
- no official helper-module compilation
"""

from __future__ import annotations

import argparse
import json
import time
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
from scipy.spatial import cKDTree

from ml.randla_custom_bridge import PreparedFeatureTensor
from ml.randla_custom_bridge import StrictRoomTensor
from ml.randla_custom_bridge import load_strict_xyzrgb_room_txt
from ml.randla_custom_bridge import prepare_checkpoint_xyzrgb_features
from ml.randla_custom_bridge import prepare_s3dis_subsampled_room
from ml.randla_phase3_builder import DEFAULT_K_NEIGHBORS
from ml.randla_phase3_builder import DEFAULT_NUM_POINTS
from ml.randla_phase3_builder import Phase3Config
from ml.randla_phase3_builder import Phase3Hierarchy
from ml.randla_phase3_builder import QueryBlock
from ml.randla_phase3_builder import _build_interp_indices
from ml.randla_phase3_builder import _build_knn_indices
from ml.randla_phase3_builder import _build_tree
from ml.randla_phase3_builder import _deterministic_shuffle_indices
from ml.randla_phase3_builder import _deterministic_subsample_indices
from ml.randla_phase3_builder import _repeat_indices_to_length
from ml.randla_phase4_tf1_infer import DummyS3DISConfig
from ml.randla_phase4_tf1_infer import DummyS3DISDataset
from ml.randla_phase4_tf1_infer import Phase3NpzArtifact
from ml.randla_phase4_tf1_infer import _build_feed_dict
from ml.randla_phase4_tf1_infer import _load_official_network
from ml.randla_phase4_tf1_infer import _make_placeholders
from ml.randla_phase4_tf1_infer import _write_json as _write_phase4_json
from ml.randla_phase5_scene_packager import package_scene_prediction
from ml.randla_phase5_scene_packager import scene_prediction_to_dict
from ml.randla_phase5_scene_packager import summarize_scene_prediction

import os

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")
os.environ.setdefault("CUDA_VISIBLE_DEVICES", "-1")

import tensorflow as tf

tf.compat.v1.disable_eager_execution()


DEFAULT_CENTER_VOXEL_SIZE = 0.75
DEFAULT_MAX_BLOCKS = 64
DEFAULT_COVERAGE_TARGET = 1.0
DEFAULT_MIN_NEW_POINTS = 1
DEFAULT_PROFILE_NAME = "balanced"
DEFAULT_PREPROCESS_MODE = "raw"
DEFAULT_S3DIS_SUB_GRID_SIZE = 0.04
DEFAULT_QUERY_ORDER = "distance"


@dataclass(frozen=True)
class MultiBlockProfile:
    name: str
    coverage_target: float
    max_blocks: int
    center_voxel_size: float
    min_new_points: int


PROFILE_FAST = MultiBlockProfile(
    name="fast",
    coverage_target=0.40,
    max_blocks=8,
    center_voxel_size=1.50,
    min_new_points=4096,
)
PROFILE_BALANCED = MultiBlockProfile(
    name="balanced",
    coverage_target=DEFAULT_COVERAGE_TARGET,
    max_blocks=DEFAULT_MAX_BLOCKS,
    center_voxel_size=DEFAULT_CENTER_VOXEL_SIZE,
    min_new_points=DEFAULT_MIN_NEW_POINTS,
)
PROFILE_DEEP = MultiBlockProfile(
    name="deep",
    coverage_target=1.0,
    max_blocks=64,
    center_voxel_size=0.75,
    min_new_points=1,
)
MULTIBLOCK_PROFILES: dict[str, MultiBlockProfile] = {
    profile.name: profile
    for profile in (PROFILE_FAST, PROFILE_BALANCED, PROFILE_DEEP)
}


@dataclass(frozen=True)
class CandidateBlock:
    center_point_index: int
    center_point_absolute: np.ndarray
    block_point_indices: np.ndarray
    unique_point_indices: np.ndarray


@dataclass(frozen=True)
class SelectedBlock:
    order: int
    gain_points: int
    coverage_ratio_after: float
    candidate: CandidateBlock
    hierarchy: Phase3Hierarchy


def _resolve_profile_settings(
    profile_name: str,
    coverage_target: float | None,
    max_blocks: int | None,
    center_voxel_size: float | None,
    min_new_points: int | None,
) -> tuple[MultiBlockProfile, dict[str, Any]]:
    try:
        profile = MULTIBLOCK_PROFILES[profile_name]
    except KeyError as exc:
        allowed = ", ".join(sorted(MULTIBLOCK_PROFILES))
        raise ValueError(f"profile must be one of: {allowed}.") from exc

    resolved = {
        "profile": profile.name,
        "coverage_target": profile.coverage_target if coverage_target is None else coverage_target,
        "max_blocks": profile.max_blocks if max_blocks is None else max_blocks,
        "center_voxel_size": profile.center_voxel_size if center_voxel_size is None else center_voxel_size,
        "min_new_points": profile.min_new_points if min_new_points is None else min_new_points,
        "overrides": {
            "coverage_target": coverage_target is not None,
            "max_blocks": max_blocks is not None,
            "center_voxel_size": center_voxel_size is not None,
            "min_new_points": min_new_points is not None,
        },
    }
    return profile, resolved


def _choose_bbox_center_index(room: StrictRoomTensor, prepared: PreparedFeatureTensor) -> int:
    bbox_center = (room.xyz_min + room.xyz_max) * 0.5
    tree = _build_tree(prepared.absolute_xyz)
    _, center_index = tree.query(bbox_center, k=1)
    return int(np.asarray(center_index).item())


def _build_voxel_candidate_indices(prepared: PreparedFeatureTensor, voxel_size: float) -> np.ndarray:
    if voxel_size <= 0:
        raise ValueError("voxel_size must be greater than 0.")

    local_xyz = prepared.absolute_xyz - prepared.xyz_origin_offset.reshape(1, 3)
    voxel_keys = np.floor(local_xyz / voxel_size).astype(np.int32)
    order = np.lexsort((voxel_keys[:, 2], voxel_keys[:, 1], voxel_keys[:, 0]))
    sorted_keys = voxel_keys[order]

    unique_mask = np.ones(order.shape[0], dtype=bool)
    unique_mask[1:] = np.any(sorted_keys[1:] != sorted_keys[:-1], axis=1)
    return order[unique_mask].astype(np.int64, copy=False)


def _query_block_indices(
    room_tree: Any,
    prepared: PreparedFeatureTensor,
    center_point_index: int,
    num_points: int,
    query_order: str = DEFAULT_QUERY_ORDER,
) -> np.ndarray:
    center_point_absolute = prepared.absolute_xyz[center_point_index].astype(np.float64, copy=False)
    query_count = min(num_points, prepared.point_count)
    _, block_indices = room_tree.query(center_point_absolute, k=query_count)
    block_indices = np.asarray(block_indices, dtype=np.int64).reshape(-1)
    block_indices = _repeat_indices_to_length(block_indices, num_points)
    if query_order == "shuffled":
        return _deterministic_shuffle_indices(block_indices, center_point_index)
    if query_order != "distance":
        raise ValueError("query_order must be one of: distance, shuffled.")
    return block_indices.astype(np.int64, copy=False)


def _build_candidate_blocks(
    room: StrictRoomTensor,
    prepared: PreparedFeatureTensor,
    room_tree: Any,
    config: Phase3Config,
    voxel_size: float,
    query_order: str = DEFAULT_QUERY_ORDER,
) -> list[CandidateBlock]:
    bbox_center_index = _choose_bbox_center_index(room, prepared)
    voxel_candidates = _build_voxel_candidate_indices(prepared, voxel_size)

    ordered_center_indices: list[int] = [bbox_center_index]
    for candidate in voxel_candidates.tolist():
        if candidate != bbox_center_index:
            ordered_center_indices.append(int(candidate))

    candidates: list[CandidateBlock] = []
    seen_center_indices: set[int] = set()
    for center_point_index in ordered_center_indices:
        if center_point_index in seen_center_indices:
            continue
        seen_center_indices.add(center_point_index)

        block_point_indices = _query_block_indices(
            room_tree,
            prepared,
            center_point_index,
            config.num_points,
            query_order=query_order,
        )
        unique_point_indices = np.unique(block_point_indices)
        candidates.append(
            CandidateBlock(
                center_point_index=center_point_index,
                center_point_absolute=prepared.absolute_xyz[center_point_index].astype(np.float32, copy=True),
                block_point_indices=block_point_indices,
                unique_point_indices=unique_point_indices.astype(np.int64, copy=False),
            )
        )

    return candidates


def _sample_query_block_from_center(
    prepared: PreparedFeatureTensor,
    candidate: CandidateBlock,
    config: Phase3Config,
) -> QueryBlock:
    center_point_absolute = candidate.center_point_absolute.astype(np.float32, copy=False)
    block_xyz_absolute = prepared.absolute_xyz[candidate.block_point_indices].astype(np.float32, copy=False)
    block_xyz_centered = block_xyz_absolute - center_point_absolute.reshape(1, 3)
    block_rgb_unit = prepared.features[candidate.block_point_indices, 3:6].astype(np.float32, copy=False)
    block_features = np.concatenate((block_xyz_centered, block_rgb_unit), axis=1).astype(np.float32, copy=False)
    center_point_local = (center_point_absolute - prepared.xyz_origin_offset).astype(np.float32, copy=False)

    return QueryBlock(
        center_mode=config.center_mode,
        center_point_absolute=center_point_absolute,
        center_point_local=center_point_local,
        center_point_index=candidate.center_point_index,
        block_point_indices=candidate.block_point_indices.astype(np.int64, copy=False),
        block_xyz_absolute=block_xyz_absolute,
        block_xyz_centered=block_xyz_centered.astype(np.float32, copy=False),
        block_rgb_unit=block_rgb_unit,
        block_features=block_features,
    )


def _build_hierarchy_from_candidate(
    prepared: PreparedFeatureTensor,
    candidate: CandidateBlock,
    config: Phase3Config,
) -> Phase3Hierarchy:
    query_block = _sample_query_block_from_center(prepared, candidate, config)
    xyz_layers: list[np.ndarray] = []
    neigh_idx_layers: list[np.ndarray] = []
    sub_idx_layers: list[np.ndarray] = []
    interp_idx_layers: list[np.ndarray] = []

    current_xyz = query_block.block_xyz_centered.astype(np.float32, copy=False)
    for ratio in config.sub_sampling_ratio:
        xyz_layers.append(current_xyz)
        neigh_idx = _build_knn_indices(current_xyz, config.k_neighbors)
        neigh_idx_layers.append(neigh_idx)

        sub_count = max(1, current_xyz.shape[0] // ratio)
        subsample_indices = _deterministic_subsample_indices(current_xyz.shape[0], sub_count)
        sub_idx_layers.append(neigh_idx[subsample_indices].astype(np.int32, copy=False))

        coarse_xyz = current_xyz[subsample_indices]
        interp_idx_layers.append(_build_interp_indices(coarse_xyz, current_xyz))
        current_xyz = coarse_xyz

    return Phase3Hierarchy(
        config=config,
        query_block=query_block,
        xyz_layers=tuple(xyz_layers),
        neigh_idx_layers=tuple(neigh_idx_layers),
        sub_idx_layers=tuple(sub_idx_layers),
        interp_idx_layers=tuple(interp_idx_layers),
    )


def _phase3_artifact_from_hierarchy(hierarchy: Phase3Hierarchy, source_path: Path) -> Phase3NpzArtifact:
    return Phase3NpzArtifact(
        source_path=source_path,
        block_features=hierarchy.query_block.block_features.astype(np.float32, copy=False),
        block_point_indices=hierarchy.query_block.block_point_indices.astype(np.int64, copy=False),
        xyz_layers=tuple(layer.astype(np.float32, copy=False) for layer in hierarchy.xyz_layers),
        neigh_idx_layers=tuple(layer.astype(np.int32, copy=False) for layer in hierarchy.neigh_idx_layers),
        sub_idx_layers=tuple(layer.astype(np.int32, copy=False) for layer in hierarchy.sub_idx_layers),
        interp_idx_layers=tuple(layer.astype(np.int32, copy=False) for layer in hierarchy.interp_idx_layers),
    )


def select_multiblock_hierarchies(
    room: StrictRoomTensor,
    prepared: PreparedFeatureTensor,
    config: Phase3Config,
    voxel_size: float,
    max_blocks: int,
    coverage_target: float,
    min_new_points: int,
    query_order: str = DEFAULT_QUERY_ORDER,
) -> tuple[list[SelectedBlock], dict[str, Any]]:
    room_tree = _build_tree(prepared.absolute_xyz)
    candidates = _build_candidate_blocks(room, prepared, room_tree, config, voxel_size, query_order=query_order)
    covered = np.zeros(room.point_count, dtype=bool)
    selected: list[SelectedBlock] = []
    remaining = list(candidates)

    while remaining and len(selected) < max_blocks:
        best_index = -1
        best_gain = -1
        best_candidate: CandidateBlock | None = None

        for index, candidate in enumerate(remaining):
            gain = int(np.count_nonzero(~covered[candidate.unique_point_indices]))
            if gain > best_gain:
                best_gain = gain
                best_index = index
                best_candidate = candidate

        if best_candidate is None:
            break
        if selected and best_gain < min_new_points:
            break

        hierarchy = _build_hierarchy_from_candidate(prepared, best_candidate, config)
        covered[best_candidate.unique_point_indices] = True
        coverage_ratio = float(np.count_nonzero(covered) / room.point_count)
        selected.append(
            SelectedBlock(
                order=len(selected),
                gain_points=best_gain,
                coverage_ratio_after=coverage_ratio,
                candidate=best_candidate,
                hierarchy=hierarchy,
            )
        )
        remaining.pop(best_index)
        if coverage_ratio >= coverage_target:
            break

    summary = {
        "candidate_block_count": len(candidates),
        "selected_block_count": len(selected),
        "coverage_target": coverage_target,
        "achieved_coverage_ratio": float(np.count_nonzero(covered) / room.point_count),
        "max_blocks": max_blocks,
        "min_new_points": min_new_points,
        "voxel_size": voxel_size,
        "query_order": query_order,
        "blocks": [
            {
                "order": block.order,
                "center_point_index": block.candidate.center_point_index,
                "gain_points": block.gain_points,
                "coverage_ratio_after": block.coverage_ratio_after,
                "unique_points_in_block": int(block.candidate.unique_point_indices.shape[0]),
            }
            for block in selected
        ],
    }
    return selected, summary


def _run_multiblock_inference(
    checkpoint: str | Path,
    selected_blocks: list[SelectedBlock],
    room_point_count: int,
    log_dir: str | Path,
) -> tuple[np.ndarray, np.ndarray, dict[str, Any]]:
    if not selected_blocks:
        raise RuntimeError("No selected blocks were available for multi-block inference.")

    checkpoint_path = Path(checkpoint).expanduser().resolve()
    randla_module = _load_official_network()
    first_artifact = _phase3_artifact_from_hierarchy(selected_blocks[0].hierarchy, checkpoint_path)
    config = DummyS3DISConfig(first_artifact, Path(log_dir).expanduser().resolve())

    probability_sum = np.zeros((room_point_count, config.num_classes), dtype=np.float32)
    vote_counts = np.zeros(room_point_count, dtype=np.int32)
    block_summaries: list[dict[str, Any]] = []

    graph = tf.Graph()
    with graph.as_default():
        placeholders = _make_placeholders(first_artifact)
        dataset = DummyS3DISDataset(placeholders.flat_inputs)
        model = randla_module.Network(dataset, config)
        saver = model.saver

        with model.sess as sess:
            saver.restore(sess, str(checkpoint_path))

            for block in selected_blocks:
                artifact = _phase3_artifact_from_hierarchy(block.hierarchy, checkpoint_path)
                feed_dict = _build_feed_dict(placeholders, artifact, model.is_training)
                probabilities = sess.run(model.prob_logits, feed_dict=feed_dict)
                probabilities = np.asarray(probabilities, dtype=np.float32)

                indices = artifact.block_point_indices.astype(np.int64, copy=False)
                np.add.at(probability_sum, indices, probabilities)
                np.add.at(vote_counts, indices, 1)

                block_confidences = np.max(probabilities, axis=1)
                block_summaries.append(
                    {
                        "order": block.order,
                        "center_point_index": block.candidate.center_point_index,
                        "point_index_range": [int(np.min(indices)), int(np.max(indices))],
                        "mean_confidence": float(np.mean(block_confidences)),
                        "max_confidence": float(np.max(block_confidences)),
                    }
                )

    return probability_sum, vote_counts, {"block_inference_summaries": block_summaries}


def _merge_probability_votes(probability_sum: np.ndarray, vote_counts: np.ndarray) -> dict[str, np.ndarray]:
    covered_indices = np.flatnonzero(vote_counts > 0).astype(np.int64, copy=False)
    if covered_indices.size == 0:
        raise RuntimeError("Merged probability votes are empty.")

    averaged_probabilities = probability_sum[covered_indices] / vote_counts[covered_indices, np.newaxis]
    class_ids = np.argmax(averaged_probabilities, axis=1).astype(np.int32)
    confidences = np.max(averaged_probabilities, axis=1).astype(np.float32)

    return {
        "original_point_indices": covered_indices,
        "probabilities": averaged_probabilities.astype(np.float32, copy=False),
        "class_ids": class_ids,
        "confidences": confidences,
        "vote_counts": vote_counts[covered_indices].astype(np.int32, copy=False),
    }


def _project_subcloud_predictions_to_full_room(
    full_room: StrictRoomTensor,
    sub_room: StrictRoomTensor,
    sub_merged: dict[str, np.ndarray],
) -> dict[str, np.ndarray]:
    covered_sub_indices = sub_merged["original_point_indices"].astype(np.int64, copy=False)
    if covered_sub_indices.size == 0:
        raise RuntimeError("Cannot project empty subcloud predictions to the full room.")

    covered_xyz = sub_room.xyz[covered_sub_indices].astype(np.float64, copy=False)
    tree = cKDTree(covered_xyz)
    _, nearest_predicted = tree.query(full_room.xyz.astype(np.float64, copy=False), k=1)
    nearest_predicted = np.asarray(nearest_predicted, dtype=np.int64).reshape(-1)

    probabilities = sub_merged["probabilities"][nearest_predicted].astype(np.float32, copy=False)
    class_ids = sub_merged["class_ids"][nearest_predicted].astype(np.int32, copy=False)
    confidences = sub_merged["confidences"][nearest_predicted].astype(np.float32, copy=False)
    vote_counts = sub_merged["vote_counts"][nearest_predicted].astype(np.int32, copy=False)

    return {
        "original_point_indices": np.arange(full_room.point_count, dtype=np.int64),
        "probabilities": probabilities,
        "class_ids": class_ids,
        "confidences": confidences,
        "vote_counts": vote_counts,
    }


def _save_phase4_merged_outputs(path: str | Path, merged: dict[str, np.ndarray]) -> Path:
    output_path = Path(path).expanduser().resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(
        output_path,
        probabilities=merged["probabilities"],
        class_ids=merged["class_ids"],
        confidences=merged["confidences"],
        original_point_indices=merged["original_point_indices"],
        vote_counts=merged["vote_counts"],
    )
    return output_path


def _summarize_multiblock_phase4(
    checkpoint: str | Path,
    room_point_count: int,
    merged: dict[str, np.ndarray],
    selection_summary: dict[str, Any],
    inference_summary: dict[str, Any],
    profile_settings: dict[str, Any],
    duration_seconds: float,
) -> dict[str, Any]:
    coverage_ratio = float(merged["original_point_indices"].shape[0] / room_point_count)
    unique_labels, counts = np.unique(merged["class_ids"], return_counts=True)
    return {
        "phase": "4-5-multiblock",
        "status": "success",
        "checkpoint": str(Path(checkpoint).expanduser().resolve()),
        "room_point_count": room_point_count,
        "prediction_count": int(merged["original_point_indices"].shape[0]),
        "coverage_ratio": coverage_ratio,
        "profile_settings": profile_settings,
        "duration_seconds": duration_seconds,
        "selected_block_count": selection_summary["selected_block_count"],
        "candidate_block_count": selection_summary["candidate_block_count"],
        "confidence_stats": {
            "min": float(np.min(merged["confidences"])),
            "max": float(np.max(merged["confidences"])),
            "mean": float(np.mean(merged["confidences"])),
        },
        "class_histogram": {
            str(int(label)): int(count)
            for label, count in zip(unique_labels, counts)
        },
        "vote_count_stats": {
            "min": int(np.min(merged["vote_counts"])),
            "max": int(np.max(merged["vote_counts"])),
            "mean": float(np.mean(merged["vote_counts"])),
        },
        "selection": selection_summary,
        "inference": inference_summary,
    }


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Run deterministic multi-block offline RandLA inference and package merged scene predictions."
    )
    parser.add_argument("--input-room", type=Path, required=True)
    parser.add_argument("--checkpoint", type=Path, required=True)
    parser.add_argument("--num-points", type=int, default=DEFAULT_NUM_POINTS)
    parser.add_argument("--k-neighbors", type=int, default=DEFAULT_K_NEIGHBORS)
    parser.add_argument("--sub-sampling-ratio", type=str, default="4,4,4,4,2")
    parser.add_argument(
        "--profile",
        choices=tuple(sorted(MULTIBLOCK_PROFILES)),
        default=DEFAULT_PROFILE_NAME,
    )
    parser.add_argument("--center-voxel-size", type=float, default=None)
    parser.add_argument("--max-blocks", type=int, default=None)
    parser.add_argument("--coverage-target", type=float, default=None)
    parser.add_argument("--min-new-points", type=int, default=None)
    parser.add_argument(
        "--query-order",
        choices=("distance", "shuffled"),
        default=DEFAULT_QUERY_ORDER,
        help=(
            "Order for points returned by each KD-tree block query. 'distance' matches the "
            "validated 006 custom bridge; 'shuffled' is experimental."
        ),
    )
    parser.add_argument(
        "--preprocess-mode",
        choices=("raw", "s3dis_subsampled"),
        default=DEFAULT_PREPROCESS_MODE,
        help=(
            "Point cloud fed to RandLA. 'raw' preserves the previous dense custom bridge; "
            "'s3dis_subsampled' uses a deterministic 0.04m S3DIS-style subcloud and "
            "projects predictions back to the full room."
        ),
    )
    parser.add_argument(
        "--sub-grid-size",
        type=float,
        default=DEFAULT_S3DIS_SUB_GRID_SIZE,
        help="Grid size in meters for --preprocess-mode s3dis_subsampled.",
    )
    parser.add_argument("--label-space", default="s3dis13")
    parser.add_argument("--merged-phase4-outputs", type=Path, required=True)
    parser.add_argument("--run-summary-json", type=Path, required=True)
    parser.add_argument("--scene-prediction-json", type=Path, required=True)
    parser.add_argument("--scene-summary-json", type=Path, required=True)
    parser.add_argument(
        "--log-dir",
        type=Path,
        default=Path("ml") / "artifacts" / "multiblock_tf1_logs",
    )
    parser.add_argument("--pretty", action="store_true")
    return parser


def _parse_ratio_text(raw: str) -> tuple[int, ...]:
    values = tuple(int(part.strip()) for part in raw.split(",") if part.strip())
    if not values or any(value <= 0 for value in values):
        raise ValueError("sub-sampling ratio must contain positive integers.")
    return values


def main() -> int:
    parser = _build_arg_parser()
    args = parser.parse_args()
    started_at = time.perf_counter()

    _, profile_settings = _resolve_profile_settings(
        profile_name=args.profile,
        coverage_target=args.coverage_target,
        max_blocks=args.max_blocks,
        center_voxel_size=args.center_voxel_size,
        min_new_points=args.min_new_points,
    )

    config = Phase3Config(
        num_points=args.num_points,
        k_neighbors=args.k_neighbors,
        sub_sampling_ratio=_parse_ratio_text(args.sub_sampling_ratio),
    )

    full_room = load_strict_xyzrgb_room_txt(args.input_room)
    if args.preprocess_mode == "s3dis_subsampled":
        inference_room, _ = prepare_s3dis_subsampled_room(full_room, grid_size=args.sub_grid_size)
    else:
        inference_room = full_room
    prepared = prepare_checkpoint_xyzrgb_features(inference_room)

    selected_blocks, selection_summary = select_multiblock_hierarchies(
        room=inference_room,
        prepared=prepared,
        config=config,
        voxel_size=float(profile_settings["center_voxel_size"]),
        max_blocks=int(profile_settings["max_blocks"]),
        coverage_target=float(profile_settings["coverage_target"]),
        min_new_points=int(profile_settings["min_new_points"]),
        query_order=args.query_order,
    )

    probability_sum, vote_counts, inference_summary = _run_multiblock_inference(
        checkpoint=args.checkpoint,
        selected_blocks=selected_blocks,
        room_point_count=inference_room.point_count,
        log_dir=args.log_dir,
    )
    merged = _merge_probability_votes(probability_sum, vote_counts)
    if args.preprocess_mode == "s3dis_subsampled":
        saved_merged = _project_subcloud_predictions_to_full_room(
            full_room=full_room,
            sub_room=inference_room,
            sub_merged=merged,
        )
    else:
        saved_merged = merged
    merged_npz_path = _save_phase4_merged_outputs(args.merged_phase4_outputs, saved_merged)

    run_summary = _summarize_multiblock_phase4(
        checkpoint=args.checkpoint,
        room_point_count=full_room.point_count,
        merged=saved_merged,
        selection_summary=selection_summary,
        inference_summary=inference_summary,
        profile_settings=profile_settings,
        duration_seconds=float(time.perf_counter() - started_at),
    )
    run_summary["preprocess"] = {
        "mode": args.preprocess_mode,
        "sub_grid_size": args.sub_grid_size if args.preprocess_mode == "s3dis_subsampled" else None,
        "inference_point_count": inference_room.point_count,
        "full_room_point_count": full_room.point_count,
        "projected_to_full_room": args.preprocess_mode == "s3dis_subsampled",
    }
    run_summary["compatibility"] = {
        "query_order": args.query_order,
        "matches_006_multiblock_order": args.query_order == "distance",
    }
    run_summary_path = _write_phase4_json(args.run_summary_json, run_summary)

    scene_prediction = package_scene_prediction(
        input_room=args.input_room,
        phase4_outputs_npz=merged_npz_path,
        checkpoint=args.checkpoint,
        label_space=args.label_space,
        chunked_internally=True,
    )
    scene_prediction_path = _write_phase4_json(args.scene_prediction_json, scene_prediction_to_dict(scene_prediction))
    scene_summary_payload = summarize_scene_prediction(scene_prediction)
    scene_summary_path = _write_phase4_json(args.scene_summary_json, scene_summary_payload)

    print(json.dumps(run_summary, indent=2 if args.pretty else None))
    print(f"saved_merged_phase4_outputs={merged_npz_path}")
    print(f"saved_run_summary={run_summary_path}")
    print(f"saved_scene_prediction={scene_prediction_path}")
    print(f"saved_scene_summary={scene_summary_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
