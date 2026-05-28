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

            return TryMap(classId, out label);
        }

        public static string ToDenseLabel(int classId)
        {
            return classId switch
            {
                0 => "FinishSurface",
                1 => "Floor",
                2 => "Ceiling",
                3 => "Door",
                4 => "Window",
                5 => "FinishSurface",
                6 => "FinishSurface",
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
                "wall" => "FinishSurface",
                "floor" => "Floor",
                "roof" => "Ceiling",
                "ceiling" => "Ceiling",
                "beam" => "FinishSurface",
                "column" => "FinishSurface",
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
            if (label.Equals("Wall", StringComparison.OrdinalIgnoreCase) ||
                label.Equals("FinishSurface", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.FinishSurface;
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

            if (label.Equals("Beam", StringComparison.OrdinalIgnoreCase) ||
                label.Equals("Column", StringComparison.OrdinalIgnoreCase))
            {
                segmentLabel = SegmentLabel.FinishSurface;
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
                    label = SegmentLabel.FinishSurface;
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
                case 6:
                    label = SegmentLabel.FinishSurface;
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
