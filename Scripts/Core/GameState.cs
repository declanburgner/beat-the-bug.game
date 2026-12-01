using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace BeatTheBug.Core;

public class WorldRecord
{
    public bool Visited;
    public int Relationship = -1; // -1 = not yet set (uses generated default)
    public bool TaskAccepted;
    public List<int> ClearedOutposts = new();
    public List<int> LootedCrates = new();
}

/// <summary>All persistent game data. Serialized to user://save.json.</summary>
public class GameState
{
    public const string SavePath = "user://save.json";
    static readonly JsonSerializerOptions Opts = new() { IncludeFields = true, WriteIndented = true };

    public ulong Seed;
    public string Location = "Level1"; // Level1, StarMap, Planet
    public bool Level1Complete;
    public int Level1Checkpoint;
    public int CurrentStar;
    public int CurrentWorld = -1;
    public List<int> ExploredStars = new();
    public Dictionary<string, WorldRecord> Worlds = new();

    public float PlayerHealth = 100f;
    public float PlayerMaxHealth = 100f;
    public List<string> Weapons = new() { "flamethrower" };
    public Dictionary<string, int> Reserve = new() { ["fuel"] = 300 };
    public Dictionary<string, int> Magazines = new();

    public float ShipHull = 100f;
    public float ShipMaxHull = 100f;
    public float TurretDamageMul = 1f;

    public static GameState CreateNew(ulong seed) => new() { Seed = seed };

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
