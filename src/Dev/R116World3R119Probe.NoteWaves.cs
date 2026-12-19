using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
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

public partial class R116World3R119Probe
{
    private static string Digest(Image? image)
    {
        if (image == null) return "null";
        var copy = (Image)image.Duplicate();
        if (copy.IsCompressed()) copy.Decompress();
        if (copy.GetFormat() != Image.Format.Rgba8) copy.Convert(Image.Format.Rgba8);
        return Convert.ToHexString(SHA256.HashData(copy.GetData()));
    }

    private static string CallStaticString(string method, params object[] args)
    {
        var result = typeof(LevelScene).GetMethod(method, Flags)?.Invoke(null, args);
        return result as string ?? string.Empty;
    }

    private async Task RunWavesAndNoteAsync(GameData data, ActorCatalog cat)
    {
        var def39 = data.GetLevel(29).Definition;
        var plan39 = LevelInterpreter.Interpret(def39, data);
        var compRng = new Mt19937(_seed);
        var composed30 = WaveBudgetComposer.Compose(plan39.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
        string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
        var expected30 = composed30.Select(w => w.Select(ActorOfType).ToList()).ToList();
        GD.Print("R119 TALL COMPOSED " + string.Join(" | ", expected30.Select(w => string.Join(",", w))));
        Check("composed 30 waves for seed 20261213: 30 lists, w30(index29) ends with the 6 missing kinds after 8xZ_01+FLAG",
            expected30.Count == 30 && expected30[29].Count == 15 &&
            expected30[29].Take(9).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
            expected30[29].Skip(9).SequenceEqual(new[] { "Z_02", "Z_05", "Z_03", "Z_13", "Z_14", "Z_15" }),
            "count=" + expected30.Count + " w30=[" + string.Join(",", expected30[29]) + "]");

        // Full-wave run must NOT call FreezeWaves: the first wave countdown (1800) has to elapse naturally.
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r119_39_wave_" + _tag, 29, Pool39, "zh-Hans"));
        var (waveScene, wr) = await BootAsync("3-9");
        await ConfirmChooserAndBattle(waveScene, wr, Picks39);
        Check("3-9 wave scene reaches real Battle: 30 waves, first wave countdown 1800 (not frozen), seed 20261213",
            wr.Phase == LevelPhase.Battle && wr.WaveCount == 30 && wr.WaveIndex == 0 && wr.Seed == _seed && wr.WaveCountdownStart == 1800, Describe(wr) + " countdownStart=" + wr.WaveCountdownStart);
        await Shot("battle39_waves_start");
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
                // (same policy as the accepted 3-7 probe) so Zamboni ice can exist and the source
                // Bobsled ice gate (ice -> one Z_14 team handle, no ice -> 4xZ_01 substitute) is real.
                var heavy = s.ActorId == "Z_13" || s.ActorId == "Z_14";
                var killX = s.ActorId == "Z_14" ? 100f : 200f;
                if (!heavy || s.X < killX) c2.KillActorWithLoot(s.Handle);
            }
        }
        var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var iceAtWave = new bool[30];
        while (wSteps < 1200000 && wr.Phase == LevelPhase.Battle)
        {
            wr.Step(); wSteps++;
            RecordVisible();
            if (wr.WaveIndex != lastWave)
            {
                lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                if (lastWave >= 1 && lastWave <= 30) iceAtWave[lastWave - 1] = wr.CanAddBobSled();
                GD.Print("R119 TALL WAVE reached=" + lastWave + "/" + wr.WaveCount + " btick=" + wr.BattleTick + " steps=" + wSteps + " pending=" + wr.PendingWaveSpawnCount + " ice=" + wr.CanAddBobSled());
                if (lastWave == 30)
                {
                    // Drain the pending releases while killing zombies like the other waves; no FramePostDraw
                    // with a live 17-zombie crowd at Engine.TimeScale=0 (state evidence is in TypesForWave below).
                    var g30 = 0; while (wr.PendingWaveSpawnCount > 0 && g30++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(); }
                }
            }
            SoftKill();
            if (wr.WaveIndex >= 30 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
        }
        Check("30 real waves spawned in order (WaveIndex reached 1..30; wave counter 30)",
            waveSeen.Count == 30 && waveSeen.SequenceEqual(Enumerable.Range(1, 30)) && lastWave == 30 && wSteps < 1200000,
            "seen=" + waveSeen.Count + " last=" + lastWave + " steps=" + wSteps + " phase=" + wr.Phase);
        var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
        List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
        static List<string> IceGateAlt(List<string> exp)
        {
            var alt = new List<string>();
            foreach (var id in exp) { if (id == "Z_14") alt.AddRange(new[] { "Z_01", "Z_01", "Z_01", "Z_01" }); else alt.Add(id); }
            return alt;
        }
        var matchCount = 0; var gateOkAll = true; var iceBobsledWaves = new List<string>(); var mismatch = new List<string>();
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
                iceBobsledWaves.Add("w" + (i + 1) + ":ice=" + iceAtWave[i] + ":" + (exact ? "Z_14team" : fallbackMatch ? "4xZ_01" : "MISMATCH"));
            }
        }
        Check("all 30 waves actual spawn kinds equal seed-20261213 composed lists, or the source Z_14 ice-gate 4xZ_01 substitute; gate decision matches CanAddBobSled at wave start",
            matchCount == 30 && gateOkAll, "matched=" + matchCount + "/30 gateOk=" + gateOkAll + " bobsledWaves=" + string.Join(";", iceBobsledWaves) + " " + string.Join(" | ", mismatch.Take(3)));
        var allTypes = Enumerable.Range(0, 30).SelectMany(TypesForWave).ToList();
        Check("all 30 waves: every spawned handle maps to an observed snapshot of an implemented actor kind",
            allTypes.Count > 0 && allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal)) &&
            allTypes.All(id => ActorId.TryParse(id, out var aX) && cat.TryGet(aX, out var dX) && dX.Status == ActorImplementationStatus.Implemented) &&
            Enumerable.Range(0, 30).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
            "spawns=" + allTypes.Count + " kinds=[" + string.Join(",", allTypes.Distinct().OrderBy(x => x)) + "]");
        var w30 = TypesForWave(29);
        var w30Expected = iceAtWave[29] ? expected30[29] : IceGateAlt(expected30[29]);
        Check("wave 30 (budget index 29): actual = 8xZ_01+FLAG_ZOMBIE, then missing Z_02,Z_05,Z_03,Z_13,Z_14(or ice-gated 4xZ_01),Z_15; spend 0; result follows the live ice state",
            w30.SequenceEqual(w30Expected) && w30.Take(8).All(x => x == "Z_01") && w30[8] == "Z_04" && w30.Count >= 15 && w30.Count <= 18,
            "w30=[" + string.Join(",", w30) + "] iceAt30=" + iceAtWave[29] + " expected=[" + string.Join(",", w30Expected) + "]");
        var budgetTotal = plan39.Waves.Points.Budgets.Sum(b => b.SpendBudget);
        Check("budget completeness: 30 composed lists non-empty, sum(spendBudget)=158, every actual wave matches its composed budget for seed 20261213 (incl. Z_14 ice gate)",
            expected30.Count == 30 && expected30.All(w => w.Count > 0) && budgetTotal == 158 && matchCount == 30 && gateOkAll,
            "sumSpend=" + budgetTotal + " lists=" + string.Join(",", expected30.Select(w => w.Count)));
        GD.Print("R119 TALL ICESTATE iceAtWave=[" + string.Join(",", iceAtWave.Select(x => x ? "1" : "0")) + "] bobsledWaves=" + string.Join(";", iceBobsledWaves));
        GD.Print("R119 TALL FINALSTATE " + Describe(wr));
        Check("clearing 30 waves activates the note3 reward drop (kind note, seed id empty, effective drop ZombieNoteSmall.png)",
            Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == string.Empty &&
            Fld<LevelRewardDefinition?>(wr, "_levelAwardReward") is { } aw && aw.EffectiveKind == "note" && aw.NoteId == "note3" && aw.EffectiveDropTexture == "ZombieNoteSmall.png",
            "active=" + Fld<bool>(wr, "_levelAwardActive") + " seed='" + Fld<string>(wr, "_levelAwardSeedId") + "' phase=" + wr.Phase);
        await NoteAwardFlowAsync(waveScene, wr, "zh", true, true);

        // English note3 real-window render: a fresh 3-9 battle, real note drop hook, same award flow/texture.
        var (enScene, enRt) = await NewBattleAsync("r119_39_note_en", "3-9", 29, Pool39, Picks39, "en");
        Check("[en] fresh 3-9 battle (English profile) reached; StartLevelAwardForTest begins the real note3 drop",
            enRt.Phase == LevelPhase.Battle && enRt.WaveCount == 30 && enRt.StartLevelAwardForTest(400f, 250f) && Fld<bool>(enRt, "_levelAwardActive") &&
            Fld<LevelRewardDefinition?>(enRt, "_levelAwardReward")?.EffectiveKind == "note" &&
            Fld<LevelLocalization>(enScene, "_loc").IsChinese == false, Describe(enRt));
        await NoteAwardFlowAsync(enScene, enRt, "en", false, false);
    }

    private async Task NoteAwardFlowAsync(LevelScene scene, LevelRuntime rt, string suffix, bool chinese, bool verifyNextPending)
    {
        var reward = rt.Definition.Reward!;
        var g = 0; while (!Fld<bool>(rt, "_levelAwardLanded") && g++ < 9000 && rt.Phase == LevelPhase.Battle) rt.Step();
        Check("[" + suffix + "] note3 drop packet landed (ZombieNoteSmall, kind note)",
            Fld<bool>(rt, "_levelAwardLanded") && reward.NoteId == "note3" && reward.EffectiveDropTexture == "ZombieNoteSmall.png",
            "landed=" + Fld<bool>(rt, "_levelAwardLanded") + " guard=" + g + " phase=" + rt.Phase);
        await Shot("award_packet_note3_" + suffix);
        var collected = rt.CollectLevelAward();
        g = 0; while (rt.Phase != LevelPhase.Won && g++ < 6000) rt.Step();
        Check("[" + suffix + "] CollectLevelAward on note3 starts the black fade and reaches Phase.Won (AWARD screen, not a plant unlock)",
            collected && rt.Phase == LevelPhase.Won && rt.AwardScreenTicks == 0, "guard=" + g + " phase=" + rt.Phase + " ticks=" + rt.AwardScreenTicks);
        await Frames(2);
        var fadeLayer = Fld<CanvasItem>(scene, "_awardScreenFadeLayer");
        var fadeCol = (Color)typeof(LevelScene).GetMethod("LevelAwardFadeColor", Flags)!.Invoke(scene, new object[] { 1f })!;
        Check("[" + suffix + "] note3 Award starts fully black: AwardScreenTicks=0, _awardScreenFadeLayer.Visible=true, fade colour=black",
            rt.AwardScreenTicks == 0 && fadeLayer.Visible && fadeCol.R == 0f && fadeCol.G == 0f && fadeCol.B == 0f && fadeCol.A == 1f);
        await Shot("note3_fade_black_start_" + suffix);
        for (var i = 0; i < 90; i++) rt.Step();
        await Frames(2);
        Check("[" + suffix + "] note3 black fade mid (AwardScreenTicks=90 of 180): fade layer still visible/repainting",
            rt.AwardScreenTicks == 90 && fadeLayer.Visible);
        await Shot("note3_fade_mid_" + suffix);
        for (var i = 0; i < 90; i++) rt.Step();
        await Frames(2);
        Check("[" + suffix + "] note3 black fade finishes at 180 ticks (layer hidden): full paper-note Award visible",
            rt.AwardScreenTicks == 180 && !fadeLayer.Visible);
        var loc = Fld<LevelLocalization>(scene, "_loc");
        var assets = Fld<LevelAssets>(scene, "_assets");
        var title = CallStaticString("AwardTitleFor", loc, reward);
        var expectedTitle = chinese ? "你发现了张便签：" : "You found a note:";
        Check("[" + suffix + "] note3 Award title text localized: isChinese=" + chinese + ", title='" + expectedTitle + "', FOUND_NOTE",
            loc.IsChinese == chinese && title == expectedTitle && reward.EffectiveAwardTitleKey == "FOUND_NOTE", "title='" + title + "' isChinese=" + loc.IsChinese);
        var inkTex = assets.TextureLocalized("ZombieNote3.png");
        var paperTex = assets.TextureLocalized("ZombieNote.png");
        var bgTex = assets.TextureLocalized("background1.jpg");
        var expectedInkPath = chinese ? Path.Combine(assets.AssetRoot, "locale", "cn_shared", "images", "ZombieNote3.png") : Path.Combine(assets.AssetRoot, "images", "ZombieNote3.png");
        var otherInkPath = chinese ? Path.Combine(assets.AssetRoot, "images", "ZombieNote3.png") : Path.Combine(assets.AssetRoot, "locale", "cn_shared", "images", "ZombieNote3.png");
        var expectedInk = Image.LoadFromFile(expectedInkPath);
        var otherInk = Image.LoadFromFile(otherInkPath);
        var inkHash = Digest(inkTex?.GetImage());
        var expectedHash = Digest(expectedInk);
        var otherHash = Digest(otherInk);
        Check("[" + suffix + "] note3 ink texture localized: 574x361, pixel SHA equals " + (chinese ? "CN" : "EN") + " ZombieNote3.png and differs from the other locale; paper+bg loaded",
            inkTex != null && paperTex != null && bgTex != null && inkTex.GetWidth() == 574 && inkTex.GetHeight() == 361 &&
            inkHash == expectedHash && expectedHash != otherHash && otherHash != Digest(null),
            "ink=" + inkHash[..12] + " expected=" + expectedHash[..12] + " other=" + otherHash[..12] + " paper=" + paperTex?.GetWidth() + "x" + paperTex?.GetHeight());
        await Shot("note3_award_full_" + suffix);
        await Frames(4);
        var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
        var savedLevel = Fld<int>(scene, "_awardSavedLevel");
        var nextId = Fld<string>(scene, "_awardNextLevelId");
        Check("[" + suffix + "] LevelScene persisted 3-9 completion: _awardCompletionPersisted=true, savedLevel=30, next='3-10'",
            persisted && savedLevel == 30 && nextId == "3-10", "persisted=" + persisted + " savedLevel=" + savedLevel + " next='" + nextId + "'");
        try
        {
            var profilePath = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH")!;
            using var doc = JsonDocument.Parse(File.ReadAllText(profilePath));
            var root = doc.RootElement;
            var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
            var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
            var level = prof.GetProperty("Level").GetInt32();
            Check("[" + suffix + "] profile on disk: Level=30 (next 3-10); Unlocks unchanged at 25 distinct (24 pool + SHOVEL; note3 unlocks NO plant; no SEA_SHROOM)",
                level == 30 && unlocks.Count == 25 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 25 &&
                unlocks.Contains("TALL_NUT") && unlocks.Contains("TORCHWOOD") && unlocks.Contains("SHOVEL") && !unlocks.Contains("SEA_SHROOM") &&
                unlocks.Count == Pool39.Distinct(StringComparer.OrdinalIgnoreCase).Count() + 1,
                "level=" + level + " unlockCount=" + unlocks.Count + " hasSeaShroom=" + unlocks.Contains("SEA_SHROOM") + " path=" + profilePath);
        }
        catch (Exception ex) { Check("[" + suffix + "] profile persisted Level=30 + unchanged Unlocks after note3", false, ex.Message); }
        if (verifyNextPending)
        {
            SetFld(scene, "_selfTest", true);
            var activate = typeof(LevelScene).GetMethod("ActivateAwardScreenNext", Flags, null, new[] { typeof(string) }, null)!;
            var nextOk = (bool)activate.Invoke(scene, new object[] { "probe" })!;
            Check("[" + suffix + "] note3 NEXT LEVEL click: _awardNextLevelRequested, savedLevel 30, next='3-10' (does not unlock a plant)",
                nextOk && Fld<bool>(scene, "_awardNextLevelRequested") && Fld<string>(scene, "_awardNextLevelId") == "3-10" && Fld<int>(scene, "_awardSavedLevel") == 30,
                "ok=" + nextOk + " next='" + Fld<string>(scene, "_awardNextLevelId") + "'");
            SetFld(scene, "_selfTest", false);
            scene.QueueFree(); await Frames(3);
            var data = GameDataLoader.LoadEmbedded();
            Check("next 3-10 is still pending legacy schemaVersion 2 (not routed after 3-9 completion)",
                !LevelSceneRoute.IsImplemented("3-10", data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(30).Definition, data) ?? "").Contains("schemaVersion 2") &&
                data.GetLevel(30).Definition.SchemaVersion == 2);
            var (pendingScene, _) = await BootAsync("3-10");
            await Frames(4);
            Check("next 3-10 real window shows the pending rebuild page: _notMigrated=true",
                Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree());
            await Shot("next_310_pending_rebuild_page_" + suffix);
            pendingScene.QueueFree(); await Frames(3);
        }
        else
        {
            scene.QueueFree(); await Frames(3);
        }
    }
}
