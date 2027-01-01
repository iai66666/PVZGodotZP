using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Original startup/title sequence aligned to the clean 1-1 reference video:
///   0.00-1.85 PopCap logo on black
///   -> titlescreen + PvZ logo drop/bounce + 314px loading bar
///   -> 5 sprout/zombie-head trigger effects -> LOADING... -> CLICK TO START!
///   (bar starts ~0.70s after title, loading completes ~2.55s after title).
///
/// All art is loaded from the strict startup_slice root (StartupAssets); a missing
/// asset shows an explicit error screen and logs instead of a procedural fallback.
/// </summary>
public partial class TitleScreen : Control
{
    private enum Phase
    {
        BootLogo,
        Title,
        Error,
    }

    private const int TickRate = 100;
    private const int BootLogoDurationTicks = 185;
    private const int BootLogoFadeTicks = 50;
    private const int TitleIntroTicks = 100;
    private const float BarWidth = 314f;
    private const float BarX = 239f;
    private static readonly float[] LoadTriggers = { 0.11f, 0.32f, 0.54f, 0.72f, 0.91f };

    private StartupAssets _assets = null!;
    private StartupLocalization? _localization;
    private string _language = StartupLanguage.English;
    private Texture2D? _titleBackground;
    private Texture2D? _titleLogo;
    private Texture2D? _popcapLogo;
    private Texture2D? _barDirt;
    private Texture2D? _barGrass;
    private Sprite2D? _sodRoll;
    private MenuFont? _fontTitle;
    private ReanimDefinition? _sproutDefinition;
    private ReanimDefinition? _zombieHeadDefinition;
    private AudioStream? _clickSound;
    private AudioStream? _titleTheme;

    private Phase _phase = Phase.BootLogo;
    private int _bootTicks = BootLogoDurationTicks;
    private int _titleTicks = TitleIntroTicks;
    private float _titleElapsed;
    private float _barDrawnWidth;
    private const float PreloadBudgetFrameFraction = 0.42f;
    private const double PreloadBudgetMinMs = 0.5;
    private const double PreloadBudgetMaxMs = 8.0;
    private StartupPreloader? _preloader;
    private bool _preloadFinished;
    private bool _preloadLogBuffering;
    private readonly List<string> _preloadLogLines = new();
    private ulong _preloadStartUsec;
    private ulong _preloadEndUsec;
    private ulong _lastFrameUsec;
    private float _maxPreloadFrameGapMs;
    private int _slowPreloadFrames;
    private float _barVelocity = 0.2f;
    private int _lastProgressBucket = -1;
    private bool _loadingComplete;
    private int _nextTrigger;
    private float _breathTime;
    private float _tickAccumulator;
    private bool _transitioning;
    private bool _captureReady;
    private float _autoClickSeconds;
    private float _sceneElapsed;
    private bool _autoClicked;
    private ulong _readyMsec;
    private readonly List<ReanimPlayer> _effects = new();

    /// <summary>v1.0.1: what the current title frame paints (probe/log observability): boot_black /
    /// error_black / original_800_black_fallback (original art centered, sides pure black) /
    /// pack_titlescreen_1066x600 (real wide art; sides are cropped on screens narrower than 16:9).</summary>
    public string BackgroundKind
    {
        get
        {
            if (_phase == Phase.BootLogo)
                return "boot_black";
            if (_phase == Phase.Error)
                return "error_black";
            return WidescreenArt.IsActive(this) && WidescreenArt.TitleBackground() != null
                ? WidescreenArt.TitleWideKind
                : "original_800_black_fallback";
        }
    }

    public override void _Ready()
    {
        MenuCapture.Parse();
        MenuCapture.PrepareWindow();
        StartupFrameCapture.Parse();
        StartupFrameCapture.PrepareWindow();
        StartupFrameCapture.Mark("boot");
        // r102: centered 800x600 root in 16:9 expand (or 4:3 keep when off) + side stage.
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        // r114: a windowed 16:9 session must actually open in a 16:9 client area.
        WidescreenLayout.ApplyStartupWindowSize();
        // r108: in real 16:9 the native 1066x600 title illustration is drawn by this root at
        // content x=-133..933, so the root must not clip at 800. At 4:3 (offset 0) the binder
        // still clips the original 800x600 title exactly as before.
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);
        WidescreenBackdrop.Begin(this);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;

