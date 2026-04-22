#!/usr/bin/env python3
"""Build CloudCompare and MCP testing artifacts from converted S3DIS room data."""

from __future__ import annotations

import argparse
import csv
import hashlib
import json
import sys
from dataclasses import dataclass
from pathlib import Path


DEFAULT_MCP_CLASSES = ("wall", "floor", "ceiling", "beam", "column", "door", "window")
UNKNOWN_COLOR = {"r": 128, "g": 128, "b": 128}


@dataclass(frozen=True)
class ScenePoint:
    x: float
    y: float
    z: float


@dataclass(frozen=True)
class LabelRow:
    point_index: int
    semantic_class: str
    instance_id: str
    source_file: str


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Generate instance-colored S3DIS point clouds and MCP-friendly JSON summaries."
    )
    parser.add_argument(
        "--input-room",
        required=True,
        type=Path,
        help="Path to one converted room directory containing scene.xyz and scene.labels.csv.",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        help="Directory for generated outputs. Defaults to the input room directory.",
    )
    parser.add_argument(
        "--mode",
        choices=("instance", "semantic"),
        default="instance",
        help="Coloring mode for the visualization export. Default: instance.",
    )
    parser.add_argument(
        "--semantic-filter",
        help=(
            "Comma-separated semantic classes to include in the MCP JSON output. "
            "Defaults to structural classes only."
        ),
    )
    parser.add_argument(
        "--include-unknown",
        action="store_true",
        help="Include unknown / empty-label instances in the MCP JSON summary.",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=1337,
        help="Deterministic color seed. Default: 1337.",
    )
    return parser.parse_args()


def parse_filter_list(raw_value: str | None) -> list[str]:
    if not raw_value:
        return []
    return [item.strip() for item in raw_value.split(",") if item.strip()]


def load_scene_points(scene_xyz_path: Path) -> list[ScenePoint]:
    points: list[ScenePoint] = []
    with scene_xyz_path.open("r", encoding="utf-8") as handle:
        for line_number, raw_line in enumerate(handle, start=1):
            line = raw_line.strip()
            if not line:
                raise ValueError(f"Blank line encountered in {scene_xyz_path} at line {line_number}.")

            parts = line.split()
            if len(parts) < 3:
                raise ValueError(
                    f"Expected 3 XYZ columns in {scene_xyz_path} at line {line_number}, got {len(parts)}."
                )

            points.append(ScenePoint(float(parts[0]), float(parts[1]), float(parts[2])))

    return points


def load_label_rows(scene_labels_path: Path) -> list[LabelRow]:
    label_rows: list[LabelRow] = []
    with scene_labels_path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        required_columns = {"point_index", "semantic_class", "instance_id", "source_file"}
        if reader.fieldnames is None or not required_columns.issubset(reader.fieldnames):
            raise ValueError(
                f"{scene_labels_path} must contain columns: {', '.join(sorted(required_columns))}."
            )

        for row_number, row in enumerate(reader, start=2):
            try:
                point_index = int(row["point_index"])
            except ValueError as exc:
                raise ValueError(
                    f"Invalid point_index in {scene_labels_path} at line {row_number}: {row['point_index']!r}."
                ) from exc

            label_rows.append(
                LabelRow(
                    point_index=point_index,
                    semantic_class=(row["semantic_class"] or "").strip(),
                    instance_id=(row["instance_id"] or "").strip(),
                    source_file=(row["source_file"] or "").strip(),
                )
            )

    return label_rows


def load_metadata(scene_metadata_path: Path) -> dict[str, object]:
    if not scene_metadata_path.exists():
        return {}

    with scene_metadata_path.open("r", encoding="utf-8") as handle:
        data = json.load(handle)
        if not isinstance(data, dict):
            raise ValueError(f"Expected an object in {scene_metadata_path}.")
        return data


