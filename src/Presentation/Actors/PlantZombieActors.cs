using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>Plant actor. Animation selection is data-driven; there are no per-plant view classes.</summary>
public sealed partial class PlantActor : Actor
{
    private bool _riseStarted;
    private bool _armed;
    private bool _sleeping;

    protected override ActorSprite CreateSprite() => new ReanimActorSprite();

    protected override void OnBound() => Sprite?.PlayIdle();

    public override void ApplyVisualState()
    {
        if (Sprite is null)
            return;

        // Plant::Die (GOTY Plant.cpp:4932-4965): mDead=true and RemoveEffects(); there is
        // no death animation, no corpse clip and no fade. ActorSimulation sets
        // RemoveRequested on the lethal chew tick, so hide immediately and never draw
        // the legacy idle corpse while waiting for the bridge to free the handle.
        if (!State.IsAlive || State.RemoveRequested ||
            State.Phase is ActorPhase.Dying or ActorPhase.Dead)
        {
            Sprite.SetShadowVisible(false);
            Sprite.Visible = false;
            return;
        }

        // Plant::UpdateReanimColor (GOTY Plant.cpp:2701-2706): mEatenFlashCountdown>0
        // adds a second additive pass with gray = clamp(mEatenFlashCountdown*3, 0, 255).
        var flashGray = State.EatenFlashCountdown > 0
            ? Mathf.Clamp(State.EatenFlashCountdown * 3f, 0f, 255f) / 255f
            : 0f;
        Sprite.SetExtraAdditive(flashGray);

        var id = State.Definition.LegacyId;
        if (State.Sleeping)
        {
            if (!Sprite.PlayBody("anim_sleep", true, force: !_sleeping))
                Sprite.PlayIdle();
            _sleeping = true;
            return;
        }

        _sleeping = false;
        switch (id)
        {
            case "POTATO_MINE":
                if (State.State == 0)
                {
                    if (!_riseStarted)
                    {
                        _riseStarted = Sprite.PlayBody("anim_rise", false, force: true);
                        if (!_riseStarted)
                            Sprite.PlayIdle();
                    }
                }
                else if (!_armed)
                {
                    _armed = Sprite.PlayBody("anim_armed", true, force: true);
                }

                break;
            case "CHOMPER":
            {
                var animation = State.State switch
                {
                    1 => "anim_bite",
                    2 => "anim_chew",
                    _ => "anim_idle",
                };
                Sprite.PlayBody(animation, true);
                break;
            }
            default:
                Sprite.PlayIdle();
                break;
        }
    }

    public override void OnShot()
    {
        if (State.Definition.Shoot is null)
            Sprite?.PlayShoot();
    }

    // The shooter path now seeks anim_shooting to the exact FireFrame; only the
    // legacy/data-only path falls back to restarting the shoot animation on the event.
}

/// <summary>Zombie actor. Walk/eat/death/vault and tongue variant are all state-driven.</summary>
public sealed partial class ZombieActor : Actor
{
    private bool _paperBroken;
    private bool _vaulting;
    private bool _gasping;
    private double _gaspSeconds;
    private bool _armDropVisualApplied;
    private bool _headDropVisualApplied;
    private bool _flagDropVisualApplied;
    // Companion clock hand-off: normal Actor.Tick steps advance the flag in OnSimulationTick.
    // House-entry (LevelScene.UpdateHouseEntryZombie) freezes Bridge.Tick and only updates
    // State.WalkLocalFrame then calls SyncVisualFrame; detecting that gait change here keeps
    // the attached flag waving on the winner zombie without advancing twice in normal ticks.
    private float _lastCompanionGaitFrame = float.NaN;
    private bool _companionAdvancedInVisualSync;
    // ReanimPlayer.PlaySerial of the idle seek we applied. The preview spawn path calls
    // Sprite.PlayBody(request.IdleAnimation, force: true) after Bind; when that (or any
    // other forced replay) resets the body, the next sync restores the chosen variant,
    // its rate and the original random start instead of staying at anim_idle/frame 0.
    private long _idlePlaySerial = -1;
    private readonly List<LimbParticleNode> _limbParticles = new();
    // The original particle system uses its own rand() stream, not the board/wave MT
    // stream. A local deterministic stream keeps limb visuals from shifting wave RNG.
    private readonly Mt19937 _limbRng = new(0x9E3779B9u);

    public IReadOnlyList<LimbParticleNode> LimbParticles => _limbParticles;

    protected override ActorSprite CreateSprite() => new ReanimActorSprite();

    protected override void OnBound()
    {
        _limbRng.Seed(unchecked((uint)State.Handle * 2654435761u + (uint)(State.Row + 2) * 97u));
        if (State.IsPreview || !State.AiEnabled)
            ApplyIdleVariant();
        else
            Sprite?.PlayWalk();
    }

