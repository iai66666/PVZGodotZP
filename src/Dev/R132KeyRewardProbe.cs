using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r132 real-window acceptance probe for the original 3-4 COIN_CARKEYS award:
/// real final wave -> last zombie death -> car-key coin pop/bounce -> landed pickup effect ->
/// real click -> flight to (360,160) with scale 1.01..2.0 -> 600-tick white fade -> Won ->
/// Zen Garden AwardScreen with original background, 80x80 CarKeys art at (360,160), three
/// localized strings and Continue -> real store overlay at profile.Level 25 -> close store
/// advances to 3-5. Then a fresh real MainMenu shows its Store button and opens the store.
/// Both en and zh-Hans run via --lang=; Engine.TimeScale=0 gives explicit deterministic ticks.
/// </summary>
public partial class R132KeyRewardProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r132-carkey-shop-award/runs/probe";
    private string _tag = "r132";
    private string _lang = "en";
    private int _passed;
    private int _failed;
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
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R132 ABORT: a real window is required (do not pass --headless)");
            GetTree().Quit(2);
            return;
        }
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R132 PASS " : "R132 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static T Fld<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Flags);
        if (f == null) throw new Exception("missing field " + name);
        return (T)f.GetValue(o)!;
    }

    private static void SetFld(object o, string name, object? value)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        f.SetValue(o, value);
    }

    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task WaitFrames(Node node, int n)
    {
        for (var i = 0; i < n; i++) await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Frames(int n) => await WaitFrames(this, n);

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

    private string ProfilePath => Path.Combine(_outDir, "profiles", _tag + "_profile.json");

    private string CreateProfile(IEnumerable<string> unlocks) => CreateProfileAt(ProfilePath, 24, unlocks);

    private string CreateProfileAt(string path, int level, IEnumerable<string> unlocks)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path)) File.Delete(path);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var profile = UserProfileStore.LoadOrCreate(newProfileName: "R132");
        profile.Name = "R132Key";
        profile.Level = level;
        profile.AdventureFinished = false;
        profile.Coins = 0;
        profile.CoinsEarnedTotal = 0;
        profile.Purchases = 0;
        profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        profile.Unlocks = unlocks.ToList();
        UserProfileStore.SetLanguage(profile, _lang);
        UserProfileStore.Save(profile);
        return path;
    }

    private static UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.GetCurrentProfile() ?? UserProfileStore.LoadOrCreate();
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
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
                ConfirmThroughScene(scene, picks);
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
        (string)(typeof(LevelScene).GetMethod("AwardTitleFor", Flags)!.Invoke(null,
            new object?[] { Fld<LevelLocalization>(lv, "_loc"), r }) ?? string.Empty);

    private static string AwardNameOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(typeof(LevelScene).GetMethod("AwardItemNameFor", Flags)!.Invoke(null,
            new object?[] { Fld<LevelLocalization>(lv, "_loc"), r }) ?? string.Empty);

    private static string AwardDescOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(typeof(LevelScene).GetMethod("AwardItemDescriptionFor", Flags)!.Invoke(null,
            new object?[] { Fld<LevelLocalization>(lv, "_loc"), r }) ?? string.Empty);

    private static string AwardButtonOf(LevelScene lv, LevelRewardDefinition r) =>
        (string)(typeof(LevelScene).GetMethod("AwardNextLevelLabelFor", Flags)!.Invoke(null,
            new object?[] { Fld<LevelLocalization>(lv, "_loc"), r }) ?? string.Empty);

    private static Vector2 CallVec2(object? target, Type type, string method, params object?[] args)
    {
        var m = type.GetMethod(method, Flags) ?? throw new Exception("missing method " + method);
        return (Vector2)m.Invoke(target, args)!;
    }

    private static object? CallInstance(object target, string method, params object?[] args)
    {
        var types = args.Select(a => a?.GetType() ?? typeof(object)).ToArray();
        var m = target.GetType().GetMethod(method, Flags, null, types, null)
                ?? throw new Exception("missing instance method " + method);
        return m.Invoke(target, args);
    }

    private static float ColorDelta(Color a, Color b) =>
        MathF.Max(MathF.Abs(a.R - b.R), MathF.Max(MathF.Abs(a.G - b.G), MathF.Max(MathF.Abs(a.B - b.B), MathF.Abs(a.A - b.A))));

    private async Task RunAsync()
    {
        try
        {
            await RunKeyFlowAsync();
        }
        catch (Exception exception)
        {
            Check("probe completed without exception", false, exception.ToString());
        }
        GD.Print($"R132 SUMMARY pass={_passed} fail={_failed} tag={_tag} lang={_lang} out={_outDir}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task RunShovelRegressionAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(4).Definition;
        var unlocks = def.SeedBank.Seeds.ToList();
        var path = CreateProfileAt(Path.Combine(_outDir, "profiles", _tag + "_shovel_profile.json"), 4, unlocks);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var (scene, rt) = await BootLevel("1-4");
        try
        {
            var reward = rt.Definition.Reward ?? throw new Exception("1-4 shovel reward missing");
            Check("1-4 shovel regression: embedded reward defaults preserved alongside carKeys",
                reward.EffectiveKind == "shovel" && reward.EffectiveDropTexture == "Shovel_hi_res.png" &&
                reward.EffectiveDropScale == 0.5f && reward.EffectiveDropOffsetX == 38f && reward.EffectiveDropOffsetY == 42.5f &&
                reward.EffectiveDropPickupEffect == "award_pickup_arrow" && reward.EffectiveDropPickupOffsetY == -20f &&
                reward.EffectiveDropCollectCenterX == 40f && reward.EffectiveAwardArtY == 137f &&
                reward.EffectiveAwardButtonLabelKey == string.Empty && reward.EffectiveAwardAction == string.Empty &&
                reward.GetUnlockIds().SequenceEqual(new[] { "SHOVEL" }),
                $"kind={reward.EffectiveKind} scale={reward.EffectiveDropScale} artY={reward.EffectiveAwardArtY} unlock=[{string.Join(",", reward.GetUnlockIds())}]");
            var battle = await PumpToBattle(scene, rt);
            Check("1-4 shovel regression reaches real Battle", battle && rt.Phase == LevelPhase.Battle, $"phase={rt.Phase}");
            Check("1-4 shovel test award starts with kind shovel",
                rt.StartLevelAwardForTest(400f, 240f) && rt.LevelAwardKind == "shovel" && rt.LevelAwardSeedId.Length == 0,
                $"active={rt.LevelAwardActive} kind={rt.LevelAwardKind}");
            var landSteps = 0;
            while (!rt.LevelAwardLanded && landSteps++ < 800) rt.Step();
            var x = rt.LevelAwardX; var y = rt.LevelAwardY;
            var vis = (Rect2)CallInstance(scene, "LevelAwardVisualRect")!;
            var pick = CallVec2(null, typeof(LevelScene), "LevelAwardPickupOrigin", x, y, reward);
            var center = CallVec2(null, typeof(LevelScene), "LevelAwardCollectCenter", x, y, reward);
            Check("1-4 shovel geometry unchanged: 58x62.5 art at centre +38,+42.5; pickup +40,-20; collect centre +40,+40",
                rt.LevelAwardLanded && MathF.Abs(vis.Position.X - (x + 9f)) < 0.01f &&
                MathF.Abs(vis.Position.Y - (y + 11.25f)) < 0.01f && MathF.Abs(vis.Size.X - 58f) < 0.01f &&
                MathF.Abs(vis.Size.Y - 62.5f) < 0.01f && pick == new Vector2(x + 40f, y - 20f) &&
                center == new Vector2(x + 40f, y + 40f),
                $"steps={landSteps} coin=({F(x)},{F(y)}) rect={vis} pickup={pick} center={center}");
            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var collected = rt.CollectLevelAward();
            var steps = 0;
            while (rt.Phase == LevelPhase.Battle && steps++ < 700) rt.Step();
            await Frames(6);
            var saved = ReadProfile(path);
            var title = AwardTitleOf(scene, reward);
            var name = AwardNameOf(scene, reward);
            var desc = AwardDescOf(scene, reward);
            var button = AwardButtonOf(scene, reward);
            Check("1-4 shovel pickup completes at 600 ticks -> Won; profile Level 5 + SHOVEL added exactly once",
                collected && steps == 600 && rt.Phase == LevelPhase.Won &&
                Fld<bool>(scene, "_awardCompletionPersisted") && saved.Level == 5 &&
                saved.Unlocks.Count(u => string.Equals(u, "SHOVEL", StringComparison.OrdinalIgnoreCase)) == 1 &&
                saved.Unlocks.Count == unlocks.Count + 1,
                $"steps={steps} phase={rt.Phase} savedLevel={saved.Level} unlocks={saved.Unlocks.Count}/{unlocks.Count} title='{title}'");
            Check("1-4 shovel AwardScreen keeps original shovel texts, art, NEXT LEVEL and Zen Garden",
                title.Length > 0 && name.Length > 0 && desc.Length > 0 && button.Length > 0 &&
                reward.EffectiveAwardArt == "Shovel_hi_res.png" &&
                audio.LastMusicTrack == LevelAudioBridge.AwardMusicTrack && audio.AwardMusicPlayCount >= 1,
                $"title='{title}' name='{name}' button='{button}' track={audio.LastMusicTrack}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            await Capture("11_shovel_award_regression_" + _lang);
        }
        finally
        {
            if (GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(4); }
        }
    }

    private async Task RunKeyFlowAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(24).Definition;
        var reward = def.Reward ?? throw new Exception("3-4 reward missing");
        var unlocks = def.SeedBank.Chooser!.Pool.ToList();
        var profilePath = CreateProfile(unlocks);
        GD.Print($"R132 begin display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} lang={_lang} profile={profilePath}");

        Check("3-4 reward metadata kind/texture/scale/offsets/pickup/collect/art/button/action",
            reward.EffectiveKind == "carkeys" && reward.HasDrop && reward.EffectiveDropTexture == "CarKeys.png" &&
            reward.EffectiveDropScale == 1f && reward.EffectiveDropOffsetX == 40f && reward.EffectiveDropOffsetY == 40f &&
            reward.EffectiveDropPickupEffect == "award_pickup_arrow" &&
            reward.EffectiveDropPickupOffsetX == 40f && reward.EffectiveDropPickupOffsetY == -20f &&
            reward.EffectiveDropCollectCenterX == 40f && reward.EffectiveDropCollectCenterY == 40f &&
            reward.EffectiveAwardTitleKey == "FOUND_KEYS" && reward.EffectiveAwardNameKey == "KEYS" &&
            reward.EffectiveAwardDescriptionKey == "KEYS_DESCRIPTION" && reward.EffectiveAwardArt == "CarKeys.png" &&
            reward.EffectiveAwardArtY == 160f && reward.EffectiveAwardArtScale == 1f &&
            reward.EffectiveAwardButtonLabelKey == "CONTINUE_BUTTON" && reward.EffectiveAwardAction == "openStore" &&
            reward.EffectiveAwardMusic == "zen_garden" && !reward.IsBlackFade && reward.GetUnlockIds().Count == 0,
            $"{reward.EffectiveKind} drop={reward.EffectiveDropTexture} art={reward.EffectiveAwardArt}@{reward.EffectiveAwardArtY} btn={reward.EffectiveAwardButtonLabelKey}/{reward.EffectiveAwardAction}");
        var catalog = StoreCatalog.LoadEmbedded();
        Check("before win: profile Level=24, store gate closed; award25 force-open target present",
            ReadProfile(profilePath).Level == 24 && !StoreRules.CanShowStoreEntry(catalog, 24, false) &&
            StoreRules.ShouldForceOpenAfterAward(catalog, 25),
            $"level={ReadProfile(profilePath).Level}");

        var (scene, rt) = await BootLevel("3-4");
        try
        {
            var assets = Fld<LevelAssets>(scene, "_assets");
            var keyTex = assets.Texture("CarKeys.png");
            var bgTex = assets.Texture("AwardScreen_Back.jpg");
            Check("installed startup_slice assets: CarKeys.png 80x80 and original AwardScreen_Back.jpg 800x600",
                keyTex != null && keyTex.GetWidth() == 80 && keyTex.GetHeight() == 80 &&
                bgTex != null && bgTex.GetWidth() == 800 && bgTex.GetHeight() == 600,
                $"key={(keyTex == null ? "null" : keyTex.GetWidth() + "x" + keyTex.GetHeight())} bg={(bgTex == null ? "null" : bgTex.GetWidth() + "x" + bgTex.GetHeight())}");

            var battle = await PumpToBattle(scene, rt);
            Check("3-4 reaches real Battle through the real chooser/intro/ready flow",
                battle && rt.Phase == LevelPhase.Battle && rt.WaveCount == 30 && rt.LevelAwardKind.Length == 0,
                $"phase={rt.Phase} wave={rt.WaveIndex}/{rt.WaveCount}");

            // Force the real final wave (index 29) through UpdateWaves -> SpawnWave(29).
            SetFld(rt, "_waveCountdownStart", 1);
            SetFld(rt, "_waveCountdown", 0);
            SetFld(rt, "_zombieHealthToNextWave", -1);
            SetFld(rt, "_hugeWaveCountdown", 0);
            SetFld(rt, "_waveIndex", rt.WaveCount - 1);
            rt.Step();
            var spawnGuard = 0;
            while (rt.PendingWaveSpawnCount > 0 && spawnGuard++ < 12000) rt.Step();
            rt.Step(); // TrackLastAliveZombie sees every released final-wave zombie.
            Check("real final wave spawned via SpawnWave(30): all staged followers released",
                rt.WaveIndex == rt.WaveCount && rt.PendingWaveSpawnCount == 0 && rt.WaveZombiePlan.Count == 30,
                $"wave={rt.WaveIndex}/{rt.WaveCount} pending={rt.PendingWaveSpawnCount} pumpSteps={spawnGuard}");

            var combat = Fld<ActorSceneBridge>(scene, "_bridge");
            var alive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
            Check("final wave has living zombies on board", alive.Count > 0, $"alive={alive.Count}");
            var last = alive[^1];
            var trackedX = Fld<float>(rt, "_lastZombieX");
            var trackedY = Fld<float>(rt, "_lastZombieY");
            Check("TrackLastAliveZombie holds the last living final-wave zombie position",
                MathF.Abs(trackedX - last.X) < 0.01f && MathF.Abs(trackedY - last.Y) < 0.01f,
                $"tracked=({F(trackedX)},{F(trackedY)}) snapshot=({F(last.X)},{F(last.Y)})");

            var killed = 0;
            for (var i = 0; i < alive.Count - 1; i++)
                if (combat.KillActorWithLoot(alive[i].Handle)) killed++;
            Check("all final-wave zombies except the last die; no award yet",
                killed == alive.Count - 1 && rt.AliveEnemyZombieCount == 1 && !rt.LevelAwardActive,
                $"killed={killed}/{alive.Count - 1} alive={rt.AliveEnemyZombieCount} award={rt.LevelAwardActive}");
            Check("real final living zombie dies via KillActorWithLoot", combat.KillActorWithLoot(last.Handle) &&
                rt.AliveEnemyZombieCount == 0 && !rt.LevelAwardActive,
                $"alive={rt.AliveEnemyZombieCount} awardBeforeStep={rt.LevelAwardActive}");

            rt.Step(); // UpdateWaves -> WinLevel -> BeginLevelAward(coin at last zombie centre)
            var expectedX = trackedX + 40f;
            var expectedY = trackedY + 20f;
            var velX = Fld<float>(rt, "_levelAwardVelX");
            var velY = Fld<float>(rt, "_levelAwardVelY");
            var groundY = Fld<float>(rt, "_levelAwardGroundY");
            Check("last zombie death spawns the COIN_CARKEYS drop at last zombie rect centre (x+40,y+20)",
                rt.LevelAwardActive && rt.LevelAwardKind == "carkeys" && rt.LevelAwardSeedId.Length == 0 &&
                ReferenceEquals(rt.LevelAwardReward, rt.Definition.Reward) &&
                MathF.Abs(rt.LevelAwardX - expectedX) < 0.01f && MathF.Abs(rt.LevelAwardY - expectedY) < 0.01f &&
                rt.LevelAwardScale == 1f && rt.LevelAwardAge == 0 && !rt.LevelAwardLanded,
                $"pos=({F(rt.LevelAwardX)},{F(rt.LevelAwardY)}) expected=({F(expectedX)},{F(expectedY)}) kind={rt.LevelAwardKind} seed='{rt.LevelAwardSeedId}'");
            Check("CoinInitialize COIN_MOTION_COIN rolls: vy in [-5,-3), vx in [-0.5,0.5), ground in clamped y+45..64-30",
                velY < -3f && velY >= -5f && velX >= -0.5f && velX < 0.5f && groundY >= 50f && groundY <= 491f,
                $"vel=({F(velX)},{F(velY)}) ground={F(groundY)} startY={F(expectedY)}");

            var startY = rt.LevelAwardY;
            var lowY = startY;
            var fallSteps = 0;
            var raisedThenFell = false;
            while (!rt.LevelAwardLanded && fallSteps++ < 800)
            {
                rt.Step();
                if (rt.LevelAwardY < lowY) lowY = rt.LevelAwardY;
                if (!rt.LevelAwardLanded && rt.LevelAwardY > lowY) raisedThenFell = true;
            }
            Check("coin follows original parabolic pop: rises above start, then falls to ground and lands",
                rt.LevelAwardLanded && lowY < startY - 0.5f && raisedThenFell &&
                MathF.Abs(rt.LevelAwardY - groundY) < 0.001f,
                $"steps={fallSteps} startY={F(startY)} apexY={F(lowY)} groundY={F(groundY)} landedX={F(rt.LevelAwardX)} landed={rt.LevelAwardLanded}");

            var landedX = rt.LevelAwardX;
            var landedY = rt.LevelAwardY;
            var visualRect = (Rect2)CallInstance(scene, "LevelAwardVisualRect")!;
            var hitRect = (Rect2)CallInstance(scene, "LevelAwardHitRect")!;
            var pickupOrigin = CallVec2(null, typeof(LevelScene), "LevelAwardPickupOrigin", landedX, landedY, reward);
            var collectCenter = CallVec2(null, typeof(LevelScene), "LevelAwardCollectCenter", landedX, landedY, reward);
            Check("landed CarKeys visual rect = coin top-left + 80x80 unscaled at centre +40,+40",
                MathF.Abs(visualRect.Position.X - landedX) < 0.01f && MathF.Abs(visualRect.Position.Y - landedY) < 0.01f &&
                MathF.Abs(visualRect.Size.X - 80f) < 0.01f && MathF.Abs(visualRect.Size.Y - 80f) < 0.01f,
                $"rect={visualRect} coin=({F(landedX)},{F(landedY)})");
            Check("original Coin::MouseHitTest logical 80x80 hit rect (not enlarged/tiny visual scale)",
                hitRect == new Rect2(landedX, landedY, 80f, 80f), $"hit={hitRect}");
            Check("pickup particle anchor = coin+(mWidth/2,mHeight/2-60) = +40,-20; collect centre = +40,+40",
                pickupOrigin == new Vector2(landedX + 40f, landedY - 20f) &&
                collectCenter == new Vector2(landedX + 40f, landedY + 40f),
                $"pickup={pickupOrigin} collect={collectCenter}");
            var landedShot = await Capture("03_landed_carkeys_pickup");
            Check("landed CarKeys visible in the real frame (centre pixels differ from backdrop)",
                landedShot != null && ColorDelta(landedShot.GetPixel((int)landedX + 40, (int)landedY + 40),
                    bgTex!.GetImage().GetPixel((int)landedX + 40, (int)landedY + 40)) > 0.02f,
                $"coin=({F(landedX)},{F(landedY)})");

            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var cuesBeforePickup = audio.CueLog.Count;
            await Click(collectCenter);
            Check("real mouse click at CarKeys centre starts Coin::Collect and plays SOUND_TAP2 only",
                rt.LevelAwardCollecting && audio.CueLog.Skip(cuesBeforePickup).Count(c => c == "sfx:tap2.ogg") == 1 &&
                !audio.CueLog.Skip(cuesBeforePickup).Contains("sfx:seedlift.ogg"),
                $"collecting={rt.LevelAwardCollecting} newCues=[{string.Join(",", audio.CueLog.Skip(cuesBeforePickup))}]");
            Check("pickup click detaches/arms original STARBURST + AwardPickup particles on Collect",
                Fld<bool>(scene, "_awardEffectStarted") && Fld<object?>(scene, "_awardParticles") != null,
                $"effectStarted={Fld<bool>(scene, "_awardEffectStarted")} particles={(Fld<object?>(scene, "_awardParticles") != null)}");
            var collectStartX = rt.LevelAwardX;
            var collectStartY = rt.LevelAwardY;
            var starOrigin = Fld<Vector2>(scene, "_awardStarOrigin");
            Check("Coin::Collect STARBURST origin remains coin+(30,30) and mower payout still arms on FadeOutLevel",
                MathF.Abs(starOrigin.X - (collectStartX + 30f)) < 0.01f && MathF.Abs(starOrigin.Y - (collectStartY + 30f)) < 0.01f &&
                rt.MowerCoinsArmed,
                $"star={starOrigin} mowerArmed={rt.MowerCoinsArmed}");

            var lightfillBefore = audio.CueLog.Count(c => c == "sfx:lightfill.ogg");
            var wonTick = -1;
            var t350X = 0f; var t350Y = 0f; var t400Scale = 0f; var t400X = 0f; var t400Y = 0f;
            for (var t = 1; t <= 600; t++)
            {
                rt.Step();
                if (t == 350) { t350X = rt.LevelAwardX; t350Y = rt.LevelAwardY; }
                if (t == 400) { t400Scale = rt.LevelAwardScale; t400X = rt.LevelAwardX; t400Y = rt.LevelAwardY; }
                if (t == 200) await Capture("04_collect_flight_t200");
                if (t == 500) await Capture("05_white_fade_t500");
                if (wonTick < 0 && rt.Phase == LevelPhase.Won) { wonTick = t; break; }
            }
            Check("collect flight uses original mWidth/mHeight destination top-left (360,160) at tick350",
                MathF.Abs(t350X - 360f) < 0.01f && MathF.Abs(t350Y - 160f) < 0.01f,
                $"t350=({F(t350X)},{F(t350Y)})");
            Check("collect flight grows CURVE_EASE_IN_OUT 1.01->2.0 and stays centred (400,200)",
                MathF.Abs(t400Scale - 2.0f) < 0.0001f && MathF.Abs(t400X - 360f) < 0.01f && MathF.Abs(t400Y - 160f) < 0.01f,
                $"t400 scale={F(t400Scale)} topLeft=({F(t400X)},{F(t400Y)})");
            Check("white 600-tick FadeOutLevel completes on collect tick 600 -> Phase.Won; lightfill once at 300",
                wonTick == 600 && rt.Phase == LevelPhase.Won &&
                audio.CueLog.Count(c => c == "sfx:lightfill.ogg") == lightfillBefore + 1,
                $"wonTick={wonTick} phase={rt.Phase} lightfillDelta={audio.CueLog.Count(c => c == "sfx:lightfill.ogg") - lightfillBefore}");
            await Frames(6);

            var saved = ReadProfile(profilePath);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            var nextId = Fld<string>(scene, "_awardNextLevelId");
            Check("completion persisted before AwardScreen: profile.Level 24->25, next 3-5, no plant/key unlock token added",
                persisted && savedLevel == 25 && nextId == "3-5" && saved.Level == 25 &&
                saved.Unlocks.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).SequenceEqual(unlocks.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)),
                $"persisted={persisted} saved={savedLevel} next='{nextId}' diskLevel={saved.Level} unlocks={saved.Unlocks.Count}/{unlocks.Count}");
            Check("AwardScreen ctor: Zen Garden plays after the win cue; no-plant award kind still non-paper",
                audio.LastMusicTrack == LevelAudioBridge.AwardMusicTrack && audio.AwardMusicPlayCount >= 1 &&
                !reward.IsPaperAward, $"track={audio.LastMusicTrack} awardMusicCount={audio.AwardMusicPlayCount}");
            Check("store is now unlocked for the real saved profile (CanShowStore level>=25)",
                StoreRules.CanShowStoreEntry(catalog, saved.Level, saved.AdventureFinished),
                $"level={saved.Level} finished={saved.AdventureFinished}");

            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            var screenLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
            var fadeLayer = scene.GetType().GetField("_awardScreenFadeLayer", Flags)!.GetValue(scene) as CanvasItem;
            var loc = Fld<LevelLocalization>(scene, "_loc");
            var title = AwardTitleOf(scene, reward);
            var name = AwardNameOf(scene, reward);
            var desc = AwardDescOf(scene, reward);
            var button = AwardButtonOf(scene, reward);
            var zh = _lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            var wantTitle = zh ? "你发现了疯狂戴夫的车钥匙！" : "You found Crazy Dave's car key!";
            var wantName = zh ? "疯狂戴夫的车钥匙" : "Crazy Dave's Car Key";
            var wantDesc = zh ? "现在你可以访问疯狂戴夫的商店！" : "Now you can visit\nCrazy Dave's shop!";
            var wantButton = zh ? "继续" : "Continue";
            Check("AwardScreen ready: layer visible, fade hidden at tick>=180, active locale resolves original DrawBottom strings",
                rt.Phase == LevelPhase.Won && rt.AwardScreenTicks >= 180 && screenLayer?.Visible == true && fadeLayer?.Visible == false &&
                loc.IsChinese == zh && title == wantTitle && name == wantName && desc == wantDesc && button == wantButton,
                $"ticks={rt.AwardScreenTicks} layer={screenLayer?.Visible} fade={fadeLayer?.Visible} zh={loc.IsChinese} title='{title}' name='{name}' desc='{desc.Replace("\n", "\\n")}' button='{button}'");

            var wrapFont = zh ? assets.Font("cn15") ?? assets.Font("cn19") : assets.Font("BrianneTod16");
            if (wrapFont != null)
            {
                var descLines = (List<string>)typeof(LevelScene).GetMethod("WrapTooltipLines", Flags)!
                    .Invoke(null, new object[] { wrapFont, desc, 230f })!;
                var closing = "，。！？；：、）》」』】";
                Check("DrawBottom description wrap preserves every character and never starts a line with closing punctuation",
                    string.Concat(descLines) == desc.Replace("\n", string.Empty).Replace("\r", string.Empty) &&
                    descLines.All(l => l.Length == 0 || !closing.Contains(l[0])),
                    "lines=[" + string.Join("|", descLines) + "]");
            }

            var finalShot = await Capture("06_award_screen_" + _lang);
            if (finalShot != null && keyTex != null && bgTex != null)
            {
                var keyImg = keyTex.GetImage();
                var bgImg = bgTex.GetImage();
                if (keyImg.GetFormat() != Image.Format.Rgba8) keyImg.Convert(Image.Format.Rgba8);
                if (bgImg.GetFormat() != Image.Format.Rgba8) bgImg.Convert(Image.Format.Rgba8);
                var cornerDelta = ColorDelta(finalShot.GetPixel(10, 10), bgImg.GetPixel(10, 10));
                var opaque = 0; var matched = 0; var sumDelta = 0f; var bad = 0; var firstBad = string.Empty;
                for (var y = 0; y < 80; y++)
                {
                    for (var x = 0; x < 80; x++)
                    {
                        if (keyImg.GetPixel(x, y).A < 0.99f) continue;
                        opaque++;
                        var d = ColorDelta(finalShot.GetPixel(360 + x, 160 + y), keyImg.GetPixel(x, y));
                        sumDelta += d;
                        if (d <= 0.02f) matched++;
                        else { bad++; if (firstBad.Length == 0) firstBad = $"({x},{y}) shot={finalShot.GetPixel(360 + x, 160 + y)} key={keyImg.GetPixel(x, y)} d={d}"; }
                    }
                }
                Check("AwardScreen background is original AwardScreen_Back.jpg pixel at (10,10)",
                    cornerDelta <= 0.02f, $"delta={cornerDelta} shot={finalShot.GetPixel(10, 10)} bg={bgImg.GetPixel(10, 10)}");
                Check("CarKeys is drawn 1:1 at x=360 (centred 800/2-40), y=160 and matches source texture pixels",
                    opaque >= 100 && matched == opaque,
                    $"opaque={opaque} matched={matched} bad={bad} meanDelta={(opaque == 0 ? 0 : sumDelta / opaque):F5} firstBad={firstBad}");
                // The historical missing-data screen had no key art here. Verify the original art
                // region isn't accidentally shifted to the old seed-like placeholder position.
                var shiftedMatched = 0;
                for (var y = 0; y < 80; y += 4)
                    for (var x = 0; x < 80; x += 4)
                        if (keyImg.GetPixel(x, y).A >= 0.99f &&
                            ColorDelta(finalShot.GetPixel(375 + x, 160 + y), keyImg.GetPixel(x, y)) <= 0.02f) shiftedMatched++;
                Check("CarKeys art is at the original x=360 not an x=375 seed-packet centring guess",
                    shiftedMatched < 20, $"shiftedOpaqueMatches(sampled)={shiftedMatched}");
            }

            // Continue -> real StoreScreenOverlay; _selfTest avoids StartupTransition replacing this probe scene.
            SetFld(scene, "_selfTest", true);
            var primary = (Rect2)typeof(LevelScene).GetMethod("AwardPrimaryRectFor", Flags)!.Invoke(null, new object?[] { reward })!;
            await Click(primary.GetCenter());
            await Frames(4);
            var overlay = scene.AwardStoreOverlay;
            Check("AwardScreen Continue opens real StoreScreenOverlay at Level 25 (no immediate next-level route)",
                primary == new Rect2(324f, 500f, 156f, 42f) && scene.IsAwardStoreOpen && overlay != null &&
                GodotObject.IsInstanceValid(overlay) && overlay.Name == "AwardStoreOverlay" &&
                overlay.State.Level == 25 && overlay.Profile.Level == 25 &&
                !Fld<bool>(scene, "_awardNextLevelRequested") &&
                StoreRules.CanShowStoreEntry(overlay.Catalog, overlay.State.Level, overlay.State.AdventureFinished),
                $"primary={primary} overlay={(overlay == null ? "null" : overlay.Name)} stateLevel={overlay?.State.Level} nextRequested={Fld<bool>(scene, "_awardNextLevelRequested")}");
            if (overlay != null)
            {
                await Capture("07_award_continue_store_opening");
                // r137: AwardScreen aLevel==25 -> ShowStoreScreen(); SetupForIntro(301). The store
                // opens with hatch closed / buttons locked and Dave's 301..304 first-entry dialogue.
                Check("r137: Award store opens with SetupForIntro(301): hatch closed, buttons locked, Dave entering",
                    overlay.IntroMode && !overlay.HatchOpen && overlay.StoreDaveButtonsLocked && !overlay.IsInteractive &&
                    overlay.StoreDavePhase == "Entering" && overlay.StoreDaveAnimation == "anim_enter" &&
                    overlay.DaveMessageIndex == -1 && !overlay.BubbleClickToContinue,
                    $"intro={overlay.IntroMode} hatchOpen={overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked} phase={overlay.StoreDavePhase} anim={overlay.StoreDaveAnimation}");
                Engine.TimeScale = 1.0;
                Engine.MaxFps = 60;
                var framesWait = 0;
                while (overlay.DaveMessageIndex != 301 && framesWait++ < 900) await Frames(1);
                Engine.TimeScale = 0.0;
                await Frames(2);
                Check("r137: after anim_enter the Award store shows CRAZY_DAVE_301 click-to-continue bubble (not yet interactive)",
                    overlay.DaveMessageIndex == 301 && overlay.BubbleClickToContinue && overlay.StoreDavePhase == "Talking" &&
                    !overlay.HatchOpen && overlay.StoreDaveButtonsLocked && !overlay.IsInteractive &&
                    overlay.DaveMessageRaw.Length > 5 && overlay.StoreDaveBubbleLastDrawRect.Size.X >= 279f,
                    $"frames={framesWait} msg={overlay.DaveMessageIndex} raw='{overlay.DaveMessageRaw}' phase={overlay.StoreDavePhase} rect={overlay.StoreDaveBubbleLastDrawRect}");
                await Capture("08_award_store_intro_301");
                var introTrace = new System.Collections.Generic.List<int> { overlay.DaveMessageIndex };
                for (var step = 1; step <= 3; step++)
                {
                    await Click(new Vector2(400f, 450f));
                    await Frames(1);
                    introTrace.Add(overlay.DaveMessageIndex);
                }
                Check("r137: real clicks advance the Award intro 301 -> 302 -> 303 -> 304 (hatch hook at 303)",
                    introTrace.SequenceEqual(new[] { 301, 302, 303, 304 }) && overlay.HatchTicks > 0 && overlay.HatchOpen &&
                    overlay.StoreDaveButtonsLocked && overlay.BubbleClickToContinue,
                    $"trace=[{string.Join(",", introTrace)}] hatchTicks={overlay.HatchTicks} locked={overlay.StoreDaveButtonsLocked}");
                await Capture("08b_award_store_intro_304_hatch_timer");
                overlay.DevAdvanceTicks(Math.Max(0, overlay.HatchTicks));
                Check("r137: after the 303 hatch timer reaches 0 buttons unlock while 304 bubble is still clickable",
                    overlay.HatchTicks == 0 && overlay.HatchOpen && !overlay.StoreDaveButtonsLocked && overlay.BubbleClickToContinue &&
                    overlay.DaveMessageIndex == 304 && !overlay.IsInteractive,
                    $"hatch={overlay.HatchTicks}/{overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked} bubble={overlay.BubbleClickToContinue} msg={overlay.DaveMessageIndex}");
                await Click(new Vector2(400f, 450f));
                await Frames(1);
                overlay.DevAdvanceTicks(Math.Max(0, 160 - overlay.StoreTimeTicks));
                Check("r156: click after 304 ends the intro; store reaches interactive state (>=StoreOpenTicks 60, hatch open, idle)",
                    overlay.DaveMessageIndex == -1 && !overlay.BubbleClickToContinue && overlay.HatchOpen && !overlay.StoreDaveButtonsLocked &&
                    overlay.StoreDavePhase == "Idling" && overlay.StoreDaveMouthSymbol.Length == 0 &&
                    overlay.IsInteractive && overlay.StoreTimeTicks >= StoreScreenOverlay.StoreOpenTicks && !overlay.HasDialog,
                    $"msg={overlay.DaveMessageIndex} phase={overlay.StoreDavePhase} mouth='{overlay.StoreDaveMouthSymbol}' ticks={overlay.StoreTimeTicks} hatch={overlay.HatchTicks} dialog={overlay.HasDialog}");
                await Capture("08_award_store_interactive");
                // Real Back button closes the store and then resumes the pending next-level route.
                Engine.TimeScale = 0.0;
                await Click(StoreScreenOverlay.BackButtonRect.GetCenter());
                await Frames(4);
                Check("closing the in-level store resumes AwardScreen Continue -> next=3-5, savedLevel=25",
                    !scene.IsAwardStoreOpen && scene.AwardStoreOverlay == null &&
                    Fld<bool>(scene, "_awardNextLevelRequested") && Fld<string>(scene, "_awardNextLevelId") == "3-5" &&
                    Fld<int>(scene, "_awardSavedLevel") == 25,
                    $"open={scene.IsAwardStoreOpen} nextRequested={Fld<bool>(scene, "_awardNextLevelRequested")} next='{Fld<string>(scene, "_awardNextLevelId")}'");
            }
        }
        finally
        {
            Engine.TimeScale = 0.0;
            if (GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(4); }
        }

        // Fresh real MainMenu on the same post-3-4 profile: Store entry visible and clickable.
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        Engine.MaxFps = 60;
        GetTree().Paused = false;
        var menuScene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn") ?? throw new Exception("MainMenu.tscn missing");
        var menu = menuScene.Instantiate<SelectorMenuScreen>();
        AddChild(menu);
        var idleFrames = 0;
        while (idleFrames++ < 1800)
        {
            await Frames(1);
            if (menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle") break;
        }
        Check("fresh real main menu reaches Idle from the Level 25 profile",
            menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle",
            $"frames={idleFrames} phase={menu.GetType().GetField("_phase", Flags)?.GetValue(menu)}");
        if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed)
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        await Frames(4);
        var storeButton = menu.StoreButton;
        Check("main menu Selector Store button is visible/unlocked and keeps original 130x89 art at rest (405,482)",
            menu.IsStoreUnlocked && menu.IsStoreButtonVisible && storeButton != null && storeButton.Visible &&
            storeButton.Size == new Vector2(130f, 89f) &&
            storeButton.Position.DistanceTo(new Vector2(405f, 482f)) < 0.01f &&
            storeButton.Normal != null && storeButton.Normal.GetWidth() == 130 && storeButton.Normal.GetHeight() == 89,
            storeButton == null ? "button=null" : $"unlocked={menu.IsStoreUnlocked} visible={storeButton.Visible} pos={storeButton.Position} size={storeButton.Size}");
        await Capture("09_selector_store_visible");
        if (storeButton != null)
        {
            await Click(storeButton.GlobalPosition + storeButton.Size * 0.5f);
            var openGuard = 0;
            StoreScreenOverlay? menuOverlay = null;
            while (openGuard++ < 240)
            {
                await Frames(1);
                menuOverlay = menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) as StoreScreenOverlay;
                if (menuOverlay != null && GodotObject.IsInstanceValid(menuOverlay)) break;
            }
            Check("real mouse click on main-menu Store opens StoreScreenOverlay on profile Level 25",
                menuOverlay != null && GodotObject.IsInstanceValid(menuOverlay) &&
                menuOverlay.Profile.Level == 25 && menuOverlay.State.Level == 25 &&
                StoreRules.CanShowStoreEntry(menuOverlay.Catalog, 25, false),
                $"overlay={(menuOverlay == null ? "null" : menuOverlay.Name)} level={menuOverlay?.State.Level} frames={openGuard}");
            if (menuOverlay != null)
            {
                var guard = 0;
                while (!menuOverlay.IsInteractive && guard++ < 900) await Frames(1);
                Check("main-menu opened store reaches interactive state", menuOverlay.IsInteractive,
                    $"ticks={menuOverlay.StoreTimeTicks} hatch={menuOverlay.HatchTicks}");
                await Capture("10_selector_store_opened");
            }
        }
        if (GodotObject.IsInstanceValid(menu)) { menu.QueueFree(); await Frames(3); }
        await RunShovelRegressionAsync();
        Engine.TimeScale = 1.0;
    }
}
