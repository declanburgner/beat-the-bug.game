using Godot;

namespace BeatTheBug.UI;

/// <summary>Menu backdrop: pairs of glowing green bug eyes blinking in the dark.</summary>
public partial class EyesBackdrop : Control
{
    readonly RandomNumberGenerator _rng = new();
    Vector2[] _eyes;
    float[] _phase;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        _rng.Seed = 7;
        _eyes = new Vector2[40];
        _phase = new float[40];
        for (int i = 0; i < _eyes.Length; i++)
        {
            _eyes[i] = new Vector2(_rng.Randf(), _rng.Randf());
            _phase[i] = _rng.RandfRange(0, 10);
        }
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        float t = Time.GetTicksMsec() / 1000f;
        for (int i = 0; i < _eyes.Length; i++)
        {
            float cycle = (t + _phase[i]) % 6f;
            if (cycle > 5.8f) continue;
            float s = 3f + (i % 4);
            var p = _eyes[i] * Size;
            var c = new Color(0.3f, 1f, 0.25f, 0.35f + 0.3f * Mathf.Sin(t + i));
            DrawCircle(p, s, c);
            DrawCircle(p + new Vector2(s * 3.2f, 0), s, c);
        }
    }
}
