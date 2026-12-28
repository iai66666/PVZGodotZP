using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Extra damage-routing flags for the shared combat API. The two original armor-routing
/// bits keep the names and bit positions of Zombie::TakeDamage's DamageFlags; HelmetOnly
/// is the Wall-nut Bowling helmet-hit path (Zombie::TakeHelmDamage), which is deliberately
/// not the normal TakeDamage overflow path.
/// </summary>
[Flags]
public enum DamageFlags
{
    None = 0,
    /// <summary>Original DAMAGE_BYPASSES_SHIELD (bit 0): shield is skipped; helmet/body still take damage.</summary>
    BypassShield = 1 << 0,
    /// <summary>Original DAMAGE_HITS_SHIELD_AND_BODY (bit 1): shield absorbs, then the full damage still hits helmet/body.</summary>
    HitsShieldAndBody = 1 << 1,
    /// <summary>Original DAMAGE_FREEZE (bit 2, value 4): TakeBodyDamage ApplyChill(false).</summary>
    Freeze = 1 << 2,
    /// <summary>
    /// Original DAMAGE_DOESNT_CAUSE_FLASH (bit 3, value 8). TakeShieldDamage / TakeHelmDamage /
    /// TakeBodyDamage skip the just-got-shot flash, and TakeShieldDamage also skips its shield
    /// recoil and FOLEY_SHIELD_HIT (local 0x530bc0 checks (flags &amp; 8) == 0 before both).
    /// </summary>
    DoesntCauseFlash = 1 << 3,
    /// <summary>
    /// Original DAMAGE_DOESNT_LEAVE_BODY (bit 4, value 16): used by the 0x12 burn/explosion
    /// TakeDamage call. A lethal hit removes the zombie without the normal death clip and
    /// DropHead/DropArm skip their limb particles. (Boss/Gargantuar keep their death clip.)
    /// </summary>
    DoesntLeaveBody = 1 << 4,
    /// <summary>
    /// Non-original routing flag for the TakeHelmDamage path: subtract min(HelmetHealth, damage)
    /// from the helmet only. Overflow is discarded; shield, body health, limb thresholds and
    /// death are never touched. On a target without a helmet this is a no-op (0 absorbed).
    /// </summary>
    HelmetOnly = 1 << 6,
    /// <summary>
    /// Non-original routing flag for the shared combat API: route the hit through
    /// Zombie::ApplyBurn (local 1.0.0.1051 FUN_00532b70) instead of plain damage subtraction.
    /// Board::KillAllZombiesInRadius(..., burn=true) at 0x41d8a0 (CherryBomb 0x4666a0 seed2,
    /// Jalapeno, Explode-o-nut) takes this path. ApplyBurn looks only at BODY health:
    /// body &lt; BurnDefinition.Threshold (default 1800) -&gt; charred death (armor ignored),
    /// otherwise it runs the original TakeDamage(1800, 0x12) without charred death.
    /// </summary>
    Burn = 1 << 7,
    /// <summary>Original DAMAGE_SPIKE (bit 5, value 32): Spikeweed / Spikerock hits. Zamboni
    /// flat-tires (wheelie death) and the bobsled helm breaks on it (ZamboniDeath 6507-6532,
    /// TakeHelmDamage/_DropHelm 7710-7713).</summary>
    Spike = 1 << 5,
}

/// <summary>
/// Original DamageRangeFlags bits (EN ConstEnums.h / GOTY ConstEnums.h 258-268) used by
/// Plant::GetDamageRangeFlags / Zombie::EffectedByDamage. The local EN EffectedByDamage
/// compares (flags >> 4) &amp; 1 for PHASE_POLEVAULTER_IN_VAULT; 127 is the Cherry/Doom/
/// Jalapeno/Cob mask (bits 0..6), 1 the ordinary pea/snow-pea mask, 9 the mushroom/fume
/// mask and 77 the Potato Mine mask (no bit4).
/// </summary>
[Flags]
public enum DamageRangeFlags
{
    None = 0,
    Ground = 1 << 0,
    Flying = 1 << 1,
    Submerged = 1 << 2,
    Dog = 1 << 3,
    OffGround = 1 << 4,
    Dying = 1 << 5,
    Underground = 1 << 6,
    OnlyMindControlled = 1 << 7,
    All = Ground | Flying | Submerged | Dog | OffGround | Dying | Underground,
}

