using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r65 grave-rise contract: original zombie reanim has no dedicated rise/gravestone clip; the
/// rise is altitude + clip + animated walk. These tests pin the shared curve, the decoded
/// particle payloads and the generic NORMAL/CONE weighted pool for normal night plans.
/// Runtime integration (real LevelScene 2-1/2-2/2-5) lives in GraveRiseR65Probe.
/// </summary>
public class GraveRiseR65Tests
{
    [Fact]
    public void GraveRiseRules_MatchSourceAltitudeAndClipCurve()
    {
        Assert.Equal(50, GraveRiseRules.RiseTicks);
        Assert.Equal(150, GraveRiseRules.NormalPhaseTicks);
        Assert.Equal(200, GraveRiseRules.FinalWaveDelayTicks);
        Assert.Equal(-200f, GraveRiseRules.StartAltitude);

        Assert.Equal(-200f, GraveRiseRules.AltitudeForCounter(150));
        Assert.Equal(-200f, GraveRiseRules.AltitudeForCounter(100));
        Assert.Equal(-200f, GraveRiseRules.AltitudeForCounter(50));
        Assert.Equal(-196f, GraveRiseRules.AltitudeForCounter(49));
        Assert.Equal(-100f, GraveRiseRules.AltitudeForCounter(25));
        Assert.Equal(-4f, GraveRiseRules.AltitudeForCounter(1));
        Assert.Equal(0f, GraveRiseRules.AltitudeForCounter(0));

        // DrawReanim: clip bottom local = 121 - (bodyY + min(phaseCounter,40)), bodyY=-altitude.
        Assert.Equal(-119f, GraveRiseRules.ClipBottomLocal(-200f, 150), 3);
        Assert.Equal(-119f, GraveRiseRules.ClipBottomLocal(-200f, 50), 3);
        Assert.Equal(-115f, GraveRiseRules.ClipBottomLocal(-196f, 49), 3);
        Assert.Equal(-4f, GraveRiseRules.ClipBottomLocal(-100f, 25), 3);
        Assert.Equal(21f, GraveRiseRules.ClipBottomLocal(-80f, 20), 3);
        Assert.Equal(71f, GraveRiseRules.ClipBottomLocal(-40f, 10), 3);
        Assert.Equal(121f, GraveRiseRules.ClipBottomLocal(0f, 0), 3);
    }

    [Fact]
    public void ActorInstance_NormalRiseHoldsAtMinus200ThenRisesOverLast50Of150Ticks()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var zombie = new ActorInstance();
        zombie.Initialize(catalog.GetZombie(SimCombat.ZombieNormal), 1, 500f, 240f, 2, 0, true);
        zombie.BeginGraveRise(GraveRiseRules.NormalPhaseTicks);
        Assert.True(zombie.GraveRising);
        Assert.True(zombie.WalkBlocked);
        Assert.Equal(150, zombie.StateTimer);
        Assert.Equal(-200f, zombie.Altitude);

