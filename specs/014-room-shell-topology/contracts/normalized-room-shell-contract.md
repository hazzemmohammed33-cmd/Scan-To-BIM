# Contract: Normalized Room Shell Plan

## Artifact

`*_normalized_room_shell_plan.json`, produced by:

```text
python execution/room_shell_topology.py
  --action-plan <*_ai_revit_action_plan.json>
  --review-handoff <*_ai_revit_review.json>
```

Producers write schema `1.1`. Consumers may read `1.0` using legacy defaults,
but `create_column`, `create_beam`, canonical transforms, generated type
realization, and consolidation require `1.1`.

## Envelope

```json
{
  "schema_version": "1.1",
  "artifact_type": "normalized_room_shell_plan",
  "source_action_plan": "office_1_ai_revit_action_plan.json",
  "source_action_plan_identity": "sha256",
  "source_review_handoff": "office_1_ai_revit_review.json",
  "source_review_handoff_identity": "sha256",
  "room_id": "office_1",
  "message_to_user": "Closed host-ready room proposal requires review.",
  "needs_user_confirmation": true,
  "coordinate_status": {},
  "effective_tolerances": {},
  "dominant_surfaces": {},
  "footprint": {},
  "actions": [],
  "review_items": [],
  "diagnostics": [],
  "consolidations": [],
  "warnings": []
}
```

## Coordinate Status

```json
{
  "status": "configured",
  "source_kind": "origin_orientation_scale",
  "source_metadata": "room.scan.metadata.json",
  "local_to_project": [
    1, 0, 0, 12.4,
    0, 1, 0, -3.2,
    0, 0, 1, 0,
    0, 0, 0, 1
  ],
  "matrix_identity": "sha256",
  "allow_local_placement_for_demo": false
}
```

The matrix is row-major, affine, finite, non-zero-scale, and invertible. All
geometry is transformed before Revit unit conversion. `missing` blocks
non-demo execution; a configured identity matrix reports `identity`.

## Effective Defaults

Precedence is `CLI > project context > built-in`; effective values are always
written to the artifact.

| Field | Default |
|---|---:|
| `closure_m` | 0.05 |
| `vertical_bound_m` | 0.02 |
| `orthogonality_deg` | 5.0 |
| `side_assignment_m` | 0.25 |
| `minimum_wall_span_m` | 0.80 |
| `opening_host_m` | 0.35 |
| `opening_corner_clearance_m` | 0.15 |
| `opening_overlap_m` | 0.05 |
| `column_grouping_distance_m` | 0.10 |
| `column_vertical_overlap_ratio` | 0.60 |
| `window_rounding_m` | 0.05 |
| `door_rounding_m` | 0.10 |
| `door_frame_width_allowance_m` | 0.075 |
| `structural_section_rounding_m` | 0.05 |
| `beam_unobserved_depth_m` | 0.30 |
| `type_dimension_verify_m` | 0.005 |
| `element_consolidation_overlap_m` | 0.02 |
| `relationship_face_snap_m` | 0.75 |
| `relationship_min_overlap_m` | 0.05 |

A structural candidate whose observed width rounds to a non-positive value MUST
remain review-only. When a beam is represented by a thin horizontal soffit
surface, normalization MAY propose `beam_unobserved_depth_m`, MUST mark the
depth as inferred, MUST require explicit approval, and MUST place the proposed
location line half the inferred depth above the observed soffit.

## Opening And Hosted Family Actions

```json
{
  "action_id": "opening_window_01",
  "action": "create_wall_opening",
  "source_ids": ["segment_35", "segment_13", "segment_103"],
  "parameters": {
    "host_key": "wall:west",
    "approval": {"required": true, "state": "pending"},
    "opening": {
      "kind": "window",
      "estimated_width_m": 2.033,
      "estimated_height_m": 1.699,
      "estimated_sill_m": 0.751,
      "rounded_width_m": 2.05,
      "rounded_height_m": 1.70,
      "corner_points": []
    },
    "fallback": {
      "allow_raw_opening": true,
      "authorized_by_candidate_approval": true
    }
  }
}
```

