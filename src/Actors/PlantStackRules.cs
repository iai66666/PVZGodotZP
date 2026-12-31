using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Original ZombieAttackType (Zombie.h:43-46). Only CHEW and VAULT reach the
/// top-plant filter this round; the two ladder/drive-over values are declared so the
/// enum values match the source.</summary>
public enum ZombiePlantAttackType
{
    Chew = 0,
    DriveOver = 1,
    Vault = 2,
    Ladder = 3,
}

/// <summary>Original PlantPriority enum (Board::GetTopPlantAt Board.cpp:2236-2275).</summary>
public enum PlantPriority
{
    EatingOrder,
    DiggingOrder,
    BungeeOrder,
    CatapultOrder,
    Any,
    ZenToolOrder,
    OnlyNormalPosition,
    OnlyFlying,
    OnlyPumpkin,
    OnlyUnderPlant,
}

/// <summary>Board::GetPlantsOnLawn slot classification (Board.cpp:2167-2234): flying /
/// under (FlowerPot or Lily Pad) / pumpkin (PUMPKINSHELL, Board.cpp 2223-2227) / normal.
/// Slots come from actor data: the pumpkin component, the aquatic-base placement and (for
/// future flying plants) the plantFlying flag. No actor id / legacy seed index is read.</summary>
public enum PlantStackSlot
{
    Normal = 0,
    Pumpkin = 1,
    Under = 2,
    Flying = 3,
}

/// <summary>W4 P_31 PUMPKIN. Source: Plant.cpp 80 (definition: cost 125, recharge 3000,
/// NORMAL subclass, launchRate 0, REANIM_PUMPKIN); 401-409 (mPlantHealth=4000, mWidth=120,
/// AssignRenderGroupToTrack("Pumpkin_back", 1)); 517-520 (PLANT_ORDER_PUMPKIN); 3184-3203
/// (AnimatePumpkin damage art); 3896-3900 (shadow 46/1.4); 5145-5148 (GetPlantRect).
/// The component itself only marks the pumpkin slot: eating order / rectangle / planting
/// are owned by PlantStackRules and the scene bridge, the same generic paths every plant uses.</summary>
public sealed class PumpkinDefinition
{
    /// <summary>Plant.cpp 407: the back part of the body reanim (render group 1).</summary>
    public string BackTrack { get; set; } = "Pumpkin_back";
    /// <summary>Main draw group track carrying the shell front / damage overrides.</summary>
    public string FrontTrack { get; set; } = "Pumpkin_front";
    /// <summary>Reanimation render group assigned by Plant.cpp 407.</summary>
    public int BackRenderGroup { get; set; } = 1;
    /// <summary>PLANT_ORDER_PUMPKIN enum value (Plant.h 121-128) used by CalcRenderOrder.</summary>
    public int RenderOrder { get; set; } = 2;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>W4 P_31 PUMPKIN marker component. Its only job is to declare the pumpkin slot
/// (Board.cpp 2223-2227) and the typed data block; the generic zombie targeting and
/// planting code uses PlantStackRules. It consumes no shared RNG and owns no timers.</summary>
public sealed class PumpkinComponent : IActorComponent
{
    private readonly PumpkinDefinition _spec;

    public PumpkinComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.Pumpkin ?? throw new InvalidOperationException(
            $"{actor.Id} pumpkin component has no pumpkin data block");
    }

    public string Type => "pumpkin";
    public PumpkinDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        // PlantInitialize initializes the common state to STATE_NOTREADY (0); the pumpkin
        // switch only changes health/width/render group, never the state.
        actor.State = 0;
        actor.DamageImmune = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        _ = actor;
        _ = context;
    }
}

