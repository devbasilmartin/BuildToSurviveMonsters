using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

// Draws the voxel world as one GPU mesh per 16×16×16 chunk.
//
// The old renderer visited every block within 40 blocks of the player each frame and
// issued a DrawCube plus a DrawCubeWires for each visible one: thousands of calls a frame.
// Now each chunk is meshed once (ChunkMesher) and uploaded to the GPU; it is rebuilt only
// when VoxelWorld reports that one of its blocks changed. A frame is at most one draw call
// per chunk (288 for the default world).
//
// The shader keeps the old look: flat block colours, a thin dark outline on every block
// edge (what DrawCubeWires used to add), and the same box-shaped draw distance, applied
// per block, so fog and blackout nights still hide everything past 15 or 12 blocks.
public sealed class ChunkRenderer : IDisposable
{
    const string VertexShader = @"
#version 330
in vec3 vertexPosition;
in vec3 vertexNormal;
in vec4 vertexColor;
uniform mat4 mvp;
uniform mat4 matModel;
out vec3 fragPos;
out vec3 fragNormal;
out vec4 fragColor;
void main()
{
    fragPos     = (matModel * vec4(vertexPosition, 1.0)).xyz;
    fragNormal  = vertexNormal;
    fragColor   = vertexColor;
    gl_Position = mvp * vec4(vertexPosition, 1.0);
}";

    const string FragmentShader = @"
#version 330
in vec3 fragPos;
in vec3 fragNormal;
in vec4 fragColor;
uniform vec3 boxMin;   // first and last block coordinates still drawn
uniform vec3 boxMax;
out vec4 finalColor;
void main()
{
    // Step half a block inward from the face to find which block this pixel belongs to.
    vec3 block = floor(fragPos - fragNormal * 0.5);
    if (any(lessThan(block, boxMin)) || any(greaterThan(block, boxMax))) discard;

    // Distance (in pixels) to the nearest block edge on this face; darken within ~1 px.
    vec3 n  = abs(fragNormal);
    vec2 uv = n.x > 0.5 ? fragPos.yz : (n.y > 0.5 ? fragPos.xz : fragPos.xy);
    vec2 d  = abs(fract(uv - 0.5) - 0.5) / fwidth(uv);
    float edge = 1.0 - clamp(min(d.x, d.y), 0.0, 1.0);

    // DrawCubeWires drew black at alpha 40/255 over the block.
    finalColor = vec4(fragColor.rgb * (1.0 - edge * 40.0 / 255.0), fragColor.a);
}";

    readonly VoxelWorld _world;
    readonly Mesh?[] _meshes;
    readonly Material _material;
    readonly int _boxMinLoc, _boxMaxLoc;

    public ChunkRenderer(VoxelWorld world)
    {
        _world  = world;
        _meshes = new Mesh?[world.ChunksX * world.ChunksY * world.ChunksZ];

        _material        = LoadMaterialDefault();
        _material.Shader = LoadShaderFromMemory(VertexShader, FragmentShader);
        _boxMinLoc = GetShaderLocation(_material.Shader, "boxMin");
        _boxMaxLoc = GetShaderLocation(_material.Shader, "boxMax");
    }

    public void Draw(Vector3 viewPos, float viewDist)
    {
        // Same block range the old per-block loop used.
        int x0 = Math.Max(0,                (int)(viewPos.X - viewDist));
        int x1 = Math.Min(_world.SizeX - 1, (int)(viewPos.X + viewDist));
        int y0 = Math.Max(0,                (int)(viewPos.Y - viewDist));
        int y1 = Math.Min(_world.SizeY - 1, (int)(viewPos.Y + viewDist));
        int z0 = Math.Max(0,                (int)(viewPos.Z - viewDist));
        int z1 = Math.Min(_world.SizeZ - 1, (int)(viewPos.Z + viewDist));

        SetShaderValue(_material.Shader, _boxMinLoc, new Vector3(x0, y0, z0), ShaderUniformDataType.Vec3);
        SetShaderValue(_material.Shader, _boxMaxLoc, new Vector3(x1, y1, z1), ShaderUniformDataType.Vec3);

        const int N = VoxelWorld.ChunkSize;
        for (int cz = z0 / N; cz <= z1 / N; cz++)
        for (int cy = y0 / N; cy <= y1 / N; cy++)
        for (int cx = x0 / N; cx <= x1 / N; cx++)
        {
            int i = cx + cy * _world.ChunksX + cz * _world.ChunksX * _world.ChunksY;
            if (_world.IsChunkDirty(cx, cy, cz))
            {
                Rebuild(i, cx, cy, cz);
                _world.MarkChunkClean(cx, cy, cz);
            }
            if (_meshes[i] is Mesh mesh)
                DrawMesh(mesh, _material, Matrix4x4.Identity);
        }
    }

    unsafe void Rebuild(int i, int cx, int cy, int cz)
    {
        if (_meshes[i] is Mesh old) UnloadMesh(old);
        _meshes[i] = null;

        var data = ChunkMesher.Build(_world, cx, cy, cz);
        if (data.FaceCount == 0) return;

        // Buffers come from raylib's allocator because UnloadMesh frees them with it.
        var mesh = new Mesh
        {
            VertexCount   = data.VertexCount,
            TriangleCount = data.Indices.Length / 3,
            Vertices      = New<float>((uint)data.Positions.Length),
            Normals       = New<float>((uint)data.Normals.Length),
            Colors        = New<byte>((uint)data.Colors.Length),
            Indices       = New<ushort>((uint)data.Indices.Length),
        };
        data.Positions.CopyTo(new Span<float>(mesh.Vertices, data.Positions.Length));
        data.Normals.CopyTo(new Span<float>(mesh.Normals, data.Normals.Length));
        data.Colors.CopyTo(new Span<byte>(mesh.Colors, data.Colors.Length));
        data.Indices.CopyTo(new Span<ushort>(mesh.Indices, data.Indices.Length));

        UploadMesh(ref mesh, false);
        _meshes[i] = mesh;
    }

    public void Dispose()
    {
        for (int i = 0; i < _meshes.Length; i++)
            if (_meshes[i] is Mesh m) { UnloadMesh(m); _meshes[i] = null; }
        UnloadMaterial(_material);   // also unloads the shader
    }
}
