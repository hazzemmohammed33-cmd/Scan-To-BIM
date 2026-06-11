using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Bim;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Pipeline;
using PointCloudEngine.Models;

namespace PointCloudEngine.IO
{
    public static class AiRevitReviewArtifactWriter
    {
        private static readonly string[] AllowedActions =
        {
            "create_wall",
            "create_floor",
            "create_ceiling",
            "merge_wall_fragments",
            "ignore",
            "review"
        };

        public static void Write(
            string filePath,
            PipelineContext context,
            RevitProjectContext projectContext,
            string projectContextPath)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(projectContext);

            IReadOnlyList<SegmentFeatures> features = context.SegmentFeatures
                ?? throw new InvalidOperationException("Segment features are required before AI Revit review export.");
            IReadOnlyList<SegmentClassification> classifications = context.SegmentClassifications
                ?? throw new InvalidOperationException("Segment classifications are required before AI Revit review export.");

            RevitLevelContext defaultLevel = projectContext.ResolveDefaultLevel();
            var featureBySegment = features.ToDictionary(feature => feature.SegmentIndex);
            var skipped = new List<AiSkippedSegment>();
            var candidates = classifications
                .OrderBy(classification => classification.SegmentIndex)
                .Select(classification => TryBuildCandidate(
                    classification,
                    featureBySegment,
                    context.Config.BimExport.FinalExportMinConfidence,
                    projectContext,
                    defaultLevel,
                    skipped))
                .Where(candidate => candidate != null)
                .ToArray();

            var skippedReasonCounts = skipped
                .GroupBy(segment => segment.Reason, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => new
                {
                    reason = group.Key,
                    count = group.Count()
                })
                .ToArray();

            var unsupportedLabelCounts = skipped
                .GroupBy(segment => segment.Label, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => new
                {
                    label = group.Key,
                    count = group.Count()
                })
                .ToArray();

            var payload = new
            {
                schema_version = ArtifactSchemas.DefaultSchemaVersion,
                artifact_type = "ai_revit_review_handoff",
                run_id = context.ArtifactBaseName,
                purpose = "Review project-aware Revit candidates and return a bounded action plan. Do not create Revit elements directly.",
                units = projectContext.Units,
                source_artifacts = new
                {
                    segment_classifications = "segment_classifications.csv",
                    semantic_preview = "semantic_labels.xyz",
                    bim_handoff_compatibility = "bim_handoff.json"
                },
                project_context = new
                {
                    project_context_path = projectContextPath,
                    projectContext.ProjectName,
                    projectContext.TargetTool,
                    used_demo_defaults = projectContext.UsedDemoDefaults,
                    levels = projectContext.Levels.Select(level => new
                    {
                        level.Name,
                        level.ElevationM
                    }).ToArray(),
                    default_level = projectContext.DefaultLevel,
                    ai_policy = projectContext.AiPolicy,
                    topology_tolerances = projectContext.TopologyTolerances
                },
                coordinate_status = CoordinateStatus(context, projectContext),
                allowed_actions = AllowedActions,
                action_plan_contract = new
                {
                    required_top_level_fields = new[]
                    {
                        "message_to_user",
                        "actions",
                        "needs_user_confirmation"
                    },
                    action_rules = new[]
                    {
                        "Do not invent source IDs.",
                        "Do not invent geometry outside candidate bounds.",
                        "Prefer review when geometry is tiny, low-height, disabled, or ambiguous.",
                        "Only confirmed action plans may be executed by the deterministic Revit layer."
                    }
                },
                candidate_count = candidates.Length,
                candidates,
                skipped_summary = new
                {
                    total = skipped.Count,
                    main_reasons = skippedReasonCounts,
                    unsupported_label_counts = unsupportedLabelCounts
                }
            };

            JsonArtifactWriter.Write(filePath, payload);
        }

