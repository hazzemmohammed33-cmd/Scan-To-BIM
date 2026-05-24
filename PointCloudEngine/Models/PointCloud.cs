using System;
using System.Collections.Generic;

namespace PointCloudEngine.Models
{
    /// <summary>
    /// Represents a single 3D point. Uses float for memory efficiency with large clouds.
    /// Struct avoids heap allocation — critical for millions of points.
    /// </summary>
    public struct Point3D
    {
        public float X, Y, Z;
        public byte R, G, B;
        public bool HasColor;


        public Point3D(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
            R = 0;
            G = 0;
            B = 0;
            HasColor = false;
        }

        public Point3D(float x, float y, float z, byte r, byte g, byte b)
        {
            X = x;
            Y = y;
            Z = z;
            R = r;
            G = g;
            B = b;
            HasColor = true;
        }

        public override string ToString() => $"({X:F4}, {Y:F4}, {Z:F4})";
    }

    /// <summary>
    /// Axis-aligned bounding box for a point cloud.
    /// </summary>
    public struct BoundingBox
    {
        public Point3D Min;
        public Point3D Max;

        /// <summary>Size along each axis.</summary>
        public float SizeX => Max.X - Min.X;
        public float SizeY => Max.Y - Min.Y;
        public float SizeZ => Max.Z - Min.Z;

        public override string ToString() =>
            $"Min{Min} → Max{Max}  Size({SizeX:F2} x {SizeY:F2} x {SizeZ:F2})";
    }

    /// <summary>
    /// Container for a collection of 3D points with utility properties.
    /// This class will be extended in later stages to carry normals and labels.
    /// </summary>
    public class PointCloud
    {
        public List<Point3D> Points { get; }

        public int Count => Points.Count;

        public bool HasColor
        {
            get
            {
                if (Points.Count == 0)
                {
                    return false;
                }

                foreach (Point3D point in Points)
                {
                    if (!point.HasColor)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public PointCloud()
        {
            Points = new List<Point3D>();
        }

        

        public PointCloud(List<Point3D> points)
        {
            Points = points ?? throw new ArgumentNullException(nameof(points)); 
        }

        public PointCloud(int capacity)
        {
            Points = new List<Point3D>(capacity);
        }

        /// <summary>
        /// Computes the axis-aligned bounding box of all points.
        /// </summary>
        public BoundingBox GetBoundingBox()
        {
            if (Points.Count == 0)
                throw new InvalidOperationException("Cannot compute bounding box of an empty point cloud.");

            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;

            foreach (Point3D p in Points)
            {
                if (p.X < minX) minX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Z < minZ) minZ = p.Z;
                if (p.X > maxX) maxX = p.X;
                if (p.Y > maxY) maxY = p.Y;
                if (p.Z > maxZ) maxZ = p.Z;
            }

            return new BoundingBox
            {
                Min = new Point3D(minX, minY, minZ),
                Max = new Point3D(maxX, maxY, maxZ)
            };
        }
    }
}
