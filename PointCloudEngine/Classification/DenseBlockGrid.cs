using System;
using System.Collections.Generic;
using PointCloudEngine.Models;
using PointCloudEngine.Pipeline;

namespace PointCloudEngine.Classification
{
    public sealed class DenseSceneBlock
    {
        public required string BlockId { get; init; }
        public required Point3D OriginWorld { get; init; }
        public required float VoxelSizeM { get; init; }
        public required int GridSize { get; init; }
        public required float StrideM { get; init; }
        public required bool[][][] OccupancyGrid { get; init; }
        public required IReadOnlyList<int> PointIndices { get; init; }
        public int OccupiedVoxelCount { get; init; }
        public bool IsEmpty => PointIndices.Count == 0 || OccupiedVoxelCount == 0;

        public float BlockSizeM => VoxelSizeM * GridSize;

        public bool TryGetVoxelIndex(Point3D point, out int x, out int y, out int z)
        {
            x = y = z = -1;
            float blockSize = BlockSizeM;
            if (point.X < OriginWorld.X || point.Y < OriginWorld.Y || point.Z < OriginWorld.Z ||
                point.X > OriginWorld.X + blockSize || point.Y > OriginWorld.Y + blockSize || point.Z > OriginWorld.Z + blockSize)
            {
                return false;
            }

            x = ClampIndex((int)Math.Floor((point.X - OriginWorld.X) / VoxelSizeM), GridSize);
            y = ClampIndex((int)Math.Floor((point.Y - OriginWorld.Y) / VoxelSizeM), GridSize);
            z = ClampIndex((int)Math.Floor((point.Z - OriginWorld.Z) / VoxelSizeM), GridSize);
            return true;
        }

        private static int ClampIndex(int value, int gridSize)
        {
            if (value < 0) return 0;
            if (value >= gridSize) return gridSize - 1;
            return value;
        }
    }

    public static class DenseBlockGrid
    {
        public static IReadOnlyList<DenseSceneBlock> Enumerate(PointCloud cloud, DenseBimNetConfig config)
        {
            if (cloud == null)
                throw new ArgumentNullException(nameof(cloud));
            if (config == null)
                throw new ArgumentNullException(nameof(config));
            if (cloud.Count == 0)
                return Array.Empty<DenseSceneBlock>();

            BoundingBox bounds = cloud.GetBoundingBox();
            float blockSize = config.BlockSizeM;
            float stride = config.StrideM;
            if (blockSize <= 0f || stride <= 0f)
            {
                throw new InvalidOperationException("Dense BIM-Net block size and stride must be greater than zero.");
            }

            var blocks = new List<DenseSceneBlock>();
            int nx = AxisBlockCount(bounds.SizeX, blockSize, stride);
            int ny = AxisBlockCount(bounds.SizeY, blockSize, stride);
            int nz = AxisBlockCount(bounds.SizeZ, blockSize, stride);

            for (int ix = 0; ix < nx; ix++)
            {
                for (int iy = 0; iy < ny; iy++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        var origin = new Point3D(
                            bounds.Min.X + ix * stride,
                            bounds.Min.Y + iy * stride,
                            bounds.Min.Z + iz * stride);
                        blocks.Add(BuildBlock(cloud, config, origin, ix, iy, iz));
                    }
                }
            }

            return blocks;
        }

        private static int AxisBlockCount(float axisSize, float blockSize, float stride)
        {
            if (!float.IsFinite(axisSize) || axisSize <= blockSize)
            {
                return 1;
            }

            return Math.Max(1, (int)Math.Ceiling((axisSize - blockSize) / stride) + 1);
        }

        private static DenseSceneBlock BuildBlock(
            PointCloud cloud,
            DenseBimNetConfig config,
            Point3D origin,
            int ix,
            int iy,
            int iz)
        {
            bool[][][] grid = CreateGrid(config.GridSize);
            var pointIndices = new List<int>();
            int occupiedVoxels = 0;
            float blockSize = config.BlockSizeM;

            for (int pointIndex = 0; pointIndex < cloud.Points.Count; pointIndex++)
            {
                Point3D point = cloud.Points[pointIndex];
                if (point.X < origin.X || point.Y < origin.Y || point.Z < origin.Z ||
                    point.X > origin.X + blockSize || point.Y > origin.Y + blockSize || point.Z > origin.Z + blockSize)
                {
                    continue;
                }

                int x = ClampIndex((int)Math.Floor((point.X - origin.X) / config.VoxelSizeM), config.GridSize);
                int y = ClampIndex((int)Math.Floor((point.Y - origin.Y) / config.VoxelSizeM), config.GridSize);
                int z = ClampIndex((int)Math.Floor((point.Z - origin.Z) / config.VoxelSizeM), config.GridSize);
                if (!grid[x][y][z])
                {
                    grid[x][y][z] = true;
                    occupiedVoxels++;
                }

                pointIndices.Add(pointIndex);
            }

            return new DenseSceneBlock
            {
                BlockId = $"block_{ix:D3}_{iy:D3}_{iz:D3}",
                OriginWorld = origin,
                VoxelSizeM = config.VoxelSizeM,
                GridSize = config.GridSize,
                StrideM = config.StrideM,
                OccupancyGrid = grid,
                PointIndices = pointIndices,
                OccupiedVoxelCount = occupiedVoxels
            };
        }

        private static bool[][][] CreateGrid(int gridSize)
        {
            var grid = new bool[gridSize][][];
            for (int x = 0; x < gridSize; x++)
            {
                grid[x] = new bool[gridSize][];
                for (int y = 0; y < gridSize; y++)
                {
                    grid[x][y] = new bool[gridSize];
                }
            }

            return grid;
        }

        private static int ClampIndex(int value, int gridSize)
        {
            if (value < 0) return 0;
            if (value >= gridSize) return gridSize - 1;
            return value;
        }
    }
}
