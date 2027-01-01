using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r66 money coin entity in board coordinates. X/Y are the original Coin mPos top-left AFTER
/// CoinInitialize's type offset (-10,-8 for silver/gold, -15,-15 for diamond). GroundY,
/// velocities and the bank destination use that same coordinate space. Value is the internal
/// wallet value (silver 1, gold 5, diamond 100); the HUD multiplies by 10.
/// Age is mCoinAge (FROM_PRESENT auto-collects at 80). DisappearCounter is the separate grounded
/// mDisappearCounter used by GetDisappearTime. Collected == original mIsBeingCollected.
/// FadeTicks is mFadeCount (15..0 linear alpha fade; 0 = not fading). AnimPhase is the
/// CoinInitialize mAnimTime roll and AnimRateFps the rolled mAnimRate (fps units).
/// </summary>
public readonly record struct CoinToken(
    int Id,
    CoinKind Kind,
    int Value,
    float X,
    float Y,
    float VelocityX,
    float VelocityY,
    float GroundY,
    int Age,
    int DisappearCounter,
    bool HitGround,
    bool Collected,
    bool FromPresent,
    float Scale,
    int FadeTicks,
    int DisappearTicks,
    bool HasBouncyArrow,
    float AnimPhase,
    float AnimRateFps,
    // r72: shared creation-order key across money coins and suns. Original Board keeps both in
    // the single mCoins list and normal silver/gold/diamond/sun all initialize the same render
    // order, so a higher order (and, on the original >= tie, the later entry) is on top.
    long DrawOrder = 0,
    // R79 REVIEW15-MECH-01 / Coin.cpp 670-689: mCollectionDistance is the PRE-move aDelta
    // distance for this collected update tick; presentation scale/alpha reads it only when
    // HasCollectionDistance is true. Before the first collected update source keeps old mScale
    // and alpha .35 (GetColor with mCollectionDistance=0) — R81 zero-tick/AutoCollect first frame.
    float CollectionDistance = 0f,
    bool HasCollectionDistance = false,
    // v1.0.8 Zen gifts: the potted-plant spec is locked at CoinInitialize (AddCoin) time for
    // PresentPlant / AwardPresent; the reward is applied exactly once inside Collect()'s lift.
    ZenPottedPlant? PottedPlantSpec = null,
    bool ZenRewardApplied = false);

