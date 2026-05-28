"""Run an official-style RandLA S3DIS observation pass for one annotated room.

This keeps the official RandLA network and S3DIS voting behavior, but replaces
old compiled helper imports with Python fallbacks so the path can run on the
local Windows TF1 environment.
"""

from __future__ import annotations

import argparse
import json
import os
import sys
import types
from collections import Counter
from dataclasses import dataclass
from pathlib import Path
from typing import Any

import numpy as np
from scipy.spatial import cKDTree
from sklearn.neighbors import KDTree

os.environ.setdefault("TF_CPP_MIN_LOG_LEVEL", "2")
os.environ.setdefault("CUDA_VISIBLE_DEVICES", "-1")

import tensorflow as tf

tf.compat.v1.disable_eager_execution()


S3DIS_LABELS = {
    0: "ceiling",
    1: "floor",
    2: "wall",
    3: "beam",
    4: "column",
    5: "window",
    6: "door",
    7: "table",
    8: "chair",
    9: "sofa",
    10: "bookcase",
    11: "board",
    12: "clutter",
}
S3DIS_CLASS_TO_ID = {name: class_id for class_id, name in S3DIS_LABELS.items()}
PALETTE = {
    0: (180, 180, 180),
    1: (220, 220, 60),
    2: (220, 60, 60),
    3: (255, 140, 0),
    4: (0, 180, 220),
    5: (80, 160, 255),
    6: (150, 90, 40),
    7: (160, 80, 200),
    8: (70, 200, 100),
    9: (255, 120, 180),
    10: (120, 100, 60),
    11: (40, 220, 220),
    12: (110, 110, 110),
}


@dataclass(frozen=True)
class PreparedRoom:
    name: str
    xyz: np.ndarray
    colors: np.ndarray
    labels: np.ndarray
    xyz_min: np.ndarray
    sub_xyz: np.ndarray
    sub_colors: np.ndarray
    sub_labels: np.ndarray
    proj_idx: np.ndarray


class OfficialS3DISConfig:
    k_n = 16
    num_layers = 5
    num_points = 40960
    num_classes = 13
    sub_grid_size = 0.04
    batch_size = 1
    val_batch_size = 4
    train_steps = 1
    val_steps = 20
    sub_sampling_ratio = [4, 4, 4, 4, 2]
    d_out = [16, 64, 128, 256, 512]
    noise_init = 3.5
    max_epoch = 100
    learning_rate = 1e-2
    lr_decays = {i: 0.95 for i in range(0, 500)}
    train_sum_dir = "train_log"
    saving = False
    saving_path = None
    ignored_label_inds: list[int] = []


def _official_reference_dir() -> Path:
    return (Path("tmp") / "randla_official_reference" / "RandLA-Net").resolve()


def _install_helper_tool_shim() -> None:
    module = types.ModuleType("helper_tool")

    class DataProcessing:
        @staticmethod
        def get_class_weights(dataset_name: str) -> np.ndarray:
            if dataset_name != "S3DIS":
                raise ValueError(f"Only S3DIS is supported, got {dataset_name!r}.")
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
            return np.expand_dims(1.0 / (weight + 0.02), axis=0)

        @staticmethod
        def shuffle_idx(x: np.ndarray) -> np.ndarray:
            idx = np.arange(len(x))
            np.random.shuffle(idx)
            return x[idx]

        @staticmethod
        def data_aug(xyz: np.ndarray, color: np.ndarray, labels: np.ndarray, idx: np.ndarray, num_out: int):
            num_in = len(xyz)
            dup = np.random.choice(num_in, num_out - num_in)
            idx_aug = np.concatenate((np.arange(num_in), dup), axis=0)
            return xyz[idx_aug], color[idx_aug], idx[idx_aug], labels[idx_aug]

        @staticmethod
        def knn_search(support_pts: np.ndarray, query_pts: np.ndarray, k: int) -> np.ndarray:
            batches = []
            for support, query in zip(support_pts, query_pts):
                tree = cKDTree(np.asarray(support, dtype=np.float64))
                _, indices = tree.query(np.asarray(query, dtype=np.float64), k=k)
                if indices.ndim == 1:
                    indices = indices[:, np.newaxis]
                batches.append(indices.astype(np.int32))
            return np.stack(batches, axis=0)

        @staticmethod
        def IoU_from_confusions(confusions: np.ndarray) -> np.ndarray:
            tp = np.diagonal(confusions, axis1=-2, axis2=-1)
            tp_fn = np.sum(confusions, axis=-1)
            tp_fp = np.sum(confusions, axis=-2)
            iou = tp / (tp_fp + tp_fn - tp + 1e-6)
            mask = tp_fn < 1e-3
            counts = np.sum(1 - mask, axis=-1, keepdims=True)
            miou = np.sum(iou, axis=-1, keepdims=True) / (counts + 1e-6)
            return iou + mask * miou

    module.ConfigS3DIS = OfficialS3DISConfig
    module.DataProcessing = DataProcessing
    module.Plot = object
    sys.modules["helper_tool"] = module


