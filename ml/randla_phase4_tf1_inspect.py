"""
Phase 4 inspection helper for the custom RandLA bridge.

This script reports:
- checkpoint bundle / meta-graph basics
- phase-3 artifact tensor shapes
- the explicit placeholder feed shapes that `randla_phase4_tf1_infer.py` will use
"""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
from typing import Any

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")

import tensorflow as tf

try:
    from ml.randla_phase4_tf1_infer import _load_phase3_npz
except ModuleNotFoundError:
    from randla_phase4_tf1_infer import _load_phase3_npz


def _shape_from_node(node: tf.compat.v1.NodeDef) -> list[int | str] | None:
    if "shape" not in node.attr:
        return None

    dims: list[int | str] = []
    for dim in node.attr["shape"].shape.dim:
        dims.append(dim.size if dim.size >= 0 else "?")
    return dims


def inspect_phase4(checkpoint: str | Path, phase3_npz: str | Path) -> dict[str, Any]:
    checkpoint_path = Path(checkpoint).expanduser().resolve()
    meta_path = Path(f"{checkpoint_path}.meta")
    if not meta_path.is_file():
        raise RuntimeError(f"Checkpoint meta file not found: {meta_path}")

    artifact = _load_phase3_npz(phase3_npz)
    meta = tf.compat.v1.MetaGraphDef()
    meta.ParseFromString(meta_path.read_bytes())
    placeholders = [node for node in meta.graph_def.node if node.op == "Placeholder"]

    explicit_feed = {
        "xyz": [list(layer.shape) for layer in artifact.xyz_layers],
        "neigh_idx": [list(layer.shape) for layer in artifact.neigh_idx_layers],
        "sub_idx": [list(layer.shape) for layer in artifact.sub_idx_layers],
        "interp_idx": [list(layer.shape) for layer in artifact.interp_idx_layers],
        "features": list(artifact.block_features.shape),
        "labels": [artifact.num_points],
        "input_inds": [artifact.num_points],
        "cloud_inds": [1],
    }

    return {
        "phase": 4,
        "checkpoint": str(checkpoint_path),
        "phase3_artifact": str(artifact.source_path),
        "meta_graph": {
            "node_count": len(meta.graph_def.node),
            "placeholder_count": len(placeholders),
            "placeholders": [
                {
                    "name": node.name,
                    "shape": _shape_from_node(node),
                    "dtype_enum": node.attr["dtype"].type if "dtype" in node.attr else None,
                }
                for node in placeholders
            ],
        },
        "phase3_artifact_shapes": {
            "block_features": list(artifact.block_features.shape),
            "block_point_indices": list(artifact.block_point_indices.shape),
            "xyz_layers": [list(layer.shape) for layer in artifact.xyz_layers],
            "neigh_idx_layers": [list(layer.shape) for layer in artifact.neigh_idx_layers],
            "sub_idx_layers": [list(layer.shape) for layer in artifact.sub_idx_layers],
            "interp_idx_layers": [list(layer.shape) for layer in artifact.interp_idx_layers],
        },
        "explicit_placeholder_feed_plan": explicit_feed,
    }


def _write_json(path: str | Path, payload: dict[str, Any]) -> Path:
    output_path = Path(path).expanduser().resolve()
    output_path.parent.mkdir(parents=True, exist_ok=True)
    output_path.write_text(json.dumps(payload, indent=2), encoding="utf-8")
    return output_path


def _build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Inspect the TF1 checkpoint and the phase-3 hierarchy artifact before offline RandLA inference."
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
        help="Optional JSON path for saving the inspection summary.",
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
    summary = inspect_phase4(args.checkpoint, args.phase3_npz)

    summary_path: Path | None = None
    if args.summary_json:
        summary_path = _write_json(args.summary_json, summary)

    print(json.dumps(summary, indent=2 if args.pretty else None))
    if summary_path is not None:
        print(f"saved_summary={summary_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
