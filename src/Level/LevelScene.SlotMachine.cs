using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 SLOT_MACHINE presentation: original SunBank + three reel faces + SlotMachine_Overlay
/// (SeedPacket.cpp 932-989), handle reanim (Challenge::InitLevel 95-103 / DrawSlotMachine 2122-2137),
/// tooltip overrides (Challenge::UpdateToolTip 915-942 + Board tooltip SUN/DIAMOND) and the
/// SLOT_MACHINE MessageWidget style. All coordinates are the original 800x600 HUD values.
/// </summary>
public sealed partial class LevelScene
{
    private ReanimPlayer? _slotHandlePlayer;
    private ReanimDefinition? _slotHandleDefinition;
    private string _slotHandleAnimationName = string.Empty;
    private MenuFont? _slotAdviceFont;
    private bool _slotAdviceFontLoaded;
    private MenuFont? _house16FillFont;
    private bool _house16FillFontAttempted;
    private ParticleStateLayer? _slotScreenFlashLayer;

    /// <summary>Original SeedBank::Draw slot branch: SunBank.png at (bankX, bankY), three 50x70
    /// reel packets at bank-local 247/306/365, y=8, then SlotMachine_Overlay.png at (189,-2).</summary>
    private void DrawSlotMachineHud(CanvasItem canvas, float bankOffset)
    {
        var bankX = _runtime.SeedBankOffsetX;
        var sunBank = _assets.Texture("SunBank.png");
        if (sunBank != null)
            canvas.DrawTexture(sunBank, new Vector2(bankX, bankOffset));
        for (var i = 0; i < _runtime.SlotReels.Count && i < 3; i++)
        {
            var reel = _runtime.SlotReels[i];
            var card = new Vector2(bankX + 247f + i * 59f, 8f + bankOffset);
            if (reel.Countdown > 0)
            {
                // SeedPacket::Draw 624-633: FloatRoundToInt(-mHeight*position), clip to the
                // packet's own 50x70 window, draw current at offsetY and next at 70+offsetY;
                // both faces use grayness 128 and aDrawCost=false.
                var offsetY = FloatRoundToInt(-70f * reel.Position);
                var clip = new Rect2(card.X, card.Y, 50f, 70f);
                DrawSlotReelFace(canvas, reel.CurrentSeed, new Vector2(card.X, card.Y + offsetY), 128, clip);
                DrawSlotReelFace(canvas, reel.NextSeed, new Vector2(card.X, card.Y + 70f + offsetY), 128, clip);
            }
            else
            {
                // SeedPacket::Draw 634-686 slot: no cost, no pickup darkening; fixed packet type.
                DrawSlotReelFace(canvas, reel.CurrentSeed, card, 255, null);
            }
        }
        // SeedBank::Draw 973-977: overlay is drawn whenever mY > -IMAGE_SEEDBANK height.
        var overlay = _assets.Texture("SlotMachine_Overlay.png");
        if (overlay != null && bankOffset > -87f)
            canvas.DrawTexture(overlay, new Vector2(bankX + 189f, bankOffset - 2f));
        // SeedBank::Draw 979-989: sun count at (34,78), ContinuumBold14, centered; port uses
        // the shared baseline/ink-centering formula (x+39, y=73.5) from DrawHud.
        if (_fontSun != null)
        {
            var sun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
            var text = Math.Max(sun, 0).ToString(CultureInfo.InvariantCulture);
            var red = SunMoneyIsRed() || _runtime.SlotMachineOutOfMoneyFlashOn;
            _fontSun.DrawCentered(canvas, text, new Vector2(bankX + 39f, 73.5f + bankOffset), 1f,
                red ? new Color(1f, 0f, 0f) : Colors.Black);
        }
    }

