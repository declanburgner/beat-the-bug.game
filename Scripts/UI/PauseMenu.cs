using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.UI;

public partial class PauseMenu : CanvasLayer
{
    SettingsMenu _settings;
    Label _achievement;
    public bool InSettings => _settings != null && _settings.Visible;

    public override void _Ready()
    {
        Layer = 20;
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;
        var root = new Control();
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);
        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);
        var vb = Ui.CenteredPanel(root, new Color(0.08f, 0.07f, 0.05f, 0.95f));
        var title = Ui.Label("PAUSED", 40, new Color(0.45f, 1f, 0.35f));
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);
        vb.AddChild(Ui.Button("Resume", () => Main.I.SetPaused(false)));
        vb.AddChild(Ui.Button("Settings", () => _settings.Open()));
        _achievement = Ui.Label("", 16, new Color(1f, 0.85f, 0.4f));
        vb.AddChild(_achievement);
        vb.AddChild(Ui.Button("Save", () => { Main.I.SaveGame(); Main.I.SetPaused(false); }));
        vb.AddChild(Ui.Button("Quit to Menu", () => Main.I.QuitToMenu()));
        _settings = new SettingsMenu();
        root.AddChild(_settings);
    }

    public void RefreshAchievements()
    {
        bool unlocked = Main.State != null && Main.State.UnlockedAchievements.Contains(Achievements.RoastId);
        _achievement.Text = $"ACHIEVEMENTS\n{(unlocked ? "[UNLOCKED]" : "[LOCKED]")} {Achievements.RoastTitle}\n{Achievements.RoastDescription}";
    }
}