def deterministic_color(seed: int, key: str) -> dict[str, int]:
    digest = hashlib.sha256(f"{seed}:{key}".encode("utf-8")).digest()
    return {
        "r": 50 + digest[0] % 206,
        "g": 50 + digest[1] % 206,
        "b": 50 + digest[2] % 206,
    }


def build_color_key(mode: str, label_row: LabelRow) -> str:
    if mode == "instance" and label_row.instance_id:
        return f"instance:{label_row.instance_id}"
    if label_row.semantic_class:
        return f"semantic:{label_row.semantic_class}"
    return "unknown"


def get_color_for_label(mode: str, label_row: LabelRow, seed: int) -> dict[str, int]:
    if not label_row.instance_id and not label_row.semantic_class:
        return dict(UNKNOWN_COLOR)
    return deterministic_color(seed, build_color_key(mode, label_row))


def should_include_in_json(label_row: LabelRow, semantic_filter: set[str], include_unknown: bool) -> bool:
    semantic_class = label_row.semantic_class.strip()
    if semantic_class == "unknown" or not semantic_class:
        return include_unknown
    return semantic_class in semantic_filter


def write_colored_point_cloud(
    output_path: Path,
    scene_points: list[ScenePoint],
    label_rows: list[LabelRow],
    mode: str,
    seed: int,
) -> None:
    with output_path.open("w", encoding="utf-8", newline="") as handle:
        for point, label_row in zip(scene_points, label_rows):
            color = get_color_for_label(mode, label_row, seed)
            handle.write(
                f"{point.x:.6f} {point.y:.6f} {point.z:.6f} {color['r']} {color['g']} {color['b']}\n"
            )


def make_instance_key(label_row: LabelRow) -> str:
    if label_row.instance_id:
        return label_row.instance_id
    if label_row.semantic_class:
        return f"{label_row.semantic_class}__unknown"
    return "unknown"


def build_instance_summary(
    scene_points: list[ScenePoint],
    label_rows: list[LabelRow],
    metadata: dict[str, object],
    mode: str,
    seed: int,
    semantic_filter: set[str],
    include_unknown: bool,
) -> dict[str, object]:
    grouped: dict[str, dict[str, object]] = {}
    filtered_point_count = 0

    for point, label_row in zip(scene_points, label_rows):
        if not should_include_in_json(label_row, semantic_filter, include_unknown):
            continue

        filtered_point_count += 1
        instance_key = make_instance_key(label_row)

        if instance_key not in grouped:
            color = get_color_for_label(mode, label_row, seed)
            grouped[instance_key] = {
                "area": metadata.get("area", ""),
                "room": metadata.get("room", ""),
                "semanticClass": label_row.semantic_class or "unknown",
                "instanceId": label_row.instance_id,
                "pointCount": 0,
                "color": color,
                "sourceLabelFile": label_row.source_file,
                "sumX": 0.0,
                "sumY": 0.0,
                "sumZ": 0.0,
                "minX": point.x,
                "minY": point.y,
                "minZ": point.z,
                "maxX": point.x,
                "maxY": point.y,
                "maxZ": point.z,
            }

        entry = grouped[instance_key]
        entry["pointCount"] += 1
        entry["sumX"] += point.x
        entry["sumY"] += point.y
        entry["sumZ"] += point.z
        entry["minX"] = min(entry["minX"], point.x)
        entry["minY"] = min(entry["minY"], point.y)
        entry["minZ"] = min(entry["minZ"], point.z)
        entry["maxX"] = max(entry["maxX"], point.x)
        entry["maxY"] = max(entry["maxY"], point.y)
        entry["maxZ"] = max(entry["maxZ"], point.z)

    instances: list[dict[str, object]] = []
    for instance_key in sorted(grouped):
        entry = grouped[instance_key]
        point_count = int(entry["pointCount"])
        centroid = [
            round(entry["sumX"] / point_count, 6),
            round(entry["sumY"] / point_count, 6),
            round(entry["sumZ"] / point_count, 6),
        ]
        min_values = [round(entry["minX"], 6), round(entry["minY"], 6), round(entry["minZ"], 6)]
        max_values = [round(entry["maxX"], 6), round(entry["maxY"], 6), round(entry["maxZ"], 6)]
        size_values = [
            round(entry["maxX"] - entry["minX"], 6),
            round(entry["maxY"] - entry["minY"], 6),
            round(entry["maxZ"] - entry["minZ"], 6),
        ]

        instances.append(
            {
                "area": entry["area"],
                "room": entry["room"],
                "semanticClass": entry["semanticClass"],
                "instanceId": entry["instanceId"],
                "pointCount": point_count,
                "color": entry["color"],
                "boundingBox": {
                    "min": min_values,
                    "max": max_values,
                    "size": size_values,
                },
                "centroid": centroid,
                "sourceLabelFile": entry["sourceLabelFile"],
            }
        )

    included_classes = sorted({item["semanticClass"] for item in instances})
    return {
        "dataset": metadata.get("dataset", "S3DIS"),
        "area": metadata.get("area", ""),
        "room": metadata.get("room", ""),
        "pointCount": len(scene_points),
        "filteredPointCount": filtered_point_count,
        "includedSemanticClasses": included_classes,
        "instanceCount": len(instances),
        "instances": instances,
    }


