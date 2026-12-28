using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Dynamic 1-0 intro, driven by the asset-pipeline intro_board.json /
/// intro_cutscene.json. The 43.2-49.6 segment is the original CutScene::DrawIntro
/// board (background3 pool + plants/zombies + scaled PvZ logo + pan + flash),
/// not a static collage image. Then the measured 51.7-60.5 level-intro house/lawn
/// (background1unsodded + SodRoll + PLAYERS_HOUSE + street zombies) runs.
/// </summary>
public partial class StartupIntroOverlay : Control
{
    private const float HouseStart = 14.1f;
    private const float HouseEnd = 22.9f;
    private const float SodStart = 20.1f;
    private const float SodEnd = 22.1f;
    private const float SodRowX = 19f;
    private const float SodRowY = 265f;
    private const float SodRowWidth = 771f;
    private const float SodRowHeight = 127f;


    private StartupAssets _assets = null!;
    private IntroBoardData? _board;
    private IntroCutsceneData? _cutscene;
    private StartupStrings? _strings;
    private StartupLocalization? _localization;
    private string _playerName = "Player";
    private Texture2D? _boardBackground;
    private Texture2D? _poolWater;
    private Texture2D? _streetBackground;
    private Texture2D? _sodRow;
    private Texture2D? _logoTexture;
    private MenuFont? _presentsFont;
    private MenuFont? _houseFont;
    private ReanimDefinition? _sodDefinition;
    private ReanimPlayer? _sodRoll;
    private Sprite2D? _logo;
    private ColorRect? _logoDarken;
    private ColorRect? _flash;
    private ColorRect? _fade;
    private AudioStream? _hugeWave;
    private AudioStream? _siren;
    private AudioStream? _wateryGraves;
    private AudioStream? _chooseYourSeeds;
    private AudioStream? _sodFoley;
    private AudioStreamPlayer? _sodPlayer;
    private readonly List<ReanimPlayer> _streetZombies = new();
    private readonly List<Vector2> _streetZombieBasePositions = new();
    private bool _streetMusicStarted;
    private bool _musicFaded;
    private bool _sodSoundStarted;
    private bool _chooseLoopOnly;
    private float _elapsed;
    private bool _started;
    private bool _done;
    private bool _flashPlayed;
    private bool _sirenPlayed;
    private bool _streetActorsVisible;

    public Action? Completed { get; set; }

