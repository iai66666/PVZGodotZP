using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 3-7: 3-7 v3 migration, P_22 SPIKEWEED low-profile row attack, the
/// data-driven Z_13 DAMAGE_SPIKE wheelie death and the source-accurate Bobsled response.
/// Real-window evidence: R116World3SpikeweedProbe.</summary>
public class World3SpikeweedR117Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly string[] Pool37 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED",
    };

    private static ActorInstance SpawnPlant(NullActorHost host, string id, int column, int row, long handle = 1)
    {
        var catalog = Catalog;
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle,
            host.GetGridPixelX(column), host.GetGridPixelY(column, row), row, column, true, host);
    }

    private static ActorInstance SpawnZombie(NullActorHost host, string id, float x, int row, long handle)
    {
        var catalog = Catalog;
        var zombie = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(zombie);
        return zombie;
    }

    private static void Step(NullActorHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void Level37_V3Migration_KeepsOriginalChooserAllowedBudgetsMissingAndTorchwoodReward()
    {
        var data = Data;
        var def = data.GetLevel(27).Definition;
        Assert.Equal("3-7", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows!.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.True(def.ReadySetPlant is { Enabled: true, DurationTicks: 1830 });
        Assert.Equal("background3.jpg", def.Presentation!.Background);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.Equal(22, def.SeedBank.Chooser!.Pool.Count);
        Assert.Equal(Pool37, def.SeedBank.Chooser.Pool.ToArray());
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" },
            def.AllowedZombies.ToArray());
        Assert.Equal(30, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        Assert.Equal(1800, def.FirstCountdownReplay);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(new[] { 9, 19, 29 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        var budgets = plan.Waves.Points.Budgets;
        Assert.Equal(30, budgets.Count);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 9, 7, 8, 8, 8, 9, 9, 9, 10, 10, 0 },
            budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7, 7, 8, 8, 8, 9, 9, 9, 10, 10, 10 },
            budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 9, 19, 29 }, budgets.Where(b => b.IsFlag).Select(b => b.Index).ToArray());
        var z = data.Zombies.ToDictionary(item => item.Id, item => item.TypeIndex);
        Assert.Equal(new[] { z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["FLAG_ZOMBIE"] },
            budgets[9].ForcedZombieTypeIndices.ToArray());
        Assert.Equal(8, budgets[19].ForcedZombieTypeIndices.Count); // 7 ZOMBIE + FLAG
        Assert.Equal(7, budgets[19].ForcedZombieTypeIndices.Count(i => i == z["ZOMBIE"]));
        Assert.Equal(z["FLAG_ZOMBIE"], budgets[19].ForcedZombieTypeIndices[^1]);
        Assert.Equal(9, budgets[19].SpendBudget);
        Assert.Equal(8 + 1, budgets[29].ForcedZombieTypeIndices.Count);
        Assert.Equal(8, budgets[29].ForcedZombieTypeIndices.Count(i => i == z["ZOMBIE"]));
        Assert.Equal(z["FLAG_ZOMBIE"], budgets[29].ForcedZombieTypeIndices[^1]);
        Assert.Equal(new[] { z["CONEHEAD_ZOMBIE"], z["BUCKETHEAD_ZOMBIE"], z["SNORKEL_ZOMBIE"], z["ZOMBONI"], z["ZOMBIE_BOBSLED_TEAM"] },
            budgets[29].MissingZombieTypeIndices.ToArray());
        Assert.Equal(0, budgets[29].SpendBudget);
        Assert.All(budgets, b => Assert.Equal(-1, b.IntroZombieTypeIndex));
        Assert.Equal("3-8", def.NextLevel);
        Assert.Equal(new[] { "TORCHWOOD" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        // r116 3-10: the whole pool world 3-1..3-10 is routed; 4-1 is still legacy v2 pending.
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(28).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(29).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(30).Definition, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        {
            var pending = data.GetLevel(50).Definition; // W5 M9: 5-9 routed; 5-10 metadata-only pending
            Assert.Equal(3, pending.SchemaVersion); Assert.True(pending.Capabilities?.LevelScene == true);
            Assert.True(LevelSceneRoute.IsImplemented(pending, data), pending.Id);
            Assert.Null(LevelSceneRoute.GetUnsupportedReason(pending, data));
        }
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        Assert.Equal(50, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data))); // W5 M4: includes 5-4
        var issues = DataCrossValidator.Validate(data, Catalog, AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(data));
        Assert.True(issues.Count == 0, string.Join("\n", issues.Select(i => i.ToString())));
    }

    [Fact]
    public void P22_Spikeweed_IsImplemented_WithDataDrivenContract_AndSourceGroundOnlyPlacement()
    {
        var p = Catalog.Get("P_22");
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.Equal("Caltrop", p.Reanim!.Body);
        Assert.Equal("anim_idle", p.Reanim.BodyIdle);
        Assert.Equal(15f, p.PlantDrawHeightOffsetY);
        // Plant.cpp 3631-3668 pool/6-row branches: bottom row col<7 12, col>=7 1, else 15.
        Assert.Equal(12f, p.PlantDrawHeightOffsetAt(5, 0));
        Assert.Equal(12f, p.PlantDrawHeightOffsetAt(5, 6));
        Assert.Equal(1f, p.PlantDrawHeightOffsetAt(5, 7));
        Assert.Equal(1f, p.PlantDrawHeightOffsetAt(5, 8));
        Assert.Equal(15f, p.PlantDrawHeightOffsetAt(4, 0));
        Assert.Equal(15f, p.PlantDrawHeightOffsetAt(0, 7));
        Assert.True(p.Placement?.OnlyOnGround == true);
        Assert.False(p.Placement?.RequiresWater == true);
        Assert.False(p.Placement?.IsAquaticBase == true);
        var spike = p.FindComponent("spikeweed")!;
        Assert.Equal("health,spikeweed", string.Join(",", p.Components.Select(c => c.Type)));
        Assert.Equal(100, spike.GetInt("attackTicks", 0));
        Assert.Equal(75, spike.GetInt("damageAtCountdown", 0));
        Assert.Equal(20, spike.GetInt("damage", 0));
        Assert.Equal(33, spike.GetInt("damageFlagsRaw", 0));
        Assert.Equal(1, spike.GetInt("damageRangeFlags", 0));
        Assert.Equal(20f, spike.GetFloat("attackOffsetX", 0));
        Assert.Equal(30f, spike.GetFloat("attackWidth", 0));
        Assert.Equal("anim_attack", spike.GetString("attackAnimation", ""));
        Assert.Equal(18f, spike.GetFloat("attackRateFps", 0));
        Assert.Equal(10, spike.GetInt("attackAnimationFrames", 0));
        Assert.Equal("spikeweed_throw", spike.GetString("attackCue", ""));
        Assert.Equal("splat", spike.GetString("hitCue", ""));
        // Source constants: DAMAGE_SPIKE 32 (bit5), DAMAGE_BYPASSES_SHIELD 1 => 33; the
        // Bobsled ice-end TakeDamage(6, 8U) flag is DOESNT_CAUSE_FLASH=8, not Spike.
        Assert.Equal(33, (int)(DamageFlags.BypassShield | DamageFlags.Spike));
        Assert.Equal(8, (int)DamageFlags.DoesntCauseFlash);
        var plant = Data.GetPlant("SPIKEWEED");
        Assert.Equal(100, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(300, plant.Health);
        // Board::CanPlantAt 2814-2820: spiky plants need ground; a pool square or a LilyPad
        // underneath is PLANTING_NEEDS_GROUND. Land rows (0,1,4,5) accept the plant.
        Assert.False(AquaticPlantingRules.CanOccupy(waterCell: true, requiresWater: false, isAquaticBase: false,
            hasBasePlant: true, hasTopPlant: false, onlyOnGround: true));
        Assert.False(AquaticPlantingRules.CanOccupy(waterCell: true, requiresWater: false, isAquaticBase: false,
            hasBasePlant: false, hasTopPlant: false, onlyOnGround: true));
        Assert.True(AquaticPlantingRules.CanOccupy(waterCell: false, requiresWater: false, isAquaticBase: false,
            hasBasePlant: false, hasTopPlant: false, onlyOnGround: true));
        Assert.False(AquaticPlantingRules.CanOccupy(waterCell: false, requiresWater: false, isAquaticBase: false,
            hasBasePlant: false, hasTopPlant: true, onlyOnGround: true));
        // r116 3-8: P_23 TORCHWOOD is now implemented; the next award P_24 TALL_NUT stays dataOnly
        // with its award-card metadata present.
        var torch = Catalog.Get("P_23");
        Assert.Equal(ActorImplementationStatus.Implemented, torch.Status);
        Assert.Equal("Torchwood", torch.Reanim!.Body);
        Assert.NotNull(torch.BodyRate);
        Assert.NotNull(torch.Blink);
        var cards = CardCatalog.LoadEmbedded(Data);
        Assert.True(cards.Get("TORCHWOOD").HasActorArtOverride);
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_22").Status);
    }

    [Fact]
    public void Z13_SpikeReaction_IsDataOnly1800_AndBobsledHasNoSpikeOverride()
    {
        var z13 = Catalog.Get("Z_13");
        Assert.NotNull(z13.SpikeReaction);
        Assert.Equal(1800, z13.SpikeReaction!.Damage);
        Assert.True(z13.SpikeReaction.DestroysPlant);
        var zp = z13.FindComponent("zamboni")!;
        Assert.Equal(280, zp.GetInt("spikeDeathTicks", 0));
        Assert.Equal("tire_pop", zp.GetString("spikeDeathCue", ""));
        Assert.Equal("zamboni_tire", zp.GetString("spikeTireParticle", ""));
        Assert.Equal(29f, zp.GetFloat("spikeTireOffsetX", 0));
        Assert.Equal(114f, zp.GetFloat("spikeTireOffsetY", 0));
        Assert.Equal(4, zp.GetInt("spikeWheelieChance", 0));
        Assert.Equal(600f, zp.GetFloat("spikeWheelie2MaxX", 0));
        Assert.Equal("zamboni_explosion2", zp.GetString("spikeExplosion2Particle", ""));
        Assert.Equal("anim_wheelie1", zp.GetString("spikeWheelie1Animation", ""));
        Assert.Equal(12f, zp.GetFloat("spikeWheelie1RateFps", 0));
        Assert.Equal("anim_wheelie2", zp.GetString("spikeWheelie2Animation", ""));
        Assert.Equal(10f, zp.GetFloat("spikeWheelie2RateFps", 0));
        Assert.Equal("Zombie_zamboni_1", zp.GetString("spikeSmokeTrack", ""));
        Assert.Equal(35f, zp.GetFloat("spikeSmokeOffsetX", 0));
        Assert.Equal(85f, zp.GetFloat("spikeSmokeOffsetY", 0));
        // Source has no DAMAGE_SPIKE branch for ZOMBIE_BOBSLED: ordinary 20 damage hits the lead's
        // 300 HelmHealth; the 15th hit empties it and the existing DropHelm/BobsledCrash runs.
        Assert.Null(Catalog.Get("Z_14").SpikeReaction);
    }

    [Fact]
    public void Spikeweed_NeverAttacksWithoutTarget_ThenCountdown100_DamageAt75_ClipsAndRestartsAt101()
    {
        var host = new SpikeHost(0x3701u);
        var plant = SpawnPlant(host, "P_22", column: 1, row: 4);
        Assert.Equal(300, plant.Health);
        Assert.True(plant.HasComponent("spikeweed"));
        for (var i = 0; i < 4; i++) Step(host, plant);
        Assert.Equal(SpikeweedComponent.StateNotReady, plant.State);
        Assert.Equal(0, plant.SpikeweedAttackCount);
        Assert.Empty(host.SpikeweedAttackRequests);
        Assert.DoesNotContain("spikeweed_throw", host.Cues);
        host.HasTarget = true;
        Step(host, plant);
        Assert.Equal(SpikeweedComponent.StateAttacking, plant.State);
        Assert.Equal(100, plant.StateTimer);
        Assert.Equal(1, plant.SpikeweedAttackCount);
        Assert.Equal(0, plant.SpikeweedAttackTicks);
        Assert.False(plant.SpikeweedAttackClipDone);
        Assert.Contains("spikeweed_throw", host.Cues);
        Assert.Empty(host.SpikeweedAttackRequests);
        host.NextSpikeweedResult = new SpikeweedAttackResult(1, 0, false);
        for (var i = 0; i < 24; i++) Step(host, plant);
        Assert.Equal(76, plant.StateTimer);
        Assert.Empty(host.SpikeweedAttackRequests);
        Step(host, plant); // 25th update after StartAttack: countdown 75 -> DoRowAreaDamage(20,33)
        var spec = Assert.Single(host.SpikeweedAttackRequests);
        Assert.Equal(plant.Handle, spec.SourceHandle);
        Assert.Equal(4, spec.Row);
        Assert.Equal(plant.X + 20f, spec.AttackLeft);
        Assert.Equal(plant.X + 50f, spec.AttackRight);
        Assert.Equal(20, spec.Damage);
        Assert.Equal(DamageFlags.BypassShield | DamageFlags.Spike, spec.Flags);
        Assert.Equal((DamageFlags)33, spec.Flags);
        Assert.Equal(DamageRangeFlags.Ground, spec.RangeFlags);
        Assert.Equal("splat", spec.HitCue);
        Assert.Equal(1, plant.SpikeweedHitCount);
        // The 10-frame anim_attack at 18 fps completes at tick 56; then PlayIdleAnim(12..15).
        Assert.False(plant.SpikeweedAttackClipDone);
        for (var i = 25; i < 55; i++) Step(host, plant);
        Assert.False(plant.SpikeweedAttackClipDone);
        Step(host, plant); // 56th update after StartAttack
        Assert.True(plant.SpikeweedAttackClipDone);
        Assert.InRange(plant.SpikeweedIdleRateFps, 12f, 15f);
        Assert.Equal(1, host.SpikeweedAttackRequests.Count);
        for (var i = 56; i < 100; i++) Step(host, plant);
        Assert.Equal(SpikeweedComponent.StateNotReady, plant.State);
        Assert.Equal(0, plant.StateTimer);
        Assert.Equal(1, host.SpikeweedAttackRequests.Count); // source else-if: no re-attack at 0
        Step(host, plant); // next tick: target still there -> new attack
        Assert.Equal(SpikeweedComponent.StateAttacking, plant.State);
        Assert.Equal(100, plant.StateTimer);
        Assert.Equal(2, plant.SpikeweedAttackCount);
        Assert.Equal(0, plant.SpikeweedAttackTicks);
        Assert.False(plant.SpikeweedAttackClipDone);
        // When the target vanishes, the running 100-tick attack still completes (no target recheck).
        host.HasTarget = false;
        for (var i = 0; i < 25; i++) Step(host, plant);
        Assert.Equal(2, host.SpikeweedAttackRequests.Count);
    }

    [Fact]
    public void Spikeweed_IdleRateRoll_IsSharedRngOnce_AndVehicleResultSelfDestructsPlainSpike()
    {
        var host = new SpikeHost(0x3702u);
        host.HasTarget = true;
        var plant = SpawnPlant(host, "P_22", column: 2, row: 0);
        var oracle = host.Rng.Clone();
        var expectedRoll = 12f + (float)oracle.NextFloatRange(3f);
        Step(host, plant);
        Assert.Equal(SpikeweedComponent.StateAttacking, plant.State);
        host.NextSpikeweedResult = new SpikeweedAttackResult(1, 0, false);
        for (var i = 0; i < 56; i++) Step(host, plant);
        Assert.True(plant.SpikeweedAttackClipDone);
        Assert.Equal(expectedRoll, plant.SpikeweedIdleRateFps, 4);
        Assert.False(plant.RemoveRequested);
        Assert.Equal(1, plant.SpikeweedAttackCount);
        for (var i = 56; i < 100; i++) Step(host, plant);
        Assert.False(plant.RemoveRequested);
        // Keep the target so the next attack starts; at countdown 75 the vehicle result kills the plant.
        Step(host, plant);
        Assert.Equal(2, plant.SpikeweedAttackCount);
        Assert.Equal(100, plant.StateTimer);
        Assert.Equal(1, host.SpikeweedAttackRequests.Count);
        host.NextSpikeweedResult = new SpikeweedAttackResult(1, 1, true);
        for (var i = 0; i < 25; i++) Step(host, plant);
        Assert.True(plant.SpikeweedSelfDestructed);
        Assert.True(plant.RemoveRequested);
        Assert.False(plant.IsAlive);
        Assert.Equal(2, plant.SpikeweedHitCount);
        Assert.Equal(1, plant.SpikeweedVehicleHitCount);
        Assert.Equal(2, host.SpikeweedAttackRequests.Count);
    }

    [Fact]
    public void Zamboni_SpikeDeath_Wheelie2_WhenRollZeroAndXBelow600_280TicksThenExplosion2()
    {
        SpikeHost? chosen = null;
        ActorInstance? z = null;
        for (uint seed = 1; seed < 200 && chosen is null; seed++)
        {
            var host = new SpikeHost(seed);
            var candidate = SpawnZombie(host, "Z_13", 500f, 1, 33);
            var oracle = host.Rng.Clone();
            var roll = oracle.NextBelow(4);
            if (roll != 0) continue;
            chosen = host; z = candidate;
        }
        Assert.NotNull(chosen); // seeds include at least one Rand(4)==0 roll
        var h = chosen!;
        var zombie = z!;
        var y = zombie.Y;
        var damage = ActorSimulation.ApplyDamage(zombie, 1800, DamageKind.Normal, h, DamageFlags.BypassShield | DamageFlags.Spike);
        Assert.True(damage);
        Assert.Equal(0, zombie.Health);
        Assert.Equal(ActorPhase.Dying, zombie.Phase);
        Assert.False(zombie.IsAlive);
        Assert.True(zombie.ZamboniFlatTires);
        Assert.True(zombie.ZamboniSpikeDeathActive);
        Assert.Equal(2, zombie.ZamboniWheelieKind);
        Assert.Equal(280, zombie.ZamboniSpikeDeathTicks);
        Assert.Equal(0f, zombie.Speed);
        Assert.Equal(2, zombie.ZamboniDamageStage);
        var tire = Assert.Single(h.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_tire");
        Assert.Equal(500f + 29f, tire.X, 3);
        Assert.Equal(y + 114f, tire.Y, 3);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(zombie), tire.A);
        Assert.Contains("tire_pop", h.Cues);
        Assert.DoesNotContain(h.Events, e => e.Type == ActorEventType.Died);
        Assert.Empty(h.LootRequests);
        for (var i = 1; i <= 279; i++)
        {
            Step(h, zombie);
            Assert.True(zombie.ZamboniSpikeDeathActive, $"still dying at step {i}");
            Assert.False(zombie.RemoveRequested, $"not removed at step {i}");
            Assert.Equal(i, zombie.ZamboniSpikeDeathElapsed);
            Assert.Equal(280 - i, zombie.ZamboniSpikeDeathTicks);
        }
        Assert.DoesNotContain(h.Events, e => e.Type == ActorEventType.Particle && e.Text.StartsWith("zamboni_explosion"));
        Step(h, zombie);
        Assert.False(zombie.ZamboniSpikeDeathActive);
        Assert.True(zombie.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, zombie.Phase);
        Assert.True(zombie.ImmediateBodyRemoval);
        var boom = Assert.Single(h.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion2");
        Assert.Equal(500f + 80f, boom.X, 3);
        Assert.Equal(y + 60f, boom.Y, 3);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(zombie), boom.A);
        var died = Assert.Single(h.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == zombie.Handle);
        Assert.Equal(33, died.ActorHandle);
        Assert.Contains(h.LootRequests, l => l.Handle == zombie.Handle && l.Reason == ZombieLootReason.DieWithLoot);
        Assert.Equal(1, h.Cues.Count(c => c == "explosion"));
        Step(h, zombie); // no duplicate events after removal is requested
        Assert.Single(h.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == zombie.Handle);
    }

    [Fact]
    public void Zamboni_SpikeDeath_WithXAtLeast600_IsWheelie1_SmallDamageKeepsHealth_ThenExplosion1()
    {
        var host = new SpikeHost(0x3703u);
        var zombie = SpawnZombie(host, "Z_13", 700f, 0, 44);
        var y = zombie.Y;
        Assert.True(ActorSimulation.ApplyDamage(zombie, 20, DamageKind.Normal, host, DamageFlags.BypassShield | DamageFlags.Spike));
        Assert.Equal(1330, zombie.Health); // source subtracts the 20 body damage before ZamboniDeath
        Assert.False(zombie.IsAlive);
        Assert.Equal(ActorPhase.Dying, zombie.Phase);
        Assert.True(zombie.ZamboniFlatTires);
        Assert.Equal(1, zombie.ZamboniWheelieKind); // X>=600 forbids wheelie2 even when Rand(4)==0
        Assert.Equal(280, zombie.ZamboniSpikeDeathTicks);
        Assert.Equal(2, zombie.ZamboniDamageStage);
        var hp = zombie.Health;
        Step(host, zombie);
        Assert.Equal(279, zombie.ZamboniSpikeDeathTicks);
        Assert.Equal(1, zombie.ZamboniSpikeDeathElapsed);
        Assert.Equal(hp, zombie.Health); // no low-health bleed while dying (Tick no longer runs)
        for (var i = 2; i <= 280; i++) Step(host, zombie);
        Assert.False(zombie.ZamboniSpikeDeathActive);
        Assert.True(zombie.RemoveRequested);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion");
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion2");
        var boom = host.Events.Last(e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion");
        Assert.Equal(700f + 80f, boom.X, 3);
        Assert.Equal(y + 60f, boom.Y, 3);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(zombie), boom.A);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == 44);
    }

    [Fact]
    public void Zamboni_NonSpikeLethalDeath_StillImmediate_NoSpikeCountdown()
    {
        var host = new SpikeHost(0x3704u);
        var zombie = SpawnZombie(host, "Z_13", 500f, 0, 45);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 5000, DamageKind.Normal, host));
        Assert.True(zombie.RemoveRequested);
        Assert.False(zombie.ZamboniSpikeDeathActive);
        Assert.Equal(0, zombie.ZamboniWheelieKind);
        Assert.False(zombie.ZamboniFlatTires);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion");
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_tire");
        Assert.DoesNotContain("tire_pop", host.Cues);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == 45);
    }

    [Fact]
    public void Bobsled_SpikeHits_DamageHelmOnly_15HitsNeededToCrash_SledThenDropsRiders()
    {
        var host = new SpikeHost(0x3705u);
        var leader = SpawnZombie(host, "Z_14", 500f, 0, 46);
        Assert.Equal(300, leader.HelmetHealth);
        Assert.Equal(300, leader.Health);
        Assert.Equal(0, leader.BobsledSlot);
        for (var hit = 1; hit <= 14; hit++)
        {
            Assert.False(ActorSimulation.ApplyDamage(leader, 20, DamageKind.Normal, host, DamageFlags.BypassShield | DamageFlags.Spike));
            Assert.Equal(300 - hit * 20, leader.HelmetHealth);
            Assert.Equal(300, leader.Health); // helmet only; no body damage yet
            Step(host, leader);
            Assert.Equal((int)BobsledPhase.Sliding, leader.BobsledState);
            Assert.True(leader.BobsledOnSled);
        }
        Assert.False(ActorSimulation.ApplyDamage(leader, 20, DamageKind.Normal, host, DamageFlags.BypassShield | DamageFlags.Spike));
        Assert.Equal(0, leader.HelmetHealth);
        Assert.Equal(300, leader.Health);
        // No instant explosion on the 15th damage itself: the existing Tick CrashTeam check sees HelmHealth 0.
        Assert.Equal((int)BobsledPhase.Sliding, leader.BobsledState);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text.StartsWith("zamboni_explosion"));
        Step(host, leader);
        Assert.Equal((int)BobsledPhase.Crashing, leader.BobsledState);
        Assert.Equal(ActorPhase.SledCrashing, leader.Phase);
        Assert.False(leader.HasBodySpanOverride);
        Assert.Equal(0f, leader.Altitude);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text.StartsWith("zamboni_explosion"));
    }

    [Fact]
    public void Spikerock_AttacksAtCountdown70And32_AndVehicleHitCosts50WithoutRestartingActiveAttack()
    {
        var host = new SpikeHost(0x464701u) { HasTarget = true, NextSpikeweedResult = new SpikeweedAttackResult(1, 1, true) };
        var rock = SpawnPlant(host, "P_47", column: 1, row: 4);
        Assert.Equal(450, rock.Health);
        Step(host, rock); // StartAttack: countdown100, request not yet
        Assert.Equal(SpikeweedComponent.StateAttacking, rock.State);
        Assert.Empty(host.SpikeweedAttackRequests);
        for (var i = 0; i < 30; i++) Step(host, rock); // countdown70 => first hit
        Assert.Single(host.SpikeweedAttackRequests);
        Assert.Equal(400, rock.Health); // vehicle hit: SpikeRockTakeDamage -50
        // R151 F-02: source SpikeweedAttack is gated by state != ATTACKING. The vehicle hit
        // happens inside ATTACKING at countdown70, so no new countdown100/attack count/cue.
        Assert.Equal(1, rock.SpikeweedAttackCount);
        Assert.Equal(70, rock.StateTimer);
        Assert.Equal(SpikeweedComponent.StateAttacking, rock.State);
        host.NextSpikeweedResult = new SpikeweedAttackResult(1, 0, false);
        for (var i = 0; i < 38; i++) Step(host, rock); // 70 -> 32 remains the same attack: second hit
        Assert.Equal(2, host.SpikeweedAttackRequests.Count);
        Assert.Equal(32, rock.StateTimer);
        Assert.Equal(400, rock.Health); // ordinary zombie hits do not self-damage
        Assert.Equal(1, rock.SpikeweedAttackCount);
    }

    private sealed class SpikeHost : NullActorHost, IActorHost
    {
        public bool HasTarget;
        public SpikeHost(uint seed) : base(seed) { }
        // No ice trail in the headless host: the Bobsled ice-end damage must not eat into helm assertions.
        public override float IceMinXAtRow(int row) => 0f;
        public override bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
            DamageRangeFlags rangeFlags, out ActorTarget target)
        {
            if (!HasTarget)
            {
                target = default;
                return false;
            }
            var def = Catalog.Get("Z_01");
            target = new ActorTarget(999, def.Key, actor.X - 20f, actor.Y, actor.Row, 200, def, true, false);
            return true;
        }
    }
}
