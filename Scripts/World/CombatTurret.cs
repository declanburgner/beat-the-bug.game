using System;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

public partial class CombatTurret : StaticBody3D, IDamageable, IHealthStatus, IInteractable
{
    public const float FullHealth = 100f;
    public bool Hostile;
    public float InitialHealth { private get; init; } = FullHealth;
    public float Health { get; private set; } = FullHealth;
    public float MaxHealth => FullHealth;
    public bool IsAlive => Health > 0 && !_pickedUp;
    public Team Team => Hostile ? Team.Bug : Team.Player;
    public string Prompt => $"Control turret / [{InputSetup.Describe("place_turret")}] Pick up";
    public bool CanInteract => !Hostile && IsAlive && _operator == null;
    public event Action<CombatTurret> Destroyed;

    Node3D _head, _muzzle;
    Camera3D _camera;
    PlayerController _operator;
    float _cooldown, _pitch;
    bool _pickedUp;

    public override void _Ready()
    {
        if (!float.IsFinite(InitialHealth) || InitialHealth <= 0f || InitialHealth > FullHealth)
            throw new ArgumentOutOfRangeException(nameof(InitialHealth));
        Health = InitialHealth;
        CollisionLayer = Hostile ? Layers.Enemy : Layers.Npc;
        CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.45f, Height = 1.2f }, Position = Vector3.Up * 0.6f });
        var body = Mat.Color(Hostile ? new Color(0.35f, 0.2f, 0.1f) : new Color(0.2f, 0.35f, 0.5f), 0.5f, 0.3f);
        Mat.Cylinder(this, 0.45f, 0.5f, 0.25f, Vector3.Up * 0.125f, body);
        Mat.Cylinder(this, 0.17f, 0.25f, 0.6f, Vector3.Up * 0.5f, body);
        _head = new Node3D { Position = Vector3.Up * 0.95f };
        AddChild(_head);
        Mat.Sphere(_head, 0.25f, Vector3.Zero, body);
        Mat.Cylinder(_head, 0.07f, 0.09f, 0.7f, new Vector3(0, 0, -0.4f), body, new Vector3(90, 0, 0));
        _muzzle = new Node3D { Position = new Vector3(0, 0, -0.8f) };
        _head.AddChild(_muzzle);
        if (!Hostile)
        {
            _camera = new Camera3D { Position = new Vector3(0, 0.25f, 0.1f), Fov = 80 };
            _head.AddChild(_camera);
            AddToGroup("bug_targets");
        }
        AddToGroup("damageable");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_operator == null || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (e is InputEventMouseMotion motion)
        {
            RotateY(-motion.Relative.X * Settings.MouseSensitivity);
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * Settings.MouseSensitivity, Mathf.DegToRad(-75), Mathf.DegToRad(75));
            _head.Rotation = new Vector3(_pitch, 0, 0);
        }
        else if (e.IsActionPressed("interact"))
        {
            ReleaseControl();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsAlive) return;
        _cooldown -= (float)delta;
        if (_operator != null)
        {
            if (!_operator.IsAlive) { ReleaseControl(); return; }
            if (Input.MouseMode == Input.MouseModeEnum.Captured && Input.IsActionPressed("fire") && _cooldown <= 0)
            {
                _cooldown = 1f;
                FirePulse(-_camera.GlobalBasis.Z);
            }
            return;
        }
        if (_cooldown > 0) return;
        Node3D target = null;
        float nearest = 45f;
        foreach (var node in GetTree().GetNodesInGroup(Hostile ? "bug_targets" : "damageable"))
        {
            if (node is not Node3D candidate || node is not IDamageable damageable || !damageable.IsAlive) continue;
            if (Hostile ? damageable.Team != Team.Player && candidate is not FactionNpc
                : candidate is not BugBase && candidate is not CombatTurret { Hostile: true }) continue;
            var point = TargetPoint(candidate);
            float distance = _muzzle.GlobalPosition.DistanceTo(point);
            if (distance >= nearest || !Damage.HasLineOfSight(this, _muzzle.GlobalPosition, point)) continue;
            nearest = distance;
            target = candidate;
        }
        if (target == null) return;
        var aim = TargetPoint(target);
        var direction = (aim - _head.GlobalPosition).Normalized();
        if (direction.LengthSquared() < 0.01f) return;
        _head.LookAt(aim, Mathf.Abs(direction.Y) > 0.95f ? Vector3.Right : Vector3.Up);
        direction = (aim - _muzzle.GlobalPosition).Normalized();
        if (Hostile)
        {
            _cooldown = 4f;
            BugProjectile.Spawn(this, _muzzle.GlobalPosition, direction * 32f, false, 5f, null);
            Sfx.Play3D(this, "spit", _muzzle.GlobalPosition, -6f);
        }
        else
        {
            _cooldown = 2f;
            FirePulse(direction);
        }
    }

    static Vector3 TargetPoint(Node3D target) => target switch
    {
        BugSpawner => target.GlobalPosition + Vector3.Up * 2f,
        BugBase bug => target.GlobalPosition + Vector3.Up * (0.95f * bug.Stats.Scale),
        CombatTurret => target.GlobalPosition + Vector3.Up * 0.6f,
        _ => Damage.AimPoint(target),
    };

    void FirePulse(Vector3 direction)
    {
        var start = _muzzle.GlobalPosition;
        var end = start + direction * 90f;
        var hit = Damage.Ray(this, start, end, Layers.World | Layers.Enemy | Layers.Npc | Layers.Ship, GetRid());
        if (hit.Count > 0)
        {
            end = hit["position"].AsVector3();
            var damageable = Damage.FindInParents<IDamageable>(hit["collider"].AsGodotObject() as Node);
            if (damageable is { Team: Team.Bug, IsAlive: true })
                damageable.TakeDamage(new DamageInfo(14f, DamageType.Normal, this, end, direction));
        }
        Fx.Tracer(this, start, end, new Color(0.4f, 0.9f, 1f), 0.08f, 0.15f);
        Sfx.Play3D(this, "pulse", start, -6f);
    }

    public void Interact(PlayerController player)
    {
        if (!CanInteract || !player.IsAlive || !player.InputEnabled) return;
        _operator = player;
        _operator.Weapons.StopFiring();
        _operator.InputEnabled = false;
        _operator.ClearInteractionFocus();
        _pitch = _head.Rotation.X;
        Rotation = new Vector3(0, _head.GlobalRotation.Y, 0);
        _head.Rotation = new Vector3(_pitch, 0, 0);
        _camera.MakeCurrent();
        PlayerHud.Current?.ShowHint("Turret control: mouse to aim, fire to shoot (1 second cooldown), E to exit.", 6f);
    }

    void ReleaseControl()
    {
        if (_operator == null) return;
        if (GodotObject.IsInstanceValid(_operator))
        {
            _operator.InputEnabled = _operator.IsAlive;
            _operator.MakeCameraCurrent();
        }
        _operator = null;
    }

    public override void _ExitTree() => ReleaseControl();

    public bool TryPickUp(GameState state)
    {
        if (!CanInteract) return false;
        state.RecoverTurret(Health);
        _pickedUp = true;
        RemoveFromGroup("damageable");
        RemoveFromGroup("bug_targets");
        CollisionLayer = 0;
        QueueFree();
        return true;
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive || (!Hostile && info.Source is PlayerController)) return;
        Health = Mathf.Max(0, Health - info.Amount);
        if (IsAlive) return;
        ReleaseControl();
        RemoveFromGroup("damageable");
        RemoveFromGroup("bug_targets");
        CollisionLayer = 0;
        Fx.Explosion(this, GlobalPosition + Vector3.Up, 0.4f);
        Destroyed?.Invoke(this);
        QueueFree();
    }

    public void ApplyDot(DamageType type, float dps, float duration) { }
}
