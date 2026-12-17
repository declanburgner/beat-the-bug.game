using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.Enemies;

/// <summary>Large mini-boss bug: axe hands, poison back spikes, shoots and controls its own molts.</summary>
public partial class LargeBug : MoltMasterBug
{
    protected override string StatsId => "large_bug";
    protected override BugLook Look => new() { AxeHands = true, BackSpikes = true, Thin = 1.2f };
    protected override float MoltScale => 1.05f;

    float _spikeT = 2f, _moltShotT = 3f, _contactT;

    protected override void OnAlerted()
    {
        Sfx.Play3D(this, "screech", GlobalPosition, 2f);
        if (Target is PlayerController) PlayerHud.Current?.SetBoss(this);
    }

    protected override void UpdateSpecial(float dt)
    {
        _contactT -= dt;
        if (Target == null || State == BugState.Patrol || State == BugState.Idle || State == BugState.Alert) return;
        if (Target is PlayerController) PlayerHud.Current?.SetBoss(this);
        float d = DistTo(Target);
        _spikeT -= dt;
        _moltShotT -= dt;

        if (_spikeT <= 0 && d > 5f && d < Stats.SpecialRange)
        {
            _spikeT = Stats.SpecialCooldown;
            FireSpikes();
        }
        if (_moltShotT <= 0 && Molts.Count < Stats.MaxMolts && d > 7f && d < Stats.SpecialRange * 3f)
        {
            _moltShotT = Stats.MoltCooldown;
            ShootMolt();
        }
        if (Target is PlayerController p && d < 2.4f && _contactT <= 0)
        {
            _contactT = 1f;
            ApplyThorns(p);
        }
    }

    Vector3 SpikeOrigin => GlobalPosition + Vector3.Up * 2.4f * VisualScale + GlobalBasis.Z * 0.4f;

    void FireSpikes()
    {
        var aim = Damage.AimPoint(Target) + TargetVelocity * 0.4f;
        Sfx.Play3D(this, "spit", GlobalPosition, 0f);
        for (int i = -1; i <= 1; i++)
        {
            var dir = (aim - SpikeOrigin).Normalized().Rotated(Vector3.Up, i * 0.08f);
            BugProjectile.Spawn(this, SpikeOrigin, dir * 32f, false, Stats.SpecialDamage, null);
        }
    }

    /// <summary>Launches one of its own molts in an arc; it becomes an active enemy where it lands.</summary>
    void ShootMolt()
    {
        const float t = 1.4f;
        var aim = Target.GlobalPosition + TargetVelocity * t;
        var vel = (aim - SpikeOrigin) / t - 0.5f * new Vector3(0, -BugProjectile.Gravity, 0) * t;
        Sfx.Play3D(this, "spit", GlobalPosition, 3f, 0.05f);
        BugProjectile.Spawn(this, SpikeOrigin, vel, true, 14f, OnPodLanded);
    }

    void OnPodLanded(Vector3 pos, Node hit)
    {
        if (!IsAlive || hit is Ship.Ship) return;
        SpawnMolt(pos + Vector3.Up * 0.3f);
    }

    public void ApplyThorns(PlayerController p)
    {
        p.TakeDamage(new DamageInfo(6f * DamageMultiplier, DamageType.Poison, this));
        p.ApplyDot(DamageType.Poison, 4f * DamageMultiplier, 4f);
        PlayerHud.Current?.ShowMessage("Poisoned by back spikes!", new Color(0.6f, 1f, 0.3f));
    }

    protected override void OnDied()
    {
        base.OnDied();
        PlayerHud.Current?.ShowMessage("Large Bug killed - its molts collapse!", new Color(1f, 0.85f, 0.3f));
    }
}
