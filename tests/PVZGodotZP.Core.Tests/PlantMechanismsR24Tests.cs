using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r24 plant mechanisms (EN 1.0.0.1051):
///  - CherryBomb: fuse countdown 100, anim_explode + reverse_explosion cue at spawn, DoSpecial
///    at tick 100 with FOLEY_CHERRYBOMB+JUICY, pixel explosion (mX+40, mY+40, radius 115,
///    rowRange 1, 1800 damage), PARTICLE_POWIE and same-tick removal.
///  - Wallnut: health stages CRACKED1/2 (&lt; max*2/3 / &lt; max/3, integer division),
///    stage-entry WALLNUT_EAT_LARGE, eaten slowdown data and chomp_soft + WALLNUT_EAT_SMALL at
///    the eater's mouth on the chew timed events.
///  - Original 100 Hz particle simulation for Powie / WallnutEatLarge / WallnutEatSmall.
/// </summary>
public class PlantMechanismsR24Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorDefinition Plant(ActorCatalog c, string id) => c.Plants.Single(p => p.Id == id);

    // ---------------------------------------------------------------- data contracts

    [Fact]
    public void CherryBomb_Data_IsOriginalFuseAndPixelExplosion()
    {
        var cherry = Plant(Catalog, "P_03");
        var fuse = cherry.FindComponent("fuseExplosion");
        Assert.NotNull(fuse);
        Assert.Equal(100, fuse!.GetInt("fuseTicks", -1));
        Assert.Equal(1800, fuse.GetInt("damage", -1));
        Assert.Equal(40f, fuse.GetFloat("centerOffsetX", -1f));
        Assert.Equal(40f, fuse.GetFloat("centerOffsetY", -1f));
        Assert.Equal(115f, fuse.GetFloat("radiusPixels", -1f));
        Assert.Equal(1, fuse.GetInt("rowSpan", -1));
        Assert.Equal("anim_explode", fuse.GetString("fuseAnimation", ""));
        // r57 / R56-A01: the fuse clip uses the generic PlantInitialize body rate (BodyRate
        // 10..15, one shared draw); the old fuse-local duplicate rate params are gone.
        Assert.False(fuse.TryGet("fuseAnimationRateMin", out _));
        Assert.False(fuse.TryGet("fuseAnimationRateMax", out _));
        Assert.NotNull(cherry.BodyRate);
        Assert.Equal(10f, cherry.BodyRate!.InitialMinFps);
        Assert.Equal(15f, cherry.BodyRate.InitialMaxFps);
        Assert.Null(cherry.BodyRate.OverrideMinFps);
        Assert.Equal(0f, cherry.BodyRate.FixedFps);
        Assert.Equal("reverse_explosion", fuse.GetString("fuseCue", ""));
        Assert.Equal(new[] { "cherrybomb", "juicy" }, fuse.GetStringList("detonationCues"));
        Assert.Equal("powie", fuse.GetString("detonationParticle", ""));
        Assert.Equal(400000, fuse.GetInt("detonationParticleZIndex", -1));
        Assert.Equal(12, fuse.GetInt("shakeTicks", -1));
        Assert.Equal(3, fuse.GetInt("shakeX", -1));
        Assert.Equal(-4, fuse.GetInt("shakeY", 0));
        // No other plant was given r24 plant-only data by accident.
        Assert.Null(Plant(Catalog, "P_01").HealthStages);
        Assert.Null(Plant(Catalog, "P_02").HealthStages);
        Assert.Null(Plant(Catalog, "P_02").ChewFeedback);
        Assert.Null(cherry.HealthStages);
    }

    [Fact]
    public void Wallnut_Data_HealthStagesCracked1Then2_AndChompSoft()
    {
        var wallnut = Plant(Catalog, "P_04");
        Assert.Equal(4000, wallnut.Health);
        var stages = wallnut.HealthStages;
        Assert.NotNull(stages);
        Assert.Equal(2, stages!.Stages.Count);
        // Most-damaged stage first: < max/3 (1333) -> CRACKED2; else < max*2/3 (2666) -> CRACKED1.
        var cracked2 = stages.Stages[0];
        Assert.Equal("cracked2", cracked2.Id);
        Assert.Equal(1, cracked2.HealthBelowNumerator);
        Assert.Equal(3, cracked2.HealthBelowDenominator);
        Assert.Equal("anim_face", cracked2.Track);
        Assert.Equal("IMAGE_REANIM_WALLNUT_CRACKED2", cracked2.ImageSymbol);
        Assert.Equal("reanim/Wallnut_cracked2.png", cracked2.ImageFile);
        var cracked1 = stages.Stages[1];
        Assert.Equal("cracked1", cracked1.Id);
        Assert.Equal(2, cracked1.HealthBelowNumerator);
        Assert.Equal(3, cracked1.HealthBelowDenominator);
        Assert.Equal("anim_face", cracked1.Track);
        Assert.Equal("IMAGE_REANIM_WALLNUT_CRACKED1", cracked1.ImageSymbol);
        Assert.Equal("reanim/Wallnut_cracked1.png", cracked1.ImageFile);
        foreach (var stage in stages.Stages)
        {
            Assert.Equal("wallnut_eat_large", stage.Particle);
            Assert.Equal(40f, stage.ParticleOffsetX);
            Assert.Equal(10f, stage.ParticleOffsetY);
            Assert.Equal(4, stage.ParticleZOffset);
        }
        Assert.Equal(0.1f, stages.EatenAnimationRateFps);
        Assert.Equal(10f, stages.ResumeAnimationRateMin);
        Assert.Equal(15f, stages.ResumeAnimationRateMax);

        var chew = wallnut.ChewFeedback;
        Assert.NotNull(chew);
        Assert.Equal("chomp_soft", chew!.SoundCue);
        Assert.Equal("wallnut_eat_small", chew.Particle);
        Assert.Equal(37f, chew.EmitterOffsetX);
        Assert.Equal(40f, chew.EmitterOffsetY);
        Assert.Equal(305000, chew.ParticleZIndex);
    }

    [Fact]
    public void Wallnut_StageFor_MatchesOriginalIntegerComparisons()
    {
        var stages = Plant(Catalog, "P_04").HealthStages!;
        Assert.Null(stages.StageFor(4000, 4000));
        Assert.Null(stages.StageFor(2666, 4000)); // 4000*2/3 = 2666; 2666 is NOT < 2666
        Assert.Equal("cracked1", stages.StageFor(2665, 4000)!.Id);
        Assert.Equal("cracked1", stages.StageFor(1334, 4000)!.Id);
        Assert.Equal("cracked1", stages.StageFor(1333, 4000)!.Id); // 4000/3 = 1333; 1333 is NOT < 1333
        Assert.Equal("cracked2", stages.StageFor(1332, 4000)!.Id);
        Assert.Equal("cracked2", stages.StageFor(1, 4000)!.Id);

        var live = new ActorInstance();
        live.Initialize(Plant(Catalog, "P_04"), 77, 80f, 277f, 2, 2, true);
        Assert.Null(stages.StageFor(live.Health, live.MaxHealth));
        live.ApplyDamage(1334); // 2666
        Assert.Equal(2666, live.Health);
        Assert.Null(stages.StageFor(live.Health, live.MaxHealth));
        live.ApplyDamage(4); // 2662 -> cracked1
        Assert.Equal("cracked1", stages.StageFor(live.Health, live.MaxHealth)!.Id);
        live.ApplyDamage(2662 - 1333); // exactly 1333 -> still cracked1
        Assert.Equal(1333, live.Health);
        Assert.Equal("cracked1", stages.StageFor(live.Health, live.MaxHealth)!.Id);
        live.ApplyDamage(4); // 1329 -> cracked2
        Assert.Equal("cracked2", stages.StageFor(live.Health, live.MaxHealth)!.Id);
    }

    // ---------------------------------------------------------------- Wallnut blink (r24-blink; shared RNG r57)

    [Fact]
    public void Wallnut_BlinkData_IsOriginalNutBlinkContract()
    {
        var catalog = Catalog;
        var blink = Plant(catalog, "P_04").Blink;
        Assert.NotNull(blink);
        Assert.Equal(15f, blink!.RateFps); // original blink reanim rate DAT_0067967c = 15 fps
        Assert.Equal(400, blink.InitialDelayMinTicks); // r57: generic PlantInitialize 400 + Rand(400)
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(1000, blink.InitialOverrideMinTicks); // nut-family second PlantInitialize draw
        Assert.Equal(1000, blink.InitialOverrideJitterTicks);
        Assert.Equal(400, blink.PreRollMinTicks); // DoBlink always burns 400 + Rand(400) first
        Assert.Equal(400, blink.PreRollJitterTicks);
        Assert.Equal(1000, blink.RepeatDelayMinTicks); // then 1000 + Rand(1000) for the nut family
        Assert.Equal(1000, blink.RepeatDelayJitterTicks);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal("anim_eye", blink.HideTrackPrefix);
        Assert.Equal("body", blink.AttachTo); // r58: nut blink attaches to the body reanim
        Assert.Equal(10, blink.ClipRoll); // r58: one Rand(10) bucket draw, weights 1/6/3
        Assert.Equal(new[] { "anim_blink_twitch", "anim_blink_twice", "anim_blink_thrice" },
            blink.Clips.Select(c => c.Animation));
        Assert.Equal(new[] { 1, 6, 3 }, blink.Clips.Select(c => c.Weight));
        Assert.Equal(new[] { 5, 7, 11 }, blink.Clips.Select(c => c.Frames));
        // r57 / R56-A01-A02: every body-reanim plant declares both the PlantInitialize body-rate
        // contract and the generic blink countdown block; clips may be empty (countdown parity).
        var bodyReanimPlants = catalog.Plants.Where(p => p.Reanim is not null).ToList();
        Assert.Equal(32, bodyReanimPlants.Count); // r155: + P_32 MAGNET_SHROOM (r153: + P_31 PUMPKIN; r150: + P_29 SPLIT_PEA, P_30 STARFRUIT; r147: + P_28 BLOVER)
        foreach (var plant in bodyReanimPlants)
        {
            Assert.NotNull(plant.BodyRate);
            Assert.True(plant.BodyRate!.InitialMinFps > 0f && plant.BodyRate.InitialMaxFps > plant.BodyRate.InitialMinFps);
            Assert.NotNull(plant.Blink);
            Assert.True(plant.Blink!.InitialDelayMinTicks >= 0 && plant.Blink.InitialDelayJitterTicks >= 0);
        }
        var peaBlink = Plant(catalog, "P_01").Blink!;
        // r58: original AttachBlinkAnim has a default anim_blink branch (15 fps, once-hold, no
        // clip-selection RNG draw); pea family attaches it to the head reanim's anim_face.
        var peaClip = Assert.Single(peaBlink.Clips);
        Assert.Equal("anim_blink", peaClip.Animation);
        Assert.Equal(3, peaClip.Frames);
        Assert.Equal(0, peaBlink.ClipRoll); // no Rand() for the default branch
        Assert.Equal("head", peaBlink.AttachTo);
        Assert.Equal("anim_face", peaBlink.AttachTrack);
        Assert.Equal("anim_idle", Plant(catalog, "P_02").Blink!.AttachTrack); // SunFlower.json has no anim_face
        Assert.Equal("anim_idle", Plant(catalog, "P_17").Blink!.AttachTrack); // Lilypad.json has no anim_face
        Assert.Equal(3, Assert.Single(Plant(catalog, "P_05").Blink!.Clips).Frames); // PotatoMine anim_blink 32..34
        Assert.Equal(4, Assert.Single(Plant(catalog, "P_23").Blink!.Clips).Frames); // Torchwood anim_blink 0..3
        foreach (var noBlink in new[] { "P_03", "P_07", "P_12", "P_13", "P_16" })
            Assert.Empty(Plant(catalog, noBlink).Blink!.Clips); // no anim_blink layer / deferred multi-head Three-peater
        var threeBlink = Plant(catalog, "P_19").Blink!;
        Assert.Equal(3, threeBlink.ClipRoll);
        Assert.Equal(new[] { "anim_blink1", "anim_blink2", "anim_blink3" }, threeBlink.Clips.Select(c => c.Animation));
        Assert.Equal(400, peaBlink.InitialDelayMinTicks);
        Assert.Equal(400, peaBlink.InitialDelayJitterTicks);
        Assert.Equal(0, peaBlink.InitialOverrideJitterTicks);
        Assert.Equal(0, peaBlink.RepeatDelayJitterTicks);
        Assert.Equal(15f, Plant(catalog, "P_01").BodyRate!.OverrideMinFps);
        Assert.Equal(20f, Plant(catalog, "P_01").BodyRate!.OverrideMaxFps);
        Assert.Equal(12f, Plant(catalog, "P_05").BodyRate!.FixedFps);
        Assert.Equal(4000, Plant(catalog, "P_05").Blink!.ArmedDelayJitterTicks);
        // r116: P_18 Squash now carries Award-card reanim presentation data (BodyRate/Blink);
        // its behaviour/components are still dataOnly and remain 3-2 scope.
        Assert.NotNull(Plant(catalog, "P_18").BodyRate);
        Assert.NotNull(Plant(catalog, "P_18").Blink);
        // W4 4-1: P_25 SEA_SHROOM is implemented (shooter/placement/sleep); P_26 PLANTERN is a
        // body-reanim implemented plant with the generic PlantInitialize rate + blink contract.
        Assert.Equal(ActorImplementationStatus.Implemented, Plant(catalog, "P_25").Status);
        Assert.NotNull(Plant(catalog, "P_25").BodyRate);
        var seaBlink = Plant(catalog, "P_25").Blink!;
        Assert.Equal("SeaShroom", Plant(catalog, "P_25").Reanim!.Body);
        Assert.Equal("anim_idle", Plant(catalog, "P_25").Reanim!.BodyIdle);
        Assert.Equal("anim_face", seaBlink.AttachTrack);
        Assert.Equal(0, seaBlink.ClipRoll);
        var seaClip = Assert.Single(seaBlink.Clips);
        Assert.Equal("anim_blink", seaClip.Animation);
        Assert.Equal(4, seaClip.Frames);
        // r116 3-9: P_24 TALL_NUT is implemented: nut-family blink contract with its real
        // anim_blink_twice/thrice clips (7/3 weight, 7/11 frames) on anim_idle; P_26 PLANTERN
        // remains a non-reanim plant with no BodyRate.
        Assert.NotNull(Plant(catalog, "P_24").BodyRate);
        var tallBlink = Plant(catalog, "P_24").Blink!;
        Assert.Equal(new[] { "anim_blink_twice", "anim_blink_thrice" }, tallBlink.Clips.Select(c => c.Animation));
        Assert.Equal(new[] { 7, 3 }, tallBlink.Clips.Select(c => c.Weight));
        Assert.Equal(new[] { 7, 11 }, tallBlink.Clips.Select(c => c.Frames));
        Assert.Equal("anim_idle", tallBlink.AttachTrack);
        Assert.Equal(10, tallBlink.ClipRoll);
        Assert.True(Plant(catalog, "P_24").HealthStages!.BlockBlinkInLastStage);
        Assert.Equal(ActorImplementationStatus.Implemented, Plant(catalog, "P_26").Status);
        Assert.NotNull(Plant(catalog, "P_26").BodyRate);
        Assert.Equal("Plantern", Plant(catalog, "P_26").Reanim!.Body);
        Assert.Equal("anim_idle", Plant(catalog, "P_26").Reanim!.BodyIdle);
        var planternBlink = Assert.Single(Plant(catalog, "P_26").Blink!.Clips);
        Assert.Equal("anim_blink", planternBlink.Animation);
        Assert.Equal(5, planternBlink.Frames);
        Assert.Equal("anim_face", Plant(catalog, "P_26").Blink!.AttachTrack);
        Assert.Equal(0, Plant(catalog, "P_26").Blink!.ClipRoll);
    }

    [Fact]
    public void PlantBlinkState_WallnutClipDurations_AreFullLastFrameAt15Fps()
    {
        var blink = Plant(Catalog, "P_04").Blink!;
        var state = new PlantBlinkState(blink);
        Assert.False(state.Active);
        Assert.Equal(0, state.Countdown); // PlantBlinkRules rolls it from the shared board RNG at PlantInitialize
        Assert.Equal(new[] { "anim_blink_twitch", "anim_blink_twice", "anim_blink_thrice" }, state.AvailableAnimations);
        // PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD: ceil(frameCount / 15 fps * 100 Hz)
        Assert.Equal(5, state.Definition.Clips[0].Frames);
        Assert.Equal(7, state.Definition.Clips[1].Frames);
        Assert.Equal(11, state.Definition.Clips[2].Frames);
        Assert.Equal(34, state.DurationTicksFor(5));  // anim_blink_twitch 17..21
        Assert.Equal(47, state.DurationTicksFor(7));  // anim_blink_twice 23..29
        Assert.Equal(74, state.DurationTicksFor(11)); // anim_blink_thrice 31..41
    }

    [Fact]
    public void PlantBlinkState_FirstBlinkTiming_FramesAndEndTick_MatchOriginalUpdateBlink()
    {
        var blink = Plant(Catalog, "P_04").Blink!;
        var rng = new Mt19937(777u);
        // Independent oracle for the PlantInitialize draw order (r57): generic body rate 10..15,
        // generic blink 400+Rand(400), then the Wallnut override 1000+Rand(1000).
        _ = rng.NextFloatRange(5f);
        Assert.InRange(400 + rng.NextBelow(400), 400, 799);
        var initial = 1000 + rng.NextBelow(1000);
        var state = new PlantBlinkState(blink) { Countdown = initial };
        for (var tick = 1; tick < initial; tick++)
        {
            state.Step(rng);
            Assert.False(state.Active);
            Assert.Equal(initial - tick, state.Countdown);
        }
        // The tick the countdown reaches 0: DoBlink = 400+Rand(400) pre-roll, 1000+Rand(1000)
        // nut override, then Rand(10) weighted clip pick. Exactly three shared tokens.
        var before = rng.Clone();
        var preRoll = 400 + before.NextBelow(400);
        Assert.InRange(preRoll, 400, 799);
        var expectedRepeat = 1000 + before.NextBelow(1000);
        var hit = before.NextBelow(10);
        var expectedAnimation = hit < 1 ? "anim_blink_twitch" : hit < 7 ? "anim_blink_twice" : "anim_blink_thrice";
        state.Step(rng);
        Assert.True(state.Active);
        Assert.Equal(1, state.StartedBlinks);
        Assert.Equal(expectedRepeat, state.Countdown); // pre-roll overwritten by the nut-family second draw
        Assert.Equal(expectedAnimation, state.ActiveAnimation);
        Assert.Equal(before.StateHash(), rng.StateHash());
        var frames = blink.Clips.Single(c => c.Animation == state.ActiveAnimation).Frames;
        Assert.Equal(frames, state.ActiveFrames);
        Assert.Equal(state.DurationTicksFor(frames), state.ActiveDurationTicks);
        Assert.Equal(0, state.ActiveElapsedTicks);
        Assert.Equal(0f, state.ActiveLocalFrame, 4);

        // Each following tick advances the clip cursor by rate/100 = 0.15 frames.
        for (var i = 1; i < state.ActiveDurationTicks; i++)
        {
            state.Step(rng);
            Assert.True(state.Active, $"blink clip must still be visible at elapsed {i}");
            Assert.Equal(i, state.ActiveElapsedTicks);
            Assert.Equal(i * 0.15f, state.ActiveLocalFrame, 3);
            Assert.Equal(1, state.StartedBlinks);
        }
        // The tick after the last shown frame ends the clip and no new blink starts before 1000 ticks.
        var hashAtEnd = rng.StateHash();
        state.Step(rng);
        Assert.False(state.Active);
        Assert.Equal(1, state.CompletedBlinks);
        Assert.Equal(1, state.StartedBlinks);
        Assert.Equal(hashAtEnd, rng.StateHash()); // active-clip progress and EndBlink never draw
        Assert.InRange(state.Countdown, 1, expectedRepeat);
    }

    [Fact]
    public void PlantBlinkState_DoBlinkPreRoll_IsUnconditional_AndSleepFreezesCountdown()
    {
        var blink = Plant(Catalog, "P_04").Blink!;
        var rng = new Mt19937(0x1234u);
        var state = new PlantBlinkState(blink) { Countdown = 1 };
        // DoBlink's 400+Rand(400) is the first statement, BEFORE the shooting / mine guards.
        var before = rng.Clone();
        var preRoll = 400 + before.NextBelow(400);
        state.Step(rng, asleep: false, blinkBlocked: true);
        Assert.False(state.Active);
        Assert.Equal(preRoll, state.Countdown);
        Assert.Equal(before.StateHash(), rng.StateHash()); // exactly one token, no override/hit

        // Plant::UpdateBlink: mIsAsleep returns before mBlinkCountdown--. Still no draw.
        var frozen = state.Countdown;
        var hash = rng.StateHash();
        for (var i = 0; i < 50; i++)
            state.Step(rng, asleep: true);
        Assert.Equal(frozen, state.Countdown);
        Assert.Equal(hash, rng.StateHash());
    }

    [Fact]
    public void PlantBlinkState_RepeatsEvery1000To1999Ticks_WithOriginalClipWeights()
    {
        var blink = Plant(Catalog, "P_04").Blink!;
        var rng = new Mt19937(0xBEEFu);
        var state = new PlantBlinkState(blink) { Countdown = 1000 + rng.NextBelow(1000) };
        var starts = new List<int>();
        var animations = new List<string>();
        const int totalTicks = 400000;
        for (var tick = 1; tick <= totalTicks; tick++)
        {
            var before = state.StartedBlinks;
            state.Step(rng);
            if (state.StartedBlinks > before)
            {
                starts.Add(tick);
                animations.Add(state.ActiveAnimation);
            }
        }
        // 1000..1999 tick initial + gaps; long run gives ~260 blinks.
        Assert.InRange(starts.Count, 190, 340);
        Assert.InRange(starts[0], 1000, 1999);
        for (var i = 1; i < starts.Count; i++)
            Assert.InRange(starts[i] - starts[i - 1], 1000, 1999);
        // Rand(10): hit 0 twitch, 1..6 twice, 7..9 thrice → 10% / 60% / 30%.
        Assert.Contains("anim_blink_twitch", animations);
        Assert.Contains("anim_blink_twice", animations);
        Assert.Contains("anim_blink_thrice", animations);
        var allowed = blink.Clips.Select(c => c.Animation).ToHashSet();
        Assert.DoesNotContain(animations, a => !allowed.Contains(a));
        var twitch = animations.Count(a => a == "anim_blink_twitch");
        var twice = animations.Count(a => a == "anim_blink_twice");
        var thrice = animations.Count(a => a == "anim_blink_thrice");
        Assert.True(twitch < thrice && thrice < twice,
            $"expected twitch < thrice < twice, got {twitch}/{twice}/{thrice} of {animations.Count}");
        Assert.InRange(twitch / (double)animations.Count, 0.03, 0.20);
        Assert.InRange(twice / (double)animations.Count, 0.45, 0.75);
        Assert.InRange(thrice / (double)animations.Count, 0.18, 0.45);

        // Same seed + same initial countdown draw reproduces the same clip sequence.
        var replayRng = new Mt19937(0xBEEFu);
        var replay = new PlantBlinkState(blink) { Countdown = 1000 + replayRng.NextBelow(1000) };
        var replayed = new List<string>();
        var replayedStarts = new List<int>();
        for (var tick = 1; tick <= starts[^1]; tick++)
        {
            var before = replay.StartedBlinks;
            replay.Step(replayRng);
            if (replay.StartedBlinks > before)
            {
                replayed.Add(replay.ActiveAnimation);
                replayedStarts.Add(tick);
            }
        }
        Assert.Equal(animations, replayed);
        Assert.Equal(starts, replayedStarts);
    }

    // ---------------------------------------------------------------- Plant shadow template (r24-shadow)

    [Fact]
    public void CherryBombAndWallnut_DeclareTheGenericPlantShadowTemplate()
    {
        var catalog = Catalog;
        var template = Plant(catalog, "P_02").Shadow;
        Assert.NotNull(template);
        // P_01/P_02 already had the generic Plant::DrawShadow template; P_03/P_04 must match it
        // field-for-field (same texture, source draw parameter relative to original mY=rowY, scale and z).
        foreach (var id in new[] { "P_01", "P_02", "P_03", "P_04" })
        {
            var shadow = Plant(catalog, id).Shadow;
            Assert.NotNull(shadow);
            Assert.Equal("plantshadow.png", shadow!.Texture);
            Assert.Equal(-3f, shadow.OffsetX);
            Assert.Equal(51f, shadow.OffsetY); // r60: raw source parameter (-3,51) relative to original mY=rowY
            Assert.Equal(1f, shadow.ScaleX);
            Assert.Equal(1f, shadow.ScaleY);
            Assert.Equal(0, shadow.ZIndex);
            Assert.Equal("actor", shadow.Layer);
            Assert.Equal(template!.Texture, shadow.Texture);
            Assert.Equal(template.OffsetX, shadow.OffsetX);
            Assert.Equal(template.OffsetY, shadow.OffsetY);
            Assert.Equal(template.ScaleX, shadow.ScaleX);
            Assert.Equal(template.ScaleY, shadow.ScaleY);
            Assert.Equal(template.ZIndex, shadow.ZIndex);
        }
    }

    [Fact]
    public void ImplementedPlantsWithReanim_WithoutShadow_AreFlaggedByCatalogGuard()
    {
        var catalog = Catalog;
        var missing = catalog.Plants
            .Where(p => p.Status == ActorImplementationStatus.Implemented && p.Reanim is not null && p.Shadow is null)
            .Select(p => p.Id).ToList();
        // The reported plants are fixed: no longer part of the missing set and not warned about.
        Assert.DoesNotContain("P_03", missing);
        Assert.DoesNotContain("P_04", missing);
        Assert.DoesNotContain(catalog.Warnings, w => w.Contains("P_03") && w.Contains("shadow"));
        Assert.DoesNotContain(catalog.Warnings, w => w.Contains("P_04") && w.Contains("shadow"));
        // Any remaining implemented plant without a shadow must be surfaced by the guard so a
        // future new plant cannot silently ship without one again.
        foreach (var id in missing)
            Assert.Contains(catalog.Warnings, w => w.Contains(id) && w.Contains("shadow") && w.Contains("implemented plant"));
        // P_02/Sunflower is the reference template used above and must never be flagged.
        Assert.DoesNotContain(catalog.Warnings, w => w.Contains("P_02") && w.Contains("shadow"));
    }

    // ---------------------------------------------------------------- CherryBomb component

    [Fact]
    public void CherryBomb_FuseCountdown100_ThenExplodesWithPixelGeometry_CuesAndRemoves()
    {
        var catalog = Catalog;
        var cherry = Plant(catalog, "P_03");
        var host = new TestHost(1234);
        const float x = 200f, y = 300f;
        var actor = ActorSimulation.Spawn(catalog, cherry, 500, x, y, 2, 2, true, host);

        Assert.Equal(100, actor.StateTimer);
        // PlantInitialize: FOLEY_REVERSE_EXPLOSION at spawn, nothing else.
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        Assert.Empty(host.ExplosionSpecs);
        Assert.False(actor.RemoveRequested);
        Assert.True(actor.IsAlive);

        for (var tick = 1; tick <= 99; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
            Assert.Equal(100 - tick, actor.StateTimer);
        }
        Assert.Empty(host.ExplosionSpecs);
        Assert.Empty(host.Events.Where(e => e.Type == ActorEventType.Explosion));
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        Assert.True(actor.IsAlive);
        Assert.False(actor.RemoveRequested);

        host.Tick = 100;
        ActorSimulation.Step(actor, host);

        Assert.Single(host.ExplosionSpecs);
        var spec = host.ExplosionSpecs[0];
        Assert.Equal(actor.Handle, spec.ActorHandle);
        Assert.Equal(1800, spec.Damage);
        Assert.Equal(x + 40f, spec.CenterX); // mX + mWidth/2
        Assert.Equal(y + 40f, spec.CenterY); // mY + mHeight/2
        Assert.Equal(115f, spec.RadiusPixels);
        Assert.Equal(1, spec.RowSpan);
        Assert.Equal(2, spec.Row);
        // DoSpecial order: CHERRYBOMB then JUICY; Powie reported after damage; Die same tick.
        Assert.Equal(new[] { "reverse_explosion", "cherrybomb", "juicy" }, host.Cues);
        var explosion = host.Events.Single(e => e.Type == ActorEventType.Explosion);
        Assert.Equal(actor.Handle, explosion.ActorHandle);
        Assert.Equal(1800, explosion.A);
        Assert.Equal(115, explosion.B);
        Assert.Equal(1, explosion.C);
        Assert.Equal(x + 40f, explosion.X);
        Assert.Equal(y + 40f, explosion.Y);
        Assert.Equal(0, actor.StateTimer);
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.False(actor.IsAlive);

        // No second detonation on later steps.
        for (var tick = 101; tick <= 130; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
        }
        Assert.Single(host.ExplosionSpecs);
        Assert.Equal(3, host.Cues.Count);
    }

    [Fact]
    public void CherryBomb_PreviewOrAiDisabled_IsSilentAndNeverExplodes()
    {
        var catalog = Catalog;
        var cherry = Plant(catalog, "P_03");
        var host = new TestHost(77);
        var preview = ActorSimulation.Spawn(catalog, cherry, 1, 200f, 300f, 2, 2, true, host, isPreview: true);
        var disabled = ActorSimulation.Spawn(catalog, cherry, 2, 200f, 300f, 2, 2, false, host);
        Assert.Empty(host.Cues);
        for (var tick = 1; tick <= 130; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(preview, host);
            ActorSimulation.Step(disabled, host);
        }
        Assert.Empty(host.ExplosionSpecs);
        Assert.True(preview.IsAlive);
        Assert.True(disabled.IsAlive);
    }

    [Fact]
    public void ExplosionGeometry_IsInclusiveCircleAgainstZombieBodyRect()
    {
        // r119 centre (240,340), radius 115; zombie actor Y is original mPosY -> rect top = actorY.
        const float cx = 240f, cy = 340f, r = 115f, zy = cy;
        // Rect x = [zx+36, zx+78]: touches circle at zx+78 == cx-r (zx=47) / zx+36 == cx+r (zx=319).
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 46f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 47f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, zy));
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 319f, zy));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 320f, zy));
        // Vertical: top = zy (mPosY); a rect starting 115 below the centre still touches, 116 does not
        // (zombie x=200 puts the circle centre inside the body's x range, dx=0).
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, cy + 115f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, 200f, cy + 116f));
        // Diagonal corner distance: rect left = cx+dx, top = cy+60 -> sqrt(dx^2+60^2) vs 115.
        // dx=98 -> 114.93 (hit); dx=99 -> 115.76 (miss).
        Assert.True(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, cx + 98f - 36f, cy + 60f));
        Assert.False(ExplosionGeometry.OverlapsZombieBody(cx, cy, r, cx + 99f - 36f, cy + 60f));
    }

    [Fact]
    public void FuseExplosion_LegacyHostOverload_StillReceivesApproximateColumnRequest()
    {
        var catalog = Catalog;
        var host = new LegacyOnlyHost(5);
        var actor = ActorSimulation.Spawn(catalog, Plant(catalog, "P_03"), 9, 200f, 300f, 2, 2, true, host);
        for (var tick = 1; tick <= 100; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(actor, host);
        }
        // IActorHost's default overload forwards to the legacy method for hosts that do not
        // implement the pixel overload: 115px rounds to legacy radiusColumns 0 (=> 80px).
        Assert.Single(host.LegacyExplosions);
        Assert.Equal(1800, host.LegacyExplosions[0].Damage);
        Assert.Equal(0, host.LegacyExplosions[0].RadiusColumns);
        Assert.Equal(1, host.LegacyExplosions[0].RadiusRows);
    }

    // ---------------------------------------------------------------- Wallnut chew feedback

    [Fact]
    public void ChewingWallnut_PlaysChompSoftAndEmitsMouthParticleEvents()
    {
        var catalog = Catalog;
        var host = new TestHost(31);
        var walnut = ActorSimulation.Spawn(catalog, Plant(catalog, "P_04"), 100, 80f, 277f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.Zombies[0], 200, 140f, 240f, 2, 0, true, host);
        host.PlantInstance = walnut;
        host.ZombieInstance = zombie;
        host.Instances[walnut.Handle] = walnut;

        for (var tick = 1; tick <= 160; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(walnut, host);
        }

        var chewEffects = host.Events.Where(e => e.Type == ActorEventType.ChewEffect).ToList();
        var chewParticles = host.Events.Where(e => e.Type == ActorEventType.ChewParticle).ToList();
        Assert.True(chewEffects.Count >= 2, $"expected at least two chew beats, got {chewEffects.Count}");
        Assert.Equal(chewEffects.Count, chewParticles.Count);
        Assert.Equal(chewEffects.Count, host.Cues.Count(c => c == "chomp_soft"));
        Assert.DoesNotContain("chomp", host.Cues); // plain FOLEY_CHOMP must not fire for Wall-nut
        foreach (var particle in chewParticles)
        {
            Assert.Equal(walnut.Handle, particle.ActorHandle);
            Assert.Equal(zombie.Handle, particle.TargetHandle);
            Assert.Equal(zombie.X + 37f, particle.X, 3);
            Assert.Equal(zombie.Y + 40f, particle.Y, 3);
        }
        Assert.True(walnut.Health < 4000, "host must route the chew damage to the Wall-nut");
        Assert.True(walnut.RecentlyEatenCountdown > 0);
    }

    [Fact]
    public void ChewingOrdinaryPlant_KeepsDefaultChompCueAndNoChewParticle()
    {
        var catalog = Catalog;
        var host = new TestHost(33);
        var plantDef = Plant(catalog, "P_02");
        var plant = ActorSimulation.Spawn(catalog, plantDef, 101, 80f, 277f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(catalog, catalog.Zombies[0], 201, 140f, 240f, 2, 0, true, host);
        host.PlantInstance = plant;
        host.ZombieInstance = zombie;
        host.Instances[plant.Handle] = plant;

        for (var tick = 1; tick <= 90; tick++)
        {
            host.Tick = tick;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(plant, host);
        }
        var chewEffects = host.Events.Count(e => e.Type == ActorEventType.ChewEffect);
        Assert.True(chewEffects > 0);
        Assert.Equal(chewEffects, host.Cues.Count(c => c == "chomp"));
        Assert.DoesNotContain("chomp_soft", host.Cues);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ChewParticle);
    }

    // ---------------------------------------------------------------- particle catalog + simulation

    [Fact]
    public void ParticleCatalog_HasOriginalSystemsAndTextureSheets()
    {
        var catalog = ParticleCatalog.Default;
        Assert.True(catalog.Systems.TryGetValue("powie", out var powie));
        Assert.Equal(3, powie.Emitters.Count);
        Assert.Equal("Powie", powie.SourceName);
        Assert.Equal(4, powie.EffectId);
        Assert.Equal(new[] { "PowieSmallClouds", "PowieBigClouds", "PowieWord" }, powie.Emitters.Select(e => e.Name));
        Assert.Equal(new[] { "IMAGE_EXPLOSIONCLOUD", "IMAGE_EXPLOSIONCLOUD", "IMAGE_EXPLOSIONPOWIE" }, powie.Emitters.Select(e => e.Image));
        Assert.Equal(200, powie.Emitters[0].SystemDuration.Evaluate(0f, .5f));
        Assert.Equal(50, powie.Emitters[2].SystemDuration.Evaluate(0f, .5f));
        Assert.Equal(100f, powie.Emitters[2].ParticleDuration.Evaluate(0f, .5f)); // empty track -> default 100

        Assert.True(catalog.Systems.TryGetValue("wallnut_eat_large", out var large));
        Assert.Equal(36, large.EffectId);
        Assert.Equal("WallnutEatLarge", large.SourceName);
        Assert.Single(large.Emitters);
        Assert.Equal("IMAGE_WALLNUTPARTICLESLARGE", large.Emitters[0].Image);
        Assert.Equal(5, large.Emitters[0].ImageFrames);
        Assert.Equal(1, large.Emitters[0].EmitterTypeId);
        Assert.Equal(6, (int)large.Emitters[0].SpawnMaxLaunched.Evaluate(0f, .5f));

        Assert.True(catalog.Systems.TryGetValue("wallnut_eat_small", out var small));
        Assert.Equal(37, small.EffectId);
        Assert.Equal("WallnutEatSmall", small.SourceName);
        Assert.Equal(0, small.Emitters[0].EmitterTypeId);
        Assert.Equal(3, (int)small.Emitters[0].SpawnMaxLaunched.Evaluate(0f, .5f));

        Assert.Equal("particles/ExplosionCloud.png", catalog.Images["IMAGE_EXPLOSIONCLOUD"].File);
        Assert.Equal(1, catalog.Images["IMAGE_EXPLOSIONCLOUD"].Columns);
        Assert.Equal("particles/ExplosionPowie.png", catalog.Images["IMAGE_EXPLOSIONPOWIE"].File);
        Assert.Equal(5, catalog.Images["IMAGE_WALLNUTPARTICLESLARGE"].Columns);
        Assert.Equal(1, catalog.Images["IMAGE_WALLNUTPARTICLESLARGE"].Rows);
        Assert.Equal(5, catalog.Images["IMAGE_WALLNUTPARTICLESSMALL"].Columns);
    }

    [Fact]
    public void ParticleTrack_Evaluate_FollowsFloatTrackEvaluate()
    {
        var track = new ParticleTrackDefinition
        {
            Nodes = new List<EmitterTrackNode>
            {
                new() { T = 0.4f, Lo = 0.15f, Hi = 0.15f },
                new() { T = 1f, Lo = 1f, Hi = 1f },
            },
        };
        Assert.Equal(0.15f, track.Evaluate(0f, 0f), 5);
        Assert.Equal(0.15f, track.Evaluate(0.4f, 0f), 5);
        Assert.Equal(0.575f, track.Evaluate(0.7f, 0f), 5);
        Assert.Equal(1f, track.Evaluate(1f, 0f), 5);
        var range = new ParticleTrackDefinition { Nodes = new List<EmitterTrackNode> { new() { T = 0f, Lo = 0.5f, Hi = 1.5f } } };
        Assert.Equal(0.5f, range.Evaluate(0f, 0f), 5);
        Assert.Equal(1.5f, range.Evaluate(0f, 1f), 5);
        Assert.Equal(1f, range.Evaluate(0f, .5f), 5);
        var empty = new ParticleTrackDefinition { Default = 100f };
        Assert.False(empty.IsSet);
        Assert.Equal(100f, empty.Evaluate(0.3f, 0.77f));
        Assert.Equal(0f, empty.EvaluateFromLast(-1f, 0f));
        var zero = new ParticleTrackDefinition();
        Assert.True(zero.IsConstantZero());
    }

    [Fact]
    public void Powie_Simulation_SpawnsThreeEmitters_WordLives50Ticks_CloudsEndBy200()
    {
        var catalog = ParticleCatalog.Default;
        var state = new ParticleEffectState(catalog.Systems["powie"], 240f, 340f, 0xC0FFEEu);
        var items = new List<ParticleRenderItem>();
        state.FillRenderItems(items);

        // Constructor ran each emitter's first Update: all three emitters have spawned.
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD");
        Assert.Equal(50, state.EmitterDuration(2));
        Assert.Equal(200, state.EmitterDuration(0));
        Assert.Equal(200, state.EmitterDuration(1));

        var word = items.Single(i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.Equal(240f, word.X, 3);
        Assert.Equal(340f, word.Y, 3);
        Assert.Equal(1f, word.ScaleX, 3);
        Assert.Equal(1f, word.Alpha, 3);
        Assert.Equal(0, word.Frame);

        // PowieWord lives 50 ticks: present through Update 49, gone at Update 50.
        for (var i = 0; i < 48; i++) state.Step(); // Updates=48
        state.FillRenderItems(items);
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        state.Step(); // Updates=49 -> emitter age 49, still alive
        state.FillRenderItems(items);
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        state.Step(); // Updates=50 -> word emitter dies and is cleared
        state.FillRenderItems(items);
        Assert.DoesNotContain(items, i => i.ImageSymbol == "IMAGE_EXPLOSIONPOWIE");
        Assert.False(state.Finished);

        // Clouds spread out from the explosion centre and stop spawning at their caps.
        var clouds = items.Where(i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD").ToList();
        Assert.NotEmpty(clouds);
        Assert.All(clouds, c =>
        {
            var dx = c.X - 240f;
            var dy = c.Y - 340f;
            Assert.True(dx * dx + dy * dy > 1.0f, "clouds must have travelled away from the centre");
        });

        // Run to the end: everything is cleared by 200 updates.
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(14 + 14 + 1, state.TotalSpawned); // spawnMaxLaunched caps + one Powie word
    }

    [Fact]
    public void Powie_Simulation_IsDeterministicPerSeed_AndIndependentOfRenderRate()
    {
        var def = ParticleCatalog.Default.Systems["powie"];
        var a = new ParticleEffectState(def, 100f, 200f, 424242u);
        var b = new ParticleEffectState(def, 100f, 200f, 424242u);
        var c = new ParticleEffectState(def, 100f, 200f, 424243u);
        var ia = new List<ParticleRenderItem>();
        var ib = new List<ParticleRenderItem>();
        var ic = new List<ParticleRenderItem>();
        a.FillRenderItems(ia); b.FillRenderItems(ib); c.FillRenderItems(ic);
        Assert.Equal(ia.Count, ib.Count);
        Assert.Equal(ia.Count, ic.Count);
        for (var i = 0; i < 30; i++) { a.Step(); b.Step(); c.Step(); }
        a.FillRenderItems(ia); b.FillRenderItems(ib); c.FillRenderItems(ic);
        Assert.Equal(ia.Count, ib.Count);
        for (var i = 0; i < ia.Count; i++)
        {
            Assert.Equal(ia[i].X, ib[i].X, 4);
            Assert.Equal(ia[i].Y, ib[i].Y, 4);
            Assert.Equal(ia[i].Alpha, ib[i].Alpha, 4);
            Assert.Equal(ia[i].SpinRadians, ib[i].SpinRadians, 4);
        }
        Assert.True(ia.Zip(ic, (x, y) => Math.Abs(x.X - y.X) + Math.Abs(x.Y - y.Y)).Any(d => d > 0.01));
        // Alpha fades with particle/systemAlpha tracks (no permanent opaque clouds).
        Assert.Contains(ia, i => i.ImageSymbol == "IMAGE_EXPLOSIONCLOUD" && i.Alpha < 1f);
    }

    [Fact]
    public void WallnutEatLarge_Simulation_SpawnsUpToSixParticles_AndDies()
    {
        var state = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_large"], 160f, 290f, 0xBEEFu);
        var items = new List<ParticleRenderItem>();
        // Powie-style spawnRate 50/s: 0 particles at construction, first particles on later ticks.
        Assert.Equal(0, state.LiveParticleCount);
        for (var i = 0; i < 40; i++) state.Step();
        state.FillRenderItems(items);
        Assert.Equal(6, state.TotalSpawned);
        Assert.NotEmpty(items);
        Assert.True(items.Count <= 6);
        Assert.All(items, i => Assert.Equal("IMAGE_WALLNUTPARTICLESLARGE", i.ImageSymbol));
        Assert.All(items, i => Assert.InRange(i.Frame, 0, 4));
        Assert.Contains(items, i => i.ScaleX is >= 0.8999f and <= 1.1001f);
        // Particles start near (plant mX+40 + [-30..10], mY+10 + [-10..30]) and fly up-left/up-right.
        Assert.All(items, i =>
        {
            Assert.InRange(i.X, 160f - 30f - 80f, 160f + 10f + 80f);
            Assert.InRange(i.Y, 290f - 10f - 80f, 290f + 30f + 20f);
        });
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(6, state.TotalSpawned);
    }

    [Fact]
    public void WallnutEatSmall_Simulation_SpawnsUpToThreeParticles_AtEmitterOffsets()
    {
        var state = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_small"], 177f, 280f, 0x5EEDu);
        var items = new List<ParticleRenderItem>();
        for (var i = 0; i < 20; i++) state.Step();
        state.FillRenderItems(items);
        Assert.Equal(3, state.TotalSpawned);
        Assert.NotEmpty(items);
        Assert.All(items, i => Assert.Equal("IMAGE_WALLNUTPARTICLESSMALL", i.ImageSymbol));
        Assert.All(items, i => Assert.InRange(i.Frame, 0, 4));
        Assert.All(items, i =>
        {
            // EMITTER_CIRCLE radius 0..10 around the mouth point.
            Assert.InRange(i.X, 177f - 10f - 60f, 177f + 10f + 60f);
            Assert.InRange(i.Y, 280f - 10f - 60f, 280f + 10f + 60f);
        });
        for (var i = 0; i < 200; i++) state.Step();
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
        Assert.Equal(3, state.TotalSpawned);
    }

    // ---------------------------------------------------------------- test host

    private sealed class TestHost : IActorHost
    {
        public TestHost(uint seed) => Rng = new Mt19937(seed);

        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorInstance? PlantInstance { get; set; }
        public ActorInstance? ZombieInstance { get; set; }
        public Dictionary<long, ActorInstance> Instances { get; } = new();
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();

        public float GetRowY(int row) => 240f; // rowTop(280) - 40: the zombie reanim origin

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieInstance is { IsAlive: true } zombie)
            {
                target = new ActorTarget(zombie.Handle, zombie.ActorId, zombie.X, zombie.Y, zombie.Row, zombie.Health, zombie.Definition);
                return true;
            }
            target = default;
            return false;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            if (PlantInstance is { IsAlive: true } plant && plant.Row == actor.Row &&
                plant.X <= actor.X + 20f && actor.X - plant.X <= 60f)
            {
                target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health, plant.Definition);
                return true;
            }
            target = default;
            return false;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            if (Instances.TryGetValue(target.Handle, out var victim))
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) => ExplosionSpecs.Add(spec);
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    /// <summary>Host implementing only the legacy overload: must still receive the default-forwarded request.</summary>
    private sealed class LegacyOnlyHost : IActorHost
    {
        public LegacyOnlyHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<ExplosionRequest> LegacyExplosions { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 240f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) =>
            LegacyExplosions.Add(new ExplosionRequest(source.Handle, damage, radiusColumns, radiusRows, source.X, source.Y, source.Row));
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
