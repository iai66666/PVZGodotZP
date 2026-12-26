using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M9 R136 focus:5-9 v3/finalNote, P40 MELON_PULT data and MELON80/26 splash rules.</summary>
public class W5M9R136Tests
{
    [Fact]
    public void Level59_V3_30Waves_NoIntro_Pool40_Melon_Only59Routed_FinalNoteReward_Next510Pending()
    {
        var data = GameDataLoader.LoadEmbedded(); var l = data.GetLevel(49).Definition;
        Assert.Equal("5-9", l.Id); Assert.Equal(49, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data));
        Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(l.Index, false, true).Length); Assert.Equal(40, l.SeedBank.Chooser!.Pool.Count); Assert.Equal("MELON_PULT", l.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "BUNGEE_ZOMBIE", "LADDER_ZOMBIE", "CATAPULT_ZOMBIE", "GARGANTUAR" }, l.AllowedZombies.ToArray()); Assert.DoesNotContain("IMP", l.AllowedZombies);
        Assert.Equal(30, l.Waves.Count); Assert.Equal(30, l.Waves.Points!.Budgets.Count); Assert.Equal(1800, l.Waves.FirstCountdown); Assert.Equal(1800, l.FirstCountdownReplay); Assert.Equal(1.0, l.Waves.Points.PointMultiplier); Assert.Equal(new[] { 9, 19, 29 }, l.Waves.Points.FlagWaves.ToArray());
        Assert.All(l.Waves.Points.Budgets, b => Assert.Null(b.IntroZombie)); Assert.Equal("grazetheroof", l.Music.Track);
        var r = l.Reward!; Assert.Equal("note", r.EffectiveKind); Assert.Equal("finalNote", r.NoteId); Assert.Equal("ZombieNoteSmall.png", r.EffectiveDropTexture); Assert.Equal("Zombiefinalnote.png", r.EffectiveNoteTextTexture); Assert.Empty(r.Seeds); Assert.Equal(0, r.Money); Assert.Equal("FOUND_NOTE", r.AwardTitleKey); Assert.Equal("5-10", l.NextLevel);
        Assert.Equal(3, data.GetLevel(50).Definition.SchemaVersion); // untouched metadata-only v3, cap=false
        Assert.True(data.GetLevel(50).Definition.Capabilities?.LevelScene == true); Assert.NotNull(data.GetLevel(50).Definition.Reward);
    }

    [Fact]
    public void MelonPult_Data_And_Melon80_Splash26_Max80x7_FlagsHitsShieldAndBody_LobbedMinZ()
    {
        var cat = ActorCatalog.LoadEmbedded(); var p = cat.Get("P_40"); Assert.Equal(ActorImplementationStatus.Implemented, p.Status); Assert.Equal(300, p.Health); Assert.Equal(80, p.Damage); Assert.Equal("Melonpult", p.Reanim!.Body); Assert.Equal("anim_shooting", p.Reanim.Shoot); Assert.Equal(38, p.Shoot!.FrameCount); Assert.Equal(35f, p.Shoot.Rate); Assert.Equal(36, p.Shoot.Counter); Assert.Equal(25f, p.Shoot.OriginX); Assert.Equal(-46f, p.Shoot.OriginY);
        Assert.Equal(10f, p.BodyRate!.InitialMinFps); Assert.Equal(15f, p.BodyRate.InitialMaxFps); Assert.Null(p.BodyRate.OverrideMinFps); Assert.Equal(5, Assert.Single(p.Blink!.Clips).Frames);
        var sc = p.FindComponent("shooter")!; Assert.Equal(300, sc.GetInt("launchRate", 0)); Assert.Equal(15, sc.GetInt("launchResetJitter", 0)); Assert.Equal(13, sc.GetInt("damageRangeFlags", 0)); Assert.True(sc.GetBool("holdShotAfterRelease", false));
        var def = cat.GetProjectile("MELON"); Assert.Equal(ProjectileMotionKind.Lobbed, def.Motion); Assert.Equal(ProjectileFamily.Melon, def.Family); Assert.Equal(80, def.Damage); Assert.Equal(26, def.SplashDamage); Assert.Equal(560, def.MaxSplashDamage); Assert.Equal(60, def.SplashRadiusX); Assert.Equal(-35, def.LobbedMinCollisionZ); Assert.Equal(80, def.LobbedGroundZ); Assert.Equal(120, def.LobbedRangeDivisorTicks); Assert.Equal(0.115f, def.LobbedAccelerationZ); Assert.Equal(-7, def.LobbedVelocityZBase); Assert.Equal("reanim/textures/reanim/Melonpult_melon.png", def.Image);
        var lob = new LobbedProjectile(1, def, 426f, 0f, 2, 2.3f, 80, 0f, false, DamageRangeFlags.Ground, 0f, 0f, 0.115f, 0f, 0f, TerrainKind.Roof, 5);
        Assert.Equal(DamageFlags.HitsShieldAndBody, lob.DamageFlagsOnHit(false)); Assert.Equal(DamageFlags.HitsShieldAndBody, lob.DamageFlagsOnHit(true)); // melon always splash-flagged, never fireball exempt
        Assert.Equal(26, FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 1)); Assert.Equal(26, FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 7)); Assert.Equal(26, FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 21));
        Assert.Equal(26, FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 22)); // 572>560 -> 44800/1716=26 per source integer formula
        Assert.Equal(19, FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 30)); Assert.True(FirePeaProjectile.ComputeSplashDamage(lob.Damage, lob.Definition.SplashDamage, lob.Definition.MaxSplashDamage, 99) >= 1);
        var cabbage = cat.GetProjectile("CABBAGE"); var clob = new LobbedProjectile(2, cabbage, 0, 0, 2, 0, 40, 0, false, DamageRangeFlags.Ground, 0, 0, 0.115f, 0, 0, TerrainKind.Roof, 5); Assert.Equal(DamageFlags.BypassShield, clob.DamageFlagsOnHit(false));
        Assert.Equal(15, cat.ProjectileDefinitions.Count); // R147 P2: + CATTAIL_SPIKE
    }
}
