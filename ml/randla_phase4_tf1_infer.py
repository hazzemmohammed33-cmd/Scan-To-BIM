"""
Phase 4 offline TF1 inference for the custom RandLA bridge.

This script:
- loads a phase-3 `.npz` hierarchy artifact
- rebuilds the official RandLA graph with explicit placeholders
- restores the TF1 checkpoint weights
- runs one forward pass fully offline
- writes a summary plus optional prediction artifacts

It intentionally does not modify the worker or the C# pipeline path yet.
"""

from __future__ import annotations

import argparse
import importlib
import json
import os
import sys
import types
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")
os.environ.setdefault("CUDA_VISIBLE_DEVICES", "-1")

import tensorflow as tf

tf.compat.v1.disable_eager_execution()


DEFAULT_NUM_CLASSES = 13
DEFAULT_D_OUT = (16, 64, 128, 256, 512)


@dataclass(frozen=True)
class Phase3NpzArtifact:
    source_path: Path
    block_features: np.ndarray
    block_point_indices: np.ndarray
    xyz_layers: tuple[np.ndarray, ...]
    neigh_idx_layers: tuple[np.ndarray, ...]
    sub_idx_layers: tuple[np.ndarray, ...]
    interp_idx_layers: tuple[np.ndarray, ...]

    @property
    def num_layers(self) -> int:
        return len(self.xyz_layers)

    @property
    def num_points(self) -> int:
        return int(self.block_features.shape[0])


@dataclass(frozen=True)
class RebuiltInputPlaceholders:
    flat_inputs: list[tf.Tensor]
    xyz: tuple[tf.Tensor, ...]
    neigh_idx: tuple[tf.Tensor, ...]
    sub_idx: tuple[tf.Tensor, ...]
    interp_idx: tuple[tf.Tensor, ...]
    features: tf.Tensor
    labels: tf.Tensor
    input_inds: tf.Tensor
    cloud_inds: tf.Tensor


@dataclass(frozen=True)
class Phase4Result:
    checkpoint: Path
    phase3_artifact: Path
    logits: np.ndarray
    probabilities: np.ndarray
    class_ids: np.ndarray
    confidences: np.ndarray
    original_point_indices: np.ndarray
    output_tensor_name: str


class DummyS3DISDataset:
    def __init__(self, flat_inputs: list[tf.Tensor]) -> None:
        self.flat_inputs = flat_inputs
        self.name = "S3DIS"
        self.ignored_labels = np.array([], dtype=np.int32)
        self.val_split = "Area_1"


class DummyS3DISConfig:
    def __init__(self, artifact: Phase3NpzArtifact, log_dir: Path) -> None:
        self.num_layers = artifact.num_layers
        self.num_points = artifact.num_points
        self.num_classes = DEFAULT_NUM_CLASSES
        self.sub_sampling_ratio = [4, 4, 4, 4, 2][: artifact.num_layers]
        self.d_out = list(DEFAULT_D_OUT[: artifact.num_layers])
        self.learning_rate = 1e-2
        self.ignored_label_inds: list[int] = []
        self.train_sum_dir = str(log_dir)
        self.saving = False
        self.saving_path = None
        self.batch_size = 1
        self.val_batch_size = 1


def _official_reference_dir() -> Path:
    return Path("tmp") / "randla_official_reference" / "RandLA-Net"


def _install_helper_tool_shim() -> None:
    module = types.ModuleType("helper_tool")

    class DataProcessing:
        @staticmethod
        def get_class_weights(dataset_name: str) -> np.ndarray:
            if dataset_name != "S3DIS":
                raise ValueError(f"Only S3DIS-style class weights are supported here, got '{dataset_name}'.")

            num_per_class = np.array(
                [
                    3370714,
                    2856755,
                    4919229,
                    318158,
                    375640,
                    478001,
                    974733,
                    650464,
                    791496,
                    88727,
                    1284130,
                    229758,
                    2272837,
                ],
                dtype=np.int32,
            )
            weight = num_per_class / float(np.sum(num_per_class))
            ce_label_weight = 1.0 / (weight + 0.02)
            return np.expand_dims(ce_label_weight, axis=0)

    module.DataProcessing = DataProcessing
    sys.modules["helper_tool"] = module


