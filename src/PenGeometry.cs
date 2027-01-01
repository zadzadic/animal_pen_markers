using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace AnimalPens;

public sealed class PenGeometry
{
    public const int MaxSpan = 15;
    public HashSet<(int X, int Z)> Interior { get; } = new();
    public HashSet<(int X, int Z)> Boundary { get; } = new();
    public int Y { get; private set; }
    public int Width { get; private set; }
    public int Length { get; private set; }
    public string Status { get; private set; } = "Unscanned";
    public bool Valid => Status == "Valid";

    public static PenGeometry Scan(IBlockAccessor blocks, BlockPos origin)
    {
        var result = new PenGeometry { Y = origin.Y };
        var queue = new Queue<(int X, int Z)>();
        var visited = new HashSet<(int X, int Z)>();
        var seed = (origin.X, origin.Z);
        queue.Enqueue(seed);
        visited.Add(seed);
        int minX = origin.X, maxX = origin.X, minZ = origin.Z, maxZ = origin.Z;
        var directions = new (int X, int Z)[] { (1,0), (-1,0), (0,1), (0,-1) };
        while (queue.Count > 0)
        {
            var cell = queue.Dequeue();
            var pos = origin.Copy();
            pos.X = cell.X;
            pos.Z = cell.Z;
            if (blocks.GetChunkAtBlockPos(pos) == null)
            {
                result.Status = "Waiting for chunks";
                return result;
            }
            var block = blocks.GetBlock(pos);
            if (block is not BlockPenMarker && block.GetCollisionBoxes(blocks, pos) is { Length: > 0 })
            {
                result.Boundary.Add(cell);
                continue;
            }
            result.Interior.Add(cell);
            minX = System.Math.Min(minX, cell.X);
            maxX = System.Math.Max(maxX, cell.X);
            minZ = System.Math.Min(minZ, cell.Z);
            maxZ = System.Math.Max(maxZ, cell.Z);
            result.Width = maxX - minX + 1;
            result.Length = maxZ - minZ + 1;
            if (result.Width > MaxSpan || result.Length > MaxSpan)
            {
                result.Status = "Open or exceeds 15 x 15";
                return result;
            }
            foreach (var direction in directions)
            {
                var next = (cell.X + direction.X, cell.Z + direction.Z);
                if (visited.Add(next)) queue.Enqueue(next);
            }
        }
        result.Status = result.Interior.Count > 0 ? "Valid" : "No interior";
        return result;
    }

    public bool Contains(double x, double z) =>
        Valid && Interior.Contains(((int)System.Math.Floor(x), (int)System.Math.Floor(z)));
}
