namespace PointCloudEngine.Features
{
    /// <summary>
    /// PCA and geometry descriptors extracted from a segment cluster.
    /// These descriptors are the handoff artifact between segmentation and
    /// future Random Forest / XGBoost classifiers.
    /// </summary>
    public sealed class SegmentFeatures
    {
        public int SegmentIndex { get; init; }
        public int PointCount { get; init; }

        public float Linearity { get; init; }
        public float Planarity { get; init; }
        public float Sphericity { get; init; }
        public float Omnivariance { get; init; }
        public float Anisotropy { get; init; }
        public float SurfaceVariation { get; init; }
        public float Verticality { get; init; }

        public float AverageHeight { get; init; }
        public float AverageCurvature { get; init; }
        public float CentroidX { get; init; }
        public float CentroidY { get; init; }
        public float CentroidZ { get; init; }
        public float NormalZ { get; init; }
        public float AreaM2 { get; init; }
        public float AABBAspectRatio { get; init; }
        public float DensityPointsPerM3 { get; init; }
        public float AverageRed { get; init; }
        public float AverageGreen { get; init; }
        public float AverageBlue { get; init; }
        public float RgbStdDev { get; init; }
        public float RgbRange { get; init; }
        public float AverageIntensity { get; init; }
        public bool HasRgb { get; init; }
        public bool HasIntensity { get; init; }

        public float MinX { get; init; }
        public float MinY { get; init; }
        public float MinZ { get; init; }
        public float MaxX { get; init; }
        public float MaxY { get; init; }
        public float MaxZ { get; init; }
        public float SizeX { get; init; }
        public float SizeY { get; init; }
        public float SizeZ { get; init; }
    }
}
