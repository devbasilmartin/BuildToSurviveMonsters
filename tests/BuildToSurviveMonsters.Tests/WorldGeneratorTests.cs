namespace BuildToSurviveMonsters.Tests;

public class WorldGeneratorTests
{
    const byte CraftingTable = 9;

    static VoxelWorld Generate(int seed)
    {
        var world = new VoxelWorld();
        WorldGenerator.Generate(world, seed);
        return world;
    }

    static int Count(VoxelWorld world, Func<byte, bool> match)
    {
        int n = 0;
        for (int z = 0; z < world.SizeZ; z++)
        for (int y = 0; y < world.SizeY; y++)
        for (int x = 0; x < world.SizeX; x++)
            if (match(world.GetVoxel(x, y, z))) n++;
        return n;
    }

    static bool SameVoxels(VoxelWorld a, VoxelWorld b)
    {
        for (int z = 0; z < a.SizeZ; z++)
        for (int y = 0; y < a.SizeY; y++)
        for (int x = 0; x < a.SizeX; x++)
            if (a.GetVoxel(x, y, z) != b.GetVoxel(x, y, z)) return false;
        return true;
    }

    [Fact]
    public void Same_seed_produces_the_same_world()
    {
        Assert.True(SameVoxels(Generate(42), Generate(42)));
    }

    [Fact]
    public void Different_seeds_produce_different_worlds()
    {
        Assert.False(SameVoxels(Generate(42), Generate(7)));
    }

    [Fact]
    public void World_has_exactly_one_crafting_table()
    {
        Assert.Equal(1, Count(Generate(42), id => id == CraftingTable));
    }

    [Fact]
    public void Terrain_leaves_headroom_at_the_top_of_the_world()
    {
        var world = Generate(42);
        int topLayer = world.SizeY - 1;

        for (int z = 0; z < world.SizeZ; z++)
        for (int x = 0; x < world.SizeX; x++)
            Assert.Equal(0, world.GetVoxel(x, topLayer, z));
    }

    [Fact]
    public void Generated_world_contains_every_resource_the_player_needs()
    {
        var world = Generate(42);

        Assert.True(Count(world, id => id == 3) > 0, "no wood");
        Assert.True(Count(world, id => id == 2) > 0, "no stone");
        Assert.True(Count(world, id => id == 7) > 0, "no iron ore");
        Assert.True(Count(world, id => id == 19) > 0, "no water");
        Assert.True(Count(world, id => id is 10 or 14 or 15) > 0, "no loot crates");
    }
}
