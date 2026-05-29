using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using PointCloudEngine.Classification;

namespace PointCloudEngine.IO
{
    public static class SegmentClassificationArtifactWriter
    {
        public static void WriteCsv(
            string filePath,
            IReadOnlyList<SegmentClassification> classifications)
        {
            using StreamWriter writer = new StreamWriter(filePath);
            writer.WriteLine("segment_index,label,source,confidence,decision_tier,fusion_outcome,promotion_status,residual_reason,method_ids,context_evidence,learned_evidence_status,learned_coverage_ratio,learned_winning_vote_ratio,learned_mean_confidence,learned_winning_raw_class_id,learned_winning_raw_class_name,learned_mapped_label,learned_top_competing_classes,geometry_plausibility_status,fallback_reason,randla_label_space,checkpoint_area,checkpoint_snapshot,evidence_summary,palette_r,palette_g,palette_b");

            foreach (SegmentClassification classification in classifications.OrderBy(c => c.SegmentIndex))
            {
                (int r, int g, int b) = SemanticFieldArtifactWriter.ColorFor(classification.Label);
                writer.WriteLine(string.Join(",",
                    classification.SegmentIndex.ToString(CultureInfo.InvariantCulture),
                    classification.Label,
                    classification.Source,
                    classification.Confidence.ToString("F6", CultureInfo.InvariantCulture),
                    classification.DecisionTier,
                    EscapeCsv(classification.FusionOutcome),
                    classification.PromotionStatus,
                    EscapeCsv(classification.ResidualReason),
                    EscapeCsv(string.Join("|", classification.MethodIds)),
                    EscapeCsv(SerializeContextEvidence(classification.ContextEvidence)),
                    EscapeCsv(classification.LearnedEvidenceStatus),
                    FormatNullableFloat(classification.LearnedCoverageRatio),
                    FormatNullableFloat(classification.LearnedWinningVoteRatio),
                    FormatNullableFloat(classification.LearnedMeanConfidence),
                    classification.LearnedWinningRawClassId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    EscapeCsv(classification.LearnedWinningRawClassName ?? string.Empty),
                    EscapeCsv(classification.LearnedMappedLabel?.ToString() ?? string.Empty),
                    EscapeCsv(JsonSerializer.Serialize(classification.LearnedTopCompetingClasses, JsonArtifactWriter.Options)),
                    EscapeCsv(classification.GeometryPlausibilityStatus ?? string.Empty),
                    EscapeCsv(classification.FallbackReason ?? string.Empty),
                    EscapeCsv(classification.RandLaLabelSpace ?? string.Empty),
                    EscapeCsv(classification.CheckpointArea ?? string.Empty),
                    EscapeCsv(classification.CheckpointSnapshot ?? string.Empty),
                    EscapeCsv(classification.EvidenceSummary ?? string.Empty),
                    r.ToString(CultureInfo.InvariantCulture),
                    g.ToString(CultureInfo.InvariantCulture),
                    b.ToString(CultureInfo.InvariantCulture)));
            }
        }

        public static void WriteJson(
            string filePath,
            IReadOnlyList<SegmentClassification> classifications,
            string? semanticXyzPath)
        {
            var payload = new SegmentClassificationPayload
            {
                MethodIds = classifications
                    .SelectMany(c => c.MethodIds)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                SemanticXyzPath = semanticXyzPath,
                Palette = SemanticFieldArtifactWriter.CandidatePalette,
                ReviewSubtypePalette = SemanticFieldArtifactWriter.ReviewSubtypePalette,
                Classifications = classifications
                    .OrderBy(c => c.SegmentIndex)
                    .Select(ToRecord)
                    .ToArray()
            };

            JsonArtifactWriter.Write(filePath, payload);
        }