    private static int FloatRoundToInt(float value) =>
        value > 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);

    private void DrawSlotReelFace(CanvasItem canvas, string symbol, Vector2 origin, int grayness, Rect2? clip)
    {
        if (string.IsNullOrEmpty(symbol))
            return;
        var style = new SeedPacketStyle(0f, grayness, DrawCost: false);
        if (symbol is "SLOT_SUN" or "SLOT_DIAMOND")
            _packetRenderer.DrawSlotSymbol(canvas, symbol, origin, style, clip);
        else
            _packetRenderer.Draw(canvas, symbol, origin, 1f, style, _fontPrice, clip);
    }

    /// <summary>MessageWidget::Draw 438-496 MESSAGE_STYLE_SLOT_MACHINE: HouseofTerror16, yellow
    /// (250,250,0), 75-tick BOUNCE_SLOW_MIDDLE pulse 64..255, anchor x=340 y=93, no band.
    /// v1.1.3 v113: aRect.y=(93-ascent) + TodDrawStringWrappedHelper aYOffset=ascent-ascentPadding
    /// (TodStringFile.cpp 336/393/451) puts the first baseline at 93-ascentPadding. HouseofTerror16
    /// ascentPadding=2 (CN_V2 data/HouseofTerror16.txt LayerSetAscentPadding) -> baseline 91; its
    /// -24 yoffset puts the glyph-box top at 67. CN_V2 substitutes the face through gdi42: font3
    /// (= cn36) at 1/2, cell_w = xadvance-1 (CNV2_slot_advice_zoom_yellow.png = 4x nearest crop
    /// of 800x600: ink x244..442, y76..91). The gdi42 transform's effective baseline is 90
    /// (bilinear pixel fit of cn36 x0.5 at advance anchor 344: IoU 0.874, predicted ink exactly
    /// 244..442 / 76..91; baseline 91 predicts 77..92).</summary>
    internal const float SlotMachineAdviceBaselineY = 91f;
    internal const float SlotMachineAdviceCnBaselineY = 90f;
    internal const float SlotMachineAdviceCnScale = 0.5f;

    /// <summary>Board-local anchor x=340 (MessageWidget.cpp 373-377 aPosX), shifted with the
    /// left HUD group (seed bank + slot panel) by -WsOffsetX in widescreen. CN_V2's gdi42
    /// substitution advances from 344 (capture's visible ink x244..442 -> centre 343).</summary>
    internal static float SlotMachineAdviceContentCenterX(float wsOffsetX, bool chinese) =>
        340f - wsOffsetX + (chinese ? 4f : 0f);

    /// <summary>Slot-machine progress label local anchor inside the +WsOffsetX right HUD group.
    /// 1051 Board::DrawProgressMeter 6696/6711 uses aPosX=679; the CN_V2 gdi42 cn13 run lands
    /// at visible ink x645..727 (centre 686) in the 6x bottom crop (origin 520,566).</summary>
    internal static float SlotMachineProgressLocalCenterX(bool chinese) =>
        679f + (chinese ? 7f : 0f);

    /// <summary>v1.3.0 v130-numeric-display: slot progress text "clamped sun / winning score word".
    /// The denominator is LevelRuntime.SlotMachineWinningScore (the runtime win/progress-width
    /// constant); compact=true keeps the CN_V2 "50/2000 太阳" form, false the EN "50 / 2000 SUN".</summary>
    internal static string SlotMachineProgressText(int sun, string sunWord, bool compactSlash)
    {
        var clamped = Math.Clamp(sun, 0, LevelRuntime.SlotMachineWinningScore);
        return compactSlash
            ? $"{clamped}/{LevelRuntime.SlotMachineWinningScore} {sunWord}"
            : $"{clamped} / {LevelRuntime.SlotMachineWinningScore} {sunWord}";
    }

    private void DrawSlotMachineAdvice(CanvasItem canvas, string text, Rect2 visibleSpan)
    {
        _ = visibleSpan;
        var chinese = _loc.IsChinese;
        // CN_V2: FONT_HOUSEOFTERROR16 messages use gdi42 font3 (cn36) x 1/2 with cell_w advances
        // (template match IoU 0.78 vs the 1x capture mask; the old BrianneTod32 hint face
        // cn24b x 7/9 was 19 px tall and overflowed the 73..96 maroon band). EN keeps
        // HouseofTerror16 (SlotAdviceFont's original fill page).
        var font = chinese
            ? _assets.Font("cn36") ?? _loc.HintFont ?? _fontAdvice
            : SlotAdviceFont();
        if (font == null)
            return;
        var scale = chinese ? SlotMachineAdviceCnScale : 1f;
        var lines = WrapDaveLines(font, text.Replace("\r", string.Empty).Trim(), 800f / scale)
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
        if (lines.Count == 0)
            return;
        var lineSpacing = font.LineHeight * scale;
        var centreX = SlotMachineAdviceContentCenterX(WsOffsetX, chinese);
        var baselineY = chinese ? SlotMachineAdviceCnBaselineY : SlotMachineAdviceBaselineY;
        var alpha = SlotMachineAdviceAlphaAt(_runtime.BattleTick) / 255f;
        var color = new Color(250f / 255f, 250f / 255f, 0f, alpha);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var bounds = font.InkBounds(line, scale);
            // TodWriteString (TodStringFile.cpp 251-260) DS_ALIGN_CENTER adds (rect - StringWidth)/2:
            // centre by the advance width, not by the ink box. CN_V2 gdi42 advances cell_w.
            var advance = chinese ? CnV2FontText.Measure(font, line, scale) : font.Measure(line, scale);
            var originX = centreX - advance * 0.5f;
            var topLeft = new Vector2(originX + bounds.Left, baselineY + i * lineSpacing + bounds.Top);
            if (chinese)
                CnV2FontText.Draw(canvas, font, line, topLeft, scale, color);
            else
                font.Draw(canvas, line, topLeft, scale, color);
        }
    }

    /// <summary>PvzpAnimateCurve(75,0,mainCounter%75,64,255,BOUNCE_SLOW_MIDDLE).</summary>
    internal static int SlotMachineAdviceAlphaAt(int mainCounter)
    {
        var age = ((mainCounter % 75) + 75) % 75;
        var t = 1f - age / 75f;
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (int)MathF.Round(64f + 191f * warped, MidpointRounding.AwayFromZero);
    }

    /// <summary>MessageWidget::GetFont MESSAGE_STYLE_SLOT_MACHINE = FONT_HOUSEOFTERROR16. The
    /// slice's default HouseofTerror16 page is the outline mask only, so load the original fill
    /// page through the same white-mask path as StoreScreen/ZenGarden. CN uses its advice face.</summary>
    private MenuFont? SlotAdviceFont()
    {
        if (_slotAdviceFontLoaded)
            return _slotAdviceFont;
        _slotAdviceFontLoaded = true;
        if (_loc.IsChinese)
            return _slotAdviceFont = _loc.HintFont ?? _assets.Font("cn24b") ?? _fontAdvice;
        return _slotAdviceFont = HouseOfTerror16FillFont();
    }

    /// <summary>v1.1.8 v118-fonts: shared visible HouseofTerror16 face. The slice's default
    /// HouseofTerror16 page is the outline mask only, so load the original fill page through
    /// the same white-mask path as StoreScreen/ZenGarden. Used by the Slot Machine message and
    /// the Board::DrawLevel HUD label (FONT_HOUSEOFTERROR16 in 1051).</summary>
    private MenuFont? HouseOfTerror16FillFont()
    {
        if (_house16FillFontAttempted)
            return _house16FillFont;
        _house16FillFontAttempted = true;
        try
        {
            var root = _assets.AssetRoot;
            var fnt = Path.Combine(root, "fonts", "HouseofTerror16.fnt");
            var fill = Path.Combine(root, "fonts", "HouseofTerror16_fill_page.png");
            if (File.Exists(fnt) && File.Exists(fill))
            {
                var menu = new MenuAssets(root);
                _house16FillFont = MenuFont.Load(fnt, menu,
                    c => new Color(1f, 1f, 1f, Math.Max(c.R, Math.Max(c.G, c.B))), fill);
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning("LEVEL HouseofTerror16 fill load failed: " + exception.Message);
        }
        _house16FillFont ??= _assets.Font("HouseofTerror16") ?? _fontAdvice;
        return _house16FillFont;
    }

    /// <summary>Original handle reanim: AddReanimation(handleRect.x-377, handleRect.y-20);
    /// handleRect=(bankX+473,bankY), so local anchor = (bankX+96, bankY-20). PlayReanim
    /// anim_pull at 36 fps on a paid pull and anim_return at 24 fps when the reels settle.
    /// DrawSlotMachine flashes the handle with GetFlashingColor(mainCounter,75) for the
    /// first three pulls while normal. This view is driven by runtime ticks, not wall time.</summary>
    private void UpdateSlotMachineView()
    {
        if (_runtime is null || !_runtime.SlotMachineActive)
        {
            if (_slotHandlePlayer != null)
                _slotHandlePlayer.Visible = false;
            return;
        }
        // Slot payout COIN_USABLE_SEED_PACKET draws on the shared FOG usable-seed layer.
        if (_usableSeedLayer != null)
        {
            _usableSeedLayer.Position = _plantPreviewLayer.Position;
            _usableSeedLayer.QueueRedraw();
        }
        // Challenge::SpawnLevelAward PARTICLE_SCREEN_FLASH: top particle layer (400000,
        // above every actor, below Fog/HUD) backed by the shared one-shot particle list.
        if (_slotScreenFlashLayer == null)
        {
            _slotScreenFlashLayer = new ParticleStateLayer
            {
                Name = "SlotMachineScreenFlash",
                ZIndex = LevelLayerZ.TopParticle,
                TextureResolver = _assets.Texture,
                IncludeFullscreenParticles = true, // SpawnLevelAward PARTICLE_SCREEN_FLASH (flags512)
                Source = () => _runtime.ScaryPotterShatterParticles,
            };
            AddChild(_slotScreenFlashLayer);
        }
        _slotScreenFlashLayer.QueueRedraw();
        EnsureSlotHandlePlayer();
        if (_slotHandlePlayer == null || _slotHandleDefinition == null)
            return;
        var bankOffset = _runtime.SeedBankSlideOffsetY;
        var visible = bankOffset > -86.5f && _runtime.Phase is not (LevelPhase.Intro or LevelPhase.Chooser or LevelPhase.Lost)
            && !_runtime.HouseEntryActive;
        _slotHandlePlayer.Visible = visible;
        if (!visible)
            return;
        // HUD left group is shifted by -WsOffsetX in widescreen; mirror that here.
        _slotHandlePlayer.Position = new Vector2(_runtime.SeedBankOffsetX + 96f - WsOffsetX, bankOffset - 20f);
        var animation = _runtime.SlotMachineHandleAnimation;
        if (!string.Equals(animation, _slotHandleAnimationName, StringComparison.Ordinal))
        {
            _slotHandleAnimationName = animation;
            _slotHandlePlayer.Configure(_slotHandleDefinition, animation, loop: false, speed: 1f);
            _slotHandlePlayer.Pause();
        }
        var fps = _runtime.SlotMachineHandleAnimationRateFps;
        var frame = fps > 0 ? _runtime.SlotMachineHandleAnimationAge * fps / 100f : 0f;
        _slotHandlePlayer.SeekFramePosition(frame);
        var flashing = _runtime.Phase == LevelPhase.Battle && _runtime.SlotMachineRollCount < 3 &&
            !_runtime.SlotMachineRolling && !_runtime.SlotMachineLevelAwardDropped &&
            _runtime.SelectedCard < 0 && !_runtime.ShovelSelected && !_runtime.UsableSeedInHand;
        if (flashing)
        {
            // 1051 DrawSlotMachine uses mBoard->mMainCounter, which is the port's BattleTick
            // (Battle-only 100 Hz counter); runtime.Tick also counts Intro/Chooser and is wrong.
            var age = _runtime.BattleTick % 75;
            var gray = Math.Clamp(200 * Math.Abs(37 - age) / 37 + 55, 0, 255) / 255f;
            _slotHandlePlayer.Tint = new Color(gray, gray, gray, 1f);
        }
        else
        {
            _slotHandlePlayer.Tint = Colors.White;
        }
    }

    private void EnsureSlotHandlePlayer()
    {
        if (_slotHandlePlayer != null)
            return;
        _slotHandleDefinition = _assets.Reanim("SlotMachine");
        if (_slotHandleDefinition == null)
        {
            GD.PushWarning("LEVEL slot handle reanim SlotMachine missing");
            return;
        }
        try
        {
            _slotHandlePlayer = new ReanimPlayer
            {
                Name = "SlotMachineHandle",
                AutoAdvance = false,
                Visible = false,
                ZIndex = LevelLayerZ.Hud + 1,
            };
            AddChild(_slotHandlePlayer);
            _slotHandlePlayer.Configure(_slotHandleDefinition, "anim_pull", loop: false, speed: 1f);
            _slotHandlePlayer.SeekFramePosition(0f);
            _slotHandlePlayer.Pause();
            _slotHandleAnimationName = "anim_pull";
        }
        catch (Exception exception)
        {
            GD.PushWarning("LEVEL slot handle configure failed: " + exception.Message);
            _slotHandlePlayer?.QueueFree();
            _slotHandlePlayer = null;
        }
    }

    /// <summary>Board::UpdateToolTip for slot: handle (state normal, center at handle.x+15 /
    /// y+65) with NOT_ENOUGH_SUN warning when SpendableSun<25; else SUN/DIAMOND/plant packet
    /// label centered under the packet. No generic card tooltips exist on this board.</summary>
    private void DrawSlotMachineTooltip(CanvasItem canvas)
    {
        if (_paused || _runtime.Phase != LevelPhase.Battle)
            return;
        var font = _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        if (font == null)
            return;
        var pointer = WsLeftHud(_demoPointer ?? (GetLocalMousePosition() - _tooltipLayer.Position));
        if (!_runtime.SlotMachineRolling && !_runtime.SlotMachineLevelAwardDropped)
        {
            var handle = _runtime.SlotMachineHandleRect;
            if (handle.HasPoint(pointer))
            {
                var warning = _runtime.SpendableSun < 25
                    ? _loc.Text("NOT_ENOUGH_SUN", "not enough sun") : string.Empty;
                DrawSlotTooltipBox(canvas, font,
                    _loc.Text("SLOT_MACHINE_PULL_TOOLTIP", "Costs 25 sun for pull"), warning,
                    handle.Position.X + 15f, handle.Position.Y + 65f, centerOnX: true, packetLeft: 0f);
                return;
            }
            for (var i = 0; i < _runtime.SlotReels.Count && i < 3; i++)
            {
                var rect = _runtime.SlotMachinePacketRect(i);
                if (!rect.HasPoint(pointer))
                    continue;
                var symbol = _runtime.SlotReels[i].CurrentSeed;
                var label = symbol switch
                {
                    "SLOT_SUN" => _loc.Text("SLOT_MACHINE_SUN_TOOLTIP", "Sun"),
                    "SLOT_DIAMOND" => _loc.Text("SLOT_MACHINE_DIAMOND_TOOLTIP", "Diamond"),
                    _ => CardDisplayName(symbol),
                };
                DrawSlotTooltipBox(canvas, font, label, string.Empty,
                    rect.Position.X + rect.Size.X * 0.5f, rect.End.Y, centerOnX: true, packetLeft: rect.Position.X);
                return;
            }
        }
    }

    private static void DrawSlotTooltipBox(CanvasItem canvas, MenuFont font, string label, string warning,
        float centerX, float topY, bool centerOnX, float packetLeft)
    {
        const float ascent = 12f;
        var maxWidth = Math.Max(font.Measure(label, 1f), font.Measure(warning, 1f));
        var lines = WrapTooltipLines(font, label, Math.Max(maxWidth - 30f, 100f));
        foreach (var line in lines)
            maxWidth = Math.Max(maxWidth, font.Measure(line, 1f));
        var width = maxWidth + 10f;
        var height = 6f;
        if (warning.Length > 0)
            height += ascent + 2f;
        height += lines.Count * ascent + lines.Count * 2f - 2f;
        var x = centerOnX ? centerX - width * 0.5f : packetLeft + (50f - width) * 0.5f;
        x = Mathf.Clamp(x, 0f, 800f - width);
        var y = Mathf.Clamp(topY, 0f, 600f - height);
        canvas.DrawRect(new Rect2(x, y, width, height), new Color(1f, 1f, 200f / 255f));
        canvas.DrawRect(new Rect2(x, y, width - 1f, height - 1f), Colors.Black, false, 1f);
        var penY = y + 1f;
        if (warning.Length > 0)
        {
            DrawTooltipLine(canvas, font, warning, x, width, penY, ascent + 2f, new Color(1f, 0f, 0f));
            penY += ascent + 2f;
        }
        foreach (var line in lines)
        {
            DrawTooltipLine(canvas, font, line, x, width, penY, ascent + 2f, Colors.Black);
            penY += ascent + 2f;
        }
    }
}
