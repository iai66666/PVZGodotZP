using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI;

namespace PVZGodotZP.Level;

/// <summary>
/// r104 16:9 level support. The centered 800x600 content root keeps every original coordinate
/// (board, lawn, actors, dialogs, hit rects) untouched; in widescreen the root is simply not
/// clipped (WidescreenLayout.AttachContentRoot(allowOverflow:true)) so the REAL wider world art
/// already present in the original data (1400x600 day/night/pool backgrounds, street, actors in
/// the extra columns) spills across the full visible span. There is no side backdrop stage and
/// no side HUD. Instead the ORIGINAL HUD widgets are anchored to the screen edges:
///   left group  (seed bank, sun counter, cards, shovel, coin bank, tooltips) -> shifted by -O
///   right group (Menu stone button, flag meter, Level label, GameOver Main Menu) -> +O
///   center      (all dialogs / pause / options / almanac / award page / chooser modal) -> unchanged
/// Camera and the ZombiesWon board shift are clamped to the original 1400px texture coverage
/// (window-bounded camera) so the extra visible columns are always real pixels, never a fill.
/// </summary>
public partial class LevelScene
{
    // Cached blurred ambient cover for the natively 800x600 AwardScreen_Back illustration.
    private Texture2D? _awardWideBlur;
    private Texture2D? _awardWideBlurSource;

    /// <summary>Logical horizontal offset O = max(0,(visibleX-800)/2): 0 at 4:3, 133.33 at 16:9.</summary>
    private float WsOffsetX => WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;

    /// <summary>Converts a root-local (content) pointer to the LEFT-anchored HUD's draw space.</summary>
    private Vector2 WsLeftHud(Vector2 contentPoint) => contentPoint + new Vector2(WsOffsetX, 0f);

    /// <summary>Converts a root-local (content) pointer to the RIGHT-anchored HUD's draw space.</summary>
    private Vector2 WsRightHud(Vector2 contentPoint) => contentPoint - new Vector2(WsOffsetX, 0f);

