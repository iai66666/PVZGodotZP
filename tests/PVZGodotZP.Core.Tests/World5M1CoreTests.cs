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
    public void R79_CollectedScaleAlpha_UsesPreMoveCollectionDistance_PureSweep_AndGoldSourceAnchors()
    {
        // R81 REVIEW16: 0 distance is not a real collected-update value until HasCollectionDistance
        // is set by the first collected Update; default tokens are the pre-update gap frame.
        Assert.False(default(SunToken).HasCollectionDistance);
        // Pure source sweep: each collected update tick computes mCollectionDistance from the
        // PRE-move aDelta, then moves the token; the moved token is drawn with scale/alpha from
        // that pre-move scalar. (Coin.cpp 670-689/717-729/775-780; Sun sibling same ordering.)
        const float sunTx = SunCoinRules.GameplaySunCollectTargetX; const float sunTy = SunCoinRules.GameplaySunCollectTargetY;
        float sx = 411f, sy = 60f; var sunSamples = 0; var sunLastPre = 0f; var sunLastPost = 0f; var sunLastScale = 0f; var sunLastAlpha = 0f;
        while (sunSamples < 300)
        {
            var pre = MathF.Sqrt((sunTx - sx) * (sunTx - sx) + (sunTy - sy) * (sunTy - sy));
            if (pre < SunCoinRules.CollectArriveDistance) break; // credit tick: token removed before draw
            var postX = sx + (sunTx - sx) / SunCoinRules.CollectStepDivisor;
            var postY = sy + (sunTy - sy) / SunCoinRules.CollectStepDivisor;
            var postDist = MathF.Sqrt((sunTx - postX) * (sunTx - postX) + (sunTy - postY) * (sunTy - postY));
            var scale = SunCoinRules.CollectedScaleForValue(25, pre);
            var alpha = Math.Clamp(pre * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f);
            // The pre-move scalar is what the runtime stores as token.CollectionDistance this tick.
            Assert.Equal(pre, MathF.Sqrt((sunTx - sx) * (sunTx - sx) + (sunTy - sy) * (sunTy - sy)));
            Assert.True(postDist < pre);
            sunLastPre = pre; sunLastPost = postDist; sunLastScale = scale; sunLastAlpha = alpha;
            sx = postX; sy = postY; sunSamples++;
        }
        Assert.Equal(79, sunSamples); // 79 visible moved frames + next tick credits (latency 80)
        Assert.True(sunLastPre >= 8f && sunLastPost < 8f);
        Assert.Equal(0.5f, sunLastScale, 4); Assert.Equal(0.35f, sunLastAlpha, 4);

        // Gold: SpawnCoinForTest(Gold,300,300,Coin) → AddCoin top-left (300-10,300-8) = (290,292),
        // target coin bank (39,558), arrival radius 12. The last visible frame is the 71st
        // pre-move step (pre=12.02009, post=11.44769); the next tick's pre<12 credits and is not drawn.
        const float coinTx = CoinRules.CoinBankTargetX; const float coinTy = CoinRules.CoinBankTargetY;
        float cx = 290f, cy = 292f; var coinSamples = 0; var coinLastPre = 0f; var coinLastPost = 0f; var coinLastScale = 0f; var coinLastAlpha = 0f;
        while (coinSamples < 300)
        {
            var pre = MathF.Sqrt((coinTx - cx) * (coinTx - cx) + (coinTy - cy) * (coinTy - cy));
            if (pre < CoinRules.MoneyCollectArriveDistance) break; // source ScoreCoin → Die, not drawn
            var postX = cx + (coinTx - cx) / CoinRules.CollectStepDivisor;
            var postY = cy + (coinTy - cy) / CoinRules.CollectStepDivisor;
            var postDist = MathF.Sqrt((coinTx - postX) * (coinTx - postX) + (coinTy - postY) * (coinTy - postY));
            coinLastPre = pre; coinLastPost = postDist;
            coinLastScale = Math.Clamp(pre * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
            coinLastAlpha = Math.Clamp(pre * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f);
            cx = postX; cy = postY; coinSamples++;
        }
        Assert.Equal(71, coinSamples);
        Assert.True(MathF.Abs(coinLastPre - 12.0200968f) < 0.00003f);
        Assert.True(MathF.Abs(coinLastPost - 11.4476995f) < 0.00003f);
        // Source expected anchors from ROUND 15 review: pre-move 12.0200968 → .60100484/.420703388.
        Assert.True(MathF.Abs(coinLastScale - 0.60100484f) < 0.000002f);
        Assert.True(MathF.Abs(coinLastAlpha - 0.420703388f) < 0.000002f);
        // The post-move distance would produce the old (1-tick early) .572385/.400669; ensure the
        // sweep's source scalar is strictly distinct and that this credit tick would not render.
        var oldPostScale = Math.Clamp(coinLastPost * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
        var oldPostAlpha = Math.Clamp(coinLastPost * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f);
        Assert.True(coinLastScale - oldPostScale > 0.02f); Assert.True(coinLastAlpha - oldPostAlpha > 0.015f);
        Assert.True(coinLastPost < CoinRules.MoneyCollectArriveDistance); // next pre-move tick credits/dies

        // R78 displayed geometry still uses actual displayed position with normalized progress;
        // R79 only changes the scale/alpha distance to the token's stored pre-move scalar.
        const float shift = 133f;
        var sunProgress = SunCoinRules.CollectedPresentationProgress(367f, sunLastPost, SunCoinRules.CollectArriveDistance);
        Assert.Equal(1f, sunProgress);
        var displayedX = sx - shift * sunProgress; // sx is the last post-move token position
        var displayedDistance = MathF.Sqrt((displayedX - (sunTx - shift)) * (displayedX - (sunTx - shift)) + (sy - sunTy) * (sy - sunTy));
        Assert.Equal(sunLastPost, displayedDistance, 4);
    }
    [Fact]
    public void R83_FlowerPotUncoveredReroll_IsSynchronousAtPlantDeath_WithSharedRngOrderAndNoDelayedTickDraw()
    {
        var cat = Catalog;
        var hostA = new NullActorHost(0x8317u); var hostB = new NullActorHost(0x8317u);
        var potA = ActorSimulation.Spawn(cat, cat.Get("P_34"), 1, 40f, 170f, 2, 0, true, hostA);
        var topA = ActorSimulation.Spawn(cat, cat.Get("P_33"), 2, 40f, 170f, 2, 0, true, hostA);
        var potB = ActorSimulation.Spawn(cat, cat.Get("P_34"), 1, 40f, 170f, 2, 0, true, hostB);
        var topB = ActorSimulation.Spawn(cat, cat.Get("P_33"), 2, 40f, 170f, 2, 0, true, hostB);
        hostA.Plants.Add(potA); hostA.Plants.Add(topA); hostB.Plants.Add(potB); hostB.Plants.Add(topB);
        potA.BodyAnimationRateFps = 0f; potB.BodyAnimationRateFps = 0f;
        // A preceding shared-RNG consumer runs before the death; the pot reroll must take
        // the NEXT token synchronously at RequestRemove (not a later FlowerPotComponent.Tick).
        var priorA = hostA.Rng.NextFloatRange(7f); var priorB = hostB.Rng.NextFloatRange(7f);
        Assert.Equal(priorB, priorA);
        var oracle = hostA.Rng.Clone();
        var expectedRate = 10f + (float)oracle.NextFloatRange(5f);
        topA.RequestRemove();
        Assert.True(topA.RemoveRequested); Assert.False(topA.IsAlive); Assert.True(potA.IsAlive);
        Assert.Equal(expectedRate, potA.BodyAnimationRateFps);
        Assert.Equal(oracle.StateHash(), hostA.Rng.StateHash()); // exactly one draw consumed at death
        var expectedNext = (float)oracle.NextFloatRange(11f);
        Assert.Equal(expectedNext, (float)hostA.Rng.NextFloatRange(11f)); // following consumer gets the next token
        var hashAfterDeath = hostA.Rng.StateHash(); var rateAfterDeath = potA.BodyAnimationRateFps;
        var potComponent = potA.GetComponent<FlowerPotComponent>()!;
        potComponent.Tick(potA, new ActorContext(potA, hostA));
        Assert.Equal(hashAfterDeath, hostA.Rng.StateHash()); // delayed Tick transition draws no RNG
        Assert.Equal(rateAfterDeath, potA.BodyAnimationRateFps);
        // No covering plant and no dying top plant elsewhere: the control does not consume RNG.
        var control = hostB.Rng.Clone(); topB.BodyAnimationRateFps = topB.BodyAnimationRateFps;
        var topInOtherCell = ActorSimulation.Spawn(cat, cat.Get("P_33"), 3, 600f, 170f, 2, 0, true, hostB);
        hostB.Plants.Add(topInOtherCell);
        var controlHash = hostB.Rng.StateHash(); topInOtherCell.RequestRemove();
        Assert.Equal(controlHash, hostB.Rng.StateHash());
    }

    [Fact]
    public void R83_LobbedProjectile_GateAndHitGroundUsePreSlopeZ_BlockAge116AllowAge117()
    {
        var proj = Catalog.GetProjectile("CABBAGE");
        // Real Cabbage-pult roof shot values from REVIEW19: first-move state age=1 X=48.0916672,
        // Y+Z=315.356659, origin (45,323), row2; vX=3.0916667, vZ0=-7.75833321, acc=.115.
        var shadowY = ProjectileShadow.InitialShadowY(45f, 2, TerrainKind.Roof);
        var lob = new LobbedProjectile(7, proj, 45f, 323f, 2, 3.0916667f, proj.Damage, shadowY, false, proj.RangeFlags,
            velocityY: 0f, velocityZ: -7.75833321f, accelerationZ: proj.LobbedAccelerationZ,
            rotationSpeed: -0.05f, rotationStart: 0f, terrain: TerrainKind.Roof, rows: 5);
        while (lob.AgeTicks < 115) lob.AdvanceLobMotion();
        Assert.Equal(115, lob.AgeTicks);
        Assert.True(MathF.Abs(lob.PreSlopeZ - (-37.0465279f)) < 0.001f, $"age115 preSlope={lob.PreSlopeZ}");
        Assert.False(lob.CollisionAllowedThisTick);
        lob.AdvanceLobMotion();
        Assert.Equal(116, lob.AgeTicks);
        Assert.True(MathF.Abs(lob.PreSlopeZ - (-30.6919518f)) < 0.001f, $"age116 preSlope={lob.PreSlopeZ}");
        // Source gate reads slope-prior mPosZ <= aMinCollisionZ (-30): block this tick even
        // though the post-slope Z is slightly above -30 (which the old ordering wrongly allowed).
        Assert.True(lob.Z > proj.LobbedMinCollisionZ, $"postSlopeZ={lob.Z}");
        Assert.False(lob.CollisionAllowedThisTick);
        lob.AdvanceLobMotion();
        Assert.Equal(117, lob.AgeTicks);
        Assert.True(MathF.Abs(lob.PreSlopeZ - (-24.2223759f)) < 0.001f, $"age117 preSlope={lob.PreSlopeZ}");
        Assert.True(lob.CollisionAllowedThisTick);
        // Source Bungee AT_BOTTOM rect at review sample: x411,y210,alt0, bodyLeft-20,width110,top22.
        Assert.True(lob.OverlapsZombieLob(2, 411f, 210f, 0f, -20f, 110f, 22f));
        Assert.False(lob.OverlapsZombieLob(1, 411f, 210f, 0f, -20f, 110f, 22f));
        // Final slope hand-off is preserved: Z remains the post-slope height used for draw/shadow.
        Assert.True(lob.Z > lob.PreSlopeZ, $"Z={lob.Z} preSlopeZ={lob.PreSlopeZ}");
    }

    [Fact]
    public void R84_FlowerPotReroll_UsesFixedPlantCellColumn_NotSquashLandingX()
    {
        var cat = Catalog; var host = new NullActorHost(0x8421u);
        var pot4X = BoardGeometry.GridToPixelX(4); var pot5X = BoardGeometry.GridToPixelX(5);
        var pot4 = ActorSimulation.Spawn(cat, cat.Get("P_34"), 1, pot4X, 170f, 2, 0, true, host);
        var pot5 = ActorSimulation.Spawn(cat, cat.Get("P_34"), 2, pot5X, 170f, 2, 0, true, host);
        var squash = ActorSimulation.Spawn(cat, cat.Get("P_18"), 3, pot4X, 170f, 2, 0, true, host);
        host.Plants.Add(pot4); host.Plants.Add(pot5); host.Plants.Add(squash);
        Assert.Equal(4, squash.PlantCellColumn); Assert.Equal(0, squash.Column);
        Assert.Equal(4, PlantStackRules.CellColumn(squash));
        // Squash RISING/FALLING changes only mX to the landing column (x449 col5); mPlantCol stays 4.
        squash.X = pot5X + 9f;
        Assert.Equal(5, PlantStackRules.CellColumn(squash.X)); // moving geometry would find col5
        Assert.Equal(4, squash.PlantCellColumn); Assert.Equal(4, PlantStackRules.CellColumn(squash));
        Assert.Same(squash, PlantStackRules.GetTopPlantAt(host.Plants, 4, 2, PlantPriority.BungeeOrder));
        pot4.BodyAnimationRateFps = 0f; pot5.BodyAnimationRateFps = 0f;
        var oracle = host.Rng.Clone(); var expectedRoll = 10f + (float)oracle.NextFloatRange(5f);
        squash.RequestRemove();
        Assert.True(squash.RemoveRequested);
        Assert.Equal(expectedRoll, pot4.BodyAnimationRateFps);
        Assert.Equal(0f, pot5.BodyAnimationRateFps); // landing-column pot must NOT be rolled
        Assert.Equal(oracle.StateHash(), host.Rng.StateHash()); // exactly one shared RNG draw for original pot
        Assert.Same(pot4, PlantStackRules.GetTopPlantAt(host.Plants, 4, 2, PlantPriority.BungeeOrder));
        Assert.Same(pot5, PlantStackRules.GetTopPlantAt(host.Plants, 5, 2, PlantPriority.BungeeOrder));
    }

    [Fact]
    public void R84_CoveredPotZeroIdleRateIsPresentationFreeze_OtherPlantsZeroStillFallback()
    {
        var pot = Catalog.Get("P_34"); var cabbage = Catalog.Get("P_33"); var chomper = Catalog.Get("P_07");
        // Covered pot: 0 is the real source freeze state -> playback speed 0.
        Assert.Equal(0f, PlantAnimationRates.PresentationIdleFps(pot, false, 0f, 12f));
        // After uncover reroll the normal nonzero rate still drives fps/baseFps.
        Assert.Equal(14.2059f, PlantAnimationRates.PresentationIdleFps(pot, false, 14.2059f, 12f));
        // Other plants use 0 as their unset sentinel -> base fps fallback (not frozen).
        Assert.Equal(12f, PlantAnimationRates.PresentationIdleFps(cabbage, false, 0f, 12f));
        Assert.Equal(12f, PlantAnimationRates.PresentationIdleFps(chomper, false, 0f, 12f));
        // Preview pot is not the in-play covered state; keep the legacy base fallback.
        Assert.Equal(12f, PlantAnimationRates.PresentationIdleFps(pot, true, 0f, 12f));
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
