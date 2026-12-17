using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

/// <summary>Shed husk controlled only by the bug that shed it. Dies when its master dies.</summary>
public partial class Molt : BugBase
{
    public MoltMasterBug Master;
    public float Scale2 = 0.95f;

    protected override string StatsId => "molt";
    protected override BugLook Look => new() { Husk = true, Pinchers = true };
    protected override float VisualScale => Scale2;

    public override void _Ready()
    {
        base._Ready();
        SetState(BugState.Chase);
    }

    protected override Node3D FindTarget() => Master != null && GodotObject.IsInstanceValid(Master) ? Master.CurrentTarget : null;

    protected override void OnAlerted() { }

    protected override void Think(float dt)
    {
        if (Master == null || !GodotObject.IsInstanceValid(Master) || !Master.IsAlive) { Die(false); return; }
        var mpos = Master.GlobalPosition;
        float dMaster = GlobalPosition.DistanceTo(mpos);

        // Outside the master's command radius the molt cannot be controlled and drifts back.
        if (dMaster > Master.CommandRadius) { MoveTo(mpos, Speed, dt); return; }

        switch (Master.CommandFor(this))
        {
            case MoltCommand.Follow:
                if (dMaster > 3.5f) MoveTo(mpos, Speed * 0.8f, dt); else Stop();
                break;
            case MoltCommand.Attack:
                if (Target != null) EngageMelee(DistTo(Target), dt); else Stop();
                break;
            case MoltCommand.Block:
                if (Target == null) { Stop(); break; }
                float d = DistTo(Target);
                if (d <= Stats.AttackRange) { EngageMelee(d, dt); break; }
                var toT = (Target.GlobalPosition - mpos);
                toT.Y = 0;
                var side = toT.Cross(Vector3.Up).Normalized() * ((Master.IndexOf(this) % 3) - 1) * 1.5f;
                var guard = mpos + toT.Normalized() * 2.5f + side;
                if (GlobalPosition.DistanceTo(guard) > 0.8f) MoveTo(guard, Speed, dt); else { Stop(); FaceTarget(dt); }
                break;
        }
    }
}
