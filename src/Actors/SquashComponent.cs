using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-2 P18 SQUASH one-shot proximity jump (PvZ-Portable Plant.cpp:1405-1582,
/// GOTY Plant.cpp same logic; values in actors.json P_18.components[squash]).
///
/// Tick order mirrors Plant::UpdateAbilities + UpdateSquash: mStateCountdown is decremented
/// first (if &gt;0), then the state switch. All durations are 100 Hz ticks:
///   NOTREADY (0): no target -&gt; idle; acquire closest eligible same-row zombie -&gt; LOOK 80.
///   LOOK (1): after 80 -&gt; PRE_LAUNCH 45 (jumpup clip starts).
///   PRE_LAUNCH (2): at countdown 0 aim again (target handle stays if still valid); -&gt;
///     RISING 50. Destination column = PixelToGridXKeepOnBoard(mTargetX), destination Y =
///     GridToPixelY(column,row)+8.
///   RISING (3): 50-&gt;20 ease-in-out from start (cell origin) to (mTargetX, destY-120); holds
///     at the apex for countdown 20..0, then FALLING 10 and jumpdown @60fps.
///   FALLING (4): Y linear from destY-120 to destY over 10 ticks; at countdown 5 exactly
///     one DoSquashDamage; at 0 water cell -&gt; splash/Die, land -&gt; DONE_FALLING 100,
///     ScreenShake(1,4), thump, PARTICLE_DUST_SQUASH at actor+(40,80).
///   DONE_FALLING (5): after 100 ticks Die (RequestRemove).
///
/// All names/rates/timings/damage thresholds/particle/cue parameters come from this component.
/// No actor id, legacy seed index or level id is inspected. Damage is applied by the host
/// through SquashDamageSpec using the ordinary flags-aware ApplyDamage pipeline.
/// </summary>
public sealed class SquashComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateLook = 1;
    public const int StatePreLaunch = 2;
    public const int StateRising = 3;
    public const int StateFalling = 4;
    public const int StateDoneFalling = 5;

    private readonly int _lookTicks;
    private readonly int _preLaunchTicks;
    private readonly int _risingTicks;
    private readonly int _fallingTicks;
    private readonly int _impactAtTimer;
    private readonly int _doneFallingTicks;
    private readonly int _risingStartTimer;
    private readonly int _risingEndTimer;
    private readonly int _jumpHeight;
    private readonly int _landingOffsetY;
    private readonly int _plantWidth;
    private readonly int _plantHeight;
    private readonly int _attackOffsetX;
    private readonly int _attackWidth;
    private readonly int _attackHeight;
    private readonly int _damage;
    private readonly DamageFlags _damageFlags;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly int _nonEatingRange;
    private readonly int _eatingRange;
    private readonly int _leadTicks;
    private readonly float _lookRateFps;
    private readonly float _jumpUpRateFps;
    private readonly float _jumpDownRateFps;
    private readonly string _lookLeftAnimation;
    private readonly string _lookRightAnimation;
    private readonly string _jumpUpAnimation;
    private readonly string _jumpDownAnimation;
    private readonly string _lookCue;
    private readonly string _landCue;
    private readonly string _waterLandCue;
    private readonly string _waterSplashCue;
    private readonly string _landParticle;
    private readonly int _landParticleOffsetX;
    private readonly int _landParticleOffsetY;
    // R86 REVIEW22-MECH-01 / Plant.cpp 1569-1570: StageHasRoof() ? 69 : 80 for the dust_squash
    // origin offsetY. Data-driven; terrain selected via Host.Terrain, never level id.
    private readonly int _roofLandParticleOffsetY;
    private readonly int _landParticleZOffset;
    private readonly string _waterLandParticle;
    private readonly int _waterLandParticleOffsetX;
    private readonly int _waterLandParticleOffsetY;
    private readonly int _waterLandParticleZOffset;
    private readonly int _shakeX;
    private readonly int _shakeY;
    private readonly int _shakeTicks;
    private readonly float _vaultTargetShift;

    public SquashComponent(ComponentDefinition definition)
    {
        _lookTicks = Math.Max(1, definition.GetInt("lookTicks", 80));
        _preLaunchTicks = Math.Max(1, definition.GetInt("preLaunchTicks", 45));
        _risingTicks = Math.Max(1, definition.GetInt("risingTicks", 50));
        _fallingTicks = Math.Max(1, definition.GetInt("fallingTicks", 10));
        _impactAtTimer = definition.GetInt("impactAtTimer", 5);
        _doneFallingTicks = Math.Max(1, definition.GetInt("doneFallingTicks", 100));
        _risingStartTimer = definition.GetInt("risingStartTimer", 50);
        _risingEndTimer = definition.GetInt("risingEndTimer", 20);
        _jumpHeight = Math.Max(0, definition.GetInt("jumpHeight", 120));
        _landingOffsetY = definition.GetInt("landingOffsetY", 8);
        _plantWidth = Math.Max(1, definition.GetInt("plantWidth", 80));
        _plantHeight = Math.Max(1, definition.GetInt("plantHeight", 80));
        _attackOffsetX = definition.GetInt("attackOffsetX", 20);
        _attackWidth = Math.Max(1, definition.GetInt("attackWidth", 45));
        _attackHeight = Math.Max(1, definition.GetInt("attackHeight", 80));
        _damage = Math.Max(0, definition.GetInt("damage", 1800));
        _damageFlags = (DamageFlags)definition.GetInt("damageFlagsRaw", 18);
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", 13);
        _nonEatingRange = Math.Max(0, definition.GetInt("nonEatingRange", 70));
        _eatingRange = Math.Max(_nonEatingRange, definition.GetInt("eatingRange", 110));
        _leadTicks = Math.Max(0, definition.GetInt("leadTicks", 30));
        _lookRateFps = MathF.Max(0.001f, definition.GetFloat("lookRateFps", 24f));
        _jumpUpRateFps = MathF.Max(0.001f, definition.GetFloat("jumpUpRateFps", 24f));
        _jumpDownRateFps = MathF.Max(0.001f, definition.GetFloat("jumpDownRateFps", 60f));
        _lookLeftAnimation = definition.GetString("lookLeftAnimation", "anim_lookleft");
        _lookRightAnimation = definition.GetString("lookRightAnimation", "anim_lookright");
        _jumpUpAnimation = definition.GetString("jumpUpAnimation", "anim_jumpup");
        _jumpDownAnimation = definition.GetString("jumpDownAnimation", "anim_jumpdown");
        _lookCue = definition.GetString("lookCue", "squash_hmm");
        _landCue = definition.GetString("landCue", "thump");
        _waterLandCue = definition.GetString("waterLandCue", "splat");
        _waterSplashCue = definition.GetString("waterSplashCue", "zombiesplash");
        _landParticle = definition.GetString("landParticle", "dust_squash");
        _landParticleOffsetX = definition.GetInt("landParticleOffsetX", 40);
        _landParticleOffsetY = definition.GetInt("landParticleOffsetY", 80);
        _roofLandParticleOffsetY = definition.GetInt("roofLandParticleOffsetY", 69);
        _landParticleZOffset = definition.GetInt("landParticleZOffset", 4);
        _waterLandParticle = definition.GetString("waterLandParticle", "pool_splash");
        _waterLandParticleOffsetX = definition.GetInt("waterLandParticleOffsetX", -11);
        _waterLandParticleOffsetY = definition.GetInt("waterLandParticleOffsetY", 20);
        _waterLandParticleZOffset = definition.GetInt("waterLandParticleZOffset", 1);
        _shakeX = definition.GetInt("shakeX", 1);
        _shakeY = definition.GetInt("shakeY", 4);
        _shakeTicks = Math.Max(0, definition.GetInt("shakeTicks", 12));
        _vaultTargetShift = definition.GetFloat("vaultTargetShift", 60f);
    }

    public string Type => "squash";
    public int LookTicks => _lookTicks;
    public int PreLaunchTicks => _preLaunchTicks;
    public int RisingTicks => _risingTicks;
    public int FallingTicks => _fallingTicks;
    public int ImpactAtTimer => _impactAtTimer;
    public int DoneFallingTicks => _doneFallingTicks;
    public int JumpHeight => _jumpHeight;
    public int LandingOffsetY => _landingOffsetY;
    public int PlantWidth => _plantWidth;
    public int PlantHeight => _plantHeight;
    public int AttackOffsetX => _attackOffsetX;
    public int AttackWidth => _attackWidth;
    public int AttackHeight => _attackHeight;
    public int Damage => _damage;
    public DamageFlags DamageFlags => _damageFlags;
    public DamageRangeFlags RangeFlags => _rangeFlags;
    public int NonEatingRange => _nonEatingRange;
    public int EatingRange => _eatingRange;
    public int LeadTicks => _leadTicks;
    public float LookRateFps => _lookRateFps;
    public float JumpUpRateFps => _jumpUpRateFps;
    public float JumpDownRateFps => _jumpDownRateFps;
    public string LookLeftAnimation => _lookLeftAnimation;
    public string LookRightAnimation => _lookRightAnimation;
    public string JumpUpAnimation => _jumpUpAnimation;
    public string JumpDownAnimation => _jumpDownAnimation;

    /// <summary>Plant::NotOnGround() for SEED_SQUASH (Plant.cpp:2880-2889): blink is blocked here.</summary>
    public static bool IsNotOnGround(int state) =>
        state is StateRising or StateFalling or StateDoneFalling;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateNotReady;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
        // The runtime stores the authoritative planted cell origin in X/Y (ActorInstance.Column is
        // not propagated by the legacy plant spawn path). Source mX/mY are the grid origin at spawn,
        // so use those live values as mStartX/mStartY; the target destination is still resolved via
        // host.GetGridPixelY(targetColumn,row), the bridge answering with its actual terrain.
        actor.SquashStartX = (int)MathF.Truncate(actor.X);
        actor.SquashStartY = (int)MathF.Truncate(actor.Y);
        actor.SquashGroundY = actor.SquashStartY;
        actor.SquashTargetX = actor.SquashStartX;
        actor.SquashTargetColumn = BoardGeometry.PixelToGridXKeepOnBoard(actor.SquashStartX);
        actor.SquashLandingY = actor.SquashStartY;
        actor.SquashLookLeft = false;
        actor.SquashDamageApplied = false;
        actor.SquashRemovedOnWaterLanding = false;
        actor.SquashHitCount = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Sleeping)
            return;
        // Plant::UpdateAbilities decrements mStateCountdown before UpdateSquash.
        if (actor.StateTimer > 0)
            actor.StateTimer--;

        switch (actor.State)
        {
            case StateNotReady:
                if (!TryFindTarget(actor, context, out var target) || target is null)
                    return;
                actor.TargetHandle = target.Handle;
                actor.SquashTargetX = (int)MathF.Truncate(
                    SquashTargetRules.ZombieTargetLeadX(target, 0f) - _plantWidth / 2);
                actor.SquashLookLeft = actor.SquashTargetX < (int)MathF.Truncate(actor.X);
                actor.State = StateLook;
                actor.StateTimer = _lookTicks;
                if (_lookCue.Length > 0)
                    context.Cue(_lookCue);
                return;

            case StateLook:
                if (actor.StateTimer <= 0)
                {
                    actor.State = StatePreLaunch;
                    actor.StateTimer = _preLaunchTicks;
                }
                return;

            case StatePreLaunch:
                if (actor.StateTimer <= 0)
                {
                    // Target-handle persistence is owned by FindTarget. When the original
                    // target died during the wind-up, its handle remains mTargetZombieID but
                    // mTargetX is refreshed for the closest still-valid substitute.
                    if (TryFindTarget(actor, context, out var retarget) && retarget is not null)
                    {
                        actor.SquashTargetX = (int)MathF.Truncate(
                            SquashTargetRules.ZombieTargetLeadX(retarget, _leadTicks) - _plantWidth / 2f);
                    }
                    actor.State = StateRising;
                    actor.StateTimer = _risingTicks;
                    actor.SquashTargetColumn = BoardGeometry.PixelToGridXKeepOnBoard(actor.SquashTargetX);
                    actor.SquashLandingY = context.Host.GetGridPixelY(actor.SquashTargetColumn, actor.Row) + _landingOffsetY;
                }
                return;

            case StateRising:
                actor.X = AnimateCurveInt(_risingStartTimer, _risingEndTimer, actor.StateTimer,
                    actor.SquashStartX, actor.SquashTargetX, easeInOut: true);
                actor.Y = AnimateCurveInt(_risingStartTimer, _risingEndTimer, actor.StateTimer,
                    actor.SquashStartY, actor.SquashLandingY - _jumpHeight, easeInOut: true);
                if (actor.StateTimer == 0)
                {
                    actor.State = StateFalling;
                    actor.StateTimer = _fallingTicks;
                }
                return;

            case StateFalling:
                actor.Y = AnimateCurveInt(_fallingTicks, 0, actor.StateTimer,
                    actor.SquashLandingY - _jumpHeight, actor.SquashLandingY, easeInOut: false);
                if (actor.StateTimer == _impactAtTimer && !actor.SquashDamageApplied)
                    ApplyDamage(actor, context);
                if (actor.StateTimer <= 0)
                    Land(actor, context);
                return;

            case StateDoneFalling:
                if (actor.StateTimer <= 0)
                    actor.RequestRemove();
                return;
        }
    }

    private bool TryFindTarget(ActorInstance actor, ActorContext context, out ActorInstance? target)
    {
        target = SquashTargetRules.FindTarget(actor, context.Host.ZombieInstances, _rangeFlags,
            _attackOffsetX, _attackWidth, _nonEatingRange, _eatingRange, _vaultTargetShift,
            context.Host.IsScaryPotterLevel);
        return target is not null;
    }

    private void ApplyDamage(ActorInstance actor, ActorContext context)
    {
        var plantX = (int)MathF.Truncate(actor.X);
        var left = plantX + _attackOffsetX;
        var spec = new SquashDamageSpec(actor.Handle, actor.Row, left, left + _attackWidth,
            _damage, _damageFlags, _rangeFlags);
        actor.SquashHitCount = context.Host.SquashDamageRequest(actor, in spec);
        actor.SquashDamageApplied = true;
    }

    private void Land(ActorInstance actor, ActorContext context)
    {
        if (context.Host.IsWaterRow(actor.Row))
        {
            // Original water branch: AddReanimation(REANIM_SPLASH at mX-11,mY+20, renderOrder+1);
            // PlayFoley(FOLEY_SPLAT); PlaySample(SOUND_ZOMBIESPLASH); Die(). The installed
            // PoolSplash particle system is the data-driven stand-in for the absent splash
            // reanim; the two source sound requests keep their Foley/sample split.
            // r118 residual-b B-01: the real REANIM_SPLASH (Plant.cpp 1556) replaces the
            // pool_splash particle stand-in; offset/scale 1/1/renderOrder+1 are source values.
            // v1.0.27 A08 / 1051 Plant.cpp 1522 + 1555: rising Squash stores
            // mRenderOrder=MakeRenderOrder(PARTICLE,row,0), then the water landing
            // AddReanimation uses mRenderOrder + 1. Keep the source one-slot suborder
            // above same-row PARTICLE effects instead of tying at Particle(row).
            context.Splash(actor.X + _waterLandParticleOffsetX, actor.Y + _waterLandParticleOffsetY,
                RowBandZ.Particle(actor.Row) + 1, 1f, 1f);
            if (_waterLandCue.Length > 0)
                context.Cue(_waterLandCue);
            if (_waterSplashCue.Length > 0)
                context.Cue(_waterSplashCue);
            actor.SquashRemovedOnWaterLanding = true;
            actor.RequestRemove();
            return;
        }

        actor.State = StateDoneFalling;
        actor.StateTimer = _doneFallingTicks;
        if (_shakeTicks > 0)
            context.ScreenShake(_shakeX, _shakeY, _shakeTicks);
        if (_landCue.Length > 0)
            context.Cue(_landCue);
        if (_landParticle.Length > 0)
        {
            // R86 REVIEW22-MECH-01 / source Plant.cpp 1569-1570: roof dust mY+69, otherwise mY+80.
            // Terrain comes from the live host (no level-id branch); X and Z remain source values.
            var landOffsetY = context.Host.Terrain == TerrainKind.Roof ? _roofLandParticleOffsetY : _landParticleOffsetY;
            context.ReportParticle(_landParticle, actor.X + _landParticleOffsetX,
                actor.Y + landOffsetY, RowBandZ.Dust(actor.Row));
        }
    }

    /// <summary>
    /// PvzpAnimateCurve(startTimer,endTimer,age,from,to,curve) with FloatRoundToInt.
    /// The source reverses the timer for rising (50..20), so clamp on the warped time,
    /// not on raw ages. CURVE_EASE_IN_OUT is S(S(t)) with S(t)=3t^2-2t^3.
    /// </summary>
    public static int AnimateCurveInt(int startTimer, int endTimer, int age, int from, int to, bool easeInOut)
    {
        var warped = (age - startTimer) / (float)(endTimer - startTimer);
        float t;
        if (warped <= 0f)
            t = 0f;
        else if (warped >= 1f)
            t = 1f;
        else
            t = easeInOut ? SeedChooserLayout.EaseInOut(warped) : warped;
        return SeedChooserLayout.RoundToInt(from + (to - from) * t);
    }
}