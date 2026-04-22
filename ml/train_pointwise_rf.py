#!/usr/bin/env python3
"""
Per-point Tier 2 skeleton: neighborhood PCA features + RandomForest (Craslab-style ASCII).

Downsample or subsample for large clouds. Uses sklearn PCA on kNN neighborhoods in 3D.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

import numpy as np

_ROOT = Path(__file__).resolve().parent
if str(_ROOT) not in sys.path:
    sys.path.insert(0, str(_ROOT))
from sklearn.decomposition import PCA
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import classification_report
from sklearn.model_selection import train_test_split
from sklearn.neighbors import NearestNeighbors

from craslab_ascii_loader import load_labeled_xyz


def neighborhood_pca_features(xyz: np.ndarray, k: int = 32) -> np.ndarray:
    """First three PCA eigenvalues (normalized) per point from kNN patch."""
    nbrs = NearestNeighbors(n_neighbors=k, algorithm="kd_tree").fit(xyz)
    _, indices = nbrs.kneighbors(xyz)
    feats = np.zeros((len(xyz), 3), dtype=np.float64)
    pca = PCA(n_components=3)
    for i in range(len(xyz)):
        patch = xyz[indices[i]]
        pca.fit(patch)
        ev = pca.explained_variance_
        s = ev.sum() + 1e-12
        feats[i] = ev[:3] / s
    return feats


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--ascii", type=Path, required=True, help="Labeled XYZ ASCII from Craslab or similar")
    parser.add_argument("--max-points", type=int, default=50_000, help="Random subsample cap for prototyping")
    parser.add_argument("--knn", type=int, default=32)
    args = parser.parse_args()

    xyz, y = load_labeled_xyz(args.ascii)
    if len(xyz) > args.max_points:
        rng = np.random.default_rng(42)
        idx = rng.choice(len(xyz), size=args.max_points, replace=False)
        xyz, y = xyz[idx], y[idx]

    X = neighborhood_pca_features(xyz, k=args.knn)
    X_train, X_test, y_train, y_test = train_test_split(X, y, test_size=0.2, random_state=42)
    clf = RandomForestClassifier(n_estimators=100, random_state=42, n_jobs=-1)
    clf.fit(X_train, y_train)
    pred = clf.predict(X_test)
    print(classification_report(y_test, pred))


if __name__ == "__main__":
    main()
