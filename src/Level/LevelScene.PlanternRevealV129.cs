using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.2.9 v1129-plantern-reveal. 1051 GridItem::DrawScaryPot (GridItem.cpp 298-384)
/// reveals a Scary Pot's content while a Plantern is nearby: back cel, content, front cel at
/// alpha AnimateCurve(0,50,counter,255,58,LINEAR). The zombie content is
/// mApp->mReanimatorCache->DrawCachedZombie(&amp;aInsideGraphics, aXPos+aOffsetX, aYPos+aOffsetY,
/// mZombieType): the fixed 200x210 ReanimatorCache frame (the same bitmap the I,Zombie seed
/// packets show) drawn whole at graphics scale 0.4 — Gargantuar 0.3 at (+9,+7) — with offsets
/// (6,19), Football (1,16), Gargantuar (15,26). The pre-v1.2.9 port instead built one offscreen
/// 300x300 SubViewport per zombie with a LIVE ReanimPlayer idle pose and squeezed its texture
/// into 56x58 at (x+40-dw/2, y+54-dh/2), which is why the reveal looked like garbage. This
/// partial owns the cached-frame draw (r95 RuntimeSeedPacketRenderer.TryGetZombieCacheFrame, fixed
/// 200x210 including JACK_IN_THE_BOX_ZOMBIE), the exact 1051 geometry and the REANIM_SUN reveal.</summary>
public sealed partial class LevelScene
{
    /// <summary>1051 ReanimatorCache::MakeCachedZombieFrame fixed cache bitmap (200x210).</summary>
    internal const float PlanternZombieCacheWidth = 200f;
    internal const float PlanternZombieCacheHeight = 210f;
    /// <summary>1051 REANIM_SUN override scale in DrawScaryPot (OverrideScale(0.5,0.5)).</summary>
    internal const float PlanternSunGraphicsScale = 0.5f;
    internal const string PlanternSunReanim = "Sun";

    // v1.2.9 test/diagnostic counters of the live pot reveal draw path (DrawScaryPotRow).
    private int _planternZombieRevealAttempts;
    private int _planternZombieRevealHits;
    private int _planternZombieRevealMisses;
    private string _planternZombieRevealLastKey = string.Empty;
    private float _planternZombieRevealLastScale;
    private Vector2 _planternZombieRevealLastTopLeft;
    private Vector2 _planternZombieRevealLastSize;
    private string _planternZombieRevealLastError = string.Empty;
    private string _planternZombieRevealLastEmptyKeyReason = string.Empty;
    private readonly HashSet<string> _planternZombieRevealWarned = new(StringComparer.Ordinal);

