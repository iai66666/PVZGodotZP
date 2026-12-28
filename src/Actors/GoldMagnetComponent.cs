using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Host coin view for Plant::FindGoldMagnetTarget (live Coin list snapshot).</summary>
public readonly record struct GoldMagnetCoinInfo(int Id, CoinKind Kind, int Value, float X, float Y, int Age,
    bool FromPresent, bool Collected);

/// <summary>
/// R147 P_46 GOLD_MAGNET. Mirrors Plant.cpp 2161-2307:
///  - every tick move magnet items toward (mX+destOffsetX,mY+destOffsetY); distance &lt; 20 credits
///    the item's money value directly to the wallet + Board.mCoinsCollected (never ScoreCoin /
///    mLevelCoinsCollected / mDiamondsCollected) and plays FOLEY_COIN;
///  - CHARGING (countdown decremented by UpdateAbilities) reaches READY at 0;
///  - SUCKING anim_attract frame timed event 0.4s -> FOLEY_MAGNETSHROOM + fill all empty slots;
///    when the clip has finished and no coin remains in flight -> idle at 14fps, CHARGING,
///    countdown RandRangeInt(200,300);
///  - otherwise (READY) aboutToSuck gate, Sexy::Rand(50)==0 and a live money coin are required
///    to start SUCKING, show the coin bank, and play anim_attract ONCE_AND_HOLD blend20 rate12.
/// Coin source rules: only live money coins, not FromPresent, not already collected, age>=50,
/// nearest by centre Distance2D to plant centre (mX+40,mY+40), strict &lt; keeps first in list.
/// </summary>
public sealed class GoldMagnetComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateReady = 1;
    public const int StateSucking = 26;
    public const int StateCharging = 27;

    private readonly MagnetItemState[] _items;
    private readonly int _maxItems;
    private readonly int _suckRateFps;
    private readonly int _suckFrames;
    private readonly int _timedEventTicks;
    private readonly float _aboutToSuckProgress;
    private readonly int _chargeMinTicks;
    private readonly int _chargeMaxTicks;
    private readonly float _idleRateFps;
    private readonly string _cue;
    private readonly string _coinCue;
    private readonly int _suckBlendTicks;
    private int _suckAnimTicksRemaining;
    private int _suckTicksElapsed;
    private bool _timedEventFired;

    public GoldMagnetComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = actor;
        _maxItems = Math.Max(1, definition.GetInt("maxItems", 5));
        _items = new MagnetItemState[_maxItems];
        for (var i = 0; i < _items.Length; i++) _items[i] = new MagnetItemState();
        _suckRateFps = Math.Max(1, definition.GetInt("suckRateFps", 12));
        _suckFrames = Math.Max(1, definition.GetInt("suckAnimationFrames", 31));
        // R151 F-01: source ShouldTriggerTimedEvent(0.4) is normalized mAnimTime; anim_attract
        // 31 frames at 12 fps reaches 0.4 on tick104. AboutToSuck is mAnimTime < 0.5 (ticks1..129).
        var timedProgress = definition.GetFloat("timedEventProgress", -1f);
        _timedEventTicks = timedProgress >= 0f
            ? ReanimTimedEvent.FirstTick(_suckFrames, _suckRateFps, timedProgress)
            : Math.Max(1, definition.GetInt("timedEventTicks", 104));
        _aboutToSuckProgress = definition.GetFloat("aboutToSuckProgress", 0.5f);
        _chargeMinTicks = Math.Max(1, definition.GetInt("chargeMinTicks", 200));
        _chargeMaxTicks = Math.Min(300, Math.Max(_chargeMinTicks, definition.GetInt("chargeMaxTicks", 300)));
        _idleRateFps = Math.Max(1f, definition.GetFloat("idleRateFps", 14f));
        _cue = definition.GetString("cue", "magnetshroom");
        _coinCue = definition.GetString("coinCue", "coin_collected");
        _suckBlendTicks = Math.Max(0, definition.GetInt("suckBlendTicks", 20));
    }

    public string Type => "goldMagnet";
    public IReadOnlyList<MagnetItemState> Items => _items;
    public int MaxItems => _maxItems;
    public int SuckAnimationTicksRemaining => _suckAnimTicksRemaining;
    public int SuckTicksElapsed => _suckTicksElapsed;
    public int TimedEventTick => _timedEventTicks;
    public int AboutToSuckLastTick => (int)Math.Floor(_aboutToSuckProgress / ReanimTimedEvent.Step(_suckFrames, _suckRateFps));
    public bool TimedEventFired => _timedEventFired;
    // _suckTicksElapsed counts completed Tick calls starting from 0 on entry. The entry tick
    // itself starts anim_attract before UpdateReanim, so after that tick (and at every later
    // tick boundary) the source mAnimTime has one more completed update than that counter.
    // Other magnets query AboutToSuck before or after this actor's Tick in board order; using
    // the actual boundary count keeps the 0.5 cutoff order-independent (source Plant.cpp 2242).
    public bool AboutToSuck => StateIsSucking &&
        ReanimTimedEvent.AnimationTime(_suckFrames, _suckRateFps, _suckTicksElapsed + 1) < _aboutToSuckProgress;
    private bool StateIsSucking { get; set; }
    public int SuckRateFps => _suckRateFps;
    public string SuckAnimation => "anim_attract";
    public int SuckBlendTicks => _suckBlendTicks;
    public float IdleRateFps => _idleRateFps;
    /// <summary>Plant::DoBlink 3052-3054 shares SUCKING/CHARGING with Magnet-shroom; both block
    /// attaching a new blink after the unconditional 400+Rand(400) pre-roll.</summary>
    public static bool IsBlinkBlockedState(int state) => state is StateSucking or StateCharging;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        // PlantInitialize leaves every plant at STATE_NOTREADY; GoldMagnet's idle branch in
        // UpdateGoldMagnetShroom is the else arm, not STATE_READY. READY is first entered only
        // when CHARGING counts down to zero (source Plant.cpp 106, 2294-2299).
        actor.State = StateNotReady;
        actor.StateTimer = 0;
        StateIsSucking = false;
        for (var i = 0; i < _items.Length; i++) _items[i].Reset();
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        if (actor.Sleeping || actor.Squished)
            return;
        if (actor.StateTimer > 0)
            actor.StateTimer--;
        UpdateGoldMagnet(actor, context);
    }

    private static float CenterDistance(ActorInstance actor, in GoldMagnetCoinInfo coin)
    {
        var dx = (actor.X + 40f) - (coin.X + 30f);
        var dy = (actor.Y + 40f) - (coin.Y + 30f);
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private GoldMagnetCoinInfo? FindClosest(ActorInstance actor, ActorContext context)
    {
        GoldMagnetCoinInfo? best = null;
        var bestDistance = 0f;
        var coins = context.Host.GoldMagnetCoins();
        for (var i = 0; i < coins.Count; i++)
        {
            var coin = coins[i];
            if (coin.Collected || coin.FromPresent || coin.Age < 50)
                continue;
            if (coin.Kind is not (CoinKind.Silver or CoinKind.Gold or CoinKind.Diamond))
                continue;
            var distance = CenterDistance(actor, coin);
            if (best is null || distance < bestDistance)
            {
                best = coin;
                bestDistance = distance;
            }
        }
        return best;
    }

    private bool AnyAboutToSuck(ActorInstance actor, ActorContext context)
    {
        var plants = context.Host.PlantInstances;
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || plant.Handle == actor.Handle || !plant.IsPlant || !plant.IsAlive)
                continue;
            if (PlantStackRules.IsNotOnGround(plant))
                continue;
            if (!plant.Definition.HasComponent("goldMagnet"))
                continue;
            if (plant.GetComponent<GoldMagnetComponent>() is { } other && other.StateIsSucking && other.AboutToSuck)
                return true;
        }
        return false;
    }

    private void StartSucking(ActorInstance actor, ActorContext context)
    {
        StateIsSucking = true;
        actor.State = StateSucking;
        _suckTicksElapsed = 0;
        _timedEventFired = false;
        _suckAnimTicksRemaining = Math.Max(1, (int)MathF.Ceiling(_suckFrames * 100f / MathF.Max(1f, _suckRateFps)));
        context.Host.GoldMagnetShowBankRequest();
    }

    private void UpdateGoldMagnet(ActorInstance actor, ActorContext context)
    {
        var anyCoinSeeking = false;
        // Plant.cpp 2238-2252: live magnet items contract toward (mX+destOffsetX,mY+destOffsetY).
        for (var i = 0; i < _items.Length; i++)
        {
            var item = _items[i];
            if (item.ItemType == MagnetItemType.None)
                continue;
            var dx = actor.X + item.DestOffsetX - item.PosX;
            var dy = actor.Y + item.DestOffsetY - item.PosY;
            var distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance < 20f)
            {
                var kind = item.ItemType switch
                {
                    MagnetItemType.SilverCoin => CoinKind.Silver,
                    MagnetItemType.GoldCoin => CoinKind.Gold,
                    MagnetItemType.Diamond => CoinKind.Diamond,
                    _ => (CoinKind?)null,
                };
                if (kind is { } k)
                {
                    context.Host.GoldMagnetCreditRequest(CoinRules.GetCoinValue(k));
                    if (_coinCue.Length > 0) context.Cue(_coinCue);
                }
                item.Reset();
                continue;
            }
            // PvzpAnimateCurveFloatTime(30,0,aDistance,0.02,0.05,LINEAR): 30+ px -> .02,
            // 0 -> .05, linear in between. pos += vector * speed (not normalized).
            var t = Math.Clamp((30f - distance) / 30f, 0f, 1f);
            var speed = 0.02f + 0.03f * t;
            item.PosX += dx * speed;
            item.PosY += dy * speed;
            anyCoinSeeking = true;
        }

        if (actor.State == StateCharging)
        {
            if (actor.StateTimer == 0)
                actor.State = StateReady;
            return;
        }

        if (actor.State == StateSucking)
        {
            _suckTicksElapsed++;
            if (!_timedEventFired && _suckTicksElapsed >= _timedEventTicks)
            {
                _timedEventFired = true;
                if (_cue.Length > 0) context.Cue(_cue);
                FillEmptySlots(actor, context);
                anyCoinSeeking = false;
                for (var i = 0; i < _items.Length; i++)
                    if (_items[i].ItemType != MagnetItemType.None) { anyCoinSeeking = true; break; }
            }
            if (_suckAnimTicksRemaining > 0)
                _suckAnimTicksRemaining--;
            if (_suckAnimTicksRemaining == 0 && !anyCoinSeeking)
            {
                StateIsSucking = false;
                actor.State = StateCharging;
                actor.BodyAnimationRateFps = _idleRateFps;
                var span = Math.Max(0, _chargeMaxTicks - _chargeMinTicks + 1);
                actor.StateTimer = _chargeMinTicks + (span > 0 ? context.Rng.NextBelow(span) : 0);
            }
            return;
        }

        // READY / other: short-circuit order is source order; Rand(50) is drawn on every
        // eligible tick (including no coin) and is not drawn while another gold magnet is
        // still in the first 0.5s of its attract animation.
        if (!AnyAboutToSuck(actor, context) && context.Rng.NextBelow(50) == 0 &&
            FindClosest(actor, context) is not null)
        {
            StartSucking(actor, context);
        }
    }

    private void FillEmptySlots(ActorInstance actor, ActorContext context)
    {
        for (var i = 0; i < _items.Length; i++)
        {
            if (_items[i].ItemType != MagnetItemType.None)
                continue;
            if (FindClosest(actor, context) is not { } coin)
                return;
            if (!context.Host.GoldMagnetTakeCoin(coin.Id))
                continue;
            var item = _items[i];
            item.PosX = coin.X + 15f;
            item.PosY = coin.Y + 15f;
            item.DestOffsetX = 20f + (float)context.Rng.NextFloatRange(20f);
            item.DestOffsetY = (float)context.Rng.NextFloatRange(20f);
            item.ItemType = coin.Kind switch
            {
                CoinKind.Silver => MagnetItemType.SilverCoin,
                CoinKind.Gold => MagnetItemType.GoldCoin,
                _ => MagnetItemType.Diamond,
            };
        }
    }
}