    public override void _Process(double delta)
    {
        if (_gasping)
        {
            _gaspSeconds -= delta;
            if (_gaspSeconds <= 0d)
                _gasping = false;
        }

        base._Process(delta);
    }

    public override void ApplyVisualState()
    {
        if (Sprite is null)
            return;

        // The simulation sets these state flags; the actual particle must be spawned from
        // the current reanim track pose, so it happens on the next visual sync. Reading the
        // state (rather than only the scene event) also keeps preview/headless paths exact.
        // Normal damage thresholds drop Arm then Head (UpdateDamageStates); UpdateMowered
        // calls DropHead then DropArm at the end of the mower squash.
        // FLAG_ZOMBIE DropFlag fires from DropHead (same tick as head loss) and at the
        // start of MowDown (before the squash overlay); after it the companion flag is gone
        // and the normal inner-arm tracks are restored.
        if (State.FlagDropped && !_flagDropVisualApplied)
        {
            _flagDropVisualApplied = true;
            ApplyFlagDrop();
        }

        AdvanceCompanionOnExternalGait();

        if (State.MowerSquashStarted)
        {
            if (State.HeadDropped && !_headDropVisualApplied)
            {
                _headDropVisualApplied = true;
                ApplyHeadDrop();
            }
            if (State.ArmDropped && !_armDropVisualApplied)
            {
                _armDropVisualApplied = true;
                ApplyArmDrop();
            }
        }
        else
        {
            if (State.ArmDropped && !_armDropVisualApplied)
            {
                _armDropVisualApplied = true;
                ApplyArmDrop();
            }
            if (State.HeadDropped && !_headDropVisualApplied)
            {
                _headDropVisualApplied = true;
                ApplyHeadDrop();
            }
        }

        if (State.IsPreview || !State.AiEnabled)
        {
            ApplyIdleVariant();
            return;
        }

        if (State.Phase is ActorPhase.Dying or ActorPhase.Dead)
        {
            Sprite.EndWalkSeek();
            if (State.MowerSquashStarted && State.Definition.MowerSquash is { } mowerSquash)
            {
                // Zombie::MowDown → PHASE_ZOMBIE_MOWERED: the body is tipped back and
                // flattened by the LawnMoweredZombie locator overlay. Never combined with
                // anim_death / corpse fade. The overlay is non-attachment: EffectSystem::Update
                // + Zombie::UpdateReanim update it twice per tick (2 calls/tick); T+1..T+50 =
                // 100 calls, the 101st at the start of T+51 sets loopCount=1 and the same
                // tick's UpdateMowered drops MOWERED head/arm and DieWithLoot removes the actor.
                Sprite.SetDeathAlpha(1f);
                Sprite.SeekMowerSquashFrame(mowerSquash, State.MowerSquashFrame, State.WalkLocalFrame);
                return;
            }
            if (State.Definition.Death is not null && State.DeathStarted)
            {
                // PLAY_ONCE_AND_HOLD, driven by the 100 Hz DeathTicks cursor: the same
                // source frame at 30/60/144 render FPS. DeathRateFps sets mAnimRate and
                // SeekDeathFrame does the 20-tick eating -> death StartBlend transition.
                Sprite.SeekDeathFrame(State.DeathAnimation, State.DeathAnimationFrame, State.DeathRateFps);
                Sprite.SetDeathAlpha(State.CorpseAlpha);
            }
            else
            {
                Sprite.PlayDeath();
            }
            return;
        }

        if (_gasping)
            return;

        switch (State.Phase)
        {
            case ActorPhase.Attacking:
                Sprite.EndWalkSeek();
                if (_paperBroken)
                    Sprite.PlayEatNoPaper();
                else
                {
                    // Zombie::UpdateAnimSpeed 0x52F050: eating Z_01 uses 36fps (3x the
                    // clip's stored 12fps). The walker advances normalized mAnimTime on
                    // the fixed 100Hz tick; render FPS only samples that cursor.
                    var eatRate = State.Definition.EatAnimationRateFps;
                    var fps = Sprite.BodyDefinition?.Fps ?? 12f;
                    var eatSpeed = eatRate / Mathf.Max(0.001f, fps);
                    if (State.Definition.Reanim is not { EatFrameCount: > 0 } ||
                        !Sprite.SeekEatFrame(State.EatAnimTime, eatSpeed))
                        Sprite.PlayEat(eatSpeed);
                }
                break;
            case ActorPhase.Vaulting:
                Sprite.EndWalkSeek();
                if (!_vaulting)
                {
                    _vaulting = true;
                    if (!Sprite.PlayBody("anim_jump", false, force: true))
                        Sprite.PlayWalk();
                }

                break;
            default:
                _vaulting = false;
                if (State.GaitDriven && State.Definition.Walk is { } walk)
                {
                    Sprite.SeekWalkFrame(State.WalkAnimation, State.WalkLocalFrame);
                    break;
                }
                Sprite.EndWalkSeek();
                if (_paperBroken)
                    Sprite.PlayWalkNoPaper();
                else
                    Sprite.PlayWalk();
                break;
        }
    }

