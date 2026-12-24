using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M1 core facts: Cabbage-pult projectile motion/deflection data and FlowerPot
/// 100-tick invulnerable state. Pure Actor/Core simulation; no LevelScene/capability claim.</summary>
public sealed class World5M1CoreTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void CabbagePultAndFlowerPot_Data_WireShooterReanimAndPotComponents()
    {
        var cat = Catalog;
        var cabbage = cat.Get("P_33");
        Assert.Equal("CABBAGE_PULT", cabbage.LegacyId);
        Assert.Equal("Cabbagepult", cabbage.Reanim!.Body);
        Assert.Equal("anim_shooting", cabbage.Shoot!.Animation);
        Assert.Equal(32, cabbage.Shoot.Counter);
        Assert.Equal(31, cabbage.Shoot.FireTick);
        Assert.Equal(5f, cabbage.Shoot.OriginX);
        Assert.Equal(-12f, cabbage.Shoot.OriginY);
        Assert.Contains(cabbage.Components, c => c.Type == "shooter");
        Assert.Equal(10f, cabbage.BodyRate!.InitialMinFps);
        Assert.Equal(15f, cabbage.BodyRate.InitialMaxFps);
        Assert.Equal("anim_blink", Assert.Single(cabbage.Blink!.Clips).Animation);
        var proj = cat.GetProjectile("CABBAGE");
        Assert.Equal(ProjectileMotionKind.Lobbed, proj.Motion);
        Assert.Equal(ProjectileFamily.Cabbage, proj.Family);
        Assert.Equal(40, proj.Damage);
        Assert.Equal(13, (int)proj.RangeFlags);
        Assert.Equal(-30f, proj.LobbedMinCollisionZ);
        Assert.Equal(80f, proj.LobbedGroundZ);
        Assert.Equal(0.115f, proj.LobbedAccelerationZ, 4);
        Assert.Equal("throw", Assert.Single(proj.FireCues));
        var pot = cat.Get("P_34");
        Assert.Equal("FLOWER_POT", pot.LegacyId);
        Assert.Equal("Pot", pot.Reanim!.Body);
        Assert.Contains(pot.Components, c => c.Type == "flowerpot");
        Assert.Equal(-4f, pot.Shadow!.OffsetX);
        Assert.Equal(72f, pot.Shadow.OffsetY);
        Assert.Equal(26f, pot.PlantDrawHeightOffset);
        Assert.Equal(-5f, cat.Get("P_01").FlowerPotHeightOffsetY);
        Assert.Equal(-10f, cat.Get("P_07").FlowerPotHeightOffsetY);
        Assert.Equal(0f, cat.Get("P_14").FlowerPotHeightOffsetY);
        Assert.Equal(-10f, cat.Get("P_26").FlowerPotHeightOffsetY);
    }

    [Fact]
    public void R75_PotAwarePlantingGhostOffset_AndOriginalSunCollectTarget_ArePureDataRules()
    {
        var cat = Catalog;
        var cabbage = cat.Get("P_33"); var chomper = cat.Get("P_07"); var pot = cat.Get("P_34");
        var cabbageGhost = 340f + FlowerPotRules.PlantDrawHeightOffsetWithPot(cabbage.PlantDrawHeightOffset, true, false, cabbage.FlowerPotHeightOffsetY);
        var chomperGhost = 235f + FlowerPotRules.PlantDrawHeightOffsetWithPot(chomper.PlantDrawHeightOffset, true, false, chomper.FlowerPotHeightOffsetY);
        Assert.Equal(335f, cabbageGhost);
        Assert.Equal(225f, chomperGhost);
        Assert.Equal(340f, FlowerPotRules.PlantDrawHeightOffsetWithPot(340f, false, false, -5f));
        // FLOWERPOT's own seed never adds its FlowerPotHeightOffset (its static +26 stays).
        Assert.Equal(pot.PlantDrawHeightOffset, FlowerPotRules.PlantDrawHeightOffsetWithPot(pot.PlantDrawHeightOffset, true, true, pot.FlowerPotHeightOffsetY));
        // Original runtime gameplay sun target (45,30), not the old wide HUD-anchored (-88,30):
        // a real first sky sun at (411,60) reaches credit after 80 battle ticks on any window.
        static int CreditLatency(float x, float y, float tx, float ty)
        {
            var moves = 0;
            while (MathF.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y)) >= SunCoinRules.CollectArriveDistance)
            { x += (tx - x) / SunCoinRules.CollectStepDivisor; y += (ty - y) / SunCoinRules.CollectStepDivisor; moves++; }
            return moves + 1;
        }
        Assert.Equal(45f, SunCoinRules.GameplaySunCollectTargetX);
        Assert.Equal(30f, SunCoinRules.GameplaySunCollectTargetY);
        Assert.Equal(80, CreditLatency(411f, 60f, SunCoinRules.GameplaySunCollectTargetX, SunCoinRules.GameplaySunCollectTargetY));
        Assert.True(CreditLatency(411f, 60f, 45f - 133f, 30f) > 80);
    }

    [Fact]
    public void R78_CollectedPresentationDistance_UsesDisplayedPosition_AndLastFrameScaleAlphaMatches800()
    {
        const float shift = 133f;
        var sunRuntimeTargetX = SunCoinRules.GameplaySunCollectTargetX;
        var sunRuntimeTargetY = SunCoinRules.GameplaySunCollectTargetY;
        var sunStartX = 411f; var sunStartY = 60f;
        var sunStartDistance = MathF.Sqrt((sunStartX - sunRuntimeTargetX) * (sunStartX - sunRuntimeTargetX) + (sunStartY - sunRuntimeTargetY) * (sunStartY - sunRuntimeTargetY));
        var sunLastX = 52.7540131f; var sunLastY = 30.6355762f;
        var sunLastRuntimeDistance = MathF.Sqrt((sunLastX - sunRuntimeTargetX) * (sunLastX - sunRuntimeTargetX) + (sunLastY - sunRuntimeTargetY) * (sunLastY - sunRuntimeTargetY));
        Assert.Equal(0f, SunCoinRules.CollectedPresentationProgress(sunStartDistance, sunStartDistance, SunCoinRules.CollectArriveDistance));
        var sunProgress = SunCoinRules.CollectedPresentationProgress(sunStartDistance, sunLastRuntimeDistance, SunCoinRules.CollectArriveDistance);
        Assert.Equal(1f, sunProgress); // last-flight-frame runtime distance is inside the <8 arrival band
        var sunDisplayX = sunLastX - shift * sunProgress; var sunDisplayY = sunLastY;
        var sunVisibleDistance = MathF.Sqrt((sunDisplayX - (sunRuntimeTargetX - shift)) * (sunDisplayX - (sunRuntimeTargetX - shift)) + (sunDisplayY - sunRuntimeTargetY) * (sunDisplayY - sunRuntimeTargetY));
        Assert.Equal(sunLastRuntimeDistance, sunVisibleDistance, 4); // displayed position vs displayed HUD target
        var sunScaleWide = SunCoinRules.CollectedScaleForValue(25, sunVisibleDistance);
        var sunScale800 = SunCoinRules.CollectedScaleForValue(25, sunLastRuntimeDistance);
        Assert.Equal(0.5f, sunScaleWide, 4); Assert.Equal(sunScale800, sunScaleWide);
        var sunAlphaWide = Math.Clamp(sunVisibleDistance * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f);
        Assert.Equal(0.35f, sunAlphaWide, 4);

        // Money uses the <12 arrival band and its own clamp(.05,.5,1) scale; sample is the
        // review14 last displayed coin distance 11.4477 (baseline 800 0.572385/0.4006695).
        const float coinRuntimeTargetX = CoinRules.CoinBankTargetX; const float coinTargetY = CoinRules.CoinBankTargetY;
        const float coinLastX = 39f + 11.4477f; const float coinLastY = coinTargetY;
        var coinProgress = SunCoinRules.CollectedPresentationProgress(400f, 11.4477f, CoinRules.MoneyCollectArriveDistance);
        Assert.Equal(1f, coinProgress);
        var coinDisplayX = coinLastX - shift * coinProgress;
        var coinVisibleDistance = MathF.Sqrt((coinDisplayX - (coinRuntimeTargetX - shift)) * (coinDisplayX - (coinRuntimeTargetX - shift)) + (coinLastY - coinTargetY) * (coinLastY - coinTargetY));
        Assert.Equal(11.4477f, coinVisibleDistance, 4);
        var coinScale = Math.Clamp(coinVisibleDistance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
        var coinAlpha = Math.Clamp(coinVisibleDistance * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f);
        Assert.Equal(11.4477f * 0.05f, coinScale, 4);
        Assert.Equal(0.572385f, coinScale, 5);
        Assert.Equal(0.4006695f, coinAlpha, 5);
    }

    private static LobbedProjectile NewLob(float x, float y, int row, float rangeX, float rangeY,
        TerrainKind terrain = TerrainKind.Day, float rotationSpeed = -0.05f)
    {
        var proj = Catalog.GetProjectile("CABBAGE");
        var shadowY = ProjectileShadow.InitialShadowY(x, row, terrain);
        return Assert.IsType<LobbedProjectile>(BattleProjectile.Create(7, proj, x, y, row,
            rangeX / proj.LobbedRangeDivisorTicks, proj.Damage, shadowY, false, proj.RangeFlags,
            rotationSpeed: rotationSpeed,
            velocityY: 0f, lobbedVelocityZ: rangeY / proj.LobbedRangeDivisorTicks + proj.LobbedVelocityZBase,
            lobbedAccelerationZ: proj.LobbedAccelerationZ, lobbedRotationStart: proj.LobbedRotationStart,
            terrain: terrain, rows: 5));
    }

    [Fact]
    public void CabbageLob_FlatArc_MatchesSourceOrderAndGroundHit()
    {
        var lob = NewLob(105f, 100f, 2, 300f, 0f);
        Assert.Equal(2.5f, lob.VelocityX, 4);
        Assert.Equal(-7f, lob.VelocityZ, 4);
        Assert.Equal(105f, lob.X, 4);
        Assert.Equal(0f, lob.Z, 4);
        Assert.Equal(-7f * MathF.PI / 25f, lob.Rotation, 4);
        Assert.Equal(DamageFlags.BypassShield, lob.DamageFlagsOnHit(false));
        Assert.Equal(DamageFlags.BypassShield, lob.DamageFlagsOnHit(true));
        Assert.True(lob.CollisionAllowedThisTick);
        Assert.Equal(-0.05f, lob.RotationSpeed, 4);
        lob.AdvanceLobMotion();
        Assert.Equal(1, lob.AgeTicks);
        Assert.Equal(107.5f, lob.X, 4);
        // mVelZ += 0.115 then mPosZ += mVelZ: -6.885.
        Assert.Equal(-6.885f, lob.VelocityZ, 4);
        Assert.Equal(-6.885f, lob.Z, 4);
        Assert.Equal(-7f * MathF.PI / 25f - 0.05f, lob.Rotation, 4);
        var safety = 0;
        while (!lob.HitGround && safety++ < 400)
            lob.AdvanceLobMotion();
        Assert.True(lob.HitGround);
        Assert.True(lob.Z > 80f);
    }

    [Fact]
    public void CabbageLob_RoofSlope_ShadowAndFlightHandOffEveryTick()
    {
        // Roof col1 x=120..: GetPosYBasedOnRow drops 0.25 per px for x<440.
        var lob = NewLob(120f, BoardGeometry.GridToPixelY(1, 2, TerrainKind.Roof) - 12f, 2, 120f, 0f, TerrainKind.Roof);
        var shadow0 = lob.ShadowY;
        var y0 = lob.Y;
        lob.AdvanceLobMotion();
        var dx = lob.X - 120f;
        Assert.Equal(1f, dx, 4);
        var expectedSlope = -dx * 0.25f;
        Assert.Equal(expectedSlope, lob.ShadowY - shadow0, 4);
        Assert.Equal(expectedSlope, lob.Y - y0, 4);
        Assert.Equal(-6.885f - expectedSlope, lob.Z, 4);
    }

    [Fact]
    public void CabbageLob_CollisionGatesAfterAge20_AndUsesTruncatedRectAndBodySpan()
    {
        var lob = NewLob(300f, 200f, 2, 0.1f, 0f);
        // Rising or Z <= -30 after age 20 blocks collision (Projectile.cpp 538-575).
        for (var i = 0; i < 9; i++) lob.AdvanceLobMotion();
        Assert.True(lob.AgeTicks <= 20 && lob.CollisionAllowedThisTick);
        while (lob.AgeTicks <= 20) lob.AdvanceLobMotion();
        Assert.False(lob.CollisionAllowedThisTick);
        // A stationary target whose 42-wide body is [X+36, X+78], top Y-altitude, 115 high.
        var hitX = lob.CollisionX;
        var hitY = lob.CollisionY;
        Assert.True(lob.OverlapsZombieLob(2, hitX - 36f + 1f, hitY + 10f, 0f, 36f, 42f));
        Assert.False(lob.OverlapsZombieLob(1, hitX - 36f + 1f, hitY + 10f, 0f, 36f, 42f));
        Assert.False(lob.OverlapsZombieLob(2, hitX + 100f, hitY, 0f, 36f, 42f));
        Assert.False(lob.OverlapsZombieLob(2, hitX - 36f, hitY + 200f, 0f, 36f, 42f));
    }

    [Fact]
    public void FlowerPot_StartsInvulnerableFor100Ticks_ThenBecomesEatable()
    {
        var host = new NullActorHost(0x5101u);
        var cat = Catalog;
        var def = cat.Get("P_34");
        var actor = ActorSimulation.Spawn(cat, def, 1, 40f, 170f, 0, 0, true, host);
        Assert.Equal(47, actor.State);
        Assert.Equal(100, actor.StateTimer);
        Assert.False(actor.CanBeEaten);
        for (var i = 0; i < 99; i++)
            ActorSimulation.Step(actor, host);
        Assert.Equal(47, actor.State);
        Assert.Equal(1, actor.StateTimer);
        Assert.False(actor.CanBeEaten);
        ActorSimulation.Step(actor, host);
        Assert.Equal(0, actor.State);
        Assert.True(actor.CanBeEaten);
    }
}
