using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.StarMap;
using BeatTheBug.Ship;
using Godot;
using ShipNode = BeatTheBug.Ship.Ship;

namespace BeatTheBug.World;

/// <summary>A generated world: land via the cockpit dive, explore, clear bug outposts, deal with the local faction, loot.</summary>
public partial class PlanetLevel : LevelBase
{
    public int StarId, WorldIndex;
    public bool StartLanded;

    WorldInfo _info;
    WorldRecord _rec;
    Terrain _terrain;
    ShipNode _ship;
    RandomNumberGenerator _rng;
    Settlement _settlement;
    EscortWing _wing;
    readonly List<BugOutpost> _outposts = new();
    readonly Vector2 _landingSite = new(0, 0);
    bool _leaving;

    public override void _Ready()
    {
        StarId = Mathf.Clamp(StarId, 0, Main.I.Galaxy.Stars.Count - 1);
        WorldIndex = 0;
        _info = Main.I.Galaxy.World(StarId);
        _rec = S.GetWorld(StarId, WorldIndex);
        _rng = Rng.Create(_info.Seed, 5);
        S.Location = "Planet";
        S.CurrentStar = StarId;
        S.CurrentWorld = WorldIndex;

        var (low, high, sky, horizon, fog) = Palette(_info.Biome);
        SetupEnvironment(sky, horizon, low, fog, 0.004f, new Color(1f, 0.95f, 0.85f), 1.1f, new Vector3(-40, _rng.RandfRange(0, 360), 0), 0.7f);

        CreateNav();
        _terrain = new Terrain { Seed = _info.Seed, Low = low, High = high, Amplitude = _info.Biome == Biome.Ice ? 12f : 7f };
        _terrain.Flats.Add((_landingSite, 14f));

        var outpostSpots = new List<Vector2>();
        int outpostCount = _info.Faction == FactionId.Bugs ? 3 : 1 + (_info.Threat >= 3 ? 1 : 0);
        for (int i = 0; i < outpostCount; i++) outpostSpots.Add(RandomSpot(50, 95));
        foreach (var o in outpostSpots) _terrain.Flats.Add((o, 10f));
        Vector2 settlementSpot = Vector2.Zero;
        bool hasSettlement = _info.Faction != FactionId.Bugs;
        if (hasSettlement)
        {
            settlementSpot = RandomSpot(35, 60);
            _terrain.Flats.Add((settlementSpot, 14f));
        }
        _terrain.Craters = _rec.Craters;
        _terrain.Generate();
        Nav.AddChild(_terrain);

        BuildProps(outpostSpots, settlementSpot, hasSettlement);
        BakeNav();

        for (int i = 0; i < outpostSpots.Count; i++) BuildOutpost(i, outpostSpots[i]);
        if (hasSettlement) BuildSettlement(settlementSpot);
        BuildLoot();
        if (_info.Faction == FactionId.Squirrels && !_rec.NutsCollected && !_rec.NutsReturned)
        {
            var outpost = _outposts[Rng.Create(_info.Seed, 901).RandiRange(0, _outposts.Count - 1)];
            var spot = _terrain.Ground(outpost.Center.X + 2f, outpost.Center.Z);
            AddChild(new NutCrate { Record = _rec, Position = spot, Collected = UpdateObjective });
        }

        _ship = new ShipNode();
        AddChild(_ship);
        _ship.OnBoard = Leave;
        _wing = new EscortWing { Target = _ship };
        AddChild(_wing);

        if (StartLanded) Landed(false);
        else
        {
            _ship.GlobalPosition = new Vector3(_landingSite.X, _terrain.HeightAt(_landingSite.X, _landingSite.Y) + 900f, _landingSite.Y);
            // Allied troops fly down in formation with the player.
            _wing.SetShips(EscortWing.SquadColors(S));
            AddChild(new LandingController { Ship = _ship, Terrain = _terrain, StartAltitude = 900f, OnLanded = Landed });
        }
    }

