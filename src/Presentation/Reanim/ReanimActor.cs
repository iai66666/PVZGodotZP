using System;
using System.Collections.Generic;
using Godot;

namespace PVZGodotZP.Presentation.Reanim;

public enum ReanimActorKind
{
    PeaShooter,
    SunFlower,
    WallNut,
    Zombie,
}

/// <summary>
/// High level composite character.  PeaShooter is two instances of the same
/// definition (body=anim_idle, head=anim_head_idle) with the head driven by the
/// body's anim_stem attachment delta; the other three are a single instance.
/// Ordinary Zombie hides the accessory tracks baked into Zombie.reanim.
/// </summary>
public partial class ReanimActor : Node2D
{
    public const string PeaStemTrack = "anim_stem";

    private static readonly string[] ZombieAccessoryTracks =
    {
        "Zombie_flaghand",
        "Zombie_innerarm_screendoor",
        "Zombie_innerarm_screendoor_hand",
        "Zombie_outerarm_screendoor",
        "anim_screendoor",
        "anim_cone",
        "anim_bucket",
        "anim_tongue",
        "Zombie_mustache",
        "Zombie_duckytube",
        "Zombie_whitewater",
        "Zombie_whitewater2",
    };

    public ReanimActorKind Kind { get; private set; }
    public ReanimPlayer? Body { get; private set; }
    public ReanimPlayer? Head { get; private set; }
    public bool IsTwoLayer => Head != null;
    public IReadOnlyList<string> HiddenZombieAccessories => ZombieAccessoryTracks;

    /// <summary>Configure the composite. definitionName overrides the PeaShooter .reanim file
    /// (the shipped PeaShooter.reanim is the Repeater; PeaShooterSingle.reanim is the single pea).</summary>
    public void Configure(ReanimActorKind kind, ReanimAssetLibrary assets, string? peaShooterDefinition = null)
    {
        if (Body != null)
            throw new InvalidOperationException("ReanimActor is already configured");
        Kind = kind;
        switch (kind)
        {
            case ReanimActorKind.PeaShooter:
            {
                // The single PeaShooter is PeaShooterSingle.reanim; PeaShooter.reanim
                // is the Repeater in 1.0.0.1051. A bundle manifest may also map
                // the public name "PeaShooter" to PeaShooterSingle.json, but the
                // default runtime name is explicit here.
                var definition = assets.LoadDefinition(peaShooterDefinition ?? "PeaShooterSingle");
                Body = CreatePlayer(definition, "anim_idle");
                AddChild(Body);
                Head = CreatePlayer(definition, "anim_head_idle");
                AddChild(Head);
                break;
            }
            case ReanimActorKind.SunFlower:
            {
                Body = CreatePlayer(assets.LoadDefinition("SunFlower"), "anim_idle");
                AddChild(Body);
                break;
            }
            case ReanimActorKind.WallNut:
            {
                Body = CreatePlayer(assets.LoadDefinition("Wallnut"), "anim_idle");
                AddChild(Body);
                break;
            }
            case ReanimActorKind.Zombie:
            {
                Body = CreatePlayer(assets.LoadDefinition("Zombie"), "anim_idle");
                AddChild(Body);
                foreach (var track in ZombieAccessoryTracks)
                    Body.HiddenTracks.Add(track);
                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }

        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        Body?.Advance(step);
        Head?.Advance(step);
        UpdateHeadAttachment();
        Body?.QueueRedraw();
        Head?.QueueRedraw();
    }

    public void PlayBody(string animationName, bool loop = true, float speed = 1f) =>
        Body?.Play(animationName, loop, speed);

    public void PlayHead(string animationName, bool loop = true, float speed = 1f) =>
        Head?.Play(animationName, loop, speed);

    /// <summary>Restore the canonical idle for the character kind.</summary>
    public void PlayIdle(float speed = 1f)
    {
        switch (Kind)
        {
            case ReanimActorKind.PeaShooter:
                Body?.Play("anim_idle", true, speed);
                Head?.Play("anim_head_idle", true, speed);
                break;
            default:
                Body?.Play("anim_idle", true, speed);
                break;
        }
    }

    /// <summary>Zombie only: walk in place (reanim anim_walk, frames 44..90).</summary>
    public bool PlayWalk(float speed = 1f)
    {
        if (Kind != ReanimActorKind.Zombie || Body == null)
            return false;
        return Body.TryPlay("anim_walk", true, speed);
    }

    /// <summary>PeaShooter only: play the one-shot anim_shooting on the head layer.</summary>
    public bool PlayShoot(float speed = 1f)
    {
        if (Kind != ReanimActorKind.PeaShooter || Head == null)
            return false;
        return Head.TryPlay("anim_shooting", false, speed);
    }

    public void SetTrackHidden(string trackName, bool hidden)
    {
        SetHiddenOn(Body, trackName, hidden);
        SetHiddenOn(Head, trackName, hidden);
    }

    public void SetTrackVisible(string trackName, bool visible) => SetTrackHidden(trackName, !visible);

    /// <summary>Body track origin in world space, e.g. the anim_stem attachment point.</summary>
    public Vector2 GetBodyTrackPointGlobal(string trackName, Vector2 localOffset = default) =>
        Body?.GetTrackPointGlobal(trackName, localOffset) ?? Vector2.Zero;

    public bool TryGetStemAttachmentPointGlobal(out Vector2 point)
    {
        point = default;
        if (Body == null || !Body.HasTrack(PeaStemTrack))
            return false;
        point = Body.GetTrackPointGlobal(PeaStemTrack);
        return true;
    }

    private void UpdateHeadAttachment()
    {
        if (Head == null || Body == null)
            return;
        Head.OverlayTransform = Body.HasTrack(PeaStemTrack)
            ? Body.GetAttachOverlayTransform(PeaStemTrack)
            : Transform2D.Identity;
    }

    private static ReanimPlayer CreatePlayer(ReanimDefinition definition, string animation)
    {
        var player = new ReanimPlayer
        {
            Name = animation,
            AutoAdvance = false,
        };
        player.Configure(definition, animation);
        return player;
    }

    private static void SetHiddenOn(ReanimPlayer? player, string trackName, bool hidden)
    {
        if (player == null)
            return;
        if (hidden)
            player.HiddenTracks.Add(trackName);
        else
            player.HiddenTracks.Remove(trackName);
    }
}
