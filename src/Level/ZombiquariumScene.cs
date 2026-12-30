using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 dedicated ZOMBIQUARIUM scene (1051 GameMode::GAMEMODE_CHALLENGE_ZOMBIQUARIUM).
/// The logic lives in ZombiquariumSimulation; this Control owns the original aquarium presentation
/// (aquarium1.jpg, additive waves + greenhouse overlay, two Seeds.png packets, snail suns, Snorkel
/// reanims, brains, progress meter, advice, tutorial arrow, game over / pause dialogs, trophy award
/// screen, music and SFX) and the MiniGame profile settlement.
/// </summary>
public partial class ZombiquariumScene : Control
{
    public const string ScenePath = "res://src/Scenes/ZombiquariumScene.tscn";
    private const float RefWidth = 800f;
    private const float RefHeight = 600f;
    public static readonly Rect2 MenuButtonRect = new(681f, -10f, 117f, 46f);
    public static readonly Rect2 GameOverMenuRect = new(635f, -10f, 163f, 46f);
    public static readonly Rect2 AwardPrimaryRect = new(324f, 500f, 156f, 42f);
    public static readonly Rect2 PauseDialogRect = new(240f, 173f, 320f, 254f);
    public static readonly Rect2 PauseResumeRect = new(289f, 347f, 209f, 46f);
    public static readonly Rect2 AwardMenuRect = new(677f, 16f, 111f, 26f);
    public const int SnorkelPacketX = 85, TrophyPacketX = 144, PacketY = 8, PacketWidth = 50, PacketHeight = 70;
    public const int FishTankMinX = 80, FishTankMaxX = 720, FishTankMinY = 90, FishTankMaxY = 430;

    private StartupAssets _assets = null!;
    private StartupLocalization? _loc;
    private UserProfile _profile = null!;
    private ZombiquariumSimulation _sim = null!;
    private SimClock _clock = new();
    private ZombiquariumProbeDriver? _probe;

    private bool _started;
    private bool _assetsFailed;
    private string _failureText = string.Empty;
    private bool _paused;
    private bool _lostDialog;
    private bool _showAwardScreen;
    private bool _winHandled;
    private bool _exitRequested;
    private bool _probeSuppressExit;
    private int _awardFadeInCounter;
    private bool _awardGold;
    private int _challengePageTrophiesAfter;
    private int _totalTrophiesAfter;
    private double _awardFadeAccumulator;
    private Rect2 _gameOverRect = new(240f, 173f, 320f, 254f);
    private bool _earnedGoldAwardScreen => _totalTrophiesAfter >= 48;

    private string _recordKey = MiniGameCatalog.ZombiquariumLevelId;
    private bool _firstClearAtStart;
    private bool _adventureFinishedAtStart;
    private int _totalTrophiesBefore;
    private bool _awardCompletionPersisted;
    private bool _awardSaveFailed;
    private string _lastAwardError = string.Empty;
    private uint _seed;

    // Only used by the built-in probe / selftest arguments.
    private string? _argLevelId;
    private string? _argProfileName;
    private uint? _argSeed;

    internal bool ProbeManualClock { get; set; }
    internal bool IsStarted => _started && !_assetsFailed;
    internal bool ExitRequested => _exitRequested;
    internal bool IsPaused => _paused;
    internal bool IsLostDialog => _lostDialog;
    internal bool IsAwardScreen => _showAwardScreen;
    internal bool AwardCompletionPersisted => _awardCompletionPersisted;
    internal bool AwardSaveFailed => _awardSaveFailed;
    internal bool AwardGoldScreen => _earnedGoldAwardScreen;
    internal int ChallengePageTrophiesAfter => _challengePageTrophiesAfter;
    internal int TotalTrophiesAfter => _totalTrophiesAfter;
    internal int CoinsScoredTotal { get; private set; }
    internal ZombiquariumSimulation Simulation => _sim;
    internal UserProfile Profile => _profile;
    internal Rect2 GameOverRect => _gameOverRect;
    internal int AwardFadeInCounter => _awardFadeInCounter;
    internal Vector2 Pointer => _pointer;
    private Vector2 _pointer = new(-1f, -1f);
    private int _hoverPacket = -1;
    private int _packetHoverTicks;
    internal int HoverPacket => _hoverPacket;

