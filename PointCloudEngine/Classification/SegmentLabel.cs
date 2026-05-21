namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Shared semantic label vocabulary for structural and future HVAC-oriented segments.
    /// Tier-B predicts the core structural labels and HvacCandidate; later
    /// HVAC fitting can specialize candidates into Pipe or Duct.
    /// </summary>
    public enum SegmentLabel
    {
        Unknown = 0,
        Wall = 1,
        Floor = 2,
        Ceiling = 3,
        Beam = 4,
        Column = 5,
        Pipe = 6,
        Duct = 7,
        [System.Obsolete("CableTray is not emitted by the geometric rule classifier; use door/opening review evidence or future MEP-specific labels.")]
        CableTray = 8,
        Clutter = 9,
        HvacCandidate = 10,
        Door = 11,
        Window = 12,
        Stair = 13,
        DoorOpeningReview = 14,
        ReviewRequired = 15,
        Deferred = 16,
        WallCandidate = 17,
        FloorCandidate = 18,
        CeilingCandidate = 19
    }
}