/// <summary>
/// r66 generic coin economy: Board::DropLootPiece at every original loot call site, money
/// coins (silver/gold/diamond) with original motion/pickup/flight/fade, wallet persistence,
/// HUD coin-bank fade counter and the whack-a-zombie sun burst. All RNG uses the one shared
/// board Mt19937 (_rng) so deterministic resume replay reproduces the exact stream.
/// No level id or actor id appears in production branches: zombieValue comes from zombies.json,
/// level switches from LevelDefinition.CoinDropEnabled/CoinDropRule, board modes from runtime
/// state (WhackAZombieActive / WallnutBowlingActive).
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly List<CoinToken> _coins = new();
    private int _nextCoinId = 1;
    // r72: one strictly increasing sequence for CoinToken.DrawOrder and SunToken.DrawOrder.
    // Money and suns live in two lists here, but original CoinInitialize gives every normal
    // coin/sun MakeRenderOrder(RENDER_LAYER_COIN_BANK, 0, 1) inside the one mCoins list.
    private long _nextCoinDrawOrder = 1;
    private long NextCoinDrawOrder() => _nextCoinDrawOrder++;
    private int _coinBankFadeTicks;
    private int _walletCoins;
    private long _coinsEarnedTotal;
    private int _packetUpgrades;
    // Board::mCoinsCollected / mLevelCoinsCollected / mDiamondsCollected (per battle).
    private int _coinsCollected;
    private int _levelCoinsCollected;
    private int _diamondsCollected;
    // Board::mPottedPlantsCollected / mChocolateCollected (Coin.cpp 1063 / 1127): per-battle
    // success counters; NOT persisted. v1.0.8 feeds every Zen gift (normal drop and award)
    // through the same real profile inventory instead of the removed r165 placeholder totals.
    private int _pottedPlantsCollected;
    private int _chocolateCollected;
    public int PottedPlantsCollected => _pottedPlantsCollected;
    public int ChocolateCollected => _chocolateCollected;
    /// <summary>Legacy r165 alias; same Board::mPottedPlantsCollected counter.</summary>
    public int VasebreakerPottedPlantsWon => _pottedPlantsCollected;
    /// <summary>Legacy r165 alias; same Board::mChocolateCollected counter.</summary>
    public int VasebreakerChocolatesWon => _chocolateCollected;
    private int _coinDropZenGiftCount;
    /// <summary>Number of successful Zen gift drops from DropLootPiece (COIN_PRESENT_PLANT / COIN_CHOCOLATE).</summary>
    public int CoinDropZenGiftCount => _coinDropZenGiftCount;
    /// <summary>v1.0.8 diagnostics: the C / C+D windows computed for the latest RequestLootPiece.</summary>
    public ZenGardenLootChances LastZenDropChances { get; private set; }
    // v1.0.8 Coin::Collect PARTICLE_PRESENT_PICKUP (Coin.cpp 1065/1128): 100 Hz pure states drawn
    // by LevelScene's ParticleStateLayer; constructor Update + one Step per battle tick.
    private readonly List<ParticleEffectState> _zenPickupParticles = new();
    public IReadOnlyList<ParticleEffectState> ZenPickupParticles => _zenPickupParticles;
    public int ZenPickupParticlesSpawned { get; private set; }
    public float ZenPickupLastParticleX { get; private set; }
    public float ZenPickupLastParticleY { get; private set; }
    // Diagnostics / probe counters (not part of wallet).
    private int _coinDropRollCount;
    private int _coinDropMoneyCount;
    private int _coinDropSunBurstCount;
    private bool _droppedFirstCoin;
    private int _lastCoinDropHit = -1;
    private CoinDropOutcome _lastCoinDropOutcome = CoinDropOutcome.None;
    // R167 unlock-present presentation state (IsPresentWithAdvice path only).
    private bool _unlockPresentFlagPersistedThisBattle;
    private bool _unlockModeAdviceShownThisBattle;

    /// <summary>Persisted wallet mirrored in memory for HUD and deterministic flow.</summary>
    public int WalletCoins => _walletCoins;
    public long CoinsEarnedTotal => _coinsEarnedTotal;
    public int PacketUpgrades => _packetUpgrades;
    /// <summary>All live money coins in creation order (includes collected flight and fading).</summary>
    public IReadOnlyList<CoinToken> Coins => _coins;
    /// <summary>Board::mCoinBankFadeCount (1000 on each Collect of a money coin, decremented per tick).</summary>
    public int CoinBankFadeTicks => _coinBankFadeTicks;
    /// <summary>Board::mCoinsCollected: internal value of money coins already scored this battle.</summary>
    public int CoinsCollected => _coinsCollected;
    /// <summary>Board::mLevelCoinsCollected: count of silver+gold coins scored this battle.</summary>
    public int LevelCoinsCollected => _levelCoinsCollected;
    public int DiamondsCollected => _diamondsCollected;
    /// <summary>Number of performed DropLootPiece Rand(30000) rolls (incl. no-drop outcomes).</summary>
    public int CoinDropRollCount => _coinDropRollCount;
    /// <summary>Number of successful money drops from DropLootPiece (does not count whack sun bursts).</summary>
    public int CoinDropMoneyCount => _coinDropMoneyCount;
    /// <summary>Number of whack-a-zombie DropLootPiece sun bursts (3 x COIN_SUN each).</summary>
    public int CoinDropSunBurstCount => _coinDropSunBurstCount;
    /// <summary>Board::mDroppedFirstCoin: the first coin was successfully generated on this board.</summary>
    public bool DroppedFirstCoin => _droppedFirstCoin;
    public int LastCoinDropHit => _lastCoinDropHit;
    public CoinDropOutcome LastCoinDropOutcome => _lastCoinDropOutcome;
    /// <summary>Original money flight destination in board coordinates (39,558).</summary>
    // r104: settable so the widescreen HUD can move the coin bank to the screen's left edge
    // (LevelScene.SyncHudCollectTargets). Default = the original (39,558) target.
    public Vector2 CoinCollectTarget { get; set; } = new(CoinRules.CoinBankTargetX, CoinRules.CoinBankTargetY);

    /// <summary>Original GetDialog(DIALOG_STORE) condition for Coin::UpdateCollected 607-611.
    /// LevelScene sets it from IsAwardStoreOpen/IsChooserStoreOpen each frame (the runtime is
    /// frozen while those modal overlays are up, but the destination still matches 1051).</summary>
    public bool StoreDialogOpen { get; set; }

    /// <summary>
    /// Coin::UpdateCollected 602-615 money destination:
    ///   store dialog               -> (662,546)
    ///   Dave on-screen (or Zen)    -> X=442, Y unchanged (558)
    ///   otherwise                  -> CoinCollectTarget (39,558 original content coords)
    /// 16:9 keeps these original 4:3 content coordinates; the HUD-offset is a presentation-only
    /// parent offset applied in LevelScene.SyncCoinViews (LevelScene.Widescreen.cs r75).
    /// </summary>
    public Vector2 CoinCollectTargetFor(CoinKind kind)
    {
        if (CoinRules.IsMoney(kind))
        {
            if (StoreDialogOpen) return new Vector2(662f, 546f);
            if (DaveVisible) return new Vector2(442f, CoinCollectTarget.Y);
        }
        return CoinCollectTarget;
    }

    private void InitializeCoinRuntime(int walletCoins, int purchases, long coinsEarnedTotal)
    {
        _walletCoins = CoinRules.ClampWallet(walletCoins);
        _coinsEarnedTotal = Math.Max(0L, coinsEarnedTotal);
        if (_coinsEarnedTotal < _walletCoins)
            _coinsEarnedTotal = _walletCoins;
        _packetUpgrades = Math.Max(0, purchases);
    }

    /// <summary>
    /// r70: LevelScene.HandleDaveUpgradeAnswered has just persisted Dave's YES/NO to the real
    /// profile (the single write). Mirror that saved snapshot into this live runtime without
    /// writing again: WalletCoins (coin-HUD source), PacketUpgrades (drop tier) and the same-run
    /// SeedChooserDecision (Purchases/EffectiveCapacity/Required or auto cards when the upgraded
    /// capacity now covers every candidate). Dave local counters were already advanced by
    /// AnswerDaveUpgrade; timeline/freeze, resume actions and the shared board RNG are untouched.
    /// </summary>
    public void SyncPersistedProfileAfterDaveAnswer(int walletCoins, int packetUpgrades, long coinsEarnedTotal, int declines)
    {
        _walletCoins = CoinRules.ClampWallet(walletCoins);
        _packetUpgrades = Math.Clamp(packetUpgrades, 0, SeedChooserPolicy.MaxPurchasedSlots);
        _coinsEarnedTotal = Math.Max(Math.Max(0L, coinsEarnedTotal), _walletCoins);
        if (!UsesSeedChooser || _chooserProfileSnapshot == null || Phase != LevelPhase.Intro || _chooserConfirmed)
            return;
        // A real Dave answer happens before the cutscene reaches the chooser checkpoint; refresh
        // with the same policy/gate a fresh boot from the updated profile would evaluate.
        // R97: Dave-answer refresh uses the same effective-profile gate (a finished W5 profile
        // stays first-run fallback and cannot regain replay/pool49 via this live rebuild).
        _chooserProfileSnapshot = BuildEffectiveChooserProfile(new SeedChooserProfile
        {
            Unlocks = _chooserProfileSnapshot.Unlocks,
            AdventureFinished = _chooserProfileSnapshot.AdventureFinished,
            Purchases = _packetUpgrades,
            Level = _chooserProfileSnapshot.Level,
            Coins = _walletCoins,
            DidntPurchasePacketUpgrade = Math.Max(0, declines),
        })!;
        _chooserDecision = SeedChooserPolicy.Evaluate(Data, Definition, _chooserProfileSnapshot, _chooserPolicyOverride);
        _autoCardSeedIds = _chooserDecision is { ShowChooser: false }
            ? _chooserDecision.AutoSeeds
            : Array.Empty<string>();
        GD.Print($"LEVEL chooser decision refreshed purchases={_chooserDecision.Purchases} " +
                 $"cap={_chooserDecision.EffectiveCapacity} show={_chooserDecision.ShowChooser} " +
                 $"required={_chooserDecision.Required} auto=[{string.Join(",", _autoCardSeedIds)}] " +
                 $"wallet={_walletCoins} packetUpgrades={_packetUpgrades}");
    }

    /// <summary>Board battle-init reset: per-battle coins/counters, never the persistent wallet.</summary>
    private void ResetCoinsForBattle()
    {
        _coins.Clear();
        _nextCoinId = 1;
        _nextCoinDrawOrder = 1;
        _coinBankFadeTicks = 0;
        _coinsCollected = 0;
        _levelCoinsCollected = 0;
        _diamondsCollected = 0;
        _pottedPlantsCollected = 0;
        _chocolateCollected = 0;
        _coinDropZenGiftCount = 0;
        _coinDropRollCount = 0;
        _coinDropMoneyCount = 0;
        _coinDropSunBurstCount = 0;
        _droppedFirstCoin = false;
        _lastCoinDropHit = -1;
        _lastCoinDropOutcome = CoinDropOutcome.None;
        _unlockPresentFlagPersistedThisBattle = false;
        _unlockModeAdviceShownThisBattle = false;
        // _walletCoins / _coinsEarnedTotal / _packetUpgrades intentionally survive restart.
    }

    /// <summary>Count of unused mowers (original aMoney = 5 * mLawnMowers.mSize in DropLootPiece).</summary>
    private int CountUnusedMowersForCoinRule()
    {
        var count = 0;
        foreach (var mower in _mowers.Values)
            if (mower.Phase is not (MowerPhase.Running or MowerPhase.Finished or MowerPhase.Squished))
                count++;
        return count;
    }

    /// <summary>Board::CountCoinsBeingCollected: internal value of money already flying to the bank.</summary>
    private int CountCoinsBeingCollected()
    {
        var sum = 0;
        foreach (var coin in _coins)
            if (coin.Collected)
                sum += coin.Value;
        return sum;
    }

    // r67-almanac: original Zombie::DropLoot calls AlmanacPlayerDefeatedZombie(type) first
    // (before its mDroppedLoot/CanDropLoot filters). ActorSceneBridge calls this at the same
    // death sites that issue ZombieLootRequested, so the scene can persist SeenZombies.
    private readonly Queue<string> _almanacDefeatedZombies = new();

    public void NoteZombieDefeatedForAlmanac(ActorInstance actor)
    {
        if (actor is null || !actor.IsZombie || actor.IsPreview)
            return;
        var legacyId = actor.Definition.LegacyId;
        if (!string.IsNullOrWhiteSpace(legacyId))
            _almanacDefeatedZombies.Enqueue(legacyId);
    }

    public bool TryDequeueAlmanacDefeatedZombie(out string zombieId)
    {
        if (_almanacDefeatedZombies.Count > 0)
        {
            zombieId = _almanacDefeatedZombies.Dequeue();
            return true;
        }
        zombieId = string.Empty;
        return false;
    }

    /// <summary>
    /// IActorHost.ZombieLootRequested entry (through ActorSceneBridge): the single Zombie::DropLoot
    /// request for this actor life. Consumes the shared board RNG in original order and spawns
    /// the physical outcome. The caller has already marked actor.DroppedLoot sticky.
    /// </summary>
    public void RequestZombieLoot(ActorInstance actor, ZombieLootReason reason)
    {
        if (actor is null || !actor.IsZombie || actor.IsPreview)
            return;
        // Zombie::DropLoot 7289-7293: AlmanacPlayerDefeatedZombie (bridge, before this hook) then,
        // for ZOMBIE_YETI, mBoard->mKilledYeti = true. It happens before the mDroppedLoot /
        // HasLevelAwardDropped / CanDropLoot filters, so record it before the phase gates too.
        if (actor.Definition.Yeti is not null)
            _killedYeti = true;
        if (Phase != LevelPhase.Battle || _levelAwardActive || _houseEntryActive)
            return;
        // r141 ScaryPotter: Zombie::DropLoot first calls TrySpawnLevelAward (7158-7192 -> DropLoot
        // 7295). When all pots are gone and this was the last enemy, the final seed award or
        // the non-final 500-tick fade replaces the regular money roll.
        if (ScaryPotterActive && TryFinishScaryPotterIfComplete())
            return;
        if (!CanDropLoot)
            return;
        // Original DropLoot calls TrySpawnLevelAward BEFORE the regular roll. This runtime
        // spawns the award in UpdateWaves after the final enemy dies; suppress the final
        // zombie's regular loot when that reward is pending so its RNG stays with the award.
        if (IsLastZombieAwardPending())
            return;
        // Original Zombie::DropLoot 7301-7304: LittleTrouble burns one shared Rand(4) before
        // the regular loot piece and skips it unless the roll is 0 (1/4 of zombies may drop).
        // The draw is consumed even for zombie types whose data drop factor would be 0.
        if (LittleTroubleActive && Plan.LittleTrouble is { LootSkipDenominator: > 0 } lt &&
            _rng.NextBelow(lt.LootSkipDenominator) != 0)
            return;
        // Zombie::DropLoot 7306-7317 (CN_V2 0x530228 Zombiquarium, 0x530237 IsIZombieLevel):
        // both modes return without any loot/DropLootPiece call. Zombiquarium is a separate
        // ZombiquariumScene in this port and never enters LevelRuntime zombie deaths; I,Zombie
        // runs here, so it must return before the Yeti / DropLootPiece path.
        if (IZombieActive)
            return;
        // Zombie::DropLoot 7310-7320: the Yeti pays four COIN_DIAMOND coins with
        // PlayFoley(SPAWN_SUN) instead of DropLootPiece: no Rand(30000) drop roll. The int
        // centers use GetZombieRect() (integer mX + the IsWalkingBackwards-mirrored body,
        // width 42, height 115 -> centerX=left+21, centerY=mY+28).
        if (actor.Definition.Yeti is not null)
        {
            DropYetiDiamonds(actor);
            return;
        }
        var zombieDef = FindZombieDef(actor.Definition.LegacyIndex);
        if (zombieDef is null)
            return;
        var dropFactor = zombieDef.Value;
        if (dropFactor <= 0)
            return;
        var body = ZombieBodySpan.From(actor);
        var centerX = actor.X + body.Left + body.Width / 2f;
        // r119: Zombie::DropLoot gets GetZombieRect().mY = mPosY + mBodyY (=-mAltitude) before
        // taking the body quarter-height point; the old +40 surrogate was the rowTop-40 actor origin.
        var centerY = actor.Y - actor.Altitude + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight / 4f;
        RequestLootPiece(centerX, centerY, dropFactor, reason);
    }

    /// <summary>
    /// Zombie::DropLoot 7310-7320 Yeti branch: PlayFoley(FOLEY_SPAWN_SUN) then four
    /// AddCoin(..., COIN_DIAMOND, COIN_MOTION_COIN) at aCenterX-20/-30/-40/-50, aCenterY. No
    /// DropLootPiece / Rand(30000) roll. Centers are source ints: GetZombieRect() is
    /// (int)mPosX + mirrored bodyLeft, width 42, height 115 (115/4 truncates to 28).
    /// </summary>
    private void DropYetiDiamonds(ActorInstance actor)
    {
        var body = ZombieBodySpan.From(actor); // mirrored to 42..84 when PHASE_YETI_RUNNING
        var centerX = (int)actor.X + (int)body.Left + (int)body.Width / 2;
        var centerY = (int)actor.Y - (int)actor.Altitude + (int)(ExplosionGeometry.ZombieBodyHeight / 4f);
        Audio.PlayCue("spawn_sun");
        AddCoin(CoinKind.Diamond, centerX - 20, centerY, CoinSpawnMotion.Coin);
        AddCoin(CoinKind.Diamond, centerX - 30, centerY, CoinSpawnMotion.Coin);
        AddCoin(CoinKind.Diamond, centerX - 40, centerY, CoinSpawnMotion.Coin);
        AddCoin(CoinKind.Diamond, centerX - 50, centerY, CoinSpawnMotion.Coin);
        GD.Print($"LEVEL yeti diamonds center=({centerX},{centerY}) offsets=-20,-30,-40,-50 count=4");
    }

    /// <summary>
    /// r87 IActorHost.RequestLootPiece -> Board::DropLootPiece(thePosX,thePosY,theDropFactor).
    /// posX/posY are the source point BEFORE DropLootPiece's money -40 shift (zombies pass
    /// their body center; graveConsume passes mX+offsetX,mY+offsetY). This is the single shared
    /// board-RNG/CoinRules/AddCoin path for every non-zombie and zombie loot call site. Mode,
    /// level coin gate, guarantee and whack windows come from existing runtime data/state, never
    /// from an actor or level id. Potted/chocolate outcomes stay disabled until those coin kinds
    /// have a physical board representation (existing zombie requests use the same 0,0 chances).
    /// </summary>
    public void RequestLootPiece(float posX, float posY, int dropFactor, ZombieLootReason reason)
    {
        if (Phase != LevelPhase.Battle || _levelAwardActive || _houseEntryActive)
            return;
        if (!CanDropLoot || dropFactor <= 0)
            return;
        // R166 Board::DropLootPiece 9118-9131: first-time Adventure, mLevel 22 (3-2) or 36 (4-6),
        // mCurrentWave > 5, flag not set and no unlock present on the board -> the unlock present
        // replaces the whole regular loot roll (returns BEFORE the shared Rand(30000) draw).
        if (TrySpawnModeUnlockPresent(posX, posY))
            return;
        var rule = Definition.CoinDropRule;
        // 1051 Board::DropLootPiece 9471: the forced 1000 hit applies only in a first-time
        // Adventure run (gameMode==0 && finishedAdventure<=0). After the adventure is cleared
        // a 2-1 replay uses the plain Rand(30000) hit.
        var guaranteeActive = IsFirstTimeAdventureMode &&
                              rule?.FirstCoinGuaranteeAfterWave is { } guaranteeWave &&
                              !_droppedFirstCoin && _waveIndex > guaranteeWave;
        var guaranteedHit = rule?.FirstCoinForcedHit ?? CoinRules.FirstCoinForcedHitDefault;
        var upgradeCost = CoinRules.GetPacketUpgradeCost(_packetUpgrades);

        // Original Board::DropLootPiece step 4: one shared Rand(30000). Guarantee and column
        // substitutions happen AFTER this draw (still consumed). The guarantee forced hit is
        // still data driven; no level id check exists here.
        var dropHit = _rng.NextBelow(CoinRules.DropRollRange);
        _coinDropRollCount++;
        if (guaranteeActive)
            dropHit = Math.Clamp(guaranteedHit, 0, CoinRules.DropRollRange - 1);
        // 1051 Board::DropLootPiece 9470-9478: after Rand(30000) and the first-coin guarantee,
        // COLUMN multiplies the hit by 5 before every threshold (coins/silver/gold/diamond/gift).
        if (ColumnLikeActive)
            dropHit *= CoinRules.ColumnDropMultiplier;
        _lastCoinDropHit = dropHit;

        // v1.0.28: Zen Garden runtime is removed, but Board::DropLootPiece uses the historical
        // C / C+D Zen bands as offsets for the ordinary gold/silver/diamond thresholds. Keep
        // reading the old gates ONLY to preserve those normal coin windows; the former Zen
        // outcomes below are suppressed to no-drop and never create a Zen coin or write profile.
        var zenDropped = CountDroppedPresentsForZen();
        var zenCanPotted = false;
        var zenCanChocolate = false;
        var zenAdventureFinished = false;
        try
        {
            var zenProfile = UserProfileStore.LoadOrCreate();
            zenAdventureFinished = zenProfile.AdventureFinished;
            zenCanPotted = ZenGardenLootRules.CanDropPottedPlantLoot(zenAdventureFinished, zenProfile.ZenGarden, zenDropped);
            zenCanChocolate = ZenGardenLootRules.CanDropChocolate(zenProfile.StorePurchases);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL zen loot profile read failed: {exception.Message}");
        }
        // 1051 Board::DropLootPiece 9497-9522 keys these windows on IsAdventureMode(); challenge
        // clones inherit type="adventure" from their base JSON but IsAdventureMode excludes
        // MiniGame / Survival / ScaryPotter, so only a real adventure level uses 24/72;
        // challenge modes keep C=12, D=36 (C+D=48). Survival Endless keeps its 3/9 (C+D=12) row.
        var zenAdventureReplay = IsAdventureMode && zenAdventureFinished;
        var zenWindows = ZenGardenLootRules.GetDropChances(
            zenAdventureReplay, SurvivalIsEndless, zenCanPotted, zenCanChocolate);
        LastZenDropChances = zenWindows;

        var request = new CoinDropRequest(
            DropFactor: dropFactor,
            DropHit: dropHit,
            PacketUpgrades: _packetUpgrades,
            SunMoney: _battleSun,
            WhackAZombie: WhackAZombieActive,
            // 1051 Board::DropLootPiece 9494: mTotalSpawnedWaves (+0x5580) is incremented only at
            // the end of Board::SpawnZombieWave; Whack-a-Zombie never calls it, so its value stays 0
            // for the whole mode. Unlike mCurrentWave it is NOT reset by continuous-challenge
            // recycles or survival stage reseeds, so it has its own never-reset counter.
            TotalSpawnedWaves: WhackAZombieActive ? 0 : _totalSpawnedWaves,
            PottedPlantChance: zenWindows.PresentChance,
            ChocolateChance: zenWindows.ChocolateChance,
            WallnutBowling: WallnutBowlingActive,
            // 1051 Board::DropLootPiece 9556-9562: the 2-1 slot-cost cap is also first-time
            // Adventure only (mLevel==11 inside the first-time adventure guard).
            ApplyUpgradeCostCap: IsFirstTimeAdventureMode && rule?.FirstCoinUpgradeCostCap == true,
            WalletCoins: _walletCoins,
            CoinsBeingCollected: CountCoinsBeingCollected(),
            UnusedMowers: CountUnusedMowersForCoinRule(),
            NextUpgradeCost: upgradeCost);
        var outcome = CoinRules.ResolveDropLootPiece(in request);
        _lastCoinDropOutcome = outcome;

        if (IsZenLootOutcomeSuppressed(outcome))
        {
            // v1.0.28: former Zen present/chocolate bands now drop nothing. Do not call AddCoin,
            // do not consume gift RNG draws, do not touch ZenGarden/StorePurchases. The normal
            // gold/silver/diamond branches for every higher hit remain byte-for-byte identical.
            GD.Print($"LEVEL coin loot ZEN GIFT SUPPRESSED outcome={outcome} hit={dropHit} v={dropFactor} " +
                     $"pos=({posX:F1},{posY:F1}) roll=#{_coinDropRollCount} canPotted={zenCanPotted} canChoc={zenCanChocolate}");
            return;
        }

        if (outcome == CoinDropOutcome.SunBurst)
        {
            // Whack-a-zombie window: AddCoin(posX-20/40/60, posY, COIN_SUN, COIN_MOTION_COIN).
            // Suns use the existing sun bank/flight; each CoinInitialize consumes three draws.
            Audio.PlayCue("spawn_sun");
            var burstValue = EffectiveSunValue(CoinRules.SunBurstValue);
            for (var i = 1; i <= CoinRules.SunBurstCount; i++)
                SpawnWhackSunCoinMotion(posX - 20f * i, posY);
            _coinDropSunBurstCount++;
            _whackLootDropCount++;
            GD.Print($"LEVEL coin loot SUNBURST hit={dropHit} v={dropFactor} sun={_battleSun} " +
                     $"pos=({posX:F1},{posY:F1}) x3 value={burstValue} roll=#{_coinDropRollCount}");
            return;
        }

        if (CoinRules.KindForOutcome(outcome) is not { } kind)
        {
            GD.Print($"LEVEL coin loot none hit={dropHit} outcome={outcome} v={dropFactor} " +
                     $"upgrades={_packetUpgrades} roll=#{_coinDropRollCount} reason={reason}");
            return;
        }

        var bouncyArrow = guaranteeActive && rule?.FirstCoinBouncyArrow == true;
        Audio.PlayCue("spawn_sun");
        var id = AddCoin(kind, (int)MathF.Round(posX - 40f), (int)MathF.Round(posY),
            CoinSpawnMotion.Coin, bouncyArrow);
        _droppedFirstCoin = true;
        var isMoney = CoinRules.IsMoney(kind);
        if (isMoney) _coinDropMoneyCount++;
        if (CoinRules.IsZenGift(kind)) _coinDropZenGiftCount++;
        GD.Print($"LEVEL coin loot {(isMoney ? "MONEY" : "ZEN GIFT")} kind={kind} value={CoinRules.GetCoinValue(kind)} hit={dropHit} " +
                 $"v={dropFactor} upgrades={_packetUpgrades} id={id} pos=({posX:F1},{posY:F1}) " +
                 $"bouncy={bouncyArrow} reason={reason} roll=#{_coinDropRollCount} zenC={zenWindows.PresentChance} " +
                 $"zenCplusD={zenWindows.ChocolateChance} canPotted={zenCanPotted} canChoc={zenCanChocolate} " +
                 $"adventureReplay={zenAdventureReplay} survivalEndless={SurvivalIsEndless}");
    }

    /// <summary>Board::CountCoinByType for the two plant presents (Collected tokens still count).</summary>
    private int CountDroppedPresentsForZen()
    {
        var count = 0;
        for (var i = 0; i < _coins.Count; i++)
            if (_coins[i].Kind is CoinKind.AwardPresent or CoinKind.PresentPlant)
                count++;
        return count;
    }

    /// <summary>Live CountCoinByType(COIN_AWARD_PRESENT)+CountCoinByType(COIN_PRESENT_PLANT) for
    /// StoreScreenOverlay's IsZenGardenFull(true) Marigold sold-out gate.</summary>
    public int CountDroppedPresentsForZenStore() => CountDroppedPresentsForZen();

    /// <summary>
    /// Coin::CoinInitialize 176-270 board background → ZenLootBackground. The five seed
    /// tables are keyed by the EXACT BackgroundType: BACKGROUND_5_ROOF only (Coin.cpp:251).
    /// 5-10 has TerrainKind.Roof but its board background is BACKGROUND_6_BOSS, which fails
    /// every else-if and falls through to mZenGarden->PickRandomSeedType() (Coin.cpp:265-269),
    /// i.e. the same 38-seed random pool as Other here. Ordinary 5-1..5-9 keep the roof table.
    /// </summary>
    private ZenLootBackground ZenLootBackgroundForBoard() =>
        IsBossLevelActive ? ZenLootBackground.Other : Plan.Terrain switch
    {
        TerrainKind.Day => ZenLootBackground.Day,
        TerrainKind.Night => ZenLootBackground.Night,
        TerrainKind.Pool => ZenLootBackground.Pool,
        TerrainKind.Fog => ZenLootBackground.Fog,
        TerrainKind.Roof => ZenLootBackground.Roof,
        _ => ZenLootBackground.Other,
    };

    /// <summary>IsSurvivalEndless || IsEndlessIZombie || IsEndlessScaryPotter for CoinInitialize's seed table.</summary>
    private bool ZenGiftEndlessSeedTable => SurvivalIsEndless || IsVasebreakerEndless;

    /// <summary>
    /// R166 COIN_PRESENT_MINIGAMES / COIN_PRESENT_PUZZLE_MODE drop (Board.cpp 9120-9131,
    /// Coin.cpp 1089-1116). First-time Adventure only; level index 22 (3-2) → minigames present,
    /// 36 (4-6) → puzzle present; _waveIndex > 5 (mCurrentWave); flag not already set; no same
    /// present currently on the board. Uses the existing Present.png / CoinSprite award-present
    /// path (CoinKind values 7/8 are IsAwardItem). No RNG is drawn here before AddCoin; the caller
    /// returns immediately on true so the normal Rand(30000) is skipped, as in the source.
    /// Collecting the present (ResolveVasebreakerAwardCoin cases) is what sets and persists the
    /// profile flag.
    /// </summary>
    private bool TrySpawnModeUnlockPresent(float posX, float posY)
    {
        // Board::DropLootPiece 9118-9131: IsFirstTimeAdventureMode() only, never a challenge clone
        // that inherited type="adventure" from its base JSON.
        if (_daveAdventureFinished || !IsAdventureMode)
            return false;
        if (_waveIndex <= ModeUnlockRules.MidwaveThreshold)
            return false;
        if (ModeUnlockRules.MidwavePresentKind(Definition.Index) is not { } presentKind)
            return false;
        var mode = ModeUnlockRules.KindForPresent(presentKind);
        var profile = UserProfileStore.LoadOrCreate();
        if (ModeUnlockRules.IsModeUnlocked(profile, mode))
            return false;
        if (HasPresentCoinOnBoard(presentKind))
            return false;
        // R167 Board.cpp 9122/9128: PlayFoley(FOLEY_ART_CHALLENGE) immediately before AddCoin.
        // CoinInitialize will then PlayLaunchSound → FOLEY_CHIME (Coin.cpp 1310-1321/405-413).
        Audio.PlayCue("art_challenge");
        // CN_V2 0x41CE1D / 0x41CE91: AddCoin(thePosX-40, thePosY, ...) for both presents.
        var id = AddCoin(presentKind, (int)MathF.Round(posX - 40f), (int)MathF.Round(posY), CoinSpawnMotion.Coin);
        GD.Print($"LEVEL MODE PRESENT spawn kind={presentKind} mode={mode} index={Definition.Index} " +
                 $"wave={_waveIndex} pos=({posX:F1},{posY:F1}) coinId={id} rand30000=NONE");
        return true;
    }

    private bool HasPresentCoinOnBoard(CoinKind kind)
    {
        for (var i = 0; i < _coins.Count; i++)
            if (_coins[i].Kind == kind)
                return true;
        return false;
    }

    /// <summary>Coin::Collect 1089-1116: collecting COIN_PRESENT_MINIGAMES/PUZZLE_MODE sets
    /// PlayerInfo.mHasUnlockedMinigames / mHasUnlockedPuzzleMode immediately (persisted).</summary>
    private void UnlockModeFromPresent(ModeUnlockKind mode)
    {
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            ModeUnlockRules.SetUnlocked(profile, mode);
            UserProfileStore.Save(profile);
            GD.Print($"LEVEL MODE UNLOCKED mode={mode} flagPersisted=true");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL MODE UNLOCKED save failed mode={mode}: {exception.Message}");
        }
    }

    private bool IsLastZombieAwardPending()
    {
        if (WhackAZombieActive)
            return false;
        // v1.0.28 Zombie::DropLoot 7222-7224 -> TrySpawnLevelAward 7072-7102: the last
        // zombie of EVERY survival stage (non-final repick and final trophy stage, normal/
        // hard/endless) sets mLevelAwardSpawned=true before DropLoot checks
        // HasLevelAwardDropped, so it never makes the regular DropLootPiece/Rand(30000)
        // roll. Survival definitions carry no Definition.Reward; the repick FadeOutLevel/
        // final award is decided by OnSurvivalAllEnemiesDefeated after this death.
        if (IsSurvivalMode && WaveCount > 0 && _waveIndex >= WaveCount && AliveEnemyZombieCount == 0)
            return true;
        if (Definition.Reward is not { HasDrop: true })
            return false;
        if (WaveCount <= 0 || _waveIndex < WaveCount)
            return false;
        return AliveEnemyZombieCount == 0;
    }

    /// <summary>Zombie table lookup by original type index (== ActorDefinition.LegacyIndex).
    /// The drop factor is zombies.json value (the original mZombieValue table), never an id branch.</summary>
    private ZombieDef? FindZombieDef(int legacyTypeIndex)
    {
        var zombies = Data.Zombies;
        for (var i = 0; i < zombies.Count; i++)
            if (zombies[i].TypeIndex == legacyTypeIndex)
                return zombies[i];
        return null;
    }

    /// <summary>
    /// Original Board::AddCoin -> Coin::CoinInitialize for a money coin. The ints are coin
    /// top-left coordinates BEFORE the type offset. RNG order (shared board generator):
    /// silver/gold: RandRangeFloat(0..0.99) phase, RandRangeFloat(0.6..1.0) rate factor;
    /// diamond: RandRangeFloat(0..0.99), RandRangeFloat(50..80) rate; then for COIN_MOTION_COIN:
    /// velY=-3-RandFloat(2), velX=-0.5+RandFloat(1), ground=clamp(posY+45+Rand(20),80,521).
    /// COIN_MOTION_FROM_PRESENT draws no motion RNG.
    /// </summary>
    /// <summary>v1.0.28 testable gate: the single coin factory refuses every Zen-only coin kind
    /// (PresentPlant/Chocolate/AwardPresent/AwardChocolate) while ZenGardenFeatureGate is false.</summary>
    internal static bool IsZenRewardCoinSuppressed(CoinKind kind) =>
        !ZenGardenFeatureGate.RuntimeEnabled && CoinRules.IsZenGiftCoin(kind);

    /// <summary>v1.0.28 testable gate: former Zen loot outcomes become no-drop while keeping the
    /// original C/D thresholds for every ordinary gold/silver/diamond hit.</summary>
    internal static bool IsZenLootOutcomeSuppressed(CoinDropOutcome outcome) =>
        !ZenGardenFeatureGate.RuntimeEnabled &&
        outcome is CoinDropOutcome.PresentPlant or CoinDropOutcome.Chocolate;

    private int AddCoin(CoinKind kind, int x, int y, CoinSpawnMotion motion, bool bouncyArrow = false)
    {
        // v1.0.28: all four Zen reward coin kinds (normal present/chocolate + Vasebreaker
        // award present/chocolate) are hard-disabled at the single coin factory. No board path
        // may create them; callers (RequestLootPiece / ScaryPotter) never ask for them anymore.
        if (IsZenRewardCoinSuppressed(kind))
        {
            GD.Print($"LEVEL coin ZEN GIFT SUPPRESSED kind={kind} x={x} y={y} tick={BattleTick}");
            return 0;
        }
        float posX = x;
        float posY = y;
        float animPhase;
        float animRateFps;
        var fpsName = kind switch
        {
            CoinKind.Silver => "Coin_silver",
            CoinKind.Gold => "Coin_gold",
            _ => "Diamond",
        };
        var definitionFps = Assets.Reanim(fpsName)?.Fps ?? 30f;
        if (definitionFps <= 0f)
            definitionFps = 30f;
        if (kind == CoinKind.Diamond)
        {
            posX -= 15f;
            posY -= 15f;
            animPhase = (float)_rng.NextFloatRange(0.99);
            animRateFps = 50f + (float)_rng.NextFloatRange(30f);
        }
        else if (kind is CoinKind.Silver or CoinKind.Gold)
        {
            posX -= 10f;
            posY -= 8f;
            animPhase = (float)_rng.NextFloatRange(0.99);
            animRateFps = definitionFps * (0.6f + (float)_rng.NextFloatRange(0.4));
        }
        else
        {
            // R165 original COIN_AWARD_MONEY_BAG/BAG_DIAMOND/PRESENT/CHOCOLATE (CoinInitialize
            // 201-314, 297-308): no position offset and no attached coin reanim, therefore no
            // CoinInitialize animation RNG draws. Only the shared COIN_MOTION_COIN three draws
            // below apply.
            animPhase = 0f;
            animRateFps = 0f;
        }

        // v1.0.28: Zen present kinds are rejected at the top of AddCoin, so no potted-plant
        // spec / gift seed RNG is ever generated here.
        float velocityX;
        float velocityY;
        float groundY;
        if (motion is CoinSpawnMotion.FromPresent or CoinSpawnMotion.LawnmowerCoin)
        {
            // COIN_MOTION_FROM_PRESENT / COIN_MOTION_LAWNMOWER_COIN: mVelX=mVelY=0, mGroundY=600,
            // no motion RNG draws (Coin.cpp:325-368). The mower variant then calls Collect().
            velocityX = 0f;
            velocityY = 0f;
            groundY = 600f;
        }
        else
        {
            velocityY = -3.0f - (float)_rng.NextFloatRange(2.0);
            velocityX = -0.5f + (float)_rng.NextFloatRange(1.0);
            groundY = Math.Clamp(posY + CoinRules.GroundOffset + _rng.NextBelow(CoinRules.GroundRandomRange),
                (float)CoinRules.GroundClampMin, (float)CoinRules.GroundClampMax);
        }

        // R167 Coin::CoinGetsBouncyArrow 1482-1496 returns true for IsPresentWithAdvice, so the
        // landed unlock present owns PARTICLE_AWARD_PICKUP_ARROW (glow + bobbing down arrow).
        var arrow = (bouncyArrow && kind is CoinKind.Silver or CoinKind.Gold) ||
                    CoinRules.IsModeUnlockPresent(kind);
        // GetDisappearTime 1499-1519: diamond / PRESENT_PLANT / CHOCOLATE / bouncy-arrow = 1500.
        var disappear = kind == CoinKind.Diamond || arrow || CoinRules.IsAwardItem(kind) || CoinRules.IsZenGift(kind)
            ? CoinRules.ExtendedDisappearTicks
            : CoinRules.DefaultDisappearTicks;
        var id = _nextCoinId++;
        var coin = new CoinToken(
            id, kind, CoinRules.GetCoinValue(kind), posX, posY, velocityX, velocityY, groundY,
            Age: 0, DisappearCounter: 0, HitGround: false, Collected: false,
            FromPresent: motion == CoinSpawnMotion.FromPresent, Scale: 1f, FadeTicks: 0,
            DisappearTicks: disappear, HasBouncyArrow: arrow, AnimPhase: animPhase,
            AnimRateFps: animRateFps, DrawOrder: NextCoinDrawOrder(), PottedPlantSpec: null);
        // Coin::PlayLaunchSound: FOLEY_CHIME for diamond. Only the audible sample is available in
        // this asset slice (no chime Foley cue id); play it without adding an unknown RNG draw.
        if (motion != CoinSpawnMotion.FromPresent && CoinRules.IsModeUnlockPresent(kind))
        {
            // R167 original PlayLaunchSound 1310-1321: FOLEY_CHIME for IsPresentWithAdvice (the
            // real zero-pitch single-candidate foley row 94, shared board RNG).
            Audio.PlayCue("chime");
        }
        else if ((kind == CoinKind.Diamond || kind is CoinKind.AwardPresent or CoinKind.AwardChocolate
                 || CoinRules.IsZenGift(kind))
            && motion != CoinSpawnMotion.FromPresent && !ResumeAudioSilent)
            Audio.PlaySfx("chime.ogg", -4f);
        if (motion == CoinSpawnMotion.LawnmowerCoin)
        {
            // Coin.cpp:363-368: mGroundY=600 then Collect(): mIsBeingCollected=true and
            // ShowCoinBank() sets mCoinBankFadeCount=1000. Unlike Coin::MouseDown this path does
            // NOT call PlayCollectSound; Board.cpp:1790-1796 plays SOUND_POINTS (points.ogg)
            // with the per-mower pitch instead (AdvancedLevelEndSequenceMowerCoins).
            coin = BeginCoinCollection(coin, playCollectSound: false);
        }
        // r109 Auto Collect: start the original Coin::Collect flight right at creation. The
        // launch sound above stays first; scoring still happens only when the flight arrives.
        _coins.Add(AutoCollectCoinIfEnabled(coin));
        return id;
    }

    /// <summary>
    /// Original DropLootPiece whack window AddCoin(posX-20*i, posY, COIN_SUN, COIN_MOTION_COIN).
    /// SunToken is centre-space (top-left + 30,30). COIN_MOTION_COIN draws are the same three as
    /// a money coin but type COIN_SUN has no coin animation phase draws: 3 RNG draws per sun.
    /// </summary>
    private void SpawnWhackSunCoinMotion(float topLeftX, float topLeftY)
    {
        var velocityY = -3.0f - (float)_rng.NextFloatRange(2.0);
        var velocityX = -0.5f + (float)_rng.NextFloatRange(1.0);
        var groundTop = Math.Clamp(topLeftY + CoinRules.GroundOffset +
                                    _rng.NextBelow(CoinRules.GroundRandomRange),
            (float)CoinRules.GroundClampMin, (float)CoinRules.GroundClampMax);
        var value = EffectiveSunValue(CoinRules.SunBurstValue);
        var sun = new SunToken(
            _nextSunId++, topLeftX + SunCoinRules.SunCenterOffset, topLeftY + SunCoinRules.SunCenterOffset,
            groundTop + SunCoinRules.SunCenterOffset, velocityY, value, Age: 0,
            Falling: false, Collected: false, VelocityX: velocityX, Scale: SunCoinRules.SunScaleForValue(value),
            FromPlant: false, Grounded: false, FadeTicks: 0, FromCoinMotion: true, DrawOrder: NextCoinDrawOrder());
        _suns.Add(AutoCollectSunIfEnabled(sun));
    }

    /// <summary>Coin::MouseHitTest (money): [mPosX, mPosX+60) x [mPosY, mPosY+60), plus the
    /// whack-a-zombie 15px horizontal and 30px bottom extension. Fading coins are clickable
    /// (original only rejects dead or already-collecting coins).</summary>
    private bool CoinHitTest(in CoinToken coin, Vector2 point)
    {
        if (coin.Collected)
            return false;
        if (CoinRules.IsZenGift(coin.Kind))
        {
            // Coin.cpp 1411-1458: PRESENT_PLANT uses Present.png 80x80 offset y=-20; CHOCOLATE
            // uses chocolate.png 57x66 with offset y=0. Half-open hit rectangle.
            var (gw, gh, goy) = coin.Kind == CoinKind.PresentPlant ? (80f, 80f, -20f) : (57f, 66f, 0f);
            return point.X >= coin.X && point.X < coin.X + gw &&
                   point.Y >= coin.Y + goy && point.Y < coin.Y + goy + gh;
        }
        if (CoinRules.IsAwardItem(coin.Kind))
        {
            // Coin.cpp 1413-1455: award items use their source image width/height; present is
            // drawn/hit at mPosY-20. Moneybag small art is 91x78, Present 80x80, chocolate 57x66.
            var (w, h, offsetY) = coin.Kind switch
            {
                CoinKind.AwardPresent or CoinKind.PresentMinigames or CoinKind.PresentPuzzleMode => (80f, 80f, -20f),
                CoinKind.AwardChocolate => (57f, 66f, 0f),
                _ => (91f, 78f, 0f),
            };
            return point.X >= coin.X && point.X < coin.X + w &&
                   point.Y >= coin.Y + offsetY && point.Y < coin.Y + offsetY + h;
        }
        var whack = WhackAZombieActive;
        var extraX = whack ? CoinRules.WhackExtraClickX : 0f;
        var extraBottom = whack ? CoinRules.WhackExtraClickHeight : 0f;
        return point.X >= coin.X - extraX && point.X < coin.X + CoinRules.CoinSize + extraX &&
               point.Y >= coin.Y - extraX && point.Y < coin.Y + CoinRules.CoinSize + extraX + extraBottom;
    }

    private CoinToken BeginCoinCollection(CoinToken coin, bool playCollectSound, bool setBankFade = true)
    {
        if (coin.Collected)
            return coin;
        coin = coin with { Collected = true, FadeTicks = 0 };
        // Original award item / Zen gift Collect() branches return before the money ShowCoinBank
        // path: no coin-bank fade is armed for COIN_AWARD_* or COIN_PRESENT_PLANT/COIN_CHOCOLATE.
        if (setBankFade && !CoinRules.IsAwardItem(coin.Kind) && !CoinRules.IsZenGift(coin.Kind))
            _coinBankFadeTicks = CoinRules.CoinBankFadeTicks;
        if (playCollectSound)
        {
            if (coin.Kind is CoinKind.Silver or CoinKind.Gold)
                Audio.PlayCue("coin_collected"); // FOLEY_COIN (shared RNG plan, muted during replay)
            else if (CoinRules.IsModeUnlockPresent(coin.Kind) || CoinRules.IsZenGiftCoin(coin.Kind))
                Audio.PlayCue("prize"); // Coin::PlayCollectSound 1353-1361 FOLEY_PRIZE (71)
            else if (!ResumeAudioSilent)
                Audio.PlaySfx("chime.ogg", -3f); // SOUND_DIAMOND sample stand-in (see report)
        }
        // Coin::Collect() 1053-1150 grants the Zen item inside Collect itself (never delayed to
        // arrival); money coins alone keep the 39,558 bank flight.
        if (CoinRules.IsZenGiftCoin(coin.Kind) && !coin.ZenRewardApplied)
            coin = ApplyZenGiftCollection(coin);
        return coin;
    }

    /// <summary>
    /// Coin::Collect 1047-1150 Zen present/chocolate branches. Called exactly once from the
    /// Collect lift (BeginCoinCollection). Present kinds: full(false) gate -> advice only, else
    /// Board::mPottedPlantsCollected++ / ADVICE_FOUND_PLANT / AddPottedPlant(spec fixed at spawn),
    /// DisappearCounter=0. Chocolate kinds: Board::mChocolateCollected++, inventory < 1000 -> set
    /// 1001 + tall advice else ++, DisappearCounter=0 + StartFade() (15 ticks). Endless award
    /// present/chocolate additionally calls FadeOutLevel() immediately (aIsEndlessAward).
    /// </summary>
    private CoinToken ApplyZenGiftCollection(CoinToken coin)
    {
        // v1.0.28: Zen Garden runtime removed. This is a defensive no-op for legacy/probe-only
        // tokens that bypass AddCoin: never touch profile.ZenGarden/StorePurchases, never show
        // Zen advice, never count a plant/chocolate reward. The coin fades out and disappears.
        coin = coin with { ZenRewardApplied = true, DisappearCounter = 0, FadeTicks = CoinRules.FadeTicks };
        GD.Print($"LEVEL zen gift SUPPRESSED (no profile write) kind={coin.Kind} id={coin.Id} tick={BattleTick}");
        return coin;
    }

    /// <summary>Board::AddTodParticle(mPosX+30, mPosY+30, mRenderOrder+1, PARTICLE_PRESENT_PICKUP).
    /// Presentation-only: deterministic own state seed, no shared board RNG draw.</summary>
    private void SpawnZenPickupParticle(in CoinToken coin)
    {
        if (!ParticleCatalog.TryGet("present_pickup", out var definition))
        {
            GD.PushWarning("LEVEL zen PARTICLE_PRESENT_PICKUP 'present_pickup' missing from ParticleCatalog");
            return;
        }
        var x = coin.X + 30f;
        var y = coin.Y + 30f;
        var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^ (uint)coin.Id * 2246822519u ^ 0x50524553u);
        var state = new ParticleEffectState(definition, x, y, seed);
        _zenPickupParticles.Add(state);
        ZenPickupParticlesSpawned++;
        ZenPickupLastParticleX = x;
        ZenPickupLastParticleY = y;
        GD.Print($"LEVEL zen PARTICLE_PRESENT_PICKUP spawned coinId={coin.Id} kind={coin.Kind} at=({x:F1},{y:F1}) " +
                 $"emitters={state.LiveEmitterCount} live={state.LiveParticleCount} systems={_zenPickupParticles.Count} tick={BattleTick}");
    }

    private void AdvanceZenPickupParticles()
    {
        for (var i = _zenPickupParticles.Count - 1; i >= 0; i--)
        {
            var state = _zenPickupParticles[i];
            state.Step();
            if (state.Finished)
                _zenPickupParticles.RemoveAt(i);
        }
    }

    /// <summary>
    /// Board::MouseDown OBJECT_TYPE_COIN -> Coin::MouseDown -> Collect for money. Returns true
    /// when a coin was clicked (the caller stops processing the board click). The wallet is
    /// changed only when the flight reaches &lt; 12px in UpdateCoins -> ScoreCoin.
    /// r72: original Board::MouseHitTest walks mCoins in order and replaces the winner on
    /// aCoin-&gt;mRenderOrder &gt;= aTopCoin-&gt;mRenderOrder. Normal coins share one render order and
    /// _coins is creation-ordered, so the visible topmost hit is the latest created one: scan
    /// newest-first instead of returning the first (bottom) hit.
    /// </summary>
    public bool CollectCoinAt(Vector2 position)
    {
        if (Phase != LevelPhase.Battle)
            return false;
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var coin = _coins[i];
            if (!CoinHitTest(in coin, position))
                continue;
            _coins[i] = BeginCoinCollection(coin, playCollectSound: true);
            LogResumeAction("coin", x: position.X, y: position.Y);
            GD.Print($"LEVEL coin click id={coin.Id} kind={coin.Kind} hit=({position.X:F0},{position.Y:F0}) " +
                     $"coinPos=({coin.X:F1},{coin.Y:F1})");
            return true;
        }
        return false;
    }

    private int LatestHitCoinIndex(Vector2 position)
    {
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var coin = _coins[i];
            if (CoinHitTest(in coin, position))
                return i;
        }
        return -1;
    }

    private int LatestHitSunIndex(Vector2 position)
    {
        for (var i = _suns.Count - 1; i >= 0; i--)
        {
            var sun = _suns[i];
            if (SunHitTest(in sun, position))
                return i;
        }
        return -1;
    }

    /// <summary>
    /// r72: real board click resolution for Board::MouseHitTest. Original mCoins is ONE list
    /// containing silver/gold/diamond money AND sun coins; CoinInitialize gives all of them
    /// MakeRenderOrder(RENDER_LAYER_COIN_BANK, 0, 1), and MouseHitTest keeps the last hit whose
    /// mRenderOrder &gt;= the current top. So the latest-created hit wins regardless of kind.
    /// This runtime splits money (_coins) from suns (_suns), therefore both tokens carry the
    /// shared creation key DrawOrder and the two newest-first candidates are compared explicitly.
    /// </summary>
    public bool CollectTopCoinAt(Vector2 position)
    {
        if (Phase != LevelPhase.Battle)
            return CollectSunAt(position);
        var coinIndex = LatestHitCoinIndex(position);
        var sunIndex = LatestHitSunIndex(position);
        if (coinIndex < 0 && sunIndex < 0)
            return false;
        // Unique production DrawOrder values make this the original later-in-mCoins tie break.
        // Equal keys only occur for ad-hoc/default tokens; keep the previous money-first fallback.
        if (sunIndex < 0 || (coinIndex >= 0 && _coins[coinIndex].DrawOrder >= _suns[sunIndex].DrawOrder))
            return CollectCoinAt(position);
        return CollectSunAt(position);
    }

    /// <summary>Coin::TryAutoCollectAfterLevelAward (Coin.cpp 1014-1035) EXACT whitelist:
    /// money with motion != FROM_PRESENT, all sun (separate _suns list), COIN_PRESENT_PLANT,
    /// COIN_CHOCOLATE and IsPresentWithAdvice (mode unlock presents). COIN_AWARD_PRESENT /
    /// COIN_AWARD_CHOCOLATE / COIN_AWARD_MONEY_BAG / COIN_AWARD_BAG_DIAMOND are IsLevelAward
    /// and must NOT be auto-collected here (r165 wrongly collected every non-FromPresent coin).</summary>
    private int AutoCollectMoneyAfterLevelAward()
    {
        var count = 0;
        for (var i = 0; i < _coins.Count; i++)
        {
            var coin = _coins[i];
            if (coin.Collected)
                continue;
            var canAutoCollect =
                (CoinRules.IsMoney(coin.Kind) && !coin.FromPresent) ||
                CoinRules.IsZenGift(coin.Kind) ||
                CoinRules.IsModeUnlockPresent(coin.Kind);
            if (!canAutoCollect)
                continue;
            _coins[i] = BeginCoinCollection(coin, playCollectSound: true);
            count++;
        }
        if (count > 0)
            GD.Print($"LEVEL coin auto-collect after level award count={count}");
        return count;
    }

    /// <summary>Probe helper: run the FadeOutLevel auto-collect whitelist directly.</summary>
    public int AutoCollectAfterLevelAwardForTest() => AutoCollectMoneyAfterLevelAward();

    /// <summary>
    /// Test/demo helper: add a money coin with the original CoinInitialize RNG draws. This is
    /// the same path as a real drop (not a second production spawn rule). Returns its id.
    /// </summary>
    public int SpawnCoinForTest(CoinKind kind, int topLeftX, int topLeftY,
        CoinSpawnMotion motion = CoinSpawnMotion.Coin) =>
        AddCoin(kind, topLeftX, topLeftY, motion);

    /// <summary>R166 selftest only: set the current wave counter (mCurrentWave) without playing
    /// to wave 6. Production gameplay still advances _waveIndex only through UpdateWaves.</summary>
    public void SetWaveIndexForTest(int waveIndex) => _waveIndex = waveIndex;

    /// <summary>v118 selftest only: reseed the shared board RNG to replay drop rolls with a
    /// fixed seed. Production starts from the CLI seed and never calls this.</summary>
    public void SetRngSeedForTest(uint seed) => _rng.Seed(seed);

    /// <summary>v118 selftest only: set Board::mTotalSpawnedWaves (+0x5580) without playing
    /// 71 real waves.</summary>
    public void SetTotalSpawnedWavesForTest(int totalSpawnedWaves) => _totalSpawnedWaves = Math.Max(0, totalSpawnedWaves);

    /// <summary>v118 selftest only: set mDroppedFirstCoin to test the first-time 2-1 guarantee
    /// and cost cap in a fixed order.</summary>
    public void SetDroppedFirstCoinForTest(bool dropped) => _droppedFirstCoin = dropped;

    /// <summary>v118 selftest only: drop any coins left on the board by earlier probe calls
    /// so the next award/fan-out wallet delta can be asserted exactly.</summary>
    public void ClearCoinsForTest() => _coins.Clear();

    /// <summary>Coin::FanOutCoins helper (used by money-bag reward support and probes).</summary>
    public int FanOutCoinsForTest(CoinKind kind, int count, float originX, float originY)
    {
        var lastId = 0;
        for (var i = 0; i < count; i++)
        {
            var angle = MathF.PI / 2f + MathF.PI * (i + 1) / (count + 1);
            var id = AddCoin(kind, (int)(originX + 20f), (int)originY, CoinSpawnMotion.FromPresent);
            for (var k = 0; k < _coins.Count; k++)
            {
                if (_coins[k].Id != id)
                    continue;
                _coins[k] = _coins[k] with
                {
                    VelocityX = 5f * MathF.Sin(angle), VelocityY = 5f * MathF.Cos(angle),
                };
                break;
            }
            lastId = id;
        }
        return lastId;
    }

    /// <summary>Board::Update money list: Coin::Update (age++), fade -> collected flight -> fall.
    /// Called once per 100Hz battle tick right after UpdateSuns. RNG: boundary bounce floats,
    /// plus PlayGroundSound gold landing if a Foley cue were mapped (sample stand-in is non-RNG).</summary>
    private void UpdateCoins()
    {
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var coin = _coins[i];
            coin = coin with { Age = coin.Age + 1 };
            // Coin::Collect 1047-1051/1143-1147: aIsEndlessAward = (IsEndlessIZombie ||
            // IsEndlessScaryPotter) && IsLevelAward() -> FadeOutLevel right at Collect. The port
            // keeps its pending-flag handshake (the coin must still exist); ordinary Vasebreaker
            // stage awards (non-endless) do NOT FadeOutLevel on collect.
            if (coin.Collected && (coin.Kind is CoinKind.AwardPresent or CoinKind.AwardChocolate) &&
                _scaryPotterEndlessAwardPending && _scaryPotterEndlessAwardCoinId == coin.Id)
            {
                _scaryPotterEndlessAwardPending = false;
                _scaryPotterEndlessAwardCoinId = -1;
                ScaryPotterEndlessFadeOut();
                GD.Print($"LEVEL zen endless AWARD collected kind={coin.Kind} id={coin.Id} -> FadeOutLevel");
            }
            if (coin.Collected && CoinRules.IsModeUnlockPresent(coin.Kind))
            {
                // R167 Coin::UpdateCollected 608-731 IsPresentWithAdvice: unlike COIN_AWARD_*
                // this opens the present, flies to (35,487), then shows the tall unlock advice.
                UpdateUnlockPresentCollected(i, coin);
                continue;
            }
            if (coin.Collected && CoinRules.IsAwardItem(coin.Kind) && !CoinRules.IsZenGiftCoin(coin.Kind))
            {
                // R165 Coin.cpp 1047-1247 Collect() for COIN_AWARD_*: bags fan out real coins.
                // AwardPresent/AwardChocolate (IsZenGiftCoin) already granted in BeginCoinCollection
                // and continue below through the present hold / chocolate fade lifecycle.
                ResolveVasebreakerAwardCoin(i, coin);
                continue;
            }
            if (coin.FadeTicks > 0)
            {
                coin = coin with { FadeTicks = coin.FadeTicks - 1 };
                if (coin.FadeTicks <= 0)
                {
                    _coins.RemoveAt(i);
                    continue;
                }
                _coins[i] = coin;
                continue;
            }
            if (coin.Collected && CoinRules.IsZenGiftCoin(coin.Kind))
            {
                // Coin::UpdateCollected 622-631: a collected present holds at its position and shows
                // the potted-plant icon; DisappearCounter runs 1..200 then StartFade() (15 ticks).
                // Chocolate starts fading in Collect(), so it is handled by the fade branch above.
                if (!coin.ZenRewardApplied)
                    coin = ApplyZenGiftCollection(coin);
                if (coin.FadeTicks == 0)
                {
                    coin = coin with { DisappearCounter = coin.DisappearCounter + 1 };
                    if (coin.DisappearCounter >= 200) coin = coin with { FadeTicks = CoinRules.FadeTicks };
                }
                _coins[i] = coin;
                continue;
            }
            if (coin.Collected)
            {
                // Coin::UpdateCollected: both axes move abs(delta)/21 toward (39,558); the
                // distance is the pre-move distance and money scores only when it is < 12.
                var collectTarget = CoinCollectTargetFor(coin.Kind);
                var targetX = collectTarget.X;
                var targetY = collectTarget.Y;
                var deltaX = MathF.Abs(coin.X - targetX);
                var deltaY = MathF.Abs(coin.Y - targetY);
                var nextX = coin.X;
                var nextY = coin.Y;
                if (coin.X > targetX) nextX -= deltaX / CoinRules.CollectStepDivisor;
                else if (coin.X < targetX) nextX += deltaX / CoinRules.CollectStepDivisor;
                if (coin.Y > targetY) nextY -= deltaY / CoinRules.CollectStepDivisor;
                else if (coin.Y < targetY) nextY += deltaY / CoinRules.CollectStepDivisor;
                var distance = MathF.Sqrt(deltaX * deltaX + deltaY * deltaY);
                // R79: mCollectionDistance is the pre-move aDelta distance (current distance),
                // saved for the surviving post-move token used by presentation this tick.
                coin = coin with { X = nextX, Y = nextY, CollectionDistance = distance, HasCollectionDistance = true };
                if (distance < CoinRules.MoneyCollectArriveDistance)
                {
                    _coins.RemoveAt(i);
                    ScoreCoin(in coin);
                    continue;
                }
                _coins[i] = coin;
                continue;
            }
            if (coin.FromPresent)
            {
                // Coin::UpdateFall FROM_PRESENT: pos+=vel; vel*=0.95; at mCoinAge>=80 Collect().
                var nextX = coin.X + coin.VelocityX;
                var nextY = coin.Y + coin.VelocityY;
                coin = coin with
                {
                    X = nextX, Y = nextY, VelocityX = coin.VelocityX * CoinRules.PresentFriction,
                    VelocityY = coin.VelocityY * CoinRules.PresentFriction,
                };
                if (coin.Age >= CoinRules.PresentAutoCollectAge)
                    coin = BeginCoinCollection(coin, playCollectSound: false);
                _coins[i] = coin;
                continue;
            }
            if (coin.Y + coin.VelocityY < coin.GroundY)
            {
                // Coin::UpdateFall COIN/FROM_BOSS: posY += velY; velY += 0.15; posX += velX;
                // bounce at 0 / (800-60) reflecting with |velX| = 0.4 + RandRangeFloat(0.4).
                var nextY = coin.Y + coin.VelocityY;
                var nextVy = coin.VelocityY + CoinRules.CoinGravity;
                var nextX = coin.X + coin.VelocityX;
                var nextVx = coin.VelocityX;
                const float maxX = CoinRules.BoardWidth - CoinRules.CoinSize;
                if (nextX > maxX)
                {
                    nextX = maxX;
                    nextVx = -CoinRules.CoinBounceMin - (float)_rng.NextFloatRange(CoinRules.CoinBounceRange);
                }
                else if (nextX < 0f)
                {
                    nextX = 0f;
                    nextVx = CoinRules.CoinBounceMin + (float)_rng.NextFloatRange(CoinRules.CoinBounceRange);
                }
                coin = coin with { X = nextX, Y = nextY, VelocityX = nextVx, VelocityY = nextVy };
            }
            else
            {
                if (!coin.HitGround)
                {
                    coin = coin with { HitGround = true };
                    if (coin.Kind == CoinKind.Gold && !ResumeAudioSilent)
                        Audio.PlaySfx("moneyfalls.ogg", -3f); // FOLEY_MONEYFALLS sample stand-in
                }
                if (CoinRules.IsModeUnlockPresent(coin.Kind))
                {
                    // R167 Coin::UpdateFall 583 / Draw 817-822 / UpdateCollected 691-713:
                    // IsPresentWithAdvice never counts down its disappear timer (it stays until
                    // collected); DisappearCounter is reused here only as the landed-tick clock
                    // driving the attached AwardPickupArrow glow/arrow bob.
                    coin = coin with
                    {
                        Y = coin.GroundY, X = MathF.Round(coin.X),
                        DisappearCounter = coin.DisappearCounter + 1,
                    };
                }
                else if (CoinRules.IsAwardItem(coin.Kind))
                {
                    // Coin::UpdateFall 565-575: IsLevelAward() skips the disappear countdown
                    // entirely; an uncollected COIN_AWARD_PRESENT / CHOCOLATE / bag never fades.
                    coin = coin with { Y = coin.GroundY, X = MathF.Round(coin.X) };
                }
                else
                {
                    // PresentPlant/Chocolate/money: DisappearCounter++ and fade from
                    // GetDisappearTime() (1500 for PRESENT_PLANT / CHOCOLATE / diamond).
                    // Coin.cpp 565-575 (1051): LAST_STAND while the challenge state is not
                    // ONSLAUGHT skips the disappear counter and StartFade (coins persist in prep).
                    if (IsLastStandMode && !_lastStandOnslaught)
                        coin = coin with { Y = coin.GroundY, X = MathF.Round(coin.X) };
                    else
                    {
                        coin = coin with
                        {
                            Y = coin.GroundY, X = MathF.Round(coin.X),
                            DisappearCounter = coin.DisappearCounter + 1,
                        };
                        if (coin.DisappearCounter >= coin.DisappearTicks)
                            coin = coin with { FadeTicks = CoinRules.FadeTicks };
                    }
                }
            }
            _coins[i] = coin;
        }
    }

    /// <summary>R147 P46: host view for GoldMagnet FindGoldMagnetTarget. All currently live
    /// money coins in creation order; sun tokens are in a separate _suns list and never appear.</summary>
    public IReadOnlyList<GoldMagnetCoinInfo> GoldMagnetCoins()
    {
        var list = new List<GoldMagnetCoinInfo>(_coins.Count);
        for (var i = 0; i < _coins.Count; i++)
        {
            var coin = _coins[i];
            list.Add(new GoldMagnetCoinInfo(coin.Id, coin.Kind, coin.Value, coin.X, coin.Y, coin.Age,
                coin.FromPresent, coin.Collected));
        }
        return list;
    }

    /// <summary>R147 P46 Coin::Die without ScoreCoin: the magnet item owns the coin now; no
    /// wallet/score/counter effect occurs at absorption time.</summary>
    public bool GoldMagnetTakeCoin(int coinId)
    {
        for (var i = 0; i < _coins.Count; i++)
        {
            if (_coins[i].Id != coinId) continue;
            _coins.RemoveAt(i);
            return true;
        }
        return false;
    }

    /// <summary>R147 P46 UpdateGoldMagnetShroom item arrival: AddCoins(value) and
    /// mCoinsCollected += value only. Deliberately not ScoreCoin: no mLevelCoinsCollected /
    /// mDiamondsCollected and no coin flight. Replay reproduces the board counter but does
    /// not credit the already-persisted wallet a second time (same contract as ScoreCoin).</summary>
    public void GoldMagnetCreditRequest(int value)
    {
        if (value <= 0) return;
        _coinsCollected += value;
        if (_replayingResume)
            return;
        var profile = UserProfileStore.LoadOrCreate();
        UserProfileStore.AddCoins(profile, value);
        UserProfileStore.Save(profile);
        _walletCoins = profile.Coins;
        _coinsEarnedTotal = profile.CoinsEarnedTotal;
        GD.Print($"LEVEL gold magnet credit value={value} wallet={_walletCoins} collected={_coinsCollected} " +
                 $"levelCoins={_levelCoinsCollected} diamonds={_diamondsCollected}");
    }

    /// <summary>R147 P46 Board::ShowCoinBank at GoldMagnet entering SUCKING: fade count=1000.</summary>
    public void GoldMagnetShowBankRequest() => _coinBankFadeTicks = CoinRules.CoinBankFadeTicks;


    /// <summary>
    /// R167 Coin::UpdateCollected 608-731 IsPresentWithAdvice branch for COIN_PRESENT_MINIGAMES /
    /// COIN_PRESENT_PUZZLE_MODE. First tick after the click persists the mode flag; the opened
    /// present (PRESENTOPEN art, -10,-10) flies toward (35,487) at abs(delta)/21 per axis. When the
    /// pre-move collection distance first drops below 15 it calls Board::DisplayAdvice with
    /// UNLOCKED_MINIGAMES / UNLOCKED_PUZZLE_MODE and MESSAGE_STYLE_HINT_TALL_UNLOCKMESSAGE (500
    /// ticks). It then remains at (35,487) until that advice ends or another advice replaces it,
    /// then Die()s. A re-display is impossible because DisplayAdvice marks ADVICE_UNLOCKED_MODE
    /// as already displayed (mimicked by _unlockModeAdviceShownThisBattle).
    /// </summary>
    private void UpdateUnlockPresentCollected(int index, CoinToken coin)
    {
        if (!_unlockPresentFlagPersistedThisBattle)
        {
            // R166 had this in ResolveVasebreakerAwardCoin; moving it here preserves the
            // observed behavior: the click's next 100Hz Step persists the flag once.
            UnlockModeFromPresent(ModeUnlockRules.KindForPresent(coin.Kind));
            _unlockPresentFlagPersistedThisBattle = true;
        }
        const float destX = 35f;
        const float destY = 487f;
        var deltaX = MathF.Abs(coin.X - destX);
        var deltaY = MathF.Abs(coin.Y - destY);
        var nextX = coin.X;
        var nextY = coin.Y;
        if (coin.X > destX) nextX -= deltaX / 21f;
        else if (coin.X < destX) nextX += deltaX / 21f;
        if (coin.Y > destY) nextY -= deltaY / 21f;
        else if (coin.Y < destY) nextY += deltaY / 21f;
        var distance = MathF.Sqrt(deltaX * deltaX + deltaY * deltaY);
        coin = coin with { X = nextX, Y = nextY, CollectionDistance = distance, HasCollectionDistance = true };
        if (distance < 15f)
        {
            var adviceKey = coin.Kind == CoinKind.PresentMinigames ? "UNLOCKED_MINIGAMES" : "UNLOCKED_PUZZLE_MODE";
            if (!_unlockModeAdviceShownThisBattle)
            {
                ShowUnlockModeAdvice(adviceKey);
                _unlockModeAdviceShownThisBattle = true;
            }
            else if (BoardAdviceKey != adviceKey || BoardAdviceTicksRemaining <= 0)
            {
                _coins.RemoveAt(index);
                GD.Print($"LEVEL unlock present advice finished kind={coin.Kind}; present removed");
                return;
            }
        }
        _coins[index] = coin;
    }

    /// <summary>Coin::Collect 1047-1247 for the non-Zen COIN_AWARD_* item coins.
    /// COIN_AWARD_BAG_DIAMOND fans out 1 diamond; COIN_AWARD_MONEY_BAG fans out 5 gold.
    /// COIN_AWARD_PRESENT/CHOCOLATE are handled by the shared Zen gift path
    /// (ApplyZenGiftCollection) which grants a real main-garden plant / chocolate charge; the
    /// legacy VasebreakerPottedPlants/VasebreakerChocolateCount write path is gone.
    /// Every collected ENDLESS award proceeds to FadeOutLevel, as the source does at 1083/1155/1227.</summary>
    private void ResolveVasebreakerAwardCoin(int index, CoinToken coin)
    {
        if (coin.Kind is not (CoinKind.AwardBagDiamond or CoinKind.AwardMoneyBag))
        {
            GD.PushWarning($"LEVEL award resolver got unexpected kind {coin.Kind}; removing without legacy count");
            _coins.RemoveAt(index);
            return;
        }
        _coins.RemoveAt(index);
        switch (coin.Kind)
        {
            case CoinKind.AwardBagDiamond:
                if (!ResumeAudioSilent) Audio.PlaySfx("chime.ogg", -3f); // SOUND_DIAMOND stand-in
                FanOutCoinsForTest(CoinKind.Diamond, 1, coin.X, coin.Y);
                break;
            case CoinKind.AwardMoneyBag:
                Audio.PlayCue("coin_collected"); // FOLEY_COIN
                FanOutCoinsForTest(CoinKind.Gold, 5, coin.X, coin.Y);
                break;
        }
        GD.Print($"LEVEL vasebreaker AWARD ITEM collected kind={coin.Kind} id={coin.Id} " +
                 $"plants={_pottedPlantsCollected} chocolate={_chocolateCollected} tick={BattleTick}");
        if (_vasebreakerReplayAwardPending && _vasebreakerReplayAwardCoinId == coin.Id)
        {
            // Original Board::FadeOutLevel is called at the end of Coin::Collect for the award
            // money bag; the board then enters the normal 600-tick fade -> Won (no AwardScreen).
            _vasebreakerReplayAwardPending = false;
            _vasebreakerReplayAwardCoinId = -1;
            BeginNoRewardFadeOut();
        }
        // v1.0.28 I,Zombie: replay money bag's Coin::Collect ends in Board::FadeOutLevel.
        if (_izombieReplayAwardPending && _izombieReplayAwardCoinId == coin.Id)
        {
            _izombieReplayAwardPending = false;
            _izombieReplayAwardCoinId = -1;
            BeginNoRewardFadeOut();
        }
        // v1.0.28 ENDLESS I,Zombie award item: collection starts the 500-tick streak fade.
        if (_izombieEndlessAwardPending && _izombieEndlessAwardCoinId == coin.Id)
        {
            _izombieEndlessAwardPending = false;
            _izombieEndlessAwardCoinId = -1;
            IZombieEndlessFadeOut();
        }
        if (_scaryPotterEndlessAwardPending && _scaryPotterEndlessAwardCoinId == coin.Id)
        {
            _scaryPotterEndlessAwardPending = false;
            _scaryPotterEndlessAwardCoinId = -1;
            ScaryPotterEndlessFadeOut();
        }
    }
    /// <summary>Coin::ScoreCoin for money: Die(); AddCoins(GetCoinValue); mCoinsCollected += value;
    /// mLevelCoinsCollected++ for silver/gold; mDiamondsCollected++ for diamond. The wallet is
    /// persisted immediately on a live run. During deterministic resume replay, counters are
    /// reproduced but the already-persisted wallet is NOT credited again.</summary>
    private void ScoreCoin(in CoinToken coin)
    {
        var value = coin.Value;
        _coinsCollected += value;
        if (coin.Kind is CoinKind.Silver or CoinKind.Gold)
            _levelCoinsCollected++;
        if (coin.Kind == CoinKind.Diamond)
            _diamondsCollected++;
        if (_replayingResume)
        {
            _walletCoins = CoinRules.AddClamped(_walletCoins, 0);
            return;
        }
        try
        {
            // Fresh read-modify-write: never overwrite fields changed by menus/shop with the
            // older snapshot this runtime started from.
            var profile = UserProfileStore.LoadOrCreate();
            UserProfileStore.AddCoins(profile, value);
            UserProfileStore.Save(profile);
            _walletCoins = profile.Coins;
            _coinsEarnedTotal = profile.CoinsEarnedTotal;
            GD.Print($"LEVEL coin SCORE kind={coin.Kind} value={value} wallet={_walletCoins} " +
                     $"display={CoinRules.GetMoneyString(_walletCoins)} collected={_coinsCollected} " +
                     $"levelCoins={_levelCoinsCollected} diamonds={_diamondsCollected}");
        }
        catch (Exception exception)
        {
            // Headless/isolated storage failure: keep the in-memory wallet correct for this run.
            _walletCoins = CoinRules.AddClamped(_walletCoins, value);
            _coinsEarnedTotal += value;
            GD.PrintErr($"LEVEL coin wallet save failed: {exception.Message}");
        }
    }
}
