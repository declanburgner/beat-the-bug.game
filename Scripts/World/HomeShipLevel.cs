using System;
using System.Collections.Generic;
using BeatTheBug.Core;
using BeatTheBug.Player;
using BeatTheBug.StarMap;
using Godot;

namespace BeatTheBug.World;

public enum HomeShipRoom { Hangar, Hall, TestingRange, Cafeteria, Planning, MerchStore }

public partial class HomeShipLevel : LevelBase
{
    public static readonly Vector3 MapPosition = new(0, 50, 40);
    public HomeShipRoom CurrentRoom { get; private set; }
    public bool WeaponsAllowed => CurrentRoom == HomeShipRoom.TestingRange;
    public Node3D RoomRoot { get; private set; }
    readonly Dictionary<int, List<float>> _crewHealth = new();
    bool _changingRoom;

    public override void _Ready()
    {
        S.Location = "HomeShip";
        S.CurrentWorld = -1;
        SetupEnvironment(new Color(0.01f, 0.02f, 0.06f), new Color(0.03f, 0.05f, 0.1f),
            Colors.Black, Colors.Black, 0, Colors.White, 0.8f, new Vector3(-60, 30, 0), 0.8f);
        CreateHud();
        SpawnPlayer(new Vector3(0, 0.1f, 3), 0);
        LoadRoom(HomeShipRoom.Hangar, new Vector3(0, 0.1f, 3), 0);
        Hud.ShowCenter("WELCOME HOME", 3f);
        Main.I.SaveGame(false);
    }

    void ChangeRoom(HomeShipRoom room, Vector3 entry, float yaw = 0)
    {
        if (_changingRoom) return;
        _changingRoom = true;
        Callable.From(() =>
        {
            LoadRoom(room, entry, yaw);
            _changingRoom = false;
        }).CallDeferred();
    }

    protected void LoadRoom(HomeShipRoom room, Vector3 entry, float yaw)
    {
        Player.Weapons.StopFiring();
        Player.ClearInteractionFocus();
        if (RoomRoot != null)
        {
            if (CurrentRoom == HomeShipRoom.Hangar)
            {
                _crewHealth.Clear();
                foreach (var child in RoomRoot.GetChildren())
                    if (child is FactionNpc { IsTroop: true } npc)
                    {
                        int faction = (int)npc.Settlement.Faction;
                        if (!_crewHealth.TryGetValue(faction, out var health))
                            _crewHealth[faction] = health = new List<float>();
                        health.Add(npc.Health);
                    }
            }
            RemoveChild(RoomRoot);
            RoomRoot.Free();
        }
        CurrentRoom = room;
        RoomRoot = new Node3D { Name = room.ToString() };
        AddChild(RoomRoot);
        bool hall = room == HomeShipRoom.Hall;
        BuildShell(hall ? 8f : 24f, hall ? 30f : 40f, hall ? -11f : -12f);
        switch (room)
        {
            case HomeShipRoom.Hangar: BuildHangar(); break;
            case HomeShipRoom.Hall: BuildHall(); break;
            case HomeShipRoom.TestingRange: BuildTestingRange(); break;
            case HomeShipRoom.Cafeteria: BuildCafeteria(); break;
            case HomeShipRoom.Planning: BuildPlanning(); break;
            case HomeShipRoom.MerchStore: BuildMerchStore(); break;
            default: throw new ArgumentOutOfRangeException(nameof(room));
        }
        Player.GlobalPosition = entry;
        Player.Rotation = new Vector3(0, yaw, 0);
        Player.Velocity = Vector3.Zero;
        Player.Pet?.Reposition();
        Hud.ShowCenter(RoomName(room).ToUpperInvariant(), 2f);
        Hud.SetObjective($"HOME SHIP - {RoomName(room)}\nUse E at doors to change rooms.\n"
            + (WeaponsAllowed ? "Weapons enabled. Shoot the straw Whimp to test damage." : "Safe zone. Weapons disabled."));
    }

