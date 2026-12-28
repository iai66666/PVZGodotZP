using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

// K09: first-entry Tree of Wisdom Crazy Dave cutscene (EN 1.0.0.1051).
//   CutScene::StartLevelIntro (CutScene.cpp:672-942): mMenuButton BtnNoDraw=true; TOW with
//   mPurchases[TREE_FOOD] < 1000 -> mCrazyDaveDialogStart=3200 and mStoreButton BtnNoDraw=true;
//   mCrazyDaveTime = TimeEarlyDaveLeaveEnd(4000) - TimePanRightStart(1500) = 2500;
//   mLawnMowerTime=550, mReadySetPlantTime=0, mSod/GraveStone/Fog/Boss=0 -> cutscene end =
//   TimeIntroEnd 6000 + 550 + 2500 = 9050 (10 ms units, +10 per 100Hz tick).
//   CutScene::Update (1402-1488): cutscene time stops while mCrazyDaveMessageIndex != -1.
//   CutScene::AnimateBoard (1089-1174, non-scrolling TOW has aBoardOffset=0):
//     t==2000 -> CrazyDaveEnter(); t==2750 -> CrazyDaveTalkIndex(3200);
//     t==4000 (non-scrolling) -> mCutsceneTime = TimePanLeftEnd(6000)+mCrazyDaveTime(2500)=8500;
//     t>=9050 -> StartPlaying (board becomes interactive, menu button no longer hidden).
//   t<6000 = IsShowingCrazyDave -> LawnApp::UpdateCrazyDave (LawnApp.cpp:2914-2988).
//   Dave state machine/text/attachment (LawnApp.cpp:2545-3043): anim_enter 24fps -> anim_idle
//   loop 12fps; {SHOW_TREE_FOOD}: anim_talk_handing loop 12fps + TreeFood 'bag' held at frame 0
//   attached to Dave_handinghand at offset (102,412) + FOLEY_CRAZY_DAVE_LONG; after one loop
//   anim_idle_handing loop 12fps; click on 3200 -> food=1005, menu/store unhidden,
//   anim_leave 24fps (15 frames) -> CrazyDaveDie; blink child on Dave_head every Rand(400..800).
// Later TOW entries (mCrazyDaveTime==0) take CutScene::CancelIntro -> no cutscene.
public partial class TreeOfWisdomScene
{
    // CutScene.cpp:29-42 (units: 10 ms; +10 per 100Hz tick)
    private const int CutscenePanRightStart = 1500;
    private const int CutscenePanRightEnd = 3500;
    private const int CutsceneEarlyDaveEnterStart = 2000;
    private const int CutsceneEarlyDaveEnterEnd = 2750;
    private const int CutsceneEarlyDaveLeaveStart = 3250;
    private const int CutsceneEarlyDaveLeaveEnd = 4000;
    private const int CutscenePanLeftStart = 4500;
    private const int CutscenePanLeftEnd = 6000;
    private const int CutsceneIntroEnd = 6000;
    private const int TowLawnMowerTime = 550;
    private const int TowCrazyDaveTime = CutsceneEarlyDaveLeaveEnd - CutscenePanRightStart; // 2500
    private const int TowCutsceneEnd = CutsceneIntroEnd + TowLawnMowerTime + TowCrazyDaveTime; // 9050
    private const int TowIsShowingDaveUntil = CutscenePanRightEnd + TowCrazyDaveTime; // 6000
    private const int TowPanLeftEnd = CutscenePanLeftEnd + TowCrazyDaveTime; // 8500
    private const int DaveTalkHandingLoopTicks = 75; // anim_talk_handing: 9 frames @ 12 fps = 0.75 s

    private enum DaveState { Off, Entering, Talking, Idling, HandingTalking, HandingIdling, Leaving }

    private bool _cutsceneActive;        // first-entry intro is on screen (input blocked)
    private int _cutsceneTime;           // CutScene::mCutsceneTime (0..9050)
    private bool _daveDialogStartPending; // mCrazyDaveDialogStart != -1
    private bool _daveMessageActive;     // mCrazyDaveMessageText non-empty (bubble shown)
    private int _daveMessageIndex = -1;
    private DaveState _daveState = DaveState.Off;
    private bool _storeButtonHidden;     // mStoreButton->mBtnNoDraw (until dialogue click / end)
    private bool _menuButtonHidden;      // mMenuButton->mBtnNoDraw (StartLevelIntro, until dialogue click / end)
    private ReanimPlayer? _daveHost;
    private ReanimPlayer? _daveFoodProp;
    private ReanimPlayer? _daveBlinkPlayer;
    private bool _daveBlinkAttached;
    private ReanimDefinition? _daveDefinition;
    private MenuFont? _daveBubbleFont;
    private MenuFont? _davePromptFont;
    private TreeOfWisdomDrawLayer? _daveLayer;
    private int _daveBlinkCounter;
    private int _daveTalkHandingTicks;
    private int _daveBaseFrameHanding;
    private AudioStream? _sndDaveLong;
    private int _cutsceneEvents;

