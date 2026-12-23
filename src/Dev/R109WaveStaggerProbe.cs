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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r109 acceptance probe: (1) same-wave spawn stagger (staged followers released every
/// WaveSpawnStaggerTicks) with original trigger-tick RNG/health/countdown parity and
/// save-snapshot compatibility; (2) real-window 4:3 / 16:9 trace + screenshots;
/// (3) 2-9 note pickup gradual black fade timing proof (original Board::DrawFadeOut).
/// </summary>
public partial class R109WaveStaggerProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly MethodInfo WaveHealthMethod =
        typeof(LevelRuntime).GetMethod("TotalZombiesHealthInWave", F)
        ?? throw new InvalidOperationException("TotalZombiesHealthInWave not found");

    private string _mode = "timing";
    private string _out = "work/r109-wave-note/out/probe";
    private string _level = "1-2";
    private uint _seed = 20261213u;
    private int _checks, _failures;

    private sealed class Rig
    {
        public required LevelRuntime Runtime;
        public required ActorSceneBridge Bridge;
        public required LevelAudioBridge Audio;
        public required Node2D Layer;
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R109WAVE {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--mode=", StringComparison.Ordinal)) _mode = raw[7..];
            else if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _level = raw[8..];
            else if (raw.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(raw[7..]);
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (_mode is "window" or "note")
        {
            if (DisplayServer.GetName() == "headless")
            {
                GD.PrintErr("R109WAVE ABORT: real window required for mode " + _mode);
                GetTree().Quit(2);
                return;
            }
            MenuSettings.EnsureLoaded();
            WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        }
        GD.Print($"R109WAVE BEGIN mode={_mode} level={_level} seed={_seed} out={_out} " +
                 $"viewport={GetViewport().GetVisibleRect().Size} wide={MenuSettings.Widescreen16x9}");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            if (_mode == "timing") RunTiming();
            else if (_mode == "window") await RunWindowAsync();
            else if (_mode == "note") await RunNoteAsync();
            else Check("known mode", false, _mode);
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("R109WAVE EXCEPTION " + exception);
        }
        GD.Print($"R109WAVE SUMMARY mode={_mode} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- timing rig helpers

    private static int CountZombieRequests(IActorSceneBridge bridge) =>
        bridge.SpawnRequests.Count(r => !r.IsPreview && r.ActorId.StartsWith("Z_", StringComparison.Ordinal));

    private static List<ActorSpawnRequest> ZombieRequests(IActorSceneBridge bridge) =>
        bridge.SpawnRequests.Where(r => !r.IsPreview && r.ActorId.StartsWith("Z_", StringComparison.Ordinal)).ToList();

    private Rig CreateRig(GameData data, LevelAssets assets, LevelDefinition definition, LevelPlan plan,
        uint seed, string name, SeedChooserProfile? profile)
    {
        var layer = new Node2D { Name = "R109Rig_" + name };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "R109", deferStartupAudio: true,
            chooserProfile: profile, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer };
    }

    private static void DisposeRig(Rig rig)
    {
        rig.Audio.ReleaseFoleyBank();
        rig.Layer.QueueFree();
    }

    private static bool ToBattle(Rig rig)
    {
        var runtime = rig.Runtime;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 300000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var need = Math.Max(1, runtime.ChooserRequiredCount);
                runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(need).ToArray());
                continue;
            }
            runtime.Step();
        }
        return runtime.Phase == LevelPhase.Battle;
    }

    private static int CurrentWaveHealth(LevelRuntime runtime, int waveIndex) =>
        (int)WaveHealthMethod.Invoke(runtime, new object[] { waveIndex })!;

    private sealed class WaveProbeState
    {
        public int Health, Threshold, Countdown, CountdownStart, Pending, NewRequestsThisTick, Live;
        public ulong RngHash;
    }

    private static WaveProbeState ReadState(Rig rig, int waveIndex, int newRequestsThisTick)
    {
        var rt = rig.Runtime;
        return new WaveProbeState
        {
            Health = rt.ZombieHealthWaveStart,
            Threshold = rt.ZombieHealthToNextWave,
            Countdown = rt.WaveCountdown,
            CountdownStart = rt.WaveCountdownStart,
            Pending = rt.PendingWaveSpawnCount,
            NewRequestsThisTick = newRequestsThisTick,
            Live = ((IActorCombatBridge)rig.Bridge).SnapshotActors().Count(s => s.IsZombie && s.IsAlive),
            RngHash = rt.Rng.StateHash(),
        };
    }

    private static LevelDefinition SyntheticWaveDefinition(string id, IReadOnlyList<string> zombies, int interval)
    {
        return new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1, Id = id, Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 25,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = zombies.Distinct(StringComparer.Ordinal).ToList(),
            Waves = new LevelWavesDefinition
            {
                Mode = "points", Count = 1, FirstCountdown = 1, SpawnStaggerTicks = interval,
                HugeWave = new LevelHugeWaveDefinition { WarningTicks = 750, TriggerAtCountdown = 5, WarningTextKey = "" },
                HealthAdvance = new LevelHealthAdvanceDefinition
                {
                    MinFraction = 0.5, MaxFraction = 0.65, FloorCountdown = 200, MinElapsedTicks = 100000,
                },
                Points = new LevelPointRulesDefinition
                {
                    BasePoints = 0, PointsEveryWaves = 1, PointsStep = 0, MaxZombiesPerWave = 50,
                    FlagWaveEvery = 0, FlagWaves = new List<int>(), FlagPlainZombieCap = 0,
                    FinalWaveAddAllAllowed = false,
                    Introduction = new LevelIntroductionDefinition { AddAtHalf = false, AddAtFinal = false },
                    Countdown = new LevelCountdownDefinition { Normal = 100000, RandomRange = 0, AfterFlag = 100000 },
                    Budgets = new List<LevelWaveBudgetDefinition>
                    {
                        new() { Index = 0, IsFlag = false, ForcedZombies = zombies.ToList(), SpendBudget = 0 },
                    },
                },
            },
        };
    }

    private static LevelPlan InterpretWithStagger(LevelDefinition definition, GameData data, int interval,
        out LevelDefinition def)
    {
        def = definition;
        var saved = def.Waves.SpawnStaggerTicks;
        def.Waves.SpawnStaggerTicks = interval;
        try
        {
            return LevelInterpreter.Interpret(def, data);
        }
        finally
        {
            def.Waves.SpawnStaggerTicks = saved;
        }
    }

    // ---------------------------------------------------------------- timing mode

    private void RunTiming()
    {
        var assets = new LevelAssets();
        var data = GameDataLoader.LoadEmbedded();
        var profile12 = new SeedChooserProfile { Level = 2, Unlocks = new[] { "SUNFLOWER" } };

        // ---- A. embedded 1-2 autoplay: all wave spawn request ticks use trigger + k*20
        var def12 = data.Levels.First(l => l.Id == "1-2").Definition;
        var plan12 = LevelInterpreter.Interpret(def12, data);
        Check("1-2 plan default stagger = 20 ticks", plan12.Waves.SpawnStaggerTicks == 20,
            $"plan={plan12.Waves.SpawnStaggerTicks} definition={def12.Waves.SpawnStaggerTicks}");
        var rig = CreateRig(data, assets, def12, plan12, _seed, "12stagger", profile12);
        Check("1-2 real runtime reaches Battle", ToBattle(rig));
        rig.Runtime.AutoDemo = true;
        var counts = rig.Runtime.WaveZombiePlan.Select(w => w.Count).ToArray();
        Check("1-2 6-wave plan counts [1,1,1,2,2,5] (unchanged composition)",
            counts.SequenceEqual(new[] { 1, 1, 1, 2, 2, 5 }), $"counts=[{string.Join(",", counts)}]");
        var triggers = new int[counts.Length];
        var states = new WaveProbeState?[counts.Length];
        var spawnTicks = new List<int>();
        var prevWave = 0;
        var prevReq = CountZombieRequests(rig.Bridge);
        var guard = 0;
        while (rig.Runtime.Phase == LevelPhase.Battle && guard++ < 300000)
        {
            var beforeReq = CountZombieRequests(rig.Bridge);
            rig.Runtime.Step();
            var tick = rig.Runtime.BattleTick;
            var nowReq = CountZombieRequests(rig.Bridge);
            while (prevReq < nowReq)
            {
                spawnTicks.Add(tick);
                prevReq++;
            }
            if (rig.Runtime.WaveIndex != prevWave)
            {
                for (var w = prevWave; w < rig.Runtime.WaveIndex && w < counts.Length; w++)
                {
                    triggers[w] = tick;
                    states[w] = ReadState(rig, w, nowReq - beforeReq);
                }
                prevWave = rig.Runtime.WaveIndex;
            }
        }
        var expectedTicks = new List<int>();
        for (var w = 0; w < counts.Length; w++)
            for (var k = 0; k < counts[w]; k++)
                expectedTicks.Add(triggers[w] + 20 * k);
        Check("1-2 autoplay wins full 6-wave battle", rig.Runtime.Phase == LevelPhase.Won && rig.Runtime.WaveIndex == 6,
            $"phase={rig.Runtime.Phase} wave={rig.Runtime.WaveIndex} tick={rig.Runtime.BattleTick}");
        Check("1-2 all 12 live SpawnRequests land at trigger+k*20 (no same-tick batch)",
            spawnTicks.Count == 12 && spawnTicks.SequenceEqual(expectedTicks),
            $"ticks=[{string.Join(",", spawnTicks)}] expected=[{string.Join(",", expectedTicks)}]");
        Check("1-2 each trigger tick adds exactly one live SpawnRequest; followers are pending",
            states.All(s => s != null) && Enumerable.Range(0, counts.Length).All(w =>
                states[w]!.NewRequestsThisTick == 1 && states[w]!.Pending == counts[w] - 1),
            string.Join(" ", Enumerable.Range(0, counts.Length).Select(w =>
                $"w{w}:new={states[w]?.NewRequestsThisTick},pending={states[w]?.Pending}")));
        Check("1-2 wave timings/health/threshold/countdown unchanged shape (w0..3,5 normal; w4 pre-flag 0/4500)",
            Enumerable.Range(0, counts.Length).All(w => states[w] != null && states[w]!.Health > 0 &&
                (w == 4
                    ? states[w]!.Threshold == 0 && states[w]!.Countdown == 4500 && states[w]!.CountdownStart == 4500
                    : states[w]!.Countdown == states[w]!.CountdownStart &&
                      states[w]!.Threshold >= (int)(states[w]!.Health * 0.5) &&
                      states[w]!.Threshold <= (int)(states[w]!.Health * 0.65) + 1)),
            string.Join(" ", Enumerable.Range(0, counts.Length).Select(w =>
                $"w{w}:h={states[w]?.Health},th={states[w]?.Threshold},cd={states[w]?.Countdown}")));
        DisposeRig(rig);

        // ---- B. parity with legacy (interval 0) up to and including the first multi-zombie trigger
        var legacyPlan12 = InterpretWithStagger(def12, data, 0, out _);
        Check("legacy plan override 0 makes runtime WaveSpawnStaggerTicks=0", legacyPlan12.Waves.SpawnStaggerTicks == 0);
        var rigS = CreateRig(data, assets, def12, plan12, _seed, "12s2", profile12);
        var rigL = CreateRig(data, assets, def12, legacyPlan12, _seed, "12l2", profile12);
        Check("parity rigs reach Battle", ToBattle(rigS) && ToBattle(rigL));
        rigS.Runtime.AutoDemo = true;
        rigL.Runtime.AutoDemo = true;
        Check("legacy runtime reports stagger 0", rigL.Runtime.WaveSpawnStaggerTicks == 0 &&
            rigS.Runtime.WaveSpawnStaggerTicks == 20);
        guard = 0;
        while (rigS.Runtime.WaveIndex < 4 && rigS.Runtime.Phase == LevelPhase.Battle && guard++ < 300000)
        {
            rigS.Runtime.Step();
            rigL.Runtime.Step();
        }
        var stateS = ReadState(rigS, 3, 0);
        var stateL = ReadState(rigL, 3, 0);
        Check("1-2 wave4 trigger: stagger runtime == legacy on tick/wave/countdown/health/threshold/RNG hash",
            rigS.Runtime.BattleTick == rigL.Runtime.BattleTick &&
            rigS.Runtime.WaveIndex == rigL.Runtime.WaveIndex && rigS.Runtime.WaveIndex == 4 &&
            rigS.Runtime.WaveCountdown == rigL.Runtime.WaveCountdown &&
            rigS.Runtime.WaveCountdownStart == rigL.Runtime.WaveCountdownStart &&
            rigS.Runtime.ZombieHealthWaveStart == rigL.Runtime.ZombieHealthWaveStart &&
            rigS.Runtime.ZombieHealthToNextWave == rigL.Runtime.ZombieHealthToNextWave &&
            rigS.Runtime.Rng.StateHash() == rigL.Runtime.Rng.StateHash(),
            $"s(tick={rigS.Runtime.BattleTick},h={rigS.Runtime.ZombieHealthWaveStart},th={rigS.Runtime.ZombieHealthToNextWave},cd={rigS.Runtime.WaveCountdown},rng={rigS.Runtime.Rng.StateHash():X16}) " +
            $"l(tick={rigL.Runtime.BattleTick},h={rigL.Runtime.ZombieHealthWaveStart},th={rigL.Runtime.ZombieHealthToNextWave},cd={rigL.Runtime.WaveCountdown},rng={rigL.Runtime.Rng.StateHash():X16})");
        var reqsS = ZombieRequests(rigS.Bridge);
        var reqsL = ZombieRequests(rigL.Bridge);
        Check("1-2 wave4 trigger: stagger has 4 live requests (pending 1) vs legacy 5 (all same tick)",
            reqsS.Count == 4 && reqsL.Count == 5 && rigS.Runtime.PendingWaveSpawnCount == 1 &&
            rigL.Runtime.PendingWaveSpawnCount == 0 && stateS.Pending == 1 && stateL.Pending == 0,
            $"sReq={reqsS.Count} lReq={reqsL.Count} pendingS={rigS.Runtime.PendingWaveSpawnCount}");
        Check("1-2 wave4 first zombie request identical stagger/legacy (order-preserving RNG)",
            Enumerable.Range(0, 4).All(i => reqsS[i].ActorId == reqsL[i].ActorId &&
                reqsS[i].WorldX == reqsL[i].WorldX && reqsS[i].Row == reqsL[i].Row &&
                reqsS[i].IsFlagWave == reqsL[i].IsFlagWave));
        var countdownAtTrigger = rigS.Runtime.WaveCountdown;
        var countdownStartAtTrigger = rigS.Runtime.WaveCountdownStart;
        guard = 0;
        while (rigS.Runtime.PendingWaveSpawnCount > 0 && guard++ < 100) rigS.Runtime.Step();
        Check("next-wave countdown keeps ticking during pending release (20 ticks, start unchanged)",
            guard == 20 && rigS.Runtime.WaveCountdown == countdownAtTrigger - 20 &&
            rigS.Runtime.WaveCountdownStart == countdownStartAtTrigger,
            $"steps={guard} countdown {countdownAtTrigger}->{rigS.Runtime.WaveCountdown} start={rigS.Runtime.WaveCountdownStart}");
        reqsS = ZombieRequests(rigS.Bridge);
        Check("1-2 wave4 legacy 2nd request equals the staggered follower rolled at trigger tick",
            reqsS.Count == 5 && reqsS[4].ActorId == reqsL[4].ActorId && reqsS[4].WorldX == reqsL[4].WorldX &&
            reqsS[4].Row == reqsL[4].Row && reqsS[4].IsFlagWave == reqsL[4].IsFlagWave,
            $"s=({reqsS.ElementAtOrDefault(4).ActorId},{reqsS.ElementAtOrDefault(4).WorldX}) l=({reqsL[4].ActorId},{reqsL[4].WorldX})");
        DisposeRig(rigS);
        DisposeRig(rigL);

        // ---- C. synthetic 8-zombie single wave: exact release ticks, health sum, targeting, parity
        var eight = Enumerable.Repeat("ZOMBIE", 8).ToList();
        var def8 = SyntheticWaveDefinition("r109-stagger-synth8", eight, 20);
        // A short READY-SET-PLANT phase puts the synthetic rig in a non-Battle initial phase so a
        // fresh runtime can ReplayMidlevelSnapshot (guard: Tick==0 && !_battleMusicStarted).
        foreach (var d in new[] { def8 })
            d.ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = true, DurationTicks = 10, Cue = "" };
        var plan8 = LevelInterpreter.Interpret(def8, data);
        var plan8legacy = InterpretWithStagger(def8, data, 0, out _);
        var synthProfile = new SeedChooserProfile { Level = 1, Unlocks = new[] { "PEASHOOTER" } };
        var rig8 = CreateRig(data, assets, def8, plan8, 0x109A1u, "8s", synthProfile);
        var rig8l = CreateRig(data, assets, def8, plan8legacy, 0x109A1u, "8l", synthProfile);
        Check("synthetic 8-zombie rigs reach Battle", ToBattle(rig8) && ToBattle(rig8l));
        guard = 0;
        while (rig8.Runtime.WaveIndex < 1 && guard++ < 1000) rig8.Runtime.Step();
        guard = 0;
        while (rig8l.Runtime.WaveIndex < 1 && guard++ < 1000) rig8l.Runtime.Step();
        var t8 = rig8.Runtime.BattleTick;
        var combat8 = (IActorCombatBridge)rig8.Bridge;
        var live8 = combat8.SnapshotActors().Count(s => s.IsZombie && s.IsAlive);
        Check("8-zombie synthetic wave trigger tick: only 1 live zombie, 7 staged pending",
            rig8.Runtime.WaveIndex == 1 && live8 == 1 && rig8.Runtime.PendingWaveSpawnCount == 7 &&
            ZombieRequests(rig8.Bridge).Count == 1,
            $"tick={t8} live={live8} pending={rig8.Runtime.PendingWaveSpawnCount}");
        Check("8-zombie trigger tick: legacy spawns all 8 at once (override 0 = old path)",
            rig8l.Runtime.WaveIndex == 1 &&
            ((IActorCombatBridge)rig8l.Bridge).SnapshotActors().Count(s => s.IsZombie && s.IsAlive) == 8 &&
            ZombieRequests(rig8l.Bridge).Count == 8 && rig8l.Runtime.PendingWaveSpawnCount == 0);
        Check("8-zombie trigger tick: health/threshold/countdown/RNG hash equal legacy (full-wave armor sum 8*270=2160)",
            rig8.Runtime.ZombieHealthWaveStart == 2160 && rig8.Runtime.ZombieHealthWaveStart == rig8l.Runtime.ZombieHealthWaveStart &&
            rig8.Runtime.ZombieHealthToNextWave == rig8l.Runtime.ZombieHealthToNextWave &&
            rig8.Runtime.WaveCountdown == rig8l.Runtime.WaveCountdown &&
            rig8.Runtime.WaveCountdownStart == rig8l.Runtime.WaveCountdownStart &&
            rig8.Runtime.Rng.StateHash() == rig8l.Runtime.Rng.StateHash() &&
            CurrentWaveHealth(rig8.Runtime, 0) == 2160,
            $"start={rig8.Runtime.ZombieHealthWaveStart} th={rig8.Runtime.ZombieHealthToNextWave} current={CurrentWaveHealth(rig8.Runtime, 0)}");
        Check("staged followers do not count alive / targetable before release (live=1)",
            combat8.SnapshotActors().Count(s => s.IsZombie && s.IsAlive) == 1 &&
            rig8.Runtime.AliveEnemyZombieCount == 1);
        var firstHandle = combat8.SnapshotActors().First(s => s.IsZombie && s.IsAlive).Handle;
        var died = combat8.ApplyDamageToActor(firstHandle, 100, DamageKind.Normal);
        Check("damaging the live zombie reduces TotalZombiesHealthInWave but staged health stays counted",
            !died && CurrentWaveHealth(rig8.Runtime, 0) == 2060,
            $"died={died} current={CurrentWaveHealth(rig8.Runtime, 0)}");
        var relTicks = new List<int> { t8 };
        var liveSeq = new List<int> { 1 };
        var sInitialGroan = new List<int> { rig8.Bridge.TryGetActorState(firstHandle)!.GroanCounter };
        for (var k = 1; k < 8; k++)
        {
            guard = 0;
            while (rig8.Runtime.PendingWaveSpawnCount > 7 - k && guard++ < 200) rig8.Runtime.Step();
            relTicks.Add(rig8.Runtime.BattleTick);
            var liveNow = combat8.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
            liveSeq.Add(liveNow.Count);
            sInitialGroan.Add(rig8.Bridge.TryGetActorState(liveNow[^1].Handle)!.GroanCounter);
        }
        Check("8-zombie followers release one per 20 ticks: [T,T+20,...,T+140]; live counts 1..8",
            relTicks.SequenceEqual(Enumerable.Range(0, 8).Select(k => t8 + 20 * k)) &&
            liveSeq.SequenceEqual(Enumerable.Range(1, 8)) && rig8.Runtime.PendingWaveSpawnCount == 0,
            $"release=[{string.Join(",", relTicks)}] live=[{string.Join(",", liveSeq)}]");
        var zr8 = ZombieRequests(rig8.Bridge);
        var zr8l = ZombieRequests(rig8l.Bridge);
        Check("8-zombie staggered request records equal legacy field-for-field (same actor order / rolled X / row)",
            zr8.Count == 8 && zr8l.Count == 8 && Enumerable.Range(0, 8).All(i =>
                zr8[i].ActorId == zr8l[i].ActorId && zr8[i].WorldX == zr8l[i].WorldX &&
                zr8[i].Row == zr8l[i].Row && zr8[i].IsFlagWave == zr8l[i].IsFlagWave));
        // SnapshotActors() order is the live insertion order = SpawnRequest zombie order (the
        // first zombie at the trigger tick, then staged followers in release order). Do not match
        // by record equality here: two zombies can roll the same X/row legitimately.
        var states8 = combat8.SnapshotActors().Where(s => s.IsZombie && s.IsAlive)
            .Select(s => rig8.Bridge.TryGetActorState(s.Handle)).ToList();
        var states8l = ((IActorCombatBridge)rig8l.Bridge).SnapshotActors().Where(s => s.IsZombie && s.IsAlive)
            .Select(s => rig8l.Bridge.TryGetActorState(s.Handle)).ToList();
        Check("8-zombie spawned ActorState variant/speed/walk-anim equal legacy (Initialize RNG parity)",
            Enumerable.Range(0, 8).All(i => states8[i] != null && states8l[i] != null &&
                states8[i]!.Variant == states8l[i]!.Variant && states8[i]!.Speed == states8l[i]!.Speed &&
                states8[i]!.WalkAnimation == states8l[i]!.WalkAnimation));
        Check("8-zombie initial GroanCounter roll equals legacy (each follower starts its own 400+Rand(101) at release)",
            sInitialGroan.SequenceEqual(states8l.Select(s => s!.GroanCounter)),
            $"s=[{string.Join(",", sInitialGroan)}] l=[{string.Join(",", states8l.Select(s => s!.GroanCounter))}]");
        DisposeRig(rig8);
        DisposeRig(rig8l);

        // ---- D. data-driven interval override (10 ticks) on the same synthetic definition
        var plan10 = InterpretWithStagger(def8, data, 10, out _);
        var rig10 = CreateRig(data, assets, def8, plan10, 0x109A2u, "8s10", synthProfile);
        Check("synthetic interval=10 rig reaches Battle", ToBattle(rig10));
        guard = 0;
        while (rig10.Runtime.WaveIndex < 1 && guard++ < 1000) rig10.Runtime.Step();
        var t10 = rig10.Runtime.BattleTick;
        var ticks10 = new List<int> { t10 };
        var prevReq10 = 1;
        for (var k = 1; k < 8; k++)
        {
            guard = 0;
            while (rig10.Runtime.PendingWaveSpawnCount > 7 - k && guard++ < 200) rig10.Runtime.Step();
            ticks10.Add(rig10.Runtime.BattleTick);
            prevReq10 = CountZombieRequests(rig10.Bridge);
        }
        Check("data override SpawnStaggerTicks=10 gives release ticks T+10k for 8-zombie wave",
            rig10.Runtime.WaveSpawnStaggerTicks == 10 &&
            ticks10.SequenceEqual(Enumerable.Range(0, 8).Select(k => t10 + 10 * k)) && prevReq10 == 8,
            $"ticks=[{string.Join(",", ticks10)}] requests={prevReq10}");
        var cap10Ok = rig10.Runtime.TryCaptureMidlevelSnapshot(out var snap10, out var cap10Err);
        DisposeRig(rig10);
        if (cap10Ok && snap10 != null)
        {
            // Replay this interval-10 snapshot with a plan whose DEFAULT is 20: the recorded
            // snapshot interval must win over the plan default (set before InitializeBattle).
            var rigRep10 = CreateRig(data, assets, def8, plan8, 0x109A2u, "10rep", synthProfile);
            var rep10Err = string.Empty;
            var rep10Ok = rigRep10.Runtime.ReplayMidlevelSnapshot(snap10, out rep10Err);
            Check("snapshot recorded interval=10 wins over plan default 20 on replay (pending 0 at tick 71)",
                rep10Ok && rigRep10.Runtime.WaveSpawnStaggerTicks == 10 &&
                rigRep10.Runtime.PendingWaveSpawnCount == 0 && rigRep10.Runtime.WaveIndex == 1,
                $"ok={rep10Ok} err={rep10Err} stagger={rigRep10.Runtime.WaveSpawnStaggerTicks} pending={rigRep10.Runtime.PendingWaveSpawnCount}");
            DisposeRig(rigRep10);
        }
        else
        {
            Check("interval-10 snapshot capture", false, cap10Err);
        }

        // ---- E. snapshot roundtrip: new snapshot records 20 & replays with stagger;
        //        a pre-r109 snapshot (field missing/0) replays legacy all-at-once.
        var rigCap = CreateRig(data, assets, def8, plan8, 0x109A3u, "8cap", synthProfile);
        Check("snapshot rig reaches Battle", ToBattle(rigCap));
        guard = 0;
        while (rigCap.Runtime.WaveIndex < 1 && guard++ < 1000) rigCap.Runtime.Step();
        for (var i = 0; i < 5; i++) rigCap.Runtime.Step();
        Check("capture point has 7 pending followers", rigCap.Runtime.PendingWaveSpawnCount == 7,
            $"pending={rigCap.Runtime.PendingWaveSpawnCount} tick={rigCap.Runtime.BattleTick}");
        var captured = rigCap.Runtime.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
        var payload = captured ? LevelRuntime.SerializeMidlevelSnapshot(snap) : string.Empty;
        Check("new snapshot carries WaveSpawnStaggerTicks=20", captured && snap!.WaveSpawnStaggerTicks == 20 &&
            payload.Contains("\"WaveSpawnStaggerTicks\":20", StringComparison.Ordinal), capErr + " " + payload);
        DisposeRig(rigCap);

        var rigReplay = CreateRig(data, assets, def8, plan8, 0x109A3u, "8rep", synthProfile);
        var repErr = string.Empty;
        var repOk = captured && rigReplay.Runtime.ReplayMidlevelSnapshot(snap!, out repErr);
        Check("new snapshot replay succeeds and restores pending=7 / stagger=20",
            repOk &&
            rigReplay.Runtime.WaveSpawnStaggerTicks == 20 && rigReplay.Runtime.PendingWaveSpawnCount == 7 &&
            rigReplay.Runtime.WaveIndex == 1 && rigReplay.Runtime.BattleTick == snap!.BattleTick,
            repErr);
        DisposeRig(rigReplay);

        // old payload: no field -> default 0 -> legacy replay
        var oldSnap = new LevelMidlevelSnapshot
        {
            Version = snap!.Version, LevelId = snap.LevelId, Seed = snap.Seed, TargetTick = snap.TargetTick,
            TimelineTick = snap.TimelineTick, BattleTick = snap.BattleTick, Phase = snap.Phase, Sun = snap.Sun,
            PlantsPlaced = snap.PlantsPlaced, WaveIndex = snap.WaveIndex, SelectedCard = snap.SelectedCard,
            SunCollectedCount = snap.SunCollectedCount, CoinsCollected = snap.CoinsCollected,
            LevelCoinsCollected = snap.LevelCoinsCollected, DiamondsCollected = snap.DiamondsCollected,
            CoinDropMoneyCount = snap.CoinDropMoneyCount, CoinDropSunBurstCount = snap.CoinDropSunBurstCount,
            DroppedFirstCoin = snap.DroppedFirstCoin, WalletCoinsAtCapture = snap.WalletCoinsAtCapture,
            Actions = snap.Actions.Select(a => a.Clone()).ToList(),
            FoleyReleases = new(), FoleyPending = new(), FoleyLiveVoices = new(),
            FoleyCapturedUnixMsec = 0, Dave = snap.Dave, ChooserSelection = new(),
            WaveSpawnStaggerTicks = 0,
            // r141 F-08 resume compat: this artificial pre-r109 payload is built from a snapshot
            // captured on the current transition-tick convention (TargetTick/BattleTick keep the
            // new BattleTick=1-on-transition relationship). Only the wave-stagger field is being
            // made legacy here, so keep the snapshot's transition convention as captured; a real
            // pre-F-08 payload omits both fields and replays with the legacy tick convention too.
            BattleUpdateOnTransitionTick = snap.BattleUpdateOnTransitionTick,
        };
        var oldPayload = LevelRuntime.SerializeMidlevelSnapshot(oldSnap);
        var oldParsed = new LevelMidlevelSnapshot();
        var oldParsedOk = LevelRuntime.TryParseMidlevelSnapshot(oldPayload, out var oldParsedOut, out _);
        if (oldParsedOk) oldParsed = oldParsedOut;
        Check("legacy payload (field 0) omits WaveSpawnStaggerTicks and parses back as 0",
            !oldPayload.Contains("WaveSpawnStaggerTicks", StringComparison.Ordinal) &&
            oldParsedOk &&
            oldParsed.WaveSpawnStaggerTicks == 0);
        var rigOld = CreateRig(data, assets, def8, plan8, 0x109A3u, "8old", synthProfile);
        var oldOk = rigOld.Runtime.ReplayMidlevelSnapshot(oldParsed, out var oldErr);
        Check("pre-r109 snapshot replays on legacy all-at-once path (stagger=0, no pending, 8 live)",
            oldOk && rigOld.Runtime.WaveSpawnStaggerTicks == 0 && rigOld.Runtime.PendingWaveSpawnCount == 0 &&
            rigOld.Runtime.WaveIndex == 1 &&
            ((IActorCombatBridge)rigOld.Bridge).SnapshotActors().Count(s => s.IsZombie && s.IsAlive) == 8,
            oldErr);
        if (oldOk && rigOld.Runtime.TryCaptureMidlevelSnapshot(out var oldRe, out _))
        {
            var oldRePayload = LevelRuntime.SerializeMidlevelSnapshot(oldRe);
            Check("legacy replay recapture stays field-free (golden behaviorHash JSON unchanged)",
                oldRe.WaveSpawnStaggerTicks == 0 && !oldRePayload.Contains("WaveSpawnStaggerTicks", StringComparison.Ordinal));
        }
        DisposeRig(rigOld);
    }

    // ---------------------------------------------------------------- real window (1-2)
    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var err = image.SavePng(path);
        GD.Print($"R109WAVE SHOT {name}.png err={err} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private async Task<LevelScene> BootLevelAsync(string levelId, int profileLevel, string[] unlocks)
    {
        var profilePath = Path.Combine(_out, $"profile_{levelId}_{profileLevel}_{_seed}.json");
        var profile = new Dictionary<string, object?>
        {
            ["Name"] = "Player", ["Language"] = "zh-Hans", ["Level"] = profileLevel,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["Coins"] = 0, ["CoinsEarnedTotal"] = 0, ["DidntPurchasePacketUpgrade"] = 0,
        };
        File.WriteAllText(profilePath, JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", F)!.SetValue(level, _seed);
        AddChild(level);
        for (var i = 0; i < 600 && Raw(level, "_runtime") == null; i++) await Frames(1);
        if (Raw(level, "_runtime") is not LevelRuntime rt)
            throw new InvalidOperationException("LevelScene._runtime missing");
        Engine.TimeScale = 0.0;
        await Frames(2);
        GD.Print($"R109WAVE BOOT level={levelId} profileLevel={profileLevel} phase={rt.Phase} " +
                 $"stagger={rt.WaveSpawnStaggerTicks} waveCount={rt.WaveCount} {WidescreenLayout.DescribeState()}");
        return level;
    }

    private async Task RunWindowAsync()
    {
        var level = await BootLevelAsync(_level, 2, new[] { "SUNFLOWER" });
        var rt = (LevelRuntime)Raw(level, "_runtime")!;
        var bridge = (IActorSceneBridge)Raw(level, "_bridge")!;
        rt.AutoDemo = true;
        rt.SeekTo(rt.BattleStartTick + 10);
        Check("window probe reaches Battle", rt.Phase == LevelPhase.Battle,
            $"phase={rt.Phase} tick={rt.Tick} battle={rt.BattleTick} chooser={rt.ChooserEnabled}");
        if (rt.Phase != LevelPhase.Battle) return;
        Check("window probe runtime uses stagger 20", rt.WaveSpawnStaggerTicks == 20);
        var count = rt.WaveCount;
        var triggers = new int[count];
        Array.Fill(triggers, -1);
        var spawns = new List<int>();
        var prevWave = rt.WaveIndex;
        var prevReq = CountZombieRequests(bridge);
        var guard = 0;
        var midCaptureDone = false;
        var midReleases = new List<int>();
        var midReqCounts = new List<int>();
        while (rt.WaveIndex < count && rt.Phase == LevelPhase.Battle && guard++ < 400000)
        {
            rt.Step();
            if (rt.WaveIndex != prevWave)
            {
                for (var w = prevWave; w < rt.WaveIndex && w < count; w++) triggers[w] = rt.BattleTick;
                prevWave = rt.WaveIndex;
            }
            var c = CountZombieRequests(bridge);
            while (prevReq < c) { spawns.Add(rt.BattleTick); prevReq++; }
            if (!midCaptureDone && rt.WaveIndex == 4 && rt.PendingWaveSpawnCount > 0)
            {
                // 1-2 wave index 3 = 4th wave, 2 ordinary zombies (non-flag, x 780..819): in 4:3
                // the first one is already at the right screen edge; capture before/after release.
                midCaptureDone = true;
                midReleases.Add(rt.BattleTick);
                midReqCounts.Add(CountZombieRequests(bridge));
                GD.Print($"R109WAVE MID wave4 trigger tick={rt.BattleTick} pending={rt.PendingWaveSpawnCount} " +
                         $"req={midReqCounts[^1]} live={rt.AliveEnemyZombieCount}");
                await Frames(2);
                await Shot("wave4_tick0_released1of2");
                guard = 0;
                while (rt.PendingWaveSpawnCount > 0 && guard++ < 100) rt.Step();
                var cc = CountZombieRequests(bridge);
                while (prevReq < cc) { spawns.Add(rt.BattleTick); prevReq++; }
                midReleases.Add(rt.BattleTick);
                midReqCounts.Add(cc);
                await Frames(2);
                await Shot("wave4_tick20_released2of2");
            }
        }
        Check("window 1-2 wave4 (2-zombie, non-flag) trigger tick: pending 1, live request +1 at +20 ticks",
            midCaptureDone && midReleases.Count == 2 && midReleases[1] - midReleases[0] == 20 &&
            midReqCounts.Count == 2 && midReqCounts[1] - midReqCounts[0] == 1 &&
            rt.WaveZombiePlan[3].Count == 2,
            $"releases=[{string.Join(",", midReleases)}] reqs=[{string.Join(",", midReqCounts)}]");
        Check("window probe reached final wave trigger", rt.Phase == LevelPhase.Battle && rt.WaveIndex == count &&
            rt.WaveSpawnStaggerTicks == 20, $"wave={rt.WaveIndex}/{count} tick={rt.BattleTick}");
        var final = count - 1;
        var finalN = rt.WaveZombiePlan[final].Count;
        var triggerTick = rt.BattleTick;
        var pendingAtTrigger = rt.PendingWaveSpawnCount;
        var reqAtTrigger = CountZombieRequests(bridge);
        GD.Print($"R109WAVE TRACE triggers=[{string.Join(",", triggers)}] finalWave={final} size={finalN} " +
                 $"triggerTick={triggerTick} pendingAtTrigger={pendingAtTrigger} reqAtTrigger={reqAtTrigger} " +
                 $"spawnsSoFar=[{string.Join(",", spawns)}]");
        Check($"final wave {final} size {finalN}: trigger tick live requests +1 and pending {finalN - 1}",
            finalN >= 2 && pendingAtTrigger == finalN - 1 && reqAtTrigger == spawns.Count &&
            spawns.Count(t => t == triggerTick) == 1,
            $"size={finalN} pending={pendingAtTrigger} req={reqAtTrigger} spawns={spawns.Count}");
        await Frames(2);
        var t0 = rt.BattleTick;
        Check("frames at TimeScale=0 did not advance BattleTick", rt.BattleTick == t0, $"{t0}->{rt.BattleTick}");
        await Shot($"wave{final + 1}_tick0_released1of{finalN}");
        var releases = new List<int> { triggerTick };
        var reqCounts = new List<int> { reqAtTrigger };
        for (var k = 1; k < finalN; k++)
        {
            guard = 0;
            while (rt.PendingWaveSpawnCount > finalN - 1 - k && guard++ < 500) rt.Step();
            var c = CountZombieRequests(bridge);
            while (prevReq < c) { spawns.Add(rt.BattleTick); prevReq++; }
            releases.Add(rt.BattleTick);
            reqCounts.Add(c);
            await Frames(2);
            await Shot($"wave{final + 1}_tick{rt.BattleTick - triggerTick:D3}_released{k + 1}of{finalN}");
        }
        Check("window 1-2 final wave: live SpawnRequests release at trigger+20k (not one batch)",
            releases.SequenceEqual(Enumerable.Range(0, finalN).Select(k => triggerTick + 20 * k)) &&
            reqCounts.SequenceEqual(Enumerable.Range(0, finalN).Select(k => reqAtTrigger + k)),
            $"releases=[{string.Join(",", releases)}] reqs=[{string.Join(",", reqCounts)}]");
        var expected = new List<int>();
        for (var w = 0; w < count; w++)
            for (var k = 0; k < rt.WaveZombiePlan[w].Count; k++)
                expected.Add(triggers[w] + 20 * k);
        Check("window 1-2 all waves: every spawn tick == wave trigger +20k",
            spawns.Count == expected.Count && spawns.SequenceEqual(expected),
            $"spawns=[{string.Join(",", spawns)}] expected=[{string.Join(",", expected)}]");
        GD.Print($"R109WAVE WINDOW level={_level} wide={MenuSettings.Widescreen16x9} " +
                 $"viewport={GetViewport().GetVisibleRect().Size} triggers=[{string.Join(",", triggers)}] " +
                 $"releases=[{string.Join(",", releases)}] spawnTicks=[{string.Join(",", spawns)}]");
        Engine.TimeScale = 1.0;
        level.QueueFree();
        await Frames(2);
    }

    // ---------------------------------------------------------------- 2-9 note fade proof
    private static double MeanLuma(Image? image)
    {
        if (image == null) return -1;
        var data = image.GetData();
        double sum = 0;
        var count = 0;
        // sample every 4th pixel to stay cheap
        for (var i = 0; i + 2 < data.Length; i += 16)
        {
            sum += 0.2126 * data[i] + 0.7152 * data[i + 1] + 0.0722 * data[i + 2];
            count++;
        }
        return count > 0 ? sum / count : -1;
    }

    private async Task RunNoteAsync()
    {
        var level = await BootLevelAsync(_level, 20, new[] { "SUNFLOWER" });
        var rt = (LevelRuntime)Raw(level, "_runtime")!;
        rt.SeekTo(rt.BattleStartTick + 10);
        Check($"note probe {_level} reaches Battle", rt.Phase == LevelPhase.Battle,
            $"phase={rt.Phase} tick={rt.Tick} battle={rt.BattleTick} chooser={rt.ChooserEnabled}");
        if (rt.Phase != LevelPhase.Battle) return;
        var reward = rt.Definition.Reward;
        Check($"{_level} reward kind=note IsBlackFade=true (fade=black)",
            reward != null && reward.EffectiveKind == "note" && reward.IsBlackFade,
            $"kind={reward?.EffectiveKind} fade={reward?.EffectiveFade} black={reward?.IsBlackFade}");
        Check($"{_level} starts with LevelAwardFadeAlpha==0", rt.LevelAwardFadeAlpha == 0f);
        Check($"{_level} StartLevelAwardForTest", rt.StartLevelAwardForTest(400f, 300f));
        var g = 0;
        while (!rt.LevelAwardLanded && g++ < 400) rt.Step();
        Check("level award note lands (real drop motion)", rt.LevelAwardLanded && rt.LevelAwardActive,
            $"ticks={g} age={rt.LevelAwardAge}");
        await Frames(2);
        var shot0 = await Shot("note_00_before_pickup");
        var lumaBefore = MeanLuma(shot0);
        var cueCountBefore = rt.Audio.CueLog.Count;
        Check("CollectLevelAward accepted", rt.CollectLevelAward());
        await Frames(2);
        var lumaAt0 = MeanLuma(await Shot("note_01_collect_tick000"));
        int CollectTicks() => (int)(Raw(rt, "_levelAwardCollectTicks") ?? -1);
        var samples = new List<(int Tick, float Alpha, double Luma, string Phase)>();
        var wanted = new HashSet<int> { 0, 150, 299, 300, 301, 350, 400, 450, 499, 500 };
        // collect tick 0 right after CollectLevelAward (UpdateLevelAward has not run yet for tick 0)
        samples.Add((CollectTicks(), rt.LevelAwardFadeAlpha, lumaAt0, rt.Phase.ToString()));
        var shotWanted = new HashSet<int> { 150, 300, 400, 450, 499 };
        g = 0;
        while (rt.Phase == LevelPhase.Battle && rt.LevelAwardActive && g++ < 2000)
        {
            rt.Step();
            var ct = CollectTicks();
            if (wanted.Contains(ct) || rt.Phase != LevelPhase.Battle)
            {
                if (shotWanted.Contains(ct))
                {
                    await Frames(2);
                    var img = await Shot($"note_02_collect_tick{ct:D3}_alpha{rt.LevelAwardFadeAlpha:F2}");
                    samples.Add((ct, rt.LevelAwardFadeAlpha, MeanLuma(img), rt.Phase.ToString()));
                }
                else
                {
                    samples.Add((ct, rt.LevelAwardFadeAlpha, -1, rt.Phase.ToString()));
                }
            }
            if (rt.Phase != LevelPhase.Battle) break;
        }
        // Ensure sample list has the states we assert on
        GD.Print("R109WAVE NOTE samples " + string.Join(" ", samples.Select(s =>
            $"t={s.Tick}:a={s.Alpha:F3}:l={s.Luma:F1}:{s.Phase}")));
        Check("note fade starts only at collect tick 300 (ticks 0/299 alpha 0)",
            samples.Any(s => s.Tick == 0) && samples.Any(s => s.Tick == 299) &&
            samples.Single(s => s.Tick == 0).Alpha == 0f && samples.Single(s => s.Tick == 299).Alpha == 0f);
        Check("note fade is linear 0->1 over collect ticks 300..500 (300=0, 400=.5, 450=.75, 499=.995)",
            Math.Abs(samples.Single(s => s.Tick == 300).Alpha - 0f) < 1e-6 &&
            Math.Abs(samples.Single(s => s.Tick == 400).Alpha - 0.5f) < 1e-4 &&
            Math.Abs(samples.Single(s => s.Tick == 450).Alpha - 0.75f) < 1e-4 &&
            Math.Abs(samples.Single(s => s.Tick == 499).Alpha - 0.995f) < 1e-4);
        Check("note collect completes at 500 ticks to Phase=Won (not 600)",
            rt.Phase == LevelPhase.Won && rt.AwardScreenTicks == 0,
            $"phase={rt.Phase} awardTicks={rt.AwardScreenTicks}");
        var lumaBeforeL = samples.Single(s => s.Tick == 0).Luma;
        var luma300 = samples.Single(s => s.Tick == 300).Luma;
        var luma400 = samples.Single(s => s.Tick == 400).Luma;
        var luma450 = samples.Single(s => s.Tick == 450).Luma;
        var luma499 = samples.Single(s => s.Tick == 499).Luma;
        // Whole-frame mean includes the growing award note + its light burst, so the pre-fade
        // Tick0/150 frames are not a clean baseline; during the actual fade the overlay darkens
        // the whole frame monotonically: tick300(alpha0) > 400(.5) > 450(.75) > 499(.995).
        Check("real-window pixels actually darken gradually during fade (t300 > t400 > t450 > t499, t499 near black)",
            luma300 > luma400 && luma400 > luma450 && luma450 > luma499 && luma499 < 15,
            $"luma: before={lumaBefore:F1} t0={lumaBeforeL:F1} t300={luma300:F1} t400={luma400:F1} t450={luma450:F1} t499={luma499:F1}");
        var newCues = rt.Audio.CueLog.Skip(cueCountBefore).ToList();
        GD.Print("R109WAVE NOTE cues " + string.Join(",", newCues));
        Check("note pickup plays seedlift/tap2/win/paper and no lightfill.ogg (original mLevel 9/19 skip)",
            newCues.Contains("sfx:seedlift.ogg") && newCues.Contains("sfx:tap2.ogg") &&
            newCues.Any(c => c == "win" || c.Contains("win")) && newCues.Contains("sfx:paper.ogg") &&
            !newCues.Contains("sfx:lightfill.ogg"),
            string.Join(",", newCues));
        await Frames(2);
        var won0 = await Shot("note_03_award_fadein_tick000_black");
        var lumaWon0 = MeanLuma(won0);
        // AwardScreen mFadeInCounter=180, alpha=255->0; color black for paper notes.
        var awardWanted = new HashSet<int> { 90, 179, 180 };
        var awardSamples = new List<(int Tick, double Luma)>();
        g = 0;
        while (rt.AwardScreenTicks < 180 && g++ < 400)
        {
            rt.Step();
            var at = rt.AwardScreenTicks;
            if (awardWanted.Contains(at))
            {
                await Frames(2);
                var img = await Shot($"note_04_award_fadein_tick{at:D3}");
                awardSamples.Add((at, MeanLuma(img)));
            }
        }
        GD.Print("R109WAVE NOTE awardsamples " + string.Join(" ", awardSamples.Select(s => $"t={s.Tick}:l={s.Luma:F1}")));
        Check("AwardScreen paper fade-in: black at tick0, mid at 90, fully clear by 180 (mFadeInCounter 180)",
            lumaWon0 < 15 && awardSamples.Any(s => s.Tick == 90) && awardSamples.Any(s => s.Tick == 180) &&
            awardSamples.Single(s => s.Tick == 90).Luma > lumaWon0 + 5 &&
            awardSamples.Single(s => s.Tick == 180).Luma > awardSamples.Single(s => s.Tick == 90).Luma,
            $"won0={lumaWon0:F1} " + string.Join(" ", awardSamples.Select(s => $"{s.Tick}:{s.Luma:F1}")));
        Engine.TimeScale = 1.0;
        level.QueueFree();
        await Frames(2);
    }
}
