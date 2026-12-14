using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r7 zombie loop timing: Reanimation::Update/GetFrameTime uses mAnimTime over
/// mFrameCount-1 intervals for REANIM_LOOP. The walker must follow that frame time
/// (no FrameCount-th held last frame and no reused final _ground delta).
/// </summary>
public class ZombieR7Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void WalkLoop_FollowsSourceFrameTime_NoHeldLastFrameOrRepeatedFinalDelta()
    {
        var catalog = Catalog;
        var definition = catalog.GetZombie(0);
        var walk = definition.Walk!;
        var host = new Host(4242);
        var zombie = ActorSimulation.Spawn(catalog, definition, 1, 700f, 280f, 2, 0, true, host);
        var ground = walk.GroundFor(zombie.WalkAnimation);
        var rate = zombie.WalkRateFps;
        Assert.True(rate > 0f);
        var span = walk.FrameCount - 1f;
        var stepPerTick = rate / 100f * (span / walk.FrameCount);
        var periodTicks = walk.FrameCount / (double)rate * 100d;
        var totalTicks = (int)Math.Ceiling(periodTicks * 2.2);
        var beforeCounts = new int[walk.FrameCount];
        var prevPosition = zombie.WalkLocalFrame;
        var wraps = 0;
        var firstWrapTick = -1;
        var maxStepError = 0f;
        var maxDeltaError = 0f;
        var periodInt = (int)Math.Round(periodTicks);
        int[]? firstLoopCounts = null;

        for (var i = 1; i <= totalTicks; i++)
        {
            host.Tick = i;
            var before = zombie.WalkFrame;
            var xBefore = zombie.X;
            ActorSimulation.Step(zombie, host);

            // WalkFrame is the pre-tick GetFrameTime 'before' index: never the held EndFrame.
            Assert.InRange(before, 0, walk.FrameCount - 2);
            beforeCounts[before]++;
            if (i == periodInt) firstLoopCounts = (int[])beforeCounts.Clone();
            var expectedDelta = -(ground[before + 1] - ground[before]) * walk.PixelsPerUnit * (rate / 100f);
            maxDeltaError = MathF.Max(maxDeltaError, MathF.Abs((zombie.X - xBefore) - expectedDelta));

            var position = zombie.WalkLocalFrame;
            var step = position - prevPosition;
            if (step < 0f)
            {
                step += span;
                wraps++;
                if (firstWrapTick < 0) firstWrapTick = i;
            }
            maxStepError = MathF.Max(maxStepError, MathF.Abs(step - stepPerTick));
            Assert.InRange(position, 0f, span - 0.0001f);
            prevPosition = position;
        }

        Assert.True(maxDeltaError < 0.0005f, $"per-tick _ground delta error {maxDeltaError}");
        Assert.True(maxStepError < 0.001f, $"frame-position step error {maxStepError} (expected {stepPerTick})");
        Assert.InRange(wraps, 2, 3);
        Assert.InRange(firstWrapTick, (int)Math.Floor(periodTicks) - 1, (int)Math.Ceiling(periodTicks) + 1);

        // Every one of the FrameCount-1 source intervals is played; EndFrame is only the
        // interpolation target of the final interval and is never a held 'before' frame.
        for (var frame = 0; frame < walk.FrameCount - 1; frame++)
            Assert.True(beforeCounts[frame] > 0, $"frame interval {frame} was never played");
        Assert.Equal(0, beforeCounts[walk.FrameCount - 1]);
        Assert.Equal(totalTicks, beforeCounts.Sum());

        // One full loop spreads the 100 Hz ticks evenly over all FrameCount-1 intervals
        // (~7.3 ticks each for this seed); the old FrameCount-step cursor skipped an
        // interval and held the EndFrame for a whole extra interval instead.
        Assert.NotNull(firstLoopCounts);
        var perInterval = periodInt / (double)(walk.FrameCount - 1);
        Assert.All(firstLoopCounts!.Take(walk.FrameCount - 1),
            count => Assert.InRange(count, perInterval - 1.5d, perInterval + 1.5d));
        Assert.Equal(0, firstLoopCounts[walk.FrameCount - 1]);
    }

    [Fact]
    public void IdleClipSpans_AndWalkSpans_MatchZ01SourceAnimations()
    {
        var zombie = Catalog.GetZombie(0);
        var idle = zombie.Idle!;
        Assert.Equal("anim_idle", idle.Animation);
        Assert.Equal("anim_idle2", idle.VariantAnimation);
        Assert.Equal(0.75f, idle.VariantChance, 3);
        Assert.Equal(12f, idle.AnimationRateMin, 3);
        Assert.Equal(18f, idle.AnimationRateMax, 3);
        Assert.Equal(12f, idle.VariantRateMin, 3);
        Assert.Equal(24f, idle.VariantRateMax, 3);
        Assert.Equal(0.99f, idle.StartTimeMax, 3);
        Assert.Equal("anim_walk", zombie.Walk!.Animation);
        Assert.Equal("anim_walk2", zombie.Walk.AlternativeAnimation);
        Assert.Equal(47, zombie.Walk.FrameCount);
        Assert.Equal(47, zombie.Walk.GroundX.Count);
        Assert.Equal(47, zombie.Walk.AlternativeGroundX.Count);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public float GetRowY(int row) => 80f + row * 100f - 40f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}
