using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r67 CrazyDave presentation: original Store_SpeechBubble2 at (285,20), wrapped black
/// BrianneTod16 text in (310,26,233,144), hard-coded "click to continue" at (424,160) with
/// Pico129, then the full CrazyDave reanim at (0,0) (bubble first, Dave on top), mouth
/// override, blink child attached inline to Dave_head, Wallnut/Hammer inline hand props,
/// tutorial advice band + seed-packet arrow, and the seed-slot upsell modal.
/// All timing is read from LevelRuntime (100 Hz); the players never self-advance, so pause /
/// SeekTo / silent replay are frame-deterministic.
/// </summary>
public partial class LevelScene
{
    private LevelDrawLayer? _daveLayer;
    private Node2D? _daveActorLayer;
    private ReanimPlayer? _daveHost;
    private ReanimPlayer? _daveBlinkPlayer;
    private ReanimPlayer? _davePropPlayer;
    private string _davePropKind = string.Empty;
    private MenuFont? _daveBubbleFont;
    private MenuFont? _davePromptFont;
    private int _lastDaveVoiceSerial = -1;
    private int _lastDaveOfferSerial;
    private bool _daveBlinkAttached;
    private string _lastDaveMouthSymbol = string.Empty;
    private string _lastDaveAnim = string.Empty;
    private bool _lastDaveVisible;
    private int _daveBaseFrameIdleHanding;
    private ReanimDefinition? _daveDefinition;
    private AudioStreamPlayer? _daveVoicePlayer;

    private static readonly Rect2 DaveUpsellDialogRect = new(313, 276, 413, 310);
    private static readonly Rect2 DaveUpsellYesRect = new(344, 504, 163, 46);
    private static readonly Rect2 DaveUpsellNoRect = new(520, 504, 163, 46);
    private const int DaveAdviceBandY = 400;
    private const int DaveAdviceBandHeight = 105;

    private void EnsureDaveLayer()
    {
        var def = _assets.Reanim("CrazyDave");
        _daveDefinition = def;
        _daveBubbleFont = _loc.IsChinese
            ? _loc.SmallFont ?? _assets.SmallFont
            : _assets.Font("BrianneTod16") ?? _assets.SmallFont;
        _davePromptFont = _assets.Font("Pico129") ?? _fontPrice;
        _daveLayer = new LevelDrawLayer
        {
            Name = "DaveBubbleLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = 59,
            DrawAction = DrawDaveBubble, ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_daveLayer);
        _daveActorLayer = new Node2D
        {
            Name = "DaveActorLayer", ZIndex = 59, ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_daveActorLayer);
        if (def == null)
        {
            GD.PushWarning("LEVEL dave: CrazyDave reanim missing; dialogue text still works without portrait");
            return;
        }
        _daveBaseFrameIdleHanding = def.FindAnimation("anim_idle_handing")?.StartFrame ?? 0;
        _daveHost = new ReanimPlayer { Name = "CrazyDave", AutoAdvance = false, Visible = false, Position = Vector2.Zero };
        _daveActorLayer.AddChild(_daveHost);
        _daveHost.Configure(def, "anim_idle", loop: true, speed: 1f);
        _daveHost.AutoAdvance = false;
        _daveBlinkPlayer = new ReanimPlayer { Name = "CrazyDaveBlink", AutoAdvance = false, Visible = false, Position = Vector2.Zero };
        _daveActorLayer.AddChild(_daveBlinkPlayer);
        _daveBlinkPlayer.Configure(def, "anim_blink", loop: false, speed: 1f);
        _daveBlinkPlayer.AutoAdvance = false;
        var blinkClip = def.FindAnimation("anim_blink");
        if (blinkClip != null)
            _daveBlinkPlayer.PlayFrameRange("anim_blink", blinkClip.StartFrame, blinkClip.EndFrame, loop: false, speed: 15f / Math.Max(1f, def.Fps));
        _davePropPlayer = new ReanimPlayer { Name = "CrazyDaveHandProp", AutoAdvance = false, Visible = false, Position = Vector2.Zero };
        _daveActorLayer.AddChild(_davePropPlayer);
        _davePropKind = string.Empty;
        GD.Print($"LEVEL dave view reanim=CrazyDave anims={def.Animations.Count} tracks={def.Tracks.Count} " +
                 $"missingImages={def.MissingImageSymbols.Count} bubbleFont={(_daveBubbleFont != null)} promptFont={(_davePromptFont != null)}");
    }