def _load_official_network():
    reference_dir = _official_reference_dir().resolve()
    if not reference_dir.is_dir():
        raise RuntimeError(f"Official RandLA reference directory not found: {reference_dir}")

    if str(reference_dir) not in sys.path:
        sys.path.insert(0, str(reference_dir))

    _install_helper_tool_shim()
    if "RandLANet" in sys.modules:
        del sys.modules["RandLANet"]
    return importlib.import_module("RandLANet")


def _load_phase3_npz(path: str | Path) -> Phase3NpzArtifact:
    npz_path = Path(path).expanduser().resolve()
    if not npz_path.is_file():
        raise RuntimeError(f"Phase-3 artifact not found: {npz_path}")

    data = np.load(npz_path)
    required = {"block_features", "block_point_indices"}
    missing = sorted(required - set(data.files))
    if missing:
        raise RuntimeError(f"Phase-3 artifact is missing required arrays: {missing}")

    xyz_layers: list[np.ndarray] = []
    neigh_idx_layers: list[np.ndarray] = []
    sub_idx_layers: list[np.ndarray] = []
    interp_idx_layers: list[np.ndarray] = []

    layer_index = 0
    while f"xyz_{layer_index}" in data.files:
        xyz_layers.append(np.asarray(data[f"xyz_{layer_index}"], dtype=np.float32))
        neigh_idx_layers.append(np.asarray(data[f"neigh_idx_{layer_index}"], dtype=np.int32))
        sub_idx_layers.append(np.asarray(data[f"sub_idx_{layer_index}"], dtype=np.int32))
        interp_idx_layers.append(np.asarray(data[f"interp_idx_{layer_index}"], dtype=np.int32))
        layer_index += 1

    if not xyz_layers:
        raise RuntimeError(f"Phase-3 artifact does not contain any hierarchy layers: {npz_path}")

    return Phase3NpzArtifact(
        source_path=npz_path,
        block_features=np.asarray(data["block_features"], dtype=np.float32),
        block_point_indices=np.asarray(data["block_point_indices"], dtype=np.int64),
        xyz_layers=tuple(xyz_layers),
        neigh_idx_layers=tuple(neigh_idx_layers),
        sub_idx_layers=tuple(sub_idx_layers),
        interp_idx_layers=tuple(interp_idx_layers),
    )


def _make_placeholders(artifact: Phase3NpzArtifact) -> RebuiltInputPlaceholders:
    xyz_tensors: list[tf.Tensor] = []
    neigh_tensors: list[tf.Tensor] = []
    sub_tensors: list[tf.Tensor] = []
    interp_tensors: list[tf.Tensor] = []

    for layer_index in range(artifact.num_layers):
        xyz_shape = artifact.xyz_layers[layer_index].shape
        neigh_shape = artifact.neigh_idx_layers[layer_index].shape
        sub_shape = artifact.sub_idx_layers[layer_index].shape
        interp_shape = artifact.interp_idx_layers[layer_index].shape

        xyz_tensors.append(
            tf.compat.v1.placeholder(
                tf.float32,
                shape=[1, xyz_shape[0], xyz_shape[1]],
                name=f"phase4_xyz_{layer_index}",
            )
        )
        neigh_tensors.append(
            tf.compat.v1.placeholder(
                tf.int32,
                shape=[1, neigh_shape[0], neigh_shape[1]],
                name=f"phase4_neigh_idx_{layer_index}",
            )
        )
        sub_tensors.append(
            tf.compat.v1.placeholder(
                tf.int32,
                shape=[1, sub_shape[0], sub_shape[1]],
                name=f"phase4_sub_idx_{layer_index}",
            )
        )
        interp_tensors.append(
            tf.compat.v1.placeholder(
                tf.int32,
                shape=[1, interp_shape[0], interp_shape[1]],
                name=f"phase4_interp_idx_{layer_index}",
            )
        )

    features = tf.compat.v1.placeholder(
        tf.float32,
        shape=[1, artifact.block_features.shape[0], artifact.block_features.shape[1]],
        name="phase4_features",
    )
    labels = tf.compat.v1.placeholder(
        tf.int32,
        shape=[1, artifact.block_features.shape[0]],
        name="phase4_labels",
    )
    input_inds = tf.compat.v1.placeholder(
        tf.int32,
        shape=[1, artifact.block_features.shape[0]],
        name="phase4_input_inds",
    )
    cloud_inds = tf.compat.v1.placeholder(
        tf.int32,
        shape=[1, 1],
        name="phase4_cloud_inds",
    )

    flat_inputs = xyz_tensors + neigh_tensors + sub_tensors + interp_tensors + [features, labels, input_inds, cloud_inds]
    return RebuiltInputPlaceholders(
        flat_inputs=flat_inputs,
        xyz=tuple(xyz_tensors),
        neigh_idx=tuple(neigh_tensors),
        sub_idx=tuple(sub_tensors),
        interp_idx=tuple(interp_tensors),
        features=features,
        labels=labels,
        input_inds=input_inds,
        cloud_inds=cloud_inds,
    )