    private void ApplyIdleVariant()
    {
        if (Sprite is null)
            return;
        Sprite.EndWalkSeek();
        EnsureIdle();
        if (!State.IdleChosen)
        {
            Sprite.PlayIdle();
            return;
        }

        var fps = Sprite.BodyDefinition?.Fps ?? 12f;
        var speed = State.IdleRateFps / Math.Max(0.001f, fps);
        var body = Sprite.Body;
        var needsSeek = !State.IdleSeeked || body is null
            || _idlePlaySerial != body.PlaySerial
            || !string.Equals(body.CurrentAnimation?.Name, State.IdleAnimation, StringComparison.Ordinal)
            || Math.Abs(body.Speed - speed) > 0.0001f;
        if (needsSeek)
        {
            Sprite.PlayBodyNormalized(State.IdleAnimation, State.IdleStartNormalized, speed);
            State.IdleSeeked = true;
            _idlePlaySerial = Sprite.Body?.PlaySerial ?? -1;
        }
    }

    public override void OnShieldBroken()
    {
        if (_paperBroken)
            return;
        _paperBroken = true;
        _gasping = true;
        _gaspSeconds = 0.4d; // presentation-only bridge; original newspaper gasp timing TODO
        Sprite?.SetPaperVisible(false);
        Sprite?.PlayPaperGasp();
    }

    protected override void OnSimulationTick()
    {
        // Zombie_FlagPole is an attached reanimation updated once per board tick by
        // Reanimation::Update (15 fps over its 13 frames; see companion.rateFps).
        // Advancing here, never from render delta, makes equal board ticks identical at
        // 30/60/144 FPS. DropFlag hides the companion and stops this.
        if (Sprite?.Companion is { Visible: true, IsFrozen: false } companion)
        {
            if (_companionAdvancedInVisualSync)
                _companionAdvancedInVisualSync = false; // already stepped by this tick's visual sync
            else
                companion.Advance(0.01f);
        }
        else
        {
            _companionAdvancedInVisualSync = false;
        }

        for (var i = _limbParticles.Count - 1; i >= 0; i--)
        {
            var particle = _limbParticles[i];
            if (!GodotObject.IsInstanceValid(particle) || particle.IsQueuedForDeletion())
            {
                _limbParticles.RemoveAt(i);
                continue;
            }
            if (particle.Finished)
            {
                particle.QueueFree();
                _limbParticles.RemoveAt(i);
                continue;
            }
            if (!particle.ManualStep)
                continue; // mower drop particles follow Host.Tick on their own
            particle.StepTick();
        }
    }

    private void ApplyArmDrop()
    {
        if (Sprite is null || State.Definition.DamageStates is not { } damageStates)
            return;

        Sprite.HideTracks(damageStates.ArmHideTracks);
        if (!string.IsNullOrWhiteSpace(damageStates.ArmUpperTrack) &&
            !string.IsNullOrWhiteSpace(damageStates.ArmUpperImage))
            Sprite.SetTrackImageOverride(damageStates.ArmUpperTrack, damageStates.ArmUpperImage);
        // Zombie::SetupReanimForLostArm ZOMBIE_FLAG branch: the attached flag stays in
        // hand but its brain-flag cel is swapped to the torn IMAGE_REANIM_ZOMBIE_FLAG3.
        if (!State.FlagDropped)
            Sprite.ApplyCompanionArmDropImage();

        var mowerDrop = State.MowerSquashStarted;
        var particle = mowerDrop
            ? State.Definition.MowerSquash?.ArmParticle ?? damageStates.ArmParticle
            : damageStates.ArmParticle;
        SpawnLimbParticle(particle, damageStates.ArmTrack, new Vector2(45f, -37f), tickDriven: mowerDrop);
    }

    private void ApplyHeadDrop()
    {
        if (Sprite is null || State.Definition.DamageStates is not { } damageStates)
            return;

        // DropHead hides anim_head/anim_hair/anim_tongue for good. The variant sync runs
        // before ApplyVisualState on every frame, so a non-locked hide would be undone by
        // SetVariant(true) on the very next sync and the tongue would pop back on.
        Sprite.HideTracksWithPrefixLocked(damageStates.HeadHidePrefixes);
        var mowerDrop = State.MowerSquashStarted;
        var particle = mowerDrop
            ? State.Definition.MowerSquash?.HeadParticle ?? damageStates.HeadParticle
            : damageStates.HeadParticle;
        SpawnLimbParticle(particle, damageStates.HeadTrack, new Vector2(11f, -75f), tickDriven: mowerDrop);
    }

