using System;
using System.IO;
using System.Linq;
using PointCloudEngine.Bim;

namespace PointCloudEngine.IO
{
    public static class BimHandoffArtifactWriter
    {
        public static void Write(string filePath, BimExportResult result, string ifcPath)
        {
            ArgumentNullException.ThrowIfNull(result);

            string fullIfcPath = Path.GetFullPath(ifcPath);
            string? relativeIfcPath = Path.GetRelativePath(
                Path.GetDirectoryName(Path.GetFullPath(filePath)) ?? Directory.GetCurrentDirectory(),
                fullIfcPath);

            var payload = new
            {
                SchemaVersion = ArtifactSchemas.DefaultSchemaVersion,
                ArtifactType = "bim_handoff",
                RunId = result.RunId,
                Units = "meters",
                CoordinateSystem = "local_survey_origin",
                Transforms = new
                {
                    LocalToProject = "identity",
                    Source = "project_transform_pending"
                },
                MethodIds = result.Candidates
                    .SelectMany(candidate => candidate.MethodIds)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                FinalExportMinConfidence = result.FinalExportMinConfidence,
                IfcFile = relativeIfcPath,
                ObjectCount = result.Candidates.Count,
                SkippedSegmentCount = result.SkippedSegments.Count,
                Objects = result.Candidates.Select(candidate => new
                {
                    candidate.BimObjectId,
                    SegmentId = $"segment_{candidate.SegmentIndex:D6}",
                    candidate.Category,
                    candidate.IfcEntity,
                    RevitHint = new
                    {
                        Category = candidate.RevitCategoryHint,
                        Family = candidate.RevitFamilyHint
                    },
                    Placement = new
                    {
                        Origin = new[] { candidate.Geometry.MinX, candidate.Geometry.MinY, candidate.Geometry.MinZ },
                        Axis = new[] { 0f, 0f, 1f },
                        RefDirection = new[] { 1f, 0f, 0f }
                    },
                    Geometry = new
                    {
                        Representation = "axis_aligned_box",
                        Bounds = new
                        {
                            Min = new[] { candidate.Geometry.MinX, candidate.Geometry.MinY, candidate.Geometry.MinZ },
                            Max = new[] { candidate.Geometry.MaxX, candidate.Geometry.MaxY, candidate.Geometry.MaxZ }
                        },
                        DimensionsM = new
                        {
                            X = candidate.Geometry.SizeX,
                            Y = candidate.Geometry.SizeY,
                            Z = candidate.Geometry.SizeZ
                        }
                    },
                    candidate.Confidence,
                    candidate.Status,
                    candidate.PromotionStatus,
                    candidate.SourceCandidateIds,
                    Provenance = new
                    {
                        Source = "segment_classifications",
                        PipelineArtifact = "semantic_labels.xyz"
                    },
                    candidate.MethodIds,
                    References = new[] { "buildingSMART IFC4" },
                    candidate.Warnings
                }).ToArray(),
                SkippedSegments = result.SkippedSegments.Select(segment => new
                {
                    SegmentId = $"segment_{segment.SegmentIndex:D6}",
                    segment.Label,
                    segment.Confidence,
                    segment.Reason
                }).ToArray()
            };

            JsonArtifactWriter.Write(filePath, payload);
        }
    }
}
