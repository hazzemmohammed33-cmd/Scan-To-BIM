using System;
using System.Collections.Generic;

namespace PointCloudEngine.Models
{
    /// <summary>
    /// Represents a planar surface detected by RANSAC within a single cluster.
    /// This is the primary output of Stage 5 and the input to Stage 6 (JSON export).
    /// </summary>
    public class DetectedPlane
    {
        // ── Plane equation: Ax + By + Cz + D = 0 ──
        // (A, B, C) is the unit normal vector of the plane
        // D is the signed distance from the origin
        public float A { get; set; }
        public float B { get; set; }
        public float C { get; set; }
        public float D { get; set; }

        // ── Inlier points (the points that actually lie on this plane) ──
        public List<PointWithNormal> Inliers { get; set; }

        // ── Confidence score (0.0 = garbage, 1.0 = perfect plane) ──
        public float Confidence { get; set; }

        // ── Classification label (assigned later based on normal direction) ──
        // "Wall", "Floor", "Ceiling", or "Unknown"
        public string Label { get; set; } = "Unknown";

        // ── Cluster index (which Region Growing cluster this came from) ──
        public int ClusterIndex { get; set; }

        /// <summary>
        /// Quick classification based on the plane's normal direction.
        /// If the normal is mostly vertical (Z-dominant), it's a floor or ceiling.
        /// If the normal is mostly horizontal, it's a wall.
        /// </summary>
        public void Classify(float verticalThresholdDegrees = 30.0f)
        {
            // The absolute Z-component of the normal tells us the angle from horizontal.
            // A perfectly horizontal surface (floor/ceiling) has C ≈ ±1.
            // A perfectly vertical surface (wall) has C ≈ 0.
            float absZ = Math.Abs(C);
            // cos(90° - threshold) tells us: "if the angle between the normal and horizontal
            // is less than verticalThresholdDegrees, treat it as a wall."
            float thresholdCos = (float)Math.Cos((90.0 - verticalThresholdDegrees) * Math.PI / 180.0);

            if (absZ > thresholdCos)
            {
                // Normal points mostly up or down → horizontal surface
                // C > 0 means normal faces up → floor; C < 0 means normal faces down → ceiling
                Label = C > 0 ? "Floor" : "Ceiling";
            }
            else
            {
                Label = "Wall";
            }
        }

        public override string ToString() =>
            $"Plane({A:F4}, {B:F4}, {C:F4}, {D:F4}) " +
            $"| {Label} | Confidence: {Confidence:P1} | Inliers: {Inliers?.Count ?? 0}";
    }
}
