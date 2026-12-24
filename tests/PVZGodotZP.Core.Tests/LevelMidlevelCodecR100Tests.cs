using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r100 / B: mid-level snapshot DTOs, serializer and validation now live in PVZGodotZP.Core.
/// These pure tests lock every frozen golden payload, the exact serialized bytes of old and
/// current payloads (captured before the extraction), and the validation rejection surface.
/// </summary>
public class LevelMidlevelCodecR100Tests
{
    [Fact]
    public void SnapshotTypes_AndCodec_LiveInThePureCoreAssembly()
    {
        var core = typeof(SimClock).Assembly;
        Assert.Same(core, typeof(LevelMidlevelSnapshot).Assembly);
        Assert.Same(core, typeof(LevelMidlevelCodec).Assembly);
        Assert.Same(core, typeof(LevelResumeAction).Assembly);
        Assert.Same(core, typeof(LevelDaveResumeBinding).Assembly);
        Assert.Same(core, typeof(LevelPhase).Assembly);
        Assert.Same(core, typeof(DaveAdviceBandStyle).Assembly);
        Assert.Equal("PVZGodotZP.Core", core.GetName().Name);
    }

    [Fact]
    public void Codec_ParsesEveryGoldenManifestCase_AndRoundTripsDeterministically()
    {
        var saves = Path.Combine(FindRepoRoot(), "tests", "fixtures", "saves");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(saves, "golden-manifest.json")));
        var cases = manifest.RootElement.GetProperty("cases");
        Assert.True(cases.GetArrayLength() >= 30);
        foreach (var c in cases.EnumerateArray())
        {
            var id = c.GetProperty("id").GetString()!;
            var fixture = c.GetProperty("fixture").GetString()!.Replace('/', Path.DirectorySeparatorChar);
            var payload = File.ReadAllText(Path.Combine(saves, fixture));
            Assert.True(LevelMidlevelCodec.TryParse(payload, out var snapshot, out var error), $"{id}: {error}");
            Assert.Equal(1, snapshot.Version);
            var serialized = LevelMidlevelCodec.Serialize(snapshot);
            Assert.True(LevelMidlevelCodec.TryParse(serialized, out var reparsed, out var reparseError), $"{id}: {reparseError}");
            Assert.Equal(serialized, LevelMidlevelCodec.Serialize(reparsed));
            Assert.True(LevelMidlevelCodec.Validate(reparsed, out var validateError), $"{id}: {validateError}");
        }
    }

    [Theory]
    [InlineData("payloads/1-1-battle-oldest-r14.json", 493, "c3d22c45893c83b776b5808bf9f96c1b35becf928cb4eb00a8f7c70ad7b2cf1e")]
    [InlineData("payloads/1-8-chooser-six-r99-head.json", 575, "50fdcb794bbb3d048661c3ce024d479677c1deef33e8db47ed75e60b4d3eabbf")]
    [InlineData("payloads/2-5-whack-loot-r88.json", 3091, "5a7a7f3741b93d230f35771b53fd0e79cbc0c65a86253a72a3eecc0ebd735369")]
    [InlineData("payloads/1-1-reward-close-r85.json", 1717, "099d35fff20591fa4808e04b1c0fd50ba2c21441638d4574f7fd64fc1a472d09")]
    public void Serialization_MatchesBytesCapturedBeforeTheCoreExtraction(string fixture, int expectedChars, string expectedSha256)
    {
        // Expected length/SHA-256 were captured from the pre-r100 Godot-assembly implementation.
        // Any property rename, default change or declaration-order change breaks these hashes.
        var payload = File.ReadAllText(Path.Combine(FindRepoRoot(), "tests", "fixtures", "saves", fixture.Replace('/', Path.DirectorySeparatorChar)));
        Assert.True(LevelMidlevelCodec.TryParse(payload, out var snapshot, out var error), error);
        var json = LevelMidlevelCodec.Serialize(snapshot);
        Assert.Equal(expectedChars, json.Length);
        Assert.Equal(expectedSha256, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant());
    }

    // r141 review6 F-08 -> r141-resume-regression: the transition tick now also performs the first
    // full Battle update (BattleTick=1 on that tick). The snapshot records this with an additive
    // optional bool: omitted (false) for legacy payloads / legacy restores, written true for new
    // captures. BattleStartGlobalTick is the single place that turns TargetTick/BattleTick back
    // into the global Tick at which Battle began.
    [Fact]
    public void TransitionTickContract_IsAdditiveOptional_AndBattleStartTickMatchesBothConventions()
    {
        var legacy = new LevelMidlevelSnapshot
        {
            LevelId = "2-1", TargetTick = 1193, TimelineTick = 11880, BattleTick = 3,
            Phase = nameof(LevelPhase.Battle),
        };
        Assert.False(legacy.BattleUpdateOnTransitionTick);
        var legacyJson = LevelMidlevelCodec.Serialize(legacy);
        Assert.DoesNotContain("BattleUpdateOnTransitionTick", legacyJson);
        Assert.True(LevelMidlevelCodec.TryParse(legacyJson, out var parsedLegacy, out var legacyErr), legacyErr);
        Assert.False(parsedLegacy.BattleUpdateOnTransitionTick);
        Assert.Equal(1190, LevelMidlevelCodec.BattleStartGlobalTick(parsedLegacy));

        var current = new LevelMidlevelSnapshot
        {
            LevelId = "2-1", TargetTick = 1193, TimelineTick = 11880, BattleTick = 3,
            Phase = nameof(LevelPhase.Battle), BattleUpdateOnTransitionTick = true,
        };
        var currentJson = LevelMidlevelCodec.Serialize(current);
        Assert.Contains("\"BattleUpdateOnTransitionTick\":true", currentJson);
        Assert.True(LevelMidlevelCodec.TryParse(currentJson, out var parsedCurrent, out var currentErr), currentErr);
        Assert.True(parsedCurrent.BattleUpdateOnTransitionTick);
        Assert.Equal(1191, LevelMidlevelCodec.BattleStartGlobalTick(parsedCurrent));

        // A snapshot captured on the transition tick itself (BattleTick=1) maps back to its own tick.
        var atTransition = new LevelMidlevelSnapshot
        {
            LevelId = "1-1", Phase = nameof(LevelPhase.Battle), TargetTick = 1110, BattleTick = 1,
            BattleUpdateOnTransitionTick = true,
        };
        Assert.Equal(1110, LevelMidlevelCodec.BattleStartGlobalTick(atTransition));
        // Before Battle (Intro/Chooser) BattleTick is 0 and no transition-tick offset applies.
        Assert.Equal(675, LevelMidlevelCodec.BattleStartGlobalTick(new LevelMidlevelSnapshot
        {
            LevelId = "2-1", Phase = nameof(LevelPhase.Chooser), TargetTick = 675, BattleTick = 0,
            BattleUpdateOnTransitionTick = true,
        }));
        Assert.Equal(20, LevelMidlevelCodec.BattleStartGlobalTick(new LevelMidlevelSnapshot
        {
            LevelId = "1-1", Phase = nameof(LevelPhase.Intro), TargetTick = 20, BattleTick = 0,
        }));
    }

    [Fact]
    public void R73_PlantsFirstTickOrder_AdditiveOptional_OldPayloadsDefaultLegacy_NewCaptureTrueRoundTrips()
    {
        var legacy = new LevelMidlevelSnapshot { LevelId = "1-1", TargetTick = 100 };
        Assert.False(legacy.PlantsFirstTickOrder);
        var legacyJson = LevelMidlevelCodec.Serialize(legacy);
        Assert.DoesNotContain("PlantsFirstTickOrder", legacyJson);
        Assert.True(LevelMidlevelCodec.TryParse(legacyJson, out var parsedLegacy, out var legacyErr), legacyErr);
        Assert.False(parsedLegacy.PlantsFirstTickOrder);
        Assert.Equal(legacyJson, LevelMidlevelCodec.Serialize(parsedLegacy));

        var current = new LevelMidlevelSnapshot { LevelId = "1-1", TargetTick = 100, PlantsFirstTickOrder = true };
        var currentJson = LevelMidlevelCodec.Serialize(current);
        Assert.Contains("\"PlantsFirstTickOrder\":true", currentJson);
        Assert.True(LevelMidlevelCodec.TryParse(currentJson, out var parsedCurrent, out var currentErr), currentErr);
        Assert.True(parsedCurrent.PlantsFirstTickOrder);
        Assert.Equal(currentJson, LevelMidlevelCodec.Serialize(parsedCurrent));
        Assert.True(LevelMidlevelCodec.Validate(parsedCurrent, out var validateErr), validateErr);

        // Every frozen golden payload predates R73: missing field -> false legacy insertion order,
        // and re-serialization still omits it (old behavior hashes/bytes remain untouched).
        var saves = Path.Combine(FindRepoRoot(), "tests", "fixtures", "saves");
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(saves, "golden-manifest.json")));
        var count = 0;
        foreach (var c in manifest.RootElement.GetProperty("cases").EnumerateArray())
        {
            var fixture = c.GetProperty("fixture").GetString()!.Replace('/', Path.DirectorySeparatorChar);
            var payload = File.ReadAllText(Path.Combine(saves, fixture));
            Assert.True(LevelMidlevelCodec.TryParse(payload, out var old, out var err), err);
            Assert.False(old.PlantsFirstTickOrder);
            Assert.DoesNotContain("PlantsFirstTickOrder", LevelMidlevelCodec.Serialize(old));
            count++;
        }
        Assert.True(count >= 30);
    }

    [Fact]
    public void Validate_RejectionsKeepTheirExactHistoricalMessages()
    {
        static LevelMidlevelSnapshot Minimal() => new() { LevelId = "1-1", TargetTick = 100 };
        Assert.True(LevelMidlevelCodec.Validate(Minimal(), out var okError), okError);

        var wrongVersion = Minimal(); wrongVersion.Version = 2;
        AssertRejected(wrongVersion, "unsupported resume version 2");

        var noLevel = Minimal(); noLevel.LevelId = " ";
        AssertRejected(noLevel, "resume has no level id");

        var negativeTick = Minimal(); negativeTick.TargetTick = -1;
        AssertRejected(negativeTick, "resume target tick -1 out of range");

        var outOfOrder = Minimal();
        outOfOrder.Actions.Add(new LevelResumeAction { AtTick = 5, Kind = "sun" });
        outOfOrder.Actions.Add(new LevelResumeAction { AtTick = 4, Kind = "sun" });
        AssertRejected(outOfOrder, "resume actions are not in chronological order");

        var unknownKind = Minimal();
        unknownKind.Actions.Add(new LevelResumeAction { AtTick = 0, Kind = "teleport" });
        AssertRejected(unknownKind, "unknown resume action 'teleport'");

        var nonFiniteHammer = Minimal();
        nonFiniteHammer.Actions.Add(new LevelResumeAction { AtTick = 1, Kind = "hammer", X = float.NaN });
        AssertRejected(nonFiniteHammer, "resume hammer action has a non-finite position", prefix: true);

        var duplicateChooser = Minimal();
        duplicateChooser.Phase = nameof(LevelPhase.Chooser);
        duplicateChooser.ChooserSelection.Add("PEASHOOTER");
        duplicateChooser.ChooserSelection.Add("peashooter");
        AssertRejected(duplicateChooser, "resume chooser selection has duplicate seed 'peashooter'");

        var chooserOutsideChooser = Minimal();
        chooserOutsideChooser.Phase = nameof(LevelPhase.Battle);
        chooserOutsideChooser.ChooserSelection.Add("PEASHOOTER");
        AssertRejected(chooserOutsideChooser, "resume chooser selection is only valid in Phase=Chooser (payload phase 'Battle')");

        var badDaveShift = Minimal();
        badDaveShift.Dave = new LevelDaveResumeBinding
        {
            ProfileAvailable = true, InitialVariantId = "v1", CapturedVariantId = "v1",
            InitialShiftTicks = 2499,
        };
        AssertRejected(badDaveShift, "resume Dave binding has invalid shift 2499");

        var badTimestamp = Minimal(); badTimestamp.FoleyCapturedUnixMsec = -1;
        AssertRejected(badTimestamp, "invalid foley capture timestamp -1");

        var nullRelease = Minimal(); nullRelease.FoleyReleases.Add(null!);
        AssertRejected(nullRelease, "resume has a null foley release record");
    }

    [Fact]
    public void TryParse_ReportsEmptyAndMalformedPayloadsWithoutThrowing()
    {
        Assert.False(LevelMidlevelCodec.TryParse("   ", out _, out var empty));
        Assert.Equal("empty resume payload", empty);
        Assert.False(LevelMidlevelCodec.TryParse("{", out _, out var malformed));
        Assert.StartsWith("resume payload parse failed:", malformed);
    }

    private static void AssertRejected(LevelMidlevelSnapshot snapshot, string expected, bool prefix = false)
    {
        Assert.False(LevelMidlevelCodec.Validate(snapshot, out var error));
        if (prefix) Assert.StartsWith(expected, error);
        else Assert.Equal(expected, error);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tests", "fixtures", "saves", "golden-manifest.json")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("tests/fixtures/saves/golden-manifest.json not found above " + AppContext.BaseDirectory);
    }
}
