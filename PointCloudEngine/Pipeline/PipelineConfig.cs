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

    public enum PointCloudInputFormat
    {
        Auto = 0,
        E57 = 1,
        Xyz = 2,
        Txt = 3
    }

    public enum RegistrationMode
    {
        Skip = 0,
        MultiScan = 1
    }

    public enum ClassificationMode
    {
        Integration = 0,
        Geometry = 1,
        Model = 2
    }

    public sealed class PipelineConfig
    {
        public required string InputFilePath { get; init; }
        public PointCloudInputFormat InputFormat { get; init; } = PointCloudInputFormat.Auto;
        public string OutputDirectory { get; init; } = Directory.GetCurrentDirectory();
        public DensityReductionConfig DensityReduction { get; init; } = new();
        public NormalEstimationConfig NormalEstimation { get; init; } = new();
        public RegionGrowingConfig RegionGrowing { get; init; } = new();
        public SpatialFilteringConfig SpatialFiltering { get; init; } = new();
        public FeatureExtractionConfig FeatureExtraction { get; init; } = new();
        public OutputArtifactConfig OutputArtifacts { get; init; } = new();
        public PreflightConfig Preflight { get; init; } = new();
        public DenseBimNetConfig DenseBimNet { get; init; } = new();
        public PartitioningConfig Partitioning { get; init; } = new();
        public RegistrationConfig Registration { get; init; } = new();
        public LayoutConfig Layout { get; init; } = new();
        public BimExportConfig BimExport { get; init; } = new();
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

        public bool ShouldAttemptRandLa =>
            FeatureExtraction.RunSegmentClassification &&
            FeatureExtraction.ClassificationMode != ClassificationMode.Geometry;

        /// <summary>Conda environment for the Python sidecar (mirrors <see cref="Sidecar.CondaEnvName"/>).</summary>
        public string CondaEnvName => Sidecar.CondaEnvName;

        public static PipelineConfig FromArgs(string[] args, string defaultInputPath)
        {
            var positional = new List<string>();

            DensityReductionMode densityMode = DensityReductionMode.VoxelGrid;
            float voxelSize = 0.02f;
            float minimumDistance = 0.025f;
            int normalK = 14;
            int segmentK = 18;
            float segmentAngle = 2.0f;
            int segmentMinSize = 30;
            int segmentMaxSize = 1_000_000;
            float curvatureThreshold = 0.03f;
            bool segmentColorBoundary = true;
            float segmentColorThreshold = 25.0f;
            bool segmentOrientationBoundary = true;
            float segmentOrientationHorizontalNormalZMin = 0.65f;
            float segmentOrientationVerticalNormalZMax = 0.45f;
            bool segmentPlaneBoundary = true;
            float segmentPlaneOffsetThreshold = 0.03f;
            bool postAssignEnabled = false;
            int postAssignK = 12;
            float postAssignMinNormalDot = 0.88f;
            bool postAssignFallback = false;
            bool sorEnabled = false;
            int sorMeanK = 20;
            float sorStddevMul = 2.0f;
            bool radiusOutlierEnabled = false;
            float radiusOutlierRadius = 0.08f;
            int radiusOutlierMinNeighbors = 2;
            float? conditionalMinX = null;
            float? conditionalMaxX = null;
            float? conditionalMinY = null;
            float? conditionalMaxY = null;
            float? conditionalMinZ = null;
            float? conditionalMaxZ = null;
            bool dbscanEnabled = false;
            float dbscanEps = 0.12f;
            int dbscanMinPoints = 4;
            bool enablePca = true;
            bool runSegmentClassification = false;
            ClassificationMode classificationMode = ClassificationMode.Integration;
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
            bool denseBimNetEnabled = false;
            float denseBimNetVoxelSize = 0.02f;
            int denseBimNetGridSize = 96;
            float denseBimNetOverlap = 0.5f;
            float denseBimNetConfidenceThreshold = 0.75f;
            PointCloudInputFormat inputFormat = PointCloudInputFormat.Auto;
            int partitionThresholdPointCount = 50_000_000;
            int? partitionSizePoints = null;
            RegistrationMode registrationMode = RegistrationMode.Skip;
            string? sourceScanId = null;
            string layoutRulesPath = Path.Combine("config", "layout_rules.yaml");
            string bimExportConfigPath = Path.Combine("config", "bim_export.yaml");
            string projectContextPath = Path.Combine("config", "project_context.json");
            string? projectTransformPath = null;
            float finalExportMinConfidence = 0.85f;

            Uri bimNetEndpoint = new("http://localhost:8000/predict_randla", UriKind.Absolute);
            Uri denseBimNetEndpoint = new("http://localhost:8000/predict_bimnet_dense", UriKind.Absolute);
            string condaEnvName = "randla-tf1";
            string condaExecutable = "conda";
            string sidecarBackend = "experimental_geometry_bridge";
            string? tf1CondaExecutableOverride = null;
            string tf1EnvName = "randla-tf1";
            string randLaMultiblockProfile = "balanced";
            float randLaMultiblockCoverageTarget = 1.0f;
            int randLaMultiblockMaxBlocks = 64;
            float randLaMultiblockCenterVoxelSize = 0.75f;
            int randLaMultiblockMinNewPoints = 1;
            int sidecarPort = 8000;
            int healthPollIntervalSeconds = 2;
            int healthPollTimeoutSeconds = 30;
            string checkpointRoot = Path.Combine("Trained Model", "RandLA-Net");
            string checkpointArea = "Area_1";
            string? checkpointSnapshot = null;
            ExportMode exportMode = ExportMode.Ifc;
            float tierAConfidenceThreshold = 0.75f;
            string randLaLabelSpace = "s3dis13";
            int randLaRequestTimeoutSeconds = 180;
            int randLaMaxPointsPerPass = 120000;
            float randLaMinCoverageRatio = 0.50f;
            float randLaMinWinningVoteRatio = 0.65f;
            float randLaMinMeanConfidence = 0.60f;

            ApplyRuntimeOptions(
                TryLoadRuntimeOptions(),
                ref bimNetEndpoint,
                ref condaEnvName,
                ref condaExecutable,
                ref sidecarBackend,
                ref tf1CondaExecutableOverride,
                ref tf1EnvName,
                ref randLaMultiblockProfile,
                ref randLaMultiblockCoverageTarget,
                ref randLaMultiblockMaxBlocks,
                ref randLaMultiblockCenterVoxelSize,
                ref randLaMultiblockMinNewPoints,
                ref sidecarPort,
                ref healthPollIntervalSeconds,
                ref healthPollTimeoutSeconds,
                ref checkpointRoot,
                ref checkpointArea,
                ref checkpointSnapshot,
                ref exportMode,
                ref tierAConfidenceThreshold,
                ref preflightArtifactPath,
                ref denseBimNetEnabled,
                ref denseBimNetEndpoint,
                ref denseBimNetVoxelSize,
                ref denseBimNetGridSize,
                ref denseBimNetOverlap,
                ref denseBimNetConfidenceThreshold,
                ref inputFormat,
                ref partitionThresholdPointCount,
                ref partitionSizePoints,
                ref registrationMode,
                ref sourceScanId,
                ref layoutRulesPath,
                ref bimExportConfigPath,
                ref projectContextPath,
                ref projectTransformPath,
                ref finalExportMinConfidence,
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
                    case "--segment-color-boundary":
                        segmentColorBoundary = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--segment-color-threshold":
                        segmentColorThreshold = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-orientation-boundary":
                        segmentOrientationBoundary = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--segment-horizontal-normal-z-min":
                        segmentOrientationHorizontalNormalZMin = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-vertical-normal-z-max":
                        segmentOrientationVerticalNormalZMax = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--segment-plane-boundary":
                        segmentPlaneBoundary = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--segment-plane-offset-threshold":
                        segmentPlaneOffsetThreshold = ParseFloat(ReadNext(args, ref i, arg), arg);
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
                    case "--input-format":
                        inputFormat = ParseInputFormat(ReadNext(args, ref i, arg));
                        break;
                    case "--partition-threshold-points":
                        partitionThresholdPointCount = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--partition-size-points":
                        partitionSizePoints = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--registration-mode":
                        registrationMode = ParseRegistrationMode(ReadNext(args, ref i, arg));
                        break;
                    case "--source-scan-id":
                        sourceScanId = ReadNext(args, ref i, arg);
                        break;
                    case "--layout-rules":
                        layoutRulesPath = ReadNext(args, ref i, arg);
                        break;
                    case "--bim-export-config":
                        bimExportConfigPath = ReadNext(args, ref i, arg);
                        break;
                    case "--project-context":
                        projectContextPath = ReadNext(args, ref i, arg);
                        break;
                    case "--project-transform":
                        projectTransformPath = ReadNext(args, ref i, arg);
                        break;
                    case "--final-export-min-confidence":
                        finalExportMinConfidence = ParseFloat(ReadNext(args, ref i, arg), arg);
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
                    case "--radius-outlier":
                        radiusOutlierEnabled = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--radius-outlier-radius":
                        radiusOutlierRadius = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--radius-outlier-min-neighbors":
                        radiusOutlierMinNeighbors = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-min-x":
                        conditionalMinX = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-max-x":
                        conditionalMaxX = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-min-y":
                        conditionalMinY = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-max-y":
                        conditionalMaxY = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-min-z":
                        conditionalMinZ = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--conditional-max-z":
                        conditionalMaxZ = ParseFloat(ReadNext(args, ref i, arg), arg);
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
                    case "--classification-mode":
                        classificationMode = ParseClassificationMode(ReadNext(args, ref i, arg));
                        runSegmentClassification = true;
                        break;
                    case "--randla-endpoint":
                    case "--bimnet-endpoint":
                        bimNetEndpoint = ParseAbsoluteUri(ReadNext(args, ref i, arg), arg);
                        denseBimNetEndpoint = BuildDenseEndpointFrom(bimNetEndpoint);
                        break;
                    case "--dense-bimnet-blocks":
                        denseBimNetEnabled = ParseOptionalBoolFlag(args, ref i, defaultWhenNoValue: true);
                        break;
                    case "--dense-bimnet-endpoint":
                        denseBimNetEndpoint = ParseAbsoluteUri(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dense-bimnet-voxel-size":
                        denseBimNetVoxelSize = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dense-bimnet-grid-size":
                        denseBimNetGridSize = ParseInt(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dense-bimnet-overlap":
                        denseBimNetOverlap = ParseFloat(ReadNext(args, ref i, arg), arg);
                        break;
                    case "--dense-bimnet-threshold":
                        denseBimNetConfidenceThreshold = ParseFloat(ReadNext(args, ref i, arg), arg);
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
                segmentColorThreshold,
                segmentOrientationHorizontalNormalZMin,
                segmentOrientationVerticalNormalZMax,
                segmentPlaneOffsetThreshold,
                postAssignK,
                postAssignMinNormalDot,
                sorMeanK,
                sorStddevMul,
                radiusOutlierRadius,
                radiusOutlierMinNeighbors,
                dbscanEps,
                dbscanMinPoints);
            ValidateConditionalBounds(conditionalMinX, conditionalMaxX, conditionalMinY, conditionalMaxY, conditionalMinZ, conditionalMaxZ);

            if (!float.IsFinite(tierAConfidenceThreshold) ||
                tierAConfidenceThreshold < 0f ||
                tierAConfidenceThreshold > 1f)
            {
                throw new ArgumentException("--tier-a-threshold must be in the range [0, 1].");
            }

            ValidateGeometricRuleOptions(
                partitionThresholdPointCount,
                partitionSizePoints,
                sourceScanId,
                layoutRulesPath,
                bimExportConfigPath,
                projectTransformPath,
                finalExportMinConfidence);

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
            string repoRoot = ResolveRepositoryRoot();
            condaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(condaExecutable);
            tf1CondaExecutable = RandLaRuntimeResolver.ResolveCondaExecutable(tf1CondaExecutable);
            checkpointRoot = RandLaRuntimeResolver.ResolveCheckpointRoot(repoRoot, checkpointRoot);
            checkpointArea = RandLaRuntimeResolver.ResolveCheckpointArea(checkpointRoot, checkpointArea);

            ValidateRuntimeOptions(
                bimNetEndpoint,
                condaEnvName,
                condaExecutable,
                sidecarBackend,
                tf1CondaExecutable,
                tf1EnvName,
                randLaMultiblockProfile,
                randLaMultiblockCoverageTarget,
                randLaMultiblockMaxBlocks,
                randLaMultiblockCenterVoxelSize,
                randLaMultiblockMinNewPoints,
                sidecarPort,
                healthPollIntervalSeconds,
                healthPollTimeoutSeconds,
                randLaRequestTimeoutSeconds,
                randLaMaxPointsPerPass,
                randLaMinCoverageRatio,
                randLaMinWinningVoteRatio,
                randLaMinMeanConfidence);
            ValidateDenseBimNetOptions(
                denseBimNetEndpoint,
                denseBimNetVoxelSize,
                denseBimNetGridSize,
                denseBimNetOverlap,
                denseBimNetConfidenceThreshold);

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
                    SorStddevMultiplier = sorStddevMul,
                    RadiusOutlierEnabled = radiusOutlierEnabled,
                    RadiusOutlierRadius = radiusOutlierRadius,
                    RadiusOutlierMinNeighbors = radiusOutlierMinNeighbors,
                    ConditionalMinX = conditionalMinX,
                    ConditionalMaxX = conditionalMaxX,
                    ConditionalMinY = conditionalMinY,
                    ConditionalMaxY = conditionalMaxY,
                    ConditionalMinZ = conditionalMinZ,
                    ConditionalMaxZ = conditionalMaxZ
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
                    EnableColorBoundary = segmentColorBoundary,
                    ColorBoundaryThreshold = segmentColorThreshold,
                    EnableOrientationBoundary = segmentOrientationBoundary,
                    OrientationHorizontalNormalZMin = segmentOrientationHorizontalNormalZMin,
                    OrientationVerticalNormalZMax = segmentOrientationVerticalNormalZMax,
                    EnablePlaneBoundary = segmentPlaneBoundary,
                    PlaneOffsetThreshold = segmentPlaneOffsetThreshold,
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
                    ClassificationMode = classificationMode,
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
                DenseBimNet = new DenseBimNetConfig
                {
                    Enabled = denseBimNetEnabled,
                    Endpoint = denseBimNetEndpoint,
                    VoxelSizeM = denseBimNetVoxelSize,
                    GridSize = denseBimNetGridSize,
                    OverlapRatio = denseBimNetOverlap,
                    ConfidenceThreshold = denseBimNetConfidenceThreshold
                },
                Partitioning = new PartitioningConfig
                {
                    ThresholdPointCount = partitionThresholdPointCount,
                    PartitionSizePoints = partitionSizePoints
                },
                Registration = new RegistrationConfig
                {
                    Mode = registrationMode,
                    SourceScanId = sourceScanId
                },
                Layout = new LayoutConfig
                {
                    RulesPath = layoutRulesPath
                },
                BimExport = new BimExportConfig
                {
                    ConfigPath = bimExportConfigPath,
                    ProjectContextPath = projectContextPath,
                    ProjectTransformPath = projectTransformPath,
                    FinalExportMinConfidence = finalExportMinConfidence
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
                    RandLaMultiblockProfile = randLaMultiblockProfile,
                    RandLaMultiblockCoverageTarget = randLaMultiblockCoverageTarget,
                    RandLaMultiblockMaxBlocks = randLaMultiblockMaxBlocks,
                    RandLaMultiblockCenterVoxelSize = randLaMultiblockCenterVoxelSize,
                    RandLaMultiblockMinNewPoints = randLaMultiblockMinNewPoints,
                    SidecarPort = sidecarPort,
                    HealthPollIntervalSeconds = healthPollIntervalSeconds,
                    HealthPollTimeoutSeconds = healthPollTimeoutSeconds,
                    CheckpointRoot = checkpointRoot,
                    CheckpointArea = checkpointArea,
                    CheckpointSnapshot = checkpointSnapshot
                },
                TierAConfidenceThreshold = tierAConfidenceThreshold,
                ExportMode = exportMode,
                InputFormat = inputFormat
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
            ref string randLaMultiblockProfile,
            ref float randLaMultiblockCoverageTarget,
            ref int randLaMultiblockMaxBlocks,
            ref float randLaMultiblockCenterVoxelSize,
            ref int randLaMultiblockMinNewPoints,
            ref int sidecarPort,
            ref int healthPollIntervalSeconds,
            ref int healthPollTimeoutSeconds,
            ref string checkpointRoot,
            ref string checkpointArea,
            ref string? checkpointSnapshot,
            ref ExportMode exportMode,
            ref float tierAConfidenceThreshold,
            ref string? preflightArtifactPath,
            ref bool denseBimNetEnabled,
            ref Uri denseBimNetEndpoint,
            ref float denseBimNetVoxelSize,
            ref int denseBimNetGridSize,
            ref float denseBimNetOverlap,
            ref float denseBimNetConfidenceThreshold,
            ref PointCloudInputFormat inputFormat,
            ref int partitionThresholdPointCount,
            ref int? partitionSizePoints,
            ref RegistrationMode registrationMode,
            ref string? sourceScanId,
            ref string layoutRulesPath,
            ref string bimExportConfigPath,
            ref string projectContextPath,
            ref string? projectTransformPath,
            ref float finalExportMinConfidence,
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

            if (!string.IsNullOrWhiteSpace(options.Input?.Format))
            {
                inputFormat = ParseInputFormat(options.Input.Format);
            }

            if (options.Partitioning?.ThresholdPointCount is int thresholdPointCount)
            {
                partitionThresholdPointCount = thresholdPointCount;
            }

            if (options.Partitioning?.PartitionSizePoints is int configuredPartitionSize)
            {
                partitionSizePoints = configuredPartitionSize;
            }

            if (!string.IsNullOrWhiteSpace(options.Registration?.Mode))
            {
                registrationMode = ParseRegistrationMode(options.Registration.Mode);
            }

            if (!string.IsNullOrWhiteSpace(options.Registration?.SourceScanId))
            {
                sourceScanId = options.Registration.SourceScanId;
            }

            if (!string.IsNullOrWhiteSpace(options.Layout?.RulesPath))
            {
                layoutRulesPath = options.Layout.RulesPath;
            }

            if (!string.IsNullOrWhiteSpace(options.BimExport?.ConfigPath))
            {
                bimExportConfigPath = options.BimExport.ConfigPath;
            }

            if (!string.IsNullOrWhiteSpace(options.BimExport?.ProjectContextPath))
            {
                projectContextPath = options.BimExport.ProjectContextPath;
            }

            if (!string.IsNullOrWhiteSpace(options.BimExport?.ProjectTransformPath))
            {
                projectTransformPath = options.BimExport.ProjectTransformPath;
            }

            if (options.BimExport?.FinalExportMinConfidence is float configuredFinalConfidence)
            {
                finalExportMinConfidence = configuredFinalConfidence;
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

            string? multiblockProfile = options.Sidecar?.RandLaMultiblockProfile ?? options.Sidecar?.RandlaMultiblockProfile;
            if (!string.IsNullOrWhiteSpace(multiblockProfile))
            {
                randLaMultiblockProfile = multiblockProfile;
            }

            float? multiblockCoverageTarget = options.Sidecar?.RandLaMultiblockCoverageTarget ?? options.Sidecar?.RandlaMultiblockCoverageTarget;
            if (multiblockCoverageTarget is float coverageTarget)
            {
                randLaMultiblockCoverageTarget = coverageTarget;
            }

            int? multiblockMaxBlocks = options.Sidecar?.RandLaMultiblockMaxBlocks ?? options.Sidecar?.RandlaMultiblockMaxBlocks;
            if (multiblockMaxBlocks is int maxBlocks)
            {
                randLaMultiblockMaxBlocks = maxBlocks;
            }

            float? multiblockCenterVoxelSize = options.Sidecar?.RandLaMultiblockCenterVoxelSize ?? options.Sidecar?.RandlaMultiblockCenterVoxelSize;
            if (multiblockCenterVoxelSize is float centerVoxelSize)
            {
                randLaMultiblockCenterVoxelSize = centerVoxelSize;
            }

            int? multiblockMinNewPoints = options.Sidecar?.RandLaMultiblockMinNewPoints ?? options.Sidecar?.RandlaMultiblockMinNewPoints;
            if (multiblockMinNewPoints is int minNewPoints)
            {
                randLaMultiblockMinNewPoints = minNewPoints;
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
            }

            if (!string.IsNullOrWhiteSpace(options.Classification?.PreflightArtifactPath))
            {
                preflightArtifactPath = options.Classification.PreflightArtifactPath;
            }

            string? configuredRandLaEndpoint = options.Classification?.RandLaEndpoint ?? options.Classification?.RandlaEndpoint;
            if (!string.IsNullOrWhiteSpace(configuredRandLaEndpoint))
            {
                bimNetEndpoint = ParseAbsoluteUri(
                    configuredRandLaEndpoint,
                    "classification.randla_endpoint");
            }
            else if (!string.IsNullOrWhiteSpace(options.Classification?.BimNetEndpoint))
            {
                bimNetEndpoint = ParseAbsoluteUri(
                    options.Classification.BimNetEndpoint,
                    "classification.bimnet_endpoint");
                denseBimNetEndpoint = BuildDenseEndpointFrom(bimNetEndpoint);
            }
            else if (yamlPortProvided && bimNetEndpoint.IsLoopback)
            {
                bimNetEndpoint = BuildDefaultRandLaEndpoint(sidecarPort);
                denseBimNetEndpoint = BuildDefaultDenseBimNetEndpoint(sidecarPort);
            }

            if (options.Classification?.DenseBimNetEnabled is bool denseEnabled)
            {
                denseBimNetEnabled = denseEnabled;
            }

            if (!string.IsNullOrWhiteSpace(options.Classification?.DenseBimNetEndpoint))
            {
                denseBimNetEndpoint = ParseAbsoluteUri(
                    options.Classification.DenseBimNetEndpoint,
                    "classification.dense_bimnet_endpoint");
            }

            if (options.Classification?.DenseBimNetVoxelSizeM is float denseVoxelSize)
            {
                denseBimNetVoxelSize = denseVoxelSize;
            }

            if (options.Classification?.DenseBimNetGridSize is int denseGridSize)
            {
                denseBimNetGridSize = denseGridSize;
            }

            if (options.Classification?.DenseBimNetOverlapRatio is float denseOverlap)
            {
                denseBimNetOverlap = denseOverlap;
            }

            if (options.Classification?.DenseBimNetConfidenceThreshold is float denseThreshold)
            {
                denseBimNetConfidenceThreshold = denseThreshold;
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

            float? configuredMinCoverageRatio = options.Classification?.RandLaMinCoverageRatio ?? options.Classification?.RandlaMinCoverageRatio;
            if (configuredMinCoverageRatio is float minCoverageRatio)
            {
                randLaMinCoverageRatio = minCoverageRatio;
            }

            float? configuredMinWinningVoteRatio = options.Classification?.RandLaMinWinningVoteRatio ?? options.Classification?.RandlaMinWinningVoteRatio;
            if (configuredMinWinningVoteRatio is float minWinningVoteRatio)
            {
                randLaMinWinningVoteRatio = minWinningVoteRatio;
            }

            float? configuredMinMeanConfidence = options.Classification?.RandLaMinMeanConfidence ?? options.Classification?.RandlaMinMeanConfidence;
            if (configuredMinMeanConfidence is float minMeanConfidence)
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

        private static string ResolveRepositoryRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "PointCloudPipeline.slnx")) ||
                        File.Exists(Path.Combine(directory.FullName, "ml", "randla_worker.py")))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            return Directory.GetCurrentDirectory();
        }

        private static Uri BuildDefaultRandLaEndpoint(int port)
        {
            return new Uri($"http://localhost:{port.ToString(CultureInfo.InvariantCulture)}/predict_randla", UriKind.Absolute);
        }

        private static Uri BuildDefaultDenseBimNetEndpoint(int port)
        {
            return new Uri($"http://localhost:{port.ToString(CultureInfo.InvariantCulture)}/predict_bimnet_dense", UriKind.Absolute);
        }

        private static Uri BuildDenseEndpointFrom(Uri endpoint)
        {
            var builder = new UriBuilder(endpoint)
            {
                Path = "/predict_bimnet_dense",
                Query = string.Empty
            };
            return builder.Uri;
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
            string randLaMultiblockProfile,
            float randLaMultiblockCoverageTarget,
            int randLaMultiblockMaxBlocks,
            float randLaMultiblockCenterVoxelSize,
            int randLaMultiblockMinNewPoints,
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

            if (!IsAllowedMultiblockProfile(randLaMultiblockProfile))
            {
                throw new ArgumentException("sidecar.randla_multiblock_profile must be one of: balanced, deep, fast.");
            }

            if (!float.IsFinite(randLaMultiblockCoverageTarget) ||
                randLaMultiblockCoverageTarget <= 0f ||
                randLaMultiblockCoverageTarget > 1f)
            {
                throw new ArgumentException("sidecar.randla_multiblock_coverage_target must be finite and in the range (0, 1].");
            }

            if (randLaMultiblockMaxBlocks <= 0)
            {
                throw new ArgumentException("sidecar.randla_multiblock_max_blocks must be greater than 0.");
            }

            if (!float.IsFinite(randLaMultiblockCenterVoxelSize) ||
                randLaMultiblockCenterVoxelSize <= 0f)
            {
                throw new ArgumentException("sidecar.randla_multiblock_center_voxel_size must be finite and greater than 0.");
            }

            if (randLaMultiblockMinNewPoints <= 0)
            {
                throw new ArgumentException("sidecar.randla_multiblock_min_new_points must be greater than 0.");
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

            ValidateUnitInterval(
                randLaMinCoverageRatio,
                "classification.randla_min_coverage_ratio");

            ValidateUnitInterval(
                randLaMinWinningVoteRatio,
                "classification.randla_min_winning_vote_ratio");

            ValidateUnitInterval(
                randLaMinMeanConfidence,
                "classification.randla_min_mean_confidence");
        }

        private static void ValidateUnitInterval(float value, string optionName)
        {
            if (!float.IsFinite(value) || value < 0f || value > 1f)
            {
                throw new ArgumentException($"{optionName} must be finite and in the range [0, 1].");
            }
        }

        private static bool IsAllowedSidecarBackend(string value)
        {
            return value.Equals("experimental_geometry_bridge", StringComparison.Ordinal) ||
                   value.Equals("custom_tf1_xyzrgb_bridge", StringComparison.Ordinal);
        }

        private static bool IsAllowedMultiblockProfile(string value)
        {
            return value.Equals("balanced", StringComparison.Ordinal) ||
                   value.Equals("deep", StringComparison.Ordinal) ||
                   value.Equals("fast", StringComparison.Ordinal);
        }

        private static void ValidateDenseBimNetOptions(
            Uri endpoint,
            float voxelSizeM,
            int gridSize,
            float overlapRatio,
            float confidenceThreshold)
        {
            if (!endpoint.IsAbsoluteUri ||
                (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("--dense-bimnet-endpoint must be an absolute HTTP or HTTPS URI.");
            }

            if (!float.IsFinite(voxelSizeM) || voxelSizeM <= 0f)
            {
                throw new ArgumentException("--dense-bimnet-voxel-size must be greater than 0.");
            }

            if (gridSize <= 0)
            {
                throw new ArgumentException("--dense-bimnet-grid-size must be greater than 0.");
            }

            if (!float.IsFinite(overlapRatio) || overlapRatio < 0f || overlapRatio >= 1f)
            {
                throw new ArgumentException("--dense-bimnet-overlap must be in the range [0, 1).");
            }

            if (!float.IsFinite(confidenceThreshold) || confidenceThreshold < 0f || confidenceThreshold > 1f)
            {
                throw new ArgumentException("--dense-bimnet-threshold must be in the range [0, 1].");
            }
        }

        private static void ValidateGeometricRuleOptions(
            int partitionThresholdPointCount,
            int? partitionSizePoints,
            string? sourceScanId,
            string layoutRulesPath,
            string bimExportConfigPath,
            string? projectTransformPath,
            float finalExportMinConfidence)
        {
            if (partitionThresholdPointCount <= 0)
            {
                throw new ArgumentException("--partition-threshold-points must be greater than 0.");
            }

            if (partitionSizePoints is int partitionSize && partitionSize <= 0)
            {
                throw new ArgumentException("--partition-size-points must be greater than 0.");
            }

            if (sourceScanId != null && string.IsNullOrWhiteSpace(sourceScanId))
            {
                throw new ArgumentException("--source-scan-id cannot be empty.");
            }

            if (string.IsNullOrWhiteSpace(layoutRulesPath))
            {
                throw new ArgumentException("--layout-rules cannot be empty.");
            }

            if (string.IsNullOrWhiteSpace(bimExportConfigPath))
            {
                throw new ArgumentException("--bim-export-config cannot be empty.");
            }

            if (projectTransformPath != null && string.IsNullOrWhiteSpace(projectTransformPath))
            {
                throw new ArgumentException("--project-transform cannot be empty.");
            }

            if (!float.IsFinite(finalExportMinConfidence) ||
                finalExportMinConfidence < 0f ||
                finalExportMinConfidence > 1f)
            {
                throw new ArgumentException("--final-export-min-confidence must be in the range [0, 1].");
            }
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

        private static PointCloudInputFormat ParseInputFormat(string value)
        {
            if (value.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.Auto;
            }

            if (value.Equals("e57", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.E57;
            }

            if (value.Equals("xyz", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.Xyz;
            }

            if (value.Equals("txt", StringComparison.OrdinalIgnoreCase))
            {
                return PointCloudInputFormat.Txt;
            }

            throw new ArgumentException($"Unknown input format: {value}");
        }

        private static RegistrationMode ParseRegistrationMode(string value)
        {
            if (value.Equals("skip", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                return RegistrationMode.Skip;
            }

            if (value.Equals("multi-scan", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("multiscan", StringComparison.OrdinalIgnoreCase))
            {
                return RegistrationMode.MultiScan;
            }

            throw new ArgumentException($"Unknown registration mode: {value}");
        }

        private static ClassificationMode ParseClassificationMode(string value)
        {
            if (value.Equals("integration", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("fusion", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("integrated", StringComparison.OrdinalIgnoreCase))
            {
                return ClassificationMode.Integration;
            }

            if (value.Equals("geometry", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("geometrical", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("geo", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("tier-b", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("tierb", StringComparison.OrdinalIgnoreCase))
            {
                return ClassificationMode.Geometry;
            }

            if (value.Equals("model", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("randla", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("learned", StringComparison.OrdinalIgnoreCase))
            {
                return ClassificationMode.Model;
            }

            throw new ArgumentException($"Unknown classification mode: {value}");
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
            float segmentColorThreshold,
            float segmentOrientationHorizontalNormalZMin,
            float segmentOrientationVerticalNormalZMax,
            float segmentPlaneOffsetThreshold,
            int postAssignK,
            float postAssignMinNormalDot,
            int sorMeanK,
            float sorStddevMul,
            float radiusOutlierRadius,
            int radiusOutlierMinNeighbors,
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
            if (segmentColorThreshold <= 0f)
                throw new ArgumentException("--segment-color-threshold must be greater than 0.");
            if (!float.IsFinite(segmentOrientationHorizontalNormalZMin) ||
                segmentOrientationHorizontalNormalZMin < 0f ||
                segmentOrientationHorizontalNormalZMin > 1f)
                throw new ArgumentException("--segment-horizontal-normal-z-min must be in the range [0, 1].");
            if (!float.IsFinite(segmentOrientationVerticalNormalZMax) ||
                segmentOrientationVerticalNormalZMax < 0f ||
                segmentOrientationVerticalNormalZMax > 1f)
                throw new ArgumentException("--segment-vertical-normal-z-max must be in the range [0, 1].");
            if (segmentOrientationHorizontalNormalZMin <= segmentOrientationVerticalNormalZMax)
                throw new ArgumentException("--segment-horizontal-normal-z-min must be greater than --segment-vertical-normal-z-max.");
            if (!float.IsFinite(segmentPlaneOffsetThreshold) || segmentPlaneOffsetThreshold <= 0f)
                throw new ArgumentException("--segment-plane-offset-threshold must be greater than 0.");
            if (postAssignK <= 0)
                throw new ArgumentException("--post-assign-k must be greater than 0.");
            if (postAssignMinNormalDot < 0f || postAssignMinNormalDot > 1f)
                throw new ArgumentException("--post-assign-min-normal-dot must be in the range [0, 1].");
            if (sorMeanK < 2)
                throw new ArgumentException("--sor-mean-k must be at least 2.");
            if (sorStddevMul <= 0f)
                throw new ArgumentException("--sor-std-mult must be greater than 0.");
            if (radiusOutlierRadius <= 0f)
                throw new ArgumentException("--radius-outlier-radius must be greater than 0.");
            if (radiusOutlierMinNeighbors < 1)
                throw new ArgumentException("--radius-outlier-min-neighbors must be at least 1.");
            if (dbscanEps <= 0f)
                throw new ArgumentException("--dbscan-eps must be greater than 0.");
            if (dbscanMinPoints < 2)
                throw new ArgumentException("--dbscan-min-points must be at least 2.");
        }

        private static void ValidateConditionalBounds(
            float? minX,
            float? maxX,
            float? minY,
            float? maxY,
            float? minZ,
            float? maxZ)
        {
            if (minX.HasValue && maxX.HasValue && minX.Value > maxX.Value)
                throw new ArgumentException("--conditional-min-x must be less than or equal to --conditional-max-x.");
            if (minY.HasValue && maxY.HasValue && minY.Value > maxY.Value)
                throw new ArgumentException("--conditional-min-y must be less than or equal to --conditional-max-y.");
            if (minZ.HasValue && maxZ.HasValue && minZ.Value > maxZ.Value)
                throw new ArgumentException("--conditional-min-z must be less than or equal to --conditional-max-z.");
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
        public RuntimeInputOptions? Input { get; set; }

        public RuntimePartitioningOptions? Partitioning { get; set; }

        public RuntimeRegistrationOptions? Registration { get; set; }

        public RuntimeLayoutOptions? Layout { get; set; }

        public RuntimeBimExportOptions? BimExport { get; set; }

        public RuntimeSidecarOptions? Sidecar { get; set; }

        public RuntimeClassificationOptions? Classification { get; set; }

        public RuntimeExportOptions? Export { get; set; }
    }

    internal sealed class RuntimeInputOptions
    {
        public string? Format { get; set; }
    }

    internal sealed class RuntimePartitioningOptions
    {
        public int? ThresholdPointCount { get; set; }

        public int? PartitionSizePoints { get; set; }
    }

    internal sealed class RuntimeRegistrationOptions
    {
        public string? Mode { get; set; }

        public string? SourceScanId { get; set; }
    }

    internal sealed class RuntimeLayoutOptions
    {
        public string? RulesPath { get; set; }
    }

    internal sealed class RuntimeBimExportOptions
    {
        public string? ConfigPath { get; set; }

        public string? ProjectContextPath { get; set; }

        public string? ProjectTransformPath { get; set; }

        public float? FinalExportMinConfidence { get; set; }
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

        public string? RandLaMultiblockProfile { get; set; }

        public string? RandlaMultiblockProfile { get; set; }

        public float? RandLaMultiblockCoverageTarget { get; set; }

        public float? RandlaMultiblockCoverageTarget { get; set; }

        public int? RandLaMultiblockMaxBlocks { get; set; }

        public int? RandlaMultiblockMaxBlocks { get; set; }

        public float? RandLaMultiblockCenterVoxelSize { get; set; }

        public float? RandlaMultiblockCenterVoxelSize { get; set; }

        public int? RandLaMultiblockMinNewPoints { get; set; }

        public int? RandlaMultiblockMinNewPoints { get; set; }
    }

    internal sealed class RuntimeClassificationOptions
    {
        public float? TierAConfidenceThreshold { get; set; }

        public string? BimNetEndpoint { get; set; }

        public string? RandLaEndpoint { get; set; }

        public string? RandlaEndpoint { get; set; }

        public string? RandLaLabelSpace { get; set; }

        public int? RandLaRequestTimeoutSeconds { get; set; }

        public int? RandLaMaxPointsPerPass { get; set; }

        public float? RandLaMinCoverageRatio { get; set; }

        public float? RandlaMinCoverageRatio { get; set; }

        public float? RandLaMinWinningVoteRatio { get; set; }

        public float? RandlaMinWinningVoteRatio { get; set; }

        public float? RandLaMinMeanConfidence { get; set; }

        public float? RandlaMinMeanConfidence { get; set; }

        public string? PreflightArtifactPath { get; set; }

        public bool? DenseBimNetEnabled { get; set; }

        public string? DenseBimNetEndpoint { get; set; }

        public float? DenseBimNetVoxelSizeM { get; set; }

        public int? DenseBimNetGridSize { get; set; }

        public float? DenseBimNetOverlapRatio { get; set; }

        public float? DenseBimNetConfidenceThreshold { get; set; }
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
        public bool RadiusOutlierEnabled { get; init; }
        public float RadiusOutlierRadius { get; init; } = 0.08f;
        public int RadiusOutlierMinNeighbors { get; init; } = 2;
        public float? ConditionalMinX { get; init; }
        public float? ConditionalMaxX { get; init; }
        public float? ConditionalMinY { get; init; }
        public float? ConditionalMaxY { get; init; }
        public float? ConditionalMinZ { get; init; }
        public float? ConditionalMaxZ { get; init; }
        public bool ConditionalFilterEnabled =>
            ConditionalMinX.HasValue ||
            ConditionalMaxX.HasValue ||
            ConditionalMinY.HasValue ||
            ConditionalMaxY.HasValue ||
            ConditionalMinZ.HasValue ||
            ConditionalMaxZ.HasValue;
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
        public int KNeighbors { get; init; } = 14;
    }

    public sealed class RegionGrowingConfig
    {
        public int KNeighbors { get; init; } = 18;
        public float AngleThresholdDegrees { get; init; } = 2.0f;
        public int MinClusterSize { get; init; } = 30;
        public int MaxClusterSize { get; init; } = 1_000_000;
        public float CurvatureThreshold { get; init; } = 0.03f;
        public bool EnableColorBoundary { get; init; } = true;
        public float ColorBoundaryThreshold { get; init; } = 25.0f;
        public bool EnableOrientationBoundary { get; init; } = true;
        public float OrientationHorizontalNormalZMin { get; init; } = 0.65f;
        public float OrientationVerticalNormalZMax { get; init; } = 0.45f;
        public bool EnablePlaneBoundary { get; init; } = true;
        public float PlaneOffsetThreshold { get; init; } = 0.03f;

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

        public ClassificationMode ClassificationMode { get; init; } = ClassificationMode.Integration;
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

    public sealed class PartitioningConfig
    {
        public int ThresholdPointCount { get; init; } = 50_000_000;
        public int? PartitionSizePoints { get; init; }
        public bool RequireBoundedMemoryAboveThreshold { get; init; } = true;
    }

    public sealed class RegistrationConfig
    {
        public RegistrationMode Mode { get; init; } = RegistrationMode.Skip;
        public string? SourceScanId { get; init; }
    }

    public sealed class LayoutConfig
    {
        public string RulesPath { get; init; } = Path.Combine("config", "layout_rules.yaml");
    }

    public sealed class BimExportConfig
    {
        public string ConfigPath { get; init; } = Path.Combine("config", "bim_export.yaml");
        public string ProjectContextPath { get; init; } = Path.Combine("config", "project_context.json");
        public string? ProjectTransformPath { get; init; }
        public float FinalExportMinConfidence { get; init; } = 0.85f;
    }

    public sealed class DenseBimNetConfig
    {
        public bool Enabled { get; init; }
        public Uri Endpoint { get; init; } = new("http://localhost:8000/predict_bimnet_dense", UriKind.Absolute);
        public float VoxelSizeM { get; init; } = 0.02f;
        public int GridSize { get; init; } = 96;
        public float OverlapRatio { get; init; } = 0.5f;
        public float ConfidenceThreshold { get; init; } = 0.75f;
        public float BlockSizeM => VoxelSizeM * GridSize;
        public float StrideM => BlockSizeM * (1.0f - OverlapRatio);
    }

    public sealed class RandLaInferenceConfig
    {
        public string LabelSpace { get; init; } = "s3dis13";
        public int RequestTimeoutSeconds { get; init; } = 180;
        public int MaxPointsPerPass { get; init; } = 120000;
        public float MinimumCoverageRatio { get; init; } = 0.50f;
        public float MinimumWinningVoteRatio { get; init; } = 0.65f;
        public float MinimumMeanConfidence { get; init; } = 0.60f;
    }

    public sealed class SidecarConfig
    {
        public Uri BimNetEndpoint { get; init; } = new("http://localhost:8000/predict_randla", UriKind.Absolute);

        public string CondaEnvName { get; init; } = "randla-tf1";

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

        public string RandLaMultiblockProfile { get; init; } = "balanced";

        public float RandLaMultiblockCoverageTarget { get; init; } = 1.0f;

        public int RandLaMultiblockMaxBlocks { get; init; } = 64;

        public float RandLaMultiblockCenterVoxelSize { get; init; } = 0.75f;

        public int RandLaMultiblockMinNewPoints { get; init; } = 1;
    }
}
