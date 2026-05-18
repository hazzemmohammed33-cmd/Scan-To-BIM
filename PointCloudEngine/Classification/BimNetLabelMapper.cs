using System;

namespace PointCloudEngine.Classification
{
    /// <summary>
    /// Maps BIM-Net class IDs to the current segment label vocabulary.
    /// </summary>
    public static class BimNetLabelMapper
    {
        public static string ToDenseLabel(int classId)
        {
            return classId switch
            {
                0 => "Wall",
                1 => "Floor",
                2 => "Ceiling",
                3 => "Door",
                4 => "Window",
                5 => "Beam",
                6 => "Column",
                7 => "Stair",
                _ => "Unknown"
            };
        }

        public static string ToDenseLabel(int classId, System.Collections.Generic.IReadOnlyDictionary<int, string>? classNames)
        {
            if (classNames == null || !classNames.TryGetValue(classId, out string? className))
            {
                return ToDenseLabel(classId);
            }

            return NormalizeDenseClassName(className);
        }

        private static string NormalizeDenseClassName(string className)
        {
            string normalized = className.Trim().ToLowerInvariant();
            return normalized switch
            {
                "wall" => "Wall",
                "floor" => "Floor",
                "roof" => "Ceiling",
                "ceiling" => "Ceiling",
                "beam" => "Beam",
                "column" => "Column",
                "door" => "Door",
                "window" => "Window",
                "stair" => "Stair",
                "stairs" => "Stair",
                "clutter" => "Clutter",
                "table" => "Clutter",
                "chair" => "Clutter",
                "sofa" => "Clutter",
                "bookcase" => "Clutter",
                "board" => "Clutter",
                _ => "Unknown"
            };
        }

        public static bool IsDeferredDenseArchitecture(string label)
        {
            return label.Equals("Door", StringComparison.OrdinalIgnoreCase) ||
                   label.Equals("Window", StringComparison.OrdinalIgnoreCase) ||
                   label.Equals("Stair", StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryMapDensePromotedLabel(string label, out SegmentLabel segmentLabel)
        {
            if (label.Equals("Wall", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.Wall;
                return true;
            }

            if (label.Equals("Floor", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.Floor;
                return true;
            }

            if (label.Equals("Ceiling", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.Ceiling;
                return true;
            }

            if (label.Equals("Beam", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.Beam;
                return true;
            }

            if (label.Equals("Column", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.Column;
                return true;
            }

            segmentLabel = SegmentLabel.Unknown;
            return false;
        }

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
