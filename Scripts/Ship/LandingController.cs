using System;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.World;
using Godot;

namespace BeatTheBug.Ship;

/// <summary>
/// Atmospheric entry and cockpit-first descent. The player steers, fires the turret,
/// and must deploy landing legs before touchdown or the ship crash-lands.
/// </summary>
public partial class LandingController : Node
{
    public Ship Ship;
    public Terrain Terrain;
    public Action<bool> OnLanded;
    public float StartAltitude = 900f;

    const float DivePitch = -75f;
    float _yaw, _pitch, _descent = 80f, _bugScanT, _shake;
    Vector3 _steer;
    bool _done;
    CockpitHud _hud;
    AudioStreamPlayer _rumble, _alarm;

    public override void _Ready()
    {
        _hud = new CockpitHud();
        AddChild(_hud);
        Ship.CockpitCamera.MakeCurrent();
        Ship.RotationDegrees = new Vector3(DivePitch, 0, 0);
        Ship.SetLegs(false, true);
        Ship.SetHatchEnabled(false);
        Ship.SetThrust(true);
        Ship.AddToGroup("bug_targets");
        _rumble = new AudioStreamPlayer { Stream = Sfx.Get("rumble"), VolumeDb = 0f };
        AddChild(_rumble);
        _rumble.Play();
        _alarm = new AudioStreamPlayer { Stream = Sfx.Get("alarm"), VolumeDb = -8f };
        AddChild(_alarm);
        _hud.ShowPhase("ATMOSPHERIC ENTRY", 4f);
        _hud.SetHint($"Steer: WASD   Aim turret: Mouse   Fire: {InputSetup.Describe("fire")}   Air brake: {InputSetup.Describe("sprint")}   Deploy legs: {InputSetup.Describe("deploy_legs")}");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_done || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (e is InputEventMouseMotion mm)
        {
            _yaw = Mathf.Clamp(_yaw - mm.Relative.X * Settings.MouseSensitivity, -1.1f, 1.1f);
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * Settings.MouseSensitivity, -0.8f, 0.8f);
        }
        if (e.IsActionPressed("deploy_legs") && !Ship.LegsDeployed)
        {
            Ship.SetLegs(true, false);
            _hud.ShowPhase("LANDING LEGS DEPLOYED", 2f);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_done) return;
        float dt = (float)delta;
        var pos = Ship.GlobalPosition;
        float ground = Terrain.HeightAt(pos.X, pos.Z);
        float alt = pos.Y - ground;

        float targetDescent;
        if (Ship.LegsDeployed) targetDescent = Mathf.Clamp(alt * 0.5f, 4f, 25f);
        else if (alt > 400f) targetDescent = 85f;
        else targetDescent = Input.IsActionPressed("sprint") ? 18f : 38f;
        _descent = Mathf.MoveToward(_descent, targetDescent, 30f * dt);

        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        float steerSpeed = Ship.LegsDeployed ? 8f : 24f;
        _steer = _steer.Lerp(new Vector3(input.X, 0, input.Y) * steerSpeed, dt * 2f);
        Ship.Velocity = _steer + Vector3.Down * _descent;
        pos += Ship.Velocity * dt;
        float lim = Terrain.HalfSize - 15f;
        pos.X = Mathf.Clamp(pos.X, -lim, lim);
        pos.Z = Mathf.Clamp(pos.Z, -lim, lim);
        Ship.GlobalPosition = pos;

        float pitchTarget = Ship.LegsDeployed ? 0f : DivePitch + 8f * input.Y;
        var rot = Ship.RotationDegrees;
        Ship.RotationDegrees = new Vector3(Mathf.Lerp(rot.X, pitchTarget, dt * 1.5f), 0, Mathf.Lerp(rot.Z, -input.X * 15f, dt * 3f));

        float reentry = Mathf.Clamp((alt - 380f) / 300f, 0f, 1f);
        Ship.SetReentry(reentry);
        _shake = Mathf.Max(reentry * 0.25f, _shake - dt);
        var shake = new Vector3(GD.Randf() - 0.5f, GD.Randf() - 0.5f, 0) * _shake;
        Ship.CameraPivot.Rotation = new Vector3(_pitch, _yaw, 0);
        Ship.CockpitCamera.Position = shake;
        _rumble.VolumeDb = Mathf.Lerp(-14f, 2f, Mathf.Max(reentry, _descent / 85f));

        bool firing = Input.IsActionPressed("fire");
        Ship.UpdateTurret(dt, firing, -Ship.CockpitCamera.GlobalBasis.Z, true);

        bool warn = !Ship.LegsDeployed && alt < 150f;
        if (warn && !_alarm.Playing) _alarm.Play();
        if (!warn && _alarm.Playing) _alarm.Stop();

        EngageBugs(dt);
        _hud.UpdateValues(alt, _descent, Main.State.ShipHull, Main.State.ShipMaxHull, Ship.TurretHeat, Ship.TurretOverheated, Ship.LegsDeployed, Ship.LegProgress, reentry, warn);

        ground = Terrain.HeightAt(pos.X, pos.Z);
        if (pos.Y - ground <= Ship.LegClearance) Touchdown(ground);
    }

    void EngageBugs(float dt)
    {
        _bugScanT -= dt;
        if (_bugScanT > 0) return;
        _bugScanT = 0.5f;
        foreach (var n in GetTree().GetNodesInGroup("bugs"))
        {
            if (n is not BugBase b || !b.IsAlive) continue;
            if (b is not Whimp && b is not LargeBug) continue;
            if (b.GlobalPosition.DistanceTo(Ship.GlobalPosition) < 170f) b.ForcedTarget = Ship;
        }
    }

    void Touchdown(float ground)
    {
        _done = true;
        _rumble.Stop();
        _alarm.Stop();
        Ship.SetReentry(0);
        Ship.SetThrust(false);
        Ship.Velocity = Vector3.Zero;
        Ship.RemoveFromGroup("bug_targets");
        foreach (var n in GetTree().GetNodesInGroup("bugs"))
            if (n is BugBase b) b.ForcedTarget = null;

        bool crashed = !Ship.LegsDeployed || Ship.LegProgress < 0.95f;
        var p = Ship.GlobalPosition;
        if (crashed)
        {
            Ship.GlobalPosition = new Vector3(p.X, ground + 1.0f, p.Z);
            Ship.RotationDegrees = new Vector3(-12f, 0, 8f);
            Fx.Explosion(Ship, Ship.GlobalPosition, 2f);
            Sfx.Play3D(Ship, "explosion", Ship.GlobalPosition, 6f);
            Ship.TakeDamage(new DamageInfo(55f, DamageType.Normal, null, Ship.GlobalPosition));
        }
        else
        {
            Ship.GlobalPosition = new Vector3(p.X, ground + Ship.LegClearance, p.Z);
            Ship.RotationDegrees = Vector3.Zero;
            Sfx.Play3D(Ship, "legs", Ship.GlobalPosition, 0f, 0f);
            if (_descent > 14f) Ship.TakeDamage(new DamageInfo(10f, DamageType.Normal, null, Ship.GlobalPosition));
        }
        Ship.CameraPivot.Rotation = Vector3.Zero;
        Ship.CockpitCamera.Position = Vector3.Zero;
        if (Main.State.ShipHull <= 0) return;
        _hud.QueueFree();
        OnLanded?.Invoke(crashed);
        QueueFree();
    }
}
