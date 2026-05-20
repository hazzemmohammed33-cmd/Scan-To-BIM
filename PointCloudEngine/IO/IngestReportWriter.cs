namespace PointCloudEngine.IO
{
    public static class IngestReportWriter
    {
        public static void Write(string filePath, IngestReport report)
        {
            ArtifactSchemaValidator.RequireSchemaVersion(report.SchemaVersion);
            ArtifactSchemaValidator.RequireKnownMethods(report.MethodIds);
            JsonArtifactWriter.Write(filePath, report);
        }
    }
}
