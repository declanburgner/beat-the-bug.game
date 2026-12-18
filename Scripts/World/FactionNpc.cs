using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.World;

/// <summary>Faction member. Fights bugs; shoots the player if the faction is hostile; follows when allied.</summary>
public partial class FactionNpc : CharacterBody3D, IDamageable, IInteractable, IHealable
{
    public Settlement Settlement;
    public bool IsLeader;
    public bool IsChef;
    /// <summary>Part of the player's travelling squad: always follows the player and never turns on them.</summary>
    public bool IsTroop;
    public float Health { get; set; } = 90f;
    public float MaxHealth => 90f;
    public System.Action<FactionNpc> OnTrade;
    public void Heal(float amount) { if (IsAlive) Health = Mathf.Min(MaxHealth, Health + amount); }

    Vector3 _home;
    Node3D _target;
    float _shootT, _scanT, _flash;
    StandardMaterial3D _body;
    Node3D _gun;
    Node3D _squirrelHead;
    float _biteAnimation;
    float _strafeT, _strafeSide;
    readonly RandomNumberGenerator _rng = new();

    public Team Team => Team.Neutral;
    public bool IsAlive => Health > 0;
    public string Prompt => OnTrade != null ? "Trade with merchant" : IsLeader ? $"Talk to {Settlement.Name} leader" : "Talk";
    public bool CanInteract => IsAlive && (IsTroop || Settlement.Rel != Relationship.Hostile);
    public float AimHeight => IsSquirrel ? 0.5f : 1.2f;
    public bool Hostile => !IsTroop && Settlement.Rel == Relationship.Hostile;
    bool IsSquirrel => Settlement.Faction == FactionId.Squirrels;

