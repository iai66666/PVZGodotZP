using System;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Bundle-driven plant layer. Body/head definitions and animations come from
/// BattleAssetManifest (seedId -> reanim/body/head/attach); no level ids here.
/// </summary>
public sealed partial class ManifestPlantActor : Node2D
{
    public ReanimPlayer Body { get; }
    public ReanimPlayer? Head { get; }
    public string HeadIdleAnimation => _headIdle;
    private readonly string _attachment;
    private readonly string _bodyIdle;
    private readonly string _headIdle;

    public ManifestPlantActor(BattlePlantVisualSpec spec, ReanimAssetLibrary library)
    {
        Name = "ManifestPlant";
        Position = new Vector2((float)spec.OffsetX, (float)spec.OffsetY);
        Scale = new Vector2((float)spec.ScaleX, (float)spec.ScaleY);

        var bodyDefinition = library.LoadDefinition(spec.Reanim);
        _bodyIdle = string.IsNullOrWhiteSpace(spec.BodyAnimation) ? "anim_idle" : spec.BodyAnimation;
        Body = CreatePlayer(bodyDefinition, _bodyIdle);
        AddChild(Body);
        foreach (var track in spec.HiddenTracks)
            Body.HiddenTracks.Add(track);

        _attachment = spec.Attachment;
        _headIdle = spec.HeadAnimation;
        if (!string.IsNullOrWhiteSpace(_attachment) && !string.IsNullOrWhiteSpace(_headIdle))
        {
            var headName = string.IsNullOrWhiteSpace(spec.HeadReanim) ? spec.Reanim : spec.HeadReanim;
            var headDefinition = library.LoadDefinition(headName);
            Head = CreatePlayer(headDefinition, _headIdle);
            AddChild(Head);
            foreach (var track in spec.HiddenTracks)
                Head.HiddenTracks.Add(track);
        }

        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        Body.Advance(step);
        Head?.Advance(step);
        if (Head != null && !string.IsNullOrWhiteSpace(_attachment))
            Head.OverlayTransform = Body.GetAttachOverlayTransform(_attachment);
        Body.QueueRedraw();
        Head?.QueueRedraw();
    }

    public void PlayIdle(float speed = 1f)
    {
        Body.TryPlay(_bodyIdle, true, speed);
        Head?.TryPlay(_headIdle, true, speed);
    }

    public void PlayBody(string animation, bool loop = true, float speed = 1f) =>
        Body.Play(animation, loop, speed);

    public bool PlayShoot(float speed = 1.35f) =>
        Head?.TryPlay("anim_shooting", false, speed)
        ?? Body.TryPlay("anim_shooting", false, speed);

    /// <summary>
    /// Real muzzle point from the head reanimation's mouth marker (world space,
    /// including the body anim_stem overlay). Null means the reanim was not
    /// usable; callers must not substitute a fixed pixel offset.
    /// </summary>
    public Vector2? GetMuzzleGlobal()
    {
        var player = Head ?? Body;
        foreach (var marker in new[] { "idle_mouth", "anim_head_idle", "anim_shooting" })
            if (player.HasTrack(marker))
                return player.GetTrackPointGlobal(marker);
        return null;
    }

    public bool BodyFinished => Body.IsFinished;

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
}

/// <summary>
/// Bundle-driven zombie layer. The body reanim/animation set and hidden/visible
/// accessory tracks come from the manifest. Flag zombies also get a companion
/// FlagPole attached to the body's flaghand track, drawn behind the body.
/// Pole vaulters use the separate Zombie_polevaulter definition and anim_run/jump.
/// </summary>
public sealed partial class ManifestZombieActor : Node2D
{
    private const string PaperTrack = "Zombie_paper_paper";
    public ReanimPlayer Body { get; }
    public ReanimDefinition BodyDefinition { get; }
    private readonly BattleZombieVisualSpec _spec;
    private readonly bool _pole;
    private ReanimPlayer? _companion;
    private string _companionAttach = string.Empty;
    private bool _walkPhaseControlled;

