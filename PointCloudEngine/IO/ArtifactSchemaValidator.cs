using System;
using System.Collections.Generic;

namespace PointCloudEngine.IO
{
    public static class ArtifactSchemaValidator
    {
        public static void RequireSchemaVersion(string? schemaVersion, string expected = ArtifactSchemas.DefaultSchemaVersion)
        {
            if (!string.Equals(schemaVersion, expected, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Artifact schema_version must be '{expected}'.");
            }
        }

        public static void RequireKnownMethods(IEnumerable<string> methodIds)
        {
            IReadOnlyList<string> unknown = MethodReferenceRegistry.FindUnknown(methodIds);
            if (unknown.Count > 0)
            {
                throw new ArgumentException($"Unknown method_ids: {string.Join(", ", unknown)}");
            }
        }
    }
}