    // ---------------------------------------------------------------- probe surface (K09)
    public bool TutorialActive => _cutsceneActive;
    public bool StoreButtonHidden => _storeButtonHidden;
    public bool MenuButtonHidden => _menuButtonHidden;
    public bool CutsceneActive => _cutsceneActive;
    public int CutsceneTime => _cutsceneTime;
    public string DaveStateName => _daveState.ToString();
    public bool DaveMessageActive => _daveMessageActive;
    public bool DavePropActive => _daveFoodProp != null && IsInstanceValid(_daveFoodProp);
    public int DaveBlinkCounter => _daveBlinkCounter;
    public int CutsceneEvents => _cutsceneEvents;
    public ReanimPlayer? DaveHost => _daveHost;
    public ReanimPlayer? DaveTreeFoodProp => _daveFoodProp;
    public string DaveCurrentAnimation => _daveHost?.CurrentAnimation?.Name ?? string.Empty;
    public float DaveCurrentSpeed => _daveHost?.Speed ?? 0f;

    public Rect2 ProbeDaveBubbleRect()
    {
        var h = (float)Math.Ceiling(HalfWidth);
        return new Rect2(DaveRules.BubbleX - h, DaveRules.BubbleY, 280f, 183f);
    }

    /// <summary>Processed CRAZY_DAVE_3200 text ({SHOW_TREE_FOOD} control token removed, {PLAYER_NAME} filled).</summary>
    public string ProbeDaveText()
    {
        return ProcessDaveText(TowString("CRAZY_DAVE_3200"));
    }

    private string ProcessDaveText(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return raw
            .Replace("{SHOW_TREE_FOOD}", string.Empty)
            .Replace("{PLAYER_NAME}", _profile?.Name ?? "Player")
            .Replace("{PLAYER}", _profile?.Name ?? "Player")
            .Replace("\r", string.Empty);
    }

    /// <summary>CutScene::StartLevelIntro TOW branch. Returns true when the one-time cutscene
    /// (and its 3200 dialogue) is up. Else later-entry CancelIntro path -> immediate play.</summary>
    private bool StartDave3200IfNeeded()
    {
        // CutScene.cpp:829-835: exactly the raw mPurchases[STORE_ITEM_TREE_FOOD] < 1000 test.
        if (GetTreeFoodRaw() >= TreeOfWisdomRules.PurchaseCountOffset) return false;
        _cutsceneActive = true;
        _cutsceneTime = 0;
        _daveState = DaveState.Off;
        _daveDialogStartPending = true;
        _daveMessageActive = false;
        _daveMessageIndex = -1;
        _menuButtonHidden = true;  // StartLevelIntro: mMenuButton->mBtnNoDraw = true
        _storeButtonHidden = true; // mStoreButton->mBtnNoDraw = true (dialogStart branch)
        _cursorFood = false;
        _cutsceneEvents = 0;
        try
        {
            _daveDefinition = _library.LoadDefinition("CrazyDave");
            _daveBubbleFont = _chinese
                ? (_menu.Font(CnV2FontText.DialogFontName) ?? _fontBubble)
                : (_menu.Font("BrianneTod16") ?? _fontBubble);
            _davePromptFont = _menu.Font("Pico129") ?? _fontHeight;
            if (_daveDefinition != null)
            {
                _daveBaseFrameHanding = _daveDefinition.FindAnimation("anim_idle_handing")?.StartFrame ?? 0;
                if (HasSound("crazydavelong1.ogg")) _sndDaveLong = _assets.Sound("crazydavelong1.ogg");
            }
            _daveLayer = new TreeOfWisdomDrawLayer
            {
                Name = "TowDave3200Layer", MouseFilter = MouseFilterEnum.Ignore,
                Position = Vector2.Zero, Size = new Vector2(WorldWidth, WorldHeight), OnDraw = DrawDave3200,
            };
            AddChild(_daveLayer);
            _daveLayer.QueueRedraw();
        }
        catch (Exception exception)
        {
            GD.PushWarning("TOW dave3200 cutscene setup failed: " + exception.Message);
        }
        GD.Print($"TOW dave3200 cutscene start t={_cutsceneTime} foodRaw={GetTreeFoodRaw()} storeHidden=True menuHidden=True " +
                 $"daveTime={TowCrazyDaveTime} cutsceneEnd={TowCutsceneEnd} daveDef={(_daveDefinition != null)}");
        _hudSignature = long.MinValue;
        QueueRedrawHudIfChanged();
        _hud?.QueueRedraw();
        return true;
    }

