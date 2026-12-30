using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Credits;

/// <summary>
/// v1.0.16 1051 Lawn/Widget/CreditScreen.cpp port. Real Credits_Main/Main2/Main3 reanimation
/// music video (7 fps) followed by the static CREDITS_END card (DrawFinalCredits), the original
/// 100 Hz counters, PauseCredits dialog, REPLAY and MAIN MENU buttons.
/// The 1051 screen is NOT a scrolling text list (that is the later PvZ-Portable variant).
/// </summary>
public sealed partial class CreditScreenOverlay : Control
{
    public const int BoardWidth = 800;
    public const int BoardHeight = 600;
    public const double SecondsPerUpdate = 0.01;

    public const int PhaseMain1 = 0;
    public const int PhaseMain2 = 1;
    public const int PhaseMain3 = 2;
    public const int PhaseEnd = 3;
    public const int EndButtonRevealTick = 50;
    public const int EndFadeStartTick = 50;
    public const int EndFadeEndTick = 100;
    public const float MusicVolumeDb = 0f;

    public static readonly Rect2 ReplayButtonRect = new(10f, 530f, 125f, 65f);
    public static readonly Rect2 MainMenuButtonRect = new(298f, 554f, 209f, 46f);

    // CreditScreen.cpp 393-421: mWidth/mHeight are 800x600 (BOARD_WIDTH/BOARD_HEIGHT).
    public LevelAssets Assets = null!;
    public LevelLocalization Loc = null!;
    /// <summary>Set by LevelScene; removes this overlay then routes to the main menu.</summary>
    public Action? MainMenuRequested;

    // ---------------------------------------------------------------- observable state (probes)
    public CreditPhase Phase => (CreditPhase)_phase;
    public int PhaseIndex => _phase;
    public int PhaseTicks => _phaseTicks;
    public int PhaseCounter => _phaseCounter;
    public int TickCount => _tickCount;
    public int UpdateCount => _tickCount;
    public int StartTick { get; private set; } = -1;
    public bool Started => _started;
    public bool ButtonsVisible => _phase == PhaseEnd && _phaseCounter >= EndButtonRevealTick;
    public bool PauseDialogOpen => _pauseOpen;
    public bool ReplayHovered => _hoverReplay;
    public bool MainMenuHovered => _hoverMainMenu;
    public bool MainMenuWasRequested { get; private set; }
    public int ReplayCount { get; private set; }
    public int ResumeCount { get; private set; }
    public bool CreditsMusicStarted => _musicStarted;
    public string ActiveCreditMusicTrack => AudioDirector.Instance?.CurrentMusic?.Track ?? "";
    public string ActiveMainDefinition => _phaseDef?.Name ?? "";
    public float AnimTime => CurrentAnimTime();
    public float BrainX => _brainX;
    public float BrainY => _brainY;
    public bool BrainVisible => _brainDraw;
    public int SunflowerFrame => _sunflowerFrame;
    public float SortOrder => 0f;

    public int MainPhaseFrames => _phaseDef?.TimelineFrames ?? 0;
    public float MainPhaseFps => _phaseDef?.Fps ?? 0f;
    public IReadOnlyList<int> LoadedStageDefinitionCounts => _loadedDefinitionCounts;

    public Rect2 PauseResumeButtonRect => _pauseOpen ? _dialogResumeRect : default;
    public Rect2 PauseMainMenuButtonRect => _pauseOpen ? _dialogMainMenuRect : default;
    public string PauseHeader => _pauseHeader;
    public string PauseBody => _pauseBody;
    public string PauseResumeLabel => _pauseResumeLabel;
    public string PauseMainMenuLabel => _pauseMainMenuLabel;
    public int PauseDialogWidth => _dialogW;
    public int PauseDialogHeight => _dialogH;
    public Vector2 PauseDialogOrigin => _dialogOrigin;

    // ---------------------------------------------------------------- 1051 state
    private double _tickAccumulator;
    private int _tickCount;
    private int _phase;
    private int _phaseTicks;
    private int _phaseCounter;
    private bool _started;
    private bool _pauseOpen;
    private bool _mouseHasFocus;
    private bool _hoverReplay;
    private bool _hoverMainMenu;
    private bool _hoverResume;
    private bool _hoverPauseMain;
    private bool _pressedReplay;
    private bool _pressedMainMenu;
    private bool _pressedResume;
    private bool _pressedPauseMain;
    private bool _musicStarted;
    private bool _musicPausedByDialog;
    private float _lastAnimTime;
    private bool _brainDraw;
    private float _brainX;
    private float _brainY;
    private int _sunflowerFrame;
    private bool _blinkEnabled = true;
    private int _blinkCountdown = 700;
    private long _syncStartMsec;
    private long _pauseStartMsec;
    private float _originalMusicVolume = 0.55f;
    private bool _volumeAdjusted;
    private readonly List<int> _loadedDefinitionCounts = new();

    private readonly List<string> _missingCreditAssets = new();
    public IReadOnlyList<string> MissingCreditAssets => _missingCreditAssets;

    // child layers
    private Node2D _stageRoot = null!;
    private CreditScreenDrawLayer _postLayer = null!;
    private ParticleStateLayer? _phaseParticleLayer;
    private CreditScreenDrawLayer? _effectsLayer;
    private CreditScreenDrawLayer? _fogLayer;
    private CreditScreenDrawLayer? _brainLayer;

