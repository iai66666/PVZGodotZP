using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>schema v3 / LevelScene 数据门禁：1-1 相机、街道预览、铺草、可选选卡与 READY。</summary>
public class LevelV3Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static LevelDefinition Level11 => Data.GetLevel(1).Definition;

    [Fact]
    public void Embedded11_IsV3WithIntroLawnAndOptionalFlows()
    {
        var level = Level11;
        Assert.Equal(3, level.SchemaVersion);
        Assert.NotNull(level.Background);
        Assert.Equal("background1unsodded.jpg", level.Background!.Texture);
        Assert.Equal(-220, level.Background.OffsetX);
        Assert.NotNull(level.Intro);
        Assert.NotNull(level.Intro!.StreetZombies);
        Assert.NotNull(level.Intro.Music);
        Assert.NotNull(level.Lawn);
        // 1-1 不再写死 chooser.enabled=false；是否选卡由 SeedChooserPolicy 从存档派生。
        Assert.Null(level.Chooser);
        Assert.NotNull(level.ReadySetPlant);

        // Design override: user requires READY SET PLANT for 1-1 even though source disables it.
        Assert.True(level.ReadySetPlant!.Enabled);
        Assert.Equal("chooseyourseeds", level.Intro.Music!.Track);
        Assert.True(level.Intro.Music.FromStart);
        Assert.Equal(3.598844, level.Intro.Music.LoopOffsetSeconds, 6);
        Assert.Equal("hugewave.ogg", level.Intro.HugeWaveSound);
        Assert.Equal("siren.ogg", level.Intro.SirenSound);
        Assert.Equal("locked", level.SeedBank.Mode);
        Assert.Equal(new[] { "PEASHOOTER" }, level.SeedBank.Seeds);
        Assert.Equal(150, level.StartingSun);
        Assert.Equal(8550, level.Intro.DurationTicks);
    }

    [Fact]
    public void Intro11_StreetPreviewIsFivePlainZombiesOnA5x5Grid()
    {
        var data = Data;
        var level = data.GetLevel(1).Definition;
        var street = level.Intro!.StreetZombies!;
        Assert.Equal("Z_01", street.Type);
        Assert.Null(street.Count);
        var preview = StreetPreviewInterpreter.Interpret(
            street, LevelInterpreter.Interpret(level, data).Waves, data, 20261213);
        Assert.False(preview.IsDataOverride);
        Assert.Equal(5, preview.Count);
        Assert.Equal(5, street.GridColumns);
        Assert.Equal(5, street.GridRows);
        Assert.False(street.AiEnabled);
        Assert.True(street.RemoveWhenIntroEnds);
        Assert.Equal(830, street.OriginX);
        Assert.Equal(70, street.OriginY);
        Assert.Equal(56, street.StepX);
        Assert.Equal(90, street.StepY);
        Assert.Equal(30, street.OddColumnYOffset);
        Assert.Contains("Zombie_mustache", street.HideTracks);
        Assert.Contains("anim_tongue", street.HideTracks);
        Assert.Contains("anim_cone", street.HideTracks);
        Assert.Contains("anim_bucket", street.HideTracks);

        var slots = LevelSceneMath.CreateStreetZombieSlots(
            preview.Count, street.GridColumns, street.GridRows, street.OriginX, street.OriginY,
            street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
            new Mt19937(20261213));
        Assert.Equal(5, slots.Count);
        Assert.Equal(5, slots.Select(slot => (slot.Column, slot.Row)).Distinct().Count());
        foreach (var slot in slots)
        {
            Assert.InRange(slot.Column, 0, 4);
            Assert.InRange(slot.Row, 0, 4);
            Assert.InRange(slot.X, 830 + slot.Column * 56, 830 + slot.Column * 56 + 14);
            Assert.InRange(slot.Y,
                70 + slot.Row * 90 + (slot.Column % 2 == 1 ? 30 : 0),
                70 + slot.Row * 90 + (slot.Column % 2 == 1 ? 30 : 0) + 14);
        }

        var again = LevelSceneMath.CreateStreetZombieSlots(
            preview.Count, street.GridColumns, street.GridRows, street.OriginX, street.OriginY,
            street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
            new Mt19937(20261213));
        Assert.Equal(slots, again);
    }

    [Fact]
    public void CameraTrack_MatchesSourceDistancesAndEaseInOut()
    {
        var keyframes = Level11.Intro!.Camera.Keyframes;
        Assert.Equal("easeInOut", Level11.Intro.Camera.Easing);
        Assert.Equal(new[] { 0, 1500, 3500, 4500, 6000 }, keyframes.Select(frame => frame.Tick));
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, keyframes.Select(frame => frame.X));
        var track = new LevelSceneMath.CameraTrack(keyframes, Level11.Intro.Camera.Easing);

        Assert.Equal(-220f, track.Evaluate(0));
        Assert.Equal(-220f, track.Evaluate(1500));
        Assert.Equal(380f, track.Evaluate(3500));
        Assert.Equal(380f, track.Evaluate(4500));
        Assert.Equal(0f, track.Evaluate(6000));

        // EASE_IN_OUT midpoint of the 600 px right pan.
        Assert.Equal(80f, track.Evaluate(2500), 3);
        // EASE_IN_OUT midpoint of the 380 px left pan back to the battle camera.
        Assert.Equal(190f, track.Evaluate(5250), 3);

        // Average speeds: 600 px / 2000 tick right, 380 px / 1500 tick left.
        Assert.Equal(0.30f, track.AverageSpeed(1500, 3500), 4);
        Assert.Equal(-380f / 1500f, track.AverageSpeed(4500, 6000), 4);
        // Peak speed at the middle of an ease-in-out segment is 1.5x the average.
        Assert.Equal(0.45f, track.Speed(2500), 4);
        Assert.Equal(0f, track.Speed(1500));
        Assert.Equal(0f, track.Speed(4500));

        // Continuous value across segment joins (no teleport at the pan turnaround).
        Assert.InRange(Math.Abs(track.Evaluate(3499) - track.Evaluate(3500)), 0f, 0.02f);
        Assert.InRange(Math.Abs(track.Evaluate(4499) - track.Evaluate(4500)), 0f, 0.02f);
    }

    [Fact]
    public void Lawn11_KeepsUnsoddedRowsAndOnlyThePlayableRowIsSodded()
    {
        var lawn = Level11.Lawn!;
        Assert.Equal(new[] { 0, 1, 3, 4 }, lawn.UnsoddedRows);
        var sod = Assert.Single(lawn.SodRows);
        Assert.Equal(2, sod.Row);
        Assert.Equal("sod1row_masked.png", sod.Texture);
        Assert.Equal(19, sod.X);
        Assert.Equal(265, sod.Y);
        Assert.Equal(771, sod.Width);
        Assert.Equal(127, sod.Height);
        Assert.Equal(new[] { 2 }, Level11.Terrain.PlayableRows);
        Assert.Equal(6000, lawn.SodRoll!.StartTick);
        Assert.Equal(8000, lawn.SodRoll.EndTick);
        Assert.Equal("SodRoll", lawn.SodRoll.Reanim);
        Assert.Equal(0, lawn.SodRoll.Order);
        Assert.Equal("digger_zombie.ogg", lawn.SodRoll.Foley);
        var particle = Assert.Single(lawn.Particles);
        Assert.Equal("sod_roll", particle.Effect);
        Assert.Equal(35, particle.X);
        Assert.Equal(348, particle.Y);
        Assert.Equal("top", particle.Layer);
        Assert.Equal(1, particle.Order);

        Assert.Equal(0f, LevelSceneMath.SodRevealWidth(LevelSceneMath.SodProgress(0, 6000, 8000, 6000), 771));
        Assert.Equal(385.5f, LevelSceneMath.SodRevealWidth(LevelSceneMath.SodProgress(500, 6000, 8000, 7000), 771), 3);
        Assert.Equal(771f, LevelSceneMath.SodRevealWidth(LevelSceneMath.SodProgress(1000, 6000, 8000, 8000), 771));
    }

    [Fact]
    public void SodParticles_RenderAboveTheSodRoll()
    {
        var zRoll = LevelSceneMath.SodRenderZ("top", 0);
        var zParticle = LevelSceneMath.SodRenderZ("top", 1);
        Assert.True(zParticle > zRoll, "SOD particle order 1 must draw after SodRoll order 0");
        Assert.Equal(zRoll + 1, zParticle);
        Assert.True(LevelSceneMath.SodRenderZ("top", 0) > LevelSceneMath.SodRenderZ("lawn", 99));
    }

    [Fact]
    public void MowerAnchors_MatchSourceShadowAndIdleOffsets()
    {
        Assert.Equal((-7f, 47f), LevelSceneMath.MowerShadowAnchor(0f, 0f));
        Assert.Equal((-7f, 77f), LevelSceneMath.MowerShadowAnchor(0f, 30f, 0f));
        Assert.Equal((-7f, 17f), LevelSceneMath.MowerShadowAnchor(0f, 0f, 30f));
        Assert.Equal((6f, 19f), LevelSceneMath.MowerIdleDrawAnchor(0f, 0f));
        Assert.Equal(0.85f, LevelSceneMath.MowerIdleScale);
        Assert.Equal(303f, LevelSceneMath.MowerRowY(280));
        Assert.Equal(-80f, LevelSceneMath.MowerIntroX(8200, 8200));
        Assert.Equal(-21f, LevelSceneMath.MowerIntroX(8450, 8200));
        Assert.Equal(-21f, LevelSceneMath.MowerIntroX(9000, 8200));
    }

    [Fact]
    public void SunCollect_DoesNotSpawnPlus25OrParticles()
    {
        // User bug: collecting sun must not create +25 text or a particle burst.
        Assert.False(LevelSceneMath.SunCollect.SpawnsFloatingPlus25);
        Assert.False(LevelSceneMath.SunCollect.SpawnsParticles);
    }

    [Fact]
    public void V3_InvalidCameraKeyframes_AreRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        var intro = Assert.IsType<JsonObject>(level["intro"]);
        var camera = Assert.IsType<JsonObject>(intro["camera"]);
        camera["keyframes"] = new JsonArray(new JsonObject { ["tick"] = 100, ["x"] = 0 });
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path.Contains("intro.camera.keyframes", StringComparison.Ordinal));
    }

    [Fact]
    public void V3_ParticleOrderBelowSodRoll_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        var lawn = Assert.IsType<JsonObject>(level["lawn"]);
        var particles = Assert.IsType<JsonArray>(lawn["particles"]);
        var particle = Assert.IsType<JsonObject>(particles[0]);
        particle["order"] = 0;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path.Contains("lawn.particles", StringComparison.Ordinal));
    }

    [Fact]
    public void V3_PlayableRowWithoutSod_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        var lawn = Assert.IsType<JsonObject>(level["lawn"]);
        var sodRows = Assert.IsType<JsonArray>(lawn["sodRows"]);
        Assert.IsType<JsonObject>(sodRows[0])["row"] = 1;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path.Contains("lawn.sodRows", StringComparison.Ordinal) &&
            problem.Message.Contains("playable row 2", StringComparison.Ordinal));
    }

    [Fact]
    public void V3_ChooserPolicyOnLockedSeedBank_IsAccepted()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        Assert.IsType<JsonObject>(level["chooser"])["policy"] = "first-time";
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var catalog = LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path });
        var loaded = Assert.Single(catalog.Levels);
        Assert.Equal("first-time", loaded.Chooser!.Policy);
    }

    [Fact]
    public void V3_UnknownChooserPolicy_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        Assert.IsType<JsonObject>(level["chooser"])["policy"] = "first-run-guess";
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.chooser.policy" &&
            problem.Message.Contains("unknown chooser policy", StringComparison.Ordinal));
    }

    [Fact]
    public void V3_UnknownChooserFlowPoolPlant_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        Assert.IsType<JsonObject>(level["chooser"])["pool"] = new JsonArray("NOT_A_PLANT");
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var catalog = LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path });
        var loaded = Assert.Single(catalog.Levels);
        var data = Data;
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateReferences(loaded, "test",
            data.Plants.ToDictionary(plant => plant.Id),
            data.Zombies.ToDictionary(zombie => zombie.Id),
            data.Levels.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal),
            problems);

        Assert.Contains(problems, problem =>
            problem.Path == "$.chooser.pool[0]" &&
            problem.Message.Contains("NOT_A_PLANT", StringComparison.Ordinal));
    }

    [Fact]
    public void V3_DefaultLevel_Validates()
    {
        using var temp = new TempDirectory();
        var path = LevelJsonTestHelper.WriteFile(LevelJsonTestHelper.DefaultV3Level(), temp.Path);
        var catalog = LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path });
        var level = Assert.Single(catalog.Levels);
        Assert.Equal(3, level.SchemaVersion);
        Assert.NotNull(level.Intro);
        Assert.NotNull(level.Lawn);
    }
}
