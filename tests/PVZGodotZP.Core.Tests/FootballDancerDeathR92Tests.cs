using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r92: remaining playable zombie rows enter the generic UpdateDamageStates / PlayDeathAnim path.
/// Football has the original fixed 24 fps branch and 18-frame clip; Dancer/Backup use 35 frames.
/// Data only, no actor-id or level-id branch.
/// </summary>
public class FootballDancerDeathR92Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 520f, 240f, 2, 0, true, host);

    [Fact]
    public void Z08_Data_FootballDamageAndFixedRateDeath()
    {
        var def = Catalog.Get("Z_08");
        var ds = Assert.IsType<DamageStateDefinition>(def.DamageStates);
        Assert.Equal((2, 3, 1, 3), (ds.ArmNumerator, ds.ArmDenominator, ds.HeadNumerator, ds.HeadDenominator));
        Assert.Equal("Zombie_football_leftarm_hand", ds.ArmTrack);
        Assert.Equal(new[] { "Zombie_football_leftarm_lower", "Zombie_football_leftarm_hand" }, ds.ArmHideTracks);
        Assert.Equal("Zombie_football_leftarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_FOOTBALL_LEFTARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal("reanim/zombie_football_leftarm_upper2.png", ds.ArmUpperImageFile);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue" }, ds.HeadHidePrefixes);
        Assert.Equal("reanim/Zombie_football_leftarm_hand.png", ds.ArmParticle!.Image);
        Assert.Equal((60, 60f, 0.15f), (ds.ArmParticle.DurationTicks, ds.ArmParticle.GroundOffsetY, ds.ArmParticle.GravityPerTick));
        Assert.Equal("particles/ZombieFootballHead.png", ds.HeadParticle!.Image);
        Assert.Equal((180, 90f, 0.17f), (ds.HeadParticle.DurationTicks, ds.HeadParticle.GroundOffsetY, ds.HeadParticle.GravityPerTick));
        Assert.Empty(ds.HeadParticleExtras);

        var death = Assert.IsType<DeathDefinition>(def.Death);
        Assert.Equal(("anim_death", 18, "", 0), (death.Animation, death.AnimationFrames, death.AlternativeAnimation, death.AlternativeAnimationFrames));
        Assert.Equal((24f, 24f), (death.RateMin, death.RateMax));
        Assert.Equal((100, 10, 10), (death.HoldTicks, death.PoolHoldTicks, death.FadeAlphaTicks));
        Assert.Equal(0.52f, death.FallingSoundTime, 3);
        Assert.Equal(0.52f, death.AlternativeFallingSoundTime, 3);
        Assert.Equal("Zombie_football", def.Reanim!.Body);
    }

    [Fact]
    public void Z08_FixedRate_ConsumesRand100ButNotRangeDraw_AndPlays18FramesAt24Fps()
    {
        var host = new NullActorHost(92001u);
        var twin = new NullActorHost(92001u);
        var actor = Spawn("Z_08", host, 9201);
        _ = Spawn("Z_08", twin, 9201);
        Assert.Equal(twin.Rng.StateHash(), host.Rng.StateHash());
        // Remove the untouched helmet and body health in real routing order, no rate RNG yet.
        Assert.Equal(1400, ActorSimulation.ApplyHelmetOnlyDamage(actor, 1400, host));
        Assert.Equal(host.Rng.StateHash(), twin.Rng.StateHash());
        twin.Rng.NextBelow(100); // PlayDeathAnim 9017 still consumes Rand(100); rate branch does not.
        Assert.True(ActorSimulation.ApplyDamage(actor, 1000, DamageKind.Normal, host));
        Assert.Equal(24f, actor.DeathRateFps);
        Assert.Equal("anim_death", actor.DeathAnimation);
        Assert.Equal(75, actor.DeathAnimationTicks);
        Assert.Equal(twin.Rng.StateHash(), host.Rng.StateHash());
        int landed = -1, removed = -1; float alphaAt5 = -1f;
        for (var i = 1; i <= 250; i++) { host.Advance(); ActorSimulation.Step(actor, host); if (actor.CorpseFade >= 0 && landed < 0) landed = i; if (actor.CorpseFade == 5) alphaAt5 = actor.CorpseAlpha; if (actor.RemoveRequested) { removed = i; break; } }
        Assert.Equal(77, landed); // R129: float accumulation reaches animTime1 at end of tick76; UpdateDeath observes next tick
        Assert.Equal(0.5f, alphaAt5, 4);
        Assert.Equal(176, removed); // float-completion tick76 + one observe tick + 100 fade ticks starting at tick77
        Assert.Equal(0, actor.CorpseFade);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
    }

    [Fact]
    public void Z08_CriticalThresholds_DropArmThenHead_UseFootballParticleImages()
    {
        var host = new NullActorHost(92002u);
        var actor = Spawn("Z_08", host, 9202);
        Assert.Equal(1400, ActorSimulation.ApplyHelmetOnlyDamage(actor, 1400, host));
        Assert.False(ActorSimulation.ApplyDamage(actor, 90, DamageKind.Normal, host));
        Assert.Equal((180, false, false), (actor.Health, actor.ArmDropped, actor.HeadDropped));
        Assert.False(ActorSimulation.ApplyDamage(actor, 1, DamageKind.Normal, host));
        Assert.Equal((179, true, false), (actor.Health, actor.ArmDropped, actor.HeadDropped));
        Assert.True(actor.ArmDropParticleRequested);
        Assert.False(ActorSimulation.ApplyDamage(actor, 90, DamageKind.Normal, host));
        Assert.Equal((89, true, true), (actor.Health, actor.ArmDropped, actor.HeadDropped));
        Assert.True(actor.HeadDropParticleRequested);
        Assert.True(ActorSimulation.ApplyDamage(actor, 89, DamageKind.Normal, host));
        Assert.True(actor.DeathStarted && actor.DeathAnimationTicks == 75 && actor.DeathRateFps == 24f);
        Assert.Equal(new[] { "zombie_died", "zombie_died" }, host.Cues.Where(c => c == "zombie_died").ToArray());
    }

    [Fact]
    public void Z09_Z10_Data_AndCriticalThresholds_AreDancerSpecific()
    {
        var z9 = Catalog.Get("Z_09");
        var ds9 = Assert.IsType<DamageStateDefinition>(z9.DamageStates);
        Assert.Equal("Zombie_outerarm_lower", ds9.ArmTrack);
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, ds9.ArmHideTracks);
        Assert.Equal("Zombie_Jackson_outerarm_upper", ds9.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_DISCO_OUTERARM_UPPER2", ds9.ArmUpperImage);
        Assert.Equal("reanim/Zombie_Jackson_outerarm_upper2.png", ds9.ArmUpperImageFile);
        Assert.Equal("reanim/Zombie_Jackson_outerarm_hand.png", ds9.ArmParticle!.Image);
        Assert.Equal("particles/ZombieDancerHead.png", ds9.HeadParticle!.Image);
        Assert.Equal(("anim_death", 35, 24f, 30f), (z9.Death!.Animation, z9.Death.AnimationFrames, z9.Death.RateMin, z9.Death.RateMax));
        Assert.Equal(0.83f, z9.Death.FallingSoundTime, 3);
        Assert.Equal("Zombie_Jackson", z9.Reanim!.Body);

        var z10 = Catalog.Get("Z_10");
        var ds10 = Assert.IsType<DamageStateDefinition>(z10.DamageStates);
        Assert.Equal("Zombie_outerarm_lower", ds10.ArmTrack);
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, ds10.ArmHideTracks);
        // r109: the EN 1.0.0.1051 bundle has no Backup upper2 PNG; the data now opts into the
        // derived 23x30 damaged upper arm (own green arm + bone/torn cuff from Jackson upper2),
        // and the 1.0.0.1051 DropHead type-9 anim_earing hide is declared on this zombie only.
        Assert.Equal("Zombie_Jackson_outerarm_upper", ds10.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_BACKUP_OUTERARM_UPPER2", ds10.ArmUpperImage);
        Assert.Equal("reanim/Zombie_dancer_outerarm_upper2.png", ds10.ArmUpperImageFile);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue" }, ds9.HeadHidePrefixes);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue", "anim_earing" }, ds10.HeadHidePrefixes);
        Assert.Equal("reanim/Zombie_dancer_innerarm_hand.png", ds10.ArmParticle!.Image);
        Assert.Equal("particles/ZombieBackupDancerHead.png", ds10.HeadParticle!.Image);
        Assert.Equal(0.84f, ds10.HeadParticle.Scale, 3);
        Assert.Equal(("anim_death", 35, 24f, 30f), (z10.Death!.Animation, z10.Death.AnimationFrames, z10.Death.RateMin, z10.Death.RateMax));
        Assert.Equal(0.83f, z10.Death.FallingSoundTime, 3);
        Assert.Equal("Zombie_dancer", z10.Reanim!.Body);

        var host = new NullActorHost(92003u);
        var dancer = Spawn("Z_09", host, 9203);
        Assert.False(ActorSimulation.ApplyDamage(dancer, 167, DamageKind.Normal, host)); // 333 == floor(2/3*500), strict <
        Assert.False(dancer.ArmDropped);
        Assert.False(ActorSimulation.ApplyDamage(dancer, 1, DamageKind.Normal, host)); // 332 <333
        Assert.True(dancer.ArmDropped && !dancer.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(dancer, 166, DamageKind.Normal, host)); // 166 == floor(1/3*500), strict <
        Assert.False(dancer.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(dancer, 1, DamageKind.Normal, host)); // 165 <166
        Assert.True(dancer.HeadDropped);
        Assert.True(ActorSimulation.ApplyDamage(dancer, 165, DamageKind.Normal, host));
        Assert.True(dancer.DeathStarted && dancer.DeathAnimation == "anim_death" && dancer.DeathAnimationTicks is >= 117 and <= 146);

        var backup = Spawn("Z_10", host, 9210);
        Assert.False(ActorSimulation.ApplyDamage(backup, 90, DamageKind.Normal, host));
        Assert.Equal((180, false, false), (backup.Health, backup.ArmDropped, backup.HeadDropped));
        Assert.False(ActorSimulation.ApplyDamage(backup, 1, DamageKind.Normal, host));
        Assert.True(backup.ArmDropped && !backup.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(backup, 90, DamageKind.Normal, host));
        Assert.True(backup.HeadDropped && backup.Health == 89);
        Assert.True(ActorSimulation.ApplyDamage(backup, 89, DamageKind.Normal, host));
        Assert.True(backup.DeathStarted && backup.DeathAnimation == "anim_death" && backup.DeathAnimationTicks is >= 117 and <= 146);
    }

    [Fact]
    public void R109_BackupDancer_HeadAccessoryAndDamagedArm_AreDataOnlyScoped()
    {
        // r109-dancer-art: only Z_10 (BACKUP_DANCER) gains anim_earing in its head-hide prefixes;
        // no other zombie changes its head/arm damage configuration.
        var prefixed = Catalog.Zombies.Where(z => z.DamageStates is not null && z.DamageStates.HeadHidePrefixes.Contains("anim_earing"))
            .Select(z => z.Id).ToArray();
        Assert.Equal(new[] { "Z_10" }, prefixed);
        var upperFile = Catalog.Zombies.Where(z => z.DamageStates is not null &&
            z.DamageStates.ArmUpperImageFile == "reanim/Zombie_dancer_outerarm_upper2.png").Select(z => z.Id).ToArray();
        Assert.Equal(new[] { "Z_10" }, upperFile);
        var ds10 = Catalog.Get("Z_10").DamageStates!;
        Assert.Equal("Zombie_Jackson_outerarm_upper", ds10.ArmUpperTrack);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue", "anim_earing" }, ds10.HeadHidePrefixes);
        // The EN Zombie_dancer track list: prefixes hide the earring plus head/hair/jaw, and do not
        // touch any body track (the headless zombie keeps its whole body animation).
        var tracks = new[] { "anim_head1", "anim_head2", "anim_hair", "anim_earing", "Zombie_Jackson_body1", "Zombie_Jackson_colar", "Zombie_outerarm_lower" };
        static bool PrefixMatch(string track, IEnumerable<string> prefixes) =>
            prefixes.Any(p => track.StartsWith(p, StringComparison.OrdinalIgnoreCase));
        foreach (var t in tracks.Take(4)) Assert.True(PrefixMatch(t, ds10.HeadHidePrefixes), t);
        foreach (var t in tracks.Skip(4)) Assert.False(PrefixMatch(t, ds10.HeadHidePrefixes), t);
        // The backup arm upper image has the same 23x30 size as the authored Zombie_dancer arm
        // upper, and the 1.0.0.1051 fixed head-hide list has no overlap with the arm tracks.
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, ds10.ArmHideTracks);
        Assert.Equal("Zombie_outerarm_lower", ds10.ArmTrack);
    }

    [Fact]
    public void Z09_Z10_DeathTimeline_RemovedAtAnimTicksPlus100_NotLegacy200()
    {
        foreach (var (id, handle) in new[] { ("Z_09", 9220L), ("Z_10", 9221L) })
        {
            var host = new NullActorHost((uint)(92300 + handle));
            var actor = Spawn(id, host, handle);
            Assert.True(ActorSimulation.ApplyDamage(actor, 100000, DamageKind.Normal, host));
            var animTicks = actor.DeathAnimationTicks;
            Assert.True(animTicks >= 117 && animTicks <= 146);
            int removed = -1, falling = -1;
            for (var i = 1; i <= animTicks + 120; i++) { host.Advance(); ActorSimulation.Step(actor, host); if (actor.FallingSoundTriggered && falling < 0) falling = i; if (actor.RemoveRequested) { removed = i; break; } }
            Assert.Equal(animTicks + 100, removed);
            Assert.Equal(1, host.Cues.Count(c => c == "zombie_falling"));
            Assert.InRange(falling, 1, animTicks);
            Assert.Equal(ActorPhase.Dead, actor.Phase);
        }
    }
}
