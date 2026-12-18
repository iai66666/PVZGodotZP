using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r94: original PvZ-Portable Zombie::DrawDancerReanim (Zombie.cpp:5612-5656): age colour
/// table and phase gate; SummonBackupDancer tail (2815-2849): decoded PARTICLE_DANCER_RISE
/// data and one foley/callback per successful backup only. Pure state, no Godot dependency.
/// </summary>
public class DancerFxR94Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(699, 0)]
    [InlineData(700, 4)]
    [InlineData(799, 4)]
    [InlineData(800, 1)]
    [InlineData(900, 3)]
    [InlineData(1000, 0)]
    [InlineData(1100, 2)]
    [InlineData(1200, 4)]
    [InlineData(1300, 1)]
    [InlineData(1400, 3)]
    [InlineData(1500, 0)]
    [InlineData(1600, 2)]
    [InlineData(1700, 4)]
    public void SpotlightAge_ColorIndexMatchesSourceExpression(int age, int expected)
    {
        Assert.Equal(expected, DancerSpotlightRules.ColorIndexForAge(age));
    }

    [Theory]
    [InlineData(0, 250, 250, 160)]
    [InlineData(699, 250, 250, 160)]
    [InlineData(700, 240, 90, 130)]
    [InlineData(800, 114, 234, 170)]
    [InlineData(900, 90, 110, 140)]
    [InlineData(1000, 250, 250, 160)]
    [InlineData(1100, 216, 126, 202)]
    [InlineData(1200, 240, 90, 130)]
    public void SpotlightAge_RgbBytesMatchAllFiveSourceColours(int age, byte r, byte g, byte b)
    {
        Assert.Equal((r, g, b), DancerSpotlightRules.RgbForAge(age));
    }

    [Fact]
    public void Spotlight_RgbTableCoversFiveDistinctOriginalColours()
    {
        var rgb = Enumerable.Range(0, 5).Select(i => DancerSpotlightRules.RgbForAge(700 + i * 100)).ToArray();
        // 700..1100 gives case 4,1,3,0,2 in that chronological order.
        Assert.Equal(new (byte, byte, byte)[] { (240, 90, 130), (114, 234, 170), (90, 110, 140), (250, 250, 160), (216, 126, 202) }, rgb);
        Assert.Equal(5, rgb.Distinct().Count());
    }

    [Fact]
    public void Spotlight_GateIsDancerDataOnly_AndMatchesDrawDancerReanimPhases()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9401u);
        var dancer = host.SpawnMain(c.Get("Z_09"), 101, 500f, 2);
        Assert.Equal(DancerComponent.StateDancingIn, dancer.State);
        Assert.False(DancerSpotlightRules.ShouldDraw(dancer, zombiesWonScene: false)); // DANCING_IN

        dancer.State = DancerComponent.StateSnapping;
        Assert.False(DancerSpotlightRules.ShouldDraw(dancer, false)); // SNAPPING_FINGERS

        dancer.State = DancerComponent.StateSnappingRetry;
        Assert.True(DancerSpotlightRules.ShouldDraw(dancer, false)); // SNAPPING_FINGERS_WITH_LIGHT
        dancer.State = DancerComponent.StateHold;
        Assert.True(DancerSpotlightRules.ShouldDraw(dancer, false)); // SNAPPING_FINGERS_HOLD
        dancer.State = DancerComponent.StateDancingLeft;
        Assert.True(DancerSpotlightRules.ShouldDraw(dancer, false)); // DANCING_LEFT / raise phases

        Assert.False(DancerSpotlightRules.ShouldDraw(dancer, zombiesWonScene: true)); // SCENE_ZOMBIES_WON

        dancer.Phase = ActorPhase.Dying;
        Assert.False(DancerSpotlightRules.ShouldDraw(dancer, false)); // PHASE_ZOMBIE_DYING
        dancer.Phase = ActorPhase.Walking;
        Assert.True(DancerSpotlightRules.ShouldDraw(dancer, false));

        // The source phase list does not exclude PHASE_ZOMBIE_MOWERED. The port models the
        // squash as Dying + MowerSquashStarted and removes it at its end (RequestRemove).
        // Z_09 has no mowerSquash data in the implemented slice, so set the state flag directly
        // to exercise the rule (the real reachable path is covered by the Z_01 mower probe).
        var mowerFlag = typeof(ActorInstance).GetProperty(nameof(ActorInstance.MowerSquashStarted))!;
        mowerFlag.SetValue(dancer, true);
        dancer.Phase = ActorPhase.Dying;
        Assert.True(DancerSpotlightRules.ShouldDraw(dancer, false));
        dancer.RequestRemove();
        Assert.False(DancerSpotlightRules.ShouldDraw(dancer, false));

        var backupHost = new NightTestHost(c, 0x9402u);
        var backup = backupHost.SpawnMain(c.Get("Z_10"), 102, 500f, 2);
        backup.State = BackupDancerComponent.StateDancingLeft;
        Assert.False(DancerSpotlightRules.ShouldDraw(backup, false)); // ZOMBIE_BACKUP_DANCER never draws the spotlight

        var normal = backupHost.SpawnMain(c.Get("Z_01"), 103, 500f, 2);
        normal.State = DancerComponent.StateDancingLeft;
        Assert.False(DancerSpotlightRules.ShouldDraw(normal, false)); // actor id alone never opts in
    }

    [Fact]
    public void SummonBackupDancer_FourSuccesses_EachGetsCallbackAndGravestoneRumble()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9403u);
        var leader = host.SpawnMain(c.Get("Z_09"), 1, 500.8f, 2);
        leader.State = DancerComponent.StateSnapping;
        leader.StateTimer = 1;
        host.Step();

        Assert.Equal(DancerComponent.StateHold, leader.State);
        Assert.Equal(4, host.SummonLog.Count);
        Assert.Equal(4, host.BackupSummonCallbacks.Count);
        Assert.Equal(new[] { 1, 3, 2, 2 }, host.BackupSummonCallbacks.Select(x => x.Row).ToArray());
        Assert.Equal(new[] { 500f, 500f, 400f, 600f }, host.BackupSummonCallbacks.Select(x => x.X).ToArray());
        // Trunc(leader.X)=500: same-row slots use 500-100/500+100, not 500.8-derived fractions.
        Assert.Equal(4, host.Cues.Count(x => x == "gravestone_rumble"));
        Assert.All(host.BackupSummonCallbacks, cb => Assert.Equal(leader.Handle, cb.LeaderHandle));
        Assert.All(host.BackupSummonCallbacks, cb => Assert.True(cb.BackupHandle >= 1000));
        foreach (var backup in host.Actors.Values.Where(a => a.Definition.BackupDancer is not null))
            Assert.Equal(BackupDancerComponent.StateRising, backup.State);

        // All followers exist/alive: a later snap tick must not spawn again or replay the foley.
        leader.State = DancerComponent.StateSnapping;
        leader.StateTimer = 1;
        host.Step();
        Assert.Equal(4, host.SummonLog.Count);
        Assert.Equal(4, host.BackupSummonCallbacks.Count);
        Assert.Equal(4, host.Cues.Count(x => x == "gravestone_rumble"));
    }

    [Fact]
    public void SummonBackupDancer_FailedOrOutOfRangeSlots_GetNeitherParticleCallbackNorFoley()
    {
        var c = Catalog;
        var host = new NightTestHost(c, 0x9404u);
        var leader = host.SpawnMain(c.Get("Z_09"), 1, 500f, 0); // row-1 slot is off-board => 3 valid slots
        leader.State = DancerComponent.StateSnapping;
        leader.StateTimer = 1;
        host.Step();
        Assert.Equal(3, host.SummonLog.Count);
        Assert.Equal(3, host.BackupSummonCallbacks.Count);
        Assert.Equal(3, host.Cues.Count(x => x == "gravestone_rumble"));
        Assert.DoesNotContain(host.BackupSummonCallbacks, cb => cb.Row == -1);

        // A non-zero-handle failure is indistinguishable from original AddZombie()==nullptr:
        // SummonBackupDancer returns before both AddPvzpParticle and PlayFoley.
        var failHost = new NightTestHost(c, 0x9405u);
        failHost.RejectSummon = (_, slot) => slot == 1;
        var failLeader = failHost.SpawnMain(c.Get("Z_09"), 1, 500f, 2);
        failLeader.State = DancerComponent.StateSnapping;
        failLeader.StateTimer = 1;
        failHost.Step();
        Assert.Equal(3, failHost.SummonLog.Count);
        Assert.Equal(3, failHost.BackupSummonCallbacks.Count);
        Assert.Equal(3, failHost.Cues.Count(x => x == "gravestone_rumble"));
        Assert.Equal(0, failLeader.FollowerHandles[1]);
    }

    [Fact]
    public void DancerRise_DecodedCatalogEntryHasOriginalIdentityAndData()
    {
        Assert.True(ParticleCatalog.TryGet("dancer_rise", out var def));
        Assert.Equal("dancer_rise", def.Name);
        Assert.Equal("DancerRise", def.SourceName);
        Assert.Equal(33, def.EffectId); // ConstEnums.h enum ParticleEffect: PARTICLE_DANCER_RISE
        Assert.Equal("compiled/particles/DancerRise.xml.compiled", def.SourceEntry);
        Assert.Equal("17755a114878b68fb89421eab287531ead52c9fc867a441e5bf2f2184af7ba3e", def.SourceEntrySha256);
        Assert.Equal(2, def.EmitterCount);
        Assert.Equal(2, def.Emitters.Count);
        Assert.Equal(new[] { "DancerDirtSplash", "DancerDirtClumps" }, def.Emitters.Select(e => e.Name).ToArray());
        Assert.Equal(new[] { "IMAGE_DIRTSMALL", "IMAGE_DIRTBIG" }, def.Emitters.Select(e => e.Image).ToArray());
        Assert.All(def.Emitters, e => Assert.Equal(200f, e.SystemDuration.Evaluate(0f, 1f)));
        Assert.Equal(8, def.Emitters[0].ImageFrames);
        Assert.Equal(1, def.Emitters[0].ImageRow);
        Assert.Equal(129, def.Emitters[0].ParticleFlags);
        Assert.Equal(4, def.Emitters[1].ImageFrames);
        Assert.Equal(1, def.Emitters[1].ImageRow);
        Assert.Equal(10f, def.Emitters[1].SpawnMinActive.Evaluate(0f, 1f));
        Assert.Contains(ParticleCatalog.Default.Images, i => i.Key == "IMAGE_DIRTSMALL" && i.Value.Columns == 8 && i.Value.Rows == 2);
        Assert.Contains(ParticleCatalog.Default.Images, i => i.Key == "IMAGE_DIRTBIG" && i.Value.Columns == 4 && i.Value.Rows == 2);
    }

    [Fact]
    public void DancerProductScale_IsPointNineForBothPrefabs_AndKeepsSourceAnchorsFixed()
    {
        // r94 USER-PREFERENCE PRODUCT OVERRIDE: original source mScaleZombie=.8 is documented in
        // the report (Zombie.cpp:651-677 / UpdateReanim:5364). Both displayed prefabs are raised to
        // .9 so the slender dancer art reads closer to a normal Z_01/Z_08 in battle. Only visual/
        // shadow scale changes; movement .8, hitbox/State and all world anchors stay original.
        var c = Catalog;
        foreach (var id in new[] { "Z_09", "Z_10" })
        {
            var def = c.Get(id);
            Assert.Equal(0.9f, def.Reanim!.ScaleX, 4);
            Assert.Equal(0.9f, def.Reanim.ScaleY, 4);
            Assert.Equal(0.9f, def.Shadow!.ScaleX, 4);
            Assert.Equal(0.9f, def.Shadow.ScaleY, 4);
            // Same source anchor: scale compensation about the (30,120) body pivot.
            var sx = def.Reanim.ScaleX;
            var sy = def.Reanim.ScaleY;
            var pivotX = def.VisualRootOffsetX + 30f * (1f - sx) + 30f * sx;
            var pivotY = def.VisualRootOffsetY + 120f * (1f - sy) + 120f * sy;
            Assert.Equal(45f, pivotX, 3);
            Assert.Equal(112f, pivotY, 3); // same as original .8: 21+24=45, 16+96=112
            // Original source movement factor and hitbox data are untouched.
            Assert.Equal(0.8f, def.Walk!.Scale, 4);
            Assert.Equal(0.8f, def.Walk.PixelsPerUnit, 4);
            Assert.Equal(0.45f, def.SpeedMin, 4);
            Assert.Equal(ZombieBodySpan.From(c.Get("Z_01")), ZombieBodySpan.From(def));
            // Shadow center parameter stays state+(19,92); only radius grows (.9 vs .8).
            Assert.Equal(19f, def.GroundShadowWorldX(0f));
            Assert.Equal(92f, def.GroundShadowWorldY(0f));
            var (left, top) = ShadowGeometry.CenterScaledTopLeft(19f, 92f, 86f, 36f, sx, sy);
            Assert.Equal(23.3f, left, 3);
            Assert.Equal(93.8f, top, 3);
            // Clip shader line stays at the original world Y = state.Y+113 for all altitudes.
            foreach (var altitude in new[] { -200f, -100f, -40f, 0f })
            {
                var local = GraveRiseRules.DancerClipBottomLocal(altitude, sy);
                var bodyOriginY = 240f + def.VisualRootOffsetY + 120f * (1f - sy) - altitude;
                Assert.Equal(353f, bodyOriginY + sy * local, 3);
            }
        }
    }

    [Fact]
    public void DancerRise_PureStateStartsAtCentreWithTenClumps_ThenVisibleDirtAnd200TickLifetime()
    {
        Assert.True(ParticleCatalog.TryGet("dancer_rise", out var def));
        var st = new ParticleEffectState(def, 500f, 300f, 0x9406u);
        var items = new System.Collections.Generic.List<ParticleRenderItem>();
        st.FillRenderItems(items);
        Assert.Equal(0, st.Updates);
        Assert.False(st.Finished);
        Assert.Equal(10, st.LiveParticleCount);
        Assert.Equal(10, st.TotalSpawned);
        Assert.Equal(10, items.Count);
        Assert.All(items, i => Assert.Equal("IMAGE_DIRTBIG", i.ImageSymbol));
        Assert.All(items, i => Assert.InRange(i.X, 480f, 528f)); // center 500 +- emitter box (-15..25) and position track
        Assert.All(items, i => Assert.InRange(i.Y, 270f, 305f)); // center 300 +- box/position/shake around the ground
        Assert.All(items, i => Assert.Equal(0f, i.ScaleX)); // particleScale starts at 0 before its .1-keyframe
        Assert.Contains(items, i => i.Frame != items[0].Frame); // fixed random cel from ImageFrames=4

        for (var i = 0; i < 10; i++) st.Step();
        Assert.Equal(10, st.Updates);
        Assert.Equal(11, st.TotalSpawned); // rates/fields exercised: first DirtSplash particle appears
        st.FillRenderItems(items);
        Assert.Equal(st.LiveParticleCount, items.Count);
        Assert.All(items, i => Assert.True(i.ScaleX > 0f, $"age10 item scale {i.ScaleX}"));
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_DIRTSMALL");
        Assert.Contains(items, i => i.ImageSymbol == "IMAGE_DIRTBIG");

        for (var i = 10; i < 199; i++) st.Step(); // Updates 199
        Assert.Equal(199, st.Updates);
        Assert.False(st.Finished);
        st.FillRenderItems(items);
        Assert.Empty(items); // all alpha tracks reached zero by the last update, systems not Finished yet

        st.Step(); // Updates 200
        Assert.True(st.Finished);
        Assert.Equal(0, st.LiveParticleCount);
        st.Step();
        Assert.Equal(200, st.Updates);
        st.FillRenderItems(items);
        Assert.Empty(items);
    }
}
