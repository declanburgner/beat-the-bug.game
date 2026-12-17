using System;
using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Ship;

/// <summary>Allied escort fighters that fly in a V formation behind a target (the player's ship or the star-map fleet marker).</summary>
public partial class EscortWing : Node3D
{
    public const int MaxShips = 12;

    public Node3D Target;
    public float Spacing = 9f;
    public float ShipScale = 1f;
    /// <summary>Lerp rate toward formation slots. Lower = looser, laggier formation.</summary>
    public float FollowRate = 4f;
    public IReadOnlyList<EnemyShip> CombatEnemies;

    readonly List<Node3D> _ships = new();
    readonly List<Color> _colors = new();
    readonly List<float> _shotCooldowns = new();
    readonly RandomNumberGenerator _rng = new();
    bool _following = true;
    float _time;

    public int Count => _ships.Count;

    public override void _Ready()
    {
        TopLevel = true;
        GlobalTransform = Transform3D.Identity;
        _rng.Randomize();
    }

    /// <summary>Set the fighters to fly, one per colour (capped at MaxShips). New fighters appear in their formation slot.</summary>
    public void SetShips(List<Color> colors)
    {
        int n = Mathf.Min(colors.Count, MaxShips);
        while (_ships.Count > n)
        {
            _ships[^1].QueueFree();
            _ships.RemoveAt(_ships.Count - 1);
            _colors.RemoveAt(_colors.Count - 1);
            _shotCooldowns.RemoveAt(_shotCooldowns.Count - 1);
        }
        for (int i = 0; i < n; i++)
        {
            if (i < _ships.Count && _colors[i] == colors[i]) continue;
            var ship = BuildFighter(colors[i]);
            if (i < _ships.Count)
            {
                ship.GlobalTransform = _ships[i].GlobalTransform;
                _ships[i].QueueFree();
                _ships[i] = ship;
                _colors[i] = colors[i];
            }
            else
            {
                if (Target != null && IsInsideTree()) ship.GlobalTransform = SlotTransform(i);
                _ships.Add(ship);
                _colors.Add(colors[i]);
                _shotCooldowns.Add(_rng.RandfRange(0.2f, 1.5f));
            }
        }
    }

    /// <summary>Colours for every allied trooper the player has, one per faction trooper.</summary>
    public static List<Color> SquadColors(GameState s)
    {
        var list = new List<Color>();
        if (s == null) return list;
        foreach (var kv in s.Troops)
            for (int i = 0; i < kv.Value && list.Count < MaxShips; i++)
                list.Add(StarMap.Galaxy.FactionColor((StarMap.FactionId)kv.Key));
        return list;
    }

    public void Follow(Node3D target)
    {
        Target = target;
        _following = true;
    }

    /// <summary>Stop following and set every fighter down at the given ground spots, then call done.</summary>
    public void LandAt(List<Vector3> spots, float duration, Action done)
    {
        _following = false;
        if (_ships.Count == 0) { done?.Invoke(); return; }
        var tw = CreateTween().SetParallel();
        for (int i = 0; i < _ships.Count; i++)
        {
            var ship = _ships[i];
            var spot = spots[i % spots.Count] + Vector3.Up * 0.8f * ShipScale;
            float yaw = ship.GlobalRotation.Y;
            tw.TweenProperty(ship, "global_position", spot, duration).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
            tw.TweenProperty(ship, "global_rotation", new Vector3(0, yaw, 0), duration);
        }
        tw.Chain().TweenCallback(Callable.From(() => done?.Invoke()));
    }

