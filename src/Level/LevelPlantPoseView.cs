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
/// The cache pixel mapping is cacheOrigin + cacheScale * track; DrawCachedPlant draws the
/// 120x120 cache at (-20,-20), hence SetPosePosition adds (cacheOrigin - padding, scaled
/// as the node transform) exactly like the planted ActorSprite.Position/Scale.
/// </summary>
public partial class LevelPlantPoseView : Node2D
{
    private Vector2 _visualOffset;
    public ReanimPlayer? Body { get; private set; }
    public ReanimPlayer? Head { get; private set; }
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
        }
    }

    public void ClearPose()
    {
        if (Body != null) { Body.QueueFree(); Body = null; }
        if (Head != null) { Head.QueueFree(); Head = null; }
        _visualOffset = Vector2.Zero;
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
        foreach (var track in visual.HiddenTracks)
            Body.HiddenTracks.Add(track);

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
                foreach (var track in visual.HiddenTracks)
                    Head.HiddenTracks.Add(track);
                if (Body.HasTrack(attachment.Track))
                    Head.OverlayTransform = Body.GetAttachOverlayTransform(attachment.Track, headAnimation.StartFrame);
            }
        }

        // MakeCachedPlantFrame graphics transform: cache pixel = cacheOrigin + cacheScale*track.
        // DrawCachedPlant draws the 120x120 cache at (-20,-20), so relative to the draw origin
        // the reanim origin sits at cacheOrigin - padding. P_05 source data (32,32 and .8)
        // therefore places the cached pose at +12,+12 with scale .8 — the same visual origin
        // the planted ActorSprite gets from its Reanim definition; defaults are 0,0 and 1.
        const float padding = SeedPacketLayout.CachedFramePadding;
        _visualOffset = new Vector2((cacheOriginX ?? padding) - padding,
            (cacheOriginY ?? padding) - padding);
        var scaleX = cacheScaleX ?? 1f;
        var scaleY = cacheScaleY ?? 1f;
        Scale = new Vector2(MathF.Abs(scaleX) > 1e-6f ? scaleX : 1f,
            MathF.Abs(scaleY) > 1e-6f ? scaleY : 1f);
        Visible = false;
    }

    /// <summary>Place the pose at its logical board origin (actor OriginX/Y before visual offsets).</summary>
    public void SetPosePosition(Vector2 origin) => Position = origin + _visualOffset;
}
