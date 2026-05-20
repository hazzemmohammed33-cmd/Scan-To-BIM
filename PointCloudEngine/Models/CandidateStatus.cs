namespace PointCloudEngine.Models
{
    public enum CandidateStatus
    {
        Candidate = 0,
        Final = 1,
        ReviewRequired = 2,
        Skipped = 3,
        Failed = 4,
        Blocked = 5
    }

    public enum PromotionStatus
    {
        ReviewOnly = 0,
        FinalExport = 1,
        Blocked = 2
    }
}
