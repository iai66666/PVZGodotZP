using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r137: StoreScreen intro dialogue. Source: StoreScreen.cpp SetupForIntro(301) / Update /
/// AdvanceCrazyDaveDialog / SetBubbleText + LawnApp.cpp CrazyDaveEnter / CrazyDaveTalkMessage /
/// AdvanceCrazyDaveText / CrazyDaveStopTalking / UpdateCrazyDave / DrawCrazyDave + AwardScreen.cpp
/// StartButtonPressed (aLevel==25 Continue -> ShowStoreScreen()->SetupForIntro(301)).
///
/// Flow restored only when the store is opened by the AwardScreen:
///   hatch closed, buttons disabled, back label STORE_NEXT_LEVEL_BUTTON, Dave plays anim_enter @24fps;
///   entering done -> idle, store clock starts, first tick sets bubble 301 (click-to-continue);
///   any click/Space/Return advances 301 -> 302 -> 303 -> 304; reaching 303 opens the hatch
///   (mHatchTimer=150, mHatchOpen=true, hatchback_open.ogg); while the timer runs buttons stay
///   disabled, at 0 EnableButtons(true); after 304 there is no CRAZY_DAVE_305, so Dave stops
///   talking (idle anim, mouth closed), bubble closes, and buttons unlock when the timer is done.
/// Main-menu openings never call SetupForIntro and keep the original no-dialogue store.
/// </summary>
public partial class StoreScreenOverlay
{
    /// <summary>Set by the AwardScreen store entry (LevelScene.TriggerAwardStore) before AddChild.</summary>
    public bool IntroDialogue { get; set; }
    /// <summary>r141: StoreScreen::SetupForIntro(theDialogIndex). Default 301 = AwardScreen aLevel 25
    /// car-key store (CRAZY_DAVE_301..304). The taco store uses 601 (CRAZY_DAVE_601..606); the
    /// GameSelector taco entry and the AwardScreen CONTINUE both pass the same Reward-derived index.</summary>
    public int IntroDialogIndex { get; set; } = 301;
    public bool IntroMode => _introMode;
    public bool HatchOpen => _hatchOpen;
    public bool IntroHatchClosed => _introMode && !_hatchOpen && _hatchTicks == 0;
    public bool BubbleClickToContinue => _bubbleClickToContinue;
    public bool DaveBubbleVisible => _daveMessageIndex >= 0 && !string.IsNullOrEmpty(_daveMessageRaw) && _davePhase != DavePhase.Off;
    public int DaveMessageIndex => _daveMessageIndex;
    public int DaveBubbleCountDown => _bubbleCountDown;
    public int AmbientSpeechCountDown => _ambientSpeechCountDown;
    public int PreviousAmbientSpeechIndex => _previousAmbientSpeechIndex;
    public string DaveLastVoiceFile => _daveVoiceFile;
    public string DaveMessageRaw => _daveMessageRaw;
    public string StoreDavePhase => _davePhase.ToString();
    public string StoreDaveAnimation => _daveAnim;
    public bool StoreDaveAnimationLoop => _daveAnimLoop;
    public string StoreDaveMouthSymbol => _daveMouthCurrent;
    public bool StoreDaveBlinkActive => _daveBlinkAttached;
    public bool StoreDaveButtonsLocked => _buttonsLocked;
    public int StoreDaveVoiceSerial => _daveVoiceSerial;
    public string StoreDaveVoiceFile => _daveVoiceFile;
    public bool StoreDaveVoicePlaying => _daveVoicePlayer is { Playing: true };
    public IReadOnlyList<string> StoreDaveDialogueTrace => _dialogueTrace;
    internal Rect2 StoreDaveBubbleLastDrawRect { get; private set; }

    private const float StoreDaveOffsetX = -42f;
    private const float StoreDaveOffsetY = 68f;
    // DrawCrazyDave uses IMAGE_STORE_SPEECHBUBBLE at (285-180, 20-78) = (105,-58) inside the
    // StoreScreen graphics that translates Dave by (-42,+68): overlay-local origin (63,10).
    private const float StoreBubbleX = 105f + StoreDaveOffsetX;
    private const float StoreBubbleY = -58f + StoreDaveOffsetY;