    /// <summary>Full visible span in content-root local coordinates (-O,0,800+2O,600 at 16:9).</summary>
    private Rect2 WsSpan() => WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);

    /// <summary>
    /// The camera that actually draws the stage. In widescreen the original intro camera track
    /// (-220..380) runs past the 1400x600 background at both ends; clamping it to the texture
    /// coverage keeps the whole visible span filled with real background pixels. Actors, sod,
    /// mowers and the background share this one value, so the scene never splits apart. Battle
    /// camera 0 is inside the range (unchanged); at 4:3 (O=0) the original track already fits.
    /// </summary>
    private float StageCameraX
    {
        get
        {
            var camera = _runtime?.CameraX ?? 0f;
            var half = WsOffsetX;
            if (half <= 0.01f || _definition == null || _assets == null)
                return camera;
            var background = _definition.Background;
            var textureName = background?.Texture ?? _definition.Presentation?.Background ?? string.Empty;
            var texture = _assets.Texture(textureName);
            if (texture == null || texture.GetWidth() <= 0)
                return camera;
            var offsetX = background?.OffsetX ?? _definition.Presentation?.BackgroundOffsetX ?? 0f;
            var origin = offsetX - camera;
            var clamped = WidescreenLayout.ClampOriginToCover(origin, texture.GetWidth(), ReferenceWidth + 2f * half);
            return offsetX - clamped;
        }
    }

    /// <summary>
    /// r104: CutScene::UpdateZombiesWon shifts the board 0..220 px right. In widescreen the
    /// 1400x600 backdrop would run out on the left before the shift ends, so clamp the effective
    /// drawing shift to the texture coverage. The runtime's BoardShiftX stays untouched.
    /// </summary>
    private float StageShiftFor(float shift)
    {
        var half = WsOffsetX;
        if (half <= 0.01f || _definition == null || _assets == null || Mathf.Abs(shift) < 0.0001f)
            return shift;
        var background = _definition.Background;
        var textureName = background?.Texture ?? _definition.Presentation?.Background ?? string.Empty;
        var texture = _assets.Texture(textureName);
        if (texture == null || texture.GetWidth() <= 0)
            return shift;
        var offsetX = background?.OffsetX ?? _definition.Presentation?.BackgroundOffsetX ?? 0f;
        var baseOrigin = offsetX - StageCameraX;
        var target = WidescreenLayout.ClampOriginToCover(baseOrigin + shift, texture.GetWidth(), ReferenceWidth + 2f * half);
        return target - baseOrigin;
    }

    /// <summary>
    /// r104: the sun / coin collect flight targets are drawn in stage (content) coordinates and
    /// point at the HUD counters. The counters now sit on the screen's left edge, i.e. at
    /// content x = original - O, so the flight targets follow. At 4:3 O=0 -> original constants.
    /// </summary>
    private void SyncHudCollectTargets()
    {
        if (_runtime == null)
            return;
        var half = WsOffsetX;
        _runtime.SunCollectTarget = new Vector2(45f - half, 30f);
        _runtime.CoinCollectTarget = new Vector2(CoinRules.CoinBankTargetX - half, CoinRules.CoinBankTargetY);
    }

    /// <summary>Widened full-view fades for the award/cutscene layers (content-local rect).</summary>
    private Rect2 WsFullView() => new(-WsOffsetX, 0f, ReferenceWidth + 2f * WsOffsetX, ReferenceHeight);

    /// <summary>r104: tooltips live in the left-anchored HUD space (cards / shovel moved to the screen's left edge).</summary>
    private void DrawTooltipWide(CanvasItem canvas)
    {
        canvas.DrawSetTransform(new Vector2(-WsOffsetX, 0f));
        DrawTooltip(canvas);
        canvas.DrawSetTransform(Vector2.Zero);
    }

    /// <summary>
    /// r104: AwardScreen_Back is natively 800x600. In widescreen the centered original page stays
    /// pixel-identical; outside it uses a soft blurred ambient fill of that SAME original art (no
    /// new UI, no gradient). Falls back to edge-column continuation if the blur cannot be built.
    /// </summary>
    private void DrawAwardWideBackdrop(CanvasItem canvas, Texture2D back)
    {
        var half = WsOffsetX;
        if (half <= 0.01f)
            return;
        if (!ReferenceEquals(_awardWideBlurSource, back))
        {
            _awardWideBlurSource = back;
            _awardWideBlur = WidescreenBackdrop.MakeBlurredCover(back);
        }
        if (_awardWideBlur != null)
        {
            canvas.DrawTextureRect(_awardWideBlur, WsSpan(), false, new Color(0.80f, 0.82f, 0.88f, 1f));
            return;
        }
        canvas.DrawTextureRectRegion(back, new Rect2(-half, 0f, half, ReferenceHeight),
            new Rect2(0f, 0f, 1f, ReferenceHeight), Colors.White);
        canvas.DrawTextureRectRegion(back, new Rect2(ReferenceWidth, 0f, half, ReferenceHeight),
            new Rect2(Mathf.Max(0, back.GetWidth() - 1), 0f, 1f, ReferenceHeight), Colors.White);
    }

    /// <summary>
    /// r104: the centered 800x600 root no longer clips in widescreen, so its GUI hit area must
    /// cover the full visible span (the anchored HUD lives in the side bands too). Coordinates are
    /// still content-local: screenX - O. At 4:3 this is exactly the original 800x600 rectangle.
    /// </summary>
    public override bool _HasPoint(Vector2 point)
    {
        var half = WsOffsetX;
        if (half <= 0.01f)
            return point.X >= 0f && point.Y >= 0f && point.X < ReferenceWidth && point.Y < ReferenceHeight;
        return point.X >= -half - 0.01f && point.X <= ReferenceWidth + half + 0.01f &&
               point.Y >= -0.01f && point.Y <= ReferenceHeight + 0.01f;
    }
}
