using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r108 real-window acceptance harness (root child, survives real scene reloads).
/// Flow: StartupTransition.RequestBattle -> interactive chooser (layout assertions) -> real
/// grid picks -> real Menu stone click -> pause MAIN MENU -> LEAVE GAME YES (real save) ->
/// MainMenu -> StartupTransition.RequestBattle -> Continue Game? -> real Continue click ->
/// restored bank packets sampled through the 25-tick slide-in -> Let's Rock -> Battle.
/// Covers 16:9 (whole chooser content x-O; Menu at +O same as battle HUD) and 4:3.
/// Run through R108ChooserPanelProbe.tscn (it adds this harness under /root).
/// </summary>
public partial class R108ChooserPanelHarness : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = string.Empty;
    private string _tag = "run";
    private string _expect = "wide";
    private string _levelId = "1-2";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;
    private Vector2 _visible;
    private Vector2 _offset;
    private float _half;
    private Vector2 _previewPoint;

    public override void _Ready()
    {
        Name = "R108ChooserPanelHarness";
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r108-out=", StringComparison.Ordinal)) _outDir = raw["--r108-out=".Length..];
            else if (raw.StartsWith("--r108-tag=", StringComparison.Ordinal)) _tag = raw["--r108-tag=".Length..].Trim();
            else if (raw.StartsWith("--r108-expect=", StringComparison.Ordinal)) _expect = raw["--r108-expect=".Length..].Trim();
            else if (raw.StartsWith("--r108-level=", StringComparison.Ordinal)) _levelId = raw["--r108-level=".Length..].Trim();
        }
        if (string.IsNullOrWhiteSpace(_outDir)) _outDir = "work/r108-chooser-panel/out";
        if (!Path.IsPathRooted(_outDir)) _outDir = Path.Combine(ProjectSettings.GlobalizePath("res://"), _outDir);
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        GD.Print($"R108 begin tag={_tag} expect={_expect} level={_levelId} out={_outDir} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R108 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static bool Flag(object target, string name) => Raw(target, name) is bool value && value;
    private static int IntOf(object? value) => Convert.ToInt32(value, CultureInfo.InvariantCulture);
    private static float FloatOf(object? value) => Convert.ToSingle(value, CultureInfo.InvariantCulture);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.02f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;
    private static bool NearRect(Rect2 a, Rect2 b, float eps = 0.02f) => Near(a.Position, b.Position, eps) && Near(a.Size, b.Size, eps);

    private static List<string> Strings(object? raw)
    {
        var list = new List<string>();
        if (raw is IEnumerable items)
            foreach (var item in items) list.Add(item?.ToString() ?? string.Empty);
        return list;
    }

    private static bool SameSeq(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        a.Count == b.Count && a.Zip(b, (x, y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase)).All(equal => equal);

    private static string Join(IEnumerable<string> items) => "[" + string.Join(",", items) + "]";

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int count) { for (var i = 0; i < count; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return condition();
    }

    private void RefreshViewport()
    {
        _visible = GetViewport().GetVisibleRect().Size;
        _offset = WidescreenLayout.ContentOffset(_visible);
        _half = _offset.X;
    }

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

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        PushButton(point, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        PushButton(point, false);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task MoveHoverAsync(Vector2 point)
    {
        _leftHeld = false;
        PushMotion(point);
        await Frames(2);
    }

    private void PushKey(Key key)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }, true);
    }

    private async Task<Image?> Shot(string name)
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_outDir, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R108 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private static AudioStreamPlayer? MusicPlayer()
    {
        var director = AudioDirector.Instance;
        return director == null ? null : Raw(director, "_music") as AudioStreamPlayer;
    }

    private static string Track() => AudioDirector.Instance?.CurrentMusic?.Track ?? string.Empty;

    private static string AudioDetail()
    {
        var director = AudioDirector.Instance;
        var player = MusicPlayer();
        if (player != null && !GodotObject.IsInstanceValid(player)) player = null;
        var pos = player != null ? player.GetPlaybackPosition() : 0d;
        return $"track={(director?.CurrentMusic?.Track ?? "<none>")} player={(player != null)} " +
               $"playing={(player?.Playing ?? false)} streamPaused={(player?.StreamPaused ?? false)} pos={pos:F2}";
    }

    private static bool MusicLive(string track)
    {
        var player = MusicPlayer();
        return Track() == track && player != null && GodotObject.IsInstanceValid(player) &&
               player.Playing && !player.StreamPaused;
    }

    private async Task<LevelScene> WaitForLevelScene(LevelScene? exclude, int maxFrames, string stage)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (GetTree().CurrentScene is LevelScene current && GodotObject.IsInstanceValid(current) &&
                !ReferenceEquals(current, exclude) && Raw(current, "_runtime") is LevelRuntime)
                return current;
            await NextFrame();
        }
        throw new TimeoutException($"timed out waiting for fresh LevelScene stage={stage} current={GetTree().CurrentScene?.Name}");
    }

    private async Task WaitForTransitionIdle(string stage)
    {
        var transition = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition autoload missing");
        for (var i = 0; i < 1800; i++)
        {
            if (!transition.IsTransitioning) { await Frames(2); return; }
            await NextFrame();
        }
        throw new TimeoutException($"StartupTransition never became idle stage={stage}");
    }

    /// <summary>Layout assertions shared by the fresh entry and the Continue Game re-entry.</summary>
    private Rect2 CheckChooserAnchors(LevelScene level, string stage)
    {
        var shift = FloatOf(Prop(level, "ChooserShiftX"));
        var menuShift = FloatOf(Prop(level, "ChooserMenuShiftX"));
        Check($"{stage}: whole-chooser shiftX=-O and Menu shift=+O",
            MathF.Abs(shift + _half) < 0.01f && MathF.Abs(menuShift - _half) < 0.01f,
            $"shift={shift:F3} menuShift={menuShift:F3} half={_half:F3}");
        var panel = (Rect2)Call(level, "ChooserPanelRectForTest")!;
        Check($"{stage}: panel rect left edge is real screen x=0 (content x=-O), 465x513 at y=87",
            NearRect(panel, new Rect2(-_half, 87f, 465f, 513f)) && MathF.Abs(_offset.X + panel.Position.X) < 0.01f,
            $"panel={panel} root={level.Position} screenLeft={_offset.X + panel.Position.X:F2}");
        var titleX = FloatOf(Prop(level, "ChooserTitleCenterX"));
        Check($"{stage}: CHOOSE YOUR PLANTS title moves with the panel (231-O CN / 229-O EN)",
            MathF.Abs(titleX - (231f - _half)) < 0.01f || MathF.Abs(titleX - (229f - _half)) < 0.01f,
            $"titleX={titleX:F2} screenX={_offset.X + titleX:F2} half={_half:F2}");
        var start = (Rect2)Call(level, "ChooserStartRect")!;
        Check($"{stage}: Start rect content x=154-O, y=545, 156x42",
            NearRect(start, new Rect2(154f - _half, 545f, 156f, 42f)),
            $"start={start} screenX={_offset.X + start.Position.X:F2}..{_offset.X + start.End.X:F2}");
        var bank = (Rect2)Call(level, "ChooserSeedBankRect")!;
        Check($"{stage}: bank hit rect stays at real screen x=0 (content -O..), 446x87",
            MathF.Abs(bank.Position.X + _half) < 0.01f && MathF.Abs(_offset.X + bank.Position.X) < 0.01f &&
            MathF.Abs(bank.Size.X - 446f) < 0.01f && MathF.Abs(bank.Position.Y) < 0.01f,
            $"bank={bank} screenLeft={_offset.X + bank.Position.X:F2}");
        var menu = (Rect2)Call(level, "ChooserMenuRect")!;
        var battleMenu = (Rect2)(typeof(LevelScene).GetField("TopRightMenuButtonRect", F)?.GetValue(null) ?? default(Rect2));
        var chooserScreenLeft = _offset.X + menu.Position.X;
        var battleScreenLeft = _offset.X + _half + battleMenu.Position.X;
        Check($"{stage}: Menu stone is at +O (same screen rect as battle HUD Menu, right edge = visible-2)",
            NearRect(menu, new Rect2(681f + _half, -10f, 117f, 46f)) &&
            MathF.Abs(chooserScreenLeft - battleScreenLeft) < 0.02f &&
            MathF.Abs(battleMenu.Position.X - 681f) < 0.01f && MathF.Abs(battleMenu.Size.X - 117f) < 0.01f &&
            MathF.Abs(_offset.X + menu.End.X - (_visible.X - 2f)) < 0.05f,
            $"chooserMenu={menu} menuScreenX={chooserScreenLeft:F2}..{_offset.X + menu.End.X:F2} battleMenuScreenX={battleScreenLeft:F2}..{_offset.X + _half + battleMenu.End.X:F2} visible={_visible}");
        var almanac = (Rect2)Call(level, "ChooserAlmanacRect")!;
        // r123 bottom bar: Almanac moved to the left of Let's Rock (22,553,111x26); the new
        // reselect button mirrors it at (331,553,111x26). StoreButton's rect is unchanged.
        Check($"{stage}: unlocked Almanac button moved left with the panel (22-O,553,111x26)",
            Flag(level, "_chooserAlmanacUnlocked") && NearRect(almanac, new Rect2(22f - _half, 553f, 111f, 26f)),
            $"unlocked={Flag(level, "_chooserAlmanacUnlocked")} almanac={almanac}");
        var reselect = (Rect2)Call(level, "ChooserReselectRect")!;
        Check($"{stage}: r123 Reselect button mirrors Almanac around Start (331-O,553,111x26)",
            NearRect(reselect, new Rect2(331f - _half, 553f, 111f, 26f)) &&
            MathF.Abs((almanac.GetCenter().X + reselect.GetCenter().X) * 0.5f - (232f - _half)) < 0.02f &&
            MathF.Abs(SeedChooserLayout.StartButton.X - SeedChooserLayout.AlmanacButton.Right - 21) < 0.01f,
            $"reselect={reselect} almanac={almanac}");
        var hasImitater = Flag(level, "_chooserHasImitater");
        var imitater = (Rect2)Call(level, "ChooserImitaterRect")!;
        Check($"{stage}: Imitater button follows the panel anchor",
            !hasImitater || NearRect(imitater, new Rect2(464f - _half, 515f, 50f, 70f)),
            $"hasImitater={hasImitater} imitater={imitater}");
        var seeds = (IList)(Raw(level, "_chooserSeeds") ?? throw new Exception("_chooserSeeds missing"));
        var sevenRows = Flag(level, "_chooserSevenRows");
        var inChooser = 0; var seedOk = true; var firstBad = string.Empty;
        foreach (var seed in seeds)
        {
            if (Raw(seed, "State")?.ToString() != "InChooser") continue;
            inChooser++;
            var seedIndex = IntOf(Raw(seed, "SeedIndex"));
            var (localX, localY) = SeedChooserLayout.ChooserPosition(seedIndex, sevenRows);
            var expectedX = Mathf.RoundToInt(localX - _half);
            if (IntOf(Raw(seed, "X")) != expectedX || IntOf(Raw(seed, "Y")) != localY)
            {
                seedOk = false;
                if (firstBad.Length == 0) firstBad = $"seed={seedIndex} got=({Raw(seed, "X")},{Raw(seed, "Y")}) want=({expectedX},{localY})";
            }
        }
        Check($"{stage}: all {inChooser} grid packets sit at content x=layout-O (whole grid moved, not only the bank)",
            inChooser > 0 && seedOk, firstBad.Length > 0 ? firstBad : $"rows={(sevenRows ? 6 : 5)}");
        var center0 = (Vector2)Call(level, "ChooserSlotCenterForTest", 0)!;
        var slotRect0 = (Rect2)Call(level, "ChooserSeedSlotRect", 0, sevenRows)!;
        var (seedLocalX0, seedLocalY0) = SeedChooserLayout.ChooserPosition(0, sevenRows);
        Check($"{stage}: grid hit-test rect/centre follow the shifted packets (seed0 centre {seedLocalX0 + 25 - _half:0.##},{seedLocalY0 + 35:0.##})",
            Near(center0, new Vector2(seedLocalX0 - _half + 25f, seedLocalY0 + 35f), 0.02f) &&
            NearRect(slotRect0, new Rect2(seedLocalX0 - _half, seedLocalY0, 50f, 70f)),
            $"center0={center0} slotRect0={slotRect0}");
        return menu;
    }

    private void CheckPreviewArea(LevelScene level, string stage)
    {
        var cam = FloatOf(Prop(level, "StageCameraX"));
        var panelRight = 465f - _half;
        var candidates = 0; var hitOk = false; var rightOfPanel = true; var minX = float.MaxValue; var hitCount = 0;
        if (Call(level, "ActivePreviewActors") is IEnumerable actors)
        {
            foreach (var item in actors)
            {
                if (item is not Actor actor || !actor.State.IsZombie || !actor.State.IsAlive) continue;
                var (x, y, width, height) = SeedChooserLayout.PreviewZombieScreenRect(actor.State.X, actor.State.Y, cam);
                candidates++;
                minX = MathF.Min(minX, x);
                if (x < panelRight - 0.01f) rightOfPanel = false;
                var center = new Vector2(x + width * 0.5f, y + height * 0.5f);
                if (Call(level, "ChooserPreviewZombieAt", center) != null)
                {
                    hitCount++;
                    _previewPoint = center;
                }
                hitOk = hitCount > 0;
            }
        }
        Check($"{stage}: preview zombie hit area remains in the preview strip right of the shifted panel",
            candidates > 0 && hitOk && rightOfPanel && hitCount > 0 && minX >= panelRight - 0.01f,
            $"actors={candidates} hits={hitCount} minRectX={minX:F2} panelRight={panelRight:F2} camera={cam:F2}");
    }

    private async Task RunAsync()
    {
        try
        {
            await Frames(3);
            var transition = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition autoload is absent");
            Check("start: StartupTransition idle and no mid-level resume in the fresh isolated profile",
                !transition.IsTransitioning && transition.PendingLevelId == null &&
                UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate()) == null);

            // ---------------- 1. fresh entry through the real menu/Award route
            transition.RequestBattle(_levelId);
            var level = await WaitForLevelScene(null, 1800, "initial-entry");
            await WaitForTransitionIdle("initial-entry");
            var rt = (LevelRuntime)Raw(level, "_runtime")!;
            var reached = await WaitUntil(() => rt.Phase == LevelPhase.Chooser && Raw(level, "_chooserUiPhase")?.ToString() == "Interactive", 1800);
            RefreshViewport();
            Check("initial: 1-2 reaches the interactive seed chooser", reached && rt.Phase == LevelPhase.Chooser,
                $"phase={rt.Phase} ui={Raw(level, "_chooserUiPhase")} timeline={rt.TimelineTick}");
            if (!reached) throw new TimeoutException("initial chooser never became interactive");
            await Frames(2);
            GD.Print($"R108 METRIC initial state {WidescreenLayout.DescribeState()} root={level.Position} offset={_offset} half={_half}");
            if (_expect == "wide")
                Check("viewport: real 16:9 window gives the 1066x600 logical span with O=133",
                    MathF.Abs(_visible.X - 1066f) < 0.2f && MathF.Abs(_visible.Y - 600f) < 0.2f && MathF.Abs(_half - 133f) < 0.1f,
                    $"visible={_visible} offset={_offset}");
            else
                Check("viewport: 4:3 keeps the original 800x600 span with O=0",
                    MathF.Abs(_visible.X - 800f) < 0.1f && MathF.Abs(_visible.Y - 600f) < 0.1f && _half < 0.01f,
                    $"visible={_visible} offset={_offset}");
            Check("initial: content root stays centered at (O,0)", Near(level.Position, _offset), $"root={level.Position} offset={_offset}");
            var menu = CheckChooserAnchors(level, "initial");
            CheckPreviewArea(level, "initial");
            await Shot($"01_initial_chooser_{_tag}");

            // Hover the leftmost grid packet: tooltip must clamp inside the left-anchored layout.
            var slot0Center = (Vector2)Call(level, "ChooserSlotCenterForTest", 0)!;
            await MoveHoverAsync(_offset + slot0Center);
            await Frames(2);
            var gridTip = (Rect2)(Raw(level, "_chooserLastTooltipRect") ?? default(Rect2));
            Check("initial: grid packet hover tooltip is fully inside the visible span at the left-anchored position",
                gridTip.Size.X > 0f && gridTip.Size.Y > 0f && gridTip.Position.X >= -_half - 0.01f &&
                gridTip.End.X <= 800f + _half + 0.01f && _offset.X + gridTip.Position.X >= -0.01f &&
                _offset.X + gridTip.End.X <= _visible.X + 0.01f,
                $"tip={gridTip} screenX={_offset.X + gridTip.Position.X:F1}..{_offset.X + gridTip.End.X:F1} half={_half}");
            await Shot($"02_grid_tooltip_{_tag}");

            // Hover the preview zombie strip: its tooltip must stay right of the shifted panel.
            await MoveHoverAsync(_offset + _previewPoint);
            await Frames(2);
            var zombieTip = (Rect2)(Raw(level, "_chooserLastTooltipRect") ?? default(Rect2));
            Check("initial: preview zombie hover tooltip stays right of the shifted panel and inside the visible span",
                zombieTip.Size.X > 0f && zombieTip.Size.Y > 0f && zombieTip.Position.X >= 465f - _half - 0.01f &&
                zombieTip.End.X <= 800f + _half + 0.01f && _offset.X + zombieTip.End.X <= _visible.X + 0.01f,
                $"point={_previewPoint} tip={zombieTip} screenX={_offset.X + zombieTip.Position.X:F1}..{_offset.X + zombieTip.End.X:F1} panelRightScreen={_offset.X + 465f - _half:F1}");
            await Shot($"02b_preview_tooltip_{_tag}");

            var audio0 = (LevelAudioBridge)Raw(level, "_audio")!;
            var initTrack = audio0.LastMusicTrack;
            var initStart = audio0.LastMusicStartAt;
            var initLoop = audio0.LastMusicLoopOffset;
            Check("initial: preview music chooseyourseeds is playing from the original data start",
                initTrack == "chooseyourseeds" && audio0.MusicPlayCount == 1 && MusicLive("chooseyourseeds") && Math.Abs(initStart) < 0.000001,
                $"bridge={initTrack} start={initStart:F6} loop={initLoop:F6} plays={audio0.MusicPlayCount} {AudioDetail()}");

            if (_half > 0.01f)
            {
                var oldMenuPoint = _offset + new Vector2(681f + 58.5f, 18f);
                await MoveHoverAsync(oldMenuPoint);
                await ClickAsync(oldMenuPoint);
                Check("wide: old centered Menu location is no longer a Menu hit target (only the +O stone opens pause)",
                    !Flag(level, "_paused") && Raw(level, "_chooserUiPhase")?.ToString() == "Interactive",
                    $"paused={Flag(level, "_paused")} ui={Raw(level, "_chooserUiPhase")} oldPoint={oldMenuPoint}");
            }

            // Real click on the right-anchored Menu stone; then Esc closes pause back to chooser.
            await MoveHoverAsync(_offset + menu.GetCenter());
            await Shot($"03_menu_hover_{_tag}");
            await ClickAsync(_offset + menu.GetCenter());
            Check("menu: real click on the right-anchored Menu stone opens the pause menu",
                Flag(level, "_paused") && !Flag(level, "_confirmLeaveGame") && Raw(level, "_chooserUiPhase")?.ToString() == "Interactive",
                $"paused={Flag(level, "_paused")} ui={Raw(level, "_chooserUiPhase")} point={_offset + menu.GetCenter()}");
            await Shot($"04_chooser_menu_open_{_tag}");
            PushKey(Key.Escape);
            await Frames(4);
            Check("menu: Escape closes the pause back to the same interactive chooser",
                !Flag(level, "_paused") && !GetTree().Paused && Raw(level, "_chooserUiPhase")?.ToString() == "Interactive",
                $"paused={Flag(level, "_paused")} tree={GetTree().Paused} ui={Raw(level, "_chooserUiPhase")}");

            // ---------------- 2. pick 3 through real viewport clicks on the shifted grid
            var seeds = (IList)(Raw(level, "_chooserSeeds") ?? throw new Exception("_chooserSeeds missing"));
            var picks = new List<object>();
            foreach (var seed in seeds)
            {
                if (Raw(seed, "State")?.ToString() == "InChooser") picks.Add(seed);
                if (picks.Count == 3) break;
            }
            var expectedIds = picks.Select(seed => Raw(seed, "SeedId")?.ToString() ?? string.Empty).ToList();
            var required = IntOf(Call(level, "RequiredChooserCount"));
            var halfInt = Mathf.RoundToInt(_half);
            var pickOk = picks.Count == 3;
            for (var pick = 0; pick < picks.Count; pick++)
            {
                var seed = picks[pick];
                var seedIndex = IntOf(Raw(seed, "SeedIndex"));
                var slotCenter = (Vector2)Call(level, "ChooserSlotCenterForTest", seedIndex)!;
                await ClickAsync(_offset + slotCenter);
                var flying = Raw(seed, "State")?.ToString() == "FlyingToBank";
                if (pick == 0) await Shot($"05_pick0_flight_{_tag}");
                Call(level, "AdvanceChooserForTest", 40);
                await NextFrame();
                var landed = Raw(seed, "State")?.ToString() == "InBank" && IntOf(Raw(seed, "SeedIndexInBank")) == pick &&
                    IntOf(Raw(seed, "X")) == SeedChooserLayout.BankPacketX(pick, required) - halfInt && IntOf(Raw(seed, "Y")) == 8;
                Check($"pick{pick}: real click on shifted grid cell starts flight and lands in left-anchored bank slot {pick}",
                    flying && landed,
                    $"state={Raw(seed, "State")} X={Raw(seed, "X")} want={SeedChooserLayout.BankPacketX(pick, required) - halfInt} Y={Raw(seed, "Y")} center={slotCenter}");
                pickOk &= flying && landed;
            }
            var selectionNow = Strings(Raw(level, "_chooserSelection"));
            Check("picks: three real shifted-grid clicks fill bank slots 0..2 and record the ordered selection",
                pickOk && SameSeq(selectionNow, expectedIds) && IntOf(Raw(level, "_chooserSeedsInBank")) == 3,
                $"selection={Join(selectionNow)} expected={Join(expectedIds)} inBank={Raw(level, "_chooserSeedsInBank")}");
            await MoveHoverAsync(_offset + new Vector2(720f, 300f));
            await Shot($"06_picked3_{_tag}");

            // Hover the banked slot0 as well (tooltip must remain fully visible).
            var slot0screen = _offset + new Vector2(IntOf(Raw(picks[0], "X")) + 25f, 8f + 35f);
            await MoveHoverAsync(slot0screen);
            await Frames(2);
            var bankTip = (Rect2)(Raw(level, "_chooserLastTooltipRect") ?? default(Rect2));
            Check("picks: banked slot0 tooltip is fully inside the visible span at the left-anchored bank",
                bankTip.Size.X > 0f && bankTip.Size.Y > 0f && bankTip.Position.X >= -_half - 0.01f &&
                bankTip.End.X <= 800f + _half + 0.01f && _offset.X + bankTip.Position.X >= -0.01f &&
                _offset.X + bankTip.End.X <= _visible.X + 0.01f,
                $"tip={bankTip} screenX={_offset.X + bankTip.Position.X:F1}..{_offset.X + bankTip.End.X:F1}");
            await Shot($"07_bank_tooltip_{_tag}");

            // ---------------- 3. Menu -> MAIN MENU -> LEAVE GAME YES (real save) -> MainMenu
            await ClickAsync(_offset + menu.GetCenter());
            Check("exit: right-anchored Menu opens pause while three packets are banked", Flag(level, "_paused"), $"paused={Flag(level, "_paused")}");
            await Shot($"08_pause_before_leave_{_tag}");
            var pauseMainMenu = (Rect2)(typeof(LevelScene).GetField("PauseMainMenuRect", F)?.GetValue(null) ?? default(Rect2));
            await ClickAsync(_offset + pauseMainMenu.GetCenter());
            Check("exit: pause MAIN MENU opens the Leave Game? confirmation", Flag(level, "_confirmLeaveGame"), $"confirmLeave={Flag(level, "_confirmLeaveGame")}");
            await Shot($"09_leave_confirm_{_tag}");
            var leaveYes = (Rect2)(typeof(LevelScene).GetField("LeaveGameYesRect", F)?.GetValue(null) ?? default(Rect2));
            await ClickAsync(_offset + leaveYes.GetCenter());
            var toMenu = await WaitUntil(() => GetTree().CurrentScene is Control c && c.Name == "MainMenu" && GodotObject.IsInstanceValid(c), 600);
            Check("exit: LEAVE GAME YES returns to the real MainMenu scene", toMenu, $"current={GetTree().CurrentScene?.Name}");
            if (!toMenu) throw new TimeoutException("MainMenu did not open after Leave Game YES");
            await Frames(4);
            GD.Print($"R108 METRIC after-leave audio {AudioDetail()}");
            var stopped = await WaitUntil(() => Track() != "chooseyourseeds", 240);
            Check("exit: previous chooser preview music ended after leaving to the main menu", stopped, AudioDetail());
            await Shot($"10_main_menu_{_tag}");

            var profile = UserProfileStore.LoadOrCreate();
            var slot = UserProfileStore.LoadMidlevelResume(profile);
            Check("exit: LEAVE GAME saved a mid-level resume slot for the level with the chosen packets",
                slot != null && slot.LevelId == _levelId, $"slotLevel={slot?.LevelId ?? "<none>"} bytes={slot?.Payload.Length ?? 0}");
            if (slot == null) throw new InvalidOperationException("Leave Game did not create a resume slot");
            if (!LevelRuntime.TryParseMidlevelSnapshot(slot.Payload, out var savedSnapshot, out var parseError))
                throw new InvalidOperationException("saved resume payload failed to parse: " + parseError);
            var savedChooser = Strings(savedSnapshot.ChooserSelection);
            var savedOk = savedSnapshot.LevelId == _levelId && savedSnapshot.Phase == nameof(LevelPhase.Chooser) &&
                          SameSeq(savedChooser, expectedIds) && savedSnapshot.BattleTick == 0 && savedSnapshot.TimelineTick == 4250;
            Check("exit: saved snapshot keeps the ordered ChooserSelection (schema fields unchanged)", savedOk,
                $"level={savedSnapshot.LevelId} phase={savedSnapshot.Phase} tick={savedSnapshot.TargetTick} timeline={savedSnapshot.TimelineTick} chooser={Join(savedChooser)} expected={Join(expectedIds)}");

            // ---------------- 4. re-enter from the main menu (same StartupTransition entry point)
            var transition2 = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition missing on re-entry");
            Check("reload: StartupTransition is idle before RequestBattle from MainMenu", !transition2.IsTransitioning);
            transition2.RequestBattle(_levelId);
            var resumed = await WaitForLevelScene(level, 1800, "resume-entry");
            var promptOpen = await WaitUntil(() => Flag(resumed, "_resumePrompt"), 600);
            await WaitForTransitionIdle("resume-entry");
            RefreshViewport();
            var rrt = (LevelRuntime)Raw(resumed, "_runtime")!;
            Check("reload: real RequestBattle built a new LevelScene showing the Continue Game? prompt",
                promptOpen && Flag(resumed, "_resumePrompt") && GetTree().Paused && rrt.Phase == LevelPhase.Chooser,
                $"newInstance={!ReferenceEquals(resumed, level)} prompt={Flag(resumed, "_resumePrompt")} treePaused={GetTree().Paused} phase={rrt.Phase}");
            await Frames(2);
            GD.Print($"R108 METRIC resume-prompt state {WidescreenLayout.DescribeState()} root={resumed.Position} offset={_offset} half={_half}");
            if (_expect == "wide")
                Check("reload: 16:9 span/O are identical after the MainMenu round-trip",
                    MathF.Abs(_visible.X - 1066f) < 0.2f && MathF.Abs(_half - 133f) < 0.1f, $"visible={_visible} offset={_offset}");
            else
                Check("reload: 4:3 span/O are identical after the MainMenu round-trip",
                    MathF.Abs(_visible.X - 800f) < 0.1f && _half < 0.01f, $"visible={_visible} offset={_offset}");
            var restored = Strings(rrt.RestoredChooserSelection);
            Check("reload: the saved chooser selection came back from the real save slot",
                SameSeq(restored, expectedIds), $"restored={Join(restored)} expected={Join(expectedIds)}");
            var phaseBefore = Raw(resumed, "_chooserUiPhase")?.ToString() ?? string.Empty;
            var ageBefore = IntOf(Raw(resumed, "_chooserAgeTicks"));
            var panelBefore = FloatOf(Call(resumed, "ChooserPanelOffsetY"));
            var bankBefore = FloatOf(Call(resumed, "ChooserBankOffsetY"));
            var drawBefore = FloatOf(Call(resumed, "ChooserInBankPacketDrawYForTest", 0));
            Check("reload: fresh chooser state is reset to SlidingIn age=0 under the paused Continue prompt (no stale Interactive/age state)",
                phaseBefore == "SlidingIn" && ageBefore == 0 && MathF.Abs(panelBefore - 516f) < 0.01f && MathF.Abs(bankBefore + 87f) < 0.01f,
                $"phase={phaseBefore} age={ageBefore} panelOffsetY={panelBefore:F2} bankOffsetY={bankBefore:F2}");
            Check("reload: restored InBank packets ride the bank slide-in Y (age0: 8-87=-79, not floating at y=8)",
                MathF.Abs(drawBefore + 79f) < 0.01f, $"drawY={drawBefore:F2} bankOffsetY={bankBefore:F2}");
            var rseeds = (IList)(Raw(resumed, "_chooserSeeds") ?? throw new Exception("_chooserSeeds missing after reload"));
            var restoredRestOk = true; var restoredFirstBad = string.Empty;
            for (var i = 0; i < expectedIds.Count; i++)
            {
                object? found = null;
                foreach (var s in rseeds)
                    if (Raw(s, "State")?.ToString() == "InBank" && IntOf(Raw(s, "SeedIndexInBank")) == i) { found = s; break; }
                var expectX = SeedChooserLayout.BankPacketX(i, required) - halfInt;
                if (found == null || IntOf(Raw(found, "X")) != expectX || IntOf(Raw(found, "Y")) != 8 ||
                    (Raw(found, "SeedId")?.ToString() ?? string.Empty) != expectedIds[i])
                { restoredRestOk = false; restoredFirstBad = $"slot{i} got={found}:{Raw(found, "X")},{Raw(found, "Y")} want={expectX},8 {expectedIds[i]}"; break; }
            }
            Check("reload: restored packets are the saved ids, already InBank at anchored slots 0..2 rest positions",
                restoredRestOk && IntOf(Raw(resumed, "_chooserSeedsInBank")) == 3 && IntOf(Raw(resumed, "_chooserSeedsInFlight")) == 0,
                restoredRestOk ? $"slots x={string.Join("/", Enumerable.Range(0, 3).Select(i => SeedChooserLayout.BankPacketX(i, required) - halfInt))}" : restoredFirstBad);
            var rsection = Strings(Raw(resumed, "_chooserSelection"));
            Check("reload: scene chooser selection equals the restored save selection", SameSeq(rsection, expectedIds), $"selection={Join(rsection)}");

            var raudio = (LevelAudioBridge)Raw(resumed, "_audio")!;
            Check("reload: preview music restarts for the restored chooser while Continue Game? is open",
                Track() == "chooseyourseeds" && raudio.LastMusicTrack == "chooseyourseeds" && raudio.MusicPlayCount == 1 &&
                raudio.LastMusicLoopOffset == initLoop && raudio.LastMusicStartAt == initStart,
                $"bridge={raudio.LastMusicTrack} count={raudio.MusicPlayCount} start={raudio.LastMusicStartAt:F6} loop={raudio.LastMusicLoopOffset:F6} {AudioDetail()}");
            await Shot($"11_resume_prompt_{_tag}");

            // ---------------- 5. real Continue click; sample every frame through slide-in
            var continueRect = (Rect2)(typeof(LevelScene).GetField("ResumePromptContinueRect", F)?.GetValue(null) ?? default(Rect2));
            var continuePoint = _offset + continueRect.GetCenter();
            await MoveHoverAsync(continuePoint);
            _leftHeld = true;
            PushButton(continuePoint, true);
            await NextFrame();
            _leftHeld = false;
            PushButton(continuePoint, false);
            await NextFrame();
            Check("resume: real Continue click closes the prompt and unpauses the tree",
                !Flag(resumed, "_resumePrompt") && !GetTree().Paused && GetTree().CurrentScene == resumed,
                $"prompt={Flag(resumed, "_resumePrompt")} treePaused={GetTree().Paused}");

            var rows = new List<string>
            {
                "frame,ageTicks,uiPhase,panelOffsetY,bankOffsetY,slot0SeedY,slot0DrawY,slot0ScreenTopY,deltaDrawVsRide"
            };
            var slideFrames = 0;
            var allRide = true;
            var maxDelta = 0f;
            var minBankOff = 0f;
            var maxBankOff = -999f;
            var minAge = int.MaxValue;
            var maxAge = int.MinValue;
            var shotAge = -1;
            var endedInteractive = false;
            for (var frame = 0; frame < 400; frame++)
            {
                await NextFrame();
                var phase = Raw(resumed, "_chooserUiPhase")?.ToString() ?? string.Empty;
                var age = IntOf(Raw(resumed, "_chooserAgeTicks"));
                var bankOff = FloatOf(Call(resumed, "ChooserBankOffsetY"));
                var panelOff = FloatOf(Call(resumed, "ChooserPanelOffsetY"));
                var nowSeeds = (IList)(Raw(resumed, "_chooserSeeds") ?? throw new Exception("_chooserSeeds missing in slide"));
                object? slot0 = null;
                foreach (var s in nowSeeds)
                    if (Raw(s, "State")?.ToString() == "InBank" && IntOf(Raw(s, "SeedIndexInBank")) == 0) { slot0 = s; break; }
                var sy = slot0 == null ? float.NaN : FloatOf(Raw(slot0, "Y"));
                var drawY = FloatOf(Call(resumed, "ChooserInBankPacketDrawYForTest", 0));
                var delta = drawY - (sy + bankOff);
                rows.Add(string.Create(CultureInfo.InvariantCulture, $"{frame},{age},{phase},{panelOff:F3},{bankOff:F3},{sy:F3},{drawY:F3},{_offset.Y + drawY:F3},{delta:F4}"));
                if (phase == "SlidingIn")
                {
                    slideFrames++;
                    minAge = Math.Min(minAge, age);
                    maxAge = Math.Max(maxAge, age);
                    minBankOff = MathF.Min(minBankOff, bankOff);
                    maxBankOff = MathF.Max(maxBankOff, bankOff);
                    maxDelta = MathF.Max(maxDelta, MathF.Abs(delta));
                    if (MathF.Abs(delta) > 0.01f) allRide = false;
                    if (shotAge < 0 && age >= 7) { shotAge = age; await Shot($"12_resume_slidein_{_tag}_age{age}"); }
                }
                if (phase == "Interactive") { endedInteractive = true; break; }
            }
            File.WriteAllLines(Path.Combine(_outDir, $"slide_restore_{_tag}.csv"), rows);
            Check("resume: sampled the restored chooser across its real 25-tick slide-in to Interactive",
                endedInteractive && slideFrames >= 5 && minBankOff < -1f && maxBankOff < 0.01f && shotAge >= 0,
                $"slidingFrames={slideFrames} age={minAge}..{maxAge} bankOffset={minBankOff:F2}..{maxBankOff:F2} shotAge={shotAge}");
            Check("resume: restored packets ride the bank slide-in Y on every sampled frame (same Y as bank silhouettes; no floating packet)",
                allRide && maxDelta < 0.01f && slideFrames >= 5,
                $"maxDelta={maxDelta:F4}px rows={rows.Count} shotAge={shotAge}");

            CheckChooserAnchors(resumed, "resumed-interactive");
            var phaseAfter = Raw(resumed, "_chooserUiPhase")?.ToString() ?? string.Empty;
            var startEnabled = Prop(resumed, "ChooserStartEnabled") is bool enabled && enabled;
            Check("resume: chooser is Interactive after slide-in with saved selection and Start enabled",
                phaseAfter == "Interactive" && IntOf(Raw(resumed, "_chooserSeedsInBank")) == 3 &&
                startEnabled && MathF.Abs(FloatOf(Call(resumed, "ChooserPanelOffsetY"))) < 0.01f &&
                MathF.Abs(FloatOf(Call(resumed, "ChooserBankOffsetY"))) < 0.01f &&
                MathF.Abs(FloatOf(Call(resumed, "ChooserInBankPacketDrawYForTest", 0)) - 8f) < 0.01f,
                $"phase={phaseAfter} inBank={Raw(resumed, "_chooserSeedsInBank")} startEnabled={startEnabled} " +
                $"panel={Call(resumed, "ChooserPanelOffsetY")} bank={Call(resumed, "ChooserBankOffsetY")} drawY={Call(resumed, "ChooserInBankPacketDrawYForTest", 0)}");
            Check("resume: preview music is live and unpaused after real Continue click", MusicLive("chooseyourseeds"), AudioDetail());
            await MoveHoverAsync(_offset + new Vector2(5f, 595f));
            await Shot($"13_resumed_interactive_{_tag}");

            // ---------------- 6. Let's Rock -> normal battle handoff with the restored cards
            var startRect = (Rect2)Call(resumed, "ChooserStartRect")!;
            await ClickAsync(_offset + startRect.GetCenter());
            await Frames(2);
            Check("resume: real Let's Rock confirms the restored selection",
                rrt.Phase != LevelPhase.Chooser && SameSeq(rrt.ChooserSelected, expectedIds),
                $"phase={rrt.Phase} selected={Join(rrt.ChooserSelected)} expected={Join(expectedIds)}");
            var reachedBattle = await WaitUntil(() => rrt.Phase == LevelPhase.Battle, 1500);
            await Frames(3);
            var battleIds = rrt.BattleCards.Select(card => card.SeedId).ToList();
            Check("resume: the continued level reaches Battle with exactly the restored cards",
                reachedBattle && rrt.Phase == LevelPhase.Battle && rrt.BattleCards.Count == 3 && SameSeq(battleIds, expectedIds),
                $"battle={reachedBattle} phase={rrt.Phase} cards={Join(battleIds)} expected={Join(expectedIds)} tick={rrt.TimelineTick}");
            Check("resume: battle music takes over after the resumed preview (chooseyourseeds is replaced)",
                Track() != "chooseyourseeds" && Track().StartsWith("mainmusic", StringComparison.Ordinal), AudioDetail());
            await Shot($"14_resumed_battle_{_tag}");

            GD.Print($"R108 RESULT tag={_tag} expect={_expect} checks={_checks} failures={_failures} visible={_visible.X}x{_visible.Y} half={_half:F2}");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr($"R108 EXCEPTION tag={_tag}: {exception}");
        }
        finally
        {
            GD.Print($"R108 SUMMARY tag={_tag} expect={_expect} checks={_checks} failures={_failures}");
            await Frames(2);
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
    }
}
