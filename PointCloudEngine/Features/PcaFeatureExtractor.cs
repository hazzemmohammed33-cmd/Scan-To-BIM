using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MathNet.Numerics.LinearAlgebra;
using PointCloudEngine.Models;

namespace PointCloudEngine.Features
{
    /// <summary>
    /// Extracts PCA-derived geometric descriptors from each segment cluster.
    /// This is the active architectural replacement for the old RANSAC-centric
    /// Stage 5 and prepares the repo for Region -> PCA -> RF workflows.
    /// </summary>
    public sealed class PcaFeatureExtractor : ISegmentFeatureExtractor
    {
        private readonly bool _parallelize;

        public PcaFeatureExtractor(bool parallelize = false)
        {
            _parallelize = parallelize;
        }

        public string Name => "PCA Feature Extractor";

        public IReadOnlyList<SegmentFeatures> Extract(IReadOnlyList<SegmentCluster> segments)
        {
            if (segments == null)
                throw new ArgumentNullException(nameof(segments));

            if (!_parallelize || segments.Count < 2)
            {
                var features = new List<SegmentFeatures>(segments.Count);
                foreach (SegmentCluster segment in segments)
                {
                    features.Add(ExtractSegment(segment));
                }

                return features;
            }

            var parallelFeatures = new SegmentFeatures[segments.Count];
            Parallel.For(0, segments.Count, i =>
            {
                parallelFeatures[i] = ExtractSegment(segments[i]);
            });

            return parallelFeatures;
        }

        private static SegmentFeatures ExtractSegment(SegmentCluster segment)
        {
            if (segment.Count < 3)
            {
                return new SegmentFeatures
                {
                    SegmentIndex = segment.Index,
                    PointCount = segment.Count,
                    AverageHeight = segment.AverageHeight,
                    AverageCurvature = ComputeAverageCurvature(segment.Points),
                    SizeX = segment.BoundingBox.SizeX,
                    SizeY = segment.BoundingBox.SizeY,
                    SizeZ = segment.BoundingBox.SizeZ
                };
            }

            double cx = 0.0, cy = 0.0, cz = 0.0;
            foreach (PointWithNormal point in segment.Points)
            {
                cx += point.X;
                cy += point.Y;
                cz += point.Z;
            }

            cx /= segment.Count;
            cy /= segment.Count;
            cz /= segment.Count;

            double[,] covariance = new double[3, 3];
            foreach (PointWithNormal point in segment.Points)
            {
                double dx = point.X - cx;
                double dy = point.Y - cy;
                double dz = point.Z - cz;

                covariance[0, 0] += dx * dx;
                covariance[0, 1] += dx * dy;
                covariance[0, 2] += dx * dz;
                covariance[1, 0] += dy * dx;
                covariance[1, 1] += dy * dy;
                covariance[1, 2] += dy * dz;
                covariance[2, 0] += dz * dx;
                covariance[2, 1] += dz * dy;
                covariance[2, 2] += dz * dz;
            }

            double scale = 1.0 / segment.Count;
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    covariance[r, c] *= scale;
                }
            }

            var matrix = Matrix<double>.Build.DenseOfArray(covariance);
            var svd = matrix.Svd(computeVectors: true);
            double lambda1 = Math.Max(svd.S[0], 1e-12);
            double lambda2 = Math.Max(svd.S[1], 0.0);
            double lambda3 = Math.Max(svd.S[2], 0.0);
            double lambdaSum = Math.Max(lambda1 + lambda2 + lambda3, 1e-12);

            double linearity = (lambda1 - lambda2) / lambda1;
            double planarity = (lambda2 - lambda3) / lambda1;
            double sphericity = lambda3 / lambda1;
            double omnivariance = Math.Pow(Math.Max(lambda1 * lambda2 * lambda3, 0.0), 1.0 / 3.0);
            double anisotropy = (lambda1 - lambda3) / lambda1;
            double surfaceVariation = lambda3 / lambdaSum;

            // Principal direction is the first right singular vector.
            var principalDirection = svd.VT.Transpose().Column(0);
            double verticality = 1.0 - Math.Abs(principalDirection[2]);

            return new SegmentFeatures
            {
                SegmentIndex = segment.Index,
                PointCount = segment.Count,
                Linearity = (float)linearity,
                Planarity = (float)planarity,
                Sphericity = (float)sphericity,
                Omnivariance = (float)omnivariance,
                Anisotropy = (float)anisotropy,
                SurfaceVariation = (float)surfaceVariation,
                Verticality = (float)verticality,
                AverageHeight = segment.AverageHeight,
                AverageCurvature = ComputeAverageCurvature(segment.Points),
                SizeX = segment.BoundingBox.SizeX,
                SizeY = segment.BoundingBox.SizeY,
                SizeZ = segment.BoundingBox.SizeZ
            };
        }

        private static float ComputeAverageCurvature(IReadOnlyList<PointWithNormal> points)
        {
            double sum = 0.0;
            foreach (PointWithNormal point in points)
            {
                sum += point.Curvature;
            }

            return (float)(sum / points.Count);
        }
    }
}
