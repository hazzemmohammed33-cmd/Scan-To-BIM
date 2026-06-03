using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Bim
{
    public static class BimExportCandidateBuilder
    {
        private const float MinimumSolidDimensionM = 0.05f;
        private static readonly string[] BimMethodIds = { "bim.ifc_revit_handoff" };

        public static BimExportResult Build(PipelineContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            if (context.SegmentFeatures == null || context.SegmentFeatures.Count == 0)
            {
                throw new InvalidOperationException("Segment features are required before BIM export.");
            }

            if (context.SegmentClassifications == null || context.SegmentClassifications.Count == 0)
            {
                throw new InvalidOperationException("Segment classifications are required before BIM export.");
            }

            float threshold = context.Config.BimExport.FinalExportMinConfidence;
            var featureBySegment = context.SegmentFeatures.ToDictionary(feature => feature.SegmentIndex);
            var candidates = new List<BimExportCandidate>();
            var skipped = new List<BimSkippedSegment>();

            foreach (SegmentClassification classification in context.SegmentClassifications.OrderBy(entry => entry.SegmentIndex))
            {
                if (!featureBySegment.TryGetValue(classification.SegmentIndex, out SegmentFeatures? feature))
                {
                    skipped.Add(Skip(classification, "missing_segment_features"));
                    continue;
                }

                if (!TryMapLabel(classification.Label, out BimMapping mapping))
                {
                    skipped.Add(Skip(classification, "label_not_supported_for_v1_ifc_export"));
                    continue;
                }

                if (classification.Confidence < threshold)
                {
                    skipped.Add(Skip(classification, $"confidence_below_final_threshold_{threshold:F2}"));
                    continue;
                }

                if (!TryBuildGeometry(mapping.Category, feature, out BimBoxGeometry geometry, out string geometryWarning))
                {
                    skipped.Add(Skip(classification, geometryWarning));
                    continue;
                }

                var methodIds = classification.MethodIds
                    .Concat(BimMethodIds)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                string segmentId = SegmentId(classification.SegmentIndex);
                var warnings = new List<string>();
                if (!string.IsNullOrWhiteSpace(mapping.Warning))
                {
                    warnings.Add(mapping.Warning);
                }

                if (!string.IsNullOrWhiteSpace(geometryWarning))
                {
                    warnings.Add(geometryWarning);
                }

                candidates.Add(new BimExportCandidate
                {
                    BimObjectId = $"bim_{segmentId}",
                    SegmentIndex = classification.SegmentIndex,
                    Label = classification.Label,
                    Category = mapping.Category,
                    IfcEntity = mapping.IfcEntity,
                    IfcPredefinedType = mapping.IfcPredefinedType,
                    RevitCategoryHint = mapping.RevitCategoryHint,
                    RevitFamilyHint = mapping.RevitFamilyHint,
                    Confidence = classification.Confidence,
                    Status = "Final",
                    PromotionStatus = classification.PromotionStatus,
                    Geometry = geometry,
                    SourceCandidateIds = new[] { segmentId },
                    MethodIds = methodIds,
                    Warnings = warnings
                });
            }

            return new BimExportResult
            {
                RunId = context.ArtifactBaseName,
                FinalExportMinConfidence = threshold,
                Candidates = candidates,
                SkippedSegments = skipped
            };
        }

        private static BimSkippedSegment Skip(SegmentClassification classification, string reason) =>
            new()
            {
                SegmentIndex = classification.SegmentIndex,
                Label = classification.Label,
                Confidence = classification.Confidence,
                Reason = reason
            };

        private static bool TryMapLabel(SegmentLabel label, out BimMapping mapping)
        {
            mapping = label switch
            {
                SegmentLabel.Wall => new BimMapping(
                    "Wall",
                    "IfcWall",
                    "NOTDEFINED",
                    "Walls",
                    "Basic Wall - generated from point-cloud segment"),
                SegmentLabel.WallCandidate => new BimMapping(
                    "Wall",
                    "IfcWall",
                    "NOTDEFINED",
                    "Walls",
                    "Basic Wall - generated from point-cloud segment",
                    "promoted_from_wall_candidate"),
                SegmentLabel.FinishSurface => new BimMapping(
                    "Wall",
                    "IfcWall",
                    "NOTDEFINED",
                    "Walls",
                    "Basic Wall - generated from point-cloud segment",
                    "mapped_from_finish_surface"),
                SegmentLabel.FinishSurfaceCandidate => new BimMapping(
                    "Wall",
                    "IfcWall",
                    "NOTDEFINED",
                    "Walls",
                    "Basic Wall - generated from point-cloud segment",
                    "promoted_from_finish_surface_candidate"),
                SegmentLabel.Floor => new BimMapping(
                    "Floor",
                    "IfcSlab",
                    "FLOOR",
                    "Floors",
                    "Generic floor slab - generated from point-cloud segment"),
                SegmentLabel.FloorCandidate => new BimMapping(
                    "Floor",
                    "IfcSlab",
                    "FLOOR",
                    "Floors",
                    "Generic floor slab - generated from point-cloud segment",
                    "promoted_from_floor_candidate"),
                SegmentLabel.Ceiling => new BimMapping(
                    "Ceiling",
                    "IfcCovering",
                    "CEILING",
                    "Ceilings",
                    "Generic ceiling - generated from point-cloud segment"),
                SegmentLabel.CeilingCandidate => new BimMapping(
                    "Ceiling",
                    "IfcCovering",
                    "CEILING",
                    "Ceilings",
                    "Generic ceiling - generated from point-cloud segment",
                    "promoted_from_ceiling_candidate"),
                SegmentLabel.Column => new BimMapping(
                    "Column",
                    "IfcColumn",
                    "NOTDEFINED",
                    "Structural Columns",
                    "Rectangular column - generated from point-cloud segment"),
                _ => default
            };

            return !string.IsNullOrWhiteSpace(mapping.IfcEntity);
        }

        private static bool TryBuildGeometry(
            string category,
            SegmentFeatures feature,
            out BimBoxGeometry geometry,
            out string warning)
        {
            warning = string.Empty;
            geometry = default;

            if (!IsFinite(feature.MinX) || !IsFinite(feature.MinY) || !IsFinite(feature.MinZ) ||
                !IsFinite(feature.MaxX) || !IsFinite(feature.MaxY) || !IsFinite(feature.MaxZ))
            {
                warning = "non_finite_segment_bounds";
                return false;
            }

            float minX = Math.Min(feature.MinX, feature.MaxX);
            float minY = Math.Min(feature.MinY, feature.MaxY);
            float minZ = Math.Min(feature.MinZ, feature.MaxZ);
            float maxX = Math.Max(feature.MinX, feature.MaxX);
            float maxY = Math.Max(feature.MinY, feature.MaxY);
            float maxZ = Math.Max(feature.MinZ, feature.MaxZ);

            if ((string.Equals(category, "Wall", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(category, "Column", StringComparison.OrdinalIgnoreCase)) &&
                maxZ - minZ < MinimumSolidDimensionM)
            {
                warning = "vertical_extent_too_small_for_ifc_solid";
                return false;
            }

            (minX, maxX) = EnsureMinimumDimension(minX, maxX, MinimumSolidDimensionM);
            (minY, maxY) = EnsureMinimumDimension(minY, maxY, MinimumSolidDimensionM);
            (minZ, maxZ) = EnsureMinimumDimension(minZ, maxZ, MinimumSolidDimensionM);

            geometry = new BimBoxGeometry(minX, minY, minZ, maxX, maxY, maxZ);
            warning = "axis_aligned_box_approximation";
            return true;
        }

        private static (float Min, float Max) EnsureMinimumDimension(float min, float max, float minimum)
        {
            float size = max - min;
            if (size >= minimum)
            {
                return (min, max);
            }

            float center = (min + max) * 0.5f;
            float half = minimum * 0.5f;
            return (center - half, center + half);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static string SegmentId(int segmentIndex) => $"segment_{segmentIndex:D6}";

        private readonly struct BimMapping
        {
            public BimMapping(
                string category,
                string ifcEntity,
                string ifcPredefinedType,
                string revitCategoryHint,
                string revitFamilyHint,
                string warning = "")
            {
                Category = category;
                IfcEntity = ifcEntity;
                IfcPredefinedType = ifcPredefinedType;
                RevitCategoryHint = revitCategoryHint;
                RevitFamilyHint = revitFamilyHint;
                Warning = warning;
            }

            public string Category { get; }
            public string IfcEntity { get; }
            public string IfcPredefinedType { get; }
            public string RevitCategoryHint { get; }
            public string RevitFamilyHint { get; }
            public string Warning { get; }
        }
    }
}
