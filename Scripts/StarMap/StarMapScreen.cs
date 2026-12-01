using BeatTheBug.Core;
using BeatTheBug.UI;
using Godot;

namespace BeatTheBug.StarMap;

/// <summary>Seeded star map. Unexplored stars are unlabeled. Select, travel, then land on a world.</summary>
public partial class StarMapScreen : Control
{
    Galaxy G => Main.I.Galaxy;
    GameState S => Main.State;

    Vector2 _cam;
    float _zoom = 0.6f;
    int _selected = -1;
    bool _dragging;
    float _warpT = -1f;
    int _warpTarget = -1;
    VBoxContainer _info;
    Label _footer;
    readonly RandomNumberGenerator _bgRng = new();
    Vector2[] _dust;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        _cam = G.Stars[S.CurrentStar].Position;
        _selected = S.CurrentStar;
        _bgRng.Seed = S.Seed;
        _dust = new Vector2[600];
        for (int i = 0; i < _dust.Length; i++) _dust[i] = new Vector2(_bgRng.Randf(), _bgRng.Randf());

        var panel = Ui.Panel(new Color(0.05f, 0.06f, 0.08f, 0.92f));
        Ui.Place(panel, this, 1f, 0f, new Vector2(-440, 20), new Vector2(420, 0));
        panel.AnchorBottom = 1f;
        panel.OffsetBottom = -20;
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(scroll);
        _info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _info.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_info);

        var title = Ui.Label("STAR MAP", 34, new Color(0.45f, 1f, 0.35f));
        Ui.Place(title, this, 0f, 0f, new Vector2(30, 20), new Vector2(400, 50));
        _footer = Ui.Label("", 16, new Color(0.7f, 0.8f, 0.9f));
        Ui.Place(_footer, this, 0f, 1f, new Vector2(30, -40), new Vector2(1100, 30));
        RefreshPanel();
    }

    Vector2 ToScreen(Vector2 w) => (w - _cam) * _zoom + MapCenter;
    Vector2 MapCenter => new((Size.X - 460) / 2f, Size.Y / 2f);

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var pan = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        _cam += pan * 600f * dt / _zoom;
        _cam = _cam.Clamp(Vector2.Zero, new Vector2(Galaxy.Width, Galaxy.Height));
        if (_warpT >= 0)
        {
            _warpT += dt;
            var from = G.Stars[S.CurrentStar].Position;
            var to = G.Stars[_warpTarget].Position;
            _cam = from.Lerp(to, Mathf.SmoothStep(0, 1, Mathf.Clamp(_warpT / 1.6f, 0, 1)));
            if (_warpT >= 1.8f) FinishWarp();
        }
        _footer.Text = $"Seed {S.Seed}   |   Explored {S.ExploredStars.Count}/{G.Stars.Count}   |   Hull {S.ShipHull:0}/{S.ShipMaxHull:0}   |   Pan: WASD / right-drag   Zoom: wheel   Select: click   Menu: Esc";
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (_warpT >= 0) return;
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp) _zoom = Mathf.Min(_zoom * 1.15f, 3f);
            else if (mb.ButtonIndex == MouseButton.WheelDown) _zoom = Mathf.Max(_zoom / 1.15f, 0.25f);
            else if (mb.ButtonIndex == MouseButton.Left) SelectAt(mb.Position);
        }
        if (e is InputEventMouseButton rb && (rb.ButtonIndex == MouseButton.Right || rb.ButtonIndex == MouseButton.Middle)) _dragging = rb.Pressed;
        if (e is InputEventMouseMotion mm && _dragging) _cam -= mm.Relative / _zoom;
    }

    void SelectAt(Vector2 screen)
    {
        int best = -1;
        float bestD = 22f;
        foreach (var s in G.Stars)
        {
            float d = ToScreen(s.Position).DistanceTo(screen);
            if (d < bestD) { bestD = d; best = s.Id; }
        }
        if (best < 0) return;
        _selected = best;
        Sfx.Play2D(this, "ui", -6f);
        RefreshPanel();
    }

    void RefreshPanel()
    {
        foreach (var c in _info.GetChildren()) c.QueueFree();
        if (_selected < 0) return;
        var star = G.Stars[_selected];
        bool explored = S.IsExplored(star.Id);
        bool here = star.Id == S.CurrentStar;

        _info.AddChild(Ui.Label(explored ? star.Name : "Uncharted Star", 28, explored ? Colors.White : new Color(0.6f, 0.6f, 0.7f)));
        if (here) _info.AddChild(Ui.Label("Your ship is in this system.", 16, new Color(0.5f, 1f, 0.5f)));
        if (!explored)
        {
            var l = Ui.Label("No data. Travel here to chart this system.", 16, new Color(0.7f, 0.7f, 0.8f));
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _info.AddChild(l);
        }
        else
        {
            _info.AddChild(Ui.Label($"{star.Worlds.Count} world(s)", 16, new Color(0.8f, 0.8f, 0.9f)));
            foreach (var w in star.Worlds)
            {
                var rec = S.Worlds.TryGetValue($"{w.Star}_{w.Index}", out var r) ? r : null;
                var rel = Galaxy.GetRelationship(w, rec);
                _info.AddChild(new HSeparator());
                _info.AddChild(Ui.Label(w.Name, 22, new Color(0.9f, 0.85f, 0.6f)));
                _info.AddChild(Ui.Label($"Biome: {w.Biome}   Threat: {new string('*', w.Threat)}", 16));
                _info.AddChild(Ui.Label($"Faction: {Galaxy.FactionName(w.Faction)}", 16));
                _info.AddChild(Ui.Label($"Status: {rel}{(rec != null && rec.Visited ? "   (visited)" : "")}", 16, RelColor(rel)));
                if (rec != null && rec.ClearedOutposts.Count > 0) _info.AddChild(Ui.Label($"Bug outposts cleared: {rec.ClearedOutposts.Count}", 16, new Color(1f, 0.8f, 0.4f)));
                if (here)
                {
                    var wi = w;
                    _info.AddChild(Ui.Button($"Land on {w.Name}", () => Main.I.LandOn(wi.Star, wi.Index, false), 18, 360));
                }
            }
        }
        if (!here)
        {
            _info.AddChild(new HSeparator());
            int target = star.Id;
            _info.AddChild(Ui.Button("Travel", () => StartWarp(target), 20, 360));
        }
        _info.AddChild(new HSeparator());
        _info.AddChild(Ui.Button("Save Game", () => Main.I.SaveGame(false), 16, 360));
    }

    static Color RelColor(Relationship r) => r switch
    {
        Relationship.Allied => new Color(0.4f, 1f, 0.4f),
        Relationship.Hostile => new Color(1f, 0.4f, 0.3f),
        _ => new Color(1f, 0.9f, 0.4f),
    };

    void StartWarp(int target)
    {
        _warpTarget = target;
        _warpT = 0f;
        Sfx.Play2D(this, "warp", -2f);
        foreach (var c in _info.GetChildren()) c.QueueFree();
        _info.AddChild(Ui.Label("Traveling...", 26, new Color(0.6f, 0.8f, 1f)));
    }

    void FinishWarp()
    {
        _warpT = -1f;
        S.CurrentStar = _warpTarget;
        S.MarkExplored(_warpTarget);
        _selected = _warpTarget;
        S.Save();
        RefreshPanel();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.01f, 0.01f, 0.03f));
        foreach (var d in _dust)
        {
            var p = d * Size + (-_cam * 0.05f).PosMod(Size.X);
            p = new Vector2(Mathf.PosMod(p.X, Size.X), Mathf.PosMod(p.Y, Size.Y));
            DrawCircle(p, 0.8f, new Color(1, 1, 1, 0.25f));
        }

        var font = ThemeDB.FallbackFont;
        var cur = G.Stars[S.CurrentStar];
        if (_selected >= 0 && _selected != S.CurrentStar)
            DrawDashedLine(ToScreen(cur.Position), ToScreen(G.Stars[_selected].Position), new Color(0.4f, 0.9f, 0.4f, 0.6f), 2f, 8f);

        float t = Time.GetTicksMsec() / 1000f;
        foreach (var s in G.Stars)
        {
            var p = ToScreen(s.Position);
            if (p.X < -50 || p.Y < -50 || p.X > Size.X + 50 || p.Y > Size.Y + 50) continue;
            bool explored = S.IsExplored(s.Id);
            float r = s.Size * Mathf.Clamp(_zoom, 0.5f, 1.5f);
            var c = explored ? s.Color : s.Color.Darkened(0.45f);
            DrawCircle(p, r * 2.2f, new Color(c, 0.12f));
            DrawCircle(p, r, c);
            if (explored)
            {
                DrawString(font, p + new Vector2(r + 6, 5), s.Name, HorizontalAlignment.Left, -1, 15, new Color(0.85f, 0.9f, 1f));
                int wi = 0;
                foreach (var w in s.Worlds)
                {
                    var rec = S.Worlds.TryGetValue($"{w.Star}_{w.Index}", out var rr) ? rr : null;
                    DrawCircle(p + new Vector2(r + 10 + wi * 10, 16), 3.5f, RelColor(Galaxy.GetRelationship(w, rec)));
                    wi++;
                }
            }
            if (s.Id == _selected) DrawArc(p, r + 9, 0, Mathf.Tau, 32, new Color(0.4f, 1f, 0.4f), 2f);
            if (s.Id == S.CurrentStar) DrawArc(p, r + 14 + Mathf.Sin(t * 3) * 2, 0, Mathf.Tau, 32, new Color(1f, 0.8f, 0.3f), 2f);
        }

        if (_warpT >= 0)
        {
            float a = Mathf.Sin(Mathf.Clamp(_warpT / 1.8f, 0, 1) * Mathf.Pi);
            var center = MapCenter;
            for (int i = 0; i < 80; i++)
            {
                float ang = i * 2.4f;
                float rad = (i * 37 % 400) + _warpT * 900f % 400f;
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                DrawLine(center + dir * rad, center + dir * (rad + 60 * a), new Color(0.7f, 0.85f, 1f, a), 2f);
            }
        }
    }
}
