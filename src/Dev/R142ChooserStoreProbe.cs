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
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r142 real-window acceptance probe for SeedChooserScreen_Store: original Button2 SHOP button
/// in the bottom-right chooser slot. 800x600 / 1280x720 widescreen / HD / EN / zh-Hans are
/// selected by run flags + menu_settings.cfg; Engine.TimeScale=0 and explicit chooser clock
/// ticks make the check deterministic.
/// Covers: locked Level21 hides the button and ignores its rect; Level25 draws Button2 at
/// (680,572,111x26), not overlapping Almanac/Reselect/Start/Menu; hover/press glows & tap;
/// click opens the real StoreScreenOverlay (IntroDialogue=false, Night from terrain, wide art),
/// while chooser clock/runtime/selection freeze and a click through the modal cannot pick a seed;
/// buy PACKET_UPGRADE in the real store (wallet 1000->925, Purchases 0->1), back to the same
/// chooser with the same picks, required 6->7, bank packets relaid at new BankPosition,
/// chooser clock/music resume, another real pick works and the Start button starts the chosen cards.
/// </summary>
public partial class R142ChooserStoreProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r142-chooser-store-button/runs/probe";
    private string _tag = "r142";
    private string _locale = "en";
    private bool _wide;
    private bool _hd;
    private int _passed, _failed;
    private Vector2 _mouse = new(-1f, -1f);
    private bool _leftHeld;
    private Vector2 _visible;
    private Vector2 _offset;
    private float _half;

    private static string Fm(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R142 PASS " : "R142 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static T Fld<T>(object target, string name)
        => (T)(target.GetType().GetField(name, F)?.GetValue(target) ?? throw new Exception("missing field " + name));
    private static object? Call(object target, string name, params object?[] args)
    {
        var types = args.Select(a => a?.GetType() ?? typeof(object)).ToArray();
        var method = target.GetType().GetMethod(name, F, null, types, null)
                     ?? target.GetType().GetMethods(F).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length)
                     ?? throw new Exception("missing method " + name);
        return method.Invoke(target, args);
    }
    private static int IntOf(object? v) => Convert.ToInt32(v, CultureInfo.InvariantCulture);

    private sealed class SeedSnap
    {
        public string Id = string.Empty, State = string.Empty;
        public int Index, X, Y, StartX, StartY, EndX, EndY, StartMotion, EndMotion, Slot;
    }
    private static List<SeedSnap> SnapSeeds(LevelScene scene)
    {
        var result = new List<SeedSnap>();
        if (Raw(scene, "_chooserSeeds") is not IEnumerable items) return result;
        foreach (var seed in items)
        {
            if (seed == null) continue;
            result.Add(new SeedSnap
            {
                Id = Raw(seed, "SeedId")?.ToString() ?? "", Index = IntOf(Raw(seed, "SeedIndex")),
                X = IntOf(Raw(seed, "X")), Y = IntOf(Raw(seed, "Y")),
                StartX = IntOf(Raw(seed, "StartX")), StartY = IntOf(Raw(seed, "StartY")),
                EndX = IntOf(Raw(seed, "EndX")), EndY = IntOf(Raw(seed, "EndY")),
                StartMotion = IntOf(Raw(seed, "TimeStartMotion")), EndMotion = IntOf(Raw(seed, "TimeEndMotion")),
                Slot = IntOf(Raw(seed, "SeedIndexInBank")), State = Raw(seed, "State")?.ToString() ?? "",
            });
        }
        return result;
    }
    private static SeedSnap? SeedById(LevelScene scene, string id) =>
        SnapSeeds(scene).FirstOrDefault(seed => string.Equals(seed.Id, id, StringComparison.OrdinalIgnoreCase));
    private static List<string> SelectedIds(LevelScene scene) =>
        ((IEnumerable<string>)Raw(scene, "_chooserSelection")!).ToList();
    private static Rect2 StartRect(LevelScene scene) => (Rect2)Call(scene, "ChooserStartRect")!;
    private static Rect2 AlmanacRect(LevelScene scene) => (Rect2)Call(scene, "ChooserAlmanacRectForTest")!;
    private static Rect2 ReselectRect(LevelScene scene) => (Rect2)Call(scene, "ChooserReselectRectForTest")!;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int count) { for (var i = 0; i < count; i++) await NextFrame(); }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }
    private void PushButton(Vector2 point, bool pressed)
    {
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = pressed, ButtonMask = pressed ? MouseButtonMask.Left : 0,
        }, true);
    }
    private async Task PressAsync(Vector2 point) { PushMotion(point); await NextFrame(); _leftHeld = true; PushButton(point, true); await NextFrame(); }
    private async Task ReleaseAsync() { var p = _mouse; _leftHeld = false; PushButton(p, false); await NextFrame(); }
    private async Task ClickAsync(Vector2 point) { await PressAsync(point); await ReleaseAsync(); await Frames(2); }
    private async Task MoveHoverAsync(Vector2 point) { _leftHeld = false; PushMotion(point); await Frames(2); }

    private void RefreshViewport()
    {
        _visible = GetViewport().GetVisibleRect().Size;
        _offset = WidescreenLayout.ContentOffset(_visible);
        _half = _offset.X;
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "null viewport image"); return null; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private string WriteProfile(string fileName, int level, IReadOnlyList<string> unlocks, int coins, int purchases, bool finished)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R142Probe", ["Language"] = _locale, ["Level"] = level,
            ["Unlocks"] = unlocks.ToList(), ["AdventureFinished"] = finished, ["Purchases"] = purchases,
            ["Coins"] = coins, ["CoinsEarnedTotal"] = coins,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, _tag + "_" + fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return path;
    }
    private static UserProfile ReadProfile() => UserProfileStore.GetCurrentProfile() ?? UserProfileStore.LoadOrCreate();

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootChooserAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        rt.SeekTo(rt.IntroEndTick);
        await Frames(2);
        Call(scene, "AdvanceChooserForTest", 300);
        await Frames(2);
        RefreshViewport();
        return (scene, rt);
    }
    private async Task CloseSceneAsync(LevelScene scene) { scene.QueueFree(); await Frames(5); }

    private async Task<bool> RealPickAsync(LevelScene scene, string seedId)
    {
        var seed = SeedById(scene, seedId);
        if (seed == null) return false;
        var center = (Vector2)Call(scene, "ChooserSlotCenterForTest", seed.Index)!;
        await ClickAsync(_offset + center);
        var flying = SeedById(scene, seedId)?.State == "FlyingToBank";
        Call(scene, "AdvanceChooserForTest", 40);
        await NextFrame();
        var landed = SeedById(scene, seedId)?.State == "InBank";
        return flying && landed;
    }

    private Rect2 PhysicalRegion(Image image, Rect2 sceneRect, float pad)
    {
        var scale = image.GetWidth() / Math.Max(1f, _visible.X);
        var screen = new Rect2(sceneRect.Position + _offset, sceneRect.Size);
        return new Rect2(MathF.Floor((screen.Position.X - pad) * scale), MathF.Floor((screen.Position.Y - pad) * scale),
            MathF.Ceiling((screen.Size.X + pad * 2f) * scale), MathF.Ceiling((screen.Size.Y + pad * 2f) * scale));
    }
    private static int DiffCount(Image a, Image b, Rect2 r)
    {
        var x0 = Math.Max(0, (int)r.Position.X); var y0 = Math.Max(0, (int)r.Position.Y);
        var x1 = Math.Min(Math.Min(a.GetWidth(), b.GetWidth()), (int)(r.Position.X + r.Size.X));
        var y1 = Math.Min(Math.Min(a.GetHeight(), b.GetHeight()), (int)(r.Position.Y + r.Size.Y));
        var count = 0;
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
                if (MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) + MathF.Abs(ca.A - cb.A) > 0.03f) count++;
            }
        return count;
    }
    private static bool Overlaps(Rect2 a, Rect2 b) =>
        a.Position.X < b.Position.X + b.Size.X && b.Position.X < a.Position.X + a.Size.X &&
        a.Position.Y < b.Position.Y + b.Size.Y && b.Position.Y < a.Position.Y + a.Size.Y;

    public override void _Ready()
    {
        Engine.TimeScale = 0.0;
        Engine.MaxFps = 60;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--locale=", StringComparison.Ordinal)) _locale = raw[9..];
            else if (raw == "--wide=1") _wide = true;
            else if (raw == "--hd=1") _hd = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R142 ABORT: a real window is required");
            GetTree().Quit(2); return;
        }
        GD.Print($"R142 begin tag={_tag} locale={_locale} out={_outDir} physical={DisplayServer.WindowGetSize()} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            var data = GameDataLoader.LoadEmbedded();
            var def31 = data.GetLevel(21).Definition;
            var unlocks = def31.SeedBank.Chooser!.Pool.ToList();
            var zh = _locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            var wantLabel = zh ? "商店" : "SHOP";

            // ---------------- locked: 3-1 (level21), no 25/unfinished -> hidden button.
            var lockedPath = WriteProfile("locked", 21, unlocks, 1000, 0, false);
            var (locked, lrt) = await BootChooserAsync("3-1");
            Image? lockedShot = null;
            try
            {
                Check("locked Level21 reaches real 3-1 chooser interactive",
                    lrt.Phase == LevelPhase.Chooser && Raw(locked, "_chooserUiPhase")?.ToString() == "Interactive" &&
                    lrt.ChooserEnabled && lrt.ChooserPoolSeedIds.Count > 6,
                    $"phase={lrt.Phase} ui={Raw(locked, "_chooserUiPhase")} pool={lrt.ChooserPoolSeedIds.Count}");
                Check("locked profile: chooser Store gate false, overlay null, Almanac still unlocked",
                    !locked.IsChooserStoreUnlocked && !locked.IsChooserStoreOpen && locked.ChooserStoreOverlay == null &&
                    locked.IsChooserAlmanacUnlocked,
                    $"storeUnlocked={locked.IsChooserStoreUnlocked} almanac={locked.IsChooserAlmanacUnlocked}");
                var lr = locked.ChooserStoreRectForTest();
                var lockedWantScreenX = _wide ? _visible.X - 111f - 9f : 680f;
                Check("Store rect is original Button2 111x26: 4:3 at (680,572); 16:9 right-screen anchored (width-111-9,572)",
                    MathF.Abs(lr.Position.X + _offset.X - lockedWantScreenX) < 0.01f && MathF.Abs(lr.Position.Y - 572f) < 0.01f &&
                    lr.Size == new Vector2(111f, 26f) && MathF.Abs(lr.Position.X - (680f + (_wide ? _half : 0f))) < 0.02f,
                    $"rect={lr} offsetX={Fm(_offset.X)} half={Fm(_half)} visible={_visible.X}x{_visible.Y}");
                lockedShot = await Shot("00_locked_chooser_" + _locale);
                await ClickAsync(_offset + lr.GetCenter());
                await Frames(3);
                Check("locked store never draws/opens: real click at the Store rect center does nothing and picks nothing",
                    !locked.IsChooserStoreOpen && locked.ChooserStoreOverlay == null &&
                    lrt.Phase == LevelPhase.Chooser && SelectedIds(locked).Count == 0,
                    $"open={locked.IsChooserStoreOpen} phase={lrt.Phase} picks={SelectedIds(locked).Count}");
            }
            finally { await CloseSceneAsync(locked); }

            // ---------------- unlocked: same 3-1 data+unlocks, profile Level25 after 3-4.
            var mainPath = WriteProfile("level25", 25, unlocks, 1000, 0, false);
            var (scene, rt) = await BootChooserAsync("3-1");
            try
            {
                RefreshViewport();
                var assets = Fld<LevelAssets>(scene, "_assets");
                var loc = Fld<LevelLocalization>(scene, "_loc");
                Check("boot configuration matches expected viewport and HD setting",
                    (MathF.Abs(_visible.X - 800f) < 0.5f) == !_wide && (_visible.X > 800.5f) == _wide &&
                    assets.Menu.HdTexturesEnabled == _hd,
                    $"visible={_visible.X}x{_visible.Y} offset={_offset.X},{_offset.Y} wide={_wide} hd={_hd} actualHd={assets.Menu.HdTexturesEnabled} {WidescreenLayout.DescribeState()}");
                Check("Level25 real 3-1 chooser is interactive, store gate true, active locale SHOP label original",
                    rt.Phase == LevelPhase.Chooser && Raw(scene, "_chooserUiPhase")?.ToString() == "Interactive" &&
                    scene.IsChooserStoreUnlocked && !scene.IsChooserStoreOpen &&
                    loc.IsChinese == zh && loc.Text("SHOP_BUTTON", "") == wantLabel,
                    $"phase={rt.Phase} ui={Raw(scene, "_chooserUiPhase")} unlocked={scene.IsChooserStoreUnlocked} zh={loc.IsChinese} label={loc.Text("SHOP_BUTTON", "")}");
                var storeRect = scene.ChooserStoreRectForTest();
                var almanac = AlmanacRect(scene); var reselect = ReselectRect(scene); var start = StartRect(scene);
                var menu = (Rect2)Call(scene, "ChooserMenuRect")!;
                var wantStoreScreenX = _wide ? _visible.X - 111f - 9f : 680f;
                Check("Level25 Store Button2: 4:3 screen x=680 / 16:9 right-screen x=width-111-9 (9px margin), y=572; no overlap with Almanac/Reselect/Start/Menu",
                    MathF.Abs(storeRect.Position.X - (680f + (_wide ? _half : 0f))) < 0.02f && MathF.Abs(storeRect.Position.Y - 572f) < 0.01f &&
                    storeRect.Size == new Vector2(111f, 26f) && !Overlaps(storeRect, almanac) && !Overlaps(storeRect, reselect) &&
                    !Overlaps(storeRect, start) && !Overlaps(storeRect, menu) &&
                    MathF.Abs(almanac.Position.X - (22f - _half)) < 0.02f && MathF.Abs(reselect.Position.X - (331f - _half)) < 0.02f &&
                    MathF.Abs(storeRect.Position.X + _offset.X - wantStoreScreenX) < 0.01f &&
                    MathF.Abs(storeRect.Position.X + storeRect.Size.X + _offset.X - (_wide ? _visible.X - 9f : 791f)) < 0.02f,
                    $"store={storeRect} almanac={almanac} reselect={reselect} start={start} menu={menu} half={Fm(_half)}");
                var normalShot = await Shot("01_unlocked_chooser_" + _locale);
                if (normalShot != null && lockedShot != null)
                {
                    var region = PhysicalRegion(normalShot, storeRect, 2f);
                    Check("unlocked chooser pixels contain the new Button2 in the store rect (locked vs Level25 same scene/unlocks)",
                        DiffCount(lockedShot, normalShot, region) > 200,
                        $"diffPixels={DiffCount(lockedShot, normalShot, region)} region={region}");
                }

                // Real pick two cards before opening the store; state must survive the round-trip.
                var pickIds = SnapSeeds(scene).Where(s => s.State == "InChooser").Take(2).Select(s => s.Id).ToArray();
                var picked1 = await RealPickAsync(scene, pickIds[0]);
                var picked2 = await RealPickAsync(scene, pickIds[1]);
                var picksBefore = SelectedIds(scene);
                Check("two real seed-grid clicks fill bank slots before opening Store",
                    picked1 && picked2 && picksBefore.Count == 2 && picksBefore.SequenceEqual(pickIds),
                    $"picks=[{string.Join(",", picksBefore)}]");
                var beforeHover = await Shot("02_chooser_two_picks_" + _locale);
                var storeViewport = _offset + storeRect.GetCenter();
                // PushInput is asynchronous through Godot's input queue on occasional frames; wait until
                // the chooser's last-pointer state is actually inside the Button2 rect before capturing.
                for (var hoverTry = 0; hoverTry < 20; hoverTry++)
                {
                    await MoveHoverAsync(storeViewport);
                    await Frames(1);
                    if (Raw(scene, "_chooserPointer") is Vector2 hp && storeRect.HasPoint(hp)) break;
                }
                await Frames(2);
                var hoverShot = await Shot("03_store_hover_" + _locale);
                if (beforeHover != null && hoverShot != null)
                {
                    var hr = PhysicalRegion(hoverShot, storeRect, 1f);
                    Check("Store Button2 hover draws original _Glow overlay (pixels change in the button region)",
                        DiffCount(beforeHover, hoverShot, hr) > 80,
                        $"hoverDiff={DiffCount(beforeHover, hoverShot, hr)} pointer={Raw(scene, "_chooserPointer")}");
                }
                var audio = Fld<LevelAudioBridge>(scene, "_audio");
                var cuesBefore = audio.CueLog.Count;
                await PressAsync(storeViewport);
                await Frames(1);
                var pressedShot = await Shot("04_store_pressed_" + _locale);
                Check("Store GameButton press state is held on MouseDown and plays SOUND_TAP (not yet opened)",
                    Raw(scene, "_chooserPressedButton")?.ToString() == "Store" && !scene.IsChooserStoreOpen &&
                    audio.CueLog.Skip(cuesBefore).Contains("sfx:tap.ogg"),
                    $"pressed={Raw(scene, "_chooserPressedButton")} open={scene.IsChooserStoreOpen} newCues=[{string.Join(",", audio.CueLog.Skip(cuesBefore))}]");
                await ReleaseAsync();
                await Frames(3);
                var overlay = scene.ChooserStoreOverlay;
                Check("real Store click opens real StoreScreenOverlay over chooser (IntroDialogue=false, Level25, not Night)",
                    scene.IsChooserStoreOpen && overlay != null && GodotObject.IsInstanceValid(overlay) &&
                    overlay.Name == "ChooserStoreOverlay" && overlay.IntroDialogue == false &&
                    Raw(overlay, "_introMode") is false && overlay.Profile != null && overlay.Profile.Level == 25 &&
                    overlay.State.Level == 25 && overlay.ZIndex == 3000 && overlay.Visible && !overlay.HasDialog,
                    $"open={scene.IsChooserStoreOpen} intro={overlay?.IntroDialogue} introMode={Raw(overlay, "_introMode")} profileLevel={overlay?.Profile?.Level}");
                Check("chooser store uses existing wide/high-res StoreScreenOverlay path and terrain night flag",
                    overlay != null && overlay.IsWideStore == _wide &&
                    overlay.Night == BoardGeometry.StageIsNight(rt.Plan.Terrain) &&
                    (!_wide || (MathF.Abs(overlay.WideOffsetX - _half) < 0.05f && MathF.Abs(overlay.Size.X - (800f + _half)) < 0.05f)),
                    $"isWide={overlay?.IsWideStore} expectedWide={_wide} wideOffset={Fm(overlay?.WideOffsetX ?? 0)} half={Fm(_half)} size={overlay?.Size}");
                Check("chooser->Store switches shared music to original crazy_dave tune; overlay opened on page 0",
                    audio.LastMusicTrack == "crazy_dave" && overlay != null && overlay.Page == 0,
                    $"track={audio.LastMusicTrack} page={overlay?.Page}");
                await Shot("05_store_open_from_chooser_" + _locale);

                // Frozen chooser while the real Store ticks in real time.
                var ageAtOpen = Fld<int>(scene, "_chooserAgeTicks");
                var timelineAtOpen = rt.TimelineTick; var battleAtOpen = rt.BattleTick;
                Engine.TimeScale = 1.0; Engine.MaxFps = 60;
                var waitFrames = 0;
                while (overlay != null && !overlay.IsInteractive && waitFrames++ < 900) await Frames(1);
                await Frames(5);
                Check("real store becomes interactive while chooser stays Phase=Chooser/Interactive and clock+runtime stay frozen",
                    overlay != null && overlay.IsInteractive && rt.Phase == LevelPhase.Chooser &&
                    Raw(scene, "_chooserUiPhase")?.ToString() == "Interactive" &&
                    Fld<int>(scene, "_chooserAgeTicks") == ageAtOpen && rt.TimelineTick == timelineAtOpen &&
                    rt.BattleTick == battleAtOpen && SelectedIds(scene).SequenceEqual(picksBefore),
                    $"wait={waitFrames}f storeTicks={overlay?.StoreTimeTicks} age={Fld<int>(scene, "_chooserAgeTicks")}=={ageAtOpen} timeline={rt.TimelineTick}->{timelineAtOpen} battle={rt.BattleTick}->{battleAtOpen}");
                await Shot("06_store_interactive_" + _locale);
                Engine.TimeScale = 0.0;

                // Click through the modal at a chooser grid seed: must not pick it.
                var unpicked = SnapSeeds(scene).First(s => s.State == "InChooser")!;
                var unpickedCenter = (Vector2)Call(scene, "ChooserSlotCenterForTest", unpicked.Index)!;
                await ClickAsync(_offset + unpickedCenter);
                await Frames(2);
                Check("modal store blocks a real click through to the chooser grid (selection and InChooser state unchanged)",
                    SelectedIds(scene).SequenceEqual(picksBefore) && SeedById(scene, unpicked.Id)?.State == "InChooser" &&
                    Fld<int>(scene, "_chooserSeedsInFlight") == 0 && scene.IsChooserStoreOpen,
                    $"selection=[{string.Join(",", SelectedIds(scene))}] state={SeedById(scene, unpicked.Id)?.State} open={scene.IsChooserStoreOpen}");

                // Buy PACKET_UPGRADE (page0 slot0, cost 75) through the real confirm + More slots! dialogs.
                var shop = StoreScreenOverlay.GetItemClickRect(0);
                await ClickAsync(_offset + shop.GetCenter());
                await Frames(2);
                Check("click PACKET_UPGRADE opens original Buy this item? YES/NO confirm",
                    overlay != null && overlay.HasDialog && overlay.DialogButtons.Count == 2,
                    $"dialog={overlay?.DialogTitle} buttons={overlay?.DialogButtons.Count}");
                // r142 store dialog now mirrors the original LawnDialog BUTTONS_YES_NO order:
                // the left button is YES (index 0), the right button is NO (index 1).
                await ClickAsync(_offset + overlay!.GetDialogButtonRect(0).GetCenter());
                await Frames(2);
                Check("confirming PACKET_UPGRADE debits 75 (1000->925), increments Purchases and shows More slots!",
                    overlay.State.PacketUpgrades == 1 && overlay.Profile!.Purchases == 1 && overlay.State.Coins == 925 &&
                    overlay.Profile.Coins == 925 && overlay.HasDialog && overlay.DialogButtons.Count == 1,
                    $"purchases={overlay.State.PacketUpgrades} coins={overlay.State.Coins} dialog={overlay.DialogTitle} buttons={overlay.DialogButtons.Count}");
                await ClickAsync(_offset + overlay.GetDialogButtonRect(0).GetCenter());
                await Frames(2);
                Check("More slots! OK closes dialog; store interactive again with 7-slot purchase saved",
                    !overlay.HasDialog && overlay.IsInteractive && overlay.State.PacketUpgrades == 1,
                    $"dialog={overlay.HasDialog} interactive={overlay.IsInteractive} ticks={overlay.StoreTimeTicks}");
                await Shot("07_store_after_slot_purchase_" + _locale);

                // StoreScreen_Back: real BackButton click closes and returns to the same chooser.
                await ClickAsync(_offset + StoreScreenOverlay.BackButtonRect.GetCenter());
                await Frames(5);
                var saved = ReadProfile();
                Check("Back closes overlay and returns to the SAME chooser: Phase=Chooser, Interactive, same 2 picks",
                    !scene.IsChooserStoreOpen && scene.ChooserStoreOverlay == null && rt.Phase == LevelPhase.Chooser &&
                    Raw(scene, "_chooserUiPhase")?.ToString() == "Interactive" &&
                    SelectedIds(scene).SequenceEqual(picksBefore) && Fld<int>(scene, "_chooserSeedsInBank") == 2,
                    $"open={scene.IsChooserStoreOpen} phase={rt.Phase} ui={Raw(scene, "_chooserUiPhase")} picks=[{string.Join(",", SelectedIds(scene))}]");
                Check("UpdateAfterPurchase: wallet/upgrade synced in runtime, profile disk Purchases=1 Coins=925 and 7 required slots",
                    rt.PacketUpgrades == 1 && rt.WalletCoins == 925 && saved.Purchases == 1 && saved.Coins == 925 &&
                    rt.ChooserRequiredCount == 7 && rt.ChooserDecision != null && rt.ChooserDecision.ShowChooser &&
                    rt.ChooserDecision.EffectiveCapacity == 7 && rt.ChooserDecision.Required == 7,
                    $"packetUpgrades={rt.PacketUpgrades} wallet={rt.WalletCoins} diskP={saved.Purchases} diskCoins={saved.Coins} required={rt.ChooserRequiredCount} cap={rt.ChooserDecision?.EffectiveCapacity}");
                var afterSeeds = SnapSeeds(scene);
                var bankOk = true; var bankDetail = new List<string>();
                for (var slot = 0; slot < picksBefore.Count; slot++)
                {
                    var seed = afterSeeds.First(s => s.Id == picksBefore[slot]);
                    var (localX, localY) = SeedChooserLayout.BankPosition(slot, 7);
                    var wantX = Mathf.RoundToInt(localX - _half);
                    if (seed.State != "InBank" || seed.Slot != slot || seed.X != wantX || seed.Y != localY ||
                        seed.StartX != wantX || seed.StartY != localY || seed.EndX != wantX || seed.EndY != localY ||
                        seed.StartMotion != 0 || seed.EndMotion != 0) bankOk = false;
                    bankDetail.Add($"{seed.Id}@{slot}:({seed.X},{seed.Y}) want=({wantX},{localY})");
                }
                Check("UpdateAfterPurchase relaid InBank packets at BankPosition(slot,7) with zeroed motion state",
                    bankOk, string.Join(" ", bankDetail));
                Check("chooser music restored chooseyourseeds and clock frozen during store resumes after close",
                    audio.LastMusicTrack == "chooseyourseeds" && rt.Phase == LevelPhase.Chooser,
                    $"track={audio.LastMusicTrack} age={Fld<int>(scene, "_chooserAgeTicks")}");
                var ageAfterClose = Fld<int>(scene, "_chooserAgeTicks");
                Engine.TimeScale = 1.0; Engine.MaxFps = 60;
                var resumeWait = 0;
                while (Fld<int>(scene, "_chooserAgeTicks") <= ageAfterClose && resumeWait++ < 120) await Frames(1);
                var ageResumed = Fld<int>(scene, "_chooserAgeTicks");
                Check("after store close the chooser clock actively resumes (real frame time)",
                    ageResumed > ageAfterClose && rt.Phase == LevelPhase.Chooser && resumeWait < 120,
                    $"age {ageAfterClose}->{ageResumed} frames={resumeWait}");
                Engine.TimeScale = 0.0;
                await Shot("08_chooser_after_purchase_" + _locale);

                // Same chooser still accepts a new pick after UpdateAfterPurchase, then Start works.
                var third = SnapSeeds(scene).First(s => s.State == "InChooser" && s.Id != unpicked.Id);
                var thirdOk = await RealPickAsync(scene, third.Id);
                var picksAfter = SelectedIds(scene);
                Check("same chooser accepts another real seed pick after returning (selection preserved + new card)",
                    thirdOk && picksAfter.Count == 3 && picksAfter.Take(2).SequenceEqual(picksBefore) && picksAfter[2] == third.Id,
                    $"ok={thirdOk} picks=[{string.Join(",", picksAfter)}]");
                var beforeStartPhase = rt.Phase;
                await ClickAsync(_offset + StartRect(scene).GetCenter());
                await Frames(2);
                Check("Start button still works after the store round-trip and carries the 3 chosen cards",
                    beforeStartPhase == LevelPhase.Chooser && rt.Phase != LevelPhase.Chooser &&
                    rt.ChooserSelected.SequenceEqual(picksAfter),
                    $"phase {beforeStartPhase}->{rt.Phase} selection=[{string.Join(",", rt.ChooserSelected)}]");
                await Shot("09_after_start_" + _locale);
            }
            finally { await CloseSceneAsync(scene); }

            // ---------------- completed-adventure profile at Level1 also shows the store.
            var finishedPath = WriteProfile("finished", 1, unlocks, 1000, 0, true);
            var (finishedScene, frt) = await BootChooserAsync("3-1");
            try
            {
                RefreshViewport();
                Check("AdventureFinished profile Level1 also unlocks chooser Store button (CanShowStore OR clause)",
                    frt.Phase == LevelPhase.Chooser && finishedScene.IsChooserStoreUnlocked,
                    $"phase={frt.Phase} unlocked={finishedScene.IsChooserStoreUnlocked}");
            }
            finally { await CloseSceneAsync(finishedScene); }
        }
        catch (Exception exception)
        {
            Check("probe completed without exception", false, exception.ToString());
        }
        GD.Print($"R142 SUMMARY pass={_passed} fail={_failed} tag={_tag} locale={_locale} wide={_wide} hd={_hd} out={_outDir}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
