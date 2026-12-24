using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r99 save-replay golden gate. Reads tests/fixtures/saves/golden-manifest.json, and for every
/// frozen payload: TryParseMidlevelSnapshot -> build a FRESH production LevelRuntime with the
/// manifest's archived profile inputs -> ReplayMidlevelSnapshot -> compare phase/tick/sun/
/// plants/waves/cards/Dave/award/event summary + the recorded behavior hash.
///
/// The fixtures are genuine historical payloads copied byte-for-byte from old work/ profiles and
/// probes (plus explicitly-labelled r99 HEAD captures for levels that had no historical sample).
/// This probe never reads or writes the real user profile store (UserProfileStore / user://).
///
/// Run headless:
///   godot --headless --path . -- --golden-saves
///   godot --headless --path . -- --scene=res://src/Dev/SaveGoldenProbe.tscn -- --golden-saves
/// Options: --golden-manifest=path --golden-only=id,id --golden-report=path
///          --golden-record=path (bootstrap NEW fixtures only; skips expected comparison)
/// </summary>
public partial class SaveGoldenProbe : Node
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed class GoldenManifest
    {
        public int Schema { get; set; }
        public int ContractVersion { get; set; }
        public string Suite { get; set; } = string.Empty;
        public string CreatedAt { get; set; } = string.Empty;
        public string BaselineHead { get; set; } = string.Empty;
        public Dictionary<string, GoldenContext> Contexts { get; set; } = new();
        public List<GoldenCase> Cases { get; set; } = new();
        public List<GoldenIncompatible> KnownIncompatible { get; set; } = new();
    }

    private sealed class GoldenContext
    {
        public List<string> Unlocks { get; set; } = new();
        public bool AdventureFinished { get; set; }
        public int Purchases { get; set; }
        public int Level { get; set; } = 1;
        public int Coins { get; set; }
        public int CoinsEarnedTotal { get; set; }
        public int DidntPurchasePacketUpgrade { get; set; }
    }

    private sealed class GoldenCase
    {
        public string Id { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string LevelId { get; set; } = string.Empty;
        public string Phase { get; set; } = string.Empty;
        public uint Seed { get; set; }
        public int TargetTick { get; set; }
        public int TimelineTick { get; set; }
        public int BattleTick { get; set; }
        public string Fixture { get; set; } = string.Empty;
        public string PayloadSha256 { get; set; } = string.Empty;
        public int PayloadBytes { get; set; }
        public string Context { get; set; } = string.Empty;
        public GoldenProvenance Provenance { get; set; } = new();
        public List<string> Compat { get; set; } = new();
        public GoldenActions Actions { get; set; } = new();
        public GoldenExpected Expected { get; set; } = new();
    }

    private sealed class GoldenProvenance
    {
        public string Origin { get; set; } = string.Empty;
        public string Era { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string SavedAt { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    private sealed class GoldenActions
    {
        public int Count { get; set; }
        public Dictionary<string, int> ByKind { get; set; } = new();
        public int? FirstTick { get; set; }
        public int? LastTick { get; set; }
    }

    private sealed class GoldenIncompatible
    {
        public string Id { get; set; } = string.Empty;
        public string Fixture { get; set; } = string.Empty;
        public string PayloadSha256 { get; set; } = string.Empty;
        public string Context { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }

    private sealed class GoldenExpected
    {
        public string Phase { get; set; } = string.Empty;
        public int Tick { get; set; }
        public int TimelineTick { get; set; }
        public int BattleTick { get; set; }
        public int Sun { get; set; }
        public int PlantsPlaced { get; set; }
        public int WaveIndex { get; set; }
        public int WaveCount { get; set; }
        public int SelectedCard { get; set; }
        public int SunCollectedCount { get; set; }
        public int CoinsCollected { get; set; }
        public int LevelCoinsCollected { get; set; }
        public int DiamondsCollected { get; set; }
        public int CoinDropMoneyCount { get; set; }
        public int CoinDropSunBurstCount { get; set; }
        public bool DroppedFirstCoin { get; set; }
        public int WalletCoins { get; set; }
        public List<string> ChooserSelected { get; set; } = new();
        public List<string> RestoredChooserSelection { get; set; } = new();
        public bool ChooserConfirmed { get; set; }
        public int ChooserRequiredCount { get; set; }
        public bool AwardActive { get; set; }
        public bool AwardLanded { get; set; }
        public bool AwardCollecting { get; set; }
        public string AwardKind { get; set; } = string.Empty;
        public string AwardSeedId { get; set; } = string.Empty;
        public string DaveVariantId { get; set; } = string.Empty;
        public string DaveEvent { get; set; } = string.Empty;
        public int DaveTutorialState { get; set; }
        public int PlantCount { get; set; }
        public string PlantDigest { get; set; } = string.Empty;
        public string CardDigest { get; set; } = string.Empty;
        public int EventCount { get; set; }
        public string EventDigest { get; set; } = string.Empty;
        public string RngStateHash { get; set; } = string.Empty;
        public string StateDigest { get; set; } = string.Empty;
        public string BehaviorHash { get; set; } = string.Empty;
    }

    private sealed class Rig
    {
        public required LevelRuntime Runtime;
        public required ActorSceneBridge Bridge;
        public required LevelAudioBridge Audio;
        public required Node2D Layer;
    }

    private static readonly JsonSerializerOptions ManifestReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions ManifestWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    private static readonly JsonSerializerOptions CompactWriteOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private string _manifestPath = string.Empty;
    private string _manifestDir = string.Empty;
    private string? _reportPath;
    private string? _recordPath;
    private HashSet<string>? _only;
    private int _pass;
    private int _fail;
    private readonly List<string> _failures = new();

    private static string N(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string N(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string B(bool value) => value ? "1" : "0";
    private static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string Sha256Hex(string text) => Sha256Hex(Encoding.UTF8.GetBytes(text));
    private static string Esc(string? value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("|", "\\|").Replace("\r", "\\r").Replace("\n", "\\n");

    private static string Abs(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), path));

    private static string ReadAllText(string path) => File.ReadAllText(path).Trim();

    public override void _Ready()
    {
        _manifestPath = ProjectSettings.GlobalizePath("res://tests/fixtures/saves/golden-manifest.json");
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--golden-manifest=", StringComparison.Ordinal))
                _manifestPath = Abs(raw["--golden-manifest=".Length..]);
            else if (raw.StartsWith("--golden-only=", StringComparison.Ordinal))
                _only = new HashSet<string>(raw["--golden-only=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);
            else if (raw.StartsWith("--golden-report=", StringComparison.Ordinal))
                _reportPath = Abs(raw["--golden-report=".Length..]);
            else if (raw.StartsWith("--golden-record=", StringComparison.Ordinal))
                _recordPath = Abs(raw["--golden-record=".Length..]);
        }
        var exit = 0;
        try
        {
            _manifestDir = Path.GetDirectoryName(_manifestPath) ?? Directory.GetCurrentDirectory();
            GD.Print($"GOLDEN SAVE begin manifest={_manifestPath}");
            RunManifest();
            exit = _fail == 0 && _pass > 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            GD.PrintErr("GOLDEN SAVE EXCEPTION " + ex);
            exit = 2;
        }
        GD.Print($"GOLDEN SAVE SUMMARY pass={_pass} fail={_fail}");
        GetTree().Quit(exit);
    }

    private void Fail(string id, string field, string expected, string actual)
    {
        _fail++;
        var line = $"GOLDEN SAVE FAIL id={id} field={field} expected={expected} actual={actual}";
        _failures.Add(line);
        GD.PrintErr(line);
    }

    private void RunManifest()
    {
        var manifest = JsonSerializer.Deserialize<GoldenManifest>(File.ReadAllText(_manifestPath), ManifestReadOptions)
            ?? throw new InvalidOperationException("manifest is null");
        manifest.Contexts ??= new();
        manifest.Cases ??= new();
        manifest.KnownIncompatible ??= new();
        if (manifest.Schema != 1 || manifest.ContractVersion != 1)
            throw new InvalidOperationException($"unexpected manifest schema={manifest.Schema} contract={manifest.ContractVersion}");
        if (manifest.Suite != "save-replay-golden")
            throw new InvalidOperationException("unexpected manifest suite " + manifest.Suite);
        GD.Print($"GOLDEN SAVE manifest schema={manifest.Schema} contract={manifest.ContractVersion} head={manifest.BaselineHead} cases={manifest.Cases.Count} incompatible={manifest.KnownIncompatible.Count}");
        var data = GameDataLoader.LoadEmbedded();
        var assets = new LevelAssets();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var actuals = new Dictionary<string, GoldenExpected>(StringComparer.Ordinal);
        var reports = new List<object>();
        foreach (var c in manifest.Cases)
        {
            if (!seen.Add(c.Id)) { Fail(c.Id, "id", "unique", "duplicate"); continue; }
            if (_only != null && !_only.Contains(c.Id)) continue;
            try
            {
                if (_recordPath != null)
                {
                    var actual = ReplayCase(c, manifest, data, assets, out var fixtureError, compareExpected: false);
                    if (actual == null) { Fail(c.Id, "record", "replay ok", fixtureError); continue; }
                    actuals[c.Id] = actual;
                    _pass++;
                    GD.Print($"GOLDEN SAVE RECORD id={c.Id} level={c.LevelId} phase={actual.Phase} tick={actual.Tick} behavior={actual.BehaviorHash}");
                }
                else
                {
                    var actual = ReplayCase(c, manifest, data, assets, out var fixtureError, compareExpected: true);
                    if (actual == null) { Fail(c.Id, "replay", "ok", fixtureError); continue; }
                    _pass++;
                    GD.Print($"GOLDEN SAVE PASS id={c.Id} level={c.LevelId} phase={actual.Phase} tick={actual.Tick} sun={actual.Sun} plants={actual.PlantsPlaced} wave={actual.WaveIndex}/{actual.WaveCount} events={actual.EventCount} rng={actual.RngStateHash} behavior={actual.BehaviorHash}");
                    reports.Add(new { id = c.Id, ok = true, actual });
                }
            }
            catch (Exception ex)
            {
                Fail(c.Id, "exception", "none", ex.GetType().Name + ": " + ex.Message);
            }
        }
        if (_recordPath != null)
        {
            File.WriteAllText(_recordPath, JsonSerializer.Serialize(actuals, ManifestWriteOptions));
            GD.Print($"GOLDEN SAVE recorded={actuals.Count} path={_recordPath}");
        }
        if (_reportPath != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_reportPath) ?? ".");
            File.WriteAllText(_reportPath, JsonSerializer.Serialize(new
            {
                manifest = _manifestPath,
                pass = _pass,
                fail = _fail,
                failures = _failures,
                cases = reports,
            }, ManifestWriteOptions));
            GD.Print($"GOLDEN SAVE report={_reportPath}");
        }
        ReportKnownIncompatible(manifest, data, assets);
    }

    private void ReportKnownIncompatible(GoldenManifest manifest, GameData data, LevelAssets assets)
    {
        foreach (var k in manifest.KnownIncompatible)
        {
            if (_only != null && !_only.Contains(k.Id)) continue;
            var path = Path.Combine(_manifestDir, k.Fixture.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path)) { GD.PrintErr($"GOLDEN SAVE KNOWN-REJECT missing fixture id={k.Id} path={path}"); continue; }
            var bytes = File.ReadAllBytes(path);
            var sha = Sha256Hex(bytes);
            if (!string.Equals(sha, k.PayloadSha256, StringComparison.OrdinalIgnoreCase))
            {
                GD.PrintErr($"GOLDEN SAVE KNOWN-REJECT hash mismatch id={k.Id}");
                continue;
            }
            var payload = Encoding.UTF8.GetString(bytes).Trim();
            if (!LevelRuntime.TryParseMidlevelSnapshot(payload, out var snap, out var parseError))
            {
                GD.Print($"GOLDEN SAVE KNOWN-REJECT id={k.Id} parse=false error={Esc(parseError)}");
                continue;
            }
            var rig = BuildRig(manifest, k.Context, snap, data, assets, out var buildError);
            if (rig == null) { GD.Print($"GOLDEN SAVE KNOWN-REJECT id={k.Id} build=false error={Esc(buildError)}"); continue; }
            try
            {
                var ok = rig.Runtime.ReplayMidlevelSnapshot(snap, out var replayError);
                if (ok)
                    GD.Print($"GOLDEN SAVE KNOWN-REJECT id={k.Id} replay=true (now supported; promote this fixture to cases with a reviewed expected block)");
                else
                    GD.Print($"GOLDEN SAVE KNOWN-REJECT id={k.Id} rejected=true error={Esc(replayError)}");
            }
            finally
            {
                rig.Audio.ReleaseFoleyBank();
                rig.Layer.QueueFree();
            }
        }
    }

    private Rig? BuildRig(GoldenManifest manifest, string contextId, LevelMidlevelSnapshot snap,
        GameData data, LevelAssets assets, out string error)
    {
        error = string.Empty;
        if (!manifest.Contexts.TryGetValue(contextId, out var ctx))
        {
            error = "unknown context " + contextId;
            return null;
        }
        var level = data.Levels.FirstOrDefault(l => string.Equals(l.Id, snap.LevelId, StringComparison.Ordinal));
        if (level == null) { error = "unknown level " + snap.LevelId; return null; }
        var def = level.Definition;
        var plan = LevelInterpreter.Interpret(level, data);
        var layer = new Node2D { Name = "GoldenSave_" + snap.LevelId.Replace('-', '_') + "_" + snap.Seed };
        AddChild(layer);
        // R71: preserve the frozen r99 golden digests (recorded before source plant-first tick order).
        var bridge = new ActorSceneBridge(assets) { PreserveLegacyInsertionTickOrder = true };
        var audio = new LevelAudioBridge(this);
        try
        {
            var profile = new SeedChooserProfile
            {
                Unlocks = (ctx.Unlocks ?? new()).ToArray(),
                AdventureFinished = ctx.AdventureFinished,
                Purchases = ctx.Purchases,
                Level = ctx.Level,
                Coins = ctx.Coins,
                DidntPurchasePacketUpgrade = ctx.DidntPurchasePacketUpgrade,
            };
            // The gate is hermetic: it deliberately does NOT read PVZ_CHOOSER_POLICY from the host.
            var policy = SeedChooserPolicy.ResolvePolicy(def.Chooser?.Policy, null, null);
            var rt = new LevelRuntime(data, def, plan, assets, audio, bridge, layer,
                seed: snap.Seed, playerName: "Golden", deferStartupAudio: true,
                chooserProfile: profile, chooserPolicy: policy,
                walletCoins: ctx.Coins, purchases: ctx.Purchases, coinsEarnedTotal: ctx.CoinsEarnedTotal,
                daveResume: snap.Dave);
            return new Rig { Runtime = rt, Bridge = bridge, Audio = audio, Layer = layer };
        }
        catch
        {
            audio.ReleaseFoleyBank();
            layer.QueueFree();
            throw;
        }
    }

    private GoldenExpected? ReplayCase(GoldenCase c, GoldenManifest manifest, GameData data, LevelAssets assets,
        out string error, bool compareExpected)
    {
        error = string.Empty;
        var path = Path.Combine(_manifestDir, c.Fixture.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path)) { error = "missing fixture " + path; return null; }
        var bytes = File.ReadAllBytes(path);
        var sha = Sha256Hex(bytes);
        if (!string.Equals(sha, c.PayloadSha256, StringComparison.OrdinalIgnoreCase))
        {
            error = $"payload sha256 mismatch manifest={c.PayloadSha256} file={sha}";
            return null;
        }
        if (bytes.Length != c.PayloadBytes)
        {
            error = $"payload size mismatch manifest={c.PayloadBytes} file={bytes.Length}";
            return null;
        }
        if (!LevelRuntime.TryParseMidlevelSnapshot(Encoding.UTF8.GetString(bytes), out var snap, out var parseError))
        {
            error = "TryParse failed: " + parseError;
            return null;
        }
        if (snap.LevelId != c.LevelId || snap.Phase != c.Phase || snap.Seed != c.Seed ||
            snap.TargetTick != c.TargetTick || snap.TimelineTick != c.TimelineTick || snap.BattleTick != c.BattleTick)
        {
            error = $"manifest/payload metadata mismatch manifest=({c.LevelId},{c.Phase},{c.Seed},{c.TargetTick},{c.TimelineTick},{c.BattleTick}) " +
                    $"payload=({snap.LevelId},{snap.Phase},{snap.Seed},{snap.TargetTick},{snap.TimelineTick},{snap.BattleTick})";
            return null;
        }
        var byKind = snap.Actions.GroupBy(a => a.Kind).OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        if (snap.Actions.Count != c.Actions.Count || byKind.Count != c.Actions.ByKind.Count ||
            byKind.Any(pair => !c.Actions.ByKind.TryGetValue(pair.Key, out var count) || count != pair.Value) ||
            (snap.Actions.Count > 0 && (snap.Actions[0].AtTick != c.Actions.FirstTick || snap.Actions[^1].AtTick != c.Actions.LastTick)))
        {
            error = "manifest/payload actions summary mismatch";
            return null;
        }
        var rig = BuildRig(manifest, c.Context, snap, data, assets, out var buildError);
        if (rig == null) { error = "build failed: " + buildError; return null; }
        try
        {
            var ok = rig.Runtime.ReplayMidlevelSnapshot(snap, out var replayError);
            if (!ok) { error = "ReplayMidlevelSnapshot failed: " + replayError; return null; }
            var actual = ComputeActual(rig.Runtime, snap, out var summaryError);
            if (actual == null) { error = "summary failed: " + summaryError; return null; }
            if (compareExpected) CompareExpected(c, actual, out var diff);
            return actual;
        }
        finally
        {
            rig.Audio.ReleaseFoleyBank();
            rig.Layer.QueueFree();
        }
    }

    private void CompareExpected(GoldenCase c, GoldenExpected actual, out string diff)
    {
        diff = string.Empty;
        foreach (var property in typeof(GoldenExpected).GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var expected = property.GetValue(c.Expected);
            var got = property.GetValue(actual);
            if (expected is IEnumerable<string> el && got is IEnumerable<string> gl)
            {
                if (!el.SequenceEqual(gl, StringComparer.Ordinal))
                    Fail(c.Id, property.Name, string.Join(",", el), string.Join(",", gl));
                continue;
            }
            if (!Equals(expected, got))
                Fail(c.Id, property.Name, expected?.ToString() ?? "<null>", got?.ToString() ?? "<null>");
        }
    }

    // ------------------------------------------------------------------ state snapshot / digests

    private static string Float(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static string Float(double value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static string ActorLine(ActorSnapshot s) => string.Join("|",
        s.Handle, Esc(s.ActorId), B(s.IsZombie), B(s.IsPlant), Float(s.X), Float(s.Y), s.Row, s.Health,
        B(s.IsAlive), B(s.HeadDropped), B(s.MowerSquashStarted), s.HelmetHealth, s.HelmetMaxHealth,
        s.ShieldHealth, s.ShieldMaxHealth, s.HelmetType, s.ShieldType, B(s.ExcludeFromWaveHealth),
        B(s.MindControlled), s.IceTrapTicks, s.Phase, Float(s.BodyLeft), Float(s.BodyWidth));

    private static string EventLine(ActorSceneEvent e) =>
        string.Join("|", e.Kind, e.ActorId, e.Value, Esc(e.Text));

    private static string SunLine(SunToken s) => string.Join("|",
        s.Id, Float(s.X), Float(s.Y), Float(s.TargetY), Float(s.VelocityY), s.Value, s.Age, B(s.Falling),
        B(s.Collected), Float(s.VelocityX), Float(s.Scale), B(s.FromPlant), B(s.Grounded), s.FadeTicks,
        B(s.FromCoinMotion), s.DrawOrder);

    private static string CardLine(int index, BattleCardState card) => string.Join("|",
        index, Esc(card.Slot.ToString(CultureInfo.InvariantCulture)), Esc(card.CardId), Esc(card.SeedId), card.SeedIndex,
        Esc(card.ActorId), card.Cost, card.RechargeTicks, card.CooldownTicks, B(card.ShowPrice),
        B(card.FromConveyor), Float(card.OffsetX), B(card.Active), B(card.Ready));

    private static string ProjectileLine(BattleProjectile p) => string.Join("|",
        p.Id, Esc(p.ProjectileId), Float(p.X), Float(p.Y), p.Row, Float(p.VelocityX), p.Damage,
        p.AgeTicks, B(p.Dead), Float(p.ShadowY), B(p.ShadowOnHighGround), (int)p.RangeFlags,
        p.Motion, p.ChillTicks, p.MaxAgeTicks);

    private GoldenExpected? ComputeActual(LevelRuntime rt, LevelMidlevelSnapshot original, out string error)
    {
        error = string.Empty;
        if (rt.TryCaptureMidlevelSnapshot(out var recaptured, out var captureError, rt.RestoredChooserSelection.Count > 0 ? rt.RestoredChooserSelection : null) == false)
        {
            error = "recapture failed: " + captureError;
            return null;
        }
        // Foley wall-clock/progress fields are the only intentionally volatile snapshot fields.
        recaptured.FoleyReleases = new();
        recaptured.FoleyPending = new();
        recaptured.FoleyLiveVoices = new();
        recaptured.FoleyCapturedUnixMsec = 0;
        var recaptureJson = LevelRuntime.SerializeMidlevelSnapshot(recaptured);

        var state = new StringBuilder();
        void L(string key, object? value) => state.Append(key).Append('=').Append(value switch
        {
            bool b => B(b),
            float f => Float(f),
            double d => Float(d),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            null => string.Empty,
            _ => value.ToString(),
        }).Append('\n');

        L("contract", "r99-save-golden/1");
        L("level", rt.Plan.Id);
        L("seed", rt.Seed);
        L("phase", rt.Phase);
        L("tick", rt.Tick);
        L("timelineTick", rt.TimelineTick);
        L("battleTick", rt.BattleTick);
        L("sun", rt.Sun);
        L("spendableSun", rt.SpendableSun);
        L("sunBeingCollected", rt.SunBeingCollected);
        L("plantsPlaced", rt.PlantsPlaced);
        L("plantsShoveled", rt.PlantsShoveled);
        L("waveIndex", rt.WaveIndex);
        L("waveCount", rt.WaveCount);
        L("selectedCard", rt.SelectedCard);
        L("shovelSelected", rt.ShovelSelected);
        L("shovelAvailable", rt.ShovelAvailable);
        L("sunCollectedCount", rt.SunCollectedCount);
        L("sunFloatingTextCount", rt.SunFloatingTextCount);
        L("sunParticleBurstCount", rt.SunParticleBurstCount);
        L("coinsCollected", rt.CoinsCollected);
        L("levelCoinsCollected", rt.LevelCoinsCollected);
        L("diamondsCollected", rt.DiamondsCollected);
        L("coinDropMoneyCount", rt.CoinDropMoneyCount);
        L("coinDropSunBurstCount", rt.CoinDropSunBurstCount);
        L("droppedFirstCoin", rt.DroppedFirstCoin);
        L("walletCoins", rt.WalletCoins);
        L("coinsEarnedTotal", rt.CoinsEarnedTotal);
        L("packetUpgrades", rt.PacketUpgrades);
        L("skySunsFallen", rt.SkySunsFallen);
        L("skySunCountdown", rt.SkySunCountdown);
        L("progressMeterWidth", rt.ProgressMeterWidth);
        L("flagRaiseCounter", rt.FlagRaiseCounter);
        L("hugeWaveCountdown", rt.HugeWaveCountdown);
        L("waveCountdown", rt.WaveCountdown);
        L("waveCountdownStart", rt.WaveCountdownStart);
        L("zombieHealthWaveStart", rt.ZombieHealthWaveStart);
        L("zombieHealthToNextWave", rt.ZombieHealthToNextWave);
        L("waveIncomingCount", rt.WaveIncomingCount);
        L("finalWaveAnnounced", rt.FinalWaveAnnounced);
        L("tutorialStage", rt.TutorialStage);
        L("tutorialBlocksSpawning", rt.TutorialBlocksSpawning);
        L("mowerUsed", rt.MowerUsed);
        L("houseEntryActive", rt.HouseEntryActive);
        L("houseEntryTicks", rt.HouseEntryTicks);
        L("houseEntryRow", rt.HouseEntryRow);
        L("boardShiftX", rt.BoardShiftX);
        L("levelAwardActive", rt.LevelAwardActive);
        L("levelAwardLanded", rt.LevelAwardLanded);
        L("levelAwardCollecting", rt.LevelAwardCollecting);
        L("levelAwardSeedId", Esc(rt.LevelAwardSeedId));
        L("levelAwardKind", Esc(rt.LevelAwardKind));
        L("levelAwardAge", rt.LevelAwardAge);
        L("levelAwardLandedTicks", rt.LevelAwardLandedTicks);
        L("levelAwardScale", rt.LevelAwardScale);
        L("awardScreenTicks", rt.AwardScreenTicks);
        L("chooserEnabled", rt.ChooserEnabled);
        L("chooserRequiredCount", rt.ChooserRequiredCount);
        L("chooserConfirmed", rt.ChooserConfirmed);
        L("chooserSelected", string.Join(",", rt.ChooserSelected));
        L("restoredChooserSelection", string.Join(",", rt.RestoredChooserSelection));
        L("chooserPolicy", rt.ChooserDecision?.PolicyName ?? string.Empty);
        L("chooserPool", string.Join(",", rt.ChooserPoolSeedIds));
        L("autoCards", string.Join(",", rt.AutoCardSeedIds));
        L("daveAvailable", rt.DaveAvailable);
        L("daveProfileAvailable", rt.DaveProfileAvailable);
        L("daveScriptActive", rt.DaveScriptActive);
        L("daveVariantId", Esc(rt.DaveVariantId));
        L("daveEvent", Esc(rt.DaveEvent));
        L("daveTutorialState", rt.DaveTutorialState);
        L("daveTutorialTimer", rt.DaveTutorialTimer);
        L("davePhase", rt.DavePhase);
        L("daveMessageIndex", rt.DaveMessageIndex);
        L("daveOfferPending", rt.DaveOfferPending);
        L("daveCoins", rt.DaveCoins);
        L("davePurchases", rt.DavePurchases);
        L("daveDeclines", rt.DaveDeclines);
        L("daveShiftTicks", rt.DaveShiftTicks);
        L("skySuns", rt.SkySunsFallen);
        L("aliveZombieCount", rt.AliveZombieCount);
        L("aliveEnemyZombieCount", rt.AliveEnemyZombieCount);
        L("rngStateHash", rt.Rng.StateHash().ToString("X16", CultureInfo.InvariantCulture));

        state.Append("#wavePlan\n");
        foreach (var wave in rt.WaveZombiePlan)
            state.Append(string.Join(",", wave)).Append('\n');
        state.Append("#battleCards\n");
        for (var i = 0; i < rt.BattleCards.Count; i++) state.Append(CardLine(i, rt.BattleCards[i])).Append('\n');
        state.Append("#suns\n");
        foreach (var sun in rt.Suns) state.Append(SunLine(sun)).Append('\n');
        state.Append("#projectiles\n");
        foreach (var p in rt.Projectiles) state.Append(ProjectileLine(p)).Append('\n');
        state.Append("#actors\n");
        var combat = rt.Bridge as IActorCombatBridge;
        var snapshots = combat?.SnapshotActors() ?? Array.Empty<ActorSnapshot>();
        foreach (var s in snapshots.OrderBy(s => s.Handle)) state.Append(ActorLine(s)).Append('\n');
        state.Append("#events\n");
        foreach (var e in rt.ActorEvents) state.Append(EventLine(e)).Append('\n');
        state.Append("#phaseLog\n");
        foreach (var entry in rt.PhaseLog) state.Append(Esc(entry)).Append('\n');

        var stateText = state.ToString();
        var eventsText = string.Join("\n", rt.ActorEvents.Select(EventLine));
        var plantsText = string.Join("\n", snapshots.Where(s => s.IsPlant && s.IsAlive).OrderBy(s => s.Handle).Select(ActorLine));
        var cardText = new StringBuilder();
        cardText.Append("chooserEnabled=").Append(B(rt.ChooserEnabled)).Append('\n');
        cardText.Append("required=").Append(rt.ChooserRequiredCount).Append('\n');
        cardText.Append("pool=").Append(string.Join(",", rt.ChooserPoolSeedIds)).Append('\n');
        cardText.Append("selected=").Append(string.Join(",", rt.ChooserSelected)).Append('\n');
        cardText.Append("confirmed=").Append(B(rt.ChooserConfirmed)).Append('\n');
        cardText.Append("restored=").Append(string.Join(",", rt.RestoredChooserSelection)).Append('\n');
        cardText.Append("auto=").Append(string.Join(",", rt.AutoCardSeedIds)).Append('\n');
        for (var i = 0; i < rt.BattleCards.Count; i++) cardText.Append(CardLine(i, rt.BattleCards[i])).Append('\n');
        var stateDigest = Sha256Hex(stateText);
        var behavior = Sha256Hex("r99-save-golden/1\nstate=" + stateDigest + "\nrecapture=" + recaptureJson + "\n");

        return new GoldenExpected
        {
            Phase = rt.Phase.ToString(),
            Tick = rt.Tick,
            TimelineTick = rt.TimelineTick,
            BattleTick = rt.BattleTick,
            Sun = rt.Sun,
            PlantsPlaced = rt.PlantsPlaced,
            WaveIndex = rt.WaveIndex,
            WaveCount = rt.WaveCount,
            SelectedCard = rt.SelectedCard,
            SunCollectedCount = rt.SunCollectedCount,
            CoinsCollected = rt.CoinsCollected,
            LevelCoinsCollected = rt.LevelCoinsCollected,
            DiamondsCollected = rt.DiamondsCollected,
            CoinDropMoneyCount = rt.CoinDropMoneyCount,
            CoinDropSunBurstCount = rt.CoinDropSunBurstCount,
            DroppedFirstCoin = rt.DroppedFirstCoin,
            WalletCoins = rt.WalletCoins,
            ChooserSelected = rt.ChooserSelected.ToList(),
            RestoredChooserSelection = rt.RestoredChooserSelection.ToList(),
            ChooserConfirmed = rt.ChooserConfirmed,
            ChooserRequiredCount = rt.ChooserRequiredCount,
            AwardActive = rt.LevelAwardActive,
            AwardLanded = rt.LevelAwardLanded,
            AwardCollecting = rt.LevelAwardCollecting,
            AwardKind = rt.LevelAwardKind,
            AwardSeedId = rt.LevelAwardSeedId,
            DaveVariantId = rt.DaveVariantId,
            DaveEvent = rt.DaveEvent,
            DaveTutorialState = rt.DaveTutorialState,
            PlantCount = snapshots.Count(s => s.IsPlant && s.IsAlive),
            PlantDigest = Sha256Hex(plantsText),
            CardDigest = Sha256Hex(cardText.ToString()),
            EventCount = rt.ActorEvents.Count,
            EventDigest = Sha256Hex(eventsText),
            RngStateHash = rt.Rng.StateHash().ToString("X16", CultureInfo.InvariantCulture),
            StateDigest = stateDigest,
            BehaviorHash = behavior,
        };
    }
}
