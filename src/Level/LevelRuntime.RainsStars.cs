using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 Raining Seeds + Seeing Stars runtime. All rules mirror the 1.0.0.1051 reference
/// (work/coffee_ref_repo/src): Challenge.cpp 119-123 / 1683-1710 / 2363-2373 / 2777-2784 for
/// It's Raining Seeds and Challenge.cpp 259-262 / 1990-2002 / 2039-2060 / 2062-2085 / 2184-2196 /
/// 2227-2241 plus Challenge.h 509-516 for Seeing Stars. No level id is consulted.
/// </summary>
public sealed partial class LevelRuntime
{
    private int _rainingSeedsStateCounter;
    private int _artChallengeParticleSerial;
    private IReadOnlyList<int>? _seeingStarsRecycleWave;

    public bool RainingSeedsActive => Plan.MinigameMode == "raining_seeds";
    public bool SeeingStarsActive => Plan.MinigameMode == "seeing_stars";
    /// <summary>Scary Potter 4-5 and Raining Seeds both own COIN_USABLE_SEED_PACKET entities.</summary>
    public bool UsableSeedPacketsActive => ScaryPotterActive || RainingSeedsActive || SlotMachineActive;

    // ---- It's Raining Seeds ------------------------------------------------------------
    public int RainingSeedsStateCounter => _rainingSeedsStateCounter;
    public int RainingSeedsDropsSpawned { get; private set; }
    public bool RainingSeedsRainCueRequested { get; private set; }
    public string RainingSeedsLastDropSeedId { get; private set; } = string.Empty;
    public float RainingSeedsLastDropX { get; private set; }
    public float RainingSeedsLastDropGroundY { get; private set; }
    /// <summary>Shared-board RNG draws consumed by seed selection for the last spawned packet.</summary>
    public int RainingSeedsLastSeedPickDraws { get; private set; }

    private void InitializeRainingSeedsLevel()
    {
        if (!RainingSeedsActive)
            return;
        // Challenge::InitLevel 119-123: mChallengeStateCounter = 100; PlayFoley(FOLEY_RAIN).
        _rainingSeedsStateCounter = RainingSeedsRules.FirstCounter;
        _usableSeedPackets.Clear();
        RainingSeedsDropsSpawned = 0;
        RainingSeedsLastDropSeedId = string.Empty;
        RainingSeedsRainCueRequested = true;
        // PlayFoley consumes the shared board RNG through LevelAudioBridge, exactly like the
        // existing Stormy Night InitLevel cue (StormyNightRules / InitializeStormyNightLevel).
        Audio.PlayCue("rain");
        GD.Print($"LEVEL raining seeds init counter={_rainingSeedsStateCounter} foley=rain");
    }

    private void InitializeRainingSeedsBattle()
    {
        if (!RainingSeedsActive)
            return;
        GD.Print($"LEVEL raining seeds start battle counter={_rainingSeedsStateCounter}");
    }

    /// <summary>Board::UpdateGameObjects -> Coin::Update for the spawned usable seed packets.
    /// Runs before Challenge::Update in the source, so this is called from the board mode Tick
    /// (before UpdateWaves) once per Battle tick.</summary>
    private void TickRainingSeedsMode()
    {
        if (!RainingSeedsActive)
            return;
        UpdateUsableSeedPackets();
    }