    public void Initialize(StartupAssets assets, string playerName)
    {
        _assets = assets;
        _strings = assets.Strings;
        _localization = assets.Localization;
        _playerName = playerName;
        _board = assets.IntroBoard;
        _cutscene = assets.IntroCutscene;
        if (_cutscene != null)
            RemapToReferenceTimeline(_cutscene);
        _boardBackground = _board != null ? assets.Texture(_board.Background) : null;
        // Original pak has a 720x159 pool.jpg. The current startup_slice omits it; if
        // present, draw it over background3's white pool placeholder. Never fake water.
        if (assets.HasFile("images/pool.jpg"))
            _poolWater = assets.Texture("images/pool.jpg");
        _streetBackground = assets.Texture("images/background1unsodded.jpg");
        _sodRow = assets.Texture("images/sod1row_masked.png");
        _logoTexture = assets.Localization?.TitleLogo() ?? assets.Texture("title_logo.png");
        if (_cutscene != null)
            _presentsFont = _localization?.BigFont ?? _localization?.Font ?? assets.Font(_cutscene.PresentsFont);
        _houseFont = _localization?.HintFont ?? _localization?.BigFont ?? _localization?.Font ?? assets.Font("HouseofTerror28");
        _sodDefinition = assets.Reanim("SodRoll");
        _hugeWave = assets.Sound("hugewave.ogg");
        _siren = assets.Sound("siren.ogg");
        var wateryPath = Path.Combine(assets.RootPath, "sounds", "bgm", "waterygraves.ogg");
        if (File.Exists(wateryPath) && new FileInfo(wateryPath).Length > 0)
            _wateryGraves = assets.Sound("bgm/waterygraves.ogg");
        else
            GD.PrintErr("STARTUP intro: sounds/bgm/waterygraves.ogg missing/empty; 1-0 music pending audio-bgm");
        // Prefer the full tune (order 0x7A intro + 0x7B loop): the preview must start
        // from the track start. The loop-only file is a fallback when the intro file is absent.
        foreach (var chooseName in new[]
                 {
                     "bgm/chooseyourseeds.ogg",
                     "bgm/chooseyourseeds_loop.ogg",
                     "bgm/choose_your_seeds.ogg",
                 })
        {
            var choosePath = Path.Combine(assets.RootPath, "sounds", chooseName.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(choosePath) || new FileInfo(choosePath).Length == 0)
                continue;
            _chooseYourSeeds = assets.Sound(chooseName);
            _chooseLoopOnly = chooseName.Contains("_loop", StringComparison.OrdinalIgnoreCase);
            break;
        }
        if (_chooseYourSeeds == null)
            GD.PushWarning("STARTUP intro: chooseyourseeds.ogg missing; 1-1 street/preview music will stay silent instead of reusing Watery Graves");
        if (assets.HasFile("sounds/digger_zombie.ogg"))
            _sodFoley = assets.Sound("digger_zombie.ogg");
        else if (assets.HasFile("sounds/sodroll.ogg"))
            _sodFoley = assets.Sound("sodroll.ogg");
        else
            GD.PushWarning("STARTUP intro: FOLEY_DIGGER (digger_zombie.ogg/sodroll.ogg) missing; SodRoll silent");
        _started = true;
        GD.Print($"STARTUP intro level=1-0 pool background={_board?.Background ?? "?"} music=waterygraves fonts presents={_cutscene?.PresentsFont ?? "?"} house=HouseofTerror28");
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        if (_logoTexture != null)
        {
            _logo = new Sprite2D
            {
                Name = "PvZLogo",
                Texture = _logoTexture,
                Centered = true,
                Position = new Vector2(400f, 300f),
                ZIndex = 100,
                Visible = false,
            };
            AddChild(_logo);
        }
        _logoDarken = new ColorRect
        {
            Name = "LogoDarken",
            Position = new Vector2(0f, 300f - (_cutscene?.LogoDarkenHeight ?? 150) * 0.5f),
            Size = new Vector2(800f, _cutscene?.LogoDarkenHeight ?? 150),
            Color = new Color(0f, 0f, 0f, (_cutscene?.LogoDarkenAlpha ?? 128) / 255f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 90,
            Visible = false,
        };
        AddChild(_logoDarken);
        _flash = new ColorRect
        {
            Name = "Flash",
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            Color = Colors.White,
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 200,
            Visible = false,
        };
        AddChild(_flash);
        _fade = new ColorRect
        {
            Name = "Fade",
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = 210,
            Visible = false,
        };
        AddChild(_fade);
        BuildStreetActors();
        if (_wateryGraves != null)
        {
            // v1.0.14: 1051 CutScene 917-919 MakeSureMusicIsPlaying(POOL_WATERYGRAVES) starts at
            // full volume (Music::PlayFromOffset, no FadeIn). Do not ramp the first note in.
            AudioDirector.Instance?.PlayMusicStream(_wateryGraves, "waterygraves", 0, -6f, 0f);
            GD.Print("STARTUP intro music=waterygraves.ogg loop=True owner=AudioDirector");
        }
        QueueRedraw();
    }

    /// <summary>R15-D01: Intro10 diorama actors use the expanded RowBandZ band. Keep the overlay
    /// board background (_Draw at Z0) behind them, but lift its existing foreground children
    /// (logoDarken/logo/sodRoll/flash/fade) so the preserved relative order sits above every
    /// board row. Only Intro10Scene calls this after Initialize/AddChild.</summary>
    public void RaiseForegroundAbove(int minimumZ)
    {
        var foreground = new List<CanvasItem>();
        var currentMin = int.MaxValue;
        foreach (var child in GetChildren())
        {
            if (child is CanvasItem ci && ci.ZIndex >= 90)
            {
                foreground.Add(ci);
                currentMin = Math.Min(currentMin, ci.ZIndex);
            }
        }
        if (foreground.Count == 0 || minimumZ <= currentMin) return;
        var delta = minimumZ - currentMin;
        foreach (var ci in foreground) ci.ZIndex += delta;
    }

    public override void _ExitTree()
    {
        // Music and one-shot SFX belong to the AudioDirector autoload: never stop them
        // here, or a sound still playing at the scene hand-off is cut.
        _sodPlayer?.Stop();
    }

    /// <summary>
    /// The clean reference gives 43.6-49.6 as the whole board segment. The
    /// PvZ-Portable CutScene constants (13.89s / logo 5.5-5.9 / fade 10.89-11.89)
    /// are structure-only; remap them onto 37.6-43.2 presents, 43.2-43.6 logo,
    /// 43.6-49.6 board, 49.6-51.7 black, 51.7-60.5 level intro.
    /// </summary>
    private static void RemapToReferenceTimeline(IntroCutsceneData c)
    {
        c.PresentsStartMs = 1000f;
        c.PresentsFadeInMs = 1300f;
        c.PresentsFadeOutStartMs = 4800f;
        c.PresentsEndMs = 5600f;
        c.LogoScaleStartMs = 5600f;
        c.LogoScaleEndMs = 6000f;
        c.LogoHoldUntilMs = 12000f;
        c.PanStartMs = 6000f;
        c.PanEndMs = 12000f;
        c.BoardXFrom = 100f;
        c.BoardXTo = -100f;
        c.FlashMs = 6000f;
        c.SirenMs = 10800f;
        c.FadeOutStartMs = 11000f;
        c.FadeOutEndMs = 12000f;
        c.EndMs = 12000f;
    }


    private void BuildStreetActors()
    {
        if (_sodDefinition != null)
        {
            _sodRoll = new ReanimPlayer { Name = "SodRoll", ZIndex = 120, Visible = false };
            AddChild(_sodRoll);
            _sodRoll.Configure(_sodDefinition, _sodDefinition.Animations[0].Name, loop: false, speed: 1f);
            _sodRoll.Pause();
        }
        var zombieDefinition = _assets.Reanim("Zombie");
        if (zombieDefinition == null || zombieDefinition.Animations.Count == 0)
            return;
        var idle = zombieDefinition.FindAnimation("anim_idle") ?? zombieDefinition.Animations[0];
        // 1-1 street preview: exactly five plain ZOMBIE actors (source: PlaceStreetZombies
        // on a 5x5 grid, idle, no cone/pail and no intro-collage 16).
        var rng = new RandomNumberGenerator();
        rng.Randomize();
        var cells = new List<(int X, int Y)>();
        while (cells.Count < 5)
        {
            var cell = (rng.RandiRange(0, 4), rng.RandiRange(0, 4));
            if (!cells.Contains(cell))
                cells.Add(cell);
        }
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            var basePosition = new Vector2(
                1120f + cell.X * 44f + rng.RandfRange(-8f, 8f),
                205f + cell.Y * 66f + rng.RandfRange(-8f, 8f));
            _streetZombieBasePositions.Add(basePosition);
            var zombie = new ReanimPlayer
            {
                Name = "StreetZombie" + i,
                ZIndex = 10,
                Position = basePosition,
                Visible = false,
            };
            AddChild(zombie);
            // Plain ZOMBIE only: hide every accessory reanim track (screen door,
            // flag, ducky tube, cone/bucket, whitewater) so 1-1 does not preview
            // cone/pail/screen-door variants.
            foreach (var accessory in new[]
                     {
                         "anim_cone", "anim_bucket", "anim_screendoor",
                         "Zombie_innerarm_screendoor", "Zombie_innerarm_screendoor_hand",
                         "Zombie_outerarm_screendoor", "Zombie_flaghand",
                         "Zombie_duckytube", "Zombie_whitewater", "Zombie_whitewater2",
                     })
                zombie.HiddenTracks.Add(accessory);
            zombie.Configure(zombieDefinition, idle.Name, loop: true, speed: 1f);
            _streetZombies.Add(zombie);
        }
    }