    Vector2 RandomSpot(float minR, float maxR)
    {
        float a = _rng.RandfRange(0, Mathf.Tau), r = _rng.RandfRange(minR, maxR);
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    static (Color low, Color high, Color sky, Color horizon, Color fog) Palette(Biome b) => b switch
    {
        Biome.Ash => (new(0.2f, 0.17f, 0.15f), new(0.4f, 0.35f, 0.3f), new(0.25f, 0.15f, 0.12f), new(0.7f, 0.4f, 0.25f), new(0.5f, 0.35f, 0.25f)),
        Biome.Desert => (new(0.6f, 0.45f, 0.25f), new(0.85f, 0.7f, 0.45f), new(0.3f, 0.5f, 0.8f), new(0.9f, 0.75f, 0.55f), new(0.85f, 0.7f, 0.5f)),
        Biome.Ice => (new(0.55f, 0.65f, 0.75f), new(0.92f, 0.95f, 1f), new(0.2f, 0.35f, 0.6f), new(0.75f, 0.85f, 0.95f), new(0.8f, 0.88f, 0.95f)),
        Biome.Jungle => (new(0.12f, 0.3f, 0.1f), new(0.3f, 0.5f, 0.2f), new(0.2f, 0.45f, 0.5f), new(0.6f, 0.8f, 0.6f), new(0.45f, 0.6f, 0.45f)),
        _ => (new(0.25f, 0.3f, 0.1f), new(0.5f, 0.55f, 0.15f), new(0.25f, 0.3f, 0.1f), new(0.6f, 0.7f, 0.2f), new(0.5f, 0.6f, 0.2f)),
    };

    bool NearAny(Vector2 p, List<Vector2> spots, float r)
    {
        foreach (var s in spots) if (s.DistanceTo(p) < r) return true;
        return false;
    }

    void BuildProps(List<Vector2> outposts, Vector2 settlement, bool hasSettlement)
    {
        var avoid = new List<Vector2>(outposts) { _landingSite };
        if (hasSettlement) avoid.Add(settlement);
        var rockMat = Mat.Color(_terrain.Low.Darkened(0.3f), 0.95f);
        var plantMat = Mat.Color(_info.Biome switch { Biome.Jungle => new Color(0.1f, 0.4f, 0.1f), Biome.Toxic => new Color(0.5f, 0.7f, 0.1f), Biome.Ice => new Color(0.7f, 0.85f, 1f), _ => new Color(0.3f, 0.25f, 0.2f) }, 0.8f);
        int count = _info.Biome == Biome.Jungle ? 160 : 90;
        for (int i = 0; i < count; i++)
        {
            var p = new Vector2(_rng.RandfRange(-100, 100), _rng.RandfRange(-100, 100));
            if (NearAny(p, avoid, 18f)) continue;
            float y = _terrain.HeightAt(p.X, p.Y);
            if (_rng.Randf() < 0.5f)
            {
                var size = new Vector3(_rng.RandfRange(1.5f, 5), _rng.RandfRange(1.5f, 6), _rng.RandfRange(1.5f, 5));
                Mat.StaticBox(Nav, size, new Vector3(p.X, y + size.Y * 0.35f, p.Y), rockMat, new Vector3(_rng.RandfRange(-15, 15), _rng.RandfRange(0, 360), _rng.RandfRange(-15, 15)));
            }
            else
            {
                float h = _rng.RandfRange(3, 9);
                Mat.StaticCylinder(Nav, _rng.RandfRange(0.2f, 0.5f), h, new Vector3(p.X, y + h / 2, p.Y), plantMat);
                if (_info.Biome is Biome.Jungle or Biome.Toxic) Mat.Sphere(this, _rng.RandfRange(1.2f, 2.5f), new Vector3(p.X, y + h, p.Y), plantMat);
            }
        }
    }

    void BuildOutpost(int id, Vector2 spot)
    {
        var center = _terrain.Ground(spot.X, spot.Y);
        var hive = Mat.Color(new Color(0.3f, 0.2f, 0.1f), 0.9f);
        var outpost = new BugOutpost { Id = id, Center = center };
        _outposts.Add(outpost);
        bool cleared = _rec.ClearedOutposts.Contains(id);
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5;
            var pos = center + new Vector3(Mathf.Cos(a) * 6, 0, Mathf.Sin(a) * 6);
            pos.Y = _terrain.HeightAt(pos.X, pos.Z);
            Mat.Cylinder(this, 0.5f, 1.6f, 5f, pos + Vector3.Up * 2.5f, hive);
            if (!cleared) Mat.Sphere(this, 0.4f, pos + Vector3.Up * 4.5f, Mat.Emissive(BugVisuals.EyeGreen, 2f));
        }
        if (cleared) { outpost.Cleared = true; return; }

        int threat = _info.Threat;
        int larges = threat >= 4 || (id == 0 && threat >= 3) ? 2 : 0;
        for (int i = 0; i < (threat >= 3 ? 2 : 1); i++)
        {
            var spawner = new BugSpawner
            {
                Tier = threat <= 2 ? SpawnerTier.Yellow : threat == 3 ? SpawnerTier.Green : SpawnerTier.Red,
                Position = _terrain.Ground(center.X + (i == 0 ? -3f : 3f), center.Z),
                PatrolRadius = 7f,
            };
            outpost.Register(spawner);
            AddChild(spawner);
        }
        for (int i = 0; i < larges; i++) outpost.Register(AddBug<LargeBug>(Around(center, 3) + Vector3.Up * 0.5f, 4));
        if (!_rec.DestroyedOutpostTurrets.Contains(id) && Rng.Create(_info.Seed, 1927, id).RandiRange(0, 1) == 0)
        {
            var turret = new CombatTurret { Hostile = true, Position = _terrain.Ground(center.X, center.Z - 5f) };
            outpost.Register(turret);
            turret.Destroyed += _ =>
            {
                if (!_rec.DestroyedOutpostTurrets.Contains(id)) _rec.DestroyedOutpostTurrets.Add(id);
                Main.I.SaveGame(false);
            };
            AddChild(turret);
        }
        outpost.OnCleared = o =>
        {
            if (!_rec.ClearedOutposts.Contains(o.Id)) _rec.ClearedOutposts.Add(o.Id);
            Hud?.ShowMessage("Bug outpost cleared!", new Color(0.5f, 1f, 0.5f));
            if (_rec.TaskAccepted && _settlement != null && AllCleared() && _settlement.Rel == Relationship.Neutral)
                Hud?.ShowHint("Return to the faction leader to report.", 6f);
            UpdateObjective();
        };
    }

