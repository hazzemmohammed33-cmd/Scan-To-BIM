#!/usr/bin/env python3
"""Evaluate pipeline segmentation/classification against researcher labels."""

from __future__ import annotations

import argparse
import csv
import json
import math
import sys
from collections import Counter, defaultdict
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path
from typing import Any


@dataclass(frozen=True)
class GroundTruthLabel:
    point_index: int
    semantic_class: str
    instance_id: str
    source_file: str


@dataclass(frozen=True)
class PipelinePoint:
    point_index: int
    xyz: tuple[str, str, str]
    segment_index: int


@dataclass(frozen=True)
class SegmentRecord:
    segment_index: int
    segment_id: str
    label: str
    confidence: float | None
    evidence_summary: str


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Compare pipeline segment labels against researcher ground-truth labels."
    )
    parser.add_argument("--ground-truth-labels", required=True, type=Path)
    parser.add_argument("--ground-truth-metadata", type=Path)
    parser.add_argument("--ground-truth-xyz", type=Path)
    parser.add_argument("--pipeline-segments", required=True, type=Path)
    parser.add_argument("--pipeline-classifications", required=True, type=Path)
    parser.add_argument("--label-map", required=True, type=Path)
    parser.add_argument("--output-dir", required=True, type=Path)
    parser.add_argument(
        "--comparison-status-filter",
        default="classification_mismatch",
        help=(
            "Comma-separated segment statuses to include in filtered_segment_comparisons.csv. "
            "Use 'all' to include every status."
        ),
    )
    parser.add_argument(
        "--comparison-category-filter",
        help=(
            "Optional comma-separated categories to include in filtered_segment_comparisons.csv. "
            "Matches either pipeline_category or researcher_majority_category."
        ),
    )
    parser.add_argument(
        "--matching-method",
        choices=["point_index", "exact_xyz", "nearest_xyz"],
        default="point_index",
        help="Use ordered point indices, exact XYZ, or nearest XYZ matching when ground-truth XYZ is supplied.",
    )
    parser.add_argument(
        "--match-tolerance",
        type=float,
        default=0.005,
        help="Maximum XYZ distance for nearest_xyz matching.",
    )
    parser.add_argument(
        "--min-match-ratio",
        type=float,
        default=0.95,
        help="Minimum pipeline-point match ratio required in strict mode.",
    )
    parser.add_argument("--strict", action="store_true")
    return parser.parse_args()


def fail(message: str) -> None:
    raise SystemExit(f"ERROR: {message}")


def require_file(path: Path, label: str) -> None:
    if not path.exists():
        fail(f"{label} file not found: {path}")
    if not path.is_file():
        fail(f"{label} path is not a file: {path}")


def parse_scalar(raw: str) -> Any:
    value = raw.strip().strip("\"'")
    if value.lower() == "true":
        return True
    if value.lower() == "false":
        return False
    try:
        if "." in value:
            return float(value)
        return int(value)
    except ValueError:
        return value


def load_simple_yaml(path: Path) -> dict[str, Any]:
    """Parse the small two-level YAML subset used by evaluation_label_map.yaml."""
    result: dict[str, Any] = {}
    current_map: str | None = None

    for line_number, raw_line in enumerate(path.read_text(encoding="utf-8").splitlines(), start=1):
        line = raw_line.split("#", 1)[0].rstrip()
        if not line.strip():
            continue

        indent = len(line) - len(line.lstrip(" "))
        stripped = line.strip()
        if ":" not in stripped:
            fail(f"{path}: expected key/value at line {line_number}")

        key, value = stripped.split(":", 1)
        key = key.strip()
        value = value.strip()
        if indent == 0:
            if value == "":
                result[key] = {}
                current_map = key
            else:
                result[key] = parse_scalar(value)
                current_map = None
        elif indent == 2 and current_map:
            result[current_map][key] = parse_scalar(value)
        else:
            fail(f"{path}: unsupported YAML nesting at line {line_number}")

    return result


