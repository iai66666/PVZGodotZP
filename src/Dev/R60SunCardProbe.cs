using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60 sun-value / night-card probe. Runs production LevelScene / LevelRuntime / SunSprite /
/// RuntimeSeedPacketRenderer (not copies, not stubs):
///   * rule oracle: original anchors 15→.5, 25→1, 50→2; generic strictly increasing integer
///     curve (123→4.92); produced start .4*S, +.02/tick capped at S(value); collected
///     clamp(dist*.05,.5,1)*S(value).
///   * real LevelScene 2-7 battle: plant Sun-shroom, observe its real value-15 coin from first
///     tick .2 to final .5 (never 1.0), then produced 25/50/123 coins and their SunSprite scales;
///     collected-flight scale checked on every tick; screenshots of the real seed bank & suns.
///   * real LevelScene 2-9 battle seed bank screenshot (Fume/Grave/Doom among the six picks).
///   * production card layout resolver: Fume/Doom 48x48 at (0,5), Grave 48x48 at (2,8), never
///     synthetic-fitted; synthetic unstyled card still demonstrates the last-resort guard.
///   * windowed flat-backdrop pixel bbox of real SunSprite at values 15/25/50.
/// Run: Godot --path snapshot --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/R60SunCardProbe.tscn -- --out=<dir>
/// Headless: same without --resolution/--mute (captures are reported SKIP).
/// </summary>
public partial class R60SunCardProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo RuntimeField = typeof(LevelScene).GetField("_runtime", Flags)!;
    private static readonly FieldInfo SunViewsField = typeof(LevelScene).GetField("_sunViews", Flags)!;
    private static readonly FieldInfo PacketRendererField = typeof(LevelScene).GetField("_packetRenderer", Flags)!;
    private static readonly MethodInfo SyncSunViewsMethod = typeof(LevelScene).GetMethod("SyncSunViews", Flags)!;
    private static readonly FieldInfo SunsField = typeof(LevelRuntime).GetField("_suns", Flags)!;

    private string _outDir = "r60-suncard-probe-out";
    private int _checks;
    private int _failures;
    private int _skipped;
    private bool _windowed;
    private GameData _data = null!;
    private LevelAssets _assets = null!;

    private static string Fmt(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R60SUNCARD " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Log(string line) => GD.Print("R60SUNCARD LOG " + line);

    private static void SkipForHeadless(string name)
    {
        GD.Print("R60SUNCARD SKIP " + name + " | headless: no window pixels");
    }

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = a["--out=".Length..];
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
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            Log($"start out={_outDir} windowed={_windowed} viewport={GetViewport().GetVisibleRect().Size}");
            TestSunRules();
            TestCardDataAndLayoutResolver();
            await Test27Async();
            await Test29Async();
            if (_windowed) await TestRenderedSunBoundsAsync();
            else { _skipped++; SkipForHeadless("flat_sun_pixel_bounds"); }
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R60SUNCARD EXCEPTION " + ex);
        }
        GD.Print($"R60SUNCARD SUMMARY checks={_checks} failures={_failures} skipped={_skipped} windowed={_windowed}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ pure sun rule oracle
    private static float OracleScale(int value) => value switch
    {
        15 => 0.5f,
        25 => 1.0f,
        50 => 2.0f,
        123 => 4.92f, // 2 + (123-50)*(2-1)/(50-25)
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    private static float OracleGrow(float previous, float target) =>
        previous < target ? MathF.Min(target, previous + 0.02f) : target;

    private void TestSunRules()
    {
        Check("anchor_15_exact_point5", SunCoinRules.SunScaleForValue(15) == 0.5f);
        Check("anchor_25_exact_1", SunCoinRules.SunScaleForValue(25) == 1.0f);
        Check("anchor_50_exact_2", SunCoinRules.SunScaleForValue(50) == 2.0f);
        Check("small15_clearly_smaller_than_25", SunCoinRules.SunScaleForValue(15) < 0.55f * SunCoinRules.SunScaleForValue(25),
            $"S(15)={Fmt(SunCoinRules.SunScaleForValue(15))} S(25)={Fmt(SunCoinRules.SunScaleForValue(25))}");
        var s123 = SunCoinRules.SunScaleForValue(123);
        Check("value_123_scale_4_92", MathF.Abs(s123 - 4.92f) < 1e-5f, $"S(123)={s123}");
        var prev = 0f; var bad = -1;
        for (var v = 1; v <= 200_000; v++)
        {
            var s = SunCoinRules.SunScaleForValue(v);
            if (!float.IsFinite(s) || !(s > prev)) { bad = v; break; }
            prev = s;
        }
        Check("positive_integers_1_to_200000_strictly_increasing_distinct", bad < 0,
            bad < 0 ? $"S(1)={SunCoinRules.SunScaleForValue(1)} S(200000)={SunCoinRules.SunScaleForValue(200000)} count=200000" : $"first failure at {bad}");
        Check("nonpositive_values_are_safe_minimum",
            SunCoinRules.SunScaleForValue(-1) == SunCoinRules.SunScaleForValue(1) &&
            SunCoinRules.SunScaleForValue(0) == SunCoinRules.SunScaleForValue(1) &&
            float.IsFinite(SunCoinRules.SunScaleForValue(int.MinValue)) && float.IsFinite(SunCoinRules.SunScaleForValue(int.MaxValue)));
        Log($"rules anchors=[{string.Join(",", SunCoinRules.ValueScaleAnchors.Select(p => p.Value + ":" + Fmt(p.Scale)))}] " +
            $"S(15)={Fmt(SunCoinRules.SunScaleForValue(15))} S(25)={Fmt(SunCoinRules.SunScaleForValue(25))} S(50)={Fmt(SunCoinRules.SunScaleForValue(50))} S(100)={Fmt(SunCoinRules.SunScaleForValue(100))} S(123)={Fmt(s123)}");
        foreach (var value in new[] { 1, 15, 25, 50, 100, 123 })
        {
            var target = SunCoinRules.SunScaleForValue(value);
            var start = SunCoinRules.PlantInitialScaleForValue(value);
            var expectedStart = 0.4f * OracleScaleOrSelf(value);
            var scale = start; var steps = 0; var stepOk = true;
            while (scale < target && steps < 100000)
            {
                var next = SunCoinRules.GrowProducedScale(scale, value);
                if (next < scale || next > target + 1e-6f || MathF.Abs(next - OracleGrow(scale, target)) > 1e-6f) stepOk = false;
                scale = next; steps++;
            }
            Check($"produced_value_{value}_start_.4S_growth_+.02_to_target",
                stepOk && MathF.Abs(start - expectedStart) < 1e-5f && MathF.Abs(scale - target) < 1e-6f &&
                SunCoinRules.GrowProducedScale(target + 0.5f, value) == target,
                $"start={Fmt(start)} target={Fmt(target)} steps={steps}");
        }
        foreach (var value in new[] { 15, 25, 50, 123 })
        {
            var s = OracleScale(value);
            var ok = MathF.Abs(SunCoinRules.CollectedScaleForValue(value, 0f) - 0.5f * s) < 1e-5f &&
                     MathF.Abs(SunCoinRules.CollectedScaleForValue(value, 10f) - 0.5f * s) < 1e-5f &&
                     MathF.Abs(SunCoinRules.CollectedScaleForValue(value, 15f) - 0.75f * s) < 1e-5f &&
                     MathF.Abs(SunCoinRules.CollectedScaleForValue(value, 20f) - s) < 1e-5f &&
                     MathF.Abs(SunCoinRules.CollectedScaleForValue(value, 300f) - s) < 1e-5f;
            Check($"collected_value_{value}_clamp_dist*.05_.5_1_times_S", ok,
                $"d0={Fmt(SunCoinRules.CollectedScaleForValue(value, 0f))} d10={Fmt(SunCoinRules.CollectedScaleForValue(value, 10f))} d15={Fmt(SunCoinRules.CollectedScaleForValue(value, 15f))} d20={Fmt(SunCoinRules.CollectedScaleForValue(value, 20f))}");
        }
    }

    private static float OracleScaleOrSelf(int value) => value is 15 or 25 or 50 or 123
        ? OracleScale(value)
        : SunCoinRules.SunScaleForValue(value);

    // ------------------------------------------------------------------ card data / resolver
    private void TestCardDataAndLayoutResolver()
    {
        var cards = CardCatalog.LoadEmbedded(_data);
        var renderer = new RuntimeSeedPacketRenderer(_assets, _data, cards);
        var available = 0; var fitted = new List<string>();
        foreach (var identity in cards.All)
        {
            if (identity.ArtKind is not (CardArtKind.Actor or CardArtKind.Reanim)) continue;
            if (!renderer.TryGetCardArt(identity, out var art) || !art.HasPlant) continue;
            available++;
            var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
            if (layout.Fitted) fitted.Add(identity.Id + ":" + Fmt(layout.FitScale));
            if (identity.Id is "FUME_SHROOM" or "GRAVE_BUSTER" or "DOOM_SHROOM" or "CHOMPER" or "PUFF_SHROOM" or "SUN_SHROOM" or "SCAREDY_SHROOM" or "ICE_SHROOM" or "HYPNO_SHROOM")
                Log($"CARD {identity.Id} over={identity.HasActorArtOverride} actorScale=({Fmt(identity.ActorArtScaleX)},{Fmt(identity.ActorArtScaleY)}) actorOffset=({Fmt(identity.ActorArtOffsetX)},{Fmt(identity.ActorArtOffsetY)}) fitted={layout.Fitted} fitScale={Fmt(layout.FitScale)} frame=({Fmt(layout.Left)},{Fmt(layout.Top)},{Fmt(layout.Width)},{Fmt(layout.Height)}) nativeFrame={layout.UseNativeFrame} content=[{art.ContentLeft}..{art.ContentRight} x {art.ContentTop}..{art.ContentBottom}] of {art.NativeWidth}x{art.NativeHeight}");
        }
        Log($"CARD available={available} syntheticFitted=[{string.Join(",", fitted)}]");
        Check("all_available_actor_cards_layout_is_identity_fit", fitted.Count == 0, $"available={available} fitted=[{string.Join(",", fitted)}]");
        foreach (var id in new[] { "FUME_SHROOM", "GRAVE_BUSTER", "DOOM_SHROOM", "CHOMPER", "PUFF_SHROOM", "SUN_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM", "HYPNO_SHROOM" })
        {
            if (!renderer.TryGetIdentity(id, out var identity) || !renderer.TryGetCardArt(identity, out var art) || !art.HasPlant)
            {
                Check("catalog_art_" + id, false, "art unavailable");
                continue;
            }
            var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
            bool ok; float l, t, w, h;
            if (id is "FUME_SHROOM" or "DOOM_SHROOM") { l = 0; t = 5; w = 48; h = 48; ok = true; }
            else if (id == "GRAVE_BUSTER") { l = 2; t = 8; w = 48; h = 48; ok = true; }
            else if (id == "HYPNO_SHROOM") { l = 0; t = 5; w = 48; h = 48; ok = true; }
            else if (id is "CHOMPER") { l = 0; t = 5; w = 48; h = 48; ok = true; }
            else { l = -5; t = -1; w = 60; h = 60; ok = true; }
            ok &= !layout.Fitted && layout.FitScale == 1f &&
                  MathF.Abs(layout.Left - l) < 1e-4f && MathF.Abs(layout.Top - t) < 1e-4f &&
                  MathF.Abs(layout.Width - w) < 1e-4f && MathF.Abs(layout.Height - h) < 1e-4f;
            Check($"card_layout_{id}_{w}x{h}_at_{l}_{t}_not_fitted", ok,
                $"frame=({Fmt(layout.Left)},{Fmt(layout.Top)},{Fmt(layout.Width)},{Fmt(layout.Height)}) fitted={layout.Fitted} fitScale={Fmt(layout.FitScale)}");
        }

        // Generic guard proof: an unstyled synthetic packet with huge opaque content still gets
        // the last-resort fit; the same content with original actor layout data never does.
        var big = new SeedPacketPlantArt
        {
            SeedId = "SYNTH", NativeWidth = 120, NativeHeight = 120,
            ContentLeft = 0, ContentTop = 0, ContentRight = 120, ContentBottom = 120,
        };
        var plain = new CardIdentity { Id = "SYNTH_PLAIN", ArtKind = CardArtKind.Actor, IsPlant = true, SeedIndex = 1, ActorId = "P_01" };
        var authored = new CardIdentity
        {
            Id = "SYNTH_AUTHORED", ArtKind = CardArtKind.Actor, IsPlant = true, SeedIndex = 1, ActorId = "P_01",
            ActorArtScaleX = 0.8f, ActorArtScaleY = 0.8f, ActorArtOffsetX = 5f, ActorArtOffsetY = 7f,
        };
        var plainLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(plain, big);
        var authoredLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(authored, big);
        Check("synthetic_unstyled_card_still_last_resort_fitted", plainLayout.Fitted && plainLayout.FitScale < 0.9f,
            $"fitted={plainLayout.Fitted} fitScale={Fmt(plainLayout.FitScale)} frame=({Fmt(plainLayout.Left)},{Fmt(plainLayout.Top)},{Fmt(plainLayout.Width)},{Fmt(plainLayout.Height)})");
        Check("authored_actor_layout_is_never_refitted", !authoredLayout.Fitted && authoredLayout.FitScale == 1f &&
            authoredLayout.Left == 2f && authoredLayout.Top == 8f && authoredLayout.Width == 48f && authoredLayout.Height == 48f,
            $"fitted={authoredLayout.Fitted} frame=({Fmt(authoredLayout.Left)},{Fmt(authoredLayout.Top)},{Fmt(authoredLayout.Width)},{Fmt(authoredLayout.Height)})");
    }

    // ------------------------------------------------------------------ real LevelScene helpers
    private string WriteProfile(string name, int level)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var profile = new Dictionary<string, object?>
        {
            ["Name"] = "R60SunCardProbe", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(profile));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> NewSceneAsync(string name, string id, int profileLevel)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(name, profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var level = scene.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, id);
        AddChild(level);
        await Frames(3);
        var runtime = (LevelRuntime)RuntimeField.GetValue(level)!;
        return (level, runtime);
    }

    private async Task<bool> ToBattleAsync(LevelRuntime runtime, string[] picks)
    {
        var confirmed = false; var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (runtime.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = runtime.ChooserPoolSeedIds.ToList();
                var use = picks.Length > 0 ? picks : pool.Take(6).ToArray();
                Log($"CHOOSER pool=[{string.Join(",", pool)}] picks=[{string.Join(",", use)}]");
                runtime.ConfirmChooser(use);
                confirmed = true;
            }
            runtime.Step();
        }
        if (guard > 0) await Frames(2);
        return runtime.Phase == LevelPhase.Battle;
    }

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new Exception("field missing: " + name);
        field.SetValue(target, value);
    }

    private static void FreezeBattle(LevelRuntime runtime)
    {
        SetField(runtime, "_waveCountdown", 10000000);
        SetField(runtime, "_zombieHealthToNextWave", -1);
        SetField(runtime, "_battleSun", 5000);
        SetField(runtime, "_skySunCountdown", 10000000);
    }

    private IDictionary SunViews(LevelScene scene) => (IDictionary)SunViewsField.GetValue(scene)!;
    private IList SunTokens(LevelRuntime runtime) => (IList)SunsField.GetValue(runtime)!;
    private void SyncSuns(LevelScene scene) => SyncSunViewsMethod.Invoke(scene, null);

    private async Task<bool> CaptureAsync(string file, string note)
    {
        if (!_windowed)
        {
            _skipped++;
            SkipForHeadless(file);
            return false;
        }
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture_" + file, false, "null viewport image"); return false; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_outDir, file);
        var err = image.SavePng(path);
        var ok = err == Error.Ok && File.Exists(path) && image.GetWidth() == 800 && image.GetHeight() == 600;
        Check("capture_" + file, ok, $"{image.GetWidth()}x{image.GetHeight()} err={err} path={path} note={note}");
        return ok;
    }

    private void CheckLiveCardLayout(LevelScene scene, string tag, string id, float l, float t, float w, float h)
    {
        var renderer = (RuntimeSeedPacketRenderer)PacketRendererField.GetValue(scene)!;
        if (!renderer.TryGetIdentity(id, out var identity) || !renderer.TryGetCardArt(identity, out var art) || !art.HasPlant)
        {
            Check($"{tag}_card_{id}", false, "live renderer art unavailable");
            return;
        }
        var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
        var ok = !layout.Fitted && layout.FitScale == 1f &&
                 MathF.Abs(layout.Left - l) < 1e-4f && MathF.Abs(layout.Top - t) < 1e-4f &&
                 MathF.Abs(layout.Width - w) < 1e-4f && MathF.Abs(layout.Height - h) < 1e-4f;
        Check($"{tag}_live_renderer_{id}_frame_{w}x{h}_at_{l}_{t}", ok,
            $"frame=({Fmt(layout.Left)},{Fmt(layout.Top)},{Fmt(layout.Width)},{Fmt(layout.Height)}) fitted={layout.Fitted} fitScale={Fmt(layout.FitScale)} over={identity.HasActorArtOverride} actorScale=({Fmt(identity.ActorArtScaleX)},{Fmt(identity.ActorArtScaleY)}) delta=({Fmt(identity.ActorArtOffsetX)},{Fmt(identity.ActorArtOffsetY)}) art={art.ContentLeft}..{art.ContentRight}x{art.ContentTop}..{art.ContentBottom}");
    }

    // ------------------------------------------------------------------ real 2-7: seed bank + suns
    private async Task Test27Async()
    {
        var (scene, runtime) = await NewSceneAsync("v2_7", "2-7", 17);
        try
        {
            var guard = 0;
            while (runtime.Phase == LevelPhase.Intro && guard++ < 50000) runtime.Step();
            string[] picks = { "FUME_SHROOM", "GRAVE_BUSTER", "SUN_SHROOM", "PUFF_SHROOM", "SCAREDY_SHROOM", "HYPNO_SHROOM" };
            var battle = await ToBattleAsync(runtime, picks);
            var cardIds = runtime.BattleCards.Select(c => c.SeedId).ToArray();
            Check("real_2-7_battle_with_six_night_cards", battle && picks.All(p => cardIds.Contains(p)),
                $"phase={runtime.Phase} cards=[{string.Join(",", cardIds)}]");
            if (!battle) return;
            FreezeBattle(runtime);
            runtime.Step();
            await Frames(2);
            SyncSuns(scene);
            CheckLiveCardLayout(scene, "2-7", "FUME_SHROOM", 0, 5, 48, 48);
            CheckLiveCardLayout(scene, "2-7", "GRAVE_BUSTER", 2, 8, 48, 48);
            CheckLiveCardLayout(scene, "2-7", "HYPNO_SHROOM", 0, 5, 48, 48);
            CheckLiveCardLayout(scene, "2-7", "PUFF_SHROOM", -5, -1, 60, 60);
            CheckLiveCardLayout(scene, "2-7", "SUN_SHROOM", -5, -1, 60, 60);
            CheckLiveCardLayout(scene, "2-7", "SCAREDY_SHROOM", -5, -1, 60, 60);
            await CaptureAsync("01_real_2-7_battle_seedbank_fume_grave.png",
                "real LevelScene 2-7 battle seed bank: FUME, GRAVE, SUN, PUFF, SCAREDY, HYPNO");

            // --- real Sun-shroom production: value 15 starts at .2 and ends at .5 (not 1.0)
            var slot = -1;
            for (var i = 0; i < runtime.BattleCards.Count; i++)
                if (runtime.BattleCards[i].SeedId == "SUN_SHROOM") slot = i;
            var planted = false; var plantCell = (-1, -1);
            foreach (var cell in new[] { (1, 1), (2, 1), (1, 2), (2, 2), (1, 0), (2, 0) })
            {
                if (!runtime.TryPlant(slot, cell.Item1, cell.Item2)) continue;
                planted = true; plantCell = cell; break;
            }
            Check("real_2-7_plant_sunshroom", planted, $"slot={slot} cell={plantCell}");
            if (!planted) return;
            runtime.Step();
            Check("no_pre_existing_sun_before_sunshroom_production", runtime.Suns.Count == 0, $"suns={runtime.Suns.Count}");
            var wait = 0; SunToken small = default;
            while (wait++ < 6000)
            {
                runtime.Step();
                if (runtime.Suns.Count > 0) { small = runtime.Suns.FirstOrDefault(s => s.Value == 15 && s.FromPlant); if (small.Id != 0) break; }
            }
            Check("real_sunshroom_first_coin_is_value15", small.Id != 0 && small.Value == 15 && small.FromPlant,
                $"waitTicks={wait} value={small.Value} scale={Fmt(small.Scale)} fromPlant={small.FromPlant}");
            if (small.Id == 0) return;
            // CoinInitialize sets .4*S(15)=.2; UpdateBattle may run the coin's first UpdateSuns in the same Step,
            // so the first value observed after Step is .22 (one +.02 tick). Both prove the .2 creation baseline.
            Check("real_sunshroom_15_initial_scale_is_.2_then_plus.02",
                MathF.Abs(SunCoinRules.PlantInitialScaleForValue(15) - 0.2f) < 1e-6f &&
                (MathF.Abs(small.Scale - 0.2f) < 1e-5f || MathF.Abs(small.Scale - 0.22f) < 1e-5f),
                $"created=0.4*S(15)=0.2 firstObservedAfterStep={Fmt(small.Scale)}");
            var previous = small.Scale; var growTicks = 0; var perTickOk = true; var neverAboveHalf = true; var maxSeen = small.Scale;
            while (growTicks++ < 200)
            {
                runtime.Step();
                var current = runtime.Suns.FirstOrDefault(s => s.Id == small.Id);
                if (current.Id == 0) { perTickOk = false; break; }
                var expected = OracleGrow(previous, 0.5f);
                if (MathF.Abs(current.Scale - expected) > 1e-5f) perTickOk = false;
                maxSeen = MathF.Max(maxSeen, current.Scale);
                if (current.Scale > 0.5f + 1e-6f) neverAboveHalf = false;
                previous = current.Scale;
                if (current.Grounded && MathF.Abs(current.Scale - 0.5f) < 1e-6f) break;
            }
            var smallFinal = runtime.Suns.FirstOrDefault(s => s.Id == small.Id);
            Check("real_sunshroom_15_grows_plus.02_from_.2_to_cap_.5_never_1",
                perTickOk && neverAboveHalf && smallFinal.Id != 0 && smallFinal.Grounded && MathF.Abs(smallFinal.Scale - 0.5f) < 1e-6f,
                $"growthTicks={growTicks} finalScale={Fmt(smallFinal.Scale)} expected=.5 maxSeen={Fmt(maxSeen)} grounded={smallFinal.Grounded}");
            SyncSuns(scene);
            await Frames(2);
            SyncSuns(scene);
            var viewSmall = SunViews(scene)[small.Id] as SunSprite;
            Check("real_2-7_sunshroom_value15_sun_sprite_scale_.5",
                viewSmall?.Player != null && MathF.Abs(viewSmall.Player.Scale.X - 0.5f) < 1e-5f && MathF.Abs(viewSmall.Player.Scale.Y - 0.5f) < 1e-5f &&
                MathF.Abs(viewSmall.Position.X - smallFinal.X) < 1e-3f && MathF.Abs(viewSmall.Position.Y - smallFinal.Y) < 1e-3f,
                $"spriteScale={viewSmall?.Player?.Scale.X} tokenScale={Fmt(smallFinal.Scale)} pos=({Fmt(smallFinal.X)},{Fmt(smallFinal.Y)})");
            await CaptureAsync("02_real_2-7_sunshroom_small15_final.png",
                "real 2-7 battle: Sun-shroom produced value 15 standing sun, grown to scale 0.5 (not 1.0)");

            // --- produced 25 & 50 in the same real battle; per-tick growth then sprite scale
            runtime.SpawnProducedSun(25, 400f, 250f, 0f, -3f, 300f, SunCoinRules.PlantInitialScale);
            runtime.SpawnProducedSun(50, 640f, 250f, 0f, -3f, 300f, SunCoinRules.PlantInitialScale);
            var t25 = runtime.Suns.First(s => s.Value == 25 && s.FromPlant);
            var t50 = runtime.Suns.First(s => s.Value == 50 && s.FromPlant);
            Check("spawned_value25_initial_.4", MathF.Abs(t25.Scale - 0.4f) < 1e-5f, $"scale={t25.Scale}");
            Check("spawned_value50_initial_.8", MathF.Abs(t50.Scale - 0.8f) < 1e-5f, $"scale={t50.Scale}");
            var prev25 = t25.Scale; var prev50 = t50.Scale; var growthTicks2 = 0; var growthOk = true;
            while (growthTicks2++ < 300)
            {
                runtime.Step();
                var c25 = runtime.Suns.FirstOrDefault(s => s.Id == t25.Id);
                var c50 = runtime.Suns.FirstOrDefault(s => s.Id == t50.Id);
                if (c25.Id == 0 || c50.Id == 0) { growthOk = false; break; }
                if (MathF.Abs(c25.Scale - OracleGrow(prev25, 1.0f)) > 1e-5f) growthOk = false;
                if (MathF.Abs(c50.Scale - OracleGrow(prev50, 2.0f)) > 1e-5f) growthOk = false;
                if (c25.Scale > 1.0f + 1e-6f || c50.Scale > 2.0f + 1e-6f) growthOk = false;
                prev25 = c25.Scale; prev50 = c50.Scale;
                if (c25.Grounded && c50.Grounded && c25.Scale == 1.0f && c50.Scale == 2.0f) break;
            }
            var f25 = runtime.Suns.First(s => s.Id == t25.Id);
            var f50 = runtime.Suns.First(s => s.Id == t50.Id);
            var f15 = runtime.Suns.First(s => s.Id == small.Id);
            Check("produced_25_50_grow_to_1_and_2_per_tick", growthOk && f25.Scale == 1.0f && f50.Scale == 2.0f,
                $"growthTicks={growthTicks2} S25={Fmt(f25.Scale)} S50={Fmt(f50.Scale)} grounded25={f25.Grounded} grounded50={f50.Grounded}");
            Check("same_scene_scale_order_15_lt_25_lt_50", f15.Scale < f25.Scale && f25.Scale < f50.Scale,
                $"S15={Fmt(f15.Scale)} S25={Fmt(f25.Scale)} S50={Fmt(f50.Scale)}");
            SyncSuns(scene);
            await Frames(2);
            SyncSuns(scene);
            foreach (var (id, target) in new[] { (t25.Id, 1.0f), (t50.Id, 2.0f) })
            {
                var view = SunViews(scene)[id] as SunSprite;
                Check($"real_2-7_sun_sprite_scale_{target}", view?.Player != null &&
                    MathF.Abs(view.Player.Scale.X - target) < 1e-5f && MathF.Abs(view.Player.Scale.Y - target) < 1e-5f,
                    $"id={id} spriteScale={view?.Player?.Scale.X} expected={target}");
            }
            Log($"REAL2-7 final suns: 15@({Fmt(f15.X)},{Fmt(f15.Y)}) s={Fmt(f15.Scale)} | 25@({Fmt(f25.X)},{Fmt(f25.Y)}) s={Fmt(f25.Scale)} | 50@({Fmt(f50.X)},{Fmt(f50.Y)}) s={Fmt(f50.Scale)}");
            await CaptureAsync("03_real_2-7_suns_15_25_50_final.png",
                "real 2-7 battle: Sun-shroom value15 at .5; produced value25 at 1.0; produced value50 at 2.0");

            // --- value 123 alone in the real battle
            var tokens = SunTokens(runtime); tokens.Clear();
            SyncSuns(scene); await Frames(2); SyncSuns(scene);
            runtime.SpawnProducedSun(123, 400f, 270f, 0f, -3f, 330f, SunCoinRules.PlantInitialScale);
            var t123 = runtime.Suns.Single(s => s.Value == 123);
            Check("spawned_value123_initial_1.968", MathF.Abs(t123.Scale - 1.968f) < 1e-4f, $"scale={Fmt(t123.Scale)} expected=0.4*4.92=1.968");
            var prev123 = t123.Scale; var growthTicks123 = 0; var growthOk123 = true; var max123 = t123.Scale;
            while (growthTicks123++ < 500)
            {
                runtime.Step();
                var cur = runtime.Suns.FirstOrDefault(s => s.Id == t123.Id);
                if (cur.Id == 0) { growthOk123 = false; break; }
                if (MathF.Abs(cur.Scale - OracleGrow(prev123, 4.92f)) > 1e-5f) growthOk123 = false;
                if (cur.Scale > 4.92f + 1e-5f) growthOk123 = false;
                max123 = MathF.Max(max123, cur.Scale);
                prev123 = cur.Scale;
                if (cur.Grounded && MathF.Abs(cur.Scale - 4.92f) < 1e-5f) break;
            }
            var f123 = runtime.Suns.FirstOrDefault(s => s.Id == t123.Id);
            Check("produced_123_grows_from_1.968_to_4.92_per_tick", growthOk123 && f123.Id != 0 && MathF.Abs(f123.Scale - 4.92f) < 1e-5f,
                $"growthTicks={growthTicks123} finalScale={Fmt(f123.Scale)} expected=4.92 maxSeen={Fmt(max123)} grounded={f123.Grounded}");
            SyncSuns(scene); await Frames(2); SyncSuns(scene);
            var view123 = f123.Id != 0 ? SunViews(scene)[f123.Id] as SunSprite : null;
            Check("real_2-7_sun_sprite_value123_scale_4.92",
                view123?.Player != null && MathF.Abs(view123.Player.Scale.X - 4.92f) < 1e-5f && MathF.Abs(view123.Player.Scale.Y - 4.92f) < 1e-5f,
                $"spriteScale={view123?.Player?.Scale.X} expected=4.92 (Sun.reanim base bbox ~141x141 px at scale 1 → ~694x696 px at 4.92; wider/taller than the 800x600 viewport so outer rays clip)");
            await CaptureAsync("04_real_2-7_sun123_final.png",
                "real 2-7 battle: produced value 123 sun at scale 4.92 (largest, intentionally huge; clipped by 800x600 viewport)");

            // --- collected flight: clamp(dist*.05,.5,1)*S(value) every tick, real SunSprite views
            foreach (var value in new[] { 15, 25, 50, 123 })
            {
                tokens.Clear();
                SyncSuns(scene); await Frames(1); SyncSuns(scene);
                runtime.SpawnSun(value, 300f, 430f);
                SyncSuns(scene); await Frames(1); SyncSuns(scene);
                var token = runtime.Suns.Single();
                var sv = SunViews(scene)[token.Id] as SunSprite;
                var oracleS = OracleScale(value);
                Check($"standing_value_{value}_sprite_scale_{Fmt(oracleS)}",
                    sv?.Player != null && MathF.Abs(sv.Player.Scale.X - oracleS) < 1e-5f,
                    $"spriteScale={sv?.Player?.Scale.X} expected={oracleS}");
                var before = runtime.Sun;
                var clicked = runtime.CollectSunAt(new Vector2(token.X, token.Y));
                var flightTicks = 0; var scaleOk = true; var posOk = true; var paid = false;
                var firstScale = -1f; var lastScale = -1f; var minSeen = float.MaxValue; string mismatch = "";
                while (flightTicks++ < 400)
                {
                    runtime.Step();
                    SyncSuns(scene);
                    var cur = runtime.Suns.FirstOrDefault(s => s.Id == token.Id);
                    if (cur.Id == 0) { paid = runtime.Sun == before + value; break; }
                    var view = SunViews(scene)[token.Id] as SunSprite;
                    if (view?.Player == null) { scaleOk = false; mismatch = "no view"; break; }
                    // R79 REVIEW15-MECH-01: collected scale uses the tick's pre-move mCollectionDistance
                    // saved on the token, not the post-move token position relative to target.
                    var distance = cur.CollectionDistance;
                    var expected = Math.Clamp(distance * 0.05f, 0.5f, 1f) * oracleS;
                    var actual = view.Player.Scale.X;
                    if (MathF.Abs(actual - expected) > 1e-4f) { scaleOk = false; mismatch = $"tick{flightTicks} dist={Fmt(distance)} actual={Fmt(actual)} expected={Fmt(expected)}"; }
                    if (MathF.Abs(view.Position.X - cur.X) > 1e-3f || MathF.Abs(view.Position.Y - cur.Y) > 1e-3f) posOk = false;
                    if (firstScale < 0) firstScale = actual;
                    if (actual < minSeen) minSeen = actual;
                    lastScale = actual;
                }
                Check($"collected_value_{value}_real_flight_scale_is_clamp_dist*.05*.5_1_times_S",
                    clicked && scaleOk && posOk && paid,
                    $"clicked={clicked} ticks={flightTicks} firstScale={Fmt(firstScale)} minSeen={Fmt(minSeen)} lastScale={Fmt(lastScale)} payout={runtime.Sun - before} expectedPayout={value} {mismatch}");
            }
        }
        finally
        {
            scene.QueueFree();
            await Frames(3);
        }
    }

    // ------------------------------------------------------------------ real 2-9 seed bank
    private async Task Test29Async()
    {
        var (scene, runtime) = await NewSceneAsync("v2_9", "2-9", 19);
        try
        {
            var guard = 0;
            while (runtime.Phase == LevelPhase.Intro && guard++ < 50000) runtime.Step();
            string[] picks = { "FUME_SHROOM", "GRAVE_BUSTER", "DOOM_SHROOM", "SUN_SHROOM", "PUFF_SHROOM", "SCAREDY_SHROOM" };
            var battle = await ToBattleAsync(runtime, picks);
            var cardIds = runtime.BattleCards.Select(c => c.SeedId).ToArray();
            Check("real_2-9_battle_with_fume_grave_doom", battle && new[] { "FUME_SHROOM", "GRAVE_BUSTER", "DOOM_SHROOM" }.All(p => cardIds.Contains(p)),
                $"phase={runtime.Phase} cards=[{string.Join(",", cardIds)}]");
            if (!battle) return;
            FreezeBattle(runtime);
            runtime.Step();
            await Frames(2);
            SyncSuns(scene);
            CheckLiveCardLayout(scene, "2-9", "FUME_SHROOM", 0, 5, 48, 48);
            CheckLiveCardLayout(scene, "2-9", "GRAVE_BUSTER", 2, 8, 48, 48);
            CheckLiveCardLayout(scene, "2-9", "DOOM_SHROOM", 0, 5, 48, 48);
            await CaptureAsync("05_real_2-9_battle_seedbank_fume_grave_doom.png",
                "real LevelScene 2-9 battle seed bank: FUME, GRAVE, DOOM, SUN, PUFF, SCAREDY");
        }
        finally
        {
            scene.QueueFree();
            await Frames(3);
        }
    }

    // ------------------------------------------------------------------ windowed pixel bbox of SunSprite
    private async Task TestRenderedSunBoundsAsync()
    {
        var backdrop = new ColorRect
        {
            Name = "R60SunBoundsBackdrop", Color = new Color(0f, 0f, 0f, 1f), Position = Vector2.Zero,
            Size = new Vector2(800f, 600f), ZIndex = 3000, MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(backdrop);
        var layer = new Node2D { Name = "R60SunBoundsLayer", ZIndex = 3001 };
        AddChild(layer);
        var definition = _assets.Reanim("Sun") ?? throw new Exception("Sun reanim definition missing");
        var specs = new[] { (Value: 15, Scale: 0.5f, X: 110f), (Value: 25, Scale: 1.0f, X: 300f), (Value: 50, Scale: 2.0f, X: 560f) };
        var views = new List<(int Value, float ExpectedScale, float X, SunSprite View)>();
        for (var i = 0; i < specs.Length; i++)
        {
            var spec = specs[i];
            var view = new SunSprite { Name = "R60BoundsSun" + spec.Value };
            layer.AddChild(view);
            view.Configure(definition);
            view.Apply(new SunToken(9900 + i, spec.X, 300f, 300f, 0f, spec.Value, 0, false, false, 0f, spec.Scale, false, true, 0),
                new Vector2(45f, 30f));
            views.Add((spec.Value, spec.Scale, spec.X, view));
        }
        await Frames(3);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_outDir, "06_window_flat_sun_15_25_50.png");
        await CaptureAsync("06_window_flat_sun_15_25_50.png", "real SunSprite (Sun.reanim anim_all frame0) on flat black: value15 .5 | value25 1.0 | value50 2.0");
        var measured = new Dictionary<int, (int W, int H, float L, float T, float R, float B)>();
        image = GetViewport().GetTexture().GetImage();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var ranges = new[] { (15, 0, 195), (25, 195, 420), (50, 420, 800) };
        foreach (var (value, x0, x1) in ranges)
        {
            var minX = 9999; var maxX = -1; var minY = 9999; var maxY = -1;
            for (var y = 0; y < image.GetHeight(); y++)
                for (var x = x0; x < x1; x++)
                {
                    var c = image.GetPixel(x, y);
                    if (MathF.Max(c.R, MathF.Max(c.G, c.B)) <= 0.06f) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            if (maxX < 0) { Check($"rendered_bbox_value_{value}", false, "no pixels found"); continue; }
            measured[value] = (maxX - minX + 1, maxY - minY + 1, minX, minY, maxX, maxY);
            Log($"PIXEL_BBOX value={value} visible={maxX - minX + 1}x{maxY - minY + 1} x=[{minX}..{maxX}] y=[{minY}..{maxY}] expectedScale={Fmt(specs.First(s => s.Value == value).Scale)} spriteNodeScale={Fmt(views.First(v => v.Value == value).View.Player?.Scale.X ?? -1)}");
        }
        if (measured.ContainsKey(15) && measured.ContainsKey(25) && measured.ContainsKey(50))
        {
            var w15 = measured[15].W; var w25 = measured[25].W; var w50 = measured[50].W;
            var h15 = measured[15].H; var h25 = measured[25].H; var h50 = measured[50].H;
            Check("window_pixels_15_is_about_half_of_25", w15 < w25 * 0.58f && w15 > w25 * 0.42f && h15 < h25 * 0.58f && h15 > h25 * 0.42f,
                $"w15={w15} w25={w25} ratio={Fmt(w15 / (float)w25)} | h15={h15} h25={h25} ratio={Fmt(h15 / (float)h25)}");
            Check("window_pixels_50_is_about_twice_25", w50 > w25 * 1.8f && w50 < w25 * 2.2f && h50 > h25 * 1.8f && h50 < h25 * 2.2f,
                $"w25={w25} w50={w50} ratio={Fmt(w50 / (float)w25)} | h25={h25} h50={h50} ratio={Fmt(h50 / (float)h25)}");
        }
        layer.QueueFree(); backdrop.QueueFree();
        await Frames(2);
    }
}
