using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>R165 standalone MiniGames runtime hookup.</summary>
public sealed partial class LevelRuntime
{
    private readonly bool _miniGamePreviouslyBeatenAtStart;
    private readonly bool _miniGameAdventureFinishedAtStart;
    private readonly int _miniGameTotalTrophiesBefore;
    private readonly int _miniGamePageTrophiesBefore;
    private float _miniWhackSeedBankY = -87f;

    /// <summary>True only for the standalone MiniGames-page variants built by MiniGameCatalog.
    /// Adventure 1-5/2-5/3-5 keep their board minigameMode but have an empty ChallengeModeId.</summary>
    public bool IsMiniGameMode => !string.IsNullOrWhiteSpace(Plan.ChallengeModeId);
    public string ChallengeModeId => Plan.ChallengeModeId;
    public bool MiniGamePreviouslyBeatenAtStart => _miniGamePreviouslyBeatenAtStart;
    public bool MiniGameAdventureFinishedAtStart => _miniGameAdventureFinishedAtStart;
    public bool MiniGameFirstClearThisSession => IsMiniGameMode && !_miniGamePreviouslyBeatenAtStart;
    /// <summary>Original LawnApp::CheckForGameEnd calls ShowAwardScreen only for a new trophy after AdventureFinished.</summary>
    public bool MiniGameAwardScreenExpected =>
        MiniGameChallengeRules.ShouldShowClassicAwardScreen(MiniGameFirstClearThisSession, _miniGameAdventureFinishedAtStart);
    public float MiniGameWhackSeedBankY => _miniWhackSeedBankY;

    /// <summary>Challenge::Update 1925-1935 for standalone Whack: mY<0 + sun>0 -> mY+=2 until 0.</summary>
    /// <summary>v1.0.28 V128-39: build the minigame award with the challenge-page trophy count AFTER
    /// this win (GetNumTrophies(CHALLENGE_PAGE_CHALLENGE)); a first-clear trophy adds one.
    /// Used by every standalone minigame award site (wave clear, Beghouled/Twist, Raining
    /// Seeds/Seeing Stars and Slot Machine fixed-reward spawns).</summary>
    private LevelRewardDefinition BuildMiniGameAwardReward(string kind)
    {
        var pageAfter = _miniGamePageTrophiesBefore +
            (string.Equals(kind, MiniGameChallengeRules.Trophy, StringComparison.OrdinalIgnoreCase) ? 1 : 0);
        return MiniGameChallengeRules.BuildAwardReward(kind, pageAfter);
    }

    private void TickMiniGameWhackSeedBank()
    {
        if (!IsMiniGameMode || !WhackAZombieActive || _miniWhackSeedBankY >= 0f || SpendableSun <= 0)
            return;
        _miniWhackSeedBankY += 2f;
        if (_miniWhackSeedBankY > 0f) _miniWhackSeedBankY = 0f;
    }

    private void BeginMiniGameLevelAward(bool fromBoss = false, float bossX = 0f, float bossY = 0f)
    {
        var kind = MiniGameChallengeRules.SelectAwardKind(_miniGamePreviouslyBeatenAtStart, _miniGameTotalTrophiesBefore);
        var reward = BuildMiniGameAwardReward(kind);
        GD.Print($"LEVEL minigame award kind={reward.EffectiveKind} mode={Plan.ChallengeModeId} " +
                 $"previouslyBeaten={_miniGamePreviouslyBeatenAtStart} adventureFinished={_miniGameAdventureFinishedAtStart} " +
                 $"classicAwardScreen={MiniGameAwardScreenExpected}");
        // Zombie::TrySpawnLevelAward: the trophy/money bag is thrown from the last defeated
        // zombie rect centre. It is a clickable level award just like the adventure packet.
        // Zombie::TrySpawnLevelAward 7268-7272: ZOMBIE_BOSS awards use COIN_MOTION_FROM_BOSS.
        BeginLevelAward(reward, fromBoss ? bossX : _lastZombieX + 40f, fromBoss ? bossY : _lastZombieY + 20f, fromBoss);
    }

