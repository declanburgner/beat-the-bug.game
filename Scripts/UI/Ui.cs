using System;
using Godot;

namespace BeatTheBug.UI;

/// <summary>Small helpers for building UI in code.</summary>
public static class Ui
{
    public static Label Label(string text, int size = 18, Color? color = null)
    {
        var l = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color ?? Colors.White);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        l.AddThemeConstantOverride("shadow_offset_x", 2);
        l.AddThemeConstantOverride("shadow_offset_y", 2);
        return l;
    }

    public static ProgressBar Bar(Color fill)
    {
        var b = new ProgressBar { MinValue = 0, MaxValue = 100, Value = 100, ShowPercentage = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        b.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = fill });
        b.AddThemeStyleboxOverride("background", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.55f) });
        return b;
    }

    public static Button Button(string text, Action onPressed, int size = 22, float width = 320)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(width, 48) };
        b.AddThemeFontSizeOverride("font_size", size);
        b.Pressed += () =>
        {
            Core.Sfx.Play2D(b, "ui", -6f);
            onPressed();
        };
        return b;
    }

    /// <summary>Anchor a control to a point of its parent with a pixel offset and size.</summary>
    public static T Place<T>(T c, Control parent, float ax, float ay, Vector2 offset, Vector2 size) where T : Control
    {
        parent.AddChild(c);
        c.AnchorLeft = ax;
        c.AnchorRight = ax;
        c.AnchorTop = ay;
        c.AnchorBottom = ay;
        c.OffsetLeft = offset.X;
        c.OffsetTop = offset.Y;
        c.OffsetRight = offset.X + size.X;
        c.OffsetBottom = offset.Y + size.Y;
        return c;
    }

    public static PanelContainer Panel(Color bg)
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = bg,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8,
            ContentMarginLeft = 24, ContentMarginRight = 24, ContentMarginTop = 20, ContentMarginBottom = 20,
            BorderColor = new Color(0.3f, 0.8f, 0.3f, 0.6f), BorderWidthBottom = 2, BorderWidthTop = 2, BorderWidthLeft = 2, BorderWidthRight = 2,
        });
        return p;
    }

    /// <summary>Full-screen CenterContainer with a VBox inside a styled panel.</summary>
    public static VBoxContainer CenteredPanel(Control parent, Color bg, int separation = 12)
    {
        var center = new CenterContainer();
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        parent.AddChild(center);
        var panel = Panel(bg);
        center.AddChild(panel);
        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", separation);
        panel.AddChild(vb);
        return vb;
    }
}
