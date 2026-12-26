using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// Original Zombie::GetZombieRect horizontal body footprint relative to mX, read from the
/// actor definition (ActorDefinition.Melee.bodyLeft/bodyWidth; default 36/42, Football 50/57).
/// Every target, projectile, bowling, row-area, explosion and circle-overlap rule takes this
/// data span instead of hardcoding the ordinary zombie body. (r61)
/// </summary>
public readonly record struct ZombieBodySpan(float Left, float Width)
{
    public const float DefaultLeft = 36f;
    public const float DefaultWidth = 42f;
    public static ZombieBodySpan Default => new(DefaultLeft, DefaultWidth);
    public float Right => Left + Width;
    public float WorldLeft(float zombieX) => zombieX + Left;
    public float WorldRight(float zombieX) => zombieX + Right;

    /// <summary>Data body rect of a zombie definition; null Melee = ordinary 36/42.</summary>
    public static ZombieBodySpan From(ActorDefinition? definition)
    {
        if (definition?.Melee is not { } melee)
            return Default;
        return new ZombieBodySpan(melee.BodyLeft, melee.BodyWidth);
    }

    public static ZombieBodySpan From(ActorInstance zombie)
    {
        var span = zombie.HasBodySpanOverride
            ? new ZombieBodySpan(zombie.BodySpanLeftOverride, zombie.BodySpanWidthOverride)
            : From(zombie.Definition);
        // Zombie::GetZombieRect 8305-8323 mirrors mZombieRect around mWidth whenever
        // IsWalkingBackwards() is true (mind-controlled, or DIGGER RISING/STUNNED/WALKING).
        // Every targeting / projectile-hit / AoE caller reads this single span, so the
        // mirror lands in snapshots and all other paths at once: Digger 120-50-28 = 42..70.
        if (ZombieAttackRules.IsWalkingBackwards(zombie))
        {
            var width = zombie.Definition.Melee?.Width ?? 120f;
            span = new ZombieBodySpan(width - span.Left - span.Width, span.Width);
        }
        return span;
    }
}

/// <summary>
/// r60 combat geometry shared by the actor bridge and pure tests. Original EN evidence:
///   Zombie::Initialize 0x522580 pole-vaulter branch 0x522d1d..0x522d4c stores
///     mZombieAttackRect = (-29, 0, 70, 115) (0x522d30 -29, 0x522d35 70, 0x522d1d 115);
///     the wall-nut-bowling-only branch 0x522d24 stores (-229, 0, 270, 115) and is not used.
///   Zombie::GetZombieAttackRect 0x532140 reads mZombieAttackRect at +0x9c..+0xa8, then for
///     phase 0xc/0x36 substitutes (-40, 0, 100, 115); offsets by integer mX.
///   Zombie::FindPlantTarget 0x52e780 calls 0x532140, iterates same-row plants, calls
///     Plant::GetPlantRect 0x467ef0, computes GetRectOverlap and at 0x52e80f compares eax
///     with 0x14 (20): cmp eax,0x14; jl skip. So overlap >= 20 is inclusive.
///   Plant::GetPlantRect normal = [pX+10, pX+70] (local 0x467ef0 / GOTY Plant.cpp:5138-5158).
/// No actor / legacy / plant / level id is read: only data fields on the definitions.
/// </summary>
public static class ZombieAttackRules
{
    /// <summary>Ordinary Plant::GetPlantRect horizontal span relative to plant mX.</summary>
    public const float PlantRectLeft = 10f;
    public const float PlantRectRight = 70f;
    /// <summary>Zombie::FindPlantTarget local 0x52e80f `cmp eax,0x14; jl` inclusive bound.</summary>
    public const float MinPlantOverlap = 20f;
    public const float DefaultAttackHeight = 115f;

    private static readonly ZombieMeleeRectDefinition DefaultMelee = new();

