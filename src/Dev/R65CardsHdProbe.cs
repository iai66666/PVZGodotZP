using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r65 card-HD evidence probe. Runs the production LevelScene / RuntimeSeedPacketRenderer in a
/// real 1600x1200 window and saves the un-resized viewport: real chooser grid, seed banks,
/// conveyor and the 1-7 CHOMPER reward drop -> pickup -> AwardScreen. Before/after runs use
/// the same deterministic states; --expect-hd=1 additionally requires a 2x reanim frame cache
/// for every available Actor/Reanim identity and stable per-frame reuse of that cache.
/// </summary>
public partial class R65CardsHdProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo RuntimeField = typeof(LevelScene).GetField("_runtime", Flags)!;
    private static readonly FieldInfo PacketRendererField = typeof(LevelScene).GetField("_packetRenderer", Flags)!;
    private static readonly MethodInfo CardArtRectMethod = typeof(LevelScene).GetMethod("CardArtRect", Flags)!;
    private static readonly MethodInfo UpdateChooserClockMethod = typeof(LevelScene).GetMethod("UpdateChooserClock", Flags)!;
    private static readonly MethodInfo AdvanceChooserForTestMethod = typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!;

    private string _outDir = "r65-cards-hd-probe-out";
    private string _tag = "run";
    private bool _expectHd;
    private bool _windowed;
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;

    private static string F(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    private static string V(Vector2 value) => $"({F(value.X)},{F(value.Y)})";
    private string OutPath => Path.GetFullPath(_outDir);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R65 CARDSHD " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Log(string line) => GD.Print("R65 CARDSHD LOG " + line);

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg["--out=".Length..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg["--tag=".Length..];
            else if (arg == "--expect-hd=1" || arg == "--expect-hd=true") _expectHd = true;
        }
        if (!Path.IsPathRooted(_outDir))
            _outDir = Path.Combine(ProjectSettings.GlobalizePath("res://"), _outDir);
        _windowed = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        _ = RunAsync();
    }

    private async Task Frames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(OutPath);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            Log($"start tag={_tag} out={OutPath} windowed={_windowed} window={DisplayServer.WindowGetSize()} expectHd={_expectHd}");
            Check("windowed_real_window", _windowed, $"display={DisplayServer.GetName()}");
            TestCatalogCache();
            await CaptureChooserAndSeedBank17Async();
            await CaptureSeedBank27Async();
            await CaptureConveyor110Async();
            await CaptureConveyor210Async();
            await CaptureAward17Async();
            await CaptureAward11DropAsync();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("R65 CARDSHD EXCEPTION " + exception);
        }
        GD.Print($"R65 CARDSHD SUMMARY tag={_tag} checks={_checks} failures={_failures} expectHd={_expectHd}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static Texture2D? GetTexture(SeedPacketPlantArt art, string propertyName)
    {
        if (propertyName == "NativeFrame") return art.NativeFrame;
        if (propertyName == "HalfFrame") return art.HalfFrame;
        return typeof(SeedPacketPlantArt).GetProperty(propertyName, Flags)?.GetValue(art) as Texture2D;
    }

    private static string FrameSize(Texture2D? texture) => texture == null ? "-" : $"{texture.GetWidth()}x{texture.GetHeight()}";

    private void TestCatalogCache()
    {
        var cards = CardCatalog.LoadEmbedded(_data);
        var renderer = new RuntimeSeedPacketRenderer(_assets, _data, cards);
        var available = 0;
        var missing = new List<string>();
        var noHd = new List<string>();
        var watch = Stopwatch.StartNew();
        foreach (var identity in cards.All)
        {
            if (identity.ArtKind is not (CardArtKind.Actor or CardArtKind.Reanim)) continue;
            var ok = renderer.TryGetCardArt(identity, out var art);
            if (!ok || !art.HasPlant) { missing.Add(identity.Id); continue; }
            available++;
            var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
            var hd = GetTexture(art, "HighResolutionFrame");
            var native = GetTexture(art, "NativeFrame");
            if (_expectHd && (hd == null || native == null || hd.GetWidth() != native.GetWidth() * 2 || hd.GetHeight() != native.GetHeight() * 2)) noHd.Add(identity.Id);
            Log($"CATALOG id={identity.Id} kind={identity.ArtKind} sheet={identity.HasSheetArt} native={FrameSize(native)} half={FrameSize(GetTexture(art, "HalfFrame"))} hd={FrameSize(hd)} layout=({F(layout.Left)},{F(layout.Top)},{F(layout.Width)},{F(layout.Height)}) fitted={layout.Fitted} fitScale={F(layout.FitScale)} useNative={layout.UseNativeFrame} bounds=[{art.ContentLeft}..{art.ContentRight}x{art.ContentTop}..{art.ContentBottom}]");
        }
        watch.Stop();
        var builds = renderer.RasterizedCount;
        var hitsBefore = renderer.ArtCacheHits;
        var missesBefore = renderer.ArtCacheMisses;
        foreach (var identity in cards.All)
        {
            if (identity.ArtKind is not (CardArtKind.Actor or CardArtKind.Reanim)) continue;
            if (!renderer.CachedArt.ContainsKey(identity.Id)) continue;
            renderer.TryGetCardArt(identity, out _);
        }
        Log($"CATALOG_SUMMARY available={available} missing={missing.Count} noHd={noHd.Count} builds={builds} elapsedMs={watch.ElapsedMilliseconds} secondPassHits={renderer.ArtCacheHits - hitsBefore} secondPassMisses={renderer.ArtCacheMisses - missesBefore}");
        if (missing.Count > 0) Log("CATALOG_MISSING " + string.Join(",", missing));
        Check("catalog_available_art_nonempty", available > 0, $"available={available} missing={missing.Count}");
        Check("catalog_cache_hits_no_rebuild_on_second_pass", renderer.RasterizedCount == builds && renderer.ArtCacheMisses == missesBefore, $"builds={builds} missesBefore={missesBefore} after={renderer.ArtCacheMisses}");
        if (_expectHd) Check("catalog_all_available_actor_reanim_have_2x_hd_frame", noHd.Count == 0, $"available={available} noHd=[{string.Join(",", noHd)}]");
    }

    private string WriteProfile(string name, int level)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var profile = new Dictionary<string, object?>
        {
            ["Name"] = "R65CardsHdProbe", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(OutPath, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(profile));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> NewSceneAsync(string name, string id, int profileLevel, uint? seed = null)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(name, profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, id);
        if (seed.HasValue) typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, seed.Value);
        AddChild(scene);
        await Frames(3);
        var runtime = (LevelRuntime)RuntimeField.GetValue(scene)!;
        Log($"scene id={id} phase={runtime.Phase} tick={runtime.Tick} timeline={runtime.TimelineTick} battle={runtime.BattleTick}");
        return (scene, runtime);
    }

    private static string[] PicksFromPool(LevelRuntime runtime, string[] preferred)
    {
        var pool = runtime.ChooserPoolSeedIds.ToList();
        var count = runtime.ChooserRequiredCount > 0 ? runtime.ChooserRequiredCount : 6;
        if (pool.Count == 0) return preferred.Take(count).ToArray();
        var picks = new List<string>();
        foreach (var id in preferred)
        {
            if (picks.Count >= count) break;
            var hit = pool.FirstOrDefault(p => string.Equals(p, id, StringComparison.OrdinalIgnoreCase));
            if (hit != null && !picks.Contains(hit, StringComparer.OrdinalIgnoreCase)) picks.Add(hit);
        }
        foreach (var id in pool)
        {
            if (picks.Count >= count) break;
            if (!picks.Contains(id, StringComparer.OrdinalIgnoreCase)) picks.Add(id);
        }
        return picks.ToArray();
    }

    private async Task<bool> DriveToBattleAsync(LevelScene scene, LevelRuntime runtime, string[] preferred)
    {
        var confirmed = false;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (runtime.Phase == LevelPhase.Chooser && !confirmed)
            {
                var picks = preferred.Length > 0 ? preferred : PicksFromPool(runtime, Array.Empty<string>());
                Log($"chooser pool=[{string.Join(",", runtime.ChooserPoolSeedIds)}] required={runtime.ChooserRequiredCount} picks=[{string.Join(",", picks)}]");
                runtime.ConfirmChooser(picks);
                // Runtime.Step is a no-op for the scene-local chooser clock. Advance that clock
                // deterministically so the panel slides out before the seed-bank screenshot.
                UpdateChooserClockMethod.Invoke(scene, new object[] { 0.01 });
                AdvanceChooserForTestMethod.Invoke(scene, new object[] { SeedChooserLayout.SlideTicks + 2 });
                confirmed = true;
            }
            runtime.Step();
        }
        await Frames(3);
        Log($"drive_to_battle id={runtime.Definition.Id} phase={runtime.Phase} guard={guard} tick={runtime.Tick} battle={runtime.BattleTick} timeline={runtime.TimelineTick}");
        return runtime.Phase == LevelPhase.Battle;
    }

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new Exception("field missing: " + name);
        field.SetValue(target, value);
    }

    private static void FreezeBattle(LevelRuntime runtime, int sun = 5000)
    {
        SetField(runtime, "_waveCountdown", 10000000);
        SetField(runtime, "_zombieHealthToNextWave", -1);
        SetField(runtime, "_battleSun", sun);
        SetField(runtime, "_skySunCountdown", 10000000);
    }

    private async Task<Image?> CaptureAsync(string file, string note)
    {
        await Frames(3);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture_" + file, false, "null viewport image"); return null; }
        var path = Path.Combine(OutPath, file + "_" + _tag + ".png");
        var err = image.SavePng(path);
        var w = image.GetWidth(); var h = image.GetHeight();
        Check("capture_" + file, err == Error.Ok && File.Exists(path) && w == 1600 && h == 1200,
            $"viewport={w}x{h} window={DisplayServer.WindowGetSize()} err={err} path={path} note={note}");
        Log($"SHOT file={file}_{_tag}.png size={w}x{h} path={path}");
        return image;
    }

    private void LogCards(LevelScene scene, LevelRuntime runtime, string label, string state, float physicalScale)
    {
        var renderer = (RuntimeSeedPacketRenderer)PacketRendererField.GetValue(scene)!;
        Log($"STATE label={label} state={state} phase={runtime.Phase} tick={runtime.BattleTick} sun={runtime.Sun} bankX={runtime.SeedBankOffsetX} bankY={runtime.SeedBankSlideOffsetY} cards={runtime.BattleCards.Count}");
        for (var slot = 0; slot < runtime.BattleCards.Count; slot++)
        {
            var card = runtime.BattleCards[slot];
            var id = string.IsNullOrWhiteSpace(card.CardId) ? card.SeedId : card.CardId;
            var rect = (Rect2)CardArtRectMethod.Invoke(scene, new object[] { slot })!;
            var physical = new Rect2(rect.Position * physicalScale, rect.Size * physicalScale);
            var identityOk = renderer.TryGetIdentity(id, out var identity);
            var art = new SeedPacketPlantArt { SeedId = id };
            var artOk = identityOk && renderer.TryGetCardArt(identity, out art) && art.HasPlant;
            if (!artOk)
            {
                Log($"CARD label={label} slot={slot} id={id} art=false sheet={(identityOk && identity.HasSheetArt)} logical={rect} physical={physical}");
                continue;
            }
            var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
            var hd = GetTexture(art, "HighResolutionFrame");
            var native = GetTexture(art, "NativeFrame");
            Log($"CARD label={label} slot={slot} id={id} art=true sheet={identity.HasSheetArt} native={FrameSize(native)} half={FrameSize(GetTexture(art, "HalfFrame"))} hd={FrameSize(hd)} layout=({F(layout.Left)},{F(layout.Top)},{F(layout.Width)},{F(layout.Height)}) fitted={layout.Fitted} fitScale={F(layout.FitScale)} useNative={layout.UseNativeFrame} logical=({F(rect.Position.X)},{F(rect.Position.Y)},{F(rect.Size.X)},{F(rect.Size.Y)}) physical=({F(physical.Position.X)},{F(physical.Position.Y)},{F(physical.Size.X)},{F(physical.Size.Y)})");
        }
    }

    private async Task CaptureChooserAndSeedBank17Async()
    {
        string[] preferred = { "CHOMPER", "HYPNO_SHROOM", "FUME_SHROOM", "PUFF_SHROOM", "SUN_SHROOM", "GRAVE_BUSTER" };
        var (scene, runtime) = await NewSceneAsync("chooser_1_7", "1-7", 6);
        try
        {
            var guard = 0;
            while (runtime.Phase != LevelPhase.Chooser && runtime.Phase != LevelPhase.Battle && guard++ < 10000) runtime.Step();
            Log($"chooser_enter phase={runtime.Phase} guard={guard} pool={runtime.ChooserPoolSeedIds.Count} required={runtime.ChooserRequiredCount}");
            if (runtime.Phase == LevelPhase.Chooser)
            {
                // Runtime.Step is a no-op in Chooser; its slide-in is UI time driven by _Process.
                // Let the real window settle at normal time for 60 frames, then freeze for the shot.
                Engine.TimeScale = 1.0;
                await Frames(60);
                Engine.TimeScale = 0.0;
                await Frames(3);
                var image = await CaptureAsync("01_chooser_1-7", "real chooser grid; every plant card comes from RuntimeSeedPacketRenderer.Draw scale=1");
                var scale = image == null ? 2f : image.GetWidth() / 800f;
                Log($"CHOOSER phase={runtime.Phase} pool=[{string.Join(",", runtime.ChooserPoolSeedIds)}] required={runtime.ChooserRequiredCount} physicalScale={F(scale)} chooserSeeds={runtime.ChooserSelected.Count}");
            }
            var picks = runtime.Phase == LevelPhase.Chooser ? PicksFromPool(runtime, preferred) : Array.Empty<string>();
            Log($"seedbank17_picks=[{string.Join(",", picks)}]");
            var battle = await DriveToBattleAsync(scene, runtime, picks);
            Check("battle_1-7", battle, $"phase={runtime.Phase}");
            if (!battle) return;
            FreezeBattle(runtime);
            for (var i = 0; i < 10; i++) runtime.Step();
            var bankImage = await CaptureAsync("02_seedbank_1-7", "real 1-7 battle seed bank: six simultaneous plant cards, native/reanim and formerly sheet paths");
            var bankScale = bankImage == null ? 2f : bankImage.GetWidth() / 800f;
            LogCards(scene, runtime, "seedbank_1-7", "battle_bright", bankScale);
            var renderer = (RuntimeSeedPacketRenderer)PacketRendererField.GetValue(scene)!;
            var builds = renderer.RasterizedCount; var misses = renderer.ArtCacheMisses;
            await Frames(5);
            Check("seedbank_1-7_steady_frames_do_not_rebuild_cache", renderer.RasterizedCount == builds && renderer.ArtCacheMisses == misses, $"builds={builds} misses={misses} after={renderer.ArtCacheMisses}");
            if (_expectHd) Check("seedbank_1-7_all_six_have_hd", runtime.BattleCards.All(card => renderer.TryGetIdentity(string.IsNullOrWhiteSpace(card.CardId) ? card.SeedId : card.CardId, out var id) && renderer.TryGetCardArt(id, out var art) && GetTexture(art, "HighResolutionFrame") != null), string.Join(",", runtime.BattleCards.Select(card => card.CardId)));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    private async Task CaptureSeedBank27Async()
    {
        string[] picks = { "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SUN_SHROOM", "PUFF_SHROOM", "SCAREDY_SHROOM" };
        var (scene, runtime) = await NewSceneAsync("seedbank_2_7", "2-7", 17);
        try
        {
            var battle = await DriveToBattleAsync(scene, runtime, picks);
            Check("battle_2-7", battle, $"phase={runtime.Phase}");
            if (!battle) return;
            FreezeBattle(runtime);
            for (var i = 0; i < 10; i++) runtime.Step();
            var image = await CaptureAsync("03_seedbank_2-7", "real 2-7 battle seed bank: FUME/GRAVE/HYPNO/SUN/PUFF/SCAREDY together");
            LogCards(scene, runtime, "seedbank_2-7", "battle_bright", image == null ? 2f : image.GetWidth() / 800f);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    private async Task CaptureConveyor110Async()
    {
        var (scene, runtime) = await NewSceneAsync("conveyor_1_10", "1-10", 9);
        try
        {
            var battle = await DriveToBattleAsync(scene, runtime, Array.Empty<string>());
            Check("conveyor_1-10_battle", battle && runtime.IsConveyorActive, $"phase={runtime.Phase} conveyor={runtime.IsConveyorActive}");
            if (!battle) return;
            SetField(runtime, "_waveCountdown", 1000000000);
            SetField(runtime, "_waveCountdownStart", 1000000000);
            SetField(runtime, "_skySunCountdown", 1000000000);
            runtime.SeekTo(runtime.BattleStartTick + 2264);
            await Frames(4);
            Log($"conveyor_tick want={runtime.BattleStartTick + 2264} got={runtime.BattleTick} cards={runtime.BattleCards.Count}");
            Check("conveyor_1-10_six_cards_on_belt", runtime.BattleCards.Count >= 6 && runtime.BattleCards.All(card => card.FromConveyor), $"count={runtime.BattleCards.Count}");
            var image = await CaptureAsync("04_conveyor_1-10", "real 1-10 rest-state conveyor belt with six packets at scale=1, no price");
            LogCards(scene, runtime, "conveyor_1-10", "rest", image == null ? 2f : image.GetWidth() / 800f);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    private async Task CaptureConveyor210Async()
    {
        LevelScene? scene = null;
        LevelRuntime? runtime = null;
        var matchedSeed = 0u;
        try
        {
            // The conveyor RNG is deterministic per level seed. Find a stock seed whose
            // first six rest-state packets include all three late night cards Fume/Doom/Grave,
            // so the same real-window frame proves them together (no card data is changed).
            foreach (var seed in new uint[] { 20261213u, 1u, 2u, 3u, 4u, 5u, 6u, 7u, 8u, 9u, 42u, 20261217u })
            {
                (scene, runtime) = await NewSceneAsync($"conveyor_2_10_{seed}", "2-10", 19, seed);
                var battle = await DriveToBattleAsync(scene, runtime, Array.Empty<string>());
                if (!battle) { scene.QueueFree(); await Frames(3); scene = null; continue; }
                SetField(runtime, "_waveCountdown", 1000000000);
                SetField(runtime, "_waveCountdownStart", 1000000000);
                SetField(runtime, "_skySunCountdown", 1000000000);
                runtime.SeekTo(runtime.BattleStartTick + 2264);
                await Frames(2);
                var got = runtime.BattleCards.Select(card => card.CardId).ToList();
                Log($"conveyor210_seed={seed} battleStart={runtime.BattleStartTick} tick={runtime.BattleTick} cards=[{string.Join(",", got)}]");
                if (got.Count >= 6 && got.Contains("FUME_SHROOM") && got.Contains("DOOM_SHROOM") && got.Contains("GRAVE_BUSTER"))
                {
                    matchedSeed = seed;
                    break;
                }
                scene.QueueFree(); await Frames(3); scene = null; runtime = null;
            }
            Check("conveyor_2-10_live_fume_doom_grave", scene != null && runtime != null && runtime.IsConveyorActive, $"seed={matchedSeed}");
            if (scene == null || runtime == null) return;
            Check("conveyor_2-10_six_cards_on_belt", runtime.BattleCards.Count >= 6 && runtime.BattleCards.All(card => card.FromConveyor), $"count={runtime.BattleCards.Count}");
            var image = await CaptureAsync("04b_conveyor_2-10", "real 2-10 rest-state night conveyor belt; late current-level cards incl Fume/Doom/Grave");
            LogCards(scene, runtime, "conveyor_2-10", $"rest_seed_{matchedSeed}", image == null ? 2f : image.GetWidth() / 800f);
        }
        finally { if (scene != null) { scene.QueueFree(); await Frames(3); } }
    }

    private async Task CaptureAward17Async()
    {
        var (scene, runtime) = await NewSceneAsync("award_1_7", "1-7", 6);
        try
        {
            var battle = await DriveToBattleAsync(scene, runtime, Array.Empty<string>());
            Check("award_1-7_battle", battle, $"phase={runtime.Phase}");
            if (!battle) return;
            runtime.LevelAwardAutoCollect = false;
            FreezeBattle(runtime);
            runtime.Step();
            var started = runtime.StartLevelAwardForTest(300f, 150f);
            Check("award_1-7_CHOMPER_started", started && runtime.LevelAwardSeedId == "CHOMPER", $"started={started} seed={runtime.LevelAwardSeedId} kind={runtime.LevelAwardKind}");
            if (!started) return;
            var guard = 0;
            while (!runtime.LevelAwardLanded && guard++ < 2000) runtime.Step();
            while (runtime.LevelAwardLanded && runtime.LevelAwardLandedTicks < 20 && guard++ < 2500) runtime.Step();
            await Frames(3);
            Log($"award_drop state=landed active={runtime.LevelAwardActive} collecting={runtime.LevelAwardCollecting} seed={runtime.LevelAwardSeedId} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)} scale={F(runtime.LevelAwardScale)} age={runtime.LevelAwardAge}");
            Check("award_drop_1-7_landed_at_scale_1", runtime.LevelAwardActive && runtime.LevelAwardLanded && MathF.Abs(runtime.LevelAwardScale - 1f) < 1e-4f, $"scale={F(runtime.LevelAwardScale)} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)}");
            _ = await CaptureAsync("05_award_drop_1-7_CHOMPER_before_pickup", "real 1-7 reward CHOMPER landed in world at scale=1 before pickup");
            var collected = runtime.CollectLevelAward();
            guard = 0;
            while (runtime.LevelAwardActive && runtime.LevelAwardScale < 1.20f && guard++ < 2000) runtime.Step();
            await Frames(3);
            Log($"award_collect state=growing active={runtime.LevelAwardActive} collecting={runtime.LevelAwardCollecting} seed={runtime.LevelAwardSeedId} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)} scale={F(runtime.LevelAwardScale)} age={runtime.LevelAwardAge}");
            Check("award_collect_1-7_growing_past_1x", collected && runtime.LevelAwardCollecting && runtime.LevelAwardScale > 1.05f, $"collected={collected} collecting={runtime.LevelAwardCollecting} scale={F(runtime.LevelAwardScale)} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)}");
            _ = await CaptureAsync("06_award_collect_1-7_CHOMPER_during_pickup", "real 1-7 CHOMPER reward growing toward (375,165) after pickup");
            guard = 0;
            while (runtime.Phase != LevelPhase.Won && guard++ < 3000) runtime.Step();
            Log($"award_after phase={runtime.Phase} guard={guard} awardTicks={runtime.AwardScreenTicks}");
            Check("award_1-7_reaches_won", runtime.Phase == LevelPhase.Won, $"phase={runtime.Phase} guard={guard}");
            if (runtime.Phase != LevelPhase.Won) return;
            while (runtime.AwardScreenTicks < 190 && guard++ < 4000) runtime.Step();
            await Frames(5);
            _ = await CaptureAsync("07_award_screen_1-7_CHOMPER_after_pickup", "real award screen after pickup at ticks>=190: large CHOMPER packet + UI (no white fade)");
            LogCards(scene, runtime, "award_screen_1-7", $"won_ticks_{runtime.AwardScreenTicks}", 2f);
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    private async Task CaptureAward11DropAsync()
    {
        var (scene, runtime) = await NewSceneAsync("award_1_1", "1-1", 0);
        try
        {
            var battle = await DriveToBattleAsync(scene, runtime, Array.Empty<string>());
            Check("award_1-1_battle", battle, $"phase={runtime.Phase}");
            if (!battle) return;
            runtime.LevelAwardAutoCollect = false;
            FreezeBattle(runtime);
            runtime.Step();
            var started = runtime.StartLevelAwardForTest(300f, 150f);
            Check("award_1-1_SUNFLOWER_started", started && runtime.LevelAwardSeedId == "SUNFLOWER", $"started={started} seed={runtime.LevelAwardSeedId} kind={runtime.LevelAwardKind}");
            if (!started) return;
            var guard = 0;
            while (!runtime.LevelAwardLanded && guard++ < 2000) runtime.Step();
            while (runtime.LevelAwardLanded && runtime.LevelAwardLandedTicks < 20 && guard++ < 2500) runtime.Step();
            await Frames(3);
            Log($"award_drop state=landed active={runtime.LevelAwardActive} collecting={runtime.LevelAwardCollecting} seed={runtime.LevelAwardSeedId} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)} scale={F(runtime.LevelAwardScale)} age={runtime.LevelAwardAge}");
            Check("award_drop_1-1_landed_at_scale_1", runtime.LevelAwardActive && runtime.LevelAwardLanded && MathF.Abs(runtime.LevelAwardScale - 1f) < 1e-4f, $"scale={F(runtime.LevelAwardScale)} x={F(runtime.LevelAwardX)} y={F(runtime.LevelAwardY)}");
            _ = await CaptureAsync("08_award_drop_1-1_SUNFLOWER_before_pickup", "real 1-1 reward SUNFLOWER landed in world at scale=1 before pickup (cached half path before fix)");
        }
        finally { scene.QueueFree(); await Frames(3); }
    }
}
