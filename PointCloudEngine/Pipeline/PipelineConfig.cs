using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace PointCloudEngine.Pipeline
{
    public enum DensityReductionMode
    {
        VoxelGrid = 0,
        Hybrid = 1
    }

    public enum ExportMode
    {
        Ifc = 0,
        Revit = 1,
        Both = 2
    }

    public sealed class PipelineConfig
    {
        public required string InputFilePath { get; init; }
        public string OutputDirectory { get; init; } = Directory.GetCurrentDirectory();
        public DensityReductionConfig DensityReduction { get; init; } = new();
        public NormalEstimationConfig NormalEstimation { get; init; } = new();
        public RegionGrowingConfig RegionGrowing { get; init; } = new();
        public SpatialFilteringConfig SpatialFiltering { get; init; } = new();
        public FeatureExtractionConfig FeatureExtraction { get; init; } = new();
        public OutputArtifactConfig OutputArtifacts { get; init; } = new();
        public PreflightConfig Preflight { get; init; } = new();
        public RandLaInferenceConfig RandLa { get; init; } = new();

        public SidecarConfig Sidecar { get; init; } = new();

        /// <summary>Active learned-model HTTP predict endpoint (mirrors <see cref="Sidecar.BimNetEndpoint"/> for compatibility).</summary>
        public Uri BimNetEndpoint => Sidecar.BimNetEndpoint;
        public Uri RandLaEndpoint => Sidecar.BimNetEndpoint;

        public float TierAConfidenceThreshold { get; init; } = 0.75f;

        public ExportMode ExportMode { get; init; } = ExportMode.Ifc;

        /// <summary>
        /// True when the current run needs the Python scan-quality gate. Today that
        /// means Tier-B classification; future export stages should opt in here.
        /// </summary>
        public bool RequiresScanQualityPreflight => FeatureExtraction.RunSegmentClassification;

        /// <summary>Conda environment for the Python sidecar (mirrors <see cref="Sidecar.CondaEnvName"/>).</summary>
        public string CondaEnvName => Sidecar.CondaEnvName;

        public static PipelineConfig FromArgs(string[] args, string defaultInputPath)
        {
            var positional = new List<string>();

            DensityReductionMode densityMode = DensityReductionMode.VoxelGrid;
            float voxelSize = 0.02f;
            float minimumDistance = 0.025f;
            int normalK = 20;
            int segmentK = 30;
            float segmentAngle = 5.0f;
            int segmentMinSize = 50;
            int segmentMaxSize = 1_000_000;
            float curvatureThreshold = 0.05f;
            bool postAssignEnabled = false;
            int postAssignK = 12;
            float postAssignMinNormalDot = 0.88f;
            bool postAssignFallback = false;
            bool sorEnabled = false;
            int sorMeanK = 20;
            float sorStddevMul = 2.0f;
            bool dbscanEnabled = false;
            float dbscanEps = 0.12f;
            int dbscanMinPoints = 4;
            bool enablePca = true;
            bool runSegmentClassification = false;
            bool parallelizePca = false;
            bool writeFiltered = true;
            bool writeNormals = true;
            bool writeSegments = true;
            bool writeFeatureCsv = false;
            string outputDirectory = Directory.GetCurrentDirectory();
            string scanQualityThresholdsPath = Path.Combine("config", "scan_quality_thresholds.yaml");
            string tierBThresholdsPath = Path.Combine("config", "tier_b_thresholds.yaml");
            string? preflightArtifactPath = null;
            string pythonExecutable = "python";
            float preflightVoxelSize = 1.0f;

            Uri bimNetEndpoint = new("http://localhost:8000/predict_randla", UriKind.Absolute);
            string condaEnvName = "scan2bim";
            string condaExecutable = "conda";
            string sidecarBackend = "experimental_geometry_bridge";
            string? tf1CondaExecutableOverride = null;
            string tf1EnvName = "randla-tf1";
            int sidecarPort = 8000;
            int healthPollIntervalSeconds = 2;
            int healthPollTimeoutSeconds = 30;
            string checkpointRoot = Path.Combine("Trained Model", "RandLA-Net");
            string checkpointArea = "Area_1";
            string? checkpointSnapshot = null;
            ExportMode exportMode = ExportMode.Ifc;
            float tierAConfidenceThreshold = 0.75f;
            string randLaLabelSpace = "s3dis13";
            int randLaRequestTimeoutSeconds = 30;
            int randLaMaxPointsPerPass = 120000;
            float randLaMinCoverageRatio = 0.60f;
            float randLaMinWinningVoteRatio = 0.50f;
            float randLaMinMeanConfidence = 0.50f;

            ApplyRuntimeOptions(
                TryLoadRuntimeOptions(),
                ref bimNetEndpoint,
                ref condaEnvName,
                ref condaExecutable,
                ref sidecarBackend,
                ref tf1CondaExecutableOverride,
                ref tf1EnvName,
                ref sidecarPort,
                ref healthPollIntervalSeconds,
                ref healthPollTimeoutSeconds,
                ref checkpointRoot,
                ref checkpointArea,
                ref checkpointSnapshot,
                ref exportMode,
                ref tierAConfidenceThreshold,
                ref preflightArtifactPath,
                ref randLaLabelSpace,
                ref randLaRequestTimeoutSeconds,
                ref randLaMaxPointsPerPass,
                ref randLaMinCoverageRatio,
                ref randLaMinWinningVoteRatio,
                ref randLaMinMeanConfidence);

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
                    case "--post-assign":
                        postAssignEnabled = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--post-assign-k":
                        postAssignK = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--post-assign-min-normal-dot":
                        postAssignMinNormalDot = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--post-assign-fallback":
                        postAssignFallback = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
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
                    case "--scan-quality-thresholds":
                        scanQualityThresholdsPath = ReadNext(args, ref i, arg);
                        break;
                    case "--tier-b-thresholds":
                        tierBThresholdsPath = ReadNext(args, ref i, arg);
                        break;
                    case "--preflight-voxel-size":
                        preflightVoxelSize = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--preflight-artifact":
                        preflightArtifactPath = ReadNext(args, ref i, arg);
                        break;
                    case "--python-exe":
                        pythonExecutable = ReadNext(args, ref i, arg);
                        break;
                    case "--sor":
                        sorEnabled = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--sor-mean-k":
                        sorMeanK = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--sor-std-mult":
                        sorStddevMul = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dbscan":
                        dbscanEnabled = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--dbscan-eps":
                        dbscanEps = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dbscan-min-points":
                        dbscanMinPoints = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--run-segment-classification":
                        runSegmentClassification = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--randla-endpoint":
                    case "--bimnet-endpoint":
                        bimNetEndpoint = ParseAbsoluteUri(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-label-space":
                        randLaLabelSpace = ReadNext(args, ref i, arg);
                        break;
                    case "--randla-request-timeout":
                        randLaRequestTimeoutSeconds = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-max-points-per-pass":
                        randLaMaxPointsPerPass = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-min-coverage":
                        randLaMinCoverageRatio = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-min-vote":
                        randLaMinWinningVoteRatio = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-min-confidence":
                        randLaMinMeanConfidence = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--randla-checkpoint-root":
                        checkpointRoot = ReadNext(args, ref i, arg);
                        break;
                    case "--randla-checkpoint-area":
                        checkpointArea = ReadNext(args, ref i, arg);
                        break;
                    case "--randla-checkpoint-snapshot":
                        checkpointSnapshot = ReadNext(args, ref i, arg);
                        break;
                    case "--conda-env":
                        condaEnvName = ReadNext(args, ref i, arg);
                        break;
                    case "--conda-exe":
                        condaExecutable = ReadNext(args, ref i, arg);
                        break;
                    case "--export-mode":
                        exportMode = ParseExportMode(ReadNext(args, ref i, arg));
                        break;
                    case "--tier-a-threshold":
                        tierAConfidenceThreshold = ParseFloat(ReadNext(args, ref i, arg), arg);
                        randLaMinMeanConfidence = tierAConfidenceThreshold;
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
                curvatureThreshold,
                postAssignK,
                postAssignMinNormalDot,
                sorMeanK,
                sorStddevMul,
                dbscanEps,
                dbscanMinPoints);

            if (tierAConfidenceThreshold < 0f || tierAConfidenceThreshold > 1f)
            {
                throw new ArgumentException("--tier-a-threshold must be in the range [0, 1].");
            }

            if (preflightVoxelSize <= 0f)
            {
                throw new ArgumentException("--preflight-voxel-size must be greater than 0.");
            }

            if (string.IsNullOrWhiteSpace(pythonExecutable))
            {
                throw new ArgumentException("--python-exe cannot be empty.");
            }

            string tf1CondaExecutable = string.IsNullOrWhiteSpace(tf1CondaExecutableOverride)
                ? condaExecutable
                : tf1CondaExecutableOverride;

            ValidateRuntimeOptions(
                bimNetEndpoint,
                condaEnvName,
                condaExecutable,
                sidecarBackend,
                tf1CondaExecutable,
                tf1EnvName,
                sidecarPort,
                healthPollIntervalSeconds,
                healthPollTimeoutSeconds,
                randLaRequestTimeoutSeconds,
                randLaMaxPointsPerPass,
                randLaMinCoverageRatio,
                randLaMinWinningVoteRatio,
                randLaMinMeanConfidence);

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
                    MinimumDistance = minimumDistance,
                    SorEnabled = sorEnabled,
                    SorMeanK = sorMeanK,
                    SorStddevMultiplier = sorStddevMul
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
                    CurvatureThreshold = curvatureThreshold,
                    PostAssignEnabled = postAssignEnabled,
                    PostAssignNeighborK = postAssignK,
                    PostAssignMinNormalDot = postAssignMinNormalDot,
                    PostAssignFallbackToNearest = postAssignFallback
                },
                SpatialFiltering = new SpatialFilteringConfig
                {
                    DbscanEnabled = dbscanEnabled,
                    DbscanEps = dbscanEps,
                    DbscanMinPoints = dbscanMinPoints
                },
                FeatureExtraction = new FeatureExtractionConfig
                {
                    EnablePcaFeatureExtraction = enablePca,
                    ParallelizePca = parallelizePca,
                    RunSegmentClassification = runSegmentClassification,
                    TierBThresholdsPath = tierBThresholdsPath,
                    PreflightArtifactPath = string.IsNullOrWhiteSpace(preflightArtifactPath)
                        ? null
                        : preflightArtifactPath
                },
                OutputArtifacts = new OutputArtifactConfig
                {
                    WriteFilteredCloud = writeFiltered,
                    WriteNormals = writeNormals,
                    WriteSegments = writeSegments,
                    WriteFeatureCsv = writeFeatureCsv
                },
                Preflight = new PreflightConfig
                {
                    ScanQualityThresholdsPath = scanQualityThresholdsPath,
                    PythonExecutable = pythonExecutable,
                    VoxelSize = preflightVoxelSize
                },
                RandLa = new RandLaInferenceConfig
                {
                    LabelSpace = randLaLabelSpace,
                    RequestTimeoutSeconds = randLaRequestTimeoutSeconds,
                    MaxPointsPerPass = randLaMaxPointsPerPass,
                    MinimumCoverageRatio = randLaMinCoverageRatio,
                    MinimumWinningVoteRatio = randLaMinWinningVoteRatio,
                    MinimumMeanConfidence = randLaMinMeanConfidence
                },
                Sidecar = new SidecarConfig
                {
                    BimNetEndpoint = bimNetEndpoint,
                    CondaEnvName = condaEnvName,
                    CondaExecutable = condaExecutable,
                    Backend = sidecarBackend,
                    Tf1CondaExecutable = tf1CondaExecutable,
                    Tf1EnvName = tf1EnvName,
                    SidecarPort = sidecarPort,
                    HealthPollIntervalSeconds = healthPollIntervalSeconds,
                    HealthPollTimeoutSeconds = healthPollTimeoutSeconds,
                    CheckpointRoot = checkpointRoot,
                    CheckpointArea = checkpointArea,
                    CheckpointSnapshot = checkpointSnapshot
                },
                TierAConfidenceThreshold = tierAConfidenceThreshold,
                ExportMode = exportMode
            };
        }

        private static void ApplyRuntimeOptions(
            RuntimeOptionsFile? options,
            ref Uri bimNetEndpoint,
            ref string condaEnvName,
            ref string condaExecutable,
            ref string sidecarBackend,
            ref string? tf1CondaExecutableOverride,
            ref string tf1EnvName,
            ref int sidecarPort,
            ref int healthPollIntervalSeconds,
            ref int healthPollTimeoutSeconds,
            ref string checkpointRoot,
            ref string checkpointArea,
            ref string? checkpointSnapshot,
            ref ExportMode exportMode,
            ref float tierAConfidenceThreshold,
            ref string? preflightArtifactPath,
            ref string randLaLabelSpace,
            ref int randLaRequestTimeoutSeconds,
            ref int randLaMaxPointsPerPass,
            ref float randLaMinCoverageRatio,
            ref float randLaMinWinningVoteRatio,
            ref float randLaMinMeanConfidence)
        {
            if (options == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.CondaEnv))
            {
                condaEnvName = options.Sidecar.CondaEnv;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.CondaExecutable))
            {
                condaExecutable = options.Sidecar.CondaExecutable;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.Backend))
            {
                sidecarBackend = options.Sidecar.Backend;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.Tf1CondaExecutable))
            {
                tf1CondaExecutableOverride = options.Sidecar.Tf1CondaExecutable;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.Tf1EnvName))
            {
                tf1EnvName = options.Sidecar.Tf1EnvName;
            }

            int? configuredPort = options.Sidecar?.Port;
            bool yamlPortProvided = false;
            if (configuredPort is int port)
            {
                sidecarPort = port;
                yamlPortProvided = true;
            }

            if (options.Sidecar?.HealthPollIntervalSeconds is int intervalSeconds)
            {
                healthPollIntervalSeconds = intervalSeconds;
            }

            if (options.Sidecar?.HealthPollTimeoutSeconds is int timeoutSeconds)
            {
                healthPollTimeoutSeconds = timeoutSeconds;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.CheckpointRoot))
            {
                checkpointRoot = options.Sidecar.CheckpointRoot;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.CheckpointArea))
            {
                checkpointArea = options.Sidecar.CheckpointArea;
            }

            if (!string.IsNullOrWhiteSpace(options.Sidecar?.CheckpointSnapshot))
            {
                checkpointSnapshot = options.Sidecar.CheckpointSnapshot;
            }

            if (options.Classification?.TierAConfidenceThreshold is float threshold)
            {
                tierAConfidenceThreshold = threshold;
                randLaMinMeanConfidence = threshold;
            }

            if (!string.IsNullOrWhiteSpace(options.Classification?.PreflightArtifactPath))
            {
                preflightArtifactPath = options.Classification.PreflightArtifactPath;
            }

            if (!string.IsNullOrWhiteSpace(options.Classification?.RandLaEndpoint))
            {
                bimNetEndpoint = ParseAbsoluteUri(
                    options.Classification.RandLaEndpoint,
                    "classification.randla_endpoint");
            }
            else if (!string.IsNullOrWhiteSpace(options.Classification?.BimNetEndpoint))
            {
                bimNetEndpoint = ParseAbsoluteUri(
                    options.Classification.BimNetEndpoint,
                    "classification.bimnet_endpoint");
            }
            else if (yamlPortProvided && bimNetEndpoint.IsLoopback)
            {
                bimNetEndpoint = BuildDefaultRandLaEndpoint(sidecarPort);
            }

            if (!string.IsNullOrWhiteSpace(options.Classification?.RandLaLabelSpace))
            {
                randLaLabelSpace = options.Classification.RandLaLabelSpace;
            }

            if (options.Classification?.RandLaRequestTimeoutSeconds is int requestTimeoutSeconds)
            {
                randLaRequestTimeoutSeconds = requestTimeoutSeconds;
            }

            if (options.Classification?.RandLaMaxPointsPerPass is int maxPointsPerPass)
            {
                randLaMaxPointsPerPass = maxPointsPerPass;
            }

            if (options.Classification?.RandLaMinCoverageRatio is float minCoverageRatio)
            {
                randLaMinCoverageRatio = minCoverageRatio;
            }

            if (options.Classification?.RandLaMinWinningVoteRatio is float minWinningVoteRatio)
            {
                randLaMinWinningVoteRatio = minWinningVoteRatio;
            }

            if (options.Classification?.RandLaMinMeanConfidence is float minMeanConfidence)
            {
                randLaMinMeanConfidence = minMeanConfidence;
            }

            if (!string.IsNullOrWhiteSpace(options.Export?.Mode))
            {
                exportMode = ParseExportMode(options.Export.Mode);
            }
        }

        private static RuntimeOptionsFile? TryLoadRuntimeOptions()
        {
            string? path = FindRuntimeConfigPath();
            if (path == null)
            {
                return null;
            }

            try
            {
                string yaml = File.ReadAllText(path);
                var deserializer = new DeserializerBuilder()
                    .WithNamingConvention(UnderscoredNamingConvention.Instance)
                    .IgnoreUnmatchedProperties()
                    .Build();
                return deserializer.Deserialize<RuntimeOptionsFile>(yaml);
            }
            catch (Exception ex) when (ex is IOException || ex is YamlDotNet.Core.YamlException || ex is InvalidOperationException)
            {
                throw new ArgumentException($"Failed to read runtime config '{path}': {ex.Message}", ex);
            }
        }

        private static string? FindRuntimeConfigPath()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    string localCandidate = Path.Combine(directory.FullName, "config", "pipeline_runtime.local.yaml");
                    if (File.Exists(localCandidate))
                    {
                        return localCandidate;
                    }

                    string defaultCandidate = Path.Combine(directory.FullName, "config", "pipeline_runtime.yaml");
                    if (File.Exists(defaultCandidate))
                    {
                        return defaultCandidate;
                    }

                    directory = directory.Parent;
                }
            }

            return null;
        }

        private static Uri BuildDefaultRandLaEndpoint(int port)
        {
            return new Uri($"http://localhost:{port.ToString(CultureInfo.InvariantCulture)}/predict_randla", UriKind.Absolute);
        }

        private static Uri ParseAbsoluteUri(string value, string optionName)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException($"{optionName} must be an absolute HTTP or HTTPS URI.");
            }

            return uri;
        }

        private static void ValidateRuntimeOptions(
            Uri bimNetEndpoint,
            string condaEnvName,
            string condaExecutable,
            string sidecarBackend,
            string tf1CondaExecutable,
            string tf1EnvName,
            int sidecarPort,
            int healthPollIntervalSeconds,
            int healthPollTimeoutSeconds,
            int randLaRequestTimeoutSeconds,
            int randLaMaxPointsPerPass,
            float randLaMinCoverageRatio,
            float randLaMinWinningVoteRatio,
            float randLaMinMeanConfidence)
        {
            if (!bimNetEndpoint.IsAbsoluteUri ||
                (bimNetEndpoint.Scheme != Uri.UriSchemeHttp && bimNetEndpoint.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("--randla-endpoint must be an absolute HTTP or HTTPS URI.");
            }

            if (string.IsNullOrWhiteSpace(condaEnvName))
            {
                throw new ArgumentException("--conda-env cannot be empty.");
            }

            if (string.IsNullOrWhiteSpace(condaExecutable))
            {
                throw new ArgumentException("--conda-exe cannot be empty.");
            }

            if (!IsAllowedSidecarBackend(sidecarBackend))
            {
                throw new ArgumentException("sidecar.backend must be one of: custom_tf1_xyzrgb_bridge, experimental_geometry_bridge.");
            }

            if (string.IsNullOrWhiteSpace(tf1CondaExecutable))
            {
                throw new ArgumentException("sidecar.tf1_conda_executable cannot be empty when resolved.");
            }

            if (string.IsNullOrWhiteSpace(tf1EnvName))
            {
                throw new ArgumentException("sidecar.tf1_env_name cannot be empty.");
            }

            if (sidecarPort < 1 || sidecarPort > 65535)
            {
                throw new ArgumentException("sidecar.port must be in the range [1, 65535].");
            }

            if (healthPollIntervalSeconds <= 0)
            {
                throw new ArgumentException("sidecar.health_poll_interval_seconds must be greater than 0.");
            }

            if (healthPollTimeoutSeconds <= 0)
            {
                throw new ArgumentException("sidecar.health_poll_timeout_seconds must be greater than 0.");
            }

            if (randLaRequestTimeoutSeconds <= 0)
            {
                throw new ArgumentException("classification.randla_request_timeout_seconds must be greater than 0.");
            }

            if (randLaMaxPointsPerPass <= 0)
            {
                throw new ArgumentException("classification.randla_max_points_per_pass must be greater than 0.");
            }

            if (randLaMinCoverageRatio < 0f || randLaMinCoverageRatio > 1f)
            {
                throw new ArgumentException("classification.randla_min_coverage_ratio must be in the range [0, 1].");
            }

            if (randLaMinWinningVoteRatio < 0f || randLaMinWinningVoteRatio > 1f)
            {
                throw new ArgumentException("classification.randla_min_winning_vote_ratio must be in the range [0, 1].");
            }

            if (randLaMinMeanConfidence < 0f || randLaMinMeanConfidence > 1f)
            {
                throw new ArgumentException("classification.randla_min_mean_confidence must be in the range [0, 1].");
            }
        }

        private static bool IsAllowedSidecarBackend(string value)
        {
            return value.Equals("experimental_geometry_bridge", StringComparison.Ordinal) ||
                   value.Equals("custom_tf1_xyzrgb_bridge", StringComparison.Ordinal);
        }

        private static ExportMode ParseExportMode(string value)
        {
            if (value.Equals("ifc", StringComparison.OrdinalIgnoreCase))
            {
                return ExportMode.Ifc;
            }

            if (value.Equals("revit", StringComparison.OrdinalIgnoreCase))
            {
                return ExportMode.Revit;
            }

            if (value.Equals("both", StringComparison.OrdinalIgnoreCase))
            {
                return ExportMode.Both;
            }

            throw new ArgumentException($"Unknown export mode: {value}");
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

        private static bool ParseOptionalBoolFlag(string[] args, ref int index, bool defaultWhenNoValue)
        {
            if (index + 1 < args.Length)
            {
                string next = args[index + 1];
                if (next.Equals("true", StringComparison.OrdinalIgnoreCase))
                {
                    index++;
                    return true;
                }

                if (next.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    index++;
                    return false;
                }
            }

            return defaultWhenNoValue;
        }

        private static void ValidateRanges(
            float voxelSize,
            float minimumDistance,
            int normalK,
            int segmentK,
            float segmentAngle,
            int segmentMinSize,
            int segmentMaxSize,
            float curvatureThreshold,
            int postAssignK,
            float postAssignMinNormalDot,
            int sorMeanK,
            float sorStddevMul,
            float dbscanEps,
            int dbscanMinPoints)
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
            if (postAssignK <= 0)
                throw new ArgumentException("--post-assign-k must be greater than 0.");
            if (postAssignMinNormalDot < 0f || postAssignMinNormalDot > 1f)
                throw new ArgumentException("--post-assign-min-normal-dot must be in the range [0, 1].");
            if (sorMeanK < 2)
                throw new ArgumentException("--sor-mean-k must be at least 2.");
            if (sorStddevMul <= 0f)
                throw new ArgumentException("--sor-std-mult must be greater than 0.");
            if (dbscanEps <= 0f)
                throw new ArgumentException("--dbscan-eps must be greater than 0.");
            if (dbscanMinPoints < 2)
                throw new ArgumentException("--dbscan-min-points must be at least 2.");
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

    internal sealed class RuntimeOptionsFile
    {
        public RuntimeSidecarOptions? Sidecar { get; set; }

        public RuntimeClassificationOptions? Classification { get; set; }

        public RuntimeExportOptions? Export { get; set; }
    }

    internal sealed class RuntimeSidecarOptions
    {
        public string? CondaEnv { get; set; }

        public string? CondaExecutable { get; set; }

        public string? Backend { get; set; }

        public string? Tf1CondaExecutable { get; set; }

        public string? Tf1EnvName { get; set; }

        public int? Port { get; set; }

        public int? HealthPollIntervalSeconds { get; set; }

        public int? HealthPollTimeoutSeconds { get; set; }

        public string? CheckpointRoot { get; set; }

        public string? CheckpointArea { get; set; }

        public string? CheckpointSnapshot { get; set; }
    }

    internal sealed class RuntimeClassificationOptions
    {
        public float? TierAConfidenceThreshold { get; set; }

        public string? BimNetEndpoint { get; set; }

        public string? RandLaEndpoint { get; set; }

        public string? RandLaLabelSpace { get; set; }

        public int? RandLaRequestTimeoutSeconds { get; set; }

        public int? RandLaMaxPointsPerPass { get; set; }

        public float? RandLaMinCoverageRatio { get; set; }

        public float? RandLaMinWinningVoteRatio { get; set; }

        public float? RandLaMinMeanConfidence { get; set; }

        public string? PreflightArtifactPath { get; set; }
    }

    internal sealed class RuntimeExportOptions
    {
        public string? Mode { get; set; }
    }

    public sealed class DensityReductionConfig
    {
        public DensityReductionMode Mode { get; init; } = DensityReductionMode.VoxelGrid;
        public float VoxelSize { get; init; } = 0.02f;
        public float MinimumDistance { get; init; } = 0.025f;

        /// <summary>When true, apply statistical outlier removal to the reduced cloud (after voxel/hybrid).</summary>
        public bool SorEnabled { get; init; }

        public int SorMeanK { get; init; } = 20;
        public float SorStddevMultiplier { get; init; } = 2.0f;
    }

    /// <summary>Optional spatial filters applied after normal estimation, before region growing.</summary>
    public sealed class SpatialFilteringConfig
    {
        /// <summary>When true, run DBSCAN on XYZ and drop noise points (keeps core and border points).</summary>
        public bool DbscanEnabled { get; init; }

        public float DbscanEps { get; init; } = 0.12f;
        public int DbscanMinPoints { get; init; } = 4;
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

        /// <summary>When true, orphan points are merged into the nearest segment that passes the normal gate.</summary>
        public bool PostAssignEnabled { get; init; }

        public int PostAssignNeighborK { get; init; } = 12;
        public float PostAssignMinNormalDot { get; init; } = 0.88f;
        public bool PostAssignFallbackToNearest { get; init; }
    }

    public sealed class FeatureExtractionConfig
    {
        public bool EnablePcaFeatureExtraction { get; init; } = true;
        public bool ParallelizePca { get; init; }
        public string TierBThresholdsPath { get; init; } = Path.Combine("config", "tier_b_thresholds.yaml");
        public string? PreflightArtifactPath { get; init; }

        /// <summary>When true, run the deterministic Tier-B classifier after PCA.</summary>
        public bool RunSegmentClassification { get; init; }
    }

    public sealed class PreflightConfig
    {
        public string ScanQualityThresholdsPath { get; init; } = Path.Combine("config", "scan_quality_thresholds.yaml");
        public string PythonExecutable { get; init; } = "python";
        public float VoxelSize { get; init; } = 1.0f;
    }

    public sealed class OutputArtifactConfig
    {
        public bool WriteFilteredCloud { get; init; } = true;
        public bool WriteNormals { get; init; } = true;
        public bool WriteSegments { get; init; } = true;
        public bool WriteFeatureCsv { get; init; }
    }

    public sealed class RandLaInferenceConfig
    {
        public string LabelSpace { get; init; } = "s3dis13";
        public int RequestTimeoutSeconds { get; init; } = 30;
        public int MaxPointsPerPass { get; init; } = 120000;
        public float MinimumCoverageRatio { get; init; } = 0.60f;
        public float MinimumWinningVoteRatio { get; init; } = 0.50f;
        public float MinimumMeanConfidence { get; init; } = 0.50f;
    }

    public sealed class SidecarConfig
    {
        public Uri BimNetEndpoint { get; init; } = new("http://localhost:8000/predict_randla", UriKind.Absolute);

        public string CondaEnvName { get; init; } = "scan2bim";

        public string CondaExecutable { get; init; } = "conda";

        public string Backend { get; init; } = "experimental_geometry_bridge";

        public string Tf1CondaExecutable { get; init; } = "conda";

        public string Tf1EnvName { get; init; } = "randla-tf1";

        public int SidecarPort { get; init; } = 8000;

        public int HealthPollIntervalSeconds { get; init; } = 2;

        public int HealthPollTimeoutSeconds { get; init; } = 30;

        public string CheckpointRoot { get; init; } = Path.Combine("Trained Model", "RandLA-Net");

        public string CheckpointArea { get; init; } = "Area_1";

        public string? CheckpointSnapshot { get; init; }
    }
}
