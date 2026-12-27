using System;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class LevelScene
{
    /// <summary>
    /// R166 focused headless gate: `--headless -- --level=3-2 --start-phase=battle --selftest-mode-unlock`
    /// (and --level=4-6). Uses the real LevelRuntime on a fresh profile: wave <=5 makes a normal
    /// Rand(30000) loot roll with no unlock present; wave >5 drops COIN_PRESENT_MINIGAMES on 3-2
    /// / COIN_PRESENT_PUZZLE_MODE on 4-6 without drawing Rand(30000); a second present does not
    /// spawn while one is on the board; only picking the present (CollectCoinAt -> next Step ->
    /// Coin::Collect flag write) sets and persists the mode flag; afterwards no present recurs.
    /// </summary>
    private void RunModeUnlockSelfTest()
    {
        GD.Print($"LEVEL MODE UNLOCK SELFTEST begin level={_definition.Id} index={_definition.Index} phase={_runtime.Phase}");
        var profile = UserProfileStore.LoadOrCreate();
        Check("R166 fresh profile: all three mode flags false",
            !profile.HasUnlockedMinigames && !profile.HasUnlockedPuzzleMode && !profile.HasUnlockedSurvivalMode);
        Check("R166 fresh profile: all three modes locked",
            !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Minigames) &&
            !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Puzzle) &&
            !ModeUnlockRules.IsModeUnlocked(profile, ModeUnlockKind.Survival));
        var index = _definition.Index;
        var is32 = index == ModeUnlockRules.MinigamesAdventureIndex;
        var is46 = index == ModeUnlockRules.PuzzleAdventureIndex;
        Check("R166 level is first-time Adventure 3-2 (index 22) or 4-6 (index 36)",
            _definition.Type == "adventure" && (is32 || is46));
        Check("R166 start-phase=battle runtime is in Battle phase", _runtime.Phase == LevelPhase.Battle);
        if (!(is32 || is46) || _runtime.Phase != LevelPhase.Battle)
        {
            FinishModeUnlockSelfTest();
            return;
        }
        // The gameplay option "Auto Collect" may be enabled in the shared appdata. Turn it off
        // for this probe so the present stays uncollected until the real CollectCoinAt click.
        MenuSettings.EnsureLoaded();
        var prevAutoCollect = MenuSettings.AutoCollect;
        MenuSettings.AutoCollect = false;
        var kind = is32 ? CoinKind.PresentMinigames : CoinKind.PresentPuzzleMode;
        var mode = is32 ? ModeUnlockKind.Minigames : ModeUnlockKind.Puzzle;
        int PresentCount() => _runtime.Coins.Count(coin => coin.Kind == kind);

        // wave <= 5: ordinary DropLootPiece roll, never the unlock present.
        _runtime.SetWaveIndexForTest(ModeUnlockRules.MidwaveThreshold);
        var rollsBefore = _runtime.CoinDropRollCount;
        _runtime.RequestLootPiece(400f, 300f, 100, ZombieLootReason.NormalDeath);
        Check("R166 wave<=5: no unlock present spawned", PresentCount() == 0);
        Check("R166 wave<=5: normal Rand(30000) loot roll still consumed", _runtime.CoinDropRollCount == rollsBefore + 1);

        // wave > 5: unlock present replaces the whole roll and returns before Rand(30000).
        _runtime.SetWaveIndexForTest(ModeUnlockRules.MidwaveThreshold + 1);
        rollsBefore = _runtime.CoinDropRollCount;
        var coinsBefore = _runtime.Coins.Count;
        _runtime.RequestLootPiece(400f, 300f, 100, ZombieLootReason.NormalDeath);
        Check($"R166 first-time {_definition.Id} wave>5: one {kind} present spawned", PresentCount() == 1 && _runtime.Coins.Count == coinsBefore + 1);
        Check("R166 unlock present skipped Rand(30000) (roll count unchanged)", _runtime.CoinDropRollCount == rollsBefore);
        var beforePick = UserProfileStore.LoadOrCreate();
        Check("R166 spawning does not set flag before pickup", !ModeUnlockRules.IsModeUnlocked(beforePick, mode));

        // A second DropLootPiece while the present still exists does not add another present:
        // CountCoinByType != 0 makes the source fall through to the regular roll.
        rollsBefore = _runtime.CoinDropRollCount;
        _runtime.RequestLootPiece(420f, 320f, 100, ZombieLootReason.NormalDeath);
        Check("R166 present already on board: no duplicate; normal roll consumed",
            PresentCount() == 1 && _runtime.CoinDropRollCount == rollsBefore + 1);

        // Pick it: CollectCoinAt is the real Coin::MouseDown path; UpdateCoins on the next
        // 100Hz Step runs the unlock flag write and removes the present.
        // Make sure the present is still standing uncollected before the click (Auto Collect off).
        Check("R166 present waits uncollected before the click", !_runtime.Coins.Any(coin => coin.Kind == kind && coin.Collected));
        var picked = _runtime.CollectCoinAt(new Vector2(470f, 300f));
        Check("R166 click inside present hit box marks it Collected", picked && _runtime.Coins.Any(coin => coin.Kind == kind && coin.Collected));
        var justPicked = UserProfileStore.LoadOrCreate();
        Check("R166 flag still not persisted before the Collect tick", !ModeUnlockRules.IsModeUnlocked(justPicked, mode));
        _runtime.Step();
        var afterPick = UserProfileStore.LoadOrCreate();
        var flagOk = is32 ? afterPick.HasUnlockedMinigames : afterPick.HasUnlockedPuzzleMode;
        Check($"R166 pickup sets persisted profile flag for {mode}", flagOk && ModeUnlockRules.IsModeUnlocked(afterPick, mode));
        Check("R166 pickup removes the present coin from the board", PresentCount() == 0);
        Check("R166 picking on 3-2 only unlocks Mini-Games (not Puzzle/Survival)",
            is32 ? afterPick.HasUnlockedPuzzleMode == false && afterPick.HasUnlockedSurvivalMode == false
                 : afterPick.HasUnlockedMinigames == false && afterPick.HasUnlockedSurvivalMode == false);
        Check("R166 post-pick phase remains Battle", _runtime.Phase == LevelPhase.Battle);

        // Once unlocked, the same level never shows the unlock present again; a normal roll occurs.
        if (_runtime.Phase == LevelPhase.Battle)
        {
            rollsBefore = _runtime.CoinDropRollCount;
            _runtime.RequestLootPiece(400f, 300f, 100, ZombieLootReason.NormalDeath);
            Check("R166 after unlock: no present recurs; regular Rand(30000) roll consumed",
                PresentCount() == 0 && _runtime.CoinDropRollCount == rollsBefore + 1);
        }
        else Check("R166 post-pick phase is Battle for recurrence check", false);
        MenuSettings.AutoCollect = prevAutoCollect;
        FinishModeUnlockSelfTest();
    }

    private void FinishModeUnlockSelfTest()
    {
        GD.Print($"LEVEL MODE UNLOCK SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }
}
