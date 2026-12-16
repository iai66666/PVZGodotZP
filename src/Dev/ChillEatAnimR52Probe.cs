using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r52 probe: real LevelRuntime + ActorSceneBridge + visual-bound PlantActor/ZombieActor
/// on synthetic test levels (no shipped level id). Original Zombie::UpdateAnimSpeed
/// 0x52F050 -> FUN_0052eff0 0x52EFF0 multiplies the eating mAnimRate by 0.5 while chilled.
/// Checks the 100 Hz anim_eat normalized cursor and the ReanimPlayer.Cursor (frames) halve
/// on real bridge chill, stay halved on real Snow Pea projectile hits, recover at thaw,
/// while bite cadence stays r41's 8 chilled / 4 warm. Also covers the auto-advance
/// fallback used when the reanim has no eatFrameCount.
/// Run: Godot --headless --path . res://src/Dev/ChillEatAnimR52Probe.tscn
/// </summary>
public partial class ChillEatAnimR52Probe : Node2D
{
    private const float TolNorm = 3e-5f;
    private const float TolCursor = 0.003f;
    private const float TolSpeed = 0.001f;
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "CHILLANIM52 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("CHILLANIM52 INFO " + text);
    private static string F(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);
    private static float Mean(IReadOnlyList<float> values) => values.Count == 0 ? 0f : values.Average();

    private static bool AllNear(IReadOnlyList<float> values, float expected, float tolerance) =>
        values.Count > 0 && values.All(v => MathF.Abs(v - expected) <= tolerance);

    private static float WrapDelta(float previous, float current, float period)
    {
        var delta = current - previous;
        if (delta < 0f) delta += period;
        return delta;
    }

    private static List<int> Gaps(IReadOnlyList<int> ticks)
    {
        var gaps = new List<int>();
        for (var i = 1; i < ticks.Count; i++) gaps.Add(ticks[i] - ticks[i - 1]);
        return gaps;
    }

