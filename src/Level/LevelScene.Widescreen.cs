using System;
using Godot;
using PVZGodotZP.Actors;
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
/// r107: the 16:9 camera is the original keyframe track with its X values remapped into the
/// 1400px texture coverage (same times/easing; see WidescreenMotion), and the ZombiesWon board
/// shift is scaled by the covered fraction — no value-clamp plateaus or hard starts. The extra
/// visible columns are always real pixels, never a fill.
/// </summary>
public partial class LevelScene
{
    /// <summary>Logical horizontal offset O = max(0,(visibleX-800)/2): 0 at 4:3, 133.33 at 16:9.</summary>
    private float WsOffsetX => WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;

    /// <summary>Converts a root-local (content) pointer to the LEFT-anchored HUD's draw space.</summary>
    private Vector2 WsLeftHud(Vector2 contentPoint) => contentPoint + new Vector2(WsOffsetX, 0f);

    /// <summary>Converts a root-local (content) pointer to the RIGHT-anchored HUD's draw space.</summary>
    private Vector2 WsRightHud(Vector2 contentPoint) => contentPoint - new Vector2(WsOffsetX, 0f);

    /// <summary>Full visible span in content-root local coordinates (-O,0,800+2O,600 at 16:9).</summary>
    private Rect2 WsSpan() => WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);

    /// <summary>
    /// r113: the wave entrance fade is a 16:9-only presentation effect. Feed the live stage
    /// width (the same WsOffsetX that anchors the left HUD) to the actor bridge; 4:3 has O=0
    /// and therefore no fade at all. Called before every runtime advance and on (re)build.
    /// </summary>
    private void SyncWidescreenStageState()
    {
        if (_bridge is ActorSceneBridge actorBridge)
            actorBridge.WidescreenStageActive = WsOffsetX > 0.01f;
    }

    /// <summary>
    /// r107: the camera that actually draws the stage. In widescreen the original intro camera
    /// track (standard: -220..380, 1500..3500 and 4500..6000 ms smoothstep) runs past the
    /// 1400x600 background at both ends. r104 clamped the evaluated VALUE, which parked the
    /// camera at the boundary through the ease-in/out head and tail and then jumped straight
    /// to the ramp's mid speed (and stopped dead on the other side): the reported stiff
    /// pre-battle preview pan.
    ///
    /// Now the keyframe X VALUES are remapped into the covered camera interval while the
    /// keyframe times and easing stay untouched (WidescreenMotion.EvaluateCameraTrack): the
    /// full smoothstep runs from standstill to standstill and the post-confirm pan to battle
    /// camera 0 starts/ends with zero velocity as authored. In-range anchors stay exact
    /// (battle 0; chooser-preview hold 380 -> 247 = 380-O at 1280x720). Actors, sod, mowers
    /// and the background share this one value. At 4:3 (O=0) the original runtime camera is
    /// returned untouched.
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
            var (minCamera, maxCamera) = WidescreenMotion.CoverCameraRange(offsetX, texture.GetWidth(), half);
            var introCamera = _definition.Intro?.Camera;
            if (_runtime != null && introCamera?.Keyframes is { Count: > 0 } keyframes &&
                (_runtime.Phase == LevelPhase.Intro || _runtime.ChooserEnabled))
            {
                // Same tick condition runtime.CameraX uses (_cameraTrack.Evaluate(EffectiveCutsceneTick)).
                return WidescreenMotion.EvaluateCameraTrack(keyframes, introCamera.Easing,
                    _runtime.EffectiveCutsceneTick, minCamera, maxCamera);
            }
            // Battle / LawnLay without chooser control: raw camera is the settled battle value.
            return Mathf.Clamp(camera, minCamera, maxCamera);
        }
    }

    /// <summary>
    /// r107: CutScene::UpdateZombiesWon shifts the board 0..220 px right with an eased curve.
    /// At 16:9 the 1400x600 backdrop runs out on the left before raw shift 220. r104 clamped the
    /// evaluated shift to the bound (87 at battle camera 0 / 1280x720), so the eased move stopped dead
    /// at the limit. WidescreenMotion.RemapShiftToCover scales the raw shift curve by the
    /// covered fraction (same 87 end position at 1280x720) so the authored eased timing keeps its
    /// zero-velocity end. Runtime BoardShiftX stays untouched; 4:3 unchanged.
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
        var fullShift = _runtime?.HouseEntryBoardShiftMax ?? 0f;
        if (fullShift <= 0.0001f)
            return shift;
        var (low, high) = WidescreenMotion.CoverOriginRange(texture.GetWidth(), half);
        return WidescreenMotion.RemapShiftToCover(shift, fullShift, baseOrigin, low, high);
    }

    /// <summary>
    /// R75 REVIEW13-VIS-03: gameplay collection targets are ORIGINAL 4:3 content coordinates on
    /// every window. The old r104 code wrote HUD-screen-anchored x (45-O / 39-O) into the same
    /// runtime fields, which changed collected-sun credit ticks/state by window. Keep the runtime
    /// targets fixed here; SyncSunViews/SyncCoinViews apply the wide HUD offset to the visual
    /// flight only (same content target plus a presentation-only parent offset).
    /// </summary>
    private void SyncHudCollectTargets()
    {
        if (_runtime == null)
            return;
        _runtime.SunCollectTarget = new Vector2(SunCoinRules.GameplaySunCollectTargetX, SunCoinRules.GameplaySunCollectTargetY);
        _runtime.CoinCollectTarget = new Vector2(CoinRules.CoinBankTargetX, CoinRules.CoinBankTargetY);
    }

    /// <summary>
    /// r113/r118: Wall-nut Bowling's despawn X and the plant-projectile window follow the really
    /// visible stage edges instead of the fixed 800 content boundary. The visible span is [-O, 800+O]
    /// (16:9 at 1280x720 / 1920x1080 measures visible=1066x600, O=133, right = 933; 4:3: 800).
    /// The stage entity root is drawn
    /// at -StageCameraX + StageShiftFor(BoardShiftX), so a stage-world X appears at content-local
    /// X = worldX + entityRoot.Position.X; inverting that gives the visible world right edge.
    /// Only when there is real extra horizontal visible space (O > 0) is it pushed into the
    /// runtime; 4:3 always keeps the original hard 800 boundary. Battle camera/shift are 0, so
    /// the wide value is simply 933 (BowlingRules.DespawnRight then adds the nut radius -> 983).
    /// </summary>
    private void SyncWidescreenStageBounds()
    {
        if (_runtime == null)
            return;
        var half = WsOffsetX;
        if (half <= 0.01f)
        {
            _runtime.BowlingVisibleWorldRight = BowlingRules.LegacyDespawnRight;
            // r118: 4:3 keeps the exact original projectile window (0,800).
            _runtime.ProjectileVisibleWorldLeft = 0f;
            _runtime.ProjectileVisibleWorldRight = ProjectileCollision.WideBoardWidth;
            return;
        }
        var visible = GetViewport().GetVisibleRect().Size;
        var span = WidescreenLayout.VisibleSpanInContent(visible);
        var contentRight = span.End.X;
        var entityShift = -StageCameraX + StageShiftFor(_runtime.BoardShiftX);
        _runtime.BowlingVisibleWorldRight = contentRight - entityShift;
        // r118: the same real-view derivation feeds the plant-projectile despawn window.
        // In battle (camera 0, shift 0) the 16:9 visible world is [-133, 933]; the rule adds
        // ProjectileDespawnWindow.VisibleRightMargin (50) on the right -> 983, exactly the
        // same right boundary as r113's rolling nut. Left stays the real visible left edge.
        _runtime.ProjectileVisibleWorldLeft = span.Position.X - entityShift;
        _runtime.ProjectileVisibleWorldRight = contentRight - entityShift;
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
    /// r107: AwardScreen_Back is natively 800x600. In 16:9 (setting ON + real 1066x600 viewport)
    /// the SAME original bitmap is widened to 1066x600 by content-aligned horizontal slices
    /// (WidescreenArt.AwardWideSlices: the outer frame stays 1:1 at both real screen edges, the
    /// paper margins stretch, the title bar / card column / text column stay centred 1:1 behind
    /// the original 800x600 content coordinates). No wide-patch bitmap, no blur/soft fill.
    /// Returns false at 4:3 or when the slices cannot be drawn (caller then draws the original
    /// 800x600 page 1:1 at content-local (0,0), exactly as before).
    /// </summary>
    private bool DrawAwardWideBackdrop(CanvasItem canvas, Texture2D back)
    {
        if (WsOffsetX <= 0.01f || !WidescreenArt.IsActive(this))
            return false;
        // v1.0.1: center the 1066-wide page at content x=-133 (not -O): on a narrower screen
        // (visible 960/1066 at O 80/133) both sides are cropped equally and the centred
        // card/text column stays on the centred 800 content root. At 16:9 -133 == -O(exact).
        return WidescreenArt.DrawOriginalAwardWide(canvas, back, WidescreenArt.Origin1066(this));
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