    public override void _Process(double delta)
    {
        if (!_started || _done)
            return;
        StartupFrameCapture.Tick(this, delta);
        _elapsed += (float)delta;
        // Unified LevelScene hand-off: the new LevelScene owns the 1-1 street preview from
        // HouseStart (14.1 s). Stop this overlay at that exact frame instead of waiting for
        // HouseEnd (22.9 s), otherwise the old street preview would render twice.
        if (StartupTransition.Instance?.UseLevelSceneStreetHandoff == true && _elapsed >= HouseStart)
        {
            _done = true;
            Visible = false;
            GD.Print($"STARTUP 1-0 handoff -> LevelScene elapsed={_elapsed:F2}s (street preview owned by LevelScene)");
            Completed?.Invoke();
            return;
        }
        UpdateIntroActors();
        QueueRedraw();
        if (_elapsed >= HouseEnd)
        {
            _done = true;
            GD.Print($"STARTUP intro complete elapsed={_elapsed:F2}s");
            Completed?.Invoke();
        }
    }

    /// <summary>r104: visible span in content-local coordinates (4:3 = (0,0,800,600); 16:9 = (-133,0,1067,600)).</summary>
    private Rect2 WideSpan() => WidescreenLayout.VisibleSpanInContent(this);

    /// <summary>r107: the pool-board pan is a linear 100 -> -100 ramp (PanX, 6 s). At 16:9 the
    /// real background3 1400x600 only covers a smaller board-pan interval, so the ramp is
    /// remapped linearly onto that covered interval across the SAME window (instead of r104's
    /// value clamp, which froze the first ~0.4 s and then started moving abruptly). The
    /// Intro10Scene diorama actors use the same helper so the board never splits from its art.
    /// 4:3 returns the untouched original pan.</summary>
    private float WideBoardPan(float t)
    {
        var pan = PanX(t);
        var span = WideSpan();
        if (span.Position.X >= -0.01f || _boardBackground == null || _board == null || _cutscene == null)
            return pan;
        var half = -span.Position.X;
        var (lowOrigin, highOrigin) = WidescreenMotion.CoverOriginRange(_boardBackground.GetWidth(), half);
        var lowPan = lowOrigin - _board.BackgroundOffsetX;
        var highPan = highOrigin - _board.BackgroundOffsetX;
        return WidescreenMotion.RemapLinearValue(pan, _cutscene.BoardXFrom, _cutscene.BoardXTo, lowPan, highPan);
    }

