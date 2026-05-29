import ast
import py_compile
from pathlib import Path


SCRIPT = Path("ml/randla_official_s3dis_observe.py")


def _source_tree():
    return ast.parse(SCRIPT.read_text(encoding="utf-8"))


def test_randla_official_observe_compiles():
    py_compile.compile(str(SCRIPT), doraise=True)


def test_observation_parser_requires_explicit_identity_fields():
    tree = _source_tree()
    required_flags = set()

    for node in ast.walk(tree):
        if not isinstance(node, ast.Call):
            continue
        if not isinstance(node.func, ast.Attribute) or node.func.attr != "add_argument":
            continue
        if not node.args or not isinstance(node.args[0], ast.Constant):
            continue
        flag = node.args[0].value
        required = any(
            keyword.arg == "required"
            and isinstance(keyword.value, ast.Constant)
            and keyword.value.value is True
            for keyword in node.keywords
        )
        if required:
            required_flags.add(flag)

    assert "--room-id" in required_flags
    assert "--observation-role" in required_flags


def test_observation_summary_contract_fields_are_emitted():
    source = SCRIPT.read_text(encoding="utf-8")

    for field in [
        "schema_version",
        "room_id",
        "observation_role",
        "raw_category_histogram",
        "mapped_label_histogram",
        "confidence_stats",
        "checkpoint_area",
        "checkpoint_snapshot",
        "annotations_used_for_model_input",
    ]:
        assert field in source


def test_annotation_accuracy_is_optional_and_not_model_input():
    source = SCRIPT.read_text(encoding="utf-8")

    assert 'summary["accuracy_against_annotations"]' in source
    assert "prepared.annotation_labels is not None" in source
    assert "annotations_used_for_model_input" in source
    assert "False" in source
