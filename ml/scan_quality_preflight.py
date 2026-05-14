"""Scan-quality preflight for the Tier-B scan-to-BIM path.

Reads a reduced .xyz cloud, derives floor/ceiling Z-bands, computes simple
point-density and completeness gates, and writes preflight.json on success.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
from pathlib import Path
from typing import Dict, Tuple

import numpy as np
from scipy.ndimage import gaussian_filter1d
from scipy.signal import find_peaks


DEFAULT_THRESHOLDS = {
    "pd_pts_per_m3_p10_min": 1000.0,
    "doc_p10_min": 0.5,
}

DOC_SUBVOLUME_VOXELS = 4


class PreflightError(RuntimeError):
    pass


def read_xyz(path: Path) -> np.ndarray:
    if not path.exists():
        raise PreflightError(f"Input file does not exist: {path}")

    points = []
    with path.open("r", encoding="utf-8") as handle:
        for line_number, raw in enumerate(handle, start=1):
            line = raw.strip()
            if not line or line.startswith("#") or line.startswith("//"):
                continue
            parts = line.split()
            if len(parts) < 3:
                raise PreflightError(f"Malformed XYZ line {line_number}: {line}")
            try:
                points.append((float(parts[0]), float(parts[1]), float(parts[2])))
            except ValueError as exc:
                raise PreflightError(f"Invalid XYZ numeric value on line {line_number}: {line}") from exc

    if not points:
        raise PreflightError(f"Input file contains no points: {path}")

    return np.asarray(points, dtype=np.float64)


def read_thresholds(path: Path) -> Dict[str, float]:
    thresholds = dict(DEFAULT_THRESHOLDS)
    if not path.exists():
        raise PreflightError(f"Threshold file does not exist: {path}")

    with path.open("r", encoding="utf-8") as handle:
        for line_number, raw in enumerate(handle, start=1):
            line = raw.split("#", 1)[0].strip()
            if not line:
                continue
            if ":" not in line:
                raise PreflightError(f"Malformed threshold line {line_number}: {raw.rstrip()}")
            key, value = line.split(":", 1)
            key = key.strip()
            value = value.strip()
            if key not in thresholds:
                continue
            try:
                thresholds[key] = float(value)
            except ValueError as exc:
                raise PreflightError(f"Invalid threshold value for {key}: {value}") from exc

    if thresholds["pd_pts_per_m3_p10_min"] <= 0:
        raise PreflightError("pd_pts_per_m3_p10_min must be > 0")
    if not 0 <= thresholds["doc_p10_min"] <= 1:
        raise PreflightError("doc_p10_min must be in [0, 1]")

    return thresholds


def derive_z_bands(z_values: np.ndarray, bin_size: float = 0.02) -> Dict[str, Dict[str, float]]:
    z_min = float(np.min(z_values))
    z_max = float(np.max(z_values))
    if not math.isfinite(z_min) or not math.isfinite(z_max) or z_max <= z_min:
        raise PreflightError("Z range is degenerate; cannot derive floor/ceiling bands")

    edges = np.arange(z_min, z_max + bin_size, bin_size, dtype=np.float64)
    if edges.size < 3:
        raise PreflightError("Z range is too small for histogram preflight")

    hist, edges = np.histogram(z_values, bins=edges)
    smoothed = gaussian_filter1d(hist.astype(np.float64), sigma=2)
    max_value = float(np.max(smoothed))
    if max_value <= 0:
        raise PreflightError("Z histogram has no usable peaks")

    padded = np.pad(smoothed, (1, 1), mode="constant", constant_values=0.0)
    peaks, _ = find_peaks(padded, prominence=max_value * 0.10)
    peaks = peaks - 1
    peaks = peaks[(peaks >= 0) & (peaks < smoothed.size)]
    if peaks.size < 2:
        raise PreflightError("Z-band detection failed: fewer than two dominant peaks")

    top_two = sorted(peaks, key=lambda i: smoothed[i])[-2:]
    floor_idx, ceiling_idx = sorted(top_two)
    floor_center = peak_center(edges, floor_idx)
    ceiling_center = peak_center(edges, ceiling_idx)
    if ceiling_center - floor_center < 2.0:
        raise PreflightError("Z-band detection failed: floor and ceiling peaks are less than 2 meters apart")

    floor = band_from_peak(edges, smoothed, floor_idx)
    ceiling = band_from_peak(edges, smoothed, ceiling_idx)
    if floor[1] >= ceiling[0]:
        raise PreflightError("Z-band detection failed: floor band overlaps ceiling band")

    return {
        "floor": {"low": round(floor[0], 6), "high": round(floor[1], 6)},
        "ceiling": {"low": round(ceiling[0], 6), "high": round(ceiling[1], 6)},
    }


def peak_center(edges: np.ndarray, index: int) -> float:
    return float((edges[index] + edges[index + 1]) * 0.5)


def band_from_peak(edges: np.ndarray, smoothed: np.ndarray, index: int) -> Tuple[float, float]:
    peak = float(smoothed[index])
    half_height = peak * 0.5
    left = index
    right = index

    while left > 0 and smoothed[left] >= half_height:
        left -= 1
    while right < smoothed.size - 1 and smoothed[right] >= half_height:
        right += 1

    center = peak_center(edges, index)
    low = float(edges[left])
    high = float(edges[min(right + 1, edges.size - 1)])
    half_band = max((high - low) * 0.5, 0.10)
    return center - half_band, center + half_band


def compute_quality(points: np.ndarray, voxel_size: float) -> Dict[str, float]:
    if voxel_size <= 0:
        raise PreflightError("--voxel-size must be > 0")

    mins = np.min(points, axis=0)
    indices = np.floor((points - mins) / voxel_size).astype(np.int64)
    unique, counts = np.unique(indices, axis=0, return_counts=True)
    if counts.size == 0:
        raise PreflightError("No occupied voxels found")

    voxel_volume = voxel_size ** 3
    densities = counts.astype(np.float64) / voxel_volume

    doc_values = compute_doc_subvolume_scores(unique, DOC_SUBVOLUME_VOXELS)
    return {
        "pd_pts_per_m3_p50": float(np.percentile(densities, 50)),
        "pd_pts_per_m3_p10": float(np.percentile(densities, 10)),
        "doc_p50": float(np.percentile(doc_values, 50)),
        "doc_p10": float(np.percentile(doc_values, 10)),
    }


def compute_doc_subvolume_scores(occupied_voxels: np.ndarray, block_size: int) -> np.ndarray:
    if block_size <= 0:
        raise PreflightError("DOC subvolume size must be > 0")

    max_indices = np.max(occupied_voxels, axis=0)
    block_counts: Dict[Tuple[int, int, int], int] = {}
    for voxel in occupied_voxels:
        block = tuple((voxel // block_size).tolist())
        block_counts[block] = block_counts.get(block, 0) + 1

    max_blocks = max_indices // block_size
    docs = []
    for bx in range(int(max_blocks[0]) + 1):
        for by in range(int(max_blocks[1]) + 1):
            for bz in range(int(max_blocks[2]) + 1):
                start = np.asarray([bx, by, bz], dtype=np.int64) * block_size
                end = np.minimum(start + block_size, max_indices + 1)
                possible = int(np.prod(np.maximum(end - start, 0)))
                if possible <= 0:
                    continue

                occupied = block_counts.get((bx, by, bz), 0)
                docs.append(occupied / possible)

    if not docs:
        raise PreflightError("No DOC evaluation subvolumes found")

    return np.asarray(docs, dtype=np.float64)


def run(args: argparse.Namespace) -> int:
    points = read_xyz(Path(args.input))
    thresholds = read_thresholds(Path(args.thresholds))
    z_bands = derive_z_bands(points[:, 2])
    metrics = compute_quality(points, args.voxel_size)

    passes = {
        "pd_p10_above_threshold": metrics["pd_pts_per_m3_p10"] >= thresholds["pd_pts_per_m3_p10_min"],
        "doc_p10_above_threshold": metrics["doc_p10"] >= thresholds["doc_p10_min"],
    }

    report = {
        "schema_version": "1.0",
        "z_bands": z_bands,
        "pd_pts_per_m3_p50": round(metrics["pd_pts_per_m3_p50"], 6),
        "pd_pts_per_m3_p10": round(metrics["pd_pts_per_m3_p10"], 6),
        "doc_p50": round(metrics["doc_p50"], 6),
        "doc_p10": round(metrics["doc_p10"], 6),
        "passes": passes,
    }

    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")

    failures = [name for name, passed in passes.items() if not passed]
    if failures:
        raise PreflightError(f"Scan-quality gate failed: {', '.join(failures)}")

    print(f"preflight ok: {output}")
    return 0


def parse_args(argv: list[str]) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Run scan-quality preflight on a reduced XYZ cloud.")
    parser.add_argument("--input", required=True, help="Reduced .xyz cloud emitted after Stage 1 density reduction.")
    parser.add_argument("--output", required=True, help="Destination preflight.json path.")
    parser.add_argument("--thresholds", default="config/scan_quality_thresholds.yaml", help="Scan-quality threshold YAML path.")
    parser.add_argument("--voxel-size", type=float, default=1.0, help="Voxel size in meters for PD/DOC metrics.")
    return parser.parse_args(argv)


def main(argv: list[str]) -> int:
    try:
        return run(parse_args(argv))
    except PreflightError as exc:
        print(f"preflight failed: {exc}", file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
