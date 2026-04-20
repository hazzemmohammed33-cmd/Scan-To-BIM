namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Shared semantic label vocabulary for structural and future HVAC-oriented segments.
    /// The active pipeline does not predict these labels yet, but the enum gives
    /// later classifiers a stable contract.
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
        CableTray = 8,
        Clutter = 9
    }
}
