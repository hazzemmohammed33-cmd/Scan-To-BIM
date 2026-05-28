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
            writer.WriteLine("segment_index,label,source,confidence,decision_tier,promotion_status,residual_reason,method_ids,context_evidence,randla_label_space,checkpoint_area,checkpoint_snapshot,evidence_summary,palette_r,palette_g,palette_b");

            foreach (SegmentClassification classification in classifications.OrderBy(c => c.SegmentIndex))
            {
                (int r, int g, int b) = SemanticFieldArtifactWriter.ColorFor(classification.Label);
                writer.WriteLine(string.Join(",",
                    classification.SegmentIndex.ToString(CultureInfo.InvariantCulture),
                    classification.Label,
                    classification.Source,
                    classification.Confidence.ToString("F6", CultureInfo.InvariantCulture),
                    classification.DecisionTier,
                    classification.PromotionStatus,
                    EscapeCsv(classification.ResidualReason),
                    EscapeCsv(string.Join("|", classification.MethodIds)),
                    EscapeCsv(SerializeContextEvidence(classification.ContextEvidence)),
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
                Source = classification.Source,
                MethodIds = classification.MethodIds,
                ResidualReason = classification.ResidualReason,
                PromotionStatus = classification.PromotionStatus,
                ContextEvidence = classification.ContextEvidence,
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
            public string Source { get; init; } = string.Empty;
            public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
            public string ResidualReason { get; init; } = string.Empty;
            public string PromotionStatus { get; init; } = string.Empty;
            public StructuralContextEvidence? ContextEvidence { get; init; }
            public string? RandLaLabelSpace { get; init; }
            public string? CheckpointArea { get; init; }
            public string? CheckpointSnapshot { get; init; }
            public string? EvidenceSummary { get; init; }
            public IReadOnlyList<int> PaletteColorRgb { get; init; } = Array.Empty<int>();
        }
    }
}
