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
    /// <summary>v1.2.7 v1127-mobile-save: raised after an I,Zombie ENDLESS round transition has
    /// fully built the next round (stage++, IZombieSetupStage done, counter=0, top screen flash
    /// spawned). LevelScene saves the resume slot (no RNG/gameplay change; mobile robustness).</summary>
    public event Action? IZombieEndlessRoundStarted;
    private readonly List<IZombieBrainRuntime> _izombieBrains = new();
    private readonly List<ActorSceneHandle> _izombiePlants = new();
    private readonly HashSet<(int Column, int Row)> _izombieOccupied = new();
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
        // Challenge::IZombieSetupPlant 4457: thePlant->mBlinkCountdown = 0.
        if (state.PlantBlink is { } blink)
        {
            blink.Countdown = 0;
            if (blink.Active) blink.EndBlink();
        }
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
            // v1.1.4 V114-save: record the state-changing card drop so a mid-level replay
            // reproduces the held packet / RNG / cue order exactly.
            LogResumeAction("izcancel");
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
        LogResumeAction("izpick", a: slot);
        Audio.PlayCue("card");
        GD.Print($"LEVEL izombie card pick slot={slot} seed={card.SeedId} cost={card.Cost} sun={SpendableSun}");
    }

    public void CancelIZombieSelection(bool playDropSound = true)
    {
        if (_izombieSelectedSlot < 0) return;
        _izombieSelectedSlot = -1;
        if (playDropSound) Audio.PlayCue("drop");
    }

    /// <summary>v1.1.6 V116-saves: right click in Battle cancels the held zombie packet
    /// through the scene directly (not through IZombieCardClicked/IZombieBoardClick). Journal
    /// the same "izcancel" action so replay drops the held packet and consumes the same drop RNG.</summary>
    public bool CancelIZombieSelectionFromInput()
    {
        if (_izombieSelectedSlot < 0) return false;
        LogResumeAction("izcancel");
        CancelIZombieSelection();
        return true;
    }

    /// <summary>Challenge::IZombieMouseDownWithZombie 4395-4437. Returns true when the press was
    /// consumed by the zombie cursor (success or line-advice failure). Off-grid/cancel clicks
    /// refresh the packet and play FOLEY_DROP.</summary>
    public bool IZombieBoardClick(Vector2 position, bool rightClick = false)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle || _izombieSelectedSlot < 0) return false;
        if (rightClick)
        {
            LogResumeAction("izcancel");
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
            LogResumeAction("izcancel");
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
                LogResumeAction("izplace", a: _izombieSelectedSlot, b: gridX, c: gridY);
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
                // Zombie.cpp 1072-1074: Bungee picks the target cell AFTER mPosX is set, then
                // mPosY=GetPosYBasedOnRow(mRow) includes this actor's persistent type offset.
                state.Y = GetRowYForRow(Plan, gridY, state.X) + state.RowYOffset;
            }
            else
            {
                state.X = x;
                // Challenge.cpp 4388-4391 only overwrites mPosX for non-Bungee card placement.
                // Keep the Initialize mPosY (sampled at the rolled X, including POGO/BALLOON
                // RowYOffset). Writing the x=0 request placeholder here dropped both the type
                // offset and Roof initialization placement.
            }
            scene.ResyncSpawnedActorAfterStateOverride(handle.Id);
        }
        GD.Print($"LEVEL izombie zombie spawn handle={handle.Id} actor={card.ActorId} grid=({gridX},{gridY}) " +
                 $"x={(bungee ? BoardGeometry.GridToPixelX(gridX) : x):F1} bungee={bungee} tick={BattleTick}");
    }

    private void TickIZombie()
    {
        if (!IZombieActive) return;
        // EffectSystem::Update: the one-shot RENDER_LAYER_TOP screen_flash advances every tick.
        AdvancePuzzleScreenFlashes();
        if (_izombieOutOfMoneyCounter > 0) _izombieOutOfMoneyCounter--;
        if (Phase == LevelPhase.Battle && _izombieSeedBankY < 0f)
            _izombieSeedBankY = Math.Min(0f, _izombieSeedBankY + 87f / 250f);
        // GridItem::UpdateBrain 559-574: SQUISHED counter 500 counts down and GridItemDie();
        // mTransparentCounter decays by 1 every 100 Hz tick (AnimateChewEffect re-arms it to 25).
        for (var i = _izombieBrains.Count - 1; i >= 0; i--)
        {
            var brain = _izombieBrains[i];
            if (!brain.Alive)
            {
                if (!brain.Squished) { _izombieBrains.RemoveAt(i); continue; }
                brain.Counter--;
                if (brain.Counter <= 0) { _izombieBrains.RemoveAt(i); continue; }
            }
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
        // Source tick order: Bridge.Tick (actors: eating/StartEating; the IZ sunflower AddCoin
        // now runs at the exact EatPlant/Squish/BungeeLift call sites via IActorHost hooks; the
        // Garg/Balloon/edge specials also belong to the actor phase) → Challenge::Update
        // (IZombieUpdate 4773-4776 PickRandomSpeed AFTER the actors' step).
        TickIZombieBrains();
        TickIZombieRerollSpeeds();
        IZombieCheckDefeat();
    }

    /// <summary>Challenge::IZombieUpdate 4773-4776 + Zombie::PickRandomSpeed 1096-1157. The
    /// walker's PickRandomSpeed owns each type's speed range; I,Zombie-specific overrides:
    /// Imp is fixed 0.9 in IZ; Digger walking is fixed 0.23 in IZ (0.12 elsewhere). Footabll/
    /// Ladder carrying/Newspaper mad/etc. ranges live in the actor data/components already.</summary>
    private void TickIZombieRerollSpeeds()
    {
        if (Bridge is not ActorSceneBridge scene || Bridge is not IActorHost host) return;
        foreach (var snapshot in scene.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive) continue;
            if (scene.TryGetActorState(snapshot.Handle) is not { IsZombie: true, IsAlive: true } state) continue;
            if (state.Phase == ActorPhase.Vaulting || state.IsEating || state.JustGotShotCounter >= -500) continue;
            var legacy = state.Definition.LegacyId;
            if (string.Equals(legacy, "IMP", StringComparison.OrdinalIgnoreCase))
            {
                state.Speed = 0.9f; // Zombie.cpp 1107-1110 IZ branch
                continue;
            }
            if (string.Equals(legacy, "DIGGER_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
                state.State == DiggerComponent.StateWalking)
            {
                state.Speed = 0.23f; // Zombie.cpp 1101-1106 IZ branch
                continue;
            }
            if (string.Equals(legacy, "DIGGER_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
                state.State is DiggerComponent.StateRising or DiggerComponent.StatePauseWithoutAxe or
                    DiggerComponent.StateRiseWithoutAxe or DiggerComponent.StateStunned or
                    DiggerComponent.StateCutscene)
                continue;
            state.GetComponent<WalkerComponent>()?.RerollSpeed(state, host);
        }
    }
    /// <summary>v1.1.0 Challenge::IZombieGetBrainTarget 4887-4907 exact geometry:
    /// Bungee / IsWalkingBackwards -> null; Polevaulter PRE_VAULT uses Rect(50+mX,0,20,115);
    /// otherwise Zombie::GetZombieAttackRect (ZombieAttackRules.GetAttackRect, data + live overrides);
    /// Balloon adds 25 to rect.x; rect.x &gt; 20 -> null; else the row brain when not SQUISHED.</summary>
    public bool IZombieGetBrainTarget(ActorInstance zombie, out IZombieBrainRuntime? brain)
    {
        brain = null;
        if (zombie is null) return false;
        var legacy = zombie.Definition.LegacyId;
        if (string.Equals(legacy, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase) ||
            ZombieAttackRules.IsWalkingBackwards(zombie))
            return false;
        float rectX;
        if (zombie.InPreVaultPhase && !zombie.Vaulted)
            rectX = zombie.X + 50f; // PHASE_POLEVAULTER_PRE_VAULT special rect
        else
        {
            var (left, _, _) = ZombieAttackRules.GetAttackRect(zombie);
            rectX = zombie.X + left;
        }
        if (string.Equals(legacy, "BALLOON_ZOMBIE", StringComparison.OrdinalIgnoreCase))
            rectX += 25f;
        if (rectX > 20f) return false;
        for (var i = 0; i < _izombieBrains.Count; i++)
        {
            var candidate = _izombieBrains[i];
            if (candidate.Row == zombie.Row && candidate.Alive && !candidate.Squished)
            {
                brain = candidate;
                return true;
            }
        }
        return false;
    }

    /// <summary>v1.1.0 Zombie::CheckIfPreyCaught 6742-6782 early-return list, mapped to the
    /// port's phase fields: BUNGEE/GARGANTUAR/REDEYE/ZAMBONI/CATAPULT/BOSS never use the eater;
    /// Bouncing Pogo, Bobsled, POLEVAULTER IN_VAULT/PRE_VAULT, Digger RISING/PAUSE_WITHOUT_AXE/
    /// RISE_WITHOUT_AXE/STUNNED, Imp GETTING_THROWN/LANDING, Dancer RISING, Dolphin phases,
    /// Ladder placing, !mHasHead, IsFlying/Falling, Up-ladder/in-out-of-pool/Bungee-drop heights,
    /// TangleKelp and immobilized zombies are excluded. BACKUP_DANCER walks backwards.
    /// </summary>
    private bool IZombieCanEatBrain(ActorInstance zombie)
    {
        if (!zombie.IsAlive) return false;
        var legacy = zombie.Definition.LegacyId;
        if (legacy is "BUNGEE_ZOMBIE" or "GARGANTUAR" or "REDEYE_GARGANTUAR" or "ZOMBONI"
            or "CATAPULT_ZOMBIE" or "BOSS")
            return false;
        if (ZombieAttackRules.IsWalkingBackwards(zombie)) return false;
        if (zombie.HeadDropped || zombie.Immobilized || zombie.Falling || zombie.Flying ||
            zombie.GraveRising || zombie.InPool || zombie.BungeeDropImmune || zombie.LadderClimbActive ||
            zombie.IsTangleKelpTarget || zombie.ChewBlocked)
            return false;
        // POLEVAULTER_PRE_VAULT / IN_VAULT early returns. PRE_VAULT is converted to POST_VAULT
        // by IZombieBrainInReach (Zombie.cpp 1684-1688) when a brain target exists.
        if (zombie.InPreVaultPhase && !zombie.Vaulted) return false;
        if (zombie.Phase == ActorPhase.Vaulting) return false;
        if (string.Equals(legacy, "IMP", StringComparison.OrdinalIgnoreCase) &&
            zombie.State is ImpComponent.StateThrown or ImpComponent.StateLanding) return false;
        if (string.Equals(legacy, "DIGGER_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
            zombie.State is DiggerComponent.StateRising or DiggerComponent.StatePauseWithoutAxe or
                DiggerComponent.StateRiseWithoutAxe or DiggerComponent.StateStunned) return false;
        if (string.Equals(legacy, "POGO_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
            PogoComponent.IsBouncingState(zombie.State)) return false;
        // DANCER_SNAPPING_FINGERS / _WITH_LIGHT / _HOLD (Zombie.cpp 6763-6765): the summoning
        // snap phases never eat; the DANCING_IN phase is NOT in the source exclusion list.
        if (string.Equals(legacy, "DANCING_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
            zombie.State is DancerComponent.StateSnapping or DancerComponent.StateHold or
                DancerComponent.StateSnappingRetry) return false;
        if (zombie.LadderPlacing) return false;
        // Dancer/Backup RISING is GraveRising (already returned above). Phases not modelled
        // by this port (DOLPHIN/SNORKEL/NEWSPAPER/JACK) are outside the I,Zombie seed bank.
        return true;
    }

    /// <summary>v1.1.0 host hook for WalkerComponent: CheckIfPreyCaught's IZombieGetBrainTarget
    /// gate. Also applies the two I,Zombie-specific pre-checks that run before eating in source:
    /// Balloon LandFlyer(0) when FLYING and in reach (Zombie.cpp 1625-1628) and Polevaulter
    /// POST_VAULT + StartWalkAnim(0) skipping the vault (1684-1688). Arms mTransparentCounter
    /// while the zombie is truly eating (AnimateChewEffect 4789-4793).</summary>
    public bool IZombieBrainInReach(ActorInstance zombie)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return false;
        var legacy = zombie.Definition.LegacyId;
        if (string.Equals(legacy, "POLE_VAULTING_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
            zombie.InPreVaultPhase && !zombie.Vaulted && !zombie.HeadDropped &&
            IZombieGetBrainTarget(zombie, out _))
        {
            // Zombie.cpp 1684-1688: mZombiePhase = PHASE_POLEVAULTER_POST_VAULT; StartWalkAnim(0)
            // (PickRandomSpeed + Rand(2) on the shared RNG).
            zombie.InPreVaultPhase = false;
            zombie.Vaulted = true;
            zombie.Phase = ActorPhase.Walking;
            if (Bridge is IActorHost actorHost)
                zombie.GetComponent<WalkerComponent>()?.StartWalkAnim(zombie, actorHost, 0);
        }
        if (!IZombieCanEatBrain(zombie)) return false;
        if (!IZombieGetBrainTarget(zombie, out _)) return false;
        // v1.1.10: the chew flash is armed ONLY by the eat-reanim timed events (0.14/0.68)
        // through IZombieBrainChewEffect (source AnimateChewEffect 4786-4792), never per tick.
        return true;
    }

    /// <summary>v1.1.0 host hook: Challenge::IZombieEatBrain 4934-4949 on the global eat beat.
    /// mIsEating/StartEating is owned by WalkerComponent; this decrements the 70-HP brain by
    /// exactly 1 and scores when it reaches 0 (SOUND_GULP, GridItemDie).</summary>
    public void IZombieBrainBite(ActorInstance zombie)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return;
        if (!IZombieGetBrainTarget(zombie, out var brain) || brain is null) return;
        brain.Counter--;
        if (brain.Counter <= 0) IZombieEatBrain(brain);
    }

    /// <summary>v1.1.10 Zombie::AnimateChewEffect 4786-4792 at an eat-reanim timed event
    /// (WalkerComponent.EmitChewFeedback): I,Zombie brain target → mTransparentCounter =
    /// max(cur, 25) and return; true when armed.</summary>
    public bool IZombieBrainChewEffect(ActorInstance zombie)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return false;
        if (!IZombieGetBrainTarget(zombie, out var brain) || brain is null) return false;
        brain.TransparentCounter = Math.Max(brain.TransparentCounter, 25);
        return true;
    }

    /// <summary>v1.2.3 Zombie.cpp 2234-2240: Gargantuar doSmash checks IZombieGetBrainTarget(this)
    /// directly (no IZombieCanEatBrain exclusion — that list is for eaters only).</summary>
    public bool IZombieGargantuarBrainInReach(ActorInstance zombie)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return false;
        return IZombieGetBrainTarget(zombie, out _);
    }

    /// <summary>v1.2.3 Zombie.cpp 2114-2121: Gargantuar smash .64 timed event —
    /// IZombieGetBrainTarget(this) → IZombieSquishBrain (squish cue + score). Called from
    /// GargantuarComponent BEFORE FOLEY_THUMP + ShakeBoard (1051 order 2124-2125).</summary>
    public bool IZombieGargantuarSquishBrainTimedEvent(ActorInstance zombie)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return false;
        if (!IZombieGetBrainTarget(zombie, out var brain) || brain is null) return false;
        IZombieSquishBrain(brain);
        return true;
    }

    /// <summary>Per-100Hz-tick I,Zombie zombie interactions owned outside the walker meal:
    /// CheckForBoardEdge (IZ DieNoLoot with per-type edges), Balloon LandFlyer, and
    /// Zamboni CheckSquish(DRIVE_OVER) 4138/6472-6497. Brain eating itself is in WalkerComponent
    /// via the IZombieBrainInReach/Bite host hooks. v1.2.3: the Gargantuar doSmash entry
    /// (2234-2240) and the .64 IZombieSquishBrain (2114-2121) live in GargantuarComponent via
    /// the IZombieGargantuarBrainInReach / IZombieGargantuarSquishBrainTimedEvent hooks so the
    /// component owns _fired and the 1051 squish→thump→shake order.</summary>
    private void TickIZombieBrains()
    {
        if (Bridge is not IActorCombatBridge combat || Bridge is not IActorHost host) return;
        var snapshots = combat.SnapshotActors();
        var scene = Bridge as ActorSceneBridge;
        foreach (var snapshot in snapshots)
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive) continue;
            if (scene?.TryGetActorState(snapshot.Handle) is not { IsZombie: true, IsAlive: true } state) continue;
            var legacy = state.Definition.LegacyId;
            // --- Zombie::CheckForBoardEdge 4434-4480: IZ reaching the board edge is DieNoLoot.
            var edgeX = -100f;
            if (legacy is "GARGANTUAR" or "REDEYE_GARGANTUAR" or "POLE_VAULTING_ZOMBIE") edgeX = -150f;
            else if (legacy is "CATAPULT_ZOMBIE" or "FOOTBALL_ZOMBIE" or "ZOMBONI") edgeX = -175f;
            else if (legacy is "BACKUP_DANCER" or "DANCING_ZOMBIE" or "SNORKEL_ZOMBIE") edgeX = -130f;
            if (ZombieAttackRules.IsWalkingBackwards(state) && state.X > 850f)
            {
                ActorSimulation.DieNoLoot(state, host);
                continue;
            }
            if (state.X <= edgeX)
            {
                if (!state.HeadDropped) { ActorSimulation.DieNoLoot(state, host); continue; }
                if (state.X <= edgeX + 70f)
                    combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
                continue;
            }
            // --- Balloon 1625-1628: FLYING balloon that reaches the brain lands immediately.
            if (string.Equals(legacy, "BALLOON_ZOMBIE", StringComparison.OrdinalIgnoreCase) &&
                state.State == BalloonComponent.StateFlying && IZombieGetBrainTarget(state, out _))
            {
                ActorSimulation.LandBalloonFlyer(state, 0, host);
                continue;
            }
            // --- Zamboni UpdateZombieZamboni 4138 CheckSquish(DRIVE_OVER); CheckSquish
            // 6472-6497 squishes plants, then IZombieGetBrainTarget -> IZombieSquishBrain.
            if (string.Equals(legacy, "ZOMBONI", StringComparison.OrdinalIgnoreCase))
            {
                if (IZombieGetBrainTarget(state, out var zBrain) && zBrain is not null)
                    IZombieSquishBrain(zBrain);
                continue;
            }
        }
    }
    private void IZombieEatBrain(IZombieBrainRuntime brain)
    {
        if (!brain.Alive) return;
        brain.Alive = false;
        brain.Counter = 0;
        Audio.PlayCue("gulp");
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
        // 4927-4930: DropLootPiece(brain.posX+40, brain.posY-50, 12) unless the 5th brain is also
        // a PuzzleIsAwardStage() (IZ non-Endless: always; ENDLESS: every 3rd zero-based stage).
        var awardStage = !IsIZombieEndless || IZombieRules.IsEndlessAwardStage(_izombieStage);
        if (_izombieScore != IZombieRules.BrainCount || !awardStage)
            RequestLootPiece(brain.X + 40f, brain.Y - 50f, 12, ZombieLootReason.NormalDeath);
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
        // CN_V2 Challenge::SpawnLevelAward 0x424B13..0x424B42: standalone I,Zombie first clear
        // with exactly the 48th trophy pending (47 before) uses COIN_AWARD_GOLD_SUNFLOWER.
        if (!IsAdventureMode && _miniGameTotalTrophiesBefore == 47)
            reward = BuildMiniGameAwardReward(MiniGameChallengeRules.GoldSunflower);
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
        _izombieNextStageCounter = 0;
        _progressMeterWidth = 0;
        // v1.2.6 Challenge::PuzzleNextStageClear 4297-4350 sweep: every on-board zombie
        // (including dying/corpse/burned) DieNoLoot (no death clip, no loot, no RNG), every
        // plant Die (RequestRemove), every actor node removed immediately and every transient
        // FX sibling node / particle system / transient gameplay sound cleared. Then
        // PlaySample(SOUND_HUGE_WAVE) once (source order: at the top of the sweep; the port
        // clears transient audio first so the huge-wave cue is not stopped by its own sweep).
        var removedActors = ClearPuzzleTransitionActorsAndEffects("izombie-puzzle-next-stage");
        if (!ResumeAudioSilent) Audio.PlaySfx("hugewave.ogg", -8f); // SOUND_HUGE_WAVE, exactly once
        // Coin sweep: COIN_USABLE_SEED_PACKET Die(); all other coins TryAutoCollectAfterLevelAward().
        // I,Zombie has no usable seed packets (Scary Potter only); the whitelist also leaves the
        // level-award money/diamond bags alone so no money due to the player is swallowed.
        AutoCollectMoneyAfterLevelAward();
        _izombieStage++;
        _izombieScore = 0;
        _izombieAwardSpawned = false;
        _izombieEndlessAwardPending = false;
        _izombieEndlessAwardCoinId = -1;
        _izombieSelectedSlot = -1;
        _izombiePlants.Clear();
        _izombieOccupied.Clear();
        // GridItemDie: every brain GridItem is removed; IZombieInitLevel below repopulates.
        _izombieBrains.Clear();
        ClearBoardAdvice();
        _izombieSeedBankY = 0f;
        // Source order: AddTodParticle(400,300,RENDER_LAYER_TOP,PARTICLE_SCREEN_FLASH) inside
        // PuzzleNextStageClear, then the caller runs IZombieInitLevel/ScaryPotterPopulate.
        SpawnScaryPotterScreenFlash();
        IZombieSetupStage();
        GD.Print($"LEVEL izombie next stage={_izombieStage} streak={_izombieClearedStages} " +
                 $"plants={_izombiePlants.Count} brains={IZombieBrainsLeft} tick={BattleTick} " +
                 $"removedActors={removedActors} flashes={_puzzleScreenFlashes.Count}");
        // v1.2.7: new round fully established -> scene auto-saves it (handler guards _selfTest).
        IZombieEndlessRoundStarted?.Invoke();
    }

    /// <summary>v1.1.0 V110-42: Zombie::EatPlant 7020-7028. Called from ActorSimulation.ApplyDamage
    /// on the zombie's eat beat BEFORE the plant's health decrement: an I,Zombie sunflower drops
    /// ONE sun when the bite would cross a 40-HP stage or kill it ((health-amount)/40 <
    /// health/40 || health-amount <= 0). Same call point and RNG order as the source EatPlant.</summary>
    public void IZombiePlantEatSunDrop(ActorInstance plant, int amount)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return;
        if (plant is null || !plant.IsPlant || !plant.IsAlive) return;
        if (!string.Equals(plant.Definition.LegacyId, "SUNFLOWER", StringComparison.OrdinalIgnoreCase)) return;
        var before = plant.Health;
        var after = before - Math.Max(0, amount);
        if (after / 40 < before / 40 || after <= 0)
            IZombieDropSunflowerSun(plant.X, plant.Y);
    }

    /// <summary>v1.1.0 V110-42: Challenge::IZombiePlantDropRemainingSun 4952-4962. Called at the
    /// exact Plant::Squish 2373-2376 and Zombie::BungeeLiftTarget 1215-1218 call sites:
    /// health/40+1 sun coins at plant.X+5*i, plant.Y (current health at that moment).</summary>
    public void IZombiePlantDropRemainingSun(ActorInstance plant)
    {
        if (!IZombieActive || Phase != LevelPhase.Battle) return;
        if (plant is null || !plant.IsPlant) return;
        if (!string.Equals(plant.Definition.LegacyId, "SUNFLOWER", StringComparison.OrdinalIgnoreCase)) return;
        var count = plant.Health / 40 + 1;
        for (var i = 0; i < count; i++)
            IZombieDropSunflowerSun(plant.X + 5f * i, plant.Y);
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
