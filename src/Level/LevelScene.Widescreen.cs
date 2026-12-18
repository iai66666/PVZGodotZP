using System;
using System.Globalization;
using Godot;
using PVZGodotZP.UI;

namespace PVZGodotZP.Level;

/// <summary>
/// r102 16:9 support for LevelScene. The board, HUD, dialogs and hit rects stay in the
/// original 800x600 content-root space; only the root-canvas WidescreenStage is fed:
///   * the real wide background pixels around the 800x600 window (background*.jpg 1400x600
///     at offsetX-camera) so the side bands continue the actual scene art while it pans,
///   * mirrored full-screen fades (award white/black fade, ZombiesWon dark, award screen fade)
///     so they cover the side bands too,
///   * live side HUD panels (sun / coins on the left, level / wave / progress on the right).
/// No level-id special cases: everything is read from the runtime / definition / reward.
/// </summary>
public partial class LevelScene
{
    private void UpdateWidescreenStage()
    {
        if (_runtime == null || _definition == null)
            return;

        Texture2D? texture;
        float originX;
        float originY;
        if (_runtime.Phase == LevelPhase.Won)
        {
            var reward = _definition.Reward;
            var isNote = reward != null && string.Equals(reward.EffectiveKind, "note", StringComparison.Ordinal);
            texture = isNote ? null : _assets.Texture("AwardScreen_Back.jpg");
            originX = 0f;
            originY = 0f;
            if (isNote)
                WidescreenStage.SetBackdropSolid(new Color(0.05f, 0.07f, 0.05f), new Color(0.10f, 0.13f, 0.08f));
            else
                WidescreenStage.SetBackdropSolid(new Color(0.28f, 0.20f, 0.10f), new Color(0.45f, 0.33f, 0.18f));
        }
        else
        {
            var background = _definition.Background;
            var textureName = background?.Texture ?? _definition.Presentation?.Background ?? string.Empty;
            texture = _assets.Texture(textureName);
            originX = (background?.OffsetX ?? _definition.Presentation?.BackgroundOffsetX ?? 0f) - _runtime.CameraX;
            originY = background?.OffsetY ?? _definition.Presentation?.BackgroundOffsetY ?? 0f;
            WidescreenStage.SetBackdropSolid(new Color(0.19f, 0.28f, 0.11f), new Color(0.38f, 0.52f, 0.22f));
        }
        WidescreenStage.SetBackdropTexture(texture, originX, originY);

        // ---- mirrored full-screen fades ------------------------------------------------
        var fade = _runtime.LevelAwardFadeAlpha;
        WidescreenStage.SetMask(WidescreenStage.MaskAwardFade,
            fade > 0.001f ? LevelAwardFadeColor(fade) : Colors.Transparent);

        var dark = Colors.Transparent;
        if (_cutsceneDarkLayer != null && _cutsceneDarkLayer.Visible)
        {
            var alpha = ZombiesWonDarkAlpha(_runtime.HouseEntryTicks);
            if (alpha > 0.001f)
                dark = new Color(0f, 0f, 0f, alpha);
        }
        WidescreenStage.SetMask(WidescreenStage.MaskCutsceneDark, dark);

        var awardScreenFade = Colors.Transparent;
        if (_runtime.Phase == LevelPhase.Won && _runtime.AwardScreenTicks < AwardScreenFadeTicks)
        {
            var screenFade = 1f - Mathf.Clamp(_runtime.AwardScreenTicks / (float)AwardScreenFadeTicks, 0f, 1f);
            if (screenFade > 0.001f)
                awardScreenFade = LevelAwardFadeColor(screenFade);
        }
        WidescreenStage.SetMask(WidescreenStage.MaskAwardScreenFade, awardScreenFade);

        WidescreenStage.SetHudVisible(_runtime.Phase != LevelPhase.Won);
    }

