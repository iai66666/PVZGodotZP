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
        Assert.Equal(100, mower.DurationTicks);
        Assert.Equal(8, mower.Frames.Count);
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
    public void MowerDamage_StartsSquashAndRemovesAfter100Ticks_WithoutNormalDeath()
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
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Died && e.ActorHandle == 1);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);

        for (var tick = 1; tick <= 99; tick++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            Assert.False(zombie.RemoveRequested);
            Assert.Equal(tick, zombie.MowerSquashTicks);
            Assert.Equal(tick * 0.08f, zombie.MowerSquashFrame, 3);
        }

        // 8 frames / 8 fps = exactly 100 ticks of squash; then UpdateMowered removes it.
        Assert.Equal(7.92f, zombie.MowerSquashFrame, 3);
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        Assert.True(zombie.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, zombie.Phase);
        Assert.Single(host.Events.FindAll(e => e.Type == ActorEventType.Removed && e.ActorHandle == 1));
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

        // Plant shadows stay on the source top-left (mX-3, mY+51), actor origin = mX/mY.
        foreach (var plant in catalog.Plants.Where(p => p.Shadow is not null))
        {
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
                    if (zombie.MowerSquashStarted && zombie.MowerSquashTicks is 0 or 12 or 25 or 37 or 50 or 62 or 75 or 99 or 100)
                        samples.Add($"{zombie.MowerSquashTicks}:{zombie.MowerSquashFrame:0.0000}");
                    if (zombie.RemoveRequested && removedTick < 0)
                        removedTick = zombie.MowerSquashTicks;
                }
            }

            Assert.Equal(100, removedTick);
            Assert.Equal(100, zombie.MowerSquashTicks);
            snapshots[r] = string.Join("|", samples);
        }

        Assert.Equal(snapshots[0], snapshots[1]);
        Assert.Equal(snapshots[0], snapshots[2]);
        Assert.Contains("99:7.9200", snapshots[0]);
        Assert.Contains("100:8.0000", snapshots[0]);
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
            reference.NextFloatRange(0.37f - 0.23f); // WalkerComponent.OnSpawn speed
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
        public void PlayCue(string cue) { }
    }
}
