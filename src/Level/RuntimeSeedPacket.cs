using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// Immutable result of rasterizing one plant's first idle frame into the original
/// ReanimatorCache geometry: a 120x120 RGBA buffer with the reanim origin at (20,20),
/// plus its 60x60 half-size copy used by the 1x seed bank packet.
/// </summary>
public sealed class SeedPacketPlantArt
{
    public string SeedId { get; init; } = string.Empty;
    public string SourceKey { get; init; } = string.Empty;
    public string SourceDigest { get; init; } = string.Empty;
    public string BodyDefinition { get; init; } = string.Empty;
    public string BodyAnimation { get; init; } = string.Empty;
    public int BodyStartFrame { get; init; }
    public float BodyAnimTime { get; init; }
    public float BodyFramePosition { get; init; }
    public string HeadDefinition { get; init; } = string.Empty;
    public string HeadAnimation { get; init; } = string.Empty;
    public int HeadStartFrame { get; init; } = -1;
    public int PartCount { get; init; }
    public IReadOnlyList<string> ImageSymbols { get; init; } = Array.Empty<string>();
    public Texture2D? NativeFrame { get; init; }
    public Texture2D? HalfFrame { get; init; }
    public bool HasPlant => NativeFrame != null && HalfFrame != null;
}

/// <summary>
/// r21 runtime SeedPacket compositor. No baked per-plant card texture is read: every
/// packet is assembled exactly like the original <c>DrawSeedPacket</c>
/// (SeedPacket.cpp L214-607, 1.0.0.1051):
///   1. original packet cel (seeds.png cel 2, 50x70 — it already carries the sun badge)
///   2. the plant's own reanim idle first frame from ReanimatorCache-equivalent cache:
///      body anim_idle first frame + head anim_head_idle first frame attached through
///      anim_stem; 120x120 buffer, origin (20,20), drawn at scale 0.5 at card (5,9)
///      → screen rect (cardX-5, cardY-1, 60, 60)
///   3. darkening pass: round(68 * percentDark) + 2 px of background + plant redrawn
///      with RGB(64,64,64), clipped to the packet; the price is never darkened.
///      Before that clip the original colorizes the whole base packet + plant to
///      RGB(128,128,128) whenever percentDark > 0 and grayness is 255 (affordable
///      cooldown/selected); an unaffordable grayness of 128 is already that base gray.
///   4. Pico129 cost, black, drawn last: x = cardX + 32 - StringWidth(cost),
///      baseline = cardY + (native ascent 10 + 54) × scale (64 px card-local)
/// Grayness 128 (unaffordable) multiplies background and plant by 128/255; the original
/// GOTY 1.0.0.1051 screenshot keeps the price pure black, so the price is drawn untinted.
/// The cost is read from GameData.PlantDef.Cost on every Draw call.
/// </summary>
public sealed class RuntimeSeedPacketRenderer
{
    public const string SeedsTextureName = "seeds.png";
    public const string LargerTextureName = "SeedPacket_Larger.png";
    public const int NativeFrameSize = SeedPacketLayout.CachedFrameSize;
    public const int HalfFrameSize = SeedPacketLayout.CachedFrameSize / 2;

    private readonly LevelAssets _assets;
    private readonly GameData _data;
    private readonly Dictionary<string, SeedPacketPlantArt> _art = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _failKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ulong, Image> _sourceImages = new();
    private readonly HashSet<string> _warned = new(StringComparer.Ordinal);
    private ActorCatalog? _catalog;

    public RuntimeSeedPacketRenderer(LevelAssets assets, GameData data)
    {
        _assets = assets ?? throw new ArgumentNullException(nameof(assets));
        _data = data ?? throw new ArgumentNullException(nameof(data));
    }

    /// <summary>Number of times a plant first-frame cache was (re)rasterized.</summary>
    public int RasterizedCount { get; private set; }
    /// <summary>Last plant art requests resolved via TryGetPlantArt (cache hit/miss diagnostics).</summary>
    public int ArtRequests { get; private set; }
    public int ArtCacheHits { get; private set; }
    public int ArtCacheMisses { get; private set; }
    public string LastRebuildReason { get; private set; } = string.Empty;
    public IReadOnlyDictionary<string, SeedPacketPlantArt> CachedArt => _art;