/// <summary>W4 P_31 PUMPKIN stacking rules (source: Board.cpp 2139-2275 GetPumpkinAt /
/// GetPlantsOnLawn / GetTopPlantAt; Zombie.cpp 6350-6448 CanTargetPlant / FindPlantTarget;
/// Plant.cpp 5138-5158 GetPlantRect; Zombie.cpp 6866-6891 CheckIfPreyCaught / 7033-7132
/// EatPlant; Board.cpp 4054-4134 SpecialPlantHitTest / MouseHitTestPlant). Pure functions, no
/// Godot, no actor/seed/level id literals: every distinction is a definition data field.
/// Cells use the original mPlantCol semantics derived from the actor's mX (the scene bridge
/// always spawns plants with Column=0, so the column is computed exactly like Board::AddPlant's
/// PixelToGridX(mX) would have stored it).</summary>
public static class PlantStackRules
{
    /// <summary>Zombie::FindPlantTarget closed comparison: GetRectOverlap(...) >= 20.</summary>
    public const float MinTargetOverlap = 20f;
    public const float PlantRectHeight = 80f;
    public const float DefaultRectLeft = 10f;
    public const float DefaultRectWidth = 60f;

    public static bool IsPumpkin(ActorDefinition definition) => definition.HasComponent("pumpkin");

    public static bool IsUnderPlant(ActorDefinition definition) =>
        definition.Placement?.IsAquaticBase == true || definition.HasComponent("flowerPot");

    /// <summary>Board::GetPlantsOnLawn classification.</summary>
    public static PlantStackSlot SlotOf(ActorDefinition definition)
    {
        if (IsPumpkin(definition)) return PlantStackSlot.Pumpkin;
        if (IsUnderPlant(definition)) return PlantStackSlot.Under;
        if (definition.PlantFlying) return PlantStackSlot.Flying;
        return PlantStackSlot.Normal;
    }

    /// <summary>R152 F-05: source Board.cpp 2189-2192 substitutes mImitaterType for the live
    /// Imitater template when classifying its slot. Before morph it has no target components;
    /// its spawn-captured target flags supply the same slot. After morph IsImitaterCopy actors
    /// are the real target species and use their own definition.</summary>
    public static bool IsImitaterTemplate(ActorInstance plant) =>
        plant.IsPlant && !plant.IsImitaterCopy && !string.IsNullOrEmpty(plant.ImitaterTargetId) &&
        plant.GetComponent<ImitaterComponent>() != null;

    public static PlantStackSlot SlotOf(ActorInstance plant)
    {
        if (IsImitaterTemplate(plant))
        {
            if (plant.ImitaterTargetIsPumpkinPlant) return PlantStackSlot.Pumpkin;
            if (plant.ImitaterTargetIsBasePlant) return PlantStackSlot.Under;
            if (plant.ImitaterTargetIsFlyingPlant) return PlantStackSlot.Flying;
            return PlantStackSlot.Normal;
        }
        return SlotOf(plant.Definition);
    }

    /// <summary>Plant::CalcRenderOrder PLANT_ORDER enum (Plant.h:121-128): LILYPAD 0,
    /// NORMAL 1, PUMPKIN 2, FLYER 3, CHERRYBOMB 4. The pumpkin data carries its enum value.</summary>
    public static int PlantOrder(ActorDefinition definition)
    {
        if (IsPumpkin(definition)) return definition.Pumpkin?.RenderOrder ?? 2;
        if (IsUnderPlant(definition)) return 0;
        if (definition.PlantFlying) return 3;
        return 1;
    }

    /// <summary>Board.cpp 477-483 MakeRenderOrder(row*10000 + layer + offset) with the
    /// Plant::CalcRenderOrder offset (anOrder*5 - mX + 800, Plant.cpp 530). Only the relative
    /// order within a row is used for sibling draw order; the caller supplies the layer.
    /// </summary>
    public static int RenderOrderOffset(ActorDefinition definition, float x)
    {
        var mX = (int)MathF.Truncate(x);
        return PlantOrder(definition) * 5 - mX + 800;
    }

    public static int SourceRenderOrder(ActorDefinition definition, float x, int row)
    {
        // RENDER_LAYER_PLANT = 302000 (ConstEnums.h:983).
        return row * 10000 + 302000 + RenderOrderOffset(definition, x);
    }

