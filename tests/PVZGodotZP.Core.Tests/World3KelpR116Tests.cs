using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 4 (3-4): P_20 TANGLE_KELP one-shot aquatic grabber, target
/// eligibility boundaries, DragUnder/DieWithLoot timeline and the 3-4 v3 data (no reward).
/// Real-window chooser/planting/grab/vault/waves/completion evidence is R116World3KelpProbe.</summary>
public class World3KelpR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly DamageRangeFlags KelpFlags = DamageRangeFlags.Ground | DamageRangeFlags.Submerged;

    private static NullActorHost PoolHost(uint seed = 0x34u) => new(seed) { Terrain = TerrainKind.Pool };

    private static ActorInstance SpawnPlant(IActorHost host, string id, int column, int row, long handle = 100)
    {
        var catalog = Catalog;
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle,
            BoardGeometry.GridToPixelX(column), BoardGeometry.GridToPixelY(column, row, TerrainKind.Pool),
            row, column, true, host);
    }

    private static ActorInstance SpawnZombie(NullActorHost host, string id, float x, int row, long handle = 200,
        bool addToBoard = true)
    {
        var z = SpawnZombieOn(host, id, x, row, handle);
        if (addToBoard) host.Zombies.Add(z);
        return z;
    }

    private static ActorInstance SpawnZombieOn(IActorHost host, string id, float x, int row, long handle)
    {
        var catalog = Catalog;
        var zombie = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        // r118 A-02: ordinary pool-capable zombies keep mInPool; tests that need the
        // post-CheckForPool state at spawn set the stored flag exactly as a live walker does.
        if (zombie.Definition.CanGoInPool && host.IsWaterRow(row) &&
            TangleKelpTargetRules.IsPoolSquareForCheck(zombie, host))
            zombie.InPool = true;
        return zombie;
    }

    private static ActorInstance? Find(ActorInstance plant, NullActorHost host) =>
        TangleKelpTargetRules.FindTarget(plant, host.ZombieInstances, host, KelpFlags, 0f, 80f);

    private static void Tick(NullActorHost host, params ActorInstance[] actors)
    {
        host.Advance();
        foreach (var actor in actors)
            ActorSimulation.Step(actor, host);
    }

    private static List<ActorEvent> Particles(NullActorHost host) =>
        host.Events.Where(e => e.Type == ActorEventType.Particle).ToList();

    // ------------------------------------------------------------------ data / 3-4 v3

    [Fact]
    public void P20_IsImplemented_TangleKelpData_ReanimBlinkPlacementAndComponent()
    {
        var p = Catalog.Get("P_20");
        Assert.Equal("TANGLE_KELP", p.LegacyId);
        Assert.Equal(19, p.LegacyIndex);
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.Equal("Tanglekelp", p.Reanim!.Body);
        Assert.Equal("anim_idle", p.Reanim.BodyIdle);
        Assert.Equal(24f, p.PlantDrawHeightOffset);
        // Plant::DrawShadow 3812 returns early for SEED_TANGLEKELP: no shadow data.
        Assert.Null(p.Shadow);
        Assert.True(p.Placement?.RequiresWater == true);
        Assert.False(p.Placement?.IsAquaticBase == true);
        Assert.Equal(2, p.Components.Count);
        Assert.Contains(p.Components, c => c.Type == "health");
        var k = Assert.Single(p.Components, c => c.Type == "tangleKelp");
        Assert.Equal(100, k.GetInt("grabTicks", -1));
        Assert.Equal(50, k.GetInt("dragUnderAtTimer", -1));
        Assert.Equal(20, k.GetInt("splashAtTimer", -1));
        Assert.Equal(80, k.GetInt("plantWidth", -1));
        Assert.Equal(0, k.GetInt("attackOffsetX", -1));
        Assert.Equal(5, k.GetInt("damageRangeFlags", -1)); // Ground|Submerged
        Assert.Equal("floop", k.GetString("grabCue", ""));
        Assert.Equal("plant_water", k.GetString("splashCue", ""));
        Assert.Equal("zombie_entering_water", k.GetString("deathCue", ""));
        Assert.Equal("anim_grab", k.GetString("grabAnimation", ""));
        Assert.Equal(24f, k.GetFloat("grabRateFps", 0f));
        Assert.Equal(5, k.GetInt("grabFrames", -1));
        Assert.Equal(-13f, k.GetFloat("grabOffsetX", 0f));
        Assert.Equal(15f, k.GetFloat("grabOffsetY", 0f));
        Assert.Equal(-43f, k.GetFloat("snorkelGrabOffsetX", 0f));
        Assert.Equal(55f, k.GetFloat("snorkelGrabOffsetY", 0f));
        Assert.Equal("pool_splash", k.GetString("splashParticle", ""));
        Assert.Equal("planting_pool", k.GetString("plantingParticle", ""));
        Assert.NotNull(p.BodyRate);
        Assert.Equal(10f, p.BodyRate!.InitialMinFps);
        Assert.Equal(15f, p.BodyRate.InitialMaxFps);
        var blink = p.Blink!;
        var clip = Assert.Single(blink.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(3, clip.Frames);
        Assert.Equal(1, clip.Weight);
        Assert.Equal(0, blink.ClipRoll);
        Assert.Equal("body", blink.AttachTo);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal("anim_eye", blink.HideTrackPrefix);
        Assert.Equal(49, ActorCatalog.KnownComponentTypes.Count); // W5 M8: + gargantuar + imp + marigold
        Assert.Contains("tangleKelp", ActorCatalog.KnownComponentTypes);
        Assert.Contains("zamboni", ActorCatalog.KnownComponentTypes);
        Assert.Contains("bobsled", ActorCatalog.KnownComponentTypes);
        Assert.Contains("spikeweed", ActorCatalog.KnownComponentTypes);
    }

    [Fact]
    public void Level34_V3Migration_KeepsOriginalPoolValuesWithCarKeysReward()
    {
        var data = Data;
        var def = data.GetLevel(24).Definition;
        Assert.Equal("3-4", def.Id);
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
        Assert.Equal(20, def.SeedBank.Chooser.Pool.Count);
        Assert.Equal("TANGLE_KELP", def.SeedBank.Chooser.Pool[^1]);
        Assert.Equal("THREEPEATER", def.SeedBank.Chooser.Pool[^2]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "SNORKEL_ZOMBIE" },
            def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.OffsetY);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("gameover_1_2.png", def.Presentation.GameOverArt);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, def.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_05", "Z_03", "Z_06", "Z_12" }, def.Intro.StreetZombies!.Types.ToArray());
        Assert.All(def.Intro.StreetZombies.Types, id => Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get(id).Status));
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Empty(def.Lawn.SodRows);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("readysetplant.ogg", def.ReadySetPlant.Cue);
        Assert.Equal("3-5", def.NextLevel);
        // r132: 3-4 carries the original COIN_CARKEYS level award (no new plant; store unlock via profile.Level=25).
        Assert.NotNull(def.Reward);
        Assert.Equal("carkeys", def.Reward!.EffectiveKind);
        Assert.Equal("CarKeys.png", def.Reward.EffectiveDropTexture);
        Assert.Equal("FOUND_KEYS", def.Reward.EffectiveAwardTitleKey);
        Assert.Null(def.Graves);
        Assert.Null(def.CoinDropRule);
        Assert.Equal(30, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var points = def.Waves.Points!;
        Assert.Equal(30, points.Budgets.Count);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 9, 7, 8, 8, 8, 9, 9, 9, 10, 10, 3 },
            points.Budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7, 7, 8, 8, 8, 9, 9, 9, 10, 10, 10 },
            points.Budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 9, 19, 29 }, points.FlagWaves.ToArray());
        Assert.True(points.Budgets[9].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }, points.Budgets[9].ForcedZombies.ToArray());
        Assert.True(points.Budgets[19].IsFlag);
        Assert.Equal(8, points.Budgets[19].ForcedZombies.Count); // 7 ZOMBIE + FLAG_ZOMBIE
        Assert.Equal(9, points.Budgets[19].SpendBudget);
        Assert.True(points.Budgets[29].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" },
            points.Budgets[29].ForcedZombies.ToArray());
        Assert.Equal(new[] { "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "SNORKEL_ZOMBIE" },
            points.Budgets[29].MissingZombies.ToArray());
        Assert.Equal(3, points.Budgets[29].SpendBudget);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(20, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(30, plan.Waves.WaveCount);
        Assert.Equal(new[] { 9, 19, 29 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(9, plan.Waves.Points.Budgets[29].ForcedZombieTypeIndices.Count);
        Assert.Equal(5, plan.Waves.Points.Budgets[29].MissingZombieTypeIndices.Count);
        Assert.True(LevelSceneRoute.IsImplemented("3-4", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(42).Definition, data)); // R93: 5-2
        Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(43).Definition, data)); // W5 M3: 5-3
        var p510 = data.GetLevel(50).Definition;
        Assert.Equal(3, p510.SchemaVersion); Assert.NotEqual(true, p510.Capabilities?.LevelScene);
        Assert.NotNull(LevelSceneRoute.GetUnsupportedReason(p510, data));
        Assert.False(LevelSceneRoute.IsImplemented(p510, data));
        Assert.Equal(49, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)));
    }

    // ------------------------------------------------------------------ target rules

    [Fact]
    public void FindTarget_SelectsLeftmostInPoolSameRowHeadedZombie_WithSourceFlags5AndRectBoundaries()
    {
        var host = PoolHost();
        var plant = SpawnPlant(host, "P_20", 3, 2);
        var a = SpawnZombie(host, "Z_01", 320, 2, 201);
        var leftmost = SpawnZombie(host, "Z_01", 300, 2, 202);
        Assert.Same(leftmost, Find(plant, host));
        // Row + overlap boundaries. Plant attack rect [280,360]; default body [x+36,x+78].
        Assert.Equal(0f, RangedAttackTargetRules.Overlap(280f, 360f, 324f, ZombieBodySpan.Default));
        var edge = SpawnZombie(host, "Z_01", 324, 2, 203); // overlap exactly 0 -> qualifies
        var past = SpawnZombie(host, "Z_01", 325, 2, 204); // overlap -1 -> never selected
        var wrongRow = SpawnZombie(host, "Z_01", 290, 3, 205); // same X range, different row
        Assert.Same(leftmost, Find(plant, host));
        // Dead/dying targets are never selected (IsAlive false).
        Assert.True(ActorSimulation.DieWithLoot(leftmost, host));
        Assert.False(leftmost.IsAlive);
        Assert.Same(a, Find(plant, host));
        // Headless (mHasHead false): skipped for TangleKelp (Plant.cpp:4788-4793).
        ActorSimulation.ApplyDamage(a, 181, DamageKind.Normal, host);
        Assert.True(a.HeadDropped && a.IsAlive);
        // Next leftmost is the touching edge (overlap 0); past (overlap -1) and wrongRow stay out.
        Assert.Same(edge, Find(plant, host));
    }

    [Fact]
    public void FindTarget_SkipsAlreadyTargeted_DraggedUnder_Vaulting_MindControlled_AndNonPoolZombies()
    {
        // Already held by a TangleKelp: IsTangleKelpTarget -> skipped.
        var host = PoolHost();
        var plant = SpawnPlant(host, "P_20", 3, 2);
        var held = SpawnZombie(host, "Z_01", 320, 2, 201); held.TangleKelpGrabberHandle = 999;
        var next = SpawnZombie(host, "Z_01", 324, 2, 202);
        Assert.Same(next, Find(plant, host));
        // HEIGHT_DRAGGED_UNDER alone (even without the grabber) counts as a TangleKelp target.
        next.TangleKelpDraggedUnder = true;
        Assert.Null(Find(plant, host));
        // Vaulting = off-ground: TangleKelp's source flags 5 include no OFF_GROUND bit.
        var vaulting = SpawnZombie(host, "Z_05", 320, 2, 203);
        vaulting.Phase = ActorPhase.Vaulting;
        Assert.False(CombatEligibility.EffectedByDamage(vaulting.Phase, false, KelpFlags));
        Assert.Null(Find(plant, host));
        vaulting.Phase = ActorPhase.Walking; // PRE/POST vault walking can be grabbed (same row, in pool)
        vaulting.InPool = true; // synthetic pool placement: source mInPool gates TANGLEKELP 4876
        Assert.Same(vaulting, Find(plant, host));
        // Mind-controlled zombies are excluded by EffectedByDamage's ONLY_MINDCONTROLLED branch.
        Assert.True(ActorSimulation.StartMindControlled(vaulting, host));
        Assert.True(vaulting.MindControlled);
        Assert.Null(Find(plant, host));
    }

    [Fact]
    public void FindTarget_SnorkelUsesInPoolFlag_LandAndDiveSkipped_SubmergedAndExitingEligible()
    {
        var host = PoolHost();
        var plant = SpawnPlant(host, "P_20", 3, 2);
        var snorkel = SpawnZombie(host, "Z_12", 320, 2, 201);
        // On the bank / walking (mInPool false): !mInPool -> skipped even though flags 5 hits ground.
        Assert.False(snorkel.InPool);
        Assert.Null(Find(plant, host));
        // INTO_POOL: mInPool still false and EffectedByDamage(5) is false for EnteringPool.
        snorkel.SnorkelPhase = SnorkelPhase.IntoPool; snorkel.Phase = ActorPhase.EnteringPool;
        Assert.Null(Find(plant, host));
        // WALKING_IN_POOL: mInPool true, submerged: flags 5 has SUBMERGED bit -> eligible.
        snorkel.SnorkelPhase = SnorkelPhase.WalkingInPool; snorkel.InPool = true; snorkel.Phase = ActorPhase.Submerged;
        Assert.Same(snorkel, Find(plant, host));
        // Eating in pool: Phase.Attacking, InPool true -> ground bit -> eligible.
        snorkel.SnorkelPhase = SnorkelPhase.EatingInPool; snorkel.Phase = ActorPhase.Attacking;
        Assert.Same(snorkel, Find(plant, host));
        // OUT_OF_POOL rise: SnorkelPhase Walking but source mInPool stays true until altitude reaches 0.
        snorkel.SnorkelPhase = SnorkelPhase.Walking; snorkel.Phase = ActorPhase.Walking; snorkel.InPool = true;
        Assert.Same(snorkel, Find(plant, host));
        snorkel.InPool = false; // exited: mInPool false
        Assert.Null(Find(plant, host));
        // Ordinary zombie in pool behind the snorkel: still selected once the snorkel is not.
        var plain = SpawnZombie(host, "Z_01", 324, 2, 202);
        Assert.Same(plain, Find(plant, host));
    }

    [Fact]
    public void FindTarget_OrdinaryZombieNeedsCheckForPoolPosition_OverlapButXAtLeast680IsSkipped()
    {
        var host = PoolHost();
        var plant = SpawnPlant(host, "P_20", 8, 2); // X=680, attack [680,760]
        var z = SpawnZombie(host, "Z_01", 700, 2, 201); // body [736,778] overlaps, but X>=680 -> not in pool
        Assert.Null(Find(plant, host));
        z.X = 680f;
        Assert.Null(Find(plant, host));
        z.X = 679f; // CheckForPool mX < 680
        z.InPool = true; // r118 A-02: CheckForPool has set stored mInPool at this square
        Assert.Same(z, Find(plant, host));
        // Same overlap geometry on a land row: no water row => never in pool (not a TangleKelp target).
        var landHost = new NullActorHost(7u) { Terrain = TerrainKind.Pool };
        var landPlant = SpawnPlant(landHost, "P_20", 3, 0);
        var landZ = SpawnZombie(landHost, "Z_01", 320, 0, 201);
        Assert.Null(Find(landPlant, landHost));
        Assert.False(TangleKelpTargetRules.IsInPool(landZ, landHost));
    }

    // ------------------------------------------------------------------ full grab timeline

    [Fact]
    public void TangleKelp_Timeline_LocksAndAttachesGrab_SplashesAt0And50_PlantSplashAt20_ThenBothDieWithLoot()
    {
        var host = PoolHost(0x341u);
        var plant = SpawnPlant(host, "P_20", 3, 2, 100);
        var z = SpawnZombie(host, "Z_01", 320, 2, 201);
        z.Speed = 0f; // keep the zombie inside the attack rect; AI still ticks
        host.Events.Clear(); host.Cues.Clear(); host.LootRequests.Clear();

        // Tick 1: idle scan acquires the only eligible target on the same tick.
        Tick(host, plant, z);
        Assert.Equal(TangleKelpComponent.StateGrabbing, plant.State);
        Assert.Equal(100, plant.StateTimer);
        Assert.Equal(z.Handle, plant.TargetHandle);
        Assert.Equal(plant.Handle, z.TangleKelpGrabberHandle);
        Assert.False(z.TangleKelpDraggedUnder);
        Assert.Equal(1, z.TangleKelpGrabTicks); // zombie step this tick
        Assert.Equal("anim_grab", z.TangleKelpGrabAnimation);
        Assert.Equal("Tanglekelp", z.TangleKelpGrabReanim);
        Assert.Equal(24f, z.TangleKelpGrabRateFps);
        Assert.Equal(5, z.TangleKelpGrabFrames);
        Assert.Equal(-13f, z.TangleKelpGrabOffsetX);
        Assert.Equal(15f, z.TangleKelpGrabOffsetY);
        Assert.Equal(new[] { "floop", "plant_water" }, host.Cues.ToArray());
        var p0 = Particles(host);
        Assert.Single(p0);
        // r118 residual-b B-01: PoolSplash(false) = REANIM_SPLASH at mPos+(23,78) scale .8/.8
        // (SplashRequest) + PLANTING_POOL particle at mPos+(60,120), row*10+1.
        Assert.Equal((343f, z.Y + 78f, ActorRenderOrderRules.ZombieEffectZ(z), 0.8f, 0.8f), host.SplashRequests[0]);
        Assert.Equal(("planting_pool", 380f, z.Y + 120f, ActorRenderOrderRules.ZombieEffectZ(z)), (p0[0].Text, p0[0].X, p0[0].Y, p0[0].A));
        var xAtGrab = z.X;

        // 50 further ticks after the lock tick: countdown 99..50; DragUnder at 50.
        for (var i = 2; i <= 51; i++) Tick(host, plant, z);
        Assert.Equal(50, plant.StateTimer);
        Assert.True(z.TangleKelpDraggedUnder);
        Assert.Equal(51, z.TangleKelpGrabTicks);
        // Sink begins on the DragUnder tick: mAltitude -= 1 per zombie 100Hz tick.
        Assert.Equal(-1f, z.Altitude, 4);
        // The source keeps walking while held (only CheckIfPreyCaught is skipped): X is unchanged
        // here only because the probe pinned Speed=0; verify no eating/phase lock occurred.
        Assert.Equal(xAtGrab, z.X);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        // PoolSplash(false) a second time at countdown 50 -> cue plant_water and 2 more particles.
        Assert.Equal(2, host.Cues.Count(c => c == "plant_water"));
        Assert.Equal(2, host.SplashRequests.Count);
        Assert.Equal(2, Particles(host).Count);
        Assert.Equal((343f, z.Y + 78f, ActorRenderOrderRules.ZombieEffectZ(z), 0.8f, 0.8f), host.SplashRequests[1]);

        // 30 further ticks: countdown 49..20. At 20 the plant-anchored splash, planting pool particle
        // and FOLEY_ZOMBIE_ENTERING_WATER fire (zombie_entering_water).
        for (var i = 52; i <= 81; i++) Tick(host, plant, z);
        Assert.Equal(20, plant.StateTimer);
        Assert.Equal(-31f, z.Altitude, 4);
        Assert.Equal(3, Particles(host).Count);
        Assert.Equal(3, host.SplashRequests.Count);
        // r118 residual-b B-01: countdown-20 Plant.cpp 1248 REANIM_SPLASH at (mX-23,mY+7), 1.3x1.3.
        Assert.Equal((plant.X - 23f, plant.Y + 7f, RowBandZ.Particle(plant.Row), 1.3f, 1.3f), host.SplashRequests[2]);
        var deathPlanting = Particles(host)[2];
        Assert.Equal(("planting_pool", plant.X + 31f, plant.Y + 64f, RowBandZ.Particle(plant.Row)), (deathPlanting.Text, deathPlanting.X, deathPlanting.Y, deathPlanting.A));
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_entering_water"));
        Assert.True(plant.IsAlive && z.IsAlive);
        Assert.Empty(host.LootRequests);

        // 20 further ticks: countdown 19..0; at 0 Plant::Die() then Zombie::DieWithLoot().
        for (var i = 82; i <= 101; i++) Tick(host, plant, z);
        Assert.True(plant.RemoveRequested);
        Assert.False(plant.IsAlive);
        Assert.True(z.RemoveRequested);
        Assert.False(z.IsAlive);
        Assert.True(z.ImmediateBodyRemoval);
        Assert.Equal(0, z.Health);
        Assert.Equal(ActorPhase.Dead, z.Phase);
        Assert.Equal(-50f, z.Altitude, 4); // sink ticks 51..100 (death tick: target IsAlive false -> Step returns before the sink)
        Assert.Equal(new[] { (201L, ZombieLootReason.DieWithLoot) }, host.LootRequests.ToArray());
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == z.Handle);
        Assert.Equal(0, plant.TargetHandle);
        // No natural death timeline was started: DieWithLoot removes the body immediately.
        Assert.False(z.DeathStarted);
        Assert.Equal(string.Empty, z.DeathAnimation);
    }

    [Fact]
    public void TangleKelp_TargetKilledDuringGrab_NoDragUnderCue_PlantStillRunsItsCountdown()
    {
        var host = PoolHost(0x342u);
        var plant = SpawnPlant(host, "P_20", 3, 2, 100);
        var z = SpawnZombie(host, "Z_01", 320, 2, 201);
        z.Speed = 0f;
        Tick(host, plant, z);
        for (var i = 2; i <= 10; i++) Tick(host, plant, z);
        // Lethal damage from another source (e.g. a pea): DieWithLoot removes only the zombie.
        Assert.True(ActorSimulation.DieWithLoot(z, host));
        host.Zombies.Remove(z); // bridge removes the dead actor at the end of that tick
        Assert.Single(host.LootRequests);
        for (var i = 11; i <= 51; i++) Tick(host, plant);
        Assert.Equal(50, plant.StateTimer);
        // Host.FindActor(target) is null: no DragUnder, no second PoolSplash(false).
        Assert.Equal(1, host.Cues.Count(c => c == "plant_water"));
        Assert.Single(Particles(host));
        Assert.Single(host.SplashRequests);
        for (var i = 52; i <= 81; i++) Tick(host, plant);
        // The countdown-20 plant splash and cue are unconditional.
        Assert.Equal(2, Particles(host).Count);
        Assert.Equal(2, host.SplashRequests.Count);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_entering_water"));
        for (var i = 82; i <= 101; i++) Tick(host, plant);
        Assert.True(plant.RemoveRequested);
        Assert.Single(host.LootRequests); // never a second loot roll for the already dead target
    }

    [Fact]
    public void TangleKelp_PlantKilledByShovel_EarlyDeathStillDieWithLootTargetsViaPlantDieHook()
    {
        var host = PoolHost(0x343u);
        var plant = SpawnPlant(host, "P_20", 3, 2, 100);
        var z = SpawnZombie(host, "Z_01", 320, 2, 201);
        z.Speed = 0f;
        Tick(host, plant, z);
        Tick(host, plant, z);
        host.LootRequests.Clear();
        Assert.True(ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Shovel, host));
        Assert.True(plant.RemoveRequested);
        Assert.Equal(0, plant.TargetHandle);
        Assert.True(z.RemoveRequested);
        Assert.Equal(0, z.Health);
        Assert.True(z.ImmediateBodyRemoval);
        Assert.Equal(0, z.TangleKelpGrabberHandle);
        Assert.Equal(new[] { (201L, ZombieLootReason.DieWithLoot) }, host.LootRequests.ToArray());
        // Already-dead target: the shovel path must not loot it a second time or throw.
        var host2 = PoolHost(0x344u);
        var p2 = SpawnPlant(host2, "P_20", 3, 2, 100);
        var z2 = SpawnZombie(host2, "Z_01", 320, 2, 201); z2.Speed = 0f;
        Tick(host2, p2, z2);
        Assert.True(ActorSimulation.DieWithLoot(z2, host2));
        host2.Zombies.Remove(z2);
        host2.LootRequests.Clear();
        Assert.True(ActorSimulation.ApplyDamage(p2, 1_000_000, DamageKind.Shovel, host2));
        Assert.True(p2.RemoveRequested);
        Assert.Equal(0, p2.TargetHandle);
        Assert.Empty(host2.LootRequests);
    }

    [Fact]
    public void TangleKelp_SnorkelTarget_UsesSnorkelGrabOffsetAndKillsSwimmingSnorkelThroughFullGrab()
    {
        var host = PoolHost(0x345u);
        var plant = SpawnPlant(host, "P_20", 3, 2, 100);
        // Put the Snorkel in the source's WALKING_IN_POOL phase so mInPool is true.
        var sn = SpawnZombie(host, "Z_12", 320, 2, 201);
        sn.SnorkelPhase = SnorkelPhase.WalkingInPool; sn.InPool = true; sn.Phase = ActorPhase.Submerged;
        sn.ComponentOwnsWalk = true; // the SnorkelComponent owns pool swimming (walker suspended)
        sn.Altitude = 10f; sn.Speed = 0.3f;
        Tick(host, plant, sn);
        Assert.Equal(TangleKelpComponent.StateGrabbing, plant.State);
        Assert.Equal(sn.Handle, plant.TargetHandle);
        Assert.Equal(-43f, sn.TangleKelpGrabOffsetX);
        Assert.Equal(55f, sn.TangleKelpGrabOffsetY);
        Assert.Equal("anim_grab", sn.TangleKelpGrabAnimation);
        // flags 5 includes Submerged: the submerged Snorkel was a legal target.
        Assert.True(CombatEligibility.EffectedByDamage(sn.Phase, false, KelpFlags));
        for (var i = 2; i <= 51; i++) Tick(host, plant, sn);
        Assert.True(sn.TangleKelpDraggedUnder);
        // mInPool Snorkel starts this state at altitude 10 (INTO_POOL curve end): 10 - 1 sink tick.
        Assert.Equal(9f, sn.Altitude, 4);
        // Swimming continues at 0.3/tick while held (no StopEating change because it was not eating).
        var xHeld = sn.X;
        Tick(host, plant, sn);
        Assert.Equal(xHeld - 0.3f, sn.X, 3);
        for (var i = 53; i <= 101; i++) Tick(host, plant, sn);
        Assert.True(plant.RemoveRequested);
        Assert.True(sn.RemoveRequested);
        Assert.Equal(0, sn.Health);
        Assert.Equal(new[] { (201L, ZombieLootReason.DieWithLoot) }, host.LootRequests.ToArray());
        Assert.Equal(0, sn.TangleKelpGrabberHandle);
    }

    [Fact]
    public void TangleKelp_DragUnderStopsWalkerEating_NoBitesWhileHeld_AndPhaseReturnsToWalkingAt50()
    {
        // Custom host: TryGetPlantTarget returns a real top plant like ActorSceneBridge does, so
        // the walker enters Attacking and the TangleKelp-target guard can be observed end to end.
        var host = new EatingHost();
        var eatTarget = SpawnPlant(host, "P_01", 3, 2, 50);
        host.Plants.Add(eatTarget);
        var z = SpawnZombieOn(host, "Z_01", 300, 2, 201);
        host.Zombies.Add(z);
        // Let the zombie walk until the walker switches into Attacking on a gait frame event.
        var walkGuard = 0;
        while (z.Phase != ActorPhase.Attacking && walkGuard++ < 120) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        var hpBefore = eatTarget.Health;
        var kelp = SpawnPlant(host, "P_20", 4, 2, 100); // X=360, attack [360,440]: z body still overlaps
        host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(z, host);
        Assert.Equal(TangleKelpComponent.StateGrabbing, kelp.State);
        Assert.Equal(z.Handle, kelp.TargetHandle);
        Assert.Equal(ActorPhase.Attacking, z.Phase); // still eating pose for the first 50 ticks
        host.Cues.Clear(); host.Events.Clear(); host.Damages.Clear();
        for (var i = 0; i < 49; i++) { host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(z, host); }
        // Held while eating: CheckIfPreyCaught early-returns -> zero bites in 49 ticks.
        Assert.Equal(hpBefore, eatTarget.Health);
        Assert.False(host.Damages.Any(d => d.Target.Handle == eatTarget.Handle));
        Assert.Equal(51, kelp.StateTimer);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(z, host);
        // countdown 50 -> DragUnder -> StopEating -> walker back to Walking (rerolled speed/walk).
        Assert.Equal(50, kelp.StateTimer);
        Assert.True(z.TangleKelpDraggedUnder);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        var hpAtDrag = eatTarget.Health;
        for (var i = 0; i < 10; i++) { host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(z, host); }
        Assert.Equal(hpAtDrag, eatTarget.Health); // no new eating while grabbed
        Assert.True(z.X <= 300f, "the dragged zombie walks left after StopEating");
    }

    [Fact]
    public void TangleKelp_GrabsEatingSnorkelInPool_NoBitesWhileHeld_DragUnderForcesDownFromEat()
    {
        var host = new EatingHost();
        var food = SpawnPlant(host, "P_01", 3, 2, 50);
        host.Plants.Add(food);
        var sn = SpawnZombieOn(host, "Z_12", 320, 2, 201);
        host.Zombies.Add(sn);
        sn.SnorkelPhase = SnorkelPhase.EatingInPool; sn.InPool = true; sn.Phase = ActorPhase.Attacking;
        sn.ComponentOwnsWalk = true; sn.Altitude = 10f; sn.Speed = 0.3f;
        Assert.True(sn.IsEating);
        // The eating Snorkel is mInPool + ground-attackable, so TangleKelp may lock it.
        var hpLock = 0;
        var kelp = SpawnPlant(host, "P_20", 3, 2, 100);
        host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(sn, host);
        Assert.Equal(TangleKelpComponent.StateGrabbing, kelp.State);
        Assert.Equal(sn.Handle, kelp.TargetHandle);
        Assert.Equal(SnorkelPhase.EatingInPool, sn.SnorkelPhase);
        hpLock = food.Health;
        host.Cues.Clear(); host.Damages.Clear();
        // 49 ticks: still in the eating pose but CheckIfPreyCaught is skipped -> no bite and no chomp cue.
        for (var i = 0; i < 49; i++) { host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(sn, host); }
        Assert.Equal(51, kelp.StateTimer);
        Assert.Equal(SnorkelPhase.EatingInPool, sn.SnorkelPhase);
        Assert.True(sn.IsEating);
        Assert.Equal(hpLock, food.Health);
        Assert.Empty(host.Damages);
        Assert.DoesNotContain("chomp", host.Cues);
        // countdown 50 -> DragUnder -> StopEating: Snorkel clears mIsEating -> DownFromEat (reverse anim_uptoeat).
        host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(sn, host);
        Assert.Equal(50, kelp.StateTimer);
        Assert.True(sn.TangleKelpDraggedUnder);
        Assert.Equal(SnorkelPhase.DownFromEat, sn.SnorkelPhase);
        Assert.Equal(ActorPhase.Submerged, sn.Phase);
        Assert.False(sn.IsEating);
        Assert.True(sn.Altitude < 10f); // sink tick has decremented the in-pool altitude
        for (var i = 0; i < 50; i++) { host.Advance(); ActorSimulation.Step(kelp, host); ActorSimulation.Step(sn, host); }
        Assert.True(kelp.RemoveRequested);
        Assert.True(sn.RemoveRequested);
        Assert.Equal(0, sn.Health);
        Assert.Equal(new[] { (201L, ZombieLootReason.DieWithLoot) }, host.LootRequests.ToArray());
    }

    /// <summary>Minimal pool host with the bridge's rightmost/top-layer TryGetPlantTarget so a
    /// walker really can start eating; DieWithLoot's FindActor uses NullActorHost's Zombies scan.</summary>
    private sealed class EatingHost : IActorHost
    {
        public Mt19937 Rng { get; } = new(0x346u);
        public int Tick { get; private set; }
        public bool IsNight => false;
        public TerrainKind Terrain => TerrainKind.Pool;
        public int RowCount => 6;
        public float GetRowY(int row) => BoardGeometry.GridToPixelY(0, row, Terrain) - 40f;
        public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
        public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
        public int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, Terrain);
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorInstance> Plants { get; } = new();
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<(Actors.ActorTarget Target, int Damage, DamageKind Kind)> Damages { get; } = new();
        public List<(long Handle, ZombieLootReason Reason)> LootRequests { get; } = new();
        public void Advance() => Tick++;
        public void PlayCue(string cue) => Cues.Add(cue);
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason) => LootRequests.Add((actor.Handle, reason));
        public ActorInstance? FindActor(long handle) => Zombies.FirstOrDefault(z => z.Handle == handle && z.IsAlive);
        public bool TryGetZombieTarget(ActorInstance actor, out Actors.ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, Actors.ActorTarget target) { }
        public void DamageRequest(ActorInstance source, Actors.ActorTarget target, int damage, DamageKind kind)
        {
            Damages.Add((target, damage, kind));
            var victim = Plants.FirstOrDefault(p => p.Handle == target.Handle);
            if (victim is not null) ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
        public bool TryGetPlantTarget(ActorInstance actor, out Actors.ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Plants)
            {
                if (!other.IsPlant || !other.IsAlive || other.Row != actor.Row) continue;
                if (other.Definition.HasComponent("tangleKelp")) continue;
                if (BoardGeometry.IsWaterRow(Terrain, other.Row) && !TangleKelpTargetRules.IsInPool(actor, this)) continue;
                if (!ZombieAttackRules.OverlapsPlantForTarget(actor, other.X)) continue;
                if (best is null || other.X > best.X) best = other;
            }
            if (best is null) return false;
            target = new Actors.ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
                best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }
    }
}
