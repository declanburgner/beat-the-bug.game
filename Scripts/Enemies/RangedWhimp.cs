using BeatTheBug.Core;
using BeatTheBug.Data;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.Enemies;

public partial class RangedWhimp : Whimp
{
    public const float ShotInterval = 3f;
    const float ShotRange = 18f;
    Node3D _muzzle;

    protected override BugRig BuildModel(float scale)
    {
        var rig = base.BuildModel(scale);
        rig.ArmR.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
        var launcher = new Node3D
        {
            Name = "SpikeLauncher", Position = new Vector3(0, -0.75f, -0.03f),
            Rotation = new Vector3(-Mathf.Pi / 2, 0, 0),
        };
        rig.ArmR.AddChild(launcher);
        PlayerWeapons.BuildSpikeLauncherModel(launcher, Database.Weapon("spike_launcher").BodyColor);
        _muzzle = new Node3D { Name = "Muzzle", Position = new Vector3(0, 0.01f, -0.35f) };
        launcher.AddChild(_muzzle);
        return rig;
    }

    protected override void Animate(float dt)
    {
        base.Animate(dt);
        Rig.ArmR.Rotation = new Vector3(Mathf.Pi / 2, 0, 0);
    }

    protected override void Think(float dt)
    {
        if (Target == null || DistTo(Target) > Stats.DetectRange * 2.5f)
        {
            base.Think(dt);
            return;
        }
        var origin = _muzzle.GlobalPosition;
        var point = Damage.AimPoint(Target);
        var to = point - origin;
        if (to.Length() > ShotRange || !Damage.HasLineOfSight(this, origin, point))
        {
            SetState(BugState.Chase);
            ChaseTarget(dt);
            return;
        }
        SetState(BugState.Attack);
        Stop();
        FaceTarget(dt);
        if (AttackTimer > 0) return;
        AttackTimer = ShotInterval;
        origin = _muzzle.GlobalPosition;
        BugProjectile.Spawn(this, origin, (point - origin).Normalized() * 20f, false, Stats.Damage * 0.5f, null, poisonRateMultiplier: 1f / 6f);
        Sfx.Play3D(this, "spit", origin, -6f);
    }
}