def normalize_researcher_label(label: str) -> str:
    return label.strip().lower()


def load_label_map(path: Path) -> dict[str, Any]:
    require_file(path, "label map")
    data = load_simple_yaml(path)
    for section in ("researcher_labels", "pipeline_labels"):
        if not isinstance(data.get(section), dict) or not data[section]:
            fail(f"{path}: missing non-empty {section}")
    data.setdefault("unmapped_policy", "warn")
    data.setdefault("candidate_policy", "normalize_with_original_label")
    acceptable = data.get("acceptable_category_matches", {})
    if isinstance(acceptable, dict):
        data["acceptable_category_matches"] = {
            str(key): {item.strip() for item in str(value).split("|") if item.strip()}
            for key, value in acceptable.items()
        }
    else:
        data["acceptable_category_matches"] = {}
    return data


def read_ground_truth_labels(path: Path) -> list[GroundTruthLabel]:
    require_file(path, "ground-truth labels")
    labels: list[GroundTruthLabel] = []
    seen: set[int] = set()
    with path.open("r", encoding="utf-8", newline="") as handle:
        reader = csv.DictReader(handle)
        required = {"point_index", "semantic_class", "instance_id", "source_file"}
        if not reader.fieldnames or not required.issubset(set(reader.fieldnames)):
            fail(f"{path}: expected columns {sorted(required)}")
        for row_number, row in enumerate(reader, start=2):
            try:
                point_index = int(row["point_index"])
            except (TypeError, ValueError):
                fail(f"{path}: invalid point_index at row {row_number}")
            if point_index in seen:
                fail(f"{path}: duplicate point_index {point_index} at row {row_number}")
            seen.add(point_index)
            semantic_class = (row.get("semantic_class") or "unknown").strip() or "unknown"
            labels.append(
                GroundTruthLabel(
                    point_index=point_index,
                    semantic_class=semantic_class,
                    instance_id=(row.get("instance_id") or "").strip(),
                    source_file=(row.get("source_file") or "").strip(),
                )
            )
    labels.sort(key=lambda item: item.point_index)
    for expected, item in enumerate(labels):
        if item.point_index != expected:
            fail(f"{path}: point indices must be contiguous from 0; missing {expected}")
    return labels


def read_xyz_points(path: Path) -> list[tuple[str, str, str]]:
    require_file(path, "ground-truth XYZ")
    points: list[tuple[str, str, str]] = []
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        if not raw_line.strip() or raw_line.startswith("#"):
            continue
        parts = raw_line.split()
        if len(parts) < 3:
            fail(f"{path}: expected at least X Y Z columns")
        points.append(normalize_xyz(parts[0], parts[1], parts[2]))
    return points


def normalize_xyz(x: str, y: str, z: str) -> tuple[str, str, str]:
    try:
        return (f"{float(x):.6f}", f"{float(y):.6f}", f"{float(z):.6f}")
    except ValueError:
        fail(f"Invalid XYZ coordinate: {x} {y} {z}")


def read_pipeline_points(path: Path) -> list[PipelinePoint]:
    require_file(path, "pipeline segments")
    points: list[PipelinePoint] = []
    current_color: tuple[str, str, str] | None = None
    segment_index = -1
    for raw_line in path.read_text(encoding="utf-8").splitlines():
        if not raw_line.strip() or raw_line.startswith("#"):
            continue
        parts = raw_line.split()
        if len(parts) < 6:
            fail(f"{path}: expected X Y Z R G B rows")
        color = (parts[3], parts[4], parts[5])
        if color != current_color:
            segment_index += 1
            current_color = color
        points.append(
            PipelinePoint(
                point_index=len(points),
                xyz=normalize_xyz(parts[0], parts[1], parts[2]),
                segment_index=segment_index,
            )
        )
    if not points:
        fail(f"{path}: no pipeline points found")
    return points


