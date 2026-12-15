using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 B10 numeric probe: real LevelRuntime + ActorSceneBridge + visual-bound PlantActor/ZombieActor
/// (the production WalkerComponent) on a synthetic one-row level (no shipped level id).
/// Snow-pea chill is applied through the real ActorSceneBridge.ApplyChillToActor entry
/// (1000 ticks, speed x0.4) right after a warm bite, then the probe records actual
/// Wall-nut HP deltas per 100 Hz battle tick through warm -> chilled -> natural expiry -> re-chill.
/// Run: Godot --headless --path . res://src/Dev/ChillBiteR41Probe.tscn
/// </summary>
public partial class ChillBiteR41Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "CHILLBITE41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("CHILLBITE41 INFO " + text);

    public override void _Ready()
    {
        try
        {
            CheckCatalogData();
            RunRuntimeWarmChillRecover();
            RunSnowPeaLiveChill();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("CHILLBITE41 EXCEPTION " + ex);
        }
        GD.Print($"CHILLBITE41 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void CheckCatalogData()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var bad = new List<string>();
        foreach (var zombie in catalog.Zombies)
        {
            var walker = zombie.FindComponent("walker");
            if (walker is null || walker.GetInt("eatIntervalTicks", 0) != 4 || walker.GetInt("eatDamage", 0) != 4 ||
                Math.Abs(walker.GetFloat("chilledEatIntervalFactor", 0f) - 2f) > 0.0001f)
                bad.Add(zombie.Id);
        }
        Check("all 33 zombie walkers: eatIntervalTicks=4, eatDamage=4, chilledEatIntervalFactor=2.0", bad.Count == 0 && catalog.Zombies.Count == 33,
            $"bad=[{string.Join(",", bad)}]");
    }

    private static List<int> Gaps(IReadOnlyList<int> ticks)
    {
        var gaps = new List<int>();
        for (var i = 1; i < ticks.Count; i++) gaps.Add(ticks[i] - ticks[i - 1]);
        return gaps;
    }

    private void RunRuntimeWarmChillRecover()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var catalog = ActorCatalog.LoadEmbedded();
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        var zombieDef = catalog.Zombies.Single(z => z.LegacyId == "ZOMBIE");
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r41-chillbite-runtime-synthetic-test",
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 2000,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "WALL_NUT" } },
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
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "ChillBiteR41RuntimeLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        IActorCombatBridge combat = bridge;
        var runtime = new LevelRuntime(data, definition, plan, assets, new LevelAudioBridge(this), bridge, layer,
            seed: 0x41B1u, playerName: "ChillBite41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        Check("synthetic generic level enters Chooser", runtime.Phase == LevelPhase.Chooser && runtime.ChooserEnabled,
            $"phase={runtime.Phase} chooser={runtime.ChooserEnabled}");
        runtime.ConfirmChooser(new[] { "WALL_NUT" });
        Check("chooser confirms to Battle with WALL_NUT slot 0",
            runtime.Phase == LevelPhase.Battle && runtime.BattleCards.Count == 1 && runtime.BattleCards[0].SeedId == "WALL_NUT",
            $"phase={runtime.Phase} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        var planted = runtime.TryPlant(0, 1, 0);
        var plant = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.ActorId.ToString() == wallDef.Id);
        Check("real TryPlant(0,1,0) creates a visual-bound Wall-nut PlantActor with full 4000 HP",
            planted && plant is not null && plant.State.VisualBound && plant.State.Health == 4000,
            $"planted={planted} actor={(plant is not null)} velBound={plant?.State.VisualBound} hp={plant?.State.Health}");
        if (plant is null) return;
        plant.SetProcess(false);
        var plantState = plant.State;
        var plantX = plant.WorldX;
        var spawned = runtime.SpawnZombieAtForTest("Z_01", plantX + 32f, 0);
        var zombie = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.State.IsZombie && z.State.Row == 0);
        Check("real SpawnZombieAtForTest(\"Z_01\", plantX+32, row 0) creates a visual-bound ZombieActor",
            spawned && zombie is not null && zombie.State.VisualBound,
            $"spawned={spawned} actor={(zombie is not null)} visBound={zombie?.State.VisualBound}");
        if (zombie is null) return;
        zombie.SetProcess(false);
        var zombieState = zombie.State;
        var zombieHandle = (int)zombie.Handle;
        var zombieSnapshot = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.Handle == zombieHandle);
        Check("real bridge snapshot exposes the zombie handle (Walker state is live production data)",
            zombieSnapshot.IsAlive && zombieSnapshot.Row == 0,
            $"handle={zombieHandle} snapHandle={zombieSnapshot.Handle} alive={zombieSnapshot.IsAlive} row={zombieSnapshot.Row} zx={zombieState.X:F2} plantX={plantX:F2}");

        var bites = new List<int>();
        var hpDeltas = new List<int>();
        var lastHealth = plantState.Health;
        var chilled = false;
        var chillTick = -1;
        var chillAtTick = -1;
        var ageAtChill = -1;
        var expiryTick = -1;
        var bitesAtChill = -1;
        var warmGapsAtChill = new List<int>();
        var speedAtChill = 0f;
        var walkRateAtChill = 0f;
        var steps = 0;
        for (var i = 0; i < 1500 && runtime.Phase == LevelPhase.Battle; i++)
        {
            steps++;
            runtime.Step();
            var bt = (int)runtime.BattleTick;
            var hp = plantState.Health;
            if (hp < lastHealth)
            {
                bites.Add(bt);
                hpDeltas.Add(lastHealth - hp);
                lastHealth = hp;
            }
            // r42: do not chill on the aligned third bite. Wait two warm ticks after it so
            // the chill is mid-period (r43: the Initialize mGroanCounter=Rand(101)+400 draw
            // moves this seed's spawn speed; the third bite is now at age 20 and the chill
            // at age 22, 22 % 8 == 6). The expectations below derive from ageAtChill, not a
            // hard-coded entry age, so the mZombieAge phase rule is what is exercised.
            if (!chilled && chillAtTick < 0 && bites.Count >= 3)
                chillAtTick = bt + 2;
            if (!chilled && chillAtTick >= 0 && bt >= chillAtTick)
            {
                warmGapsAtChill = Gaps(bites);
                var newlyChilled = combat.ApplyChillToActor(zombieHandle, 1000, 0.4f);
                Check("real ActorSceneBridge.ApplyChillToActor(handle,1000,0.4) first mid-period chill returns true", newlyChilled,
                    $"chillTick={bt} zombieHandle={zombieHandle} bittenCount={bites.Count} plantHp={hp}");
                Check("live zombie state after chill: ChilledTicks=1000, ChillSpeedFactor=0.4, still eating",
                    zombieState.ChilledTicks == 1000 && Math.Abs(zombieState.ChillSpeedFactor - 0.4f) < 0.0001f && zombieState.Phase == ActorPhase.Attacking,
                    $"chilled={zombieState.ChilledTicks} speedFactor={zombieState.ChillSpeedFactor} phase={zombieState.Phase} cooldown={zombieState.AttackCooldown}");
                chilled = true;
                chillTick = bt;
                ageAtChill = zombieState.AgeTicks;
                bitesAtChill = bites.Count;
                speedAtChill = zombieState.Speed;
                walkRateAtChill = zombieState.WalkRateFps;
            }
            else if (chilled && expiryTick < 0 && zombieState.ChilledTicks == 0)
            {
                expiryTick = bt;
            }
            if (expiryTick > 0 && bt >= expiryTick + 40) break;
        }

        Note($"warm->chill->expiry->rechill: steps={steps} battleTick={runtime.BattleTick} phase={runtime.Phase} zombieAlive={zombieState.IsAlive} zombieHp={zombieState.Health} plantHp={plantState.Health} plantAlive={plantState.IsAlive}");
        Note($"bites=[{string.Join(",", bites)}]");
        Note($"hpDeltas=[{string.Join(",", hpDeltas.Distinct())}] distinctHpAfterBite=[{string.Join(",", hpDeltas.Distinct())}] bites={bites.Count}");
        var gaps = Gaps(bites);
        Note($"gaps=[{string.Join(",", gaps)}]");
        Note($"chillTick={chillTick} bitesAtChill={bitesAtChill} expiryTick={expiryTick} warmGapsBeforeChill=[{string.Join(",", warmGapsAtChill)}]");

        Check("real runtime observed >=3 warm bites before chill", bitesAtChill >= 3 && warmGapsAtChill.Count >= 2 && warmGapsAtChill.All(g => g == 4),
            $"bitesAtChill={bitesAtChill} warmGaps=[{string.Join(",", warmGapsAtChill)}]");
        Check("real runtime: every bite removes exactly 4 HP from the real Wall-nut actor (data eatDamage)",
            hpDeltas.Count > 0 && hpDeltas.All(d => d == 4) && plantState.Health == 4000 - 4 * bites.Count,
            $"deltas=[{string.Join(",", hpDeltas.Distinct())}] health={plantState.Health} bites={bites.Count}");
        var expectedFirstChilled = ((ageAtChill / 8) + 1) * 8;
        Check($"chill applied mid-period at age {ageAtChill}: next bite is the next mZombieAge%8==0 ({expectedFirstChilled}), not a rescaled +4 countdown",
            bitesAtChill >= 0 && bitesAtChill < bites.Count && ageAtChill > 0 && ageAtChill % 8 != 0 &&
            bites[bitesAtChill] == expectedFirstChilled && expectedFirstChilled == chillTick + (8 - ageAtChill % 8),
            $"chillTick={chillTick} ageAtChill={ageAtChill} nextBite={(bitesAtChill >= 0 && bitesAtChill < bites.Count ? bites[bitesAtChill] : -1)} expected={expectedFirstChilled} bitesAtChill={bitesAtChill}");
        var chilledSlice = bitesAtChill >= 0 ? bites.Skip(bitesAtChill).Where(t => t < expiryTick).ToList() : new List<int>();
        var chilledGaps = Gaps(chilledSlice);
        Check("real runtime chilled cadence: every full bite-to-bite gap between chill and expiry is 8 ticks",
            chilledSlice.Count >= 100 && chilledGaps.Count > 0 && chilledGaps.All(g => g == 8) && chilledSlice.All(t => t % 8 == 0),
            $"chilledBites={chilledSlice.Count} gapsDistinct=[{string.Join(",", chilledGaps.Distinct())}] first={chilledSlice.FirstOrDefault()} last={chilledSlice.LastOrDefault()}");
        Check("real runtime natural chill expiry at exactly chillTick+1000 ticks", expiryTick == chillTick + 1000,
            $"chillTick={chillTick} expiryTick={expiryTick} delta={(expiryTick >= 0 && chillTick >= 0 ? expiryTick - chillTick : -1)}");
        var afterExpiry = bites.Where(t => t >= expiryTick).ToList();
        var afterGaps = Gaps(afterExpiry);
        var expectedFirstWarm = ((expiryTick + 3) / 4) * 4;
        Check($"thaw at age {expiryTick} (age%4=={expiryTick % 4}): no bite on expiry tick; next mZombieAge%4==0 is {expectedFirstWarm} and every following gap is 4 ticks",
            expiryTick > 0 && afterExpiry.Count >= 6 && afterExpiry[0] == expectedFirstWarm && afterExpiry[0] == expiryTick + 2 && afterGaps.All(g => g == 4) && afterExpiry.All(t => t % 4 == 0),
            $"afterExpiry=[{string.Join(",", afterExpiry)}] gaps=[{string.Join(",", afterGaps)}] firstDelta={(afterExpiry.Count > 0 ? afterExpiry[0] - expiryTick : -1)}");
        Check("real runtime post-thaw bite count in first 40 ticks is ~10 (4-tick cadence, not 8)",
            bites.Count(t => t >= expiryTick && t <= expiryTick + 40) >= 9,
            $"postThawBites={(bites.Count(t => t >= expiryTick && t <= expiryTick + 40))}");
        Check("chill touched only the eat interval: stored walk speed and walk animation rate were not rewritten",
            zombieState.Speed == speedAtChill && zombieState.WalkRateFps == walkRateAtChill && zombieState.ChilledTicks == 0,
            $"speed={zombieState.Speed}/{speedAtChill} walkRate={zombieState.WalkRateFps}/{walkRateAtChill} chilledLeft={zombieState.ChilledTicks}");
        Check("at observation end both real actors remain alive; battle still active; plant lost only bite HP",
            runtime.Phase == LevelPhase.Battle && zombieState.IsAlive && plantState.IsAlive && plantState.Health == 4000 - 4 * bites.Count,
            $"phase={runtime.Phase} zombieAlive={zombieState.IsAlive} plantAlive={plantState.IsAlive} plantHp={plantState.Health} zombieHp={zombieState.Health}");

        if (expiryTick <= 0) return;
        // Re-chill after full recovery with the real bridge entry point: +8 cadence again.
        var bitesAtRechill = bites.Count;
        var rechilled = combat.ApplyChillToActor(zombieHandle, 1000, 0.4f);
        var rechillTick = (int)runtime.BattleTick;
        var ageAtRechill = zombieState.AgeTicks;
        Check("real bridge ApplyChillToActor after thaw returns true (new 0->positive transition)", rechilled && zombieState.ChilledTicks == 1000,
            $"newlyChilled={rechilled} chilled={zombieState.ChilledTicks} rechillTick={rechillTick} ageAtRechill={ageAtRechill}");
        for (var i = 0; i < 32 && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            var hp = plantState.Health;
            if (hp < lastHealth)
            {
                bites.Add((int)runtime.BattleTick);
                hpDeltas.Add(lastHealth - hp);
                lastHealth = hp;
            }
        }
        var rechilledBites = bites.Skip(bitesAtRechill).ToList();
        var rechilledGaps = Gaps(rechilledBites);
        var expectedFirstRechilled = ((ageAtRechill / 8) + 1) * 8;
        Note($"rechillTick={rechillTick} ageAtRechill={ageAtRechill} rechilledBites=[{string.Join(",", rechilledBites)}] gaps=[{string.Join(",", rechilledGaps)}]");
        Check($"re-chilled mid-period at age {ageAtRechill} (age%8=={ageAtRechill % 8}): next bite is the next mZombieAge%8==0 at {expectedFirstRechilled}, then every gap is 8 ticks, still 4 HP per bite",
            rechilledBites.Count >= 3 && rechilledBites[0] == expectedFirstRechilled && rechilledGaps.All(g => g == 8) && rechilledBites.All(t => t % 8 == 0) && hpDeltas.All(d => d == 4),
            $"first={rechilledBites.FirstOrDefault()} expected={expectedFirstRechilled} gaps=[{string.Join(",", rechilledGaps)}]");
    }

    /// <summary>
    /// End-to-end Snow Pea: plant the real P_06 shooter and a Wall-nut, let a real Z_01
    /// eat the Wall-nut while SNOW_PEA projectiles hit it. The runtime's own projectile
    /// impact -> ActorSceneBridge.ApplyChillToActor path must slow the bite gaps to 8.
    /// </summary>
    private void RunSnowPeaLiveChill()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var catalog = ActorCatalog.LoadEmbedded();
        var snowDef = catalog.Plants.Single(p => p.LegacyId == "SNOW_PEA");
        var wallDef = catalog.Plants.Single(p => p.LegacyId == "WALL_NUT");
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r41-chillbite-snowpea-synthetic-test",
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 3000,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 2, Seeds = new List<string> { "SNOW_PEA", "WALL_NUT" } },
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
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "ChillBiteR41SnowPeaLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var runtime = new LevelRuntime(data, definition, plan, assets, new LevelAudioBridge(this), bridge, layer,
            seed: 0x41C2u, playerName: "ChillBite41Snow", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "SNOW_PEA", "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(new[] { "SNOW_PEA", "WALL_NUT" });
        var peaSlot = runtime.BattleCards.ToList().FindIndex(c => c.SeedId == "SNOW_PEA");
        var nutSlot = runtime.BattleCards.ToList().FindIndex(c => c.SeedId == "WALL_NUT");
        Check("real SnowPea scenario enters Battle with SNOW_PEA + WALL_NUT cards",
            runtime.Phase == LevelPhase.Battle && peaSlot >= 0 && nutSlot >= 0,
            $"phase={runtime.Phase} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        if (peaSlot < 0 || nutSlot < 0) return;
        var plantedPea = runtime.TryPlant(peaSlot, 0, 0);
        var plantedNut = runtime.TryPlant(nutSlot, 2, 0);
        var snow = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == snowDef.Id);
        var wall = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == wallDef.Id);
        Check("real TryPlant creates visual-bound SNOW_PEA and WALL_NUT actors",
            plantedPea && plantedNut && snow is not null && wall is not null && snow.State.VisualBound && wall.State.VisualBound,
            $"plantedPea={plantedPea} plantedNut={plantedNut} snow={(snow is not null)} wall={(wall is not null)} snowX={snow?.WorldX:F1} wallX={wall?.WorldX:F1}");
        if (snow is null || wall is null) return;
        snow.SetProcess(false);
        wall.SetProcess(false);
        var wallState = wall.State;
        var spawned = runtime.SpawnZombieAtForTest("Z_01", wall.WorldX + 32f, 0);
        var zombie = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.State.IsZombie && z.State.Row == 0);
        Check("SnowPea scenario spawns real Z_01 next to the Wall-nut", spawned && zombie is not null && zombie.State.VisualBound,
            $"spawned={spawned} zombie={(zombie is not null)}");
        if (zombie is null) return;
        zombie.SetProcess(false);
        var zombieState = zombie.State;
        var bites = new List<int>();
        var lastHealth = wallState.Health;
        var firstChillTick = -1;
        var firstSnowPeaFireTick = -1;
        var projectilesSeen = 0;
        var lastProjectileCount = 0;
        var lastZombieHealth = zombieState.Health;
        var snowDamageEvents = 0;
        var loop = 0;
        for (var i = 0; i < 3000 && runtime.Phase == LevelPhase.Battle; i++)
        {
            loop++;
            runtime.Step();
            var bt = (int)runtime.BattleTick;
            var hp = wallState.Health;
            if (hp < lastHealth)
            {
                bites.Add(bt);
                lastHealth = hp;
            }
            if (runtime.Projectiles.Count > lastProjectileCount)
            {
                projectilesSeen += runtime.Projectiles.Count - lastProjectileCount;
                if (firstSnowPeaFireTick < 0) firstSnowPeaFireTick = bt;
            }
            lastProjectileCount = runtime.Projectiles.Count;
            if (zombieState.Health < lastZombieHealth)
            {
                snowDamageEvents += lastZombieHealth - zombieState.Health;
                lastZombieHealth = zombieState.Health;
            }
            if (firstChillTick < 0 && zombieState.ChilledTicks > 0) firstChillTick = bt;
            if (!zombieState.IsAlive) break;
        }
        var gaps = Gaps(bites);
        Note($"snowpea live: steps={loop} battleTick={runtime.BattleTick} phase={runtime.Phase} firstFireTick={firstSnowPeaFireTick} projectilesSeen={projectilesSeen} snowDamageToZombie={snowDamageEvents} zombieHp={zombieState.Health} zombieAlive={zombieState.IsAlive} firstChillTick={firstChillTick} wallHp={wallState.Health} bites={bites.Count}");
        Note($"snowpea bites=[{string.Join(",", bites)}]");
        var gapsBefore = firstChillTick > 0 ? gaps.Where((g, idx) => bites[idx + 1] <= firstChillTick).ToList() : new List<int>();
        Note($"snowpea gaps=[{string.Join(",", gaps)}]");
        Check("real SNOW_PEA fires real projectiles and its hits chill the eating zombie via runtime DoImpact",
            projectilesSeen >= 5 && snowDamageEvents >= 100 && firstChillTick > 0,
            $"projectilesSeen={projectilesSeen} snowDamage={snowDamageEvents} firstChillTick={firstChillTick} zombieHp={zombieState.Health} zombieAlive={zombieState.IsAlive}");
        Check("SnowPea scenario: bites before the first chill hit are 4 ticks apart",
            bites.Count >= 4 && gapsBefore.Count >= 2 && gapsBefore.All(g => g == 4),
            $"gapsBefore=[{string.Join(",", gapsBefore)}] firstChillTick={firstChillTick} bites=[{string.Join(",", bites.Take(8))}...]");
        var firstChilledIndex = firstChillTick > 0 ? bites.FindIndex(t => t > firstChillTick) : -1;
        var chilledSteadyGaps = firstChilledIndex >= 1 ? Gaps(bites.Skip(firstChilledIndex).ToList()) : new List<int>();
        var transitionGap = firstChilledIndex >= 1 ? bites[firstChilledIndex] - bites[firstChilledIndex - 1] : -1;
        Check("SnowPea scenario: after the first chilled bite, every subsequent bite gap is 8 ticks (not 4)",
            firstChilledIndex >= 2 && chilledSteadyGaps.Count >= 30 && chilledSteadyGaps.All(g => g == 8) && transitionGap is >= 4 and <= 8,
            $"firstChilledIndex={firstChilledIndex} transitionGap={transitionGap} steadyGaps=[{string.Join(",", chilledSteadyGaps.Distinct())}] steadyCount={chilledSteadyGaps.Count}");
        Check("SnowPea scenario: each bite removes 4 HP; ongoing snow hits keep the zombie chilled until it dies",
            wallState.Health == 4000 - 4 * bites.Count && !zombieState.IsAlive && zombieState.Health == 0 &&
            snowDamageEvents == zombieState.MaxHealth && zombieState.ChilledTicks > 0,
            $"wallHp={wallState.Health} bites={bites.Count} zombieHp={zombieState.Health} zombieAlive={zombieState.IsAlive} snowDamageEvents={snowDamageEvents} chilledLeft={zombieState.ChilledTicks}");
    }
}
