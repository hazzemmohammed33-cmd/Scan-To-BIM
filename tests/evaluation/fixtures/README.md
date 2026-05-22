# Ground-Truth Evaluator Fixtures

These tiny fixtures exercise the deterministic evaluator without requiring a full point-cloud run.

- `ground_truth/scene.labels.csv` is the researcher-side reference.
- `ground_truth/scene.metadata.json` provides scene metadata.
- `pipeline/segmented.xyz` mimics pipeline segment output where contiguous color blocks are segment indices.
- `pipeline/segment_classifications.json` is the authoritative pipeline label source.

The fixture intentionally includes a classification mismatch, an over-segmented wall instance, and a mixed-label segment.
