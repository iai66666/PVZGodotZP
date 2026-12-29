using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>Probe-only hooks: no production rule depends on these members.</summary>
public partial class ZenGardenScene
{
    internal bool ProbeMenuButtonVisible => MenuButtonVisible;
    internal bool ProbeStoreButtonVisible => StoreButtonVisible;
    internal bool ProbeStoreButtonUsable => StoreButtonUsable;
    internal bool ProbeAllPlantsFertilized => ZenGardenRules.AllPlantsHaveBeenFertilized(State);
    internal void ProbeAdvanceDave() => AdvanceDaveDialogue();
    internal void ProbeTryPickUpTool(ZenTool tool) => TryPickUpTool(tool);
    internal void ProbeWaterView(int i) { if (i >= 0 && i < _views.Count) WaterPlant(_views[i]); }
    internal void ProbeFertilizeView(int i) { if (i >= 0 && i < _views.Count) FertilizePlant(_views[i]); }
    internal void ProbeApplyFeedingAt(int x, int y, ZenTool tool) => ApplyFeedingTool(x, y, tool, false);
    internal void ProbeOpenStore() => OpenZenStore();
    internal void ProbeSwitchGarden(GardenKind kind) => SwitchGarden(kind);
    internal void ProbeTick(int count) { for (var i = 0; i < count; i++) Tick100(); }
    internal bool ProbeCanInteract => CanInteractWithBoardButtons;
    internal float ProbeFadeOffsetY => FadeOffsetY;
    internal void ProbeArmFadeCounter(int counter) { _zenFading = false; _stateCounter = counter; }
    internal void ProbeMouseMove(Vector2 p) { _pointer = p; _pointerInside = true; ResetFade(); }
    internal void ProbeAdvanceClock(long seconds)
    {
        if (_clock is ZenFixedClock fixedClock)
            fixedClock.Set(fixedClock.UnixNow + seconds, fixedClock.LocalNow.AddSeconds(seconds));
    }
    internal void ProbeHideForeground()
    {
        if (_entityLayer != null) _entityLayer.Visible = false;
        if (_bottomHudLayer != null) _bottomHudLayer.Visible = false;
        if (_plantOverlayLayer != null) _plantOverlayLayer.Visible = false;
        if (_hudLayer != null) _hudLayer.Visible = false;
        if (_topHudLayer != null) _topHudLayer.Visible = false;
        if (_dialogLayer != null) _dialogLayer.Visible = false;
        if (_shadowLayer != null) _shadowLayer.Visible = false;
    }
    internal void ProbeSetPointer(Vector2 point)
    {
        _pointer = point;
        _pointerInside = true;
        _probe?.HoldPointer(point);
    }
    internal void ProbePointerDown(Vector2 point, bool right = false)
    {
        _pointer = point;
        _pointerInside = true;
        _probe?.HoldPointer(point);
        HandlePointerDown(point, right);
    }
    internal Vector2 ProbeViewPixel(int i) => i >= 0 && i < _views.Count ? new Vector2(_views[i].PixelX, _views[i].PixelY) : new Vector2(-1, -1);
    internal string ProbeStinkyInfo() => _stinky == null ? "none" : $"pos={_stinky.PosX:0.0},{_stinky.PosY:0.0} goal={_stinky.GoalX:0},{_stinky.GoalY:0} state={_stinky.State} vis={_stinkyPlayer?.Visible} z={_stinkyPlayer?.ZIndex} frame={_stinkyPlayer?.CurrentGlobalFrame} scale={_stinkyPlayer?.Scale}";
    internal int ProbeDraggingIndex => _gloveIndex;
    internal int ProbeCartIndex => State == null ? -1 : ZenGardenRules.GetPottedPlantInWheelbarrow(State);
    internal string ProbeStinkyStateName => _stinky?.State.ToString() ?? "none";
    internal bool ProbeStinkyHigh => State != null && StinkyRules.IsStinkyHighOnChocolate(State, _clock);
    internal bool ProbePlantHighOnChocolate(int i)
    {
        var v = i >= 0 && i < _views.Count ? GetPlant(_views[i].Index) : null;
        return v != null && ZenGardenRules.PlantHighOnChocolate(v, _clock);
    }
    internal int ProbeViewCount => _views.Count;
    internal long ProbeFocusedLastChocolate(int i) => (i >= 0 && i < _views.Count ? GetPlant(_views[i].Index)?.LastChocolate : 0) ?? 0;
    internal long ProbeNow() => _clock.UnixNow;
    internal int ProbeAdviceTicksLeft => _adviceTicksLeft;
    internal Vector2 ProbeLastArrowCenter => _lastArrowCenter;
    internal string ProbeDaveMouthSymbol => _daveMouthSymbol;
    internal bool ProbeDaveMouthOverride(out string symbol)
    {
        symbol = string.Empty;
        if (_davePlayer != null && _davePlayer.TrackImageOverrides.TryGetValue("Dave_mouths", out var found) && !string.IsNullOrEmpty(found))
        {
            symbol = found;
            return true;
        }
        return false;
    }
    /// <summary>Applies a mouth-tagged line to the real Dave face code, checks the Dave_mouths
    /// override, then restores the live tutorial text.</summary>
    internal bool ProbeTestDaveMouth(string taggedLine)
    {
        if (_davePlayer == null) return false;
        var old = _daveText;
        _daveText = taggedLine;
        UpdateDaveFace();
        var applied = _davePlayer.TrackImageOverrides.TryGetValue("Dave_mouths", out var sym) &&
                      sym == "IMAGE_REANIM_CRAZYDAVE_MOUTH1";
        _daveText = old;
        UpdateDaveFace();
        return applied;
    }
    internal bool ProbeDaveBlinkAttached => _daveBlinkAttached;
    internal bool ProbeDaveEyeHidden => _davePlayer?.HiddenTracks.Contains("Dave_eye") == true;
    internal bool ProbeDaveBlinkInline => _daveBlink?.InlineAttached == true;
    internal bool ProbeCursorPreviewVisible => _cursorPreview?.Visible == true;
    internal float ProbeCursorPreviewScale => _cursorPreview?.Layout.PotScale ?? 0f;
    internal bool ProbeCursorPreviewDrawPot => _cursorPreview?.Layout.DrawPot ?? false;
    internal bool ProbeCursorGhostVisible => _cursorGhost?.Visible == true;
    internal Vector2 ProbePointer => _pointer;
    internal Vector2 ProbeCursorPreviewPosition => _cursorPreview?.Position ?? Vector2.Zero;
    internal int ProbeShadowEligibleCount
    {
        get
        {
            if (_actorCatalog == null) return 0;
            var n = 0;
            foreach (var v in _views)
            {
                var p = GetPlant(v.Index);
                if (p == null || p.Age == PottedPlantAge.Sprout) continue;
                if (_actorCatalog.TryGetByLegacyId(p.Seed, out var actor) && actor?.Shadow != null) n++;
            }
            return n;
        }
    }
    internal int ProbeShadowCount => _garden == GardenKind.Main ? 0 : ProbeShadowEligibleCount;
    internal int ProbeViewNeed(int i)
    {
        if (i < 0 || i >= _views.Count) return -1;
        var p = GetPlant(_views[i].Index);
        return p == null ? -1 : (int)ZenGardenRules.GetPlantsNeed(p, _clock);
    }
    internal string ProbeViewDescription(int i)
    {
        if (i < 0 || i >= _views.Count) return "(none)";
        var v = _views[i]; var p = GetPlant(v.Index);
        return $"index={v.Index} seed={p?.Seed} age={p?.Age} pixel=({v.PixelX},{v.PixelY}) pot={v.HasPot} need={(p != null ? ZenGardenRules.GetPlantsNeed(p, _clock) : PottedPlantNeed.None)}";
    }
    internal void ProbeSeedFixturePlant(string seed, int gridX, int gridY, PottedPlantAge age = PottedPlantAge.Full,
        PottedPlantNeed need = PottedPlantNeed.None, long lastWateredOffset = 0, long lastFulfilledOffset = 0,
        int timesFed = 0)
    {
        var state = ZenGardenProfiles.EnsureState(_profile);
        var spec = ZenGardenRules.CreatePotted(seed, _rng);
        spec.Age = age;
        spec.Need = need;
        spec.TimesFed = timesFed;
        spec.DrawVariation = DrawVariation.Normal;
        spec.FeedingsPerGrow = 3;
        spec.Garden = _garden;
        spec.X = gridX; spec.Y = gridY;
        spec.LastWatered = _clock.UnixNow - lastWateredOffset;
        spec.LastNeedFulfilled = lastFulfilledOffset <= 0 ? 0 : _clock.UnixNow - lastFulfilledOffset;
        state.Plants.Add(spec);
        _profile.ZenGarden = state;
        RebuildViews();
    }
    internal void ProbeSeedTutorialTaintedProfile()
    {
        _profile.Level = 45;
        _profile.AdventureFinished = false;
        _profile.ZenGarden = new ZenGardenState();
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        RebuildViews();
    }

    // ---- RED round audit observation helpers -------------------------------------------
    internal int ProbeCoinCount => _coins.Count;
    internal int ProbeCollectedCoinCount { get { var n = 0; foreach (var c in _coins) if (c.Collected) n++; return n; } }
    internal void ProbeSetStinkyPos(float x, float y) { if (_stinky != null) { _stinky.PosX = x; _stinky.PosY = y; } }
    internal bool ProbeMarigoldPetalColored(int i)
    {
        if (i < 0 || i >= _views.Count) return false;
        var v = _views[i];
        var p = GetPlant(v.Index);
        if (p == null || v.Plant == null || !GodotObject.IsInstanceValid(v.Plant)) return false;
        if (ZenPottedIconRules.MarigoldPetalColor(p.DrawVariation) is not { } expected) return false;
        return v.Plant.HasTrackColorOverride("Marigold_petals") &&
               v.Plant.EffectiveTintForTrack("Marigold_petals").IsEqualApprox(expected);
    }
    internal Vector2 ProbeViewPlantDelta(int i)
    {
        if (i < 0 || i >= _views.Count) return new Vector2(-999, -999);
        var v = _views[i];
        return v.Plant == null ? new Vector2(-999, -999) : v.Plant.Position - new Vector2(v.PixelX, v.PixelY);
    }
    internal int ProbeSellIndex => _sellIndex;
    internal void ProbeSetArrow(bool on) => _tutorialArrowWatering = on;
    internal Texture2D? ProbeTexture(string path) => _assets.Texture(path);
    internal StinkyRuntimeState? ProbeStinky => _stinky;
    internal ReanimPlayer? ProbeStinkyPlayer => _stinkyPlayer;
    internal void ProbePickStinkyGoal() => PickStinkyGoal();
    internal void ProbeClearCoins() { foreach (var c in _coins) c.Destroy(); _coins.Clear(); }
    internal void ProbePinCoin(int i, float x, float y)
    {
        if (i < 0 || i >= _coins.Count) return;
        var c = _coins[i]; c.X = x; c.Y = y; c.VelX = 0f; c.VelY = 0f; c.HitGround = true; c.GroundY = (int)MathF.Round(y);
    }
    internal void ProbeLandCoin(int i) { if (i < 0 || i >= _coins.Count) return; var c = _coins[i]; c.Y = c.GroundY; c.VelX = 0; c.VelY = 0; c.HitGround = true; }
    internal float ProbeCoinY(int i) => i >= 0 && i < _coins.Count ? _coins[i].Y : -1f;
    internal float ProbeCoinX(int i) => i >= 0 && i < _coins.Count ? _coins[i].X : -1f;
    internal int ProbeCoinGroundY(int i) => i >= 0 && i < _coins.Count ? (int)_coins[i].GroundY : -1;
    internal void ProbeStinkyPlace(StinkyActivity state, float px, float py, float gx, float gy, int goalCounter)
    {
        if (_stinky == null) return;
        _stinky.State = state; _stinky.PosX = px; _stinky.PosY = py; _stinky.GoalX = gx; _stinky.GoalY = gy; _stinky.GoalCounter = goalCounter;
    }
    internal void ProbeStinkyPlay(string anim, bool loop, float fps) => PlayStinkyAnimation(anim, loop, fps);
    internal void ProbeSetCursorTool(ZenTool? tool) => _cursorTool = tool;
    internal string ProbeStinkyAnimName => _stinkyPlayer?.CurrentAnimation?.Name ?? string.Empty;
    internal void ProbeCancelTool() => CancelTool(false);
    internal bool ProbeHasViewAt(Vector2 p) => FindViewAtPixel(p) != null;
    internal int ProbeHighlightedCount => _highlightedPlants.Count;
    internal bool ProbeHighlightedContainsView(int viewIndex) => viewIndex >= 0 && viewIndex < _views.Count && _highlightedPlants.Contains(_views[viewIndex].Index);
    internal string ProbeActiveTooltipText => ActiveTooltip()?.Text ?? string.Empty;
    internal void ProbeSetPressedChrome(int value) => _pressedChrome = value;
    internal void ProbeSetSellPressed(int value) => _sellPressedButton = value;
    internal Rect2 ProbeSellDialogRectLive => BuildSellDialogLayout().Rect;
    internal Rect2 ProbeSellYesRectLive => BuildSellDialogLayout().YesRect;
    internal Rect2 ProbeSellNoRectLive => BuildSellDialogLayout().NoRect;
    internal void ProbeShowAdvice(string key, int ticks = 1500) => ShowAdvice(key, tall: false, ticks: ticks);
    internal string ProbeAdviceFontName => FontAdvice?.Name ?? string.Empty;
    internal string ProbeLevelTitleText => _strings?.Get("ZEN_GARDEN", "Zen Garden") ?? string.Empty;
    internal string ProbeMoneyFontName => FontMoney?.Name ?? string.Empty;
    internal int ProbeCoinBankFade => _coinBankFadeCount;
    internal bool ProbeGoldWatering => ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan;
    internal void ProbeSetGoldWatering(bool on) => _profile.StorePurchases[ZenStoreIds.GoldWateringCan] = on ? 1 : 0;
    internal int ProbeGoldRangeCount(Vector2 p)
    {
        var n = 0;
        foreach (var v in _views)
            if (ZenGardenRules.IsInGoldWateringCanRange(Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Y), v.PixelX, v.PixelY)) n++;
        return n;
    }

}

/// <summary>
/// Command-line probe driver (never active in normal play):
///   --zen-probe=shot      --zen-shot=D:\path.png [--zen-delay=0.8] [--zen-garden=main|mushroom|aquarium]
///   --zen-probe=tutorial  drives the full tutorial chain on a fixed clock and logs ZENPROBE CHECK lines.
///   --zen-probe=wide      runs side-band click assertions and logs state.
/// </summary>
public sealed class ZenProbeDriver
{
    public string Mode { get; }
    public string? ShotPath { get; }
    public float Delay { get; } = 0.8f;
    public bool KeepOpen { get; }
    public IZenClock? Clock { get; }
    public uint? RngSeed { get; }
    public bool BlocksInput { get; private set; }
    public bool HasPointerOverride => PointerOverride.HasValue;
    public Vector2? PointerOverride { get; private set; }
    public void HoldPointer(Vector2 point) => PointerOverride = point;
    public string? GardenArg { get; }
    public string? BgComparePath { get; private set; }

    private bool _started;
    private double _elapsed;
    private int _checks, _failures;

    private ZenProbeDriver(string mode, string? shotPath, float delay, bool keepOpen, string? garden)
    {
        Mode = mode;
        ShotPath = shotPath;
        Delay = delay;
        KeepOpen = keepOpen;
        GardenArg = garden;
        if (mode == "tutorial" || mode == "care" || mode == "audio")
        {
            Clock = new ZenFixedClock(1798406400L); // fixed local time for deterministic needs gating
            RngSeed = 0x5A17C0DEu;
        }
    }

