using Godot;

namespace BeatTheBug.Core;

/// <summary>Helpers for building placeholder geometry from primitives.</summary>
public static class Mat
{
    public static StandardMaterial3D Color(Color c, float rough = 0.85f, float metal = 0f)
        => new() { AlbedoColor = c, Roughness = rough, Metallic = metal };

    public static StandardMaterial3D Emissive(Color c, float energy = 3f)
        => new() { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = energy };

    public static StandardMaterial3D Transparent(Color c, bool unshaded = false)
        => new()
        {
            AlbedoColor = c,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = unshaded ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

    public static StandardMaterial3D Particle(bool additive = false)
        => new()
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = additive ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
        };

    public static MeshInstance3D Add(Node3D parent, Mesh mesh, Vector3 pos, Material m, Vector3? rotDeg = null)
    {
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos, MaterialOverride = m };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        parent.AddChild(mi);
        return mi;
    }

    public static MeshInstance3D Box(Node3D p, Vector3 size, Vector3 pos, Material m, Vector3? rot = null)
        => Add(p, new BoxMesh { Size = size }, pos, m, rot);

    public static MeshInstance3D Sphere(Node3D p, float r, Vector3 pos, Material m, Vector3? scale = null)
    {
        var mi = Add(p, new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 12, Rings = 6 }, pos, m);
        if (scale.HasValue) mi.Scale = scale.Value;
        return mi;
    }

    public static MeshInstance3D Capsule(Node3D p, float r, float h, Vector3 pos, Material m, Vector3? rot = null)
        => Add(p, new CapsuleMesh { Radius = r, Height = Mathf.Max(h, r * 2), RadialSegments = 10, Rings = 4 }, pos, m, rot);

    public static MeshInstance3D Cylinder(Node3D p, float top, float bottom, float h, Vector3 pos, Material m, Vector3? rot = null)
        => Add(p, new CylinderMesh { TopRadius = top, BottomRadius = bottom, Height = h, RadialSegments = 10 }, pos, m, rot);

    /// <summary>Static world box with collision on the World layer.</summary>
    public static StaticBody3D StaticBox(Node3D parent, Vector3 size, Vector3 pos, Material m, Vector3? rotDeg = null)
    {
        var body = new StaticBody3D { Position = pos, CollisionLayer = Layers.World, CollisionMask = 0 };
        if (rotDeg.HasValue) body.RotationDegrees = rotDeg.Value;
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m });
        parent.AddChild(body);
        return body;
    }

    public static StaticBody3D StaticCylinder(Node3D parent, float r, float h, Vector3 pos, Material m)
    {
        var body = new StaticBody3D { Position = pos, CollisionLayer = Layers.World, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = r, Height = h } });
        body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = h }, MaterialOverride = m });
        parent.AddChild(body);
        return body;
    }
}