    public override void _Ready()
    {
        Name = "ZombiquariumScene";
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
        AddToGroup(PerformancePreferences.SimulationGroup);
        MenuSettings.EnsureLoaded();
        if (WidescreenLayout.WindowSizeArg is { } windowSize)
            DisplayServer.WindowSetSize(windowSize);
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);
        ParseCommandLine();

        // Routing: LevelScene -> ZombiquariumRoute stores the request, or the scene is launched
        // directly for probes / tools (res://src/Scenes/ZombiquariumScene.tscn -- --level=...).
        var pending = ZombiquariumRoute.ConsumePendingLevelId(out var routedPlayer);
        var levelId = pending ?? _argLevelId ?? MiniGameCatalog.ZombiquariumLevelId;
        if (!MiniGameCatalog.IsZombiquariumId(levelId))
        {
            GD.PrintErr($"ZOMBIQUARIUM unexpected level id '{levelId}'; using {MiniGameCatalog.ZombiquariumLevelId}");
        }
        if (!string.IsNullOrWhiteSpace(routedPlayer)) _argProfileName = routedPlayer;
        _probe = ZombiquariumProbeDriver.TryCreate(this);

        _assets = new StartupAssets();
        if (!_assets.Validate())
        {
            Fail("startup_slice validation failed: " + string.Join(" | ", _assets.Errors));
            return;
        }
        try
        {
            _profile = ResolveProfile(_argProfileName);
            _recordKey = MiniGameCatalog.ZombiquariumLevelId;
            _firstClearAtStart = UserProfileStore.GetChallengeRecord(_profile, _recordKey) <= 0;
            _adventureFinishedAtStart = _profile.AdventureFinished;
            _totalTrophiesBefore = CountTrophies(_profile);
            _assets.LoadLocalization(_profile.Language);
            _loc = _assets.Localization;
        }
        catch (Exception exception)
        {
            Fail("profile/localization failed: " + exception.Message);
            return;
        }
        LoadVisualAssets();

        // Zombie bite/death durations come from the real reanim frame counts: one-shots run
        // at 24 fps (bite) / 14 fps (death) and the 100 Hz clock advances at 100 ticks per second.
        var biteTicks = 63;
        var deathTicks = 265;
        if (_zombieDef?.FindAnimation("anim_aquarium_bite") is { } biteAnim)
            biteTicks = Math.Max(1, (int)MathF.Ceiling(biteAnim.FrameCount / 24f * 100f));
        if (_zombieDef?.FindAnimation("anim_aquarium_death") is { } deathAnim)
            deathTicks = Math.Max(1, (int)MathF.Ceiling(deathAnim.FrameCount / 14f * 100f));

