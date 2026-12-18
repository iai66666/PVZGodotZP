using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r92: original Zombie::HasShadow (GOTY Zombie.cpp:9304-9340) gates the ground shadow.
/// Living walking/eating zombies show it; ordinary dying/dead and PHASE_RISING_FROM_GRAVE /
/// PHASE_DANCER_RISING (GraveRising) / PHASE_POLEVAULTER_IN_VAULT (Vaulting) hide it; the
/// PHASE_ZOMBIE_MOWERED squash (MowerSquashStarted) keeps it until DieWithLoot removes the actor.
/// </summary>
public class ShadowsR92Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void ShowsGroundShadow_FollowsOriginalHasShadowGate()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9201u);
        var z = host.SpawnMain(c.Get("Z_01"), 1, 500f, 2);
        Assert.True(z.ShowsGroundShadow);

        z.BeginGraveRise(150);
        Assert.False(z.ShowsGroundShadow); // PHASE_RISING_FROM_GRAVE / PHASE_DANCER_RISING
        z.EndGraveRise();
        Assert.True(z.ShowsGroundShadow);

        z.Phase = ActorPhase.Vaulting;
        Assert.False(z.ShowsGroundShadow); // PHASE_POLEVAULTER_IN_VAULT
        z.Phase = ActorPhase.Walking;
        Assert.True(z.ShowsGroundShadow);

        z.Phase = ActorPhase.Dying;
        Assert.False(z.ShowsGroundShadow); // PHASE_ZOMBIE_DYING
        z.Phase = ActorPhase.Walking;

        Assert.True(z.BeginMowerSquash());
        Assert.True(z.MowerSquashStarted);
        Assert.Equal(ActorPhase.Dying, z.Phase);
        Assert.False(z.IsAlive);
        Assert.True(z.ShowsGroundShadow); // PHASE_ZOMBIE_MOWERED is NOT in Zombie::HasShadow's false list

        z.RequestRemove();
        Assert.False(z.ShowsGroundShadow); // DieWithLoot removed it
    }

    [Fact]
    public void ShowsGroundShadow_BackupDancerRisingHides_AfterRiseReturns()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9202u);
        var leader = host.SpawnMain(c.Get("Z_09"), 1, 500f, 2);
        var backup = ActorSimulation.Spawn(c, c.Get("Z_10"), 2, 500f, host.GetRowY(1), 1, 0, true, host,
            isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null,
            relatedLeaderHandle: leader.Handle, summonSlot: 0);
        host.Add(backup);
        Assert.Equal(BackupDancerComponent.StateRising, backup.State);
        Assert.True(backup.GraveRising);
        Assert.False(backup.ShowsGroundShadow);
        // r94 product override: display/pivot scale .9 (original source .8). Clip local subtracts
        // 120*(1-.9)=12 so the world line stays invariant at state.Y+113: (109+alt)/.9.
        Assert.Equal((109f + backup.Altitude) / 0.9f, backup.GraveRiseClipBottomLocal, 3);
        for (var i = 0; i < 150; i++) host.Step();
        Assert.False(backup.GraveRising);
        Assert.Equal(BackupDancerComponent.StateDancingLeft, backup.State);
        Assert.True(backup.ShowsGroundShadow);
    }
}