    /// <summary>Plant::GetPlantRect (Plant.cpp 5138-5158) horizontal span for one definition.
    /// Data (ActorDefinition.PlantRect) carries the three original branches: TALLNUT
    /// (mX+10, mWidth=80), PUMPKIN (mX, mWidth-20=100) and the default (mX+10, 60).</summary>
    public static (float Left, float Width) RectSpan(ActorDefinition definition)
    {
        var rect = definition.PlantRect;
        return rect is null ? (DefaultRectLeft, DefaultRectWidth) : (rect.Left, rect.Width);
    }

    public static float RectLeft(ActorDefinition definition, float x) =>
        x + RectSpan(definition).Left;

    public static float RectRight(ActorDefinition definition, float x)
    {
        var (left, width) = RectSpan(definition);
        return x + left + width;
    }

    /// <summary>Signed horizontal GetRectOverlap(GetZombieAttackRect(), plant.GetPlantRect()).</summary>
    public static float TargetOverlap(ActorInstance zombie, ActorInstance plant)
    {
        var (zLeft, zRight) = ZombieAttackRules.GetWorldAttackSpan(zombie);
        var (pLeft, pWidth) = RectSpan(plant.Definition);
        var left = plant.X + pLeft;
        return MathF.Min(zRight, left + pWidth) - MathF.Max(zLeft, left);
    }

    public static bool OverlapsPlantForTarget(ActorInstance zombie, ActorInstance plant) =>
        TargetOverlap(zombie, plant) >= MinTargetOverlap;

    /// <summary>Board::KillAllPlantsInRadius -> GetCircleRectOverlap against Plant::GetPlantRect
    /// (uses the same per-definition rect as targeting).</summary>
    public static bool CircleOverlapsPlant(ActorInstance plant, float centerX, float centerY, float radius)
    {
        var (rectLeft, width) = RectSpan(plant.Definition);
        var left = plant.X + rectLeft;
        var right = left + width;
        var bottom = plant.Y + PlantRectHeight;
        var nearestX = Math.Clamp(centerX, left, right);
        var nearestY = Math.Clamp(centerY, plant.Y, bottom);
        var dx = centerX - nearestX;
        var dy = centerY - nearestY;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>Original mPlantCol: PixelToGridX(mX). Board::AddPlant stores this at planting;
    /// the port's scene bridge spawns every plant with Column=0, so derive it from X here.
    /// </summary>
    /// <summary>R84 REVIEW20-MECH-01: mPlantCol is fixed at planting. Squash moves mX across
    /// columns while mPlantCol stays the original cell, so actor lookups use the stored
    /// PlantCellColumn (initial placement X) rather than the moving X. Fall back to geometry
    /// only for ad-hoc actors constructed without Initialize/PlantCellColumn.</summary>
    public static int CellColumn(ActorInstance plant) =>
        plant.PlantCellColumn >= 0 ? plant.PlantCellColumn : CellColumn(plant.X);

    /// <summary>Same lookup for any world X. KeepOnBoard matches mPlantCol's 0..8 range
    /// (a Puff/Sea-shroom PlantInitialize jitter of -5 at column 0 puts mX below 40; the
    /// original mPlantCol stays 0, so the floor-based lookup must not return -1).</summary>
    public static int CellColumn(float x) =>
        BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Floor(x));

    /// <summary>Plant::NotOnGround (Plant.cpp 2880-2889) + mDead.
    /// Squash RISING/FALLING/DONE_FALLING, squished plant, dead/removal-pending plant.</summary>
    public static bool IsNotOnGround(ActorInstance plant) =>
        !plant.IsPlant || !plant.IsAlive || plant.RemoveRequested || plant.Squished ||
        plant.OnBungeeState == BungeeComponent.RisingWithBungee ||
        (plant.Definition.HasComponent("squash") && SquashComponent.IsNotOnGround(plant.State));

