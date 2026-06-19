using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PointCloudEngine.Pipeline
{
    public static class RandLaRuntimeResolver
    {
        public static string ResolveCondaExecutable(string configuredExecutable)
        {
            if (string.IsNullOrWhiteSpace(configuredExecutable))
            {
                return configuredExecutable;
            }

            if (LooksLikePath(configuredExecutable))
            {
                return File.Exists(configuredExecutable)
                    ? Path.GetFullPath(configuredExecutable)
                    : configuredExecutable;
            }

            string? fromPath = TryResolveCommandFromPath(configuredExecutable);
            if (!string.IsNullOrWhiteSpace(fromPath))
            {
                return fromPath;
            }

            foreach (string candidate in EnumerateCommonWindowsCondaCandidates())
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return configuredExecutable;
        }

        public static string ResolveCheckpointRoot(string repoRoot, string configuredRoot)
        {
            string resolvedConfigured = ResolveWorkerPath(repoRoot, configuredRoot);
            if (Directory.Exists(resolvedConfigured))
            {
                return resolvedConfigured;
            }

            string fallback = Path.Combine(repoRoot, "RandLA Checkpoints");
            if (Directory.Exists(fallback))
            {
                return fallback;
            }

            return resolvedConfigured;
        }

        public static string ResolveCheckpointArea(string checkpointRoot, string configuredArea)
        {
            if (string.IsNullOrWhiteSpace(configuredArea) || !Directory.Exists(checkpointRoot))
            {
                return configuredArea;
            }

            string exact = Path.Combine(checkpointRoot, configuredArea);
            if (Directory.Exists(exact))
            {
                return configuredArea;
            }

            string normalizedConfigured = NormalizeCheckpointAreaToken(configuredArea);
            foreach (string directory in Directory.GetDirectories(checkpointRoot))
            {
                string candidateName = Path.GetFileName(directory);
                if (string.Equals(
                    NormalizeCheckpointAreaToken(candidateName),
                    normalizedConfigured,
                    StringComparison.Ordinal))
                {
                    return candidateName;
                }
            }

            return configuredArea;
        }

        public static bool CheckpointAreasMatch(string? left, string? right)
        {
            if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right))
            {
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }

            return string.Equals(
                NormalizeCheckpointAreaToken(left),
                NormalizeCheckpointAreaToken(right),
                StringComparison.Ordinal);
        }

        public static string NormalizeCheckpointAreaToken(string value)
        {
            return new string(value
                .Where(char.IsLetterOrDigit)
                .Select(char.ToLowerInvariant)
                .ToArray());
        }

        private static string ResolveWorkerPath(string repoRoot, string path)
        {
            if (Path.IsPathRooted(path))
            {
                return Path.GetFullPath(path);
            }

            return Path.GetFullPath(Path.Combine(repoRoot, path));
        }

        private static bool LooksLikePath(string value)
        {
            return value.Contains(Path.DirectorySeparatorChar) ||
                   value.Contains(Path.AltDirectorySeparatorChar) ||
                   value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                   Path.IsPathRooted(value);
        }

        private static string? TryResolveCommandFromPath(string command)
        {
            string pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(pathValue))
            {
                return null;
            }

            var extensions = new List<string> { string.Empty };
            string pathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.BAT;.CMD";
            foreach (string ext in pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                extensions.Add(ext);
            }

            foreach (string directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                foreach (string extension in extensions)
                {
                    string candidate = Path.Combine(directory, command + extension);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }

            return null;
        }

        private static IEnumerable<string> EnumerateCommonWindowsCondaCandidates()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string commonAppData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            string[] roots =
            {
                userProfile,
                localAppData,
                commonAppData,
                @"C:\ProgramData"
            };

            string[] prefixes =
            {
                "miniconda3",
                "anaconda3",
                ".anaconda",
                "miniforge3",
                "mambaforge"
            };

            foreach (string root in roots.Where(root => !string.IsNullOrWhiteSpace(root)))
            {
                foreach (string prefix in prefixes)
                {
                    yield return Path.Combine(root, prefix, "Scripts", "conda.exe");
                }
            }
        }
    }
}
