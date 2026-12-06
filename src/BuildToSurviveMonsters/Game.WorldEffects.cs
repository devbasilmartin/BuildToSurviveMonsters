using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

// Small 3D decorations drawn on top of the voxel world: turret barrels, spikes, torch glow, campfire flames, rain.
public partial class Game
{
    void DrawTurretBarrels()
    {
        var vp = VoxelWorld.WorldToVoxel(_player.EyePos);
        for (int dx = -10; dx <= 10; dx++)
        for (int dy = -2;  dy <= 6;  dy++)
        for (int dz = -10; dz <= 10; dz++)
        {
            int cx = vp.X+dx, cy = vp.Y+dy, cz = vp.Z+dz;
            if (_world.GetVoxel(cx, cy, cz) != 20) continue;
            DrawCube(new Vector3(cx+0.5f, cy+1.18f, cz+0.5f), 0.14f, 0.28f, 0.14f,
                new Color((byte)60,(byte)60,(byte)70,(byte)255));  // body mount
            DrawCube(new Vector3(cx+0.5f, cy+1.46f, cz+0.5f), 0.07f, 0.22f, 0.07f,
                new Color((byte)40,(byte)40,(byte)50,(byte)255));  // barrel
        }
    }

    void DrawSpikeDecorations()
    {
        var vp = VoxelWorld.WorldToVoxel(_player.EyePos);
        var spikeCol = new Color((byte)90,(byte)90,(byte)100,(byte)255);
        for (int dx = -10; dx <= 10; dx++)
        for (int dy = -2;  dy <= 6;  dy++)
        for (int dz = -10; dz <= 10; dz++)
        {
            int cx = vp.X+dx, cy = vp.Y+dy, cz = vp.Z+dz;
            if (_world.GetVoxel(cx, cy, cz) != 17) continue;
            float bx = cx, by = cy + 1f, bz = cz;
            DrawCube(new Vector3(bx+0.2f, by+0.2f, bz+0.2f), 0.07f, 0.42f, 0.07f, spikeCol);
            DrawCube(new Vector3(bx+0.8f, by+0.2f, bz+0.2f), 0.07f, 0.42f, 0.07f, spikeCol);
            DrawCube(new Vector3(bx+0.2f, by+0.2f, bz+0.8f), 0.07f, 0.42f, 0.07f, spikeCol);
            DrawCube(new Vector3(bx+0.8f, by+0.2f, bz+0.8f), 0.07f, 0.42f, 0.07f, spikeCol);
            DrawCube(new Vector3(bx+0.5f, by+0.2f, bz+0.5f), 0.07f, 0.42f, 0.07f, spikeCol);
        }
    }

    void DrawTorchGlow()
    {
        var v = VoxelWorld.WorldToVoxel(_player.EyePos);
        float t = (float)GetTime();
        for (int dx = -8; dx <= 8; dx++)
        for (int dy = -3; dy <= 6; dy++)
        for (int dz = -8; dz <= 8; dz++)
        {
            int cx = v.X+dx, cy = v.Y+dy, cz = v.Z+dz;
            if (_world.GetVoxel(cx, cy, cz) != 16) continue;
            float bob = MathF.Sin(t * 3f + cx * 0.9f + cz * 1.1f) * 0.03f;
            DrawSphere(new Vector3(cx+0.5f, cy+1.1f+bob, cz+0.5f), 0.18f,
                new Color((byte)255,(byte)210,(byte)60,(byte)200));
        }
    }

    void DrawRain()
    {
        int sw = GetScreenWidth(), sh = GetScreenHeight();
        float t = (float)GetTime();
        for (int i = 0; i < 180; i++)
        {
            int rx = (int)((i * 173f + t * 260f) % sw);
            int ry = (int)((i * 97f  + t * 520f) % sh);
            DrawLine(rx, ry, rx + 1, ry + 8,
                new Color((byte)100,(byte)145,(byte)215,(byte)110));
        }
    }

    void DrawCampfireFlames()
    {
        var v = VoxelWorld.WorldToVoxel(_player.EyePos);
        float t = (float)GetTime();
        for (int dx = -10; dx <= 10; dx++)
        for (int dy = -3;  dy <= 8;  dy++)
        for (int dz = -10; dz <= 10; dz++)
        {
            int cx = v.X+dx, cy = v.Y+dy, cz = v.Z+dz;
            if (_world.GetVoxel(cx, cy, cz) != 13) continue;
            float bob = MathF.Sin(t * 5f + cx * 1.3f + cz * 0.7f) * 0.05f;
            // Outer orange flame
            DrawCube(new Vector3(cx+0.5f, cy+1.25f+bob, cz+0.5f), 0.22f, 0.32f, 0.22f,
                new Color((byte)255,(byte)120,(byte)10,(byte)210));
            // Inner yellow tip
            DrawCube(new Vector3(cx+0.5f, cy+1.5f+bob, cz+0.5f), 0.12f, 0.22f, 0.12f,
                new Color((byte)255,(byte)220,(byte)50,(byte)180));
        }
    }
}
