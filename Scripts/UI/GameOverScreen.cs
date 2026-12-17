using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.UI;

public partial class GameOverScreen : Control
{
    public string Reason = "";

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var bg = new ColorRect { Color = new Color(0.08f, 0.01f, 0.01f) };
        bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(bg);
        var vb = Ui.CenteredPanel(this, new Color(0.1f, 0.03f, 0.03f, 0.95f));
        var t = Ui.Label("GAME OVER", 60, new Color(1f, 0.3f, 0.25f));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(t);
        var r = Ui.Label(Reason, 20);
        r.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(r);
        var load = Ui.Button("Load Last Save", () => Main.I.ContinueGame());
        load.Disabled = !GameState.HasSave || Main.State?.RunEnded == true;
        vb.AddChild(load);
        vb.AddChild(Ui.Button("Main Menu", () => Main.I.ShowMainMenu()));
    }
}
