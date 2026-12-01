using System;
using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

/// <summary>Invisible box that fires when the player enters it (hints, checkpoints).</summary>
public partial class TriggerZone : Area3D
{
    public Vector3 Size = new(20, 6, 4);
    public bool Once = true;
    public Action<PlayerController> OnEnter;
    bool _fired;

    public override void _Ready()
    {
        CollisionLayer = 0;
        CollisionMask = Layers.Player;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Size }, Position = new Vector3(0, Size.Y / 2, 0) });
        BodyEntered += body =>
        {
            if (body is not PlayerController p || (Once && _fired)) return;
            _fired = true;
            OnEnter?.Invoke(p);
        };
    }
}
