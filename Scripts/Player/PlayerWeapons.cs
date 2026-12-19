using System.Collections.Generic;
using System.Linq;
using BeatTheBug.Core;
using BeatTheBug.Data;
using BeatTheBug.Enemies;
using Godot;

namespace BeatTheBug.Player;

/// <summary>Weapon inventory, firing, reloading, heat, and melee. Attached to the player camera.</summary>
public partial class PlayerWeapons : Node3D
{
    public PlayerController Player;

    readonly List<WeaponStats> _owned = new();
    int _index;
    float _cooldown, _reloadT, _heat, _fuelAccum, _meleeCd, _kick, _bobT, _meleeSwing;
    bool _reloading, _overheated, _flaming;
    Node3D _viewmodel, _muzzle, _cosmeticViewmodel;
    CosmeticKind _displayedCosmetic;
    CpuParticles3D _flame;
    OmniLight3D _flameLight;
    AudioStreamPlayer _flameSound;

    GameState S => Main.State;
    public WeaponStats Current => _owned.Count > 0 ? _owned[_index] : null;
    public bool MelonsEquipped { get; private set; }

    public void UseHealthMelon(IHealable target)
    {
        bool healed = S.TryUseHealthMelon(target, out string message);
        PlayerHud.Current?.ShowMessage(message, healed ? new Color(0.5f, 1f, 0.5f) : Colors.Orange);
        if (healed)
        {
            Sfx.Play2D(this, "pickup", -6f);
            Main.I.SaveGame(false);
        }
    }

    void EquipHealthMelons()
    {
        StopFiring();
        _reloading = false;
        MelonsEquipped = true;
        BuildViewmodel();
    }

    public override void _Ready()
    {
        foreach (var id in S.Weapons) _owned.Add(Database.Weapon(id));
        SortOwned();
        _viewmodel = new Node3D { Position = new Vector3(0.28f, -0.26f, -0.5f) };
        AddChild(_viewmodel);
        _cosmeticViewmodel = new Node3D { Name = "LeftHandCosmetic", Position = new Vector3(-0.28f, -0.42f, -0.5f) };
        AddChild(_cosmeticViewmodel);
        UpdateCosmetic();
        _flameSound = new AudioStreamPlayer { Stream = Sfx.Get("flame"), VolumeDb = -6f };
        AddChild(_flameSound);
        BuildViewmodel();
    }

    void SortOwned()
    {
        var cur = Current;
        _owned.Sort((a, b) => a.Slot.CompareTo(b.Slot));
        _index = cur != null ? Mathf.Max(0, _owned.IndexOf(cur)) : 0;
    }

    public bool Has(string id) => _owned.Any(w => w.Id == id);

    int Mag(WeaponStats w) => S.Magazines.TryGetValue(w.Id, out var m) ? m : 0;
    void SetMag(WeaponStats w, int v) => S.Magazines[w.Id] = v;
    public int Reserve(string ammo) => S.Reserve.TryGetValue(ammo, out var r) ? r : 0;

    public int AddReserve(string ammo, int amount)
    {
        int before = Reserve(ammo);
        S.Reserve[ammo] = Mathf.Min(Database.MaxReserve(ammo), before + amount);
        return S.Reserve[ammo] - before;
    }

    public void Give(string id)
    {
        var w = Database.Weapon(id);
        if (Has(id))
        {
            if (w.Kind == WeaponKind.Cutlass)
            {
                PlayerHud.Current?.ShowMessage($"Already carrying {w.DisplayName}", new Color(0.8f, 0.9f, 0.6f));
                return;
            }
            AddReserve(w.AmmoType, Mathf.Max(w.MagazineSize, 60));
            PlayerHud.Current?.ShowMessage($"+{w.DisplayName} ammo", new Color(0.8f, 0.9f, 0.6f));
            return;
        }
        _owned.Add(w);
        S.Weapons.Add(id);
        SetMag(w, w.MagazineSize);
        if (w.Kind != WeaponKind.Cutlass)
            AddReserve(w.AmmoType, w.MagazineSize * 2 + (w.AmmoType == "fuel" ? 200 : 0));
        SortOwned();
        Switch(_owned.IndexOf(w));
        PlayerHud.Current?.ShowMessage($"Picked up {w.DisplayName}! [{InputSetup.Describe($"weapon_{w.Slot}")}]", new Color(1f, 0.85f, 0.3f));
    }

