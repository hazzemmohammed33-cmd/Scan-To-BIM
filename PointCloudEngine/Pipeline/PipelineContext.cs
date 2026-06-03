using System;
using System.Collections.Generic;
using System.IO;
using PointCloudEngine.Classification;
using PointCloudEngine.Features;
using PointCloudEngine.Models;
using PointCloudEngine.Normals;

namespace PointCloudEngine.Pipeline
{
    public sealed class PipelineContext
    {
        public sealed class StageExecutionMetric
        {
            public required string StageName { get; init; }
            public long DurationMs { get; init; }
            public int InputPoints { get; init; }
            public int OutputPoints { get; init; }
            public long MemoryBeforeBytes { get; init; }
            public long MemoryAfterBytes { get; init; }
        }

        public PipelineContext(PipelineConfig config, IPipelineLogger logger)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public PipelineConfig Config { get; }
        public IPipelineLogger Logger { get; }

        public PointCloud? InputCloud { get; set; }
        public PointCloud? ReducedCloud { get; set; }
        public KdTree? ReducedCloudSpatialIndex { get; set; }
        public List<PointWithNormal>? PointsWithNormals { get; set; }
        public List<SegmentCluster>? Segments { get; set; }
        public int[]? ReducedPointSegmentAssignments { get; set; }
        public IReadOnlyList<SegmentFeatures>? SegmentFeatures { get; set; }
        public IReadOnlyList<SegmentClassification>? SegmentClassifications { get; set; }
        public DenseSemanticField? DenseSemanticField { get; set; }
        public SceneInteropBundle? SceneBundle { get; set; }
        public RandLaScenePrediction? RandLaPrediction { get; set; }
        public string? ReducedCloudArtifactPath { get; set; }
        public string? PreflightReportPath { get; set; }
        public string? IngestReportPath { get; set; }
        public string? CleaningReportPath { get; set; }
        public string? RegistrationReportPath { get; set; }
        public string? LayoutCandidatesPath { get; set; }
        public string? LayoutGraphPath { get; set; }
        public string? SpaceCandidatesPath { get; set; }
        public string? OpeningCandidatesPath { get; set; }
        public string? DoorCompletionPath { get; set; }
        public string? HvacFitsPath { get; set; }
        public string? BimHandoffPath { get; set; }
        public string? IfcExportPath { get; set; }
        public string? RevitBimQaPath { get; set; }

        /// <summary>Set by <c>PipelineRunner</c> after optional RandLA worker health checks / auto-launch.</summary>
        public bool SidecarAvailable { get; set; }
        public string? SidecarBackend { get; set; }
        public string? ActiveCheckpointArea { get; set; }
        public string? ActiveCheckpointSnapshot { get; set; }
        public bool LearnedInferenceDegraded { get; set; }
        public string? LearnedInferenceDegradedReason { get; set; }
        public bool TierADisabledForRun { get; set; }
        public int TierAConsecutiveFailures { get; set; }
        public bool DenseBimNetUnavailableForRun { get; set; }

        public List<StageExecutionMetric> StageMetrics { get; } = new();

        public string ArtifactBaseName => Path.GetFileNameWithoutExtension(Config.InputFilePath);

        public string ResolveArtifactPath(string suffix)
        {
            string normalizedOutputDirectory = Path.GetFullPath(Config.OutputDirectory);
            Directory.CreateDirectory(normalizedOutputDirectory);

            string candidatePath = Path.GetFullPath(
                Path.Combine(normalizedOutputDirectory, $"{ArtifactBaseName}_{suffix}"));

            if (!candidatePath.StartsWith(normalizedOutputDirectory, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Resolved artifact path escaped output directory: {candidatePath}");
            }

            return candidatePath;
        }

        public KdTree GetOrCreateReducedCloudSpatialIndex()
        {
            if (ReducedCloud == null)
                throw new InvalidOperationException("ReducedCloud must exist before creating a spatial index.");

            if (ReducedCloudSpatialIndex == null)
            {
                ReducedCloudSpatialIndex = new KdTree();
                ReducedCloudSpatialIndex.Build(ReducedCloud.Points);
            }

            return ReducedCloudSpatialIndex;
        }

        public int GetCurrentPointCount()
        {
            if (Segments != null)
            {
                int total = 0;
                for (int i = 0; i < Segments.Count; i++)
                {
                    total += Segments[i].Count;
                }

                return total;
            }

            if (PointsWithNormals != null)
                return PointsWithNormals.Count;
            if (ReducedCloud != null)
                return ReducedCloud.Count;
            if (InputCloud != null)
                return InputCloud.Count;

            return 0;
        }
    }
}
