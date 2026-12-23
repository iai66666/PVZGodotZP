using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// R160 W4 Z_20 ZOMBIE_YETI replay contract (PvZ-Portable Zombie.cpp 284-289/4061-4072/
/// 1191-1198/5081-5109/5974-5975/6670-6680/8999-9002/9179-9181/9488-9493/7290-7320/2645-2648).
/// Pure rules + data + actor simulation only; the real-window replay profile/preview/yeti
/// display probe is R160World4YetiReplayProbe.
/// </summary>
public class W4YetiReplayR160Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class YetiHost : NullActorHost
    {
        public YetiHost(uint seed = 0x160u) : base(seed) { Terrain = TerrainKind.Fog; IsNight = true; }
    }

    private static ActorInstance Spawn(YetiHost host, string id, float x, int row, long handle)
    {
        var actor = ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, x, 0f, row, 0, true, host);
        host.Zombies.Add(actor);
        return actor;
    }

    private static void Tick(YetiHost host, params ActorInstance[] actors)
    {
        host.Advance();
        for (var i = 0; i < actors.Length; i++) ActorSimulation.Step(actors[i], host);
    }

    [Fact]
    public void Data_Yeti_IsImplementedWithOriginalInitializeWalkReanimDamageDeathShadow()
    {
        var c = Catalog.Get("Z_20");
        Assert.Equal(ActorImplementationStatus.Implemented, c.Status);
        Assert.Equal("Z_20", c.Id);
        Assert.Equal("ZOMBIE_YETI", c.LegacyId);
        Assert.Equal(19, c.LegacyIndex);
        Assert.Equal(1350, c.Health);
        Assert.Equal(0.4f, c.Speed);
        Assert.NotNull(c.Yeti);
        Assert.Equal(0.4f, c.Yeti!.WalkSpeed);
        Assert.Equal(0.8f, c.Yeti.RunningSpeed);
        Assert.Equal(1500, c.Yeti.PhaseCounterMin);
        Assert.Equal(2000, c.Yeti.PhaseCounterMax);
        Assert.Equal(91, c.Yeti.RunningState);
        Assert.Contains("yeti", c.Components.Select(x => x.Type));
        var walker = c.FindComponent("walker")!;
        Assert.Equal(0.4f, walker.GetFloat("speedMin", 0f));
        Assert.Equal(0.4f, walker.GetFloat("speedMax", 0f));
        Assert.Equal(4, walker.GetInt("eatDamage", 0));
        Assert.Equal(4, walker.GetInt("eatIntervalTicks", 0));
        Assert.Equal(20f, c.EatAnimationRateFps);

        Assert.Equal(36f, c.Melee!.BodyLeft);
        Assert.Equal(42f, c.Melee.BodyWidth);
        Assert.Equal(20f, c.Melee.AttackLeft);
        Assert.Equal(50f, c.Melee.AttackWidth);
        Assert.Equal(120f, c.Melee.Width);

        var walk = c.Walk!;
        Assert.Equal("anim_walk", walk.Animation);
        Assert.Equal("", walk.AlternativeAnimation);
        Assert.Equal(15, walk.StartFrame);
        Assert.Equal(48, walk.EndFrame);
        Assert.Equal(34, walk.FrameCount);
        Assert.Equal(34, walk.GroundX.Count);
        Assert.Equal(-103.80000305175781f, walk.GroundX[0], 4);
        Assert.Equal(-97.5f, walk.GroundX[1], 3);
        Assert.Equal(-26.799999237060547f, walk.GroundX[22], 4); // frame 37
        Assert.Equal(-26.799999237060547f, walk.GroundX[23], 4); // frame 38 inherits x
        Assert.Equal(-26.799999237060547f, walk.GroundX[24], 4); // frame 39 inherits x
        Assert.Equal(-22.5f, walk.GroundX[25], 3); // frame 40
        Assert.Equal(11.800000190734863f, walk.GroundX[^1], 4);
        Assert.Equal(115.60000324249268f, walk.Distance, 3);
        Assert.Equal(walk.Scale, walk.PixelsPerUnit, 4);
        // UpdateAnimSpeed 6697: mVelX*(frameCount/distance)*47 for the two fixed Yeti speeds.
        Assert.Equal(5.5294f, walk.AnimRateFps(0.4f, "anim_walk"), 3);
        Assert.Equal(11.0588f, walk.AnimRateFps(0.8f, "anim_walk"), 3);

        var idle = c.Idle!;
        Assert.Equal("anim_idle", idle.Animation);
        Assert.Equal("", idle.VariantAnimation);
        Assert.Equal(12f, idle.AnimationRateMin);
        Assert.Equal(18f, idle.AnimationRateMax);
        Assert.Equal(0.99f, idle.StartTimeMax);

        var reanim = c.Reanim!;
        Assert.Equal("Zombie_yeti", reanim.Body);
        Assert.Equal("", reanim.Head);
        Assert.Equal("anim_idle", reanim.BodyIdle);
        Assert.Equal("anim_walk", reanim.Walk);
        Assert.Equal("anim_eat", reanim.Eat);
        Assert.Equal(29, reanim.EatFrameCount);
        Assert.Equal("anim_death", reanim.Death);
        Assert.Empty(reanim.HiddenTracks);
        Assert.Empty(reanim.VisibleTracks);
        Assert.Equal(1f, reanim.ScaleX);
        Assert.Equal(1f, reanim.ScaleY);
        Assert.Null(c.Attachment);

        var ds = c.DamageStates!;
        Assert.Equal(2, ds.ArmNumerator);
        Assert.Equal(3, ds.ArmDenominator);
        Assert.Equal(1, ds.HeadNumerator);
        Assert.Equal(3, ds.HeadDenominator);
        Assert.Equal("Zombie_outerarm_hand", ds.ArmTrack);
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, ds.ArmHideTracks.ToArray());
        Assert.Equal("Zombie_yeti_outerarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_YETI_OUTERARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue" }, ds.HeadHidePrefixes.ToArray());
        Assert.Equal("zombie_died", ds.SoundCue);
        Assert.Equal("particles/ZombieYetiHead.png", ds.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_yeti_outerarm_hand.png", ds.ArmParticle!.Image);
        Assert.Equal(180, ds.HeadParticle.DurationTicks);
        Assert.Equal(60, ds.ArmParticle.DurationTicks);
        Assert.Empty(ds.HeadParticleExtras);
        Assert.Empty(ds.ArmExtraImageOverrides);

        var death = c.Death!;
        Assert.Equal("anim_death", death.Animation);
        Assert.Equal(27, death.AnimationFrames);
        Assert.Equal("", death.AlternativeAnimation);
        Assert.Equal("", death.WaterAnimation);
        Assert.Equal(14f, death.RateMin);
        Assert.Equal(14f, death.RateMax);
        Assert.Equal(0.68f, death.FallingSoundTime);
        Assert.Equal(100, death.HoldTicks);
        Assert.Equal(10, death.PoolHoldTicks);
        Assert.Equal("zombie_falling", death.FallingSoundCue);

        Assert.Null(c.SwimWalk);
        Assert.Equal(15f, c.VisualRootOffset!.X);
        Assert.Equal(-28f, c.VisualRootOffset.Y);
        var shadow = c.Shadow!;
        Assert.Equal("ground", shadow.Layer);
        Assert.Equal("plantshadow.png", shadow.Texture);
        Assert.Equal("plantshadow2.png", shadow.NightTexture);
        Assert.Equal(-12f, shadow.OffsetX);
        Assert.Equal(5f, shadow.BackwardsOffsetX!.Value);
        Assert.Equal(120f, shadow.OffsetY);
        Assert.Equal(523f, c.GroundShadowWorldX(520f));
        Assert.Equal(540f, c.GroundShadowWorldX(520f, true));
        Assert.Equal(132f, c.GroundShadowWorldY(40f));
        Assert.NotNull(c.MowerSquash);
        Assert.Equal("particles/ZombieYetiHead.png", c.MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_yeti_outerarm_hand.png", c.MowerSquash.ArmParticle!.Image);
        Assert.Equal(0.2f, c.Appearance!.VariantChance, 3);
    }

    [Fact]
    public void Spawn_Yeti_HasSourceHealthPhaseRollNormalSpeedAndUnmirroredRects()
    {
        var host = new YetiHost(0x1601u);
        var a = Spawn(host, "Z_20", 600f, 4, 1);
        Assert.Equal(1350, a.Health);
        Assert.Equal(0, a.State);
        Assert.InRange(a.StateTimer, 1500, 2000);
        Assert.True(a.HasObject);
        Assert.False(a.WalkReverse);
        Assert.Equal(0.4f, a.Speed, 3);
        Assert.Equal("anim_walk", a.WalkAnimation);
        Assert.Equal(a.Definition.Walk!.AnimRateFps(0.4f, "anim_walk"), a.WalkRateFps, 3);
        Assert.Equal(0, a.WalkFrame);
        Assert.Equal(1f, a.ZombieScale);
        Assert.False(ZombieAttackRules.IsWalkingBackwards(a));
        var body = ZombieBodySpan.From(a);
        Assert.Equal(36f, body.Left);
        Assert.Equal(42f, body.Width);
        Assert.Equal(78f, body.Right);
        var attack = ZombieAttackRules.GetWorldAttackSpan(a);
        var mx = MathF.Truncate(a.X);
        Assert.Equal(mx + 20f, attack.Left);
        Assert.Equal(mx + 70f, attack.Right);
        Assert.Equal(a.Definition.Walk.AnimRateFps(0.4f, "anim_walk"), a.WalkRateFps, 3);
        // Fixed PickRandomSpeed branches never touch the shared RNG.
        var walker = a.GetComponent<WalkerComponent>()!;
        var hash = host.Rng.StateHash();
        walker.RerollSpeed(a, host);
        Assert.Equal(0.4f, a.Speed, 3);
        Assert.Equal(hash, host.Rng.StateHash());
    }

    [Fact]
    public void Preview_Yeti_ConsumesIdleRollsBeforePhaseCounterAndKeepsHasObject()
    {
        var host = new YetiHost(0x1602u);
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_20"), 7, 600f, 0f, 4, 0, false, host, isPreview: true);
        Assert.True(preview.IsPreview);
        Assert.Equal(0, preview.State);
        Assert.True(preview.HasObject);
        Assert.InRange(preview.StateTimer, 1500, 2000);
        Assert.Equal(0.4f, preview.Speed, 3);
        Assert.False(ZombieAttackRules.IsWalkingBackwards(preview));
        // Replay the exact shared-RNG order of this pinned preview Spawn (no x roll):
        // AddZombieInRow variant Rand(5), groan Rand(101), LoadReanim Rand(4) + rate +
        // start time (ChooseIdle), then the YETI switch RandRangeInt(1500,2000) AFTER them.
        // (Before the r160 AfterIdleChoice hook the timer drew first, swapping these tokens.)
        var ctl = new Mt19937(0x1602u);
        var variantRoll = ctl.NextBelow(5);
        var groanRoll = ctl.NextBelow(101);
        var idleVariantRoll = ctl.NextBelow(4);
        var rate = 12f + (float)ctl.NextFloatRange(6f);
        var start = (float)ctl.NextFloatRange(0.99f);
        var timer = 1500 + ctl.NextBelow(501);
        Assert.Equal(variantRoll == 0, preview.Variant);
        Assert.Equal(400 + groanRoll, preview.GroanCounter);
        Assert.InRange(idleVariantRoll, 0, 3);
        Assert.Equal(rate, preview.IdleRateFps, 3);
        Assert.Equal(start, preview.IdleStartNormalized, 4);
        Assert.Equal(timer, preview.StateTimer);
        Assert.Equal("anim_idle", preview.IdleAnimation);
        Assert.Equal(ctl.StateHash(), host.Rng.StateHash());
        // A preview never ticks its phase timer and never starts running.
        preview.StateTimer = 0;
        host.Advance();
        ActorSimulation.Step(preview, host);
        Assert.Equal(0, preview.State);
        Assert.True(preview.HasObject);
    }

    [Fact]
    public void UpdateYeti_TimerDecrementsThenRunsAtTickEqualInitialCounter_FixedSpeedDirectionAndMirror()
    {
        var host = new YetiHost(0x1603u);
        var a = Spawn(host, "Z_20", 640f, 4, 11);
        var start = a.StateTimer;
        var x0 = a.X;
        Tick(host, a);
        Assert.Equal(0, a.State);
        Assert.Equal(start - 1, a.StateTimer);
        Assert.True(a.X < x0, "normal Yeti walks left with mVelX .4");
        for (var i = 1; i < start - 1; i++) Tick(host, a);
        Assert.Equal(0, a.State);
        Assert.Equal(1, a.StateTimer);
        Assert.True(a.HasObject);
        var before = a.X;
        Tick(host, a);
        Assert.Equal(91, a.State);
        Assert.Equal(0, a.StateTimer);
        Assert.False(a.HasObject);
        Assert.True(a.WalkReverse);
        Assert.Equal(0.8f, a.Speed, 3);
        Assert.True(a.X > before, "PHASE_YETI_RUNNING: IsWalkingBackwards -> mPosX += aSpeed (right)");
        Assert.Equal(a.Definition.Walk!.AnimRateFps(0.8f, "anim_walk"), a.WalkRateFps, 3);
        Assert.True(ZombieAttackRules.IsWalkingBackwards(a));
        var body = ZombieBodySpan.From(a);
        Assert.Equal(42f, body.Left); // 120 - 36 - 42
        Assert.Equal(42f, body.Width);
        Assert.Equal(84f, body.Right);
        var attack = ZombieAttackRules.GetWorldAttackSpan(a);
        var mx = MathF.Truncate(a.X);
        Assert.Equal(mx + 50f, attack.Left); // 120 - 20 - 50
        Assert.Equal(mx + 100f, attack.Right);
        // DrawShadow Yeti branch: +20 (IsWalkingBackwards) instead of +3, Y +20 folded into data.
        Assert.Equal(a.X + 20f, a.Definition.GroundShadowWorldX(a.X, true));
        Assert.Equal(a.X + 3f, a.Definition.GroundShadowWorldX(a.X, false));
        Assert.Equal(a.Y + 92f, a.Definition.GroundShadowWorldY(a.Y));
        var hash = host.Rng.StateHash();
        a.GetComponent<WalkerComponent>()!.RerollSpeed(a, host);
        Assert.Equal(0.8f, a.Speed, 3);
        Assert.Equal(hash, host.Rng.StateHash());
        var x1 = a.X;
        for (var i = 0; i < 5; i++) Tick(host, a);
        Assert.True(a.X > x1);
        Assert.Equal(91, a.State);
    }

    [Fact]
    public void UpdateYeti_EarlyReturns_MindControlledAndHeadDroppedNeverStartRunning()
    {
        var host = new YetiHost(0x1604u);
        var mc = Spawn(host, "Z_20", 600f, 4, 21);
        Assert.True(ActorSimulation.StartMindControlled(mc, host));
        mc.StateTimer = 0;
        Tick(host, mc);
        Assert.Equal(0, mc.State);
        Assert.True(mc.HasObject);

        var host2 = new YetiHost(0x1605u);
        var headless = Spawn(host2, "Z_20", 600f, 4, 22);
        Assert.False(ActorSimulation.ApplyDamage(headless, 902, DamageKind.Normal, host2));
        Assert.True(headless.HeadDropped);
        Assert.Equal(448, headless.Health);
        headless.StateTimer = 0;
        Tick(host2, headless);
        Assert.Equal(0, headless.State);
        Assert.True(headless.HasObject);
    }

    [Fact]
    public void Damage_DropsArmThenHeadParticleThenDeath14FpsAndFallingCue068()
    {
        var host = new YetiHost(0x1606u);
        var a = Spawn(host, "Z_20", 640f, 4, 31);
        Assert.False(ActorSimulation.ApplyDamage(a, 451, DamageKind.Normal, host));
        Assert.Equal(899, a.Health);
        Assert.True(a.ArmDropped);
        Assert.False(a.HeadDropped);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.Empty(host.LootRequests);
        Assert.False(ActorSimulation.ApplyDamage(a, 450, DamageKind.Normal, host));
        Assert.Equal(449, a.Health);
        Assert.True(a.HeadDropped);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Single(host.LootRequests); // DropHead -> DropLoot(head threshold), once per life
        Assert.Equal(a.Definition.DamageStates!.SoundCue, host.Cues.Last());

        Assert.True(ActorSimulation.ApplyDamage(a, 10000, DamageKind.Normal, host));
        Assert.Equal(0, a.Health);
        Assert.Equal(ActorPhase.Dying, a.Phase);
        Assert.True(a.DeathStarted);
        Assert.Equal("anim_death", a.DeathAnimation);
        Assert.Equal(14f, a.DeathRateFps);
        Assert.Equal(27, a.Definition.Death!.AnimationFrames);
        Assert.Equal((int)MathF.Ceiling(27f / 14f * 100f), a.DeathAnimationTicks);
        Assert.Equal(193, a.DeathAnimationTicks);
        Assert.Single(host.LootRequests); // sticky mDroppedLoot: no second request
        Assert.DoesNotContain(host.Cues, cue => cue == "zombie_falling");

        var fallTick = -1;
        var deathTicks = 0;
        while (deathTicks++ < 250) { Tick(host, a); if (a.FallingSoundTriggered) { fallTick = deathTicks; break; } }
        Assert.True(a.FallingSoundTriggered);
        Assert.Contains("zombie_falling", host.Cues);
        // normalized mAnimTime advances 14*0.01/27 per tick; the 0.68 interval is first tested
        // at the start of tick 133 (after 132 updates of 0.005185...).
        Assert.Equal(133, fallTick);
        var guard = 0;
        while (!a.RemoveRequested && guard++ < 500) Tick(host, a);
        Assert.True(a.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, a.Phase);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died);
    }

    [Fact]
    public void StreetPreview_YetiOnlyCountsOnStormyReplay_Capacity18HasOneYetiAndOneDucky()
    {
        var data = Data;
        var level = data.Levels.First(l => l.Definition.Id == "4-10");
        var def = level.Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var first = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(20261213u));
        Assert.Equal(20, first.Count);
        var yetiType = data.GetZombie(19).TypeIndex;
        Assert.Equal(19, yetiType);
        Assert.All(first, wave => Assert.DoesNotContain(yetiType, wave));
        var firstPreview = StreetPreviewInterpreter.Interpret(def.Intro!.StreetZombies!, plan.Waves, data,
            20261213u, first, poolStage: true, isStormyNight: false);
        Assert.Equal(18, firstPreview.Capacity);
        Assert.DoesNotContain("Z_20", firstPreview.ActorIds);
        Assert.DoesNotContain(firstPreview.CandidateTypeIndices, t => t == yetiType);

        var replay = WaveReplayRules.BuildFinishedAdventureStormySchedule(plan.Waves, data);
        Assert.Equal(30, replay.WaveCount);
        var composed = WaveBudgetComposer.ComposeSchedule(replay, data, new Mt19937(20261213u));
        Assert.Equal(30, composed.Count);
        Assert.Equal(1, composed[15].Count(t => t == yetiType));
        for (var i = 0; i < 30; i++) if (i != 15) Assert.DoesNotContain(yetiType, composed[i]);
        var preview = StreetPreviewInterpreter.Interpret(def.Intro.StreetZombies!, replay, data,
            20261213u, composed, poolStage: true, isStormyNight: true);
        Assert.Equal(18, preview.Capacity);
        // Source clamp(floor(count*capacity/total), 1, count) per type has no global cap:
        // the replay's extra Yeti type makes the clamped sum 19 even though capacity is 18.
        Assert.Equal(19, preview.Count);
        Assert.Equal(1, preview.Entries.Single(e => e.ActorId == "Z_20").Count);
        Assert.Equal(1, preview.Entries.Single(e => e.ActorId == "Z_11").Count);
        Assert.Equal(1, preview.ActorIds.Count(id => id == "Z_20"));
        Assert.Equal(1, preview.ActorIds.Count(id => id == "Z_11"));
        // The same replay stream is skipped entirely without a Stormy stage (CutScene 524-527).
        var nonStormy = StreetPreviewInterpreter.Interpret(def.Intro.StreetZombies!, replay, data,
            20261213u, composed, poolStage: true, isStormyNight: false);
        Assert.DoesNotContain("Z_20", nonStormy.ActorIds);
        Assert.DoesNotContain(nonStormy.CandidateTypeIndices, t => t == yetiType);
    }

    [Fact]
    public void StormyReplaySchedule_SawYetiCarry_SuppressesIndex15YetiAndPreview_ThenNextBoardRecovers()
    {
        var data = Data;
        var level = data.Levels.First(l => l.Definition.Id == "4-10");
        var def = level.Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var yetiType = data.GetZombie(19).TypeIndex;

        var withYeti = WaveReplayRules.BuildFinishedAdventureStormySchedule(plan.Waves, data, sawYeti: false);
        var suppressed = WaveReplayRules.BuildFinishedAdventureStormySchedule(plan.Waves, data, sawYeti: true);
        Assert.Equal(30, suppressed.WaveCount);
        Assert.Equal(withYeti.Flags.ToArray(), suppressed.Flags.ToArray());
        Assert.Equal(3.0, suppressed.Points!.PointMultiplier);
        Assert.Equal(30, suppressed.Points.Budgets.Count);
        // Board.cpp 1222 PickZombieWaves runs before 1227 mSawYeti=false; 728-733 guards the
        // index15 YETI on !mSawYeti. The carry board is the plain 30-wave replay (same flags).
        Assert.Equal(-1, suppressed.Points.IntroducedZombieTypeIndex);
        Assert.False(suppressed.Points.AddIntroducedAtHalf);
        Assert.Equal(-1, suppressed.Points.Budgets[15].IntroZombieTypeIndex);
        Assert.DoesNotContain(yetiType, suppressed.Points.Budgets[15].ForcedZombieTypeIndices);
        Assert.Equal(21, suppressed.Points.Budgets[15].SpendBudget);
        Assert.Equal(17, withYeti.Points!.Budgets[15].SpendBudget);
        Assert.Contains(yetiType, withYeti.Points.Budgets[15].ForcedZombieTypeIndices);

        var composed = WaveBudgetComposer.ComposeSchedule(suppressed, data, new Mt19937(20261213u));
        var plain = WaveReplayRules.BuildFinishedAdventureSchedule(plan.Waves, data);
        var plainComposed = WaveBudgetComposer.ComposeSchedule(plain, data, new Mt19937(20261213u));
        Assert.Equal(30, composed.Count);
        Assert.All(composed, wave => Assert.DoesNotContain(yetiType, wave));
        for (var w = 0; w < 30; w++) Assert.Equal(plainComposed[w], composed[w]);

        var preview = StreetPreviewInterpreter.Interpret(def.Intro!.StreetZombies!, suppressed, data,
            20261213u, composed, poolStage: true, isStormyNight: true);
        Assert.Equal(18, preview.Capacity);
        Assert.DoesNotContain("Z_20", preview.ActorIds);
        Assert.DoesNotContain(preview.CandidateTypeIndices, t => t == yetiType);
        Assert.Equal(0, preview.Entries.Single(e => e.ActorId == "Z_20").Count);
        Assert.Equal(1, preview.Entries.Single(e => e.ActorId == "Z_11").Count);

        // The carry is one-shot: Board::InitZombieWaves 1227 clears mSawYeti after the pick; a
        // further restart whose board killed no Yeti (KilledYeti=false) recovers the index15 Yeti.
        var next = WaveReplayRules.BuildFinishedAdventureStormySchedule(plan.Waves, data, sawYeti: false);
        var nextComposed = WaveBudgetComposer.ComposeSchedule(next, data, new Mt19937(20261213u));
        Assert.Equal(1, nextComposed[15].Count(t => t == yetiType));
        for (var w = 0; w < 30; w++) if (w != 15) Assert.DoesNotContain(yetiType, nextComposed[w]);
        var nextPreview = StreetPreviewInterpreter.Interpret(def.Intro.StreetZombies!, next, data,
            20261213u, nextComposed, poolStage: true, isStormyNight: true);
        Assert.Equal(1, nextPreview.Entries.Single(e => e.ActorId == "Z_20").Count);
        Assert.Contains("Z_20", nextPreview.ActorIds);
    }

    [Fact]
    public void YetiProfileGate_CanSpawnYetis_NeedsAdventureFinishedAndLevelAtLeastYetiStartingLevel()
    {
        var data = Data;
        var yeti = data.Zombies.Single(z => z.Id == "ZOMBIE_YETI");
        Assert.Equal(40, yeti.StartingLevel);
        Assert.True(StormyNightRules.CanSpawnYetis(true, 40));
        Assert.True(StormyNightRules.CanSpawnYetis(true, 41));
        Assert.False(StormyNightRules.CanSpawnYetis(true, 39));
        Assert.False(StormyNightRules.CanSpawnYetis(false, 40));
        Assert.Equal(yeti.StartingLevel, data.GetZombie(19).StartingLevel);
    }

    [Fact]
    public void RunningYeti_MindControlled_StillMovesRight_AndBoardEdgeUsesDieNoLoot()
    {
        // R3-02: source IsWalkingBackwards 5081-5109 first line mMindControlled -> true, so a
        // mind-controlled PHASE_YETI_RUNNING Yeti keeps walking right (OR semantics; the port's
        // old WalkReverse XOR MindControlled double-reversed it to the left).
        var host = new YetiHost(0x1607u);
        var a = Spawn(host, "Z_20", 500f, 4, 41);
        a.StateTimer = 1;
        Tick(host, a);
        Assert.Equal(91, a.State);
        Assert.False(a.HasObject);
        Assert.True(a.WalkReverse);
        Assert.True(ZombieAttackRules.IsWalkingBackwards(a));
        Assert.True(ActorSimulation.StartMindControlled(a, host));
        Assert.True(a.MindControlled);
        Assert.True(ZombieAttackRules.IsWalkingBackwards(a));
        var x0 = a.X;
        Tick(host, a);
        Assert.Equal(91, a.State);
        Assert.True(a.X > x0, "mind-controlled running Yeti must move right, not double-reverse left");

        // R3-01: CheckForBoardEdge 4544-4550 -> DieNoLoot for every IsWalkingBackwards actor,
        // no ZombieLootRequested/loot RNG. Running Yeti (MC or not) and MC ordinary/Digger all
        // use the same branch (ordinary+Digger covered in W4SplitStarDiggerR150Tests).
        a.X = 851f;
        a.GroanCounter = int.MaxValue;
        var rng = host.Rng.StateHash();
        var loot = host.LootRequests.Count;
        Tick(host, a);
        Assert.True(a.RemoveRequested);
        Assert.False(a.IsAlive);
        Assert.Equal(loot, host.LootRequests.Count);
        Assert.Equal(rng, host.Rng.StateHash());
    }
}
