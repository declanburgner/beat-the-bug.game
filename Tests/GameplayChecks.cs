using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using BeatTheBug.Core;
using BeatTheBug.Enemies;
using BeatTheBug.World;
using Godot;

namespace BeatTheBug.Tests;

public partial class GameplayChecks : Node3D
{
    public partial class SpawnerProbe : BugSpawner
    {
        public int NextRoll;
        public bool NextRanged;
        public bool HasLimbs => Rig.ArmL != null || Rig.ArmR != null || Rig.LegL != null || Rig.LegR != null;
        public void AimAt(Node3D target) => Target = target;
        public void Tick(float seconds) => base.UpdateSpecial(seconds);
        protected override int RollSpawn() => NextRoll;
        protected override bool RollRangedWhimp() => NextRanged;
    }

    public partial class RangedWhimpProbe : RangedWhimp
    {
        public void AimAt(Node3D target) => Target = target;
        public void ThinkOnce(float dt) => Think(dt);
        public void Elapse(float seconds) { AttackTimer -= seconds; Think(seconds); }
    }

    public partial class HomeShipProbe : HomeShipLevel
    {
        public override void _Ready()
        {
            CreateHud();
            SpawnPlayer(new Vector3(0, 0.1f, 3), 0);
            Visit(HomeShipRoom.Hangar);
        }

        public void Visit(HomeShipRoom room) => LoadRoom(room, new Vector3(0, 0.1f, 3), 0);
        public Player.PlayerController TestPlayer => Player;
    }

    public partial class ScatterTarget : Node3D, IDamageable
    {
        public Team Team { get; set; } = Team.Bug;
        public bool IsAlive { get; set; } = true;
        public float DamageTaken;
        public int Hits;
        public override void _Ready() => AddToGroup("damageable");
        public void TakeDamage(DamageInfo info) { DamageTaken += info.Amount; Hits++; }
        public void ApplyDot(DamageType type, float dps, float duration) { }
    }

    public override void _Ready() => Callable.From(RunChecks).CallDeferred();

