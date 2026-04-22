#!/usr/bin/env python3
"""
Load Craslab-style (or generic) ASCII point clouds with a label column.

Expected format (whitespace-separated), one point per line:
  X Y Z ... label

The label column index is configurable (default: last column).
Comments (# or //) and blank lines are skipped.
"""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np


def load_labeled_xyz(
    path: Path,
    label_column: int = -1,
    num_columns_min: int = 4,
) -> tuple[np.ndarray, np.ndarray]:
    xs: list[list[float]] = []
    ys: list[float] = []
    with path.open("r", encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#") or line.startswith("//"):
                continue
            parts = line.split()
            if len(parts) < num_columns_min:
                continue
            vals = [float(p) for p in parts]
            lbl = vals[label_column]
            xyz = vals[:3]
            xs.append(xyz)
            ys.append(lbl)
    if not xs:
        raise ValueError(f"No data rows parsed from {path}")
    return np.array(xs, dtype=np.float64), np.array(ys)


def main() -> None:
    p = argparse.ArgumentParser(description="Smoke-test loader for labeled ASCII.")
    p.add_argument("path", type=Path)
    args = p.parse_args()
    xyz, y = load_labeled_xyz(args.path)
    print(f"Points: {xyz.shape[0]}, labels: {len(np.unique(y))} unique")


if __name__ == "__main__":
    main()
