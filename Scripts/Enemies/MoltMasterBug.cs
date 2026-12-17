using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

public enum MoltCommand { Follow, Attack, Block }

/// <summary>A bug that sheds and controls its own molts. Its molts die when it dies.</summary>
public abstract partial class MoltMasterBug : BugBase
{
    readonly List<Molt> _molts = new();
    public IReadOnlyList<Molt> Molts => _molts;
    public float CommandRadius => Stats.CommandRadius;
    protected int MoltLimit => Mathf.Min(3, Stats.MaxMolts);
    protected virtual float MoltScale => 0.95f;
    protected float ShedTimer = 2f;

    public Molt SpawnMolt(Vector3 globalPos)
    {
        if (!IsAlive || _molts.Count >= MoltLimit || (Spawner != null && !Spawner.HasCapacity)) return null;
        var m = new Molt { Master = this, Scale2 = MoltScale };
        Spawner?.Track(m);
        GetParent().AddChild(m);
        m.GlobalPosition = globalPos;
        _molts.Add(m);
        m.Died += b => _molts.Remove((Molt)b);
        Sfx.Play3D(this, "shed", globalPos, -2f);
        Fx.Burst(this, globalPos + Vector3.Up, new Color(0.65f, 0.55f, 0.4f), 16, 3f, 0.05f, 0.7f);
        return m;
    }

    /// <summary>Order given to one of this bug's molts. Only the shedding bug can command it.</summary>
    public MoltCommand CommandFor(Molt m)
    {
        if (Target == null || State == BugState.Idle || State == BugState.Patrol) return MoltCommand.Follow;
        int idx = _molts.IndexOf(m);
        return DistTo(Target) < 8f && idx % 2 == 0 ? MoltCommand.Block : MoltCommand.Attack;
    }

    public int IndexOf(Molt m) => _molts.IndexOf(m);

    protected void TryShed(float dt)
    {
        if (State != BugState.Chase && State != BugState.Attack) return;
        ShedTimer -= dt;
        if (ShedTimer > 0 || _molts.Count >= MoltLimit) return;
        ShedTimer = Stats.MoltCooldown;
        var back = GlobalBasis.Z.Normalized();
        SpawnMolt(GlobalPosition + back * 1.4f * VisualScale + Vector3.Up * 0.2f);
    }

    protected override void OnDied()
    {
        foreach (var m in _molts.ToArray()) m.Die(false);
        _molts.Clear();
    }
}