    /// <summary>
    /// Side-panel painter registered with WidescreenStage. Panels are positioned by the stage
    /// (left x=8, right x=visible.X-8-panelW); this draws live localized values using the
    /// existing level fonts only. No new bitmap art: procedural glyphs keep it crisp at any scale.
    /// </summary>
    private void DrawWidescreenHud(CanvasItem canvas, WidescreenHudLayout layout)
    {
        if (_runtime == null || _plan == null || _definition == null)
            return;
        var panelW = layout.PanelWidth;
        if (panelW < 44f)
            return;
        var chinese = _loc.IsChinese;
        var labelFont = chinese
            ? _assets.Font("cn19") ?? _assets.Font("DwarvenTodcraft18")
            : _assets.Font("DwarvenTodcraft18");
        var valueFont = _assets.Font("DwarvenTodcraft24") ?? _assets.Font("DwarvenTodcraft18");
        if (labelFont == null || valueFont == null)
            return;

        var labelColor = new Color(0.87f, 0.91f, 0.74f, 0.96f);
        var valueColor = new Color(1f, 0.90f, 0.42f, 1f);
        var dividerColor = new Color(0.86f, 0.78f, 0.44f, 0.34f);
        var labelScale = panelW < 78f ? 0.84f : 1f;

        var left = layout.LeftPanel;
        var right = layout.RightPanel;
        var leftCenter = left.Position.X + left.Size.X * 0.5f;
        var rightCenter = right.Position.X + right.Size.X * 0.5f;
        var top = left.Position.Y;

        // ---- left panel: economy ---------------------------------------------------------
        labelFont.DrawCentered(canvas, chinese ? "阳光" : "SUN", new Vector2(leftCenter, top + 30f), labelScale, labelColor);
        DrawWidescreenSunGlyph(canvas, new Vector2(leftCenter, top + 67f), 13f);
        // Same rule as the 800x600 HUD sun bank (DrawHud): before Battle the bank shows StartingSun.
        var shownSun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
        valueFont.DrawCentered(canvas, shownSun.ToString(CultureInfo.InvariantCulture),
            new Vector2(leftCenter, top + 108f), 1.6f, valueColor);
        DrawWidescreenDivider(canvas, left, top + 136f, dividerColor);
        labelFont.DrawCentered(canvas, chinese ? "金币" : "COINS", new Vector2(leftCenter, top + 164f), labelScale, labelColor);
        valueFont.DrawCentered(canvas, _runtime.WalletCoins.ToString(CultureInfo.InvariantCulture),
            new Vector2(leftCenter, top + 197f), 1.35f, valueColor);
        DrawWidescreenDivider(canvas, left, top + 224f, dividerColor);
        labelFont.DrawCentered(canvas, "16:9", new Vector2(leftCenter, top + 244f), 0.9f,
            new Color(0.86f, 0.78f, 0.44f, 0.55f));

        // ---- right panel: level / wave / progress ---------------------------------------
        labelFont.DrawCentered(canvas, chinese ? "关卡" : "LEVEL", new Vector2(rightCenter, top + 30f), labelScale, labelColor);
        valueFont.DrawCentered(canvas, _plan.Id, new Vector2(rightCenter, top + 64f), 1.5f, valueColor);
        DrawWidescreenDivider(canvas, right, top + 92f, dividerColor);
        labelFont.DrawCentered(canvas, chinese ? "波次" : "WAVE", new Vector2(rightCenter, top + 120f), labelScale, labelColor);
        var waveCount = Math.Max(1, _runtime.WaveCount);
        var waveIndex = Math.Clamp(_runtime.WaveIndex, 0, waveCount);
        valueFont.DrawCentered(canvas, $"{waveIndex}/{waveCount}", new Vector2(rightCenter, top + 152f), 1.35f, valueColor);
        var barWidth = Mathf.Max(12f, panelW - 22f);
        var barRect = new Rect2(right.Position.X + (panelW - barWidth) * 0.5f, top + 180f, barWidth, 10f);
        canvas.DrawRect(barRect.Grow(1.5f), new Color(0f, 0f, 0f, 0.55f));
        var progress = Mathf.Clamp(_runtime.ProgressMeterWidth / 150f, 0f, 1f);
        canvas.DrawRect(new Rect2(barRect.Position, new Vector2(barWidth * progress, barRect.Size.Y)),
            new Color(0.62f, 0.86f, 0.25f, 0.95f));
        canvas.DrawRect(barRect, new Color(0.86f, 0.78f, 0.44f, 0.55f), false, 1f);
        labelFont.DrawCentered(canvas, chinese ? "进度" : "PROGRESS", new Vector2(rightCenter, top + 209f), labelScale * 0.88f,
            new Color(0.87f, 0.91f, 0.74f, 0.72f));
        valueFont.DrawCentered(canvas, $"{(int)MathF.Round(progress * 100f)}%", new Vector2(rightCenter, top + 238f), 1.05f,
            new Color(0.70f, 0.88f, 0.44f, 0.95f));
    }

    private static void DrawWidescreenDivider(CanvasItem canvas, Rect2 panel, float y, Color color) =>
        canvas.DrawRect(new Rect2(panel.Position.X + 11f, y, panel.Size.X - 22f, 1f), color);

    private static void DrawWidescreenSunGlyph(CanvasItem canvas, Vector2 center, float radius)
    {
        var ray = new Color(1f, 0.84f, 0.24f, 0.92f);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * Mathf.Pi / 4f;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            canvas.DrawLine(center + direction * (radius + 3f), center + direction * (radius + 9f), ray, 2f);
        }
        canvas.DrawCircle(center, radius, new Color(1f, 0.74f, 0.12f, 1f));
        canvas.DrawCircle(center, radius * 0.68f, new Color(1f, 0.91f, 0.38f, 1f));
    }
}