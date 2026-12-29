using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private ProjectileDefinition? _secondaryProjectile;
    private readonly ShootDefinition? _shoot;
    private readonly ShootDefinition? _secondaryShoot;
    private readonly int _butterRollModulus;
    private readonly int _burstCount;
    // Local 1.0.0.1051: Plant::PlantInitialize 0x45DCB9..0x45DCE7 copies mLaunchRate from
    // the plant definition table at 0x69F2B0 (entry size 36, field +0x1C); entry 0
    // (PEASHOOTER) holds 0x96 = 150. Its +0x18 flag is 1, so Plant::Update calls
    // UpdateShooter 0x45F8A0 (0x4633F6), NOT the sun-producer routine 0x45F9A0.
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    // Local 1.0.0.1051 UpdateShooter 0x45F935..0x45F975: after the expiry block, when
    // mLaunchCounter==25 (0x19) Repeater (seed 7/0x34) calls FindTargetAndFire again.
    // That call is data-driven here by burstCount>1 + shoot.secondaryStartDelayTicks
    // (150-125=25). It restarts the 26-counter/45fps shooting animation; the shot itself
    // fires 25 ticks later when UpdateShooting decrements counter 26 to 1. There is no
    // ShotActive/prior-primary gate in the original. burstIntervalTicks is dead data.
    private readonly int _secondaryLaunchCounter;
    // R147 P44 CATTAIL: UpdateShooter 983-986 calls FindTargetAndFire again when the decremented
    // launch counter reaches 50 (0x32), independently of burstCount. extraLaunchCounter supplies it.
    private readonly int _extraLaunchCounter;
    // Scaredy-shroom: FoundTargetAndFire sets mShootingCounter=25 but UpdateShooting keeps
    // the counter at 1 until anim_shooting completes (loopCount>0), so the plant cannot
    // start hiding during the tail of its shot clip. The generic flag keeps ShotActive
    // (the presentation/POSTFIRE counter) alive until the clip has run its frame count.
    private readonly bool _holdShotAfterRelease;
    private readonly int _shotClipTicks;
    private int _releasedShotGeneration;
    // r60 Plant::GetPlantAttackRect: default Rect(mX+60, mY, BOARD_WIDTH, mHeight); Puff-shroom
    // is data-driven 230 wide (attackWidth=230 in its shooter params). Targeting uses the SAME
    // attack rectangle as the original FindTargetZombie; firing is impossible outside it.
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly DamageRangeFlags _rangeFlags;
    // r116 3-3 P19 THREEPEATER: one launch cycle fires at mRow and the adjacent rows served by
    // the data-declared attached heads (Plant.cpp:821-857 LaunchThreepeater, 3248-3270 and
    // 4525-4738 Fire). Each head is a ReanimAttachmentLayer with RowOffset (+1 head1 / 0 head2 /
    // -1 head3). Every attachment is always fired once the cycle starts, whether or not that
    // particular row has its own target (only the launch decision tests the in-bounds rows).
    // r127 edge-lane compensation: on the top/bottom row the outward head's lane is outside the
    // board; its projectile is mapped onto the shooter's own row as a second STRAIGHT pea
    // (MultiRowFireRules.ProjectileRow) instead of being dropped, so a volley is always three
    // independent projectiles.
    private readonly bool _multiRow;
    private readonly int _rowSpan;
    private readonly float _offRowVelocityY;
    private readonly float _offRowVelocityDecay;
    private readonly float _offRowShadowOffsetY;
    private readonly int[] _headRowOffsets;
    private bool _multiRowFired;
    // R146 P41 GATLING_PEA: Plant::UpdateShooting 3230-3236 fires four PEA within one
    // anim_shooting at mShootingCounter 68/51/35/18. Data supplies those counters; convert to
    // elapsed ShotTick (Counter - counter = 32/49/65/82). Empty = legacy single FireTick path.
    private readonly int[] _salvoFireTicks;

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _shoot = actor.Shoot;
        // W5 M3 KERNEL_PULT: FindTargetAndFire rolls Rand(4)==0 into butter state; the shot
        // keeps its selected projectile/secondary origin until UpdateShooting fires at counter1.
        _butterRollModulus = Math.Max(0, definition.GetInt("butterRollModulus", 0));
        var secondaryId = definition.GetString("secondaryProjectile", string.Empty);
        if (_butterRollModulus > 0 && !string.IsNullOrWhiteSpace(secondaryId) &&
            catalog.TryGetProjectile(secondaryId, out var secondary))
        {
            _secondaryProjectile = secondary;
            if (_shoot is { SecondaryOriginX: { } sx, SecondaryOriginY: { } sy })
            {
                _secondaryShoot = new ShootDefinition
                {
                    Layer = _shoot.Layer, Animation = _shoot.Animation, StartFrame = _shoot.StartFrame,
                    EndFrame = _shoot.EndFrame, FrameCount = _shoot.FrameCount, Rate = _shoot.Rate,
                    Counter = _shoot.Counter, OriginX = sx, OriginY = sy,
                    FireParticle = _shoot.FireParticle, FireParticleOffsetX = _shoot.FireParticleOffsetX,
                    FireParticleOffsetY = _shoot.FireParticleOffsetY, FireParticleZIndex = _shoot.FireParticleZIndex,
                    FireParticleRowZSlot = _shoot.FireParticleRowZSlot,
                };
            }
        }
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        var shotCounters = definition.GetIntList("shotCounters");
        _salvoFireTicks = _shoot is not null && shotCounters.Count > 0
            ? shotCounters.Where(c => c >= 0 && c <= _shoot.Counter)
                .Select(c => _shoot.Counter - c).Distinct().OrderBy(t => t).ToArray()
            : Array.Empty<int>();
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
        _extraLaunchCounter = Math.Max(0, definition.GetInt("extraLaunchCounter", 0));
        _holdShotAfterRelease = definition.GetBool("holdShotAfterRelease", false) && _shoot is not null;
        _shotClipTicks = _shoot is null
            ? 0
            : (int)MathF.Ceiling(_shoot.FrameCount * 100f / MathF.Max(0.01f, _shoot.Rate));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 60f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 800f));
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.Ground);
        _multiRow = definition.GetBool("multiRow", false);
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 1));
        _offRowVelocityY = definition.GetFloat("offRowVelocityY", 3.0f);
        _offRowVelocityDecay = definition.GetFloat("offRowVelocityDecay", 0.97f);
        _offRowShadowOffsetY = definition.GetFloat("offRowShadowOffsetY", 80.0f);
        // The attached heads are the data source for which rows this shooter serves and in
        // which order Fire runs (head1 rowBelow -> head2 mRow -> head3 rowAbove).
        _headRowOffsets = _multiRow && actor.Reanim is { AttachmentLayers.Count: > 0 } visual
            ? visual.AttachmentLayers.Select(layer => layer.RowOffset).ToArray()
            : Array.Empty<int>();
    }

    public string Type => "shooter";
    public bool IsMultiRow => _multiRow;
    /// <summary>True when this shooter's shot clip continues past ReleaseShot (Scaredy).</summary>
    internal bool HoldsShotUntilClipEnd => _holdShotAfterRelease;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageRangeFlags RangeFlags => _rangeFlags;

    /// <summary>Original FindTargetZombie against GetPlantAttackRect [actor.X+offset, +width], range flags gate included.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context) =>
        actor.LeftFacingShooter
            // Plant::GetPlantAttackRect 5174 SEED_LEFTPEATER: Rect(0, mY, mX, mHeight).
            ? context.Host.TryGetZombieTargetInAttackSpan(actor, 0f, actor.X, _rangeFlags, out _)
            : context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
                actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);

    private bool HasLaunchTarget(ActorInstance actor, ActorContext context) =>
        _projectile.Motion == ProjectileMotionKind.Homing
            ? context.Host.TryGetCattailTarget(actor, _rangeFlags, out _)
            : context.Host.UsesPortalCombatTargeting &&
              actor.Definition.LegacyId is "PEASHOOTER" or "CACTUS" or "REPEATER"
                ? context.Host.TryGetPortalCombatTarget(actor, _rangeFlags, out _)
                : HasTargetInAttackRect(actor, context);

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Plant::PlantInitialize 0x45DEAD..0x45DEEA: every shooter that is not a sun
        // producer rolls mLaunchCounter = Rand(mLaunchRate + 1) -> 0..150 for P_01.
        // (The halved first interval belongs to plant types 1/0x29/9, the sun producers
        // handled by UpdateProductionPlant 0x45F9A0; it is not the shooter path.)
        actor.AttackCooldown = _shoot is null ? 0 : context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = _projectile;
        actor.KernelButterPending = false;
        actor.ActiveShoot = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        _releasedShotGeneration = 0;
        _multiRowFired = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // r59: Plant::UpdateAbilities returns early while mIsAsleep. The sleeping flag is
        // owned by PlantSleepRules (SetSleeping at PlantInitialize / wake), not re-derived
        // from the stage each tick; nothing wakes on its own on a fixed-stage board.
        if (actor.Sleeping)
            return;

        if (_shoot is null)
        {
            TickLegacy(actor, context);
            return;
        }

        if (_multiRow)
        {
            // Plant::Update: UpdateShooting (mShootingCounter-- → Fire at 1) runs before
            // UpdateShooter (mLaunchCounter--). Same order as the generic path below, but
            // the pending release is handled inline at FireTick for every served row.
            if (actor.ShotActive)
                AdvanceShot(actor, context);
            actor.AttackCooldown--;
            if (actor.AttackCooldown <= 0)
            {
                actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
                actor.BurstRemaining = 0;
                if (HasMultiRowTarget(actor, context))
                    StartShot(actor, context);
            }
            return;
        }

        // Plant::Update 0x46323E calls UpdateShooting (mShootingCounter--) BEFORE
        // UpdateShooter (0x45F8A0, mLaunchCounter--). Advance the running shot animation
        // first so its release is ordered exactly like the source.
        if (actor.ShotActive)
            AdvanceShot(actor, context);

        // Plant::UpdateShooter 0x45F8A9..0x45F8CA:
        //     mLaunchCounter--;
        //     if (mLaunchCounter <= 0) mLaunchCounter = mLaunchRate - Rand(15);
        // The counter resets whether or not a target exists and consumes Rand(15) on
        // every expiry; mLaunchRate=150 -> every reset is 136..150 ticks.
        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            actor.BurstRemaining = 0;
            // 0x45F90F..0x45F917: default FindTargetAndFire(this, board, 0). @0x45EF10
            // returns false without starting anything when the row has no target. It does
            // not require an idle shooting counter: on the same tick a previous animation
            // reaches mShootingCounter==1 (UpdateShooting fires first), FindTargetAndFire
            // restarts it here for the next launch. Gating on ShotActive/ShotReleasePending
            // silently swallowed the primary launch for visual-bound actors because their
            // release happens after Step in Actor.SyncVisualFrame.
            if (HasLaunchTarget(actor, context))
                StartShot(actor, context);
        }

        // 0x45F935..0x45F975: when the decremented mLaunchCounter==25 a Repeater starts
        // its second shot animation (seedType 7/0x34), SplitPea its secondary pea (0x1c).
        // Original code falls through here after the expiry block and has no
        // ShotActive/BurstRemaining guard: the trigger runs every time the counter passes
        // 25, including the initial Rand(151) countdown when it starts at >=26. Its
        // animation then fires on its own mShootingCounter==1, 25 ticks later.
        if (_burstCount > 1 && _secondaryLaunchCounter > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            HasLaunchTarget(actor, context))
        {
            if (actor.BurstRemaining > 0)
                actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
        }
        // R147 P44 CATTAIL UpdateShooter 983-986: a second independent FindTargetAndFire at
        // mLaunchCounter==50 (44 ticks after the primary for the 136..150 reset range). It
        // starts its own shooting animation/counter; no BurstRemaining is involved.
        if (_extraLaunchCounter > 0 && actor.AttackCooldown == _extraLaunchCounter &&
            HasLaunchTarget(actor, context))
        {
            StartShot(actor, context);
        }
    }

    /// <summary>
    /// r116 3-3 LaunchThreepeater gate: FindTargetZombie(mRow) OR (RowCanHaveZombies(rowAbove)
    /// and FindTargetZombie(rowAbove)) OR (rowBelow ...). RowCanHaveZombies is the board's
    /// [0, RowCount) bound; a target in ANY served row starts the one shared attack cycle.
    /// Rows are served by the attached heads (their RowOffset), or +/-rowSpan when absent.
    /// </summary>
    private bool HasMultiRowTarget(ActorInstance actor, ActorContext context)
    {
        if (_headRowOffsets.Length > 0)
        {
            foreach (var offset in _headRowOffsets)
            {
                var row = actor.Row + offset;
                if (row < 0 || row >= context.Host.RowCount)
                    continue;
                if (context.Host.TryGetZombieTargetInRow(row, actor.X + _attackOffsetX,
                        actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _))
                    return true;
            }
            return false;
        }
        for (var offset = -_rowSpan; offset <= _rowSpan; offset++)
        {
            var row = actor.Row + offset;
            if (row < 0 || row >= context.Host.RowCount)
                continue;
            if (context.Host.TryGetZombieTargetInRow(row, actor.X + _attackOffsetX,
                    actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _))
                return true;
        }
        return false;
    }

    /// <summary>Legacy interval fallback for data-only shooters without a Shoot contract.</summary>
    private void TickLegacy(ActorInstance actor, ActorContext context)
    {
        if (actor.AttackCooldown > 0)
            actor.AttackCooldown--;
        if (actor.AttackCooldown > 0)
            return;
        if (!HasLaunchTarget(actor, context))
            return;
        FireImmediate(actor, context);
        actor.AttackCooldown = Math.Max(1, actor.Definition.AttackInterval);
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
        // Plant::FindTargetAndFire 721: a successful target acquisition ends any blink clip
        // already attached, before StartBlend/SetFramesForLayer selects the shooting clip.
        // Blocking new blinks while ShotActive is not enough: an active clip from the prior
        // tick would otherwise keep drawing over the shot animation.
        actor.PlantBlink?.EndBlink();
        if (_shoot is null)
        {
            // Legacy/data-only shooters with no animation contract keep the old fallback.
            FireImmediate(actor, context);
            actor.AttackCooldown = actor.Definition.AttackInterval;
            return;
        }

        // Every FindTargetAndFire starts a fresh animation/counter. Keep any release that
        // is already owed from the animation which just reached FireTick in this same
        // 100 Hz tick; Actor.SyncVisualFrame releases it at its own frame before seeking
        // this new generation. Clearing ShotReleasePending here lost the Repeater's
        // second pea (or, when gated on ShotActive, lost the following primary launch).
        // W5 M3 Plant.cpp 798-809: roll Rand(4)==0 when the body shoot animation starts
        // (FindTargetAndFire). Butter state shows the butter tracks and selects WEAPON_SECONDARY
        // at FireTick; the shoot still uses the same 30-counter body animation.
        if (_secondaryProjectile is not null && _butterRollModulus > 0)
        {
            actor.KernelButterPending = context.Rng.NextBelow(_butterRollModulus) == 0;
            actor.ProjectileDefinition = actor.KernelButterPending ? _secondaryProjectile : _projectile;
            actor.ActiveShoot = actor.KernelButterPending ? _secondaryShoot : null;
        }
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        // FindTargetAndFire only starts the shooting animation/counter; it does not
        // touch mLaunchCounter. The cadence counter is owned by the UpdateShooter block.
        if (!secondary && _burstCount > 1)
            actor.BurstRemaining = _burstCount - 1;
        context.Report(ActorEventType.ShotStarted, 0, _shoot.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShot(ActorInstance actor, ActorContext context)
    {
        if (_shoot is null)
            return;

        if (_multiRow)
        {
            // mShootingCounter--; Fire happens exactly when the counter reaches 1
            // (FireTick = Counter-1 elapsed ticks), then the head clips keep playing
            // PLAY_ONCE_AND_HOLD for their full 13 frames @20fps (65 ticks).
            actor.ShotTick++;
            actor.ShotFrame = actor.ShotTick * _shoot.Rate / 100f;
            if (!_multiRowFired && actor.ShotTick >= _shoot.FireTick)
            {
                _multiRowFired = true;
                FireMultiRow(actor, context);
            }
            if (actor.ShotTick > _shotClipTicks)
            {
                actor.ShotActive = false;
                actor.ShotReleasePending = false;
                _multiRowFired = false;
            }
            return;
        }

        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * _shoot.Rate / 100f;
        if (_salvoFireTicks.Length > 0)
        {
            // R146 GATLING: one generation, four independent owed releases at elapsed ticks
            // 32/49/65/82 (counter 68/51/35/18). Never fall through to the ordinary single
            // FireTick (that would add a fifth shot at counter1).
            if (actor.ShotReleasePending && actor.PendingShotTick < actor.ShotTick &&
                actor.PendingShotGeneration == actor.ShotGeneration)
            {
                // A slow render frame skipped the prior owed release; flush it before the next
                // salvo tick so no pea is lost. Normal 60 FPS play releases in SyncVisualFrame.
                ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);
            }
            if (Array.IndexOf(_salvoFireTicks, actor.ShotTick) >= 0 && !actor.ShotReleasePending)
            {
                actor.ShotReleasePending = true;
                actor.PendingShotTick = actor.ShotTick;
                actor.PendingShotFrame = actor.ShotFrame;
                actor.PendingShotGeneration = actor.ShotGeneration;
                context.Report(ActorEventType.ShotFrameReached, 0, actor.PendingShotTick,
                    (int)(actor.PendingShotFrame * 100f), 0,
                    actor.X + actor.MuzzleLocalX, actor.Y + actor.MuzzleLocalY);
            }
        }
        else if (actor.ShotFrame >= _shoot.FireFrame &&
            _releasedShotGeneration != actor.ShotGeneration &&
            !(actor.ShotReleasePending && actor.PendingShotGeneration == actor.ShotGeneration))
        {
            _releasedShotGeneration = actor.ShotGeneration;
            actor.ShotReleasePending = true;
            actor.PendingShotTick = actor.ShotTick;
            actor.PendingShotFrame = actor.ShotFrame;
            actor.PendingShotGeneration = actor.ShotGeneration;
            context.Report(ActorEventType.ShotFrameReached, 0, actor.PendingShotTick, (int)(actor.PendingShotFrame * 100f), 0,
                actor.X + actor.MuzzleLocalX, actor.Y + actor.MuzzleLocalY);
        }

        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }
        // Plant::UpdateShooting: after the fire tick mShootingCounter reaches 0, but the
        // animation still has to finish (loopCount>0) before the plant is idle again. On
        // that final update the clip has consumed _shotClipTicks advances; the state is
        // cleared on the next tick (ShotTick > _shotClipTicks), matching the original
        // decrement-then-check order.
        if (_holdShotAfterRelease && actor.ShotTick > _shotClipTicks)
        {
            actor.ShotActive = false;
            actor.ShotReleasePending = false;
            // UpdateShooting 3411-3414: the shooting clip finishing restores idle at the
            // reanim definition FPS (PlayIdleAnim(mDefinition->mFPS)) with NO fresh roll.
            PlantAnimationRates.OnShootingClipCompleted(actor);
        }
    }

    /// <summary>
    /// r116 3-3 Plant::Fire for Threepeater (Plant.cpp:4525-4543, 4589-4629, 4679-4680,
    /// 4725-4738). Origin is mX+45, mY+10 for every row. Head1 is rowBelow and head3 rowAbove;
    /// both use MOTION_THREEPEATER (initial velY +/-3.0, shadowY +/-80, falling-away velocity
    /// *=0.97 per tick) while the middle pea is the ordinary MOTION_STRAIGHT pea. Fire plays
    /// FOLEY_THROW once per head — three cue requests in the source order.
    ///
    /// r127 edge-lane compensation (port-only; original skipped out-of-range heads): every head
    /// fires. A head whose lane is outside [0, RowCount) (top row's above head, bottom row's
    /// below head) is mapped to actor.Row by MultiRowFireRules.ProjectileRow and therefore takes
    /// this method's existing row == actor.Row branch: SpawnProjectileRequest -> an ordinary
    /// MOTION_STRAIGHT pea with the same origin (mX+45,mY+10), speed, damage and hit rect as
    /// the centre pea, Torchwood-convertible like any straight pea. It is a separate projectile
    /// (own id, own hit) — never one pea with doubled damage. A flat mapping keeps the head fire
    /// order (head1, head2, head3) and the 3 Shot events / 3 cues. No RNG is consumed here.
    ///
    /// r135: the r127b 6-tick delay is removed again: all three peas leave on the original
    /// release tick. Only the COMPENSATED same-row straight pea changes its origin: it is
    /// spawned from the centre of the corresponding attached head's mouth cel
    /// (reanim.attachmentLayers[HeadIndex].mouthTrack; top row0 = head3 / ThreePeater_mouth3,
    /// bottom row5 = head1 / ThreePeater_mouth1). The host reads that head's live shoot-pose
    /// point (ReanimPlayer mouth track centre + body attach overlay, scaled to actor-local),
    /// i.e. the pose the player is actually drawing. The centre straight pea and the off-row
    /// MOTION_THREEPEATER pea keep the original mX+45,mY+10 origin.
    ///
    /// r136: that mouth point is the centre of the mouth cel, while a pea's logical (X,Y) is
    /// the top-left of its 28x28 drawn cel. Subtract the projectile's drawn-sprite centre
    /// offset (host -> BattleProjectile.ResolveDraw on the resolved texture: PEA (14,14)) so the
    /// pea BODY centre (not its top-left) starts at the mouth opening. Only this compensated
    /// straight pea is shifted; its Shot event uses the same top-left origin. If either the
    /// live mouth or the draw-centre offset is unavailable (headless hosts, no mouthTrack,
    /// no renderer, rowSpan fallback) the compensated pea keeps the original origin, so bare
    /// simulation hosts still observe three in-bounds shots at mX+45,mY+10.
    /// </summary>
    private void FireMultiRow(ActorInstance actor, ActorContext context)
    {
        var x = _shoot is { OriginX: { } ox } ? actor.X + ox : actor.X + 45f;
        var potOffsetY = ActorSimulation.PlantFirePotOffsetY(actor, context.Host);
        var y = (_shoot is { OriginY: { } oy } ? actor.Y + oy : actor.Y + 10f) + potOffsetY;
        // r127: every attached head contributes one projectile; out-of-bounds lanes are
        // compensated on the shooter's own row (same row -> straight pea branch below).
        // r136: only the Compensated shot asks the host for its mouth AND the projectile draw
        // centre offset; origin = mouth - drawCentre so the drawn pea body is centred on the mouth.
        var plan = MultiRowFireRules.PlanVolley(actor.Row, _headRowOffsets, _rowSpan,
            context.Host.RowCount);
        foreach (var shot in plan)
        {
            var shotX = x;
            var shotY = y;
            if (shot.Compensated && shot.HeadIndex >= 0 &&
                context.Host.TryGetHeadMouthPoint(actor, shot.HeadIndex, out var mouth) &&
                context.Host.TryGetProjectileDrawCenterOffset(_projectile, out var drawCentre))
            {
                shotX = actor.X + mouth.X - drawCentre.X;
                shotY = actor.Y + mouth.Y - drawCentre.Y + potOffsetY;
            }
            FireMultiRowShot(actor, context, shot.Row, shotX, shotY);
        }
    }

    /// <summary>One immediate (or released) multi-row projectile: same-row straight pea via the
    /// ordinary SpawnProjectileRequest, off-row pea via the MOTION_THREEPEATER request. Each
    /// shot owns its Shot event and cue request.</summary>
    private void FireMultiRowShot(ActorInstance actor, ActorContext context, int row, float x, float y)
    {
        if (row == actor.Row)
        {
            context.Host.SpawnProjectileRequest(actor, _projectile, x, y, row, 1);
        }
        else
        {
            var velocityY = row < actor.Row ? -_offRowVelocityY : _offRowVelocityY;
            var shadowOffset = row < actor.Row ? _offRowShadowOffsetY : -_offRowShadowOffsetY;
            context.Host.SpawnThreepeaterProjectileRequest(actor, _projectile, x, y, row,
                velocityY, shadowOffset, _offRowVelocityDecay);
        }
        context.Report(ActorEventType.Shot, 0, actor.ShotTick, (int)(actor.ShotFrame * 100f), 0, x, y);
        foreach (var cue in CuesFor(_projectile))
            context.Cue(cue);
    }

    private void FireImmediate(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = ActorSimulation.AdjustPlantFireOriginY(actor, context.Host, actor.Y + actor.MuzzleLocalY);
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        foreach (var cue in CuesFor(_projectile))
            context.Cue(cue);
    }

    /// <summary>W5 P_33 Plant::Fire 4564-4568, 4658-4723 for MOTION_LOBBED. Called at the fire
    /// tick (UpdateShooting mShootingCounter==1 → FindTargetZombie(mRow, weapon) → Fire) so
    /// the lead/range use the live target at the release tick, not the earlier launch tick.</summary>
    internal void ReleaseLobbedShot(ActorInstance actor, IActorHost host, float x, float y,
        ProjectileDefinition? activeProjectile = null)
    {
        var firedProjectile = activeProjectile ?? _projectile;
        // R87: the shared Plant::Fire pot tail is applied once in ActorSimulation.ReleaseShot
        // (fixed mPlantCol via CellColumn(actor)); never subtract again for lobbed shots.
        float rangeX, rangeY;
        if (host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
                actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out var target))
        {
            var zombie = host.FindActor(target.Handle);
            var body = zombie is not null
                ? ZombieBodySpan.From(zombie)
                : ZombieAttackRules.BodyForTarget(target, host.ZombieInstances);
            // R52 source Zombie::ZombieTargetLeadX 3939-3958: integer mZombieRect.mX +
            // mWidth/2 (integer division). Same form as SquashTargetRules/World4SplitStar.
            var centerX = (int)target.X + (int)body.Left + ((int)body.Width) / 2;
            var zTop = target.Y + (zombie is { } zTarget ? zTarget.BodyTopOffset : target.Definition.Melee?.BodyTop ?? 0f);
            var lead = 0f;
            if (zombie is not null)
            {
                // Zombie::ZombieTargetLeadX 3939-3958: current rect centre minus mVelX*50
                // (chilled .4, walking backwards negates, ZombieNotWalking zeroes).
                var speed = zombie.Speed;
                if (zombie.ChilledTicks > 0)
                    speed *= 0.4f; // CHILLED_SPEED_FACTOR
                if (ZombieAttackRules.IsWalkingBackwards(zombie))
                    speed = -speed;
                if (TargetNotWalking(zombie))
                    speed = 0f;
                lead = speed * 50f;
                zTop = (int)(zombie.Y - zombie.Altitude) + zombie.BodyTopOffset;
            }
            rangeX = centerX - lead - x - 30f;
            rangeY = zTop - y;
            if (zombie is not null)
            {
                if (zombie.Phase == ActorPhase.DolphinRiding)
                    rangeX -= 60f;
                if (zombie.Definition.Pogo is not null && zombie.HasObject)
                    rangeX -= 60f; // POGO carrying its stick
                if (zombie.Definition.HasComponent("snorkel") && zombie.InPool && !zombie.IsEating)
                    rangeX -= 40f;
                if (zombie.IsBossZombie)
                    rangeY = host.GetGridPixelY(8, actor.Row) - y;
            }
        }
        else
        {
            rangeX = 700f - x;
            rangeY = 0f;
        }
        if (rangeX < firedProjectile.LobbedMinRangeX)
            rangeX = firedProjectile.LobbedMinRangeX;
        var div = MathF.Max(1f, firedProjectile.LobbedRangeDivisorTicks);
        host.SpawnLobbedProjectileRequest(actor, firedProjectile, x, y, actor.Row, rangeX / div, 0f,
            rangeY / div + firedProjectile.LobbedVelocityZBase, firedProjectile.LobbedAccelerationZ, _rangeFlags);
        // UpdateShooting 3288-3302: butter state is reset to NOTREADY at FireTick after firing
        // WEAPON_SECONDARY; kernel tracks return. The next StartShot rolls Rand(4) again.
        if (_secondaryProjectile is not null)
        {
            actor.KernelButterPending = false;
            actor.ProjectileDefinition = _projectile;
            actor.ActiveShoot = null;
        }
    }

    /// <summary>Zombie::ZombieNotWalking 3961-4028 for the lead formula's common 5-1 states
    /// (walking, eating, frozen, bungee, grave riser). The rare Gargantuar/Digger/Dancer
    /// phases are not reachable in this milestone.</summary>
    private static bool TargetNotWalking(ActorInstance z)
    {
        if (z.IceTrapTicks > 0 || z.IsEating || z.GraveRising || z.IsBungeeZombie ||
            z.IsBossZombie || z.IsCatapultZombie)
            return true;
        return z.Phase is ActorPhase.Idle or ActorPhase.Attacking or ActorPhase.Vaulting or
            ActorPhase.Submerged or ActorPhase.EnteringPool or ActorPhase.SledRiding or
            ActorPhase.SledCrashing or ActorPhase.DolphinIntoPool or ActorPhase.DolphinRiding or
            ActorPhase.DolphinInJump or ActorPhase.BalloonPopping;
    }

    // Fire audio is data: every projectile's FireCues are the actual AudioDirector cues.
    // An omitted list has no projectile-id switch; it defaults to the ordinary throw cue.
    internal static IReadOnlyList<string> CuesFor(ProjectileDefinition projectile) =>
        projectile.FireCues.Count > 0 ? projectile.FireCues : new[] { "shoot" };
}
