#!/usr/bin/env python3
"""Bounded sidecar prototype for HVAC-oriented segmentation experiments.

This script intentionally avoids heavyweight native dependencies so it can run
in constrained environments. It approximates an Open3D/PCL-style flow:
  - voxel downsample
  - statistical outlier removal
  - normal estimation
  - plane RANSAC
  - DBSCAN clustering (non-plane points)
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import time
from dataclasses import asdict, dataclass
from pathlib import Path
from typing import Any, Iterable

import numpy as np


@dataclass
class StageMetric:
    stage: str
    duration_ms: int
    point_count: int


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Run Open3D sidecar HVAC prototype.")
    parser.add_argument(
        "--scene-dir",
        type=Path,
        help="Directory containing scene.xyz and sidecars.",
    )
    parser.add_argument(
        "--scene-xyz",
        type=Path,
        help="Direct path to XYZ geometry file (uses parent folder for sidecars).",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        required=True,
        help="Directory for prototype artifacts.",
    )
    parser.add_argument("--voxel-size", type=float, default=0.02)
    parser.add_argument("--sor-nb-neighbors", type=int, default=20)
    parser.add_argument("--sor-std-ratio", type=float, default=2.0)
    parser.add_argument("--normal-k", type=int, default=20)
    parser.add_argument("--plane-distance-threshold", type=float, default=0.02)
    parser.add_argument("--plane-ransac-n", type=int, default=3)
    parser.add_argument("--plane-num-iterations", type=int, default=1000)
    parser.add_argument("--dbscan-eps", type=float, default=0.06)
    parser.add_argument("--dbscan-min-points", type=int, default=20)
    return parser.parse_args()


def read_xyz(path: Path) -> np.ndarray:
    points = np.loadtxt(path, dtype=np.float64)
    if points.ndim == 1:
        points = points.reshape(1, -1)
    if points.shape[1] < 3:
        raise ValueError(f"{path} must contain at least 3 columns.")
    return points[:, :3]


def read_rgb(scene_dir: Path, expected_count: int) -> np.ndarray | None:
    rgb_path = scene_dir / "scene.rgb.csv"
    if not rgb_path.exists():
        return None

    rgb = np.zeros((expected_count, 3), dtype=np.float64)
    seen = 0
    with rgb_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        for row in reader:
            idx = int(row["point_index"])
            if 0 <= idx < expected_count:
                rgb[idx, 0] = float(row["r"]) / 255.0
                rgb[idx, 1] = float(row["g"]) / 255.0
                rgb[idx, 2] = float(row["b"]) / 255.0
                seen += 1
    if seen != expected_count:
        return None
    return rgb


def read_labels(scene_dir: Path) -> list[str] | None:
    labels_path = scene_dir / "scene.labels.csv"
    if not labels_path.exists():
        return None

    labels: list[str] = []
    with labels_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        for row in reader:
            labels.append(row.get("semantic_class", "unknown"))
    return labels


def metric(stages: list[StageMetric], name: str, started: float, count: int) -> None:
    stages.append(
        StageMetric(
            stage=name,
            duration_ms=int((time.perf_counter() - started) * 1000),
            point_count=count,
        )
    )


def pairwise_knn(points: np.ndarray, k: int) -> tuple[np.ndarray, np.ndarray]:
    """Return (neighbor_indices, neighbor_distances) excluding self."""
    if len(points) == 0:
        return np.empty((0, 0), dtype=np.int64), np.empty((0, 0), dtype=np.float64)
    k = max(1, min(k, len(points) - 1 if len(points) > 1 else 1))
    diff = points[:, None, :] - points[None, :, :]
    dist = np.linalg.norm(diff, axis=2)
    np.fill_diagonal(dist, np.inf)
    idx = np.argpartition(dist, kth=k - 1, axis=1)[:, :k]
    d_sorted = np.take_along_axis(dist, idx, axis=1)
    return idx.astype(np.int64), d_sorted


def voxel_downsample(points: np.ndarray, colors: np.ndarray | None, voxel_size: float) -> tuple[np.ndarray, np.ndarray | None]:
    if len(points) == 0:
        return points, colors
    vox = np.floor(points / voxel_size).astype(np.int64)
    buckets: dict[tuple[int, int, int], list[int]] = {}
    for i, key in enumerate(map(tuple, vox)):
        buckets.setdefault(key, []).append(i)

    out_points = []
    out_colors = [] if colors is not None else None
    for ids in buckets.values():
        ids_arr = np.array(ids, dtype=np.int64)
        out_points.append(points[ids_arr].mean(axis=0))
        if out_colors is not None:
            out_colors.append(colors[ids_arr].mean(axis=0))
    p = np.vstack(out_points) if out_points else np.empty((0, 3))
    c = np.vstack(out_colors) if out_colors is not None and out_colors else None
    return p, c


def statistical_outlier_removal(points: np.ndarray, colors: np.ndarray | None, k: int, std_ratio: float) -> tuple[np.ndarray, np.ndarray | None]:
    if len(points) <= 2:
        return points, colors
    _, d = pairwise_knn(points, k)
    mean_dist = d.mean(axis=1)
    mu = float(mean_dist.mean())
    sigma = float(mean_dist.std())
    threshold = mu + std_ratio * sigma
    keep = mean_dist <= threshold
    return points[keep], colors[keep] if colors is not None else None


def estimate_normals(points: np.ndarray, k: int) -> np.ndarray:
    if len(points) == 0:
        return np.empty((0, 3))
    idx, _ = pairwise_knn(points, k)
    normals = np.zeros_like(points)
    for i in range(len(points)):
        neighbors = points[idx[i]]
        centered = neighbors - neighbors.mean(axis=0)
        cov = centered.T @ centered / max(1, len(neighbors) - 1)
        vals, vecs = np.linalg.eigh(cov)
        n = vecs[:, np.argmin(vals)]
        if n[2] < 0:
            n = -n
        normals[i] = n
    return normals


def plane_ransac(points: np.ndarray, distance_threshold: float, iterations: int) -> tuple[np.ndarray, np.ndarray]:
    """Return (plane_coeffs[a,b,c,d], inlier_indices)."""
    n = len(points)
    if n < 3:
        return np.array([0.0, 0.0, 1.0, 0.0]), np.array([], dtype=np.int64)

    rng = np.random.default_rng(42)
    best_inliers = np.array([], dtype=np.int64)
    best_plane = np.array([0.0, 0.0, 1.0, 0.0])
    for _ in range(iterations):
        sample = rng.choice(n, size=3, replace=False)
        p1, p2, p3 = points[sample]
        v1 = p2 - p1
        v2 = p3 - p1
        normal = np.cross(v1, v2)
        norm = np.linalg.norm(normal)
        if norm < 1e-12:
            continue
        normal = normal / norm
        d = -np.dot(normal, p1)
        distances = np.abs(points @ normal + d)
        inliers = np.where(distances <= distance_threshold)[0]
        if len(inliers) > len(best_inliers):
            best_inliers = inliers
            best_plane = np.array([normal[0], normal[1], normal[2], d])
    return best_plane, best_inliers


def dbscan(points: np.ndarray, eps: float, min_points: int) -> np.ndarray:
    if len(points) == 0:
        return np.array([], dtype=np.int64)
    labels = np.full(len(points), -1, dtype=np.int64)
    visited = np.zeros(len(points), dtype=bool)
    cluster_id = 0

    diff = points[:, None, :] - points[None, :, :]
    dist = np.linalg.norm(diff, axis=2)
    neighbors: list[np.ndarray] = [np.where(dist[i] <= eps)[0] for i in range(len(points))]

    for i in range(len(points)):
        if visited[i]:
            continue
        visited[i] = True
        nbrs = neighbors[i]
        if len(nbrs) < min_points:
            labels[i] = -1
            continue
        labels[i] = cluster_id
        seeds = list(nbrs.tolist())
        seed_set = set(seeds)
        while seeds:
            j = seeds.pop()
            if not visited[j]:
                visited[j] = True
                jnbrs = neighbors[j]
                if len(jnbrs) >= min_points:
                    for nidx in jnbrs.tolist():
                        if nidx not in seed_set:
                            seeds.append(nidx)
                            seed_set.add(nidx)
            if labels[j] == -1:
                labels[j] = cluster_id
            if labels[j] < 0:
                labels[j] = cluster_id
        cluster_id += 1
    return labels


def write_xyz(path: Path, points: np.ndarray, colors: np.ndarray | None = None) -> None:
    with path.open("w", encoding="utf-8", newline="") as handle:
        for i, p in enumerate(points):
            if colors is None:
                handle.write(f"{p[0]:.6f} {p[1]:.6f} {p[2]:.6f}\n")
            else:
                c = np.clip(np.round(colors[i] * 255.0), 0, 255).astype(int)
                handle.write(f"{p[0]:.6f} {p[1]:.6f} {p[2]:.6f} {c[0]} {c[1]} {c[2]}\n")


def main() -> int:
    args = parse_args()
    if not args.scene_dir and not args.scene_xyz:
        raise ValueError("Provide either --scene-dir or --scene-xyz.")

    if args.scene_xyz:
        xyz_path = args.scene_xyz.resolve()
        scene_dir = xyz_path.parent
    else:
        scene_dir = args.scene_dir.resolve()
        xyz_path = scene_dir / "scene.xyz"

    output_dir = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)

    if not xyz_path.exists():
        raise FileNotFoundError(f"Missing required file: {xyz_path}")

    stages: list[StageMetric] = []
    started_all = time.perf_counter()

    started = time.perf_counter()
    xyz = read_xyz(xyz_path)
    rgb = read_rgb(scene_dir, xyz.shape[0])
    metric(stages, "load", started, int(len(xyz)))

    started = time.perf_counter()
    down_points, down_rgb = voxel_downsample(xyz, rgb, args.voxel_size)
    metric(stages, "voxel_downsample", started, int(len(down_points)))

    started = time.perf_counter()
    filt_points, filt_rgb = statistical_outlier_removal(
        down_points,
        down_rgb,
        k=args.sor_nb_neighbors,
        std_ratio=args.sor_std_ratio,
    )
    metric(stages, "statistical_outlier_removal", started, int(len(filt_points)))

    started = time.perf_counter()
    normals = estimate_normals(filt_points, k=args.normal_k)
    metric(stages, "normal_estimation", started, int(len(filt_points)))

    started = time.perf_counter()
    plane_model, inliers = plane_ransac(
        filt_points,
        distance_threshold=args.plane_distance_threshold,
        iterations=args.plane_num_iterations,
    )
    inlier_mask = np.zeros(len(filt_points), dtype=bool)
    inlier_mask[inliers] = True
    plane_points = filt_points[inlier_mask]
    non_plane_points = filt_points[~inlier_mask]
    non_plane_rgb = filt_rgb[~inlier_mask] if filt_rgb is not None else None
    metric(stages, "plane_segmentation", started, int(len(non_plane_points)))

    started = time.perf_counter()
    dbscan_labels = dbscan(non_plane_points, eps=args.dbscan_eps, min_points=args.dbscan_min_points)
    metric(stages, "dbscan_clustering", started, int(len(non_plane_points)))

    cluster_count = int(dbscan_labels.max() + 1) if dbscan_labels.size and int(dbscan_labels.max()) >= 0 else 0
    noise_count = int(np.count_nonzero(dbscan_labels == -1)) if dbscan_labels.size else 0

    labels = read_labels(scene_dir)
    label_coverage = None
    if labels is not None:
        label_coverage = {
            "available_label_rows": len(labels),
            "scene_rows": int(xyz.shape[0]),
            "aligned": len(labels) == int(xyz.shape[0]),
        }

    write_xyz(output_dir / "sidecar_filtered.xyz", filt_points, filt_rgb)
    write_xyz(output_dir / "sidecar_plane.xyz", plane_points, None)
    write_xyz(output_dir / "sidecar_non_plane.xyz", non_plane_points, non_plane_rgb)

    report: dict[str, Any] = {
        "prototype": "numpy_sidecar_hvac",
        "interop_contract_version": "1.0.0",
        "scene_dir": str(scene_dir),
        "inputs": {
            "xyz": str(xyz_path),
            "has_rgb": rgb is not None,
            "has_labels": labels is not None,
        },
        "parameters": {
            "voxel_size": args.voxel_size,
            "sor_nb_neighbors": args.sor_nb_neighbors,
            "sor_std_ratio": args.sor_std_ratio,
            "normal_k": args.normal_k,
            "plane_distance_threshold": args.plane_distance_threshold,
            "plane_num_iterations": args.plane_num_iterations,
            "dbscan_eps": args.dbscan_eps,
            "dbscan_min_points": args.dbscan_min_points,
        },
        "counts": {
            "input_points": int(xyz.shape[0]),
            "downsampled_points": int(len(down_points)),
            "filtered_points": int(len(filt_points)),
            "plane_inliers": int(len(inliers)),
            "non_plane_points": int(len(non_plane_points)),
            "dbscan_clusters": cluster_count,
            "dbscan_noise_points": noise_count,
        },
        "plane_model": {
            "a": float(plane_model[0]),
            "b": float(plane_model[1]),
            "c": float(plane_model[2]),
            "d": float(plane_model[3]),
        },
        "stage_metrics": [asdict(item) for item in stages],
        "total_duration_ms": int((time.perf_counter() - started_all) * 1000),
        "label_coverage": label_coverage,
        "limitations": [
            "This NumPy sidecar approximates PCL/Open3D behavior and is not a drop-in equivalence. [NEEDS VERIFICATION]",
            "No direct SAC cylinder model extraction is implemented in this bounded prototype. [NEEDS VERIFICATION]"
        ],
    }

    report_path = output_dir / "open3d_prototype_report.json"
    with report_path.open("w", encoding="utf-8") as handle:
        json.dump(report, handle, indent=2)
        handle.write("\n")

    print(f"Wrote prototype report: {report_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
