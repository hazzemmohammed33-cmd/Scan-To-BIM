using PointCloudEngine.Bim;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.IO;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;
using PointCloudEngine.Pipeline.Stages;
using System.Text.Json;
using Xunit;

namespace PointCloudPipeline.Tests.Pipeline;

public sealed class BimExportStageTests
{
    [Fact]
    public void CandidateBuilder_ExportsOnlySupportedHighConfidenceSegments()
    {
        PipelineContext context = CreateContext();
        context.SegmentFeatures = new[]
        {
            Feature(1),
            Feature(2),
            Feature(3)
        };
        context.SegmentClassifications = new[]
        {
            Classification(1, SegmentLabel.Wall, 0.91f),
            Classification(2, SegmentLabel.Column, 0.80f),
            Classification(3, SegmentLabel.Window, 0.96f)
        };

        BimExportResult result = BimExportCandidateBuilder.Build(context);

        BimExportCandidate candidate = Assert.Single(result.Candidates);
        Assert.Equal("IfcWall", candidate.IfcEntity);
        Assert.Equal("Final", candidate.Status);
        Assert.Equal(2, result.SkippedSegments.Count);
        Assert.Contains(result.SkippedSegments, entry => entry.Reason.Contains("confidence_below_final_threshold"));
        Assert.Contains(result.SkippedSegments, entry => entry.Reason == "label_not_supported_for_v1_ifc_export");
    }

