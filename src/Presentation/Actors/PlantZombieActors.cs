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
                // flattened by the LawnMoweredZombie locator overlay (8 frames @ 8 fps).
                // It is never combined with anim_death / corpse fade; after 100 ticks
                // the simulation removes the actor (UpdateMowered → DieWithLoot).
                Sprite.SetDeathAlpha(1f);
                Sprite.SeekMowerSquashFrame(mowerSquash, State.MowerSquashFrame);
                return;
            }
            if (State.Definition.Death is not null && State.DeathStarted)
            {
                // PLAY_ONCE_AND_HOLD, driven by the 100 Hz DeathTicks cursor: the same
                // source frame at 30/60/144 render FPS.
                Sprite.SeekDeathFrame(State.DeathAnimation, State.DeathAnimationFrame);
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
                    Sprite.PlayEat();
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

        SpawnLimbParticle(damageStates.ArmParticle, damageStates.ArmTrack, new Vector2(45f, -37f));
    }

    private void ApplyHeadDrop()
    {
        if (Sprite is null || State.Definition.DamageStates is not { } damageStates)
            return;

        // DropHead hides anim_head/anim_hair/anim_tongue for good. The variant sync runs
        // before ApplyVisualState on every frame, so a non-locked hide would be undone by
        // SetVariant(true) on the very next sync and the tongue would pop back on.
        Sprite.HideTracksWithPrefixLocked(damageStates.HeadHidePrefixes);
        SpawnLimbParticle(damageStates.HeadParticle, damageStates.HeadTrack, new Vector2(11f, -75f));
    }

    private void SpawnLimbParticle(LimbParticleDefinition? spec, string track, Vector2 fallback)
    {
        if (spec is null || Sprite is null)
            return;
        var texture = LimbParticleTextures.Load(spec.Image);
        if (texture is null)
        {
            GD.PushWarning($"ZOMBIE limb particle texture missing: {spec.Image}");
            return;
        }

        var local = fallback;
        if (Sprite.Body is { } body && !string.IsNullOrWhiteSpace(track) && body.HasTrack(track))
            local = body.GetTrackPointLocal(track);

        var world = IsInsideTree() && Sprite.IsInsideTree()
            ? Sprite.ToGlobal(local)
            : new Vector2(State.X, State.Y) + Sprite.Position + local;

        var node = new LimbParticleNode
        {
            Name = $"LimbParticle_{track}",
            ManualStep = true,
        };
        node.Configure(texture, LimbParticleState.Spawn(spec, world.X, world.Y, _limbRng));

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
        // Do not advance here: OnSimulationTick advances every live particle once for
        // this 100 Hz tick, matching SpawnParticle -> UpdateParticle on the spawn tick.
        _limbParticles.Add(node);

        TreeExiting += () =>
        {
            if (GodotObject.IsInstanceValid(node))
                node.QueueFree();
        };
    }
}
