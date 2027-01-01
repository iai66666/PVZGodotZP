using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.8 v118-coin fixed-seed gate: `--level=<id> --start-phase=battle --selftest-coin`.
/// Every trial reseeds the real board Mt19937 (LevelRuntime.SetRngSeedForTest) and predicts the
/// first Rand(30000) (and LittleTrouble's leading Rand(4)) with an independent shadow
/// Mt19937(seed); the real production DropLootPiece / Zombie-&gt;DropLoot entry is then called and
/// its LastCoinDropHit / LastCoinDropOutcome / counters are compared with the CN_V2 1.0.0.1051
/// rules (0x41CDB0 / 0x530170). No fake data and no level-id branches in production code.
/// </summary>
public partial class LevelScene
{
    private const int CoinV118Trials = 1200;
    private const int CoinV118ColumnTrials = 3000;

    private void RunCoinDropV118SelfTest()
    {
        GD.Print($"LEVEL COIN SELFTEST begin level={_definition.Id} index={_definition.Index} phase={_runtime.Phase} " +
                 $"adventure={_runtime.IsAdventureMode} firstTime={_runtime.IsFirstTimeAdventureMode} " +
                 $"minigame={_runtime.IsMiniGameMode} survival={_runtime.IsSurvivalMode} " +
                 $"wnb={_runtime.WallnutBowlingActive} whack={_runtime.WhackAZombieActive} little={_runtime.LittleTroubleActive} " +
                 $"column={_runtime.ColumnLikeActive} iz={_runtime.IZombieActive} " +
                 $"coinDropEnabled={_definition.CoinDropEnabled} canDrop={_runtime.CanDropLoot} sun={_runtime.Sun} " +
                 $"wallet={_runtime.WalletCoins} upgrades={_runtime.PacketUpgrades} cliSeed={_seed}");
        if (_runtime.Phase == LevelPhase.Chooser)
        {
            // Levels with a seed chooser (e.g. MG-SEEING_STARS) can still be in Chooser even with
            // --start-phase=battle. Confirm the default pool/required count exactly like a player.
            var pool = _runtime.ChooserPoolSeedIds;
            var need = _runtime.ChooserRequiredCount;
            var pick = new List<string>();
            for (var i = 0; i < pool.Count && pick.Count < need; i++)
                pick.Add(pool[i]);
            _runtime.ConfirmChooser(pick, string.Empty);
        }
        if (_runtime.Phase != LevelPhase.Battle)
            _runtime.SeekTo(_runtime.BattleStartTick + 5);
        if (_runtime.Phase != LevelPhase.Battle)
        {
            Check("v118 coin selftest starts in Battle phase (pass --start-phase=battle)", false);
            FinishCoinDropV118SelfTest();
            return;
        }

        RunCoinV118PureRuleChecks();

        var id = _definition.Id;
        if (string.Equals(id, "2-1", StringComparison.OrdinalIgnoreCase))
            RunCoinV118FirstCoinSuite();
        else if (string.Equals(id, MiniGameCatalog.WallnutBowlingLevelId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(id, MiniGameCatalog.WallnutBowling2LevelId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(id, "1-5", StringComparison.OrdinalIgnoreCase))
            RunCoinV118WallnutBowlingSuite();
        else if (string.Equals(id, "MG-COLUMN_AS_YOU_SEE_EM", StringComparison.OrdinalIgnoreCase))
            RunCoinV118ColumnSuite();
        else if (string.Equals(id, MiniGameCatalog.WhackAZombieLevelId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(id, "2-5", StringComparison.OrdinalIgnoreCase))
            RunCoinV118WhackSuite();
        else if (string.Equals(id, MiniGameCatalog.LittleTroubleLevelId, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(id, "3-5", StringComparison.OrdinalIgnoreCase))
            RunCoinV118LittleTroubleSuite();
        else if (_runtime.IZombieActive)
            RunCoinV118IZombieSuite();
        else if (_runtime.MiniGameTotalTrophiesBeforeAtStart == 47 && _runtime.CanSpawnChallengeAwardForTest)
            RunCoinV118Challenge48Suite();
        else
            RunCoinV118NormalSuite();

        FinishCoinDropV118SelfTest();
    }

    private void FinishCoinDropV118SelfTest()
    {
        GD.Print($"LEVEL COIN SELFTEST done level={_definition.Id} passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    /// <summary>Pure CN_V2 rule boundaries, independent of the level: threshold bands, Whack window
    /// inclusivity for every sun band, the >70 total-spawned-waves cutoff, WNB money suppression
    /// and the first-time 2-1 slot-cost cap.</summary>
    private void RunCoinV118PureRuleChecks()
    {
        Check("CN_V2 thresholds (C=D=0, no upgrade): 0..249 gold, 250..2499 silver, 2500 none",
            CoinV118Rule(1, 0) == CoinDropOutcome.Gold && CoinV118Rule(1, 249) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 250) == CoinDropOutcome.Silver && CoinV118Rule(1, 2499) == CoinDropOutcome.Silver &&
            CoinV118Rule(1, 2500) == CoinDropOutcome.None);
        Check("CN_V2 C/D/14/250/2500 bands: <C present, <C+D chocolate, <C+D+14 gold(no upgrade)/diamond(upgrade>=1), <C+D+250 gold, <C+D+2500 silver",
            CoinV118Rule(1, 11, potted: 12, chocolate: 48) == CoinDropOutcome.PresentPlant &&
            CoinV118Rule(1, 12, potted: 12, chocolate: 48) == CoinDropOutcome.Chocolate &&
            CoinV118Rule(1, 47, potted: 12, chocolate: 48) == CoinDropOutcome.Chocolate &&
            CoinV118Rule(1, 48, potted: 12, chocolate: 48) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 48, packet: 1, potted: 12, chocolate: 48) == CoinDropOutcome.Diamond &&
            CoinV118Rule(1, 61, packet: 1, potted: 12, chocolate: 48) == CoinDropOutcome.Diamond &&
            CoinV118Rule(1, 62, packet: 1, potted: 12, chocolate: 48) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 297, potted: 12, chocolate: 48) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 298, potted: 12, chocolate: 48) == CoinDropOutcome.Silver &&
            CoinV118Rule(1, 2547, potted: 12, chocolate: 48) == CoinDropOutcome.Silver &&
            CoinV118Rule(1, 2548, potted: 12, chocolate: 48) == CoinDropOutcome.None);
        Check("CN_V2 Whack sun window is inclusive at both ends and scales with theDropFactor",
            CoinV118Rule(1, 2500, whack: true) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 5000, whack: true) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 2499, whack: true) != CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 5001, whack: true) != CoinDropOutcome.SunBurst &&
            CoinV118Rule(2, 5000, whack: true) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(2, 10000, whack: true) == CoinDropOutcome.SunBurst);
        Check("CN_V2 Whack upper bound follows mSunMoney: >0 5000, >200 3700, >350 3100, >500 2800",
            CoinRules.WhackSunChanceMax(200) == 5000 && CoinRules.WhackSunChanceMax(201) == 3700 &&
            CoinRules.WhackSunChanceMax(350) == 3700 && CoinRules.WhackSunChanceMax(351) == 3100 &&
            CoinRules.WhackSunChanceMax(500) == 3100 && CoinRules.WhackSunChanceMax(501) == 2800 &&
            CoinV118Rule(1, 3700, whack: true, sun: 201) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 3701, whack: true, sun: 201) != CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 3100, whack: true, sun: 351) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 3101, whack: true, sun: 351) != CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 2800, whack: true, sun: 501) == CoinDropOutcome.SunBurst &&
            CoinV118Rule(1, 2801, whack: true, sun: 501) != CoinDropOutcome.SunBurst);
        Check("CN_V2 mTotalSpawnedWaves > 70 ends normal loot; Whack's sun window is checked before that cutoff",
            CoinV118Rule(1, 0, total: 70) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 0, total: 71) == CoinDropOutcome.None &&
            CoinV118Rule(1, 2500, total: 71, whack: true) == CoinDropOutcome.SunBurst);
        Check("CN_V2 WNB suppresses only money outcomes (silver/gold/diamond); SunBurst is not money",
            CoinV118Rule(1, 0, wnb: true) == CoinDropOutcome.None &&
            CoinV118Rule(1, 250, wnb: true) == CoinDropOutcome.None &&
            CoinV118Rule(1, 2500, whack: true, wnb: true) == CoinDropOutcome.SunBurst);
        Check("CN_V2 first-time 2-1 slot-cost cap: candidate + 5*unusedMowers + wallet + collecting >= next price -> none",
            CoinV118Rule(1, 250, cap: true, wallet: 40, mowers: 5) == CoinDropOutcome.Silver &&
            CoinV118Rule(1, 250, cap: true, wallet: 50, mowers: 5) == CoinDropOutcome.None &&
            CoinV118Rule(1, 0, cap: true, wallet: 40, mowers: 5) == CoinDropOutcome.Gold &&
            CoinV118Rule(1, 0, cap: true, wallet: 45, mowers: 5) == CoinDropOutcome.None &&
           CoinV118Rule(1, 250, cap: true, wallet: 50, mowers: 5, next: 0) == CoinDropOutcome.Silver);
        Check("CN_V2 1051 mini-game clear award: Zombie::TrySpawnLevelAward 7174-7187 / Challenge::SpawnLevelAward 2259-2261 -> replay=COIN_AWARD_MONEY_BAG, first clear=COIN_TROPHY, 48th trophy=COIN_AWARD_GOLD_SUNFLOWER at both award entries (Zombie::TrySpawnLevelAward / Challenge::SpawnLevelAward)",
            MiniGameChallengeRules.SelectAwardKind(true, 0) == MiniGameChallengeRules.MoneyBag &&
            MiniGameChallengeRules.SelectAwardKind(false, 0) == MiniGameChallengeRules.Trophy &&
            MiniGameChallengeRules.SelectAwardKind(false, 47) == MiniGameChallengeRules.GoldSunflower &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(true) == MiniGameChallengeRules.MoneyBag &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false) == MiniGameChallengeRules.Trophy);
        Check("COIN_AWARD_MONEY_BAG = 5 gold (25 internal) and COIN_TROPHY = 1 diamond (100 internal); money_bag reward data carries the moneybag texture",
            CoinRules.GetCoinValue(CoinKind.Gold) * 5 == 25 && CoinRules.GetCoinValue(CoinKind.Diamond) == 100 &&
            MiniGameChallengeRules.BuildAwardReward("money_bag").EffectiveKind == "money_bag" &&
            MiniGameChallengeRules.BuildAwardReward("money_bag").HasDrop &&
            MiniGameChallengeRules.BuildAwardReward("money_bag").EffectiveDropTexture == "moneybag_hi_res.png");
        Check("CN_V2 Challenge::SpawnLevelAward 0x424B13..0x424B42: 47 trophies before -> physical COIN_AWARD_GOLD_SUNFLOWER; 46/48/49 -> trophy; replay -> money bag",
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false, 46) == MiniGameChallengeRules.Trophy &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false, 47) == MiniGameChallengeRules.GoldSunflower &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false, 48) == MiniGameChallengeRules.Trophy &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false, 49) == MiniGameChallengeRules.Trophy &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(true, 47) == MiniGameChallengeRules.MoneyBag &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false, 0) == MiniGameChallengeRules.Trophy);
        Check("CN_V2 COIN_AWARD_GOLD_SUNFLOWER collection fans out 5 diamonds (500 internal); the gold sunflower reward data has a physical drop",
            CoinRules.GetCoinValue(CoinKind.Diamond) * 5 == 500 &&
            MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.GoldSunflower).EffectiveKind == "gold_sunflower" &&
            MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.GoldSunflower).HasDrop);
    }

    private static CoinDropOutcome CoinV118Rule(int factor, int hit, int packet = 0, int sun = 0,
        bool whack = false, int total = 0, int potted = 0, int chocolate = 0, bool wnb = false,
        bool cap = false, int wallet = 0, int collected = 0, int mowers = 0, int next = 75)
    {
        var request = new CoinDropRequest(factor, hit, packet, sun, whack, total, potted, chocolate,
            wnb, cap, wallet, collected, mowers, next);
        return CoinRules.ResolveDropLootPiece(in request);
    }

    /// <summary>One production RequestLootPiece classification request built from the live runtime
    /// state (mode flags, Zen C/D windows, actual sun). ApplyUpgradeCostCap is false here; the
    /// first-time 2-1 cap is exercised by its own suite.</summary>
    private CoinDropOutcome CoinV118Classify(int hit, int factor, int presentChance, int chocolateChance)
    {
        var request = new CoinDropRequest(
            DropFactor: factor,
            DropHit: hit,
            PacketUpgrades: _runtime.PacketUpgrades,
            SunMoney: _runtime.Sun,
            WhackAZombie: _runtime.WhackAZombieActive,
            TotalSpawnedWaves: _runtime.WhackAZombieActive ? 0 : _runtime.TotalSpawnedWaves,
            PottedPlantChance: presentChance,
            ChocolateChance: chocolateChance,
            WallnutBowling: _runtime.WallnutBowlingActive,
            ApplyUpgradeCostCap: false,
            WalletCoins: _runtime.WalletCoins,
            CoinsBeingCollected: 0,
            UnusedMowers: 0,
            NextUpgradeCost: CoinRules.GetPacketUpgradeCost(_runtime.PacketUpgrades));
        return CoinRules.ResolveDropLootPiece(in request);
    }

    /// <summary>One direct DropLootPiece call to read the live Zen C/D windows and clear the
    /// mDroppedFirstCoin flag left by that probe roll.</summary>
    private (int Present, int Chocolate) CoinV118WarmUp()
    {
        _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
        var zen = _runtime.LastZenDropChances;
        GD.Print($"LEVEL COIN SELFTEST warmup zenC={zen.PresentChance} zenCplusD={zen.ChocolateChance} " +
                 $"lastOutcome={_runtime.LastCoinDropOutcome} lastHit={_runtime.LastCoinDropHit}");
        _runtime.SetDroppedFirstCoinForTest(false);
        return (zen.PresentChance, zen.ChocolateChance);
    }

    private static uint CoinV118FindSeed(Func<int, bool> match, out int hit)
    {
        for (uint seed = 1; seed < 5_000_000u; seed++)
        {
            var probe = new Mt19937(seed);
            var raw = probe.NextBelow(CoinRules.DropRollRange);
            if (match(raw))
            {
                hit = raw;
                return seed;
            }
        }
        hit = -1;
        return 0;
    }

    /// <summary>N fixed-seed production RequestLootPiece calls: shadow Mt19937(seed) predicts the
    /// single Rand(30000) and (for Column) the *5 adjustment; CoinV118Classify gives the expected
    /// outcome from the live mode flags. plainMoney is the counterfactual without Column *5.</summary>
    private void CoinV118GenericTrials(string label, int factor, int trials, int presentChance, int chocolateChance,
        out int money, out int none, out int sunBurst, out int plainMoney)
    {
        money = 0; none = 0; sunBurst = 0; plainMoney = 0;
        var rollsBefore = _runtime.CoinDropRollCount;
        var hitMismatch = 0;
        var outcomeMismatch = 0;
        var firstMismatch = string.Empty;
        for (var i = 0; i < trials; i++)
        {
            var seed = 0xC0FFEE00u + (uint)i * 0x9E3779B1u;
            _runtime.SetRngSeedForTest(seed);
            var shadow = new Mt19937(seed);
            var raw = shadow.NextBelow(CoinRules.DropRollRange);
            var expectedHit = _runtime.ColumnLikeActive ? raw * CoinRules.ColumnDropMultiplier : raw;
            var expected = CoinV118Classify(expectedHit, factor, presentChance, chocolateChance);
            var plain = CoinV118Classify(raw, factor, presentChance, chocolateChance);
            if (CoinRules.IsMoneyOutcome(plain)) plainMoney++;
            _runtime.RequestLootPiece(400f, 300f, factor, ZombieLootReason.NormalDeath);
            var actual = _runtime.LastCoinDropOutcome;
            if (_runtime.LastCoinDropHit != expectedHit)
            {
                hitMismatch++;
                if (firstMismatch.Length == 0) firstMismatch = $"seed=0x{seed:X8} raw={raw} hit={_runtime.LastCoinDropHit} expectedHit={expectedHit}";
            }
            if (actual != expected)
            {
                outcomeMismatch++;
                if (firstMismatch.Length == 0) firstMismatch = $"seed=0x{seed:X8} raw={raw} hit={expectedHit} expected={expected} actual={actual}";
            }
            if (CoinRules.IsMoneyOutcome(actual)) money++;
            else if (actual == CoinDropOutcome.None) none++;
            else if (actual == CoinDropOutcome.SunBurst) sunBurst++;
        }
        Check($"{label}: {trials} fixed-seed trials: LastCoinDropHit = shadow Rand(30000){(_runtime.ColumnLikeActive ? " * 5" : string.Empty)} every trial", hitMismatch == 0);
        Check($"{label}: {trials} fixed-seed trials: LastCoinDropOutcome = CN_V2 threshold result every trial", outcomeMismatch == 0);
        Check($"{label}: exactly one Rand(30000) consumed per RequestLootPiece", _runtime.CoinDropRollCount - rollsBefore == trials);
        if (firstMismatch.Length > 0) GD.Print($"LEVEL COIN SELFTEST mismatch {label}: {firstMismatch}");
        GD.Print($"LEVEL COIN SELFTEST stats {label} trials={trials} factor={factor} money={money} none={none} " +
                 $"sunBurst={sunBurst} plainMoney={plainMoney} rollsDelta={_runtime.CoinDropRollCount - rollsBefore} " +
                 $"lastHit={_runtime.LastCoinDropHit} lastOutcome={_runtime.LastCoinDropOutcome}");
    }

    private ActorInstance? CoinV118SpawnZombie()
    {
        if (_bridge is not ActorSceneBridge scene)
            return null;
        var before = new HashSet<int>();
        foreach (var snapshot in scene.SnapshotActors())
            if (snapshot.IsZombie) before.Add(snapshot.Handle);
        if (!_runtime.SpawnZombieAtForTest("Z_01", 460f, 2))
            return null;
        foreach (var snapshot in scene.SnapshotActors())
            if (snapshot.IsZombie && !before.Contains(snapshot.Handle))
                return scene.TryGetActorState(snapshot.Handle);
        return null;
    }

    // ------------------------------------------------------------------ per-mode suites

    private void RunCoinV118WallnutBowlingSuite()
    {
       Check($"{_definition.Id}: WallnutBowlingActive (IsWallnutBowlingLevel = WNB1/WNB2 or Adventure mLevel==5)", _runtime.WallnutBowlingActive);
        // 1051 Plant::UpdateBowling 2472-2498 (CN_V2 0x462CE0): plain rolling WALL_NUT collision coins.
        // Runs before the CanDropLoot early return: the collision payout is independent of
        // Board::CanDropLoot and of the zombie-death DropLootPiece WNB money suppression.
        RunCoinV118BowlingCollisionSuite();
        if (!_runtime.CanDropLoot)
        {
            var noRollBefore = _runtime.CoinDropRollCount;
            _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
            Check($"{_definition.Id}: CanDropLoot false (first-time Adventure mLevel<11 mower gate): no Rand(30000) consumed", _runtime.CoinDropRollCount == noRollBefore);
            return;
        }
        var warm = CoinV118WarmUp();
        CoinV118GenericTrials("WNB", 2, CoinV118Trials, warm.Present, warm.Chocolate,
            out var money, out var none, out var sunBurst, out var plainMoney);
       Check("WNB: ZERO money outcomes across 1200 fixed-seed trials (CN_V2 0x41D137-0x41D17B IsWallnutBowlingLevel && Coin::IsMoney -> return)", money == 0);
        if (_runtime.IsMiniGameMode)
            RunCoinV118MiniGameAwardSuite();
    }

    /// <summary>v1.1.8 v118-coin: real WinLevel -> BeginMiniGameLevelAward award path on WNB/WNB2.
    /// A profile whose ChallengeRecords has this mini-game (HasBeatenChallenge) must drop
    /// COIN_AWARD_MONEY_BAG; an un-beaten profile drops COIN_TROPHY. The award is stepped to the
    /// ground, collected with CollectLevelAward and the 5 gold / 1 diamond fan-out must credit the
    /// wallet (25 / 100 internal) with no Rand(30000) drop roll involved.</summary>
    private void RunCoinV118MiniGameAwardSuite()
    {
        var beaten = _runtime.MiniGamePreviouslyBeatenAtStart;
        var expectedKind = MiniGameChallengeRules.SelectAwardKind(beaten, 0);
        GD.Print($"LEVEL COIN SELFTEST minigame award mode={_runtime.ChallengeModeId} beaten={beaten} " +
                 $"expectedKind={expectedKind} waveCount={_runtime.WaveCount} waveIndex={_runtime.WaveIndex} " +
                 $"wallet={_runtime.WalletCoins}");
       _runtime.LevelAwardAutoCollect = false;
        _runtime.ClearCoinsForTest();
        _runtime.SetWaveIndexForTest(Math.Max(1, _runtime.WaveCount));
        var rollsBefore = _runtime.CoinDropRollCount;
        var walletBefore = _runtime.WalletCoins;
        var guard = 0;
        while (!_runtime.LevelAwardActive && guard++ < 5)
            _runtime.Step();
        Check($"{_definition.Id} {_runtime.ChallengeModeId}: real wave-clear WinLevel drops {(beaten ? "COIN_AWARD_MONEY_BAG (replay)" : "COIN_TROPHY (first clear)")} (CN_V2 1051 TrySpawnLevelAward; WaveCount={_runtime.WaveCount})",
            _runtime.LevelAwardActive && _runtime.LevelAwardKind == expectedKind &&
            _runtime.MiniGamePreviouslyBeatenAtStart == beaten);
        if (!_runtime.LevelAwardActive)
            return;
        guard = 0;
        while (!_runtime.LevelAwardLanded && guard++ < 400)
            _runtime.Step();
        Check($"{_definition.Id}: {expectedKind} award falls and lands on the board", _runtime.LevelAwardLanded);
        var collected = _runtime.CollectLevelAward();
        var targetDelta = beaten ? 25 : 100;
        guard = 0;
        while (_runtime.WalletCoins - walletBefore < targetDelta && guard++ < 300)
            _runtime.Step();
        var delta = _runtime.WalletCoins - walletBefore;
        Check($"{_definition.Id}: {expectedKind} collected -> wallet +{(beaten ? 25 : 100)} internal (money_bag fans out 5 gold / trophy 1 diamond, CN_V2 Coin.cpp 1162-1166, 1198-1206)",
            collected && delta == (beaten ? 25 : 100));
        Check($"{_definition.Id}: mini-game award drop/collection consumes no Rand(30000) board roll", _runtime.CoinDropRollCount == rollsBefore);
        GD.Print($"LEVEL COIN SELFTEST stats minigameAward mode={_runtime.ChallengeModeId} beaten={beaten} kind={_runtime.LevelAwardKind} " +
                 $"walletDelta={delta} rollsDelta={_runtime.CoinDropRollCount - rollsBefore} phase={_runtime.Phase}");
    }

    // ------------------------------------------------------------------ WNB collision coins (Plant::UpdateBowling)

    private int CoinV118FindBowlingCard(string cardId)
    {
        for (var i = 0; i < _runtime.BattleCards.Count; i++)
            if (string.Equals(_runtime.BattleCards[i].CardId, cardId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private bool CoinV118PlaceBowlingCard(string cardId, int gridX, int gridY)
    {
        if (CoinV118FindBowlingCard(cardId) < 0 && !_runtime.WallnutBowlingGrantCardForTest(cardId))
            return false;
        var slot = CoinV118FindBowlingCard(cardId);
        if (slot < 0) return false;
        if (!_runtime.SelectBattleCard(slot)) return false;
        return _runtime.TryPlantSelected(gridX, gridY);
    }

    private int CoinV118SpawnZombieTracked(ActorSceneBridge scene, string actorId, float x, int row)
    {
        var before = new HashSet<int>();
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie) before.Add(s.Handle);
        if (!_runtime.SpawnZombieAtForTest(actorId, x, row)) return 0;
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return s.Handle;
        return 0;
    }

    private int CoinV118CountCoins(CoinKind kind)
    {
        var n = 0;
        foreach (var coin in _runtime.Coins) if (coin.Kind == kind) n++;
        return n;
    }

    private static int CoinV118CueCount(LevelAudioBridge audio, string cue)
    {
        var n = 0;
        foreach (var c in audio.CueLog)
            if (string.Equals(c, cue, StringComparison.OrdinalIgnoreCase)) n++;
        return n;
    }

    /// <summary>v1.1.8 v118-coin: real Plant::UpdateBowling 2472-2498 collision reward on the
    /// production WallnutBowlingMode.Tick path. One placed plain WALL_NUT hits six real zombies;
    /// hits 2..6 must pay 1 silver / 2 silver (±5) / 3 silver (±10) / 1 gold / 1 gold at the
    /// nut centre (mX+40,mY+40), each with one spawn_sun cue, while the LaunchCounter increments
    /// once per hit. Hit 3 is a conehead that loses only its helmet and stays alive. First-time
    /// Adventure 1-5 (board level 5 &lt;= 10) must not pay; GIANT/EXPLODE nuts must not pay.</summary>
    private void RunCoinV118BowlingCollisionSuite()
    {
        if (!_runtime.WallnutBowlingActive || _bridge is not ActorSceneBridge scene)
            return;
        var eligible = !_runtime.IsFirstTimeAdventureMode || _runtime.Definition.Index > 10;
        var guard = 0;
        while (CoinV118FindBowlingCard("WALL_NUT") < 0 && !_runtime.WallnutBowlingGrantCardForTest("WALL_NUT") && guard++ < 600)
            _runtime.Step();
        scene.RemoveAllZombiesNoLoot();
        if (CoinV118FindBowlingCard("WALL_NUT") < 0)
        {
            Check("v118 bowling collision: WALL_NUT card available in WNB", false);
            return;
        }
        var rowY = BoardGeometry.GridToPixelY(0, 2, _runtime.Plan.Terrain);
        var placed = CoinV118PlaceBowlingCard("WALL_NUT", 2, 2);
        var nut = placed && _runtime.BowlingNuts.Count > 0 ? _runtime.BowlingNuts[_runtime.BowlingNuts.Count - 1] : null;
        Check("v118 bowling collision: plain WALL_NUT placed in WNB (not explosive/giant, LaunchCounter starts 0)",
            placed && nut is { Explosive: false, Giant: false, LaunchCounter: 0 } &&
            string.Equals(nut.CardId, "WALL_NUT", StringComparison.OrdinalIgnoreCase));
        if (nut is null)
            return;
        GD.Print($"LEVEL COIN SELFTEST bowling eligible={eligible} firstTime={_runtime.IsFirstTimeAdventureMode} " +
                 $"index={_runtime.Definition.Index} nut={nut.Id} x={nut.X:F1} row={nut.Row}");

        if (!eligible)
        {
            scene.RemoveAllZombiesNoLoot();
            nut.Row = 2; nut.Direction = 0;
            nut.X = BoardGeometry.GridToPixelX(2); nut.Y = rowY;
            var zombieHandle = CoinV118SpawnZombieTracked(scene, "Z_01", nut.X + 10f, 2);
            var silverBefore = CoinV118CountCoins(CoinKind.Silver);
            var goldBefore = CoinV118CountCoins(CoinKind.Gold);
            var steps = 0;
            while (zombieHandle != 0 && scene.TryGetActorState(zombieHandle) is { IsAlive: true } && steps++ < 30)
                _runtime.Step();
            Check("v118 bowling collision: first-time Adventure 1-5 (CN_V2 board mLevel 5 <= 10) hits and kills a zombie but pays NO collision coins and LaunchCounter stays 0",
                zombieHandle != 0 && steps < 30 && nut.LaunchCounter == 0 &&
                CoinV118CountCoins(CoinKind.Silver) == silverBefore && CoinV118CountCoins(CoinKind.Gold) == goldBefore);
            return;
        }

        var countersOk = true;
        var countsOk = true;
        var positionsOkAll = true;
        var foleyOk = true;
        var survivedHitOk = true;
        var debug = string.Empty;
        for (var hit = 1; hit <= 6; hit++)
        {
            scene.RemoveAllZombiesNoLoot();
            nut.Row = 2; nut.Direction = 0;
            nut.X = BoardGeometry.GridToPixelX(2); nut.Y = rowY;
            // Hit 3 uses a conehead: only the helmet breaks; the body stays alive while coins drop.
            var actorId = hit == 3 ? "Z_02" : "Z_01";
            var zombieHandle = CoinV118SpawnZombieTracked(scene, actorId, nut.X + 10f, 2);
            if (zombieHandle == 0)
            {
                countsOk = false;
                debug += $" hit{hit}=spawn-failed";
                break;
            }
            var idsBefore = new HashSet<int>();
            foreach (var coin in _runtime.Coins) idsBefore.Add(coin.Id);
            var cueBefore = CoinV118CueCount(_runtime.Audio, "spawn_sun");
            var counterBefore = nut.LaunchCounter;
            var steps = 0;
            while (nut.LaunchCounter == counterBefore && _runtime.BowlingNuts.Contains(nut) && steps++ < 40)
                _runtime.Step();
            var newSilver = new List<CoinToken>();
            var newGold = new List<CoinToken>();
            foreach (var coin in _runtime.Coins)
            {
                if (idsBefore.Contains(coin.Id)) continue;
                if (coin.Kind == CoinKind.Silver) newSilver.Add(coin);
                else if (coin.Kind == CoinKind.Gold) newGold.Add(coin);
            }
            var expectedSilver = hit == 2 ? 1 : hit == 3 ? 2 : hit == 4 ? 3 : 0;
            var expectedGold = hit >= 5 ? 1 : 0;
            var centerX = (int)nut.X + 40;
            var centerY = (int)nut.Y + 40;
            var offsets = hit == 2 ? new[] { 0 } : hit == 3 ? new[] { -5, 5 } : hit == 4 ? new[] { -10, 0, 10 } : new[] { 0 };
            var positionsOk = newSilver.Count == expectedSilver && newGold.Count == expectedGold;
            if (positionsOk)
            {
                var list = newSilver.Count > 0 ? newSilver : newGold;
                for (var k = 0; k < list.Count && k < offsets.Length; k++)
                {
                    if (MathF.Abs(list[k].X - (centerX + offsets[k] - 10)) > 0.01f ||
                        MathF.Abs(list[k].Y - (centerY - 8)) > 0.01f)
                        positionsOk = false;
                }
            }
            var cueDelta = CoinV118CueCount(_runtime.Audio, "spawn_sun") - cueBefore;
            var aliveAfter = scene.TryGetActorState(zombieHandle) is { IsAlive: true };
            countersOk &= nut.LaunchCounter == hit;
            countsOk &= newSilver.Count == expectedSilver && newGold.Count == expectedGold;
            positionsOkAll &= positionsOk;
            foleyOk &= cueDelta == (hit >= 2 ? 1 : 0);
            if (hit == 3)
                survivedHitOk &= aliveAfter;
            if (!positionsOk || nut.LaunchCounter != hit || cueDelta != (hit >= 2 ? 1 : 0))
            {
                var parts = new List<string>();
                foreach (var c in newSilver) parts.Add($"S({c.X:F0},{c.Y:F0})");
                foreach (var c in newGold) parts.Add($"G({c.X:F0},{c.Y:F0})");
                debug += $" hit{hit}: ctr={nut.LaunchCounter} silver={newSilver.Count} gold={newGold.Count} " +
                         $"center=({centerX},{centerY}) cue+={cueDelta} coins=[{string.Join(",", parts)}]";
            }
        }
        Check("v118 bowling collision: the same WALL_NUT's LaunchCounter increments 1->6, one per zombie hit (CN_V2 0x462FEF add [plant+0x58],1)", countersOk);
        Check("v118 bowling collision: hits 2/3/4/5/6 pay 1 silver / 2 silver / 3 silver / 1 gold / 1 gold (CN_V2 0x462FFB-0x4630CB)", countsOk);
        Check("v118 bowling collision: coins spawn at the nut centre (+0 / +-5 / +-10 offsets for silver, centre for gold; token offset -10,-8)", positionsOkAll);
        Check("v118 bowling collision: exactly one FOLEY_SPAWN_SUN per paying collision (hits 2..6), none on hit 1", foleyOk);
        Check("v118 bowling collision: hit 3 vs Z_02 breaks only the helmet (zombie still alive) and still pays 2 silver - collision reward, not death loot", survivedHitOk);
        if (debug.Length > 0) GD.Print($"LEVEL COIN SELFTEST bowling mismatch:{debug}");
        GD.Print($"LEVEL COIN SELFTEST stats bowlingCollision eligible=true nut={nut.Id} launches={nut.LaunchCounter} " +
                 $"silver={CoinV118CountCoins(CoinKind.Silver)} gold={CoinV118CountCoins(CoinKind.Gold)}");

        // GIANT_WALLNUT / EXPLODE_O_NUT are not SEED_WALLNUT (CN_V2 cmp [plant+0x24],3).
        guard = 0;
        while (CoinV118FindBowlingCard("GIANT_WALLNUT") < 0 && !_runtime.WallnutBowlingGrantCardForTest("GIANT_WALLNUT") && guard++ < 600)
            _runtime.Step();
        if (CoinV118FindBowlingCard("GIANT_WALLNUT") >= 0 && CoinV118PlaceBowlingCard("GIANT_WALLNUT", 2, 2) &&
            _runtime.BowlingNuts.Count > 0)
        {
            var giant = _runtime.BowlingNuts[_runtime.BowlingNuts.Count - 1];
            scene.RemoveAllZombiesNoLoot();
            giant.Row = 2; giant.Direction = 0;
            giant.X = BoardGeometry.GridToPixelX(2); giant.Y = rowY;
            var zh = CoinV118SpawnZombieTracked(scene, "Z_01", giant.X + 10f, 2);
            var sBefore = CoinV118CountCoins(CoinKind.Silver);
            var gBefore = CoinV118CountCoins(CoinKind.Gold);
            var steps = 0;
            while (zh != 0 && scene.TryGetActorState(zh) is { IsAlive: true } && steps++ < 40)
                _runtime.Step();
            Check("v118 bowling collision: GIANT_WALLNUT hits and kills but never pays collision coins / LaunchCounter stays 0",
                giant.Giant && giant.LaunchCounter == 0 && zh != 0 && steps < 40 &&
                CoinV118CountCoins(CoinKind.Silver) == sBefore && CoinV118CountCoins(CoinKind.Gold) == gBefore);
        }
        else Check("v118 bowling collision: GIANT_WALLNUT available for non-plain-nut check", false);

        guard = 0;
        while (CoinV118FindBowlingCard("EXPLODE_O_NUT") < 0 && !_runtime.WallnutBowlingGrantCardForTest("EXPLODE_O_NUT") && guard++ < 600)
            _runtime.Step();
        if (CoinV118FindBowlingCard("EXPLODE_O_NUT") >= 0 && CoinV118PlaceBowlingCard("EXPLODE_O_NUT", 2, 2) &&
            _runtime.BowlingNuts.Count > 0)
        {
            var ex = _runtime.BowlingNuts[_runtime.BowlingNuts.Count - 1];
            scene.RemoveAllZombiesNoLoot();
            ex.Row = 2; ex.Direction = 0;
            ex.X = BoardGeometry.GridToPixelX(2); ex.Y = rowY;
            var zh = CoinV118SpawnZombieTracked(scene, "Z_01", ex.X + 50f, 2);
            var sBefore = CoinV118CountCoins(CoinKind.Silver);
            var gBefore = CoinV118CountCoins(CoinKind.Gold);
            var steps = 0;
            while (zh != 0 && scene.TryGetActorState(zh) is { IsAlive: true } && steps++ < 40)
                _runtime.Step();
            Check("v118 bowling collision: EXPLODE_O_NUT detonates without any collision coins / LaunchCounter stays 0",
                ex.Explosive && ex.LaunchCounter == 0 && zh != 0 && steps < 40 &&
                CoinV118CountCoins(CoinKind.Silver) == sBefore && CoinV118CountCoins(CoinKind.Gold) == gBefore);
        }
        else Check("v118 bowling collision: EXPLODE_O_NUT available for non-plain-nut check", false);
    }

    private void RunCoinV118ColumnSuite()
    {
        Check("Column: ColumnLikeActive (GAMEMODE_CHALLENGE_COLUMN = 27)", _runtime.ColumnLikeActive);
        var warm = CoinV118WarmUp();
        CoinV118GenericTrials("COLUMN", 2, CoinV118ColumnTrials, warm.Present, warm.Chocolate,
            out var money, out var none, out var sunBurst, out var plainMoney);
        Check("Column: money outcomes occur and hit*5 raises the threshold cost to ~1/5 of the plain control",
            money > 0 && plainMoney >= money * 4 && (long)plainMoney * 2 <= (long)money * 13);
        GD.Print($"LEVEL COIN SELFTEST stats COLUMN plainMoney={plainMoney} columnMoney={money} " +
                 $"ratio={(money > 0 ? (double)plainMoney / money : 0):F2} (expected ~5; CN_V2 hit*=5 LOWERS the money rate)");
    }

    private void RunCoinV118WhackSuite()
    {
        Check("Whack: WhackAZombieActive (IsWhackAZombieLevel = gameMode 30 or Adventure mLevel==15)", _runtime.WhackAZombieActive);
        var warm = CoinV118WarmUp();
        var sunBurstBefore = _runtime.CoinDropSunBurstCount;
        CoinV118GenericTrials("WHACK", 2, CoinV118Trials, warm.Present, warm.Chocolate,
            out var money, out var none, out var sunBurst, out var plainMoney);
        Check("Whack: SunBurst outcomes observed (> 0) and each increments the 3-sun counter",
            sunBurst > 0 && _runtime.CoinDropSunBurstCount == sunBurstBefore + sunBurst);

        const int factor = 2;
        var max = CoinRules.WhackSunChanceMax(_runtime.Sun);
        var min = CoinRules.WhackSunChanceMin * factor;
        var seedIn = CoinV118FindSeed(raw => raw >= min && raw <= max * factor, out var hitIn);
        var seedLow = CoinV118FindSeed(raw => raw < min, out var hitLow);
        var seedHigh = CoinV118FindSeed(raw => raw > max * factor, out var hitHigh);
        if (seedIn != 0 && seedLow != 0 && seedHigh != 0)
        {
            _runtime.SetRngSeedForTest(seedIn);
            _runtime.RequestLootPiece(400f, 300f, factor, ZombieLootReason.NormalDeath);
            var inOutcome = _runtime.LastCoinDropOutcome;
            var inHit = _runtime.LastCoinDropHit;
            _runtime.SetRngSeedForTest(seedLow);
            _runtime.RequestLootPiece(400f, 300f, factor, ZombieLootReason.NormalDeath);
            var lowOutcome = _runtime.LastCoinDropOutcome;
            var lowHit = _runtime.LastCoinDropHit;
            _runtime.SetRngSeedForTest(seedHigh);
            _runtime.RequestLootPiece(400f, 300f, factor, ZombieLootReason.NormalDeath);
            var highOutcome = _runtime.LastCoinDropOutcome;
            var highHit = _runtime.LastCoinDropHit;
            Check("Whack runtime: raw hit in inclusive [2500*2, max*2] -> SunBurst (CN_V2 0x41CF2A-0x41D017, 3 COIN_SUN)",
                inOutcome == CoinDropOutcome.SunBurst && inHit == hitIn);
            Check("Whack runtime: raw hit below/above the window follows the ordinary CN_V2 classification, never SunBurst",
                lowOutcome != CoinDropOutcome.SunBurst && highOutcome != CoinDropOutcome.SunBurst &&
                lowHit == hitLow && highHit == hitHigh &&
                lowOutcome == CoinV118Classify(hitLow, factor, warm.Present, warm.Chocolate) &&
                highOutcome == CoinV118Classify(hitHigh, factor, warm.Present, warm.Chocolate));
            GD.Print($"LEVEL COIN SELFTEST stats WHACK window sun={_runtime.Sun} max={max} factor={factor} " +
                     $"in=[{hitIn}]->{inOutcome} low=[{hitLow}]->{lowOutcome} high=[{hitHigh}]->{highOutcome}");
        }
        else Check("Whack runtime: found seeds inside/below/above the sun window", false);
    }

    private void RunCoinV118LittleTroubleSuite()
    {
        Check($"{_definition.Id}: LittleTroubleActive (IsLittleTroubleLevel = gameMode 25 or Adventure mLevel==25)", _runtime.LittleTroubleActive);
        Check($"{_definition.Id}: lootSkipDenominator = 4", _runtime.Plan.LittleTrouble?.LootSkipDenominator == 4);
        var warm = CoinV118WarmUp();
        var actor = CoinV118SpawnZombie();
        if (actor is null)
        {
            Check("LittleTrouble: real zombie actor spawned for RequestZombieLoot", false);
            return;
        }
        Check("LittleTrouble: spawned real Z_01 zombie (LegacyIndex 0, mZombieValue 1)",
            actor.IsZombie && actor.Definition.LegacyIndex == 0);
        var rollsBefore = _runtime.CoinDropRollCount;
        var accepted = 0;
        var skipped = 0;
        var mismatch = 0;
        var money = 0;
        var firstMismatch = string.Empty;
        for (var i = 0; i < CoinV118Trials; i++)
        {
            var seed = 0x71E70000u + (uint)i * 0x9E3779B1u;
            _runtime.SetRngSeedForTest(seed);
            var shadow = new Mt19937(seed);
            var ltRoll = shadow.NextBelow(4);
            var rollBefore = _runtime.CoinDropRollCount;
            var hitBefore = _runtime.LastCoinDropHit;
            var outcomeBefore = _runtime.LastCoinDropOutcome;
            _runtime.RequestZombieLoot(actor, ZombieLootReason.NormalDeath);
            if (ltRoll != 0)
            {
                skipped++;
                if (_runtime.CoinDropRollCount != rollBefore || _runtime.LastCoinDropHit != hitBefore ||
                    _runtime.LastCoinDropOutcome != outcomeBefore)
                {
                    mismatch++;
                    if (firstMismatch.Length == 0) firstMismatch = $"seed=0x{seed:X8} lt={ltRoll} skipped but roll/hit/outcome changed";
                }
                continue;
            }
            accepted++;
            var raw = shadow.NextBelow(CoinRules.DropRollRange);
            var expected = CoinV118Classify(raw, 1, warm.Present, warm.Chocolate);
            if (_runtime.CoinDropRollCount != rollBefore + 1 || _runtime.LastCoinDropHit != raw ||
                _runtime.LastCoinDropOutcome != expected)
            {
                mismatch++;
                if (firstMismatch.Length == 0)
                    firstMismatch = $"seed=0x{seed:X8} lt=0 raw={raw} expected={expected} actual={_runtime.LastCoinDropOutcome} hit={_runtime.LastCoinDropHit} rolls={_runtime.CoinDropRollCount - rollBefore}";
            }
            if (CoinRules.IsMoneyOutcome(_runtime.LastCoinDropOutcome)) money++;
        }
        Check("LittleTrouble: shared Rand(4) drawn first; 3/4 skip with no Rand(30000) and unchanged outcome/hit (CN_V2 0x53020D-0x530222)", mismatch == 0);
        Check("LittleTrouble: exactly the Rand(4)==0 trials draw one Rand(30000) and follow thresholds", _runtime.CoinDropRollCount - rollsBefore == accepted);
        Check("LittleTrouble: accepted fraction is about 1/4 of fixed-seed trials (within 20%..30%)",
            accepted > 0 && skipped == CoinV118Trials - accepted &&
            accepted * 5 >= CoinV118Trials && accepted * 10 <= CoinV118Trials * 3);
        if (firstMismatch.Length > 0) GD.Print($"LEVEL COIN SELFTEST mismatch LittleTrouble: {firstMismatch}");
        GD.Print($"LEVEL COIN SELFTEST stats LittleTrouble trials={CoinV118Trials} accepted={accepted} skipped={skipped} " +
                 $"money={money} rollsDelta={_runtime.CoinDropRollCount - rollsBefore}");
    }

    private void RunCoinV118IZombieSuite()
    {
        Check("izombie: IZombieActive (IsIZombieLevel)", _runtime.IZombieActive);
        Check("izombie: CanDropLoot true (coinDropEnabled) so the early return is the IZ guard, not the coin gate", _runtime.CanDropLoot);
        var actor = CoinV118SpawnZombie();
        if (actor is null)
        {
            Check("izombie: real zombie actor spawned for RequestZombieLoot", false);
            return;
        }
        var rollsBefore = _runtime.CoinDropRollCount;
        var hitBefore = _runtime.LastCoinDropHit;
        var outcomeBefore = _runtime.LastCoinDropOutcome;
        var moneyBefore = _runtime.CoinDropMoneyCount;
        for (var i = 0; i < 64; i++)
        {
            _runtime.SetRngSeedForTest(0x1A0B1E00u + (uint)i);
            _runtime.RequestZombieLoot(actor, ZombieLootReason.NormalDeath);
        }
        Check("izombie: Zombie::DropLoot returns at IsIZombieLevel before Yeti/DropLootPiece; 64 calls draw no Rand(30000) (CN_V2 0x530237)", _runtime.CoinDropRollCount == rollsBefore);
        Check("izombie: no loot outcome/hit/money change", _runtime.LastCoinDropHit == hitBefore &&
            _runtime.LastCoinDropOutcome == outcomeBefore && _runtime.CoinDropMoneyCount == moneyBefore);
    }

    private void RunCoinV118NormalSuite()
    {
        var warm = CoinV118WarmUp();
        CoinV118GenericTrials("CONTROL", 2, CoinV118Trials, warm.Present, warm.Chocolate,
            out var money, out var none, out var sunBurst, out var plainMoney);
        Check("CONTROL: ordinary non-special level drops money and follows the CN_V2 thresholds", money > 0);

        // (e) mTotalSpawnedWaves is separate from mCurrentWave: 71 with current wave 0 must end normal loot.
        var seedMoney = CoinV118FindSeed(raw => raw < 2500 * 2, out var hitMoney);
        _runtime.SetDroppedFirstCoinForTest(false);
        _runtime.SetTotalSpawnedWavesForTest(71);
        _runtime.SetWaveIndexForTest(0);
        _runtime.SetRngSeedForTest(seedMoney);
        _runtime.RequestLootPiece(400f, 300f, 2, ZombieLootReason.NormalDeath);
        Check("CN_V2 0x41D01E: mTotalSpawnedWaves > 70 ends normal loot even when mCurrentWave == 0 (never-reset total counter)",
            _runtime.TotalSpawnedWaves == 71 && _runtime.WaveIndex == 0 &&
            _runtime.LastCoinDropOutcome == CoinDropOutcome.None && _runtime.LastCoinDropHit == hitMoney);
        _runtime.SetTotalSpawnedWavesForTest(0);
        _runtime.SetRngSeedForTest(seedMoney);
        _runtime.RequestLootPiece(400f, 300f, 2, ZombieLootReason.NormalDeath);
        Check("CONTROL: same seed with mTotalSpawnedWaves reset to 0 drops money again",
            _runtime.LastCoinDropHit == hitMoney && _runtime.LastCoinDropOutcome == CoinV118Classify(hitMoney, 2, warm.Present, warm.Chocolate) &&
            CoinRules.IsMoneyOutcome(_runtime.LastCoinDropOutcome));
    }

    /// <summary>v118-coin: real Challenge::SpawnLevelAward on a standalone challenge page level
    /// with exactly 47 trophies before the clear. The physical coin must be
    /// COIN_AWARD_GOLD_SUNFLOWER (not a trophy) and its collection must fan out 5 diamonds
    /// (+500 internal). Covers Beghouled, Seeing Stars, Slot Machine and ScaryPotter through
    /// the real production SpawnLevelAward implementations (selftest dispatch hook).</summary>
    private void RunCoinV118Challenge48Suite()
    {
        Check($"{_definition.Id}: pre-win three-page trophy total is 47 (48th pending)",
            _runtime.MiniGameTotalTrophiesBeforeAtStart == 47);
        _runtime.LevelAwardAutoCollect = false;
        _runtime.ClearCoinsForTest();
        var walletBefore = _runtime.WalletCoins;
        var spawned = _runtime.SpawnChallengeAwardForTest(2, 2);
        Check($"{_definition.Id}: CN_V2 Challenge::SpawnLevelAward 0x424B13..0x424B42 drops a physical gold_sunflower at 47 trophies before (not a trophy coin)",
            spawned && _runtime.LevelAwardActive && _runtime.LevelAwardKind == MiniGameChallengeRules.GoldSunflower);
        if (!spawned)
            return;
        var collected = _runtime.CollectLevelAward();
        var guard = 0;
        while (_runtime.WalletCoins - walletBefore < 500 && guard++ < 300)
            _runtime.Step();
        Check($"{_definition.Id}: gold_sunflower collection fans out 5 diamonds -> wallet +500 internal (CN_V2 Coin.cpp 1186-1189)",
            collected && _runtime.WalletCoins - walletBefore == 500);
        GD.Print($"LEVEL COIN SELFTEST stats challenge48 level={_definition.Id} totalBefore={_runtime.MiniGameTotalTrophiesBeforeAtStart} " +
                 $"kind={_runtime.LevelAwardKind} walletDelta={_runtime.WalletCoins - walletBefore} collected={collected}");
    }

    private void RunCoinV118FirstCoinSuite()
    {
        var rule = _definition.CoinDropRule;
        Check("2-1 data: firstCoinGuaranteeAfterWave=5, firstCoinForcedHit=1000 and firstCoinUpgradeCostCap=true",
            rule is { FirstCoinGuaranteeAfterWave: 5, FirstCoinForcedHit: 1000, FirstCoinUpgradeCostCap: true });
        _ = CoinV118WarmUp();
        var highSeed = CoinV118FindSeed(raw => raw >= 20000, out var highHit);

        // mCurrentWave == 5 is NOT > 5: the guarantee must not fire (CN_V2 0x41CEE0 cmp > 5).
        _runtime.SetDroppedFirstCoinForTest(false);
        _runtime.SetWaveIndexForTest(5);
        _runtime.SetRngSeedForTest(highSeed);
        var rollsBefore = _runtime.CoinDropRollCount;
        _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
        Check("2-1 wave 5 (mCurrentWave==5, not >5): guarantee inactive; raw Rand(30000) kept",
            _runtime.LastCoinDropHit == highHit && _runtime.CoinDropRollCount == rollsBefore + 1 &&
            _runtime.LastCoinDropOutcome == CoinDropOutcome.None);

        if (!_runtime.IsFirstTimeAdventureMode)
        {
            var moneySeed = CoinV118FindSeed(raw => raw >= 400 && raw <= 2000, out var moneyHit);
            _runtime.SetDroppedFirstCoinForTest(false);
            _runtime.SetWaveIndexForTest(6);
            _runtime.SetRngSeedForTest(highSeed);
            _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
            Check("2-1 after AdventureFinished: wave 6 replay is NOT forced to 1000 (CN_V2 0x41CEBE-0x41CEE8 first-time guard); raw hit kept",
                _runtime.LastCoinDropHit == highHit && _runtime.LastCoinDropHit != 1000 &&
                _runtime.LastCoinDropOutcome == CoinDropOutcome.None);
            _runtime.SetRngSeedForTest(moneySeed);
            _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
            Check("2-1 after AdventureFinished: silver drops and sets mDroppedFirstCoin (cost cap is first-time only)",
                _runtime.LastCoinDropHit == moneyHit && _runtime.LastCoinDropOutcome == CoinDropOutcome.Silver &&
                _runtime.DroppedFirstCoin);
            GD.Print($"LEVEL COIN SELFTEST stats 2-1 replay firstTime=false wallet={_runtime.WalletCoins} " +
                     $"raw={moneyHit} outcome={_runtime.LastCoinDropOutcome} droppedFirst={_runtime.DroppedFirstCoin}");
            return;
        }

        // First-time 2-1, wave 6, no first coin yet: Rand(30000) is consumed, hit forced to 1000.
        _runtime.SetDroppedFirstCoinForTest(false);
        _runtime.SetWaveIndexForTest(6);
        _runtime.SetRngSeedForTest(highSeed);
        rollsBefore = _runtime.CoinDropRollCount;
        _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
        Check("2-1 first-time wave 6, !mDroppedFirstCoin: Rand(30000) still consumed, dropHit forced to 1000 (CN_V2 0x41CEE8)",
            _runtime.LastCoinDropHit == 1000 && _runtime.CoinDropRollCount == rollsBefore + 1);
        if (_runtime.WalletCoins >= 50)
        {
            Check("2-1 first-time wallet>=50: forced-1000 silver candidate rejected by slot-cost cap (wallet+5*unusedMowers+candidate >= next price, CN_V2 0x41D17B-0x41D23C)",
                _runtime.LastCoinDropOutcome == CoinDropOutcome.None && !_runtime.DroppedFirstCoin);
            GD.Print($"LEVEL COIN SELFTEST stats 2-1 cap wallet={_runtime.WalletCoins} hit=1000 outcome=none droppedFirst=false");
        }
        else
        {
            Check("2-1 first-time fresh wallet: forced 1000 yields silver and sets mDroppedFirstCoin",
                _runtime.LastCoinDropOutcome == CoinDropOutcome.Silver && _runtime.DroppedFirstCoin &&
                _runtime.WalletCoins == 0);
            _runtime.SetRngSeedForTest(highSeed);
            rollsBefore = _runtime.CoinDropRollCount;
            _runtime.RequestLootPiece(400f, 300f, 1, ZombieLootReason.NormalDeath);
            Check("2-1 first-time after the first coin: guarantee is off; raw high hit kept and gives no drop",
                _runtime.LastCoinDropHit == highHit && _runtime.LastCoinDropOutcome == CoinDropOutcome.None &&
                _runtime.CoinDropRollCount == rollsBefore + 1);
            GD.Print($"LEVEL COIN SELFTEST stats 2-1 firstTime=true wallet=0 forcedHit=1000 outcome=silver then raw={highHit} outcome=none");
        }
    }
}
