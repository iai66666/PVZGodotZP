using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Plant.h:130-155 MagnetItemType numeric values used by Plant::DrawMagnetItems.</summary>
public static class MagnetItemType
{
    public const int None = 0;
    public const int Pail1 = 1;
    public const int Pail2 = 2;
    public const int Pail3 = 3;
    public const int FootballHelmet1 = 4;
    public const int FootballHelmet2 = 5;
    public const int FootballHelmet3 = 6;
    public const int Door1 = 7;
    public const int Door2 = 8;
    public const int Door3 = 9;
    public const int Pogo1 = 10;
    public const int Pogo2 = 11;
    public const int Pogo3 = 12;
    public const int JackInTheBox = 13;
    public const int Ladder1 = 14;
    public const int Ladder2 = 15;
    public const int Ladder3 = 16;
    public const int LadderPlaced = 17;
    public const int SilverCoin = 18;
    public const int GoldCoin = 19;
    public const int Diamond = 20;
    public const int PickAxe = 21;
}

/// <summary>One Plant::mMagnetItems[i] slot (Plant.h:157-163). X/Y are board/world pixels.
/// The item is drawn at PosX - plant.mX (+0) and PosY - plant.mY; DestOffset is relative to
/// the plant mX/mY. ItemType == 0 (NONE) hides the slot.</summary>
public sealed class MagnetItemState
{
    public int ItemType { get; set; }
    public float PosX { get; set; }
    public float PosY { get; set; }
    public float DestOffsetX { get; set; }
    public float DestOffsetY { get; set; }
    public void Reset() { ItemType = 0; PosX = PosY = DestOffsetX = DestOffsetY = 0f; }
}

