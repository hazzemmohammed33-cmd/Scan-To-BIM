#!/usr/bin/env python3
"""Convert S3DIS rooms into pipeline-ready XYZ files plus sidecar metadata."""

from __future__ import annotations

import argparse
import csv
import fnmatch
import json
import re
import sys
from collections import Counter, defaultdict, deque
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Iterable


ANNOTATION_NAME_PATTERN = re.compile(r"^(?P<class_name>.+)_(?P<instance_number>\d+)$")


@dataclass(frozen=True)
class RoomPoint:
    xyz: tuple[str, str, str]
    rgb: tuple[str, str, str]

    @property
    def key(self) -> tuple[str, str, str, str, str, str]:
        return self.xyz + self.rgb


@dataclass(frozen=True)
class LabelRecord:
    semantic_class: str
    instance_id: str
    source_file: str


@dataclass(frozen=True)
class RoomDescriptor:
    area_name: str
    room_name: str
    room_dir: Path
    room_file: Path
    annotations_dir: Path


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Convert Stanford S3DIS rooms into XYZ files and sidecar labels."
    )
    parser.add_argument(
        "--input-root",
        required=True,
        type=Path,
        help="Root directory containing Area_* folders.",
    )
    parser.add_argument(
        "--output-root",
        required=True,
        type=Path,
        help="Directory where converted rooms will be written.",
    )
    parser.add_argument(
        "--areas",
        help="Optional comma-separated list of area names to include, e.g. Area_1,Area_2.",
    )
    parser.add_argument(
        "--rooms",
        help="Optional comma-separated glob filters for room names, e.g. office_*.",
    )
    parser.add_argument(
        "--overwrite",
        action="store_true",
        help="Overwrite existing converted room directories.",
    )
    parser.add_argument(
        "--limit",
        type=int,
        help="Only convert the first N discovered rooms after filtering.",
    )
    parser.add_argument(
        "--strict",
        action="store_true",
        help="Fail if any room points or annotation points cannot be matched exactly.",
    )
    return parser.parse_args()


def parse_filter_list(raw_value: str | None) -> list[str]:
    if not raw_value:
        return []
    return [item.strip() for item in raw_value.split(",") if item.strip()]


def resolve_dataset_root(input_root: Path) -> Path:
    input_root = input_root.resolve()
    area_dirs = [path for path in input_root.iterdir() if path.is_dir() and path.name.startswith("Area_")]
    if area_dirs:
        return input_root

    nested_dirs = [path for path in input_root.iterdir() if path.is_dir()]
    if len(nested_dirs) == 1:
        nested_root = nested_dirs[0]
        nested_areas = [path for path in nested_root.iterdir() if path.is_dir() and path.name.startswith("Area_")]
        if nested_areas:
            return nested_root

    raise FileNotFoundError(
        f"Could not find Area_* folders under '{input_root}'. "
        "Point this tool at the S3DIS root directory."
    )


def discover_rooms(dataset_root: Path, area_filters: list[str], room_filters: list[str]) -> list[RoomDescriptor]:
    rooms: list[RoomDescriptor] = []
    for area_dir in sorted(path for path in dataset_root.iterdir() if path.is_dir() and path.name.startswith("Area_")):
        if area_filters and area_dir.name not in area_filters:
            continue

        for room_dir in sorted(path for path in area_dir.iterdir() if path.is_dir()):
            if room_dir.name.startswith("."):
                continue
            if room_filters and not any(fnmatch.fnmatch(room_dir.name, pattern) for pattern in room_filters):
                continue

            room_file = room_dir / f"{room_dir.name}.txt"
            annotations_dir = room_dir / "Annotations"
            if room_file.exists() and annotations_dir.is_dir():
                rooms.append(
                    RoomDescriptor(
                        area_name=area_dir.name,
                        room_name=room_dir.name,
                        room_dir=room_dir,
                        room_file=room_file,
                        annotations_dir=annotations_dir,
                    )
                )

    return rooms


def parse_point_line(raw_line: str, source: Path, line_number: int) -> RoomPoint:
    line = raw_line.strip()
    if not line:
        raise ValueError(f"Blank line encountered in {source} at line {line_number}.")

    parts = line.split()
    if len(parts) < 6:
        raise ValueError(
            f"Expected at least 6 columns (X Y Z R G B) in {source} at line {line_number}, got {len(parts)}."
        )

    return RoomPoint(
        xyz=(parts[0], parts[1], parts[2]),
        rgb=(parts[3], parts[4], parts[5]),
    )


