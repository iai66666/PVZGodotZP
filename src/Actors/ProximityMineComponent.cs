using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic buried proximity mine (r39; original Plant::UpdatePotato EN FUN_0045FE20 /
/// PlantInitialize seed4 0x45db60 + DoSpecial 0x4666a0 seed4 branch; source-13-14.md §6.3):
///   State 0 BURIED: StateTimer = armTicks (1500) ticks down; presentation keeps the buried
///     idle clip. At 0 → State 1 RISING (StateTimer = riseTicks = ceil(rise frames / 18fps *
///     100) = 106 for the 19-frame anim_rise) and plays riseCue.
///   State 1 RISING: counts down; presentation plays anim_rise once at 18fps and emits the
///     rise particle at actor+(riseParticleOffsetX, riseParticleOffsetY). At 0 → State 2 ARMED.
///   State 2 ARMED: each tick takes the nearest same-row zombie from the host. The mine's
///     attack rect (mX..mX+55, mHeight 80) overlaps the zombie body rect (target.X+36..78),
///     using FindTargetZombie's horizontal GetRectOverlap. Non-eating zombies qualify in
///     [-78,+19]; a zombie already in its eat phase gets aExtraRange=30 ([-108,+49]) —
///     this is what lets a zombie that stopped at +20 while chewing trigger the mine.
///     Headless zombies are skipped and the leftmost overlapping target wins. Then DoSpecial:
///     detonationCues → pixel-circle explosion (center actor+(20,40), radius 60, rowSpan 0,
///     damage 1800; ExplosionSpec → IActorHost.ExplosionRequest → ActorSceneBridge's
///     ApplyAreaDamage; original damageFlags 0x12 is recorded in data as damageFlagsRaw) →
///     Report Explosion (presentation emits detonationParticle at center + its offset) →
///     RequestRemove in the same tick. Original visuals (rise/armed/glow animation names,
///     rates, particles and cues) are read from the same component params by PlantActor.
/// No actor, legacy or level id is consulted.
/// </summary>
public sealed class ProximityMineComponent : IActorComponent
{
    public const int StateBuried = 0;
    public const int StateRising = 1;
    public const int StateArmed = 2;

    private readonly int _armTicks;
    private readonly int _riseTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackOffsetY;
    private readonly float _attackWidth;
    private readonly float _attackHeight;
    private readonly float _eatingExtraRange;
    private readonly int _damage;
    // DoSpecial seed4 -> KillAllZombiesInRadius(burn=false) -> TakeDamage(1800, flags 0x12):
    // bit1 DAMAGE_HITS_SHIELD_AND_BODY + bit4 DAMAGE_DOESNT_LEAVE_BODY.
    private readonly DamageFlags _damageFlags;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly string _riseCue;
    private readonly float _armedRateMinFps;
    private readonly float _armedRateMaxFps;
    private readonly List<string> _detonationCues;
    private readonly int _legacyRadiusColumns;
    // r114: original DoSpecial potato mine ShakeBoard(3,-4) after the detonation particle.
    private readonly int _shakeTicks;
    private readonly int _shakeX;
    private readonly int _shakeY;
    private bool _exploded;

    public ProximityMineComponent(ComponentDefinition definition)
    {
        _armTicks = Math.Max(1, definition.GetInt("armTicks", 1500));
        _riseTicks = Math.Max(1, definition.GetInt("riseTicks", 106));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 0f);
        _attackOffsetY = definition.GetFloat("attackOffsetY", 0f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 55f));
        _attackHeight = Math.Max(1f, definition.GetFloat("attackHeight", 80f));
        _eatingExtraRange = Math.Max(0f, definition.GetFloat("eatingExtraRange", 30f));
        _damage = definition.GetInt("damage", 1800);
        _damageFlags = (DamageFlags)definition.GetInt("damageFlagsRaw", 0);
        // Original Plant::GetDamageRangeFlags(POTATOMINE) = 77 (no OffGround bit).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", 77);
        _radiusPixels = Math.Max(1f, definition.GetFloat("radiusPixels", 60f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 0));
        _centerOffsetX = definition.GetFloat("centerOffsetX", 20f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 40f);
        _riseCue = definition.GetString("riseCue", string.Empty);
        _armedRateMinFps = Math.Max(0f, definition.GetFloat("armedRateMinFps", 12f));
        _armedRateMaxFps = Math.Max(_armedRateMinFps, definition.GetFloat("armedRateMaxFps", 15f));
        _detonationCues = definition.GetStringList("detonationCues");
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
        _shakeTicks = Math.Max(0, definition.GetInt("shakeTicks", 0));
        _shakeX = definition.GetInt("shakeX", 0);
        _shakeY = definition.GetInt("shakeY", 0);
    }

    public string Type => "proximityMine";
    public int ArmTicks => _armTicks;
    public int RiseTicks => _riseTicks;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackOffsetY => _attackOffsetY;
    public float AttackWidth => _attackWidth;
    public float AttackHeight => _attackHeight;
    public float EatingExtraRange => _eatingExtraRange;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public float CenterOffsetX => _centerOffsetX;
    public float CenterOffsetY => _centerOffsetY;
    public DamageFlags DamageFlags => _damageFlags;
    public bool Exploded => _exploded;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateBuried;
        actor.StateTimer = _armTicks;
        actor.TargetHandle = 0;
        actor.CanBeEaten = true;
        actor.MineGlowFrameCount = PotatoMineLightRules.InitialFrameCount;
        _exploded = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // Plant::Update state != STATE_NOTREADY makes the mine inedible from the first
        // rising tick onward. State selection still sees it so zombies enter eat, and
        // the +30 aExtraRange path can fire the mine before any chew feedback is emitted.
        actor.CanBeEaten = actor.State == StateBuried;
        switch (actor.State)
        {
            case StateBuried:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                // UpdatePotato state 0: countdown reached 0 → rise clip + rise particle + FOLEY_DIRT_RISE.
                actor.State = StateRising;
                actor.StateTimer = _riseTicks;
                actor.CanBeEaten = false;
                if (_riseCue.Length > 0)
                    context.Cue(_riseCue);
                return;

            case StateRising:
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    // UpdatePotato state 15 (GOTY Plant.cpp 1164 / local 0x45fc70): the rise
                    // clip finishing draws RandRangeFloat(12,15) from the shared board RNG for
                    // anim_armed; the light reanim uses that same rate - 2 (StartMineGlow).
                    if (_armedRateMinFps > 0f)
                        actor.MineArmedRateFps = _armedRateMinFps +
                            (float)context.Rng.NextFloatRange(_armedRateMaxFps - _armedRateMinFps);
                    actor.State = StateArmed;
                    actor.StateTimer = 0;
                    // Original UpdatePotato creates the light reanim with mFrameCount=10; the
                    // distance curve below only starts on the following ARMED ticks.
                    actor.MineGlowFrameCount = PotatoMineLightRules.InitialFrameCount;
                    // UpdatePotato 0x45fc70 lines 2251-2253 / GOTY Plant.cpp:1178: after the
                    // rate draw and entering STATE_POTATO_ARMED, mBlinkCountdown = 400 + Rand(4000).
                    // Data: blink.armedDelayMinTicks/armedDelayJitterTicks. r57 / R56-A02.
                    PlantBlinkRules.OnMineArmed(actor, context.Rng);
                }
                return;

            case StateArmed:
                if (_exploded)
                    return;
                var attackLeft = actor.X + _attackOffsetX;
                if (context.Host.TryGetZombieTargetInRange(actor, attackLeft, attackLeft + _attackWidth,
                        _eatingExtraRange, _rangeFlags, out _))
                {
                    // R162 B follow-up: TryGetZombieTargetInRange already enforces the shared
                    // Plant::FindTargetZombie 4782-4786 row rule (ZOMBIE_BOSS row deviation 0).
                    // The old strict target.Row re-check discarded a cross-row BOSS that had
                    // been selected as the best target and left a same-row ordinary zombie
                    // behind it un-attacked. No second row gate belongs here.
                    Explode(actor, context);
                    return;
                }
                // Plant::UpdatePotato STATE_POTATO_ARMED, FindTargetZombie false branch
                // (GOTY Plant.cpp:1187-1193): aLightReanim->mFrameCount =
                // PvzpAnimateCurve(200,50,DistanceToClosestZombie(),10,3,CURVE_LINEAR).
                // The same-row body overlap distance is recomputed every ARMED tick and
                // stored on the state; PlantActor only mirrors it onto the attached light.
                var distance = PotatoMineLightRules.DistanceToClosestZombie(actor, _attackOffsetX, _attackWidth,
                    context.Host.ZombieInstances);
                actor.MineGlowFrameCount = PotatoMineLightRules.FrameCountForDistance(distance);
                return;
        }
    }

    /// <summary>Plant::Squish -> DoSpecial for an armed/rising Potato Mine: explode now
    /// regardless of whether a zombie is currently in range.</summary>
    public bool TriggerSpecial(ActorInstance actor, ActorContext context)
    {
        if (_exploded)
            return false;
        Explode(actor, context);
        return true;
    }

    private void Explode(ActorInstance actor, ActorContext context)
    {
        _exploded = true;
        var centerX = actor.X + _centerOffsetX;
        var centerY = actor.Y + _centerOffsetY;
        // DoSpecial seed4 order: PlaySample(SOUND_POTATO_MINE) → KillAllZombiesInRadius(row,
        // mX+20, mY+40, 60, 0, burn=false, flags) → AddPvzpParticle(centerX+20, centerY, TOP, 30)
        // → ShakeBoard(12,3,-4) → Die.
        foreach (var cue in _detonationCues)
        {
            if (cue.Length > 0)
                context.Cue(cue);
        }
        var spec = new ExplosionSpec(actor.Handle, _damage, centerX, centerY, _radiusPixels, _rowSpan,
            actor.Row, _legacyRadiusColumns, _rowSpan, _damageFlags, _rangeFlags);
        context.Host.ExplosionRequest(actor, in spec);
        // ActorHandle = mine's handle; presentation OnActorEvent(Explosion) spawns the
        // detonationParticle at (center + detonationParticleOffset) from this component's params.
        context.Report(ActorEventType.Explosion, 0, _damage, (int)MathF.Round(_radiusPixels), _rowSpan, centerX, centerY);
        // Original DoSpecial seed4 order: ... AddPvzpParticle -> ShakeBoard(3,-4) -> Die.
        if (_shakeTicks > 0)
            context.ScreenShake(_shakeX, _shakeY, _shakeTicks);
        actor.RequestRemove();
    }
}