    /// <summary>Called every _Process frame after the runtime advanced (or froze on pause).</summary>
    private void SyncDaveViews()
    {
        if (_daveLayer == null || _runtime == null)
            return;
        _daveLayer.QueueRedraw();

        // Voice channel: one dedicated SFX player; serial bump = new line or silence (leave).
        if (_runtime.DaveVoiceSerial != _lastDaveVoiceSerial)
        {
            _lastDaveVoiceSerial = _runtime.DaveVoiceSerial;
            var file = _runtime.DaveVoiceFile;
            if (string.IsNullOrEmpty(file))
                StopDaveVoice();
            else
                PlayDaveVoice(file);
        }

        if (_daveHost == null || _daveDefinition == null)
            return;
        var visible = _runtime.DaveVisible;
        if (visible != _lastDaveVisible || _daveHost.Visible != visible)
        {
            _lastDaveVisible = visible;
            _daveHost.Visible = visible;
        }
        if (!visible)
        {
            DetachDaveBlink();
            SetDaveProp(string.Empty);
            _lastDaveAnim = string.Empty;
            return;
        }
        var anim = _runtime.DaveAnimation;
        if (anim != _lastDaveAnim)
        {
            _lastDaveAnim = anim;
            if (_daveDefinition.FindAnimation(anim) != null)
                _daveHost.Play(anim, loop: _runtime.DaveAnimationLoop, speed: 1f);
        }
        _daveHost.SeekFramePosition(_runtime.DaveAnimationCursor);

        // Mouth override: only while IDLING/HANDING_IDLING (UpdateCrazyDave).
        var mouth = _runtime.DaveMouthOverride;
        if (!string.Equals(mouth, _lastDaveMouthSymbol, StringComparison.Ordinal))
        {
            _lastDaveMouthSymbol = mouth;
            if (mouth.Length == 0)
                _daveHost.ClearTrackImageOverride("Dave_mouths");
            else if (!_daveHost.SetTrackImageOverride("Dave_mouths", mouth))
                GD.Print($"LEVEL dave mouth override failed symbol={mouth}");
        }

        // Blink: second CrazyDave reanim, anim_blink (148..153), 15 fps attached to Dave_head,
        // host Dave_eye hidden for the duration.
        SyncDaveBlink();
        // Hand prop: Wallnut idle 12fps, or Hammer whack once-and-hold at end.
        SetDaveProp(_runtime.DaveHandProp);
        UpdateDavePropCursor();
    }

    private void SyncDaveBlink()
    {
        if (_daveHost == null || _daveBlinkPlayer == null || _daveDefinition == null)
            return;
        var active = _runtime.DaveBlinkActive;
        if (active)
        {
            if (!_daveBlinkAttached)
            {
                _daveBlinkAttached = true;
                _daveHost.HiddenTracks.Add("Dave_eye");
                if (!_daveHost.AttachInline(_daveBlinkPlayer, "Dave_head"))
                    GD.Print("LEVEL dave blink attach failed");
                _daveBlinkPlayer.Visible = true;
            }
            _daveBlinkPlayer.OverlayTransform = _daveHost.GetAttachOverlayTransform("Dave_head", _daveBaseFrameIdleHanding);
            _daveBlinkPlayer.SeekFramePosition(_runtime.DaveBlinkCursor);
            _daveHost.QueueRedraw();
        }
        else if (_daveBlinkAttached)
        {
            DetachDaveBlink();
        }
    }

    private void DetachDaveBlink()
    {
        if (!_daveBlinkAttached || _daveHost == null || _daveBlinkPlayer == null)
            return;
        _daveBlinkAttached = false;
        _daveHost.DetachInline(_daveBlinkPlayer);
        _daveBlinkPlayer.Visible = false;
        _daveHost.HiddenTracks.Remove("Dave_eye");
        _daveHost.QueueRedraw();
    }

