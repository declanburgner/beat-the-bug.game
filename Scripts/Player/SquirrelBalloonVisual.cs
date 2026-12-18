using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Player;

public static class SquirrelBalloonVisual
{
    public static void Build(Node3D parent, bool includeHand = true)
    {
        if (includeHand)
            Mat.Capsule(parent, 0.045f, 0.16f, new Vector3(0, -0.05f, 0),
                Mat.Color(new Color(0.85f, 0.7f, 0.55f)), new Vector3(0, 0, 70));
        Mat.Cylinder(parent, 0.004f, 0.004f, 0.3f, Vector3.Up * 0.15f, Mat.Color(Colors.Ivory));
        var balloon = new Node3D
        {
            Name = "SquirrelBalloon", Position = Vector3.Up * 0.4f, Scale = Vector3.One * 0.8f,
            RotationDegrees = new Vector3(-8, -20, -8),
        };
        parent.AddChild(balloon);
        var fur = Mat.Color(new Color(0.65f, 0.3f, 0.08f), 0.25f);
        var cream = Mat.Color(new Color(1f, 0.8f, 0.5f), 0.25f);
        var black = Mat.Color(Colors.Black, 0.15f);
        Mat.Sphere(balloon, 0.11f, Vector3.Zero, fur, new Vector3(0.9f, 1.15f, 0.8f));
        Mat.Sphere(balloon, 0.075f, new Vector3(0, -0.01f, 0.06f), cream, new Vector3(0.8f, 1.1f, 0.5f));
        Mat.Sphere(balloon, 0.09f, new Vector3(0, 0.15f, 0.02f), fur);
        var tail = new Node3D { Name = "BushyTail", Position = new Vector3(0.13f, 0.04f, -0.03f) };
        balloon.AddChild(tail);
        Mat.Sphere(tail, 0.075f, Vector3.Zero, fur, new Vector3(1f, 1.8f, 0.85f));
        Mat.Sphere(tail, 0.095f, new Vector3(0.025f, 0.15f, 0), fur);
        Mat.Sphere(tail, 0.065f, new Vector3(-0.035f, 0.21f, 0.01f), fur);
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Sphere(balloon, 0.03f, new Vector3(side * 0.06f, 0.24f, 0.02f), fur, new Vector3(0.7f, 1.4f, 0.7f));
            Mat.Sphere(balloon, 0.014f, new Vector3(side * 0.035f, 0.17f, 0.1f), black);
            Mat.Sphere(balloon, 0.035f, new Vector3(side * 0.08f, -0.09f, 0.04f), fur);
            Mat.Sphere(balloon, 0.025f, new Vector3(side * 0.08f, 0.025f, 0.07f), fur);
            Mat.Box(balloon, new Vector3(0.013f, 0.025f, 0.008f), new Vector3(side * 0.009f, 0.095f, 0.147f), Mat.Color(Colors.Ivory));
        }
        Mat.Sphere(balloon, 0.04f, new Vector3(0, 0.12f, 0.1f), cream);
        Mat.Sphere(balloon, 0.016f, new Vector3(0, 0.135f, 0.14f), black);
    }
}
