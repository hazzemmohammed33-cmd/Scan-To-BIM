using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitProjectionService
    {
        private const double FeetPerMeter = 3.28083989501312;

        public Line ProjectWall(AiRevitAction action)
        {
            List<List<double>> points = action.Parameters.Geometry.Centerline;
            if (points.Count != 2 || points.Any(point => point.Count != 3))
            {
                throw new InvalidOperationException("Wall centerline must contain two XYZ points.");
            }
            double baseZ = points[0][2];
            XYZ start = ToXyz(points[0][0], points[0][1], baseZ);
            XYZ end = ToXyz(points[1][0], points[1][1], baseZ);
            return Line.CreateBound(start, end);
        }

        public CurveLoop ProjectHorizontalProfile(AiRevitAction action)
        {
            ProfileBounds bounds = action.Parameters.Geometry.ProfileBounds
                ?? throw new InvalidOperationException("Profile bounds are required.");
            if (bounds.Min.Count != 3 || bounds.Max.Count != 3)
            {
                throw new InvalidOperationException("Profile bounds must contain XYZ values.");
            }
            double elevation = action.Parameters.Geometry.ElevationM
                ?? throw new InvalidOperationException("Profile elevation is required.");
            XYZ p0 = ToXyz(bounds.Min[0], bounds.Min[1], elevation);
            XYZ p1 = ToXyz(bounds.Max[0], bounds.Min[1], elevation);
            XYZ p2 = ToXyz(bounds.Max[0], bounds.Max[1], elevation);
            XYZ p3 = ToXyz(bounds.Min[0], bounds.Max[1], elevation);
            var loop = new CurveLoop();
            loop.Append(Line.CreateBound(p0, p1));
            loop.Append(Line.CreateBound(p1, p2));
            loop.Append(Line.CreateBound(p2, p3));
            loop.Append(Line.CreateBound(p3, p0));
            return loop;
        }

        public static double ToFeet(double meters) => meters * FeetPerMeter;

        private static XYZ ToXyz(double x, double y, double z) =>
            new XYZ(ToFeet(x), ToFeet(y), ToFeet(z));
    }
}