    /// <summary>r107: the street camera is also the background's content-local origin. Its C1
    /// Hermite track runs 0 -> -214 -> -600 -> -220; r104 value-clamped that evaluated curve to
    /// the 1400x600 coverage, which parked it on a boundary for ~55% of the shot. The whole
    /// raw curve value range is now mapped (same time, affine, C1 preserved) onto the covered
    /// interval, so the camera never leaves real art and never stops mid-pan. 4:3 unchanged.</summary>
    private float WideHouseCameraX(float t)
    {
        var cameraX = CameraX(t);
        var span = WideSpan();
        if (span.Position.X >= -0.01f || _streetBackground == null)
            return cameraX;
        var (low, high) = WidescreenMotion.CoverOriginRange(_streetBackground.GetWidth(), -span.Position.X);
        return WidescreenMotion.RemapValueRange(cameraX, HouseCameraValueMin, HouseCameraValueMax, low, high);
    }

    /// <summary>r104: keep the logo darken band, white flash and black fade covering the whole
    /// visible span (they are children of this overlay, whose local coords equal content coords).</summary>
    private void SyncWideOverlaySpan()
    {
        var span = WideSpan();
        if (_logoDarken != null)
        {
            var h = _cutscene?.LogoDarkenHeight ?? 150;
            _logoDarken.Position = new Vector2(span.Position.X, 300f - h * 0.5f);
            _logoDarken.Size = new Vector2(span.Size.X, h);
        }
        if (_flash != null) { _flash.Position = span.Position; _flash.Size = span.Size; }
        if (_fade != null) { _fade.Position = span.Position; _fade.Size = span.Size; }
    }

