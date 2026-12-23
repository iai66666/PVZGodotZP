using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 4-1 Z_16 JACK_IN_THE_BOX_ZOMBIE contract. Every number is source evidence from
/// PvZ-Portable Zombie.cpp:499-522 (Initialize), 2036-2083 (UpdateZombieJackInTheBox),
/// 4311-4390 (mPhaseCounter decrement), 7467-7524 (start/stop song), 7977-7980 (popping
/// TakeDamage early return), 8065-8086 (CanBeFrozen exclusion), 8668-8724 (ApplyBurn).
/// The component never inspects actor/legacy/level ids.
/// </summary>
public sealed class JackInTheBoxDefinition
{
    public int DistanceMin { get; set; } = 450;
    public int DistanceRandomRange { get; set; } = 300;
    public int EarlyExplosionDivisor { get; set; } = 20;
    public int EarlyExplosionDistanceDivisor { get; set; } = 3;
    public int LimpSpeedFactor { get; set; } = 2;
    public int PopTicks { get; set; } = 110;
    public int SurpriseCounter { get; set; } = 80;
    public string StartCue { get; set; } = "jackinthebox";
    public string PopStartCue { get; set; } = "boing";
    public string SurpriseCue { get; set; } = "jack_surprise";
    public string ExplosionCue { get; set; } = "explosion";
    public string PopAnimation { get; set; } = "anim_pop";
    public int PopBlendTicks { get; set; } = 20;
    public float PopRateFps { get; set; } = 28f;
    public int AnimTicksPerFrame { get; set; } = 6;
    public int ScaryPotterPhaseCounter { get; set; } = 10;
    public float CenterOffsetX { get; set; } = 60f;
    public float CenterOffsetY { get; set; } = 60f;
    public float ZombieRadius { get; set; } = 115f;
    public int RowSpan { get; set; } = 1;
    public float PlantRadius { get; set; } = 90f;
    public int NormalZombieFlags { get; set; } = 255;
    public int MindControlledZombieFlags { get; set; } = 127;
    public bool Burn { get; set; } = true;
    public string ExplosionParticle { get; set; } = "jack_explode";
    public int ExplosionParticleZ { get; set; } = 400000;
    public int ShakeX { get; set; } = 4;
    public int ShakeY { get; set; } = -6;
    public int ShakeTicks { get; set; } = 12;
    /// <summary>Zombie::Animate 4984-4988: aLeftHandTime = aRightHandTime = 0.53 (not .14/.68).</summary>
    public List<float> EatTimedEvents { get; set; } = new() { 0.53f, 0.53f };
    /// <summary>Plant.cpp 1944-1958 Magnet pull: ReanimShowPrefix(..., HIDDEN) for box and handle.</summary>
    public List<string> MagnetHideTrackPrefixes { get; set; } = new() { "Zombie_jackbox_box", "Zombie_jackbox_handle" };
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Z_16 Jack-in-the-box state machine. State 0 RUNNING: mPhaseCounter counts down exactly like
/// Zombie::Update 4347-4350 (skipped while IceTrapTicks &gt; 0). On 0 with a head it switches to
/// State 1 POPPING for 110 ticks, stops the loop song, plays SOUND_BOING/anim_pop(blend 20, 28fps),
/// plays JACK_SURPRISE at counter 80, then explodes at 0 and DieNoLoot()s. State 2 DISARMED is the
/// Magnet takeout (Plant.cpp 1944-1958): only reachable while RUNNING, rerolls speed and drops the
/// box/handle tracks (presentation). No damage is taken in POPPING (TakeDamage 7977-7980): the
/// component owns ActorInstance.DamageImmune; ApplyBurn intentionally bypasses it. Ice-shroom may
/// still apply chilled directly but CanBeFrozen is false for Popping (8065-8086).
/// </summary>
public sealed class JackInTheBoxComponent : IPreTickActorComponent
{
    public const int StateRunning = 0;
    public const int StatePopping = 1;
    public const int StateDisarmed = 2;
    private readonly JackInTheBoxDefinition _spec;
    private bool _songPlaying;

    public JackInTheBoxComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.JackInTheBox ?? throw new InvalidOperationException($"{actor.Id} jackInTheBox component has no jackInTheBox data block");
    }