    private void SetDaveProp(string kind)
    {
        if (_davePropPlayer == null || _daveHost == null)
            return;
        if (string.Equals(kind, _davePropKind, StringComparison.Ordinal))
            return;
        if (_davePropKind.Length > 0 && _davePropPlayer.InlineAttached)
            _daveHost.DetachInline(_davePropPlayer);
        _davePropPlayer.Visible = false;
        _davePropKind = kind;
        if (kind.Length == 0)
            return;
        var reanimName = kind == "wallnut" ? "Wallnut" : kind == "hammer" ? "Hammer" : string.Empty;
        if (reanimName.Length == 0)
            return;
        var def = _assets.Reanim(reanimName);
        if (def == null)
        {
            GD.Print($"LEVEL dave hand prop missing reanim={reanimName}");
            return;
        }
        if (kind == "wallnut")
        {
            _davePropPlayer.Configure(def, "anim_idle", loop: true, speed: 1f);
            _davePropPlayer.AutoAdvance = false;
        }
        else
        {
            var anim = def.FindAnimation("anim_whack_zombie");
            if (anim == null)
            {
                GD.Print("LEVEL dave hand prop Hammer anim_whack_zombie missing");
                return;
            }
            _davePropPlayer.Configure(def, "anim_whack_zombie", loop: false, speed: 1f);
            _davePropPlayer.AutoAdvance = false;
            _davePropPlayer.SeekFramePosition(Math.Max(0f, anim.FrameCount - 0.001f));
        }
        _davePropPlayer.Visible = true;
        if (!_daveHost.AttachInline(_davePropPlayer, "Dave_handinghand"))
            GD.Print($"LEVEL dave hand prop attach failed kind={kind}");
        GD.Print($"LEVEL dave hand prop kind={kind} anim={(kind == "wallnut" ? "anim_idle" : "anim_whack_zombie")}");
    }

    private void UpdateDavePropCursor()
    {
        if (_davePropPlayer == null || _daveHost == null || _davePropKind.Length == 0)
            return;
        var offsetX = _davePropKind == "wallnut" ? 100f : 62f;
        var offsetY = _davePropKind == "wallnut" ? 393f : 445f;
        var scale = _davePropKind == "wallnut" ? 1.2f : 1.5f;
        var attach = _daveHost.GetAttachOverlayTransform("Dave_handinghand", _daveBaseFrameIdleHanding);
        _davePropPlayer.OverlayTransform = attach * new Transform2D(0f, new Vector2(scale, scale), 0f, new Vector2(offsetX, offsetY));
        if (_davePropKind == "wallnut" && _davePropPlayer.CurrentAnimation is { } anim)
        {
            var frames = anim.FrameCount;
            var span = Math.Max(1f, frames - 1f);
            var elapsed = _runtime.Tick * 0.01f * 12f;
            _davePropPlayer.SeekFramePosition(elapsed * (span / frames) % span);
        }
    }

    private void DrawDaveBubble(CanvasItem canvas)
    {
        if (_runtime == null || _daveLayer == null)
            return;
        if (!_runtime.DaveVisible)
            return;
        var raw = _runtime.DaveMessageRaw;
        if (!_runtime.DaveDialogueActive || raw.Length == 0)
            return; // DrawCrazyDave only draws the speech bubble while mCrazyDaveMessageText is non-empty
        var bubble = _assets.Texture("Store_SpeechBubble2.png");
        if (bubble != null)
            canvas.DrawTexture(bubble, new Vector2(DaveRules.BubbleX, DaveRules.BubbleY));
        else
            canvas.DrawRect(new Rect2(DaveRules.BubbleX, DaveRules.BubbleY, 280, 183), new Color(1f, 1f, 0.9f, 0.9f));
        var style = DaveRules.Classify(raw, _loc.IsChinese);
        var display = DaveRules.DisplayText(raw);
        var rectX = DaveRules.BubbleX + DaveRules.BubbleTextRelX;
        var rectY = DaveRules.BubbleY + DaveRules.BubbleTextRelY;
        if (style.Shake)
        {
            rectX += (_runtime.Tick & 1);
            rectY += ((_runtime.Tick >> 1) & 1);
        }
        DrawDaveBubbleText(canvas, display, new Rect2(rectX, rectY, DaveRules.BubbleTextWidth, DaveRules.BubbleTextHeight));
        if (!style.NoClick)
        {
            var prompt = _loc.IsChinese ? "点击继续" : "click to continue";
            var promptFont = _loc.IsChinese ? _daveBubbleFont : _davePromptFont ?? _daveBubbleFont;
            if (promptFont != null)
                DrawFontBaselineCentered(canvas, promptFont, prompt,
                    DaveRules.BubbleX + DaveRules.ClickPromptRelX, DaveRules.BubbleY + DaveRules.ClickPromptRelY,
                    _loc.IsChinese ? 0.85f : 1f, Colors.Black);
        }
    }