def _load_official_network():
    reference_dir = _official_reference_dir()
    if str(reference_dir) not in sys.path:
        sys.path.insert(0, str(reference_dir))
    _install_helper_tool_shim()
    if "RandLANet" in sys.modules:
        del sys.modules["RandLANet"]
    import importlib

    return importlib.import_module("RandLANet")


def _load_annotated_room(annotation_dir: Path, room_name: str, grid_size: float) -> PreparedRoom:
    rows = []
    labels = []
    for path in sorted(annotation_dir.glob("*.txt")):
        class_name = path.stem.split("_")[0]
        class_id = S3DIS_CLASS_TO_ID.get(class_name, S3DIS_CLASS_TO_ID["clutter"])
        data = np.loadtxt(path, dtype=np.float64)
        if data.ndim == 1:
            data = data.reshape(1, -1)
        if data.shape[1] < 6:
            raise ValueError(f"{path} must contain XYZRGB columns.")
        rows.append(data[:, :6])
        labels.append(np.full(data.shape[0], class_id, dtype=np.uint8))

    if not rows:
        raise ValueError(f"No annotation TXT files found in {annotation_dir}.")

    matrix = np.vstack(rows)
    label_array = np.concatenate(labels)
    xyz = matrix[:, :3].astype(np.float32)
    colors = matrix[:, 3:6].astype(np.uint8)
    xyz_min = np.amin(xyz, axis=0)
    xyz_local = (xyz - xyz_min.reshape(1, 3)).astype(np.float32)

    voxel_keys = np.floor(xyz_local / grid_size).astype(np.int64)
    unique_keys, inverse = np.unique(voxel_keys, axis=0, return_inverse=True)
    sub_xyz = np.zeros((unique_keys.shape[0], 3), dtype=np.float32)
    sub_colors = np.zeros((unique_keys.shape[0], 3), dtype=np.float32)
    sub_labels = np.zeros(unique_keys.shape[0], dtype=np.uint8)

    for voxel_id in range(unique_keys.shape[0]):
        member_indices = np.flatnonzero(inverse == voxel_id)
        sub_xyz[voxel_id] = np.mean(xyz_local[member_indices], axis=0)
        sub_colors[voxel_id] = np.mean(colors[member_indices].astype(np.float32), axis=0) / 255.0
        sub_labels[voxel_id] = Counter(label_array[member_indices].tolist()).most_common(1)[0][0]

    proj_idx = np.asarray(KDTree(sub_xyz).query(xyz_local, return_distance=False)).reshape(-1).astype(np.int32)
    return PreparedRoom(
        name=room_name,
        xyz=xyz_local,
        colors=colors,
        labels=label_array,
        xyz_min=xyz_min,
        sub_xyz=sub_xyz,
        sub_colors=sub_colors.astype(np.float32),
        sub_labels=sub_labels,
        proj_idx=proj_idx,
    )