    /// <summary>
    /// Zombie::DropFlag: RemoveReanimation(flag), show anim_innerarm*, hide the flag hand
    /// tracks, then AddPvzpParticle(track centre + (6,-45), mRenderOrder+1, ZombieFlag).
    /// </summary>
    private void AdvanceCompanionOnExternalGait()
    {
        if (Sprite?.Companion is not { Visible: true, IsFrozen: false } companion ||
            !State.GaitDriven || State.Definition.Walk is not { } walk)
            return;
        var frame = State.WalkLocalFrame;
        if (!float.IsNaN(_lastCompanionGaitFrame) &&
            Math.Abs(frame - _lastCompanionGaitFrame) > 0.0001f)
        {
            var ticks = 1;
            if (_companionAdvancedInVisualSync)
            {
                // Two visual syncs without an OnSimulationTick hand-off: the owner (house-entry
                // cutscene) owns the gait cursor directly. At 30/60 FPS several 100 Hz cutscene
                // ticks can elapse per rendered frame, so recover the tick count from the
                // gait cursor delta (normal battle ticks always hand off via OnSimulationTick).
                var span = walk.FrameCount - 1f;
                var step = State.WalkRateFps / 100f * (span / walk.FrameCount);
                if (step > 1e-5f && span > 0f)
                {
                    var delta = frame - _lastCompanionGaitFrame;
                    if (delta < 0f)
                        delta += span;
                    ticks = Math.Clamp((int)MathF.Round(delta / step), 1, 12);
                }
            }
            for (var i = 0; i < ticks; i++)
                companion.Advance(0.01f);
            _companionAdvancedInVisualSync = true;
        }
        _lastCompanionGaitFrame = frame;
    }

    private void ApplyFlagDrop()
    {
        if (Sprite is null || State.Definition.Reanim?.Companion is not { Drop: { } drop } companion)
            return;
        Sprite.SetCompanionVisible(false);
        Sprite.HideTracks(drop.HideTracks);
        Sprite.ShowTracksWithPrefix(drop.ShowTrackPrefixes);
        var track = string.IsNullOrWhiteSpace(companion.AttachTrack) ? "Zombie_flaghand" : companion.AttachTrack;
        // AddPvzpParticle immediately runs UpdateParticle once on creation, then the app
        // particle system owns it: it survives DieWithLoot and advances once per board tick
        // (tick-driven, like the mower drops), independent of render FPS.
        SpawnLimbParticle(drop.Particle, track, Vector2.Zero, tickDriven: true,
            worldOffset: new Vector2(drop.OffsetX, drop.OffsetY));
    }

    private void SpawnLimbParticle(LimbParticleDefinition? spec, string track, Vector2 fallback,
        bool tickDriven = false, Vector2? worldOffset = null)
    {
        if (spec is null || Sprite is null)
            return;
        var texture = LimbParticleTextures.Load(spec.Image, Assets);
        if (texture is null)
        {
            GD.PushWarning($"ZOMBIE limb particle texture missing: {spec.Image}");
            return;
        }

        var local = fallback;
        // Original GetTrackPosition returns GetTrackMatrix().translation, which includes the
        // track image's half-cel pivot: the particle starts at the visible part's centre
        // (under the mower overlay for UpdateMowered's DropHead/DropArm), not its top-left.
        if (Sprite.Body is { } body && !string.IsNullOrWhiteSpace(track) && body.HasTrack(track))
            local = body.GetTrackCenterLocal(track);

        var world = IsInsideTree() && Sprite.IsInsideTree()
            ? Sprite.ToGlobal(local)
            : new Vector2(State.X, State.Y) + Sprite.Position + local;
        if (worldOffset is { } offset)
            world += offset;

        var node = new LimbParticleNode
        {
            Name = $"LimbParticle_{track}",
            ManualStep = !tickDriven,
        };
        node.Configure(texture, LimbParticleState.Spawn(spec, world.X, world.Y, _limbRng));
        if (tickDriven)
            node.ConfigureTickDriven(Host, Host.Tick);

        var parent = GetParent();
        if (parent is not null)
        {
            parent.AddChild(node);
            node.GlobalPosition = world;
        }
        else
        {
            AddChild(node);
            node.Position = world - new Vector2(State.X, State.Y);
        }

        node.ZIndex = ZIndex + 1;
        // Manual particles are advanced by OnSimulationTick once per 100 Hz actor tick.
        // Tick-driven particles (mower DropHead/DropArm) sample Host.Tick themselves and
        // intentionally survive the zombie: DieWithLoot removes the actor on the same tick
        // while the original particles live on in the app particle system. The parent
        // (entity layer) frees them on level teardown; they QueueFree when Expired.
        _limbParticles.Add(node);
    }
}