        _readyMsec = Time.GetTicksMsec();
        ParseStartupArgs();
        // v1.1.7 first-run: the title never creates a save. With no local profile the title
        // uses the CLI/OS language and the original naming NewUserDialog appears over the
        // selector after Start (LawnApp.cpp 1245-1260 -> GameSelector.cpp 769-777). Explicit
        // --startup-new-profile/--startup-player-name automation hooks are consumed by the
        // selector (TitleScreen only needs a language for its own resources).
        var titleLanguageOverride = StartupLanguage.GetCommandLineOverride();
        var existingProfile = UserProfileStore.CurrentOrNull(titleLanguageOverride);
        _language = existingProfile?.Language ?? UserProfileStore.ResolveStartupLanguage(titleLanguageOverride);
        _assets = new StartupAssets();
        if (!_assets.Validate())
        {
            _phase = Phase.Error;
            GD.PrintErr("STARTUP title: startup_slice validation failed");
            foreach (var error in _assets.Errors)
                GD.PrintErr("STARTUP title asset: " + error);
            QueueRedraw();
            return;
        }

        _assets.LoadLocalization(_language);
        _localization = _assets.Localization;
        _titleBackground = _assets.Texture("title_background.jpg");
        _titleLogo = _localization?.TitleLogo() ?? _assets.Texture("title_logo.png");
        _popcapLogo = _assets.Texture("images/PopCap_Logo.jpg");
        _barDirt = _assets.Texture("images/LoadBar_dirt.png");
        _barGrass = _assets.Texture("images/LoadBar_grass.png");
        _fontTitle = _localization?.Font ?? _assets.Font("BrianneTod16");
        _sproutDefinition = _assets.Reanim("LoadBar_sprout");
        _zombieHeadDefinition = _assets.Reanim("LoadBar_Zombiehead");
        _clickSound = _assets.Sound("buttonclick.ogg");
        _titleTheme = _assets.Sound("menu_bgm.ogg");
        MenuAudio.Initialize(this, _assets.MenuLayer!);
        MenuSettings.ApplySavedFullScreen();

        var rollTexture = _assets.Texture("images/SodRollCap.png");
        if (rollTexture != null)
        {
            _sodRoll = new Sprite2D
            {
                Name = "SodRoll",
                Texture = rollTexture,
                ZIndex = 10,
                Visible = false,
            };
            AddChild(_sodRoll);
        }

        StartupTransition.Instance?.EnsureMenuMusic(_titleTheme);
        // R167: the title bar is driven by this real plan, not by a decorative timer. Build
        // the plan only after the title itself exists, then pump it in short cooperative
        // slices while the PopCap logo / title intro play. Nothing below blocks for loading.
        // v1.0.3: progress/slow-frame diagnostics used to call GD.Print from inside the
        // loading frame. Console I/O made those telemetry lines real frame stalls (and a
        // "slow frame" print could trigger the next slow-frame print). Buffer the complete
        // preload trace and flush it once when the load finishes; event timestamps are still
        // captured at the original moment.
        _preloadLogBuffering = true;
        _preloader = new StartupPreloader(_assets, message => LogEvent(message));
        _preloadStartUsec = Time.GetTicksUsec();
        _lastFrameUsec = _preloadStartUsec;
        _preloadLogLines.Add($"STARTUP title ready preloadTotal={_preloader.Total} captureReady={_captureReady} warnings={_assets.Warnings.Count}");
        foreach (var warning in _assets.Warnings)
            GD.Print("STARTUP title warning: " + warning);

