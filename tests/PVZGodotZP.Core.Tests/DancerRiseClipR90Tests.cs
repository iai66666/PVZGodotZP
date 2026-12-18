using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r90: the backup dancer's PHASE_DANCER_RISING (BackupDancerComponent.StateRising) is a rising
/// state with its own original clip: Zombie.cpp:6125-6128 sets mBodyY=-mAltitude and
/// mClipHeight=-mAltitude (no +min(phaseCounter,40) grave-rise cap), then DrawReanim clips the
/// screen-space line while the dancer reanim is drawn at mScaleZombie=.8 (original). r94's
/// user-preference product override displays Z_09/Z_10 at .9 instead; the same pivot/world-line
/// invariant must hold at both scales. Z_10 therefore carries
/// GraveRising + a DancerClipBottomLocal while rising; the world line is mapped through the
/// actor's GlobalTransform by ReanimPlayer. No actor-id branch is added.
/// </summary>
public class DancerRiseClipR90Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void DancerClipRule_IsOriginalUncappedClipHeight_AndScaleCompensatedLocalBottom()
    {
        // scaleY=1: local bottom is 121 - clipHeight = 121 + altitude.
        Assert.Equal(-79f, GraveRiseRules.DancerClipBottomLocal(-200f), 3);
        Assert.Equal(21f, GraveRiseRules.DancerClipBottomLocal(-100f), 3);
        Assert.Equal(121f, GraveRiseRules.DancerClipBottomLocal(0f), 3);
        // Z_10 draws at 0.8. r92: the body overlay origin also carries Zombie::UpdateReanim's
        // scaled pivot 120*(1-.8)=24, so the screen-equivalent local bottom is
        // (121 - 24 + altitude)/.8 = (97+altitude)/.8.
        Assert.Equal(-128.75f, GraveRiseRules.DancerClipBottomLocal(-200f, 0.8f), 3);
        Assert.Equal(-3.75f, GraveRiseRules.DancerClipBottomLocal(-100f, 0.8f), 3);
        Assert.Equal(121.25f, GraveRiseRules.DancerClipBottomLocal(0f, 0.8f), 3);
        Assert.Equal(-103f, GraveRiseRules.DancerClipBottomLocal(-200f, 0.8f) * 0.8f, 3); // = 97 + altitude

        // r94 product override (user preference, not original): displayed dancers use .9.
        // Pivot compensation becomes 120*(1-.9)=12: (121-12+altitude)/.9 = (109+altitude)/.9.
        const float productScale = 0.9f;
        Assert.Equal(-101.111f, GraveRiseRules.DancerClipBottomLocal(-200f, productScale), 3);
        Assert.Equal(10f, GraveRiseRules.DancerClipBottomLocal(-100f, productScale), 3);
        Assert.Equal(121.111f, GraveRiseRules.DancerClipBottomLocal(0f, productScale), 3);
        Assert.Equal((109f + -200f) / productScale, GraveRiseRules.DancerClipBottomLocal(-200f, productScale), 3);

        // Original DrawReanim sets the clip rect in screen coordinates (not scaled by mScaleZombie):
        // body origin (state.Y + visualRootOffsetY + pivot 24 - altitude) + 0.8 * local
        // == fixed ground line state.Y + 113 for every rising tick (same line as the unscaled
        // PHASE_RISING_FROM_GRAVE endpoint at timer 0; the project's zombies sit 10 px above
        // original mPosY).
        const float stateY = 240f;
        for (var altitude = -200f; altitude <= 0f; altitude += 4f)
        {
            var bodyOriginY = stateY - 8f + 24f - altitude;
            var screenLine = bodyOriginY + 0.8f * GraveRiseRules.DancerClipBottomLocal(altitude, 0.8f);
            Assert.Equal(stateY + 113f, screenLine, 3);
            var productOriginY = stateY - 8f + 120f * (1f - productScale) - altitude;
            Assert.Equal(stateY + 113f, productOriginY + productScale * GraveRiseRules.DancerClipBottomLocal(altitude, productScale), 3);
        }

        // Ordinary/Whack PHASE_RISING_FROM_GRAVE formula is unchanged (still has the 40 cap).
        Assert.Equal(-119f, GraveRiseRules.ClipBottomLocal(-200f, 150), 3);
        Assert.Equal(71f, GraveRiseRules.ClipBottomLocal(-40f, 10), 3);
        Assert.Equal(121f, GraveRiseRules.ClipBottomLocal(0f, 0), 3);
        Assert.NotEqual(GraveRiseRules.ClipBottomLocal(-200f, 150), GraveRiseRules.DancerClipBottomLocal(-200f, 0.8f));
    }

    [Fact]
    public void SummonedBackup_RisingCarriesGraveRisingAndDancerClip_ThenClearsAtTimerZero()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9010u);
        var leader = host.SpawnMain(c.Get("Z_01"), 1, 500f, 2);
        var backup = ActorSimulation.Spawn(c, c.Get("Z_10"), 77, 420f, host.GetRowY(2), 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null,
            relatedLeaderHandle: leader.Handle, summonSlot: 3);
        host.Add(backup);

        Assert.Equal(BackupDancerComponent.StateRising, backup.State);
        Assert.Equal(150, backup.StateTimer);
        Assert.Equal(-200f, backup.Altitude, 3);
        Assert.True(backup.GraveRising);
        Assert.Equal(0.9f, backup.Definition.Reanim!.ScaleY, 3); // r94 product override; source .8 evidence in report
        Assert.Equal(GraveRiseRules.DancerClipBottomLocal(backup.Altitude, 0.9f), backup.GraveRiseClipBottomLocal, 3);
        Assert.Equal(-101.111f, backup.GraveRiseClipBottomLocal, 3);
        var walkFrame = backup.WalkLocalFrame;

        for (var i = 1; i <= 75; i++)
        {
            host.Step();
            var timer = 150 - i;
            var expectedAltitude = -200f * timer / 150f;
            Assert.True(backup.GraveRising, $"GraveRising false at step {i}");
            Assert.Equal(BackupDancerComponent.StateRising, backup.State);
            Assert.Equal(timer, backup.StateTimer);
            Assert.Equal(expectedAltitude, backup.Altitude, 3);
            Assert.Equal((109f + expectedAltitude) / 0.9f, backup.GraveRiseClipBottomLocal, 3);
            // Original SummonBackupDancer sets SetAnimRate(0): the generic grave-riser gait advance
            // must not run merely because GraveRising is now set for the clip.
            Assert.Equal(walkFrame, backup.WalkLocalFrame, 4);
        }

        for (var i = 76; i <= 150; i++)
        {
            host.Step();
            if (i < 150)
            {
                Assert.True(backup.GraveRising);
                Assert.Equal(150 - i, backup.StateTimer);
                Assert.Equal((109f + backup.Altitude) / 0.9f, backup.GraveRiseClipBottomLocal, 3);
                Assert.Equal(walkFrame, backup.WalkLocalFrame, 4); // still frozen until the rise ends
            }
        }

        Assert.Equal(BackupDancerComponent.StateDancingLeft, backup.State);
        Assert.Equal(0, backup.StateTimer);
        Assert.Equal(0f, backup.Altitude, 4);
        Assert.False(backup.GraveRising);
        Assert.False(backup.WalkBlocked); // global frame at tick 150 is a walk frame
        // Tick 150 joins the global dance rhythm; walking may advance from here onward.
        Assert.True(backup.WalkLocalFrame >= walkFrame);
    }

    [Fact]
    public void BackupCharmedMidRise_ClearsGraveRising_AndStillLandsAtAltitudeZero()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9011u);
        var leader = host.SpawnMain(c.Get("Z_01"), 1, 500f, 2);
        var backup = ActorSimulation.Spawn(c, c.Get("Z_10"), 78, 420f, host.GetRowY(2), 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null,
            relatedLeaderHandle: leader.Handle, summonSlot: 2);
        host.Add(backup);
        for (var i = 0; i < 30; i++) host.Step();
        Assert.True(backup.GraveRising);
        Assert.NotEqual(0f, backup.GraveRiseClipBottomLocal);

        ActorSimulation.StartMindControlled(backup, host);
        host.Step();
        Assert.True(backup.MindControlled);
        Assert.Equal(BackupDancerComponent.StateDancingLeft, backup.State);
        Assert.Equal(0, backup.StateTimer);
        Assert.Equal(0f, backup.Altitude, 4);
        Assert.False(backup.GraveRising);
        Assert.False(backup.WalkBlocked);
    }

    [Fact]
    public void NonSummonedBackup_HasNoRisingStateOrClip()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9012u);
        var solo = ActorSimulation.Spawn(c, c.Get("Z_10"), 79, 420f, host.GetRowY(2), 2, 0, true, host,
            isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null);
        host.Add(solo);
        Assert.Equal(BackupDancerComponent.StateDancingLeft, solo.State);
        Assert.Equal(0f, solo.Altitude, 4);
        Assert.False(solo.GraveRising);
    }
}