    public string Type => "jackInTheBox";
    public JackInTheBoxDefinition Spec => _spec;
    public bool SongPlaying => _songPlaying;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateRunning;
        actor.StateTimer = 0;
        actor.WalkBlocked = false;
        actor.DamageImmune = false;
        actor.AnimTicksPerFrame = _spec.AnimTicksPerFrame;
        _songPlaying = false;
        // Zombie::Initialize switch 499-522 runs for previews too (off-board IsOnBoard() only
        // gates mZombiePhase, not the aDistance/Rand(20) draws). Keep the shared-RNG stream exact.
        var distance = _spec.DistanceMin + context.Rng.NextBelow(Math.Max(1, _spec.DistanceRandomRange));
        if (_spec.EarlyExplosionDivisor > 0 && context.Rng.NextBelow(_spec.EarlyExplosionDivisor) == 0)
            distance /= Math.Max(1, _spec.EarlyExplosionDistanceDivisor);
        actor.StateTimer = InitialPhaseCounter(distance, actor.Speed, _spec);
        if (context.Host.IsScaryPotterLevel)
            actor.StateTimer = _spec.ScaryPotterPhaseCounter;
        // IsOnBoard(): spawn song at the Zombie::Initialize tail (StartZombieSound 7467-7482).
        if (!actor.IsPreview && actor.AiEnabled)
            StartSong(actor, context);
    }

    /// <summary>Zombie.cpp 509: static_cast&lt;int&gt;(aDistance / mVelX) * ZOMBIE_LIMP_SPEED_FACTOR.
    /// aDistance and mVelX are float-divided, truncated to int FIRST, then multiplied by 2.</summary>
    public static int InitialPhaseCounter(int distance, float speed, JackInTheBoxDefinition spec)
    {
        if (!(speed > 0f)) return 0;
        return (int)((float)distance / speed) * Math.Max(1, spec.LimpSpeedFactor);
    }

    public void Tick(ActorInstance actor, ActorContext context) { }

    public void PreTick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || actor.State == StateDisarmed)
            return;
        if (!actor.IsAlive)
        {
            StopSong(actor, context.Host);
            return;
        }
        // IsImmobilizied(): mIceTrapCounter &gt; 0 stops the mPhaseCounter decrement AND
        // StopZombieSound at HitIceTrap 8417; RemoveIceTrap 8389 restarts it. Butter is not
        // implemented by this port (no kernel-pult in W4 scope).
        if (actor.IceTrapTicks > 0)
        {
            StopSong(actor, context.Host);
            return;
        }
        if (actor.State == StateRunning)
        {
            if (actor.HeadDropped) StopSong(actor, context.Host);
            else StartSong(actor, context);
        }
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        if (actor.State == StateRunning)
        {
            if (actor.StateTimer <= 0 && !actor.HeadDropped)
                EnterPopping(actor, context);
        }
        else if (actor.State == StatePopping)
        {
            if (actor.StateTimer == _spec.SurpriseCounter && !string.IsNullOrEmpty(_spec.SurpriseCue))
                context.Cue(_spec.SurpriseCue);
            if (actor.StateTimer <= 0)
                Explode(actor, context);
        }
    }

    private void EnterPopping(ActorInstance actor, ActorContext context)
    {
        actor.State = StatePopping;
        actor.StateTimer = _spec.PopTicks;
        actor.DamageImmune = true;
        actor.WalkBlocked = true;
        StopSong(actor, context.Host);
        if (!string.IsNullOrEmpty(_spec.PopStartCue))
            context.Cue(_spec.PopStartCue);
    }

    private void Explode(ActorInstance actor, ActorContext context)
    {
        if (!string.IsNullOrEmpty(_spec.ExplosionCue))
            context.Cue(_spec.ExplosionCue);
        var centerX = actor.X + _spec.CenterOffsetX;
        var centerY = actor.Y + _spec.CenterOffsetY;
        if (actor.MindControlled)
        {
            // Zombie.cpp 2063-2066: mind-controlled Jack only kills ordinary zombies (flags 127),
            // never plants. Board::KillAllZombiesInRadius(..., rowSpan 1, burn=true, 127).
            context.Host.KillAllZombiesInRadiusRequest(actor, centerX, centerY, _spec.ZombieRadius,
                _spec.RowSpan, _spec.Burn, _spec.MindControlledZombieFlags);
        }
        else
        {
            // 2067-2071: normal Jack passes 255. ONLY_MINDCONTROLLED = bit7, so EffectedByDamage
            // (8088-8101) makes 255 hit only mind-controlled zombies; plants always die.
            context.Host.KillAllZombiesInRadiusRequest(actor, centerX, centerY, _spec.ZombieRadius,
                _spec.RowSpan, _spec.Burn, _spec.NormalZombieFlags);
            context.Host.KillAllPlantsInRadiusRequest(actor, centerX, centerY, _spec.PlantRadius);
        }
        if (!string.IsNullOrEmpty(_spec.ExplosionParticle))
            context.ReportParticle(_spec.ExplosionParticle, centerX, centerY, _spec.ExplosionParticleZ);
        context.ScreenShake(_spec.ShakeX, _spec.ShakeY, _spec.ShakeTicks);
        // DieNoLoot(): source removes body/overlays, sets mDead and does NOT DropLoot.
        actor.DieWithLoot();
        context.Report(ActorEventType.Died, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y);
        // IsScaryPotterLevel(): challenge-side chain; no-op default until 4-5 exists.
        context.Host.ScaryPotterJackExplodeRequest(actor, centerX, centerY);
    }

    /// <summary>Plant.cpp 1944-1958: MagnetShroom can remove the box only from RUNNING.
    /// StopZombieSound; PickRandomSpeed; phase becomes PHASE_ZOMBIE_NORMAL; hide
    /// Zombie_jackbox_box* and Zombie_jackbox_handle. Returns false for any other state so
    /// a popping / frozen / headless Jack cannot be disarmed.</summary>
    public bool TryDisarmForMagnet(ActorInstance actor, IActorHost host)
    {
        if (actor.State != StateRunning || !actor.IsAlive || actor.HeadDropped)
            return false;
        StopSong(actor, host);
        actor.GetComponent<WalkerComponent>()?.RerollSpeed(actor, host);
        actor.State = StateDisarmed;
        actor.StateTimer = 0;
        actor.DamageImmune = false;
        actor.WalkBlocked = false;
        return true;
    }

    /// <summary>StopZombieSound at DropHead/DieNoLoot/step-death. Idempotent.</summary>
    public void StopSongIfPlaying(ActorInstance actor, IActorHost host) => StopSong(actor, host);

    private void StartSong(ActorInstance actor, ActorContext context)
    {
        if (_songPlaying || string.IsNullOrEmpty(_spec.StartCue)) return;
        context.Cue(_spec.StartCue);
        _songPlaying = true;
    }

    private void StopSong(ActorInstance actor, IActorHost host)
    {
        if (!_songPlaying) return;
        _songPlaying = false;
        host.StopCue(_spec.StartCue);
    }
}