def _build_feed_dict(placeholders: RebuiltInputPlaceholders, artifact: Phase3NpzArtifact, is_training: tf.Tensor) -> dict[tf.Tensor, Any]:
    dummy_labels = np.zeros((1, artifact.num_points), dtype=np.int32)
    input_inds = artifact.block_point_indices.astype(np.int32, copy=False).reshape(1, -1)
    cloud_inds = np.zeros((1, 1), dtype=np.int32)

    feed_dict: dict[tf.Tensor, Any] = {
        placeholders.features: artifact.block_features[np.newaxis, ...].astype(np.float32, copy=False),
        placeholders.labels: dummy_labels,
        placeholders.input_inds: input_inds,
        placeholders.cloud_inds: cloud_inds,
        is_training: False,
    }

    for layer_index in range(artifact.num_layers):
        feed_dict[placeholders.xyz[layer_index]] = artifact.xyz_layers[layer_index][np.newaxis, ...].astype(np.float32, copy=False)
        feed_dict[placeholders.neigh_idx[layer_index]] = artifact.neigh_idx_layers[layer_index][np.newaxis, ...].astype(np.int32, copy=False)
        feed_dict[placeholders.sub_idx[layer_index]] = artifact.sub_idx_layers[layer_index][np.newaxis, ...].astype(np.int32, copy=False)
        feed_dict[placeholders.interp_idx[layer_index]] = artifact.interp_idx_layers[layer_index][np.newaxis, ...].astype(np.int32, copy=False)

    return feed_dict


def run_phase4_inference(checkpoint: str | Path, phase3_npz: str | Path, log_dir: str | Path) -> Phase4Result:
    checkpoint_path = Path(checkpoint).expanduser().resolve()
    meta_path = Path(f"{checkpoint_path}.meta")
    if not meta_path.is_file():
        raise RuntimeError(f"Checkpoint meta file not found: {meta_path}")

    artifact = _load_phase3_npz(phase3_npz)
    randla_module = _load_official_network()
    placeholders = _make_placeholders(artifact)
    dataset = DummyS3DISDataset(placeholders.flat_inputs)
    config = DummyS3DISConfig(artifact, Path(log_dir).expanduser().resolve())

    graph = tf.Graph()
    with graph.as_default():
        placeholders = _make_placeholders(artifact)
        dataset = DummyS3DISDataset(placeholders.flat_inputs)
        model = randla_module.Network(dataset, config)
        saver = model.saver

        with model.sess as sess:
            saver.restore(sess, str(checkpoint_path))
            feed_dict = _build_feed_dict(placeholders, artifact, model.is_training)
            logits, probabilities = sess.run([model.logits, model.prob_logits], feed_dict=feed_dict)

    logits = np.asarray(logits, dtype=np.float32)
    probabilities = np.asarray(probabilities, dtype=np.float32)
    class_ids = np.argmax(probabilities, axis=1).astype(np.int32)
    confidences = np.max(probabilities, axis=1).astype(np.float32)

    return Phase4Result(
        checkpoint=checkpoint_path,
        phase3_artifact=artifact.source_path,
        logits=logits,
        probabilities=probabilities,
        class_ids=class_ids,
        confidences=confidences,
        original_point_indices=artifact.block_point_indices.astype(np.int64, copy=False),
        output_tensor_name=model.prob_logits.name,
    )


def _class_histogram(class_ids: np.ndarray) -> dict[str, int]:
    unique, counts = np.unique(class_ids, return_counts=True)
    return {str(int(label)): int(count) for label, count in zip(unique, counts)}


