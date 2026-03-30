using System.Collections.Generic;
using Rhino.Geometry;

namespace BimGenerator
{
    public class SegmentedPlaneData
    {
        // Ax + By + Cz + D = 0
        public double A { get; set; }
        public double B { get; set; }
        public double C { get; set; }
        public double D { get; set; }
        
        // Boundary points (projected onto the plane)
        public List<Point3d> BoundaryPoints { get; set; }
        
        // Semantic label
        public string Label { get; set; } // "Wall", "Floor", "Ceiling"
    }

    public static class MockDataFactory
    {
        public static List<SegmentedPlaneData> GetMockData()
        {
            var data = new List<SegmentedPlaneData>();

            // Mock Wall (Vertical, parallel to XZ plane, offset by Y=5)
            // A=0, B=1, C=0, D=-5 (so y=5)
            var wall = new SegmentedPlaneData
            {
                A = 0, B = 1, C = 0, D = -5,
                Label = "Wall",
                BoundaryPoints = new List<Point3d>
                {
                    new Point3d(0, 5, 0),
                    new Point3d(10, 5, 0),
                    new Point3d(10, 5, 3), // height of 3m
                    new Point3d(0, 5, 3)
                }
            };
            data.Add(wall);

            // Mock Floor (Horizontal, XY plane, offset by Z=0)
            // A=0, B=0, C=1, D=0
            var floor = new SegmentedPlaneData
            {
                A = 0, B = 0, C = 1, D = 0,
                Label = "Floor",
                BoundaryPoints = new List<Point3d>
                {
                    new Point3d(0, 0, 0),
                    new Point3d(10, 0, 0),
                    new Point3d(10, 10, 0),
                    new Point3d(0, 10, 0)
                }
            };
            data.Add(floor);

            // Mock Ceiling (Horizontal, XY plane, offset by Z=3)
            // A=0, B=0, C=1, D=-3 (so z=3)
            var ceiling = new SegmentedPlaneData
            {
                A = 0, B = 0, C = 1, D = -3,
                Label = "Ceiling",
                BoundaryPoints = new List<Point3d>
                {
                    new Point3d(0, 0, 3),
                    new Point3d(10, 0, 3),
                    new Point3d(10, 10, 3),
                    new Point3d(0, 10, 3)
                }
            };
            data.Add(ceiling);

            return data;
        }
    }
}
