using System;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r124: Squash left-facing target gate + raised render order.
///   Plant::FindSquashTarget (PvZ-Portable Plant.cpp:1425-1482): aPlantX = aAttackRect.mX,
///   minus 60 for POLEVAULTER_POST_VAULT / POLEVAULTER_PRE_VAULT / DOLPHIN_WALKING_IN_POOL /
///   ZOMBIE_IMP / ZOMBIE_FOOTBALL / IsScaryPotterLevel; the zombie passes the facing gate
///   when IsWalkingBackwards() OR zombieRight >= aPlantX. The attack rect [mX+20,mX+65]
///   and the -GetRectOverlap <= 70/110 range test are untouched.
///   Plant::UpdateSquash (Plant.cpp:1511-1524): mRenderOrder = MakeRenderOrder(PARTICLE,row,0)
///   on the PRE_LAUNCH -> RISING transition tick; kept through FALLING / DONE_FALLING.
/// The pure rule is data/component driven: no actor id, seed or level id is inspected.
/// </summary>
public class SquashR124Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance SpawnPlant(NullActorHost host, string id, int column, int row, long handle = 1)
    {
        var catalog = Catalog;
        return ActorSimulation.Spawn(catalog, catalog.Get(id), handle,
            host.GetGridPixelX(column), host.GetGridPixelY(column, row), row, column, true, host);
    }

    private static ActorInstance SpawnZombie(NullActorHost host, string id, float x, int row, long handle = 2)
    {
        var catalog = Catalog;
        var zombie = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        zombie.AiEnabled = false;
        zombie.Phase = ActorPhase.Walking;
        host.Zombies.Add(zombie);
        return zombie;
    }

    private static void SetProp(object target, string name, object value) =>
        target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(target, value);

    private static void Step(NullActorHost host, ActorInstance plant)
    {
        host.Advance();
        ActorSimulation.Step(plant, host);
    }

    private static ActorInstance DolphinInPool(NullActorHost host, float x, int row = 0, long handle = 2)
    {
        var z = SpawnZombie(host, "Z_15", x, row, handle);
        z.Phase = ActorPhase.Walking;
        z.DolphinPhase = DolphinRiderPhase.WalkingInPool;
        z.InPool = true;
        z.SetBodySpanOverride(20f, 42f); // DolphinRiderComponent.Land / Zombie.cpp:1917-1918
        z.Speed = 0f; // static target: isolate targeting/state from movement
        return z;
    }

    [Fact]
    public void DolphinWalkingInPool_LeftOfSquash_IsLockedLookLeft_AndJumpsToTheLeft()
    {
        // Squash at column 4 (mX=360): attack rect [380,425]. A dolphin rider that has just
        // jumped over it sits on its LEFT: body [300+20,300+62]=[320,362] < attackLeft 380.
        var host = new NullActorHost(0x12401u);
        var plant = SpawnPlant(host, "P_18", 4, 0);
        var dolphin = DolphinInPool(host, 300f);
        Assert.Equal(362, SquashTargetRules.ZombieRectRight(dolphin));
        Assert.True(SquashTargetRules.ZombieRectRight(dolphin) < 380);

        // Source: aPlantX = attackRect.mX - 60 = 320; zombieRight 362 >= 320 passes and
        // -GetRectOverlap = -(362-380) = 18 <= 70 -> targetable for the first time.
        var target = SquashTargetRules.FindTarget(plant, host.Zombies, (DamageRangeFlags)13,
            20f, 45f, 70f, 110f, 60f);
        Assert.Same(dolphin, target);

        Step(host, plant); // StateNOTREADY -> StateSQUASH_LOOK, target handle stored
        Assert.Equal(SquashComponent.StateLook, plant.State);
        Assert.Equal(dolphin.Handle, plant.TargetHandle);
        // ZombieTargetLeadX(0) - mWidth/2 = (300+20+42/2) - 40 = 301 < mX 360 -> lookleft.
        Assert.Equal(301, plant.SquashTargetX);
        Assert.True(plant.SquashLookLeft);
        Assert.Equal(80, plant.StateTimer);

        // Burn through LOOK (80) and PRE_LAUNCH (45); the re-aim at the last tick still finds
        // the dolphin on the left and leads it by 30 ticks (speed 0 here -> same 301).
        for (var i = 2; i <= 125; i++) Step(host, plant);
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // tick 126: STATE_SQUASH_RISING
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.Equal(50, plant.StateTimer);
        Assert.Equal(dolphin.Handle, plant.TargetHandle);
        Assert.Equal(301, plant.SquashTargetX);
        Assert.True(plant.SquashLookLeft);
        // The Squash jumps LEFT: its X decreases from 360 towards 301.
        for (var i = 0; i < 30; i++) Step(host, plant);
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.True(plant.X < 360f);
        Assert.Equal(301, (int)MathF.Round(plant.X));
    }

    [Theory]
    [InlineData(360f, true)]   // close behind attackLeft, source range 18
    [InlineData(320f, true)]
    [InlineData(258f, true)]   // right = 320 == aPlantX (attackLeft 380 - 60), inclusive
    [InlineData(257f, false)]  // right = 319 < 320: fails the facing gate (range 61 still <=70)
    [InlineData(250f, false)]  // right = 312 < 320
    [InlineData(475f, true)]   // body [495,537]: range = 70 inclusive (normal scan range)
    [InlineData(476f, false)]  // range 71 > 70: the inset did NOT widen the range test
    [InlineData(200f, false)]
    public void DolphinWalkingInPool_FacingGate_IsSource60InsetOnly_NotAWiderRange(float x, bool expect)
    {
        var host = new NullActorHost(0x12402u + (uint)x);
        var plant = SpawnPlant(host, "P_18", 4, 0);
        var dolphin = DolphinInPool(host, x);
        var target = SquashTargetRules.FindTarget(plant, host.Zombies, (DamageRangeFlags)13,
            20f, 45f, 70f, 110f, 60f);
        Assert.Equal(expect, target is not null);
        Assert.Equal(expect, ReferenceEquals(target, dolphin));
    }

    [Fact]
    public void OrdinaryZombie_LeftIsRejected_CloseFrontAllowed_TooFarRejected()
    {
        // Normal forward walker at the very position that works for WalkingInPool.
        var hostLeft = new NullActorHost(0x12403u);
        var pLeft = SpawnPlant(hostLeft, "P_18", 4, 0);
        SpawnZombie(hostLeft, "Z_01", 300f, 0);
        Assert.Null(SquashTargetRules.FindTarget(pLeft, hostLeft.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        Step(hostLeft, pLeft);
        Assert.Equal(SquashComponent.StateNotReady, pLeft.State);
        Assert.Equal(0, pLeft.TargetHandle);

        // Ordinary zombie close in front (body [386,428] overlaps [380,425]) -> normal lookright.
        var hostFront = new NullActorHost(0x12404u);
        var pFront = SpawnPlant(hostFront, "P_18", 4, 0);
        var front = SpawnZombie(hostFront, "Z_01", 350f, 0);
        Assert.Same(front, SquashTargetRules.FindTarget(pFront, hostFront.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        Step(hostFront, pFront);
        Assert.Equal(SquashComponent.StateLook, pFront.State);
        Assert.Equal(front.Handle, pFront.TargetHandle);
        Assert.Equal(367, pFront.SquashTargetX); // 350+36+21-40
        Assert.False(pFront.SquashLookLeft);    // 367 < 360 is false -> anim_lookright

        // Ordinary zombie beyond the source 70 px trigger range -> never a target.
        var hostFar = new NullActorHost(0x12405u);
        var pFar = SpawnPlant(hostFar, "P_18", 4, 0);
        SpawnZombie(hostFar, "Z_01", 466f, 0); // body [502,544], range 77
        Assert.Null(SquashTargetRules.FindTarget(pFar, hostFar.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        // Far-right boundary is unchanged: 459 (range 70) passes, 460 (range 71) does not.
        var hostEdge = new NullActorHost(0x12406u);
        var pEdge = SpawnPlant(hostEdge, "P_18", 4, 0);
        var at70 = SpawnZombie(hostEdge, "Z_01", 459f, 0);
        Assert.Same(at70, SquashTargetRules.FindTarget(pEdge, hostEdge.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        hostEdge.Zombies.Clear();
        SpawnZombie(hostEdge, "Z_01", 460f, 0);
        Assert.Null(SquashTargetRules.FindTarget(pEdge, hostEdge.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
    }

    [Fact]
    public void Dolphin_OnlyWalkingInPoolGetsTheInset_OtherPhasesStayRejectedOnTheLeft()
    {
        static ActorInstance Make(NullActorHost host, DolphinRiderPhase phase, ActorPhase actorPhase, float x)
        {
            var z = SpawnZombie(host, "Z_15", x, 0);
            z.DolphinPhase = phase;
            z.Phase = actorPhase;
            z.InPool = true;
            z.SetBodySpanOverride(20f, 42f); // isolate the phase gate (same body rect for all)
            return z;
        }

        // WalkingInPool: the one phase that passes at x=300 (right edge 362, aPlantX 320).
        var hostOk = new NullActorHost(0x12410u);
        var pOk = SpawnPlant(hostOk, "P_18", 4, 0);
        Make(hostOk, DolphinRiderPhase.WalkingInPool, ActorPhase.Walking, 300f);
        Assert.NotNull(SquashTargetRules.FindTarget(pOk, hostOk.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));

        // On land / with dolphin, without dolphin, RIDING (phase list exclusion), IN_JUMP /
        // INTO_POOL (explicit exclusion + OffGround range gate): same geometry, all rejected.
        foreach (var (phase, actorPhase) in new[]
        {
            (DolphinRiderPhase.Walking, ActorPhase.Walking),
            (DolphinRiderPhase.WalkingWithoutDolphin, ActorPhase.Walking),
            (DolphinRiderPhase.Riding, ActorPhase.DolphinRiding),
            (DolphinRiderPhase.InJump, ActorPhase.DolphinInJump),
            (DolphinRiderPhase.IntoPool, ActorPhase.DolphinIntoPool),
        })
        {
            var host = new NullActorHost(0x12411u + (uint)phase);
            var plant = SpawnPlant(host, "P_18", 4, 0);
            var z = Make(host, phase, actorPhase, 300f);
            Assert.Null(SquashTargetRules.FindTarget(plant, host.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
            // Walking with dolphin at a normal close front position is still an ordinary target.
            if (phase == DolphinRiderPhase.Walking)
            {
                z.X = 320f; // right 382 >= 380 (no inset needed)
                Assert.Same(z, SquashTargetRules.FindTarget(plant, host.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
            }
        }

        // WalkingInPool at 300 is fine; switching phase off removes the inset.
        var host2 = new NullActorHost(0x12418u);
        var p2 = SpawnPlant(host2, "P_18", 4, 0);
        var d = Make(host2, DolphinRiderPhase.WalkingInPool, ActorPhase.Walking, 300f);
        Assert.NotNull(SquashTargetRules.FindTarget(p2, host2.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        d.DolphinPhase = DolphinRiderPhase.Walking;
        Assert.Null(SquashTargetRules.FindTarget(p2, host2.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
    }

    [Fact]
    public void Football_AndVaultShift_StayDataDriven_AndWalkBackwardsClauseMatchesSource()
    {
        // Z_08 football: Melee.squashTargetShift=60. Body [X+50,X+107]: at 213 right=320 passes;
        // at 212 right=319 fails. Range at 213 is -(320-380)=60 <= 70.
        var hostF = new NullActorHost(0x12420u);
        var pF = SpawnPlant(hostF, "P_18", 4, 0);
        var fb = SpawnZombie(hostF, "Z_08", 213f, 0);
        Assert.Same(fb, SquashTargetRules.FindTarget(pF, hostF.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        fb.X = 212f;
        Assert.Null(SquashTargetRules.FindTarget(pF, hostF.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        // A normal zombie at the same left position is NOT shifted.
        var hostN = new NullActorHost(0x12421u);
        var pN = SpawnPlant(hostN, "P_18", 4, 0);
        SpawnZombie(hostN, "Z_01", 213f, 0);
        Assert.Null(SquashTargetRules.FindTarget(pN, hostN.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));

        // Z_05 pole vaulter: PRE_VAULT (InPreVaultPhase && !Vaulted) and POST_VAULT (Vaulted)
        // get the same 60 inset at x=300; the ordinary walking phase does not.
        var hostV = new NullActorHost(0x12422u);
        var pV = SpawnPlant(hostV, "P_18", 4, 0);
        var vault = SpawnZombie(hostV, "Z_05", 300f, 0);
        vault.InPreVaultPhase = false; vault.Vaulted = false;
        Assert.Null(SquashTargetRules.FindTarget(pV, hostV.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        vault.InPreVaultPhase = true;
        Assert.Same(vault, SquashTargetRules.FindTarget(pV, hostV.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        vault.InPreVaultPhase = false; vault.Vaulted = true;
        Assert.Same(vault, SquashTargetRules.FindTarget(pV, hostV.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));

        // IsWalkingBackwards: mind-controlled = true. Source flags 13 for Squash has NO
        // DAMAGES_ONLY_MINDCONTROLLED bit, so EffectedByDamage rejects it before the gate.
        var hostM = new NullActorHost(0x12423u);
        var pM = SpawnPlant(hostM, "P_18", 4, 0);
        var mc = SpawnZombie(hostM, "Z_01", 300f, 0); // right 378 < 380
        SetProp(mc, "MindControlled", true);
        Assert.True(SquashTargetRules.IsWalkingBackwards(mc));
        Assert.Null(SquashTargetRules.FindTarget(pM, hostM.Zombies, (DamageRangeFlags)13, 20f, 45f, 70f, 110f, 60f));
        Step(hostM, pM);
        Assert.Equal(SquashComponent.StateNotReady, pM.State);
        // With a synthetic ONLY_MINDCONTROLLED mask the source OR-clause itself accepts the
        // backward walker although its right edge is left of aPlantX (range = 2 <= 70).
        var flags = (DamageRangeFlags)(13 | 128);
        Assert.Same(mc, SquashTargetRules.FindTarget(pM, hostM.Zombies, flags, 20f, 45f, 70f, 110f, 60f));
        SetProp(mc, "MindControlled", false);
        Assert.Null(SquashTargetRules.FindTarget(pM, hostM.Zombies, flags, 20f, 45f, 70f, 110f, 60f));
    }

    [Fact]
    public void FacingPlantX_MatchesSourceList_AndScaryPotterBranchIsExplicit()
    {
        var host = new NullActorHost(0x12430u);
        var z01 = SpawnZombie(host, "Z_01", 100f, 0);
        var z08 = SpawnZombie(host, "Z_08", 100f, 0, 3);
        var z15 = DolphinInPool(host, 100f, 0, 4);
        var z05 = SpawnZombie(host, "Z_05", 100f, 0, 5);
        Assert.Equal(380, SquashTargetRules.FacingPlantX(380, z01, false, 60));
        Assert.Equal(320, SquashTargetRules.FacingPlantX(380, z08, false, 60));
        Assert.Equal(320, SquashTargetRules.FacingPlantX(380, z15, false, 60));
        z15.DolphinPhase = DolphinRiderPhase.Walking;
        Assert.Equal(380, SquashTargetRules.FacingPlantX(380, z15, false, 60));
        z15.DolphinPhase = DolphinRiderPhase.WalkingWithoutDolphin;
        Assert.Equal(380, SquashTargetRules.FacingPlantX(380, z15, false, 60));
        Assert.Equal(380, SquashTargetRules.FacingPlantX(380, z05, false, 60));
        Assert.Equal(320, SquashTargetRules.FacingPlantX(380, z05, true, 60));
        z05.InPreVaultPhase = false; z05.Vaulted = true;
        Assert.Equal(320, SquashTargetRules.FacingPlantX(380, z05, false, 60));
        // Scary Potter (vasebreaker, IsScaryPotterLevel) is a mode flag in source: all zombies
        // get the -60. No vasebreaker mode exists in this runtime, so only the pure rule covers it.
        Assert.Equal(320, SquashTargetRules.FacingPlantX(380, z01, false, 60, scaryPotterLevel: true));
        Assert.Equal(380, SquashTargetRules.FacingPlantX(380, z01, false, 60, scaryPotterLevel: false));
        // Value comes from the Squash data parameter (60), never from a literal in the actor loop.
        var sq = Catalog.Get("P_18").Components.Single(c => c.Type == "squash");
        Assert.Equal(60f, sq.GetFloat("vaultTargetShift", 0f));
    }

    [Fact]
    public void RenderOrder_OnlySquashOffGroundStates_UseTheParticleRowSlot()
    {
        var host = new NullActorHost(0x12440u);
        var squash = SpawnPlant(host, "P_18", 4, 2);
        Assert.Equal(RowBandZ.Plant(2), ActorRenderOrderRules.BattleZIndex(squash)); // NotReady: normal plant row2 slot
        foreach (var state in new[] { SquashComponent.StateLook, SquashComponent.StatePreLaunch })
        {
            squash.State = state;
            Assert.False(ActorRenderOrderRules.UsesRaisedRenderOrder(squash));
            Assert.Equal(RowBandZ.Plant(2), ActorRenderOrderRules.BattleZIndex(squash));
        }
        foreach (var state in new[] { SquashComponent.StateRising, SquashComponent.StateFalling, SquashComponent.StateDoneFalling })
        {
            squash.State = state;
            Assert.True(ActorRenderOrderRules.UsesRaisedRenderOrder(squash));
            Assert.Equal(RowBandZ.Particle(2), ActorRenderOrderRules.BattleZIndex(squash)); // raised uses expanded particle slot70
        }
        // OnSpawn of a fresh Squash resets the state and therefore the slot (no permanent z).
        var comp = squash.Components.Single(c => c.Type == "squash");
        comp.OnSpawn(squash, new ActorContext(squash, host));
        Assert.Equal(SquashComponent.StateNotReady, squash.State);
        Assert.Equal(RowBandZ.Plant(2), ActorRenderOrderRules.BattleZIndex(squash));
        var fresh = SpawnPlant(host, "P_18", 4, 2, 90);
        Assert.Equal(RowBandZ.Plant(2), ActorRenderOrderRules.BattleZIndex(fresh));
    }

    [Fact]
    public void RenderOrder_OtherActorsAndOtherStates_AreUntouched()
    {
        var host = new NullActorHost(0x12441u);
        foreach (var id in new[] { "P_01", "P_02", "P_04", "P_07", "P_19", "P_22" })
        {
            var plant = SpawnPlant(host, id, 3, 1, 100 + id[^1]);
            var before = ActorRenderOrderRules.BattleZIndex(plant);
            Assert.Equal(RowBandZ.Plant(1), before);
            // Scramble through several integer states: only a 'squash' component may raise z.
            foreach (var state in new[] { 1, 2, 3, 4, 5 })
            {
                plant.State = state;
                Assert.False(ActorRenderOrderRules.UsesRaisedRenderOrder(plant));
                Assert.Equal(before, ActorRenderOrderRules.BattleZIndex(plant));
            }
        }
        for (var row = 0; row <= 4; row++)
        {
            var z = SpawnZombie(host, "Z_01", 350f, row, 500 + row);
            Assert.Equal(RowBandZ.ZombieBody(row), ActorRenderOrderRules.BattleZIndex(z));
        }
    }

    [Fact]
    public void RenderOrder_RowPriority_AboveOwnZombiesAndSubLayers_BelowNextRowActors()
    {
        var host = new NullActorHost(0x12442u);
        for (var row = 0; row <= 5; row++)
        {
            var squash = SpawnPlant(host, "P_18", 4, row, 1000 + row);
            squash.State = SquashComponent.StateRising;
            var raised = ActorRenderOrderRules.BattleZIndex(squash);
            Assert.Equal(RowBandZ.Particle(row), raised);
            // Same row: all actor layers, projectile, mower and hit particle are below raised Squash.
            Assert.True(raised > RowBandZ.DancerArm(row));
            Assert.True(raised > RowBandZ.Projectile(row));
            Assert.True(raised > RowBandZ.Mower(row));
            Assert.True(raised > RowBandZ.HitParticle(row));
            // Own dust particle at source renderOrder+4 stays above.
            Assert.True(raised < RowBandZ.Dust(row));
            // The highest compressed slot of the previous row stays below this row.
            if (row > 0) Assert.True(raised > RowBandZ.HighestEffect(row - 1));
            // Next row's lowest slot (ice) and its plants/zombies are above.
            if (row < 5)
            {
                Assert.True(raised < RowBandZ.Ice(row + 1));
                Assert.True(raised < RowBandZ.Plant(row + 1));
                Assert.True(raised < RowBandZ.ZombieBody(row + 1));
            }
            // Never the cursor-preview / HUD band: highest raised row-5 = 570 < 591 < 592.
            Assert.True(raised <= RowBandZ.Particle(5));
        }
    }

    [Fact]
    public void RenderOrder_RaisedExactlyOnTheRisingTransitionTick_AndThroughLanding()
    {
        var host = new NullActorHost(0x12443u);
        var plant = SpawnPlant(host, "P_18", 4, 0);
        var zombie = SpawnZombie(host, "Z_01", 420f, 0);
        zombie.Speed = 0f;
        Assert.Equal(0, ActorRenderOrderRules.BattleZIndex(plant));
        Step(host, plant);
        Assert.Equal(SquashComponent.StateLook, plant.State);
        Assert.Equal(0, ActorRenderOrderRules.BattleZIndex(plant)); // LOOK: still normal plant layer
        for (var i = 2; i <= 80; i++) Step(host, plant);
        Assert.Equal(SquashComponent.StateLook, plant.State);
        Step(host, plant); // 81: PRE_LAUNCH begins, anim_jumpup starts; layer is still plant
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(0, ActorRenderOrderRules.BattleZIndex(plant));
        for (var i = 82; i <= 125; i++) Step(host, plant); // last prelaunch tick (timer 1)
        Assert.Equal(SquashComponent.StatePreLaunch, plant.State);
        Assert.Equal(1, plant.StateTimer);
        Assert.Equal(0, ActorRenderOrderRules.BattleZIndex(plant));
        Step(host, plant); // 126: STATE_SQUASH_RISING is assigned in this very step
        Assert.Equal(SquashComponent.StateRising, plant.State);
        Assert.Equal(50, plant.StateTimer);
        Assert.Equal(RowBandZ.Particle(0), ActorRenderOrderRules.BattleZIndex(plant)); // same tick, not one tick later
        var expectedRaised = RowBandZ.Particle(0);
        for (var i = 127; i <= 180; i++)
        {
            Step(host, plant);
            Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        }
        Assert.Equal(SquashComponent.StateFalling, plant.State);
        Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        for (var i = 181; i <= 186; i++)
        {
            Step(host, plant);
            Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        }
        Assert.Equal(SquashComponent.StateDoneFalling, plant.State);
        Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        for (var i = 187; i <= 285; i++)
        {
            Step(host, plant);
            Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        }
        Assert.Equal(1, plant.StateTimer);
        Step(host, plant); // 286: Die() -> removal request; state stays DONE_FALLING until freed
        Assert.False(plant.IsAlive);
        Assert.Equal(expectedRaised, ActorRenderOrderRules.BattleZIndex(plant));
        // Spawn the replacement on the same row: it is a new NotReady Squash -> plant layer.
        var replant = SpawnPlant(host, "P_18", 4, 0, 42);
        Assert.Equal(SquashComponent.StateNotReady, replant.State);
        Assert.Equal(0, ActorRenderOrderRules.BattleZIndex(replant));
        Assert.Equal(RowBandZ.ZombieBody(0), ActorRenderOrderRules.BattleZIndex(zombie)); // ordinary zombies use expanded body slot10
    }
}