def summarize_phase4_result(result: Phase4Result) -> dict[str, Any]:
    return {
        "phase": 4,
        "status": "success",
        "checkpoint": str(result.checkpoint),
        "phase3_artifact": str(result.phase3_artifact),
        "point_count": int(result.original_point_indices.shape[0]),
        "class_count": int(result.probabilities.shape[1]),
        "logits_shape": list(result.logits.shape),
        "probabilities_shape": list(result.probabilities.shape),
        "output_tensor_name": result.output_tensor_name,
        "confidence_stats": {
            "min": float(np.min(result.confidences)),
            "max": float(np.max(result.confidences)),
            "mean": float(np.mean(result.confidences)),
        },
        "class_histogram": _class_histogram(result.class_ids),
        "original_point_index_range": [
            int(np.min(result.original_point_indices)),
            int(np.max(result.original_point_indices)),
        ],
    }


def save_phase4_npz(output_path: str | Path, result: Phase4Result) -> Path:
    path = Path(output_path).expanduser().resolve()
    path.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(
        path,
        logits=result.logits.astype(np.float32, copy=False),
        probabilities=result.probabilities.astype(np.float32, copy=False),
        class_ids=result.class_ids.astype(np.int32, copy=False),
        confidences=result.confidences.astype(np.float32, copy=False),
        original_point_indices=result.original_point_indices.astype(np.int64, copy=False),
    )
    return path


def save_phase4_predictions_json(output_path: str | Path, result: Phase4Result) -> Path:
    path = Path(output_path).expanduser().resolve()
    path.parent.mkdir(parents=True, exist_ok=True)

    predictions = []
    for point_index, class_id, confidence in zip(
        result.original_point_indices,
        result.class_ids,
        result.confidences,
    ):
        predictions.append(
            {
                "point_index": int(point_index),
                "class_id": int(class_id),
                "confidence": float(confidence),
            }
        )

    payload = {
        "phase": 4,
        "checkpoint": str(result.checkpoint),
        "phase3_artifact": str(result.phase3_artifact),
        "prediction_count": len(predictions),
        "predictions": predictions,
    }
    path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return path


def _write_json(path: str | Path, payload: dict[str, Any]) -> Path:
    output_path = Path(path).expanduser().resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return output_path


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Run one offline TF1 RandLA inference pass on a phase-3 custom-bridge artifact."
    )
    parser.add_argument(
        "--checkpoint",
        type=Path,
        required=True,
        help="Checkpoint basename such as Trained Model/RandLA-Net/Area_1/snap-26001",
    )
    parser.add_argument(
        "--phase3-npz",
        type=Path,
        required=True,
        help="Phase-3 hierarchy artifact produced by ml.randla_phase3_builder.",
    )
    parser.add_argument(
        "--summary-json",
        type=Path,
        default=None,
        help="Optional JSON path for the phase-4 summary.",
    )
    parser.add_argument(
        "--output-npz",
        type=Path,
        default=None,
        help="Optional NPZ path for logits, probabilities, class_ids, confidences, and original point indices.",
    )
    parser.add_argument(
        "--predictions-json",
        type=Path,
        default=None,
        help="Optional JSON path for per-point class_id/confidence rows keyed by original point index.",
    )
    parser.add_argument(
        "--log-dir",
        type=Path,
        default=Path("ml") / "artifacts" / "phase4_tf1_logs",
        help="Directory used by the rebuilt official RandLA graph for TensorBoard/log files.",
    )
    parser.add_argument(
        "--pretty",
        action="store_true",
        help="Pretty-print the JSON summary to stdout.",
    )
    return parser


def main() -> int:
    parser = _build_arg_parser()
    args = parser.parse_args()

    result = run_phase4_inference(args.checkpoint, args.phase3_npz, args.log_dir)
    summary = summarize_phase4_result(result)

    summary_path: Path | None = None
    output_npz_path: Path | None = None
    predictions_path: Path | None = None
    if args.summary_json:
        summary_path = _write_json(args.summary_json, summary)
    if args.output_npz:
        output_npz_path = save_phase4_npz(args.output_npz, result)
    if args.predictions_json:
        predictions_path = save_phase4_predictions_json(args.predictions_json, result)

    print(json.dumps(summary, indent=2 if args.pretty else None))
    if summary_path is not None:
        print(f"saved_summary={summary_path}")
    if output_npz_path is not None:
        print(f"saved_npz={output_npz_path}")
    if predictions_path is not None:
        print(f"saved_predictions={predictions_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
