using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace PointCloudEngine.Pipeline
{
    public enum DensityReductionMode
    {
        VoxelGrid = 0,
        Hybrid = 1
    }

    public sealed class PipelineConfig
    {
        public required string InputFilePath { get; init; }
        public string OutputDirectory { get; init; } = Directory.GetCurrentDirectory();
        public DensityReductionConfig DensityReduction { get; init; } = new();
        public NormalEstimationConfig NormalEstimation { get; init; } = new();
        public RegionGrowingConfig RegionGrowing { get; init; } = new();
        public FeatureExtractionConfig FeatureExtraction { get; init; } = new();
        public OutputArtifactConfig OutputArtifacts { get; init; } = new();

        public static PipelineConfig FromArgs(string[] args, string defaultInputPath)
        {
            var positional = new List<string>();

            DensityReductionMode densityMode = DensityReductionMode.VoxelGrid;
            float voxelSize = 0.05f;
            float minimumDistance = 0.025f;
            int normalK = 20;
            int segmentK = 30;
            float segmentAngle = 5.0f;
            int segmentMinSize = 50;
            int segmentMaxSize = 1_000_000;
            float curvatureThreshold = 0.05f;
            bool enablePca = true;
            bool parallelizePca = false;
            bool writeFiltered = true;
            bool writeNormals = true;
            bool writeSegments = true;
            bool writeFeatureCsv = false;
            string outputDirectory = Directory.GetCurrentDirectory();

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                switch (arg)
                {
                    case "--hybrid":
                        densityMode = DensityReductionMode.Hybrid;
                        break;
                    case "--density-mode":
                        densityMode = ParseDensityMode(ReadNext(args, ref i, arg));
                        break;
                    case "--min-distance":
                        minimumDistance = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--normal-k":
                        normalK = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-k":
                        segmentK = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-angle":
                        segmentAngle = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-min-size":
                        segmentMinSize = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-max-size":
                        segmentMaxSize = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--curvature-threshold":
                        curvatureThreshold = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--output-dir":
                        outputDirectory = ReadNext(args, ref i, arg);
                        break;
                    case "--skip-pca":
                        enablePca = false;
                        break;
                    case "--parallel-pca":
                        parallelizePca = true;
                        break;
                    case "--no-artifacts":
                        writeFiltered = false;
                        writeNormals = false;
                        writeSegments = false;
                        writeFeatureCsv = false;
                        break;
                    case "--write-feature-csv":
                        writeFeatureCsv = true;
                        break;
                    default:
                        if (arg.StartsWith("--", StringComparison.Ordinal))
                        {
                            throw new ArgumentException($"Unknown argument: {arg}");
                        }

                        positional.Add(arg);
                        break;
                }
            }

            string inputFile = positional.Count >= 1 ? positional[0] : defaultInputPath;
            if (positional.Count >= 2)
            {
                voxelSize = ParseFloat(positional[1], "voxelSize");
            }

            ValidateRanges(
                voxelSize,
                minimumDistance,
                normalK,
                segmentK,
                segmentAngle,
                segmentMinSize,
                segmentMaxSize,
                curvatureThreshold);

            string normalizedInput = NormalizeInputFilePath(inputFile);
            string normalizedOutputDirectory = NormalizeOutputDirectory(outputDirectory);

            return new PipelineConfig
            {
                InputFilePath = normalizedInput,
                OutputDirectory = normalizedOutputDirectory,
                DensityReduction = new DensityReductionConfig
                {
                    Mode = densityMode,
                    VoxelSize = voxelSize,
                    MinimumDistance = minimumDistance
                },
                NormalEstimation = new NormalEstimationConfig
                {
                    KNeighbors = normalK
                },
                RegionGrowing = new RegionGrowingConfig
                {
                    KNeighbors = segmentK,
                    AngleThresholdDegrees = segmentAngle,
                    MinClusterSize = segmentMinSize,
                    MaxClusterSize = segmentMaxSize,
                    CurvatureThreshold = curvatureThreshold
                },
                FeatureExtraction = new FeatureExtractionConfig
                {
                    EnablePcaFeatureExtraction = enablePca,
                    ParallelizePca = parallelizePca
                },
                OutputArtifacts = new OutputArtifactConfig
                {
                    WriteFilteredCloud = writeFiltered,
                    WriteNormals = writeNormals,
                    WriteSegments = writeSegments,
                    WriteFeatureCsv = writeFeatureCsv
                }
            };
        }

        private static string ReadNext(string[] args, ref int index, string optionName)
        {
            if (index + 1 >= args.Length)
            {
                throw new ArgumentException($"Missing value for {optionName}.");
            }

            index++;
            return args[index];
        }

        private static float ParseFloat(string value, string optionName)
        {
            if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                throw new ArgumentException($"Invalid numeric value for {optionName}: '{value}'.");
            }

            return parsed;
        }

        private static int ParseInt(string value, string optionName)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                throw new ArgumentException($"Invalid integer value for {optionName}: '{value}'.");
            }

            return parsed;
        }

        private static DensityReductionMode ParseDensityMode(string value)
        {
            if (value.Equals("voxel", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("voxelgrid", StringComparison.OrdinalIgnoreCase))
            {
                return DensityReductionMode.VoxelGrid;
            }

            if (value.Equals("hybrid", StringComparison.OrdinalIgnoreCase))
            {
                return DensityReductionMode.Hybrid;
            }

            throw new ArgumentException($"Unknown density reduction mode: {value}");
        }

        private static void ValidateRanges(
            float voxelSize,
            float minimumDistance,
            int normalK,
            int segmentK,
            float segmentAngle,
            int segmentMinSize,
            int segmentMaxSize,
            float curvatureThreshold)
        {
            if (voxelSize <= 0f)
                throw new ArgumentException("voxelSize must be greater than 0.");
            if (minimumDistance <= 0f)
                throw new ArgumentException("--min-distance must be greater than 0.");
            if (normalK <= 0)
                throw new ArgumentException("--normal-k must be greater than 0.");
            if (segmentK <= 0)
                throw new ArgumentException("--segment-k must be greater than 0.");
            if (segmentAngle <= 0f || segmentAngle > 180f)
                throw new ArgumentException("--segment-angle must be in the range (0, 180].");
            if (segmentMinSize <= 0)
                throw new ArgumentException("--segment-min-size must be greater than 0.");
            if (segmentMaxSize < segmentMinSize)
                throw new ArgumentException("--segment-max-size must be greater than or equal to --segment-min-size.");
            if (curvatureThreshold < 0f || curvatureThreshold > 1f)
                throw new ArgumentException("--curvature-threshold must be in the range [0, 1].");
        }

        private static string NormalizeInputFilePath(string inputFilePath)
        {
            if (string.IsNullOrWhiteSpace(inputFilePath))
            {
                throw new ArgumentException("Input file path cannot be empty.");
            }

            string normalizedPath = Path.GetFullPath(inputFilePath);
            if (!File.Exists(normalizedPath))
            {
                throw new FileNotFoundException($"Input file does not exist: {normalizedPath}", normalizedPath);
            }

            return normalizedPath;
        }

        private static string NormalizeOutputDirectory(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory))
            {
                throw new ArgumentException("Output directory cannot be empty.");
            }

            return Path.GetFullPath(outputDirectory);
        }
    }

    public sealed class DensityReductionConfig
    {
        public DensityReductionMode Mode { get; init; } = DensityReductionMode.VoxelGrid;
        public float VoxelSize { get; init; } = 0.05f;
        public float MinimumDistance { get; init; } = 0.025f;
    }

    public sealed class NormalEstimationConfig
    {
        public int KNeighbors { get; init; } = 20;
    }

    public sealed class RegionGrowingConfig
    {
        public int KNeighbors { get; init; } = 30;
        public float AngleThresholdDegrees { get; init; } = 5.0f;
        public int MinClusterSize { get; init; } = 50;
        public int MaxClusterSize { get; init; } = 1_000_000;
        public float CurvatureThreshold { get; init; } = 0.05f;
    }

    public sealed class FeatureExtractionConfig
    {
        public bool EnablePcaFeatureExtraction { get; init; } = true;
        public bool ParallelizePca { get; init; }
    }

    public sealed class OutputArtifactConfig
    {
        public bool WriteFilteredCloud { get; init; } = true;
        public bool WriteNormals { get; init; } = true;
        public bool WriteSegments { get; init; } = true;
        public bool WriteFeatureCsv { get; init; }
    }
}
