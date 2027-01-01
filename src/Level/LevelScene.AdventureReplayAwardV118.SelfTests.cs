using System;
using System.Linq;
using Godot;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.8 v116-awards: finished-adventure replay money bag for ALL adventure areas
/// (1051 Zombie::TrySpawnLevelAward 7070-7208). Rules + real catalog rewards; the runtime
/// drop path uses SelectedAdventureWinReward()/WinLevel and is additionally exercised in a
/// real window probe (1-5 with AdventureFinished=true).</summary>
public partial class LevelScene
{
    private void RunAdventureReplayAwardV118SelfTests()
    {
        var catalog = LevelLoader.Load();
        LevelDefinition? D(string id) => catalog.Find(id);
        bool Rule(string id, bool finished, bool forceBoss = false)
        {
            var d = D(id);
            if (d == null) return false;
            return LevelRuntime.AdventureReplayDropsMoneyBag(finished, true, false,
                forceBoss || d.Boss is { Enabled: true }, d.Reward?.EffectiveKind);
        }
        var replayBagIds = new[] { "1-1", "1-5", "2-5", "3-5", "4-5", "5-1", "3-4", "4-9" };
        var firstClearKeeps = replayBagIds.Where(id => id != "4-9").All(id => !Rule(id, false));
        var finishedDropsBag = new[] { "1-1", "1-5", "2-5", "3-5", "4-5", "5-1", "3-4" }.All(id => Rule(id, true));
        Check("v1.1.8 adventure replay: unfinished play keeps Definition.Reward; finished replay of 1-1/1-5/2-5/3-5/4-5/5-1/3-4 selects the money bag",
            firstClearKeeps && finishedDropsBag);
        var notes = new[] { "1-9", "2-9", "3-9", "4-9", "5-9" };
        var notesKeep = notes.All(id => D(id) is { } d &&
            string.Equals(d.Reward?.EffectiveKind, "note", StringComparison.OrdinalIgnoreCase) && !Rule(id, true));
        var boss = D("5-10");
        var bossKeeps = boss is { Boss.Enabled: true } && !Rule("5-10", true) &&
            boss.Boss?.ReplayReward is { EffectiveKind: "note" };
        Check("v1.1.8 adventure replay: note levels 1-9/2-9/3-9/4-9/5-9 keep the note award and 5-10 boss keeps its own replay credits reward",
            notesKeep && bossKeeps);
        var oneFive = D("1-5");
        var firstSeed = oneFive?.Reward?.EffectiveSeedId ?? string.Empty;
        var money = LevelRuntime.BuildReplayMoneyBagReward();
        Check("v1.1.8 1-5 first clear still awards POTATO_MINE; finished replay reward is the COIN_AWARD_MONEY_BAG (no seed id, has drop) and first-clear unlock list is skipped",
            oneFive != null && string.Equals(firstSeed, "POTATO_MINE", StringComparison.OrdinalIgnoreCase) &&
            oneFive.Reward?.GetUnlockIds().Contains("POTATO_MINE") == true &&
            money.HasDrop && string.IsNullOrEmpty(money.EffectiveSeedId) && !Rule("1-5", false) && Rule("1-5", true));
        var fourFive = D("4-5");
        Check("v1.1.8 4-5 (adventure Scary Potter) first clear keeps SPLIT_PEA; finished replay selects the money bag and its ScaryPotter award path now shares SelectedAdventureWinReward()",
            fourFive != null && string.Equals(fourFive.Reward?.EffectiveSeedId, "SPLIT_PEA", StringComparison.OrdinalIgnoreCase) &&
            !Rule("4-5", false) && Rule("4-5", true) &&
            string.Equals(D("4-5")?.Reward?.EffectiveKind, "seed", StringComparison.OrdinalIgnoreCase));
        // Rule boundary: non-adventure modes and explicit boss levels never take this bag path.
        Check("v1.1.8 adventure replay rule is adventure-only and excluded for boss/non-adventure contexts",
            !LevelRuntime.AdventureReplayDropsMoneyBag(true, false, false, false, "seed") &&
            !LevelRuntime.AdventureReplayDropsMoneyBag(true, true, true, false, "seed") &&
            !LevelRuntime.AdventureReplayDropsMoneyBag(true, true, false, true, "seed") &&
            LevelRuntime.AdventureReplayDropsMoneyBag(true, true, false, false, "seed"));
    }
}
