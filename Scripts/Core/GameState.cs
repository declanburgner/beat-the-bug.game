using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace BeatTheBug.Core;

public enum CosmeticKind { None, SquirrelBalloon = 1 }
public enum PetKind { None, WhiteBunny, Foxy, Chameleon }

public class TerrainCrater
{
    public float X, Z, Radius;
}

public class WorldRecord
{
    public bool Visited;
    public int Relationship = -1; // -1 = not yet set (uses generated default)
    public bool TaskAccepted;
    public bool NutsCollected, NutsReturned;
    public bool TroopsJoined; // this world's remaining fighters have joined the player's squad
    public List<int> ClearedOutposts = new();
    public List<int> LootedCrates = new();
    public List<int> LootedOutpostSupplies = new();
    public List<int> DestroyedOutpostTurrets = new();
    public List<TerrainCrater> Craters = new();
}

/// <summary>All persistent game data. Serialized to user://save.json.</summary>
public class GameState
{
    public const string SavePath = "user://save.json";
    static readonly JsonSerializerOptions Opts = new() { IncludeFields = true, WriteIndented = true };

    public ulong Seed;
    public float Score;
    public int HealthMelons;
    public int Turrets;
    public List<float> RecoveredTurretHealth = new();
    public CosmeticKind Cosmetic;
    public PetKind Pet;

    [JsonPropertyName("OwnsShipBalloon")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyOwnsShipBalloon
    {
        get => null;
        set
        {
            if (value == true && Cosmetic == CosmeticKind.None) Cosmetic = CosmeticKind.SquirrelBalloon;
        }
    }

    public bool RunEnded;
    public const float RespawnCost = 50f;

    public void RecoverTurret(float health)
    {
        if (!float.IsFinite(health) || health <= 0f || health > World.CombatTurret.FullHealth)
            throw new System.ArgumentOutOfRangeException(nameof(health));
        RecoveredTurretHealth.Add(health);
        Turrets++;
    }

    public float NextTurretHealth()
    {
        if (Turrets <= 0) throw new System.InvalidOperationException("No turret available to deploy.");
        return RecoveredTurretHealth.Count > 0 ? RecoveredTurretHealth[RecoveredTurretHealth.Count - 1] : World.CombatTurret.FullHealth;
    }

    public void ConsumeTurret()
    {
        if (Turrets <= 0) throw new System.InvalidOperationException("No turret available to deploy.");
        if (RecoveredTurretHealth.Count > 0) RecoveredTurretHealth.RemoveAt(RecoveredTurretHealth.Count - 1);
        Turrets--;
    }

    public bool TryPayForRespawn()
    {
        if (RunEnded) return false;
        if (Score < RespawnCost)
        {
            RunEnded = true;
            return false;
        }
        Score -= RespawnCost;
        return true;
    }
    public bool TryUseHealthMelon(IHealable target, out string message)
    {
        if (HealthMelons <= 0)
        {
            message = "No health melons left.";
            return false;
        }
        if (!target.IsAlive || target.Health >= target.MaxHealth)
        {
            message = "This unit does not need healing.";
            return false;
        }
        target.Heal(10f);
        HealthMelons--;
        message = "Healed 10 health (-1 melon).";
        return true;
    }

    public string Location = "Level1"; // Level1, StarMap, Planet, SpaceBattle, Boarding, HomeShip
    public int CurrentEnemyShip;
    public List<int> DestroyedEnemyShips = new();
    public Dictionary<int, float> EnemyShipHull = new();
    public Dictionary<int, List<int>> DefeatedShipCrew = new();
    public int EnemyFleetBalanceVersion;
    public bool Level1Complete;
    public int Level1Checkpoint;
    public int CurrentStar;
    public int CurrentWorld = -1;
    public List<int> ExploredStars = new();
    public Dictionary<string, WorldRecord> Worlds = new();
    /// <summary>Species (FactionId values) the player has allied with. Allying once makes every world of that species trust the player.</summary>
    public List<int> AlliedFactions = new();
    /// <summary>Allied troops travelling with the player, keyed by FactionId value.</summary>
    public Dictionary<int, int> Troops = new();

    public int TotalTroops
    {
        get { int n = 0; foreach (var v in Troops.Values) n += v; return n; }
    }

    public void AddTroops(int faction, int count)
    {
        Troops.TryGetValue(faction, out int n);
        Troops[faction] = Mathf.Max(0, n + count);
    }

    public float PlayerHealth = 100f;
    public float PlayerMaxHealth = 100f;
    public List<string> Weapons = new() { "flamethrower" };
    public List<string> UnlockedAchievements = new();
    public Dictionary<string, int> Reserve = new() { ["fuel"] = 300 };
    public Dictionary<string, int> Magazines = new();

    public float ShipHull = 100f;
    public float ShipMaxHull = 100f;
    public float TurretDamageMul = 1f;

    public static GameState CreateNew(ulong seed) => new() { Seed = seed, EnemyFleetBalanceVersion = 2 };

    public void UpgradeEnemyFleet(StarMap.Galaxy galaxy)
    {
        if (EnemyFleetBalanceVersion >= 2) return;
        foreach (var ship in galaxy.EnemyShips)
            if (EnemyShipHull.TryGetValue(ship.Id, out float hull))
            {
                bool reinforced = ship.Class == StarMap.EnemyShipClass.FactoryShip || ship.Class == StarMap.EnemyShipClass.HabitationShip;
                float multiplier = EnemyFleetBalanceVersion < 1 ? ship.HullMultiplier : (reinforced ? 10f : 1f);
                EnemyShipHull[ship.Id] = hull * multiplier;
            }
        EnemyFleetBalanceVersion = 2;
    }

    public WorldRecord GetWorld(int star, int world)
    {
        string key = $"{star}_{world}";
        if (!Worlds.TryGetValue(key, out var r)) Worlds[key] = r = new WorldRecord();
        return r;
    }

    public bool IsExplored(int star) => ExploredStars.Contains(star);

    public void MarkExplored(int star)
    {
        if (!ExploredStars.Contains(star)) ExploredStars.Add(star);
    }

    public bool TryUnlockAchievement(string id)
    {
        if (UnlockedAchievements.Contains(id)) return false;
        UnlockedAchievements.Add(id);
        return true;
    }

    public void NormalizeGalaxy(StarMap.Galaxy galaxy)
    {
        // The removed faction's numeric ID must not grant an unearned squirrel alliance.
        AlliedFactions.Remove(3);
        Troops.Remove(3);
        ExploredStars.RemoveAll(id => id < 0 || id >= galaxy.Stars.Count);
        if (CurrentStar < 0 || CurrentStar >= galaxy.Stars.Count)
        {
            CurrentStar = galaxy.HomeStar;
            CurrentWorld = -1;
            Location = "StarMap";
        }
    }

    public void Save()
    {
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        f?.StoreString(JsonSerializer.Serialize(this, Opts));
    }

    public static bool HasSave => FileAccess.FileExists(SavePath);

    public static GameState Load()
    {
        if (!HasSave) return null;
        try
        {
            using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
            return JsonSerializer.Deserialize<GameState>(f.GetAsText(), Opts);
        }
        catch (System.Exception e)
        {
            GD.PushError($"Failed to load save: {e.Message}");
            return null;
        }
    }
}
