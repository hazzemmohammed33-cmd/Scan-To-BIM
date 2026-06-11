using System;
using System.IO;
using System.Linq;

namespace ScanToBIMStudio.Bridge
{
    public static class ReviewedDrawPlanPathValidator
    {
        public static string Validate(
            string path,
            string jobsRoot,
            bool hasExplicitJobsRoot)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Reviewed action plan path is required.");
            }

            string fullPath = Path.GetFullPath(path);
            if (!Path.GetFileName(fullPath).EndsWith(
                    "_normalized_room_shell_plan_reviewed.json",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Draw requires the latest *_normalized_room_shell_plan_reviewed.json file.");
            }

            string effectiveJobsRoot = ResolveEffectiveJobsRoot(
                fullPath,
                jobsRoot,
                hasExplicitJobsRoot);
            if (!IsInsideDirectory(effectiveJobsRoot, fullPath))
            {
                throw new InvalidOperationException("Reviewed action plan must be inside the configured jobs root.");
            }

            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Reviewed action plan file does not exist.", fullPath);
            }

            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                string? latestReviewedPlan = Directory
                    .EnumerateFiles(
                        directory,
                        "*_normalized_room_shell_plan_reviewed.json",
                        SearchOption.TopDirectoryOnly)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ThenBy(item => item, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault();
                if (!string.Equals(
                    latestReviewedPlan,
                    fullPath,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        "Draw requires the latest *_normalized_room_shell_plan_reviewed.json file.");
                }
            }

            return fullPath;
        }

        private static string ResolveEffectiveJobsRoot(
            string reviewedPlanPath,
            string jobsRoot,
            bool hasExplicitJobsRoot)
        {
            if (hasExplicitJobsRoot)
            {
                return jobsRoot;
            }

            DirectoryInfo? directory = new DirectoryInfo(
                Path.GetDirectoryName(reviewedPlanPath) ?? reviewedPlanPath);
            while (directory != null)
            {
                if (string.Equals(directory.Name, ".tmp", StringComparison.OrdinalIgnoreCase))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return jobsRoot;
        }

        private static bool IsInsideDirectory(string root, string path)
        {
            string normalizedRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string normalizedPath = Path.GetFullPath(path);
            return normalizedPath.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
        }
    }
}
