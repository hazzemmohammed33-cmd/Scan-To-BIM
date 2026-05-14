using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PointCloudEngine.Features;

namespace PointCloudEngine.IO
{
    /// <summary>
    /// Writes segment descriptors to CSV so experiments can be repeated and
    /// consumed by future ML training workflows without embedding that logic
    /// into the active C# pipeline.
    /// </summary>
    public static class SegmentFeatureCsvWriter
    {
        public static void Write(string filePath, IEnumerable<SegmentFeatures> features)
        {
            using StreamWriter writer = new StreamWriter(filePath);
            writer.WriteLine("segment_index,point_count,linearity,planarity,sphericity,omnivariance,anisotropy,surface_variation,verticality,average_height,average_curvature,centroid_z,normal_z,area_m2,aabb_aspect_ratio,size_x,size_y,size_z");

            foreach (SegmentFeatures feature in features)
            {
                writer.WriteLine(string.Join(",",
                    feature.SegmentIndex.ToString(CultureInfo.InvariantCulture),
                    feature.PointCount.ToString(CultureInfo.InvariantCulture),
                    feature.Linearity.ToString("F6", CultureInfo.InvariantCulture),
                    feature.Planarity.ToString("F6", CultureInfo.InvariantCulture),
                    feature.Sphericity.ToString("F6", CultureInfo.InvariantCulture),
                    feature.Omnivariance.ToString("F6", CultureInfo.InvariantCulture),
                    feature.Anisotropy.ToString("F6", CultureInfo.InvariantCulture),
                    feature.SurfaceVariation.ToString("F6", CultureInfo.InvariantCulture),
                    feature.Verticality.ToString("F6", CultureInfo.InvariantCulture),
                    feature.AverageHeight.ToString("F6", CultureInfo.InvariantCulture),
                    feature.AverageCurvature.ToString("F6", CultureInfo.InvariantCulture),
                    feature.CentroidZ.ToString("F6", CultureInfo.InvariantCulture),
                    feature.NormalZ.ToString("F6", CultureInfo.InvariantCulture),
                    feature.AreaM2.ToString("F6", CultureInfo.InvariantCulture),
                    feature.AABBAspectRatio.ToString("F6", CultureInfo.InvariantCulture),
                    feature.SizeX.ToString("F6", CultureInfo.InvariantCulture),
                    feature.SizeY.ToString("F6", CultureInfo.InvariantCulture),
                    feature.SizeZ.ToString("F6", CultureInfo.InvariantCulture)));
            }
        }
    }
}
