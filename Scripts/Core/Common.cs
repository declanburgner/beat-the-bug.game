using Godot;

namespace BeatTheBug.Core;

public static class Layers
{
    public const uint World = 1;
    public const uint Player = 2;
    public const uint Enemy = 4;
    public const uint Ship = 8;
    public const uint Projectile = 16;
    public const uint Npc = 32;
    public const uint Interact = 64;

    public const uint PlayerShotMask = World | Enemy | Projectile | Npc | Ship;
}

public enum Team { Player, Bug, Neutral }

public enum DamageType { Normal, Fire, Poison, Melee }

public struct DamageInfo
{
    public float Amount;
    public DamageType Type;
    public Node Source;
    public Vector3 Point;
    public Vector3 Direction;

    public DamageInfo(float amount, DamageType type, Node source, Vector3 point = default, Vector3 direction = default)
    {
        Amount = amount;
        Type = type;
        Source = source;
        Point = point;
        Direction = direction;
    }
}

public interface IDamageable
{
    Team Team { get; }
    bool IsAlive { get; }
    void TakeDamage(DamageInfo info);
    void ApplyDot(DamageType type, float dps, float duration);
}

public interface IInteractable
{
    string Prompt { get; }
    bool CanInteract { get; }
    void Interact(Player.PlayerController player);
}

public interface IHealthStatus
{
    float Health { get; }
    float MaxHealth { get; }
    bool IsAlive { get; }
}

public interface IHealable : IHealthStatus
{
    void Heal(float amount);
}

public interface ILevel
{
    void SyncToState();
    void OnPlayerDied();
}

public static class Damage
{
    public static T FindInParents<T>(Node n) where T : class
    {
        while (n != null)
        {
            if (n is T t) return t;
            n = n.GetParent();
        }
        return null;
    }

    public static bool Valid(GodotObject o) => o != null && GodotObject.IsInstanceValid(o);

    public static bool IsAliveTarget(Node3D n) => Valid(n) && n.IsInsideTree() && (n is not IDamageable d || d.IsAlive);

    /// <summary>Point to aim at on a target (chest height for characters).</summary>
    public static Vector3 AimPoint(Node3D n)
    {
        if (n is World.FactionNpc npc) return n.GlobalPosition + Vector3.Up * npc.AimHeight;
        if (n is World.TrainingDummy) return n.GlobalPosition + Vector3.Up;
        if (n is CharacterBody3D) return n.GlobalPosition + Vector3.Up * 1.2f;
        return n.GlobalPosition;
    }

    /// <summary>Approximate size of a target, used for melee reach.</summary>
    public static float Radius(Node3D n) => n is Ship.Ship ? 4.5f : 0.4f;

    public static Godot.Collections.Dictionary Ray(Node3D from, Vector3 a, Vector3 b, uint mask, Rid exclude = default, bool areas = true)
    {
        var q = PhysicsRayQueryParameters3D.Create(a, b, mask);
        q.CollideWithAreas = areas;
        if (exclude.IsValid) q.Exclude = new Godot.Collections.Array<Rid> { exclude };
        return from.GetWorld3D().DirectSpaceState.IntersectRay(q);
    }

    public static bool HasLineOfSight(Node3D from, Vector3 a, Vector3 b)
    {
        var r = Ray(from, a, b, Layers.World, default, false);
        return r.Count == 0;
    }
}

public static class Rng
{
    static ulong SplitMix(ulong x)
    {
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    public static ulong Hash(ulong seed, params long[] parts)
    {
        ulong h = SplitMix(seed);
        foreach (var p in parts) h = SplitMix(h ^ (ulong)p);
        return h;
    }

    public static RandomNumberGenerator Create(ulong seed, params long[] parts)
        => new RandomNumberGenerator { Seed = Hash(seed, parts) };
}
