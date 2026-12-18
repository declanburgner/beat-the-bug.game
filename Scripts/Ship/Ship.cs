using System;
using BeatTheBug.Core;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.Ship;

/// <summary>The player's ship: hull, turret, retractable landing legs, cockpit camera, boarding hatch.</summary>
public partial class Ship : AnimatableBody3D, IDamageable, IHealthStatus
{
    public const float LegClearance = 2.3f;

    public Camera3D CockpitCamera { get; private set; }
    public Node3D CameraPivot { get; private set; }
    public bool LegsDeployed { get; private set; }
    public float LegProgress { get; private set; }
    public Vector3 Velocity { get; set; }
    public float TurretHeat { get; private set; }
    public bool TurretOverheated { get; private set; }
    public Action OnBoard;

    public Team Team => Team.Player;
    public float Health => Main.State?.ShipHull ?? 100f;
    public float MaxHealth => Main.State?.ShipMaxHull ?? 100f;
    public bool IsAlive => Main.State == null || Main.State.ShipHull > 0;

    readonly Node3D[] _legs = new Node3D[3];
    Node3D _turret, _muzzle;
    ShipHatch _hatch;
    CpuParticles3D _reentry, _thrust;
    float _turretCd, _hitSfxT;

    public override void _Ready()
    {
        SyncToPhysics = false;
        CollisionLayer = Layers.Ship;
        CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(3.6f, 2f, 10f) } });
        BuildModel();

        CameraPivot = new Node3D { Position = new Vector3(0, 0.75f, -3.6f) };
        AddChild(CameraPivot);
        CockpitCamera = new Camera3D { Fov = 85, Near = 0.05f, Far = 6000f };
        CameraPivot.AddChild(CockpitCamera);

        _hatch = new ShipHatch { Ship = this, Position = new Vector3(-2.1f, -0.2f, 0.5f) };
        AddChild(_hatch);
        SetLegs(false, true);
    }

    public static void BuildHull(Node3D parent)
    {
        var hull = Mat.Color(new Color(0.55f, 0.58f, 0.62f), 0.4f, 0.6f);
        var dark = Mat.Color(new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.5f);
        var stripe = Mat.Color(new Color(0.8f, 0.45f, 0.1f), 0.5f, 0.2f);
        var glass = Mat.Transparent(new Color(0.3f, 0.7f, 0.9f, 0.35f));
        var glow = Mat.Emissive(new Color(0.3f, 0.7f, 1f), 4f);

        Mat.Box(parent, new Vector3(3.2f, 1.6f, 7f), new Vector3(0, 0, 0.8f), hull);
        Mat.Add(parent, new PrismMesh { Size = new Vector3(3.2f, 1.6f, 2.6f) }, new Vector3(0, 0, -3.95f), hull, new Vector3(-90, 0, 0));
        Mat.Sphere(parent, 0.9f, new Vector3(0, 0.75f, -3.3f), glass, new Vector3(1.1f, 0.6f, 1.6f));
        Mat.Box(parent, new Vector3(9f, 0.25f, 2.6f), new Vector3(0, -0.1f, 1.8f), hull);
        Mat.Box(parent, new Vector3(9.05f, 0.27f, 0.3f), new Vector3(0, -0.1f, 0.9f), stripe);
        Mat.Box(parent, new Vector3(0.25f, 1.8f, 1.8f), new Vector3(0, 1.4f, 3.4f), hull);
        for (int i = -1; i <= 1; i += 2)
        {
            Mat.Cylinder(parent, 0.5f, 0.6f, 1.6f, new Vector3(i * 1.1f, 0, 4.6f), dark, new Vector3(90, 0, 0));
            Mat.Cylinder(parent, 0.42f, 0.42f, 0.05f, new Vector3(i * 1.1f, 0, 5.42f), glow, new Vector3(90, 0, 0));
        }
    }

    void BuildModel()
    {
        BuildHull(this);
        var dark = Mat.Color(new Color(0.2f, 0.22f, 0.25f), 0.5f, 0.5f);
        _thrust = new CpuParticles3D
        {
            Amount = 40, Lifetime = 0.4f, Position = new Vector3(0, 0, 5.5f), Direction = new Vector3(0, 0, 1), Spread = 8f,
            InitialVelocityMin = 8f, InitialVelocityMax = 12f, Gravity = Vector3.Zero, LocalCoords = true,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(1.2f, 0.3f, 0.1f),
            Mesh = new QuadMesh { Size = new Vector2(0.5f, 0.5f), Material = Mat.Particle(true) }, Color = new Color(0.4f, 0.7f, 1f, 0.8f),
            Emitting = false,
        };
        AddChild(_thrust);

        _turret = new Node3D { Position = new Vector3(0, -1.0f, -3.2f) };
        AddChild(_turret);
        Mat.Sphere(_turret, 0.35f, Vector3.Zero, dark);
        Mat.Cylinder(_turret, 0.07f, 0.07f, 1.2f, new Vector3(0, 0, -0.6f), dark, new Vector3(90, 0, 0));
        _muzzle = new Node3D { Position = new Vector3(0, 0, -1.25f) };
        _turret.AddChild(_muzzle);

        var legPos = new[] { new Vector3(-1.5f, -0.8f, 2f), new Vector3(1.5f, -0.8f, 2f), new Vector3(0, -0.8f, -2.6f) };
        for (int i = 0; i < 3; i++)
        {
            _legs[i] = new Node3D { Position = legPos[i] };
            AddChild(_legs[i]);
            Mat.Cylinder(_legs[i], 0.1f, 0.14f, 1.4f, new Vector3(0, -0.7f, 0), dark);
            Mat.Cylinder(_legs[i], 0.35f, 0.4f, 0.1f, new Vector3(0, -1.45f, 0), dark);
        }

        _reentry = new CpuParticles3D
        {
            Amount = 120, Lifetime = 0.5f, Position = new Vector3(0, 0, -5.5f), Direction = new Vector3(0, 0, 1), Spread = 35f,
            InitialVelocityMin = 20f, InitialVelocityMax = 35f, Gravity = Vector3.Zero, LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 2f,
            Mesh = new QuadMesh { Size = new Vector2(0.6f, 0.6f), Material = Mat.Particle(true) }, Color = new Color(1f, 0.5f, 0.15f, 0.8f),
            Emitting = false,
        };
        AddChild(_reentry);
    }

    public void SetLegs(bool extended, bool instant)
    {
        LegsDeployed = extended;
        float target = extended ? 1f : 0f;
        if (instant)
        {
            LegProgress = target;
            ApplyLegs();
            return;
        }
        Sfx.Play3D(this, "legs", GlobalPosition, 4f, 0f);
        var tw = CreateTween();
        tw.TweenMethod(Callable.From<float>(v => { LegProgress = v; ApplyLegs(); }), LegProgress, target, 1.0);
    }

    void ApplyLegs()
    {
        for (int i = 0; i < 3; i++)
        {
            float fold = (1f - LegProgress) * Mathf.Pi / 2 * (i == 2 ? 1 : -1);
            _legs[i].Rotation = new Vector3(fold, 0, 0);
        }
    }

    public void SetReentry(float intensity)
    {
        _reentry.Emitting = intensity > 0.05f;
        _reentry.SpeedScale = Mathf.Lerp(0.5f, 1.5f, Mathf.Clamp(intensity, 0f, 1f));
    }

    public void SetThrust(bool on) => _thrust.Emitting = on;

    public void SetHatchEnabled(bool on) => _hatch.Enabled = on;

    public void AimTurret(Vector3 globalDir)
    {
        if (globalDir.LengthSquared() < 0.01f) return;
        var up = Mathf.Abs(globalDir.Normalized().Dot(GlobalBasis.Y)) > 0.95f ? GlobalBasis.Z : GlobalBasis.Y;
        _turret.LookAt(_turret.GlobalPosition + globalDir, up);
    }

    public void UpdateTurret(float dt, bool firing, Vector3 dir, bool bombardment = false)
    {
        _turretCd -= dt;
        AimTurret(dir);
        if (firing && !TurretOverheated && _turretCd <= 0)
        {
            _turretCd = 0.1f;
            TurretHeat += 0.07f;
            if (TurretHeat >= 1f) { TurretHeat = 1f; TurretOverheated = true; }
            FireTurret(dir, bombardment);
        }
        else if (!firing || TurretOverheated)
        {
            TurretHeat = Mathf.Max(0, TurretHeat - dt * 0.45f);
            if (TurretOverheated && TurretHeat < 0.25f) TurretOverheated = false;
        }
    }

    void FireTurret(Vector3 dir, bool bombardment)
    {
        var from = CockpitCamera.GlobalPosition;
        var end = from + dir * (bombardment ? 3000f : 600f);
        var hit = Damage.Ray(this, from, end, Layers.World | Layers.Enemy | Layers.Projectile | Layers.Npc, GetRid());
        if (hit.Count > 0)
        {
            end = hit["position"].AsVector3();
            var d = Damage.FindInParents<IDamageable>(hit["collider"].AsGodotObject() as Node);
            float mul = Main.State?.TurretDamageMul ?? 1f;
            if (d != null && d.IsAlive) d.TakeDamage(new DamageInfo(22f * mul, DamageType.Normal, this, end, dir));
            else Fx.Burst(this, end, new Color(0.9f, 0.7f, 0.4f), 8, 6f, 0.1f, 0.6f);
            if (bombardment)
            {
                var terrain = Damage.FindInParents<World.Terrain>(hit["collider"].AsGodotObject() as Node);
                if (terrain != null)
                {
                    const float radius = 15f * 0.3048f;
                    Fx.CraterExplosion(this, terrain, end, radius);
                }
            }
        }
        Fx.Tracer(this, _muzzle.GlobalPosition, end, new Color(1f, 0.85f, 0.4f), 0.08f);
        Sfx.Play2D(this, "turret", -6f);
    }

    public void TakeDamage(DamageInfo info)
    {
        var s = Main.State;
        if (s == null || s.ShipHull <= 0) return;
        s.ShipHull = Mathf.Max(0, s.ShipHull - info.Amount);
        _hitSfxT -= 0.3f;
        Sfx.Play3D(this, "hit", GlobalPosition, 2f);
        Fx.Burst(this, info.Point == Vector3.Zero ? GlobalPosition : info.Point, new Color(1f, 0.7f, 0.3f), 10, 5f, 0.06f, 0.4f, true);
        PlayerHud.Current?.ShowMessage($"Ship hit! Hull {s.ShipHull:0}%", new Color(1f, 0.5f, 0.3f));
        if (s.ShipHull <= 0)
        {
            Fx.Explosion(this, GlobalPosition, 3f);
            Sfx.Play3D(this, "explosion", GlobalPosition, 6f);
            Main.I.GameOver("Your ship was destroyed.");
        }
    }

    public void ApplyDot(DamageType type, float dps, float duration) { }

    /// <summary>Lift off vertically then call done.</summary>
    public void TakeOff(Action done)
    {
        SetHatchEnabled(false);
        SetThrust(true);
        Sfx.Play3D(this, "rumble", GlobalPosition, 4f, 0f);
        CockpitCamera.MakeCurrent();
        SetLegs(false, false);
        var tw = CreateTween();
        tw.TweenProperty(this, "position", Position + Vector3.Up * 12f, 1.5).SetTrans(Tween.TransitionType.Sine);
        tw.TweenProperty(this, "rotation", new Vector3(Mathf.DegToRad(35), Rotation.Y, 0), 0.8);
        tw.TweenProperty(this, "position", Position + Vector3.Up * 160f + GlobalBasis.Z * -120f, 2.2).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tw.TweenCallback(Callable.From(done));
    }
}
