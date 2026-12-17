using System;
using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

public partial class ShipTerminal : StaticBody3D, IInteractable
{
    public string Prompt { get; set; }
    public bool CanInteract => true;
    public Action Activated;

    public override void _Ready()
    {
        CollisionLayer = Layers.World | Layers.Interact;
        CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.5f, 1.8f, 1f) } });
        Mat.Box(this, new Vector3(1.5f, 1.8f, 1f), Vector3.Zero, Mat.Color(new Color(0.2f, 0.25f, 0.3f)));
        Mat.Box(this, new Vector3(1.2f, 0.8f, 0.05f), new Vector3(0, 0.3f, 0.53f), Mat.Emissive(new Color(0.3f, 1f, 0.4f), 2f));
    }

    public void Interact(PlayerController player) => Activated?.Invoke();
}
