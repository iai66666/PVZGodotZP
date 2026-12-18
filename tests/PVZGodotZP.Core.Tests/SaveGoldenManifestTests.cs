using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r99 save-replay golden contract. These pure tests validate the archived fixture manifest
/// without Godot: payload hashes, manifest metadata vs. payload, action summaries, level/phase/
/// legacy-era coverage and privacy. The actual replay (TryParse -> fresh LevelRuntime ->
/// ReplayMidlevelSnapshot -> phase/sun/plants/wave/cards/events/behavior-hash comparison) is the
/// headless Godot probe src/Dev/SaveGoldenProbe.cs (--golden-saves), because LevelRuntime
/// needs the Godot runtime.
/// </summary>
public class SaveGoldenManifestTests
{
    private static readonly string[] SnapshotTopLevelKeys =
    {
        "Version", "LevelId", "Seed", "TargetTick", "TimelineTick", "BattleTick", "Phase", "Sun",
        "PlantsPlaced", "WaveIndex", "SelectedCard", "SunCollectedCount", "CoinsCollected",
        "LevelCoinsCollected", "DiamondsCollected", "CoinDropMoneyCount", "CoinDropSunBurstCount",
        "DroppedFirstCoin", "WalletCoinsAtCapture", "Actions", "FoleyReleases", "FoleyPending",
        "FoleyLiveVoices", "FoleyCapturedUnixMsec", "Dave", "ChooserSelection",
    };

    private static readonly string[] ContextKeys =
    {
        "unlocks", "adventureFinished", "purchases", "level", "coins", "coinsEarnedTotal",
        "didntPurchasePacketUpgrade",
    };

    private sealed record Manifest(string Dir, string Raw, JsonObject Root, JsonArray Cases,
        JsonObject Contexts, JsonArray KnownIncompatible);

