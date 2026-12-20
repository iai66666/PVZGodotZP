using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private readonly ShootDefinition? _shoot;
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
    // r127b: only the port-only edge-lane compensation pea (the off-board head mapped onto the
    // shooter's own row) is released a few 100 Hz ticks after the immediate volley. Data:
    // shooter.edgeCompensationDelayTicks (P_19 = 6 ticks = 60 ms at the fixed 100 Hz step).
    // 0/absent = the r127 same-tick behaviour. The delay is counted down in Tick() only, so
    // pause / Engine.TimeScale / frame rate cannot change when the pea appears, and scheduling
    // it never consumes RNG. The queue lives on this per-actor component instance (derived
    // state rebuilt by the deterministic action replay; mid-level snapshots store seed+actions).
    private readonly int _edgeCompensationDelayTicks;
    private readonly List<PendingEdgeShot> _pendingEdgeShots = new();
    private struct PendingEdgeShot
    {
        public int Row;
        public float X;
        public float Y;
        public int TicksRemaining;
    }

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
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
        _edgeCompensationDelayTicks = Math.Max(0, definition.GetInt("edgeCompensationDelayTicks", 0));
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
    /// <summary>r127b: delay (100 Hz ticks) applied only to the edge-lane compensation straight pea.</summary>
    public int EdgeCompensationDelayTicks => _edgeCompensationDelayTicks;
    /// <summary>r127b: delayed compensated peas waiting to be released by future Tick()s.</summary>
    public int PendingEdgeShotCount => _pendingEdgeShots.Count;
    /// <summary>r127b: remaining 100 Hz ticks of the first pending compensated pea (0 if none).</summary>
    public int PendingEdgeShotTicksRemaining => _pendingEdgeShots.Count > 0 ? _pendingEdgeShots[0].TicksRemaining : 0;

    /// <summary>Original FindTargetZombie against GetPlantAttackRect [actor.X+offset, +width], range flags gate included.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context) =>
        context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Plant::PlantInitialize 0x45DEAD..0x45DEEA: every shooter that is not a sun
        // producer rolls mLaunchCounter = Rand(mLaunchRate + 1) -> 0..150 for P_01.
        // (The halved first interval belongs to plant types 1/0x29/9, the sun producers
        // handled by UpdateProductionPlant 0x45F9A0; it is not the shooter path.)
        actor.AttackCooldown = _shoot is null ? 0 : context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = _projectile;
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
        _pendingEdgeShots.Clear();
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
            // r127b: pending compensated peas count down on the fixed 100 Hz simulation tick.
            // AdvanceShot ran first, so at the release tick ShotTick/ShotFrame already equal the
            // frame of the tick the delayed pea appears on (34+delay at the standard 20 fps clip).
            AdvancePendingEdgeShots(actor, context);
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
            if (HasTargetInAttackRect(actor, context))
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
            HasTargetInAttackRect(actor, context))
        {
            if (actor.BurstRemaining > 0)
                actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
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
        if (!HasTargetInAttackRect(actor, context))
            return;
        FireImmediate(actor, context);
        actor.AttackCooldown = Math.Max(1, actor.Definition.AttackInterval);
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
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
        if (actor.ShotFrame >= _shoot.FireFrame &&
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
    /// r127b: the compensated same-row straight pea alone is scheduled into the per-actor
    /// pending queue and released _edgeCompensationDelayTicks (data: 6) 100 Hz ticks later.
    /// The off-row MOTION_THREEPEATER pea and the centre straight pea still leave on the
    /// original release tick. A delay of 0 keeps the r127 same-tick path exactly.
    /// </summary>
    private void FireMultiRow(ActorInstance actor, ActorContext context)
    {
        var x = _shoot is { OriginX: { } ox } ? actor.X + ox : actor.X + 45f;
        var y = _shoot is { OriginY: { } oy } ? actor.Y + oy : actor.Y + 10f;
        // r127: every attached head contributes one projectile; out-of-bounds lanes are
        // compensated on the shooter's own row (same row -> straight pea branch below).
        // r127b: only the Compensated (mapped out-of-board head) shot takes the delayed path.
        var plan = MultiRowFireRules.PlanVolley(actor.Row, _headRowOffsets, _rowSpan,
            context.Host.RowCount);
        foreach (var shot in plan)
        {
            if (shot.Compensated && _edgeCompensationDelayTicks > 0)
            {
                // +1 because AdvancePendingEdgeShots runs later in this same Tick: the volley
                // tick consumes one and the pea appears exactly delay ticks after this tick.
                _pendingEdgeShots.Add(new PendingEdgeShot
                {
                    Row = shot.Row, X = x, Y = y,
                    TicksRemaining = _edgeCompensationDelayTicks + 1,
                });
                continue;
            }
            FireMultiRowShot(actor, context, shot.Row, x, y);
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

    /// <summary>
    /// r127b: release pending edge-compensation straight peas once their 100 Hz tick countdown
    /// reaches zero. Called once per multi-row simulation Tick after AdvanceShot. The origin
    /// (mX+45,mY+10) is the one captured at the volley, so the delayed pea has exactly the same
    /// projectile definition, speed, damage, hit rect and Torchwood eligibility as the centre
    /// straight pea; it reports its own Shot event at the current ShotTick/ShotFrame and its own
    /// cue. If the owner is no longer alive / already requested removal the queue is dropped
    /// (plant removed before the delay = no shot). No RNG is consumed.
    /// </summary>
    private void AdvancePendingEdgeShots(ActorInstance actor, ActorContext context)
    {
        if (_pendingEdgeShots.Count == 0)
            return;
        if (!actor.IsAlive || actor.RemoveRequested)
        {
            _pendingEdgeShots.Clear();
            return;
        }
        for (var i = 0; i < _pendingEdgeShots.Count; )
        {
            var pending = _pendingEdgeShots[i];
            pending.TicksRemaining--;
            if (pending.TicksRemaining <= 0)
            {
                _pendingEdgeShots.RemoveAt(i);
                FireMultiRowShot(actor, context, pending.Row, pending.X, pending.Y);
            }
            else
            {
                _pendingEdgeShots[i] = pending;
                i++;
            }
        }
    }

    private void FireImmediate(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = actor.Y + actor.MuzzleLocalY;
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        foreach (var cue in CuesFor(_projectile))
            context.Cue(cue);
    }

    // Fire audio is data: every projectile's FireCues are the actual AudioDirector cues.
    // An omitted list has no projectile-id switch; it defaults to the ordinary throw cue.
    internal static IReadOnlyList<string> CuesFor(ProjectileDefinition projectile) =>
        projectile.FireCues.Count > 0 ? projectile.FireCues : new[] { "shoot" };
}