    private void DrawDaveBubbleText(CanvasItem canvas, string display, Rect2 rect)
    {
        if (_daveBubbleFont == null || display.Length == 0)
            return;
        var scale = _loc.IsChinese ? 1.0f : 1.0f;
        var lines = WrapDaveLines(_daveBubbleFont, display, rect.Size.X / scale);
        var lineHeight = Math.Max(10f, _daveBubbleFont.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
                continue;
            var width = _daveBubbleFont.Measure(line, scale);
            var x = rect.Position.X + (rect.Size.X - width) * 0.5f;
            _daveBubbleFont.Draw(canvas, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
        }
    }

    /// <summary>
    /// PvzpDrawStringWrapped: honour manual newlines; break EN on spaces, CN on characters
    /// when a paragraph still exceeds the 233px bubble width.
    /// </summary>
    private static List<string> WrapDaveLines(MenuFont font, string text, float maxWidth)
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
            if (words.Length > 1 && !ContainsCjk(paragraph))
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

    private static bool ContainsCjk(string text)
    {
        foreach (var ch in text)
            if (ch >= 0x2E80) return true;
        return false;
    }

    /// <summary>DrawOverlay calls this first: original advice is drawn after CrazyDave.</summary>
    private void DrawDaveAdvice(CanvasItem canvas)
    {
        if (_runtime == null)
            return;
        var key = _runtime.DaveAdviceKey;
        if (key.Length == 0)
            return;
        var text = _loc.Text(key, FallbackAdvice(key));
        if (string.IsNullOrEmpty(text))
            return;
        canvas.DrawRect(new Rect2(0, DaveAdviceBandY, ReferenceWidth, DaveAdviceBandHeight), new Color(0f, 0f, 0f, 0.5f));
        if (_fontHint == null)
            return;
        var lines = text.Replace("\r", string.Empty).Trim().Split('\n')
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0)
            return;
        var scale = lines.Count > 1 ? 0.62f : 0.8f;
        var lineHeight = _fontHint.LineHeight * scale * 1.05f;
        var centerY = DaveAdviceBandY + DaveAdviceBandHeight * 0.5f;
        var top = centerY - (lines.Count - 1) * lineHeight * 0.5f;
        for (var i = 0; i < lines.Count; i++)
            _fontHint.DrawCenteredWithOutline(canvas, lines[i], new Vector2(400, top + i * lineHeight), scale,
                new Color(0.976f, 0.941f, 0.667f), Colors.Black, 3);
        if (_runtime.DaveMoreSunArrowVisible && _runtime.DaveMoreSunArrowAvailable)
            DrawDaveArrow(canvas);
        else if (_runtime.DaveShovelTutorialActive && _runtime.DaveShovelPickupState)
            DrawDaveShovelArrow(canvas);
    }

    /// <summary>Board::SetTutorialState SHOVEL_PICKUP TutorialArrowShow: anchor
    /// (rect.x + width/2 - 25, rect.y + height - 65) + particle emitter (25,80) = arrow centre
    /// at (button centre x, button bottom + 15), bobbing 0..10px over 40 ticks.</summary>
    private void DrawDaveShovelArrow(CanvasItem canvas)
    {
        var arrow = _assets.Texture(_runtime.DaveMoreSunArrowTexture);
        if (arrow == null)
            return;
        var rect = ShovelButtonRect();
        var phase = (_runtime.Tick % 40) / 40f;
        var t = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
        var weak = t * t * (3f - 2f * t);
        var center = new Vector2(rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + rect.Size.Y + 15f + 10f * weak);
        canvas.DrawTexture(arrow, new Vector2(center.X - arrow.GetWidth() * 0.5f, center.Y - arrow.GetHeight() * 0.5f),
            new Color(1f, 0.9f, 0.4f, 1f));
    }

