using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r147 W4 P_28 BLOVER + Z_17 BALLOON_ZOMBIE original-evidence tests. All numbers cite
/// PvZ-Portable Plant.cpp / Zombie.cpp / Reanimator.cpp and are recorded in
/// work/w4-research/cards/BLOWER_BALLOON.md + docs/BLOWER_BALLOON_R141.md.
/// </summary>
public class W4BloverBalloonR147Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    /// <summary>NullActorHost + plant target query, so a Z_01 walker can actually enter the chew pose.</summary>
    private sealed class FoodHost : NullActorHost, IActorHost
    {
        public FoodHost(uint seed) : base(seed) { }
        public ActorInstance? Food { get; set; }
        /// <summary>The real bridge applies Eaten requests; this host must too or the 0-bite
        /// assertion would pass for the wrong reason (NullActorHost only records requests).</summary>
        void IActorHost.DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageRequests.Add((source, target, damage));
            if (kind == DamageKind.Eaten && Food is { } food && food.Handle == target.Handle)
                ActorSimulation.ApplyDamage(food, damage, kind, this);
        }
        bool IActorHost.TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            if (Food is not { IsAlive: true } plant || plant.Row != actor.Row) return false;
            if (MathF.Abs(plant.X - actor.X) > 80f) return false;
            target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health,
                plant.Definition, plant.CanBeEaten, plant.Sleeping);
            return true;
        }
    }

    private static ActorInstance SpawnPlant(IActorHost host, string actorId, float x, int row, int col, long handle)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), handle, x, 0f, row, col, true, host);
        if (host is NullActorHost h) h.Plants.Add(actor);
        return actor;
    }

    private static ActorInstance SpawnZombie(IActorHost host, string actorId, float x, int row, long handle)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), handle, x, 0f, row, 0, true, host);
        if (host is NullActorHost h) h.Zombies.Add(actor);
        return actor;
    }

    private static void StepPlant(ActorInstance actor, IActorHost host) => ActorSimulation.Step(actor, host);
    private static void StepZombie(ActorInstance actor, IActorHost host) => ActorSimulation.Step(actor, host);

    [Fact]
    public void Data_Blover_IsImplementedWithSourceFieldsReanimBlinkShadowAlmanacAndCard()
    {
        var p = Catalog.Get("P_28");
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.Equal("BLOVER", p.LegacyId);
        Assert.Equal(27, p.LegacyIndex);
        Assert.Equal(300, p.Health);
        Assert.Equal(0, p.Damage);
        Assert.Equal(0, p.AttackInterval);
        Assert.Equal("NONE", p.Projectile);
        Assert.Null(p.Shoot);
        Assert.False(p.Nocturnal);
        Assert.Equal(new[] { "health", "blover" }, p.Components.Select(c => c.Type).ToArray());
        Assert.Equal(0f, p.PlantDrawHeightOffset);

        var plant = Data.GetPlant("BLOVER");
        Assert.Equal(100, plant.Cost);
        Assert.Equal(750, plant.RechargeTicks);
        Assert.Equal(27, plant.SeedIndex);

        var spec = p.Blover!;
        Assert.Equal(50, spec.CountdownTicks); // PlantInitialize 204 mDoSpecialCountdown=50
        Assert.Equal(200, spec.DisappearTicks); // PlantInitialize mDisappearCountdown=200
        Assert.Equal("anim_blow", spec.BlowAnimation);
        Assert.Equal("anim_loop", spec.LoopAnimation);
        Assert.Equal("anim_idle", spec.IdleAnimation);
        Assert.Equal(20f, spec.BlowRateFps); // in-play anim_blow 20 fps
        Assert.Equal(10f, spec.OffBoardIdleRateFps); // !IsInPlay anim_idle 10 fps
        Assert.Equal("blover", spec.SoundCue); // SOUND_BLOVER
        Assert.Equal(4000, spec.FogCountdownTicks); // mFogBlownCountDown=4000
        Assert.Equal(FogRules.BloverCountdown, spec.FogCountdownTicks);
        Assert.Equal(10f, spec.BlowStepX);
        Assert.Equal(850f, spec.BlowExitX);

        Assert.Equal("Blover", p.Reanim!.Body);
        Assert.Equal("anim_idle", p.Reanim.BodyIdle);
        Assert.Empty(p.Reanim.HiddenTracks);
        Assert.Equal(10f, p.BodyRate!.InitialMinFps);
        Assert.Equal(15f, p.BodyRate.InitialMaxFps);
        Assert.Equal(20f, p.BodyRate.FixedFps); // switch sets 20 after the generic roll
        Assert.NotNull(p.Blink);
        Assert.Empty(p.Blink!.Clips); // no anim_blink track in Blover.json
        Assert.Equal(400, p.Blink.InitialDelayMinTicks);
        Assert.Equal(400, p.Blink.InitialDelayJitterTicks);
        Assert.Equal(400, p.Blink.PreRollMinTicks);
        Assert.Equal(400, p.Blink.PreRollJitterTicks);
        Assert.Equal(0, p.Blink.ClipRoll);
        Assert.NotNull(p.Shadow);
        Assert.Equal(-3f, p.Shadow!.OffsetX); // DrawShadow default
        Assert.Equal(51f, p.Shadow.OffsetY);
        Assert.Equal(1f, p.Shadow.ScaleX);
        Assert.Equal(1f, p.Shadow.ScaleY);
        Assert.Equal("actor", p.Shadow.Layer);

        var almanac = AlmanacCatalog.LoadEmbedded().Plants.Single(p => p.Id == "BLOVER");
        Assert.NotNull(almanac);
        Assert.Equal("Blover", almanac!.Reanim);
        Assert.Equal("anim_idle", almanac.CacheAnim);
        Assert.Equal(100, almanac.Cost);
        Assert.Equal(750, almanac.RechargeTicks);
        Assert.Equal(-3f, almanac.LiveShadowGeometry!.OffsetX);
        Assert.Equal(51f, almanac.LiveShadowGeometry.OffsetY);
        Assert.True(CardCatalog.LoadEmbedded().Contains("BLOVER"));
    }

    [Fact]
    public void Data_Balloon_IsImplementedWithBody270Flying20ReanimWalkDeathDamageStatesAndShadow()
    {
        var z = Catalog.Get("Z_17");
        Assert.Equal(ActorImplementationStatus.Implemented, z.Status);
        Assert.Equal("BALLOON_ZOMBIE", z.LegacyId);
        Assert.Equal(16, z.LegacyIndex);
        Assert.Equal(270, z.Health); // ZombieInitialize default mBodyHealth=270; 20 is mFlyingHealth
        Assert.Equal(270, Data.GetZombie("BALLOON_ZOMBIE").BodyHealth);
        Assert.Equal(4, z.Damage);
        Assert.Equal(4, z.AttackInterval);
        Assert.Equal(0.23f, z.SpeedMin);
        Assert.Equal(0.37f, z.SpeedMax);
        Assert.False(z.CanGoInPool); // ZombieTypeCanGoInPool excludes BALLOON
        Assert.True(z.PoolCapable); // RowCanHaveZombieType's explicit BALLOON pool exemption
        Assert.Equal(new[] { "health", "armor", "walker", "balloon" }, z.Components.Select(c => c.Type).ToArray());
        Assert.Equal(36f, z.Melee!.BodyLeft);
        Assert.Equal(42f, z.Melee.BodyWidth);
        Assert.Equal(20f, z.Melee.AttackLeft);
        Assert.Equal(50f, z.Melee.AttackWidth);
        Assert.Equal(120f, z.Melee.Width);

        var spec = z.Balloon!;
        Assert.Equal(25f, spec.Altitude);
        Assert.Equal(20, spec.FlyingHealth);
        Assert.Equal("anim_idle", spec.IdleAnimation);
        Assert.Equal("anim_pop", spec.PopAnimation);
        Assert.Equal(28, spec.PopFrames);
        Assert.Equal(24f, spec.PopRateFps);
        Assert.Equal(20, spec.PopBlendTicks);
        Assert.Equal(117, spec.PopTicks); // ceil(28*100/24)
        Assert.Equal(300, spec.BurnTicks);
        Assert.Equal("balloon_pop", spec.PopCue);
        Assert.Equal("propeller", spec.PropellerTrack);
        Assert.Equal("hat", spec.PropellerAttachTrack);
        Assert.Equal(12f, spec.PropellerRateFps);
        Assert.Equal(8f, spec.OffBoardRateMin);
        Assert.Equal(10f, spec.OffBoardRateMax);
        Assert.Equal(10f, spec.BlowStepX);
        Assert.Equal(850f, spec.BlowExitX);

        Assert.Equal("Zombie_balloon", z.Reanim!.Body);
        Assert.Equal("anim_idle", z.Reanim.BodyIdle);
        Assert.Equal("anim_walk", z.Reanim.Walk);
        Assert.Equal("anim_eat", z.Reanim.Eat);
        Assert.Equal(25, z.Reanim.EatFrameCount);
        Assert.Empty(z.Reanim.HiddenTracks);
        Assert.Equal("anim_walk", z.Walk!.Animation);
        Assert.Equal(string.Empty, z.Walk.AlternativeAnimation); // no anim_walk2
        Assert.Equal(84, z.Walk.StartFrame);
        Assert.Equal(124, z.Walk.EndFrame);
        Assert.Equal(41, z.Walk.FrameCount);
        Assert.Equal(41, z.Walk.GroundX.Count);
        Assert.Equal(-9.8f, z.Walk.GroundX[0], 3);
        Assert.Equal(49.9f, z.Walk.Distance, 2);
        Assert.Equal(1f, z.Walk.Scale);
        Assert.Equal(1f, z.Walk.PixelsPerUnit);
        Assert.Equal("anim_idle", z.Idle!.Animation);
        Assert.Equal(string.Empty, z.Idle.VariantAnimation); // no anim_idle2
        Assert.Equal(12f, z.Idle.AnimationRateMin);
        Assert.Equal(18f, z.Idle.AnimationRateMax);
        Assert.Equal(0.99f, z.Idle.StartTimeMax);

        Assert.NotNull(z.Death);
        Assert.Equal(28, z.Death!.AnimationFrames); // anim_death 125..152
        Assert.Equal(string.Empty, z.Death.AlternativeAnimation);
        Assert.Equal(0, z.Death.AlternativeAnimationFrames);
        Assert.Equal(string.Empty, z.Death.WaterAnimation);
        Assert.Equal(24f, z.Death.RateMin);
        Assert.Equal(30f, z.Death.RateMax);
        Assert.Equal(0.68f, z.Death.FallingSoundTime);
        Assert.Equal(50, z.Death.AlternativeThreshold);

        var dmg = z.DamageStates;
        Assert.NotNull(dmg);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_BALLOON_OUTERARM_UPPER2", dmg!.ArmUpperImage);
        Assert.Contains("anim_hat", dmg.HeadHidePrefixes);
        Assert.Contains("hat", dmg.HeadHidePrefixes);
        Assert.Equal("particles/ZombieBalloonHead.png", dmg.HeadParticle!.Image);
        Assert.Equal(2, dmg.HeadParticleExtras.Count);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", dmg.ArmParticle!.Image);
        Assert.NotNull(z.MowerSquash);

        Assert.NotNull(z.Shadow);
        Assert.Equal("ground", z.Shadow!.Layer);
        Assert.Equal(8f, z.Shadow.OffsetX);
        Assert.Equal(130f, z.Shadow.OffsetY);
        Assert.Equal(-4f, z.Shadow.BackwardsOffsetX);
        Assert.Equal(1f, z.Shadow.ScaleX);
        Assert.Equal("zombie_appear_balloon", z.Audio!.AppearCue);

        var almanac = AlmanacCatalog.LoadEmbedded().GetZombie(16);
        Assert.NotNull(almanac);
        Assert.Equal("Zombie_balloon", almanac!.Reanim);
        Assert.Equal(122f, almanac.LiveShadowGeometry!.OffsetY);
        Assert.Equal(1, almanac.LiveLayers.Count);
        Assert.Equal("propeller", almanac.LiveLayers[0].Track);
        Assert.Equal("hat", almanac.LiveLayers[0].AttachTrack);
    }

    [Fact]
    public void Blover_Timer50_FiresOnce_OnlyFlyingBalloonMarked_PoppingAndGroundUntouched_FogRequested()
    {
        var host = new NullActorHost(0x147u);
        var blover = SpawnPlant(host, "P_28", 400f, 2, 4, 1);
        var flying = SpawnZombie(host, "Z_17", 700f, 0, 10);
        var popping = SpawnZombie(host, "Z_17", 700f, 0, 11);
        var ordinary = SpawnZombie(host, "Z_01", 700f, 0, 12);
        Assert.Equal(BloverComponent.StateNotReady, blover.State);
        Assert.Equal(50, blover.StateTimer);
        Assert.Equal(200, blover.SquishDisappearCountdown);
        Assert.Equal(BalloonComponent.StateFlying, flying.State);
        Assert.Equal(20, flying.FlyingHealth);

        ActorSimulation.ApplyDamage(popping, 20, DamageKind.Normal, host);
        Assert.Equal(BalloonComponent.StatePopping, popping.State);
        Assert.Equal(117, popping.StateTimer);
        host.Cues.Clear();

        for (var t = 1; t <= 49; t++)
        {
            host.Advance();
            StepPlant(blover, host);
            StepZombie(flying, host);
            StepZombie(popping, host);
            StepZombie(ordinary, host);
            Assert.Equal(0, host.BloverBlowRequests);
            Assert.False(blover.GetComponent<BloverComponent>()!.SpecialDone);
            Assert.Equal(50 - t, blover.StateTimer);
        }
        Assert.False(flying.BlowingAway);
        Assert.Equal(49, host.Tick);

        host.Advance();
        StepPlant(blover, host);
        StepZombie(flying, host);
        StepZombie(popping, host);
        StepZombie(ordinary, host);
        Assert.True(blover.GetComponent<BloverComponent>()!.SpecialDone);
        Assert.Equal(BloverComponent.StateDoingSpecial, blover.State);
        Assert.Equal(1, host.BloverBlowRequests); // mFogBlownCountDown=4000 request
        Assert.True(flying.BlowingAway); // only PHASE_BALLOON_FLYING
        Assert.False(popping.BlowingAway); // PO PING excluded
        Assert.False(ordinary.BlowingAway); // ordinary zombies untouched
        Assert.Equal(20, flying.FlyingHealth); // no damage / no kill
        Assert.Contains("blover", host.Cues);

        // A second eat-triggered / timer DoSpecial must not blow again.
        for (var t = 0; t < 60; t++)
        {
            host.Advance();
            StepPlant(blover, host);
            StepZombie(flying, host);
        }
        Assert.Equal(1, host.BloverBlowRequests);
        Assert.Equal(1, host.Cues.Count(c => c == "blover"));

        // mDisappearCountdown started decrementing on the tick after DOINGSPECIAL:
        // 200 -&gt; ... -&gt; -1 -&gt; Die (Plant::UpdateAbilities 2519-2525).
        var guard = 0;
        while (!blover.RemoveRequested && guard++ < 400)
        {
            host.Advance();
            StepPlant(blover, host);
        }
        Assert.True(blover.RemoveRequested);
        // 60 ticks of the 200-tick countdown were already consumed by the loop above:
        // 200 - 60 = 140; ticks down to 0, and the 141st reaches -1.
        Assert.Equal(141, guard);
    }

    [Fact]
    public void Blover_OnEatAttempt_TriggersSpecialImmediatelyAndNeverTakesBiteDamage()
    {
        var host = new FoodHost(0x148u);
        var blover = SpawnPlant(host, "P_28", 300f, 0, 3, 1);
        var walker = SpawnZombie(host, "Z_01", 330f, 0, 2);
        host.Food = blover;
        var guard = 0;
        while (!blover.GetComponent<BloverComponent>()!.SpecialDone && guard++ < 800 && walker.IsAlive)
        {
            host.Advance();
            StepPlant(blover, host);
            StepZombie(walker, host);
        }
        Assert.True(blover.GetComponent<BloverComponent>()!.SpecialDone, $"guard={guard} phase={walker.Phase} x={walker.X}");
        Assert.Equal(1, host.BloverBlowRequests);
        Assert.Equal(BloverComponent.StateDoingSpecial, blover.State);
        Assert.Equal(300, blover.Health); // no bite damage: EatPlant triggered branch returns
        Assert.True(blover.Definition.AwakeChewImmune);
        Assert.Equal(0, host.DamageRequests.Count); // the walker never sends a 4-damage Eaten request to a Blover
        Assert.False(walker.IsAlive && walker.Phase == ActorPhase.Walking && guard > 800);
        // The walker keeps the chewing pose while the Blover's own disappear timer runs.
        for (var i = 0; i < 40 && blover.IsAlive; i++)
        {
            host.Advance();
            StepPlant(blover, host);
            StepZombie(walker, host);
        }
        Assert.Equal(300, blover.Health);
    }

    [Fact]
    public void Balloon_Flying_OnlyFlyingFlagsReach_TakeFlyingDamage20_PopThenWalkAfter117Ticks()
    {
        var host = new NullActorHost(0x149u);
        var z = SpawnZombie(host, "Z_17", 600f, 0, 20);
        Assert.Equal(BalloonComponent.StateFlying, z.State);
        Assert.True(z.Flying);
        Assert.Equal(25f, z.Altitude);
        Assert.Equal(20, z.FlyingHealth);
        Assert.Equal(20, z.FlyingMaxHealth);
        Assert.Equal(270, z.Health);
        Assert.Equal(ActorPhase.Walking, z.Phase); // FLYING is not a special ActorPhase
        Assert.True(z.ComponentOwnsWalk);
        Assert.True(z.ShadowAddsAltitude);
        Assert.True(z.BalloonFlyingRateFps > 0f);
        Assert.Equal(z.WalkRateFps, z.BalloonFlyingRateFps);

        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Flying));
        Assert.False(CombatEligibility.EffectedByDamage(z, (DamageRangeFlags)13)); // lobbed/squash: ground|submerged|dog
        Assert.True(CombatEligibility.EffectedByDamage(z, (DamageRangeFlags)127)); // cherry ladder 127 includes flying

        var speed = z.Speed;
        host.Advance();
        StepZombie(z, host);
        Assert.Equal(600f - speed, z.X, 3); // FLYING uses mVelX directly
        Assert.False(z.Falling); // no gravity before LandFlyer

        // A normal projectile is flags=1 so projectiles would not select this target; ApplyDamage
        // directly is the post-selection TakeDamage path. 20 damage spends the flying health only.
        var beforeHealth = z.Health;
        ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host);
        Assert.Equal(0, z.FlyingHealth);
        Assert.Equal(beforeHealth, z.Health);
        Assert.Equal(BalloonComponent.StatePopping, z.State);
        Assert.Equal(ActorPhase.BalloonPopping, z.Phase);
        Assert.True(z.Flying); // IsFlying() is true for FLYING or POPPING
        Assert.Equal(117, z.StateTimer);
        Assert.True(z.Falling); // non-pool row: HEIGHT_FALLING
        Assert.Contains("balloon_pop", host.Cues);
        Assert.Equal(25, z.JustGotShotCounter);

        // POPPING: the off-ground phase list (8142-8155) requires the OFF_GROUND bit; FLYING-only 2 fails.
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Flying));
        Assert.True(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.OffGround));
        Assert.False(CombatEligibility.EffectedByDamage(z, DamageRangeFlags.Ground));

        // 25 ticks of UpdateZombieFalling brings altitude 25 -> 0 and clears HEIGHT_FALLING.
        for (var i = 0; i < 25; i++) { host.Advance(); StepZombie(z, host); }
        Assert.Equal(0f, z.Altitude);
        Assert.False(z.Falling);
        Assert.True(z.Flying); // still POPPING
        Assert.Equal(BalloonComponent.StatePopping, z.State);
        Assert.Equal(117 - 25, z.StateTimer);
        var xDuringPop = z.X;
        host.Advance(); StepZombie(z, host);
        Assert.Equal(xDuringPop, z.X, 4); // anim_pop _ground velocity is 0

        for (var i = 0; i < 117 - 27; i++) { host.Advance(); StepZombie(z, host); }
        Assert.Equal(BalloonComponent.StatePopping, z.State);
        Assert.Equal(1, z.StateTimer);
        host.Advance(); StepZombie(z, host); // the 117th tick after LandFlyer
        Assert.Equal(BalloonComponent.StateWalking, z.State);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.Flying);
        Assert.False(z.ComponentOwnsWalk);
        Assert.Equal(0, z.StateTimer);
        Assert.Equal(270, z.Health);
        // StartWalkAnim(0) rerolled speed and picked anim_walk: the walker has released control.
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.Equal("anim_walk", z.WalkAnimation);
        Assert.True(z.WalkHardCutPending);
    }

    [Fact]
    public void Balloon_PoolRow_LandFlyerPopsThenDiesWithLootImmediately()
    {
        var host = new NullActorHost(0x14Au) { Terrain = TerrainKind.Fog };
        var z = SpawnZombie(host, "Z_17", 620f, 2, 30);
        Assert.True(host.IsWaterRow(2));
        Assert.Equal(270, z.Health);
        ActorSimulation.ApplyDamage(z, 20, DamageKind.Normal, host);
        Assert.Equal(BalloonComponent.StatePopping, z.State);
        Assert.Contains("balloon_pop", host.Cues);
        Assert.True(z.RemoveRequested);
        Assert.True(z.Phase is ActorPhase.Dead or ActorPhase.Dying);
        Assert.Contains(host.LootRequests, r => r.Reason == ZombieLootReason.DieWithLoot);
    }

    [Fact]
    public void Balloon_BlowingAway_Adds10PerTickThenDieWithLootWhenStaleIntXAbove850()
    {
        var host = new NullActorHost(0x14Bu);
        var z = SpawnZombie(host, "Z_17", 836f, 0, 40);
        z.BlowingAway = true;
        var speed = z.Speed;
        var guard = 0;
        while (!z.RemoveRequested && guard++ < 40)
        {
            var xBefore = z.X;
            host.Advance();
            StepZombie(z, host);
            if (z.RemoveRequested) break;
            Assert.Equal(xBefore - speed + 10f, z.X, 3); // walking left mVelX then the +10 push
            Assert.True(z.Flying); // still FLYING: Blover never damages
        }
        Assert.True(z.RemoveRequested);
        Assert.Equal(0, z.Health); // DieWithLoot (the exit, never HP damage) kills it
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Damaged);
        Assert.Equal(BalloonComponent.StateFlying, z.State);
        Assert.Contains(host.LootRequests, r => r.Reason == ZombieLootReason.DieWithLoot);
        Assert.True(guard > 1);
    }

    [Fact]
    public void Balloon_IceOnlyChills_FlyingBurnIs300TicksThenDieWithLoot()
    {
        var host = new NullActorHost(0x14Cu);
        var z = SpawnZombie(host, "Z_17", 600f, 0, 50);
        // CanBeFrozen false while FLYING (8074); CanBeChilled still true; ChillSpeedFactor 0.4.
        Assert.True(IceTrapRules.CanBeChilled(z));
        Assert.False(IceTrapRules.CanBeFrozen(z));
        Assert.True(ActorSimulation.ApplyChill(z, 2000, 0.4f));
        Assert.Equal(2000, z.ChilledTicks);
        Assert.Equal(0, z.IceTrapTicks);
        var x0 = z.X;
        host.Advance(); StepZombie(z, host);
        Assert.Equal(x0 - z.Speed * 0.4f, z.X, 3);
        Assert.Equal(20, z.FlyingHealth); // ice does not spend flying health on a flyer

        var z2 = SpawnZombie(host, "Z_17", 640f, 0, 51);
        ActorSimulation.ApplyBurn(z2, host);
        Assert.Equal(BalloonComponent.StateBurned, z2.State);
        Assert.Equal(300, z2.StateTimer);
        Assert.False(z2.Flying);
        Assert.False(z2.Falling);
        Assert.False(z2.ShadowAddsAltitude);
        Assert.Equal(0, z2.JustGotShotCounter);
        Assert.Equal(270, z2.Health);
        // R5-01: IsFlying() uses the shared PHASE_ZOMBIE_BURNED -> IsAlive=false, target/reburn rejected.
        Assert.False(z2.IsAlive);
        Assert.True(z2.IsBurnedPhase);
        Assert.Equal(300, z2.BurnedPhaseCounter);
        Assert.Contains(host.LootRequests, r => r.Handle == z2.Handle && r.Reason == ZombieLootReason.AshDeath);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.AshDeath);

        for (var i = 0; i < 299; i++) { host.Advance(); StepZombie(z2, host); }
        Assert.False(z2.RemoveRequested);
        Assert.Equal(1, z2.StateTimer);
        Assert.Equal(1, z2.BurnedPhaseCounter);
        host.Advance(); StepZombie(z2, host);
        Assert.True(z2.RemoveRequested);
        Assert.Contains(host.LootRequests, r => r.Handle == z2.Handle && r.Reason == ZombieLootReason.AshDeath);
        Assert.Single(host.LootRequests.Where(r => r.Handle == z2.Handle));
    }

    [Fact]
    public void Balloon_Preview_UsesOffBoardBranchIdle8to10_NoFlyingAndKeepsHealth20()
    {
        var host = new NullActorHost(0x14Du);
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_17"), 77, 123f, 77f, -1, 0, true, host, isPreview: true);
        Assert.True(preview.IsPreview);
        Assert.Equal(BalloonComponent.StateNormal, preview.State);
        Assert.False(preview.Flying);
        Assert.Equal(0f, preview.Altitude);
        Assert.Equal(20, preview.FlyingHealth);
        Assert.Equal(270, preview.MaxHealth);
        Assert.InRange(preview.IdleRateFps, 8f, 10f);
        Assert.Equal(preview.IdleRateFps, preview.BalloonFlyingRateFps);
        Assert.Equal("anim_idle", preview.IdleAnimation);
        Assert.False(preview.Variant); // Balloon switch clears mVariant
    }
}
