#!/usr/bin/env python3
"""Benchmark current C# pipeline against Open3D sidecar prototype."""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import time
from pathlib import Path
from typing import Any


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description="Benchmark C# pipeline vs Open3D sidecar.")
    parser.add_argument("--repo-root", type=Path, required=True)
    parser.add_argument(
        "--scene-xyz",
        type=Path,
        required=True,
        help="Path to XYZ geometry file.",
    )
    parser.add_argument(
        "--sidecar-dir",
        type=Path,
        help="Optional directory containing scene.rgb.csv and scene.labels.csv.",
    )
    parser.add_argument("--output-dir", type=Path, required=True)
    parser.add_argument("--voxel-size", type=float, default=0.02)
    parser.add_argument("--normal-k", type=int, default=20)
    parser.add_argument("--segment-k", type=int, default=30)
    parser.add_argument("--segment-angle", type=float, default=5.0)
    parser.add_argument("--segment-min-size", type=int, default=50)
    return parser.parse_args()


def extract_json_summary(stdout: str) -> dict[str, Any]:
    marker = "Structured run summary:"
    marker_index = stdout.find(marker)
    if marker_index < 0:
        raise ValueError("Could not locate structured JSON summary in PipelineRunner output.")
    tail = stdout[marker_index + len(marker):]
    match = re.search(r"\{.*\}", tail, flags=re.DOTALL)
    if not match:
        raise ValueError("Could not parse JSON block from PipelineRunner output.")
    return json.loads(match.group(0))


def run_csharp(args: argparse.Namespace, scene_xyz: Path, out_dir: Path) -> dict[str, Any]:
    cmd = [
        "dotnet",
        "run",
        "--project",
        str(args.repo_root / "PipelineRunner" / "PipelineRunner.csproj"),
        "--",
        str(scene_xyz),
        str(args.voxel_size),
        "--normal-k",
        str(args.normal_k),
        "--segment-k",
        str(args.segment_k),
        "--segment-angle",
        str(args.segment_angle),
        "--segment-min-size",
        str(args.segment_min_size),
        "--output-dir",
        str(out_dir),
    ]
    started = time.perf_counter()
    proc = subprocess.run(
        cmd,
        cwd=str(args.repo_root),
        check=False,
        capture_output=True,
        text=True,
    )
    duration_ms = int((time.perf_counter() - started) * 1000)

    result: dict[str, Any] = {
        "command": cmd,
        "exit_code": proc.returncode,
        "duration_ms_wall": duration_ms,
        "stdout_tail": proc.stdout[-4000:],
        "stderr_tail": proc.stderr[-4000:],
    }
    if proc.returncode != 0:
        return result

    summary = extract_json_summary(proc.stdout)
    result["summary"] = summary
    return result


def run_open3d(args: argparse.Namespace, scene_xyz: Path, sidecar_dir: Path, out_dir: Path) -> dict[str, Any]:
    cmd = [
        sys.executable,
        str(args.repo_root / "ml" / "open3d_hvac_sidecar.py"),
        "--scene-xyz",
        str(scene_xyz),
        "--scene-dir",
        str(sidecar_dir),
        "--output-dir",
        str(out_dir),
        "--voxel-size",
        str(args.voxel_size),
    ]
    started = time.perf_counter()
    proc = subprocess.run(
        cmd,
        cwd=str(args.repo_root),
        check=False,
        capture_output=True,
        text=True,
    )
    duration_ms = int((time.perf_counter() - started) * 1000)
    result: dict[str, Any] = {
        "command": cmd,
        "exit_code": proc.returncode,
        "duration_ms_wall": duration_ms,
        "stdout_tail": proc.stdout[-4000:],
        "stderr_tail": proc.stderr[-4000:],
    }
    if proc.returncode != 0:
        return result

    report_path = out_dir / "open3d_prototype_report.json"
    if report_path.exists():
        result["report"] = json.loads(report_path.read_text(encoding="utf-8"))
    return result


def build_comparison(csharp: dict[str, Any], open3d: dict[str, Any]) -> dict[str, Any]:
    comparison: dict[str, Any] = {
        "csharp_exit_ok": csharp.get("exit_code") == 0,
        "open3d_exit_ok": open3d.get("exit_code") == 0,
        "runtime_ms": {
            "csharp_wall": csharp.get("duration_ms_wall"),
            "open3d_wall": open3d.get("duration_ms_wall"),
        },
        "quality_proxy": {},
        "notes": [
            "Quality proxy uses structural metrics only (counts/clusters), not IoU/F1 semantic scores. [NEEDS VERIFICATION]"
        ],
    }

    if csharp.get("summary"):
        cs = csharp["summary"]
        comparison["quality_proxy"]["csharp"] = {
            "input_points": cs.get("inputPoints"),
            "reduced_points": cs.get("reducedPoints"),
            "segments": cs.get("segments"),
            "segment_feature_rows": cs.get("segmentFeatureRows"),
        }

    if open3d.get("report"):
        rp = open3d["report"]
        counts = rp.get("counts", {})
        comparison["quality_proxy"]["open3d"] = {
            "input_points": counts.get("input_points"),
            "filtered_points": counts.get("filtered_points"),
            "dbscan_clusters": counts.get("dbscan_clusters"),
            "non_plane_points": counts.get("non_plane_points"),
        }

    return comparison


def main() -> int:
    args = parse_args()
    repo_root = args.repo_root.resolve()
    scene_xyz = args.scene_xyz.resolve()
    sidecar_dir = args.sidecar_dir.resolve() if args.sidecar_dir else scene_xyz.parent
    output_dir = args.output_dir.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)

    if not scene_xyz.exists():
        raise FileNotFoundError(f"Missing input XYZ: {scene_xyz}")

    csharp_out = output_dir / "csharp_run"
    open3d_out = output_dir / "open3d_run"
    csharp_out.mkdir(parents=True, exist_ok=True)
    open3d_out.mkdir(parents=True, exist_ok=True)

    csharp = run_csharp(args, scene_xyz, csharp_out)
    open3d = run_open3d(args, scene_xyz, sidecar_dir, open3d_out)
    comparison = build_comparison(csharp, open3d)

    payload = {
        "benchmark": "csharp_vs_open3d_hvac_poc",
        "scene_xyz": str(scene_xyz),
        "sidecar_dir": str(sidecar_dir),
        "outputs": {
            "csharp_dir": str(csharp_out),
            "open3d_dir": str(open3d_out),
        },
        "csharp": csharp,
        "open3d": open3d,
        "comparison": comparison,
    }

    report_path = output_dir / "benchmark_report.json"
    report_path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote benchmark report: {report_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
