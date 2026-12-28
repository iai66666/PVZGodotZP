using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    // ------------------------------------------------------------------ tutorial (A08-A14)

    private int _daveMessageIndex = -1;
    private string _daveText = string.Empty;
    private ReanimPlayer? _davePlayer;
    private ReanimPlayer? _daveBlink;
    private bool _daveBlinkAttached;
    private int _daveNextBlinkTick = 160;
    private string _daveMouthSymbol = string.Empty;
    // CrazyDaveTalkMessage / CrazyDaveTalkIndex voice channel: FOLEY_CRAZY_DAVE_* (no pitch,
    // 0 dB; 3-variant families without immediate repeat via the project's DaveVoicePicker).
    private AudioStreamPlayer? _daveVoicePlayer;
    private DaveVoicePicker? _daveVoicePicker;
    private string _daveVoiceFile = string.Empty;
    internal string ProbeDaveVoiceFile => _daveVoiceFile;

    public int DaveMessageIndex => _daveMessageIndex;
    public bool DaveSpeaking => _daveMessageIndex >= 0;
    public string DaveText => _daveText;
    public bool TutorialArrowWatering => _tutorialArrowWatering;
    public string AdviceKey => _adviceKey;

    private void BeginTutorial()
    {
        if (!_tutorialMode) return;
        _tutorialState = ZenTutorialState.Off;
        _tutorialArrowWatering = false;
        _daveMessageIndex = 2100;
        _daveText = _strings.Get("CRAZY_DAVE_2100");
        // CrazyDaveEnter: the real portrait behind the speech bubble (LevelScene puts the
        // same CrazyDave reanim at content (0,0)).
        EnsureDaveActor();
        PlayDaveLine(_daveText); // CrazyDaveTalkIndex(2100) -> CrazyDaveTalkMessage -> FOLEY_CRAZY_DAVE_*
        GD.Print("ZEN tutorial begin menuLabel=CONTINUE menuHidden=true storeHidden=true daveIndex=2100 state=0");
    }

    /// <summary>LawnApp::CrazyDaveTalkMessage voice selection (LawnApp.cpp 2544-2785).
    /// The Zen tutorial lines 2100..2104 and the sell line 1700 contain no {NO_SOUND}; they
    /// speak via FOLEY_CRAZY_DAVE_SHORT/LONG/EXTRA_LONG. Pitch and per-type gain are 0.</summary>
    private void PlayDaveLine(string rawMessage)
    {
        if (string.IsNullOrEmpty(rawMessage)) return;
        var style = DaveRules.Classify(rawMessage, IsChinese);
        if (style.Voice is not { } family) return;
        _daveVoicePicker ??= new DaveVoicePicker(unchecked(0xD0E5EEDu ^ (uint)(_profile?.Id ?? 0) * 0x9E3779B9u));
        var file = _daveVoicePicker.Pick(family);
        if (string.IsNullOrEmpty(file)) return;
        var stream = _assets.Sound(file);
        if (stream == null) return;
        if (_daveVoicePlayer == null || !GodotObject.IsInstanceValid(_daveVoicePlayer))
        {
            _daveVoicePlayer = new AudioStreamPlayer { Name = "ZenDaveVoice", Bus = "Sfx", ProcessMode = ProcessModeEnum.Always };
            AddChild(_daveVoicePlayer);
        }
        _daveVoicePlayer.Stream = stream;
        _daveVoicePlayer.VolumeDb = 0f;
        _daveVoicePlayer.PitchScale = 1f;
        _daveVoicePlayer.Play();
        _daveVoiceFile = file;
        GD.Print($"ZEN dave voice family={family} file={file} volDb=0 pitch=1.0 animClass={style.Animation} noClick={style.NoClick}");
    }

    /// <summary>CrazyDaveStopSound (LawnApp.cpp:2536-2542 + CrazyDaveLeave/Die).</summary>
    private void StopDaveVoice()
    {
        if (_daveVoicePlayer != null && GodotObject.IsInstanceValid(_daveVoicePlayer) && _daveVoicePlayer.Playing)
            _daveVoicePlayer.Stop();
        _daveVoiceFile = string.Empty;
    }

    /// <summary>CrazyDaveEnter: create the real CrazyDave portrait (+blink reanim). Used by the
    /// tutorial 2100 dialog AND by MouseDownWithMoneySign (DIALOG_ZEN_SELL, CrazyDaveEnter when
    /// CRAZY_DAVE_OFF), where Dave speaks CRAZY_DAVE_1700 while the dialog is open.</summary>
    private void EnsureDaveActor()
    {
        if (_davePlayer != null) return;
        var daveDef = _assets.Reanim("CrazyDave");
        if (daveDef == null) return;
        // LawnApp::DrawCrazyDave: the bubble is drawn first, then Dave's reanim ON TOP.
        // Top HUD is z2200, so the portrait is z2100 (above bubble, below advice/cursor).
        var player = new ReanimPlayer { Name = "ZenCrazyDave", Position = Vector2.Zero, ZIndex = 2100 };
        _entityLayer.AddChild(player);
        var anim = daveDef.FindAnimation("anim_enter") != null ? "anim_enter" : (daveDef.FirstAnimation?.Name ?? "anim_idle");
        player.Configure(daveDef, anim, loop: false, speed: 24f / MathF.Max(1f, daveDef.Fps));
        _davePlayer = player;
        if (daveDef.FindAnimation("anim_blink") != null)
        {
            var blink = new ReanimPlayer { Name = "ZenCrazyDaveBlink", AutoAdvance = true, Visible = false };
            _entityLayer.AddChild(blink);
            blink.Configure(daveDef, "anim_blink", loop: false, speed: 15f / MathF.Max(1f, daveDef.Fps));
            _daveBlink = blink;
        }
    }

    /// <summary>ZenGarden::ShowTutorialArrowOnWateringCan (Z:2070-2077).</summary>
    private void ShowTutorialArrowOnWateringCan()
    {
        _tutorialArrowWatering = true;
        ShowAdvice("ADVICE_ZEN_GARDEN_PICK_UP_WATER", ticks: 1500); // ZEN_GARDEN_LONG
        _tutorialState = ZenTutorialState.PickUpWater;
        GD.Print("ZEN tutorial state=22 PICKUP_WATER arrow=true advice=ADVICE_ZEN_GARDEN_PICK_UP_WATER");
    }

    /// <summary>ZenGarden::AdvanceCrazyDaveDialog (Z:2080-2109): 2100..2104 lines; 2102 gifts
    /// two Marigold sprouts when no plant exists; the click on 2104 shows the watering arrow
    /// and then Dave leaves.</summary>
    private void AdvanceDaveDialogue()
    {
        if (_daveMessageIndex < 0) return;
        if (_daveMessageIndex == 2104) ShowTutorialArrowOnWateringCan();
        _daveMessageIndex++;
        if (_daveMessageIndex > 2104)
        {
            StopDaveVoice(); // CrazyDaveLeave -> CrazyDaveStopSound
            _daveMessageIndex = -1;
            _daveText = string.Empty;
            GD.Print("ZEN dave leave");
            return;
        }
        _daveText = _strings.Get($"CRAZY_DAVE_{_daveMessageIndex}");
        PlayDaveLine(_daveText);
        GD.Print($"ZEN dave index={_daveMessageIndex}");
        if (_daveMessageIndex == 2102 && ZenGardenAccessRules.NumPottedPlants(_profile) == 0)
            GiftTutorialMarigolds();
    }

    private void GiftTutorialMarigolds()
    {
        var state = ZenGardenProfiles.EnsureState(_profile);
        for (var i = 0; i < 2; i++)
        {
            var spec = ZenGardenRules.CreatePotted("MARIGOLD", _rng);
            spec.DrawVariation = (DrawVariation)(2 + _rng.NextBelow(11)); // MARIGOLD_WHITE..LIGHT_GREEN
            spec.FeedingsPerGrow = 3;
            var index = ZenGardenRules.AddPottedPlantToMain(state, spec, _rng, daveSpeaking: _daveMessageIndex >= 0);
            // ZenGarden::AddPottedPlant (Z:383-403): when the garden board exists and the store
            // dialog is closed, PlacePottedPlant -> Board::DoPlantingEffects (greenhouse ceramic).
            // The second 100 Hz tick-identical gift is normally guarded (FOLEY_CERAMIC type 92).
            if (index >= 0) PlayZenPlantingEffects();
            GD.Print($"ZEN tutorial marigold gift index={index} seed={spec.Seed} variation={spec.DrawVariation} " +
                     $"feedings=3 facingLeft={spec.FacingLeft}");
        }
        Persist();
        RebuildViews();
    }

    /// <summary>MustRun before the first tutorial tick: the player's saved ZenGarden state is
    /// the single truth. Called from _Ready when the launch request carries tutorial=true.</summary>
    private void CompleteTutorialMenuStep()
    {
        _tutorialState = ZenTutorialState.Completed;
        _tutorialArrowWatering = false;
        ShowAdvice("ADVICE_ZEN_GARDEN_CONTINUE_ADVENTURE", ticks: 500); // HINT_TALL_FAST
        GD.Print("ZEN tutorial state=27 COMPLETED menu enabled label=CONTINUE");
    }

    // ------------------------------------------------------------------ store session (A12/A13)

    private StoreScreenOverlay? _zenStoreOverlay;

    public bool HasStoreOverlay => _zenStoreOverlay != null && GodotObject.IsInstanceValid(_zenStoreOverlay);
    public StoreScreenOverlay? StoreOverlay => HasStoreOverlay ? _zenStoreOverlay : null;

    private bool StoreButtonUsable =>
        !_storeOpen && !_exitRequested &&
        (!_tutorialMode || _tutorialState is ZenTutorialState.VisitStore or ZenTutorialState.FertilizePlants or ZenTutorialState.Completed);

    private bool MenuButtonVisible => !_tutorialMode || _tutorialState == ZenTutorialState.Completed;
    private bool StoreButtonVisible => !_tutorialMode || _tutorialState is ZenTutorialState.VisitStore or ZenTutorialState.FertilizePlants or ZenTutorialState.Completed;

    internal void OpenZenStore()
    {
        if (_storeOpen || _exitRequested || _zenStoreOverlay != null)
            return;
        if (!StoreButtonUsable) return;
        if (_tutorialMode && _tutorialState == ZenTutorialState.VisitStore && _daveMessageIndex >= 0)
            return;
        _storeOpen = true;
        _cursorTool = null;
        _gloveIndex = -1;
        LeaveGarden();
        var tutorialStore = _tutorialMode && _tutorialState == ZenTutorialState.VisitStore;
        var overlay = new StoreScreenOverlay
        {
            Name = "ZenStoreOverlay",
            Assets = _assets,
            Localization = _loc,
            Profile = _profile,
            OpenedFromZen = true,
            ZenTutorialIntro = tutorialStore,
            InitialPageId = "ZEN1",
            IntroDialogue = false,
        };
        overlay.Closed = () => OnZenStoreClosed(overlay, tutorialStore);
        AddChild(overlay);
        _zenStoreOverlay = overlay;
        // StoreScreen::Update (StoreScreen.cpp:636-638): MakeSureMusicIsPlaying(CRAZY_DAVE_MAIN_THEME).
        // The shared overlay only owns music for its intro mode; Zen always opens the store this way.
        var director = AudioDirector.Instance;
        if (director != null && !string.Equals(director.CurrentMusic?.Track, "crazy_dave", StringComparison.OrdinalIgnoreCase))
        {
            director.PlayMusicWithFadeIn("crazy_dave", 0.0, 0f, 0.15f, 0.15f, 0.0);
            GD.Print($"ZEN store music track=crazy_dave (was zen_garden) transition=0.15s");
        }
        GD.Print($"ZEN store open tutorial={tutorialStore} state={(int)_tutorialState} page={overlay.Page} pageId={overlay.InitialPageId}");
        RefreshLayers();
    }

    private void OnZenStoreClosed(StoreScreenOverlay overlay, bool tutorialStore)
    {
        if (ReferenceEquals(_zenStoreOverlay, overlay)) _zenStoreOverlay = null;
        _storeOpen = false;
        if (!GodotObject.IsInstanceValid(this) || _exitRequested || !IsInsideTree()) return;
        if (overlay.GoToTreeNow)
        {
            GD.Print("ZEN store closed -> GoToTreeNow -> TOW");
            ZenGardenRouter.EnterTreeOfWisdom(_profile.Name, fromZen: true, source: "zen_store");
            return;
        }
        // The overlay writes the SAME Profile instance and saves; Save() reflects normalized
        // data back, so the latest Purchases/plants are already on _profile.
        _restoreZenMusicFrames = 2;
        RebuildViews();
        AddStinky();
        if (tutorialStore && _tutorialState == ZenTutorialState.VisitStore)
        {
            ShowAdvice("ADVICE_ZEN_GARDEN_FERTILIZE", ticks: 1500); // ZEN_GARDEN_LONG
            _tutorialState = ZenTutorialState.FertilizePlants;
            GD.Print("ZEN tutorial state=26 FERTILIZE_PLANTS after store");
        }
        RefreshLayers();
        GD.Print($"ZEN store closed tutorialStore={tutorialStore} plants={Plants?.Count ?? 0} " +
                 $"fertilizer={ZenInventoryView.Read(_profile.StorePurchases).FertilizerCharges} state={(int)_tutorialState}");
    }

    // ------------------------------------------------------------------ menu button

    /// <summary>Board menu button: tutorial: hidden until COMPLETED, then label CONTINUE and
    /// FinishZenGardenToturial -> adventure; normal Zen: KillBoard -> main menu.</summary>
    internal void OnZenMenuPressed()
    {
        if (_exitRequested) return;
        if (!MenuButtonVisible || _zenFading) return;
        if (_daveMessageIndex >= 0) return;
        // Board.cpp:4402-4405: menu button mouse down plays SOUND_GRAVEBUTTON on this button.
        PlaySfx("gravebutton.ogg");
        StopDaveVoice();
        _exitRequested = true;
        LeaveGarden();
        ClearAdvice();
        if (_tutorialMode)
        {
            var ordinal = Mathf.Clamp(_profile.Level, 1, 50);
            var levelId = $"{(ordinal - 1) / 10 + 1}-{(ordinal - 1) % 10 + 1}";
            GD.Print($"ZEN tutorial complete -> FinishZenGardenToturial result=WON adventure level={levelId}");
            if (StartupTransition.Instance != null)
                StartupTransition.Instance.RequestBattle(levelId);
            else
                GetTree().ChangeSceneToFile(LevelSceneRoute.ScenePath);
        }
        else
        {
            GD.Print("ZEN menu -> DoBackToMain");
            ZenGardenRouter.ReturnToMainMenu(_profile.Name);
        }
    }

    /// <summary>Called from ApplyFeedingTool after a fertilizer application in tutorial 26.</summary>
    private void TutorialAfterFertilizerTool()
    {
        if (!_tutorialMode || _tutorialState != ZenTutorialState.FertilizePlants) return;
        if (ZenGardenRules.AllPlantsHaveBeenFertilized(State))
        {
            CompleteTutorialMenuStep();
            Persist();
        }
        else if (ZenStoreIds.GetRaw(_profile.StorePurchases, ZenStoreIds.Fertilizer) == ZenStoreIds.PurchaseCountOffset)
        {
            _profile.StorePurchases[ZenStoreIds.Fertilizer] = ZenStoreIds.PurchaseCountOffset + 5;
            ShowAdvice("ADVICE_ZEN_GARDEN_NEED_MORE_FERTILIZER", ticks: 500); // HINT_TALL_FAST
            Persist();
            GD.Print("ZEN tutorial fertilizer refill 1000->1005");
        }
    }

    /// <summary>CrazyDave mouth override (Dave_mouths track) from the current line and the
    /// original second-reanim blink (anim_blink attached inline at Dave_head, Dave_eye hidden)
    /// exactly like LevelScene's Dave presentation.</summary>
    private void UpdateDaveFace()
    {
        if (_davePlayer == null || !GodotObject.IsInstanceValid(_davePlayer)) return;
        var talking = _daveMessageIndex >= 0 || _sellDialogOpen;
        var mouthText = _daveMessageIndex >= 0 ? _daveText : _sellDaveText;
        var symbol = talking ? DaveRules.MouthSymbol(mouthText) : string.Empty;
        if (!string.Equals(symbol, _daveMouthSymbol, StringComparison.Ordinal))
        {
            _daveMouthSymbol = symbol;
            if (symbol.Length == 0) _davePlayer.ClearTrackImageOverride("Dave_mouths");
            else _davePlayer.SetTrackImageOverride("Dave_mouths", symbol);
        }
        if (_daveBlink == null || !GodotObject.IsInstanceValid(_daveBlink)) return;
        if (!talking)
        {
            DetachDaveBlink();
            return;
        }
        if (!_daveBlinkAttached && _sessionTick >= _daveNextBlinkTick)
        {
            _daveNextBlinkTick = _sessionTick + 180 + _rng.NextBelow(200);
            _davePlayer.HiddenTracks.Add("Dave_eye");
            if (_davePlayer.AttachInline(_daveBlink, "Dave_head"))
            {
                _daveBlinkAttached = true;
                _daveBlink.Visible = true;
                _daveBlink.OverlayTransform = _davePlayer.GetAttachOverlayTransform("Dave_head");
                _daveBlink.Play("anim_blink", loop: false, speed: 15f / MathF.Max(1f, _davePlayer.Definition?.Fps ?? 24f));
            }
            else _davePlayer.HiddenTracks.Remove("Dave_eye");
        }
        else if (_daveBlinkAttached && _daveBlink.IsFinished)
        {
            DetachDaveBlink();
        }
    }

    private void DetachDaveBlink()
    {
        if (!_daveBlinkAttached || _davePlayer == null || _daveBlink == null) return;
        _daveBlinkAttached = false;
        _davePlayer.DetachInline(_daveBlink);
        _daveBlink.Visible = false;
        _davePlayer.HiddenTracks.Remove("Dave_eye");
        _davePlayer.QueueRedraw();
    }
}
