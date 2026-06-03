using System;
using System.Globalization;
using System.IO;
using Microsoft.AspNetCore.Http;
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
        public bool RunSegmentClassification { get; init; } = true;
        public bool WriteFeatureCsv { get; init; } = true;
        public string AreaName { get; init; } = string.Empty;
        public string RoomName { get; init; } = string.Empty;

        public static CreateJobRequest FromForm(IFormCollection form, string inputFilePath = "")
        {
            string Read(string key)
            {
                return form.TryGetValue(key, out var value) ? value.ToString() : string.Empty;
            }

            bool ReadBool(string key, bool fallback)
            {
                string value = Read(key);
                return string.IsNullOrWhiteSpace(value)
                    ? fallback
                    : bool.TryParse(value, out bool parsed) ? parsed : fallback;
            }

            int ReadInt(string key, int fallback)
            {
                string value = Read(key);
                return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                    ? parsed
                    : fallback;
            }

            float ReadFloat(string key, float fallback)
            {
                string value = Read(key);
                return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                    ? parsed
                    : fallback;
            }

            return new CreateJobRequest
            {
                InputFilePath = string.IsNullOrWhiteSpace(inputFilePath) ? Read(nameof(InputFilePath)) : inputFilePath,
                DensityMode = string.IsNullOrWhiteSpace(Read(nameof(DensityMode))) ? "voxelgrid" : Read(nameof(DensityMode)),
                VoxelSize = ReadFloat(nameof(VoxelSize), 0.02f),
                MinimumDistance = ReadFloat(nameof(MinimumDistance), 0.025f),
                SorEnabled = ReadBool(nameof(SorEnabled), false),
                SorMeanK = ReadInt(nameof(SorMeanK), 20),
                SorStddevMultiplier = ReadFloat(nameof(SorStddevMultiplier), 2.0f),
                DbscanEnabled = ReadBool(nameof(DbscanEnabled), false),
                DbscanEps = ReadFloat(nameof(DbscanEps), 0.12f),
                DbscanMinPoints = ReadInt(nameof(DbscanMinPoints), 4),
                NormalK = ReadInt(nameof(NormalK), 20),
                SegmentK = ReadInt(nameof(SegmentK), 30),
                SegmentAngleDegrees = ReadFloat(nameof(SegmentAngleDegrees), 5.0f),
                SegmentMinSize = ReadInt(nameof(SegmentMinSize), 50),
                SegmentMaxSize = ReadInt(nameof(SegmentMaxSize), 1_000_000),
                CurvatureThreshold = ReadFloat(nameof(CurvatureThreshold), 0.05f),
                PostAssignEnabled = ReadBool(nameof(PostAssignEnabled), false),
                PostAssignNeighborK = ReadInt(nameof(PostAssignNeighborK), 12),
                PostAssignMinNormalDot = ReadFloat(nameof(PostAssignMinNormalDot), 0.88f),
                PostAssignFallbackToNearest = ReadBool(nameof(PostAssignFallbackToNearest), false),
                EnablePca = ReadBool(nameof(EnablePca), true),
                ParallelizePca = ReadBool(nameof(ParallelizePca), false),
                RunSegmentClassification = ReadBool(nameof(RunSegmentClassification), true),
                WriteFeatureCsv = ReadBool(nameof(WriteFeatureCsv), true),
                AreaName = Read(nameof(AreaName)),
                RoomName = Read(nameof(RoomName))
            };
        }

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
