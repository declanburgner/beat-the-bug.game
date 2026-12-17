using System;
using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

public partial class NutCrate : StaticBody3D, IInteractable
{
    public WorldRecord Record;
    public Action Collected;
    public string Prompt => "Collect the squirrels' stolen nuts";
    public bool CanInteract => !Record.NutsCollected && !Record.NutsReturned;

    public override void _Ready()
    {
        CollisionLayer = Layers.World | Layers.Interact;
        CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.2f, 0.6f, 0.9f) }, Position = Vector3.Up * 0.3f });
        var nuts = Mat.Color(new Color(0.8f, 0.5f, 0.18f));
        var caps = Mat.Color(new Color(0.4f, 0.22f, 0.08f));
        for (int layer = 0; layer < 2; layer++)
        {
            int width = 3 - layer;
            for (int x = 0; x < width; x++)
                for (int z = 0; z < width; z++)
                {
                    var pos = new Vector3((x - (width - 1) * 0.5f) * 0.3f, 0.14f + layer * 0.23f, (z - (width - 1) * 0.5f) * 0.3f);
                    Mat.Sphere(this, 0.14f, pos, nuts, new Vector3(1f, 1.1f, 1f));
                    Mat.Sphere(this, 0.1f, pos + Vector3.Up * 0.12f, caps, new Vector3(1f, 0.45f, 1f));
                }
        }
        AddChild(new Label3D
        {
            Text = "STOLEN NUTS", Position = Vector3.Up * 1f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36,
        });
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract) return;
        Record.NutsCollected = true;
        PlayerHud.Current?.ShowMessage("Nuts recovered! Bring them back to the squirrel leader.", new Color(1f, 0.6f, 0.2f));
        Sfx.Play3D(this, "pickup", GlobalPosition, 0f);
        Collected?.Invoke();
        Main.I.SaveGame(false);
        QueueFree();
    }
}
