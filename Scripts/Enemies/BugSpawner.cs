using System;
using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Enemies;

public enum SpawnerTier { Yellow = 1, Green = 2, Red = 3 }

public partial class BugSpawner : BugBase
{
    public const int LivingLimit = 5;
    public SpawnerTier Tier { get; init; } = SpawnerTier.Yellow;
    public float SpawnInterval => Tier == SpawnerTier.Yellow ? 5f : Tier == SpawnerTier.Green ? 2f : 1f;
    public float ScoreReward => Tier == SpawnerTier.Yellow ? 30f : Tier == SpawnerTier.Green ? 45f : 60f;
    Color TowerColor => Tier == SpawnerTier.Yellow ? Colors.Yellow : Tier == SpawnerTier.Green ? BugVisuals.EyeGreen : Colors.Red;
    int WhimpThreshold => Tier == SpawnerTier.Yellow ? 75 : Tier == SpawnerTier.Green ? 54 : 15;
    int LargeThreshold => Tier == SpawnerTier.Yellow ? 100 : Tier == SpawnerTier.Green ? 99 : 90;
    public event Action<BugBase> Spawned;
    readonly List<BugBase> _brood = new();
    float _spawnT;
    float _ruinT;

    public int LivingCount => _brood.Count;
    public bool HasCapacity => IsAlive && LivingCount < LivingLimit;
    protected override string StatsId => Tier switch
    {
        SpawnerTier.Yellow => "spawner_yellow",
        SpawnerTier.Green => "spawner_green",
        SpawnerTier.Red => "spawner_red",
        _ => throw new ArgumentOutOfRangeException(nameof(Tier)),
    };
    protected override BugLook Look => new();

    public override void _Ready()
    {
        base._Ready();
        _spawnT = SpawnInterval;
        AddChild(new Label3D
        {
            Text = $"LEVEL {(int)Tier} {Tier.ToString().ToUpperInvariant()} TOWER", Position = Vector3.Up * 4.5f,
            Modulate = TowerColor,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 32,
        });
    }

    protected override void BuildCollision(float scale)
    {
        AddChild(new CollisionShape3D
        {
            Shape = new CylinderShape3D { Radius = 1.2f, Height = 4f },
            Position = Vector3.Up * 2f,
        });
    }

    protected override BugRig BuildModel(float scale)
    {
        var skin = new StandardMaterial3D
        {
            AlbedoColor = TowerColor.Darkened(0.5f),
            Metallic = 0.5f, Roughness = 0.65f, EmissionEnabled = true, Emission = Colors.Black,
        };
        var root = new Node3D();
        AddChild(root);
        Mat.Cylinder(root, 1.2f, 1.2f, 0.5f, Vector3.Up * 0.25f, skin);
        Mat.Cylinder(root, 0.9f, 1f, 3f, Vector3.Up * 2f, skin);
        Mat.Cylinder(root, 1.2f, 1.2f, 0.5f, Vector3.Up * 3.75f, skin);
        var glow = Mat.Emissive(TowerColor, 2f);
        foreach (float height in new[] { 0.65f, 2f, 3.35f })
            Mat.Cylinder(root, 1.02f, 1.02f, 0.12f, Vector3.Up * height, glow);
        return new BugRig { Root = root, Skin = skin };
    }

    protected override void Think(float dt) => Stop();

    protected override void ApplyMovement(float dt) => Velocity = Vector3.Zero;

    protected override void UpdateDeath(float dt)
    {
        _ruinT += dt;
        if (_ruinT > 6f) QueueFree();
    }

    protected virtual int RollSpawn() => Rng.RandiRange(0, 99);
    protected virtual bool RollRangedWhimp() => Rng.RandiRange(0, 1) == 0;

    protected override void UpdateSpecial(float dt)
    {
        if (Target == null || !Damage.IsAliveTarget(Target) || DistTo(Target) > Stats.DetectRange) return;
        _spawnT = Mathf.Max(0, _spawnT - dt);
        if (_spawnT > 0 || !HasCapacity) return;
        _spawnT = SpawnInterval;
        int roll = RollSpawn();
        if (roll >= LargeThreshold && _brood.Exists(b => b is LargeBug)) return;
        BugBase bug = roll < WhimpThreshold
            ? RollRangedWhimp() ? new RangedWhimp() : new Whimp()
            : roll < LargeThreshold ? new MidBug() : new LargeBug();
        float angle = Rng.RandfRange(0, Mathf.Tau);
        var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 2.5f;
        bug.Position = Position + offset + Vector3.Up * (bug is Whimp ? 2f : 0.5f);
        bug.PatrolRadius = PatrolRadius;
        Track(bug);
        GetParent().AddChild(bug);
        Sfx.Play3D(this, "shed", GlobalPosition, -4f);
    }

    public void Track(BugBase bug)
    {
        bug.Spawner = this;
        _brood.Add(bug);
        bug.Died += b => _brood.Remove(b);
        Spawned?.Invoke(bug);
    }
}