    /// <summary>One CutScene::Update tick (called at the start of the TOW 100Hz StepTick before
    /// EffectSystem::Update, mirroring Board::Update's mCutScene->Update() order).</summary>
    private void CutsceneTick(float dt)
    {
        if (_cutsceneTime < TowIsShowingDaveUntil) UpdateCrazyDave(dt);
        // CutScene::Update 1444-1465: time stops while a Crazy Dave message is on screen.
        if (!_daveMessageActive) _cutsceneTime += 10;
        if (_cutsceneTime == CutsceneEarlyDaveEnterStart) EnterDave();
        if (_cutsceneTime == CutsceneEarlyDaveEnterEnd && _daveDialogStartPending)
        {
            _daveDialogStartPending = false;
            DaveTalkIndex(3200);
        }
        // AnimateBoard 1118-1121: non-scrolling TOW jumps straight to the pan-left end at 4000.
        if (_cutsceneTime == CutsceneEarlyDaveLeaveEnd) _cutsceneTime = TowPanLeftEnd;
        if (_cutsceneTime >= TowCutsceneEnd) FinishCutscene();
    }

    /// <summary>Finish CutScene::Update 1473-1484: StartPlaying -> menu button visible, board live.</summary>
    private void FinishCutscene()
    {
        _cutsceneActive = false;
        _menuButtonHidden = false;
        _storeButtonHidden = false;
        _daveDialogStartPending = false;
        _daveMessageActive = false;
        _daveMessageIndex = -1;
        if (_daveState != DaveState.Off) RemoveDaveHost();
        _daveState = DaveState.Off;
        if (_daveLayer != null && IsInstanceValid(_daveLayer)) { RemoveChild(_daveLayer); _daveLayer.QueueFree(); }
        _daveLayer = null;
        _cutsceneEvents++;
        GD.Print($"TOW cutscene end t={_cutsceneTime} playing=true menuHidden=False storeHidden=False height={_runtime.Height} state={_runtime.State}");
        _hudSignature = long.MinValue;
        QueueRedrawHudIfChanged();
        _hud?.QueueRedraw();
    }

    // ---------------------------------------------------------------- Crazy Dave actor
    private void EnterDave()
    {
        if (_daveDefinition == null) return;
        if (_daveDefinition.FindAnimation("anim_enter") == null) return;
        _daveHost = new ReanimPlayer { Name = "TowDave3200Host", Position = Vector2.Zero, AutoAdvance = false };
        AddChild(_daveHost);
        _daveHost.Configure(_daveDefinition, "anim_enter", loop: false, speed: 24f / Math.Max(1f, _daveDefinition.Fps));
        _daveHost.QueueRedraw();
        _daveState = DaveState.Entering;
        _daveMessageIndex = -1;
        // LawnApp::CrazyDaveEnter: mCrazyDaveBlinkCounter = RandRangeInt(400, 800)
        _daveBlinkCounter = TreeOfWisdomRules.RandRangeInt(_rng, 400, 800);
        _cutsceneEvents++;
        GD.Print($"TOW dave3200 enter t={_cutsceneTime} anim=anim_enter state={_daveState} blink={_daveBlinkCounter}");
    }

    private void DavePlay(string animationName, bool loop, float rateFramesPerSecond, int blendTicks)
    {
        if (_daveHost == null || _daveDefinition == null) return;
        if (_daveDefinition.FindAnimation(animationName) == null)
        {
            GD.PushWarning("TOW dave animation missing: " + animationName);
            return;
        }
        if (blendTicks > 0) _daveHost.StartBlend(blendTicks);
        _daveHost.Play(animationName, loop, rateFramesPerSecond / Math.Max(1f, _daveDefinition.Fps));
        _daveHost.QueueRedraw();
    }

