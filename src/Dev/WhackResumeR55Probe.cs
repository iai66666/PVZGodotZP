using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r55 resume regression probe for the generic whack_a_zombie hammer action.
/// Boots the real LevelScene/LevelRuntime for 2-5 (seed 20261213), drives a real GUI click
/// through LevelScene._GuiInput, captures a midlevel snapshot, parses it back from JSON and
/// replays it on a freshly constructed scene. Compares not only alive/WhackKilledCount but
/// the shared RNG state, next draws, full actor snapshots, per-actor logic state (including
/// the DieWithLoot corpse still pending immediate removal at the hit tick), loot sun tokens,
/// ActorEvents, graves, cards and the complete whack bookkeeping. Then continues both runs
/// tick by tick. A real 1-1 snapshot/replay without hammers guards the other modes.
///   Godot_console.exe --headless --path . res://src/Dev/WhackResumeR55Probe.tscn -- --r55-out=work/whack-resume-r55
/// </summary>
public partial class WhackResumeR55Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const int ContinueTicks = 1200;
    private const int CriticGapTicks = 20;
    private string _outDir = "work/whack-resume-r55";
    private int _passed;
    private int _failed;
    private bool _finished;
    private int _profileSerial;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R55 PASS " + name + (detail.Length > 0 ? " | " + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R55 FAIL " + name + " | " + detail);
        }
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r55-out=", StringComparison.Ordinal))
                _outDir = raw["--r55-out=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        GD.Print($"R55 PROBE start out={_outDir} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R55 SUMMARY pass={_passed} fail={_failed}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private string WriteProfile(string fileName, int level, bool adventureFinished, params string[] unlocks)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "WhackResumeR55Probe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = adventureFinished, ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync(string levelId, int profileLevel, uint seed = 20261213)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToArray();
        var path = WriteProfile("r55_" + (++_profileSerial) + "_" + levelId.Replace('-', '_'), profileLevel, false, unlocks);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, seed);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing for " + levelId);
        return (level, runtime);
    }

    private static int AdvanceToBattle(LevelRuntime runtime)
    {
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 30000)
        {
            if (runtime.Phase == LevelPhase.Chooser) throw new InvalidOperationException("unexpected chooser for " + runtime.Plan.Id);
            // r67: 2-5 first runs Dave lines 401..406 (405 hammer show; 406 enableGraves).
            // Consume the frozen dialogue through the documented probe helper, then keep
            // stepping the real shifted timeline (4000 -> 8500 jump, mower -> Battle 9050).
            if (runtime.Phase == LevelPhase.Intro && runtime.DaveTimelineFrozen)
            {
                runtime.DevSkipDaveToIdle();
                continue;
            }
            runtime.Step();
        }
        return guard;
    }

    private static void Click(LevelScene level, Vector2 point)
    {
        var press = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = true, Position = point, GlobalPosition = point,
        };
        level._GuiInput(press);
        var release = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = false, Position = point, GlobalPosition = point,
        };
        level._GuiInput(release);
    }

    private static Vector2 BodyPoint(ActorSnapshot zombie, WhackAZombiePlan cfg) =>
        new(zombie.X + ExplosionGeometry.ZombieBodyLeft + ExplosionGeometry.ZombieBodyWidth / 2f,
            zombie.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight / 2f - cfg.Hammer.CenterYOffset);

    private static string Hex(float value) => BitConverter.SingleToInt32Bits(value).ToString("X8", CultureInfo.InvariantCulture);
    private static string Hex(double value) => BitConverter.DoubleToInt64Bits(value).ToString("X16", CultureInfo.InvariantCulture);

    private static string Digest(string dump) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dump)));

    /// <summary>Primitive public logic state of one live/dead ActorInstance (includes the DieWithLoot corpse fields).</summary>
    private static string DumpActorState(ActorInstance state)
    {
        var sb = new StringBuilder(2048);
        foreach (var property in typeof(ActorInstance).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            if (property.GetIndexParameters().Length != 0) continue;
            // Actor handles come from a process-global sequence (Actor._nextHandle) and differ
            // between two fresh scenes in one process; compare only deterministic logic state.
            if (property.Name.Contains("Handle", StringComparison.Ordinal)) continue;
            object? value;
            try { value = property.GetValue(state); } catch { continue; }
            switch (value)
            {
                case float f: sb.Append(property.Name).Append('=').Append(Hex(f)).Append(';'); break;
                case double d: sb.Append(property.Name).Append('=').Append(Hex(d)).Append(';'); break;
                case bool b: sb.Append(property.Name).Append('=').Append(b ? '1' : '0').Append(';'); break;
                case Enum e: sb.Append(property.Name).Append('=').Append(e.ToString()).Append(';'); break;
                case string s: sb.Append(property.Name).Append('=').Append(s).Append(';'); break;
                case sbyte or byte or short or ushort or int or uint or long or ulong or char or decimal:
                    sb.Append(property.Name).Append('=').Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(';');
                    break;
            }
        }
        return sb.ToString();
    }

    /// <summary>Deterministic full logic dump of the shared board state used for live-vs-replayed parity.</summary>
    private static string StateDump(LevelRuntime rt)
    {
        var sb = new StringBuilder(8192);
        sb.Append("tick=").Append(rt.Tick)
          .Append(" timeline=").Append(rt.TimelineTick)
          .Append(" battle=").Append(rt.BattleTick)
          .Append(" phase=").Append(rt.Phase)
          .Append(" sun=").Append(rt.Sun)
          .Append(" sunCollected=").Append(rt.SunCollectedCount)
          .Append(" sunDescended=").Append(rt.SkySunsFallen)
          .Append(" selected=").Append(rt.SelectedCard)
          .Append(" shovelSel=").Append(rt.ShovelSelected ? 1 : 0)
          .Append(" plantsPlaced=").Append(rt.PlantsPlaced)
          .Append(" plantsShoveled=").Append(rt.PlantsShoveled)
          .Append(" waveIndex=").Append(rt.WaveIndex)
          .Append(" waveCountdown=").Append(rt.WaveCountdown)
          .Append(" waveCountdownStart=").Append(rt.WaveCountdownStart)
          .Append(" waveIncoming=").Append(rt.WaveIncomingCount)
          .Append(" hugeWaveCountdown=").Append(rt.HugeWaveCountdown)
          .Append(" finalAnnounced=").Append(rt.FinalWaveAnnounced ? 1 : 0)
          .Append(" awardActive=").Append(rt.LevelAwardActive ? 1 : 0)
          .Append(" houseEntry=").Append(rt.HouseEntryActive ? 1 : 0)
          .Append(" houseEntryTicks=").Append(rt.HouseEntryTicks)
          .Append(" skySunCountdown=").Append(rt.SkySunCountdown)
          .Append(" mowerUsed=").Append(rt.MowerUsed ? 1 : 0)
          .Append('\n');
        if (rt.WhackAZombieActive)
        {
            sb.Append("whackSwingAge=").Append(rt.HammerSwingAge)
              .Append(" swingCount=").Append(rt.HammerSwingCount)
              .Append(" killed=").Append(rt.WhackKilledCount)
              .Append(" helmetHits=").Append(rt.WhackHelmetHitCount)
              .Append(" lootDrops=").Append(rt.WhackLootDropCount)
              .Append(" spawnedTotal=").Append(rt.WhackSpawnedTotal)
              .Append(" spawnRounds=").Append(rt.WhackSpawnRounds)
              .Append(" graveRefills=").Append(rt.WhackGraveRefills)
              .Append(" gravesPlacedTotal=").Append(rt.WhackGravesPlacedTotal)
              .Append(" rising=").Append(rt.WhackRisingCount)
              .Append(" stateCounter=").Append(rt.WhackStateCounter)
              .Append(" lastGroupWave=").Append(rt.WhackLastGroupWave)
              .Append(" lastGroupCount=").Append(rt.WhackLastGroupCount)
              .Append(" lastGroupRolled=").Append(rt.WhackLastGroupRolledCount)
              .Append(" lastGroupCountRoll=").Append(rt.WhackLastGroupCountRoll)
              .Append(" lastGroupTypeRoll=").Append(rt.WhackLastGroupTypeRoll)
              .Append(" lastGroupMaxSpeed=").Append(Hex(rt.WhackLastGroupMaxSpeed))
              .Append(" lastOutcome=").Append(rt.WhackLastHammerOutcome)
              .Append('\n');
            sb.Append("spawnedByWave=");
            foreach (var pair in rt.WhackSpawnedByWave.OrderBy(pair => pair.Key))
                sb.Append(pair.Key).Append(':').Append(pair.Value).Append(',');
            sb.Append('\n');
        }
        sb.Append("rngHash=").Append(rt.Rng.StateHash().ToString("X16", CultureInfo.InvariantCulture)).Append(" next=");
        var rngCopy = rt.Rng.Clone();
        for (var i = 0; i < 4; i++) sb.Append(rngCopy.NextUInt32().ToString("X8", CultureInfo.InvariantCulture)).Append(',');
        sb.Append('\n');
        foreach (var card in rt.BattleCards)
        {
            sb.Append("card slot=").Append(card.Slot).Append(" seed=").Append(card.SeedId)
              .Append(" cardId=").Append(card.CardId).Append(" cost=").Append(card.Cost)
              .Append(" cd=").Append(card.CooldownTicks).Append(" offX=").Append(Hex(card.OffsetX))
              .Append(" conveyor=").Append(card.FromConveyor ? 1 : 0).Append(" ready=").Append(card.Ready ? 1 : 0)
              .Append('\n');
        }
        foreach (var sun in rt.Suns)
        {
            sb.Append("sun id=").Append(sun.Id).Append(" value=").Append(sun.Value)
              .Append(" x=").Append(Hex(sun.X)).Append(" y=").Append(Hex(sun.Y))
              .Append(" targetY=").Append(Hex(sun.TargetY)).Append(" vy=").Append(Hex(sun.VelocityY))
              .Append(" vx=").Append(Hex(sun.VelocityX)).Append(" scale=").Append(Hex(sun.Scale))
              .Append(" age=").Append(sun.Age).Append(" fade=").Append(sun.FadeTicks)
              .Append(" falling=").Append(sun.Falling ? 1 : 0).Append(" collected=").Append(sun.Collected ? 1 : 0)
              .Append(" fromPlant=").Append(sun.FromPlant ? 1 : 0).Append(" grounded=").Append(sun.Grounded ? 1 : 0)
              .Append('\n');
        }
        foreach (var e in rt.ActorEvents)
            sb.Append("event kind=").Append(e.Kind).Append(" value=").Append(e.Value).Append(" text=").Append(e.Text).Append('\n');
        foreach (var grave in rt.Graves)
            sb.Append("grave col=").Append(grave.Column).Append(" row=").Append(grave.Row)
              .Append(" counter=").Append(grave.Counter).Append(" alive=").Append(grave.IsAlive ? 1 : 0)
              .Append(" special=").Append(grave.IsSpecial ? 1 : 0).Append(" look=").Append(grave.CelLook)
              .Append(" ox=").Append(grave.CelOffsetX).Append(" oy=").Append(grave.CelOffsetY).Append('\n');
        sb.Append("graveCount=").Append(rt.GraveCount).Append(" gravesCleared=").Append(rt.GravesCleared)
          .Append(" gravesEnabled=").Append(rt.GravesEnabled ? 1 : 0).Append('\n');
        if (rt.Bridge is IActorCombatBridge combat)
        {
            var scene = rt.Bridge as ActorSceneBridge;
            var snapshots = combat.SnapshotActors().OrderBy(snapshot => snapshot.Handle).ToList();
            sb.Append("actorCount=").Append(snapshots.Count).Append('\n');
            var ordinal = 0;
            foreach (var s in snapshots)
            {
                // Handles are process-global (Actor._nextHandle), so the digest uses the
                // creation-order ordinal; raw handles are only used to look up the state object.
                ordinal++;
                sb.Append("actor h=#").Append(ordinal).Append(" id=").Append(s.ActorId)
                  .Append(" zombie=").Append(s.IsZombie ? 1 : 0).Append(" plant=").Append(s.IsPlant ? 1 : 0)
                  .Append(" x=").Append(Hex(s.X)).Append(" y=").Append(Hex(s.Y)).Append(" row=").Append(s.Row)
                  .Append(" hp=").Append(s.Health).Append(" alive=").Append(s.IsAlive ? 1 : 0)
                  .Append(" headDropped=").Append(s.HeadDropped ? 1 : 0).Append(" mower=").Append(s.MowerSquashStarted ? 1 : 0)
                  .Append(" helm=").Append(s.HelmetHealth).Append('/').Append(s.HelmetMaxHealth).Append('/').Append(s.HelmetType)
                  .Append(" shield=").Append(s.ShieldHealth).Append('/').Append(s.ShieldMaxHealth).Append('/').Append(s.ShieldType)
                  .Append(" excl=").Append(s.ExcludeFromWaveHealth ? 1 : 0).Append(" mind=").Append(s.MindControlled ? 1 : 0)
                  .Append(" ice=").Append(s.IceTrapTicks).Append('\n');
                var state = scene?.TryGetActorState(s.Handle);
                if (state != null) sb.Append("  state ").Append(DumpActorState(state)).Append('\n');
            }
        }
        if (rt.Bridge is ActorSceneBridge sceneBridge)
        {
            // r54 bridge metadata that is not in ActorSnapshot: current raw actor count (pending removals included).
            var active = sceneBridge.GetType().GetProperty("ActiveCount", BindingFlags.Public | BindingFlags.Instance)?.GetValue(sceneBridge);
            sb.Append("bridgeActiveCount=").Append(Convert.ToString(active, CultureInfo.InvariantCulture)).Append('\n');
        }
        return sb.ToString();
    }

    private static string FirstDiff(string expected, string actual)
    {
        var limit = Math.Min(expected.Length, actual.Length);
        var i = 0;
        while (i < limit && expected[i] == actual[i]) i++;
        var start = Math.Max(0, i - 40);
        var len = Math.Min(160, limit - start);
        return $"at char {i}: expected='{(start < limit ? expected.Substring(start, len) : "<end>")}' actual='{(start < actual.Length ? actual.Substring(start, Math.Min(160, actual.Length - start)) : "<end>")}'";
    }

    private void WriteArtifact(string fileName, string content)
    {
        var path = AbsolutePath(Path.Combine(_outDir, fileName));
        var temp = path + ".tmp";
        File.WriteAllText(temp, content, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
        GD.Print("R55 ARTIFACT " + fileName + " bytes=" + content.Length);
    }

    private async Task RunAsync()
    {
        try
        {
            await RunCoreAsync();
            await RunLootScenarioAsync();
            await RunMissScenarioAsync();
            await RunOtherModeAsync();
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R55 EXCEPTION " + exception);
        }
        Finish();
    }

    private async Task RunCoreAsync()
    {
        string jsonA = string.Empty, jsonB = string.Empty, jsonC = string.Empty;
        LevelMidlevelSnapshot? snapA = null, snapB = null;
        string liveImmediateDump = string.Empty, liveImmediateDigest = string.Empty, liveCorpseDump = string.Empty;
        ulong rngBeforeClick = 0, rngAfterClick = 0, liveRngAtB = 0;
        int clickTick = -1, zombieHandle = 0;
        int liveSwingAfter = -1, liveKilledAfter = -1, liveLootAfter = -1, liveSpawnedAfter = -1, liveHelmetAfter = -1;
        string liveOutcomeAfter = string.Empty;
        var refStates = new List<(int Tick, string Digest, string Dump)>();

        var (level, rt) = await BootAsync("2-5", 15);
        try
        {
            var introActions = rt.ResumeActionCount;
            var introSwing = rt.HammerSwingCount;
            var earlyHammer = rt.HammerAt(new Vector2(400f, 300f));
            Check("HammerAt before Battle is refused without a swing and without recording a resume action",
                !earlyHammer && rt.Phase == LevelPhase.Intro && rt.HammerSwingCount == introSwing && rt.ResumeActionCount == introActions,
                $"accepted={earlyHammer} phase={rt.Phase} swings={rt.HammerSwingCount} recorded={rt.ResumeActionCount}");
            var bootGuard = AdvanceToBattle(rt);
            Check("2-5 real LevelScene boots through Dave whack tutorial into Battle at shifted 9050 timeline",
                rt.Phase == LevelPhase.Battle && rt.WhackAZombieActive && rt.Tick == 455 && rt.TimelineTick == 9050 && rt.BattleTick == 0 &&
                rt.IntroEndTick == 8500 && rt.DaveShiftTicks == 2500 && rt.DaveVariantId == "whack-any-round" &&
                rt.DaveTutorialState == 0 && !rt.ReadySetPlantEnabled,
                $"phase={rt.Phase} active={rt.WhackAZombieActive} guard={bootGuard} tick={rt.Tick}/455 timeline={rt.TimelineTick}/9050 introEnd={rt.IntroEndTick} shift={rt.DaveShiftTicks} battle={rt.BattleTick} variant={rt.DaveVariantId} tutorial={rt.DaveTutorialState} sun={rt.Sun}");
            var combat = rt.Bridge as IActorCombatBridge ?? throw new InvalidOperationException("no combat bridge on 2-5");
            var sceneBridge = rt.Bridge as ActorSceneBridge ?? throw new InvalidOperationException("2-5 is not using ActorSceneBridge");
            var cfg = rt.Plan.WhackAZombie ?? throw new InvalidOperationException("no whack config");
            var guard = 0;
            while (rt.WhackKilledCount == 0 && rt.WhackSpawnedTotal == 0 && guard++ < 1000) rt.Step();
            while ((rt.WhackRisingCount > 0 || rt.AliveEnemyZombieCount == 0) && guard++ < 2000) rt.Step();
            var zombie = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive);
            Check("2-5 first wave spawns and the first risen zombie is the unarmoured Z_01",
                zombie.IsZombie && zombie.ActorId == "Z_01" && !zombie.HasHelmet && rt.WhackRisingCount == 0 && rt.AliveEnemyZombieCount == 1,
                $"handle={zombie.Handle} id={zombie.ActorId} row={zombie.Row} x={zombie.X:F1} y={zombie.Y:F1} tick={rt.Tick} battle={rt.BattleTick} spawned={rt.WhackSpawnedTotal} alive={rt.AliveEnemyZombieCount} rising={rt.WhackRisingCount}");
            var point = BodyPoint(zombie, cfg);
            clickTick = rt.Tick;
            zombieHandle = zombie.Handle;
            rngBeforeClick = rt.Rng.StateHash();
            var actionsBefore = rt.ResumeActionCount;
            GD.Print($"R55 2-5 live before hammer: tick={clickTick} battle={rt.BattleTick} wave={rt.WaveIndex} alive={rt.AliveEnemyZombieCount} swing={rt.HammerSwingCount} killed={rt.WhackKilledCount} lootDrops={rt.WhackLootDropCount} rng={rngBeforeClick:X16} actions={actionsBefore} point=({point.X:R},{point.Y:R})");

            // Real GUI input path (LevelScene._GuiInput -> Board::MouseDown -> HammerAt).
            Click(level, point);

            liveSwingAfter = rt.HammerSwingCount;
            liveKilledAfter = rt.WhackKilledCount;
            liveLootAfter = rt.WhackLootDropCount;
            liveSpawnedAfter = rt.WhackSpawnedTotal;
            liveHelmetAfter = rt.WhackHelmetHitCount;
            liveOutcomeAfter = rt.WhackLastHammerOutcome;
            rngAfterClick = rt.Rng.StateHash();
            Check("real GUI hammer click kills the only risen Z_01 (swing 1, whackKilled 1, alive 0, outcome killed)",
                liveSwingAfter == 1 && liveKilledAfter == 1 && liveHelmetAfter == 0 && rt.AliveEnemyZombieCount == 0 &&
                liveOutcomeAfter == "killed" && rt.WhackLastHammerHitHandle == zombie.Handle && liveSpawnedAfter == 1,
                $"tick={clickTick} swing={liveSwingAfter} killed={liveKilledAfter} alive={rt.AliveEnemyZombieCount} outcome={liveOutcomeAfter} hit={rt.WhackLastHammerHitHandle} target={zombie.Handle} spawned={liveSpawnedAfter} lootDrops={liveLootAfter}");
            Check("the hammer kill consumed the shared board RNG (swing/bonk cue + DropLootPiece roll)",
                rngAfterClick != rngBeforeClick, $"rng {rngBeforeClick:X16} -> {rngAfterClick:X16} lootDrops={liveLootAfter} suns={rt.Suns.Count}");

            var recordedLive = Field<List<LevelResumeAction>>(rt, "_resumeActions")!;
            var recorded = recordedLive.Count == 1 ? recordedLive[0] : null;
            Check("accepted hammer swing is logged as generic action kind=hammer at the click tick with the exact pointer X/Y",
                recorded != null && recorded.Kind == "hammer" && recorded.AtTick == clickTick && recorded.AtTick == rt.Tick &&
                recorded.X == point.X && recorded.Y == point.Y && actionsBefore == 0,
                recorded == null ? $"count={recordedLive.Count}" : $"kind={recorded.Kind} atTick={recorded.AtTick} x={recorded.X:R} y={recorded.Y:R} point=({point.X:R},{point.Y:R}) actionsBefore={actionsBefore}");

            var liveCorpse = sceneBridge.TryGetActorState(zombie.Handle);
            liveCorpseDump = liveCorpse == null ? "<none>" : DumpActorState(liveCorpse);
            var corpseSnapshot = combat.SnapshotActors().FirstOrDefault(s => s.Handle == zombie.Handle);
            Check("hit tick keeps the DieWithLoot corpse pending immediate removal (snapshot IsAlive=false Health=0; state Phase=Dead, RemoveRequested, ImmediateBodyRemoval, CorpseFade=-1, DeathTicks=0, DeathStarted=false)",
                liveCorpse != null && corpseSnapshot.Handle == zombie.Handle && !corpseSnapshot.IsAlive && corpseSnapshot.Health == 0 &&
                liveCorpse.Phase == ActorPhase.Dead && liveCorpse.RemoveRequested && liveCorpse.ImmediateBodyRemoval &&
                liveCorpse.CorpseFade == -1 && liveCorpse.DeathTicks == 0 && !liveCorpse.DeathStarted && liveCorpse.ArmDropPending == false && liveCorpse.HeadDropPending == false,
                $"corpsePresent={liveCorpse != null} snapAlive={corpseSnapshot.IsAlive} snapHealth={corpseSnapshot.Health} phase={liveCorpse?.Phase} remove={liveCorpse?.RemoveRequested} immediate={liveCorpse?.ImmediateBodyRemoval} fade={liveCorpse?.CorpseFade} deathTicks={liveCorpse?.DeathTicks} actorSnapshots={combat.SnapshotActors().Count}");

            liveImmediateDump = StateDump(rt);
            liveImmediateDigest = Digest(liveImmediateDump);
            GD.Print($"R55 2-5 live after hammer: tick={rt.Tick} battle={rt.BattleTick} alive={rt.AliveEnemyZombieCount} killed={rt.WhackKilledCount} helmetHits={rt.WhackHelmetHitCount} lootDrops={rt.WhackLootDropCount} sunTokens={rt.Suns.Count} events={rt.ActorEvents.Count} rng={rt.Rng.StateHash():X16} actors={combat.SnapshotActors().Count} digest={liveImmediateDigest[..16]}");

            // Snapshot A: same tick as the hammer, so replay ends immediately after re-executing it.
            var capturedA = rt.TryCaptureMidlevelSnapshot(out var snapA0, out var capErrA);
            snapA = snapA0;
            Check("TryCaptureMidlevelSnapshot succeeds at the hammer tick", capturedA && snapA != null, $"err={capErrA} targetTick={snapA?.TargetTick}");
            jsonA = LevelRuntime.SerializeMidlevelSnapshot(snapA!);
            WriteArtifact($"whack25_hammer_snapshot_t{snapA!.TargetTick}.json", jsonA);
            var actA = snapA.Actions.Count == 1 ? snapA.Actions[0] : null;
            Check("2-5 midlevel snapshot v1 now contains the hammer action (kind, AtTick=click tick, exact X/Y, list order)",
                snapA.Version == LevelMidlevelSnapshot.CurrentVersion && snapA.Version == 1 && snapA.LevelId == "2-5" && snapA.Seed == 20261213 &&
                snapA.TargetTick == clickTick && snapA.Phase == "Battle" && snapA.Actions.Count == 1 && actA != null && actA.Kind == "hammer" &&
                actA.AtTick == clickTick && actA.X == point.X && actA.Y == point.Y,
                $"version={snapA.Version} targetTick={snapA.TargetTick} actions=[{string.Join(",", snapA.Actions.Select(a => a.Kind + "@" + a.AtTick + "(" + a.X.ToString("R", CultureInfo.InvariantCulture) + "," + a.Y.ToString("R", CultureInfo.InvariantCulture) + ")"))}] level={snapA.LevelId}");
            Check("snapshot JSON stores the generic hammer action literally", jsonA.Contains("\"Kind\":\"hammer\"", StringComparison.Ordinal) && jsonA.Contains("\"Version\":1", StringComparison.Ordinal));
            Check("capture itself does not alter RNG or board state", Digest(StateDump(rt)) == liveImmediateDigest && rt.Rng.StateHash() == rngAfterClick);

            // Uninterrupted reference continuation from just after the click.
            refStates.Add((rt.Tick, liveImmediateDigest, liveImmediateDump));
            for (var i = 1; i <= ContinueTicks; i++)
            {
                rt.Step();
                var dump = StateDump(rt);
                refStates.Add((rt.Tick, Digest(dump), dump));
                if (i == 1)
                {
                    Check("the pending DieWithLoot corpse is removed on the next bridge tick (absent from snapshots, no living zombie)",
                        combat.SnapshotActors().All(s => s.Handle != zombie.Handle) && rt.AliveEnemyZombieCount == 0,
                        $"tick={rt.Tick} actors={combat.SnapshotActors().Count} alive={rt.AliveEnemyZombieCount} rising={rt.WhackRisingCount} spawned={rt.WhackSpawnedTotal}");
                }
                if (i == CriticGapTicks)
                {
                    liveRngAtB = rt.Rng.StateHash();
                    var capturedB = rt.TryCaptureMidlevelSnapshot(out var snapB0, out var capErrB);
                    snapB = snapB0;
                    jsonB = LevelRuntime.SerializeMidlevelSnapshot(snapB!);
                    WriteArtifact($"whack25_resume_target_snapshot_t{snapB!.TargetTick}.json", jsonB);
                    var actB = snapB.Actions.Count == 1 ? snapB.Actions[0] : null;
                    Check("snapshot at click tick + 20 still records the hammer and its original tick/point",
                        capturedB && snapB.TargetTick == clickTick + CriticGapTicks && snapB.Actions.Count == 1 && actB != null &&
                        actB.Kind == "hammer" && actB.AtTick == clickTick && actB.X == point.X && actB.Y == point.Y,
                        $"captured={capturedB} err={capErrB} targetTick={snapB?.TargetTick} actions=[{string.Join(",", snapB?.Actions.Select(a => a.Kind + "@" + a.AtTick) ?? Array.Empty<string>())}] rng={liveRngAtB:X16} alive={rt.AliveEnemyZombieCount} killed={rt.WhackKilledCount} lootDrops={rt.WhackLootDropCount} spawnedTotal={rt.WhackSpawnedTotal}");
                    Check("capture at +20 leaves RNG and state untouched", rt.Rng.StateHash() == liveRngAtB && Digest(StateDump(rt)) == refStates[i].Digest);
                }
            }
            var finalRef = refStates[^1];
            GD.Print($"R55 2-5 live reference reached tick={rt.Tick} battle={rt.BattleTick} phase={rt.Phase} alive={rt.AliveEnemyZombieCount} killed={rt.WhackKilledCount} lootDrops={rt.WhackLootDropCount} spawnedTotal={rt.WhackSpawnedTotal} suns={rt.Suns.Count} events={rt.ActorEvents.Count} rng={rt.Rng.StateHash():X16} digest={finalRef.Digest[..16]} states={refStates.Count}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }

        // ------------------------------------------------------------------ replay A (same tick)
        var (levelB, rtB) = await BootAsync("2-5", 15);
        try
        {
            var parsedOkA = LevelRuntime.TryParseMidlevelSnapshot(jsonA, out var parsedA, out var parseErrA);
            Check("hammer snapshot JSON strict-parses back into the same fields",
                parsedOkA && parsedA.LevelId == "2-5" && parsedA.Actions.Count == 1 && parsedA.Actions[0].Kind == "hammer" &&
                parsedA.Actions[0].AtTick == snapA!.Actions[0].AtTick && parsedA.Actions[0].X == snapA.Actions[0].X && parsedA.Actions[0].Y == snapA.Actions[0].Y,
                $"ok={parsedOkA} err={parseErrA}");
            var unknownAccepted = LevelRuntime.TryParseMidlevelSnapshot(jsonA.Replace("\"hammer\"", "\"teleport\""), out _, out var unknownErr);
            Check("validation still rejects an unknown resume action kind",
                !unknownAccepted && unknownErr.Contains("unknown resume action"),
                $"accepted={unknownAccepted} msg={unknownErr}");
            var badX = parsedA.Actions[0].X;
            parsedA.Actions[0].X = float.NaN;
            var nanReplay = rtB.ReplayMidlevelSnapshot(parsedA, out var nanErr);
            parsedA.Actions[0].X = badX;
            Check("validation rejects a hammer action with a non-finite position before replay touches the board",
                !nanReplay && nanErr.Contains("non-finite") && rtB.Tick == 0 && rtB.ResumeActionCount == 0 && rtB.Phase == LevelPhase.Intro,
                $"accepted={nanReplay} err={nanErr} tick={rtB.Tick} actions={rtB.ResumeActionCount} phase={rtB.Phase}");

            var replayedA = rtB.ReplayMidlevelSnapshot(parsedA, out var replayErrA);
            var dumpB = StateDump(rtB);

            GD.Print($"R55 2-5 replayA ok={replayedA} err={replayErrA} tick={rtB.Tick} battle={rtB.BattleTick} alive={rtB.AliveEnemyZombieCount} killed={rtB.WhackKilledCount} swings={rtB.HammerSwingCount} lootDrops={rtB.WhackLootDropCount} suns={rtB.Suns.Count} events={rtB.ActorEvents.Count} rng={rtB.Rng.StateHash():X16} digest={Digest(dumpB)[..16]} recorded={rtB.ResumeActionCount}");
            Check("fresh 2-5 ReplayMidlevelSnapshot(hammer snapshot) succeeds", replayedA && rtB.Tick == clickTick && rtB.Phase == LevelPhase.Battle, $"ok={replayedA} err={replayErrA} tick={rtB.Tick} expectedTick={clickTick}");
            Check("replay rebuilds the hammer kill: alive=0, whackKilled=1, swingCount=1, killed-corpses pending, loot drop count and spawned totals equal live",
                rtB.AliveEnemyZombieCount == 0 && rtB.WhackKilledCount == liveKilledAfter && rtB.HammerSwingCount == liveSwingAfter && rtB.WhackHelmetHitCount == liveHelmetAfter && rtB.WhackLootDropCount == liveLootAfter && rtB.WhackSpawnedTotal == liveSpawnedAfter && rtB.WhackLastHammerOutcome == liveOutcomeAfter && rtB.WhackLastHammerHitHandle > 0 && (rtB.Bridge as IActorCombatBridge)!.SnapshotActors().Any(s => s.IsZombie && !s.IsAlive && s.Handle == rtB.WhackLastHammerHitHandle) && rtB.Tick == clickTick,
                $"live(alive=0 killed={liveKilledAfter} swings={liveSwingAfter} loot={liveLootAfter} spawned={liveSpawnedAfter} hit={zombieHandle} outcome={liveOutcomeAfter}) replay(alive={rtB.AliveEnemyZombieCount} killed={rtB.WhackKilledCount} swings={rtB.HammerSwingCount} loot={rtB.WhackLootDropCount} spawned={rtB.WhackSpawnedTotal} hit={rtB.WhackLastHammerHitHandle} outcome={rtB.WhackLastHammerOutcome} tick={rtB.Tick})");
            Check("replay restores the exact RNGState and next 4 shared draws at the hammer tick", rtB.Rng.StateHash() == rngAfterClick && dumpB == liveImmediateDump, $"rngLive={rngAfterClick:X16} rngReplay={rtB.Rng.StateHash():X16} digestLive={liveImmediateDigest[..16]} digestReplay={Digest(dumpB)[..16]}" + (dumpB == liveImmediateDump ? string.Empty : " diff=" + FirstDiff(liveImmediateDump, dumpB)));
            var sceneB = rtB.Bridge as ActorSceneBridge;
            // Raw handles are process-global and need not equal the live run's handle; identify the
            // replay corpse as the actor the replay's own hammer hit (the dead target handle).
            var corpseB = sceneB?.TryGetActorState(rtB.WhackLastHammerHitHandle);
            var corpseSnapB = (rtB.Bridge as IActorCombatBridge)?.SnapshotActors().FirstOrDefault(s => s.Handle == rtB.WhackLastHammerHitHandle);
            Check("replay restores the hit-tick corpse bit-for-bit (dead actor still present with RemoveRequested/ImmediateBodyRemoval and identical DieWithLoot state)",
                corpseB != null && corpseSnapB.HasValue && corpseSnapB.Value.IsZombie && corpseSnapB.Value.Handle == rtB.WhackLastHammerHitHandle && !corpseSnapB.Value.IsAlive && DumpActorState(corpseB) == liveCorpseDump && rtB.ResumeActionCount == 1,
                $"corpsePresent={corpseB != null} corpseDumpEqual={corpseB != null && DumpActorState(corpseB) == liveCorpseDump} recordedActions={rtB.ResumeActionCount} snapshotActors={(rtB.Bridge as IActorCombatBridge)?.SnapshotActors().Count}");

            var mismatchB = -1;
            var mismatchBDetail = string.Empty;
            for (var i = 1; i <= ContinueTicks; i++)
            {
                rtB.Step();
                var dump = StateDump(rtB);
                if (Digest(dump) != refStates[i].Digest)
                {
                    mismatchB = i;
                    mismatchBDetail = $"step+{i} tick={rtB.Tick} expectedTick={refStates[i].Tick} expectedDigest={refStates[i].Digest[..16]} got={Digest(dump)[..16]} {FirstDiff(refStates[i].Dump, dump)}";
                    break;
                }
            }
            Check("replayed 2-5 continued 1200 ticks is tick-for-tick identical to the uninterrupted run (RNGState+next draws, alive/corpses/actor state, loot suns, ActorEvents, whack counters, graves/cards)",
                mismatchB < 0, mismatchB < 0 ? $"compared={ContinueTicks} finalTick={rtB.Tick} finalDigest={Digest(StateDump(rtB))[..16]} finalRng={rtB.Rng.StateHash():X16} finalSpawned={rtB.WhackSpawnedTotal} finalLootDrops={rtB.WhackLootDropCount} finalSuns={rtB.Suns.Count}" : mismatchBDetail);
        }
        finally
        {
            levelB.QueueFree();
            await NextFrames(2);
        }

        // ------------------------------------------------------------------ replay B (Critic F-01 tick = click + 20)
        var (levelC, rtC) = await BootAsync("2-5", 15);
        try
        {
            var parsedOkB = LevelRuntime.TryParseMidlevelSnapshot(jsonB, out var parsedB, out var parseErrB);
            var replayErrB = string.Empty;
            var replayedB = parsedOkB && rtC.ReplayMidlevelSnapshot(parsedB, out replayErrB);
            var dumpC = StateDump(rtC);
            GD.Print($"R55 2-5 replayB ok={replayedB} err={replayErrB} parseOk={parsedOkB} parseErr={parseErrB} targetTick={parsedB?.TargetTick} tick={rtC.Tick} battle={rtC.BattleTick} alive={rtC.AliveEnemyZombieCount} killed={rtC.WhackKilledCount} swings={rtC.HammerSwingCount} lootDrops={rtC.WhackLootDropCount} suns={rtC.Suns.Count} events={rtC.ActorEvents.Count} rng={rtC.Rng.StateHash():X16} digest={Digest(dumpC)[..16]} recorded={rtC.ResumeActionCount}");
            Check("2-5 snapshot captured 20 ticks after the kill records exactly one generic hammer action at the original click tick and point",
                parsedOkB && parsedB.TargetTick == clickTick + CriticGapTicks && parsedB.Actions.Count == 1 && parsedB.Actions[0].Kind == "hammer" &&
                parsedB.Actions[0].AtTick == clickTick && parsedB.Actions[0].X == snapA!.Actions[0].X && parsedB.Actions[0].Y == snapA.Actions[0].Y && parsedB.LevelId == "2-5",
                $"parsed={parsedOkB} err={parseErrB} targetTick={parsedB?.TargetTick} expectedTarget={clickTick + CriticGapTicks} actions=[{string.Join(",", parsedB?.Actions.Select(a => a.Kind + "@" + a.AtTick) ?? Array.Empty<string>())}]");
            Check("fresh 2-5 ReplayMidlevelSnapshot of the tick+20 snapshot succeeds", replayedB && rtC.Tick == snapB!.TargetTick && rtC.Phase == LevelPhase.Battle, $"ok={replayedB} err={replayErrB} tick={rtC.Tick} expectedTick={snapB?.TargetTick} phase={rtC.Phase}");
            Check("replayed tick+20 board matches uninterrupted: alive=0, whackKilled=1, hammer swing state, loot drop count/suns and every actor/corpse",
                replayedB && rtC.Tick == snapB!.TargetTick && rtC.AliveEnemyZombieCount == 0 && rtC.WhackKilledCount == liveKilledAfter && rtC.HammerSwingCount == liveSwingAfter && rtC.WhackLootDropCount == liveLootAfter && rtC.WhackLastHammerOutcome == liveOutcomeAfter && rtC.WhackLastHammerHitHandle > 0 && dumpC == refStates[CriticGapTicks].Dump && rtC.ResumeActionCount == 1,
                $"replay(alive={rtC.AliveEnemyZombieCount} killed={rtC.WhackKilledCount} swings={rtC.HammerSwingCount} loot={rtC.WhackLootDropCount}/{liveLootAfter} spawned={rtC.WhackSpawnedTotal} tick={rtC.Tick}) expected(alive=0 killed={liveKilledAfter} swings={liveSwingAfter} loot={liveLootAfter}) digestLive={refStates[CriticGapTicks].Digest[..16]} digestReplay={Digest(dumpC)[..16]} actions={rtC.ResumeActionCount}" + (dumpC == refStates[CriticGapTicks].Dump ? string.Empty : " diff=" + FirstDiff(refStates[CriticGapTicks].Dump, dumpC)));
            Check("replayed tick+20 restores the exact RNGState and next 4 shared draws of the uninterrupted run (the DropLootPiece roll re-ran)",
                replayedB && rtC.Rng.StateHash() == liveRngAtB && dumpC == refStates[CriticGapTicks].Dump,
                $"rngUninterrupted={liveRngAtB:X16} rngReplayed={rtC.Rng.StateHash():X16}");
            Check("replayed tick+20 re-emitted the hammer actor events (whack_pow/Died) and has no pending DieWithLoot corpse left",
                replayedB && rtC.ActorEvents.Count(e => e.Kind == "whack_pow") == 1 && rtC.ActorEvents.Count(e => e.Kind == "Died") >= 1 &&
                (rtC.Bridge as IActorCombatBridge)!.SnapshotActors().All(s => s.Handle != zombieHandle),
                $"whackPow={rtC.ActorEvents.Count(e => e.Kind == "whack_pow")} died={rtC.ActorEvents.Count(e => e.Kind == "Died")} eventsTotal={rtC.ActorEvents.Count} corpseStillPresent={(rtC.Bridge as IActorCombatBridge)!.SnapshotActors().Any(s => s.Handle == zombieHandle)}");

            var recaptured = rtC.TryCaptureMidlevelSnapshot(out var snapC, out var recaptureErr);
            if (recaptured) jsonC = LevelRuntime.SerializeMidlevelSnapshot(snapC);
            var actC = snapC?.Actions.Count == 1 ? snapC.Actions[0] : null;
            if (recaptured) WriteArtifact($"whack25_recaptured_after_resume_t{snapC.TargetTick}.json", jsonC);
            Check("recapturing a resumed runtime keeps the hammer action (kind, original AtTick/X/Y) for the next resume",
                recaptured && snapC != null && snapC.TargetTick == snapB!.TargetTick && snapC.Actions.Count == 1 && actC != null && actC.Kind == "hammer" && actC.AtTick == clickTick && actC.X == snapA.Actions[0].X && actC.Y == snapA.Actions[0].Y && rtC.ResumeActionCount == 1,
                $"recaptured={recaptured} err={recaptureErr} targetTick={snapC?.TargetTick} actions=[{string.Join(",", snapC?.Actions.Select(a => a.Kind + "@" + a.AtTick) ?? Array.Empty<string>())}] recorded={rtC.ResumeActionCount}");

            var mismatchC = -1;
            var mismatchCDetail = string.Empty;
            if (replayedB)
            {
                for (var i = CriticGapTicks + 1; i <= ContinueTicks; i++)
                {
                    rtC.Step();
                    var dump = StateDump(rtC);
                    if (Digest(dump) != refStates[i].Digest)
                    {
                        mismatchC = i;
                        mismatchCDetail = $"step+{i} tick={rtC.Tick} expectedTick={refStates[i].Tick} expectedDigest={refStates[i].Digest[..16]} got={Digest(dump)[..16]} {FirstDiff(refStates[i].Dump, dump)}";
                        break;
                    }
                }
            }
            Check("run resumed at the tick+20 snapshot continues tick-for-tick identically to the uninterrupted reference through the end of the 1200-tick window",
                replayedB && mismatchC < 0, replayedB ? (mismatchC < 0 ? $"compared={ContinueTicks - CriticGapTicks} finalTick={rtC.Tick} finalDigest={Digest(StateDump(rtC))[..16]} finalRng={rtC.Rng.StateHash():X16} finalSpawned={rtC.WhackSpawnedTotal} finalLootDrops={rtC.WhackLootDropCount} finalSuns={rtC.Suns.Count}" : mismatchCDetail) : "replay failed");
        }
        finally
        {
            levelC.QueueFree();
            await NextFrames(2);
        }

        // ------------------------------------------------------------------ replay C (snapshot recaptured after a resume)
        if (jsonC.Length > 0)
        {
            var (levelD, rtD) = await BootAsync("2-5", 15);
            try
            {
                var parsedOkC = LevelRuntime.TryParseMidlevelSnapshot(jsonC, out var parsedC, out var parseErrC);
                var replayErrC = string.Empty;
                var replayedC = parsedOkC && rtD.ReplayMidlevelSnapshot(parsedC, out replayErrC);
                var dumpD = StateDump(rtD);
                Check("snapshot recaptured after a resume parses and replays again on a fresh 2-5 runtime to the same tick/state/RNG",
                    replayedC && rtD.Tick == snapB!.TargetTick && dumpD == refStates[CriticGapTicks].Dump && rtD.Rng.StateHash() == liveRngAtB,
                    $"ok={replayedC} err={replayErrC} parseErr={parseErrC} tick={rtD.Tick} digest={Digest(dumpD)[..16]} expectedDigest={refStates[CriticGapTicks].Digest[..16]} rng={rtD.Rng.StateHash():X16} expectedRng={liveRngAtB:X16}");
                var mismatchD = -1;
                var mismatchDDetail = string.Empty;
                if (replayedC)
                {
                    for (var i = CriticGapTicks + 1; i <= ContinueTicks; i++)
                    {
                        rtD.Step();
                        var dump = StateDump(rtD);
                        if (Digest(dump) != refStates[i].Digest)
                        {
                            mismatchD = i;
                            mismatchDDetail = $"step+{i} tick={rtD.Tick} expectedTick={refStates[i].Tick} expectedDigest={refStates[i].Digest[..16]} got={Digest(dump)[..16]} {FirstDiff(refStates[i].Dump, dump)}";
                            break;
                        }
                    }
                }
                Check("second-generation resumed run also continues tick-for-tick identically to the uninterrupted reference",
                    replayedC && mismatchD < 0, replayedC ? (mismatchD < 0 ? $"compared={ContinueTicks - CriticGapTicks} finalTick={rtD.Tick} finalDigest={Digest(StateDump(rtD))[..16]}" : mismatchDDetail) : "replay failed");
            }
            finally
            {
                levelD.QueueFree();
                await NextFrames(2);
            }
        }
        else
        {
            Check("snapshot recaptured after a resume parses and replays again on a fresh 2-5 runtime to the same tick/state/RNG", false, "recapture artifact missing");
        }
    }


    /// <summary>
    /// Real 2-5 play with many GUI hammer clicks until the DieWithLoot -> DropLootPiece whack branch
    /// actually produces the 3-coin sun burst. The snapshot then contains an ordered multi-tick
    /// hammer click log (helmet hits and kills in the same tick included), live uncollected loot
    /// suns and loot RNG draws. Replays it on a fresh scene and continues both runs tick by tick.
    /// </summary>
    private async Task RunLootScenarioAsync()
    {
        var clickLog = new List<(int Tick, float X, float Y)>();
        var refStates = new List<(int Tick, string Digest, string Dump)>();
        var json = string.Empty;
        var liveDump = string.Empty;
        var liveDigest = string.Empty;
        var liveRngAtCapture = 0UL;
        var liveSwing = -1;
        var liveKilled = -1;
        var liveHelmet = -1;
        var liveLoot = -1;
        var liveSpawned = -1;
        var liveAlive = -1;
        var liveSuns = -1;
        var captureTick = -1;
        var maxSameTick = 0;

        var (level, rt) = await BootAsync("2-5", 15);
        try
        {
            AdvanceToBattle(rt);
            var cfg = rt.Plan.WhackAZombie ?? throw new InvalidOperationException("no whack config");
            var combat = rt.Bridge as IActorCombatBridge ?? throw new InvalidOperationException("no combat bridge");
            var guard = 0;
            while (rt.WhackLootDropCount == 0 && rt.Phase == LevelPhase.Battle && guard++ < 20000)
            {
                if (rt.WhackRisingCount > 0 || rt.AliveEnemyZombieCount == 0)
                {
                    rt.Step();
                    continue;
                }
                var alive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).OrderBy(s => s.Row).ThenBy(s => s.Handle).ToList();
                foreach (var target in alive)
                {
                    if (rt.WhackLootDropCount > 0) break;
                    var safety = 0;
                    while (safety++ < 6)
                    {
                        var current = combat.SnapshotActors().FirstOrDefault(s => s.Handle == target.Handle);
                        if (!current.IsAlive) break;
                        var point = BodyPoint(current, cfg);
                        // r66: generic loot may leave real money coins / whack suns on the lawn.
                        // Clicking those is a pickup (recorded as coin/sun actions), not a hammer
                        // swing. Isolate the legacy hammer-action replay from those loot pickups;
                        // the first sun burst still breaks the loop with its 3 suns left in place.
                        if (RawField(rt, "_coins") is System.Collections.IList coinLoot) coinLoot.Clear();
                        if (RawField(rt, "_suns") is System.Collections.IList sunLoot) sunLoot.Clear();
                        clickLog.Add((rt.Tick, point.X, point.Y));
                        Click(level, point);
                        if (rt.WhackLootDropCount > 0) break;
                    }
                }
            }
            Check("real 2-5 multi-kill play triggers the DropLootPiece 3-coin sun burst from real GUI hammer clicks",
                rt.WhackLootDropCount > 0 && rt.Suns.Count >= 3 && rt.Suns.Count(s => s.Value == 25 && s.FromCoinMotion) >= 3 && rt.Sun == 0,
                $"guard={guard} tick={rt.Tick} battle={rt.BattleTick} wave={rt.WaveIndex} swings={rt.HammerSwingCount} killed={rt.WhackKilledCount} helmetHits={rt.WhackHelmetHitCount} lootDrops={rt.WhackLootDropCount} suns={rt.Suns.Count} bankSun={rt.Sun} clicks={clickLog.Count}");
            Check("every live GUI click in the loot run was an accepted hammer swing (clicks == swings == recorded actions)",
                clickLog.Count == rt.HammerSwingCount && rt.ResumeActionCount == clickLog.Count && clickLog.Count >= 2,
                $"clicks={clickLog.Count} swings={rt.HammerSwingCount} recorded={rt.ResumeActionCount} kills={rt.WhackKilledCount} helmetHits={rt.WhackHelmetHitCount}");
            var clicksAtDropTick = clickLog.Count(c => c.Tick == rt.Tick);
            // Let the freshly spawned loot suns fly for 15 ticks before capture so their RNG-derived
            // velocity/groundY and motion state are part of the compared board.
            for (var i = 0; i < 15; i++) rt.Step();
            captureTick = rt.Tick;
            liveDump = StateDump(rt);
            liveDigest = Digest(liveDump);
            liveRngAtCapture = rt.Rng.StateHash();
            liveSwing = rt.HammerSwingCount;
            liveKilled = rt.WhackKilledCount;
            liveHelmet = rt.WhackHelmetHitCount;
            liveLoot = rt.WhackLootDropCount;
            liveSpawned = rt.WhackSpawnedTotal;
            liveAlive = rt.AliveEnemyZombieCount;
            liveSuns = rt.Suns.Count;
            var cap = rt.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
            if (cap) json = LevelRuntime.SerializeMidlevelSnapshot(snap);
            WriteArtifact($"whack25_loot_snapshot_t{captureTick}.json", json);
            var actionsMatch = cap && snap.Actions.Count == clickLog.Count && snap.Actions.Select((a, i) =>
                a.Kind == "hammer" && a.AtTick == clickLog[i].Tick && a.X == clickLog[i].X && a.Y == clickLog[i].Y).All(equal => equal);
            maxSameTick = cap ? snap.Actions.GroupBy(a => a.AtTick).Select(g => g.Count()).DefaultIfEmpty(0).Max() : 0;
            Check("loot-run snapshot action stream equals the exact ordered live click log (kind/tick/X/Y for every swing, helmet hits and kills included)",
                cap && actionsMatch && cap && snap.TargetTick == captureTick,
                $"captured={cap} err={capErr} actions={snap?.Actions.Count}/{clickLog.Count} ticks={clickLog.Select(c => c.Tick).Distinct().Count()} maxSameTick={maxSameTick} firstTick={clickLog[0].Tick} lastClickTick={clickLog[^1].Tick} targetTick={snap?.TargetTick}");
            GD.Print($"R55 2-5 loot snapshot: targetTick={captureTick} actions={snap!.Actions.Count} distinctTicks={clickLog.Select(c => c.Tick).Distinct().Count()} maxSameTick={maxSameTick} swings={liveSwing} killed={liveKilled} helmetHits={liveHelmet} lootDrops={liveLoot} suns={liveSuns} spawned={liveSpawned} alive={liveAlive} wave={rt.WaveIndex} rng={liveRngAtCapture:X16} digest={liveDigest[..16]} clicksAtDropTick={clicksAtDropTick}");
            refStates.Add((rt.Tick, liveDigest, liveDump));
            for (var i = 1; i <= ContinueTicks; i++)
            {
                rt.Step();
                var dump = StateDump(rt);
                refStates.Add((rt.Tick, Digest(dump), dump));
            }
            GD.Print($"R55 2-5 loot live reference reached tick={rt.Tick} phase={rt.Phase} alive={rt.AliveEnemyZombieCount} killed={rt.WhackKilledCount} lootDrops={rt.WhackLootDropCount} suns={rt.Suns.Count} spawned={rt.WhackSpawnedTotal} rng={rt.Rng.StateHash():X16} digest={refStates[^1].Digest[..16]}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }

        if (json.Length == 0)
        {
            Check("loot-run snapshot replay", false, "no snapshot captured");
            return;
        }

        var (level2, rt2) = await BootAsync("2-5", 15);
        try
        {
            var parsedOk = LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseErr);
            var replayErr = string.Empty;
            var replayed = parsedOk && rt2.ReplayMidlevelSnapshot(parsed, out replayErr);
            var dump2 = StateDump(rt2);
            var digest2 = Digest(dump2);
            GD.Print($"R55 2-5 loot replay ok={replayed} err={replayErr} tick={rt2.Tick}/{captureTick} alive={rt2.AliveEnemyZombieCount}/{liveAlive} killed={rt2.WhackKilledCount}/{liveKilled} helmetHits={rt2.WhackHelmetHitCount}/{liveHelmet} swings={rt2.HammerSwingCount}/{liveSwing} lootDrops={rt2.WhackLootDropCount}/{liveLoot} suns={rt2.Suns.Count}/{liveSuns} rng={rt2.Rng.StateHash():X16}/{liveRngAtCapture:X16} digest={digest2[..16]}/{liveDigest[..16]} recorded={rt2.ResumeActionCount}/{clickLog.Count}");
            Check("fresh 2-5 ReplayMidlevelSnapshot of the multi-hammer loot snapshot succeeds at the captured tick",
                replayed && rt2.Tick == captureTick && rt2.Phase == LevelPhase.Battle && parsedOk && parsed.Actions.Count == clickLog.Count,
                $"replayed={replayed} err={replayErr} parseOk={parsedOk} parseErr={parseErr} tick={rt2.Tick}/{captureTick} actions={parsed?.Actions.Count}/{clickLog.Count}");
            Check("replayed loot board restores alive/whackKilled/helmetHits/swings/lootDrops and all 3-coin-25 loot suns with identical fields",
                replayed && rt2.AliveEnemyZombieCount == liveAlive && rt2.WhackKilledCount == liveKilled && rt2.WhackHelmetHitCount == liveHelmet && rt2.HammerSwingCount == liveSwing && rt2.WhackLootDropCount == liveLoot && rt2.WhackSpawnedTotal == liveSpawned && rt2.Suns.Count == liveSuns && rt2.Suns.Count(s => s.Value == 25 && s.FromCoinMotion) >= 3 && rt2.ResumeActionCount == clickLog.Count,
                $"replay(alive={rt2.AliveEnemyZombieCount} killed={rt2.WhackKilledCount} helmetHits={rt2.WhackHelmetHitCount} swings={rt2.HammerSwingCount} lootDrops={rt2.WhackLootDropCount} suns={rt2.Suns.Count} recorded={rt2.ResumeActionCount}) live(alive={liveAlive} killed={liveKilled} helmetHits={liveHelmet} swings={liveSwing} lootDrops={liveLoot} suns={liveSuns} recorded={clickLog.Count})");
            Check("replayed multi-hammer loot run restores the identical RNGState and full board digest at capture (sun velocities/targets, actor state, events)",
                replayed && rt2.Rng.StateHash() == liveRngAtCapture && dump2 == liveDump,
                $"rngLive={liveRngAtCapture:X16} rngReplay={rt2.Rng.StateHash():X16} digestLive={liveDigest[..16]} digestReplay={digest2[..16]}" + (dump2 == liveDump ? string.Empty : " diff=" + FirstDiff(liveDump, dump2)));
            var replayedActionsMatch = replayed && rt2.ResumeActionCount == clickLog.Count &&
                parsed!.Actions.Select((a, i) => a.Kind == "hammer" && a.AtTick == clickLog[i].Tick && a.X == clickLog[i].X && a.Y == clickLog[i].Y).All(equal => equal);
            Check("resumed runtime keeps the whole ordered hammer action list (including same-tick helmet-hit sequences)",
                replayedActionsMatch, $"recorded={rt2.ResumeActionCount}/{clickLog.Count} maxSameTick={maxSameTick}");
            var mismatch = -1;
            var mismatchDetail = string.Empty;
            if (replayed)
            {
                for (var i = 1; i <= ContinueTicks; i++)
                {
                    rt2.Step();
                    var dump = StateDump(rt2);
                    if (Digest(dump) != refStates[i].Digest)
                    {
                        mismatch = i;
                        mismatchDetail = $"step+{i} tick={rt2.Tick} expectedTick={refStates[i].Tick} expectedDigest={refStates[i].Digest[..16]} got={Digest(dump)[..16]} {FirstDiff(refStates[i].Dump, dump)}";
                        break;
                    }
                }
            }
            Check("multi-hammer loot run resumed then continued 1200 ticks is tick-for-tick identical to the uninterrupted run (RNG, loot suns, actors/corpses, events, counters)",
                replayed && mismatch < 0, replayed ? (mismatch < 0 ? $"compared={ContinueTicks} finalTick={rt2.Tick} finalDigest={Digest(StateDump(rt2))[..16]} finalRng={rt2.Rng.StateHash():X16}" : mismatchDetail) : "replay failed");
        }
        finally
        {
            level2.QueueFree();
            await NextFrames(2);
        }
    }


    /// <summary>
    /// Misses are accepted swings too (they return false but consume the swing clock and the
    /// shared swing-cue RNG). Real 2-5 GUI clicks on an empty board at Battle start record two
    /// same-tick hammer actions in click order; replay must restore them and continue identically.
    /// </summary>
    private async Task RunMissScenarioAsync()
    {
        var missLog = new List<(int Tick, float X, float Y)>();
        var refStates = new List<(int Tick, string Digest, string Dump)>();
        var json = string.Empty;
        var liveDump = string.Empty;
        var liveDigest = string.Empty;
        var liveRng = 0UL;
        var captureTick = -1;
        var (level, rt) = await BootAsync("2-5", 15);
        try
        {
            AdvanceToBattle(rt);
            var rngBefore = rt.Rng.StateHash();
            var firstClickTick = rt.Tick;
            var missPoints = new[] { new Vector2(700f, 500f), new Vector2(650f, 450f) };
            foreach (var missPoint in missPoints)
            {
                missLog.Add((rt.Tick, missPoint.X, missPoint.Y));
                Click(level, missPoint);
            }
            Check("two same-tick empty-board GUI clicks on fresh 2-5 are accepted hammer misses (swing clock and shared cue RNG advance, nothing is killed)",
                rt.HammerSwingCount == 2 && rt.WhackLastHammerOutcome == "miss" && rt.WhackKilledCount == 0 && rt.WhackHelmetHitCount == 0 && rt.HammerSwingAge == 0 && rt.AliveEnemyZombieCount == 0 && rt.ResumeActionCount == 2 && rt.Rng.StateHash() != rngBefore,
                $"tick={rt.Tick} swings={rt.HammerSwingCount} outcome={rt.WhackLastHammerOutcome} age={rt.HammerSwingAge} killed={rt.WhackKilledCount} recorded={rt.ResumeActionCount} rng {rngBefore:X16}->{rt.Rng.StateHash():X16}");
            for (var i = 0; i < 10; i++) rt.Step();
            captureTick = rt.Tick;
            liveDump = StateDump(rt);
            liveDigest = Digest(liveDump);
            liveRng = rt.Rng.StateHash();
            var cap = rt.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
            if (cap) json = LevelRuntime.SerializeMidlevelSnapshot(snap);
            WriteArtifact($"whack25_miss_snapshot_t{captureTick}.json", json);
            var missActionsOk = cap && snap.Actions.Count == 2 && snap.Actions.Select((a, i) =>
                a.Kind == "hammer" && a.AtTick == firstClickTick && a.X == missLog[i].X && a.Y == missLog[i].Y).All(equal => equal);
            Check("miss snapshot records both hammer actions at the same click tick in exact click order with exact X/Y",
                missActionsOk && cap && snap.TargetTick == captureTick,
                $"captured={cap} err={capErr} targetTick={snap?.TargetTick} actions=[{string.Join(",", snap?.Actions.Select(a => a.Kind + "@" + a.AtTick + "(" + a.X.ToString("R", CultureInfo.InvariantCulture) + "," + a.Y.ToString("R", CultureInfo.InvariantCulture) + ")") ?? Array.Empty<string>())}]") ;
            refStates.Add((rt.Tick, liveDigest, liveDump));
            for (var i = 1; i <= ContinueTicks; i++)
            {
                rt.Step();
                var dump = StateDump(rt);
                refStates.Add((rt.Tick, Digest(dump), dump));
            }
            GD.Print($"R55 2-5 miss snapshot: targetTick={captureTick} actions={snap!.Actions.Count} rngAtCapture={liveRng:X16} digest={liveDigest[..16]} finalTick={rt.Tick} finalRng={rt.Rng.StateHash():X16} finalDigest={refStates[^1].Digest[..16]}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }

        if (json.Length == 0)
        {
            Check("miss-run snapshot replay", false, "no snapshot captured");
            return;
        }

        var (level2, rt2) = await BootAsync("2-5", 15);
        try
        {
            var parsedOk = LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseErr);
            var replayErr = string.Empty;
            var replayed = parsedOk && rt2.ReplayMidlevelSnapshot(parsed, out replayErr);
            var dump2 = StateDump(rt2);
            var digest2 = Digest(dump2);
            Check("fresh 2-5 replay of the two-miss snapshot succeeds and restores swing count 2, miss outcome, whackKilled 0, RNGState and full board digest",
                replayed && rt2.Tick == captureTick && rt2.HammerSwingCount == 2 && rt2.WhackLastHammerOutcome == "miss" && rt2.WhackKilledCount == 0 && rt2.AliveEnemyZombieCount == 0 && rt2.Rng.StateHash() == liveRng && dump2 == liveDump && rt2.ResumeActionCount == 2,
                $"replayed={replayed} err={replayErr} parseOk={parsedOk} parseErr={parseErr} tick={rt2.Tick}/{captureTick} swings={rt2.HammerSwingCount} outcome={rt2.WhackLastHammerOutcome} killed={rt2.WhackKilledCount} rng={rt2.Rng.StateHash():X16}/{liveRng:X16} digest={digest2[..16]}/{liveDigest[..16]} recorded={rt2.ResumeActionCount}" + (dump2 == liveDump ? string.Empty : " diff=" + FirstDiff(liveDump, dump2)));
            var mismatch = -1;
            var mismatchDetail = string.Empty;
            if (replayed)
            {
                for (var i = 1; i <= ContinueTicks; i++)
                {
                    rt2.Step();
                    var dump = StateDump(rt2);
                    if (Digest(dump) != refStates[i].Digest)
                    {
                        mismatch = i;
                        mismatchDetail = $"step+{i} tick={rt2.Tick} expectedTick={refStates[i].Tick} expectedDigest={refStates[i].Digest[..16]} got={Digest(dump)[..16]} {FirstDiff(refStates[i].Dump, dump)}";
                        break;
                    }
                }
            }
            Check("two same-tick miss swings resumed then continued 1200 ticks is tick-for-tick identical to the uninterrupted run",
                replayed && mismatch < 0, replayed ? (mismatch < 0 ? $"compared={ContinueTicks} finalTick={rt2.Tick} finalDigest={Digest(StateDump(rt2))[..16]} finalRng={rt2.Rng.StateHash():X16}" : mismatchDetail) : "replay failed");
        }
        finally
        {
            level2.QueueFree();
            await NextFrames(2);
        }
    }

    private static int AdvanceWithChooser(LevelRuntime runtime, out bool chooserUsed)
    {
        chooserUsed = false;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 30000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var pool = runtime.ChooserPoolSeedIds;
                var required = Math.Min(Math.Max(1, runtime.ChooserRequiredCount), pool.Count);
                if (required <= 0) throw new InvalidOperationException("chooser had no selectable cards");
                runtime.ConfirmChooser(pool.Take(required).ToList());
                chooserUsed = true;
                continue;
            }
            runtime.Step();
        }
        return guard;
    }

    private async Task RunOtherModeAsync()
    {
        // Schema-level: the generic action list accepts one or several hammer swings on any tick.
        var synthetic = new LevelMidlevelSnapshot
        {
            Version = LevelMidlevelSnapshot.CurrentVersion,
            LevelId = "2-5", Seed = 20261213, TargetTick = 12, TimelineTick = 9050, BattleTick = 2, Phase = "Battle",
            Actions = new List<LevelResumeAction>
            {
                new() { AtTick = 3, Kind = "hammer", X = 123.5f, Y = -45.25f },
                new() { AtTick = 11, Kind = "hammer", X = 400f, Y = 300f },
                new() { AtTick = 11, Kind = "hammer", X = 401f, Y = 300f },
            },
        };
        var syntheticJson = LevelRuntime.SerializeMidlevelSnapshot(synthetic);
        var synOk = LevelRuntime.TryParseMidlevelSnapshot(syntheticJson, out var synParsed, out var synErr);
        Check("snapshot v1 is unchanged and accepts hammer actions on several ticks plus several same-tick swings in list order with exact coordinates",
            LevelMidlevelSnapshot.CurrentVersion == 1 && synOk && synParsed.Version == 1 && synParsed.Actions.Count == 3 &&
            string.Join(",", synParsed.Actions.Select(a => a.Kind + "@" + a.AtTick)) == "hammer@3,hammer@11,hammer@11" &&
            synParsed.Actions[0].X == 123.5f && synParsed.Actions[0].Y == -45.25f && synParsed.Actions[1].X == 400f && synParsed.Actions[2].X == 401f,
            $"ok={synOk} err={synErr} kinds=[{string.Join(",", synParsed?.Actions.Select(a => a.Kind + "@" + a.AtTick) ?? Array.Empty<string>())}] json={syntheticJson}");

        // A real ordinary day level snapshot must keep working without any hammer data.
        const string otherLevel = "1-1";
        var (level, rt) = await BootAsync(otherLevel, 1);
        var json = string.Empty;
        var liveDump = string.Empty;
        var targetTick = -1;
        var actionsCount = -1;
        try
        {
            var guard = AdvanceWithChooser(rt, out var chooserUsed);
            Check("ordinary 1-1 still boots through its normal flow to Battle and is not whack mode",
                rt.Phase == LevelPhase.Battle && !rt.WhackAZombieActive && rt.BattleCards.Count > 0,
                $"guard={guard} chooserUsed={chooserUsed} tick={rt.Tick} sun={rt.Sun} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId + ":" + c.Cost))}] whack={rt.WhackAZombieActive}");
            var slot = -1;
            for (var i = 0; i < rt.BattleCards.Count; i++)
            {
                var card = rt.BattleCards[i];
                if (card.Active && card.Ready && card.Cost <= rt.Sun) { slot = i; break; }
            }
            var selected = slot >= 0 && rt.SelectBattleCard(slot);
            var planted = false;
            if (selected)
            {
                foreach (var cell in new (int Col, int Row)[] { (2, 2), (3, 2), (2, 1), (1, 2), (4, 2), (3, 1) })
                {
                    if (rt.TryPlantSelected(cell.Col, cell.Row)) { planted = true; break; }
                }
            }
            Check("ordinary 1-1 accepts a classic select + plant input pair", selected && planted, $"slot={slot} selected={selected} planted={planted} sun={rt.Sun} plants={rt.PlantsPlaced}");
            for (var i = 0; i < 30; i++) rt.Step();
            liveDump = StateDump(rt);
            var cap = rt.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
            if (cap)
            {
                json = LevelRuntime.SerializeMidlevelSnapshot(snap);
                targetTick = snap.TargetTick;
                actionsCount = snap.Actions.Count;
                WriteArtifact("normal_1_1_snapshot_without_hammer.json", json);
                GD.Print($"R55 other-mode 1-1 snapshot captured targetTick={snap.TargetTick} actions=[{string.Join(",", snap.Actions.Select(a => a.Kind + "@" + a.AtTick))}] jsonBytes={json.Length}");
                Check("ordinary 1-1 snapshot keeps version 1 and classic actions only (chooser/select/plant, no hammer field is introduced)",
                    snap.Version == 1 && snap.LevelId == "1-1" && snap.Actions.Count >= 2 && snap.Actions.All(a => a.Kind is "chooser" or "select" or "plant" or "skipintro") && snap.Actions.Any(a => a.Kind == "select") && snap.Actions.Any(a => a.Kind == "plant") && !json.Contains("hammer", StringComparison.Ordinal),
                    $"version={snap.Version} level={snap.LevelId} actions=[{string.Join(",", snap.Actions.Select(a => a.Kind + "@" + a.AtTick))}] hasHammer={json.Contains("hammer", StringComparison.Ordinal)}");
            }
            else
            {
                Check("ordinary 1-1 snapshot capture succeeds", false, $"err={capErr}");
            }
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }

        if (json.Length > 0)
        {
            var (level2, rt2) = await BootAsync(otherLevel, 1);
            try
            {
                var parsedOk = LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseErr);
                var replayErr = string.Empty;
                var replayedOk = parsedOk && rt2.ReplayMidlevelSnapshot(parsed, out replayErr);
                var dump2 = StateDump(rt2);
                Check("ordinary snapshot without any hammer data still parses and replays to the identical state/RNG/actions on a fresh 1-1 scene",
                    parsedOk && replayedOk && rt2.Tick == targetTick && rt2.ResumeActionCount == actionsCount && dump2 == liveDump,
                    $"parseOk={parsedOk} err={parseErr} replayOk={replayedOk} replayErr={replayErr} tick={rt2.Tick}/{targetTick} recorded={rt2.ResumeActionCount}/{actionsCount} digestSame={dump2 == liveDump}" + (dump2 == liveDump ? string.Empty : " diff=" + FirstDiff(liveDump, dump2)));
            }
            finally
            {
                level2.QueueFree();
                await NextFrames(2);
            }
        }
    }
}
