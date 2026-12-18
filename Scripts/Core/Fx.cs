using Godot;

namespace BeatTheBug.Core;

/// <summary>Particle and light effects built from CpuParticles3D.</summary>
public static class Fx
{
    public static Node Root(Node fallback) => Main.I?.LevelRoot is World.HomeShipLevel home
        ? home.RoomRoot : (Node)Main.I?.LevelRoot ?? fallback.GetTree().Root;

    static void FreeLater(Node n, double seconds)
    {
        n.GetTree().CreateTimer(seconds, false).Timeout += () => { if (GodotObject.IsInstanceValid(n)) n.QueueFree(); };
    }

    public static void Burst(Node from, Vector3 pos, Color color, int amount = 12, float speed = 4f, float size = 0.06f, float life = 0.6f, bool additive = false)
    {
        var mesh = new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 4, Rings = 2, Material = Mat.Particle(additive) };
                var p = new CpuParticles3D
        {
            OneShot = true,
            Amount = amount,
            Lifetime = life,
            Explosiveness = 1f,
            Direction = Vector3.Up,
            Spread = 180f,
            InitialVelocityMin = speed * 0.4f,
            InitialVelocityMax = speed,
            Gravity = new Vector3(0, -9.8f, 0),
            ScaleAmountMin = 0.5f,
            ScaleAmountMax = 1.2f,
            Mesh = mesh,
            Color = color,
        };
        Root(from).AddChild(p);
        p.GlobalPosition = pos;
        p.Emitting = true;
        FreeLater(p, life + 0.5);
    }

    public static void Explosion(Node from, Vector3 pos, float scale = 1f)
    {
        Burst(from, pos, new Color(1f, 0.6f, 0.15f), 30, 10f * scale, 0.25f * scale, 0.7f, true);
        Burst(from, pos, new Color(0.2f, 0.2f, 0.2f), 20, 4f * scale, 0.4f * scale, 1.4f);
        Flash(from, pos, new Color(1f, 0.6f, 0.2f), 8f, 12f * scale, 0.25f);
    }

    public static void CraterExplosion(Node from, World.Terrain terrain, Vector3 pos, float radius)
    {
        terrain.Excavate(pos, radius);
        Explosion(from, pos, radius / 3f);
        Sfx.Play3D(from, "explosion", pos, -4f);
    }

    public static void Flash(Node from, Vector3 pos, Color c, float energy, float range, float dur)
    {
        var l = new OmniLight3D { LightColor = c, LightEnergy = energy, OmniRange = range };
        Root(from).AddChild(l);
        l.GlobalPosition = pos;
        var tw = l.CreateTween();
        tw.TweenProperty(l, "light_energy", 0f, dur);
        tw.TweenCallback(Callable.From(l.QueueFree));
    }

    public static void Tracer(Node from, Vector3 a, Vector3 b, Color c, float width = 0.03f, float lifetime = 0.05f)
    {
        float len = a.DistanceTo(b);
        if (len < 0.05f) return;
        var mi = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(width, width, len) },
            MaterialOverride = Mat.Emissive(c, 4f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Root(from).AddChild(mi);
        mi.GlobalPosition = (a + b) * 0.5f;
        var dir = (b - a).Normalized();
        var up = Mathf.Abs(dir.Y) > 0.95f ? Vector3.Right : Vector3.Up;
        mi.LookAt(b, up);
        FreeLater(mi, lifetime);
    }

    public static void ScatterCone(Node from, Vector3 start, Vector3 direction, float range, float halfAngle)
    {
        var material = Mat.Transparent(new Color(1f, 1f, 0.05f, 0.2f), true);
        material.EmissionEnabled = true;
        material.Emission = new Color(1f, 1f, 0.05f);
        material.EmissionEnergyMultiplier = 2f;
        var cone = new MeshInstance3D
        {
            Name = "ScatterCone",
            Mesh = new CylinderMesh
            {
                TopRadius = 0, BottomRadius = range * Mathf.Tan(Mathf.DegToRad(halfAngle)),
                Height = range, RadialSegments = 32,
            },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        Root(from).AddChild(cone);
        cone.GlobalPosition = start + direction * range * 0.5f;
        cone.LookAt(start + direction * range, Mathf.Abs(direction.Y) > 0.95f ? Vector3.Right : Vector3.Up);
        cone.RotateObjectLocal(Vector3.Right, Mathf.Pi / 2f);
        FreeLater(cone, 0.5);
    }

    static Gradient FireGradient()
    {
        var g = new Gradient();
        g.Offsets = new float[] { 0f, 0.3f, 0.7f, 1f };
        g.Colors = new[] { new Color(1f, 0.95f, 0.5f, 1f), new Color(1f, 0.55f, 0.1f, 0.9f), new Color(0.7f, 0.15f, 0.05f, 0.5f), new Color(0.1f, 0.1f, 0.1f, 0f) };
        return g;
    }

    /// <summary>Continuous fire emitter (burning ruins, burning bugs).</summary>
    public static CpuParticles3D Fire(Node3D parent, Vector3 localPos, float size = 0.5f, int amount = 24)
    {
        var p = new CpuParticles3D
        {
            Amount = amount,
            Lifetime = 0.9f,
            Position = localPos,
            Direction = Vector3.Up,
            Spread = 15f,
            Gravity = new Vector3(0, 2f, 0),
            InitialVelocityMin = 0.5f,
            InitialVelocityMax = 1.5f,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = size * 0.6f,
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.3f,
            Mesh = new QuadMesh { Size = new Vector2(size, size), Material = Mat.Particle(true) },
            ColorRamp = FireGradient(),
        };
        parent.AddChild(p);
        p.Emitting = true;
        return p;
    }

    /// <summary>Flamethrower jet. Emits along local -Z.</summary>
    public static CpuParticles3D FlameJet(Node3D parent, Vector3 localPos)
    {
        var p = new CpuParticles3D
        {
            Amount = 90,
            Lifetime = 0.45f,
            Position = localPos,
            Direction = new Vector3(0, 0, -1),
            Spread = 9f,
            Gravity = new Vector3(0, 1.5f, 0),
            InitialVelocityMin = 13f,
            InitialVelocityMax = 17f,
            ScaleAmountMin = 0.3f,
            ScaleAmountMax = 1.6f,
            Mesh = new QuadMesh { Size = new Vector2(0.55f, 0.55f), Material = Mat.Particle(true) },
            ColorRamp = FireGradient(),
            Emitting = false,
        };
        parent.AddChild(p);
        return p;
    }
}
