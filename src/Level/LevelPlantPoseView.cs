using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// Frozen cached-frame plant pose used by the seed cursor ghost and the lawn-cell
/// planting preview. Mirrors Plant::DrawSeedType -> ReanimatorCache::MakeCachedPlantFrame:
/// the body samples the card's cached clip (Actor card: CardIdentity.ActorArtAnimation,
/// default actor bodyIdle; e.g. PotatoMine uses anim_armed at animTime 0 with cache
/// graphics scale .8 around cache origin 32,32) and, for two-layer plants (Peashooter ...),
/// the head layer plays <c>anim_head_idle</c> over the body's attachment track (anim_stem).
/// r127: ReanimatorCache::MakeCachedPlantFrame (ReanimationLawn.cpp:253-258) draws Threepeater
/// as the body anim_idle pass followed by three FRESH cached reanimation passes, in this
/// order: anim_head_idle1 (frame 4), anim_head_idle3 (frame 45), anim_head_idle2 (frame 86).
/// Each pass is sampled at its own clip's first frame (its cel coordinates are already
/// absolute) and overlaid with the body attach track normalised on the body cached clip's
/// start (identity at the cached body cursor 0 -> identical to the original fresh pass); the
/// body's own anim_idle is frame 124. The general
/// form is Reanim.attachmentLayers ordered by the host attach-track index in the body
/// definition (anim_head1 idx18 < anim_head3 idx23 < anim_head2 idx30), so no actor id or
/// level id is inspected here. ExtraHeads keeps the data (fire) order; the child order of the
/// players is the original cache draw order.
/// The cache pixel mapping is cacheOrigin + cacheScale * track; DrawCachedPlant draws the
/// 120x120 cache at (-20,-20), hence SetPosePosition adds (cacheOrigin - padding, scaled
/// as the node transform) exactly like the planted ActorSprite.Position/Scale. Every layer
/// is a child of this node, so the same cache scale/origin and Tint/alpha apply to all heads.
/// </summary>
public partial class LevelPlantPoseView : Node2D
{
    private Vector2 _visualOffset;
    // Cache origin X of the configured pose (120x120 ReanimatorCache frame coordinate of the
    // reanim origin; default CachedFramePadding = 20). v1.2.6: ApplyMirrorXInPlace derives the
    // 1051 mirror translation from it instead of assuming the default origin.
    private float _cacheOriginX = SeedPacketLayout.CachedFramePadding;
    // ReanimationLawn.cpp:102: DrawReanimatorFrame always hides the waterline track in a
    // cached frame (live plants do not). It is a cache-only rule, not a per-seed switch.
    private static readonly string[] CacheOnlyHiddenTracks = { "anim_waterline" };
    private readonly List<ReanimPlayer> _extraHeads = new();
    public ReanimPlayer? Body { get; private set; }
    public ReanimPlayer? Head { get; private set; }
    /// <summary>r127: attached head layers drawn over the body in the cached frame, in data
    /// (attachmentLayers) order. Empty for every single-head / headless plant.</summary>
    public IReadOnlyList<ReanimPlayer> ExtraHeads => _extraHeads;
    public bool IsConfigured => Body != null;

    private Color _tint = Colors.White;
    public Color Tint
    {
        get => _tint;
        set
        {
            _tint = value;
            if (Body != null) Body.Tint = value;
            if (Head != null) Head.Tint = value;
            foreach (var extraHead in _extraHeads) extraHead.Tint = value;
        }
    }

    /// <summary>R151 V-F1/V-F5: washed-out target art for the Imitater held ghost and
    /// placement preview (same original FilterEffect as the in-place copy and card art).</summary>
    public void ApplyImitaterCopyFilter(bool lessWashedOut)
    {
        if (Body != null) Body.ApplyImitaterWashedOutFilter(lessWashedOut);
        if (Head != null) Head.ApplyImitaterWashedOutFilter(lessWashedOut);
        foreach (var extraHead in _extraHeads) extraHead.ApplyImitaterWashedOutFilter(lessWashedOut);
    }

    /// <summary>R152 N-01: remove Imitater variation filter from the reused cached pose.</summary>
    public void ClearImitaterCopyFilter()
    {
        Body?.ClearImitaterWashedOutFilter();
        Head?.ClearImitaterWashedOutFilter();
        foreach (var extraHead in _extraHeads) extraHead.ClearImitaterWashedOutFilter();
    }