def main() -> int:
    args = parse_args()

    input_room = args.input_room.resolve()
    if not input_room.is_dir():
        print(f"Input room directory does not exist: {input_room}", file=sys.stderr)
        return 1

    output_dir = (args.output_dir or input_room).resolve()
    output_dir.mkdir(parents=True, exist_ok=True)

    scene_xyz_path = input_room / "scene.xyz"
    scene_labels_path = input_room / "scene.labels.csv"
    scene_metadata_path = input_room / "scene.metadata.json"

    if not scene_xyz_path.exists():
        print(f"Missing required file: {scene_xyz_path}", file=sys.stderr)
        return 1
    if not scene_labels_path.exists():
        print(f"Missing required file: {scene_labels_path}", file=sys.stderr)
        return 1

    scene_points = load_scene_points(scene_xyz_path)
    label_rows = load_label_rows(scene_labels_path)
    metadata = load_metadata(scene_metadata_path)

    if len(scene_points) != len(label_rows):
        raise ValueError(
            f"scene.xyz has {len(scene_points)} rows but scene.labels.csv has {len(label_rows)} rows."
        )

    for expected_index, label_row in enumerate(label_rows):
        if label_row.point_index != expected_index:
            raise ValueError(
                f"scene.labels.csv point_index mismatch at row {expected_index}: found {label_row.point_index}."
            )

    semantic_filter_values = parse_filter_list(args.semantic_filter)
    semantic_filter = set(semantic_filter_values or DEFAULT_MCP_CLASSES)

    color_suffix = "instance" if args.mode == "instance" else "semantic"
    colored_output_path = output_dir / f"scene_{color_suffix}_colored.xyz"
    json_output_path = output_dir / "scene_instances.json"

    write_colored_point_cloud(
        output_path=colored_output_path,
        scene_points=scene_points,
        label_rows=label_rows,
        mode=args.mode,
        seed=args.seed,
    )

    instance_summary = build_instance_summary(
        scene_points=scene_points,
        label_rows=label_rows,
        metadata=metadata,
        mode=args.mode,
        seed=args.seed,
        semantic_filter=semantic_filter,
        include_unknown=args.include_unknown,
    )

    with json_output_path.open("w", encoding="utf-8") as handle:
        json.dump(instance_summary, handle, indent=2)
        handle.write("\n")

    print(f"Wrote colored point cloud: {colored_output_path}")
    print(f"Wrote instance summary JSON: {json_output_path}")
    print(
        f"Included {instance_summary['instanceCount']} instance(s) across "
        f"{instance_summary['filteredPointCount']} filtered point(s)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
