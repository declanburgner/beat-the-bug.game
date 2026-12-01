using BeatTheBug.UI;
using Godot;

namespace BeatTheBug.Ship;

/// <summary>Cockpit HUD shown during descent: altitude, speed, hull, turret heat, legs.</summary>
public partial class CockpitHud : CanvasLayer
{
    Label _alt, _speed, _legs, _phase, _warn, _hint;
    ProgressBar _hull, _heat;
    ColorRect _reentry;
    float _phaseT;

    public override void _Ready()
    {
        Layer = 5;
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _reentry = new ColorRect { Color = new Color(1f, 0.45f, 0.1f, 0f), MouseFilter = Control.MouseFilterEnum.Ignore };
        _reentry.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(_reentry);

        var frame = new Color(0.08f, 0.09f, 0.1f, 0.95f);
        Ui.Place(new ColorRect { Color = frame, MouseFilter = Control.MouseFilterEnum.Ignore }, root, 0f, 1f, new Vector2(0, -150), new Vector2(4000, 150));
        Ui.Place(new ColorRect { Color = frame, MouseFilter = Control.MouseFilterEnum.Ignore }, root, 0f, 0f, new Vector2(0, 0), new Vector2(60, 2000));
        Ui.Place(new ColorRect { Color = frame, MouseFilter = Control.MouseFilterEnum.Ignore }, root, 1f, 0f, new Vector2(-60, 0), new Vector2(60, 2000));
        Ui.Place(new ColorRect { Color = frame, MouseFilter = Control.MouseFilterEnum.Ignore }, root, 0f, 0f, new Vector2(0, 0), new Vector2(4000, 40));

        var cross = Ui.Label("[ + ]", 26, new Color(0.4f, 1f, 0.6f));
        cross.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(cross, root, 0.5f, 0.5f, new Vector2(-50, -18), new Vector2(100, 36));

        var green = new Color(0.4f, 1f, 0.6f);
        _alt = Ui.Label("", 28, green);
        Ui.Place(_alt, root, 0f, 1f, new Vector2(90, -135), new Vector2(320, 36));
        _speed = Ui.Label("", 22, green);
        Ui.Place(_speed, root, 0f, 1f, new Vector2(90, -95), new Vector2(320, 30));
        _legs = Ui.Label("", 22, green);
        Ui.Place(_legs, root, 0f, 1f, new Vector2(90, -60), new Vector2(420, 30));

        Ui.Place(Ui.Label("HULL", 18, green), root, 1f, 1f, new Vector2(-420, -130), new Vector2(80, 24));
        _hull = Ui.Bar(new Color(0.3f, 0.8f, 0.4f));
        Ui.Place(_hull, root, 1f, 1f, new Vector2(-330, -128), new Vector2(240, 20));
        Ui.Place(Ui.Label("TURRET", 18, green), root, 1f, 1f, new Vector2(-420, -95), new Vector2(80, 24));
        _heat = Ui.Bar(new Color(1f, 0.5f, 0.1f));
        Ui.Place(_heat, root, 1f, 1f, new Vector2(-330, -93), new Vector2(240, 20));

        _phase = Ui.Label("", 40, new Color(1f, 0.8f, 0.4f));
        _phase.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_phase, root, 0.5f, 0f, new Vector2(-500, 80), new Vector2(1000, 60));
        _warn = Ui.Label("", 30, new Color(1f, 0.25f, 0.2f));
        _warn.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_warn, root, 0.5f, 0.5f, new Vector2(-500, 60), new Vector2(1000, 50));
        _hint = Ui.Label("", 16, new Color(0.8f, 0.9f, 1f));
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Place(_hint, root, 0.5f, 1f, new Vector2(-600, -32), new Vector2(1200, 24));
    }

    public void ShowPhase(string text, float seconds)
    {
        _phase.Text = text;
        _phaseT = seconds;
    }

    public void SetHint(string text) => _hint.Text = text;

    public override void _Process(double delta)
    {
        if (_phaseT > 0 && (_phaseT -= (float)delta) <= 0) _phase.Text = "";
    }

    public void UpdateValues(float alt, float descent, float hull, float maxHull, float heat, bool overheated, bool legs, float legProgress, float reentry, bool warn)
    {
        _alt.Text = $"ALT  {alt,6:0} m";
        _speed.Text = $"DESCENT  {descent,4:0} m/s";
        _legs.Text = legs ? (legProgress >= 0.95f ? "LEGS: LOCKED" : "LEGS: EXTENDING...") : "LEGS: RETRACTED";
        _hull.Value = hull / maxHull * 100f;
        _heat.Value = heat * 100f;
        _heat.Modulate = overheated ? new Color(1f, 0.3f, 0.3f) : Colors.White;
        _reentry.Color = new Color(1f, 0.45f, 0.1f, reentry * 0.35f);
        bool blink = (Time.GetTicksMsec() / 300) % 2 == 0;
        _warn.Text = warn && blink ? "PULL UP - DEPLOY LANDING LEGS!" : "";
    }
}
