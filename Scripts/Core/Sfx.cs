using System;
using System.Collections.Generic;
using Godot;

namespace BeatTheBug.Core;

/// <summary>Procedurally synthesized placeholder sound effects.</summary>
public static class Sfx
{
    const int Rate = 22050;
    static readonly Dictionary<string, AudioStreamWav> Cache = new();

    public static AudioStreamWav Get(string name)
    {
        if (Cache.TryGetValue(name, out var s)) return s;
        s = Generate(name);
        Cache[name] = s;
        return s;
    }

    public static AudioStreamPlayer3D Play3D(Node from, string name, Vector3 pos, float db = 0f, float pitchVar = 0.1f)
    {
        if (from == null || !from.IsInsideTree()) return null;
        var p = new AudioStreamPlayer3D
        {
            Stream = Get(name),
            VolumeDb = db,
            PitchScale = 1f + (float)GD.RandRange(-pitchVar, pitchVar),
            UnitSize = 8f,
            MaxDistance = 120f,
        };
        Fx.Root(from).AddChild(p);
        p.GlobalPosition = pos;
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    public static AudioStreamPlayer Play2D(Node from, string name, float db = 0f)
    {
        if (from == null || !from.IsInsideTree()) return null;
        var p = new AudioStreamPlayer { Stream = Get(name), VolumeDb = db };
        from.AddChild(p);
        p.Finished += p.QueueFree;
        p.Play();
        return p;
    }

    public static AudioStreamPlayer3D Loop3D(Node3D attach, string name, float db = 0f, float maxDist = 40f)
    {
        var p = new AudioStreamPlayer3D { Stream = Get(name), VolumeDb = db, MaxDistance = maxDist, UnitSize = 6f };
        attach.AddChild(p);
        return p;
    }

    static AudioStreamWav Build(float seconds, Func<float, float> f, bool loop = false)
    {
        int n = (int)(seconds * Rate);
        var data = new byte[n * 2];
        for (int i = 0; i < n; i++)
        {
            float v = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            short sv = (short)(v * 30000);
            data[i * 2] = (byte)(sv & 0xff);
            data[i * 2 + 1] = (byte)((sv >> 8) & 0xff);
        }
        var w = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Stereo = false, Data = data };
        if (loop)
        {
            w.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            w.LoopBegin = 0;
            w.LoopEnd = n;
        }
        return w;
    }