/// <summary>
/// Shared Zombie::EffectedByDamage reach predicate (local EN 0x531A80; GOTY Zombie.cpp:8088-
/// 8165). The project has no flying/underground/only-mindcontrolled phases yet; the
/// off-ground check is the Vaulting phase (PHASE_POLEVAULTER_IN_VAULT): only range flags
/// carrying DAMAGES_OFF_GROUND (bit4, 16) may hit it. Mind-controlled zombies are excluded
/// unless the source carries DAMAGES_ONLY_MINDCONTROLLED (bit7, 128), exactly as the original
/// EffectedByDamage's ONLY_MINDCONTROLLED branch. Callers still do their own IsAlive/row/
/// geometry checks; this helper is the single reach gate.
/// </summary>
public static class CombatEligibility
{
    public static bool EffectedByDamage(ActorPhase phase, bool mindControlled, DamageRangeFlags rangeFlags, bool sourceSubmerged = false, bool flying = false, bool underground = false, bool offGroundOnly = false)
    {
        var onlyMindControlled = rangeFlags.HasFlag(DamageRangeFlags.OnlyMindControlled);
        if (onlyMindControlled ? !mindControlled : mindControlled)
            return false;
        if (phase == ActorPhase.SledRiding)
            return false; // Zombie::EffectedByDamage 8137-8140 (only the bobsled lead is hittable)
        // W4 Z_18: PHASE_DIGGER_RISING / TUNNELING_PAUSE_WITHOUT_AXE / RISE_WITHOUT_AXE
        // (Zombie.cpp 8144-8155) are off-ground classes. PHASE_DIGGER_TUNNELING (8169-8173)
        // is underground and is reached ONLY by DAMAGES_UNDERGROUND (64).
        if (offGroundOnly || phase is ActorPhase.Vaulting or ActorPhase.EnteringPool or ActorPhase.SledCrashing
            or ActorPhase.DolphinIntoPool or ActorPhase.DolphinInJump or ActorPhase.BalloonPopping)
            return rangeFlags.HasFlag(DamageRangeFlags.OffGround);
        if (underground)
            return rangeFlags.HasFlag(DamageRangeFlags.Underground);
        // r116 3-3 Zombie::EffectedByDamage 8163-8180: a submerged Snorkel is reached only by
        // sources carrying DAMAGES_SUBMERGED; GROUND-only (peas, fume 9, chomper 9), squash 13
        // and potato-mine 77 include the bit, ordinary shooters 1 do not.
        if (phase == ActorPhase.Submerged)
            return rangeFlags.HasFlag(DamageRangeFlags.Submerged);
        // r118 A-03: source submerged = ZOMBIE_SNORKEL && mInPool && !mIsEating (8163).
        // A Snorkel that has begun OUT_OF_POOL is PHASE_SNORKEL_WALKING while mInPool is still
        // true for the 45-tick rise; it must remain reachable only by SUBMERGED-capable weapons.
        if (sourceSubmerged)
            return rangeFlags.HasFlag(DamageRangeFlags.Submerged);
        // r144 / Zombie.cpp 8175-8180: a flying target is reached only by damage masks carrying
        // DAMAGES_FLYING (bit 1). GROUND-only (1) / 9 / 13 / 77 etc. do not reach it. When the
        // target is NOT flying, the original final line needs the GROUND bit; to keep every
        // pre-existing legacy mask working exactly as before we only reject the non-ground
        // masks that carry the FLYING bit (Cactus high PRIMARY=2 is the first such mask).
        if (flying)
            return rangeFlags.HasFlag(DamageRangeFlags.Flying);
        if (rangeFlags.HasFlag(DamageRangeFlags.Flying) && !rangeFlags.HasFlag(DamageRangeFlags.Ground))
            return false;
        return true;
    }

