using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r80-almanacfix: data-driven Suburban Almanac display contract (source tables
/// from PvZ-Portable Plant.cpp / Zombie.cpp / SeedPacket.cpp / ReanimationLawn.cpp).</summary>
public class AlmanacR80DisplayTests
{
    private static AlmanacCatalog C => AlmanacCatalog.Embedded;

    private static readonly string[] Upgrades =
    {
        "GATLING_PEA", "WINTER_MELON", "TWIN_SUNFLOWER", "SPIKEROCK",
        "COB_CANNON", "GOLD_MAGNET", "GLOOM_SHROOM", "CATTAIL",
    };

    private static readonly string[] NoPlantShadow =
    {
        "LILY_PAD", "STARFRUIT", "TANGLE_KELP", "SEA_SHROOM", "COB_CANNON",
        "SPIKEWEED", "SPIKEROCK", "GRAVE_BUSTER", "CATTAIL",
    };

    private static readonly string[] NoZombieShadow = { "ZOMBONI", "BUNGEE_ZOMBIE", "CATAPULT_ZOMBIE", "BOSS" };

    [Fact]
    public void PacketBackgroundCel_EightUpgradesPurple_ImitaterZero_NormalTwo()
    {
        var cards = CardCatalog.Default;
        foreach (var id in Upgrades)
        {
            Assert.Equal(1, cards.Get(id).PacketBackgroundCel);
            Assert.Equal(1, C.FindPlant(id)!.GetType() == typeof(AlmanacPlantDef)
                ? cards.Get(id).PacketBackgroundCel : -1);
        }
        Assert.Equal(8, cards.All.Count(cid => cid.IsPlant && cid.PacketBackgroundCel == 1));
        Assert.Equal(0, cards.Get("IMITATER").PacketBackgroundCel);
        foreach (var id in new[] { "PEASHOOTER", "SUNFLOWER", "TALL_NUT", "MELON_PULT", "GRAVE_BUSTER", "SQUASH" })
            Assert.Equal(2, cards.Get(id).PacketBackgroundCel);
        Assert.Equal(2, SeedPacketLayout.NormalDayPacketCel);
        Assert.Equal(1, SeedPacketLayout.PacketBackgroundCel(false, true));
        Assert.Equal(0, SeedPacketLayout.PacketBackgroundCel(true, true));
        Assert.Equal(2, SeedPacketLayout.PacketBackgroundCel(false, false));
    }

    [Fact]
    public void PlantCardSpecialLayout_FourMissingTables_MatchSeedPacketSource()
    {
        var tall = C.FindPlant("TALL_NUT")!;
        Assert.Equal(0.6f, tall.CardScaleX, 4); Assert.Equal(0.6f, tall.CardScaleY, 4);
        // r139: the runtime cache is square 120x120, so Tallnut uses cacheOriginY 38 (original
        // 120x160 origin 40 minus 2 empty top rows) and cardOffsetY 8.6 (13.6 - 5) to keep the
        // original (6,11.6,36,36) cached-art layout entirely inside the packet.
        Assert.Equal(7f, tall.CardOffsetX); Assert.Equal(8.6f, tall.CardOffsetY);
        foreach (var id in new[] { "MELON_PULT", "WINTER_MELON" })
        {
            var p = C.FindPlant(id)!;
            Assert.Equal(0.7f, p.CardScaleX, 4); Assert.Equal(0.7f, p.CardScaleY, 4);
            Assert.Equal(13f, p.CardOffsetX); Assert.Equal(11f, p.CardOffsetY);
        }
        var cob = C.FindPlant("COB_CANNON")!;
        Assert.Equal(0.52f, cob.CardScaleX, 4); Assert.Equal(0.52f, cob.CardScaleY, 4);
        Assert.Equal(1f, cob.CardOffsetX); Assert.Equal(14f, cob.CardOffsetY);
        // unchanged authored layout
        var grave = C.FindPlant("GRAVE_BUSTER")!;
        Assert.Equal(0.8f, grave.CardScaleX, 4); Assert.Equal(5f, grave.CardOffsetX); Assert.Equal(7f, grave.CardOffsetY);
    }

    [Fact]
    public void PlantDrawHeightOffset_TwelveNonZeroEntries_MatchOriginalBoardNullTable()
    {
        var expectedDelta = new Dictionary<string, float>
        {
            ["FLOWER_POT"] = 26, ["LILY_PAD"] = 25, ["STARFRUIT"] = 10, ["TANGLE_KELP"] = 24,
            ["SEA_SHROOM"] = 28, ["COFFEE_BEAN"] = -20, ["PUMPKIN"] = 15, ["PUFF_SHROOM"] = 5,
            ["SCAREDY_SHROOM"] = -14, ["GRAVE_BUSTER"] = -40, ["SPIKEWEED"] = 15, ["SPIKEROCK"] = 21,
        };
        foreach (var p in C.Plants)
        {
            var wantDelta = expectedDelta.TryGetValue(p.Id, out var d) ? d : 0f;
            Assert.Equal(wantDelta, p.DrawHeightOffsetY, 4);
        }
        Assert.Equal(12, C.Plants.Count(p => p.DrawHeightOffsetY != 0f));
        // final static Y offset = AlmanacDialog::SetupPlant liveOffset + PlantDrawHeightOffset
        var total = new Dictionary<string, float>
        {
            ["FLOWER_POT"] = 6, ["LILY_PAD"] = 25, ["STARFRUIT"] = 10, ["TANGLE_KELP"] = 24,
            ["SEA_SHROOM"] = 28, ["COFFEE_BEAN"] = 0, ["PUMPKIN"] = 15, ["PUFF_SHROOM"] = 5,
            ["SCAREDY_SHROOM"] = -14, ["GRAVE_BUSTER"] = 15, ["SPIKEWEED"] = 15, ["SPIKEROCK"] = 21,
            ["TALL_NUT"] = 18,
        };
        foreach (var (id, want) in total) Assert.Equal(want, C.FindPlant(id)!.LiveOffsetY + C.FindPlant(id)!.DrawHeightOffsetY, 4);
        Assert.Equal(-40f, C.FindPlant("COB_CANNON")!.LiveOffsetX);
        Assert.Equal(0f, C.FindPlant("COB_CANNON")!.DrawHeightOffsetY);
        // SetupPlant values stay untouched for the cache path
        Assert.Equal(55f, C.FindPlant("GRAVE_BUSTER")!.LiveOffsetY);
        Assert.Equal(0f, C.FindPlant("GRAVE_BUSTER")!.CacheAnimTime);
    }

    [Fact]
    public void PlantLiveShadow_40Present_9SourceExcluded_OffsetsAndScales()
    {
        Assert.Equal(40, C.Plants.Count(p => p.LiveShadowGeometry != null));
        Assert.Equal(NoPlantShadow.OrderBy(x => x), C.Plants.Where(p => p.LiveShadowGeometry == null).Select(p => p.Id).OrderBy(x => x));
        void Shape(string id, float x, float y, float s)
        {
            var g = C.FindPlant(id)!.LiveShadowGeometry!;
            Assert.Equal(x, g.OffsetX); Assert.Equal(y, g.OffsetY); Assert.Equal(s, g.ScaleX); Assert.Equal(s, g.ScaleY);
        }
        Shape("PEASHOOTER", -3, 51, 1); Shape("CHOMPER", -21, 57, 1); Shape("PUFF_SHROOM", -3, 42, 0.5f);
        // r86 product decision: Sun-shroom almanac live body is anim_bigidle, so its data uses the source BIG-branch scale 1.0 (visible); gameplay shadows untouched.
        Shape("SUN_SHROOM", -3, 42, 1f); Shape("UMBRELLA_LEAF", -7, 52, 0.5f); Shape("FUME_SHROOM", -3, 47, 1.3f);
        Shape("GLOOM_SHROOM", -3, 47, 1.3f); Shape("CABBAGE_PULT", -3, 47, 1); Shape("MELON_PULT", -3, 47, 1);
        Shape("WINTER_MELON", -3, 47, 1); Shape("KERNEL_PULT", 0, 47, 1); Shape("SCAREDY_SHROOM", -9, 55, 1);
        Shape("FLOWER_POT", -4, 46, 1); Shape("TALL_NUT", -3, 54, 1.3f); Shape("PUMPKIN", -3, 46, 1.4f);
        Shape("CACTUS", -8, 50, 1); Shape("PLANTERN", -3, 57, 1); Shape("SQUASH", -3, 56, 1); Shape("COFFEE_BEAN", -3, 81, 1);
        Shape("SUNFLOWER", -3, 51, 1); Shape("IMITATER", -3, 51, 1);
    }

    [Fact]
    public void ZombieLiveShadow_22Present_4Excluded_OffsetsAndScales()
    {
        Assert.Equal(22, C.Zombies.Count(z => z.LiveShadowGeometry != null));
        Assert.Equal(NoZombieShadow.OrderBy(x => x), C.Zombies.Where(z => z.LiveShadowGeometry == null).Select(z => z.Id).OrderBy(x => x));
        void Shape(string id, float x, float y, float s)
        {
            var g = C.FindZombie(id)!.LiveShadowGeometry!;
            Assert.Equal(x, g.OffsetX); Assert.Equal(y, g.OffsetY); Assert.Equal(s, g.ScaleX); Assert.Equal(s, g.ScaleY);
        }
        Shape("ZOMBIE", 23, 92, 1); Shape("POLE_VAULTING_ZOMBIE", 30, 92, 1); Shape("NEWSPAPER_ZOMBIE", 29, 96, 1);
        Shape("FOOTBALL_ZOMBIE", 41, 92, 1); Shape("DANCING_ZOMBIE", 19, 92, 1f); Shape("BACKUP_DANCER", 19, 92, 1f); // r109 almanac preview 1.0
        Shape("SNORKEL_ZOMBIE", 35, 97, 1); Shape("ZOMBIE_BOBSLED_TEAM", 20, 103, 1); Shape("DOLPHIN_RIDER_ZOMBIE", 19, 103, 1);
        Shape("BALLOON_ZOMBIE", 23, 122, 1); Shape("DIGGER_ZOMBIE", 17, 97, 1); Shape("POGO_ZOMBIE", 23, 108, 1);
        Shape("ZOMBIE_YETI", 3, 92, 1); Shape("GARGANTUAR", 27, 91, 1.5f); Shape("IMP", 25, 99, 0.6f);
        foreach (var id in new[] { "FLAG_ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "DUCKY_TUBE_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "LADDER_ZOMBIE" })
            Shape(id, 23, 92, 1);
        Assert.All(C.Zombies, z => Assert.Equal(z.LiveShadowGeometry != null, z.LiveShadow));
    }

    [Fact]
    public void LiveStateOverrides_AreSeparateFromCacheFields()
    {
        var sun = C.FindPlant("SUN_SHROOM")!;
        Assert.Equal("anim_bigidle", sun.LiveAnim);
        Assert.Equal("anim_idle", sun.CacheAnim);
        Assert.Equal(0.15f, C.FindPlant("SUNFLOWER")!.CacheAnimTime);
        var kernel = C.FindPlant("KERNEL_PULT")!;
        Assert.Contains("Cornpult_butter", kernel.LiveHiddenTrackPrefixes);
        Assert.DoesNotContain("anim_waterline", kernel.LiveHiddenTrackPrefixes);
        var plantern = C.FindPlant("PLANTERN")!;
        Assert.Equal("LANTERN_SHINE", plantern.LiveParticle);
        Assert.Equal(40f, plantern.LiveParticleOffsetX); Assert.Equal(40f, plantern.LiveParticleOffsetY);
        foreach (var id in new[] { "LILY_PAD", "TANGLE_KELP", "SEA_SHROOM", "CATTAIL" }) Assert.True(C.FindPlant(id)!.Aquatic);
        Assert.True(C.FindPlant("COFFEE_BEAN")!.Flying);
        Assert.Equal(4, C.Plants.Count(p => p.Aquatic));
        Assert.Single(C.Plants.Where(p => p.Flying));

        var dancer = C.FindZombie("DANCING_ZOMBIE")!;
        var backup = C.FindZombie("BACKUP_DANCER")!;
        Assert.Equal("anim_moonwalk", dancer.CacheAnim); Assert.Equal("anim_walk", backup.CacheAnim);
        Assert.Equal("anim_armraise", dancer.LiveAnim); Assert.Equal("anim_armraise", backup.LiveAnim);
        var pogo = C.FindZombie("POGO_ZOMBIE")!;
        Assert.Equal("anim_pogo", pogo.LiveAnim); Assert.Equal(1f, pogo.LiveAnimTime); Assert.True(pogo.LiveAnimHold);
        var boss = C.FindZombie("BOSS")!;
        Assert.Equal("anim_head_idle", boss.LiveAnim);
        Assert.Single(boss.LiveLayers);
        Assert.Equal("Zombie_Boss_driver", boss.LiveLayers[0].Reanim);
        Assert.Equal("anim_idle", boss.LiveLayers[0].Anim);
        Assert.Equal("Boss_head2", boss.LiveLayers[0].AttachTrack);
        Assert.Equal(28f, boss.LiveLayers[0].OffsetX); Assert.Equal(-84f, boss.LiveLayers[0].OffsetY);
        Assert.Equal(1.2f, boss.LiveLayers[0].ScaleX); Assert.Equal(1.2f, boss.LiveLayers[0].ScaleY);
        Assert.Equal(new[] { "boss_body1", "boss_neck", "boss_head2" }, boss.CacheOccluderHiddenTracks);
        var balloon = C.FindZombie("BALLOON_ZOMBIE")!;
        Assert.Single(balloon.LiveLayers);
        Assert.Equal("propeller", balloon.LiveLayers[0].Track); Assert.Equal("hat", balloon.LiveLayers[0].AttachTrack);
    }

    [Fact]
    public void ScreenDoor_KeepsDoorAndDoorArmsVisibleInCacheAndLive()
    {
        var door = C.FindZombie("SCREEN_DOOR_ZOMBIE")!;
        foreach (var list in new[] { door.HiddenTracks, door.CacheHiddenTracks })
        {
            Assert.DoesNotContain("anim_screendoor", list);
            Assert.DoesNotContain("Zombie_outerarm_screendoor", list);
            Assert.DoesNotContain("Zombie_innerarm_screendoor", list);
            Assert.DoesNotContain("Zombie_innerarm_screendoor_hand", list);
            foreach (var hide in new[] { "anim_cone", "anim_bucket", "Zombie_flaghand", "Zombie_duckytube", "anim_tongue", "Zombie_mustache", "Zombie_outerarm_hand", "Zombie_outerarm_upper", "Zombie_outerarm_lower", "anim_innerarm1", "anim_innerarm2", "anim_innerarm3" })
                Assert.Contains(hide, list);
        }
        Assert.Contains("anim_waterline", door.CacheHiddenTracks);
        Assert.DoesNotContain("anim_waterline", door.HiddenTracks);
        Assert.Contains("anim_screendoor", door.LiveShieldTrackPrefixes);
        Assert.Contains("Zombie_outerarm_screendoor", door.LiveOverShieldTrackPrefixes);
        // plain zombie keeps hiding the door layers
        var plain = C.FindZombie("ZOMBIE")!;
        Assert.Contains("anim_screendoor", plain.CacheHiddenTracks);
        Assert.Contains("anim_screendoor", plain.HiddenTracks);
    }

    [Fact]
    public void ShadowGeometry_KeepsUnscaledCelCentre()
    {
        // PvzpDrawImageCelCenterScaledF: top-left = param + cel/2 * (1-scale), cel 86x36.
        var (x, y) = ShadowGeometry.CenterScaledTopLeft(100f, 200f, 86f, 36f, 0.5f, 0.5f);
        Assert.Equal(121.5f, x, 4); Assert.Equal(209f, y, 4);
        var (x1, y1) = ShadowGeometry.CenterScaledTopLeft(-3f, 51f, 86f, 36f, 1f, 1f);
        Assert.Equal(-3f, x1, 4); Assert.Equal(51f, y1, 4);
        var (x2, y2) = ShadowGeometry.CenterScaledTopLeft(0f, 42f, 86f, 36f, 0.5f, 0.5f);
        Assert.Equal(21.5f, x2, 4); Assert.Equal(51f, y2, 4);
    }

    [Fact]
    public void R86_ShooterHeadsFlagLayerAndFitLimits_AreDataDriven()
    {
        var shooters = C.Plants.Where(p => p.ExtraAnims.Count > 0).OrderBy(p => p.SeedIndex).ToList();
        Assert.Equal(6, shooters.Count);
        Assert.Equal(9, shooters.Sum(p => p.ExtraAnims.Count));
        Assert.All(shooters, p =>
        {
            Assert.Equal(18f, p.LiveFps);
            Assert.Equal(p.ExtraAnims.OrderBy(x => x), p.LiveLayers.Select(l => l.Anim).OrderBy(x => x));
            Assert.All(p.LiveLayers, l => { Assert.True(l.Loop); Assert.True(l.FollowHostSpeed); Assert.NotEmpty(l.AttachTrack); });
        });
        Assert.Equal(new[] { 4, 4, 4, 124, 7, 4 }, shooters.Select(p => p.LiveLayers[0].BaseFrame));
        Assert.All(C.Plants.Where(p => p.ExtraAnims.Count == 0), p => { Assert.Equal(0f, p.LiveFps); Assert.Empty(p.LiveLayers); });
        var flag = C.FindZombie("FLAG_ZOMBIE")!;
        var fl = Assert.Single(flag.LiveLayers);
        Assert.Equal("Zombie_FlagPole", fl.Reanim); Assert.Equal("Zombie_flag", fl.Track);
        Assert.Equal("Zombie_flaghand", fl.AttachTrack); Assert.Equal(0, fl.BaseFrame);
        Assert.True(fl.Loop); Assert.Equal(1.25f, fl.Speed); Assert.False(fl.FollowHostSpeed);
        Assert.Equal(1f, C.FindPlant("SUN_SHROOM")!.LiveShadowGeometry!.ScaleX);
        Assert.Equal(519f, C.Layout.PlantDescriptionFitBottom);
        Assert.Equal(539f, C.Layout.ZombieDescriptionFitBottom);
    }

    [Fact]
    public void R108_LiveReanimPivotScale_AndBobsledBodyY_AreDataDriven()
    {
        // r108: Zombie::UpdateReanim (Zombie.cpp:5310-5365) places the body overlay at
        //   mPos + TranslateF + (mImageOffsetX + 15 + 30*(1-s), mImageOffsetY + mBodyY - 8 + 120*(1-s))
        // with scale s=mScaleZombie. The DrawShadow parameter uses the same ImageOffset/BodyY;
        // Bobsled Team's off-board mAltitude=-10 -> mBodyY=+10 also shifts its shadow.
        float BodyX(string id)
        {
            var z = C.FindZombie(id)!;
            return z.LiveDx + 15f + z.LiveImageOffsetX + 30f * (1f - z.LiveScale);
        }
        float BodyY(string id)
        {
            var z = C.FindZombie(id)!;
            return z.LiveDy + z.LiveImageOffsetY + z.LiveBodyY - 8f + 120f * (1f - z.LiveScale);
        }
        // Golden offsets relative to layout.ZombiePosition (559,175).
        Assert.Equal(15f, BodyX("ZOMBIE"), 3); Assert.Equal(-8f, BodyY("ZOMBIE"), 3);
        Assert.Equal(9f, BodyX("POLE_VAULTING_ZOMBIE"), 3); Assert.Equal(-19f, BodyY("POLE_VAULTING_ZOMBIE"), 3);
        Assert.Equal(5f, BodyX("FOOTBALL_ZOMBIE"), 3); Assert.Equal(-24f, BodyY("FOOTBALL_ZOMBIE"), 3);
        Assert.Equal(15f, BodyX("NEWSPAPER_ZOMBIE"), 3); Assert.Equal(-8f, BodyY("NEWSPAPER_ZOMBIE"), 3);
        // r109: user feedback that the Dancer/Backup Dancer almanac preview was too small. The
        // almanac preview is a product override to 1.0 (the r108 source-mScaleZombie 0.8 is gone):
        // body overlay returns to the plain mPos+(15,-8) = (574,167), shadow keeps its source
        // parameter centre mPos+(62,110) = (621,285) and now scales by 1.0 with it.
        Assert.Equal(15f, BodyX("DANCING_ZOMBIE"), 3); Assert.Equal(-8f, BodyY("DANCING_ZOMBIE"), 3);
        Assert.Equal(1f, C.FindZombie("DANCING_ZOMBIE")!.LiveScale);
        Assert.Equal(1f, C.FindZombie("BACKUP_DANCER")!.LiveScale);
        foreach (var id in new[] { "DANCING_ZOMBIE", "BACKUP_DANCER" })
        {
            var g = C.FindZombie(id)!.LiveShadowGeometry!;
            Assert.Equal((19f, 92f, 1f, 1f), (g.OffsetX, g.OffsetY, g.ScaleX, g.ScaleY));
        }
        Assert.Equal(53f, BodyX("ZOMBONI"), 3); Assert.Equal(-26f, BodyY("ZOMBONI"), 3);
        Assert.Equal(15f, BodyX("ZOMBIE_BOBSLED_TEAM"), 3); Assert.Equal(-10f, BodyY("ZOMBIE_BOBSLED_TEAM"), 3);
        Assert.Equal(10f, C.FindZombie("ZOMBIE_BOBSLED_TEAM")!.LiveBodyY);
        Assert.Equal(15f, BodyX("BALLOON_ZOMBIE"), 3); Assert.Equal(-11f, BodyY("BALLOON_ZOMBIE"), 3);
        Assert.Equal(15f, BodyX("POGO_ZOMBIE"), 3); Assert.Equal(8f, BodyY("POGO_ZOMBIE"), 3);
        Assert.Equal(15f, BodyX("ZOMBIE_YETI"), 3); Assert.Equal(-28f, BodyY("ZOMBIE_YETI"), 3);
        Assert.Equal(12f, BodyX("BUNGEE_ZOMBIE"), 3); Assert.Equal(-8f, BodyY("BUNGEE_ZOMBIE"), 3);
        Assert.Equal(-20f, BodyX("CATAPULT_ZOMBIE"), 3); Assert.Equal(-26f, BodyY("CATAPULT_ZOMBIE"), 3);
        Assert.Equal(15f, BodyX("GARGANTUAR"), 3); Assert.Equal(24f, BodyY("GARGANTUAR"), 3);
        Assert.Equal(15f, BodyX("IMP"), 3); Assert.Equal(-8f, BodyY("IMP"), 3);
        Assert.Equal(-525f, BodyX("BOSS"), 3); Assert.Equal(-183f, BodyY("BOSS"), 3);
        // Every non-special zombie keeps the plain (15,-8) pivot and scale 1.
        foreach (var z in C.Zombies.Where(z => z.Id is not ("POLE_VAULTING_ZOMBIE" or "FOOTBALL_ZOMBIE" or "ZOMBONI" or
                     "ZOMBIE_BOBSLED_TEAM" or "BALLOON_ZOMBIE" or "POGO_ZOMBIE" or "ZOMBIE_YETI" or
                     "BUNGEE_ZOMBIE" or "CATAPULT_ZOMBIE" or "GARGANTUAR" or "DANCING_ZOMBIE" or "BACKUP_DANCER")))
        {
            Assert.Equal(1f, z.LiveScale);
            Assert.Equal(0f, z.LiveImageOffsetX); Assert.Equal(0f, z.LiveImageOffsetY); Assert.Equal(0f, z.LiveBodyY);
        }
        // r108: Plant::UpdateReanim (Plant.cpp:2766-2779) body-only 0.8 scale + offsets for two plants.
        var potato = C.FindPlant("POTATO_MINE")!;
        Assert.Equal(0.8f, potato.LiveScaleX); Assert.Equal(0.8f, potato.LiveScaleY);
        Assert.Equal(12f, potato.LiveReanimOffsetX); Assert.Equal(12f, potato.LiveReanimOffsetY);
        var coffee = C.FindPlant("COFFEE_BEAN")!;
        Assert.Equal(0.8f, coffee.LiveScaleX); Assert.Equal(0.8f, coffee.LiveScaleY);
        Assert.Equal(12f, coffee.LiveReanimOffsetX); Assert.Equal(10f, coffee.LiveReanimOffsetY);
        Assert.All(C.Plants.Where(p => p.Id is not ("POTATO_MINE" or "COFFEE_BEAN")), p =>
        {
            Assert.Equal(1f, p.LiveScaleX); Assert.Equal(1f, p.LiveScaleY);
            Assert.Equal(0f, p.LiveReanimOffsetX); Assert.Equal(0f, p.LiveReanimOffsetY);
        });
        // Scaredy-shroom keeps the original placement (height -14 -> body y 140-14=126; shadow 569,181).
        var scaredy = C.FindPlant("SCAREDY_SHROOM")!;
        Assert.Equal(1f, scaredy.LiveScaleX); Assert.Equal(0f, scaredy.LiveReanimOffsetX);
        Assert.Equal(-14f, scaredy.DrawHeightOffsetY);
        Assert.Equal(140f + scaredy.LiveOffsetY + scaredy.DrawHeightOffsetY, 126f);
        Assert.Equal(-9f, scaredy.LiveShadowGeometry!.OffsetX); Assert.Equal(55f, scaredy.LiveShadowGeometry.OffsetY);
    }

    [Fact]
    public void R91_ZhHansDescriptionMetrics_AreDataDriven()
    {
        // r91: zh-Hans CN V2 descriptions draw on cn12 with the CN almanac pitch/wrap/metrics;
        // EN keeps the r86 258 px box and BrianneTod12 line height (17 px).
        Assert.Equal(15f, C.Layout.ZhHansDescriptionLineHeight);
        Assert.Equal(273f, C.Layout.ZhHansDescriptionWrapWidth);
        Assert.Equal(260f, C.Layout.ZhHansDescriptionMaxLineWidth);
        Assert.Equal(519f, C.Layout.PlantDescriptionFitBottom);
        Assert.Equal(539f, C.Layout.ZombieDescriptionFitBottom);
        var keys = C.Plants.Select(p => p.DescriptionKey).Concat(C.Zombies.Select(z => z.DescriptionKey)).ToList();
        Assert.Equal(75, keys.Count);
        Assert.Equal(75, keys.Distinct().Count());
    }
    [Fact]
    public void R139_TallNutCardArt_UsesSquareCacheOrigin38AndReducedScale()
    {
        Assert.True(CardCatalog.Default.TryGet("TALL_NUT", out var tall));
        Assert.True(tall.HasActorArtOverride);
        Assert.Equal(0.6f, tall.ActorArtScaleX, 4);
        Assert.Equal(0.6f, tall.ActorArtScaleY, 4);
        Assert.Equal(7f, tall.ActorArtOffsetX, 3);
        Assert.Equal(8.6f, tall.ActorArtOffsetY, 3);
        Assert.Equal(38f, tall.ActorArtCacheOriginY, 3);
        // The original 120x160 cached frame geometry becomes the equivalent 36x36 rect inside
        // the 50x70 packet: left=5+7-20*.5*.6=6, top=9+8.6-20*.5*.6=11.6.
        var left = SeedPacketLayout.PlantOffsetX + tall.ArtOffsetX + tall.ActorArtOffsetX -
                   SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * tall.ActorArtScaleX;
        var top = SeedPacketLayout.PlantOffsetY + tall.ArtOffsetY + tall.ActorArtOffsetY -
                  SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * tall.ActorArtScaleY;
        Assert.Equal(6f, left, 2);
        Assert.Equal(11.6f, top, 2);
        Assert.Equal(36f, SeedPacketLayout.PlantFrameScreenWidth * tall.ActorArtScaleX, 2);
    }
}