/// <summary>
/// W4 4-1 P_26 PLANTERN: PlantInitialize 413-426 (mStateCountdown=50; attached PARTICLE_LANTERN_SHINE
/// at (mX+40,mY+40) on RENDER_LAYER_FOG+1; PlaySample SOUND_PLANTERN only when in play).
/// Plant::Update 2547-2548 decrements the countdown every awake tick. The actual fog clearing is
/// Board::UpdateFog 7382-7397 and is owned by the fog runtime (queries existing P_26 PLANTERN).
/// This component only owns the observed Plant-side state; it has no damage/attack.
/// </summary>
public sealed class PlanternComponent : IActorComponent
{
    private readonly int _initialCountdown;
    private readonly string _particle;
    private readonly float _offsetX;
    private readonly float _offsetY;
    private readonly int _zIndex;
    private readonly string _soundCue;
    private readonly int _launchRate;

    public PlanternComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _initialCountdown = Math.Max(0, definition.GetInt("initialCountdown", 50));
        _particle = definition.GetString("particle", "lantern_shine");
        _offsetX = definition.GetFloat("particleOffsetX", 40f);
        _offsetY = definition.GetFloat("particleOffsetY", 40f);
        _zIndex = definition.GetInt("particleZIndex", 500001);
        _soundCue = definition.GetString("soundCue", "plantern");
        _launchRate = Math.Max(0, actor.AttackInterval);
    }

    public string Type => "plantern";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled) return;
        // PlantInitialize 190-196: every plant with launchRate &gt; 0 that does not MakeSun rolls
        // mLaunchCounter = RandRangeInt(0, mLaunchRate); Plantern's 2500 is never read again but
        // the draw is part of the original shared RNG stream. ShooterComponent does this for
        // shooters; Plantern has no shooter component, so it is done here.
        if (_launchRate > 0) _ = context.Rng.NextBelow(_launchRate + 1);
        actor.StateTimer = _initialCountdown;
        // PlantInitialize 417-420: attached for the plant's whole lifetime (source calls it once).
        if (!string.IsNullOrEmpty(_particle))
            context.ReportParticle(_particle, actor.X + _offsetX, actor.Y + _offsetY, _zIndex);
        // PlantInitialize 421-424: PlaySample(SOUND_PLANTERN) only for an in-play plant.
        if (!string.IsNullOrEmpty(_soundCue)) context.Cue(_soundCue);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled) return;
        if (actor.Sleeping || actor.Squished) return;
        if (actor.StateTimer > 0) actor.StateTimer--;
    }
}

/// <summary>Shared radius geometry for the Jack explosion (Board.cpp 9034-9049, 9372-9420).</summary>
public static class JackExplosionRules
{
    public const float PlantRectLeft = 10f;
    public const float PlantRectWidth = 60f;
    public const float PlantRectHeight = 80f;

    /// <summary>Plant::GetPlantRect default: Rect(mX+10, mY, 60, 80). Board::KillAllPlantsInRadius
    /// tests GetCircleRectOverlap(radius) against this rect: nearest rect point distance² &lt;= r².
    /// (Tall-nut/Pumpkin special rects are outside 4-1 and not implemented yet.)</summary>
    public static bool OverlapsPlantBody(float centerX, float centerY, float radius, float plantX, float plantY)
    {
        var left = plantX + PlantRectLeft;
        var right = left + PlantRectWidth;
        var nearestX = Math.Clamp(centerX, left, right);
        var nearestY = Math.Clamp(centerY, plantY, plantY + PlantRectHeight);
        var dx = centerX - nearestX;
        var dy = centerY - nearestY;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>r153: the same circle check against the live plant's Plant::GetPlantRect
    /// (tall-nut / pumpkin special spans included).</summary>
    public static bool OverlapsPlantBody(float centerX, float centerY, float radius, ActorInstance plant) =>
        PlantStackRules.CircleOverlapsPlant(plant, centerX, centerY, radius);
}
