using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    // v1.1.0 V110-81: Board::mOutOfMoneyCounter (1051 Board.h). Set to 70 by
    // SeedPacket::MouseDown 741 (CanTakeSunMoney failed for the clicked packet) and by
    // Board::TakeSunMoney 8699 (planting charge failure); Board::Update 5886-5889 decrements
    // it once per 100 Hz update after mAdvice->Update / UpdateTutorial in every non-paused
    // scene (mPaused returns at 5858-5864). SeedBank::Draw 966-969 renders the sun number red
    // while counter > 0 && counter % 20 < 10, black otherwise. Runtime-only (not serialized).
    private int _outOfMoneyCounter;

    public int OutOfMoneyCounter => _outOfMoneyCounter;
    public bool OutOfMoneyFlashRed => OutOfMoneyFlashOn(_outOfMoneyCounter);
    /// <summary>SeedBank::Draw 966: red while mOutOfMoneyCounter&gt;0 &amp;&amp; counter%20&lt;10.</summary>
    public static bool OutOfMoneyFlashOn(int counter) => counter > 0 && counter % 20 < 10;
    /// <summary>Board::Update 5886-5889: if (mOutOfMoneyCounter &gt; 0) mOutOfMoneyCounter--.</summary>
    public static int DecrementOutOfMoneyCounter(int counter) => counter > 0 ? counter - 1 : 0;
    /// <summary>Board::TakeSunMoney 8699 / SeedPacket::MouseDown 741 set mOutOfMoneyCounter = 70.</summary>
    public void SetOutOfMoneyCounter(int ticks) => _outOfMoneyCounter = Math.Max(0, ticks);

    // ---------------------------------------------------------------------
    // Battle (1-1 slice; Actor runtime owns actors, LevelScene owns pools)
    // ---------------------------------------------------------------------
    private void InitializeBattle()
    {
        BattleOrderTrace.Clear();
        _battleCards.Clear();
        _suns.Clear();
        ResetCoinsForBattle();
        _outOfMoneyCounter = 0; // fresh board: no carry-over out-of-money flash
        _projectiles.Clear();
        ClearProjectileTrails();
        _projectileParticles.Clear();
        _zenPickupParticles.Clear();
        ZenPickupParticlesSpawned = 0;
        ResetGraveRiseRuntime();
        ResetIceTrapRuntime();
        ResetPortalCombat();
        ClearCraters();
        ClearIce();
        ClearFwoosh();
        ClearFireImpacts();
        ClearSplashEffects();
        // r114: a new battle starts with no residual board shake / explosion flash (and a
        // deterministic first flip sequence for the fresh run).
        ResetScreenEffects();
        _shakeSerial = 0;
        // Big Sun only doubles PRODUCED sun (r110 clarification); the starting bank and all
        // seed costs stay exactly as the level defines them.
        // v1.1.3 v113-suncarry: 1051 Board::Board 1386-1402 seeds mSunMoney ONCE for a board;
        // InitSurvivalStage 1277-1304 and StartLevel 1684-1706 never reset it, so a survival
        // stage>0 keeps the previous stage's remaining sun. The port initializes battle once
        // (stage 0 / new level / failed restart); keep the guard so a future re-entry cannot
        // wipe the carried bank on a repick. Every other mode/first battle still seeds startingSun.
        if (!(IsSurvivalMode && _survivalStage > 0))
            _battleSun = Plan.StartingSun;
        var index = 0;
        if (_chooserSelected.Count > 0)
        {
            foreach (var seedId in _chooserSelected)
            {
                AddBattleCard(index++, seedId,
                    string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase) ? _chooserImitaterTargetId : string.Empty);
            }
        }
        else
        {
            // 自动模式带入策略给出的全部 available（普通新档 1-1=[PEASHOOTER], 1-2=[PEASHOOTER,SUNFLOWER]）。
            // 策略判定进入选卡但未选择时 _autoCardSeedIds 为空，不再回落到静态快照卡。
            foreach (var seedId in _autoCardSeedIds)
            {
                AddBattleCard(index++, seedId);
            }
        }

        // Local Board::Initialize 0x40b1ac..0x40b1bb: 425 + Rand(276), then n=0.
        // This RNG draw is gated only by the generic stage-night data (night/fog skip it),
        // NOT by UsesSkySun: daytime conveyor/wallnut-bowling still consume this draw even
        // though UpdateSkySun (UsesSkySun) later suppresses actual sky suns.
        // Explicit skySunEnabled=true on a night-like stage keeps its countdown valid via
        // Plan.RollsInitialSkySun; explicit rollInitialSkySun can override independently.
        _skySunCountdown = Plan.RollsInitialSkySun ? _rng.NextRange(425, 701) : 0;
        _skySunsFallen = 0;
        GD.Print($"LEVEL sky sun init n={_skySunsFallen} countdown={_skySunCountdown} seed={_seed}");
        _plantingParticles.Clear();
        _poolPlantingParticles.Clear();
        PoolPlantingSpawned = 0;
        _waveCountdown = _waveSchedule.FirstCountdownTicks;
        // B15 (1051 Board.cpp:1212-1248 + Challenge::StartLevel 511-523): mZombieCountDownStart
        // was initialised to the 1800 default and StartLevel overrides only mZombieCountDown for
        // Pogo Party (5500), Bobsled Bonanza (4500) and Column (2400). FirstCountdownStart keeps
        // that start value for the first-wave progress/health-advance formulas.
        _waveCountdownStart = Definition.Waves is { FirstCountdownStart: > 0 } firstWaveData
            ? firstWaveData.FirstCountdownStart
            : _waveCountdown;
        // Challenge::StartLevel 294-298 (Column): mCurrentWave=9 before the 2400 first countdown;
        // every other level keeps StartIndex=0.
        var startWaveIndex = Math.Clamp(Definition.Waves?.StartIndex ?? 0, 0, Math.Max(0, WaveCount - 1));
        _waveIndex = startWaveIndex;
        // Board::InitLevel 1226-1227: mCurrentWave = 0 / mTotalSpawnedWaves = 0 at battle init.
        // A new board starts counting here; survival stage reseeds/continuous recycles do not.
        _totalSpawnedWaves = 0;
        // r109: new runs use the data-driven same-wave stagger; an old mid-level snapshot replay
        // sets _legacyWaveSpawnTiming from its missing WaveSpawnStaggerTicks (0) before any Step.
        _waveSpawnStaggerTicks = _legacyWaveSpawnTiming ? 0
            : _replayedWaveSpawnStaggerTicks >= 0 ? _replayedWaveSpawnStaggerTicks
            : Math.Max(0, _waveSchedule.SpawnStaggerTicks);
        _pendingWaveSpawns.Clear();
        _progressMeterWidth = 0;
        _flagRaiseCounter = 0;
        _hugeWaveCountdown = 0;
        _finalWaveCueCountdown = 0;
        _finalWaveBannerTick = -1;
        _zombieHealthWaveStart = 0;
        _zombieHealthToNextWave = -1;
        _waveIncomingCount = 0;
        _finalWaveAnnounced = false;
        _waveZombieHandles.Clear();
        // Source-r40 Board::Init: mRowPickingArray entries 0..5 get mItem=row, weight=800,
        // last=second=0; mWaveRowGotLawnMowered=0xffffff9c (-100). Weight 800 is overwritten
        // by PickRowForNewZombie before the first selection; only counters and mower waves persist.
        _rowPicker = new WaveRowPicker(Plan.Rows, Plan.PlayableRows);
        _plantsPlaced = 0;
        _selectedCard = -1;
        _shovelSelected = false;
        _plantsShoveled = 0;
        // v1.0.23: 1-1/1-2 original tutorial starts at mainCounter==1 (TutorialTick); all
        // per-state data lives in the level JSON tutorial block.
        ResetTutorialState();
        _houseEntryActive = false;
        _houseEntryTicks = 0;
        _houseEntryRow = -1;
        InitializeModeBattle();
        PrepareGravesForBattle();
        ResetRoofSkyDropState();
        GD.Print($"LEVEL battle init sun={_battleSun} cards=[{string.Join(",", _battleCards.Select(c => c.SeedId))}] " +
                 $"waves={WaveCount} firstCountdown={_waveCountdown} tutorial={TutorialDef?.Kind ?? "none"}");
    }

    private void AddBattleCard(int slot, string seedId, string imitaterTargetId = "", bool initialRefresh = true)
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return;
        try
        {
            var plant = Data.GetPlant(seedId);
            var target = string.Empty;
            var cost = plant.Cost;
            var recharge = plant.RechargeTicks;
            var effectiveSeedId = plant.Id;
            if (string.Equals(plant.Id, "IMITATER", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(imitaterTargetId))
                {
                    GD.PushWarning("LEVEL battle card IMITATER missing target; skipped");
                    return;
                }
                var targetPlant = Data.GetPlant(imitaterTargetId);
                if (targetPlant.SeedIndex < 0 || targetPlant.SeedIndex > 39)
                {
                    GD.PushWarning($"LEVEL battle card IMITATER invalid target '{imitaterTargetId}'");
                    return;
                }
                target = targetPlant.Id;
                effectiveSeedId = targetPlant.Id;
                cost = targetPlant.Cost;         // Plant::GetCost: imitater uses mImitaterType
                recharge = targetPlant.RechargeTicks; // Plant::GetRefreshTime
            }
            // v1.0.28 SeedPacket::SetPacketType 1099-1137: initial packet refresh charge.
            // r130-purple P01: SetPacketType 1127-1131 returns before assigning any refresh in
            // Beghouled / Beghouled Twist / Zombiquarium / Last Stand / I,Zombie / Scary Potter /
            // Whack a Zombie / Survival stage>0. Those modes start with every packet ready.
            var skipsInitialRefresh = SeedPacketRefreshRules.SkipsInitialRefresh(
                BeghouledActive, BeghouledTwist, false, IsLastStandMode, IZombieActive,
                ScaryPotterActive, WhackAZombieActive, IsSurvivalMode, _survivalStage);
            var initialCooldown = initialRefresh && !skipsInitialRefresh
                ? InitialPacketCooldownTicks(IsSurvivalMode, effectiveSeedId, recharge) : 0;
            Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId);
            _battleCards.Add(new BattleCardState
            {
                Slot = slot,
                CardId = plant.Id,
                SeedId = plant.Id,
                SeedIndex = plant.SeedIndex,
                ActorId = actorId,
                Cost = cost,
                RechargeTicks = recharge,
                CooldownTicks = initialCooldown,
                ImitaterTargetId = target,
                ShowPrice = true,
            });
        }
        catch (KeyNotFoundException)
        {
            GD.PrintErr($"LEVEL battle card unknown seed '{seedId}'");
        }
    }

    /// <summary>v1.0.28 SeedPacket::SetPacketType (1051 SeedPacket.cpp 1099-1137): the initial
    /// refresh charge of a newly assigned packet. A 5000-tick packet (Jalapeno, Ice-shroom, the
    /// eight upgrade plants, ...) starts with 3500 ticks of dark recharge and a 3000-tick packet
    /// (Squash, ...) with 2000. In Survival mode an upgrade plant (Plant::IsUpgrade; for an
    /// Imitater card the imitated type decides) starts with 8000 instead. Packets with any other
    /// recharge start ready. Survival repick stages (mSurvivalStage > 0) return before this in
    /// the source and carry the old bank counters; ApplySurvivalRepickCards passes
    /// initialRefresh:false. After planting, SeedPacket::WasPlanted always uses the full
    /// Plant::GetRefreshTime (card.RechargeTicks), which is already the port's TryPlant value.</summary>
    internal static int InitialPacketCooldownTicks(bool isSurvival, string effectiveSeedId, int rechargeTicks)
    {
        // r130-purple P02: 1051 SeedPacket.cpp 1132-1146 has the 5000-refresh disjunct in the
        // FIRST branch. All eight shipped upgrades have mRefreshTime==5000, so in Survival they
        // also get 3500, not the (unreachable) 8000 branch. Keep the source-literal rule.
        return SeedPacketRefreshRules.InitialRefreshTicks(
            SeedChooserAdvisor.IsUpgradeSeed(effectiveSeedId), isSurvival, rechargeTicks);
    }

    /// <summary>
    /// SeedPacket::CanPickUp's availability/payment gate for one packet, in the original
    /// MouseDown order: !mActive first, then cooldown, then CanTakeSunMoney(cost). Conveyor
    /// packets bypass both recharge and price. r80: price uses SpendableSun
    /// (Board::CanTakeSunMoney = mSunMoney + CountSunBeingCollected), not only banked sun.
    /// </summary>
    public CardPickupResult GetCardPickupResult(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return CardPickupResult.Unavailable;
        var card = _battleCards[slot];
        if (!card.Active)
            return CardPickupResult.Inactive;
        if (card.FromConveyor)
            return CardPickupResult.Ok;
        if (card.CooldownTicks > 0)
            return CardPickupResult.Cooldown;
        if (SpendableSun < GetCurrentPlantCost(card))
            return CardPickupResult.NotEnoughSun;
        return CardPickupResult.Ok;
    }

    /// <summary>v1.0.28 Board::GetCurrentPlantCost (1051 Board.cpp 9791-9799): Plant::GetCost
    /// plus 50 per already-planted plant of the same seed when Plant::IsUpgrade(seed) and the
    /// level is Survival Endless (Board.cpp 9785-9788). Imitater is not an upgrade seed, so an
    /// Imitater card never uses accelerated pricing. Used by the pickup/affordability check,
    /// the sun charge in TryPlant and the SeedPacket HUD price/grayness.</summary>
    public int GetCurrentPlantCost(BattleCardState card)
    {
        if (card is null)
            return 0;
        var isUpgrade = SeedChooserAdvisor.IsUpgradeSeed(card.SeedId);
        var accelerated = isUpgrade && SurvivalIsEndless;
        return SurvivalEndlessPricing.GetCurrentPlantCost(PacketBaseCost(card), isUpgrade, SurvivalIsEndless,
            accelerated ? CountLivePlantsBySeed(card.SeedId) : 0);
    }

    /// <summary>v1.3.0 v130-price-display: 1051 Board::PlantUsesAcceleratedPricing(aSeedType)
    /// (Board.cpp 9785-9788) = Plant::IsUpgrade(aSeedType) &amp;&amp; IsSurvivalEndless(mode).
    /// SeedPacket.cpp 268-272 resolves an Imitater packet to its copied target seed before the
    /// check (aSeedType = theImitaterType), so an Imitater copying an upgrade plant in Survival
    /// Endless uses the theUseCurrentCost=false "%d+" form. Drives only the "+" suffix of those
    /// non-battle callers; the current numeric price always comes from GetCurrentPlantCost.
    /// The battle seed bank (theUseCurrentCost=true) shows the current cost with no suffix.</summary>
    public bool PacketUsesAcceleratedPricing(string seedId, string imitaterTargetId = "")
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return false;
        var resolvedSeedId = seedId;
        if (string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(imitaterTargetId))
            resolvedSeedId = imitaterTargetId;
        return SurvivalEndlessPricing.UsesAcceleratedPricing(
            SeedChooserAdvisor.IsUpgradeSeed(resolvedSeedId), SurvivalIsEndless);
    }

    /// <summary>v1.3.0 v130-price-display: 1051 Board::GetCurrentPlantCost(theSeedType,
    /// theImitaterType) (Board.cpp 9791-9799) for a packet address where no BattleCardState
    /// exists yet (CurrentCardHudStates chooser/pre-battle bank preview, and tests):
    /// Plant::GetCost reads the live PlantDef.Cost table (Imitater -> the copied target cost);
    /// when PlantUsesAcceleratedPricing(theSeedType) (upgrade seed and Survival Endless; an
    /// Imitater packet seed is never an upgrade) add 50 * CountPlantByType(theSeedType).</summary>
    public int GetCurrentPlantCost(string seedId, string imitaterTargetId = "")
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return 0;
        var costSeedId = seedId;
        if (string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(imitaterTargetId))
            costSeedId = imitaterTargetId;
        var baseCost = DataPlantCost(costSeedId, 0);
        var isUpgrade = SeedChooserAdvisor.IsUpgradeSeed(seedId);
        var accelerated = isUpgrade && SurvivalIsEndless;
        return SurvivalEndlessPricing.GetCurrentPlantCost(baseCost, isUpgrade, SurvivalIsEndless,
            accelerated ? CountLivePlantsBySeed(seedId) : 0);
    }

    /// <summary>v1.3.0: the base Plant::GetCost(theSeedType, theImitaterType) of one battle packet.
    /// Normal seed packets resolve the live GameData.PlantDef.Cost (editing plants.json /
    /// PlantDef.Cost updates display, grayness and the charge on the next frame together, like
    /// 1051 Plant::GetCost reading gPlantDefs on every call); an Imitater packet uses its copied
    /// target live cost. Modes whose packet prices are not the plant table keep the stored
    /// BattleCardState.Cost: Beghouled 1000/500/250 upgrades and 100/200 buttons (1051
    /// Plant::GetCost 5026-5047), I,Zombie zombie packets (IZombieRules/cards.json table) and
    /// conveyor/special packets (FromConveyor / !ShowPrice, cost 0). GetCurrentPlantCost and
    /// GetPlantingCost share this single base computation.</summary>
    private int PacketBaseCost(BattleCardState card)
    {
        if (card is null)
            return 0;
        if (card.FromConveyor || !card.ShowPrice || BeghouledActive || IZombieActive)
            return card.Cost;
        var seedId = card.SeedId;
        if (string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(card.ImitaterTargetId))
            seedId = card.ImitaterTargetId;
        return DataPlantCost(seedId, card.Cost);
    }

    /// <summary>The live plants.json row cost for a seed id, or <paramref name="fallback"/> when
    /// the id is not a plant row (zombie/special card).</summary>
    private int DataPlantCost(string? seedId, int fallback)
    {
        if (!string.IsNullOrWhiteSpace(seedId))
        {
            for (var i = 0; i < Data.Plants.Count; i++)
            {
                var plant = Data.Plants[i];
                if (string.Equals(plant.Id, seedId, StringComparison.OrdinalIgnoreCase))
                    return plant.Cost;
            }
        }
        return fallback;
    }

    /// <summary>
    /// v1.1.0 S25: Board::Plant 3703/3884 charges GetCurrentPlantCost(GetSeedTypeInCursor());
    /// GetSeedTypeInCursor 2047 returns mImitaterType for an Imitater card, so the charge uses
    /// the COPIED target seed. GetCurrentPlantCost 9791-9799 adds 50 * CountPlantByType(target)
    /// when PlantUsesAcceleratedPricing(target) (Survival Endless upgrades). Imitater copies keep
    /// mSeedType = SEED_IMITATER, so CountLivePlantsBySeed(target) correctly excludes them.
    /// The packet pickup/HUD price (SeedPacket::CanPickUp 686 / MouseDown 720) keeps the packet
    /// type and stays GetCurrentPlantCost(card).
    /// </summary>
    public int GetPlantingCost(BattleCardState card)
    {
        if (card is null)
            return 0;
        var plantingSeedId = card.SeedId;
        if (string.Equals(plantingSeedId, "IMITATER", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(card.ImitaterTargetId))
            plantingSeedId = card.ImitaterTargetId;
        var isUpgrade = SeedChooserAdvisor.IsUpgradeSeed(plantingSeedId);
        var accelerated = isUpgrade && SurvivalIsEndless;
        // v1.3.0: shared live base (PacketBaseCost): Imitater -> the copied target live cost;
        // normal packets -> live PlantDef.Cost; custom-priced modes -> stored Cost.
        return SurvivalEndlessPricing.GetCurrentPlantCost(PacketBaseCost(card), isUpgrade, SurvivalIsEndless,
            accelerated ? CountLivePlantsBySeed(plantingSeedId) : 0);
    }

    /// <summary>Board::CountPlantByType (1051 Board.cpp 2301-2313): living plants whose
    /// mSeedType is exactly theSeedType. A planted Imitater copy keeps mSeedType == SEED_IMITATER
    /// (Plant.cpp 109-110) while its actor is the imitated plant, so IsImitaterCopy actors are
    /// excluded here. Only the real upgrade seed plants count toward Endless pricing.</summary>
    internal int CountLivePlantsBySeed(string seedId)
    {
        if (string.IsNullOrWhiteSpace(seedId) || Bridge is not ActorSceneBridge live)
            return 0;
        try
        {
            var plant = Data.GetPlant(seedId);
            if (!Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId) || string.IsNullOrEmpty(actorId))
                return 0;
            var count = 0;
            foreach (var handle in _plantHandles)
            {
                var state = live.TryGetActorState(handle.Id);
                if (state is null || !state.IsPlant || !state.IsAlive || state.IsImitaterCopy)
                    continue;
                if (string.Equals(state.ActorId.Value, actorId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }
        catch (KeyNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>v1.0.28 SeedChooserScreen::FlyProtectionCurrentlyPlanted (585-596): the
    /// effective seed ids of living, non-Imitater plants on the board, for the chooser start
    /// warning (Cattail/Cactus). Read-only presentation-rule helper; no RNG.</summary>
    public IReadOnlyList<string> LivingPlantSeedIdsForWarnings()
    {
        var ids = new List<string>();
        if (Bridge is not ActorSceneBridge live)
            return ids;
        var actorToSeed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in Data.Plants)
        {
            if (Bridge.TryGetActorIdForSeed(definition.SeedIndex, out var actorId) && !string.IsNullOrEmpty(actorId))
                actorToSeed[actorId] = definition.Id;
        }
        foreach (var handle in _plantHandles)
        {
            var state = live.TryGetActorState(handle.Id);
            if (state is null || !state.IsPlant || !state.IsAlive || state.IsImitaterCopy)
                continue;
            if (actorToSeed.TryGetValue(state.ActorId.Value, out var seedId))
                ids.Add(seedId);
        }
        return ids;
    }

    public bool SelectBattleCard(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return false;
        // v1.0.21 slot machine: the three bank packets are fixed reel faces, never lifted cards.
        if (SlotMachineActive)
            return false;
        // 铲子在光标中时 Board::MouseDown 走 MouseDownWithTool，不会直接抓卡；
        // 调用方（输入层）必须先走 CancelBattleSelection 的落铲分支。
        if (_shovelSelected || UsableSeedInHand)
            return false;
        var card = _battleCards[slot];
        // SeedPacket::CanPickUp/MouseDown: HasConveyorBeltSeedBank() bypasses the sun-price
        // check; conveyor packets never enter mRefreshing (refreshTime stays 0).
        // r80: shared SeedPacket::CanPickUp gate: inactive -> cooldown -> CanTakeSunMoney
        // (banked + CountSunBeingCollected), never only the banked _battleSun.
        if (GetCardPickupResult(slot) != CardPickupResult.Ok)
            return false;
        // Mouse ownership before SeedPacket::MouseDown: with a plant in the cursor the
        // board click never reaches another SeedPacket. Clicking the selected slot again
        // (or any non-plantable UI/blank area) drops the cursor with FOLEY_DROP (tap2.ogg).
        if (_selectedCard == slot)
        {
            CancelBattleSelection();
            return true;
        }
        if (_selectedCard >= 0)
            CancelBattleSelection();
        _selectedCard = slot;
        OnTutorialCardSelected(slot);
        Audio.PlayCue("card");
        LogResumeAction("select", a: slot);
        if (Phase == LevelPhase.Battle) DaveOnBattleCardSelected(slot, card.SeedId);
        return true;
    }

    /// <summary>
    /// RefreshSeedPacketFromCursor / cursor drop. The original plays FOLEY_DROP for
    /// right-click and off-grid left-click, but ESC only refreshes the packet silently.
    /// </summary>
    public void CancelBattleSelection(bool playDropSound = true)
    {
        if (_selectedCard < 0 && !_shovelSelected && !UsableSeedInHand)
            return;
        var hadUsableSeed = UsableSeedInHand;
        _selectedCard = -1;
        _shovelSelected = false;
        // Board::RefreshSeedPacketFromCursor: a usable seed packet in hand is dropped back
        // (Coin::DroppedUsableSeed) before ClearCursor.
        if (hadUsableSeed) CancelUsableSeedSelection(playDrop: false);
        // r45: FOLEY_DROP (type 0x09, pitch 0, Rand(1)) -> shared board RNG; muted on replay.
        if (playDropSound) Audio.PlayCue("drop");
        OnTutorialCursorCleared();
        LogResumeAction("cancel");
        if (Phase == LevelPhase.Battle) DaveOnBattleCursorCleared();
        else if (Phase == LevelPhase.Intro) DaveOnShovelCursorCleared();
    }

    /// <summary>
    /// 原版 Board::PickUpTool(OBJECT_TYPE_SHOVEL)：抬起铲子进入 CURSOR_TYPE_SHOVEL。
    /// 仅在战斗阶段、关卡允许且存档已解锁 SHOVEL、且没有种子卡在光标时可用；
    /// 音效为 FOLEY_SHOVEL → shovel.ogg。点击铲子失败不改变当前光标。
    /// </summary>
    public bool SelectShovel()
    {
        // r67: PickUpTool allows the intro when the 1-5 shovel tutorial is active
        // (CutScene::IsInShovelTutorial gate in the original).
        var introTutorial = Phase == LevelPhase.Intro && DaveShovelTutorialActive;
        if ((Phase != LevelPhase.Battle && !introTutorial) || !ShovelAvailable || _selectedCard >= 0 || _shovelSelected || UsableSeedInHand)
            return false;
        if (_houseEntryActive || _levelAwardCollecting)
            return false;
        _shovelSelected = true;
        Audio.PlayCue("shovel");
        LogResumeAction("shovel");
        GD.Print($"LEVEL shovel picked up tick={Tick}");
        DaveOnShovelPickedUp();
        return true;
    }

    /// <summary>
    /// 原版 Board::MouseDownWithTool / ToolHitTest：铲子左键点击。
    /// 命中本格活植物：FOLEY_USE_SHOVEL(plant2.ogg)、mPlantsShoveled++、Plant::Die 立即移除（无 gulp/无死亡动画），
    /// 随后无论命中与否 ClearCursor；空点或铲子按钮自身播放 FOLEY_DROP(tap2.ogg)。
    /// 返回 true 当且仅当真的挖掉了一株植物。
    /// </summary>
    public bool TryUseShovelAt(Vector2 position)
    {
        var introTutorial = Phase == LevelPhase.Intro && DaveShovelTutorialActive;
        if (!_shovelSelected || (Phase != LevelPhase.Battle && !introTutorial) || _houseEntryActive || _levelAwardCollecting)
            return false;
        var plant = FindShovelTarget(position);
        if (plant.HasValue && Bridge is IActorCombatBridge combat &&
            combat.ApplyDamageToActor(plant.Value.Handle, 1_000_000, DamageKind.Shovel))
        {
            _plantsShoveled++;
            _shovelSelected = false;
            Audio.PlayCue("use_shovel");
            LogResumeAction("dig", x: position.X, y: position.Y);
            GD.Print($"LEVEL shovel dug plant handle={plant.Value.Handle} id={plant.Value.ActorId} " +
                     $"at=({position.X:F0},{position.Y:F0}) total={_plantsShoveled}");
            if (Phase == LevelPhase.Intro) DaveOnShovelDug();
            return true;
        }
        // ToolHitTest == null → FOLEY_DROP then ClearCursor（没有植物时空点取消）。
        _shovelSelected = false;
        Audio.PlayCue("drop"); // FOLEY_DROP (r45 shared board RNG)
        LogResumeAction("cancel");
        if (Phase == LevelPhase.Intro) DaveOnShovelCursorCleared();
        return false;
    }

    /// <summary>
    /// Board::ToolHitTest / MouseHitTestPlant 的通用格子命中：PixelToGridX/Y 定位格，
    /// 取该格内坐标匹配的活植物（本项目每格最多一株）。屋顶/泳池由 BoardGeometry 处理。
    /// 铲子点击与持铲悬停高亮共用这一只读查询（Board::MouseHitTestPlant）。
    /// </summary>
    public ActorSnapshot? FindShovelTarget(Vector2 position)
    {
        if (Bridge is not IActorCombatBridge combat)
            return null;
        var snapshots = combat.SnapshotActors();
        // r153 Board::MouseHitTestPlant 4054-4134: SpecialPlantHitTest runs first over mPlants
        // order. For a PUMPKIN shell: Distance2D(x, y, mX+40, mY+40) in [minDist, 50], with
        // minDist = 25 when a live normal-position plant exists in the cell, and y > mY+25.
        // A click in the shell's visible rim (far enough from the inner plant's centre) binds
        // the pumpkin; the centre click falls through to the digging-order plant below.
        var gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
        var gridY = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y),
            Plan.Terrain, Plan.Rows);
        foreach (var snapshot in snapshots)
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || !snapshot.IsPumpkinPlant)
                continue;
            var shellColumn = PlantStackRules.CellColumn(snapshot.X);
            var hasNormal = false;
            foreach (var other in snapshots)
            {
                if (!other.IsPlant || !other.IsAlive || other.Row != snapshot.Row) continue;
                if (other.IsPumpkinPlant || other.IsBasePlant) continue;
                if (PlantStackRules.CellColumn(other.X) != shellColumn) continue;
                hasNormal = true;
                break;
            }
            if (PlantStackRules.PumpkinSpecialHit(position.X, position.Y, snapshot.X, snapshot.Y, hasNormal))
                return snapshot;
        }
        if (gridX < 0 || gridY < 0)
            return null;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        ActorSnapshot? normal = null;
        ActorSnapshot? pumpkin = null;
        ActorSnapshot? under = null;
        foreach (var snapshot in snapshots)
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != gridY)
                continue;
            var shovelDx = Math.Abs(snapshot.X - plantX);
            var shovelCobCovered = shovelDx >= 30f && snapshot.X < plantX && shovelDx <= 130f &&
                                   SnapshotDefinition(snapshot) is { } shovelDef && shovelDef.HasComponent("cobCannon");
            if (shovelDx >= 30f && !shovelCobCovered)
                continue;
            // r153: Board::GetPlantsOnLawn slots. TOPPLANT_DIGGING_ORDER = normal then under;
            // it never contains the pumpkin (Board.cpp 2253-2255).
            if (snapshot.IsPumpkinPlant)
                pumpkin ??= snapshot;
            else if (snapshot.IsBasePlant)
                under ??= snapshot;
            else
                normal ??= snapshot;
        }
        var digging = normal ?? under;
        // 4111-4117: a Lily Pad / Flower Pot is not a hit while a pumpkin occupies the cell.
        if (digging.HasValue && digging.Value.IsBasePlant && pumpkin.HasValue)
            return null;
        return digging;
    }

    public bool TryPlantSelected(int gridX, int gridY) =>
        _selectedCard >= 0 && _boardMode.TryUseCard(_selectedCard, gridX, gridY);

    /// <summary>CursorPreview::Update: only show the translucent plant when
    /// Board::CanPlantAt(gridX, gridY, seed) == PLANTING_OK (same predicate as TryPlant).</summary>
    public bool CanPlantSelectedAt(int gridX, int gridY) =>
        _selectedCard >= 0 && _boardMode.CanUseCard(_selectedCard, gridX, gridY);

    /// <summary>
    /// Terrain-only planting predicate: true for a sod/plantable cell of this level.
    /// It ignores occupancy, sun and card recharge. r15 product rule (source-r15): a
    /// click on bare DIRT/NONE turf inside the grid drops the seed cursor with
    /// FOLEY_DROP / tap2.ogg, while a failed planting attempt on an occupied, recharging
    /// or unaffordable SOD cell keeps the cursor. Only the turf is classified here —
    /// never CanPlantAt != OK.
    /// </summary>
    public bool IsPlantableTerrain(int gridX, int gridY)
    {
        if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= Plan.Rows)
            return false;
        if (!_boardMode.IsCellAllowed(gridX, gridY))
            return false;
        var lawn = Plan.Definition.Lawn;
        if (lawn != null)
        {
            if (lawn.SodRows.Count > 0)
            {
                // 1-4 first-time: rows 0/4 are outside the static sod3row but become grass
                // through the background1 reveal window; all five playable rows are plantable.
                return Plan.PlayableRows.Contains(gridY) &&
                       (lawn.SodRows.Any(row => row.Row == gridY) || LawnRevealCoversRow(lawn, gridY));
            }
            if (lawn.UnsoddedRows.Contains(gridY))
                return false;
        }
        return Plan.PlayableRows.Contains(gridY);
    }

    private bool LawnRevealCoversRow(LevelLawnDefinition lawn, int row)
    {
        if (lawn.Reveals.Count == 0)
            return false;
        var leftEdge = BoardGeometry.GridToPixelX(0);
        var rightEdge = BoardGeometry.GridToPixelX(BoardGeometry.Columns - 1) + BoardGeometry.ColumnWidth;
        var top = BoardGeometry.GridToPixelY(0, row, Plan.Terrain);
        var bottom = row + 1 < Plan.Rows
            ? BoardGeometry.GridToPixelY(0, row + 1, Plan.Terrain)
            : top + (Plan.Terrain is TerrainKind.Pool or TerrainKind.Fog ? BoardGeometry.RowHeightPool : BoardGeometry.RowHeightNormal);
        return lawn.Reveals.Any(reveal =>
            reveal.SourceWidth > 0 && reveal.SourceHeight > 0 &&
            reveal.X <= leftEdge && reveal.X + reveal.SourceWidth >= rightEdge &&
            reveal.Y <= top && reveal.Y + reveal.SourceHeight >= bottom);
    }

    /// <summary>r118: Board::DisplayAdvice plain-text MessageWidget (MESSAGE_STYLE_HINT_FAST):
    /// SetLabel sets mDuration=500; Update decrements once per Board::Update. The one
    /// Board-wide widget is what the original MouseDownWithPlant (Board.cpp 3640-3760) uses
    /// for the localized water planting hints. Presentation-only; no RNG / save state.</summary>
    public string BoardAdviceKey { get; private set; } = string.Empty;
    /// <summary>R165: optional already-token-replaced advice text (survival {FLAGS} messages).
    /// Empty = the renderer translates BoardAdviceKey through the normal localization table.</summary>
    public string BoardAdviceText { get; private set; } = string.Empty;
    public int BoardAdviceTicksRemaining { get; private set; }
    public int BoardAdviceShownCount { get; private set; }
    /// <summary>r141 MESSAGE_STYLE_HINT_STAY: the advice persists until replaced/cleared.</summary>
    public bool BoardAdviceSticky { get; private set; }
    /// <summary>R167: true = original MessageStyle::MESSAGE_STYLE_HINT_TALL_UNLOCKMESSAGE
    /// (Coin::UpdateCollected 697-706 for COIN_PRESENT_MINIGAMES / PUZZLE_MODE): band y476 h100,
    /// font HouseofTerror28, same (253,245,173)/black-128 band and 75-tick alpha pulse.</summary>
    public bool BoardAdviceTallUnlock { get; private set; }
    /// <summary>v1.0.21: true = MessageStyle::MESSAGE_STYLE_SLOT_MACHINE (HouseofTerror16, yellow
    /// (250,250,0), 750 ticks, 75-tick pulse min alpha 64, centre x=340 at y=93, no band).</summary>
    public bool BoardAdviceSlotMachine { get; private set; }
    /// <summary>v1.0.21: true = MessageStyle::MESSAGE_STYLE_BIG_MIDDLE_FAST (500 ticks).
    /// Last Stand StartLevel ADVICE_SURVIVE_FLAGS and LastStandCompletedStage
    /// SUCCESSFULLY_DEFENDED use this style: band y300 h110, HouseofTerror28, colour
    /// (253,245,173), 75-tick pulse with min alpha 192.</summary>
    public bool BoardAdviceBigMiddleFast { get; private set; }
    /// <summary>v1.0.28: true for both MessageStyle::BIG_MIDDLE (1500 ticks, survival
    /// ADVICE_MORE_ZOMBIES) and BIG_MIDDLE_FAST (500 ticks, Last Stand). The drawing band
    /// (y300 h110, textOffsetY 0) is identical; BoardAdviceBigMiddleFast keeps its original
    /// 500-tick-only meaning for the Last Stand probes/tests.</summary>
    public bool BoardAdviceBigMiddle { get; private set; }
    public const int BoardAdviceDurationTicks = 500; // MessageWidget.cpp:135-142 HINT_FAST / HINT_TALL_UNLOCKMESSAGE
    public const int BoardAdviceBigMiddleDurationTicks = 1500; // MessageWidget.cpp:129-133 BIG_MIDDLE
    public const int SlotMachineAdviceDurationTicks = 750; // MessageWidget.cpp:159-161

    public void ShowBoardAdvice(string key, bool sticky = false)
    {
        if (string.IsNullOrEmpty(key))
            return;
        BoardAdviceKey = key;
        BoardAdviceText = string.Empty;
        BoardAdviceSticky = sticky;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = sticky ? BoardAdviceStyle.HintStay : BoardAdviceStyle.HintFast;
        BoardAdviceTicksRemaining = sticky ? int.MaxValue : BoardAdviceDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} ticks={(sticky ? "stay" : BoardAdviceDurationTicks.ToString())} shown={BoardAdviceShownCount}");
    }

    /// <summary>R167 original Board::DisplayAdvice(key, MESSAGE_STYLE_HINT_TALL_UNLOCKMESSAGE,
    /// ADVICE_UNLOCKED_MODE): 500 ticks, tall band y476 h100. Only called by the unlock-present
    /// UpdateCollected path (once per board, gated by the caller's _unlockModeAdviceShown flag).</summary>
    public void ShowUnlockModeAdvice(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        BoardAdviceKey = key;
        BoardAdviceText = string.Empty;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = true;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = BoardAdviceStyle.HintTallUnlock;
        BoardAdviceTicksRemaining = BoardAdviceDurationTicks; // HINT_TALL_UNLOCKMESSAGE = 500
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} style=HINT_TALL_UNLOCKMESSAGE ticks={BoardAdviceDurationTicks} shown={BoardAdviceShownCount}");
    }

    /// <summary>R165: DisplayAdvice with a pre-replaced localized string (survival's
    /// ADVICE_SURVIVE_FLAGS substitutes {FLAGS} with 5/10 before SetLabel).</summary>
    public void ShowBoardAdviceText(string key, string text, bool sticky = false)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text))
            return;
        BoardAdviceKey = key;
        BoardAdviceText = text;
        BoardAdviceSticky = sticky;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = sticky ? BoardAdviceStyle.HintStay : BoardAdviceStyle.HintFast;
        BoardAdviceTicksRemaining = sticky ? int.MaxValue : BoardAdviceDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} text={text.Replace("\n", " ")} ticks={(sticky ? "stay" : BoardAdviceDurationTicks.ToString())} shown={BoardAdviceShownCount}");
    }

    public void ClearBoardAdvice()
    {
        BoardAdviceKey = string.Empty;
        BoardAdviceText = string.Empty;
        BoardAdviceTicksRemaining = 0;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = BoardAdviceStyle.HintFast;
    }

    /// <summary>v1.0.21 MessageWidget::SetLabel MESSAGE_STYLE_SLOT_MACHINE (750 ticks). The
    /// optional text is already localised/replaced (collect-sun's {SCORE}); empty translates key.</summary>
    public void ShowSlotMachineAdvice(string key, string? text = null)
    {
        if (string.IsNullOrEmpty(key)) return;
        BoardAdviceKey = key;
        BoardAdviceText = text ?? string.Empty;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = true;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = BoardAdviceStyle.SlotMachine;
        BoardAdviceTicksRemaining = SlotMachineAdviceDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} style=SLOT_MACHINE ticks={SlotMachineAdviceDurationTicks} shown={BoardAdviceShownCount}");
    }

    /// <summary>v1.0.21 SeedPacket::MouseDown slot packet hint: DisplayAdvice(...,
    /// MESSAGE_STYLE_HINT_TALL_FAST, ADVICE_NONE) — 500 ticks, tall y476 h100 band, no slot font.</summary>
    public void ShowBoardAdviceTallFast(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        BoardAdviceKey = key;
        BoardAdviceText = string.Empty;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = true;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = BoardAdviceStyle.HintTallUnlock;
        BoardAdviceTicksRemaining = BoardAdviceDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} style=HINT_TALL_FAST ticks={BoardAdviceDurationTicks} shown={BoardAdviceShownCount}");
    }

    /// <summary>v1.0.21 MessageWidget::SetLabel/Draw MESSAGE_STYLE_BIG_MIDDLE_FAST (1051
    /// MessageWidget.cpp 82-89, 285-286, 354-360): 500 ticks, band y300 h110, font
    /// HouseofTerror28 (CN advice face/scale), colour (253,245,173), 75-tick pulse min alpha
    /// 192. Used by LAST_STAND's opening ADVICE_SURVIVE_FLAGS and stage-clear
    /// SUCCESSFULLY_DEFENDED messages; text is already localized/replaced.</summary>
    public void ShowBoardAdviceBigMiddleFast(string key, string text)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text)) return;
        BoardAdviceKey = key;
        BoardAdviceText = text;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = true;
        BoardAdviceBigMiddle = true;
        _boardAdviceStyle = BoardAdviceStyle.BigMiddleFast;
        BoardAdviceTicksRemaining = BoardAdviceDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} text={text.Replace("\n", " ")} style=BIG_MIDDLE_FAST ticks={BoardAdviceDurationTicks} shown={BoardAdviceShownCount}");
    }

    /// <summary>v1.0.28 MessageWidget::SetLabel/Draw MESSAGE_STYLE_BIG_MIDDLE (1051
    /// MessageWidget.cpp 129-133, 285-286, 354-360): 1500 updates at 100 Hz = 15 s, band
    /// y300 h110, font HouseofTerror28 (CN advice face), colour (253,245,173), 75-tick pulse
    /// with min alpha 192. Used by the survival stage-clear ADVICE_MORE_ZOMBIES
    /// (Board::FadeOutLevel 1955, AdviceType::ADVICE_NONE). Text is already localized.</summary>
    public void ShowBoardAdviceBigMiddle(string key, string text)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(text)) return;
        BoardAdviceKey = key;
        BoardAdviceText = text;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = true;
        _boardAdviceStyle = BoardAdviceStyle.BigMiddle;
        BoardAdviceTicksRemaining = BoardAdviceBigMiddleDurationTicks;
        BoardAdviceShownCount++;
        GD.Print($"LEVEL board advice key={key} text={text.Replace("\n", " ")} style=BIG_MIDDLE ticks={BoardAdviceBigMiddleDurationTicks} shown={BoardAdviceShownCount}");
    }

    /// <summary>r118: original Board::MouseDownWithPlant advice branch (Board.cpp:3639-3768)
    /// restricted to the terrain/occupancy reasons that exist in this port. Returns the
    /// localized advice key for a failed planting attempt, or "" when the failure is an
    /// ordinary occupied/recharging/affordability miss (no advice in source).
    /// All decisions come from ActorPlacementDefinition data (requiresWater/isAquaticBase/
    /// onlyOnGround + the per-plant advice keys), never from a seed or actor id switch.</summary>
    public string PlantingAdviceKeyForSelected(int gridX, int gridY)
    {
        if (Phase != LevelPhase.Battle || _selectedCard < 0 || _selectedCard >= _battleCards.Count)
            return string.Empty;
        var card = _battleCards[_selectedCard];
        var adviceActorId = EffectivePlacementActorId(card);
        if (string.IsNullOrEmpty(adviceActorId) ||
            !Bridge.TryGetActorDefinition(adviceActorId, out var definition))
            return string.Empty;
        if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= Plan.Rows)
            return string.Empty;
        if (!IsPlantableTerrain(gridX, gridY) || HasCraterAt(gridX, gridY))
            return string.Empty;
        var placement = definition.Placement;
        var requiresWater = placement?.RequiresWater == true;
        var isBase = placement?.IsAquaticBase == true;
        var onlyGround = placement?.OnlyOnGround == true;
        var water = BoardGeometry.IsWaterRow(Plan.Terrain, gridY);
        var plantX = BoardGeometry.GridToPixelX(gridX);
        FindPlantsAtCell(plantX, gridY, out var underPlant, out var pumpkinPlant, out var normalPlant);
        if (water)
        {
            if (requiresWater || isBase)
                return string.Empty; // valid empty cell, or occupied -> PLANTING_NOT_HERE
            if (onlyGround)
                return string.IsNullOrEmpty(placement?.OnlyOnGroundAdviceKey)
                    ? "ADVICE_PLANT_NOT_ON_WATER" : placement!.OnlyOnGroundAdviceKey;
            // PLANTING_NOT_ON_WATER: non-aquatic on pool square without a LilyPad beneath.
            // r153: a pumpkin shell on a Cattail (a normal plant that hosts it without a
            // Lily Pad, CanPlantAt 2823-2829) is the only source exception.
            if (underPlant == null &&
                !(definition.HasComponent("pumpkin") && normalPlant is { } normalPlantAt &&
                  SnapshotDefinition(normalPlantAt)?.Placement?.HostsPumpkinWithoutLilypad == true))
                return "ADVICE_PLANT_NOT_ON_WATER";
            return string.Empty;
        }
        if (requiresWater || isBase)
            return string.IsNullOrEmpty(placement?.NotInWaterAdviceKey)
                ? "ADVICE_PLANT_NOT_ON_WATER" : placement!.NotInWaterAdviceKey;
        if (Plan.Terrain == TerrainKind.Roof)
        {
            // R52 Board.cpp 3720-3729/3761-3764: PlantingReason -> advice key. The first-time
            // adventure choice is derived from adventure state, not a level-id literal.
            var underDefinition = underPlant is { } up ? SnapshotDefinition(up) : null;
            var normalSnap = normalPlant;
            var roofState = new FlowerPotCellState
            {
                IsRoof = true,
                IsPool = false,
                IsDirt = BoardGeometry.PlantRowFor(Plan.Terrain, gridY) == PlantRowType.Dirt,
                HasNormalPlant = normalSnap is not null,
                HasPumpkinPlant = pumpkinPlant is not null,
                HasUnderPlant = underPlant is not null,
                HasFlyingPlant = false,
                UnderIsFlowerPot = underDefinition?.HasComponent("flowerPot") == true,
                UnderIsLilyPad = underDefinition?.Placement?.IsAquaticBase == true,
                UnderGrabbedByBungee = underPlant is { OnBungeeState: 1 },
                NormalIsAsleep = normalSnap is { Sleeping: true },
                NormalIsWaking = normalSnap is { WakeUpCounter: > 0 },
                NormalGrabbedByBungee = normalSnap is { OnBungeeState: 1 },
            };
            var roofTraits = new FlowerPotSeedTraits
            {
                IsFlowerPot = definition.HasComponent("flowerPot"),
                IsFlying = placement?.IsFlying == true || definition.PlantFlying,
                IsAquaticOnly = placement?.RequiresWater == true,
                IsSpikeweed = definition.HasComponent("spikeweed"),
                IsPumpkin = definition.HasComponent("pumpkin"),
            };
            var reason = FlowerPotRules.CanPlant(roofState, roofTraits);
            if (reason == PlantingReason.NeedsPot)
                // EN 1051 Board.cpp 3795-3804: NEED_POT1 only for IsFirstTimeAdventureMode() &&
                // mLevel == 41 (5-1, Definition.Index 41); challenge clones inherit type=adventure
                // but are not Adventure Mode, so they use the replay advice key.
                return IsFirstTimeAdventureMode && Definition.Index == 41
                    ? "ADVICE_PLANT_NEED_POT1" : "ADVICE_PLANT_NEED_POT2";
            if (reason == PlantingReason.NeedsGround) return "ADVICE_PLANTING_NEEDS_GROUND";
        }
        return string.Empty;
    }

    private bool CanPlant(int slot, int gridX, int gridY)
    {
        if (Phase != LevelPhase.Battle || slot < 0 || slot >= _battleCards.Count)
            return false;
        var card = _battleCards[slot];
        // A conveyor packet is free (aDrawCost=false): its pick-up/plant gate ignores sun and
        // recharge like SeedPacket::CanPickUp's HasConveyorBeltSeedBank() bypass.
        // v1.1.0 S25: Board::Plant (1051 3884) does NOT re-run SeedPacket::CanPickUp/MouseDown's
        // sun check; it charges TakeSunMoney(cost) itself (buzzer + abort on failure, handled in
        // TryPlant below). Dropping the r80 sun re-check here keeps the pickup-time sun gate
        // (SelectBattleCard / GetCardPickupResult) and makes an expired pending sun while the
        // card is held behave like the source: placement is valid, TakeSunMoney fails.
        if (!card.FromConveyor && (!card.Active || card.CooldownTicks > 0))
            return false;
        // R149 P49: Board::CanPlantAt receives GetSeedTypeInCursor -> mImitaterType for Imitater.
        return CanPlantSeedAt(EffectivePlacementActorId(card), gridX, gridY);
    }

    /// <summary>Generic Board::CanPlantAt predicate for a seed actor, shared by seed-bank cards
    /// and r141 usable seed packets (CURSOR_TYPE_PLANT_FROM_USABLE_COIN). Terrain, grave,
    /// crater, pot and two-layer occupancy rules are one implementation.</summary>
    private bool CanPlantSeedAt(string actorId, int gridX, int gridY)
    {
        if (Phase != LevelPhase.Battle || string.IsNullOrEmpty(actorId))
            return false;
        if (!Bridge.TryGetActorDefinition(actorId, out var actorDefinition))
            return false;
        // 1051 Challenge::CanPlantAt 2450-2500: FinalBoss (adventure 5-10 and the FINAL_BOSS
        // challenge) rejects the right two roof columns x>=8 before terrain/sun/occupancy.
        if (IsBossLevelActive && gridX >= 8)
            return false;
        // v1.0.21 Board::CanPlantAt 2714-2725 calls Challenge::CanPlantAt FIRST: Seeing Stars
        // outlined cells reject any seed other than STARFRUIT/LILY_PAD/PUMPKIN before terrain,
        // grave, occupancy or sun checks (PLANTING_NOT_ON_ART).
        if (SeeingStarsActive)
        {
            var artTarget = SeeingStarsRules.TargetSeedAt(gridX, gridY);
            if (artTarget is not null && !SeeingStarsRules.CanPlantOnTarget(actorDefinition.LegacyId))
                return false;
        }
        if (!IsPlantableTerrain(gridX, gridY))
            return false;
        // Generic Board::CanPlantAt grave rule: only cards whose actor data declares
        // placement.requiresGrave may go on a live gravestone; every other card is rejected
        // there. A grave-dependent card is rejected on empty cells. The grave itself is not
        // consumed here: the plant's own component clears it after its eat task completes.
        var hasGrave = HasGraveAt(gridX, gridY);
        var requiresGrave = actorDefinition.Placement?.RequiresGrave == true;
        if (requiresGrave != hasGrave)
            return false;
        // GOTY Board::CanPlantAt: GetCraterAt(theGridX,theGridY) -> PLANTING_NOT_ON_CRATER.
        if (HasCraterAt(gridX, gridY))
            return false;
        // Board.cpp 2791: GetScaryPotAt(gridX,gridY) -> PLANTING_NOT_HERE. A live pot blocks
        // planting even for the free usable seed packet (which comes from another pot).
        if (ScaryPotterHasPotAt(gridX, gridY))
            return false;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        // r153: Board::GetPlantsOnLawn four slots (under / pumpkin / normal). The seed
        // placement contract lives in the pure PlantPlacementRules data rule; a pumpkin shell
        // stacks on a normal plant (and an ordinary plant may be planted inside an empty
        // shell), a second pumpkin is rejected and Cob Cannon / Cattail flags come from data.
        var water = BoardGeometry.IsWaterRow(Plan.Terrain, gridY);
        FindPlantsAtCell(plantX, gridY, out var underPlant, out var pumpkinPlant, out var normalPlant);
        // R151 M4/F-05: Board.cpp 2882-2885 rejects planting over an under-slot plant whose
        // actual mSeedType is IMITATER (even though its classification came from the target).
        if (underPlant is { } underImitater && IsImitaterTemplateSnapshot(underImitater)) return false;
        var normalDefinition = normalPlant is { } normal ? SnapshotDefinition(normal) : null;
        // v1.1.3 V113-firstaid: 1051 Board::CanPlantAt 2882-2900/2952-2959. Purchased First Aid
        // accepts a damaged same-type normal (WALL_NUT/TALL_NUT) or pumpkin (PUMPKINSHELL) in
        // its own slot: mPlantHealth < mPlantMaxHealth * 2 / 3 and not GETTING_GRABBED_BY_BUNGEE.
        // The old plant is Die()d before AddPlant (3906-3918); only the replaced slot is treated
        // as free below, while terrain/water/roof flower-pot/other occupancy checks still run.
        var aidReplace = false;
        var aidReplacePumpkin = false;
        if (FirstAidPurchased)
            aidReplace = TryFirstAidReplaceTarget(plantX, gridY, actorDefinition.LegacyId, out _, out aidReplacePumpkin);
        // R148 P48 COB_CANNON: dual Kernel-pult combination on the clicked left cell and the
        // adjacent right column. Both must be KERNEL_PULT, same pot state, neither pumpkin.
        var partnerOffset = actorDefinition.Placement?.UpgradePartnerOffsetX ?? 0;
        if (partnerOffset != 0)
        {
            var partnerGridX = gridX + partnerOffset;
            if (partnerGridX < 0 || partnerGridX >= BoardGeometry.Columns) return false;
            FindPlantsAtCell(BoardGeometry.GridToPixelX(partnerGridX), gridY,
                out var partnerUnder, out var partnerPumpkin, out var partnerNormal);
            var partnerDefinition = partnerNormal is { } partner ? SnapshotDefinition(partner) : null;
            var leftPot = underPlant is { } leftUnder ? SnapshotDefinition(leftUnder).LegacyId : string.Empty;
            var rightPot = partnerUnder is { } rightUnder ? SnapshotDefinition(rightUnder).LegacyId : string.Empty;
            if (!CobCannonRules.CanUpgrade(
                    string.Equals(normalDefinition?.LegacyId, actorDefinition.Placement?.UpgradeFrom, StringComparison.OrdinalIgnoreCase),
                    string.Equals(partnerDefinition?.LegacyId, actorDefinition.Placement?.UpgradeFrom, StringComparison.OrdinalIgnoreCase),
                    pumpkinPlant != null, partnerPumpkin != null,
                    leftPot == "FLOWER_POT", rightPot == "FLOWER_POT"))
                return false;
        }
        // W5 M4: Coffee Bean (Plant::IsFlying / instant-coffee) is only usable on a sleeping
        // normal-position plant; while mWakeUpCounter>0 it is already waking and rejected.
        // R162 G04: source Board::CanPlantAt 2755-2769 RETURNS OK from this flying-seed
        // branch (it precedes the roof pot gate and the hasNormal upgrade reject). The old
        // fall-through reached PlantPlacementRules' hasNormal=false reject (and on the roof
        // a hard-coded NormalIsAsleep=false), so coffee could never be planted on any sleeping
        // target. Keep the sleeping-target gate and only require the flying slot to be free.
        if (actorDefinition.PlantFlying || actorDefinition.CoffeeBean is not null)
        {
            if (normalPlant is not { Sleeping: true, WakeUpCounter: 0 }) return false;
            // R162 G04 P2: Board.cpp 2762-2764 rejects a normal plant with
            // mOnBungeeState == GETTING_GRABBED_BY_BUNGEE as the coffee target.
            if (normalPlant.Value.OnBungeeState == BungeeComponent.GettingGrabbed) return false;
            return !HasFlyingPlantAt(plantX, gridY);
        }
        // W5 M1: the generic roof model (FlowerPotRules, M0) is selected by terrain only.
        // For every pre-W5 terrain the existing PlantPlacementRules call below is untouched.
        if (Plan.Terrain == TerrainKind.Roof)
        {
            // 1051 Board.cpp 2886: a normal Cob Cannon rejects a pumpkin shell (also on First Aid).
            if (aidReplace && aidReplacePumpkin && normalDefinition?.Placement?.BlocksPumpkin == true)
                return false;
            var underDefinition = underPlant is { } under ? SnapshotDefinition(under) : null;
            var state = new FlowerPotCellState
            {
                IsRoof = true,
                IsPool = false,
                IsDirt = BoardGeometry.PlantRowFor(Plan.Terrain, gridY) == PlantRowType.Dirt,
                HasNormalPlant = normalPlant is not null && !(aidReplace && !aidReplacePumpkin),
                HasPumpkinPlant = pumpkinPlant is not null && !(aidReplace && aidReplacePumpkin),
                HasUnderPlant = underPlant is not null,
                HasFlyingPlant = HasFlyingPlantAt(plantX, gridY),
                UnderIsFlowerPot = underDefinition?.HasComponent("flowerPot") == true,
                UnderIsLilyPad = underDefinition?.Placement?.IsAquaticBase == true,
                UnderGrabbedByBungee = underPlant is { OnBungeeState: 1 }, // Board.cpp 2777 GETTING_GRABBED
                NormalIsAsleep = normalPlant is { Sleeping: true },
                NormalIsWaking = normalPlant is { WakeUpCounter: > 0 },
                NormalGrabbedByBungee = normalPlant is { OnBungeeState: 1 },
                NormalIsUpgradeBase = normalDefinition is not null &&
                    !string.IsNullOrWhiteSpace(actorDefinition.Placement?.UpgradeFrom) &&
                    string.Equals(actorDefinition.Placement!.UpgradeFrom, normalDefinition.LegacyId,
                        StringComparison.OrdinalIgnoreCase),
            };
            var traits = new FlowerPotSeedTraits
            {
                IsFlowerPot = actorDefinition.HasComponent("flowerPot"),
                IsFlying = actorDefinition.Placement?.IsFlying == true || actorDefinition.PlantFlying,
                IsAquaticOnly = actorDefinition.Placement?.RequiresWater == true,
                IsSpikeweed = actorDefinition.HasComponent("spikeweed"),
                IsPumpkin = actorDefinition.HasComponent("pumpkin"),
                IsUpgrade = !string.IsNullOrWhiteSpace(actorDefinition.Placement?.UpgradeFrom),
            };
            return FlowerPotRules.CanPlant(state, traits) == PlantingReason.Ok;
        }
        return PlantPlacementRules.CanPlant(
            water,
            actorDefinition.Placement?.RequiresWater == true,
            actorDefinition.Placement?.IsAquaticBase == true,
            actorDefinition.Placement?.OnlyOnGround == true,
            actorDefinition.HasComponent("pumpkin"),
            underPlant != null,
            pumpkinPlant != null && !(aidReplace && aidReplacePumpkin),
            normalPlant != null && !(aidReplace && !aidReplacePumpkin),
            normalDefinition?.Placement?.BlocksPumpkin == true,
            normalDefinition?.Placement?.HostsPumpkinWithoutLilypad == true,
            actorDefinition.Placement?.UpgradeFrom ?? string.Empty,
            normalDefinition?.LegacyId ?? string.Empty,
            actorDefinition.Placement?.UpgradesUnderPlant == true,
            underPlant is { } underForPlacement ? SnapshotDefinition(underForPlacement).LegacyId : string.Empty);
    }

    /// <summary>v1.1.3 V113-firstaid: 1051 Board::CanPlantAt 2896-2900 (pumpkin slot) and
    /// 2952-2959 (normal slot): WALL_NUT/TALL_NUT/PUMPKINSHELL with STORE_ITEM_FIRSTAID
    /// purchased replace an existing same-type mSeedType plant when health < 2/3 max and it is
    /// not GETTING_GRABBED_BY_BUNGEE. After ImitaterMorph (Plant.cpp 4452) the planted target
    /// actor has mSeedType == target type, so normal and imitated copies compare by target type.</summary>
    private bool TryFirstAidReplaceTarget(float plantX, int gridY, string plantingLegacyId,
        out ActorSnapshot target, out bool pumpkinSlot)
    {
        target = default;
        pumpkinSlot = false;
        if (!FirstAidPurchased || !FirstAidRules.IsAidReplacementTarget(plantingLegacyId))
            return false;
        pumpkinSlot = FirstAidRules.IsPumpkin(plantingLegacyId);
        FindPlantsAtCell(plantX, gridY, out _, out var pumpkinPlant, out var normalPlant);
        var candidate = pumpkinSlot ? pumpkinPlant : normalPlant;
        if (candidate is not { } existing)
            return false;
        var existingLegacyId = SnapshotDefinition(existing)?.LegacyId;
        var maxHealth = (Bridge as ActorSceneBridge)?.TryGetActorState(existing.Handle)?.MaxHealth ?? 0;
        if (!FirstAidRules.CanReplace(FirstAidPurchased, plantingLegacyId, existingLegacyId,
                existing.Health, maxHealth, existing.OnBungeeState == BungeeComponent.GettingGrabbed))
            return false;
        target = existing;
        return true;
    }

    /// <summary>v1.1.3 V113-firstaid: 1051 Board::UpdateCursor 3258-3267 (WALLNUT/TALLNUT) and
    /// the analogous 3269-3279 PUMPKINSHELL branch: holding the effective seed (Imitater -> the
    /// copied target type) highlights the replaceable same-type plant when CanPlantAt()==OK.</summary>
    public int FirstAidHoverHandle(BattleCardState card, int gridX, int gridY) =>
        FirstAidHoverHandle(EffectivePlacementActorId(card), gridX, gridY);

    public int FirstAidHoverHandle(string plantingActorId, int gridX, int gridY)
    {
        if (Phase != LevelPhase.Battle || string.IsNullOrEmpty(plantingActorId)) return 0;
        if (!Bridge.TryGetActorDefinition(plantingActorId, out var actorDefinition)) return 0;
        if (!IsPlantableTerrain(gridX, gridY)) return 0;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        if (!TryFirstAidReplaceTarget(plantX, gridY, actorDefinition.LegacyId, out var target, out _))
            return 0;
        return CanPlantSeedAt(plantingActorId, gridX, gridY) ? target.Handle : 0;
    }

    public bool TryPlant(int slot, int gridX, int gridY)
    {
        if (!CanPlant(slot, gridX, gridY))
            return false;
        var card = _battleCards[slot];
        // v1.1.0 S25: Board::Plant 3884 charges TakeSunMoney(GetCurrentPlantCost(plantingSeed))
        // BEFORE any upgrade replacement or AddPlant. TakeSunMoney 8690-8707 succeeds iff
        // cost <= mSunMoney + CountSunBeingCollected() (= SpendableSun) and otherwise plays
        // SOUND_BUZZER and aborts the planting (no spawn, no deduction, card stays in cursor).
        var plantingCost = GetPlantingCost(card);
        if (SpendableSun < plantingCost)
        {
            // Board::TakeSunMoney 8690-8701: PlaySample(SOUND_BUZZER) + mOutOfMoneyCounter = 70.
            _outOfMoneyCounter = 70;
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f);
            GD.Print($"LEVEL planting rejected not-enough-sun card={card.SeedId} target={card.ImitaterTargetId} " +
                     $"plantingCost={plantingCost} sun={_battleSun} spendable={SpendableSun}");
            return false;
        }

        var plantX = BoardGeometry.GridToPixelX(gridX);
        // R149 P49: placement/upgrade/target rules are read from the copied target definition;
        // the actual spawn below is still card.ActorId (P_49 Imitater template).
        var placementActorId = EffectivePlacementActorId(card);
        Bridge.TryGetActorDefinition(placementActorId, out var plantedDefinition);
        Bridge.TryGetActorDefinition(card.ActorId, out var spawnedDefinition);
        var imitaterTargetId = string.Equals(card.SeedId, "IMITATER", StringComparison.OrdinalIgnoreCase)
            ? card.ImitaterTargetId : string.Empty;
        var plantedIsBase = plantedDefinition?.Placement?.IsAquaticBase == true ||
                            plantedDefinition?.HasComponent("flowerPot") == true;
        // R146 P0 generic upgrade replacement: CanPlantAt already verified the matching
        // placement.upgradeFrom. Source Board::Planting runs normal.Die() BEFORE AddPlant;
        // apply the same immediate shovel-style removal (no loot/sun/score), then spawn the
        // upgraded actor on the same cell. Gloom inherits Fume's asleep/wake state below.
        // Special Cattail (LilyPad) and Cob (two Kernel-pults) placements stay out of P0.
        ActorSnapshot? upgradeBase = null;
        ActorSnapshot? upgradePartner = null;
        var partnerGridOffset = plantedDefinition?.Placement?.UpgradePartnerOffsetX ?? 0;
        var upgradeFrom = plantedDefinition?.Placement?.UpgradeFrom ?? string.Empty;
        if (upgradeFrom.Length > 0)
        {
            ActorSnapshot? candidate;
            if (plantedDefinition?.Placement?.UpgradesUnderPlant == true)
                FindPlantsAtCell(plantX, gridY, out candidate, out _, out _);
            else
            {
                FindPlantsAtCell(plantX, gridY, out _, out _, out candidate);
            }
            if (candidate is { } oldPlant &&
                string.Equals(SnapshotDefinition(oldPlant).LegacyId, upgradeFrom, StringComparison.OrdinalIgnoreCase))
                upgradeBase = oldPlant;
            if (partnerGridOffset != 0 && upgradeBase is not null)
            {
                var partnerPixelX = BoardGeometry.GridToPixelX(gridX + partnerGridOffset);
                FindPlantsAtCell(partnerPixelX, gridY, out _, out _, out upgradePartner);
            }
            if (upgradeBase is { } replacing && Bridge is IActorCombatBridge upgradeCombat)
            {
                // R147 Cattail consumes the LilyPad in the same immediate pre-Spawn Die path;
                // the pool cell keeps its normal Cattail afterwards (pumpkin slot untouched).
                upgradeCombat.ApplyDamageToActor(replacing.Handle, 1_000_000, DamageKind.Shovel);
                // R148 COB_CANNON consumes BOTH Kernel-pults; their under-pots stay alive.
                if (upgradePartner is { } partnerReplacing && partnerReplacing.Handle != replacing.Handle)
                    upgradeCombat.ApplyDamageToActor(partnerReplacing.Handle, 1_000_000, DamageKind.Shovel);
                GD.Print($"LEVEL upgrade replace old={replacing.ActorId} handle={replacing.Handle} new={card.ActorId} from={upgradeFrom}" + (upgradePartner is { } pr ? $" partner={pr.ActorId} handle={pr.Handle}" : ""));
            }
        }
        // v1.1.3 V113-firstaid: 1051 Board::Planting 3906-3918: WALL_NUT/TALL_NUT (normal slot)
        // and PUMPKINSHELL (pumpkin slot) Die the damaged same-type old plant BEFORE AddPlant.
        // The new plant spawns at full health; sun/card/cooldown are still spent exactly once below.
        if (TryFirstAidReplaceTarget(plantX, gridY, plantedDefinition?.LegacyId ?? string.Empty,
                out var aidReplaced, out _) && Bridge is IActorCombatBridge aidCombat)
        {
            aidCombat.ApplyDamageToActor(aidReplaced.Handle, 1_000_000, DamageKind.Shovel);
            GD.Print($"LEVEL firstaid replace old={aidReplaced.ActorId} handle={aidReplaced.Handle} " +
                     $"new={card.ActorId} target={card.ImitaterTargetId} grid=({gridX},{gridY})");
        }
        // r60: original PlantInitialize mPos=(GridToPixelX, GridToPixelY) with mY=rowY.
        // PlantDrawHeightOffset is presentation-only (ActorSprite), not part of State.Y.
        // Source PlantInitialize mPos = (GridToPixelX(theGridX), GridToPixelY(theGridX,theRow)).
        // Only Roof's GridToPixelY depends on the column (x<5 slope, Board.cpp 8973-9001);
        // the old constant column-0 call put every roof plant on col0's slope height.
        var rowY = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain);
        // Board::DoPlantingEffects (PvZ-Portable Board.cpp:2055-2096): a pool square plays
        // FOLEY_PLANT_WATER (52) whether the top plant or a LilyPad base is placed; land and
        // flying plants keep FOLEY_PLANT (7).  The check is terrain/grid based, never level id.
        var plantedInPool = BoardGeometry.IsWaterRow(Plan.Terrain, gridY);
        var handle = Bridge.Spawn(new ActorSpawnRequest(card.ActorId, plantX, rowY, gridY,
            true, false, string.Empty, Array.Empty<string>(), ImitaterTargetId: imitaterTargetId,
            IsImitaterCopy: false));
        if (handle.Id == 0)
            return false;
        if (upgradeBase is { } inherited && plantedDefinition?.Placement?.InheritSleepOnUpgrade == true &&
            Bridge is ActorSceneBridge liveBridge && liveBridge.TryGetActorState(handle.Id) is { } newState)
        {
            // Plant::Planting 3819-3823 / 3877-3885: only Gloom inherits its base's sleep state;
            // setting these before the next presentation sync also preserves wakeUpCounter for
            // the existing AwakeChewImmune / wake-up pipeline.
            newState.Sleeping = inherited.Sleeping;
            newState.WakeUpCounter = inherited.WakeUpCounter;
        }

        _plantHandles.Add(handle);
        _battleSun -= plantingCost; // v1.1.0 S25: planting-seed cost (imitater -> copied target, Endless accelerated)
        card.CooldownTicks = card.RechargeTicks;
        // v1.0.21 SeedPacket::WasPlanted 867-872: in LAST_STAND preparation (challenge state != 
        // ONSLAUGHT) a used packet is immediately active again and does NOT enter recharge.
        if (IsLastStandMode && !_lastStandOnslaught)
            card.CooldownTicks = 0;
        _selectedCard = -1;
        _plantsPlaced++;
        Audio.PlayCue(plantedInPool ? "plant_water" : "plant_placed");
        LogResumeAction("plant", a: slot, b: gridX, c: gridY);
        // Board::AddPlant -> DoPlantingEffects (GOTY reference Board.cpp L2055-2096;
        // decoded compiled/particles/Planting.xml). Day-land, non-flying plant:
        // GridToPixelX(grid)+41 / GridToPixelY(grid)+74 on RENDER_LAYER_TOP.
        if (plantedInPool)
        {
            // Board::DoPlantingEffects pool branch: PARTICLE_PLANTING_POOL at grid+(41,74),
            // LilyPad payload +15 more (GOTY Board.cpp:2055-2096).
            SpawnPoolPlantingParticle(BoardGeometry.GridToPixelX(gridX) + 41f,
                BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 74f + (plantedIsBase ? 15f : 0f), gridY);
        }
        else
        {
            _plantingParticles.Spawn(BoardGeometry.GridToPixelX(gridX) + 41f,
                BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 74f, gridY);
        }
        if (card.FromConveyor)
            _conveyor?.OnCardUsed(slot);
        // Board::Planting 3892-3918: Column Like You See 'Em repeats a successful planting in
        // every other row of the same column that passes the same CanPlantAt predicate (one sun
        // cost, one card use); WALL_NUT/TALL_NUT and PUMPKIN replace their same-kind normal slot.
        ApplyColumnLikePlanting(card, gridX, gridY, placementActorId, imitaterTargetId);
        // v1.1.3 V113-02: 1051 Board::Plant 3857-3879 clears only the 23 planting-hint AdviceTypes
        // (ClearAdvice 1999-2006 clears only when the requested type equals the displayed
        // mHelpIndex; the survival stage-clear ADVICE_MORE_ZOMBIES message is AdviceType NONE and
        // is NOT cleared by planting). Only clear when the current advice is such a hint; never
        // wipe unrelated board advice (e.g. survival BIG_MIDDLE / tutorial messages are left to
        // their own source rules).
        if (IsPlantingHintAdviceKey(BoardAdviceKey))
            ClearBoardAdvice();
        OnTutorialPlantPlaced(card.SeedId);
        // v1.0.21 Board::AddPlant -> Challenge::PlantAdded 2184-2196 (Seeing Stars only).
        OnSeeingStarsPlantPlaced(gridX, gridY, card.SeedId);
        GD.Print($"LEVEL plant id={card.ActorId} slot={slot} grid=({gridX},{gridY}) sunLeft={_battleSun} " +
                 $"plantsPlaced={_plantsPlaced}");
        return true;
    }

    private ActorSnapshot? FindPlantSnapshotAt(float plantX, int row)
    {
        FindPlantsAtCell(plantX, row, out var underPlant, out var pumpkinPlant, out var normalPlant);
        return normalPlant ?? pumpkinPlant ?? underPlant;
    }

    /// <summary>r153: the live plants of one board cell in the original Board::GetPlantsOnLawn
    /// slots. IsBasePlant (placement.isAquaticBase) is the under slot, IsPumpkinPlant (pumpkin
    /// component) the pumpkin slot; every other plant is the normal slot. The flying slot
    /// (Plant::IsFlying = Instant Coffee only) is skipped here and tested by HasFlyingPlantAt.</summary>
    private void FindPlantsAtCell(float plantX, int row, out ActorSnapshot? underPlant,
        out ActorSnapshot? pumpkinPlant, out ActorSnapshot? normalPlant)
    {
        underPlant = null;
        pumpkinPlant = null;
        normalPlant = null;
        if (Bridge is not IActorCombatBridge combat)
            return;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row ||
                snapshot.OnBungeeState == BungeeComponent.RisingWithBungee)
                continue;
            // R162 G04 P2: Plant::NotOnGround also skips mSquished plants while their
            // 500-tick squish tail is still IsAlive (Board.cpp 2208-2211).
            if (Bridge is ActorSceneBridge squishScene && squishScene.TryGetActorState(snapshot.Handle) is { Squished: true })
                continue;
            var dx = MathF.Abs(snapshot.X - plantX);
            var coveredByCob = dx >= 30f && snapshot.X < plantX && dx <= 130f &&
                               SnapshotDefinition(snapshot) is { } snapDef && snapDef.HasComponent("cobCannon");
            if (dx >= 30f && !coveredByCob)
                continue;
            // R162 G04: a flying coffee bean on a sleeping target is its own GetPlantsOnLawn
            // slot, never that cell's normal plant.
            if (SnapshotDefinition(snapshot) is { PlantFlying: true }) continue;
            if (snapshot.IsPumpkinPlant)
                pumpkinPlant ??= snapshot;
            else if (snapshot.IsBasePlant)
                underPlant ??= snapshot;
            else
                normalPlant ??= snapshot;
        }
    }

    /// <summary>R162 G04: Board::GetPlantsOnLawn flying slot (Plant::IsFlying = Instant Coffee):
    /// true when a live flying plant already occupies the cell. Board.cpp 2208-2211 first skips
    /// NotOnGround plants (mDead / mSquished / OnBungeeState == RISING_WITH_BUNGEE), so a
    /// coffee bean being lifted by a Bungee or in its squished tail frees the slot.</summary>
    private bool HasFlyingPlantAt(float plantX, int row)
    {
        if (Bridge is not IActorCombatBridge combat)
            return false;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row) continue;
            // Plant::NotOnGround: SQUISHED and RISING_WITH_BUNGEE are excluded.
            if (snapshot.OnBungeeState == BungeeComponent.RisingWithBungee) continue;
            if (Bridge is ActorSceneBridge flyingScene && flyingScene.TryGetActorState(snapshot.Handle) is { Squished: true }) continue;
            if (SnapshotDefinition(snapshot) is not { PlantFlying: true }) continue;
            if (MathF.Abs(snapshot.X - plantX) >= 30f) continue;
            return true;
        }
        return false;
    }

    /// <summary>r153: snapshot -> actor definition lookup (ActorSnapshot has no Definition).</summary>
    private ActorDefinition? SnapshotDefinition(ActorSnapshot snapshot) =>
        Bridge.TryGetActorDefinition(snapshot.ActorId, out var definition) ? definition : null;

    /// <summary>R151 M4: still the original P49 template (not a morphed target copy). Its
    /// snapshot layer classification is target-based, but IsUpgradableTo sees mSeedType
    /// IMITATER and under-slot planting is rejected by Board.cpp 2882-2885.</summary>
    private bool IsImitaterTemplateSnapshot(ActorSnapshot snapshot)
    {
        if (!snapshot.IsPlant || Bridge is not ActorSceneBridge scene) return false;
        var state = scene.TryGetActorState(snapshot.Handle);
        return state != null && !state.IsImitaterCopy && !string.IsNullOrEmpty(state.ImitaterTargetId) &&
               state.GetComponent<ImitaterComponent>() != null;
    }

    // v1.0.23: the old four-state 1-1 stub (OnPlantPlaced) is replaced by the original
    // data-driven 1-1 states 1-4 / 1-2 states 5-8 in LevelRuntime.Tutorial.cs.
    private void OnPlantPlaced() => DaveOnBattlePlantPlaced();

    /// <summary>
    /// Coin::MouseHitTest eligibility + v1.0.10 size-following collection range. 1051 PC
    /// Coin::MouseHitTest (reference Coin.cpp:1413-1459) uses mPos/mWidth(60) plus extra 15
    /// only for COIN_SUN; the project keeps its simpler 34 px circle centre baseline at 25
    /// value but scales that disc by the token's CURRENT displayed mScale (sun.Scale). A
    /// growing FROM_PLANT sun therefore grows its clickable area with its sprite, 15 value
    /// shrinks to 17 px, and the capped 50/75/100+ large suns reach 51 px (34*1.5, v1.0.12)
    /// instead of the previous fixed 34 px under-hit. Shared with r72 topmost-coin resolution.
    /// </summary>
    private bool SunHitTest(in SunToken sun, Vector2 position)
    {
        if (sun.Collected || sun.FadeTicks > 0)
            return false;
        return SunCoinRules.SunHitContains(sun.X, sun.Y, sun.Scale, position.X, position.Y);
    }

    /// <summary>点击阳光：只加阳光，不生成 +25 文本/粒子（用户 bug 约束）。</summary>
    /// r72: Board::MouseHitTest uses &gt;= over mCoins, so an equal render-order tie goes to the
    /// later-created (topmost) coin. Scan suns newest-first as well.
    public bool CollectSunAt(Vector2 position)
    {
        for (var i = _suns.Count - 1; i >= 0; i--)
        {
            var sun = _suns[i];
            if (!SunHitTest(in sun, position))
                continue;
            // Coin::UpdateCollected: fly to (15,0); AddSunMoney only after distance < 8.
            _suns[i] = sun with { Collected = true };
            // User requirement: the pickup sound must fire at the mouse click, not after
            // the flight; the sun value is still added only when the flight completes.
            Audio.PlayCue("sun_collected");
            LogResumeAction("sun", x: position.X, y: position.Y);
            return true;
        }
        return false;
    }

    /// <summary>Static grounded sun for tests/demo hooks; X/Y are the Sun reanim centre.</summary>
    public void SpawnSun(int value, float worldX, float worldY)
    {
        value = EffectiveSunValue(value);
        // A full (non-produced) sun is drawn at its value's GetSunScale equivalent (25 -> 1).
        var sun = new SunToken(_nextSunId++, worldX, worldY, worldY, 0f, value, 0, false, false,
            0f, SunCoinRules.SunScaleForValue(value), FromPlant: false, Grounded: true, FadeTicks: 0,
            DrawOrder: NextCoinDrawOrder());
        _suns.Add(AutoCollectSunIfEnabled(sun));
    }

    /// <summary>IActorSceneHost: a freshly produced Coin with FROM_PLANT pop already rolled.
    /// <paramref name="startScale"/> is the pre-value-ratio CoinInitialize mScale (0.4): the
    /// token's stored mScale is startScale * SunScaleForValue(value), mirroring the original
    /// "set 0.4 then multiply GetSunScale" order (15 -> .2, 25 -> .4, 50/75/100+ -> .6 after v1.0.12 1.5 anchor).</summary>
    public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY,
        float groundY, float startScale)
    {
        // r109 Big Sun: 15 -> 25 (Sun-shroom small sun) / every other value x2 (SunValueRules).
        // initialScale is derived from the effective value, exactly like the original 0.4 *
        // GetSunScale(value) order for a normal 25-value sun.
        value = EffectiveSunValue(value);
        var initialScale = startScale * SunCoinRules.SunScaleForValue(value);
        var sun = new SunToken(_nextSunId++, centerX, centerY, groundY, velocityY, value, 0,
            Falling: false, Collected: false, VelocityX: velocityX, Scale: initialScale,
            FromPlant: true, Grounded: false, FadeTicks: 0, DrawOrder: NextCoinDrawOrder());
        _suns.Add(AutoCollectSunIfEnabled(sun));
        GD.Print($"LEVEL plant sun spawn value={value} x={centerX:F1} y={centerY:F1} " +
                 $"vel=({velocityX:F3},{velocityY:F3}) groundY={groundY:F1} scale={initialScale:F3}");
    }
}
