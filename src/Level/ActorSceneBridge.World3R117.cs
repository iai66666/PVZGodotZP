using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class ActorSceneBridge
{
    /// <summary>
    /// r116 3-7 Plant::DoRowAreaDamage 674-718 for Spikeweed. One pass over the board zombie
    /// list in spawn/insertion order: same row, EffectedByDamage(spec.RangeFlags=1), body rect
    /// (data ZombieBodySpan, includes Bobsled lead -50/275 while sledding) with STRICTLY
    /// positive overlap against [AttackLeft, AttackRight]. Each victim is re-read live before
    /// the hit (an earlier victim can have changed the board), takes spec.Damage with spec.Flags
    /// (33 = BypassShield|Spike), and a zombie whose data declares SpikeReaction uses that
    /// override damage (ZOMBONI/CATAPULT 1800) and reports DestroysPlant (plain Spikeweed Die).
    /// FOLEY_SPLAT (cue 'splat') is played once per hit right after the damage, matching the
    /// source loop order.
    /// </summary>
    public SpikeweedAttackResult SpikeweedAttackRequest(ActorInstance source, in SpikeweedAttackSpec spec)
    {
        if (source is null)
            return SpikeweedAttackResult.None;
        var handles = new List<int>();
        var rowSpec = new RowAreaDamageSpec(spec.SourceHandle, spec.Row, spec.AttackLeft, spec.AttackRight,
            spec.Damage, spec.Flags, DamageKind.Normal, spec.RangeFlags);
        foreach (var snapshot in SnapshotActors())
        {
            // R162 B follow-up: Plant::DoRowAreaDamage 683 forces the boss row deviation to 0.
            if (!snapshot.IsZombie || !snapshot.IsAlive ||
                !ZombieAttackRules.TargetRowMatches(snapshot.Row, snapshot.IsBoss, spec.Row))
                continue;
            if (!snapshot.EffectedByDamage(spec.RangeFlags))
                continue;
            if (!RowAreaDamageFilter.Hits(in rowSpec, snapshot.X, snapshot.Row, snapshot.Body, snapshot.IsBoss))
                continue;
            handles.Add(snapshot.Handle);
        }
        var hits = 0;
        var vehicleHits = 0;
        var destroys = false;
        foreach (var handle in handles)
        {
            if (!_actors.TryGetValue(handle, out var node) || !GodotObject.IsInstanceValid(node))
                continue;
            var state = node.State;
            // R162 B follow-up: re-read live state; the same DoRowAreaDamage 683 boss row waiver
            // (a previous hit may have changed the target) applies to the damage pass too.
            if (!state.IsZombie || !state.IsAlive ||
                !ZombieAttackRules.TargetRowMatches(state.Row, state.IsBossZombie, spec.Row))
                continue;
            if (!CombatEligibility.EffectedByDamage(state, spec.RangeFlags))
                continue;
            if (!RowAreaDamageFilter.Hits(in rowSpec, state.X, state.Row, ZombieBodySpan.From(state), state.IsBossZombie))
                continue;
            var damage = spec.Damage;
            var reaction = state.Definition.SpikeReaction;
            if (reaction is not null && spec.Flags.HasFlag(DamageFlags.Spike))
            {
                damage = reaction.Damage;
                vehicleHits++;
                if (reaction.DestroysPlant)
                    destroys = true;
            }
            ApplyDamageToActor(handle, damage, DamageKind.Normal, spec.Flags);
            if (spec.HitCue.Length > 0)
                PlayCue(spec.HitCue);
            hits++;
        }
        return new SpikeweedAttackResult(hits, vehicleHits, destroys);
    }

    /// <summary>R146 P43 GLOOM_SHROOM: 3-row (plant row ±1), 240x240 strict full-rect overlap,
    /// EffectedByDamage(rangeFlags=9). Applies damage in board order and invokes onHit right
    /// after each hit (FOLEY_SPLAT per victim, no FOLEY_FUME end cue).</summary>
    public int GloomAreaDamageRequest(ActorInstance source, in GloomAreaDamageSpec spec, Action? onHit)
    {
        if (source is null) return 0;
        var hits = 0;
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || snapshot.Phase == ActorPhase.Dead) continue;
            if (!snapshot.EffectedByDamage(spec.RangeFlags)) continue;
            if (!GloomAreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Y, snapshot.Row,
                    snapshot.Body, snapshot.Altitude, snapshot.BodyTopOffset, snapshot.BodyHeight,
                    snapshot.IsBoss, source.OnHighGround, snapshot.OnHighGround)) continue;
            ApplyDamageToActor(snapshot.Handle, spec.Damage, spec.Kind, spec.Flags);
            hits++;
            onHit?.Invoke();
        }
        return hits;
    }

    public bool GloomAreaHasTarget(ActorInstance source, in GloomAreaDamageSpec spec)
    {
        if (source is null) return false;
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || snapshot.Phase == ActorPhase.Dead) continue;
            if (!snapshot.EffectedByDamage(spec.RangeFlags)) continue;
            if (GloomAreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Y, snapshot.Row,
                    snapshot.Body, snapshot.Altitude, snapshot.BodyTopOffset, snapshot.BodyHeight,
                    snapshot.IsBoss, source.OnHighGround, snapshot.OnHighGround)) return true;
        }
        return false;
    }
}