    private bool _introMode;
    private bool _buttonsLocked;
    private int _startDialog = -1;
    private bool _startDialogIssued;
    private DavePhase _davePhase = DavePhase.Off;
    private string _daveAnim = string.Empty;
    private bool _daveAnimLoop;
    private int _daveMessageIndex = -1;
    private string _daveMessageRaw = string.Empty;
    private DaveLineStyle? _daveStyle;
    private bool _bubbleClickToContinue;
    private int _bubbleCountDown;
    // r142 chatter (original StoreScreen.cpp UpdateMouse/ambient speech):
    private int _ambientSpeechCountDown = 200; // constructor mAmbientSpeechCountDown=200
    private int _previousAmbientSpeechIndex = -1;
    private Vector2 _lastPointerLocal = new(-1000f, -1000f);
    private bool _hatchOpenSoundPlayed;
    private float _daveOnlyAccumulator;
    private ReanimDefinition? _storeDaveDefinition;
    private int _daveBaseFrameIdleHanding;
    private ReanimPlayer? _daveBlink;
    private bool _daveBlinkAttached;
    private int _daveBlinkTicks = -1;
    private int _daveBlinkCounter = 400;
    private uint _daveRngState = 0x1357C0DEu;
    private string _daveMouthCurrent = string.Empty;
    private DaveVoicePicker? _daveVoicePicker;
    private string _daveVoiceFile = string.Empty;
    private int _daveVoiceSerial;
    private AudioStreamPlayer? _daveVoicePlayer;
    private MenuFont? _storeDaveBubbleFont;
    private MenuFont? _storeDavePromptFont;
    private Dictionary<string, string>? _storeLore;
    private readonly List<string> _dialogueTrace = new();
    private readonly List<string> _daveVoiceTrace = new();
    public IReadOnlyList<string> StoreDaveVoiceTrace => _daveVoiceTrace;