    /// <summary>Original EffectedByDamage against a live actor, including Snorkel mInPool and the
    /// generic IsFlying() input (r144: ActorInstance.Flying).</summary>
    public static bool EffectedByDamage(ActorInstance zombie, DamageRangeFlags rangeFlags)
    {
        if (zombie.IsZombie && zombie.IsBungeeZombie && zombie.BungeePhase is not (6 or 7))
            return false; // Zombie.cpp 8107-8110
        if (zombie.BungeeDropImmune)
            return false; // Zombie.cpp 8112-8115
        // R163 GOTY Zombie::EffectedByDamage 8212-8226: PHASE_IMP_GETTING_THROWN is in the
        // off-ground class: return TestBit(flags, DAMAGES_OFF_GROUND=16). LANDING(72) is NOT in
        // that list and falls through to the ordinary target rules.
        if (zombie.IsZombie && zombie.Definition.HasComponent("imp") && zombie.State == ImpComponent.StateThrown)
            return rangeFlags.HasFlag(DamageRangeFlags.OffGround);
        // R163 Zombie.cpp 8117-8135: a boss is damageable only while its head is down
        // (PHASE_BOSS_HEAD_IDLE_BEFORE_SPIT 87, HEAD_IDLE_AFTER_SPIT 88, HEAD_SPIT 89).
        // HeadEnter/HeadLeave are excluded by the last phase test in the source, and all
        // standing/attack phases (Enter/Idle/Spawning/Stomping/Bungee/RV) return false.
        // Charmed zombies do not use EffectedByDamage for their bite (FindZombieTarget),
        // so a hypnotised zombie can still chew the standing boss on the boss row.
        if (zombie.IsBossZombie && !IsBossDamageExposed(zombie))
            return false;
        return EffectedByDamage(zombie.Phase, zombie.MindControlled, rangeFlags, zombie.IsSubmergedForDamage, zombie.Flying,
            zombie.Underground, zombie.OffGroundOnly);
    }

    /// <summary>R163 Zombie.cpp 8117-8135: only the three head-down phases are reachable.
    /// Kept as a shared helper so the live ActorInstance gate and ActorSnapshot gate agree.
    /// </summary>
    public static bool IsBossDamageExposed(ActorInstance zombie) =>
        zombie.State is BossComponent.HeadIdleBefore or BossComponent.HeadIdleAfter or BossComponent.HeadSpit;

    /// <summary>Board::KillAllZombiesInRadius 9377 / Plant::BurnRow 4233 skip only mDead; after
    /// that EffectedByDamage(8088-8101) rejects IsDeadOrDying unless the range mask carries
    /// DAMAGES_DYING (bit5). Snapshot IsAlive is false for Dying and burned phases alike, so
    /// the caller must use this gate (Phase Dead is mDead; burned non-Dead phases are allowed
    /// only by the Dying bit, exactly like source).</summary>
    public static bool CanReceiveAreaDamage(bool isZombie, bool isAlive, ActorPhase phase, DamageRangeFlags rangeFlags) =>
        isZombie && phase != ActorPhase.Dead && (isAlive || rangeFlags.HasFlag(DamageRangeFlags.Dying));

    /// <summary>Zombie::MowDown 8586-8617 Puff table as a pure predicate. Includes !IsAlive
    /// (DYING/BURNED and any other dead-phase immediate removal), alive source phase classes
    /// (Vaulting/EnteringPool/BalloonPopping), grave/dancer rising, InPool, Flying, sled team,
    /// and the data type classes Digger/Yeti/DolphinRider/Gargantuar/RedEye/Bungee/Imp.</summary>
    public static bool IsMowDownPuff(bool isAlive, bool puffType, bool graveRising, bool inPool, bool flying,
        bool isBobsledWithSled, ActorPhase phase) =>
        !isAlive || puffType || graveRising || inPool || flying || isBobsledWithSled ||
        phase is ActorPhase.Dying or ActorPhase.Vaulting or ActorPhase.EnteringPool or ActorPhase.BalloonPopping;

    /// <summary>LawnMower.cpp 229-232 READY gate: a mower that is still Idle/READY cannot be
    /// triggered by a headless zombie or a Bungee zombie (running mowers can hit them).</summary>
    public static bool MowerReadyCanTrigger(bool headDropped, bool isBungee) => !headDropped && !isBungee;

