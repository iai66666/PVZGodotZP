using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 ZOMBIQUARIUM pure simulation (PVZ 1.0.0.1051 Challenge.cpp 3651-3789,
/// Zombie.cpp 3054-3238, Coin.cpp). 100 Hz fixed tick, no Godot types.
/// Rules held here:
///   * start 50 sun + two free Snorkel zombies + feed advice;
///   * 2D swim box 0..680 x 100..400 with drift/accel/back-and-forth phases, 300 max HP,
///     -10 HP every 100 ticks, COIN_SUN every 1000..1500 ticks;
///   * below 150 HP a zombie homes to the closest brain aged >=15, and within 50 px eats,
///     heals 200 (cap 300), holds the bite animation, then swims again;
///   * left click feeds a brain for 5 sun (max 3 live brains) in tank 80..720 x 90..430;
///   * packet 0 buys Snorkel for 100 (max 100 live), packet 1 buys the trophy for 1000
///     which spawns the level award and starts the 600-tick white fade;
///   * zero zombies before the award is game over;
///   * tutorial / progress / advice / auto-level-award follow ZombiquariumUpdate exactly.
/// </summary>
public enum ZombiquariumZombiePhase { Drift, Accel, BackAndForth, Bite, Dying }
public enum ZombiquariumAnim { Swim, Bite, Death }
public enum ZombiquariumTutorialState { Off, BuySnorkel, BoughtSnorkel, ClickTrophy }
public enum ZombiquariumAdviceType { None, Feed, CollectSun, AlmostThere, BuySnorkel, ClickTrophy }
public enum ZombiquariumAwardKind { None, Trophy, MoneyBag, GoldSunflower }

public sealed class ZombiquariumZombie
{
    public int Id;
    public float PosX, PosY;
    public float VelX, VelZ;
    public int BodyHealth = 200;
    public int BodyMaxHealth = 300;
    public ZombiquariumZombiePhase Phase = ZombiquariumZombiePhase.Drift;
    public int PhaseCounter = 200;
    public int SummonCounter;
    public int Age;
    public int BiteTicks;
    public int DeathTicks;
    public int FadeCounter = -1;
    public float AnimRateFps = 9f;
    public ZombiquariumAnim Anim = ZombiquariumAnim.Swim;
    public int AnimSerial;
    public bool Removed;

    /// <summary>Zombie::IsWalkingBackwards 4985-4991: velZ &lt; pi/2 or &gt; 3pi/2, i.e. velX &gt; 0.</summary>
    public bool IsWalkingBackwards => VelZ < MathF.PI * 0.5f || VelZ > MathF.PI * 1.5f;
    public bool IsDeadOrDying => Phase == ZombiquariumZombiePhase.Dying;
    public int IntX => (int)PosX;
    public int IntY => (int)PosY;
}

public sealed class ZombiquariumBrain
{
    public int Id;
    public float PosX, PosY;
    public int Counter;
    public bool Removed;
}

/// <summary>Level award item coin (COIN_TROPHY / COIN_AWARD_MONEY_BAG / gold sunflower).</summary>
public sealed class ZombiquariumAwardCoin
{
    public ZombiquariumAwardKind Kind;
    public float PosX, PosY;
    public float StartX, StartY;
    public float Scale = 1f;
    public int Counter;
    public int Width, Height;
    public int Id;
    public long DrawOrder;
}

public sealed class ZombiquariumSimulation
{
    public const int WinningScore = 1000;
    public const int ProgressMeterCounter = 150;
    public const int SnorkelCost = 100;
    public const int TrophyCost = 1000;
    public const int BrainCost = 5;
    public const int MaxBrains = 3;
    public const int MaxZombiesOnScreen = 100;
    public const int StartingSun = 50;
    public const int FadeOutTicks = 600;
    public const int AdviceDuration = 500;
    public const int SunValueDefault = 25;
    public const int SunDisappearTicks = 750;
    public const int SunFadeTicks = 15;
    public const int MoneyFadeTicks = 15;
    public const int PresentAutoCollectAge = 80;
    public const int MoneyDisappearTicks = 750;
    public const int OutOfMoneyDuration = 70;
    public const float SunCollectTargetX = 45f;
    public const float SunCollectTargetY = 30f;
    public const float CoinCollectTargetX = 39f;
    public const float CoinCollectTargetY = 558f;
    public const int AwardGridX = 2, AwardGridY = 0;
    public const int AwardWidthTrophy = 83, AwardHeightTrophy = 63;
    public const int AwardWidthMoneyBag = 91, AwardHeightMoneyBag = 85;
    public const int AwardWidthGoldFlower = 157, AwardHeightGoldFlower = 269;

    private readonly List<ZombiquariumZombie> _zombies = new();
    private readonly List<ZombiquariumBrain> _brains = new();
    private readonly List<SunToken> _suns = new();
    private readonly List<CoinToken> _coins = new();
    private readonly List<string> _sounds = new();
    private readonly List<LevelResumeAction> _resumeActions = new();
    private readonly bool[] _helpDisplayed = new bool[6];
    /// <summary>v1.1.4 V114-save: replay journal of the real click actions. Silent replay sets
    /// this false so the same input methods do not append duplicate actions.</summary>
    public bool ResumeRecording { get; set; } = true;
    public IReadOnlyList<LevelResumeAction> ResumeActions => _resumeActions;
    /// <summary>v1.1.4 V114-save: after silent replay, adopt the captured click history so later
    /// clicks append to it and a subsequent Leave Game writes a complete journal.</summary>
    public void RestoreResumeActions(IReadOnlyList<LevelResumeAction> actions)
    {
        _resumeActions.Clear();
        foreach (var action in actions) _resumeActions.Add(action.Clone());
    }
    private int _nextZombieId = 1;
    private int _nextBrainId = 1;
    private int _nextSunId = 1;
    private int _nextCoinId = 1;
    private int _nextDrawOrder = 1;
    private int _nextAwardId = 1;

    public Mt19937 Rng { get; }
    public int Tick { get; private set; }
    public int SunMoney { get; private set; }
    public int OutOfMoneyCounter { get; private set; }
    public int ProgressMeterWidth { get; private set; }
    public ZombiquariumTutorialState TutorialState { get; private set; } = ZombiquariumTutorialState.Off;
    /// <summary>-1 hidden, 0 Snorkel packet, 1 Trophy packet (Challenge.cpp 3750-3765).</summary>
    public int TutorialArrowPacket { get; private set; } = -1;
    public string AdviceKey { get; private set; } = string.Empty;
    public int AdviceTicksRemaining { get; private set; }
    public ZombiquariumAdviceType CurrentAdviceType { get; private set; } = ZombiquariumAdviceType.None;
    public bool LevelAwardSpawned { get; private set; }
    public int FadeCounter { get; private set; } = -1;
    public bool Won { get; private set; }
    public bool Lost { get; private set; }
    /// <summary>Scene sets from MenuSettings.AutoCollect each tick (r109 project option).</summary>
    public bool AutoCollectSuns { get; set; }
    /// <summary>Frame count of anim_aquarium_bite at 24 fps, expressed in 100 Hz ticks (scene supplies).</summary>
    public int BiteAnimTicks { get; set; } = 63;
    /// <summary>Frame count of anim_aquarium_death at 14 fps, expressed in 100 Hz ticks (scene supplies).</summary>
    public int DeathAnimTicks { get; set; } = 265;
    public bool ChallengePreviouslyBeaten { get; }
    public int TotalTrophiesBefore { get; }
    public int SunValue { get; }
    public int ZombiesSpawned { get; private set; }
    public int BrainsDropped { get; private set; }
    public int SunsSpawned { get; private set; }
    public int SunsAutoCollected { get; private set; }
    public int SunsCollected { get; private set; }
    public int CoinsScored { get; private set; }
    public int AwardSerial { get; private set; }
    public int PlantingParticleSerial { get; private set; }
    public float PlantingParticleX { get; private set; }
    public float PlantingParticleY { get; private set; }
    public ZombiquariumAwardKind AwardKind { get; private set; } = ZombiquariumAwardKind.None;
    public ZombiquariumAwardCoin? AwardCoin { get; private set; }
    /// <summary>Wallet credits performed by Coin::ScoreCoin during this run (internal 1/5/100 units).</summary>
    public List<int> CoinScoredValues { get; } = new();
    public int SunsInFlightValue
    {
        get
        {
            var sum = 0;
            foreach (var sun in _suns)
                if (sun.Collected) sum += sun.Value;
            return sum;
        }
    }

    public IReadOnlyList<ZombiquariumZombie> Zombies => _zombies;
    public IReadOnlyList<ZombiquariumBrain> Brains => _brains;
    public IReadOnlyList<SunToken> Suns => _suns;
    public IReadOnlyList<CoinToken> Coins => _coins;
    public IReadOnlyList<string> Sounds => _sounds;
    public bool HasLevelAwardDropped => LevelAwardSpawned || FadeCounter >= 0;
    public int LiveZombieCount
    {
        get
        {
            var n = 0;
            foreach (var z in _zombies) if (!z.IsDeadOrDying) n++;
            return n;
        }
    }

    public ZombiquariumSimulation(uint seed, bool challengePreviouslyBeaten = false,
        int totalTrophiesBefore = 0, int sunValue = SunValueDefault)
    {
        Rng = new Mt19937(seed);
        ChallengePreviouslyBeaten = challengePreviouslyBeaten;
        TotalTrophiesBefore = Math.Max(0, totalTrophiesBefore);
        SunValue = sunValue > 0 ? sunValue : SunValueDefault;
        SunMoney = StartingSun;
        // Challenge::InitLevel 524-529: feed advice, then two free Snorkels.
        DisplayAdvice("ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED", ZombiquariumAdviceType.Feed, ZombiquariumAdviceType.Feed);
        SpawnSnorkel();
        SpawnSnorkel();
    }

    public void DrainSounds(List<string> into)
    {
        if (into == null) { _sounds.Clear(); return; }
        into.AddRange(_sounds);
        _sounds.Clear();
    }

    private long NextDrawOrder() => _nextDrawOrder++;
    private float RandFloat(float range) => (float)Rng.NextFloatRange(range);
    private float RandRangeFloat(float min, float max) => min + RandFloat(max - min);
    private int RandRangeInt(int min, int max) => min + Rng.NextBelow(max - min + 1);
    private static float RoundToInt(float value) => MathF.Round(value, MidpointRounding.AwayFromZero);

    public static float CurveLinear(float start, float end, float age, float from, float to)
    {
        var t = (age - start) / (end - start);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        return (to - from) * t + from;
    }
    public static float CurveEaseOut(float start, float end, float age, float from, float to)
    {
        var t = (age - start) / (end - start);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        var w = 2f * t - t * t;
        return (to - from) * w + from;
    }
    public static float CurveEaseInOut(float start, float end, float age, float from, float to)
    {
        var t = (age - start) / (end - start);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        // CURVE_EASE_IN_OUT = TodCurveS(TodCurveS(t)) (TodCurveEvaluate 355).
        var s = 3f * t * t - 2f * t * t * t;
        var w = 3f * s * s - 2f * s * s * s;
        return (to - from) * w + from;
    }

    // ---------------------------------------------------------------- zombie spawn / AI

    /// <summary>Challenge::ZombiquariumSpawnSnorkle 3651-3657 + ZombieInitialize 780-818.</summary>
    public ZombiquariumZombie SpawnSnorkel()
    {
        var z = new ZombiquariumZombie
        {
            Id = _nextZombieId++,
            Phase = ZombiquariumZombiePhase.Drift,
            PhaseCounter = 200,
            BodyHealth = 200,
            BodyMaxHealth = 300,
            Anim = ZombiquariumAnim.Swim,
            AnimSerial = 1,
        };
        // ZombieInitialize: rate 8..10, summon 200..400; ZombiquariumSpawnSnorkle: x 50..650, y 100..400.
        z.AnimRateFps = RandRangeFloat(8f, 10f);
        z.SummonCounter = RandRangeInt(200, 400);
        z.PosX = RandRangeFloat(50f, 650f);
        z.PosY = RandRangeFloat(100f, 400f);
        z.VelX = 0f;
        z.VelZ = 0f;
        _zombies.Add(z);
        ZombiesSpawned++;
        return z;
    }

    private static void SwitchAnim(ZombiquariumZombie z, ZombiquariumAnim anim, float fps)
    {
        z.Anim = anim;
        z.AnimRateFps = fps;
        z.AnimSerial++;
        if (anim == ZombiquariumAnim.Bite) z.BiteTicks = 0;
        if (anim == ZombiquariumAnim.Death) { z.DeathTicks = 0; z.FadeCounter = -1; }
    }

    /// <summary>Zombie::ZombiquariumFindClosestBrain 3054-3107.</summary>
    private bool FindClosestBrain(ZombiquariumZombie z)
    {
        if (HasLevelAwardDropped || z.BodyHealth > 150) return false;
        ZombiquariumBrain? closest = null;
        var closestDistance = 0f;
        foreach (var brain in _brains)
        {
            if (brain.Removed || brain.Counter < 15) continue;
            var dx = brain.PosX + 15f - (z.PosX + 50f);
            var dy = brain.PosY + 15f - (z.PosY + 40f);
            var distance = MathF.Sqrt(dx * dx + dy * dy);
            if (closest == null || distance < closestDistance)
            {
                closest = brain;
                closestDistance = distance;
            }
        }
        if (closest == null) return false;
        if (closestDistance < 50f)
        {
            closest.Removed = true;
            _sounds.Add("slurp");
            z.BodyHealth += 200;
            if (z.BodyHealth > z.BodyMaxHealth) z.BodyHealth = z.BodyMaxHealth;
            SwitchAnim(z, ZombiquariumAnim.Bite, 24f);
            z.Phase = ZombiquariumZombiePhase.Bite;
            z.PhaseCounter = 200;
            return false;
        }
        var rangeY = closest.PosY + 15f - (z.PosY + 40f);
        var rangeX = closest.PosX + 15f - (z.PosX + 50f);
        z.VelZ = MathF.Atan2(rangeY, rangeX);
        if (z.VelZ < 0f) z.VelZ += MathF.PI * 2f;
        z.Phase = ZombiquariumZombiePhase.Accel;
        return true;
    }

    private void DieZombie(ZombiquariumZombie z)
    {
        z.VelX = 0f;
        z.Phase = ZombiquariumZombiePhase.Dying;
        SwitchAnim(z, ZombiquariumAnim.Death, 14f); // Die 8941-8944 anim_aquarium_death 14 fps
        _sounds.Add("zombie_die"); // SOUND_ZOMBAQUARIUM_DIE
    }

    /// <summary>Zombie::Update 4198-4288 + UpdateZombiquarium 3110-3238 for one 100 Hz tick.</summary>
    private void StepZombie(ZombiquariumZombie z)
    {
        z.Age++;
        if (z.Phase == ZombiquariumZombiePhase.Dying)
        {
            z.DeathTicks++;
            if (z.DeathTicks >= DeathAnimTicks && z.FadeCounter == -1) z.FadeCounter = 100;
            if (z.FadeCounter != -1)
            {
                z.FadeCounter--;
                if (z.FadeCounter <= 0) z.Removed = true;
            }
            return;
        }
        if (z.PhaseCounter > 0) z.PhaseCounter--;
        var wasBite = z.Phase == ZombiquariumZombiePhase.Bite;
        if (wasBite)
        {
            z.BiteTicks++;
            if (z.BiteTicks >= BiteAnimTicks)
            {
                SwitchAnim(z, ZombiquariumAnim.Swim, RandRangeFloat(8f, 10f));
                z.Phase = ZombiquariumZombiePhase.Drift;
                z.PhaseCounter = 100;
            }
        }
        else if (!FindClosestBrain(z) && z.PhaseCounter == 0)
        {
            var phaseHit = Rng.NextBelow(7);
            if (phaseHit <= 4)
            {
                z.Phase = ZombiquariumZombiePhase.Accel;
                z.VelZ = RandRangeFloat(0f, MathF.PI * 2f);
                z.PhaseCounter = RandRangeInt(300, 1000);
                z.AnimRateFps = RandRangeFloat(15f, 20f);
            }
            else if (phaseHit == 5)
            {
                z.Phase = ZombiquariumZombiePhase.BackAndForth;
                z.VelZ = 0f;
                z.PhaseCounter = RandRangeInt(300, 1000);
                z.AnimRateFps = RandRangeFloat(15f, 20f);
            }
            else
            {
                z.Phase = ZombiquariumZombiePhase.BackAndForth;
                z.VelZ = MathF.PI;
                z.PhaseCounter = RandRangeInt(300, 1000);
                z.AnimRateFps = RandRangeFloat(15f, 20f);
            }
        }

        var velX = MathF.Cos(z.VelZ);
        var velY = MathF.Sin(z.VelZ);
        var outOfBounds = (z.PosX < 0f && velX < 0f) || (z.PosX > 680f && velX > 0f) ||
                          (z.PosY < 100f && velY < 0f) || (z.PosY > 400f && velY > 0f);
        float maxSpeed;
        if (outOfBounds)
        {
            maxSpeed = z.VelX * 0.3f;
            z.PhaseCounter = Math.Min(100, z.PhaseCounter);
        }
        else if (z.Phase == ZombiquariumZombiePhase.Accel)
            maxSpeed = 0.5f;
        else if (z.Phase == ZombiquariumZombiePhase.BackAndForth)
        {
            if (z.PosX < 200f && velX < 0f) z.VelZ = 0f;
            if (z.PosX > 550f || velX > 0f) z.VelZ = MathF.PI;
            maxSpeed = 0.3f;
        }
        else
            maxSpeed = 0.05f; // DRIFT and BITE
        z.VelX = MathF.Min(maxSpeed, z.VelX + 0.01f);
        z.PosX += velX * z.VelX;
        z.PosY += velY * z.VelX;

        if (!HasLevelAwardDropped)
        {
            if (z.SummonCounter > 0)
            {
                z.SummonCounter--;
                if (z.SummonCounter == 0)
                {
                    _sounds.Add("spawn_sun"); // FOLEY_SPAWN_SUN = throw.ogg
                    SpawnSunFromPlant(z.IntX + 50, z.IntY + 40);
                    z.SummonCounter = RandRangeInt(1000, 1500);
                }
            }
            if (z.Age % 100 == 0)
            {
                z.BodyHealth -= 10; // TakeDamage(10, 8U)
                if (z.BodyHealth <= 0) DieZombie(z);
            }
        }
    }

    // ---------------------------------------------------------------- suns / money / award

    private void SpawnSunFromPlant(int x, int y)
    {
        // CoinInitialize COIN_MOTION_FROM_PLANT 305-310: velY=-1.7-RandFloat(1.7),
        // velX=-0.4+RandFloat(0.8), groundY=posY+15+Rand(20), scale=0.4*GetSunScale.
        var velY = -1.7f - RandFloat(1.7f);
        var velX = -0.4f + RandFloat(0.8f);
        var groundYCenter = y + 15 + Rng.NextBelow(20) + 30f;
        var startScale = 0.4f * SunCoinRules.SunScaleForValue(SunValue);
        var sun = new SunToken(_nextSunId++, x + 30f, y + 30f, groundYCenter, velY, SunValue, 0,
            Falling: false, Collected: false, VelocityX: velX, Scale: startScale, FromPlant: true,
            Grounded: false, FadeTicks: 0, FromCoinMotion: false, DrawOrder: NextDrawOrder());
        SunsSpawned++;
        if (AutoCollectSuns)
        {
            sun = sun with { Collected = true };
            _sounds.Add("sun_collect");
            SunsAutoCollected++;
        }
        _suns.Add(sun);
    }

    private void StepSuns()
    {
        for (var i = _suns.Count - 1; i >= 0; i--)
        {
            var sun = _suns[i];
            if (sun.FadeTicks > 0)
            {
                // Coin::UpdateFade: only the fade decrements (no motion).
                sun = sun with { FadeTicks = sun.FadeTicks - 1 };
                if (sun.FadeTicks <= 0) { _suns.RemoveAt(i); continue; }
                _suns[i] = sun;
                continue;
            }
            if (sun.Collected)
            {
                // Coin::UpdateCollected 594-714 for suns: both axes move abs(delta)/21 toward (15,0)
                // in mPos space = centre (45,30); credit when pre-move distance < 8.
                var dx = SunCollectTargetX - sun.X;
                var dy = SunCollectTargetY - sun.Y;
                var distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance < SunCoinRules.CollectArriveDistance)
                {
                    SunMoney += sun.Value;
                    if (SunMoney > 9990) SunMoney = 9990;
                    SunsCollected++;
                    _suns.RemoveAt(i);
                    continue;
                }
                _suns[i] = sun with
                {
                    X = sun.X + dx / SunCoinRules.CollectStepDivisor,
                    Y = sun.Y + dy / SunCoinRules.CollectStepDivisor,
                    CollectionDistance = distance,
                    HasCollectionDistance = true,
                };
                continue;
            }
            if (sun.Grounded)
            {
                sun = sun with { Age = sun.Age + 1 };
                if (sun.FromPlant) sun = sun with { Scale = SunCoinRules.GrowProducedScale(sun.Scale, sun.Value) };
                if (sun.Age >= SunDisappearTicks) sun = sun with { FadeTicks = SunFadeTicks };
                _suns[i] = sun;
                continue;
            }
            // COIN_MOTION_FROM_PLANT falling branch (Coin::UpdateFall 482-505, 579-590).
            if (sun.Y + sun.VelocityY < sun.TargetY)
            {
                var nextY = sun.Y + sun.VelocityY;
                var nextVy = sun.VelocityY + SunCoinRules.PlantGravity;
                var nextX = sun.X + sun.VelocityX;
                var nextVx = sun.VelocityX;
                if (nextX > 770f)
                {
                    nextX = 770f;
                    nextVx = -0.4f - RandFloat(0.4f);
                }
                else if (nextX < 30f)
                {
                    nextX = 30f;
                    nextVx = 0.4f + RandFloat(0.4f);
                }
                sun = sun with { X = nextX, Y = nextY, VelocityX = nextVx, VelocityY = nextVy };
            }
            else
            {
                // Landing tick: snap and mDisappearCounter++ (starts at 1).
                sun = sun with
                {
                    X = RoundToInt(sun.X),
                    Y = RoundToInt(sun.TargetY),
                    Grounded = true,
                    Age = 1,
                };
                if (sun.Age >= SunDisappearTicks) sun = sun with { FadeTicks = SunFadeTicks };
            }
            if (sun.FromPlant) sun = sun with { Scale = SunCoinRules.GrowProducedScale(sun.Scale, sun.Value) };
            _suns[i] = sun;
        }
    }

    /// <summary>AddCoin + CoinInitialize for FanOutCoins sub-coins (COIN_MOTION_FROM_PRESENT).</summary>
    private CoinToken AddFanoutCoin(float x, float y, CoinKind kind)
    {
        var posX = x;
        var posY = y;
        var value = 0;
        var animPhase = 0f;
        var animRate = 30f;
        if (kind == CoinKind.Gold)
        {
            // Coin.cpp 76-89: mPosX -= 10, mPosY -= 8; mAnimTime RandFloat(.99);
            // mAnimRate *= RandRangeFloat(.6,1.0) on the 30 fps reanim.
            posX -= 10f; posY -= 8f; value = CoinRules.GoldValue;
            animPhase = RandFloat(0.99f);
            animRate = 30f * RandRangeFloat(0.6f, 1.0f);
        }
        else if (kind == CoinKind.Diamond)
        {
            // Coin.cpp 90-103: mPosX -= 15, mPosY -= 15; phase RandFloat(.99); rate 50..80.
            posX -= 15f; posY -= 15f; value = CoinRules.DiamondValue;
            animPhase = RandFloat(0.99f);
            animRate = RandRangeFloat(50f, 80f);
        }
        var token = new CoinToken(_nextCoinId++, kind, value, posX, posY, 0f, 0f, 0f, 0, 0,
            HitGround: false, Collected: false, FromPresent: true, Scale: 1f, FadeTicks: 0,
            DisappearTicks: 0, HasBouncyArrow: false, AnimPhase: animPhase, AnimRateFps: animRate,
            DrawOrder: NextDrawOrder());
        // COIN_MOTION_FROM_PRESENT switch 355-360: zero velocities, ground 600, ABOVE_UI order.
        _coins.Add(token);
        return token;
    }

    /// <summary>Coin::FanOutCoins 998-1011.</summary>
    private void FanOutCoins(CoinKind kind, int count, float originX, float originY)
    {
        for (var i = 0; i < count; i++)
        {
            var angle = MathF.PI / 2f + MathF.PI * (i + 1) / (count + 1);
            var added = AddFanoutCoin(originX + 20f, originY, kind);
            var index = _coins.Count - 1;
            _coins[index] = added with
            {
                VelocityX = 5f * MathF.Sin(angle),
                VelocityY = 5f * MathF.Cos(angle),
            };
        }
    }

    private void StepCoins()
    {
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var coin = _coins[i];
            if (coin.FadeTicks > 0)
            {
                coin = coin with { FadeTicks = coin.FadeTicks - 1 };
                if (coin.FadeTicks <= 0) { _coins.RemoveAt(i); continue; }
                _coins[i] = coin;
                continue;
            }
            coin = coin with { Age = coin.Age + 1 };
            if (coin.Collected)
            {
                // Coin::UpdateCollected for money 602-615, 656-714: destination (39,558), arrive < 12.
                var dx = CoinCollectTargetX - coin.X;
                var dy = CoinCollectTargetY - coin.Y;
                var distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance < CoinRules.MoneyCollectArriveDistance)
                {
                    CoinsScored++;
                    CoinScoredValues.Add(coin.Value);
                    _coins.RemoveAt(i);
                    continue;
                }
                _coins[i] = coin with
                {
                    X = coin.X + dx / CoinRules.CollectStepDivisor,
                    Y = coin.Y + dy / CoinRules.CollectStepDivisor,
                    CollectionDistance = distance,
                    HasCollectionDistance = true,
                    Scale = Math.Clamp(distance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f),
                };
                continue;
            }
            if (coin.FromPresent)
            {
                // Coin::UpdateFall 471-480: move, friction .95/tick, auto Collect at age >= 80.
                coin = coin with
                {
                    X = coin.X + coin.VelocityX,
                    Y = coin.Y + coin.VelocityY,
                    VelocityX = coin.VelocityX * CoinRules.PresentFriction,
                    VelocityY = coin.VelocityY * CoinRules.PresentFriction,
                };
                if (coin.Age >= PresentAutoCollectAge) coin = coin with { Collected = true };
                _coins[i] = coin;
                continue;
            }
            _coins[i] = coin;
        }
    }

    private void StepAwardCoin()
    {
        var award = AwardCoin;
        if (award == null) return;
        award.Counter++;
        // Coin::UpdateCollected IsLevelAward branch 648-653: counter++ (already done),
        // scale = AnimateCurve(0,400 -> 1.01..2.0 EASE_IN_OUT), pos = AnimateCurve(0,350 -> start..centre EASE_OUT).
        award.Scale = CurveEaseInOut(0f, 400f, award.Counter, 1.01f, 2.0f);
        var destX = 400f - award.Width / 2f;
        var destY = 200f - award.Height / 2f;
        award.PosX = CurveEaseOut(0f, 350f, award.Counter, award.StartX, destX);
        award.PosY = CurveEaseOut(0f, 350f, award.Counter, award.StartY, destY);
    }

    // ---------------------------------------------------------------- input helpers

    /// <summary>Board::CanTakeSunMoney 8704-8707 includes suns already flying to the bank.</summary>
    public bool CanTakeSunMoney(int amount) => amount <= SunMoney + SunsInFlightValue;

    public bool TakeSunMoney(int amount)
    {
        if (CanTakeSunMoney(amount))
        {
            SunMoney -= amount;
            return true;
        }
        _sounds.Add("buzzer");
        OutOfMoneyCounter = OutOfMoneyDuration;
        return false;
    }

    /// <summary>Coin::MouseHitTest 1411-1458 + Board::MouseHitTest coin selection (topmost).</summary>
    public bool TryCollectCoinAt(float x, float y)
    {
        if (Won || Lost || FadeCounter >= 0) return false;
        var bestSun = -1;
        var bestCoin = -1;
        long bestRenderOrder = -1;
        long bestDrawOrder = -1;
        for (var i = 0; i < _suns.Count; i++)
        {
            var sun = _suns[i];
            if (sun.Collected || sun.FadeTicks > 0) continue;
            // COIN_SUN hit rect: mPos +- extra 15; mPos = centre - (30,30) -> +-45 around centre.
            if (x < sun.X - 45f || x >= sun.X + 45f || y < sun.Y - 45f || y >= sun.Y + 45f) continue;
            if (600001L > bestRenderOrder || (600001L == bestRenderOrder && sun.DrawOrder >= bestDrawOrder))
            {
                bestRenderOrder = 600001L; bestDrawOrder = sun.DrawOrder; bestSun = i; bestCoin = -1;
            }
        }
        for (var i = 0; i < _coins.Count; i++)
        {
            var coin = _coins[i];
            if (coin.Collected || coin.FadeTicks > 0) continue;
            if (x < coin.X || x >= coin.X + 60f || y < coin.Y || y >= coin.Y + 60f) continue;
            var renderOrder = coin.FromPresent ? 800001L : 600001L;
            if (renderOrder > bestRenderOrder || (renderOrder == bestRenderOrder && coin.DrawOrder >= bestDrawOrder))
            {
                bestRenderOrder = renderOrder; bestDrawOrder = coin.DrawOrder; bestCoin = i; bestSun = -1;
            }
        }
        if (bestSun >= 0)
        {
            _suns[bestSun] = _suns[bestSun] with { Collected = true, FadeTicks = 0 };
            _sounds.Add("sun_collect");
            LogResumeAction("zqcollectsun", x: x, y: y);
            return true;
        }
        if (bestCoin >= 0)
        {
            var coin = _coins[bestCoin];
            _sounds.Add(coin.Kind == CoinKind.Diamond ? "diamond" : "coin_collect");
            _coins[bestCoin] = coin with { Collected = true, FadeTicks = 0 };
            LogResumeAction("zqcollectcoin", x: x, y: y);
            return true;
        }
        return false;
    }

    /// <summary>Challenge::ZombiquariumMouseDown 3707-3725. Tank rect is inclusive per source.</summary>
    public bool TryFeedAt(float x, float y)
    {
        if (Won || Lost || FadeCounter >= 0) return false;
        if (x < 80f || x > 720f || y < 90f || y > 430f) return false;
        var brains = 0;
        foreach (var brain in _brains) if (!brain.Removed) brains++;
        if (brains >= MaxBrains) return false;
        if (!TakeSunMoney(BrainCost)) return false;
        ClearAdvice(AdviceTypeCompatFeed);
        AddBrain(x - 15f, y - 15f);
        _sounds.Add("tap"); // SOUND_TAP at the brain drop
        LogResumeAction("zqfeed", x: x, y: y);
        return true;
    }

    private const ZombiquariumAdviceType AdviceTypeCompatFeed = ZombiquariumAdviceType.Feed;

    private void AddBrain(float x, float y)
    {
        _brains.Add(new ZombiquariumBrain { Id = _nextBrainId++, PosX = x, PosY = y, Counter = 0 });
        BrainsDropped++;
    }

    /// <summary>SeedPacket::MouseDown + Challenge::ZombiquariumPacketClicked 3660-3689.</summary>
    public bool TryClickPacket(int index)
    {
        if (Won || Lost || FadeCounter >= 0) return false;
        if (index != 0 && index != 1) return false;
        var cost = index == 0 ? SnorkelCost : TrophyCost;
        if (!CanTakeSunMoney(cost))
        {
            _sounds.Add("buzzer");
            OutOfMoneyCounter = OutOfMoneyDuration;
            return false;
        }
        if (index == 0)
        {
            if (LiveZombieCount > MaxZombiesOnScreen) return false;
            if (TutorialState == ZombiquariumTutorialState.BuySnorkel)
            {
                ClearAdvice(ZombiquariumAdviceType.BuySnorkel);
                TutorialArrowPacket = -1;
                TutorialState = ZombiquariumTutorialState.BoughtSnorkel;
            }
            var z = SpawnSnorkel();
            // FOLEY_ZOMBIESPLASH picks plant_water vs zombie_entering_water with a shared board
            // RNG draw. v1.1.4 V114-save: consume it here, at the click itself, so silent resume
            // replay reproduces the same RNG stream position (scene HandleSound no longer draws).
            _sounds.Add(Rng.NextBelow(2) == 0 ? "splash_plant_water" : "splash_enter_water");
            PlantingParticleX = z.PosX + 60f;
            PlantingParticleY = z.PosY + 20f;
            PlantingParticleSerial++;
        }
        else
        {
            SpawnLevelAward();
            ClearAdvice(ZombiquariumAdviceType.None);
        }
        // TakeSunMoney after the action exactly as Challenge::ZombiquariumPacketClicked 3687.
        TakeSunMoney(cost);
        LogResumeAction("zqpacket", a: index);
        return true;
    }

    private void LogResumeAction(string kind, int a = 0, float x = 0f, float y = 0f)
    {
        if (!ResumeRecording) return;
        _resumeActions.Add(new LevelResumeAction
        {
            AtTick = Tick,
            Kind = kind,
            A = a,
            X = x,
            Y = y,
            Items = new List<string>(),
        });
    }

    /// <summary>v1.1.4 V114-save: deterministic FNV-1a 64-bit digest of the complete simulation
    /// state (all entity lists + counters). Stored in the resume snapshot and recomputed after
    /// silent replay; any RNG/action drift rejects the save instead of resuming a diverged board.</summary>
    public string ComputeStateDigest()
    {
        ulong h = 14695981039346656037UL;
        void Mix(ulong v) { unchecked { h ^= v; h *= 1099511628211UL; } }
        void I(int v) => Mix((uint)v);
        void L(long v) => Mix((ulong)v);
        void B(bool v) => Mix(v ? 1UL : 0UL);
        void F(float v) => Mix((uint)BitConverter.SingleToInt32Bits(v));
        void S(string? v)
        {
            if (v == null) { I(-1); return; }
            I(v.Length);
            foreach (var c in v) I(c);
        }
        I(Tick); I(SunMoney); I(OutOfMoneyCounter); I(ProgressMeterWidth);
        I((int)TutorialState); I(TutorialArrowPacket); S(AdviceKey); I(AdviceTicksRemaining);
        I((int)CurrentAdviceType); B(LevelAwardSpawned); I(FadeCounter); B(Won); B(Lost);
        B(AutoCollectSuns); I(BiteAnimTicks); I(DeathAnimTicks); B(ChallengePreviouslyBeaten);
        I(TotalTrophiesBefore); I(SunValue); I(ZombiesSpawned); I(BrainsDropped);
        I(SunsSpawned); I(SunsAutoCollected); I(SunsCollected); I(CoinsScored);
        I(AwardSerial); I(PlantingParticleSerial); F(PlantingParticleX); F(PlantingParticleY);
        I((int)AwardKind); I(_nextZombieId); I(_nextBrainId); I(_nextSunId); I(_nextCoinId);
        I(_nextDrawOrder); I(_nextAwardId);
        foreach (var help in _helpDisplayed) B(help);
        I(_zombies.Count);
        foreach (var z in _zombies)
        {
            I(z.Id); F(z.PosX); F(z.PosY); F(z.VelX); F(z.VelZ); I(z.BodyHealth);
            I(z.BodyMaxHealth); I((int)z.Phase); I(z.PhaseCounter); I(z.SummonCounter);
            I(z.Age); I(z.BiteTicks); I(z.DeathTicks); I(z.FadeCounter); F(z.AnimRateFps);
            I((int)z.Anim); I(z.AnimSerial); B(z.Removed);
        }
        I(_brains.Count);
        foreach (var b in _brains) { I(b.Id); F(b.PosX); F(b.PosY); I(b.Counter); B(b.Removed); }
        I(_suns.Count);
        foreach (var s in _suns)
        {
            I(s.Id); F(s.X); F(s.Y); F(s.TargetY); F(s.VelocityY); I(s.Value); I(s.Age);
            B(s.Falling); B(s.Collected); F(s.VelocityX); F(s.Scale); B(s.FromPlant);
            B(s.Grounded); I(s.FadeTicks); B(s.FromCoinMotion); L(s.DrawOrder);
            F(s.CollectionDistance); B(s.HasCollectionDistance);
        }
        I(_coins.Count);
        foreach (var c in _coins)
        {
            I(c.Id); I((int)c.Kind); I(c.Value); F(c.X); F(c.Y); F(c.VelocityX); F(c.VelocityY);
            F(c.GroundY); I(c.Age); I(c.DisappearCounter); B(c.HitGround); B(c.Collected);
            B(c.FromPresent); F(c.Scale); I(c.FadeTicks); I(c.DisappearTicks); B(c.HasBouncyArrow);
            F(c.AnimPhase); F(c.AnimRateFps); L(c.DrawOrder); F(c.CollectionDistance);
            B(c.HasCollectionDistance); B(c.ZenRewardApplied);
        }
        if (AwardCoin is { } award)
        {
            B(true); I((int)award.Kind); F(award.PosX); F(award.PosY); F(award.StartX);
            F(award.StartY); F(award.Scale); I(award.Counter); I(award.Width); I(award.Height);
            I(award.Id); L(award.DrawOrder);
        }
        else B(false);
        return h.ToString("x16");
    }

    /// <summary>Challenge::SpawnLevelAward 2252-2284 for the Zombiquarium trophy packet.</summary>
    private void SpawnLevelAward()
    {
        if (HasLevelAwardDropped) return;
        // Challenge::SpawnLevelAward 2259-2261 + CN_V2 0x424B13..0x424B42: non-adventure replay
        // (HasBeatenChallenge) -> money bag; otherwise TrophiesNeedForGoldSunflower()==1
        // (exactly 47 trophies before this clear) -> gold sunflower; else trophy.
        AwardKind = ChallengePreviouslyBeaten ? ZombiquariumAwardKind.MoneyBag
            : TotalTrophiesBefore == 47 ? ZombiquariumAwardKind.GoldSunflower
            : ZombiquariumAwardKind.Trophy;
        var gridX = AwardGridX * BoardGeometry.ColumnWidth + BoardGeometry.LawnXMin;
        var gridY = AwardGridY * BoardGeometry.RowHeightNormal + BoardGeometry.LawnYMin;
        var posX = gridX + 40f;
        var posY = gridY + 40f;
        LevelAwardSpawned = true;
        _sounds.Add("spawn_sun"); // FOLEY_SPAWN_SUN (throw.ogg)
        int width, height;
        if (AwardKind == ZombiquariumAwardKind.MoneyBag) { width = AwardWidthMoneyBag; height = AwardHeightMoneyBag; }
        else if (AwardKind == ZombiquariumAwardKind.GoldSunflower) { width = AwardWidthGoldFlower; height = AwardHeightGoldFlower; }
        else { width = AwardWidthTrophy; height = AwardHeightTrophy; }
        // Consume CoinInitialize COIN_MOTION_COIN rolls for RNG-stream parity (values unused since
        // SpawnLevelAward immediately calls Collect()).
        _ = -3f - RandFloat(2f);
        _ = -0.5f + RandFloat(1f);
        _ = posY + 45f + Rng.NextBelow(20);
        AwardCoin = new ZombiquariumAwardCoin
        {
            Kind = AwardKind, PosX = posX, PosY = posY, StartX = posX, StartY = posY,
            Width = width, Height = height, Scale = 1f, Counter = 0,
            Id = _nextAwardId++, DrawOrder = NextDrawOrder(),
        };
        AwardSerial++;
        // aCoin->Collect() (2269-2272) -> Coin::Collect IsLevelAward 1152-1218.
        if (AwardKind == ZombiquariumAwardKind.MoneyBag)
        {
            _sounds.Add("coin_collect"); // FOLEY_COIN
            FanOutCoins(CoinKind.Gold, 5, posX, posY);
        }
        else if (AwardKind == ZombiquariumAwardKind.GoldSunflower)
        {
            _sounds.Add("diamond"); // SOUND_DIAMOND
            FanOutCoins(CoinKind.Diamond, 5, posX, posY);
        }
        else
        {
            _sounds.Add("diamond"); // SOUND_DIAMOND
            FanOutCoins(CoinKind.Diamond, 1, posX, posY);
        }
        // mBoard->FadeOutLevel() inside Coin::Collect (1218).
        FadeOutLevel();
    }

    private void FadeOutLevel()
    {
        // Board::FadeOutLevel 1858-1965: stop music, play win/final fanfare, FadeOutCounter=600,
        // then every live coin TryAutoCollectAfterLevelAward (suns and non-present money only).
        _sounds.Add(TotalTrophiesBefore == 47 ? "final_fanfare" : "win");
        FadeCounter = FadeOutTicks;
        for (var i = 0; i < _suns.Count; i++)
        {
            var sun = _suns[i];
            if (sun.Collected || sun.FadeTicks > 0) continue;
            _sounds.Add("sun_collect");
            _suns[i] = sun with { Collected = true, FadeTicks = 0 };
        }
        for (var i = 0; i < _coins.Count; i++)
        {
            var coin = _coins[i];
            if (coin.FromPresent || coin.Collected || coin.FadeTicks > 0) continue;
            _sounds.Add(coin.Kind == CoinKind.Diamond ? "diamond" : "coin_collect");
            _coins[i] = coin with { Collected = true, FadeTicks = 0 };
        }
    }

    // ---------------------------------------------------------------- advice / tutorial / update

    public void DisplayAdvice(string key, ZombiquariumAdviceType type, ZombiquariumAdviceType helpType)
    {
        if (helpType != ZombiquariumAdviceType.None)
        {
            if (_helpDisplayed[(int)helpType]) return;
            _helpDisplayed[(int)helpType] = true;
        }
        AdviceKey = key;
        AdviceTicksRemaining = AdviceDuration;
        CurrentAdviceType = type;
    }

    public void ClearAdvice(ZombiquariumAdviceType type)
    {
        if (type != ZombiquariumAdviceType.None && type != CurrentAdviceType) return;
        AdviceKey = string.Empty;
        AdviceTicksRemaining = 0;
        CurrentAdviceType = ZombiquariumAdviceType.None;
    }

    /// <summary>Mask of help types already shown (ZombiquariumUpdate's mHelpDisplayed[COLLECT_SUN]).</summary>
    public bool HelpWasDisplayed(ZombiquariumAdviceType type) => _helpDisplayed[(int)type];

    private void ZombiquariumUpdate()
    {
        if (_zombies.Count == 0 && !HasLevelAwardDropped)
        {
            Lost = true;
            _sounds.Add("lose");
            return;
        }
        // MessageWidget::Update: plain HINT_* labels count down once per board tick.
        if (AdviceTicksRemaining > 0) AdviceTicksRemaining--;
        if (AdviceTicksRemaining == 0) CurrentAdviceType = ZombiquariumAdviceType.None;
        if (AdviceTicksRemaining <= 0 && !_helpDisplayed[(int)ZombiquariumAdviceType.CollectSun])
            DisplayAdvice("ADVICE_ZOMBIQUARIUM_COLLECT_SUN", ZombiquariumAdviceType.CollectSun, ZombiquariumAdviceType.CollectSun);
        var score = Math.Clamp(SunMoney, 0, WinningScore);
        ProgressMeterWidth = (int)RoundToInt(CurveLinear(0f, WinningScore, score, 0f, ProgressMeterCounter));
        if (score >= WinningScore - 100)
            DisplayAdvice("ADVICE_ALMOST_THERE", ZombiquariumAdviceType.AlmostThere, ZombiquariumAdviceType.AlmostThere);
        if (score >= 110 && TutorialState == ZombiquariumTutorialState.Off)
        {
            TutorialState = ZombiquariumTutorialState.BuySnorkel;
            TutorialArrowPacket = 0;
            DisplayAdvice("ADVICE_ZOMBIQUARIUM_BUY_SNORKEL", ZombiquariumAdviceType.BuySnorkel, ZombiquariumAdviceType.BuySnorkel);
        }
        else if (score < 100 && TutorialState == ZombiquariumTutorialState.BuySnorkel)
        {
            TutorialArrowPacket = -1;
            ClearAdvice(ZombiquariumAdviceType.BuySnorkel);
            TutorialState = ZombiquariumTutorialState.Off;
        }
        if (score >= WinningScore && TutorialState == ZombiquariumTutorialState.BoughtSnorkel)
        {
            TutorialState = ZombiquariumTutorialState.ClickTrophy;
            TutorialArrowPacket = 1;
            DisplayAdvice("ADVICE_ZOMBIQUARIUM_CLICK_TROPHY", ZombiquariumAdviceType.ClickTrophy, ZombiquariumAdviceType.ClickTrophy);
        }
        else if (score <= WinningScore && TutorialState == ZombiquariumTutorialState.ClickTrophy)
        {
            TutorialArrowPacket = -1;
            ClearAdvice(ZombiquariumAdviceType.ClickTrophy);
            TutorialState = ZombiquariumTutorialState.BoughtSnorkel;
        }
        foreach (var brain in _brains)
        {
            if (brain.Removed) continue;
            brain.Counter++;
            brain.PosY += 0.15f;
            if (brain.PosY >= 500f) brain.Removed = true;
        }
    }

    /// <summary>One 100 Hz step: Board::Update 5840-5937 for this mode.</summary>
    public void Step()
    {
        if (Won || Lost) return;
        Tick++;
        if (OutOfMoneyCounter > 0) OutOfMoneyCounter--;
        for (var i = 0; i < _zombies.Count; i++) StepZombie(_zombies[i]);
        _zombies.RemoveAll(z => z.Removed);
        _brains.RemoveAll(b => b.Removed);
        StepSuns();
        StepCoins();
        StepAwardCoin();
        ZombiquariumUpdate();
        if (Lost) return;
        if (FadeCounter > 0)
        {
            FadeCounter--;
            if (FadeCounter == 0) Won = true; // Board::UpdateLevelEndSequence 1782-1786
        }
    }

    /// <summary>Run n ticks (probe/tests).</summary>
    public void StepTicks(int count)
    {
        for (var i = 0; i < count; i++) Step();
    }
}
