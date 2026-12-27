using System;
using Godot;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.2 mobile-only battle HUD buttons: 植物显血 (A) / 僵尸显血 (S) / 切换流速 (TAB).
///
/// They are painted by DrawHud on the SAME _hudLayer CanvasItem that paints the top-right
/// Menu stone button (ZIndex = LevelLayerZ.Hud = 595), not on the PerformanceDisplay
/// CanvasLayer 120 overlay any more. Every layer above the HUD (overlay advice band,
/// tooltips, pause/menus/dialogs, cutscene fades) therefore covers them exactly like the
/// Menu button, and they follow the HUD's widescreen/anchor transforms.
///
/// Geometry (screen-logical / left-anchored HUD draw space, identical to viewport logical
/// pixels): x = FPS/TPS readout margin 8, 117x46 stone buttons, 8 px vertical gaps, bottom
/// button bottom = FPS/TPS ink top - 8. Stack top->bottom: 植物显血, 僵尸显血, 切换流速.
/// The FPS/TPS ink top comes from the PerformanceDisplay readout metrics (CN block 46,
/// EN block 60), so the stack sits above the readout in both locales without overlapping it.
///
/// Visibility: OS mobile (MobilePlatform.IsMobileOs: Android/iOS only) AND the same
/// "action available" gate the battle hotkeys have (Battle, not paused, no resume prompt,
/// no in-level Almanac, no store/warning dialog, not the house-entry loss cutscene).
/// Desktop never shows them. All three appear/disappear together (same HUD band).
///
/// Input: regular LevelScene mouse events (the same path every original stone button and
/// the top-right Menu button use; Android/iOS touch reaches it through Godot's default
/// emulate_mouse_from_touch). Hover brightens the caption, press shows the original
/// button_down_* art, dragging out cancels, release inside runs the action once.
/// Actions are the existing ones: TogglePlantHealthDisplay (A), ToggleZombieHealthDisplay
/// (S), PressSpeedCycleHotkey (TAB). Captions are fixed Chinese in every locale.
/// </summary>
public sealed partial class LevelScene
{
    public const int MobileHudPlantHealth = 0;
    public const int MobileHudZombieHealth = 1;
    public const int MobileHudSpeedCycle = 2;
    public const int MobileHudButtonCount = 3;
    /// <summary>Same width/height as LevelScene.TopRightMenuButtonRect (117x46).</summary>
    public const float MobileHudButtonWidth = 117f;
    public const float MobileHudButtonHeight = 46f;
    /// <summary>Same 8 logical px rhythm as the FPS/TPS readout margin.</summary>
    public const float MobileHudButtonGap = 8f;
    public const string MobileHudPlantHealthCaption = "植物显血";
    public const string MobileHudZombieHealthCaption = "僵尸显血";
    public const string MobileHudSpeedCycleCaption = "切换流速";

    /// <summary>
    /// v1.0.2: the shipped CN font subset (cn19, 1543 glyphs) has no 血 glyph (U+8840).
    /// This is a 20x22 white-alpha cell of 血 rasterised from SimSun 21 px, fitted to the
    /// cn19 hanzi ink box (19x18, top 2) and embedded here so it needs no new asset file and
    /// is identical on every OS. All other caption glyphs are the original cn19 bitmap.
    /// </summary>
    private const string MobileHudBloodGlyphPngBase64 =
        "iVBORw0KGgoAAAANSUhEUgAAABQAAAAWCAYAAADAQbwGAAABtElEQVR4nMWUPUtcURCGn3t3I34liKaxWFGIgSAJWKQREVJYxcIfIPgr9AdoZZV/kCakTJuPPpVFQMRGMFgKfgU3xP1yJ8zyHpi9bJaAC74w3HPmzJk7886cycyMQSIfqDf6OxwGvgLfgSXgUbDP/nnLzJJkZpabWVnfF9aNdemHZJuEKOXoW9LW/o32jkPgRGeNfimXlYYbLgBvleIFsKnUroEd4BfwHCgBG8AZ8B74EwLqcrgK7AGnwDnwWoZ3wLY4bOnOos4mgN3ArcWUW0qnAswG/VNJxK2KNhWK1KEqDxVzxZBCfwf8lv4L8FmRHgAfgRGgCnwrdkuMsB10PwL5P3XBubsCjqVv6icO6+fQ8ThEPhwicB5Htc569WNeVPRwntoprePZwz69/0Gp6CMPhEc+olHkKiucVUVBKV5sqFq1YFgLvDUlyK4enK8A09JlyeEcsAy8Cg5fqqKOGTW7YxKY13oc2AI+Ac9SAD4tjtQmLk9kfKMLud5qpmZuKNqxAh37wFrnyZrZB7s/6mZW8fHlEXrj+iC41JRJ7zIVInEZ98WG9jng06jdGZCDxMAb+y/pp+88F+xztQAAAABJRU5ErkJggg==";

