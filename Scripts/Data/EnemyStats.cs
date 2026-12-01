using Godot;

namespace BeatTheBug.Data;

[GlobalClass]
public partial class EnemyStats : Resource
{
    [Export] public string Id { get; set; } = "";
    [Export] public string DisplayName { get; set; } = "";
    [Export] public float MaxHealth { get; set; } = 50f;
    [Export] public float MoveSpeed { get; set; } = 4f;
    [Export] public float Damage { get; set; } = 10f;
    [Export] public float AttackRange { get; set; } = 1.8f;
    [Export] public float AttackCooldown { get; set; } = 1.2f;
    [Export] public float DetectRange { get; set; } = 25f;
    [Export] public float Scale { get; set; } = 1f;
    [Export] public int MaxMolts { get; set; } = 0;
    [Export] public float MoltCooldown { get; set; } = 6f;
    [Export] public float CommandRadius { get; set; } = 15f;
    [Export] public float SpecialCooldown { get; set; } = 4f;
    [Export] public float SpecialRange { get; set; } = 35f;
    [Export] public float SpecialDamage { get; set; } = 10f;
}