def read_room_points(room_file: Path) -> list[RoomPoint]:
    points: list[RoomPoint] = []
    with room_file.open("r", encoding="utf-8") as handle:
        for line_number, raw_line in enumerate(handle, start=1):
            points.append(parse_point_line(raw_line, room_file, line_number))
    return points


def parse_annotation_identity(annotation_file: Path) -> tuple[str, str]:
    match = ANNOTATION_NAME_PATTERN.match(annotation_file.stem)
    if match:
        return match.group("class_name"), annotation_file.stem
    return annotation_file.stem, annotation_file.stem


def build_annotation_lookup(
    annotations_dir: Path, room_dir: Path
) -> tuple[dict[tuple[str, str, str, str, str, str], deque[LabelRecord]], Counter[str], int]:
    lookup: dict[tuple[str, str, str, str, str, str], deque[LabelRecord]] = defaultdict(deque)
    class_counts: Counter[str] = Counter()
    total_annotation_points = 0

    for annotation_file in sorted(annotations_dir.glob("*.txt")):
        semantic_class, instance_id = parse_annotation_identity(annotation_file)
        source_file = annotation_file.relative_to(room_dir).as_posix()

        with annotation_file.open("r", encoding="utf-8") as handle:
            for line_number, raw_line in enumerate(handle, start=1):
                point = parse_point_line(raw_line, annotation_file, line_number)
                lookup[point.key].append(
                    LabelRecord(
                        semantic_class=semantic_class,
                        instance_id=instance_id,
                        source_file=source_file,
                    )
                )
                class_counts[semantic_class] += 1
                total_annotation_points += 1

    return lookup, class_counts, total_annotation_points


def ensure_output_dir(room_output_dir: Path, overwrite: bool) -> None:
    if room_output_dir.exists():
        existing_children = list(room_output_dir.iterdir())
        if existing_children and not overwrite:
            raise FileExistsError(
                f"Output directory '{room_output_dir}' already exists. Use --overwrite to replace it."
            )
    room_output_dir.mkdir(parents=True, exist_ok=True)


def write_scene_xyz(output_file: Path, points: list[RoomPoint]) -> None:
    with output_file.open("w", encoding="utf-8", newline="") as handle:
        for point in points:
            handle.write(f"{point.xyz[0]} {point.xyz[1]} {point.xyz[2]}\n")


def write_scene_rgb(output_file: Path, points: list[RoomPoint]) -> None:
    with output_file.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(["point_index", "r", "g", "b"])
        for point_index, point in enumerate(points):
            writer.writerow([point_index, point.rgb[0], point.rgb[1], point.rgb[2]])


def write_scene_labels(output_file: Path, label_rows: list[LabelRecord]) -> None:
    with output_file.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(["point_index", "semantic_class", "instance_id", "source_file"])
        for point_index, label in enumerate(label_rows):
            writer.writerow([point_index, label.semantic_class, label.instance_id, label.source_file])


def write_metadata(output_file: Path, metadata: dict[str, object]) -> None:
    with output_file.open("w", encoding="utf-8") as handle:
        json.dump(metadata, handle, indent=2)
        handle.write("\n")


