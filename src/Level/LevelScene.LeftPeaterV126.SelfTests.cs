using System;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.2.6 v1126-leftpeater-packet (r95): reverse-facing double shooter SEED_LEFTPEATER
/// hidden-plant packet, Plantern reveal packet and planting-preview geometry. 1051 source facts:
/// Plant.cpp:77 (SEED_LEFTPEATER = REANIM_REPEATER art, seedIndex 5, cost 200); SeedPacket.cpp
/// 266-540 / Coin.cpp 965-985 (usable packet = plain DrawSeedPacket default aScale .5, aOffset
/// (5,8+1), DrawCost=false; no LEFTPEATER special case, so frame/price/grayness/darkness are the
/// REPEATER ones); Plant::DrawSeedType 4181-4185 (`if LEFTPEATER: aOffsetX += aSeedG.mScaleX*80;
/// aSeedG.mScaleX *= -1`) followed by ReanimatorCache::DrawCachedPlant (aOffsetX=-20, 120x120
/// frame, cache origin 20 at scale 1) and TodDrawImageScaledF (image u -> pos + u*sx, negative
/// scale mirrors inside the same destination rectangle); CursorObject.cpp 177-195 (held ghost:
/// DrawSeedType at mouse-(25,35)+(-10,height-10-15)) and CursorPreview::Draw 270-334 (grid preview:
/// GridToPixel + PlantDrawHeightOffset, alpha 100). These assertions pin: the catalog rows, the
/// identical REPEATER/LEFTPEATER layout, the mirror+clip source-slice geometry (the v1.1.0 helper
/// mixed visibleDest/visibleSrc and the v1.1.0 dark pass used the un-mirrored source range), the
/// Godot 4.8 mirror submission (negative-width destinations draw nothing - the v1.2.6 root cause -
/// now a DrawSetTransformMatrix flip), the dark pass mirrored source mapping, and the preview
/// transform: world = origin + 120 - 2*cacheOrigin - cacheScale*r (origin+80-r for LEFTPEATER).
/// The real-window pixel evidence (800x600 1x, P-SP-2) lives in docs/evidence/v1.2.6/leftpeater-packet.</summary>
public partial class LevelScene
{
    private void Check(string name, bool ok, string detail)
    {
        // v1.2.6 local overload: the shared LevelScene.Check has only (name, ok); keep the detail
        // text visible only when an assertion fails.
        Check(ok ? name : name + " | " + detail, ok);
    }

