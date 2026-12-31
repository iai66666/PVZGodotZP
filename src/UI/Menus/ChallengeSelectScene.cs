using System;
using System.Globalization;
using System.IO;
using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.18: destination of the original 1051 LawnApp::ShowChallengeScreen for a finished
/// Mini-Games / Puzzle / Survival level (CheckForGameEnd 1482-1529, AwardScreen::StartButtonPressed
/// 373-387). The original ChallengeScreen is constructed directly in SCENE_CHALLENGE: the
/// GameSelector (tombstone menu) is NOT constructed, so its anim_open rise and dirt_rise/grave
/// audio never play. This scene only mounts the same ChallengeMenuScreen page over its own
/// backdrop and starts MUSIC_TUNE_CHOOSE_YOUR_SEEDS (ChallengeScreen.cpp 156), like the source.
/// Back still behaves like DoBackToMain -> ShowGameSelector and opens the normal main menu.
/// </summary>
public partial class ChallengeSelectScene : Control
{
    public const string ChooseYourSeedsPath = "sounds/bgm/chooseyourseeds.ogg";
    public const double ChooseYourSeedsLoopOffsetSeconds = 3.598844;
    private StartupAssets? _assets;
    private ChallengeMenuScreen? _page;
    private AudioStreamPlayer? _music;
    private string _requestedPage = string.Empty;

    public string PageId => _page?.PageId ?? string.Empty;
    public bool PageOpen => _page != null && GodotObject.IsInstanceValid(_page) && _page.IsOpen;
    /// <summary>True only if a GameSelector (tombstone menu) node ever enters this scene tree.</summary>
    public bool TombstoneSelectorPresent => GetNodeOrNull("SelectorMenuScreen") != null || GetNodeOrNull("GameSelector") != null;
    public bool ChooseSeedsMusicPlaying => _music != null && GodotObject.IsInstanceValid(_music) && _music.Playing;
    public string MusicStreamPath { get; private set; } = string.Empty;
    public ChallengeMenuScreen? ActivePage => _page;

    public override void _Ready()
    {
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        WidescreenLayout.AttachContentRoot(this, allowOverflow: true);
        WidescreenBackdrop.Begin(this);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        ParseArgs();

        // v1.1.7 first-run: read-only; never create a save from a menu scene (placeholder language
        // comes from the CLI/OS locale when no local profile exists).
        var profile = UserProfileStore.CurrentOrNull() ?? new UserProfile
        {
            Name = "Player",
            Language = UserProfileStore.ResolveStartupLanguage(),
        };
        _assets = new StartupAssets();
        if (!_assets.Validate())
        {
            GD.PrintErr("CHALLENGE select: startup_slice validation failed");
            foreach (var error in _assets.Errors)
                GD.PrintErr("CHALLENGE select asset: " + error);
            return;
        }
        _assets.LoadLocalization(profile.Language);
        MenuAudio.Initialize(this, _assets.MenuLayer!);
        MenuSettings.ApplySavedFullScreen();
        // The title theme belongs to the tombstone GameSelector, which this flow never opens.
        StartupTransition.Instance?.StopMenuMusic();
        StartChooseYourSeedsMusic();

        var page = _requestedPage.Length > 0 ? _requestedPage : ChallengeMenuRoute.ConsumePendingPage() ?? string.Empty;
        page = ChallengeMenuCatalog.NormalizePage(page);
        if (page.Length == 0)
            page = ChallengeMenuCatalog.PageMinigames;
        _page = new ChallengeMenuScreen
        {
            Name = "ChallengeMenuScreen",
            Assets = _assets,
            Localization = _assets.Localization,
            Profile = profile,
            Page = page,
        };
        _page.Closed = OnPageClosed;
        AddChild(_page);
        GD.Print($"CHALLENGE select ready page={page} tombstoneSelector={TombstoneSelectorPresent} " +
                 $"music={(ChooseSeedsMusicPlaying ? "chooseyourseeds" : "none")} pid={System.Environment.ProcessId}");
    }

    private void ParseArgs()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--challenge-page=", StringComparison.OrdinalIgnoreCase))
                _requestedPage = raw["--challenge-page=".Length..].Trim();
        }
    }

    /// <summary>ChallengeScreen.cpp 156: mMusic-&gt;MakeSureMusicIsPlaying(MUSIC_TUNE_CHOOSE_YOUR_SEEDS).</summary>
    private void StartChooseYourSeedsMusic()
    {
        if (_assets == null)
            return;
        var path = Path.Combine(_assets.RootPath, ChooseYourSeedsPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            GD.PushWarning("CHALLENGE select: chooseyourseeds music missing: " + path);
            return;
        }
        try
        {
            var stream = AssetCache.LoadAudioCached(path);
            if (stream is AudioStreamOggVorbis ogg)
            {
                ogg.Loop = true;
                ogg.LoopOffset = ChooseYourSeedsLoopOffsetSeconds;
            }
            _music = new AudioStreamPlayer
            {
                Name = "ChooseYourSeedsMusic",
                Stream = stream,
                Bus = new StringName("Music"),
                VolumeDb = 0f,
            };
            AddChild(_music);
            _music.Play();
            MusicStreamPath = ChooseYourSeedsPath;
            GD.Print($"CHALLENGE select music track=chooseyourseeds loopOffset={ChooseYourSeedsLoopOffsetSeconds:F6} owner=ChallengeSelectScene");
        }
        catch (Exception exception)
        {
            GD.PushWarning("CHALLENGE select: chooseyourseeds music failed: " + exception.Message);
        }
    }

    private void StopChooseYourSeedsMusic()
    {
        if (_music != null && GodotObject.IsInstanceValid(_music))
            _music.Stop();
    }

    /// <summary>BACK = ChallengeScreen Back -&gt; KillChallengeScreen + DoBackToMain -&gt; ShowGameSelector.</summary>
    private void OnPageClosed()
    {
        _page = null;
        StopChooseYourSeedsMusic();
        GD.Print("CHALLENGE select back -> main menu (GameSelector)");
        if (IsInsideTree())
            GetTree().ChangeSceneToFile(ChallengeMenuRoute.MainMenuScenePath);
    }
}