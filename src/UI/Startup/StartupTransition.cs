using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Persistent startup/level transition owner (autoload).
///
/// Fixed interface:
///   StartupTransition.Instance.RequestBattle(string levelId)
///   StartupTransition.Instance.NotifyBattleReady()
///
/// Battle entries go to the unified LevelScene. First-time-adventure 1-1 first
/// enters its own special playable 1-0 scene (Intro10Scene, with the measured
/// presents/logo/board3 cutscene). Existing profiles / saved games skip 1-0 and
/// go straight to LevelScene; other levels keep the generic fade. The old
/// BattleScene scene no longer exists.
/// </summary>
public partial class StartupTransition : CanvasLayer
{
    public static StartupTransition? Instance { get; private set; }
    public const string Intro10ScenePath = "res://src/Scenes/Intro10Scene.tscn";

    // TODO(reference): replace with the measured 1-0/level transition timing.
    private const float FadeOutSeconds = 0.5f;
    private const float FadeInSeconds = 0.5f;
    private const float AutoDetectDelaySeconds = 0.25f;
    private const float AutoDetectTimeoutSeconds = 8f;

    private enum Phase
    {
        Idle,
        Intro,
        FadingOut,
        WaitingForBattle,
        FadingIn,
    }

    private ColorRect _fade = null!;
    private StartupAssets? _introAssets;
    private bool _intro10PlayedThisSession;
    private AudioStreamPlayer? _menuMusic;
    private Tween? _tween;
    private Phase _phase = Phase.Idle;
    private string? _pendingLevelId;
    private float _waitElapsed;
    private bool _notified;

    public bool IsTransitioning => _phase != Phase.Idle;
    public string? PendingLevelId => _pendingLevelId;
    public string PlayerName { get; set; } = "Player";

    /// <summary>
    /// Kept for the legacy StartupIntroOverlay contract; the playable 1-0 route uses Intro10Scene.
    /// </summary>
    public bool UseLevelSceneStreetHandoff { get; set; }