    public static ZenProbeDriver? TryCreate(ZenGardenScene scene, ZenLaunchRequest? request)
    {
        string? mode = null, shot = null, garden = null, bgCompare = null;
        var delay = 0.8f; var keepOpen = false;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal)) continue;
            var text = raw[2..]; var eq = text.IndexOf('=');
            var key = (eq >= 0 ? text[..eq] : text).ToLowerInvariant();
            var value = eq >= 0 ? text[(eq + 1)..] : "true";
            switch (key)
            {
                case "zen-probe": mode = value.ToLowerInvariant(); break;
                case "zen-shot": shot = value; break;
                case "zen-delay": float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out delay); break;
                case "zen-keep-open": keepOpen = value is not ("false" or "0" or "off" or "no"); break;
                case "zen-garden": garden = value.ToLowerInvariant(); break;
                case "zen-bgcompare": bgCompare = value; break;
            }
        }
        if (mode == null && shot == null) return null;
        mode ??= "shot";
        return new ZenProbeDriver(mode, shot, delay, keepOpen, garden) { BgComparePath = bgCompare };
    }

    public void OnReady(ZenGardenScene scene)
    {
        if (Mode == "shot" || Mode == "wide")
            GD.Print($"ZENPROBE MODE {Mode} delay={Delay:0.###} garden={GardenArg ?? "default"} keepOpen={KeepOpen}");
        if (GardenArg != null && Mode != "tutorial")
        {
            var kind = GardenArg switch
            {
                "mushroom" => GardenKind.Mushroom,
                "aquarium" => GardenKind.Aquarium,
                _ => GardenKind.Main,
            };
            scene.ProbeSwitchGarden(kind);
        }
    }

    public void Tick(ZenGardenScene scene, double delta)
    {
        if (Mode == "ui")
        {
            if (!_started) { _started = true; _ = RunUiAuditAsync(scene); }
            return;
        }
        if (Mode == "tutorial")
        {
            if (!_started) { _started = true; _ = RunTutorialAsync(scene); }
            return;
        }
        if (Mode == "care")
        {
            if (!_started) { _started = true; _ = RunCareAsync(scene); }
            return;
        }
        if (Mode == "audio")
        {
            if (!_started) { _started = true; _ = RunAudioAsync(scene); }
            return;
        }
        if (Mode == "fade")
        {
            if (!_started) { _started = true; _ = RunFadeAsync(scene); }
            return;
        }
        if (Mode == "extra")
        {
            if (!_started) { _started = true; _ = RunExtraAsync(scene); }
            return;
        }
        if (Mode == "leave")
        {
            if (!_started) { _started = true; _ = RunLeaveAsync(scene); }
            return;
        }
        if (Mode == "rapid")
        {
            if (!_started) { _started = true; _ = RunRapidAsync(scene); }
            return;
        }
        if (Mode == "trail")
        {
            if (!_started) { _started = true; _ = RunTrailAsync(scene); }
            return;
        }
        if (Mode == "resize")
        {
            if (!_started) { _started = true; _ = RunResizeAsync(scene); }
            return;
        }
        if (Mode == "cursor")
        {
            if (!_started) { _started = true; _ = RunCursorAsync(scene); }
            return;
        }
        if (Mode == "stinky")
        {
            if (!_started) { _started = true; _ = RunStinkyAsync(scene); }
            return;
        }
        if (_started) return;
        _elapsed += delta;
        if (_elapsed < Delay) return;
        _started = true;
        if (Mode == "wide") RunWideChecks(scene);
        if (Mode == "bg") scene.ProbeHideForeground();
        _ = ShotAndQuitAsync(scene);
    }

    private static async Task NextFrame(ZenGardenScene scene)
    {
        if (!GodotObject.IsInstanceValid(scene) || !scene.IsInsideTree()) return;
        await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string name, bool condition, string detail = "")
    {
        _checks++;
        if (!condition) _failures++;
        GD.Print($"ZENPROBE CHECK {(condition ? "PASS" : "FAIL")} {name} {detail}");
    }

    private async Task ShotAndQuitAsync(ZenGardenScene scene, bool quit = true)
    {
        await NextFrame(scene);
        await scene.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!GodotObject.IsInstanceValid(scene) || !scene.IsInsideTree()) return;
        var image = scene.GetViewport().GetTexture().GetImage();
        if (image == null) { GD.PrintErr("ZENPROBE SHOT failed: null image"); if (quit) scene.GetTree().Quit(1); return; }
        var path = ShotPath ?? "res://docs/evidence/v1.0.8/zen-scene/probe-default.png";
        if (!Path.IsPathRooted(path)) path = ProjectSettings.GlobalizePath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var error = image.SavePng(path);
        var snap = scene.ProbeSnapshot();
        GD.Print($"ZENPROBE SHOT path={path} image={image.GetWidth()}x{image.GetHeight()} error={error} " +
                 $"window={DisplayServer.WindowGetSize().X}x{DisplayServer.WindowGetSize().Y} " +
                 $"visible={WidescreenLayout.VisibleSize(scene).X:0.###}x{WidescreenLayout.VisibleSize(scene).Y:0.###} " +
                 $"offset={scene.WsOffsetX:0.###} garden={snap.Garden} plants={snap.Plants} " +
                 $"counter={snap.Counter} fading={snap.Fading} tutorial={snap.Tutorial} dave={snap.DaveIndex} " +
                 $"store={snap.StoreOpen} advice={snap.AdviceKey} arrow={snap.Arrow} stinky=[{scene.ProbeStinkyInfo()}] " +
                 $"waterRect={scene.ToolRect(ZenTool.WateringCan)} menuRect={ZenGardenScene.MenuButtonRect} " +
                 $"state={WidescreenLayout.DescribeState()}");
        if (Mode == "bg" && !string.IsNullOrEmpty(BgComparePath) && error == Error.Ok)
            CompareBackground(scene, image);
        if (quit && !KeepOpen) scene.GetTree().Quit(error == Error.Ok && _failures == 0 ? 0 : 1);
    }

    /// <summary>J02/J03: the 800x600 center of a 1066x600 (or 960x600) capture must be
    /// pixel-identical to the plain 4:3 800x600 background capture (nothing is resampled).</summary>
    private void CompareBackground(ZenGardenScene scene, Image shot)
    {
        var baseline = Image.LoadFromFile(BgComparePath);
        if (baseline == null || baseline.GetWidth() != 800 || baseline.GetHeight() != 600)
        {
            Check("bg.baseline", false, $"baseline={BgComparePath}");
            return;
        }
        var originXf = (shot.GetWidth() - 800f) * 0.5f;
        var originX = Mathf.RoundToInt(originXf);
        if (shot.GetHeight() != 600 || shot.GetWidth() < 800 || MathF.Abs(originXf - originX) > 0.01f)
        {
            GD.Print($"ZENPROBE BG compare skipped (not an exact 1:1 center): shot={shot.GetWidth()}x{shot.GetHeight()} originXf={originXf:0.###}");
            return;
        }
        if (baseline.GetFormat() != Image.Format.Rgba8) baseline.Convert(Image.Format.Rgba8);
        if (shot.GetFormat() != Image.Format.Rgba8) shot.Convert(Image.Format.Rgba8);
        int diff = 0; int maxDelta = 0; int firstX = -1, firstY = -1;
        for (var y = 0; y < 600; y++)
            for (var x = 0; x < 800; x++)
            {
                var a = baseline.GetPixel(x, y); var b = shot.GetPixel(originX + x, y);
                var d = Math.Abs(a.R8 - b.R8) + Math.Abs(a.G8 - b.G8) + Math.Abs(a.B8 - b.B8);
                if (d == 0) continue;
                diff++; if (d > maxDelta) maxDelta = d;
                if (firstX < 0) { firstX = x; firstY = y; }
            }
        Check("bg.centerPixelEqual", diff == 0, $"shot={shot.GetWidth()}x{shot.GetHeight()} originX={originX} diffPixels={diff} maxChannelDelta={maxDelta} first=({firstX},{firstY}) baseline={BgComparePath}");
        // Wing coverage: 1066/960 shots must have non-background columns outside the center.
        if (originX > 0)
        {
            var left = shot.GetPixel(originX - 1, 300); var right = shot.GetPixel(originX + 800, 300);
            Check("bg.leftWingCovered", left.A8 > 0, $"pixel={left}");
            Check("bg.rightWingCovered", right.A8 > 0, $"pixel={right}");
        }
    }

    private void RunWideChecks(ZenGardenScene scene)
    {
        var snap = scene.ProbeSnapshot();
        // Click the side bands (outside the 800 content) with a watering can cursor armed:
        // they must never plant/feed.  Only for active wide viewports.
        var half = scene.WsOffsetX;
        if (half > 2f)
        {
            scene.ProbeSetPointer(new Vector2(-half + 4f, 300f));
            scene.ProbePointerDown(new Vector2(-half + 4f, 300f));
            Check("wide.leftBandNoTool", scene.CursorTool == null, $"cursor={scene.CursorTool}");
            scene.ProbeSetPointer(new Vector2(800f + half - 4f, 300f));
            scene.ProbePointerDown(new Vector2(800f + half - 4f, 300f));
            Check("wide.rightBandNoTool", scene.CursorTool == null, $"cursor={scene.CursorTool}");
            GD.Print($"ZENPROBE WIDE half={half:0.###} span={scene.WsSpan()} water={scene.ToolRect(ZenTool.WateringCan)} " +
                     $"menu={ZenGardenScene.MenuButtonRect} plants={snap.Plants}");
        }
    }

    private async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var start = (long)Time.GetTicksMsec();
        while (!condition() && (long)Time.GetTicksMsec() - start < timeoutMs) await Task.Delay(8);
        return condition();
    }

    private static Vector2 CenterOf(Rect2 r) => new(r.Position.X + r.Size.X * 0.5f, r.Position.Y + r.Size.Y * 0.5f);

    /// <summary>v1.0.11 audio audit: real-window walk through the 1051 Zen sound call sites,
    /// asserting the production AudioDirector Foley journal (row type, file, pitch, 0 dB gain,
    /// 10-tick same-type guard, coin launch/ground/collect, sell dialog and store music).</summary>
    private async Task RunAudioAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        var audio = AudioDirector.Instance;
        var log = scene.ProbeAudioLog;
        Check("audio.music.start", audio?.CurrentMusic?.Track == "zen_garden", $"track={audio?.CurrentMusic?.Track}");
        int Foley(string cue, string file, int from = 0)
        {
            for (var i = from; i < log.Count; i++)
                if (log[i].Kind == "foley" && log[i].Cue == cue && log[i].File == file) return i;
            return -1;
        }
        int Sample(string file, int from = 0)
        {
            for (var i = from; i < log.Count; i++)
                if (log[i].Kind == "sample" && log[i].File == file) return i;
            return -1;
        }
        string Ev(ZenGardenScene.ZenAudioEvent? e) => e == null ? "null" : $"{e.Kind} cue={e.Cue} file={e.File} accepted={e.Accepted} type={e.FoleyType} pitchDrawn={e.PitchDrawn} semis={e.PitchSemitones:0.###} scale={e.PitchScale:0.###} vol={e.VolumeDb:0.#} tick={e.Tick} source={e.Source}";

        // ---- FOLEY_DROP: tap2.ogg, 0 dB, no pitch; 10-tick same-type guard on Board right-click cancel
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        var firstDrop = log.Count > 0 ? log[0] : null;
        Check("audio.drop.fileAndVolume", firstDrop != null && firstDrop.Cue == "drop" && firstDrop.File == "tap2.ogg" && firstDrop.Accepted && firstDrop.FoleyType == 9 && firstDrop.VolumeDb == 0f && !firstDrop.PitchDrawn, Ev(firstDrop));
        var dTick = firstDrop?.Tick ?? -1;
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        var secondDrop = log.Count > 1 ? log[1] : null;
        Check("audio.drop.guard.sameTickBlocked", secondDrop != null && !secondDrop.Accepted && secondDrop.Cue == "drop" && secondDrop.File.Length == 0, Ev(secondDrop));
        scene.ProbeTick(9);
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        var thirdDrop = log.Count > 2 ? log[2] : null;
        Check("audio.drop.guard.delta9Blocked", thirdDrop != null && !thirdDrop.Accepted && thirdDrop.Cue == "drop", Ev(thirdDrop));
        scene.ProbeTick(1);
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        var fourthDrop = log.Count > 3 ? log[3] : null;
        Check("audio.drop.guard.delta10Accepted", fourthDrop != null && fourthDrop.Accepted && fourthDrop.File == "tap2.ogg" && fourthDrop.Tick - dTick >= 10, Ev(fourthDrop));

        // ---- FOLEY_WATERING row 77 pitchRange 10, 0 dB; blocked requests still draw pitch before core
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.PlayZenFoley("watering", "probe:gate");
        scene.PlayZenFoley("watering", "probe:gate");
        var w0 = log.Count > 0 ? log[0] : null;
        var w1 = log.Count > 1 ? log[1] : null;
        Check("audio.watering.pitchRangeAndVolume", w0 != null && w0.Accepted && w0.FoleyType == 77 && w0.PitchDrawn && w0.PitchSemitones >= 0f && w0.PitchSemitones <= 10f && w0.VolumeDb == 0f && MathF.Abs(w0.PitchScale - PVZGodotZP.Actors.FoleyRules.PitchScale(w0.PitchSemitones)) < 0.0001f, Ev(w0));
        Check("audio.watering.pitchDrawnBeforeGuardBlocked", w1 != null && !w1.Accepted && w1.PitchDrawn && w1.FoleyType == 77, Ev(w1));

        // ---- Board::PickUpTool: successful tools use FOLEY_DROP; depleted fertilizer uses SOUND_BUZZER
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        var pickupDrop = log.Count == 1 ? log[0] : null;
        Check("audio.pickup.wateringCan.drop", pickupDrop != null && pickupDrop.Cue == "drop" && pickupDrop.File == "tap2.ogg" && pickupDrop.Accepted && scene.CursorTool == ZenTool.WateringCan, Ev(pickupDrop));
        scene.ProbeCancelTool();
        var purchases = scene.Profile!.StorePurchases!;
        var rawFert = ZenStoreIds.GetRaw(purchases, ZenStoreIds.Fertilizer);
        ZenStoreIds.SetRaw(purchases, ZenStoreIds.Fertilizer, ZenStoreIds.PurchaseCountOffset);
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.Fertilizer);
        var buzzer = log.Count == 1 ? log[0] : null;
        Check("audio.pickup.depletedFertilizer.buzzer", buzzer != null && buzzer.Kind == "sample" && buzzer.File == "buzzer.ogg" && buzzer.Accepted && scene.CursorTool == null, Ev(buzzer));
        ZenStoreIds.SetRaw(purchases, ZenStoreIds.Fertilizer, rawFert);

        // ---- MouseDownWithFeedingTool with no highlighted plant: no sound at all
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        scene.ProbePointerDown(new Vector2(760f, 560f));
        Check("audio.feeding.emptyNoSound", log.Count == 0 && scene.CursorTool == null, $"events={log.Count} cursor={scene.CursorTool}");

        // ---- PlantWatered: watering.ogg at tool start, FOLEY_SPAWN_SUN throw.ogg at completion (no plant_water)
        scene.ProbeTick(12);
        scene.ProbeSeedFixturePlant("SUNFLOWER", 0, 0, PottedPlantAge.Full, PottedPlantNeed.None, 20, 0, 0);
        await NextFrame(scene);
        var vp0 = scene.ProbeViewPixel(0);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        scene.ProbePointerDown(vp0 + new Vector2(40f, 40f));
        var wStart = Foley("watering", "watering.ogg");
        Check("audio.water.startWatering", wStart >= 0 && log[wStart].Accepted && log[wStart].FoleyType == 77 && log[wStart].PitchDrawn && log[wStart].PitchSemitones >= 0f && log[wStart].PitchSemitones <= 10f && log[wStart].VolumeDb == 0f && log[wStart].Source == "MouseDownWithFeedingTool", wStart >= 0 ? Ev(log[wStart]) : "no watering");
        var waterOk = await WaitUntil(() => (scene.Profile?.ZenGarden?.Plants[0].TimesFed ?? 0) >= 1, 5000);
        Check("audio.water.complete", waterOk, $"timesFed={scene.Profile?.ZenGarden?.Plants[0].TimesFed}");
        var wSun = Foley("spawn_sun", "throw.ogg");
        Check("audio.water.spawnSun", wSun >= 0 && log[wSun].Accepted && log[wSun].FoleyType == 4 && log[wSun].PitchDrawn && log[wSun].PitchSemitones >= 0f && log[wSun].PitchSemitones <= 10f && log[wSun].VolumeDb == 0f && log[wSun].Source == "PlantWatered", wSun >= 0 ? Ev(log[wSun]) : "no spawn_sun");
        Check("audio.water.noExtraPlantWater", Foley("plant_water", "plant_water.ogg") < 0, $"events={log.Count}");

        // ---- PlantFertilized Sprout->Small: loadingbar_flower sample before FOLEY_SPAWN_SUN; no plantgrow foley
        scene.ProbeTick(12);
        scene.ProbeSeedFixturePlant("PEASHOOTER", 4, 0, PottedPlantAge.Sprout, PottedPlantNeed.None, 20, 0, 3);
        await NextFrame(scene);
        var sproutPlantIndex = scene.Profile!.ZenGarden!.Plants.Count - 1;
        var vsp = scene.ProbeViewPixel(scene.ProbeViewCount - 1);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.Fertilizer);
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(vsp + new Vector2(40f, 40f));
        var fStart = Foley("fertilizer", "fertilizer.ogg");
        Check("audio.fertilizer.start", fStart >= 0 && log[fStart].Accepted && log[fStart].FoleyType == 81 && !log[fStart].PitchDrawn && log[fStart].VolumeDb == 0f && log[fStart].Source == "MouseDownWithFeedingTool", fStart >= 0 ? Ev(log[fStart]) : "no fertilizer");
        var fertOk = await WaitUntil(() => scene.Profile!.ZenGarden!.Plants[sproutPlantIndex].Age == PottedPlantAge.Small, 5000);
        Check("audio.fertilizer.smallComplete", fertOk, $"age={scene.Profile!.ZenGarden!.Plants[sproutPlantIndex].Age}");
        var loadIdx = Sample("loadingbar_flower.ogg");
        var fSun = Foley("spawn_sun", "throw.ogg");
        Check("audio.fertilizer.small.loadingbarThenSpawnSun", loadIdx >= 0 && fSun > loadIdx && log[loadIdx].Accepted && log[fSun].Accepted && log[fSun].Source == "PlantFertilized" && log[fSun].PitchDrawn && log[fSun].VolumeDb == 0f && Foley("plantgrow", "plantgrow.ogg") < 0, $"load={loadIdx} sun={fSun} {Ev(fSun < 0 ? null : log[fSun])}");

        // ---- BugSpray: FOLEY_BUGSPRAY row 84 pitch 0 at start; PlantFulfillNeed FOLEY_PRIZE then FOLEY_SPAWN_SUN
        scene.ProbeTick(12);
        scene.ProbeSeedFixturePlant("PEASHOOTER", 5, 1, PottedPlantAge.Full, PottedPlantNeed.BugSpray, 100, 0, 3);
        await NextFrame(scene);
        var bugPlantIndex = scene.Profile!.ZenGarden!.Plants.Count - 1;
        var vBug = scene.ProbeViewPixel(scene.ProbeViewCount - 1);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.BugSpray);
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(vBug + new Vector2(40f, 40f));
        var bStart = Foley("bugspray", "bugspray.ogg");
        Check("audio.bugspray.start", bStart >= 0 && log[bStart].Accepted && log[bStart].FoleyType == 84 && !log[bStart].PitchDrawn && log[bStart].VolumeDb == 0f && log[bStart].Source == "MouseDownWithFeedingTool", bStart >= 0 ? Ev(log[bStart]) : "no bugspray");
        var bugOk = await WaitUntil(() => scene.Profile!.ZenGarden!.Plants[bugPlantIndex].Need == PottedPlantNeed.None, 7000);
        Check("audio.bugspray.complete", bugOk, $"need={scene.Profile!.ZenGarden!.Plants[bugPlantIndex].Need}");
        var bPrize = Foley("prize", "prize.ogg");
        var bSun = Foley("spawn_sun", "throw.ogg", Math.Max(0, bPrize));
        Check("audio.bugspray.prizeThenSpawnSun", bPrize >= 0 && bSun > bPrize && log[bPrize].Accepted && log[bSun].Accepted && log[bPrize].VolumeDb == 0f && log[bSun].Source == "PlantFulfillNeed", $"prize={bPrize} sun={bSun}");

        // ---- Phonograph: FOLEY_PHONOGRAPH row 99 pitch 0 at start and its 2-loop completion
        scene.ProbeTick(12);
        scene.ProbeSeedFixturePlant("LILY_PAD", 5, 2, PottedPlantAge.Full, PottedPlantNeed.Phonograph, 100, 0, 3);
        await NextFrame(scene);
        var phonoPlantIndex = scene.Profile!.ZenGarden!.Plants.Count - 1;
        var vPho = scene.ProbeViewPixel(scene.ProbeViewCount - 1);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.Phonograph);
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(vPho + new Vector2(40f, 40f));
        var pStart = Foley("phonograph", "phonograph.ogg");
        Check("audio.phonograph.start", pStart >= 0 && log[pStart].Accepted && log[pStart].FoleyType == 99 && !log[pStart].PitchDrawn && log[pStart].VolumeDb == 0f && log[pStart].Source == "MouseDownWithFeedingTool", pStart >= 0 ? Ev(log[pStart]) : "no phonograph");
        var phonoOk = await WaitUntil(() => scene.Profile!.ZenGarden!.Plants[phonoPlantIndex].Need == PottedPlantNeed.None, 9000);
        Check("audio.phonograph.complete", phonoOk, $"need={scene.Profile!.ZenGarden!.Plants[phonoPlantIndex].Need}");
        var pPrize = Foley("prize", "prize.ogg");
        var pSun = Foley("spawn_sun", "throw.ogg", Math.Max(0, pPrize));
        Check("audio.phonograph.prizeThenSpawnSun", pPrize >= 0 && pSun > pPrize && log[pPrize].Accepted && log[pSun].Accepted && log[pSun].Source == "PlantFulfillNeed", $"prize={pPrize} sun={pSun}");

        // ---- Coin.cpp: gold ground FOLEY_MONEYFALLS; collect FOLEY_COIN pitch 10; diamond launch FOLEY_CHIME and SOUND_DIAMOND collect
        scene.ProbeClearCoins();
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        var gold = scene.AddCoin(CoinKind.Gold, 300, 300);
        Check("audio.coin.gold.noLaunchSound", log.Count == 0, $"events={log.Count}");
        for (var i = 0; i < 120 && Foley("moneyfalls", "moneyfalls.ogg") < 0; i++) scene.ProbeTick(1);
        var goldLand = Foley("moneyfalls", "moneyfalls.ogg");
        Check("audio.coin.gold.groundMoneyfalls", goldLand >= 0 && log[goldLand].Accepted && log[goldLand].FoleyType == 87 && !log[goldLand].PitchDrawn && log[goldLand].VolumeDb == 0f, goldLand >= 0 ? Ev(log[goldLand]) : "no moneyfalls");
        scene.ProbeClearAudioLog();
        scene.CollectCoin(gold!);
        var goldPick = Foley("coin_collected", "coin.ogg");
        Check("audio.coin.gold.collectCoinFoley", goldPick >= 0 && log[goldPick].Accepted && log[goldPick].FoleyType == 31 && log[goldPick].PitchDrawn && log[goldPick].PitchSemitones >= 0f && log[goldPick].PitchSemitones <= 10f && log[goldPick].VolumeDb == 0f, goldPick >= 0 ? Ev(log[goldPick]) : "no coin foley");
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        var silver = scene.AddCoin(CoinKind.Silver, 360, 300);
        for (var i = 0; i < 120; i++) scene.ProbeTick(1);
        Check("audio.coin.silver.noLaunchNoGround", log.Count == 0, $"events={log.Count}");
        scene.CollectCoin(silver!);
        var silverPick = Foley("coin_collected", "coin.ogg");
        Check("audio.coin.silver.collectCoinFoley", silverPick >= 0 && log[silverPick].Accepted, silverPick >= 0 ? Ev(log[silverPick]) : "no silver coin foley");
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        var diamond = scene.AddCoin(CoinKind.Diamond, 500, 200);
        var chime = Foley("chime", "chime.ogg");
        Check("audio.coin.diamond.launchChime", chime >= 0 && log[chime].Accepted && log[chime].FoleyType == 94 && !log[chime].PitchDrawn && log[chime].VolumeDb == 0f, chime >= 0 ? Ev(log[chime]) : "no chime");
        for (var i = 0; i < 120; i++) scene.ProbeTick(1);
        Check("audio.coin.diamond.noGroundSound", Foley("moneyfalls", "moneyfalls.ogg") < 0, $"events={log.Count}");
        scene.ProbeClearAudioLog();
        scene.CollectCoin(diamond!);
        var dPick = Sample("diamond.ogg");
        Check("audio.coin.diamond.collectSample", log.Count == 1 && dPick == 0 && log[0].Accepted && log[0].VolumeDb == 0f, $"events={log.Count} sample={dPick}");

        // ---- MouseDownWithMoneySign: no SOUND_TAP at dialog open, Dave 1700 voice plays; LawnDialog -> SOUND_GRAVEBUTTON; YES -> FOLEY_USE_SHOVEL plant2.ogg
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.MoneySign);
        scene.ProbeClearAudioLog();
        var sellView = scene.ProbeViewPixel(0);
        scene.ProbePointerDown(sellView + new Vector2(40f, 40f));
        var openVoice = scene.ProbeDaveVoiceFile;
        Check("audio.sell.openNoTapAndVoice", log.Count == 0 && scene.IsSellDialogOpen && openVoice.StartsWith("crazydave"), $"events={log.Count} dialog={scene.IsSellDialogOpen} voice={openVoice}");
        scene.ProbePointerDown(CenterOf(ZenGardenScene.SellNoRect));
        var noLast = log.Count == 1 ? log[0] : null;
        Check("audio.sell.no.gravebutton", noLast != null && noLast.Kind == "sample" && noLast.File == "gravebutton.ogg" && noLast.Accepted && scene.ProbeDaveVoiceFile.Length == 0, Ev(noLast));
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbeTryPickUpTool(ZenTool.MoneySign);
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40f, 40f));
        var openOk = log.Count == 0 && scene.IsSellDialogOpen;
        scene.ProbePointerDown(CenterOf(ZenGardenScene.SellYesRect));
        var n = log.Count;
        var useEv = n >= 2 ? log[n - 1] : null;
        var graveEv = n >= 2 ? log[n - 2] : null;
        Check("audio.sell.yes.gravebuttonThenUseShovel", openOk && n == 2 && graveEv != null && graveEv.Kind == "sample" && graveEv.File == "gravebutton.ogg" && useEv != null && useEv.Cue == "use_shovel" && useEv.File == "plant2.ogg" && useEv.Accepted && useEv.FoleyType == 8 && useEv.VolumeDb == 0f, $"n={n} grave={Ev(graveEv)} use={Ev(useEv)}");

        // ---- NEXT_GARDEN SOUND_TAP migration, aquarium SOUND_TAPGLASS, store open/close music
        scene.ProbeTick(12);
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        var ngEv = log.Count > 0 ? log[log.Count - 1] : null;
        Check("audio.nextgarden.tapMushroom", ngEv != null && ngEv.Kind == "sample" && ngEv.File == "tap.ogg" && ngEv.Accepted && scene.CurrentGarden == GardenKind.Mushroom, $"{Ev(ngEv)} garden={scene.CurrentGarden}");
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        var ngEv2 = log.Count > 0 ? log[log.Count - 1] : null;
        Check("audio.nextgarden.tapAquarium", ngEv2 != null && ngEv2.Kind == "sample" && ngEv2.File == "tap.ogg" && ngEv2.Accepted && scene.CurrentGarden == GardenKind.Aquarium, $"{Ev(ngEv2)} garden={scene.CurrentGarden}");
        scene.ProbeClearAudioLog();
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        var tg = log.Count == 1 ? log[0] : null;
        Check("audio.aquarium.tapglass", tg != null && tg.Kind == "sample" && tg.File == "tapglass.ogg" && tg.Accepted && tg.VolumeDb == 0f, Ev(tg));
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        Check("audio.nextgarden.tapMain", scene.CurrentGarden == GardenKind.Main, $"garden={scene.CurrentGarden}");
        scene.ProbeTick(12);
        scene.ProbeOpenStore();
        Check("audio.store.openMusic", audio?.CurrentMusic?.Track == "crazy_dave", $"track={audio?.CurrentMusic?.Track}");
        scene.StoreOverlay?.CloseStore();
        var restored = await WaitUntil(() => audio?.CurrentMusic?.Track == "zen_garden", 2500);
        Check("audio.store.closeMusic", restored, $"track={audio?.CurrentMusic?.Track}");

        GD.Print($"ZENPROBE AUDIO RESULT checks={_checks} failures={_failures}");
        await NextFrame(scene);
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task RunCareAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        // SUNFLOWER full, needs water (TimesFed 0 < 3, watered >15s ago).
        scene.ProbeSeedFixturePlant("SUNFLOWER", 0, 0, PottedPlantAge.Full, PottedPlantNeed.None, 20, 0);
        await NextFrame(scene);
        GD.Print($"ZENPROBE CARE start view0={scene.ProbeViewDescription(0)}");
        Check("care.seed.needWater", scene.ProbeViewNeed(0) == (int)PottedPlantNeed.Water, $"need={scene.ProbeViewNeed(0)}");

        // ---- watering can click -> ZEN_TOOL -> completion -> TimesFed+1 + silver coin
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        Check("care.water.cursor", scene.CursorTool == ZenTool.WateringCan);
        var vp0 = scene.ProbeViewPixel(0);
        var sfxWaterFrom = scene.ProbeSfxHistoryCount;
        scene.ProbePointerDown(vp0 + new Vector2(40, 40));
        var okWater = await WaitUntil(() => (scene.Profile?.ZenGarden?.Plants[0].TimesFed ?? 0) >= 1, 5000);
        Check("care.water.complete", okWater, $"timesFed={scene.Profile?.ZenGarden?.Plants[0].TimesFed} coins={scene.CoinCount}");
        Check("care.water.coin", scene.CoinCount >= 1, $"coins={scene.CoinCount}");
        Check("care.water.cursorCleared", scene.CursorTool == null, $"cursor={scene.CursorTool}");
        Check("care.water.spawnSunSound", scene.ProbeSfxHistoryContainsFrom(sfxWaterFrom, "throw.ogg"), "FOLEY_SPAWN_SUN throw.ogg");

        // ---- fertilizer: set a sprout at a fresh spot, force its need via 3 water cycles.
        scene.ProbeSeedFixturePlant("PEASHOOTER", 4, 0, PottedPlantAge.Sprout, PottedPlantNeed.None, 20, 0);
        await NextFrame(scene);
        var viewIndex = 0;
        for (var i = 0; i < scene.ProbeViewCount; i++) if (scene.ProbeViewPixel(i).X > 300) { viewIndex = i; break; }
        GD.Print($"ZENPROBE CARE sprout index={viewIndex} {scene.ProbeViewDescription(viewIndex)}");
        for (var cycle = 0; cycle < 4; cycle++)
        {
            scene.ProbeAdvanceClock(30);
            scene.ProbeTick(2);
            var dbp = scene.Profile?.ZenGarden?.Plants[viewIndex];
            GD.Print($"ZENPROBE CARE cycle={cycle} need={scene.ProbeViewNeed(viewIndex)} timesFed={dbp?.TimesFed} feedings={dbp?.FeedingsPerGrow} lastWatered={dbp?.LastWatered} now={scene.ProbeNow()} lastFulfilled={dbp?.LastNeedFulfilled} lastFert={dbp?.LastFertilized} seed={dbp?.Seed} age={dbp?.Age}");
            if (scene.ProbeViewNeed(viewIndex) == (int)PottedPlantNeed.Water)
            {
                scene.ProbeAdvanceClock(30);
                scene.ProbeTick(2);
                var vp = scene.ProbeViewPixel(viewIndex);
                scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vp.X) + 40, Mathf.RoundToInt(vp.Y) + 40, ZenTool.WateringCan);
                scene.ProbeTick(2);
            }
        }
        Check("care.fert.needReady", scene.ProbeViewNeed(viewIndex) == (int)PottedPlantNeed.Fertilizer, $"need={scene.ProbeViewNeed(viewIndex)}");
        scene.ProbeAdvanceClock(30); scene.ProbeTick(2);
        var vpf = scene.ProbeViewPixel(viewIndex);
        var beforeCoins = scene.CoinCount;
        var sfxFertFrom = scene.ProbeSfxHistoryCount;
        scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vpf.X) + 40, Mathf.RoundToInt(vpf.Y) + 40, ZenTool.Fertilizer);
        Check("care.fert.spawnSunSound", scene.ProbeSfxHistoryContainsFrom(sfxFertFrom, "throw.ogg"), "FOLEY_SPAWN_SUN throw.ogg");
        Check("care.fert.ageSmall", scene.Profile?.ZenGarden?.Plants[scene.ProbeViewCount - 1].Age == PottedPlantAge.Small, $"age={scene.Profile?.ZenGarden?.Plants[scene.ProbeViewCount - 1].Age}");
        Check("care.fert.coins", scene.CoinCount > beforeCoins, $"before={beforeCoins} after={scene.CoinCount}");

        // ---- bug spray (non-nocturnal => 1 gold coin) and phonograph (nocturnal => 3 golds)
        scene.ProbeSeedFixturePlant("PEASHOOTER", 5, 1, PottedPlantAge.Full, PottedPlantNeed.BugSpray, 100, 0, 3);
        await NextFrame(scene);
        var bugIdx = scene.ProbeViewCount - 1; var vpb = scene.ProbeViewPixel(bugIdx);
        scene.ProbeAdvanceClock(30); scene.ProbeTick(2);
        var coinsBeforeBug = scene.CoinCount;
        var sfxFulfillFrom = scene.ProbeSfxHistoryCount;
        scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vpb.X) + 40, Mathf.RoundToInt(vpb.Y) + 40, ZenTool.BugSpray);
        Check("care.fulfill.spawnSunSound", scene.ProbeSfxHistoryContainsFrom(sfxFulfillFrom, "throw.ogg"), "FOLEY_SPAWN_SUN throw.ogg");
        Check("care.bugspray.fulfilled", scene.ProbeViewNeed(bugIdx) == (int)PottedPlantNeed.None, $"need={scene.ProbeViewNeed(bugIdx)}");
        Check("care.bugspray.coins", scene.CoinCount - coinsBeforeBug == 1, $"delta={scene.CoinCount - coinsBeforeBug}");

        scene.ProbeSeedFixturePlant("LILY_PAD", 5, 2, PottedPlantAge.Full, PottedPlantNeed.Phonograph, 100, 0, 3);
        await NextFrame(scene);
        var phonoIdx = scene.ProbeViewCount - 1; var vpp = scene.ProbeViewPixel(phonoIdx);
        var coinsBeforePhono = scene.CoinCount;
        scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vpp.X) + 40, Mathf.RoundToInt(vpp.Y) + 40, ZenTool.Phonograph);
        Check("care.phonograph.coins3", scene.CoinCount - coinsBeforePhono == 3, $"delta={scene.CoinCount - coinsBeforePhono}");

        // ---- chocolate: full plant fulfilled in last hour, not high yet
        scene.ProbeSeedFixturePlant("SUNFLOWER", 6, 2, PottedPlantAge.Full, PottedPlantNeed.None, 100, 60);
        await NextFrame(scene);
        var chocIdx = scene.ProbeViewCount - 1; var vpc = scene.ProbeViewPixel(chocIdx);
        scene.ProbeTryPickUpTool(ZenTool.Chocolate);
        scene.ProbePointerDown(vpc + new Vector2(40, 40));
        Check("care.chocolate.fed", scene.ProbePlantHighOnChocolate(chocIdx), $"high={scene.ProbePlantHighOnChocolate(chocIdx)}");
        Check("care.chocolate.cursorCleared", scene.CursorTool == null);
        Check("care.chocolate.particle", scene.ProbeOneShotFxCount >= 1, $"fx={scene.ProbeOneShotFxCount}");

        // ---- glove move: grid (0,0) -> empty (7,1)
        scene.ProbeAdvanceClock(30); scene.ProbeTick(2);
        scene.ProbeTryPickUpTool(ZenTool.GardeningGlove);
        var vg0 = scene.ProbeViewPixel(0);
        scene.ProbePointerDown(vg0 + new Vector2(40, 40));
        Check("care.glove.dragging", scene.ProbeDraggingIndex >= 0, $"drag={scene.ProbeDraggingIndex}");
        var targetX = ZenGardenGrid.GridToPixelX(GardenKind.Main, 7, 1) + 40;
        var targetY = ZenGardenGrid.GridToPixelY(GardenKind.Main, 7, 1) + 40;
        // CursorObject::Draw PLANT_FROM_GLOVE preview: main garden (-22,-38) scale 1.0 with pot.
        scene.ProbeSetPointer(vg0 + new Vector2(40, 40));
        await NextFrame(scene);
        Check("care.glove.preview", scene.ProbeCursorPreviewVisible && scene.ProbeCursorPreviewDrawPot &&
              MathF.Abs(scene.ProbeCursorPreviewScale - 1f) < 0.001f,
            $"visible={scene.ProbeCursorPreviewVisible} pot={scene.ProbeCursorPreviewDrawPot} scale={scene.ProbeCursorPreviewScale}");
        var glovePreviewExpected = scene.ProbePointer + ZenGardenScene.CursorWidgetOrigin + new Vector2(-22f, -38f);
        Check("care.glove.previewOffset", scene.ProbeCursorPreviewPosition == glovePreviewExpected,
            $"preview={scene.ProbeCursorPreviewPosition} pointer={scene.ProbePointer} expect={glovePreviewExpected}");
        scene.ProbeSetPointer(new Vector2(targetX, targetY));
        await NextFrame(scene);
        Check("care.glove.ghost", scene.ProbeCursorGhostVisible, $"ghost={scene.ProbeCursorGhostVisible}");
        scene.ProbePointerDown(new Vector2(targetX, targetY));
        var movedPlant = scene.Profile!.ZenGarden!.Plants.Find(p => p.Garden == GardenKind.Main && p.X == 7 && p.Y == 1);
        Check("care.glove.moved", movedPlant != null && movedPlant.Seed == "SUNFLOWER", "target (7,1)");
        Check("care.glove.cursorCleared", scene.CursorTool == null);

        // ---- wheelbarrow: put in cart, place at (7,3)
        scene.ProbeTryPickUpTool(ZenTool.WheelBarrow);
        var vg1 = scene.ProbeViewPixel(0);
        scene.ProbePointerDown(vg1 + new Vector2(40, 40));
        Check("care.cart.put", scene.ProbeCartIndex >= 0, $"cart={scene.ProbeCartIndex}");
        scene.ProbeTryPickUpTool(ZenTool.WheelBarrow);
        var tx3 = ZenGardenGrid.GridToPixelX(GardenKind.Main, 7, 3) + 40;
        var ty3 = ZenGardenGrid.GridToPixelY(GardenKind.Main, 7, 3) + 40;
        // WHEEELBARROW with a plant: ONE preview chosen by age (full => .4 at 21,-15).
        var cartAge = scene.Profile!.ZenGarden!.Plants[scene.ProbeCartIndex].Age;
        var expectScale = cartAge == PottedPlantAge.Small ? 0.6f : cartAge == PottedPlantAge.Medium ? 0.5f : 0.4f;
        scene.ProbeSetPointer(new Vector2(tx3, ty3));
        await NextFrame(scene);
        Check("care.wheel.preview", scene.ProbeCursorPreviewVisible &&
              MathF.Abs(scene.ProbeCursorPreviewScale - expectScale) < 0.001f && scene.ProbeCursorPreviewDrawPot,
            $"age={cartAge} scale={scene.ProbeCursorPreviewScale} expected={expectScale} pot={scene.ProbeCursorPreviewDrawPot}");
        var wheelPreviewExpected = scene.ProbePointer + ZenGardenScene.CursorWidgetOrigin + new Vector2(21f, -15f);
        Check("care.wheel.previewOffset", scene.ProbeCursorPreviewPosition == wheelPreviewExpected,
            $"preview={scene.ProbeCursorPreviewPosition} pointer={scene.ProbePointer} expect={wheelPreviewExpected}");
        scene.ProbePointerDown(new Vector2(tx3, ty3));
        Check("care.cart.place", scene.ProbeCartIndex < 0, $"cart={scene.ProbeCartIndex}");
        var placed = scene.Profile!.ZenGarden!.Plants.Find(p => p.Garden == GardenKind.Main && p.X == 7 && p.Y == 3);
        Check("care.cart.placedPlant", placed != null, "grid (7,3)");

        // ---- sell: money sign on plant at (7,1), YES
        var walletBefore = scene.Profile!.Coins; var countBefore = scene.Profile!.ZenGarden!.Plants.Count;
        scene.ProbeTryPickUpTool(ZenTool.MoneySign);
        scene.ProbePointerDown(new Vector2(tx3, ty3));
        Check("care.sell.dialog", scene.IsSellDialogOpen, $"open={scene.IsSellDialogOpen}");
        // RED-5: the modal ZEN_SELL dialog shows CrazyDave's CRAZY_DAVE_1700 text with the
        // computed price and the plant name; mCoinsCollected += price on YES.
        var sellPlantNow = scene.Profile!.ZenGarden!.Plants[scene.ProbeSellIndex];
        var sellPriceNow = ZenGardenRules.GetPlantSellPrice(sellPlantNow.Seed, sellPlantNow.Age);
        GD.Print($"ZENPROBE CARE sell dave text=[{scene.ProbeSellDaveText}] price={sellPriceNow} seed={sellPlantNow.Seed}");
        Check("care.sell.daveTextPrice", scene.ProbeSellDaveText.Contains(sellPriceNow.ToString()) && scene.ProbeSellDaveText.StartsWith("I'll give you $"),
            $"text=[{scene.ProbeSellDaveText}]");
        Check("care.sell.daveTextName", scene.ProbeSellDaveText.ToLowerInvariant().Contains("sunflower"), $"text=[{scene.ProbeSellDaveText}]");
        Check("care.sell.daveTextNoTag", !scene.ProbeSellDaveText.Contains("{"), $"text=[{scene.ProbeSellDaveText}]");
        await NextFrame(scene);
        await scene.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var sellShot = scene.GetViewport().GetTexture().GetImage();
        if (sellShot != null)
        {
            var sellShotPath = ProjectSettings.GlobalizePath("res://docs/evidence/v1.0.8/zen-scene/shots/sell_dialog_dave1700.png");
            Directory.CreateDirectory(Path.GetDirectoryName(sellShotPath)!);
            sellShot.SavePng(sellShotPath);
        }
        var coinsCollectedBefore = scene.ProbeCoinsCollected;
        // RED-8: the sell dialog is modal for input only; the 3000 counter keeps ticking.
        scene.ProbeArmFadeCounter(2);
        scene.ProbeTick(1);
        Check("care.sellDialog.tickRuns", scene.ChallengeStateCounter == 1, $"counter={scene.ChallengeStateCounter}");
        scene.ProbePointerDown(CenterOf(ZenGardenScene.SellYesRect));
        Check("care.sell.done", !scene.IsSellDialogOpen && scene.Profile!.ZenGarden!.Plants.Count == countBefore - 1,
            $"count={scene.Profile!.ZenGarden!.Plants.Count}");
        Check("care.sell.wallet", scene.Profile!.Coins > walletBefore, $"wallet {walletBefore}->{scene.Profile!.Coins}");
        Check("care.sell.coinsCollected", scene.ProbeCoinsCollected == coinsCollectedBefore + sellPriceNow,
            $"coinsCollected={scene.ProbeCoinsCollected} expected={coinsCollectedBefore + sellPriceNow}");

        // ---- Stinky sleeping click wake (purchase time old in fixture)
        Check("care.stinky.sleeping", scene.ProbeStinkyStateName == "Sleeping", $"state={scene.ProbeStinkyStateName}");
        scene.ProbeSetPointer(new Vector2(330, 480));
        scene.ProbePointerDown(new Vector2(330, 480));
        Check("care.stinky.wakeClick", scene.ProbeStinkyStateName == "WakingUp", $"state={scene.ProbeStinkyStateName}");

        // ---- Next garden cycle main -> mushroom -> aquarium -> main
        scene.ProbeTick(1);
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        Check("care.next.mushroom", scene.CurrentGarden == GardenKind.Mushroom, $"garden={scene.CurrentGarden}");
        scene.ProbeTick(1);
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        Check("care.next.aquarium", scene.CurrentGarden == GardenKind.Aquarium, $"garden={scene.CurrentGarden}");
        scene.ProbeTick(1);
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        Check("care.next.main", scene.CurrentGarden == GardenKind.Main, $"garden={scene.CurrentGarden}");

        GD.Print($"ZENPROBE CARE RESULT checks={_checks} failures={_failures}");
        await NextFrame(scene);
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>B07/B08: 3000-tick fade -> FADING counter 50 -> tool bar -72 ease curve,
    /// blocked buttons, mouse-move reset, cursor-non-normal restores 3000; aquarium tapglass.</summary>
    private async Task RunFadeAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        Check("fade.initial.normal", !scene.IsZenFading, $"fading={scene.IsZenFading} counter={scene.ChallengeStateCounter}");
        scene.ProbeArmFadeCounter(2);
        scene.ProbeTick(1);
        Check("fade.counter1", !scene.IsZenFading && scene.ChallengeStateCounter == 1, $"counter={scene.ChallengeStateCounter}");
        scene.ProbeTick(1);
        Check("fade.counter0.toFading50", scene.IsZenFading && scene.ChallengeStateCounter == 50,
            $"fading={scene.IsZenFading} counter={scene.ChallengeStateCounter}");
        Check("fade.blocks.interact", !scene.ProbeCanInteract, $"canInteract={scene.ProbeCanInteract}");
        Check("fade.offset.zeroAt50", MathF.Abs(scene.ProbeFadeOffsetY) < 0.001f, $"offset={scene.ProbeFadeOffsetY}");
        scene.ProbeTick(25);
        var expected = ZenGardenScene.AnimateEaseInOut(50f, 0f, 25f, 0f, -72f);
        Check("fade.offset.mid25", MathF.Abs(scene.ProbeFadeOffsetY - expected) < 0.01f && expected < -1f,
            $"offset={scene.ProbeFadeOffsetY} expected={expected}");
        scene.ProbeMouseMove(new Vector2(400f, 300f));
        Check("fade.mouseMove.reset", !scene.IsZenFading && scene.ChallengeStateCounter == 3000,
            $"fading={scene.IsZenFading} counter={scene.ChallengeStateCounter}");
        // With a non-normal cursor, ZenGardenUpdate forces NORMAL & 3000 even in fade.
        scene.ProbeArmFadeCounter(7);
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        scene.ProbeTick(1);
        Check("fade.cursor.reset3000", !scene.IsZenFading && scene.ChallengeStateCounter == 3000,
            $"cursor={scene.CursorTool} counter={scene.ChallengeStateCounter}");
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true); // clears cursor (no drop target)
        Check("fade.cursor.cancel", scene.CursorTool == null, $"cursor={scene.CursorTool}");
        // Tapglass: normal cursor right click on empty aquarium surface.
        scene.ProbeSwitchGarden(GardenKind.Aquarium);
        await NextFrame(scene);
        var before = scene.ProbeSfxCount;
        scene.ProbePointerDown(new Vector2(400f, 300f), right: true);
        Check("aquarium.tapglass", scene.ProbeLastSfx == "tapglass.ogg" && scene.ProbeSfxCount == before + 1,
            $"last={scene.ProbeLastSfx} n={scene.ProbeSfxCount} before={before}");
        GD.Print($"ZENPROBE FADE RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>Shadow layer (E22) and HINT_TALL_FAST 500-tick advice assertions on the showcase fixture.</summary>
    private async Task RunExtraAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        // RED-6: Coin::MouseHitTest 60x60; silver/gold => coin.ogg, diamond => diamond.ogg.
        scene.AddCoin(CoinKind.Silver, 300, 250);
        scene.ProbePointerDown(new Vector2(350, 270)); // 50px from the coin corner: only a 60x60 box hits
        Check("extra.coin.hit60", scene.ProbeCollectedCoinCount >= 1, $"collected={scene.ProbeCollectedCoinCount}");
        Check("extra.coin.sfx", scene.ProbeLastSfx == "coin.ogg", $"sfx={scene.ProbeLastSfx}");
        scene.AddCoin(CoinKind.Diamond, 500, 200);
        scene.ProbePointerDown(new Vector2(550, 240)); // 50,40 inside the 60x60 box
        Check("extra.coin.diamondSfx", scene.ProbeLastSfx == "diamond.ogg", $"sfx={scene.ProbeLastSfx}");
        var collectedBeforeMiss = scene.ProbeCollectedCoinCount;
        scene.AddCoin(CoinKind.Silver, 300, 300);
        scene.ProbePointerDown(new Vector2(365, 330)); // 65px: outside 60x60
        Check("extra.coin.miss60", scene.ProbeCollectedCoinCount == collectedBeforeMiss, $"collected={scene.ProbeCollectedCoinCount} before={collectedBeforeMiss}");
        // RED-3b: PlantPottedDrawHeightOffset LEFTPEATER belongs to the +10 fix group.
        Check("extra.height.LEFTPEATER", MathF.Abs(ZenGardenScene.PottedPlantHeightOffset("LEFTPEATER", 0.5f) - (-5f)) < 0.0001f,
            $"offset={ZenGardenScene.PottedPlantHeightOffset("LEFTPEATER", 0.5f)}");
        // RED-7: Award level 45 gate no longer depends on !AdventureFinished.
        Check("extra.a07.finished45true", ZenGardenAccessRules.ShouldAwardContinueGoToZenTutorial(new UserProfile { Level = 45, AdventureFinished = true }));
        Check("extra.a07.level44false", !ZenGardenAccessRules.ShouldAwardContinueGoToZenTutorial(new UserProfile { Level = 44 }));
        Check("extra.font.chargesHouseofTerror16", scene.FontCharges != null && scene.FontCharges.Name == "HouseofTerror16", $"font={scene.FontCharges?.Name}");
        var levelTitle = scene.ProbeLevelTitleText;
        Check("extra.font.levelTitleCoversResolved",
            scene.FontLevelTitle != null && !string.IsNullOrEmpty(levelTitle) && scene.FontLevelTitle.Covers(levelTitle),
            $"chinese={scene.IsChinese} title={levelTitle} font={scene.FontLevelTitle?.Name}");
        Check("extra.font.levelTitleChineseFace",
            !scene.IsChinese || (scene.FontLevelTitle != null && scene.FontLevelTitle.Name == "cn19"),
            $"chinese={scene.IsChinese} font={scene.FontLevelTitle?.Name}");
        Check("extra.font.levelTitleEnglishFace",
            scene.IsChinese || (scene.FontLevelTitle != null && scene.FontLevelTitle.Name == "HouseofTerror16"),
            $"chinese={scene.IsChinese} font={scene.FontLevelTitle?.Name}");
        Check("extra.shadow.main0", scene.ProbeShadowCount == 0, $"count={scene.ProbeShadowCount}");
        scene.ProbeSwitchGarden(GardenKind.Mushroom);
        await NextFrame(scene);
        var mshadow = scene.ProbeShadowCount;
        Check("extra.shadow.mushroom>0", mshadow > 0, $"count={mshadow}");
        scene.ProbeSwitchGarden(GardenKind.Aquarium);
        await NextFrame(scene);
        var ashadow = scene.ProbeShadowCount;
        Check("extra.shadow.aquarium==eligible", ashadow == scene.ProbeShadowEligibleCount,
            $"count={ashadow} eligible={scene.ProbeShadowEligibleCount} (aquatic actors declare no shadow)");
        scene.ProbeSwitchGarden(GardenKind.Main);
        await NextFrame(scene);
        Check("extra.shadow.main0again", scene.ProbeShadowCount == 0, $"count={scene.ProbeShadowCount}");

        // RED-6: gold watering can highlights EVERY plant in range (not only water-needy ones).
        scene.ProbeSeedFixturePlant("SUNFLOWER", 0, 0, PottedPlantAge.Full, PottedPlantNeed.None, 5, 0);
        var goldView = scene.ProbeViewCount - 1;
        scene.Profile!.StorePurchases!["GOLD_WATERINGCAN"] = 1;
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        var goldPoint = scene.ProbeViewPixel(goldView) + new Vector2(40, 40);
        scene.ProbeSetPointer(goldPoint);
        await NextFrame(scene);
        Check("extra.goldHighlight.needyNone", scene.ProbeHighlightedContainsView(goldView), $"view={goldView} highlighted={scene.ProbeHighlightedCount} range={scene.ProbeGoldRangeCount(goldPoint)}");
        Check("extra.goldHighlight.allInRange", scene.ProbeHighlightedCount == scene.ProbeGoldRangeCount(goldPoint),
            $"highlighted={scene.ProbeHighlightedCount} range={scene.ProbeGoldRangeCount(goldPoint)}");
        scene.ProbePointerDown(goldPoint, right: true); // right click cancels the tool

        // NEED_WHEELBARROW = MESSAGE_STYLE_HINT_TALL_FAST -> 500 ticks.
        scene.Profile!.StorePurchases!["WHEEL_BARROW"] = 0;
        scene.ProbeTick(1);
        scene.ProbePointerDown(CenterOf(scene.ToolRect(ZenTool.NextGarden)));
        Check("extra.needWheelbarrow.garden", scene.CurrentGarden == GardenKind.Mushroom, $"garden={scene.CurrentGarden}");
        Check("extra.needWheelbarrow.key", scene.AdviceKey == "ADVICE_NEED_WHEELBARROW", $"advice={scene.AdviceKey}");
        Check("extra.needWheelbarrow.ticks500", scene.ProbeAdviceTicksLeft == 500, $"ticks={scene.ProbeAdviceTicksLeft}");
        GD.Print($"ZENPROBE EXTRA RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>RED-1: coin clicked then LeaveGarden immediately; disk state must have wallet + Stinky.</summary>
    private async Task RunLeaveAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        Check("leave.stinky.present", scene.ProbeStinkyStateName != "none", $"state={scene.ProbeStinkyStateName}");
        var walletBefore = scene.Profile!.Coins;
        scene.AddCoin(CoinKind.Silver, 300, 260);
        scene.ProbePointerDown(new Vector2(320, 278));
        Check("leave.coin.collected", scene.ProbeCollectedCoinCount >= 1, $"collected={scene.ProbeCollectedCoinCount}");
        Check("leave.coin.notScoredYet", scene.Profile.Coins == walletBefore, $"wallet {walletBefore}->{scene.Profile.Coins}");
        scene.ProbeSetStinkyPos(111.4f, 222.6f);
        scene.LeaveGarden();
        var disk = UserProfileStore.GetCurrentProfile();
        var expectedWallet = walletBefore + CoinRules.GetCoinValue(CoinKind.Silver);
        Check("leave.disk.coinValue", disk != null && disk.Coins == expectedWallet, $"disk={disk?.Coins} expected={expectedWallet}");
        Check("leave.disk.stinkyX", disk?.ZenGarden != null && MathF.Abs(disk.ZenGarden.StinkyPosX - 111f) < 0.01f, $"x={disk?.ZenGarden?.StinkyPosX}");
        Check("leave.disk.stinkyY", disk?.ZenGarden != null && MathF.Abs(disk.ZenGarden.StinkyPosY - 223f) < 0.01f, $"y={disk?.ZenGarden?.StinkyPosY}");
        GD.Print($"ZENPROBE LEAVE RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>RED-2: two fertilizer tool grid items started in the same tick both complete.</summary>
    private async Task RunRapidAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        scene.ProbeSeedFixturePlant("PEASHOOTER", 0, 0, PottedPlantAge.Sprout, PottedPlantNeed.None, 30, 0, 3);
        scene.ProbeSeedFixturePlant("PEASHOOTER", 1, 0, PottedPlantAge.Sprout, PottedPlantNeed.None, 30, 0, 3);
        await NextFrame(scene);
        Check("rapid.needReady0", scene.ProbeViewNeed(0) == (int)PottedPlantNeed.Fertilizer, $"need={scene.ProbeViewNeed(0)}");
        Check("rapid.needReady1", scene.ProbeViewNeed(1) == (int)PottedPlantNeed.Fertilizer, $"need={scene.ProbeViewNeed(1)}");
        var rawBefore = ZenStoreIds.GetRaw(scene.Profile!.StorePurchases, ZenStoreIds.Fertilizer);
        scene.ProbeTryPickUpTool(ZenTool.Fertilizer);
        scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40, 40));
        Check("rapid.after1.count", scene.ProbeToolItemCount == 1, $"items={scene.ProbeToolItemCount}");
        Check("rapid.after1.cursor", scene.CursorTool == null, $"cursor={scene.CursorTool}");
        scene.ProbeTryPickUpTool(ZenTool.Fertilizer); // still pickable immediately
        scene.ProbePointerDown(scene.ProbeViewPixel(1) + new Vector2(40, 40));
        Check("rapid.after2.count", scene.ProbeToolItemCount == 2, $"items={scene.ProbeToolItemCount}");
        Check("rapid.after2.nodes", scene.ProbeToolNodeCount == 2, $"nodes={scene.ProbeToolNodeCount}");
        Check("rapid.after2.charges", ZenStoreIds.GetRaw(scene.Profile!.StorePurchases, ZenStoreIds.Fertilizer) == rawBefore - 2,
            $"raw={ZenStoreIds.GetRaw(scene.Profile!.StorePurchases, ZenStoreIds.Fertilizer)} before={rawBefore}");
        var waitStart = (long)Time.GetTicksMsec();
        while (scene.ProbeToolItemCount > 0 && (long)Time.GetTicksMsec() - waitStart < 8000) await NextFrame(scene);
        Check("rapid.drained", scene.ProbeToolItemCount == 0, $"items={scene.ProbeToolItemCount}");
        Check("rapid.age0Small", scene.Profile!.ZenGarden!.Plants[0].Age == PottedPlantAge.Small, $"age={scene.Profile!.ZenGarden!.Plants[0].Age}");
        Check("rapid.age1Small", scene.Profile!.ZenGarden!.Plants[1].Age == PottedPlantAge.Small, $"age={scene.Profile!.ZenGarden!.Plants[1].Age}");
        await NextFrame(scene);
        Check("rapid.noNodeLeak", scene.ProbeToolNodeCount == 0, $"nodes={scene.ProbeToolNodeCount}");
        GD.Print($"ZENPROBE RAPID RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    /// <summary>RED-4 / G09: chocolate-high walking Stinky keeps a 12-frame trail of 6 odd ghosts.</summary>
    private async Task RunTrailAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        Check("trail.stinky.present", scene.ProbeStinkyStateName != "none", $"state={scene.ProbeStinkyStateName}");
        scene.Profile!.ZenGarden!.LastStinkyChocolateTime = scene.ProbeNow();
        var startMs = (long)Time.GetTicksMsec();
        while ((long)Time.GetTicksMsec() - startMs < 8000 && scene.ProbeStinkyStateName != "WalkingLeft" && scene.ProbeStinkyStateName != "WalkingRight")
            await NextFrame(scene);
        Check("trail.walking", scene.ProbeStinkyStateName == "WalkingLeft" || scene.ProbeStinkyStateName == "WalkingRight",
            $"state={scene.ProbeStinkyStateName}");
        var trailStart = (long)Time.GetTicksMsec();
        while ((long)Time.GetTicksMsec() - trailStart < 5000 && scene.ProbeStinkyMotionTrailCount < 12) await NextFrame(scene);
        Check("trail.count12", scene.ProbeStinkyMotionTrailCount == 12, $"count={scene.ProbeStinkyMotionTrailCount} state={scene.ProbeStinkyStateName}");
        Check("trail.ghosts6", scene.ProbeStinkyTrailGhostCount == 6, $"ghosts={scene.ProbeStinkyTrailGhostCount}");
        scene.Profile!.ZenGarden!.LastStinkyChocolateTime = 0;
        await NextFrame(scene);
        Check("trail.clearCount", scene.ProbeStinkyMotionTrailCount == 0, $"count={scene.ProbeStinkyMotionTrailCount}");
        Check("trail.clearGhosts", scene.ProbeStinkyTrailGhostCount == 0, $"ghosts={scene.ProbeStinkyTrailGhostCount}");
        GD.Print($"ZENPROBE TRAIL RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static Image CaptureViewport(ZenGardenScene scene)
    {
        return scene.GetViewport().GetTexture().GetImage();
    }

    private async Task<Image> CaptureFrameAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await scene.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return CaptureViewport(scene);
    }

    private static (int count, long maxDelta) CompareCrop(Image a, int ax, int ay, Image b, int bx, int by, int w, int h)
    {
        var count = 0; long maxDelta = 0;
        for (var y = 0; y < h; y += 2)
            for (var x = 0; x < w; x += 2)
            {
                var ca = a.GetPixel(ax + x, ay + y); var cb = b.GetPixel(bx + x, by + y);
                var d = (long)MathF.Round(MathF.Abs(ca.R - cb.R) * 255f) + (long)MathF.Round(MathF.Abs(ca.G - cb.G) * 255f) + (long)MathF.Round(MathF.Abs(ca.B - cb.B) * 255f);
                if (d > 0) count++;
                if (d > maxDelta) maxDelta = d;
            }
        return (count, maxDelta);
    }

    /// <summary>J09: live DisplayServer.WindowSetSize round trips; O/span/HUD hit/arrow/center pixels.</summary>
    private async Task RunResizeAsync(ZenGardenScene scene)
    {
        await NextFrame(scene); await NextFrame(scene);
        Check("resize.start.O0", MathF.Abs(scene.WsOffsetX) < 0.01f, $"O={scene.WsOffsetX}");
        Check("resize.start.span", scene.WsSpan().IsEqualApprox(new Rect2(0, 0, 800, 600)), $"span={scene.WsSpan()}");
        Check("resize.start.window", DisplayServer.WindowGetSize().X == 800 && DisplayServer.WindowGetSize().Y == 600,
            $"window={DisplayServer.WindowGetSize()}");
        var viewsStart = scene.ProbeViewCount;
        var gardenStart = scene.CurrentGarden;

        // Arrow (left anchored) at O=0.
        scene.ProbeSetArrow(true);
        await NextFrame(scene); await NextFrame(scene);
        var arrow0 = scene.ProbeLastArrowCenter;
        Check("resize.start.arrow800", MathF.Abs(arrow0.X - (scene.ToolRect(ZenTool.WateringCan).Position.X + 35f)) < 0.01f, $"center={arrow0} water={scene.ToolRect(ZenTool.WateringCan)}");

        // --- 800x600 -> 1280x720 at runtime (same scene instance, no reload) ---
        DisplayServer.WindowSetSize(new Vector2I(1280, 720));
        var okResize = await WaitUntil(() => MathF.Abs(scene.WsOffsetX - 133f) < 0.05f, 4000);
        var o1280 = scene.WsOffsetX;
        Check("resize.1280.O133", okResize, $"O={o1280} window={DisplayServer.WindowGetSize()} visible={WidescreenLayout.VisibleSize(scene)}");
        Check("resize.1280.span", scene.WsSpan().IsEqualApprox(new Rect2(-o1280, 0, 800 + 2 * o1280, 600)), $"span={scene.WsSpan()}");
        Check("resize.1280.sameScene", GodotObject.IsInstanceValid(scene) && scene.IsInsideTree() && scene.ProbeViewCount == viewsStart,
            $"views={scene.ProbeViewCount} was={viewsStart}");
        await NextFrame(scene); await NextFrame(scene);
        var arrow1 = scene.ProbeLastArrowCenter;
        Check("resize.1280.arrowShift", MathF.Abs((arrow0.X - o1280) - arrow1.X) < 0.05f && arrow1.Y >= 89.9f && arrow1.Y <= 100.1f,
            $"arrow0={arrow0} arrow1={arrow1} O={o1280} (Y bob 90..100)");

        // Hit test with the NEW O: the watering-can slot is at contentRect - (O,0) on screen.
        var wr = scene.ToolRect(ZenTool.WateringCan);
        var waterHit = wr.GetCenter() - new Vector2(o1280, 0f);
        scene.ProbePointerDown(waterHit);
        Check("resize.1280.hitWater", scene.CursorTool == ZenTool.WateringCan, $"cursor={scene.CursorTool} point={waterHit}");
        scene.ProbePointerDown(waterHit, right: true);
        Check("resize.1280.hitWaterCancel", scene.CursorTool == null, $"cursor={scene.CursorTool}");
        // The stale (unshifted) centre must NOT pick the watering can.
        scene.ProbePointerDown(wr.GetCenter());
        Check("resize.1280.oldPointNotWater", scene.CursorTool != ZenTool.WateringCan, $"cursor={scene.CursorTool}");
        if (scene.CursorTool != null) scene.ProbePointerDown(wr.GetCenter(), right: true);

        // NextGarden left-HUD hit at the shifted position.
        var ng = scene.ToolRect(ZenTool.NextGarden);
        var ngHit = ng.GetCenter() - new Vector2(o1280, 0f);
        scene.ProbePointerDown(ngHit);
        Check("resize.1280.hitNextGarden", scene.CurrentGarden == GardenKind.Mushroom, $"garden={scene.CurrentGarden} point={ngHit}");
        if (scene.CurrentGarden != GardenKind.Main) scene.ProbeSwitchGarden(GardenKind.Main);
        await NextFrame(scene);

        // Store button (right anchored: screen point = content + O).
        var storeHit = ZenGardenScene.StoreButtonRect.GetCenter() + new Vector2(o1280, 0f);
        scene.ProbePointerDown(storeHit);
        await NextFrame(scene); await NextFrame(scene);
        var storeOpened = scene.StoreOverlay != null;
        Check("resize.1280.hitStoreRightHud", storeOpened, $"store={storeOpened} point={storeHit}");
        if (storeOpened)
        {
            scene.StoreOverlay!.ForceCloseStore();
            await NextFrame(scene); await NextFrame(scene); await NextFrame(scene);
        }
        scene.ProbeSetArrow(false);

        // --- back to 800x600: O=0, everything restored ---
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        var okBack = await WaitUntil(() => MathF.Abs(scene.WsOffsetX) < 0.01f && DisplayServer.WindowGetSize().X == 800, 4000);
        Check("resize.back800.O0", okBack, $"O={scene.WsOffsetX} window={DisplayServer.WindowGetSize()}");
        Check("resize.back800.span", scene.WsSpan().IsEqualApprox(new Rect2(0, 0, 800, 600)), $"span={scene.WsSpan()}");
        Check("resize.back800.garden", scene.CurrentGarden == gardenStart, $"garden={scene.CurrentGarden}");

        // --- pixel: background-only 800 baseline vs 1066x600 (integer O=133): centre must be identical; wings drawn ---
        scene.ProbeHideForeground();
        await NextFrame(scene); await NextFrame(scene);
        var img800 = await CaptureFrameAsync(scene);
        Check("resize.pix.800size", img800 != null && img800.GetWidth() == 800 && img800.GetHeight() == 600, $"img={img800?.GetWidth()}x{img800?.GetHeight()}");
        DisplayServer.WindowSetSize(new Vector2I(1066, 600));
        var ok1066 = await WaitUntil(() => MathF.Abs(scene.WsOffsetX - 133f) < 0.05f, 4000);
        await NextFrame(scene);
        var img1066 = await CaptureFrameAsync(scene);
        Check("resize.pix.1066O133", ok1066, $"O={scene.WsOffsetX} window={DisplayServer.WindowGetSize()}");
        Check("resize.pix.1066size", img1066 != null && img1066.GetWidth() == 1066 && img1066.GetHeight() == 600, $"img={img1066?.GetWidth()}x{img1066?.GetHeight()}");
        if (img800 != null && img1066 != null && img1066.GetWidth() == 1066)
        {
            var cmp = CompareCrop(img800, 0, 0, img1066, 133, 0, 800, 600);
            Check("resize.pix.centerIdentical", cmp.count == 0, $"diffSamples={cmp.count} maxDelta={cmp.maxDelta}");
            var wingL = img1066.GetPixel(10, 300); var wingR = img1066.GetPixel(1055, 300);
            var darkL = wingL.R < 0.02f && wingL.G < 0.02f && wingL.B < 0.02f;
            var darkR = wingR.R < 0.02f && wingR.G < 0.02f && wingR.B < 0.02f;
            Check("resize.pix.wingsVisible", !darkL && !darkR, $"L=({wingL.R:0.00},{wingL.G:0.00},{wingL.B:0.00}) R=({wingR.R:0.00},{wingR.G:0.00},{wingR.B:0.00})");
        }
        var shotResize = ProjectSettings.GlobalizePath("res://docs/evidence/v1.0.8/zen-scene/shots/resize_1066_background.png");
        Directory.CreateDirectory(Path.GetDirectoryName(shotResize)!);
        img1066?.SavePng(shotResize);

        // --- repeated round trips: O exact each time, no accumulation / no added views ---
        foreach (var (w, h, expect) in new[] { (1280, 720, 133f), (800, 600, 0f), (1066, 600, 133f), (800, 600, 0f), (1280, 720, 133f), (800, 600, 0f) })
        {
            DisplayServer.WindowSetSize(new Vector2I(w, h));
            var ok = await WaitUntil(() => MathF.Abs(scene.WsOffsetX - expect) < 0.05f, 4000);
            Check($"resize.cycle.{w}x{h}", ok, $"O={scene.WsOffsetX} expect={expect} window={DisplayServer.WindowGetSize()}");
        }
        Check("resize.cycle.viewsSame", scene.ProbeViewCount == viewsStart, $"views={scene.ProbeViewCount} was={viewsStart}");
        GD.Print($"ZENPROBE RESIZE RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static void SaveProbePng(Image? img, string fileName)
    {
        if (img == null) return;
        var path = ProjectSettings.GlobalizePath("res://docs/evidence/v1.0.8/zen-scene/shots/" + fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        img.SavePng(path);
    }

    private static (int x0, int y0, int x1, int y1, int count) DiffBBox(Image a, Image b) => DiffBBoxIn(a, b, 0, 0, Math.Min(a.GetWidth(), b.GetWidth()) - 1, Math.Min(a.GetHeight(), b.GetHeight()) - 1);

    private static (int x0, int y0, int x1, int y1, int count) DiffBBoxIn(Image a, Image b, int rx0, int ry0, int rx1, int ry1)
    {
        var x0 = int.MaxValue; var y0 = int.MaxValue; var x1 = -1; var y1 = -1; var count = 0;
        for (var y = Math.Max(0, ry0); y <= Math.Min(Math.Min(a.GetHeight(), b.GetHeight()) - 1, ry1); y++)
            for (var x = Math.Max(0, rx0); x <= Math.Min(Math.Min(a.GetWidth(), b.GetWidth()) - 1, rx1); x++)
            {
                var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
                if (MathF.Abs(ca.R - cb.R) > 0.002f || MathF.Abs(ca.G - cb.G) > 0.002f || MathF.Abs(ca.B - cb.B) > 0.002f)
                {
                    count++;
                    if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y;
                }
            }
        return (x0, y0, x1, y1, count);
    }

    private static (int x0, int y0, int x1, int y1) AlphaBBox(Texture2D? tex, float alphaThreshold = 0.02f)
    {
        if (tex == null) return (-1, -1, -1, -1);
        var img = tex.GetImage();
        if (img == null) return (-1, -1, -1, -1);
        var x0 = int.MaxValue; var y0 = int.MaxValue; var x1 = -1; var y1 = -1;
        for (var y = 0; y < img.GetHeight(); y++)
            for (var x = 0; x < img.GetWidth(); x++)
                if (img.GetPixel(x, y).A > alphaThreshold) { if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }
        return (x0, y0, x1, y1);
    }

    private static int DiffCountIn(Image a, Image b, int rx0, int ry0, int rx1, int ry1)
    {
        var n = 0;
        rx0 = Math.Max(0, rx0); ry0 = Math.Max(0, ry0);
        rx1 = Math.Min(Math.Min(a.GetWidth(), b.GetWidth()) - 1, rx1);
        ry1 = Math.Min(Math.Min(a.GetHeight(), b.GetHeight()) - 1, ry1);
        for (var y = ry0; y <= ry1; y++)
            for (var x = rx0; x <= rx1; x++)
            {
                var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
                if (MathF.Abs(ca.R - cb.R) > 0.002f || MathF.Abs(ca.G - cb.G) > 0.002f || MathF.Abs(ca.B - cb.B) > 0.002f) n++;
            }
        return n;
    }

    /// <summary>F19: pixel bbox of each cursor sprite against a no-cursor frame of the same empty spot.</summary>
    private async Task RunCursorAsync(ZenGardenScene scene)
    {
        await NextFrame(scene); await NextFrame(scene);
        Check("cursor.start.plain", scene.CursorTool == null, $"cursor={scene.CursorTool}");
        var P = new Vector2(-1, -1);
        for (var y = 220; y <= 380 && P.X < 0; y += 20)
            for (var x = 160; x <= 440; x += 20)
                if (!scene.ProbeHasViewAt(new Vector2(x, y))) { P = new Vector2(x, y); break; }
        Check("cursor.emptyPoint", P.X >= 0, $"P={P}");
        var artDir = ShotPath;
        if (!string.IsNullOrWhiteSpace(artDir))
        {
            if (!Path.IsPathRooted(artDir)) artDir = ProjectSettings.GlobalizePath(artDir);
            Directory.CreateDirectory(artDir);
        }
        void SaveFrame(string name, Image image)
        {
            if (!string.IsNullOrWhiteSpace(artDir)) image.SavePng(Path.Combine(artDir, name + ".png"));
        }
        var C = ZenGardenScene.CursorWidgetOrigin;
        GD.Print($"ZENPROBE CURSOR AUDIT pointer={P} widgetOrigin=({C.X},{C.Y}) artDir={artDir ?? "<none>"}");
        scene.ProbeSetPointer(P);
        await NextFrame(scene); await NextFrame(scene);
        var baseImg = await CaptureFrameAsync(scene);
        SaveFrame("00_base_no_cursor", baseImg);
        var baseAgain = await CaptureFrameAsync(scene);
        var noise = DiffBBox(baseImg, baseAgain);
        Check("cursor.baseStatic", noise.count == 0, $"noise={noise.count}");

        // local ox/oy are CursorObject::Draw coordinates relative to the widget origin
        // (mouse + CursorWidgetOrigin). Expected screen top-left = pointer + origin + local.
        var cases = new (string name, ZenTool tool, string tex, float ox, float oy)[]
        {
            ("watering", ZenTool.WateringCan, "images/WateringCan.png", -3f, 12f),
            ("fertilizer", ZenTool.Fertilizer, "images/Fertilizer.png", -15f, 0f),
            // CursorObject.cpp 95-97 uses IMAGE_BUG_SPRAY (72x72), not the reanim bottle texture.
            ("bugspray", ZenTool.BugSpray, "images/bug_spray.png", -9f, -1f),
            ("phonograph", ZenTool.Phonograph, "images/Phonograph.png", -17f, 10f),
            ("chocolate", ZenTool.Chocolate, "images/chocolate.png", -2f, -8f),
            ("glove", ZenTool.GardeningGlove, "images/Zen_GardenGlove.png", -17f, 15f),
            ("moneysign", ZenTool.MoneySign, "images/Zen_MoneySign.png", -17f, -10f),
            ("wheelbarrow", ZenTool.WheelBarrow, "images/Zen_WheelBarrow.png", -20f, -30f),
        };
        foreach (var c in cases)
        {
            scene.ProbeTryPickUpTool(c.tool);
            Check($"cursor.{c.name}.selected", scene.CursorTool == c.tool, $"cursor={scene.CursorTool}");
            var img = await CaptureFrameAsync(scene);
            // Selecting a tool also removes its toolbar icon (1051 DrawZenButtons) -> restrict the
            // cursor-sprite bbox comparison to the board area below the toolbar.
            var d = DiffBBoxIn(baseImg, img, 0, 100, 799, 599);
            var tex = scene.ProbeTexture(c.tex);
            var tw = tex?.GetWidth() ?? 0; var th = tex?.GetHeight() ?? 0;
            var ex = (int)MathF.Round(P.X + C.X + c.ox); var ey = (int)MathF.Round(P.Y + C.Y + c.oy);
            var ab = AlphaBBox(tex);
            var ex0 = ex + ab.x0; var ey0 = ey + ab.y0; var ex1 = ex + ab.x1; var ey1 = ey + ab.y1;
            // A couple of semi-transparent edge pixels may produce a sub-threshold blend: allow 1px slack.
            var match = tex != null && Math.Abs(d.x0 - ex0) <= 1 && Math.Abs(d.y0 - ey0) <= 1 && Math.Abs(d.x1 - ex1) <= 1 && Math.Abs(d.y1 - ey1) <= 1 && d.count > 0;
            Check($"cursor.{c.name}.bbox", match, $"P={P} origin=({C.X},{C.Y}) local=({c.ox},{c.oy}) topLeft=({ex},{ey}) diff=({d.x0},{d.y0})-({d.x1},{d.y1}) n={d.count} tex={tw}x{th} alphaBBox={ab} expected=({ex0},{ey0})-({ex1},{ey1})");
            GD.Print($"ZENPROBE CURSOR112 tool={c.name} pointer={P} local=({c.ox},{c.oy}) origin=({C.X},{C.Y}) imageTopLeft=({ex},{ey}) absoluteOffset=({ex - (int)P.X},{ey - (int)P.Y}) tex={tw}x{th} alphaBBox={ab} diff=({d.x0},{d.y0})-({d.x1},{d.y1})");
            SaveFrame(c.name == "wheelbarrow" ? "tool_wheelbarrow_empty" : "tool_" + c.name, img);
            if (c.name == "glove" || c.name == "phonograph") SaveProbePng(img, $"cursor_{c.name}_sprite.png");
            scene.ProbeCancelTool();
            await NextFrame(scene);
        }

        // Gold watering: CursorObject local reticle (-62,-37) + gold can (-3,12), both
        // translated by CursorWidgetOrigin. The reticle must be the RGB + '_' alpha pair.
        scene.Profile!.StorePurchases!["GOLD_WATERINGCAN"] = 1;
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        var imgGold = await CaptureFrameAsync(scene);
        var dg = DiffBBoxIn(baseImg, imgGold, 0, 100, 799, 599);
        var retTex = scene.GoldReticleTexture();
        var goldTex = scene.ProbeTexture("images/WateringCanGold.png");
        var retW = retTex?.GetWidth() ?? 0; var retH = retTex?.GetHeight() ?? 0;
        var goldW = goldTex?.GetWidth() ?? 0; var goldH = goldTex?.GetHeight() ?? 0;
        var retImg = retTex?.GetImage();
        var midA = retImg?.GetPixel(96, 98).A ?? -1f;
        var ringA = retImg?.GetPixel(96, 3).A ?? -1f;
        var cornerA = retImg?.GetPixel(0, 0).A ?? -1f;
        Check("cursor.gold.alphaMask", retW == 193 && retH == 196 && MathF.Abs(midA - 51f / 255f) < 0.005f && ringA > 0.99f && cornerA < 0.001f,
            $"tex={retW}x{retH} alpha mid={midA:0.####}(51/255) ring={ringA:0.###} corner={cornerA:0.###}");
        var rx = (int)MathF.Round(P.X + C.X - 62f); var ry = (int)MathF.Round(P.Y + C.Y - 37f);
        var gx = (int)MathF.Round(P.X + C.X - 3f); var gy = (int)MathF.Round(P.Y + C.Y + 12f);
        var ra = AlphaBBox(retTex, 0.002f); var ga = AlphaBBox(goldTex);
        var ux0 = Math.Min(rx + ra.x0, gx + ga.x0); var uy0 = Math.Min(ry + ra.y0, gy + ga.y0);
        var ux1 = Math.Max(rx + ra.x1, gx + ga.x1); var uy1 = Math.Max(ry + ra.y1, gy + ga.y1);
        var goldMatch = retTex != null && goldTex != null && Math.Abs(dg.x0 - ux0) <= 1 && Math.Abs(dg.y0 - uy0) <= 1 && Math.Abs(dg.x1 - ux1) <= 1 && Math.Abs(dg.y1 - uy1) <= 1;
        Check("cursor.gold.bboxUnion", goldMatch,
            $"diff=({dg.x0},{dg.y0})-({dg.x1},{dg.y1}) n={dg.count} expected=({ux0},{uy0})-({ux1},{uy1}) retOrigin=({rx},{ry}) retAlphaBBox={ra} canOrigin=({gx},{gy}) canAlphaBBox={ga} ret={retW}x{retH} gold={goldW}x{goldH}");
        GD.Print($"ZENPROBE CURSOR112 tool=gold pointer={P} reticleTopLeft=({rx},{ry}) reticleGlobalOffset=({rx - (int)P.X},{ry - (int)P.Y}) alphaMid={midA:0.####} ring={ringA:0.###} corner={cornerA:0.###} retAlphaBBox={ra} canTopLeft=({gx},{gy}) canScale=1.0 diff=({dg.x0},{dg.y0})-({dg.x1},{dg.y1})");
        SaveFrame("tool_watering_gold", imgGold);
        SaveProbePng(imgGold, "cursor_gold_watering.png");
        scene.ProbeCancelTool();
        await NextFrame(scene);
        scene.Profile!.StorePurchases!["GOLD_WATERINGCAN"] = 0;

        // Glove drag: the potted preview and the 100-alpha CursorPreview ghost must actually paint pixels.
        scene.ProbeSeedFixturePlant("SUNFLOWER", 0, 0, PottedPlantAge.Full, PottedPlantNeed.None, 5, 0);
        await NextFrame(scene); await NextFrame(scene);
        scene.ProbeTryPickUpTool(ZenTool.GardeningGlove);
        scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40, 40));
        Check("cursor.glovedrag.started", scene.ProbeDraggingIndex >= 0, $"drag={scene.ProbeDraggingIndex}");
        var gpx = ZenGardenGrid.GridToPixelX(GardenKind.Main, 5, 2);
        var gpy = ZenGardenGrid.GridToPixelY(GardenKind.Main, 5, 2);
        var dragPoint = new Vector2(gpx + 40, gpy + 40);
        scene.ProbeSetPointer(dragPoint);
        await NextFrame(scene); await NextFrame(scene);
        Check("cursor.glovedrag.ghostVisible", scene.ProbeCursorGhostVisible, $"ghost={scene.ProbeCursorGhostVisible}");
        var previewExpected = dragPoint + C + new Vector2(-22f, -38f);
        Check("cursor.glovedrag.previewPosition", scene.ProbeCursorPreviewVisible && scene.ProbeCursorPreviewPosition == previewExpected,
            $"preview={scene.ProbeCursorPreviewPosition} expected={previewExpected} pointer={dragPoint} local=(-22,-38) origin=({C.X},{C.Y})");
        var imgDrag = await CaptureFrameAsync(scene);
        SaveFrame("drag_glove_main_full", imgDrag);
        SaveProbePng(imgDrag, "cursor_glove_drag.png");
        scene.ProbeCancelTool();
        await NextFrame(scene); await NextFrame(scene);
        var imgAfter = await CaptureFrameAsync(scene);
        SaveFrame("drag_glove_cancelled", imgAfter);
        var ghostPixels = DiffCountIn(imgDrag, imgAfter, gpx - 30, gpy - 40, gpx + 120, gpy + 140);
        Check("cursor.glovedrag.ghostPixels", ghostPixels > 200, $"diffPixels={ghostPixels} (region {gpx - 30},{gpy - 40}..{gpx + 120},{gpy + 140})");

        // --- WHEEELBARROW with a plant: wheelbarrow image local(-20,-23) and ONE age-scaled
        // potted preview: SMALL local(10,-35) scale .6, MEDIUM(15,-25) .5, otherwise (21,-15) .4.
        // All coordinates are CursorObject-local, then shifted by the widget origin.
        scene.ProbeTryPickUpTool(ZenTool.WheelBarrow);
        scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40, 40));
        Check("cursor.cart.loaded", scene.ProbeCartIndex >= 0, $"cart={scene.ProbeCartIndex}");
        scene.ProbeTryPickUpTool(ZenTool.WheelBarrow);
        Check("cursor.cart.holding", scene.CursorTool == ZenTool.WheelBarrow, $"cursor={scene.CursorTool}");
        scene.ProbeSetPointer(P);
        await NextFrame(scene); await NextFrame(scene);
        var cartIdx = scene.ProbeCartIndex;
        var cartPlant = cartIdx >= 0 ? scene.Profile!.ZenGarden!.Plants[cartIdx] : null;
        var ageCases = new (string name, PottedPlantAge age, float scale, Vector2 local)[]
        {
            ("small", PottedPlantAge.Small, 0.6f, new Vector2(10f, -35f)),
            ("medium", PottedPlantAge.Medium, 0.5f, new Vector2(15f, -25f)),
            ("full", PottedPlantAge.Full, 0.4f, new Vector2(21f, -15f)),
        };
        if (cartPlant != null)
        {
            foreach (var a in ageCases)
            {
                cartPlant.Age = a.age;
                await NextFrame(scene); await NextFrame(scene);
                var expectedPos = P + C + a.local;
                var ok = scene.ProbeCursorPreviewVisible && scene.ProbeCursorPreviewDrawPot &&
                         MathF.Abs(scene.ProbeCursorPreviewScale - a.scale) < 0.001f &&
                         scene.ProbeCursorPreviewPosition == expectedPos;
                Check($"cursor.cart.preview.{a.name}", ok,
                    $"pointer={P} local={a.local} origin=({C.X},{C.Y}) pos={scene.ProbeCursorPreviewPosition} expectedPos={expectedPos} scale={scene.ProbeCursorPreviewScale} expectedScale={a.scale} pot={scene.ProbeCursorPreviewDrawPot}");
                GD.Print($"ZENPROBE CURSOR112 wheelbarrowLoaded={a.name} pointer={P} imageLocal=(-20,-23) imageOffset=(-45,-58) previewLocal=({a.local.X},{a.local.Y}) previewPointerOffset=({a.local.X + C.X},{a.local.Y + C.Y}) previewPos={scene.ProbeCursorPreviewPosition} scale={scene.ProbeCursorPreviewScale} pot={scene.ProbeCursorPreviewDrawPot}");
                var shot = await CaptureFrameAsync(scene);
                SaveFrame($"wheelbarrow_loaded_{a.name}", shot);
            }
            cartPlant.Age = PottedPlantAge.Full;
        }
        else Check("cursor.cart.preview", false, "cart plant missing");

        // PLANT_FROM_WHEEL_BARROW: plain glove cursor clicks the loaded wheelbarrow button.
        // No wheelbarrow image; the carried potted preview uses PLANT_FROM_GLOVE/main offset
        // (-22,-38), scale 1.0, pot=true -> pointer +(-47,-73).
        scene.ProbeCancelTool();
        await NextFrame(scene);
        scene.ProbeSetCursorTool(ZenTool.GardeningGlove);
        scene.ProbePointerDown(scene.ToolRect(ZenTool.WheelBarrow).GetCenter());
        Check("cursor.cart.fromWheel.hand", scene.CursorTool == ZenTool.WheelBarrow && scene.ProbeCartIndex >= 0,
            $"cursor={scene.CursorTool} cart={scene.ProbeCartIndex}");
        scene.ProbeSetPointer(P);
        await NextFrame(scene); await NextFrame(scene);
        var fromWheelExpected = P + C + new Vector2(-22f, -38f);
        Check("cursor.cart.fromWheel.preview", scene.ProbeCursorPreviewVisible && scene.ProbeCursorPreviewDrawPot &&
              MathF.Abs(scene.ProbeCursorPreviewScale - 1f) < 0.001f && scene.ProbeCursorPreviewPosition == fromWheelExpected,
            $"pos={scene.ProbeCursorPreviewPosition} expectedPos={fromWheelExpected} scale={scene.ProbeCursorPreviewScale} pot={scene.ProbeCursorPreviewDrawPot}");
        GD.Print($"ZENPROBE CURSOR112 fromWheelbarrow pointer={P} image=none previewLocal=(-22,-38) previewPointerOffset=(-47,-73) previewPos={scene.ProbeCursorPreviewPosition} scale={scene.ProbeCursorPreviewScale} pot={scene.ProbeCursorPreviewDrawPot}");
        var fromWheelShot = await CaptureFrameAsync(scene);
        SaveFrame("drag_from_wheelbarrow_main_full", fromWheelShot);

        // Non-main gardens: PLANT_FROM_GLOVE draws the potted plant WITHOUT a pot at local
        // (-10,-10), scale 1.0 -> pointer +(-35,-45). Verify both garden kinds.
        foreach (var (garden, seed, name) in new[] { (GardenKind.Mushroom, "PUFF_SHROOM", "mushroom"), (GardenKind.Aquarium, "LILY_PAD", "aquarium") })
        {
            scene.ProbeCancelTool();
            await NextFrame(scene);
            scene.ProbeSwitchGarden(garden);
            await NextFrame(scene); await NextFrame(scene);
            scene.ProbeSeedFixturePlant(seed, 0, 0, PottedPlantAge.Medium, PottedPlantNeed.None, 5, 0);
            await NextFrame(scene); await NextFrame(scene);
            scene.ProbeTryPickUpTool(ZenTool.GardeningGlove);
            scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40, 40));
            var dragP = new Vector2(430f, 310f);
            scene.ProbeSetPointer(dragP);
            await NextFrame(scene); await NextFrame(scene);
            var expectedPos = dragP + C + new Vector2(-10f, -10f);
            var ok = scene.ProbeCursorPreviewVisible && !scene.ProbeCursorPreviewDrawPot &&
                     MathF.Abs(scene.ProbeCursorPreviewScale - 1f) < 0.001f && scene.ProbeCursorPreviewPosition == expectedPos;
            Check($"cursor.glove.{name}.preview", ok,
                $"drag={scene.ProbeDraggingIndex} pos={scene.ProbeCursorPreviewPosition} expectedPos={expectedPos} scale={scene.ProbeCursorPreviewScale} pot={scene.ProbeCursorPreviewDrawPot}");
            GD.Print($"ZENPROBE CURSOR112 glove.{name} pointer={dragP} previewLocal=(-10,-10) previewPointerOffset=(-35,-45) previewPos={scene.ProbeCursorPreviewPosition} scale={scene.ProbeCursorPreviewScale} pot={scene.ProbeCursorPreviewDrawPot}");
            var shot = await CaptureFrameAsync(scene);
            SaveFrame($"drag_glove_{name}_medium", shot);
        }

        GD.Print($"ZENPROBE CURSOR RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static int AddPinnedCoin(ZenGardenScene scene, CoinKind kind, float x, float y)
    {
        var i = scene.CoinCount;
        scene.AddCoin(kind, 0, 0);
        scene.ProbePinCoin(i, x, y);
        return i;
    }

    private static float StinkySpeedX(ZenGardenScene scene, float animRate)
    {
        var pl = scene.ProbeStinkyPlayer!;
        var track = pl.Definition!.FindTrack("_ground")!;
        var gf = Mathf.Clamp(pl.CurrentGlobalFrame, 0, track.Frames.Length - 2);
        var dis = track.Frames[gf + 1].X - track.Frames[gf].X;
        return dis * 0.01f * animRate * 15f;
    }

    /// <summary>G05/G06/G08: per-frame Stinky goal weighting, 20px coin collection gate, movement speed.</summary>
    private async Task RunStinkyAsync(ZenGardenScene scene)
    {
        await NextFrame(scene); await NextFrame(scene);
        var s = scene.ProbeStinky;
        Check("stinky.present", s != null && scene.ProbeStinkyPlayer != null, $"state={scene.ProbeStinkyStateName}");
        if (s == null) { GD.Print($"ZENPROBE STINKY RESULT checks={_checks} failures={_failures}"); scene.GetTree().Quit(1); return; }

        scene.Profile!.ZenGarden!.LastStinkyChocolateTime = scene.ProbeNow();
        var w0 = (long)Time.GetTicksMsec();
        while ((long)Time.GetTicksMsec() - w0 < 8000 && scene.ProbeStinkyStateName != "WalkingLeft" && scene.ProbeStinkyStateName != "WalkingRight") await NextFrame(scene);
        Check("stinky.wakeWalk", scene.ProbeStinkyStateName == "WalkingLeft" || scene.ProbeStinkyStateName == "WalkingRight", $"state={scene.ProbeStinkyStateName}");
        scene.ProbeClearCoins();

        // ---------------- G05 coin weights ----------------
        // gold: 46.1-40=6.1 beats silver 30
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 400, 300, 100);
        AddPinnedCoin(scene, CoinKind.Silver, 330, 270); // point (330,300): weight 30
        AddPinnedCoin(scene, CoinKind.Gold, 335, 300);   // point (335,330): 46.097-40=6.097
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.goldWeight", MathF.Abs(s.GoalX - 335f) < 0.01f && MathF.Abs(s.GoalY - 330f) < 0.01f && s.GoalCounter == 100,
            $"goal=({s.GoalX:0.###},{s.GoalY:0.###}) counter={s.GoalCounter}");
        // diamond: -80 (67.08-80=-12.9) beats silver 30
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 400, 300, 100);
        AddPinnedCoin(scene, CoinKind.Silver, 330, 270);
        AddPinnedCoin(scene, CoinKind.Diamond, 360, 300); // point (360,330): 67.08-80=-12.9
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.diamondWeight", MathF.Abs(s.GoalX - 360f) < 0.01f && MathF.Abs(s.GoalY - 330f) < 0.01f && s.GoalCounter == 100,
            $"goal=({s.GoalX:0.###},{s.GoalY:0.###}) counter={s.GoalCounter}");

        // Only landed coins: an in-flight diamond is skipped; curDist>10 => goal untouched & counter untouched.
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 300, 50);
        scene.AddCoin(CoinKind.Diamond, 300, 300);
        Check("stinky.g05.inflightNotLanded", scene.ProbeCoinY(0) != scene.ProbeCoinGroundY(0), $"y={scene.ProbeCoinY(0)} ground={scene.ProbeCoinGroundY(0)}");
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.inflightSkipped", MathF.Abs(s.GoalX - 500f) < 0.01f && s.GoalCounter == 50, $"goal=({s.GoalX},{s.GoalY}) counter={s.GoalCounter}");
        scene.ProbeLandCoin(0);
        var landedY = scene.ProbeCoinY(0);
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.landedChosen", MathF.Abs(s.GoalX - 300f) < 0.01f && MathF.Abs(s.GoalY - (landedY + 30f)) < 0.01f && s.GoalCounter == 100,
            $"goal=({s.GoalX},{s.GoalY}) coinY={landedY}");

        // last-goal penalty: coin at last goal (330,300) weight 30-20=10 beats gold 60-40=20; from a far goal the same gold wins.
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 330, 300, 100);
        AddPinnedCoin(scene, CoinKind.Silver, 330, 270); // candidate (330,300): 30-20=10 (last goal)
        AddPinnedCoin(scene, CoinKind.Gold, 300, 330);   // candidate (300,360): 60-40=20
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.lastGoalPenalty", MathF.Abs(s.GoalX - 330f) < 0.01f && MathF.Abs(s.GoalY - 300f) < 0.01f,
            $"goal=({s.GoalX},{s.GoalY}) (penalised silver must beat gold)");
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 300, 100);
        scene.ProbePickStinkyGoal();
        Check("stinky.g05.noPenaltyGold", MathF.Abs(s.GoalX - 300f) < 0.01f && MathF.Abs(s.GoalY - 360f) < 0.01f,
            $"goal=({s.GoalX},{s.GoalY}) (far goal -> gold 20 beats silver 30)");

        // no coin + curDist<=10 -> weighted special-grid spot (pixel+15,pixel+80), counter=100.
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 500, 300, 500, 300, 0);
        scene.ProbePickStinkyGoal();
        var spotHit = false;
        foreach (var pl in ZenGardenGrid.GetPlacements(scene.CurrentGarden))
            if (MathF.Abs(s.GoalX - (pl.PixelX + 15f)) < 0.01f && MathF.Abs(s.GoalY - (pl.PixelY + 80f)) < 0.01f) spotHit = true;
        Check("stinky.g05.spotFallback", spotHit && s.GoalCounter == 100, $"goal=({s.GoalX},{s.GoalY}) counter={s.GoalCounter}");

        // goal on the other side while walking left -> Turn state.
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.WalkingLeft, 300, 300, 200, 300, 100);
        AddPinnedCoin(scene, CoinKind.Silver, 360, 260); // candidate (360,290)
        scene.ProbePickStinkyGoal();
        Check("stinky.g08.turnOnOppositeGoal", s.State == StinkyActivity.TurningRight && scene.ProbeStinkyAnimName == "anim_turn",
            $"state={s.State} anim={scene.ProbeStinkyAnimName}");
        var turnStart = (long)Time.GetTicksMsec();
        while ((long)Time.GetTicksMsec() - turnStart < 3000 && s.State == StinkyActivity.TurningRight) await NextFrame(scene);
        Check("stinky.g08.turnEndsWalking", s.State == StinkyActivity.WalkingRight && scene.ProbeStinkyAnimName == "anim_crawl",
            $"state={s.State} anim={scene.ProbeStinkyAnimName}");

        // ---------------- G06 collection radius ----------------
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.TurningLeft, 300, 300, 300, 300, 50);
        var ci = AddPinnedCoin(scene, CoinKind.Silver, 300, 290); // candidate y+30 = 320 -> distance exactly 20
        scene.ProbeTick(1);
        Check("stinky.g06.exact20NoCollect", scene.ProbeCollectedCoinCount == 0, $"collected={scene.ProbeCollectedCoinCount} y={scene.ProbeCoinY(ci)}");
        scene.ProbePinCoin(ci, 300, 289.9f); // 19.9 < 20 -> collect & FOLEY_COIN
        scene.ProbeTick(1);
        Check("stinky.g06.inside20Collect", scene.ProbeCollectedCoinCount == 1, $"collected={scene.ProbeCollectedCoinCount}");
        Check("stinky.g06.silverSound", scene.ProbeLastSfx == "coin.ogg", $"sfx={scene.ProbeLastSfx}");
        // diamond inside radius -> SOUND_DIAMOND (any coin type is collected by Stinky)
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.TurningLeft, 300, 300, 300, 300, 50);
        var di = AddPinnedCoin(scene, CoinKind.Diamond, 300, 290);
        scene.ProbePinCoin(di, 300, 289.9f);
        scene.ProbeTick(1);
        Check("stinky.g06.anyKindCollect", scene.ProbeCollectedCoinCount == 2, $"collected={scene.ProbeCollectedCoinCount}");
        Check("stinky.g06.diamondSound", scene.ProbeLastSfx == "diamond.ogg", $"sfx={scene.ProbeLastSfx}");

        // ---------------- G08 per-frame movement ----------------
        scene.ProbeClearCoins();
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 330, 100);
        var vl = scene.ProbeLastSfx;
        var expX12 = MathF.Max(StinkySpeedX(scene, 12f), 0.5f);
        scene.ProbeTick(1);
        Check("stinky.g08.highSpeedX", MathF.Abs((s.PosX - 300f) - expX12) < 0.01f, $"dx={s.PosX - 300f:0.####} expected={expX12:0.####}");
        Check("stinky.g08.highSpeedY1", MathF.Abs((s.PosY - 300f) - 1f) < 0.01f, $"dy={s.PosY - 300f:0.####} expected=1.0 (deltaY=-30 curve)");

        // deltaY=-10 -> TodAnimateCurveFloatTime(20,5,|dy|,1,.2) = 1+(0.2-1)*2/3 = 0.46667
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 310, 100);
        var expX12b = MathF.Max(StinkySpeedX(scene, 12f), 0.5f);
        scene.ProbeTick(1);
        Check("stinky.g08.highSpeedYcurve", MathF.Abs((s.PosY - 300f) - 0.4666667f) < 0.01f, $"dy={s.PosY - 300f:0.####} expected=0.46667 (deltaY=-10)");
        Check("stinky.g08.highSpeedXb", MathF.Abs((s.PosX - 300f) - expX12b) < 0.01f, $"dx={s.PosX - 300f:0.####} expected={expX12b:0.####}");

        // non-chocolate awake: animRate 6 -> about half speed; speedY base 0.5.
        scene.Profile.ZenGarden.LastStinkyChocolateTime = 0;
        scene.Profile.StorePurchases!["STINKY_THE_SNAIL"] = (int)scene.ProbeNow(); // bought now -> awake 180s
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 330, 100);
        var expX6 = StinkySpeedX(scene, 6f); // the 0.5 minimum only applies while high on chocolate
        scene.ProbeTick(1);
        Check("stinky.g08.normalSpeedX", MathF.Abs((s.PosX - 300f) - expX6) < 0.01f, $"dx={s.PosX - 300f:0.####} expected={expX6:0.####}");
        Check("stinky.g08.normalSpeedY05", MathF.Abs((s.PosY - 300f) - 0.5f) < 0.01f, $"dy={s.PosY - 300f:0.####} expected=0.5");

        // chocolate cursor while NOT high -> speed 0 and anim_idle.
        scene.ProbeStinkyPlay("anim_crawl", true, 6f);
        scene.ProbeStinkyPlace(StinkyActivity.WalkingRight, 300, 300, 500, 330, 100);
        scene.ProbeSetCursorTool(ZenTool.Chocolate);
        scene.ProbeTick(1);
        Check("stinky.g08.chocolateCursorStops", MathF.Abs(s.PosX - 300f) < 0.01f && MathF.Abs(s.PosY - 300f) < 0.01f,
            $"pos=({s.PosX:0.##},{s.PosY:0.##})");
        Check("stinky.g08.chocolateCursorIdleAnim", scene.ProbeStinkyAnimName == "anim_idle", $"anim={scene.ProbeStinkyAnimName}");
        scene.ProbeSetCursorTool(null);

        GD.Print($"ZENPROBE STINKY RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task RunTutorialAsync(ZenGardenScene scene)
    {
        await NextFrame(scene);
        await NextFrame(scene);
        GD.Print($"ZENPROBE TUTORIAL begin ready={scene.IsReadyScene} tutorial={scene.TutorialMode} state={(int)scene.TutorialState} dave={scene.DaveMessageIndex}");
        Check("tut.start.mode", scene.TutorialMode);
        Check("tut.start.state.off", scene.TutorialState == ZenTutorialState.Off, $"state={scene.TutorialState}");
        Check("tut.start.dave2100", scene.DaveMessageIndex == 2100, $"dave={scene.DaveMessageIndex}");
        Check("tut.start.menuHidden", !scene.ProbeMenuButtonVisible);
        Check("tut.start.storeHidden", !scene.ProbeStoreButtonVisible);
        Check("tut.start.zeroPlants", (scene.Profile?.ZenGarden?.Plants.Count ?? 0) == 0);

        // ---- Dave mouth override + real inline anim_blink (Dave_head, Dave_eye hidden)
        var naturalMouth = DaveRules.MouthSymbol(scene.DaveText);
        var naturalMouthApplied = scene.ProbeDaveMouthOverride(out var mouthSymbol);
        Check("tut.dave.mouthNatural", mouthSymbol == naturalMouth && (naturalMouth.Length == 0 ? !naturalMouthApplied : naturalMouthApplied),
            $"mouth=[{mouthSymbol}] len={mouthSymbol?.Length} expected=[{naturalMouth}] len={naturalMouth?.Length} applied={naturalMouthApplied} text=[{scene.DaveText}]");
        Check("tut.dave.mouthTagged", scene.ProbeTestDaveMouth("{MOUTH_BIG_SMILE}probe text"), "IMAGE_REANIM_CRAZYDAVE_MOUTH1");
        var blinkStart = (long)Time.GetTicksMsec(); var blinkSeen = false;
        while ((long)Time.GetTicksMsec() - blinkStart < 6000)
        {
            await NextFrame(scene);
            if (scene.ProbeDaveBlinkAttached) { blinkSeen = true; break; }
        }
        Check("tut.dave.blinkAttached", blinkSeen && scene.ProbeDaveBlinkInline && scene.ProbeDaveEyeHidden,
            $"seen={blinkSeen} inline={scene.ProbeDaveBlinkInline} eyeHidden={scene.ProbeDaveEyeHidden}");
        var blinkEnd = (long)Time.GetTicksMsec();
        while (scene.ProbeDaveBlinkAttached && (long)Time.GetTicksMsec() - blinkEnd < 3000) await NextFrame(scene);
        Check("tut.dave.blinkDetached", !scene.ProbeDaveBlinkAttached, $"attached={scene.ProbeDaveBlinkAttached}");

        scene.ProbeAdvanceDave(); // 2101
        Check("tut.dave.2101", scene.DaveMessageIndex == 2101, $"dave={scene.DaveMessageIndex}");
        scene.ProbeAdvanceDave(); // 2102 + gift
        Check("tut.dave.2102", scene.DaveMessageIndex == 2102, $"dave={scene.DaveMessageIndex}");
        var plants = scene.Profile?.ZenGarden?.Plants;
        Check("tut.gift.count2", plants != null && plants.Count == 2, $"count={plants?.Count ?? -1}");
        if (plants != null && plants.Count == 2)
        {
            var ok = true; var detail = "";
            foreach (var p in plants)
            {
                ok &= p.Seed == "MARIGOLD" && p.Age == PottedPlantAge.Sprout && p.FeedingsPerGrow == 3 &&
                      (int)p.DrawVariation >= 2 && (int)p.DrawVariation <= 12;
                detail += $"[{p.Seed} {p.Age} v={p.DrawVariation} f={p.FeedingsPerGrow} L={p.FacingLeft}]";
            }
            Check("tut.gift.fields", ok, detail);
        }
        scene.ProbeAdvanceDave(); // 2103
        Check("tut.dave.2103", scene.DaveMessageIndex == 2103);
        scene.ProbeAdvanceDave(); // 2104
        Check("tut.dave.2104", scene.DaveMessageIndex == 2104);
        scene.ProbeAdvanceDave(); // shows arrow, Dave leaves, state 22
        Check("tut.arrow.on", scene.TutorialArrowWatering);
        Check("tut.state.22", scene.TutorialState == ZenTutorialState.PickUpWater, $"state={scene.TutorialState}");
        Check("tut.advice.pickWater", scene.AdviceKey == "ADVICE_ZEN_GARDEN_PICK_UP_WATER", $"advice={scene.AdviceKey}");
        Check("tut.advice.pickWater.ticks1500", scene.ProbeAdviceTicksLeft == 1500, $"ticks={scene.ProbeAdviceTicksLeft}");
        Check("tut.dave.left", scene.DaveMessageIndex < 0, $"dave={scene.DaveMessageIndex}");
        // Tutorial arrow geometry: DownArrow centre at watering rect+(35,90) + 0..10 bob.
        await NextFrame(scene);
        await NextFrame(scene);
        var wrect = scene.ToolRect(ZenTool.WateringCan);
        var ac = scene.ProbeLastArrowCenter;
        var offsY = ac.Y - (wrect.Position.Y + 90f);
        Check("tut.arrow.center", MathF.Abs(ac.X - (wrect.Position.X + 35f)) < 0.01f && offsY >= -0.01f && offsY <= 10.01f,
            $"center={ac} waterRect={wrect} bobY={offsY:0.##}");

        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        Check("tut.pick.water", scene.CursorTool == ZenTool.WateringCan, $"cursor={scene.CursorTool}");
        Check("tut.state.23", scene.TutorialState == ZenTutorialState.WaterPlant, $"state={scene.TutorialState}");
        Check("tut.advice.waterPlant", scene.AdviceKey == "ADVICE_ZEN_GARDEN_WATER_PLANT", $"advice={scene.AdviceKey}");
        Check("tut.advice.waterPlant.ticks1500", scene.ProbeAdviceTicksLeft == 1500, $"ticks={scene.ProbeAdviceTicksLeft}");
        await NextFrame(scene);
        scene.ProbeSetPointer(scene.ProbeViewPixel(0) + new Vector2(40, 40));
        scene.ProbePointerDown(scene.ProbeViewPixel(0) + new Vector2(40, 40));
        // The tool item is a live reanim; advance real frames until it completes (<= 6s).
        var waitStart = Time.GetTicksMsec();
        while (scene.TutorialState == ZenTutorialState.WaterPlant && Time.GetTicksMsec() - waitStart < 6000) await NextFrame(scene);
        Check("tut.state.24", scene.TutorialState == ZenTutorialState.KeepWatering, $"state={scene.TutorialState}");
        Check("tut.advice.keepWatering", scene.AdviceKey == "ADVICE_ZEN_GARDEN_KEEP_WATERING", $"advice={scene.AdviceKey}");
        Check("tut.advice.keepWatering.ticks", scene.ProbeAdviceTicksLeft > 0 && scene.ProbeAdviceTicksLeft <= 1500, $"ticks={scene.ProbeAdviceTicksLeft}");
        Check("tut.firstWater.timesFed", (scene.Profile?.ZenGarden?.Plants[0].TimesFed ?? -1) == 1,
            $"timesFed={scene.Profile?.ZenGarden?.Plants[0].TimesFed}");

        // Water both sprouts repeatedly (with >=24s between: tutorial span=9, need threshold=15s)
        // until both reach fertilizer need and ZenGardenUpdate flips KEEP_WATERING -> VISIT_STORE.
        scene.ProbeTryPickUpTool(ZenTool.WateringCan);
        var guard = 0;
        while (scene.TutorialState == ZenTutorialState.KeepWatering && guard++ < 20)
        {
            scene.ProbeAdvanceClock(30);
            scene.ProbeTick(2);
            for (var i = 0; i < 2; i++)
            {
                var vp = scene.ProbeViewPixel(i);
                scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vp.X) + 40, Mathf.RoundToInt(vp.Y) + 40, ZenTool.WateringCan);
            }
            scene.ProbeTick(2);
        }
        Check("tut.state.25", scene.TutorialState == ZenTutorialState.VisitStore, $"state={scene.TutorialState} loops={guard}");
        Check("tut.advice.visitStore", scene.AdviceKey == "ADVICE_ZEN_GARDEN_VISIT_STORE", $"advice={scene.AdviceKey}");
        Check("tut.advice.visitStore.ticks", scene.ProbeAdviceTicksLeft > 0 && scene.ProbeAdviceTicksLeft <= 1500, $"ticks={scene.ProbeAdviceTicksLeft}");
        Check("tut.store.enabled", scene.ProbeStoreButtonVisible && scene.ProbeStoreButtonUsable);
        Check("tut.freeDrain.done", true, $"plant0={scene.ProbeViewDescription(0)} plant1={scene.ProbeViewDescription(1)}");

        scene.ProbeOpenStore();
        await NextFrame(scene);
        await NextFrame(scene);
        var overlay = scene.StoreOverlay;
        Check("tut.store.open", overlay != null);
        if (overlay != null)
        {
            Check("tut.store.pageZEN1", overlay.Page >= 0, $"page={overlay.Page}");
            Check("tut.store.fert1005", ZenStoreIds.GetRaw(scene.Profile?.StorePurchases, ZenStoreIds.Fertilizer) == 1005,
                $"raw={ZenStoreIds.GetRaw(scene.Profile?.StorePurchases, ZenStoreIds.Fertilizer)}");
            Check("tut.store.back", overlay.OpenedFromZen);
            overlay.ForceCloseStore();
            await NextFrame(scene);
            await NextFrame(scene);
        }
        Check("tut.state.26", scene.TutorialState == ZenTutorialState.FertilizePlants, $"state={scene.TutorialState}");
        Check("tut.store.bgmRestored", AudioDirector.Instance?.CurrentMusic?.Track == "zen_garden", $"track={AudioDirector.Instance?.CurrentMusic?.Track}");
        Check("tut.advice.fertilize", scene.AdviceKey == "ADVICE_ZEN_GARDEN_FERTILIZE", $"advice={scene.AdviceKey}");
        Check("tut.advice.fertilize.ticks", scene.ProbeAdviceTicksLeft > 0 && scene.ProbeAdviceTicksLeft <= 1500, $"ticks={scene.ProbeAdviceTicksLeft}");

        // Each sprout needs its 3 waterings; the first plant reaching Fertilizer triggers
        // VISIT_STORE.  After the store both must still be handled (water any remaining need,
        // then fertilize) through the real feeding-tool completion path.
        for (var i = 0; i < 2; i++)
        {
            var guard2 = 0;
            while (guard2++ < 30)
            {
                var need = scene.ProbeViewNeed(i);
                var vp = scene.ProbeViewPixel(i);
                if (vp.X < 0 || need < 0) break;
                if (need == (int)PottedPlantNeed.Fertilizer)
                {
                    scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vp.X) + 40, Mathf.RoundToInt(vp.Y) + 40, ZenTool.Fertilizer);
                    break;
                }
                if (need == (int)PottedPlantNeed.Water)
                {
                    scene.ProbeAdvanceClock(30);
                    scene.ProbeTick(2);
                    vp = scene.ProbeViewPixel(i);
                    scene.ProbeApplyFeedingAt(Mathf.RoundToInt(vp.X) + 40, Mathf.RoundToInt(vp.Y) + 40, ZenTool.WateringCan);
                    scene.ProbeTick(2);
                    continue;
                }
                scene.ProbeAdvanceClock(30);
                scene.ProbeTick(2);
            }
        }
        Check("tut.state.27", scene.TutorialState == ZenTutorialState.Completed, $"state={scene.TutorialState}");
        Check("tut.advice.continue", scene.AdviceKey == "ADVICE_ZEN_GARDEN_CONTINUE_ADVENTURE", $"advice={scene.AdviceKey}");
        Check("tut.advice.continue.ticks500", scene.ProbeAdviceTicksLeft > 0 && scene.ProbeAdviceTicksLeft <= 500, $"ticks={scene.ProbeAdviceTicksLeft}");
        Check("tut.menu.enabled", scene.ProbeMenuButtonVisible);

        // RED-3a: SMALL (Plant.cpp:2835-2843) draws at world X offset +20 (or +60 when flipped).
        var smallOk = true; var smallDetail = "";
        for (var i = 0; i < scene.ProbeViewCount; i++)
        {
            var d = scene.ProbeViewPlantDelta(i);
            var ok = MathF.Abs(d.X - 20f) < 0.01f || MathF.Abs(d.X - 60f) < 0.01f;
            smallOk &= ok; smallDetail += $"[{i}:dx={d.X:0.#},dy={d.Y:0.#}]";
        }
        Check("tut.small.poseOffsetX20", smallOk && scene.ProbeViewCount >= 2, smallDetail);
        // RED-3c: MARIGOLD_WHITE..LIGHT_GREEN => Marigold_petals track colour from the 1051 palette.
        var colorOk = true; var colorDetail = "";
        for (var i = 0; i < scene.ProbeViewCount; i++)
        {
            var colored = scene.ProbeMarigoldPetalColored(i);
            colorOk &= colored; colorDetail += $"[{i}:{colored}]";
        }
        Check("tut.marigold.petalsColored", colorOk && scene.ProbeViewCount >= 2, colorDetail);

        // ---- non-tutorial store re-open: real POTTED_MARIGOLD_1 purchase through the
        // ---- StoreScreenOverlay ConfirmPurchase path -> same profile gains a marigold and
        // ---- closing the store rebuilds the Zen views (buy-refresh assertion).
        var countBeforeBuy = scene.Profile!.ZenGarden!.Plants.Count;
        var viewsBeforeBuy = scene.ProbeViewCount;
        // POTTED_MARIGOLD_* is a daySlot with comingSoon.requiresFinished: the real store only
        // sells it after the adventure is finished. Flip the fixture to finished so the real
        // ConfirmPurchase path can run (wallet 1000).
        scene.Profile!.AdventureFinished = true;
        UserProfileStore.Save(scene.Profile);
        scene.ProbeOpenStore();
        await NextFrame(scene);
        await NextFrame(scene);
        var overlay2 = scene.StoreOverlay;
        Check("buy.store.open", overlay2 != null);
        if (overlay2 != null)
        {
            var marigoldItem = overlay2.Catalog.Find("POTTED_MARIGOLD_1");
            Check("buy.item.found", marigoldItem != null);
            if (marigoldItem != null)
            {
                var confirm = typeof(StoreScreenOverlay).GetMethod("ConfirmPurchase", BindingFlags.Instance | BindingFlags.NonPublic);
                confirm?.Invoke(overlay2, new object[] { marigoldItem });
            }
            Check("buy.profile.added", scene.Profile!.ZenGarden!.Plants.Count == countBeforeBuy + 1,
                $"plants={scene.Profile!.ZenGarden!.Plants.Count} before={countBeforeBuy} wallet={scene.Profile.Coins}");
            Check("buy.beforeClose.viewNotYet", scene.ProbeViewCount == viewsBeforeBuy,
                $"views={scene.ProbeViewCount} before={viewsBeforeBuy}");
            overlay2.ForceCloseStore();
            await NextFrame(scene);
            await NextFrame(scene);
        }
        Check("buy.view.refreshAfterClose", scene.ProbeViewCount == viewsBeforeBuy + 1,
            $"views={scene.ProbeViewCount} before={viewsBeforeBuy}");
        var lastPlant = scene.Profile!.ZenGarden!.Plants[^1];
        Check("buy.last.seedMarigold", lastPlant.Seed == "MARIGOLD", $"seed={lastPlant.Seed} age={lastPlant.Age}");

        await NextFrame(scene);
        await ShotAndQuitAsync(scene, quit: false);
        GD.Print($"ZENPROBE TUTORIAL RESULT checks={_checks} failures={_failures}");
        if (!KeepOpen) scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }
    private async Task RunUiAuditAsync(ZenGardenScene scene)
    {
        var dir = ShotPath ?? "";
        if (string.IsNullOrWhiteSpace(dir))
        {
            GD.PrintErr("ZENPROBE UI needs --zen-shot=<output directory>");
            scene.GetTree().Quit(2);
            return;
        }
        if (!Path.IsPathRooted(dir)) dir = ProjectSettings.GlobalizePath(dir);
        Directory.CreateDirectory(dir);
        async Task WaitFrames(int n) { for (var i = 0; i < n; i++) await NextFrame(scene); }
        async Task Snap(string name)
        {
            await WaitFrames(1);
            var image = CaptureViewport(scene);
            var file = Path.Combine(dir, name + ".png");
            var err = image.SavePng(file);
            GD.Print($"ZENPROBE UISHOT {name} {image.GetWidth()}x{image.GetHeight()} err={err} path={file}");
        }

        await WaitFrames(3);
        var zh = scene.IsChinese;
        Check("ui.font.advice", scene.ProbeAdviceFontName == (zh ? "cn36" : "HouseofTerror28"),
            $"zh={zh} font={scene.ProbeAdviceFontName}");
        Check("ui.font.money", scene.ProbeMoneyFontName == "ContinuumBold14", scene.ProbeMoneyFontName);
        Check("ui.sell.static.rect", ZenGardenScene.SellDialogRect.IsEqualApprox(new Rect2(313, 233, 413, 254)), $"{ZenGardenScene.SellDialogRect}");
        Check("ui.sell.live.rect", scene.ProbeSellDialogRectLive.IsEqualApprox(new Rect2(313, 233, 413, 254)), $"{scene.ProbeSellDialogRectLive}");
        Check("ui.sell.live.yes", scene.ProbeSellYesRectLive.IsEqualApprox(new Rect2(344, 407, 163, 46)), $"{scene.ProbeSellYesRectLive}");
        Check("ui.sell.live.no", scene.ProbeSellNoRectLive.IsEqualApprox(new Rect2(520, 407, 163, 46)), $"{scene.ProbeSellNoRectLive}");
        await Snap("01_main_idle");

        // Board button hover/down states (fresh-window path assigns _pressedChrome on real
        // mouse-down; the probe sets the same state directly so it never changes scene).
        scene.ProbeSetPointer(new Vector2(700f, 18f));
        await WaitFrames(2);
        await Snap("02_menu_hover");
        scene.ProbeSetPressedChrome(0);
        await Snap("03_menu_down");
        scene.ProbeSetPressedChrome(-1);
        scene.ProbeSetPointer(new Vector2(735f, 50f));
        await WaitFrames(2);
        await Snap("04_store_hover");
        scene.ProbeSetPressedChrome(1);
        await Snap("05_store_down");
        scene.ProbeSetPressedChrome(-1);

        var wr = scene.ToolRect(ZenTool.WateringCan);
        scene.ProbeSetPointer(new Vector2(wr.GetCenter().X, 50f));
        await WaitFrames(2);
        Check("ui.tooltip.watering", scene.ProbeActiveTooltipText == (zh ? "浇水" : "water a plant"), scene.ProbeActiveTooltipText);
        await Snap("06_tooltip_watering");
        var pr = scene.ToolRect(ZenTool.Phonograph);
        scene.ProbeSetPointer(new Vector2(pr.GetCenter().X, 50f));
        await WaitFrames(2);
        Check("ui.tooltip.phonograph", scene.ProbeActiveTooltipText == (zh ? "放音乐" : "play music for a plant"), scene.ProbeActiveTooltipText);
        await Snap("07_tooltip_phonograph_wrap");
        scene.ProbeSetPointer(new Vector2(599f, 50f));
        await WaitFrames(2);
        Check("ui.tooltip.nextgarden", scene.ProbeActiveTooltipText == (zh ? "造访另一个花园" : "visit other garden"), scene.ProbeActiveTooltipText);
        await Snap("08_tooltip_nextgarden");

        // Original highlight = per-track additive (255,255,255,196), not a white frame.
        var plantIdle = scene.ProbeViewPixel(0);
        var plantCenter = plantIdle + new Vector2(40f, 40f);
        scene.ProbeSetPointer(plantCenter);
        scene.ProbeSetCursorTool(ZenTool.WateringCan);
        await WaitFrames(3);
        Check("ui.highlight.goldOn", scene.ProbeGoldWatering, "showcase fixture expected gold can");
        Check("ui.highlight.gold.range", scene.ProbeHighlightedCount == scene.ProbeGoldRangeCount(plantCenter),
            $"highlighted={scene.ProbeHighlightedCount} range={scene.ProbeGoldRangeCount(plantCenter)}");
        await Snap("09_highlight_gold_watering");
        scene.ProbeSetGoldWatering(false);
        await WaitFrames(3);
        Check("ui.highlight.normal.one", scene.ProbeHighlightedCount == 1, $"highlighted={scene.ProbeHighlightedCount}");
        await Snap("10_highlight_normal_watering");
        scene.ProbeSetGoldWatering(true);
        scene.ProbeCancelTool();
        await WaitFrames(1);

        // Actual Money Sign click -> ZEN_SELL modal + CrazyDave_1700 + coin bank.
        var emptyPointer = new Vector2(780f, 540f);
        scene.ProbeSetPointer(emptyPointer);
        await WaitFrames(1);
        scene.ProbeSetCursorTool(ZenTool.MoneySign);
        scene.ProbePointerDown(plantCenter);
        await WaitFrames(3);
        Check("ui.sell.open", scene.IsSellDialogOpen, $"open={scene.IsSellDialogOpen}");
        Check("ui.sell.coinbank.on", scene.ProbeCoinBankFade > 900, $"fade={scene.ProbeCoinBankFade}");
        await Snap("11_sell_dialog_idle");
        var yrect = scene.ProbeSellYesRectLive;
        var nrect = scene.ProbeSellNoRectLive;
        scene.ProbeSetPointer(yrect.GetCenter());
        await WaitFrames(2);
        await Snap("12_sell_yes_hover");
        scene.ProbeSetSellPressed(0);
        await Snap("13_sell_yes_down");
        scene.ProbeSetSellPressed(-1);
        scene.ProbePointerDown(nrect.GetCenter());
        await WaitFrames(2);
        Check("ui.sell.noCloses", !scene.IsSellDialogOpen, $"open={scene.IsSellDialogOpen}");
        Check("ui.sell.daveLeaves", scene.DaveMessageIndex < 0 && !scene.IsSellDialogOpen, $"dave={scene.DaveMessageIndex}");
        Check("ui.sell.coinbank.lingers", scene.ProbeCoinBankFade > 0, $"fade={scene.ProbeCoinBankFade}");
        await Snap("14_after_sell_cancel_coinbank");

        scene.ProbeShowAdvice("ADVICE_ZEN_GARDEN_PICK_UP_WATER", 1500);
        await WaitFrames(2);
        await Snap("15_advice_zen_garden_long");
        scene.ProbeShowAdvice("ADVICE_ZEN_GARDEN_CONTINUE_ADVENTURE", 1500);
        await WaitFrames(2);
        await Snap("16_advice_hint_tall_fast");
        scene.ProbeShowAdvice("ADVICE_STINKY_SLEEPING", 1500);
        await WaitFrames(2);
        await Snap("17_advice_hint_long");
        GD.Print($"ZENPROBE UI RESULT checks={_checks} failures={_failures}");
        scene.GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
