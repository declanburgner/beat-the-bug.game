using System;
using BeatTheBug.Core;
using BeatTheBug.Data;
using Godot;

namespace BeatTheBug.Enemies;

public enum BugState { Idle, Patrol, Alert, Chase, Attack, Dead }

/// <summary>Shared bug AI: state machine, navigation, melee attacks, status effects, death.</summary>
public abstract partial class BugBase : CharacterBody3D, IDamageable, IHealable
{
    public const float DamageMultiplier = 1.5f;
    protected const float WindupTime = 0.35f;
    const float Gravity = 16f;

    public EnemyStats Stats { get; private set; }
    public float Health { get; protected set; }
    public float MaxHealth => Stats.MaxHealth;
    public void Heal(float amount) { if (IsAlive) Health = Mathf.Min(MaxHealth, Health + amount); }
    public BugState State { get; private set; } = BugState.Patrol;
    public Node3D ForcedTarget { get; set; }
    public Node3D CurrentTarget => Target;
    public float PatrolRadius { get; set; } = 8f;
    public BugSpawner Spawner { get; set; }
    public event Action<BugBase> Died;

    public Team Team => Team.Bug;
    public bool IsAlive => State != BugState.Dead;

    protected Node3D Target;
    protected Vector3 TargetVelocity;
    protected BugRig Rig;
    protected NavigationAgent3D Agent;
    protected readonly RandomNumberGenerator Rng = new();
    protected float StateTime, AttackTimer, Windup;
    protected Vector3 Home;
    protected Vector3 MoveVel;
    protected float AnimT;

    float _flash, _burnDps, _burnT, _poisonDps, _poisonT, _scanT, _deathT, _repathT;
    Vector3 _knock, _wander, _lastTargetPos, _lastNavTarget;
    CpuParticles3D _burnFx;

    protected abstract string StatsId { get; }
    protected abstract BugLook Look { get; }
    protected virtual bool Flying => false;
    protected virtual float VisualScale => Stats.Scale;
    protected float Speed => Stats.MoveSpeed;

    public override void _Ready()
    {
        Rng.Randomize();
        Stats = Database.Enemy(StatsId);
        Health = Stats.MaxHealth;
        CollisionLayer = Layers.Enemy;
        CollisionMask = Layers.World | Layers.Player | Layers.Ship | Layers.Npc;
        float s = VisualScale;
        BuildCollision(s);
        Agent = new NavigationAgent3D { PathDesiredDistance = 1f, TargetDesiredDistance = 1f, Radius = 0.5f * s };
        AddChild(Agent);
        Rig = BuildModel(s);
        if (Flying) MotionMode = MotionModeEnum.Floating;
        AddToGroup("bugs");
        AddToGroup("damageable");
        Home = GlobalPosition;
        _wander = Home;
        Rotation = new Vector3(0, Rng.RandfRange(0, Mathf.Tau), 0);
    }