    public override void _Ready()
    {
        try
        {
            CheckData();
            RunBridgeChillRuntime();
            RunSnowPeaLiveChill();
            RunAutoAdvanceFallback();
            RunPaperlessEatAnimation();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("CHILLANIM52 EXCEPTION " + ex);
        }
        GD.Print($"CHILLANIM52 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void CheckData()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var bad = new List<string>();
        foreach (var zombie in catalog.Zombies)
        {
            var walker = zombie.FindComponent("walker");
            if (walker is null || walker.GetInt("eatIntervalTicks", 0) != 4 || walker.GetInt("eatDamage", 0) != 4 ||
                MathF.Abs(walker.GetFloat("chilledEatIntervalFactor", 0f) - 2f) > 0.0001f ||
                MathF.Abs(walker.GetFloat("chilledEatAnimationRateFactor", 0f) - 0.5f) > 0.0001f)
                bad.Add(zombie.Id);
        }
        Check("all 33 zombie walkers: eatIntervalTicks=4, eatDamage=4, chilledEatIntervalFactor=2.0, chilledEatAnimationRateFactor=0.5",
            bad.Count == 0 && catalog.Zombies.Count == 33,
            $"bad=[{string.Join(",", bad)}]");
    }

    private static LevelDefinition SyntheticLevel(string id, int startingSun, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = startingSun,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 50000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private static bool IsEating(ActorInstance z, ReanimPlayer body) =>
        z.IsAlive && z.Phase == ActorPhase.Attacking && !z.HeadDropped &&
        string.Equals(body.CurrentAnimation?.Name, "anim_eat", StringComparison.Ordinal);

    /// <summary>
    /// Scenario A: synthetic one-row Wall-nut target; real bridge ApplyChillToActor(1000,0.4)
    /// mid-meal, natural 1000-tick expiry, then 45 warm ticks. Measures EatAnimTime and
    /// Body.Cursor on every real runtime Step.
    /// </summary>
    private void RunBridgeChillRuntime()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var catalog = ActorCatalog.LoadEmbedded();
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        var definition = SyntheticLevel("r52-chillanim-bridge-synthetic-test", 2000, "WALL_NUT");
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "ChillEatAnimR52BridgeLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        IActorCombatBridge combat = bridge;
        var runtime = new LevelRuntime(data, definition, plan, assets, new LevelAudioBridge(this), bridge, layer,
            seed: 0x52B1u, playerName: "ChillEatAnim52", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(new[] { "WALL_NUT" });
        var planted = runtime.TryPlant(0, 1, 0);
        var plant = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.ActorId.ToString() == wallDef.Id);
        Check("bridge scenario: synthetic level plants real visual-bound Wall-nut",
            runtime.Phase == LevelPhase.Battle && planted && plant is not null && plant.State.VisualBound && plant.State.Health == 4000,
            $"phase={runtime.Phase} planted={planted} plant={(plant is not null)} hp={plant?.State.Health}");
        if (plant is null) return;
        plant.SetProcess(false);
        var plantState = plant.State;
        var spawned = runtime.SpawnZombieAtForTest("Z_01", plant.WorldX + 32f, 0);
        var zombie = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.State.IsZombie && z.State.Row == 0);
        Check("bridge scenario: spawns real visual-bound Z_01 ZombieActor",
            spawned && zombie is not null && zombie.State.VisualBound, $"spawned={spawned} actor={(zombie is not null)}");
        if (zombie is null) return;
        zombie.SetProcess(false);
        var z = zombie.State;
        var body = zombie.Sprite?.Body;
        Check("bridge scenario: ZombieActor has real ReanimPlayer body", body is not null);
        if (body is null) return;
        var fps = zombie.Sprite!.BodyDefinition?.Fps ?? 12f;
        var eatFrames = z.Definition.Reanim?.EatFrameCount ?? 0;
        Check("Z_01 anim_eat metadata: 40 frames / 39 intervals; reanim fps > 0", eatFrames == 40 && fps > 0f, $"frames={eatFrames} fps={fps}");
        var span = eatFrames - 1f;
        var zombieHandle = (int)zombie.Handle;

        const float warmNormExpected = 36f * 0.01f / 40f; // 0.009
        const float chilledNormExpected = 36f * 0.5f * 0.01f / 40f; // 0.0045
        var warmNorm = new List<float>();
        var chilledNorm = new List<float>();
        var recoveredNorm = new List<float>();
        var warmCursor = new List<float>();
        var chilledCursor = new List<float>();
        var recoveredCursor = new List<float>();
        var warmSpeedObserved = new List<float>();
        var chilledSpeedObserved = new List<float>();
        var recoveredSpeedObserved = new List<float>();
        var bites = new List<int>();
        var biteAmounts = new List<int>();
        var lastPlantHealth = plantState.Health;
        var prevEating = false;
        var prevT = 0f;
        var prevCursor = 0f;
        var chillApplied = false;
        var chillTick = -1;
        var expiryTick = -1;
        var bitesAtChill = -1;
        var speedAtChill = 0f;
        var walkRateAtChill = 0f;
        var relationErrors = 0;
        var animErrors = 0;
        var speedClassErrors = 0;
        var warmSpeedExpected = 36f / fps;
        var chilledSpeedExpected = 18f / fps;
        for (var i = 0; i < 1800 && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            var bt = (int)runtime.BattleTick;
            if (plantState.Health < lastPlantHealth)
            {
                bites.Add(bt);
                biteAmounts.Add(lastPlantHealth - plantState.Health);
                lastPlantHealth = plantState.Health;
            }
            var eating = IsEating(z, body);
            if (z.Phase == ActorPhase.Attacking && !z.HeadDropped && body.CurrentAnimation?.Name != "anim_eat")
                animErrors++;
            if (eating)
            {
                var wrapped = z.EatAnimTime - MathF.Floor(z.EatAnimTime);
                var expectedCursor = Math.Clamp(wrapped, 0f, 0.99999f) * span;
                if (MathF.Abs(body.Cursor - expectedCursor) > 0.002f) relationErrors++;
                if (prevEating)
                {
                    var dn = WrapDelta(prevT, z.EatAnimTime, 1f);
                    var dc = WrapDelta(prevCursor, body.Cursor, span);
                    if (!chillApplied)
                    {
                        warmNorm.Add(dn); warmCursor.Add(dc); warmSpeedObserved.Add(body.Speed);
                        if (MathF.Abs(body.Speed - warmSpeedExpected) > TolSpeed) speedClassErrors++;
                    }
                    else if (z.ChilledTicks > 0)
                    {
                        chilledNorm.Add(dn); chilledCursor.Add(dc); chilledSpeedObserved.Add(body.Speed);
                        if (MathF.Abs(body.Speed - chilledSpeedExpected) > TolSpeed) speedClassErrors++;
                    }
                    else
                    {
                        recoveredNorm.Add(dn); recoveredCursor.Add(dc); recoveredSpeedObserved.Add(body.Speed);
                        if (MathF.Abs(body.Speed - warmSpeedExpected) > TolSpeed) speedClassErrors++;
                    }
                }
            }
            prevEating = eating;
            prevT = z.EatAnimTime;
            prevCursor = body.Cursor;
            if (!chillApplied && eating && warmNorm.Count >= 12)
            {
                speedAtChill = z.Speed;
                walkRateAtChill = z.WalkRateFps;
                var newly = combat.ApplyChillToActor(zombieHandle, 1000, 0.4f);
                Check("bridge ApplyChillToActor(handle,1000,0.4) after warm eating returns true and stays Attacking",
                    newly && z.ChilledTicks == 1000 && z.Phase == ActorPhase.Attacking && MathF.Abs(z.ChillSpeedFactor - 0.4f) < 0.0001f,
                    $"newly={newly} chilled={z.ChilledTicks} phase={z.Phase} factor={z.ChillSpeedFactor} tick={bt}");
                chillApplied = true;
                chillTick = bt;
                bitesAtChill = bites.Count;
            }
            else if (chillApplied && expiryTick < 0 && z.ChilledTicks == 0)
            {
                expiryTick = bt;
            }
            if (expiryTick > 0 && bt >= expiryTick + 45) break;
        }

        Note($"bridge: chillTick={chillTick} expiryTick={expiryTick} bites={bites.Count} plantHp={plantState.Health} zombieHp={z.Health} phase={runtime.Phase}");
        Note($"bridge: warmSteps={warmNorm.Count} chilledSteps={chilledNorm.Count} recoveredSteps={recoveredNorm.Count} zFrames={eatFrames} fps={fps}");
        Note($"bridge: animTime step warm={F(Mean(warmNorm))} chilled={F(Mean(chilledNorm))} recovered={F(Mean(recoveredNorm))} per tick");
        Note($"bridge: ReanimPlayer.Cursor step warm={F(Mean(warmCursor))} chilled={F(Mean(chilledCursor))} recovered={F(Mean(recoveredCursor))} frame/tick");
        Note($"bridge: Body.Speed warm={F(Mean(warmSpeedObserved))} chilled={F(Mean(chilledSpeedObserved))} recovered={F(Mean(recoveredSpeedObserved))} (expected {F(warmSpeedExpected)}/{F(chilledSpeedExpected)}/{F(warmSpeedExpected)})");

        Check("bridge scenario: warm cursor advances normalized 0.009 and 0.351 anim_eat frames per 100Hz tick",
            warmNorm.Count >= 12 && AllNear(warmNorm, warmNormExpected, TolNorm) && AllNear(warmCursor, warmNormExpected * span, TolCursor),
            $"n={warmNorm.Count} meanNorm={F(Mean(warmNorm))} meanFrames={F(Mean(warmCursor))} expected={F(warmNormExpected * span)}");
        Check("bridge scenario: after ApplyChill every 100Hz step is half (normalized 0.0045 / 0.1755 anim_eat frames)",
            chilledNorm.Count >= 950 && AllNear(chilledNorm, chilledNormExpected, TolNorm) && AllNear(chilledCursor, chilledNormExpected * span, TolCursor),
            $"n={chilledNorm.Count} meanNorm={F(Mean(chilledNorm))} meanFrames={F(Mean(chilledCursor))} expected={F(chilledNormExpected * span)} minFrames={(chilledCursor.Count > 0 ? F(chilledCursor.Min()) : "-")} maxFrames={(chilledCursor.Count > 0 ? F(chilledCursor.Max()) : "-")}");
        Check("bridge scenario: chilled/warm mean anim_eat cursor step ratio is 0.5",
            warmCursor.Count > 0 && chilledCursor.Count > 0 && MathF.Abs(Mean(chilledCursor) / Mean(warmCursor) - 0.5f) < 0.001f,
            $"ratio={F(Mean(chilledCursor) / MathF.Max(0.000001f, Mean(warmCursor)))}");
        Check("bridge scenario: natural thaw restores warm step on every following 100Hz tick",
            expiryTick == chillTick + 1000 && recoveredNorm.Count >= 30 && AllNear(recoveredNorm, warmNormExpected, TolNorm) && AllNear(recoveredCursor, warmNormExpected * span, TolCursor),
            $"chillTick={chillTick} expiryTick={expiryTick} n={recoveredNorm.Count} meanNorm={F(Mean(recoveredNorm))} meanFrames={F(Mean(recoveredCursor))}");
        Check("bridge scenario: every sampled State.EatAnimTime matches real Body.Cursor (frame = normalized*39), animation stays anim_eat",
            relationErrors == 0 && animErrors == 0 && warmNorm.Count > 0 && chilledNorm.Count > 0,
            $"cursorRelationErrors={relationErrors} animationErrors={animErrors}");
        Check("bridge scenario: presentation ReanimPlayer.Speed follows UpdateAnimSpeed: 36/fps -> 18/fps -> 36/fps",
            speedClassErrors == 0 && warmSpeedObserved.Count > 0 && chilledSpeedObserved.Count > 0 && recoveredSpeedObserved.Count > 0 &&
            AllNear(warmSpeedObserved, warmSpeedExpected, TolSpeed) && AllNear(chilledSpeedObserved, chilledSpeedExpected, TolSpeed) && AllNear(recoveredSpeedObserved, warmSpeedExpected, TolSpeed),
            $"speedClassErrors={speedClassErrors} warm={F(Mean(warmSpeedObserved))} chilled={F(Mean(chilledSpeedObserved))} recovered={F(Mean(recoveredSpeedObserved))}");

        var warmBites = bites.Take(Math.Max(0, bitesAtChill)).ToList();
        var chilledBites = bites.Skip(Math.Max(0, bitesAtChill)).Where(t => t < expiryTick).ToList();
        var afterThaw = bites.Where(t => t >= expiryTick).ToList();
        Check("r41 cadence intact: warm gaps 4, every chilled bite gap 8, post-thaw gaps 4",
            warmBites.Count >= 2 && Gaps(warmBites).All(g => g == 4) && chilledBites.Count >= 100 && Gaps(chilledBites).All(g => g == 8) && afterThaw.Count >= 8 && Gaps(afterThaw).All(g => g == 4),
            $"warmGaps=[{string.Join(",", Gaps(warmBites).Distinct())}] chilledCount={chilledBites.Count} chilledGaps=[{string.Join(",", Gaps(chilledBites).Distinct())}] afterThawGaps=[{string.Join(",", Gaps(afterThaw).Distinct())}]");
        Check("bridge scenario: every bite still costs 4 HP and only bite HP was lost by Wall-nut",
            biteAmounts.Count > 0 && biteAmounts.All(a => a == 4) && plantState.Health == 4000 - 4 * bites.Count && plantState.IsAlive,
            $"amounts=[{string.Join(",", biteAmounts.Distinct())}] hp={plantState.Health} bites={bites.Count}");
        Check("r41 invariant: chill rate change does not rewrite stored walk Speed/WalkRateFps",
            z.Speed == speedAtChill && z.WalkRateFps == walkRateAtChill && z.ChilledTicks == 0,
            $"speed={z.Speed}/{speedAtChill} walkRate={z.WalkRateFps}/{walkRateAtChill} chilledLeft={z.ChilledTicks}");
    }

