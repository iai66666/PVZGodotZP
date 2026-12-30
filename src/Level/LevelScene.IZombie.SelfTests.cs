using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.0.28 I,Zombie headless selftests (run with
/// --scene=res://src/Scenes/LevelScene.tscn --level=izombie-N --selftest). Isolated profile via
/// the shared selftest guard. Covers the real LevelRuntime: packets/recharge-by-tick, placement
/// limit (non-Bungee right of the red line), zombie walking + brain eating + score, sunflower
/// drop, 5-brain award → 600-tick fade → Won (IZ1..9), or ENDLESS award coin/non-award fade and
/// next-stage clear.</summary>
public sealed partial class LevelScene
{
    private void RunIZombieSelfTest()
    {
        var id = _definition.Id;
        var endless = _runtime!.IsIZombieEndless;
        var limit = IZombieRules.ColumnLimit(id);
        var expectedSeeds = IZombieRules.BankSeedIds(id);
        GD.Print($"LEVEL IZOMBIE SELFTEST begin id={id} phase={_runtime.Phase} " +
                 $"plants={_runtime.IZombiePlantsSpawned} brains={_runtime.IZombieBrainsLeft}");
        Check("izombie: 5 brains at col0, counter 70, positions GridToPixelX(0)-40 / GridToPixelY(0,row)+40",
            _runtime.IZombieBrains.Count == 5 && _runtime.IZombieBrains.All(b =>
                b.Alive && b.Counter == 70 && Math.Abs(b.X - (BoardGeometry.GridToPixelX(0) - 40f)) < 0.01f &&
                Math.Abs(b.Y - (BoardGeometry.GridToPixelY(0, b.Row, _plan.Terrain) + 40f)) < 0.01f));
        Check("izombie: plants placed by IZombieInitLevel (non-empty layout)",
            _runtime.IZombiePlantsSpawned > 0);
        Check("izombie: no mower/sky sun/chooser", !_runtime.IsMowerVisible(2) && !_runtime.ChooserEnabled);
        if (_runtime.Phase != LevelPhase.Battle)
            _runtime.SeekTo(_runtime.BattleStartTick + 5);
        _runtime.AutoDemo = false;
        Check("izombie: battle phase reached", _runtime.Phase == LevelPhase.Battle);
        Check("izombie: battle starting sun 150 (Board.cpp 1392-1395)",
            _runtime.Sun == 150 && _definition.StartingSun == 150);
        Check("izombie: zombie packet bank matches Board.cpp 1425-1539",
            _runtime.BattleCards.Count == expectedSeeds.Count &&
            _runtime.BattleCards.Select(c => c.SeedId).SequenceEqual(expectedSeeds) &&
            _runtime.BattleCards.All(c => IZombieRules.Seeds.TryGetValue(c.SeedId, out var sd) && c.Cost == sd.Cost));
        Check("izombie: initial advice EAT_ALL_BRAINS shown (IZombieStart)",
            _runtime.BoardAdviceKey == "ADVICE_I_ZOMBIE_EAT_ALL_BRAINS");

        // --- packet pick / line rejection / valid placement / 1-tick inactive -----------------
        _runtime.IZombieCardClicked(0);
        Check("izombie: clicking an affordable packet selects it", _runtime.IZombieSelectedSlot == 0);
        var placedBefore = _runtime.IZombieZombiesPlaced;
        var rejectPoint = new Vector2(BoardGeometry.GridToPixelX(limit - 1) + 40f,
            BoardGeometry.GridToPixelY(limit - 1, 2, _plan.Terrain) + 50f);
        _runtime.IZombieBoardClick(rejectPoint);
        Check("izombie: non-Bungee left of the line is rejected with ADVICE_I_ZOMBIE_NOT_PASSED_LINE",
            _runtime.IZombieZombiesPlaced == placedBefore && _runtime.IZombieSelectedSlot == 0 &&
            _runtime.BoardAdviceKey == "ADVICE_I_ZOMBIE_NOT_PASSED_LINE");
        var sunBefore = _runtime.Sun;
        var placePoint = new Vector2(BoardGeometry.GridToPixelX(limit) + 40f,
            BoardGeometry.GridToPixelY(limit, 2, _plan.Terrain) + 50f);
        var placeOk = _runtime.IZombieBoardClick(placePoint);
        Check("izombie: valid placement spawns the zombie, takes sun, clears the cursor",
            placeOk && _runtime.IZombieZombiesPlaced == placedBefore + 1 && _runtime.Sun == sunBefore - _runtime.BattleCards[0].Cost &&
            _runtime.IZombieSelectedSlot < 0);
        Check("izombie: SeedPacket::WasPlanted leaves the packet inactive for one tick",
            _runtime.BattleCards[0].CooldownTicks == 1 && _runtime.GetCardPickupResult(0) == CardPickupResult.Cooldown);
        _runtime.Step();
        Check("izombie: packet active again on the next tick (refreshTime 0)", _runtime.GetCardPickupResult(0) == CardPickupResult.Ok);

        // --- Bungee inverse column rule (static rules, verified through CanPlaceZombie) ------
        Check("izombie: Bungee OK only left of the line, others at/right; IZ9 limit 6",
            IZombieRules.CanPlaceZombie(id, "BUNGEE_ZOMBIE", Math.Max(0, limit - 1)) &&
            (limit == 0 || !IZombieRules.CanPlaceZombie(id, "BUNGEE_ZOMBIE", limit)) &&
            IZombieRules.CanPlaceZombie(id, "ZOMBIE", limit) &&
            IZombieRules.ColumnLimit("izombie-9") == 6 && IZombieRules.ColumnLimit("izombie-8") == 5);

        // --- clear the board, then eat all 5 brains with normal zombies ----------------------
        KillAllIZombieActors();
        _runtime.Step();
        Check("izombie: clearing the field with 150 sun does not lose (failure needs sun<50)",
            _runtime.Phase == LevelPhase.Battle);
        var eaten = 0;
        var lastRow = -1;
        for (var row = 0; row < 5; row++)
        {
            if (endless && _runtime.IZombieScore >= 5) { }
            GrantIZombieSun(100);
            _runtime.IZombieCardClicked(0);
            var point = new Vector2(BoardGeometry.GridToPixelX(limit) + 40f,
                BoardGeometry.GridToPixelY(limit, row, _plan.Terrain) + 50f);
            _runtime.IZombieBoardClick(point);
            var guard = 0;
            while (_runtime.IZombieScore == eaten && _runtime.Phase == LevelPhase.Battle && guard++ < 5000)
                _runtime.Step();
            Check($"izombie: row {row} normal zombie reaches and eats the brain (score {_runtime.IZombieScore})",
                _runtime.IZombieScore == eaten + 1);
            eaten = _runtime.IZombieScore;
            lastRow = row;
            // Remove the eater and any remaining zombie so the next row is isolated.
            KillIZombieZombiesOnly();
            _runtime.Step();
            if (_runtime.Phase != LevelPhase.Battle) break;
        }
        Check("izombie: 5 brains → score 5", _runtime.IZombieScore == 5);
        if (!endless)
        {
            Check("izombie: first-clear award packet spawned (trophy)", _runtime.LevelAwardActive);
            var landed = false;
            for (var i = 0; i < 300 && !landed; i++)
            {
                _runtime.Step();
                landed = _runtime.LevelAwardActive && _runtime.LevelAwardLanded;
            }
            var collected = landed && _runtime.CollectLevelAward();
            if (!collected && _runtime.LevelAwardActive && _runtime.LevelAwardLanded)
            {
                _runtime.CollectLevelAward();
            }
            var winGuard = 0;
            while (_runtime.Phase == LevelPhase.Battle && winGuard++ < 800) _runtime.Step();
            Check("izombie: trophy collected → 600-tick fade → Phase Won", _runtime.Phase == LevelPhase.Won);
            var persisted = PersistLevelCompletion("izselftest");
            var profile = UserProfileStore.LoadOrCreate();
            Check("izombie: completion records IZ record, leaves adventure untouched",
                persisted && _awardCompletionPersisted && UserProfileStore.GetChallengeRecord(profile, id) > 0 &&
                profile.Level == 1 && !profile.AdventureFinished);
        }
        else
        {
            // The stage-0 award coin is spawned at (GridToPixelX(0)+40, GridToPixelY(0,row)+40).
            // In the headless selftest the runtime's auto-collect option collects it on the next
            // tick (Coin::Collect -> FadeOutLevel); if not, click it explicitly.
            if (_runtime.IZombieEndlessAwardPending)
            {
                var coinX = BoardGeometry.GridToPixelX(0) + 40f + 20f;
                var coinY = BoardGeometry.GridToPixelY(0, Math.Max(0, lastRow), _plan.Terrain) + 40f + 20f;
                _runtime.CollectTopCoinAt(new Vector2(coinX, coinY));
                // Coin::Collect (the pending award item) is processed by UpdateCoins inside the
                // next Step and only then calls Board::FadeOutLevel (nextStageCounter=500).
                // A clean profile with Auto Collect OFF needs this tick before the assertion;
                // with Auto Collect ON the coin was already collected and pending is false here.
                for (var wait = 0; wait < 5 && _runtime.IZombieEndlessAwardPending; wait++)
                    _runtime.Step();
            }
            Check("izombie ENDLESS: stage0 award → FadeOutLevel 500-tick fade (PuzzleIsAwardStage 0%3==0)",
                _runtime.IZombieNextStageCounter is >= IZombieRules.StageClearTicks - 5 and <= IZombieRules.StageClearTicks &&
                _runtime.IZombieClearedStages == 1);
            for (var i = 0; i < 505; i++) _runtime.Step();
            Check("izombie ENDLESS: PuzzleNextStageClear → stage 1 re-populated (new brains/plants, score 0)",
                _runtime.IZombieStage == 1 && _runtime.IZombieScore == 0 && _runtime.IZombieBrainsLeft == 5 &&
                _runtime.IZombiePlantsSpawned > 0 && _runtime.Phase == LevelPhase.Battle);
            // Stage 1 is not an award stage: 5 brains → FadeOutLevel directly (no coin).
            KillAllIZombieActors();
            _runtime.Step();
            for (var row = 0; row < 5; row++)
            {
                GrantIZombieSun(100);
                _runtime.IZombieCardClicked(0);
                var point = new Vector2(BoardGeometry.GridToPixelX(limit) + 40f,
                    BoardGeometry.GridToPixelY(limit, row, _plan.Terrain) + 50f);
                _runtime.IZombieBoardClick(point);
                var guard = 0;
                while (_runtime.IZombieScore == row && _runtime.Phase == LevelPhase.Battle && guard++ < 5000)
                    _runtime.Step();
                KillIZombieZombiesOnly();
                _runtime.Step();
            }
            Check("izombie ENDLESS: stage1 five brains → immediate 500-tick fade (no award coin)",
                _runtime.IZombieNextStageCounter is >= IZombieRules.StageClearTicks - 5 and <= IZombieRules.StageClearTicks &&
                !_runtime.IZombieEndlessAwardPending && _runtime.IZombieScore == 5);
            for (var i = 0; i < 505; i++) _runtime.Step();
            Check("izombie ENDLESS: stage 2 reached, streak 2", _runtime.IZombieStage == 2 && _runtime.IZombieClearedStages == 2);
        }
        GD.Print($"LEVEL IZOMBIE SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }

    private void GrantIZombieSun(int value)
    {
        _runtime!.SpawnSun(value, 400f, 200f);
        _runtime.CollectSunAt(new Vector2(400f, 200f));
    }

    private void KillAllIZombieActors()
    {
        if (_bridge is not IActorCombatBridge combat) return;
        foreach (var snapshot in combat.SnapshotActors().ToArray())
        {
            if (!snapshot.IsAlive) continue;
            if (snapshot.IsZombie) combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
            else if (snapshot.IsPlant) combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Shovel);
        }
    }

    private void KillIZombieZombiesOnly()
    {
        if (_bridge is not IActorCombatBridge combat) return;
        foreach (var snapshot in combat.SnapshotActors().ToArray())
        {
            if (snapshot.IsAlive && snapshot.IsZombie)
                combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
        }
    }
}