    // fonts/textures loaded in _Ready
    private readonly Dictionary<string, MenuFont?> _creditFonts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D?> _creditTextures = new(StringComparer.OrdinalIgnoreCase);
    private MenuFont? _fontTitle;
    private MenuFont? _fontBody;
    private MenuFont? _fontReplayLabel;
    private MenuFont? _fontStone;
    private MenuFont? _fontStoneHover;
    private MenuFont? _fontDialogHeader;
    private MenuFont? _fontDialogBody;
    private MenuFont? _fontDialogButton;
    private MenuFont? _fontDialogButtonHover;
    private Texture2D? _brainTexture;
    private Texture2D? _replayArt;
    private Texture2D? _buttonLeft, _buttonMid, _buttonRight, _buttonDownLeft, _buttonDownMid, _buttonDownRight;

    public override void _Ready()
    {
        Position = Vector2.Zero;
        Size = new Vector2(BoardWidth, BoardHeight);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.All;
        TextureFilter = TextureFilterEnum.Linear;
        ZIndex = 4000;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        LoadFontsAndArt();
        BuildLayers();
        // 1051 CreditScreen ctor: mOriginalMusicVolume = mApp->mMusicVolume; if < 0.1 set 0.85.
        _originalMusicVolume = MenuSettings.MusicVolume;
        if (_originalMusicVolume < 0.1f)
        {
            _volumeAdjusted = true;
            MenuAudio.SetMusicVolume(0.85f);
            GD.Print($"CREDITS music volume raised {_originalMusicVolume:F2} -> 0.85 (1051 ctor)");
        }
        _pauseHeader = T("CREDITS_PAUSE_HEADER", "CREDITS PAUSED");
        _pauseBody = T("CREDITS_PAUSE_BODY", "Click to resume the credits. \n\nYou can also view the credits later \nfrom the options on the main menu.");
        _pauseResumeLabel = T("CREDITS_RESUME_BUTTON", "Resume Credits");
        _pauseMainMenuLabel = T("MAIN_MENU_BUTTON", "MAIN MENU");
        GD.Print($"CREDITS overlay ready root={Assets.AssetRoot} chinese={Loc.IsChinese} fonts={_creditFonts.Count}");
    }

    private void LoadFontsAndArt()
    {
        // 1051 PreLoadCredits: the same FONT_HOUSEOFTERROR28/16 names. The generated
        // startup_slice pages are dark RGB with alpha, which MenuFont would tint black:
        // re-upload the alpha channel as white (same workaround as the award credits label).
        _fontTitle = LoadWhiteFont("HouseofTerror28");
        _fontBody = LoadWhiteFont("HouseofTerror16");
        _fontReplayLabel = LoadWhiteFont("HouseofTerror16");
        _fontStone = Assets.Font("DwarvenTodcraft18GreenInset") ?? Assets.Font("DwarvenTodcraft18");
        _fontStoneHover = Assets.Font("DwarvenTodcraft18BrightGreenInset") ?? _fontStone;
        _fontDialogHeader = Assets.Font("DwarvenTodcraft24") ?? _fontTitle;
        _fontDialogBody = Assets.Font("DwarvenTodcraft15") ?? _fontBody;
        _fontDialogButton = Assets.Font("DwarvenTodcraft18GreenInset") ?? _fontStone;
        _fontDialogButtonHover = Assets.Font("DwarvenTodcraft18BrightGreenInset") ?? _fontDialogButton;
        _creditFonts["BrianneTod32"] = Assets.Font("BrianneTod32");
        _creditFonts["BrianneTod32Black"] = Assets.Font("BrianneTod32Black");
        _creditFonts["BrianneTod16"] = Assets.Font("BrianneTod16");
        _brainTexture = Assets.Texture("Brain.png");
        _replayArt = Assets.Texture("Credits_PlayButton.png");
        _buttonLeft = Assets.Texture("button_left.png");
        _buttonMid = Assets.Texture("button_middle.png");
        _buttonRight = Assets.Texture("button_right.png");
        _buttonDownLeft = Assets.Texture("button_down_left.png");
        _buttonDownMid = Assets.Texture("button_down_middle.png");
        _buttonDownRight = Assets.Texture("button_down_right.png");
        _dialogTilesLoaded = LoadDialogTiles();
    }

    private MenuFont? LoadWhiteFont(string name)
    {
        var fnt = Path.Combine(Assets.AssetRoot, "fonts", name + ".fnt");
        if (!File.Exists(fnt)) return Assets.Font(name);
        try { return MenuFont.Load(fnt, Assets.Menu, c => new Color(1f, 1f, 1f, c.A)); }
        catch (Exception e) { GD.PushWarning($"CREDITS font {name} failed: {e.Message}"); return null; }
    }

    private void BuildLayers()
    {
        _stageRoot = new Node2D { Name = "CreditStage" };
        AddChild(_stageRoot);
        _postLayer = new CreditScreenDrawLayer { Name = "CreditPostLayer", Size = new Vector2(BoardWidth, BoardHeight), MouseFilter = MouseFilterEnum.Ignore, DrawAction = DrawPostLayer };
        AddChild(_postLayer);
    }

