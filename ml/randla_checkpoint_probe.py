from __future__ import annotations

import argparse
import os
from pathlib import Path

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")

import tensorflow as tf


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Inspect a RandLA TensorFlow checkpoint bundle without requiring full inference code."
    )
    parser.add_argument(
        "--checkpoint-dir",
        type=Path,
        required=True,
        help="Directory containing checkpoint, .meta, .index, and .data-* files.",
    )
    parser.add_argument(
        "--snapshot",
        type=str,
        default="",
        help="Optional snapshot basename such as snap-26001. Defaults to tf.train.latest_checkpoint().",
    )
    parser.add_argument(
        "--max-vars",
        type=int,
        default=20,
        help="How many variables to print from the checkpoint.",
    )
    parser.add_argument(
        "--max-placeholder-nodes",
        type=int,
        default=20,
        help="How many placeholder nodes to print from the meta graph.",
    )
    parser.add_argument(
        "--max-interesting-nodes",
        type=int,
        default=60,
        help="How many interesting graph nodes to print from the meta graph.",
    )
    return parser.parse_args()


def resolve_snapshot(checkpoint_dir: Path, snapshot: str) -> Path:
    if snapshot.strip():
        return checkpoint_dir / snapshot.strip()

    latest = tf.train.latest_checkpoint(str(checkpoint_dir))
    if not latest:
        raise RuntimeError(f"No checkpoint snapshot found under {checkpoint_dir}")
    return Path(latest)


def print_checkpoint_summary(snapshot_path: Path, max_vars: int) -> None:
    variables = tf.train.list_variables(str(snapshot_path))
    print("checkpoint_summary:")
    print(f"  snapshot={snapshot_path}")
    print(f"  variable_count={len(variables)}")
    print("  first_variables:")
    for name, shape in variables[:max_vars]:
        print(f"    - {name}: {shape}")

    interesting = [
        (name, shape)
        for name, shape in variables
        if any(token in name.lower() for token in ("fc", "logit", "decoder", "encoder", "feature"))
    ]
    if interesting:
        print("  interesting_variables:")
        for name, shape in interesting[:max_vars]:
            print(f"    - {name}: {shape}")


def _shape_from_node(node: tf.compat.v1.NodeDef) -> list[int | str] | None:
    if "shape" not in node.attr:
        return None

    dims: list[int | str] = []
    for dim in node.attr["shape"].shape.dim:
        if dim.size >= 0:
            dims.append(dim.size)
        else:
            dims.append("?")
    return dims


def print_meta_summary(snapshot_path: Path, max_placeholders: int, max_interesting_nodes: int) -> None:
    meta_path = Path(f"{snapshot_path}.meta")
    if not meta_path.is_file():
        raise RuntimeError(f"Meta graph missing: {meta_path}")

    meta = tf.compat.v1.MetaGraphDef()
    meta.ParseFromString(meta_path.read_bytes())

    placeholders = [node for node in meta.graph_def.node if node.op == "Placeholder"]
    interesting_nodes = [
        node.name
        for node in meta.graph_def.node
        if any(token in node.name.lower() for token in ("input", "feature", "label", "xyz", "neighbor", "pool"))
    ]

    print("meta_graph_summary:")
    print(f"  meta_path={meta_path}")
    print(f"  node_count={len(meta.graph_def.node)}")
    print(f"  placeholder_count={len(placeholders)}")
    print("  placeholders:")
    for node in placeholders[:max_placeholders]:
        shape = _shape_from_node(node)
        dtype = node.attr["dtype"].type if "dtype" in node.attr else None
        print(f"    - {node.name}: shape={shape}, dtype_enum={dtype}")

    print("  interesting_nodes:")
    for name in interesting_nodes[:max_interesting_nodes]:
        print(f"    - {name}")


def try_import_meta_graph(snapshot_path: Path) -> None:
    meta_path = Path(f"{snapshot_path}.meta")
    tf.compat.v1.disable_eager_execution()
    print("meta_graph_import_attempt:")
    graph = tf.Graph()
    try:
        with graph.as_default():
            tf.compat.v1.train.import_meta_graph(str(meta_path), clear_devices=True)
        print("  status=success")
    except Exception as exc:  # noqa: BLE001 - diagnostic script
        print("  status=failed")
        print(f"  error={type(exc).__name__}: {exc}")


def main() -> int:
    args = parse_args()
    checkpoint_dir = args.checkpoint_dir.resolve()

    if not checkpoint_dir.is_dir():
        raise RuntimeError(f"Checkpoint directory not found: {checkpoint_dir}")

    snapshot_path = resolve_snapshot(checkpoint_dir, args.snapshot)

    print(f"tensorflow_version={tf.__version__}")
    print(f"checkpoint_dir={checkpoint_dir}")
    print_checkpoint_summary(snapshot_path, args.max_vars)
    print_meta_summary(snapshot_path, args.max_placeholder_nodes, args.max_interesting_nodes)
    try_import_meta_graph(snapshot_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
