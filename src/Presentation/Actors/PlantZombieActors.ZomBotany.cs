using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// v1.0.21 ZomBotany plant-head zombie presentation (Z_27..Z_32).
/// Zombie::ZombieInitialize 712-856: a second reanimation (PeaShooterSingle / Wallnut /
/// Jalapeno / GatlingPea / Squash / Tallnut) is attached to the body track anim_head1 or
/// Zombie_body with ScaleRotateTransformMatrix(offsetX, offsetY, rotation, scaleX, scaleY);
/// the body head tracks were hidden/blanked, the head plays idle/shoot clips, cracked helmet
/// stages (TakeHelmDamage 7786-7805) override the head image, DropHead removes the special
/// head without a limb particle (3532-3536), and the Squash head detaches for its jump
/// (UpdateZombieSquashHead 2490-2614). All numbers come from ActorDefinition.ZomBotany.
/// </summary>
public sealed partial class ZombieActor
{
    private ReanimPlayer? _zomHead;
    private bool _zomHeadDetached;
    private bool _zomHeadGone;
    private bool _zomHeadShooting;
    private bool _zomHeadWasShooting;
    private int _zomCrackedStage = -1;
    private int _zomSquashLaunchSerial = -1;
    private int _zomSquashJumpDownSerial = -1;
    private bool _zomSquashHeadRemoved;
    private float _zomHeadRateFps = 15f;
    private float _zomHeadBaseFps = 12f;

    /// <summary>Called from ApplyVisualStateCore after ApplyChillColor and before every frozen /
    /// death / immediate-removal early return: copies body tint/additive/alpha to the attached
    /// head, applies the mAnimRate=0 immobilize / burn hold, and performs DropHead's special-head
    /// removal for plant-head zombies.</summary>
    public void SyncZomBotanyAppearance()
    {
        var spec = State.Definition.ZomBotany;
        if (spec is null)
            return;
        // Previews / AI-disabled street zombies return before ApplyZomBotanyVisual, but they still
        // show the plant head: create it here so the body's hidden head tracks never leave a
        // headless preview (original Initialize attaches the head for off-board zombies too).
        if (_zomHead is null && !_zomHeadGone)
            EnsureZomBotanyHead(spec);
        if (_zomHead is not null && GodotObject.IsInstanceValid(_zomHead))
        {
            var body = Sprite?.Body;
            if (body is not null)
            {
                _zomHead.Tint = body.Tint;
                _zomHead.SetExtraAdditiveColor(body.ExtraAdditiveColor);
                _zomHead.Opacity = body.Opacity;
            }
            if (!_zomHeadDetached)
            {
                // ApplyButter 8553-8557 / ApplyBurn 8715-8720 set the special head rate 0;
                // RemoveButter 8501-8516 restores 35fps (shooting pea) / 38fps (shooting gatling) / 15fps.
                var frozen = State.ButteredCounter > 0 || State.IceTrapTicks > 0 || State.IsBurnedPhase ||
                             State.Phase is ActorPhase.Dying or ActorPhase.Dead;
                _zomHead.Speed = frozen ? 0f : _zomHeadRateFps / MathF.Max(0.001f, _zomHeadBaseFps);
                // Attachment overlay tracks the body anim each sync (base pose = global frame 0).
                if (body is not null)
                    _zomHead.OverlayTransform = body.GetAttachOverlayTransform(spec.AttachTrack, spec.AttachBaseFrame)
                        * ZomAttachOffsetMatrix(spec);
            }
        }
        // Zombie::DropHead 3529-3536: IsZombotany removes the special head reanimation and returns
        // WITHOUT spawning PARTICLE_ZOMBIE_HEAD. The body tracks are hidden by ApplyHeadDrop.
        // EXCEPTION: the Squash head launch sets mHasHead=false (UpdateZombieSquashHead 2496-2497)
        // without DropHead; that head detaches and keeps jumping (ApplyZomBotanyVisual owns its
        // removal when the fall completes).
        var squashComp = State.GetComponent<ZomBotanySquashComponent>();
        var squashHeadJumping = squashComp is { Launched: true, HeadRemoved: false };
        if (State.HeadDropped && !_zomHeadGone && !squashHeadJumping)
        {
            _zomHeadGone = true;
            RemoveZomHead(State.Definition.ZomBotany);
        }
    }

    private static Transform2D ZomAttachOffsetMatrix(ZomBotanyVisualDefinition spec)
    {
        // PvzpScaleRotateTransformMatrix(x, y, rad, sx, sy): m00=cos*sx, m10=-sin*sx, m01=sin*sy, m11=cos*sy.
        var cos = MathF.Cos(spec.Rotation);
        var sin = MathF.Sin(spec.Rotation);
        return new Transform2D(
            new Vector2(cos * spec.ScaleX, -sin * spec.ScaleX),
            new Vector2(sin * spec.ScaleY, cos * spec.ScaleY),
            new Vector2(spec.OffsetX, spec.OffsetY));
    }

