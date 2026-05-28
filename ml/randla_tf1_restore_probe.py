from __future__ import annotations

import argparse
import os
from pathlib import Path

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")

import tensorflow as tf


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Attempt a TensorFlow 1.x style RandLA checkpoint restore and print graph basics."
    )
    parser.add_argument(
        "--checkpoint",
        type=Path,
        required=True,
        help="Checkpoint basename such as Trained Model/RandLA-Net/Area_1/snap-26001",
    )
    parser.add_argument(
        "--max-placeholders",
        type=int,
        default=20,
        help="How many placeholder tensors to print.",
    )
    parser.add_argument(
        "--max-vars",
        type=int,
        default=10,
        help="How many restored global variables to print.",
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()
    checkpoint = args.checkpoint.resolve()
    meta_path = Path(f"{checkpoint}.meta")
    if not meta_path.is_file():
        raise RuntimeError(f"Meta file not found: {meta_path}")

    print(f"tf_version={tf.__version__}")
    print(f"checkpoint={checkpoint}")
    print(f"meta_exists={meta_path.is_file()}")

    graph = tf.Graph()
    with graph.as_default():
        saver = tf.compat.v1.train.import_meta_graph(str(meta_path), clear_devices=True)
        print("meta_import=success")

        placeholders = [op for op in graph.get_operations() if op.type == "Placeholder"]
        print(f"placeholder_count={len(placeholders)}")
        for op in placeholders[: args.max_placeholders]:
            tensor = op.outputs[0]
            print(f"placeholder {op.name} shape={tensor.shape} dtype={tensor.dtype.name}")

        with tf.compat.v1.Session(graph=graph) as sess:
            saver.restore(sess, str(checkpoint))
            print("restore=success")
            global_vars = tf.compat.v1.global_variables()
            print(f"global_var_count={len(global_vars)}")
            for var in global_vars[: args.max_vars]:
                print(f"var {var.name} shape={var.shape}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