    async void RunChecks()
    {
        ProcessMode = ProcessModeEnum.Disabled;
        var main = new Main();
        var state = new GameState();
        typeof(Main).GetProperty(nameof(Main.I)).SetValue(null, main);
        typeof(Main).GetField("_state", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(main, state);
        try
        {
            CheckRespawnAndPersistence();
            CheckScore(state);
            CheckSpawner(state);
            CheckTowerSpawnRules(state);
            CheckTurrets(state);
            CheckRangedWhimps(state);
            CheckShop();
            CheckHealthMelons();
            CheckHealthInteraction();
            await CheckScatterCone();
            CheckBalloonEquipment(state);
            CheckHomeShipRooms(state);
            await CheckPets(state);
            GD.Print("PASS: score, respawning, persistence, tower tiers and caps, merchant purchases and health melons.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
        finally
        {
            typeof(Main).GetProperty(nameof(Main.I)).SetValue(null, null);
            main.Free();
        }
    }

    void CheckHomeShipRooms(GameState state)
    {
        var home = Add(new HomeShipProbe());
        Require(home.CurrentRoom == HomeShipRoom.Hangar && !home.WeaponsAllowed, "Home entry must load the hangar with weapons disabled.");
        var hangar = home.RoomRoot;
        var oldEffect = new Node3D();
        hangar.AddChild(oldEffect);
        int melons = state.HealthMelons;
        float scoreBeforeRooms = state.Score;
        var mechanic = FindMerchant(hangar);
        Require(mechanic != null && !mechanic.IsChef, "The hangar must contain the mechanic.");
        home.Visit(HomeShipRoom.Hall);
        Require(!GodotObject.IsInstanceValid(hangar) && !GodotObject.IsInstanceValid(mechanic),
            "Changing rooms must free the old geometry and NPCs, not merely hide them.");
        Require(!GodotObject.IsInstanceValid(oldEffect), "Room-owned effects must also be freed on transition.");
        Require(home.RoomRoot.GetChildCount() > 0 && !home.WeaponsAllowed, "The hall must load with weapons disabled.");
        int doors = 0;
        foreach (var child in home.RoomRoot.GetChildren())
            if (child is HomeShipDoor) doors++;
        Require(doors == 5, "The hall must link the hangar, testing range, cafeteria, cockpit and merch store.");
        home.Visit(HomeShipRoom.MerchStore);
        Require(FindMerchant(home.RoomRoot) != null && !home.WeaponsAllowed, "The merch store must have a merchant and remain a safe room.");
        var merchRoom = home.RoomRoot;
        home.Visit(HomeShipRoom.TestingRange);
        Require(!GodotObject.IsInstanceValid(merchRoom), "The merch store must unload like other rooms.");
        Require(home.WeaponsAllowed && FindMerchant(home.RoomRoot) != null, "The testing range must allow weapons and contain an ammo merchant.");
        TrainingDummy dummy = null;
        foreach (var child in home.RoomRoot.GetChildren())
            if (child is TrainingDummy target) dummy = target;
        Require(dummy != null && !dummy.IsInGroup("bugs") && dummy.IsInGroup("damageable"),
            "The range must contain a shootable dummy, not a living bug.");
        float score = state.Score;
        dummy.TakeDamage(new DamageInfo(14f, DamageType.Normal, null));
        Require(dummy.Health == 8f, "Pulse rifle damage must register on the straw dummy.");
        dummy.ApplyDot(DamageType.Poison, 8f, 1f);
        dummy._PhysicsProcess(1);
        Require(!dummy.IsAlive && state.Score == score, "Dummy defeat must not grant score.");
        dummy._PhysicsProcess(2);
        Require(dummy.IsAlive && dummy.Health == dummy.MaxHealth, "The training dummy must reset after two seconds.");
        home.Visit(HomeShipRoom.Cafeteria);
        Require(!GodotObject.IsInstanceValid(dummy) && !home.WeaponsAllowed, "Leaving the range must unload its dummy and disable weapons.");
        var chef = FindMerchant(home.RoomRoot);
        Require(chef != null && chef.IsChef && chef.Settlement.Faction == StarMap.FactionId.Squirrels
            && chef.FindChild("ChefHat", true, false) != null,
            "The cafeteria must contain a squirrel with a chef's hat.");
        Label3D chefLabel = null;
        foreach (var child in chef.GetChildren())
            if (child is Label3D label) chefLabel = label;
        Require(chefLabel != null && chefLabel.Text == "Chef Skippy"
            && chefLabel.Position.Y > 1.3f && chefLabel.Position.Y < 1.6f,
            "Chef Skippy's name tag must sit just above the squirrel's chef hat.");
        var hiddenBalloon = home.RoomRoot.GetNodeOrNull<Node3D>("HiddenSquirrelBalloon");
        Require(hiddenBalloon != null && hiddenBalloon.FindChild("SquirrelBalloon", true, false) != null
            && hiddenBalloon.GlobalPosition.Y < 0.9f && hiddenBalloon is not IInteractable,
            "The cafeteria must hide a decorative squirrel balloon under a table, not a collectible.");
        home.Visit(HomeShipRoom.Planning);
        Require(!GodotObject.IsInstanceValid(hiddenBalloon), "The hidden balloon must unload with the cafeteria.");
        Require(!GodotObject.IsInstanceValid(chef) && FindMerchant(home.RoomRoot) != null && !home.WeaponsAllowed,
            "The cockpit must replace the cafeteria and retain the recruiter.");
        home.Visit(HomeShipRoom.Hangar);
        int roomRoots = 0;
        foreach (var child in home.GetChildren())
            if (child is Node3D && child is not Player.PlayerController) roomRoots++;
        Require(roomRoots == 1, "Only one home-ship room may exist after repeated transitions.");
        Require(state.HealthMelons == melons && state.Score == scoreBeforeRooms,
            "Room transitions and dummy practice must not change saved score or healing inventory.");
        home.Free();
    }

    static FactionNpc FindMerchant(Node room)
    {
        foreach (var child in room.GetChildren())
            if (child is FactionNpc { OnTrade: not null } merchant) return merchant;
        return null;
    }

    sealed class InteractionProbe : IInteractable
    {
        public int Calls;
        public string Prompt => "Talk";
        public bool CanInteract => true;
        public void Interact(Player.PlayerController player) => Calls++;
    }

    async System.Threading.Tasks.Task CheckScatterCone()
    {
        const float foot = 0.3048f;
        foreach (var (feet, expected) in new[]
        {
            (0.5f, 100f), (10f, 100f), (10.001f, 50f), (20f, 50f), (20.001f, 25f), (30f, 25f),
            (30.001f, 12f), (40f, 12f), (40.001f, 6f), (50f, 6f), (50.001f, 3f), (60f, 3f), (60.001f, 0f), (61f, 0f),
        })
            Require(Player.PlayerWeapons.ScatterDamage(feet * foot) == expected, $"Scatter damage at {feet} feet must be {expected}.");
        var arena = Add(new Node3D { Position = new Vector3(100, 50, 100) });
        var player = new Player.PlayerController { InputEnabled = false };
        arena.AddChild(player);
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var muzzle = (Node3D)typeof(Player.PlayerWeapons).GetField("_muzzle", fields).GetValue(player.Weapons);
        var origin = muzzle.GlobalPosition;
        var forward = -player.Camera.GlobalBasis.Z;
        ScatterTarget Target(Vector3 point, Team team = Team.Bug)
        {
            var target = new ScatterTarget { Team = team };
            arena.AddChild(target);
            target.GlobalPosition = point;
            return target;
        }
        var targets = new List<(ScatterTarget Target, float Expected)>();
        foreach (var (feet, damage) in new[] { (5f, 100f), (15f, 50f), (25f, 25f), (35f, 12f), (45f, 6f), (55f, 3f), (61f, 0f) })
            targets.Add((Target(origin + forward * feet * foot), damage));
        targets.Add((Target(origin + forward.Rotated(Vector3.Up, Mathf.DegToRad(6.1f)) * 4f), 50f));
        float widenedEdge = Mathf.Atan(4f * Mathf.Tan(Mathf.DegToRad(6f)));
        targets.Add((Target(origin + forward.Rotated(Vector3.Up, widenedEdge - 0.001f) * 4f), 50f));
        targets.Add((Target(origin + forward.Rotated(Vector3.Up, widenedEdge + 0.001f) * 4f), 0f));
        targets.Add((Target(origin - forward), 0f));
        targets.Add((Target(origin + forward, Team.Player), 0f));
        targets.Add((Target(origin + forward, Team.Neutral), 0f));
        var dead = Target(origin + forward);
        dead.IsAlive = false;
        targets.Add((dead, 0f));
        var npcs = new List<(FactionNpc Npc, float Expected)>();
        foreach (var relation in new[] { StarMap.Relationship.Hostile, StarMap.Relationship.Neutral, StarMap.Relationship.Allied })
        {
            var npc = new FactionNpc
            {
                Settlement = new Settlement
                {
                    Faction = StarMap.FactionId.Survivors, Info = new StarMap.WorldInfo(),
                    Record = new WorldRecord { Relationship = (int)relation },
                },
            };
            arena.AddChild(npc);
            npc.GlobalPosition = origin + forward * 4f - Vector3.Up * npc.AimHeight;
            npcs.Add((npc, relation == StarMap.Relationship.Hostile ? 40f : 90f));
        }
        var dummy = new TrainingDummy();
        arena.AddChild(dummy);
        dummy.GlobalPosition = origin + forward * 11f - Vector3.Up;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var root = Fx.Root(player);
        var before = root.GetChildren();
        var shoot = typeof(Player.PlayerWeapons).GetMethod("Shoot", fields);
        var weapon = Data.Database.Weapon("scattergun");
        shoot.Invoke(player.Weapons, new object[] { weapon });
        foreach (var (target, expected) in targets)
            Require(target.DamageTaken == expected && target.Hits == (expected > 0 ? 1 : 0),
                "A scatter blast must hit every hostile in its cone exactly once, with distance falloff and no friendly fire.");
        foreach (var (npc, expected) in npcs)
            Require(npc.Health == expected, "The cone must damage hostile faction members but spare neutral and allied ones.");
        Require(dummy.Health == 10f, "The range dummy must register doubled scattergun cone damage.");
        MeshInstance3D cone = null;
        foreach (var child in root.GetChildren())
        {
            if (before.Contains(child) || child is not MeshInstance3D mesh) continue;
            Require(cone == null, "A scatter blast must create one cone, not nine pellet visuals.");
            cone = mesh;
        }
        Require(cone != null && cone.Mesh is CylinderMesh { TopRadius: 0 } && cone.IsVisibleInTree(),
            "Scatter fire must show a visible cone.");
        var coneMesh = (CylinderMesh)cone.Mesh;
        Require(cone.ToGlobal(Vector3.Up * coneMesh.Height / 2f).DistanceTo(origin) < 0.001f
            && Mathf.Abs(coneMesh.Height - 60 * foot) < 0.001f
            && Mathf.Abs(coneMesh.BottomRadius / (coneMesh.Height * Mathf.Tan(Mathf.DegToRad(6f))) - 4f) < 0.001f,
            "The visible cone must originate at the barrel, be four times its former width and reach 60 feet.");
        var material = cone.MaterialOverride as StandardMaterial3D;
        Require(material != null && material.EmissionEnabled && material.AlbedoColor.R > 0.9f
            && material.AlbedoColor.G > 0.9f && material.AlbedoColor.B < 0.2f
            && material.Transparency == BaseMaterial3D.TransparencyEnum.Alpha && material.AlbedoColor.A > 0 && material.AlbedoColor.A < 1,
            "The cone must be semi-transparent, yellow and emissive.");
        await ToSignal(GetTree().CreateTimer(0.25), SceneTreeTimer.SignalName.Timeout);
        Require(GodotObject.IsInstanceValid(cone) && !cone.IsQueuedForDeletion(), "The cone must remain visible during its half-second lifetime.");
        await ToSignal(GetTree().CreateTimer(0.35), SceneTreeTimer.SignalName.Timeout);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GodotObject.IsInstanceValid(cone), "The cone must disappear after half a second.");
        var blocked = Target(origin + forward * 3);
        Mat.StaticBox(arena, new Vector3(3, 3, 0.2f), arena.ToLocal(origin + forward * 1.5f), Mat.Color(Colors.Gray));
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        shoot.Invoke(player.Weapons, new object[] { weapon });
        Require(blocked.Hits == 0, "A wall must block scattergun cone damage.");
        foreach (var child in root.GetChildren())
            if (!before.Contains(child)) child.Free();
        arena.Free();
    }

    async System.Threading.Tasks.Task CheckPets(GameState state)
    {
        var savedPet = state.Pet;
        state.Pet = PetKind.WhiteBunny;
        var home = Add(new HomeShipProbe());
        var player = home.TestPlayer;
        player.InputEnabled = false;
        var refresh = typeof(Player.PlayerController).GetMethod("RefreshPet", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(player.Pet != null && player.Pet.Kind == PetKind.WhiteBunny && player.Pet.TopLevel,
            "An owned pet must spawn with the player and move independently.");
        Require(player.Pet.GlobalPosition.DistanceTo(player.GlobalPosition) >= Player.PetFollower.OwnerClearance,
            "A pet must spawn outside its owner's five-foot clearance.");
        Require(player.Camera.IsPositionInFrustum(player.Pet.GlobalPosition + Vector3.Up * 0.3f),
            "The bunny must spawn in the home camera's view, not behind the player.");
        foreach (var kind in new[] { PetKind.Foxy, PetKind.Chameleon })
        {
            var old = player.Pet;
            state.Pet = kind;
            refresh.Invoke(player, null);
            int count = 0;
            foreach (var child in player.GetChildren())
                if (child is Player.PetFollower) count++;
            Require(player.Pet.Kind == kind && old.GetParent() == null && count == 1
                && player.Pet.GetNodeOrNull<Node3D>(kind.ToString()) != null,
                "A replacement pet must remove the old one immediately and build its own model.");
            Require(player.Camera.IsPositionInFrustum(player.Pet.GlobalPosition + Vector3.Up * 0.3f),
                "Each purchased pet must appear in front of the player at home.");
        }
        var pet = player.Pet;
        Require(pet is not IDamageable && pet.CollisionLayer == 0 && pet.CollisionMask == Layers.World
            && !pet.IsInGroup("damageable") && !pet.IsInGroup("bug_targets") && !pet.IsInGroup("bugs"),
            "Pets must be invulnerable, passive, untargetable and unable to block combatants or shots.");
        home.Visit(HomeShipRoom.Hall);
        Require(player.Pet == pet && pet.GlobalPosition.DistanceTo(player.GlobalPosition) < 3,
            "Changing home rooms must bring along the same pet.");
        Require(player.Camera.IsPositionInFrustum(pet.GlobalPosition + Vector3.Up * 0.3f),
            "The pet must remain in view after entering a home room.");
        player.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        pet.Reposition();
        Require(player.Camera.IsPositionInFrustum(pet.GlobalPosition + Vector3.Up * 0.3f),
            "Home pet placement must respect the player's facing direction.");
        player.Rotation = Vector3.Zero;
        var arena = Add(new Node3D { Position = new Vector3(300, 0, 300) });
        Mat.StaticBox(arena, new Vector3(30, 1, 30), Vector3.Down * 0.5f, Mat.Color(Colors.Gray));
        player.Reparent(arena);
        player.GlobalPosition = arena.GlobalPosition + Vector3.Up * 0.1f;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        pet._PhysicsProcess(1.0 / 60);
        Require(pet.IsVisibleInTree() && pet.GlobalPosition.DistanceTo(player.GlobalPosition) < 3,
            "Pets must remain visible outside home and catch up after teleports.");
        Require(pet.GlobalPosition.DistanceTo(player.GlobalPosition) >= Player.PetFollower.OwnerClearance,
            "Mission follow positions must also stay outside five feet.");
        pet.GlobalPosition = player.GlobalPosition + Vector3.Right * 0.5f;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        pet._PhysicsProcess(1.0 / 60);
        Require(pet.Velocity.X > 0, "A pet approached by its owner must move outward, not toward its follow point through the owner.");
        pet.GlobalPosition = player.GlobalPosition + Vector3.Right * 2f;
        for (int i = 0; i < 60; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            pet._PhysicsProcess(1.0 / 60);
            var separation = pet.GlobalPosition - player.GlobalPosition;
            separation.Y = 0;
            Require(separation.Length() >= Player.PetFollower.OwnerClearance - 0.001f,
                "A pet must go around its owner's clearance area when reaching a follow point on the opposite side.");
        }
        player.GlobalPosition += Vector3.Forward * 4;
        float distance = pet.GlobalPosition.DistanceTo(player.GlobalPosition);
        for (int i = 0; i < 30; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            pet._PhysicsProcess(1.0 / 60);
        }
        Require(pet.GlobalPosition.DistanceTo(player.GlobalPosition) < distance,
            "A pet must actively follow a moving player during missions.");
        player.Respawn(arena.GlobalPosition + new Vector3(8, 0.1f, 0), 0);
        Require(player.Pet == pet && pet.GlobalPosition.DistanceTo(player.GlobalPosition) < 3,
            "A player's respawn must preserve their immortal pet.");
        state.Pet = PetKind.None;
        refresh.Invoke(player, null);
        Require(player.Pet == null && pet.GetParent() == null, "Clearing the pet slot must remove the follower.");
        state.Pet = savedPet;
        player.Reparent(home);
        arena.Free();
        home.Free();
    }

    void CheckBalloonEquipment(GameState state)
    {
        var cosmetic = state.Cosmetic;
        state.Cosmetic = CosmeticKind.None;
        var home = Add(new HomeShipProbe());
        var player = home.TestPlayer;
        player.InputEnabled = false;
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        var viewmodel = (Node3D)typeof(Player.PlayerWeapons).GetField("_viewmodel", fields).GetValue(player.Weapons);
        var leftHand = player.Weapons.GetNode<Node3D>("LeftHandCosmetic");
        Require(leftHand.GetChildCount() == 0, "No cosmetic should appear before one is owned.");
        state.Cosmetic = CosmeticKind.SquirrelBalloon;
        float health = player.Health, score = state.Score;
        int melons = state.HealthMelons, fuel = player.Weapons.Reserve("fuel");
        player.Weapons._PhysicsProcess(0.1);
        var balloon = leftHand.FindChild("SquirrelBalloon", true, false);
        Require(balloon != null && leftHand.IsVisibleInTree() && leftHand.Position.X < 0 && viewmodel.Position.X > 0
            && viewmodel.FindChild("SquirrelBalloon", true, false) == null,
            "The cosmetic must appear automatically in the left hand, separately from the right-hand weapon.");
        Require(balloon.FindChild("BushyTail", true, false) != null,
            "The replacement balloon must have the squirrel's bushy tail.");
        Require(leftHand.Position.Y < viewmodel.Position.Y - 0.1f,
            "The cosmetic must sit lower on screen than the right-hand weapon.");
        player.Reparent(this);
        player.Weapons._PhysicsProcess(0.1);
        Require(!leftHand.IsVisibleInTree() && state.Cosmetic == CosmeticKind.SquirrelBalloon,
            "Leaving home must hide the cosmetic without removing ownership.");
        player.Reparent(home);
        player.Weapons._PhysicsProcess(0.1);
        Require(leftHand.IsVisibleInTree() && leftHand.FindChild("SquirrelBalloon", true, false) == balloon,
            "Returning home must restore the cosmetic even when ownership has not changed.");
        home.Visit(HomeShipRoom.Hall);
        player.InputEnabled = false;
        player.Weapons._PhysicsProcess(0.1);
        Require(leftHand.IsVisibleInTree(), "The cosmetic must remain visible when moving between home rooms.");
        int cosmeticParts = leftHand.GetChildCount();
        typeof(Player.PlayerWeapons).GetMethod("EquipHealthMelons", fields).Invoke(player.Weapons, null);
        player.Weapons._PhysicsProcess(0.1);
        Require(player.Weapons.MelonsEquipped && viewmodel.Position.X > 0
            && leftHand.FindChild("SquirrelBalloon", true, false) == balloon,
            "Selecting food in the right hand must leave the left-hand cosmetic in place.");
        typeof(Player.PlayerWeapons).GetMethod("Switch", fields).Invoke(player.Weapons, new object[] { 0 });
        player.Weapons._PhysicsProcess(0.1);
        Require(!player.Weapons.MelonsEquipped && viewmodel.Position.X > 0
            && leftHand.FindChild("SquirrelBalloon", true, false) == balloon && leftHand.GetChildCount() == cosmeticParts,
            "Switching back to a weapon must preserve exactly one cosmetic in the left hand.");
        Require(player.Health == health && state.Score == score && state.HealthMelons == melons
            && player.Weapons.Reserve("fuel") == fuel, "Holding a balloon must not heal, spend score or consume ammunition.");
        state.Cosmetic = CosmeticKind.None;
        player.Weapons._PhysicsProcess(0.1);
        Require(leftHand.GetChildCount() == 0, "Changing the cosmetic slot must remove every part of the old cosmetic.");
        state.Cosmetic = CosmeticKind.SquirrelBalloon;
        player.Weapons._PhysicsProcess(0.1);
        Require(leftHand.GetChildCount() == cosmeticParts
            && leftHand.FindChild("SquirrelBalloon", true, false) != balloon,
            "A replacement cosmetic must rebuild only one left-hand model.");
        state.Cosmetic = cosmetic;
        home.Free();
    }

    void CheckHealthInteraction()
    {
        var hud = Add(new Player.PlayerHud());
        var player = Add(new Player.PlayerController());
        var unit = new FactionNpc { Health = 42.5f };
        var interaction = new InteractionProbe();
        var fields = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(Player.PlayerController).GetField("_focus", fields).SetValue(player, interaction);
        typeof(Player.PlayerController).GetField("_healthFocus", fields).SetValue(player, unit);
        var interact = typeof(Player.PlayerController).GetMethod("InteractWithFocus", fields);
        var messages = (VBoxContainer)typeof(Player.PlayerHud).GetField("_messages", fields).GetValue(hud);
        interact.Invoke(player, null);
        Require(messages.GetChild<Label>(0).Text.Contains("42.5 / 90") && interaction.Calls == 1,
            "Unarmed interaction must report exact unit health and preserve conversations/trading.");
        typeof(Player.PlayerController).GetField("_focus", fields).SetValue(player, null);
        interact.Invoke(player, null);
        Require(messages.GetChildCount() == 2, "Non-interactable units must still report health.");
        typeof(Player.PlayerWeapons).GetMethod("EquipHealthMelons", fields).Invoke(player.Weapons, null);
        interact.Invoke(player, null);
        Require(messages.GetChildCount() == 2, "Holding a melon must suppress the health readout.");
        unit.Free();
        player.Free();
        hud.Free();
    }

    static void CheckShop()
    {
        foreach (var (item, ammo, quantity) in new[]
        {
            (HomeShopItem.Fuel, "fuel", 100),
            (HomeShopItem.Cells, "cells", 30),
            (HomeShopItem.Shells, "shells", 12),
            (HomeShopItem.Spikes, "spikes", 10),
            (HomeShopItem.Rockets, "rockets", 2),
        })
        {
            var state = new GameState { Score = 99.5f, Reserve = new() };
            Require(!HomeShipShop.TryPurchase(state, item, out _) && state.Score == 99.5f && state.Reserve.Count == 0,
                "Insufficient score must not alter score or inventory.");
            state.Score = 100;
            Require(HomeShipShop.TryPurchase(state, item, out _) && state.Score == 0 && state.Reserve[ammo] == quantity,
                $"{item} must grant exactly {quantity} for 100 score.");
            state.Score = 100;
            state.Reserve[ammo] = Data.Database.MaxReserve(ammo) - quantity + 1;
            Require(!HomeShipShop.TryPurchase(state, item, out _) && state.Score == 100,
                "Purchases that cannot fit the full pack must not charge score.");
        }
        var repair = new GameState { Score = 500, ShipHull = 10, ShipMaxHull = 200 };
        Require(HomeShipShop.TryPurchase(repair, HomeShopItem.Repair, out _) && repair.ShipHull == 110 && repair.Score == 0,
            "Repair must add 50% of maximum hull for 500 score.");
        repair.Score = 500;
        Require(HomeShipShop.TryPurchase(repair, HomeShopItem.Repair, out _) && repair.ShipHull == 200,
            "Repair must not exceed maximum hull.");
        repair.Score = 500;
        Require(!HomeShipShop.TryPurchase(repair, HomeShopItem.Repair, out _) && repair.Score == 500,
            "A full-hull repair must not cost score.");
        var melons = new GameState { Score = 250, HealthMelons = 3 };
        Require(HomeShipShop.TryPurchase(melons, HomeShopItem.Melons, out _) && melons.HealthMelons == 13 && melons.Score == 0,
            "Melon purchase must add ten for 250 score.");
        var options = new JsonSerializerOptions { IncludeFields = true };
        melons.Location = "HomeShip";
        var loaded = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(melons, options), options);
        Require(loaded.HealthMelons == 13 && loaded.Location == "HomeShip", "Home-ship location and melon inventory must persist.");
        var recruits = new GameState { Score = 999.5f };
        Require(!HomeShipShop.TryPurchase(recruits, HomeShopItem.Troop, out _) && recruits.Score == 999.5f && recruits.TotalTroops == 0,
            "Hiring with less than 1000 score must not change score or squad.");
        recruits.Score = 1000;
        Require(HomeShipShop.TryPurchase(recruits, HomeShopItem.Troop, out _) && recruits.Score == 0
            && recruits.Troops[(int)StarMap.FactionId.Survivors] == 1 && recruits.AlliedFactions.Count == 0,
            "Hiring must add one human troop for exactly 1000 score without granting a species alliance.");
        var savedRecruits = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(recruits, options), options);
        Require(savedRecruits.TotalTroops == 1 && savedRecruits.Score == 0, "Hired troops and paid score must survive saving.");
        recruits.AddTroops((int)StarMap.FactionId.Mantari, Ship.EscortWing.MaxShips - 2);
        recruits.Score = 2000;
        Require(HomeShipShop.TryPurchase(recruits, HomeShopItem.Troop, out _) && recruits.TotalTroops == Ship.EscortWing.MaxShips
            && recruits.Score == 1000, "The final deployment slot must be hireable.");
        Require(!HomeShipShop.TryPurchase(recruits, HomeShopItem.Troop, out _) && recruits.Score == 1000
            && recruits.TotalTroops == Ship.EscortWing.MaxShips, "A full squad must reject hiring without charging score.");
        var merch = new GameState { Score = 99.5f };
        Require(!HomeShipShop.TryPurchase(merch, HomeShopItem.SquirrelBalloon, out _) && merch.Cosmetic == CosmeticKind.None && merch.Score == 99.5f,
            "A balloon must not be granted or charged with insufficient score.");
        merch.Score = 200;
        Require(HomeShipShop.TryPurchase(merch, HomeShopItem.SquirrelBalloon, out _) && merch.Cosmetic == CosmeticKind.SquirrelBalloon && merch.Score == 100,
            "A balloon must cost exactly 100 score.");
        Require(!HomeShipShop.TryPurchase(merch, HomeShopItem.SquirrelBalloon, out _) && merch.Score == 100,
            "Duplicate balloon purchases must not charge score.");
        string merchJson = JsonSerializer.Serialize(merch, options);
        var savedMerch = JsonSerializer.Deserialize<GameState>(merchJson, options);
        Require(savedMerch.Cosmetic == CosmeticKind.SquirrelBalloon && savedMerch.Score == 100
            && !merchJson.Contains("OwnsShipBalloon"), "Only the single cosmetic slot must be saved, not the old ownership flag.");
        var legacyMerch = JsonSerializer.Deserialize<GameState>("{\"OwnsShipBalloon\":true}", options);
        Require(legacyMerch.Cosmetic == CosmeticKind.SquirrelBalloon, "Existing ship balloon purchases must become squirrel balloons.");
        Require(JsonSerializer.Deserialize<GameState>("{\"Cosmetic\":1}", options).Cosmetic == CosmeticKind.SquirrelBalloon,
            "Saved single-slot ship balloons must become squirrel balloons without another purchase.");
        Require(JsonSerializer.Deserialize<GameState>("{}", options).Cosmetic == CosmeticKind.None,
            "Saves without a cosmetic must leave the left hand empty.");
        var petShop = new GameState { Cosmetic = CosmeticKind.SquirrelBalloon };
        foreach (var (item, pet) in new[]
        {
            (HomeShopItem.WhiteBunny, PetKind.WhiteBunny), (HomeShopItem.Foxy, PetKind.Foxy), (HomeShopItem.Chameleon, PetKind.Chameleon),
        })
        {
            petShop.Score = 249.5f;
            var previous = petShop.Pet;
            Require(!HomeShipShop.TryPurchase(petShop, item, out _) && petShop.Score == 249.5f && petShop.Pet == previous,
                "An unaffordable pet must not replace the previous pet or charge score.");
            petShop.Score = 250;
            Require(HomeShipShop.TryPurchase(petShop, item, out _) && petShop.Score == 0 && petShop.Pet == pet
                && petShop.Cosmetic == CosmeticKind.SquirrelBalloon, "Each pet must cost 250 and replace only the pet slot.");
            petShop.Score = 250;
            Require(!HomeShipShop.TryPurchase(petShop, item, out _) && petShop.Score == 250,
                "Buying the current pet again must not charge score.");
            var saved = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(petShop, options), options);
            Require(saved.Pet == pet && saved.Cosmetic == CosmeticKind.SquirrelBalloon,
                "The pet and held cosmetic must persist in separate slots.");
        }
        petShop.Cosmetic = CosmeticKind.None;
        Require(HomeShipShop.TryPurchase(petShop, HomeShopItem.SquirrelBalloon, out _) && petShop.Pet == PetKind.Chameleon,
            "Buying a balloon must preserve the pet.");
        Require(JsonSerializer.Deserialize<GameState>("{}", options).Pet == PetKind.None, "Older saves must start without a pet.");
    }