        MenuCapture.Schedule(this);
    }

    private void ParseStartupArgs()
    {
        var arguments = OS.GetCmdlineUserArgs();
        foreach (var raw in arguments)
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : "true";
            switch (key)
            {
                case "startup-ready":
                    _captureReady = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "startup-phase":
                    if (value.Equals("title", StringComparison.OrdinalIgnoreCase))
                    {
                        _phase = Phase.Title;
                        _titleTicks = TitleIntroTicks;
                        _titleElapsed = 0f;
                    }
                    else if (value.Equals("ready", StringComparison.OrdinalIgnoreCase))
                    {
                        _captureReady = true;
                    }
                    break;
                case "startup-auto-click":
                    if (float.TryParse(value, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out var autoClick))
                        _autoClickSeconds = Mathf.Clamp(autoClick, 0f, 120f);
                    break;
            }
        }
    }

    private void ApplyCaptureReady()
    {
        // Test-only --startup-ready/--startup-phase=ready requests the final title pose AFTER
        // the real preload and bar have honestly completed. It never marks loading complete.
        if (!_loadingComplete)
            return;
        _titleTicks = 0;
        _titleElapsed = 10f;
        if (_sodRoll != null)
            _sodRoll.Visible = false;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_phase == Phase.Error)
            return;
        // R167: real frame-gap telemetry while the cooperative preloader is running. The gap
        // between successive _Process starts includes the previous frame's slice and drawing.
        var frameNowUsec = Time.GetTicksUsec();
        if (_preloader != null && !_preloadFinished && _lastFrameUsec > 0 && frameNowUsec > _lastFrameUsec)
        {
            var gapMs = (float)((frameNowUsec - _lastFrameUsec) / 1000.0);
            if (gapMs > _maxPreloadFrameGapMs)
                _maxPreloadFrameGapMs = gapMs;
            if (gapMs > 25f)
            {
                _slowPreloadFrames++;
                if (_slowPreloadFrames <= 12)
                    LogEvent($"preload_frame_slow ms={gapMs:F1} loaded={_preloader.Completed}/{_preloader.Total}");
            }
        }
        _lastFrameUsec = frameNowUsec;
        StartupFrameCapture.Tick(this, delta);
        _sceneElapsed += (float)delta;
        if (_autoClickSeconds > 0f && !_autoClicked && _loadingComplete && !_transitioning &&
            _sceneElapsed >= _autoClickSeconds)
        {
            _autoClicked = true;
            LogEvent($"auto_click at={_sceneElapsed:F2}s");
            StartToMenu();
        }
        _breathTime += (float)delta;
        // Real loading starts immediately: it runs behind the PopCap logo and the title rise.
        if (_preloader != null && !_preloader.IsComplete)
            PumpPreloader((float)delta * 1000f);
        if (_preloader != null && !_preloadFinished && _preloader.IsComplete)
            FinishPreload();
        _tickAccumulator += (float)delta * TickRate;
        var ticks = 0;
        while (_tickAccumulator >= 1f && ticks < 20)
        {
            _tickAccumulator -= 1f;
            Tick();
            ticks++;
        }
        QueueRedraw();
    }

    private void PumpPreloader(float frameMs)
    {
        if (_preloader == null)
            return;
        // v1.0.3: pure decoding now happens on workers, so main-thread work is only upload /
        // attach / cache publication. Give those commits a larger share of the frame than the
        // old synchronous slices while keeping a cap for slow frames (60 fps -> ~7 ms).
        var budgetMs = Mathf.Clamp(frameMs * PreloadBudgetFrameFraction,
            (float)PreloadBudgetMinMs, (float)PreloadBudgetMaxMs);
        _preloader.Pump(budgetMs);
        var bucket = Mathf.FloorToInt(_preloader.Progress * 10f);
        if (bucket > _lastProgressBucket)
        {
            _lastProgressBucket = bucket;
            LogEvent($"preload_progress loaded={_preloader.Completed} total={_preloader.Total} " +
                     $"percent={_preloader.Progress * 100f:F1} cpu_ms={_preloader.TotalCpuMs:F1} bar_px={_barDrawnWidth:F1}");
        }
    }

    private void FinishPreload()
    {
        if (_preloader == null)
            return;
        _preloadFinished = true;
        _preloadEndUsec = Time.GetTicksUsec();
        var p = _preloader;
        var wallMs = (_preloadEndUsec - _preloadStartUsec) / 1000.0;
        LogEvent($"preload_done wall_ms={wallMs:F1} loaded={p.Loaded} failed={p.Failed} total={p.Total} " +
                 $"slices={p.PumpCount} cpu_ms={p.TotalCpuMs:F1} pump_ms={p.TotalPumpMs:F1} " +
                 $"max_item_ms={p.MaxItemMs:F1} max_pump_ms={p.MaxPumpMs:F1} " +
                 $"max_frame_gap_ms={_maxPreloadFrameGapMs:F1} slow_frames={_slowPreloadFrames} " +
                 $"cache_raw={AssetCache.RawTextureCount} cache_reanim={AssetCache.ReanimTextureCount} " +
                 $"cache_fonts={AssetCache.FontCount} cache_audio={AssetCache.AudioCount}");
        LogEvent("preload_summary " + p.KindSummary);
        _preloadLogBuffering = false;
        FlushPreloadLogs();
    }

    private void Tick()
    {
        if (_phase == Phase.BootLogo)
        {
            if (_bootTicks > 0)
                _bootTicks--;
            if (_bootTicks == 0)
            {
                _phase = Phase.Title;
                _titleTicks = TitleIntroTicks;
                _titleElapsed = 0f;
                StartupFrameCapture.Mark("title");
                LogEvent("boot_logo_done");
            }
            return;
        }

        if (_phase != Phase.Title)
            return;

        _titleElapsed += 1f / TickRate;
        if (_titleTicks > 0)
        {
            _titleTicks--;
            if (_titleTicks == 0)
            {
                _barVelocity = 0.2f;
                LogEvent("title_intro_done; bar in place");
            }
            // Original TitleScreen::Update returns while the button/bar animation counter is
            // still non-zero. Loading continues in the background, but the bar and its sprouts
            // only start once the grass strip is actually in its final place.
            return;
        }
        if (_loadingComplete)
            return;
        UpdateLoadingBarTick();
    }

    private void UpdateLoadingBarTick()
    {
        if (_preloader == null)
            return;
        var progress = Mathf.Clamp(_preloader.Progress, 0f, 1f);
        var loadDone = _preloader.IsComplete;
        // TitleScreen.cpp: the loading bar target is CURVE_EASE_IN of the real loading
        // fraction. While loading is still running the strip is capped at 99% as in source.
        var target = BarWidth * progress * progress;
        if (!loadDone)
            target = Mathf.Min(target, BarWidth * 0.99f);
        else
            target = BarWidth;

        var previousWidth = _barDrawnWidth;
        // Original velocity integration (TitleScreen.cpp:341-385): ease the drawn strip toward
        // the real target, with the original 0.2..0.01 minimum and 2 px/tick maximum.
        var diff = target - _barDrawnWidth;
        var acceleration = Mathf.Lerp(0.0001f, 0.00001f, progress);
        if (loadDone)
            acceleration = 0.0001f;
        _barVelocity += diff * Mathf.Abs(diff) * acceleration;
        var minVelocity = Mathf.Lerp(0.2f, 0.01f, progress);
        _barVelocity = Mathf.Clamp(_barVelocity, minVelocity, 2f);
        _barDrawnWidth += _barVelocity;
        if (!loadDone)
        {
            // Do not let the smoothed strip claim more than the measured loaded fraction.
            if (_barDrawnWidth > target)
                _barDrawnWidth = target;
            if (_barDrawnWidth > BarWidth * 0.99f)
                _barDrawnWidth = BarWidth * 0.99f;
        }
        else if (_barDrawnWidth >= BarWidth)
        {
            _barDrawnWidth = BarWidth;
        }

        // Source trigger rule: a sprout only appears when the DRAWN grass strip crosses its
        // 11/32/54/72/91% threshold. Never use the raw loading counter here, otherwise a sprout
        // can play on bare dirt while the smoothed grass still lags behind.
        for (var i = _nextTrigger; i < LoadTriggers.Length; i++)
        {
            var triggerX = LoadTriggers[i] * BarWidth;
            if (_barDrawnWidth < triggerX)
                break;
            SpawnLoadEffect(i);
            _nextTrigger = i + 1;
            LogEvent($"loadbar_trigger index={i} threshold_px={triggerX:F2} grass_prev_px={previousWidth:F2} " +
                     $"grass_px={_barDrawnWidth:F2} loaded={_preloader.Completed}/{_preloader.Total}");
        }

        if (loadDone && _barDrawnWidth >= BarWidth - 0.001f)
            CompleteTitleLoading();
    }

    private void CompleteTitleLoading()
    {
        _loadingComplete = true;
        _barDrawnWidth = BarWidth;
        _barVelocity = 0f;
        if (_sodRoll != null)
            _sodRoll.Visible = false;
        StartupFrameCapture.Mark("ready");
        var p = _preloader;
        var preloadMs = _preloadEndUsec > _preloadStartUsec
            ? (_preloadEndUsec - _preloadStartUsec) / 1000.0
            : 0.0;
        LogEvent($"loading_complete loaded={p?.Loaded ?? 0} total={p?.Total ?? 0} failed={p?.Failed ?? 0} " +
                 $"preload_ms={preloadMs:F1} max_frame_gap_ms={_maxPreloadFrameGapMs:F1} absolute={_titleElapsed:F2}s");
        if (_captureReady)
            ApplyCaptureReady();
    }

    private void SpawnLoadEffect(int index)
    {
        var isZombie = index == 4;
        var definition = isZombie ? _zombieHeadDefinition : _sproutDefinition;
        if (definition == null || definition.Animations.Count == 0)
            return;
        var animation = definition.FindAnimation(isZombie ? "anim_zombie" : "anim_sprout")
                        ?? definition.Animations[0];
        var x = LoadTriggers[index] * BarWidth + 225f;
        var y = 511f;
        var player = new ReanimPlayer
        {
            Name = (isZombie ? "LoadZombieHead" : "LoadSprout") + index,
            ZIndex = 20,
        };
        AddChild(player);
        player.Configure(definition, animation.Name, loop: false, speed: 18f / Mathf.Max(1f, definition.Fps));
        if (index == 1 || index == 3)
            player.Scale = new Vector2(-1f, 1f);
        if (index == 2)
        {
            y -= 5f;
            player.Scale = new Vector2(1.1f, 1.3f);
        }
        if (index == 4)
            x -= 20f;
        player.Position = new Vector2(x, y);
        _effects.Add(player);
        PlaySound(isZombie ? "loadingbar_zombie.ogg" : "loadingbar_flower.ogg");
        if (isZombie)
            PlaySound("loadingbar_flower.ogg");
    }

    private void PlaySound(string fileName)
    {
        var stream = _assets.Sound(fileName);
        if (stream == null)
            return;
        if (AudioDirector.Instance != null)
        {
            AudioDirector.Instance.PlaySfx(stream);
            return;
        }
        var player = new AudioStreamPlayer { Stream = stream, Bus = new StringName("Sfx") };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(0f, 0f, 800f, 600f), Colors.Black);
        if (_phase == Phase.Error)
        {
            DrawErrorScreen();
            return;
        }

        if (_phase == Phase.BootLogo)
        {
            if (_popcapLogo != null)
            {
                var alpha = BootLogoAlpha();
                DrawTextureRect(_popcapLogo, new Rect2((800f - 300f) * 0.5f, (600f - 300f) * 0.5f, 300f, 300f),
                    false, new Color(1f, 1f, 1f, alpha));
            }
            return;
        }

        // r108: 16:9 + original wide title illustration: draw the single dedicated 1066x600
        // bitmap at the content-root left (-133 at a raw 1280x720 window) so it covers the whole
        // visible span. Logo / loading bar / sod effects / label below stay at their original
        // 800x600 content coordinates in this centered root -> screen centre stays centre.
        // v1.0.1: OFF / 16:9-art not usable -> original 800x600 illustration centered; the
        // solid-black WidescreenBackdrop shows through on every uncovered pixel (no blur).
        var wideTitle = WidescreenArt.IsActive(this) ? WidescreenArt.TitleBackground() : null;
        if (wideTitle != null)
        {
            var origin = WidescreenArt.Origin1066(this);
            DrawTextureRect(wideTitle, new Rect2(origin.X, origin.Y, WidescreenArt.WideWidth, WidescreenArt.WideHeight), false);
        }
        else if (_titleBackground != null)
        {
            DrawTextureRect(_titleBackground, new Rect2(0f, 0f, 800f, 600f), false);
        }

        var logoY = TitleLogoY();
        if (_titleLogo != null)
            DrawTextureRect(_titleLogo, new Rect2(50f, logoY, 700f, 116f), false);

        var buttonY = StartButtonY();
        var grassY = buttonY - 17f;
        if (_barDirt != null)
            DrawTextureRect(_barDirt, new Rect2(BarX, grassY + 18f, 321f, 53f), false);
        if (_barGrass != null)
        {
            if (_barDrawnWidth >= BarWidth)
            {
                DrawTextureRect(_barGrass, new Rect2(BarX, grassY, BarWidth, 33f), false);
            }
            else if (_barDrawnWidth > 0.5f)
            {
                DrawTextureRectRegion(_barGrass, new Rect2(BarX, grassY, _barDrawnWidth, 33f),
                    new Rect2(0f, 0f, _barDrawnWidth, 33f), Colors.White);
            }
        }

        UpdateSodRoll(grassY);

        if (_fontTitle != null)
        {
            var label = _loadingComplete
                ? (_localization?.Get("TITLE_CLICK_START") ?? "CLICK TO START!")
                : (_localization?.Get("TITLE_LOADING") ?? "LOADING...");
            var color = _loadingComplete
                ? (IsStartHovered(buttonY) ? new Color(250f / 255f, 90f / 255f, 15f / 255f) : new Color(218f / 255f, 184f / 255f, 33f / 255f))
                : new Color(218f / 255f, 184f / 255f, 33f / 255f);
            if (_loadingComplete && !MenuCapture.Requested)
                color.A = 0.75f + 0.25f * (0.5f + 0.5f * Mathf.Sin(_breathTime * Mathf.Pi));
            // v1.1.8: 1051 TitleScreen.cpp:277 uses FONT_BRIANNETOD16. CN_V2's gdi42 face advances
            // CJK 18px with 16px ink height; cn19 advances 21px -> scale 18/21. Reference 00_title:
            // "点击开始" gold ink x359..428 (70px), y552..567 (16px), centre y 559.5; the port's
            // buttonY+27 is 561, so the CN label centre sits 1px higher (560).
            var titleScale = _localization?.IsChinese == true ? 18f / 21f : 1f;
            _fontTitle.DrawCenteredWithOutline(this, label, new Vector2(BarX + BarWidth * 0.5f, buttonY + (titleScale < 1f ? 26f : 27f)),
                titleScale, color, Colors.Black, 1);
        }
    }

    private float BootLogoAlpha()
    {
        if (_bootTicks < BootLogoDurationTicks - BootLogoFadeTicks)
            return Mathf.Clamp((float)_bootTicks / BootLogoFadeTicks, 0f, 1f);
        return Mathf.Clamp((float)(BootLogoDurationTicks - _bootTicks) / BootLogoFadeTicks, 0f, 1f);
    }

    private float TitleLogoY()
    {
        if (_titleTicks > 60)
            return AnimateCurve(100f, 60f, _titleTicks, -150f, 10f, CurveType.EaseIn);
        if (_titleTicks > 50)
            return AnimateCurve(60f, 50f, _titleTicks, 10f, 15f, CurveType.Bounce);
        return 15f;
    }

    private float StartButtonY()
    {
        if (_titleTicks > 10)
            return AnimateCurve(60f, 10f, _titleTicks, 650f, 534f, CurveType.EaseIn);
        if (_titleTicks > 0)
            return AnimateCurve(10f, 0f, _titleTicks, 534f, 529f, CurveType.Bounce);
        return 529f;
    }

    private float AnimateCurve(float start, float end, float value, float from, float to, CurveType type)
    {
        if (Mathf.IsEqualApprox(start, end))
            return value <= end ? to : from;
        var t = Mathf.Clamp((value - start) / (end - start), 0f, 1f);
        t = type switch
        {
            CurveType.EaseIn => t * t,
            CurveType.Bounce => 1f - (1f - t) * (1f - t),
            _ => t,
        };
        return Mathf.Lerp(from, to, t);
    }

    private void UpdateSodRoll(float grassY)
    {
        if (_sodRoll == null)
            return;
        if (_barDrawnWidth >= BarWidth || _barDrawnWidth <= 0.5f)
        {
            _sodRoll.Visible = false;
            return;
        }
        var rollLen = _barDrawnWidth * 0.94f;
        // Positive Z rotation is clockwise on screen (Godot 2D is y-down): the cap
        // must roll clockwise as the sod unrolls left to right.
        var rotation = rollLen / 180f * Mathf.Pi * 2f;
        var scale = Mathf.Lerp(1f, 0.5f, _barDrawnWidth / BarWidth);
        _sodRoll.Visible = true;
        _sodRoll.Position = new Vector2(BarX + 11f + rollLen, grassY - 3f - 35f * scale + 35f);
        _sodRoll.Rotation = rotation;
        _sodRoll.Scale = new Vector2(scale, scale);
    }

    private bool IsStartHovered(float buttonY)
    {
        var mouse = GetLocalMousePosition();
        return new Rect2(BarX, buttonY, BarWidth, 50f).HasPoint(mouse);
    }

    private void DrawErrorScreen()
    {
        var font = GetThemeDefaultFont();
        DrawString(font, new Vector2(24f, 36f), "startup_slice validation failed", HorizontalAlignment.Left, -1, 18, Colors.White);
        var y = 64f;
        foreach (var error in _assets.Errors)
        {
            DrawString(font, new Vector2(24f, y), error, HorizontalAlignment.Left, 760f, 12, new Color(1f, 0.55f, 0.55f));
            y += 18f;
            if (y > 580f)
                break;
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_phase != Phase.Title || !_loadingComplete || _transitioning)
            return;
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left && mouse.Pressed)
        {
            StartToMenu();
            AcceptEvent();
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (key.Keycode == Key.Escape && _phase == Phase.Error)
        {
            GetTree().Quit(1);
            return;
        }
        if (_phase == Phase.Title && _loadingComplete && !_transitioning &&
            (key.Keycode == Key.Enter || key.Keycode == Key.Space))
            StartToMenu();
    }

    private void StartToMenu()
    {
        _transitioning = true;
        if (AudioDirector.Instance != null)
            AudioDirector.Instance.PlayUiClick();
        else
            PlaySound("buttonclick.ogg");
        StartupFrameCapture.Mark("click");
        LogEvent("title_click_start_menu");
        GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }

    private void LogEvent(string message)
    {
        var line = $"STARTUP time_ms={Time.GetTicksMsec() - _readyMsec} event={message}";
        if (_preloadLogBuffering)
        {
            _preloadLogLines.Add(line);
            return;
        }
        GD.Print(line);
    }

    private void FlushPreloadLogs()
    {
        if (_preloadLogLines.Count == 0)
            return;
        var lines = string.Join("\n", _preloadLogLines);
        _preloadLogLines.Clear();
        GD.Print(lines);
    }

    private enum CurveType
    {
        Linear,
        EaseIn,
        Bounce,
    }
}
