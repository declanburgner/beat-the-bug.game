using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.UI;
using Godot;

namespace BeatTheBug.Player;

/// <summary>On-foot HUD: health, weapon, crosshair, prompts, messages.</summary>
public partial class PlayerHud : CanvasLayer
{
    public static PlayerHud Current { get; private set; }

    ProgressBar _health, _heat, _boss;
    Label _healthText, _status, _weapon, _ammo, _weaponExtra, _interact, _objective, _hint, _center, _bossName, _score;
    VBoxContainer _messages;
    ColorRect _damage;
    float _hintT, _centerT;
    LargeBug _bossBug;

    public override void _EnterTree() => Current = this;

    public override void _ExitTree()
    {
        if (Current == this) Current = null;
    }

    public override void _Ready()
    {
        Layer = 5;
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _damage = new ColorRect { Color = new Color(0.8f, 0f, 0f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _damage.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_damage);

        var cross = Ui.Label("+", 26, new Color(1, 1, 1, 0.85f));
        Ui.Place(cross, root, 0.5f, 0.5f, new Vector2(-10, -18), new Vector2(20, 36));
        cross.HorizontalAlignment = HorizontalAlignment.Center;

        _health = Ui.Bar(new Color(0.8f, 0.15f, 0.15f));
        Ui.Place(_health, root, 0f, 1f, new Vector2(30, -70), new Vector2(300, 22));
        _healthText = Ui.Label("100", 18);
        Ui.Place(_healthText, root, 0f, 1f, new Vector2(340, -72), new Vector2(120, 26));
        _status = Ui.Label("", 18, new Color(0.5f, 1f, 0.3f));
        Ui.Place(_status, root, 0f, 1f, new Vector2(30, -100), new Vector2(300, 26));

        _weapon = Ui.Label("", 22);
        _weapon.HorizontalAlignment = HorizontalAlignment.Right;
        Ui.Place(_weapon, root, 1f, 1f, new Vector2(-430, -110), new Vector2(400, 30));
        _ammo = Ui.Label("", 30, new Color(1f, 0.9f, 0.6f));
        _ammo.HorizontalAlignment = HorizontalAlignment.Right;
        Ui.Place(_ammo, root, 1f, 1f, new Vector2(-430, -80), new Vector2(400, 40));
        _heat = Ui.Bar(new Color(1f, 0.5f, 0.1f));
        Ui.Place(_heat, root, 1f, 1f, new Vector2(-230, -34), new Vector2(200, 12));
        _weaponExtra = Ui.Label("", 16, new Color(1f, 0.5f, 0.3f));
        _weaponExtra.HorizontalAlignment = HorizontalAlignment.Right;
        Ui.Place(_weaponExtra, root, 1f, 1f, new Vector2(-430, -140), new Vector2(400, 26));

        _interact = Ui.Label("", 20, new Color(1f, 1f, 0.7f));
        _interact.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_interact, root, 0.5f, 0.5f, new Vector2(-300, 40), new Vector2(600, 30));

        _objective = Ui.Label("", 18, new Color(0.8f, 0.9f, 1f));
        _objective.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Ui.Place(_objective, root, 0f, 0f, new Vector2(30, 20), new Vector2(520, 80));
        _score = Ui.Label("", 22, new Color(1f, 0.85f, 0.4f));
        _score.HorizontalAlignment = HorizontalAlignment.Right;
        Ui.Place(_score, root, 1f, 0f, new Vector2(-330, 20), new Vector2(300, 30));

        _hint = Ui.Label("", 20, new Color(0.9f, 1f, 0.8f));
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Ui.Place(_hint, root, 0.5f, 0f, new Vector2(-400, 110), new Vector2(800, 80));

        _center = Ui.Label("", 56, new Color(1f, 0.3f, 0.25f));
        _center.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_center, root, 0.5f, 0.5f, new Vector2(-500, -140), new Vector2(1000, 80));

        _messages = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        Ui.Place(_messages, root, 0f, 1f, new Vector2(30, -330), new Vector2(600, 220));
        _messages.Alignment = BoxContainer.AlignmentMode.End;

        _bossName = Ui.Label("", 20, new Color(1f, 0.7f, 0.5f));
        _bossName.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_bossName, root, 0.5f, 0f, new Vector2(-300, 30), new Vector2(600, 28));
        _boss = Ui.Bar(new Color(0.55f, 0.8f, 0.2f));
        Ui.Place(_boss, root, 0.5f, 0f, new Vector2(-300, 62), new Vector2(600, 16));
        _boss.Visible = false;
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _score.Text = $"Score: {Main.State?.Score ?? 0:0.#} | Respawn: 50";
        var c = _damage.Color;
        _damage.Color = new Color(c.R, c.G, c.B, Mathf.MoveToward(c.A, 0, dt * 1.5f));
        if (_hintT > 0 && (_hintT -= dt) <= 0) _hint.Text = "";
        if (_centerT > 0 && (_centerT -= dt) <= 0) _center.Text = "";

        bool showBoss = _bossBug != null && GodotObject.IsInstanceValid(_bossBug) && _bossBug.IsAlive;
        _boss.Visible = showBoss;
        _bossName.Visible = showBoss;
        if (showBoss) _boss.Value = _bossBug.Health / _bossBug.Stats.MaxHealth * 100f;
    }

    public void SetHealth(float hp, float max)
    {
        _health.Value = hp / max * 100f;
        _healthText.Text = $"{Mathf.CeilToInt(hp)} / {max:0}";
    }

    public void SetStatus(string s) => _status.Text = s;

    public void SetWeapon(string name, string ammo, float heat, string extra)
    {
        _weapon.Text = name;
        _ammo.Text = ammo;
        _heat.Visible = heat >= 0;
        if (heat >= 0) _heat.Value = heat * 100f;
        _weaponExtra.Text = extra;
    }

    public void SetInteract(string text) => _interact.Text = text;
    public void SetObjective(string text) => _objective.Text = text;

    public void ShowHint(string text, float seconds = 6f)
    {
        _hint.Text = text;
        _hintT = seconds;
    }

    public void ShowCenter(string text, float seconds)
    {
        _center.Text = text;
        _centerT = seconds;
    }

    public void ShowMessage(string text, Color? color = null)
    {
        var l = Ui.Label(text, 18, color ?? Colors.White);
        _messages.AddChild(l);
        while (_messages.GetChildCount() > 6) _messages.GetChild(0).Free();
        var tw = l.CreateTween();
        tw.TweenInterval(4.0);
        tw.TweenProperty(l, "modulate:a", 0f, 1.0);
        tw.TweenCallback(Callable.From(l.QueueFree));
    }

    public void DamageFlash(float strength)
    {
        var c = _damage.Color;
        _damage.Color = new Color(c.R, c.G, c.B, Mathf.Max(c.A, strength * 0.5f));
    }

    public void SetBoss(LargeBug bug)
    {
        _bossBug = bug;
        _bossName.Text = bug != null ? "LARGE BUG" : "";
    }
}
