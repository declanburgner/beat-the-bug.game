using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.Player;

public partial class PlayerController : CharacterBody3D, IDamageable, IHealable
{
    const float StandHeight = 1.8f, CrouchHeight = 1.1f;
    const float WalkSpeed = 5.5f, SprintSpeed = 9f, CrouchSpeed = 2.6f, Gravity = 16f;
    // Jump height is proportional to launch velocity squared.
    static readonly float JumpVelocity = 6f * Mathf.Sqrt(3f);

    public Camera3D Camera { get; private set; }
    public Node3D Head { get; private set; }
    public PlayerWeapons Weapons { get; private set; }
    public PetFollower Pet { get; private set; }
    public float Health { get; set; } = 100f;
    public float MaxHealth { get; set; } = 100f;
    public bool InputEnabled { get; set; } = true;
    public bool PoisonActive => _poisonT > 0;

    public Team Team => Team.Player;
    public bool IsAlive => Health > 0;

    CapsuleShape3D _capsule;
    CollisionShape3D _shape;
    float _pitch, _poisonDps, _poisonT, _hurtSfxT, _stepT;
    IInteractable _focus;
    IHealable _healFocus;
    IHealthStatus _healthFocus;

    public override void _Ready()
    {
        CollisionLayer = Layers.Player;
        CollisionMask = Layers.World | Layers.Enemy | Layers.Ship | Layers.Npc;
        _capsule = new CapsuleShape3D { Radius = 0.4f, Height = StandHeight };
        _shape = new CollisionShape3D { Shape = _capsule, Position = new Vector3(0, StandHeight / 2, 0) };
        AddChild(_shape);
        Head = new Node3D { Position = new Vector3(0, 1.65f, 0) };
        AddChild(Head);
        Camera = new Camera3D { Fov = 80, Near = 0.05f, Far = 4000f };
        Head.AddChild(Camera);
        Camera.MakeCurrent();
        Weapons = new PlayerWeapons { Player = this };
        Camera.AddChild(Weapons);
        AddToGroup("player");
        AddToGroup("bug_targets");
        var s = Main.State;
        if (s != null)
        {
            MaxHealth = s.PlayerMaxHealth;
            Health = Mathf.Clamp(s.PlayerHealth, 1, MaxHealth);
            RefreshPet();
        }
    }

    void RefreshPet()
    {
        var kind = Main.State.Pet;
        if (Pet != null && Pet.Kind == kind) return;
        if (Pet != null)
        {
            RemoveChild(Pet);
            Pet.QueueFree();
            Pet = null;
        }
        if (kind == PetKind.None) return;
        Pet = new PetFollower { Player = this, Kind = kind, TopLevel = true };
        AddChild(Pet);
        Pet.Reposition();
    }

    public void MakeCameraCurrent() => Camera.MakeCurrent();

