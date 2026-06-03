using System;
using System.Collections.Generic;
using PointCloudEngine.Classification;

namespace PointCloudEngine.Bim
{
    public sealed class BimExportResult
    {
        public required string RunId { get; init; }
        public float FinalExportMinConfidence { get; init; }
        public IReadOnlyList<BimExportCandidate> Candidates { get; init; } = Array.Empty<BimExportCandidate>();
        public IReadOnlyList<BimSkippedSegment> SkippedSegments { get; init; } = Array.Empty<BimSkippedSegment>();
    }

    public sealed class BimExportCandidate
    {
        public required string BimObjectId { get; init; }
        public int SegmentIndex { get; init; }
        public SegmentLabel Label { get; init; }
        public required string Category { get; init; }
        public required string IfcEntity { get; init; }
        public required string IfcPredefinedType { get; init; }
        public required string RevitCategoryHint { get; init; }
        public required string RevitFamilyHint { get; init; }
        public float Confidence { get; init; }
        public required string Status { get; init; }
        public required string PromotionStatus { get; init; }
        public required BimBoxGeometry Geometry { get; init; }
        public IReadOnlyList<string> SourceCandidateIds { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> MethodIds { get; init; } = Array.Empty<string>();
        public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
    }

    public sealed class BimSkippedSegment
    {
        public int SegmentIndex { get; init; }
        public SegmentLabel Label { get; init; }
        public float Confidence { get; init; }
        public required string Reason { get; init; }
    }

    public readonly struct BimBoxGeometry
    {
        public BimBoxGeometry(float minX, float minY, float minZ, float maxX, float maxY, float maxZ)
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
