using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.UI;

/// <summary>Graphics, audio, mouse sensitivity, and key rebinding.</summary>
public partial class SettingsMenu : Control
{
    readonly Dictionary<string, Button> _bindButtons = new();
    string _waitingFor;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.7f) };
        dim.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var vb = Ui.CenteredPanel(this, new Color(0.07f, 0.07f, 0.06f, 0.97f), 8);
        var title = Ui.Label("SETTINGS", 32, new Color(0.45f, 1f, 0.35f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var fs = new CheckBox { Text = "Fullscreen", ButtonPressed = Settings.Fullscreen };
        fs.Toggled += on => { Settings.Fullscreen = on; Settings.Apply(); };
        vb.AddChild(fs);
        var vs = new CheckBox { Text = "VSync", ButtonPressed = Settings.VSync };
        vs.Toggled += on => { Settings.VSync = on; Settings.Apply(); };
        vb.AddChild(vs);

        vb.AddChild(Ui.Label("Master Volume", 16));
        var vol = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.01, Value = Settings.MasterVolume, CustomMinimumSize = new Vector2(420, 24) };
        vol.ValueChanged += v => { Settings.MasterVolume = (float)v; Settings.Apply(); };
        vb.AddChild(vol);

        vb.AddChild(Ui.Label("Mouse Sensitivity", 16));
        var sens = new HSlider { MinValue = 0.0005, MaxValue = 0.008, Step = 0.0001, Value = Settings.MouseSensitivity, CustomMinimumSize = new Vector2(420, 24) };
        sens.ValueChanged += v => Settings.MouseSensitivity = (float)v;
        vb.AddChild(sens);

        vb.AddChild(Ui.Label("Key Bindings (click to rebind)", 16, new Color(0.8f, 0.9f, 0.7f)));
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(460, 260) };
        vb.AddChild(scroll);
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 20);
        scroll.AddChild(grid);
        foreach (var (action, label) in InputSetup.Rebindable)
        {
            grid.AddChild(Ui.Label(label, 16));
            var b = new Button { Text = InputSetup.Describe(action), CustomMinimumSize = new Vector2(180, 30) };
            b.Pressed += () => { _waitingFor = action; b.Text = "Press a key..."; };
            grid.AddChild(b);
            _bindButtons[action] = b;
        }
        vb.AddChild(Ui.Button("Back", Close));
    }

    public void Open()
    {
        foreach (var (a, b) in _bindButtons) b.Text = InputSetup.Describe(a);
        Visible = true;
    }

    void Close()
    {
        _waitingFor = null;
        Settings.Save();
        Visible = false;
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible || _waitingFor == null) return;
        InputEvent bind = null;
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (k.PhysicalKeycode == Key.Escape) { _bindButtons[_waitingFor].Text = InputSetup.Describe(_waitingFor); _waitingFor = null; GetViewport().SetInputAsHandled(); return; }
            bind = new InputEventKey { PhysicalKeycode = k.PhysicalKeycode };
        }
        else if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex != MouseButton.WheelUp && mb.ButtonIndex != MouseButton.WheelDown)
        {
            bind = new InputEventMouseButton { ButtonIndex = mb.ButtonIndex };
        }
        if (bind == null) return;
        InputSetup.Rebind(_waitingFor, bind);
        _bindButtons[_waitingFor].Text = InputSetup.Describe(_waitingFor);
        _waitingFor = null;
        GetViewport().SetInputAsHandled();
    }
}
