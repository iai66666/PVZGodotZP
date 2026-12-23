using System;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60-bowling: original Plant::UpdateBowling rules (local 1.0.0.1051 0x462CE0; GOTY
/// Plant.cpp:2362-2512) and the dedicated Zombie::TakeShieldDamage(400, 0) path used by
/// non-door shields (GOTY Zombie.cpp:7607-7631, DropShield 7546-7604).
/// </summary>
public class BowlingOriginalR60Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 700f, 280f, 2, 0, false, host);

    [Theory]
    [InlineData(280f, 278f, true)]
    [InlineData(280f, 282f, true)]
    [InlineData(280f, 280f, true)]
    [InlineData(280f, 277.99f, false)]
    [InlineData(280f, 282.01f, false)]
    [InlineData(380f, 336f, false)]
    public void AlignmentGate_IsInclusiveTwoPixelWindow(float rowY, float nutY, bool aligned)
    {
        Assert.Equal(aligned, BowlingRules.IsRowAligned(rowY, nutY));
    }

    [Fact]
    public void OverlapX_IsInclusive_AndNeverUsesY()
    {
        // Attack rect [100,160]; zombie body rect [zX+36, zX+78].
        // r141: original 1.0.0.1051 rectangle arithmetic is INT (Plant/Zombie mX,
        // GetRectOverlap takes Rect ints). A fractional zombie mPosX truncates to mX:
        // zX124.01 -> 124 (body starts at 160) is the same touching case as 124.
        Assert.True(BowlingRules.OverlapsAttackX(100f, 124f));   // body starts at 160: overlap == 0 counts
        Assert.True(BowlingRules.OverlapsAttackX(100f, 124.01f)); // truncates to 124, same touching case
        Assert.False(BowlingRules.OverlapsAttackX(100f, 125f));   // zX125: body starts 161, 1px short
        Assert.True(BowlingRules.OverlapsAttackX(100f, 22f));    // body ends at 100: overlap == 0 counts
        Assert.False(BowlingRules.OverlapsAttackX(100f, 21.99f));
        // Original Plant::UpdateBowling mX is int: (mX - aSpeed) is truncated to int each
        // tick. _ground velocity is NEGATIVE for the rightward X (rate12.13 -> aSpeed=-2.27):
        // 100 + 2.27 = 102.27 -> int 102. This is slower than the previous 2.27 float step.
        Assert.Equal(102, BowlingRules.AdvanceNutMx(100, -2.8f));
        Assert.Equal(104, BowlingRules.AdvanceNutMx(102, -2.8f));
        Assert.Equal(42, BowlingRules.AdvanceNutMx(40, -2.8f));
        // The helper takes only X (no Y parameter): original GetRectOverlap ignores Y.
    }

    [Fact]
    public void RenderOrder_IsSourceProjectileLayerRowBand_AndSmallerXMxDrawsOnTop()
    {
        // Plant::CalcRenderOrder in a bowling level: RENDER_LAYER_PROJECTILE(305000)+
        // row*10000 + (PLANT_ORDER_NORMAL(1)*5 - mX + 800).
        Assert.Equal(305685, BowlingRules.CalcRenderOrder(0, 120));
        Assert.Equal(315685, BowlingRules.CalcRenderOrder(1, 120));
        Assert.Equal(335005, BowlingRules.CalcRenderOrder(3, 800));
        Assert.True(BowlingRules.CalcRenderOrder(2, 120) < BowlingRules.CalcRenderOrder(3, 120));
        Assert.True(BowlingRules.CalcRenderOrder(3, 120) < BowlingRules.CalcRenderOrder(4, 120));
        // Same row: smaller X means bigger positive offset => later in the sorted render list.
        Assert.True(BowlingRules.CalcRenderOrder(3, 120) > BowlingRules.CalcRenderOrder(3, 700));
        for (var row = 0; row < 6; row++)
            Assert.Equal(row, BowlingRules.RenderRowFromOrder(BowlingRules.CalcRenderOrder(row, 120)));
    }

    [Fact]
    public void TargetEligibility_RequiresSameRowAliveAndNotMindControlled()
    {
        Assert.True(BowlingRules.IsTargetEligible(true, true, false, 2, 2));
        Assert.False(BowlingRules.IsTargetEligible(true, true, false, 1, 2));
        Assert.False(BowlingRules.IsTargetEligible(true, true, false, 3, 2));
        Assert.False(BowlingRules.IsTargetEligible(true, false, false, 2, 2));
        Assert.False(BowlingRules.IsTargetEligible(true, true, true, 2, 2));
        Assert.False(BowlingRules.IsTargetEligible(false, true, false, 2, 2));
    }

    [Fact]
    public void ImpactRoute_OriginalBranchOrder_AndDoorNotReadyNuance()
    {
        // Giant Wall-nut: always full TakeDamage(1800).
        Assert.Equal(BowlingImpactRoute.FullDamage,
            BowlingRules.SelectImpact(true, 0, ArmorFoley.ShieldLadder, ArmorFoley.HelmetPail));
        // DOOR only takes full 1800 when the plant is no longer NOTREADY (state != 0).
        Assert.Equal(BowlingImpactRoute.FullDamage,
            BowlingRules.SelectImpact(false, 1, ArmorFoley.ShieldDoor, 0));
        Assert.Equal(BowlingImpactRoute.FullDamage,
            BowlingRules.SelectImpact(false, -1, ArmorFoley.ShieldDoor, 0));
        // Fresh straight nut (state 0) reaches the generic non-NONE shield branch: 400 shield only.
        Assert.Equal(BowlingImpactRoute.ShieldOnly,
            BowlingRules.SelectImpact(false, 0, ArmorFoley.ShieldDoor, 0));
        // Newspaper / ladder: shield only, even if a helmet also exists (shield branch comes first).
        Assert.Equal(BowlingImpactRoute.ShieldOnly,
            BowlingRules.SelectImpact(false, 0, ArmorFoley.ShieldNewspaper, 0));
        Assert.Equal(BowlingImpactRoute.ShieldOnly,
            BowlingRules.SelectImpact(false, 1, ArmorFoley.ShieldNewspaper, ArmorFoley.HelmetTrafficCone));
        Assert.Equal(BowlingImpactRoute.ShieldOnly,
            BowlingRules.SelectImpact(false, -1, ArmorFoley.ShieldLadder, 0));
        // No shield -> helmet-only 900, otherwise full 1800.
        Assert.Equal(BowlingImpactRoute.HelmetOnly,
            BowlingRules.SelectImpact(false, 0, ArmorFoley.ShieldNone, ArmorFoley.HelmetTrafficCone));
        Assert.Equal(BowlingImpactRoute.HelmetOnly,
            BowlingRules.SelectImpact(false, 1, ArmorFoley.ShieldNone, ArmorFoley.HelmetPail));
        Assert.Equal(BowlingImpactRoute.FullDamage,
            BowlingRules.SelectImpact(false, 0, 0, 0));
    }

    [Fact]
    public void BoundaryAndHitDirection_MatchOriginalStateAndRowConditions()
    {
        Assert.Equal(0, BowlingRules.DirectionAfterBoundary(0, 2, 5));
        Assert.Equal(1, BowlingRules.DirectionAfterBoundary(-1, 0, 5));
        Assert.Equal(-1, BowlingRules.DirectionAfterBoundary(1, 4, 5));
        Assert.Equal(-1, BowlingRules.DirectionAfterBoundary(-1, 2, 5));
        Assert.Equal(1, BowlingRules.DirectionAfterBoundary(1, 2, 5));
        // row==4 or state==DOWN -> UP(-1)
        Assert.Equal(-1, BowlingRules.DirectionAfterHit(1, 2, 5, 0));
        Assert.Equal(-1, BowlingRules.DirectionAfterHit(0, 4, 5, 1));
        // row==0 or state==UP -> DOWN(+1)
        Assert.Equal(1, BowlingRules.DirectionAfterHit(-1, 2, 5, 1));
        Assert.Equal(1, BowlingRules.DirectionAfterHit(0, 0, 5, 0));
        // Interior NOTREADY: Sexy::Rand(2) / NextBelow(2): 0 -> DOWN(+1), 1 -> UP(-1).
        Assert.Equal(1, BowlingRules.DirectionAfterHit(0, 2, 5, 0));
        Assert.Equal(-1, BowlingRules.DirectionAfterHit(0, 2, 5, 1));
    }

    [Fact]
    public void NewspaperShieldOnly400_BreaksShield_DiscardsOverflow_AndLeavesBodyAlive()
    {
        var host = new NullActorHost(61u);
        var paper = Spawn("Z_06", host);
        Assert.Equal((150, 2, 270, true), (paper.ShieldHealth, paper.ShieldType, paper.Health, paper.IsAlive));
        Assert.Equal(150, ActorSimulation.ApplyShieldOnlyDamage(paper, BowlingRules.ShieldDamage, host));
        Assert.Equal((0, 0, 270, true, 0), (paper.ShieldHealth, paper.ActiveShieldType, paper.Health, paper.IsAlive, paper.HelmetHealth));
        Assert.NotEqual(ActorPhase.Dying, paper.Phase);
        Assert.Equal(new[] { ArmorFoley.NewspaperRipCue }, host.Cues);
        // TakeShieldDamage's flash/recoil side; a shield-only hit never sets a body flash.
        Assert.Equal(25, paper.ShieldJustGotShotCounter);
        Assert.Equal(12, paper.ShieldRecoilCounter);
        Assert.Equal(0, paper.JustGotShotCounter);
        // The 250 overflow is gone: another shield-only call has no shield to absorb.
        host.Cues.Clear();
        Assert.Equal(0, ActorSimulation.ApplyShieldOnlyDamage(paper, BowlingRules.ShieldDamage, host));
        Assert.Empty(host.Cues);
        Assert.Equal((0, 270, true), (paper.ShieldHealth, paper.Health, paper.IsAlive));
        // Once paperless, a normal bowling full hit is an ordinary 1800 body hit.
        Assert.True(ActorSimulation.ApplyDamage(paper, BowlingRules.FullDamage, DamageKind.Normal, host));
        Assert.Equal(0, paper.Health);
        Assert.False(paper.IsAlive);
    }

    [Fact]
    public void LadderShieldOnly400_PlaysShieldHit_HurtsOnlyShield()
    {
        var host = new NullActorHost(62u);
        var ladder = Spawn("Z_22", host);
        Assert.Equal((500, 3, 500), (ladder.ShieldHealth, ladder.ShieldType, ladder.Health));
        Assert.Equal(400, ActorSimulation.ApplyShieldOnlyDamage(ladder, BowlingRules.ShieldDamage, host));
        Assert.Equal((100, 3, 500, true), (ladder.ShieldHealth, ladder.ActiveShieldType, ladder.Health, ladder.IsAlive));
        Assert.Equal(new[] { ArmorFoley.ShieldHitCue }, host.Cues);
        host.Cues.Clear();
        Assert.Equal(100, ActorSimulation.ApplyShieldOnlyDamage(ladder, BowlingRules.ShieldDamage, host));
        Assert.Equal((0, 0, 500, true), (ladder.ShieldHealth, ladder.ActiveShieldType, ladder.Health, ladder.IsAlive));
        Assert.Equal(new[] { ArmorFoley.ShieldHitCue }, host.Cues);
    }

    [Fact]
    public void DoorShieldOnly400_LeavesBodyAndDoesNotKill_ThenFullHitKills()
    {
        var host = new NullActorHost(63u);
        var door = Spawn("Z_07", host);
        Assert.Equal((1100, 1, 270), (door.ShieldHealth, door.ShieldType, door.Health));
        Assert.Equal(400, ActorSimulation.ApplyShieldOnlyDamage(door, BowlingRules.ShieldDamage, host));
        Assert.Equal((700, 1, 270, true), (door.ShieldHealth, door.ActiveShieldType, door.Health, door.IsAlive));
        Assert.Equal(new[] { ArmorFoley.ShieldHitCue }, host.Cues);
        // Generic full 1800 (the bounced-nut/giant branch) still consumes shield then body.
        host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(door, BowlingRules.FullDamage, DamageKind.Normal, host));
        Assert.Equal((0, 0, 0, false), (door.ShieldHealth, door.ActiveShieldType, door.Health, door.IsAlive));
    }

    [Fact]
    public void ShieldOnly400_NoShieldOrInvalidFlags_RespectsTakeShieldDamageGate()
    {
        var host = new NullActorHost(64u);
        var cone = Spawn("Z_02", host);
        Assert.Equal(0, ActorSimulation.ApplyShieldOnlyDamage(cone, BowlingRules.ShieldDamage, host));
        Assert.Equal((370, 270, true), (cone.HelmetHealth, cone.Health, cone.IsAlive));
        Assert.Empty(host.Cues);

        var door = Spawn("Z_07", host, 2);
        Assert.Equal(400, ActorSimulation.ApplyShieldOnlyDamage(door, BowlingRules.ShieldDamage, host, DamageFlags.DoesntCauseFlash));
        Assert.Equal((700, 270), (door.ShieldHealth, door.Health));
        Assert.Equal(0, door.ShieldJustGotShotCounter);
        Assert.Equal(0, door.ShieldRecoilCounter);
        Assert.Empty(host.Cues); // flags 0x8 suppress TakeShieldDamage's foley
    }
}