    private static readonly Dictionary<string, string> StoreDaveEnglishFallback = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CRAZY_DAVE_301"] = "Hey, you found my car key!",
        ["CRAZY_DAVE_302"] = "You know what that means...",
        ["CRAZY_DAVE_303"] = "Crazy Dave's Twiddydinkies is open for business! {MOUTH_SMALL_SMILE}",
        ["CRAZY_DAVE_304"] = "Have a look! See if you can't find something you like! {MOUTH_SMALL_SMILE}",
        ["STORE_NEXT_LEVEL_BUTTON"] = "NEXT LEVEL",
    };

    /// <summary>Replacement for the old TryCreateDave body: original StoreScreen always has
    /// Crazy Dave on screen. The intro path is fully state driven; ordinary openings keep the
    /// previous idle_handing animation (main-menu compatibility).</summary>
    private void InitializeStoreDaveView()
    {
        try
        {
            var library = Assets.ReanimLibrary;
            if (library == null || _backdrop == null)
                return;
            var definition = library.LoadDefinition("CrazyDave");
            if (definition == null || definition.FindAnimation("anim_idle_handing") == null)
                return;
            _storeDaveDefinition = definition;
            _daveBaseFrameIdleHanding = definition.FindAnimation("anim_idle_handing")?.StartFrame ?? 0;
            _daveVoicePicker = new DaveVoicePicker(0x137D0A7Eu);
            _daveBlinkCounter = 400 + (int)(NextStoreDaveRandom() % 401u);
            var dave = new ReanimPlayer
            {
                Name = "StoreDave", Position = new Vector2(StoreDaveOffsetX, StoreDaveOffsetY), ZIndex = 0, AutoAdvance = false,
            };
            _backdrop.AddChild(dave);
            _dave = dave;
            // r142: every StoreScreen opening uses the original CrazyDaveEnter -> idle flow
            // (main-menu too). The entry holds mStoreTime at 0 until anim_enter (18f@24fps) ends.
            _davePhase = DavePhase.Entering;
            // ReanimPlayer requires Configure() (definition) before Play(); Configure starts
            // with speed 1 and StartStoreDaveClip immediately re-plays at 24fps/def.Fps.
            dave.Configure(definition, "anim_enter", loop: false, speed: 1f);
            dave.AutoAdvance = false;
            StartStoreDaveClip("anim_enter", loop: false, rateFps: 24f, blendTicks: 0);
            _storeDaveBubbleFont = _chinese ? Font(CnV2FontText.DialogFontName) : Font("BrianneTod16");
            _storeDavePromptFont = _chinese ? Font(CnV2FontText.PromptFontName) : Font("Pico129");
            GD.Print($"SHOP Dave enter reanim=CrazyDave anim={_daveAnim} rate=24fps at=({StoreDaveOffsetX},{StoreDaveOffsetY}) intro={_introMode} " +
                     $"bubble=Store_SpeechBubble.png at=({StoreBubbleX},{StoreBubbleY}) bubbleFont={_storeDaveBubbleFont?.Name ?? "-"} promptFont={_storeDavePromptFont?.Name ?? "-"}");
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP optional CrazyDave reanim unavailable: " + exception.Message);
            _dave = null;
        }
    }

    private uint NextStoreDaveRandom()
    {
        _daveRngState = unchecked(_daveRngState * 1664525u + 1013904223u);
        return _daveRngState >> 8;
    }

    /// <summary>StoreScreen::SetupForIntro(301): dialog queued, hatch closed, back label NEXT LEVEL, buttons off.</summary>
    private void SetupForIntro(int dialogIndex)
    {
        _startDialog = dialogIndex;
        _hatchOpen = false;
        _buttonsLocked = true;
        _startDialogIssued = false;
        _hatchOpenSoundPlayed = false;
        GD.Print($"SHOP intro setup dialog={dialogIndex} hatchOpen=false hatchTicks={_hatchTicks} buttonsLocked={_buttonsLocked} " +
                 $"backLabel=STORE_NEXT_LEVEL_BUTTON({GetStoreLore("STORE_NEXT_LEVEL_BUTTON", "NEXT LEVEL")})");
    }

    private static string StoreDaveClipName(string animation) => animation;

    private void StartStoreDaveClip(string animation, bool loop, float rateFps, int blendTicks)
    {
        if (_dave == null || _storeDaveDefinition == null)
            return;
        if (_storeDaveDefinition.FindAnimation(animation) == null)
        {
            GD.PushWarning($"SHOP dave animation '{animation}' missing in CrazyDave reanim");
            return;
        }
        if (blendTicks > 0)
            _dave.StartBlend(blendTicks);
        var fps = MathF.Max(1f, _storeDaveDefinition.Fps);
        _dave.Play(animation, loop, rateFps / fps);
        _daveAnim = animation;
        _daveAnimLoop = loop;
    }

    /// <summary>One 100 Hz tick of LawnApp::UpdateCrazyDave for the store Dave (animations, mouth, blink).</summary>
    private void AdvanceStoreDaveTick()
    {
        if (_dave == null)
            return;
        _dave.Advance(0.01f);
        if (_dave.IsFinished)
        {
            if (_davePhase == DavePhase.Entering)
            {
                _davePhase = DavePhase.Idling;
                StartStoreDaveClip("anim_idle", loop: true, rateFps: 12f, blendTicks: 20);
                GD.Print($"SHOP dave entering -> idle tick={_storeTimeTicks}");
            }
            else if (_davePhase == DavePhase.Talking)
            {
                _davePhase = DavePhase.Idling;
                StartStoreDaveClip("anim_idle", loop: true, rateFps: 12f, blendTicks: 20);
                GD.Print($"SHOP dave talk clip finished -> idle msg={_daveMessageIndex} tick={_storeTimeTicks}");
            }
        }
        UpdateStoreDaveMouth();
        UpdateStoreDaveBlink();
    }

    private void UpdateStoreDaveMouth()
    {
        if (_dave == null)
            return;
        // UpdateCrazyDave: mouth override only while IDLING (the store has no handing variant).
        var mouth = _davePhase == DavePhase.Idling && _daveStyle != null
            ? DaveRules.MouthSymbol(_daveMessageRaw)
            : string.Empty;
        if (string.Equals(mouth, _daveMouthCurrent, StringComparison.Ordinal))
            return;
        _daveMouthCurrent = mouth;
        if (mouth.Length == 0)
        {
            _dave.ClearTrackImageOverride("Dave_mouths");
        }
        else if (!_dave.SetTrackImageOverride("Dave_mouths", mouth))
        {
            GD.Print($"SHOP dave mouth override failed symbol={mouth}");
        }
        else
        {
            GD.Print($"SHOP dave mouth override symbol={mouth}");
        }
    }

    private void UpdateStoreDaveBlink()
    {
        if (_dave == null || _storeDaveDefinition == null)
            return;
        var canBlink = _davePhase is DavePhase.Idling or DavePhase.Talking;
        if (canBlink && !_daveBlinkAttached)
        {
            _daveBlinkCounter--;
            if (_daveBlinkCounter <= 0)
            {
                _daveBlinkCounter = 400 + (int)(NextStoreDaveRandom() % 401u);
                BeginStoreDaveBlink();
            }
        }
        if (!_daveBlinkAttached || _daveBlink == null)
            return;
        _daveBlinkTicks++;
        var frames = _daveBlink.CurrentAnimation?.FrameCount ?? 6;
        _daveBlink.OverlayTransform = _dave.GetAttachOverlayTransform("Dave_head", _daveBaseFrameIdleHanding);
        _daveBlink.SeekFramePosition(Mathf.Min(_daveBlinkTicks * 0.01f * 15f, frames - 0.0001f));
        if (_daveBlinkTicks >= 40) // 6 frames @15 fps = 0.40s
            EndStoreDaveBlink();
    }

    private void BeginStoreDaveBlink()
    {
        if (_dave == null || _storeDaveDefinition == null)
            return;
        if (_daveBlink == null)
        {
            _daveBlink = new ReanimPlayer { Name = "StoreDaveBlink", AutoAdvance = false, Visible = false, Position = Vector2.Zero };
            _backdrop?.AddChild(_daveBlink);
            _daveBlink.Configure(_storeDaveDefinition, "anim_blink", loop: false, speed: 15f / MathF.Max(1f, _storeDaveDefinition.Fps));
            _daveBlink.AutoAdvance = false;
        }
        _daveBlinkAttached = true;
        _daveBlinkTicks = 0;
        _dave.HiddenTracks.Add("Dave_eye");
        if (!_dave.AttachInline(_daveBlink, "Dave_head"))
        {
            GD.Print("SHOP dave blink attach failed");
            _daveBlinkAttached = false;
            _dave.HiddenTracks.Remove("Dave_eye");
            return;
        }
        _daveBlink.Visible = true;
        _daveBlink.Play("anim_blink", loop: false, speed: 15f / MathF.Max(1f, _storeDaveDefinition.Fps));
        _daveBlink.OverlayTransform = _dave.GetAttachOverlayTransform("Dave_head", _daveBaseFrameIdleHanding);
    }

    private void EndStoreDaveBlink()
    {
        if (!_daveBlinkAttached)
            return;
        _daveBlinkAttached = false;
        _daveBlinkTicks = -1;
        if (_dave != null && _daveBlink != null)
        {
            _dave.DetachInline(_daveBlink);
            _daveBlink.Visible = false;
            _dave.HiddenTracks.Remove("Dave_eye");
        }
    }

    // ---------------------------------------------------------------- lore strings
    private void EnsureStoreLore()
    {
        if (_storeLore != null)
            return;
        _storeLore = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_chinese)
        {
            LoadStoreLoreFile(Path.Combine(Assets.RootPath, "locale", "cn_shared", "strings", "LawnStrings.json"));
            // v1.1.0 V110-71/72: tracked CN_V2 overrides (store Dave lines 2000-2034/3400 etc.).
            CnV2StringOverrides.Apply(_storeLore);
        }
        if (!_chinese || !_storeLore.ContainsKey("CRAZY_DAVE_301"))
        {
            LoadStoreLoreFile(Path.Combine(Assets.RootPath, "text", "LawnStrings_en.json"));
            LoadStoreLoreFile(Path.Combine(Assets.RootPath, "text", "LawnStrings_almanac_en.json"));
        }
        GD.Print($"SHOP lore strings loaded chinese={_chinese} count={_storeLore.Count} " +
                 $"has301={_storeLore.ContainsKey("CRAZY_DAVE_301")} has304={_storeLore.ContainsKey("CRAZY_DAVE_304")} " +
                 $"hasNextLevel={_storeLore.ContainsKey("STORE_NEXT_LEVEL_BUTTON")}");
    }

    private void LoadStoreLoreFile(string path)
    {
        if (_storeLore == null || !File.Exists(path))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    _storeLore[property.Name] = property.Value.GetString() ?? string.Empty;
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"SHOP lore file failed {path}: {exception.Message}");
        }
    }

    private string GetStoreLore(string key, string fallback)
    {
        EnsureStoreLore();
        if (_storeLore != null && _storeLore.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
            return value;
        if (StoreDaveEnglishFallback.TryGetValue(key, out var english))
            return english;
        return fallback;
    }

    private bool TryGetStoreDaveText(int index, out string template)
    {
        var key = "CRAZY_DAVE_" + index.ToString(CultureInfo.InvariantCulture);
        EnsureStoreLore();
        template = string.Empty;
        if (_storeLore != null && _storeLore.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            template = value;
            return true;
        }
        if (!_chinese && StoreDaveEnglishFallback.TryGetValue(key, out var english))
        {
            template = english;
            return true;
        }
        // r142: CRAZY_DAVE_4000 is referenced by StoreScreen::PurchaseItem but has NO key in the
        // original EN or CN LawnStrings. GetCrazyDaveText() only formats "[CRAZY_DAVE_4000]" and
        // CrazyDaveTalkMessage displays that literal token (17 bytes -> short voice); replicate it.
        if (index == 4000)
        {
            template = "[CRAZY_DAVE_4000]";
            return true;
        }
        return false;
    }

    // ---------------------------------------------------------------- StoreScreen chatter (r142)
    /// <summary>StoreScreen::UpdateMouse hover phrase table (2000..2034; packet tier clamped 2011..2014).</summary>
    private static int StoreDaveMessageForItem(string itemId, int packetUpgrades)
    {
        switch (itemId.ToUpperInvariant())
        {
            case "PLANT_GATLINGPEA": return 2000;
            case "PLANT_TWINSUNFLOWER": return 2001;
            case "PLANT_GLOOMSHROOM": return 2002;
            case "PLANT_CATTAIL": return 2003;
            case "PLANT_WINTERMELON": return 2004;
            case "PLANT_GOLD_MAGNET": return 2005;
            case "PLANT_SPIKEROCK": return 2006;
            case "PLANT_COBCANNON": return 2007;
            case "PLANT_IMITATER": return 2008;
            case "BONUS_LAWN_MOWER": return 2009;
            case "POTTED_MARIGOLD_1":
            case "POTTED_MARIGOLD_2":
            case "POTTED_MARIGOLD_3": return 2010;
            case "PACKET_UPGRADE": return Math.Clamp(packetUpgrades + 2011, 2011, 2014);
            case "GOLD_WATERINGCAN": return 2019;
            case "FERTILIZER": return 2020;
            case "PHONOGRAPH": return 2021;
            case "BUG_SPRAY": return 2022;
            case "GARDENING_GLOVE": return 2023;
            case "WHEEL_BARROW": return 2024;
            case "STINKY_THE_SNAIL": return 2025;
            case "POOL_CLEANER": return 2026;
            case "ROOF_CLEANER": return 2027;
            case "RAKE": return 2028;
            case "AQUARIUM_GARDEN": return 2029;
            case "TREE_OF_WISDOM": return 2030;
            case "TREE_FOOD": return 2031;
            case "MUSHROOM_GARDEN": return 2032;
            case "FIRSTAID": return 2033;
            case "PVZ": return 2034;
            default: return -1; // STORE_ITEM_CHOCOLATE: switch break leaves aMessageIndex=-1
        }
    }

    /// <summary>UpdateMouse: hover barks (mMouseOverItem != invalid, storeTime>=120, not click-to-continue, hatch done, no dialog).</summary>
    private void UpdateStoreMouse()
    {
        _hoverItemSlot = -1;
        if (_storeTimeTicks < StoreInteractTicks || _bubbleClickToContinue || _hatchTicks > 0 || _dialog != null || _buttonsLocked)
            return;
        var slot = HitItemSlot(_lastPointerLocal);
        if (slot < 0)
            return;
        _hoverItemSlot = slot;
        var item = _catalog.ItemAt(_page, slot);
        if (item == null)
            return;
        var message = StoreDaveMessageForItem(item.Id, _state.PacketUpgrades);
        if (message < 0)
            return;
        if (_daveMessageIndex != message)
            SetStoreDaveBubble(message, 100, false);
        else
            _bubbleCountDown = 100; // same hover: only refresh the countdown (no re-trigger)
    }

    /// <summary>Ambient: 2015..2018 weighted (previous=0, 2018=20 only after finishing adventure, else 100).</summary>
    private int PickAmbientStoreDaveMessage()
    {
        Span<int> messages = stackalloc int[4] { 2015, 2016, 2017, 2018 };
        Span<int> weights = stackalloc int[4];
        for (var i = 0; i < 4; i++)
        {
            if (_previousAmbientSpeechIndex == messages[i])
                weights[i] = 0;
            else if (i == 3)
                weights[i] = _state.AdventureFinished ? 20 : 0;
            else
                weights[i] = 100;
        }
        var total = weights[0] + weights[1] + weights[2] + weights[3];
        if (total <= 0)
            return 2015;
        var roll = (int)(NextStoreDaveRandom() % (uint)total);
        for (var i = 0; i < 4; i++)
        {
            if (roll < weights[i])
                return messages[i];
            roll -= weights[i];
        }
        return 2015;
    }

    // ---------------------------------------------------------------- dialogue state machine
    /// <summary>StoreScreen::SetBubbleText -> CrazyDaveTalkIndex: select + display CRAZY_DAVE_n.</summary>
    private void SetStoreDaveBubble(int messageIndex, int time, bool clickToContinue)
    {
        if (!TryGetStoreDaveText(messageIndex, out var template))
        {
            GD.PushWarning($"SHOP dave text missing key=CRAZY_DAVE_{messageIndex}");
            return;
        }
        var raw = DaveRules.ResolveTokens(template, _profile?.Name ?? "Player", _state.Coins, _state.PacketUpgrades);
        _daveMessageIndex = messageIndex;
        _daveMessageRaw = raw;
        // r139: every store hover line in the shipped EN/CN strings starts {NO_SOUND}{NO_CLICK}.
        // Strict original therefore has no voice for any hover. User-facing store expectation is
        // audible barks: ignore NO_SOUND here only, leaving the classification (animation and
        // byte-length voice family) from the same original rules.
        _daveStyle = DaveRules.Classify(raw, _chinese, ignoreNoSound: true);
        _bubbleClickToContinue = clickToContinue;
        _bubbleCountDown = time;
        _davePhase = DavePhase.Talking;
        // CrazyDaveTalkMessage: new line clears the previous idle mouth override and plays the
        // classified clip at 12 fps with the original 50-tick blend; voice family follows selection.
        if (_dave != null)
            _dave.ClearTrackImageOverride("Dave_mouths");
        _daveMouthCurrent = string.Empty;
        var loop = string.Equals(_daveStyle.Animation, "anim_talk_handing", StringComparison.Ordinal);
        StartStoreDaveClip(_daveStyle.Animation, loop, rateFps: 12f, blendTicks: 50);
        _daveVoiceFile = string.Empty;
        var voice = string.Empty;
        if (_daveStyle.Voice is { } family && _daveVoicePicker != null)
        {
            voice = _daveVoicePicker.Pick(family);
            _daveVoiceFile = voice;
            _daveVoiceSerial++;
            PlayStoreDaveVoice(voice);
        }
        else
        {
            // CrazyDaveTalkMessage: {NO_SOUND} sets doSound=false and neither stops nor restarts
            // the current foley (an earlier line's voice may keep playing out).
        }
        _dialogueTrace.Add(messageIndex.ToString(CultureInfo.InvariantCulture));
        GD.Print($"SHOP dave msg={messageIndex} text=\"{DaveRules.DisplayText(raw)}\" anim={_daveStyle.Animation} loop={loop} " +
                 $"voice={voice} mouth={DaveRules.MouthSymbol(raw)} click={clickToContinue} phase={_davePhase}");
        RunStoreDaveMessageHook(messageIndex);
    }

    /// <summary>Post-line hooks from StoreScreen::AdvanceCrazyDaveDialog (aMessage==303 opens the hatch).</summary>
    private void RunStoreDaveMessageHook(int messageIndex)
    {
        // StoreScreen.cpp:1104-1109: aMessage==303 || 606 || 2601 -> mHatchTimer=150; mHatchOpen=true;
        // PlaySample(SOUND_HATCHBACK_OPEN). The 601..606 taco intro reaches its hatch at 606.
        if (TacoRewardRules.OpensHatchOnDialog(messageIndex))
        {
            // 303: "Crazy Dave's Twiddydinkies is open for business!" / 606: "Take a look around my shop!"
            _hatchTicks = 150;
            _hatchOpen = true;
            _hatchOpenSoundPlayed = true;
            PlaySfx(_sndHatchOpen);
            GD.Print($"SHOP dave hook msg={messageIndex} hatchTicks={_hatchTicks} hatchOpen=true sound=hatchback_open buttonsLocked={_buttonsLocked}");
        }
        // StoreScreen.cpp:1110-1118: message 603 clears mNeedsMagicTacoReward, writes the user
        // config, plays SOUND_DIAMOND and creates the COIN_DIAMOND. 3100 (Upsell) / 902 / 1002 are
        // other store paths (not part of the 301..304 or 601..606 intro).
        if (TacoRewardRules.IsRedeemDialog(messageIndex))
            RedeemMagicTacoReward();
    }

    /// <summary>Player click / Space / Return: StoreScreen::AdvanceCrazyDaveDialog().</summary>
    public void AdvanceStoreDaveDialogue()
    {
        if (!_bubbleClickToContinue)
            return;
        if (_daveMessageIndex < 0)
            return;
        var next = _daveMessageIndex + 1;
        if (TryGetStoreDaveText(next, out _))
        {
            SetStoreDaveBubble(next, 0, true);
            return;
        }
        // No CRAZY_DAVE_{n+1}: CrazyDaveStopTalking, clear click-to-continue, countdown 500;
        // EnableButtons(true) only when the hatch timer is already 0.
        StopStoreDaveTalking();
        _bubbleClickToContinue = false;
        _bubbleCountDown = 500;
        if (_hatchTicks == 0)
            _buttonsLocked = false;
        GD.Print($"SHOP dave intro complete last={_daveMessageIndex} hatchTicks={_hatchTicks} hatchOpen={_hatchOpen} " +
                 $"buttonsLocked={_buttonsLocked} phase={_davePhase} mouth='{_daveMouthCurrent}'");
    }

    /// <summary>LawnApp::CrazyDaveStopTalking for the store (no failure/leave animation).</summary>
    private void StopStoreDaveTalking()
    {
        _daveMessageIndex = -1;
        _daveMessageRaw = string.Empty;
        _daveStyle = null;
        _daveVoiceFile = string.Empty;
        _daveVoiceSerial++;
        StopStoreDaveVoice();
        if (_dave != null)
            _dave.ClearTrackImageOverride("Dave_mouths");
        _daveMouthCurrent = string.Empty;
        if (_davePhase == DavePhase.Talking)
        {
            _davePhase = DavePhase.Idling;
            StartStoreDaveClip("anim_idle", loop: true, rateFps: 12f, blendTicks: 20);
        }
    }

    // ---------------------------------------------------------------- voice + music
    private void PlayStoreDaveVoice(string file)
    {
        if (string.IsNullOrEmpty(file))
            return;
        var stream = Assets.Sound(file);
        if (stream == null)
        {
            GD.PushWarning($"SHOP dave voice missing {file}");
            return;
        }
        if (_daveVoicePlayer == null || !GodotObject.IsInstanceValid(_daveVoicePlayer))
        {
            _daveVoicePlayer = new AudioStreamPlayer { Name = "StoreDaveVoice", Bus = "Sfx", ProcessMode = ProcessModeEnum.Always };
            AddChild(_daveVoicePlayer);
        }
        _daveVoicePlayer.Stream = stream;
        _daveVoicePlayer.VolumeDb = -1f;
        _daveVoicePlayer.PitchScale = 1f;
        _daveVoicePlayer.Play();
        _daveVoiceTrace.Add(file);
        GD.Print($"SHOP dave voice play={file} serial={_daveVoiceSerial}");
    }

    private void StopStoreDaveVoice()
    {
        if (_daveVoicePlayer != null && GodotObject.IsInstanceValid(_daveVoicePlayer) && _daveVoicePlayer.Playing)
            _daveVoicePlayer.Stop();
    }

    /// <summary>StoreScreen::Update's MakeSureMusicIsPlaying(MUSIC_TUNE_TITLE_CRAZY_DAVE_MAIN_THEME).
    /// Only the Award entry owns the AudioDirector here: main-menu store keeps the selector's
    /// own menu_bgm player (same original tune, no restart). Original tune7 = order 0x98 = the
    /// rendered crazy_dave.ogg loop from its start (loop point 0).</summary>
    private void EnsureStoreMusic()
    {
        if (!_introMode)
            return;
        var director = AudioDirector.Instance;
        if (director == null)
            return;
        var current = director.CurrentMusic?.Track ?? string.Empty;
        if (string.Equals(current, "crazy_dave", StringComparison.OrdinalIgnoreCase))
            return;
        director.PlayMusicWithFadeIn("crazy_dave", 0.0, 0f, 0.15f, 0.15f, 0.0);
        GD.Print($"SHOP music make-sure tune=crazy_dave order=0x98 loopOffset=0 fromStart=true previous='{current}'");
    }

    // ---------------------------------------------------------------- bubble drawing
    /// <summary>LawnApp::DrawCrazyDave in its DIALOG_STORE branch: Store_SpeechBubble.png at
    /// (285-180,20-78) inside the store's (-42,+68) Dave graphics; black wrapped BrianneTod16
    /// (or CN V2 cn36 at half size) in the 233x144 rect; Pico129 "click to continue" at (139,140).</summary>
    private void DrawStoreDaveBubble(CanvasItem canvas)
    {
        StoreDaveBubbleLastDrawRect = default;
        if (_daveMessageIndex < 0 || string.IsNullOrEmpty(_daveMessageRaw) || _davePhase == DavePhase.Off)
            return;
        var bx = StoreBubbleX;
        var by = StoreBubbleY;
        var bubble = BaseTexture("images/Store_SpeechBubble.png");
        if (bubble != null)
            canvas.DrawTexture(bubble, new Vector2(bx, by));
        else
            canvas.DrawRect(new Rect2(bx, by, 280f, 183f), new Color(1f, 1f, 0.9f, 0.9f));
        StoreDaveBubbleLastDrawRect = new Rect2(bx, by, bubble?.GetWidth() ?? 280, bubble?.GetHeight() ?? 183);
        var raw = _daveMessageRaw;
        var display = DaveRules.DisplayText(raw);
        var rectX = bx + DaveRules.BubbleTextRelX;
        var rectY = by + DaveRules.BubbleTextRelY;
        if (raw.Contains("{SHAKE}", StringComparison.Ordinal))
        {
            rectX += _storeTimeTicks & 1;
            rectY += (_storeTimeTicks >> 1) & 1;
        }
        DrawStoreDaveBubbleText(canvas, display, new Rect2(rectX, rectY, DaveRules.BubbleTextWidth, DaveRules.BubbleTextHeight));
        // DrawCrazyDave shows the click prompt whenever the text has no {NO_CLICK} control word
        // (independent of mBubbleClickToContinue; hover/ambient lines all carry {NO_CLICK}).
        if (raw.Contains("{NO_CLICK}", StringComparison.Ordinal))
            return;
        if (_chinese)
        {
            const string prompt = "点击继续";
            var promptFont = _storeDavePromptFont ?? Font(CnV2FontText.PromptFontName);
            if (promptFont != null)
            {
                var pscale = CnV2FontText.PromptScale;
                var pbounds = promptFont.InkBounds(prompt, pscale);
                var pwidth = CnV2FontText.Measure(promptFont, prompt, pscale);
                var pcenter = bx + DaveRules.ClickPromptRelX + CnV2FontText.PromptXAdjust;
                CnV2FontText.Draw(canvas, promptFont, prompt,
                    new Vector2(pcenter - pwidth * 0.5f + pbounds.Left, by + DaveRules.ClickPromptRelY + pbounds.Top),
                    pscale, Colors.Black);
            }
        }
        else
        {
            var promptFont = _storeDavePromptFont ?? _storeDaveBubbleFont;
            DrawStoreFontBaselineCentered(canvas, promptFont, "click to continue",
                bx + DaveRules.ClickPromptRelX, by + DaveRules.ClickPromptRelY, 1f, Colors.Black);
        }
    }

    private void DrawStoreDaveBubbleText(CanvasItem canvas, string display, Rect2 rect)
    {
        if (_storeDaveBubbleFont == null || display.Length == 0)
            return;
        // Same CN V2 gdi42 style 2 typography the accepted in-level Dave bubble uses:
        // font3 (cn36) at 1/2 scale, cell_w advance, x-3; EN keeps BrianneTod16 at 1.0.
        var cnV2 = _chinese;
        var scale = cnV2 ? CnV2FontText.DialogScale : 1f;
        var lines = WrapStoreDaveLines(_storeDaveBubbleFont, display, rect.Size.X / scale);
        var lineHeight = Math.Max(10f, _storeDaveBubbleFont.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
                continue;
            var width = cnV2 ? CnV2FontText.Measure(_storeDaveBubbleFont, line, scale) : _storeDaveBubbleFont.Measure(line, scale);
            var x = rect.Position.X + (rect.Size.X - width) * 0.5f + (cnV2 ? CnV2FontText.DialogXAdjust : 0f);
            if (cnV2)
                CnV2FontText.Draw(canvas, _storeDaveBubbleFont, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
            else
                _storeDaveBubbleFont.Draw(canvas, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
        }
    }

    /// <summary>PvzpDrawStringWrapped: manual newlines kept; EN breaks on spaces, CJK per char.</summary>
    private static List<string> WrapStoreDaveLines(MenuFont font, string text, float maxWidth)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            if (paragraph.Length == 0 || font.Measure(paragraph, 1f) <= maxWidth)
            {
                lines.Add(paragraph);
                continue;
            }
            var current = string.Empty;
            var words = paragraph.Split(' ');
            var hasCjk = false;
            foreach (var ch in paragraph)
                if (ch >= 0x2E80) { hasCjk = true; break; }
            if (words.Length > 1 && !hasCjk)
            {
                foreach (var word in words)
                {
                    var candidate = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                    {
                        lines.Add(current);
                        current = word;
                    }
                    else
                    {
                        current = candidate;
                    }
                }
                if (current.Length > 0)
                    lines.Add(current);
                continue;
            }
            foreach (var ch in paragraph)
            {
                var candidate = current + ch;
                if (current.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                {
                    lines.Add(current);
                    current = ch.ToString();
                }
                else
                {
                    current = candidate;
                }
            }
            if (current.Length > 0)
                lines.Add(current);
        }
        return lines;
    }

    private static void DrawStoreFontBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX,
        float baselineY, float scale, Color color)
    {
        if (font == null)
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(centerX - font.Measure(text, scale) * 0.5f + bounds.Left, baselineY + bounds.Top), scale, color);
    }

    /// <summary>Teardown helper used by CloseStore/ForceCloseStore/_ExitTree.</summary>
    private void ShutdownStoreDave()
    {
        StopStoreDaveVoice();
        EndStoreDaveBlink();
        _bubbleClickToContinue = false;
    }
}