    private static string FallbackAdvice(string key) => key switch
    {
        "ADVICE_PLANT_SUNFLOWER4" => "Try to plant at least 3 sunflowers!",
        "ADVICE_PLANT_SUNFLOWER5" => "Planting sunflowers will improve your chances of surviving the zombie attack!",
        "ADVICE_CLICK_SHOVEL" => "Click on the shovel to pick it up!",
        "ADVICE_CLICK_PLANT" => "Click on a plant to remove it!",
        "ADVICE_KEEP_DIGGING" => "Keep digging until your lawn is clear of plants!",
        _ => key,
    };

    private void DrawDaveArrow(CanvasItem canvas)
    {
        if (_daveLayer == null || _runtime == null)
            return;
        var slot = _runtime.DaveMoreSunSlotIndex;
        if (slot < 0 || slot >= _runtime.BattleCards.Count)
            return;
        var arrow = _assets.Texture(_runtime.DaveMoreSunArrowTexture);
        if (arrow == null)
            return;
        var card = CardArtRect(slot);
        // PARTICLE_SEED_PACKET_PICK: emitterOffset (25,80), particleFields y 0->10->0 over 40 ticks.
        var phase = (_runtime.DaveMoreSunArrowTicks % 40) / 40f;
        var t = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
        var weak = t * t * (3f - 2f * t); // CURVE_EASE_IN_OUT_WEAK approximation
        var bob = 10f * weak;
        var center = new Vector2(card.Position.X + 25f, card.Position.Y + 80f + bob);
        canvas.DrawTexture(arrow, new Vector2(center.X - arrow.GetWidth() * 0.5f, center.Y - arrow.GetHeight() * 0.5f),
            new Color(1f, 0.9f, 0.4f, 1f));
    }

    private void DrawDaveUpsellModal(CanvasItem canvas)
    {
        if (_runtime == null)
            return;
        var offer = _runtime.DavePendingOffer;
        if (offer == null)
            return;
        var dialog = DaveUpsellDialogRect;
        DrawNativeDialogFrame(canvas, dialog);
        var titleFont = _loc.IsChinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontSmall
            : _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
        var bodyFont = _loc.IsChinese
            ? _assets.Font("cn15") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var title = DaveRules.Money(_runtime.DaveOfferCost);
        var body = _loc.Text("UPGRADE_DIALOG_BODY", "Upgrade to {SLOTS} seed slots?")
            .Replace("{SLOTS}", _runtime.DaveOfferSlots.ToString(), StringComparison.Ordinal).Trim();
        if (_loc.IsChinese)
        {
            DrawFontBaselineCenteredWithOutline(canvas, titleFont, title, centerX, dialog.Position.Y + 107f, 1f, ink, Colors.Black, 1);
            DrawFontBaselineCenteredWithOutline(canvas, bodyFont, body, centerX, dialog.Position.Y + 147f, 1f, ink, Colors.Black, 1);
        }
        else
        {
            DrawFontBaselineCentered(canvas, titleFont, title, centerX, dialog.Position.Y + 107f, 1f, ink);
            var lines = WrapDaveLines(bodyFont ?? _fontSmall!, body, dialog.Size.X - 60f);
            for (var i = 0; i < lines.Count; i++)
                DrawFontBaselineCentered(canvas, bodyFont, lines[i], centerX, dialog.Position.Y + 141f + i * 24f, 1f, ink);
        }
        var mouse = GetLocalMousePosition();
        var yesLabel = _loc.Text("DIALOG_BUTTON_YES", "YES").Trim();
        var noLabel = _loc.Text("DIALOG_BUTTON_NO", "NO").Trim();
        var yesHover = DaveUpsellYesRect.HasPoint(mouse);
        var noHover = DaveUpsellNoRect.HasPoint(mouse);
        DrawStoneButton(canvas, DaveUpsellYesRect, yesLabel, _daveLeftHeld && yesHover, yesHover);
        DrawStoneButton(canvas, DaveUpsellNoRect, noLabel, _daveLeftHeld && noHover, noHover);
    }

