using System.Numerics;

namespace BuildToSurviveMonsters.Tests;

public class VoxelWorldTests
{
    const byte Air = 0, Dirt = 1, Stone = 2, Torch = 16;

    [Fact]
    public void Size_is_chunk_count_times_chunk_size()
    {
        var world = new VoxelWorld(2, 1, 3);

        Assert.Equal(32, world.SizeX);
        Assert.Equal(16, world.SizeY);
        Assert.Equal(48, world.SizeZ);
    }

    [Fact]
    public void SetVoxel_then_GetVoxel_round_trips()
    {
        var world = new VoxelWorld(1, 1, 1);

        world.SetVoxel(3, 4, 5, Stone);

        Assert.Equal(Stone, world.GetVoxel(3, 4, 5));
        Assert.Equal(Air, world.GetVoxel(4, 4, 5));
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(16, 0, 0)]
    [InlineData(0, 16, 0)]
    [InlineData(0, 0, 16)]
    public void Out_of_bounds_reads_as_air_and_writes_are_ignored(int x, int y, int z)
    {
        var world = new VoxelWorld(1, 1, 1);

        world.SetVoxel(x, y, z, Stone);

        Assert.False(world.InBounds(x, y, z));
        Assert.Equal(Air, world.GetVoxel(x, y, z));
    }

    [Fact]
    public void Walkable_means_air_above_solid_ground()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(5, 0, 5, Dirt);

        Assert.True(world.IsWalkable(5, 1, 5));
        Assert.False(world.IsWalkable(5, 0, 5)); // inside the block
        Assert.False(world.IsWalkable(6, 1, 6)); // nothing underneath
    }

    [Fact]
    public void Non_solid_blocks_like_torches_are_not_solid()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(1, 1, 1, Torch);

        Assert.False(world.IsSolid(1, 1, 1));
    }

    [Theory]
    [InlineData(1.9f, 0.1f, -0.1f, 1, 0, -1)]
    [InlineData(-0.5f, 2.0f, 3.99f, -1, 2, 3)]
    public void WorldToVoxel_floors_each_axis(float x, float y, float z, int ex, int ey, int ez)
    {
        Assert.Equal(new Vector3Int(ex, ey, ez), VoxelWorld.WorldToVoxel(new Vector3(x, y, z)));
    }

    [Fact]
    public void Raycast_straight_down_hits_the_top_face_of_the_block()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(4, 2, 4, Stone);

        bool hit = world.Raycast(new Vector3(4.5f, 8.5f, 4.5f), -Vector3.UnitY, 10f,
            out var voxel, out var normal);

        Assert.True(hit);
        Assert.Equal(new Vector3Int(4, 2, 4), voxel);
        Assert.Equal(new Vector3Int(0, 1, 0), normal);
    }

    [Fact]
    public void Raycast_sideways_reports_the_face_it_entered()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(8, 1, 1, Stone);

        bool hit = world.Raycast(new Vector3(1.5f, 1.5f, 1.5f), Vector3.UnitX, 20f,
            out var voxel, out var normal);

        Assert.True(hit);
        Assert.Equal(new Vector3Int(8, 1, 1), voxel);
        Assert.Equal(new Vector3Int(-1, 0, 0), normal);
    }

    [Fact]
    public void Raycast_misses_blocks_beyond_max_distance()
    {
        var world = new VoxelWorld(1, 1, 1);
        world.SetVoxel(12, 1, 1, Stone);

        bool hit = world.Raycast(new Vector3(1.5f, 1.5f, 1.5f), Vector3.UnitX, 5f, out _, out _);

        Assert.False(hit);
    }
}
