using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

public class BugLook
{
    public bool Wings, Pinchers, AxeHands, BackSpikes, Husk;
    public float Thin = 1f;
}

public class BugRig
{
    public Node3D Root, LegL, LegR, ArmL, ArmR, WingL, WingR;
    public StandardMaterial3D Skin;
}

/// <summary>Builds the humanoid insect body: brown chitin, glowing green eyes.</summary>
public static class BugVisuals
{
    public static readonly Color SkinBrown = new(0.36f, 0.23f, 0.12f);
    public static readonly Color ChitinDark = new(0.2f, 0.12f, 0.06f);
    public static readonly Color EyeGreen = new(0.25f, 1f, 0.2f);
    static StandardMaterial3D _eye, _chitin, _bone, _wing, _poison, _huskEye;

    public static BugRig Build(Node3D parent, BugLook look, float scale)
    {
        _eye ??= Mat.Emissive(EyeGreen, 6f);
        _huskEye ??= Mat.Emissive(new Color(0.3f, 0.6f, 0.25f), 1.5f);
        _chitin ??= Mat.Color(ChitinDark, 0.4f, 0.1f);
        _bone ??= Mat.Color(new Color(0.75f, 0.7f, 0.6f), 0.3f, 0.2f);
        _wing ??= Mat.Transparent(new Color(0.8f, 0.65f, 0.35f, 0.45f));
        _poison ??= Mat.Emissive(new Color(0.55f, 0.9f, 0.15f), 1.5f);

        var skin = new StandardMaterial3D
        {
            AlbedoColor = look.Husk ? new Color(0.62f, 0.52f, 0.38f, 0.75f) : SkinBrown,
            Roughness = 0.55f,
            EmissionEnabled = true,
            Emission = Colors.Black,
        };
        if (look.Husk) skin.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        var chitin = look.Husk ? skin : _chitin;
        float th = look.Thin;

        var rig = new BugRig { Skin = skin, Root = new Node3D { Scale = Vector3.One * scale } };
        parent.AddChild(rig.Root);
        var r = rig.Root;

        rig.LegL = Pivot(r, new Vector3(-0.14f, 0.9f, 0));
        rig.LegR = Pivot(r, new Vector3(0.14f, 0.9f, 0));
        foreach (var leg in new[] { rig.LegL, rig.LegR })
        {
            Mat.Capsule(leg, 0.085f * th, 0.5f, new Vector3(0, -0.22f, 0), skin);
            Mat.Capsule(leg, 0.07f * th, 0.5f, new Vector3(0, -0.65f, 0.03f), chitin);
        }
        Mat.Capsule(r, 0.22f * th, 0.8f, new Vector3(0, 1.3f, 0), skin);
        Mat.Box(r, new Vector3(0.36f * th, 0.42f, 0.06f), new Vector3(0, 1.38f, -0.19f * th), chitin);
        Mat.Box(r, new Vector3(0.3f * th, 0.1f, 0.05f), new Vector3(0, 1.12f, -0.18f * th), chitin);
        Mat.Sphere(r, 0.17f, new Vector3(0, 1.85f, 0), skin, new Vector3(0.9f, 1.05f, 1f));
        var eye = look.Husk ? _huskEye : _eye;
        Mat.Sphere(r, 0.055f, new Vector3(-0.075f, 1.88f, -0.13f), eye, new Vector3(1f, 0.8f, 0.6f));
        Mat.Sphere(r, 0.055f, new Vector3(0.075f, 1.88f, -0.13f), eye, new Vector3(1f, 0.8f, 0.6f));
        Mat.Cylinder(r, 0.005f, 0.012f, 0.35f, new Vector3(-0.07f, 2.1f, -0.08f), chitin, new Vector3(-30, 0, 20));
        Mat.Cylinder(r, 0.005f, 0.012f, 0.35f, new Vector3(0.07f, 2.1f, -0.08f), chitin, new Vector3(-30, 0, -20));
        Mat.Box(r, new Vector3(0.04f, 0.08f, 0.1f), new Vector3(-0.05f, 1.72f, -0.14f), chitin, new Vector3(0, 20, 0));
        Mat.Box(r, new Vector3(0.04f, 0.08f, 0.1f), new Vector3(0.05f, 1.72f, -0.14f), chitin, new Vector3(0, -20, 0));

        rig.ArmL = Pivot(r, new Vector3(-0.3f, 1.6f, 0));
        rig.ArmR = Pivot(r, new Vector3(0.3f, 1.6f, 0));
        foreach (var arm in new[] { rig.ArmL, rig.ArmR })
        {
            Mat.Capsule(arm, 0.07f * th, 0.75f, new Vector3(0, -0.35f, 0), skin);
            if (look.Pinchers)
            {
                Mat.Box(arm, new Vector3(0.03f, 0.18f, 0.05f), new Vector3(-0.04f, -0.78f, -0.03f), chitin, new Vector3(0, 0, 18));
                Mat.Box(arm, new Vector3(0.03f, 0.18f, 0.05f), new Vector3(0.04f, -0.78f, -0.03f), chitin, new Vector3(0, 0, -18));
            }
            if (look.AxeHands)
            {
                Mat.Box(arm, new Vector3(0.05f, 0.5f, 0.08f), new Vector3(0, -0.8f, -0.02f), chitin);
                Mat.Add(arm, new PrismMesh { Size = new Vector3(0.42f, 0.32f, 0.04f) }, new Vector3(0, -0.95f, -0.2f), _bone, new Vector3(0, 90, 90));
            }
        }

        if (look.Wings)
        {
            rig.WingL = Pivot(r, new Vector3(-0.08f, 1.5f, 0.2f));
            rig.WingR = Pivot(r, new Vector3(0.08f, 1.5f, 0.2f));
            Mat.Box(rig.WingL, new Vector3(0.7f, 0.02f, 0.28f), new Vector3(-0.35f, 0, 0.05f), _wing);
            Mat.Box(rig.WingR, new Vector3(0.7f, 0.02f, 0.28f), new Vector3(0.35f, 0, 0.05f), _wing);
        }

        if (look.BackSpikes)
        {
            for (int i = 0; i < 7; i++)
            {
                float y = 1.0f + i * 0.13f;
                float x = (i % 2 == 0 ? -1 : 1) * 0.09f;
                Mat.Cylinder(r, 0f, 0.05f, 0.32f + (i % 3) * 0.06f, new Vector3(x, y, 0.24f), _poison, new Vector3(-60, 0, x * 100));
            }
        }
        return rig;
    }

    static Node3D Pivot(Node3D parent, Vector3 pos)
    {
        var n = new Node3D { Position = pos };
        parent.AddChild(n);
        return n;
    }
}
