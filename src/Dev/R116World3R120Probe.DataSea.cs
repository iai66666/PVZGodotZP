using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

public partial class R116World3R120Probe
{
    private void CheckData(GameData data, ActorCatalog cat)
    {
        var def = data.GetLevel(30).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Check("3-10 v3: schema3, levelScene, pool6 playable[0..5], background3 -220, intro8380/5 keyframes, lawn550, readySetPlant 1830, firstCountdownReplay 1800",
            def.SchemaVersion == 3 && def.Capabilities?.LevelScene == true && def.Terrain.Kind == "pool" && def.Terrain.Rows == 6 &&
            def.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }) && def.Background?.Texture == "background3.jpg" && def.Background?.OffsetX == -220 &&
            def.Background?.OffsetY == 0 && def.Background?.CameraX == 0 &&
            def.Presentation?.Background == "background3.jpg" && def.Presentation?.BackgroundOffsetX == -220 && def.Presentation?.SeedBankSlots == 6 &&
            def.Presentation?.GameOverArt == "gameover_1_2.png" && def.Presentation?.ShowShovel == true &&
            def.Intro?.DurationTicks == 8380 && def.Intro?.Camera?.Keyframes?.Count == 5 &&
            def.ReadySetPlant?.Enabled == true && def.ReadySetPlant?.DurationTicks == 1830 && def.Lawn?.MowerEntryTicks == 550 && def.Lawn?.SodRows?.Count == 0 &&
            def.FirstCountdownReplay == 1800 && def.StartingSun == 50 && def.CoinDropEnabled,
            "schema=" + def.SchemaVersion + " bg=" + def.Background?.Texture + " intro=" + def.Intro?.DurationTicks + " lawn=" + def.Lawn?.MowerEntryTicks);
        var pool = def.SeedBank.Chooser!.Pool;
        Check("3-10 chooser: 24 cards, identical to the 3-9 pool, last TALL_NUT, no SEA_SHROOM, required 6, capacity 10, mode chooser",
            pool.SequenceEqual(Pool310) && pool.Count == 24 && pool[^1] == "TALL_NUT" && !pool.Contains("SEA_SHROOM") && def.SeedBank.Chooser.Required == 6 && def.SeedBank.Capacity == 10 &&
            def.SeedBank.Mode == "chooser" && def.SeedBank.Seeds.Count == 0 && data.GetLevel(29).Definition.SeedBank.Chooser!.Pool.SequenceEqual(pool),
            "pool=" + pool.Count + " last=" + pool[^1]);
        Check("3-10 allowedZombies = ZOMBIE, CONEHEAD, BUCKETHEAD, SNORKEL, ZOMBONI, BOBSLED_TEAM, DOLPHIN_RIDER; next 4-1; music/ui original",
            def.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" }) &&
            def.NextLevel == "4-1" && def.Music.Track == "waterygraves_pool" && def.Music.LoopOffsetSeconds == 0 && def.Ui.Label == "Level 3-10", "allowed=" + string.Join(",", def.AllowedZombies) + " next=" + def.NextLevel);
        var reward = def.Reward!;
        Check("3-10 reward original {seeds:[SEA_SHROOM], money 0, text 'You got a new plant!'}: kind seed, NEW_PLANT title, zen_garden, white fade, unlock SEA_SHROOM",
            reward.EffectiveKind == "seed" && reward.Seeds.SequenceEqual(new[] { "SEA_SHROOM" }) && reward.EffectiveSeedId == "SEA_SHROOM" && reward.Money == 0 &&
            reward.Text == "You got a new plant!" && reward.EffectiveAwardTitleKey == "NEW_PLANT" && reward.EffectiveAwardMusic == "zen_garden" &&
            reward.EffectiveFade == "white" && reward.EffectiveDropPickupEffect == "seed_packet" && reward.HasDrop &&
            reward.GetUnlockIds().SequenceEqual(new[] { "SEA_SHROOM" }) && reward.GetUnlockSeedIds().SequenceEqual(new[] { "SEA_SHROOM" }),
            "kind=" + reward.EffectiveKind + " seed=" + reward.EffectiveSeedId + " unlocks=" + string.Join(",", reward.GetUnlockIds()));
        var budgets = plan.Waves.Points!.Budgets;
        Check("3-10 waves: 30, firstCountdown 1800, flags [9,19,29] (display 10/20/30), original x3 spends sum 500, no recompute",
            plan.Waves.WaveCount == 30 && plan.Waves.FirstCountdownTicks == 1800 && plan.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19, 29 }) &&
            budgets.Count == 30 && budgets.Select(b => b.SpendBudget).SequenceEqual(new[] { 3,3,3,6,6,6,9,9,9,15,12,12,15,15,15,18,18,18,21,27,21,24,24,24,27,27,27,30,30,26 }) &&
            budgets.Sum(b => b.SpendBudget) == 500 && budgets.Select(b => b.PointsAfterMultiplier).SequenceEqual(new[] { 3,3,3,6,6,6,9,9,9,15,12,12,15,15,15,18,18,18,21,27,21,24,24,24,27,27,27,30,30,48 }),
            "waves=" + plan.Waves.WaveCount + " flags=" + string.Join(",", plan.Waves.Points.FlagWaveIndices) + " sum=" + budgets.Sum(b => b.SpendBudget));
        var z = data.Zombies.ToDictionary(x => x.Id, x => x.TypeIndex);
        var b9 = budgets[9]; var b19 = budgets[19]; var b29l = budgets[29];
        Check("3-10 w10 forced 4xZOMBIE+FLAG (5) spend15; w20 forced 7xZOMBIE+FLAG (8) spend27; both no missing/intro",
            b9.IsFlag && b9.ForcedZombieTypeIndices.SequenceEqual(new[] { z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["FLAG_ZOMBIE"] }) && b9.MissingZombieTypeIndices.Count == 0 && b9.SpendBudget == 15 &&
            b19.IsFlag && b19.ForcedZombieTypeIndices.SequenceEqual(new[] { z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["ZOMBIE"], z["FLAG_ZOMBIE"] }) && b19.MissingZombieTypeIndices.Count == 0 && b19.SpendBudget == 27 &&
            b9.IntroZombieTypeIndex == -1 && b19.IntroZombieTypeIndex == -1);
        Check("3-10 w30 forced 8xZOMBIE+FLAG (9), missing 6 kinds in order CONEHEAD/BUCKETHEAD/SNORKEL/ZOMBONI/BOBSLED_TEAM/DOLPHIN_RIDER, pointsAfterMissing 26, spend 26",
            b29l.IsFlag && b29l.ForcedZombieTypeIndices.Count == 9 && b29l.ForcedZombieTypeIndices.Count(t => t == z["ZOMBIE"]) == 8 && b29l.ForcedZombieTypeIndices[^1] == z["FLAG_ZOMBIE"] &&
            b29l.MissingZombieTypeIndices.SequenceEqual(new[] { z["CONEHEAD_ZOMBIE"], z["BUCKETHEAD_ZOMBIE"], z["SNORKEL_ZOMBIE"], z["ZOMBONI"], z["ZOMBIE_BOBSLED_TEAM"], z["DOLPHIN_RIDER_ZOMBIE"] }) &&
            b29l.PointsAfterMissing == 26 && b29l.SpendBudget == 26 && budgets.All(b => b.IntroZombieTypeIndex == -1) && budgets.All(b => b.IsFlag == (b.Index == 9 || b.Index == 19 || b.Index == 29)),
            "forced=" + b29l.ForcedZombieTypeIndices.Count + " missing=" + b29l.MissingZombieTypeIndices.Count + " spend=" + b29l.SpendBudget);
        Check("routes (R50 sync): 41 implemented (1-1..5-1); 5-2..5-9 still legacy schemaVersion 2 pending; 5-10 v3 capability=false pending",
            LevelSceneRoute.IsImplemented("3-10", data) && LevelSceneRoute.GetUnsupportedReason(def, data) == null && data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 41 &&
            Enumerable.Range(31, 11).All(i => LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)) &&
            Enumerable.Range(42, 8).All(i => data.GetLevel(i).Definition.SchemaVersion == 2 && !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data) &&
                (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(i).Definition, data) ?? "").Contains("schemaVersion 2") && LevelSceneRoute.IsPendingMigration(data.GetLevel(i).Definition, data)) &&
            data.GetLevel(50).Definition.SchemaVersion == 3 && data.GetLevel(50).Definition.Capabilities?.LevelScene == false && !LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data) &&
            (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(50).Definition, data) ?? "").Contains("capabilities.levelScene"),
            "routed=" + data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) + " 4-1reason=" + (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(31).Definition, data) ?? "null"));

        var sea = cat.Get("P_25");
        Check("P_25 SEA_SHROOM stays dataOnly: health 300/damage 20/interval 150/PUFF, only health component, no shadow, plantSleep intact, no water/shooter behaviour added",
            sea.Status == ActorImplementationStatus.DataOnly && sea.LegacyId == "SEA_SHROOM" && sea.Health == 300 && sea.Damage == 20 && sea.AttackInterval == 150 &&
            sea.Projectile == "PUFF" && sea.PlantDrawHeightOffset == 28f && sea.Components.Select(c => c.Type).SequenceEqual(new[] { "health" }) && sea.Shadow == null &&
            sea.PlantSleep is { HasSleepTrack: true }, "status=" + sea.Status + " comps=" + string.Join(",", sea.Components.Select(c => c.Type)));
        Check("P_25 award presentation metadata: reanim SeaShroom/anim_idle, hidden anim_waterline, bodyRate 10..15, blink 15fps anim_blink 4f on anim_face hide anim_eye clipRoll 0",
            sea.Reanim?.Body == "SeaShroom" && sea.Reanim?.BodyIdle == "anim_idle" && sea.Reanim?.HiddenTracks.Contains("anim_waterline") == true && sea.Reanim?.Shoot == "anim_shooting" &&
            sea.BodyRate != null && sea.BodyRate.InitialMinFps == 10f && sea.BodyRate.InitialMaxFps == 15f && sea.Blink != null &&
            sea.Blink.RateFps == 15f && sea.Blink.InitialDelayMinTicks == 400 && sea.Blink.InitialDelayJitterTicks == 400 && sea.Blink.PreRollMinTicks == 400 && sea.Blink.ClipRoll == 0 &&
            sea.Blink.AttachTrack == "anim_face" && sea.Blink.HideTrackPrefix == "anim_eye" && sea.Blink.Clips.Count == 1 && sea.Blink.Clips[0].Animation == "anim_blink" && sea.Blink.Clips[0].Frames == 4,
            "reanim=" + sea.Reanim?.Body + " blink=" + (sea.Blink == null ? "null" : string.Join(",", sea.Blink.Clips.Select(c => c.Animation + "/" + c.Frames))));
        var seaPlant = data.GetPlant("SEA_SHROOM");
        var almanac = AlmanacCatalog.LoadEmbedded().Plants.Single(p => p.Id == "SEA_SHROOM");
        Check("SEA_SHROOM plant+almanac source data: seedIndex 24, cost 0, recharge 3000, almanac reanim SeaShroom/cache anim_idle/hidden anim_waterline, aquatic+nocturnal",
            seaPlant.SeedIndex == 24 && seaPlant.Cost == 0 && seaPlant.RechargeTicks == 3000 && almanac.Cost == 0 && almanac.RechargeTicks == 3000 &&
            almanac.Reanim == "SeaShroom" && almanac.CacheAnim == "anim_idle" && almanac.CacheHiddenTracks.Contains("anim_waterline") && almanac.Aquatic && almanac.Nocturnal);
        var root = MenuAssets.ResolveRoot(null);
        var seaTex = new[] { "SeaShroom_body.png", "SeaShroom_head.png", "SeaShroom_foam.png", "SeaShroom_lips.png", "SeaShroom_mouth.png", "SeaShroom_tentacles.png", "SeaShroom_tentacles_zengarden.png", "SeaShroom_blink1.png", "SeaShroom_blink2.png" };
        Check("SeaShroom presentation assets exist in startup_slice (reanim/json/SeaShroom.json + 9 textures), no new overlay needed",
            File.Exists(Path.Combine(root, "reanim", "json", "SeaShroom.json")) && seaTex.All(n => File.Exists(Path.Combine(root, "reanim", "textures", "reanim", n))), "root=" + root);
        var issues = DataCrossValidator.Validate(data, cat, AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(data));
        Check("validate-data crossIssues=0: 3-10 routes with dataOnly SEA_SHROOM only as reward (not gated) and all 24 chooser plants / 7 allowed zombies implemented",
            issues.Count == 0 && !issues.Any(i => i.Code.StartsWith("route.", StringComparison.Ordinal)), "issues=" + issues.Count + (issues.Count > 0 ? " first=" + issues[0] : ""));
        var compRng = new Mt19937(_seed);
        var comp = WaveBudgetComposer.Compose(plan.Waves.Points!, data.Zombies.ToDictionary(x => x.TypeIndex), compRng);
        string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
        var compKinds = comp.Select(w => w.Select(ActorOfType).ToList()).ToList();
        GD.Print("R120 MIX COMPOSED " + string.Join(" | ", compKinds.Select(w => string.Join(",", w))));
        Check("seed-20261213 3-10 composition: 30 non-empty lists, 219 spawns, sizes golden; w30 = 8xZ_01+Z_04 + Z_02,Z_03,Z_12,Z_13,Z_14,Z_15 + 8 more from x3 spend",
            comp.Count == 30 && compKinds.All(w => w.Count > 0) && comp.Sum(w => w.Count) == 219 &&
            compKinds.Select(w => w.Count).SequenceEqual(new[] { 2, 2, 2, 5, 5, 3, 4, 5, 6, 11, 7, 5, 6, 5, 8, 7, 7, 6, 3, 16, 7, 10, 8, 7, 10, 8, 8, 13, 10, 23 }) &&
            compKinds[29].Count == 23 && compKinds[29].Take(9).SequenceEqual(new[] { "Z_01","Z_01","Z_01","Z_01","Z_01","Z_01","Z_01","Z_01","Z_04" }) &&
            compKinds[29].Skip(9).Take(6).SequenceEqual(new[] { "Z_02","Z_03","Z_12","Z_13","Z_14","Z_15" }) &&
            compKinds.SelectMany(w => w).Distinct().OrderBy(x => x).SequenceEqual(new[] { "Z_01","Z_02","Z_03","Z_04","Z_12","Z_13","Z_14","Z_15" }),
            "count=" + comp.Count + " total=" + comp.Sum(w => w.Count) + " kinds=[" + string.Join(",", compKinds.SelectMany(w => w).Distinct().OrderBy(x => x)) + "] w30=[" + string.Join(",", compKinds[29]) + "]");
    }
}