    /// <summary>LawnApp::CrazyDaveTalkIndex(3200) -> CrazyDaveTalkMessage: {SHOW_TREE_FOOD} branch.</summary>
    private void DaveTalkIndex(int messageIndex)
    {
        _daveMessageIndex = messageIndex;
        _daveMessageActive = true;
        var raw = TowString("CRAZY_DAVE_3200");
        if (raw.Contains("{SHOW_TREE_FOOD}", StringComparison.Ordinal))
        {
            DavePlay("anim_talk_handing", loop: true, rateFramesPerSecond: 12f, blendTicks: 50);
            AttachDaveTreeFood();
            // FOLEY_CRAZY_DAVE_LONG (LawnApp.cpp:2812); persistent key so CrazyDaveStopSound can stop it.
            if (_sndDaveLong != null) Director?.PlaySfxPersistent(_sndDaveLong, "tow_dave_long", 0f);
            _daveState = DaveState.HandingTalking;
            _daveTalkHandingTicks = 0;
        }
        else
        {
            DavePlay("anim_smalltalk", loop: false, rateFramesPerSecond: 12f, blendTicks: 50);
            _daveState = DaveState.Talking;
        }
        _cutsceneEvents++;
        GD.Print($"TOW dave3200 talk t={_cutsceneTime} index={_daveMessageIndex} state={_daveState} anim={DaveCurrentAnimation} " +
                 $"prop={DavePropActive} text='{ProbeDaveText()}'");
        _daveLayer?.QueueRedraw();
        _hudSignature = long.MinValue;
        QueueRedrawHudIfChanged();
    }

    private void AttachDaveTreeFood()
    {
        if (_daveHost == null || _defFood == null) return;
        var track = _defFood.FindTrack("bag");
        if (track == null) return;
        var first = -1; var last = -1;
        for (var i = 0; i < track.Frames.Length; i++)
        {
            if (track.Frames[i].F < 0f) continue;
            if (first < 0) first = i;
            last = i;
        }
        if (first < 0) return;
        _daveFoodProp = new ReanimPlayer { Name = "TowDaveTreeFoodProp", AutoAdvance = false };
        AddChild(_daveFoodProp);
        _daveFoodProp.ConfigureFrameRange(_defFood, "bag", first, last, loop: false, speed: 0f);
        _daveFoodProp.SeekFramePosition(0f);
        UpdateDaveFoodPropTransform();
        _daveFoodProp.QueueRedraw();
    }

    private void UpdateDaveFoodPropTransform()
    {
        if (_daveFoodProp == null || _daveHost == null) return;
        // LawnApp.cpp:2802-2807: TreeFoodReanim "bag" plays once-and-hold at rate 24 then
        // mAnimRate=0 (static frame 0); AttachReanim(Dave_handinghand, 102, 412).
        var attach = _daveHost.GetAttachOverlayTransform("Dave_handinghand", _daveBaseFrameHanding);
        _daveFoodProp.OverlayTransform = attach * new Transform2D(0f, Vector2.One, 0f, new Vector2(102f, 412f));
    }

    private void ReleaseDaveTreeFood()
    {
        if (_daveFoodProp != null && IsInstanceValid(_daveFoodProp))
        {
            RemoveChild(_daveFoodProp);
            _daveFoodProp.QueueFree();
        }
        _daveFoodProp = null;
    }

    /// <summary>LawnApp::UpdateCrazyDave (2914-2988) for the TOW intro states.</summary>
    private void UpdateCrazyDave(float dt)
    {
        if (_daveHost == null || !IsInstanceValid(_daveHost))
        {
            UpdateDaveBlink(dt);
            return;
        }
        _daveHost.Advance(dt);
        UpdateDaveBlink(dt);
        switch (_daveState)
        {
            case DaveState.Entering:
            case DaveState.Talking:
                if (_daveHost.IsFinished)
                {
                    DavePlay("anim_idle", loop: true, rateFramesPerSecond: 12f, blendTicks: 20);
                    _daveState = DaveState.Idling;
                }
                break;
            case DaveState.HandingTalking:
                _daveTalkHandingTicks++;
                if (_daveTalkHandingTicks >= DaveTalkHandingLoopTicks)
                {
                    DavePlay("anim_idle_handing", loop: true, rateFramesPerSecond: 12f, blendTicks: 20);
                    _daveState = DaveState.HandingIdling;
                }
                break;
            case DaveState.Leaving:
                if (_daveHost.IsFinished)
                {
                    _cutsceneEvents++;
                    GD.Print($"TOW dave3200 die t={_cutsceneTime} state=Off");
                    RemoveDaveHost();
                    _daveState = DaveState.Off;
                    return;
                }
                break;
        }
        if (_daveState is DaveState.Idling or DaveState.Talking or DaveState.HandingTalking or DaveState.HandingIdling)
        {
            _daveBlinkCounter--;
            if (_daveBlinkCounter <= 0)
            {
                _daveBlinkCounter = TreeOfWisdomRules.RandRangeInt(_rng, 400, 800);
                StartDaveBlink();
            }
        }
        if (_daveFoodProp != null) UpdateDaveFoodPropTransform();
        _daveHost.QueueRedraw();
    }

