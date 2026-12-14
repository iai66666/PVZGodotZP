using Godot;
using PVZGodotZP.Actors;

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

    protected override ActorSprite CreateSprite() => new ReanimActorSprite();

    protected override void OnBound()
    {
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

        if (State.IsPreview || !State.AiEnabled)
        {
            ApplyIdleVariant();
            return;
        }

        if (State.Phase is ActorPhase.Dying or ActorPhase.Dead)
        {
            Sprite.EndWalkSeek();
            Sprite.PlayDeath();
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
        if (!State.IdleSeeked)
        {
            Sprite.PlayBodyNormalized(State.IdleAnimation, State.IdleStartNormalized, speed);
            State.IdleSeeked = true;
        }
        else
        {
            Sprite.PlayBody(State.IdleAnimation, true, speed);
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
}
