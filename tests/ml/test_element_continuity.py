import json

import pytest

from execution import element_continuity as continuity
from tests.ml import element_continuity_fixtures as fixtures


def _plans(*actions_by_room):
    return [
        (
            None,
            fixtures.normalized_plan(f"room_{index}", list(actions)),
            f"identity_{index}",
        )
        for index, actions in enumerate(actions_by_room, start=1)
    ]


def test_continuity_resolved_plan_contains_contract_envelope():
    artifact = continuity.build_continuity_plan(_plans([]))

    assert artifact["schema_version"] == "1.0"
    assert artifact["artifact_type"] == "continuity_resolved_plan"
    assert artifact["needs_user_confirmation"] is True
    assert artifact["queue_manifest"] is None
    assert artifact["summary"]["queued_room_count"] == 0
    assert artifact["source_set"]["source_plans"][0]["identity"] == "identity_1"
    assert artifact["effective_continuity_tolerances"]["column_footprint_gap_m"] == 0.10
    assert artifact["summary"]["original_candidate_count"] == 0
    assert artifact["canonical_actions"] == []
    assert artifact["superseded_actions"] == []
    assert artifact["non_merge_reasons"] == []


def test_create_queue_manifest_records_reviewed_room_identity(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_a",
                [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
            )
        ),
        encoding="utf-8",
    )

    queue = continuity.create_queue_manifest([source])

    assert queue["artifact_type"] == "continuity_draw_queue"
    assert queue["status"] == "ready"
    assert queue["entries"][0]["room_id"] == "room_a"
    assert queue["entries"][0]["source_plan_path"] == str(source)
    assert queue["entries"][0]["source_plan_identity"]
    assert queue["entries"][0]["eligibility_status"] == "eligible"


def test_queue_source_identity_change_blocks_resolution(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    source.write_text(
        json.dumps(fixtures.normalized_plan("room_a", [])),
        encoding="utf-8",
    )
    queue_path = tmp_path / "queue.json"
    continuity.write_queue_manifest([source], output_path=queue_path)
    source.write_text(
        json.dumps(fixtures.normalized_plan("room_a", [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))])),
        encoding="utf-8",
    )

    with pytest.raises(continuity.ContinuityError, match="stale_source"):
        continuity.write_continuity_plan(queue_path=queue_path, output_path=tmp_path / "resolved.json")


def test_queue_with_unsafe_coordinates_is_blocked(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    unsafe = fixtures.coordinate_status()
    unsafe["status"] = "missing"
    source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_a",
                [],
                coordinate_override=unsafe,
            )
        ),
        encoding="utf-8",
    )

    queue = continuity.create_queue_manifest([source])

    assert queue["status"] == "blocked"
    assert queue["entries"][0]["eligibility_status"] == "unsafe_coordinates"


def test_queue_with_demo_local_valid_matrix_can_resolve(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    demo_local = fixtures.coordinate_status()
    demo_local["status"] = "demo-local-placement"
    demo_local["allow_local_placement_for_demo"] = True
    source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_a",
                [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
                coordinate_override=demo_local,
            )
        ),
        encoding="utf-8",
    )
    queue_path = tmp_path / "queue.json"
    output_path = tmp_path / "resolved.json"

    continuity.write_queue_manifest([source], output_path=queue_path)
    resolved_path = continuity.write_continuity_plan(queue_path=queue_path, output_path=output_path)
    queue = json.loads(queue_path.read_text(encoding="utf-8"))
    artifact = json.loads(resolved_path.read_text(encoding="utf-8"))

    assert queue["status"] == "ready"
    assert queue["entries"][0]["eligibility_status"] == "eligible"
    assert artifact["coordinate_status"]["status"] == "demo-local-placement"


