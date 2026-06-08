using Autodesk.Revit.DB;

namespace ScanToBIMStudio.ScanToBim
{
    public sealed class RevitOpeningCreationService
    {
        public Opening Create(
            Document document,
            Wall host,
            AiRevitAction action,
            CoordinateStatus? coordinates = null)
        {
            (XYZ start, XYZ end) = GetCorners(action, coordinates);
            return document.Create.NewOpening(host, start, end);
        }

        public static (XYZ Start, XYZ End) GetCorners(
            AiRevitAction action,
            CoordinateStatus? coordinates = null)
        {
            List<List<double>> points = action.Parameters.Opening.CornerPoints;
            ValidateCornerPoints(points);
            return coordinates == null
                ? (ToXyz(points[0]), ToXyz(points[1]))
                : (
                    RevitProjectionService.ToTransformedXyz(
                        points[0],
                        coordinates),
                    RevitProjectionService.ToTransformedXyz(
                        points[1],
                        coordinates)
                );
        }

        public static void ValidateCornerPoints(IReadOnlyList<List<double>> points)
            => RevitTopologyReferenceValidator.ValidateCornerPoints(points);

        private static XYZ ToXyz(IReadOnlyList<double> point) =>
            new XYZ(
                RevitProjectionService.ToFeet(point[0]),
                RevitProjectionService.ToFeet(point[1]),
                RevitProjectionService.ToFeet(point[2]));
    }
}
