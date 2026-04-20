# ML Workspace

This directory is the architectural boundary for training and evaluation work.

The active C# pipeline is responsible for:

- reading point clouds
- density reduction
- normals / geometric preprocessing
- region growing segmentation
- PCA feature preparation
- future inference-time classifier integration

This `ml/` workspace is the future home for:

- dataset loaders and converters
- feature-generation experiments
- Random Forest / XGBoost training
- evaluation reports and confusion matrices
- saved model artifacts
- later deep-learning training workflows

Keeping training here, instead of inside `PipelineRunner`, preserves the split recommended in `real data research/architecture_evaluation.md`.