    Vector3 Around(Vector3 c, float r)
    {
        var p = c + new Vector3(_rng.RandfRange(-r, r), 0, _rng.RandfRange(-r, r));
        p.Y = _terrain.HeightAt(p.X, p.Z);
        return p;
    }

    bool AllCleared()
    {
        foreach (var o in _outposts) if (!o.Cleared) return false;
        return true;
    }

    void BuildSettlement(Vector2 spot)
    {
        var center = _terrain.Ground(spot.X, spot.Y);
        _settlement = new Settlement { Faction = _info.Faction, Info = _info, Record = _rec, Center = center };
        var wall = Mat.Color(_info.Faction == FactionId.Mantari ? new Color(0.4f, 0.45f, 0.6f) : new Color(0.45f, 0.4f, 0.35f), 0.7f, 0.2f);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.Tau / 4 + 0.4f;
            var p = center + new Vector3(Mathf.Cos(a) * 9, 0, Mathf.Sin(a) * 9);
            p.Y = _terrain.HeightAt(p.X, p.Z);
            Mat.StaticBox(this, new Vector3(4, 3, 4), p + Vector3.Up * 1.4f, wall, new Vector3(0, Mathf.RadToDeg(-a), 0));
        }
        var beacon = new OmniLight3D { Position = center + Vector3.Up * 5, LightColor = new Color(0.5f, 0.8f, 1f), LightEnergy = 3f, OmniRange = 18f };
        AddChild(beacon);

