using System;
using System.IO;
using PointCloudEngine.Pipeline;

namespace PointCloudPipeline.Api.Jobs
{
    public sealed class CreateJobRequest
    {
        public string InputFilePath { get; init; } = string.Empty;
        public string DensityMode { get; init; } = "voxelgrid";
        public float VoxelSize { get; init; } = 0.02f;
        public float MinimumDistance { get; init; } = 0.025f;
        public bool SorEnabled { get; init; }
        public int SorMeanK { get; init; } = 20;
        public float SorStddevMultiplier { get; init; } = 2.0f;
        public bool DbscanEnabled { get; init; }
        public float DbscanEps { get; init; } = 0.12f;
        public int DbscanMinPoints { get; init; } = 4;
        public int NormalK { get; init; } = 20;
        public int SegmentK { get; init; } = 30;
        public float SegmentAngleDegrees { get; init; } = 5.0f;
        public int SegmentMinSize { get; init; } = 50;
        public int SegmentMaxSize { get; init; } = 1_000_000;
        public float CurvatureThreshold { get; init; } = 0.05f;
        public bool PostAssignEnabled { get; init; }
        public int PostAssignNeighborK { get; init; } = 12;
        public float PostAssignMinNormalDot { get; init; } = 0.88f;
        public bool PostAssignFallbackToNearest { get; init; }
        public bool EnablePca { get; init; } = true;
        public bool ParallelizePca { get; init; }
        public bool RunSegmentClassification { get; init; }
        public bool WriteFeatureCsv { get; init; } = true;

        public PipelineConfig ToPipelineConfig(string normalizedInputPath, string outputDirectory)
        {
            DensityReductionMode mode = DensityMode.Equals("hybrid", StringComparison.OrdinalIgnoreCase)
                ? DensityReductionMode.Hybrid
                : DensityReductionMode.VoxelGrid;

            return new PipelineConfig
            {
                InputFilePath = normalizedInputPath,
                OutputDirectory = Path.GetFullPath(outputDirectory),
                DensityReduction = new DensityReductionConfig
                {
                    Mode = mode,
                    VoxelSize = VoxelSize,
                    MinimumDistance = MinimumDistance,
                    SorEnabled = SorEnabled,
                    SorMeanK = SorMeanK,
                    SorStddevMultiplier = SorStddevMultiplier
                },
                NormalEstimation = new NormalEstimationConfig
                {
                    KNeighbors = NormalK
                },
                RegionGrowing = new RegionGrowingConfig
                {
                    KNeighbors = SegmentK,
                    AngleThresholdDegrees = SegmentAngleDegrees,
                    MinClusterSize = SegmentMinSize,
                    MaxClusterSize = SegmentMaxSize,
                    CurvatureThreshold = CurvatureThreshold,
                    PostAssignEnabled = PostAssignEnabled,
                    PostAssignNeighborK = PostAssignNeighborK,
                    PostAssignMinNormalDot = PostAssignMinNormalDot,
                    PostAssignFallbackToNearest = PostAssignFallbackToNearest
                },
                SpatialFiltering = new SpatialFilteringConfig
                {
                    DbscanEnabled = DbscanEnabled,
                    DbscanEps = DbscanEps,
                    DbscanMinPoints = DbscanMinPoints
                },
                FeatureExtraction = new FeatureExtractionConfig
                {
                    EnablePcaFeatureExtraction = EnablePca,
                    ParallelizePca = ParallelizePca,
                    RunSegmentClassification = RunSegmentClassification
                },
                OutputArtifacts = new OutputArtifactConfig
                {
                    WriteFilteredCloud = true,
                    WriteNormals = true,
                    WriteSegments = true,
                    WriteFeatureCsv = WriteFeatureCsv
                },
                Sidecar = new SidecarConfig(),
                TierAConfidenceThreshold = 0.75f,
                ExportMode = ExportMode.Ifc
            };
        }
    }
}
