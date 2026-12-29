using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>W5 M10 final Boss mode: data-driven Boss config, one Z26 spawned at battle start,
/// normal wave spawning suppressed; conveyor 6-card belt remains; BossDefeated starts the
/// silver-sunflower first-clear or credits-note replay award via existing LevelAward flow.</summary>
public sealed partial class LevelRuntime
{
    private long _bossHandle;
    private bool _bossDefeated;
    private bool _bossWasFirstClear;
    public bool IsBossLevelActive => Definition.Boss?.Enabled == true;
    public bool BossDefeatedFlag => _bossDefeated;
    public long BossHandle => _bossHandle;
    public bool BossWasFirstClear => _bossWasFirstClear;
    public LevelRewardDefinition? ActiveAwardReward => _levelAwardReward ?? Definition.Reward;
    public bool BossIsRvPhase
    {
        get
        {
            if (!IsBossLevelActive || _bossHandle == 0 || Bridge is not ActorSceneBridge bridge) return false;
            var boss = bridge.TryGetActorState((int)_bossHandle);
            return boss is not null && boss.State == BossComponent.DropRv;
        }
    }
    private void InitializeBossBattle()
    {
        if (!IsBossLevelActive) return;
        // R165 B3: the boss already entered during the intro (PlayBossEnter at BossEnterTick);
        // the InitializeBattle pass must not spawn a second Z_26.
        if (_bossHandle != 0) return;
        var id = Definition.Boss!.ZombieActorId;
        var h = SpawnZombieActor(new ActorSpawnRequest(id, 700f, GetRowYForRow(Plan, 2, 700f), 2, true, false,
            string.Empty, Array.Empty<string>(), BodyHealthOverride: Definition.Boss!.BodyHealth));
        _bossHandle = h.Id; _bossDefeated = false; _bossWasFirstClear = false;
        GD.Print($"LEVEL boss battle init actor={id} handle={_bossHandle} background={Definition.Boss.BackgroundId} night={Definition.Boss.Night} wavesSuppressed={Definition.Boss.SuppressNormalWaves}");
    }
    /// <summary>v1.0.14 1051 BossDie 10477-10504, called from BossStartDeath at the START of the
    /// lethal head-leave retract. It wipes every other live zombie (incl. another boss and its
    /// fireball) and fades music while the retract plays. The award itself waits for Defeated.</summary>
    public void OnBossDeathStarted(ActorInstance boss)
    {
        if (!IsBossLevelActive || _bossHandle == 0 || Phase != LevelPhase.Battle) return;
        if (Bridge is ActorSceneBridge sceneBridge) sceneBridge.KillOtherZombiesForBoss(_bossHandle);
        Audio.StopMusic(2.0f);
        GD.Print($"LEVEL boss death started handle={_bossHandle} wipe=all-others musicFade=2.0s");
    }
    /// <summary>IActorHost.BossDefeated callback from BossComponent when boss HP floors at1.</summary>
    public void OnBossDefeated(ActorInstance boss)
    {
        if (_bossDefeated || !IsBossLevelActive || Phase != LevelPhase.Battle) return;
        _bossDefeated = true;
        if (IsMiniGameMode)
        {
            // 1051 Zombie::TrySpawnLevelAward 7248-7272: non-adventure FINAL_BOSS takes the
            // challenge reward branch (trophy / gold sunflower / money bag), with
            // COIN_MOTION_FROM_BOSS. Reuse the MiniGame award rules; never the adventure 5-10
            // silver sunflower / credits note or first-clear diamond spray.
            _bossWasFirstClear = !_miniGamePreviouslyBeatenAtStart;
            if (Bridge is ActorSceneBridge miniSceneBridge) miniSceneBridge.KillOtherZombiesForBoss(_bossHandle);
            GD.Print($"LEVEL boss defeated mode=minigame handle={_bossHandle} previouslyBeaten={_miniGamePreviouslyBeatenAtStart}");
            BeginMiniGameLevelAward(fromBoss: true, bossX: boss.X, bossY: boss.Y);
            return;
        }
        var profile = UserProfileStore.LoadOrCreate();
        _bossWasFirstClear = !profile.AdventureFinished;
        if (Bridge is ActorSceneBridge sceneBridge) sceneBridge.KillOtherZombiesForBoss(_bossHandle);
        if (_bossWasFirstClear)
        {
            var diamonds = Math.Max(0, Definition.Boss!.FirstClearDiamonds);
            for (var i = 0; i < diamonds; i++) _ = SpawnCoinForTest(CoinKind.Diamond, 370 + i * 20, 100, CoinSpawnMotion.Coin);
        }
        // R165: Zombie.cpp TrySpawnLevelAward 7199-7202: mLevel 50 first clear drops the silver
        // sunflower award; a finished-adventure replay drops COIN_AWARD_MONEY_BAG instead while
        // its AwardScreen is still AWARD_CREDITS_ZOMBIENOTE (Boss.ReplayReward credits note).
        LevelRewardDefinition? reward;
        if (_bossWasFirstClear)
        {
            reward = Definition.Reward;
            _awardScreenRewardOverride = null;
        }
        else
        {
            reward = BuildReplayMoneyBagReward();
            _awardScreenRewardOverride = Definition.Boss!.ReplayReward;
        }
        GD.Print($"LEVEL boss defeated handle={_bossHandle} firstClear={_bossWasFirstClear} reward={(reward is null ? "none" : reward.EffectiveKind + ":" + reward.EffectiveAwardNameKey + ":" + reward.NoteId)} screen={_awardScreenRewardOverride?.EffectiveKind ?? "default"} diamonds={(_bossWasFirstClear ? Definition.Boss!.FirstClearDiamonds : 0)}");
        // 1051 Zombie::TrySpawnLevelAward 7194-7198: boss awards use COIN_MOTION_FROM_BOSS
        // (silver sunflower y=130 / replay money bag y=245, fixed x=750), not generic COIN.
        if (reward is null) BeginNoRewardFadeOut(); else BeginLevelAward(reward, boss.X, boss.Y, fromBoss: true);
    }
    internal int CountEmptyFlowerPotsForBoss()
    {
        if (Bridge is not IActorCombatBridge combat) return 0;
        // Original Board::CountEmptyPotsOrLilies(SEED_FLOWERPOT) (1051 Board.cpp 2316-2328):
        // every FlowerPot whose cell has no normal-position plant. GetPlantsOnLawn 2175-2242
        // files FlowerPot/LilyPad as mUnderPlant, Pumpkin separately, flying plants separately,
        // and skips NotOnGround plants. The previous 'any other live plant within 30px' scan
        // counted pumpkin/flying/grabbed plants as occupants; reuse the runtime's faithful
        // GetPlantsOnLawn equivalent instead. Read by Challenge::UpdateConveyorBelt 1881-1894.
        var actors = combat.SnapshotActors();
        var empty = 0;
        foreach (var pot in actors)
        {
            if (!pot.IsPlant || !pot.IsAlive || pot.ActorId != "P_34") continue;
            FindPlantsAtCell(pot.X, pot.Row, out _, out _, out var normalPlant);
            if (normalPlant is null) empty++;
        }
        return empty;
    }
}