    /// <summary>Zombie::IsWalkingBackwards 5081-5109 for the modelled zombies: all
    /// mind-controlled actors, DIGGER phases 33/36/37 (DiggerComponent.IsWalkingBackwards)
    /// and ZOMBIE_YETI once mHasObject is cleared (PHASE_YETI_RUNNING, 5108).</summary>
    public static bool IsWalkingBackwards(ActorInstance zombie) =>
        DiggerComponent.IsWalkingBackwards(zombie) ||
        (zombie.Definition.Yeti is not null && !zombie.HasObject);

    /// <summary>R162 B: Plant::FindTargetZombie 4783-4786 sets aRowDeviation = 0 for
    /// ZOMBIE_BOSS, so every plant target lookup (ranged shooters, row-explicit shooter
    /// rows, point-blank mines, melee / attack-rect queries) must treat the boss as a
    /// same-row candidate. One shared predicate for all plant-side target lookups.</summary>
    public static bool TargetRowMatches(int zombieRow, bool zombieIsBoss, int attackRow) =>
        zombieIsBoss || zombieRow == attackRow;

    /// <summary>Resolve the live mirrored body span for a legacy ActorTarget (the default
    /// IActorHost geometric fallbacks carry only Definition). Hosts that expose ZombieInstances
    /// get the IsWalkingBackwards-aware span; old synthetic hosts without a list keep data span.</summary>
    public static ZombieBodySpan BodyForTarget(ActorTarget target, IReadOnlyList<ActorInstance>? zombies)
    {
        if (zombies is not null)
        {
            for (var i = 0; i < zombies.Count; i++)
            {
                var z = zombies[i];
                if (z is not null && z.Handle == target.Handle)
                    return ZombieBodySpan.From(z);
            }
        }
        return ZombieBodySpan.From(target.Definition);
    }

    /// <summary>Ordinary zombie mZombieRect/mZombieAttackRect data (Football overrides).</summary>
    public static ZombieMeleeRectDefinition MeleeOf(ActorInstance zombie) =>
        zombie.Definition.Melee ?? DefaultMelee;

    /// <summary>
    /// Attack rect (left, width, height) relative to integer mX. A pole-vaulter before its
    /// jump (still carrying the pole, Vaulted == false) uses the data VaultDefinition
    /// PRE_VAULT rect (-29,70,115) for ATTACKTYPE_VAULT; after landing Vaulted == true
    /// selects the ordinary Melee/default rect (50,20,115).
    /// </summary>
    public static (float Left, float Width, float Height) GetAttackRect(ActorInstance zombie)
    {
        // r116 3-9 PvZ-Portable Zombie::GetZombieAttackRect 8328-8331: PHASE_POLEVAULTER_IN_VAULT
        // (0xc) and PHASE_DOLPHIN_IN_JUMP (0x36) both substitute (-40,0,100,115). This must be
        // tested before the !Vaulted PRE_VAULT rect: the 0.6..0.7 TallNut re-find in
        // UpdateZombiePolevaulter 1757 calls FindPlantTarget(ATTACKTYPE_VAULT) through this
        // rect. PRE_VAULT (0xb) keeps VaultDefinition.PreVaultAttackLeft/Width (-29,70).
        if (zombie.Phase == ActorPhase.Vaulting)
            return (-40f, 100f, DefaultAttackHeight);
        if (zombie.Definition.Vault is { } vault && !zombie.Vaulted)
            return (vault.PreVaultAttackLeft, vault.PreVaultAttackWidth, vault.PreVaultAttackHeight);
        if (zombie.Phase == ActorPhase.DolphinInJump)
            return (-40f, 100f, DefaultAttackHeight);
        // r116 3-8 Z_15: the dolphin rider rewrites mZombieAttackRect at runtime (RIDING -29/70,
        // landing 30/30, Zombie.cpp 1847/1917). Per-instance override wins over static data.
        if (zombie.HasAttackRectOverride)
            return (zombie.AttackLeftOverride, zombie.AttackWidthOverride, DefaultAttackHeight);
        var melee = MeleeOf(zombie);
        return (melee.AttackLeft, melee.AttackWidth, DefaultAttackHeight);
    }

