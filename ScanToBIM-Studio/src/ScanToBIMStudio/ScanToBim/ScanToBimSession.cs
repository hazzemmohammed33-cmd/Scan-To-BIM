namespace ScanToBIMStudio.ScanToBim
{
    internal static class ScanToBimSession
    {
        public static string? ActionPlanPath { get; set; }
        public static AiRevitActionPlan? ActionPlan { get; set; }
        public static string? ExecutionIdentity { get; set; }
        public static byte[]? ExactPlanBytes { get; set; }
        public static ApprovedExecutionSnapshot? ApprovedSnapshot { get; set; }
        public static int? DocumentRuntimeId { get; set; }

        public static void Clear()
        {
            ActionPlanPath = null;
            ActionPlan = null;
            ExecutionIdentity = null;
            ExactPlanBytes = null;
            ApprovedSnapshot = null;
            DocumentRuntimeId = null;
        }
    }
}