    private void StartDaveBlink()
    {
        if (_daveHost == null || _daveDefinition == null) return;
        if (_daveDefinition.FindAnimation("anim_blink") == null) return;
        if (_daveBlinkPlayer != null) DetachDaveBlink();
        _daveBlinkPlayer = new ReanimPlayer { Name = "TowDave3200Blink", AutoAdvance = false, Visible = false };
        AddChild(_daveBlinkPlayer);
        // Reanimator: SetFramesForLayer("anim_blink"); PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD; rate 15.
        _daveBlinkPlayer.Configure(_daveDefinition, "anim_blink", loop: false,
            speed: 15f / Math.Max(1f, _daveDefinition.Fps));
        _daveBlinkAttached = _daveHost.AttachInline(_daveBlinkPlayer, "Dave_head");
        if (_daveBlinkAttached)
        {
            _daveHost.HiddenTracks.Add("Dave_eye");
            _daveBlinkPlayer.Visible = true;
            _daveBlinkPlayer.OverlayTransform = _daveHost.GetAttachOverlayTransform("Dave_head", _daveBaseFrameHanding);
            _daveBlinkPlayer.QueueRedraw();
            _daveHost.QueueRedraw();
        }
        else
        {
            RemoveChild(_daveBlinkPlayer);
            _daveBlinkPlayer.QueueFree();
            _daveBlinkPlayer = null;
        }
    }

    private void UpdateDaveBlink(float dt)
    {
        if (_daveBlinkPlayer == null || !IsInstanceValid(_daveBlinkPlayer)) return;
        if (!_daveBlinkAttached) return;
        _daveBlinkPlayer.Advance(dt);
        if (_daveHost != null) _daveBlinkPlayer.OverlayTransform =
            _daveHost.GetAttachOverlayTransform("Dave_head", _daveBaseFrameHanding);
        if (_daveBlinkPlayer.IsFinished) DetachDaveBlink();
    }

    private void DetachDaveBlink()
    {
        if (_daveBlinkAttached && _daveHost != null)
        {
            _daveHost.DetachInline(_daveBlinkPlayer!);
            _daveHost.HiddenTracks.Remove("Dave_eye");
            _daveHost.QueueRedraw();
        }
        _daveBlinkAttached = false;
        if (_daveBlinkPlayer != null && IsInstanceValid(_daveBlinkPlayer))
        {
            if (_daveBlinkPlayer.GetParent() == this) RemoveChild(_daveBlinkPlayer);
            _daveBlinkPlayer.QueueFree();
        }
        _daveBlinkPlayer = null;
    }

    private void RemoveDaveHost()
    {
        Director?.StopSfx("tow_dave_long");
        DetachDaveBlink();
        ReleaseDaveTreeFood();
        if (_daveHost != null && IsInstanceValid(_daveHost))
        {
            RemoveChild(_daveHost);
            _daveHost.QueueFree();
        }
        _daveHost = null;
    }