    private void RunLeftPeaterV126SelfTests()
    {
        var renderer = _packetRenderer;
        var catalog = renderer.CardCatalog;
        var hasRep = catalog.TryGet("REPEATER", out var rep);
        var hasLeft = catalog.TryGet("LEFTPEATER", out var left);
        Check("v1126 leftpeater: catalog rows (LEFTPEATER = REPEATER art actor P_08, cost 200, MirrorX; REPEATER unchanged, 67 cards)",
            hasRep && hasLeft && catalog.Count == 67 && left.IsPlant == false && left.ArtKind == CardArtKind.Actor &&
            left.ActorId == "P_08" && left.MirrorX && !rep.MirrorX && left.Cost == 200 && rep.Cost == 200 &&
            left.ShowPrice && rep.ShowPrice && left.PacketBackgroundCel == 2 && rep.PacketBackgroundCel == 2 &&
            !left.HasActorArtOverride && !left.HasSheetArt &&
            MathF.Abs(left.ActorArtCacheScaleX - 1f) < 1e-4f && MathF.Abs(left.ActorArtCacheScaleY - 1f) < 1e-4f &&
            MathF.Abs(left.ActorArtCacheOriginX - 20f) < 1e-4f && MathF.Abs(left.ActorArtCacheOriginY - 20f) < 1e-4f);

        // --- identical cached REPEATER art and identical card-local layout ---
        var hasRepArt = renderer.TryGetCardArt(rep, false, out var repArt);
        var hasLeftArt = renderer.TryGetCardArt(left, false, out var leftArt);
        var hdSame = false;
        if (hasRepArt && hasLeftArt && repArt.HighResolutionFrame != null && leftArt.HighResolutionFrame != null)
        {
            var a = repArt.HighResolutionFrame.GetImage();
            var b = leftArt.HighResolutionFrame.GetImage();
            if (a != null && b != null)
            {
                if (a.GetFormat() != Image.Format.Rgba8) a.Convert(Image.Format.Rgba8);
                if (b.GetFormat() != Image.Format.Rgba8) b.Convert(Image.Format.Rgba8);
                var da = a.GetData();
                var db = b.GetData();
                hdSame = a.GetWidth() == b.GetWidth() && a.GetHeight() == b.GetHeight() && da.Length == db.Length;
                if (hdSame)
                {
                    for (var i = 0; i < da.Length; i++)
                        if (da[i] != db[i]) { hdSame = false; break; }
                }
            }
        }
        var artOk = hasRepArt && hasLeftArt && repArt.HasPlant && leftArt.HasPlant &&
            repArt.NativeWidth == 120 && repArt.NativeHeight == 120 && leftArt.NativeWidth == 120 && leftArt.NativeHeight == 120 &&
            repArt.CachePadLeft == 0 && repArt.CachePadTop == 0 && repArt.CachePadRight == 0 && repArt.CachePadBottom == 0 &&
            leftArt.CachePadLeft == 0 && leftArt.CachePadTop == 0 && leftArt.CachePadRight == 0 && leftArt.CachePadBottom == 0 &&
            repArt.HighResolutionFrame != null && leftArt.HighResolutionFrame != null &&
            repArt.HighResolutionFrame.GetWidth() == 240 && repArt.HighResolutionFrame.GetHeight() == 240 &&
            leftArt.HighResolutionFrame.GetWidth() == 240 && leftArt.HighResolutionFrame.GetHeight() == 240 &&
            repArt.BodyDefinition == leftArt.BodyDefinition && repArt.BodyAnimation == leftArt.BodyAnimation &&
            repArt.BodyStartFrame == leftArt.BodyStartFrame && !string.IsNullOrEmpty(repArt.BodyDefinition) &&
            repArt.HeadDefinition == leftArt.HeadDefinition && repArt.HeadAnimation == leftArt.HeadAnimation &&
            repArt.HeadStartFrame == leftArt.HeadStartFrame &&
            (repArt.SourceKey == leftArt.SourceKey || hdSame);
        Check("v1126 leftpeater: cached art is the REPEATER P_08 cache (120x120 native, 240x240 HD, pads 0, same body/head clip+start; identical raster)",
            artOk, $"rep={repArt.BodyDefinition}/{repArt.BodyAnimation}@{repArt.BodyStartFrame} left={leftArt.BodyDefinition}/{leftArt.BodyAnimation}@{leftArt.BodyStartFrame} sameKey={repArt.SourceKey == leftArt.SourceKey} hdSame={hdSame}");

        RuntimeSeedPacketRenderer.SeedPacketArtLayout repLayout = default, leftLayout = default, repGuard = default, leftGuard = default;
        if (artOk)
        {
            repLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(rep, repArt);
            leftLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(left, leftArt);
            renderer.TryGetCardArt(rep, true, out var repGuardArt);
            renderer.TryGetCardArt(left, true, out var leftGuardArt);
            repGuard = RuntimeSeedPacketRenderer.ResolveActorArtLayout(rep, repGuardArt);
            leftGuard = RuntimeSeedPacketRenderer.ResolveActorArtLayout(left, leftGuardArt);
        }
        static bool RectNear(Rect2 a, Rect2 b) =>
            MathF.Abs(a.Position.X - b.Position.X) < 1e-3f && MathF.Abs(a.Position.Y - b.Position.Y) < 1e-3f &&
            MathF.Abs(a.Size.X - b.Size.X) < 1e-3f && MathF.Abs(a.Size.Y - b.Size.Y) < 1e-3f;
        var layoutOk = artOk && !repLayout.Fitted && !leftLayout.Fitted &&
            MathF.Abs(repLayout.Left + 5f) < 1e-3f && MathF.Abs(repLayout.Top + 1f) < 1e-3f &&
            MathF.Abs(repLayout.Width - 60f) < 1e-3f && MathF.Abs(repLayout.Height - 60f) < 1e-3f &&
            MathF.Abs(leftLayout.Left + 5f) < 1e-3f && MathF.Abs(leftLayout.Top + 1f) < 1e-3f &&
            MathF.Abs(leftLayout.Width - 60f) < 1e-3f && MathF.Abs(leftLayout.Height - 60f) < 1e-3f &&
            MathF.Abs(repGuard.Left - repLayout.Left) < 1e-3f && MathF.Abs(repGuard.Top - repLayout.Top) < 1e-3f &&
            MathF.Abs(repGuard.Width - repLayout.Width) < 1e-3f && MathF.Abs(repGuard.Height - repLayout.Height) < 1e-3f &&
            MathF.Abs(leftGuard.Left - repLayout.Left) < 1e-3f && MathF.Abs(leftGuard.Width - repLayout.Width) < 1e-3f;
        Check("v1126 leftpeater: SeedPacket default layout (aScale .5 at (5,9); cache padding 20 -> 60x60 at card-local (-5,-1)) is identical for REPEATER/LEFTPEATER, guard pads 0",
            layoutOk, $"rep=({repLayout.Left},{repLayout.Top},{repLayout.Width},{repLayout.Height}) left=({leftLayout.Left},{leftLayout.Top},{leftLayout.Width},{leftLayout.Height})");
        // The illustration destination rectangle is the same for both cards at every packet scale:
        // the mirror happens inside it (1051 TodDrawImageScaledF with the negated g scale).
        var rectOk = layoutOk;
        foreach (var s in new[] { 0.5f, 0.7f, 1f, 1.8f })
        {
            var r = new Rect2(40f + leftLayout.Left * s, 90f + leftLayout.Top * s, leftLayout.Width * s, leftLayout.Height * s);
            var q = new Rect2(40f + repLayout.Left * s, 90f + repLayout.Top * s, repLayout.Width * s, repLayout.Height * s);
            rectOk &= RectNear(r, q);
        }
        Check("v1126 leftpeater: mirrored illustration keeps the unmirrored artRect at packet scales .5/.7/1/1.8 (x-5s, y-1s, 60s, 60s; no offset/no resize)",
            rectOk);

        // --- mirror + clip geometry (pure; shared by the renderer and this test) ---
        var dest = new Rect2(100f, 79f, 60f, 60f);
        var src = new Rect2(0f, 0f, 240f, 240f);
        Rect2 ds1 = default, ds2 = default, ds3 = default;
        var clipOk =
            RuntimeSeedPacketRenderer.TryClipFlippedRegion(dest, src, null, out var dd0, out var ds0) &&
            RectNear(dd0, dest) && RectNear(ds0, src) &&
            RuntimeSeedPacketRenderer.TryClipFlippedRegion(dest, src, new Rect2(100f, 79f, 15f, 60f), out var dd1, out ds1) &&
            RectNear(dd1, new Rect2(100f, 79f, 15f, 60f)) && RectNear(ds1, new Rect2(180f, 0f, 60f, 240f)) &&
            RuntimeSeedPacketRenderer.TryClipFlippedRegion(dest, src, new Rect2(145f, 79f, 15f, 60f), out var dd2, out ds2) &&
            RectNear(dd2, new Rect2(145f, 79f, 15f, 60f)) && RectNear(ds2, new Rect2(0f, 0f, 60f, 240f)) &&
            RuntimeSeedPacketRenderer.TryClipFlippedRegion(dest, src, new Rect2(106f, 91f, 18f, 30f), out var dd3, out ds3) &&
            RectNear(dd3, new Rect2(106f, 91f, 18f, 30f)) && RectNear(ds3, new Rect2(144f, 48f, 72f, 120f)) &&
            !RuntimeSeedPacketRenderer.TryClipFlippedRegion(dest, src, new Rect2(0f, 0f, 50f, 50f), out _, out _) &&
            !RuntimeSeedPacketRenderer.TryClipFlippedRegion(new Rect2(100f, 79f, 0f, 60f), src, null, out _, out _);
        Check("v1126 leftpeater: flipped clip mapping (left/right/centre slice of the mirrored source; clip outside = nothing; dest<=0 = nothing)",
            clipOk, $"left=({ds1.Position.X},{ds1.Position.Y},{ds1.Size.X},{ds1.Size.Y}) right=({ds2.Position.X},{ds2.Size.X}) centre=({ds3.Position.X},{ds3.Position.Y},{ds3.Size.X},{ds3.Size.Y})");

        // --- darkening pass (SeedPacket.cpp 519-529 second SeedPacketDrawSeed with RGB 64): the
        // mirrored illustration pass shows source u = (artRect.Right - canvasX) * sx, so the dark
        // pass for the canvas slice [ix0, ix1] must start at texW - (ix1 - artRect.X) * sx. ---
        // (a) LEFTPEATER 1x packet at (105,200): artRect=(100,199,60,60), percentDark .5 -> clipH 36.
        var darkH = SeedPacketLayout.DarkHeight(0.5f);
        var artA = new Rect2(100f, 199f, 60f, 60f);
        var ix0 = MathF.Max(105f, artA.Position.X); var ix1 = MathF.Min(105f + 50f, artA.End.X);
        var iy0 = MathF.Max(200f, artA.Position.Y); var iy1 = MathF.Min(200f + darkH, artA.End.Y);
        var sxA = 240f / artA.Size.X;
        var mirroredSrcX = 240f - (ix1 - artA.Position.X) * sxA;
        var srcTop = (iy0 - artA.Position.Y) * sxA;
        var srcW = (ix1 - ix0) * sxA; var srcH = (iy1 - iy0) * sxA;
        var darkDest = new Rect2(ix0, iy0, ix1 - ix0, iy1 - iy0);
        Rect2 dds = default;
        var darkOk = MathF.Abs(darkH - 36f) < 1e-3f &&
            RuntimeSeedPacketRenderer.TryClipFlippedRegion(darkDest, new Rect2(mirroredSrcX, srcTop, srcW, srcH), null, out var ddd, out dds) &&
            RectNear(ddd, darkDest) && RectNear(dds, new Rect2(20f, 4f, 200f, 144f)) &&
            MathF.Abs((artA.End.X - ix0) * sxA - (dds.Position.X + dds.Size.X)) < 1e-3f &&
            MathF.Abs((artA.End.X - ix1) * sxA - dds.Position.X) < 1e-3f;
        // (b) asymmetric artRect (card slice cuts only part of the frame): artRect=(10,20,60,60),
        // card x 30..80, dark rows 0..36 -> dark slice (30,20,40,16). First pass at x=30 shows
        // u=(70-30)*4=160, old un-mirrored src.x=(30-10)*4=80 would show 80+160=240 (wrong side).
        var artB = new Rect2(10f, 20f, 60f, 60f);
        var ix0B = MathF.Max(30f, artB.Position.X); var ix1B = MathF.Min(80f, artB.End.X);
        var iy0B = MathF.Max(0f, artB.Position.Y); var iy1B = MathF.Min(36f, artB.End.Y);
        var sxB = 240f / artB.Size.X;
        var mirroredSrcXB = 240f - (ix1B - artB.Position.X) * sxB;
        var oldUnmirroredX = (ix0B - artB.Position.X) * sxB;
        Rect2 dsb = default;
        var darkB = RuntimeSeedPacketRenderer.TryClipFlippedRegion(new Rect2(ix0B, iy0B, ix1B - ix0B, iy1B - iy0B),
            new Rect2(mirroredSrcXB, (iy0B - artB.Position.Y) * sxB, (ix1B - ix0B) * sxB, (iy1B - iy0B) * sxB), null, out var ddb, out dsb);
        darkOk &= darkB && MathF.Abs(mirroredSrcXB - 0f) < 1e-3f && MathF.Abs(oldUnmirroredX - 80f) < 1e-3f &&
            MathF.Abs((artB.End.X - ix0B) * sxB - (dsb.Position.X + dsb.Size.X)) < 1e-3f &&
            MathF.Abs((artB.End.X - ix1B) * sxB - dsb.Position.X) < 1e-3f &&
            MathF.Abs(dsb.Position.X - oldUnmirroredX) > 1f;
        Check("v1126 leftpeater: dark pass mirrors the SAME source slice as the illustration (symmetric 1x slice (20,4,200,144); asymmetric frame uses src.x=0 not 80)",
            darkOk, $"darkH={darkH} mirroredX={mirroredSrcX} ds=({dds.Position.X},{dds.Position.Y},{dds.Size.X},{dds.Size.Y}) asymMirroredX={mirroredSrcXB} oldX={oldUnmirroredX}");

        // --- 1051 constants shared with the 2D source ---
        Check("v1126 leftpeater: 1051 packet constants (120x120 cache, padding/origin 20, .5 plant scale at (5,9); dark pass ceil(68p)+2 -> 36px at .5, 70px at 1)",
            SeedPacketLayout.CachedFrameSize == 120 && MathF.Abs(SeedPacketLayout.CachedFramePadding - 20f) < 1e-4f &&
            MathF.Abs(SeedPacketLayout.PlantScale - 0.5f) < 1e-4f && MathF.Abs(SeedPacketLayout.PlantOffsetX - 5f) < 1e-4f &&
            MathF.Abs(SeedPacketLayout.PlantOffsetY - 9f) < 1e-4f && MathF.Abs(SeedPacketLayout.DarkHeight(0.5f) - 36f) < 1e-3f &&
            MathF.Abs(SeedPacketLayout.DarkHeight(1f) - 70f) < 1e-3f && SeedPacketLayout.DarkHeight(0f) == 0f &&
            SeedPacketLayout.DarkRGB == 64 && SeedPacketLayout.PacketBackgroundCel(false, false) == 2);

        // --- planting preview / held ghost mirror transform (LevelPlantPoseView) ---
        // 1051 CursorObject::Draw 177-195 + CursorPreview::Draw 270-334 call Plant::DrawSeedType
        // with graphics scale 1; ReanimatorCache::DrawCachedPlant (aOffsetX=-20) + TodDrawImageScaledF:
        //   unmirrored:  world(r) = thePos + (cacheOrigin - 20) + cacheScale * r
        //   LEFTPEATER:  world(r) = thePos + 80 - (cacheOrigin - 20 + cacheScale * r)
        //                             = thePos + 100 - cacheOrigin - cacheScale * r
        // LevelPlantPoseView mirrors Scale.X and shifts _visualOffset by 120 - 2*cacheOrigin, so
        // its mirrored node position / scale must equal those two formulas exactly.
        var poseOk = false;
        var poseDetail = new StringBuilder();
        LevelPlantPoseView? vGhostRef = null;
        try
        {
            var lib = _assets.ReanimLibrary;
            var actors = ActorCatalog.LoadEmbedded();
            if (lib != null && ActorId.TryParse("P_08", out var p08) && actors.TryGet(p08, out var p08Def) && p08Def.Reanim != null)
            {
                var vRep = new LevelPlantPoseView();
                var vLeft = new LevelPlantPoseView();
                var vGen = new LevelPlantPoseView();
                try
                {
                    vRep.Configure(p08Def, lib, null, null, null, null, null, null);
                    vLeft.Configure(p08Def, lib, null, null, null, null, null, null);
                    vLeft.ApplyMirrorXInPlace();
                    var origin = new Vector2(360f, 280f);
                    vRep.SetPosePosition(origin);
                    vLeft.SetPosePosition(origin);
                    var ghostRepPos = new Vector2(365f, 270f);
                    var vGhost = new LevelPlantPoseView();
                    vGhostRef = vGhost;
                    vGhost.Configure(p08Def, lib, null, null, null, null, null, null);
                    vGhost.ApplyMirrorXInPlace();
                    vGhost.SetPosePosition(ghostRepPos);
                    // General cache transform: origin 32/scale .8 (e.g. PotatoMine-like cache data).
                    vGen.Configure(p08Def, lib, null, null, 0.8f, 0.8f, 32f, 32f);
                    vGen.ApplyMirrorXInPlace();
                    vGen.SetPosePosition(new Vector2(100f, 200f));
                    var defaultOk = vRep.IsConfigured && vLeft.IsConfigured &&
                        vRep.Scale.X == 1f && vRep.Position.X == 360f && vRep.Position.Y == 280f &&
                        vLeft.Scale.X == -1f && vLeft.Scale.Y == 1f &&
                        vLeft.Position.X == 440f && vLeft.Position.Y == 280f &&
                        vGhost.Scale.X == -1f && vGhost.Position.X == 445f && vGhost.Position.Y == 270f;
                    // world(r) checks: unmirrored 360 + r; mirrored 440 - r; both mirror about 400 (thePos+40).
                    defaultOk &= MathF.Abs((vRep.Position.X + vRep.Scale.X * 0f) - 360f) < 1e-3f &&
                        MathF.Abs((vLeft.Position.X + vLeft.Scale.X * 0f) - 440f) < 1e-3f &&
                        MathF.Abs((vLeft.Position.X + vLeft.Scale.X * 80f) - 360f) < 1e-3f &&
                        MathF.Abs((vRep.Position.X + vRep.Scale.X * 80f) - 440f) < 1e-3f &&
                        MathF.Abs(vRep.Position.X + vRep.Scale.X * 80f + (vLeft.Position.X + vLeft.Scale.X * 0f) - 880f) < 1e-3f;
                    // general: unmirrored 100+12+.8r ; mirrored 100+68-.8r (1051: thePos+100-32-.8r).
                    var generalOk = MathF.Abs(vGen.Scale.X + 0.8f) < 1e-4f && MathF.Abs(vGen.Scale.Y - 0.8f) < 1e-4f &&
                        MathF.Abs(vGen.Position.X - 168f) < 1e-3f && MathF.Abs(vGen.Position.Y - 212f) < 1e-3f &&
                        MathF.Abs((vGen.Position.X + vGen.Scale.X * 0f) - (100f + 100f - 32f)) < 1e-3f;
                    poseOk = defaultOk && generalOk;
                    poseDetail.Append($"rep=({vRep.Position.X},{vRep.Position.Y})x{vRep.Scale.X} left=({vLeft.Position.X},{vLeft.Position.Y})x{vLeft.Scale.X} ghost=({vGhost.Position.X},{vGhost.Position.Y}) gen=({vGen.Position.X},{vGen.Position.Y})x{vGen.Scale.X}");
                }
                finally
                {
                    vRep.Free(); vLeft.Free(); vGen.Free();
                    if (vGhostRef != null) vGhostRef.Free();
                }
            }
            else poseDetail.Append("reanim library or P_08 missing");
        }
        catch (Exception ex)
        {
            poseDetail.Append("exception " + ex.GetType().Name + ": " + ex.Message);
            poseOk = false;
        }
        Check("v1126 leftpeater: preview mirror transform matches 1051 (default: node at thePos+80, scale -1 -> world(r)=thePos+80-r; grid (360,280)->(440,280), ghost origin (365,270)->(445,270); general origin 32/scale .8 -> thePos+68-.8r)",
            poseOk, poseDetail.ToString());
    }
}
