using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// source-15-110 generic zombie mechanics for 1-6..1-10: BUCKETHEAD (Z_03) armor stages
/// 1100 -> bucket2 -> bucket3 -> DropHelm and ordinary body data; POLE_VAULTING (Z_05)
/// VaultDefinition timeline (anim_jump 43f@24fps = 180 ticks, pole drop at jump start,
/// land shift 150, ordinary post-vault speed .23..37, anim_walk with its own _ground),
/// shadow (+21,+111) and body damage/death/mower data.
/// </summary>
public class Zombie15110Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Buckethead_ArmorStagesAndDrop_FollowOriginalThresholds_WithOrdinaryBodyData()
    {
        var z03 = Catalog.Get("Z_03");
        Assert.Equal(270, z03.Health);
        var armor = z03.Components.Single(c => c.Type == "armor");
        Assert.Equal(1100, armor.GetInt("helmetHealth", 0));
        var layer = z03.ArmorAppearance!.Helmet!;
        Assert.Equal("anim_bucket", layer.Track);
        Assert.Equal(2, layer.Stages.Count);
        var s1 = Assert.Single(layer.Stages, s => s.DamageIndex == 1);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_BUCKET2", s1.ImageSymbol);
        Assert.Equal("reanim/Zombie_bucket2.png", s1.ImageFile);
        Assert.Equal((2, 3), (s1.HealthBelowNumerator, s1.HealthBelowDenominator));
        var s2 = Assert.Single(layer.Stages, s => s.DamageIndex == 2);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_BUCKET3", s2.ImageSymbol);
        Assert.Equal("reanim/Zombie_bucket3.png", s2.ImageFile);
        Assert.Equal((1, 3), (s2.HealthBelowNumerator, s2.HealthBelowDenominator));

        // floor(1100/3)=366, floor(1100*2/3)=733; strict less-than.
        Assert.Equal(0, layer.DamageIndexFor(1100, 1100));
        Assert.Equal(0, layer.DamageIndexFor(733, 1100));
        Assert.Equal(1, layer.DamageIndexFor(732, 1100));
        Assert.Equal(1, layer.DamageIndexFor(366, 1100));
        Assert.Equal(2, layer.DamageIndexFor(365, 1100));
        Assert.Equal(2, layer.DamageIndexFor(1, 1100));
        Assert.Equal(0, layer.DamageIndexFor(0, 1100));

        var depleted = layer.Depleted!;
        Assert.Equal(new[] { "anim_bucket" }, depleted.HideTrackPrefixes);
        Assert.Equal(new[] { "anim_hair" }, depleted.ShowTrackPrefixes);
        Assert.Equal("anim_bucket", depleted.ParticleTrack);
        var pail = depleted.Particle!;
        Assert.Equal("reanim/Zombie_bucket3.png", pail.Image);
        Assert.Equal(50, pail.DurationTicks);
        Assert.Equal(100, pail.ParticleDurationTicks);
        Assert.Equal(0.17f, pail.GravityPerTick, 4);
        Assert.Equal(90f, pail.GroundOffsetY, 3);
        Assert.Equal(2.0f, pail.LaunchSpeed, 4);
        Assert.Equal(120f, pail.LaunchAngleMin, 3);
        Assert.Equal(180f, pail.LaunchAngleMax, 3);
        Assert.Equal(-200f, pail.SpinSpeedMin, 3);
        Assert.Equal(-400f, pail.SpinSpeedMax, 3);
        Assert.Equal(0.4f, pail.SpinSpeedStopAt, 4);
        Assert.Equal(0.8f, pail.Scale, 4);
        Assert.Equal(0.8f, pail.AlphaHoldUntil, 4);
        Assert.Equal(0.3f, pail.CollisionReflect, 4);
        Assert.Equal(1.0f, pail.CollisionReflectFadeStart, 4);
        Assert.Equal(-3f, pail.CollisionSpinMin, 3);
        Assert.Equal(-6f, pail.CollisionSpinMax, 3);
        Assert.Equal(1.0f, pail.CollisionSpinStopAt, 4);
        Assert.Equal(1.0f, pail.CollisionSpinEndFactor, 4);

        // Ordinary body contract copied from the shared normal-zombie source.
        Assert.NotNull(z03.DamageStates);
        Assert.Equal("zombie_died", z03.DamageStates!.SoundCue);
        Assert.NotNull(z03.Death);
        Assert.NotNull(z03.MowerSquash);
        // Walk fix from r38 remains in place: ppu=scale=1 and walk2 has its own 47 samples.
        Assert.Equal(1f, z03.Walk!.PixelsPerUnit, 4);
        Assert.Equal(z03.Walk.FrameCount, z03.Walk.AlternativeGroundX.Count);
    }

    [Fact]
    public void PoleVaulter_Data_HasExactJumpTimingPostWalkGaitShadowAndBodyContracts()
    {
        var z05 = Catalog.Get("Z_05");
        Assert.Equal(500, z05.Health);
        var walker = z05.Components.Single(c => c.Type == "walker");
        Assert.Equal(0.66f, walker.GetFloat("speedMin", 0f), 3);
        Assert.Equal(0.68f, walker.GetFloat("speedMax", 0f), 3);
        Assert.Equal("anim_run", z05.Walk!.Animation);
        var v = z05.Vault!;
        Assert.Equal("anim_jump", v.JumpAnimation);
        Assert.Equal(43, v.JumpFrameCount);
        Assert.Equal(24f, v.JumpRateFps, 3);
        Assert.Equal(20, v.JumpBlendTicks);
        Assert.Equal(80f, v.JumpDistanceOffsetX, 3);
        Assert.Equal(150f, v.LandShiftX, 3);
        Assert.Equal(new[] { "Zombie_polevaulter_innerarm", "Zombie_polevaulter_innerhand", "Zombie_polevaulter_pole" }, v.DropPoleHidePrefixes);
        Assert.Equal(180, v.JumpDurationTicks); // ceil(43*100/24)=180
        Assert.Equal(0.23f, v.PostVaultSpeedMin, 3);
        Assert.Equal(0.37f, v.PostVaultSpeedMax, 3);

        var post = v.PostVaultWalk!;
        Assert.Equal("anim_walk", post.Animation);
        Assert.Equal(string.Empty, post.AlternativeAnimation);
        Assert.Equal((93, 137, 45), (post.StartFrame, post.EndFrame, post.FrameCount));
        Assert.Equal(45, post.GroundX.Count);
        Assert.Equal(-59.799999f, post.GroundX[0], 3);
        Assert.Equal(8.0f, post.GroundX[^1], 3);
        Assert.Equal(67.799999f, post.Distance, 3);
        Assert.Equal(1f, post.PixelsPerUnit, 4);
        Assert.Equal(1f, post.Scale, 4);
        Assert.Equal(45, post.GroundFor(post.Animation).Count);

        Assert.NotNull(z05.Shadow);
        Assert.Equal("plantshadow.png", z05.Shadow!.Texture);
        Assert.Equal("ground", z05.Shadow.Layer);
        Assert.Equal(21f, z05.Shadow.OffsetX, 3); // +36 X vs normal +23, actor origin mPosX+15
        Assert.Equal(111f, z05.Shadow.OffsetY, 3); // +11 Y over +92, actor origin mPosY-8
        Assert.Equal(1f, z05.Shadow.ScaleX, 3);
        Assert.Equal(1f, z05.Shadow.ScaleY, 3);

        var ds = z05.DamageStates!;
        Assert.Equal((2, 3, 1, 3), (ds.ArmNumerator, ds.ArmDenominator, ds.HeadNumerator, ds.HeadDenominator));
        // floor(500*2/3)=333, floor(500/3)=166.
        Assert.Equal(333, ds.ArmThresholdForTest(500));
        Assert.Equal(166, ds.HeadThresholdForTest(500));
        Assert.Equal("Zombie_polevaulter_outerarm_lower", ds.ArmTrack);
        Assert.Equal(new[] { "Zombie_polevaulter_outerarm_lower", "Zombie_outerarm_hand" }, ds.ArmHideTracks);
        Assert.Equal("Zombie_polevaulter_outerarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Contains("anim_head", ds.HeadHidePrefixes);
        Assert.Contains("anim_hair", ds.HeadHidePrefixes);
        Assert.Contains("anim_tongue", ds.HeadHidePrefixes);
        Assert.Contains("Zombie_polevaulter_innerarm", ds.HeadHidePrefixes);
        Assert.Contains("Zombie_polevaulter_innerhand", ds.HeadHidePrefixes);
        Assert.Contains("Zombie_polevaulter_pole", ds.HeadHidePrefixes);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", ds.ArmParticle!.Image);
        Assert.Equal("particles/ZombiePoleVaulterHead.png", ds.HeadParticle!.Image);
        Assert.Equal(60, ds.ArmParticle.DurationTicks);
        Assert.Equal(180, ds.HeadParticle.DurationTicks);

        Assert.Equal("anim_death", z05.Death!.Animation);
        Assert.Equal(27, z05.Death.AnimationFrames);
        Assert.Equal(string.Empty, z05.Death.AlternativeAnimation);
        Assert.Equal(0, z05.Death.AlternativeAnimationFrames);
        Assert.Equal(24f, z05.Death.RateMin, 3);
        Assert.Equal(30f, z05.Death.RateMax, 3);
        Assert.Equal(100, z05.Death.HoldTicks);
        Assert.Equal(10, z05.Death.FadeAlphaTicks);
        Assert.NotNull(z05.MowerSquash);
        Assert.Equal("particles/ZombiePoleVaulterHead.png", z05.MowerSquash!.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_outerarm_hand.png", z05.MowerSquash.ArmParticle!.Image);
        Assert.Equal(101, z05.MowerSquash.UpdateTicks);
        Assert.Equal(51, z05.MowerSquash.DurationTicks);
    }

    [Fact]
    public void PoleVaulter_VaultTimeline_Uses180Ticks_LandsAtPlantMinus70_ThenUsesWalkGait()
    {
        var catalog = Catalog;
        var z05Def = catalog.Get("Z_05");
        var host = new TargetHost(77u, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        // r60: every-tick UpdateZombiePolevaulter; TargetHost returns the plant unconditionally,
        // so begin just inside the original PRE_VAULT rect trigger (mX<=p+79) for the ~1px arc.
        var z = ActorSimulation.Spawn(catalog, z05Def, 501, 580.8f, 280f, 2, 0, true, host);
        Assert.InRange(z.Speed, 0.66f, 0.68f);
        Assert.Equal("anim_run", z.WalkAnimation);
        Assert.Same(z05Def.Walk, z.ActiveWalk);
        Assert.InRange(z.WalkRateFps, 0.66f * (37f / 30f) * 47f - 0.01f, 0.68f * (37f / 30f) * 47f + 0.01f);

        var guard = 0;
        while (z.Phase == ActorPhase.Walking && guard++ < 80) { host.Tick++; ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Vaulting, z.Phase);
        Assert.Equal(180, z.VaultDurationTicks);
        Assert.Equal(0, z.VaultElapsedTicks);
        Assert.Equal(180, z.VaultTicks);
        Assert.True(z.VaultPoleDropped);
        Assert.False(z.Vaulted);
        var triggerX = z.X;
        var jumpDistance = MathF.Truncate(triggerX) - 500f - 80f;
        var duration = 43f * 100f / 24f;
        Assert.Equal(jumpDistance / duration, z.VaultSpeed, 4);

        for (var i = 0; i < 179; i++) { host.Tick++; ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Vaulting, z.Phase);
        Assert.Equal(179, z.VaultElapsedTicks);
        Assert.Equal(1, z.VaultTicks);
        // 179 repeated float subtractions leave a few thousandths of drift from the closed form.
        Assert.Equal(triggerX - 179f * z.VaultSpeed, z.X, 1);
        Assert.False(z.Vaulted);

        host.Tick++; ActorSimulation.Step(z, host); // 180th jump tick = landing
        Assert.True(z.Vaulted);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal(180, z.VaultElapsedTicks);
        Assert.Equal(0, z.VaultTicks);
        Assert.Equal(triggerX - 180f * z.VaultSpeed - 150f, z.X, 1);
        Assert.InRange(z.X, 429.5f, 431.0f); // original final mPosX = plant.mX -70 + trigger fractional X
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.Equal("anim_walk", z.WalkAnimation);
        var post = z05Def.Vault!.PostVaultWalk!;
        Assert.Equal(post.AnimRateFps(z.Speed, "anim_walk"), z.WalkRateFps, 3);
        Assert.Same(post, z.ActiveWalk);
        Assert.Same(z05Def.Walk, z.Definition.Walk); // the primary anim_run data is never mutated
        // 67.8/45 * 47 = 70.8133 fps at speed 1; at post speed it is far slower than run.
        Assert.InRange(z.WalkRateFps, 0.23f * (45f / 67.8f) * 47f - 0.05f, 0.37f * (45f / 67.8f) * 47f + 0.05f);

        // The vaulted plant is behind the zombie after landing; clear the test-only target so
        // the walker keeps walking with the post-vault gait instead of starting to eat it.
        host.Plant = null;
        var landedX = z.X;
        for (var i = 0; i < 60; i++)
        {
            var frame = z.WalkFrame;
            var before = z.X;
            host.Tick++; ActorSimulation.Step(z, host);
            var at = Math.Min(post.FrameCount - 2, frame);
            var expected = -(post.GroundX[at + 1] - post.GroundX[at]) * post.PixelsPerUnit * (z.WalkRateFps / 100f);
            Assert.InRange(MathF.Abs((z.X - before) - expected), 0f, 0.0015f);
        }
        // The actual post-vault speed comes from the corrected r43 spawn RNG stream, so
        // assert real leftward travel relative to the landing point instead of an old
        // fixed X cutoff that only held for the former (wrong) stream.
        Assert.True(z.X < landedX - 1f, $"post-vault gait did not move left: landed={landedX}, after={z.X}");
        Assert.Equal("anim_walk", z.WalkAnimation);

        // Mower after a vault: ActorInstance.AdvanceMowerBodyAnimation must wrap/cursor
        // against the active anim_walk clip (45 frames), not the primary anim_run (37).
        var mowerFrame = z.WalkLocalFrame;
        Assert.True(ActorSimulation.ApplyDamage(z, 5000, DamageKind.Mower, host));
        Assert.True(z.MowerSquashStarted);
        Assert.Same(post, z.ActiveWalk);
        host.Tick++; ActorSimulation.Step(z, host);
        Assert.InRange(z.WalkLocalFrame, mowerFrame, post.FrameCount - 1f);
        Assert.InRange(z.WalkFrame, 0, post.FrameCount - 2);
    }

    [Fact]
    public void PoleVaulter_HeadLoss_BlocksVault_PoleTracksArePermanentlyHidden()
    {
        var catalog = Catalog;
        var def = catalog.Get("Z_05");
        var host = new TargetHost(88u, new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300));
        var z = ActorSimulation.Spawn(catalog, def, 601, 600f, 280f, 2, 0, true, host);
        // Body 500: a single 335 hit drops below head threshold floor(500/3)=166 (and arm <333).
        Assert.False(ActorSimulation.ApplyDamage(z, 335, DamageKind.Normal, host));
        Assert.Equal(165, z.Health);
        Assert.True(z.HeadDropped);
        Assert.True(z.ArmDropped);
        for (var i = 0; i < 80 && z.Phase == ActorPhase.Walking; i++) { host.Tick++; ActorSimulation.Step(z, host); }
        Assert.NotEqual(ActorPhase.Vaulting, z.Phase);
        Assert.False(z.Vaulted);
        Assert.False(z.VaultPoleDropped);
        // R113 source CheckIfPreyCaught !mHasHead gate: a headless walker never acquires
        // targets and never enters the old Attacking pose approximation.
        Assert.Equal(ActorPhase.Walking, z.Phase);
    }

    private sealed class TargetHost : IActorHost
    {
        public TargetHost(uint seed, ActorTarget plant) { Rng = new Mt19937(seed); Plant = plant; }
        public int Tick { get; set; }
        public bool IsNight { get; set; }
        public Mt19937 Rng { get; }
        public ActorTarget? Plant { get; set; }
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = Plant.GetValueOrDefault(); return Plant.HasValue; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }
}

internal static class Zombie15110TestExtensions
{
    public static int ArmThresholdForTest(this DamageStateDefinition d, int max) => max * d.ArmNumerator / d.ArmDenominator;
    public static int HeadThresholdForTest(this DamageStateDefinition d, int max) => max * d.HeadNumerator / d.HeadDenominator;
}