    /// <summary>
    /// Scenario B: real SNOW_PEA projectile hit chain (Projectile DoImpact -> ActorSceneBridge
    /// ApplyChillToActor) while Z_01 eats Wall-nut. Before the first hit every anim_eat step
    /// is warm 0.351 frames/tick; after it, every sustained chilled step is 0.1755 until death.
    /// </summary>
    private void RunSnowPeaLiveChill()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var catalog = ActorCatalog.LoadEmbedded();
        var snowDef = catalog.Plants.Single(p => p.LegacyId == "SNOW_PEA");
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        var definition = SyntheticLevel("r52-chillanim-snowpea-synthetic-test", 3000, "SNOW_PEA", "WALL_NUT");
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "ChillEatAnimR52SnowPeaLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var runtime = new LevelRuntime(data, definition, plan, assets, new LevelAudioBridge(this), bridge, layer,
            seed: 0x52C2u, playerName: "ChillEatAnim52Snow", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "SNOW_PEA", "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(new[] { "SNOW_PEA", "WALL_NUT" });
        var peaSlot = runtime.BattleCards.ToList().FindIndex(c => c.SeedId == "SNOW_PEA");
        var nutSlot = runtime.BattleCards.ToList().FindIndex(c => c.SeedId == "WALL_NUT");
        Check("snowpea scenario: synthetic level enters Battle with SNOW_PEA + WALL_NUT cards",
            runtime.Phase == LevelPhase.Battle && peaSlot >= 0 && nutSlot >= 0,
            $"phase={runtime.Phase} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        if (peaSlot < 0 || nutSlot < 0) return;
        var plantedPea = runtime.TryPlant(peaSlot, 0, 0);
        var plantedNut = runtime.TryPlant(nutSlot, 2, 0);
        var snow = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == snowDef.Id);
        var wall = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == wallDef.Id);
        Check("snowpea scenario: real visual-bound SNOW_PEA and WALL_NUT actors created",
            plantedPea && plantedNut && snow is not null && wall is not null && snow.State.VisualBound && wall.State.VisualBound,
            $"plantedPea={plantedPea} plantedNut={plantedNut} snow={(snow is not null)} wall={(wall is not null)}");
        if (snow is null || wall is null) return;
        snow.SetProcess(false);
        wall.SetProcess(false);
        var wallState = wall.State;
        var spawned = runtime.SpawnZombieAtForTest("Z_01", wall.WorldX + 32f, 0);
        var zombie = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.State.IsZombie && z.State.Row == 0);
        Check("snowpea scenario: spawns real visual-bound Z_01 ZombieActor next to Wall-nut",
            spawned && zombie is not null && zombie.State.VisualBound, $"spawned={spawned} zombie={(zombie is not null)}");
        if (zombie is null) return;
        zombie.SetProcess(false);
        var z = zombie.State;
        var body = zombie.Sprite?.Body;
        Check("snowpea scenario: ZombieActor has real ReanimPlayer body", body is not null);
        if (body is null) return;
        var fps = zombie.Sprite!.BodyDefinition?.Fps ?? 12f;
        var span = (z.Definition.Reanim?.EatFrameCount ?? 40) - 1f;
        var warmSpeedExpected = 36f / fps;
        var chilledSpeedExpected = 18f / fps;
        const float warmNormExpected = 36f * 0.01f / 40f;
        const float chilledNormExpected = 36f * 0.5f * 0.01f / 40f;
        var warmNorm = new List<float>();
        var chilledNorm = new List<float>();
        var warmCursor = new List<float>();
        var chilledCursor = new List<float>();
        var warmSpeedObserved = new List<float>();
        var chilledSpeedObserved = new List<float>();
        var bites = new List<int>();
        var lastHealth = wallState.Health;
        var firstChillTick = -1;
        var firstSnowPeaFireTick = -1;
        var projectilesSeen = 0;
        var lastProjectileCount = 0;
        var lastZombieHealth = z.Health;
        var snowDamageEvents = 0;
        var prevEating = false;
        var prevT = 0f;
        var prevCursor = 0f;
        var prevChilled = false;
        var relationErrors = 0;
        var loop = 0;
        for (var i = 0; i < 3500 && runtime.Phase == LevelPhase.Battle; i++)
        {
            loop++;
            runtime.Step();
            var bt = (int)runtime.BattleTick;
            if (wallState.Health < lastHealth)
            {
                bites.Add(bt);
                lastHealth = wallState.Health;
            }
            if (runtime.Projectiles.Count > lastProjectileCount)
            {
                projectilesSeen += runtime.Projectiles.Count - lastProjectileCount;
                if (firstSnowPeaFireTick < 0) firstSnowPeaFireTick = bt;
            }
            lastProjectileCount = runtime.Projectiles.Count;
            if (z.Health < lastZombieHealth)
            {
                snowDamageEvents += lastZombieHealth - z.Health;
                lastZombieHealth = z.Health;
            }
            if (firstChillTick < 0 && z.ChilledTicks > 0) firstChillTick = bt;
            var eating = IsEating(z, body);
            if (eating && prevEating && string.Equals(body.CurrentAnimation?.Name, "anim_eat", StringComparison.Ordinal))
            {
                var wrapped = z.EatAnimTime - MathF.Floor(z.EatAnimTime);
                var expectedCursor = Math.Clamp(wrapped, 0f, 0.99999f) * span;
                if (MathF.Abs(body.Cursor - expectedCursor) > 0.002f) relationErrors++;
                var dn = WrapDelta(prevT, z.EatAnimTime, 1f);
                var dc = WrapDelta(prevCursor, body.Cursor, span);
                if (!prevChilled && z.ChilledTicks == 0)
                {
                    warmNorm.Add(dn); warmCursor.Add(dc); warmSpeedObserved.Add(body.Speed);
                }
                else if (prevChilled && z.ChilledTicks > 0)
                {
                    chilledNorm.Add(dn); chilledCursor.Add(dc); chilledSpeedObserved.Add(body.Speed);
                }
            }
            prevEating = eating;
            prevT = z.EatAnimTime;
            prevCursor = body.Cursor;
            prevChilled = z.ChilledTicks > 0;
            if (!z.IsAlive) break;
        }
        var gaps = Gaps(bites);
        Note($"snowpea live: steps={loop} battleTick={runtime.BattleTick} phase={runtime.Phase} firstFireTick={firstSnowPeaFireTick} projectilesSeen={projectilesSeen} snowDamageToZombie={snowDamageEvents} zombieHp={z.Health} zombieAlive={z.IsAlive} firstChillTick={firstChillTick} wallHp={wallState.Health} bites={bites.Count}");
        Note($"snowpea live: warmSteps={warmNorm.Count} chilledSteps={chilledNorm.Count} warmFrames={F(Mean(warmCursor))} chilledFrames={F(Mean(chilledCursor))} ratio={F(Mean(chilledCursor) / MathF.Max(0.000001f, Mean(warmCursor)))}");
        Check("SnowPea live: real SNOW_PEA fires real projectiles and runtime hit chain chills the eating zombie",
            projectilesSeen >= 5 && snowDamageEvents >= 100 && firstChillTick > 0,
            $"projectilesSeen={projectilesSeen} snowDamage={snowDamageEvents} firstChillTick={firstChillTick} zombieHp={z.Health} alive={z.IsAlive}");
        Check("SnowPea live: before first chill hit every anim_eat cursor step is warm 0.009 normalized / 0.351 frames per 100Hz tick",
            warmNorm.Count >= 20 && AllNear(warmNorm, warmNormExpected, TolNorm) && AllNear(warmCursor, warmNormExpected * span, TolCursor) && AllNear(warmSpeedObserved, warmSpeedExpected, TolSpeed),
            $"n={warmNorm.Count} meanNorm={F(Mean(warmNorm))} meanFrames={F(Mean(warmCursor))} meanSpeed={F(Mean(warmSpeedObserved))} expectedSpeed={F(warmSpeedExpected)}");
        Check("SnowPea live: after real projectile chill every anim_eat cursor step is halved (0.0045 normalized / 0.1755 frames per 100Hz tick) until death",
            chilledNorm.Count >= 500 && AllNear(chilledNorm, chilledNormExpected, TolNorm) && AllNear(chilledCursor, chilledNormExpected * span, TolCursor) && AllNear(chilledSpeedObserved, chilledSpeedExpected, TolSpeed),
            $"n={chilledNorm.Count} meanNorm={F(Mean(chilledNorm))} meanFrames={F(Mean(chilledCursor))} meanSpeed={F(Mean(chilledSpeedObserved))} expectedSpeed={F(chilledSpeedExpected)} minFrames={(chilledCursor.Count > 0 ? F(chilledCursor.Min()) : "-")} maxFrames={(chilledCursor.Count > 0 ? F(chilledCursor.Max()) : "-")}");
        Check("SnowPea live: chilled/warm cursor step ratio is 0.5 and real Body.Cursor tracks State.EatAnimTime on every warmed sample",
            warmCursor.Count > 0 && chilledCursor.Count > 0 && MathF.Abs(Mean(chilledCursor) / Mean(warmCursor) - 0.5f) < 0.001f && relationErrors == 0,
            $"ratio={F(Mean(chilledCursor) / MathF.Max(0.000001f, Mean(warmCursor)))} cursorRelationErrors={relationErrors}");
        var gapsBefore = firstChillTick > 0 ? gaps.Where((g, idx) => bites[idx + 1] <= firstChillTick).ToList() : new List<int>();
        Check("SnowPea live: bites before first chill are 4 ticks apart",
            bites.Count >= 4 && gapsBefore.Count >= 2 && gapsBefore.All(g => g == 4),
            $"warmGapDistinct=[{string.Join(",", gapsBefore.Distinct())}] firstChillTick={firstChillTick} bitesHead=[{string.Join(",", bites.Take(8))}]");
        var firstChilledIndex = firstChillTick > 0 ? bites.FindIndex(t => t > firstChillTick) : -1;
        var chilledSteadyGaps = firstChilledIndex >= 1 ? Gaps(bites.Skip(firstChilledIndex).ToList()) : new List<int>();
        Check("SnowPea live r41 cadence intact: after the first chilled bite every following bite gap is 8 ticks",
            firstChilledIndex >= 2 && chilledSteadyGaps.Count >= 30 && chilledSteadyGaps.All(g => g == 8),
            $"firstChilledIndex={firstChilledIndex} steadyGapDistinct=[{string.Join(",", chilledSteadyGaps.Distinct())}] steadyCount={chilledSteadyGaps.Count}");
        Check("SnowPea live: each bite removes 4 HP and the zombie dies still chilled",
            wallState.Health == 4000 - 4 * bites.Count && !z.IsAlive && z.Health == 0 && snowDamageEvents == z.MaxHealth && z.ChilledTicks > 0,
            $"wallHp={wallState.Health} bites={bites.Count} zombieHp={z.Health} alive={z.IsAlive} snowDamage={snowDamageEvents} chilledLeft={z.ChilledTicks}");
    }

    /// <summary>
    /// Scenario C: the zombie definitions without reanim.eatFrameCount never advance the
    /// sim EatAnimTime; their anim_eat is auto-advanced by ReanimPlayer with Body.Speed set
    /// from ZombieActor.ApplyVisualState. Remove Z_01's eatFrameCount in a test-only catalog
    /// so the real ZombieActor takes that production fallback: one 100Hz Advance must be
    /// 0.351 frames warm, 0.1755 chilled, 0.351 after clearing chill.
    /// </summary>
    private void RunAutoAdvanceFallback()
    {
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary;
        Check("fallback scenario: ReanimAssetLibrary loaded", library is not null);
        if (library is null) return;
        var path = ProjectSettings.GlobalizePath("res://src/Data/GameData/actors.json");
        var root = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var zNode = root["zombies"]!.AsArray().Single(z => (string?)z!["actorId"] == "Z_01")!.AsObject();
        var reanimNode = zNode["reanim"]!.AsObject();
        Check("fallback fixture: test-only catalog removes eatFrameCount from Z_01", reanimNode.Remove("eatFrameCount"));
        var catalog = ActorCatalog.FromJson(root.ToJsonString(), "<r52 probe auto-advance without eatFrameCount>");
        var zDef = catalog.GetZombie(0);
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        Check("fallback fixture: Z_01 Reanim.EatFrameCount = 0 (takes auto-advance path)", (zDef.Reanim?.EatFrameCount ?? -1) == 0);
        var host = new DirectHost();
        var plant = Actor.Spawn(wallDef.Key, catalog, library, 200f, 280f, row: 0, column: 0, aiEnabled: false,
            isPreview: false, host: host, handle: 95201, parent: this);
        host.PlantActor = plant;
        plant.SetProcess(false);
        var zombie = Actor.Spawn(zDef.Key, catalog, library, 230f, 280f, row: 0, column: 0, aiEnabled: true,
            isPreview: false, host: host, handle: 95202, parent: this) as ZombieActor;
        Check("fallback scenario: real ZombieActor + ReanimPlayer body spawned", zombie?.Sprite?.Body is not null);
        if (zombie?.Sprite?.Body is not { } body) return;
        zombie.SetProcess(false);
        var z = zombie.State;
        var entry = -1;
        for (var tick = 1; tick <= 400; tick++)
        {
            host.Tick = tick;
            plant.Tick(host);
            zombie.Tick(host);
            if (z.Phase == ActorPhase.Attacking)
            {
                entry = tick;
                break;
            }
        }
        Check("fallback scenario: real Z_01 (without eatFrameCount) reaches Attacking", entry > 0 && !z.HeadDropped, $"entry={entry} phase={z.Phase}");
        if (entry <= 0) return;
        var fps = zombie.Sprite!.BodyDefinition?.Fps ?? 12f;
        var animation = body.CurrentAnimation;
        var nameOk = string.Equals(animation?.Name, "anim_eat", StringComparison.Ordinal);
        var count = animation?.FrameCount ?? 0;
        var span = count - 1f;
        Check("fallback scenario: real ZombieActor plays anim_eat through ReanimPlayer.AutoAdvance (sim EatAnimTime stays 0)",
            nameOk && body.AutoAdvance && z.EatAnimTime == 0f && count == 40, $"anim={animation?.Name} auto={body.AutoAdvance} simEatT={z.EatAnimTime} frames={count}");
        if (!nameOk || span <= 0f) return;
        var warmSpeedExpected = 36f / fps;
        var chilledSpeedExpected = 18f / fps;
        const float warmExpected = 0.351f;
        const float chilledExpected = 0.1755f;
        var warmBefore = body.Cursor;
        body.Advance(0.01f);
        var warm = WrapDelta(warmBefore, body.Cursor, span);
        var warmSpeed = body.Speed;
        var newly = zombie.ApplyChill(1000, 0.4f);
        zombie.SyncVisualFrame();
        var chilledBefore = body.Cursor;
        body.Advance(0.01f);
        var chilled = WrapDelta(chilledBefore, body.Cursor, span);
        var chilledSpeed = body.Speed;
        z.ChilledTicks = 0;
        zombie.SyncVisualFrame();
        var recoveredBefore = body.Cursor;
        body.Advance(0.01f);
        var recovered = WrapDelta(recoveredBefore, body.Cursor, span);
        var recoveredSpeed = body.Speed;
        Note($"fallback auto-advance: frameStep warm={F(warm)} chilled={F(chilled)} recovered={F(recovered)}; Speed warm={F(warmSpeed)} chilled={F(chilledSpeed)} recovered={F(recoveredSpeed)} (fps={fps})");
        Check("fallback auto-advance: chilling real ZombieActor with no eatFrameCount halves anim_eat to 0.1755 frames per 100Hz Advance; clearing restores 0.351",
            newly && MathF.Abs(warm - warmExpected) < 0.001f && MathF.Abs(chilled - chilledExpected) < 0.001f && MathF.Abs(recovered - warmExpected) < 0.001f,
            $"newly={newly} warm={F(warm)} chilled={F(chilled)} recovered={F(recovered)}");
        Check("fallback auto-advance: ReanimPlayer.Speed is data-driven warm 3.0 -> chilled 1.5 -> warm 3.0 (36/fps -> 18/fps -> 36/fps)",
            MathF.Abs(warmSpeed - warmSpeedExpected) < TolSpeed && MathF.Abs(chilledSpeed - chilledSpeedExpected) < TolSpeed && MathF.Abs(recoveredSpeed - warmSpeedExpected) < TolSpeed && warmSpeed > chilledSpeed,
            $"speeds={F(warmSpeed)}/{F(chilledSpeed)}/{F(recoveredSpeed)} expected={F(warmSpeedExpected)}/{F(chilledSpeedExpected)}/{F(warmSpeedExpected)}");
        plant.QueueFree();
        zombie.QueueFree();
    }

    /// <summary>
    /// Scenario D (r60 corrected): MAD newspaper plays anim_eat_nopaper through the SAME
    /// seek-driven walker 100Hz cursor as anim_eat at 36fps (18fps chilled). Auto-advance
    /// at the clip definition fps 12 was the r52 bug; Body.Speed is the absolute 36/12 -> 3.
    /// </summary>
    private void RunPaperlessEatAnimation()
    {
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary;
        if (library is null) return;
        var catalog = ActorCatalog.LoadEmbedded();
        var zDef = catalog.Zombies.Single(z => z.LegacyId == "NEWSPAPER_ZOMBIE");
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        var host = new DirectHost();
        var plant = Actor.Spawn(wallDef.Key, catalog, library, 200f, 280f, row: 0, column: 0, aiEnabled: false,
            isPreview: false, host: host, handle: 95301, parent: this);
        host.PlantActor = plant;
        plant.SetProcess(false);
        var zombie = Actor.Spawn(zDef.Key, catalog, library, 230f, 280f, row: 0, column: 0, aiEnabled: true,
            isPreview: false, host: host, handle: 95302, parent: this) as ZombieActor;
        Check("paperless scenario: real Z_06 newspaper ZombieActor spawned", zombie?.Sprite?.Body is not null);
        if (zombie?.Sprite?.Body is not { } body) return;
        zombie.SetProcess(false);
        var z = zombie.State;
        var entry = -1;
        for (var tick = 1; tick <= 400; tick++)
        {
            host.Tick = tick;
            plant.Tick(host);
            zombie.Tick(host);
            if (z.Phase == ActorPhase.Attacking)
            {
                entry = tick;
                break;
            }
        }
        Check("paperless scenario: real Z_06 reaches Attacking with anim_eat", entry > 0 && !z.HeadDropped && body.CurrentAnimation?.Name == "anim_eat", $"entry={entry} phase={z.Phase} anim={body.CurrentAnimation?.Name}");
        if (entry <= 0) return;
        // r54: the presentation-only OnShieldBroken hook is gone. Break the shield through
        // the real damage pipeline, then run the 163-tick anim_gasp (13 frames @8fps) and
        // wait for the real NewspaperComponent to enter MAD + re-acquire the plant.
        zombie.ApplyDamage(z.ShieldMaxHealth, DamageKind.Normal);
        var paperGuard = 0;
        var phaseTick = host.Tick + 1;
        while (z.State != NewspaperComponent.StateMad && paperGuard++ < 400)
        {
            host.Tick = phaseTick++;
            plant.Tick(host);
            zombie.Tick(host);
        }
        var reattackGuard = 0;
        while (z.Phase != ActorPhase.Attacking && reattackGuard++ < 80)
        {
            host.Tick = phaseTick++;
            plant.Tick(host);
            zombie.Tick(host);
        }
        zombie.SyncVisualFrame();
        // r60-screencdoor: both reading anim_eat and MAD anim_eat_nopaper are seek-driven from
        // the walker 100Hz cursor. UpdateAnimSpeed (GOTY Zombie.cpp:6670-6681) gives the
        // newspaper type the ordinary 36fps eating rate for BOTH clips; StartEating (6736-6739)
        // only swaps the clip name. So the old "PlayEatNoPaper auto-advance at 1x clip fps=12"
        // expectation was wrong: Body.Speed must be 36/12=3 warm and 18/12=1.5 chilled, with
        // AutoAdvance=false and the cursor advanced by WalkerComponent (24 frames => .015/tick).
        var paperlessName = body.CurrentAnimation?.Name ?? "<none>";
        var frameCount = body.CurrentAnimation?.FrameCount ?? 0;
        var span = frameCount - 1f;
        var warmSpeed = body.Speed;
        var warmAuto = body.AutoAdvance;
        var warmT = z.EatAnimTime;
        var warmCursor = body.Cursor;
        host.Tick++; plant.Tick(host); zombie.Tick(host);
        var warmNorm = WrapDelta(warmT, z.EatAnimTime, 1f);
        var warmStep = span > 0f ? WrapDelta(warmCursor, body.Cursor, span) : 0f;
        var newly = zombie.ApplyChill(1000, 0.4f);
        var chillT = z.EatAnimTime;
        var chilledCursor = body.Cursor;
        host.Tick++; plant.Tick(host); zombie.Tick(host);
        zombie.SyncVisualFrame();
        var chilledSpeed = body.Speed;
        var chilledAuto = body.AutoAdvance;
        var chilledNorm = WrapDelta(chillT, z.EatAnimTime, 1f);
        var chilledStep = span > 0f ? WrapDelta(chilledCursor, body.Cursor, span) : 0f;
        z.ChilledTicks = 0;
        zombie.SyncVisualFrame();
        var recoveredSpeed = body.Speed;
        var recoveredAuto = body.AutoAdvance;
        var recoveredT = z.EatAnimTime;
        var recoveredCursor = body.Cursor;
        host.Tick++; plant.Tick(host); zombie.Tick(host);
        var recoveredNorm = WrapDelta(recoveredT, z.EatAnimTime, 1f);
        var recoveredStep = span > 0f ? WrapDelta(recoveredCursor, body.Cursor, span) : 0f;
        Note($"paperless: anim={paperlessName} frames={frameCount} auto warm={warmAuto} chilled={chilledAuto} recovered={recoveredAuto}; speed warm={F(warmSpeed)} chilled={F(chilledSpeed)} recovered={F(recoveredSpeed)}; normStep warm={F(warmNorm)} chilled={F(chilledNorm)} recovered={F(recoveredNorm)}; frameStep warm={F(warmStep)} chilled={F(chilledStep)} recovered={F(recoveredStep)}");
        Check("paperless r60: MAD plays anim_eat_nopaper 24f SEEK-driven (AutoAdvance=false) at 36fps warm = Speed 3, .015 normalized/.345 frame per 100Hz walker tick",
            paperlessName == "anim_eat_nopaper" && frameCount == 24 && !warmAuto &&
            MathF.Abs(warmSpeed - 3f) < TolSpeed && MathF.Abs(warmNorm - 0.015f) < TolNorm && MathF.Abs(warmStep - 0.345f) < TolCursor,
            $"anim={paperlessName} frames={frameCount} auto={warmAuto} speed={F(warmSpeed)} norm={F(warmNorm)} frameStep={F(warmStep)}");
        Check("paperless r60: chill halves MAD to 18fps = Speed 1.5, .0075 normalized/.1725 frame; AutoAdvance stays false",
            newly && !chilledAuto && MathF.Abs(chilledSpeed - 1.5f) < TolSpeed &&
            MathF.Abs(chilledNorm - 0.0075f) < TolNorm && MathF.Abs(chilledStep - 0.1725f) < TolCursor,
            $"auto={chilledAuto} speed={F(chilledSpeed)} norm={F(chilledNorm)} frameStep={F(chilledStep)}");
        Check("paperless r60: clearing chill restores MAD warm Speed 3 and .015/.345 per walker tick; AutoAdvance=false",
            !recoveredAuto && MathF.Abs(recoveredSpeed - 3f) < TolSpeed && MathF.Abs(recoveredNorm - 0.015f) < TolNorm &&
            MathF.Abs(recoveredStep - 0.345f) < TolCursor,
            $"auto={recoveredAuto} speed={F(recoveredSpeed)} norm={F(recoveredNorm)} frameStep={F(recoveredStep)}");
        plant.QueueFree();
        zombie.QueueFree();
    }

    private sealed class DirectHost : IActorHost
    {
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; } = new(0x52D1u);
        public Actor? PlantActor { get; set; }
        public List<int> EatenTicks { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (PlantActor?.State is { IsAlive: true } p)
            {
                target = new ActorTarget(p.Handle, p.ActorId, p.X, p.Y, p.Row, p.Health);
                return true;
            }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            if (kind == DamageKind.Eaten) EatenTicks.Add(Tick);
            if (kind == DamageKind.Eaten && PlantActor?.State is { IsAlive: true } p && p.Handle == target.Handle)
                ActorSimulation.ApplyDamage(p, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}
