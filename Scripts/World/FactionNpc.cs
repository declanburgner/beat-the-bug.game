using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.World;

/// <summary>Faction member. Fights bugs; shoots the player if the faction is hostile; follows when allied.</summary>
public partial class FactionNpc : CharacterBody3D, IDamageable, IInteractable
{
    public Settlement Settlement;
    public bool IsLeader;
    /// <summary>Part of the player's travelling squad: always follows the player and never turns on them.</summary>
    public bool IsTroop;
    public float Health = 90f;

    Vector3 _home;
    Node3D _target;
    float _shootT, _scanT, _flash;
    StandardMaterial3D _body;
    Node3D _gun;
    readonly RandomNumberGenerator _rng = new();

    public Team Team => Team.Neutral;
    public bool IsAlive => Health > 0;
    public string Prompt => IsLeader ? $"Talk to {Settlement.Name} leader" : "Talk";
    public bool CanInteract => IsAlive && (IsTroop || Settlement.Rel != Relationship.Hostile);
    bool Hostile => !IsTroop && Settlement.Rel == Relationship.Hostile;

    public override void _Ready()
    {
        _rng.Randomize();
        _home = GlobalPosition;
        CollisionLayer = Layers.Npc;
        CollisionMask = Layers.World | Layers.Player | Layers.Enemy | Layers.Ship;
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.4f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) });
        BuildModel();
        AddToGroup("damageable");
        AddToGroup("bug_targets");
        AddToGroup("npcs");
    }

    void BuildModel()
    {
        Color cloth, skin;
        float height = 1f;
        switch (Settlement.Faction)
        {
            case FactionId.Mantari: cloth = new Color(0.3f, 0.35f, 0.55f); skin = new Color(0.55f, 0.65f, 0.75f); height = 1.2f; break;
            case FactionId.Scavengers: cloth = new Color(0.75f, 0.4f, 0.1f); skin = new Color(0.8f, 0.65f, 0.5f); break;
            default: cloth = new Color(0.25f, 0.4f, 0.6f); skin = new Color(0.85f, 0.7f, 0.55f); break;
        }
        if (IsLeader) cloth = cloth.Lightened(0.3f);
        _body = new StandardMaterial3D { AlbedoColor = cloth, EmissionEnabled = true, Emission = Colors.Black };
        var root = new Node3D { Scale = new Vector3(1, height, 1) };
        AddChild(root);
        Mat.Capsule(root, 0.1f, 0.9f, new Vector3(-0.13f, 0.45f, 0), _body);
        Mat.Capsule(root, 0.1f, 0.9f, new Vector3(0.13f, 0.45f, 0), _body);
        Mat.Capsule(root, 0.25f, 0.8f, new Vector3(0, 1.25f, 0), _body);
        Mat.Sphere(root, 0.17f, new Vector3(0, 1.8f, 0), Mat.Color(skin));
        if (Settlement.Faction == FactionId.Mantari)
        {
            Mat.Sphere(root, 0.06f, new Vector3(-0.07f, 1.83f, -0.14f), Mat.Color(Colors.Black, 0.1f));
            Mat.Sphere(root, 0.06f, new Vector3(0.07f, 1.83f, -0.14f), Mat.Color(Colors.Black, 0.1f));
        }
        else if (Settlement.Faction == FactionId.Scavengers)
            Mat.Box(root, new Vector3(0.3f, 0.12f, 0.1f), new Vector3(0, 1.8f, -0.14f), Mat.Emissive(new Color(1f, 0.3f, 0.1f), 1.5f));
        if (IsLeader) Mat.Box(root, new Vector3(0.5f, 0.06f, 0.4f), new Vector3(0, 1.98f, 0), Mat.Emissive(new Color(1f, 0.85f, 0.3f), 1f));
        _gun = new Node3D { Position = new Vector3(0.25f, 1.25f, -0.25f) };
        AddChild(_gun);
        Mat.Box(_gun, new Vector3(0.08f, 0.1f, 0.6f), Vector3.Zero, Mat.Color(new Color(0.15f, 0.15f, 0.15f), 0.5f, 0.6f));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        float dt = (float)delta;
        _shootT -= dt;
        _scanT -= dt;
        _flash = Mathf.MoveToward(_flash, 0, dt * 5f);
        _body.Emission = new Color(1, 0.2f, 0.1f) * _flash;
        if (_scanT <= 0) { _scanT = 0.4f; _target = PickTarget(); }

        var v = Velocity;
        if (!IsOnFloor()) v.Y -= 16f * dt;
        Vector3 move = Vector3.Zero;
        var player = GetTree().GetFirstNodeInGroup("player") as PlayerController;
        bool following = player != null && (IsTroop || (Settlement.FightersFollowing && !IsLeader && Settlement.Rel == Relationship.Allied));
        // Followers break off a fight rather than lose the player.
        bool tooFar = following && player.GlobalPosition.DistanceTo(GlobalPosition) > 28f;

        if (!tooFar && _target != null && Damage.IsAliveTarget(_target))
        {
            var to = _target.GlobalPosition - GlobalPosition;
            to.Y = 0;
            Face(to, dt);
            float d = to.Length();
            if (d > 16f) move = to.Normalized() * 4f;
            else if (d < 5f) move = -to.Normalized() * 2.5f;
            if (_shootT <= 0 && d < 40f) Shoot();
        }
        else if (following)
        {
            var to = player.GlobalPosition - GlobalPosition;
            to.Y = 0;
            if (to.Length() > 5f) { move = to.Normalized() * (tooFar ? 9f : 6f); Face(to, dt); }
            if (tooFar && player.GlobalPosition.DistanceTo(GlobalPosition) > 90f)
                GlobalPosition = player.GlobalPosition + player.GlobalBasis.Z * 4f + new Vector3(_rng.RandfRange(-3, 3), 1f, _rng.RandfRange(-3, 3));
        }
        else
        {
            var to = _home - GlobalPosition;
            to.Y = 0;
            if (to.Length() > 2f) { move = to.Normalized() * 2.5f; Face(to, dt); }
            else if (player != null && player.GlobalPosition.DistanceTo(GlobalPosition) < 6f) Face(player.GlobalPosition - GlobalPosition, dt);
        }
        v.X = move.X;
        v.Z = move.Z;
        Velocity = v;
        MoveAndSlide();
    }

    Node3D PickTarget()
    {
        if (Hostile)
        {
            var p = GetTree().GetFirstNodeInGroup("player") as PlayerController;
            if (p != null && p.IsAlive && p.GlobalPosition.DistanceTo(GlobalPosition) < 38f) return p;
        }
        Node3D best = null;
        float bestD = 32f;
        foreach (var n in GetTree().GetNodesInGroup("bugs"))
        {
            if (n is not BugBase b || !b.IsAlive) continue;
            float d = b.GlobalPosition.DistanceTo(GlobalPosition);
            if (d < bestD) { best = b; bestD = d; }
        }
        return best;
    }

    void Face(Vector3 dir, float dt)
    {
        dir.Y = 0;
        if (dir.LengthSquared() < 0.001f) return;
        Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, Mathf.Atan2(-dir.X, -dir.Z), Mathf.Min(1, dt * 6)), 0);
    }

    void Shoot()
    {
        bool allied = IsTroop || Settlement.Rel == Relationship.Allied;
        _shootT = _rng.RandfRange(0.8f, 1.4f) * (allied ? 2f : 1f);
        bool miss = allied && _rng.Randf() < 0.5f;
        var from = _gun.GlobalPosition;
        var aim = Damage.AimPoint(_target);
        if (miss)
        {
            var side = (aim - from).Normalized().Cross(Vector3.Up).Normalized();
            if (side.LengthSquared() < 0.01f) side = Vector3.Right;
            aim += side * (_rng.Randf() < 0.5f ? -6f : 6f);
        }
        else if (!allied)
            aim += new Vector3(_rng.RandfRange(-0.6f, 0.6f), _rng.RandfRange(-0.4f, 0.4f), _rng.RandfRange(-0.6f, 0.6f));
        var dir = (aim - from).Normalized();
        var end = from + dir * 60f;
        var hit = Damage.Ray(this, from, end, Layers.World | Layers.Player | Layers.Enemy | Layers.Projectile, GetRid());
        if (hit.Count > 0)
        {
            end = hit["position"].AsVector3();
            var d = Damage.FindInParents<IDamageable>(hit["collider"].AsGodotObject() as Node);
            if (!miss && d != null && d.IsAlive && d.Team != Team.Neutral && (d.Team != Team.Player || Hostile))
                d.TakeDamage(new DamageInfo(d.Team == Team.Player ? 6f : 12f, DamageType.Normal, this, end, dir));
        }
        Fx.Tracer(this, from, end, new Color(1f, 0.5f, 0.3f), 0.025f);
        Sfx.Play3D(this, "pulse", from, -6f);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        // Squad troops shrug off friendly fire.
        if (IsTroop && info.Source is PlayerController) return;
        Health -= info.Amount;
        _flash = 1f;
        if (!IsTroop && info.Source is PlayerController && Settlement.Rel != Relationship.Hostile)
            Settlement.SetRelationship(Relationship.Hostile, "you attacked them");
        if (Health <= 0)
        {
            Health = 0;
            if (IsTroop)
            {
                Main.State?.AddTroops((int)Settlement.Faction, -1);
                PlayerHud.Current?.ShowMessage($"A {Settlement.Name} trooper has fallen", new Color(1f, 0.6f, 0.4f));
            }
            RemoveFromGroup("damageable");
            RemoveFromGroup("bug_targets");
            Settlement.Members.Remove(this);
            Fx.Burst(this, GlobalPosition + Vector3.Up, new Color(0.6f, 0.1f, 0.1f), 16, 4f, 0.05f, 0.6f);
            Sfx.Play3D(this, "hurt", GlobalPosition, 0f);
            var tw = CreateTween();
            tw.TweenProperty(this, "rotation:x", Mathf.Pi / 2, 0.5);
            tw.TweenInterval(4.0);
            tw.TweenCallback(Callable.From(QueueFree));
        }
    }

    public void ApplyDot(DamageType type, float dps, float duration)
    {
        // Only the player uses fire, so troops don't burn from your flamethrower.
        if (IsTroop && type == DamageType.Fire) return;
        TakeDamage(new DamageInfo(dps * 0.5f, type, null));
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract) return;
        if (IsLeader) Settlement.OnTalk?.Invoke(this);
        else
        {
            string line = IsTroop ? "Right behind you, commander."
                : Settlement.Rel == Relationship.Allied ? "We've got your back out there." : "Speak to our leader if you want to help us.";
            PlayerHud.Current?.ShowMessage($"{Settlement.Name}: \"{line}\"", new Color(0.7f, 0.9f, 1f));
        }
    }
}
