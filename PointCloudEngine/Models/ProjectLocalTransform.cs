using System;

namespace PointCloudEngine.Models
{
    public sealed class ProjectLocalTransform
    {
        public string TransformId { get; init; } = "project-local-identity";
        public string SourceCoordinateSystem { get; init; } = "source";
        public string ProjectCoordinateSystem { get; init; } = "project-local";
        public string Units { get; init; } = "m";
        public string OriginPolicy { get; init; } = "identity";
        public double[] Matrix4x4 { get; init; } =
        [
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1
        ];

        public void Validate()
        {
            if (Matrix4x4.Length != 16)
            {
                throw new ArgumentException("Project-local transform matrix must contain 16 values.");
            }
        }
    }
}