    public void EnsureMinimumAmmo()
    {
        if (Reserve("fuel") < 150) S.Reserve["fuel"] = 150;
        foreach (var w in _owned.Where(w => w.MagazineSize > 0))
            if (Mag(w) == 0 && Reserve(w.AmmoType) < w.MagazineSize) AddReserve(w.AmmoType, w.MagazineSize);
    }

    public void RefillAll()
    {
        foreach (var w in _owned)
        {
            if (w.Kind == WeaponKind.Cutlass) continue;
            S.Reserve[w.AmmoType] = Database.MaxReserve(w.AmmoType);
            if (w.MagazineSize > 0) SetMag(w, w.MagazineSize);
        }
    }

    void Switch(int idx)
    {
        if (idx < 0 || idx >= _owned.Count || (!MelonsEquipped && idx == _index && _viewmodel.GetChildCount() > 0)) return;
        StopFiring();
        MelonsEquipped = false;
        _index = idx;
        _reloading = false;
        BuildViewmodel();
        Sfx.Play2D(this, "click", -6f);
    }

    public void StopFiring()
    {
        _flaming = false;
        if (_flame != null) _flame.Emitting = false;
        if (_flameSound != null && _flameSound.Playing) _flameSound.Stop();
    }

    void UpdateCosmetic()
    {
        _cosmeticViewmodel.Visible = Player.GetParent() is World.HomeShipLevel;
        if (_displayedCosmetic == S.Cosmetic) return;
        foreach (var child in _cosmeticViewmodel.GetChildren())
        {
            _cosmeticViewmodel.RemoveChild(child);
            child.QueueFree();
        }
        switch (S.Cosmetic)
        {
            case CosmeticKind.None:
                break;
            case CosmeticKind.SquirrelBalloon:
                SquirrelBalloonVisual.Build(_cosmeticViewmodel);
                break;
            default:
                throw new System.InvalidOperationException($"Unknown cosmetic: {S.Cosmetic}");
        }
        _displayedCosmetic = S.Cosmetic;
    }

    void BuildViewmodel()
    {
        foreach (var c in _viewmodel.GetChildren()) c.QueueFree();
        _flame = null;
        if (MelonsEquipped)
        {
            var apple = Mat.Color(new Color(0.8f, 0.08f, 0.04f), 0.4f);
            Mat.Sphere(_viewmodel, 0.14f, new Vector3(-0.045f, 0, 0), apple, new Vector3(0.85f, 1f, 1f));
            Mat.Sphere(_viewmodel, 0.14f, new Vector3(0.045f, 0, 0), apple, new Vector3(0.85f, 1f, 1f));
            Mat.Cylinder(_viewmodel, 0.012f, 0.016f, 0.08f, Vector3.Up * 0.16f, Mat.Color(new Color(0.3f, 0.2f, 0.08f)), new Vector3(0, 0, -15));
            Mat.Sphere(_viewmodel, 0.04f, new Vector3(0.055f, 0.18f, 0), Mat.Color(new Color(0.15f, 0.55f, 0.08f)), new Vector3(1.5f, 0.25f, 0.7f));
            return;
        }
        var w = Current;
        if (w == null) return;
        var body = Mat.Color(w.BodyColor, 0.5f, 0.4f);
        var dark = Mat.Color(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.6f);
        _muzzle = new Node3D();
        _viewmodel.AddChild(_muzzle);
        switch (w.Id)
        {
            case "flame_flamberge":
                BuildFlambergeModel(_viewmodel, w);
                break;
            case "bazooka":
                Mat.Cylinder(_viewmodel, 0.12f, 0.14f, 0.95f, new Vector3(0, 0.03f, -0.15f), body, new Vector3(90, 0, 0));
                Mat.Box(_viewmodel, new Vector3(0.07f, 0.18f, 0.12f), new Vector3(0, -0.12f, 0), dark);
                _muzzle.Position = new Vector3(0, 0.03f, -0.65f);
                break;
            case "laser_cutlass":
                Mat.Cylinder(_viewmodel, 0.035f, 0.035f, 0.22f, Vector3.Zero, dark);
                Mat.Box(_viewmodel, new Vector3(0.25f, 0.035f, 0.1f), new Vector3(0, 0.12f, 0), body);
                Mat.Box(_viewmodel, new Vector3(0.055f, 0.65f, 0.025f), new Vector3(0, 0.46f, 0), Mat.Emissive(w.TracerColor, 4f));
                break;
            case "flamethrower":
                Mat.Cylinder(_viewmodel, 0.09f, 0.09f, 0.4f, new Vector3(0, -0.02f, 0.05f), body, new Vector3(90, 0, 0));
                Mat.Cylinder(_viewmodel, 0.03f, 0.04f, 0.45f, new Vector3(0, 0.02f, -0.35f), dark, new Vector3(90, 0, 0));
                Mat.Sphere(_viewmodel, 0.025f, new Vector3(0, 0.02f, -0.58f), Mat.Emissive(new Color(0.3f, 0.6f, 1f), 3f));
                _muzzle.Position = new Vector3(0, 0.02f, -0.62f);
                _flame = Fx.FlameJet(_muzzle, Vector3.Zero);
                _flameLight = new OmniLight3D { LightColor = new Color(1f, 0.55f, 0.15f), LightEnergy = 0f, OmniRange = 8f };
                _muzzle.AddChild(_flameLight);
                break;
            case "scattergun":
                Mat.Box(_viewmodel, new Vector3(0.12f, 0.14f, 0.5f), Vector3.Zero, body);
                Mat.Cylinder(_viewmodel, 0.03f, 0.03f, 0.4f, new Vector3(-0.03f, 0.03f, -0.4f), dark, new Vector3(90, 0, 0));
                Mat.Cylinder(_viewmodel, 0.03f, 0.03f, 0.4f, new Vector3(0.03f, 0.03f, -0.4f), dark, new Vector3(90, 0, 0));
                _muzzle.Position = new Vector3(0, 0.03f, -0.62f);
                break;
            case "spike_launcher":
                BuildSpikeLauncherModel(_viewmodel, w.BodyColor);
                _muzzle.Position = new Vector3(0, 0.01f, -0.35f);
                break;
            default:
                Mat.Box(_viewmodel, new Vector3(0.08f, 0.12f, 0.7f), Vector3.Zero, body);
                Mat.Box(_viewmodel, new Vector3(0.06f, 0.05f, 0.25f), new Vector3(0, 0.09f, 0.05f), dark);
                Mat.Box(_viewmodel, new Vector3(0.09f, 0.02f, 0.4f), new Vector3(0, -0.02f, -0.1f), Mat.Emissive(w.TracerColor, 2f));
                _muzzle.Position = new Vector3(0, 0.01f, -0.4f);
                break;
        }
    }