    public void ClearPose()
    {
        if (Body != null) { Body.QueueFree(); Body = null; }
        if (Head != null) { Head.QueueFree(); Head = null; }
        foreach (var extraHead in _extraHeads) extraHead.QueueFree();
        _extraHeads.Clear();
        _visualOffset = Vector2.Zero;
        _cacheOriginX = SeedPacketLayout.CachedFramePadding;
        Visible = false;
    }

    /// <summary>
    /// Non-Actor card with explicit reanim art (cards.json ArtKind=Reanim, e.g. EXPLODE_O_NUT)
    /// uses the same cached frame as ReanimatorCache: the named animation sampled at the
    /// identity's AnimTime, tinted by CardIdentity.ArtTint, no head layer and no body offset.
    /// </summary>
    public void ConfigureReanim(ReanimDefinition definition, string animation, float animTime = 0f)
    {
        ClearPose();
        var anim = definition.FindAnimation(animation)?.Name ?? definition.FirstAnimation?.Name;
        if (anim == null)
            return;
        Body = new ReanimPlayer { Name = "Body", AutoAdvance = false };
        AddChild(Body);
        Body.Configure(definition, anim, true, 1f);
        Body.Pause();
        SeekCachedPose(Body, animTime);
        _visualOffset = Vector2.Zero;
        Scale = Vector2.One;
        Visible = false;
    }

    /// <summary>
    /// ReanimatorCache sample time: Reanimation::mAnimTime maps over the clip's FrameCount-1
    /// span (GetFrameTime: mFrameStart + mAnimTime * (mFrameCount - 1)). 0 = first frame;
    /// source data uses .15 for SunFlower and an actorCardArt override can change both clip
    /// (PotatoMine anim_armed) and time.
    /// </summary>
    private static void SeekCachedPose(ReanimPlayer player, float animTime)
    {
        var animation = player.CurrentAnimation;
        if (animation == null)
            return;
        var time = Math.Clamp(animTime, 0f, 0.99999f);
        player.SeekFramePosition(time * Math.Max(0, animation.FrameCount - 1));
    }

