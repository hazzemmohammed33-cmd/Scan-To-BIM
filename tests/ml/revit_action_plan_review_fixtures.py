from __future__ import annotations

import copy


def normalized_plan_fixture() -> dict:
    return {
        "schema_version": "1.1",
        "artifact_type": "normalized_room_shell_plan",
        "room_id": "review-fixture",
        "needs_user_confirmation": True,
        "coordinate_status": {
            "source": "identity",
            "allow_local_placement_for_demo": True,
            "local_to_project": [
                1, 0, 0, 0,
                0, 1, 0, 0,
                0, 0, 1, 0,
                0, 0, 0, 1,
            ],
        },
        "diagnostics": [
            {"code": "developer_note", "message": "Kept out of review rows."}
        ],
        "actions": [
            {
                "action_id": "wall_required_001",
                "action": "create_wall",
                "source_ids": ["wall_source_001"],
                "confidence": 0.94,
                "parameters": {
                    "category": "Wall",
                    "approval": {"required": True, "state": "pending"},
                    "geometry_for_revit": {
                        "kind": "wall_centerline",
                        "centerline": [[0, 0, 0], [4, 0, 0]],
                        "height_m": 3.0,
                        "thickness_m": 0.2,
                    },
                    "coordinate_status": {
                        "source": "identity",
                        "allow_local_placement_for_demo": True,
                    },
                },
            },
            {
                "action_id": "opening_review_001",
                "action": "create_window",
                "source_ids": ["window_source_001"],
                "confidence": 0.81,
                "parameters": {
                    "category": "Window",
                    "approval": {"required": True, "state": "pending"},
                    "fallback_opening": {"enabled": False},
                    "family_match_mode": "nearest_compatible",
                    "geometry_for_revit": {
                        "kind": "hosted_opening",
                        "center": [2.0, 0.0, 1.1],
                        "width_m": 1.2,
                        "height_m": 1.0,
                    },
                },
            },
            {
                "action_id": "review_only_001",
                "action": "review",
                "source_ids": ["ambiguous_source_001"],
                "confidence": 0.55,
                "parameters": {
                    "category": "Door",
                    "approval": {"required": False, "state": "pending"},
                },
            },
        ],
    }


def cloned_normalized_plan_fixture() -> dict:
    return copy.deepcopy(normalized_plan_fixture())
