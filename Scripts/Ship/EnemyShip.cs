using System;
using BeatTheBug.Core;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.Ship;

public partial class EnemyShip : AnimatableBody3D, IDamageable, IHealthStatus
{
    public EnemyShipInfo Info;
    public Ship Target;
    public EnemyShip FormationLeader;
    public Vector3 FormationOffset;
    public Action<EnemyShip> Destroyed;
    public float Health { get; private set; }
    public float MaxHealth => Info.Hull;
    public Team Team => Team.Bug;
    public bool IsAlive => Health > 0;
    float _fireTime = 3f;
    float _patrolAngle;
    float _flightTime;
    bool _followingLeader;
    Vector3 _patrolCenter;
    const float PatrolRadius = 100f;

    public override void _Ready()
    {
        SyncToPhysics = false;
        _patrolCenter = GlobalPosition - Vector3.Right * PatrolRadius;
        Health = Main.State.EnemyShipHull.TryGetValue(Info.Id, out var health) ? health : Info.Hull;
        CollisionLayer = Layers.Enemy;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(Info.Length * 0.6f, Info.Length * 0.22f, Info.Length) },
        });
        BuildModel(this, Info);
        AddToGroup("damageable");
    }

    public static void BuildModel(Node3D parent, EnemyShipInfo info)
    {
        float length = info.Length;
        var hull = Mat.Color(new Color(0.24f, 0.18f, 0.13f), 0.6f, 0.65f);
        var armor = Mat.Color(new Color(0.45f, 0.26f, 0.16f), 0.6f, 0.4f);
        var glow = Mat.Emissive(new Color(0.65f, 1f, 0.1f), 3f);
        Mat.Box(parent, new Vector3(length * 0.3f, length * 0.18f, length), Vector3.Zero, hull);
        Mat.Box(parent, new Vector3(length * 0.6f, length * 0.1f, length * 0.3f), Vector3.Back * length * 0.15f, armor);
        for (int i = 0; i < info.Rank; i++)
        {
            float z = -length * 0.3f + i * length * 0.12f;
            Mat.Box(parent, new Vector3(length * 0.12f, length * 0.05f, length * 0.08f), new Vector3(0, length * 0.11f, z), armor);
            Mat.Sphere(parent, length * 0.018f, new Vector3(0, length * 0.12f, z - length * 0.05f), glow);
        }
        if (info.Class == EnemyShipClass.FactoryShip)
            Mat.Cylinder(parent, length * 0.14f, length * 0.14f, length * 0.3f, Vector3.Up * length * 0.08f, armor, new Vector3(90, 0, 0));
        if (info.Class == EnemyShipClass.HabitationShip)
            Mat.Sphere(parent, length * 0.18f, Vector3.Up * length * 0.06f, armor);
        Mat.Sphere(parent, length * 0.055f, Vector3.Back * length * 0.5f, glow);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive || !Damage.IsAliveTarget(Target)) return;
        float dt = (float)delta;
        Move(dt);
        _fireTime -= dt;
        if (_fireTime > 0 || GlobalPosition.DistanceTo(Target.GlobalPosition) > 500f) return;
        var from = GlobalPosition + GlobalBasis * new Vector3(0, Info.Length * 0.13f, -Info.Length * 0.52f);
        var forward = -GlobalBasis.Z.Normalized();
        var toTarget = Target.GlobalPosition - from;
        if (toTarget.Dot(forward) <= 0 || toTarget.Normalized().Dot(forward) < Mathf.Cos(Mathf.DegToRad(10f))) return;
        _fireTime = 3f / Mathf.Sqrt(Info.Rank);
        var end = from + forward * 500f;
        var hit = Damage.Ray(this, from, end, Layers.Ship | Layers.Enemy, GetRid());
        if (hit.Count > 0)
        {
            end = hit["position"].AsVector3();
            if (Damage.FindInParents<Ship>(hit["collider"].AsGodotObject() as Node) == Target)
                Target.TakeDamage(new DamageInfo(Info.Damage, DamageType.Normal, this, end));
        }
        Fx.Tracer(this, from, end, new Color(0.6f, 1f, 0.1f), 0.15f);
        Sfx.Play3D(this, "pulse", from, -6f);
    }

    void Move(float dt)
    {
        _flightTime += dt;
        var previous = GlobalPosition;
        Vector3 goal;
        if (Damage.IsAliveTarget(FormationLeader))
        {
            _followingLeader = true;
            goal = FormationLeader.GlobalPosition + FormationOffset;
        }
        else
        {
            if (_followingLeader)
            {
                _followingLeader = false;
                _patrolCenter = GlobalPosition - Vector3.Right * PatrolRadius;
                _patrolAngle = 0;
            }
            _patrolAngle += Info.Speed / PatrolRadius * dt;
            float angle = _patrolAngle + (Info.Boardable ? 0f : 0.5f);
            goal = _patrolCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * PatrolRadius;
        }
        if (!Info.Boardable)
        {
            float phase = _flightTime * 1.3f + Info.Id * 2.399f;
            goal += new Vector3(Mathf.Sin(phase) * 18f, Mathf.Sin(phase * 0.5f) * 8f, Mathf.Cos(phase) * 12f);
            var travel = goal - GlobalPosition;
            if (travel.LengthSquared() < 0.001f) return;
            var forward = travel.Normalized();
            var up = Mathf.Abs(forward.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
            var current = GlobalBasis.Orthonormalized().GetRotationQuaternion();
            var desired = Basis.LookingAt(forward, up).GetRotationQuaternion();
            float angle = current.AngleTo(desired);
            if (angle > 0.00001f)
                GlobalBasis = new Basis(current.Slerp(desired, Mathf.Min(1f, Info.TurnSpeed * dt / angle)));
            GlobalPosition -= GlobalBasis.Z * Mathf.Min(Info.Speed * dt, travel.Length());
            return;
        }
        GlobalPosition = goal;
        var direction = GlobalPosition - previous;
        if (direction.LengthSquared() > 0.001f) LookAt(GlobalPosition + direction, Vector3.Up);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        Health = Mathf.Max(0, Health - info.Amount);
        Main.State.EnemyShipHull[Info.Id] = Health;
        if (Health > 0) return;
        if (!Main.State.DestroyedEnemyShips.Contains(Info.Id)) Main.State.DestroyedEnemyShips.Add(Info.Id);
        Fx.Explosion(this, GlobalPosition, Info.Rank * 2f);
        Sfx.Play3D(this, "explosion", GlobalPosition, 2f);
        Destroyed?.Invoke(this);
        QueueFree();
    }

    public void ApplyDot(DamageType type, float dps, float duration) { }
}
