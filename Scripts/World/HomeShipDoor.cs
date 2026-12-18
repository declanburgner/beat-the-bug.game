using System;
using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

public partial class HomeShipDoor : StaticBody3D, IInteractable
{
    public string Destination;
    public Action Enter;
    public string Prompt => $"Enter {Destination}";
    public bool CanInteract => true;

    public override void _Ready()
    {
        CollisionLayer = Layers.World | Layers.Interact;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(2.5f, 3.5f, 0.3f) },
            Position = Vector3.Up * 1.75f,
        });
        Mat.Box(this, new Vector3(2.5f, 3.5f, 0.3f), Vector3.Up * 1.75f,
            Mat.Color(new Color(0.15f, 0.35f, 0.5f), 0.5f, 0.6f));
        Mat.Box(this, new Vector3(0.06f, 3.2f, 0.34f), Vector3.Up * 1.75f,
            Mat.Emissive(new Color(0.3f, 0.8f, 1f), 1f));
        AddChild(new Label3D
        {
            Text = Destination.ToUpperInvariant(), Position = Vector3.Up * 3.8f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26,
        });
    }

    public void Interact(PlayerController player) => Enter();
}