    /// <summary>
    /// Configures one cached plant pose from an ActorDefinition plus optional CardIdentity
    /// actorCardArt overrides (animation, normalized time, 120x120 cache scale and origin).
    /// Omitted cache fields mean the ReanimatorCache defaults: actor bodyIdle +
    /// reanim.cacheAnimTime, scale 1, origin (20,20) = CachedFramePadding.
    /// </summary>
    public void Configure(ActorDefinition definition, ReanimAssetLibrary library,
        string? animationOverride = null, float? animationTime = null,
        float? cacheScaleX = null, float? cacheScaleY = null,
        float? cacheOriginX = null, float? cacheOriginY = null)
    {
        ClearPose();
        var visual = definition.Reanim;
        if (visual == null || string.IsNullOrWhiteSpace(visual.Body))
            return;

        var bodyDefinition = library.LoadDefinition(visual.Body);
        // MakeCachedPlantFrame samples the cached clip, not necessarily the in-play body idle:
        // actorCardArt.animation overrides it (PotatoMine anim_armed); missing override or
        // missing clip falls back to the actor bodyIdle.
        var wantedAnimation = string.IsNullOrWhiteSpace(animationOverride) ? visual.BodyIdle : animationOverride;
        var bodyAnimation = bodyDefinition.FindAnimation(wantedAnimation)?.Name
                            ?? bodyDefinition.FindAnimation(visual.BodyIdle)?.Name
                            ?? bodyDefinition.FirstAnimation?.Name;
        if (bodyAnimation == null)
            return;
        Body = new ReanimPlayer { Name = "Body", AutoAdvance = false };
        AddChild(Body);
        Body.Configure(bodyDefinition, bodyAnimation, true, 1f);
        Body.Pause();
        SeekCachedPose(Body, animationTime ?? visual.CacheAnimTime);
        ApplyCachedHiddenTracks(Body, visual);
        // r122: the attachment base is the BODY cached clip's start frame (original
        // mFrameBasePose = body.mFrameStart; Threepeater anim_idle start 124), never the
        // attached head clip's own start (head_idle1/2/3 = 4/86/45 are blank-prefix frames of
        // the body anim_head* tracks, so inverting them produced an identity base and applied
        // the absolute neck translation twice). For the single-head pea family the anim_stem
        // transform at body start 4 equals the one at head clip start 29, so nothing changes.
        var bodyBaseFrame = Body.CurrentAnimation?.StartFrame
                            ?? bodyDefinition.FindAnimation(bodyAnimation)?.StartFrame
                            ?? 0;

        // ActorSprite creates the Head layer only when the actor has an attachment
        // (Peashooter: Attachment.Track = anim_stem). Head shares the body definition
        // unless Reanim.Head names another one.  See ActorSprite.Configure.
        if (definition.Attachment is { Track.Length: > 0 } attachment)
        {
            ReanimDefinition? headDefinition = null;
            try
            {
                headDefinition = string.IsNullOrWhiteSpace(visual.Head)
                    ? bodyDefinition
                    : library.LoadDefinition(visual.Head);
            }
            catch (Exception)
            {
                headDefinition = null;
            }
            var headAnimation = headDefinition?.FindAnimation(visual.HeadIdle);
            if (headDefinition != null && headAnimation != null)
            {
                Head = new ReanimPlayer { Name = "Head", AutoAdvance = false };
                AddChild(Head);
                Head.Configure(headDefinition, headAnimation.Name, true, 1f);
                Head.Pause();
                Head.SeekNormalized(0f);
                ApplyCachedHiddenTracks(Head, visual);
                if (Body.HasTrack(attachment.Track))
                    Head.OverlayTransform = Body.GetAttachOverlayTransform(attachment.Track, bodyBaseFrame);
            }
        }

        // r127: ReanimatorCache::MakeCachedPlantFrame (ReanimationLawn.cpp:253-258) draws
        // Threepeater's three attached head layers as three fresh cached passes after the body:
        // anim_head_idle1 (start 4), anim_head_idle3 (start 45), anim_head_idle2 (start 86),
        // each sampled at its own clip's first frame. They are NOT attached to the cached body
        // (the cache creates a new Reanimation per pass), so each pass carries its own absolute
        // neck coordinates. Ordered by the host attach track index (anim_head1 idx18 ->
        // anim_head3 idx23 -> anim_head2 idx30 = the original paint order); ExtraHeads keeps
        // the data order. Data-driven from Reanim.attachmentLayers for any actor.
        if (visual.AttachmentLayers.Count > 0)
        {
            var layerDefinition = bodyDefinition;
            if (!string.IsNullOrWhiteSpace(visual.Head))
            {
                try { layerDefinition = library.LoadDefinition(visual.Head); }
                catch (Exception) { layerDefinition = bodyDefinition; }
            }
            var ordered = new List<(int TrackIndex, int Order, ReanimHeadLayerDefinition Layer)>();
            for (var i = 0; i < visual.AttachmentLayers.Count; i++)
            {
                var layer = visual.AttachmentLayers[i];
                if (string.IsNullOrWhiteSpace(layer.AttachTrack) || string.IsNullOrWhiteSpace(layer.IdleAnimation))
                    continue;
                var host = bodyDefinition.FindTrack(layer.AttachTrack);
                ordered.Add((host?.Index ?? int.MaxValue, i, layer));
            }
            ordered.Sort((a, b) => a.TrackIndex != b.TrackIndex
                ? a.TrackIndex.CompareTo(b.TrackIndex) : a.Order.CompareTo(b.Order));
            // Children are added in painted-cache order (host track index). ExtraHeads is
            // filled in attachmentLayers data order (fire order) so callers can pair a player
            // with its layer definition by index.
            var layerPlayers = new ReanimPlayer?[visual.AttachmentLayers.Count];
            foreach (var entry in ordered)
            {
                var layer = entry.Layer;
                var layerAnimation = layerDefinition.FindAnimation(layer.IdleAnimation);
                if (layerAnimation == null)
                    continue;
                var layerPlayer = new ReanimPlayer
                {
                    Name = "HeadLayer" + entry.Order, AutoAdvance = false,
                };
                AddChild(layerPlayer);
                layerPlayer.Configure(layerDefinition, layerAnimation.Name, true, 1f);
                layerPlayer.Pause();
                // Original DrawReanimatorFrame mAnimTime = 0 -> the clip's own start frame
                // (4 / 45 / 86 for Threepeater; each different, never a shared timeline 0).
                layerPlayer.SeekFramePosition(0f);
                ApplyCachedHiddenTracks(layerPlayer, visual);
                // Overlay normalised on the BODY cached clip's start (124). At the cached pose
                // (body cursor 0, animTime 0) this is exactly identity -> identical to a fresh
                // ReanimatorCache pass drawn at the head's own absolute neck coordinates. It
                // must never use the head clip's start frame as base (r122 bug).
                layerPlayer.OverlayTransform = Body.HasTrack(layer.AttachTrack)
                    ? Body.GetAttachOverlayTransform(layer.AttachTrack, bodyBaseFrame)
                    : Transform2D.Identity;
                layerPlayers[entry.Order] = layerPlayer;
            }
            foreach (var player in layerPlayers)
                if (player != null)
                    _extraHeads.Add(player);
        }

        // MakeCachedPlantFrame graphics transform: cache pixel = cacheOrigin + cacheScale*track.
        // DrawCachedPlant draws the 120x120 cache at (-20,-20), so relative to the draw origin
        // the reanim origin sits at cacheOrigin - padding. P_05 source data (32,32 and .8)
        // therefore places the cached pose at +12,+12 with scale .8 — the same visual origin
        // the planted ActorSprite gets from its Reanim definition; defaults are 0,0 and 1.
        const float padding = SeedPacketLayout.CachedFramePadding;
        _cacheOriginX = cacheOriginX ?? padding;
        _visualOffset = new Vector2(_cacheOriginX - padding,
            (cacheOriginY ?? padding) - padding);
        var scaleX = cacheScaleX ?? 1f;
        var scaleY = cacheScaleY ?? 1f;
        Scale = new Vector2(MathF.Abs(scaleX) > 1e-6f ? scaleX : 1f,
            MathF.Abs(scaleY) > 1e-6f ? scaleY : 1f);
        Visible = false;
    }