    private string T(string key, string fallback)
    {
        var value = Loc != null ? Loc.Text(key, fallback) : fallback;
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    public override void _Process(double delta)
    {
        if (_pauseOpen) return;
        if (!_started)
        {
            // First Update after the first Draw in 1051 starts the movie. Our first processed
            // frame is equivalent (the overlay is already visible in the canvas tree).
            Tick();
            return;
        }
        if (_phase == PhaseEnd)
        {
            // 1051 Update: mDontSync || CREDITS_END -> UpdateMovie() every Update (100 Hz).
            _tickAccumulator += delta;
            while (_tickAccumulator >= SecondsPerUpdate)
            {
                _tickAccumulator -= SecondsPerUpdate;
                Tick();
            }
            QueueAllLayersRedraw();
            return;
        }
        // 1051 CreditScreen::Update 1076-1110 wall-clock sync:
        //   aDurationSinceStart = mTimerSinceStart.GetDuration();
        //   aDurationReanimation = frames*animTime/animRate*1000 (+57142 MAIN2 / +112000 MAIN3);
        //   aUnsyncedFrames = (aDurationSinceStart - aDurationReanimation + 5) / 10;
        //   if (unsynced > 10000) JumpToFrame(nextPhase, 0); while (frames>0) UpdateMovie();
        var elapsed = (long)Time.GetTicksMsec() - _syncStartMsec;
        var duration = (long)(_phaseDef == null ? 0f :
            _phaseDef.TimelineFrames * CurrentAnimTime() / _phaseDef.Fps * 1000f) + PhaseTimeOffsetMs(_phase);
        var unsynced = elapsed - duration;
        var unsyncedFrames = (int)((unsynced + 5) / 10);
        if (unsynced > 10000)
        {
            JumpToNextPhaseForSync();
            return;
        }
        for (var i = 0; i < unsyncedFrames; i++)
        {
            _tickCount++;
            UpdateMovie();
            if (_phase == PhaseEnd) break;
        }
        QueueAllLayersRedraw();
    }

    private static long PhaseTimeOffsetMs(int phase) => phase == PhaseMain2 ? 57142L : phase == PhaseMain3 ? 112000L : 0L;

    /// <summary>1051 CreditScreen::JumpToFrame (0x438010) music offset table, verbatim:
    /// aMusicOffset = 12142*deltaFrame + per-subphase offset (or the literal base for frame 0);
    /// play offset = aMusicOffset - 900 in 85000 units/second (12142 per 7fps frame).</summary>
    private static float JumpToFrameMusicSeconds(int phase, float theFrame)
    {
        float aMusicOffset;
        if (phase == PhaseMain1)
        {
            aMusicOffset = theFrame * 12142.0f;
            if (theFrame >= 368.0f) aMusicOffset = 12142.0f * (theFrame - 368.0f) + 4634474.0f;
            else if (theFrame >= 340.0f) aMusicOffset = 12142.0f * (theFrame - 340.0f) + 4280738.0f;
            else if (theFrame >= 304.0f) aMusicOffset = 12142.0f * (theFrame - 304.0f) + 3825710.0f;
            else if (theFrame >= 272.0f) aMusicOffset = 12142.0f * (theFrame - 272.0f) + 3421764.0f;
            else if (theFrame >= 144.0f) aMusicOffset = 12142.0f * (theFrame - 144.0f) + 1805688.0f;
            else if (theFrame >= 128.0f) aMusicOffset = 12142.0f * (theFrame - 128.0f) + 1603662.0f;
        }
        else if (phase == PhaseMain2)
        {
            if (theFrame >= 320.0f) aMusicOffset = 12142.0f * (theFrame - 320.0f) + 9069118.0f;
            else if (theFrame >= 248.0f) aMusicOffset = 12142.0f * (theFrame - 248.0f) + 8159850.0f;
            else if (theFrame >= 188.0f) aMusicOffset = 12142.0f * (theFrame - 188.0f) + 7401454.0f;
            else if (theFrame >= 124.0f) aMusicOffset = 12142.0f * (theFrame - 124.0f) + 6593548.0f;
            else aMusicOffset = 12142.0f * theFrame + 5026370.0f;
        }
        else if (phase == PhaseMain3)
        {
            if (theFrame >= 240.0f) aMusicOffset = 12142.0f * (theFrame - 240.0f) + 12897822.0f;
            else if (theFrame >= 216.0f) aMusicOffset = 12142.0f * (theFrame - 216.0f) + 12594510.0f;
            else if (theFrame >= 124.0f) aMusicOffset = 12142.0f * (theFrame - 124.0f) + 11434414.0f;
            else aMusicOffset = 12142.0f * theFrame + 9864866.0f;
        }
        else // PhaseEnd
        {
            aMusicOffset = 14047138.0f;
        }
        return Math.Max(0f, (aMusicOffset - 900f) / 85000f);
    }

    /// <summary>1051 Update fallback: &gt;10s behind -> JumpToFrame((CreditsPhase)(phase+1), 0).</summary>
    private void JumpToNextPhaseForSync()
    {
        var next = Math.Min(_phase + 1, PhaseEnd);
        // 1051 JumpToFrame (CreditScreen.cpp 1458) calls EffectSystemFreeAll; only this sync
        // fallback clears effect systems (ordinary phase switches keep them, UpdateMovie).
        ClearCreditEffectStates();
        _tickAccumulator = 0d;
        if (next >= PhaseEnd)
        {
            EnterEnd();
        }
        else
        {
            EnterPhase(next);
        }
        var offset = next >= PhaseEnd ? 159142L : PhaseTimeOffsetMs(next);
        _syncStartMsec = (long)Time.GetTicksMsec() - offset;
        // 1051 JumpToFrame calls mMusic->PlayFromOffset(..., aMusicOffset-900, 1.0f); the table
        // values are in 85000 position units per second (12142 per 7fps frame = 0.14286s).
        var director = AudioDirector.Instance;
        if (director != null)
            director.PlayMusic("ZombiesOnYourLawn", 0.0, MusicVolumeDb, 0f, JumpToFrameMusicSeconds(next, 0f));
        GD.Print($"CREDITS sync jump >10s behind -> phase={_phase} tick={_tickCount} offsetMs={offset}");
    }

    private void Tick()
    {
        _tickCount++;
        if (!_started)
        {
            StartMovie();
            return;
        }
        if (_phase == PhaseEnd)
        {
            _phaseCounter++;
            _phaseTicks++;
            // v1.0.27: 1051 Update calls UpdateMovie() in CREDITS_END every Update, so the
            // global effect system keeps stepping in END (and Draw draws live particles above
            // the final credits). Our END particle layer sources _creditParticleStates.
            AdvanceCreditEffects();
            if (_phaseCounter == EndButtonRevealTick)
                GD.Print($"CREDITS END buttons visible tick={_tickCount} counter={_phaseCounter}");
            return;
        }
        UpdateMovie();
    }

    private void StartMovie()
    {
        _started = true;
        StartTick = _tickCount;
        _phase = PhaseMain1;
        _phaseTicks = 0;
        _phaseCounter = 0;
        _lastAnimTime = 0f;
        BeginPhase(PhaseMain1);
        StartCreditsMusic();
        _tickAccumulator = 0d;
        _syncStartMsec = (long)Time.GetTicksMsec();
        GD.Print($"CREDITS start tick={_tickCount} def={_phaseDef?.Name} frames={_phaseDef?.TimelineFrames} fps={_phaseDef?.Fps}");
    }

    private void StartCreditsMusic()
    {
        _musicStarted = true;
        var director = AudioDirector.Instance;
        if (director == null) return;
        director.StopMusic(0f);
        director.PlayMusicWithFadeIn("ZombiesOnYourLawn", 0.0, MusicVolumeDb, 0f, 0f, 0.0);
        GD.Print($"CREDITS music track=ZombiesOnYourLawn playing={director.IsMusicPlaying} volume={MusicVolumeDb}");
    }

    private void UpdateMovie()
    {
        UpdateCreditBlink();
        var before = _lastAnimTime;
        _creditsPoolCounter++; // 1051 UpdateMovie: mApp->mPoolEffect->PoolEffectUpdate()
        AdvanceStage((float)SecondsPerUpdate);
        UpdateCreditDoorClip();
        QueueAllLayersRedraw();

        // v1.0.27: 1051 UpdateMovie 1125-1143 updates the effect system BEFORE checking the
        // phase switch; the phase switch only dies the old credits reanim. Existing particle
        // systems therefore step once per tick here and keep their state across phases.
        AdvanceCreditEffects();

        var finished = StageFinished;
        if (_phase == PhaseMain1 && finished)
        {
            EnterPhase(PhaseMain2);
            before = 0f;
        }
        else if (_phase == PhaseMain2 && finished)
        {
            EnterPhase(PhaseMain3);
            before = 0f;
        }
        else if (_phase == PhaseMain3 && finished)
        {
            EnterEnd();
            return;
        }
        _phaseTicks++;
        UpdateBoardClip();

        var cur = CurrentAnimTime();
        _lastAnimTime = cur;
        UpdateTimedEvents(before, cur);
        UpdateBrainAndSunflowerTiming();
        ApplySunflowerImageOverride();
        UpdateUndeadShakyText();
        QueueAllLayersRedraw();
    }

    private float CurrentAnimTime()
    {
        if (_phaseDef == null || _mainClock == null) return 0f;
        if (_mainClock.CurrentAnimation == null || _phaseDef.TimelineFrames <= 0) return 0f;
        return Mathf.Clamp(_mainClock.Cursor / _phaseDef.TimelineFrames, 0f, 1f);
    }

    /// <summary>1051 CreditScreen::GetTiming (0x434C70).</summary>
    private void GetTiming(out CreditTiming? before, out CreditTiming? after, out float fraction)
    {
        before = null;
        after = null;
        fraction = 0f;
        if (_phaseDef == null || _phase >= PhaseEnd) return;
        var frameCount = _phaseDef.TimelineFrames * CurrentAnimTime() - 1f;
        frameCount += _phase == PhaseMain1 ? 2f : _phase == PhaseMain2 ? 400f : 785f;
        var timing = CreditTimings;
        if (frameCount < timing[0].Frame)
        {
            // 1051 GetTiming 522-527: before is null here. UpdateMovie 1337 requires BOTH
            // before and after; the head of every phase has no brain and no singing head.
            after = timing[0];
            fraction = frameCount / timing[0].Frame;
            return;
        }
        for (var i = 0; i < timing.Length - 1; i++)
        {
            var t1 = timing[i];
            var t2 = timing[i + 1];
            if (t2.Frame > frameCount)
            {
                before = t1; after = t2;
                fraction = (frameCount - t1.Frame) / (t2.Frame - t1.Frame);
                return;
            }
        }
        before = timing[timing.Length - 1];
        after = null;
        fraction = 0f;
    }

    private static float CurveQuad(float t) => t * t;
    private static float CurveInvQuad(float t) => 2f * t - t * t;
    private static float CurveS(float t) => 3f * t * t - 2f * t * t * t;
    private static float CurveBounce(float t) => 1f - MathF.Abs(2f * t - 1f);

    private static float CurveEvaluate(float time, float start, float end, int curve)
    {
        // curve ids: 0 constant, 1 linear, 2 ease in, 3 ease out, 4 ease in/out (double S),
        // 8 bounce, 9 bounce fast middle (quad(bounce)), 10 bounce slow middle
        float warped;
        switch (curve)
        {
            case 0: warped = 0f; break;
            case 1: warped = time; break;
            case 2: warped = CurveQuad(time); break;
            case 3: warped = CurveInvQuad(time); break;
            case 4: warped = CurveS(CurveS(time)); break;
            case 8: warped = CurveBounce(time); break;
            case 9: warped = CurveQuad(CurveBounce(time)); break;
            case 10: warped = CurveInvQuad(CurveBounce(time)); break;
            default: warped = time; break;
        }
        return (end - start) * warped + start;
    }

    private static float CurveEvaluateClamped(float time, float start, float end, int curve)
    {
        if (time <= 0f) return start;
        if (time >= 1f)
            return curve is 8 or 9 or 10 ? start : end;
        return CurveEvaluate(time, start, end, curve);
    }

    private static float AnimateCurveFloatTime(float timeStart, float timeEnd, float timeAge, float posStart, float posEnd, int curve)
    {
        var t = (timeAge - timeStart) / (timeEnd - timeStart);
        return CurveEvaluateClamped(t, posStart, posEnd, curve);
    }

    private static int AnimateCurve(int timeStart, int timeEnd, int timeAge, int posStart, int posEnd, int curve)
    {
        var t = (timeAge - timeStart) / (float)(timeEnd - timeStart);
        // v1.0.27 (B19): 1051 TodAnimateCurve uses FloatRoundToInt (TodCommon.h 135:
        // value>0 ? +0.5 : -0.5), i.e. round half away from zero. Mathf.RoundToInt is banker's
        // rounding: the END fade alpha was 178 instead of 179 at counter 65 and 76 instead of
        // 77 at counter 85 (each exactly x.5). Visible as a 1-LSB black-overlay difference.
        var v = CurveEvaluateClamped(t, posStart, posEnd, curve);
        return (int)(v > 0f ? v + 0.5f : v - 0.5f);
    }

    // 1051 CreditScreen::UpdateMovie lines 1330-1420: flying brain + singing sunflower.
    private void UpdateBrainAndSunflowerTiming()
    {
        GetTiming(out var before, out var after, out var fraction);
        var sunflowerFrame = 0;
        _brainDraw = false;
        if (_brainPosValid && _brainDraw) { /* keep flicker-free across calls */ }
        // 1051 UpdateMovie 1337: if (aBeforeTiming && aAfterTiming). The first table entry
        // (before == null) and the tail after the last entry (after == null) must draw neither
        // the brain nor any singing frame; the default 0 keeps the sunflower idle.
        if (before is { } tb && after is { } ta)
        {
            if (ta.Brain == CreditBrainType.FlyOn)
            {
                _brainX = AnimateCurveFloatTime(0f, 1f, fraction, -50f, ta.WordX - 15f, 4);
                _brainY = AnimateCurveFloatTime(0f, 1f, fraction, 505f, 485f, 9);
                _brainDraw = true;
            }
            else if (ta.Brain == CreditBrainType.FastOn)
            {
                _brainX = AnimateCurveFloatTime(0f, 1f, fraction, ta.WordX - 50f, ta.WordX - 15f, 4);
                _brainY = AnimateCurveFloatTime(0f, 1f, fraction, 485f, 505f, 4);
                _brainDraw = true;
            }
            else if (ta.Brain == CreditBrainType.FlyOff)
            {
                _brainX = AnimateCurveFloatTime(0f, 1f, fraction, tb.WordX - 15f, 850f, 4);
                _brainY = AnimateCurveFloatTime(0f, 1f, fraction, 505f, 485f, 9);
                _brainDraw = true;
            }
            else if (ta.Brain == CreditBrainType.FastOff)
            {
                _brainX = AnimateCurveFloatTime(0f, 1f, fraction, tb.WordX - 15f, tb.WordX + 25f, 4);
                _brainY = AnimateCurveFloatTime(0f, 1f, fraction, 505f, 485f, 4);
                _brainDraw = true;
            }
            else if (tb.Brain is CreditBrainType.FlyOn or CreditBrainType.FastOn or CreditBrainType.NextWord)
            {
                _brainX = AnimateCurveFloatTime(0f, 1f, fraction, tb.WordX - 15f, ta.WordX - 15f, 4);
                _brainY = AnimateCurveFloatTime(0f, 1f, fraction, 505f, 485f, 9);
                _brainDraw = true;
            }
            _brainPosValid = _brainDraw;

            var framesForWord = ta.Frame - tb.Frame;
            var framesTillEnd = (1f - fraction) * framesForWord;
            if (tb.Word != CreditWordType.OFF && framesForWord * fraction < 0.2f) sunflowerFrame = 1;
            else if (tb.Word != CreditWordType.OFF && framesTillEnd < 0.4f) sunflowerFrame = 1;
            else if (tb.Word == CreditWordType.AA) sunflowerFrame = 2;
            else if (tb.Word == CreditWordType.EE) sunflowerFrame = 3;
            else if (tb.Word == CreditWordType.AW) sunflowerFrame = 4;
            else if (tb.Word == CreditWordType.OH) sunflowerFrame = 5;
        }
        _sunflowerFrame = sunflowerFrame;
        if (_phase == PhaseEnd) _brainDraw = false;
    }

    private bool _brainPosValid;

    /// <summary>1051 UpdateMovie timed events; see CreditScreen.cpp 1154-1328.</summary>
    private void UpdateTimedEvents(float last, float cur)
    {
        bool Triggered(float t) => t >= last && t < cur;
        var frameFactor = 1f / Math.Max(1, (_phaseDef?.TimelineFrames ?? 1) - 1);
        if (_phase == PhaseMain1)
        {
            foreach (var f in new[] { 128f, 130f, 132f, 134f, 136f, 138f, 140f, 142f })
                if (Triggered(f * frameFactor)) SpawnCreditParticle("strobe", 400f, 300f);
            if (Triggered(136.5f * frameFactor)) SpawnCreditParticle("rayswipe", 400f, 300f);
            if (Triggered(330f * frameFactor)) PlayCreditsSfx("scream");
            if (Triggered(336f * frameFactor)) StopCreditsSfx("scream");
        }
        if (_phase is PhaseMain2 or PhaseMain3)
        {
            if (Triggered(120f * frameFactor)) SpawnCreditParticle("zombieheadwipe", 400f, 300f);
        }
        if (_phase == PhaseMain2)
        {
            foreach (var f in new[] { 111.5f, 115.5f, 119.5f, 121.5f, 123.5f, 125.5f, 127.5f, 131.5f, 135.5f, 139.5f, 143.5f,
                         147.5f, 151.5f, 155.5f, 159.5f, 163.5f, 167.5f, 171.5f, 175.5f, 179.5f, 183.5f, 187.5f, 191.5f,
                         195.5f, 199.5f, 203.5f, 207.5f, 211.5f, 215.5f, 219.5f, 223.5f, 227.5f, 231.5f, 235.5f, 239.5f,
                         243.5f })
                if (Triggered(f * frameFactor)) SpawnCreditParticle("strobe", 400f, 300f);
            if (Triggered(332.75f * frameFactor)) SpawnCreditParticle("melonsplash", 678f, 352f);
            if (Triggered(336f * frameFactor)) ClearCreditParticle("melonsplash");
            if (Triggered(342f * frameFactor)) SpawnCreditParticle("strobe", 400f, 300f);
            // 1051 UpdateMovie 1282-1303: aFogPosX = Background2.mTransX + 856; the spawn occurs
            // at that X and the SAME tick's SystemMove(bgX+856,230) also runs for the new system.
            var fogX = SampleTrackForClip(_mainClock!, "Background2").X + 856f;
            if (Triggered(188f * frameFactor)) SpawnCreditParticle("fog", fogX, 230f);
            if (_creditFogState != null)
            {
                if (Triggered(248f * frameFactor)) ClearCreditParticle("fog");
                else _creditFogState.Translate(fogX - _creditFogState.CenterX, 230f - _creditFogState.CenterY);
            }
        }
        if (_phase == PhaseMain3)
        {
            if (Triggered(65f * frameFactor)) PlayCreditsSfx("dolphin");
            foreach (var f in new[] { 111f, 115f, 119f, 121f, 123f, 219f, 223f, 227f, 231f, 235f, 239f, 243f, 247f })
                if (Triggered(f * frameFactor)) SpawnCreditParticle("strobe", 400f, 300f);
        }
    }

    private void PlayCreditsSfx(string kind)
    {
        // 1051 UpdateMovie 1173/1310: PlayFoley(FOLEY_SCREAM) / PlayFoley(FOLEY_DOLPHIN_APPEARS
        // = foley type 0x33). Go through the original Foley table (candidate roll, 10-update
        // suppression, Sfx bus, slot bookkeeping), not a direct PlaySfx stream.
        var director = AudioDirector.Instance;
        if (director == null) return;
        director.PlayCue(kind == "scream" ? "scream" : "zombie_appear_dolphin");
    }

    private void StopCreditsSfx(string cue) => AudioDirector.Instance?.StopSfx(cue);

    // ---------------------------------------------------------------- public input routes
    public void PauseCredits()
    {
        if (_pauseOpen) return;
        _pauseOpen = true;
        _pauseStartMsec = (long)Time.GetTicksMsec();
        LayoutPauseDialog();
        _hoverResume = _hoverPauseMain = false;
        _pressedResume = _pressedPauseMain = false;
        // v1.1.0: a mouse button may be held on REPLAY / MAIN MENU when the dialog opens.
        // Clear those pressed flags too; otherwise a later mouse release after keyboard
        // resume (ESC -> ESC) would fire the stale underlying button.
        _pressedReplay = _pressedMainMenu = false;
        _tickAccumulator = 0d;
        // 1051 PauseCredits 1656-1660: StopFoley(FOLEY_SCREAM) before pausing the music.
        StopCreditsSfx("scream");
        _musicPausedByDialog = true;
        // v1.0.29 (B36 / B): the 1051 PauseCredits freezes music for the whole modal dialog;
        // AudioDirector::SyncTreePause reads GetTree().Paused (false for the credits dialog)
        // and used to undo a bare PauseMusic(true) on the very next frame. The latch keeps the
        // song paused across frames and is cleared on resume / main menu / exit / replay.
        AudioDirector.Instance?.SetDialogMusicPause(true);
        AudioDirector.Instance?.PlaySfx("pause.ogg", -4f);
        GD.Print($"CREDITS pause tick={_tickCount} phase={_phase} header={_pauseHeader}");
        // The dialog is drawn on _postLayer. Without queuing it, keyboard pause (no mouse
        // motion) leaves the old frame on screen and the dialog seems not to open.
        QueueAllLayersRedraw();
    }

    private void ResumeCredits()
    {
        if (!_pauseOpen) return;
        _pauseOpen = false;
        _pressedResume = _pressedPauseMain = false;
        ResumeCount++;
        if (_musicPausedByDialog)
        {
            _musicPausedByDialog = false;
            AudioDirector.Instance?.SetDialogMusicPause(false);
        }
        // 1051 PauseCredits 1676: SetStartTime(aDurationOnPause). The movie clock must continue
        // from the pause point; without rewinding _syncStartMsec the whole pause duration is
        // treated as "unsynced" and fast-forwarded (or >10s skips a whole phase).
        if (_started && _phase != PhaseEnd && _pauseStartMsec > 0)
            _syncStartMsec += (long)Time.GetTicksMsec() - _pauseStartMsec;
        _pauseStartMsec = 0;
        _tickAccumulator = 0d;
        GD.Print($"CREDITS resume tick={_tickCount}");
        QueueAllLayersRedraw();
    }

    private void RequestMainMenu(string source)
    {
        if (MainMenuWasRequested) return;
        MainMenuWasRequested = true;
        _pauseOpen = false;
        if (_musicPausedByDialog)
        {
            _musicPausedByDialog = false;
            AudioDirector.Instance?.SetDialogMusicPause(false);
        }
        // Defensive: always release the music latch when leaving the credits screen.
        AudioDirector.Instance?.SetDialogMusicPause(false);
        GD.Print($"CREDITS main menu source={source} tick={_tickCount}");
        MainMenuRequested?.Invoke();
    }

    private void ReplayMovie()
    {
        ReplayCount++;
        GD.Print($"CREDITS replay tick={_tickCount} count={ReplayCount}");
        // 1051 ButtonDepress(REPLAY) = KillCreditScreen + ShowCreditScreen: a brand-new screen.
        // Reset every field that the constructor initialises on the new instance.
        _hoverReplay = _hoverMainMenu = false;
        _pressedReplay = _pressedMainMenu = false;
        _blinkCountdown = 700;
        _sunflowerFrame = 0;
        _brainX = 0f;
        _brainY = 0f;
        _pauseOpen = false;
        _musicPausedByDialog = false;
        AudioDirector.Instance?.SetDialogMusicPause(false);
        _musicStarted = false;
        _lastAnimTime = 0f;
        ClearStage();
        _phase = PhaseMain1;
        _phaseTicks = 0;
        _phaseCounter = 0;
        _phaseDef = null;
        _lastAnimTime = 0f;
        _brainDraw = false;
        _brainPosValid = false;
        _started = true; // do not re-run the first-Update start path of 1051; ctor+first tick happen now
        BeginPhase(PhaseMain1);
        StartCreditsMusic();
        _syncStartMsec = (long)Time.GetTicksMsec();
        ClearCreditEffectStates();
        _tickAccumulator = 0d;
        QueueRedraw();
    }

    // ---------------------------------------------------------------- input
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion motion)
        {
            _mouseHasFocus = true;
            UpdateHover(motion.Position);
            return;
        }
        if (@event is InputEventMouseButton button)
        {
            if (button.ButtonIndex != MouseButton.Left) return;
            if (button.Pressed) OnPress(button.Position);
            else OnRelease(button.Position);
            AcceptEvent();
            return;
        }
    }

    private void UpdateHover(Vector2 p)
    {
        var changed = false;
        if (_pauseOpen)
        {
            var hr = _dialogResumeRect.HasPoint(p); var hm = _dialogMainMenuRect.HasPoint(p);
            if (hr != _hoverResume || hm != _hoverPauseMain) changed = true;
            _hoverResume = hr; _hoverPauseMain = hm;
        }
        else
        {
            var hr = ButtonsVisible && ReplayButtonRect.HasPoint(p);
            var hm = ButtonsVisible && MainMenuButtonRect.HasPoint(p);
            if (hr != _hoverReplay || hm != _hoverMainMenu) changed = true;
            _hoverReplay = hr; _hoverMainMenu = hm;
        }
        if (changed) { _postLayer.QueueRedraw(); QueueRedraw(); }
    }

    private void OnPress(Vector2 p)
    {
        if (_pauseOpen)
        {
            if (_dialogResumeRect.HasPoint(p)) { _pressedResume = true; PlayUiClick("gravebutton.ogg"); }
            else if (_dialogMainMenuRect.HasPoint(p)) { _pressedPauseMain = true; PlayUiClick("gravebutton.ogg"); }
            _postLayer.QueueRedraw();
            return;
        }
        if (!ButtonsVisible) return;
        if (ReplayButtonRect.HasPoint(p)) { _pressedReplay = true; PlayUiClick("tap.ogg"); }
        else if (MainMenuButtonRect.HasPoint(p)) { _pressedMainMenu = true; PlayUiClick("gravebutton.ogg"); }
        _postLayer.QueueRedraw();
    }

    private void OnRelease(Vector2 p)
    {
        if (_pauseOpen)
        {
            if (_pressedResume && _dialogResumeRect.HasPoint(p)) { _pressedResume = false; ResumeCredits(); return; }
            if (_pressedPauseMain && _dialogMainMenuRect.HasPoint(p)) { _pressedPauseMain = false; RequestMainMenu("pause-dialog"); return; }
            _pressedResume = _pressedPauseMain = false;
            _postLayer.QueueRedraw();
            return;
        }
        if (_pressedReplay)
        {
            _pressedReplay = false;
            if (ButtonsVisible && ReplayButtonRect.HasPoint(p)) { ReplayMovie(); return; }
        }
        if (_pressedMainMenu)
        {
            _pressedMainMenu = false;
            if (ButtonsVisible && MainMenuButtonRect.HasPoint(p)) { RequestMainMenu("main-menu-button"); return; }
        }
        _postLayer.QueueRedraw();
    }

    private void PlayUiClick(string sfx)
    {
        // Same sample gains used across the port (AwardScreen tap -8 dB, stone/grave -6 dB).
        var db = sfx == "tap.ogg" ? -8f : sfx == "gravebutton.ogg" ? -6f : -4f;
        AudioDirector.Instance?.PlaySfx(sfx, db);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key) return;
        switch (ResolvePauseKey(_pauseOpen, key.Pressed, key.Echo, key.Keycode))
        {
            case PauseKeyAction.OpenPause:
                PauseCredits();
                AcceptEvent();
                break;
            case PauseKeyAction.ResumeCredits:
                ResumeCredits();
                AcceptEvent();
                break;
            case PauseKeyAction.RequestMainMenu:
                RequestMainMenu("pause-dialog-key:" + key.Keycode);
                AcceptEvent();
                break;
            case PauseKeyAction.Consume:
                AcceptEvent();
                break;
        }
    }

    public enum PauseKeyAction
    {
        None,
        OpenPause,
        ResumeCredits,
        RequestMainMenu,
        Consume,
    }

    /// <summary>v1.1.0: pure modal key rule shared by _UnhandledKeyInput and the selftest.
    /// 1051 LawnDialog::KeyDown maps ESC and N to NO (main menu), but the user explicitly
    /// required ESC in this port's pause dialog to cancel the dialog and resume playback;
    /// N keeps the original NO/main-menu path. While the dialog is open every key event
    /// (including key repeat/echo and releases) is consumed so nothing leaks to the screen
    /// underneath. Only a fresh non-echo press acts.</summary>
    public static PauseKeyAction ResolvePauseKey(bool pauseOpen, bool pressed, bool echo, Key keycode)
    {
        if (pauseOpen)
        {
            if (!pressed || echo) return PauseKeyAction.Consume;
            if (keycode is Key.Escape or Key.Space or Key.Enter or Key.KpEnter or Key.Y)
                return PauseKeyAction.ResumeCredits;
            if (keycode is Key.N)
                return PauseKeyAction.RequestMainMenu;
            return PauseKeyAction.Consume;
        }
        if (!pressed || echo) return PauseKeyAction.None;
        if (keycode is Key.Space or Key.Enter or Key.KpEnter or Key.Escape)
            return PauseKeyAction.OpenPause;
        return PauseKeyAction.None;
    }

    // ---------------------------------------------------------------- probe helpers
    /// <summary>Advance the real 100 Hz CreditScreen clock without waiting for wall time.</summary>
    public void AdvanceTicksForTest(int ticks)
    {
        for (var i = 0; i < ticks; i++) Tick();
        QueueAllLayersRedraw();
    }

    public void MousePressForTest(Vector2 p)
    {
        UpdateHover(p);
        OnPress(p);
    }

    public void MouseReleaseForTest(Vector2 p)
    {
        UpdateHover(p);
        OnRelease(p);
    }

    public void KeyForTest(Key key) =>
        _UnhandledKeyInput(new InputEventKey { Keycode = key, Pressed = true });

    public override void _ExitTree()
    {
        // v1.0.29 (B36): always release the dialog music latch when the overlay leaves the tree.
        AudioDirector.Instance?.SetDialogMusicPause(false);
        _musicPausedByDialog = false;
        if (_volumeAdjusted) { _volumeAdjusted = false; MenuAudio.SetMusicVolume(_originalMusicVolume); }
    }
}

/// <summary>Minimal draw callback layer used by the credits overlay (real CanvasItem _Draw).</summary>
public sealed partial class CreditScreenDrawLayer : Control
{
    public Action<CanvasItem>? DrawAction;
    public override void _Draw() => DrawAction?.Invoke(this);
}
