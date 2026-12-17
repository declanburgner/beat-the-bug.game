using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.Player;
using BeatTheBug.UI;
using Godot;

namespace BeatTheBug.World;

/// <summary>Shared setup for playable 3D levels: environment, navigation, player, HUD, dialogue, respawn.</summary>
public abstract partial class LevelBase : Node3D, ILevel
{
    protected PlayerController Player;
    protected PlayerHud Hud;
    protected NavigationRegion3D Nav;
    public DialoguePanel Dialogue { get; private set; }
    protected GameState S => Main.State;

    protected void SetupEnvironment(Color skyTop, Color horizon, Color groundColor, Color fog, float fogDensity, Color sun, float sunEnergy, Vector3 sunRotDeg, float ambient)
    {
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky
            {
                SkyMaterial = new ProceduralSkyMaterial
                {
                    SkyTopColor = skyTop,
                    SkyHorizonColor = horizon,
                    GroundBottomColor = groundColor.Darkened(0.5f),
                    GroundHorizonColor = horizon,
                },
            },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = ambient,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            GlowEnabled = true,
            GlowIntensity = 0.9f,
            GlowBloom = 0.1f,
            FogEnabled = fogDensity > 0f,
            FogLightColor = fog,
            FogDensity = fogDensity,
            SsaoEnabled = true,
        };
        AddChild(new WorldEnvironment { Environment = env });
        var light = new DirectionalLight3D { LightColor = sun, LightEnergy = sunEnergy, ShadowEnabled = true, RotationDegrees = sunRotDeg };
        light.DirectionalShadowMaxDistance = 120f;
        AddChild(light);
    }

    protected void CreateNav()
    {
        var mesh = new NavigationMesh
        {
            GeometryParsedGeometryType = NavigationMesh.ParsedGeometryType.StaticColliders,
            GeometryCollisionMask = Layers.World,
            AgentRadius = 0.6f,
            AgentHeight = 1.8f,
            AgentMaxClimb = 0.6f,
            AgentMaxSlope = 40f,
        };
        Nav = new NavigationRegion3D { NavigationMesh = mesh };
        AddChild(Nav);
    }

    protected void BakeNav() => Nav.BakeNavigationMesh(true);

    protected void CreateHud()
    {
        Hud = new PlayerHud();
        AddChild(Hud);
        Dialogue = new DialoguePanel();
        AddChild(Dialogue);
    }

    protected PlayerController SpawnPlayer(Vector3 pos, float yaw)
    {
        Player = new PlayerController { Position = pos, Rotation = new Vector3(0, yaw, 0) };
        AddChild(Player);
        return Player;
    }

    protected T AddBug<T>(Vector3 pos, float patrol = 8f) where T : BugBase, new()
    {
        var b = new T { Position = pos, PatrolRadius = patrol };
        AddChild(b);
        return b;
    }

    public virtual void SyncToState() => Player?.SyncToState(S);

    protected abstract (Vector3 Pos, float Yaw) RespawnPoint();

    public void OnPlayerDied()
    {
        bool respawn = S.TryPayForRespawn();
        SyncToState();
        S.Save();
        GetTree().CreateTimer(2.5, false).Timeout += () =>
        {
            if (!IsInstanceValid(this) || Player == null) return;
            if (!respawn)
            {
                Main.I.GameOver("You need 50 score to respawn. Your run has ended.");
                return;
            }
            var (pos, yaw) = RespawnPoint();
            Player.Respawn(pos, yaw);
            SyncToState();
            S.Save();
            Hud?.ShowMessage("Respawned (-50 score).", new Color(0.7f, 0.9f, 1f));
            foreach (var n in GetTree().GetNodesInGroup("bugs"))
                if (n is BugBase b && b.GlobalPosition.DistanceTo(pos) < 12f) b.Knockback((b.GlobalPosition - pos).Normalized() * 20f);
        };
    }
}
