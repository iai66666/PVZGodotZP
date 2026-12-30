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
    private int _lastDaveClipSerial;
    private int _lastDaveClipTicks;
    private bool _lastDaveVisible;
    private int _daveBaseFrameIdleHanding;
    private ReanimDefinition? _daveDefinition;
    private AudioStreamPlayer? _daveVoicePlayer;
    // r113 diagnostics (content-root local coords): what the last draw actually used, for the real-window probe.
    internal Rect2 DaveBubbleLastDrawRect { get; private set; }
    internal Rect2 DaveAdviceLastTextRect { get; private set; }
    internal Vector2 DaveLastArrowCenter { get; private set; }

    private static readonly Rect2 DaveUpsellDialogRect = new(313, 276, 413, 310);
    private static readonly Rect2 DaveUpsellYesRect = new(344, 504, 163, 46);
    private static readonly Rect2 DaveUpsellNoRect = new(520, 504, 163, 46);
    // r108: Dave's seed-slot upsell is a fixed modal again — no DialogDrag state (default off).
    // MessageWidget.cpp:409-417 HINT_STAY: y527 h55; :396-407 TUTORIAL_LATER*: y476 h100.
    // :467-471 colour/alpha pulse; :480-486 bar RGBA(0,0,0,128), text rect shifted by textOffsetY -4.
    internal const int DaveAdviceTextOffsetY = -4;
    internal const int DaveAdviceMinAlpha = 192;
    internal const int DaveAdviceMaxAlpha = 255;
    internal const int DaveAdvicePulseTicks = 75;
    internal const float DaveAdviceAscentPadding = 3f; // HouseofTerror28 descriptor ascentPadding

    private void EnsureDaveLayer()
    {
        var def = _assets.Reanim("CrazyDave");
        _daveDefinition = def;
        // CN V2 Dave bubble: gdi42 style 2 = font3 (cn36) at 1/2; click prompt style 19 =
        // font1 (cn12) at 1.0. (Earlier CN path drew both with cn12.)
        _daveBubbleFont = _loc.IsChinese
            ? _assets.Font(CnV2FontText.DialogFontName) ?? _loc.SmallFont ?? _assets.SmallFont
            : _assets.Font("BrianneTod16") ?? _assets.SmallFont;
        _davePromptFont = _assets.Font("Pico129") ?? _fontPrice;
        _daveLayer = new LevelDrawLayer
        {
            Name = "DaveBubbleLayer", MouseFilter = MouseFilterEnum.Ignore, ZIndex = LevelLayerZ.Dave,
            DrawAction = DrawDaveBubble, ProcessMode = ProcessModeEnum.Always,
        };
        AddChild(_daveLayer);
        _daveActorLayer = new Node2D
        {
            Name = "DaveActorLayer", ZIndex = LevelLayerZ.Dave, ProcessMode = ProcessModeEnum.Always,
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
        // r113: the whole Dave actor stack (portrait, blink overlay, inline hand props) follows the
        // left-anchored HUD rule: content x - O. At 4:3 O=0 -> original (0,0) unchanged. The root
        // itself stays centered at (O,0), so the portrait is back at logical screen x=0 in 16:9.
        if (_daveActorLayer != null)
            _daveActorLayer.Position = new Vector2(-WsOffsetX, 0f);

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
            _lastDaveClipSerial = _runtime.DaveClipSerial;
            _lastDaveClipTicks = _runtime.DaveAnimationTicks;
            return;
        }
        var anim = _runtime.DaveAnimation;
        var clipSerial = _runtime.DaveClipSerial;
        // Every source clip start carries its PlayReanim blend time: 50 ticks for every new
        // spoken line (even when the animation name is unchanged), 20 when Talk ends back at
        // idle or Dave leaves, and 0 for entering. Snapshot before Play; Play keeps the blend.
        var newClip = clipSerial != _lastDaveClipSerial;
        if (newClip || anim != _lastDaveAnim)
        {
            _lastDaveAnim = anim;
            if (_daveDefinition.FindAnimation(anim) != null)
            {
                if (newClip && _runtime.DaveClipBlendTicks > 0)
                    _daveHost.StartBlend(_runtime.DaveClipBlendTicks);
                _daveHost.Play(anim, loop: _runtime.DaveAnimationLoop, speed: 1f);
                if (newClip)
                    _lastDaveClipTicks = 0;
            }
        }
        _lastDaveClipSerial = clipSerial;
        // StartBlend counts down once per 100 Hz update of the NEW clip. The global animation
        // clock also advances on ticks before a mid-frame line change, so subtracting its render
        // delta shortened 50 to 48/49. Follow the current clip's own tick counter instead.
        var animationTicks = _runtime.DaveAnimationTicks;
        var tickDelta = animationTicks - _lastDaveClipTicks;
        if (tickDelta > 0)
        {
            for (var i = 0; i < tickDelta && _daveHost.HasActiveBlend; i++)
                _daveHost.StepBlendTick();
        }
        _lastDaveClipTicks = animationTicks;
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
        DaveBubbleLastDrawRect = default;
        if (_runtime == null || _daveLayer == null)
            return;
        if (!_runtime.DaveVisible)
            return;
        var raw = _runtime.DaveMessageRaw;
        if (!_runtime.DaveDialogueActive || raw.Length == 0)
            return; // DrawCrazyDave only draws the speech bubble while mCrazyDaveMessageText is non-empty
        // r113: left-anchor every dialogue bubble (all lines / styles) with the battle left HUD.
        // O = 0 in 4:3, so the original (285,20) rectangle is unchanged there; 16:9 content x-O
        // lands at the same logical screen x as the 4:3 layout (285..565), not 418..698.
        var bubbleX = DaveRules.BubbleX - WsOffsetX;
        var bubbleY = DaveRules.BubbleY;
        var bubble = _assets.Texture("Store_SpeechBubble2.png");
        if (bubble != null)
            canvas.DrawTexture(bubble, new Vector2(bubbleX, bubbleY));
        else
            canvas.DrawRect(new Rect2(bubbleX, bubbleY, 280, 183), new Color(1f, 1f, 0.9f, 0.9f));
        DaveBubbleLastDrawRect = new Rect2(bubbleX, bubbleY, bubble?.GetWidth() ?? 280, bubble?.GetHeight() ?? 183);
        var style = DaveRules.Classify(raw, _loc.IsChinese);
        var display = DaveRules.DisplayText(raw);
        var rectX = bubbleX + DaveRules.BubbleTextRelX;
        var rectY = bubbleY + DaveRules.BubbleTextRelY;
        if (style.Shake)
        {
            rectX += (_runtime.Tick & 1);
            rectY += ((_runtime.Tick >> 1) & 1);
        }
        DrawDaveBubbleText(canvas, display, new Rect2(rectX, rectY, DaveRules.BubbleTextWidth, DaveRules.BubbleTextHeight));
        if (!style.NoClick)
        {
            if (_loc.IsChinese)
            {
                // CN V2 gdi42 style 19: font1 (= cn12) at 1.0 with cell_w advance and a small x pull.
                var prompt = "点击继续";
                var promptFont = _assets.Font(CnV2FontText.PromptFontName) ?? _loc.SmallFont;
                if (promptFont != null)
                {
                    var pscale = CnV2FontText.PromptScale;
                    var pbounds = promptFont.InkBounds(prompt, pscale);
                    var pwidth = CnV2FontText.Measure(promptFont, prompt, pscale);
                    var pcenter = bubbleX + DaveRules.ClickPromptRelX + CnV2FontText.PromptXAdjust;
                    CnV2FontText.Draw(canvas, promptFont, prompt,
                        new Vector2(pcenter - pwidth * 0.5f + pbounds.Left,
                            bubbleY + DaveRules.ClickPromptRelY + pbounds.Top),
                        pscale, Colors.Black);
                }
            }
            else
            {
                var promptFont = _davePromptFont ?? _daveBubbleFont;
                if (promptFont != null)
                    DrawFontBaselineCentered(canvas, promptFont, "click to continue",
                        bubbleX + DaveRules.ClickPromptRelX, bubbleY + DaveRules.ClickPromptRelY,
                        1f, Colors.Black);
            }
        }
    }

    private void DrawDaveBubbleText(CanvasItem canvas, string display, Rect2 rect)
    {
        if (_daveBubbleFont == null || display.Length == 0)
            return;
        // CN V2 gdi42 style 2: font3 (cn36) at 0.5, cell_w advance, x-4; black fill.
        var cnV2 = _loc.IsChinese;
        var scale = cnV2 ? CnV2FontText.DialogScale : 1.0f;
        var lines = WrapDaveLines(_daveBubbleFont, display, rect.Size.X / scale);
        var lineHeight = Math.Max(10f, _daveBubbleFont.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Position.Y + Math.Max(0f, (rect.Size.Y - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0)
                continue;
            var width = cnV2 ? CnV2FontText.Measure(_daveBubbleFont, line, scale) : _daveBubbleFont.Measure(line, scale);
            var x = rect.Position.X + (rect.Size.X - width) * 0.5f + (cnV2 ? CnV2FontText.DialogXAdjust : 0f);
            if (cnV2)
                CnV2FontText.Draw(canvas, _daveBubbleFont, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
            else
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

    /// <summary>Original MessageWidget::Draw text layout (EN): the band rect is shifted by textOffsetY
    /// and PvzpDrawStringWrapped(DS_ALIGN_CENTER_VERTICAL_MIDDLE) centres the block using the font's
    /// ascent/ascentPadding/lineSpacing. HouseofTerror28 (ascent 41, ascentPadding 3, lineSpacing 57)
    /// therefore draws the HINT_STAY line at glyph ink top y520, identical to the reference frame.
    /// CN uses the localized hint face (cn24b) with the same metric-based centring.</summary>
    private void DrawDaveAdvice(CanvasItem canvas)
    {
        DaveAdviceLastTextRect = default;
        DaveLastArrowCenter = default;
        if (_runtime == null)
            return;
        var key = _runtime.DaveAdviceKey;
        if (key.Length == 0)
            return;
        var text = _loc.Text(key, FallbackAdvice(key));
        if (string.IsNullOrEmpty(text))
            return;
        var font = _fontAdvice ?? _fontHint;
        var style = _runtime.DaveAdviceBandStyle;
        var bandY = DaveAdviceBandYFor(style);
        var bandHeight = DaveAdviceBandHeightFor(style);
        // r141: the advice MessageWidget is centred on the whole visible screen (like
        // BoardAdvice), not on the left-anchored HUD group. r113 mistakenly shifted this
        // subtitle text by -O, making 1-5's opening shovel advice sit at 16:9 content x267
        // instead of the visible centre 400. Keep the dark strip full-span and centre every
        // wrapped line on the same visible span at 4:3 and 16:9, EN and CN.
        var visibleSpan = WsSpan();
        var centreX = visibleSpan.GetCenter().X;
        canvas.DrawRect(new Rect2(visibleSpan.Position.X, bandY, visibleSpan.Size.X, bandHeight), new Color(0f, 0f, 0f, 128f / 255f));
        if (font == null)
            return;
        var cnV2 = _loc.IsChinese;
        var scale = cnV2 ? CnV2FontText.AdviceScale : 1f;
        var lines = WrapDaveLines(font, text.Replace("\r", string.Empty).Trim(), visibleSpan.Size.X / scale)
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0)
            return;
        // PvzpDrawStringWrapped vertical centring (EN): returned block height = descent + ascent -
        // ascentPadding + (n-1)*lineSpacing = glyphHeight - padding + (n-1)*lineSpacing.
        // HouseofTerror28 glyph height is 54 (not its 57 line box): single HINT_STAY line →
        // shift 2, glyph top 522, which overlays the original en_31 frame with IoU 0.998.
        // CN V2 gdi42 style 18 draws font3 (= cn36) at 7/9 for both HINT_STAY and
        // TUTORIAL_LATER; the scaled cell block is centred in the same band.
        var lineSpacing = font.LineHeight * scale;
        var glyphHeight = DaveAdviceGlyphHeight(font) * scale;
        var inkBlock = glyphHeight + (lines.Count - 1) * lineSpacing;
        var bounds0 = font.InkBounds(lines[0], scale);
        float firstInkTop;
        if (cnV2)
        {
            firstInkTop = bandY + MathF.Floor((bandHeight - inkBlock) * 0.5f + CnV2FontText.AdviceYAdjust);
        }
        else
        {
            var blockHeight = inkBlock - DaveAdviceAscentPadding;
            var shift = (int)((bandHeight - blockHeight) / 2f);
            var firstOriginY = bandY + DaveAdviceTextOffsetY + shift + (font.Base - DaveAdviceAscentPadding);
            firstInkTop = firstOriginY + bounds0.Top;
        }
        // MessageWidget.cpp:467-470: alpha = AnimateCurve(75,0,mainCounter%75,192,255,CURVE_BOUNCE_SLOW_MIDDLE).
        // Board::mMainCounter advances only in the playing scene → use BattleTick (0 in the intro tutorial).
        var color = DaveAdviceTextColorAt(_runtime.BattleTick);
        var inkMinX = float.MaxValue;
        var inkMaxX = float.MinValue;
        for (var i = 0; i < lines.Count; i++)
        {
            var bounds = font.InkBounds(lines[i], scale);
            // CN V2 centres the gdi42 cell_w advance (36, not the exported 37); EN keeps InkBounds.
            var inkLeft = (cnV2
                ? centreX - CnV2FontText.Measure(font, lines[i], scale) * 0.5f + bounds.Left + CnV2FontText.AdviceXAdjust
                : centreX - (bounds.Right - bounds.Left) * 0.5f);
            var inkTop = firstInkTop + i * lineSpacing + (bounds.Top - bounds0.Top);
            inkMinX = MathF.Min(inkMinX, inkLeft);
            inkMaxX = MathF.Max(inkMaxX, inkLeft + (bounds.Right - bounds.Left));
            if (cnV2)
                CnV2FontText.DrawWithOutline(canvas, font, lines[i], new Vector2(inkLeft, inkTop), scale, color, Colors.Black, 1);
            else
                font.Draw(canvas, lines[i], new Vector2(inkLeft, inkTop), scale, color);
        }
        if (inkMinX < float.MaxValue)
            DaveAdviceLastTextRect = new Rect2(inkMinX, firstInkTop, Math.Max(0f, inkMaxX - inkMinX), inkBlock);
        if (_runtime.DaveMoreSunArrowVisible && _runtime.DaveMoreSunArrowAvailable)
            DrawDaveArrow(canvas);
        else if (_runtime.DaveShovelTutorialActive && _runtime.DaveShovelPickupState)
            DrawDaveShovelArrow(canvas);
    }

    internal Rect2 BoardAdviceLastTextRect { get; private set; }
    internal Rect2 BoardAdviceLastBandRect { get; private set; }

    /// <summary>r118: original Board::DisplayAdvice plain text (MESSAGE_STYLE_HINT_FAST,
    /// MessageWidget::Draw 409-417 / 467-487): the same y527 h55 black-128 band, HouseofTerror28
    /// font, (253,245,173) fill with the 75-tick pulse, centred wrapped text with textOffsetY -4.
    /// The key is translated through the normal game localization channel (cn_shared strings
    /// already contain the five water advice keys; English comes from EnglishDefaults).</summary>
    private void DrawBoardAdvice(CanvasItem canvas)
    {
        BoardAdviceLastTextRect = default;
        BoardAdviceLastBandRect = default;
        if (_runtime == null)
            return;
        var key = _runtime.BoardAdviceKey;
        if (key.Length == 0 || _runtime.BoardAdviceTicksRemaining <= 0)
            return;
        var text = !string.IsNullOrEmpty(_runtime.BoardAdviceText)
            ? _runtime.BoardAdviceText
            : _loc.Text(key, string.Empty);
        if (string.IsNullOrEmpty(text))
            return;
        // v1.0.21 MessageWidget MESSAGE_STYLE_SLOT_MACHINE: HouseofTerror16, yellow,
        // center x=340 near the top, 750-tick pulse. No black band and no outline.
        if (_runtime.BoardAdviceSlotMachine)
        {
            DrawSlotMachineAdvice(canvas, text, WsSpan());
            return;
        }
        var font = _fontAdvice ?? _fontHint;
        // Local 1051 MessageWidget::Draw 0x4599e0 band table:
        //   styles 1/2 (TUTORIAL_LEVEL1 / _STAY) -> y400 h110
        //   styles 3/4/5/9/10/11 (TUTORIAL_LEVEL2 / LATER / TALL) -> y476 h100
        //   styles 6/7/8 (HINT_LONG / HINT_FAST / HINT_STAY) -> y527 h55
        //   styles 0xc/0xd (BIG_MIDDLE / BIG_MIDDLE_FAST) -> y300 h110, textOffsetY 0
        // Every other style keeps the shared interior textOffsetY=-4. 1-1/1-2 tutorials reuse
        // this exact MessageWidget band/font/colour/pulse/centring path via BoardAdviceStyle.
        var messageStyle = _runtime.BoardAdviceMessageStyle;
        var bigMiddle = messageStyle is BoardAdviceStyle.BigMiddle or BoardAdviceStyle.BigMiddleFast;
        var level1 = messageStyle is BoardAdviceStyle.TutorialLevel1 or BoardAdviceStyle.TutorialLevel1Stay;
        var tallUnlock = messageStyle is BoardAdviceStyle.HintTallUnlock or BoardAdviceStyle.TutorialLevel2
            or BoardAdviceStyle.TutorialLater or BoardAdviceStyle.TutorialLaterStay;
        var bandY = bigMiddle ? 300 : level1 ? 400 : (tallUnlock ? 476 : 527);
        var bandHeight = bigMiddle ? 110 : level1 ? 110 : (tallUnlock ? 100 : 55);
        var textOffsetY = bigMiddle ? 0 : DaveAdviceTextOffsetY;
        // r119: Board::DisplayAdvice is a plain message widget centred on the player's whole
        // screen, unlike Crazy Dave's r113 left-anchored portrait/bubble/tutorial copy. In the
        // content-root coordinate system the real visible span is symmetric around x=400 at
        // both 4:3 [0,800] and 16:9 [-O,800+O] (O=133 at 1280x720/1920x1080 wide), so its
        // centre is span.GetCenter().X, never 400-O. BoardAdvice used to inherit Dave's
        // daveShiftX=-WsOffsetX and moved every localized HINT_FAST label O pixels left while
        // the black band (already drawn over WsSpan) stayed full-screen. Keep the band, wrap
        // width and per-line ink centring on the same visible span for all advice keys,
        // languages and both live/paused states.
        var visibleSpan = WsSpan();
        var centreX = visibleSpan.GetCenter().X;
        BoardAdviceLastBandRect = new Rect2(visibleSpan.Position.X, bandY, visibleSpan.Size.X, bandHeight);
        canvas.DrawRect(BoardAdviceLastBandRect, new Color(0f, 0f, 0f, 128f / 255f));
        if (font == null)
            return;
        var cnV2 = _loc.IsChinese;
        var scale = cnV2 ? CnV2FontText.AdviceScale : 1f;
        var lines = WrapDaveLines(font, text.Replace("\r", string.Empty).Trim(), visibleSpan.Size.X / scale)
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0)
            return;
        var lineSpacing = font.LineHeight * scale;
        var glyphHeight = DaveAdviceGlyphHeight(font) * scale;
        var inkBlock = glyphHeight + (lines.Count - 1) * lineSpacing;
        var bounds0 = font.InkBounds(lines[0], scale);
        float firstInkTop;
        if (cnV2)
        {
            firstInkTop = bandY + MathF.Floor((bandHeight - inkBlock) * 0.5f + CnV2FontText.AdviceYAdjust);
        }
        else
        {
            var blockHeight = inkBlock - DaveAdviceAscentPadding;
            var shift = (int)((bandHeight - blockHeight) / 2f);
            var firstOriginY = bandY + textOffsetY + shift + (font.Base - DaveAdviceAscentPadding);
            firstInkTop = firstOriginY + bounds0.Top;
        }
        var color = DaveAdviceTextColorAt(_runtime.BattleTick);
        var inkMinX = float.MaxValue;
        var inkMaxX = float.MinValue;
        for (var i = 0; i < lines.Count; i++)
        {
            var bounds = font.InkBounds(lines[i], scale);
            var inkLeft = cnV2
                ? centreX - CnV2FontText.Measure(font, lines[i], scale) * 0.5f + bounds.Left + CnV2FontText.AdviceXAdjust
                : centreX - (bounds.Right - bounds.Left) * 0.5f;
            var inkTop = firstInkTop + i * lineSpacing + (bounds.Top - bounds0.Top);
            inkMinX = MathF.Min(inkMinX, inkLeft);
            inkMaxX = MathF.Max(inkMaxX, inkLeft + (bounds.Right - bounds.Left));
            if (cnV2)
                CnV2FontText.DrawWithOutline(canvas, font, lines[i], new Vector2(inkLeft, inkTop), scale, color, Colors.Black, 1);
            else
                font.Draw(canvas, lines[i], new Vector2(inkLeft, inkTop), scale, color);
        }
        if (inkMinX < float.MaxValue)
            BoardAdviceLastTextRect = new Rect2(inkMinX, firstInkTop, Math.Max(0f, inkMaxX - inkMinX), inkBlock);
    }

    /// <summary>Original ImageFont mHeight for the advice face: max glyph cell height (HouseofTerror28
    /// = 54, cn24b = 24), distinct from the BMFont line box (LineHeight 57 / 24).</summary>
    internal static float DaveAdviceGlyphHeight(MenuFont font)
    {
        var bounds = font.InkBounds("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", 1f);
        return bounds.Bottom - bounds.Top;
    }

    /// <summary>Original MessageWidget::Draw bands for the Dave tutorial Advice key.</summary>
    internal static int DaveAdviceBandYFor(DaveAdviceBandStyle style) =>
        style == DaveAdviceBandStyle.TutorialLater ? 476 : 527;
    internal static int DaveAdviceBandHeightFor(DaveAdviceBandStyle style) =>
        style == DaveAdviceBandStyle.TutorialLater ? 100 : 55;

    /// <summary>PvzpAnimateCurve(75,0,mainCounter%75,192,255,CURVE_BOUNCE_SLOW_MIDDLE): min 192 at
    /// age 0, max 255 at 37/38, back to 192 at 74 — the original 75-tick 100 Hz advice pulse.</summary>
    internal static int DaveAdviceAlphaAt(int mainCounter)
    {
        var age = ((mainCounter % DaveAdvicePulseTicks) + DaveAdvicePulseTicks) % DaveAdvicePulseTicks;
        var t = 1f - age / (float)DaveAdvicePulseTicks;
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (int)MathF.Round(DaveAdviceMinAlpha + (DaveAdviceMaxAlpha - DaveAdviceMinAlpha) * warped, MidpointRounding.AwayFromZero);
    }

    internal static Color DaveAdviceTextColorAt(int mainCounter) =>
        new(253f / 255f, 245f / 255f, 173f / 255f, DaveAdviceAlphaAt(mainCounter) / 255f);

    /// <summary>SeedPacketPick.xml Arrow particleStretch = -1 (VSeedPacketPick), so the two
    /// tutorial pick arrows are flipped vertically about their centre. Only these two call this
    /// helper; AwardPickupArrow / SeedPacket.xml / CoinPickupArrow / UpsellArrow stay unflipped.</summary>
    private static void DrawSeedPacketPickArrow(CanvasItem canvas, Texture2D arrow, Vector2 center, Color tint)
    {
        canvas.DrawSetTransform(center, 0f, new Vector2(1f, -1f));
        canvas.DrawTexture(arrow, new Vector2(-arrow.GetWidth() * 0.5f, -arrow.GetHeight() * 0.5f), tint);
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>v1.0.23 1-1/1-2 Board::SetTutorialState TutorialArrowShow: PARTICLE_SEED_PACKET_PICK
    /// at seed packet slot (emitter offset 25,80; 0->10->0 bob over 40 ticks). Reuses the
    /// existing SeedPacketPick arrow texture/renderer (same as MoreSun/shovel arrows).</summary>
    private void DrawTutorialArrow(CanvasItem canvas)
    {
        // v1.0.27 C04: Board::ZombiesWon 5134 calls TutorialArrowRemove(); the 1-1 yellow
        // seed-packet arrow stayed on top of the loss cutscene for the whole 11 s.
        if (_runtime == null || !_runtime.TutorialArrowVisible || _runtime.HouseEntryActive)
            return;
        var slot = _runtime.TutorialArrowSlot;
        if (slot < 0 || slot >= _runtime.BattleCards.Count)
            return;
        var arrow = _assets.Texture(_runtime.DaveMoreSunArrowTexture);
        if (arrow == null)
            return;
        var card = CardArtRect(slot);
        var phase = (_runtime.TutorialArrowTicks % 40) / 40f;
        var t = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
        var weak = t * t * (3f - 2f * t);
        var bob = 10f * weak;
        var center = new Vector2(card.Position.X + 25f - WsOffsetX, card.Position.Y + 80f + bob);
        DaveLastArrowCenter = center;
        DrawSeedPacketPickArrow(canvas, arrow, center, new Color(1f, 0.9f, 0.4f, 1f));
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
        // r104: the shovel button is drawn in the left-anchored HUD space (shift -O).
        var center = new Vector2(rect.Position.X + rect.Size.X * 0.5f - WsOffsetX, rect.Position.Y + rect.Size.Y + 15f + 10f * weak);
        DaveLastArrowCenter = center;
        DrawSeedPacketPickArrow(canvas, arrow, center, new Color(1f, 0.9f, 0.4f, 1f));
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
        // r104: packet slots are drawn in the left-anchored HUD space (shift -O).
        var center = new Vector2(card.Position.X + 25f - WsOffsetX, card.Position.Y + 80f + bob);
        DaveLastArrowCenter = center;
        DrawSeedPacketPickArrow(canvas, arrow, center, new Color(1f, 0.9f, 0.4f, 1f));
    }

    private void DrawDaveUpsellModal(CanvasItem canvas)
    {
        if (_runtime == null)
            return;
        var offer = _runtime.DavePendingOffer;
        if (offer == null)
            return;
        var dialog = DaveUpsellDialogRect;
        // r108: the modal is drawn at its fixed rect again (no drag offset).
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
        DrawStoneButton(canvas, DaveUpsellYesRect, yesLabel, false, yesHover);
        DrawStoneButton(canvas, DaveUpsellNoRect, noLabel, false, noHover);
    }

    // ---- input hooks (called from LevelScene._GuiInput / _UnhandledKeyInput) ------------
    private bool HandleDaveIntroClick(Vector2 position, MouseButton button)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Intro)
            return false;
        if (_runtime.DaveOfferPending)
        {
            if (button != MouseButton.Left)
                return true;
            // r108: fixed modal again — YES/NO are hit at their plain screen rects.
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
            // r113: the intro HUD is drawn at (rect - WsOffsetX), so a 16:9 viewport click
            // arrives in content-root local coordinates outside the un-offset rect. Map it back
            // to left-anchored HUD space, then share the same gated lift path as the Q hotkey.
            if (IsShovelButtonVisible() && ShovelButtonRect().HasPoint(WsLeftHud(position)))
                ActivateShovelFromInput();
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
