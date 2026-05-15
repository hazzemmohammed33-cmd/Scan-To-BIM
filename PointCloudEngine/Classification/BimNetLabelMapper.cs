using System;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Maps BIM-Net class IDs to the current segment label vocabulary.
    /// </summary>
    public static class BimNetLabelMapper
    {
        public static bool TryMap(int classId, out SegmentLabel label)
        {
            switch (classId)
            {
                case 0:
                    label = SegmentLabel.Wall;
                    return true;
                case 1:
                    label = SegmentLabel.Floor;
                    return true;
                case 2:
                    // BIM-Net roof maps to our ceiling class.
                    label = SegmentLabel.Ceiling;
                    return true;
                case 3:
                case 4:
                case 7:
                    // Door, window, and stair are out-of-scope in this sprint.
                    label = SegmentLabel.Clutter;
                    return true;
                case 5:
                    label = SegmentLabel.Beam;
                    return true;
                case 6:
                    label = SegmentLabel.Column;
                    return true;
                default:
                    label = SegmentLabel.Unknown;
                    return false;
            }
        }
    }
}
