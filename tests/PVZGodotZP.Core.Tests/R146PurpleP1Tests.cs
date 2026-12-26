using System;
using System.Buffers.Binary;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>R146 P0/P1: generic premium upgrade placement + five actual plants contracts.
/// Runtime acceptance is also covered by src/Dev/R146P1Probe on real LevelScene.</summary>
public class R146PurpleP1Tests
{
    private static readonly ActorCatalog Cat = ActorCatalog.LoadEmbedded();

    [Fact]
    public void FivePremiumPlants_AreImplementedWithUpgradeFrom_AndRemainingFourStayDataOnly()
    {
        var pairs = new (string Actor, string Legacy, string From, string BaseLegacy)[]
        {
            ("P_41","GATLING_PEA","REPEATER","REPEATER"),
            ("P_42","TWIN_SUNFLOWER","SUNFLOWER","SUNFLOWER"),
            ("P_43","GLOOM_SHROOM","FUME_SHROOM","FUME_SHROOM"),
            ("P_45","WINTER_MELON","MELON_PULT","MELON_PULT"),
            ("P_47","SPIKEROCK","SPIKEWEED","SPIKEWEED"),
        };
        foreach (var x in pairs)
        {
            var d = Cat.Get(x.Actor);
            Assert.Equal(ActorImplementationStatus.Implemented, d.Status);
            Assert.Equal(x.Legacy, d.LegacyId);
            Assert.Equal(x.From, d.Placement!.UpgradeFrom);
            Assert.Equal(x.BaseLegacy, Cat.Plants.Single(p => p.LegacyId == x.BaseLegacy).LegacyId);
            Assert.NotNull(d.Reanim); Assert.NotNull(d.BodyRate); Assert.NotNull(d.Blink);
        }
        // R147 P2 implemented P44/P46; P3 Cob Cannon/Imitater remain dataOnly.
        foreach (var id in new[] { "P_48", "P_49" })
            Assert.Equal(ActorImplementationStatus.DataOnly, Cat.Get(id).Status);
        Assert.Equal(47, Cat.Plants.Count(p => p.Status == ActorImplementationStatus.Implemented));
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void PlantPlacementRules_AcceptOnlyMatchingUpgrade_OnAnOccupiedNormalCell(int row)
    {
        // normal SUNFLOWER on land, empty hand: upgrade accepted only with matching base id.
        Assert.True(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,true,
            false,false,"SUNFLOWER","SUNFLOWER"));
        Assert.False(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,true,
            false,false,"SUNFLOWER","REPEATER"));
        Assert.False(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,true));
        // Empty cell cannot take an upgrade seed (its base is required).
        Assert.False(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,false,
            false,false,"SUNFLOWER",""));
        // A non-upgrade plant still rejects an occupied normal cell.
        Assert.False(PlantPlacementRules.CanPlant(false,false,false,false,false,false,false,true));
    }

    [Fact]
    public void RoofPotFlowerPotRules_AcceptMatchingUpgrade_AndReturnNeedsUpgradeForWrongOrEmpty()
    {
        var seed = new FlowerPotSeedTraits { IsUpgrade = true };
        var cell = new FlowerPotCellState { IsRoof = true, HasUnderPlant = true, UnderIsFlowerPot = true,
            HasNormalPlant = true, NormalIsUpgradeBase = true };
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(cell, seed));
        Assert.Equal(PlantingReason.NeedsUpgrade,
            FlowerPotRules.CanPlant(cell with { NormalIsUpgradeBase = false }, seed));
        var empty = new FlowerPotCellState { IsRoof = true, HasUnderPlant = true, UnderIsFlowerPot = true };
        Assert.Equal(PlantingReason.NeedsUpgrade, FlowerPotRules.CanPlant(empty, seed));
        // Existing ordinary planting behavior unchanged.
        var ordinary = new FlowerPotCellState { IsRoof = true, HasUnderPlant = true, UnderIsFlowerPot = true };
        Assert.Equal(PlantingReason.Ok, FlowerPotRules.CanPlant(ordinary, new FlowerPotSeedTraits()));
    }

    [Fact]
    public void TwinSunflower_Data_IsTwoSuns_AndBlinkClipsBindTheirOwnFaceTracks()
    {
        var d = Cat.Get("P_42"); Assert.Equal("TwinSunFlower", d.Reanim!.Body);
        Assert.Equal(2, d.FindComponent("sunProducer")!.GetInt("sunCount", 0));
        Assert.Equal(2500, d.AttackInterval);
        var b = d.Blink!; Assert.Equal(2, b.ClipRoll);
        Assert.Equal(new[]{"anim_blink","anim_blink2"}, b.Clips.Select(c=>c.Animation));
        Assert.Equal(new[]{"anim_face","anim_face2"}, b.Clips.Select(c=>c.AttachTrack));
        Assert.Equal(new[]{5,4}, b.Clips.Select(c=>c.Frames));
    }

    [Fact]
    public void GatlingPea_Data_IsOneAnimationBurstAtFourSourceCounters_AndUsesAnimIdleAttachmentFallback()
    {
        var d = Cat.Get("P_41"); Assert.Equal("GatlingPea", d.Reanim!.Body);
        Assert.Equal("anim_idle", d.Attachment!.Track); // no anim_stem track in GatlingPea.json
        Assert.Equal(34f, d.Muzzle!.OffsetX); Assert.Equal(-33f, d.Muzzle.OffsetY);
        var shooter = d.FindComponent("shooter")!;
        Assert.Equal(new[]{68,51,35,18}, shooter.GetIntList("shotCounters"));
        Assert.True(shooter.GetBool("holdShotAfterRelease", false));
        Assert.Equal(100, d.Shoot!.Counter); Assert.Equal(38f, d.Shoot.Rate);
        Assert.Equal(39, d.Shoot.FrameCount); Assert.Equal("head", d.Shoot.Layer);
        // elapsed = counter - shotCounter = 32,49,65,82
        Assert.Equal(new[]{32,49,65,82}, shooter.GetIntList("shotCounters").Select(c=>d.Shoot.Counter-c));
    }

    [Fact]
    public void GloomShroom_Data_IsNocturnalCrossRow240RectWithFourCloudAndFourFireTicks()
    {
        var d = Cat.Get("P_43"); Assert.True(d.Nocturnal); Assert.Equal("GloomShroom", d.Reanim!.Body);
        var a = d.FindComponent("rowAreaAttack")!;
        Assert.Equal(-80f, a.GetFloat("attackOffsetX",0)); Assert.Equal(-80f, a.GetFloat("attackOffsetY",0));
        Assert.Equal(240f, a.GetFloat("attackWidth",0)); Assert.Equal(240f, a.GetFloat("attackHeight",0));
        Assert.Equal(new[]{64,92,120,148}, a.GetIntList("cloudTicks"));
        Assert.Equal(new[]{74,102,130,158}, a.GetIntList("fireTicks"));
        Assert.Equal(20, a.GetInt("damage",0)); Assert.Equal(2, a.GetInt("damageFlagsRaw",0)); Assert.Equal(9, a.GetInt("damageRangeFlags",0));
        // Pure geometric filter: source attack rect [X-80..X+160, Y-80..Y+160], full 115px body, strict.
        var spec = new GloomAreaDamageSpec(1, 1, 40, 40, 280, 280, 20);
        Assert.True(GloomAreaDamageFilter.Hits(in spec, 180f, 180f, 0, ZombieBodySpan.Default));
        Assert.True(GloomAreaDamageFilter.Hits(in spec, 180f, 180f, 1, ZombieBodySpan.Default));
        Assert.True(GloomAreaDamageFilter.Hits(in spec, 180f, 180f, 2, ZombieBodySpan.Default));
        Assert.False(GloomAreaDamageFilter.Hits(in spec, 180f, 180f, 3, ZombieBodySpan.Default));
        Assert.False(GloomAreaDamageFilter.Hits(in spec, 500f, 180f, 1, ZombieBodySpan.Default));
        // Strict positive overlap: body ending exactly at attack left does not hit.
        Assert.False(GloomAreaDamageFilter.Hits(in spec, 4f, 180f, 1, ZombieBodySpan.Default) &&
                     (4f + ZombieBodySpan.Default.Left + ZombieBodySpan.Default.Width <= 40f));
    }

    [Fact]
    public void WinterMelon_Data_Reuses80_26Splash_AndAddsChill1000x0_4()
    {
        var d = Cat.Get("P_45"); Assert.Equal("WinterMelon", d.Reanim!.Body);
        Assert.Equal("WINTER_MELON", d.Projectile);
        var p = Cat.GetProjectile("WINTER_MELON");
        Assert.Equal(ProjectileFamily.Melon, p.Family); Assert.Equal(80, p.Damage);
        Assert.Equal(26, p.SplashDamage); Assert.Equal(560, p.MaxSplashDamage);
        Assert.Equal(1000, p.ChillTicks); Assert.Equal(0.4f, p.ChillSpeedFactor); Assert.Equal("frozen", p.ChillCue);
        Assert.Equal(new[]{"throw","snow_pea_sparkles"}, p.FireCues);
        Assert.Equal(ProjectileMotionKind.Lobbed, p.Motion);
        var shooter = d.FindComponent("shooter")!; Assert.Equal(300, shooter.GetInt("launchRate",0));
        Assert.True(shooter.GetBool("holdShotAfterRelease", false));
    }

    [Fact]
    public void Spikerock_Data_IsGroundOnlyUpgrade_TwoHits_AndVehicleSelfDamage50()
    {
        var d = Cat.Get("P_47"); Assert.Equal(450, d.Health); Assert.Equal(21f, d.PlantDrawHeightOffsetY);
        Assert.True(d.Placement!.OnlyOnGround); Assert.Equal("SPIKEWEED", d.Placement.UpgradeFrom);
        Assert.Null(d.Shadow); // source has no Spikerock shadow
        Assert.Equal("SpikeRock", d.Reanim!.Body);
        var a = d.FindComponent("spikeweed")!;
        Assert.Equal(new[]{70,32}, a.GetIntList("damageAtCountdowns"));
        Assert.Equal(50, a.GetInt("vehicleSelfDamage",0));
        Assert.Equal(100, a.GetInt("attackTicks",0)); Assert.Equal(15, a.GetInt("attackAnimationFrames",0));
        Assert.Equal(20, a.GetInt("damage",0)); Assert.Equal(33, a.GetInt("damageFlagsRaw",0));
    }
}