        for (var tick = 1; tick <= 100; tick++)
        {
            Assert.True(zombie.AdvanceGraveRise());
            Assert.True(zombie.GraveRising);
            Assert.Equal(150 - tick, zombie.StateTimer);
            Assert.Equal(-200f, zombie.Altitude);
            Assert.Equal(-119f, zombie.GraveRiseClipBottomLocal, 3);
        }
        Assert.True(zombie.AdvanceGraveRise());
        Assert.Equal(49, zombie.StateTimer);
        Assert.Equal(-196f, zombie.Altitude, 3);
        Assert.Equal(-115f, zombie.GraveRiseClipBottomLocal, 3);
        for (var remaining = 48; remaining >= 1; remaining--)
        {
            Assert.True(zombie.AdvanceGraveRise());
            Assert.Equal(remaining, zombie.StateTimer);
        }
        Assert.Equal(1, zombie.StateTimer);
        Assert.Equal(-4f, zombie.Altitude, 3);
        Assert.False(zombie.AdvanceGraveRise());
        Assert.False(zombie.GraveRising);
        Assert.False(zombie.WalkBlocked);
        Assert.Equal(0, zombie.StateTimer);
        Assert.Equal(0f, zombie.Altitude);
    }

    [Fact]
    public void ActorInstance_WhackRiseIsImmediate50TicksToZero()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var zombie = new ActorInstance();
        zombie.Initialize(catalog.GetZombie(SimCombat.ZombieNormal), 1, 500f, 240f, 2, 0, true);
        zombie.BeginGraveRise(50);
        for (var tick = 1; tick <= 50; tick++)
        {
            var still = zombie.AdvanceGraveRise();
            Assert.Equal(tick < 50, still);
            Assert.Equal(50 - tick, zombie.StateTimer);
            Assert.Equal(-200f * (50 - tick) / 50f, zombie.Altitude, 3);
        }
        Assert.False(zombie.GraveRising);
        Assert.False(zombie.WalkBlocked);
        Assert.Equal(0f, zombie.Altitude);
    }

    [Fact]
    public void RisingWalker_AdvancesWalkGaitWithoutChangingX()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new NullActorHost(123u);
        var state = ActorSimulation.Spawn(catalog, catalog.GetZombie(SimCombat.ZombieNormal), 77,
            500f, 240f, 2, 0, true, host);
        Assert.True(state.GaitDriven);
        state.BeginGraveRise(50);
        var x = state.X;
        var frame = state.WalkLocalFrame;
        // Runtime tick order: Bridge.Tick (ActorSimulation.Step advances the still-unblocked gait
        // branch in WalkerComponent.Tick), then TickGraveRisers -> AdvanceGraveRise decrements the
        // phase counter and updates altitude/clip.
        ActorSimulation.Step(state, host);
        Assert.Equal(x, state.X);
        Assert.Equal(0f, state.WalkDeltaX);
        Assert.NotEqual(frame, state.WalkLocalFrame);
        Assert.Equal(50, state.StateTimer);
        Assert.True(state.AdvanceGraveRise());
        Assert.Equal(49, state.StateTimer);
        Assert.Equal(-196f, state.Altitude, 3);
        Assert.True(state.WalkBlocked);
    }

    [Fact]
    public void NormalNightPlans_ResolveNormalAndConePoolFromZombieDefinitions()
    {
        var data = GameDataLoader.LoadEmbedded();
        foreach (var index in new[] { 11, 12, 13, 14, 16, 17, 18, 19, 20 })
        {
            var plan = LevelInterpreter.Interpret(data.GetLevelDefinition(index), data);
            Assert.Equal(2, plan.GraveRisingZombies.Count);
            Assert.Equal(new GraveRisingZombieCandidate(SimCombat.ZombieNormal, 4000), plan.GraveRisingZombies[0]);
            Assert.Equal(new GraveRisingZombieCandidate(SimCombat.ZombieCone, 4000), plan.GraveRisingZombies[1]);
        }
        // The data is read from zombies.json, not a runtime 2-1/2-x branch: the weights are the
        // same generic source pickWeight that wave composition uses.
        Assert.Equal(4000, data.GetZombie(SimCombat.ZombieNormal).PickWeight);
        Assert.Equal(4000, data.GetZombie(SimCombat.ZombieCone).PickWeight);
    }

    [Fact]
    public void EmbeddedParticleCatalog_ContainsDecodedOriginalRiseSystemsAndImageGrids()
    {
        var catalog = ParticleCatalog.Default;
        Assert.True(catalog.Systems.TryGetValue("zombie_rise", out var rise));
        Assert.Equal(23, rise.EffectId);
        Assert.Equal(3, rise.Emitters.Count);
        Assert.Equal("e3e299d599610ff4bf309086a30580038f2ca9b32bdafd9a69c73c6ec365c17d", rise.SourceEntrySha256);
        Assert.Equal("ZombieArm", rise.Emitters[0].Name);
        Assert.Equal("IMAGE_ZOMBIEARM", rise.Emitters[0].Image);
        Assert.Equal("DirtSplash", rise.Emitters[1].Name);
        Assert.Equal("IMAGE_DIRTSMALL", rise.Emitters[1].Image);
        Assert.Equal("DirtClumps", rise.Emitters[2].Name);
        Assert.Equal("IMAGE_DIRTBIG", rise.Emitters[2].Image);
        Assert.Equal(4, rise.Emitters[2].ImageFrames);
        Assert.Equal(1, rise.Emitters[2].ImageRow);
        Assert.Contains(rise.Emitters[0].ClipTop.Nodes, node => node.Hi < 1f || node.Lo < 1f);

        Assert.True(catalog.Systems.TryGetValue("whack_a_zombie_rise", out var whack));
        Assert.Equal(53, whack.EffectId);
        Assert.Equal(2, whack.Emitters.Count);
        Assert.Equal("9bde082671fe205af069f3fd60e4fceff68d923b660e9bc6c28bd638be3fc48e", whack.SourceEntrySha256);
        Assert.Equal("DirtSplash", whack.Emitters[0].Name);
        Assert.Equal("DirtClumps", whack.Emitters[1].Name);
        Assert.DoesNotContain(whack.Emitters, emitter => emitter.Image == "IMAGE_ZOMBIEARM");

        var arm = catalog.Images["IMAGE_ZOMBIEARM"];
        Assert.Equal(("particles/ZombieArm.png", 1, 1), (arm.File, arm.Columns, arm.Rows));
        var big = catalog.Images["IMAGE_DIRTBIG"];
        Assert.Equal(("images/dirtbig.png", 4, 2), (big.File, big.Columns, big.Rows));
        var small = catalog.Images["IMAGE_DIRTSMALL"];
        Assert.Equal(("images/dirtsmall.png", 8, 2), (small.File, small.Columns, small.Rows));
    }

    [Fact]
    public void ZombieRiseParticleSimulation_HasClipMaskedArmClumpsAndDirtAtOriginalTiming()
    {
        var definition = ParticleCatalog.Default.Systems["zombie_rise"];
        var state = new ParticleEffectState(definition, 500f, 300f, 12345u);
        var items = new List<ParticleRenderItem>();
        state.FillRenderItems(items);
        Assert.False(state.Finished);
        Assert.Equal(7, state.LiveParticleCount); // 1 arm + 6 DirtClumps at t=0
        Assert.Single(items, item => item.ImageSymbol == "IMAGE_ZOMBIEARM");
        Assert.Equal(6, items.Count(item => item.ImageSymbol == "IMAGE_DIRTBIG"));
        Assert.Equal(0, items.Count(item => item.ImageSymbol == "IMAGE_DIRTSMALL"));

        for (var tick = 0; tick < 25; tick++)
            state.Step();
        state.FillRenderItems(items);
        Assert.Contains(items, item => item.ImageSymbol == "IMAGE_ZOMBIEARM" && item.ClipTop is > 0f and < 1f);
        Assert.Contains(items, item => item.ImageSymbol == "IMAGE_DIRTSMALL");
        Assert.Equal(6, items.Count(item => item.ImageSymbol == "IMAGE_DIRTBIG"));
        // Clumps use the second row of dirtbig (4 frames at 80px/cell) and one fixed random cel.
        Assert.All(items.Where(item => item.ImageSymbol == "IMAGE_DIRTBIG"), item =>
            Assert.InRange(item.ImageRow, 1, 1));

        while (state.Updates < 199)
            state.Step();
        Assert.False(state.Finished);
        Assert.Equal(199, state.Updates);
        state.FillRenderItems(items);
        Assert.Empty(items);
        state.Step();
        Assert.Equal(200, state.Updates);
        Assert.True(state.Finished);
        Assert.Equal(0, state.LiveParticleCount);
    }

    [Fact]
    public void WhackRiseParticleSimulation_HasNoArm_DirtFromClumpsAndLasts100Ticks()
    {
        var definition = ParticleCatalog.Default.Systems["whack_a_zombie_rise"];
        var state = new ParticleEffectState(definition, 500f, 300f, 12345u);
        var items = new List<ParticleRenderItem>();
        state.FillRenderItems(items);
        Assert.Equal(6, state.LiveParticleCount);
        Assert.Equal(6, items.Count(item => item.ImageSymbol == "IMAGE_DIRTBIG"));
        Assert.DoesNotContain(items, item => item.ImageSymbol == "IMAGE_ZOMBIEARM");
        for (var tick = 0; tick < 25; tick++)
            state.Step();
        state.FillRenderItems(items);
        Assert.Contains(items, item => item.ImageSymbol == "IMAGE_DIRTSMALL");
        Assert.DoesNotContain(items, item => item.ImageSymbol == "IMAGE_ZOMBIEARM");
        while (state.Updates < 99)
            state.Step();
        Assert.False(state.Finished);
        state.FillRenderItems(items);
        Assert.Empty(items);
        state.Step();
        Assert.True(state.Finished);
        Assert.Equal(100, state.Updates);
    }

    [Fact]
    public void FoleyCueTable_HasGravestoneRumbleAndKeepsDirtRise()
    {
        Assert.True(FoleyCueTable.TryGet("gravestone_rumble", out var rumble));
        Assert.Equal(79, rumble.FoleyType);
        Assert.Equal(10f, rumble.PitchRange);
        Assert.Equal(new[] { "gravestone_rumble.ogg" }, rumble.Candidates.ToArray());
        Assert.True(FoleyCueTable.TryGet("dirt_rise", out var dirt));
        Assert.Equal(80, dirt.FoleyType);
        Assert.Equal(5f, dirt.PitchRange);
        Assert.Equal(new[] { "dirt_rise.ogg" }, dirt.Candidates.ToArray());
    }
}