    static string RoomName(HomeShipRoom room) => room switch
    {
        HomeShipRoom.TestingRange => "Weapons testing room",
        HomeShipRoom.Planning => "Cockpit / planning room",
        HomeShipRoom.MerchStore => "Merch store",
        _ => room.ToString(),
    };

    void BuildShell(float width, float length, float center)
    {
        var metal = Mat.Color(new Color(0.25f, 0.3f, 0.36f), 0.6f, 0.5f);
        Mat.StaticBox(RoomRoot, new Vector3(width, 1, length), new Vector3(0, -0.5f, center), metal);
        foreach (float side in new[] { -width / 2, width / 2 })
            Mat.StaticBox(RoomRoot, new Vector3(1, 7, length), new Vector3(side, 3, center), metal);
        foreach (float end in new[] { center + length / 2, center - length / 2 })
            Mat.StaticBox(RoomRoot, new Vector3(width, 7, 1), new Vector3(0, 3, end), metal);
        Mat.StaticBox(RoomRoot, new Vector3(width, 1, length), new Vector3(0, 7, center), metal);
        for (int i = 0; i < 4; i++)
            RoomRoot.AddChild(new OmniLight3D
            {
                Position = new Vector3(0, 5, -i * 8), LightColor = new Color(0.6f, 0.8f, 1f),
                LightEnergy = 2f, OmniRange = 16f,
            });
    }

    void AddDoor(Vector3 position, HomeShipRoom destination, Vector3 entry, float doorYaw = 0, float entryYaw = 0)
    {
        RoomRoot.AddChild(new HomeShipDoor
        {
            Position = position, Rotation = new Vector3(0, doorYaw, 0),
            Destination = RoomName(destination), Enter = () => ChangeRoom(destination, entry, entryYaw),
        });
    }

    void AddHallReturn()
    {
        float z = CurrentRoom == HomeShipRoom.TestingRange ? -4f : -15f;
        AddDoor(new Vector3(0, 0, 7.3f), HomeShipRoom.Hall, new Vector3(1.5f, 0.1f, z), entryYaw: Mathf.Pi / 2);
    }

    void BuildHangar()
    {
        var parkedShip = new Node3D { Position = new Vector3(0, 1.6f, -18), Scale = Vector3.One * 0.7f };
        RoomRoot.AddChild(parkedShip);
        BuildMapModel(parkedShip);
        AddMerchant("SHIP MECHANIC", new Vector3(-6, 0.1f, -7), () => ShowShop("Ship mechanic",
            new[] { ("Repair 50% hull - 500 score", HomeShopItem.Repair) }));
        SpawnCrew();
        AddDoor(new Vector3(0, 0, -31.3f), HomeShipRoom.Hall, new Vector3(0, 0.1f, 1));
        RoomRoot.AddChild(new ShipTerminal
        {
            Position = new Vector3(4, 0.9f, 4), Prompt = "Return to the star map",
            Activated = () => Main.I.ShowStarMap(),
        });
    }

    void BuildHall()
    {
        AddDoor(new Vector3(0, 0, 3.3f), HomeShipRoom.Hangar, new Vector3(0, 0.1f, -28), entryYaw: Mathf.Pi);
        AddDoor(new Vector3(3.3f, 0, -4), HomeShipRoom.TestingRange, new Vector3(0, 0.1f, 3), Mathf.Pi / 2);
        AddDoor(new Vector3(3.3f, 0, -15), HomeShipRoom.Cafeteria, new Vector3(0, 0.1f, 3), Mathf.Pi / 2);
        AddDoor(new Vector3(-3.3f, 0, -9), HomeShipRoom.MerchStore, new Vector3(0, 0.1f, 3), -Mathf.Pi / 2);
        AddDoor(new Vector3(0, 0, -25.3f), HomeShipRoom.Planning, new Vector3(0, 0.1f, 3));
    }

