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
        public bool HasLimbs => Rig.ArmL != null || Rig.ArmR != null || Rig.LegL != null || Rig.LegR != null;
        public void AimAt(Node3D target) => Target = target;
        public void Tick(float seconds) => base.UpdateSpecial(seconds);
        protected override int RollSpawn() => NextRoll;
    }

    public override void _Ready() => Callable.From(RunChecks).CallDeferred();

    void RunChecks()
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
            GD.Print("PASS: score, respawning, persistence, brood cap, tower immobility, tier health/timing/weights/rewards, Large Bug limit and encounter clearance.");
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
