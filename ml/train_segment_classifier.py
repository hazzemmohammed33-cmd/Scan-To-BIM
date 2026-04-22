#!/usr/bin/env python3
"""
Segment-level classical ML skeleton: load segment_features.csv + optional labels, train/test split, RF baseline.

Labels must be supplied as a CSV with columns: segment_index, label (integer or string class id).
This script is a stub — point it at real label files when available.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
import pandas as pd
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import classification_report
from sklearn.model_selection import train_test_split


FEATURE_COLS = [
    "point_count",
    "linearity",
    "planarity",
    "sphericity",
    "omnivariance",
    "anisotropy",
    "surface_variation",
    "verticality",
    "average_height",
    "average_curvature",
    "size_x",
    "size_y",
    "size_z",
]


def main() -> None:
    parser = argparse.ArgumentParser(description="Train RF on segment feature CSV + labels CSV.")
    parser.add_argument("--features", type=Path, required=True, help="Path to *_segment_features.csv from PipelineRunner")
    parser.add_argument("--labels", type=Path, required=True, help="CSV with segment_index and label columns")
    parser.add_argument("--label-column", type=str, default="label")
    parser.add_argument("--out-model", type=Path, default=Path("segment_rf.joblib"))
    args = parser.parse_args()

    feats = pd.read_csv(args.features)
    labels = pd.read_csv(args.labels)
    merged = feats.merge(labels, on="segment_index", how="inner")
    if merged.empty:
        raise SystemExit("No rows after merge — check segment_index alignment.")

    X = merged[FEATURE_COLS].values.astype(np.float64)
    y = merged[args.label_column].values

    X_train, X_test, y_train, y_test = train_test_split(X, y, test_size=0.2, random_state=42)
    clf = RandomForestClassifier(n_estimators=100, random_state=42)
    clf.fit(X_train, y_train)
    pred = clf.predict(X_test)
    print(classification_report(y_test, pred))

    try:
        import joblib

        joblib.dump(clf, args.out_model)
        print(f"Saved model to {args.out_model}")
    except ImportError:
        print("Install joblib (pip install joblib) to persist the model.")


if __name__ == "__main__":
    main()