    void BuildTestingRange()
    {
        AddHallReturn();
        AddMerchant("AMMO MERCHANT", new Vector3(-7, 0.1f, -4), ShowAmmoShop);
        RoomRoot.AddChild(new TrainingDummy { Position = new Vector3(0, 0, -22) });
        var lane = Mat.Color(new Color(0.7f, 0.6f, 0.15f));
        foreach (float x in new[] { -2f, 2f })
            Mat.Box(RoomRoot, new Vector3(0.1f, 0.02f, 22), new Vector3(x, 0.02f, -10), lane);
        Mat.StaticBox(RoomRoot, new Vector3(8, 4, 1), new Vector3(0, 2, -25),
            Mat.Color(new Color(0.15f, 0.17f, 0.2f)));
    }

    void BuildCafeteria()
    {
        AddHallReturn();
        AddMerchant("Chef Skippy", new Vector3(0, 0.1f, -19), () => ShowShop("Chef Skippy",
            new[] { ("10 health melons - 250 score", HomeShopItem.Melons) }), isChef: true);
        foreach (float x in new[] { -6f, 6f })
        {
            Mat.StaticBox(RoomRoot, new Vector3(4, 0.2f, 6), new Vector3(x, 1, -6), Mat.Color(new Color(0.5f, 0.3f, 0.15f)));
            foreach (float side in new[] { -1.5f, 1.5f })
                Mat.StaticBox(RoomRoot, new Vector3(0.7f, 0.5f, 6), new Vector3(x + side, 0.25f, -6),
                    Mat.Color(new Color(0.3f, 0.35f, 0.4f)));
        }
        var hiddenBalloon = new Node3D
        {
            Name = "HiddenSquirrelBalloon", Position = new Vector3(6.8f, 0.08f, -8.3f), Scale = Vector3.One * 1.2f,
        };
        RoomRoot.AddChild(hiddenBalloon);
        SquirrelBalloonVisual.Build(hiddenBalloon, includeHand: false);
    }

    void BuildPlanning()
    {
        AddDoor(new Vector3(0, 0, 7.3f), HomeShipRoom.Hall, new Vector3(0, 0.1f, -23), entryYaw: Mathf.Pi);
        AddMerchant("TROOP RECRUITER", new Vector3(-6, 0.1f, -6), () => ShowShop("Troop recruiter",
            new[] { ("Hire human survivor troop - 1000 score", HomeShopItem.Troop) }));
        Mat.StaticBox(RoomRoot, new Vector3(6, 1, 5), new Vector3(0, 0.5f, -14),
            Mat.Color(new Color(0.15f, 0.3f, 0.4f)));
        Mat.Sphere(RoomRoot, 1.2f, new Vector3(0, 2, -14), Mat.Emissive(new Color(0.2f, 0.6f, 1f), 1.5f));
        RoomRoot.AddChild(new ShipTerminal
        {
            Position = new Vector3(0, 1, -24), Prompt = "Open star map / plan next mission",
            Activated = () => Main.I.ShowStarMap(),
        });
        Mat.Box(RoomRoot, new Vector3(18, 3, 0.1f), new Vector3(0, 3.5f, -31.3f),
            Mat.Emissive(new Color(0.03f, 0.08f, 0.2f), 1f));
    }

    void BuildMerchStore()
    {
        AddDoor(new Vector3(0, 0, 7.3f), HomeShipRoom.Hall, new Vector3(-1.5f, 0.1f, -9), entryYaw: -Mathf.Pi / 2);
        AddMerchant("MERCH MERCHANT", new Vector3(0, 0.1f, -10), () => ShowShop("Merch merchant",
            new[]
            {
                ("Squirrel balloon (cosmetic) - 100 score", HomeShopItem.SquirrelBalloon),
                ("White Bunny pet - 250 score", HomeShopItem.WhiteBunny),
                ("Foxy pet - 250 score", HomeShopItem.Foxy),
                ("Chameleon pet - 250 score", HomeShopItem.Chameleon),
            }));
        var display = new Node3D { Position = new Vector3(4, 1, -8), Scale = Vector3.One * 2f };
        RoomRoot.AddChild(display);
        SquirrelBalloonVisual.Build(display);
    }

    Settlement CrewSettlement(FactionId faction) => new()
    {
        Faction = faction,
        Info = new WorldInfo { Faction = faction, DefaultRelationship = Relationship.Allied },
        Record = new WorldRecord { Relationship = (int)Relationship.Allied },
    };

