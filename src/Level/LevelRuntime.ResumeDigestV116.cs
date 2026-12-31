using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.1.6 V116-saves: FNV-1a 64-bit full gameplay-state digest for LevelRuntime. It
/// complements the human-readable snapshot summaries and is compared after deterministic
/// replay. Covers all actor snapshots, cards/projectiles/suns/coins/usable seeds, board
/// items, mower states, wave plans and every mode's gameplay counters/lists. Shared RNG
/// state, effect/out-of-money counters and Stormy Night weather timers are NOT part of this
/// strict digest because chooser waits and real-time pauses can advance them without changing
/// gameplay seed+Tick+actions; they are captured and restored separately (RngState,
/// EffectCounter/OutOfMoneyCounter/Stormy*/RainCounter snapshot fields). Actor handles and
/// serials are excluded (per-bridge allocation); everything else that can influence future
/// gameplay is mixed in a deterministic order.</summary>
public sealed partial class LevelRuntime
{
    private string _resumeDigestSections = string.Empty;
    public string ResumeDigestSections => _resumeDigestSections;

    public string ComputeResumeStateDigest()
    {
        ulong h = 14695981039346656037UL;
        var sections = new System.Text.StringBuilder();
        void Mark(string name) => sections.Append(name).Append('=').Append(h.ToString("x16")).Append(';');
        void Mix(ulong v) { unchecked { h ^= v; h *= 1099511628211UL; } }
        void I(int v) => Mix((uint)v);
        void U(uint v) => Mix(v);
        void L(long v) => Mix((ulong)v);
        void UL(ulong v) => Mix(v);
        void B(bool v) => Mix(v ? 1UL : 0UL);
        void F(float v) => Mix((uint)BitConverter.SingleToInt32Bits(v));
        void D(double v) => Mix((ulong)BitConverter.DoubleToInt64Bits(v));
        void S(string? v) { if (v == null) { I(-1); return; } I(v.Length); foreach (var c in v) I(c); }
        void V(Vector2 v) { F(v.X); F(v.Y); }
        static bool IsSimple(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(Vector2);
        static bool SkipName(string n) => n is "Handle" or "ActorHandle" or "OwnerHandle" or "Id" or "Serial" or "PortalSerial" or "DrawOrder" or "RenderOrder";
        void Obj(object? o, int depth = 0)
        {
            if (o == null) { I(-2); return; }
            var t = o.GetType();
            if (t == typeof(int)) { I((int)o); return; }
            if (t == typeof(uint)) { U((uint)o); return; }
            if (t == typeof(long)) { L((long)o); return; }
            if (t == typeof(ulong)) { UL((ulong)o); return; }
            if (t == typeof(short)) { I((short)o); return; }
            if (t == typeof(ushort)) { I((ushort)o); return; }
            if (t == typeof(byte)) { I((byte)o); return; }
            if (t == typeof(sbyte)) { I((sbyte)o); return; }
            if (t == typeof(bool)) { B((bool)o); return; }
            if (t == typeof(float)) { F((float)o); return; }
            if (t == typeof(double)) { D((double)o); return; }
            if (t == typeof(string)) { S((string)o); return; }
            if (t == typeof(char)) { I((char)o); return; }
            if (t.IsEnum) { L(Convert.ToInt64(o)); return; }
            if (t == typeof(Vector2)) { V((Vector2)o); return; }
            if (t == typeof(Vector2I)) { var vi = (Vector2I)o; I(vi.X); I(vi.Y); return; }
            if (depth >= 3) return;
            S(t.Name);
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.GetIndexParameters().Length == 0).OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                if (SkipName(p.Name)) continue;
                object? val; try { val = p.GetValue(o); } catch { continue; }
                if (val != null && IsSimple(val.GetType())) { S(p.Name); Obj(val, depth + 1); }
            }
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                if (SkipName(f.Name)) continue;
                var val = f.GetValue(o);
                if (val != null && IsSimple(val.GetType())) { S(f.Name); Obj(val, depth + 1); }
            }
        }
        void List<T>(IReadOnlyList<T>? list)
        {
            if (list == null) { I(-1); return; }
            I(list.Count);
            foreach (var item in list) Obj(item);
        }

        // 1) Generic Tick-driven battle counters/flags.
        // NOTE: shared RNG, mEffectCounter, out-of-money flash counters, and storm/rain
        // counters are NOT part of this strict digest: chooser waits / pause can advance them
        // between recorded actions. They are saved+restored separately (RngState helper and
        // LevelMidlevelSnapshot presentation/weather fields), so replay never false-rejects a
        // real player's chooser pause and future gameplay still resumes from the exact saved RNG.
        I(Tick); I(TimelineTick); I(BattleTick); I((int)Phase);
        I(_battleSun); I(_plantsPlaced); I(_waveIndex); I(_selectedCard);
        I(SunCollectedCount); I(_coinsCollected); I(_levelCoinsCollected); I(_diamondsCollected);
        I(_coinDropMoneyCount); I(_coinDropSunBurstCount); I(_coinDropRollCount); B(_droppedFirstCoin);
        I(_waveSpawnStaggerTicks); B(_battleUpdateOnTransitionTick); B(_chooserConfirmed); B(_killedYeti);
        B(_levelAwardActive); B(_levelAwardCollecting); B(_houseEntryActive);
        B(_previewRemoved); B(_previewFadeTriggered); B(_battleMusicStarted);
        B(_shovelSelected); B(UsableSeedInHand); I(_whackTutorialState);
        I(_progressMeterWidth);
        Mark("generic");
        // 2) Actual actor simulation state (all ActorSnapshot fields except per-bridge Handle)
        if (Bridge is IActorCombatBridge combat)
        {
            var actors = combat.SnapshotActors().OrderBy(a => a.Handle).ToList();
            I(actors.Count); foreach (var actor in actors) Obj(actor);
        }
        Mark("actors");
        // 3) Cards, projectiles, suns, coins, usable seeds
        List(_battleCards); List(_projectiles); List(_suns); List(_coins); List(_usableSeedPackets);
        Mark("entities");
        // 4) Board items / hazards / mowers / waves
        List(_graves); List(_craters); List(_ladders);
        I(_mowers.Count); foreach (var kv in _mowers.OrderBy(k => k.Key)) { I(kv.Key); Obj(kv.Value); }
        var wavePlan = WaveZombiePlan; I(wavePlan.Count); foreach (var wave in wavePlan) List(wave);
        I(_pendingWaveSpawns.Count); foreach (var p in _pendingWaveSpawns) Obj(p);
        I(_waveZombieHandles.Count); foreach (var kv in _waveZombieHandles.OrderBy(k => k.Key)) { I(kv.Key); I(kv.Value.Count); }
        Mark("waves");
        // 5) Every mode's gameplay counters / lists
        // Beghouled / Twist
        I(_beghouledScore); I(_beghouledState); I(_beghouledStateCounter); I(_beghouledMatchesThisMove);
        B(_beghouledBankAdded);
        for (var y = 0; y < BeghouledRows; y++) for (var x = 0; x < BeghouledCols; x++) { S(_beghouledSeeds[x, y]); B(_beghouledCraters[x, y]); }
        for (var i = 0; i < _beghouledUpgrades.Length; i++) B(_beghouledUpgrades[i]);
        // Slot Machine
        B(_slotMachineRolling); B(_slotMachineHasPulled); I(_slotMachineRollCount);
        B(_slotPullAdviceShown); B(_slotCollectSunAdviceShown); B(_slotAlmostThereShown);
        S(_slotHandleAnimation); I(_slotHandleAnimRateFps); I(_slotHandleAnimStartTick);
        List(_slotReels); Mark("beghslot");
        // Wall-nut Bowling / conveyor
        I(_nextBowlingNutId); B(_bowlingLineVisible); I(ConveyorCounter); I(ConveyorBeltCounter); S(ConveyorLastCardId); I(ConveyorBeltFrame);
        List(BowlingNuts); Mark("wnb");
        // Scary Potter
        I(_scaryPotterStage); I(_nextScaryPotId); I(_nextUsableSeedPacketId); I(_scaryPotterNextStageCounter);
        I(_scaryPotterMalletState); I(_scaryPotterMalletGridX); I(_scaryPotterMalletGridY); I(_scaryPotterMalletAge); I(_scaryPotterMalletDelayTicks);
        B(_scaryPotterBattleDaveActive); I(_scaryPotterUsableInHandId); F(_scaryPotterSeedBankY); I(_scaryPotterSpawnedZombies);
        I(_scaryPotterOpenCount); I(_scaryPotterLeafCount); I(_daveMessageIndex); I((int)_davePhase);
        List(_scaryPots); List(_scaryPotterRakes); Mark("sp");
        // I,Zombie
        I(_izombieScore); I(_izombieStage); I(_izombieNextStageCounter); I(_izombieClearedStages); I(_izombieSelectedSlot);
        F(_izombieSeedBankY); B(_izombieEndlessAwardPending); B(_izombieReplayAwardPending);
        B(_izombieAwardSpawned); I(_izombiePlantsSpawned); I(_izombieZombiesPlaced); I(_izombieBrainsEaten); List(_izombieBrains);
        // Last Stand
        I(_lastStandStage); B(_lastStandOnslaught); I(_lastStandNextStageCounter); I(_lastStandStateCounter); B(_lastStandOpeningAdviceShown); Mark("izls");
        // Survival (public summaries + private carry/summary fields)
        I(_survivalStage); I(_survivalNextStageCounter); B(_survivalFadeOutStarted); B(_survivalFinalAwardStarted);
        B(_survivalRepickPending); B(_survivalOpeningAdviceShown); I(_survivalLastRecordedFlags); I(_survivalPlayerId); B(_survivalRepickCutscene);
        I(SurvivalFlagsCompleted); I(SurvivalRecordValue);
        foreach (var v in _survivalAllowedTypes.OrderBy(v => v)) I(v);
        I(_survivalCarryCooldowns.Count); foreach (var kv in _survivalCarryCooldowns.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase)) { S(kv.Key); I(kv.Value); }
        var swp = SurvivalStageWavePlan; I(swp.Count); foreach (var wave in swp) List(wave); Mark("surv");
        // Whack-a-Zombie
        I(_whackTutorialState); I(_whackTutorialCounter); I(_whackSwingAge); I(_whackSwingCount); I(_whackKilledCount); I(_whackHelmetHitCount);
        I(_whackLootDropCount); I(_whackSpawnedTotal); I(_whackSpawnRounds); I(_whackGraveRefills); I(_whackGravesPlacedTotal);
        I(_whackLastGroupWave); I(_whackLastGroupCount); I(_whackLastGroupRolledCount); I(_whackLastGroupCountRoll); S(_whackLastHammerOutcome);
        I(_whackRising.Count); foreach (var v in _whackRising.Values.OrderBy(v => v)) I(v);
        I(_whackSpawnedByWave.Count); foreach (var v in _whackSpawnedByWave.Values.OrderBy(v => v)) I(v); Mark("whack");
        // Raining Seeds / Seeing Stars
        I(_rainingSeedsStateCounter); I(RainingSeedsDropsSpawned); B(RainingSeedsRainCueRequested); S(RainingSeedsLastDropSeedId); I(RainingSeedsLastSeedPickDraws);
        // Weather / fog / ice / portals / boss / Cob Cannon
        I(_portalCombatCounter); I(_nextPortalSerial); I(PortalCombatRelocations); I(PortalCombatLastWarningTick); I(PortalCombatLastRelocateTick); List(PortalCombatPortals);
        F(_fogOffset); I(_fogBlownCountDown); I(_fogRollInTick); I(_fogShiftTicks);
        // Storm/rain state + its RNG draws are advanced by chooser/pause real time; restored from
        // snapshot separately and intentionally excluded from this deterministic digest.
        I(_boardIceTrapCounter); B(PoolRiseCancelledByIce); I(PoolRiseCancelledTick);
        B(_bossDefeated); B(_bossWasFirstClear); B(BossIsRvPhase); I(BossHandle == 0 ? 0 : 1);
        B(CobCannonTargeting); F(_cobCannonMouseX); F(_cobCannonMouseY); I(_cobCannonCursorDelayCounter); I(_cobCannonFireSerial);
        Mark("weather"); _resumeDigestSections = sections.ToString();
        return h.ToString("x16");
    }
}
