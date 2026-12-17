using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.World;

public partial class BoardingLevel : LevelBase
{
    public int ShipId;
    readonly List<BugBase> _crew = new();
    bool _leaving;

    public override void _Ready()
    {
        var info = Main.I.Galaxy.EnemyShips[ShipId];
        SetupEnvironment(new Color(0.01f, 0.01f, 0.02f), new Color(0.02f, 0.02f, 0.03f),
            Colors.Black, Colors.Black, 0, Colors.White, 0.7f, new Vector3(-60, 30, 0), 0.7f);
        CreateNav();
        float length = info.InteriorLength;
        var metal = Mat.Color(new Color(0.22f, 0.25f, 0.28f), 0.65f, 0.5f);
        Mat.StaticBox(Nav, new Vector3(20, 1, length), new Vector3(0, -0.5f, -length / 2 + 5), metal);
        foreach (float x in new[] { -10f, 10f })
            Mat.StaticBox(Nav, new Vector3(1, 7, length), new Vector3(x, 3, -length / 2 + 5), metal);
        Mat.StaticBox(Nav, new Vector3(20, 7, 1), new Vector3(0, 3, 5), metal);
        Mat.StaticBox(Nav, new Vector3(20, 7, 1), new Vector3(0, 3, -length + 5), metal);
        Mat.StaticBox(Nav, new Vector3(20, 1, length), new Vector3(0, 7, -length / 2 + 5), metal);
        int bays = info.Rank * info.InteriorMultiplier;
        for (int i = 0; i < bays; i++)
        {
            float z = -12 - i * (length - 24) / Mathf.Max(1, bays - 1);
            Mat.StaticBox(Nav, new Vector3(3, 2, 3), new Vector3(i % 2 == 0 ? -5 : 5, 1, z), metal);
            AddChild(new OmniLight3D { Position = new Vector3(0, 5, z), LightColor = new Color(0.6f, 0.9f, 0.5f), LightEnergy = 2f, OmniRange = 16 });
        }
        BakeNav();
        CreateHud();
        SpawnPlayer(new Vector3(0, 0.1f, 1), 0);
        if (!S.DefeatedShipCrew.TryGetValue(ShipId, out var defeated))
            S.DefeatedShipCrew[ShipId] = defeated = new List<int>();
        int count = info.CrewCount;
        for (int i = 0; i < count - 1; i += BugSpawner.LivingLimit)
        {
            int start = i, end = Mathf.Min(i + BugSpawner.LivingLimit, count - 1);
            int first = start;
            while (first < end && defeated.Contains(first)) first++;
            if (first == end) continue;
            var spawner = new BugSpawner
            {
                Tier = info.Class == EnemyShipClass.HabitationShip ? SpawnerTier.Red
                    : info.Class == EnemyShipClass.FactoryShip ? SpawnerTier.Green : SpawnerTier.Yellow,
                Position = info.CrewPosition(first), PatrolRadius = 3f,
            };
            RegisterCrew(spawner);
            spawner.Died += _ =>
            {
                for (int id = start; id < end; id++)
                    if (!defeated.Contains(id)) defeated.Add(id);
            };
            AddChild(spawner);
        }
        if (!defeated.Contains(count - 1))
        {
            var boss = AddBug<LargeBug>(info.CrewPosition(count - 1), 3);
            RegisterCrew(boss);
            boss.Died += _ => defeated.Add(count - 1);
        }
        AddChild(new ShipTerminal
        {
            Position = new Vector3(0, 0.9f, -length + 8), Prompt = "Destabilize reactor",
            Activated = Destabilize,
        });
        AddChild(new ShipTerminal
        {
            Position = new Vector3(4, 0.9f, 2), Prompt = "Teleport back to your ship",
            Activated = ReturnToShip,
        });
        Hud.ShowCenter($"BOARDING: {info.Name.ToUpper()}", 3);
        UpdateObjective();
    }

    void RegisterCrew(BugBase bug)
    {
        _crew.Add(bug);
        if (bug is BugSpawner spawner) spawner.Spawned += RegisterCrew;
        bug.Died += b =>
        {
            _crew.Remove(b);
            UpdateObjective();
        };
        UpdateObjective();
    }

    void UpdateObjective()
    {
        int remaining = 0;
        foreach (var bug in _crew) if (bug.IsAlive) remaining++;
        Hud.SetObjective($"Crew and spawners remaining: {remaining}\nDestroy the spawners and crew, then destabilize the reactor.\nThe entry terminal teleports you back to your ship.");
    }

    void Destabilize()
    {
        if (_leaving) return;
        foreach (var bug in _crew)
            if (bug.IsAlive)
            {
                Hud.ShowMessage("Destroy the ship's spawners and remaining crew first.", Colors.Yellow);
                return;
            }
        _leaving = true;
        S.DestroyedEnemyShips.Add(ShipId);
        S.EnemyShipHull[ShipId] = 0;
        Player.InputEnabled = false;
        Hud.ShowCenter("REACTOR DESTABILIZED - EMERGENCY TELEPORT", 2);
        Sfx.Play2D(this, "alarm", -6);
        GetTree().CreateTimer(2, false).Timeout += () =>
        {
            if (IsInstanceValid(this) && IsInsideTree()) Main.I.EnterSpaceBattle(ShipId);
        };
    }

    void ReturnToShip()
    {
        if (_leaving) return;
        _leaving = true;
        Main.I.EnterSpaceBattle(ShipId);
    }

    protected override (Vector3 Pos, float Yaw) RespawnPoint() => (new Vector3(0, 0.1f, 1), 0);
}