def convert_room(
    descriptor: RoomDescriptor,
    output_root: Path,
    overwrite: bool,
    strict: bool,
) -> dict[str, object]:
    room_points = read_room_points(descriptor.room_file)
    annotation_lookup, annotation_class_counts, total_annotation_points = build_annotation_lookup(
        descriptor.annotations_dir,
        descriptor.room_dir,
    )

    label_rows: list[LabelRecord] = []
    assigned_class_counts: Counter[str] = Counter()
    warnings: list[str] = []
    unmatched_room_points = 0

    unknown_label = LabelRecord(
        semantic_class="unknown",
        instance_id="",
        source_file="",
    )

    for point in room_points:
        queue = annotation_lookup.get(point.key)
        if queue:
            label = queue.popleft()
            label_rows.append(label)
            assigned_class_counts[label.semantic_class] += 1
            if not queue:
                annotation_lookup.pop(point.key, None)
        else:
            label_rows.append(unknown_label)
            assigned_class_counts["unknown"] += 1
            unmatched_room_points += 1

    unmatched_annotation_points = sum(len(queue) for queue in annotation_lookup.values())
    if unmatched_room_points:
        warnings.append(f"{unmatched_room_points} room points had no matching annotation entry.")
    if unmatched_annotation_points:
        warnings.append(f"{unmatched_annotation_points} annotation points were not consumed by the room file.")

    if strict and (unmatched_room_points or unmatched_annotation_points):
        raise ValueError(
            f"Strict conversion failed for {descriptor.area_name}/{descriptor.room_name}: "
            f"{unmatched_room_points} unmatched room points, "
            f"{unmatched_annotation_points} unmatched annotation points."
        )

    room_output_dir = output_root / descriptor.area_name / descriptor.room_name
    ensure_output_dir(room_output_dir, overwrite=overwrite)

    scene_xyz = room_output_dir / "scene.xyz"
    scene_rgb = room_output_dir / "scene.rgb.csv"
    scene_labels = room_output_dir / "scene.labels.csv"
    scene_metadata = room_output_dir / "scene.metadata.json"

    write_scene_xyz(scene_xyz, room_points)
    write_scene_rgb(scene_rgb, room_points)
    write_scene_labels(scene_labels, label_rows)

    metadata = {
        "interop_contract_version": "1.0.0",
        "dataset": "S3DIS",
        "area": descriptor.area_name,
        "room": descriptor.room_name,
        "source_room_file": str(descriptor.room_file),
        "source_annotations_dir": str(descriptor.annotations_dir),
        "point_count": len(room_points),
        "annotation_point_count": total_annotation_points,
        "matched_points": len(room_points) - unmatched_room_points,
        "unmatched_room_points": unmatched_room_points,
        "unmatched_annotation_points": unmatched_annotation_points,
        "annotation_class_counts": dict(sorted(annotation_class_counts.items())),
        "assigned_class_counts": dict(sorted(assigned_class_counts.items())),
        "warnings": warnings,
        "converted_at_utc": datetime.now(timezone.utc).isoformat(),
    }
    write_metadata(scene_metadata, metadata)

    return {
        "area": descriptor.area_name,
        "room": descriptor.room_name,
        "xyz_path": scene_xyz.relative_to(output_root).as_posix(),
        "rgb_path": scene_rgb.relative_to(output_root).as_posix(),
        "labels_path": scene_labels.relative_to(output_root).as_posix(),
        "metadata_path": scene_metadata.relative_to(output_root).as_posix(),
        "point_count": len(room_points),
        "matched_points": len(room_points) - unmatched_room_points,
        "unmatched_room_points": unmatched_room_points,
        "unmatched_annotation_points": unmatched_annotation_points,
    }


def write_index(output_root: Path, rows: Iterable[dict[str, object]]) -> None:
    index_file = output_root / "index.csv"
    with index_file.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(
            handle,
            fieldnames=[
                "area",
                "room",
                "xyz_path",
                "rgb_path",
                "labels_path",
                "metadata_path",
                "point_count",
                "matched_points",
                "unmatched_room_points",
                "unmatched_annotation_points",
            ],
        )
        writer.writeheader()
        for row in rows:
            writer.writerow(row)


def main() -> int:
    args = parse_args()

    if args.limit is not None and args.limit <= 0:
        print("--limit must be greater than 0.", file=sys.stderr)
        return 2

    area_filters = parse_filter_list(args.areas)
    room_filters = parse_filter_list(args.rooms)

    dataset_root = resolve_dataset_root(args.input_root)
    output_root = args.output_root.resolve()
    output_root.mkdir(parents=True, exist_ok=True)

    room_descriptors = discover_rooms(dataset_root, area_filters, room_filters)
    if args.limit is not None:
        room_descriptors = room_descriptors[: args.limit]

    if not room_descriptors:
        print("No matching rooms found for conversion.", file=sys.stderr)
        return 1

    print(f"Discovered {len(room_descriptors)} room(s) under {dataset_root}.")
    index_rows: list[dict[str, object]] = []

    for descriptor in room_descriptors:
        print(f"Converting {descriptor.area_name}/{descriptor.room_name}...")
        index_rows.append(
            convert_room(
                descriptor=descriptor,
                output_root=output_root,
                overwrite=args.overwrite,
                strict=args.strict,
            )
        )

    write_index(output_root, index_rows)
    print(f"Wrote {len(index_rows)} room(s) to {output_root}.")
    print(f"Dataset index: {output_root / 'index.csv'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