/// <summary>
/// W4 P_32 MAGNET_SHROOM contract (SEED_MAGNETSHROOM, SeedType 31). Evidence: Plant.cpp 81
/// (cost 100, recharge 750, SUBCLASS_NORMAL, launch 0, REANIM_MAGNETSHROOM), 457-460
/// (PlantInitialize assert + SetTruncateDisappearingFrames only), 1840-1856 (GetFreeMagnetItem
/// regular magnet always uses slot 0), 1858-1970 (MagnetShroomAttactItem), 2008-2159
/// (UpdateMagnetShroom), Plant.h:85-86 states, 3015-3027 (DoBlink blocked during 26/27),
/// 3693-3802 (DrawMagnetItems image/destination rules). All constants live here, in the
/// actor data block; the component never branches on actor id / legacy id / level id.
/// </summary>
public sealed class MagnetShroomDefinition
{
    public int SuckingState { get; set; } = 26;
    public int ChargingState { get; set; } = 27;
    public int ReadyState { get; set; } = 1;
    public int NotReadyState { get; set; } = 0;
    /// <summary>1858-1862: mStateCountdown = 1500; aState=SUCKING; PlayBodyReanim anim_shooting 20 12fps.</summary>
    public int SuckCountdownTicks { get; set; } = 1500;
    public string SuckAnimation { get; set; } = "anim_shooting";
    public int SuckBlendTicks { get; set; } = 20;
    public float SuckRateFps { get; set; } = 12f;
    /// <summary>anim_shooting 71..96 = 26 frames: ceil(26*100/12)=217 Reanimation::Update calls
    /// before mLoopCount>0 (UpdateMagnetShroom 2043-2054 switches to CHARGING on the next tick).</summary>
    public int SuckAnimationFrames { get; set; } = 26;
    public string ChargeAnimation { get; set; } = "anim_nonactive_idle2";
    public int ChargeBlendTicks { get; set; } = 20;
    public float ChargeRateFps { get; set; } = 2f;
    public string IdleAnimation { get; set; } = "anim_idle";
    public int IdleBlendTicks { get; set; } = 30;
    public float IdleRateMinFps { get; set; } = 10f;
    public float IdleRateMaxFps { get; set; } = 15f;
    /// <summary>2098-2099: radius 270, eating 320; center = (mX, mY+20); row -2..2.</summary>
    public float Radius { get; set; } = 270f;
    public float EatingRadius { get; set; } = 320f;
    public float CenterOffsetY { get; set; } = 20f;
    public int RowSpan { get; set; } = 2;
    /// <summary>2101-2102: Distance2D(mX,mY,rect.mX,rect.mY) + |diffY| * 80.</summary>
    public float RowDistancePenalty { get; set; } = 80f;
    public string Cue { get; set; } = "magnetshroom";
    public int MaxItems { get; set; } = 5;
    /// <summary>2099 GetCircleRectOverlap uses (mX, mY+20) radius; board right edge 800.</summary>
    public float BoardWidth { get; set; } = 800f;
    public float DestRandomRange { get; set; } = 10f;
    public string PailTrack { get; set; } = "anim_bucket";
    public float PailImageWidth { get; set; } = 62f;
    public float PailImageHeight { get; set; } = 67f;
    public float PailDestOffsetX { get; set; } = 25f;
    public float PailDestOffsetY { get; set; } = 20f;
    public string FootballTrack { get; set; } = "zombie_football_helmet";
    public float FootballTrackOffsetX { get; set; } = 37f;
    public float FootballTrackOffsetY { get; set; } = -60f;
    public float FootballImageWidth { get; set; } = 66f;
    public float FootballImageHeight { get; set; } = 73f;
    public float FootballDestOffsetX { get; set; } = 20f;
    public float FootballDestOffsetY { get; set; } = 20f;
    public string DoorTrack { get; set; } = "anim_screendoor";
    public float DoorImageWidth { get; set; } = 66f;
    public float DoorImageHeight { get; set; } = 123f;
    public float DoorDestOffsetX { get; set; } = 30f;
    public float LadderImageWidth { get; set; } = 77f;
    public float LadderImageHeight { get; set; } = 121f;
    public float LadderPosOffsetX { get; set; } = 31f;
    public float LadderPosOffsetY { get; set; } = 20f;
    public float LadderDestOffsetX { get; set; } = 30f;
    public string PogoTrack { get; set; } = "Zombie_pogo_stick";
    public float PogoPosOffsetX { get; set; } = 40f;
    public float PogoPosOffsetY { get; set; } = 84f;
    public float PogoDestOffsetX { get; set; } = 30f;
    public string JackTrack { get; set; } = "Zombie_jackbox_box";
    public float JackImageWidth { get; set; } = 58f;
    public float JackImageHeight { get; set; } = 57f;
    public float JackDestOffsetX { get; set; } = 20f;
    public float JackDestOffsetY { get; set; } = 15f;
    public string DiggerTrack { get; set; } = "Zombie_digger_pickaxe";
    public float DiggerImageWidth { get; set; } = 48f;
    public float DiggerImageHeight { get; set; } = 47f;
    public float DiggerDestOffsetX { get; set; } = 45f;
    public float DiggerDestOffsetY { get; set; } = 15f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>One placed ladder GridItem candidate for the Magnet-shroom's grid scan.
/// The project has no live ladder-grid-item subsystem in W4 (LADDER_ZOMBIE is dataOnly and
/// not in any W4 allowed list), so the host supplies candidates through a generic hook;
/// the pure selection rule below is the exact source arithmetic and is unit-tested.</summary>
public readonly record struct MagnetLadderItem(long Handle, int Column, int Row);

/// <summary>Pure rules of UpdateMagnetShroom target selection (Plant.cpp 2061-2158).</summary>
public static class MagnetShroomRules
{
    public readonly record struct ZombieRect(float X, float Y, float Width, float Height)
    {
        public float Right => X + Width;
        public float Bottom => Y + Height;
    }

    /// <summary>Zombie::GetZombieRect 8305-8323 for a live zombie: offset (mX, mY + mBodyY),
    /// bodyY=-mAltitude; data body span (Melee bodyLeft/bodyWidth; Pogo dynamic BodyTopOffset).</summary>
    public static ZombieRect GetZombieRect(ActorInstance zombie)
    {
        var body = ZombieBodySpan.From(zombie);
        var x = MathF.Truncate(zombie.X) + body.Left;
        var y = zombie.Y - zombie.Altitude + zombie.BodyTopOffset;
        return new ZombieRect(x, y, body.Width, 115f);
    }