    private void UpdateIntroActors()
    {
        if (_cutscene == null)
            return;
        var t = _elapsed;
        var logoStart = _cutscene.LogoScaleStartMs / 1000f;
        var logoEnd = _cutscene.LogoScaleEndMs / 1000f;
        var panStart = _cutscene.PanStartMs / 1000f;
        var panEnd = _cutscene.PanEndMs / 1000f;
        var fadeStart = _cutscene.FadeOutStartMs / 1000f;
        var fadeEnd = _cutscene.FadeOutEndMs / 1000f;
        var cutsceneEnd = _cutscene.EndMs / 1000f;

        var boardVisible = t >= logoEnd && t < cutsceneEnd;
        var pan = t < panStart ? _cutscene.BoardXFrom :
            t >= panEnd ? _cutscene.BoardXTo :
            Mathf.Lerp(_cutscene.BoardXFrom, _cutscene.BoardXTo, (t - panStart) / Mathf.Max(0.001f, panEnd - panStart));

        if (_logo != null)
        {
            var logoVisible = t >= logoStart && t < fadeEnd;
            _logo.Visible = logoVisible;
            if (logoVisible)
            {
                var scale = t < logoEnd
                    ? Mathf.Lerp(_cutscene.LogoScaleFrom, _cutscene.LogoScaleTo, (t - logoStart) / Mathf.Max(0.001f, logoEnd - logoStart))
                    : _cutscene.LogoScaleTo;
                _logo.Scale = new Vector2(scale, scale);
                _logo.Position = new Vector2(400f, 300f);
            }
        }
        if (_logoDarken != null)
            _logoDarken.Visible = t >= logoEnd && t < fadeEnd;

        if (_flash != null)
        {
            var flashAt = _cutscene.FlashMs / 1000f;
            var flashAge = t - flashAt;
            _flash.Visible = flashAge >= 0f && flashAge < 0.22f;
            if (_flash.Visible)
                _flash.Color = new Color(1f, 1f, 1f, Mathf.Clamp(1f - flashAge / 0.22f, 0f, 1f));
            if (!_flashPlayed && flashAge >= 0f)
            {
                _flashPlayed = true;
                // 6.568 s one-shot started in the 1-0 cutscene: must survive the scene hand-off.
                if (AudioDirector.Instance != null)
                    AudioDirector.Instance.PlaySfxPersistent(_hugeWave, "hugewave");
                else
                    PlaySound(_hugeWave);
            }
        }
        if (!_sirenPlayed && t >= _cutscene.SirenMs / 1000f)
        {
            _sirenPlayed = true;
            AudioDirector.Instance?.PlaySfx(_siren);
            PlaySoundFallback(_siren);
        }
        // User r12: the pool music must fade across the black screen and reach zero at
        // ~14.0 s, not stop 250 ms after 11.0 s. Keep the runtime remap start (11.0 s)
        // and fade over 3.0 s so the tail lands on the LevelScene hand-off.
        if (!_musicFaded && t >= _cutscene.FadeOutStartMs / 1000f)
        {
            _musicFaded = true;
            AudioDirector.Instance?.StopMusic(3.0f);
            GD.Print("STARTUP intro music fade-out 3.0 s (11.0 -> 14.0)");
        }
        if (_fade != null)
        {
            var fadeAlpha = t < fadeStart ? 0f : Mathf.Clamp((t - fadeStart) / Mathf.Max(0.001f, fadeEnd - fadeStart), 0f, 1f);
            _fade.Visible = t >= fadeStart && t < fadeEnd;
            _fade.Color = new Color(0f, 0f, 0f, t >= fadeEnd ? 0f : fadeAlpha);
        }


        var houseVisible = t >= HouseStart;
        if (houseVisible && !_streetMusicStarted)
        {
            _streetMusicStarted = true;
            // Source fades Watery at 10.89 s; by 14.1 s it must be gone. The new
            // LevelScene owns the 1-1 street preview music (level-runtime); the legacy
            // legacy direct-to-battle path (removed) still started chooseyourseeds here.
            AudioDirector.Instance?.StopMusic(0.8f);
            GD.Print("STARTUP intro Watery Graves stopped at 1-1 street (AudioDirector)");
            if (StartupTransition.Instance?.UseLevelSceneStreetHandoff == true)
                GD.Print("STARTUP 1-1 street preview music handed off to LevelScene; overlay stays silent");
            else
                StartChooseYourSeeds();
        }
        if (_streetActorsVisible != houseVisible)
        {
            _streetActorsVisible = houseVisible;
            foreach (var street in _streetZombies)
                street.Visible = houseVisible;
        }
        if (houseVisible)
        {
            var cameraX = WideHouseCameraX(t);
            for (var i = 0; i < _streetZombies.Count && i < _streetZombieBasePositions.Count; i++)
                _streetZombies[i].Position = _streetZombieBasePositions[i] + new Vector2(cameraX, 0f);
        }
        if (!_sodSoundStarted && t >= SodStart)
            StartSodFoley();
        if (t >= SodEnd)
            StopSodFoley();

        if (_sodRoll != null)
        {
            if (t >= SodStart && t < SodEnd && !_sodRoll.Visible)
            {
                _sodRoll.Visible = true;
                _sodRoll.Play(_sodDefinition?.Animations[0].Name ?? "anim_all", loop: false, speed: 1f);
            }
            if (t >= SodEnd)
                _sodRoll.Visible = false;
        }
        SyncWideOverlaySpan();
    }

