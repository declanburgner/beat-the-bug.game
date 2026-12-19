using System.Collections.Generic;
using Godot;

namespace BeatTheBug.Core;

/// <summary>Registers input actions at runtime and supports rebinding.</summary>
public static class InputSetup
{
    public static readonly (string Action, string Label)[] Rebindable =
    {
        ("move_forward", "Move Forward"), ("move_back", "Move Back"), ("move_left", "Move Left"), ("move_right", "Move Right"),
        ("jump", "Jump"), ("sprint", "Sprint / Air Brake"), ("crouch", "Crouch"), ("interact", "Interact"),
        ("fire", "Fire"), ("reload", "Reload"), ("melee", "Melee"),
        ("weapon_1", "Weapon 1"), ("weapon_2", "Weapon 2"), ("weapon_3", "Weapon 3"), ("weapon_4", "Weapon 4"),
        ("weapon_5", "Weapon 5"), ("weapon_6", "Weapon 6"), ("weapon_7", "Weapon 7"),
        ("health_melons", "Health Melons"), ("place_turret", "Place / Pick Up Turret"),
        ("deploy_legs", "Deploy Landing Legs"),
    };

    static readonly Dictionary<string, InputEvent> Defaults = new()
    {
        ["move_forward"] = Key(Godot.Key.W), ["move_back"] = Key(Godot.Key.S),
        ["move_left"] = Key(Godot.Key.A), ["move_right"] = Key(Godot.Key.D),
        ["jump"] = Key(Godot.Key.Space), ["sprint"] = Key(Godot.Key.Shift), ["crouch"] = Key(Godot.Key.Ctrl),
        ["interact"] = Key(Godot.Key.E), ["fire"] = Mouse(MouseButton.Left), ["reload"] = Key(Godot.Key.R),
        ["melee"] = Key(Godot.Key.V), ["weapon_1"] = Key(Godot.Key.Key1), ["weapon_2"] = Key(Godot.Key.Key2),
        ["weapon_3"] = Key(Godot.Key.Key3), ["weapon_4"] = Key(Godot.Key.Key4), ["deploy_legs"] = Key(Godot.Key.G),
        ["weapon_5"] = Key(Godot.Key.Key5), ["weapon_6"] = Key(Godot.Key.Key6),
        ["weapon_7"] = Key(Godot.Key.Key7),
        ["health_melons"] = Key(Godot.Key.Key8),
        ["place_turret"] = Key(Godot.Key.Q),
        ["pause"] = Key(Godot.Key.Escape),
    };

    static InputEvent Key(Key k) => new InputEventKey { PhysicalKeycode = k };
    static InputEvent Mouse(MouseButton b) => new InputEventMouseButton { ButtonIndex = b };

    public static void Init(Dictionary<string, string> saved)
    {
        foreach (var (action, ev) in Defaults)
        {
            if (!InputMap.HasAction(action)) InputMap.AddAction(action, 0.2f);
            InputMap.ActionEraseEvents(action);
            var use = saved != null && saved.TryGetValue(action, out var s) ? Deserialize(s) ?? ev : ev;
            InputMap.ActionAddEvent(action, use);
        }
    }

    public static void Rebind(string action, InputEvent ev)
    {
        InputMap.ActionEraseEvents(action);
        InputMap.ActionAddEvent(action, ev);
    }

    public static string Describe(string action)
    {
        foreach (var ev in InputMap.ActionGetEvents(action))
        {
            if (ev is InputEventKey k) return OS.GetKeycodeString(k.PhysicalKeycode != Godot.Key.None ? k.PhysicalKeycode : k.Keycode);
            if (ev is InputEventMouseButton m) return $"Mouse {m.ButtonIndex}";
        }
        return "-";
    }

    public static string Serialize(string action)
    {
        foreach (var ev in InputMap.ActionGetEvents(action))
        {
            if (ev is InputEventKey k) return $"key:{(long)(k.PhysicalKeycode != Godot.Key.None ? k.PhysicalKeycode : k.Keycode)}";
            if (ev is InputEventMouseButton m) return $"mouse:{(long)m.ButtonIndex}";
        }
        return "";
    }

    static InputEvent Deserialize(string s)
    {
        var parts = s.Split(':');
        if (parts.Length != 2 || !long.TryParse(parts[1], out var v)) return null;
        return parts[0] switch
        {
            "key" => new InputEventKey { PhysicalKeycode = (Key)v },
            "mouse" => new InputEventMouseButton { ButtonIndex = (MouseButton)v },
            _ => null,
        };
    }
}

/// <summary>User settings persisted to user://settings.cfg.</summary>
public static class Settings
{
    const string Path = "user://settings.cfg";
    public static float MouseSensitivity = 0.0025f;
    public static float MasterVolume = 0.8f;
    public static bool Fullscreen;
    public static bool VSync = true;

    public static void Load()
    {
        var cfg = new ConfigFile();
        var bindings = new Dictionary<string, string>();
        if (cfg.Load(Path) == Error.Ok)
        {
            MouseSensitivity = (float)cfg.GetValue("settings", "mouse_sensitivity", MouseSensitivity);
            MasterVolume = (float)cfg.GetValue("settings", "master_volume", MasterVolume);
            Fullscreen = (bool)cfg.GetValue("settings", "fullscreen", Fullscreen);
            VSync = (bool)cfg.GetValue("settings", "vsync", VSync);
            if (cfg.HasSection("bindings"))
                foreach (var key in cfg.GetSectionKeys("bindings"))
                    bindings[key] = (string)cfg.GetValue("bindings", key);
        }
        InputSetup.Init(bindings);
        Apply();
    }

    public static void Apply()
    {
        AudioServer.SetBusVolumeDb(0, Mathf.LinearToDb(Mathf.Max(MasterVolume, 0.0001f)));
        DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("settings", "mouse_sensitivity", MouseSensitivity);
        cfg.SetValue("settings", "master_volume", MasterVolume);
        cfg.SetValue("settings", "fullscreen", Fullscreen);
        cfg.SetValue("settings", "vsync", VSync);
        foreach (var (action, _) in InputSetup.Rebindable)
            cfg.SetValue("bindings", action, InputSetup.Serialize(action));
        cfg.Save(Path);
    }
}