    /// <summary>GetCircleRectOverlap: nearest point of the rect to the circle centre, inclusive.</summary>
    public static bool CircleOverlapsRect(float centerX, float centerY, float radius, in ZombieRect rect)
    {
        var nearestX = Math.Clamp(centerX, rect.X, rect.Right);
        var nearestY = Math.Clamp(centerY, rect.Y, rect.Bottom);
        var dx = centerX - nearestX;
        var dy = centerY - nearestY;
        return dx * dx + dy * dy <= radius * radius;
    }

    public static bool CircleOverlapsZombie(float centerX, float centerY, float radius, ActorInstance zombie) =>
        CircleOverlapsRect(centerX, centerY, radius, GetZombieRect(zombie));

    /// <summary>UpdateMagnetShroom 2063-2096 skip conditions + iron predicate (see 2083-2096).
    /// The Digger phase choice uses its component state constants (tunneling 32, stunned 36,
    /// walking 37); Pogo uses Definition.Pogo, Jack RUNNING uses its component StateRunning.
    /// </summary>
    public static bool IsEligibleTarget(ActorInstance zombie)
    {
        if (zombie is null || !zombie.IsZombie || !zombie.IsAlive)
            return false;
        if (zombie.MindControlled || zombie.HeadDropped)
            return false;
        if (zombie.Falling || zombie.GraveRising)
            return false;
        if (zombie.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return false;
        var diggerPhase = zombie.Definition.Digger is not null &&
            zombie.State is DiggerComponent.StateTunneling or DiggerComponent.StateStunned or DiggerComponent.StateWalking;
        var pogo = zombie.Definition.Pogo is not null;
        if (diggerPhase || pogo)
        {
            if (!zombie.HasObject)
                return false;
        }
        else if (!(zombie.HelmetType == ArmorFoley.HelmetPail || zombie.HelmetType == ArmorFoley.HelmetFootball ||
                   zombie.ShieldType == ArmorFoley.ShieldDoor || zombie.ShieldType == ArmorFoley.ShieldLadder ||
                   (zombie.Definition.JackInTheBox is not null && zombie.State == JackInTheBoxComponent.StateRunning)))
        {
            return false;
        }
        return true;
    }

    public static float TargetDistance(ActorInstance plant, ActorInstance zombie, MagnetShroomDefinition spec)
    {
        var rect = GetZombieRect(zombie);
        var dx = plant.X - rect.X;
        var dy = plant.Y - rect.Y;
        var distance = MathF.Sqrt(dx * dx + dy * dy) + MathF.Abs(zombie.Row - plant.Row) * spec.RowDistancePenalty;
        return distance;
    }

    /// <summary>UpdateMagnetShroom 2056-2116: iterate mZombies in board order, apply the skip
    /// conditions, radius = eating ? 320 : 270 around (mX, mY+20), reject rect.mX &gt; 800 or
    /// |row diff| &gt; 2; keep the lowest distance (ties keep the first in board order).</summary>
    public static ActorInstance? FindClosestTarget(ActorInstance plant, IReadOnlyList<ActorInstance> zombies,
        MagnetShroomDefinition spec)
    {
        ActorInstance? closest = null;
        var closestDistance = 0f;
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (zombie is null || !IsEligibleTarget(zombie))
                continue;
            var diffY = zombie.Row - plant.Row;
            if (diffY > spec.RowSpan || diffY < -spec.RowSpan)
                continue;
            var rect = GetZombieRect(zombie);
            if (rect.X > spec.BoardWidth)
                continue;
            var radius = zombie.IsEating ? spec.EatingRadius : spec.Radius;
            if (!CircleOverlapsRect(plant.X, plant.Y + spec.CenterOffsetY, radius, rect))
                continue;
            var distance = TargetDistance(plant, zombie, spec);
            if (closest is null || distance < closestDistance)
            {
                closest = zombie;
                closestDistance = distance;
            }
        }
        return closest;
    }

