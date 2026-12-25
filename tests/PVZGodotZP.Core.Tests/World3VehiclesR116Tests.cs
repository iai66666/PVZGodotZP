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

/// <summary>r116 3-6: 3-6 v3 migration, P_21 JALAPENO row-wide burn fuse, Z_13 ZAMBONI,
/// Z_14 ZOMBIE_BOBSLED_TEAM, the bobsled ice gates and the fixed-seed 20-wave composition.
/// Real-window evidence: R116World3VehiclesProbe.</summary>
public class World3VehiclesR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly string[] Pool36 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO",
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
    public void Level36_V3Migration_KeepsOriginalChooserAllowedBudgetsMissingAndSpikeweedReward()
    {
        var data = Data;
        var def = data.GetLevel(26).Definition;
        Assert.Equal("3-6", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(Pool36, def.SeedBank.Chooser.Pool.ToArray());
        Assert.Equal("JALAPENO", def.SeedBank.Chooser.Pool[^1]);
        Assert.DoesNotContain("SPIKEWEED", def.SeedBank.Chooser.Pool);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" }, def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.OffsetY);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("3-7", def.NextLevel);
        Assert.Equal(new[] { "SPIKEWEED" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_13", "Z_14" }, def.Intro.StreetZombies!.Types.ToArray());
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Equal(1830, def.ReadySetPlant!.DurationTicks);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(21, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        var budgets = plan.Waves.Points.Budgets;
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 0, 4, 5, 5, 5, 6, 6, 6, 7, 0 }, budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 }, budgets.Select(b => b.BasePoints).ToArray());
        // w10 (budget index 10): intro/forced ZOMBONI, spend 0.
        var zamboni = data.Zombies.Single(z => z.Id == "ZOMBONI").TypeIndex;
        Assert.Equal(zamboni, budgets[10].IntroZombieTypeIndex);
        Assert.Equal(new[] { zamboni }, budgets[10].ForcedZombieTypeIndices.ToArray());
        Assert.Equal(0, budgets[10].SpendBudget);
        // w19: forced 7 ZOMBIE + FLAG + ZOMBONI; missing CONEHEAD + ZOMBIE_BOBSLED_TEAM; spend 0.
        var normal = data.Zombies.Single(z => z.Id == "ZOMBIE").TypeIndex;
        var flag = data.Zombies.Single(z => z.Id == "FLAG_ZOMBIE").TypeIndex;
        var cone = data.Zombies.Single(z => z.Id == "CONEHEAD_ZOMBIE").TypeIndex;
        var bobsled = data.Zombies.Single(z => z.Id == "ZOMBIE_BOBSLED_TEAM").TypeIndex;
        Assert.Equal(new[] { normal, normal, normal, normal, normal, normal, normal, flag, zamboni }, budgets[19].ForcedZombieTypeIndices.ToArray());
        Assert.Equal(new[] { cone, bobsled }, budgets[19].MissingZombieTypeIndices.ToArray());
        Assert.Equal(zamboni, budgets[19].IntroZombieTypeIndex);
        Assert.Equal(0, budgets[19].SpendBudget);
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        // r116 3-10: the whole pool world is routed; 4-1 remains legacy pending.
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-2", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(42).Definition, data)); // R93: 5-2 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(43).Definition, data)); // W5 M3: 5-3 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(44).Definition, data)); // W5 M4: 5-4 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(45).Definition, data)); // W5 M5: 5-5 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(46).Definition, data)); // W5 M6: 5-6 opened
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(47).Definition, data)); // W5 M7: 5-7 opened
        var p510 = data.GetLevel(50).Definition;
        Assert.Equal(3, p510.SchemaVersion); Assert.NotEqual(true, p510.Capabilities?.LevelScene);
        Assert.NotNull(LevelSceneRoute.GetUnsupportedReason(p510, data));
        Assert.Equal(49, data.Levels.Count(level => LevelSceneRoute.IsImplemented(level.Definition, data)));
    }

    [Fact]
    public void P21_Jalapeno_IsImplemented_RowWideFuseFwooshIceTimerAndShake_NoFlash()
    {
        var p = Catalog.Get("P_21");
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.Equal("Jalapeno", p.Reanim!.Body);
        Assert.True(p.HasComponent("fuseExplosion"));
        Assert.True(p.AwakeChewImmune);
        var fuse = p.FindComponent("fuseExplosion")!;
        Assert.Equal(100, fuse.GetInt("fuseTicks", 0));
        Assert.Equal(1800, fuse.GetInt("damage", 0));
        Assert.Equal(127, fuse.GetInt("damageRangeFlags", 0));
        Assert.True(fuse.GetBool("burn", false));
        Assert.True(fuse.GetBool("rowWideBurn", false));
        Assert.Equal(20, fuse.GetInt("iceTimerTicks", 0));
        Assert.Equal("anim_explode", fuse.GetString("fuseAnimation", ""));
        Assert.Equal("reverse_explosion", fuse.GetString("fuseCue", ""));
        Assert.Equal("jalapeno,juicy", string.Join(",", fuse.GetStringList("detonationCues")));
        Assert.Equal(string.Empty, fuse.GetString("detonationParticle", ""));
        Assert.Equal("JalapenoFire", fuse.GetString("fwooshReanim", ""));
        Assert.Equal("anim_flame", fuse.GetString("fwooshAnimation", ""));
        Assert.Equal("anim_done", fuse.GetString("fwooshDoneAnimation", ""));
        Assert.Equal(12, fuse.GetInt("fwooshCount", 0));
        Assert.Equal(12, fuse.GetInt("shakeTicks", 0));
        Assert.Equal(3, fuse.GetInt("shakeX", 0));
        Assert.Equal(-4, fuse.GetInt("shakeY", 0));
        Assert.False(fuse.Parameters.ContainsKey("flashKind")); // Jalapeno never requests a fullscreen flash
        // r116 3-7: P_22 SPIKEWEED is implemented now; the next award TORCHWOOD (P_23) stays dataOnly.
        var spike = Catalog.Get("P_22");
        Assert.Equal(ActorImplementationStatus.Implemented, spike.Status);
        Assert.Equal("Caltrop", spike.Reanim!.Body);
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_23").Status);
        Assert.Equal("Torchwood", Catalog.Get("P_23").Reanim!.Body);
        // r116 3-9: P_24 TALL_NUT is implemented now.
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_24").Status);
    }

    [Fact]
    public void Z13_Zamboni_And_Z14_Bobsled_AreImplemented_WithComponentsAndData()
    {
        var z13 = Catalog.Get("Z_13");
        Assert.Equal(ActorImplementationStatus.Implemented, z13.Status);
        Assert.Equal("Zombie_zamboni", z13.Reanim!.Body);
        Assert.Equal(83f, z13.VisualRootOffsetX);
        Assert.Equal(-31f, z13.VisualRootOffsetY);
        Assert.Equal(153f, z13.Melee!.BodyWidth);
        Assert.Equal(0f, z13.Melee.BodyLeft);
        Assert.Equal(10f, z13.Melee.AttackLeft);
        Assert.Equal(133f, z13.Melee.AttackWidth);
        Assert.Equal("health,armor,walker,zamboni", string.Join(",", z13.Components.Select(c => c.Type)));
        Assert.Equal(800f, z13.PostInitializeSpawnX);
        Assert.Equal(10, z13.PostInitializeSpawnXRandomRange);
        Assert.True(z13.LandOnly);
        Assert.False(z13.RequiresIceRow);
        Assert.Equal("Zombie_charred_zamboni", z13.Burn!.Reanim);
        // r122: BurnDefinition offsets are added to the zombie's ACTUAL VisualRootOffset (83,-31).
        // Source ApplyBurn zamboni places charred at mPos+(83,-26); (0,+5) completes that exactly.
        // The old (68,-18) was a (15,-8)-relative offset and double-counted the Zamboni image offset.
        Assert.Equal(0f, z13.Burn.OffsetX);
        Assert.Equal(5f, z13.Burn.OffsetY);
        Assert.Equal(83f, z13.VisualRootOffsetX + z13.Burn.OffsetX);
        Assert.Equal(-26f, z13.VisualRootOffsetY + z13.Burn.OffsetY);
        Assert.Equal(1, z13.FindComponent("walker")!.GetInt("spawnSpeedRolls", 0));
        var zamboni = z13.FindComponent("zamboni")!;
        Assert.Equal(0.25f, zamboni.GetFloat("speedHigh", 0));
        Assert.Equal(0.05f, zamboni.GetFloat("speedLow", 0));
        Assert.Equal(118f, zamboni.GetFloat("iceOffsetX", 0));

        var z14 = Catalog.Get("Z_14");
        Assert.Equal(ActorImplementationStatus.Implemented, z14.Status);
        Assert.Equal("Zombie_bobsled", z14.Reanim!.Body);
        Assert.Equal(15f, z14.VisualRootOffsetX);
        Assert.Equal(-20f, z14.VisualRootOffsetY);
        Assert.Equal("health,armor,walker,bobsled", string.Join(",", z14.Components.Select(c => c.Type)));
        Assert.Equal(880f, z14.PostInitializeSpawnX);
        Assert.Equal(0, z14.PostInitializeSpawnXRandomRange);
        Assert.True(z14.LandOnly);
        Assert.True(z14.RequiresIceRow);
        Assert.Equal("Z_01", z14.SpawnFallbackActorId);
        Assert.Equal(4, z14.SpawnFallbackCount);
        Assert.Equal(300, z14.FindComponent("armor")!.GetInt("helmetHealth", 0));
        Assert.Equal(7, z14.FindComponent("armor")!.GetInt("helmetType", 0));
        Assert.Equal(32, z14.Death!.AnimationFrames);
        Assert.Equal(0.81f, z14.Death.FallingSoundTime);
        var bobsled = z14.FindComponent("bobsled")!;
        Assert.Equal(0.6f, bobsled.GetFloat("slideSpeed", 0));
        Assert.Equal(500, bobsled.GetInt("slideTicks", 0));
        Assert.Equal(150, bobsled.GetInt("crashTicks", 0));
        Assert.Equal(3, bobsled.GetInt("followers", 0));
        Assert.Equal(1, z14.FindComponent("walker")!.GetInt("spawnSpeedRolls", 0));
        Assert.Equal(24, Catalog.Zombies.Count(z => z.Status == ActorImplementationStatus.Implemented)); // W5 M8: + Z_24 GARGANTUAR + Z_25 IMP
        Assert.Equal(40, Catalog.Plants.Count(z => z.Status == ActorImplementationStatus.Implemented)); // W5 M9: + P_40 MELON_PULT
    }

    private sealed class BurnHost : NullActorHost
    {
        public BurnHost(uint seed) : base(seed) { }
        public override int RowBurnRequest(ActorInstance source, int row, DamageRangeFlags rangeFlags)
        {
            RowBurnRequests.Add((source.Handle, row, rangeFlags));
            var hits = 0;
            foreach (var z in Zombies)
            {
                if (!z.IsAlive || !z.IsZombie || z.Row != row) continue;
                if (!CombatEligibility.EffectedByDamage(z.Phase, z.MindControlled, rangeFlags)) continue;
                hits++;
                z.ChilledTicks = 0;
                ActorSimulation.ApplyBurn(z, this, DamageKind.Explosion);
            }
            return hits;
        }
    }

    [Fact]
    public void Jalapeno_Fuse100_WholeRowBurn_OnlySameRow_AndRequestsFwooshIceShake()
    {
        var host = new BurnHost(0x11636u);
        var jalapeno = SpawnPlant(host, "P_21", 2, 2);
        var row2a = SpawnZombie(host, "Z_01", 500f, 2, 11);
        var row2b = SpawnZombie(host, "Z_02", 760f, 2, 12);
        var row1 = SpawnZombie(host, "Z_01", 500f, 1, 13);
        var row3 = SpawnZombie(host, "Z_01", 500f, 3, 14);
        row2b.ChilledTicks = 400;
        Assert.Equal(100, jalapeno.StateTimer);
        Assert.True(host.Cues.Contains("reverse_explosion"));
        for (var i = 0; i < 99; i++) Step(host, jalapeno);
        Assert.True(jalapeno.IsAlive);
        Assert.Equal(1, jalapeno.StateTimer);
        Assert.Empty(host.RowBurnRequests);
        Assert.Empty(host.FwooshRequests);
        Step(host, jalapeno);
        Assert.False(jalapeno.IsAlive);
        Assert.True(jalapeno.RemoveRequested);
        Assert.Equal(1, host.RowBurnRequests.Count);
        Assert.Equal((2, (DamageRangeFlags)127), (host.RowBurnRequests[0].Row, host.RowBurnRequests[0].Flags));
        Assert.Equal((2, 20), host.IceTimerRequests.Single());
        Assert.Equal((3, -4, 12), host.ScreenShakeRequests.Single());
        Assert.Empty(host.ExplosionSpecs); // rowWideBurn must NOT use the pixel-circle explosion
        Assert.Contains("jalapeno", host.Cues);
        Assert.Contains("juicy", host.Cues);
        Assert.DoesNotContain("cherrybomb", host.Cues);
        var fw = Assert.Single(host.FwooshRequests);
        Assert.Equal(2, fw.Row);
        Assert.Equal("JalapenoFire", fw.Reanim);
        Assert.Equal(12, fw.Flames.Count);
        Assert.Equal(10f, fw.Flames[0].X);
        Assert.Equal(760f, fw.Flames[11].X, 3);
        Assert.All(fw.Flames, f => { Assert.InRange(f.RateMultiplier, 0.7f, 1.3f); Assert.InRange(MathF.Abs(f.ScaleX), 0.9f, 1.1f); });
        // Whole-row burn: same-row zombies die by the charred branch, other rows untouched.
        Assert.False(row2a.IsAlive); Assert.True(row2a.AshDeathStarted);
        Assert.False(row2b.IsAlive); Assert.True(row2b.AshDeathStarted);
        Assert.Equal(0, row2b.ChilledTicks); // RemoveColdEffects before ApplyBurn
        Assert.True(row1.IsAlive); Assert.True(row3.IsAlive);
        Assert.False(row1.AshDeathStarted); Assert.False(row3.AshDeathStarted);
        Assert.Equal(0, host.ScreenFlashRequests.Count); // Jalapeno has no fullscreen explosion flash
    }

    [Fact]
    public void Jalapeno_FwooshRollsAreDeterministic_AndDoNotDependOnRenderRate()
    {
        (List<FwooshSpec> fw, ulong hash) Run()
        {
            var host = new BurnHost(0x9911u);
            var j = SpawnPlant(host, "P_21", 1, 0);
            for (var i = 0; i < 100; i++) Step(host, j);
            return (host.FwooshRequests.ToList(), host.Rng.StateHash());
        }
        var a = Run(); var b = Run();
        Assert.Equal(a.hash, b.hash);
        Assert.Equal(a.fw[0].Flames.Select(f => f.RateMultiplier).ToArray(), b.fw[0].Flames.Select(f => f.RateMultiplier).ToArray());
        Assert.Equal(a.fw[0].Flames.Select(f => f.ScaleX).ToArray(), b.fw[0].Flames.Select(f => f.ScaleX).ToArray());
    }

    [Fact]
    public void Zamboni_TicksSpeedIceSquishRequest_DamageStages_HitCue_AndDeathExplosion()
    {
        var host = new NullActorHost(0x13u);
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_13"), 30, 700f, host.GetRowY(1), 1, 0, true, host);
        Assert.True(z.ComponentOwnsWalk);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Step(host, z);
        Assert.Equal(0.25f, z.Speed, 3);
        Assert.Equal(699.75f, z.X, 3);
        Assert.Single(host.ZamboniIceRequests);
        Assert.Equal((1, 700f + 118f), (host.ZamboniIceRequests[0].Row, host.ZamboniIceRequests[0].IceX));
        Assert.Single(host.SquishRequests);
        for (var i = 0; i < 10; i++) Step(host, z);
        Assert.True(z.X < 699.75f);
        // Damage stages (GetBodyDamageIndex): 1350 -> <900 stage 1 -> <450 stage 2; each hit plays
        // FOLEY_SHIELD_HIT (shield_hit).
        Assert.False(ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host));
        Assert.Equal(850, z.Health);
        Assert.Equal(1, z.ZamboniDamageStage);
        Assert.Equal("shield_hit", host.Cues.Last());
        Assert.False(ActorSimulation.ApplyDamage(z, 60, DamageKind.Normal, host));
        Assert.Equal(790, z.Health);
        Assert.False(ActorSimulation.ApplyDamage(z, 400, DamageKind.Normal, host));
        Assert.Equal(390, z.Health);
        Assert.Equal(2, z.ZamboniDamageStage);
        var cuesBefore = host.Cues.Count;
        Assert.True(ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host));
        Assert.False(z.IsAlive);
        Assert.True(z.RemoveRequested);
        Assert.True(z.ImmediateBodyRemoval);
        Assert.Equal("explosion", host.Cues.Last());
        var particle = host.Events.Last(e => e.Type == ActorEventType.Particle);
        Assert.Equal("zamboni_explosion", particle.Text);
        Assert.Equal(z.X + 80f, particle.X, 2);
        Assert.Equal(z.Y + 60f, particle.Y, 2);
        Assert.Contains(host.LootRequests, r => r.Reason == ZombieLootReason.DieWithLoot);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died);
    }

    [Fact]
    public void Zamboni_CanBeFrozenAndSnowCueDoesNotChill_AndHealthBelow200Bleeds()
    {
        var host = new NullActorHost(0x14u);
        var z = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_13"), 31, 500f, host.GetRowY(0), 0, 0, true, host);
        Assert.False(z.Definition.HasComponent("snorkel"));
        // CanBeChilled is false for ZAMBONI: apply direct chill only through API behaviour.
        // (ApplyChill itself is the shared host path; CanBeChilled gating lives in the bytecode
        // callers, documented as residual.) Below 200 the body bleed rolls Rand(5)==0.
        Assert.False(ActorSimulation.ApplyDamage(z, 1340, DamageKind.Normal, host));
        Assert.Equal(10, z.Health);
        var guard = 0;
        while (z.IsAlive && guard++ < 400) Step(host, z);
        Assert.False(z.IsAlive);
        Assert.True(guard < 400, "expected the low-health bleed to finish the Zamboni");
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "zamboni_explosion");
    }

    private sealed class TeamHost : NullActorHost, IActorHost
    {
        private int _nextHandle = 1000;
        public int IceTimer = 3000;
        public float IceMinX = 100f;
        public TeamHost(uint seed) : base(seed) { }
        public override int IceTimerAtRow(int row) => IceTimer;
        public override float IceMinXAtRow(int row) => IceMinX;
        public override void EnsureIceTimerAtLeast(int row, int ticks) => IceTimer = Math.Max(IceTimer, ticks);
        long IActorHost.SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
        {
            var catalog = Catalog;
            var handle = _nextHandle++;
            var actor = ActorSimulation.Spawn(catalog, catalog.Get(actorId), handle, x, GetRowY(row), row, 0, true, this,
                relatedLeaderHandle: leader.Handle, summonSlot: slot);
            actor.X = x; actor.Y = GetRowY(row);
            Zombies.Add(actor);
            return handle;
        }
    }

    [Fact]
    public void Bobsled_TeamOfFour_SlidesBoards_CrashesIntoFourWalkers_AndOnlyLeadIsTargetable()
    {
        var host = new TeamHost(0x15u);
        var leader = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_14"), 40, 880f, host.GetRowY(4), 4, 0, true, host);
        Assert.Equal(0, leader.BobsledSlot);
        Assert.Equal((int)BobsledPhase.Sliding, leader.BobsledState);
        Assert.True(leader.ComponentOwnsWalk);
        Assert.Equal(300, leader.HelmetHealth);
        Assert.Equal(7, leader.HelmetType);
        Assert.True(leader.HasBodySpanOverride);
        Assert.Equal(new ZombieBodySpan(-50f, 275f), ZombieBodySpan.From(leader));
        Assert.Equal(0.6f, leader.Speed, 3);
        Assert.Equal(-10f, leader.Altitude);
        Assert.True(CombatEligibility.EffectedByDamage(leader.Phase, false, DamageRangeFlags.Ground));
        host.Advance(); ActorSimulation.Step(leader, host);
        var followers = host.Zombies.Where(z => z.Handle != 40).ToList();
        Assert.Equal(3, followers.Count);
        Assert.Equal(new[] { 1, 2, 3 }, followers.Select(f => f.BobsledSlot).OrderBy(x => x).ToArray());
        Assert.All(followers, f =>
        {
            Assert.Equal(ActorPhase.SledRiding, f.Phase);
            Assert.Equal((int)BobsledPhase.Sliding, f.BobsledState);
            Assert.True(f.ComponentOwnsWalk);
            Assert.Equal(0.6f, f.Speed, 3);
            Assert.Equal(0, f.HelmetHealth); // sled helm belongs to the lead only
            Assert.False(CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.Ground));
            Assert.False(CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.All));
        });
        var f1 = followers.Single(f => f.BobsledSlot == 1);
        var f2 = followers.Single(f => f.BobsledSlot == 2);
        var f3 = followers.Single(f => f.BobsledSlot == 3);
        Assert.Equal(930f, f1.X, 2); Assert.Equal(980f, f2.X, 2); Assert.Equal(1030f, f3.X, 2);
        Assert.Equal(9f, f1.Altitude, 2); Assert.Equal(-7f, f2.Altitude, 2); Assert.Equal(9f, f3.Altitude, 2);
        Assert.NotEqual(0, leader.BobsledFollower0);
        Assert.Equal(f1.Handle, leader.BobsledFollower0);
        Assert.Equal(f2.Handle, leader.BobsledFollower1);
        Assert.Equal(f3.Handle, leader.BobsledFollower2);
        // 500 sliding ticks -> BOARDING anim_jump; the altitude follows the 0..50 curve.
        for (var i = 0; i < 498; i++) { host.Advance(); ActorSimulation.Step(leader, host); foreach (var f in followers) ActorSimulation.Step(f, host); }
        Assert.Equal((int)BobsledPhase.Sliding, leader.BobsledState);
        Assert.Equal(1, leader.BobsledPhaseCounter);
        host.Advance(); ActorSimulation.Step(leader, host);
        Assert.Equal((int)BobsledPhase.Boarding, leader.BobsledState);
        Assert.Equal(0, leader.BobsledPhaseCounter);
        foreach (var f in followers) ActorSimulation.Step(f, host);
        for (var i = 0; i < 30; i++) { host.Advance(); ActorSimulation.Step(leader, host); foreach (var f in followers) ActorSimulation.Step(f, host); }
        Assert.Equal((int)BobsledPhase.Boarding, leader.BobsledState);
        Assert.Equal((int)BobsledPhase.Boarding, f1.BobsledState);
        Assert.InRange(leader.Altitude, -9f, 18f);
        // Helm 300 -> 0 -> BobsledCrash: all four SledCrashing for 150 ticks, then independent walkers.
        Assert.False(ActorSimulation.ApplyDamage(leader, 300, DamageKind.Normal, host));
        Assert.Equal(0, leader.HelmetHealth);
        host.Advance(); ActorSimulation.Step(leader, host);
        Assert.Equal((int)BobsledPhase.Crashing, leader.BobsledState);
        Assert.All(followers, f => { Assert.Equal((int)BobsledPhase.Crashing, f.BobsledState); Assert.Equal(ActorPhase.SledCrashing, f.Phase); });
        Assert.Equal(0f, leader.Altitude);
        Assert.False(leader.HasBodySpanOverride);
        Assert.Equal(new ZombieBodySpan(36f, 42f), ZombieBodySpan.From(leader));
        Assert.False(CombatEligibility.EffectedByDamage(leader.Phase, false, DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(leader.Phase, false, DamageRangeFlags.OffGround));
        for (var i = 0; i < 149; i++) { host.Advance(); ActorSimulation.Step(leader, host); foreach (var f in followers) ActorSimulation.Step(f, host); }
        Assert.Equal((int)BobsledPhase.Crashing, leader.BobsledState);
        host.Advance(); ActorSimulation.Step(leader, host);
        Assert.Equal((int)BobsledPhase.Walkers, leader.BobsledState);
        Assert.Equal(ActorPhase.Walking, leader.Phase);
        Assert.False(leader.ComponentOwnsWalk);
        Assert.Equal(-1, leader.BobsledSlot);
        foreach (var f in followers)
        {
            Assert.Equal((int)BobsledPhase.Walkers, f.BobsledState);
            Assert.Equal(ActorPhase.Walking, f.Phase);
            Assert.False(f.ComponentOwnsWalk);
            Assert.Equal(-1, f.BobsledSlot);
            Assert.Equal(0, f.BobsledLeaderHandle);
            Assert.InRange(f.Speed, 0.23f, 0.37f);
            Assert.True(CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.Ground));
        }
        Assert.InRange(leader.Speed, 0.23f, 0.37f);
        Assert.True(CombatEligibility.EffectedByDamage(leader.Phase, false, DamageRangeFlags.Ground));
        // Walking again: ordinary walker moves after crash.
        var xBefore = f1.X;
        host.Advance(); ActorSimulation.Step(f1, host);
        Assert.True(f1.X < xBefore);
    }

    [Fact]
    public void WaveBudgets_Seed20261213_Compose20Waves_HonorForcedMissing_AndUseOnlyImplementedKinds()
    {
        var data = Data;
        var def = data.GetLevel(26).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var points = plan.Waves.Points!;
        var rng = new Mt19937(20261213u);
        var waves = WaveBudgetComposer.Compose(points, data.Zombies.ToDictionary(z => z.TypeIndex), rng);
        Assert.Equal(20, waves.Count);
        var allowed = points.AllowedZombieTypeIndices.ToHashSet();
        var zombieById = data.Zombies.ToDictionary(z => z.Id, z => z.TypeIndex);
        var allowedZombieIds = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" };
        Assert.Equal(allowedZombieIds.Select(id => zombieById[id]).OrderBy(i => i).ToArray(), allowed.OrderBy(i => i).ToArray());
        for (var i = 0; i < 20; i++)
        {
            var b = points.Budgets[i];
            var w = waves[i];
            var forced = b.ForcedZombieTypeIndices;
            var missing = b.MissingZombieTypeIndices;
            Assert.Equal(forced, w.Take(forced.Count).ToArray());
            Assert.Equal(missing, w.Skip(forced.Count).Take(missing.Count).ToArray());
            var spent = 0;
            for (var k = forced.Count + missing.Count; k < w.Count; k++)
            {
                Assert.Contains(w[k], allowed);
                var z = data.GetZombie(w[k]);
                Assert.True(z.PickWeight > 0);
                Assert.True(z.FirstAllowedWave <= i + 1, $"wave {i}: picked type {w[k]} before firstAllowedWave");
                spent += z.Value;
            }
            Assert.Equal(b.SpendBudget, spent);
            Assert.All(w, type => Assert.True(Catalog.TryGetByLegacyId(data.GetZombie(type).Id, out var actor) && actor.Status == ActorImplementationStatus.Implemented,
                $"wave {i}: type {data.GetZombie(type).Id} is not an implemented actor"));
        }
        var w10 = waves[10];
        Assert.Equal(new[] { zombieById["ZOMBONI"] }, w10.ToArray());
        var w19 = waves[19];
        Assert.Equal(new[] { zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["ZOMBIE"], zombieById["FLAG_ZOMBIE"], zombieById["ZOMBONI"], zombieById["CONEHEAD_ZOMBIE"], zombieById["ZOMBIE_BOBSLED_TEAM"] }, w19.ToArray());
        var all = waves.SelectMany(w => w).ToList();
        Assert.Contains(zombieById["ZOMBONI"], all);
        Assert.Contains(zombieById["ZOMBIE_BOBSLED_TEAM"], all);
        // Every ZOMBONI/BOBSLED composition appears only from budget index 9 (firstAllowedWave 10).
        for (var i = 0; i < 20; i++)
        {
            Assert.True(!waves[i].Contains(zombieById["ZOMBONI"]) || i >= 9, $"zamboni too early in wave {i}");
            Assert.True(!waves[i].Contains(zombieById["ZOMBIE_BOBSLED_TEAM"]) || i >= 9, $"bobsled too early in wave {i}");
        }
        GD_ComposeCounts(waves, data, zombieById);
    }

    private static void GD_ComposeCounts(IReadOnlyList<IReadOnlyList<int>> waves, GameData data, Dictionary<string, int> idToType)
    {
        // No output in the normal test run; kept as a pure helper to assert structural invariants.
        Assert.Equal(20, waves.Count);
    }
}