def test_all_missing_queue_sources_block_resolution(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    queue_path = tmp_path / "queue.json"
    source.write_text(
        json.dumps(fixtures.normalized_plan("room_a", [])),
        encoding="utf-8",
    )
    continuity.write_queue_manifest([source], output_path=queue_path)
    source.unlink()

    with pytest.raises(continuity.ContinuityError, match="missing_source"):
        continuity.write_continuity_plan(queue_path=queue_path, output_path=tmp_path / "resolved.json")


def test_partial_missing_queue_sources_are_skipped(tmp_path):
    missing_source = tmp_path / "room_missing_normalized_room_shell_plan_reviewed.json"
    valid_source = tmp_path / "room_valid_normalized_room_shell_plan_reviewed.json"
    queue_path = tmp_path / "queue.json"
    output_path = tmp_path / "resolved.json"
    missing_source.write_text(
        json.dumps(fixtures.normalized_plan("room_missing", [])),
        encoding="utf-8",
    )
    valid_source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_valid",
                [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
            )
        ),
        encoding="utf-8",
    )
    continuity.write_queue_manifest([missing_source, valid_source], output_path=queue_path)
    missing_source.unlink()

    continuity.write_continuity_plan(queue_path=queue_path, output_path=output_path)

    artifact = json.loads(output_path.read_text(encoding="utf-8"))
    assert artifact["summary"]["queued_room_count"] == 1
    assert artifact["summary"]["blocked_queue_entry_count"] == 1
    assert artifact["diagnostics"][0]["code"] == "missing_source"
    assert artifact["source_set"]["source_plans"][0]["room_id"] == "room_valid"


def test_incomplete_required_review_blocks_queue_entry(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan_reviewed.json"
    action = fixtures.column_action(
        "column",
        "segment",
        min_xy=(1.0, 1.0),
        max_xy=(1.3, 1.3),
    )
    action["parameters"]["approval"] = {"required": True, "state": "pending"}
    source.write_text(
        json.dumps(fixtures.normalized_plan("room_a", [action])),
        encoding="utf-8",
    )

    queue = continuity.create_queue_manifest([source])

    assert queue["status"] == "blocked"
    assert queue["entries"][0]["eligibility_status"] == "incomplete_review"


def test_queue_resolution_adds_queue_metadata_to_artifact(tmp_path):
    left_path = tmp_path / "room_left_normalized_room_shell_plan_reviewed.json"
    right_path = tmp_path / "room_right_normalized_room_shell_plan_reviewed.json"
    queue_path = tmp_path / "queue.json"
    output_path = tmp_path / "resolved.json"
    left_path.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_left",
                [fixtures.column_action("column_left", "segment_left", min_xy=(1.0, 1.0), max_xy=(1.28, 1.30))],
            )
        ),
        encoding="utf-8",
    )
    right_path.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_right",
                [fixtures.column_action("column_right", "segment_right", min_xy=(1.24, 1.02), max_xy=(1.52, 1.31))],
            )
        ),
        encoding="utf-8",
    )
    continuity.write_queue_manifest([left_path, right_path], output_path=queue_path)

    continuity.write_continuity_plan(queue_path=queue_path, output_path=output_path)

    artifact = json.loads(output_path.read_text(encoding="utf-8"))
    assert artifact["queue_manifest"]["entry_count"] == 2
    assert artifact["summary"]["queued_room_count"] == 2
    assert artifact["summary"]["canonical_action_count"] == 1
    assert artifact["canonical_actions"][0]["continuity"]["queue_entry_ids"]
    assert artifact["superseded_actions"][0]["queue_entry_id"]


