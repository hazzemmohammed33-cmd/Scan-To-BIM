using System;

namespace PointCloudEngine.Classification
{
    public static class RandLaLabelMapper
    {
        public static bool TryMap(string? labelSpace, int classId, out SegmentLabel label)
        {
            if (string.Equals(labelSpace, "scan_to_bim8", StringComparison.OrdinalIgnoreCase))
            {
                return TryMapScanToBim(classId, out label);
            }

            return TryMapS3Dis(classId, out label);
        }

        private static bool TryMapScanToBim(int classId, out SegmentLabel label)
        {
            return classId switch
            {
                0 => Assign(SegmentLabel.Wall, out label),
                1 => Assign(SegmentLabel.Floor, out label),
                2 => Assign(SegmentLabel.Ceiling, out label),
                5 => Assign(SegmentLabel.Beam, out label),
                6 => Assign(SegmentLabel.Column, out label),
                3 or 4 or 7 => Assign(SegmentLabel.Clutter, out label),
                _ => AssignUnknown(out label)
            };
        }

        private static bool TryMapS3Dis(int classId, out SegmentLabel label)
        {
            return classId switch
            {
                0 => Assign(SegmentLabel.Ceiling, out label),
                1 => Assign(SegmentLabel.Floor, out label),
                2 => Assign(SegmentLabel.Wall, out label),
                3 => Assign(SegmentLabel.Beam, out label),
                4 => Assign(SegmentLabel.Column, out label),
                5 => Assign(SegmentLabel.Window, out label),
                6 => Assign(SegmentLabel.Door, out label),
                7 or 8 or 9 or 10 or 11 or 12 => Assign(SegmentLabel.Clutter, out label),
                _ => AssignUnknown(out label)
            };
        }

        private static bool Assign(SegmentLabel value, out SegmentLabel label)
        {
            label = value;
            return true;
        }

        private static bool AssignUnknown(out SegmentLabel label)
        {
            label = SegmentLabel.Unknown;
            return false;
        }
    }
}
