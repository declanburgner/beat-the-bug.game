using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.StarMap;

public enum Biome { Ash, Desert, Ice, Jungle, Toxic }
public enum FactionId { Bugs, Survivors, Mantari, Scavengers }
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
    public Vector2 Position;
    public Color Color;
    public float Size;
    public List<WorldInfo> Worlds = new();
}

/// <summary>Deterministic galaxy generated from a single seed.</summary>
public class Galaxy
{
    public const int StarCount = 60;
    public const float Width = 2600f, Height = 1700f;
    public readonly ulong Seed;
    public readonly List<StarSystem> Stars = new();
    public int HomeStar => 0;

    static readonly string[] Syl = { "ka", "ro", "vex", "tor", "al", "zu", "mir", "eth", "nor", "qua", "sel", "dra", "on", "ix", "bel", "ka", "um", "rah", "tes", "lyn", "gor", "phi", "ste", "xi" };
    static readonly Color[] StarColors = { new(1f, 0.95f, 0.8f), new(1f, 0.7f, 0.4f), new(0.7f, 0.8f, 1f), new(1f, 0.5f, 0.4f), new(1f, 1f, 0.6f) };

    public Galaxy(ulong seed)
    {
        Seed = seed;
        var rng = Rng.Create(seed, 1);
        int attempts = 0;
        while (Stars.Count < StarCount && attempts++ < 5000)
        {
            var p = new Vector2(rng.RandfRange(80, Width - 80), rng.RandfRange(80, Height - 80));
            bool ok = true;
            foreach (var s in Stars) if (s.Position.DistanceTo(p) < 120f) { ok = false; break; }
            if (!ok) continue;
            var star = new StarSystem
            {
                Id = Stars.Count,
                Name = MakeName(rng, 2, 3),
                Position = p,
                Color = StarColors[rng.RandiRange(0, StarColors.Length - 1)],
                Size = rng.RandfRange(4f, 9f),
            };
            Stars.Add(star);
        }

        var home = Stars[HomeStar].Position;
        foreach (var star in Stars)
        {
            var wr = Rng.Create(seed, 2, star.Id);
            int count = star.Id == HomeStar ? 2 : wr.RandiRange(1, 3);
            float dist = star.Position.DistanceTo(home);
            for (int i = 0; i < count; i++)
            {
                var w = new WorldInfo
                {
                    Star = star.Id,
                    Index = i,
                    Name = $"{star.Name} {Roman(i + 1)}",
                    Biome = (Biome)wr.RandiRange(0, 4),
                    Faction = (FactionId)wr.RandiRange(0, 3),
                    Threat = Mathf.Clamp(1 + (int)(dist / 550f) + wr.RandiRange(0, 1), 1, 5),
                    Seed = Rng.Hash(seed, 3, star.Id, i),
                };
                if (star.Id == HomeStar && i == 0) { w.Biome = Biome.Ash; w.Faction = FactionId.Bugs; w.Threat = 2; }
                w.DefaultRelationship = w.Faction switch
                {
                    FactionId.Bugs => Relationship.Hostile,
                    FactionId.Scavengers => Relationship.Hostile,
                    _ => Relationship.Neutral,
                };
                star.Worlds.Add(w);
            }
        }
    }

    static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => n.ToString() };

    static string MakeName(RandomNumberGenerator rng, int min, int max)
    {
        int n = rng.RandiRange(min, max);
        var s = "";
        for (int i = 0; i < n; i++) s += Syl[rng.RandiRange(0, Syl.Length - 1)];
        return char.ToUpper(s[0]) + s.Substring(1);
    }

    public static string FactionName(FactionId f) => f switch
    {
        FactionId.Bugs => "Bug Hive",
        FactionId.Survivors => "Human Survivors",
        FactionId.Mantari => "Mantari Traders",
        FactionId.Scavengers => "Scavenger Clans",
        _ => f.ToString(),
    };

    public static Relationship GetRelationship(WorldInfo w, WorldRecord rec)
    {
        if (w.Faction == FactionId.Bugs) return Relationship.Hostile;
        return rec != null && rec.Relationship >= 0 ? (Relationship)rec.Relationship : w.DefaultRelationship;
    }
}