    /// <summary>LawnMower.cpp 226-227 GetRectOverlap threshold: Balloon needs horizontal
    /// overlap &gt;20, every other zombie &gt;0.</summary>
    public static float MowerOverlapThreshold(bool isBalloon) => isBalloon ? 20f : 0f;
}
/// <summary>
/// Generic pixel-geometry area damage (original Board::KillAllZombiesInRadius): an inclusive
/// circle (CenterX, CenterY, RadiusPixels) tested against each living zombie's body rectangle,
/// restricted to rows |zombie.Row - Row| &lt;= RowSpan. Flags are forwarded to every hit; the
/// default kind is Explosion. The caller supplies source handle/flags/reporting as needed.
/// </summary>
public readonly record struct AreaDamageSpec(
    float CenterX,
    float CenterY,
    float RadiusPixels,
    int Row,
    int RowSpan,
    int Damage,
    DamageKind Kind = DamageKind.Explosion,
    DamageFlags Flags = DamageFlags.None,
    /// <summary>Original Plant::GetDamageRangeFlags / Zombie::EffectedByDamage reach mask.
    /// Default All (127) preserves the legacy generic API; data-driven callers pass their own.</summary>
    DamageRangeFlags RangeFlags = DamageRangeFlags.All);

public static class AreaDamageFilter
{
    /// <summary>Row and body-rectangle test shared by the bridge and pure tests.</summary>
    public static bool Hits(in AreaDamageSpec spec, float zombieX, float zombieY, int zombieRow) =>
        Hits(in spec, zombieX, zombieY, zombieRow, ZombieBodySpan.Default);

    /// <summary>Row + circle/body test with the zombie's data body span (Football 50/57).</summary>
    public static bool Hits(in AreaDamageSpec spec, float zombieX, float zombieY, int zombieRow, ZombieBodySpan body) =>
        Hits(in spec, zombieX, zombieY, zombieRow, body, 0f);

    /// <summary>r119: counterpart with the target zombie's live altitude (GetZombieRect mBodyY=-mAltitude).
    /// R162 B follow-up: Board::KillAllZombiesInRadius 9382-9388 forces aRowDist = 0 for
    /// ZOMBIE_BOSS before the ±RowRange test, so a cross-row boss passes the row gate.
    /// Vertical geometry uses the live GetZombieRect pieces: altitude, BodyTopOffset, BodyHeight.
    /// For the boss BossComponent.OnSpawn sets the instance BodyTopOffset = 80 - State.Y so
    /// Y + offset is the original absolute top 80 (rect 80..510), for this and every other
    /// snapshot consumer (Gloom/star angle/etc); ordinary zombies keep their definition offsets.</summary>
    public static bool Hits(in AreaDamageSpec spec, float zombieX, float zombieY, int zombieRow, ZombieBodySpan body, float altitude,
        bool isBoss = false, float bodyTopOffset = 0f, float bodyHeight = ExplosionGeometry.ZombieBodyHeight) =>
        (isBoss || Math.Abs(zombieRow - spec.Row) <= Math.Max(0, spec.RowSpan)) &&
        ExplosionGeometry.OverlapsZombieBody(spec.CenterX, spec.CenterY, spec.RadiusPixels, zombieX, zombieY, body, altitude,
            bodyTopOffset, bodyHeight);
}

/// <summary>
/// Generic horizontal row-area attack (original Plant::DoRowAreaDamage + Fume-shroom's
/// attack rectangle mX+60..mX+400). Hits every living zombie in the same row whose body
/// rectangle (data ZombieBodySpan: [X+36, X+78] ordinary, [X+50, X+107] Football) has
/// STRICTLY positive overlap with [AttackLeft, AttackRight].
/// DamageFlags are forwarded unchanged, so 0b10 (HitsShieldAndBody) damages the shield
/// and the body/helmet with the same hit (Fume-shroom).
/// </summary>
public readonly record struct RowAreaDamageSpec(
    long SourceHandle,
    int Row,
    float AttackLeft,
    float AttackRight,
    int Damage,
    DamageFlags Flags = DamageFlags.HitsShieldAndBody,
    DamageKind Kind = DamageKind.Normal,
    /// <summary>Original source weapon damage-range flags (Fume-shroom = 9).</summary>
    DamageRangeFlags RangeFlags = DamageRangeFlags.All);

