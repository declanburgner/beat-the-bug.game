using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Player;

public partial class PetFollower : CharacterBody3D
{
    public const float OwnerClearance = 5f * 0.3048f;
    public PlayerController Player;
    public PetKind Kind;
    Node3D _model, _tail;
    float _animation, _stuckTime;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = Layers.World;
        FloorSnapLength = 0.5f;
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.2f, Height = 0.6f },
            Position = Vector3.Up * 0.3f,
        });
        _model = new Node3D { Name = Kind.ToString() };
        AddChild(_model);
        switch (Kind)
        {
            case PetKind.WhiteBunny: BuildBunny(); break;
            case PetKind.Foxy: BuildFox(); break;
            case PetKind.Chameleon: BuildChameleon(); break;
            default: throw new System.InvalidOperationException($"Unknown pet: {Kind}");
        }
    }

    Vector3 FollowPosition => Player.GetParent() is World.HomeShipLevel
        ? Player.GlobalPosition - Player.GlobalBasis.X * 0.8f - Player.GlobalBasis.Z * 2.2f
        : Player.GlobalPosition - Player.GlobalBasis.X * 1.5f + Player.GlobalBasis.Z * 1.5f;

    public void Reposition()
    {
        var position = FollowPosition;
        var ground = Damage.Ray(this, position + Vector3.Up * 2, position + Vector3.Down * 5, Layers.World);
        GlobalPosition = ground.Count > 0 ? ground["position"].AsVector3() + Vector3.Up * 0.03f : position;
        Velocity = Vector3.Zero;
        _stuckTime = 0;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!GodotObject.IsInstanceValid(Player) || !Player.IsAlive) return;
        float dt = (float)delta;
        var offset = FollowPosition - GlobalPosition;
        if (offset.Length() > 12f || Mathf.Abs(offset.Y) > 5f)
        {
            Reposition();
            return;
        }
        offset.Y = 0;
        float distance = offset.Length();
        var direction = distance > 0.3f ? offset.Normalized() : Vector3.Zero;
        float speed = Mathf.Min(11f, distance * 3f);
        var away = GlobalPosition - Player.GlobalPosition;
        away.Y = 0;
        if (away.Length() < OwnerClearance)
        {
            direction = away.LengthSquared() > 0.001f ? away.Normalized() : -Player.GlobalBasis.X;
            speed = 3f;
        }
        else if (direction != Vector3.Zero && dt > 0)
        {
            var step = direction * speed * dt;
            float closest = Mathf.Clamp(-away.Dot(step) / step.LengthSquared(), 0, 1);
            if ((away + step * closest).Length() < OwnerClearance)
            {
                var radial = away.Normalized();
                direction = (direction - radial * direction.Dot(radial)).Normalized();
                speed = Mathf.Min(speed, distance / dt);
            }
        }
        Velocity = new Vector3(direction.X * speed, IsOnFloor() ? 0 : Velocity.Y - 16f * dt, direction.Z * speed);
        var before = GlobalPosition;
        MoveAndSlide();
        var travelled = GlobalPosition - before;
        travelled.Y = 0;
        _stuckTime = distance > 0.6f && travelled.Length() < speed * dt * 0.2f ? _stuckTime + dt : 0;
        if (_stuckTime > 2f) Reposition();
        if (direction != Vector3.Zero)
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-direction.X, -direction.Z), Mathf.Min(1, dt * 8)), 0);
        _animation += dt * (direction == Vector3.Zero ? 1f : 10f);
        _model.Position = Vector3.Up * (direction == Vector3.Zero ? 0 : Mathf.Abs(Mathf.Sin(_animation)) * (Kind == PetKind.WhiteBunny ? 0.12f : 0.025f));
        if (_tail != null) _tail.Rotation = new Vector3(0, Mathf.Sin(_animation) * 0.2f, 0);
    }

    void BuildBunny()
    {
        var white = Mat.Color(Colors.White);
        var pink = Mat.Color(new Color(1f, 0.65f, 0.7f));
        Mat.Sphere(_model, 0.23f, new Vector3(0, 0.28f, 0.04f), white, new Vector3(0.9f, 1f, 1.3f));
        Mat.Sphere(_model, 0.16f, new Vector3(0, 0.48f, -0.2f), white);
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Sphere(_model, 0.06f, new Vector3(side * 0.08f, 0.75f, -0.18f), white, new Vector3(0.8f, 2.8f, 0.7f));
            Mat.Sphere(_model, 0.04f, new Vector3(side * 0.08f, 0.75f, -0.215f), pink, new Vector3(0.7f, 3f, 0.3f));
            Mat.Sphere(_model, 0.025f, new Vector3(side * 0.09f, 0.51f, -0.33f), Mat.Color(Colors.Black));
            Mat.Sphere(_model, 0.08f, new Vector3(side * 0.15f, 0.09f, -0.15f), white, new Vector3(0.8f, 0.7f, 1.5f));
            Mat.Sphere(_model, 0.09f, new Vector3(side * 0.16f, 0.12f, 0.2f), white);
        }
        Mat.Sphere(_model, 0.025f, new Vector3(0, 0.46f, -0.36f), pink);
        Mat.Sphere(_model, 0.1f, new Vector3(0, 0.31f, 0.35f), white);
    }

    void BuildFox()
    {
        var orange = Mat.Color(new Color(0.9f, 0.32f, 0.06f));
        var cream = Mat.Color(new Color(1f, 0.92f, 0.78f));
        var dark = Mat.Color(new Color(0.12f, 0.08f, 0.06f));
        Mat.Sphere(_model, 0.2f, new Vector3(0, 0.35f, 0), orange, new Vector3(0.8f, 1f, 1.6f));
        Mat.Sphere(_model, 0.17f, new Vector3(0, 0.55f, -0.28f), orange);
        Mat.Sphere(_model, 0.095f, new Vector3(0, 0.51f, -0.42f), cream, new Vector3(0.85f, 0.65f, 1.3f));
        Mat.Sphere(_model, 0.03f, new Vector3(0, 0.52f, -0.53f), dark);
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Cylinder(_model, 0, 0.07f, 0.2f, new Vector3(side * 0.11f, 0.75f, -0.25f), orange);
            Mat.Sphere(_model, 0.025f, new Vector3(side * 0.085f, 0.59f, -0.42f), dark);
            foreach (float z in new[] { -0.2f, 0.2f })
                Mat.Capsule(_model, 0.055f, 0.25f, new Vector3(side * 0.12f, 0.14f, z), dark);
        }
        _tail = new Node3D { Position = new Vector3(0, 0.3f, 0.25f) };
        _model.AddChild(_tail);
        Mat.Capsule(_tail, 0.11f, 0.5f, new Vector3(0, 0.04f, 0.2f), orange, new Vector3(70, 0, 0));
        Mat.Sphere(_tail, 0.1f, new Vector3(0, 0.11f, 0.43f), cream);
    }

    void BuildChameleon()
    {
        var green = Mat.Color(new Color(0.25f, 0.75f, 0.12f));
        var light = Mat.Color(new Color(0.65f, 0.9f, 0.18f));
        Mat.Sphere(_model, 0.19f, new Vector3(0, 0.22f, 0), green, new Vector3(0.75f, 0.85f, 1.5f));
        Mat.Sphere(_model, 0.14f, new Vector3(0, 0.26f, -0.27f), green);
        Mat.Add(_model, new PrismMesh { Size = new Vector3(0.06f, 0.15f, 0.4f) }, new Vector3(0, 0.4f, -0.02f), light);
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Sphere(_model, 0.07f, new Vector3(side * 0.13f, 0.29f, -0.3f), light);
            Mat.Sphere(_model, 0.025f, new Vector3(side * 0.18f, 0.29f, -0.32f), Mat.Color(Colors.Black));
            foreach (float z in new[] { -0.18f, 0.18f })
                Mat.Sphere(_model, 0.055f, new Vector3(side * 0.19f, 0.07f, z), green, new Vector3(1.4f, 0.65f, 1f));
        }
        _tail = new Node3D { Position = new Vector3(0, 0.2f, 0.3f) };
        _model.AddChild(_tail);
        for (int i = 0; i < 10; i++)
        {
            float angle = i * Mathf.Pi / 5f;
            Mat.Sphere(_tail, 0.035f, new Vector3(0, Mathf.Sin(angle) * 0.12f, 0.12f - Mathf.Cos(angle) * 0.12f), green);
        }
    }
}