    /// <summary>Challenge::Update 1953-1956 -> UpdateRainingSeeds 1683-1710. Called after
    /// UpdateWaves, which matches Board::UpdateGame -> UpdateWaves -> Challenge::Update.
    /// Every drop is a COIN_USABLE_SEED_PACKET thrown with COIN_MOTION_FROM_SKY_SLOW.</summary>
    private void TickRainingSeedsAfterWaves()
    {
        if (!RainingSeedsActive || Phase != LevelPhase.Battle || _levelAwardActive)
            return;
        // `HasLevelAwardDropped() || --mChallengeStateCounter != 0` — short-circuit: the
        // counter does not decrement after the level award exists.
        if (--_rainingSeedsStateCounter != 0)
            return;
        // RandRangeInt(500, 999) = 500 values; LibGDX/MTRand RandRangeInt is inclusive.
        _rainingSeedsStateCounter = _rng.NextBelow(RainingSeedsRules.CounterMaxInclusive -
            RainingSeedsRules.CounterMin + 1) + RainingSeedsRules.CounterMin;
        var x = _rng.NextBelow(RainingSeedsRules.SpawnXMaxInclusive -
            RainingSeedsRules.SpawnXMin + 1) + RainingSeedsRules.SpawnXMin;
        // CoinInitialize COIN_MOTION_FROM_SKY_SLOW (Coin.cpp 324-328): velY=0.33, velX=0,
        // mGroundY=Rand(250)+300. The AddCoin ground roll happens before seed selection.
        var groundY = RainingSeedsRules.SkyGroundY(_rng.NextBelow(RainingSeedsRules.GroundRange));
        var seed = PickRainingSeedsSeed();
        var packet = new UsableSeedPacketState
        {
            Id = _nextUsableSeedPacketId++,
            SeedIndex = seed.SeedIndex,
            SeedId = seed.Id,
            X = x,
            Y = RainingSeedsRules.SpawnY,
            VelocityX = 0f,
            VelocityY = RainingSeedsRules.SkyVelocityY,
            GroundY = groundY,
            Age = 0,
            DisappearCounter = 0,
            TimesDropped = 0,
            Scale = 1f,
            HitGround = false,
            Collected = false,
            FadeTicks = 0,
            IsAlive = true,
            FromSky = true,
        };
        _usableSeedPackets.Add(packet);
        RainingSeedsDropsSpawned++;
        RainingSeedsLastDropSeedId = seed.Id;
        RainingSeedsLastDropX = x;
        RainingSeedsLastDropGroundY = groundY;
        GD.Print($"LEVEL raining seeds drop id={packet.Id} seed={seed.Id} x={x} y={packet.Y} " +
                 $"ground={groundY} nextCounter={_rainingSeedsStateCounter} tick={BattleTick}");
    }

    /// <summary>Challenge::UpdateRainingSeeds seed selection 1692-1709. Consumes the shared
    /// board RNG in the source order: repeated Rand(GetSeedsAvailable()), then Rand(100) for
    /// the LilyPad override. SeedNotRecommended / HasSeedType / IsUpgrade / explicit exclusion
    /// are pure predicates and do not draw.</summary>
    private PlantDef PickRainingSeedsSeed()
    {
        var profile = _chooserProfileSnapshot ?? new SeedChooserProfile();
        var seedsAvailable = RainingSeedsRules.RetailSeedsAvailable(profile.AdventureFinished, profile.Level);
        if (seedsAvailable <= 0)
            seedsAvailable = 1;
        PlantDef chosen;
        var draws = 0;
        while (true)
        {
            var seedIndex = _rng.NextBelow(seedsAvailable);
            draws++;
            chosen = Data.GetPlant(seedIndex);
            if (SeedChooserAdvisor.NotRecommendedForLevel(Definition, chosen.Id) != SeedRecommendationFlags.None)
                continue;
            if (!RainingSeedsHasSeedType(seedIndex, chosen.Id, profile))
                continue;
            if (RainingSeedsRules.IsExcludedSeedId(chosen.Id))
                continue;
            break;
        }
        // if (Rand(100) < AnimateCurve(0, 18, CountPlantByType(LILYPAD), 30, 1, LINEAR))
        //     aSeedType = SEED_LILYPAD;
        var lilyPadCount = CountLivePlantsByLegacyId("LILY_PAD");
        var lilyRoll = _rng.NextBelow(100);
        draws++;
        if (RainingSeedsRules.LilyPadOverrideRoll(lilyPadCount, lilyRoll))
            chosen = Data.GetPlant("LILY_PAD");
        RainingSeedsLastSeedPickDraws = draws;
        return chosen;
    }

    /// <summary>LawnApp::HasSeedType 2274-2307: store plants come from mPurchases (profile
    /// Unlocks carries both reward and purchased plant ids in this port); every other seed
    /// type uses `seedIndex &lt; GetSeedsAvailable()`.</summary>
    private static bool RainingSeedsHasSeedType(int seedIndex, string seedId, SeedChooserProfile profile)
    {
        if (RainingSeedsRules.IsStorePlant(seedId))
            return profile.Unlocks.Any(id => string.Equals(id, seedId, StringComparison.OrdinalIgnoreCase));
        return seedIndex < RainingSeedsRules.RetailSeedsAvailable(profile.AdventureFinished, profile.Level);
    }

