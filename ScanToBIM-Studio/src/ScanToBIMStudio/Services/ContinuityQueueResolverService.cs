using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ScanToBIMStudio.Services
{
    public sealed class ContinuityQueueResolverService
    {
        public ContinuityQueueResolveResult Resolve(string queuePath)
        {
            if (string.IsNullOrWhiteSpace(queuePath))
            {
                throw new ArgumentException("Queue path is required.", nameof(queuePath));
            }
            if (!File.Exists(queuePath))
            {
                throw new FileNotFoundException("Continuity draw queue was not found.", queuePath);
            }
            ContinuityDrawQueuePruneResult pruneResult =
                new ContinuityDrawQueueService().PruneMissingSources(queuePath);
            if (pruneResult.EntryCount == 0)
            {
                throw new InvalidOperationException(
                    "Continuity draw queue has no remaining reviewed rooms. Add at least one reviewed room to the queue.");
            }

            string repoRoot = FindRepositoryRoot(Path.GetDirectoryName(queuePath))
                ?? FindRepositoryRoot(AppDomain.CurrentDomain.BaseDirectory)
                ?? throw new InvalidOperationException(
                    "Could not locate execution/element_continuity.py from the queue path or add-in directory.");
            string scriptPath = Path.Combine(repoRoot, "execution", "element_continuity.py");
            string outputPath = DefaultResolvedPath(queuePath);
            string projectContextPath = Path.Combine(repoRoot, "config", "project_context.json");

            var arguments = new StringBuilder();
            arguments.Append("-B ");
            arguments.Append(Quote(scriptPath));
            arguments.Append(" --queue ");
            arguments.Append(Quote(queuePath));
            if (File.Exists(projectContextPath))
            {
                arguments.Append(" --project-context ");
                arguments.Append(Quote(projectContextPath));
            }
            arguments.Append(" --output ");
            arguments.Append(Quote(outputPath));

            string python = Environment.GetEnvironmentVariable("SCAN_TO_BIM_PYTHON");
            if (string.IsNullOrWhiteSpace(python))
            {
                python = "python";
            }

            ProcessStartInfo startInfo =
                LocalServiceSupervisor.CreateHiddenProcessStartInfo(
                    python,
                    arguments.ToString());
            startInfo.WorkingDirectory = repoRoot;

            var output = new StringBuilder();
            using var process = new Process
            {
                StartInfo = startInfo,
                EnableRaisingEvents = true
            };
            process.OutputDataReceived += (_, args) =>
                LocalServiceSupervisor.AppendBoundedLog(output, args.Data, 12000);
            process.ErrorDataReceived += (_, args) =>
                LocalServiceSupervisor.AppendBoundedLog(output, args.Data, 12000);

            if (!process.Start())
            {
                throw new InvalidOperationException("Continuity resolver process did not start.");
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    "Continuity resolver failed:\n" + output);
            }
            if (!File.Exists(outputPath))
            {
                throw new FileNotFoundException(
                    "Continuity resolver completed but did not write the resolved plan.",
                    outputPath);
            }

            return new ContinuityQueueResolveResult
            {
                QueuePath = queuePath,
                ResolvedPlanPath = outputPath,
                Log = output.ToString()
            };
        }

        public static string DefaultResolvedPath(string queuePath)
        {
            string directory = Path.GetDirectoryName(queuePath) ??
                Directory.GetCurrentDirectory();
            string name = Path.GetFileNameWithoutExtension(queuePath);
            const string suffix = "_continuity_draw_queue";
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - suffix.Length);
            }
            return Path.Combine(directory, name + "_continuity_resolved_plan.json");
        }

        public static string? FindRepositoryRoot(string? startDirectory)
        {
            if (string.IsNullOrWhiteSpace(startDirectory))
            {
                return null;
            }
            var directory = new DirectoryInfo(Path.GetFullPath(startDirectory));
            while (directory != null)
            {
                if (File.Exists(
                    Path.Combine(
                        directory.FullName,
                        "execution",
                        "element_continuity.py")))
                {
                    return directory.FullName;
                }
                directory = directory.Parent;
            }
            return null;
        }

        private static string Quote(string value) =>
            "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    public sealed class ContinuityQueueResolveResult
    {
        public string QueuePath { get; set; } = string.Empty;
        public string ResolvedPlanPath { get; set; } = string.Empty;
        public string Log { get; set; } = string.Empty;
    }
}