    private void EnsureZomBotanyHead(ZomBotanyVisualDefinition spec)
    {
        if (_zomHead is not null || _zomHeadGone)
            return;
        if (Sprite?.Body is not { } body || string.IsNullOrWhiteSpace(spec.HeadReanim) ||
            string.IsNullOrWhiteSpace(spec.AttachTrack) || !body.HasTrack(spec.AttachTrack))
            return;
        var headDef = Assets.LoadDefinition(spec.HeadReanim);
        if (headDef is null)
        {
            GD.PushWarning($"ZOMBOTANY head reanim '{spec.HeadReanim}' missing for {State.ActorId.Value}");
            return;
        }
        // Cracked helmet textures (TakeHelmDamage SetImageOverride) are not in the plant reanim's
        // stock images map; register them as aliases on the head definition before the first draw.
        for (var i = 0; i < spec.CrackedStages.Count; i++)
        {
            var stage = spec.CrackedStages[i];
            if (string.IsNullOrWhiteSpace(stage.ImageSymbol) || string.IsNullOrWhiteSpace(stage.ImageFile))
                continue;
            if (headDef.GetTexture(stage.ImageSymbol) is null)
                Assets.RegisterImageAlias(headDef, stage.ImageSymbol, stage.ImageFile);
        }
        _zomHeadBaseFps = headDef.Fps;
        var head = new ReanimPlayer { Name = "ZomBotanyHead", AutoAdvance = true, ZIndex = 0 };
        var idle = headDef.FindAnimation(spec.IdleAnimation)?.Name ?? headDef.FirstAnimation?.Name;
        if (idle is null)
        {
            GD.PushWarning($"ZOMBOTANY head reanim '{spec.HeadReanim}' has no animation for {State.ActorId.Value}");
            return;
        }
        head.Configure(headDef, idle, loop: true, speed: spec.IdleRateFps / MathF.Max(0.001f, headDef.Fps));
        if (!body.AttachInline(head, spec.AttachTrack))
        {
            head.QueueFree();
            return;
        }
        Sprite.AddChild(head);
        // 1051 Zombie.cpp 722-725 / 816-819 / 842-845: the body's anim_head1 track keeps its
        // attachment anchor but its image is overridden with IMAGE_BLANK. Model that invisible
        // cel as a runtime hide of the host track only (the inline plant head still renders at
        // that track). Data hiddenTracks deliberately does NOT list anim_head1 for these heads.
        for (var i = 0; i < spec.BlankBodyTracks.Count; i++)
            if (!string.IsNullOrWhiteSpace(spec.BlankBodyTracks[i]))
                body.HiddenTracks.Add(spec.BlankBodyTracks[i]);
        head.OverlayTransform = body.GetAttachOverlayTransform(spec.AttachTrack, spec.AttachBaseFrame)
            * ZomAttachOffsetMatrix(spec);
        _zomHead = head;
        _zomHeadDetached = false;
        _zomHeadShooting = false;
        _zomHeadWasShooting = false;
        _zomCrackedStage = -1;
        _zomHeadRateFps = spec.IdleRateFps;
        _zomHead.Tint = body.Tint;
        _zomHead.SetExtraAdditiveColor(body.ExtraAdditiveColor);
    }

    private void RemoveZomHead(ZomBotanyVisualDefinition? spec)
    {
        _ = spec;
        if (_zomHead is null)
            return;
        if (GodotObject.IsInstanceValid(_zomHead))
        {
            if (!_zomHeadDetached && Sprite?.Body is { } body)
                body.DetachInline(_zomHead);
            _zomHead.Visible = false;
            _zomHead.QueueFree();
        }
        _zomHead = null;
    }