    /// <summary>Costs are read live from plants.json data (GameData.PlantDef.Cost).</summary>
    public int? FindCost(string seedId)
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return null;
        var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, seedId, StringComparison.Ordinal));
        return plant?.Cost;
    }

    public bool IsReady(string seedId) => TryGetPlantArt(seedId, out var art) && art.HasPlant;

    /// <summary>Drop cached frames (tests can also rely on the automatic source-key check).</summary>
    public void InvalidateCache()
    {
        _art.Clear();
        _failKeys.Clear();
    }

    /// <summary>
    /// Resolve (and, if its source key changed, rebuild) the plant's cached first frame.
    /// The key contains the actor/definition identity, animation start frames, and every
    /// drawn part's texture object id, cel, alpha and transform. Re-pointing a reanim
    /// symbol at another texture (ReanimDefinition.OverrideTexture) or reloading the
    /// library therefore changes the key on the next Draw and refreshes the card.
    /// </summary>
    public bool TryGetPlantArt(string seedId, out SeedPacketPlantArt art)
    {
        ArtRequests++;
        if (!TryResolveParts(seedId, out var resolved))
        {
            art = new SeedPacketPlantArt { SeedId = seedId };
            return false;
        }

        if (_art.TryGetValue(seedId, out var cached) &&
            string.Equals(cached.SourceKey, resolved.Key, StringComparison.Ordinal))
        {
            ArtCacheHits++;
            art = cached;
            return cached.HasPlant;
        }

        var hadPrevious = _art.TryGetValue(seedId, out var previous);
        if (_failKeys.TryGetValue(seedId, out var failedKey) && failedKey == resolved.Key)
        {
            art = previous ?? new SeedPacketPlantArt { SeedId = seedId };
            return false;
        }

        ArtCacheMisses++;
        try
        {
            var pixels = Rasterize(resolved.Parts, NativeFrameSize, out var width, out var height);
            var native = CreateTexture(pixels, width, height);
            var halfPixels = DownsampleHalf(pixels, width, height);
            var half = CreateTexture(halfPixels, width / 2, height / 2);
            var built = new SeedPacketPlantArt
            {
                SeedId = seedId,
                SourceKey = resolved.Key,
                SourceDigest = Digest(resolved.Key),
                BodyDefinition = resolved.BodyDef?.Name ?? string.Empty,
                BodyAnimation = resolved.BodyAnim?.Name ?? string.Empty,
                BodyStartFrame = resolved.BodyAnim?.StartFrame ?? 0,
                BodyAnimTime = resolved.BodyAnimTime,
                BodyFramePosition = resolved.BodyFramePosition,
                HeadDefinition = resolved.HeadDef?.Name ?? string.Empty,
                HeadAnimation = resolved.HeadAnim?.Name ?? string.Empty,
                HeadStartFrame = resolved.HeadAnim?.StartFrame ?? -1,
                PartCount = resolved.Parts.Count,
                ImageSymbols = resolved.Parts.Select(p => p.Symbol).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                NativeFrame = native,
                HalfFrame = half,
            };
            _art[seedId] = built;
            _failKeys.Remove(seedId);
            RasterizedCount++;
            LastRebuildReason = hadPrevious ? "source-key-changed" : "first-build";
            GD.Print($"SEEDPACKET r21 frame seed={seedId} actor={resolved.Actor?.Id} " +
                     $"body={built.BodyDefinition}/{built.BodyAnimation}@{built.BodyStartFrame}+{F(built.BodyFramePosition)} " +
                     $"(animTime={F(built.BodyAnimTime)}) " +
                     $"head={built.HeadDefinition}/{built.HeadAnimation}@{built.HeadStartFrame} " +
                     $"parts={built.PartCount} symbols={built.ImageSymbols.Count} key={built.SourceDigest} " +
                     $"rebuild={(hadPrevious ? "changed" : "first")} rasterized={RasterizedCount}");
            art = built;
            return true;
        }
        catch (Exception exception)
        {
            WarnOnce($"build:{seedId}:{exception.Message}",
                $"SEEDPACKET r21 frame build failed seed={seedId}: {exception.Message}");
            _failKeys[seedId] = resolved.Key;
            art = previous ?? new SeedPacketPlantArt { SeedId = seedId };
            return false;
        }
    }

    /// <summary>
    /// Draw one packet. <paramref name="origin"/> is the top-left of the scaled packet;
    /// <paramref name="scale"/> is the graphics scale (1 for the seed bank, 2 for award).
    /// </summary>
    public void Draw(CanvasItem canvas, string seedId, Vector2 origin, float scale,
        SeedPacketStyle style, MenuFont? priceFont)
    {
        if (canvas == null || string.IsNullOrWhiteSpace(seedId) || scale <= 0f)
            return;
        var x = origin.X;
        var y = origin.Y;
        var w = SeedPacketLayout.Width * scale;
        var h = SeedPacketLayout.Height * scale;
        // DrawSeedPacket L274-283: the base colorize of the whole packet (background +
        // cached plant). Grayness != 255 wins (unaffordable 128 / cutscene gray); else a
        // positive percentDark colorizes the base to RGB 128. This is a generic cooldown
        // layer, independent of plant art, frame, size, cost or affordability.
        var baseGrayness = SeedPacketLayout.BaseGrayness(style.Grayness, style.PercentDark);
        var tint = baseGrayness == SeedPacketLayout.FullGrayness
            ? Colors.White
            : new Color(baseGrayness / 255f, baseGrayness / 255f, baseGrayness / 255f, 1f);

        // 1. original packet cel: seeds.png cel 2 at <=1x, SeedPacket_Larger above 1x.
        var seeds = _assets.Texture(SeedsTextureName);
        Texture2D? larger = null;
        if (scale > 1f)
            larger = _assets.Texture(LargerTextureName);
        if (larger != null)
        {
            canvas.DrawTextureRect(larger, new Rect2(x, y, w, h), false, tint);
        }
        else if (seeds != null)
        {
            var src = new Rect2(SeedPacketLayout.NormalDayPacketCel * SeedPacketLayout.SeedsCelWidth, 0f,
                SeedPacketLayout.SeedsCelWidth, SeedPacketLayout.SeedsCelHeight);
            canvas.DrawTextureRectRegion(seeds, new Rect2(x, y, w, h), src, tint);
        }
        else
        {
            canvas.DrawRect(new Rect2(x, y, w, h), new Color(0.18f, 0.2f, 0.12f) * tint);
        }

        // 2. cached plant first frame: 120x120 at 0.5*scale, screen origin (x-5s, y-s).
        Texture2D? frameTexture = null;
        var hasArt = TryGetPlantArt(seedId, out var art) && art.HasPlant;
        Rect2 frameRect = default;
        if (hasArt)
        {
            frameTexture = scale <= 1f ? art.HalfFrame! : art.NativeFrame!;
            frameRect = new Rect2(
                x + SeedPacketLayout.PlantFrameOriginX * scale,
                y + SeedPacketLayout.PlantFrameOriginY * scale,
                SeedPacketLayout.PlantFrameScreenWidth * scale,
                SeedPacketLayout.PlantFrameScreenHeight * scale);
            canvas.DrawTextureRect(frameTexture, frameRect, false, tint);
        }

        // 3. darkening pass for cooldown/selected: only background + plant, clipped to the
        // top round(68p)+2 rows (scaled), RGB(64,64,64) — the price is drawn afterwards.
        var darkHeight1x = SeedPacketLayout.DarkHeight(style.PercentDark);
        if (darkHeight1x > 0f)
        {
            var darkTint = new Color(SeedPacketLayout.DarkRGB / 255f, SeedPacketLayout.DarkRGB / 255f,
                SeedPacketLayout.DarkRGB / 255f, 1f);
            var clipH = darkHeight1x * scale;
            if (larger != null)
            {
                var lw = larger.GetWidth();
                var lh = larger.GetHeight();
                var srcH = lh * (clipH / h);
                canvas.DrawTextureRectRegion(larger, new Rect2(x, y, w, clipH),
                    new Rect2(0f, 0f, lw, srcH), darkTint);
            }
            else if (seeds != null)
            {
                var src = new Rect2(SeedPacketLayout.NormalDayPacketCel * SeedPacketLayout.SeedsCelWidth, 0f,
                    SeedPacketLayout.SeedsCelWidth, darkHeight1x);
                canvas.DrawTextureRectRegion(seeds, new Rect2(x, y, w, clipH), src, darkTint);
            }
            if (frameTexture != null)
            {
                var ix0 = MathF.Max(x, frameRect.Position.X);
                var iy0 = MathF.Max(y, frameRect.Position.Y);
                var ix1 = MathF.Min(x + w, frameRect.End.X);
                var iy1 = MathF.Min(y + clipH, frameRect.End.Y);
                if (ix1 > ix0 && iy1 > iy0 && frameRect.Size.X > 0f && frameRect.Size.Y > 0f)
                {
                    var sx = frameTexture.GetWidth() / frameRect.Size.X;
                    var sy = frameTexture.GetHeight() / frameRect.Size.Y;
                    var srcRect = new Rect2((ix0 - frameRect.Position.X) * sx, (iy0 - frameRect.Position.Y) * sy,
                        (ix1 - ix0) * sx, (iy1 - iy0) * sy);
                    canvas.DrawTextureRectRegion(frameTexture, new Rect2(ix0, iy0, ix1 - ix0, iy1 - iy0),
                        srcRect, darkTint);
                }
            }
        }

        // 4. Pico129 cost: baseline = y + (native ascent 10 + 54)*scale, right edge
        // 32*scale, pure black in every state (native 1.0.0.1051 gray packet screenshot).
        // Use the original ascent, not BMFont Base/lineHeight: 12 is Pico129's lineHeight.
        if (!style.DrawCost || priceFont == null)
            return;
        var cost = FindCost(seedId);
        if (cost is not { } value)
            return;
        var text = SeedPacketLayout.CostText(value);
        var advanceWidth = priceFont.Measure(text, 1f);
        var originX = SeedPacketLayout.CostOriginX(x, advanceWidth, scale);
        var baselineY = SeedPacketLayout.CostBaselineY(y, SeedPacketLayout.CostAscent, scale);
        var bounds = priceFont.InkBounds(text, scale);
        priceFont.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top),
            scale, Colors.Black);
    }

    // ---------------------------------------------------------------------
    // First-frame resolution
    // ---------------------------------------------------------------------
    private sealed class Part
    {
        public ReanimTextureInfo Info = null!;
        public int Cel;
        public float Alpha;
        public Transform2D Transform;
        public string Symbol = string.Empty;
    }

    private sealed class ResolvedParts
    {
        public List<Part> Parts = new();
        public string Key = string.Empty;
        public ActorDefinition? Actor;
        public ReanimDefinition? BodyDef;
        public ReanimAnimation? BodyAnim;
        public float BodyAnimTime;
        public float BodyFramePosition;
        public ReanimDefinition? HeadDef;
        public ReanimAnimation? HeadAnim;
    }

    private bool TryResolveParts(string seedId, out ResolvedParts resolved)
    {
        resolved = new ResolvedParts();
        if (string.IsNullOrWhiteSpace(seedId))
            return false;
        var library = _assets.ReanimLibrary;
        if (library == null)
        {
            WarnOnce("no-reanim-library", "SEEDPACKET r21: reanim library unavailable; packets draw base+price only");
            return false;
        }
        try
        {
            _catalog ??= ActorCatalog.LoadEmbedded();
        }
        catch (Exception exception)
        {
            WarnOnce("no-catalog", $"SEEDPACKET r21: actor catalog unavailable: {exception.Message}");
            return false;
        }
        ActorDefinition? actor = null;
        if (_catalog.TryGetByLegacyId(seedId, out var byLegacy))
        {
            actor = byLegacy;
        }
        else
        {
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, seedId, StringComparison.Ordinal));
            if (plant != null && ActorId.TryParse(plant.ActorId, out var actorKey) &&
                _catalog.TryGet(actorKey, out var byActorId))
                actor = byActorId;
        }
        if (actor == null || actor.Reanim == null || string.IsNullOrWhiteSpace(actor.Reanim.Body))
        {
            WarnOnce($"no-reanim:{seedId}", $"SEEDPACKET r21: no plant reanim for seed={seedId}; base+price only");
            return false;
        }

        var visual = actor.Reanim;
        ReanimDefinition bodyDef;
        try
        {
            bodyDef = library.LoadDefinition(visual.Body);
        }
        catch (Exception exception)
        {
            WarnOnce($"body:{seedId}:{exception.Message}",
                $"SEEDPACKET r21: body reanim '{visual.Body}' failed for seed={seedId}: {exception.Message}");
            return false;
        }
        var bodyAnim = bodyDef.FindAnimation(visual.BodyIdle) ?? bodyDef.FirstAnimation;
        if (bodyAnim == null)
        {
            WarnOnce($"bodyanim:{seedId}", $"SEEDPACKET r21: no idle animation in '{visual.Body}' for seed={seedId}");
            return false;
        }

        var hidden = new HashSet<string>(visual.HiddenTracks ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        var parts = new List<Part>();
        // ReanimatorCache::MakeCachedPlantFrame draws "anim_idle" with a fresh Reanimation
        // (mAnimTime 0 = first frame); DrawReanimatorFrame sets mAnimTime=0.15 for
        // REANIM_SUNFLOWER (ReanimationLawn.cpp L98-101), declared in actor data as
        // reanim.cacheAnimTime. Frame position = mAnimTime * (FrameCount - 1).
        var bodyTime = Math.Clamp(visual.CacheAnimTime, 0f, 0.99999f);
        var bodyFramePosition = bodyTime * Math.Max(0, bodyAnim.FrameCount - 1);
        AppendParts(parts, bodyDef, bodyAnim, bodyFramePosition, Transform2D.Identity, hidden);

        ReanimDefinition? headDef = null;
        ReanimAnimation? headAnim = null;
        if (actor.Attachment is { Track.Length: > 0 } attachment)
        {
            try
            {
                headDef = string.IsNullOrWhiteSpace(visual.Head) ? bodyDef : library.LoadDefinition(visual.Head);
            }
            catch (Exception exception)
            {
                WarnOnce($"head:{seedId}:{exception.Message}",
                    $"SEEDPACKET r21: head reanim '{visual.Head}' failed for seed={seedId}: {exception.Message}");
                headDef = null;
            }
            headAnim = headDef?.FindAnimation(visual.HeadIdle);
            if (headDef != null && headAnim != null)
            {
                var overlay = Transform2D.Identity;
                if (bodyDef.FindTrack(attachment.Track) is { } attachTrack)
                {
                    // ReanimPlayer.GetAttachOverlayTransform(attachTrack, headAnimation.StartFrame):
                    // current body pose at the body cursor × inverse(base pose at the head clip's start frame).
                    var current = SampleTrackMatrix(attachTrack, bodyAnim, bodyFramePosition);
                    var basePose = FrameMatrix(attachTrack, headAnim.StartFrame);
                    overlay = current * basePose.AffineInverse();
                }
                // ReanimatorCache draws the second (head) layer at its clip's first frame.
                AppendParts(parts, headDef, headAnim, 0f, overlay, hidden);
            }
        }

        if (parts.Count == 0)
        {
            WarnOnce($"empty:{seedId}", $"SEEDPACKET r21: first frame of seed={seedId} has no visible parts");
            return false;
        }

        var key = new StringBuilder(256);
        key.Append(actor.Id).Append('|').Append(bodyDef.Name).Append('|').Append(bodyAnim.Name)
            .Append('@').Append(bodyAnim.StartFrame).Append('+').Append(F(bodyFramePosition))
            .Append('t').Append(F(bodyTime));
        if (headDef != null && headAnim != null)
            key.Append('|').Append(headDef.Name).Append('|').Append(headAnim.Name).Append('@').Append(headAnim.StartFrame);
        foreach (var part in parts)
        {
            key.Append('|').Append(part.Symbol).Append(':').Append(part.Info.Texture.GetInstanceId())
                .Append(':').Append(part.Info.Columns).Append(':').Append(part.Cel)
                .Append(':').Append(part.Alpha.ToString("R", CultureInfo.InvariantCulture));
            var t = part.Transform;
            key.Append(':').Append(F(t.X.X)).Append(',').Append(F(t.X.Y))
                .Append(',').Append(F(t.Y.X)).Append(',').Append(F(t.Y.Y))
                .Append(',').Append(F(t.Origin.X)).Append(',').Append(F(t.Origin.Y));
        }

        resolved = new ResolvedParts
        {
            Parts = parts,
            Key = key.ToString(),
            Actor = actor,
            BodyDef = bodyDef,
            BodyAnim = bodyAnim,
            BodyAnimTime = bodyTime,
            BodyFramePosition = bodyFramePosition,
            HeadDef = headDef,
            HeadAnim = headAnim,
        };
        return true;
    }

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>ReanimPlayer.CurrentPair at an animation-local frame position.</summary>
    private static (int Before, int After, float Fraction) FramePair(ReanimAnimation animation, float framePosition)
    {
        var count = Math.Max(1, animation.FrameCount);
        var local = Math.Clamp(framePosition, 0f, count - 0.0001f);
        var offset = Math.Min((int)MathF.Floor(local), count - 1);
        var fraction = Math.Clamp(local - offset, 0f, 1f);
        var before = animation.StartFrame + offset;
        var after = Math.Min(before + 1, animation.EndFrame);
        return (before, after, fraction);
    }

    private static Transform2D FrameMatrix(ReanimTrack track, int frameIndex)
    {
        if (track.Frames.Length == 0)
            return Transform2D.Identity;
        var frame = track.Frames[Math.Clamp(frameIndex, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(frame.X, frame.Y, frame.Kx, frame.Ky, frame.Sx, frame.Sy);
    }

    private static Transform2D SampleTrackMatrix(ReanimTrack track, ReanimAnimation animation, float framePosition)
    {
        if (track.Frames.Length == 0)
            return Transform2D.Identity;
        var (before, after, fraction) = FramePair(animation, framePosition);
        var fb = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)];
        var fa = track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(
            Mathf.Lerp(fb.X, fa.X, fraction), Mathf.Lerp(fb.Y, fa.Y, fraction),
            Mathf.Lerp(fb.Kx, fa.Kx, fraction), Mathf.Lerp(fb.Ky, fa.Ky, fraction),
            Mathf.Lerp(fb.Sx, fa.Sx, fraction), Mathf.Lerp(fb.Sy, fa.Sy, fraction));
    }

    /// <summary>
    /// Collect the visible quads at an animation-local frame position. Cels use the frame
    /// before the fractional cursor (Reanimation uses the current frame's F/image), while
    /// x/y/skew/scale/alpha interpolate to the next timeline frame exactly like
    /// ReanimPlayer.CurrentPair. animTime 0 is the first frame; ReanimatorCache
    /// samples REANIM_SUNFLOWER at mAnimTime 0.15 (data: reanim.cacheAnimTime).
    /// </summary>
    private static void AppendParts(List<Part> parts, ReanimDefinition definition, ReanimAnimation animation,
        float framePosition, Transform2D parent, HashSet<string> hidden)
    {
        if (definition.Tracks.Count == 0 || definition.TimelineFrames <= 0)
            return;
        var (before, after, fraction) = FramePair(animation, framePosition);
        // Draw order = track list order (the loader already sorted by original index), the
        // same iteration ReanimPlayer._Draw and the original ReanimatorCache use.
        foreach (var track in definition.Tracks)
        {
            if (hidden.Contains(track.Name))
                continue;
            var frame = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)];
            var next = track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)];
            // Reanimation frame rounding: FloatRoundToInt.
            var celRaw = (int)MathF.Floor(frame.F + 0.5f);
            if (celRaw < 0 || string.IsNullOrEmpty(frame.Image))
                continue;
            var info = definition.GetTexture(frame.Image);
            if (info == null)
                continue;
            var alpha = Math.Clamp(Mathf.Lerp(frame.A, next.A, fraction), 0f, 1f);
            if (alpha <= 0.001f)
                continue;
            var cel = celRaw % info.Columns;
            if (cel < 0)
                cel += info.Columns;
            var quad = ReanimPlayer.BuildMatrix(
                Mathf.Lerp(frame.X, next.X, fraction), Mathf.Lerp(frame.Y, next.Y, fraction),
                Mathf.Lerp(frame.Kx, next.Kx, fraction), Mathf.Lerp(frame.Ky, next.Ky, fraction),
                Mathf.Lerp(frame.Sx, next.Sx, fraction), Mathf.Lerp(frame.Sy, next.Sy, fraction));
            parts.Add(new Part
            {
                Info = info,
                Cel = cel,
                Alpha = alpha,
                Transform = parent * quad,
                Symbol = frame.Image,
            });
        }
    }

    // ---------------------------------------------------------------------
    // Software rasterizer (ReanimatorCache::MakeCachedPlantFrame equivalent)
    // ---------------------------------------------------------------------
    private float[] Rasterize(List<Part> parts, int size, out int width, out int height)
    {
        width = size;
        height = size;
        var buffer = new float[size * size * 4];
        var placement = new Transform2D(Vector2.Right, Vector2.Down,
            new Vector2(SeedPacketLayout.CachedFramePadding, SeedPacketLayout.CachedFramePadding));

        foreach (var part in parts)
        {
            var info = part.Info;
            var source = GetSourceImage(info.Texture);
            var srcW = source.GetWidth();
            var srcH = source.GetHeight();
            var celX = part.Cel * info.CelWidth;
            var celW = Math.Min(info.CelWidth, srcW - celX);
            var celH = Math.Min(info.CelHeight, srcH);
            if (celW <= 0 || celH <= 0)
                continue;
            var bytes = source.GetData();
            var stride = srcW * 4;

            var transform = placement * part.Transform;
            var inverse = transform.AffineInverse();
            var c0 = transform * new Vector2(0f, 0f);
            var c1 = transform * new Vector2(celW, 0f);
            var c2 = transform * new Vector2(0f, celH);
            var c3 = transform * new Vector2(celW, celH);
            var minX = MathF.Min(MathF.Min(c0.X, c1.X), MathF.Min(c2.X, c3.X));
            var maxX = MathF.Max(MathF.Max(c0.X, c1.X), MathF.Max(c2.X, c3.X));
            var minY = MathF.Min(MathF.Min(c0.Y, c1.Y), MathF.Min(c2.Y, c3.Y));
            var maxY = MathF.Max(MathF.Max(c0.Y, c1.Y), MathF.Max(c2.Y, c3.Y));
            var x0 = Math.Max(0, (int)MathF.Floor(minX));
            var x1 = Math.Min(size - 1, (int)MathF.Ceiling(maxX));
            var y0 = Math.Max(0, (int)MathF.Floor(minY));
            var y1 = Math.Min(size - 1, (int)MathF.Ceiling(maxY));

            for (var py = y0; py <= y1; py++)
            for (var px = x0; px <= x1; px++)
            {
                var local = inverse * new Vector2(px + 0.5f, py + 0.5f);
                if (local.X < 0f || local.X >= celW || local.Y < 0f || local.Y >= celH)
                    continue;
                // Bilinear sample inside the cel (texel centres at i+0.5).
                var fx = celX + local.X - 0.5f;
                var fy = local.Y - 0.5f;
                var ix = (int)MathF.Floor(fx);
                var iy = (int)MathF.Floor(fy);
                var tx = fx - ix;
                var ty = fy - iy;
                var ax0 = Math.Clamp(ix, celX, celX + celW - 1);
                var ax1 = Math.Clamp(ix + 1, celX, celX + celW - 1);
                var ay0 = Math.Clamp(iy, 0, celH - 1);
                var ay1 = Math.Clamp(iy + 1, 0, celH - 1);
                var i00 = ay0 * stride + ax0 * 4;
                var i10 = ay0 * stride + ax1 * 4;
                var i01 = ay1 * stride + ax0 * 4;
                var i11 = ay1 * stride + ax1 * 4;
                var w00 = (1f - tx) * (1f - ty);
                var w10 = tx * (1f - ty);
                var w01 = (1f - tx) * ty;
                var w11 = tx * ty;
                var sr = (bytes[i00] * w00 + bytes[i10] * w10 + bytes[i01] * w01 + bytes[i11] * w11) / 255f;
                var sg = (bytes[i00 + 1] * w00 + bytes[i10 + 1] * w10 + bytes[i01 + 1] * w01 + bytes[i11 + 1] * w11) / 255f;
                var sb = (bytes[i00 + 2] * w00 + bytes[i10 + 2] * w10 + bytes[i01 + 2] * w01 + bytes[i11 + 2] * w11) / 255f;
                var sa = (bytes[i00 + 3] * w00 + bytes[i10 + 3] * w10 + bytes[i01 + 3] * w01 + bytes[i11 + 3] * w11) / 255f;
                sa *= part.Alpha;
                if (sa <= 0f)
                    continue;
                var di = (py * size + px) * 4;
                var da = buffer[di + 3];
                var outA = sa + da * (1f - sa);
                if (outA <= 0f)
                    continue;
                var ws = sa / outA;
                var wd = da * (1f - sa) / outA;
                buffer[di] = sr * ws + buffer[di] * wd;
                buffer[di + 1] = sg * ws + buffer[di + 1] * wd;
                buffer[di + 2] = sb * ws + buffer[di + 2] * wd;
                buffer[di + 3] = outA;
            }
        }
        return buffer;
    }

    /// <summary>60x60 half-size copy: exact 2x2 straight-channel box filter of the 120x120 cache
    /// (the 0.5 linear sample original DrawCachedPlant performs on the cached image).</summary>
    private static float[] DownsampleHalf(float[] source, int width, int height)
    {
        var halfW = width / 2;
        var halfH = height / 2;
        var result = new float[halfW * halfH * 4];
        for (var y = 0; y < halfH; y++)
        for (var x = 0; x < halfW; x++)
        {
            var sa = 0f;
            var sr = 0f;
            var sg = 0f;
            var sb = 0f;
            for (var dy = 0; dy < 2; dy++)
            for (var dx = 0; dx < 2; dx++)
            {
                var i = ((y * 2 + dy) * width + x * 2 + dx) * 4;
                sa += source[i + 3];
                sr += source[i];
                sg += source[i + 1];
                sb += source[i + 2];
            }
            var o = (y * halfW + x) * 4;
            result[o] = sr * 0.25f;
            result[o + 1] = sg * 0.25f;
            result[o + 2] = sb * 0.25f;
            result[o + 3] = sa * 0.25f;
        }
        return result;
    }

    private static ImageTexture CreateTexture(float[] pixels, int width, int height)
    {
        var bytes = new byte[width * height * 4];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)Math.Clamp((int)MathF.Round(pixels[i] * 255f), 0, 255);
        var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(image);
    }

    private Image GetSourceImage(Texture2D texture)
    {
        var id = texture.GetInstanceId();
        if (_sourceImages.TryGetValue(id, out var cached))
            return cached;
        var image = texture.GetImage();
        if (image == null || image.IsEmpty())
            throw new InvalidOperationException("texture returned an empty image");
        if (image.IsCompressed())
            image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        _sourceImages[id] = image;
        return image;
    }

    private static string Digest(string key)
    {
        // FNV-1a 64-bit: stable short id for logs/evidence, not cryptographic.
        unchecked
        {
            var hash = 1469598103934665603UL;
            foreach (var ch in key)
            {
                hash ^= ch;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }
    }

    private void WarnOnce(string key, string message)
    {
        if (_warned.Add(key))
            GD.PushWarning(message);
    }
}
