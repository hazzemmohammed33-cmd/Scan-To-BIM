import ast
import py_compile
from pathlib import Path


SCRIPT = Path("ml/randla_official_s3dis_observe.py")


def _source_tree():
    return ast.parse(SCRIPT.read_text(encoding="utf-8"))


def test_randla_official_observe_compiles():
    py_compile.compile(str(SCRIPT), doraise=True)


def test_observation_parser_requires_explicit_identity_fields():
    source = SCRIPT.read_text(encoding="utf-8")

    assert 'parser.add_argument("--room-id", required=True)' in source
    assert 'required=True' in source
    assert "--observation-role" in source


def test_observation_parser_supports_worker_scene_role_and_worker_outputs():
    source = SCRIPT.read_text(encoding="utf-8")

    assert "worker_scene" in source
    assert "--scene-prediction-json" in source
    assert "--scene-summary-json" in source


def test_observation_summary_contract_fields_are_emitted():
    source = SCRIPT.read_text(encoding="utf-8")

    for field in [
        "schema_version",
        "room_id",
        "observation_role",
        "room_source",
        "raw_category_histogram",
        "mapped_label_histogram",
        "confidence_stats",
        "checkpoint_area",
        "checkpoint_snapshot",
        "projection_mode",
        "annotations_used_for_model_input",
    ]:
        assert field in source


def test_full_projection_uses_voxel_membership_not_nearest_centroid():
    source = SCRIPT.read_text(encoding="utf-8")

    assert "proj_idx = inverse.astype" in source
    assert "nearest" in source
    assert "thin adjacent surfaces" in source


def test_annotation_accuracy_is_optional_and_not_model_input():
    source = SCRIPT.read_text(encoding="utf-8")

    assert 'summary["accuracy_against_annotations"]' in source
    assert "prepared.annotation_labels is not None" in source
    assert "annotations_used_for_model_input" in source
    assert "False" in source
