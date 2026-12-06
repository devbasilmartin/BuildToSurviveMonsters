using System;
using System.Numerics;

// Owns voxel data and remembers which 16×16×16 chunks changed since they were last
// meshed. Drawing lives in ChunkRenderer, so this class has no Raylib calls.
public class VoxelWorld
{
    public const int ChunkSize = 16;

    public readonly int ChunksX, ChunksY, ChunksZ;
    public readonly int SizeX, SizeY, SizeZ;

    // Flat byte array: id = voxels[x + y*SizeX + z*SizeX*SizeY]
    readonly byte[] _voxels;

    // One flag per chunk: true when its mesh needs rebuilding.
    readonly bool[] _chunkDirty;

    public int GlobalBlockHPBonus = 0;

    public VoxelWorld(int chunksX = 8, int chunksY = 2, int chunksZ = 8)
    {
        ChunksX = chunksX; ChunksY = chunksY; ChunksZ = chunksZ;
        SizeX = chunksX * ChunkSize;
        SizeY = chunksY * ChunkSize;
        SizeZ = chunksZ * ChunkSize;
        _voxels = new byte[SizeX * SizeY * SizeZ];
        _chunkDirty = new bool[ChunksX * ChunksY * ChunksZ];
        Array.Fill(_chunkDirty, true);
    }

    // ── Data API ─────────────────────────────────────────────────────────────

    public byte GetVoxel(int x, int y, int z)
    {
        if (!InBounds(x, y, z)) return 0;
        return _voxels[Idx(x, y, z)];
    }

    public void SetVoxel(int x, int y, int z, byte id)
    {
        if (!InBounds(x, y, z)) return;
        int i = Idx(x, y, z);
        if (_voxels[i] == id) return;
        _voxels[i] = id;

        // A block on a chunk edge also changes which faces the neighbour chunk shows.
        const int N = ChunkSize;
        int cx = x / N, cy = y / N, cz = z / N;
        MarkChunkDirty(cx, cy, cz);
        if (x % N == 0)     MarkChunkDirty(cx - 1, cy, cz);
        if (x % N == N - 1) MarkChunkDirty(cx + 1, cy, cz);
        if (y % N == 0)     MarkChunkDirty(cx, cy - 1, cz);
        if (y % N == N - 1) MarkChunkDirty(cx, cy + 1, cz);
        if (z % N == 0)     MarkChunkDirty(cx, cy, cz - 1);
        if (z % N == N - 1) MarkChunkDirty(cx, cy, cz + 1);
    }

    public bool IsChunkDirty(int cx, int cy, int cz) => _chunkDirty[ChunkIdx(cx, cy, cz)];

    public void MarkChunkClean(int cx, int cy, int cz) => _chunkDirty[ChunkIdx(cx, cy, cz)] = false;

    void MarkChunkDirty(int cx, int cy, int cz)
    {
        if (cx < 0 || cx >= ChunksX || cy < 0 || cy >= ChunksY || cz < 0 || cz >= ChunksZ) return;
        _chunkDirty[ChunkIdx(cx, cy, cz)] = true;
    }

    int ChunkIdx(int cx, int cy, int cz) => cx + cy * ChunksX + cz * ChunksX * ChunksY;

    public bool IsSolid(int x, int y, int z) => Blocks.IsSolid(GetVoxel(x, y, z));

    public bool IsWalkable(int x, int y, int z) =>
        !IsSolid(x, y, z) && IsSolid(x, y - 1, z);

    public bool InBounds(int x, int y, int z) =>
        x >= 0 && x < SizeX && y >= 0 && y < SizeY && z >= 0 && z < SizeZ;

    int Idx(int x, int y, int z) => x + y * SizeX + z * SizeX * SizeY;

    public static Vector3Int WorldToVoxel(Vector3 p) =>
        new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));

    public Vector3 VoxelCenter(int x, int y, int z) =>
        new(x + 0.5f, y + 0.5f, z + 0.5f);

    // ── DDA Voxel Raycast (Amanatides & Woo) ─────────────────────────────────

    public bool Raycast(Vector3 origin, Vector3 dir, float maxDist,
        out Vector3Int hitVoxel, out Vector3Int faceNormal)
    {
        hitVoxel   = Vector3Int.Zero;
        faceNormal = Vector3Int.Zero;

        dir = Vector3.Normalize(dir);
        var cur = WorldToVoxel(origin);

        int sx = dir.X >= 0 ? 1 : -1;
        int sy = dir.Y >= 0 ? 1 : -1;
        int sz = dir.Z >= 0 ? 1 : -1;

        float tMaxX = dir.X != 0 ? (sx > 0 ? MathF.Ceiling(origin.X) - origin.X : origin.X - MathF.Floor(origin.X)) / MathF.Abs(dir.X) : float.MaxValue;
        float tMaxY = dir.Y != 0 ? (sy > 0 ? MathF.Ceiling(origin.Y) - origin.Y : origin.Y - MathF.Floor(origin.Y)) / MathF.Abs(dir.Y) : float.MaxValue;
        float tMaxZ = dir.Z != 0 ? (sz > 0 ? MathF.Ceiling(origin.Z) - origin.Z : origin.Z - MathF.Floor(origin.Z)) / MathF.Abs(dir.Z) : float.MaxValue;

        float tdx = dir.X != 0 ? MathF.Abs(1f / dir.X) : float.MaxValue;
        float tdy = dir.Y != 0 ? MathF.Abs(1f / dir.Y) : float.MaxValue;
        float tdz = dir.Z != 0 ? MathF.Abs(1f / dir.Z) : float.MaxValue;

        for (int i = 0; i < 200; i++)
        {
            if (tMaxX < tMaxY && tMaxX < tMaxZ)
            {
                if (tMaxX > maxDist) break;
                cur.X += sx; tMaxX += tdx; faceNormal = new(-sx, 0, 0);
            }
            else if (tMaxY < tMaxZ)
            {
                if (tMaxY > maxDist) break;
                cur.Y += sy; tMaxY += tdy; faceNormal = new(0, -sy, 0);
            }
            else
            {
                if (tMaxZ > maxDist) break;
                cur.Z += sz; tMaxZ += tdz; faceNormal = new(0, 0, -sz);
            }

            if (IsSolid(cur.X, cur.Y, cur.Z))
            {
                hitVoxel = cur;
                return true;
            }
        }
        return false;
    }
}

// Simple integer 3-vector (replaces System.Numerics gap)
public record struct Vector3Int(int X, int Y, int Z)
{
    public static readonly Vector3Int Zero = new(0, 0, 0);
    public Vector3 ToV3() => new(X, Y, Z);
    public static Vector3Int operator +(Vector3Int a, Vector3Int b) => new(a.X+b.X, a.Y+b.Y, a.Z+b.Z);
}
