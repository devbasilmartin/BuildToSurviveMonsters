using System.Collections.Generic;

// Plain arrays ready to hand to the GPU: 3 floats per position and normal,
// 4 bytes (RGBA) per colour, 3 indices per triangle.
public sealed class ChunkMeshData
{
    public float[]  Positions = System.Array.Empty<float>();
    public float[]  Normals   = System.Array.Empty<float>();
    public byte[]   Colors    = System.Array.Empty<byte>();
    public ushort[] Indices   = System.Array.Empty<ushort>();
    public int FaceCount;
    public int VertexCount => Positions.Length / 3;
}

// Turns one 16×16×16 chunk into a single mesh. Only faces that touch a
// non-solid block are kept, so buried faces cost nothing to draw.
// No Raylib calls here, so it runs in unit tests without a window.
public static class ChunkMesher
{
    // Each face: the neighbour offset (also the normal), then 4 unit-cube corners
    // in counter-clockwise order seen from outside the block.
    static readonly (int dx, int dy, int dz, int[] corners)[] Faces =
    {
        ( 1, 0, 0, new[] { 1,0,0,  1,1,0,  1,1,1,  1,0,1 }),
        (-1, 0, 0, new[] { 0,0,1,  0,1,1,  0,1,0,  0,0,0 }),
        ( 0, 1, 0, new[] { 0,1,0,  0,1,1,  1,1,1,  1,1,0 }),
        ( 0,-1, 0, new[] { 0,0,0,  1,0,0,  1,0,1,  0,0,1 }),
        ( 0, 0, 1, new[] { 0,0,1,  1,0,1,  1,1,1,  0,1,1 }),
        ( 0, 0,-1, new[] { 1,0,0,  0,0,0,  0,1,0,  1,1,0 }),
    };

    public static ChunkMeshData Build(VoxelWorld world, int cx, int cy, int cz)
    {
        const int N = VoxelWorld.ChunkSize;
        var pos = new List<float>();
        var nrm = new List<float>();
        var col = new List<byte>();
        var idx = new List<ushort>();
        int faces = 0;

        int x0 = cx * N, y0 = cy * N, z0 = cz * N;
        for (int z = z0; z < z0 + N; z++)
        for (int y = y0; y < y0 + N; y++)
        for (int x = x0; x < x0 + N; x++)
        {
            byte id = world.GetVoxel(x, y, z);
            if (id == 0) continue;
            var c = Blocks.Get(id).Color;

            foreach (var (dx, dy, dz, corners) in Faces)
            {
                if (world.IsSolid(x + dx, y + dy, z + dz)) continue;

                ushort first = (ushort)(pos.Count / 3);
                for (int k = 0; k < 4; k++)
                {
                    pos.Add(x + corners[k * 3]);
                    pos.Add(y + corners[k * 3 + 1]);
                    pos.Add(z + corners[k * 3 + 2]);
                    nrm.Add(dx); nrm.Add(dy); nrm.Add(dz);
                    col.Add(c.R); col.Add(c.G); col.Add(c.B); col.Add(c.A);
                }
                idx.Add(first); idx.Add((ushort)(first + 1)); idx.Add((ushort)(first + 2));
                idx.Add(first); idx.Add((ushort)(first + 2)); idx.Add((ushort)(first + 3));
                faces++;
            }
        }

        return new ChunkMeshData
        {
            Positions = pos.ToArray(),
            Normals   = nrm.ToArray(),
            Colors    = col.ToArray(),
            Indices   = idx.ToArray(),
            FaceCount = faces,
        };
    }
}
