using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.World;

/// <summary>Seeded heightmap terrain with matching collision. 1 m grid, centered on the origin.</summary>
public partial class Terrain : Node3D
{
    public int Res = 241;
    public float Amplitude = 8f;
    public float Frequency = 0.012f;
    public ulong Seed;
    public Color Low = new(0.3f, 0.3f, 0.3f), High = new(0.5f, 0.5f, 0.5f);
    public readonly List<(Vector2 Center, float Radius)> Flats = new();
    public List<TerrainCrater> Craters = new();

    float[] _h;
    MeshInstance3D _visual;
    HeightMapShape3D _collision;
    bool _dirty;
    float _rebuildCooldown;
    public float HalfSize => (Res - 1) / 2f;

    /// <summary>Computes heights. Must be called after Flats are set and before HeightAt.</summary>
    public void Generate()
    {
        var noise = new FastNoiseLite { Seed = (int)(Seed & 0x7fffffff), Frequency = Frequency, NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, FractalOctaves = 4 };
        _h = new float[Res * Res];
        for (int z = 0; z < Res; z++)
            for (int x = 0; x < Res; x++)
            {
                float wx = x - HalfSize, wz = z - HalfSize;
                float h = noise.GetNoise2D(wx, wz) * Amplitude;
                foreach (var (c, r) in Flats)
                {
                    float d = new Vector2(wx, wz).DistanceTo(c);
                    if (d < r * 1.6f)
                    {
                        float target = noise.GetNoise2D(c.X, c.Y) * Amplitude;
                        float t = Mathf.SmoothStep(r * 1.6f, r, d);
                        h = Mathf.Lerp(h, target, t);
                    }
                }
                float edge = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                if (edge > HalfSize - 12) h += (edge - (HalfSize - 12)) * 1.5f;
                _h[z * Res + x] = h;
            }
        foreach (var crater in Craters) ApplyCrater(crater);
    }

    public void Excavate(Vector3 worldImpact, float radius)
    {
        var local = ToLocal(worldImpact);
        var crater = new TerrainCrater { X = local.X, Z = local.Z, Radius = radius };
        Craters.Add(crater);
        ApplyCrater(crater);
        _dirty = true;
    }

    void ApplyCrater(TerrainCrater crater)
    {
        int minX = Mathf.Max(0, Mathf.CeilToInt(crater.X - crater.Radius + HalfSize));
        int maxX = Mathf.Min(Res - 1, Mathf.FloorToInt(crater.X + crater.Radius + HalfSize));
        int minZ = Mathf.Max(0, Mathf.CeilToInt(crater.Z - crater.Radius + HalfSize));
        int maxZ = Mathf.Min(Res - 1, Mathf.FloorToInt(crater.Z + crater.Radius + HalfSize));
        for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                float distance = new Vector2(x - HalfSize - crater.X, z - HalfSize - crater.Z).Length();
                if (distance >= crater.Radius) continue;
                float falloff = 1f - distance * distance / (crater.Radius * crater.Radius);
                _h[z * Res + x] -= crater.Radius * 0.45f * falloff * falloff;
            }
    }

    public float HeightAt(float x, float z)
    {
        float fx = Mathf.Clamp(x + HalfSize, 0, Res - 1.001f), fz = Mathf.Clamp(z + HalfSize, 0, Res - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float tx = fx - ix, tz = fz - iz;
        float a = _h[iz * Res + ix], b = _h[iz * Res + ix + 1], c = _h[(iz + 1) * Res + ix], d = _h[(iz + 1) * Res + ix + 1];
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
    }

    public Vector3 Ground(float x, float z) => new(x, HeightAt(x, z), z);

    float H(int x, int z) => _h[Mathf.Clamp(z, 0, Res - 1) * Res + Mathf.Clamp(x, 0, Res - 1)];

    public override void _Ready()
    {
        if (_h == null) Generate();
        _visual = new MeshInstance3D
        {
            MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.95f, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
        };
        AddChild(_visual);
        _collision = new HeightMapShape3D { MapWidth = Res, MapDepth = Res };
        var body = new StaticBody3D { CollisionLayer = Layers.World, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = _collision });
        AddChild(body);
        RebuildSurface();
    }

    public override void _Process(double delta)
    {
        _rebuildCooldown -= (float)delta;
        if (!_dirty || _rebuildCooldown > 0) return;
        RebuildSurface();
        _dirty = false;
        _rebuildCooldown = 0.2f;
    }

    void RebuildSurface()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = Rng.Create(Seed, 99);
        for (int z = 0; z < Res; z++)
            for (int x = 0; x < Res; x++)
            {
                float h = H(x, z);
                var n = new Vector3(H(x - 1, z) - H(x + 1, z), 2f, H(x, z - 1) - H(x, z + 1)).Normalized();
                float t = Mathf.Clamp((h / Mathf.Max(Amplitude, 0.01f) + 1f) * 0.5f, 0, 1);
                var col = Low.Lerp(High, t);
                if (n.Y < 0.8f) col = col.Darkened(0.25f);
                col = col.Lightened(rng.RandfRange(-0.04f, 0.04f));
                st.SetColor(col);
                st.SetNormal(n);
                st.AddVertex(new Vector3(x - HalfSize, h, z - HalfSize));
            }
        for (int z = 0; z < Res - 1; z++)
            for (int x = 0; x < Res - 1; x++)
            {
                int a = z * Res + x, b = a + 1, c = a + Res, d = c + 1;
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(c);
                st.AddIndex(b); st.AddIndex(d); st.AddIndex(c);
            }
        _visual.Mesh = st.Commit();
        _collision.MapData = _h;
    }
}
