using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using Godot;

namespace BeatTheBug.World;

public partial class TrainingDummy : StaticBody3D, IDamageable, IHealthStatus
{
    public float Health { get; private set; } = 22f;
    public float MaxHealth => 22f;
    public bool IsAlive => Health > 0;
    public Team Team => Team.Neutral;
    float _resetT, _dotT, _dotDps;
    Node3D _model;

    public override void _Ready()
    {
        CollisionLayer = Layers.Enemy;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.4f, Height = 1.8f },
            Position = Vector3.Up,
        });
        var rig = BugVisuals.Build(this, new BugLook { Wings = true, Pinchers = true, Thin = 0.75f }, 0.8f);
        _model = rig.Root;
        var straw = Mat.Color(new Color(0.75f, 0.58f, 0.22f), 1f);
        ApplyStraw(_model, straw);
        var wood = Mat.Color(new Color(0.3f, 0.18f, 0.07f));
        Mat.Cylinder(this, 0.07f, 0.07f, 1.9f, new Vector3(0, 0.95f, 0.15f), wood);
        Mat.Box(this, new Vector3(1.2f, 0.12f, 0.6f), Vector3.Up * 0.06f, wood);
        for (int i = 0; i < 6; i++)
            Mat.Box(this, new Vector3(0.4f, 0.025f, 0.38f), new Vector3(0, 0.85f + i * 0.12f, 0),
                Mat.Color(new Color(0.4f, 0.28f, 0.1f)));
        AddChild(new Label3D
        {
            Text = "STRAW WHIMP\nResets after defeat - no score", Position = Vector3.Up * 2.4f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 26,
        });
        AddToGroup("damageable");
    }

    static void ApplyStraw(Node node, Material material)
    {
        if (node is MeshInstance3D mesh) mesh.MaterialOverride = material;
        foreach (var child in node.GetChildren()) ApplyStraw(child, material);
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        Health = Mathf.Max(0, Health - info.Amount);
        PlayerHud.Current?.ShowMessage($"Straw Whimp: {info.Amount:0.#} damage | {Health:0.#}/{MaxHealth:0} health");
        if (!IsAlive)
        {
            _resetT = 2f;
            _dotT = _dotDps = 0;
            _model.Rotation = new Vector3(-Mathf.Pi / 2, 0, 0);
        }
    }

    public void ApplyDot(DamageType type, float dps, float duration)
    {
        if (!IsAlive) return;
        _dotDps = Mathf.Max(_dotDps, dps);
        _dotT = Mathf.Max(_dotT, duration);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (!IsAlive)
        {
            _resetT -= dt;
            if (_resetT <= 0)
            {
                Health = MaxHealth;
                _model.Rotation = Vector3.Zero;
            }
        }
        else if (_dotT > 0)
        {
            float damage = _dotDps * Mathf.Min(dt, _dotT);
            _dotT = Mathf.Max(0, _dotT - dt);
            if (_dotT <= 0) _dotDps = 0;
            TakeDamage(new DamageInfo(damage, DamageType.Poison, null));
        }
    }
}