    private int CountLivePlantsByLegacyId(string legacyId)
    {
        if (Bridge is not IActorCombatBridge combat)
            return 0;
        var count = 0;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive)
                continue;
            var definition = SnapshotDefinition(snapshot);
            if (definition is not null && string.Equals(definition.LegacyId, legacyId, StringComparison.OrdinalIgnoreCase))
                count++;
        }
        return count;
    }

    // ---- Seeing Stars -------------------------------------------------------------------
    public bool SeeingStarsCompleted { get; private set; }
    public int SeeingStarsAwardSpawnCount { get; private set; }
    public int SeeingStarsMatchedPlantCount { get; private set; }
    public int SeeingStarsCompletionCheckCount { get; private set; }
    public int SeeingStarsLastAwardGridX { get; private set; } = -1;
    public int SeeingStarsLastAwardGridY { get; private set; } = -1;

    private void InitializeSeeingStarsBattle()
    {
        if (!SeeingStarsActive)
            return;
        // Challenge::StartLevel 259-262: DisplayAdvice(ADVICE_FILL_IN_STARFRUIT, HINT_FAST).
        ShowBoardAdvice("ADVICE_FILL_IN_STARFRUIT");
        SeeingStarsCompleted = false;
        SeeingStarsMatchedPlantCount = 0;
        SeeingStarsCompletionCheckCount = 0;
        GD.Print($"LEVEL seeing stars start battle advice=ADVICE_FILL_IN_STARFRUIT targets={SeeingStarsRules.TargetCount}");
    }

    /// <summary>Challenge::PlantAdded 2184-2196, called from Board::AddPlant after a seed-bank
    /// planting succeeds. Only an actual STARFRUIT seed on an outlined grid cell reacts.
    /// (Imitater carries card.SeedId=IMITATER so it never satisfies the pattern, matching
    /// plant-&gt;mSeedType == anArtSeed in the source.)</summary>
    private void OnSeeingStarsPlantPlaced(int gridX, int gridY, string plantedSeedId)
    {
        if (!SeeingStarsActive)
            return;
        if (SeeingStarsRules.TargetSeedAt(gridX, gridY) is null)
            return;
        if (!string.Equals(plantedSeedId, SeeingStarsRules.TargetSeedId, StringComparison.OrdinalIgnoreCase))
            return;
        SeeingStarsMatchedPlantCount++;
        var x = BoardGeometry.GridToPixelX(gridX) + 40f;
        var y = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 40f;
        // Challenge::PlantAdded: FOLEY_ART_CHALLENGE (SOUND_DIAMOND) + PARTICLE_PRESENT_PICKUP
        // at (plant.X+40, plant.Y+40) RENDER_LAYER_TOP.
        Audio.PlayCue("art_challenge");
        SpawnPresentPickupParticleAt(x, y, 0x41525453u);
        GD.Print($"LEVEL seeing stars matched plant grid=({gridX},{gridY}) seed={plantedSeedId} " +
                 $"count={SeeingStarsMatchedPlantCount} tick={BattleTick}");
        // CheckForCompleteArtChallenge(thePlant->mPlantCol, thePlant->mRow).
        if (IsSeeingStarsPatternComplete())
            SpawnSeeingStarsAward(gridX, gridY);
    }

    /// <summary>Challenge::CheckForCompleteArtChallenge 2039-2060: every non-empty art cell
    /// must contain STARFRUIT in the normal-position slot (LilyPad/Pumpkin other slots are
    /// ignored). Called only by PlantAdded, matching the source.</summary>
    private bool IsSeeingStarsPatternComplete()
    {
        SeeingStarsCompletionCheckCount++;
        if (_levelAwardActive)
            return false;
        for (var row = 0; row < SeeingStarsRules.Rows; row++)
        {
            for (var column = 0; column < SeeingStarsRules.Columns; column++)
            {
                var target = SeeingStarsRules.TargetSeedAt(column, row);
                if (target is null)
                    continue;
                FindPlantsAtCell(BoardGeometry.GridToPixelX(column), row, out _, out _, out var normal);
                var definition = normal is { } plant ? SnapshotDefinition(plant) : null;
                if (definition is null ||
                    !string.Equals(definition.LegacyId, target, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }
        return true;
    }

    /// <summary>EN 1051 Challenge::SpawnLevelAward 2252-2284 restricted to the Seeing Stars award:
    /// first clear drops COIN_TROPHY even at 48 trophies / replay drops COIN_AWARD_MONEY_BAG
    /// (MiniGameChallengeRules.SelectChallengeSpawnAwardKind). BeginLevelAward issues the single
    /// FOLEY_SPAWN_SUN before the coin RNG and drops at grid cell +40,+40 with COIN_MOTION_COIN;
    /// then SCREEN_FLASH is added and all live zombies take 1800 damage.</summary>
    private void SpawnSeeingStarsAward(int gridX, int gridY)
    {
        if (_levelAwardActive || SeeingStarsCompleted)
            return;
        var x = BoardGeometry.GridToPixelX(gridX) + 40f;
        var y = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 40f;
        var kind = MiniGameChallengeRules.SelectChallengeSpawnAwardKind(
            _miniGamePreviouslyBeatenAtStart, _miniGameTotalTrophiesBefore);
var reward = BuildMiniGameAwardReward(kind);
        SeeingStarsCompleted = true;
        SeeingStarsAwardSpawnCount++;
        SeeingStarsLastAwardGridX = gridX;
        SeeingStarsLastAwardGridY = gridY;
        // BeginLevelAward owns the single FOLEY_SPAWN_SUN, issued before its AddCoin RNG draws.
        BeginLevelAward(reward, x, y);
        // SpawnLevelAward 2019: AddPvzpParticle(BOARD_WIDTH/2, BOARD_HEIGHT/2, TOP, SCREEN_FLASH).
        SpawnScaryPotterScreenFlash();
        GD.Print($"LEVEL seeing stars award spawn grid=({gridX},{gridY}) at=({x:F1},{y:F1}) " +
                 $"kind={reward.EffectiveKind} previouslyBeaten={_miniGamePreviouslyBeatenAtStart} tick={BattleTick}");
        if (Bridge is IActorCombatBridge combat)
        {
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive)
                    continue;
                // SpawnLevelAward 2027-2034: TakeDamage(1800, 0U) on every living zombie.
                combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
            }
        }
    }

    /// <summary>Challenge::DrawArtChallenge 2062-2077 hides the ghost of a target cell once
    /// a normal-position plant exists there. Called by LevelScene every frame.
    /// </summary>
    public bool SeeingStarsGhostVisibleAt(int column, int row)
    {
        if (!SeeingStarsActive || SeeingStarsRules.TargetSeedAt(column, row) is null)
            return false;
        FindPlantsAtCell(BoardGeometry.GridToPixelX(column), row, out _, out _, out var normal);
        return normal is null;
    }

    /// <summary>Board::MouseDownWithPlant 3712-3717: PLANTING_NOT_ON_ART displays
    /// ADVICE_WRONG_ART_TYPE with {SEED} replaced by the outlined art seed's localized name.
    /// Returns true when this branch handled the failed click.</summary>
    public bool ShowSeeingStarsWrongArtAdvice(int gridX, int gridY)
    {
        if (!SeeingStarsActive || _selectedCard < 0 || _selectedCard >= _battleCards.Count)
            return false;
        var target = SeeingStarsRules.TargetSeedAt(gridX, gridY);
        if (target is null)
            return false;
        var card = _battleCards[_selectedCard];
        var placementActorId = EffectivePlacementActorId(card);
        if (!Bridge.TryGetActorDefinition(placementActorId, out var definition))
            return false;
        if (SeeingStarsRules.CanPlantOnTarget(definition.LegacyId))
            return false;
        var template = Assets.Localization.Text("ADVICE_WRONG_ART_TYPE", "You can only plant {SEED} seeds there");
        var seedName = Assets.Localization.Text(target, target);
        ShowBoardAdviceText("ADVICE_WRONG_ART_TYPE", template.Replace("{SEED}", seedName, StringComparison.Ordinal));
        return true;
    }

    /// <summary>Raining Seeds packets use the shared usable-seed list. PARTICLE_PRESENT_PICKUP
    /// is presentation-only with a deterministic seed and no shared-board RNG draw.</summary>
    private void SpawnPresentPickupParticleAt(float x, float y, uint salt)
    {
        if (!ParticleCatalog.TryGet("present_pickup", out var definition))
            return;
        var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^
            (uint)(++_artChallengeParticleSerial) * 2246822519u ^ salt);
        _zenPickupParticles.Add(new ParticleEffectState(definition, x, y, seed));
        ZenPickupParticlesSpawned++;
        ZenPickupLastParticleX = x;
        ZenPickupLastParticleY = y;
        GD.Print($"LEVEL art challenge PARTICLE_PRESENT_PICKUP at=({x:F1},{y:F1}) tick={BattleTick}");
    }

    // ---- Board modes --------------------------------------------------------------------
    /// <summary>Raining Seeds board: no standard seed-bank HUD, no sun counter, no chooser and no
    /// sky sun; mowers stay (Board::InitLawnMowers 1624-1634 only excludes the listed modes).</summary>
    private sealed class RainingSeedsMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public RainingSeedsMode(LevelRuntime host) => _host = host;
        public string Id => "raining_seeds";
        public bool UsesStandardSeedBankHud => false;
        public bool UsesSunCounter => false;
        public bool UsesSkySun => false;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => false;
        public void InitializeBattle() => _host.InitializeRainingSeedsBattle();
        public void Tick() => _host.TickRainingSeedsMode();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>Seeing Stars board: normal day seed bank/HUD, chooser, sky sun and mowers. The
    /// art-pattern gates live in CanPlantSeedAt / OnSeeingStarsPlantPlaced / LevelRuntime.Waves.</summary>
    private sealed class SeeingStarsMode : IBoardMode
    {
        private readonly LevelRuntime _host;
        public SeeingStarsMode(LevelRuntime host) => _host = host;
        public string Id => "seeing_stars";
        public bool UsesStandardSeedBankHud => true;
        public bool UsesSunCounter => true;
        public bool UsesSkySun => _host.Plan.SkySunEnabled;
        public bool UsesMowers => true;
        public bool UsesSeedChooser => true;
        public void InitializeBattle() => _host.InitializeSeeingStarsBattle();
        public void Tick() => _host.TickSeeingStarsMode();
        public bool IsCellAllowed(int gridX, int gridY) => true;
        public bool CanUseCard(int slot, int gridX, int gridY) => _host.CanPlant(slot, gridX, gridY);
        public bool TryUseCard(int slot, int gridX, int gridY) => _host.TryPlant(slot, gridX, gridY);
    }

    /// <summary>EffectSystem::Update for the one-shot SpawnLevelAward screen flash (same shared
    /// particle list Scary Potter uses for Challenge::SpawnLevelAward 2019).</summary>
    private void TickSeeingStarsMode()
    {
        if (!SeeingStarsActive)
            return;
        AdvanceScaryPotterShatterParticles();
        AdvancePuzzleScreenFlashes();
    }

    /// <summary>Seeing Stars: Board::IsContinuousChallenge keeps the final (40th) wave
    /// repeating forever; SpawnZombieWave resets mCurrentWave to mNumWaves-1 and replaces
    /// ZOMBIE_FLAG with ZOMBIE_NORMAL in that wave. No wave-clear victory exists — only the
    /// 14-Starfruit art pattern drops the award.</summary>
    private IReadOnlyList<int> SeeingStarsRecycleWaveTypes()
    {
        if (_seeingStarsRecycleWave is not null)
            return _seeingStarsRecycleWave;
        if (_waveZombiePlan.Count == 0)
            return Array.Empty<int>();
        var lastWave = _waveZombiePlan[WaveCount - 1];
        var flagTypeIndex = -1;
        var normalTypeIndex = -1;
        foreach (var zombie in Data.Zombies)
        {
            if (string.Equals(zombie.Id, "FLAG_ZOMBIE", StringComparison.OrdinalIgnoreCase))
                flagTypeIndex = zombie.TypeIndex;
            else if (string.Equals(zombie.Id, "ZOMBIE", StringComparison.OrdinalIgnoreCase))
                normalTypeIndex = zombie.TypeIndex;
        }
        var replaced = new int[lastWave.Count];
        for (var i = 0; i < lastWave.Count; i++)
        {
            replaced[i] = lastWave[i] == flagTypeIndex && normalTypeIndex >= 0 ? normalTypeIndex : lastWave[i];
        }
        _seeingStarsRecycleWave = replaced;
        return replaced;
    }
}