class OneRoomS3DIS:
    def __init__(self, prepared: PreparedRoom, cfg: OfficialS3DISConfig):
        self.name = "S3DIS"
        self.val_split = "Area_1"
        self.label_to_names = S3DIS_LABELS
        self.label_values = np.array(sorted(S3DIS_LABELS), dtype=np.uint8)
        self.label_to_idx = {int(label): i for i, label in enumerate(self.label_values)}
        self.ignored_labels = np.array([], dtype=np.int32)
        self.input_trees = {"training": [], "validation": [KDTree(prepared.sub_xyz)]}
        self.input_colors = {"training": [], "validation": [prepared.sub_colors]}
        self.input_labels = {"training": [], "validation": [prepared.sub_labels]}
        self.input_names = {"training": [], "validation": [prepared.name]}
        self.val_proj = [prepared.proj_idx]
        self.val_labels = [prepared.labels]
        self.possibility: dict[str, list[np.ndarray]] = {}
        self.min_possibility: dict[str, list[float]] = {}
        self.cfg = cfg

    def get_batch_gen(self, split: str):
        cfg = self.cfg
        num_per_epoch = cfg.val_steps * cfg.val_batch_size
        self.possibility[split] = []
        self.min_possibility[split] = []
        for tree in self.input_trees[split]:
            self.possibility[split].append(np.random.rand(tree.data.shape[0]) * 1e-3)
            self.min_possibility[split].append(float(np.min(self.possibility[split][-1])))

        def spatially_regular_gen():
            dp = sys.modules["helper_tool"].DataProcessing
            for _ in range(num_per_epoch):
                cloud_idx = int(np.argmin(self.min_possibility[split]))
                point_ind = int(np.argmin(self.possibility[split][cloud_idx]))
                points = np.array(self.input_trees[split][cloud_idx].data, copy=False)
                center_point = points[point_ind, :].reshape(1, -1)
                noise = np.random.normal(scale=cfg.noise_init / 10, size=center_point.shape)
                pick_point = center_point + noise.astype(center_point.dtype)

                query_count = min(len(points), cfg.num_points)
                queried_idx = self.input_trees[split][cloud_idx].query(pick_point, k=query_count)[1][0]
                queried_idx = dp.shuffle_idx(queried_idx)

                queried_xyz = points[queried_idx] - pick_point
                queried_colors = self.input_colors[split][cloud_idx][queried_idx]
                queried_labels = self.input_labels[split][cloud_idx][queried_idx]

                dists = np.sum(np.square((points[queried_idx] - pick_point).astype(np.float32)), axis=1)
                delta = np.square(1 - dists / np.max(dists))
                self.possibility[split][cloud_idx][queried_idx] += delta
                self.min_possibility[split][cloud_idx] = float(np.min(self.possibility[split][cloud_idx]))

                if len(points) < cfg.num_points:
                    queried_xyz, queried_colors, queried_idx, queried_labels = dp.data_aug(
                        queried_xyz, queried_colors, queried_labels, queried_idx, cfg.num_points
                    )

                yield (
                    queried_xyz.astype(np.float32),
                    queried_colors.astype(np.float32),
                    queried_labels.astype(np.int32),
                    queried_idx.astype(np.int32),
                    np.array([cloud_idx], dtype=np.int32),
                )

        return spatially_regular_gen, (tf.float32, tf.float32, tf.int32, tf.int32, tf.int32), (
            [None, 3],
            [None, 3],
            [None],
            [None],
            [None],
        )

    def init_input_pipeline(self):
        cfg = self.cfg
        cfg.ignored_label_inds = []
        gen_val, gen_types, gen_shapes = self.get_batch_gen("validation")
        self.val_data = tf.data.Dataset.from_generator(gen_val, gen_types, gen_shapes)
        self.batch_val_data = self.val_data.batch(cfg.val_batch_size)

        def tf_map(batch_xyz, batch_features, batch_labels, batch_pc_idx, batch_cloud_idx):
            dp = sys.modules["helper_tool"].DataProcessing
            batch_features = tf.concat([batch_xyz, batch_features], axis=-1)
            input_points = []
            input_neighbors = []
            input_pools = []
            input_up_samples = []
            for layer_index in range(cfg.num_layers):
                neighbour_idx = tf.py_func(dp.knn_search, [batch_xyz, batch_xyz, cfg.k_n], tf.int32)
                sub_points = batch_xyz[:, : tf.shape(batch_xyz)[1] // cfg.sub_sampling_ratio[layer_index], :]
                pool_i = neighbour_idx[:, : tf.shape(batch_xyz)[1] // cfg.sub_sampling_ratio[layer_index], :]
                up_i = tf.py_func(dp.knn_search, [sub_points, batch_xyz, 1], tf.int32)
                input_points.append(batch_xyz)
                input_neighbors.append(neighbour_idx)
                input_pools.append(pool_i)
                input_up_samples.append(up_i)
                batch_xyz = sub_points
            return input_points + input_neighbors + input_pools + input_up_samples + [
                batch_features,
                batch_labels,
                batch_pc_idx,
                batch_cloud_idx,
            ]

        self.batch_val_data = self.batch_val_data.map(map_func=tf_map)
        self.batch_val_data = self.batch_val_data.prefetch(cfg.val_batch_size)
        iterator = tf.data.Iterator.from_structure(self.batch_val_data.output_types, self.batch_val_data.output_shapes)
        self.flat_inputs = iterator.get_next()
        self.val_init_op = iterator.make_initializer(self.batch_val_data)


def _write_colored_ply(path: Path, xyz: np.ndarray, class_ids: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    rgb = np.array([PALETTE[int(label)] for label in class_ids], dtype=np.uint8)
    with path.open("w", encoding="ascii", newline="\n") as handle:
        handle.write("ply\nformat ascii 1.0\n")
        handle.write(f"element vertex {xyz.shape[0]}\n")
        handle.write("property float x\nproperty float y\nproperty float z\n")
        handle.write("property uchar red\nproperty uchar green\nproperty uchar blue\n")
        handle.write("property uchar pred\n")
        handle.write("end_header\n")
        for (x, y, z), (r, g, b), pred in zip(xyz, rgb, class_ids):
            handle.write(f"{x:.6f} {y:.6f} {z:.6f} {int(r)} {int(g)} {int(b)} {int(pred)}\n")


def run(args: argparse.Namespace) -> dict[str, Any]:
    np.random.seed(args.seed)
    tf.compat.v1.set_random_seed(args.seed)

    cfg = OfficialS3DISConfig()
    cfg.val_batch_size = args.val_batch_size
    cfg.val_steps = args.val_steps
    cfg.sub_grid_size = args.sub_grid_size
    cfg.train_sum_dir = str(args.output_dir / "tf_logs")

    prepared = _load_annotated_room(args.annotation_dir, args.room_name, args.sub_grid_size)
    network_module = _load_official_network()
    dataset = OneRoomS3DIS(prepared, cfg)
    dataset.init_input_pipeline()

    model = network_module.Network(dataset, cfg)
    prob_logits = tf.nn.softmax(model.logits)
    test_probs = [np.zeros((prepared.sub_labels.shape[0], cfg.num_classes), dtype=np.float32)]
    test_smooth = args.test_smooth

    with model.sess as sess:
        model.saver.restore(sess, str(args.checkpoint.resolve()))
        for vote_index in range(args.num_votes):
            sess.run(dataset.val_init_op)
            for _ in range(args.val_steps):
                stacked_probs, point_idx, cloud_idx = sess.run(
                    (prob_logits, model.inputs["input_inds"], model.inputs["cloud_inds"]),
                    {model.is_training: False},
                )
                stacked_probs = np.reshape(stacked_probs, [cfg.val_batch_size, cfg.num_points, cfg.num_classes])
                for batch_index in range(stacked_probs.shape[0]):
                    p_idx = point_idx[batch_index, :]
                    c_i = cloud_idx[batch_index][0]
                    test_probs[c_i][p_idx] = test_smooth * test_probs[c_i][p_idx] + (
                        1 - test_smooth
                    ) * stacked_probs[batch_index, :, :]
            print(
                f"vote {vote_index + 1}/{args.num_votes}: min_possibility="
                f"{float(np.min(dataset.min_possibility['validation'])):.3f}"
            )

    sub_pred = np.argmax(test_probs[0], axis=1).astype(np.uint8)
    full_probs = test_probs[0][prepared.proj_idx, :]
    full_pred = np.argmax(full_probs, axis=1).astype(np.uint8)
    full_conf = np.max(full_probs, axis=1).astype(np.float32)

    args.output_dir.mkdir(parents=True, exist_ok=True)
    _write_colored_ply(args.output_dir / "official_s3dis_full_colored.ply", prepared.xyz, full_pred)
    _write_colored_ply(args.output_dir / "official_s3dis_subcloud_colored.ply", prepared.sub_xyz, sub_pred)
    np.savez_compressed(
        args.output_dir / "official_s3dis_predictions.npz",
        full_pred=full_pred,
        full_confidence=full_conf,
        sub_pred=sub_pred,
        sub_probabilities=test_probs[0],
        proj_idx=prepared.proj_idx,
        labels=prepared.labels,
    )

    unique, counts = np.unique(full_pred, return_counts=True)
    accuracy = float(np.mean(full_pred == prepared.labels))
    summary = {
        "status": "success",
        "room_name": prepared.name,
        "checkpoint": str(args.checkpoint.resolve()),
        "full_point_count": int(prepared.xyz.shape[0]),
        "sub_point_count": int(prepared.sub_xyz.shape[0]),
        "sub_grid_size": args.sub_grid_size,
        "val_batch_size": args.val_batch_size,
        "val_steps": args.val_steps,
        "num_votes": args.num_votes,
        "test_smooth": args.test_smooth,
        "accuracy_against_annotations": accuracy,
        "confidence_mean": float(np.mean(full_conf)),
        "class_histogram": {str(int(k)): int(v) for k, v in zip(unique, counts)},
        "outputs": {
            "full_colored_ply": str((args.output_dir / "official_s3dis_full_colored.ply").resolve()),
            "subcloud_colored_ply": str((args.output_dir / "official_s3dis_subcloud_colored.ply").resolve()),
            "predictions_npz": str((args.output_dir / "official_s3dis_predictions.npz").resolve()),
        },
    }
    (args.output_dir / "official_s3dis_summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    return summary


def _build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--annotation-dir", type=Path, required=True)
    parser.add_argument("--checkpoint", type=Path, required=True)
    parser.add_argument("--output-dir", type=Path, required=True)
    parser.add_argument("--room-name", default="Area_1_office_1")
    parser.add_argument("--sub-grid-size", type=float, default=0.04)
    parser.add_argument("--val-batch-size", type=int, default=4)
    parser.add_argument("--val-steps", type=int, default=20)
    parser.add_argument("--num-votes", type=int, default=1)
    parser.add_argument("--test-smooth", type=float, default=0.95)
    parser.add_argument("--seed", type=int, default=0)
    parser.add_argument("--pretty", action="store_true")
    return parser


def main() -> int:
    args = _build_parser().parse_args()
    summary = run(args)
    print(json.dumps(summary, indent=2 if args.pretty else None))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