    protected virtual void BuildCollision(float scale)
    {
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.35f * scale, Height = 1.9f * scale },
            Position = new Vector3(0, 0.95f * scale, 0),
        });
    }

    protected virtual BugRig BuildModel(float scale) => BugVisuals.Build(this, Look, scale);

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (State == BugState.Dead) { UpdateDeath(dt); return; }
        TickStatus(dt);
        if (!IsAlive) return;

        StateTime += dt;
        AttackTimer -= dt;
        _scanT -= dt;
        if (_scanT <= 0)
        {
            _scanT = 0.3f;
            var t = FindTarget();
            if (t != Target && t != null) _lastTargetPos = t.GlobalPosition;
            Target = t;
        }
        if (Target != null && !Damage.IsAliveTarget(Target)) Target = null;
        if (Target != null)
        {
            var tp = Target.GlobalPosition;
            TargetVelocity = TargetVelocity.Lerp((tp - _lastTargetPos) / dt, 0.2f);
            _lastTargetPos = tp;
        }

        if (Windup > 0)
        {
            Windup -= dt;
            Stop();
            FaceTarget(dt);
            if (Windup <= 0 && Target != null && DistTo(Target) <= Stats.AttackRange * 1.35f) DealMelee();
        }
        else Think(dt);

        UpdateSpecial(dt);
        ApplyMovement(dt);
        Animate(dt);
    }

    protected virtual Node3D FindTarget()
    {
        if (ForcedTarget != null && Damage.IsAliveTarget(ForcedTarget)) return ForcedTarget;
        Node3D best = null;
        float bestD = Stats.DetectRange * 2.5f;
        foreach (var n in GetTree().GetNodesInGroup("bug_targets"))
        {
            if (n is not Node3D t || !Damage.IsAliveTarget(t)) continue;
            float d = GlobalPosition.DistanceTo(t.GlobalPosition);
            if (d < bestD) { best = t; bestD = d; }
        }
        return best;
    }

    protected virtual void Think(float dt)
    {
        float dist = Target != null ? DistTo(Target) : float.MaxValue;
        switch (State)
        {
            case BugState.Idle:
            case BugState.Patrol:
                Wander(dt);
                if (dist < Stats.DetectRange) SetState(BugState.Alert);
                break;
            case BugState.Alert:
                Stop();
                FaceTarget(dt);
                if (StateTime > 0.45f) SetState(BugState.Chase);
                break;
            default:
                if (Target == null || dist > Stats.DetectRange * 2.5f) { SetState(BugState.Patrol); break; }
                EngageMelee(dist, dt);
                break;
        }
    }

    protected void EngageMelee(float dist, float dt)
    {
        if (dist <= Stats.AttackRange)
        {
            if (State != BugState.Attack) SetState(BugState.Attack);
            Stop();
            FaceTarget(dt);
            if (AttackTimer <= 0)
            {
                AttackTimer = Stats.AttackCooldown;
                Windup = WindupTime;
                OnAttackStart();
            }
        }
        else
        {
            if (State != BugState.Chase) SetState(BugState.Chase);
            ChaseTarget(dt);
        }
    }

    protected virtual void ChaseTarget(float dt) => MoveTo(Target.GlobalPosition, Speed, dt);

    protected virtual void OnAttackStart() { }

    protected virtual void DealMelee()
    {
        if (Target is IDamageable d)
        {
            var dir = (Target.GlobalPosition - GlobalPosition).Normalized();
            d.TakeDamage(new DamageInfo(Stats.Damage * DamageMultiplier, DamageType.Melee, this, Damage.AimPoint(Target), dir));
            Sfx.Play3D(this, "melee", GlobalPosition, -6f);
        }
    }

    protected virtual void UpdateSpecial(float dt) { }

    protected void SetState(BugState s)
    {
        if (State == s) return;
        var prev = State;
        State = s;
        StateTime = 0;
        if (s == BugState.Alert && (prev == BugState.Idle || prev == BugState.Patrol)) OnAlerted();
    }

    protected virtual void OnAlerted() => Sfx.Play3D(this, "chitter", GlobalPosition, -4f);

    protected float DistTo(Node3D t) => GlobalPosition.DistanceTo(t.GlobalPosition) - Damage.Radius(t);

    void Wander(float dt)
    {
        var flat = _wander - GlobalPosition;
        flat.Y = 0;
        if (flat.Length() < 1.2f || StateTime > 7f)
        {
            StateTime = 0;
            float a = Rng.RandfRange(0, Mathf.Tau), r = Rng.RandfRange(1f, PatrolRadius);
            _wander = Home + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
        }
        MoveTo(_wander, Speed * 0.35f, dt);
    }

    protected virtual void MoveTo(Vector3 dest, float speed, float dt)
    {
        _repathT -= dt;
        if (_repathT <= 0 || dest.DistanceSquaredTo(_lastNavTarget) > 4f)
        {
            _repathT = 0.3f;
            _lastNavTarget = dest;
            Agent.TargetPosition = dest;
        }
        var next = Agent.GetNextPathPosition();
        var dir = next - GlobalPosition;
        dir.Y = 0;
        if (dir.LengthSquared() < 0.04f || Agent.IsNavigationFinished())
        {
            dir = dest - GlobalPosition;
            dir.Y = 0;
        }
        dir = dir.Normalized() + Separation() * 0.6f;
        dir.Y = 0;
        dir = dir.Normalized();
        MoveVel = new Vector3(dir.X * speed, MoveVel.Y, dir.Z * speed);
        Face(dir, dt);
    }

    protected Vector3 Separation()
    {
        var push = Vector3.Zero;
        float r = 1.3f * VisualScale;
        foreach (var n in GetTree().GetNodesInGroup("bugs"))
        {
            if (n == this || n is not Node3D o) continue;
            var d = GlobalPosition - o.GlobalPosition;
            float l = d.Length();
            if (l < r && l > 0.001f) push += d / l * (1f - l / r);
        }
        return push;
    }

    protected void Stop() => MoveVel = new Vector3(0, MoveVel.Y, 0);

    protected void FaceTarget(float dt)
    {
        if (Target == null) return;
        var d = Target.GlobalPosition - GlobalPosition;
        d.Y = 0;
        Face(d, dt);
    }

    protected void Face(Vector3 dir, float dt)
    {
        if (dir.LengthSquared() < 0.0001f) return;
        float yaw = Mathf.Atan2(-dir.X, -dir.Z);
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, yaw, Mathf.Min(1f, dt * 8f)), 0);
    }

    protected virtual void ApplyMovement(float dt)
    {
        var v = Velocity;
        v.X = MoveVel.X + _knock.X;
        v.Z = MoveVel.Z + _knock.Z;
        if (Flying) v.Y = MoveVel.Y + _knock.Y;
        else if (!IsOnFloor()) v.Y -= Gravity * dt;
        else v.Y = Mathf.Max(v.Y, -1f);
        Velocity = v;
        _knock = _knock.MoveToward(Vector3.Zero, dt * 20f);
        MoveAndSlide();
    }

    protected virtual void Animate(float dt)
    {
        float speed = new Vector2(Velocity.X, Velocity.Z).Length();
        AnimT += dt * (2f + speed * 2.2f);
        float swing = Mathf.Sin(AnimT) * Mathf.Min(speed / 3f, 1f) * 0.6f;
        if (Rig.LegL != null) { Rig.LegL.Rotation = new Vector3(swing, 0, 0); Rig.LegR.Rotation = new Vector3(-swing, 0, 0); }
        float attack = Windup > 0 ? 1f - Windup / WindupTime : 0f;
        float raise = Windup > 0 ? Mathf.Lerp(-2.2f, 0.6f, attack * attack) : -swing * 0.5f;
        if (Rig.ArmL != null) Rig.ArmL.Rotation = new Vector3(raise, 0, 0.15f);
        if (Rig.ArmR != null) Rig.ArmR.Rotation = new Vector3(Windup > 0 ? raise : swing * 0.5f, 0, -0.15f);
        _flash = Mathf.MoveToward(_flash, 0, dt * 6f);
        Rig.Skin.Emission = new Color(1f, 0.25f, 0.1f) * _flash;
    }

    public void Knockback(Vector3 impulse) => _knock += impulse / Mathf.Max(VisualScale * VisualScale, 0.5f);

    public virtual void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        Health -= info.Amount;
        _flash = info.Type == DamageType.Fire ? Mathf.Max(_flash, 0.35f) : 1f;
        if (info.Type != DamageType.Fire)
        {
            Fx.Burst(this, info.Point == Vector3.Zero ? GlobalPosition + Vector3.Up : info.Point, new Color(0.45f, 0.55f, 0.1f), 8, 3f, 0.04f, 0.5f);
            Sfx.Play3D(this, "hit", GlobalPosition, -8f);
            if (info.Direction != Vector3.Zero) Knockback(new Vector3(info.Direction.X, 0, info.Direction.Z) * 1.5f);
        }
        if ((State == BugState.Idle || State == BugState.Patrol) && info.Source is Node3D src && src.IsInGroup("bug_targets"))
        {
            Target = src;
            SetState(BugState.Alert);
        }
        if (Health <= 0)
        {
            Die();
            if (info.Type == DamageType.Fire && info.Source is Player.PlayerController)
                Achievements.RecordRoast();
        }
    }

    public void ApplyDot(DamageType type, float dps, float duration)
    {
        if (!IsAlive) return;
        if (type == DamageType.Fire) { _burnDps = Mathf.Max(_burnDps, dps); _burnT = Mathf.Max(_burnT, duration); }
        else if (type == DamageType.Poison) { _poisonDps = Mathf.Max(_poisonDps, dps); _poisonT = Mathf.Max(_poisonT, duration); }
    }

    void TickStatus(float dt)
    {
        float dmg = 0;
        if (_burnT > 0)
        {
            float burnDamage = _burnDps * Mathf.Min(dt, _burnT);
            _burnT = Mathf.Max(0, _burnT - dt);
            Health -= burnDamage;
            if (Health <= 0)
            {
                Die();
                Achievements.RecordRoast();
                return;
            }
        }
        if (_poisonT > 0) { _poisonT -= dt; dmg += _poisonDps * dt; }
        bool burning = _burnT > 0;
        if (burning && _burnFx == null) _burnFx = Fx.Fire(this, new Vector3(0, 1f * VisualScale, 0), 0.5f * VisualScale, 16);
        if (_burnFx != null) _burnFx.Emitting = burning;
        if (dmg > 0)
        {
            Health -= dmg;
            if (Health <= 0) Die();
        }
    }

    public void Die(bool awardScore = true)
    {
        if (!IsAlive) return;
        State = BugState.Dead;
        if (awardScore && Main.State is { RunEnded: false } state)
            state.Score += this switch
            {
                Whimp => 5f,
                MidBug => 15f,
                LargeBug => 25f,
                Molt { Master: MidBug } => 2.5f,
                BugSpawner tower => tower.ScoreReward,
                _ => 0f,
            };
        _deathT = 0;
        Windup = 0;
        RemoveFromGroup("bugs");
        RemoveFromGroup("damageable");
        CollisionLayer = 0;
        CollisionMask = Layers.World;
        MotionMode = MotionModeEnum.Grounded;
        if (_burnFx != null) _burnFx.Emitting = false;
        Rig.Skin.Emission = Colors.Black;
        Rig.Skin.AlbedoColor = Rig.Skin.AlbedoColor.Darkened(0.4f);
        Sfx.Play3D(this, "squish", GlobalPosition, -2f);
        Fx.Burst(this, GlobalPosition + Vector3.Up * VisualScale, new Color(0.4f, 0.5f, 0.1f), 22, 5f, 0.06f * VisualScale, 0.8f);
        OnDied();
        Died?.Invoke(this);
    }

    protected virtual void OnDied() { }

    protected virtual void UpdateDeath(float dt)
    {
        _deathT += dt;
        var v = Velocity;
        v.X = 0; v.Z = 0;
        v.Y = IsOnFloor() ? 0 : v.Y - Gravity * dt;
        Velocity = v;
        MoveAndSlide();
        Rig.Root.Rotation = new Vector3(Mathf.Lerp(Rig.Root.Rotation.X, -Mathf.Pi / 2, Mathf.Min(1, dt * 5)), 0, 0);
        Rig.Root.Position = new Vector3(0, Mathf.Lerp(Rig.Root.Position.Y, 0.2f * VisualScale, Mathf.Min(1, dt * 5)), 0);
        if (_deathT > 4f) Rig.Root.Position += Vector3.Down * dt * 0.5f;
        if (_deathT > 6f) QueueFree();
    }
}
