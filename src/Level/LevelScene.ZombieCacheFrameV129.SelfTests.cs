using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.2.9 v1129-zombie-frame-api (r95): public cached-zombie-frame API on
/// RuntimeSeedPacketRenderer for the Plantern ScaryPot reveal (1051 GridItem::DrawScaryPot
/// 298-380 -> ReanimatorCache::DrawCachedZombie 407-414 -> MakeCachedZombieFrame 246-318:
/// fixed 200x210 cache, reanim origin (40,40) (GARGANTUAR (40,60)), clip rule anim_idle /
/// POGO anim_pogo / POLE_VAULTER anim_walk, timeline frame 0 when the clip is missing, and
/// DrawCachedZombie draws the whole 200x210 image at (posX,posY) scaled by g scale with no
/// packet frame/price/tint/clip). Assertions: the 8 ScaryPot allowed zombies (ZOMBIE->Z_01,
/// BUCKETHEAD_ZOMBIE->Z_03, JACK_IN_THE_BOX_ZOMBIE->Z_16, DANCING_ZOMBIE->Z_09,
/// FOOTBALL_ZOMBIE->Z_08, POLE_VAULTING_ZOMBIE->Z_05, POGO_ZOMBIE->Z_19,
/// GARGANTUAR->Z_24) resolve by BOTH content id and actor id to a non-empty fixed
/// 200x210 frame (HD 400x420) with the v1.1.3 plant guard never applied; the 7 with an
/// IZ zombie seed-card identity return the exact same _art entry / SourceKey / texture
/// objects as TryGetCardArt (pixel-identical to the IZ bank thumbnail); JACK has NO
/// cards.json identity and is rasterised from Zombie_jackbox anim_idle (start 13) at
/// origin (40,40) under the on-demand cache key zombie-cache:Z_16; content id / actor id
/// share that cache entry and repeated calls do not re-rasterise; InvalidateCache
/// rebuilds deterministically identical pixels; unknown/empty/plant keys and invalid
/// draw arguments return false with an error and never throw.</summary>
public partial class LevelScene
{
    private void RunZombieCacheFrameV129SelfTests()
    {
        var renderer = _packetRenderer;
        var catalog = renderer.CardCatalog;
        void Expect(string name, bool ok, string detail = "")
        {
            Check(ok ? "v1129 zombie frame: " + name : "v1129 zombie frame: " + name + " | " + detail, ok);
        }
        var data = GameDataLoader.LoadEmbedded();
        var potZombies = new (string ContentId, string ActorId, bool HasCard, string Animation)[]
        {
            ("ZOMBIE", "Z_01", true, "anim_idle"),
            ("BUCKETHEAD_ZOMBIE", "Z_03", true, "anim_idle"),
            ("JACK_IN_THE_BOX_ZOMBIE", "Z_16", false, "anim_idle"),
            ("DANCING_ZOMBIE", "Z_09", true, "anim_moonwalk"),
            ("FOOTBALL_ZOMBIE", "Z_08", true, "anim_idle"),
            ("POLE_VAULTING_ZOMBIE", "Z_05", true, "anim_walk"),
            ("POGO_ZOMBIE", "Z_19", true, "anim_pogo"),
            ("GARGANTUAR", "Z_24", true, "anim_idle"),
        };

        // --- 1. zombies.json mapping + both keys resolve to 200x210 / HD 400x420 frames ---
        var mapOk = true;
        var resolveOk = true;
        var resolveDetail = new StringBuilder();
        foreach (var row in potZombies)
        {
            var def = data.Zombies.FirstOrDefault(z => string.Equals(z.Id, row.ContentId, StringComparison.Ordinal));
            if (def == null || def.ActorId != row.ActorId) mapOk = false;
            SeedPacketPlantArt byContent = null!;
            SeedPacketPlantArt byActor = null!;
            var okContent = renderer.TryGetZombieCacheFrame(row.ContentId, out byContent, out var errC);
            var okActor = renderer.TryGetZombieCacheFrame(row.ActorId, out byActor, out var errA);
            var shapeOk = okContent && okActor && errC.Length == 0 && errA.Length == 0 &&
                byContent.HasPlant && byActor.HasPlant &&
                byContent.NativeWidth == 200 && byContent.NativeHeight == 210 &&
                byActor.NativeWidth == 200 && byActor.NativeHeight == 210 &&
                byContent.NativeFrame != null && byContent.NativeFrame.GetWidth() == 200 && byContent.NativeFrame.GetHeight() == 210 &&
                byActor.NativeFrame != null && byActor.NativeFrame.GetWidth() == 200 && byActor.NativeFrame.GetHeight() == 210 &&
                byContent.HighResolutionFrame != null && byContent.HighResolutionFrame.GetWidth() == 400 && byContent.HighResolutionFrame.GetHeight() == 420 &&
                byContent.CachePadLeft == 0 && byContent.CachePadTop == 0 && byContent.CachePadRight == 0 && byContent.CachePadBottom == 0 &&
                byContent.BodyAnimation == row.Animation &&
                string.Equals(byContent.SourceKey, byActor.SourceKey, StringComparison.Ordinal) &&
                ReferenceEquals(byContent.NativeFrame, byActor.NativeFrame) &&
                ReferenceEquals(byContent.HighResolutionFrame, byActor.HighResolutionFrame);
            if (!shapeOk)
            {
                resolveOk = false;
                resolveDetail.Append(row.ContentId).Append('[').Append(errC).Append("] ").Append(row.ActorId)
                    .Append('[').Append(errA).Append("] ").Append(byContent.NativeWidth).Append('x').Append(byContent.NativeHeight)
                    .Append(" anim=").Append(byContent.BodyAnimation).Append(';');
            }
        }
        Expect("8 ScaryPot zombies map to zombies.json actor ids (ZOMBIE/Z_01, BUCKETHEAD_ZOMBIE/Z_03, JACK_IN_THE_BOX_ZOMBIE/Z_16, DANCING_ZOMBIE/Z_09, FOOTBALL_ZOMBIE/Z_08, POLE_VAULTING_ZOMBIE/Z_05, POGO_ZOMBIE/Z_19, GARGANTUAR/Z_24)", mapOk);
        Expect("8 pot zombies resolve by BOTH content id and actor id: fixed 200x210 native + 400x420 HD, pads 0 (no plant guard), same cache entry/texture, expected pose (anim_moonwalk/anim_walk/anim_pogo/anim_idle)", resolveOk, resolveDetail.ToString());

        // --- 2. the 7 card-backed zombies are the exact IZ card thumbnail art ---
        var cardOk = true;
        var cardDetail = new StringBuilder();
        foreach (var row in potZombies)
        {
            if (!row.HasCard)
            {
                if (catalog.TryGet(row.ContentId, out _)) { cardOk = false; cardDetail.Append(row.ContentId).Append(" unexpectedly has a card identity;"); }
                continue;
            }
            SeedPacketPlantArt cardArt = null!, apiArt = null!;
            if (!catalog.TryGet(row.ContentId, out var cardIdentity) || !cardIdentity.ZombieCacheLayout ||
                !renderer.TryGetCardArt(cardIdentity, false, out cardArt) || !cardArt.HasPlant ||
                !renderer.TryGetZombieCacheFrame(row.ContentId, out apiArt, out _) ||
                !string.Equals(cardArt.SourceKey, apiArt.SourceKey, StringComparison.Ordinal) ||
                !ReferenceEquals(cardArt.NativeFrame, apiArt.NativeFrame) ||
                !ReferenceEquals(cardArt.HighResolutionFrame, apiArt.HighResolutionFrame) ||
                cardArt.BodyAnimation != apiArt.BodyAnimation || cardArt.BodyStartFrame != apiArt.BodyStartFrame)
            {
                cardOk = false;
                cardDetail.Append(row.ContentId).Append("(key ").Append(cardArt.SourceKey).Append(" vs ").Append(apiArt.SourceKey)
                    .Append(" sameNative=").Append(ReferenceEquals(cardArt.NativeFrame, apiArt.NativeFrame))
                    .Append(" sameHd=").Append(ReferenceEquals(cardArt.HighResolutionFrame, apiArt.HighResolutionFrame)).Append(");");
            }
        }
        Expect("7 card-backed pot zombies (ZOMBIE, BUCKETHEAD_ZOMBIE, DANCING_ZOMBIE, FOOTBALL_ZOMBIE, POLE_VAULTING_ZOMBIE, POGO_ZOMBIE, GARGANTUAR) = exact same _art entry/SourceKey/200x210 NativeFrame/400x420 HD texture as TryGetCardArt (IZ card thumbnail); JACK has no card identity", cardOk, cardDetail.ToString());

        // --- 3. JACK_IN_THE_BOX_ZOMBIE: non-card on-demand rasterisation ---
        var jackOk = renderer.TryGetZombieCacheFrame("JACK_IN_THE_BOX_ZOMBIE", out var jackArt, out var jackErr);
        var jackDetail = new StringBuilder();
        var jackPixels = 0;
        var jackContentW = 0;
        var jackContentH = 0;
        var jackDistinct = false;
        if (jackOk)
        {
            var img = jackArt.NativeFrame?.GetImage();
            if (img != null)
            {
                if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
                for (var y = 0; y < img.GetHeight(); y++)
                for (var x = 0; x < img.GetWidth(); x++)
                    if (img.GetPixel(x, y).A >= 0.5f) jackPixels++;
            }
            jackContentW = jackArt.ContentRight - jackArt.ContentLeft;
            jackContentH = jackArt.ContentBottom - jackArt.ContentTop;
            if (renderer.TryGetZombieCacheFrame("ZOMBIE", out var zombieArt, out _))
            {
                var a = jackArt.NativeFrame?.GetImage();
                var b = zombieArt.NativeFrame?.GetImage();
                if (a != null && b != null && a.GetWidth() == b.GetWidth() && a.GetHeight() == b.GetHeight())
                {
                    if (a.GetFormat() != Image.Format.Rgba8) a.Convert(Image.Format.Rgba8);
                    if (b.GetFormat() != Image.Format.Rgba8) b.Convert(Image.Format.Rgba8);
                    var da = a.GetData();
                    var db = b.GetData();
                    if (da.Length == db.Length)
                        for (var i = 0; i < da.Length; i++)
                            if (da[i] != db[i]) { jackDistinct = true; break; }
                }
            }
            jackOk = jackErr.Length == 0 && jackArt.HasPlant && jackArt.NativeWidth == 200 && jackArt.NativeHeight == 210 &&
                jackArt.NativeFrame != null && jackArt.NativeFrame.GetWidth() == 200 && jackArt.NativeFrame.GetHeight() == 210 &&
                jackArt.HighResolutionFrame != null && jackArt.HighResolutionFrame.GetWidth() == 400 && jackArt.HighResolutionFrame.GetHeight() == 420 &&
                jackArt.CachePadLeft == 0 && jackArt.CachePadTop == 0 && jackArt.CachePadRight == 0 && jackArt.CachePadBottom == 0 &&
                jackArt.BodyDefinition == "Zombie_jackbox" && jackArt.BodyAnimation == "anim_idle" && jackArt.BodyStartFrame == 13 &&
                MathF.Abs(jackArt.BodyFramePosition) < 1e-4f && string.IsNullOrEmpty(jackArt.HeadDefinition) &&
                jackArt.SourceKey.Contains("zombie-cache:Z_16", StringComparison.Ordinal) &&
                jackArt.HasContentBounds && jackContentW >= 60 && jackContentH >= 60 &&
                jackPixels >= 1500 && jackDistinct;
            jackDetail.Append("err=").Append(jackErr).Append(" body=").Append(jackArt.BodyDefinition).Append('/').Append(jackArt.BodyAnimation)
                .Append('@').Append(jackArt.BodyStartFrame).Append(" content=").Append(jackContentW).Append('x').Append(jackContentH)
                .Append(" opaque=").Append(jackPixels).Append(" distinctFromZombie=").Append(jackDistinct).Append(" key=").Append(jackArt.SourceKey);
        }
        else jackDetail.Append("resolve failed: ").Append(jackErr);
        Expect("JACK_IN_THE_BOX_ZOMBIE (Z_16, no cards.json identity) rasterised on demand: Zombie_jackbox anim_idle@13, fixed 200x210 + HD 400x420, origin (40,40), cache key zombie-cache:Z_16, opaque real-zombie pixels >= 1500, content >= 60x60, not the ZOMBIE frame", jackOk, jackDetail.ToString());

        // --- 4. cache reuse (content id == actor id == one entry; no rerasterisation), InvalidateCache rebuild determinism ---
        var cacheOk = false;
        var cacheDetail = new StringBuilder();
        if (jackOk)
        {
            var sourceKeyBefore = jackArt.SourceKey;
            var before = renderer.RasterizedCount;
            var ok1 = renderer.TryGetZombieCacheFrame("JACK_IN_THE_BOX_ZOMBIE", out var againContent, out _);
            var ok2 = renderer.TryGetZombieCacheFrame("Z_16", out var againActor, out _);
            var ok3 = renderer.TryGetZombieCacheFrame("z_16", out var againLower, out _);
            var noReraster = renderer.RasterizedCount == before;
            var sameEntry = ok1 && ok2 && ok3 && ReferenceEquals(jackArt, againContent) && ReferenceEquals(jackArt, againActor) &&
                ReferenceEquals(jackArt, againLower) && !ReferenceEquals(jackArt.NativeFrame, null);
            var imgBefore = jackArt.NativeFrame!.GetImage();
            byte[] bytesBefore = null!;
            if (imgBefore != null)
            {
                if (imgBefore.GetFormat() != Image.Format.Rgba8) imgBefore.Convert(Image.Format.Rgba8);
                bytesBefore = imgBefore.GetData();
            }
            renderer.InvalidateCache();
            var rasterAfterInvalidate = renderer.RasterizedCount;
            var okAfter = renderer.TryGetZombieCacheFrame("Z_16", out var rebuilt, out var errRebuilt);
            var rebuiltAgain = renderer.RasterizedCount == rasterAfterInvalidate + 1 && !ReferenceEquals(rebuilt, jackArt);
            byte[] bytesAfter = null!;
            var imgAfter = okAfter ? rebuilt.NativeFrame?.GetImage() : null;
            if (imgAfter != null)
            {
                if (imgAfter.GetFormat() != Image.Format.Rgba8) imgAfter.Convert(Image.Format.Rgba8);
                bytesAfter = imgAfter.GetData();
            }
            var bytesEqual = bytesBefore != null && bytesAfter != null && bytesBefore.Length == bytesAfter.Length;
            if (bytesEqual)
                for (var i = 0; i < bytesBefore.Length; i++)
                    if (bytesBefore[i] != bytesAfter[i]) { bytesEqual = false; break; }
            // After invalidation the card-backed zombies must again hand out the exact card art object.
            var postCardOk = catalog.TryGet("ZOMBIE", out var zIdentity) && renderer.TryGetCardArt(zIdentity, false, out var zCardArt) &&
                renderer.TryGetZombieCacheFrame("Z_01", out var zApiArt, out _) && ReferenceEquals(zCardArt.NativeFrame, zApiArt.NativeFrame) &&
                zCardArt.SourceKey == zApiArt.SourceKey;
            cacheOk = ok1 && ok2 && ok3 && okAfter && errRebuilt.Length == 0 && noReraster && sameEntry && rebuiltAgain &&
                bytesEqual && rebuilt.NativeWidth == 200 && rebuilt.NativeHeight == 210 && rebuilt.SourceKey == sourceKeyBefore && postCardOk;
            cacheDetail.Append("sameEntry=").Append(sameEntry).Append(" noReraster=").Append(noReraster)
                .Append(" rebuilt=").Append(rebuiltAgain).Append(" bytesEqual=").Append(bytesEqual)
                .Append(" postCardSame=").Append(postCardOk).Append(" raster=").Append(rasterAfterInvalidate).Append("->").Append(renderer.RasterizedCount);
        }
        Expect("JACK cache: content id / actor id (case-insensitive) share one _art entry + texture, repeats are cache hits; InvalidateCache rebuilds exactly (+1 raster) with byte-identical RGBA; card path stays the same object after rebuild", cacheOk, cacheDetail.ToString());

        // --- 5. frame texture overload contract ---
        var overloadOk = renderer.TryGetZombieCacheFrame("FOOTBALL_ZOMBIE", out var nativeFrame, out var nw, out var nh) &&
            nativeFrame != null && nativeFrame.GetWidth() == 200 && nativeFrame.GetHeight() == 210 && nw == 200 && nh == 210 &&
            renderer.TryGetZombieCacheFrame("FOOTBALL_ZOMBIE", true, out var hdFrame, out var hw, out var hh) &&
            hdFrame != null && hdFrame.GetWidth() == 400 && hdFrame.GetHeight() == 420 && hw == 200 && hh == 210 &&
            renderer.TryGetZombieCacheFrame("Z_08", out var actorNative, out var aw, out var ah) &&
            ReferenceEquals(nativeFrame, actorNative) && aw == 200 && ah == 210;
        Expect("TryGetZombieCacheFrame(key, out Texture2D frame, out w, out h): native 200x210; highResolution=true -> 400x420 raster with logical 200x210; actor id Z_08 returns the same frame object", overloadOk);

        // --- 6. unknown / plant / empty keys and draw-argument failures: false + error, no throw ---
        var failOk = true;
        var failDetail = new StringBuilder();
        foreach (var badKey in new[] { "", "   ", "NOT_A_ZOMBIE", "REPEATER", "LEFTPEATER", "P_08", "LILY_PAD", "Z_99", "zombie-cache:none" })
        {
            var ok = renderer.TryGetZombieCacheFrame(badKey, out var badArt, out var badErr);
            var ok2 = renderer.TryGetZombieCacheFrame(badKey, out Texture2D? badFrame, out var bw, out var bh);
            var ok3 = renderer.TryDrawZombieCacheFrame(null!, badKey, Vector2.Zero, 1f, out var badErr3);
            if (ok || ok2 || ok3 || badErr.Length == 0 || badArt.HasPlant || badFrame != null || bw != 0 || bh != 0 || badErr3.Length == 0)
            {
                failOk = false;
                failDetail.Append('[').Append(badKey).Append("] ok=").Append(ok).Append('/').Append(ok2).Append('/').Append(ok3)
                    .Append(" err=").Append(badErr).Append(';');
            }
        }
        Check("v1129 zombie frame: unknown/empty/plant keys (REPEATER, LEFTPEATER, P_08, LILY_PAD, Z_99, zombie-cache:none) return false + non-empty error + no art/frame/dims, never throw", failOk, failDetail.ToString());
        var d1 = renderer.TryDrawZombieCacheFrame(null!, "JACK_IN_THE_BOX_ZOMBIE", Vector2.Zero, 0.4f, out var e1);
        var d2 = renderer.DrawZombieCacheFrame(null!, "JACK_IN_THE_BOX_ZOMBIE", Vector2.Zero, 0.4f, out var e2);
        var drawArgOk = !d1 && e1.Length > 0 && !d2 && e2.Length > 0;
        // Non-null canvas + rejected arguments must fail before any draw call.
        var dummy = new Node2D();
        try
        {
            drawArgOk &= !renderer.TryDrawZombieCacheFrame(dummy, "JACK_IN_THE_BOX_ZOMBIE", Vector2.Zero, 0f, out var e3) && e3.Length > 0 &&
                !renderer.TryDrawZombieCacheFrame(dummy, "JACK_IN_THE_BOX_ZOMBIE", Vector2.Zero, -0.4f, out var e4) && e4.Length > 0 &&
                !renderer.TryDrawZombieCacheFrame(dummy, "JACK_IN_THE_BOX_ZOMBIE", Vector2.Zero, float.NaN, out var e5) && e5.Length > 0 &&
                !renderer.TryDrawZombieCacheFrame(dummy, "NOT_A_ZOMBIE", Vector2.Zero, 0.4f, out var e6) && e6.Length > 0 &&
                !renderer.DrawZombieCacheFrame(dummy, "REPEATER", Vector2.Zero, 0.4f, out var e7) && e7.Length > 0;
        }
        finally
        {
            dummy.Free();
        }
        Check("v1129 zombie frame: TryDrawZombieCacheFrame/DrawZombieCacheFrame reject null canvas, scale<=0/NaN and unknown/plant keys with false + error before drawing", drawArgOk);

        // Z_12 is SNORKEL_ZOMBIE, never JACK: if the generic non-card path rasterises it, it must be
        // a different cache entry/texture (guards against any accidental Z_12->Z_16 alias).
        var snorkelOk = renderer.TryGetZombieCacheFrame("Z_12", out var snorkelArt, out var snorkelErr);
        var distinctOk = !snorkelOk || (snorkelArt.NativeWidth == 200 && snorkelArt.NativeHeight == 210 &&
            snorkelArt.SourceKey.Contains("zombie-cache:Z_12", StringComparison.Ordinal) &&
            !snorkelArt.SourceKey.Contains("Z_16", StringComparison.Ordinal) &&
            (jackArt.NativeFrame == null || !ReferenceEquals(snorkelArt.NativeFrame, jackArt.NativeFrame)));
        Check("v1129 zombie frame: Z_12 is SNORKEL (not JACK/Z_16): resolves only as zombie-cache:Z_12 (200x210) or fails cleanly, never aliases the Z_16 JACK frame", distinctOk, "snorkelOk=" + snorkelOk + " err=" + snorkelErr + (snorkelOk ? " key=" + snorkelArt.SourceKey : ""));
    }
}