    private float PanX(float t)
    {
        if (_cutscene == null)
            return 0f;
        var start = _cutscene.PanStartMs / 1000f;
        var end = _cutscene.PanEndMs / 1000f;
        if (t < start)
            return _cutscene.BoardXFrom;
        if (t >= end)
            return _cutscene.BoardXTo;
        return Mathf.Lerp(_cutscene.BoardXFrom, _cutscene.BoardXTo, (t - start) / Mathf.Max(0.001f, end - start));
    }

    public override void _Draw()
    {
        DrawRect(WideSpan(), Colors.Black);
        if (_cutscene == null || _board == null)
            return;
        var presentsStart = _cutscene.PresentsStartMs / 1000f;
        var presentsEnd = _cutscene.PresentsEndMs / 1000f;
        var logoStart = _cutscene.LogoScaleStartMs / 1000f;
        if (_elapsed < presentsEnd)
        {
            StartupFrameCapture.Mark("intro_presents");
            DrawPresents(presentsStart);
            return;
        }
        if (_elapsed < _cutscene.LogoScaleEndMs / 1000f)
        {
            StartupFrameCapture.Mark("intro_logo");
            return;
        }
        if (_elapsed < _cutscene.FadeOutEndMs / 1000f)
        {
            StartupFrameCapture.Mark("intro_board");
            DrawBoardBackground();
            return;
        }
        if (_elapsed < HouseStart)
        {
            StartupFrameCapture.Mark("intro_black");
            return;
        }
        StartupFrameCapture.Mark(_elapsed >= SodStart ? "intro_sod" : "intro_house");
        DrawHouse();
    }

