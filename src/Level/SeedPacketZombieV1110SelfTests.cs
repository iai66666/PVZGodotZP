using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.10 v1110-cards: I,Zombie zombie seed packet thumbnails. 1051
/// SeedPacket.cpp 433-491 zombie aScale/aOffset table, Plant::DrawSeedType 4187-4190
/// (zombie seeds call ReanimatorCache::DrawCachedZombie at the packet position), and
/// ReanimatorCache::MakeCachedZombieFrame (ReanimationLawn.cpp 246-318): ALWAYS a fixed
/// 200x210 image, reanim at (40,40) (Gargantuar y=60), parts outside are clipped by the
/// Graphics; DrawCachedZombie draws the whole rectangle scaled by g->mScale. The port's v1.1.3
/// &gt;1 overflow guard must never enlarge/shift a zombie frame (it did: ZOMBONI pads 44,0,0,0
/// -&gt; HD layout left 1.9 width 56.1 instead of 12 / 46; GARGANTUAR pads 6,2,0,12 -&gt;
/// (2.6,3.5,47.4,51.5) instead of (4,4,46,48.3)). These assertions pin the 15 identity rows, the
/// canonical frame rect at 1x and &gt;1x (1.2/1.8/2.0), the clipped ZOMBONI/GARGANTUAR caches and
/// the 1051 animation sample (anim_walk POLEVAULTER, anim_pogo POGO, timeline frame 0 for the
/// reanims without an anim_idle track: DANCING anim_moonwalk, ZOMBONI anim_drive, IMP anim_walk).</summary>
public partial class LevelScene
{
    private void RunSeedPacketZombieV1110SelfTests()
    {
        var renderer = _packetRenderer;
        var catalog = renderer.CardCatalog;
        var table = new (string Id, float Scale, float OffsetX, float OffsetY, string Body, string Anim, int StartFrame, float OriginY)[]
        {
            ("ZOMBIE", 0.35f, -3f, -7f, "Zombie", "anim_idle", 0, 40f),
            ("CONEHEAD_ZOMBIE", 0.35f, -3f, -7f, "Zombie", "anim_idle", 0, 40f),
            ("BUCKETHEAD_ZOMBIE", 0.35f, -3f, -7f, "Zombie", "anim_idle", 0, 40f),
            ("POLE_VAULTING_ZOMBIE", 0.35f, -8f, -12f, "Zombie_polevaulter", "anim_walk", 93, 40f),
            ("SCREEN_DOOR_ZOMBIE", 0.35f, -3f, -10f, "Zombie", "anim_idle", 0, 40f),
            ("FOOTBALL_ZOMBIE", 0.33f, -7f, -9f, "Zombie_football", "anim_idle", 0, 40f),
            ("DANCING_ZOMBIE", 0.35f, -3f, -7f, "Zombie_Jackson", "anim_moonwalk", 0, 40f),
            ("ZOMBONI", 0.23f, 12f, 3f, "Zombie_zamboni", "anim_drive", 0, 40f),
            ("BALLOON_ZOMBIE", 0.35f, -3f, -5f, "Zombie_balloon", "anim_idle", 0, 40f),
            ("DIGGER_ZOMBIE", 0.35f, -3f, -10f, "Zombie_digger", "anim_idle", 0, 40f),
            ("POGO_ZOMBIE", 0.35f, -3f, -10f, "Zombie_pogo", "anim_pogo", 155, 40f),
            ("BUNGEE_ZOMBIE", 0.3f, 1f, -1f, "Zombie_bungi", "anim_idle", 0, 40f),
            ("LADDER_ZOMBIE", 0.35f, -3f, -10f, "Zombie_ladder", "anim_idle", 0, 40f),
            ("GARGANTUAR", 0.23f, 4f, 3f, "Zombie_gargantuar", "anim_idle", 0, 60f),
            ("IMP", 0.4f, -12f, -17f, "Zombie_imp", "anim_walk", 0, 40f),
        };
        Check("v1110 zombie cards: 1051 IsZombieSeedType has 15 packet seeds (plus 2 Zombiquarium UI symbols)",
            table.Length == 15 && catalog.Count == 67);
        var identityOk = true;
        var identityDetail = new System.Text.StringBuilder();
        foreach (var row in table)
        {
            if (!catalog.TryGet(row.Id, out var id) || id.IsPlant || id.ArtKind != CardArtKind.Actor ||
                !id.ZombieCacheLayout || string.IsNullOrWhiteSpace(id.ActorId) ||
                id.ActorArtCacheWidth != 200 || id.ActorArtCacheHeight != 210 ||
                MathF.Abs(id.ActorArtCacheOriginX - 40f) > 1e-4f || MathF.Abs(id.ActorArtCacheOriginY - row.OriginY) > 1e-4f ||
                MathF.Abs(id.ArtScaleX - row.Scale) > 1e-4f || MathF.Abs(id.ArtScaleY - row.Scale) > 1e-4f ||
                MathF.Abs(id.ArtOffsetX - row.OffsetX) > 1e-4f || MathF.Abs(id.ArtOffsetY - row.OffsetY) > 1e-4f ||
                !string.Equals(id.ActorArtAnimation, row.Anim, StringComparison.Ordinal))
            {
                identityOk = false;
                identityDetail.Append(row.Id).Append(';');
            }
        }
        if (!identityOk) GD.Print($"V1110 zombie identity mismatch: {identityDetail}");
        Check("v1110 zombie cards: 15 rows match 1051 SeedPacket.cpp 433-491 aScale/aOffset + MakeCachedZombieFrame 200x210 origin(40,40) Garg(40,60)",
            identityOk);

        // --- v1.1.10: every zombie card is ALWAYS the canonical 200x210 cache, even at >1 ---
        var canonicalOk = true;
        var canonicalDetail = new System.Text.StringBuilder();
        var animOk = true;
        var animDetail = new System.Text.StringBuilder();
        var scaleOk = true;
        var scaleDetail = new System.Text.StringBuilder();
        var scales = new[] { 1f, 1.2f, 1.8f, 2f };
        var rest = new System.Collections.Generic.Dictionary<string, SeedPacketPlantArt>(StringComparer.Ordinal);
        foreach (var row in table)
        {
            if (!catalog.TryGet(row.Id, out var identity)) { canonicalOk = false; continue; }
            var hasCanonical = renderer.TryGetCardArt(identity, false, out var art);
            var hasGuard = renderer.TryGetCardArt(identity, true, out var guardArt);
            var hasGuardById = renderer.TryGetPlantArt(row.Id, true, out var guardById);
            if (!hasCanonical || !hasGuard || !hasGuardById || !art.HasPlant ||
                art.NativeWidth != 200 || art.NativeHeight != 210 ||
                art.CachePadLeft != 0 || art.CachePadTop != 0 || art.CachePadRight != 0 || art.CachePadBottom != 0 ||
                guardArt.NativeWidth != 200 || guardArt.NativeHeight != 210 ||
                guardArt.CachePadLeft != 0 || guardArt.CachePadTop != 0 || guardArt.CachePadRight != 0 || guardArt.CachePadBottom != 0 ||
                guardById.CachePadLeft != 0 || guardById.CachePadTop != 0 || guardById.CachePadRight != 0 || guardById.CachePadBottom != 0 ||
                !string.Equals(guardArt.SourceKey, art.SourceKey, StringComparison.Ordinal) ||
                art.HighResolutionFrame == null || art.HighResolutionFrame.GetWidth() != 400 || art.HighResolutionFrame.GetHeight() != 420)
            {
                canonicalOk = false;
                canonicalDetail.Append(row.Id).Append(':').Append(art.NativeWidth).Append('x').Append(art.NativeHeight)
                    .Append("/pads=").Append(art.CachePadLeft).Append(',').Append(art.CachePadTop).Append(',')
                    .Append(art.CachePadRight).Append(',').Append(art.CachePadBottom).Append(';');
            }
            rest[row.Id] = art;
            if (!string.Equals(art.BodyDefinition, row.Body, StringComparison.Ordinal) ||
                !string.Equals(art.BodyAnimation, row.Anim, StringComparison.Ordinal) ||
                art.BodyStartFrame != row.StartFrame || MathF.Abs(art.BodyFramePosition) > 1e-4f ||
                !string.IsNullOrEmpty(art.HeadDefinition))
            {
                animOk = false;
                animDetail.Append(row.Id).Append(':').Append(art.BodyDefinition).Append('/').Append(art.BodyAnimation)
                    .Append('@').Append(art.BodyStartFrame).Append(';');
            }
            // 1x layout and the scaled on-screen rect for 1.2/1.8/2.0 (1280/1920/1600-class windows).
            var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, art);
            var layoutOk = MathF.Abs(layout.Left - row.OffsetX) < 1e-4f &&
                MathF.Abs(layout.Top - (row.OffsetY + 1f)) < 1e-4f &&
                MathF.Abs(layout.Width - 200f * row.Scale) < 1e-3f &&
                MathF.Abs(layout.Height - 210f * row.Scale) < 1e-3f &&
                !layout.Fitted && MathF.Abs(layout.FitScale - 1f) < 1e-4f && layout.UseNativeFrame;
            var guardLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(identity, guardArt);
            layoutOk &= guardLayout == layout;
            if (!layoutOk)
            {
                scaleOk = false;
                scaleDetail.Append(row.Id).Append(":base=").Append(layout.Left).Append(',').Append(layout.Top)
                    .Append(',').Append(layout.Width).Append(',').Append(layout.Height).Append(';');
            }
            foreach (var s in scales)
            {
                var x = 10f + row.OffsetX * s;
                var y = 8f + (row.OffsetY + 1f) * s;
                var w = 200f * row.Scale * s;
                var h = 210f * row.Scale * s;
                var gotX = 10f + layout.Left * s;
                var gotY = 8f + layout.Top * s;
                var gotW = layout.Width * s;
                var gotH = layout.Height * s;
                if (MathF.Abs(gotX - x) > 1e-3f || MathF.Abs(gotY - y) > 1e-3f ||
                    MathF.Abs(gotW - w) > 1e-3f || MathF.Abs(gotH - h) > 1e-3f)
                {
                    scaleOk = false;
                    scaleDetail.Append(row.Id).Append('@').Append(s).Append(":(").Append(gotX).Append(',').Append(gotY)
                        .Append(',').Append(gotW).Append(',').Append(gotH).Append(")!=(").Append(x).Append(',').Append(y)
                        .Append(',').Append(w).Append(',').Append(h).Append(");");
                }
                if (s >= 1.2f && !(MathF.Abs(gotW - 200f * row.Scale * s) < 1e-3f)) scaleOk = false;
            }
        }
        if (!canonicalOk) GD.Print($"V1110 zombie canonical mismatch: {canonicalDetail}");
        Check("v1110 zombie cards: guard request (TryGetCardArt/TryGetPlantArt overflowGuard=true) still returns canonical 200x210 / pads 0 / HD 400x420", canonicalOk);
        if (!animOk) GD.Print($"V1110 zombie pose mismatch: {animDetail}");
        Check("v1110 zombie cards: 1051 MakeCachedZombieFrame pose per type (Zombie anim_idle; POLE anim_walk@93; POGO anim_pogo@155; DANCING anim_moonwalk@0; ZOMBONI anim_drive@0; IMP anim_walk@0; others anim_idle@0; no head)", animOk);
        if (!scaleOk) GD.Print($"V1110 zombie frame mismatch: {scaleDetail}");
        Check("v1110 zombie cards: frame rect = (x+offsetX*s, y+(offsetY+1)*s, 200*scale*s, 210*scale*s) for s=1/1.2/1.8/2 — no guard pad leak, no x offset, no squeeze",
            scaleOk);