def compact_evidence(classification: dict[str, Any]) -> str:
    evidence = classification.get("context_evidence")
    if not isinstance(evidence, dict):
        return ""
    keys = [
        "rule_outcome",
        "review_subtype",
        "orientation",
        "z_band_relation",
        "room_boundary_support",
        "wall_line_support",
        "mixed_orientation_reason",
    ]
    parts = [f"{key}={evidence[key]}" for key in keys if evidence.get(key) not in (None, "", [])]
    return "; ".join(parts)


def load_classifications(path: Path) -> dict[int, SegmentRecord]:
    require_file(path, "pipeline classifications")
    records: dict[int, SegmentRecord] = {}
    if path.suffix.lower() == ".json":
        data = json.loads(path.read_text(encoding="utf-8"))
        rows = data.get("classifications")
        if not isinstance(rows, list):
            fail(f"{path}: missing classifications array")
        for row in rows:
            if "segment_index" not in row:
                fail(f"{path}: classification missing segment_index")
            index = int(row["segment_index"])
            records[index] = SegmentRecord(
                segment_index=index,
                segment_id=str(row.get("segment_id") or f"segment_{index:06d}"),
                label=str(row.get("label") or "Unknown"),
                confidence=float(row["confidence"]) if row.get("confidence") is not None else None,
                evidence_summary=compact_evidence(row),
            )
    elif path.suffix.lower() == ".csv":
        with path.open("r", encoding="utf-8", newline="") as handle:
            reader = csv.DictReader(handle)
            if not reader.fieldnames or "segment_index" not in reader.fieldnames or "label" not in reader.fieldnames:
                fail(f"{path}: expected segment_index and label columns")
            for row in reader:
                index = int(row["segment_index"])
                confidence = row.get("confidence")
                records[index] = SegmentRecord(
                    segment_index=index,
                    segment_id=f"segment_{index:06d}",
                    label=row.get("label") or "Unknown",
                    confidence=float(confidence) if confidence else None,
                    evidence_summary=(row.get("residual_reason") or "").strip(),
                )
    else:
        fail(f"{path}: expected JSON or CSV classifications")
    return records


def map_label(
    label: str,
    mapping: dict[str, str],
    warnings: list[str],
    label_kind: str,
    strict: bool,
    normalize_key: bool = False,
) -> str:
    key = normalize_researcher_label(label) if normalize_key else label
    if key in mapping:
        return str(mapping[key])
    message = f"Unmapped {label_kind} label '{label}'"
    if strict:
        fail(message)
    warnings.append(message)
    return "unmapped"


def build_matches(
    pipeline_points: list[PipelinePoint],
    labels: list[GroundTruthLabel],
    matching_method: str,
    gt_xyz: list[tuple[str, str, str]] | None,
    match_tolerance: float,
) -> tuple[dict[int, int], int]:
    if matching_method == "point_index":
        return {
            point.point_index: point.point_index
            for point in pipeline_points
            if point.point_index < len(labels)
        }, max(0, len(pipeline_points) - len(labels))

    if gt_xyz is None:
        fail("--matching-method exact_xyz requires --ground-truth-xyz")
    if matching_method == "exact_xyz":
        xyz_to_indices: dict[tuple[str, str, str], list[int]] = defaultdict(list)
        for index, xyz in enumerate(gt_xyz):
            xyz_to_indices[xyz].append(index)
        matches: dict[int, int] = {}
        unmatched = 0
        for point in pipeline_points:
            candidates = xyz_to_indices.get(point.xyz)
            if candidates:
                matches[point.point_index] = candidates.pop(0)
            else:
                unmatched += 1
        return matches, unmatched

    try:
        from scipy.spatial import cKDTree
    except ImportError:
        fail("nearest_xyz matching requires scipy; install ml/requirements.txt")

    gt_float = [(float(x), float(y), float(z)) for x, y, z in gt_xyz]
    pipeline_float = [(float(x), float(y), float(z)) for x, y, z in (p.xyz for p in pipeline_points)]
    tree = cKDTree(gt_float)
    distances, indices = tree.query(pipeline_float, k=1, workers=-1)
    matches = {}
    unmatched = 0
    for point, distance, gt_index in zip(pipeline_points, distances, indices):
        if float(distance) <= match_tolerance:
            matches[point.point_index] = int(gt_index)
        else:
            unmatched += 1
    return matches, unmatched


