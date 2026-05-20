namespace PointCloudEngine.IO
{
    public static class CleaningReportWriter
    {
        public static void Write(string filePath, CleaningReport report)
        {
            ArtifactSchemaValidator.RequireSchemaVersion(report.SchemaVersion);
            ArtifactSchemaValidator.RequireKnownMethods(report.MethodIds);
            JsonArtifactWriter.Write(filePath, report);
        }
    }
}