    /// <summary>v1.1.0/v1.2.6 SEED_LEFTPEATER draw transform (1051 Plant::DrawSeedType 4181-4185:
    /// aOffsetX += mScaleX*80; aSeedG.mScaleX *= -1, then DrawCachedPlant/TodDrawImageScaledF with
    /// graphics scale 1 for the ghost/preview). With the cached frame pixel p = cacheOrigin +
    /// cacheScale*r, the mirrored screen x is thePos + 80 - (aOffsetX + p) = thePos + 100 -
    /// cacheOrigin - cacheScale*r (DrawCachedPlant aOffsetX = -20), while this view before mirroring
    /// draws thePos + (cacheOrigin - 20) + cacheScale*r. The mirror therefore negates Scale.X (r
    /// coefficient) and shifts the visual offset by 120 - 2*cacheOrigin: exactly +80 (thepos + 80 - r)
    /// for LEFTPEATER's default origin 20 / scale 1, where the frame maps onto itself flipped.
    /// v1.1.0 used 80*Scale.X, which only matches the source for origin 20 / scale 1 (the only
    /// MirrorX card currently) and is wrong for any other cache origin. The caller invokes this only
    /// for CardIdentity.MirrorX after (re)configuring the pose.</summary>
    public void ApplyMirrorXInPlace()
    {
        if (!IsConfigured) return;
        var scaleX = Scale.X;
        Scale = new Vector2(-scaleX, Scale.Y);
        _visualOffset += new Vector2(120f - 2f * _cacheOriginX, 0f);
    }

    /// <summary>Place the pose at its logical board origin (actor OriginX/Y before visual offsets).</summary>
    public void SetPosePosition(Vector2 origin) => Position = origin + _visualOffset;

    /// <summary>
    /// ReanimatorCache::DrawReanimatorFrame hides anim_waterline on every cached pass
    /// (ReanimationLawn.cpp:102) and then the actor's own hiddenTracks. Every composed layer
    /// (body, single head, attached head layers) gets the same list.
    /// </summary>
    private static void ApplyCachedHiddenTracks(ReanimPlayer player, ReanimVisualDefinition visual)
    {
        foreach (var track in CacheOnlyHiddenTracks)
            player.HiddenTracks.Add(track);
        foreach (var track in visual.HiddenTracks)
            player.HiddenTracks.Add(track);
    }
}