    /// <summary>
    /// Hook from ApplyVisualStateCore (before the generic Phase switch). Returns true when this
    /// call fully owns the body clip (detached Squash head: body holds anim_idle@12fps while the
    /// walker is blocked). Otherwise returns false so the shared walker/eat/death seeks still run.
    /// </summary>
    private bool ApplyZomBotanyVisual(ZomBotanyVisualDefinition spec)
    {
        if (Sprite?.Body is not { } body)
            return false;
        EnsureZomBotanyHead(spec);
        if (_zomHead is null || !GodotObject.IsInstanceValid(_zomHead))
            return false;
        if (_zomHeadGone)
            return false;

        // ---- cracked Wallnut/Tallnut head (TakeHelmDamage 7786-7805) ----
        if (spec.CrackedStages.Count > 0)
        {
            var max = State.HelmetMaxHealth;
            var hp = State.HelmetHealth;
            var stage = 0;
            if (max > 0 && hp > 0)
            {
                for (var i = 0; i < spec.CrackedStages.Count; i++)
                {
                    var candidate = spec.CrackedStages[i];
                    var den = Math.Max(1, candidate.HealthBelowDenominator);
                    // Original GetHelmDamageIndex integer thresholds: mHelmHealth < mHelmMaxHealth*num/den.
                    if (hp < max * candidate.HealthBelowNumerator / den && candidate.DamageIndex > stage)
                        stage = candidate.DamageIndex;
                }
            }
            if (stage != _zomCrackedStage)
            {
                _zomCrackedStage = stage;
                for (var i = 0; i < spec.CrackedStages.Count; i++)
                {
                    var candidate = spec.CrackedStages[i];
                    if (candidate.DamageIndex != stage)
                        continue;
                    var track = !string.IsNullOrWhiteSpace(candidate.Track) ? candidate.Track
                        : !string.IsNullOrWhiteSpace(spec.IdleAnimation) ? spec.IdleAnimation : "anim_idle";
                    if (!string.IsNullOrWhiteSpace(candidate.ImageSymbol))
                        _zomHead.SetTrackImageOverride(track, candidate.ImageSymbol);
                    break;
                }
            }
        }

        // ---- Pea / Gatling head shoot + idle clips ----
        var shooter = State.GetComponent<ZomBotanyShooterComponent>();
        if (shooter is not null && !string.IsNullOrWhiteSpace(spec.ShootAnimation))
        {
            _zomHeadWasShooting = _zomHeadShooting;
            _zomHeadShooting = shooter.Shooting;
            if (shooter.Shooting && !_zomHeadWasShooting)
            {
                // UpdateZombiePeaHead 2329-2332 / Gatling 2450-2454: anim_shooting ONCE_AND_HOLD at
                // 35 / 38 fps; UpdateZombieGatlingHead 2506-2511: back to anim_head_idle ONCE_AND_HOLD 15fps.
                _zomHeadRateFps = spec.ShootRateFps;
                if (_zomHead.Definition?.FindAnimation(spec.ShootAnimation) is not null)
                    _zomHead.Play(spec.ShootAnimation, loop: false, speed: spec.ShootRateFps / MathF.Max(0.001f, _zomHeadBaseFps));
            }
            else if (!shooter.Shooting && _zomHeadWasShooting)
            {
                _zomHeadRateFps = spec.IdleRateFps;
                if (_zomHead.Definition?.FindAnimation(spec.IdleAnimation) is not null)
                    _zomHead.Play(spec.IdleAnimation, loop: false, speed: spec.IdleRateFps / MathF.Max(0.001f, _zomHeadBaseFps));
            }
        }

        // ---- Squash head launch / jumpup / jumpdown / removal ----
        var squash = State.GetComponent<ZomBotanySquashComponent>();
        if (squash is not null && !string.IsNullOrWhiteSpace(spec.JumpUpAnimation) && squash.Launched)
        {
            if (_zomSquashLaunchSerial != squash.LaunchSerial)
            {
                _zomSquashLaunchSerial = squash.LaunchSerial;
                // Launch and jump-down counters both start at 0; sync now so the first launch tick
                // does not immediately fire the jump-down clip before the 95-tick rise completes.
                _zomSquashJumpDownSerial = squash.JumpDownSerial;
                // UpdateZombieSquashHead 2494-2511: body PlayZombieReanim("anim_idle", LOOP, 20, 12f);
                // head detached from anim_head1, ".SetPosition(mPosX+6, mPosY-21)", anim_jumpup
                // ONCE_AND_HOLD 24fps, OverrideScale(0.75), mOverlayMatrix.m10=0 (no rotation).
                body.DetachInline(_zomHead);
                _zomHeadDetached = true;
                _zomHead.OverlayTransform = Transform2D.Identity;
                _zomHead.Rotation = 0f;
                _zomHead.Scale = new Vector2(0.75f, 0.75f);
                _zomHead.ZIndex = 1;
                if (Sprite.GetChildCount() > 0)
                    Sprite.MoveChild(_zomHead, Sprite.GetChildCount() - 1);
                if (_zomHead.Definition?.FindAnimation(spec.JumpUpAnimation) is not null)
                    _zomHead.Play(spec.JumpUpAnimation, loop: false, speed: spec.JumpUpRateFps / MathF.Max(0.001f, _zomHeadBaseFps));
                _zomHeadRateFps = spec.JumpUpRateFps;
                Sprite.EndWalkSeek();
                var bodyFps = MathF.Max(0.001f, body.Definition?.Fps ?? 12f);
                Sprite.PlayBody(spec.IdleAnimation, loop: true, speed: 12f / bodyFps, force: true);
            }
            if (squash.JumpDownSerial != _zomSquashJumpDownSerial)
            {
                _zomSquashJumpDownSerial = squash.JumpDownSerial;
                if (_zomHead.Definition?.FindAnimation(spec.JumpDownAnimation) is not null)
                    _zomHead.Play(spec.JumpDownAnimation, loop: false, speed: spec.JumpDownRateFps / MathF.Max(0.001f, _zomHeadBaseFps));
                _zomHeadRateFps = spec.JumpDownRateFps;
            }
            if (_zomHeadDetached)
            {
                // Head position is the source stage-space (mPosX+aPosX+6, mPosY+aPosY-21).
                _zomHead.Position = new Vector2(
                    squash.HeadWorldX - State.X - Sprite.Position.X,
                    squash.HeadWorldY - State.Y - Sprite.Position.Y);
                if (squash.HeadRemoved && !_zomSquashHeadRemoved)
                {
                    _zomSquashHeadRemoved = true;
                    _zomHead.Visible = false;
                }
                return true;
            }
        }

        return false;
    }
}