def safe_ratio(numerator: int, denominator: int) -> float | None:
    if denominator == 0:
        return None
    return numerator / denominator


def round_metric(value: float | None) -> str:
    if value is None or math.isnan(value):
        return ""
    return f"{value:.6f}"


def parse_filter_set(raw_value: str | None) -> set[str] | None:
    if raw_value is None:
        return None
    values = {item.strip() for item in raw_value.split(",") if item.strip()}
    if not values or "all" in {value.lower() for value in values}:
        return None
    return values


def evaluate(args: argparse.Namespace) -> dict[str, Any]:
    label_map = load_label_map(args.label_map)
    gt_labels = read_ground_truth_labels(args.ground_truth_labels)
    gt_metadata = {}
    if args.ground_truth_metadata:
        require_file(args.ground_truth_metadata, "ground-truth metadata")
        gt_metadata = json.loads(args.ground_truth_metadata.read_text(encoding="utf-8"))
    gt_xyz = read_xyz_points(args.ground_truth_xyz) if args.ground_truth_xyz else None
    pipeline_points = read_pipeline_points(args.pipeline_segments)
    classifications = load_classifications(args.pipeline_classifications)

    matches, unmatched_pipeline_points = build_matches(
        pipeline_points, gt_labels, args.matching_method, gt_xyz, args.match_tolerance
    )
    match_ratio = len(matches) / len(pipeline_points)
    if args.strict and match_ratio < args.min_match_ratio:
        fail(
            f"matched point ratio {match_ratio:.4f} is below required {args.min_match_ratio:.4f}"
        )

    warnings: list[str] = []
    researcher_map = label_map["researcher_labels"]
    pipeline_map = label_map["pipeline_labels"]
    acceptable_category_matches: dict[str, set[str]] = label_map["acceptable_category_matches"]

    gt_categories: dict[int, str] = {}
    for label in gt_labels:
        gt_categories[label.point_index] = map_label(
            label.semantic_class, researcher_map, warnings, "researcher", args.strict, normalize_key=True
        )

    segment_points: dict[int, list[PipelinePoint]] = defaultdict(list)
    for point in pipeline_points:
        segment_points[point.segment_index].append(point)

    gt_category_totals = Counter(gt_categories.values())
    pipeline_category_totals: Counter[str] = Counter()
    confusion: Counter[tuple[str, str]] = Counter()
    segment_comparisons: list[dict[str, Any]] = []

    gt_instance_to_segments: dict[str, Counter[int]] = defaultdict(Counter)
    gt_category_to_segments: dict[str, Counter[int]] = defaultdict(Counter)
    segmentation_diagnostics: list[dict[str, Any]] = []

    for segment_index in sorted(segment_points):
        points = segment_points[segment_index]
        classification = classifications.get(
            segment_index,
            SegmentRecord(segment_index, f"segment_{segment_index:06d}", "Unknown", None, ""),
        )
        pipeline_category = map_label(
            classification.label, pipeline_map, warnings, "pipeline", args.strict
        )
        matched_labels: list[GroundTruthLabel] = []
        researcher_label_counts: Counter[str] = Counter()
        researcher_category_counts: Counter[str] = Counter()
        researcher_instance_counts: Counter[str] = Counter()

        for point in points:
            gt_index = matches.get(point.point_index)
            if gt_index is None:
                continue
            gt_label = gt_labels[gt_index]
            gt_category = gt_categories[gt_index]
            matched_labels.append(gt_label)
            researcher_label_counts[gt_label.semantic_class] += 1
            researcher_category_counts[gt_category] += 1
            if gt_label.instance_id:
                researcher_instance_counts[gt_label.instance_id] += 1
                gt_instance_to_segments[gt_label.instance_id][segment_index] += 1
            gt_category_to_segments[gt_category][segment_index] += 1
            pipeline_category_totals[pipeline_category] += 1
            confusion[(gt_category, pipeline_category)] += 1

        if matched_labels:
            majority_label, majority_count = researcher_label_counts.most_common(1)[0]
            majority_category, majority_category_count = researcher_category_counts.most_common(1)[0]
            purity = safe_ratio(majority_category_count, len(matched_labels))
            coverage = safe_ratio(majority_category_count, gt_category_totals[majority_category])
            if pipeline_category == "unmapped" or majority_category == "unmapped":
                status = "unmapped"
            elif pipeline_category != majority_category and pipeline_category in acceptable_category_matches.get(majority_category, set()):
                status = "acceptable_non_target"
            elif pipeline_category != majority_category:
                status = "classification_mismatch"
            elif len(researcher_category_counts) > 1:
                status = "mixed_segment"
            else:
                status = "match"
        else:
            majority_label = ""
            majority_count = 0
            majority_category = "unmatched"
            purity = None
            coverage = None
            status = "unmatched"

        if len(researcher_category_counts) > 1:
            segmentation_diagnostics.append(
                {
                    "diagnostic_type": "mixed_label",
                    "pipeline_segment_ids": classification.segment_id,
                    "researcher_instance_ids": "|".join(sorted(k for k in researcher_instance_counts if k)),
                    "researcher_labels": "|".join(
                        f"{label}:{count}" for label, count in researcher_label_counts.most_common()
                    ),
                    "point_count": len(matched_labels),
                    "severity": "medium",
                    "notes": "Pipeline segment contains multiple researcher categories.",
                }
            )
        if len(researcher_instance_counts) > 1:
            segmentation_diagnostics.append(
                {
                    "diagnostic_type": "under_segmented",
                    "pipeline_segment_ids": classification.segment_id,
                    "researcher_instance_ids": "|".join(sorted(researcher_instance_counts)),
                    "researcher_labels": "|".join(
                        f"{label}:{count}" for label, count in researcher_label_counts.most_common()
                    ),
                    "point_count": len(matched_labels),
                    "severity": "high",
                    "notes": "Pipeline segment covers multiple researcher instances.",
                }
            )
        if not matched_labels:
            segmentation_diagnostics.append(
                {
                    "diagnostic_type": "unmatched_pipeline_segment",
                    "pipeline_segment_ids": classification.segment_id,
                    "researcher_instance_ids": "",
                    "researcher_labels": "",
                    "point_count": len(points),
                    "severity": "high",
                    "notes": "Pipeline segment has no matched researcher points.",
                }
            )

        segment_comparisons.append(
            {
                "segment_id": classification.segment_id,
                "segment_index": segment_index,
                "pipeline_label": classification.label,
                "pipeline_category": pipeline_category,
                "researcher_majority_label": majority_label,
                "researcher_majority_category": majority_category,
                "matched_point_count": len(matched_labels),
                "segment_point_count": len(points),
                "majority_point_count": majority_count,
                "purity": purity,
                "coverage": coverage,
                "status": status,
                "secondary_researcher_labels": "|".join(
                    f"{label}:{count}" for label, count in researcher_label_counts.most_common()[1:]
                ),
                "evidence_summary": classification.evidence_summary,
            }
        )

    for instance_id, segment_counts in sorted(gt_instance_to_segments.items()):
        meaningful_segments = [index for index, count in segment_counts.items() if count > 0]
        if len(meaningful_segments) > 1:
            labels_for_instance = Counter(
                gt_labels[index].semantic_class
                for index, category in gt_categories.items()
                if gt_labels[index].instance_id == instance_id
            )
            segmentation_diagnostics.append(
                {
                    "diagnostic_type": "over_segmented",
                    "pipeline_segment_ids": "|".join(f"segment_{idx:06d}" for idx in meaningful_segments),
                    "researcher_instance_ids": instance_id,
                    "researcher_labels": "|".join(labels_for_instance),
                    "point_count": sum(segment_counts.values()),
                    "severity": "medium",
                    "notes": "Researcher instance is split across multiple pipeline segments.",
                }
            )

    matched_gt_indices = set(matches.values())
    for label in gt_labels:
        if label.point_index not in matched_gt_indices:
            segmentation_diagnostics.append(
                {
                    "diagnostic_type": "unmatched_ground_truth_instance",
                    "pipeline_segment_ids": "",
                    "researcher_instance_ids": label.instance_id,
                    "researcher_labels": label.semantic_class,
                    "point_count": 1,
                    "severity": "low",
                    "notes": "Researcher point was not matched to any pipeline point.",
                }
            )

    categories = sorted(set(gt_category_totals) | set(pipeline_category_totals))
    category_metrics: list[dict[str, Any]] = []
    for category in categories:
        researcher_count = gt_category_totals[category]
        pipeline_count = pipeline_category_totals[category]
        true_positive = confusion[(category, category)]
        acceptable_positive = sum(
            confusion[(category, accepted_category)]
            for accepted_category in acceptable_category_matches.get(category, set())
        )
        scored_positive = true_positive + acceptable_positive
        false_positive = pipeline_count - true_positive
        false_negative = researcher_count - scored_positive
        precision = safe_ratio(true_positive, true_positive + false_positive)
        recall = safe_ratio(scored_positive, scored_positive + false_negative)
        f1 = None
        if precision is not None and recall is not None and (precision + recall) > 0:
            f1 = 2 * precision * recall / (precision + recall)
        category_metrics.append(
            {
                "category": category,
                "researcher_point_count": researcher_count,
                "pipeline_point_count": pipeline_count,
                "true_positive_points": true_positive,
                "acceptable_positive_points": acceptable_positive,
                "false_positive_points": false_positive,
                "false_negative_points": false_negative,
                "precision": precision,
                "recall": recall,
                "f1": f1,
                "status": "measured" if researcher_count else "not_applicable",
            }
        )

    confusion_rows = [
        {
            "researcher_category": researcher_category,
            "pipeline_category": pipeline_category,
            "point_count": count,
            "segment_count": len(
                {
                    row["segment_id"]
                    for row in segment_comparisons
                    if row["researcher_majority_category"] == researcher_category
                    and row["pipeline_category"] == pipeline_category
                }
            ),
            "status": "acceptable"
            if pipeline_category in acceptable_category_matches.get(researcher_category, set())
            else ("match" if researcher_category == pipeline_category else "mismatch"),
        }
        for (researcher_category, pipeline_category), count in sorted(confusion.items())
    ]

    summary = {
        "pipeline_segments_evaluated": len(segment_comparisons),
        "matched_points": len(matches),
        "unmatched_pipeline_points": unmatched_pipeline_points,
        "unmatched_researcher_points": max(0, len(gt_labels) - len(matches)),
        "match_ratio": match_ratio,
        "segment_matches": sum(1 for row in segment_comparisons if row["status"] == "match"),
        "acceptable_non_target_segments": sum(
            1 for row in segment_comparisons if row["status"] == "acceptable_non_target"
        ),
        "segment_classification_mismatches": sum(
            1 for row in segment_comparisons if row["status"] == "classification_mismatch"
        ),
        "mixed_label_segments": sum(
            1 for row in segment_comparisons if row["status"] == "mixed_segment"
        ),
        "unmapped_label_count": sum(1 for warning in warnings if warning.startswith("Unmapped")),
        "over_segmentation_diagnostics": sum(
            1 for row in segmentation_diagnostics if row["diagnostic_type"] == "over_segmented"
        ),
        "under_segmentation_diagnostics": sum(
            1 for row in segmentation_diagnostics if row["diagnostic_type"] == "under_segmented"
        ),
    }

    if not segment_comparisons:
        fail("no pipeline segments were evaluable")
    if args.strict and not matches:
        fail("no matched points found")

    return {
        "schema_version": "1.0",
        "artifact_type": "ground_truth_evaluation",
        "scene_id": gt_metadata.get("room") or gt_metadata.get("scene_id") or args.ground_truth_labels.stem,
        "created_at_utc": datetime.now(timezone.utc).isoformat(),
        "inputs": {
            "ground_truth_labels": str(args.ground_truth_labels),
            "ground_truth_metadata": str(args.ground_truth_metadata) if args.ground_truth_metadata else None,
            "ground_truth_xyz": str(args.ground_truth_xyz) if args.ground_truth_xyz else None,
            "pipeline_segments": str(args.pipeline_segments),
            "pipeline_classifications": str(args.pipeline_classifications),
        },
        "label_map": {
            "path": str(args.label_map),
            "schema_version": label_map.get("schema_version"),
            "map_version": label_map.get("map_version"),
            "candidate_policy": label_map.get("candidate_policy"),
            "unmapped_policy": label_map.get("unmapped_policy"),
            "acceptable_category_matches": {
                key: sorted(values)
                for key, values in acceptable_category_matches.items()
            },
        },
        "matching": {
            "method": args.matching_method,
            "match_tolerance": args.match_tolerance if args.matching_method == "nearest_xyz" else None,
            "min_match_ratio": args.min_match_ratio,
            "strict": args.strict,
            "matched_points": len(matches),
            "pipeline_point_count": len(pipeline_points),
            "ground_truth_point_count": len(gt_labels),
            "match_ratio": match_ratio,
            "unmatched_pipeline_points": unmatched_pipeline_points,
            "unmatched_researcher_points": max(0, len(gt_labels) - len(matches)),
        },
        "filters": {
            "comparison_status_filter": args.comparison_status_filter,
            "comparison_category_filter": args.comparison_category_filter,
        },
        "summary": summary,
        "category_metrics": category_metrics,
        "confusion_matrix": confusion_rows,
        "segment_comparisons": segment_comparisons,
        "segmentation_diagnostics": segmentation_diagnostics,
        "warnings": warnings,
    }