    /// <summary>
    /// Coin::Collect 1161-1216 for a standalone MiniGame level award. The sub-coins are
    /// created through the real Coin::FanOutCoins path (FROM_PRESENT angle/velocity, no RNG);
    /// each self-collects at age 80 and then follows the normal ScoreCoin bank flight, which
    /// persists the wallet credit. trophy -> 1 diamond (100), money_bag -> 5 gold (25),
    /// gold_sunflower -> 5 diamonds (500).</summary>
    private void ResolveMiniGameAwardCollection()
    {
        // R165: also reached by the finished-adventure replay COIN_AWARD_MONEY_BAG drop (not a
        // minigame), and by the standalone ScaryPotter / I,Zombie COIN_TROPHY and 48th
        // COIN_AWARD_GOLD_SUNFLOWER drops: Coin.cpp Collect() coin fan-out is the same.
        var kind = _levelAwardReward?.EffectiveKind ?? string.Empty;
        if (!IsMiniGameMode && kind is not ("money_bag" or "trophy" or "gold_sunflower")) return;
        CoinKind coinKind;
        int count;
        switch (kind)
        {
            case "trophy": coinKind = CoinKind.Diamond; count = 1; break;
            case "money_bag": coinKind = CoinKind.Gold; count = 5; break;
            case "gold_sunflower": coinKind = CoinKind.Diamond; count = 5; break;
            default: return;
        }
        // Original coin sounds attach to the award type: SOUND_DIAMOND for a trophy,
        // FOLEY_COIN for the money bag. (No seedlift/tap2 in these two branches.)
        if (!ResumeAudioSilent)
        {
            if (kind == "trophy") Audio.PlaySfx("chime.ogg", -3f); // SOUND_DIAMOND sample stand-in
            else if (kind == "money_bag") Audio.PlayCue("coin_collected"); // FOLEY_COIN
        }
        var first = _coins.Count;
        // Production use of the exact FanOutCoins geometry already exercised by tests.
        FanOutCoinsForTest(coinKind, count, _levelAwardX, _levelAwardY);
        GD.Print($"LEVEL minigame award FANOUT kind={kind} count={count} coinKind={coinKind} " +
                 $"origin=({_levelAwardX:F1},{_levelAwardY:F1}) coinsBefore={first} coinsAfter={_coins.Count}");
    }

    /// <summary>v118-coin selftest read: pre-win three-page trophy total (MiniGames + Survival +
    /// Puzzle), now supplied for every definition so puzzle modes can evaluate the 48th award.</summary>
    public int MiniGameTotalTrophiesBeforeAtStart => _miniGameTotalTrophiesBefore;

    /// <summary>v118-coin selftest only: whether the active standalone challenge mode has a
    /// Challenge::SpawnLevelAward path callable through SpawnChallengeAwardForTest.</summary>
    public bool CanSpawnChallengeAwardForTest =>
        !IsAdventureMode && (BeghouledActive || SeeingStarsActive || SlotMachineActive || IsVasebreakerPuzzleMode);

    /// <summary>v118-coin selftest only: invoke the real Challenge::SpawnLevelAward implementation
    /// of the active standalone challenge mode. I,Zombie is brain-driven and ZQ is a separate
    /// scene, so neither is dispatched here.</summary>
    public bool SpawnChallengeAwardForTest(int gridX = 0, int gridY = 0)
    {
        if (IsAdventureMode) return false;
        if (BeghouledActive) { BeghouledSpawnLevelAward(gridX, gridY); return true; }
        if (SeeingStarsActive) { SpawnSeeingStarsAward(gridX, gridY); return true; }
        if (SlotMachineActive) { SpawnSlotMachineLevelAward(); return true; }
        if (IsVasebreakerPuzzleMode) { ScaryPotterSpawnLevelAward(gridX, gridY); return true; }
        return false;
    }
}
