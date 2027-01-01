using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>
    /// 原版 Board::UpdateZombieSpawning 的波次节奏（1.0.0.1051 §7）：
    /// huge-wave 警告冻结倒计时；上一波剩余血降到 rand(0.5,0.65)*本波血 之后，
    /// 只要已过 400 tick 就把倒计时压到 200 tick（“不拖”的动态提前），
    /// 否则普通波 2500+Rand(600)、下一波是旗帜波时 4500。每 tick 顺序与原版一致：
    /// 警告 → 倒计时-- → 血量提前 → 5 tick 触发 → 0 生成。
    /// </summary>
    private void UpdateWaves()
    {
        // r141 ScaryPotter: Challenge::UpdateZombieSpawning returns true for IsScaryPotterLevel
        // (Challenge.cpp 2661-2670) so no wave is ever spawned; the precomposed 20-wave table
        // is retained only because original PickZombieWaves consumed those RNG draws at InitLevel.
        if (ScaryPotterActive)
            return;
        // v1.0.28 I,Zombie: Challenge::UpdateZombieSpawning returns for IsIZombieLevel; the 40
        // source waves exist only for the shared PickZombieWaves RNG consumed in the ctor.
        if (IZombieActive)
            return;
        // v1.0.21 SLOT_MACHINE: Board::UpdateZombieSpawning 5277-5281 returns while
        // TUTORIAL_SLOT_MACHINE_PULL; no wave countdown advances until the first paid pull.
        if (SlotMachineActive && !_slotMachineHasPulled)
            return;
        // W5 M10 Challenge::UpdateZombieSpawning returns true for IsFinalBossLevel
        // (Challenge.cpp 2653-2671): normal zombie waves are suppressed; the boss is the only
        // spawner via BossComponent and victory is handled by its BossDefeated callback.
        if (Definition.Boss is { Enabled: true, SuppressNormalWaves: true })
            return;
        // Generic whack_a_zombie mode: original Challenge::WhackAZombieSpawning replaces
        // Board::UpdateZombieSpawning entirely; normal point budgets are never read.
        if (WhackAZombieActive)
        {
            UpdateWhackWaves();
            return;
        }
        // v1.0.21 LAST_STAND: Challenge::UpdateZombieSpawning returns early while the challenge
        // state is not ONSLAUGHT (2935). The player can plant freely; no countdown/wave spawns.
        if (IsLastStandMode && !_lastStandOnslaught)
            return;
        // r109: release any staged follower of a triggered wave whose interval tick has arrived.
        // Runs before every early return / win check so the last wave drains and a pending
        // follower can never be skipped by WinLevel or by _waveIndex >= WaveCount.
        PumpPendingWaveSpawns();
        // 原版 mFinalWaveSoundCounter 在函数最前面递减（最后一波后 _waveIndex 已到头）。
        if (_finalWaveCueCountdown > 0)
        {
            _finalWaveCueCountdown--;
            if (_finalWaveCueCountdown == 0)
            {
                _finalWaveAnnounced = true;
                // Board::NextWaveComing: SOUND_FINALWAVE fires 60 ticks after REANIM_FINAL_WAVE.
                if (!ResumeAudioSilent) Audio.PlaySfx("finalwave.ogg", -8f);
                GD.Print($"LEVEL final wave announced wave={_waveIndex}/{WaveCount} tick={BattleTick} " +
                         "sfx=finalwave.ogg");
            }
        }
        // v1.0.28 Board::UpdateZombieSpawning 5391-5392: HasLevelAwardDropped() returns
        // after the final-wave sound counter (5376-5383) and before the rise-from-grave /
        // wave countdown / huge-wave blocks. HasLevelAwardDropped covers the dropped award,
        // the Won phase and the survival 500-tick stage-clear (mLevelAwardSpawned ||
        // mNextSurvivalStageCounter > 0, 5304-5308); _levelAwardActive alone missed the clear.
        if (HasLevelAwardDropped)
            return;
        // Board::UpdateZombieSpawning 5286-5293: decremented at the top of the tick, before
        // the mCurrentWave==mNumWaves early return. At zero the grave pass spawns one rising
        // zombie for each valid stone, independent of the normal wave table.
        if (_riseFromGraveCounter > 0)
        {
            _riseFromGraveCounter--;
            if (_riseFromGraveCounter == 0)
                SpawnZombiesFromGraves();
        }

        if (AliveEnemyZombieCount == 0 && _waveIndex >= WaveCount && WaveCount > 0 &&
            _pendingWaveSpawns.Count == 0)
        {
            if (IsSurvivalMode)
            {
                OnSurvivalAllEnemiesDefeated();
                return;
            }
            if (IsLastStandMode)
            {
                // Zombie::TrySpawnLevelAward 7163-7173: non-final -> FadeOutLevel + 10 suns;
                // final stage -> WinLevel (generic mini-game trophy/moneybag award).
                OnLastStandAllEnemiesDefeated();
                return;
            }
            // v1.0.21 Seeing Stars is IsContinuousChallenge (LawnApp.cpp 2032-2042): wave
            // exhaustion never ends the level; only the art pattern drops the award. The
            // original 5335-5349 falls through and keeps the last wave cycling.
            if (!SeeingStarsActive && !SlotMachineActive && !BeghouledActive)
            {
                WinLevel();
                return;
            }
        }
        if (IsSurvivalMode && _waveIndex >= WaveCount && WaveCount > 0)
        {
            // Board::UpdateZombieSpawning 5445-5469: after the last wave was spawned, a
            // non-final stage keeps a 5499-tick countdown (ZOMBIE_COUNTDOWN_BEFORE_REPICK+1);
            // clearing the wave's health shortens it to 200. Endless always takes this path;
            // the final normal/hard stage waits for the last zombie's trophy award instead.
            if (IsFinalSurvivalStage || _survivalNextStageCounter > 0 || _survivalFadeOutStarted)
                return;
            _waveCountdown--;
            if (_waveCountdown > 200 && _waveCountdownStart - _waveCountdown > 400 &&
                TotalZombiesHealthInWave(_waveIndex - 1) <= _zombieHealthToNextWave)
                _waveCountdown = 200;
            if (_waveCountdown <= 0)
                SurvivalBeginStageFadeOut();
            return;
        }
        // Both Seeing Stars and Slot Machine are IsContinuousChallenge(): once the 40-wave
        // table is exhausted they keep cycling the final wave instead of ending the level.
        if (_waveIndex >= WaveCount && !SeeingStarsActive && !SlotMachineActive && !BeghouledActive)
            return;
        if (TutorialBlocksSpawning)
            return;

        var waves = _waveSchedule;

        // 原版 mHugeWaveCountDown：警告期间不推进出怪倒计时。
        if (_hugeWaveCountdown > 0)
        {
            _hugeWaveCountdown--;
            if (_hugeWaveCountdown == 0)
            {
                GD.Print($"LEVEL huge wave warning ended battle={BattleTick} wave={_waveIndex + 1}/{WaveCount}");
                NextWaveComing();
                _waveCountdown = 1;
                // Board.cpp:5298-5303 falls through: mZombieCountDown=1 is decremented by the
                // common code below in this same tick -> 0 -> SpawnZombieWave (no +1 tick).
            }
            else if (_hugeWaveCountdown == Math.Max(0, waves.HugeWaveWarningTicks - 25))
            {
                // 原版在 mHugeWaveCountDown == 725（750-25）播放 SOUND_HUGE_WAVE 后也 fall
                // through 到底下的 countdown--（不再 return）。旧实现 return 导致每波晚 1 tick。
                TriggerHugeWave();
            }
            else
            {
                var warning = Math.Max(1, waves.HugeWaveWarningTicks);
                // v1.0.28 Board::UpdateZombieSpawning 5420-5436: day/pool/fog/roof (scheme-1
                // tunes) call Music::StartBurst at mHugeWaveCountDown == 400 (warning 750 =>
                // 350 ticks after the warning starts); NIGHT_MOONGRAINS (scheme 2) calls it at
                // 700 (only 50 ticks after). The old shared warning-350 trigger fired the night
                // tune 300 ticks late.
                var nightTune = string.Equals(Audio.LastMusicTrack, "nightmusic", StringComparison.OrdinalIgnoreCase);
                var burstAt = HugeWaveBurstTriggerCountdown(warning, nightTune);
                if (_hugeWaveCountdown == burstAt)
                {
                    if (!ResumeAudioSilent) Audio.TickMusicBurst(AliveZombieCount, 1, false, true);
                }
                return;
            }
        }

        _waveCountdown--;

        var floor = Math.Clamp(waves.HealthFloorCountdown, 1, 100_000);
        var elapsed = _waveCountdownStart - _waveCountdown;
        if (_waveCountdown > floor &&
            elapsed > Math.Max(0, waves.HealthMinElapsedTicks) &&
            _zombieHealthToNextWave >= 0)
        {
            var waveHealth = TotalZombiesHealthInWave(_waveIndex - 1);
            if (waveHealth <= _zombieHealthToNextWave)
            {
                _waveCountdown = floor;
                GD.Print($"LEVEL wave advance battle={BattleTick} health={waveHealth} " +
                         $"threshold={_zombieHealthToNextWave} elapsed={elapsed} -> countdown={_waveCountdown}");
            }
        }

        var trigger = Math.Clamp(waves.HugeWaveTriggerCountdown, 1, 100_000);
        if (_waveCountdown == trigger)
        {
            if (waves.IsFlagWave(_waveIndex) || waves.IsHugeWave(_waveIndex))
            {
                _hugeWaveCountdown = Math.Max(1, waves.HugeWaveWarningTicks);
                GD.Print($"LEVEL huge wave warning battle={BattleTick} wave={_waveIndex + 1}/{WaveCount} " +
                         $"ticks={_hugeWaveCountdown} flag={waves.IsFlagWave(_waveIndex)} " +
                         $"textKey={waves.HugeWaveWarningTextKey}");
                return;
            }
            NextWaveComing();
        }

        if (_waveCountdown > 0)
            return;

        // Continuous final-wave recycle (SpawnZombieWave 2722-2724 resets mCurrentWave to
        // mNumWaves-1 inside SpawnZombieWave before reading the wave table).
        if ((SeeingStarsActive || SlotMachineActive || BeghouledActive) && _waveIndex >= WaveCount)
            SpawnWave(WaveCount - 1);
        else
            SpawnWave(_waveIndex);
    }

    /// <summary>
    /// 原版 Board::NextWaveComing：生成前 5 tick 的提示点（第一波 awoga、旗帜波 siren、
    /// 最后一波 final wave）。HUD 横幅/音效归 HUD/Audio，本类只推进可观测状态。
    /// </summary>
    private void NextWaveComing()
    {
        _waveIncomingCount++;
        var incoming = _waveIndex;
        // Board::NextWaveComing 5350-5356: a survival stage with repick suppresses the FINAL WAVE
        // banner/sound; only the final normal/hard stage (IsSurvivalStageWithRepick()==false) shows it.
        // Board::NextWaveComing 5340-5356 adds FINAL_WAVE only for currentWave+1 == mNumWaves
        // and NOT IsContinuousChallenge(). Seeing Stars never shows the final-wave banner.
        var isFinal = incoming + 1 == WaveCount && !(IsSurvivalMode && !IsFinalSurvivalStage) &&
            !SeeingStarsActive && !SlotMachineActive && !BeghouledActive && !IsLastStandMode;
        // Whack boards have no flag waves; NextWaveComing plays the siren for the wave
        // entering the final wave (mCurrentWave == mNumWaves - 1). After a continuous recycle
        // mCurrentWave is mNumWaves (40), so IsFlagWave(incoming) is false.
        var incomingFlag = WhackAZombieActive
            ? incoming == WaveCount - 1
            : incoming < WaveCount && _waveSchedule.IsFlagWave(incoming);
        // Source-r12b: NextWaveComing plays awooga only for the very first wave and
        // siren only for the incoming flag wave; ordinary later waves are silent.
        if (!ResumeAudioSilent)
        {
            if (incoming == 0)
                Audio.PlaySfx("awooga.ogg", -10f);
            else if (incomingFlag)
                Audio.PlaySfx(Definition.Intro?.SirenSound ?? "siren.ogg", -13f);
        }
        GD.Print($"LEVEL next wave coming battle={BattleTick} wave={incoming + 1}/{WaveCount} " +
                 $"final={isFinal} flag={incomingFlag}");
        if (isFinal)
        {
            // Source-12b §6.2: NextWaveComing at huge==0 adds
            // AddReanimation(0,30,ABOVE_UI,order0,FinalWave) and sets the 60-tick
            // finalwave.ogg timer. The banner is one-shot 23f@12fps = 192 ticks.
            _finalWaveBannerTick = BattleTick;
            _finalWaveCueCountdown = 60;
            GD.Print($"LEVEL final wave banner added battle={BattleTick} x=0 y=30 layer=above_ui reanim=FinalWave");
        }
    }

    /// <summary>v1.0.28 Board::UpdateZombieSpawning 5420-5436: huge-wave warning countdown
    /// value at which Music::StartBurst is called. Day/pool/fog/roof (scheme 1) start at 400
    /// (750-tick warning - 350); NIGHT_MOONGRAINS (scheme 2) starts at 700 (warning - 50).</summary>
    internal static int HugeWaveBurstTriggerCountdown(int warningTicks, bool nightTune) =>
        Math.Max(0, warningTicks - (nightTune ? 50 : 350));

    /// <summary>r118 Board::RowCanHaveZombieType (Board.cpp:2519-2572, adventure path).
    /// RowCanHaveZombies = playable row; pool rows restrict types and are empty for ordinary
    /// zombies during mCurrentWave 0..4; pool-only types never use land rows; bobsled needs ice.
    /// R163: row 0 never receives Gargantuar/Redeye outside Survival (2557-2563) and a Dancer
    /// outside pool/fog needs both adjacent rows spawnable (2564-2569). `isSurvivalMode` is
    /// always false for the currently shipped Adventure/minigame modes (no Survival entry).
    /// Reads only data flags (PoolCapable/PoolOnly/RequiresIceRow), never an actor id.</summary>
    private bool RowCanHaveZombieType(ActorDefinition zombieDefinition, int row, int currentWave,
        bool isSurvivalMode = false)
    {
        if (row < 0 || row >= Plan.Rows || !Plan.PlayableRows.Contains(row))
            return false;
        var water = BoardGeometry.IsWaterRow(Plan.Terrain, row);
        if (water)
        {
            if (!zombieDefinition.PoolCapable)
                return false;
            if (currentWave < 5 && !zombieDefinition.PoolOnly)
                return false;
        }
        else if (zombieDefinition.PoolOnly)
        {
            return false;
        }
        if (zombieDefinition.RequiresIceRow && IceTimer(row) == 0)
            return false;
        // Zombie.cpp 2557-2563: outside Survival the top row (row 0) may never spawn a
        // Gargantuar or a Red-eyed Gargantuar. Survival Endless is the only mode that can.
        // Gargantuar family is identified by its data component (Z_24 + Z_33 both have it).
        if (row == 0 && !isSurvivalMode && zombieDefinition.HasComponent("gargantuar"))
            return false;
        // Zombie.cpp 2564-2569: outside StageHasPool (pool or fog) a Dancer needs both
        // adjacent rows to be playable because its backup-dancer slots use row -1 / +1.
        if (zombieDefinition.HasComponent("dancer") && !BoardGeometry.HasPool(Plan.Terrain) &&
            !(Plan.PlayableRows.Contains(row - 1) && Plan.PlayableRows.Contains(row + 1)))
            return false;
        return true;
    }

    /// <summary>R164 IActorHost: Board::RowCanHaveZombieType for a component-driven summon
    /// (Zombie::SummonBackupDancer 2817 calls it with ZOMBIE_BACKUP_DANCER before AddZombie).
    /// Reuses the exact wave-path predicate: PlayableRows (the port's sodded/can-host-zombie
    /// rows; unsodded rows in 1-1/1-2 are absent), pool/high-ground type rules, current-wave
    /// pool restriction, bobsled ice, row-0 Gargantuar and Dancer neighbour checks.
    /// Unindexed actor ids fall back to the playable-row bounds check only.</summary>
    public bool RowCanHaveZombieTypeForSummon(string actorId, int row)
    {
        if (row < 0 || row >= Plan.Rows)
            return false;
        if (!Bridge.TryGetActorDefinition(actorId, out var definition))
            return Plan.PlayableRows.Contains(row);
        return RowCanHaveZombieType(definition, row, _waveIndex, IsSurvivalMode);
    }

    private void SpawnWave(int waveIndex)
    {
        RecordBattleOrder("wave" + waveIndex);
        // Challenge::SpawnZombieWave 3017-3025 (survival night final wave adds a grave when
        // below the normal 8 / hard+endless 12 limit). Runs before the wave actors are created
        // exactly like Board::SpawnZombieWave -> mChallenge->SpawnZombieWave().
        if (IsSurvivalMode && Plan.Terrain == TerrainKind.Night && waveIndex == WaveCount - 1)
            SurvivalNightFinalWaveGrave();
        // r41/B17: use the table precomposed at init (original PickZombieWaves / mZombiesInWave).
        // SpawnWave must not spend composition RNG: only row/x/threshold/countdown draws remain,
        // identical to the original battle consuming the already-filled wave table.
        // v1.0.21 Seeing Stars: Challenge::SpawnZombieWave 2722-2737 recycles the final wave.
        // When mCurrentWave == mNumWaves it resets CurrentWave to mNumWaves-1 and replaces the
        // flag zombie in that wave table with ZOMBIE_NORMAL. The wave index stays the flag wave
        // for IsFlagWave (siren / spawn x offset) and the post-spawn countdown uses the
        // incremented CurrentWave == mNumWaves (not a flag wave). No extra RNG is drawn here.
        // SLOT_MACHINE is continuous too: Challenge::SpawnZombieWave resets mCurrentWave to
        // mNumWaves-1 and replaces the flag zombie in the final wave table with ZOMBIE_NORMAL.
        var seeingStarsRecycle = (SeeingStarsActive || SlotMachineActive || BeghouledActive) && _waveIndex >= WaveCount;
        var typeIndices = seeingStarsRecycle ? SeeingStarsRecycleWaveTypes() : _waveZombiePlan[waveIndex];
        var spawned = new List<int>(typeIndices.Count);
        var spawnedRows = new List<int>(typeIndices.Count);
        // r44 / R43A-01: Board::SpawnZombieWave -> AddZombieInRow -> Zombie::Initialize now
        // draws variant Rand(5) -> x Rand(40) (+40 on a flag wave) -> groan Rand(101) inside
        // the actor spawn on the SAME shared RNG. LevelRuntime must NOT draw x here before
        // Bridge.Spawn: that swapped the original variant and x tokens (R43A-02). The data
        // flags RollInitializeSpawnX + IsFlagWave carry the wave context; the bridge records
        // the actually rolled X in SpawnRequests.
        var isFlagWave = _waveSchedule.IsFlagWave(waveIndex);
        // r109 same-wave stagger: the whole wave is still created in this trigger tick, in the
        // original order, so the variant/x/groan/speed RNG draws and the armor-weighted
        // wave-start health + threshold/countdown rolls stay the exact original trigger-tick
        // sequence. Followers after the first are STAGED by the bridge: hidden, not ticked, not
        // in SnapshotActors/SpawnRequests/target lists/shadow. LevelRuntime releases them one
        // per WaveSpawnStaggerTicks interval (PumpPendingWaveSpawns) so the wave walks in over
        // time instead of popping in as one batch. 0 = legacy same-tick whole wave (old saves).
        var stagedBridge = _waveSpawnStaggerTicks > 0 ? Bridge as IActorStagedSpawnBridge : null;
        // R165: Challenge::SpawnZombieWave (Challenge.cpp 2760) at the top of Board::SpawnZombieWave:
        // IsBungeeBlitzLevel() && aIsFlagWave -> DisplayAdvice("[ADVICE_BUNGEES_INCOMING]",
        // MESSAGE_STYLE_HINT_FAST, ADVICE_NONE) (500 ticks). Adventure 5-5 is Bungee Blitz
        // (LawnApp::IsBungeeBlitzLevel -> mLevel == 45), so its flag waves show the hint.
        if (BungeeBlitzActive && isFlagWave)
            ShowBoardAdvice("ADVICE_BUNGEES_INCOMING");
        if (BungeeBlitzActive)
            SpawnBungeeBlitzWave(waveIndex, typeIndices, spawned, spawnedRows);
        else
        foreach (var typeIndex in typeIndices)
        {
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId))
                continue;
            // Source-r40 Board::PickRowForNewZombie FUN_0040dc50: smooth six-row array, not a
            // uniform draw. Each pick immediately advances last/second so the NEXT zombie of the
            // same wave already sees updated counters; recently mowered rows use 0.01/0.5/1.0.
            // One RandFloat draw per pick, the same 31-bit draw count as the replaced row pick.
            // r116 3-3 Board::RowCanHaveZombieType + IsZombieTypePoolOnly (Board.cpp:2514-2554):
            // pool-only zombie types (the data flag poolOnly, SNORKEL Z_12) can only spawn on
            // water rows; every other zombie uses the unfiltered Pick as before. Both paths
            // draw the same single RandFloat and update the shared smooth counters.
            var hasDefinition = Bridge.TryGetActorDefinition(actorId, out var zombieDefinition);
            // Board::AddZombieInRow 2645-2648: a wave-spawned (theFromWave>=0) ZOMBIE_YETI on
            // an Adventure Mode board whose mLevel equals the zombie's data startingLevel reports
            // the Zombologist achievement at add time. IsAdventureMode (LawnApp.cpp 2022-2025)
            // excludes challenge clones that inherited type="adventure" from their base JSON;
            // mLevel for a challenge is 0, never the zombie's StartingLevel. Previews never reach
            // SpawnWave.
            if (hasDefinition && zombieDefinition.Yeti is not null && IsAdventureMode &&
                Definition.Index == Data.GetZombie(typeIndex).StartingLevel)
            {
                ZombologistAwarded = true;
                ZombologistAwardCount++;
                GD.Print($"LEVEL achievement name=Zombologist zombie={zombieDefinition.Id} level={Definition.Index} " +
                         $"wave={waveIndex} awards={ZombologistAwardCount}");
            }
            var poolOnly = hasDefinition && zombieDefinition.PoolOnly;
            // r116 3-6 Board::SpawnZombieWave 4955-4961: a composed ZOMBIE_BOBSLED without a
            // usable ice trail (Board::CanAddBobSled 2625-2635: mIceTimer>0 && mIceMinX<700 on
            // some row) is replaced by 4 ZOMBIE_NORMAL with the ordinary unfiltered row pick.
            if (hasDefinition && zombieDefinition.RequiresIceRow && !CanAddBobSled())
            {
                var fallbackId = zombieDefinition.SpawnFallbackActorId;
                var fallbackCount = zombieDefinition.SpawnFallbackCount > 0 ? zombieDefinition.SpawnFallbackCount : 4;
                _ = Bridge.TryGetActorDefinition(fallbackId, out var fallbackDefinition);
                for (var fallbackIndex = 0; fallbackIndex < fallbackCount; fallbackIndex++)
                {
                    // Source 4959 AddZombie(ZOMBIE_NORMAL,mCurrentWave) -> PickRowForNewZombie:
                    // an ATTRACTING rake pulls the first replace NORMAL too.
                    int fallbackRow;
                    if (fallbackDefinition != null && TryTakeRakeAttractedRow(fallbackDefinition, waveIndex, out var fallbackAttracted))
                        fallbackRow = fallbackAttracted;
                    else
                        fallbackRow = _rowPicker.Pick(_rng, waveIndex, WaveCount);
                    spawnedRows.Add(fallbackRow);
                    var fallbackOrdinal = spawned.Count;
                    var fallbackStage = stagedBridge != null && fallbackOrdinal > 0;
                    var fallbackHandle = SpawnZombieActor(new ActorSpawnRequest(fallbackId, 0f,
                        GetRowYForRow(Plan, fallbackRow), fallbackRow, true, false, string.Empty,
                        Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave,
                        Staged: fallbackStage, WaveEntranceFade: true));
                    if (fallbackHandle.Id != 0)
                    {
                        spawned.Add(fallbackHandle.Id);
                        if (fallbackStage)
                            _pendingWaveSpawns.Add(new PendingWaveSpawn(fallbackHandle.Id, waveIndex,
                                BattleTick + fallbackOrdinal * _waveSpawnStaggerTicks, fallbackOrdinal));
                    }
                }
                continue;
            }
            int row;
            // r118: Board::PickRowForNewZombie(theZombieType) always applies
            // Board::RowCanHaveZombieType (Board.cpp:2519-2572) for EVERY zombie:
            //   * PLANTROW_POOL: !ZombieTypeCanGoInPool(type) -> no; and mCurrentWave < 5 only
            //     pool-only types (SNORKEL/DOLPHIN) may spawn there - ordinary zombies walk
            //     in the pool only from wave 6 (index >= 5);
            //   * non-pool rows: pool-only types never spawn;
            //   * ZOMBIE_BOBSLED additionally needs mIceTimer[row] != 0.
            // This is the original early-wave "water rows stay quiet" rule, not a bug.
            if (hasDefinition && TryTakeRakeAttractedRow(zombieDefinition, waveIndex, out var rakeAttractedRow))
            {
                // Board::PickRowForNewZombie 2574-2583: rake ATTRACTING + RowCanHaveZombieType →
                // WAITING + PvzpUpdateSmoothArrayPick, returns the rake row WITHOUT a row draw.
                row = rakeAttractedRow;
            }
            else if (hasDefinition)
                row = _rowPicker.PickWithRowFilter(_rng, waveIndex, WaveCount,
                    r => RowCanHaveZombieType(zombieDefinition, r, waveIndex, IsSurvivalMode), false,
                    r => PortalRowWeightOverride(r) ?? InvisiGhoulRowWeightOverride(r, waveIndex));
            else
                row = _rowPicker.Pick(_rng, waveIndex, WaveCount);
            spawnedRows.Add(row);
            var ordinal = spawned.Count;
            var stage = stagedBridge != null && ordinal > 0;
            var handle = SpawnZombieActor(new ActorSpawnRequest(actorId, 0f, GetRowYForRow(Plan, row), row, true, false,
                string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave,
                Staged: stage, WaveEntranceFade: true));
            if (handle.Id != 0)
            {
                spawned.Add(handle.Id);
                if (stage)
                {
                    _pendingWaveSpawns.Add(new PendingWaveSpawn(handle.Id, waveIndex,
                        BattleTick + ordinal * _waveSpawnStaggerTicks, ordinal));
                }
            }
        }
        _waveZombieHandles[waveIndex] = spawned;
        _waveIndex++;
        // Board::SpawnZombieWave 5079-5080 increments mTotalSpawnedWaves with mCurrentWave.
        // Whack-a-Zombie never reaches this method (its own mode increments _waveIndex only).
        _totalSpawnedWaves++;
        // Continuous Seeing Stars: mCurrentWave resets to mNumWaves-1 for the recycle, then
        // increments back to mNumWaves; it never runs past the 40-wave table.
        if ((SeeingStarsActive || SlotMachineActive || BeghouledActive) && _waveIndex > WaveCount)
            _waveIndex = WaveCount;
        // Board::SpawnZombieWave 4969-4972: only the real final wave (currentWave ==
        // mNumWaves-1 at spawn time; not every flag wave, and never IsContinuousChallenge)
        // schedules the extra grave pass.
        if (waveIndex == WaveCount - 1 && !SeeingStarsActive && !SlotMachineActive && !BeghouledActive)
        {
            _riseFromGraveCounter = BungeeBlitzActive && Definition.BungeeBlitz!.FinalSkyDelayTicks > 0
                ? Definition.BungeeBlitz.FinalSkyDelayTicks : GraveRiseRules.FinalWaveDelayTicks;
            GD.Print($"LEVEL grave rise scheduled wave={waveIndex + 1}/{WaveCount} tick={BattleTick} " +
                     $"delay={_riseFromGraveCounter} candidates={Plan.GraveRisingZombies.Count}");
        }

        var waves = _waveSchedule;
        var points = waves.Points;
        var isFlag = waves.IsFlagWave(waveIndex);
        var isHuge = waves.IsHugeWave(waveIndex);
        // 旗帜/大波音效由 750-tick 警告期在 725 播放（原版）；只有未启用警告的脚本波在此补。
        if ((isHuge || isFlag) && waves.HugeWaveTriggerCountdown <= 0)
            TriggerHugeWave();
        if (Definition.Presentation?.WaveStartedSound == true)
            Audio.PlayCue("wave_started");
        // r43 / R42A2-02: no per-wave groan. Original Board::SpawnZombieWave has no zombie
        // sound; every on-board zombie owns its own Foley — PlayZombieAppearSound at
        // Initialize for Zamboni/Dolphin/Balloon, then the per-zombie mGroanCounter ambient
        // groan rolled in Zombie::UpdatePlaying (ActorSimulation.Spawn / Step).

        // 原版 SpawnZombieWave 之后记账：本波存活总血、下一波提前阈值、下一段间隔。
        _zombieHealthWaveStart = TotalZombiesHealthInWave(waveIndex);
        if (isFlag)
            _flagRaiseCounter = 100; // FLAG_RAISE_TIME (Board::SpawnZombieWave)
        int countdown;
        // source-r22: Board::SpawnZombieWave increments mCurrentWave first; the following
        // UpdateZombieSpawning branch calls IsFlagWave with that incremented index. So
        // threshold=0/countdown=4500 is the segment BEFORE an upcoming flag wave, not after
        // spawning one. Out of range (after the final wave) is not flagged and rolls normally.
        var nextIsFlag = waves.IsFlagWave(_waveIndex);
        // Board.cpp:5388: the zero-threshold / 4500 after-flag-style segment is skipped for
        // Wall-nut Bowling (1-5 / any wallnut_bowling mode) and Last Stand.
        // Original 1-5 therefore rolls 50..65% HP + 2500+Rand(600) before its final flag wave.
        // The countdown==5 huge-wave warning has no such guard and stays for 1-5.
        if (nextIsFlag && !WallnutBowlingActive && !IsLastStandMode)
        {
            _zombieHealthToNextWave = 0;
            countdown = Math.Max(1, points?.AfterFlagCountdown ?? 4500);
        }
        else
        {
            _zombieHealthToNextWave = RollHealthThreshold(_zombieHealthWaveStart);
            // Original Board.cpp:5394-5401 (LittleTrouble / Column / LastStand): after the
            // 50-65% health threshold roll, countdown is the fixed 750 with NO Rand(600) draw.
            // The threshold draw above is still consumed exactly like the source.
            var fixedInterWave = ColumnLikeInterWaveCountdownTicks;
            if (fixedInterWave <= 0) fixedInterWave = LittleTroubleInterWaveCountdownTicks;
            if (fixedInterWave > 0)
            {
                countdown = Math.Max(1, fixedInterWave);
            }
            else
            {
                var range = Math.Max(1, points?.CountdownRandomRange ?? 600);
                countdown = Math.Max(1, (points?.NormalCountdown ?? 2500) + _rng.NextBelow(range));
            }
        }
        _waveCountdown = countdown;
        _waveCountdownStart = countdown;
        if (IsSurvivalMode && _waveIndex == WaveCount)
        {
            // Board::UpdateZombieSpawning 5491-5495: after the stage's last wave is spawned,
            // survival replaces the next-wave countdown with ZOMBIE_COUNTDOWN_BEFORE_REPICK+1
            // (5500) and sets the health threshold to 0 (clear the wave -> floor 200).
            _zombieHealthToNextWave = 0;
            _waveCountdown = SurvivalWaveComposer.BeforeRepickCountdownTicks + 1;
            _waveCountdownStart = _waveCountdown;
        }
        GD.Print($"LEVEL wave battle={BattleTick} wave={_waveIndex}/{WaveCount} zombies={spawned.Count} " +
                 $"rows=[{string.Join(",", spawnedRows)}] " +
                 $"huge={isHuge || isFlag} health={_zombieHealthWaveStart} " +
                 $"threshold={_zombieHealthToNextWave} nextCountdown={_waveCountdown} " +
                 $"start={_waveCountdownStart} stagger={_waveSpawnStaggerTicks} pending={_pendingWaveSpawns.Count}");
    }

    /// <summary>
    /// r109: release staged wave followers whose BattleTick release time has arrived. They were
    /// created (and their RNG/health already accounted for the wave budget) in the trigger tick;
    /// from this tick on they are ordinary board actors: ticked, targetable, snapshot-listed,
    /// counted alive, shadowed and recorded in SpawnRequests + the Spawned event stream.
    /// </summary>
    private void PumpPendingWaveSpawns()
    {
        if (_pendingWaveSpawns.Count == 0)
            return;
        if (Bridge is not IActorStagedSpawnBridge staged)
        {
            _pendingWaveSpawns.Clear();
            return;
        }
        // Usually exactly one due item per tick. Handle overlapping waves / arbitrary configured
        // intervals by always releasing the oldest due item (ReleaseTick, wave, in-wave order).
        while (true)
        {
            var due = -1;
            for (var i = 0; i < _pendingWaveSpawns.Count; i++)
            {
                var candidate = _pendingWaveSpawns[i];
                if (candidate.ReleaseTick > BattleTick)
                    continue;
                if (due < 0 || candidate.ReleaseTick < _pendingWaveSpawns[due].ReleaseTick ||
                    (candidate.ReleaseTick == _pendingWaveSpawns[due].ReleaseTick &&
                     (candidate.WaveIndex < _pendingWaveSpawns[due].WaveIndex ||
                      (candidate.WaveIndex == _pendingWaveSpawns[due].WaveIndex &&
                       candidate.OrderInWave < _pendingWaveSpawns[due].OrderInWave))))
                    due = i;
            }
            if (due < 0)
                return;
            var item = _pendingWaveSpawns[due];
            _pendingWaveSpawns.RemoveAt(due);
            var ok = staged.ReleaseStagedActor(item.Handle);
            GD.Print($"LEVEL wave release wave={item.WaveIndex + 1}/{WaveCount} handle={item.Handle} " +
                     $"tick={BattleTick} order={item.OrderInWave} ok={ok} pending={_pendingWaveSpawns.Count}");
        }
    }

    /// <summary>
    /// 原版 Board::TotalZombiesHealthInWave 0x412E30：只统计该波仍未死亡僵尸的当前分层血量，
    /// 每只累加 (int)(body + mHelmHealth + acc + mShieldHealth * 0.2f) + mFlyingHealth。
    /// 防具是独立池：盔全算、盾只按 20% 计入波次总血（不是 body-only，也不是全盾）。
    /// 原版还排除 Bungee（本工程由 ActorDefinition.ExcludeFromWaveHealth 数据标志声明，仅 Z_21）；
    /// 同波由 _waveZombieHandles 限定，未死由 snapshot.IsAlive 限定（含Dying/Dead/Mowered/charred）。
    /// 魅惑、related zombie、flyingHealth 在本工程尚无对应状态，未计入本函数。
    /// 常量 0x6793E8=(double)0.2f，__ftol2 截断；公式见 Actors/ArmorRules.cs ArmorHealth。
    /// </summary>
    private int TotalZombiesHealthInWave(int waveIndex)
    {
        if (waveIndex < 0 || Bridge is not IActorCombatBridge combat ||
            !_waveZombieHandles.TryGetValue(waveIndex, out var handles) || handles.Count == 0)
            return 0;
        var total = 0;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.ExcludeFromWaveHealth)
                continue;
            if (handles.Contains(snapshot.Handle))
                total += ArmorHealth.WaveHealth(Math.Max(0, snapshot.Health),
                    Math.Max(0, snapshot.HelmetHealth), Math.Max(0, snapshot.ShieldHealth));
        }
        // r109: already-created staged followers of the current wave still count toward
        // Board::TotalZombiesHealthInWave from the trigger tick on, exactly like the original
        // same-tick batch (otherwise the 50-65% health threshold would trip early while some
        // zombies are still staged). Active handles return 0 from the bridge accessor.
        if (_pendingWaveSpawns.Count > 0 && Bridge is IActorStagedSpawnBridge stagedBridge)
        {
            foreach (var handle in handles)
                total += stagedBridge.StagedZombieWaveHealth(handle);
        }
        return total;
    }

    /// <summary>原版 RandRangeFloat(0.5,0.65) * 本波总血 → int；每次一次 31-bit RNG draw。</summary>
    private int RollHealthThreshold(int waveHealth)
    {
        var waves = _waveSchedule;
        var min = Math.Clamp(waves.HealthMinFraction, 0.0, 1.0);
        var max = Math.Clamp(waves.HealthMaxFraction, min, 1.0);
        // Original always draws RandRangeFloat(0.5,0.65) before multiplying, even for a
        // zero-health wave (which just yields 0). Keep the RNG stream identical in that edge.
        var draw = min + _rng.NextFloatRange(max - min);
        return waveHealth <= 0 ? 0 : (int)(draw * waveHealth);
    }

    /// <summary>
    /// Zombie::CheckForBoardEdge (普通僵尸 mPosX &lt;= -100) → Board::ZombiesWon → WalkIntoHouse。
    /// 有推车的行由 AdvanceMowerCombat 先处理（推车触发/压扁），不进家。
    /// </summary>
    private void UpdateLoseCheck()
    {
        if (IZombieActive)
            return; // v1.0.28 I,Zombie: reaching the house is DieNoLoot, not a loss cutscene
        if (Bridge is not IActorCombatBridge combat || _houseEntryActive)
            return;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            if (snapshot.MindControlled)
                continue; // Zombie::CheckForBoardEdge: backwards walkers never enter the house
            // source-r8 Zombie::CheckForBoardEdge (0x52b280):
            //   if (mX <= edge && mHasHead)        -> Board::ZombiesWon (0x413400)
            //   if (mX <= edge+70 && !mHasHead)    -> TakeDamage(1800, 9)
            // A headless zombie therefore never starts the loss cutscene; it is finished
            // 70px past the ordinary board edge (before reaching edge -100).
            // R163: per-type aEdgeX from data (Gargantuar/Redeye -150, Zombie.cpp 4553-4555).
            var boardEdgeX = snapshot.BoardEdgeX;
            if (_headDroppedHandles.Contains(snapshot.Handle))
            {
                if (snapshot.X <= boardEdgeX + ZombieHeadlessEdgeDamageRange)
                    combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
                continue;
            }
            if (snapshot.X > boardEdgeX)
                continue;
            if (MowerPhaseFor(snapshot.Row) is MowerPhase.Idle or MowerPhase.Running or MowerPhase.Intro)
                continue;
            BeginHouseEntry(snapshot);
            return;
        }
    }
}