    static AudioStreamWav Generate(string name)
    {
        var rnd = new Random(name.GetHashCode());
        float Noise() => (float)(rnd.NextDouble() * 2 - 1);
        float lp = 0f, lp2 = 0f;
        float Sin(float t, float hz) => Mathf.Sin(t * hz * Mathf.Tau);
        float Saw(float t, float hz) => 2f * (t * hz - Mathf.Floor(t * hz + 0.5f));
        float Sq(float t, float hz) => Sin(t, hz) >= 0 ? 1f : -1f;
        float phase = 0f;
        float Sweep(float hz) { phase += hz / Rate; return Mathf.Sin(phase * Mathf.Tau); }

        switch (name)
        {
            case "flame":
                return Build(1f, t => { lp += (Noise() - lp) * 0.18f; float crackle = rnd.NextDouble() < 0.002 ? Noise() : 0; return lp * 0.9f + crackle * 0.5f; }, true);
            case "pulse":
                return Build(0.16f, t => Sq(t, Mathf.Lerp(900, 250, t / 0.16f)) * Mathf.Exp(-t * 22) * 0.5f);
            case "shotgun":
                return Build(0.4f, t => { lp += (Noise() - lp) * 0.35f; return (lp * 1.3f + Sin(t, 55) * 0.6f) * Mathf.Exp(-t * 11); });
            case "spike":
                return Build(0.25f, t => (Sweep(Mathf.Lerp(1400, 300, t / 0.25f)) * 0.4f + Noise() * 0.25f) * Mathf.Exp(-t * 12));
            case "melee":
                return Build(0.22f, t => (Sin(t, 110) * 0.8f + Noise() * 0.3f * Mathf.Exp(-t * 60)) * Mathf.Exp(-t * 18));
            case "buzz":
                return Build(0.5f, t => Saw(t, 140) * (0.55f + 0.45f * Sin(t, 30)) * 0.35f, true);
            case "chitter":
                return Build(0.45f, t => { float c = (t * 33f) % 1f; return c < 0.25f ? Noise() * Sin(t, 2600) * (1 - c * 4) * 0.7f : 0f; });
            case "screech":
                return Build(0.9f, t => { float env = Mathf.Min(t * 10, 1) * Mathf.Exp(-t * 2.5f); return (Saw(t, 85 + 20 * Sin(t, 7)) * 0.6f + Noise() * 0.4f) * env; });
            case "squirrel_roar":
                return Build(0.6f, t => (Saw(t, 160 + 45 * Sin(t, 12)) * 0.5f + Noise() * 0.3f) * Mathf.Min(t * 25, 1) * Mathf.Exp(-t * 5));
            case "hit":
                return Build(0.09f, t => Noise() * Mathf.Exp(-t * 45) * 0.7f);
            case "squish":
                return Build(0.5f, t => { lp += (Noise() - lp) * 0.08f; return (lp * 2f + Sweep(Mathf.Lerp(320, 70, t * 2)) * 0.4f) * Mathf.Exp(-t * 6); });
            case "explosion":
                return Build(1.1f, t => { lp += (Noise() - lp) * 0.06f; return (lp * 3f + Sin(t, 45) * 0.5f) * Mathf.Exp(-t * 3.5f); });
            case "turret":
                return Build(0.13f, t => (Noise() * 0.6f + Sin(t, 190) * 0.6f) * Mathf.Exp(-t * 30));
            case "legs":
                return Build(1.1f, t =>
                {
                    float clunk1 = Sin(t, 80) * Mathf.Exp(-t * 25);
                    float clunk2 = t > 0.85f ? Sin(t, 70) * Mathf.Exp(-(t - 0.85f) * 25) : 0f;
                    float whirr = (t > 0.1f && t < 0.85f) ? Saw(t, Mathf.Lerp(220, 120, t)) * 0.25f : 0f;
                    return clunk1 + clunk2 + whirr;
                });
            case "rumble":
                return Build(2f, t => { lp += (Noise() - lp) * 0.03f; lp2 += (lp - lp2) * 0.1f; return lp2 * 4f; }, true);
            case "pickup":
                return Build(0.3f, t => Sin(t, t < 0.1f ? 600 : t < 0.2f ? 800 : 1050) * 0.4f * (1 - t / 0.3f));
            case "hurt":
                return Build(0.25f, t => (Sweep(Mathf.Lerp(240, 90, t * 4)) * 0.6f + Noise() * 0.2f) * Mathf.Exp(-t * 9));
            case "ui":
                return Build(0.06f, t => Sin(t, 1100) * 0.3f * (1 - t / 0.06f));
            case "warp":
                return Build(1.6f, t => (Sweep(Mathf.Lerp(90, 2200, t / 1.6f)) * 0.3f + Noise() * 0.15f) * Mathf.Sin(t / 1.6f * Mathf.Pi));
            case "alarm":
                return Build(0.6f, t => t < 0.22f ? Sq(t, 880) * 0.25f : 0f, true);
            case "spit":
                return Build(0.3f, t => { lp += (Noise() - lp) * 0.3f; return (lp + Sweep(Mathf.Lerp(700, 200, t / 0.3f)) * 0.3f) * Mathf.Exp(-t * 10); });
            case "shed":
                return Build(0.6f, t => { float c = rnd.NextDouble() < 0.02 ? 1f : 0f; lp += (Noise() * c - lp) * 0.5f; return lp * 2f * (1 - t / 0.6f); });
            case "click":
                return Build(0.05f, t => Noise() * Mathf.Exp(-t * 90) * 0.4f);
            default:
                return Build(0.1f, t => Sin(t, 440) * 0.3f);
        }
    }
}
