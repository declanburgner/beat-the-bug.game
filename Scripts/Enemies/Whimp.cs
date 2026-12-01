using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

/// <summary>Small, pathetic flying bug with wings and pinchers. Swarms.</summary>
public partial class Whimp : BugBase
{
    protected override string StatsId => "whimp";
    protected override BugLook Look => new() { Wings = true, Pinchers = true, Thin = 0.75f };
    protected override bool Flying => true;

    float _hoverY, _groundScanT;
    AudioStreamPlayer3D _buzz;

    public override void _Ready()
    {
        base._Ready();
        _hoverY = GlobalPosition.Y + 1f;
        _buzz = Sfx.Loop3D(this, "buzz", -12f, 25f);
        _buzz.Play((float)GD.RandRange(0, 0.4));
    }

    protected override void OnDied()
    {
        _buzz?.Stop();
    }

    bool ChasingShip => Target is Ship.Ship;

    protected override void ChaseTarget(float dt) => MoveTo(Damage.AimPoint(Target) - Vector3.Up * 0.3f, ChasingShip ? 20f : Speed, dt);

    protected override void MoveTo(Vector3 dest, float speed, float dt)
    {
        _groundScanT -= dt;
        if (_groundScanT <= 0)
        {
            _groundScanT = 0.4f;
            var hit = Damage.Ray(this, GlobalPosition + Vector3.Up, GlobalPosition + Vector3.Down * 30f, Layers.World, GetRid(), false);
            if (hit.Count > 0) _hoverY = hit["position"].AsVector3().Y + 1.2f;
        }
        if (State == BugState.Patrol || State == BugState.Idle) dest.Y = _hoverY;
        else dest.Y = Mathf.Max(dest.Y, _hoverY - 0.6f);
        var dir = dest - GlobalPosition;
        if (dir.Length() < 0.3f) { MoveVel = Vector3.Zero; return; }
        dir = dir.Normalized() + Separation() * 0.8f;
        if (IsOnWall()) dir.Y += 1.2f;
        MoveVel = dir.Normalized() * speed;
        Face(new Vector3(dir.X, 0, dir.Z), dt);
    }

    protected override void Animate(float dt)
    {
        base.Animate(dt);
        float flap = Mathf.Sin(Time.GetTicksMsec() * 0.06f) * 0.7f;
        Rig.WingL.Rotation = new Vector3(0, 0.3f, flap);
        Rig.WingR.Rotation = new Vector3(0, -0.3f, -flap);
        Rig.Root.Position = new Vector3(0, Mathf.Sin(Time.GetTicksMsec() * 0.008f) * 0.05f, 0);
    }
}