        // --- clipped overflow: 1051 clips at the fixed 200x210 image boundary ---
        if (rest.TryGetValue("ZOMBONI", out var zom) && catalog.TryGet("ZOMBONI", out var zomId))
        {
            var zl = RuntimeSeedPacketRenderer.ResolveActorArtLayout(zomId, zom);
            Check("v1110 ZOMBONI: canonical layout (12,4,46,48.3); 44px-left overflow clipped in the 200x210 frame (not HD guard 1.9/4/56.1/48.3)",
                MathF.Abs(zl.Left - 12f) < 1e-4f && MathF.Abs(zl.Top - 4f) < 1e-4f &&
                MathF.Abs(zl.Width - 46f) < 1e-3f && MathF.Abs(zl.Height - 48.3f) < 1e-3f &&
                zom.CachePadLeft == 0 && zom.NativeWidth == 200 && zom.NativeHeight == 210 &&
                zom.ContentLeft == 0 && zom.ContentRight <= 200 && zom.ContentTop >= 0 && zom.ContentBottom <= 210);
        }
        if (rest.TryGetValue("GARGANTUAR", out var garg) && catalog.TryGet("GARGANTUAR", out var gargId))
        {
            var gl = RuntimeSeedPacketRenderer.ResolveActorArtLayout(gargId, garg);
            Check("v1110 GARGANTUAR: canonical layout (4,4,46,48.3), origin y 60; (6,2,0,12) overflow clipped in 200x210 (not HD guard 2.6/3.5/47.4/51.5)",
                MathF.Abs(gl.Left - 4f) < 1e-4f && MathF.Abs(gl.Top - 4f) < 1e-4f &&
                MathF.Abs(gl.Width - 46f) < 1e-3f && MathF.Abs(gl.Height - 48.3f) < 1e-3f &&
                gargId.ActorArtCacheOriginY == 60f && garg.CachePadLeft == 0 &&
                garg.NativeWidth == 200 && garg.NativeHeight == 210 &&
                // canonical opaque content [6,0,184,205]: the top edge is clipped at y=0; the (6,2,0,12)
                // guard margin was quad bounds, not visible pixels (the guard must not enlarge the frame).
                garg.ContentTop == 0 && garg.ContentLeft >= 0 && garg.ContentRight <= 200 &&
                garg.ContentBottom <= 210 && garg.ContentRight > garg.ContentLeft && garg.ContentBottom > garg.ContentTop);
        }
        else
        {
            Check("v1110 ZOMBONI/GARGANTUAR canonical rows present", false);
        }
    }
}
