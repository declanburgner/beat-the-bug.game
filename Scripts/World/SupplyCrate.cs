using System;
using BeatTheBug.Core;
using BeatTheBug.Data;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

/// <summary>Lootable supply crate: health, ammo/fuel, ship upgrade, or a weapon.</summary>
public partial class SupplyCrate : StaticBody3D, IInteractable
{
    public int Id;
    public string Contents = "health";
    public Action<SupplyCrate> OnLooted;
    bool _opened;
    MeshInstance3D _lid;

    public string Prompt => Contents == "supplies" ? "Open large supply crate" : "Open supply crate";
    public bool CanInteract => !_opened;

    public override void _Ready()
    {
        CollisionLayer = Layers.World;
        CollisionMask = 0;
        var size = new Vector3(1.2f, 0.8f, 0.8f);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = new Vector3(0, 0.4f, 0) });
        Mat.Box(this, size, new Vector3(0, 0.4f, 0), Mat.Color(new Color(0.3f, 0.35f, 0.25f), 0.7f, 0.3f));
        Mat.Box(this, new Vector3(1.22f, 0.1f, 0.82f), new Vector3(0, 0.55f, 0), Mat.Emissive(new Color(1f, 0.75f, 0.2f), 1.2f));
        _lid = Mat.Box(this, new Vector3(1.25f, 0.1f, 0.85f), new Vector3(0, 0.85f, 0), Mat.Color(new Color(0.25f, 0.3f, 0.2f), 0.7f, 0.3f));
    }

    public void Interact(PlayerController player)
    {
        if (_opened) return;
        _opened = true;
        _lid.Position = new Vector3(0.6f, 0.5f, 0.6f);
        _lid.RotationDegrees = new Vector3(0, 30, 70);
        Sfx.Play3D(this, "pickup", GlobalPosition, 0f, 0f);
        var hud = PlayerHud.Current;
        var s = Main.State;
        var gold = new Color(1f, 0.85f, 0.4f);
        switch (Contents)
        {
            case "supplies":
                player.Heal(player.MaxHealth);
                player.CurePoison();
                player.Weapons.RefillAll();
                hud?.ShowMessage("Health and ammo fully restored (poison cured)", new Color(0.5f, 1f, 0.5f));
                break;
            case "health":
                player.Heal(50);
                player.CurePoison();
                hud?.ShowMessage("+50 health (poison cured)", new Color(0.5f, 1f, 0.5f));
                break;
            case "upgrade":
                s.ShipMaxHull += 20;
                s.ShipHull = s.ShipMaxHull;
                s.TurretDamageMul += 0.15f;
                hud?.ShowMessage("SHIP UPGRADE: +20 max hull, +15% turret damage, hull repaired", gold);
                break;
            default:
                if (Contents.StartsWith("weapon:"))
                {
                    player.Weapons.Give(Contents.Substring(7));
                }
                else
                {
                    int amount = Contents switch { "fuel" => 150, "cells" => 60, "shells" => 12, "spikes" => 15, "rockets" => 3, _ => 20 };
                    int added = player.Weapons.AddReserve(Contents, amount);
                    hud?.ShowMessage($"+{added} {Contents}", gold);
                }
                break;
        }
        OnLooted?.Invoke(this);
    }

    public static string RandomContents(RandomNumberGenerator rng)
    {
        float r = rng.Randf();
        if (r < 0.25f) return "health";
        if (r < 0.5f) return "fuel";
        if (r < 0.65f) return "cells";
        if (r < 0.77f) return "shells";
        if (r < 0.9f) return "spikes";
        if (r < 0.95f) return "rockets";
        return "upgrade";
    }

    public static string WeaponName(string contents) => contents.StartsWith("weapon:") ? Database.Weapon(contents.Substring(7)).DisplayName : contents;
}