        private static SegmentClassificationRecord ToRecord(SegmentClassification classification)
        {
            (int r, int g, int b) = SemanticFieldArtifactWriter.ColorFor(classification.Label);
            return new SegmentClassificationRecord
            {
                SegmentId = $"segment_{classification.SegmentIndex:D6}",
                SegmentIndex = classification.SegmentIndex,
                Label = classification.Label.ToString(),
                Confidence = classification.Confidence,
                DecisionTier = classification.DecisionTier,
                FusionOutcome = classification.FusionOutcome,
                Source = classification.Source,
                MethodIds = classification.MethodIds,
                ResidualReason = classification.ResidualReason,
                PromotionStatus = classification.PromotionStatus,
                ContextEvidence = classification.ContextEvidence,
                LearnedEvidenceStatus = classification.LearnedEvidenceStatus,
                LearnedCoverageRatio = classification.LearnedCoverageRatio,
                LearnedWinningVoteRatio = classification.LearnedWinningVoteRatio,
                LearnedMeanConfidence = classification.LearnedMeanConfidence,
                LearnedWinningRawClassId = classification.LearnedWinningRawClassId,
                LearnedWinningRawClassName = classification.LearnedWinningRawClassName,
                LearnedMappedLabel = classification.LearnedMappedLabel?.ToString(),
                LearnedTopCompetingClasses = classification.LearnedTopCompetingClasses,
                GeometryPlausibilityStatus = classification.GeometryPlausibilityStatus,
                FallbackReason = classification.FallbackReason,
                RandLaLabelSpace = classification.RandLaLabelSpace,
                CheckpointArea = classification.CheckpointArea,
                CheckpointSnapshot = classification.CheckpointSnapshot,
                EvidenceSummary = classification.EvidenceSummary,
                PaletteColorRgb = [r, g, b]
            };
        }

        private static string SerializeContextEvidence(StructuralContextEvidence? evidence)
        {
            return evidence == null ? string.Empty : JsonSerializer.Serialize(evidence, JsonArtifactWriter.Options);
        }

        private static string EscapeCsv(string value)
        {
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            {
                return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
            }

            return value;
        }

        private static string FormatNullableFloat(float? value) =>
            value.HasValue ? value.Value.ToString("F6", CultureInfo.InvariantCulture) : string.Empty;

        private sealed class SegmentClassificationPayload
        {
            public string SchemaVersion { get; init; } = ArtifactSchemas.DefaultSchemaVersion;
            public string ArtifactType { get; init; } = "segment_classifications";
            public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
            public string? SemanticXyzPath { get; init; }
            public IReadOnlyDictionary<string, int[]> Palette { get; init; } = new Dictionary<string, int[]>();
            public IReadOnlyDictionary<string, int[]> ReviewSubtypePalette { get; init; } = new Dictionary<string, int[]>();
            public IReadOnlyList<SegmentClassificationRecord> Classifications { get; init; } = Array.Empty<SegmentClassificationRecord>();
        }

        private sealed class SegmentClassificationRecord
        {
            public string SegmentId { get; init; } = string.Empty;
            public int SegmentIndex { get; init; }
            public string Label { get; init; } = string.Empty;
            public float Confidence { get; init; }
            public string DecisionTier { get; init; } = string.Empty;
            public string FusionOutcome { get; init; } = string.Empty;
            public string Source { get; init; } = string.Empty;
            public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
            public string ResidualReason { get; init; } = string.Empty;
            public string PromotionStatus { get; init; } = string.Empty;
            public StructuralContextEvidence? ContextEvidence { get; init; }
            public string LearnedEvidenceStatus { get; init; } = string.Empty;
            public float? LearnedCoverageRatio { get; init; }
            public float? LearnedWinningVoteRatio { get; init; }
            public float? LearnedMeanConfidence { get; init; }
            public int? LearnedWinningRawClassId { get; init; }
            public string? LearnedWinningRawClassName { get; init; }
            public string? LearnedMappedLabel { get; init; }
            public IReadOnlyList<RandLaCompetingClassSummary> LearnedTopCompetingClasses { get; init; } =
                Array.Empty<RandLaCompetingClassSummary>();
            public string? GeometryPlausibilityStatus { get; init; }
            public string? FallbackReason { get; init; }
            public string? RandLaLabelSpace { get; init; }
            public string? CheckpointArea { get; init; }
            public string? CheckpointSnapshot { get; init; }
            public string? EvidenceSummary { get; init; }
            public IReadOnlyList<int> PaletteColorRgb { get; init; } = Array.Empty<int>();
        }
    }
}
