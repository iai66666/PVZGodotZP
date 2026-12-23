using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r141 4-4 magic taco acceptance probe. Runs the real LevelScene on a synthetic taco reward
/// (an implemented v3 level whose in-memory definition only gets Reward=new { Kind="taco" } and
/// NextLevel="4-5"; no shipped JSON is edited) then the real StoreScreenOverlay intro 601:
///   * COIN_TACO drop (80x80 Taco.png at coin origin, pickup +40,-20, collect centre +40,+40)
///   * tap2-only collect sound, 600-tick white fade, Won
///   * AwardScreen FOUND_TACO/TACO/TACO_DESCRIPTION + Taco.png at (360,160), CONTINUE button
///   * persisted profile: Level 35, NeedsMagicTacoReward=true, target 35, no seed unlock
///   * CONTINUE -> store SetupForIntro(601), 601..606 dialogue, 606 opens hatch, 603 clears
///     flag + saves + COIN_DIAMOND from (80,520) vel (0,-5), age 80 auto-collect, +100 coins
///   * store close -> AwardScreen next-level route recorded as 4-5
///   * replay of 601 does not pay a second diamond
///   * GameSelector recovery: flag true + level 35, Adventure press after its 450-tick start
///     animation opens store 601 and closing requests RequestBattle("4-5").
/// Run (real window recommended for captures):
///   godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/R141TacoRewardProbe.tscn --lang=en
/// </summary>
public partial class R141TacoRewardProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const string TacoSha256 = "90C625B6BE15C31B3E4FA14CFC87FD7FB8CC1118DBF29EAE23B01DC9541646EF";
    private string _outDir = "work/w4-research/taco-reward-r141/probe";
    private string _tag = "r141-taco";
    private string _lang = "en";
    private int _passed;
    private int _failed;
    private bool _canCapture;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        Engine.TimeScale = 0.0;
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--lang=", StringComparison.Ordinal)) _lang = arg[7..];
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        _canCapture = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        GD.Print($"R141 TACO PROBE start display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} lang={_lang} out={_outDir} capture={_canCapture}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R141 TACO PASS " : "R141 TACO FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static T Fld<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        return (T)f.GetValue(o)!;
    }

    private static void SetFld(object o, string name, object? value)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        f.SetValue(o, value);
    }

    private static object? CallInstance(object target, string method, params object?[] args)
    {
        var m = target.GetType().GetMethod(method, Flags) ?? throw new Exception("missing method " + method);
        return m.Invoke(target, args);
    }

    private static object? CallStatic(Type type, string method, params object?[] args)
    {
        var m = type.GetMethod(method, Flags) ?? throw new Exception("missing static method " + method);
        return m.Invoke(null, args);
    }

    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void PushMouseMove(Vector2 pos)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = pos, GlobalPosition = pos, Relative = pos - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = pos;
    }

    private async Task Click(Vector2 pos)
    {
        PushMouseMove(pos);
        await Frames(1);
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await Frames(1);
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await Frames(1);
    }

    private async Task<Image?> Capture(string name)
    {
        if (!_canCapture) return null;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null)
        {
            Check("capture " + name, false, "null viewport image");
            return null;
        }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), path + " " + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private static float ColorDelta(Color a, Color b) =>
        MathF.Max(MathF.Abs(a.R - b.R), MathF.Max(MathF.Abs(a.G - b.G), MathF.Max(MathF.Abs(a.B - b.B), MathF.Abs(a.A - b.A))));

    // ---------------------------------------------------------------- profile helpers

    private string ProfilePath => Path.Combine(_outDir, "profiles", _tag + "_profile.json");
    private string SelectorProfilePath => Path.Combine(_outDir, "profiles", _tag + "_selector_profile.json");

    private UserProfile CreateProfileAt(string path, int level, bool finished, int coins, bool needsTaco, int tacoTarget,
        IEnumerable<string>? unlocks = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path)) File.Delete(path);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var profile = UserProfileStore.LoadOrCreate(newProfileName: "TacoR141");
        profile.Name = "TacoR141";
        profile.Level = level;
        profile.AdventureFinished = finished;
        profile.Coins = coins;
        profile.CoinsEarnedTotal = coins;
        profile.Purchases = 0;
        profile.Unlocks = unlocks?.ToList() ?? new List<string>();
        profile.NeedsMagicTacoReward = needsTaco;
        profile.MagicTacoRewardLevel = tacoTarget;
        profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        UserProfileStore.SetLanguage(profile, _lang);
        UserProfileStore.Save(profile);
        return UserProfileStore.LoadOrCreate();
    }

    private static UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.LoadOrCreate();
    }

    // ---------------------------------------------------------------- scene helpers

    private static void ConfirmChooser(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null,
            new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<bool> PumpToBattle(LevelScene scene, LevelRuntime rt)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(0, rt.ChooserRequiredCount)).ToArray();
                ConfirmChooser(scene, picks);
                continue;
            }
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase)
                typeof(LevelRuntime).GetMethod("DevSkipDaveToIdle", Flags)?.Invoke(rt, null);
        }
        await Frames(2);
        return rt.Phase == LevelPhase.Battle;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootLevel(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        return (scene, rt);
    }

    private static string AwardTitleOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(CallStatic(typeof(LevelScene), "AwardTitleFor", Fld<LevelLocalization>(lv, "_loc"), r) ?? string.Empty);
    private static string AwardNameOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(CallStatic(typeof(LevelScene), "AwardItemNameFor", Fld<LevelLocalization>(lv, "_loc"), r) ?? string.Empty);
    private static string AwardDescOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(CallStatic(typeof(LevelScene), "AwardItemDescriptionFor", Fld<LevelLocalization>(lv, "_loc"), r) ?? string.Empty);
    private static string AwardButtonOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(CallStatic(typeof(LevelScene), "AwardNextLevelLabelFor", Fld<LevelLocalization>(lv, "_loc"), r) ?? string.Empty);

    /// <summary>Creates a real StoreScreenOverlay with the same bundle the Award store path uses.</summary>
    private async Task<StoreScreenOverlay> SpawnStoreOverlay(Node parent, LevelScene? scene, UserProfile profile)
    {
        StartupAssets bundle; StartupLocalization startupLoc;
        if (scene != null)
        {
            var assets = Fld<LevelAssets>(scene, "_assets");
            bundle = assets.Localization.StartupBundle!;
            startupLoc = assets.Localization.Startup!;
        }
        else
        {
            throw new Exception("selector test uses its own menu instance");
        }
        var overlay = new StoreScreenOverlay
        {
            Name = "ReplayTacoStore",
            Assets = bundle,
            Localization = startupLoc,
            Profile = profile,
            IntroDialogue = true,
            IntroDialogIndex = TacoRewardRules.StoreIntroDialog,
        };
        parent.AddChild(overlay);
        await Frames(2);
        return overlay;
    }

    /// <summary>Drive an intro store to the first dialogue line (Dave anim_enter takes ~75 ticks).</summary>
    private static void TickToFirstDialog(StoreScreenOverlay overlay)
    {
        for (var i = 0; i < 40 && overlay.DaveMessageIndex < 0; i++)
            overlay.DevAdvanceTicks(10);
    }

    /// <summary>Advance click-to-continue lines until target message index (or the dialogue ends).</summary>
    private static void AdvanceToMessage(StoreScreenOverlay overlay, int target)
    {
        var guard = 0;
        while (overlay.DaveMessageIndex >= 0 && overlay.DaveMessageIndex < target && overlay.BubbleClickToContinue && guard++ < 20)
            overlay.AdvanceStoreDaveDialogue();
    }

    // ---------------------------------------------------------------- phase 1: award flow

    private async Task RunAwardFlowAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var baseUnlocks = data.GetLevel(24).Definition.SeedBank.Chooser?.Pool.ToList() ?? new List<string>();
        var profile = CreateProfileAt(ProfilePath, 34, false, 0, false, 0, baseUnlocks);
        GD.Print($"R141 TACO phase1 profile={ProfilePath} level={profile.Level} unlocks={profile.Unlocks.Count} lang={_lang}");
        var (scene, rt) = await BootLevel("3-4");
        try
        {
            var definition = Fld<LevelDefinition>(scene, "_definition");
            var assets = Fld<LevelAssets>(scene, "_assets");
            var loc = Fld<LevelLocalization>(scene, "_loc");
            var zh = _lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            Check("active locale is the requested one", loc.IsChinese == zh, $"chinese={loc.IsChinese} lang={_lang}");

            // ---- native asset + locale checks (real LevelLocalization / LevelAssets)
            var tacoTex = assets.TextureLocalized("Taco.png");
            Check("startup_slice Taco.png loads as 80x80 via LevelAssets.TextureLocalized",
                tacoTex != null && tacoTex.GetWidth() == 80 && tacoTex.GetHeight() == 80,
                tacoTex == null ? "null" : tacoTex.GetWidth() + "x" + tacoTex.GetHeight());
            var tacoPath = Path.Combine(assets.AssetRoot, "images", "Taco.png");
            var bytes = File.Exists(tacoPath) ? File.ReadAllBytes(tacoPath) : Array.Empty<byte>();
            var sha = Convert.ToHexString(SHA256.HashData(bytes));
            Check("Taco.png is the native EN 1.0.0.1051 asset (8080 bytes, sha256 90C6...46EF)",
                bytes.Length == 8080 && sha == TacoSha256 && (File.GetLastWriteTimeUtc(tacoPath).Year > 2000),
                $"path={tacoPath} bytes={bytes.Length} sha={sha}");
            var wantTitle = zh ? "你发现了一个玉米卷！" : "You found a taco!";
            var wantName = zh ? "玉米卷" : "Taco";
            var wantDesc = zh ? "你准备拿这个玉米卷做什么呢？" : "What are you going to do with a taco?";
            var wantButton = zh ? "继续" : "Continue";
            Check("LevelLocalization resolves FOUND_TACO", loc.Text("FOUND_TACO", "") == wantTitle, $"value='{loc.Text("FOUND_TACO", "")}'");
            Check("LevelLocalization resolves TACO", loc.Text("TACO", "") == wantName, $"value='{loc.Text("TACO", "")}'");
            Check("LevelLocalization resolves TACO_DESCRIPTION", loc.Text("TACO_DESCRIPTION", "") == wantDesc, $"value='{loc.Text("TACO_DESCRIPTION", "")}'");
            Check("LevelLocalization resolves CONTINUE_BUTTON", loc.Text("CONTINUE_BUTTON", "") == wantButton, $"value='{loc.Text("CONTINUE_BUTTON", "")}'");

            // ---- synthetic 4-4 reward on a real, implemented v3 level (only data changes in memory)
            var originalKind = definition.Reward?.EffectiveKind;
            definition.NextLevel = "4-5";
            definition.Reward = new LevelRewardDefinition { Kind = "taco" };
            var next = data.GetLevel(35).Definition;
            Check("synthetic taco reward installed on 3-4 with NextLevel=4-5 (4-4.json untouched)",
                definition.Id == "3-4" && definition.Reward.EffectiveKind == "taco" && next.Id == "4-5" && next.Index == 35 &&
                ReferenceEquals(rt.Definition.Reward, definition.Reward),
                $"id={definition.Id} was={originalKind} next={definition.NextLevel} nextIndex={next.Index}");
            var reward = definition.Reward;
            Check("taco defaults: Taco.png @ y160, FOUND_TACO/TACO/TACO_DESCRIPTION, CONTINUE/openStore/601, no seed",
                reward.EffectiveDropTexture == "Taco.png" && reward.EffectiveDropScale == 1f &&
                reward.EffectiveDropOffsetX == 40f && reward.EffectiveDropOffsetY == 40f &&
                reward.EffectiveDropPickupEffect == "award_pickup_arrow" && reward.EffectiveDropPickupOffsetX == 40f &&
                reward.EffectiveDropPickupOffsetY == -20f && reward.EffectiveDropCollectCenterX == 40f &&
                reward.EffectiveDropCollectCenterY == 40f && reward.EffectiveAwardArt == "Taco.png" &&
                reward.EffectiveAwardArtY == 160f && reward.EffectiveAwardTitleKey == "FOUND_TACO" &&
                reward.EffectiveAwardNameKey == "TACO" && reward.EffectiveAwardDescriptionKey == "TACO_DESCRIPTION" &&
                reward.EffectiveAwardButtonLabelKey == "CONTINUE_BUTTON" && reward.EffectiveAwardAction == "openStore" &&
                reward.EffectiveAwardStoreIntro == 601 && reward.GetUnlockIds().Count == 0 && reward.Seeds.Count == 0,
                $"kind={reward.EffectiveKind} drop={reward.EffectiveDropTexture} art={reward.EffectiveAwardArt}@{reward.EffectiveAwardArtY} intro={reward.EffectiveAwardStoreIntro}");

            var battle = await PumpToBattle(scene, rt);
            Check("synthetic taco level reaches real Battle via its normal chooser/intro/ready flow",
                battle && rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} wave={rt.WaveIndex}/{rt.WaveCount}");

            // ---- COIN_TACO drop
            var started = rt.StartLevelAwardForTest(400f, 240f);
            Check("StartLevelAwardForTest spawns the level-award drop: kind=taco, no seed id, active",
                started && rt.LevelAwardActive && rt.LevelAwardKind == "taco" && rt.LevelAwardSeedId.Length == 0 &&
                ReferenceEquals(rt.LevelAwardReward, reward),
                $"started={started} kind={rt.LevelAwardKind} seed='{rt.LevelAwardSeedId}'");
            var landSteps = 0;
            while (!rt.LevelAwardLanded && landSteps++ < 800) rt.Step();
            var lx = rt.LevelAwardX; var ly = rt.LevelAwardY;
            var vis = (Rect2)CallInstance(scene, "LevelAwardVisualRect")!;
            var pick = (Vector2)CallStatic(typeof(LevelScene), "LevelAwardPickupOrigin", lx, ly, reward)!;
            var centre = (Vector2)CallStatic(typeof(LevelScene), "LevelAwardCollectCenter", lx, ly, reward)!;
            Check("landed COIN_TACO: 80x80 Taco.png at coin origin (visual centre +40,+40, scale 1)",
                rt.LevelAwardLanded && MathF.Abs(vis.Position.X - lx) < 0.01f && MathF.Abs(vis.Position.Y - ly) < 0.01f &&
                MathF.Abs(vis.Size.X - 80f) < 0.01f && MathF.Abs(vis.Size.Y - 80f) < 0.01f,
                $"steps={landSteps} coin=({F(lx)},{F(ly)}) rect={vis}");
            Check("taco pickup anchor = coin+(40,-20); collect centre = coin+(40,40)",
                pick == new Vector2(lx + 40f, ly - 20f) && centre == new Vector2(lx + 40f, ly + 40f),
                $"pickup={pick} centre={centre}");
            await Capture("01_taco_coin_landed");

            // ---- collect: tap2 only
            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var cuesBefore = audio.CueLog.Count;
            var collected = rt.CollectLevelAward();
            var collectCues = audio.CueLog.Skip(cuesBefore).ToList();
            Check("CollectLevelAward: tap2.ogg only, no seedlift.ogg (Coin.cpp 1203-1206 first-time level 34)",
                collected && rt.LevelAwardCollecting && collectCues.Count(c => c == "sfx:tap2.ogg") == 1 &&
                !collectCues.Contains("sfx:seedlift.ogg"),
                $"collected={collected} cues=[{string.Join(",", collectCues)}]");
            var wonTick = -1;
            for (var t = 1; t <= 600; t++)
            {
                rt.Step();
                if (t == 300) { /* lightfill at fade tick 300 */ }
                if (rt.Phase == LevelPhase.Won) { wonTick = t; break; }
            }
            Check("white 600-tick FadeOutLevel completes -> Phase.Won",
                wonTick == 600 && rt.Phase == LevelPhase.Won && !reward.IsBlackFade && reward.EffectiveAwardMusic == "zen_garden",
                $"wonTick={wonTick} phase={rt.Phase}");
            await Frames(6);

            var saved = ReadProfile(ProfilePath);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            var nextId = Fld<string>(scene, "_awardNextLevelId");
            Check("completion persists profile.Level 34->35, next=4-5; no seed unlock added",
                persisted && savedLevel == 35 && nextId == "4-5" && saved.Level == 35 &&
                saved.Unlocks.SequenceEqual(profile.Unlocks, StringComparer.OrdinalIgnoreCase),
                $"persisted={persisted} savedLevel={savedLevel} next='{nextId}' unlocks={saved.Unlocks.Count}/{profile.Unlocks.Count}");
            Check("4-4 taco completion sets mNeedsMagicTacoReward + target ordinal 35 (not finished adventure)",
                saved.NeedsMagicTacoReward && saved.MagicTacoRewardLevel == 35 && !saved.AdventureFinished,
                $"flag={saved.NeedsMagicTacoReward} target={saved.MagicTacoRewardLevel} finished={saved.AdventureFinished}");
            var coinsBeforeStore = saved.Coins;
            var earnedBeforeStore = saved.CoinsEarnedTotal;
            GD.Print($"R141 TACO after win: level={saved.Level} flag={saved.NeedsMagicTacoReward} target={saved.MagicTacoRewardLevel} coins={coinsBeforeStore} earned={earnedBeforeStore}");

            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            var screenLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
            var fadeLayer = scene.GetType().GetField("_awardScreenFadeLayer", Flags)!.GetValue(scene) as CanvasItem;
            Check("AwardScreen ready: screen layer visible, fade hidden at tick>=180",
                rt.Phase == LevelPhase.Won && rt.AwardScreenTicks >= 180 && screenLayer?.Visible == true && fadeLayer?.Visible == false,
                $"ticks={rt.AwardScreenTicks} layer={screenLayer?.Visible} fade={fadeLayer?.Visible}");
            var title = AwardTitleOf(scene, reward);
            var name = AwardNameOf(scene, reward);
            var desc = AwardDescOf(scene, reward);
            var button = AwardButtonOf(scene, reward);
            Check("AwardScreen taco strings: FOUND_TACO/TACO/TACO_DESCRIPTION + CONTINUE_BUTTON",
                title == wantTitle && name == wantName && desc == wantDesc && button == wantButton,
                $"title='{title}' name='{name}' desc='{desc}' button='{button}'");
            await Capture("02_taco_award_screen_" + _lang);
            var awardShot = await Capture("02b_taco_award_screen_check_" + _lang);
            if (awardShot != null && tacoTex != null)
            {
                var texImg = tacoTex.GetImage();
                if (texImg.GetFormat() != Image.Format.Rgba8) texImg.Convert(Image.Format.Rgba8);
                var opaque = 0; var matched = 0; var bad = 0;
                for (var y = 0; y < 80; y++)
                    for (var x = 0; x < 80; x++)
                    {
                        if (texImg.GetPixel(x, y).A < 0.99f) continue;
                        opaque++;
                        if (ColorDelta(awardShot.GetPixel(360 + x, 160 + y), texImg.GetPixel(x, y)) <= 0.02f) matched++;
                        else bad++;
                    }
                Check("AwardScreen draws Taco.png 1:1 at x=360 (centred 400-40), y=160 and matches source pixels",
                    opaque >= 100 && matched == opaque && bad == 0,
                    $"opaque={opaque} matched={matched} bad={bad}");
            }

            // ---- CONTINUE -> store intro 601 (real click on the real primary button)
            SetFld(scene, "_selfTest", true); // route is recorded, not executed (like r132)
            var primary = (Rect2)typeof(LevelScene).GetMethod("AwardPrimaryRectFor", Flags)!.Invoke(null, new object?[] { reward })!;
            Check("award primary rect at the original (324,500,156,42) with CONTINUE label",
                primary == new Rect2(324f, 500f, 156f, 42f), $"rect={primary}");
            await Click(primary.GetCenter());
            await Frames(4);
            var overlay = scene.AwardStoreOverlay;
            Check("AwardScreen CONTINUE opens the real StoreScreenOverlay in intro mode (not a direct next-level route)",
                scene.IsAwardStoreOpen && overlay != null && GodotObject.IsInstanceValid(overlay) &&
                overlay.Name == "AwardStoreOverlay" && overlay.IntroMode && overlay.IntroDialogIndex == 601 &&
                overlay.Profile.Level == 35 && overlay.Profile.NeedsMagicTacoReward &&
                !Fld<bool>(scene, "_awardNextLevelRequested"),
                $"open={scene.IsAwardStoreOpen} overlay={(overlay == null ? "null" : overlay.Name)} intro={overlay?.IntroDialogIndex} nextRequested={Fld<bool>(scene, "_awardNextLevelRequested")}");
            if (overlay == null) return;
            Check("store 601 opens with hatch closed, buttons locked, Dave entering, no message yet",
                overlay.IntroMode && !overlay.HatchOpen && overlay.StoreDaveButtonsLocked && !overlay.IsInteractive &&
                overlay.StoreDavePhase == "Entering" && overlay.StoreDaveAnimation == "anim_enter" &&
                overlay.DaveMessageIndex == -1 && !overlay.BubbleClickToContinue && overlay.StoreDaveDialogueTrace.Count == 0,
                $"hatch={overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked} phase={overlay.StoreDavePhase} msg={overlay.DaveMessageIndex}");

            overlay.DevAdvanceTicks(200);
            var raw601 = overlay.DaveMessageRaw;
            Check("store 601 after anim_enter: CRAZY_DAVE_601 bubble (click-to-continue), hatch still closed",
                overlay.DaveMessageIndex == 601 && overlay.BubbleClickToContinue && overlay.StoreDavePhase == "Talking" &&
                raw601.Contains(zh ? "魔法零件" : "MAGIC TACO", StringComparison.Ordinal) &&
                !overlay.HatchOpen && overlay.StoreDaveButtonsLocked && !overlay.IsInteractive,
                $"msg={overlay.DaveMessageIndex} raw='{raw601}' hatch={overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked}");
            await Capture("03_store_601_" + _lang);

            overlay.AdvanceStoreDaveDialogue();
            Check("602 keeps the flag and has not spawned any coin yet",
                overlay.DaveMessageIndex == 602 && overlay.Profile.NeedsMagicTacoReward &&
                !overlay.TacoDiamondActive && overlay.TacoDiamondPaidCount == 0 && ReadProfile(ProfilePath).NeedsMagicTacoReward,
                $"msg={overlay.DaveMessageIndex} flag={overlay.Profile.NeedsMagicTacoReward} diamond={overlay.TacoDiamondActive}");
            overlay.AdvanceStoreDaveDialogue();
            var disk603 = ReadProfile(ProfilePath);
            Check("603 clears NeedsMagicTacoReward + target, persists immediately; profile coins not yet credited",
                overlay.DaveMessageIndex == 603 && !overlay.Profile.NeedsMagicTacoReward && overlay.Profile.MagicTacoRewardLevel == 0 &&
                !disk603.NeedsMagicTacoReward && disk603.MagicTacoRewardLevel == 0 && disk603.Coins == coinsBeforeStore &&
                overlay.TacoDiamondPaidCount == 0 && overlay.Profile.Coins == coinsBeforeStore,
                $"msg={overlay.DaveMessageIndex} flag={disk603.NeedsMagicTacoReward} target={disk603.MagicTacoRewardLevel} coins={disk603.Coins} before={coinsBeforeStore}");
            Check("603 spawns COIN_DIAMOND FROM_PRESENT at (80,520): adjusted pos (65,505), vel (0,-5), age 0",
                overlay.TacoDiamondActive && !overlay.TacoDiamondCollected && overlay.TacoDiamondAge == 0 &&
                overlay.TacoDiamondPosition == new Vector2(65f, 505f) && overlay.TacoDiamondScale == 1f &&
                overlay.TacoDiamondReanimReady && Fld<AudioStream?>(overlay, "_sndTacoDiamond") != null,
                $"active={overlay.TacoDiamondActive} pos={overlay.TacoDiamondPosition} age={overlay.TacoDiamondAge} reanim={overlay.TacoDiamondReanimReady}");

            overlay.AdvanceStoreDaveDialogue();
            overlay.AdvanceStoreDaveDialogue();
            overlay.AdvanceStoreDaveDialogue();
            Check("604..606 show 606 with hatch timer 150 and hatch open (StoreScreen.cpp 1104-1109)",
                overlay.DaveMessageIndex == 606 && overlay.HatchTicks == 150 && overlay.HatchOpen && overlay.StoreDaveButtonsLocked &&
                overlay.StoreDaveDialogueTrace.SequenceEqual(new[] { "601", "602", "603", "604", "605", "606" }),
                $"msg={overlay.DaveMessageIndex} hatchTicks={overlay.HatchTicks} open={overlay.HatchOpen} trace=[{string.Join(",", overlay.StoreDaveDialogueTrace)}]");
            overlay.AdvanceStoreDaveDialogue();
            Check("after 606 the next click ends the 601..606 dialogue (no CRAZY_DAVE_607): button unlock waits for hatch timer",
                overlay.DaveMessageIndex == -1 && !overlay.BubbleClickToContinue && overlay.HatchTicks > 0 &&
                overlay.StoreDaveButtonsLocked,
                $"msg={overlay.DaveMessageIndex} bubble={overlay.BubbleClickToContinue} hatch={overlay.HatchTicks} locked={overlay.StoreDaveButtonsLocked}");

            overlay.DevAdvanceTicks(60);
            var expectY60 = 505f - 100f * (1f - MathF.Pow(0.95f, 60f));
            Check("diamond FROM_PRESENT motion at age 60: pos follows 0.95 friction series, not collected yet",
                overlay.TacoDiamondAge == 60 && !overlay.TacoDiamondCollected &&
                MathF.Abs(overlay.TacoDiamondPosition.X - 65f) < 0.001f &&
                MathF.Abs(overlay.TacoDiamondPosition.Y - expectY60) < 0.05f && overlay.Profile.Coins == coinsBeforeStore,
                $"age={overlay.TacoDiamondAge} pos={overlay.TacoDiamondPosition} expectY={F(expectY60)} coins={overlay.Profile.Coins}");
            await Capture("04_store_603_diamond_flight");
            overlay.DevAdvanceTicks(20);
            Check("age 80 auto-Collect: collected, alpha drops to original 0.35 floor for this tick, still unpaid",
                overlay.TacoDiamondAge == 80 && overlay.TacoDiamondCollected && overlay.TacoDiamondActive &&
                MathF.Abs(overlay.TacoDiamondAlpha - 0.35f) < 0.001f && overlay.TacoDiamondPaidCount == 0 &&
                overlay.Profile.Coins == coinsBeforeStore,
                $"age={overlay.TacoDiamondAge} collected={overlay.TacoDiamondCollected} alpha={F(overlay.TacoDiamondAlpha)} paid={overlay.TacoDiamondPaidCount}");
            var flightTicks = 0;
            while (overlay.TacoDiamondActive && flightTicks++ < 500) overlay.DevAdvanceTicks(1);
            var paid = ReadProfile(ProfilePath);
            Check("Coin::ScoreCoin credits exactly one COIN_DIAMOND = +100 internal coins and persists it",
                !overlay.TacoDiamondActive && overlay.TacoDiamondPaidCount == 1 &&
                overlay.Profile.Coins == coinsBeforeStore + 100 && paid.Coins == coinsBeforeStore + 100 &&
                paid.CoinsEarnedTotal == earnedBeforeStore + 100 && overlay.State.Coins == paid.Coins,
                $"flightTicks={flightTicks} paid={overlay.TacoDiamondPaidCount} coins={paid.Coins} before={coinsBeforeStore} earned={paid.CoinsEarnedTotal}/{earnedBeforeStore}");
            overlay.DevAdvanceTicks(200);
            Check("after the hatch timer and dialogue end the store is interactive (buttons unlocked, hatch open)",
                overlay.HatchTicks == 0 && overlay.HatchOpen && !overlay.StoreDaveButtonsLocked && overlay.IsInteractive,
                $"ticks={overlay.StoreTimeTicks} hatch={overlay.HatchTicks}/{overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked} interactive={overlay.IsInteractive}");
            await Capture("05_store_diamond_scored_" + _lang);

            // ---- closing the store resumes the AwardScreen next-level route (4-5)
            await Click(StoreScreenOverlay.BackButtonRect.GetCenter());
            await Frames(4);
            Check("store close resumes AwardScreen route: nextRequested, next=4-5, savedLevel=35, overlay released",
                scene.AwardStoreOverlay == null && !scene.IsAwardStoreOpen && Fld<bool>(scene, "_awardNextLevelRequested") &&
                Fld<string>(scene, "_awardNextLevelId") == "4-5" && Fld<int>(scene, "_awardSavedLevel") == 35,
                $"open={scene.IsAwardStoreOpen} requested={Fld<bool>(scene, "_awardNextLevelRequested")} next='{Fld<string>(scene, "_awardNextLevelId")}' savedLevel={Fld<int>(scene, "_awardSavedLevel")}");
            var afterClose = ReadProfile(ProfilePath);
            Check("after close: flag stays cleared, diamond stays credited (no rollback by route persistence)",
                !afterClose.NeedsMagicTacoReward && afterClose.MagicTacoRewardLevel == 0 && afterClose.Coins == coinsBeforeStore + 100 &&
                afterClose.Level == 35,
                $"flag={afterClose.NeedsMagicTacoReward} target={afterClose.MagicTacoRewardLevel} coins={afterClose.Coins} level={afterClose.Level}");

            // ---- replay guard: a second 601 dialogue on the now-cleared profile pays nothing
            var replayProfile = ReadProfile(ProfilePath);
            var replay = await SpawnStoreOverlay(scene, scene, replayProfile);
            TickToFirstDialog(replay);
            AdvanceToMessage(replay, 603);
            Check("replayed 601..603 with NeedsMagicTacoReward=false is ignored: no coin, no credit, no flag change",
                replay.DaveMessageIndex == 603 && !replay.TacoDiamondActive && replay.TacoDiamondPaidCount == 0 &&
                replay.Profile.Coins == coinsBeforeStore + 100 && !replay.Profile.NeedsMagicTacoReward &&
                ReadProfile(ProfilePath).Coins == coinsBeforeStore + 100,
                $"msg={replay.DaveMessageIndex} active={replay.TacoDiamondActive} paid={replay.TacoDiamondPaidCount} coins={replay.Profile.Coins}");
            var replayHatch = replay.HatchTicks;
            replay.AdvanceStoreDaveDialogue();
            replay.AdvanceStoreDaveDialogue();
            replay.AdvanceStoreDaveDialogue();
            replay.DevAdvanceTicks(80);
            Check("replayed 606 still opens the hatch (no coin: age never starts) and remains unpaid",
                replay.DaveMessageIndex == 606 && replay.HatchTicks == 70 && replay.HatchOpen && replay.TacoDiamondAge == -1 &&
                replay.TacoDiamondPaidCount == 0 && replay.Profile.Coins == coinsBeforeStore + 100,
                $"msg={replay.DaveMessageIndex} hatch={replay.HatchTicks} age={replay.TacoDiamondAge} paid={replay.TacoDiamondPaidCount}");
            replay.QueueFree();
            await Frames(3);
        }
        finally
        {
            Engine.TimeScale = 0.0;
            if (GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(4); }
        }
    }

    // ---------------------------------------------------------------- phase 2: selector recovery

    private async Task RunSelectorRecoveryAsync()
    {
        var unlocks = GameDataLoader.LoadEmbedded().GetLevel(24).Definition.SeedBank.Chooser?.Pool.ToList() ?? new List<string>();
        // Legacy / hand-written flag without a target: normalisation targets the current next level.
        var legacyPath = Path.Combine(_outDir, "profiles", _tag + "_legacy_target_profile.json");
        var legacy = CreateProfileAt(legacyPath, 35, false, 0, true, 0, unlocks);
        Check("flag with target 0 normalises to the profile current Level (35); cleared flag drops target",
            legacy.NeedsMagicTacoReward && legacy.MagicTacoRewardLevel == 35 &&
            CreateProfileAt(legacyPath, 35, false, 0, false, 35, unlocks).MagicTacoRewardLevel == 0,
            $"legacyFlag={legacy.NeedsMagicTacoReward} legacyTarget={legacy.MagicTacoRewardLevel} clearedTarget={ReadProfile(legacyPath).MagicTacoRewardLevel}");
        CreateProfileAt(SelectorProfilePath, 35, false, 1000, true, 35, unlocks);
        OS.SetEnvironment("PVZ_PROFILE_PATH", SelectorProfilePath);
        GD.Print($"R141 TACO phase2 selector profile={SelectorProfilePath} level=35 flag=true target=35 coins=1000");
        Engine.TimeScale = 1.0;
        Engine.MaxFps = 60;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn") ?? throw new Exception("MainMenu.tscn missing");
        var menu = packed.Instantiate<SelectorMenuScreen>();
        AddChild(menu);
        var idleFrames = 0;
        while (idleFrames++ < 1800)
        {
            await Frames(1);
            if (menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle") break;
        }
        Check("real MainMenu reaches Idle with the Level 35 magic-taco profile",
            menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle",
            $"frames={idleFrames} phase={menu.GetType().GetField("_phase", Flags)?.GetValue(menu)}");
        var loaded = Fld<UserProfile>(menu, "_userProfile");
        Check("selector loaded persisted profile: Level 35, flag true, target 35",
            loaded.Level == 35 && loaded.NeedsMagicTacoReward && loaded.MagicTacoRewardLevel == 35 && loaded.Coins == 1000,
            $"level={loaded.Level} flag={loaded.NeedsMagicTacoReward} target={loaded.MagicTacoRewardLevel} coins={loaded.Coins}");

        // Drive the real GameSelector Adventure press; _Process advances its 450-tick start animation.
        var transition = StartupTransition.Instance;
        Check("autoload StartupTransition present and idle before Adventure start",
            transition != null && !transition.IsTransitioning && string.IsNullOrEmpty(transition.PendingLevelId),
            $"transition={(transition == null ? "null" : transition.IsTransitioning.ToString())} pending='{transition?.PendingLevelId}'");
        typeof(SelectorMenuScreen).GetMethod("OnAdventurePressed", Flags)!.Invoke(menu, null);
        StoreScreenOverlay? magic = null;
        var startFrames = 0;
        while (startFrames++ < 1200)
        {
            await Frames(1);
            var candidate = menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) as StoreScreenOverlay;
            if (candidate != null && GodotObject.IsInstanceValid(candidate)) { magic = candidate; break; }
        }
        Engine.TimeScale = 0.0;
        await Frames(2);
        Check("after the 450-tick Adventure start animation the selector opens the magic taco store intro 601",
            magic != null && magic.IntroMode && magic.IntroDialogIndex == 601 && magic.Name == "MagicTacoStoreOverlay" &&
            magic.Profile.Level == 35 && magic.Profile.NeedsMagicTacoReward && magic.DaveMessageIndex == -1,
            $"frames={startFrames} overlay={(magic == null ? "null" : magic.Name)} intro={magic?.IntroDialogIndex} msg={magic?.DaveMessageIndex} phase={menu.GetType().GetField("_phase", Flags)?.GetValue(menu)}");
        if (magic == null) return;
        Check("no immediate RequestBattle before the store closes",
            transition != null && !transition.IsTransitioning && string.IsNullOrEmpty(transition.PendingLevelId),
            $"transition={transition?.IsTransitioning} pending='{transition?.PendingLevelId}'");

        magic.DevAdvanceTicks(200);
        Check("selector store shows CRAZY_DAVE_601 (magic taco) with hatch closed and buttons locked",
            magic.DaveMessageIndex == 601 && magic.BubbleClickToContinue && !magic.HatchOpen && magic.StoreDaveButtonsLocked &&
            magic.DaveMessageRaw.Contains(_lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "魔法零件" : "MAGIC TACO", StringComparison.Ordinal),
            $"msg={magic.DaveMessageIndex} raw='{magic.DaveMessageRaw}' hatch={magic.HatchOpen} locked={magic.StoreDaveButtonsLocked}");
        await Capture("06_selector_taco_store_601_" + _lang);
        magic.AdvanceStoreDaveDialogue();
        magic.AdvanceStoreDaveDialogue();
        var disk603 = ReadProfile(SelectorProfilePath);
        Check("selector path 603: flag+target cleared+saved, diamond coin active, coins still 1000 until scored",
            magic.DaveMessageIndex == 603 && !disk603.NeedsMagicTacoReward && disk603.MagicTacoRewardLevel == 0 &&
            magic.TacoDiamondActive && magic.TacoDiamondAge == 0 && magic.Profile.Coins == 1000 &&
            magic.TacoDiamondPosition == new Vector2(65f, 505f),
            $"msg={magic.DaveMessageIndex} flag={disk603.NeedsMagicTacoReward} target={disk603.MagicTacoRewardLevel} active={magic.TacoDiamondActive} coins={disk603.Coins} pos={magic.TacoDiamondPosition}");
        magic.AdvanceStoreDaveDialogue();
        magic.AdvanceStoreDaveDialogue();
        magic.AdvanceStoreDaveDialogue();
        magic.AdvanceStoreDaveDialogue();
        var paidGuard = 0;
        while ((magic.TacoDiamondActive || magic.HatchTicks > 0 || !magic.IsInteractive) && paidGuard++ < 400)
            magic.DevAdvanceTicks(1);
        var paidProfile = ReadProfile(SelectorProfilePath);
        Check("selector path diamond scores once: +100 -> 1100 internal coins, persisted, store interactive",
            magic.TacoDiamondPaidCount == 1 && magic.Profile.Coins == 1100 && paidProfile.Coins == 1100 &&
            paidProfile.CoinsEarnedTotal == 1100 && magic.HatchOpen && magic.IsInteractive && magic.DaveMessageIndex == -1,
            $"paid={magic.TacoDiamondPaidCount} coins={paidProfile.Coins} earned={paidProfile.CoinsEarnedTotal} ticks={magic.StoreTimeTicks} interactive={magic.IsInteractive}");
        await Capture("07_selector_taco_store_scored_" + _lang);

        // Closing the store must now request RequestBattle for the next resolved level 4-5.
        await Click(StoreScreenOverlay.BackButtonRect.GetCenter());
        await Frames(4);
        var pending = transition?.PendingLevelId;
        Check("closing selector taco store requests RequestBattle(4-5) (recovery entry then enters 4-5)",
            menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) == null &&
            transition != null && transition.IsTransitioning && pending == "4-5" &&
            ReadProfile(SelectorProfilePath).Coins == 1100 && !ReadProfile(SelectorProfilePath).NeedsMagicTacoReward,
            $"overlayCleared={menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) == null} transitioning={transition?.IsTransitioning} pending='{pending}' coins={ReadProfile(SelectorProfilePath).Coins}");
        GD.Print($"R141 TACO selector route: pending={pending} transition={transition?.IsTransitioning}");
    }

    private async Task RunAsync()
    {
        try
        {
            await RunAwardFlowAsync();
            await RunSelectorRecoveryAsync();
        }
        catch (Exception exception)
        {
            Check("probe completed without exception", false, exception.ToString());
        }
        GD.Print($"R141 TACO SUMMARY pass={_passed} fail={_failed} tag={_tag} lang={_lang} out={_outDir}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
