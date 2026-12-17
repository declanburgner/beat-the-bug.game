using System;
using BeatTheBug.Core;
using BeatTheBug.Data;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

/// <summary>Floating weapon that the player can pick up.</summary>
public partial class WeaponPickup : Area3D, IInteractable
{
    public string WeaponId = "pulse_rifle";
    public Action OnTaken;
    Node3D _model;
    float _t;

    public string Prompt => $"Pick up {Database.Weapon(WeaponId).DisplayName}";
    public bool CanInteract => true;

    public override void _Ready()
    {
        CollisionLayer = Layers.Interact;
        CollisionMask = 0;
        Monitoring = false;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.8f } });
        var w = Database.Weapon(WeaponId);
        _model = new Node3D();
        AddChild(_model);
        if (w.Id == "flame_flamberge")
            PlayerWeapons.BuildFlambergeModel(_model, w);
        else if (w.Kind == WeaponKind.Cutlass)
        {
            Mat.Cylinder(_model, 0.04f, 0.04f, 0.25f, Vector3.Zero, Mat.Color(w.BodyColor));
            Mat.Box(_model, new Vector3(0.3f, 0.04f, 0.1f), new Vector3(0, 0.14f, 0), Mat.Color(w.BodyColor));
            Mat.Box(_model, new Vector3(0.06f, 0.75f, 0.03f), new Vector3(0, 0.53f, 0), Mat.Emissive(w.TracerColor, 3f));
        }
        else if (w.Kind == WeaponKind.Rocket)
            Mat.Cylinder(_model, 0.13f, 0.15f, 1.1f, Vector3.Zero, Mat.Color(w.BodyColor), new Vector3(90, 0, 0));
        else
        {
            Mat.Box(_model, new Vector3(0.12f, 0.16f, 0.8f), Vector3.Zero, Mat.Color(w.BodyColor, 0.4f, 0.5f));
            Mat.Box(_model, new Vector3(0.13f, 0.03f, 0.5f), new Vector3(0, -0.06f, -0.1f), Mat.Emissive(w.TracerColor, 2.5f));
        }
        AddChild(new OmniLight3D { LightColor = w.TracerColor, LightEnergy = 1.5f, OmniRange = 4f });
        Mat.Cylinder(this, 0.6f, 0.6f, 0.04f, new Vector3(0, -0.9f, 0), Mat.Emissive(new Color(1f, 0.8f, 0.3f), 1f));
    }

    public override void _Process(double delta)
    {
        _t += (float)delta;
        _model.Rotation = new Vector3(0, _t * 1.5f, 0);
        _model.Position = new Vector3(0, Mathf.Sin(_t * 2f) * 0.1f, 0);
    }

    public void Interact(PlayerController player)
    {
        player.Weapons.Give(WeaponId);
        Sfx.Play3D(this, "pickup", GlobalPosition, 0f, 0f);
        OnTaken?.Invoke();
        QueueFree();
    }
}
