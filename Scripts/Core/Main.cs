using System;
using BeatTheBug.StarMap;
using BeatTheBug.UI;
using BeatTheBug.World;
using Godot;

namespace BeatTheBug.Core;

/// <summary>Root node: owns game state and switches between screens/levels.</summary>
public partial class Main : Node
{
    public static Main I { get; private set; }
    public static GameState State => I?._state;

    public Galaxy Galaxy { get; private set; }
    public Node3D LevelRoot => _screen as Node3D;
    public bool InDialogue { get; set; }

    GameState _state;
    Node _screen;
    bool _pausable;
    PauseMenu _pause;

    public override void _Ready()
    {
        I = this;
        ProcessMode = ProcessModeEnum.Always;
        Settings.Load();
        _pause = new PauseMenu();
        AddChild(_pause);
        ShowMainMenu();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("pause") && _pausable && !InDialogue && !_pause.InSettings)
        {
            SetPaused(!GetTree().Paused);
            GetViewport().SetInputAsHandled();
        }
    }

    public void SetPaused(bool paused)
    {
        GetTree().Paused = paused;
        _pause.Visible = paused;
        if (paused)
        {
            _pause.RefreshAchievements();
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        else RestoreMouse();
    }

    public void RestoreMouse()
    {
        Input.MouseMode = _screen is Node3D && !InDialogue ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }

    void SetScreen(Func<Node> factory, bool pausable)
    {
        Callable.From(() =>
        {
            GetTree().Paused = false;
            _pause.Visible = false;
            InDialogue = false;
            if (_screen != null)
            {
                RemoveChild(_screen);
                _screen.QueueFree();
            }
            _screen = factory();
            _screen.ProcessMode = ProcessModeEnum.Pausable;
            AddChild(_screen);
            _pausable = pausable;
            RestoreMouse();
        }).CallDeferred();
    }

    public void ShowMainMenu() => SetScreen(() => new MainMenu(), false);

    public void NewGame(ulong seed)
    {
        _state = GameState.CreateNew(seed);
        Galaxy = new Galaxy(seed);
        _state.Save();
        SetScreen(() => new Level1(), true);
    }

    public bool ContinueGame()
    {
        var s = GameState.Load();
        if (s == null || s.RunEnded) return false;
        _state = s;
        Galaxy = new Galaxy(s.Seed);
        _state.UpgradeEnemyFleet(Galaxy);
        _state.NormalizeGalaxy(Galaxy);
        switch (s.Location)
        {
            case "Level1": SetScreen(() => new Level1(), true); break;
            case "Planet" when s.CurrentWorld >= 0: LandOn(s.CurrentStar, s.CurrentWorld, true); break;
            case "SpaceBattle": EnterSpaceBattle(s.CurrentEnemyShip); break;
            case "Boarding": BoardEnemyShip(s.CurrentEnemyShip); break;
            case "HomeShip": VisitHomeShip(); break;
            default: ShowStarMap(); break;
        }
        return true;
    }

    public void CompleteLevel1()
    {
        _state.Level1Complete = true;
        _state.CurrentStar = Galaxy.HomeStar;
        _state.MarkExplored(Galaxy.HomeStar);
        ShowStarMap();
    }

    public void ShowStarMap()
    {
        // Never let a save/sync failure block the screen change.
        try
        {
            if (_screen is ILevel l) l.SyncToState();
            _state.Location = "StarMap";
            _state.CurrentWorld = -1;
            _state.Save();
        }
        catch (Exception ex)
        {
            GD.PushError($"Saving before star map failed: {ex}");
        }
        SetScreen(() => new StarMapScreen(), true);
    }

    public void LandOn(int star, int world, bool alreadyLanded)
    {
        _state.Location = "Planet";
        _state.CurrentStar = star;
        _state.CurrentWorld = world;
        SetScreen(() => new PlanetLevel { StarId = star, WorldIndex = world, StartLanded = alreadyLanded }, true);
    }

    public void SaveGame(bool announce = true)
    {
        if (_state == null) return;
        if (_screen is ILevel l) l.SyncToState();
        _state.Save();
        if (announce) Player.PlayerHud.Current?.ShowMessage("Game saved.", new Color(0.6f, 0.9f, 1f));
    }

    public void VisitHomeShip()
    {
        if (_screen is ILevel level) level.SyncToState();
        _state.Location = "HomeShip";
        _state.CurrentWorld = -1;
        _state.Save();
        SetScreen(() => new HomeShipLevel(), true);
    }

    public void EnterSpaceBattle(int shipId)
    {
        if (shipId < 0 || shipId >= Galaxy.EnemyShips.Count)
        {
            GD.PushError($"Invalid enemy ship destination: {shipId}");
            ShowStarMap();
            return;
        }
        if (_screen is ILevel level) level.SyncToState();
        _state.CurrentEnemyShip = shipId;
        _state.CurrentStar = Galaxy.EnemyShips[shipId].Star;
        _state.MarkExplored(_state.CurrentStar);
        _state.Location = "SpaceBattle";
        _state.Save();
        SetScreen(() => new SpaceBattleLevel { ShipId = shipId }, true);
    }

    public void BoardEnemyShip(int shipId)
    {
        if (shipId < 0 || shipId >= Galaxy.EnemyShips.Count ||
            !Galaxy.EnemyShips[shipId].Boardable || _state.DestroyedEnemyShips.Contains(shipId))
        {
            GD.PushError($"Enemy ship cannot be boarded: {shipId}");
            ShowStarMap();
            return;
        }
        if (_screen is ILevel level) level.SyncToState();
        _state.CurrentEnemyShip = shipId;
        _state.Location = "Boarding";
        _state.Save();
        SetScreen(() => new BoardingLevel { ShipId = shipId }, true);
    }

    public void GameOver(string reason) => SetScreen(() => new GameOverScreen { Reason = reason }, false);

    public void QuitToMenu() => ShowMainMenu();
}