    /// <summary>UpdateMagnetShroom 2118-2140: placed ladders with max(|dx|,|dy|) &lt;= 2, choose
    /// smallest squareDistance + diffY*0.05 (max-norm, row bias). Board order ties keep first.
    /// </summary>
    public static bool TryFindClosestLadder(int plantColumn, int plantRow, IReadOnlyList<MagnetLadderItem> ladders,
        out MagnetLadderItem picked)
    {
        picked = default;
        var found = false;
        var best = 0f;
        for (var i = 0; i < ladders.Count; i++)
        {
            var ladder = ladders[i];
            var diffX = Math.Abs(ladder.Column - plantColumn);
            var diffY = Math.Abs(ladder.Row - plantRow);
            var squareDistance = Math.Max(diffX, diffY);
            if (squareDistance > 2)
                continue;
            var distance = squareDistance + diffY * 0.05f;
            if (!found || distance < best)
            {
                found = true;
                best = distance;
                picked = ladder;
            }
        }
        return found;
    }
}

/// <summary>
/// P_32 MAGNET_SHROOM runtime. Mirrors Plant::UpdateMagnetShroom exactly: item travel
/// (0.05 of the vector to mX+destOffset per tick while magnitude &gt; 20), state CHARGING
/// (mStateCountdown==0 -&gt; READY, roll 10..15, PlayBodyReanim anim_idle blend 30, clear item 0),
/// state SUCKING (body anim_shooting PLAY_ONCE_AND_HOLD 12fps 26f -&gt; loopCount &gt; 0 -&gt;
/// CHARGING, anim_nonactive_idle2 blend20 rate2), otherwise (READY/NOTREADY) target scan
/// (radius 270 / eating 320, row +-2, center mY+20; nearest distance + |row|*80) then placed
/// ladders. MagnetShroomAttactItem reproduces every iron branch and shared-RNG dest rolls.
/// </summary>
public sealed class MagnetShroomComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateReady = 1;
    public const int StateSucking = 26;
    public const int StateCharging = 27;

    private readonly MagnetShroomDefinition _spec;
    private readonly MagnetItemState[] _items;
    private int _suckAnimTicksRemaining;

