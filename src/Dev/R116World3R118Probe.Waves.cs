using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

public partial class R116World3R118Probe
{
    private async Task RunWavesAndAwardAsync(GameData data, ActorCatalog cat, LevelPlan plan38)
    {
        var compRng = new Mt19937(_seed);
        var composed20 = WaveBudgetComposer.Compose(plan38.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
        string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
        var expected20 = composed20.Select(w => w.Select(ActorOfType).ToList()).ToList();
        GD.Print("R118 TORCH COMPOSED " + string.Join(" | ", expected20.Select(w => string.Join(",", w))));
        Check("composed 20 waves for seed 20261213: w11 (index10) starts with DOLPHIN; w20 (index19) has 7 Z_01+FLAG+DOLPHIN then missing CONEHEAD",
            expected20.Count == 20 && expected20[10].Count >= 1 && expected20[10][0] == "Z_15" &&
            expected20[19].Count >= 10 && expected20[19].Take(7).All(x => x == "Z_01") && expected20[19][7] == "Z_04" && expected20[19][8] == "Z_15" && expected20[19][9] == "Z_02",
            "w11=[" + string.Join(",", expected20[10]) + "] w20=[" + string.Join(",", expected20[19]) + "]");

        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_38_wave_" + _tag, 28, Pool38));
        var (waveScene, wr) = await BootAsync("3-8");
        await ConfirmChooserAndBattle(waveScene, wr, Picks38);
        Check("3-8 wave scene reaches real Battle (no plants; harness paces/kills): 20 waves, 1800 firstCountdown",
            wr.Phase == LevelPhase.Battle && wr.WaveCount == 20 && wr.WaveIndex == 0 && wr.Seed == _seed, Describe(wr));
        var handleIds = new Dictionary<int, string>();
        var handleRows = new Dictionary<int, int>();
        void RecordVisible()
        {
            foreach (var s in Snap(wr))
                if (s.IsZombie && s.IsAlive) { handleIds[s.Handle] = s.ActorId; handleRows[s.Handle] = s.Row; }
        }
        void SoftKill(LevelRuntime r)
        {
            if (r.Bridge is not IActorCombatBridge c2) return;
            foreach (var s in c2.SnapshotActors().ToList())
            {
                if (!s.IsZombie || !s.IsAlive) continue;
                c2.KillActorWithLoot(s.Handle);
            }
        }
        var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0;
        var captured11 = false; var captured20 = false; var captured21 = false;
        while (wSteps < 600000 && wr.Phase == LevelPhase.Battle)
        {
            wr.Step(); wSteps++;
            RecordVisible();
            if (wr.WaveIndex != lastWave)
            {
                lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                GD.Print("R118 TORCH WAVE reached=" + lastWave + "/" + wr.WaveCount + " btick=" + wr.BattleTick + " steps=" + wSteps + " pending=" + wr.PendingWaveSpawnCount);
                if (lastWave == 11 && !captured11)
                {
                    captured11 = true;
                    var g11 = 0; while (wr.PendingWaveSpawnCount > 0 && g11++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                    await Shot("wave11_index10_forced_dolphin");
                }
                if (lastWave == 20 && !captured20)
                {
                    captured20 = true;
                    var g20 = 0; while (wr.PendingWaveSpawnCount > 0 && g20++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                    await Shot("wave20_index19_forced_dolphin_flag");
                }
            }
            SoftKill(wr);
            if (wr.WaveIndex >= 20 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
        }
        Check("20 real waves spawned in order (WaveIndex reached 1..20; wave counter 20)",
            waveSeen.Count == 20 && lastWave == 20 && wSteps < 600000, "seen=" + waveSeen.Count + " last=" + lastWave + " steps=" + wSteps + " phase=" + wr.Phase);
        var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
        List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
        var matchCount = 0; var mismatch = new List<string>();
        for (var i = 0; i < 20; i++)
        {
            var actual = TypesForWave(i); var exp = expected20[i];
            if (actual.SequenceEqual(exp)) matchCount++;
            else mismatch.Add("wave" + (i + 1) + " actual=[" + string.Join(",", actual) + "] exp=[" + string.Join(",", exp) + "]");
        }
        Check("all 20 waves actual spawn kinds equal the seed-20261213 composed lists", matchCount == 20,
            "matched=" + matchCount + "/20 " + string.Join(" | ", mismatch.Take(4)));
        var allTypes = Enumerable.Range(0, 20).SelectMany(TypesForWave).ToList();
        Check("all 20 waves: every spawned handle maps to an observed snapshot of an implemented actor kind",
            allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal)) &&
            allTypes.All(id => ActorId.TryParse(id, out var aX) && cat.TryGet(aX, out var dX) && dX.Status == ActorImplementationStatus.Implemented) &&
            Enumerable.Range(0, 20).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
            "mapped=" + handleIds.Count + " kinds=[" + string.Join(",", allTypes.Distinct().OrderBy(x => x)) + "]");
        var w10b = TypesForWave(10); var w19b = TypesForWave(19);
        Check("wave 11 (budget index 10) actual: forced DOLPHIN_RIDER_ZOMBIE present at head (intro+forced in data), spend 1",
            w10b.Count >= 1 && w10b[0] == "Z_15" && w10b.Count(x => x == "Z_15") >= 1,
            "w11=[" + string.Join(",", w10b) + "]");
        Check("wave 20 (budget index 19) actual: 7xZ_01+FLAG_ZOMBIE+DOLPHIN at the forced head, then missing CONEHEAD, spend 4",
            w19b.Count >= 10 && w19b.Take(7).All(x => x == "Z_01") && w19b[7] == "Z_04" && w19b[8] == "Z_15" && w19b[9] == "Z_02",
            "w20=[" + string.Join(",", w19b) + "]");
        var dolphinRows = new List<int>(); var dolphinWaves = new List<int>();
        for (var i = 0; i < 20; i++)
            for (var k = 0; k < handlesByWave[i].Count; k++)
            {
                if (!handleIds.TryGetValue(handlesByWave[i][k], out var id) || id != "Z_15") continue;
                dolphinRows.Add(handleRows[handlesByWave[i][k]]); dolphinWaves.Add(i + 1);
            }
        Check("all DOLPHIN_RIDER spawned by 3-8 waves are on WATER rows only (2 or 3), never land rows 0/1/4/5",
            dolphinRows.Count >= 2 && dolphinRows.All(r => r is 2 or 3), "rows=[" + string.Join(",", dolphinRows) + "] count=" + dolphinRows.Count);
        Check("DOLPHIN appears in both forced intro waves 11 & 20 (plus any weighted point picks the composer assigned)",
            dolphinWaves.Contains(11) && dolphinWaves.Contains(20), "waves=[" + string.Join(",", dolphinWaves) + "]");
        GD.Print("R118 TORCH FINALSTATE " + Describe(wr));

        // ==================== award TALL_NUT, Level 29, 3-9 pending
        Check("clearing 20 waves activates TALL_NUT award drop",
            Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "TALL_NUT",
            "active=" + Fld<bool>(wr, "_levelAwardActive") + " seed=" + Fld<string>(wr, "_levelAwardSeedId") + " phase=" + wr.Phase);
        var guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 6000 && wr.Phase == LevelPhase.Battle) wr.Step();
        Check("TALL_NUT award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "TALL_NUT",
            "landed=" + Fld<bool>(wr, "_levelAwardLanded") + " guard=" + guard);
        await Shot("award_packet_tall_nut");
        Check("CollectLevelAward starts fade", wr.CollectLevelAward());
        guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 4000) wr.Step();
        Check("Award screen reached (Phase.Won) for TALL_NUT", wr.Phase == LevelPhase.Won, "phase=" + wr.Phase + " guard=" + guard);
        for (var i = 0; i < 220; i++) wr.Step();
        await Frames(4);
        await Shot("award_tall_nut");
        var loc = Fld<LevelLocalization>(waveScene, "_loc");
        string CallStaticString(string method, params object[] args) =>
            (string)typeof(LevelScene).GetMethod(method, Flags, null, args.Select(a => a.GetType()).ToArray(), null)!.Invoke(null, args)!;
        var awardName = CallStaticString("AwardPlantNameFor", loc, "TALL_NUT");
        var awardDesc = CallStaticString("AwardDescriptionFor", loc, "TALL_NUT");
        var renderer = Fld<RuntimeSeedPacketRenderer>(waveScene, "_packetRenderer");
        var awardCost = renderer.FindCost("TALL_NUT") ?? -1;
        Check("Award TALL_NUT text complete (zh-Hans): 高坚果, tooltip, cost 125",
            awardName == "高坚果" && awardDesc == "不会被跳过的坚实壁垒" && awardCost == 125,
            "name='" + awardName + "' desc='" + awardDesc + "' cost=" + awardCost + " isChinese=" + loc.IsChinese);
        var pose38 = typeof(LevelScene).GetField("_awardPlantPose", Flags)?.GetValue(waveScene) as LevelPlantPoseView;
        await Frames(3);
        bool tallArtOk; string tallArtDetail;
        if (pose38 is not null)
        {
            tallArtOk = pose38.IsConfigured && pose38.Visible && pose38.Body?.CurrentAnimation?.Name == "anim_idle" && pose38.Body.LastDrawnPartCount >= 1;
            tallArtDetail = "livePose anim=" + pose38.Body?.CurrentAnimation?.Name + " parts=" + pose38.Body?.LastDrawnPartCount;
        }
        else
        {
            var artOk = renderer.TryGetCardArt("TALL_NUT", out var tallArt);
            tallArtOk = artOk && tallArt.HasPlant && tallArt.BodyDefinition == "Tallnut" && tallArt.BodyAnimation == "anim_idle" && tallArt.PartCount >= 1 && tallArt.HasContentBounds;
            tallArtDetail = "cachedCardArt ok=" + artOk + " body=" + tallArt.BodyDefinition + "/" + tallArt.BodyAnimation + " parts=" + tallArt.PartCount + " bounds=" + tallArt.HasContentBounds;
        }
        Check("Award TALL_NUT art is the real Tallnut anim_idle card art (P_24 award-only reanim metadata; not blank)", tallArtOk, tallArtDetail);
        await Shot("award_tall_nut_packet");
        await Frames(6);
        var persisted = Fld<bool>(waveScene, "_awardCompletionPersisted");
        var savedLevel = Fld<int>(waveScene, "_awardSavedLevel");
        var nextId = Fld<string>(waveScene, "_awardNextLevelId");
        Check("LevelScene persisted 3-8 completion: _awardCompletionPersisted, savedLevel=29, next=3-9",
            persisted && savedLevel == 29 && nextId == "3-9", "persisted=" + persisted + " savedLevel=" + savedLevel + " next='" + nextId + "'");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(_outDir, "profiles", "r118_38_wave_" + _tag + ".json")));
            var root = doc.RootElement;
            var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
            var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
            var level = prof.GetProperty("Level").GetInt32();
            Check("profile on disk: Level=29 (3-9), Unlocks += TALL_NUT (23 pool + SHOVEL + TALL_NUT = 25 distinct)",
                level == 29 && unlocks.Count == 25 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 25 &&
                unlocks.Contains("TALL_NUT") && unlocks.Contains("TORCHWOOD") && unlocks.Contains("SHOVEL"),
                "level=" + level + " unlockCount=" + unlocks.Count + " hasTall=" + unlocks.Contains("TALL_NUT"));
        }
        catch (Exception ex) { Check("profile persisted Level=29 + TALL_NUT after 3-8", false, ex.Message); }
        Check("next 3-9 is still pending legacy v2 (not routed by completion)",
            !LevelSceneRoute.IsImplemented(data.GetLevel(29).Definition, data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data) ?? "").Contains("schemaVersion 2"),
            LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data) ?? "null");
        waveScene.QueueFree(); await Frames(3);
        var (pendingScene, pendingRt) = await BootAsync("3-9");
        await Frames(4);
        Check("next 3-9 shows the pending rebuild page (notMigrated, not routed by completion)",
            Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree() && !LevelSceneRoute.IsImplemented(data.GetLevel(29).Definition, data),
            "notMigrated=" + Fld<bool>(pendingScene, "_notMigrated"));
        await Shot("next_39_pending_rebuild_page");
        pendingScene.QueueFree(); await Frames(3);
    }

    private async Task RunRegressionsAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var reg = new (string Id, int Ordinal, int Pool, string Last, int Waves)[]
        {
            ("3-1", 21, 17, "LILY_PAD", 10),
            ("3-2", 22, 18, "SQUASH", 20),
            ("3-3", 23, 19, "THREEPEATER", 20),
            ("3-4", 24, 20, "TANGLE_KELP", 30),
            ("3-5", 25, 20, "TANGLE_KELP", 20),
            ("3-6", 26, 21, "JALAPENO", 20),
            ("3-7", 27, 22, "SPIKEWEED", 30),
        };
        for (var ri = 0; ri < reg.Length; ri++)
        {
            var spec = reg[ri];
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_38_reg_" + spec.Ordinal + "_" + _tag, spec.Ordinal, data.GetLevel(spec.Ordinal).Definition.SeedBank.Chooser!.Pool));
            var (rs, rr) = await BootAsync(spec.Id);
            var g = 0; while (rr.Phase != LevelPhase.Chooser && rr.Phase != LevelPhase.Battle && g++ < 100000) rr.Step();
            Check(spec.Id + " still routes: chooser pool " + spec.Pool + " ending " + spec.Last + ", phase Chooser",
                rr.Phase == LevelPhase.Chooser && rr.ChooserPoolSeedIds.Count == spec.Pool && rr.ChooserPoolSeedIds[^1] == spec.Last,
                "phase=" + rr.Phase + " n=" + rr.ChooserPoolSeedIds.Count + " last=" + (rr.ChooserPoolSeedIds.Count > 0 ? rr.ChooserPoolSeedIds[^1] : "-"));
            string[] picks;
            if (spec.Id == "3-1" || spec.Id == "3-5")
                picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" };
            else if (spec.Id == "3-7")
                picks = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "JALAPENO", "SPIKEWEED" };
            else picks = rr.ChooserPoolSeedIds.Take(6).ToArray();
            await ConfirmChooserAndBattle(rs, rr, picks);
            Check(spec.Id + " battle reached: WaveCount " + spec.Waves + ", 6 battle cards",
                rr.Phase == LevelPhase.Battle && rr.BattleCards.Count == 6 && rr.WaveCount == spec.Waves,
                "phase=" + rr.Phase + " waves=" + rr.WaveCount + " cards=" + rr.BattleCards.Count);
            if (spec.Id == "3-1" || spec.Id == "3-5")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "LILY_PAD")].CooldownTicks = 0;
                var lily = rr.TryPlant(Slot(rr, "LILY_PAD"), 2, 2);
                rr.BattleCards[Slot(rr, "PEASHOOTER")].CooldownTicks = 0;
                var top = rr.TryPlant(Slot(rr, "PEASHOOTER"), 2, 2);
                Check(spec.Id + " pool regression: LilyPad + top Peashooter on the same water cell still allowed",
                    lily && top && Snap(rr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.01f) == 2,
                    "lily=" + lily + " top=" + top);
            }
            if (spec.Id == "3-7")
            {
                FreezeWaves(rr);
                SetFld(rr, "_battleSun", 5000);
                rr.BattleCards[Slot(rr, "SPIKEWEED")].CooldownTicks = 0;
                var spikeOk = rr.TryPlant(Slot(rr, "SPIKEWEED"), 3, 0);
                var (sh, ss) = PlantAt(rr, 3, 0);
                var (zh, zs) = SpawnAt(rs, rr, "Z_01", 270f, 0);
                var sg = 0; while (sg++ < 400 && zs!.Health == 270) rr.Step();
                Check("3-7 Spikeweed regression: still plants on land and deals its 20 damage to a Z_01 walking over it",
                    spikeOk && sh != 0 && ss!.Health == 300 && zs!.Health < 270 && zs.Health >= 230 && ss.IsAlive,
                    "spike=" + spikeOk + " spikeHp=" + ss?.Health + " zombieHp=" + zs?.Health + " guard=" + sg);
            }
            await Shot("regression_" + spec.Ordinal + "_" + spec.Id.Replace("-", "") + "_pool_battle");
            rs.QueueFree(); await Frames(3);
        }
    }
}
