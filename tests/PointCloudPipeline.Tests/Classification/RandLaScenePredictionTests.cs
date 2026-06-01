using PointCloudEngine.Classification;
using Xunit;

namespace PointCloudPipeline.Tests.Classification;

public sealed class RandLaScenePredictionTests
{
    [Fact]
    public void Validate_AcceptsCompatibleScenePrediction()
    {
        RandLaScenePrediction prediction = ValidPrediction();

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(3, result.ValidatedPredictionCount);
    }

    [Fact]
    public void Validate_RejectsPointCountMismatch()
    {
        RandLaScenePrediction prediction = ValidPrediction(pointCount: 4);

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("point_count", result.Error);
    }

    [Fact]
    public void Validate_RejectsIncompletePredictionCoverage()
    {
        RandLaScenePrediction prediction = ValidPrediction(
            new RandLaPointPrediction { PointIndex = 0, ClassId = 0, Confidence = 0.8f },
            new RandLaPointPrediction { PointIndex = 2, ClassId = 1, Confidence = 0.9f });

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("prediction count", result.Error);
    }

    [Fact]
    public void Validate_RejectsDuplicatePointIndex()
    {
        RandLaScenePrediction prediction = ValidPrediction(
            new RandLaPointPrediction { PointIndex = 1, ClassId = 0, Confidence = 0.8f },
            new RandLaPointPrediction { PointIndex = 1, ClassId = 1, Confidence = 0.9f },
            new RandLaPointPrediction { PointIndex = 2, ClassId = 1, Confidence = 0.9f });

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("duplicate point_index", result.Error);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void Validate_RejectsOutOfRangePointIndex(int pointIndex)
    {
        RandLaScenePrediction prediction = ValidPrediction(
            new RandLaPointPrediction { PointIndex = pointIndex, ClassId = 0, Confidence = 0.8f },
            new RandLaPointPrediction { PointIndex = 1, ClassId = 1, Confidence = 0.9f },
            new RandLaPointPrediction { PointIndex = 2, ClassId = 1, Confidence = 0.9f });

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("outside the scene range", result.Error);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    public void Validate_RejectsInvalidConfidence(float confidence)
    {
        RandLaScenePrediction prediction = ValidPrediction(
            new RandLaPointPrediction { PointIndex = 0, ClassId = 0, Confidence = confidence },
            new RandLaPointPrediction { PointIndex = 1, ClassId = 1, Confidence = 0.9f },
            new RandLaPointPrediction { PointIndex = 2, ClassId = 1, Confidence = 0.9f });

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("range [0, 1]", result.Error);
    }

    [Fact]
    public void Validate_RejectsUnsupportedSchemaVersion()
    {
        RandLaScenePrediction prediction = ValidPrediction(schemaVersion: "9.9.9");

        RandLaScenePredictionValidationResult result = prediction.Validate(expectedPointCount: 3);

        Assert.False(result.IsValid);
        Assert.Contains("unsupported schema_version", result.Error);
    }

    private static RandLaScenePrediction ValidPrediction(
        params RandLaPointPrediction[] predictions) =>
        ValidPrediction(schemaVersion: "1.1.0", pointCount: 3, predictions: predictions);

    private static RandLaScenePrediction ValidPrediction(
        string schemaVersion = "1.1.0",
        int pointCount = 3,
        params RandLaPointPrediction[] predictions)
    {
        IReadOnlyList<RandLaPointPrediction> points = predictions.Length > 0
            ? predictions
            : new[]
            {
                new RandLaPointPrediction { PointIndex = 0, ClassId = 0, Confidence = 0.8f },
                new RandLaPointPrediction { PointIndex = 1, ClassId = 1, Confidence = 0.85f },
                new RandLaPointPrediction { PointIndex = 2, ClassId = 1, Confidence = 0.9f }
            };

        return new RandLaScenePrediction
        {
            SchemaVersion = schemaVersion,
            LabelSpace = "s3dis13",
            PointCount = pointCount,
            CheckpointArea = "Area_1",
            CheckpointSnapshot = "snap-26001",
            Predictions = points
        };
    }
}
