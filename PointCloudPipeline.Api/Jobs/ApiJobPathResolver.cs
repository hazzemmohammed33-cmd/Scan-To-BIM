namespace PointCloudPipeline.Api.Jobs
{
    internal static class ApiJobPathResolver
    {
        public static string ResolveScriptsRoot(string configuredScriptsRootDirectory)
        {
            if (!string.IsNullOrWhiteSpace(configuredScriptsRootDirectory))
            {
                return Path.GetFullPath(configuredScriptsRootDirectory);
            }

            return FindRepositoryRoot();
        }

        public static string ResolveRepositoryRelativePath(
            string configuredPath,
            string configuredScriptsRootDirectory)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                throw new ArgumentException("Configured path cannot be empty.", nameof(configuredPath));
            }

            if (Path.IsPathRooted(configuredPath))
            {
                string absolutePath = Path.GetFullPath(configuredPath);
                if (File.Exists(absolutePath))
                {
                    return absolutePath;
                }
            }

            string scriptsRoot = ResolveScriptsRoot(configuredScriptsRootDirectory);
            string repositoryRelativePath = Path.GetFullPath(Path.Combine(scriptsRoot, configuredPath));
            if (File.Exists(repositoryRelativePath))
            {
                return repositoryRelativePath;
            }

            string currentDirectoryPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), configuredPath));
            if (File.Exists(currentDirectoryPath))
            {
                return currentDirectoryPath;
            }

            string appBasePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configuredPath));
            if (File.Exists(appBasePath))
            {
                return appBasePath;
            }

            throw new FileNotFoundException(
                $"Configured path was not found: {configuredPath}",
                repositoryRelativePath);
        }

        public static string ResolvePythonExecutable(
            string configuredPythonExecutable,
            string configuredScriptsRootDirectory)
        {
            if (string.IsNullOrWhiteSpace(configuredPythonExecutable))
            {
                return "python";
            }

            if (!configuredPythonExecutable.Contains(Path.DirectorySeparatorChar) &&
                !configuredPythonExecutable.Contains(Path.AltDirectorySeparatorChar))
            {
                return configuredPythonExecutable;
            }

            return ResolveRepositoryRelativePath(
                configuredPythonExecutable,
                configuredScriptsRootDirectory);
        }

        private static string FindRepositoryRoot()
        {
            var candidates = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string candidate in candidates)
            {
                var directory = new DirectoryInfo(candidate);
                while (directory is not null)
                {
                    if (File.Exists(Path.Combine(directory.FullName, "execution", "room_shell_topology.py")))
                    {
                        return directory.FullName;
                    }

                    directory = directory.Parent;
                }
            }

            throw new DirectoryNotFoundException("Could not locate repository root. Configure ApiJobs:ScriptsRootDirectory.");
        }
    }
}
