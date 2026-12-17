using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.UI;

public partial class MainMenu : Control
{
    SettingsMenu _settings;
    LineEdit _seed;
    Label _error;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.04f, 0.03f, 0.02f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        AddChild(new EyesBackdrop());

        var vb = Ui.CenteredPanel(this, new Color(0.08f, 0.06f, 0.04f, 0.92f), 14);
        var title = Ui.Label("BEAT THE BUG", 64, new Color(0.45f, 1f, 0.35f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);
        var sub = Ui.Label("Escape the ruins. Chart the stars. Exterminate.", 18, new Color(0.85f, 0.75f, 0.6f));
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(sub);
        vb.AddChild(new HSeparator());

        _seed = new LineEdit { PlaceholderText = "Galaxy seed (blank = random)", CustomMinimumSize = new Vector2(320, 44) };
        vb.AddChild(_seed);
        vb.AddChild(Ui.Button("New Game", OnNewGame));
        var cont = Ui.Button("Continue", () => { if (!Main.I.ContinueGame()) _error.Text = "Could not load save."; });
        cont.Disabled = !GameState.HasSave || GameState.Load()?.RunEnded == true;
        vb.AddChild(cont);
        vb.AddChild(Ui.Button("Settings", () => _settings.Open()));
        vb.AddChild(Ui.Button("Quit", () => GetTree().Quit()));
        _error = Ui.Label("", 16, new Color(1f, 0.4f, 0.3f));
        vb.AddChild(_error);

        _settings = new SettingsMenu();
        AddChild(_settings);
    }

    void OnNewGame()
    {
        ulong seed;
        var text = _seed.Text.Trim();
        if (text == "") seed = (ulong)GD.Randi() << 32 | GD.Randi();
        else if (!ulong.TryParse(text, out seed)) seed = (ulong)text.Hash();
        Main.I.NewGame(seed);
    }
}