    public static void BuildSpikeLauncherModel(Node3D parent, Color bodyColor)
    {
        Mat.Box(parent, new Vector3(0.1f, 0.12f, 0.6f), Vector3.Zero, Mat.Color(bodyColor, 0.5f, 0.4f));
        for (int i = 0; i < 4; i++)
            Mat.Cylinder(parent, 0f, 0.02f, 0.12f, new Vector3(0, 0.1f, -0.2f + i * 0.1f),
                Mat.Emissive(new Color(0.5f, 1f, 0.2f), 1.5f));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Player == null || !Player.InputEnabled) return;
        if (e.IsActionPressed("health_melons")) EquipHealthMelons();
        for (int slot = 1; slot <= 7; slot++)
            if (e.IsActionPressed($"weapon_{slot}"))
            {
                int idx = _owned.FindIndex(w => w.Slot == slot);
                if (idx >= 0) Switch(idx);
            }
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            bool includeMelons = S.HealthMelons > 0 || MelonsEquipped;
            int count = _owned.Count + (includeMelons ? 1 : 0);
            int current = MelonsEquipped ? _owned.Count : _index;
            int direction = mb.ButtonIndex == MouseButton.WheelUp ? 1 : mb.ButtonIndex == MouseButton.WheelDown ? -1 : 0;
            if (direction != 0 && count > 0)
            {
                int next = (current + direction + count) % count;
                if (next < _owned.Count) Switch(next);
                else EquipHealthMelons();
            }
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        UpdateCosmetic();
        var w = Current;
        if (w == null || Player == null) return;
        _cooldown -= dt;
        _meleeCd -= dt;
        bool canAct = Player.InputEnabled && Player.IsAlive;
        if (MelonsEquipped)
        {
            if (canAct && Input.IsActionJustPressed("fire")) UseHealthMelon(Player);
            AnimateViewmodel(dt);
            PlayerHud.Current?.SetWeapon("HEALTH MELONS", $"{S.HealthMelons} remaining", -1f, "Left click: heal self | E: heal unit");
            return;
        }
        if (Main.I.LevelRoot is World.HomeShipLevel { WeaponsAllowed: false }) canAct = false;