    private Texture2D? _mobileHudBloodGlyph;
    private int _mobileHudHover = -1;
    private int _mobileHudDown = -1;
    private readonly int[] _mobileHudActivations = new int[MobileHudButtonCount];
    private bool _mobileHudDrawnLastFrame;
    private int _mobileHudVisibilityChanges;

    public string MobileHudButtonCaption(int index) => index switch
    {
        MobileHudPlantHealth => MobileHudPlantHealthCaption,
        MobileHudZombieHealth => MobileHudZombieHealthCaption,
        MobileHudSpeedCycle => MobileHudSpeedCycleCaption,
        _ => string.Empty,
    };

    /// <summary>v1.0.2 read-only: the CanvasItem name that paints the buttons (the menu button's HUD layer).</summary>
    public string MobileHudButtonsLayerName => _hudLayer?.Name.ToString() ?? string.Empty;

    /// <summary>v1.0.2 read-only: ZIndex of the HUD layer painting both the top-right Menu button and the 3 mobile buttons.</summary>
    public int MobileHudButtonsZIndex => _hudLayer?.ZIndex ?? -1;

    public int MobileHudButtonActivatedCount(int index) =>
        index >= 0 && index < MobileHudButtonCount ? _mobileHudActivations[index] : 0;

    public bool MobileHudButtonHovered(int index) => _mobileHudHover == index;

    public bool MobileHudButtonDown(int index) => _mobileHudDown == index && _mobileHudHover == index;

    public int MobileHudButtonsVisibilityChanges => _mobileHudVisibilityChanges;

    public bool MobileHudOsDetected => MobilePlatform.IsMobileOs;

    public string MobileHudOsName => MobilePlatform.OsName;

    public string MobileHudOsTestOverride => MobilePlatform.TestOsOverride;

    /// <summary>v1.0.2 read-only gate description for evidence logs.</summary>
    public string MobileHudGateText => _runtime == null
        ? "no-runtime"
        : $"phase={_runtime.Phase} paused={_paused} resumePrompt={_resumePrompt} " +
          $"almanac={_inLevelAlmanacOpen} awardStore={IsAwardStoreOpen} chooserStore={IsChooserStoreOpen} " +
          $"chooserWarning={!string.IsNullOrEmpty(_chooserWarningKey)} houseEntry={_runtime.HouseEntryActive} " +
          $"suspended={_speedCycle.Suspended} mobileOs={MobilePlatform.IsMobileOs} " +
          $"os={MobilePlatform.OsName} testOs=\"{MobilePlatform.TestOsOverride}\"";

    /// <summary>
    /// v1.0.2: true while the three mobile HUD buttons are drawn and may act. Exact same
    /// gate as the Battle hotkeys in _UnhandledKeyInput (A/S/TAB) plus the HUD's own
    /// non-Battle / house-entry cutscene guard (DrawHud returns before the HUD controls).
    /// </summary>
    public bool MobileHudButtonsActive =>
        MobilePlatform.IsMobileOs && _hudLayer != null && _runtime != null &&
        _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive &&
        !_paused && !_resumePrompt && !_inLevelAlmanacOpen &&
        !IsAwardStoreOpen && !IsChooserStoreOpen && string.IsNullOrEmpty(_chooserWarningKey) &&
        !_speedCycle.Suspended;

    /// <summary>v1.0.0 compatible read-only TAB gate (kept; the v1.0.2 buttons also require the full HUD gate).</summary>
    public bool SpeedCycleToggleAvailable =>
        _runtime != null && _runtime.Phase == LevelPhase.Battle &&
        !_paused && !_resumePrompt && !_inLevelAlmanacOpen && !_speedCycle.Suspended;

    public string SpeedCycleToggleGate => _runtime == null
        ? "no-runtime"
        : $"phase={_runtime.Phase} paused={_paused} resumePrompt={_resumePrompt} " +
          $"almanac={_inLevelAlmanacOpen} suspended={_speedCycle.Suspended}";

    /// <summary>
    /// v1.0.0/v1.0.2: the mobile 切换流速 button entry point. Same gate and handler as TAB.
    /// </summary>
    public void PressSpeedCycleFromMobileButton()
    {
        if (!SpeedCycleToggleAvailable)
        {
            GD.Print($"LEVEL speed cycle ignored source=mobile-toggle gate {SpeedCycleToggleGate}");
            return;
        }
        PressSpeedCycleHotkey("mobile-toggle");
    }

