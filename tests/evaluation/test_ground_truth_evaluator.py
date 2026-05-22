import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
FIXTURES = ROOT / "tests" / "evaluation" / "fixtures"
EVALUATOR = ROOT / "ml" / "evaluate_ground_truth.py"
LABEL_MAP = ROOT / "config" / "evaluation_label_map.yaml"


class GroundTruthEvaluatorTests(unittest.TestCase):
    def run_evaluator(self, *extra_args: str) -> tuple[subprocess.CompletedProcess, Path]:
        output_dir = Path(tempfile.mkdtemp(prefix="gt_eval_"))
        cmd = [
            sys.executable,
            str(EVALUATOR),
            "--ground-truth-labels",
            str(FIXTURES / "ground_truth" / "scene.labels.csv"),
            "--ground-truth-metadata",
            str(FIXTURES / "ground_truth" / "scene.metadata.json"),
            "--pipeline-segments",
            str(FIXTURES / "pipeline" / "segmented.xyz"),
            "--pipeline-classifications",
            str(FIXTURES / "pipeline" / "segment_classifications.json"),
            "--label-map",
            str(LABEL_MAP),
            "--output-dir",
            str(output_dir),
            *extra_args,
        ]
        return subprocess.run(cmd, text=True, capture_output=True), output_dir

    def test_per_segment_predicted_versus_actual_report(self):
        result, output_dir = self.run_evaluator("--strict")

        self.assertEqual(result.returncode, 0, result.stderr + result.stdout)
        report = json.loads((output_dir / "evaluation_report.json").read_text())
        comparisons = {row["segment_id"]: row for row in report["segment_comparisons"]}

        self.assertEqual(comparisons["segment_000000"]["pipeline_label"], "WallCandidate")
        self.assertEqual(comparisons["segment_000000"]["researcher_majority_label"], "wall")
        self.assertEqual(comparisons["segment_000000"]["status"], "match")
        self.assertEqual(comparisons["segment_000004"]["pipeline_label"], "CeilingCandidate")
        self.assertEqual(comparisons["segment_000004"]["researcher_majority_label"], "wall")
        self.assertEqual(comparisons["segment_000004"]["status"], "classification_mismatch")
        self.assertEqual(comparisons["segment_000005"]["pipeline_label"], "ReviewRequired")
        self.assertEqual(comparisons["segment_000005"]["researcher_majority_category"], "furniture")
        self.assertEqual(comparisons["segment_000005"]["status"], "acceptable_non_target")
        self.assertTrue((output_dir / "segment_comparisons.csv").exists())
        filtered_rows = (output_dir / "filtered_segment_comparisons.csv").read_text()
        self.assertIn("segment_000004", filtered_rows)
        self.assertNotIn("segment_000005", filtered_rows)
        self.assertIn("segment_000004", (output_dir / "summary.md").read_text())

    def test_filtered_comparison_category_option(self):
        result, output_dir = self.run_evaluator(
            "--strict",
            "--comparison-status-filter",
            "all",
            "--comparison-category-filter",
            "furniture",
        )

        self.assertEqual(result.returncode, 0, result.stderr + result.stdout)
        filtered_rows = (output_dir / "filtered_segment_comparisons.csv").read_text()
        self.assertIn("segment_000005", filtered_rows)
        self.assertNotIn("segment_000004", filtered_rows)

    def test_segmentation_split_merge_and_mixed_diagnostics(self):
        result, output_dir = self.run_evaluator("--strict")

        self.assertEqual(result.returncode, 0, result.stderr + result.stdout)
        report = json.loads((output_dir / "evaluation_report.json").read_text())
        diagnostic_types = {row["diagnostic_type"] for row in report["segmentation_diagnostics"]}

        self.assertIn("over_segmented", diagnostic_types)
        self.assertIn("mixed_label", diagnostic_types)
        self.assertIn("under_segmented", diagnostic_types)
        self.assertTrue((output_dir / "segmentation_diagnostics.csv").exists())

    def test_unmapped_label_fails_in_strict_mode(self):
        with tempfile.TemporaryDirectory(prefix="gt_unmapped_") as tmp:
            tmp_path = Path(tmp)
            labels_path = tmp_path / "scene.labels.csv"
            labels_path.write_text(
                "point_index,semantic_class,instance_id,source_file\n"
                "0,not_a_known_class,x,Annotations/x.txt\n",
                encoding="utf-8",
            )
            segmented_path = tmp_path / "segmented.xyz"
            segmented_path.write_text(
                "# X Y Z R G B\n0.0 0.0 0.0 1 2 3\n",
                encoding="utf-8",
            )
            classifications_path = tmp_path / "classifications.json"
            classifications_path.write_text(
                json.dumps(
                    {
                        "classifications": [
                            {
                                "segment_index": 0,
                                "segment_id": "segment_000000",
                                "label": "Wall",
                            }
                        ]
                    }
                ),
                encoding="utf-8",
            )
            output_dir = tmp_path / "out"
            cmd = [
                sys.executable,
                str(EVALUATOR),
                "--ground-truth-labels",
                str(labels_path),
                "--pipeline-segments",
                str(segmented_path),
                "--pipeline-classifications",
                str(classifications_path),
                "--label-map",
                str(LABEL_MAP),
                "--output-dir",
                str(output_dir),
                "--strict",
            ]
            result = subprocess.run(cmd, text=True, capture_output=True)

        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Unmapped researcher label", result.stderr + result.stdout)


if __name__ == "__main__":
    unittest.main()