    /// <summary>1051 GridItem::DrawScaryPot 320-337. scale/offset before
    /// DrawCachedZombie: default scale 0.4, offset (6,19); ZOMBIE_FOOTBALL (the port's
    /// FOOTBALL_ZOMBIE content id / Z_08 actor) scale 0.4, offset (1,16); ZOMBIE_GARGANTUAR
    /// (GARGANTUAR / Z_24) scale 0.3, offset += (9,7) on the defaults = (15,26). Both source
    /// checks are independent ifs on an exclusive type.</summary>
    internal static void ResolvePlanternZombieReveal(string? zombieKey, out float scale, out float offsetX, out float offsetY)
    {
        scale = 0.4f; offsetX = 6f; offsetY = 19f;
        var key = (zombieKey ?? string.Empty).Trim();
        if (key.Equals("FOOTBALL_ZOMBIE", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Z_08", StringComparison.OrdinalIgnoreCase))
        {
            scale = 0.4f; offsetX = 1f; offsetY = 16f;
            return;
        }
        if (key.Equals("GARGANTUAR", StringComparison.OrdinalIgnoreCase) ||
            key.Equals("Z_24", StringComparison.OrdinalIgnoreCase))
        {
            scale = 0.3f; offsetX = 15f; offsetY = 26f;
        }
    }

    /// <summary>1051 DrawCachedZombie destination: (aXPos+offset, 200*scale, 210*scale) —
    /// 80x84 for scale 0.4 and 60x63 for Gargantuar's 0.3.</summary>
    internal static Rect2 PlanternZombieRevealDest(float x, float y, float scale, float offsetX, float offsetY) =>
        new(x + offsetX, y + offsetY, PlanternZombieCacheWidth * scale, PlanternZombieCacheHeight * scale);

    /// <summary>1051 GridItem::DrawScaryPot 350-358: REANIM_SUN offset (42,62) per sun plus
    /// the index switch — case 4 +5,-15 was missing in the pre-v1.2.9 port.</summary>
    internal static Vector2 PlanternSunRevealOffset(int index)
    {
        var ox = 42f; var oy = 62f;
        switch (index)
        {
            case 1: ox += 3f; oy -= 20f; break;
            case 2: ox -= 6f; oy -= 10f; break;
            case 3: ox += 6f; oy -= 5f; break;
            case 4: ox += 5f; oy -= 15f; break;
        }
        return new Vector2(ox, oy);
    }

    /// <summary>1051 GridItem::DrawScaryPot 312-316: aInsideGraphics scale 0.7, DrawSeedPacket at
    /// (aXPos+23, aYPos+33) — unchanged by v1.2.9 (LEFTPEATER still draws the REPEATER art
    /// mirrored inside the same rectangle via the RuntimeSeedPacketRenderer MirrorX path).</summary>
    internal const float PlanternSeedRevealScale = 0.7f;
    internal const float PlanternSeedRevealOffsetX = 23f;
    internal const float PlanternSeedRevealOffsetY = 33f;

    /// <summary>1051 DrawScaryPot 307: content (and the front-cel transparency fade) only while
    /// mTransparentCounter &gt; 0; at 0 the pot is the ordinary closed pot (front cel white).</summary>
    internal static bool PlanternPotRevealsContent(int transparentCounter) => transparentCounter > 0;

    /// <summary>1051 TodAnimateCurve(0,50,counter,255,58,CURVE_LINEAR): the front cel alpha.
    /// 0 -&gt; 255, 25 -&gt; 156.5, 50 -&gt; 58.</summary>
    internal static float PlanternPotFrontAlpha(int transparentCounter) =>
        255f - 197f * Math.Clamp(transparentCounter / 50f, 0f, 1f);

    /// <summary>Resolve one zombie reveal exactly as DrawScaryPotRow does: content key (pot's
    /// ZombieId, else the actor id for ZombieTypeIndex), 1051 geometry and the fixed 200x210
    /// cache frame from RuntimeSeedPacketRenderer (r95 API; same cache entry as the I,Zombie
    /// seed packet art, plus the non-card JACK_IN_THE_BOX_ZOMBIE). Records diagnostics; returns
    /// false without throwing for a missing/unknown key (logged once per key).</summary>
    internal bool ResolvePlanternZombieReveal(ScaryPotRuntime pot, float x, float y, out string key, out float scale,
        out float offsetX, out float offsetY, out Vector2 topLeft, out Vector2 size, out SeedPacketPlantArt? art)
    {
        key = pot.ZombieId;
        scale = 0.4f; offsetX = 6f; offsetY = 19f; topLeft = Vector2.Zero; size = Vector2.Zero; art = null;
        if (string.IsNullOrWhiteSpace(key) && pot.ZombieTypeIndex >= 0 &&
            _bridge.TryGetActorIdForZombie(pot.ZombieTypeIndex, out var actorId))
            key = actorId;
        _planternZombieRevealAttempts++;
        if (string.IsNullOrWhiteSpace(key))
        {
            var reason = $"pot id={pot.Id} has neither ZombieId nor a resolvable ZombieTypeIndex={pot.ZombieTypeIndex}";
            _planternZombieRevealLastEmptyKeyReason = reason;
            RecordPlanternZombieRevealMiss("<empty>", reason);
            return false;
        }
        ResolvePlanternZombieReveal(key, out scale, out offsetX, out offsetY);
        topLeft = new Vector2(x + offsetX, y + offsetY);
        size = new Vector2(PlanternZombieCacheWidth * scale, PlanternZombieCacheHeight * scale);
        _planternZombieRevealLastKey = key;
        _planternZombieRevealLastScale = scale;
        _planternZombieRevealLastTopLeft = topLeft;
        _planternZombieRevealLastSize = size;
        if (_packetRenderer.TryGetZombieCacheFrame(key, out var frameArt, out var error) && frameArt != null)
        {
            art = frameArt;
            _planternZombieRevealHits++;
            _planternZombieRevealLastError = string.Empty;
            return true;
        }
        RecordPlanternZombieRevealMiss(key, string.IsNullOrEmpty(error) ? "no cache frame" : error);
        return false;
    }

    private void RecordPlanternZombieRevealMiss(string key, string error)
    {
        _planternZombieRevealMisses++;
        _planternZombieRevealLastError = error ?? string.Empty;
        var dedupe = string.IsNullOrEmpty(key) ? "<empty>" : key;
        if (_planternZombieRevealWarned.Add(dedupe))
            GD.PushWarning($"LEVEL scary pot plantern zombie cache frame skipped key={dedupe}: {error}");
        GD.Print($"LEVEL scary pot plantern zombie cache frame SKIPPED key={dedupe}: {error}");
    }

    /// <summary>1051 DrawCachedZombie: draw the whole fixed 200x210 cache frame (HD 400x420
    /// raster mapped into the same logical rectangle) at (x+offX, y+offY) scaled by 0.4/0.3.
    /// No card frame, price, grayness, tint or live animation; only the cache bitmap.</summary>
    private void DrawPlanternZombieReveal(CanvasItem canvas, ScaryPotRuntime pot, float x, float y)
    {
        if (!ResolvePlanternZombieReveal(pot, x, y, out _, out _, out _, out _, out _, out var size, out var art) || art == null)
            return;
        var texture = art.HighResolutionFrame ?? art.NativeFrame;
        if (texture == null)
        {
            _planternZombieRevealHits--;
            RecordPlanternZombieRevealMiss(_planternZombieRevealLastKey, "cache frame has no texture");
            return;
        }
        var left = _planternZombieRevealLastTopLeft.X; var top = _planternZombieRevealLastTopLeft.Y;
        canvas.DrawTextureRect(texture, new Rect2(left, top, size.X, size.Y), false, Colors.White);
    }

    /// <summary>1051 GridItem::DrawScaryPot 340-362 sun content. The source builds a
    /// REANIM_SUN reanimation, OverrideScale(0.5,0.5), SetPosition(aXPos+offset) and draws it at
    /// animation time 0 for every sun in the pot. The port reproduces the frame-0 pose from the
    /// loaded "Sun" definition: every track at its anim_all start frame, drawn in track order
    /// through the same per-track transform ReanimPlayer uses (rotation -kx/-ky, scale sx/sy,
    /// origin x/y) under the 0.5 graphics scale. Pre-v1.2.9 drew only Sun1.png (36x36, not
    /// 48x48) centred at the offset — wrong part, size and anchor — and had no case 4.</summary>
    private void DrawPlanternSunReveal(CanvasItem canvas, float x, float y, int sunCount)
    {
        if (sunCount <= 0) return;
        var definition = _assets.Reanim(PlanternSunReanim);
        var animation = definition?.FindAnimation("anim_all") ?? definition?.FirstAnimation;
        if (definition == null || animation == null)
        {
            GD.PushWarning($"LEVEL scary pot plantern sun reanim '{PlanternSunReanim}' missing");
            return;
        }
        var frameIndex = Math.Clamp(animation.StartFrame, 0, definition.TimelineFrames - 1);
        // Godot 4 C# Transform2D(rotation, scale, skew, position): scale 0.5, no translation yet.
        var scaleOverlay = new Transform2D(0f, new Vector2(PlanternSunGraphicsScale, PlanternSunGraphicsScale), 0f, Vector2.Zero);
        for (var i = 0; i < sunCount; i++)
        {
            var offset = PlanternSunRevealOffset(i);
            var overlay = new Transform2D(0f, new Vector2(x + offset.X, y + offset.Y)) * scaleOverlay;
            for (var t = 0; t < definition.Tracks.Count; t++)
            {
                var track = definition.Tracks[t];
                if (track.IsAnimationMarker || frameIndex >= track.Frames.Length) continue;
                var frame = track.Frames[frameIndex];
                var cel = Mathf.RoundToInt(frame.F);
                if (cel < 0 || string.IsNullOrEmpty(frame.Image)) continue;// hidden at frame 0
                var info = definition.GetTexture(frame.Image);
                if (info == null) continue;
                if (cel >= info.Columns * info.Rows) cel %= info.Columns;
                var rx = -Mathf.DegToRad(frame.Kx); var ry = -Mathf.DegToRad(frame.Ky);
                var xAxis = new Vector2(Mathf.Cos(rx) * frame.Sx, -Mathf.Sin(rx) * frame.Sx);
                var yAxis = new Vector2(Mathf.Sin(ry) * frame.Sy, Mathf.Cos(ry) * frame.Sy);
                var quad = new Transform2D(xAxis, yAxis, new Vector2(frame.X, frame.Y));
                canvas.DrawSetTransformMatrix(overlay * quad);
                var dest = new Rect2(0f, 0f, info.CelWidth, info.CelHeight);
                var src = new Rect2(cel * info.CelWidth, 0f, info.CelWidth, info.CelHeight);
                canvas.DrawTextureRectRegion(info.Texture, dest, src, new Color(1f, 1f, 1f, Mathf.Clamp(frame.A, 0f, 1f)));
            }
        }
        canvas.DrawSetTransformMatrix(Transform2D.Identity);
    }
}
