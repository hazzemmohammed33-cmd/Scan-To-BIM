using System;
using System.Diagnostics;
using System.IO;
using PointCloudEngine.IO;
using PointCloudEngine.Models;

namespace PointCloudEngine.Pipeline.Stages
{
    /// <summary>
    /// Persists the Stage 1 reduced cloud and invokes the deterministic Python
    /// preflight gate before downstream classification/export can proceed.
    /// </summary>
    public sealed class ScanQualityPreflightStage : IPipelineStage
    {
        public string Name => "Scan quality preflight";

        public void Execute(PipelineContext context)
        {
            if (!context.Config.RequiresScanQualityPreflight)
            {
                context.Logger.Info("  Skipped: no semantic classification or model export requires preflight.");
                return;
            }

            PointCloud reduced = context.ReducedCloud
                ?? throw new InvalidOperationException("ReducedCloud is required before scan-quality preflight.");

            if (!string.IsNullOrWhiteSpace(context.Config.FeatureExtraction.PreflightArtifactPath))
            {
                string configuredPath = ResolvePath(ResolveRepoRoot(), context.Config.FeatureExtraction.PreflightArtifactPath);
                if (!File.Exists(configuredPath))
                {
                    throw new FileNotFoundException($"Configured preflight artifact not found: {configuredPath}", configuredPath);
                }

                context.PreflightReportPath = configuredPath;
                context.Logger.Info($"  Using configured preflight artifact: {configuredPath}");
                return;
            }

            string repoRoot = ResolveRepoRoot();
            string scriptPath = Path.Combine(repoRoot, "ml", "scan_quality_preflight.py");
            if (!File.Exists(scriptPath))
            {
                throw new FileNotFoundException($"Preflight script not found: {scriptPath}", scriptPath);
            }

            string reducedPath = context.ResolveArtifactPath("reduced.xyz");
            XyzFileHandler.WriteXyz(reducedPath, reduced);
            context.ReducedCloudArtifactPath = reducedPath;
            context.Logger.Info($"  Saved reduced cloud for preflight: {reducedPath}");

            string outputPath = context.ResolveArtifactPath("preflight.json");
            string thresholdsPath = ResolvePath(repoRoot, context.Config.Preflight.ScanQualityThresholdsPath);

            var psi = new ProcessStartInfo
            {
                FileName = context.Config.Preflight.PythonExecutable,
                WorkingDirectory = repoRoot,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            psi.ArgumentList.Add(scriptPath);
            psi.ArgumentList.Add("--input");
            psi.ArgumentList.Add(reducedPath);
            psi.ArgumentList.Add("--output");
            psi.ArgumentList.Add(outputPath);
            psi.ArgumentList.Add("--thresholds");
            psi.ArgumentList.Add(thresholdsPath);
            psi.ArgumentList.Add("--voxel-size");
            psi.ArgumentList.Add(context.Config.Preflight.VoxelSize.ToString(System.Globalization.CultureInfo.InvariantCulture));

            using Process process = Process.Start(psi)
                ?? throw new InvalidOperationException("Failed to start scan-quality preflight process.");

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(stdout))
            {
                context.Logger.Info($"  Preflight stdout: {stdout.Trim()}");
            }

            if (!string.IsNullOrWhiteSpace(stderr))
            {
                context.Logger.Info($"  Preflight stderr: {stderr.Trim()}");
            }

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"Scan-quality preflight failed with exit code {process.ExitCode}.");
            }

            context.PreflightReportPath = outputPath;
            context.Logger.Info($"  Saved preflight report: {outputPath}");
        }

        private static string ResolveRepoRoot()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                DirectoryInfo? directory = new DirectoryInfo(start);
                while (directory != null)
                {
                    string marker = Path.Combine(directory.FullName, "ml", "scan_quality_preflight.py");
                    if (File.Exists(marker))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            return Directory.GetCurrentDirectory();
        }

        private static string ResolvePath(string repoRoot, string path)
        {
            return Path.IsPathRooted(path)
                ? Path.GetFullPath(path)
                : Path.GetFullPath(Path.Combine(repoRoot, path));
        }
    }
}
