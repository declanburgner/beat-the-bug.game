using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.Ship;
using BeatTheBug.UI;
using Godot;
using ShipNode = BeatTheBug.Ship.Ship;

namespace BeatTheBug.World;

public partial class SpaceBattleLevel : Node3D, ILevel
{
    public int ShipId;
    ShipNode _ship;
    readonly List<EnemyShip> _enemies = new();
    Label _status;
    float _pitch;
    bool _leaving;

    public override void _Ready()
    {
        var s = Main.State;
        var selected = Main.I.Galaxy.EnemyShips[ShipId];
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(0.005f, 0.008f, 0.025f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.55f, 0.6f, 0.8f), AmbientLightEnergy = 0.8f,
            },
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 25, 0), LightEnergy = 1.5f });
        var rng = Rng.Create(s.Seed, 811, selected.Star);
        var stars = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 4, Rings = 2 },
            InstanceCount = 400,
        };
        for (int i = 0; i < stars.InstanceCount; i++)
            stars.SetInstanceTransform(i, new Transform3D(Basis.Identity,
                new Vector3(rng.Randfn(), rng.Randfn(), rng.Randfn()).Normalized() * 1800f));
        AddChild(new MultiMeshInstance3D { Multimesh = stars, MaterialOverride = Mat.Emissive(Colors.White, 1f) });
        _ship = new ShipNode { Position = new Vector3(0, 0, 140) };
        AddChild(_ship);
        _ship.SetHatchEnabled(false);
        _ship.CockpitCamera.MakeCurrent();
        _ship.SetThrust(true);
        var fleet = Main.I.Galaxy.EnemyShips.FindAll(info => info.Star == selected.Star && !s.DestroyedEnemyShips.Contains(info.Id));
        fleet.Sort((a, b) => a.EscortOf.CompareTo(b.EscortOf));
        var spawned = new Dictionary<int, EnemyShip>();
        var escortSlots = new Dictionary<int, int>();
        int anchor = selected.EscortOf >= 0 ? selected.EscortOf : ShipId;
        int patrolSlot = 0;
        foreach (var info in fleet)
        {
            spawned.TryGetValue(info.EscortOf, out var leader);
            var offset = Vector3.Zero;
            Vector3 position;
            if (leader != null)
            {
                escortSlots.TryGetValue(info.EscortOf, out int slot);
                escortSlots[info.EscortOf] = slot + 1;
                int row = slot / 2 + 1;
                offset = new Vector3((slot % 2 == 0 ? -1 : 1) * row * 45, 0, row * 40);
                position = leader.GlobalPosition + offset;
            }
            else
            {
                float angle = patrolSlot++ * Mathf.Tau / Mathf.Max(1, fleet.Count);
                position = info.Id == anchor ? Vector3.Zero : new Vector3(Mathf.Cos(angle) * 230, 0, Mathf.Sin(angle) * 230 - 180);
            }
            var enemy = new EnemyShip
            {
                Info = info, Target = _ship, FormationLeader = leader, FormationOffset = offset,
                Position = position,
                Rotation = new Vector3(0, Mathf.Pi, 0),
            };
            AddChild(enemy);
            _enemies.Add(enemy);
            spawned.Add(info.Id, enemy);
        }
        var wing = new EscortWing { Target = _ship, CombatEnemies = _enemies };
        AddChild(wing);
        wing.SetShips(EscortWing.SquadColors(s));
        var canvas = new CanvasLayer();
        AddChild(canvas);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        canvas.AddChild(root);
        _status = Ui.Label("", 20, new Color(0.6f, 1f, 0.7f));
        Ui.Place(_status, root, 0f, 0f, new Vector2(30, 40), new Vector2(1100, 200));
        var cross = Ui.Label("[ + ]", 26);
        Ui.Place(cross, root, 0.5f, 0.5f, new Vector2(-35, -20), new Vector2(100, 40));
    }

    EnemyShip BoardingTarget()
    {
        EnemyShip nearest = null;
        float range = 90f;
        foreach (var enemy in _enemies)
        {
            if (!Damage.IsAliveTarget(enemy) || !enemy.Info.Boardable) continue;
            float distance = enemy.GlobalPosition.DistanceTo(_ship.GlobalPosition);
            if (distance < range) { range = distance; nearest = enemy; }
        }
        return nearest;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_leaving || Main.I.InDialogue || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (e is InputEventMouseMotion motion)
        {
            _ship.RotateY(-motion.Relative.X * Settings.MouseSensitivity);
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * Settings.MouseSensitivity, -1.4f, 1.4f);
            _ship.Rotation = new Vector3(_pitch, _ship.Rotation.Y, 0);
        }
        if (e.IsActionPressed("reload"))
        {
            _leaving = true;
            Main.I.ShowStarMap();
        }
        else if (e.IsActionPressed("interact") && BoardingTarget() is EnemyShip target)
        {
            _leaving = true;
            Main.I.BoardEnemyShip(target.Info.Id);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_leaving) return;
        float dt = (float)delta;
        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        float up = Input.GetActionStrength("jump") - Input.GetActionStrength("crouch");
        var movement = new Vector3(input.X, up, input.Y).LimitLength();
        _ship.Velocity = _ship.GlobalBasis * movement * (Input.IsActionPressed("sprint") ? 65f : 30f);
        var position = _ship.GlobalPosition + _ship.Velocity * dt;
        foreach (var enemy in _enemies)
        {
            if (!Damage.IsAliveTarget(enemy)) continue;
            var offset = position - enemy.GlobalPosition;
            float clearance = enemy.Info.Length * 0.65f + 8f;
            if (offset.Length() < clearance)
                position = enemy.GlobalPosition + (offset.LengthSquared() > 0.01f ? offset.Normalized() : Vector3.Back) * clearance;
        }
        _ship.GlobalPosition = position.LimitLength(700f);
        _ship.UpdateTurret(dt, Input.IsActionPressed("fire"), -_ship.CockpitCamera.GlobalBasis.Z);
        string enemies = "";
        foreach (var enemy in _enemies)
            if (Damage.IsAliveTarget(enemy))
                enemies += $"\n{enemy.Info.Name}: hull {enemy.Health:0}/{enemy.Info.Hull:0}, range {_ship.GlobalPosition.DistanceTo(enemy.GlobalPosition):0} m";
        var boardingTarget = BoardingTarget();
        string objective = enemies.Length == 0 ? "Battle cleared. Reload (R) to return to the map."
            : boardingTarget != null ? $"Interact (E): board {boardingTarget.Info.Name}"
            : "Approach within 90 m to board a war, factory or habitation ship.";
        _status.Text = $"SPACE BATTLE | Hull {Main.State.ShipHull:0}/{Main.State.ShipMaxHull:0} | Turret {_ship.TurretHeat * 100:0}%{(_ship.TurretOverheated ? " OVERHEATED" : "")}\n" +
            "Mouse: steer | WASD: fly | Space/Ctrl: rise/dive | Shift: boost | Fire: turret | R: return to map\n" +
            objective + enemies;
    }

    public void SyncToState() { }
    public void OnPlayerDied() => Main.I.GameOver("Your ship was destroyed.");
}