    public override void _Ready()
    {
        _rng.Randomize();
        if (IsSquirrel) _strafeSide = _rng.Randf() < 0.5f ? -1f : 1f;
        _home = GlobalPosition;
        CollisionLayer = Layers.Npc;
        CollisionMask = Layers.World | Layers.Player | Layers.Enemy | Layers.Ship;
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = IsSquirrel ? 0.22f : 0.4f, Height = IsSquirrel ? 0.85f : 1.8f },
            Position = new Vector3(0, IsSquirrel ? 0.425f : 0.9f, 0),
        });
        BuildModel();
        AddToGroup("damageable");
        AddToGroup("bug_targets");
        AddToGroup("npcs");
    }

    void BuildModel()
    {
        if (IsSquirrel)
        {
            BuildSquirrelModel();
            return;
        }
        Color cloth, skin;
        float height = 1f;
        switch (Settlement.Faction)
        {
            case FactionId.Mantari: cloth = new Color(0.3f, 0.35f, 0.55f); skin = new Color(0.55f, 0.65f, 0.75f); height = 1.2f; break;
            default: cloth = new Color(0.25f, 0.4f, 0.6f); skin = new Color(0.85f, 0.7f, 0.55f); break;
        }
        if (IsLeader) cloth = cloth.Lightened(0.3f);
        if (IsChef) cloth = Colors.White;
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
        if (IsLeader) Mat.Box(root, new Vector3(0.5f, 0.06f, 0.4f), new Vector3(0, 1.98f, 0), Mat.Emissive(new Color(1f, 0.85f, 0.3f), 1f));
        if (IsChef)
            BuildChefHat(root, new Vector3(0, 1.96f, 0), 1f);
        if (OnTrade != null) return;
        _gun = new Node3D { Position = new Vector3(0.25f, 1.25f, -0.25f) };
        AddChild(_gun);
        Mat.Box(_gun, new Vector3(0.08f, 0.1f, 0.6f), Vector3.Zero, Mat.Color(new Color(0.15f, 0.15f, 0.15f), 0.5f, 0.6f));
    }

    void BuildSquirrelModel()
    {
        _body = new StandardMaterial3D
        {
            AlbedoColor = IsLeader ? new Color(0.65f, 0.35f, 0.12f) : new Color(0.45f, 0.23f, 0.08f),
            EmissionEnabled = true, Emission = Colors.Black,
        };
        Mat.Sphere(this, 0.26f, new Vector3(0, 0.35f, 0), _body, new Vector3(0.8f, 1f, 1.4f));
        Mat.Sphere(this, 0.23f, new Vector3(0, 0.65f, 0.35f), _body, new Vector3(1f, 1.8f, 1.2f));
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Sphere(this, 0.09f, new Vector3(side * 0.16f, 0.1f, -0.12f), _body, new Vector3(1, 0.65f, 1.5f));
            Mat.Sphere(this, 0.09f, new Vector3(side * 0.16f, 0.1f, 0.2f), _body);
        }
        _squirrelHead = new Node3D { Position = new Vector3(0, 0.62f, -0.26f) };
        AddChild(_squirrelHead);
        Mat.Sphere(_squirrelHead, 0.2f, Vector3.Zero, _body);
        foreach (float side in new[] { -1f, 1f })
        {
            Mat.Sphere(_squirrelHead, 0.07f, new Vector3(side * 0.13f, 0.18f, 0), _body, new Vector3(0.7f, 1.4f, 0.8f));
            Mat.Sphere(_squirrelHead, 0.035f, new Vector3(side * 0.11f, 0.04f, -0.17f), Mat.Color(Colors.Black));
            Mat.Box(_squirrelHead, new Vector3(0.035f, 0.08f, 0.035f), new Vector3(side * 0.025f, -0.08f, -0.2f), Mat.Color(Colors.Ivory));
        }
        if (IsLeader)
            Mat.Box(_squirrelHead, new Vector3(0.2f, 0.04f, 0.15f), Vector3.Up * 0.2f, Mat.Color(new Color(1f, 0.5f, 0.05f)));
        if (IsChef) BuildChefHat(_squirrelHead, Vector3.Up * 0.25f, 0.75f);
    }

    static void BuildChefHat(Node3D parent, Vector3 position, float scale)
    {
        var hat = new Node3D { Name = "ChefHat", Position = position, Scale = Vector3.One * scale };
        parent.AddChild(hat);
        var white = Mat.Color(Colors.White);
        Mat.Cylinder(hat, 0.2f, 0.2f, 0.12f, Vector3.Up * 0.06f, white);
        Mat.Cylinder(hat, 0.24f, 0.18f, 0.28f, Vector3.Up * 0.24f, white);
        for (int i = -1; i <= 1; i++)
            Mat.Sphere(hat, 0.14f, new Vector3(i * 0.12f, 0.4f, 0), white);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        float dt = (float)delta;
        _shootT -= dt;
        _scanT -= dt;
        _flash = Mathf.MoveToward(_flash, 0, dt * 5f);
        _body.Emission = new Color(1, 0.2f, 0.1f) * _flash;
        if (IsSquirrel)
        {
            _biteAnimation = Mathf.MoveToward(_biteAnimation, 0, dt * 5);
            _squirrelHead.Position = new Vector3(0, 0.62f, -0.26f - Mathf.Sin(_biteAnimation * Mathf.Pi) * 0.15f);
        }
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
            if (IsSquirrel)
            {
                _strafeT -= dt;
                if (_strafeT <= 0)
                {
                    _strafeSide = -_strafeSide;
                    _strafeT = _rng.RandfRange(0.5f, 1f);
                }
                var forward = d > 0.01f ? to / d : -GlobalBasis.Z;
                var side = new Vector3(-forward.Z, 0, forward.X);
                float approach = d > 1.7f ? 1f : d < 1f ? -0.7f : 0f;
                move = (forward * approach + side * _strafeSide * 0.85f).Normalized() * 10f;
                if (_shootT <= 0 && _target.GlobalPosition.DistanceTo(GlobalPosition) < 2.2f) Bite();
            }
            else
            {
                if (d > 16f) move = to.Normalized() * 4f;
                else if (d < 5f) move = -to.Normalized() * 2.5f;
                if (_shootT <= 0 && d < 40f) Shoot();
            }
        }
        else if (following)
        {
            var to = player.GlobalPosition - GlobalPosition;
            to.Y = 0;
            if (to.Length() > 5f) { move = to.Normalized() * (IsSquirrel ? (tooFar ? 14f : 10f) : (tooFar ? 9f : 6f)); Face(to, dt); }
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
        if (Main.I?.LevelRoot is HomeShipLevel) return null;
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

    void Bite()
    {
        _shootT = _rng.RandfRange(1.6f, 2.8f);
        _biteAnimation = 1f;
        Sfx.Play3D(this, "squirrel_roar", GlobalPosition, -8f);
        bool allied = IsTroop || Settlement.Rel == Relationship.Allied;
        if (allied && _rng.Randf() < 0.5f) return;
        var aim = _target.GlobalPosition + Vector3.Up * 0.6f;
        if (!Damage.HasLineOfSight(this, GlobalPosition + Vector3.Up * 0.6f, aim)) return;
        if (_target is IDamageable target && target.IsAlive && (target.Team == Team.Bug || (Hostile && target.Team == Team.Player)))
            target.TakeDamage(new DamageInfo(36f, DamageType.Melee, this, aim, -GlobalBasis.Z));
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        if (Main.I?.LevelRoot is HomeShipLevel) return;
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
            if (Hostile && info.Type == DamageType.Fire && (info.Source is PlayerController || info.Source == null))
                Achievements.RecordRoast();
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
        if (OnTrade != null) OnTrade(this);
        else if (IsLeader) Settlement.OnTalk?.Invoke(this);
        else
        {
            string line = IsSquirrel && Settlement.Rel != Relationship.Allied ? "these bug have stolen are nuts. help as get them back!"
                : IsTroop ? "Right behind you, commander."
                : Settlement.Rel == Relationship.Allied ? "We've got your back out there." : "Speak to our leader if you want to help us.";
            PlayerHud.Current?.ShowMessage($"{Settlement.Name}: \"{line}\"", new Color(0.7f, 0.9f, 1f));
        }
    }
}