    void AddMerchant(string name, Vector3 position, Action trade, bool isChef = false)
    {
        var settlement = CrewSettlement(isChef ? FactionId.Squirrels : FactionId.Survivors);
        var npc = new FactionNpc { Settlement = settlement, Position = position, IsChef = isChef, OnTrade = _ => trade() };
        settlement.Members.Add(npc);
        RoomRoot.AddChild(npc);
        npc.AddChild(new Label3D
        {
            Text = name, Position = Vector3.Up * (isChef ? 1.45f : 2.5f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 28,
        });
        float counterHeight = isChef ? 0.4f : 0.9f;
        Mat.StaticBox(RoomRoot, new Vector3(3, counterHeight, 1), position + new Vector3(0, counterHeight / 2f - 0.1f, 1.2f),
            Mat.Color(new Color(0.25f, 0.4f, 0.5f)));
    }

    void SpawnCrew()
    {
        int index = 0;
        foreach (var pair in S.Troops)
        {
            var settlement = CrewSettlement((FactionId)pair.Key);
            for (int i = 0; i < pair.Value && index < Ship.EscortWing.MaxShips; i++, index++)
                SpawnCrewMember(settlement, index, _crewHealth.TryGetValue(pair.Key, out var health) && i < health.Count ? health[i] : 90f);
        }
    }

    void SpawnCrewMember(Settlement settlement, int index, float health = 90f)
    {
        var npc = new FactionNpc
        {
            Settlement = settlement, IsTroop = true, Health = health,
            Position = new Vector3(-4 + index % 5 * 2, 0.1f, -5 - index / 5 * 2),
        };
        settlement.Members.Add(npc);
        RoomRoot.AddChild(npc);
    }

    void ShowAmmoShop() => ShowShop("Ammo merchant", new[]
    {
        ("100 fuel - 100 score", HomeShopItem.Fuel),
        ("30 cells - 100 score", HomeShopItem.Cells),
        ("12 scattergun shells - 100 score", HomeShopItem.Shells),
        ("10 spikes - 100 score", HomeShopItem.Spikes),
        ("2 rockets - 100 score", HomeShopItem.Rockets),
        ("Deployable pulse turret - 500 score", HomeShopItem.Turret),
    });

    void ShowShop(string merchant, IEnumerable<(string Label, HomeShopItem Item)> offers)
    {
        var options = new List<(string, Action)>();
        foreach (var (label, item) in offers)
            options.Add((label, () =>
            {
                bool purchased = HomeShipShop.TryPurchase(S, item, out string message);
                Hud.ShowMessage(message, purchased ? new Color(0.5f, 1f, 0.5f) : Colors.Orange);
                if (purchased) Main.I.SaveGame(false);
            }));
        options.Add(("Leave", () => Dialogue.Close()));
        Dialogue.Show(merchant, $"Score: {S.Score:0.#} | Hull: {S.ShipHull:0}/{S.ShipMaxHull:0} | Melons: {S.HealthMelons} | Troops: {S.TotalTroops}/{Ship.EscortWing.MaxShips}", options);
    }

    public static void BuildMapModel(Node3D parent)
    {
        var hull = Mat.Color(new Color(0.4f, 0.6f, 0.75f), 0.45f, 0.6f);
        Mat.Box(parent, new Vector3(8, 3, 16), Vector3.Zero, hull);
        Mat.Box(parent, new Vector3(15, 0.7f, 6), new Vector3(0, -0.5f, 3), hull);
        Mat.Box(parent, new Vector3(4, 1.4f, 4), new Vector3(0, 2, -3), hull);
        foreach (float side in new[] { -3f, 3f })
            Mat.Sphere(parent, 0.7f, new Vector3(side, 0, 8), Mat.Emissive(new Color(0.2f, 0.6f, 1f), 3f));
    }

    protected override (Vector3 Pos, float Yaw) RespawnPoint() => (new Vector3(0, 0.1f, 3), 0);
}
