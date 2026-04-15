using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;

namespace BimGenerator
{
    public static class GeometryBuilder
    {
        public static Plane CreatePlaneFromCoefficients(double a, double b, double c, double d)
        {
            Vector3d normal = new Vector3d(a, b, c);
            normal.Unitize(); // Ensure it's a unit vector
            
            // To find an origin point on the plane
            Point3d origin = Point3d.Origin;
            
            if (Math.Abs(c) > 0.001) 
                origin = new Point3d(0, 0, -d / c);
            else if (Math.Abs(b) > 0.001) 
                origin = new Point3d(0, -d / b, 0);
            else if (Math.Abs(a) > 0.001) 
                origin = new Point3d(-d / a, 0, 0);

            return new Plane(origin, normal);
        }

        public static PolylineCurve CreateBoundaryCurve(List<Point3d> points)
        {
            if (points == null || points.Count < 3) return null;
            
            var closedPoints = new List<Point3d>(points);
            // Add the first point to the end if not already closed
            if (closedPoints[0].DistanceTo(closedPoints[closedPoints.Count - 1]) > 0.001)
            {
                closedPoints.Add(closedPoints[0]); 
            }
            
            Polyline polyline = new Polyline(closedPoints);
            return new PolylineCurve(polyline);
        }

        public static Brep CreateTrimmedSurface(PolylineCurve boundary, double tolerance)
        {
            if (boundary == null || !boundary.IsClosed) return null;

            // CreatePlanarBreps expects an array of curves
            Curve[] boundaries = new Curve[] { boundary };
            
            // Rhino will automatically calculate the underlying plane based on the curve
            Brep[] breps = Brep.CreatePlanarBreps(boundaries, tolerance);
            
            if (breps != null && breps.Length > 0)
            {
                return breps[0]; // Returns the planar face
            }
            
            return null; // Trimming failed
        }

        public static Brep CreateSolidWall(Brep planarFace, Vector3d planeNormal, double thickness)
        {
            if (planarFace == null || planarFace.Faces.Count == 0) return null;

            // Create an extrusion vector
            Vector3d extrusionPath = planeNormal * thickness;
            
            // Create a curve representing the extrusion path
            Line pathLine = new Line(Point3d.Origin, Point3d.Origin + extrusionPath);
            Curve pathCurve = new LineCurve(pathLine);
            
            // Extrude the face
            Brep solidExtrusion = planarFace.Faces[0].CreateExtrusion(pathCurve, true);
            
            if (solidExtrusion != null && solidExtrusion.SolidOrientation == BrepSolidOrientation.Inward)
            {
                solidExtrusion.Flip();
            }

            return solidExtrusion;
        }
    }
}