```json
{
  "action_id": "family_window_01",
  "action": "place_hosted_family",
  "source_ids": ["segment_35", "segment_13", "segment_103"],
  "parameters": {
    "opening_action_id": "opening_window_01",
    "host_key": "wall:west",
    "family_category": "Windows",
    "family_match": {
      "mode": "reuse_match_or_duplicate",
      "estimated_dimensions_m": [2.033, 1.699],
      "rounded_target_dimensions_m": [2.05, 1.70],
      "selected_family": null,
      "selected_type": null,
      "actual_dimensions_m": null,
      "match_score": null,
      "realization": "pending_revit_catalog",
      "generated_type_name": "ScanToBIM_Window_2050x1700mm"
    }
  }
}
```

Fragments are evidence only. The final hosted size comes from a verified Revit
type. Approval authorizes family attempts and one grouped-evidence raw fallback;
the candidate may never produce both.

## Structural Actions

```json
{
  "action_id": "column_01",
  "action": "create_column",
  "source_ids": ["segment_21", "segment_22", "segment_24"],
  "parameters": {
    "category": "StructuralColumn",
    "revit": {"level": "Level 1"},
    "geometry_for_revit": {
      "kind": "column",
      "center": [4.2, 1.7, 0.0],
      "base_elevation_m": 0.0,
      "top_elevation_m": 3.15,
      "estimated_section_m": [0.273, 0.286],
      "rounded_section_m": [0.25, 0.30]
    },
    "family_match": {
      "mode": "reuse_match_or_duplicate",
      "preferred_family_name_contains": "M_Rectangular Column",
      "generated_type_name": "ScanToBIM_Column_250x300mm"
    }
  }
}
```

```json
{
  "action_id": "beam_01",
  "action": "create_beam",
  "source_ids": ["segment_77", "segment_79"],
  "parameters": {
    "category": "StructuralFraming",
    "revit": {"level": "Level 1"},
    "geometry_for_revit": {
      "kind": "beam",
      "centerline": [[0.5, 2.0, 2.8], [4.8, 2.0, 2.8]],
      "estimated_section_m": [0.196, 0.347],
      "rounded_section_m": [0.20, 0.35]
    },
    "family_match": {
      "mode": "reuse_match_or_duplicate",
      "generated_type_name": "ScanToBIM_Beam_200x350mm"
    }
  }
}
```

Columns group only with horizontal proximity and at least 60% vertical overlap.
Beams group only with compatible direction, elevation, collinearity, proximity,
and interval continuity.

After shell and structural actions are built, relationship cleanup uses only the
four normalized shell walls as face targets. Shell wall endpoints MAY extend to
adjacent wall outer faces in execution geometry after the closed shell has
already passed validation. A column MAY extend its footprint to exactly two
perpendicular wall outer faces. A beam MAY extend its centerline endpoints to
the outer faces of exactly two perpendicular shell walls. Missing or
ambiguous targets MUST leave the action geometry unchanged and emit a
review-only diagnostic instead of selecting a best-effort face.

Relationship-adjusted actions MAY include provenance under
`parameters.relationship_adjustment`:

```json
{
  "rule": "beam_centerline_to_two_outer_faces",
  "target_faces": ["wall:west:outer_face", "wall:east:outer_face"],
  "original_geometry": {}
}
```

## Consolidation Record

```json
{
  "canonical_action_id": "column_01",
  "source_action_ids": ["column_01a", "column_01b"],
  "superseded_action_ids": ["column_01a", "column_01b"],
  "merged_source_ids": ["segment_21", "segment_22", "segment_24"],
  "rule": "column_footprint_and_vertical_overlap",
  "overlap_metric": 0.82,
  "effective_overlap_tolerance_m": 0.02
}
```

Consolidation requires compatible category, type, level, host, room, and role
plus category-specific overlap. Mere boundary contact never consolidates.

## Validation And Ordering

- Source identities match exact source bytes.
- One valid dominant floor/ceiling pair and closed four-side shell are required.
- Every inferred wall/opening has explicit approval.
- Original estimates and rounded targets are both retained.
- Unknown actions, non-finite geometry, malformed matrices, duplicate canonical
  action IDs, or invalid consolidation provenance reject the artifact.
- Dependency order is floor, shell walls, approved hosted openings, columns,
  beams, approved raw fallbacks, ceiling, metadata, ledger.
- Consolidation runs before preview and native creation.

## Failure Behavior

Artifact/schema/identity/coordinate/required-shell failures exit non-zero and
write no trusted artifact. Structurally valid ambiguity writes review items.
Optional family realization is resolved by Revit and may become an explicit
item-scoped deferral.
