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
                    CentroidX = (segment.BoundingBox.Min.X + segment.BoundingBox.Max.X) * 0.5f,
                    CentroidY = (segment.BoundingBox.Min.Y + segment.BoundingBox.Max.Y) * 0.5f,
                    CentroidZ = segment.AverageHeight,
                    NormalZ = 0f,
                    AreaM2 = ComputeFallbackArea(segment.BoundingBox.SizeX, segment.BoundingBox.SizeY, segment.BoundingBox.SizeZ),
                    AABBAspectRatio = ComputeAabbAspectRatio(segment.BoundingBox.SizeX, segment.BoundingBox.SizeY, segment.BoundingBox.SizeZ),
                    DensityPointsPerM3 = ComputeDensity(segment),
                    AverageRed = ComputeAverageRed(segment.Points),
                    AverageGreen = ComputeAverageGreen(segment.Points),
                    AverageBlue = ComputeAverageBlue(segment.Points),
                    AverageIntensity = ComputeAverageIntensity(segment.Points),
                    HasRgb = HasRgb(segment.Points),
                    HasIntensity = HasIntensity(segment.Points),
                    MinX = segment.BoundingBox.Min.X,
                    MinY = segment.BoundingBox.Min.Y,
                    MinZ = segment.BoundingBox.Min.Z,
                    MaxX = segment.BoundingBox.Max.X,
                    MaxY = segment.BoundingBox.Max.Y,
                    MaxZ = segment.BoundingBox.Max.Z,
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
            var eigenVectors = svd.VT.Transpose();
            var principalDirection = eigenVectors.Column(0);
            var secondaryDirection = eigenVectors.Column(1);
            var normalDirection = eigenVectors.Column(2);
            double verticality = 1.0 - Math.Abs(principalDirection[2]);
            double projectedArea = ComputeProjectedArea(segment.Points, cx, cy, cz, principalDirection, secondaryDirection);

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
                CentroidX = (float)cx,
                CentroidY = (float)cy,
                CentroidZ = (float)cz,
                NormalZ = (float)normalDirection[2],
                AreaM2 = (float)projectedArea,
                AABBAspectRatio = ComputeAabbAspectRatio(segment.BoundingBox.SizeX, segment.BoundingBox.SizeY, segment.BoundingBox.SizeZ),
                DensityPointsPerM3 = ComputeDensity(segment),
                AverageRed = ComputeAverageRed(segment.Points),
                AverageGreen = ComputeAverageGreen(segment.Points),
                AverageBlue = ComputeAverageBlue(segment.Points),
                RgbStdDev = ComputeRgbStdDev(segment.Points),
                RgbRange = ComputeRgbRange(segment.Points),
                AverageIntensity = ComputeAverageIntensity(segment.Points),
                HasRgb = HasRgb(segment.Points),
                HasIntensity = HasIntensity(segment.Points),
                MinX = segment.BoundingBox.Min.X,
                MinY = segment.BoundingBox.Min.Y,
                MinZ = segment.BoundingBox.Min.Z,
                MaxX = segment.BoundingBox.Max.X,
                MaxY = segment.BoundingBox.Max.Y,
                MaxZ = segment.BoundingBox.Max.Z,
                SizeX = segment.BoundingBox.SizeX,
                SizeY = segment.BoundingBox.SizeY,
                SizeZ = segment.BoundingBox.SizeZ
            };
        }

        private static double ComputeProjectedArea(
            IReadOnlyList<PointWithNormal> points,
            double cx,
            double cy,
            double cz,
            Vector<double> axisU,
            Vector<double> axisV)
        {
            double minU = double.MaxValue, minV = double.MaxValue;
            double maxU = double.MinValue, maxV = double.MinValue;

            foreach (PointWithNormal point in points)
            {
                double dx = point.X - cx;
                double dy = point.Y - cy;
                double dz = point.Z - cz;
                double u = dx * axisU[0] + dy * axisU[1] + dz * axisU[2];
                double v = dx * axisV[0] + dy * axisV[1] + dz * axisV[2];

                if (u < minU) minU = u;
                if (u > maxU) maxU = u;
                if (v < minV) minV = v;
                if (v > maxV) maxV = v;
            }

            double area = Math.Max(0.0, maxU - minU) * Math.Max(0.0, maxV - minV);
            return double.IsFinite(area) ? area : 0.0;
        }

        private static float ComputeFallbackArea(float sizeX, float sizeY, float sizeZ)
        {
            Span<float> sizes = stackalloc[] { Math.Max(0f, sizeX), Math.Max(0f, sizeY), Math.Max(0f, sizeZ) };
            sizes.Sort();
            float area = sizes[1] * sizes[2];
            return float.IsFinite(area) ? area : 0f;
        }

        private static float ComputeAabbAspectRatio(float sizeX, float sizeY, float sizeZ)
        {
            const float epsilon = 1e-6f;
            Span<float> sizes = stackalloc[] { Math.Max(0f, sizeX), Math.Max(0f, sizeY), Math.Max(0f, sizeZ) };
            sizes.Sort();

            float longest = sizes[2];
            float shortest = sizes[0] > epsilon ? sizes[0] : (sizes[1] > epsilon ? sizes[1] : longest);
            if (shortest <= epsilon)
            {
                return 1f;
            }

            float aspect = longest / shortest;
            return float.IsFinite(aspect) && aspect >= 1f ? aspect : 1f;
        }

        private static float ComputeAverageCurvature(IReadOnlyList<PointWithNormal> points)
        {
            if (points.Count == 0)
            {
                return 0f;
            }

            double sum = 0.0;
            foreach (PointWithNormal point in points)
            {
                sum += point.Curvature;
            }

            return (float)(sum / points.Count);
        }

        private static float ComputeDensity(SegmentCluster segment)
        {
            float volume = Math.Max(0f, segment.BoundingBox.SizeX) *
                           Math.Max(0f, segment.BoundingBox.SizeY) *
                           Math.Max(0f, segment.BoundingBox.SizeZ);
            if (!float.IsFinite(volume) || volume <= 1e-6f)
            {
                return 0f;
            }

            return segment.Count / volume;
        }

        private static bool HasRgb(IReadOnlyList<PointWithNormal> points)
        {
            foreach (PointWithNormal point in points)
            {
                if (point.HasRgb)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasIntensity(IReadOnlyList<PointWithNormal> points)
        {
            foreach (PointWithNormal point in points)
            {
                if (point.HasIntensity)
                {
                    return true;
                }
            }

            return false;
        }

        private static float ComputeAverageRed(IReadOnlyList<PointWithNormal> points) => ComputeAverageColor(points, 0);
        private static float ComputeAverageGreen(IReadOnlyList<PointWithNormal> points) => ComputeAverageColor(points, 1);
        private static float ComputeAverageBlue(IReadOnlyList<PointWithNormal> points) => ComputeAverageColor(points, 2);

        private static float ComputeAverageColor(IReadOnlyList<PointWithNormal> points, int channel)
        {
            double sum = 0.0;
            int count = 0;
            foreach (PointWithNormal point in points)
            {
                if (!point.HasRgb)
                {
                    continue;
                }

                sum += channel switch
                {
                    0 => point.R!.Value,
                    1 => point.G!.Value,
                    _ => point.B!.Value
                };
                count++;
            }

            return count == 0 ? 0f : (float)(sum / count);
        }

        private static float ComputeRgbStdDev(IReadOnlyList<PointWithNormal> points)
        {
            double sum = 0.0;
            double sumSquared = 0.0;
            int count = 0;
            foreach (PointWithNormal point in points)
            {
                if (!point.HasRgb)
                {
                    continue;
                }

                double luminance = (point.R!.Value + point.G!.Value + point.B!.Value) / 3.0;
                sum += luminance;
                sumSquared += luminance * luminance;
                count++;
            }

            if (count == 0)
            {
                return 0f;
            }

            double mean = sum / count;
            double variance = Math.Max(0.0, (sumSquared / count) - (mean * mean));
            return (float)Math.Sqrt(variance);
        }

        private static float ComputeRgbRange(IReadOnlyList<PointWithNormal> points)
        {
            int min = 255;
            int max = 0;
            int count = 0;
            foreach (PointWithNormal point in points)
            {
                if (!point.HasRgb)
                {
                    continue;
                }

                min = Math.Min(min, Math.Min(point.R!.Value, Math.Min(point.G!.Value, point.B!.Value)));
                max = Math.Max(max, Math.Max(point.R!.Value, Math.Max(point.G!.Value, point.B!.Value)));
                count++;
            }

            return count == 0 ? 0f : max - min;
        }

        private static float ComputeAverageIntensity(IReadOnlyList<PointWithNormal> points)
        {
            double sum = 0.0;
            int count = 0;
            foreach (PointWithNormal point in points)
            {
                if (point.Intensity is float intensity)
                {
                    sum += intensity;
                    count++;
                }
            }

            return count == 0 ? 0f : (float)(sum / count);
        }
    }
}