    private void DrawPresents(float presentsStart)
    {
        if (_presentsFont == null || _cutscene == null)
            return;
        var text = _localization?.Get(_cutscene.PresentsTextKey)
                   ?? _strings?.Get(_cutscene.PresentsTextKey)
                   ?? string.Empty;
        if (string.IsNullOrEmpty(text))
            return;
        var tMs = _elapsed * 1000f;
        var alpha = 0f;
        if (tMs >= _cutscene.PresentsStartMs && tMs <= _cutscene.PresentsEndMs)
        {
            if (tMs < _cutscene.PresentsStartMs + _cutscene.PresentsFadeInMs)
                alpha = Smooth((tMs - _cutscene.PresentsStartMs) / Mathf.Max(1f, _cutscene.PresentsFadeInMs));
            else if (tMs > _cutscene.PresentsFadeOutStartMs)
                alpha = 1f - Smooth((tMs - _cutscene.PresentsFadeOutStartMs) / Mathf.Max(1f, _cutscene.PresentsEndMs - _cutscene.PresentsFadeOutStartMs));
            else
                alpha = 1f;
        }
        if (alpha <= 0.001f)
            return;
        _presentsFont.DrawCentered(this, text, new Vector2(400f, _cutscene.PresentsY - 15f), 1f,
            new Color(1f, 1f, 1f, alpha));
    }

    private void DrawBoardBackground()
    {
        if (_boardBackground == null || _board == null || _cutscene == null)
            return;
        // r104: draw the REAL background3 pixels for the whole content-local visible span.
        // Texture pixel (0,0) sits at content-local (BackgroundOffsetX + pan, 0).
        var pan = WideBoardPan(_elapsed);
        var span = WideSpan();
        var sourceX = span.Position.X - _board.BackgroundOffsetX - pan;
        DrawTextureRectRegion(_boardBackground, new Rect2(span.Position.X, span.Position.Y, span.Size.X, span.Size.Y),
            new Rect2(sourceX, 0f, span.Size.X, span.Size.Y), Colors.White);
        if (_poolWater != null)
            DrawTextureRect(_poolWater, new Rect2(247f + _board.BackgroundOffsetX + pan, 282f, 720f, 159f), false);
    }

    private void DrawHouse()
    {
        // r104: the street background pixel 0 sits at content-local cameraX; draw the real
        // 1400x600 street pixels across the full visible span (camera clamped to the art).
        var cameraX = WideHouseCameraX(_elapsed);
        if (_streetBackground != null)
        {
            var span = WideSpan();
            var source = new Rect2(span.Position.X - cameraX, 0f, span.Size.X, span.Size.Y);
            DrawTextureRectRegion(_streetBackground, new Rect2(span.Position.X, span.Position.Y, span.Size.X, span.Size.Y), source, Colors.White);
        }

        if (_houseFont != null)
        {
            var alpha = _elapsed < 17.0f ? 1f : 1f - Smooth((_elapsed - 17.0f) / 0.8f);
            if (alpha > 0.001f)
            {
                var text = _localization?.PlayerHouse(_playerName)
                           ?? _strings?.PlayerHouse(_playerName)
                           ?? _playerName;
                _houseFont.DrawCenteredWithOutline(this, text, new Vector2(385f, 500f), 0.85f,
                    new Color(1f, 1f, 0.9f, alpha), Colors.Black, 1);
            }
        }

        var progress = Mathf.Clamp((_elapsed - SodStart) / (SodEnd - SodStart), 0f, 1f);
        if (progress > 0f && _sodRow != null)
        {
            var width = SodRowWidth * progress;
            DrawTextureRectRegion(_sodRow, new Rect2(SodRowX, SodRowY, width, SodRowHeight),
                new Rect2(0f, 0f, width, SodRowHeight), Colors.White);
        }
    }

    private static readonly float[] CameraTimes = { 14.1f, 16.4f, 18.4f, 20.1f };
    private static readonly float[] CameraValues = { 0f, -214f, -600f, -220f };
    // r107: raw range of the CameraX(t) Hermite (CameraValues minimum / maximum) used for the
    // widescreen value-range remap. Kept next to the waypoints so any future change stays local.
    private const float HouseCameraValueMin = -600f;
    private const float HouseCameraValueMax = 0f;

