using System;
using System.Collections.Generic;
using PointCloudEngine.Models;

namespace PointCloudEngine.Normals
{
    /// <summary>
    /// A simple 3D KD-Tree for fast nearest-neighbor queries.
    /// Build once using Build(), then call KNearestNeighbors() many times.
    ///
    /// How it works:
    ///   - Recursively splits the point set along alternating axes (X, Y, Z)
    ///   - Each split goes through the median point
    ///   - Search prunes branches that cannot possibly contain closer neighbors
    /// </summary>
    public class KdTree
    {
        private KdNode? _root;

        // ── Internal node — hidden from outside, only KdTree needs to know about it ──
        private class KdNode
        {
            public Point3D Point;   // The point stored at this node
            public int Index;       // Original index in the input list
            public KdNode? Left;    // Points with smaller value on the split axis
            public KdNode? Right;   // Points with larger value on the split axis
            public int Axis;        // Which axis this node splits on: 0=X, 1=Y, 2=Z
        }

        // ── Build the tree ──────────────────────────────────────────────────────────
        /// <summary>
        /// Builds the KD-Tree from a list of points. Call this once before querying.
        /// </summary>
        public void Build(IList<Point3D> points)
        {
            // Pair each point with its original index so we can return indices later
            var indexed = new List<(Point3D pt, int idx)>(points.Count);
            for (int i = 0; i < points.Count; i++)
                indexed.Add((points[i], i));

            _root = BuildRecursive(indexed, depth: 0);
        }

        private KdNode? BuildRecursive(List<(Point3D pt, int idx)> pts, int depth)
        {
            if (pts.Count == 0) return null;

            // Cycle through axes: depth 0→X, 1→Y, 2→Z, 3→X, ...
            int axis = depth % 3;

            // Sort by current axis and pick the median as the split point
            pts.Sort((a, b) => GetAxis(a.pt, axis).CompareTo(GetAxis(b.pt, axis)));
            int mid = pts.Count / 2;

            var node = new KdNode
            {
                Point = pts[mid].pt,
                Index = pts[mid].idx,
                Axis  = axis
            };

            // Recurse on both halves
            node.Left  = BuildRecursive(pts.GetRange(0, mid), depth + 1);
            node.Right = BuildRecursive(pts.GetRange(mid + 1, pts.Count - mid - 1), depth + 1);

            return node;
        }

        // ── Query: find K nearest neighbors ────────────────────────────────────────
        /// <summary>
        /// Returns the indices (into the original list passed to Build) of the
        /// K nearest neighbors of the query point. Result size is at most K.
        /// </summary>
        public List<int> KNearestNeighbors(Point3D query, int k) //k is the number of neighbors to find
        {
            // We keep a sorted list of (squaredDistance → index), max size k
            // DuplicateKeyComparer lets us store multiple points at equal distances
            var heap = new SortedList<float, int>(new DuplicateKeyComparer());
            SearchKNN(_root, query, k, heap);
            return new List<int>(heap.Values);
        }

        private void SearchKNN(KdNode? node, Point3D query, int k,
                               SortedList<float, int> heap)
        {
            if (node == null) return;

            float dist = SquaredDist(query, node.Point); //distance between the query point and the current node

            // Keep this node if we have room, or if it's closer than our worst so far
            if (heap.Count < k)
            {
                heap.Add(dist, node.Index);
            }
            else if (dist < heap.Keys[heap.Count - 1])
            {
                heap.RemoveAt(heap.Count - 1); // remove farthest
                heap.Add(dist, node.Index);
            }

            // Decide which child to search first (the side our query is on)
            float axisDiff = GetAxis(query, node.Axis) - GetAxis(node.Point, node.Axis); //distance between query pt and node/split plane point (worst case distance)
            KdNode? first  = axisDiff <= 0 ? node.Left  : node.Right; 
            KdNode? second = axisDiff <= 0 ? node.Right : node.Left;

            // Always search the near side first
            SearchKNN(first, query, k, heap);

            // Only search the far side if it could contain a closer point
            float worstDist = heap.Count < k ? float.MaxValue : heap.Keys[heap.Count - 1];
            if (axisDiff * axisDiff < worstDist)
                SearchKNN(second, query, k, heap);
        }

        // ── Helpers ────────────────────────────────────────────────────────────────

        // Returns X, Y, or Z coordinate depending on axis (0, 1, 2)
        private static float GetAxis(Point3D p, int axis)
            => axis == 0 ? p.X : axis == 1 ? p.Y : p.Z;

        // Squared distance between two points — avoids slow Math.Sqrt()
        // (ranking by squared distance gives the same ordering as real distance)
        private static float SquaredDist(Point3D a, Point3D b)
        {
            float dx = a.X - b.X;
            float dy = a.Y - b.Y;
            float dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        // SortedList normally throws on duplicate keys — two points can be
        // equidistant (especially on flat walls), so we allow it by treating equal
        // distances as "slightly less than" each other.
        private class DuplicateKeyComparer : IComparer<float>
        {
            public int Compare(float x, float y) => x <= y ? -1 : 1;
        }
    }
}
