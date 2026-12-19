using System;
using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.World;

/// <summary>A hive encounter. Cleared when its spawners and all remaining bugs are dead.</summary>
public class BugOutpost
{
    public int Id;
    public Vector3 Center;
    public bool Cleared;
    public Action<BugOutpost> OnCleared;
    readonly List<BugBase> _bugs = new();
    readonly List<CombatTurret> _turrets = new();

    public int Remaining => _bugs.Count + _turrets.Count;

    void CheckCleared()
    {
        if (Remaining != 0 || Cleared) return;
        Cleared = true;
        OnCleared?.Invoke(this);
    }

    public void Register(CombatTurret turret)
    {
        _turrets.Add(turret);
        turret.Destroyed += t => { _turrets.Remove(t); CheckCleared(); };
    }

    public void Register(BugBase b)
    {
        _bugs.Add(b);
        if (b is BugSpawner spawner) spawner.Spawned += Register;
        b.Died += x =>
        {
            _bugs.Remove(x);
            CheckCleared();
        };
    }
}

/// <summary>A non-bug faction living on a world. Relationship is persisted in the WorldRecord.</summary>
public class Settlement
{
    public FactionId Faction;
    public WorldInfo Info;
    public WorldRecord Record;
    public Vector3 Center;
    public readonly List<FactionNpc> Members = new();
    public Action<FactionNpc> OnTalk;
    public Action OnChanged;
    public Action OnAllied;
    public bool FightersFollowing;

    public Relationship Rel => Galaxy.GetRelationship(Info, Record);
    public string Name => Galaxy.FactionName(Faction);

    public void SetRelationship(Relationship r, string reason)
    {
        if (Rel == r) return;
        Record.Relationship = (int)r;
        if (r == Relationship.Allied && Main.State != null && !Main.State.AlliedFactions.Contains((int)Faction))
            Main.State.AlliedFactions.Add((int)Faction);
        if (r == Relationship.Hostile) FightersFollowing = false;
        var color = r switch { Relationship.Allied => new Color(0.4f, 1f, 0.4f), Relationship.Hostile => new Color(1f, 0.4f, 0.3f), _ => Colors.Yellow };
        PlayerHud.Current?.ShowMessage($"{Name} are now {r.ToString().ToUpper()}{(reason != null ? $" ({reason})" : "")}", color);
        if (r == Relationship.Allied) OnAllied?.Invoke();
        OnChanged?.Invoke();
    }
}