    Transform3D SlotTransform(int i)
    {
        int row = i / 2 + 1;
        float side = i % 2 == 0 ? 1f : -1f;
        // Ships point along -Z, so "behind" the leader is +Z.
        var offset = new Vector3(side * row * Spacing, -0.15f * row * Spacing + Mathf.Sin(_time * 1.7f + i) * 0.12f * Spacing, row * Spacing * 0.9f);
        var t = Target.GlobalTransform;
        return new Transform3D(t.Basis.Orthonormalized(), t * offset);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if (!_following || Target == null || !IsInstanceValid(Target)) return;
        float k = Mathf.Min(1f, dt * FollowRate);
        for (int i = 0; i < _ships.Count; i++)
        {
            var goal = SlotTransform(i);
            var cur = _ships[i].GlobalTransform;
            var basis = new Basis(cur.Basis.Orthonormalized().GetRotationQuaternion().Slerp(goal.Basis.GetRotationQuaternion(), k)).Scaled(Vector3.One * ShipScale);
            _ships[i].GlobalTransform = new Transform3D(basis, cur.Origin.Lerp(goal.Origin, k));
        }
    }

    Node3D BuildFighter(Color faction)
    {
        var root = new Node3D();
        AddChild(root);
        root.Scale = Vector3.One * ShipScale;
        var hullColor = faction == StarMap.Galaxy.FactionColor(StarMap.FactionId.Squirrels)
            ? faction : new Color(0.5f, 0.52f, 0.55f);
        var hull = Mat.Color(hullColor, 0.45f, 0.6f);
        var stripe = Mat.Color(faction, 0.5f, 0.2f);
        var glow = Mat.Emissive(new Color(0.2f, 0.55f, 1f), 4f);
        Mat.Box(root, new Vector3(1.1f, 0.6f, 3.4f), Vector3.Zero, hull);
        Mat.Add(root, new PrismMesh { Size = new Vector3(1.1f, 0.6f, 1.4f) }, new Vector3(0, 0, -2.4f), hull, new Vector3(-90, 0, 0));
        Mat.Box(root, new Vector3(4.2f, 0.12f, 1.3f), new Vector3(0, -0.05f, 0.6f), stripe);
        Mat.Box(root, new Vector3(0.12f, 0.9f, 0.9f), new Vector3(0, 0.6f, 1.3f), stripe);
        Mat.Sphere(root, 0.3f, new Vector3(0, 0.05f, 1.8f), glow);
        return root;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (CombatEnemies == null || !_following || !Damage.IsAliveTarget(Target)) return;
        for (int i = 0; i < _ships.Count; i++)
        {
            _shotCooldowns[i] -= (float)delta;
            if (_shotCooldowns[i] > 0) continue;
            var fighter = _ships[i];
            EnemyShip target = null;
            float range = 500f;
            foreach (var enemy in CombatEnemies)
            {
                if (!Damage.IsAliveTarget(enemy)) continue;
                float distance = fighter.GlobalPosition.DistanceTo(enemy.GlobalPosition);
                if (distance < range) { range = distance; target = enemy; }
            }
            if (target == null) continue;
            _shotCooldowns[i] = _rng.RandfRange(1.6f, 2.8f);
            var aim = target.GlobalPosition;
            bool miss = _rng.Randf() < 0.5f;
            if (miss)
            {
                var side = (aim - fighter.GlobalPosition).Normalized().Cross(Vector3.Up).Normalized();
                if (side.LengthSquared() < 0.01f) side = Vector3.Right;
                aim += side * (target.Info.Length * 0.75f + 8f) * (_rng.Randf() < 0.5f ? -1f : 1f);
            }
            var direction = (aim - fighter.GlobalPosition).Normalized();
            var from = fighter.GlobalPosition + direction * 2f;
            var end = from + direction * 600f;
            var hit = Damage.Ray(fighter, from, end, Layers.Enemy | Layers.Ship);
            if (hit.Count > 0)
            {
                end = hit["position"].AsVector3();
                var enemy = Damage.FindInParents<EnemyShip>(hit["collider"].AsGodotObject() as Node);
                if (!miss && Damage.IsAliveTarget(enemy))
                    enemy.TakeDamage(new DamageInfo(12f, DamageType.Normal, fighter, end, direction));
            }
            Fx.Tracer(fighter, from, end, _colors[i].Lightened(0.3f), 0.06f);
            Sfx.Play3D(fighter, "pulse", from, -12f);
        }
    }
}
