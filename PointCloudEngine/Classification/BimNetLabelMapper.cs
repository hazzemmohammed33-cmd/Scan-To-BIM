using System;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Maps BIM-Net class IDs to the current segment label vocabulary.
    /// </summary>
    public static class BimNetLabelMapper
    {
        public static bool TryMap(string? labelSpace, int classId, out SegmentLabel label)
        {
            if (string.Equals(labelSpace, "s3dis13", StringComparison.OrdinalIgnoreCase))
            {
                return TryMapS3Dis(classId, out label);
            }

            return TryMapScanToBim(classId, out label);
        }

        private static bool TryMapScanToBim(int classId, out SegmentLabel label)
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

        private static bool TryMapS3Dis(int classId, out SegmentLabel label)
        {
            switch (classId)
            {
                case 0:
                    label = SegmentLabel.Ceiling;
                    return true;
                case 1:
                    label = SegmentLabel.Floor;
                    return true;
                case 2:
                    label = SegmentLabel.Wall;
                    return true;
                case 3:
                    label = SegmentLabel.Beam;
                    return true;
                case 4:
                    label = SegmentLabel.Column;
                    return true;
                case 5:
                case 6:
                case 7:
                case 8:
                case 9:
                case 10:
                case 11:
                case 12:
                    label = SegmentLabel.Clutter;
                    return true;
                default:
                    label = SegmentLabel.Unknown;
                    return false;
            }
        }
    }
}