        private static object CoordinateStatus(
            PipelineContext context,
            RevitProjectContext projectContext)
        {
            PointCloudMetadata? metadata =
                context.InputCloud?.Metadata ??
                context.ReducedCloud?.Metadata;
            ProjectLocalTransform? transform =
                ProjectLocalTransform.FromMetadata(metadata);
            if (transform != null)
            {
                return new
                {
                    status = transform.Matrix4x4.SequenceEqual(
                        new double[]
                        {
                            1, 0, 0, 0,
                            0, 1, 0, 0,
                            0, 0, 1, 0,
                            0, 0, 0, 1
                        })
                        ? "identity"
                        : "configured",
                    source_kind = transform.OriginPolicy,
                    source_metadata = metadata?.InputPath,
                    local_to_project = transform.Matrix4x4,
                    matrix_identity = transform.ComputeIdentity(),
                    allow_local_placement_for_demo = false
                };
            }
            bool hasConfiguredProjectTransform =
                projectContext.Coordinates.TryGetLocalToProjectMatrix(
                    out double[] projectMatrix);
            bool projectTransformPending = string.Equals(
                projectContext.Coordinates.Source,
                "project_transform_pending",
                StringComparison.OrdinalIgnoreCase);
            double[] effectiveMatrix =
                hasConfiguredProjectTransform || projectContext.Coordinates.AllowLocalPlacementForDemo
                    ? hasConfiguredProjectTransform
                        ? projectMatrix
                        : RevitCoordinateContext.IdentityMatrix()
                    : Array.Empty<double>();
            string status;
            string matrixIdentity = string.Empty;
            if (projectTransformPending)
            {
                status = projectContext.Coordinates.AllowLocalPlacementForDemo
                    ? "demo-local-placement"
                    : "missing";
            }
            else if (hasConfiguredProjectTransform)
            {
                var projectTransform = new ProjectLocalTransform
                {
                    Matrix4x4 = projectMatrix
                };
                projectTransform.Validate();
                matrixIdentity = projectTransform.ComputeIdentity();
                status = projectMatrix.SequenceEqual(RevitCoordinateContext.IdentityMatrix())
                    ? "identity"
                    : "configured";
            }
            else
            {
                status = projectContext.Coordinates.AllowLocalPlacementForDemo
                    ? "demo-local-placement"
                    : "missing";
            }

            if (effectiveMatrix.Length > 0 && string.IsNullOrEmpty(matrixIdentity))
            {
                var effectiveTransform = new ProjectLocalTransform
                {
                    Matrix4x4 = effectiveMatrix
                };
                effectiveTransform.Validate();
                matrixIdentity = effectiveTransform.ComputeIdentity();
            }

            return new
            {
                status,
                source_kind = "project_context_fallback",
                source_metadata = projectContext.Coordinates.Source,
                local_to_project = effectiveMatrix,
                matrix_identity = matrixIdentity,
                allow_local_placement_for_demo =
                    projectContext.Coordinates.AllowLocalPlacementForDemo
            };
        }

        private static object? TryBuildCandidate(
            SegmentClassification classification,
            IReadOnlyDictionary<int, SegmentFeatures> featureBySegment,
            float finalExportMinConfidence,
            RevitProjectContext projectContext,
            RevitLevelContext defaultLevel,
            List<AiSkippedSegment> skipped)
        {
            if (!featureBySegment.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature))
            {
                skipped.Add(Skip(classification, "missing_segment_features"));
                return null;
            }

            if (!TryMapAiCategory(classification.Label, out string category, out string revitCategory, out string mappingWarning))
            {
                skipped.Add(Skip(classification, "label_not_supported_for_ai_revit_v1"));
                return null;
            }

            if (!TryBuildBox(feature, out AiBoxGeometry geometry, out string geometryWarning))
            {
                skipped.Add(Skip(classification, geometryWarning));
                return null;
            }

            projectContext.CategoryRules.TryGetValue(category, out RevitCategoryRule? rule);
            rule ??= new RevitCategoryRule { Create = false };

