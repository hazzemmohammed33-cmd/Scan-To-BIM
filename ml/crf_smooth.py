#!/usr/bin/env python3
"""
Pairwise label smoothing on a kNN graph (CRF-like post-processing for pointwise predictions).

Use **after** `train_pointwise_rf.py` or any per-point classifier. This is not a classifier;
it propagates consistent labels among spatial neighbors.

Implementation: iterative mode filter — each point takes the majority label among
itself and k neighbors (optional iterations).
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from sklearn.neighbors import NearestNeighbors


def _majority(labels: np.ndarray) -> float:
    vals, counts = np.unique(labels, return_counts=True)
    return float(vals[np.argmax(counts)])


def smooth_labels(
    xyz: np.ndarray,
    labels: np.ndarray,
    k: int = 16,
    iterations: int = 2,
) -> np.ndarray:
    nbrs = NearestNeighbors(n_neighbors=k + 1, algorithm="kd_tree").fit(xyz)
    _, idx = nbrs.kneighbors(xyz)
    out = labels.copy()
    for _ in range(iterations):
        new = np.empty_like(out)
        for i in range(len(xyz)):
            neigh_labels = out[idx[i]]
            new[i] = _majority(neigh_labels)
        out = new
    return out


def main() -> None:
    p = argparse.ArgumentParser()
    p.add_argument("--xyz", type=Path, required=True, help="Numpy .npz with key 'xyz' shape (N,3) or plain XYZ csv")
    p.add_argument("--pred", type=Path, required=True, help="Numpy .npy int labels length N")
    p.add_argument("--out", type=Path, default=Path("labels_smoothed.npy"))
    p.add_argument("--k", type=int, default=16)
    p.add_argument("--iterations", type=int, default=2)
    args = p.parse_args()

    if args.xyz.suffix == ".npz":
        data = np.load(args.xyz)
        xyz = data["xyz"]
    else:
        xyz = np.loadtxt(args.xyz, usecols=(0, 1, 2))
    labels = np.load(args.pred)
    sm = smooth_labels(xyz, labels, k=args.k, iterations=args.iterations)
    np.save(args.out, sm)
    print(f"Saved smoothed labels to {args.out}, shape {sm.shape}")


if __name__ == "__main__":
    main()
