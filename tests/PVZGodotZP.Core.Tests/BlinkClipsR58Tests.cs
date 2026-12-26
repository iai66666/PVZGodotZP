using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r58 visible idle blink clips (critic-r57-a P3): original Plant::AttachBlinkAnim (EN 0x463f30 /
/// GOTY Plant.cpp:2891-3013) has a default anim_blink branch for every body reanim that owns the
/// anim_blink layer, plus the nut-family Rand(10) weights. These tests lock the data contract and
/// its shared-RNG consequences: plain clips consume NO clip-selection draw; Wall-nut still
/// consumes exactly preRoll + repeat + Rand(10). Asset spans/frames are asserted separately by
/// the Godot BlinkClipsR58Probe against startup_slice JSONs + real ReanimPlayers.
/// </summary>
public class BlinkClipsR58Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(NullActorHost host, string actorId, long handle = 1)
    {
        var catalog = Catalog;
        return ActorSimulation.Spawn(catalog, catalog.Get(actorId), handle, 200f, 277f, 2, 2,
            true, host);
    }

    private static void Step(NullActorHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void BlinkClipData_FollowsOriginalAttachBlinkAnimBranches()
    {
        var catalog = Catalog;
        var visible = catalog.Plants.Where(p => p.Reanim is not null && p.Blink!.Clips.Count > 0)
            .Select(p => p.Id).OrderBy(id => id).ToArray();
        Assert.Equal(new[]
        {
            "P_01", "P_02", "P_04", "P_05", "P_06", "P_08", "P_09", "P_10", "P_11", "P_14", "P_15", "P_17", "P_18", "P_19", "P_20", "P_21", "P_22", "P_23", "P_24", "P_25", "P_26", "P_27", "P_29", "P_30", "P_32", "P_33", "P_35", "P_37", "P_38", "P_40", "P_41", "P_42", "P_43", "P_44", "P_45", "P_46", "P_47", "P_48", "P_49"
        }, visible); // W5 M1: P_33 Cabbagepult anim_blink 5f; R99: P_35 Kernel-pult reward art (anim_blink 5f, attach anim_face)
        // Original reanims without an anim_blink layer have no overlay. P_19 is now in the list:
        // r118 A-15 wires its three per-head anim_blink1/2/3 clips and Rand(3).
        foreach (var id in new[] { "P_03", "P_07", "P_12", "P_13", "P_16" })
        {
            var noClips = catalog.Get(id).Blink!;
            Assert.Empty(noClips.Clips);
            Assert.Equal(0, noClips.ClipRoll);
        }

        var expected = new (string Id, string Animation, int Frames, string AttachTo, string AttachTrack)[]
        {
            ("P_01", "anim_blink", 3, "head", "anim_face"),
            ("P_02", "anim_blink", 3, "body", "anim_idle"),
            ("P_05", "anim_blink", 3, "body", "anim_face"),
            ("P_06", "anim_blink", 3, "head", "anim_face"),
            ("P_08", "anim_blink", 3, "head", "anim_face"),
            ("P_09", "anim_blink", 3, "body", "anim_face"),
            ("P_10", "anim_blink", 3, "body", "anim_face"),
            ("P_11", "anim_blink", 3, "body", "anim_face"),
            ("P_14", "anim_blink", 3, "body", "anim_face"),
            ("P_15", "anim_blink", 3, "body", "anim_face"),
            ("P_17", "anim_blink", 3, "body", "anim_idle"),
            // r116: Squash reanim/Blink data is wired for the 3-1 Award card (still dataOnly for behaviour).
            ("P_18", "anim_blink", 5, "body", "anim_face"),
            // r116 3-4: TangleKelp default anim_blink branch, 3 frames attached to anim_face.
            ("P_20", "anim_blink", 3, "body", "anim_face"),
            // r116 3-5: Jalapeno award metadata only (still dataOnly): anim_blink 5f, no anim_face -> anim_idle.
            ("P_21", "anim_blink", 5, "body", "anim_idle"),
            ("P_22", "anim_blink", 3, "body", "anim_face"),
            ("P_23", "anim_blink", 4, "body", "anim_face"),
            // r116 3-10: P_25 SEA_SHROOM award-card metadata only (still dataOnly): default anim_blink
            // branch, SeaShroom.json anim_blink frames 0..3 = 4 frames, attached to body anim_face.
            ("P_25", "anim_blink", 4, "body", "anim_face"),
            // W4 4-1: P_26 PLANTERN implemented; Plantern.json anim_blink 0..4 = 5 frames on anim_face.
            ("P_26", "anim_blink", 5, "body", "anim_face"),
            // r144 P_27 CACTUS implemented; Cactus.json anim_blink 0..4 = 5 frames on anim_face.
            ("P_27", "anim_blink", 5, "body", "anim_face"),
            // R99 P_35 KERNEL_PULT reward art (still dataOnly): Cornpult.json anim_blink 0..4 = 5f, attach anim_face.
            ("P_35", "anim_blink", 5, "body", "anim_face"),
        // W5 M6 P_37 GARLIC: Garlic.json anim_blink (clip 3f, head anim_face).
        ("P_37", "anim_blink", 3, "head", "anim_face"),
        // W5 M7 P_38 UMBRELLA_LEAF: Umbrellaleaf.json anim_blink 0..3 4f, head anim_face.
        ("P_38", "anim_blink", 4, "head", "anim_face"),
        // R146 P1 GatlingPea/GloomShroom/WinterMelon/SpikeRock single blink clips.
        ("P_41", "anim_blink", 3, "head", "anim_face"),
        ("P_43", "anim_blink", 5, "body", "anim_face"),
        ("P_45", "anim_blink", 5, "body", "anim_face"),
        ("P_47", "anim_blink", 3, "body", "anim_face"),
        // R147 P2 Cattail/GoldMagnet single blink clips.
        ("P_44", "anim_blink", 5, "body", "anim_face"),
        ("P_46", "anim_blink", 3, "body", "anim_face"),
        // R148 P3a CobCannon single blink clip.
        ("P_48", "anim_blink", 3, "body", "anim_face"),
        // R149 P3b Imitater (base unwarped body, before morph filter) single blink.
        ("P_49", "anim_blink", 3, "body", "anim_face"),
        };
        // R146 P42 TwinSunflower: Rand(2) chooses clip AND face track (anim_blink on anim_face
        // or anim_blink2 on anim_face2); intentionally excluded from the single-clip loop.
        var twin = catalog.Get("P_42").Blink!;
        Assert.Equal(2, twin.ClipRoll);
        Assert.Equal(new[] { "anim_blink", "anim_blink2" }, twin.Clips.Select(c => c.Animation));
        Assert.Equal(new[] { 5, 4 }, twin.Clips.Select(c => c.Frames));
        Assert.Equal(new[] { "anim_face", "anim_face2" }, twin.Clips.Select(c => c.AttachTrack));
        foreach (var e in expected)
        {
            var blink = catalog.Get(e.Id).Blink!;
            var clip = Assert.Single(blink.Clips);
            Assert.Equal(e.Animation, clip.Animation);
            Assert.Equal(e.Frames, clip.Frames);
            Assert.Equal(1, clip.Weight);
            Assert.Equal(0, blink.ClipRoll); // no clip-selection draw for the default anim_blink branch
            Assert.Equal(e.AttachTo, blink.AttachTo);
            Assert.Equal(e.AttachTrack, blink.AttachTrack);
            Assert.Equal(15f, blink.RateFps);
            Assert.Equal(400, blink.PreRollMinTicks);
            Assert.Equal(400, blink.PreRollJitterTicks);
            Assert.Equal(0, blink.RepeatDelayMinTicks);
            Assert.Equal(0, blink.RepeatDelayJitterTicks);
            Assert.Equal("anim_eye", blink.HideTrackPrefix);
        }

        var nut = catalog.Get("P_04").Blink!;
        var three = catalog.Get("P_19").Blink!;
        Assert.Equal(3, three.ClipRoll);
        Assert.Equal(new[] { "anim_blink1", "anim_blink2", "anim_blink3" }, three.Clips.Select(c => c.Animation));
        Assert.Equal(new[] { 3, 3, 3 }, three.Clips.Select(c => c.Frames));
        Assert.Equal(new[] { 1, 1, 1 }, three.Clips.Select(c => c.Weight));
        Assert.Equal(10, nut.ClipRoll); // original nut-family Rand(10) bucket draw
        Assert.Equal("body", nut.AttachTo);
        Assert.Equal(new[] { 1, 6, 3 }, nut.Clips.Select(c => c.Weight));
        Assert.Equal(new[] { 5, 7, 11 }, nut.Clips.Select(c => c.Frames));
        Assert.Equal(1000, nut.InitialOverrideMinTicks);
        Assert.Equal(1000, nut.InitialOverrideJitterTicks);
        Assert.Equal(1000, nut.RepeatDelayMinTicks);
        Assert.Equal(1000, nut.RepeatDelayJitterTicks);
        // r116 3-9 P_24 TALL_NUT: nut-family countdown + Rand(10) clip roll; Tallnut.json has
        // no anim_blink_twitch/anim_face, so hits 0..6 -> anim_blink_twice (7f), 7..9 ->
        // anim_blink_thrice (11f), attached to body anim_idle 7/3 weights.
        var tallnut = catalog.Get("P_24").Blink!;
        Assert.Equal(10, tallnut.ClipRoll);
        Assert.Equal("body", tallnut.AttachTo);
        Assert.Equal("anim_idle", tallnut.AttachTrack);
        Assert.Equal(new[] { "anim_blink_twice", "anim_blink_thrice" }, tallnut.Clips.Select(c => c.Animation));
        Assert.Equal(new[] { 7, 3 }, tallnut.Clips.Select(c => c.Weight));
        Assert.Equal(new[] { 7, 11 }, tallnut.Clips.Select(c => c.Frames));
        Assert.Equal(1000, tallnut.InitialOverrideMinTicks);
        Assert.Equal(1000, tallnut.InitialOverrideJitterTicks);
        Assert.Equal(1000, tallnut.RepeatDelayMinTicks);
        Assert.Equal(1000, tallnut.RepeatDelayJitterTicks);
        foreach (var plant in catalog.Plants.Where(p => p.Reanim is not null))
        {
            Assert.Equal(15f, plant.Blink!.RateFps);
            Assert.Equal(400, plant.Blink.PreRollMinTicks);
            Assert.Equal(400, plant.Blink.PreRollJitterTicks);
        }
        Assert.Equal(400, catalog.Get("P_05").Blink!.ArmedDelayMinTicks);
        Assert.Equal(4000, catalog.Get("P_05").Blink!.ArmedDelayJitterTicks);
        // r59 (critic R58-A01): the blink overlay's inverse base pose is the host reanim's
        // original mFrameBasePose. PlantInitialize sets aBodyReanim->mFrameBasePose = 6 only
        // for Sun-shroom (GOTY Plant.cpp:372-376; EN 0x45db60 switch tail); every other
        // species keeps the original default -1 = host current animation start frame.
        Assert.Equal(6, catalog.Get("P_10").Blink!.BasePoseFrame);
        Assert.All(catalog.Plants.Where(p => p.Blink is not null && p.Id != "P_10"),
            p => Assert.Equal(-1, p.Blink!.BasePoseFrame));
        // This fixed frame is presentation-only: it must not add a clip-selection draw or
        // alter the shared blink clock. P_10 remains the original plain single-clip branch.
        Assert.Equal(0, catalog.Get("P_10").Blink!.ClipRoll);
        Assert.Single(catalog.Get("P_10").Blink!.Clips);
    }

    [Fact]
    public void PlainAnimBlinkClips_StartDeterministically_NoClipSelectionDraw_AndAdvanceWithoutRng()
    {
        var catalog = Catalog;
        var checkedCount = 0;
        foreach (var plant in catalog.Plants.Where(p => p.Blink is { ClipRoll: 0, Clips.Count: 1 } && p.Id != "P_05"))
        {
            checkedCount++;
            var host = new NullActorHost(0x5800u + (uint)plant.LegacyIndex) { IsNight = true };
            var actor = Spawn(host, plant.Id, 100 + plant.LegacyIndex);
            // Isolate the blink RNG from shooter / rowAreaAttack / production / ice timers.
            actor.AttackCooldown = 1_000_000;
            actor.StateTimer = 1_000_000;
            // R147 P46: GoldMagnet READY draws Rand(50) every tick by source; isolate its
            // state machine in CHARGING (no draws) like the attack cooldown above.
            if (plant.HasComponent("goldMagnet")) { actor.State = GoldMagnetComponent.StateCharging; actor.StateTimer = 1_000_000; }
            var blink = actor.PlantBlink!;
            var clip = plant.Blink!.Clips[0];
            Assert.NotNull(blink);
            blink.Countdown = 1;
            var before = host.Rng.Clone();
            var expectedPreRoll = 400 + before.NextBelow(400);
            Step(host, actor);
            Assert.True(blink.Active, plant.Id);
            Assert.Equal(clip.Animation, blink.ActiveAnimation);
            Assert.Equal(clip.Frames, blink.ActiveFrames);
            Assert.Equal(expectedPreRoll, blink.Countdown); // plain species: no repeat override
            Assert.Equal(before.StateHash(), host.Rng.StateHash()); // only the unconditional preRoll token
            Assert.Equal((int)MathF.Ceiling(clip.Frames * 100f / 15f), blink.ActiveDurationTicks);
            var quietHash = host.Rng.StateHash();
            for (var i = 1; i < blink.ActiveDurationTicks; i++)
            {
                Step(host, actor);
                Assert.True(blink.Active, $"{plant.Id} @{i}");
                Assert.Equal(i, blink.ActiveElapsedTicks);
                Assert.Equal(i * 0.15f, blink.ActiveLocalFrame, 3);
                Assert.Equal(quietHash, host.Rng.StateHash());
            }
            Step(host, actor);
            Assert.False(blink.Active, plant.Id);
            Assert.Equal(1, blink.CompletedBlinks);
            Assert.Equal(quietHash, host.Rng.StateHash()); // clip progress / EndBlink never draw
        }
        Assert.Equal(33, checkedCount); // R149 P3b adds Imitater single-clip blink
    }

    [Fact]
    public void PotatoMineBlink_IsGuardedUntilArmed_ThenStartsAnimBlinkWithoutClipDraw()
    {
        var host = new NullActorHost(0x5805u) { IsNight = true };
        var mine = Spawn(host, "P_05");
        var blink = mine.PlantBlink!;
        // DoBlink first draws the unconditional 400+Rand(400) pre-roll, then the
        // STATE_POTATO_ARMED guard returns without starting a clip.
        blink.Countdown = 1;
        var beforeBuried = host.Rng.Clone();
        var buriedPreRoll = 400 + beforeBuried.NextBelow(400);
        Step(host, mine);
        Assert.False(blink.Active);
        Assert.Equal(buriedPreRoll, blink.Countdown);
        Assert.Equal(beforeBuried.StateHash(), host.Rng.StateHash());
        Assert.Equal(0, blink.StartedBlinks);

        // Armed: the same shared-RNG draw, then the plain anim_blink clip starts deterministically.
        mine.State = ProximityMineComponent.StateArmed;
        blink.Countdown = 1;
        var before = host.Rng.Clone();
        var expectedPreRoll = 400 + before.NextBelow(400);
        Step(host, mine);
        Assert.True(blink.Active);
        Assert.Equal("anim_blink", blink.ActiveAnimation);
        Assert.Equal(3, blink.ActiveFrames);
        Assert.Equal(expectedPreRoll, blink.Countdown);
        Assert.Equal(before.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void WallnutBlink_StillDrawsTheOriginalRand10BucketAfterPreRollAndRepeat()
    {
        var host = new NullActorHost(0x5804u) { IsNight = true };
        var walnut = Spawn(host, "P_04");
        var blink = walnut.PlantBlink!;
        blink.Countdown = 1;
        var before = host.Rng.Clone();
        var preRoll = 400 + before.NextBelow(400);
        Assert.InRange(preRoll, 400, 799);
        var expectedRepeat = 1000 + before.NextBelow(1000);
        var hit = before.NextBelow(10);
        var wanted = hit < 1 ? "anim_blink_twitch" : hit < 7 ? "anim_blink_twice" : "anim_blink_thrice";
        Step(host, walnut);
        Assert.True(blink.Active);
        Assert.Equal(wanted, blink.ActiveAnimation);
        Assert.Equal(expectedRepeat, blink.Countdown);
        Assert.Equal(before.StateHash(), host.Rng.StateHash()); // exactly 3 tokens: preRoll + repeat + hit
    }
}
