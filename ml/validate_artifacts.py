"""Validate durable PointCloudPipeline artifacts for local smoke runs.

This validator is intentionally lightweight at first: it checks versioned JSON
contracts, method-id presence, review/final promotion rules, and common report
shape. It is deterministic and local-only.
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from typing import Any


REQUIRED_SCHEMA_FILES = {
    "*_ingest_report.json",
    "*_cleaning_report.json",
    "*_segment_classifications.json",
    "*_registration_report.json",
    "*_layout_candidates.json",
    "*_hvac_fits.json",
    "*_bim_handoff.json",
    "*_revit_bim_qa.json",
}

KNOWN_METHOD_IDS = {
    "io.e57_input",
    "io.recap_rcp_rcs_link",
    "clean.statistical_outlier",
    "clean.radius_outlier",
    "clean.conditional_passthrough",
    "downsample.voxel_grid",
    "segment.adaptive_region_growing",
    "features.pca_normals",
    "features.color_rgb_intensity",
    "features.multiscale_curvature_roughness",
    "classify.structural_context_pass",
    "classify.coplanar_structural_assembly",
    "classify.mixed_orientation_split",
    "classify.column_context_pass",
    "classify.post_beam_wall_recovery",
    "classify.hvac_wall_clearance",
    "classify.beam_span_ceiling_context",
    "classify.opening_color_depth_review",
    "classify.window_instance_consolidation",
    "layout.z_band_quality",
    "layout.cloud2bim_slab_detection",
    "layout.cloud2bim_storey_split",
    "layout.plane_surface_fit",
    "layout.wall_vertical_distribution",
    "layout.cloud2bim_wall_contours",
    "layout.iterative_ransac_lines",
    "layout.cloud2bim_zone_boundaries",
    "layout.opening_gap_candidates",
    "registration.icp_refinement",
    "registration.image_feature_matching",
    "mep.pipe_cylinder_fit",
    "mep.normal_region_growing_pipe",
    "mep.pipe_run_similarity_joints",
    "mep.axis_tracing_connections",
    "mep.centerline_component_rules",
    "mep.cross_section_slice_fit",
    "mep.duct_obb_fit",
    "mep.endpoint_elbow_rules",
    "mep.external_semantic_hint_transfer",
    "mep.model_based_object_finding_deferred",
    "bim.rule_mapping",
    "bim.dynamo_revit_reconstruction",
    "bim.ifc_revit_handoff",
}

RETIRED_ACTIVE_SEGMENT_LABELS = {"Beam", "Column", "Wall", "WallCandidate"}


def load_json(path: Path) -> dict[str, Any]:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except json.JSONDecodeError as exc:
        raise ValueError(f"{path}: invalid JSON: {exc}") from exc
    if not isinstance(data, dict):
        raise ValueError(f"{path}: root must be a JSON object")
    return data


def validate_schema_version(path: Path, data: dict[str, Any]) -> None:
    if not data.get("schema_version"):
        raise ValueError(f"{path}: missing schema_version")


def validate_method_ids(path: Path, data: dict[str, Any]) -> None:
    method_ids = data.get("method_ids")
    candidates = data.get("candidates")
    objects = data.get("objects")
    classifications = data.get("classifications")
    if method_ids is None and candidates is None and objects is None and classifications is None:
        return

    if method_ids is not None:
        if not isinstance(method_ids, list):
            raise ValueError(f"{path}: method_ids must be a list")
        validate_method_id_list(path, "method_ids", method_ids)

    for collection_name, collection in (("candidates", candidates), ("objects", objects), ("classifications", classifications)):
        if collection is None:
            continue
        if not isinstance(collection, list):
            raise ValueError(f"{path}: {collection_name} must be a list")
        for index, item in enumerate(collection):
            if not isinstance(item, dict):
                raise ValueError(f"{path}: {collection_name}[{index}] must be an object")
            ids = item.get("method_ids")
            if ids is not None:
                if not isinstance(ids, list):
                    raise ValueError(f"{path}: {collection_name}[{index}].method_ids must be a list")
                validate_method_id_list(path, f"{collection_name}[{index}].method_ids", ids)


def validate_method_id_list(path: Path, field: str, ids: list[Any]) -> None:
    for method_id in ids:
        if not isinstance(method_id, str) or not method_id:
            raise ValueError(f"{path}: {field} entries must be non-empty strings")
        if method_id not in KNOWN_METHOD_IDS:
            raise ValueError(f"{path}: {field} contains unknown method id '{method_id}'")


def validate_segment_classifications(path: Path, data: dict[str, Any]) -> None:
    classifications = data.get("classifications")
    palette = data.get("palette")
    if not isinstance(classifications, list):
        raise ValueError(f"{path}: classifications must be a list")
    if not isinstance(palette, dict):
        raise ValueError(f"{path}: palette must be an object")
    if "CableTray" in palette:
        raise ValueError(f"{path}: palette must not include CableTray for this feature")
    retired_palette_labels = RETIRED_ACTIVE_SEGMENT_LABELS.intersection(palette)
    if retired_palette_labels:
        labels = ", ".join(sorted(retired_palette_labels))
        raise ValueError(f"{path}: palette contains retired active label(s): {labels}")
    review_subtype_palette = data.get("review_subtype_palette")
    if review_subtype_palette is not None and not isinstance(review_subtype_palette, dict):
        raise ValueError(f"{path}: review_subtype_palette must be an object")
    if isinstance(review_subtype_palette, dict) and "CableTray" in review_subtype_palette:
        raise ValueError(f"{path}: review_subtype_palette must not include CableTray for this feature")
    if isinstance(review_subtype_palette, dict) and "beam_like_review" in review_subtype_palette:
        raise ValueError(f"{path}: review_subtype_palette must not include retired beam_like_review for active artifacts")
    semantic_xyz = data.get("semantic_xyz_path")
    if semantic_xyz is not None and not isinstance(semantic_xyz, str):
        raise ValueError(f"{path}: semantic_xyz_path must be a string")
    for index, item in enumerate(classifications):
        if not isinstance(item, dict):
            raise ValueError(f"{path}: classifications[{index}] must be an object")
        label = item.get("label")
        color = item.get("palette_color_rgb")
        if not isinstance(label, str) or not label:
            raise ValueError(f"{path}: classifications[{index}].label must be a non-empty string")
        if label in RETIRED_ACTIVE_SEGMENT_LABELS:
            raise ValueError(f"{path}: classifications[{index}] emits retired active label '{label}'")
        if label not in palette:
            raise ValueError(f"{path}: classifications[{index}] label '{label}' missing from palette")
        if not isinstance(color, list) or len(color) != 3 or not all(isinstance(v, int) for v in color):
            raise ValueError(f"{path}: classifications[{index}].palette_color_rgb must be three integers")
        if color != palette[label]:
            raise ValueError(f"{path}: classifications[{index}].palette_color_rgb must match palette[{label!r}]")
        evidence = item.get("context_evidence")
        if evidence is not None:
            validate_context_evidence(path, index, label, evidence)


def validate_context_evidence(path: Path, index: int, label: str, evidence: Any) -> None:
    if not isinstance(evidence, dict):
        raise ValueError(f"{path}: classifications[{index}].context_evidence must be an object")

    for key in (
        "structural_context_stage",
        "z_band_relation",
        "rule_outcome",
        "beam_span_mode",
        "opening_orientation",
        "wall_plane_association",
        "room_boundary_support",
        "wall_line_support",
        "orientation",
        "coplanar_assembly_id",
        "mixed_orientation_reason",
        "column_support_mode",
        "review_subtype",
    ):
        value = evidence.get(key)
        if value is not None and not isinstance(value, str):
            raise ValueError(f"{path}: classifications[{index}].context_evidence.{key} must be a string")

    for key in ("nearest_wall_candidate_ids", "span_wall_candidate_ids", "post_beam_wall_source_ids"):
        value = evidence.get(key)
        if value is not None and (
            not isinstance(value, list) or not all(isinstance(item, str) for item in value)
        ):
            raise ValueError(f"{path}: classifications[{index}].context_evidence.{key} must be a list of strings")

    value = evidence.get("coplanar_neighbor_ids")
    if value is not None and (
        not isinstance(value, list) or not all(isinstance(item, str) for item in value)
    ):
        raise ValueError(f"{path}: classifications[{index}].context_evidence.coplanar_neighbor_ids must be a list of strings")

    for key in (
        "wall_clearance_m",
        "ceiling_distance_m",
        "beam_depth_z_m",
        "beam_bottom_height_m",
        "color_contrast",
        "rgb_std_dev",
        "rgb_range",
        "plane_offset_m",
        "footprint_coverage_ratio",
        "assembly_area_m2",
        "ceiling_vertical_depth_ratio",
        "ceiling_point_purity",
        "column_span_ratio",
    ):
        value = evidence.get(key)
        if value is not None and not isinstance(value, (int, float)):
            raise ValueError(f"{path}: classifications[{index}].context_evidence.{key} must be numeric")

    value = evidence.get("assembly_support_count")
    if value is not None and not isinstance(value, int):
        raise ValueError(f"{path}: classifications[{index}].context_evidence.assembly_support_count must be an integer")

    outcome = evidence.get("rule_outcome")
    subtype = evidence.get("review_subtype")
    if outcome in {"beam_like_review", "beam_review_missing_wall_span"} or subtype == "beam_like_review":
        raise ValueError(f"{path}: classifications[{index}] uses retired beam_like_review active routing")

    if outcome == "beam_like_visible_finish_surface_candidate":
        for key in ("ceiling_distance_m", "beam_depth_z_m", "beam_bottom_height_m", "beam_span_mode"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for beam-like finish evidence")
        if label != "FinishSurfaceCandidate":
            raise ValueError(f"{path}: classifications[{index}] beam-like visible finish evidence must emit FinishSurfaceCandidate")

    if outcome == "beam_like_candidate_missing_finish_span_context" and label != "Clutter":
        raise ValueError(f"{path}: classifications[{index}] unsupported beam-like candidate must emit Clutter")

    window_outcomes = {
        "window_color_plane_candidate",
        "window_color_vertical_surface_candidate",
        "window_neighbor_candidate_promoted",
        "window_instance_primary",
        "window_instance_promoted_primary",
        "window_instance_secondary_fragment",
    }
    door_outcomes = {
        "door_candidate",
        "door_panel_candidate",
        "door_panel_boundary_color_review",
    }
    if outcome in {*door_outcomes, "window_opening_review", *window_outcomes} or subtype == "opening_review":
        for key in ("opening_orientation", "wall_plane_association", "color_contrast"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for opening review")
        if evidence.get("opening_orientation") == "horizontal":
            raise ValueError(f"{path}: classifications[{index}] horizontal surface cannot be an opening review")
        if label == "Door" and outcome not in door_outcomes:
            raise ValueError(f"{path}: classifications[{index}] Door requires door candidate evidence")
        if outcome in door_outcomes and label != "Door":
            raise ValueError(f"{path}: classifications[{index}] door candidate evidence must emit Door")
        if outcome in {"door_panel_candidate", "door_panel_boundary_color_review"} and "z_band_relation" not in evidence:
            raise ValueError(f"{path}: classifications[{index}].context_evidence missing z_band_relation for door floor-contact evidence")
        if label == "Window" and outcome not in window_outcomes:
            raise ValueError(f"{path}: classifications[{index}] Window requires window candidate evidence")
        if outcome in window_outcomes:
            for key in ("rgb_std_dev", "rgb_range", "plane_offset_m"):
                if key not in evidence:
                    raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for Window evidence")
            if label != "Window":
                raise ValueError(f"{path}: classifications[{index}] window candidate evidence must emit Window")

    if outcome == "ceiling_recovered_by_boundary_support":
        for key in ("footprint_coverage_ratio", "room_boundary_support"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for boundary-supported ceiling")
        if label not in {"Ceiling", "CeilingCandidate"}:
            raise ValueError(f"{path}: classifications[{index}] boundary-supported ceiling must emit Ceiling/CeilingCandidate")

    if outcome == "wall_fragment_recovered_by_wall_line_support":
        for key in ("room_boundary_support", "wall_line_support"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for wall-line recovery")
        if label not in {"FinishSurface", "FinishSurfaceCandidate"}:
            raise ValueError(f"{path}: classifications[{index}] wall-line recovery must emit FinishSurface/FinishSurfaceCandidate")

    if outcome == "low_horizontal_furniture_like_rejected_from_hvac" and label != "Clutter":
        raise ValueError(f"{path}: classifications[{index}] low-horizontal furniture-like rejection must emit Clutter")

    if outcome == "flat_horizontal_surface_rejected_from_hvac" and label != "Clutter":
        raise ValueError(f"{path}: classifications[{index}] flat-horizontal non-HVAC rejection must emit Clutter")

    if outcome == "hvac_candidate_rejected_below_ceiling_service_band":
        if label != "Clutter":
            raise ValueError(f"{path}: classifications[{index}] below-ceiling HVAC rejection must emit Clutter")
        if "ceiling_distance_m" not in evidence:
            raise ValueError(f"{path}: classifications[{index}].context_evidence missing ceiling_distance_m for HVAC ceiling-band rejection")

    if outcome in {
        "review_required_suppressed_below_scene_mid_height",
        "review_required_suppressed_above_ceiling_band",
    } and label != "Clutter":
        raise ValueError(f"{path}: classifications[{index}] review suppression outcome must emit Clutter")

    if label == "CeilingCandidate" and evidence.get("orientation") == "vertical":
        raise ValueError(f"{path}: classifications[{index}] vertical segment cannot emit CeilingCandidate")

    ceiling_vertical_depth_ratio = evidence.get("ceiling_vertical_depth_ratio")
    if label == "CeilingCandidate" and (ceiling_vertical_depth_ratio or 0) >= 0.45:
        raise ValueError(f"{path}: classifications[{index}] full-depth mixed segment cannot emit CeilingCandidate")

    if outcome == "mixed_orientation_ceiling_blocked":
        for key in ("mixed_orientation_reason", "ceiling_vertical_depth_ratio", "ceiling_point_purity"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for mixed-orientation block")
        if label == "CeilingCandidate":
            raise ValueError(f"{path}: classifications[{index}] mixed-orientation block must not emit CeilingCandidate")

    if outcome in {
        "wall_validated_by_coplanar_assembly",
        "wall_fragment_supported_by_coplanar_assembly",
        "wall_recovered_by_coplanar_assembly",
        "finish_surface_fragment_supported_by_coplanar_assembly",
        "finish_surface_recovered_by_coplanar_assembly",
        "isolated_wall_fragment_rejected_by_assembly_support",
    }:
        for key in ("coplanar_assembly_id", "assembly_area_m2", "assembly_support_count"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for assembly evidence")

    if outcome == "column_candidate_by_vertical_span_and_wall_support":
        for key in ("column_span_ratio", "column_support_mode", "nearest_wall_candidate_ids"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for column evidence")
        if label not in {"FinishSurfaceCandidate", "ReviewRequired"}:
            raise ValueError(f"{path}: classifications[{index}] column context must emit FinishSurfaceCandidate or ReviewRequired")
        if evidence.get("column_span_ratio", 0) >= 0.82 and evidence.get("nearest_wall_candidate_ids"):
            if label != "FinishSurfaceCandidate":
                raise ValueError(f"{path}: classifications[{index}] supported full-height column context must emit FinishSurfaceCandidate")

    if outcome == "post_beam_wall_fragment_recovered":
        if "post_beam_wall_source_ids" not in evidence:
            raise ValueError(f"{path}: classifications[{index}].context_evidence missing post_beam_wall_source_ids for post-beam wall recovery")
        if label not in {"FinishSurface", "FinishSurfaceCandidate"}:
            raise ValueError(f"{path}: classifications[{index}] post-beam wall recovery must emit FinishSurface/FinishSurfaceCandidate")

    if outcome == "horizontal_finish_surface_above_opening_recovered":
        for key in ("nearest_wall_candidate_ids", "ceiling_distance_m", "orientation", "assembly_area_m2"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for horizontal finish recovery")
        if label not in {"FinishSurface", "FinishSurfaceCandidate"}:
            raise ValueError(f"{path}: classifications[{index}] horizontal finish recovery must emit FinishSurface/FinishSurfaceCandidate")

    if outcome in {"connected_horizontal_finish_surface_recovered", "connected_thin_finish_surface_strip_recovered"}:
        for key in ("nearest_wall_candidate_ids", "orientation", "assembly_area_m2", "assembly_support_count"):
            if key not in evidence:
                raise ValueError(f"{path}: classifications[{index}].context_evidence missing {key} for connected finish recovery")
        if label not in {"FinishSurface", "FinishSurfaceCandidate"}:
            raise ValueError(f"{path}: classifications[{index}] connected finish recovery must emit FinishSurface/FinishSurfaceCandidate")

    if label == "CableTray":
        raise ValueError(f"{path}: classifications[{index}] CableTray is not emitted by this feature")


def validate_bim_handoff(path: Path, data: dict[str, Any]) -> None:
    objects = data.get("objects", [])
    if not isinstance(objects, list):
        raise ValueError(f"{path}: objects must be a list")
    for index, item in enumerate(objects):
        if not isinstance(item, dict):
            raise ValueError(f"{path}: objects[{index}] must be an object")
        promotion = item.get("promotion_status")
        status = item.get("status")
        if promotion == "final_export" and status != "final":
            raise ValueError(f"{path}: final_export object {index} must have status=final")
        if promotion == "final_export" and item.get("confidence", 0) < 0.85:
            raise ValueError(f"{path}: final_export object {index} confidence below 0.85")
        if not item.get("project_local_transform_id"):
            raise ValueError(f"{path}: object {index} missing project_local_transform_id")


def validate_qa(path: Path, data: dict[str, Any]) -> None:
    if "export_gate_config" in data and not isinstance(data["export_gate_config"], dict):
        raise ValueError(f"{path}: export_gate_config must be an object")
    for count_key in ("final_object_count", "review_only_count", "blocked_count"):
        if count_key in data and not isinstance(data[count_key], int):
            raise ValueError(f"{path}: {count_key} must be an integer")


def iter_candidate_json(input_dir: Path) -> list[Path]:
    files: set[Path] = set()
    for pattern in REQUIRED_SCHEMA_FILES:
        files.update(input_dir.glob(pattern))
    return sorted(files)


def validate_input_dir(input_dir: Path) -> list[str]:
    errors: list[str] = []
    for path in iter_candidate_json(input_dir):
        try:
            data = load_json(path)
            validate_schema_version(path, data)
            validate_method_ids(path, data)
            if path.name.endswith("_segment_classifications.json"):
                validate_segment_classifications(path, data)
            if path.name.endswith("_bim_handoff.json"):
                validate_bim_handoff(path, data)
            if path.name.endswith("_revit_bim_qa.json"):
                validate_qa(path, data)
        except ValueError as exc:
            errors.append(str(exc))
    return errors


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--input-dir", required=True, type=Path)
    parser.add_argument("--contracts", type=Path)
    args = parser.parse_args(argv)

    if not args.input_dir.exists():
        print(f"artifact validation failed: input directory does not exist: {args.input_dir}", file=sys.stderr)
        return 1

    errors = validate_input_dir(args.input_dir)
    if errors:
        print("artifact validation failed:", file=sys.stderr)
        for error in errors:
            print(f"- {error}", file=sys.stderr)
        return 1

    print(f"artifact validation passed: {args.input_dir}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
