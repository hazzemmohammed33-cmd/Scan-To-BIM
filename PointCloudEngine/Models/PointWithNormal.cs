namespace PointCloudEngine.Models
{
    /// <summary>
    /// A 3D point that also carries an estimated surface normal.
    /// Built from Point3D after Stage 3 (Normal Estimation).
    /// Nx, Ny, Nz form a unit vector pointing outward from the surface.
    /// </summary>
    public struct PointWithNormal
    {
        // Position (same as Point3D)
        public float X, Y, Z;

        // Normal vector (unit length — always magnitude of 1.0)
        public float Nx, Ny, Nz;
        public float Curvature;

        public PointWithNormal(float x, float y, float z, float nx, float ny, float nz, float curvature = 0.0f)
        {
            X = x; Y = y; Z = z;
            Nx = nx; Ny = ny; Nz = nz;
            Curvature = curvature;
        }

        public Point3D ToPoint3D() => new Point3D(X, Y, Z);

        public override string ToString() =>
            $"({X:F4}, {Y:F4}, {Z:F4}) → N({Nx:F4}, {Ny:F4}, {Nz:F4})";
    }
}