        _seed = _argSeed ?? unchecked((uint)DateTime.UtcNow.Ticks ^ (uint)System.Environment.ProcessId * 2654435761u);
        var sunValue = LevelRuntime.EffectiveSunValue(ZombiquariumSimulation.SunValueDefault);
        _sim = new ZombiquariumSimulation(unchecked(_seed + (uint)(_probe?.SeedSalt ?? 0)), !_firstClearAtStart,
            _totalTrophiesBefore, sunValue)
        {
            BiteAnimTicks = biteTicks,
            DeathAnimTicks = deathTicks,
        };
        BuildLayers();
        SyncViews();
        StartNightMusic();
        _started = true;
        GD.Print($"ZOMBIQUARIUM locale chinese={_loc?.IsChinese} lang={_loc?.Language} adviceCN='{Loc("ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED", "fb")}' title='{LocalizedChallengeName()}'");
        GetViewport().SizeChanged += OnViewportSizeChanged;
        GD.Print($"ZOMBIQUARIUM scene ready seed={_seed} level={levelId} profile={_profile.Name} " +
                 $"language={_profile.Language} firstClear={_firstClearAtStart} adventureFinished={_adventureFinishedAtStart} " +
                 $"trophiesBefore={_totalTrophiesBefore} zombieDef={_zombieDef != null} sunDef={_sunDef != null} " +
                 $"biteTicks={biteTicks} deathTicks={deathTicks} wide={WidescreenLayout.IsWidescreenEnabled} offset={WsOffsetX:F1}");
        CallDeferred(nameof(NotifyTransitionReady));
        _probe?.OnReady(this);
    }

    private void ParseCommandLine()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal)) continue;
            var text = raw[2..];
            var eq = text.IndexOf('=');
            var key = (eq >= 0 ? text[..eq] : text).ToLowerInvariant();
            var value = eq >= 0 ? text[(eq + 1)..] : "true";
            switch (key)
            {
                case "level": _argLevelId = value; break;
                case "player": case "profile": _argProfileName = value; break;
                case "zombiquarium-seed":
                    if (uint.TryParse(value, out var parsedSeed)) _argSeed = parsedSeed;
                    break;
            }
        }
    }

    private static UserProfile ResolveProfile(string? profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName)) return UserProfileStore.LoadOrCreate();
        return UserProfileStore.FindProfile(profileName) ?? UserProfileStore.LoadOrCreate();
    }

    private static int CountTrophies(UserProfile profile)
    {
        // v1.0.28 M32: the 48-trophy gold AwardScreen test uses HasBeatenChallenge trophies only
        // (LawnApp::TrophiesNeedForGoldSunflower / GetNumTrophies(SURVIVAL)+CHALLENGE+PUZZLE).
        // Counting every ChallengeRecords value > 0 counted partial survival flags, endless
        // streaks, TREE_OF_WISDOM and unknown keys (v118 B13 fixed the same helper in LevelScene).
        return ChallengeMenuCatalog.TrophiesAllPages(profile.ChallengeRecords);
    }

    private static int CountChallengePageTrophies(UserProfile profile)
    {
        // v1.0.28 M32: AwardScreen.cpp:253 GetNumTrophies(CHALLENGE_PAGE_CHALLENGE) <= 17.
        return ChallengeMenuCatalog.TrophiesGot(ChallengeMenuCatalog.PageMinigames, profile.ChallengeRecords);
    }

    private void Fail(string message)
    {
        _assetsFailed = true;
        _failureText = message;
        GD.PrintErr("ZOMBIQUARIUM failed: " + message);
    }

    private void NotifyTransitionReady()
    {
        // StartupTransition fades in when the destination calls this; ignored when already idle.
        StartupTransition.Instance?.NotifyBattleReady();
    }

    private void OnViewportSizeChanged()
    {
        if (_started) QueueAllRedraws();
    }

    public override void _ExitTree()
    {
        if (_started) GetViewport().SizeChanged -= OnViewportSizeChanged;
        if (_started) ReleaseSceneAudio();
    }

    private void ReleaseSceneAudio()
    {
        var director = AudioDirector.Instance;
        if (director == null) return;
        director.PauseMusic(false);
        director.StopMusic(0f);
        director.StopSfx("win");
    }

    // ---------------------------------------------------------------- frame loop

    public override void _Process(double delta)
    {
        if (!_started) { _backdropLayer?.QueueRedraw(); return; }
        _pointer = GetLocalMousePosition();
        UpdatePacketHover();
        if (_showAwardScreen)
        {
            // AwardScreen::Update: mFadeInCounter 180 -> 0 at the 100 Hz tick rate.
            _awardFadeAccumulator += delta * 100.0;
            while (_awardFadeAccumulator >= 1.0 && _awardFadeInCounter > 0)
            {
                _awardFadeAccumulator -= 1.0;
                _awardFadeInCounter--;
            }
            _dialogLayer?.QueueRedraw();
            _probe?.Tick(delta);
            return;
        }
        if (_paused || _lostDialog)
        {
            _dialogLayer?.QueueRedraw();
            _dialogUnderLayer?.QueueRedraw(); // M09: redraw the pause frame + Zombie_paper visibility
            _probe?.Tick(delta);
            return;
        }
        if (ProbeManualClock)
        {
            if (_sim.Won && !_winHandled) HandleWinCompleted();
            SyncViews();
            _probe?.Tick(delta);
            return;
        }
        if (_sim.Won)
        {
            if (!_winHandled) HandleWinCompleted();
            _probe?.Tick(delta);
            return;
        }
        _sim.AutoCollectSuns = MenuSettings.AutoCollect;
        _clock.Advance(delta, OnSimulationTick);
        DrainSimEvents();
        if (_sim.Won && !_winHandled) HandleWinCompleted();
        SyncViews();
        _probe?.Tick(delta);
    }

    private void OnSimulationTick(int _)
    {
        _sim.Step();
        AdvancePlantingParticlesOneTick();
        AdvanceScreenFlashesOneTick();
    }

    /// <summary>Advance exactly n fixed 100 Hz ticks (probe / self-test / replay).</summary>
    internal void AdvanceFixedTicks(int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            OnSimulationTick(i + 1);
            _clock.StepTicks(1);
        }
        DrainSimEvents();
        if (_sim.Won && !_winHandled) HandleWinCompleted();
        SyncViews();
    }

    // ---------------------------------------------------------------- input

    public override bool _HasPoint(Vector2 point)
    {
        var half = WsOffsetX;
        if (half <= 0.01f) return point.X >= 0f && point.Y >= 0f && point.X < RefWidth && point.Y < RefHeight;
        return point.X >= -half - 0.01f && point.X <= RefWidth + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= RefHeight + 0.01f;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!_started) return;
        if (@event is InputEventMouseMotion motion)
        {
            _pointer = GetLocalMousePosition();
            UpdateHoverCursor();
            QueueAllRedraws();
            AcceptEvent();
            return;
        }
        if (@event is InputEventMouseButton button && button.Pressed)
        {
            var p = GetLocalMousePosition();
            _pointer = p;
            if (button.ButtonIndex == MouseButton.Left) { HandleLeftClick(p); AcceptEvent(); }
            else if (button.ButtonIndex == MouseButton.Right) { HandleRightClick(p); AcceptEvent(); }
            return;
        }
        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape) HandleEscape();
            else if ((key.Keycode == Key.Enter || key.Keycode == Key.KpEnter || key.Keycode == Key.Space) && _showAwardScreen)
                AwardPrimaryPressed();
            AcceptEvent();
        }
    }

    private void HandleEscape()
    {
        if (_showAwardScreen) { AwardPrimaryPressed(); return; }
        if (_lostDialog) return;
        if (_paused) { TogglePause(false); return; }
        if (!_sim.Won && !_exitRequested) TogglePause(true);
    }

    /// <summary>Board::UpdateToolTip hover delay on the two seed packets (30 ticks).</summary>
    private void UpdatePacketHover()
    {
        if (_paused || _lostDialog || _showAwardScreen || _sim.Won)
        {
            _hoverPacket = -1;
            _packetHoverTicks = 0;
            return;
        }
        var packet = PacketIndexAt(_pointer);
        if (packet < 0)
        {
            _hoverPacket = -1;
            _packetHoverTicks = 0;
            return;
        }
        if (packet == _hoverPacket) _packetHoverTicks++;
        else { _hoverPacket = packet; _packetHoverTicks = 1; }
    }

    private void UpdateHoverCursor()
    {
        var over = false;
        if (_showAwardScreen) over = AwardPrimaryRect.HasPoint(_pointer);
        else if (_lostDialog) over = TryAgainRect().HasPoint(_pointer) || GameOverMenuRect.HasPoint(WsRightHud(_pointer));
        else if (_paused) over = PauseResumeRect.HasPoint(_pointer) || GameOverMenuRect.HasPoint(WsRightHud(_pointer));
        else if (!_sim.Won) over = MenuButtonRect.HasPoint(WsRightHud(_pointer));
        MouseDefaultCursorShape = over ? CursorShape.PointingHand : CursorShape.Arrow;
    }

    private void HandleLeftClick(Vector2 p)
    {
        if (_showAwardScreen)
        {
            if (AwardPrimaryRect.HasPoint(p)) AwardPrimaryPressed();
            return;
        }
        if (_lostDialog)
        {
            if (TryAgainRect().HasPoint(p)) { PlayUiClick(); RestartLevel(); return; }
            if (GameOverMenuRect.HasPoint(WsRightHud(p))) { PlayUiClick(); ReturnToMiniGames("gameover-main-menu"); }
            return;
        }
        if (_paused)
        {
            if (PauseResumeRect.HasPoint(p)) { PlayUiClick(); TogglePause(false); return; }
            if (GameOverMenuRect.HasPoint(WsRightHud(p))) { PlayUiClick(); ReturnToMainMenuFromPause("pause-main-menu"); }
            return;
        }
        if (_exitRequested) return;
        // Board::MouseHitTest menu button (top-right, right-anchored HUD in widescreen).
        if (MenuButtonRect.HasPoint(WsRightHud(p)))
        {
            PlayUiClick();
            TogglePause(true);
            return;
        }
        if (_sim.Won) return;
        var packet = PacketIndexAt(p);
        if (packet >= 0)
        {
            _sim.TryClickPacket(packet);
            DrainSimEvents();
            SyncViews();
            return;
        }
        if (_sim.TryCollectCoinAt(p.X, p.Y))
        {
            DrainSimEvents();
            return;
        }
        _sim.TryFeedAt(p.X, p.Y);
        DrainSimEvents();
    }

    private void HandleRightClick(Vector2 p)
    {
        if (_showAwardScreen || _lostDialog || _paused || _exitRequested || _sim.Won) return;
        if (MenuButtonRect.HasPoint(WsRightHud(p))) return;
        // Challenge::MouseDown 1319-1323: right click in Zombiquarium plays glass tap only.
        PlaySfxFile("tapglass.ogg", 0f);
    }

    /// <summary>Board::GetSeedPacketPositionX for 2 packets: 85, 144; y=8; 50x70 hit each.</summary>
    internal int PacketIndexAt(Vector2 p)
    {
        var q = WsLeftHud(p);
        if (q.Y < PacketY || q.Y >= PacketY + PacketHeight) return -1;
        if (q.X >= SnorkelPacketX && q.X < SnorkelPacketX + PacketWidth) return 0;
        if (q.X >= TrophyPacketX && q.X < TrophyPacketX + PacketWidth) return 1;
        return -1;
    }

    private void TogglePause(bool paused)
    {
        if (_lostDialog || _showAwardScreen) return;
        _paused = paused;
        AudioDirector.Instance?.PauseMusic(paused);
        if (paused) AudioDirector.Instance?.StopAllSfx(0f);
        QueueAllRedraws();
        GD.Print($"ZOMBIQUARIUM pause={paused} tick={_sim.Tick} sun={_sim.SunMoney} zombies={_sim.LiveZombieCount}");
    }

    internal Rect2 TryAgainRect()
    {
        // LawnDialog::Resize single footer button (209x46) formula.
        var w = _gameOverRect.Size.X;
        var areaWidth = w - 74f;
        var extra = areaWidth - 46f - 71f + 1f;
        if (extra > 0f)
        {
            var rem = (int)extra % 46;
            if (rem != 0) extra += 46 - rem;
        }
        else extra = 0f;
        var buttonWidth = 71f + extra;
        var x = _gameOverRect.Position.X + 31f + (areaWidth - buttonWidth) / 2f;
        var y = _gameOverRect.Position.Y + _gameOverRect.Size.Y - 80f;
        return new Rect2(x, y, buttonWidth, 46f);
    }

    // ---------------------------------------------------------------- simulation events

    private void DrainSimEvents()
    {
        if (_sim.Sounds.Count > 0)
        {
            var sounds = new List<string>(_sim.Sounds);
            _sim.DrainSounds(null);
            foreach (var sound in sounds) HandleSound(sound);
        }
        if (_sim.CoinScoredValues.Count > 0)
        {
            var scored = new List<int>(_sim.CoinScoredValues);
            _sim.CoinScoredValues.Clear();
            foreach (var value in scored) PersistCoinCredit(value);
        }
        if (_sim.PlantingParticleSerial > _seenPlantingSerial)
        {
            _seenPlantingSerial = _sim.PlantingParticleSerial;
            SpawnPlantingParticle(_sim.PlantingParticleX, _sim.PlantingParticleY);
        }
        if (_sim.AwardSerial > _seenAwardSerial)
        {
            _seenAwardSerial = _sim.AwardSerial;
            if (_sim.AwardCoin is { } award)
            {
                _awardParticles.Start(new Vector2(award.PosX + 30f, award.PosY + 30f), _sim.Tick, includeRays: false);
                // EN1051 Challenge::SpawnLevelAward 2267: the trophy packet adds
                // PARTICLE_SCREEN_FLASH at (400,300) on RENDER_LAYER_TOP (then immediately Collect).
                SpawnAwardScreenFlash();
                GD.Print($"ZOMBIQUARIUM level award spawn kind={award.Kind} pos=({award.PosX:F0},{award.PosY:F0}) flash={ScreenFlashSpawnCount} " +
                         $"alreadyBeaten={_sim.ChallengePreviouslyBeaten} totalTrophiesBefore={_sim.TotalTrophiesBefore}");
            }
        }
        if (_sim.Lost && !_lostDialog) OnLost();
    }

    /// <summary>Coin::ScoreCoin for fanout money: AddCoins(value) and persist immediately (r66 contract).</summary>
    private void PersistCoinCredit(int value)
    {
        try
        {
            // Fresh read-modify-write so menu/shop edits are never overwritten by an old snapshot.
            var profile = UserProfileStore.FindProfile(_profile.Name) ?? UserProfileStore.LoadOrCreate();
            UserProfileStore.AddCoins(profile, value);
            UserProfileStore.Save(profile);
            CoinsScoredTotal += value;
            GD.Print($"ZOMBIQUARIUM coin SCORE value={value} wallet={profile.Coins} total={CoinsScoredTotal}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"ZOMBIQUARIUM coin wallet save failed: {exception.Message}");
        }
    }

    private void HandleSound(string sound)
    {
        switch (sound)
        {
            case "buzzer": PlaySfxFile("buzzer.ogg", 0f); break;
            case "tap": PlaySfxFile("tap.ogg", 0f); break;
            case "tapglass": PlaySfxFile("tapglass.ogg", 0f); break;
            case "splash":
                // FOLEY_ZOMBIESPLASH candidates: plant_water.ogg, zombie_entering_water.ogg (+10 dB).
                PlaySfxFile(_sim.Rng.NextBelow(2) == 0 ? "plant_water.ogg" : "zombie_entering_water.ogg", 10f);
                break;
            case "slurp": PlaySfxFile("slurp.ogg", 2f); break; // FOLEY_SLURP (+2 dB)
            case "spawn_sun": PlaySfxFile("throw.ogg", 10f); break; // FOLEY_SPAWN_SUN
            case "sun_collect": PlaySfxFile("points.ogg", 10f); break; // FOLEY_SUN
            case "coin_collect": PlaySfxFile("coin.ogg", 10f); break; // FOLEY_COIN
            case "diamond": PlaySfxFile("diamond.ogg", 0f); break; // SOUND_DIAMOND
            case "zombie_die": PlaySfxFile("zombaquarium_die.ogg", 0f); break; // SOUND_ZOMBAQUARIUM_DIE
            case "win": BeginWinMusic("winmusic.ogg", false); break;
            case "final_fanfare": BeginWinMusic("finalfanfare.ogg", true); break;
            case "lose": BeginLoseMusic(); break;
        }
    }

    private void PlaySfxFile(string file, float volumeDb)
    {
        var stream = _assets.Sound(file);
        if (stream == null) return;
        AudioDirector.Instance?.PlaySfx(stream, volumeDb, 1f);
    }

    private void PlayUiClick() => PlaySfxFile("buttonclick.ogg", 0f);

    private void StartNightMusic()
    {
        // Music::StartGameMusic: ZOMBIQUARIUM is BACKGROUND_ZOMBIQUARIUM -> StageIsNight ->
        // MUSIC_TUNE_NIGHT_MOONGRAINS = nightmusic (scheme2 layered melody+drums).
        AudioDirector.Instance?.PlayMusic("nightmusic", 0.0, -6f, 0.5f, 0.0);
    }

    private void BeginWinMusic(string file, bool finalFanfare)
    {
        var director = AudioDirector.Instance;
        if (director == null) return;
        director.StopMusic(0f);
        var stream = _assets.Sound(file);
        if (stream == null) return;
        // FadeOutLevel: StopAllMusic then FOLEY_WINMUSIC (music-volume voice, one shot).
        director.PlayMusic(new MusicState
        {
            Track = finalFanfare ? "finalfanfare" : "win",
            Stream = stream,
            LoopOffsetSeconds = 0,
            VolumeDb = 0f,
            FadeSeconds = 0f,
            FadeInSeconds = 0f,
            Loop = false,
            RestartIfSame = true,
        });
    }

    private void BeginLoseMusic()
    {
        var director = AudioDirector.Instance;
        if (director == null) return;
        director.StopMusic(0f);
        // Board::ZombiesWon 5243-5245: StopAllMusic(); SOUND_LOSEMUSIC sample.
        PlaySfxFile("losemusic.ogg", 0f);
    }

    private void OnLost()
    {
        if (_lostDialog) return;
        _lostDialog = true;
        _gameOverRect = ComputeGameOverRect();
        GD.Print($"ZOMBIQUARIUM GAME_OVER tick={_sim.Tick} sun={_sim.SunMoney} head=0 dialog=({_gameOverRect.Position.X:F0},{_gameOverRect.Position.Y:F0},{_gameOverRect.Size.X:F0},{_gameOverRect.Size.Y:F0})");
        QueueAllRedraws();
    }

    private void HandleWinCompleted()
    {
        if (_winHandled) return;
        _winHandled = true;
        var before = UserProfileStore.GetChallengeRecord(_profile, _recordKey);
        try
        {
            // Fresh read-modify-write like the rest of the profile writers.
            var profile = UserProfileStore.FindProfile(_profile.Name) ?? UserProfileStore.LoadOrCreate();
            var oldRecord = UserProfileStore.GetChallengeRecord(profile, _recordKey);
            var afterRecord = UserProfileStore.ApplyChallengeRecord(profile, _recordKey, 1, ChallengeRecordUpdate.Add);
            var previousLevel = profile.Level;
            var previousFinished = profile.AdventureFinished;
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _profile = profile;
            _challengePageTrophiesAfter = CountChallengePageTrophies(profile);
            _totalTrophiesAfter = CountTrophies(profile);
            _awardCompletionPersisted = true;
            _awardSaveFailed = false;
            var firstClear = oldRecord <= 0;
            GD.Print($"ZOMBIQUARIUM COMPLETION saved key={_recordKey} record {oldRecord}->{afterRecord} " +
                     $"tick={_sim.Tick} sun={_sim.SunMoney} adventureLevel {previousLevel}->{profile.Level} " +
                     $"adventureFinished {previousFinished}->{profile.AdventureFinished} " +
                     $"noSeedUnlock=true noAdventureAdvance=true totalTrophiesBefore={_totalTrophiesBefore} " +
                     $"totalTrophiesAfter={_totalTrophiesAfter} challengePageTrophies={_challengePageTrophiesAfter} path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            if (firstClear && _adventureFinishedAtStart)
            {
                // LawnApp::CheckForGameEnd 1521-1524: ShowAwardScreen(AWARD_FORLEVEL).
                _showAwardScreen = true;
                _awardGold = _earnedGoldAwardScreen;
                _awardFadeInCounter = 180;
                _awardFadeAccumulator = 0;
                // AwardScreen 0x405780: non-paper awards call MakeSureMusicIsPlaying(ZEN_GARDEN);
                // winmusic has already ended during the 600-tick board fade.
                AudioDirector.Instance?.StopSfx("win");
                AudioDirector.Instance?.PlayMusic("zen_garden", 0.0, 0f, 0f, 0.0);
                GD.Print($"ZOMBIQUARIUM AWARD_SCREEN kind={(_awardGold ? "gold_sunflower" : "trophy")} " +
                         $"challengePageTrophies={_challengePageTrophiesAfter} primary=MAIN_MENU_BUTTON");
                QueueAllRedraws();
            }
            else
            {
                GD.Print($"ZOMBIQUARIUM no-classic-award firstClear={firstClear} adventureFinished={_adventureFinishedAtStart} -> minigames page");
                ReturnToMiniGames("no-classic-award");
            }
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            _lastAwardError = exception.Message;
            GD.PrintErr($"ZOMBIQUARIUM COMPLETION save failed: {exception.Message}");
        }
    }

    /// <summary>AwardScreen non-adventure primary button [MAIN_MENU_BUTTON] -> Challenge page.</summary>
    private void AwardPrimaryPressed()
    {
        if (!_showAwardScreen || _exitRequested) return;
        PlayUiClick();
        GD.Print($"ZOMBIQUARIUM AWARD_BUTTON key=MAIN_MENU_BUTTON kind={(_awardGold ? "gold_sunflower" : "trophy")} -> minigames page");
        ReturnToMiniGames("award-main-menu");
    }

    private void ReturnToMiniGames(string source)
    {
        if (_exitRequested) return;
        _exitRequested = true;
        GD.Print($"ZOMBIQUARIUM RETURN source={source} page={MiniGameCatalog.PageId} tick={_sim.Tick}");
        ReleaseSceneAudio();
        if (_probeSuppressExit || _probe?.SuppressExit == true) return;
        ZombiquariumRoute.ReturnToMiniGamePage(source);
    }

    private void ReturnToMainMenuFromPause(string source)
    {
        if (_exitRequested) return;
        _exitRequested = true;
        GD.Print($"ZOMBIQUARIUM pause LEAVE_GAME source={source} -> MainMenu (no pending challenge page)");
        ReleaseSceneAudio();
        if (_probeSuppressExit || _probe?.SuppressExit == true) return;
        ChallengeMenuRoute.ClearPendingPage();
        GetTree().ChangeSceneToFile(ChallengeMenuRoute.MainMenuScenePath);
    }

    private void RestartLevel()
    {
        GD.Print($"ZOMBIQUARIUM try_again tick={_sim.Tick} -> restart");
        if (_probeSuppressExit || _probe?.SuppressExit == true) return;
        ReleaseSceneAudio();
        GetTree().ReloadCurrentScene();
    }

    /// <summary>Probe/test hook: force-enter pause without a real click.</summary>
    internal void ProbeTogglePause(bool paused) => TogglePause(paused);

    /// <summary>Probe/test hook: click through the same left-click dispatcher.</summary>
    internal void ProbeLeftClick(Vector2 p) { _pointer = p; HandleLeftClick(p); SyncViews(); }
    internal void ProbeRightClick(Vector2 p) { _pointer = p; HandleRightClick(p); }
    internal void ProbeEscape() => HandleEscape();
    internal void SetProbeSuppressExit(bool suppress) => _probeSuppressExit = suppress;
}
