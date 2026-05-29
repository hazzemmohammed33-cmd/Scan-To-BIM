using System;
using PointCloudEngine.Features;

namespace PointCloudEngine.Classification
{
    public sealed record RectangularExtent
    {
        public float MinX { get; init; }
        public float MinY { get; init; }
        public float MinZ { get; init; }
        public float MaxX { get; init; }
        public float MaxY { get; init; }
        public float MaxZ { get; init; }
    }

    public sealed record BoardCompletionEvidence
    {
        public int SegmentIndex { get; init; }
        public int RawClassId { get; init; } = 11;
        public string RawClassName { get; init; } = "board";
        public string WallPlaneAssociation { get; init; } = "planar_vertical_segment";
        public RectangularExtent RectangularExtent { get; init; } = new();
        public float FilledGapRatio { get; init; }
        public string CompletionReason { get; init; } = string.Empty;
        public string ReviewStatus { get; init; } = "review_required";
    }

    public static class BoardCompletion
    {
        public static bool TryComplete(
            SegmentFeatures feature,
            RandLaSegmentVote vote,
            out BoardCompletionEvidence evidence)
        {
            if (feature == null)
            {
                throw new ArgumentNullException(nameof(feature));
            }

            if (vote == null)
            {
                throw new ArgumentNullException(nameof(vote));
            }

            evidence = new BoardCompletionEvidence
            {
                SegmentIndex = feature.SegmentIndex,
                CompletionReason = "raw RandLA evidence was not a board"
            };

            if (vote.WinningRawClassId != 11 ||
                !string.Equals(vote.WinningRawClassName, "board", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!IsPlausibleWallMountedRectangle(feature))
            {
                evidence = evidence with
                {
                    CompletionReason = "board evidence failed planar wall-mounted rectangular geometry support"
                };
                return false;
            }

            float filledGapRatio = Math.Clamp(1f - Math.Clamp(vote.CoverageRatio, 0f, 1f), 0f, 1f);
            evidence = new BoardCompletionEvidence
            {
                SegmentIndex = feature.SegmentIndex,
                RectangularExtent = new RectangularExtent
                {
                    MinX = feature.MinX,
                    MinY = feature.MinY,
                    MinZ = feature.MinZ,
                    MaxX = feature.MaxX,
                    MaxY = feature.MaxY,
                    MaxZ = feature.MaxZ
                },
                FilledGapRatio = filledGapRatio,
                CompletionReason = "raw RandLA board evidence seeded deterministic rectangular wall-plane completion",
                ReviewStatus = "completed_for_review"
            };
            return true;
        }

        private static bool IsPlausibleWallMountedRectangle(SegmentFeatures feature)
        {
            float width = MathF.Max(MathF.Max(0f, feature.SizeX), MathF.Max(0f, feature.SizeY));
            float thickness = MathF.Min(MathF.Max(0f, feature.SizeX), MathF.Max(0f, feature.SizeY));
            float height = MathF.Max(0f, feature.SizeZ);

            return feature.Planarity >= 0.35f &&
                   feature.Verticality >= 0.35f &&
                   height >= 0.25f &&
                   width >= 0.35f &&
                   thickness <= MathF.Max(0.20f, width * 0.35f);
        }
    }
}