    public override void _Ready()
    {
        Instance = this;
        Layer = 100;
        ProcessMode = ProcessModeEnum.Always;
        _fade = new ColorRect
        {
            Name = "Fade",
            Color = new Color(0f, 0f, 0f, 0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_fade);
        ResizeFade();
        GetViewport().SizeChanged += ResizeFade;
        GD.Print("STARTUP transition ready (autoload)");
    }

    /// <summary>Starts/continues the title theme on the Music bus (survives title -> main menu).</summary>
    public void EnsureMenuMusic(AudioStream? stream)
    {
        if (stream == null)
            return;
        // Title -> main menu reuses the same tune; do not restart it for a new stream instance.
        if (_menuMusic != null && _menuMusic.Playing)
            return;
        if (_menuMusic == null)
        {
            _menuMusic = new AudioStreamPlayer
            {
                Name = "TitleTheme",
                Bus = new StringName("Music"),
                VolumeDb = 0f,
            };
            AddChild(_menuMusic);
        }
        if (_menuMusic.Stream != stream)
        {
            if (stream is AudioStreamOggVorbis ogg)
                ogg.Loop = true;
            _menuMusic.Stream = stream;
            _menuMusic.Play();
            GD.Print("STARTUP title theme playing on Music bus");
        }
        else if (!_menuMusic.Playing)
        {
            _menuMusic.Play();
        }
    }

    public void StopMenuMusic()
    {
        if (_menuMusic == null)
            return;
        _menuMusic.Stop();
    }

    /// <summary>Reuses the menu's validated startup assets for the 1-0 intro.</summary>
    public void PreloadIntro(StartupAssets assets)
    {
        if (_introAssets != null || !assets.IsValid)
            return;
        _introAssets = assets;
        GD.Print("STARTUP intro assets preloaded from main menu");
    }

    /// <summary>
    /// Adventure entry: first-time profile at level 1 with no resume enters the special
    /// playable 1-0 first; every other entry skips 1-0 and goes straight to LevelScene.
    /// </summary>
    public void RequestBattle(string levelId)
    {
        if (_phase != Phase.Idle)
        {
            GD.Print($"STARTUP RequestBattle ignored: transition already {_phase}");
            return;
        }
        _pendingLevelId = levelId;
        UseLevelSceneStreetHandoff = false;
        _notified = false;
        StopMenuMusic();
        StopGroupMusic("startup_music");
        if (levelId == "1-1" && ShouldPlayIntro10(levelId))
        {
            StartPlayableIntro10();
            return;
        }
        _tween?.Kill();
        _fade.Visible = true;
        _fade.MouseFilter = Control.MouseFilterEnum.Stop;
        _fade.Color = new Color(0f, 0f, 0f, 0f);
        _phase = Phase.FadingOut;
        GD.Print($"STARTUP RequestBattle levelId={levelId} fadeOut={FadeOutSeconds:F2}s skip1-0={levelId == "1-1"} intro10Played={_intro10PlayedThisSession}");
        _tween = CreateTween();
        _tween.TweenProperty(_fade, "color", new Color(0f, 0f, 0f, 1f), FadeOutSeconds);
        _tween.TweenCallback(Callable.From(OnFadeOutComplete));
    }

    private void StopGroupMusic(string group)
    {
        foreach (var node in GetTree().GetNodesInGroup(group))
        {
            if (node is AudioStreamPlayer player)
            {
                player.Stop();
                player.QueueFree();
            }
        }
    }

    /// <summary>
    /// Original GameSelector::Update rule: GAMEMODE_INTRO runs only for a first-time
    /// adventure profile at level 1 with no adventure save. Our UserProfile maps that
    /// to Level=1, adventure not finished, and no valid mid-level resume slot (read via
    /// UserProfileStore.LoadMidlevelResume without consuming it).
    /// Explicit non-1-1 targets never play 1-0. Once completed this session the route is
    /// skipped so the 1-0 -> 1-1 hand-off cannot loop.
    /// </summary>
    public bool ShouldPlayIntro10(string? levelId = "1-1")
    {
        if (!string.IsNullOrEmpty(levelId) && !string.Equals(levelId, "1-1", StringComparison.Ordinal))
            return false;
        if (_intro10PlayedThisSession)
            return false;
        try
        {
            var profile = UserProfileStore.FindProfile(PlayerName) ?? UserProfileStore.GetCurrentProfile();
            if (profile == null)
                return false;
            // Read-only resume query (level-r15): never consumes or mutates the slot here.
            var resume = UserProfileStore.LoadMidlevelResume(profile);
            var savedResume = resume != null;
            var firstTime = profile.Level <= 1 && !profile.AdventureFinished && !savedResume;
            GD.Print($"STARTUP 1-0 gate profile={profile.Name} level={profile.Level} unlocks={profile.Unlocks?.Count ?? 0} " +
                     $"adventureFinished={profile.AdventureFinished} resume={savedResume} resumeLevel={resume?.LevelId ?? "-"} firstTime={firstTime}");
            return firstTime;
        }
        catch (Exception exception)
        {
            GD.PushWarning("STARTUP 1-0 gate failed to read profile: " + exception.Message);
            return false;
        }
    }

    private void StartPlayableIntro10()
    {
        _tween?.Kill();
        _fade.Visible = false;
        _fade.MouseFilter = Control.MouseFilterEnum.Ignore;
        _phase = Phase.Idle;
        UseLevelSceneStreetHandoff = false;
        GD.Print($"STARTUP RequestBattle levelId={_pendingLevelId} -> playable 1-0 Intro10Scene player={PlayerName} " +
                 "(fresh adventure; no overlay on menu)");
        var error = GetTree().ChangeSceneToFile(Intro10ScenePath);
        if (error != Error.Ok)
        {
            GD.PrintErr($"STARTUP 1-0 failed to open {Intro10ScenePath}: {error}");
            _pendingLevelId = null;
        }
    }

    /// <summary>
    /// Called by Intro10Scene when the player continues (or the auto-demo ends).
    /// Marks 1-0 as played for this session, then hands the pending 1-1 to LevelScene
    /// through the normal fade path. It deliberately does not touch profile progress:
    /// only clearing 1-1 persists the ordinal to 2 (LevelScene award flow).
    /// </summary>
    public void CompleteIntro10(string? nextLevelId = "1-1")
    {
        _intro10PlayedThisSession = true;
        var next = string.IsNullOrWhiteSpace(nextLevelId) ? "1-1" : nextLevelId!;
        GD.Print($"STARTUP 1-0 playable complete -> RequestBattle({next}) (skip 1-0; LevelScene owns 1-1)");
        RequestBattle(next);
    }

    /// <summary>LevelScene calls this once its first frame is ready.</summary>
    public void NotifyBattleReady()
    {
        if (_phase != Phase.WaitingForBattle && _phase != Phase.FadingOut)
        {
            GD.Print($"STARTUP NotifyBattleReady ignored: phase={_phase}");
            return;
        }
        _notified = true;
        _phase = Phase.FadingIn;
        GD.Print($"STARTUP NotifyBattleReady levelId={_pendingLevelId ?? "?"} fadeIn={FadeInSeconds:F2}s");
        _tween?.Kill();
        _tween = CreateTween();
        _tween.TweenProperty(_fade, "color", new Color(0f, 0f, 0f, 0f), FadeInSeconds);
        _tween.TweenCallback(Callable.From(OnFadeInComplete));
    }

    /// <summary>For the battle owner: consume the level requested by the menu.</summary>
    public static string? ConsumePendingLevelId()
    {
        if (Instance == null)
            return null;
        var value = Instance._pendingLevelId;
        Instance._pendingLevelId = null;
        return value;
    }

    public override void _Process(double delta)
    {
        StartupFrameCapture.Tick(this, delta);
        if (_phase != Phase.WaitingForBattle)
            return;
        _waitElapsed += (float)delta;
        var scene = GetTree().CurrentScene;
        if (scene != null && scene.Name == "LevelScene")
        {
            if (!_notified && _waitElapsed >= AutoDetectDelaySeconds)
            {
                GD.Print("STARTUP LevelScene detected without NotifyBattleReady; fading in (interface warning)");
                NotifyBattleReady();
            }
            return;
        }
        if (_waitElapsed > AutoDetectTimeoutSeconds)
        {
            GD.PrintErr($"STARTUP failed to reach LevelScene within {AutoDetectTimeoutSeconds:F1}s; hiding fade");
            _phase = Phase.FadingIn;
            _tween?.Kill();
            _tween = CreateTween();
            _tween.TweenProperty(_fade, "color", new Color(0f, 0f, 0f, 0f), FadeInSeconds);
            _tween.TweenCallback(Callable.From(OnFadeInComplete));
        }
    }

    private void OnFadeOutComplete()
    {
        if (!IsInsideTree())
            return;
        _phase = Phase.WaitingForBattle;
        _waitElapsed = 0f;
        GD.Print($"STARTUP changing scene to {LevelSceneRoute.ScenePath}");
        GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
    }

    private void OnFadeInComplete()
    {
        _fade.Visible = false;
        _fade.MouseFilter = Control.MouseFilterEnum.Ignore;
        _phase = Phase.Idle;
        GD.Print("STARTUP transition idle");
    }

    private void ResizeFade()
    {
        if (!GodotObject.IsInstanceValid(_fade))
            return;
        var size = GetViewport().GetVisibleRect().Size;
        _fade.Position = Vector2.Zero;
        _fade.Size = size;
    }
}
