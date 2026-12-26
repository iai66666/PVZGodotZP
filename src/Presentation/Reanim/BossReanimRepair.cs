using System;
using System.Collections.Generic;

namespace PVZGodotZP.Presentation.Reanim;

/// <summary>
/// R163 runtime repair for the shipped Zombie_boss reanimation. The original browser timeline
/// only exposes parts of the giant robot during upright clips (anim_idle 40..54 contains just
/// nine leg/lower-body tracks; torso, neck, antennae and face are blank f=-1). The port renders
/// that sparse timeline as-authored, leaving no face/body at idle while Boss_head still exists
/// as an invisible anchor. For upright clips this repair borrows the upper body, neck, face and
/// antenna layers from the same original definition at frame 382 (the authored anim_head_idle
/// first frame), where they are fully visible at a playable on-screen position. Limb animations
/// remain the authored upright tracks. HEAD_IDLE/ATTACK/LEAVE and DEATH remain untouched so
/// the authored head-down performance, attachments and death sequence keep their original data.
/// No new art or external asset is introduced.
/// </summary>
public static class BossReanimRepair
{
    public const int UprightUpperBodyFrame = 382;
    public const int FirstHeadDownFrame = 346;
    private static readonly HashSet<string> UpperBodyTracks = new(StringComparer.OrdinalIgnoreCase)
    {
        "boss_body1", "Boss_neck", "Boss_innerjaw", "Boss_mouthglow", "Boss_mouthglow_red",
        "Boss_jaw", "Boss_eyeglow", "Boss_eyeglow_red", "Boss_eyeglow_black", "Boss_head2",
        "boss_antenna2", "Boss_head", "boss_antenna",
    };

    public static bool Apply(ReanimDefinition definition)
    {
        if (!string.Equals(definition.Name, "Zombie_boss", StringComparison.OrdinalIgnoreCase))
            return false;
        var changed = false;
        for (var ti = 0; ti < definition.Tracks.Count; ti++)
        {
            var track = definition.Tracks[ti];
            if (!UpperBodyTracks.Contains(track.Name) || track.Frames.Length == 0) continue;
            var fallbackIndex = Math.Min(UprightUpperBodyFrame, track.Frames.Length - 1);
            var fallback = track.Frames[fallbackIndex];
            if (fallback.F < 0f || string.IsNullOrEmpty(fallback.Image)) continue;
            for (var i = 0; i < track.Frames.Length; i++)
            {
                if (!UsesUprightBase(definition, i)) continue;
                track.Frames[i] = CloneFrame(fallback);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>Upright clips need the upper body; the first 21 frames of HEAD_ENTER still have
    /// no authored torso/head, so fill until the authored head-down rig takes over at 346.
    /// The whole HEAD_IDLE/SPIT family and anim_death stay authored.</summary>
    private static bool UsesUprightBase(ReanimDefinition definition, int timelineFrame)
    {
        ReanimAnimation? clip = null;
        for (var a = 0; a < definition.Animations.Count; a++)
        {
            var candidate = definition.Animations[a];
            if (timelineFrame >= candidate.StartFrame && timelineFrame <= candidate.EndFrame)
            {
                clip = candidate;
                break;
            }
        }
        if (clip is null) return true;
        var name = clip.Name;
        if (name.Equals("anim_death", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Equals("anim_head_enter", StringComparison.OrdinalIgnoreCase))
            return timelineFrame < FirstHeadDownFrame;
        if (name.StartsWith("anim_head_", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    private static ReanimFrame CloneFrame(ReanimFrame source) => new()
    {
        X = source.X, Y = source.Y, Kx = source.Kx, Ky = source.Ky,
        Sx = source.Sx, Sy = source.Sy, F = source.F, A = source.A, Image = source.Image,
    };
}