    /// <summary>CutScene::AdvanceCrazyDaveDialog click on message 3200 (CutScene.cpp:1594-1619).</summary>
    public void AdvanceTutorial()
    {
        if (!_daveMessageActive) return;
        _storeButtonHidden = false; // mStoreButton->mBtnNoDraw = false (1598)
        _menuButtonHidden = false;  // mMenuButton->mBtnNoDraw = false (1597)
        if (_daveMessageIndex == 3200)
        {
            SetTreeFoodRaw(TreeOfWisdomRules.PurchaseCountOffset + 5); // 1005 (PURCHASE_COUNT_OFFSET + 5)
            SaveProfile();
        }
        _daveMessageActive = false;
        _daveMessageIndex = -1;
        if (_daveState == DaveState.HandingTalking || _daveState == DaveState.HandingIdling)
            ReleaseDaveTreeFood(); // CrazyDaveDoneHanding
        if (_daveHost != null && _daveDefinition?.FindAnimation("anim_leave") != null)
        {
            DavePlay("anim_leave", loop: false, rateFramesPerSecond: 24f, blendTicks: 20);
            _daveState = DaveState.Leaving;
        }
        else
        {
            RemoveDaveHost();
            _daveState = DaveState.Off;
        }
        // CrazyDaveLeave -> CrazyDaveStopSound: stops FOLEY_CRAZY_DAVE_SHORT/LONG/EXTRA_LONG/CRAZY.
        Director?.StopSfx("tow_dave_long");
        _cutsceneEvents++;
        GD.Print($"TOW dave3200 done t={_cutsceneTime} foodRaw={GetTreeFoodRaw()} storeHidden=False menuHidden=False " +
                 $"state={_daveState} anim={DaveCurrentAnimation} height={_runtime.Height}");
        // CutScene.cpp:1616-1619: after Dave leaves in TOW -> MakeSureMusicIsPlaying(ZEN_GARDEN).
        Director?.PlayMusicWithFadeIn(ZenMusicTrack, 0.0, 0.0f, 0.5f, 0.5f);
        _hudSignature = long.MinValue;
        QueueRedrawHudIfChanged();
        _hud?.QueueRedraw();
        _daveLayer?.QueueRedraw();
    }

    // ---------------------------------------------------------------- drawing (bubble only when message active)
    private void DrawDave3200(CanvasItem canvas)
    {
        if (!_daveMessageActive) return;
        var h = (float)Math.Ceiling(HalfWidth);
        var bubbleX = DaveRules.BubbleX - h; // same left-anchored dialogue convention as LevelScene.Dave
        var bubbleY = DaveRules.BubbleY;
        if (_texBubble != null) canvas.DrawTexture(_texBubble, new Vector2(bubbleX, bubbleY));
        else canvas.DrawRect(new Rect2(bubbleX, bubbleY, 280f, 183f), new Color(1f, 1f, 0.9f, 0.9f));
        var rect = new Rect2(bubbleX + DaveRules.BubbleTextRelX, bubbleY + DaveRules.BubbleTextRelY,
            DaveRules.BubbleTextWidth, DaveRules.BubbleTextHeight);
        DrawDaveText(canvas, ProcessDaveText(TowString("CRAZY_DAVE_3200")), rect);
        if (_chinese)
        {
            var pf = _menu.Font(CnV2FontText.PromptFontName) ?? _davePromptFont;
            if (pf != null)
            {
                var prompt = "点击继续";
                var ps = CnV2FontText.PromptScale;
                var pb = pf.InkBounds(prompt, ps);
                var pw = CnV2FontText.Measure(pf, prompt, ps);
                var pcenter = bubbleX + DaveRules.ClickPromptRelX + CnV2FontText.PromptXAdjust;
                CnV2FontText.Draw(canvas, pf, prompt,
                    new Vector2(pcenter - pw * 0.5f + pb.Left, bubbleY + DaveRules.ClickPromptRelY + pb.Top), ps, Colors.Black);
            }
        }
        else
        {
            var pf = _davePromptFont;
            if (pf != null)
                pf.DrawCentered(canvas, "click to continue",
                    new Vector2(bubbleX + DaveRules.ClickPromptRelX, bubbleY + DaveRules.ClickPromptRelY), 1f, Colors.Black);
        }
    }

    private void DrawDaveText(CanvasItem canvas, string text, Rect2 rect)
    {
        var font = _daveBubbleFont;
        if (font == null || string.IsNullOrEmpty(text)) return;
        var cnV2 = _chinese && string.Equals(font.Name, CnV2FontText.DialogFontName, StringComparison.OrdinalIgnoreCase);
        var scale = cnV2 ? CnV2FontText.DialogScale : 1f;
        var lines = ZenStrings.Wrap(font, text, rect.Size.X / scale);
        var lineHeight = Math.Max(10f, font.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            var width = cnV2 ? CnV2FontText.Measure(font, line, scale) : font.Measure(line, scale);
            var x = rect.Position.X + (rect.Size.X - width) * 0.5f + (cnV2 ? CnV2FontText.DialogXAdjust : 0f);
            if (cnV2) CnV2FontText.Draw(canvas, font, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
            else font.Draw(canvas, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
        }
    }
}
