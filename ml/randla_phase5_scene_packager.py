"""
Phase 5 packager for the custom RandLA bridge.

This script converts offline phase-4 per-point predictions into a stable
scene-level response shaped like the existing RandLA worker contract.

Current scope:
- preserve original point identity from phase 4
- merge duplicate point predictions deterministically if they appear
- stamp full-scene point_count from the source room
- emit JSON compatible with RandLaScenePrediction

Current limitation:
- coverage may still be partial because phase 4 currently runs on one sampled
  block instead of a merged full-room vote pass
"""

from __future__ import annotations

import argparse
import json
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np

from ml.randla_custom_bridge import load_strict_xyzrgb_room_txt


DEFAULT_SCHEMA_VERSION = "1.1.0"
DEFAULT_LABEL_SPACE = "s3dis13"


@dataclass(frozen=True)
class WorkerPredictionRow:
    point_index: int
    class_id: int
    confidence: float


@dataclass(frozen=True)
class PackagedScenePrediction:
    schema_version: str
    label_space: str
    point_count: int
    checkpoint_area: str
    checkpoint_snapshot: str
    chunked_internally: bool
    predictions: tuple[WorkerPredictionRow, ...]


def _parse_checkpoint_identity(checkpoint_path: str | Path) -> tuple[str, str]:
    checkpoint = Path(checkpoint_path).expanduser().resolve()
    area = checkpoint.parent.name
    snapshot = checkpoint.name
    if not area or not snapshot:
        raise RuntimeError(f"Could not resolve checkpoint identity from: {checkpoint}")
    return area, snapshot


def _load_phase4_outputs(path: str | Path) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    npz_path = Path(path).expanduser().resolve()
    if not npz_path.is_file():
        raise RuntimeError(f"Phase-4 output artifact not found: {npz_path}")

    data = np.load(npz_path)
    required = {"class_ids", "confidences", "original_point_indices"}
    missing = sorted(required - set(data.files))
    if missing:
        raise RuntimeError(f"Phase-4 output artifact is missing required arrays: {missing}")

    class_ids = np.asarray(data["class_ids"], dtype=np.int32)
    confidences = np.asarray(data["confidences"], dtype=np.float32)
    point_indices = np.asarray(data["original_point_indices"], dtype=np.int64)

    if class_ids.ndim != 1 or confidences.ndim != 1 or point_indices.ndim != 1:
        raise RuntimeError("Phase-4 arrays must be one-dimensional.")
    if not (len(class_ids) == len(confidences) == len(point_indices)):
        raise RuntimeError("Phase-4 arrays must have matching lengths.")

    return class_ids, confidences, point_indices


def _merge_predictions(
    point_indices: np.ndarray,
    class_ids: np.ndarray,
    confidences: np.ndarray,
) -> tuple[WorkerPredictionRow, ...]:
    grouped: dict[int, tuple[int, float]] = {}

    for point_index, class_id, confidence in zip(point_indices, class_ids, confidences):
        key = int(point_index)
        candidate = (int(class_id), float(confidence))
        if key not in grouped:
            grouped[key] = candidate
            continue

        existing_class_id, existing_confidence = grouped[key]
        if candidate[1] > existing_confidence:
            grouped[key] = candidate
        elif candidate[1] == existing_confidence and candidate[0] < existing_class_id:
            grouped[key] = candidate

    merged_rows = tuple(
        WorkerPredictionRow(
            point_index=point_index,
            class_id=grouped[point_index][0],
            confidence=grouped[point_index][1],
        )
        for point_index in sorted(grouped)
    )
    return merged_rows


def package_scene_prediction(
    input_room: str | Path,
    phase4_outputs_npz: str | Path,
    checkpoint: str | Path,
    label_space: str = DEFAULT_LABEL_SPACE,
    chunked_internally: bool = True,
) -> PackagedScenePrediction:
    room = load_strict_xyzrgb_room_txt(input_room)
    class_ids, confidences, point_indices = _load_phase4_outputs(phase4_outputs_npz)
    merged_rows = _merge_predictions(point_indices, class_ids, confidences)
    checkpoint_area, checkpoint_snapshot = _parse_checkpoint_identity(checkpoint)

    for row in merged_rows:
        if row.point_index < 0 or row.point_index >= room.point_count:
            raise RuntimeError(
                f"Packaged point_index {row.point_index} is outside room point_count {room.point_count}."
            )
        if not np.isfinite(row.confidence):
            raise RuntimeError(f"Packaged confidence for point {row.point_index} is non-finite.")

    return PackagedScenePrediction(
        schema_version=DEFAULT_SCHEMA_VERSION,
        label_space=label_space.strip() or DEFAULT_LABEL_SPACE,
        point_count=room.point_count,
        checkpoint_area=checkpoint_area,
        checkpoint_snapshot=checkpoint_snapshot,
        chunked_internally=chunked_internally,
        predictions=merged_rows,
    )


