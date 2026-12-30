using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>One I,Zombie brain grid item (Challenge::IZombieInitLevel 4537-4547): col 0, row
/// 0..4, counter 70, pos (GridToPixelX(0)-40, GridToPixelY(0,row)+40).</summary>
public sealed class IZombieBrainRuntime
{
    public int Row;
    public int Counter = IZombieRules.BrainHealth;
    public bool Alive = true;
    public bool Squished;
    public int TransparentCounter;
    public float X;
    public float Y;
}

/// <summary>
/// v1.0.28 I,Zombie runtime (Puzzle page CHALLENGE_PAGE_PUZZLE, 1051 Challenge.cpp).
/// Source anchors: IZombieInitLevel 4534-4757, IZombieStart 4760-4763, IZombieUpdate 4766-4811,
/// IZombieGetBrainTarget 4887-4907, IZombieScoreBrain 4910-4931, IZombieEatBrain 4934-4949,
/// IZombiePlantDropRemainingSun 4952-4962, IZombieSquishBrain 4965-4972, IZombiePlaceZombie
/// 4377-4392, IZombieMouseDownWithZombie 4395-4437, CanPlantAt 2456-2478, PuzzlePhaseComplete
/// 4192-4219, PuzzleNextStageClear 4297-4350, Board::FadeOutLevel 1836-1920.
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly List<IZombieBrainRuntime> _izombieBrains = new();
    private readonly List<ActorSceneHandle> _izombiePlants = new();
    private readonly HashSet<(int Column, int Row)> _izombieOccupied = new();
    private readonly Dictionary<int, int> _izombiePinned = new(); // zombie handle -> pinned X
    private readonly Dictionary<int, int> _izombieSunflowerHealth = new();
    private bool _izombiePreviouslyBeatenAtStart;
    private bool _izombieCanSpawnYetis;
    private int _izombieScore;
    private int _izombieStage;
    private int _izombieNextStageCounter;
    private int _izombieClearedStages;
    private int _izombieSelectedSlot = -1;
    private int _izombieOutOfMoneyCounter;
    private float _izombieSeedBankY;
    private bool _izombieEndlessAwardPending;
    private int _izombieEndlessAwardCoinId = -1;
    private bool _izombieReplayAwardPending;
    private int _izombieReplayAwardCoinId = -1;
    private bool _izombieAwardSpawned;
    private int _izombiePlantsSpawned;
    private int _izombieZombiesPlaced;
    private int _izombieBrainsEaten;

    /// <summary>minigameMode=izombie (P-IZ-1..9/ENDLESS).</summary>
    public bool IZombieActive => string.Equals(Plan.MinigameMode, "izombie", StringComparison.OrdinalIgnoreCase);
    public bool IsIZombiePuzzleMode => IZombieActive;
    public bool IsIZombieEndless => IZombieActive && IZombieRules.IsEndless(Definition.Id);
    public int IZombieStage => _izombieStage;
    public int IZombieScore => _izombieScore;
    public int IZombieNextStageCounter => _izombieNextStageCounter;
    public int IZombieSelectedSlot => _izombieSelectedSlot;
    public bool IZombieHasSelection => _izombieSelectedSlot >= 0;
    public int IZombieOutOfMoneyCounter => _izombieOutOfMoneyCounter;
    public float IZombieSeedBankY => _izombieSeedBankY;
    public bool IZombieEndlessAwardPending => _izombieEndlessAwardPending;
    public bool IZombieReplayAwardPending => _izombieReplayAwardPending;
    public int IZombieZombiesPlaced => _izombieZombiesPlaced;
    public int IZombieBrainsEaten => _izombieBrainsEaten;
    public int IZombiePlantsSpawned => _izombiePlantsSpawned;
    public int IZombieBrainsLeft => _izombieBrains.Count(b => b.Alive && !b.Squished);
    /// <summary>Completed stages (source mSurvivalStage+1 while the 500-tick streak fade/advice
    /// is on screen; ENDLESS PuzzleSaveStreak uses that value).</summary>
    public int IZombieClearedStages => _izombieStage + (_izombieNextStageCounter > 0 ? 1 : 0);
    public IReadOnlyList<IZombieBrainRuntime> IZombieBrains => _izombieBrains;
    public IReadOnlyList<string> IZombieBankSeedIds => IZombieRules.BankSeedIds(Definition.Id);

    /// <summary>Board::InitLevel -> Challenge::InitLevel -> IZombieInitLevel at stage 0. Called
    /// from the constructor after the wave schedule composition (source order: InitZombieWaves
    /// 40-wave RNG -> IZombieInitLevel).</summary>
    private void InitializeIZombieLevel()
    {
        if (!IZombieActive) return;
        _izombieStage = 0;
        _izombieScore = 0;
        _izombieNextStageCounter = 0;
        _izombieClearedStages = 0;
        _izombieSelectedSlot = -1;
        _izombieOutOfMoneyCounter = 0;
        _izombieEndlessAwardPending = false;
        _izombieEndlessAwardCoinId = -1;
        _izombieReplayAwardPending = false;
        _izombieReplayAwardCoinId = -1;
        _izombieAwardSpawned = false;
        _izombiePinned.Clear();
        _izombieSunflowerHealth.Clear();
        _izombiePlants.Clear();
        _izombieOccupied.Clear();
        _izombieBrains.Clear();
        _izombiePlantsSpawned = 0;
        _izombieZombiesPlaced = 0;
        _izombieBrainsEaten = 0;
        _izombieSeedBankY = Definition.Intro != null ? -87f : 0f;
        // Board::PickZombieWaves -> 40 waves of pool [NORMAL, CONE, PAIL (+YETI)], consumed before
        // Challenge::InitLevel calls IZombieInitLevel. The composed waves are never spawned.
        IZombieRules.AdvancePickZombieWavesRng(_rng, Data, _izombieCanSpawnYetis);
        IZombieSetupStage();
        // Board::Initialize 1425-1539 fills the zombie packets at InitLevel, so the bank shows
        // 150 sun + the packets while it slides in during the IZ1 post-Dave LawnLay. The generic
        // InitializeBattle clears _battleCards and InitializeIZombieBattle rebuilds them identically.
        _battleCards.Clear();
        IZombieBuildBattleCards();
        GD.Print($"LEVEL izombie init id={Definition.Id} stage={_izombieStage} brains={IZombieBrainsLeft} " +
                 $"plants={_izombiePlants.Count} yetiRng={_izombieCanSpawnYetis} seed={_seed}");
    }

    private void IZombieSetupStage()
    {
        _izombieBrains.Clear();
        for (var row = 0; row < IZombieRules.BrainCount; row++)
        {
            _izombieBrains.Add(new IZombieBrainRuntime
            {
                Row = row,
                Counter = IZombieRules.BrainHealth,
                X = BoardGeometry.GridToPixelX(0) - 40f,
                Y = BoardGeometry.GridToPixelY(0, row, Plan.Terrain) + 40f,
            });
        }
        var steps = IZombieRules.BuildSteps(Definition.Id, _izombieStage, _rng);
        IZombieExecuteSteps(steps);
    }

    private void IZombieExecuteSteps(IReadOnlyList<IZombiePlantStep> steps)
    {
        foreach (var step in steps)
        {
            if (step.Fixed)
            {
                IZombiePlacePlantInSquare(step.PlantId, step.Column, step.Row);
                continue;
            }
            var candidates = IZombieRules.CandidateCells(Definition.Id, step.PlantId, step.Row, _izombieOccupied);
            var count = Math.Min(step.Count, candidates.Count);
            for (var i = 0; i < count; i++)
            {
                // TodPickFromWeightedGridArray(tasks with remaining weight 1, zeroed picks):
                // Sexy::Rand(remaining) once, then the k-th remaining cell in array order.
                var index = IZombieRules.PickIndex(_rng, candidates.Count);
                if (index < 0 || index >= candidates.Count) break;
                var cell = candidates[index];
                candidates.RemoveAt(index);
                IZombiePlacePlantInSquare(step.PlantId, cell.Column, cell.Row);
            }
        }
    }

    private bool IZombieCanPlantAt(string plantId, int col, int row) =>
        IZombieRules.IsValidCell(Definition.Id, plantId, col, row) && !_izombieOccupied.Contains((col, row));

    private void IZombiePlacePlantInSquare(string plantId, int col, int row)
    {
        if (!IZombieCanPlantAt(plantId, col, row)) return;
        var x = BoardGeometry.GridToPixelX(col);
        var y = BoardGeometry.GridToPixelY(col, row, Plan.Terrain);
        // Spawn uses the ActorCatalog plant id (P_xx), resolved from the seed index exactly
        // like Board::NewPlant / AddBattleCard; the legacy seed type is only the rules key.
        var plantDef = Data.Plants.FirstOrDefault(p => string.Equals(p.Id, plantId, StringComparison.OrdinalIgnoreCase));
        if (plantDef is null || !Bridge.TryGetActorIdForSeed(plantDef.SeedIndex, out var spawnActorId))
        {
            GD.PrintErr($"LEVEL izombie unknown plant seed '{plantId}'");
            return;
        }
        var handle = Bridge.Spawn(new ActorSpawnRequest(spawnActorId, x, y, row, true, false,
            string.Empty, Array.Empty<string>()));
        if (handle.Id == 0)
        {
            Bridge.TryGetActorDefinition(spawnActorId, out var dbgDef);
            GD.PrintErr($"LEVEL izombie plant spawn failed id={plantId} actor={spawnActorId} grid=({col},{row}) " +
                $"render={Bridge.RendersVisuals} bridgeType={Bridge.GetType().Name} def={(dbgDef != null)} state={Phase} tick={BattleTick}");
            return;
        }
        _plantHandles.Add(handle);
        _izombiePlants.Add(handle);
        _izombieOccupied.Add((col, row));
        _izombiePlantsSpawned++;
        if (string.Equals(plantId, "SUNFLOWER", StringComparison.OrdinalIgnoreCase))
            _izombieSunflowerHealth[handle.Id] = -1;
        IZombieSetupPlant(handle.Id, plantId);
        GD.Print($"LEVEL izombie plant id={plantId} grid=({col},{row}) handle={handle.Id} " +
                 $"tick={BattleTick} plants={_izombiePlants.Count}");
    }

    /// <summary>Challenge::IZombieSetupPlant 4440-4459: every reanim rate 0; Potato Mine plays
    /// anim_armed and is immediately STATE_POTATO_ARMED; blink countdown 0.</summary>
    private void IZombieSetupPlant(int handleId, string plantId)
    {
        if (Bridge is not ActorSceneBridge scene || scene.TryGetActorState(handleId) is not { } state)
            return;
        if (string.Equals(plantId, "POTATO_MINE", StringComparison.OrdinalIgnoreCase) &&
            state.Definition.FindComponent("proximityMine") is not null)
        {
            state.State = ProximityMineComponent.StateArmed;
            state.StateTimer = 0;
            state.CanBeEaten = false;
        }
        state.IZombieFrozenAnimation = true;
        scene.ResyncSpawnedActorAfterStateOverride(handleId);
    }

    /// <summary>Challenge::StartLevel -> IZombieStart: DisplayAdvice EAT_ALL_BRAINS HINT_FAST.
    /// Called from the mode InitializeBattle after the generic battle reset.</summary>
    private void InitializeIZombieBattle()
    {
        if (!IZombieActive) return;
        // Board::Initialize 1425-1539 packet bank: exact per-level zombie seed list. The JSON
        // seedBank is only the slot capacity, so the cards are rebuilt from IZombieRules.
        _battleCards.Clear();
        IZombieBuildBattleCards();
        _izombieSelectedSlot = -1;
        _izombieOutOfMoneyCounter = 0;
        if (Definition.Intro != null) _izombieSeedBankY = -87f;
        // IZombieStart 4760-4763: first advice. The msg band shows for its HINT_FAST duration.
        var startText = Assets.Localization.Text("ADVICE_I_ZOMBIE_EAT_ALL_BRAINS",
            "Eat all the brains to win!");
        ShowBoardAdviceText("ADVICE_I_ZOMBIE_EAT_ALL_BRAINS", startText);
        GD.Print($"LEVEL izombie battle start id={Definition.Id} sun={_battleSun} " +
                 $"cards=[{string.Join(",", _battleCards.Select(c => c.SeedId))}] " +
                 $"columnLimit={IZombieRules.ColumnLimit(Definition.Id)} brains={IZombieBrainsLeft}");
    }

    /// <summary>Board::Initialize 1425-1539 packet bank: exact per-level zombie seed list.
    /// The JSON seedBank is only the slot capacity, so the cards come from IZombieRules.</summary>
    private void IZombieBuildBattleCards()
    {
        var seeds = IZombieRules.BankSeedIds(Definition.Id);
        for (var i = 0; i < seeds.Count; i++)
        {
            if (!IZombieRules.Seeds.TryGetValue(seeds[i], out var seed)) continue;
            // Spawn id is the ActorCatalog zombie id (Z_xx) resolved from the source ZombieType
            // index, exactly like AddZombieInRow; CardId stays the legacy seed type for art.
            var spawnActorId = seed.ActorId;
            var zombieDef = Data.Zombies.FirstOrDefault(z => string.Equals(z.Id, seed.ActorId, StringComparison.OrdinalIgnoreCase));
            if (zombieDef != null && Bridge.TryGetActorIdForZombie(zombieDef.TypeIndex, out var resolvedZombie))
                spawnActorId = resolvedZombie;
            _battleCards.Add(new BattleCardState
            {
                Slot = _battleCards.Count,
                CardId = seed.SeedId,
                SeedId = seed.SeedId,
                SeedIndex = -1,
                ActorId = spawnActorId,
                Cost = seed.Cost,
                RechargeTicks = 0,
                ShowPrice = true,
            });
        }
    }

    /// <summary>SeedPacket::MouseDown -> Board::MouseDown cursor PLANT_FROM_BANK -> zombie seed.
    /// Inactive packets buzz; insufficient sun buzzes and arms the 70-tick red sun flash; a
    /// successful pick lifts the packet (cursor). Clicking any packet while holding drops it
    /// (Board::MouseDownWithPlant falls through to RefreshSeedPacketFromCursor).</summary>
    public void IZombieCardClicked(int slot)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return;
        if (_izombieSelectedSlot >= 0)
        {
            CancelIZombieSelection();
            return;
        }
        if (slot < 0 || slot >= _battleCards.Count) return;
        var card = _battleCards[slot];
        if (card.CooldownTicks > 0)
        {
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f);
            GD.Print($"LEVEL izombie card inactive slot={slot} seed={card.SeedId}");
            return;
        }
        if (SpendableSun < card.Cost)
        {
            _izombieOutOfMoneyCounter = 70;
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f);
            GD.Print($"LEVEL izombie card not enough sun slot={slot} seed={card.SeedId} cost={card.Cost} sun={SpendableSun}");
            return;
        }
        _izombieSelectedSlot = slot;
        Audio.PlayCue("card");
        GD.Print($"LEVEL izombie card pick slot={slot} seed={card.SeedId} cost={card.Cost} sun={SpendableSun}");
    }

    public void CancelIZombieSelection(bool playDropSound = true)
    {
        if (_izombieSelectedSlot < 0) return;
        _izombieSelectedSlot = -1;
        if (playDropSound) Audio.PlayCue("drop");
    }

    /// <summary>Challenge::IZombieMouseDownWithZombie 4395-4437. Returns true when the press was
    /// consumed by the zombie cursor (success or line-advice failure). Off-grid/cancel clicks
    /// refresh the packet and play FOLEY_DROP.</summary>
    public bool IZombieBoardClick(Vector2 position, bool rightClick = false)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle || _izombieSelectedSlot < 0) return false;
        if (rightClick)
        {
            CancelIZombieSelection();
            return false;
        }
        var card = _battleCards[_izombieSelectedSlot];
        var gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
        var gridY = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y),
            Plan.Terrain, Plan.Rows);
        var inBoard = gridX >= 0 && gridX < BoardGeometry.Columns && gridY >= 0 && gridY < Plan.Rows &&
                      position.X >= 0 && position.Y >= 0;
        if (!inBoard)
        {
            CancelIZombieSelection();
            return true;
        }
        if (IZombieRules.CanPlaceZombie(Definition.Id, card.SeedId, gridX))
        {
            if (SpendableSun >= card.Cost)
            {
                _battleSun -= card.Cost;
                // ClearAdvice for both line hints; then place the zombie.
                if (BoardAdviceKey is "ADVICE_I_ZOMBIE_LEFT_OF_LINE" or "ADVICE_I_ZOMBIE_NOT_PASSED_LINE")
                    ClearBoardAdvice();
                IZombiePlaceZombie(card, gridX, gridY);
                // SeedPacket::WasPlanted: mRefreshing=true with refreshTime 0. CooldownTicks=1 is
                // the port's "inactive this tick, active next tick" state (no recharge duration).
                card.CooldownTicks = 1;
                Audio.PlayCue("plant_placed");
                _izombieSelectedSlot = -1;
                GD.Print($"LEVEL izombie place seed={card.SeedId} grid=({gridX},{gridY}) " +
                         $"cost={card.Cost} sunLeft={_battleSun} zombies={_izombieZombiesPlaced} tick={BattleTick}");
                return true;
            }
            // Not enough sun at placement: source MouseDown returns without clearing the cursor
            // or the advice (TakeSunMoney false). Keep the cursor; buzz + flash.
            _izombieOutOfMoneyCounter = 70;
            if (!ResumeAudioSilent) Audio.PlaySfx("buzzer.ogg", -8f);
            return true;
        }
        // PLANTING_NOT_HERE: Bungee left of the line / every other zombie not past the line.
        var bungee = string.Equals(card.SeedId, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase);
        var key = bungee ? "ADVICE_I_ZOMBIE_LEFT_OF_LINE" : "ADVICE_I_ZOMBIE_NOT_PASSED_LINE";
        var fallback = bungee ? "You can't place a Bungee Zombie here!" : "That zombie can't be placed there!";
        ClearBoardAdvice();
        ShowBoardAdviceText(key, Assets.Localization.Text(key, fallback));
        GD.Print($"LEVEL izombie place rejected seed={card.SeedId} grid=({gridX},{gridY}) limit={IZombieRules.ColumnLimit(Definition.Id)} advice={key}");
        return true;
    }

    /// <summary>Challenge::IZombiePlaceZombie 4377-4392: AddZombieInRow consumes the shared
    /// Initialize RNG spawn-x roll; the grid X override then wins. Bungee targets the chosen
    /// column (mTargetCol) with its row set to gridY, at GridToPixelX and the grave render order.</summary>
    private void IZombiePlaceZombie(BattleCardState card, int gridX, int gridY)
    {
        var y = GetRowYForRow(Plan, gridY);
        var handle = SpawnZombieActor(new ActorSpawnRequest(card.ActorId, 0f, y, gridY, true, false,
            string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
        if (handle.Id == 0) return;
        _izombieZombiesPlaced++;
        var x = BoardGeometry.GridToPixelX(gridX) - 30f;
        var bungee = string.Equals(card.SeedId, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase);
        if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(handle.Id) is { } state)
        {
            if (bungee)
            {
                state.BungeeTargetCol = gridX;
                state.Row = gridY;
                state.X = BoardGeometry.GridToPixelX(gridX);
                state.Y = GetRowYForRow(Plan, gridY);
            }
            else
            {
                state.X = x;
                state.Y = y;
            }
            scene.ResyncSpawnedActorAfterStateOverride(handle.Id);
        }
        GD.Print($"LEVEL izombie zombie spawn handle={handle.Id} actor={card.ActorId} grid=({gridX},{gridY}) " +
                 $"x={(bungee ? BoardGeometry.GridToPixelX(gridX) : x):F1} bungee={bungee} tick={BattleTick}");
    }

    private void TickIZombie()
    {
        if (!IZombieActive) return;
        if (_izombieOutOfMoneyCounter > 0) _izombieOutOfMoneyCounter--;
        if (Phase == LevelPhase.Battle && _izombieSeedBankY < 0f)
            _izombieSeedBankY = Math.Min(0f, _izombieSeedBankY + 87f / 250f);
        foreach (var brain in _izombieBrains)
        {
            if (brain.TransparentCounter > 0) brain.TransparentCounter--;
        }
        if (_izombieNextStageCounter > 0)
        {
            _izombieNextStageCounter--;
            if (_izombieNextStageCounter == 0 && IsIZombieEndless)
                IZombiePuzzleNextStageClear();
            return;
        }
        if (Phase != LevelPhase.Battle) return;
        TickIZombieBrains();
        TickIZombieSunflowers();
        IZombieCheckDefeat();
    }

    /// <summary>Zombie::EatPlantOrBrain / AnimateChewEffect: a zombie whose attack rect reaches
    /// the brain (rect.x &lt;= 20) stops and eats it: counter-- per 100 Hz tick until 0 (counter
    /// starts 70), the brain is scored, and the zombie resumes walking (later dying at the
    /// board edge with no loot). Gargantuar/Imp/Bungee squish the brain instead. Bungee never eats.</summary>
    private void TickIZombieBrains()
    {
        if (Bridge is not IActorCombatBridge combat) return;
        var snapshots = combat.SnapshotActors();
        var scene = Bridge as ActorSceneBridge;
        foreach (var snapshot in snapshots)
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive) continue;
            var brain = _izombieBrains.FirstOrDefault(b => b.Row == snapshot.Row && b.Alive && !b.Squished);
            if (brain is null)
            {
                _izombiePinned.Remove(snapshot.Handle);
                // Zombie::CheckForBoardEdge: in I,Zombie reaching the house is DieNoLoot, not loss.
                if (snapshot.X <= BoardGeometry.GridToPixelX(0) - 100f)
                    combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
                continue;
            }
            // ActorSnapshot.ActorId is the spawn catalog id (Z_xx); rules key off the legacy
            // zombie type (ZOMBIE/BUNGEE_ZOMBIE/GARGANTUAR/POLE_VAULTING_ZOMBIE/BALLOON_ZOMBIE).
            var legacyId = scene?.TryGetActorState(snapshot.Handle)?.Definition.LegacyId ?? snapshot.ActorId;
            if (string.Equals(legacyId, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase)) continue;
            if (string.Equals(legacyId, "GARGANTUAR", StringComparison.OrdinalIgnoreCase))
            {
                // Zombie.cpp 2234-2246: Gargantuar smashes when IZombieGetBrainTarget != null.
                if (snapshot.X <= 50f) IZombieSquishBrain(brain);
                continue;
            }
            if (!_izombiePinned.TryGetValue(snapshot.Handle, out var pinnedX))
            {
                if (!IZombieRules.BrainInReach(legacyId, snapshot.X)) continue;
                pinnedX = (int)MathF.Floor(snapshot.X);
                _izombiePinned[snapshot.Handle] = pinnedX;
            }
            if (scene is not null && scene.TryGetActorState(snapshot.Handle) is { } state)
            {
                // Hold the eater at the brain: the port walker has no brain target, so pin its X.
                state.X = pinnedX;
                state.Speed = 0f;
                state.EatingActive = true;
            }
            brain.TransparentCounter = Math.Max(brain.TransparentCounter, 25);
            brain.Counter--;
            if (brain.Counter <= 0)
                IZombieEatBrain(brain);
        }
    }

    private void IZombieEatBrain(IZombieBrainRuntime brain)
    {
        if (!brain.Alive) return;
        brain.Alive = false;
        brain.Counter = 0;
        Audio.PlayCue("gulp");
        _izombiePinned.Clear();
        _izombieBrainsEaten++;
        _izombieScore++;
        GD.Print($"LEVEL izombie brain eaten row={brain.Row} score={_izombieScore} tick={BattleTick}");
        IZombieScoreBrain(brain, brain.X + 40f, brain.Y);
    }

    private void IZombieSquishBrain(IZombieBrainRuntime brain)
    {
        if (!brain.Alive) return;
        brain.Alive = false;
        brain.Squished = true;
        brain.Counter = 500;
        Audio.PlayCue("squish");
        _izombiePinned.Clear();
        _izombieBrainsEaten++;
        _izombieScore++;
        GD.Print($"LEVEL izombie brain squished row={brain.Row} score={_izombieScore} tick={BattleTick}");
        IZombieScoreBrain(brain, brain.X + 40f, brain.Y);
    }

    /// <summary>Challenge::IZombieScoreBrain 4910-4931 + SpawnLevelAward 2252-2284 /
    /// PuzzlePhaseComplete 4192-4219: progress 0..150; at 5 brains the IZ1..9 board drops the
    /// first-clear trophy or replay money bag; ENDLESS every 3rd stage (0-based %3==0) rolls a
    /// single Rand(100): &lt;30 money bag (Zen unavailable: both &lt;15 present and &lt;30 chocolate
    /// fall back), otherwise diamond bag; non-award stages FadeOutLevel directly.</summary>
    private void IZombieScoreBrain(IZombieBrainRuntime brain, float x, float y)
    {
        _progressMeterWidth = (int)(_izombieScore / 5f * 150f);
        if (_izombieScore < IZombieRules.BrainCount) return;
        if (IsIZombieEndless)
        {
            if (!IZombieRules.IsEndlessAwardStage(_izombieStage))
            {
                IZombieEndlessFadeOut();
                return;
            }
            IZombieSpawnEndlessAward(brain);
            return;
        }
        IZombieSpawnLevelAward(brain);
    }

    private void IZombieSpawnLevelAward(IZombieBrainRuntime brain)
    {
        if (_levelAwardActive || _levelAwardCollecting || _izombieReplayAwardPending || _izombieAwardSpawned)
            return;
        _izombieAwardSpawned = true;
        var x = BoardGeometry.GridToPixelX(0) + 40f;
        var y = BoardGeometry.GridToPixelY(0, brain.Row, Plan.Terrain) + 40f;
        if (_izombiePreviouslyBeatenAtStart)
        {
            // Challenge::SpawnLevelAward 2011-2013: HasBeatenChallenge -> COIN_AWARD_MONEY_BAG
            // at GridToPixel+40; Coin::Collect -> FadeOutLevel (no AwardScreen).
            _izombieReplayAwardPending = true;
            _izombieReplayAwardCoinId = AddCoin(CoinKind.AwardMoneyBag, (int)x, (int)y, CoinSpawnMotion.Coin);
            SpawnScaryPotterScreenFlash();
            GD.Print($"LEVEL izombie REPLAY award coin=AwardMoneyBag id={_izombieReplayAwardCoinId} pos=({x},{y}) tick={BattleTick}");
            return;
        }
        var reward = Definition.Reward;
        if (reward is null || !reward.HasDrop)
        {
            BeginNoRewardFadeOut();
            return;
        }
        BeginLevelAward(reward, x, y);
        SpawnScaryPotterScreenFlash();
        GD.Print($"LEVEL izombie FINAL award kind={reward.EffectiveKind} pos=({x},{y}) tick={BattleTick}");
    }

    private void IZombieSpawnEndlessAward(IZombieBrainRuntime brain)
    {
        if (_levelAwardActive || _levelAwardCollecting || _izombieEndlessAwardPending) return;
        var roll = _rng.NextBelow(100);
        var kind = roll < 30 ? CoinKind.AwardMoneyBag : CoinKind.AwardBagDiamond;
        var x = BoardGeometry.GridToPixelX(0) + 40f;
        var y = BoardGeometry.GridToPixelY(0, brain.Row, Plan.Terrain) + 40f;
        _izombieEndlessAwardCoinId = AddCoin(kind, (int)x, (int)y, CoinSpawnMotion.Coin);
        _izombieEndlessAwardPending = true;
        GD.Print($"LEVEL izombie ENDLESS AWARD stage={_izombieStage} roll={roll} kind={kind} " +
                 $"coinId={_izombieEndlessAwardCoinId} pos=({x},{y}) zenDisabled=true tick={BattleTick}");
    }

    /// <summary>Board::FadeOutLevel 1912-1920 non-final ENDLESS I,Zombie: nextSurvivalStageCounter
    /// = 500, ADVICE_MORE_IZOMBIE {STREAK} = mSurvivalStage+1, PuzzleSaveStreak, no win music.</summary>
    private void IZombieEndlessFadeOut()
    {
        if (_izombieNextStageCounter > 0) return;
        _izombieNextStageCounter = IZombieRules.StageClearTicks;
        ClearBoardAdvice();
        var streak = _izombieStage + 1;
        var template = Assets.Localization.Text("ADVICE_MORE_IZOMBIE",
            "More zombies are coming!\nCurrent Streak: {STREAK}");
        ShowBoardAdviceText("ADVICE_MORE_IZOMBIE", template.Replace("{STREAK}", streak.ToString()));
        GD.Print($"LEVEL izombie ENDLESS fade stage={_izombieStage} streak={streak} " +
                 $"nextStageCounter={_izombieNextStageCounter} tick={BattleTick}");
    }

    /// <summary>Challenge::PuzzleNextStageClear 4297-4350: all zombies DieNoLoot, all plants Die,
    /// grid items die, mSurvivalStage++, advice cleared, award flags reset, screen flash, then
    /// IZombieInitLevel for the new stage (last: new brains + Endless layout RNG).</summary>
    private void IZombiePuzzleNextStageClear()
    {
        if (Bridge is IActorCombatBridge combat)
        {
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!snapshot.IsAlive) continue;
                if (snapshot.IsZombie)
                    combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
                else if (snapshot.IsPlant)
                    combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Shovel);
            }
        }
        _izombieStage++;
        _izombieScore = 0;
        _progressMeterWidth = 0;
        _izombieNextStageCounter = 0;
        _izombieAwardSpawned = false;
        _izombieSelectedSlot = -1;
        _izombiePinned.Clear();
        _izombiePlants.Clear();
        _izombieOccupied.Clear();
        _izombieSunflowerHealth.Clear();
        _izombieBrains.Clear();
        ClearBoardAdvice();
        _izombieSeedBankY = 0f;
        IZombieSetupStage();
        SpawnScaryPotterScreenFlash();
        GD.Print($"LEVEL izombie next stage={_izombieStage} streak={_izombieClearedStages} " +
                 $"plants={_izombiePlants.Count} brains={IZombieBrainsLeft} tick={BattleTick}");
    }

    /// <summary>Sunflower eaten/destroyed sun drops: Zombie::EatPlant 7018-7028 →
    /// IZombiePlantDropRemainingSun 4952-4962. Every 40-HP stage crossed (or the lethal bite)
    /// AddCoin(COIN_SUN, COIN_MOTION_FROM_PLANT) at the plant position; the port polls the
    /// snapshot health each tick because the plant actors own the chew/damage.</summary>
    private void TickIZombieSunflowers()
    {
        if (Bridge is not IActorCombatBridge combat) return;
        if (_izombieSunflowerHealth.Count == 0) return;
        var snapshots = combat.SnapshotActors();
        foreach (var handle in _izombieSunflowerHealth.Keys.ToArray())
        {
            var snapshot = snapshots.FirstOrDefault(s => s.Handle == handle);
            var last = _izombieSunflowerHealth[handle];
            if (snapshot.Handle == handle && snapshot.IsAlive)
            {
                var health = snapshot.Health;
                if (last < 0)
                {
                    _izombieSunflowerHealth[handle] = health;
                    continue;
                }
                if (health < last)
                {
                    var coins = last / 40 != health / 40 || health <= 0;
                    if (coins) IZombieDropSunflowerSun(snapshot.X, snapshot.Y);
                    _izombieSunflowerHealth[handle] = health;
                }
                continue;
            }
            // Gone this tick: squish/lift/chomp/lethal bite all drop the remaining sun
            // (count = health/40 + 1 for Squish/BungeeLift; the lethal chew was usually 4 HP).
            if (last > 0)
            {
                var count = Math.Max(1, last / 40 + 1);
                for (var i = 0; i < count; i++)
                    IZombieDropSunflowerSun(snapshot.X + (snapshot.Handle == handle ? 0f : 0f), snapshot.Y);
            }
            _izombieSunflowerHealth.Remove(handle);
        }
    }

    private void IZombieDropSunflowerSun(float x, float y)
    {
        // AddCoin(COIN_SUN, COIN_MOTION_FROM_PLANT): CoinInitialize rolls velY -1.7-RandFloat(1.7),
        // velX -0.4+RandFloat(0.8), groundY y+15+Rand(20), startScale 0.4.
        var velocityY = -1.7f - (float)_rng.NextFloatRange(1.7);
        var velocityX = -0.4f + (float)_rng.NextFloatRange(0.8);
        var groundY = y + 15f + _rng.NextBelow(20);
        SpawnProducedSun(25, x, y, velocityX, velocityY, groundY, SunCoinRules.PlantInitialScale);
    }

    /// <summary>Challenge::IZombieUpdate 4766-4811: no zombie on the field AND banked+in-flight
    /// sun &lt; 50 AND no level award dropped AND no squash-falling / chomper-biting plant / potato
    /// mine particle → remove all money coins and ZombiesWon (I_ZOMBIE_DEATH_MESSAGE).</summary>
    private void IZombieCheckDefeat()
    {
        if (_izombieScore >= IZombieRules.BrainCount || _izombieNextStageCounter > 0) return;
        if (_levelAwardActive || _levelAwardCollecting || _izombieEndlessAwardPending || _izombieReplayAwardPending)
            return;
        if (AliveEnemyZombieCount > 0) return;
        if (_battleSun + SunBeingCollected >= 50) return;
        if (IZombieHasSpecialPlant()) return;
        _coins.RemoveAll(c => c.Kind is CoinKind.Silver or CoinKind.Gold or CoinKind.Diamond);
        IZombieLose();
    }

    private bool IZombieHasSpecialPlant()
    {
        if (Bridge is not ActorSceneBridge scene) return false;
        foreach (var handle in _izombiePlants)
        {
            if (scene.TryGetActorState(handle.Id) is not { IsAlive: true } state) continue;
            if (state.Definition.FindComponent("squash") is not null && SquashComponent.IsNotOnGround(state.State)) return true;
            if (state.Definition.FindComponent("chomper") is not null && state.State is 1 or 2 or 4) return true;
        }
        return false;
    }

    private void IZombieLose()
    {
        if (Phase != LevelPhase.Battle) return;
        _izombieSelectedSlot = -1;
        Phase = LevelPhase.Lost;
        LogPhase(Phase, "izombie: no zombies and less than 50 sun");
        if (!ResumeAudioSilent) Audio.StopMusic(0f);
        Audio.PlayCue("lose");
        GD.Print($"LEVEL izombie DEFEAT id={Definition.Id} stage={_izombieStage} sun={_battleSun} " +
                 $"score={_izombieScore} tick={BattleTick}");
    }
}
