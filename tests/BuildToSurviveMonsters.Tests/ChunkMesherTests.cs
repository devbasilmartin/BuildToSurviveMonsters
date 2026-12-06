using System.Numerics;

namespace BuildToSurviveMonsters.Tests;

public class ChunkMesherTests
{
    const byte Stone = 2, Torch = 16, Water = 19;

    [Fact]
    public void Empty_chunk_has_no_faces()
    {
        var world = new VoxelWorld(1, 1, 1);

        var mesh = ChunkMesher.Build(world, 0, 0, 0);

        Assert.Equal(0, mesh.FaceCount);
        Assert.Empty(mesh.Positions);
        Assert.Empty(mesh.Indices);
    }

    [Fact]
    public void Single_block_has_six_faces_in_the_block_colour()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(4, 5, 6, Stone);

        var mesh = ChunkMesher.Build(world, 0, 0, 0);

        Assert.Equal(6, mesh.FaceCount);
        Assert.Equal(24, mesh.VertexCount);
        Assert.Equal(36, mesh.Indices.Length);
        var stone = Blocks.Get(Stone).Color;
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            Assert.Equal(stone.R, mesh.Colors[v * 4]);
            Assert.Equal(stone.G, mesh.Colors[v * 4 + 1]);
            Assert.Equal(stone.B, mesh.Colors[v * 4 + 2]);
            Assert.Equal(stone.A, mesh.Colors[v * 4 + 3]);
        }
    }

    [Fact]
    public void Touching_blocks_hide_the_faces_between_them()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(4, 5, 6, Stone);
        world.SetVoxel(5, 5, 6, Stone);

        Assert.Equal(10, ChunkMesher.Build(world, 0, 0, 0).FaceCount);
    }

    [Fact]
    public void Solid_3x3x3_cube_only_draws_its_outside()
    {
        var world = new VoxelWorld(1, 1, 1);
        for (int x = 2; x < 5; x++)
        for (int y = 2; y < 5; y++)
        for (int z = 2; z < 5; z++)
            world.SetVoxel(x, y, z, Stone);

        Assert.Equal(6 * 9, ChunkMesher.Build(world, 0, 0, 0).FaceCount);
    }

    [Theory]
    [InlineData(Torch)]
    [InlineData(Water)]
    public void Non_solid_neighbour_does_not_hide_a_face(byte neighbour)
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(4, 5, 6, Stone);
        world.SetVoxel(5, 5, 6, neighbour);

        // Stone keeps all 6 faces; the neighbour loses only the face against the stone.
        Assert.Equal(6 + 5, ChunkMesher.Build(world, 0, 0, 0).FaceCount);
    }

    [Fact]
    public void Block_in_the_next_chunk_hides_the_border_face()
    {
        var world = new VoxelWorld(2, 1, 1);
        world.SetVoxel(15, 0, 0, Stone);
        world.SetVoxel(16, 0, 0, Stone);

        Assert.Equal(5, ChunkMesher.Build(world, 0, 0, 0).FaceCount);
        Assert.Equal(5, ChunkMesher.Build(world, 1, 0, 0).FaceCount);
    }

    [Fact]
    public void Vertices_are_in_world_space()
    {
        var world = new VoxelWorld(2, 1, 1);
        world.SetVoxel(17, 3, 4, Stone);

        var mesh = ChunkMesher.Build(world, 1, 0, 0);

        for (int v = 0; v < mesh.VertexCount; v++)
        {
            Assert.InRange(mesh.Positions[v * 3],     17f, 18f);
            Assert.InRange(mesh.Positions[v * 3 + 1],  3f,  4f);
            Assert.InRange(mesh.Positions[v * 3 + 2],  4f,  5f);
        }
    }

    // The GPU drops triangles that face away from the camera, decided by the order
    // of their corners. Every triangle must be counter-clockwise seen from outside,
    // so its winding has to agree with the face normal.
    [Fact]
    public void Every_triangle_faces_outward()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(4, 5, 6, Stone);

        var mesh = ChunkMesher.Build(world, 0, 0, 0);

        for (int t = 0; t < mesh.Indices.Length; t += 3)
        {
            Vector3 a = Pos(mesh, mesh.Indices[t]);
            Vector3 b = Pos(mesh, mesh.Indices[t + 1]);
            Vector3 c = Pos(mesh, mesh.Indices[t + 2]);
            Vector3 winding = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            Vector3 normal  = Normal(mesh, mesh.Indices[t]);

            Assert.Equal(1f, Vector3.Dot(winding, normal), 4);
            // And the normal points away from the block centre.
            Assert.True(Vector3.Dot((a + b + c) / 3f - new Vector3(4.5f, 5.5f, 6.5f), normal) > 0);
        }
    }

    [Fact]
    public void Generated_world_meshes_every_chunk_within_the_index_limit()
    {
        var world = new VoxelWorld(12, 2, 12);
        WorldGenerator.Generate(world, seed: 1234);

        int faces = 0;
        for (int cz = 0; cz < world.ChunksZ; cz++)
        for (int cy = 0; cy < world.ChunksY; cy++)
        for (int cx = 0; cx < world.ChunksX; cx++)
        {
            var mesh = ChunkMesher.Build(world, cx, cy, cz);
            Assert.True(mesh.VertexCount <= ushort.MaxValue);
            faces += mesh.FaceCount;
        }

        Assert.True(faces > 0);
    }

    static Vector3 Pos(ChunkMeshData m, int i) =>
        new(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);

    static Vector3 Normal(ChunkMeshData m, int i) =>
        new(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]);
}