    [Fact]
    public void BimExportStage_WritesHandoffAndIfcArtifacts()
    {
        string outputDirectory = Path.Combine(Path.GetTempPath(), "scan-to-bim-ifc-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);
        try
        {
            PipelineContext context = CreateContext(outputDirectory);
            context.SegmentFeatures = new[]
            {
                Feature(7)
            };
            context.SegmentClassifications = new[]
            {
                Classification(7, SegmentLabel.Floor, 0.94f)
            };

            new BimExportStage().Execute(context);

            Assert.True(File.Exists(context.BimHandoffPath));
            Assert.True(File.Exists(context.AiRevitReviewPath));
            Assert.True(File.Exists(context.IfcExportPath));

            string handoff = File.ReadAllText(context.BimHandoffPath!);
            string aiReview = File.ReadAllText(context.AiRevitReviewPath!);
            string ifc = File.ReadAllText(context.IfcExportPath!);
            Assert.Contains("\"artifact_type\": \"bim_handoff\"", handoff);
            Assert.Contains("\"ifc_entity\": \"IfcSlab\"", handoff);
            Assert.Contains("\"artifact_type\": \"ai_revit_review_handoff\"", aiReview);
            Assert.Contains("\"allowed_actions\"", aiReview);
            Assert.Contains("\"create_floor\"", aiReview);
            Assert.Contains("\"skipped_summary\"", aiReview);
            Assert.Contains("ISO-10303-21", ifc);
            Assert.Contains("IFCSLAB", ifc);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void BimExportStage_RevitModeWritesAiReviewWithoutIfc()
    {
        string outputDirectory = Path.Combine(Path.GetTempPath(), "scan-to-bim-ai-revit-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outputDirectory);
        try
        {
            PipelineContext context = CreateContext(outputDirectory, ExportMode.Revit);
            context.SegmentFeatures = new[]
            {
                WallFeature(12)
            };
            context.SegmentClassifications = new[]
            {
                Classification(12, SegmentLabel.Wall, 0.94f)
            };

            new BimExportStage().Execute(context);

            Assert.True(File.Exists(context.AiRevitReviewPath));
            Assert.False(File.Exists(context.IfcExportPath));

            string aiReview = File.ReadAllText(context.AiRevitReviewPath!);
            Assert.Contains("\"rule_status\": \"strong_wall_candidate\"", aiReview);
            Assert.Contains("\"kind\": \"wall_centerline_from_box\"", aiReview);
            Assert.Contains("\"needs_user_confirmation\"", aiReview);
            Assert.Contains("\"status\": \"identity\"", aiReview);
            Assert.DoesNotContain("\"status\": \"missing\"", aiReview);
            Assert.Contains("\"local_to_project\": [", aiReview);
            Assert.Contains("\"matrix_identity\":", aiReview);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void RevitProjectContext_LoadsNestedLocalToProjectMatrix()
    {
        string outputDirectory = CreateTempDirectory();
        string contextPath = WriteProjectContext(
            outputDirectory,
            wallType: "Interior Partition",
            wallCreate: true,
            wallThickness: 0.15f);
        try
        {
            RevitProjectContext context = RevitProjectContext.LoadOrDefault(
                contextPath,
                "fallback");

            Assert.True(context.Coordinates.TryGetLocalToProjectMatrix(out double[] matrix));
            Assert.Equal(16, matrix.Length);
            Assert.Equal(RevitCoordinateContext.IdentityMatrix(), matrix);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void BimExportStage_UsesAuthoritativePointCloudTransformMetadata()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit);
            context.InputCloud = new PointCloud(
                new PointCloudMetadata
                {
                    SourceId = "room-a",
                    InputPath = "room-a.e57",
                    Extra = new Dictionary<string, string>
                    {
                        ["origin_x_m"] = "12",
                        ["origin_y_m"] = "5",
                        ["origin_z_m"] = "0",
                        ["yaw_deg"] = "0",
                        ["scale"] = "1"
                    }
                });
            context.SegmentFeatures = new[] { WallFeature(12) };
            context.SegmentClassifications = new[]
            {
                Classification(12, SegmentLabel.Wall, 0.94f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement coordinates =
                document.RootElement.GetProperty("coordinate_status");
            Assert.Equal(
                "configured",
                coordinates.GetProperty("status").GetString());
            Assert.Equal(
                12,
                coordinates.GetProperty("local_to_project")[3].GetDouble());
            Assert.False(
                coordinates
                    .GetProperty("allow_local_placement_for_demo")
                    .GetBoolean());
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void CandidateBuilder_PromotesCurrentSurfaceCandidateLabelsAboveThreshold()
    {
        PipelineContext context = CreateContext();
        context.SegmentFeatures = new[]
        {
            Feature(4),
            Feature(5)
        };
        context.SegmentClassifications = new[]
        {
            Classification(4, SegmentLabel.FinishSurface, 0.91f),
            Classification(5, SegmentLabel.CeilingCandidate, 0.90f)
        };

        BimExportResult result = BimExportCandidateBuilder.Build(context);

        Assert.Equal(2, result.Candidates.Count);
        Assert.Contains(result.Candidates, entry =>
            entry.Category == "Wall" &&
            entry.IfcEntity == "IfcWall" &&
            entry.Warnings.Contains("mapped_from_finish_surface"));
        Assert.Contains(result.Candidates, entry =>
            entry.Category == "Ceiling" &&
            entry.IfcEntity == "IfcCovering" &&
            entry.Warnings.Contains("promoted_from_ceiling_candidate"));
    }

    [Fact]
    public void AiRevitReview_EmitsProjectContextAndExecutableCandidateFields()
    {
        string outputDirectory = CreateTempDirectory();
        string contextPath = WriteProjectContext(
            outputDirectory,
            wallType: "Interior Partition",
            wallCreate: true,
            wallThickness: 0.15f);
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit,
                contextPath);
            context.SegmentFeatures = new[] { WallFeature(21) };
            context.SegmentClassifications = new[]
            {
                Classification(21, SegmentLabel.Wall, 0.96f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement root = document.RootElement;
            JsonElement candidate = root.GetProperty("candidates")[0];
            Assert.Equal("Level 2", candidate.GetProperty("revit").GetProperty("level").GetString());
            Assert.Equal(
                "Interior Partition",
                candidate.GetProperty("revit").GetProperty("target_type").GetString());
            Assert.Equal(
                0.15,
                candidate.GetProperty("geometry_for_revit").GetProperty("thickness_m").GetDouble(),
                3);
            Assert.Equal("segment_000021", candidate.GetProperty("source_ids")[0].GetString());
            Assert.Equal("strong_wall_candidate", candidate.GetProperty("rule_status").GetString());
            Assert.True(candidate.GetProperty("confidence").GetDouble() > 0.9);
            Assert.Equal(
                "wall_centerline_from_box",
                candidate.GetProperty("geometry_for_revit").GetProperty("kind").GetString());
            Assert.Equal(
                "Context Test",
                root.GetProperty("project_context").GetProperty("project_name").GetString());
            JsonElement coordinates = root.GetProperty("coordinate_status");
            Assert.Equal("identity", coordinates.GetProperty("status").GetString());
            Assert.Equal(16, coordinates.GetProperty("local_to_project").GetArrayLength());
            Assert.False(
                coordinates
                    .GetProperty("allow_local_placement_for_demo")
                    .GetBoolean());
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_KeepsDisabledAndThresholdFailedCandidatesForReview()
    {
        string outputDirectory = CreateTempDirectory();
        string contextPath = WriteProjectContext(
            outputDirectory,
            wallType: "Disabled Wall",
            wallCreate: false,
            wallThickness: 0.2f);
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit,
                contextPath);
            context.SegmentFeatures = new[] { WallFeature(22), WallFeature(23) };
            context.SegmentClassifications = new[]
            {
                Classification(22, SegmentLabel.Wall, 0.96f),
                Classification(23, SegmentLabel.Wall, 0.60f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement candidates = document.RootElement.GetProperty("candidates");
            Assert.Equal(2, candidates.GetArrayLength());
            Assert.All(
                candidates.EnumerateArray(),
                candidate => Assert.Equal(
                    "review_category_disabled_by_project_context",
                    candidate.GetProperty("rule_status").GetString()));
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_EmitsDoorAndWindowOpeningEvidence()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit);
            context.SegmentFeatures = new[]
            {
                Feature(31),
                Feature(32)
            };
            context.SegmentClassifications = new[]
            {
                Classification(31, SegmentLabel.Door, 0.96f),
                Classification(32, SegmentLabel.Window, 0.94f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement candidates = document.RootElement.GetProperty("candidates");
            Assert.Equal(2, candidates.GetArrayLength());
            Assert.All(
                candidates.EnumerateArray(),
                candidate =>
                {
                    Assert.Equal(
                        "review_opening_candidate",
                        candidate.GetProperty("rule_status").GetString());
                    Assert.Equal(
                        "opening_review",
                        candidate.GetProperty("evidence")
                            .GetProperty("review_subtype").GetString());
                    Assert.True(
                        candidate.GetProperty("evidence")
                            .TryGetProperty("source_bounds", out _));
                });
            Assert.Contains(
                candidates.EnumerateArray(),
                item => item.GetProperty("category").GetString() == "Door" &&
                        item.GetProperty("evidence")
                            .GetProperty("opening_kind").GetString() == "door");
            Assert.Contains(
                candidates.EnumerateArray(),
                item => item.GetProperty("category").GetString() == "Window" &&
                        item.GetProperty("evidence")
                            .GetProperty("opening_kind").GetString() == "window");
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_UsesWallGapInsteadOfOpenLeafCentroid()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit);
            context.ReducedCloud = DoorGapPointCloud(
                gapStart: 1.0f,
                gapEnd: 1.9f,
                gapTop: 2.2f);
            context.SegmentFeatures = new[]
            {
                BoxFeature(1, 0, 0, 0, 5, 4, 0.2f),
                BoxFeature(2, 0, 0, 3.0f, 5, 4, 3.2f),
                BoxFeature(3, 4.1f, 0.98f, 0.2f, 5.0f, 1.05f, 2.3f),
                BoxFeature(4, 4.9f, 0, 0.2f, 5.0f, 4.0f, 3.0f)
            };
            context.SegmentClassifications = new[]
            {
                Classification(1, SegmentLabel.Floor, 0.95f),
                Classification(2, SegmentLabel.Ceiling, 0.95f),
                Classification(3, SegmentLabel.Door, 0.92f),
                Classification(4, SegmentLabel.Wall, 0.94f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement door = Assert.Single(
                document.RootElement.GetProperty("candidates").EnumerateArray(),
                candidate => candidate.GetProperty("segment_id").GetString() ==
                    "segment_000003");
            JsonElement evidence = door.GetProperty("evidence");
            JsonElement gap = evidence.GetProperty("host_gap_bounds");
            Assert.Equal(
                "door_leaf_matched_wall_gap",
                evidence.GetProperty("opening_provenance").GetString());
            Assert.Equal(1.0, gap.GetProperty("min")[1].GetDouble(), precision: 1);
            Assert.Equal(1.9, gap.GetProperty("max")[1].GetDouble(), precision: 1);
            Assert.True(
                gap.GetProperty("max")[1].GetDouble() -
                gap.GetProperty("min")[1].GetDouble() > 0.8);
            Assert.True(
                gap.GetProperty("max")[1].GetDouble() > 1.8,
                "The opening must extend to the detected jamb, not remain centered on the thin open leaf.");
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_EmitsReviewOnlyDoorForStrongWallGapWithoutDoorLabel()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit);
            context.ReducedCloud = DoorGapPointCloud(
                gapStart: 1.0f,
                gapEnd: 1.9f,
                gapTop: 2.2f);
            context.SegmentFeatures = new[]
            {
                BoxFeature(1, 0, 0, 0, 5, 4, 0.2f),
                BoxFeature(2, 0, 0, 3.0f, 5, 4, 3.2f),
                BoxFeature(4, 4.9f, 0, 0.2f, 5.0f, 4.0f, 3.0f)
            };
            context.SegmentClassifications = new[]
            {
                Classification(1, SegmentLabel.Floor, 0.95f),
                Classification(2, SegmentLabel.Ceiling, 0.95f),
                Classification(4, SegmentLabel.Wall, 0.94f)
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement syntheticDoor = Assert.Single(
                document.RootElement.GetProperty("candidates").EnumerateArray(),
                candidate =>
                    candidate.GetProperty("category").GetString() == "Door" &&
                    candidate.GetProperty("evidence")
                        .GetProperty("fusion_outcome").GetString() ==
                        "wall_gap_negative_space");
            Assert.Equal(
                "review_only",
                syntheticDoor.GetProperty("evidence")
                    .GetProperty("promotion_status").GetString());
            Assert.Equal(
                "wall_gap_negative_space",
                syntheticDoor.GetProperty("evidence")
                    .GetProperty("opening_provenance").GetString());
            Assert.True(
                document.RootElement.GetProperty("quality_status")
                    .GetProperty("synthetic_door_gap_count").GetInt32() >= 1);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_EmitsSyntheticWindowRectangleForVerticalCompletion()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            PipelineContext context = CreateContext(
                outputDirectory,
                ExportMode.Revit);
            context.SegmentFeatures = new[]
            {
                WindowRectangleFeature(70, 0.00f, 0.05f, 0.00f, 1.00f, 0.90f, 2.00f),
                WindowRectangleFeature(118, 0.00f, 0.05f, 0.10f, 1.20f, 3.00f, 3.10f),
                WindowRectangleFeature(21, 0.00f, 0.05f, 0.00f, 1.20f, 2.40f, 2.90f)
            };
            context.SegmentClassifications = new[]
            {
                new SegmentClassification
                {
                    SegmentIndex = 21,
                    Label = SegmentLabel.Window,
                    Confidence = 0.63f,
                    Source = "fusion",
                    FusionOutcome = "window_vertical_rectangle_completion",
                    PromotionStatus = "review_only",
                    MethodIds = new[] { "classify.window_vertical_rectangle_completion" },
                    EvidenceSummary =
                        "window vertical rectangle completion: anchor_id=segment_000070; " +
                        "seed_member_ids=segment_000070; cap_ids=segment_000118; " +
                        "containment_ratio=0.967; original_label=Wall; original_outcome=learned_wall_priority_override; " +
                        "rectangle_axis=HorizontalY; horizontal=[0.000,1.400]; vertical=[0.900,3.100]"
                }
            };

            new BimExportStage().Execute(context);

            using JsonDocument document = JsonDocument.Parse(
                File.ReadAllText(context.AiRevitReviewPath!));
            JsonElement candidates = document.RootElement.GetProperty("candidates");
            JsonElement rectangle = Assert.Single(
                candidates.EnumerateArray(),
                candidate => candidate.GetProperty("id").GetString() == "revit_window_rectangle_segment_000070");
            Assert.Equal("Window", rectangle.GetProperty("category").GetString());
            Assert.Equal(
                "review_opening_candidate",
                rectangle.GetProperty("rule_status").GetString());
            Assert.Equal(
                "window_rectangle_segment_000070",
                rectangle.GetProperty("source_ids")[0].GetString());
            JsonElement bounds = rectangle
                .GetProperty("geometry_for_revit")
                .GetProperty("bounds");
            Assert.Equal(0.0, bounds.GetProperty("min")[0].GetDouble(), precision: 3);
            Assert.Equal(0.0, bounds.GetProperty("min")[1].GetDouble(), precision: 3);
            Assert.Equal(0.9, bounds.GetProperty("min")[2].GetDouble(), precision: 3);
            Assert.Equal(0.05, bounds.GetProperty("max")[0].GetDouble(), precision: 3);
            Assert.Equal(1.4, bounds.GetProperty("max")[1].GetDouble(), precision: 3);
            Assert.Equal(3.1, bounds.GetProperty("max")[2].GetDouble(), precision: 3);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    [Fact]
    public void AiRevitReview_SameHandoffChangesWithProjectContext()
    {
        string outputDirectory = CreateTempDirectory();
        try
        {
            JsonElement first = ExportWallCandidate(
                outputDirectory,
                WriteProjectContext(outputDirectory, "Type A", true, 0.1f),
                "first.json");
            JsonElement second = ExportWallCandidate(
                outputDirectory,
                WriteProjectContext(outputDirectory, "Type B", true, 0.3f),
                "second.json");

            Assert.Equal("Type A", first.GetProperty("revit").GetProperty("target_type").GetString());
            Assert.Equal("Type B", second.GetProperty("revit").GetProperty("target_type").GetString());
            Assert.NotEqual(
                first.GetProperty("geometry_for_revit").GetProperty("thickness_m").GetDouble(),
                second.GetProperty("geometry_for_revit").GetProperty("thickness_m").GetDouble());
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    private static PipelineContext CreateContext(
        string? outputDirectory = null,
        ExportMode exportMode = ExportMode.Ifc,
        string? projectContextPath = null)
    {
        return new PipelineContext(
            new PipelineConfig
            {
                InputFilePath = "room.xyz",
                OutputDirectory = outputDirectory ?? Path.GetTempPath(),
                FeatureExtraction = new FeatureExtractionConfig
                {
                    RunSegmentClassification = true
                },
                BimExport = new BimExportConfig
                {
                    FinalExportMinConfidence = 0.85f,
                    ProjectContextPath = projectContextPath ?? Path.Combine("config", "project_context.json")
                },
                ExportMode = exportMode
            },
            new ConsolePipelineLogger());
    }

    private static JsonElement ExportWallCandidate(
        string outputDirectory,
        string contextPath,
        string artifactName)
    {
        PipelineContext context = CreateContext(outputDirectory, ExportMode.Revit, contextPath);
        context.SegmentFeatures = new[] { WallFeature(24) };
        context.SegmentClassifications = new[]
        {
            Classification(24, SegmentLabel.Wall, 0.96f)
        };
        context.AiRevitReviewPath = Path.Combine(outputDirectory, artifactName);
        new BimExportStage().Execute(context);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(context.AiRevitReviewPath));
        return document.RootElement.GetProperty("candidates")[0].Clone();
    }

    private static string WriteProjectContext(
        string outputDirectory,
        string wallType,
        bool wallCreate,
        float wallThickness)
    {
        string path = Path.Combine(outputDirectory, $"context-{Guid.NewGuid():N}.json");
        File.WriteAllText(
            path,
            $$"""
            {
              "project_name": "Context Test",
              "units": "meters",
              "target_tool": "Revit",
              "levels": [
                { "name": "Level 1", "elevation_m": 0.0 },
                { "name": "Level 2", "elevation_m": 3.2 }
              ],
              "default_level": "Level 2",
              "category_rules": {
                "Wall": {
                  "create": {{wallCreate.ToString().ToLowerInvariant()}},
                  "min_height_m": 1.8,
                  "min_length_m": 0.8,
                  "max_thickness_m": 0.4,
                  "default_revit_type": "{{wallType}}",
                  "default_thickness_m": {{wallThickness.ToString(System.Globalization.CultureInfo.InvariantCulture)}}
                }
              },
              "ai_policy": {
                "ask_before_drawing": true
              },
              "coordinates": {
                "coordinate_system": "local_survey_origin",
                "local_to_project": [[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,0,1]],
                "source": "configured",
                "allow_local_placement_for_demo": false
              }
            }
            """);
        return path;
    }

    private static string CreateTempDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "scan-to-bim-ai-revit-context-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static SegmentFeatures Feature(int index) =>
        new()
        {
            SegmentIndex = index,
            PointCount = 100,
            MinX = 0,
            MinY = 0,
            MinZ = 0,
            MaxX = 4,
            MaxY = 3,
            MaxZ = 2.8f,
            SizeX = 4,
            SizeY = 3,
            SizeZ = 2.8f,
            CentroidX = 2,
            CentroidY = 1.5f,
            CentroidZ = 1.4f,
            AreaM2 = 12,
            Planarity = 0.9f,
            Verticality = 0.9f
        };

    private static SegmentFeatures WallFeature(int index) =>
        new()
        {
            SegmentIndex = index,
            PointCount = 100,
            MinX = 0,
            MinY = 0,
            MinZ = 0,
            MaxX = 4,
            MaxY = 0.2f,
            MaxZ = 2.8f,
            SizeX = 4,
            SizeY = 0.2f,
            SizeZ = 2.8f,
            CentroidX = 2,
            CentroidY = 0.1f,
            CentroidZ = 1.4f,
            AreaM2 = 0.8f,
            Planarity = 0.9f,
            Verticality = 0.9f
        };

    private static SegmentFeatures WindowRectangleFeature(
        int index,
        float minX,
        float maxX,
        float minY,
        float maxY,
        float minZ,
        float maxZ) =>
        new()
        {
            SegmentIndex = index,
            PointCount = 100,
            MinX = minX,
            MaxX = maxX,
            MinY = minY,
            MaxY = maxY,
            MinZ = minZ,
            MaxZ = maxZ,
            SizeX = maxX - minX,
            SizeY = maxY - minY,
            SizeZ = maxZ - minZ,
            CentroidX = (minX + maxX) * 0.5f,
            CentroidY = (minY + maxY) * 0.5f,
            CentroidZ = (minZ + maxZ) * 0.5f,
            AreaM2 = (maxY - minY) * (maxZ - minZ),
            Planarity = 0.9f,
            Verticality = 0.9f
        };

    private static SegmentFeatures BoxFeature(
        int index,
        float minX,
        float minY,
        float minZ,
        float maxX,
        float maxY,
        float maxZ) =>
        new()
        {
            SegmentIndex = index,
            PointCount = 100,
            MinX = minX,
            MinY = minY,
            MinZ = minZ,
            MaxX = maxX,
            MaxY = maxY,
            MaxZ = maxZ,
            SizeX = maxX - minX,
            SizeY = maxY - minY,
            SizeZ = maxZ - minZ,
            CentroidX = (minX + maxX) * 0.5f,
            CentroidY = (minY + maxY) * 0.5f,
            CentroidZ = (minZ + maxZ) * 0.5f,
            AreaM2 = Math.Max(maxX - minX, maxY - minY) * (maxZ - minZ),
            Planarity = 0.9f,
            Verticality = 0.9f
        };

    private static PointCloud DoorGapPointCloud(
        float gapStart,
        float gapEnd,
        float gapTop)
    {
        var points = new List<Point3D>();
        const float cell = 0.05f;
        for (float y = cell * 0.5f; y < 4.0f; y += cell)
        {
            for (float z = 0.2f + cell * 0.5f; z < 3.0f; z += cell)
            {
                bool insideDoor =
                    y >= gapStart && y < gapEnd && z < gapTop;
                if (!insideDoor)
                {
                    points.Add(new Point3D(5.0f, y, z));
                }
            }
        }
        return new PointCloud(points);
    }

    private static SegmentClassification Classification(int index, SegmentLabel label, float confidence) =>
        new()
        {
            SegmentIndex = index,
            Label = label,
            Confidence = confidence,
            Source = "test",
            DecisionTier = "test",
            FusionOutcome = "test",
            PromotionStatus = "final",
            MethodIds = new[] { "classify.structural_context_pass" }
        };
}
