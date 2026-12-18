using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic fused-detonation contract (r24). Evidence: PlantInitialize EN 1.0.0.1051 0x45db60
/// (ghidra_s1314_plants.txt:436-442) and DoSpecial 0x4666a0 (ghidra_s1314_plant2.txt:33-52):
/// in-play plant sets countdown=100, plays anim_explode as PLAY_ONCE_AND_HOLD, plays
/// FOLEY_REVERSE_EXPLOSION; every 100 Hz tick decrements the countdown (FUN_00464410), and at
/// zero DoSpecial plays FOLEY_CHERRYBOMB + FOLEY_JUICY, calls
/// KillAllZombiesInRadius(mRow, mX+40, mY+40, 115, 1, burn=true, flags), adds PARTICLE_POWIE
/// at (mX+40, mY+40) on RENDER_LAYER_TOP, shakes the board, then Die() on the same tick.
/// All geometry, cues and the particle name are component params in actors.json; this class
/// never inspects the actor / legacy / level id.
/// </summary>
public sealed class FuseExplosionComponent : IActorComponent
{
    private readonly int _fuseTicks;
    private readonly int _damage;
    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly string _fuseCue;
    private readonly List<string> _detonationCues;
    private readonly int _legacyRadiusColumns;
    private readonly bool _burn;
    private readonly DamageRangeFlags _rangeFlags;
    // r114: original DoSpecial ShakeBoard(3,-4) after the particle, before Die. Data params;
    // a fuse explosion without them (or with shakeTicks 0) simply does not shake.
    private readonly int _shakeTicks;
    private readonly int _shakeX;
    private readonly int _shakeY;
    private bool _detonated;

    public FuseExplosionComponent(ComponentDefinition definition)
    {
        _fuseTicks = Math.Max(1, definition.GetInt("fuseTicks", 100));
        _damage = definition.GetInt("damage", 1800);
        _centerOffsetX = definition.GetFloat("centerOffsetX", 40f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 40f);
        _radiusPixels = Math.Max(0f, definition.GetFloat("radiusPixels", 115f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 1));
        _fuseCue = definition.GetString("fuseCue", string.Empty);
        _detonationCues = definition.GetStringList("detonationCues");
        // r40: original DoSpecial seed2 calls KillAllZombiesInRadius(..., burn=true). The
        // generic component parameter decides whether this explosion routes to ApplyBurn;
        // omitted/false keeps plain damage (e.g. a non-burning fuse explosion).
        _burn = definition.GetBool("burn", false);
        // Only used by legacy IActorHost implementations that do not override the pixel overload.
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
        // Original Plant::GetDamageRangeFlags for the fuse plant (Cherry/Jalapeno = 127).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.All);
        _shakeTicks = Math.Max(0, definition.GetInt("shakeTicks", 0));
        _shakeX = definition.GetInt("shakeX", 0);
        _shakeY = definition.GetInt("shakeY", 0);
    }

    public string Type => "fuseExplosion";
    public int FuseTicks => _fuseTicks;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public bool Burn => _burn;
    public bool Detonated => _detonated;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer = _fuseTicks;
        _detonated = false;
        // r57: the fuse body mAnimRate is the generic PlantInitialize draw (RandRangeFloat(10,15),
        // stored in State.FuseAnimationRateFps by PlantAnimationRates.CompletePlantInitialize)
        // and is NOT re-rolled here. r56 had this component roll the same token, which now
        // would duplicate the new all-plant PlantInitialize rate. The cue draw stays below.
        // The fuse clip reads State.FuseAnimationRateFps (presentation only).
        // PlantInitialize: only in-play plants play the reverse-explosion fuse foley; previews
        // and AI-disabled actors stay silent and never tick this component.
        if (!actor.IsPreview && actor.AiEnabled && _fuseCue.Length > 0)
            context.Cue(_fuseCue);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_detonated)
            return;
        actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;
        _detonated = true;
        var centerX = actor.X + _centerOffsetX;
        var centerY = actor.Y + _centerOffsetY;
        foreach (var cue in _detonationCues)
        {
            if (cue.Length > 0)
                context.Cue(cue);
        }
        var spec = new ExplosionSpec(actor.Handle, _damage, centerX, centerY, _radiusPixels, _rowSpan,
            actor.Row, _legacyRadiusColumns, _rowSpan, _burn ? DamageFlags.Burn : DamageFlags.None,
            _rangeFlags);
        context.Host.ExplosionRequest(actor, in spec);
        // Report drives the presentation Powie particle (State.Definition's detonationParticle)
        // before RequestRemove; the particle node is parented beside the actor and outlives it.
        context.Report(ActorEventType.Explosion, 0, _damage, (int)MathF.Round(_radiusPixels), _rowSpan, centerX, centerY);
        // Original DoSpecial cherry/jalapeno order: ... AddPvzpParticle(POWIE) -> ShakeBoard(3,-4)
        // -> Die. Purely presentational: no RNG / damage / state fields are touched here.
        if (_shakeTicks > 0)
            context.ScreenShake(_shakeX, _shakeY, _shakeTicks);
        actor.RequestRemove();
    }
}