    static void CheckHealthMelons()
    {
        var state = new GameState { HealthMelons = 3 };
        var player = new Player.PlayerController { Health = 50 };
        var npc = new FactionNpc { Health = 85 };
        Require(state.TryUseHealthMelon(player, out _) && player.Health == 60 && state.HealthMelons == 2,
            "Self-healing must restore ten health and consume one melon.");
        Require(state.TryUseHealthMelon(npc, out _) && npc.Health == 90 && state.HealthMelons == 1,
            "Healing another unit must respect its maximum health and consume one melon.");
        Require(!state.TryUseHealthMelon(npc, out _) && state.HealthMelons == 1, "Full-health units must not consume melons.");
        npc.Health = 0;
        Require(!state.TryUseHealthMelon(npc, out _) && npc.Health == 0 && state.HealthMelons == 1, "Melons must not resurrect dead units.");
        state.HealthMelons = 0;
        Require(!state.TryUseHealthMelon(player, out _) && player.Health == 60, "Empty inventory must not heal.");
        npc.Free();
        player.Free();
    }

    static void CheckRespawnAndPersistence()
    {
        foreach (float score in new[] { 0f, 4.5f, 5f, 49.5f })
        {
            var state = new GameState { Score = score };
            Require(!state.TryPayForRespawn() && state.RunEnded && state.Score == score, $"Death at {score} must end the run.");
        }
        foreach (float score in new[] { 50f, 52.5f, 100f })
        {
            var state = new GameState { Score = score };
            Require(state.TryPayForRespawn() && !state.RunEnded && state.Score == score - 50f, $"Respawn at {score} must cost exactly 50.");
        }
        var ended = new GameState { Score = 100, RunEnded = true };
        Require(!ended.TryPayForRespawn() && ended.Score == 100, "An ended run cannot respawn.");
        var saved = new GameState { Score = 2.5f, RunEnded = true };
        saved.GetWorld(0, 0).LootedOutpostSupplies.Add(1);
        var options = new JsonSerializerOptions { IncludeFields = true };
        var loaded = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(saved, options), options);
        Require(loaded.Score == 2.5f && loaded.RunEnded && loaded.GetWorld(0, 0).LootedOutpostSupplies.Contains(1), "Score, run status and outpost supplies must survive saving.");
        Require(JsonSerializer.Deserialize<GameState>("{}", options).Score == 0f, "Older saves must start at zero score.");
    }

    void CheckScore(GameState state)
    {
        var whimp = Add(new Whimp());
        var healing = new GameState { HealthMelons = 1 };
        whimp.TakeDamage(new DamageInfo(10f, DamageType.Fire, null));
        Require(healing.TryUseHealthMelon(whimp, out _) && whimp.Health == whimp.MaxHealth && healing.HealthMelons == 0,
            "Melons must heal living bug units as well as faction units.");
        var mid = Add(new MidBug());
        var large = Add(new LargeBug());
        var midMolt = mid.SpawnMolt(Vector3.Zero);
        var collapsingMolt = mid.SpawnMolt(Vector3.Zero);
        var largeMolt = large.SpawnMolt(Vector3.Zero);
        whimp.Die();
        whimp.Die();
        Require(state.Score == 5f, "A Whimp must award five points exactly once.");
        midMolt.Die();
        Require(state.Score == 7.5f, "A Mid Bug's molt must award 2.5 points.");
        mid.Die();
        Require(state.Score == 22.5f && !collapsingMolt.IsAlive, "A Mid Bug must award 15; collapsing molts must not award score.");
        largeMolt.Die();
        Require(state.Score == 22.5f, "Large Bug molts have no score reward.");
        large.Die();
        Require(state.Score == 47.5f, "A Large Bug must award 25.");
    }

    void CheckSpawner(GameState state)
    {
        var target = Add(new Node3D { Position = new Vector3(0, 0, -10) });
        var spawner = new SpawnerProbe();
        var outpost = new BugOutpost();
        var brood = new List<BugBase>();
        outpost.Register(spawner);
        spawner.Spawned += brood.Add;
        Add(spawner);
        spawner.AimAt(target);
        spawner.Tick(4f);
        Require(spawner.LivingCount == 0 && !outpost.Cleared, "Spawners must delay production and keep their outpost active.");
        spawner.Tick(1f);
        Require(spawner.LivingCount == 1, "The first yellow-tower bug must spawn after five seconds.");
        spawner.NextRoll = 75;
        spawner.Tick(spawner.SpawnInterval);
        spawner.NextRoll = 0;
        for (int i = 0; i < 10; i++) spawner.Tick(spawner.SpawnInterval);
        Require(spawner.LivingCount == 5, "A spawner must never exceed five living bugs.");
        var mid = (MidBug)brood.Find(b => b is MidBug);
        Require(mid.SpawnMolt(Vector3.Zero) == null, "Molts must respect their spawner's cap.");
        brood[0].Die();
        Require(spawner.LivingCount == 4, "A death must release a brood slot immediately.");
        Require(mid.SpawnMolt(Vector3.Zero) != null && spawner.LivingCount == 5, "Molts must consume available brood slots.");
        float score = state.Score;
        mid.Die();
        Require(state.Score == score + 15f && spawner.LivingCount == 3, "Master death must release both slots without rewarding collapse.");
        spawner.Tick(spawner.SpawnInterval);
        Require(spawner.LivingCount == 4, "A living spawner must replace losses.");
        score = state.Score;
        spawner.Die();
        spawner.Tick(60f);
        Require(spawner.LivingCount == 4 && !outpost.Cleared && state.Score == score + 30f, "Destroying a yellow tower must award 30, stop production and leave survivors alive.");
        foreach (var bug in brood.ToArray())
            if (bug.IsAlive) bug.Die();
        Require(outpost.Cleared && outpost.Remaining == 0 && spawner.LivingCount == 0, "Outposts clear only after their spawners and brood die.");
    }

    void CheckTurrets(GameState state)
    {
        var shop = new GameState { Score = 499.5f };
        Require(!HomeShipShop.TryPurchase(shop, HomeShopItem.Turret, out _) && shop.Turrets == 0 && shop.Score == 499.5f,
            "An unaffordable turret must not be granted or charged.");
        shop.Score = 1000;
        Require(HomeShipShop.TryPurchase(shop, HomeShopItem.Turret, out _)
            && HomeShipShop.TryPurchase(shop, HomeShopItem.Turret, out _) && shop.Turrets == 2 && shop.Score == 0,
            "Each turret purchase must cost 500 and add one deployable turret.");
        var options = new JsonSerializerOptions { IncludeFields = true };
        shop.GetWorld(0, 0).DestroyedOutpostTurrets.Add(2);
        var loaded = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(shop, options), options);
        Require(loaded.Turrets == 2 && loaded.GetWorld(0, 0).DestroyedOutpostTurrets.Contains(2)
            && JsonSerializer.Deserialize<GameState>("{}", options).Turrets == 0,
            "Turret inventory and destroyed outpost turrets must persist, while old saves start empty.");

        var friendly = Add(new CombatTurret());
        var enemy = Add(new CombatTurret { Hostile = true });
        var player = Add(new Player.PlayerController());
        Require(friendly.Health == 100 && enemy.Health == 100 && friendly.IsInGroup("bug_targets")
            && friendly.CanInteract && !enemy.CanInteract, "Turrets must have 100 health, with only friendly turrets controllable and targetable by bugs.");
        friendly.Interact(player);
        Require(!player.InputEnabled && !friendly.CanInteract, "Taking control must disable on-foot actions.");
        var pickupInventory = new GameState { Turrets = 1 };
        Require(!friendly.TryPickUp(pickupInventory) && !enemy.TryPickUp(pickupInventory) && pickupInventory.Turrets == 1,
            "Occupied and hostile turrets cannot be picked up.");
        var release = typeof(CombatTurret).GetMethod("ReleaseControl", BindingFlags.Instance | BindingFlags.NonPublic);
        release.Invoke(friendly, null);
        Require(player.InputEnabled && friendly.CanInteract, "Exiting control must restore on-foot actions.");
        var damaged = Add(new CombatTurret());
        damaged.TakeDamage(new DamageInfo(37.5f, DamageType.Normal, enemy));
        Require(damaged.TryPickUp(pickupInventory) && pickupInventory.Turrets == 2 && damaged.Health == 62.5f
            && !damaged.IsInGroup("bug_targets") && !damaged.IsInGroup("damageable")
            && !damaged.TryPickUp(pickupInventory) && pickupInventory.Turrets == 2,
            "Picking up a damaged friendly turret must preserve health, remove it from combat and prevent duplicate pickups.");
        var recoveredSave = JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(pickupInventory, options), options);
        Require(recoveredSave.Turrets == 2 && recoveredSave.NextTurretHealth() == 62.5f,
            "A recovered turret's health must persist across saving.");
        var redeployed = Add(new CombatTurret { InitialHealth = recoveredSave.NextTurretHealth() });
        recoveredSave.ConsumeTurret();
        Require(redeployed.Health == 62.5f && recoveredSave.Turrets == 1 && recoveredSave.NextTurretHealth() == CombatTurret.FullHealth,
            "Redeployment must restore damage and leave previously purchased turrets at full health.");
        var olderInventory = JsonSerializer.Deserialize<GameState>("{\"Turrets\":2}", options);
        Require(olderInventory.NextTurretHealth() == CombatTurret.FullHealth,
            "Existing turret inventories must remain usable without recovered-health data.");
        damaged.Free();
        redeployed.Free();
        var outpost = new BugOutpost();
        outpost.Register(enemy);
        Require(outpost.Remaining == 1 && !outpost.Cleared, "An enemy turret must count toward outpost clearance.");
        enemy.TakeDamage(new DamageInfo(100, DamageType.Normal, player));
        Require(!enemy.IsAlive && outpost.Remaining == 0 && outpost.Cleared,
            "Destroying an enemy turret must release its outpost clearance requirement.");
        friendly.Interact(player);
        friendly.TakeDamage(new DamageInfo(100, DamageType.Normal, enemy));
        Require(!friendly.IsAlive && player.InputEnabled, "Destroying a controlled turret must return control to the player.");
        friendly.Free();
        enemy.Free();
        player.Free();
    }

    void CheckRangedWhimps(GameState state)
    {
        var arena = Add(new Node3D { Position = new Vector3(500, 50, 500) });
        var target = new Node3D { Position = new Vector3(0, 1, -8) };
        arena.AddChild(target);
        var tower = new SpawnerProbe { NextRanged = true };
        arena.AddChild(tower);
        tower.AimAt(target);
        BugBase spawned = null;
        tower.Spawned += bug => spawned = bug;
        tower.Tick(tower.SpawnInterval);
        Require(spawned is RangedWhimp && spawned.MaxHealth == 22 && tower.LivingCount == 1,
            "A ranged Whimp roll must produce a Whimp variant using the same health and brood slot.");
        float score = state.Score;
        spawned.Die();
        Require(state.Score == score + 5 && tower.LivingCount == 0, "Ranged Whimps must award five score and release their tower slot.");
        tower.NextRanged = false;
        tower.Tick(tower.SpawnInterval);
        Require(spawned is Whimp && spawned is not RangedWhimp, "The other variant roll must retain normal Whimps.");
        var ranged = new RangedWhimpProbe();
        arena.AddChild(ranged);
        ranged.AimAt(target);
        var launcher = ranged.FindChild("SpikeLauncher", true, false) as Node3D;
        Require(launcher != null && launcher.GetParent() is Node3D && launcher.GetChildCount() == 6,
            "A ranged Whimp must hold the same spike launcher model as the player, with its own muzzle.");
        var root = Fx.Root(ranged);
        var before = root.GetChildren();
        ranged.ThinkOnce(0.01f);
        BugProjectile spike = null;
        int shots = 0;
        foreach (var child in root.GetChildren())
            if (!before.Contains(child) && child is BugProjectile projectile) { spike = projectile; shots++; }
        Require(shots == 1 && spike != null && !spike.Ballistic && Mathf.Abs(spike.Velocity.Length() - 20f) < 0.001f
            && Mathf.Abs(spike.DamageAmount * BugBase.DamageMultiplier - 3.75f) < 0.001f
            && Mathf.Abs(spike.PoisonRateMultiplier * 4f * BugBase.DamageMultiplier - 1f) < 0.001f,
            "Ranged Whimp spikes must deal half their previous impact and poison damage.");
        Require(spike.GlobalPosition.DistanceTo(launcher.GetNode<Node3D>("Muzzle").GlobalPosition) < 0.001f,
            "A ranged Whimp's spike must originate from the held launcher muzzle.");
        ranged.Elapse(2.99f);
        int count = 0;
        foreach (var child in root.GetChildren())
            if (!before.Contains(child) && child is BugProjectile) count++;
        Require(count == 1, "A ranged Whimp must not fire again before three seconds.");
        ranged.Elapse(0.02f);
        count = 0;
        foreach (var child in root.GetChildren())
            if (!before.Contains(child) && child is BugProjectile) count++;
        Require(count == 2, "A ranged Whimp must resume firing after three seconds.");
        foreach (var child in root.GetChildren())
            if (!before.Contains(child)) child.Free();
        arena.Free();
    }

    void CheckTowerSpawnRules(GameState state)
    {
        var target = Add(new Node3D { Position = new Vector3(0, 0, -10) });
        foreach (var (tier, health, interval, expectedWhimps, expectedMids, expectedLarges, reward) in new[]
        {
            (SpawnerTier.Yellow, 50f, 5f, 75, 25, 0, 30f),
            (SpawnerTier.Green, 100f, 2f, 54, 45, 1, 45f),
            (SpawnerTier.Red, 150f, 1f, 15, 75, 10, 60f),
        })
        {
            var tower = Add(new SpawnerProbe { Tier = tier, ForcedTarget = target });
            tower.AimAt(target);
            BugBase spawned = null;
            tower.Spawned += bug => spawned = bug;
            tower.Tick(interval - 0.25f);
            Require(spawned == null, $"{tier} must wait its full interval before spawning.");
            tower.Tick(0.25f);
            Require(spawned is Whimp, $"{tier} must spawn when its interval elapses.");
            spawned.Die();

            int whimps = 0, mids = 0, larges = 0;
            for (int roll = 0; roll < 100; roll++)
            {
                tower.NextRoll = roll;
                spawned = null;
                tower.Tick(interval - 0.25f);
                Require(spawned == null, $"{tier} must also wait its full interval between bugs.");
                tower.Tick(0.25f);
                Require(spawned != null, $"{tier} eligible roll {roll} must spawn a bug.");
                if (spawned is Whimp) whimps++;
                else if (spawned is MidBug) mids++;
                else if (spawned is LargeBug) larges++;
                spawned.Die();
            }
            Require(whimps == expectedWhimps && mids == expectedMids && larges == expectedLarges, $"{tier} must use its exact requested spawn weights.");

            if (tier != SpawnerTier.Yellow)
            {
                tower.NextRoll = 99;
                tower.Tick(interval);
                var large = spawned;
                Require(large is LargeBug, "A tower without a living Large Bug must allow one.");
                spawned = null;
                tower.Tick(interval);
                Require(spawned == null && tower.LivingCount == 1, "A second Large Bug roll must be skipped while the first lives.");
                tower.NextRoll = 0;
                tower.Tick(interval);
                Require(spawned is Whimp && tower.LivingCount == 2, "A living Large Bug must not block Whimps.");
                tower.NextRoll = 75;
                tower.Tick(interval);
                Require(spawned is MidBug && tower.LivingCount == 3, "A living Large Bug must not block Mid Bugs.");
                large.Die();
                tower.NextRoll = 99;
                tower.Tick(interval);
                Require(spawned is LargeBug && tower.LivingCount == 3, "A Large Bug death must release that tower's Large Bug slot.");
            }

            var position = tower.GlobalPosition;
            var rotation = tower.Rotation;
            tower.Velocity = new Vector3(10, -10, 10);
            tower.Knockback(new Vector3(100, 100, 100));
            for (int i = 0; i < 30; i++) tower._PhysicsProcess(0.01);
            Require(tower.GlobalPosition == position && tower.Rotation == rotation && tower.Velocity == Vector3.Zero, "A tower must not walk, fall, turn or be knocked back.");
            Require(!tower.HasLimbs, "Tower geometry must not contain bug limbs.");
            tower.TakeDamage(new DamageInfo(health - 1f, DamageType.Normal, null));
            Require(tower.IsAlive && tower.Health == 1f, $"{tier} must survive damage just below its health.");
            float score = state.Score;
            tower.TakeDamage(new DamageInfo(1f, DamageType.Normal, null));
            Require(!tower.IsAlive && state.Score == score + reward, $"{tier} must die at its health threshold and award {reward} score.");
            tower.Die();
            Require(state.Score == score + reward, "A destroyed tower must award score only once.");
            tower._PhysicsProcess(1);
            Require(tower.GlobalPosition == position && tower.Rotation == rotation, "A destroyed tower must remain stationary instead of falling like a bug.");
        }
    }

    T Add<T>(T node) where T : Node
    {
        AddChild(node);
        return node;
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
