namespace PointCloudEngine.Models
{
    /// <summary>
    /// A 3D point that also carries an estimated surface normal.
    /// Built from Point3D after normal estimation.
    /// </summary>
    public struct PointWithNormal
    {
        public float X, Y, Z;
        public float Nx, Ny, Nz;
        public float Curvature;
        public byte? R, G, B;
        public float? Intensity;

        public bool HasRgb => R.HasValue && G.HasValue && B.HasValue;
        public bool HasIntensity => Intensity.HasValue;

        public PointWithNormal(
            float x,
            float y,
            float z,
            float nx,
            float ny,
            float nz,
            float curvature = 0.0f,
            byte? r = null,
            byte? g = null,
            byte? b = null,
            float? intensity = null)
        {
            X = x; Y = y; Z = z;
            Nx = nx; Ny = ny; Nz = nz;
            Curvature = curvature;
            R = r; G = g; B = b;
            Intensity = intensity;
        }

        public Point3D ToPoint3D() => new Point3D(X, Y, Z, R, G, B, Intensity);

        public override string ToString() =>
            $"({X:F4}, {Y:F4}, {Z:F4}) -> N({Nx:F4}, {Ny:F4}, {Nz:F4})";
    }
}
