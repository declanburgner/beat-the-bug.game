using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.StarMap;

public enum Biome { Ash, Desert, Ice, Jungle, Toxic }
public enum FactionId { Bugs = 0, Survivors = 1, Mantari = 2, Squirrels = 4 }
public enum Relationship { Hostile = 0, Neutral = 1, Allied = 2 }

public class WorldInfo
{
    public int Star, Index;
    public string Name;
    public Biome Biome;
    public FactionId Faction;
    public int Threat;
    public Relationship DefaultRelationship;
    public ulong Seed;
}

public class StarSystem
{
    public int Id;
    public string Name;
    public Vector3 Position;
    public Color Color;
    public float Size;
    public List<WorldInfo> Worlds = new();
}

/// <summary>Deterministic galaxy generated from a single seed.</summary>
public class Galaxy
{
    /// <summary>Total worlds on the map (one world per system).</summary>
    public const int StarCount = 25;
    public const int BugWorldCount = 12;
    /// <summary>Galaxy is a flattened 3D disc of this radius / half-thickness.</summary>
    public const float Radius = 320f, HalfThickness = 90f;
    public readonly ulong Seed;
    public readonly List<StarSystem> Stars = new();
    public readonly List<EnemyShipInfo> EnemyShips;
    public int HomeStar => 0;

    static readonly string[] Syl = { "ka", "ro", "vex", "tor", "al", "zu", "mir", "eth", "nor", "qua", "sel", "dra", "on", "ix", "bel", "ka", "um", "rah", "tes", "lyn", "gor", "phi", "ste", "xi" };
    static readonly Color[] StarColors = { new(1f, 0.95f, 0.8f), new(1f, 0.7f, 0.4f), new(0.7f, 0.8f, 1f), new(1f, 0.5f, 0.4f), new(1f, 1f, 0.6f) };
    static readonly FactionId[] NonBug = { FactionId.Survivors, FactionId.Mantari, FactionId.Squirrels };

    public Galaxy(ulong seed)
    {
        Seed = seed;
        var rng = Rng.Create(seed, 1);
        float minSpacing = 48f;
        int attempts = 0;
        while (Stars.Count < StarCount)
        {
            if (++attempts % 2000 == 0) minSpacing *= 0.85f;
            var p = Stars.Count == 0
                ? Vector3.Zero
                : new Vector3(rng.RandfRange(-Radius, Radius), rng.RandfRange(-HalfThickness, HalfThickness), rng.RandfRange(-Radius, Radius));
            if (new Vector2(p.X, p.Z).Length() > Radius) continue;
            bool ok = true;
            foreach (var s in Stars) if (s.Position.DistanceTo(p) < minSpacing) { ok = false; break; }
            if (!ok) continue;
            Stars.Add(new StarSystem
            {
                Id = Stars.Count,
                Name = MakeName(rng, 2, 3),
                Position = p,
                Color = StarColors[rng.RandiRange(0, StarColors.Length - 1)],
                Size = rng.RandfRange(3f, 7f),
            });
        }

        // Exactly BugWorldCount worlds are bug-occupied; the home world is always one of them.
        var order = new List<int>();
        for (int i = 1; i < StarCount; i++) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = rng.RandiRange(0, i);
            (order[i], order[j]) = (order[j], order[i]);
        }
        var bugWorlds = new HashSet<int> { HomeStar };
        for (int i = 0; bugWorlds.Count < BugWorldCount; i++) bugWorlds.Add(order[i]);

        var home = Stars[HomeStar].Position;
        foreach (var star in Stars)
        {
            var wr = Rng.Create(seed, 2, star.Id);
            float dist = star.Position.DistanceTo(home);
            var w = new WorldInfo
            {
                Star = star.Id,
                Index = 0,
                Name = star.Name,
                Biome = (Biome)wr.RandiRange(0, 4),
                Faction = bugWorlds.Contains(star.Id) ? FactionId.Bugs : NonBug[wr.RandiRange(0, NonBug.Length - 1)],
                Threat = Mathf.Clamp(1 + (int)(dist / 130f) + wr.RandiRange(0, 1), 1, 5),
                Seed = Rng.Hash(seed, 3, star.Id, 0),
            };
            if (star.Id == HomeStar) { w.Biome = Biome.Ash; w.Threat = 2; }
            w.DefaultRelationship = w.Faction switch
            {
                FactionId.Bugs => Relationship.Hostile,
                _ => Relationship.Neutral,
            };
            star.Worlds.Add(w);
        }
        if (!Stars.Exists(s => World(s.Id).Faction == FactionId.Squirrels))
            foreach (var star in Stars)
                if (World(star.Id).Faction != FactionId.Bugs)
                {
                    World(star.Id).Faction = FactionId.Squirrels;
                    break;
                }
        EnemyShips = EnemyFleet.Generate(this);
    }

    public WorldInfo World(int id) => Stars[id].Worlds[0];

    public static Color FactionColor(FactionId f) => f switch
    {
        FactionId.Survivors => new Color(0.3f, 0.55f, 0.9f),
        FactionId.Mantari => new Color(0.55f, 0.4f, 0.95f),
        FactionId.Squirrels => new Color(1f, 0.4f, 0.05f),
        _ => new Color(0.6f, 0.4f, 0.2f),
    };

    public static Color BiomeColor(Biome b) => b switch
    {
        Biome.Ash => new Color(0.45f, 0.38f, 0.32f),
        Biome.Desert => new Color(0.85f, 0.65f, 0.38f),
        Biome.Ice => new Color(0.8f, 0.9f, 1f),
        Biome.Jungle => new Color(0.2f, 0.55f, 0.2f),
        _ => new Color(0.55f, 0.65f, 0.15f),
    };

    static string MakeName(RandomNumberGenerator rng, int min, int max)
    {
        int n = rng.RandiRange(min, max);
        var s = "";
        for (int i = 0; i < n; i++) s += Syl[rng.RandiRange(0, Syl.Length - 1)];
        if (s == "testes") s = "teslyn";
        return char.ToUpper(s[0]) + s.Substring(1);
    }

    public static string FactionName(FactionId f) => f switch
    {
        FactionId.Bugs => "Bug Hive",
        FactionId.Survivors => "Human Survivors",
        FactionId.Mantari => "Mantari Traders",
        FactionId.Squirrels => "Squirrels",
        _ => f.ToString(),
    };

    public static Relationship GetRelationship(WorldInfo w, WorldRecord rec)
    {
        if (w.Faction == FactionId.Bugs) return Relationship.Hostile;
        // Attacking a world's people turns that world hostile, even if the species is allied.
        if (rec != null && rec.Relationship == (int)Relationship.Hostile) return Relationship.Hostile;
        // Ally with a species once and every world of that species trusts you.
        if (Main.State != null && Main.State.AlliedFactions.Contains((int)w.Faction)) return Relationship.Allied;
        if (w.Faction == FactionId.Squirrels) return Relationship.Neutral;
        return rec != null && rec.Relationship >= 0 ? (Relationship)rec.Relationship : w.DefaultRelationship;
    }
}