    private static Manifest Load()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "tests", "fixtures", "saves");
            if (File.Exists(Path.Combine(candidate, "golden-manifest.json")))
            {
                var raw = File.ReadAllText(Path.Combine(candidate, "golden-manifest.json"));
                var root = JsonNode.Parse(raw) as JsonObject ?? throw new InvalidOperationException("manifest is not an object");
                return new Manifest(candidate, raw, root,
                    root["cases"] as JsonArray ?? throw new InvalidOperationException("cases missing"),
                    root["contexts"] as JsonObject ?? throw new InvalidOperationException("contexts missing"),
                    root["knownIncompatible"] as JsonArray ?? throw new InvalidOperationException("knownIncompatible missing"));
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("tests/fixtures/saves/golden-manifest.json not found above " + AppContext.BaseDirectory);
    }

    private static string S(JsonNode? node) => node?.GetValue<string>() ?? throw new InvalidOperationException("missing string");
    private static int I(JsonNode? node) => node?.GetValue<int>() ?? throw new InvalidOperationException("missing int");
    private static bool B(JsonNode? node) => node?.GetValue<bool>() ?? throw new InvalidOperationException("missing bool");
    private static string Id(JsonNode c) => S(c["id"]);

    private static byte[] FixtureBytes(Manifest m, string relative)
    {
        var path = Path.Combine(m.Dir, relative.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), "missing fixture " + relative);
        return File.ReadAllBytes(path);
    }

    [Fact]
    public void Manifest_IsFrozenV1Contract_AndEveryPayloadStaysVersion1()
    {
        var m = Load();
        Assert.Equal(1, I(m.Root["schema"]));
        Assert.Equal(1, I(m.Root["contractVersion"]));
        Assert.Equal("save-replay-golden", S(m.Root["suite"]));
        var head = S(m.Root["baselineHead"]);
        Assert.Equal(40, head.Length);
        Assert.Matches("^[0-9a-f]{40}$", head);
        Assert.True(m.Cases.Count >= 30, "expected at least 30 golden cases, got " + m.Cases.Count);

        foreach (var node in m.Cases)
        {
            var c = node as JsonObject ?? throw new InvalidOperationException("case is not an object");
            var bytes = FixtureBytes(m, S(c["fixture"]));
            using var doc = JsonDocument.Parse(bytes);
            Assert.Equal(1, doc.RootElement.GetProperty("Version").GetInt32());
            Assert.False(string.IsNullOrWhiteSpace(S(c["title"])), "empty title on " + Id(c));
        }
    }

    [Fact]
    public void EveryCase_FixtureHash_Metadata_Context_AndActionsSummary_MatchThePayload()
    {
        var m = Load();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var seenBehavior = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in m.Cases)
        {
            var c = node as JsonObject ?? throw new InvalidOperationException("case is not an object");
            var id = Id(c);
            Assert.True(seenIds.Add(id), "duplicate case id " + id);

            var fixture = S(c["fixture"]);
            Assert.StartsWith("payloads/", fixture);
            var bytes = FixtureBytes(m, fixture);
            var sha = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            Assert.Equal(S(c["payloadSha256"]), sha);
            Assert.Equal(I(c["payloadBytes"]), bytes.Length);
            Assert.True(m.Contexts.ContainsKey(S(c["context"])), "unknown context " + S(c["context"]) + " in " + id);

            using var doc = JsonDocument.Parse(bytes);
            var p = doc.RootElement;
            Assert.Equal(S(c["levelId"]), p.GetProperty("LevelId").GetString());
            Assert.Equal(S(c["phase"]), p.GetProperty("Phase").GetString());
            Assert.Equal((uint)I(c["seed"]), p.GetProperty("Seed").GetUInt32());
            Assert.Equal(I(c["targetTick"]), p.GetProperty("TargetTick").GetInt32());
            Assert.Equal(I(c["timelineTick"]), p.GetProperty("TimelineTick").GetInt32());
            Assert.Equal(I(c["battleTick"]), p.GetProperty("BattleTick").GetInt32());

            // Actions summary must be derived from the payload, not author-maintained hand-waving.
            var actions = p.TryGetProperty("Actions", out var actionsElement) && actionsElement.ValueKind == JsonValueKind.Array
                ? actionsElement.EnumerateArray().ToList()
                : new List<JsonElement>();
            var summary = c["actions"] as JsonObject ?? throw new InvalidOperationException("actions summary missing on " + id);
            Assert.Equal(actions.Count, I(summary["count"]));
            var counted = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var action in actions)
            {
                var kind = action.GetProperty("Kind").GetString()!;
                counted[kind] = counted.GetValueOrDefault(kind) + 1;
            }
            var byKind = summary["byKind"] as JsonObject ?? throw new InvalidOperationException("byKind missing on " + id);
            Assert.Equal(counted.Count, byKind.Count);
            foreach (var pair in counted)
            {
                Assert.True(byKind.ContainsKey(pair.Key), "byKind missing " + pair.Key + " on " + id);
                Assert.Equal(pair.Value, I(byKind[pair.Key]));
            }
            if (actions.Count == 0)
            {
                Assert.Null(summary["firstTick"]);
                Assert.Null(summary["lastTick"]);
            }
            else
            {
                Assert.Equal(actions[0].GetProperty("AtTick").GetInt32(), I(summary["firstTick"]));
                Assert.Equal(actions[^1].GetProperty("AtTick").GetInt32(), I(summary["lastTick"]));
            }

            // Expected block: the frozen basic summary must agree with payload/manifest fields.
            var expected = c["expected"] as JsonObject ?? throw new InvalidOperationException("expected missing on " + id);
            Assert.Equal(S(c["phase"]), S(expected["phase"]));
            Assert.Equal(I(c["targetTick"]), I(expected["tick"]));
            Assert.Equal(I(c["timelineTick"]), I(expected["timelineTick"]));
            Assert.Equal(I(c["battleTick"]), I(expected["battleTick"]));
            Assert.Equal(p.GetProperty("Sun").GetInt32(), I(expected["sun"]));
            Assert.Equal(p.GetProperty("PlantsPlaced").GetInt32(), I(expected["plantsPlaced"]));
            Assert.Equal(p.GetProperty("WaveIndex").GetInt32(), I(expected["waveIndex"]));
            Assert.True(I(expected["waveCount"]) > 0);
            Assert.Matches("^[0-9A-F]{16}$", S(expected["rngStateHash"]));
            Assert.Matches("^[0-9a-f]{64}$", S(expected["plantDigest"]));
            Assert.Matches("^[0-9a-f]{64}$", S(expected["cardDigest"]));
            Assert.Matches("^[0-9a-f]{64}$", S(expected["eventDigest"]));
            Assert.Matches("^[0-9a-f]{64}$", S(expected["stateDigest"]));
            var behavior = S(expected["behaviorHash"]);
            Assert.Matches("^[0-9a-f]{64}$", behavior);
            Assert.True(seenBehavior.Add(behavior), "duplicate behaviorHash " + id);
            Assert.True(I(expected["eventCount"]) >= 0);
            Assert.True(I(expected["plantCount"]) >= 0);
        }
    }

    [Fact]
    public void Coverage_All20Levels_BothPhases_LegacyEras_AndHeadBaselines()
    {
        var m = Load();
        var expectedLevels = Enumerable.Range(1, 10)
            .SelectMany(n => new[] { "1-" + n, "2-" + n }).ToHashSet(StringComparer.Ordinal);
        var levels = m.Cases.Select(c => S(c!["levelId"])).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(expectedLevels, levels);
        var phases = m.Cases.Select(c => S(c!["phase"])).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("Battle", phases);
        Assert.Contains("Chooser", phases);

        var legacy = m.Cases.Where(c => S(c!["provenance"]!["origin"]) == "legacy").ToList();
        var head = m.Cases.Where(c => S(c!["provenance"]!["origin"]) == "head").ToList();
        Assert.True(legacy.Count >= 15, "legacy fixture count=" + legacy.Count);
        Assert.True(head.Count >= 8, "head baseline count=" + head.Count);
        var allCompat = legacy.SelectMany(c => (c!["compat"] as JsonArray ?? new JsonArray()).Select(x => S(x))).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("no-foley-fields", allCompat);
        Assert.Contains("no-dave-binding", allCompat);
        Assert.Contains("no-chooser-selection", allCompat);
        Assert.Contains("no-coin-counters", allCompat);

        var ids = m.Cases.Select(Id).ToHashSet(StringComparer.Ordinal);
        foreach (var required in new[]
                 {
                     "1-1-battle-oldest-r14", "1-1-card-actions-r14", "1-1-reward-landed-r85", "1-1-reward-close-r85",
                     "1-5-shovel-tutorial-r69", "2-1-dave-battle-r69", "2-1-chooser-legacy-r85",
                     "2-1-chooser-six-r99-head", "2-5-whack-hammer-r88", "2-5-whack-loot-r88",
                     "2-6-dave-wallet-r70", "2-7-real-profile-r85", "2-10-battle-r99-head",
                 })
            Assert.Contains(required, ids);

        // A chooser-phase six-card save and non-default seeds (guards against a hardcoded runtime seed).
        var chooserSix = m.Cases.Single(c => Id(c!) == "2-1-chooser-six-r99-head");
        Assert.Equal("Chooser", S(chooserSix!["phase"]));
        Assert.Equal(6, chooserSix!["expected"]!["restoredChooserSelection"]!.AsArray().Count);
        Assert.True(m.Cases.Count(c => c!["seed"]!.GetValue<uint>() != 20261213u) >= 2,
            "need at least 2 non-default-seed captures so a hardcoded runtime seed cannot pass");
    }

    [Fact]
    public void Expected_FreezesReward_Dave_Chooser_Hammer_EventSignals()
    {
        var m = Load();
        var reward = m.Cases.Where(c => B(c!["expected"]!["awardActive"])).ToList();
        Assert.NotEmpty(reward);
        Assert.All(reward, c =>
        {
            Assert.True(B(c["expected"]!["awardLanded"]));
            Assert.Equal("seed", S(c["expected"]!["awardKind"]));
            Assert.False(string.IsNullOrEmpty(S(c["expected"]!["awardSeedId"])));
        });
        Assert.Contains(reward, c => Id(c!) == "1-1-reward-landed-r85");

        Assert.True(m.Cases.Count(c => !string.IsNullOrEmpty(S(c!["expected"]!["daveVariantId"]))) >= 10);
        Assert.Contains(m.Cases, c => Id(c!) == "2-1-dave-battle-r69" && S(c!["expected"]!["daveVariantId"]) == "first-201");
        Assert.Contains(m.Cases, c => Id(c!) == "2-6-dave-wallet-r70" && I(c!["expected"]!["walletCoins"]) == 525);
        Assert.Contains(m.Cases, c => Id(c!) == "2-5-whack-loot-r88" && I(c!["expected"]!["eventCount"]) >= 60);
        Assert.Contains(m.Cases, c => Id(c!) == "2-5-whack-loot-r88" && I(c!["actions"]!["byKind"]!["hammer"]) == 22);
        Assert.Contains(m.Cases, c => Id(c!) == "2-7-real-profile-r85" && I(c!["expected"]!["plantCount"]) == 2);
        Assert.True(m.Cases.Max(c => I(c!["expected"]!["eventCount"])) >= 400, "reward event journal missing");
        Assert.Contains(m.Cases, c => Id(c!) == "1-5-shovel-tutorial-r69" && I(c!["actions"]!["byKind"]!["shovel"]) == 3 &&
                                      I(c!["actions"]!["byKind"]!["dig"]) == 3);
    }

    [Fact]
    public void KnownIncompatible_PreR69WhackLoot_IsPinnedAsRejected_NotMixedIntoGate()
    {
        var m = Load();
        Assert.NotEmpty(m.KnownIncompatible);
        var caseIds = m.Cases.Select(Id).ToHashSet(StringComparer.Ordinal);
        foreach (var node in m.KnownIncompatible)
        {
            var k = node as JsonObject ?? throw new InvalidOperationException("knownIncompatible item is not an object");
            var id = S(k["id"]);
            Assert.DoesNotContain(id, caseIds);
            var bytes = FixtureBytes(m, S(k["fixture"]));
            Assert.Equal(S(k["payloadSha256"]), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
            Assert.True(m.Contexts.ContainsKey(S(k["context"])));
            Assert.Contains("hammer", S(k["reason"]));
            using var doc = JsonDocument.Parse(bytes);
            Assert.Equal(1, doc.RootElement.GetProperty("Version").GetInt32());
        }
        Assert.Contains(m.KnownIncompatible, k => Id(k!) == "2-5-whack-loot-r55");
    }

    [Fact]
    public void Fixtures_AreSanitized_AndContextsAndPayloadsHaveOnlyWhitelistedKeys()
    {
        var m = Load();
        Assert.DoesNotContain("C:\\\\Users", m.Raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("AppData", m.Raw, StringComparison.OrdinalIgnoreCase);
        foreach (var pair in m.Contexts)
        {
            var ctx = pair.Value as JsonObject ?? throw new InvalidOperationException("context not object");
            Assert.All(ctx.Select(p => p.Key), key => Assert.Contains(key, ContextKeys));
            Assert.DoesNotContain("name", ctx.Select(p => p.Key), StringComparer.OrdinalIgnoreCase);
        }
        foreach (var node in m.Cases)
        {
            var c = node as JsonObject ?? throw new InvalidOperationException("case not object");
            using var doc = JsonDocument.Parse(FixtureBytes(m, S(c["fixture"])));
            var keys = doc.RootElement.EnumerateObject().Select(p => p.Name).ToList();
            Assert.All(keys, key => Assert.Contains(key, SnapshotTopLevelKeys));
            Assert.DoesNotContain(keys, key => key.Equals("Name", StringComparison.OrdinalIgnoreCase) ||
                                                key.Equals("ProfileName", StringComparison.OrdinalIgnoreCase) ||
                                                key.Equals("Email", StringComparison.OrdinalIgnoreCase));
        }
    }
}