    private bool _daveLeftHeld;

    // ---- input hooks (called from LevelScene._GuiInput / _UnhandledKeyInput) ------------
    private bool HandleDaveIntroClick(Vector2 position, MouseButton button)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Intro)
            return false;
        if (_runtime.DaveOfferPending)
        {
            if (button != MouseButton.Left)
                return true;
            if (DaveUpsellYesRect.HasPoint(position))
                _runtime.AnswerDaveUpgrade(true);
            else if (DaveUpsellNoRect.HasPoint(position))
                _runtime.AnswerDaveUpgrade(false);
            return true;
        }
        if (_runtime.DaveDialogueActive)
        {
            if (button == MouseButton.Left)
                _runtime.AdvanceDaveDialogue();
            return true;
        }
        if (_runtime.DaveShovelTutorialActive)
        {
            if (button == MouseButton.Right)
            {
                if (_runtime.ShovelSelected)
                    _runtime.CancelBattleSelection();
                return true;
            }
            if (button != MouseButton.Left)
                return true;
            if (_runtime.ShovelSelected)
            {
                _runtime.TryUseShovelAt(position);
                return true;
            }
            if (IsShovelButtonVisible() && ShovelButtonRect().HasPoint(position))
                _runtime.SelectShovel();
            return true;
        }
        return false;
    }

    private void HandleDaveUpgradeAnswered(DaveUpgradeResult result)
    {
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            if (result.Accepted)
            {
                if (UserProfileStore.TrySpendCoins(profile, result.Cost))
                {
                    profile.Purchases = Math.Clamp(profile.Purchases + 1, 0, 4);
                }
                else
                {
                    GD.PushWarning($"LEVEL dave persist: wallet no longer covers {result.Cost}; purchase not applied");
                }
            }
            else
            {
                profile.DidntPurchasePacketUpgrade = Math.Max(0, profile.DidntPurchasePacketUpgrade + 1);
            }
            UserProfileStore.Save(profile);
            var reloaded = UserProfileStore.LoadOrCreate();
            // r70: the Save above is the one persistence point. Mirror the already-saved values
            // into the live runtime (wallet/HUD, packet tier, same-run chooser decision) without
            // writing again or firing another answer event; replay never runs this handler.
            _runtime?.SyncPersistedProfileAfterDaveAnswer(reloaded.Coins, reloaded.Purchases,
                reloaded.CoinsEarnedTotal, reloaded.DidntPurchasePacketUpgrade);
            GD.Print($"LEVEL dave persist id={result.OfferId} accepted={result.Accepted} cost={result.Cost} " +
                     $"diskCoins={reloaded.Coins} diskPurchases={reloaded.Purchases} " +
                     $"diskDeclines={reloaded.DidntPurchasePacketUpgrade}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL dave persist failed: {exception.Message}");
        }
    }

    // ---- Dave voice channel (dedicated SFX player owned by LevelScene) -------------------
    private void PlayDaveVoice(string file)
    {
        var stream = _assets.Sound(file, warn: false);
        if (stream == null)
        {
            GD.PushWarning($"LEVEL dave voice missing {file}");
            return;
        }
        _daveVoicePlayer ??= MakeDaveVoicePlayer();
        _daveVoicePlayer.Stream = stream;
        _daveVoicePlayer.VolumeDb = -1f;
        _daveVoicePlayer.PitchScale = 1f;
        _daveVoicePlayer.Play();
        _audio.CueLog.Add("dave_voice:" + file);
        GD.Print($"LEVEL dave voice play={file}");
    }

    private AudioStreamPlayer MakeDaveVoicePlayer()
    {
        var player = new AudioStreamPlayer
        {
            Name = "DaveVoicePlayer", Bus = "Sfx", ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(player);
        return player;
    }

    private void StopDaveVoice()
    {
        if (_daveVoicePlayer != null && GodotObject.IsInstanceValid(_daveVoicePlayer))
            _daveVoicePlayer.Stop();
    }
}