    public MagnetShroomComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.MagnetShroom ?? throw new InvalidOperationException($"{actor.Id} magnetShroom component has no magnetShroom data block");
        _items = new MagnetItemState[Math.Max(1, _spec.MaxItems)];
        for (var i = 0; i < _items.Length; i++) _items[i] = new MagnetItemState();
    }

    public string Type => "magnetShroom";
    public MagnetShroomDefinition Spec => _spec;
    public IReadOnlyList<MagnetItemState> Items => _items;
    public int SuckAnimationTicksRemaining => _suckAnimTicksRemaining;

    /// <summary>Plant::DoBlink 3025-3027: SUCKING / CHARGING block the blink attach (after the
    /// unconditional 400+Rand(400) pre-roll, PlantBlinkRules does that roll before this check).</summary>
    public static bool IsBlinkBlockedState(int state) => state == StateSucking || state == StateCharging;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        actor.State = _spec.NotReadyState;
        actor.StateTimer = 0;
        _suckAnimTicksRemaining = 0;
        for (var i = 0; i < _items.Length; i++) _items[i].Reset();
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        // Plant::UpdateAbilities 2542-2548: asleep / squished plants return before the state
        // countdown and UpdateMagnetShroom; the countdown decrement precedes the state switch.
        if (actor.Sleeping || actor.Squished)
            return;
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        UpdateMagnet(actor, context);
    }

    private void UpdateMagnet(ActorInstance actor, ActorContext context)
    {
        // 2010-2022: move every live item 5% of its vector to (mX+destOffsetX, mY+destOffsetY)
        // while that vector's magnitude is > 20 (X and Y use the same pre-update vector).
        for (var i = 0; i < _items.Length; i++)
        {
            var item = _items[i];
            if (item.ItemType == MagnetItemType.None)
                continue;
            var vx = actor.X + item.DestOffsetX - item.PosX;
            var vy = actor.Y + item.DestOffsetY - item.PosY;
            if (MathF.Sqrt(vx * vx + vy * vy) > 20f)
            {
                item.PosX += vx * 0.05f;
                item.PosY += vy * 0.05f;
            }
        }

        if (actor.State == _spec.ChargingState)
        {
            if (actor.StateTimer == 0)
            {
                // 2026-2039: mState=READY; aAnimRate=RandRangeFloat(10,15); PlayBodyReanim(
                // anim_idle, LOOP, 30, aAnimRate); mMagnetItems[0].mItemType=NONE.
                actor.State = _spec.ReadyState;
                var span = MathF.Max(0f, _spec.IdleRateMaxFps - _spec.IdleRateMinFps);
                var rate = _spec.IdleRateMinFps + (span > 0f ? (float)context.Rng.NextFloatRange(span) : 0f);
                // 1051 2026-2039 rolls 10..15 and calls PlayBodyReanim(anim_idle, LOOP, 30, rate),
                // then IZ sets mAnimRate=0 (2045-2049). The roll is kept in both modes.
                actor.BodyAnimationRateFps = actor.IZombieFrozenAnimation ? 0f : rate;
                _items[0].ItemType = MagnetItemType.None;
            }
        }
        else if (actor.State == _spec.SuckingState)
        {
            // 2041-2055: body reanim loopCount>0 -> PlayBodyReanim(anim_nonactive_idle2, LOOP,
            // 20, 2.0) and CHARGING. The shooting clip is 26 frames at 12 fps: the 217th
            // Reanimation::Update ends tick S+216; UpdateMagnetShroom sees loopCount on S+217.
            if (_suckAnimTicksRemaining > 0)
            {
                _suckAnimTicksRemaining--;
                if (_suckAnimTicksRemaining == 0)
                    actor.State = _spec.ChargingState;
            }
        }
        else
        {
            // 2056-2116: living / headed / not mind-controlled / height NORMAL / not grave-rising
            // / not dying; rect.mX <= 800; row +-2; iron predicate; circle vs zombie rect.
            var closest = MagnetShroomRules.FindClosestTarget(actor, context.Host.ZombieInstances, _spec);
            if (closest is not null)
            {
                AttackItem(actor, context, closest);
                return;
            }
            // 2118-2157: placed ladder GridItem within Chebyshev distance 2 of mPlantCol/mRow.
            if (context.Host.TryFindMagnetLadder(actor, out var ladder) &&
                MagnetShroomRules.TryFindClosestLadder(actor.Column, actor.Row, ladder, out var picked))
            {
                StartSucking(actor, context);
                context.Host.MagnetLadderRequest(actor, picked);
                var item = _items[0];
                item.PosX = context.Host.GetGridPixelX(picked.Column) + 40f;
                item.PosY = context.Host.GetGridPixelY(picked.Column, picked.Row);
                item.DestOffsetX = RandSigned(context) + 10f;
                item.DestOffsetY = RandSigned(context);
                item.ItemType = MagnetItemType.LadderPlaced;
            }
        }
    }

    private float RandSigned(ActorContext context) =>
        _spec.DestRandomRange > 0f ? (float)(context.Rng.NextFloatRange(2f * _spec.DestRandomRange) - _spec.DestRandomRange) : 0f;

    private void StartSucking(ActorInstance actor, ActorContext context)
    {
        // 1860-1863 / 2144-2147: SUCKING, countdown=1500, anim_shooting once-hold 20,12fps, cue.
        actor.State = _spec.SuckingState;
        actor.StateTimer = _spec.SuckCountdownTicks;
        _suckAnimTicksRemaining = Math.Max(1, (int)MathF.Ceiling(
            _spec.SuckAnimationFrames * 100f / MathF.Max(0.001f, _spec.SuckRateFps)));
        if (!string.IsNullOrEmpty(_spec.Cue))
            context.Cue(_spec.Cue);
    }

    /// <summary>Plant.cpp 1858-1970 MagnetShroomAttactItem: branch order is the source order
    /// (PAIL, FOOTBALL, DOOR, LADDER, POGO, JACK_RUNNING, DIGGER); the state changes and their
    /// shared-RNG draws happen before the item destination rolls in the source line order.</summary>
    private void AttackItem(ActorInstance actor, ActorContext context, ActorInstance zombie)
    {
        StartSucking(actor, context);
        var item = _items[0];
        var armor = zombie.Definition.ArmorAppearance;
        if (zombie.HelmetType == ArmorFoley.HelmetPail)
        {
            var damageIndex = armor?.Helmet?.DamageIndexFor(zombie.HelmetHealth, zombie.HelmetMaxHealth) ?? 0;
            zombie.HelmetHealth = 0;
            zombie.HelmetType = ArmorFoley.HelmetNone;
            zombie.SuppressHelmetDropParticle();
            TrackCenterOrFallback(context.Host, zombie, _spec.PailTrack, 0f, 0f, out var px, out var py);
            item.PosX = px - _spec.PailImageWidth * 0.5f;
            item.PosY = py - _spec.PailImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.PailDestOffsetX;
            item.DestOffsetY = RandSigned(context) + _spec.PailDestOffsetY;
            item.ItemType = MagnetItemType.Pail1 + damageIndex;
        }
        else if (zombie.HelmetType == ArmorFoley.HelmetFootball)
        {
            var damageIndex = armor?.Helmet?.DamageIndexFor(zombie.HelmetHealth, zombie.HelmetMaxHealth) ?? 0;
            zombie.HelmetHealth = 0;
            zombie.HelmetType = ArmorFoley.HelmetNone;
            zombie.SuppressHelmetDropParticle();
            TrackCenterOrFallback(context.Host, zombie, _spec.FootballTrack,
                _spec.FootballTrackOffsetX, _spec.FootballTrackOffsetY, out var fx, out var fy);
            item.PosX = fx - _spec.FootballImageWidth * 0.5f;
            item.PosY = fy - _spec.FootballImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.FootballDestOffsetX;
            item.DestOffsetY = RandSigned(context) + _spec.FootballDestOffsetY;
            item.ItemType = MagnetItemType.FootballHelmet1 + damageIndex;
        }
        else if (zombie.ShieldType == ArmorFoley.ShieldDoor)
        {
            var damageIndex = armor?.Shield?.DamageIndexFor(zombie.ShieldHealth, zombie.ShieldMaxHealth) ?? 0;
            zombie.ShieldHealth = 0;
            zombie.ShieldType = ArmorFoley.ShieldNone;
            zombie.SuppressShieldDropParticle();
            zombie.State = 0; // mZombiePhase = PHASE_ZOMBIE_NORMAL
            if (!zombie.IsEating)
                StartWalkAnimForMagnet(zombie, context.Host);
            TrackCenterOrFallback(context.Host, zombie, _spec.DoorTrack, 0f, 0f, out var dx, out var dy);
            item.PosX = dx - _spec.DoorImageWidth * 0.5f;
            item.PosY = dy - _spec.DoorImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.DoorDestOffsetX;
            item.DestOffsetY = RandSigned(context);
            item.ItemType = MagnetItemType.Door1 + damageIndex;
        }
        else if (zombie.ShieldType == ArmorFoley.ShieldLadder)
        {
            var damageIndex = armor?.Shield?.DamageIndexFor(zombie.ShieldHealth, zombie.ShieldMaxHealth) ?? 0;
            zombie.ShieldHealth = 0;
            zombie.ShieldType = ArmorFoley.ShieldNone;
            zombie.SuppressShieldDropParticle();
            zombie.State = 0;
            // W5 M4 debt R109: DropShield LADDER -> DetachShield 8869-8877 clears the
            // carrying/placing mode and WalkOverride before ordinary StartWalkAnim(0).
            // Clear them before the walker call so it rolls ordinary speed .23..37 + Rand(2)
            // (not carry .79..81/no Rand2), and keeps climb altitude if already on a ladder.
            var wasClimbing = zombie.LadderClimbActive;
            zombie.LadderCarrying = false;
            zombie.LadderPlacing = false;
            zombie.LadderPlacementTicks = 0;
            zombie.LadderPlacingAnimTicks = 0;
            zombie.LadderPlacingAnimTime = 0f;
            zombie.LadderPlacingLoopReached = false;
            if (!wasClimbing)
            {
                zombie.LadderClimbActive = false;
                zombie.ComponentOwnsWalk = false;
            }
            zombie.WalkOverride = null;
            zombie.WalkHardCutPending = true;
            if (!zombie.IsEating)
                StartWalkAnimForMagnet(zombie, context.Host);
            item.PosX = zombie.X + _spec.LadderPosOffsetX - _spec.LadderImageWidth * 0.5f;
            item.PosY = zombie.Y + _spec.LadderPosOffsetY - _spec.LadderImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.LadderDestOffsetX;
            item.DestOffsetY = RandSigned(context);
            item.ItemType = MagnetItemType.Ladder1 + damageIndex;
        }
        else if (zombie.Definition.Pogo is not null)
        {
            // 1931-1943: PogoBreak(16U) (DAMAGE_DOESNT_LEAVE_BODY suppresses the stick particle),
            // then the track-centre item with the source's ladder-image half-size arithmetic.
            PogoComponent.BreakForMagnet(zombie, context);
            TrackCenterOrFallback(context.Host, zombie, _spec.PogoTrack, 0f, 0f, out var px, out var py);
            item.PosX = px + _spec.PogoPosOffsetX - _spec.LadderImageWidth * 0.5f;
            item.PosY = py + _spec.PogoPosOffsetY - _spec.LadderImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.PogoDestOffsetX;
            item.DestOffsetY = RandSigned(context);
            item.ItemType = zombie.ArmDropped ? MagnetItemType.Pogo3 : MagnetItemType.Pogo1;
        }
        else if (zombie.Definition.JackInTheBox is not null && zombie.State == JackInTheBoxComponent.StateRunning)
        {
            zombie.GetComponent<JackInTheBoxComponent>()?.TryDisarmForMagnet(zombie, context.Host);
            TrackCenterOrFallback(context.Host, zombie, _spec.JackTrack, 0f, 0f, out var jx, out var jy);
            item.PosX = jx - _spec.JackImageWidth * 0.5f;
            item.PosY = jy - _spec.JackImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.JackDestOffsetX;
            item.DestOffsetY = RandSigned(context) + _spec.JackDestOffsetY;
            item.ItemType = MagnetItemType.JackInTheBox;
        }
        else if (zombie.Definition.Digger is not null)
        {
            zombie.GetComponent<DiggerComponent>()?.TryLoseAxeForMagnet(zombie, context.Host);
            TrackCenterOrFallback(context.Host, zombie, _spec.DiggerTrack, 0f, 0f, out var dx, out var dy);
            item.PosX = dx - _spec.DiggerImageWidth * 0.5f;
            item.PosY = dy - _spec.DiggerImageHeight * 0.5f;
            item.DestOffsetX = RandSigned(context) + _spec.DiggerDestOffsetX;
            item.DestOffsetY = RandSigned(context) + _spec.DiggerDestOffsetY;
            item.ItemType = MagnetItemType.PickAxe;
        }
    }

    private static void TrackCenterOrFallback(IActorHost host, ActorInstance zombie, string track,
        float offsetX, float offsetY, out float x, out float y)
    {
        if (host.TryGetActorTrackCenter(zombie, track, out var point))
        {
            x = point.X + offsetX;
            y = point.Y + offsetY;
            return;
        }
        // Headless/mock hosts without a visual: deterministic fallback from the actor origin
        // (never used by the real window host, which resolves GetTrackPosition from the body).
        x = zombie.X + offsetX;
        y = zombie.Y + offsetY;
    }

    private static void StartWalkAnimForMagnet(ActorInstance zombie, IActorHost host)
    {
        var walker = zombie.GetComponent<WalkerComponent>();
        if (walker is null) return;
        zombie.Phase = ActorPhase.Walking;
        zombie.WalkHardCutPending = true;
        walker.StartWalkAnim(zombie, host);
    }

    /// <summary>Plant::IsNocturnal 5091 (MAGNETSHROOM). Used only for documentation/tests.</summary>
    public static bool IsNocturnal => true;
}