    /// <summary>Board::GetPlantsOnLawn (Board.cpp 2167-2234) filled from the live plant list.
    /// Only the first live plant of each slot is kept, exactly like the source asserts.
    /// </summary>
    public static void GetPlantsOnLawn(IReadOnlyList<ActorInstance> plants, int column, int row,
        out ActorInstance? flying, out ActorInstance? under, out ActorInstance? pumpkin,
        out ActorInstance? normal)
    {
        flying = null;
        under = null;
        pumpkin = null;
        normal = null;
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || !plant.IsPlant || !plant.IsAlive) continue;
            if (plant.Row != row || CellColumn(plant) != column) continue;
            if (IsNotOnGround(plant)) continue;
            switch (SlotOf(plant))
            {
                case PlantStackSlot.Flying: flying ??= plant; break;
                case PlantStackSlot.Under: under ??= plant; break;
                case PlantStackSlot.Pumpkin: pumpkin ??= plant; break;
                default: normal ??= plant; break;
            }
        }
    }

    /// <summary>Board::GetTopPlantAt (Board.cpp 2236-2275) exact switch order.</summary>
    public static ActorInstance? GetTopPlantAt(IReadOnlyList<ActorInstance> plants, int column, int row,
        PlantPriority priority)
    {
        GetPlantsOnLawn(plants, column, row, out var flying, out var under, out var pumpkin, out var normal);
        switch (priority)
        {
            case PlantPriority.EatingOrder:
                return pumpkin ?? normal ?? under;
            case PlantPriority.DiggingOrder:
                return normal ?? under;
            case PlantPriority.BungeeOrder:
            case PlantPriority.CatapultOrder:
            case PlantPriority.Any:
                return flying ?? normal ?? pumpkin ?? under;
            case PlantPriority.ZenToolOrder:
                return flying ?? pumpkin ?? normal ?? under;
            case PlantPriority.OnlyNormalPosition:
                return normal;
            case PlantPriority.OnlyFlying:
                return flying;
            case PlantPriority.OnlyPumpkin:
                return pumpkin;
            case PlantPriority.OnlyUnderPlant:
                return under;
            default:
                return null;
        }
    }

    private static bool HasFlowerPotInCell(IReadOnlyList<ActorInstance> plants, ActorInstance plant)
    {
        var column = CellColumn(plant);
        for (var i = 0; i < plants.Count; i++)
        {
            var other = plants[i];
            if (other is null || !other.IsPlant || !other.IsAlive) continue;
            if (other.Row != plant.Row || CellColumn(other) != column) continue;
            if (other.Definition.HasComponent("flowerPot")) return true;
        }
        return false;
    }

    private static bool IsDiggerTunneling(ActorInstance zombie) =>
        zombie.Definition.Digger is not null && zombie.State == DiggerComponent.StateTunneling;

    /// <summary>Plant::IsSpiky (1051 Plant.cpp 649-652): SEED_SPIKEWEED or SEED_SPIKEROCK.
    /// Data identity: both carry the actors.json "spikeweed" component; no other plant does.</summary>
    public static bool IsSpiky(ActorDefinition definition) => definition.HasComponent("spikeweed");
    public static bool IsSpiky(ActorInstance plant) => IsSpiky(plant.Definition);

    /// <summary>Spikerock is the spikeweed-family plant whose data declares the vehicle
    /// counter-damage (1051 Plant.cpp 627-647 SpikeRockTakeDamage, vehicleSelfDamage=50).
    /// Used only to pick the source SPIKEROCK branches, never as a seed-index switch.</summary>
    public static bool IsSpikerock(ActorDefinition definition)
    {
        var component = definition.FindComponent("spikeweed");
        return component is not null && component.GetInt("vehicleSelfDamage", 0) > 0;
    }
    public static bool IsSpikerock(ActorInstance plant) => IsSpikerock(plant.Definition);

    /// <summary>1051 Zombie.cpp 6391-6410 SquishAllInSquare: ATTACKTYPE_DRIVE_OVER skips
    /// IsSpiky (6491-6494) and SEED_SPIKEROCK is never Squish()'d (6496). The port's Boss
    /// stomp/RV direct Plant::Squish callers bypass this helper (they squish everything).</summary>
    public static bool SquishAllInSquareSkips(ActorDefinition plant, bool driveOver) =>
        IsSpikerock(plant) || (driveOver && IsSpiky(plant));

    /// <summary>1051 Zombie.cpp 2086-2101 Gargantuar/REDEYE SMASH: when FindPlantTarget(CHEW)
    /// found a Spikerock, SquishAllInSquare(CHEW) runs only after SpikeRockTakeDamage made the
    /// rock die; for any other target the cell is squished immediately.</summary>
    public static bool GargantuarSmashSquishesRestOfCell(bool targetIsSpikerock, bool rockDied) =>
        !targetIsSpikerock || rockDied;

    /// <summary>Zombie::CanTargetPlant (Zombie.cpp 6350-6427), in source order.
    /// Ladder carrying/placing (6389-6406) and DRIVE_OVER branches only apply to zombies that
    /// are not implemented in this port; the corresponding enum values stay inert.
    /// </summary>
    public static bool CanTargetPlant(ActorInstance zombie, ActorInstance plant,
        ZombiePlantAttackType attackType, IReadOnlyList<ActorInstance> plants, IActorHost host)
    {
        // 1051 Zombie.cpp 6258-6259: in Wall-nut Bowling only ATTACKTYPE_VAULT may target a
        // plant (the pole-vaulter vaults over the rolling nuts); every chew/ladder/drive-over
        // query ignores them. host.IsWallnutBowlingLevel is data-driven (runtime.WallnutBowlingActive).
        if (host.IsWallnutBowlingLevel && attackType != ZombiePlantAttackType.Vault)
            return false;
        // 6355: NotOnGround() || SEED_TANGLEKELP always false.
        if (IsNotOnGround(plant) || plant.Definition.HasComponent("tangleKelp")) return false;
        // 6358-6359: mInPool false and the plant's square is a pool square.
        if (!zombie.InPool && host.IsWaterRow(plant.Row)) return false;
        // 6361-6364: PHASE_DIGGER_TUNNELING only targets a not-ready Potato Mine.
        if (IsDiggerTunneling(zombie))
            return plant.Definition.HasComponent("proximityMine") &&
                   plant.State == ProximityMineComponent.StateBuried;
        // R164 Zombie.cpp 6376-6387: ATTACKTYPE_DRIVE_OVER (Zomboni / Catapult CheckSquish) never
        // targets awake CHERRY_BOMB / JALAPENO / BLOVER / SQUASH. For DOOM_SHROOM / ICESHROOM the
        // source returns mIsAsleep: only a sleeping mushroom is a drive-over target (then Squish
        // takes its asleep fall-through: mSquished, no DoSpecial); awake ones are skipped like
        // the other instant plants. Data identity: fuseExplosion = CHERRY_BOMB + JALAPENO;
        // doomBlast/iceBlast = the two asleep-aware mushrooms; blover/squash own components.
        // No seed id is read.
        if (attackType == ZombiePlantAttackType.DriveOver)
        {
            if (plant.Definition.HasComponent("fuseExplosion") ||
                plant.Definition.HasComponent("blover") ||
                plant.Definition.HasComponent("squash"))
                return false;
            if (plant.Definition.HasComponent("doomBlast") || plant.Definition.HasComponent("iceBlast"))
                return plant.Sleeping;
        }

        // W5 M3 Zombie.cpp 6308-6348: ladder carriers/placers treat ONLY WALL_NUT/TALL_NUT/
        // PUMPKINSHELL as ladder targets (when the cell has no live ladder yet); CHEW skips
        // those targets and LADDER accepts only them. Kept after the source-ordered IsSpiky /
        // DRIVE_OVER early returns (1051 6272-6307), unlike the old port order.
        if (zombie.LadderCarrying || zombie.LadderPlacing)
        {
            var placeLadder = plant.Definition.LadderTarget && !host.HasLadderAt(CellColumn(plant), plant.Row);
            if ((attackType == ZombiePlantAttackType.Chew && placeLadder) ||
                (attackType == ZombiePlantAttackType.Ladder && !placeLadder))
                return false;
        }
        // 1051 Zombie.cpp 6272-6280: IsSpiky (Spikeweed + Spikerock, Plant.cpp 649-652) returns
        // early: only Gargantuar / Redeye Gargantuar (both carry the data "gargantuar"
        // component), Zamboni, a pool square (source IsPoolSquare) or a FlowerPot in the cell
        // may target it. Ordinary land Spikeweed/Spikerock is never a chew target. The old
        // "Gargantuar/Redeye not implemented" note was stale: both Z_24 and Z_33 carry the
        // gargantuar component and reach this branch; the port's ZombieAttackType numeric
        // order differs from 1051, so the source return is represented by this allow result
        // plus the earlier CHEW/VAULT top-plant filters below.
        if (IsSpiky(plant))
        {
            return zombie.Definition.HasComponent("zamboni") ||
                   zombie.Definition.HasComponent("gargantuar") ||
                   host.IsWaterRow(plant.Row) || HasFlowerPotInCell(plants, plant);
        }
        // 6408-6415: ATTACKTYPE_CHEW keeps only the eating-order top plant of the cell.
        if (attackType == ZombiePlantAttackType.Chew)
        {
            var top = GetTopPlantAt(plants, CellColumn(plant), plant.Row, PlantPriority.EatingOrder);
            if (!ReferenceEquals(top, plant) && top is not null &&
                CanTargetPlant(zombie, top, attackType, plants, host))
                return false;
        }
        // 6417-6424: ATTACKTYPE_VAULT only keeps the normal-position plant of the cell.
        if (attackType == ZombiePlantAttackType.Vault)
        {
            var top = GetTopPlantAt(plants, CellColumn(plant), plant.Row, PlantPriority.OnlyNormalPosition);
            if (!ReferenceEquals(top, plant) && top is not null &&
                CanTargetPlant(zombie, top, attackType, plants, host))
                return false;
        }
        return true;
    }

    /// <summary>Zombie::FindPlantTarget (Zombie.cpp 6429-6448): iterate mPlants order, same
    /// row, GetRectOverlap >= 20, CanTargetPlant; return the FIRST match (no distance sort).</summary>
    public static ActorInstance? FindPlantTarget(ActorInstance zombie, ZombiePlantAttackType attackType,
        IReadOnlyList<ActorInstance> plants, IActorHost host)
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || !plant.IsPlant || !plant.IsAlive) continue;
            if (plant.Row != zombie.Row) continue;
            if (!OverlapsPlantForTarget(zombie, plant)) continue;
            if (!CanTargetPlant(zombie, plant, attackType, plants, host)) continue;
            return plant;
        }
        return null;
    }

    /// <summary>SpecialPlantHitTest (Board.cpp 4054-4078) for a PUMPKIN: distance from the
    /// click to the shell body centre (mX+40, mY+40) must be in [minDist, 50], with
    /// minDist = 25 when a live normal-position plant exists in the cell, and y &gt; mY+25.
    /// </summary>
    public static bool PumpkinSpecialHit(float x, float y, float pumpkinX, float pumpkinY, bool hasNormalPlant)
    {
        var minDistance = hasNormalPlant ? 25f : 0f;
        var dx = x - (pumpkinX + 40f);
        var dy = y - (pumpkinY + 40f);
        var distance = MathF.Sqrt(dx * dx + dy * dy);
        return distance >= minDistance && distance <= 50f && y > pumpkinY + 25f;
    }
}
