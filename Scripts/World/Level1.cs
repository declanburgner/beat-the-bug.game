using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using Godot;
using ShipNode = BeatTheBug.Ship.Ship;

namespace BeatTheBug.World;

/// <summary>Opening level: fight through a ruined, bug-infested landscape to the ship and fly away.</summary>
public partial class Level1 : LevelBase
{
    static readonly float[] CheckpointZ = { 0f, -50f, -125f, -170f };
    const float ShipZ = -215f;
    ShipNode _ship;
    RandomNumberGenerator _rng;
    bool _leaving;

    public override void _Ready()
    {
        _rng = Rng.Create(S.Seed, 777);
        SetupEnvironment(new Color(0.25f, 0.12f, 0.1f), new Color(0.85f, 0.4f, 0.2f), new Color(0.2f, 0.15f, 0.1f),
            new Color(0.5f, 0.3f, 0.2f), 0.012f, new Color(1f, 0.6f, 0.4f), 0.9f, new Vector3(-18, 140, 0), 0.6f);
        CreateNav();
        BuildGround();
        BuildRuins();
        BakeNav();
        CreateHud();

        _ship = new ShipNode { Position = new Vector3(4, ShipNode.LegClearance, ShipZ), RotationDegrees = new Vector3(0, 90, 0) };
        AddChild(_ship);
        _ship.SetLegs(true, true);
        _ship.SetHatchEnabled(true);
        _ship.OnBoard = Leave;

        int cp = Mathf.Clamp(S.Level1Checkpoint, 0, CheckpointZ.Length - 1);
        SpawnPlayer(new Vector3(0, 1, CheckpointZ[cp] + 2), 0);
        Player.MakeCameraCurrent();
        Player.Weapons.EnsureMinimumAmmo();

        SpawnBugs(cp);
        SetupTriggers();
        Hud.SetObjective("Reach your ship at the far end of the ruins");
        if (cp == 0)
        {
            Hud.ShowCenter("THE ASHEN WORLD", 3f);
            Hud.ShowHint($"Move: WASD   Look: Mouse   Fire flamethrower: {InputSetup.Describe("fire")}   Interact: {InputSetup.Describe("interact")}", 8f);
        }
        else Hud.ShowMessage($"Checkpoint {cp} loaded", new Color(0.7f, 0.9f, 1f));
    }

    void BuildGround()
    {
        var ground = Mat.Color(new Color(0.22f, 0.18f, 0.15f), 1f);
        Mat.StaticBox(Nav, new Vector3(60, 1, 260), new Vector3(0, -0.5f, -105), ground);
        var wall = Mat.Color(new Color(0.18f, 0.15f, 0.13f), 1f);
        Mat.StaticBox(Nav, new Vector3(4, 14, 260), new Vector3(-30, 7, -105), wall);
        Mat.StaticBox(Nav, new Vector3(4, 14, 260), new Vector3(30, 7, -105), wall);
        Mat.StaticBox(Nav, new Vector3(60, 14, 4), new Vector3(0, 7, 22), wall);
        Mat.StaticBox(Nav, new Vector3(60, 14, 4), new Vector3(0, 7, -235), wall);
        Mat.StaticBox(Nav, new Vector3(20, 0.3f, 20), new Vector3(4, 0.15f, ShipZ), Mat.Color(new Color(0.3f, 0.3f, 0.32f), 0.6f, 0.4f));
    }