        if (w.Kind == WeaponKind.Flamethrower) UpdateFlamethrower(w, dt, canAct);
        else if (w.Kind == WeaponKind.Cutlass)
        {
            if (canAct && (Input.IsActionJustPressed("fire") || Input.IsActionJustPressed("melee")) && _cooldown <= 0)
            {
                _cooldown = 1f / w.FireRate;
                Melee(w);
            }
        }
        else UpdateGun(w, dt, canAct);

        if (w.Kind != WeaponKind.Cutlass && canAct && Input.IsActionJustPressed("melee") && _meleeCd <= 0) Melee();

        AnimateViewmodel(dt);
        UpdateHud(w);
    }

    void UpdateFlamethrower(WeaponStats w, float dt, bool canAct)
    {
        bool want = canAct && Input.IsActionPressed("fire");
        bool firing = want && !_overheated && Reserve("fuel") > 0;
        if (firing)
        {
            _heat += w.HeatPerSecond * dt;
            _fuelAccum += w.AmmoPerSecond * dt;
            while (_fuelAccum >= 1f) { _fuelAccum -= 1f; S.Reserve["fuel"] = Mathf.Max(0, Reserve("fuel") - 1); }
            FlameDamage(w, dt);
            if (_heat >= 1f)
            {
                _heat = 1f;
                _overheated = true;
                PlayerHud.Current?.ShowMessage("Flamethrower overheated!", new Color(1f, 0.4f, 0.2f));
                Sfx.Play2D(this, "click", 0f);
            }
        }
        else
        {
            _heat = Mathf.Max(0, _heat - w.CoolRate * dt);
            if (_overheated && _heat <= 0.3f) _overheated = false;
            if (want && Reserve("fuel") <= 0 && _cooldown <= 0) { _cooldown = 0.5f; Sfx.Play2D(this, "click", -4f); PlayerHud.Current?.ShowMessage("Out of fuel!", Colors.Orange); }
        }
        if (firing != _flaming)
        {
            _flaming = firing;
            if (_flame != null) _flame.Emitting = firing;
            if (firing) _flameSound.Play(); else _flameSound.Stop();
        }
        if (_flameLight != null) _flameLight.LightEnergy = firing ? 2.5f + GD.Randf() : 0f;
    }

    void FlameDamage(WeaponStats w, float dt)
    {
        var cam = Player.Camera;
        var origin = cam.GlobalPosition;
        var fwd = -cam.GlobalBasis.Z;
        float cosCone = Mathf.Cos(Mathf.DegToRad(w.ConeDegrees));
        foreach (var n in GetTree().GetNodesInGroup("damageable"))
        {
            if (n is not Node3D t || n is not IDamageable d || !d.IsAlive || n == Player) continue;
            var c = Damage.AimPoint(t) - Vector3.Up * 0.3f;
            var to = c - origin;
            float dist = to.Length();
            if (dist > w.Range + Damage.Radius(t) || dist < 0.01f) continue;
            if (to.Normalized().Dot(fwd) < cosCone && dist > 1.5f) continue;
            if (!Damage.HasLineOfSight(Player, origin, c)) continue;
            d.TakeDamage(new DamageInfo(w.Damage * dt, DamageType.Fire, Player, c, fwd));
            d.ApplyDot(DamageType.Fire, w.DotDps, w.DotDuration);
        }
    }

    void UpdateGun(WeaponStats w, float dt, bool canAct)
    {
        if (_reloading)
        {
            _reloadT -= dt;
            if (_reloadT <= 0)
            {
                _reloading = false;
                int take = Mathf.Min(w.MagazineSize - Mag(w), Reserve(w.AmmoType));
                SetMag(w, Mag(w) + take);
                S.Reserve[w.AmmoType] = Reserve(w.AmmoType) - take;
            }
            return;
        }
        if (!canAct) return;
        if (Input.IsActionJustPressed("reload") && Mag(w) < w.MagazineSize && Reserve(w.AmmoType) > 0) StartReload(w);
        bool trigger = w.Automatic ? Input.IsActionPressed("fire") : Input.IsActionJustPressed("fire");
        if (!trigger || _cooldown > 0) return;
        if (Mag(w) <= 0)
        {
            _cooldown = 0.3f;
            if (Reserve(w.AmmoType) > 0) StartReload(w);
            else { Sfx.Play2D(this, "click", -2f); PlayerHud.Current?.ShowMessage($"No {w.AmmoType}!", Colors.Orange); }
            return;
        }
        SetMag(w, Mag(w) - 1);
        _cooldown = 1f / w.FireRate;
        _kick = 1f;
        Shoot(w);
    }

    void StartReload(WeaponStats w)
    {
        _reloading = true;
        _reloadT = w.ReloadTime;
        Sfx.Play2D(this, "click", -3f);
    }

    public static float ScatterDamage(float distance)
    {
        const float foot = 0.3048f;
        if (distance <= 10 * foot) return 100;
        if (distance <= 20 * foot) return 50;
        if (distance <= 30 * foot) return 25;
        if (distance <= 40 * foot) return 12;
        if (distance <= 50 * foot) return 6;
        if (distance <= 60 * foot) return 3;
        return 0;
    }

    void ShootScattergun(WeaponStats w, Vector3 forward)
    {
        var origin = _muzzle.GlobalPosition;
        float halfAngle = Mathf.RadToDeg(Mathf.Atan(4f * Mathf.Tan(Mathf.DegToRad(w.ConeDegrees))));
        Fx.ScatterCone(Player, origin, forward, w.Range, halfAngle);
        float cosCone = Mathf.Cos(Mathf.DegToRad(halfAngle));
        foreach (var node in GetTree().GetNodesInGroup("damageable"))
        {
            if (node is not Node3D target || node is not IDamageable damageable || !damageable.IsAlive) continue;
            if (damageable.Team != Team.Bug && target is not World.FactionNpc { Hostile: true }
                && target is not World.TrainingDummy) continue;
            var point = Damage.AimPoint(target);
            var to = point - origin;
            float distance = to.Length();
            if (distance > w.Range || to.Dot(forward) < distance * cosCone) continue;
            float amount = ScatterDamage(distance);
            if (amount <= 0 || !Damage.HasLineOfSight(Player, origin, point)) continue;
            damageable.TakeDamage(new DamageInfo(amount, DamageType.Normal, Player, point, forward));
        }
    }

    void Shoot(WeaponStats w)
    {
        var cam = Player.Camera;
        var b = cam.GlobalBasis;
        var origin = cam.GlobalPosition;
        float spread = Mathf.Tan(Mathf.DegToRad(w.SpreadDegrees));
        string snd = w.Id switch { "scattergun" => "shotgun", "spike_launcher" => "spike", _ => "pulse" };
        Sfx.Play2D(this, snd, -4f);
        Fx.Flash(this, _muzzle.GlobalPosition, w.TracerColor, 2f, 5f, 0.06f);
        if (w.Id == "scattergun")
        {
            ShootScattergun(w, -b.Z);
            return;
        }
        if (w.Kind == WeaponKind.Rocket)
        {
            var rocket = new PlayerRocket { Shooter = Player, Direction = -b.Z, DamageAmount = w.Damage, MaxRange = w.Range };
            Fx.Root(Player).AddChild(rocket);
            rocket.GlobalPosition = origin;
            return;
        }
        for (int i = 0; i < Mathf.Max(1, w.Pellets); i++)
        {
            var off = new Vector2(GD.Randf() * 2 - 1, GD.Randf() * 2 - 1).LimitLength(1f) * spread;
            var dir = (-b.Z + b.X * off.X + b.Y * off.Y).Normalized();
            var end = origin + dir * w.Range;
            var hit = Damage.Ray(Player, origin, end, Layers.PlayerShotMask, Player.GetRid());
            if (hit.Count > 0)
            {
                end = hit["position"].AsVector3();
                var target = Damage.FindInParents<IDamageable>(hit["collider"].AsGodotObject() as Node);
                if (target != null && target.IsAlive)
                {
                    target.TakeDamage(new DamageInfo(w.Damage, DamageType.Normal, Player, end, dir));
                    if (w.DotDps > 0) target.ApplyDot(DamageType.Poison, w.DotDps, w.DotDuration);
                }
                else Fx.Burst(Player, end, new Color(0.6f, 0.55f, 0.5f), 5, 3f, 0.04f, 0.4f);
            }
            if (w.Id == "pulse_rifle")
                Fx.Tracer(Player, _muzzle.GlobalPosition, end, w.TracerColor, 0.08f, 0.15f);
            else if (w.Id == "spike_launcher")
                Fx.Tracer(Player, _muzzle.GlobalPosition, end, w.TracerColor, 0.08f, 0.22f);
            else
                Fx.Tracer(Player, _muzzle.GlobalPosition, end, w.TracerColor, w.Pellets > 1 ? 0.015f : 0.03f);
        }
    }

    public static void BuildFlambergeModel(Node3D parent, WeaponStats weapon)
    {
        var hilt = Mat.Color(weapon.BodyColor, 0.4f, 0.5f);
        var blade = Mat.Emissive(weapon.TracerColor, 4f);
        Mat.Cylinder(parent, 0.035f, 0.035f, 0.22f, Vector3.Zero, hilt, new Vector3(90, 0, 0));
        Mat.Box(parent, new Vector3(0.28f, 0.04f, 0.06f), new Vector3(0, 0, -0.14f), hilt);
        for (int i = 0; i < 12; i++)
        {
            float z = -0.18f - i * 0.06f;
            float x = Mathf.Sin(i * Mathf.Pi / 2f) * 0.025f;
            float width = 0.065f * (1f - i / 15f);
            Mat.Box(parent, new Vector3(width, 0.025f, 0.085f), new Vector3(x, 0, z), blade);
        }
    }

    void Melee(WeaponStats meleeWeapon = null)
    {
        _meleeCd = 0.6f;
        _meleeSwing = 1f;
        Sfx.Play2D(this, "melee", -2f);
        var cam = Player.Camera;
        var fwd = -cam.GlobalBasis.Z;
        Node3D best = null;
        float bestD = meleeWeapon?.Range ?? 2.6f;
        float facing = meleeWeapon?.Id == "flame_flamberge" ? 0.94f : 0.5f;
        foreach (var n in GetTree().GetNodesInGroup("damageable"))
        {
            if (n is not Node3D t || n is not IDamageable d || !d.IsAlive) continue;
            if (meleeWeapon != null && (n == Player || !Damage.HasLineOfSight(Player, cam.GlobalPosition, Damage.AimPoint(t)))) continue;
            var to = Damage.AimPoint(t) - cam.GlobalPosition;
            float dist = to.Length() - Damage.Radius(t);
            if (dist < bestD && to.Normalized().Dot(fwd) > facing) { best = t; bestD = dist; }
        }
        if (best is IDamageable target)
        {
            target.TakeDamage(new DamageInfo((meleeWeapon?.Damage ?? 35f) / 3f, DamageType.Melee, Player, Damage.AimPoint(best), fwd));
            if (target.IsAlive && meleeWeapon != null && meleeWeapon.DotDps > 0)
                target.ApplyDot(DamageType.Fire, meleeWeapon.DotDps / 3f, meleeWeapon.DotDuration);
            if (best is BugBase bug) bug.Knockback(new Vector3(fwd.X, 0, fwd.Z).Normalized() * 7f);
            if (best is LargeBug lb) lb.ApplyThorns(Player);
        }
    }

    void AnimateViewmodel(float dt)
    {
        _kick = Mathf.MoveToward(_kick, 0, dt * 8f);
        _meleeSwing = Mathf.MoveToward(_meleeSwing, 0, dt * 4f);
        float speed = new Vector2(Player.Velocity.X, Player.Velocity.Z).Length();
        _bobT += dt * speed * 1.4f;
        float bob = Mathf.Min(speed / 6f, 1f);
        float reloadDip = _reloading ? 0.15f : 0f;
        _viewmodel.Position = new Vector3(0.28f + Mathf.Sin(_bobT) * 0.015f * bob, -0.26f + Mathf.Abs(Mathf.Cos(_bobT)) * 0.015f * bob - reloadDip, -0.5f + _kick * 0.06f);
        _viewmodel.Rotation = new Vector3(_kick * 0.08f + reloadDip, _meleeSwing * 0.9f, -_meleeSwing * 0.6f);
        if (Current?.Id == "flame_flamberge")
        {
            float jab = Mathf.Sin(_meleeSwing * Mathf.Pi);
            _viewmodel.Position += new Vector3(-jab * 0.12f, jab * 0.08f, -jab * 0.45f);
            _viewmodel.Rotation = new Vector3(-0.2f * (1f - jab), 0, 0);
        }
    }

    void UpdateHud(WeaponStats w)
    {
        var hud = PlayerHud.Current;
        if (hud == null) return;
        string ammo = w.Kind == WeaponKind.Cutlass ? (_cooldown > 0 ? $"READY IN {_cooldown:0.0}s" : "READY")
            : w.Kind == WeaponKind.Flamethrower ? $"FUEL {Reserve("fuel")}" : $"{Mag(w)} / {Reserve(w.AmmoType)}";
        string extra = _reloading ? "RELOADING..." : _overheated ? "OVERHEATED" : "";
        hud.SetWeapon(w.DisplayName, ammo, w.Kind == WeaponKind.Flamethrower ? _heat : -1f, extra);
    }
}