def write_csv(path: Path, rows: list[dict[str, Any]], fieldnames: list[str]) -> None:
    with path.open("w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=fieldnames)
        writer.writeheader()
        for row in rows:
            formatted = dict(row)
            for key, value in list(formatted.items()):
                if isinstance(value, float):
                    formatted[key] = round_metric(value)
            writer.writerow(formatted)


def write_summary(path: Path, report: dict[str, Any]) -> None:
    mismatches = [
        row for row in report["segment_comparisons"] if row["status"] == "classification_mismatch"
    ]
    diagnostics = report["segmentation_diagnostics"]
    confusion = sorted(
        report["confusion_matrix"],
        key=lambda row: row["point_count"],
        reverse=True,
    )
    lines = [
        "# Ground Truth Evaluation Summary",
        "",
        f"Scene: `{report['scene_id']}`",
        f"Matched points: {report['matching']['matched_points']} / {report['matching']['pipeline_point_count']} pipeline points",
        f"Segment matches: {report['summary']['segment_matches']}",
        f"Acceptable non-target segments: {report['summary']['acceptable_non_target_segments']}",
        f"Segment classification mismatches: {report['summary']['segment_classification_mismatches']}",
        f"Segmentation diagnostics: {len(diagnostics)}",
        "",
        "## Segment Mismatches",
    ]
    if mismatches:
        for row in mismatches[:20]:
            lines.append(
                f"- `{row['segment_id']}`: pipeline `{row['pipeline_label']}` "
                f"({row['pipeline_category']}) vs researcher `{row['researcher_majority_label']}` "
                f"({row['researcher_majority_category']}); matched points {row['matched_point_count']}"
            )
    else:
        lines.append("- None")
    lines.extend(["", "## Top Confusions"])
    shown_confusions = 0
    for row in confusion:
        if row["status"] == "mismatch":
            lines.append(
                f"- researcher `{row['researcher_category']}` -> pipeline `{row['pipeline_category']}`: {row['point_count']} points"
            )
            shown_confusions += 1
            if shown_confusions >= 10:
                break
    if shown_confusions == 0:
        lines.append("- None")
    lines.extend(["", "## Warnings"])
    if report["warnings"]:
        lines.extend(f"- {warning}" for warning in report["warnings"])
    else:
        lines.append("- None")
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")


def write_outputs(report: dict[str, Any], output_dir: Path) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)
    (output_dir / "evaluation_report.json").write_text(
        json.dumps(report, indent=2), encoding="utf-8"
    )
    write_csv(
        output_dir / "segment_comparisons.csv",
        report["segment_comparisons"],
        [
            "segment_id",
            "segment_index",
            "pipeline_label",
            "pipeline_category",
            "researcher_majority_label",
            "researcher_majority_category",
            "matched_point_count",
            "segment_point_count",
            "majority_point_count",
            "purity",
            "coverage",
            "status",
            "secondary_researcher_labels",
            "evidence_summary",
        ],
    )
    status_filter = parse_filter_set(report["filters"].get("comparison_status_filter"))
    category_filter = parse_filter_set(report["filters"].get("comparison_category_filter"))
    filtered_segment_rows = []
    for row in report["segment_comparisons"]:
        if status_filter is not None and row["status"] not in status_filter:
            continue
        if category_filter is not None and (
            row["pipeline_category"] not in category_filter
            and row["researcher_majority_category"] not in category_filter
        ):
            continue
        filtered_segment_rows.append(row)
    write_csv(
        output_dir / "filtered_segment_comparisons.csv",
        filtered_segment_rows,
        [
            "segment_id",
            "segment_index",
            "pipeline_label",
            "pipeline_category",
            "researcher_majority_label",
            "researcher_majority_category",
            "matched_point_count",
            "segment_point_count",
            "majority_point_count",
            "purity",
            "coverage",
            "status",
            "secondary_researcher_labels",
            "evidence_summary",
        ],
    )
    write_csv(
        output_dir / "category_metrics.csv",
        report["category_metrics"],
        [
            "category",
            "researcher_point_count",
            "pipeline_point_count",
            "true_positive_points",
            "acceptable_positive_points",
            "false_positive_points",
            "false_negative_points",
            "precision",
            "recall",
            "f1",
            "status",
        ],
    )
    write_csv(
        output_dir / "confusion_matrix.csv",
        report["confusion_matrix"],
        ["researcher_category", "pipeline_category", "point_count", "segment_count", "status"],
    )
    write_csv(
        output_dir / "segmentation_diagnostics.csv",
        report["segmentation_diagnostics"],
        [
            "diagnostic_type",
            "pipeline_segment_ids",
            "researcher_instance_ids",
            "researcher_labels",
            "point_count",
            "severity",
            "notes",
        ],
    )
    write_summary(output_dir / "summary.md", report)


def main() -> int:
    args = parse_args()
    for label, path in (
        ("pipeline segments", args.pipeline_segments),
        ("pipeline classifications", args.pipeline_classifications),
        ("ground-truth labels", args.ground_truth_labels),
        ("label map", args.label_map),
    ):
        require_file(path, label)
    report = evaluate(args)
    write_outputs(report, args.output_dir)
    print(f"Wrote ground-truth evaluation report to {args.output_dir}")
    print(
        "Matched "
        f"{report['matching']['matched_points']} / {report['matching']['pipeline_point_count']} pipeline points; "
        f"{report['summary']['segment_classification_mismatches']} classification mismatches."
    )
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except SystemExit:
        raise
    except Exception as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        raise SystemExit(1)
