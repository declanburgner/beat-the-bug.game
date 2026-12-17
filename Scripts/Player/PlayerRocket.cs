using BeatTheBug.Core;
using BeatTheBug.World;
using Godot;

namespace BeatTheBug.Player;

public partial class PlayerRocket : Node3D
{
    public PlayerController Shooter;
    public Vector3 Direction;
    public float DamageAmount = 400f;
    public float MaxRange = 150f;
    const float Speed = 45f;
    const float BlastRadius = 5f;
    const float CraterRadius = 5f * 0.3048f / 2f;
    float _travelled;
    bool _exploded;

    public override void _Ready()
    {
        var up = Mathf.Abs(Direction.Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up;
        Basis = Basis.LookingAt(Direction, up);
        Mat.Sphere(this, 0.09f, Vector3.Zero, Mat.Emissive(new Color(1f, 0.5f, 0.1f), 3f), new Vector3(1, 1, 2.5f));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_exploded) return;
        float step = Mathf.Min(Speed * (float)delta, MaxRange - _travelled);
        var end = GlobalPosition + Direction * step;
        var hit = Damage.Ray(this, GlobalPosition, end, Layers.PlayerShotMask,
            Damage.Valid(Shooter) ? Shooter.GetRid() : default);
        if (hit.Count > 0)
        {
            var point = hit["position"].AsVector3();
            var collider = hit["collider"].AsGodotObject() as Node;
            Explode(point, hit["normal"].AsVector3(), collider);
            return;
        }
        GlobalPosition = end;
        _travelled += step;
        if (_travelled >= MaxRange) QueueFree();
    }

    void Explode(Vector3 point, Vector3 normal, Node collider)
    {
        _exploded = true;
        var direct = Damage.FindInParents<IDamageable>(collider);
        var source = Damage.Valid(Shooter) ? Shooter : null;
        var outside = point + normal * 0.1f;
        if (direct != null && direct.IsAlive && !ReferenceEquals(direct, source))
            direct.TakeDamage(new DamageInfo(DamageAmount, DamageType.Normal, source, point, Direction));
        foreach (var node in GetTree().GetNodesInGroup("damageable"))
        {
            if (node is not Node3D target || node is not IDamageable damageable || !damageable.IsAlive || node == source || damageable == direct) continue;
            float distance = Damage.AimPoint(target).DistanceTo(point);
            if (distance >= BlastRadius || !Damage.HasLineOfSight(this, outside, Damage.AimPoint(target))) continue;
            float amount = DamageAmount * (1f - distance / BlastRadius);
            damageable.TakeDamage(new DamageInfo(amount, DamageType.Normal, source, point, Direction));
        }
        var terrain = Damage.FindInParents<Terrain>(collider);
        if (terrain != null) Fx.CraterExplosion(this, terrain, point, CraterRadius);
        else
        {
            Fx.Explosion(this, point, 1.5f);
            Sfx.Play3D(this, "explosion", point, 0f);
        }
        QueueFree();
    }
}
