using System;
using System.Collections.Generic;
using BeatTheBug.Core;
using Godot;

namespace BeatTheBug.UI;

/// <summary>Modal dialogue with option buttons. Pauses the game while open.</summary>
public partial class DialoguePanel : CanvasLayer
{
    Control _root;
    Label _speaker, _text;
    VBoxContainer _options;
    ScrollContainer _optionScroll;

    public bool IsOpen => _root.Visible;

    public override void _Ready()
    {
        Layer = 15;
        ProcessMode = ProcessModeEnum.Always;
        _root = new Control();
        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        var panel = Ui.Panel(new Color(0.06f, 0.07f, 0.08f, 0.94f));
        Ui.Place(panel, _root, 0.5f, 1f, new Vector2(-480, -330), new Vector2(960, 300));
        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 10);
        panel.AddChild(vb);
        _speaker = Ui.Label("", 24, new Color(0.5f, 0.9f, 1f));
        vb.AddChild(_speaker);
        _text = Ui.Label("", 19);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _text.CustomMinimumSize = new Vector2(900, 0);
        vb.AddChild(_text);
        _optionScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new Vector2(0, 150),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        vb.AddChild(_optionScroll);
        _options = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _optionScroll.AddChild(_options);
        _root.Visible = false;
    }

    public void Show(string speaker, string text, IEnumerable<(string Label, Action Action)> options)
    {
        _speaker.Text = speaker;
        _text.Text = text;
        _optionScroll.ScrollVertical = 0;
        foreach (var c in _options.GetChildren()) c.QueueFree();
        foreach (var (label, action) in options)
        {
            var act = action;
            _options.AddChild(Ui.Button(label, () => { Close(); act?.Invoke(); }, 18, 600));
        }
        _root.Visible = true;
        Main.I.InDialogue = true;
        GetTree().Paused = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public void Close()
    {
        if (!_root.Visible) return;
        _root.Visible = false;
        Main.I.InDialogue = false;
        GetTree().Paused = false;
        Main.I.RestoreMouse();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_root.Visible && e.IsActionPressed("pause"))
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }
}