    public void ClearInteractionFocus()
    {
        _focus = null;
        _healFocus = null;
        _healthFocus = null;
        PlayerHud.Current?.SetInteract("");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!InputEnabled || Input.MouseMode != Input.MouseModeEnum.Captured) return;
        if (e is InputEventMouseMotion mm)
        {
            RotateY(-mm.Relative.X * Settings.MouseSensitivity);
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * Settings.MouseSensitivity, Mathf.DegToRad(-89), Mathf.DegToRad(89));
            Head.Rotation = new Vector3(_pitch, 0, 0);
        }
        else if (e.IsActionPressed("interact")) InteractWithFocus();
        else if (e.IsActionPressed("place_turret")) PlaceTurret();
    }

    void PlaceTurret()
    {
        var state = Main.State;
        var origin = Camera.GlobalPosition;
        var aimed = Damage.Ray(this, origin, origin - Camera.GlobalBasis.Z * 3.5f,
            Layers.World | Layers.Enemy | Layers.Npc | Layers.Ship, GetRid(), false);
        var aimedTurret = aimed.Count > 0 ? Damage.FindInParents<World.CombatTurret>(aimed["collider"].AsGodotObject() as Node) : null;
        if (aimedTurret != null)
        {
            if (aimedTurret.TryPickUp(state))
            {
                ClearInteractionFocus();
                Main.I.SaveGame(false);
                PlayerHud.Current?.ShowMessage($"Turret picked up ({aimedTurret.Health:0.#} health). {state.Turrets} available.");
            }
            else PlayerHud.Current?.ShowMessage("Only your own active, unoccupied turrets can be picked up.", Colors.Orange);
            return;
        }
        if (!IsAlive || state.Turrets <= 0)
        {
            PlayerHud.Current?.ShowMessage("No deployable turrets available.", Colors.Orange);
            return;
        }
        if (GetParent() is World.HomeShipLevel)
        {
            PlayerHud.Current?.ShowMessage("Deploy turrets on missions, not aboard the home ship.", Colors.Orange);
            return;
        }
        var hit = Damage.Ray(this, origin, origin - Camera.GlobalBasis.Z * 5f, Layers.World, GetRid(), false);
        if (hit.Count == 0 || hit["normal"].AsVector3().Y < 0.8f)
        {
            PlayerHud.Current?.ShowMessage("Aim at nearby level ground to place a turret.", Colors.Orange);
            return;
        }
        var position = hit["position"].AsVector3();
        var flat = position - GlobalPosition;
        flat.Y = 0;
        if (flat.Length() < 1f)
        {
            PlayerHud.Current?.ShowMessage("Place the turret farther away.", Colors.Orange);
            return;
        }
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new CylinderShape3D { Radius = 0.5f, Height = 1.2f },
            Transform = new Transform3D(Basis.Identity, position + Vector3.Up * 0.65f),
            CollisionMask = Layers.World | Layers.Player | Layers.Enemy | Layers.Npc | Layers.Ship,
            Exclude = new Godot.Collections.Array<Rid> { GetRid() },
        };
        if (GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count != 0)
        {
            PlayerHud.Current?.ShowMessage("Not enough space to place a turret.", Colors.Orange);
            return;
        }
        var turret = new World.CombatTurret { InitialHealth = state.NextTurretHealth() };
        GetParent().AddChild(turret);
        turret.GlobalPosition = position;
        state.ConsumeTurret();
        Main.I.SaveGame(false);
        PlayerHud.Current?.ShowMessage($"Turret deployed. {state.Turrets} remaining. Press E on it to take control.");
    }

    void InteractWithFocus()
    {
        if (Weapons.MelonsEquipped && _healFocus != null && _healFocus.IsAlive && _healFocus.Health < _healFocus.MaxHealth)
        {
            Weapons.UseHealthMelon(_healFocus);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Weapons.MelonsEquipped && _healthFocus != null && _healthFocus.IsAlive)
            PlayerHud.Current?.ShowMessage($"Unit: \"My health is {_healthFocus.Health:0.#} / {_healthFocus.MaxHealth:0.#}.\"",
                new Color(0.7f, 0.9f, 1f));
        if (_focus != null && _focus.CanInteract) _focus.Interact(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        RefreshPet();
        float dt = (float)delta;
        var v = Velocity;
        if (!IsOnFloor()) v.Y -= Gravity * dt;

        bool crouch = InputEnabled && Input.IsActionPressed("crouch");
        float targetH = crouch ? CrouchHeight : StandHeight;
        _capsule.Height = Mathf.MoveToward(_capsule.Height, targetH, dt * 5f);
        _shape.Position = new Vector3(0, _capsule.Height / 2, 0);
        Head.Position = new Vector3(0, _capsule.Height - 0.15f, 0);

        Vector3 wish = Vector3.Zero;
        if (InputEnabled && IsAlive)
        {
            var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
            wish = (Transform.Basis * new Vector3(input.X, 0, input.Y)).Normalized();
            if (Input.IsActionJustPressed("jump") && IsOnFloor() && !crouch) v.Y = JumpVelocity;
        }
        float speed = crouch ? CrouchSpeed : (InputEnabled && Input.IsActionPressed("sprint") ? SprintSpeed : WalkSpeed);
        float accel = IsOnFloor() ? 12f : 3f;
        v.X = Mathf.Lerp(v.X, wish.X * speed, accel * dt);
        v.Z = Mathf.Lerp(v.Z, wish.Z * speed, accel * dt);
        Velocity = v;
        MoveAndSlide();

        if (IsOnFloor() && wish != Vector3.Zero)
        {
            _stepT -= dt * speed / WalkSpeed;
            if (_stepT <= 0) { _stepT = 0.45f; Sfx.Play3D(this, "click", GlobalPosition, -18f, 0.2f); }
        }

        UpdateFocus();
        UpdateStatus(dt);
        if (GlobalPosition.Y < -60 && IsAlive) TakeDamage(new DamageInfo(9999, DamageType.Normal, null));
    }

    void UpdateFocus()
    {
        _focus = null;
        _healFocus = null;
        _healthFocus = null;
        if (InputEnabled)
        {
            var from = Camera.GlobalPosition;
            var to = from - Camera.GlobalBasis.Z * 3.5f;
            var hit = Damage.Ray(this, from, to, Layers.World | Layers.Interact | Layers.Npc | Layers.Enemy | Layers.Player | Layers.Ship, GetRid());
            if (hit.Count > 0)
            {
                _focus = Damage.FindInParents<IInteractable>(hit["collider"].AsGodotObject() as Node);
                _healFocus = Damage.FindInParents<IHealable>(hit["collider"].AsGodotObject() as Node);
                _healthFocus = Damage.FindInParents<IHealthStatus>(hit["collider"].AsGodotObject() as Node);
            }
        }
        string interaction = _focus != null && _focus.CanInteract ? _focus.Prompt : "";
        string prompt = Weapons.MelonsEquipped && _healFocus != null && _healFocus.IsAlive && _healFocus.Health < _healFocus.MaxHealth
            ? "Heal unit with a melon (+10 health)"
            : !Weapons.MelonsEquipped && _healthFocus != null && _healthFocus.IsAlive
                ? interaction != "" ? $"{interaction} / Ask health" : "Ask unit's health"
                : interaction;
        PlayerHud.Current?.SetInteract(prompt != "" ? $"[{InputSetup.Describe("interact")}] {prompt}" : "");
    }

    void UpdateStatus(float dt)
    {
        _hurtSfxT -= dt;
        if (_poisonT > 0)
        {
            _poisonT -= dt;
            Hurt(_poisonDps * dt, false);
        }
        var hud = PlayerHud.Current;
        if (hud != null)
        {
            hud.SetHealth(Health, MaxHealth);
            hud.SetStatus(_poisonT > 0 ? "POISONED" : "");
        }
    }

    public void TakeDamage(DamageInfo info)
    {
        if (!IsAlive) return;
        if (info.Type == DamageType.Fire && info.Source == this) return;
        Hurt(info.Amount, true);
    }

    void Hurt(float amount, bool flash)
    {
        if (!IsAlive) return;
        Health -= amount;
        if (flash)
        {
            PlayerHud.Current?.DamageFlash(Mathf.Clamp(amount / 30f, 0.2f, 0.8f));
            if (_hurtSfxT <= 0) { _hurtSfxT = 0.3f; Sfx.Play2D(this, "hurt", -4f); }
        }
        if (Health <= 0)
        {
            Health = 0;
            InputEnabled = false;
            Weapons.StopFiring();
            PlayerHud.Current?.ShowCenter("YOU DIED", 2.5f);
            (Main.I?.LevelRoot as ILevel)?.OnPlayerDied();
        }
    }

    public void ApplyDot(DamageType type, float dps, float duration)
    {
        if (type != DamageType.Poison) return;
        _poisonDps = Mathf.Max(_poisonDps, dps);
        _poisonT = Mathf.Max(_poisonT, duration);
    }

    public void Heal(float amount) { if (IsAlive) Health = Mathf.Min(MaxHealth, Health + amount); }

    public void CurePoison() { _poisonT = 0; _poisonDps = 0; }

    public void Respawn(Vector3 pos, float yaw)
    {
        Health = MaxHealth;
        CurePoison();
        GlobalPosition = pos;
        Rotation = new Vector3(0, yaw, 0);
        Velocity = Vector3.Zero;
        Pet?.Reposition();
        InputEnabled = true;
        Weapons.EnsureMinimumAmmo();
        Camera.MakeCurrent();
    }

    public void SyncToState(GameState s)
    {
        s.PlayerHealth = Mathf.Max(Health, 1);
        s.PlayerMaxHealth = MaxHealth;
    }
}
