namespace PointCloudEngine.IO
{
    public static class ArtifactSchemas
    {
        public const string DefaultSchemaVersion = "1.0";

        public const string IngestReportSuffix = "ingest_report.json";
        public const string CleaningReportSuffix = "cleaning_report.json";
        public const string RegistrationReportSuffix = "registration_report.json";
        public const string LayoutCandidatesSuffix = "layout_candidates.json";
        public const string LayoutGraphSuffix = "layout_graph.json";
        public const string SpaceCandidatesSuffix = "space_candidates.json";
        public const string OpeningCandidatesSuffix = "opening_candidates.json";
        public const string DoorCompletionSuffix = "door_completion.json";
        public const string HvacFitsSuffix = "hvac_fits.json";
        public const string BimHandoffSuffix = "bim_handoff.json";
        public const string IfcBuildingSuffix = "building.ifc";
        public const string RevitBimQaSuffix = "revit_bim_qa.json";
    }

    public enum ArtifactStatus
    {
        Candidate = 0,
        Final = 1,
        ReviewRequired = 2,
        Skipped = 3,
        Failed = 4,
        Blocked = 5
    }
}
