using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r116 3-7 P_22 SPIKEWEED presentation (Plant.cpp:1268-1312, Caltrop reanim).
/// anim_attack (SpikeRock data: 15 frames, 18..32; generic sword data may differ) is seeked from State.SpikeweedAttackTicks at 18 fps
/// with the source StartBlend(20); once the clip completed, UpdateSpikeweed plays anim_idle
/// at the shared-RNG rolled 12..15 fps (State.SpikeweedIdleRateFps). Presentation consumes no RNG.
/// </summary>
public sealed partial class PlantActor
{
    private bool ApplySpikeweedVisual(ComponentDefinition spike)
    {
        if (State.IsPreview || !State.AiEnabled || Sprite is null)
            return false;
        if (State.State == SpikeweedComponent.StateAttacking && !State.SpikeweedAttackClipDone)
        {
            var animation = spike.GetString("attackAnimation", "anim_attack");
            var rate = MathF.Max(0.01f, spike.GetFloat("attackRateFps", 18f));
            var blend = spike.GetInt("attackBlendTicks", 20);
            return Sprite.SeekTimedClipFrame(animation, State.SpikeweedAttackTicks, rate, blend);
        }
        if (State.SpikeweedIdleRateFps > 0f)
        {
            var baseFps = MathF.Max(0.001f, Sprite.BodyDefinition?.Fps ?? 12f);
            // v1.1.10 I,Zombie: the 12..15 roll still happens and is stored, but idle is
            // PlayIdleAnim in IZ → anim_idle holds at rate 0 (Plant.cpp 5265-5272).
            Sprite.PlayIdle(State.IZombieFrozenAnimation ? 0f : State.SpikeweedIdleRateFps / baseFps);
            return true;
        }
        return false;
    }
}

/// <summary>
/// r116 3-7 Z_13 ZOMBONI DAMAGE_SPIKE death presentation (Zombie.cpp 6505-6532, 9258-9276).
/// The body stays on the damage2 image override and plays anim_wheelie1 at 12 fps (with the
/// attached ZamboniSmoke at body track Zombie_zamboni_1 +(35,85)) or anim_wheelie2 at 10 fps,
/// seeked from State.ZamboniSpikeDeathElapsed. No anim_death, no corpse fade: the explosion
/// particle fires when the 280-tick counter ends and the actor is removed immediately.
/// </summary>
public sealed partial class ZombieActor
{
    private ParticleEffectNode? _zamboniSmokeNode;
    private Vector2 _zamboniSmokeAnchor;
    private bool _zamboniSmokeAnchorValid;
    public ParticleEffectNode? ZamboniSmokeNode => _zamboniSmokeNode;

    private void ApplyZamboniSpikeDeathVisual()
    {
        if (Sprite is null)
            return;
        if (State.Definition.FindComponent("zamboni") is not { } profile)
            return;
        ApplyZamboniDamageStageImages();
        var kind = State.ZamboniWheelieKind;
        var animation = kind == 2
            ? profile.GetString("spikeWheelie2Animation", "anim_wheelie2")
            : profile.GetString("spikeWheelie1Animation", "anim_wheelie1");
        var rate = kind == 2
            ? profile.GetFloat("spikeWheelie2RateFps", 10f)
            : profile.GetFloat("spikeWheelie1RateFps", 12f);
        // PlayZombieReanim(..., PLAY_ONCE_AND_HOLD, blend 10, rate).
        Sprite.SeekTimedClipFrame(animation, State.ZamboniSpikeDeathElapsed, rate, 10);
        UpdateZamboniSpikeSmoke(profile, kind);
    }

    private void UpdateZamboniSpikeSmoke(ComponentDefinition profile, int kind)
    {
        // Only the anim_wheelie1 branch attaches PARTICLE_ZAMBONI_SMOKE (Zombie.cpp 6523-6527).
        if (kind != 1 || Sprite?.Body is not { } body)
            return;
        var track = profile.GetString("spikeSmokeTrack", "Zombie_zamboni_1");
        if (!body.HasTrack(track))
            return;
        var offset = new Vector2(profile.GetFloat("spikeSmokeOffsetX", 35f),
            profile.GetFloat("spikeSmokeOffsetY", 85f));
        var local = body.GetTrackPointLocal(track, offset);
        var anchor = new Vector2(State.X, State.Y) + Sprite.Position +
                     new Vector2(local.X * Sprite.Scale.X, local.Y * Sprite.Scale.Y);
        if (_zamboniSmokeNode is null || !GodotObject.IsInstanceValid(_zamboniSmokeNode))
        {
            var particle = profile.GetString("spikeSmokeParticle", "zamboni_smoke");
            if (particle.Length == 0 || !ParticleCatalog.TryGet(particle, out var definition))
                return;
            // Particle RNG stream is private to the visual system, like SpawnActorParticle:
            // never the shared board Mt19937.
            var seed = unchecked((uint)State.Handle * 2654435761u ^ (uint)(Host.Tick + 1) * 2246822519u ^ 0x5A4D4F4Bu);
            var state = new ParticleEffectState(definition, anchor.X, anchor.Y, seed);
            var node = new ParticleEffectNode
            {
                Name = "ParticleEffect_zamboni_smoke_attached",
                ZIndex = ActorRenderOrderRules.ZombieEffectZ(State, 0),
            };
            node.Configure(state, Assets, Host, Host.Tick);
            var parent = GetParent();
            if (parent is not null && IsInsideTree())
            {
                parent.AddChild(node);
                node.Position = Vector2.Zero;
            }
            else
            {
                AddChild(node);
                node.Position = -new Vector2(State.X, State.Y);
            }
            _zamboniSmokeNode = node;
        }
        else if (_zamboniSmokeAnchorValid && _zamboniSmokeNode.State is { } smokeState)
        {
            // AttachmentUpdateAndMove: move the whole system and its live particles by the
            // track point delta each 100 Hz update (the source attached particle follows the track).
            var delta = anchor - _zamboniSmokeAnchor;
            if (delta.LengthSquared() > 0.0001f)
                smokeState.Translate(delta.X, delta.Y);
        }
        _zamboniSmokeAnchor = anchor;
        _zamboniSmokeAnchorValid = true;
    }

    /// <summary>R140: same parent-layer attachment cleanup as the low-health smoke. The
    /// spike-death wheelie1 smoke follows the actor through the 280-tick dying animation,
    /// then AttachmentDie releases it at removal (not at dying start).</summary>
    private void ReleaseZamboniSpikeSmokeAttachment()
    {
        var node = _zamboniSmokeNode;
        _zamboniSmokeNode = null;
        _zamboniSmokeAnchorValid = false;
        if (node is null || !GodotObject.IsInstanceValid(node)) return;
        if (!node.IsQueuedForDeletion())
        {
            if (node.IsInsideTree()) node.GetParent()?.RemoveChild(node);
            node.QueueFree();
        }
    }
}
