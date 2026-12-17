using Godot;

namespace BeatTheBug.Data;

public enum WeaponKind { Flamethrower, Hitscan, Rocket, Cutlass }

[GlobalClass]
public partial class WeaponStats : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public WeaponKind Kind { get; set; } = WeaponKind.Hitscan;
    [Export] public int Slot { get; set; } = 1;
    [Export] public string AmmoType { get; set; } = "cells";
    [Export] public float Damage { get; set; } = 10f;
    [Export] public float FireRate { get; set; } = 5f;
    [Export] public float Range { get; set; } = 60f;
    [Export] public int MagazineSize { get; set; } = 20;
    [Export] public float ReloadTime { get; set; } = 1.5f;
    [Export] public float SpreadDegrees { get; set; } = 1f;
    [Export] public int Pellets { get; set; } = 1;
    [Export] public bool Automatic { get; set; } = true;
    [Export] public float AmmoPerSecond { get; set; } = 0f;
    [Export] public float HeatPerSecond { get; set; } = 0f;
    [Export] public float CoolRate { get; set; } = 0.5f;
    [Export] public float ConeDegrees { get; set; } = 0f;
    [Export] public float DotDps { get; set; } = 0f;
    [Export] public float DotDuration { get; set; } = 0f;
    [Export] public Color TracerColor { get; set; } = new Color(0.4f, 0.9f, 1f);
    [Export] public Color BodyColor { get; set; } = new Color(0.3f, 0.3f, 0.35f);
}
