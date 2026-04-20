using PointCloudEngine.Pipeline;

namespace PointCloudPipeline.Api.Jobs
{
    public sealed class CreateJobRequest
    {
        public string InputFilePath { get; init; } = string.Empty;
        public string DensityMode { get; init; } = "voxelgrid";
        public float VoxelSize { get; init; } = 0.05f;
        public float MinimumDistance { get; init; } = 0.025f;
        public int NormalK { get; init; } = 20;
        public int SegmentK { get; init; } = 30;
        public float SegmentAngleDegrees { get; init; } = 5.0f;
        public int SegmentMinSize { get; init; } = 50;
        public int SegmentMaxSize { get; init; } = 1_000_000;
        public float CurvatureThreshold { get; init; } = 0.05f;
        public bool EnablePca { get; init; } = true;
        public bool ParallelizePca { get; init; }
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
                    MinimumDistance = MinimumDistance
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
                    CurvatureThreshold = CurvatureThreshold
                },
                FeatureExtraction = new FeatureExtractionConfig
                {
                    EnablePcaFeatureExtraction = EnablePca,
                    ParallelizePca = ParallelizePca
                },
                OutputArtifacts = new OutputArtifactConfig
                {
                    WriteFilteredCloud = true,
                    WriteNormals = true,
                    WriteSegments = true,
                    WriteFeatureCsv = WriteFeatureCsv
                }
            };
        }
    }
}