    public ManifestZombieActor(BattleZombieVisualSpec spec, ReanimAssetLibrary library, bool pole)
    {
        Name = "ManifestZombie";
        Position = new Vector2((float)spec.OffsetX, (float)spec.OffsetY);
        Scale = new Vector2((float)spec.ScaleX, (float)spec.ScaleY);
        _spec = spec;
        _pole = pole;

        if (spec.FlagCompanion is { } companion)
        {
            var companionDefinition = library.LoadDefinition(companion.Reanim);
            _companion = new ReanimPlayer
            {
                Name = "FlagCompanion",
                AutoAdvance = false,
                ZIndex = -1,
            };
            AddChild(_companion);
            var companionAnimation = companionDefinition.FindAnimation(companion.Animation)?.Name
                                     ?? companionDefinition.FirstAnimation?.Name
                                     ?? "anim_all";
            _companion.Configure(companionDefinition, companionAnimation);
            _companion.SeekNormalized(0f);
            _companionAttach = companion.AttachTrack;
        }

        var bodyDefinition = library.LoadDefinition(spec.Reanim);
        BodyDefinition = bodyDefinition;
        Body = new ReanimPlayer
        {
            Name = "Body",
            AutoAdvance = false,
        };
        AddChild(Body);
        Body.Configure(bodyDefinition, string.IsNullOrWhiteSpace(spec.WalkAnimation) ? "anim_walk" : spec.WalkAnimation);
        foreach (var track in spec.HiddenTracks)
            Body.HiddenTracks.Add(track);
        foreach (var track in spec.VisibleTracks)
            Body.HiddenTracks.Remove(track);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        if (!_walkPhaseControlled)
            Body.Advance(step);
        _companion?.Advance(step);
        if (_companion != null && !string.IsNullOrWhiteSpace(_companionAttach))
            _companion.OverlayTransform = Body.GetAttachOverlayTransform(_companionAttach);
        Body.QueueRedraw();
        _companion?.QueueRedraw();
    }

    public void PlayWalk()
    {
        _walkPhaseControlled = false;
        if (_pole && Body.TryPlay("anim_run", true))
            return;
        Body.TryPlay(_spec.WalkAnimation, true);
    }

    public void PlayJump()
    {
        if (_pole)
            Body.TryPlay("anim_jump", false);
    }

    public void PlayEat()
    {
        _walkPhaseControlled = false;
        Body.TryPlay(_spec.EatAnimation, true);
    }

    public void PlayDeath()
    {
        _walkPhaseControlled = false;
        Body.TryPlay(_spec.DeathAnimation, false);
    }

    public void SeekWalkPhase(float normalized)
    {
        _walkPhaseControlled = true;
        Body.AutoAdvance = false;
        Body.SeekNormalized(Math.Clamp(normalized, 0f, 0.9999f));
    }

    public bool HasGroundTrack => BodyDefinition.FindTrack("_ground") != null;
    public bool HasPaper => _spec.PaperAnimations != null;

    public void SetPaperVisible(bool visible)
    {
        if (visible)
            Body.HiddenTracks.Remove(PaperTrack);
        else
            Body.HiddenTracks.Add(PaperTrack);
    }

    public void PlayPaperGasp()
    {
        _walkPhaseControlled = false;
        var animation = _spec.PaperAnimations?.Gasp ?? "anim_gasp";
        if (Body.TryPlay(animation, false))
            return;
        Body.TryPlay(_spec.DeathAnimation, false);
    }

    public void PlayWalkNoPaper()
    {
        _walkPhaseControlled = false;
        Body.TryPlay(_spec.PaperAnimations?.WalkNoPaper ?? _spec.WalkAnimation, true);
    }

    public void PlayEatNoPaper()
    {
        _walkPhaseControlled = false;
        Body.TryPlay(_spec.PaperAnimations?.EatNoPaper ?? _spec.EatAnimation, true);
    }
}