def scene_prediction_to_dict(scene_prediction: PackagedScenePrediction) -> dict[str, Any]:
    return {
        "schema_version": scene_prediction.schema_version,
        "label_space": scene_prediction.label_space,
        "point_count": scene_prediction.point_count,
        "checkpoint_area": scene_prediction.checkpoint_area,
        "checkpoint_snapshot": scene_prediction.checkpoint_snapshot,
        "chunked_internally": scene_prediction.chunked_internally,
        "predictions": [
            {
                "point_index": row.point_index,
                "class_id": row.class_id,
                "confidence": row.confidence,
            }
            for row in scene_prediction.predictions
        ],
    }


def summarize_scene_prediction(scene_prediction: PackagedScenePrediction) -> dict[str, Any]:
    prediction_count = len(scene_prediction.predictions)
    coverage_ratio = prediction_count / float(scene_prediction.point_count) if scene_prediction.point_count else 0.0
    confidence_values = np.asarray([row.confidence for row in scene_prediction.predictions], dtype=np.float32)
    class_ids = np.asarray([row.class_id for row in scene_prediction.predictions], dtype=np.int32)
    unique_labels, counts = np.unique(class_ids, return_counts=True) if prediction_count else (np.array([]), np.array([]))

    return {
        "phase": 5,
        "status": "success",
        "schema_version": scene_prediction.schema_version,
        "label_space": scene_prediction.label_space,
        "point_count": scene_prediction.point_count,
        "prediction_count": prediction_count,
        "coverage_ratio": coverage_ratio,
        "checkpoint_area": scene_prediction.checkpoint_area,
        "checkpoint_snapshot": scene_prediction.checkpoint_snapshot,
        "chunked_internally": scene_prediction.chunked_internally,
        "partial_coverage": prediction_count != scene_prediction.point_count,
        "confidence_stats": {
            "min": float(np.min(confidence_values)) if prediction_count else 0.0,
            "max": float(np.max(confidence_values)) if prediction_count else 0.0,
            "mean": float(np.mean(confidence_values)) if prediction_count else 0.0,
        },
        "class_histogram": {
            str(int(label)): int(count)
            for label, count in zip(unique_labels, counts)
        },
        "point_index_range": [
            int(scene_prediction.predictions[0].point_index) if prediction_count else -1,
            int(scene_prediction.predictions[-1].point_index) if prediction_count else -1,
        ],
    }


def _write_json(path: str | Path, payload: dict[str, Any]) -> Path:
    output_path = Path(path).expanduser().resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return output_path


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Package offline phase-4 RandLA predictions into a worker-contract-ready scene prediction JSON."
    )
    parser.add_argument(
        "--input-room",
        type=Path,
        required=True,
        help="Path to the strict office_1-style room TXT used as the source room identity.",
    )
    parser.add_argument(
        "--phase4-outputs",
        type=Path,
        required=True,
        help="Phase-4 NPZ containing class_ids, confidences, and original_point_indices.",
    )
    parser.add_argument(
        "--checkpoint",
        type=Path,
        required=True,
        help="Checkpoint basename such as Trained Model/RandLA-Net/Area_1/snap-26001.",
    )
    parser.add_argument(
        "--label-space",
        default=DEFAULT_LABEL_SPACE,
        help=f"Label space string to stamp into the packaged response. Default: {DEFAULT_LABEL_SPACE}.",
    )
    parser.add_argument(
        "--scene-prediction-json",
        type=Path,
        required=True,
        help="Output JSON path for the worker-contract-ready scene prediction object.",
    )
    parser.add_argument(
        "--summary-json",
        type=Path,
        default=None,
        help="Optional JSON path for a packaging summary.",
    )
    parser.add_argument(
        "--pretty",
        action="store_true",
        help="Pretty-print the summary to stdout.",
    )
    return parser


def main() -> int:
    parser = _build_arg_parser()
    args = parser.parse_args()

    scene_prediction = package_scene_prediction(
        input_room=args.input_room,
        phase4_outputs_npz=args.phase4_outputs,
        checkpoint=args.checkpoint,
        label_space=args.label_space,
        chunked_internally=True,
    )

    scene_payload = scene_prediction_to_dict(scene_prediction)
    summary_payload = summarize_scene_prediction(scene_prediction)

    scene_path = _write_json(args.scene_prediction_json, scene_payload)
    summary_path: Path | None = None
    if args.summary_json:
        summary_path = _write_json(args.summary_json, summary_payload)

    print(json.dumps(summary_payload, indent=2 if args.pretty else None))
    print(f"saved_scene_prediction={scene_path}")
    if summary_path is not None:
        print(f"saved_summary={summary_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
