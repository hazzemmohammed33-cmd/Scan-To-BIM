using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.AspNetCore.Http;
using PointCloudEngine.Pipeline;
using PointCloudPipeline.Api.Chat;

namespace PointCloudPipeline.Api.Jobs
{
    public sealed class CreateJobRequest
    {
        public string InputFilePath { get; init; } = string.Empty;
        public string InputFormat { get; init; } = string.Empty;
        public string DensityMode { get; init; } = "voxelgrid";
        public float VoxelSize { get; init; } = 0.02f;
        public float MinimumDistance { get; init; } = 0.025f;
        public bool SorEnabled { get; init; }
        public int SorMeanK { get; init; } = 20;
        public float SorStddevMultiplier { get; init; } = 2.0f;
        public bool DbscanEnabled { get; init; }
        public float DbscanEps { get; init; } = 0.12f;
        public int DbscanMinPoints { get; init; } = 4;
        public int NormalK { get; init; } = 14;
        public int SegmentK { get; init; } = 18;
        public float SegmentAngleDegrees { get; init; } = 2.0f;
        public int SegmentMinSize { get; init; } = 30;
        public int SegmentMaxSize { get; init; } = 1_000_000;
        public float CurvatureThreshold { get; init; } = 0.03f;
        public bool PostAssignEnabled { get; init; }
        public int PostAssignNeighborK { get; init; } = 12;
        public float PostAssignMinNormalDot { get; init; } = 0.88f;
        public bool PostAssignFallbackToNearest { get; init; }
        public bool EnablePca { get; init; } = true;
        public bool ParallelizePca { get; init; }
        public bool RunSegmentClassification { get; init; } = true;
        public string ClassificationMode { get; init; } = "integration";
        public string ScanQualityThresholdsPath { get; init; } = string.Empty;
        public string RandLaEndpoint { get; init; } = string.Empty;
        public int? RandLaRequestTimeoutSeconds { get; init; }
        public float? RandLaMinCoverage { get; init; }
        public float? RandLaMinVote { get; init; } = 0.65f;
        public float? RandLaMinConfidence { get; init; }
        public bool WriteFeatureCsv { get; init; } = true;
        public bool Force { get; init; }
        public string ExportMode { get; init; } = "revit";
        public string ProjectContextPath { get; init; } = string.Empty;
        public bool SegmentPlaneBoundary { get; init; } = true;
        public float SegmentPlaneOffsetThreshold { get; init; } = 0.03f;
        public string AreaName { get; init; } = string.Empty;
        public string RoomName { get; init; } = string.Empty;
        public string UserDirectiveOriginalInstruction { get; init; } = string.Empty;
        public string UserDirectiveExcludedElements { get; init; } = string.Empty;
        public bool UserDirectiveIsFullScene { get; init; } = true;
        public string UserDirectivePreferredPlanningModel { get; init; } = string.Empty;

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

            float? ReadOptionalFloat(string key)
            {
                string value = Read(key);
                if (string.IsNullOrWhiteSpace(value))
                {
                    return null;
                }

                return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed)
                    ? parsed
                    : throw new ArgumentException($"{key} must be a valid number.");
            }

