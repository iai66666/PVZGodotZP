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
        var artBefore = _audio.CueLog.Count(cue => cue == "art_challenge");
        var chimeBefore = _audio.CueLog.Count(cue => cue == "chime");
        _runtime.RequestLootPiece(400f, 300f, 100, ZombieLootReason.NormalDeath);
        Check($"R166 first-time {_definition.Id} wave>5: one {kind} present spawned", PresentCount() == 1 && _runtime.Coins.Count == coinsBefore + 1);
        Check("R166 unlock present skipped Rand(30000) (roll count unchanged)", _runtime.CoinDropRollCount == rollsBefore);
        Check("R167 drop plays FOLEY_ART_CHALLENGE exactly once (cue=art_challenge)", _audio.CueLog.Count(cue => cue == "art_challenge") == artBefore + 1);
        Check("R167 drop plays FOLEY_CHIME exactly once (Coin::PlayLaunchSound, cue=chime)", _audio.CueLog.Count(cue => cue == "chime") == chimeBefore + 1);
        var beforePick = UserProfileStore.LoadOrCreate();
        Check("R166 spawning does not set flag before pickup", !ModeUnlockRules.IsModeUnlocked(beforePick, mode));

        // A second DropLootPiece while the present still exists does not add another present:
        // CountCoinByType != 0 makes the source fall through to the regular roll.
        rollsBefore = _runtime.CoinDropRollCount;
        _runtime.RequestLootPiece(420f, 320f, 100, ZombieLootReason.NormalDeath);
        Check("R166 present already on board: no duplicate; normal roll consumed",
            PresentCount() == 1 && _runtime.CoinDropRollCount == rollsBefore + 1);

        // R167: let the present land first so the real landed presentation state exists (glow +
        // bobbing down-arrow flag). Natural Coin::UpdateFall physics/RNG, no test shortcut.
        var landGuard = 0;
        CoinToken landedCoin = default;
        for (; landGuard < 400; landGuard++)
        {
            _runtime.Step();
            var tokens = _runtime.Coins.Where(c => c.Kind == kind).ToList();
            if (tokens.Count == 0) break;
            if (tokens[0].HitGround) { landedCoin = tokens[0]; break; }
        }
        Check("R167 present lands on the lawn (HitGround)", landedCoin.Kind == kind && landedCoin.HitGround);
        Check("R167 landed present owns PARTICLE_AWARD_PICKUP_ARROW (HasBouncyArrow, CoinGetsBouncyArrow true)", landedCoin.HasBouncyArrow);
        Check("R167 landed present is still uncollected, no fade, landed-tick clock running",
            !landedCoin.Collected && landedCoin.FadeTicks == 0 && landedCoin.DisappearCounter >= 1);
        var landCounterBefore = landedCoin.DisappearCounter;
        for (var i = 0; i < 5; i++) _runtime.Step();
        var agedCoin = _runtime.Coins.FirstOrDefault(c => c.Kind == kind);
        Check("R167 present stays standing (no auto-despawn) while glow arrow bob clock advances",
            agedCoin.Kind == kind && !agedCoin.Collected && agedCoin.DisappearCounter > landCounterBefore && agedCoin.FadeTicks == 0);

        // Pick it: CollectCoinAt is the real Coin::MouseDown path. R167: click plays FOLEY_PRIZE,
        // opens the present; the next 100Hz Step persists the flag and starts the advice flight.
        var prizeBefore = _audio.CueLog.Count(cue => cue == "prize");
        var readyCoin = _runtime.Coins.First(c => c.Kind == kind);
        // Pick a point inside the present hit rect but outside the gold coin that the duplicate-roll
        // probe dropped on top of it (newer gold would win the topmost scan at the exact centre).
        var picked = _runtime.CollectCoinAt(new Vector2(readyCoin.X + 60f, readyCoin.Y + 2f));
        Check("R166 click inside present hit box marks it Collected", picked && _runtime.Coins.Any(coin => coin.Kind == kind && coin.Collected));
        Check("R167 pickup plays FOLEY_PRIZE exactly once (cue=prize)", _audio.CueLog.Count(cue => cue == "prize") == prizeBefore + 1);
        var justPicked = UserProfileStore.LoadOrCreate();
        Check("R166 flag still not persisted before the Collect tick", !ModeUnlockRules.IsModeUnlocked(justPicked, mode));
        _runtime.Step();
        var afterPick = UserProfileStore.LoadOrCreate();
        var flagOk = is32 ? afterPick.HasUnlockedMinigames : afterPick.HasUnlockedPuzzleMode;
        Check($"R166 pickup sets persisted profile flag for {mode}", flagOk && ModeUnlockRules.IsModeUnlocked(afterPick, mode));
        var afterFirstStep = _runtime.Coins.FirstOrDefault(c => c.Kind == kind);
        Check("R167 pickup opens the present (PRESENTOPEN): still on board, Collected, flies left toward (35,487)",
            PresentCount() == 1 && afterFirstStep.Collected && afterFirstStep.X < readyCoin.X && afterFirstStep.Y > readyCoin.Y);
        Check("R166 picking on 3-2 only unlocks Mini-Games (not Puzzle/Survival)",
            is32 ? afterPick.HasUnlockedPuzzleMode == false && afterPick.HasUnlockedSurvivalMode == false
                 : afterPick.HasUnlockedMinigames == false && afterPick.HasUnlockedSurvivalMode == false);
        Check("R166 post-pick phase remains Battle", _runtime.Phase == LevelPhase.Battle);

        // R167: after the opened present's flight reaches pre-move distance < 15, the original
        // tall advice is displayed once (UNLOCKED_MINIGAMES / UNLOCKED_PUZZLE_MODE).
        var adviceKey = is32 ? "UNLOCKED_MINIGAMES" : "UNLOCKED_PUZZLE_MODE";
        var expectedAdvice = _loc.IsChinese
            ? (is32 ? "迷你游戏解锁！ 可从主菜单中进入该模式！" : "解谜模式解锁！ 可从主菜单中进入该模式！")
            : (is32 ? "Mini-games unlocked!\nPlay them from the main menu!" : "Puzzle mode unlocked!\nPlay it from the main menu!");
        var adviceShownBefore = _runtime.BoardAdviceShownCount;
        var flightTicks = 0;
        while (_runtime.BoardAdviceKey != adviceKey && flightTicks < 400)
        {
            _runtime.Step();
            flightTicks++;
        }
        var shownCoin = _runtime.Coins.FirstOrDefault(c => c.Kind == kind);
        Check("R167 opened present flight triggers original unlock advice after crossing distance<15", _runtime.BoardAdviceKey == adviceKey && flightTicks > 0 && flightTicks <= 150);
        Check("R167 advice is MESSAGE_STYLE_HINT_TALL_UNLOCKMESSAGE: tall style, 500 ticks, shown once",
            _runtime.BoardAdviceTallUnlock && _runtime.BoardAdviceTicksRemaining == 500 && _runtime.BoardAdviceShownCount == adviceShownBefore + 1);
        Check("R167 advice key resolves to original LawnStrings text exactly", _loc.Text(adviceKey, string.Empty) == expectedAdvice);
        Check("R167 opened present rests at the (35,487) advice destination while the message is displayed",
            shownCoin.Kind == kind && shownCoin.Collected && MathF.Abs(shownCoin.X - 35f) < 15f && MathF.Abs(shownCoin.Y - 487f) < 15f);
        Check("R167 opened present remains on the board during its advice", PresentCount() == 1 && !_runtime.Coins.Any(c => c.Kind == kind && !c.Collected));

        // Once unlocked, the same level never shows another unlock present; a normal roll occurs.
        if (_runtime.Phase == LevelPhase.Battle)
        {
            rollsBefore = _runtime.CoinDropRollCount;
            _runtime.RequestLootPiece(400f, 300f, 100, ZombieLootReason.NormalDeath);
            Check("R166 after unlock: no new present recurs; regular Rand(30000) roll consumed",
                PresentCount() == 1 && !_runtime.Coins.Any(c => c.Kind == kind && !c.Collected) && _runtime.CoinDropRollCount == rollsBefore + 1);
        }
        else Check("R166 post-pick phase is Battle for recurrence check", false);

        // R167 advice lifetime: MessageWidget HINT_TALL_UNLOCKMESSAGE duration=500 ticks.
        var adviceSteps = 0;
        while (_runtime.BoardAdviceTicksRemaining > 1 && adviceSteps < 499)
        {
            _runtime.Step();
            adviceSteps++;
        }
        Check("R167 tall advice persists through 499 of its 500 ticks while the opened present waits",
            _runtime.BoardAdviceTicksRemaining == 1 && _runtime.BoardAdviceKey == adviceKey && PresentCount() == 1);
        _runtime.Step();
        Check("R167 after the 500th tick the advice clears and the opened present is removed (Die)",
            _runtime.BoardAdviceTicksRemaining == 0 && _runtime.BoardAdviceKey.Length == 0 &&
            !_runtime.BoardAdviceTallUnlock && PresentCount() == 0);

        MenuSettings.AutoCollect = prevAutoCollect;
        FinishModeUnlockSelfTest();
    }

    private void FinishModeUnlockSelfTest()
    {
        GD.Print($"LEVEL MODE UNLOCK SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }
}