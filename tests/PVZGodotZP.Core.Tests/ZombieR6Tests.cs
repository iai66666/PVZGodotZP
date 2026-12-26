using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>source-r6 zombie gait re-roll and LawnMoweredZombie squash contract.</summary>
public class ZombieR6Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void MowerSquash_UsesTheLawnMoweredZombieLocatorTrack()
    {
        var zombie = Catalog.GetZombie(0);
        var mower = zombie.MowerSquash;
        Assert.NotNull(mower);
        Assert.Equal(8f, mower!.RateFps, 3);
        // source-r13: 101 float32 Reanimation::Update calls until mLoopCount>0, at 2 calls
        // per 100 Hz tick (EffectSystem::Update auto + Zombie::UpdateReanim manual) -> the
        // 101st call at the start of T+51, removal in that same tick.
        Assert.Equal(101, mower.UpdateTicks);
        Assert.Equal(51, mower.DurationTicks);
        Assert.Equal(8, mower.Frames.Count);
        Assert.NotNull(mower.HeadParticle);
        Assert.NotNull(mower.ArmParticle);
        Assert.Equal(190f, mower.HeadParticle!.LaunchAngleMin, 3);
        Assert.Equal(220f, mower.HeadParticle.LaunchAngleMax, 3);
        Assert.Equal(0f, mower.HeadParticle.GroundOffsetY, 3);
        Assert.Equal(0.3f, mower.HeadParticle.SpinSpeedStopAt, 3);
        Assert.Equal(190f, mower.ArmParticle!.LaunchAngleMin, 3);
        Assert.Equal(3.4f, mower.ArmParticle.LaunchSpeed, 3);
        Assert.Equal(15f, mower.ArmParticle.CollisionSpinMin, 3);
        Assert.Equal(30f, mower.ArmParticle.EmitterOffsetX, 3);
        Assert.Equal(0f, mower.ArmParticle.GroundOffsetY, 3);
        // Raw locator keyframes from compiled/reanim/LawnMoweredZombie.reanim.compiled.
        Assert.Equal(0f, mower.Frames[0].X, 3);
        Assert.Equal(1.001f, mower.Frames[0].Sx, 3);
        Assert.Equal(97.8f, mower.Frames[3].Kx, 2);
        Assert.Equal(0.815f, mower.Frames[4].Sx, 3);
        Assert.Equal(0.263f, mower.Frames[7].Sx, 3);
        Assert.Equal(1.042f, mower.Frames[7].Sy, 3);
        Assert.Equal(184.9f, mower.Frames[7].X, 2);
        Assert.Equal(119.8f, mower.Frames[7].Y, 2);

        var mid = mower.FrameAt(3.5f);
        Assert.Equal((1.0f + 0.815f) / 2f, mid.Sx, 3);
        Assert.Equal(97.8f, mid.Kx, 2);
        Assert.Equal(0.263f, mower.FrameAt(99f).Sx, 3); // hold the last frame at the end
    }

    [Fact]
    public void MowerDamage_StartsSquashAndRemovesAtT51_WithTwoOverlayUpdatesPerTick()
    {
        var host = new Host(77);
        var zombie = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 1, 700f, 280f, 2, 0, true, host);
        for (var i = 0; i < 10; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }

        Assert.True(ActorSimulation.ApplyDamage(zombie, 1800, DamageKind.Mower, host));
        Assert.True(zombie.MowerSquashStarted);
        Assert.False(zombie.DeathStarted);
        Assert.False(zombie.ArmDropped);
        Assert.False(zombie.HeadDropped);
        Assert.Equal(ActorPhase.Dying, zombie.Phase);
        Assert.Equal(0, zombie.Health);
        Assert.Equal(0f, zombie.MowerSquashFrame, 3);
        Assert.Equal(0, zombie.MowerSquashUpdates);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == 1);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);

        // source-r13: MowDown leaves the overlay mIsAttachment=false. EffectSystem::Update
        // auto-updates it at tick start and Zombie::UpdateReanim updates it again at tick
        // end => two Reanimation::Update calls per 100 Hz tick. T+1..T+50 = 100 calls:
        // mAnimTime .99999934 (<1). The 101st call at the start of T+51 sets mLoopCount=1,
        // then the same tick's UpdateMowered drops head/arm and DieWithLoot removes it.
        var expectedTime = 0f;
        for (var tick = 1; tick <= 50; tick++)
        {
            var xBefore = zombie.X;
            var walkBefore = zombie.WalkLocalFrame;
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            Assert.False(zombie.RemoveRequested);
            Assert.Equal(tick, zombie.MowerSquashTicks);
            Assert.Equal(tick * 2, zombie.MowerSquashUpdates);
            expectedTime += 0.01f;
            expectedTime += 0.01f;
            // Reanimation::Update: mAnimTime += rate*0.01f/frameCount, float32 accumulation.
            Assert.Equal(MathF.Min(1f, expectedTime), zombie.MowerAnimTime, 5);
            // GetFrameTime for PLAY_ONCE_AND_HOLD uses FrameCount-1 = 7 intervals.
            Assert.Equal(MathF.Min(1f, expectedTime) * 7f, zombie.MowerSquashFrame, 3);
            // The body reanim is an attachment: it keeps walking once per tick (0x52C310);
            // world X does not move.
            Assert.Equal(xBefore, zombie.X, 3);
            Assert.NotEqual(walkBefore, zombie.WalkLocalFrame);
            Assert.False(zombie.ArmDropped);
            Assert.False(zombie.HeadDropped);
            Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);
        }

        Assert.Equal(100, zombie.MowerSquashUpdates);
        Assert.True(expectedTime < 1f);
        Assert.Equal(0.99999934f, zombie.MowerAnimTime, 7);
        Assert.Equal(6.9999954f, zombie.MowerSquashFrame, 4);
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        Assert.True(zombie.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, zombie.Phase);
        Assert.True(zombie.ArmDropped && zombie.HeadDropped);
        Assert.Equal(51, zombie.MowerSquashTicks);
        Assert.Equal(101, zombie.MowerSquashUpdates);
        Assert.Equal(1f, zombie.MowerAnimTime, 5);
        Assert.Equal(7f, zombie.MowerSquashFrame, 3);
        Assert.Single(host.Events.FindAll(e => e.Type == ActorEventType.Removed && e.ActorHandle == 1));
        Assert.Single(host.Events.FindAll(e => e.Type == ActorEventType.HeadDropped && e.ActorHandle == 1));
        Assert.Single(host.Events.FindAll(e => e.Type == ActorEventType.ArmDropped && e.ActorHandle == 1));
        Assert.Equal(2, host.Cues.FindAll(c => c == "zombie_died").Count);
    }

    [Fact]
    public void NormalLethalDamage_StillUsesTheDeathClip_NotTheMowerOverlay()
    {
        var host = new Host(78);
        var zombie = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 2, 700f, 280f, 2, 0, true, host);
        Assert.True(ActorSimulation.ApplyDamage(zombie, 1800, DamageKind.Normal, host));
        Assert.False(zombie.MowerSquashStarted);
        Assert.True(zombie.DeathStarted);
        Assert.Contains(zombie.DeathAnimation, new[] { "anim_death", "anim_death2" });
        Assert.Equal(0f, zombie.MowerSquashFrame, 3);
    }

    [Fact]
    public void OrdinaryZombieShadow_IsActorLocalToTheReanimOverlayOrigin()
    {
        var catalog = Catalog;
        // Zombie::DrawShadow world top-left = (mPosX+23, mPosY+92) for the normal branch;
        // Zombie::UpdateReanim puts the body overlay origin at (mPosX+15, mPosY-8) at scale 1,
        // so the actor-local top-left is (8, 100) for Z_01..Z_04 (cone/bucket/flag share it).
        foreach (var zombie in catalog.Zombies.Take(4))
        {
            Assert.NotNull(zombie.Shadow);
            Assert.Equal(8f, zombie.Shadow!.OffsetX, 3);
            Assert.Equal(100f, zombie.Shadow.OffsetY, 3);
            Assert.Equal(1f, zombie.Shadow.ScaleX, 3);
            Assert.Equal(1f, zombie.Shadow.ScaleY, 3);
            Assert.Equal("ground", zombie.Shadow.Layer);
            Assert.Equal(1f, zombie.Reanim!.ScaleX, 3);
            Assert.Equal(0f, zombie.Reanim.OffsetX, 3);
            Assert.Equal(0f, zombie.Reanim.OffsetY, 3);
        }

        // r60: plant shadows store the source Plant::DrawShadow parameter relative to the
        // actor root at original mY=rowY (no rowY-3 origin any more), including
        // PlantDrawHeightOffset: generic (-3,51); Chomper (-21,57); Puff (-3,42+5=47);
        // Fume (-3,47); Sun (-3,42); Scaredy (-9,55-14=41). Non-unit scales are drawn
        // centre-fixed by PvzpDrawImageCelCenterScaledF (ActorShadow.CenterScaledTopLeft).
        foreach (var plant in catalog.Plants.Where(p => p.Shadow is not null))
        {
            if (plant.LegacyId == "CHOMPER")
            {
                Assert.Equal(-21f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(57f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "GLOOM_SHROOM")
            {
                // R146 P43 Gloom: same source branch as Fume, shadow parameter (-3,47) scale1.3.
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(47f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1.3f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1.3f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "WINTER_MELON")
            {
                // R146 P45 Winter Melon: Plant::DrawShadow MELONPULT branch (-3,47) scale1.
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(47f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                continue;
            }
            if (plant.LegacyId is "SUN_SHROOM" or "PUFF_SHROOM" or "FUME_SHROOM" or "SCAREDY_SHROOM")
            {
                // r54/r56 source-specific Plant::DrawShadow offsets (see ShadowR41Tests).
                var (expectedX, expectedY) = plant.LegacyId switch
                {
                    "SUN_SHROOM" => (-3f, 42f),
                    "PUFF_SHROOM" => (-3f, 47f),
                    "FUME_SHROOM" => (-3f, 47f),
                    _ => (-9f, 41f),
                };
                Assert.Equal(expectedX, plant.Shadow!.OffsetX, 3);
                Assert.Equal(expectedY, plant.Shadow.OffsetY, 3);
                continue;
            }
            if (plant.LegacyId == "SQUASH")
            {
                // r116 3-2: source generic shadow y 51 + squash runtime ground compensation +5.
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(56f, plant.Shadow.OffsetY, 3);
                continue;
            }
            if (plant.LegacyId == "TALL_NUT")
            {
                // r116 3-9: TALLNUT DrawShadow branch (-3,54) scale 1.3.
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(54f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1.3f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1.3f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "PLANTERN")
            {
                // W4 4-1: Plant::DrawShadow 3906-3909 PLANTERN override (-3,57), scale 1.
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(57f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                continue;
            }
            if (plant.LegacyId == "PUMPKIN")
            {
                // r153 P_31: Plant::DrawShadow 3896-3900 PUMPKINSHELL (-3,46), scale 1.4;
                // PlantDrawHeightOffset +15 → actor-local (-3,61).
                Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(61f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1.4f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1.4f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "CACTUS")
            {
                // r144: Plant::DrawShadow 3901-3905 CACTUS override (-8,50), scale 1.
                Assert.Equal(-8f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(50f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "FLOWER_POT")
            {
                // W5 M1: Plant::DrawShadow 3886-3890 FLOWER_POT raw (-4,46) + height +26 = (-4,72).
                Assert.Equal(-4f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(72f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1f, plant.Shadow.ScaleY, 3);
                continue;
            }
            if (plant.LegacyId == "KERNEL_PULT")
            {
                // W5 M2 R99: Plant::DrawShadow KERNELPULT branch sets (0,47); height offset 0.
                Assert.Equal(0f, plant.Shadow!.OffsetX, 3);
                Assert.Equal(47f, plant.Shadow.OffsetY, 3);
                Assert.Equal(1f, plant.Shadow.ScaleX, 3);
                Assert.Equal(1f, plant.Shadow.ScaleY, 3);
                continue;
            }
            Assert.Equal(-3f, plant.Shadow!.OffsetX, 3);
            Assert.Equal(51f, plant.Shadow.OffsetY, 3);
        }
    }

    [Fact]
    public void MowerSquash_TimelineIsFrameRateIndependent_At30_60_144Fps()
    {
        int[] rates = { 30, 60, 144 };
        string[] snapshots = new string[rates.Length];
        for (var r = 0; r < rates.Length; r++)
        {
            var fps = rates[r];
            var host = new Host(90 + (uint)r);
            var zombie = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 3, 700f, 280f, 2, 0, true, host);
            for (var t = 0; t < 5; t++)
                ActorSimulation.Step(zombie, host);
            ActorSimulation.ApplyDamage(zombie, 1800, DamageKind.Mower, host);

            var clock = new ActorFrameClock();
            var samples = new List<string>();
            var removedTick = -1;
            // Render 1.6 s of frames: 30/60/144 must all consume the same 100 Hz cursor.
            for (var frame = 0; frame < Math.Ceiling(fps * 1.6); frame++)
            {
                var due = clock.Advance(1d / fps);
                for (var i = 0; i < due; i++)
                {
                    host.Tick = (int)clock.Tick;
                    ActorSimulation.Step(zombie, host);
                    if (zombie.MowerSquashStarted && zombie.MowerSquashTicks is 0 or 5 or 12 or 24 or 25 or 37 or 49 or 50 or 51)
                        samples.Add($"{zombie.MowerSquashTicks}:{zombie.MowerAnimTime:0.0000000}/{zombie.MowerSquashFrame:0.0000}");
                    if (zombie.RemoveRequested && removedTick < 0)
                        removedTick = zombie.MowerSquashTicks;
                }
            }

            Assert.Equal(51, removedTick);
            Assert.Equal(51, zombie.MowerSquashTicks);
            snapshots[r] = string.Join("|", samples);
        }

        Assert.Equal(snapshots[0], snapshots[1]);
        Assert.Equal(snapshots[0], snapshots[2]);
        // 2 overlay updates/tick: T+49 = 98 updates (.97999936), T+50 = 100 (.99999934),
        // T+51 = 101st update at tick start -> clamped 1.0 + removed in the same tick.
        Assert.Contains("50:0.9999993/7.0000", snapshots[0]);
        Assert.Contains("51:1.0000000/7.0000", snapshots[0]);
    }

    [Fact]
    public void ResumingWalkAfterEating_ReRollsPickRandomSpeedAndWalkClipLikeStartWalkAnim()
    {
        var catalog = Catalog;
        var definition = catalog.GetZombie(0);
        var walk = definition.Walk!;
        var resumedWalk2 = 0;
        var resumedWalk = 0;
        var changedClip = 0;

        for (uint seed = 1; seed <= 80; seed++)
        {
            var host = new Host(seed)
            {
                Plant = new ActorTarget(42, ActorId.Plant(4), 600f, 280f, 2, 4000),
            };
            var zombie = ActorSimulation.Spawn(catalog, definition, seed, 610f, 280f, 2, 0, true, host);
            var firstClip = zombie.WalkAnimation;
            var firstSpeed = zombie.Speed;

            // The gait re-roll must consume exactly the original two draws (speed then clip).
            var reference = new Mt19937(seed);
            reference.NextBelow(5); // Board::AddZombieInRow variant roll
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
            reference.NextFloatRange(0.37f - 0.23f); // Zombie::Initialize PickRandomSpeed
            reference.NextFloatRange(0.37f - 0.23f); // StartWalkAnim PickRandomSpeed (kept)
            reference.NextBelow(2); // StartWalkAnim clip
            var expectedSpeed = 0.23f + (float)reference.NextFloatRange(0.14);
            var expectedClip = reference.NextBelow(2) == 0 ? "anim_walk2" : "anim_walk";

            for (var i = 0; i < 200 && zombie.Phase != ActorPhase.Attacking; i++)
            {
                host.Tick++;
                ActorSimulation.Step(zombie, host);
            }
            Assert.Equal(ActorPhase.Attacking, zombie.Phase);
            for (var i = 0; i < 25 && zombie.Phase == ActorPhase.Attacking; i++)
            {
                host.Tick++;
                ActorSimulation.Step(zombie, host);
            }

            // Plant eaten → StopEating → StartWalkAnim(20): PickRandomSpeed + Rand(2) clip.
            host.Plant = null;
            var guard = 0;
            while (zombie.Phase == ActorPhase.Attacking && guard++ < 5)
            {
                host.Tick++;
                ActorSimulation.Step(zombie, host);
            }

            Assert.Equal(ActorPhase.Walking, zombie.Phase);
            Assert.Equal(expectedClip, zombie.WalkAnimation);
            Assert.Equal(expectedSpeed, zombie.Speed, 4);
            Assert.Equal(walk.AnimRateFps(zombie.Speed, zombie.WalkAnimation), zombie.WalkRateFps, 3);
            Assert.Equal(0, zombie.WalkFrame);
            if (zombie.WalkAnimation == "anim_walk2")
                resumedWalk2++;
            else
                resumedWalk++;
            if (!string.Equals(firstClip, zombie.WalkAnimation, StringComparison.Ordinal))
                changedClip++;
            _ = firstSpeed;
        }

        Assert.InRange(resumedWalk2, 25, 55);
        Assert.InRange(resumedWalk, 25, 55);
        Assert.InRange(changedClip, 25, 55);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public ActorTarget? Plant { get; set; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Plant.GetValueOrDefault();
            return Plant.HasValue;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
