using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.StarMap;

public enum EnemyShipClass { Battleship, Gunship, Warship, FactoryShip, HabitationShip }

public class EnemyShipInfo
{
    public int Id, Star;
    public int EscortOf = -1;
    public EnemyShipClass Class;
    public Vector3 MapPosition;
    public int Rank => (int)Class + 1;
    public bool Boardable => Class >= EnemyShipClass.Warship;
    public float HullMultiplier => Class == EnemyShipClass.FactoryShip ? 20f : Class == EnemyShipClass.HabitationShip ? 40f : 1f;
    public int InteriorMultiplier => Class == EnemyShipClass.FactoryShip ? 2 : Class == EnemyShipClass.HabitationShip ? 5 : 1;
    public float Hull => 120f * Rank * HullMultiplier;
    public float Speed => (Boardable ? 24f : 36f) *
        (Class == EnemyShipClass.FactoryShip ? 0.5f : Class == EnemyShipClass.HabitationShip ? 0.25f : 1f);
    public float TurnSpeed => Mathf.Tau / (Boardable ? 1f : 5f);
    public int CrewCount => Rank * 2 * InteriorMultiplier;
    public float InteriorLength => (20 + Rank * 8) * InteriorMultiplier;
    public Vector3 CrewPosition(int index)
    {
        float progress = (index / 2) / (float)Mathf.Max(1, (CrewCount + 1) / 2 - 1);
        return new Vector3(index % 2 == 0 ? -3 : 3, 0.3f, -10 - progress * (InteriorLength - 24));
    }
    public float Length => 12f * Rank;
    public float Damage => 2f * Rank;
    public string Name => Class switch
    {
        EnemyShipClass.FactoryShip => "Factory ship",
        EnemyShipClass.HabitationShip => "Habitation ship",
        _ => Class.ToString(),
    };
}

public static class EnemyFleet
{
    public static List<EnemyShipInfo> Generate(Galaxy galaxy)
    {
        var worlds = new List<int>();
        foreach (var star in galaxy.Stars)
            if (galaxy.World(star.Id).Faction == FactionId.Bugs) worlds.Add(star.Id);
        var rng = Rng.Create(galaxy.Seed, 810);
        for (int i = worlds.Count - 1; i > 0; i--)
        {
            int j = rng.RandiRange(0, i);
            (worlds[i], worlds[j]) = (worlds[j], worlds[i]);
        }
        var ships = new List<EnemyShipInfo>();
        // Append four batches so the original 31 IDs still identify the same ship classes in saves.
        for (int batch = 0; batch < 5; batch++)
        {
            for (int rank = 0; rank < 5; rank++)
            {
                int count = 16 >> rank;
                for (int i = 0; i < count; i++)
                {
                    int star = worlds[ships.Count % worlds.Count];
                    float angle = batch * Mathf.Tau / 5f;
                    ships.Add(new EnemyShipInfo
                    {
                        Id = ships.Count, Star = star, Class = (EnemyShipClass)rank,
                        MapPosition = galaxy.Stars[star].Position +
                            new Vector3(Mathf.Cos(angle) * (24 + rank * 3), 18 + i % 3 * 5, Mathf.Sin(angle) * (24 + rank * 3)),
                    });
                }
            }
        }
        var battleships = ships.FindAll(s => s.Class == EnemyShipClass.Battleship);
        var gunships = ships.FindAll(s => s.Class == EnemyShipClass.Gunship);
        var warships = ships.FindAll(s => s.Class == EnemyShipClass.Warship);
        int battleIndex = 0, gunIndex = 0;
        for (int i = 0; i < warships.Count; i++)
        {
            var warship = warships[i];
            int reserve = (warships.Count - i - 1) * 3;
            int battles = rng.RandiRange(3, Mathf.Min(6, battleships.Count - battleIndex - reserve));
            int guns = rng.RandiRange(1, 2);
            for (int j = 0; j < battles; j++) AssignEscort(battleships[battleIndex++], warship);
            for (int j = 0; j < guns; j++) AssignEscort(gunships[gunIndex++], warship);
        }
        return ships;
    }

    static void AssignEscort(EnemyShipInfo escort, EnemyShipInfo leader)
    {
        escort.EscortOf = leader.Id;
        escort.Star = leader.Star;
    }
}