    /// <summary>
    /// One C1 cubic Hermite curve through the house/street waypoints. The old
    /// per-segment Smooth() steps had zero velocity at every join, which read as a
    /// visible stop mid-pan. This keeps the camera moving continuously.
    /// </summary>
    private static float CameraX(float elapsed)
    {
        if (elapsed <= CameraTimes[0])
            return CameraValues[0];
        if (elapsed >= CameraTimes[^1])
            return CameraValues[^1];

        var i = 0;
        while (i < CameraTimes.Length - 2 && elapsed >= CameraTimes[i + 1])
            i++;

        var t0 = CameraTimes[i];
        var t1 = CameraTimes[i + 1];
        var v0 = CameraValues[i];
        var v1 = CameraValues[i + 1];
        var m0 = i == 0
            ? (v1 - v0) / Mathf.Max(0.001f, t1 - t0)
            : (CameraValues[i + 1] - CameraValues[i - 1]) / Mathf.Max(0.001f, CameraTimes[i + 1] - CameraTimes[i - 1]);
        var m1 = i + 2 >= CameraValues.Length
            ? (v1 - v0) / Mathf.Max(0.001f, t1 - t0)
            : (CameraValues[i + 2] - CameraValues[i]) / Mathf.Max(0.001f, CameraTimes[i + 2] - t0);
        var dt = Mathf.Max(0.001f, t1 - t0);
        var u = Mathf.Clamp((elapsed - t0) / dt, 0f, 1f);
        var u2 = u * u;
        var u3 = u2 * u;
        var h00 = 2f * u3 - 3f * u2 + 1f;
        var h10 = u3 - 2f * u2 + u;
        var h01 = -2f * u3 + 3f * u2;
        var h11 = u3 - u2;
        var value = h00 * v0 + h10 * dt * m0 + h01 * v1 + h11 * dt * m1;
        return Mathf.Clamp(value, -650f, 0f);
    }

    private void StartChooseYourSeeds()
    {
        if (_chooseYourSeeds == null)
        {
            GD.PushWarning("STARTUP intro: 1-1 preview has no chooseyourseeds.ogg; music stays silent (Watery Graves not reused)");
            return;
        }
        var loopOffset = _chooseLoopOnly ? 0.0 : 3.598844;
        // Preview starts at the track start (order 0x7A intro), then loops at order 0x7B.
        AudioDirector.Instance?.PlayMusicStream(_chooseYourSeeds, "chooseyourseeds", loopOffset, -6f, 0.6f);
        GD.Print($"STARTUP 1-1 intro music={(_chooseLoopOnly ? "chooseyourseeds_loop.ogg" : "chooseyourseeds.ogg")} owner=AudioDirector startAt=0 loopOffset={loopOffset:F6} (Watery Graves stopped)");
    }

    private void StartSodFoley()
    {
        _sodSoundStarted = true;
        if (_sodFoley == null)
        {
            GD.PushWarning("STARTUP intro: SodRoll FOLEY_DIGGER missing");
            return;
        }
        _sodPlayer = new AudioStreamPlayer
        {
            Name = "SodRollFoley",
            Bus = new StringName("Sfx"),
            Stream = _sodFoley,
            VolumeDb = -3f,
        };
        if (_sodFoley is AudioStreamOggVorbis ogg)
            ogg.Loop = true;
        AddChild(_sodPlayer);
        _sodPlayer.Play();
        GD.Print("STARTUP intro sod foley=digger_zombie.ogg loop=True");
    }

    private void StopSodFoley()
    {
        if (_sodPlayer == null)
            return;
        _sodPlayer.Stop();
        _sodPlayer.QueueFree();
        _sodPlayer = null;
        GD.Print("STARTUP intro sod foley stop");
    }

    private void PlaySound(AudioStream? stream)
    {
        if (stream == null)
            return;
        // Global SFX pool: keeps playing after this overlay is freed.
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

    private void PlaySoundFallback(AudioStream? stream)
    {
        if (AudioDirector.Instance == null)
            PlaySound(stream);
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