def test_adjacent_column_fragments_merge_into_one_canonical_action():
    left = fixtures.column_action(
        "column_left",
        "segment_left",
        min_xy=(1.0, 1.0),
        max_xy=(1.28, 1.30),
    )
    right = fixtures.column_action(
        "column_right",
        "segment_right",
        min_xy=(1.24, 1.02),
        max_xy=(1.52, 1.31),
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["original_candidate_count"] == 2
    assert artifact["summary"]["canonical_action_count"] == 1
    assert artifact["summary"]["merged_group_count"] == 1
    assert artifact["summary"]["superseded_action_count"] == 2
    canonical = artifact["canonical_actions"][0]
    assert canonical["action"] == "create_column"
    assert canonical["source_ids"] == ["segment_left", "segment_right"]
    assert canonical["continuity"]["axis_selection"] == "union_profile"
    assert {
        item["superseded_action_id"]
        for item in artifact["superseded_actions"]
    } == {"room_1:column_left", "room_2:column_right"}


def test_three_column_fragments_merge_stably_regardless_of_order():
    actions = [
        fixtures.column_action("column_a", "segment_a", min_xy=(1.0, 1.0), max_xy=(1.25, 1.25)),
        fixtures.column_action("column_b", "segment_b", min_xy=(1.23, 1.0), max_xy=(1.48, 1.25)),
        fixtures.column_action("column_c", "segment_c", min_xy=(1.0, 1.23), max_xy=(1.25, 1.48)),
    ]

    first = continuity.build_continuity_plan(_plans([actions[0]], [actions[1], actions[2]]))
    second = continuity.build_continuity_plan(_plans([actions[2]], [actions[1], actions[0]]))

    assert first["canonical_actions"][0]["source_ids"] == ["segment_a", "segment_b", "segment_c"]
    assert second["canonical_actions"][0]["source_ids"] == ["segment_a", "segment_b", "segment_c"]


def test_column_vertical_overlap_below_threshold_does_not_merge():
    lower = fixtures.column_action(
        "column_lower",
        "segment_lower",
        min_xy=(1.0, 1.0),
        max_xy=(1.3, 1.3),
        base=0.0,
        top=1.0,
    )
    upper = fixtures.column_action(
        "column_upper",
        "segment_upper",
        min_xy=(1.05, 1.05),
        max_xy=(1.35, 1.35),
        base=2.0,
        top=3.0,
    )

    artifact = continuity.build_continuity_plan(_plans([lower], [upper]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert artifact["summary"]["merged_group_count"] == 0
    assert artifact["non_merge_reasons"][0]["reason_code"] == "insufficient_overlap"


def test_distinct_close_columns_record_non_merge_reason():
    left = fixtures.column_action(
        "column_left",
        "segment_left",
        min_xy=(1.0, 1.0),
        max_xy=(1.3, 1.3),
    )
    right = fixtures.column_action(
        "column_right",
        "segment_right",
        min_xy=(1.6, 1.0),
        max_xy=(1.9, 1.3),
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "gap_exceeds_tolerance"
        for reason in artifact["non_merge_reasons"]
    )


def test_column_section_mismatch_does_not_merge():
    left = fixtures.column_action(
        "column_left",
        "segment_left",
        min_xy=(1.0, 1.0),
        max_xy=(1.3, 1.3),
        section=(0.30, 0.30),
    )
    right = fixtures.column_action(
        "column_right",
        "segment_right",
        min_xy=(1.28, 1.0),
        max_xy=(1.58, 1.3),
        section=(0.45, 0.30),
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "section_mismatch"
        for reason in artifact["non_merge_reasons"]
    )


def test_column_level_mismatch_does_not_merge():
    left = fixtures.column_action(
        "column_left",
        "segment_left",
        min_xy=(1.0, 1.0),
        max_xy=(1.3, 1.3),
        level="Level 1",
    )
    right = fixtures.column_action(
        "column_right",
        "segment_right",
        min_xy=(1.28, 1.0),
        max_xy=(1.58, 1.3),
        level="Level 2",
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "level_mismatch"
        for reason in artifact["non_merge_reasons"]
    )


def test_mismatched_coordinate_frames_fail_fast():
    left = fixtures.normalized_plan(
        "room_left",
        [fixtures.column_action("column_left", "segment_left", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
        matrix_identity="left-frame",
    )
    right = fixtures.normalized_plan(
        "room_right",
        [fixtures.column_action("column_right", "segment_right", min_xy=(1.1, 1.0), max_xy=(1.4, 1.3))],
        matrix_identity="right-frame",
    )

    with pytest.raises(continuity.ContinuityError, match="coordinate frames differ"):
        continuity.build_continuity_plan([(None, left, "left"), (None, right, "right")])


def test_cli_writes_default_continuity_resolved_plan(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan.json"
    source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_a",
                [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
            )
        ),
        encoding="utf-8",
    )

    output = continuity.write_continuity_plan([source])

    assert output.name == "room_a_continuity_resolved_plan.json"
    saved = json.loads(output.read_text(encoding="utf-8"))
    assert saved["artifact_type"] == "continuity_resolved_plan"


def test_cli_tolerance_overrides_project_context(tmp_path):
    source = tmp_path / "room_a_normalized_room_shell_plan.json"
    context = tmp_path / "project_context.json"
    output = tmp_path / "continuity.json"
    source.write_text(
        json.dumps(
            fixtures.normalized_plan(
                "room_a",
                [fixtures.column_action("column", "segment", min_xy=(1.0, 1.0), max_xy=(1.3, 1.3))],
            )
        ),
        encoding="utf-8",
    )
    context.write_text(
        json.dumps({"continuity_tolerances": {"column_footprint_gap_m": 0.20}}),
        encoding="utf-8",
    )

    continuity.write_continuity_plan(
        [source],
        project_context_path=context,
        output_path=output,
        tolerance_overrides={"column_footprint_gap_m": 0.05},
    )

    saved = json.loads(output.read_text(encoding="utf-8"))
    assert saved["effective_continuity_tolerances"]["column_footprint_gap_m"] == 0.05


def test_shifted_beam_fragments_merge_with_centered_axis():
    left = fixtures.beam_action(
        "beam_left",
        "beam_segment_left",
        (0.0, 2.00),
        (2.0, 2.00),
        confidence=0.90,
    )
    right = fixtures.beam_action(
        "beam_right",
        "beam_segment_right",
        (2.05, 2.06),
        (4.0, 2.06),
        confidence=0.88,
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 1
    canonical = artifact["canonical_actions"][0]
    assert canonical["action"] == "create_beam"
    assert canonical["continuity"]["axis_selection"] == "centered"
    y_values = [
        point[1]
        for point in canonical["parameters"]["geometry_for_revit"]["centerline"]
    ]
    assert y_values == pytest.approx([2.03, 2.03])


def test_shifted_beam_fragments_use_strongest_axis_when_evidence_differs():
    strong = fixtures.beam_action(
        "beam_strong",
        "beam_segment_strong",
        (0.0, 2.00),
        (2.0, 2.00),
        confidence=0.95,
    )
    weak = fixtures.beam_action(
        "beam_weak",
        "beam_segment_weak",
        (2.05, 2.06),
        (4.0, 2.06),
        confidence=0.40,
    )

    artifact = continuity.build_continuity_plan(_plans([strong], [weak]))

    canonical = artifact["canonical_actions"][0]
    assert canonical["continuity"]["axis_selection"] == "strongest_evidence"
    y_values = [
        point[1]
        for point in canonical["parameters"]["geometry_for_revit"]["centerline"]
    ]
    assert y_values == pytest.approx([2.0, 2.0])


def test_beam_elevation_mismatch_does_not_merge():
    left = fixtures.beam_action("beam_low", "beam_low_segment", (0.0, 2.0), (2.0, 2.0), z=2.8)
    right = fixtures.beam_action("beam_high", "beam_high_segment", (2.02, 2.0), (4.0, 2.0), z=3.1)

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "elevation_mismatch"
        for reason in artifact["non_merge_reasons"]
    )


def test_adjacent_floor_and_ceiling_slabs_merge_into_continuous_profiles():
    floor_a = fixtures.slab_action(
        "floor_a",
        "floor_segment_a",
        action="create_floor",
        min_xy=(0.0, 0.0),
        max_xy=(2.0, 4.0),
        elevation=0.0,
    )
    floor_b = fixtures.slab_action(
        "floor_b",
        "floor_segment_b",
        action="create_floor",
        min_xy=(1.98, 0.0),
        max_xy=(4.0, 4.0),
        elevation=0.01,
    )
    ceiling_a = fixtures.slab_action(
        "ceiling_a",
        "ceiling_segment_a",
        action="create_ceiling",
        min_xy=(0.0, 0.0),
        max_xy=(2.0, 4.0),
        elevation=3.0,
    )
    ceiling_b = fixtures.slab_action(
        "ceiling_b",
        "ceiling_segment_b",
        action="create_ceiling",
        min_xy=(1.99, 0.0),
        max_xy=(4.0, 4.0),
        elevation=3.0,
    )

    artifact = continuity.build_continuity_plan(
        _plans([floor_a, ceiling_a], [floor_b, ceiling_b])
    )

    assert artifact["summary"]["canonical_action_count"] == 2
    actions = {item["action"]: item for item in artifact["canonical_actions"]}
    assert actions["create_floor"]["parameters"]["geometry_for_revit"]["profile_bounds"]["max"][0] == 4.0
    assert actions["create_ceiling"]["parameters"]["geometry_for_revit"]["profile_bounds"]["max"][0] == 4.0


def test_split_level_slab_does_not_merge():
    floor_a = fixtures.slab_action(
        "floor_a",
        "floor_segment_a",
        action="create_floor",
        min_xy=(0.0, 0.0),
        max_xy=(2.0, 4.0),
        elevation=0.0,
    )
    floor_b = fixtures.slab_action(
        "floor_b",
        "floor_segment_b",
        action="create_floor",
        min_xy=(1.98, 0.0),
        max_xy=(4.0, 4.0),
        elevation=0.20,
    )

    artifact = continuity.build_continuity_plan(_plans([floor_a], [floor_b]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "elevation_mismatch"
        for reason in artifact["non_merge_reasons"]
    )


def test_shifted_wall_continuations_merge_and_remap_hosted_dependencies():
    left = fixtures.wall_action(
        "wall_left",
        "wall_segment_left",
        (0.0, 0.00),
        (2.0, 0.00),
        confidence=0.9,
    )
    right = fixtures.wall_action(
        "wall_right",
        "wall_segment_right",
        (2.03, 0.04),
        (4.0, 0.04),
        confidence=0.88,
    )
    opening = fixtures.opening_action(
        "opening_on_right",
        "opening_segment",
        host_key="wall_right",
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right, opening]))

    assert artifact["summary"]["canonical_action_count"] == 2
    canonical = artifact["canonical_actions"][0]
    assert canonical["action"] == "create_wall"
    assert canonical["continuity"]["axis_selection"] == "centered"
    assert artifact["hosted_dependency_remaps"][0]["dependent_action_id"] == "opening_on_right"
    assert artifact["hosted_dependency_remaps"][0]["original_host_action_id"] == "room_2:wall_right"
    assert artifact["hosted_dependency_remaps"][0]["status"] == "remapped"


def test_opposite_room_faces_of_shared_wall_merge_into_one_canonical_wall():
    left = fixtures.wall_action(
        "wall_east_room_a",
        "wall_segment_room_a",
        (5.00, 0.0),
        (5.00, 4.0),
        thickness=0.20,
        location_line="finish_face_interior",
        interior_face_normal=(-1.0, 0.0, 0.0),
    )
    right = fixtures.wall_action(
        "wall_west_room_b",
        "wall_segment_room_b",
        (5.20, 0.0),
        (5.20, 4.0),
        thickness=0.20,
        location_line="finish_face_interior",
        interior_face_normal=(1.0, 0.0, 0.0),
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    walls = [item for item in artifact["canonical_actions"] if item["action"] == "create_wall"]
    assert len(walls) == 1
    assert artifact["summary"]["canonical_action_count"] == 1
    geometry = walls[0]["parameters"]["geometry_for_revit"]
    assert geometry["location_line"] == "centerline"
    assert geometry["centerline"] == [
        [5.10, 0.0, 0.0],
        [5.10, 4.0, 0.0],
    ]


def test_openings_are_carried_to_canonical_actions_with_remapped_hosts():
    wall = fixtures.wall_action(
        "wall_right",
        "wall_segment_right",
        (0.0, 0.0),
        (3.0, 0.0),
    )
    opening = fixtures.opening_action(
        "opening_on_right",
        "opening_segment",
        host_key="wall_right",
    )

    artifact = continuity.build_continuity_plan(_plans([wall, opening]))
    actions = artifact["canonical_actions"]
    canonical_wall = next(item for item in actions if item["action"] == "create_wall")
    canonical_opening = next(item for item in actions if item["action"] == "create_wall_opening")

    assert canonical_opening["action_id"].startswith("canonical_opening_room_1_opening_on_right")
    assert canonical_opening["parameters"]["host_key"] == canonical_wall["parameters"]["host_key"]


def test_hosted_families_reference_remapped_opening_actions():
    wall = fixtures.wall_action(
        "wall_right",
        "wall_segment_right",
        (0.0, 0.0),
        (3.0, 0.0),
    )
    opening = fixtures.opening_action(
        "opening_on_right",
        "opening_segment",
        host_key="wall_right",
    )
    family = {
        "action_id": "door_family",
        "action": "place_hosted_family",
        "source_ids": ["door_segment"],
        "parameters": {
            "host_key": "wall_right",
            "opening_action_id": "opening_on_right",
            "revit": {"level": "Level 1", "target_type": "Single Flush"},
            "family_match": {},
        },
    }

    artifact = continuity.build_continuity_plan(_plans([wall, opening, family]))
    actions = artifact["canonical_actions"]
    canonical_opening = next(item for item in actions if item["action"] == "create_wall_opening")
    canonical_family = next(item for item in actions if item["action"] == "place_hosted_family")

    assert canonical_family["parameters"]["opening_action_id"] == canonical_opening["action_id"]
    assert canonical_family["parameters"]["host_key"] == canonical_opening["parameters"]["host_key"]


def test_queue_windows_align_to_average_observed_sill():
    def window_pair(room_suffix: str, sill: float, head: float) -> list[dict[str, object]]:
        wall = fixtures.wall_action(
            f"wall_{room_suffix}",
            f"wall_segment_{room_suffix}",
            (0.0, 0.0),
            (3.0, 0.0),
        )
        opening = fixtures.opening_action(
            f"window_{room_suffix}",
            f"window_segment_{room_suffix}",
            host_key=f"wall_{room_suffix}",
        )
        opening["parameters"]["opening"] = {
            "kind": "window",
            "width_m": 1.2,
            "height_m": head - sill,
            "base_or_sill_m": sill,
            "estimated_sill_m": sill,
            "corner_points": [[1.0, 0.0, sill], [2.2, 0.0, head]],
        }
        family = {
            "action_id": f"window_family_{room_suffix}",
            "action": "place_hosted_family",
            "source_ids": [f"window_segment_{room_suffix}"],
            "parameters": {
                "category": "Window",
                "host_key": f"wall_{room_suffix}",
                "opening_action_id": f"window_{room_suffix}",
                "family_match": {
                    "rounded_target_dimensions_m": [1.2, head - sill],
                    "generated_type_name": "ScanToBIM_Window_1200x1200mm",
                },
            },
        }
        return [wall, opening, family]

    artifact = continuity.build_continuity_plan(
        _plans(
            window_pair("a", 1.45, 2.80),
            window_pair("b", 1.50, 2.90),
            window_pair("c", 1.55, 3.00),
        )
    )
    openings = [
        item
        for item in artifact["canonical_actions"]
        if item["action"] == "create_wall_opening"
        and item["parameters"]["opening"]["kind"] == "window"
    ]
    families = [
        item
        for item in artifact["canonical_actions"]
        if item["action"] == "place_hosted_family"
        and item["parameters"]["category"] == "Window"
    ]

    assert {item["parameters"]["opening"]["base_or_sill_m"] for item in openings} == {1.5}
    assert {
        item["parameters"]["opening"]["sill_alignment_status"] for item in openings
    } == {"queue_average_sill"}
    assert sorted(
        item["parameters"]["family_match"]["rounded_target_dimensions_m"][1]
        for item in families
    ) == pytest.approx([1.3, 1.4, 1.5])


def test_wall_thickness_mismatch_does_not_merge():
    left = fixtures.wall_action(
        "wall_left",
        "wall_segment_left",
        (0.0, 0.0),
        (2.0, 0.0),
        thickness=0.20,
    )
    right = fixtures.wall_action(
        "wall_right",
        "wall_segment_right",
        (2.03, 0.0),
        (4.0, 0.0),
        thickness=0.35,
    )

    artifact = continuity.build_continuity_plan(_plans([left], [right]))

    assert artifact["summary"]["canonical_action_count"] == 2
    assert any(
        reason["reason_code"] == "type_or_thickness_mismatch"
        for reason in artifact["non_merge_reasons"]
    )


def test_source_ids_are_deduplicated_per_continuity_candidate():
    wall = fixtures.wall_action(
        "wall_west",
        "segment_000001",
        (0.0, 0.0),
        (2.0, 0.0),
    )
    wall["source_ids"] = [
        "segment_000001",
        "segment_000008",
        "segment_000001",
        "segment_000008",
    ]

    artifact = continuity.build_continuity_plan(_plans([wall]))

    assert artifact["canonical_actions"][0]["source_ids"] == [
        "segment_000001",
        "segment_000008",
    ]


def test_repeated_room_local_wall_ids_are_namespaced_in_canonical_plan():
    walls_by_room = []
    for index, offset in enumerate((0.0, 10.0, 20.0), start=1):
        walls_by_room.append([
            fixtures.wall_action(
                "shell_wall_west",
                f"segment_room_{index}_west",
                (offset, 0.0),
                (offset, 3.0),
            ),
            fixtures.wall_action(
                "shell_wall_north",
                f"segment_room_{index}_north",
                (offset, 3.0),
                (offset + 3.0, 3.0),
            ),
        ])

    artifact = continuity.build_continuity_plan(_plans(*walls_by_room))
    action_ids = [action["action_id"] for action in artifact["canonical_actions"]]
    host_keys = [
        action["parameters"].get("host_key")
        for action in artifact["canonical_actions"]
        if action["action"] == "create_wall"
    ]

    assert len(action_ids) == len(set(action_ids))
    assert len(host_keys) == len(set(host_keys))
