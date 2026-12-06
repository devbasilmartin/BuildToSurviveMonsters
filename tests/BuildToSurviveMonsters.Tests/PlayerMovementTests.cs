using System.Numerics;

namespace BuildToSurviveMonsters.Tests;

// Drives Player.Move directly (no keyboard), 60 frames per second.
public class PlayerMovementTests
{
    const byte Stone = 2;
    const float Dt = 1f / 60f;
    const float Floor = 5f;          // ground fills y = 0..4, so its top is y = 5
    const float Speed = 5f;
    static readonly Vector3 East = Vector3.UnitX;

    static VoxelWorld FlatWorld()
    {
        var w = new VoxelWorld(2, 1, 1);   // 32 × 16 × 16
        for (int x = 0; x < w.SizeX; x++)
        for (int z = 0; z < w.SizeZ; z++)
        for (int y = 0; y < Floor; y++)
            w.SetVoxel(x, y, z, Stone);
        return w;
    }

    static void Run(Player p, int frames, Vector3 dir = default, bool jump = false)
    {
        for (int i = 0; i < frames; i++) p.Move(dir, Speed, jump, Dt);
    }

    [Fact]
    public void Landing_puts_the_feet_on_the_floor_and_counts_as_grounded_the_same_frame()
    {
        var p = new Player(FlatWorld(), new Vector3(5.5f, Floor + 3f, 8.5f));

        for (int i = 0; i < 120; i++)
        {
            p.Move(Vector3.Zero, Speed, false, Dt);
            bool onFloor = p.Position.Y < Floor + 0.01f;
            Assert.Equal(onFloor, p.Grounded);   // no hovering, no "airborne while on the floor"
        }

        Assert.True(p.Grounded);
        Assert.Equal(Floor, p.Position.Y, 2);
    }

    [Fact]
    public void Walking_into_a_one_block_step_climbs_it()
    {
        var w = FlatWorld();
        for (int x = 8; x < w.SizeX; x++)                // raised platform from x = 8 on
        for (int z = 0; z < w.SizeZ; z++) w.SetVoxel(x, (int)Floor, z, Stone);
        var p = new Player(w, new Vector3(5.5f, Floor, 8.5f));

        Run(p, 60, East);

        Assert.True(p.Position.X > 9f, $"x = {p.Position.X}");
        Assert.Equal(Floor + 1f, p.Position.Y, 2);
    }

    [Fact]
    public void Two_block_wall_stops_the_player_flush_against_it()
    {
        var w = FlatWorld();
        for (int z = 0; z < w.SizeZ; z++)
        {
            w.SetVoxel(8, (int)Floor, z, Stone);
            w.SetVoxel(8, (int)Floor + 1, z, Stone);
        }
        var p = new Player(w, new Vector3(5.5f, Floor, 8.5f));

        Run(p, 60, East);

        Assert.Equal(8f - 0.3f, p.Position.X, 2);   // half the player's 0.6 width
        Assert.Equal(Floor, p.Position.Y, 2);
    }

    [Fact]
    public void Stepping_up_eases_the_camera_instead_of_snapping_it()
    {
        var w = FlatWorld();
        for (int z = 0; z < w.SizeZ; z++) w.SetVoxel(7, (int)Floor, z, Stone);
        var p = new Player(w, new Vector3(6.2f, Floor, 8.5f));
        Run(p, 5);   // settle on the floor
        float eyeBefore = p.EyePos.Y;

        int frame = 0;
        while (p.Position.Y < Floor + 0.5f && frame++ < 60) p.Move(East, Speed, false, Dt);

        Assert.True(p.EyePos.Y - eyeBefore < 0.5f, "eye jumped a whole block in one frame");
        Run(p, 30);
        Assert.Equal(eyeBefore + 1f, p.EyePos.Y, 2);
    }

    [Fact]
    public void Jump_pressed_just_before_landing_still_jumps()
    {
        var p = new Player(FlatWorld(), new Vector3(5.5f, Floor + 0.05f, 8.5f));

        p.Move(Vector3.Zero, Speed, true, Dt);    // press while still falling
        Run(p, 20);                               // land, without pressing again

        Assert.True(p.Position.Y > Floor + 0.3f, $"y = {p.Position.Y}");
    }

    [Fact]
    public void Jump_pressed_just_after_walking_off_an_edge_still_jumps()
    {
        var w = new VoxelWorld(2, 1, 1);
        for (int x = 0; x < 8; x++)
        for (int z = 0; z < w.SizeZ; z++)
        for (int y = 0; y < Floor; y++)
            w.SetVoxel(x, y, z, Stone);
        var p = new Player(w, new Vector3(7f, Floor, 8.5f));
        Run(p, 5);

        int frame = 0;
        while (p.Grounded && frame++ < 60) p.Move(East, Speed, false, Dt);
        Assert.False(p.Grounded);

        p.Move(East, Speed, true, Dt);
        Assert.True(p.VelocityY > 0);
    }

    [Fact]
    public void Jump_in_mid_air_does_nothing()
    {
        var p = new Player(FlatWorld(), new Vector3(5.5f, Floor + 8f, 8.5f));
        Run(p, 10);

        p.Move(Vector3.Zero, Speed, true, Dt);

        Assert.True(p.VelocityY < 0);
    }

    [Fact]
    public void Head_hitting_a_ceiling_stops_the_jump_below_it()
    {
        var w = FlatWorld();
        for (int x = 0; x < w.SizeX; x++)
        for (int z = 0; z < w.SizeZ; z++)
            w.SetVoxel(x, (int)Floor + 2, z, Stone);   // ceiling 2 blocks above the floor
        var p = new Player(w, new Vector3(5.5f, Floor, 8.5f));
        Run(p, 5);

        p.Move(Vector3.Zero, Speed, true, Dt);
        float highest = 0;
        for (int i = 0; i < 30; i++) { p.Move(Vector3.Zero, Speed, false, Dt); highest = System.Math.Max(highest, p.Position.Y); }

        Assert.True(highest + 1.8f <= Floor + 2f + 0.001f, $"head reached {highest + 1.8f}");
        Assert.True(p.Grounded);
    }
}
