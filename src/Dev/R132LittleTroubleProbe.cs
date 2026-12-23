
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>r132 real-window probe for adventure 3-5 LittleTrouble. Runs the real LevelScene /
/// LevelRuntime / ActorSceneBridge / Actor / ReanimPlayer pipeline in a non-headless Godot window
/// with Engine.TimeScale=0 and explicit LevelRuntime.Step. Verifies the data mode, no chooser,
/// generic conveyor timing, countdowns, tiny zombie health/scale/shadows/armor, pool ducky and
/// snorkel waterline clips, all 20 composed waves (original adventure first play), the JALAPENO award/persistence, and a 1-5
/// Wall-nut Bowling conveyor regression.</summary>
public partial class R132LittleTroubleProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r132-probe";
    private string _tag = "r132";
    private uint _seed = 20261213u;
    private bool _regression = true;
    private int _passed, _failed;
    private string _profilePath = string.Empty;
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R132 PASS " : "R132 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R132 LOG " + s);

    private static T Fld<T>(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) return (T)f.GetValue(o)!;
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetFld(object o, string name, object? value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) { f.SetValue(o, value); return; }
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"size={image.GetWidth()}x{image.GetHeight()}");
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--regression=", StringComparison.Ordinal)) _regression = !string.Equals(arg[12..], "false", StringComparison.OrdinalIgnoreCase);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int ordinal, IReadOnlyList<string>? unlocks = null)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = (unlocks ?? data.Plants.Select(plant => plant.Id)).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 3,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootAsync(string levelId, string profileName, int ordinal, IReadOnlyList<string>? unlocks = null)
    {
        _profilePath = WriteProfile(profileName, ordinal, unlocks);
        OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Fld<LevelRuntime>(scene, "_runtime"));
    }

    private static Task<int> Noop => Task.FromResult(0);
    private static string Describe(LevelRuntime rt) =>
        $"phase={rt.Phase} tick={rt.Tick} timeline={rt.TimelineTick} btick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} cd={rt.WaveCountdown} cd0={rt.WaveCountdownStart} seed={rt.Seed} sun={rt.Sun} cards={rt.BattleCards.Count}";

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelRuntime rt, long handle)
    {
        if (rt.Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private static int KillAliveZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var handles = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList();
        var n = 0;
        foreach (var handle in handles)
            if (combat.KillActorWithLoot(handle)) n++;
        return n;
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    /// <summary>Keep ordinary wave zombies alive for RNG-neutral countdown/conveyor observation by
    /// moving their logical X back to the right whenever they walk past x=560. No kill/no RNG.</summary>
    private static void KeepWaveZombiesAway(LevelRuntime rt, HashSet<long> free)
    {
        foreach (var s in Snap(rt))
        {
            if (!s.IsZombie || !s.IsAlive || free.Contains(s.Handle)) continue;
            var st = StateOf(rt, s.Handle);
            if (st is null || st.IsPreview || st.GraveRising) continue;
            if (st.X < 560f) st.X = 700f;
        }
    }

    private static string ActorIdOf(ZombieDef zombie) =>
        string.IsNullOrWhiteSpace(zombie.ActorId) ? zombie.Id : zombie.ActorId;

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        LevelScene? scene15 = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            L($"begin tag={_tag} seed={_seed} window={DisplayServer.WindowGetSize()}");
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var def35 = data.GetLevel(25).Definition;
            var plan35 = LevelInterpreter.Interpret(def35, data);
            // r141 source correction: Board::StageHasPool (3-5 is a pool stage) appends one
            // ZOMBIE_DUCKY_TUBE preview actor after the candidate count (CutScene.cpp:566-569).
            var previewExpected = new[] { ("Z_01", 6), ("Z_02", 4), ("Z_08", 1), ("Z_11", 1), ("Z_12", 2) };

            // ------------------------------------------------------------------ 3-5 boot / data
            var unlocks35 = data.Plants.Select(p => p.Id).Where(id => id != "JALAPENO").ToList();
            (scene, var rt) = await BootAsync("3-5", "r132_35_" + _tag, 25, unlocks35);
            L($"booted 3-5 {Describe(rt)} introEnd={rt.IntroEndTick} previewCount={rt.StreetPreview?.Count}");
            Check("3-5 boots into Intro (not Chooser) with no seed chooser", rt.Phase == LevelPhase.Intro && !rt.UsesSeedChooser, Describe(rt));
            Check("3-5 is routed mini-game little_trouble + generic conveyor",
                rt.Plan.MinigameMode == "little_trouble" && rt.Plan.IsMinigame && rt.IsConveyorActive &&
                rt.Plan.CardSelection == CardSelectionMode.Conveyor && !rt.WallnutBowlingActive && !rt.WhackAZombieActive,
                $"mode={rt.Plan.MinigameMode} conv={rt.IsConveyorActive} sel={rt.Plan.CardSelection}");
            Check("3-5 data: 20 waves (first-play adventure gZombieWaves[24]=20), first 200, flags 9/19, x4, conveyor10",
                rt.Plan.Waves.WaveCount == 20 && rt.Plan.Waves.FirstCountdownTicks == 200 &&
                rt.Plan.Waves.Points!.PointMultiplier == 4.0 &&
                rt.Plan.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19 }) &&
                def35.SeedBank.Mode == "conveyor" && def35.SeedBank.Capacity == 10 && def35.SeedBank.Chooser is null &&
                def35.Conveyor!.StartCountdownTicks == 200 && def35.Conveyor.SlotCapacity == 10,
                $"waves={rt.Plan.Waves.WaveCount} first={rt.Plan.Waves.FirstCountdownTicks}");
            Check("3-5 LittleTrouble runtime config active (scale .5 / div 4 / 750 / loot4 / pitch 40..50)",
                rt.LittleTroubleActive && rt.ActiveZombieScale == 0.5f && rt.ActiveZombieHealthDivisor == 4 &&
                rt.LittleTroubleInterWaveCountdownTicks == 750 &&
                rt.Plan.LittleTrouble is { LootSkipDenominator: 4, GroanPitchMin: 40f, GroanPitchMax: 50f },
                $"active={rt.LittleTroubleActive} scale={rt.ActiveZombieScale}");
            var planRng = new Mt19937(_seed);
            var expectedSchedule = WaveBudgetComposer.ComposeSchedule(rt.Plan.Waves, data, planRng);
            var runtimePlan = Fld<IReadOnlyList<IReadOnlyList<int>>>(rt, "_waveZombiePlan");
            Check("3-5 precomposed wave table (fresh seed) has 20 composed waves equal to WaveBudgetComposer",
                runtimePlan.Count == 20 && runtimePlan.Count == expectedSchedule.Count &&
                Enumerable.Range(0, 20).All(i => runtimePlan[i].SequenceEqual(expectedSchedule[i])),
                $"counts=[{string.Join(",", runtimePlan.Select(x => x.Count))}]");
            var sp = rt.StreetPreview;
            var previewCounts = previewExpected.Select(e => $"{e.Item1}x{e.Item2}").ToArray();
            Check("3-5 street preview: capacity 15, 14 actors tiny-mix Z01x6,Z02x4,Z08x1,Z11x1,Z12x2, 160 candidates (first-play 20-wave budgets)",
                sp is not null && sp.Capacity == 15 && sp.Count == 14 && sp.TotalCandidateCount == 160 &&
                sp.Entries.Where(e => e.Count > 0).Select(e => $"{e.ActorId}x{e.Count}").SequenceEqual(previewCounts) &&
                rt.StreetSlots.Count == 14,
                $"count={sp?.Count} cap={sp?.Capacity} cand={sp?.TotalCandidateCount} mix={(sp is null ? "" : string.Join(",", sp.Entries.Where(e => e.Count > 0).Select(e => e.ActorId + "x" + e.Count)))}");
            var previewStates = Snap(rt).Where(s => s.IsZombie).Select(s => StateOf(rt, s.Handle)).Where(s => s is not null && s.IsPreview).ToList();
            Check("3-5 preview actors are tiny in the real window: 14/14 scale .5 and HP 67 (health/4)",
                previewStates.Count == 14 && previewStates.All(s => s!.ZombieScale == 0.5f && s.MaxHealth == 67 && s.Health == 67),
                $"n={previewStates.Count} scales=[{string.Join(",", previewStates.Select(s => F(s!.ZombieScale)).Distinct())}] hp=[{string.Join(",", previewStates.Select(s => s!.MaxHealth).Distinct())}]");
            var sprites = previewStates.Select(s => ActorNode(rt, s!.Handle) as ZombieActor).Where(a => a?.Sprite is not null).ToList();
            Check("3-5 preview sprites: real ReanimPlayer scale .5 and corrected pivot (normal/cone/snorkel Y=52, football Y=46)",
                sprites.Count == 14 && sprites.All(a => a!.Sprite!.Scale == new Vector2(0.5f, 0.5f) && a.Sprite.RuntimeZombieScale == 0.5f) &&
                sprites.All(a => MathF.Abs(a!.Sprite!.Position.Y - (a.State.ActorId.Value == "Z_08" ? 46f : 52f)) < 0.01f &&
                                 MathF.Abs(a.Sprite.Position.X - 30f) < 0.01f),
                $"sprites={sprites.Count} pos=[{string.Join(";", sprites.Take(4).Select(a => a!.State.ActorId.Value + ":" + F(a.Sprite!.Position.X) + "," + F(a.Sprite.Position.Y)))}]");
            Check("3-5 preview jitter: all 14 street slots within Rand(50)-25 grid bounds, no negative overflow",
                rt.StreetSlots.All(slot =>
                    slot.X >= 830 - 25 - 0.01f && slot.Y >= 70 - 25 - 0.01f),
                $"first=({rt.StreetSlots[0].X},{rt.StreetSlots[0].Y})");
            // camera keyframes hold the street preview between ticks 3500..4500 (3-5 base timeline)
            rt.SeekTo(4500);
            await Frames(2);
            await Shot("intro_street_preview");
            Check("3-5 preview hold at timeline 4500 shows the 14 tiny actors in the real window",
                rt.TimelineTick == 4500 && rt.Phase == LevelPhase.Intro && Snap(rt).Count(s => s.IsZombie) == 14,
                $"timeline={rt.TimelineTick} phase={rt.Phase} zombies={Snap(rt).Count(s => s.IsZombie)}");

            // ------------------------------------------------------------------ reach Battle (no chooser)
            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
                rt.SeekTo(rt.TimelineTick + 1);
            L($"battle reached guard={guard} {Describe(rt)} introEnd={rt.IntroEndTick}");
            Check("3-5 reaches Battle with no chooser interaction (pure timeline)", rt.Phase == LevelPhase.Battle, Describe(rt));
            Check("battle init: btick=1 full transition UpdateBattle, wave 0/20, countdown 199/200, empty belt, sun 50",
                rt.BattleTick == 1 && rt.WaveIndex == 0 && rt.WaveCount == 20 && rt.WaveCountdown == 199 &&
                rt.WaveCountdownStart == 200 && rt.BattleCards.Count == 0 && rt.Sun == 50, Describe(rt));
            Check("3-5 battle uses conveyor HUD (no sun counter / no standard seed bank) and no sky sun",
                rt.IsConveyorActive && !rt.UsesStandardSeedBankHud && !rt.UsesSunCounter && !rt.UsesSkySun && !rt.UsesSeedChooser,
                $"conveyor={rt.IsConveyorActive} stdHud={rt.UsesStandardSeedBankHud} sunCounter={rt.UsesSunCounter} sky={rt.UsesSkySun}");
            await Shot("battle_start");

            // ------------------------------------------------------------------ conveyor first 10 + inter-wave 750
            var addTicks = new List<int>();
            var addIds = new List<string>();
            var firstOffsets = new List<float>();
            var waveTransitions = new List<(int Wave, int Tick, int CdStart, int Cd)>();
            var prevCards = 0;
            var prevWave = rt.WaveIndex;
            var free = new HashSet<long>();
            while (rt.BattleTick < 5600 && rt.Phase == LevelPhase.Battle)
            {
                rt.Step();
                KeepWaveZombiesAway(rt, free);
                while (prevCards < rt.BattleCards.Count)
                {
                    addTicks.Add(rt.BattleTick);
                    addIds.Add(rt.BattleCards[prevCards].CardId);
                    firstOffsets.Add(rt.BattleCards[prevCards].OffsetX);
                    prevCards++;
                }
                if (rt.WaveIndex != prevWave)
                {
                    waveTransitions.Add((rt.WaveIndex, rt.BattleTick, rt.WaveCountdownStart, rt.WaveCountdown));
                    prevWave = rt.WaveIndex;
                }
            }
            L($"conveyor addTicks=[{string.Join(",", addTicks)}] ids=[{string.Join(",", addIds)}] offsets=[{string.Join(",", firstOffsets.Select(F))}]");
            var expectedAddTicks = new[] { 200, 600, 1000, 1400, 1800, 2200, 2625, 3050, 3550, 4050 };
            Check("3-5 conveyor: empty belt start; first card at tick 200 then 600/1000/1400/1800/2200/2625/3050/3550/4050 (pre-add count intervals)",
                addTicks.Count == 10 && addTicks.SequenceEqual(expectedAddTicks),
                $"ticks=[{string.Join(",", addTicks)}] cards={rt.BattleCards.Count}");
            Check("3-5 conveyor: 10 cards fill the belt with only the 4 original pool kinds, all free/from conveyor",
                rt.BattleCards.Count == 10 && addIds.All(id => id is "LILY_PAD" or "WALL_NUT" or "PEASHOOTER" or "CHERRY_BOMB") &&
                rt.BattleCards.All(c => c.FromConveyor && c.Cost == 0 && !c.ShowPrice) &&
                MathF.Abs(firstOffsets[0] - 515f) < 0.01f && MathF.Abs(firstOffsets[1] - 464f) < 0.01f,
                $"ids=[{string.Join(",", addIds)}] cards={rt.BattleCards.Count} off0={F(firstOffsets[0])} off1={F(firstOffsets[1])}");
            L($"conveyor counts by kind: {string.Join(",", addIds.GroupBy(x => x).Select(g => g.Key + "x" + g.Count()))}");
            L($"waveTransitions so far: {string.Join(";", waveTransitions.Select(w => $"w{w.Wave}@t{w.Tick} cdStart={w.CdStart} cd={w.Cd}"))}");
            Check("3-5 countdown: initial 200; after each first non-flag waves 1..7 starts at 750 exactly",
                waveTransitions.Count >= 7 && waveTransitions.Take(7).All(w => w.CdStart == 750) &&
                waveTransitions.Select(w => w.Wave).SequenceEqual(Enumerable.Range(1, waveTransitions.Count)),
                $"n={waveTransitions.Count} first={string.Join(",", waveTransitions.Take(7).Select(w => w.CdStart))}");
            var wave0FirstZombies = Snap(rt).Where(s => s.IsZombie && s.IsAlive).Select(s => StateOf(rt, s.Handle)).Where(s => s is not null).ToList();
            Check("3-5 wave-spawned zombies in no-kill phase are all tiny (scale .5, body max 67) — real ActorInstance",
                wave0FirstZombies.Count > 0 && wave0FirstZombies.All(s => s!.ZombieScale == 0.5f && s.MaxHealth == 67 && s.Health == 67),
                $"alive={wave0FirstZombies.Count} scales=[{string.Join(",", wave0FirstZombies.Select(s => F(s!.ZombieScale)).Distinct())}] hp=[{string.Join(",", wave0FirstZombies.Select(s => s!.MaxHealth).Distinct())}] types=[{string.Join(",", wave0FirstZombies.Select(s => s!.ActorId.Value).Distinct())}]");
            var waveDucky = Snap(rt).Any(s => s.IsZombie && s.IsAlive && s.Row is 2 or 3);
            L($"pool-wave zombies present={waveDucky}");
            await Shot("conveyor_full_early_waves");
            // Generic conveyor-card planting must work in the new mode without sun/chooser.
            // The belt order depends on the shared RNG stream (20-wave composition consumes a
            // different number of draws than the older 30-wave schedule), so pick a land-plantable
            // card by its CardId instead of assuming slot 0: prefer PEASHOOTER, then WALL_NUT.
            var cardsBefore = rt.BattleCards.Select(c => c.CardId).ToList();
            var plantableSlot = -1;
            foreach (var preferred in new[] { "PEASHOOTER", "WALL_NUT", "CHERRY_BOMB" })
            {
                plantableSlot = cardsBefore.FindIndex(c => c == preferred);
                if (plantableSlot >= 0) break;
            }
            var chosenCardId = plantableSlot >= 0 ? cardsBefore[plantableSlot] : "";
            var expectedCardsAfter = cardsBefore.Where((_, idx) => idx != plantableSlot).ToList();
            var selectOk = plantableSlot >= 0 && rt.SelectBattleCard(plantableSlot);
            var plantOk = selectOk && rt.TryPlantSelected(4, 0);
            Check("3-5 generic conveyor plant: free card (" + chosenCardId + ") plants on land (4,0), sun stays 50, card removed & remaining belt renumbered",
                plantOk && rt.Sun == 50 && rt.BattleCards.Count == 9 &&
                rt.BattleCards.Select(c => c.CardId).SequenceEqual(expectedCardsAfter) &&
                Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 0 && MathF.Abs(s.X - BoardGeometry.GridToPixelX(4)) < 0.01f),
                $"slot={plantableSlot} chosen={chosenCardId} select={selectOk} plant={plantOk} sun={rt.Sun} cards={rt.BattleCards.Count} plants={Snap(rt).Count(s => s.IsPlant && s.IsAlive)}");

            // ------------------------------------------------------------------ four type spawn / tiny geometry
            var expectedArmor = new Dictionary<string, int> { ["Z_01"] = 0, ["Z_02"] = 92, ["Z_08"] = 350, ["Z_12"] = 0 };
            var dispX = new Dictionary<string, float> { ["Z_01"] = 280f, ["Z_02"] = 300f, ["Z_08"] = 280f, ["Z_12"] = 500f };
            var dispRow = new Dictionary<string, int> { ["Z_01"] = 0, ["Z_02"] = 1, ["Z_08"] = 4, ["Z_12"] = 2 };
            var spawnedIds = new Dictionary<long, string>();
            foreach (var id in new[] { "Z_01", "Z_02", "Z_08", "Z_12" })
            {
                var (h, st) = SpawnAt(rt, id, dispX[id], dispRow[id]);
                Check($"spawn hook {id}: live tiny zombie created", h != 0 && st is not null && st.IsZombie && st.IsAlive, $"h={h}");
                if (h == 0 || st is null) continue;
                spawnedIds[h] = id;
                st.AiEnabled = false;
                st.Speed = 0f;
                free.Add(h);
                Check($"tiny {id}: scale .5, body 67, helmet {expectedArmor[id]} (raw health/4), state.IsAlive",
                    st.ZombieScale == 0.5f && st.MaxHealth == 67 && st.Health == 67 &&
                    st.HelmetHealth == expectedArmor[id] && st.HelmetMaxHealth == expectedArmor[id],
                    $"scale={st.ZombieScale} hp={st.Health}/{st.MaxHealth} helm={st.HelmetHealth}/{st.HelmetMaxHealth}");
                var za = ActorNode(rt, h) as ZombieActor;
                za?.SyncVisualFrame();
                var expectedY = id == "Z_08" ? 46f : 52f;
                Check($"tiny {id}: real sprite scale .5, runtime scale .5, pivot-corrected position (30,{expectedY})",
                    za?.Sprite is not null && za.Sprite.Scale == new Vector2(0.5f, 0.5f) && za.Sprite.RuntimeZombieScale == 0.5f &&
                    MathF.Abs(za.Sprite.Position.X - 30f) < 0.01f && MathF.Abs(za.Sprite.Position.Y - expectedY) < 0.01f,
                    $"scale={(za?.Sprite is null ? "null" : za.Sprite.Scale.ToString())} pos={(za?.Sprite is null ? "null" : za.Sprite.Position.ToString())}");
                var shadowItems = Fld<GroundShadowLayer>(rt.Bridge, "_groundShadows").Source!();
                var expectedShadowX = st.Definition.GroundShadowWorldX(st.X, false, 0.5f);
                var expectedShadowY = st.Definition.GroundShadowWorldY(st.Y, st.Altitude);
                var hit = shadowItems.Any(item => item.Kind == GroundShadowKind.Zombie && item.Row == st.Row &&
                    MathF.Abs(item.X - expectedShadowX) < 0.02f && MathF.Abs(item.Y - expectedShadowY) < 0.02f &&
                    MathF.Abs(item.ScaleX - 0.5f) < 0.001f && MathF.Abs(item.ScaleY - 0.5f) < 0.001f);
                Check($"tiny {id}: ground shadow layer item scale .5 with mScaleZombie anchor (x={F(expectedShadowX)}, y={F(expectedShadowY)})",
                    hit, $"items={shadowItems.Count} exp=({F(expectedShadowX)},{F(expectedShadowY)})");
            }
            await Frames(2);
            await Shot("tiny_four_types_frozen");

            // ------------------------------------------------------------------ pool ducky / tiny waterline / snorkel
            var (poolH, poolSt) = SpawnAt(rt, "Z_01", 520f, 2);
            free.Add(poolH);
            var (snorkH, snorkSt) = SpawnAt(rt, "Z_12", 704f, 2);
            free.Add(snorkH);
            var poolGuard = 0;
            while (poolGuard++ < 140 && poolSt is not null && !(poolSt.InPool && poolSt.PoolHeight == PoolHeight.Normal && poolSt.Altitude <= -19.9f))
            {
                rt.Step(); KeepWaveZombiesAway(rt, free);
            }
            var poolActor = ActorNode(rt, poolH) as ZombieActor;
            poolActor?.SyncVisualFrame();
            var poolClipExp = 120f + (1f - (-poolSt!.Altitude - 7f + 10f - 10f * 0.5f + (poolSt.Phase == ActorPhase.Attacking ? 7f : 0f))) / 0.5f;
            Check("tiny pool Z_01: enters pool (InPool, height Normal, altitude -20 = -40*.5), scale .5 retained",
                poolSt is not null && poolSt.InPool && poolSt.PoolHeight == PoolHeight.Normal && MathF.Abs(poolSt.Altitude + 20f) < 0.01f && poolSt.ZombieScale == 0.5f,
                $"inPool={poolSt?.InPool} h={poolSt?.PoolHeight} alt={F(poolSt?.Altitude ?? 0)} guard={poolGuard}");
            Check("tiny pool Z_01: original ducky-tube appearance still visible (PoolWaterAppearanceActive + Zombie_duckytube drawn) at sprite scale .5",
                poolActor is not null && poolActor.PoolWaterAppearanceActive && poolActor.Sprite!.Scale == new Vector2(0.5f, 0.5f) &&
                poolActor.Sprite.Body is not null && poolActor.Sprite.Body.IsTrackVisibleNow("Zombie_duckytube") && poolActor.Sprite.Body.IsTrackVisibleNow("Zombie_whitewater"),
                $"active={poolActor?.PoolWaterAppearanceActive} ducky={poolActor?.Sprite?.Body?.IsTrackVisibleNow("Zombie_duckytube")} white={poolActor?.Sprite?.Body?.IsTrackVisibleNow("Zombie_whitewater")} anim={poolActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            Check("tiny pool Z_01: waterline clip local bottom is scale-correct (expected 86 at altitude -20), sprite Y = 72",
                poolActor?.Sprite?.Body is not null && MathF.Abs((poolActor.Sprite.Body.ClipBottomLocal ?? -999f) - poolClipExp) < 0.05f &&
                MathF.Abs(poolActor.Sprite.Position.Y - 72f) < 0.05f,
                $"clip={poolActor?.Sprite?.Body?.ClipBottomLocal} exp={F(poolClipExp)} spriteY={poolActor?.Sprite?.Position.Y}");
            var snorkGuard = 0;
            while (snorkGuard++ < 320 && snorkSt is not null && !(snorkSt.SnorkelPhase == SnorkelPhase.WalkingInPool && snorkSt.InPool))
            {
                rt.Step(); KeepWaveZombiesAway(rt, free);
            }
            var snorkActor = ActorNode(rt, snorkH) as ZombieActor;
            snorkActor?.SyncVisualFrame();
            var snorkClipHeight = -snorkSt!.Altitude - 5f + 20f - 20f * 0.5f;
            var snorkClipExp = 120f + (1f - snorkClipHeight) / 0.5f;
            Check("tiny pool Snorkel Z_12: IntoPool -> WalkingInPool (in pool, altitude 10, speed .3), scale .5 retained",
                snorkSt is not null && snorkSt.InPool && snorkSt.SnorkelPhase == SnorkelPhase.WalkingInPool && snorkSt.ZombieScale == 0.5f &&
                MathF.Abs(snorkSt.Altitude - 10f) < 0.15f && MathF.Abs(snorkSt.Speed - 0.3f) < 0.001f,
                $"phase={snorkSt?.SnorkelPhase} inPool={snorkSt?.InPool} alt={F(snorkSt?.Altitude ?? 0)} speed={snorkSt?.Speed} guard={snorkGuard} tick={rt.BattleTick}");
            Check("tiny pool Snorkel Z_12: real sprite .5 with anim_swim and scale-correct waterline clip (expected 132 at altitude 10)",
                snorkActor?.Sprite?.Body is not null && snorkActor.Sprite.Scale == new Vector2(0.5f, 0.5f) &&
                snorkActor.Sprite.Body.CurrentAnimation?.Name == "anim_swim" &&
                MathF.Abs((snorkActor.Sprite.Body.ClipBottomLocal ?? -999f) - snorkClipExp) < 0.05f &&
                MathF.Abs(snorkActor.Sprite.Position.Y - (52f - snorkSt.Altitude)) < 0.1f,
                $"anim={snorkActor?.Sprite?.Body?.CurrentAnimation?.Name} clip={snorkActor?.Sprite?.Body?.ClipBottomLocal} exp={F(snorkClipExp)} spriteY={snorkActor?.Sprite?.Position.Y} stateAlt={snorkSt?.Altitude}");
            await Frames(2);
            await Shot("tiny_pool_ducky_snorkel");

            // ------------------------------------------------------------------ 20 waves clear -> JALAPENO award
            var handleIds = new Dictionary<long, string>();
            var handleRows = new Dictionary<long, int>();
            var handleScale = new Dictionary<long, float>();
            var handleHealth = new Dictionary<long, int>();
            var handleHelmet = new Dictionary<long, int>();
            var transitions = new List<(int Wave, int Tick, int CdStart)>();
            var flagWarnings = new HashSet<int>();
            var lastWave = -1;
            var steps = 0;
            guard = 0;
            while (guard++ < 200000 && rt.Phase == LevelPhase.Battle && !Fld<bool>(rt, "_levelAwardActive"))
            {
                foreach (var s in Snap(rt))
                {
                    if (s.IsZombie && s.IsAlive && !handleIds.ContainsKey(s.Handle))
                    {
                        handleIds[s.Handle] = s.ActorId;
                        handleRows[s.Handle] = s.Row;
                        var st = StateOf(rt, s.Handle);
                        if (st is not null) { handleScale[s.Handle] = st.ZombieScale; handleHealth[s.Handle] = st.MaxHealth; handleHelmet[s.Handle] = st.HelmetMaxHealth; }
                    }
                }
                if (rt.WaveIndex != lastWave)
                {
                    transitions.Add((rt.WaveIndex, rt.BattleTick, rt.WaveCountdownStart));
                    lastWave = rt.WaveIndex;
                }
                if (Fld<int>(rt, "_hugeWaveCountdown") > 0) flagWarnings.Add(rt.WaveIndex);
                KillAliveZombies(rt);
                if (rt.WaveIndex >= rt.WaveCount && rt.PendingWaveSpawnCount == 0 && Fld<bool>(rt, "_levelAwardActive")) break;
                rt.Step(); steps++;
            }
            L($"clear loop guard={guard} steps={steps} {Describe(rt)} transitions={transitions.Count}");
            var seenWaves = new SortedSet<int> { 0 };
            foreach (var wv in waveTransitions) seenWaves.Add(wv.Wave);
            foreach (var tv in transitions) seenWaves.Add(tv.Wave);
            Check("3-5 all 20 waves spawned sequentially and cleared (WaveIndex 20, award pending)",
                rt.WaveIndex == 20 && rt.WaveCount == 20 && seenWaves.IsSupersetOf(Enumerable.Range(0, 21)) &&
                Fld<bool>(rt, "_levelAwardActive") && Fld<string>(rt, "_levelAwardSeedId") == "JALAPENO",
                $"wave={rt.WaveIndex} seen={seenWaves.Count} trans={transitions.Count} award={Fld<bool>(rt, "_levelAwardActive")} seed={Fld<string>(rt, "_levelAwardSeedId")} steps={steps} phase={rt.Phase}");
            // Merge the no-kill phase (waves 1..8 recorded) with the clear loop (waves 8..20 recorded).
            var cdStartByWave = new Dictionary<int, int> { [0] = 200 };
            foreach (var wv in waveTransitions) cdStartByWave[wv.Wave] = wv.CdStart;
            foreach (var tv in transitions) cdStartByWave[tv.Wave] = tv.CdStart;
            var countdownOk = cdStartByWave.TryGetValue(0, out var cd0) && cd0 == 200 &&
                Enumerable.Range(1, 19).All(w => cdStartByWave.TryGetValue(w, out var c) && c == ((w == 9 || w == 19) ? 4500 : 750));
            Check("3-5 wave countdownStart: initial 200; wave 1..19 => 4500 only when the NEXT wave is a flag (9/19), else 750",
                countdownOk, $"cd0={cd0} got=[{string.Join(",", Enumerable.Range(0, 20).Select(i => cdStartByWave.TryGetValue(i, out var v) ? v.ToString() : "?"))}]");
            Check("3-5 flag waves 9/19 each triggered the 750-tick huge-wave warning",
                flagWarnings.SetEquals(new[] { 9, 19 }), $"warnings=[{string.Join(",", flagWarnings.OrderBy(x => x))}]");

            var handlesByWave = Fld<Dictionary<int, List<int>>>(rt, "_waveZombieHandles");
            var expectedByIds = expectedSchedule.Select(w => w.Select(ti => ActorIdOf(data.GetZombie(ti))).ToList()).ToList();
            var actualByIds = Enumerable.Range(0, 20).Select(i => handlesByWave.TryGetValue(i, out var hs) ? hs.Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList() : new List<string>()).ToList();
            var allWavesMatch = Enumerable.Range(0, 20).All(i => actualByIds[i].SequenceEqual(expectedByIds[i]));
            Check("3-5 actual spawned kinds/counts of all 20 waves equal the seed-20261213 composed first-play schedule exactly",
                allWavesMatch && actualByIds.SelectMany(x => x).All(id => !id.StartsWith("MISSING:")),
                $"actualTotal={actualByIds.Sum(w => w.Count)} expectedTotal={expectedByIds.Sum(w => w.Count)}; perWave=[{string.Join(",", actualByIds.Select(w => w.Count))}]");
            if (!allWavesMatch)
            {
                for (var i = 0; i < 20; i++)
                    if (!actualByIds[i].SequenceEqual(expectedByIds[i]))
                        L($"WAVE MISMATCH {i}: actual=[{string.Join(",", actualByIds[i])}] expected=[{string.Join(",", expectedByIds[i])}]");
            }
            var allWaveIds = actualByIds.SelectMany(x => x).ToList();
            var allowedIds = new HashSet<string> { "Z_01", "Z_02", "Z_08", "Z_12", "Z_04" };
            Check("3-5 all wave zombies are allowed kinds (+FLAG_ZOMBIE); normal/cone/football/snorkel all actually spawned",
                allWaveIds.All(allowedIds.Contains) && new[] { "Z_01", "Z_02", "Z_08", "Z_12" }.All(allWaveIds.Contains),
                $"types=[{string.Join(",", allWaveIds.Distinct().OrderBy(x => x))}] counts=[{string.Join(",", allWaveIds.GroupBy(x => x).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()))}]");
            var armorByType = new Dictionary<string, int> { ["Z_01"] = 0, ["Z_02"] = 92, ["Z_08"] = 350, ["Z_12"] = 0, ["Z_04"] = 0 };
            var scaleBad = handleIds.Where(kv => !handleScale.TryGetValue(kv.Key, out var sc) || sc != 0.5f || !handleHealth.TryGetValue(kv.Key, out var hp) || hp != 67).ToList();
            var armorBad = handleIds.Where(kv => armorByType.TryGetValue(kv.Value, out var hel) && (!handleHelmet.TryGetValue(kv.Key, out var hh) || hh != hel)).ToList();
            Check("3-5 every one of the actual wave zombies was born tiny: scale .5, body 67; cone helmet 92, football helmet 350",
                scaleBad.Count == 0 && armorBad.Count == 0,
                $"observed={handleIds.Count} scaleBad={scaleBad.Count} armorBad={armorBad.Count} helmetKinds=[{string.Join(",", handleIds.Where(kv => handleHelmet.TryGetValue(kv.Key, out var hh) && hh > 0).Select(kv => kv.Value + ":" + handleHelmet[kv.Key]).Distinct())}]");
            var w9 = actualByIds[9]; var w19 = actualByIds[19];
            Check("3-5 wave index 9/19 (1-based wave 10/20 final): forced 4xZ01+FLAG (15 total); final forced 7xZ01+FLAG + missing CONE,FOOTBALL,SNORKEL (16 total)",
                w9.Count == 15 && w9.Take(5).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
                w19.Count == 16 && w19.Take(8).SequenceEqual(Enumerable.Repeat("Z_01", 7).Append("Z_04")) &&
                w19.Skip(8).Take(3).SequenceEqual(new[] { "Z_02", "Z_08", "Z_12" }),
                $"w9={w9.Count} w19={w19.Count} w19head=[{string.Join(",", w19.Take(12))}]");
            var w19types = actualByIds[19].GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
            L($"w19 kinds={string.Join(",", w19types.Select(kv => kv.Key + "x" + kv.Value))}");
            Check("3-5 final wave other kinds present in composed result (CONEHEAD/FOOTBALL/SNORKEL all in w19)",
                w19.Contains("Z_02") && w19.Contains("Z_08") && w19.Contains("Z_12") && w19types["Z_08"] == 4 && w19types["Z_02"] == 2 && w19types["Z_12"] == 1,
                string.Join(",", w19types.Select(kv => kv.Key + "x" + kv.Value)));

            // award packet + screen + persisted unlock
            guard = 0; while (!Fld<bool>(rt, "_levelAwardLanded") && guard++ < 6000 && rt.Phase == LevelPhase.Battle) rt.Step();
            Check("JALAPENO award packet landed", Fld<bool>(rt, "_levelAwardLanded") && Fld<string>(rt, "_levelAwardSeedId") == "JALAPENO", $"landed={Fld<bool>(rt, "_levelAwardLanded")} guard={guard} {Describe(rt)}");
            await Shot("award_packet_jalapeno");
            Check("CollectLevelAward starts fade", rt.CollectLevelAward());
            guard = 0; while (rt.Phase != LevelPhase.Won && guard++ < 4000) rt.Step();
            Check("Award screen reached (Phase.Won) for JALAPENO", rt.Phase == LevelPhase.Won, $"phase={rt.Phase} tick={rt.Tick} guard={guard}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(4);
            await Shot("award_jalapeno");
            await Frames(6);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            var nextId = Fld<string>(scene, "_awardNextLevelId");
            Check("LevelScene persisted 3-5 completion: savedLevel=26, next=3-6", persisted && savedLevel == 26 && nextId == "3-6", $"persisted={persisted} savedLevel={savedLevel} next={nextId}");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlockList = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile on disk: Level=26 (3-6), Unlocks now contains JALAPENO (was absent before award)",
                    level == 26 && unlockList.Contains("JALAPENO") && unlockList.Distinct(StringComparer.OrdinalIgnoreCase).Count() == unlockList.Count && unlockList.Contains("SHOVEL"),
                    $"level={level} unlocks={unlockList.Count} jalapeno={unlockList.Contains("JALAPENO")} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted Level=26 + JALAPENO after 3-5", false, ex.Message); }

            scene.QueueFree(); await Frames(3); scene = null;

            // ------------------------------------------------------------------ 1-5 bowling conveyor regression
            if (_regression)
            {
                (scene15, var rt15) = await BootAsync("1-5", "r132_15_" + _tag, 5);
                guard = 0;
                while (rt15.Phase != LevelPhase.Battle && rt15.Phase != LevelPhase.Chooser && guard++ < 50000)
                    rt15.SeekTo(rt15.TimelineTick + 1);
                Check("1-5 Wall-nut Bowling still boots directly to Battle with no chooser, mode+conveyor active",
                    rt15.Phase == LevelPhase.Battle && rt15.WallnutBowlingActive && rt15.IsConveyorActive && !rt15.UsesSeedChooser &&
                    rt15.Plan.MinigameMode == "wallnut_bowling" && rt15.LittleTroubleActive == false && rt15.ActiveZombieScale == 1f,
                    Describe(rt15));
                Check("1-5 starts with the original initial WALL_NUT card at offset 515, free conveyor, count 1, 8 waves",
                    rt15.BattleCards.Count == 1 && rt15.BattleCards[0].SeedId == "WALL_NUT" && rt15.BattleCards[0].FromConveyor &&
                    MathF.Abs(rt15.BattleCards[0].OffsetX - 515f) < 0.01f && rt15.WallnutBowlingActive && rt15.WaveCount == 8 &&
                    rt15.BattleCards[0].Cost == 0 && !rt15.BattleCards[0].ShowPrice,
                    $"cards={rt15.BattleCards.Count} first={(rt15.BattleCards.Count > 0 ? rt15.BattleCards[0].SeedId + "@" + F(rt15.BattleCards[0].OffsetX) : "-")}");
                var firstSpawnTick15 = -1; string addedId = string.Empty; float addedOffset = 0;
                for (var i = 0; i < 470 && rt15.Phase == LevelPhase.Battle; i++)
                {
                    rt15.Step();
                    if (rt15.BattleCards.Count > 1 && firstSpawnTick15 < 0)
                    {
                        firstSpawnTick15 = rt15.BattleTick;
                        addedId = rt15.BattleCards[1].SeedId;
                        addedOffset = rt15.BattleCards[1].OffsetX;
                    }
                }
                Check("1-5 generic conveyor spawn still works: second WALL_NUT/EXPLODE_O_NUT card at tick 400, spacing/offset intact",
                    firstSpawnTick15 == 400 && (addedId == "WALL_NUT" || addedId == "EXPLODE_O_NUT") && rt15.BattleCards.Count == 2 &&
                    rt15.BattleCards[1].FromConveyor && MathF.Abs(addedOffset - 464f) < 0.01f && rt15.BattleCards[0].OffsetX < 415.01f,
                    $"tick={firstSpawnTick15} added={addedId}@{F(addedOffset)} count={rt15.BattleCards.Count} off0={F(rt15.BattleCards[0].OffsetX)}");
                var selected = rt15.SelectBattleCard(0);
                var launched = selected && rt15.TryPlantSelected(1, 2);
                Check("1-5 Wall-nut Bowling still launches a rolling nut from the conveyor card (selected+TryPlantSelected(1,2))",
                    launched && rt15.BowlingNuts.Count == 1 && rt15.BowlingNuts[0].Row == 2 && rt15.BattleCards.Count == 1,
                    $"selected={selected} launched={launched} nuts={rt15.BowlingNuts.Count} cards={rt15.BattleCards.Count}");
                var nutX0 = rt15.BowlingNuts.Count > 0 ? rt15.BowlingNuts[0].X : 0f;
                for (var i = 0; i < 40 && rt15.Phase == LevelPhase.Battle; i++) rt15.Step();
                Check("1-5 launched nut keeps rolling right toward the zombies", rt15.BowlingNuts.Count == 1 && rt15.BowlingNuts[0].X > nutX0 + 0.5f,
                    $"x0={F(nutX0)} x1={F(rt15.BowlingNuts.Count > 0 ? rt15.BowlingNuts[0].X : -1)}");
                await Shot("regression_1-5_bowling");
                scene15.QueueFree(); await Frames(3); scene15 = null;
            }
            L("done");
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            try { scene15?.QueueFree(); } catch { }
            GD.Print($"R132 SUMMARY pass={_passed} fail={_failed}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