            string ruleStatus = DetermineRuleStatus(category, geometry, rule, classification.Confidence, finalExportMinConfidence);
            string targetType = string.IsNullOrWhiteSpace(rule.DefaultRevitType)
                ? $"Generic {category}"
                : rule.DefaultRevitType;
            string segmentId = SegmentId(classification.SegmentIndex);
            string candidateId = $"revit_{segmentId}";
            var warnings = new List<string>();
            if (!string.IsNullOrWhiteSpace(mappingWarning))
            {
                warnings.Add(mappingWarning);
            }

            if (!string.IsNullOrWhiteSpace(geometryWarning))
            {
                warnings.Add(geometryWarning);
            }

            return new
            {
                id = candidateId,
                source_ids = new[] { segmentId },
                segment_id = segmentId,
                category,
                rule_status = ruleStatus,
                confidence = classification.Confidence,
                revit = new
                {
                    target_category = revitCategory,
                    target_type = targetType,
                    level = defaultLevel.Name,
                    base_offset_m = geometry.MinZ - defaultLevel.ElevationM,
                    ask_before_drawing = projectContext.AiPolicy.AskBeforeDrawing
                },
                geometry_for_revit = BuildGeometry(category, geometry, rule),
                evidence = new
                {
                    bounds = new
                    {
                        min = new[] { geometry.MinX, geometry.MinY, geometry.MinZ },
                        max = new[] { geometry.MaxX, geometry.MaxY, geometry.MaxZ }
                    },
                    source_bounds = new
                    {
                        min = new[] { geometry.MinX, geometry.MinY, geometry.MinZ },
                        max = new[] { geometry.MaxX, geometry.MaxY, geometry.MaxZ }
                    },
                    review_subtype = category is "Door" or "Window"
                        ? "opening_review"
                        : null,
                    opening_kind = category is "Door" or "Window"
                        ? category.ToLowerInvariant()
                        : null,
                    dimensions_m = new
                    {
                        x = geometry.SizeX,
                        y = geometry.SizeY,
                        z = geometry.SizeZ
                    },
                    feature.AreaM2,
                    feature.PointCount,
                    classification.Label,
                    classification.Source,
                    classification.DecisionTier,
                    classification.FusionOutcome,
                    classification.PromotionStatus,
                    classification.LearnedEvidenceStatus,
                    classification.LearnedCoverageRatio,
                    classification.LearnedWinningVoteRatio,
                    classification.LearnedMeanConfidence,
                    classification.GeometryPlausibilityStatus,
                    classification.FallbackReason,
                    classification.EvidenceSummary,
                    classification.MethodIds,
                    warnings
                },
                inference = new
                {
                    has_inferred_geometry = false,
                    inferred_spans = Array.Empty<object>(),
                    inferred_geometry_allowed = projectContext.AiPolicy.AllowInferredGeometry,
                    merge_wall_fragments_allowed = projectContext.AiPolicy.AllowMergeWallFragments
                }
            };
        }

        private static string DetermineRuleStatus(
            string category,
            AiBoxGeometry geometry,
            RevitCategoryRule rule,
            float confidence,
            float finalExportMinConfidence)
        {
            if (category.Equals("Door", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("Window", StringComparison.OrdinalIgnoreCase))
            {
                return confidence < finalExportMinConfidence
                    ? "review_confidence_below_export_threshold"
                    : "review_opening_candidate";
            }

            if (!rule.Create)
            {
                return "review_category_disabled_by_project_context";
            }

            if (confidence < finalExportMinConfidence)
            {
                return "review_confidence_below_export_threshold";
            }

            if (category.Equals("Wall", StringComparison.OrdinalIgnoreCase))
            {
                float length = Math.Max(geometry.SizeX, geometry.SizeY);
                float thickness = Math.Min(geometry.SizeX, geometry.SizeY);
                if (rule.MinHeightM.HasValue && geometry.SizeZ < rule.MinHeightM.Value)
                {
                    return "tiny_wall_fragment";
                }

                if (rule.MinLengthM.HasValue && length < rule.MinLengthM.Value)
                {
                    return "short_wall_fragment";
                }

                if (rule.MaxThicknessM.HasValue && thickness > rule.MaxThicknessM.Value)
                {
                    return "wall_thickness_review";
                }

                return "strong_wall_candidate";
            }

            if (category.Equals("Floor", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("Ceiling", StringComparison.OrdinalIgnoreCase))
            {
                float area = geometry.SizeX * geometry.SizeY;
                if (rule.MinAreaM2.HasValue && area < rule.MinAreaM2.Value)
                {
                    return category.Equals("Floor", StringComparison.OrdinalIgnoreCase)
                        ? "tiny_floor_fragment"
                        : "tiny_ceiling_fragment";
                }

                return category.Equals("Floor", StringComparison.OrdinalIgnoreCase)
                    ? "strong_floor_candidate"
                    : "strong_ceiling_candidate";
            }

            if (category.Equals("Column", StringComparison.OrdinalIgnoreCase))
            {
                return geometry.SizeZ >= (rule.MinHeightM ?? 1.0f)
                    ? "review_structural_column_candidate"
                    : "review_column_too_short";
            }

            if (category.Equals("Beam", StringComparison.OrdinalIgnoreCase))
            {
                float length = Math.Max(geometry.SizeX, geometry.SizeY);
                return length >= (rule.MinLengthM ?? 0.5f)
                    ? "review_structural_beam_candidate"
                    : "review_beam_too_short";
            }

            return "review_unsupported_for_ai_revit_v1";
        }

        private static object BuildGeometry(string category, AiBoxGeometry geometry, RevitCategoryRule rule)
        {
            if (category.Equals("Wall", StringComparison.OrdinalIgnoreCase))
            {
                bool xOriented = geometry.SizeX >= geometry.SizeY;
                float centerX = geometry.CentroidX;
                float centerY = geometry.CentroidY;
                float length = xOriented ? geometry.SizeX : geometry.SizeY;
                float measuredThickness = xOriented ? geometry.SizeY : geometry.SizeX;
                float thickness = rule.DefaultThicknessM ?? measuredThickness;

                return new
                {
                    kind = "wall_centerline_from_box",
                    orientation = xOriented ? "X" : "Y",
                    centerline = xOriented
                        ? new[]
                        {
                            new[] { geometry.MinX, centerY, geometry.MinZ },
                            new[] { geometry.MaxX, centerY, geometry.MinZ }
                        }
                        : new[]
                        {
                            new[] { centerX, geometry.MinY, geometry.MinZ },
                            new[] { centerX, geometry.MaxY, geometry.MinZ }
                        },
                    length_m = length,
                    height_m = geometry.SizeZ,
                    measured_thickness_m = measuredThickness,
                    thickness_m = thickness
                };
            }

            if (category.Equals("Floor", StringComparison.OrdinalIgnoreCase) ||
                category.Equals("Ceiling", StringComparison.OrdinalIgnoreCase))
            {
                return new
                {
                    kind = category.Equals("Floor", StringComparison.OrdinalIgnoreCase)
                        ? "floor_profile_from_box"
                        : "ceiling_profile_from_box",
                    profile_bounds = new
                    {
                        min = new[] { geometry.MinX, geometry.MinY, geometry.MinZ },
                        max = new[] { geometry.MaxX, geometry.MaxY, geometry.MaxZ }
                    },
                    area_m2 = geometry.SizeX * geometry.SizeY,
                    elevation_m = geometry.CentroidZ,
                    thickness_m = geometry.SizeZ
                };
            }

            return new
            {
                kind = "review_axis_aligned_box",
                bounds = new
                {
                    min = new[] { geometry.MinX, geometry.MinY, geometry.MinZ },
                    max = new[] { geometry.MaxX, geometry.MaxY, geometry.MaxZ }
                }
            };
        }

        private static bool TryMapAiCategory(
            SegmentLabel label,
            out string category,
            out string revitCategory,
            out string warning)
        {
            warning = string.Empty;
            (category, revitCategory) = label switch
            {
                SegmentLabel.Wall => ("Wall", "Walls"),
                SegmentLabel.WallCandidate => ("Wall", "Walls"),
                SegmentLabel.FinishSurface => ("Wall", "Walls"),
                SegmentLabel.FinishSurfaceCandidate => ("Wall", "Walls"),
                SegmentLabel.Floor => ("Floor", "Floors"),
                SegmentLabel.FloorCandidate => ("Floor", "Floors"),
                SegmentLabel.Ceiling => ("Ceiling", "Ceilings"),
                SegmentLabel.CeilingCandidate => ("Ceiling", "Ceilings"),
                SegmentLabel.Door => ("Door", "Doors"),
                SegmentLabel.Window => ("Window", "Windows"),
                SegmentLabel.Column => ("Column", "Structural Columns"),
                SegmentLabel.Beam => ("Beam", "Structural Framing"),
                _ => (string.Empty, string.Empty)
            };

            if (label == SegmentLabel.WallCandidate)
            {
                warning = "promoted_from_wall_candidate";
            }
            else if (label == SegmentLabel.FinishSurface)
            {
                warning = "mapped_from_finish_surface";
            }
            else if (label == SegmentLabel.FinishSurfaceCandidate)
            {
                warning = "promoted_from_finish_surface_candidate";
            }
            else if (label == SegmentLabel.FloorCandidate)
            {
                warning = "promoted_from_floor_candidate";
            }
            else if (label == SegmentLabel.CeilingCandidate)
            {
                warning = "promoted_from_ceiling_candidate";
            }

            return !string.IsNullOrWhiteSpace(category);
        }

        private static bool TryBuildBox(SegmentFeatures feature, out AiBoxGeometry geometry, out string warning)
        {
            warning = string.Empty;
            geometry = default;

            if (!IsFinite(feature.MinX) || !IsFinite(feature.MinY) || !IsFinite(feature.MinZ) ||
                !IsFinite(feature.MaxX) || !IsFinite(feature.MaxY) || !IsFinite(feature.MaxZ))
            {
                warning = "non_finite_segment_bounds";
                return false;
            }

            geometry = new AiBoxGeometry(
                Math.Min(feature.MinX, feature.MaxX),
                Math.Min(feature.MinY, feature.MaxY),
                Math.Min(feature.MinZ, feature.MaxZ),
                Math.Max(feature.MinX, feature.MaxX),
                Math.Max(feature.MinY, feature.MaxY),
                Math.Max(feature.MinZ, feature.MaxZ));
            warning = "axis_aligned_box_approximation";
            return true;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static AiSkippedSegment Skip(SegmentClassification classification, string reason) =>
            new()
            {
                SegmentId = SegmentId(classification.SegmentIndex),
                Label = classification.Label.ToString(),
                Confidence = classification.Confidence,
                Reason = reason
            };

        private static string SegmentId(int segmentIndex) => $"segment_{segmentIndex:D6}";

        private sealed class AiSkippedSegment
        {
            public required string SegmentId { get; init; }
            public required string Label { get; init; }
            public float Confidence { get; init; }
            public required string Reason { get; init; }
        }

        private readonly struct AiBoxGeometry
        {
            public AiBoxGeometry(float minX, float minY, float minZ, float maxX, float maxY, float maxZ)
            {
                MinX = minX;
                MinY = minY;
                MinZ = minZ;
                MaxX = maxX;
                MaxY = maxY;
                MaxZ = maxZ;
            }

            public float MinX { get; }
            public float MinY { get; }
            public float MinZ { get; }
            public float MaxX { get; }
            public float MaxY { get; }
            public float MaxZ { get; }
            public float SizeX => MaxX - MinX;
            public float SizeY => MaxY - MinY;
            public float SizeZ => MaxZ - MinZ;
            public float CentroidX => (MinX + MaxX) * 0.5f;
            public float CentroidY => (MinY + MaxY) * 0.5f;
            public float CentroidZ => (MinZ + MaxZ) * 0.5f;
        }
    }
}