    void BuildRuins()
    {
        var concrete = Mat.Color(new Color(0.42f, 0.38f, 0.34f), 0.95f);
        var dark = Mat.Color(new Color(0.25f, 0.22f, 0.2f), 0.95f);
        var metal = Mat.Color(new Color(0.3f, 0.25f, 0.2f), 0.5f, 0.7f);
        for (float z = -10; z > -205; z -= 14)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * _rng.RandfRange(13, 24);
                float h = _rng.RandfRange(3, 11);
                var size = new Vector3(_rng.RandfRange(4, 8), h, _rng.RandfRange(4, 9));
                Mat.StaticBox(Nav, size, new Vector3(x, h / 2, z + _rng.RandfRange(-4, 4)), _rng.Randf() < 0.5f ? concrete : dark, new Vector3(0, _rng.RandfRange(-15, 15), _rng.RandfRange(-4, 4)));
            }
            if (_rng.Randf() < 0.8f)
            {
                var size = new Vector3(_rng.RandfRange(2, 7), _rng.RandfRange(0.8f, 1.6f), _rng.RandfRange(0.6f, 1.2f));
                Mat.StaticBox(Nav, size, new Vector3(_rng.RandfRange(-9, 9), size.Y / 2, z - 7), concrete, new Vector3(0, _rng.RandfRange(-40, 40), 0));
            }
            if (_rng.Randf() < 0.5f)
                Mat.StaticCylinder(Nav, 0.4f, _rng.RandfRange(4, 9), new Vector3(_rng.RandfRange(-11, 11), 2, z - 3), metal);
            if (_rng.Randf() < 0.6f)
            {
                var fire = new Node3D { Position = new Vector3(_rng.RandfRange(-10, 10), 0, z - _rng.RandfRange(0, 10)) };
                AddChild(fire);
                Fx.Fire(fire, Vector3.Zero, 0.6f);
                fire.AddChild(new OmniLight3D { LightColor = new Color(1f, 0.5f, 0.2f), LightEnergy = 2f, OmniRange = 8f, Position = Vector3.Up });
            }
        }
        var crashed = new Node3D { Position = new Vector3(-6, 1.5f, -95), RotationDegrees = new Vector3(15, 30, 25) };
        AddChild(crashed);
        Mat.Box(crashed, new Vector3(5, 2.5f, 12), Vector3.Zero, metal);
        Fx.Fire(crashed, new Vector3(0, 1.5f, 3), 1f, 40);
    }

    void SpawnBugs(int cp)
    {
        if (cp <= 0)
        {
            for (int i = 0; i < 4; i++) AddBug<Whimp>(new Vector3(_rng.RandfRange(-8, 8), 3, -25 - i * 4), 10);
        }
        if (cp <= 1)
        {
            AddBug<MidBug>(new Vector3(-4, 0.5f, -80), 6);
            for (int i = 0; i < 3; i++) AddBug<Whimp>(new Vector3(_rng.RandfRange(-10, 10), 4, -70 - i * 6), 10);
            AddBug<MidBug>(new Vector3(6, 0.5f, -110), 6);
        }
        if (cp <= 2)
        {
            AddBug<MidBug>(new Vector3(0, 0.5f, -150), 6);
            for (int i = 0; i < 4; i++) AddBug<Whimp>(new Vector3(_rng.RandfRange(-10, 10), 4, -140 - i * 5), 10);
        }
        var boss = AddBug<LargeBug>(new Vector3(0, 0.5f, -195), 5);
        boss.Died += _ =>
        {
            Hud.SetBoss(null);
            Hud.ShowMessage("The large bug is dead. Its molts crumble with it.", new Color(0.5f, 1f, 0.5f));
            Hud.SetObjective("Board your ship");
        };
        var bossZone = new TriggerZone { Position = new Vector3(0, 0, -172), Size = new Vector3(56, 10, 4) };
        bossZone.OnEnter = _ => { if (boss.IsAlive) { Hud.SetBoss(boss); Hud.ShowCenter("A LARGE BUG GUARDS YOUR SHIP", 3f); } };
        AddChild(bossZone);
    }

    void SetupTriggers()
    {
        for (int i = 1; i < CheckpointZ.Length; i++)
        {
            int idx = i;
            var t = new TriggerZone { Position = new Vector3(0, 0, CheckpointZ[i]), Size = new Vector3(56, 10, 3) };
            t.OnEnter = p =>
            {
                if (S.Level1Checkpoint >= idx) return;
                S.Level1Checkpoint = idx;
                p.SyncToState(S);
                S.Save();
                Hud.ShowMessage("Checkpoint reached", new Color(0.7f, 0.9f, 1f));
            };
            AddChild(t);
        }
        Hint(-20, "Whimps are weak. Burn them before they swarm you.");
        Hint(-65, "Mid bugs shed molts that obey only them. Kill the mid bug and its molts die too.");
        Hint(-120, $"Swap weapons: 1-4 or mouse wheel. Reload: {InputSetup.Describe("reload")}. Melee: {InputSetup.Describe("melee")}");

        if (!S.Weapons.Contains("pulse_rifle"))
        {
            var pick = new WeaponPickup { WeaponId = "pulse_rifle", Position = new Vector3(-4, 1.2f, -60) };
            pick.OnTaken = () => Hud.ShowHint("Pulse Rifle acquired. Collect more weapons on other worlds.", 5f);
            AddChild(pick);
        }
        AddCrate(new Vector3(8, 0, -45), "fuel");
        AddCrate(new Vector3(-8, 0, -100), "health");
        AddCrate(new Vector3(9, 0, -140), "cells");
        AddCrate(new Vector3(-9, 0, -165), "health");
    }

    void Hint(float z, string text)
    {
        var t = new TriggerZone { Position = new Vector3(0, 0, z), Size = new Vector3(56, 10, 3) };
        t.OnEnter = _ => Hud.ShowHint(text, 7f);
        AddChild(t);
    }

    void AddCrate(Vector3 pos, string contents) => AddChild(new SupplyCrate { Position = pos, Contents = contents });

    void Leave()
    {
        if (_leaving) return;
        _leaving = true;
        Player.SyncToState(S);
        Player.Visible = false;
        Player.ProcessMode = ProcessModeEnum.Disabled;
        Hud.Visible = false;
        _ship.TakeOff(() => Main.I.CompleteLevel1());
    }

    protected override (Vector3 Pos, float Yaw) RespawnPoint()
    {
        int cp = Mathf.Clamp(S.Level1Checkpoint, 0, CheckpointZ.Length - 1);
        return (new Vector3(0, 1, CheckpointZ[cp] + 2), 0);
    }
}
