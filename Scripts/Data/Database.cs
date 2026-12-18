using System.Collections.Generic;
using Godot;

namespace BeatTheBug.Data;

/// <summary>Loads stats from .tres resources, falling back to built-in defaults.</summary>
public static class Database
{
    public static readonly string[] AllWeapons = { "flamethrower", "pulse_rifle", "scattergun", "spike_launcher", "bazooka", "laser_cutlass", "flame_flamberge" };

    static readonly Dictionary<string, WeaponStats> Weapons = new();
    static readonly Dictionary<string, EnemyStats> Enemies = new();

    public static int MaxReserve(string ammo) => ammo switch
    {
        "fuel" => 500,
        "cells" => 240,
        "shells" => 48,
        "spikes" => 60,
        "rockets" => 12,
        _ => 100,
    };

    public static WeaponStats Weapon(string id)
    {
        if (Weapons.TryGetValue(id, out var w)) return w;
        w = ResourceLoader.Exists($"res://Data/Weapons/{id}.tres") ? ResourceLoader.Load<WeaponStats>($"res://Data/Weapons/{id}.tres") : null;
        w ??= DefaultWeapon(id);
        Weapons[id] = w;
        return w;
    }

    public static EnemyStats Enemy(string id)
    {
        if (Enemies.TryGetValue(id, out var e)) return e;
        e = ResourceLoader.Exists($"res://Data/Enemies/{id}.tres") ? ResourceLoader.Load<EnemyStats>($"res://Data/Enemies/{id}.tres") : null;
        e ??= DefaultEnemy(id);
        Enemies[id] = e;
        return e;
    }

    static WeaponStats DefaultWeapon(string id) => id switch
    {
        "flamethrower" => new WeaponStats
        {
            Id = id, DisplayName = "Flamethrower", Kind = WeaponKind.Flamethrower, Slot = 1, AmmoType = "fuel",
            Damage = 32f, Range = 8f, MagazineSize = 0, AmmoPerSecond = 22f, HeatPerSecond = 0.22f, CoolRate = 0.35f,
            ConeDegrees = 22f, DotDps = 8f, DotDuration = 3f, BodyColor = new Color(0.6f, 0.15f, 0.1f),
        },
        "pulse_rifle" => new WeaponStats
        {
            Id = id, DisplayName = "Pulse Rifle", Slot = 2, AmmoType = "cells", Damage = 14f, FireRate = 8f, Range = 90f,
            MagazineSize = 30, ReloadTime = 1.6f, SpreadDegrees = 1.2f, BodyColor = new Color(0.2f, 0.45f, 0.5f),
        },
        "scattergun" => new WeaponStats
        {
            Id = id, DisplayName = "Scattergun", Slot = 3, AmmoType = "shells", Damage = 100f, FireRate = 1.3f, Range = 18.288f,
            MagazineSize = 6, ReloadTime = 2.2f, SpreadDegrees = 0f, ConeDegrees = 6f, Automatic = false,
            TracerColor = new Color(1f, 1f, 0.05f), BodyColor = new Color(0.45f, 0.3f, 0.15f),
        },
        "spike_launcher" => new WeaponStats
        {
            Id = id, DisplayName = "Spike Launcher", Slot = 4, AmmoType = "spikes", Damage = 28f, FireRate = 2f, Range = 70f,
            MagazineSize = 10, ReloadTime = 2f, SpreadDegrees = 0.5f, Automatic = false, DotDps = 7f, DotDuration = 4f,
            TracerColor = new Color(0.6f, 1f, 0.3f), BodyColor = new Color(0.3f, 0.4f, 0.2f),
        },
        "bazooka" => new WeaponStats
        {
            Id = id, DisplayName = "Bazooka", Kind = WeaponKind.Rocket, Slot = 5, AmmoType = "rockets",
            Damage = 400f, FireRate = 0.5f, Range = 150f, MagazineSize = 1, ReloadTime = 2.5f, Automatic = false,
            TracerColor = new Color(1f, 0.5f, 0.1f), BodyColor = new Color(0.25f, 0.35f, 0.15f),
        },
        "laser_cutlass" => new WeaponStats
        {
            Id = id, DisplayName = "Laser Cutlass", Kind = WeaponKind.Cutlass, Slot = 6, AmmoType = "",
            Damage = 150f, FireRate = 2f, Range = 3f, MagazineSize = 0, Automatic = false,
            TracerColor = new Color(0.2f, 0.9f, 1f), BodyColor = new Color(0.2f, 0.25f, 0.3f),
        },
        "flame_flamberge" => new WeaponStats
        {
            Id = id, DisplayName = "Flame Flamberge", Kind = WeaponKind.Cutlass, Slot = 7, AmmoType = "",
            Damage = 100f, FireRate = 2f, Range = 3f, MagazineSize = 0, Automatic = false,
            DotDps = 20f, DotDuration = 0.5f,
            TracerColor = new Color(1f, 0.141f, 0f), BodyColor = new Color(0.863f, 0.078f, 0.235f),
        },
        _ => new WeaponStats { Id = id, DisplayName = id },
    };

    static EnemyStats DefaultEnemy(string id) => id switch
    {
        "spawner_yellow" => new EnemyStats { Id = id, DisplayName = "Level 1 Yellow Tower", MaxHealth = 50f, MoveSpeed = 0f, DetectRange = 65f, Scale = 1.9f },
        "spawner_green" => new EnemyStats { Id = id, DisplayName = "Level 2 Green Tower", MaxHealth = 100f, MoveSpeed = 0f, DetectRange = 65f, Scale = 1.9f },
        "spawner_red" => new EnemyStats { Id = id, DisplayName = "Level 3 Red Tower", MaxHealth = 150f, MoveSpeed = 0f, DetectRange = 65f, Scale = 1.9f },
        "whimp" => new EnemyStats { Id = id, DisplayName = "Whimp", MaxHealth = 22f, MoveSpeed = 6f, Damage = 5f, AttackRange = 1.4f, AttackCooldown = 0.9f, DetectRange = 22f, Scale = 0.6f },
        "mid_bug" => new EnemyStats { Id = id, DisplayName = "Mid Bug", MaxHealth = 95f, MoveSpeed = 4f, Damage = 16f, AttackRange = 2.1f, AttackCooldown = 1.4f, DetectRange = 26f, MaxMolts = 3, MoltCooldown = 6f, CommandRadius = 16f },
        "large_bug" => new EnemyStats { Id = id, DisplayName = "Large Bug", MaxHealth = 320f, MoveSpeed = 3f, Damage = 28f, AttackRange = 3f, AttackCooldown = 1.8f, DetectRange = 40f, Scale = 1.6f, MaxMolts = 3, MoltCooldown = 7f, CommandRadius = 28f, SpecialCooldown = 4f, SpecialRange = 35f, SpecialDamage = 10f },
        "molt" => new EnemyStats { Id = id, DisplayName = "Molt", MaxHealth = 35f, MoveSpeed = 4.5f, Damage = 7f, AttackRange = 1.6f, AttackCooldown = 1.1f, DetectRange = 30f, Scale = 0.95f },
        _ => new EnemyStats { Id = id, DisplayName = id },
    };
}
