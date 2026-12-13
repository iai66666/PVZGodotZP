using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// Persistent startup/level transition owner (autoload).
///
/// Fixed interface agreed with the battle owner:
///   StartupTransition.Instance.RequestBattle(string levelId)
///   StartupTransition.Instance.NotifyBattleReady()
///
/// BattleScene is intentionally untouched. The optional static
/// ConsumePendingLevelId() is available for the battle owner to adopt; the
/// transition fades back in either when NotifyBattleReady() is called or when
/// the BattleScene is detected after a short safety delay (logged, not silent).
/// 1-1 uses the measured clean-reference 1-0 overlay (22.9s) before BattleScene;
/// other levels keep the generic fade. No BattleScene changes are required.
/// </summary>
public partial class StartupTransition : CanvasLayer
{
    public static StartupTransition? Instance { get; private set; }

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
    private StartupIntroOverlay? _intro;
    private bool _introUsed;
    private AudioStreamPlayer? _menuMusic;
    private Tween? _tween;
    private Phase _phase = Phase.Idle;
    private string? _pendingLevelId;
    private float _waitElapsed;
    private bool _notified;

    public bool IsTransitioning => _phase != Phase.Idle;
    public string? PendingLevelId => _pendingLevelId;
    public string PlayerName { get; set; } = "Player";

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

    /// <summary>Starts the measured 1-0 intro or the generic fade to BattleScene.</summary>
    public void RequestBattle(string levelId)
    {
        if (_phase != Phase.Idle)
        {
            GD.Print($"STARTUP RequestBattle ignored: transition already {_phase}");
            return;
        }
        _pendingLevelId = levelId;
        _notified = false;
        StopMenuMusic();
        StopGroupMusic("startup_music");
        if (levelId == "1-1")
        {
            StartIntro();
            return;
        }
        _tween?.Kill();
        _fade.Visible = true;
        _fade.MouseFilter = Control.MouseFilterEnum.Stop;
        _fade.Color = new Color(0f, 0f, 0f, 0f);
        _phase = Phase.FadingOut;
        GD.Print($"STARTUP RequestBattle levelId={levelId} fadeOut={FadeOutSeconds:F2}s");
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

    private void StartIntro()
    {
        var assets = _introAssets;
        if (assets == null)
        {
            assets = new StartupAssets();
            if (!assets.Validate())
            {
                GD.PrintErr("STARTUP 1-0 intro assets invalid; not falling back");
                foreach (var error in assets.Errors)
                    GD.PrintErr("STARTUP 1-0 asset: " + error);
                _phase = Phase.Idle;
                return;
            }
            _introAssets = assets;
        }
        _introUsed = true;
        _phase = Phase.Intro;
        _fade.Visible = false;
        _fade.MouseFilter = Control.MouseFilterEnum.Ignore;
        _intro = new StartupIntroOverlay
        {
            Name = "StartupIntro",
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
        };
        _intro.Initialize(assets, PlayerName);
        _intro.Completed = OnIntroComplete;
        AddChild(_intro);
        GD.Print($"STARTUP 1-0 intro start levelId={_pendingLevelId} player={PlayerName}");
    }

    private void OnIntroComplete()
    {
        if (!IsInsideTree())
            return;
        var overlay = _intro;
        _intro = null;
        _phase = Phase.WaitingForBattle;
        _waitElapsed = 0f;
        GD.Print("STARTUP 1-0 done -> res://src/Scenes/BattleScene.tscn");
        GetTree().ChangeSceneToFile("res://src/Scenes/BattleScene.tscn");
        overlay?.QueueFree();
    }

    /// <summary>BattleScene calls this once its first frame is ready.</summary>
    public void NotifyBattleReady()
    {
        if (_phase != Phase.WaitingForBattle && _phase != Phase.FadingOut)
        {
            GD.Print($"STARTUP NotifyBattleReady ignored: phase={_phase}");
            return;
        }
        _notified = true;
        if (_introUsed)
        {
            _fade.Visible = false;
            _fade.MouseFilter = Control.MouseFilterEnum.Ignore;
            _phase = Phase.Idle;
            GD.Print($"STARTUP NotifyBattleReady levelId={_pendingLevelId ?? "?"} (1-0 hand-off, no fade)");
            return;
        }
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
        if (scene != null && scene.Name == "BattleScene")
        {
            if (!_notified && _waitElapsed >= AutoDetectDelaySeconds)
            {
                GD.Print("STARTUP BattleScene detected without NotifyBattleReady; fading in (interface warning)");
                NotifyBattleReady();
            }
            return;
        }
        if (_waitElapsed > AutoDetectTimeoutSeconds)
        {
            GD.PrintErr($"STARTUP failed to reach BattleScene within {AutoDetectTimeoutSeconds:F1}s; hiding fade");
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
        GD.Print("STARTUP changing scene to res://src/Scenes/BattleScene.tscn");
        GetTree().ChangeSceneToFile("res://src/Scenes/BattleScene.tscn");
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