using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.Ship;

/// <summary>Interaction volume on the ship's side used to board and take off.</summary>
public partial class ShipHatch : Area3D, IInteractable
{
    public Ship Ship;
    public bool Enabled = true;

    public string Prompt => "Board ship and take off";
    public bool CanInteract => Enabled;

    public override void _Ready()
    {
        CollisionLayer = Layers.Interact;
        CollisionMask = 0;
        Monitoring = false;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.2f, 2.2f, 2.4f) } });
        Mat.Box(this, new Vector3(0.08f, 1.4f, 1.2f), new Vector3(0.3f, 0, 0), Mat.Emissive(new Color(0.9f, 0.7f, 0.2f), 0.8f));
    }

    public void Interact(PlayerController player)
    {
        if (!Enabled) return;
        Ship.OnBoard?.Invoke();
    }
}