/// <summary>R146 P43 GLOOM_SHROOM: Plant::DoRowAreaDamage with row deviation ±1 and a
/// 240×240 attack rectangle at the plant's (X-80,Y-80). DamageFlags=2 (shield+body), range
/// flags=9 (ground|dog). Eligibility: |zombieRow - plantRow| <= 1, EffectedByDamage(9), and
/// the zombie's full 115px GetZombieRect rect has STRICTLY positive overlap with the rect.
/// The host applies each hit and invokes the per-hit callback in board order.</summary>
public readonly record struct GloomAreaDamageSpec(
    long SourceHandle,
    int Row,
    float AttackLeft,
    float AttackTop,
    float AttackRight,
    float AttackBottom,
    int Damage,
    DamageFlags Flags = DamageFlags.HitsShieldAndBody,
    DamageKind Kind = DamageKind.Normal,
    DamageRangeFlags RangeFlags = (DamageRangeFlags)9);

public static class GloomAreaDamageFilter
{
    public static bool Hits(in GloomAreaDamageSpec spec, float zombieX, float zombieY, int zombieRow,
        ZombieBodySpan body, float altitude = 0f, float bodyTopOffset = 0f, float bodyHeight = 115f,
        bool isBoss = false, bool sourceOnHighGround = false, bool zombieOnHighGround = false)
    {
        if (spec.Damage <= 0 || spec.AttackRight <= spec.AttackLeft || spec.AttackBottom <= spec.AttackTop)
            return false;
        // R151 F-09: Plant.cpp683-718 DoRowAreaDamage. Boss rowDeviation becomes 0;
        // mOnHighGround must equal IsOnHighGround(); rect uses live GetZombieRect height.
        if (!isBoss && Math.Abs(zombieRow - spec.Row) > 1) return false;
        if (sourceOnHighGround != zombieOnHighGround) return false;
        var left = MathF.Truncate(zombieX) + body.Left;
        var right = left + body.Width;
        var top = zombieY - altitude + bodyTopOffset;
        var bottom = top + bodyHeight;
        var ox = MathF.Min(spec.AttackRight, right) - MathF.Max(spec.AttackLeft, left);
        var oy = MathF.Min(spec.AttackBottom, bottom) - MathF.Max(spec.AttackTop, top);
        return ox > 0f && oy > 0f;
    }
}

public static class RowAreaDamageFilter
{
    /// <summary>Same-row strict horizontal overlap against the ordinary (default) zombie body.</summary>
    public static bool Hits(in RowAreaDamageSpec spec, float zombieX, int zombieRow) =>
        Hits(in spec, zombieX, zombieRow, ZombieBodySpan.Default);

    /// <summary>Same-row strict horizontal overlap against the zombie's data body span.</summary>
    public static bool Hits(in RowAreaDamageSpec spec, float zombieX, int zombieRow, ZombieBodySpan body, bool isBoss = false)
    {
        // R162 B: Plant::DoRowAreaDamage 683 gives the boss row deviation 0.
        if ((!isBoss && zombieRow != spec.Row) || spec.Damage <= 0 || spec.AttackRight <= spec.AttackLeft)
            return false;
        var bodyLeft = zombieX + body.Left;
        var bodyRight = bodyLeft + body.Width;
        var overlap = MathF.Min(spec.AttackRight, bodyRight) - MathF.Max(spec.AttackLeft, bodyLeft);
        return overlap > 0f;
    }
}

/// <summary>
/// r116 3-2 P18 SQUASH impact request (Plant::DoSquashDamage, Plant.cpp:1405-1423).
/// One horizontal attack rect [AttackLeft,AttackRight] in the source row; the host applies
/// Damage with Flags=18 (HitsShieldAndBody|DoesntLeaveBody) and RangeFlags=13 (ground + dog)
/// to every living same-row zombie passing the per-victim threshold rule.
/// </summary>
public readonly record struct SquashDamageSpec(
    long SourceHandle,
    int Row,
    float AttackLeft,
    float AttackRight,
    int Damage,
    DamageFlags Flags = DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody,
    DamageRangeFlags RangeFlags = (DamageRangeFlags)13);