            return new CreateJobRequest
            {
                InputFilePath = string.IsNullOrWhiteSpace(inputFilePath) ? Read(nameof(InputFilePath)) : inputFilePath,
                InputFormat = Read(nameof(InputFormat)),
                DensityMode = string.IsNullOrWhiteSpace(Read(nameof(DensityMode))) ? "voxelgrid" : Read(nameof(DensityMode)),
                VoxelSize = ReadFloat(nameof(VoxelSize), 0.02f),
                MinimumDistance = ReadFloat(nameof(MinimumDistance), 0.025f),
                SorEnabled = ReadBool(nameof(SorEnabled), false),
                SorMeanK = ReadInt(nameof(SorMeanK), 20),
                SorStddevMultiplier = ReadFloat(nameof(SorStddevMultiplier), 2.0f),
                DbscanEnabled = ReadBool(nameof(DbscanEnabled), false),
                DbscanEps = ReadFloat(nameof(DbscanEps), 0.12f),
                DbscanMinPoints = ReadInt(nameof(DbscanMinPoints), 4),
                NormalK = ReadInt(nameof(NormalK), 14),
                SegmentK = ReadInt(nameof(SegmentK), 18),
                SegmentAngleDegrees = ReadFloat(nameof(SegmentAngleDegrees), 2.0f),
                SegmentMinSize = ReadInt(nameof(SegmentMinSize), 30),
                SegmentMaxSize = ReadInt(nameof(SegmentMaxSize), 1_000_000),
                CurvatureThreshold = ReadFloat(nameof(CurvatureThreshold), 0.03f),
                PostAssignEnabled = ReadBool(nameof(PostAssignEnabled), false),
                PostAssignNeighborK = ReadInt(nameof(PostAssignNeighborK), 12),
                PostAssignMinNormalDot = ReadFloat(nameof(PostAssignMinNormalDot), 0.88f),
                PostAssignFallbackToNearest = ReadBool(nameof(PostAssignFallbackToNearest), false),
                EnablePca = ReadBool(nameof(EnablePca), true),
                ParallelizePca = ReadBool(nameof(ParallelizePca), false),
                RunSegmentClassification = ReadBool(nameof(RunSegmentClassification), true),
                ClassificationMode = string.IsNullOrWhiteSpace(Read(nameof(ClassificationMode))) ? "integration" : Read(nameof(ClassificationMode)),
                ScanQualityThresholdsPath = Read(nameof(ScanQualityThresholdsPath)),
                RandLaEndpoint = Read(nameof(RandLaEndpoint)),
                RandLaRequestTimeoutSeconds = string.IsNullOrWhiteSpace(Read(nameof(RandLaRequestTimeoutSeconds)))
                    ? null
                    : ReadInt(nameof(RandLaRequestTimeoutSeconds), 0),
                RandLaMinCoverage = ReadOptionalFloat(nameof(RandLaMinCoverage)),
                RandLaMinVote = ReadOptionalFloat(nameof(RandLaMinVote)) ?? 0.65f,
                RandLaMinConfidence = ReadOptionalFloat(nameof(RandLaMinConfidence)),
                WriteFeatureCsv = ReadBool(nameof(WriteFeatureCsv), true),
                Force = ReadBool(nameof(Force), false),
                ExportMode = string.IsNullOrWhiteSpace(Read(nameof(ExportMode))) ? "revit" : Read(nameof(ExportMode)),
                ProjectContextPath = Read(nameof(ProjectContextPath)),
                SegmentPlaneBoundary = ReadBool(nameof(SegmentPlaneBoundary), true),
                SegmentPlaneOffsetThreshold = ReadFloat(nameof(SegmentPlaneOffsetThreshold), 0.03f),
                AreaName = Read(nameof(AreaName)),
                RoomName = Read(nameof(RoomName)),
                UserDirectiveOriginalInstruction = Read(nameof(UserDirectiveOriginalInstruction)),
                UserDirectiveExcludedElements = Read(nameof(UserDirectiveExcludedElements)),
                UserDirectiveIsFullScene = ReadBool(nameof(UserDirectiveIsFullScene), true),
                UserDirectivePreferredPlanningModel = Read(nameof(UserDirectivePreferredPlanningModel))
            };
        }

        public ProcessingDirectives ToProcessingDirectives()
        {
            string[] excluded = UserDirectiveExcludedElements
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            return new ProcessingDirectives(
                UserDirectiveOriginalInstruction,
                excluded,
                UserDirectiveIsFullScene,
                UserDirectivePreferredPlanningModel);
        }

        public PipelineConfig ToPipelineConfig(
            string normalizedInputPath,
            string outputDirectory,
            string? pythonExecutable = null)
        {
            var args = new List<string>
            {
                normalizedInputPath,
                VoxelSize.ToString(CultureInfo.InvariantCulture),
                "--output-dir",
                Path.GetFullPath(outputDirectory),
                "--export-mode",
                ExportMode,
                "--density-mode",
                DensityMode,
                "--min-distance",
                MinimumDistance.ToString(CultureInfo.InvariantCulture),
                "--normal-k",
                NormalK.ToString(CultureInfo.InvariantCulture),
                "--segment-k",
                SegmentK.ToString(CultureInfo.InvariantCulture),
                "--segment-angle",
                SegmentAngleDegrees.ToString(CultureInfo.InvariantCulture),
                "--segment-min-size",
                SegmentMinSize.ToString(CultureInfo.InvariantCulture),
                "--segment-max-size",
                SegmentMaxSize.ToString(CultureInfo.InvariantCulture),
                "--curvature-threshold",
                CurvatureThreshold.ToString(CultureInfo.InvariantCulture),
                "--segment-plane-boundary",
                SegmentPlaneBoundary.ToString(CultureInfo.InvariantCulture).ToLowerInvariant(),
                "--segment-plane-offset-threshold",
                SegmentPlaneOffsetThreshold.ToString(CultureInfo.InvariantCulture),
                "--run-segment-classification",
                RunSegmentClassification.ToString(CultureInfo.InvariantCulture).ToLowerInvariant()
            };

            if (!string.IsNullOrWhiteSpace(pythonExecutable))
            {
                args.Add("--python-exe");
                args.Add(pythonExecutable);
            }

            if (!string.IsNullOrWhiteSpace(InputFormat))
            {
                args.Add("--input-format");
                args.Add(InputFormat);
            }

            if (!string.IsNullOrWhiteSpace(ProjectContextPath))
            {
                args.Add("--project-context");
                args.Add(ProjectContextPath);
            }

            if (RunSegmentClassification && !string.IsNullOrWhiteSpace(ClassificationMode))
            {
                args.Add("--classification-mode");
                args.Add(ClassificationMode);
            }

            if (WriteFeatureCsv)
            {
                args.Add("--write-feature-csv");
            }

            if (!EnablePca)
            {
                args.Add("--skip-pca");
            }

            if (ParallelizePca)
            {
                args.Add("--parallel-pca");
            }

            if (SorEnabled)
            {
                args.Add("--sor");
                args.Add("true");
                args.Add("--sor-mean-k");
                args.Add(SorMeanK.ToString(CultureInfo.InvariantCulture));
                args.Add("--sor-std-mult");
                args.Add(SorStddevMultiplier.ToString(CultureInfo.InvariantCulture));
            }

            if (DbscanEnabled)
            {
                args.Add("--dbscan");
                args.Add("true");
                args.Add("--dbscan-eps");
                args.Add(DbscanEps.ToString(CultureInfo.InvariantCulture));
                args.Add("--dbscan-min-points");
                args.Add(DbscanMinPoints.ToString(CultureInfo.InvariantCulture));
            }

            if (PostAssignEnabled)
            {
                args.Add("--post-assign");
                args.Add("true");
                args.Add("--post-assign-k");
                args.Add(PostAssignNeighborK.ToString(CultureInfo.InvariantCulture));
                args.Add("--post-assign-min-normal-dot");
                args.Add(PostAssignMinNormalDot.ToString(CultureInfo.InvariantCulture));
                args.Add("--post-assign-fallback");
                args.Add(PostAssignFallbackToNearest.ToString(CultureInfo.InvariantCulture).ToLowerInvariant());
            }

            if (!string.IsNullOrWhiteSpace(ScanQualityThresholdsPath))
            {
                args.Add("--scan-quality-thresholds");
                args.Add(ScanQualityThresholdsPath);
            }

            if (!string.IsNullOrWhiteSpace(RandLaEndpoint))
            {
                args.Add("--randla-endpoint");
                args.Add(RandLaEndpoint);
            }

            if (RandLaRequestTimeoutSeconds.HasValue)
            {
                args.Add("--randla-request-timeout");
                args.Add(RandLaRequestTimeoutSeconds.Value.ToString(CultureInfo.InvariantCulture));
            }

            if (RandLaMinCoverage.HasValue)
            {
                args.Add("--randla-min-coverage");
                args.Add(RandLaMinCoverage.Value.ToString(CultureInfo.InvariantCulture));
            }

            if (RandLaMinVote.HasValue)
            {
                args.Add("--randla-min-vote");
                args.Add(RandLaMinVote.Value.ToString(CultureInfo.InvariantCulture));
            }

            if (RandLaMinConfidence.HasValue)
            {
                args.Add("--randla-min-confidence");
                args.Add(RandLaMinConfidence.Value.ToString(CultureInfo.InvariantCulture));
            }

            return PipelineConfig.FromArgs(args.ToArray(), normalizedInputPath);
        }
    }
}