        int members = 3 + _rng.RandiRange(0, 2);
        // Once this world's fighters have joined the player's squad, only the leader and a guard stay home.
        if (_rec.TroopsJoined) members = 1;
        for (int i = 0; i <= members; i++)
        {
            var npc = new FactionNpc { Settlement = _settlement, IsLeader = i == 0, Position = Around(center, i == 0 ? 1 : 5) + Vector3.Up * 0.3f };
            _settlement.Members.Add(npc);
            AddChild(npc);
        }
        _settlement.OnTalk = TalkToLeader;
        _settlement.OnChanged = UpdateObjective;
        _settlement.OnAllied = RecruitSettlement;
    }

    /// <summary>The world's remaining fighters join the player's squad (once per world).</summary>
    void RecruitSettlement()
    {
        if (_settlement == null || _rec.TroopsJoined) return;
        _rec.TroopsJoined = true;
        int n = 0;
        foreach (var m in _settlement.Members)
            if (!m.IsLeader && m.IsAlive) { m.IsTroop = true; n++; }
        S.AddTroops((int)_settlement.Faction, n);
        if (n > 0) Hud?.ShowMessage($"{n} {_settlement.Name} fighters join your squad", new Color(0.5f, 1f, 0.5f));
        UpdateObjective();
    }

    List<Vector3> SquadSpots(int count)
    {
        var spots = new List<Vector3>();
        var c = _ship.GlobalPosition;
        for (int i = 0; i < Mathf.Max(count, 1); i++)
        {
            float a = _ship.Rotation.Y + Mathf.Pi * 0.5f + (i - (count - 1) * 0.5f) * 0.45f;
            float r = 13f + (i % 2) * 4f;
            var p = new Vector3(c.X + Mathf.Sin(a) * r, 0, c.Z + Mathf.Cos(a) * r);
            p.Y = _terrain.HeightAt(p.X, p.Z);
            spots.Add(p);
        }
        return spots;
    }

    /// <summary>Spawn the player's travelling troops next to their parked escort fighters.</summary>
    void SpawnSquad(List<Vector3> spots)
    {
        int i = 0;
        foreach (var kv in S.Troops)
        {
            if (kv.Value <= 0) continue;
            var squad = new Settlement { Faction = (FactionId)kv.Key, Info = _info, Record = _rec, Center = _ship.GlobalPosition };
            for (int j = 0; j < kv.Value && i < EscortWing.MaxShips; j++, i++)
            {
                var npc = new FactionNpc { Settlement = squad, IsTroop = true, Position = spots[i % spots.Count] + new Vector3(1.5f, 0.3f, 0) };
                squad.Members.Add(npc);
                AddChild(npc);
            }
        }
    }

    void TalkToLeader(FactionNpc leader)
    {
        var st = _settlement;
        var options = new List<(string, System.Action)>();
        string text;
        if (st.Rel == Relationship.Allied)
        {
            text = "Friend of our people. Our fighters fly with you. What do you need?";
            options.Add(("Repair my ship", () => { S.ShipHull = S.ShipMaxHull; Hud.ShowMessage("Ship hull fully repaired", new Color(0.5f, 1f, 0.5f)); Dialogue.Close(); }));
            options.Add(("Resupply me", () => { Player.Weapons.RefillAll(); Player.Heal(100); Player.CurePoison(); Hud.ShowMessage("Ammo refilled, health restored", new Color(0.5f, 1f, 0.5f)); Dialogue.Close(); }));
        }
        else if (st.Faction == FactionId.Squirrels)
        {
            text = "these bug have stolen are nuts. help as get them back!";
            if (_rec.NutsCollected)
            {
                text = "You found our nuts! Bring them here and we'll fight beside you.";
                options.Add(("Return the nuts", () =>
                {
                    _rec.NutsCollected = false;
                    _rec.NutsReturned = true;
                    st.SetRelationship(Relationship.Allied, "stolen nuts returned");
                    Dialogue.Close();
                    Main.I.SaveGame(false);
                }));
            }
            else
                options.Add(("I'll find your nuts", () =>
                {
                    _rec.TaskAccepted = true;
                    Hud.ShowMessage("Find the pile of nuts in a bug outpost, then bring them back.");
                    UpdateObjective();
                    Dialogue.Close();
                    Main.I.SaveGame(false);
                }));
        }
        else if (_rec.TaskAccepted && AllCleared())
        {
            text = "You did it. The hive is broken. We stand with you now.";
            options.Add(("Glad to help", () => { st.SetRelationship(Relationship.Allied, "outposts cleared"); Dialogue.Close(); }));
        }
        else if (_rec.TaskAccepted)
        {
            int left = 0;
            foreach (var o in _outposts) if (!o.Cleared) left++;
            text = $"There are still {left} bug outpost(s) out there. Burn them out and we will call you an ally.";
        }
        else
        {
            text = st.Faction == FactionId.Mantari
                ? "Traveler. The bug hives choke our trade routes. Destroy their outposts here and the Mantari will remember."
                : "You're not one of them, are you? The bugs have us pinned. Clear their outposts and we'll fight beside you.";
            if (_outposts.Count == 0 || AllCleared())
            {
                text = "You've already cleared the bugs around here? Then you are a friend to us.";
                options.Add(("Accept alliance", () => { _rec.TaskAccepted = true; st.SetRelationship(Relationship.Allied, "outposts cleared"); Dialogue.Close(); }));
            }
            else options.Add(("I'll clear the outposts", () => { _rec.TaskAccepted = true; Hud.ShowMessage("Task accepted: clear all bug outposts", Colors.Yellow); UpdateObjective(); Dialogue.Close(); }));
        }
        options.Add(("Leave", () => Dialogue.Close()));
        Dialogue.Show($"{st.Name} Leader", text, options);
    }

    void BuildLoot()
    {
        foreach (var outpost in _outposts)
        {
            if (_rec.LootedOutpostSupplies.Contains(outpost.Id)) continue;
            var crate = new SupplyCrate
            {
                Id = outpost.Id, Contents = "supplies", Scale = Vector3.One * 2f,
                Position = _terrain.Ground(outpost.Center.X, outpost.Center.Z + 3f),
            };
            crate.OnLooted = c => { _rec.LootedOutpostSupplies.Add(c.Id); Main.I.SaveGame(false); };
            AddChild(crate);
        }

        // Weapon cache: worlds may hold a weapon the player hasn't collected yet.
        var missing = new List<string>();
        foreach (var id in Data.Database.AllWeapons) if (!S.Weapons.Contains(id)) missing.Add(id);
        if (missing.Count > 0 && (_rng.Randf() < 0.6f || StarId != Main.I.Galaxy.HomeStar))
        {
            var spot = _outposts.Count > 0 ? new Vector2(_outposts[0].Center.X + 3, _outposts[0].Center.Z + 3) : RandomSpot(30, 70);
            var pick = new WeaponPickup { WeaponId = missing[_rng.RandiRange(0, missing.Count - 1)], Position = _terrain.Ground(spot.X, spot.Y) + Vector3.Up * 1.2f };
            AddChild(pick);
        }
    }

    void Landed(bool crashed)
    {
        var ground = _terrain.HeightAt(_landingSite.X, _landingSite.Y);
        if (StartLanded)
        {
            _ship.GlobalPosition = new Vector3(_landingSite.X, ground + ShipNode.LegClearance, _landingSite.Y);
            _ship.SetLegs(true, true);
        }
        _rec.Visited = true;
        CreateHud();
        var sp = _ship.GlobalPosition + _ship.GlobalBasis.X * -5f;
        sp.Y = _terrain.HeightAt(sp.X, sp.Z) + 1f;
        SpawnPlayer(sp, _ship.Rotation.Y);
        Player.MakeCameraCurrent();
        Player.Weapons.EnsureMinimumAmmo();
        _ship.SetHatchEnabled(true);
        Hud.ShowCenter(_info.Name.ToUpper(), 3f);
        if (crashed) Hud.ShowMessage("Crash landing! Hull damaged. Deploy legs next time.", new Color(1f, 0.5f, 0.3f));

        // Escorts set down around the ship and the troops climb out.
        var colors = EscortWing.SquadColors(S);
        var spots = SquadSpots(colors.Count);
        if (StartLanded) _wing.SetShips(colors);
        _wing.LandAt(spots, StartLanded ? 0.05f : 2.5f, () => SpawnSquad(spots));
        if (colors.Count > 0) Hud.ShowMessage($"Your squad of {S.TotalTroops} is landing with you", new Color(0.6f, 0.9f, 1f));

        // A species you've allied with elsewhere trusts you on sight.
        if (_settlement != null && _settlement.Rel == Relationship.Allied && !_rec.TroopsJoined)
        {
            Hud.ShowMessage($"The {_settlement.Name} know you as an ally. They trust you and will follow you.", new Color(0.5f, 1f, 0.5f));
            RecruitSettlement();
        }
        UpdateObjective();
        Player.SyncToState(S);
        S.Save();
    }

    void UpdateObjective()
    {
        if (Hud == null) return;
        int left = 0;
        foreach (var o in _outposts) if (!o.Cleared) left++;
        string obj = left > 0 ? $"Bug outposts remaining: {left}" : "Area clear";
        if (_settlement != null)
        {
            obj += $"\n{_settlement.Name}: {_settlement.Rel}";
            if (_settlement.Rel == Relationship.Neutral && !_rec.TaskAccepted) obj += " (find their leader)";
            if (_settlement.Faction == FactionId.Squirrels && _settlement.Rel != Relationship.Allied)
                obj += _rec.NutsCollected ? "\nReturn the stolen nuts to the squirrel leader."
                    : "\nFind the stolen nuts in a bug outpost.";
        }
        obj += $"\nSquad: {S.TotalTroops} allied troops";
        obj += "\nReturn to your ship to leave";
        Hud.SetObjective(obj);
    }

    void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        Player.SyncToState(S);
        Player.Visible = false;
        Player.ProcessMode = ProcessModeEnum.Disabled;
        Hud.Visible = false;
        // Troops board their fighters and fly off with the player.
        foreach (var n in GetTree().GetNodesInGroup("npcs"))
            if (n is FactionNpc { IsTroop: true } t) t.QueueFree();
        _wing.SetShips(EscortWing.SquadColors(S));
        _wing.Follow(_ship);
        _ship.TakeOff(() => Main.I.ShowStarMap());
    }

    protected override (Vector3 Pos, float Yaw) RespawnPoint()
    {
        var sp = _ship.GlobalPosition + _ship.GlobalBasis.X * -5f;
        sp.Y = _terrain.HeightAt(sp.X, sp.Z) + 1f;
        return (sp, _ship.Rotation.Y);
    }
}
