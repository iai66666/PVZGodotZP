using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 Beghouled / Beghouled Twist (original Challenge.cpp 411-889, 1132-1375, 1856-1888,
/// 2087-2120, 3236-3306). Dedicated 8x5 board of plant actors; no regular seed planting, no
/// lawn mowers; 40-wave zombie schedule (ZOMBIE/CONE/PAIL/DOOR/FOOTBALL/NEWSPAPER, first wave
/// at 1800 ticks); score 75 match groups wins. The 4/5 seed-bank cards are added by
/// BeghouledScore after the first match (Repeater 1000, Fume-shroom 500, Tall-nut 250,
/// Shuffle 100, Crater 200).
/// </summary>
public sealed partial class LevelRuntime
{
    private const int BeghouledCols = 8;
    private const int BeghouledRows = 5;
    public const int BeghouledWinningScore = 75;
    private const int BeghouledStateNormal = 0;
    private const int BeghouledStateFalling = 1;
    private const int BeghouledStateMoving = 2;
    private const int BeghouledStateNoMatches = 3;
    private const int BeghouledCounterFalling = 100;
    private const int BeghouledCounterNormal = 1500;
    private const int BeghouledCounterNoMatches = 500;
    private const int BeghouledHintFlashTicks = 300;
    private const string BeghouledShuffleId = "BEGHOULED_SHUFFLE";
    private const string BeghouledCraterId = "BEGHOULED_CRATER";
    private const string BeghouledDragAdvice = "ADVICE_BEGHOULED_DRAG_TO_MATCH_3";
    private const string BeghouledTwistAdvice = "ADVICE_BEGHOULED_TWIST_TO_MATCH_3";
    private const string BeghouledNoMovesAdvice = "ADVICE_BEGHOULED_NO_MOVES";
    private const string BeghouledMatchAdvice = "ADVICE_BEGHOULED_MATCH_3";
    private const string BeghouledAlmostAdvice = "ADVICE_BEGHOULED_ALMOST_THERE";
    private const string BeghouledSaveSunAdvice = "ADVICE_BEGHOULED_SAVE_SUN";
    private const string BeghouledUseCrater1Advice = "ADVICE_BEGHOULED_USE_CRATER_1";
    private const string BeghouledUseCrater2Advice = "ADVICE_BEGHOULED_USE_CRATER_2";

    private readonly string[,] _beghouledSeeds = new string[BeghouledCols, BeghouledRows];
    private readonly int[,] _beghouledHandles = new int[BeghouledCols, BeghouledRows];
    private readonly bool[,] _beghouledCraters = new bool[BeghouledCols, BeghouledRows];
    private readonly bool[] _beghouledUpgrades = new bool[3];
    private readonly List<ParticleEffectState> _beghouledScreenFlashes = new();
    public IReadOnlyList<ParticleEffectState> BeghouledScreenFlashes => _beghouledScreenFlashes;
    private int _beghouledScreenFlashSpawnCount;
    public int BeghouledScreenFlashSpawnCount => _beghouledScreenFlashSpawnCount;
    private bool _beghouledBankAdded;
    private bool _beghouledCraterAdvice2Shown;
    private bool _beghouledMatch3HelpShown;
    private bool _beghouledAlmostThereHelpShown;
    private bool _beghouledDragHelpShown;
    private int _beghouledOutOfMoneyCounter;
    private int _beghouledState = BeghouledStateNormal;
    private int _beghouledStateCounter;
    private int _beghouledScore;
    private int _beghouledMatchesThisMove;
    private bool _beghouledMouseCapture;
    private int _beghouledMouseDownX;
    private int _beghouledMouseDownY;
    private Vector2 _beghouledPointer;
    private bool _beghouledPointerValid;
    private int _beghouledHoverX = -1;
    private int _beghouledHoverY = -1;

    public bool BeghouledActive => _boardMode is BeghouledMode;
    public bool BeghouledTwist => BeghouledActive && string.Equals(Plan.ChallengeModeId,
        MiniGameCatalog.BeghouledTwistLevelId, StringComparison.OrdinalIgnoreCase);
    public int BeghouledScore => _beghouledScore;
    public int BeghouledState => _beghouledState;
    public int BeghouledStateCounter => _beghouledStateCounter;
    public int BeghouledMatchesThisMove => _beghouledMatchesThisMove;
    public bool BeghouledBankAdded => _beghouledBankAdded;
    public bool BeghouledMouseCapture => _beghouledMouseCapture;
    public int BeghouledHoverX => _beghouledHoverX;
    public int BeghouledHoverY => _beghouledHoverY;
    public bool BeghouledAwardDropped => _levelAwardActive || _levelAwardCollecting;

    private sealed class BeghouledMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public BeghouledMode(LevelRuntime host) => _host = host;
        public string Id => "beghouled";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        public bool UsesSkySun => false;
        public bool UsesMowers => false; // Board::InitLawnMowers 1618-1622 excludes both modes.
        public bool UsesSeedChooser => false; // ChooseSeedsOnCurrentLevel 1643-1645 returns false.
        public void InitializeBattle() => _host.InitializeBeghouledBattle();
        public void Tick() => _host.TickBeghouled();
        public bool IsCellAllowed(int gridX, int gridY) =>
            gridX >= 0 && gridX < BeghouledCols && gridY >= 0 && gridY < BeghouledRows;
        public bool CanUseCard(int slot, int gridX, int gridY) => false;
        public bool TryUseCard(int slot, int gridX, int gridY) => false;
    }

    // ---- public queries for presentation / probes -----------------------------------------
    public string BeghouledSeedAt(int x, int y) =>
        x >= 0 && x < BeghouledCols && y >= 0 && y < BeghouledRows ? _beghouledSeeds[x, y] ?? string.Empty : string.Empty;
    public bool BeghouledCraterAt(int x, int y) =>
        x >= 0 && x < BeghouledCols && y >= 0 && y < BeghouledRows && _beghouledCraters[x, y];
    public bool BeghouledUpgradePurchased(int index) =>
        index >= 0 && index < _beghouledUpgrades.Length && _beghouledUpgrades[index];
    /// <summary>EN1051 Challenge::BeghouledFlashPlant writes the plant's mEatenFlashCountdown
    /// (not mBeghouledFlashCountdown). Query the live actor state for probes.</summary>
    public int BeghouledEatenFlashAt(int x, int y)
    {
        if (x < 0 || x >= BeghouledCols || y < 0 || y >= BeghouledRows) return 0;
        var handle = _beghouledHandles[x, y];
        if (handle == 0) return 0;
        return (Bridge as ActorSceneBridge)?.FindActor(handle)?.EatenFlashCountdown ?? 0;
    }
    /// <summary>SeedBank::Draw 962-969: red while mBoard->mOutOfMoneyCounter>0 && %20<10.</summary>
    public bool BeghouledOutOfMoneyFlashOn =>
        _beghouledOutOfMoneyCounter > 0 && _beghouledOutOfMoneyCounter % 20 < 10;
    public long? BeghouledHandleAt(int x, int y) =>
        x >= 0 && x < BeghouledCols && y >= 0 && y < BeghouledRows && _beghouledHandles[x, y] != 0
            ? _beghouledHandles[x, y] : null;

    public bool BeghouledCardCost(int slot, out int cost)
    {
        cost = 0;
        if (slot < 0 || slot >= _battleCards.Count) return false;
        cost = _battleCards[slot].Cost;
        return true;
    }

    public bool BeghouledCardActive(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count) return false;
        var card = _battleCards[slot];
        switch (card.SeedId)
        {
            case "REPEATER": return !_beghouledUpgrades[0];
            case "FUME_SHROOM": return !_beghouledUpgrades[1];
            case "TALL_NUT": return !_beghouledUpgrades[2];
            case BeghouledShuffleId: return true;
            case BeghouledCraterId: return BeghouledCanClearCrater();
            default: return false;
        }
    }

    // ---- lifetime --------------------------------------------------------------------------
    private void InitializeBeghouledBattle()
    {
        Array.Clear(_beghouledSeeds);
        Array.Clear(_beghouledHandles);
        Array.Clear(_beghouledCraters);
        for (var i = 0; i < _beghouledUpgrades.Length; i++) _beghouledUpgrades[i] = false;
        _beghouledBankAdded = false;
        _beghouledCraterAdvice2Shown = false;
        _beghouledMatch3HelpShown = false;
        _beghouledAlmostThereHelpShown = false;
        _beghouledDragHelpShown = false;
        _beghouledOutOfMoneyCounter = 0;
        _beghouledState = BeghouledStateNormal;
        // EN1051 Challenge::StartLevel 488 sets mChallengeStateCounter=1500 before
        // BeghouledMakeStartBoard. BeghouledCreatePlants then calls BeghouledStartFalling(100)
        // (same in the port), so the first board tick starts FALLING/100 and the settle restores
        // 1500; the initial 1500 is the source value before that overwrite.
        _beghouledStateCounter = BeghouledCounterNormal;
        _beghouledScore = 0;
        _beghouledMatchesThisMove = 0;
        _beghouledMouseCapture = false;
        _beghouledPointerValid = false;
        _beghouledHoverX = -1;
        _beghouledHoverY = -1;
        _beghouledScreenFlashes.Clear();
        InitializeBeghouledStartBoard();
        GD.Print($"LEVEL beghouled init twist={BeghouledTwist} plants={BeghouledPlantCount()} score=0 " +
                 $"sun={_battleSun} cards={_battleCards.Count} waves={WaveCount} first={_waveCountdown} mowers=0");
        ShowBoardAdvice(BeghouledTwist ? BeghouledTwistAdvice : BeghouledDragAdvice);
    }

    private int BeghouledPlantCount()
    {
        var count = 0;
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
            if (_beghouledHandles[x, y] != 0) count++;
        return count;
    }

    /// <summary>Challenge::BeghouledMakeStartBoard 814-828 (no initial match; 40 plants).</summary>
    private void InitializeBeghouledStartBoard()
    {
        var board = new string[BeghouledCols, BeghouledRows];
        BeghouledFillHoles(board, allowMatches: false);
        if (BeghouledBoardHasMatch(board))
        {
            // Source skips plant creation if the fill somehow still has a match (assert only).
            GD.Print("LEVEL beghouled start board rejected: fill produced a match");
            return;
        }
        BeghouledCreatePlants(board);
    }

    // ---- pure board helpers ----------------------------------------------------------------
    private static string BeghouledGet(string[,] board, int x, int y) =>
        x < 0 || x >= BeghouledCols || y < 0 || y >= BeghouledRows ? string.Empty : board[x, y] ?? string.Empty;

    private static int BeghouledHorizontalMatchLength(string[,] board, int x, int y)
    {
        var seed = BeghouledGet(board, x, y);
        if (seed.Length == 0 || BeghouledGet(board, x - 1, y) == seed) return 0;
        var length = 1;
        while (BeghouledGet(board, x + length, y) == seed) length++;
        return length;
    }

    private static int BeghouledVerticalMatchLength(string[,] board, int x, int y)
    {
        var seed = BeghouledGet(board, x, y);
        if (seed.Length == 0 || BeghouledGet(board, x, y - 1) == seed) return 0;
        var length = 1;
        while (BeghouledGet(board, x, y + length) == seed) length++;
        return length;
    }

    private static bool BeghouledBoardHasMatch(string[,] board)
    {
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
            if (BeghouledHorizontalMatchLength(board, x, y) >= 3 ||
                BeghouledVerticalMatchLength(board, x, y) >= 3) return true;
        return false;
    }

    private bool BeghouledIsValidMove(string[,] board, int fromX, int fromY, int toX, int toY)
    {
        // Original bounds checks use > BEGHOULED_MAX_GRIDSIZE (8/5) while the board is 8x5;
        // only 0..7/0..4 can ever hold a seed, so the observable result is identical.
        if (fromX < 0 || fromX >= BeghouledCols || fromY < 0 || fromY >= BeghouledRows ||
            toX < 0 || toX >= BeghouledCols || toY < 0 || toY >= BeghouledRows) return false;
        if (_beghouledCraters[fromX, fromY] || _beghouledCraters[toX, toY]) return false;
        var fromSeed = board[fromX, fromY] ?? string.Empty;
        var toSeed = board[toX, toY] ?? string.Empty;
        if (fromSeed.Length == 0) return false;
        board[fromX, fromY] = toSeed;
        board[toX, toY] = fromSeed;
        var valid = BeghouledBoardHasMatch(board);
        board[fromX, fromY] = fromSeed;
        board[toX, toY] = toSeed;
        return valid;
    }

    private static bool BeghouledTwistValidMove(string[,] board, int gridX, int gridY)
    {
        if (gridX < 0 || gridX > 6 || gridY < 0 || gridY > 3) return false;
        return BeghouledGet(board, gridX, gridY).Length != 0 &&
               BeghouledGet(board, gridX + 1, gridY).Length != 0 &&
               BeghouledGet(board, gridX, gridY + 1).Length != 0 &&
               BeghouledGet(board, gridX + 1, gridY + 1).Length != 0;
    }

    private static void BeghouledTwistRotate(string[,] board, int x, int y)
    {
        var s1 = board[x, y];
        var s2 = board[x + 1, y];
        var s3 = board[x, y + 1];
        var s4 = board[x + 1, y + 1];
        board[x + 1, y] = s1;
        board[x + 1, y + 1] = s2;
        board[x, y + 1] = s4;
        board[x, y] = s3;
    }

    private static bool BeghouledTwistMoveCausesMatch(string[,] board, int gridX, int gridY)
    {
        if (!BeghouledTwistValidMove(board, gridX, gridY)) return false;
        var s1 = board[gridX, gridY];
        var s2 = board[gridX + 1, gridY];
        var s3 = board[gridX, gridY + 1];
        var s4 = board[gridX + 1, gridY + 1];
        board[gridX + 1, gridY] = s1;
        board[gridX + 1, gridY + 1] = s2;
        board[gridX, gridY + 1] = s4;
        board[gridX, gridY] = s3;
        var hasMatch = BeghouledBoardHasMatch(board);
        board[gridX, gridY] = s1;
        board[gridX + 1, gridY] = s2;
        board[gridX, gridY + 1] = s3;
        board[gridX + 1, gridY + 1] = s4;
        return hasMatch;
    }

    private bool BeghouledCheckForPossibleMoves(string[,] board)
    {
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
        {
            if (BeghouledTwist)
            {
                if (BeghouledTwistMoveCausesMatch(board, x, y)) return true;
            }
            else
            {
                if (BeghouledIsValidMove(board, x, y, x + 1, y) ||
                    BeghouledIsValidMove(board, x, y, x, y + 1)) return true;
            }
        }
        return false;
    }

    /// <summary>Challenge::BeghouledPickSeed 735-780: candidate order and upgrade mapping.</summary>
    private string BeghouledPickSeed(string[,] board, int gridX, int gridY, bool allowMatches)
    {
        var picks = new List<string>(6);
        for (var i = 0; i < 6; i++)
        {
            var seed = i switch
            {
                0 => "PUFF_SHROOM",
                1 => "STARFRUIT",
                2 => "MAGNET_SHROOM",
                3 => "SNOW_PEA",
                4 => "WALL_NUT",
                _ => "PEASHOOTER",
            };
            if (_beghouledUpgrades[0] && seed == "PEASHOOTER") seed = "REPEATER";
            if (_beghouledUpgrades[1] && seed == "PUFF_SHROOM") seed = "FUME_SHROOM";
            if (_beghouledUpgrades[2] && seed == "WALL_NUT") seed = "TALL_NUT";
            board[gridX, gridY] = seed;
            if (allowMatches || !BeghouledBoardHasMatch(board)) picks.Add(seed);
        }
        board[gridX, gridY] = string.Empty;
        if (picks.Count == 0) return string.Empty;
        return picks[_rng.NextBelow(picks.Count)];
    }

    private void BeghouledFillHoles(string[,] board, bool allowMatches)
    {
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            if (string.IsNullOrEmpty(board[x, y]) && !_beghouledCraters[x, y])
                board[x, y] = BeghouledPickSeed(board, x, y, allowMatches);
        }
    }

    // ---- actor board synchronization -------------------------------------------------------
    private int BeghouledSpawnPlant(string seedId, int column, int row, int x, int y)
    {
        var plant = Data.GetPlant(seedId);
        if (!Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId))
        {
            GD.PrintErr($"LEVEL beghouled unknown plant actor seed={seedId}");
            return 0;
        }
        var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, row, true, false,
            string.Empty, Array.Empty<string>()));
        return handle.Id;
    }

    /// <summary>Challenge::BeghouledCreatePlants 796-812: new plants (old cell SEED_NONE) fall in
    /// from y=80-100 per new plant in the column, bottom cell first.</summary>
    private void BeghouledCreatePlants(string[,] newBoard)
    {
        for (var x = 0; x < BeghouledCols; x++)
        {
            var fallY = 80;
            for (var y = BeghouledRows - 1; y >= 0; y--)
            {
                var seed = newBoard[x, y] ?? string.Empty;
                if (seed.Length == 0) continue;
                if (!string.IsNullOrEmpty(_beghouledSeeds[x, y])) continue;
                fallY -= 100;
                var handle = BeghouledSpawnPlant(seed, x, y, BoardGeometry.GridToPixelX(x), fallY);
                _beghouledSeeds[x, y] = seed;
                _beghouledHandles[x, y] = handle;
                Audio.PlayCue("plant_placed");
                BeghouledStartFalling(BeghouledStateFalling);
            }
        }
    }

    private void BeghouledSetActorRow(int handle, int row)
    {
        if (handle == 0) return;
        var actor = (Bridge as ActorSceneBridge)?.FindActor(handle);
        if (actor != null) actor.Row = row;
    }

    private void BeghouledOffsetActor(int handle, float dx, float dy)
    {
        if (handle == 0) return;
        var actor = (Bridge as ActorSceneBridge)?.FindActor(handle);
        if (actor == null) return;
        actor.X += dx;
        actor.Y += dy;
    }

    private void KillBeghouledPlantAt(int x, int y)
    {
        if (x < 0 || x >= BeghouledCols || y < 0 || y >= BeghouledRows) return;
        var handle = _beghouledHandles[x, y];
        _beghouledHandles[x, y] = 0;
        _beghouledSeeds[x, y] = string.Empty;
        if (handle != 0)
            Bridge.Remove(new ActorSceneHandle(handle, string.Empty, 0f, 0f, 0, false));
    }

    /// <summary>Challenge::UpdateBeghouledPlant 1132-1172: move actors toward their cell origins.
    /// MOVING uses 3 px/tick; FALLING/NORMAL use the 90..30 ease-in curve 1..20 px/tick.</summary>
    private bool BeghouledAnimatePlants()
    {
        var moving = false;
        var bridge = Bridge as ActorSceneBridge;
        if (bridge == null) return false;
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            var handle = _beghouledHandles[x, y];
            if (handle == 0) continue;
            var actor = bridge.FindActor(handle);
            if (actor == null || !actor.IsAlive) continue;
            var targetX = BoardGeometry.GridToPixelX(x);
            var targetY = BoardGeometry.GridToPixelY(x, y, Plan.Terrain);
            var curX = (int)MathF.Round(actor.X);
            var curY = (int)MathF.Round(actor.Y);
            var diffX = targetX - curX;
            var diffY = targetY - curY;
            if (diffX == 0 && diffY == 0) continue;
            var delta = _beghouledState == BeghouledStateMoving ? 3 : BeghouledEaseInDelta(_beghouledStateCounter);
            var stepX = diffX > 0 ? Math.Min(delta, diffX) : diffX < 0 ? -Math.Min(delta, -diffX) : 0;
            var stepY = diffY > 0 ? Math.Min(delta, diffY) : diffY < 0 ? -Math.Min(delta, -diffY) : 0;
            actor.X = curX + stepX;
            actor.Y = curY + stepY;
            moving = true;
        }
        return moving;
    }

    private static int BeghouledEaseInDelta(int counter)
    {
        if (counter >= 90) return 1;
        if (counter <= 30) return 20;
        var t = (90 - counter) / 60f;
        return 1 + (int)MathF.Round(19f * t * t);
    }

    // ---- eaten plants / craters ------------------------------------------------------------
    /// <summary>Original Zombie::EatPlant -> Zombie.cpp 7122 Challenge::ZombieAtePlant 1871-1888.
    /// The board only loses plants to zombies or to our own shuffles/matches/upgrades; tracked
    /// handles are cleared when WE remove a plant, so any dead/missing tracked actor was eaten.</summary>
    private void BeghouledReconcileEatenPlants()
    {
        var bridge = Bridge as ActorSceneBridge;
        if (bridge == null) return;
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            var handle = _beghouledHandles[x, y];
            if (handle == 0) continue;
            var actor = bridge.FindActor(handle);
            if (actor != null && actor.IsAlive) continue;
            GD.Print($"LEVEL beghouled plant eaten cell=({x},{y}) seed={_beghouledSeeds[x, y]} " +
                     $"tick={BattleTick}");
            _beghouledHandles[x, y] = 0;
            _beghouledSeeds[x, y] = string.Empty;
            BeghouledCraterCell(x, y);
        }
    }

    private void BeghouledCraterCell(int x, int y)
    {
        if (_beghouledCraters[x, y]) return;
        _beghouledCraters[x, y] = true;
        if (_beghouledBankAdded && _battleCards.Count == 4)
        {
            AddBeghouledCard(BeghouledCraterId, 200);
            ShowBoardAdvice(BeghouledUseCrater1Advice);
        }
        BeghouledCheckStuckState();
        BeghouledUpdateCraters();
    }

    public bool BeghouledCanClearCrater()
    {
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
            if (_beghouledCraters[x, y]) return true;
        return false;
    }

    /// <summary>Original Challenge::DrawBeghouled 2100-2105 skips the Twist overlay while
    /// MouseHitTest is on a Coin (money / sun / level-award coin).</summary>
    public Vector2 BeghouledPointer => _beghouledPointer;
    public bool BeghouledPointerHitsCoinOrSun()
    {
        if (!_beghouledPointerValid) return false;
        return LatestHitCoinIndex(_beghouledPointer) >= 0 || LatestHitSunIndex(_beghouledPointer) >= 0;
    }

    /// <summary>Challenge::BeghouledClearCrater 583-603 (outer loop MAX_GRID_SIZE_X 9, but
    /// column 8 never holds a crater).</summary>
    private void BeghouledClearCrater(int count)
    {
        if (BoardAdviceKey is BeghouledUseCrater1Advice or BeghouledUseCrater2Advice) ClearBoardAdvice();
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            if (!_beghouledCraters[x, y]) continue;
            _beghouledCraters[x, y] = false;
            if (--count == 0)
            {
                BeghouledUpdateCraters();
                return;
            }
        }
    }

    /// <summary>Challenge::BeghouledUpdateCraters 573-581: only gates the 5th packet's active
    /// state. The custom HUD computes BeghouledCardActive from BeghouledCanClearCrater directly.
    /// </summary>
    private void BeghouledUpdateCraters() { }

    // ---- falling / populate ----------------------------------------------------------------
    private void BeghouledStartFalling(int state)
    {
        _beghouledState = state;
        _beghouledStateCounter = BeghouledCounterFalling;
        if (BoardAdviceKey == BeghouledNoMovesAdvice) ClearBoardAdvice();
    }

    /// <summary>Challenge::BeghouledFallIntoSquare 539-557.</summary>
    private void BeghouledFallIntoSquare(int x, int holeY)
    {
        if (_beghouledCraters[x, holeY]) return;
        for (var y = holeY - 1; y >= 0; y--)
        {
            var handle = _beghouledHandles[x, y];
            if (handle == 0) continue;
            _beghouledHandles[x, holeY] = handle;
            _beghouledSeeds[x, holeY] = _beghouledSeeds[x, y];
            _beghouledHandles[x, y] = 0;
            _beghouledSeeds[x, y] = string.Empty;
            BeghouledSetActorRow(handle, holeY);
            BeghouledStartFalling(BeghouledStateFalling);
            break;
        }
    }

    /// <summary>Challenge::BeghouledMakePlantsFall 559-571 (bottom-up, column-major).</summary>
    private void BeghouledMakePlantsFall()
    {
        for (var y = BeghouledRows - 1; y >= 0; y--)
        for (var x = 0; x < BeghouledCols; x++)
            if (string.IsNullOrEmpty(_beghouledSeeds[x, y])) BeghouledFallIntoSquare(x, y);
    }

    /// <summary>Challenge::BeghouledPopulateBoard 830-846: refill holes twice when the first
    /// fill leaves no possible move, then create actors only for the newly filled cells.</summary>
    private void BeghouledPopulateBoard()
    {
        var allowCascades = BeghouledBoardHasMatch(_beghouledSeeds);
        var filled = new string[BeghouledCols, BeghouledRows];
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Array.Copy(_beghouledSeeds, filled, _beghouledSeeds.Length);
            BeghouledFillHoles(filled, allowCascades);
            if (BeghouledCheckForPossibleMoves(filled)) break;
        }
        BeghouledCreatePlants(filled);
    }

    // ---- scoring / matching ----------------------------------------------------------------
    /// <summary>Challenge::BeghouledRemoveMatches 674-695. The passed board snapshot stays
    /// unchanged for the whole scan (source behavior): a run killed horizontally is still
    /// counted by a vertical run in the same original board; only live plants are removed.</summary>
    private void BeghouledRemoveMatches()
    {
        var board = (string[,])_beghouledSeeds.Clone();
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
        {
            var horLength = BeghouledHorizontalMatchLength(board, x, y);
            if (horLength >= 3)
            {
                BeghouledRemoveHorizontalMatch(board, x, y);
                BeghouledScoreMatch(x, y, horLength, true);
            }
            var verLength = BeghouledVerticalMatchLength(board, x, y);
            if (verLength >= 3)
            {
                BeghouledRemoveVerticalMatch(board, x, y);
                BeghouledScoreMatch(x, y, verLength, false);
            }
        }
    }

    private void BeghouledRemoveHorizontalMatch(string[,] board, int gridX, int gridY)
    {
        var seed = BeghouledGet(board, gridX, gridY);
        var x = gridX;
        do
        {
            KillBeghouledPlantAt(x, gridY);
            x++;
        } while (BeghouledGet(board, x, gridY) == seed);
    }

    private void BeghouledRemoveVerticalMatch(string[,] board, int gridX, int gridY)
    {
        var seed = BeghouledGet(board, gridX, gridY);
        var y = gridY;
        do
        {
            KillBeghouledPlantAt(gridX, y);
            y++;
        } while (BeghouledGet(board, gridX, y) == seed);
    }

    /// <summary>Challenge::BeghouledScore 605-672.</summary>
    private void BeghouledScoreMatch(int gridX, int gridY, int numPlants, bool horizontal)
    {
        Audio.PlayCue("art_challenge"); // FOLEY_ART_CHALLENGE
        var posX = (float)BoardGeometry.GridToPixelX(gridX);
        var posY = (float)BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain);
        var offset = numPlants == 3 ? 80f : numPlants == 4 ? 120f : 160f;
        if (horizontal) posX += offset; else posY += offset;
        _beghouledScore++;
        if (!_beghouledBankAdded)
        {
            _beghouledBankAdded = true;
            AddBeghouledUpgradeCard("REPEATER", 0, 1000);
            AddBeghouledUpgradeCard("FUME_SHROOM", 1, 500);
            AddBeghouledUpgradeCard("TALL_NUT", 2, 250);
            AddBeghouledCard(BeghouledShuffleId, 100);
            ShowBoardAdvice(BeghouledSaveSunAdvice);
            if (BeghouledCanClearCrater()) AddBeghouledCard(BeghouledCraterId, 200);
            GD.Print($"LEVEL beghouled bank opened cards={_battleCards.Count} score={_beghouledScore} " +
                     $"crater={BeghouledCanClearCrater()}");
        }
        else
        {
            // EN1051 Challenge::BeghouledScore 868-879 + Board::DisplayAdvice 1967-1979:
            // ADVICE_BEGHOULED_MATCH_3 is only attempted when no advice is displayed and its
            // help bit is unset; ADVICE_ALMOST_THERE is one-shot through its own help bit.
            // Non-help ADVICE_NONE messages (SAVE_SUN etc.) never consume these bits.
            if (BoardAdviceTicksRemaining <= 0 && !_beghouledMatch3HelpShown)
            {
                _beghouledMatch3HelpShown = true;
                var template = Assets.Localization.Text(BeghouledMatchAdvice, "Match {SCORE} more to win");
                ShowBoardAdviceText(BeghouledMatchAdvice,
                    template.Replace("{SCORE}", BeghouledWinningScore.ToString(), StringComparison.Ordinal));
            }
            if (_beghouledScore >= BeghouledWinningScore - 5 && !_beghouledAlmostThereHelpShown)
            {
                _beghouledAlmostThereHelpShown = true;
                ShowBoardAdvice(BeghouledAlmostAdvice);
            }
        }
        if (_beghouledScore >= BeghouledWinningScore)
        {
            _beghouledScore = BeghouledWinningScore;
            BeghouledSpawnLevelAward(gridX, gridY);
            ClearBoardAdvice();
        }
        else
        {
            var numSuns = numPlants - 2 + _beghouledMatchesThisMove;
            if (numPlants >= 5) numSuns += 2;
            numSuns = Math.Clamp(numSuns, 1, 5);
            for (var i = 0; i < numSuns; i++)
                BeghouledSpawnSunCoinMotion(posX + 20f * i - 10f, posY);
            GD.Print($"LEVEL beghouled match grid=({gridX},{gridY}) len={numPlants} " +
                     $"h={horizontal} score={_beghouledScore} suns={numSuns} " +
                     $"matchesThisMove={_beghouledMatchesThisMove}");
        }
        _beghouledMatchesThisMove++;
    }

    /// <summary>Original AddCoin(COIN_SUN, COIN_MOTION_COIN) from the score position: three
    /// shared-RNG draws per sun (CoinInitialize 176-270), no money value.</summary>
    private void BeghouledSpawnSunCoinMotion(float topLeftX, float topLeftY)
    {
        // AddCoin's first-time-1-1 advice never applies (non-adventure).
        var velocityY = -3.0f - (float)_rng.NextFloatRange(2.0);
        var velocityX = -0.5f + (float)_rng.NextFloatRange(1.0);
        var groundTop = Math.Clamp(topLeftY + CoinRules.GroundOffset +
            _rng.NextBelow(CoinRules.GroundRandomRange),
            (float)CoinRules.GroundClampMin, (float)CoinRules.GroundClampMax);
        var value = EffectiveSunValue(25);
        var sun = new SunToken(_nextSunId++,
            topLeftX + SunCoinRules.SunCenterOffset, topLeftY + SunCoinRules.SunCenterOffset,
            groundTop + SunCoinRules.SunCenterOffset, velocityY, value, Age: 0,
            Falling: false, Collected: false, VelocityX: velocityX,
            Scale: SunCoinRules.SunScaleForValue(value), FromPlant: false, Grounded: false,
            FadeTicks: 0, FromCoinMotion: true, DrawOrder: NextCoinDrawOrder());
        _suns.Add(AutoCollectSunIfEnabled(sun));
    }

    /// <summary>EN 1051 Challenge::SpawnLevelAward 2252-2284 for the standalone challenge page:
    /// COIN_TROPHY on first clear even when it is the 48th trophy, COIN_AWARD_MONEY_BAG on a
    /// replay. BeginLevelAward owns the single FOLEY_SPAWN_SUN before the coin RNG; the award
    /// origin is cell+(40,40), then PARTICLE_SCREEN_FLASH (line 2267).</summary>
    private void BeghouledSpawnLevelAward(int gridX, int gridY)
    {
        if (_levelAwardActive || _levelAwardCollecting) return;
        var kind = MiniGameChallengeRules.SelectChallengeSpawnAwardKind(
            _miniGamePreviouslyBeatenAtStart, _miniGameTotalTrophiesBefore);
var reward = BuildMiniGameAwardReward(kind);
        var x = BoardGeometry.GridToPixelX(gridX) + 40f;
        var y = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 40f;
        BeginLevelAward(reward, x, y);
        // Challenge::SpawnLevelAward 2267: unconditional screen flash at board centre.
        SpawnBeghouledScreenFlash();
        GD.Print($"LEVEL beghouled AWARD kind={reward.EffectiveKind} grid=({gridX},{gridY}) " +
                 $"pos=({x:F1},{y:F1}) score={_beghouledScore} beaten={_miniGamePreviouslyBeatenAtStart} " +
                 $"trophies={_miniGameTotalTrophiesBefore} tick={BattleTick}");
    }

    // ---- seed bank cards -------------------------------------------------------------------
    private void AddBeghouledUpgradeCard(string seedId, int upgradeIndex, int cost)
    {
        var plant = Data.GetPlant(seedId);
        _battleCards.Add(new BattleCardState
        {
            Slot = _battleCards.Count,
            CardId = seedId,
            SeedId = seedId,
            SeedIndex = plant.SeedIndex,
            ActorId = string.Empty,
            Cost = cost,
            RechargeTicks = 0,
            ShowPrice = true,
        });
        GD.Print($"LEVEL beghouled card slot={_battleCards.Count - 1} seed={seedId} cost={cost} upgrade={upgradeIndex}");
    }

    private void AddBeghouledCard(string cardId, int cost)
    {
        _battleCards.Add(new BattleCardState
        {
            Slot = _battleCards.Count,
            CardId = cardId,
            SeedId = cardId,
            SeedIndex = -1,
            ActorId = string.Empty,
            Cost = cost,
            RechargeTicks = 0,
            ShowPrice = true,
        });
        GD.Print($"LEVEL beghouled card slot={_battleCards.Count - 1} seed={cardId} cost={cost}");
    }

    /// <summary>SeedPacket::MouseDown -> Challenge::BeghouledPacketClicked 3236-3276.</summary>
    public bool BeghouledCardClicked(int slot)
    {
        if (!BeghouledActive || Phase != LevelPhase.Battle) return false;
        if (slot < 0 || slot >= _battleCards.Count) return false;
        var card = _battleCards[slot];
        if (!BeghouledCardActive(slot))
        {
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f); // SOUND_BUZZER
            return true;
        }
        if (SpendableSun < card.Cost)
        {
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f);
            // SeedPacket::MouseDown 736-747: a failed affordability check on a normal seed
            // bank also sets mBoard->mOutOfMoneyCounter=70 (SeedBank::Draw 964-969 flashes
            // the sun counter red for those 70 board ticks).
            _beghouledOutOfMoneyCounter = 70;
            GD.Print($"LEVEL beghouled card denied seed={card.SeedId} cost={card.Cost} sun={SpendableSun}");
            return true;
        }
        if (card.SeedId == BeghouledShuffleId)
        {
            if (_beghouledState is BeghouledStateFalling or BeghouledStateMoving) return true;
            BeghouledShuffle();
            _battleSun -= card.Cost; // Board::TakeSunMoney (banked sun; CanTakeSunMoney already checked pending)
            LogResumeAction("beghcard", a: slot);
            GD.Print($"LEVEL beghouled SHUFFLE cost={card.Cost} sun={_battleSun} tick={BattleTick}");
            return true;
        }
        if (card.SeedId == BeghouledCraterId)
        {
            if (!BeghouledCanClearCrater() || _beghouledState is BeghouledStateFalling or BeghouledStateMoving) return true;
            BeghouledClearCrater(1);
            BeghouledStartFalling(BeghouledStateFalling);
            _battleSun -= card.Cost;
            LogResumeAction("beghcard", a: slot);
            GD.Print($"LEVEL beghouled CRATER cleared=1 cost={card.Cost} sun={_battleSun} tick={BattleTick}");
            return true;
        }
        var upgrade = card.SeedId == "REPEATER" ? 0 : card.SeedId == "FUME_SHROOM" ? 1 :
            card.SeedId == "TALL_NUT" ? 2 : -1;
        if (upgrade >= 0)
        {
            if (_beghouledUpgrades[upgrade]) return true;
            _beghouledUpgrades[upgrade] = true;
            BeghouledUpgradePlants(upgrade);
            _battleSun -= card.Cost;
            LogResumeAction("beghcard", a: slot);
            GD.Print($"LEVEL beghouled UPGRADE index={upgrade} cost={card.Cost} sun={_battleSun} tick={BattleTick}");
            return true;
        }
        return true;
    }

    /// <summary>Challenge::BeghouledPacketClicked upgrade branch 3257-3274: every live plant of
    /// the base seed Dies and AddPlant replaces it with the upgraded seed at its cell.</summary>
    private void BeghouledUpgradePlants(int upgrade)
    {
        var baseSeed = upgrade switch { 0 => "PEASHOOTER", 1 => "PUFF_SHROOM", _ => "WALL_NUT" };
        var newSeed = upgrade switch { 0 => "REPEATER", 1 => "FUME_SHROOM", _ => "TALL_NUT" };
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            if (_beghouledSeeds[x, y] != baseSeed) continue;
            var oldHandle = _beghouledHandles[x, y];
            if (oldHandle != 0)
                Bridge.Remove(new ActorSceneHandle(oldHandle, string.Empty, 0f, 0f, 0, false));
            _beghouledHandles[x, y] = 0;
            var handle = BeghouledSpawnPlant(newSeed, x, y,
                BoardGeometry.GridToPixelX(x), BoardGeometry.GridToPixelY(x, y, Plan.Terrain));
            _beghouledSeeds[x, y] = newSeed;
            _beghouledHandles[x, y] = handle;
            Audio.PlayCue("plant_placed");
            GD.Print($"LEVEL beghouled upgraded cell=({x},{y}) {baseSeed}->{newSeed} handle={handle}");
        }
    }

    /// <summary>Challenge::BeghouledShuffle 3278-3290: every plant Dies, state FALLING; the
    /// next falling settle refills all non-crater cells through BeghouledPopulateBoard.</summary>
    private void BeghouledShuffle()
    {
        ClearBoardAdvice();
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
            if (_beghouledHandles[x, y] != 0) KillBeghouledPlantAt(x, y);
        BeghouledStartFalling(BeghouledStateFalling);
    }

    // ---- stuck state / hints ---------------------------------------------------------------
    private void BeghouledCheckStuckState()
    {
        if (_beghouledState != BeghouledStateNormal || BeghouledAwardDropped) return;
        if (!BeghouledCheckForPossibleMoves(_beghouledSeeds))
        {
            _beghouledState = BeghouledStateNoMatches;
            _beghouledStateCounter = BeghouledCounterNoMatches;
            ShowBoardAdvice(BeghouledNoMovesAdvice);
            GD.Print($"LEVEL beghouled NO_MOVES tick={BattleTick} counter={_beghouledStateCounter}");
        }
    }

    /// <summary>EN1051 Challenge::BeghouledFlashPlant 1414-1430 + BeghouledTwistFlashMatch
    /// 1433-1447: GetTopPlantAt(...) then if mEatenFlashCountdown <= 300 set it to 300. The
    /// countdown lives on the Plant actor (Plant.h 176), so it follows the plant through both
    /// the Beghouled swap and the Twist 2x2 rotation, and Plant::Animate decrements it each tick.</summary>
    private void BeghouledFlashPlantAt(int x, int y)
    {
        if (x < 0 || x >= BeghouledCols || y < 0 || y >= BeghouledRows) return;
        var handle = _beghouledHandles[x, y];
        if (handle == 0) return;
        var bridge = Bridge as ActorSceneBridge;
        var state = bridge?.FindActor(handle);
        if (state == null) return;
        if (state.EatenFlashCountdown <= BeghouledHintFlashTicks)
        {
            state.EatenFlashCountdown = BeghouledHintFlashTicks;
            // Challenge::UpdateBeghouled (after Plant::Animate) writes 300; the same tick's
            // Board::Draw shows it. Bridge.Tick already ran, so refresh this actor's visuals.
            bridge!.RefreshActorVisual(handle);
        }
    }

    private void BeghouledFlashPlant(int flashX, int flashY, int fromX, int fromY, int toX, int toY)
    {
        if (flashX == fromX && flashY == fromY) { flashX = toX; flashY = toY; }
        else if (flashX == toX && flashY == toY) { flashX = fromX; flashY = fromY; }
        BeghouledFlashPlantAt(flashX, flashY);
    }

    /// <summary>Challenge::BeghouledFlashFromBoardState 1208-1251.</summary>
    private bool BeghouledFlashFromBoardState(string[,] board, int fromX, int fromY, int toX, int toY)
    {
        if (fromX < 0 || fromX >= BeghouledCols || fromY < 0 || fromY >= BeghouledRows ||
            toX < 0 || toX >= BeghouledCols || toY < 0 || toY >= BeghouledRows) return false;
        if (_beghouledCraters[fromX, fromY] || _beghouledCraters[toX, toY]) return false;
        var fromSeed = board[fromX, fromY] ?? string.Empty;
        var toSeed = board[toX, toY] ?? string.Empty;
        board[fromX, fromY] = toSeed;
        board[toX, toY] = fromSeed;
        var hasMatch = false;
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
        {
            if (BeghouledHorizontalMatchLength(board, x, y) >= 3)
            {
                for (var i = 0; i < 3; i++) BeghouledFlashPlant(x + i, y, fromX, fromY, toX, toY);
            }
            else if (BeghouledVerticalMatchLength(board, x, y) >= 3)
            {
                for (var i = 0; i < 3; i++) BeghouledFlashPlant(x, y + i, fromX, fromY, toX, toY);
            }
            else continue;
            hasMatch = true;
        }
        board[fromX, fromY] = fromSeed;
        board[toX, toY] = toSeed;
        return hasMatch;
    }

    private bool BeghouledTwistFlashMatch(string[,] board, int gridX, int gridY)
    {
        if (!BeghouledTwistMoveCausesMatch(board, gridX, gridY)) return false;
        for (var i = 0; i < 4; i++)
        {
            var x = gridX + i % 2;
            var y = gridY + i / 2;
            BeghouledFlashPlantAt(x, y);
        }
        return true;
    }

    /// <summary>Challenge::BeghouledFlashAMatch 1264-1293.</summary>
    private void BeghouledFlashAMatch()
    {
        var board = (string[,])_beghouledSeeds.Clone();
        if (!BeghouledTwist)
        {
            for (var y = 0; y < BeghouledRows; y++)
            for (var x = 0; x < BeghouledCols; x++)
            {
                if ((x < BeghouledCols - 1 && BeghouledFlashFromBoardState(board, x, y, x + 1, y)) ||
                    (y < BeghouledRows - 1 && BeghouledFlashFromBoardState(board, x, y, x, y + 1))) return;
            }
        }
        else
        {
            for (var y = 0; y < BeghouledRows; y++)
            for (var x = 0; x < BeghouledCols; x++)
                if (BeghouledTwistFlashMatch(board, x, y)) return;
        }
    }

    /// <summary>Advance the dedicated PARTICLE_SCREEN_FLASH list once per battle tick.</summary>
    private void AdvanceBeghouledScreenFlashes()
    {
        for (var i = _beghouledScreenFlashes.Count - 1; i >= 0; i--)
        {
            var state = _beghouledScreenFlashes[i];
            if (!state.HasPresentedFirstFrame) continue;
            state.Step();
            if (state.Finished) _beghouledScreenFlashes.RemoveAt(i);
        }
    }

    /// <summary>Challenge.cpp 1370: AddPvzpParticle(400, 300, RENDER_LAYER_TOP, PARTICLE_SCREEN_FLASH)
    /// immediately before BeghouledShuffle on NO_MATCHES expiry.</summary>
    private void SpawnBeghouledScreenFlash()
    {
        if (!ParticleCatalog.TryGet("screen_flash", out var definition)) return;
        _beghouledScreenFlashes.Add(new ParticleEffectState(definition, 400f, 300f,
            unchecked((uint)BattleTick * 2654435761u ^ 0x42444746u)));
        _beghouledScreenFlashSpawnCount++;
    }

    // ---- main tick -------------------------------------------------------------------------
    private void TickBeghouled()
    {
        if (Phase != LevelPhase.Battle) return;
        // PARTICLE_SCREEN_FLASH (particles/ScreenFlash.xml; Challenge.cpp 1370) is owned by a
        // dedicated list + top-particle layer so it is drawn at RENDER_LAYER_TOP above every
        // plant/zombie but below the HUD (the shared VaseShatter layer sits below actors).
        AdvanceBeghouledScreenFlashes();
        // Board::Update 5886-5889 decrements mOutOfMoneyCounter once per 100 Hz tick.
        if (_beghouledOutOfMoneyCounter > 0) _beghouledOutOfMoneyCounter--;
        BeghouledReconcileEatenPlants();
        _progressMeterWidth = BeghouledProgressMeterWidth(_beghouledScore);
        var moving = BeghouledAnimatePlants();
        // Challenge::UpdateBeghouled 1310-1317: crater purchase reminder.
        if (_battleCards.Count > 4 && BoardAdviceTicksRemaining <= 0 && !_beghouledCraterAdvice2Shown &&
            SpendableSun >= 200 && BeghouledCanClearCrater() && !BeghouledAwardDropped)
        {
            _beghouledCraterAdvice2Shown = true;
            ShowBoardAdvice(BeghouledUseCrater2Advice);
        }
        // Challenge::UpdateBeghouled 1319-1336: twist hover square from the latest mouse position.
        BeghouledUpdateHoverSquare();
        if (!moving && (_beghouledState == BeghouledStateFalling || _beghouledState == BeghouledStateMoving))
        {
            _beghouledState = BeghouledStateNormal;
            _beghouledStateCounter = BeghouledCounterNormal;
            BeghouledRemoveMatches();
            BeghouledMakePlantsFall();
            BeghouledPopulateBoard();
            if (_beghouledState == BeghouledStateFalling) return;
            _beghouledStateCounter = BeghouledCounterNormal;
            _beghouledMatchesThisMove = 0;
            BeghouledCheckStuckState();
        }
        if (_beghouledStateCounter > 0)
        {
            _beghouledStateCounter--;
            if (_beghouledStateCounter <= 0 && !BeghouledAwardDropped)
            {
                if (_beghouledState == BeghouledStateNormal)
                {
                    BeghouledFlashAMatch();
                    _beghouledStateCounter = BeghouledCounterNormal;
                }
                else if (_beghouledState == BeghouledStateNoMatches)
                {
                    // Original Challenge.cpp 1370: AddPvzpParticle(BOARD_WIDTH/2, BOARD_HEIGHT/2,
                    // RENDER_LAYER_TOP, PARTICLE_SCREEN_FLASH); BeghouledShuffle();
                    SpawnBeghouledScreenFlash();
                    BeghouledShuffle();
                    GD.Print($"LEVEL beghouled SCREEN_FLASH + auto shuffle after NO_MOVES tick={BattleTick}");
                }
            }
        }
    }

    private static int BeghouledProgressMeterWidth(int score) =>
        Math.Clamp(150 * Math.Clamp(score, 0, BeghouledWinningScore) / BeghouledWinningScore, 0, 150);

    private void BeghouledUpdateHoverSquare()
    {
        _beghouledHoverX = -1;
        _beghouledHoverY = -1;
        if (!BeghouledTwist || _beghouledState != BeghouledStateNormal || !_beghouledPointerValid) return;
        BeghouledTwistSquareFromMouse(_beghouledPointer, out var gx, out var gy);
        if (gx < 0 || gy < 0 || !BeghouledTwistValidMove(_beghouledSeeds, gx, gy)) return;
        _beghouledHoverX = gx;
        _beghouledHoverY = gy;
    }

    // ---- mouse input (called by LevelScene.Beghouled hooks) ---------------------------------
    private bool BeghouledInBoard(int x, int y) =>
        x >= 0 && x < BeghouledCols && y >= 0 && y < BeghouledRows;

    /// <summary>Challenge::MouseDown 1031-1049 for both Beghouled branches.</summary>
    public bool BeghouledBoardMouseDown(Vector2 position)
    {
        if (!BeghouledActive || Phase != LevelPhase.Battle) return false;
        if (BeghouledTwist)
        {
            // EN1051 Challenge::MouseDown 1282-1288 → BeghouledTwistMouseDown 594-597, the only
            // branch that rejects input while HasLevelAwardDropped().
            if (BeghouledAwardDropped) return true;
            BeghouledTwistMouseDown(position);
            return true;
        }
        // EN1051 Challenge::MouseDown 1270-1280 (normal Beghouled): only the state check;
        // there is no HasLevelAwardDropped guard, so plants stay draggable while the award
        // falls/waits. Score is already clamped at 75, so a further match cannot re-award.
        if (_beghouledState != BeghouledStateNormal) return true;
        BeghouledDragStart(position);
        return true;
    }

    /// <summary>Challenge::BeghouledDragStart 880-888 (only an actual plant hit starts a drag).</summary>
    private void BeghouledDragStart(Vector2 position)
    {
        var x = (int)position.X;
        var y = (int)position.Y;
        var gx = BoardGeometry.PixelToGridX(x);
        var gy = BoardGeometry.PixelToGridY(x, y, Plan.Terrain, Plan.Rows);
        if (!BeghouledInBoard(gx, gy) || _beghouledHandles[gx, gy] == 0) return;
        _beghouledMouseCapture = true;
        _beghouledMouseDownX = x;
        _beghouledMouseDownY = y;
    }

    /// <summary>Challenge::MouseMove 890-904 + BeghouledDragUpdate 441-500.</summary>
    public void BeghouledPointerMove(Vector2 position)
    {
        _beghouledPointer = position;
        _beghouledPointerValid = true;
        if (!BeghouledActive || Phase != LevelPhase.Battle || BeghouledTwist) return;
        if (!_beghouledMouseCapture) return;
        BeghouledDragUpdate(position);
    }

    private void BeghouledDragUpdate(Vector2 position)
    {
        var x = (int)position.X;
        var y = (int)position.Y;
        var deltaX = x - _beghouledMouseDownX;
        var deltaY = y - _beghouledMouseDownY;
        if (Math.Abs(deltaX) < 10 && Math.Abs(deltaY) < 10) return;
        if (BoardAdviceKey == BeghouledDragAdvice) ClearBoardAdvice();
        _beghouledMouseCapture = false;
        var fromX = BoardGeometry.PixelToGridX(_beghouledMouseDownX);
        var fromY = BoardGeometry.PixelToGridY(_beghouledMouseDownX, _beghouledMouseDownY, Plan.Terrain, Plan.Rows);
        int toX, toY;
        if (Math.Abs(deltaX) > Math.Abs(deltaY))
        {
            toX = fromX + (deltaX > 0 ? 1 : -1);
            toY = fromY;
        }
        else
        {
            toX = fromX;
            toY = fromY + (deltaY > 0 ? 1 : -1);
        }
        var board = (string[,])_beghouledSeeds.Clone();
        if (!BeghouledIsValidMove(board, fromX, fromY, toX, toY))
        {
            if (BeghouledInBoard(fromX, fromY) && _beghouledHandles[fromX, fromY] != 0)
            {
                var handle = _beghouledHandles[fromX, fromY];
                if (toX > fromX) BeghouledOffsetActor(handle, 30f, 0f);
                else if (toX < fromX) BeghouledOffsetActor(handle, -30f, 0f);
                else if (toY > fromY) BeghouledOffsetActor(handle, 0f, 30f);
                else if (toY < fromY) BeghouledOffsetActor(handle, 0f, -30f);
                Audio.PlayCue("floop"); // FOLEY_FLOOP
            }
            return;
        }
        BeghouledExecuteSwap(fromX, fromY, toX, toY);
    }

    /// <summary>v1.1.4 V114-save: execute one validated adjacent Beghouled swap. Shared by the
    /// production drag update and silent resume replay so both mutate the same logical cells and
    /// record/replay the same journal entry.</summary>
    private bool BeghouledExecuteSwap(int fromX, int fromY, int toX, int toY)
    {
        if (!BeghouledActive || Phase != LevelPhase.Battle || BeghouledTwist ||
            _beghouledState != BeghouledStateNormal) return false;
        if (!BeghouledInBoard(fromX, fromY) || !BeghouledInBoard(toX, toY)) return false;
        if (Math.Abs(fromX - toX) + Math.Abs(fromY - toY) != 1) return false;
        if (!BeghouledIsValidMove((string[,])_beghouledSeeds.Clone(), fromX, fromY, toX, toY)) return false;
        // Valid swap: move the logical cells immediately, then animate 3 px/tick (MOVING).
        var fromHandle = _beghouledHandles[fromX, fromY];
        var toHandle = _beghouledHandles[toX, toY];
        var fromSeed = _beghouledSeeds[fromX, fromY];
        var toSeed = _beghouledSeeds[toX, toY];
        _beghouledSeeds[toX, toY] = fromSeed;
        _beghouledSeeds[fromX, fromY] = toSeed;
        _beghouledHandles[toX, toY] = fromHandle;
        _beghouledHandles[fromX, fromY] = toHandle;
        BeghouledSetActorRow(toHandle, fromY);
        BeghouledSetActorRow(fromHandle, toY);
        BeghouledStartFalling(BeghouledStateMoving);
        LogResumeAction("beghswap", a: fromX, b: fromY, c: toX, x: toY);
        GD.Print($"LEVEL beghouled SWAP from=({fromX},{fromY}) to=({toX},{toY}) seed={fromSeed} " +
                 $"target={toSeed} tick={BattleTick}");
        return true;
    }

    /// <summary>Challenge::BeghouledTwistSquareFromMouse 360-371.</summary>
    private void BeghouledTwistSquareFromMouse(Vector2 position, out int gridX, out int gridY)
    {
        var x = (int)position.X - 40;
        var y = (int)position.Y - 40;
        gridX = BoardGeometry.PixelToGridX(x);
        gridY = BoardGeometry.PixelToGridY(x, y, Plan.Terrain, Plan.Rows);
        if (gridX == -1 || gridY == -1 || gridX > 6 || gridY > 3)
        {
            gridX = -1;
            gridY = -1;
        }
    }

    /// <summary>Challenge::BeghouledTwistMouseDown 373-409.</summary>
    private void BeghouledTwistMouseDown(Vector2 position)
    {
        if (BeghouledAwardDropped || _beghouledState != BeghouledStateNormal) return;
        BeghouledTwistSquareFromMouse(position, out var gridX, out var gridY);
        if (gridX < 0 || gridY < 0 || !BeghouledTwistValidMove(_beghouledSeeds, gridX, gridY)) return;
        if (!BeghouledTwistMoveCausesMatch(_beghouledSeeds, gridX, gridY))
        {
            // Source flop offsets: p1.X+20, p2.Y+20, p3.Y-20, p4.X-20 (then animate back).
            BeghouledOffsetActor(_beghouledHandles[gridX, gridY], 20f, 0f);
            BeghouledOffsetActor(_beghouledHandles[gridX + 1, gridY], 0f, 20f);
            BeghouledOffsetActor(_beghouledHandles[gridX, gridY + 1], 0f, -20f);
            BeghouledOffsetActor(_beghouledHandles[gridX + 1, gridY + 1], -20f, 0f);
            Audio.PlayCue("floop");
            GD.Print($"LEVEL beghouled TWIST invalid square=({gridX},{gridY}) tick={BattleTick}");
            return;
        }
        BeghouledExecuteTwist(gridX, gridY);
    }

    /// <summary>v1.1.4 V114-save: execute one validated 2x2 Twist rotation. Shared by the
    /// production click and silent resume replay.</summary>
    private bool BeghouledExecuteTwist(int x0, int y0)
    {
        if (!BeghouledActive || !BeghouledTwist || Phase != LevelPhase.Battle ||
            BeghouledAwardDropped || _beghouledState != BeghouledStateNormal) return false;
        if (!BeghouledInBoard(x0, y0) || !BeghouledInBoard(x0 + 1, y0 + 1)) return false;
        if (!BeghouledTwistValidMove(_beghouledSeeds, x0, y0) ||
            !BeghouledTwistMoveCausesMatch(_beghouledSeeds, x0, y0)) return false;
        var s1 = _beghouledSeeds[x0, y0];
        var s2 = _beghouledSeeds[x0 + 1, y0];
        var s3 = _beghouledSeeds[x0, y0 + 1];
        var s4 = _beghouledSeeds[x0 + 1, y0 + 1];
        var h1 = _beghouledHandles[x0, y0];
        var h2 = _beghouledHandles[x0 + 1, y0];
        var h3 = _beghouledHandles[x0, y0 + 1];
        var h4 = _beghouledHandles[x0 + 1, y0 + 1];
        _beghouledSeeds[x0 + 1, y0] = s1;
        _beghouledSeeds[x0 + 1, y0 + 1] = s2;
        _beghouledSeeds[x0, y0 + 1] = s4;
        _beghouledSeeds[x0, y0] = s3;
        _beghouledHandles[x0 + 1, y0] = h1;
        _beghouledHandles[x0 + 1, y0 + 1] = h2;
        _beghouledHandles[x0, y0 + 1] = h4;
        _beghouledHandles[x0, y0] = h3;
        BeghouledSetActorRow(h2, y0 + 1);
        BeghouledSetActorRow(h3, y0);
        BeghouledStartFalling(BeghouledStateMoving);
        LogResumeAction("beghrot", a: x0, b: y0);
        GD.Print($"LEVEL beghouled TWIST square=({x0},{y0}) tick={BattleTick}");
        return true;
    }

    /// <summary>Challenge::MouseUp 1104-1117 (normal mode only) + BeghouledDragCancel.</summary>
    public void BeghouledMouseUp()
    {
        if (!BeghouledActive || BeghouledTwist) return;
        if (_beghouledMouseCapture && BoardAdviceTicksRemaining <= 0 && _beghouledScore == 0 &&
            !_beghouledDragHelpShown)
        {
            // EN1051 Challenge::MouseUp 1341-1348 + Board::DisplayAdvice: the initial StartLevel
            // advice uses ADVICE_NONE, so the first eligible release displays this help once.
            _beghouledDragHelpShown = true;
            ShowBoardAdvice(BeghouledDragAdvice);
        }
        _beghouledMouseCapture = false;
    }

    // ---- test/probe helpers ----------------------------------------------------------------
    /// <summary>Probe-only: install a known 40-seed fixture board (actors at their cell origins),
    /// then run the real BeghouledCheckStuckState (used to drive the NO_MOVES→SCREEN_FLASH path
    /// deterministically). Production boards are never created through this helper.</summary>
    public bool BeghouledLoadBoardForTest(string[] rowMajor)
    {
        if (!BeghouledActive || Phase != LevelPhase.Battle || rowMajor == null ||
            rowMajor.Length != BeghouledCols * BeghouledRows) return false;
        for (var x = 0; x < BeghouledCols; x++)
        for (var y = 0; y < BeghouledRows; y++)
        {
            KillBeghouledPlantAt(x, y);
            _beghouledCraters[x, y] = false;
        }
        _beghouledState = BeghouledStateNormal;
        _beghouledStateCounter = BeghouledCounterNormal;
        _beghouledMatchesThisMove = 0;
        _beghouledMouseCapture = false;
        _beghouledMatch3HelpShown = false;
        _beghouledAlmostThereHelpShown = false;
        _beghouledDragHelpShown = false;
        _beghouledOutOfMoneyCounter = 0;
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
        {
            var seed = rowMajor[y * BeghouledCols + x] ?? string.Empty;
            if (seed.Length == 0) continue;
            var handle = BeghouledSpawnPlant(seed, x, y,
                BoardGeometry.GridToPixelX(x), BoardGeometry.GridToPixelY(x, y, Plan.Terrain));
            _beghouledSeeds[x, y] = seed;
            _beghouledHandles[x, y] = handle;
        }
        ClearBoardAdvice();
        BeghouledCheckStuckState();
        return true;
    }

    public IReadOnlyList<(int FromX, int FromY, int ToX, int ToY)> BeghouledFindNormalMoves()
    {
        var moves = new List<(int, int, int, int)>();
        var board = (string[,])_beghouledSeeds.Clone();
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
        {
            if (BeghouledIsValidMove(board, x, y, x + 1, y)) moves.Add((x, y, x + 1, y));
            if (BeghouledIsValidMove(board, x, y, x, y + 1)) moves.Add((x, y, x, y + 1));
        }
        return moves;
    }

    public IReadOnlyList<(int X, int Y)> BeghouledFindTwistMoves()
    {
        var moves = new List<(int, int)>();
        var board = (string[,])_beghouledSeeds.Clone();
        for (var y = 0; y < BeghouledRows; y++)
        for (var x = 0; x < BeghouledCols; x++)
            if (BeghouledTwistMoveCausesMatch(board, x, y)) moves.Add((x, y));
        return moves;
    }

    public bool BeghouledIsValidMoveForTest(int fromX, int fromY, int toX, int toY)
    {
        var board = (string[,])_beghouledSeeds.Clone();
        return BeghouledIsValidMove(board, fromX, fromY, toX, toY);
    }

    public bool BeghouledTwistCausesMatchForTest(int x, int y)
    {
        var board = (string[,])_beghouledSeeds.Clone();
        return BeghouledTwistMoveCausesMatch(board, x, y);
    }
}
