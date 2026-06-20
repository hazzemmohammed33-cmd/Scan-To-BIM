using System;
using System.Collections.Generic;
using System.Linq;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Bim
{
    internal sealed record DoorGapEvidence
    {
        public required string HostSide { get; init; }
        public required float[] Minimum { get; init; }
        public required float[] Maximum { get; init; }
        public required string Method { get; init; }
        public required float Confidence { get; init; }
        public required IReadOnlyList<int> SourceSegmentIndexes { get; init; }
        public float InteriorOccupancyRatio { get; init; }
        public float LeftJambCoverageRatio { get; init; }
        public float RightJambCoverageRatio { get; init; }
        public float LintelCoverageRatio { get; init; }

        public bool AxisIsX => HostSide is "south" or "north";
        public float AxisStart => AxisIsX ? Minimum[0] : Minimum[1];
        public float AxisEnd => AxisIsX ? Maximum[0] : Maximum[1];
        public float AxisCenter => (AxisStart + AxisEnd) * 0.5f;
    }

    internal sealed record DoorSegmentGapResolution
    {
        public DoorGapEvidence? Gap { get; init; }
        public required string Status { get; init; }
        public string? Reason { get; init; }
    }

    internal sealed class DoorOpeningEvidenceResolution
    {
        public IReadOnlyDictionary<int, DoorSegmentGapResolution> SegmentResolutions { get; init; } =
            new Dictionary<int, DoorSegmentGapResolution>();
        public IReadOnlyList<DoorGapEvidence> SyntheticGaps { get; init; } =
            Array.Empty<DoorGapEvidence>();
        public string Status { get; init; } = "unavailable";
        public string? Reason { get; init; }
    }

    /// <summary>
    /// Resolves door openings from negative space on the normalized room boundary.
    /// Visible door leaves are used only to select the correct wall gap and swing
    /// direction; their displaced centroid is never treated as the opening center.
    /// </summary>
    internal static class DoorOpeningEvidenceResolver
    {
        public static DoorOpeningEvidenceResolution Resolve(
            PipelineContext context,
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyList<SegmentClassification> classifications,
            RevitTopologyTolerances tolerances)
        {
            if (!tolerances.DoorGapDetectionEnabled)
            {
                return Unavailable("disabled_by_project_context");
            }

            PointCloud? cloud = context.ReducedCloud;
            if (cloud == null || cloud.Count == 0)
            {
                return Unavailable("reduced_cloud_unavailable");
            }

            var featureBySegment = features.ToDictionary(item => item.SegmentIndex);
            if (!TryBuildShell(
                    classifications,
                    featureBySegment,
                    out ShellBounds shell,
                    out string shellReason))
            {
                return Unavailable(shellReason);
            }

            WallGrid[] grids = WallPlane.All(shell)
                .Select(plane => WallGrid.Build(cloud.Points, plane, shell, tolerances))
                .ToArray();
            var classificationBySegment = classifications.ToDictionary(item => item.SegmentIndex);
            List<DoorGapEvidence> detectedGaps = grids
                .SelectMany(grid => DetectNegativeSpaceGaps(
                    grid,
                    features,
                    classificationBySegment,
                    shell,
                    tolerances))
                .OrderBy(item => item.HostSide, StringComparer.Ordinal)
                .ThenBy(item => item.AxisStart)
                .ToList();

            var segmentResolutions = new Dictionary<int, DoorSegmentGapResolution>();
            var matchedGaps = new HashSet<DoorGapEvidence>();
            foreach (SegmentClassification classification in classifications
                         .Where(item => item.Label == SegmentLabel.Door)
                         .OrderBy(item => item.SegmentIndex))
            {
                if (!featureBySegment.TryGetValue(
                        classification.SegmentIndex,
                        out SegmentFeatures? feature))
                {
                    continue;
                }

                DoorSegmentGapResolution resolution = ResolveDoorSegment(
                    classification.SegmentIndex,
                    feature,
                    grids,
                    detectedGaps,
                    shell,
                    tolerances);
                segmentResolutions[classification.SegmentIndex] = resolution;
                if (resolution.Gap != null && detectedGaps.Contains(resolution.Gap))
                {
                    matchedGaps.Add(resolution.Gap);
                }
            }

            DoorGapEvidence[] syntheticGaps = detectedGaps
                .Where(gap => !matchedGaps.Contains(gap))
                .ToArray();
            return new DoorOpeningEvidenceResolution
            {
                SegmentResolutions = segmentResolutions,
                SyntheticGaps = syntheticGaps,
                Status = "available"
            };
        }

        private static DoorOpeningEvidenceResolution Unavailable(string reason) =>
            new()
            {
                Status = "unavailable",
                Reason = reason
            };

        private static bool TryBuildShell(
            IReadOnlyList<SegmentClassification> classifications,
            IReadOnlyDictionary<int, SegmentFeatures> features,
            out ShellBounds shell,
            out string reason)
        {
            shell = default;
            reason = string.Empty;
            SegmentFeatures? floor = DominantSurface(
                classifications,
                features,
                SegmentLabel.Floor,
                SegmentLabel.FloorCandidate);
            SegmentFeatures? ceiling = DominantSurface(
                classifications,
                features,
                SegmentLabel.Ceiling,
                SegmentLabel.CeilingCandidate);
            if (floor == null || ceiling == null)
            {
                reason = "dominant_floor_or_ceiling_unavailable";
                return false;
            }

            float minX = Math.Max(floor.MinX, ceiling.MinX);
            float minY = Math.Max(floor.MinY, ceiling.MinY);
            float maxX = Math.Min(floor.MaxX, ceiling.MaxX);
            float maxY = Math.Min(floor.MaxY, ceiling.MaxY);
            float baseZ = floor.MaxZ;
            float topZ = ceiling.MinZ;
            if (!Finite(minX, minY, maxX, maxY, baseZ, topZ) ||
                maxX - minX < 1f ||
                maxY - minY < 1f ||
                topZ - baseZ < 1.8f)
            {
                reason = "dominant_shell_bounds_invalid";
                return false;
            }

            shell = new ShellBounds(minX, minY, maxX, maxY, baseZ, topZ);
            return true;
        }

        private static SegmentFeatures? DominantSurface(
            IEnumerable<SegmentClassification> classifications,
            IReadOnlyDictionary<int, SegmentFeatures> features,
            SegmentLabel finalLabel,
            SegmentLabel candidateLabel) =>
            classifications
                .Where(item => item.Label == finalLabel || item.Label == candidateLabel)
                .Select(item => features.TryGetValue(item.SegmentIndex, out SegmentFeatures? feature)
                    ? feature
                    : null)
                .Where(item => item != null)
                .Select(item => item!)
                .OrderByDescending(item => Math.Max(0f, item.SizeX) * Math.Max(0f, item.SizeY))
                .ThenBy(item => item.SegmentIndex)
                .FirstOrDefault();

        private static IEnumerable<DoorGapEvidence> DetectNegativeSpaceGaps(
            WallGrid grid,
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyDictionary<int, SegmentClassification> classifications,
            ShellBounds shell,
            RevitTopologyTolerances tolerances)
        {
            int minimumCells = Math.Max(
                1,
                (int)Math.Ceiling(tolerances.DoorGapMinWidthM / grid.CellSize));
            int maximumCells = Math.Max(
                minimumCells,
                (int)Math.Floor(tolerances.DoorGapMaxWidthM / grid.CellSize));
            int lowerStartRow = grid.RowForZ(
                shell.BaseZ + (float)tolerances.DoorGapFloorBandM);
            int lowerEndRow = grid.RowForZ(
                Math.Min(
                    shell.TopZ,
                    shell.BaseZ + (float)tolerances.DoorGapMinHeightM));
            float[] lowerCoverage = Enumerable.Range(0, grid.AxisCellCount)
                .Select(column => grid.ColumnCoverage(column, lowerStartRow, lowerEndRow))
                .ToArray();

            int index = 0;
            while (index < lowerCoverage.Length)
            {
                if (lowerCoverage[index] > tolerances.DoorGapMaxInteriorOccupancyRatio)
                {
                    index++;
                    continue;
                }

                int start = index;
                while (index < lowerCoverage.Length &&
                       lowerCoverage[index] <= tolerances.DoorGapMaxInteriorOccupancyRatio)
                {
                    index++;
                }
                int endExclusive = index;
                int cellCount = endExclusive - start;
                if (cellCount < minimumCells || cellCount > maximumCells)
                {
                    continue;
                }

                IntervalScore score = grid.ScoreInterval(start, endExclusive, shell, tolerances);
                if (!score.HasStrongGapEvidence(tolerances))
                {
                    continue;
                }

                float axisStart = grid.AxisAt(start);
                float axisEnd = grid.AxisAt(endExclusive);
                if (axisStart - grid.Plane.AxisMin < tolerances.OpeningCornerClearanceM ||
                    grid.Plane.AxisMax - axisEnd < tolerances.OpeningCornerClearanceM)
                {
                    continue;
                }

                float topZ = grid.ResolveLintelElevation(start, endExclusive, shell, tolerances);
                IReadOnlyList<int> sourceIndexes = SupportingSegments(
                    grid.Plane,
                    axisStart,
                    axisEnd,
                    topZ,
                    features,
                    classifications,
                    tolerances);
                yield return CreateGap(
                    grid.Plane,
                    axisStart,
                    axisEnd,
                    shell.BaseZ,
                    topZ,
                    "wall_gap_negative_space",
                    score.Confidence,
                    sourceIndexes,
                    score);
            }
        }

        private static DoorSegmentGapResolution ResolveDoorSegment(
            int segmentIndex,
            SegmentFeatures feature,
            IReadOnlyList<WallGrid> grids,
            IReadOnlyList<DoorGapEvidence> detectedGaps,
            ShellBounds shell,
            RevitTopologyTolerances tolerances)
        {
            WallGrid? grid = grids
                .Select(item => new
                {
                    Grid = item,
                    Distance = item.Plane.DistanceTo(feature)
                })
                .Where(item => item.Distance <= tolerances.OpeningHostM)
                .OrderBy(item => item.Distance)
                .ThenBy(item => item.Grid.Plane.Side, StringComparer.Ordinal)
                .Select(item => item.Grid)
                .FirstOrDefault();
            if (grid == null)
            {
                return new DoorSegmentGapResolution
                {
                    Status = "unresolved",
                    Reason = "door_leaf_not_near_room_boundary"
                };
            }

            float leafAxisStart = grid.Plane.AxisMinimum(feature);
            float leafAxisEnd = grid.Plane.AxisMaximum(feature);
            float leafAxisCenter = (leafAxisStart + leafAxisEnd) * 0.5f;
            DoorGapEvidence? detected = detectedGaps
                .Where(item => item.HostSide == grid.Plane.Side)
                .Select(item => new
                {
                    Gap = item,
                    Distance = DistanceToInterval(
                        leafAxisCenter,
                        item.AxisStart,
                        item.AxisEnd)
                })
                .Where(item => item.Distance <= tolerances.DoorGapLeafMatchM)
                .OrderBy(item => item.Distance)
                .ThenByDescending(item => item.Gap.Confidence)
                .Select(item => item.Gap)
                .FirstOrDefault();
            if (detected != null)
            {
                return new DoorSegmentGapResolution
                {
                    Gap = detected with
                    {
                        Method = "door_leaf_matched_wall_gap",
                        SourceSegmentIndexes = detected.SourceSegmentIndexes
                            .Append(segmentIndex)
                            .Distinct()
                            .OrderBy(item => item)
                            .ToArray()
                    },
                    Status = "resolved"
                };
            }

            float axisExtent = Math.Max(0f, leafAxisEnd - leafAxisStart);
            float perpendicularExtent = grid.Plane.PerpendicularExtent(feature);
            if (axisExtent >= tolerances.DoorGapMinWidthM &&
                axisExtent <= tolerances.DoorGapMaxWidthM &&
                axisExtent >= perpendicularExtent * 0.75f)
            {
                IntervalScore projectedScore = grid.ScoreMetricInterval(
                    leafAxisStart,
                    leafAxisEnd,
                    shell,
                    tolerances);
                return new DoorSegmentGapResolution
                {
                    Gap = CreateGap(
                        grid.Plane,
                        leafAxisStart,
                        leafAxisEnd,
                        shell.BaseZ,
                        Math.Min(
                            shell.TopZ,
                            shell.BaseZ + Math.Clamp(
                                feature.SizeZ,
                                (float)tolerances.DoorGapMinHeightM,
                                (float)tolerances.DoorGapMaxHeightM)),
                        "parallel_door_panel_projection",
                        Math.Max(0.55f, projectedScore.Confidence),
                        new[] { segmentIndex },
                        projectedScore),
                    Status = "resolved"
                };
            }

            float leafWidth = Math.Max(axisExtent, perpendicularExtent);
            if (leafWidth < tolerances.DoorGapMinWidthM ||
                leafWidth > tolerances.DoorGapMaxWidthM)
            {
                return new DoorSegmentGapResolution
                {
                    Status = "unresolved",
                    Reason = "door_leaf_width_outside_gap_range"
                };
            }

            DirectionalGap? left = ScoreDirectionalGap(
                grid,
                leafAxisCenter - leafWidth,
                leafAxisCenter,
                shell,
                tolerances);
            DirectionalGap? right = ScoreDirectionalGap(
                grid,
                leafAxisCenter,
                leafAxisCenter + leafWidth,
                shell,
                tolerances);
            DirectionalGap[] directionalCandidates = new[] { left, right }
                .Where(item => item.HasValue)
                .Select(item => item!.Value)
                .OrderByDescending(item => item.Score.Confidence)
                .ThenBy(item => item.AxisStart)
                .ToArray();
            if (directionalCandidates.Length == 0)
            {
                return new DoorSegmentGapResolution
                {
                    Status = "ambiguous",
                    Reason = "open_leaf_swing_direction_is_ambiguous"
                };
            }
            DirectionalGap best = directionalCandidates[0];
            DirectionalGap? alternative = directionalCandidates.Length > 1
                ? directionalCandidates[1]
                : null;
            if (best.Score.Confidence < tolerances.DoorGapDirectionalMinScore ||
                (alternative.HasValue &&
                 best.Score.Confidence - alternative.Value.Score.Confidence <
                 tolerances.DoorGapDirectionalMinMargin))
            {
                return new DoorSegmentGapResolution
                {
                    Status = "ambiguous",
                    Reason = "open_leaf_swing_direction_is_ambiguous"
                };
            }

            return new DoorSegmentGapResolution
            {
                Gap = CreateGap(
                    grid.Plane,
                    best.AxisStart,
                    best.AxisEnd,
                    shell.BaseZ,
                    Math.Min(
                        shell.TopZ,
                        shell.BaseZ + Math.Clamp(
                            feature.SizeZ,
                            (float)tolerances.DoorGapMinHeightM,
                            (float)tolerances.DoorGapMaxHeightM)),
                    "open_leaf_hinge_direction",
                    best.Score.Confidence,
                    new[] { segmentIndex },
                    best.Score),
                Status = "resolved"
            };
        }

        private static DirectionalGap? ScoreDirectionalGap(
            WallGrid grid,
            float axisStart,
            float axisEnd,
            ShellBounds shell,
            RevitTopologyTolerances tolerances)
        {
            if (axisStart < grid.Plane.AxisMin + tolerances.OpeningCornerClearanceM ||
                axisEnd > grid.Plane.AxisMax - tolerances.OpeningCornerClearanceM ||
                axisEnd <= axisStart)
            {
                return null;
            }
            return new DirectionalGap(
                axisStart,
                axisEnd,
                grid.ScoreMetricInterval(axisStart, axisEnd, shell, tolerances));
        }

        private static DoorGapEvidence CreateGap(
            WallPlane plane,
            float axisStart,
            float axisEnd,
            float baseZ,
            float topZ,
            string method,
            float confidence,
            IReadOnlyList<int> sourceIndexes,
            IntervalScore score)
        {
            float halfThickness = Math.Max(0.01f, plane.PlaneBand * 0.25f);
            float[] minimum = plane.AxisIsX
                ? new[] { axisStart, plane.Coordinate - halfThickness, baseZ }
                : new[] { plane.Coordinate - halfThickness, axisStart, baseZ };
            float[] maximum = plane.AxisIsX
                ? new[] { axisEnd, plane.Coordinate + halfThickness, topZ }
                : new[] { plane.Coordinate + halfThickness, axisEnd, topZ };
            return new DoorGapEvidence
            {
                HostSide = plane.Side,
                Minimum = minimum,
                Maximum = maximum,
                Method = method,
                Confidence = Math.Clamp(confidence, 0f, 0.99f),
                SourceSegmentIndexes = sourceIndexes,
                InteriorOccupancyRatio = score.InteriorOccupancy,
                LeftJambCoverageRatio = score.LeftJambCoverage,
                RightJambCoverageRatio = score.RightJambCoverage,
                LintelCoverageRatio = score.LintelCoverage
            };
        }

        private static IReadOnlyList<int> SupportingSegments(
            WallPlane plane,
            float axisStart,
            float axisEnd,
            float topZ,
            IReadOnlyList<SegmentFeatures> features,
            IReadOnlyDictionary<int, SegmentClassification> classifications,
            RevitTopologyTolerances tolerances) =>
            features
                .Where(feature =>
                    classifications.TryGetValue(
                        feature.SegmentIndex,
                        out SegmentClassification? classification) &&
                    IsWallEvidence(classification.Label) &&
                    plane.DistanceTo(feature) <= tolerances.DoorGapPlaneBandM * 2.0 &&
                    plane.AxisMaximum(feature) >= axisStart - tolerances.DoorGapJambProbeM &&
                    plane.AxisMinimum(feature) <= axisEnd + tolerances.DoorGapJambProbeM &&
                    feature.MaxZ >= topZ - tolerances.DoorGapLintelProbeM)
                .Select(feature => feature.SegmentIndex)
                .OrderBy(index => index)
                .ToArray();

        private static bool IsWallEvidence(SegmentLabel label) =>
            label is SegmentLabel.Wall or
                SegmentLabel.WallCandidate or
                SegmentLabel.FinishSurface or
                SegmentLabel.FinishSurfaceCandidate;

        private static float DistanceToInterval(float value, float start, float end) =>
            value < start ? start - value : value > end ? value - end : 0f;

        private static bool Finite(params float[] values) =>
            values.All(value => !float.IsNaN(value) && !float.IsInfinity(value));

        private readonly record struct ShellBounds(
            float MinX,
            float MinY,
            float MaxX,
            float MaxY,
            float BaseZ,
            float TopZ);

        private readonly record struct DirectionalGap(
            float AxisStart,
            float AxisEnd,
            IntervalScore Score);

        private readonly record struct IntervalScore(
            float InteriorOccupancy,
            float LeftJambCoverage,
            float RightJambCoverage,
            float LintelCoverage,
            float Confidence)
        {
            public bool HasStrongGapEvidence(RevitTopologyTolerances tolerances) =>
                InteriorOccupancy <= tolerances.DoorGapMaxInteriorOccupancyRatio &&
                LeftJambCoverage >= tolerances.DoorGapMinJambCoverageRatio &&
                RightJambCoverage >= tolerances.DoorGapMinJambCoverageRatio &&
                LintelCoverage >= tolerances.DoorGapMinLintelCoverageRatio;
        }

        private readonly record struct WallPlane(
            string Side,
            bool AxisIsX,
            float Coordinate,
            float AxisMin,
            float AxisMax,
            float PlaneBand)
        {
            public static WallPlane[] All(ShellBounds shell) =>
                new[]
                {
                    new WallPlane("south", true, shell.MinY, shell.MinX, shell.MaxX, 0f),
                    new WallPlane("north", true, shell.MaxY, shell.MinX, shell.MaxX, 0f),
                    new WallPlane("west", false, shell.MinX, shell.MinY, shell.MaxY, 0f),
                    new WallPlane("east", false, shell.MaxX, shell.MinY, shell.MaxY, 0f)
                };

            public WallPlane WithBand(float band) => this with { PlaneBand = band };

            public float Axis(Point3D point) => AxisIsX ? point.X : point.Y;
            public float Perpendicular(Point3D point) => AxisIsX ? point.Y : point.X;
            public float AxisMinimum(SegmentFeatures feature) =>
                AxisIsX ? feature.MinX : feature.MinY;
            public float AxisMaximum(SegmentFeatures feature) =>
                AxisIsX ? feature.MaxX : feature.MaxY;
            public float PerpendicularExtent(SegmentFeatures feature) =>
                AxisIsX ? feature.SizeY : feature.SizeX;
            public float DistanceTo(SegmentFeatures feature)
            {
                float minimum = AxisIsX ? feature.MinY : feature.MinX;
                float maximum = AxisIsX ? feature.MaxY : feature.MaxX;
                if (minimum <= Coordinate && Coordinate <= maximum)
                {
                    return 0f;
                }
                return Math.Min(Math.Abs(minimum - Coordinate), Math.Abs(maximum - Coordinate));
            }
        }

        private sealed class WallGrid
        {
            private readonly int[,] _counts;
            private readonly int _minimumPointsPerCell;
            private readonly float _baseZ;

            private WallGrid(
                WallPlane plane,
                float cellSize,
                int axisCellCount,
                int heightCellCount,
                int minimumPointsPerCell,
                float baseZ)
            {
                Plane = plane;
                CellSize = cellSize;
                AxisCellCount = axisCellCount;
                HeightCellCount = heightCellCount;
                _minimumPointsPerCell = minimumPointsPerCell;
                _baseZ = baseZ;
                _counts = new int[axisCellCount, heightCellCount];
            }

            public WallPlane Plane { get; }
            public float CellSize { get; }
            public int AxisCellCount { get; }
            public int HeightCellCount { get; }

            public static WallGrid Build(
                IReadOnlyList<Point3D> points,
                WallPlane plane,
                ShellBounds shell,
                RevitTopologyTolerances tolerances)
            {
                float cellSize = (float)tolerances.DoorGapGridM;
                WallPlane effectivePlane = plane.WithBand((float)tolerances.DoorGapPlaneBandM);
                int axisCells = Math.Max(
                    1,
                    (int)Math.Ceiling((effectivePlane.AxisMax - effectivePlane.AxisMin) / cellSize));
                int heightCells = Math.Max(
                    1,
                    (int)Math.Ceiling((shell.TopZ - shell.BaseZ) / cellSize));
                var grid = new WallGrid(
                    effectivePlane,
                    cellSize,
                    axisCells,
                    heightCells,
                    tolerances.DoorGapMinPointsPerCell,
                    shell.BaseZ);
                foreach (Point3D point in points)
                {
                    if (Math.Abs(effectivePlane.Perpendicular(point) - effectivePlane.Coordinate) >
                            effectivePlane.PlaneBand ||
                        point.Z < shell.BaseZ ||
                        point.Z > shell.TopZ)
                    {
                        continue;
                    }
                    float axis = effectivePlane.Axis(point);
                    if (axis < effectivePlane.AxisMin || axis > effectivePlane.AxisMax)
                    {
                        continue;
                    }
                    int column = Math.Clamp(
                        (int)((axis - effectivePlane.AxisMin) / cellSize),
                        0,
                        axisCells - 1);
                    int row = Math.Clamp(
                        (int)((point.Z - shell.BaseZ) / cellSize),
                        0,
                        heightCells - 1);
                    grid._counts[column, row]++;
                }
                return grid;
            }

            public int RowForZ(float z) => Math.Clamp(
                (int)Math.Floor((z - _baseZ) / CellSize),
                0,
                HeightCellCount);

            public float AxisAt(int cellBoundary) =>
                Plane.AxisMin + Math.Clamp(cellBoundary, 0, AxisCellCount) * CellSize;

            public float ColumnCoverage(int column, int startRow, int endRow)
            {
                int start = Math.Clamp(startRow, 0, HeightCellCount - 1);
                int end = Math.Clamp(endRow, start + 1, HeightCellCount);
                int occupied = 0;
                for (int row = start; row < end; row++)
                {
                    if (Occupied(column, row))
                    {
                        occupied++;
                    }
                }
                return (float)occupied / (end - start);
            }

            public IntervalScore ScoreMetricInterval(
                float axisStart,
                float axisEnd,
                ShellBounds shell,
                RevitTopologyTolerances tolerances)
            {
                int start = Math.Clamp(
                    (int)Math.Floor((axisStart - Plane.AxisMin) / CellSize),
                    0,
                    AxisCellCount - 1);
                int end = Math.Clamp(
                    (int)Math.Ceiling((axisEnd - Plane.AxisMin) / CellSize),
                    start + 1,
                    AxisCellCount);
                return ScoreInterval(start, end, shell, tolerances);
            }

            public IntervalScore ScoreInterval(
                int start,
                int endExclusive,
                ShellBounds shell,
                RevitTopologyTolerances tolerances)
            {
                int lowerStart = RowForZ(
                    shell.BaseZ + (float)tolerances.DoorGapFloorBandM);
                int lowerEnd = RowForZ(
                    Math.Min(
                        shell.TopZ,
                        shell.BaseZ + (float)tolerances.DoorGapMinHeightM));
                float interior = AverageColumnCoverage(
                    start,
                    endExclusive,
                    lowerStart,
                    lowerEnd);
                int jambCells = Math.Max(
                    1,
                    (int)Math.Ceiling(tolerances.DoorGapJambProbeM / CellSize));
                float leftJamb = AverageColumnCoverage(
                    Math.Max(0, start - jambCells),
                    start,
                    lowerStart,
                    lowerEnd);
                float rightJamb = AverageColumnCoverage(
                    endExclusive,
                    Math.Min(AxisCellCount, endExclusive + jambCells),
                    lowerStart,
                    lowerEnd);
                int lintelStart = RowForZ(
                    Math.Min(
                        shell.TopZ,
                        shell.BaseZ + (float)tolerances.DoorGapMinHeightM));
                int lintelEnd = RowForZ(
                    Math.Min(
                        shell.TopZ,
                        shell.BaseZ + (float)tolerances.DoorGapMaxHeightM));
                float lintel = MaximumRowCoverage(
                    start,
                    endExclusive,
                    lintelStart,
                    lintelEnd);
                float confidence = Math.Clamp(
                    (1f - interior) * 0.45f +
                    leftJamb * 0.20f +
                    rightJamb * 0.20f +
                    lintel * 0.15f,
                    0f,
                    0.99f);
                return new IntervalScore(
                    interior,
                    leftJamb,
                    rightJamb,
                    lintel,
                    confidence);
            }

            public float ResolveLintelElevation(
                int start,
                int endExclusive,
                ShellBounds shell,
                RevitTopologyTolerances tolerances)
            {
                int first = RowForZ(
                    shell.BaseZ + (float)tolerances.DoorGapMinHeightM);
                int last = RowForZ(
                    Math.Min(
                        shell.TopZ,
                        shell.BaseZ + (float)tolerances.DoorGapMaxHeightM));
                for (int row = first; row < last; row++)
                {
                    if (RowCoverage(start, endExclusive, row) >=
                        tolerances.DoorGapMinLintelCoverageRatio)
                    {
                        return Math.Clamp(
                            shell.BaseZ + row * CellSize,
                            shell.BaseZ + (float)tolerances.DoorGapMinHeightM,
                            Math.Min(
                                shell.TopZ,
                                shell.BaseZ + (float)tolerances.DoorGapMaxHeightM));
                    }
                }
                return Math.Min(
                    shell.TopZ,
                    shell.BaseZ + (float)tolerances.DoorGapMinHeightM);
            }

            private float AverageColumnCoverage(
                int startColumn,
                int endColumn,
                int startRow,
                int endRow)
            {
                if (endColumn <= startColumn)
                {
                    return 0f;
                }
                float total = 0f;
                for (int column = startColumn; column < endColumn; column++)
                {
                    total += ColumnCoverage(column, startRow, endRow);
                }
                return total / (endColumn - startColumn);
            }

            private float MaximumRowCoverage(
                int startColumn,
                int endColumn,
                int startRow,
                int endRow)
            {
                float maximum = 0f;
                for (int row = startRow; row < endRow; row++)
                {
                    maximum = Math.Max(maximum, RowCoverage(startColumn, endColumn, row));
                }
                return maximum;
            }

            private float RowCoverage(int startColumn, int endColumn, int row)
            {
                if (endColumn <= startColumn || row < 0 || row >= HeightCellCount)
                {
                    return 0f;
                }
                int occupied = 0;
                for (int column = startColumn; column < endColumn; column++)
                {
                    if (Occupied(column, row))
                    {
                        occupied++;
                    }
                }
                return (float)occupied / (endColumn - startColumn);
            }

            private bool Occupied(int column, int row) =>
                _counts[column, row] >= _minimumPointsPerCell;
        }
    }
}
