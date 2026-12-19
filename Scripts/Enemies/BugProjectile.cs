using System;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

/// <summary>Bug projectile: poison spike (straight) or molt pod (ballistic). Can be shot down.</summary>
public partial class BugProjectile : Area3D, IDamageable
{
    public new const float Gravity = 9.8f;

    public Node3D Shooter;
    public Vector3 Velocity;
    public bool Ballistic;
    public float DamageAmount;
    public float PoisonRateMultiplier = 1f;
    public Action<Vector3, Node> OnImpact;

    float _life = 6f;
    bool _dead;

    public Team Team => Team.Bug;
    public bool IsAlive => !_dead;

    public static BugProjectile Spawn(Node3D shooter, Vector3 pos, Vector3 velocity, bool ballistic, float damage, Action<Vector3, Node> onImpact,
        float poisonRateMultiplier = 1f)
    {
        var p = new BugProjectile
        {
            Shooter = shooter, Velocity = velocity, Ballistic = ballistic, DamageAmount = damage,
            OnImpact = onImpact, PoisonRateMultiplier = poisonRateMultiplier,
        };
        Fx.Root(shooter).AddChild(p);
        p.GlobalPosition = pos;
        return p;
    }

    public override void _Ready()
    {
        CollisionLayer = Layers.Projectile;
        CollisionMask = 0;
        Monitoring = false;
        float r = Ballistic ? 0.5f : 0.25f;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = r } });
        if (Ballistic)
        {
            Mat.Sphere(this, 0.45f, Vector3.Zero, Mat.Transparent(new Color(0.65f, 0.55f, 0.4f, 0.85f)), new Vector3(1, 1.4f, 1));
            Mat.Sphere(this, 0.08f, new Vector3(0, 0.1f, -0.38f), Mat.Emissive(BugVisuals.EyeGreen, 3f));
        }
        else
        {
            Mat.Cylinder(this, 0f, 0.06f, 0.5f, Vector3.Zero, Mat.Emissive(new Color(0.55f, 0.9f, 0.15f), 2.5f), new Vector3(-90, 0, 0));
        }
        AddToGroup("damageable");
        if (Velocity.LengthSquared() > 0.01f) LookAt(GlobalPosition + Velocity, Mathf.Abs(Velocity.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_dead) return;
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0) { QueueFree(); return; }
        if (Ballistic) Velocity += Vector3.Down * Gravity * dt;
        var from = GlobalPosition;
        var to = from + Velocity * dt;
        var q = PhysicsRayQueryParameters3D.Create(from, to, Layers.World | Layers.Player | Layers.Ship | Layers.Npc);
        if (Shooter != null && GodotObject.IsInstanceValid(Shooter) && Shooter is CollisionObject3D co) q.Exclude = new Godot.Collections.Array<Rid> { co.GetRid() };
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count > 0)
        {
            var pos = hit["position"].AsVector3();
            var node = hit["collider"].AsGodotObject() as Node;
            var d = Damage.FindInParents<IDamageable>(node);
            if (d != null && d.Team != Team.Bug)
            {
                d.TakeDamage(new DamageInfo(DamageAmount * BugBase.DamageMultiplier, Ballistic ? DamageType.Normal : DamageType.Poison, Shooter, pos, Velocity.Normalized()));
                if (!Ballistic) d.ApplyDot(DamageType.Poison, 4f * BugBase.DamageMultiplier * PoisonRateMultiplier, 4f);
            }
            Fx.Burst(this, pos, Ballistic ? new Color(0.65f, 0.55f, 0.4f) : new Color(0.5f, 0.9f, 0.2f), 10, 3f, 0.05f, 0.5f);
            OnImpact?.Invoke(pos, Damage.FindInParents<Ship.Ship>(node) as Node ?? node);
            _dead = true;
            QueueFree();
            return;
        }
        GlobalPosition = to;
        if (Velocity.LengthSquared() > 0.01f) LookAt(GlobalPosition + Velocity, Mathf.Abs(Velocity.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (_dead) return;
        _dead = true;
        Fx.Burst(this, GlobalPosition, new Color(0.6f, 0.8f, 0.2f), 14, 4f, 0.06f, 0.5f);
        Sfx.Play3D(this, "hit", GlobalPosition, -4f);
        QueueFree();
    }

    public void ApplyDot(DamageType type, float dps, float duration) => TakeDamage(default);
}