    /// <summary>
    /// Screen-logical rect (left-anchored HUD draw space == viewport logical pixels) of
    /// button index 0..2: 0 植物显血 (top), 1 僵尸显血, 2 切换流速 (bottom, above the FPS/TPS readout).
    /// </summary>
    public Rect2 MobileHudButtonRect(int index)
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var statsTop = MobileHudStatsTopLogical(visible);
        var bottom = statsTop - MobileHudButtonGap;
        var top = bottom - MobileHudButtonHeight -
                  (MobileHudButtonCount - 1 - index) * (MobileHudButtonHeight + MobileHudButtonGap);
        return new Rect2(PerformanceStatsView.StatsMarginLogical, top, MobileHudButtonWidth, MobileHudButtonHeight);
    }

    /// <summary>v1.0.2 read-only window-pixel rect after the root viewport's final transform.</summary>
    public Rect2 MobileHudButtonRectPhysical(int index)
    {
        var logical = MobileHudButtonRect(index);
        var final = GetViewport().GetFinalTransform();
        return new Rect2(final * logical.Position, logical.Size * final.Scale);
    }

    private float MobileHudStatsTopLogical(Vector2 visible)
    {
        var pd = PerformanceDisplay.Instance;
        if (pd != null)
        {
            var s = pd.StatsLayoutScale;
            if (s > 0.0001f && pd.StatsInkRectPhysical.Size.Y > 0f)
                return pd.StatsInkRectPhysical.Position.Y / s;
            var block = pd.StatsBlockHeightLogical;
            if (block > 0.0001f)
                return visible.Y - PerformanceStatsView.StatsMarginLogical - block - PerformanceStatsView.OutlinePixelsLogical;
        }
        // Fallback: cn19 two lines + 2 gap + 1 outline at height 600.
        return visible.Y - PerformanceStatsView.StatsMarginLogical - 46f - PerformanceStatsView.OutlinePixelsLogical;
    }

    private int MobileHudButtonHit(Vector2 leftHudPoint)
    {
        for (var i = 0; i < MobileHudButtonCount; i++)
            if (MobileHudButtonRect(i).HasPoint(leftHudPoint))
                return i;
        return -1;
    }

    /// <summary>Called from DrawHud (after the non-Battle / cutscene early return, before the hint band).</summary>
    private void DrawMobileHudButtons(CanvasItem canvas, Vector2 leftShift)
    {
        var active = MobileHudButtonsActive;
        if (active != _mobileHudDrawnLastFrame)
        {
            _mobileHudDrawnLastFrame = active;
            _mobileHudVisibilityChanges++;
            GD.Print($"LEVEL mobile_hud visible={active} layer={_hudLayer.Name} z={_hudLayer.ZIndex} " +
                     $"gate=[{MobileHudGateText}]");
        }
        if (!active)
        {
            _mobileHudHover = -1;
            _mobileHudDown = -1;
            return;
        }
        canvas.DrawSetTransform(leftShift);
        for (var i = 0; i < MobileHudButtonCount; i++)
        {
            var hovered = _mobileHudHover == i;
            var down = _mobileHudDown == i && hovered;
            DrawMobileHudButton(canvas, i, MobileHudButtonRect(i), hovered, down);
        }
        canvas.DrawSetTransform(Vector2.Zero);
    }

    private void DrawMobileHudButton(CanvasItem canvas, int index, Rect2 rect, bool hovered, bool down)
    {
        var caption = MobileHudButtonCaption(index);
        if (index == MobileHudSpeedCycle)
        {
            // 切换流速 is fully covered by cn19: use the untouched shared painter directly.
            StoneButtonArt.Draw(canvas, rect, caption, down, hovered, chinese: true,
                name => _assets.Texture(name), name => _assets.Font(name), CnGreen, CnGreenHover);
            return;
        }
        // 植物显血 / 僵尸显血: same slices + same cn19 glyph pass / colours / shadow / +1 down
        // shift as StoneButtonArt.Draw, with the embedded 血 fallback cell for the one glyph
        // that is missing from the shipped cn19 subset.
        StoneButtonArt.DrawSlices(canvas, rect, down, name => _assets.Texture(name));
        DrawMobileHudHealthCaption(canvas, rect, caption, hovered, down);
    }

    private void DrawMobileHudHealthCaption(CanvasItem canvas, Rect2 rect, string caption, bool hovered, bool down)
    {
        var font = _assets.Font("cn19");
        if (font == null)
            return;
        var fill = hovered || down ? CnGreenHover : CnGreen;
        var nativeWidth = 0f;
        foreach (var character in caption)
            nativeWidth += MobileHudGlyphNativeAdvance(font, character);
        var penX = rect.Position.X + (rect.Size.X - nativeWidth) * 0.5f + 1f + (down ? 1f : 0f);
        var cellTop = rect.Position.Y + 9f + (down ? 1f : 0f);
        MobileHudGlyphPass(canvas, font, caption, penX - 2f, cellTop - 1f, Colors.Black);
        MobileHudGlyphPass(canvas, font, caption, penX, cellTop, fill);
    }

    private static float MobileHudGlyphNativeAdvance(MenuFont font, char character)
    {
        if (character == '血' && !font.TryGetGlyph(character, out _))
            return 20f; // cn19 hanzi cell advance is xadvance 21 - 1 = 20 (same as CnNativeWidth).
        return MathF.Max(1f, font.Measure(character.ToString(), 1f) - 1f);
    }

    private void MobileHudGlyphPass(CanvasItem canvas, MenuFont font, string text, float penX, float cellTop, Color color)
    {
        var pen = penX;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (character != ' ' && character != '\t' && character != '\n' && character != '\r')
            {
                if (character == '血' && !font.TryGetGlyph(character, out _))
                {
                    var cell = MobileHudBloodGlyph();
                    if (cell != null)
                        canvas.DrawTextureRect(cell, new Rect2(pen, cellTop, 20f, 22f), false, color);
                }
                else
                {
                    var bounds = font.InkBounds(one, 1f);
                    font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
                }
            }
            pen += MobileHudGlyphNativeAdvance(font, character);
        }
    }

    private Texture2D? MobileHudBloodGlyph()
    {
        if (_mobileHudBloodGlyph != null)
            return _mobileHudBloodGlyph;
        try
        {
            var image = new Image();
            var error = image.LoadPngFromBuffer(Convert.FromBase64String(MobileHudBloodGlyphPngBase64));
            if (error != Error.Ok)
            {
                GD.PushWarning($"MOBILE_UI 血 fallback glyph decode failed: {error}");
                return null;
            }
            _mobileHudBloodGlyph = ImageTexture.CreateFromImage(image);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"MOBILE_UI 血 fallback glyph texture failed: {exception.Message}");
        }
        return _mobileHudBloodGlyph;
    }

    private void UpdateMobileHudPointer(Vector2 contentPointer)
    {
        if (!MobileHudButtonsActive)
        {
            _mobileHudHover = -1;
            _mobileHudDown = -1;
            return;
        }
        var hit = MobileHudButtonHit(WsLeftHud(contentPointer - _hudLayer.Position));
        if (hit != _mobileHudHover)
        {
            _mobileHudHover = hit;
            _hudLayer.QueueRedraw();
        }
    }

    /// <summary>
    /// Mouse press/release over the three HUD buttons. Returns true when the event belonged
    /// to a mobile button (press inside, or the release of a press that started inside:
    /// dragging out cancels, release inside activates once).
    /// </summary>
    private bool TryHandleMobileHudButtonMouse(InputEventMouseButton button)
    {
        if (!MobileHudButtonsActive)
        {
            _mobileHudHover = -1;
            _mobileHudDown = -1;
            return false;
        }
        var hit = MobileHudButtonHit(WsLeftHud(button.Position - _hudLayer.Position));
        if (button.Pressed)
        {
            if (hit < 0)
                return false;
            _mobileHudDown = hit;
            _mobileHudHover = hit;
            _hudLayer.QueueRedraw();
            return true;
        }
        if (_mobileHudDown < 0)
            return false;
        var pressed = _mobileHudDown;
        _mobileHudDown = -1;
        _mobileHudHover = hit;
        _hudLayer.QueueRedraw();
        if (hit == pressed)
            ActivateMobileHudButton(pressed);
        return true;
    }

    private void ActivateMobileHudButton(int index)
    {
        _mobileHudActivations[index]++;
        switch (index)
        {
            case MobileHudPlantHealth:
                GD.Print($"LEVEL mobile_hud click=plant_health source=mobile-button before={_plantHealthDisplayEnabled}");
                TogglePlantHealthDisplay();
                break;
            case MobileHudZombieHealth:
                GD.Print($"LEVEL mobile_hud click=zombie_health source=mobile-button before={_zombieHealthDisplayEnabled}");
                ToggleZombieHealthDisplay();
                break;
            case MobileHudSpeedCycle:
                GD.Print($"LEVEL mobile_hud click=speed_cycle source=mobile-button stageBefore={_speedCycle.Stage}");
                PressSpeedCycleFromMobileButton();
                break;
        }
    }
}