    /// <summary>Original GetZombieAttackRect horizontal span using mX = truncate(mPosX).
    /// Like GetZombieRect the source mirrors the attack rect around mWidth whenever
    /// IsWalkingBackwards() is true (8325-8347): mX' = mWidth - mX - mWidth. Digger's 50/20
    /// rect is symmetric around 120 so this was a no-op until Yeti (20/50 -> 50/50).</summary>
    public static (float Left, float Right) GetWorldAttackSpan(ActorInstance zombie)
    {
        var (left, width, _) = GetAttackRect(zombie);
        if (IsWalkingBackwards(zombie))
            left = (zombie.Definition.Melee?.Width ?? 120f) - left - width;
        var mX = MathF.Truncate(zombie.X);
        return (mX + left, mX + left + width);
    }

    /// <summary>Signed horizontal GetRectOverlap(attackRect, plantRect) for a plant origin.</summary>
    public static float PlantOverlap(ActorInstance zombie, float plantX)
    {
        var (zLeft, zRight) = GetWorldAttackSpan(zombie);
        var pX = MathF.Truncate(plantX);
        var pLeft = pX + PlantRectLeft;
        var pRight = pX + PlantRectRight;
        return MathF.Min(zRight, pRight) - MathF.Max(zLeft, pLeft);
    }

    /// <summary>Original FindPlantTarget's qualifying condition: signed overlap >= 20.</summary>
    public static bool OverlapsPlantForTarget(ActorInstance zombie, float plantX) =>
        PlantOverlap(zombie, plantX) >= MinPlantOverlap;

    /// <summary>Original GetZombieRect horizontal span: data bodyLeft/bodyWidth from integer mX
    /// (with the IsWalkingBackwards mirror supplied by ZombieBodySpan.From(zombie)).</summary>
    public static (float Left, float Right) GetWorldBodySpan(ActorInstance zombie)
    {
        var body = ZombieBodySpan.From(zombie);
        var mX = MathF.Truncate(zombie.X);
        return (mX + body.Left, mX + body.Right);
    }

    /// <summary>Pure overlap for a candidate zombie origin/rect against the normal plant rect.</summary>
    public static float PlantOverlapAt(float zombieX, float plantX, float attackLeft, float attackWidth)
    {
        var zLeft = zombieX + attackLeft;
        return MathF.Min(zLeft + attackWidth, plantX + PlantRectRight) -
               MathF.Max(zLeft, plantX + PlantRectLeft);
    }

    /// <summary>
    /// Plant::FindTargetZombie POLEVAULTER quirk (GOTY 4850-4862): a point-blank plant
    /// (Potato Mine) skips vault actors in PRE_VAULT or IN_VAULT, and for a post-vault
    /// pole-vaulter shrinks the plant's attack rect to [attackLeft+inset, attackRight]
    /// (original mX += 40; mWidth -= 40). Data lives on VaultDefinition.PointBlankAttackInsetLeft.
    /// </summary>
    public static bool IsPointBlankExcluded(ActorInstance zombie) =>
        zombie.Definition.Vault is not null &&
        (zombie.Phase == ActorPhase.Vaulting || !zombie.Vaulted);

    public static (float Left, float Right) GetPointBlankAttackSpan(ActorInstance zombie,
        float attackLeft, float attackRight)
    {
        if (zombie.Definition.Vault is { PointBlankAttackInsetLeft: > 0f } vault && zombie.Vaulted)
            attackLeft = MathF.Min(attackRight, attackLeft + vault.PointBlankAttackInsetLeft);
        return (attackLeft, attackRight);
    }

    /// <summary>Signed overlap of [attackLeft,attackRight] with GetZombieRect horizontal span.</summary>
    public static float PointBlankOverlap(ActorInstance zombie, float attackLeft, float attackRight)
    {
        var (zLeft, zRight) = GetWorldBodySpan(zombie);
        return MathF.Min(attackRight, zRight) - MathF.Max(attackLeft, zLeft);
    }
}
