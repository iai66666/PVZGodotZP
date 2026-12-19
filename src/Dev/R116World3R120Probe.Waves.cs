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
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

public partial class R116World3R120Probe
{
    private static string CallStaticString(string method, params object[] args)
    {
        var result = typeof(LevelScene).GetMethod(method, Flags)?.Invoke(null, args);
        return result as string ?? string.Empty;
    }

    private async Task RunWavesAndSeaAsync(GameData data, ActorCatalog cat)
    {
        var def = data.GetLevel(30).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var compRng = new Mt19937(_seed);
        var composed = WaveBudgetComposer.Compose(plan.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
        string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
        var expected30 = composed.Select(w => w.Select(ActorOfType).ToList()).ToList();
        GD.Print("R120 MIX COMPOSED-FINAL " + string.Join(" | ", expected30.Select(w => string.Join(",", w))));
        Check("composed 30 waves for seed 20261213 from the original x3 budgets: sizes golden, w30 head 8xZ_01+FLAG then CONEHEAD,BUCKETHEAD,SNORKEL,ZOMBONI,BOBSLED_TEAM,DOLPHIN_RIDER",
            expected30.Count == 30 && expected30.Sum(w => w.Count) == 219 &&
            expected30[29].Count == 23 && expected30[29].Take(9).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
            expected30[29].Skip(9).Take(6).SequenceEqual(new[] { "Z_02", "Z_03", "Z_12", "Z_13", "Z_14", "Z_15" }),
            "count=" + expected30.Count + " total=" + expected30.Sum(w => w.Count) + " w30=[" + string.Join(",", expected30[29]) + "]");

        // Full-wave run must NOT call FreezeWaves: the first wave countdown (1800) has to elapse naturally.
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r120_310_wave_" + _tag, 30, Pool310, "zh-Hans"));
        var (waveScene, wr) = await BootAsync("3-10");
        await ConfirmChooserAndBattle(waveScene, wr, Picks310);
        Check("3-10 wave scene reaches real Battle: 30 waves, first wave countdown start 1800 (not frozen), seed 20261213, 6 picked cards",
            wr.Phase == LevelPhase.Battle && wr.WaveCount == 30 && wr.WaveIndex == 0 && wr.Seed == _seed && wr.WaveCountdownStart == 1800 && wr.BattleCards.Count == 6,
            Describe(wr) + " countdownStart=" + wr.WaveCountdownStart);
        await Shot("battle310_waves_start");
        var handleIds = new Dictionary<int, string>();
        var handleRows = new Dictionary<int, int>();
        void RecordVisible()
        {
            foreach (var s in Snap(wr))
                if (s.IsZombie && s.IsAlive) { handleIds[(int)s.Handle] = s.ActorId; handleRows[(int)s.Handle] = s.Row; }
        }
        void SoftKill()
        {
            if (wr.Bridge is not IActorCombatBridge c2) return;
            foreach (var s in c2.SnapshotActors().ToList())
            {
                if (!s.IsZombie || !s.IsAlive) continue;
                // Z_13 ZAMBONI / Z_14 BOBSLED_TEAM are heavy: keep them until they enter the board
                // so Zamboni ice can exist and the source Bobsled ice gate (ice -> Z_14 team, no ice -> 4xZ_01) is real.
                var heavy = s.ActorId == "Z_13" || s.ActorId == "Z_14";
                var killX = s.ActorId == "Z_14" ? 100f : 200f;
                if (!heavy || s.X < killX) c2.KillActorWithLoot(s.Handle);
            }
        }
        var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var iceAtWave = new bool[30]; var flagAtWave = new int[30];
        while (wSteps < 1600000 && wr.Phase == LevelPhase.Battle)
        {
            wr.Step(); wSteps++;
            RecordVisible();
            if (wr.WaveIndex != lastWave)
            {
                lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                if (lastWave >= 1 && lastWave <= 30) { iceAtWave[lastWave - 1] = wr.CanAddBobSled(); flagAtWave[lastWave - 1] = wr.FlagRaiseCounter; }
                GD.Print("R120 MIX WAVE reached=" + lastWave + "/" + wr.WaveCount + " btick=" + wr.BattleTick + " steps=" + wSteps + " pending=" + wr.PendingWaveSpawnCount + " ice=" + wr.CanAddBobSled() + " flagRaise=" + wr.FlagRaiseCounter);
                if (lastWave == 30)
                {
                    // Drain the pending staggered releases while killing zombies like the other waves.
                    var g30 = 0; while (wr.PendingWaveSpawnCount > 0 && g30++ < 20000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(); }
                }
            }
            SoftKill();
            if (wr.WaveIndex >= 30 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
        }
        Check("30 real 3-10 waves spawned in order (WaveIndex reached 1..30; wave counter 30; phase still Battle before award collect)",
            waveSeen.Count == 30 && waveSeen.SequenceEqual(Enumerable.Range(1, 30)) && lastWave == 30 && wSteps < 1600000 && wr.Phase == LevelPhase.Battle,
            "seen=" + waveSeen.Count + " last=" + lastWave + " steps=" + wSteps + " phase=" + wr.Phase);
        var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
        List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
        static List<string> IceGateAlt(List<string> exp)
        {
            var alt = new List<string>();
            foreach (var id in exp) { if (id == "Z_14") alt.AddRange(new[] { "Z_01", "Z_01", "Z_01", "Z_01" }); else alt.Add(id); }
            return alt;
        }
        var matchCount = 0; var gateOkAll = true; var iceBobsledWaves = new List<string>(); var mismatch = new List<string>(); var fallbackBobsledWaves = 0; var teamBobsledWaves = 0;
        for (var i = 0; i < 30; i++)
        {
            var actual = TypesForWave(i); var exp = expected30[i];
            var hasBobsled = exp.Contains("Z_14");
            var exact = actual.SequenceEqual(exp);
            var alt = hasBobsled ? IceGateAlt(exp) : null;
            var fallbackMatch = alt != null && actual.SequenceEqual(alt);
            if (exact || fallbackMatch) matchCount++;
            else mismatch.Add("wave" + (i + 1) + " actual=[" + string.Join(",", actual) + "] exp=[" + string.Join(",", exp) + "]");
            if (hasBobsled)
            {
                var gateOk = iceAtWave[i] ? exact : fallbackMatch;
                if (!gateOk) gateOkAll = false;
                if (exact) teamBobsledWaves++; else if (fallbackMatch) fallbackBobsledWaves++;
                iceBobsledWaves.Add("w" + (i + 1) + ":ice=" + iceAtWave[i] + ":" + (exact ? "Z_14team" : fallbackMatch ? "4xZ_01" : "MISMATCH"));
            }
        }
        Check("30/30 waves actual spawn kinds equal the seed-20261213 composed lists, or the source Z_14 ice-gate 4xZ_01 substitute when CanAddBobSled()=false; gate decision matches live ice at every wave start",
            matchCount == 30 && gateOkAll, "matched=" + matchCount + "/30 gateOk=" + gateOkAll + " teamWaves=" + teamBobsledWaves + " fallbackWaves=" + fallbackBobsledWaves + " " + string.Join(" | ", mismatch.Take(3)));
        GD.Print("R120 MIX ICESTATE iceAtWave=[" + string.Join(",", iceAtWave.Select(x => x ? "1" : "0")) + "] bobsledWaves=" + string.Join(";", iceBobsledWaves));
        GD.Print("R120 MIX FLAGSTATE flagRaiseAtWave=[" + string.Join(",", flagAtWave) + "]");
        Check("flag waves really fire at displayed w10,w20,w30 (budget index 9,19,29): FlagRaiseCounter > 0 exactly on those waves",
            Enumerable.Range(0, 30).All(i => (flagAtWave[i] > 0) == (i == 9 || i == 19 || i == 29)) && flagAtWave[9] > 0 && flagAtWave[19] > 0 && flagAtWave[29] > 0,
            "flags=" + string.Join(",", Enumerable.Range(0, 30).Where(i => flagAtWave[i] > 0).Select(i => i + 1)) + " values=" + flagAtWave[9] + "/" + flagAtWave[19] + "/" + flagAtWave[29]);
        var allTypes = Enumerable.Range(0, 30).SelectMany(TypesForWave).ToList();
        var allowedActors = def.AllowedZombies.Select(id => cat.TryGetByLegacyId(id, out var a) ? a.Id : "?" + id).ToHashSet(); allowedActors.Add("Z_04");
        Check("all 30 waves: every handle maps to an observed snapshot of an implemented actor kind and belongs to allowedZombies (+FLAG_ZOMBIE flag)",
            allTypes.Count > 0 && allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal)) &&
            allTypes.All(id => ActorId.TryParse(id, out var aX) && cat.TryGet(aX, out var dX) && dX.Status == ActorImplementationStatus.Implemented && allowedActors.Contains(id)) &&
            Enumerable.Range(0, 30).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
            "spawns=" + allTypes.Count + " kinds=[" + string.Join(",", allTypes.Distinct().OrderBy(x => x)) + "]");
        var observedKinds = allTypes.Distinct().OrderBy(x => x).ToList();
        Check("wave-run observed kinds include Z_12 SNORKEL, Z_13 ZAMBONI, Z_14 BOBSLED_TEAM and Z_15 DOLPHIN_RIDER plus old Z_01/Z_02/Z_03/Z_04 FLAG (all four new pool zombies actually spawned in the 30 waves)",
            new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_12", "Z_13", "Z_14", "Z_15" }.All(observedKinds.Contains),
            "kinds=[" + string.Join(",", observedKinds) + "] teamWaves=" + teamBobsledWaves + " fallbackWaves=" + fallbackBobsledWaves);

        var w10 = TypesForWave(9); var w20 = TypesForWave(19); var w30 = TypesForWave(29);
        Check("w10 (index9) actual forced head = 4xZ_01 + Z_04 FLAG (5) then spend 15 picks: " + w10.Count + " spawned; exact = composed",
            w10.Count == expected30[9].Count && w10.Take(5).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) && w10.SequenceEqual(expected30[9]),
            "w10=[" + string.Join(",", w10) + "]");
        Check("w20 (index19) actual forced head = 7xZ_01 + Z_04 FLAG (8) then spend 27 picks: " + w20.Count + " spawned; exact = composed",
            w20.Count == expected30[19].Count && w20.Take(8).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) && w20.SequenceEqual(expected30[19]),
            "w20=[" + string.Join(",", w20) + "]");
        var w30Expected = iceAtWave[29] ? expected30[29] : IceGateAlt(expected30[29]);
        var w30MissingHead = iceAtWave[29]
            ? new[] { "Z_02", "Z_03", "Z_12", "Z_13", "Z_14", "Z_15" }
            : new[] { "Z_02", "Z_03", "Z_12", "Z_13", "Z_01", "Z_01", "Z_01", "Z_01", "Z_15" };
        Check("w30 (index29 final flag) actual: forced 8xZ_01+Z_04 (9), then missing 6 kinds in JSON order (CONEHEAD Z_02, BUCKETHEAD Z_03, SNORKEL Z_12, ZOMBONI Z_13, BOBSLED_TEAM Z_14 or ice-gated 4xZ_01, DOLPHIN Z_15), then the remaining spend-26 picks; actual = expected for live ice state",
            w30.SequenceEqual(w30Expected) && w30.Take(9).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
            w30.Skip(9).Take(w30MissingHead.Length).SequenceEqual(w30MissingHead) && w30.Count == w30Expected.Count,
            "w30=[" + string.Join(",", w30) + "] iceAt30=" + iceAtWave[29] + " expectedCount=" + w30Expected.Count);
        var budgetTotal = plan.Waves.Points.Budgets.Sum(b => b.SpendBudget);
        Check("budget completeness: 30 composed lists non-empty, sum(spendBudget)=500 (original x3), 219 composed spawn slots, 30/30 actual wave kinds match their composed budget for seed 20261213",
            expected30.Count == 30 && expected30.All(w => w.Count > 0) && budgetTotal == 500 && expected30.Sum(w => w.Count) == 219 && matchCount == 30 && gateOkAll,
            "sumSpend=" + budgetTotal + " composedSlots=" + expected30.Sum(w => w.Count) + " actualHandles=" + allTypes.Count + " lists=" + string.Join(",", expected30.Select(w => w.Count)));
        var snorkelRows = new List<int>(); var zamboniRows = new List<int>(); var bobsledRows = new List<int>();
        for (var i = 0; i < 30; i++)
            foreach (var h in handlesByWave[i])
            {
                if (!handleIds.TryGetValue(h, out var id)) continue;
                if (id == "Z_12") snorkelRows.Add(handleRows[h]);
                else if (id == "Z_13") zamboniRows.Add(handleRows[h]);
                else if (id == "Z_14") bobsledRows.Add(handleRows[h]);
            }
        Check("wave spawn rows obey the source rules: SNORKEL only water rows 2/3, ZAMBONI and BOBSLED_TEAM only land rows 0/1/4/5",
            snorkelRows.Count > 0 && snorkelRows.All(r => r == 2 || r == 3) && zamboniRows.Count > 0 && zamboniRows.All(r => r != 2 && r != 3) &&
            bobsledRows.Count > 0 && bobsledRows.All(r => r != 2 && r != 3),
            "snorkelRows=[" + string.Join(",", snorkelRows.Distinct().OrderBy(r => r)) + "] zamboniRows=[" + string.Join(",", zamboniRows.Distinct().OrderBy(r => r)) + "] bobsledRows=[" + string.Join(",", bobsledRows.Distinct().OrderBy(r => r)) + "]");
        GD.Print("R120 MIX FINALSTATE " + Describe(wr));
        Check("clearing 30 waves activates the SEA_SHROOM seed reward drop (kind seed, seedId SEA_SHROOM, seed packet drop, title NEW_PLANT)",
            Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "SEA_SHROOM" &&
            Fld<LevelRewardDefinition?>(wr, "_levelAwardReward") is { EffectiveKind: "seed" } aw && aw.EffectiveSeedId == "SEA_SHROOM" && aw.EffectiveAwardTitleKey == "NEW_PLANT" && aw.HasDrop,
            "active=" + Fld<bool>(wr, "_levelAwardActive") + " seed='" + Fld<string>(wr, "_levelAwardSeedId") + "' phase=" + wr.Phase);
        await SeaAwardFlowAsync(waveScene, wr, "zh", true, true);

        // English SEA_SHROOM Award real-window render: fresh 3-10 battle (English profile), real seed drop hook, same award flow.
        var (enScene, enRt) = await NewBattleAsync("r120_310_award_en", "3-10", 30, Pool310, Picks310, "en");
        Check("[en] fresh 3-10 battle (English profile) reached; StartLevelAwardForTest begins the real SEA_SHROOM seed drop",
            enRt.Phase == LevelPhase.Battle && enRt.WaveCount == 30 && enRt.StartLevelAwardForTest(400f, 250f) && Fld<bool>(enRt, "_levelAwardActive") &&
            Fld<string>(enRt, "_levelAwardSeedId") == "SEA_SHROOM" && Fld<LevelLocalization>(enScene, "_loc").IsChinese == false, Describe(enRt));
        await SeaAwardFlowAsync(enScene, enRt, "en", false, false);
    }

    private async Task SeaAwardFlowAsync(LevelScene scene, LevelRuntime rt, string suffix, bool chinese, bool verifyNextPending)
    {
        var reward = rt.Definition.Reward!;
        var g = 0; while (!Fld<bool>(rt, "_levelAwardLanded") && g++ < 9000 && rt.Phase == LevelPhase.Battle) rt.Step();
        Check("[" + suffix + "] SEA_SHROOM seed drop packet landed (seed_packet pickup, kind seed, seedId SEA_SHROOM)",
            Fld<bool>(rt, "_levelAwardLanded") && reward.EffectiveKind == "seed" && reward.EffectiveSeedId == "SEA_SHROOM" &&
            Fld<string>(rt, "_levelAwardSeedId") == "SEA_SHROOM" && reward.EffectiveDropPickupEffect == "seed_packet",
            "landed=" + Fld<bool>(rt, "_levelAwardLanded") + " guard=" + g + " phase=" + rt.Phase);
        await Shot("award_packet_sea_shroom_" + suffix);
        var collected = rt.CollectLevelAward();
        g = 0; while (rt.Phase != LevelPhase.Won && g++ < 6000) rt.Step();
        Check("[" + suffix + "] CollectLevelAward on SEA_SHROOM starts the award fade and reaches Phase.Won (seed Award screen, not a note)",
            collected && rt.Phase == LevelPhase.Won && rt.AwardScreenTicks == 0, "guard=" + g + " phase=" + rt.Phase + " ticks=" + rt.AwardScreenTicks);
        await Frames(2);
        var fadeLayer = Fld<CanvasItem>(scene, "_awardScreenFadeLayer");
        Check("[" + suffix + "] SEA_SHROOM Award starts on the white fade layer (seed reward): AwardScreenTicks=0, _awardScreenFadeLayer.Visible=true",
            rt.AwardScreenTicks == 0 && fadeLayer.Visible, "fadeVisible=" + fadeLayer.Visible);
        await Shot("sea_shroom_fade_start_" + suffix);
        for (var i = 0; i < 220; i++) rt.Step();
        await Frames(4);
        Check("[" + suffix + "] award fade finished after 220 ticks: fade layer hidden, full SEA_SHROOM Award visible",
            rt.AwardScreenTicks >= 180 && !fadeLayer.Visible && rt.Phase == LevelPhase.Won, "ticks=" + rt.AwardScreenTicks + " visible=" + fadeLayer.Visible);
        var loc = Fld<LevelLocalization>(scene, "_loc");
        var assets = Fld<LevelAssets>(scene, "_assets");
        var name = CallStaticString("AwardPlantNameFor", loc, "SEA_SHROOM");
        var desc = CallStaticString("AwardDescriptionFor", loc, "SEA_SHROOM");
        var expectedName = chinese ? "海蘑菇" : "Sea-shroom";
        var expectedDesc = chinese ? "发射短距离孢子的水生植物" : "Aquatic plant that shoots short-ranged spores";
        var renderer = Fld<RuntimeSeedPacketRenderer>(scene, "_packetRenderer");
        var awardCost = renderer.FindCost("SEA_SHROOM") ?? -1;
        Check("[" + suffix + "] Award SEA_SHROOM text from original local strings: isChinese=" + chinese + " name='" + name + "', tooltip='" + desc + "', cost=0 (free), title NEW_PLANT",
            loc.IsChinese == chinese && name == expectedName && desc == expectedDesc && awardCost == 0 && reward.EffectiveAwardTitleKey == "NEW_PLANT",
            "name='" + name + "' desc='" + desc + "' cost=" + awardCost + " isChinese=" + loc.IsChinese);
        var pose = typeof(LevelScene).GetField("_awardPlantPose", Flags)?.GetValue(scene) as LevelPlantPoseView;
        Check("[" + suffix + "] Award SEA_SHROOM body is the real live SeaShroom reanim anim_idle (25 frames) drawn, pose configured+visible, not blank/blurred",
            pose != null && pose.IsConfigured && pose.Visible && pose.Body != null && pose.Body.Definition?.Name == "SeaShroom" &&
            pose.Body.CurrentAnimation?.Name == "anim_idle" && pose.Body.CurrentAnimation?.FrameCount == 25 && pose.Body.LastDrawnPartCount >= 1,
            pose == null ? "pose=null" : "def=" + pose.Body?.Definition?.Name + " anim=" + pose.Body?.CurrentAnimation?.Name + " frames=" + pose.Body?.CurrentAnimation?.FrameCount + " parts=" + pose.Body?.LastDrawnPartCount + " visible=" + pose.Visible);
        var tex = assets.Texture("SeedPacket_Larger.png");
        Check("[" + suffix + "] Award packet frame uses SeedPacket_Larger.png (100x140) with the live SeaShroom pose branch when poseReady", tex != null && tex.GetWidth() == 100 && tex.GetHeight() == 140 && pose != null && pose.IsConfigured,
            "tex=" + (tex == null ? "null" : tex.GetWidth() + "x" + tex.GetHeight()));
        await Shot("award_sea_shroom_" + suffix);
        await Frames(6);
        var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
        var savedLevel = Fld<int>(scene, "_awardSavedLevel");
        var nextId = Fld<string>(scene, "_awardNextLevelId");
        Check("[" + suffix + "] LevelScene persisted 3-10 completion: _awardCompletionPersisted=true, savedLevel=31, nextLevelId='4-1'",
            persisted && savedLevel == 31 && nextId == "4-1", "persisted=" + persisted + " savedLevel=" + savedLevel + " next='" + nextId + "'");
        try
        {
            var profilePath = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH")!;
            using var doc = JsonDocument.Parse(File.ReadAllText(profilePath));
            var root = doc.RootElement;
            var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
            var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
            var level = prof.GetProperty("Level").GetInt32();
            Check("[" + suffix + "] profile on disk: Level=31; Unlocks += SEA_SHROOM (24 pool + SHOVEL + SEA_SHROOM = 26 distinct; TALL_NUT/TORCHWOOD/SHOVEL retained)",
                level == 31 && unlocks.Count == 26 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 26 &&
                unlocks.Contains("SEA_SHROOM") && unlocks.Contains("TALL_NUT") && unlocks.Contains("TORCHWOOD") && unlocks.Contains("SHOVEL") &&
                unlocks.Count == Pool310.Distinct(StringComparer.OrdinalIgnoreCase).Count() + 2,
                "level=" + level + " unlockCount=" + unlocks.Count + " hasSeaShroom=" + unlocks.Contains("SEA_SHROOM") + " path=" + profilePath);
        }
        catch (Exception ex) { Check("[" + suffix + "] profile persisted Level=31 + SEA_SHROOM after 3-10", false, ex.Message); }
        if (verifyNextPending)
        {
            SetFld(scene, "_selfTest", true);
            var activate = typeof(LevelScene).GetMethod("ActivateAwardScreenNext", Flags, null, new[] { typeof(string) }, null)!;
            var nextOk = (bool)activate.Invoke(scene, new object[] { "probe" })!;
            Check("[" + suffix + "] 3-10 NEXT LEVEL click: _awardNextLevelRequested, savedLevel 31, next='4-1'",
                nextOk && Fld<bool>(scene, "_awardNextLevelRequested") && Fld<string>(scene, "_awardNextLevelId") == "4-1" && Fld<int>(scene, "_awardSavedLevel") == 31,
                "ok=" + nextOk + " next='" + Fld<string>(scene, "_awardNextLevelId") + "'");
            SetFld(scene, "_selfTest", false);
            scene.QueueFree(); await Frames(3);
            var data = GameDataLoader.LoadEmbedded();
            var allLegacy = Enumerable.Range(31, 19).All(i => data.GetLevel(i).Definition.SchemaVersion == 2 && !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data) &&
                (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(i).Definition, data) ?? "").Contains("schemaVersion 2"));
            Check("after 3-10 completion: 4-1..5-9 are still legacy pending schemaVersion 2 and 5-10 still capability=false (nothing unlocked by completion; 4-1 NOT routed)",
                allLegacy && data.GetLevel(31).Id == "4-1" && !LevelSceneRoute.IsImplemented("4-1", data) && data.GetLevel(31).Definition.SchemaVersion == 2 &&
                (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(31).Definition, data) ?? "").Contains("schemaVersion 2") &&
                data.GetLevel(50).Definition.SchemaVersion == 3 && data.GetLevel(50).Definition.Capabilities?.LevelScene == false && !LevelSceneRoute.IsImplemented("5-10", data),
                "4-1reason=" + (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(31).Definition, data) ?? "null"));
            var (pendingScene, _) = await BootAsync("4-1");
            await Frames(4);
            Check("next 4-1 real window shows the pending rebuild page: _notMigrated=true (no false claim that 4-1 is playable)",
                Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree());
            await Shot("next_41_pending_rebuild_page_" + suffix);
            pendingScene.QueueFree(); await Frames(3);
        }
        else
        {
            scene.QueueFree(); await Frames(3);
        }
    }
}
