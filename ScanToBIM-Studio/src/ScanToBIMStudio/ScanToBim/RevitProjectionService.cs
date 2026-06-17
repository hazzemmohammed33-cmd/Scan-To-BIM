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
            IReadOnlyList<IReadOnlyList<double>> projected =
                ProjectWallCreationCenterlineMeters(action);
            double baseZ = projected[0][2];
            XYZ start = ToXyz(projected[0][0], projected[0][1], baseZ);
            XYZ end = ToXyz(projected[1][0], projected[1][1], baseZ);
            return Line.CreateBound(start, end);
        }

        public Line ProjectWall(AiRevitAction action, CoordinateStatus coordinates)
        {
            List<List<double>> points = action.Parameters.Geometry.Centerline;
            if (points.Count != 2 || points.Any(point => point.Count != 3))
            {
                throw new InvalidOperationException(
                    "Wall centerline must contain two XYZ points.");
            }
            IReadOnlyList<IReadOnlyList<double>> projected =
                ProjectWallCreationCenterlineMeters(action);
            return Line.CreateBound(
                ToTransformedXyz(projected[0], coordinates),
                ToTransformedXyz(projected[1], coordinates));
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

        public CurveLoop ProjectHorizontalProfile(
            AiRevitAction action,
            CoordinateStatus coordinates)
        {
            ProfileBounds bounds = action.Parameters.Geometry.ProfileBounds
                ?? throw new InvalidOperationException(
                    "Profile bounds are required.");
            if (bounds.Min.Count != 3 || bounds.Max.Count != 3)
            {
                throw new InvalidOperationException(
                    "Profile bounds must contain XYZ values.");
            }
            double elevation = action.Parameters.Geometry.ElevationM
                ?? throw new InvalidOperationException(
                    "Profile elevation is required.");
            XYZ[] points =
            {
                ToTransformedXyz(
                    new[] { bounds.Min[0], bounds.Min[1], elevation },
                    coordinates),
                ToTransformedXyz(
                    new[] { bounds.Max[0], bounds.Min[1], elevation },
                    coordinates),
                ToTransformedXyz(
                    new[] { bounds.Max[0], bounds.Max[1], elevation },
                    coordinates),
                ToTransformedXyz(
                    new[] { bounds.Min[0], bounds.Max[1], elevation },
                    coordinates)
            };
            var loop = new CurveLoop();
            for (int index = 0; index < points.Length; index++)
            {
                loop.Append(
                    Line.CreateBound(
                        points[index],
                        points[(index + 1) % points.Length]));
            }
            return loop;
        }

        public XYZ ProjectPoint(
            IReadOnlyList<double> point,
            CoordinateStatus coordinates) =>
            ToTransformedXyz(point, coordinates);

        public Line ProjectBeam(
            AiRevitAction action,
            CoordinateStatus coordinates)
        {
            List<List<double>> points = action.Parameters.Geometry.Centerline;
            if (points.Count != 2 || points.Any(point => point.Count != 3))
            {
                throw new InvalidOperationException(
                    "Beam centerline must contain two XYZ points.");
            }
            return Line.CreateBound(
                ToTransformedXyz(points[0], coordinates),
                ToTransformedXyz(points[1], coordinates));
        }

        public static double ToFeet(double meters) => meters * FeetPerMeter;
        public static double ToMeters(double feet) => feet / FeetPerMeter;

        public static IReadOnlyList<IReadOnlyList<double>>
            ProjectWallCreationCenterlineMeters(
            AiRevitAction action)
        {
            RevitGeometry geometry = action.Parameters.Geometry;
            if (!string.Equals(
                    geometry.LocationLine,
                    "finish_face_interior",
                    StringComparison.OrdinalIgnoreCase))
            {
                return geometry.Centerline;
            }

            if (geometry.ThicknessM == null || geometry.ThicknessM <= 0)
            {
                throw new InvalidOperationException(
                    "Interior finish-face wall projection requires a positive wall thickness.");
            }

            (double nx, double ny) = InteriorFaceNormal(action);
            double offset = geometry.ThicknessM.Value / 2.0;
            return geometry.Centerline
                .Select(point => new List<double>
                {
                    point[0] - nx * offset,
                    point[1] - ny * offset,
                    point[2]
                })
                .ToList();
        }

        private static (double X, double Y) InteriorFaceNormal(
            AiRevitAction action)
        {
            RevitGeometry geometry = action.Parameters.Geometry;
            if (geometry.InteriorFaceNormal.Count >= 2)
            {
                double x = geometry.InteriorFaceNormal[0];
                double y = geometry.InteriorFaceNormal[1];
                double length = Math.Sqrt(x * x + y * y);
                if (length > 0)
                {
                    return (x / length, y / length);
                }
            }

            return action.Parameters.HostKey switch
            {
                "wall:south" => (0, 1),
                "wall:east" => (-1, 0),
                "wall:north" => (0, -1),
                "wall:west" => (1, 0),
                _ => throw new InvalidOperationException(
                    "Interior finish-face wall projection requires an interior face normal.")
            };
        }

        public static XYZ ToTransformedXyz(
            IReadOnlyList<double> point,
            CoordinateStatus coordinates)
        {
            if (point.Count != 3)
            {
                throw new InvalidOperationException("Point must contain XYZ values.");
            }
            IReadOnlyList<double> matrix = EffectiveMatrix(coordinates);
            double x =
                matrix[0] * point[0] +
                matrix[1] * point[1] +
                matrix[2] * point[2] +
                matrix[3];
            double y =
                matrix[4] * point[0] +
                matrix[5] * point[1] +
                matrix[6] * point[2] +
                matrix[7];
            double z =
                matrix[8] * point[0] +
                matrix[9] * point[1] +
                matrix[10] * point[2] +
                matrix[11];
            return ToXyz(x, y, z);
        }

        public static IReadOnlyList<double> EffectiveMatrix(
            CoordinateStatus coordinates)
        {
            if (coordinates.LocalToProject.Count == 0)
            {
                return new double[]
                {
                    1, 0, 0, 0,
                    0, 1, 0, 0,
                    0, 0, 1, 0,
                    0, 0, 0, 1
                };
            }
            if (coordinates.LocalToProject.Count != 16 ||
                coordinates.LocalToProject.Any(
                    value => double.IsNaN(value) || double.IsInfinity(value)))
            {
                throw new InvalidOperationException(
                    "local_to_project must contain 16 finite values.");
            }
            double determinant =
                coordinates.LocalToProject[0] * (
                    coordinates.LocalToProject[5] *
                    coordinates.LocalToProject[10] -
                    coordinates.LocalToProject[6] *
                    coordinates.LocalToProject[9]) -
                coordinates.LocalToProject[1] * (
                    coordinates.LocalToProject[4] *
                    coordinates.LocalToProject[10] -
                    coordinates.LocalToProject[6] *
                    coordinates.LocalToProject[8]) +
                coordinates.LocalToProject[2] * (
                    coordinates.LocalToProject[4] *
                    coordinates.LocalToProject[9] -
                    coordinates.LocalToProject[5] *
                    coordinates.LocalToProject[8]);
            if (Math.Abs(determinant) <= 1e-9)
            {
                throw new InvalidOperationException(
                    "local_to_project must be invertible.");
            }
            return coordinates.LocalToProject;
        }

        private static XYZ ToXyz(double x, double y, double z) =>
            new XYZ(ToFeet(x), ToFeet(y), ToFeet(z));
    }
}

