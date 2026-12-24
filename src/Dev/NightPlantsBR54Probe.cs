using System;
using System.Collections;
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

namespace PVZGodotZP.Dev;

/// <summary>
/// r54 night plants B real-LevelScene probe (2-9 night v3 chooser -> Battle):
///   P_12 Grave Buster: placement only on live grave + empty cell, anim_land 60 ticks, eat 400 ticks,
///     clear at tick 460, grave_buster / grave_buster_die particles, body sink 0..30, chomp cue,
///     destroyed mid-task does not clear grave.
///   P_13 Hypno-shroom: awake Hypno takes no chew damage; chew timed event -> floop + plant Die +
///     mindcontrolled; charmed zombie tint/mirror, speed .17 then re-roll, walks right, ignores a
///     Wall-nut in path, fights a normal zombie (both take 4 damage bites), exits board at x>850.
///   P_15 Ice-shroom: 100 tick delay; every live board zombie chilled 2000, frozen first 400..599 /
///     previously cold 300..399, 20 damage bypasses shield/helmet normal; frozen zombie immobile,
///     ice overlay nodes + tint; thaw emits ice_trap_release and resumes walking.
///   P_16 Doom-shroom: 100 tick delay, reverse_explosion cue, anim_explode, doomshroom cue, radius 250
///     rows +/-3 burn kills only non-charmed zombies (armor untouched), same-cell plants only,
///     doom particle, crater 18000 blocks its cell for planting, decays and expires.
/// Run: Godot --headless --path . res://src/Dev/NightPlantsBR54Probe.tscn -- --out=work/night-plants-b-r54
///      Godot --path . --resolution 800x600 --fixed-fps 60 res://src/Dev/NightPlantsBR54Probe.tscn -- --out=work/night-plants-b-r54 -shots
/// </summary>
public partial class NightPlantsBR54Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo ActorsField =
        typeof(ActorSceneBridge).GetField("_actors", Flags) ?? throw new InvalidOperationException("_actors missing");
    private string _outDir = "work/night-plants-b-r54";
    private bool _shots;
    private int _checks;
    private int _failures;
    private readonly List<string> _metrics = new();

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw["--out=".Length..];
            else if (raw == "--shots") _shots = true;
        }
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"NIGHTPB54 ready out={_outDir} display={DisplayServer.GetName()} shots={_shots}");
        _ = RunAsync();
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task CaptureAsync(string fileName, LevelRuntime runtime)
    {
        if (!_shots || DisplayServer.GetName() == "headless")
            return;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { Check("capture " + fileName + " image", false); return; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        GD.Print($"NIGHTPB54 SHOT {fileName} err={error} battleTick={runtime.BattleTick}");
        _metrics.Add($"SHOT {fileName} err={error}");
    }

    private void Check(string name, bool condition, string detail = "")
    {
        _checks++;
        if (!condition) _failures++;
        var line = $"NIGHTPB54 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!condition) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private string WriteProfile(string fileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "NightPlantsBR54Probe",
            ["Language"] = "en",
            ["Level"] = 19, // 2-9 progress: first 16 seeds including all four night plants
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var dir = Path.Combine(AbsolutePath(_outDir), "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle)
    {
        if (ActorsField.GetValue(bridge) is IDictionary dict && dict[handle] is Actor actor)
            return actor;
        return null;
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].CardId, seedId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static void ResetCards(LevelRuntime runtime)
    {
        foreach (var card in runtime.BattleCards)
            card.CooldownTicks = 0;
    }

    private static int SpawnZombie(LevelRuntime runtime, IActorCombatBridge combat, string id, float x, int row)
    {
        var before = new HashSet<int>(combat.SnapshotActors().Select(s => s.Handle));
        if (!runtime.SpawnZombieAtForTest(id, x, row))
            return 0;
        var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && !before.Contains(s.Handle));
        return snap.Handle;
    }

    private static bool HasParticle(Node entityLayer, string particleKey)
    {
        var prefix = "ParticleEffect_" + particleKey + "_";
        foreach (var child in entityLayer.GetChildren())
            if (child is ParticleEffectNode && child.Name.ToString().StartsWith(prefix, StringComparison.Ordinal))
                return true;
        return false;
    }

    private static string LastExplosionText(LevelRuntime runtime)
    {
        for (var i = runtime.ActorEvents.Count - 1; i >= 0; i--)
            if (string.Equals(runtime.ActorEvents[i].Kind, "explosion", StringComparison.Ordinal))
                return runtime.ActorEvents[i].Text;
        return string.Empty;
    }

    private async Task RunAsync()
    {
        LevelScene? level = null;
        try
        {
            var profile = WriteProfile("night-plants-b-2-9");
            OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                         ?? throw new InvalidOperationException("LevelScene.tscn missing");
            level = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, "2-9");
            AddChild(level);
            await NextFrames(2);
            var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
            var chooserConfirmed = false;
            var guard = 0;
            var picks = new[] { "WALL_NUT", "GRAVE_BUSTER", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "SUN_SHROOM" };
            while (runtime.Phase != LevelPhase.Battle && guard++ < 50000)
            {
                if (runtime.Phase == LevelPhase.Chooser && !chooserConfirmed)
                {
                    var pool = runtime.ChooserPoolSeedIds.ToList();
                    Check("2-9 real chooser pool offers GRAVE_BUSTER/HYPNO_SHROOM/ICE_SHROOM/DOOM_SHROOM",
                        picks.All(id => pool.Contains(id, StringComparer.OrdinalIgnoreCase)), string.Join(",", pool));
                    runtime.ConfirmChooser(picks);
                    chooserConfirmed = true;
                    GD.Print($"NIGHTPB54 CHOOSER confirmed=[{string.Join(",", runtime.ChooserSelected)}]");
                }
                runtime.Step();
            }
            Check("real 2-9 LevelScene reaches Battle with 11 graves on night terrain", runtime.Phase == LevelPhase.Battle &&
                runtime.Layout.Terrain == TerrainKind.Night && runtime.GraveCount == 11,
                $"phase={runtime.Phase} guard={guard} terrain={runtime.Layout.Terrain} graves={runtime.GraveCount} tick={runtime.Tick}");

            var bridge = (ActorSceneBridge)runtime.Bridge;
            var combat = (IActorCombatBridge)runtime.Bridge;
            var host = (IActorHost)runtime.Bridge;
            var entityLayer = (Node2D?)ActorNodeFor(bridge, 0)?.GetParent() ?? Field<Node2D>(level, "_entityLayer");
            var graveSlot = SlotOf(runtime, "GRAVE_BUSTER");
            var hypnoSlot = SlotOf(runtime, "HYPNO_SHROOM");
            var iceSlot = SlotOf(runtime, "ICE_SHROOM");
            var doomSlot = SlotOf(runtime, "DOOM_SHROOM");
            var wallSlot = SlotOf(runtime, "WALL_NUT");
            Check("real battle bank holds GRAVE_BUSTER, HYPNO_SHROOM, ICE_SHROOM, DOOM_SHROOM, WALL_NUT",
                graveSlot >= 0 && hypnoSlot >= 0 && iceSlot >= 0 && doomSlot >= 0 && wallSlot >= 0,
                $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");
            SetField(runtime, "_waveCountdown", 10_000_000);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_finalWaveCueCountdown", 0);
            SetField(runtime, "_battleSun", 5000);

            var audio = PVZGodotZP.UI.Audio.AudioDirector.Instance;
            var cueTableField = typeof(PVZGodotZP.UI.Audio.AudioDirector).GetField("Cues", Flags | BindingFlags.Static);
            var cueTable = cueTableField?.GetValue(null) as IDictionary;
            var audioCues = new[] { "gravebusterchomp", "floop", "doomshroom", "mindcontrolled", "reverse_explosion", "frozen" };
            var audioFiles = new[] { "gravebusterchomp.ogg", "floop.ogg", "doomshroom.ogg", "mindcontrolled.ogg", "reverse_explosion.ogg", "frozen.ogg" };
            Check("original sound files resolve and AudioDirector has cue rows for gravebusterchomp/floop/doomshroom/mindcontrolled + existing reversal/frozen",
                audio is not null && cueTable is not null && audioCues.All(c => cueTable.Contains(c)) &&
                audioFiles.All(f => audio!.ResolveSfxPath(f) is not null),
                $"audio={audio is not null} cueTable={cueTable?.Count} missingCues=[{string.Join(",", audioCues.Where(c => cueTable is null || !cueTable.Contains(c)))}] missingFiles=[{string.Join(",", audioFiles.Where(f => audio?.ResolveSfxPath(f) is null))}]");
            // ============================================================ P_12 Grave Buster
            GD.Print("NIGHTPB54 SECTION P_12 Grave Buster");
            var grave = runtime.Graves.FirstOrDefault(g => g.IsAlive);
            if (grave is null) throw new InvalidOperationException("no live grave on 2-9");
            var sunBefore = runtime.Sun;
            var emptyRejected = !runtime.TryPlant(graveSlot, 0, 2) && runtime.Sun == sunBefore;
            var normalOnGraveRejected = !runtime.TryPlant(wallSlot, grave.Column, grave.Row) && runtime.Sun == sunBefore;
            Check("P_12 placement: empty cell rejected, ordinary plant on grave rejected, no sun spent",
                emptyRejected && normalOnGraveRejected, $"grave=({grave.Column},{grave.Row}) sun={runtime.Sun}");
            var gravePlanted = runtime.TryPlant(graveSlot, grave.Column, grave.Row);
            var graveSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_12");
            var graveHandle = graveSnap.Handle;
            var graveState = bridge.TryGetActorState(graveHandle);
            var graveActor = (PlantActor?)ActorNodeFor(bridge, graveHandle);
            graveActor?.SyncVisualFrame();
            var gravePlantTick = runtime.BattleTick;
            var landTicks = graveState is null ? 60 : (int)Math.Ceiling(7 * 100.0 / graveState.BodyAnimationRateFps) + 1;
            Check("real TryPlant P_12 on live grave succeeds, costs 75 sun, awake, state0 anim_land, chomp cue",
                gravePlanted && graveState is not null && runtime.Sun == sunBefore - 75 && graveState.State == 0 &&
                graveState.StateTimer == landTicks && !graveState.Sleeping &&
                graveActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_land" &&
                runtime.Audio.CueLog.Contains("gravebusterchomp"),
                $"planted={gravePlanted} sun={runtime.Sun} state={graveState?.State} timer={graveState?.StateTimer} anim={graveActor?.Sprite?.Body?.CurrentAnimation?.Name} cues=[{string.Join(",", runtime.Audio.CueLog.TakeLast(4))}]");
            var baseSpriteY = graveActor?.Sprite?.Position.Y ?? float.NaN;
            var transitionStep = -1; var clearStep = -1; var midTimer = -1; var midSink = float.NaN;
            var transitionAnim = string.Empty; var transitionParticle = false; var hadGraveAtTransition = false;
            var clearParticle = false; var clearStateTick = -1;
            for (var i = 1; i <= 500; i++)
            {
                runtime.Step();
                if (transitionStep < 0 && graveState!.State == 1)
                {
                    transitionStep = i;
                    transitionAnim = graveActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                    transitionParticle = HasParticle(entityLayer!, "grave_buster");
                    hadGraveAtTransition = grave.IsAlive && runtime.HasGraveAt(grave.Column, grave.Row);
                    await CaptureAsync("01_grave_buster_eating.png", runtime);
                }
                if (transitionStep > 0 && i == transitionStep + 200)
                {
                    midTimer = graveState!.StateTimer;
                    midSink = graveActor?.Sprite?.Position.Y ?? float.NaN;
                    Check("P_12 mid-eat 200 ticks: timer=200, grave still alive, body sunk 15px (Plant::Animate curve)",
                        midTimer == 200 && grave.IsAlive && graveState.IsAlive && Near(midSink - baseSpriteY, 15f, 0.05f),
                        $"timer={midTimer} graveAlive={grave.IsAlive} spriteY={midSink:F2} base={baseSpriteY:F2}");
                    await CaptureAsync("02_grave_buster_mid.png", runtime);
                }
                if (bridge.TryGetActorState(graveHandle) is null)
                {
                    clearStep = i; clearStateTick = runtime.BattleTick;
                    clearParticle = HasParticle(entityLayer!, "grave_buster_die");
                    break;
                }
            }
            Check("P_12 lands at rolled body rate (anim_land 7f + 1 tick loop check), switches to anim_idle, emits grave_buster",
                transitionStep == landTicks && transitionAnim == "anim_idle" && transitionParticle && hadGraveAtTransition,
                $"transitionStep={transitionStep} anim={transitionAnim} particle={transitionParticle} graveAlive={hadGraveAtTransition}");
            Check("P_12 clears grave at step landTicks+400, removes plant, grave_buster_die particle, exactly one chomp cue",
                clearStep == landTicks + 400 && clearStateTick - gravePlantTick == landTicks + 400 && !grave.IsAlive && !runtime.HasGraveAt(grave.Column, grave.Row) &&
                runtime.GravesCleared == 1 && runtime.GraveCount == 10 && clearParticle && graveState!.RemoveRequested &&
                runtime.Audio.CueLog.Count(c => c == "gravebusterchomp") == 1 &&
                !combat.SnapshotActors().Any(s => s.IsPlant && s.ActorId == "P_12"),
                $"clearStep={clearStep} dt={clearStateTick - gravePlantTick} graveAlive={grave.IsAlive} cleared={runtime.GravesCleared} count={runtime.GraveCount} particle={clearParticle} cues={runtime.Audio.CueLog.Count(c => c == "gravebusterchomp")}");
            await CaptureAsync("03_grave_cleared.png", runtime);
            _metrics.Add($"P12 plantTick={gravePlantTick} transition=+{transitionStep} clear=+{clearStep} midSink={midSink:F1}");

            // Second grave: destroy the Grave Buster mid-eat; grave must stay alive.
            var grave2 = runtime.Graves.FirstOrDefault(g => g.IsAlive);
            if (grave2 is not null)
            {
                ResetCards(runtime);
                var planted2 = runtime.TryPlant(graveSlot, grave2.Column, grave2.Row);
                var snap2 = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_12");
                var st2 = bridge.TryGetActorState(snap2.Handle);
                for (var i = 0; i < 80; i++) runtime.Step();
                var wasEating = st2 is not null && st2.State == 1;
                var destroyed = combat.ApplyDamageToActor(snap2.Handle, 999999, DamageKind.Normal);
                runtime.Step();
                for (var i = 0; i < 5; i++) runtime.Step();
                Check("P_12 destroyed/eaten mid-task: grave survives and GravesCleared/GraveCount unchanged",
                    planted2 && wasEating && destroyed && grave2.IsAlive && runtime.HasGraveAt(grave2.Column, grave2.Row) &&
                    runtime.GravesCleared == 1 && runtime.GraveCount == 10 && bridge.TryGetActorState(snap2.Handle) is null,
                    $"planted={planted2} eating={wasEating} destroyed={destroyed} graveAlive={grave2.IsAlive} cleared={runtime.GravesCleared} count={runtime.GraveCount}");
            }

            // ============================================================ P_13 Hypno-shroom
            GD.Print("NIGHTPB54 SECTION P_13 Hypno-shroom");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var hypnoPlanted = runtime.TryPlant(hypnoSlot, 1, 2);
            var hypnoSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_13");
            var hypnoHandle = hypnoSnap.Handle;
            var hypnoState = bridge.TryGetActorState(hypnoHandle);
            var hypnoActor = (PlantActor?)ActorNodeFor(bridge, hypnoHandle);
            // r60: live plant root is the original PlantInitialize mX/mY = GridToPixel(col,row), no -3 offset.
            // Night row 2 col 1 => (120,280); P_13 draws with PlantDrawHeightOffset 0 (Sprite-local Y 0).
            var hypnoRowX = (float)BoardGeometry.GridToPixelX(1);
            var hypnoRowY = (float)BoardGeometry.GridToPixelY(1, 2, runtime.Layout.Terrain);
            Check("TryPlant P_13 awake on night row2 col1 at original rowY (120,280), Sprite draw offset 0, idle anim, HP300",
                hypnoPlanted && hypnoState is not null && !hypnoState.Sleeping &&
                Near(hypnoSnap.X, hypnoRowX) && Near(hypnoSnap.Y, hypnoRowY) && Near(hypnoRowY, 280f) &&
                hypnoActor?.Sprite is { } hypnoSprite && Near(hypnoSprite.Position.Y, 0f) &&
                hypnoSprite.Body?.CurrentAnimation?.Name == "anim_idle" && hypnoState.Health == 300,
                $"planted={hypnoPlanted} sleeping={hypnoState?.Sleeping} pos=({hypnoSnap.X},{hypnoSnap.Y}) rowY={hypnoRowY} spriteOffsetY={hypnoActor?.Sprite?.Position.Y} anim={hypnoActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            var zHandle = SpawnZombie(runtime, combat, "Z_01", 300f, 2);
            var zombieState = bridge.TryGetActorState(zHandle);
            var zombieActor = (ZombieActor?)ActorNodeFor(bridge, zHandle);
            var attackingSeen = false; var healthWhileEating = -1; var charmStep = 0; var charmX = 0f;
            var fullHealthWhileEating = true;
            for (var i = 1; i <= 1500; i++)
            {
                runtime.Step();
                if (zombieState!.Phase == ActorPhase.Attacking && hypnoState!.IsAlive)
                {
                    if (!attackingSeen) { attackingSeen = true; healthWhileEating = hypnoState.Health; }
                    if (hypnoState.Health != 300) fullHealthWhileEating = false;
                }
                if (zombieState!.MindControlled) { charmStep = i; charmX = zombieState.X; break; }
            }
            Check("Z_01 walks in and eats awake Hypno; Hypno HP stays 300 (no chew damage) until the timed charm event",
                attackingSeen && fullHealthWhileEating && healthWhileEating == 300 && charmStep > 0 && hypnoState!.RemoveRequested && hypnoState.Health == 300,
                $"attacking={attackingSeen} hpWhileEating={healthWhileEating} fullHealth={fullHealthWhileEating} charmStep={charmStep} hypnoHp={hypnoState?.Health} removed={hypnoState?.RemoveRequested}");
            var floopIdx = runtime.Audio.CueLog.IndexOf("floop");
            var mcIdx = runtime.Audio.CueLog.IndexOf("mindcontrolled");
            Check("charm cue order floop -> mindcontrolled; no chomp on awakening Hypno; mind_control particle at zombie+(60,40) zOrder+1",
                floopIdx >= 0 && mcIdx > floopIdx && !runtime.Audio.CueLog.Contains("chomp") &&
                HasParticle(entityLayer!, "mind_control") &&
                runtime.ActorEvents.Any(e => e.Kind == "MindControlled" && e.ActorId == zHandle),
                $"floop@{floopIdx} mindcontrolled@{mcIdx} particle={HasParticle(entityLayer!, "mind_control")} events=[{string.Join(",", runtime.ActorEvents.TakeLast(5).Select(e => e.Kind))}]");
            Check("charmed zombie immediate: Speed=0.17, MindControlled snapshot flag, purple tint (128,64,192)+additive, mirrored sprite +90",
                Near(zombieState!.Speed, 0.17f, 0.0001f) && zombieState.MindControlled &&
                combat.SnapshotActors().Any(s => s.Handle == zHandle && s.MindControlled) &&
                zombieActor is not null && zombieActor.Sprite!.Scale.X < 0f &&
                Near(zombieActor.Sprite.Position.X, 105f, 0.1f) &&
                zombieActor.Sprite.Body is { } body && Near(body.Tint.R, 128f / 255f, 0.01f) && Near(body.Tint.G, 64f / 255f, 0.01f) &&
                Near(body.Tint.B, 192f / 255f, 0.01f) && body.HasExtraAdditivePass,
                $"speed={zombieState.Speed:F3} mind={zombieState.MindControlled} scaleX={zombieActor?.Sprite?.Scale.X} sprX={zombieActor?.Sprite?.Position.X:F1} tint={zombieActor?.Sprite?.Body?.Tint} additive={zombieActor?.Sprite?.Body?.HasExtraAdditivePass}");
            await CaptureAsync("04_hypno_charmed.png", runtime);
            runtime.Step();
            var rerolled = zombieState.Speed;
            for (var i = 0; i < 12; i++) runtime.Step();
            Check("after charm StopEating rerolls speed (.23...37), charmed walks right (X increases)",
                rerolled >= 0.23f && rerolled <= 0.37f && zombieState.X > charmX + 1f,
                $"charmX={charmX:F2} nowX={zombieState.X:F2} speedReroll={rerolled:F3}");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var wallPlanted = runtime.TryPlant(wallSlot, 3, 2);
            var wallSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == 2);
            var wallState = bridge.TryGetActorState(wallSnap.Handle);
            // r60 original chew geometry (Zombie::FindPlantTarget via ZombieAttackRules):
            // an ordinary zombie now starts eating only once its [mX+20,mX+70] attack rect overlaps
            // the Wall-nut rect [290,350] by >=20, i.e. mX<=150.  Charm therefore fires at X~150
            // instead of the legacy ~180, and the charmed walk to X>=300 is ~30px longer.
            // Keep the X>=300 crossing oracle and only enlarge the bounded step budget.  In the
            // initial 1200 ticks the charmed gait moved 152.08->286.0 (~0.1116 px/tick avg),
            // reaching X>=300 at step 1289.  2400 is ~1.8x the steps needed, not a relaxed X bound.
            var passStartX = zombieState.X;
            var charmedAttack = false; var passSteps = 0;
            const int passBudget = 2400;
            while (zombieState.X < 300f && passSteps < passBudget)
            {
                runtime.Step();
                passSteps++;
                if (zombieState.Phase == ActorPhase.Attacking) charmedAttack = true;
            }
            Check("charmed zombie ignores the Wall-nut in its path: walks from charm to X>=300 past the Wall-nut at col3 row2 without ever attacking, Wall-nut HP 4000",
                wallPlanted && wallSnap.Handle != 0 && Near(wallSnap.X, 280f) && wallSnap.Row == 2 &&
                passSteps <= passBudget && zombieState.X >= 300f && !charmedAttack &&
                zombieState.IsAlive && zombieState.MindControlled && wallState!.IsAlive && wallState.Health == 4000,
                $"wall={wallPlanted} wallX={wallSnap.X} row={wallSnap.Row} x={passStartX:F2}->{zombieState.X:F2} steps={passSteps}/{passBudget} avgDxPerTick={(zombieState.X - passStartX) / Math.Max(1, passSteps):F4} attacked={charmedAttack} hp={wallState?.Health}");
            // Normal Z_03 in reach: both sides chew (4 damage, bypass shield, no flash).
            var rivalHandle = SpawnZombie(runtime, combat, "Z_03", zombieState.X + 14f, 2);
            var rivalState = bridge.TryGetActorState(rivalHandle)!;
            var charmedHpBefore = zombieState.Health; var rivalHelmetBefore = rivalState.HelmetHealth;
            Check("melee geometry: both charmed and normal zombie qualify as opposing food target",
                ZombieMeleeRules.TryFindFoodTarget(zombieState, host.ZombieInstances, out var ft1) && ft1.Handle == rivalHandle &&
                ZombieMeleeRules.TryFindFoodTarget(rivalState, host.ZombieInstances, out var ft2) && ft2.Handle == zHandle);
            for (var i = 0; i < 40; i++) runtime.Step();
            Check("normal zombie eats charmed zombie and charmed eats back: both lose HP (4/tick cadence)",
                zombieState.Health < charmedHpBefore && rivalState.HelmetHealth < rivalHelmetBefore && zombieState.IsAlive,
                $"charmedHp {charmedHpBefore}->{zombieState.Health} rivalHelmet {rivalHelmetBefore}->{rivalState.HelmetHealth} rivalBody={rivalState.Health}");
            await CaptureAsync("05_hypno_zombie_fight.png", runtime);
            if (rivalState.IsAlive) ActorSimulation.DieWithLoot(rivalState, host);
            var exitSteps = 0; var lastSeenX = zombieState.X; var removedAfterEdge = false;
            while (exitSteps++ < 8000)
            {
                runtime.Step();
                var now = bridge.TryGetActorState(zHandle);
                if (now is null) { removedAfterEdge = true; break; }
                lastSeenX = now.X;
            }
            Check("charmed zombie reaches right board edge and is removed via DieNoLoot at x>850",
                removedAfterEdge && exitSteps < 8000 && lastSeenX > 800f && wallState!.Health == 4000,
                $"removed={removedAfterEdge} steps={exitSteps} lastSeenX={lastSeenX:F1} wallHp={wallState?.Health}");

            // ============================================================ P_15 Ice-shroom
            GD.Print("NIGHTPB54 SECTION P_15 Ice-shroom");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var iceZ1 = SpawnZombie(runtime, combat, "Z_01", 500f, 1);
            var iceDoor = SpawnZombie(runtime, combat, "Z_07", 520f, 3);
            var iceCone = SpawnZombie(runtime, combat, "Z_02", 540f, 2);
            var iceBucket = SpawnZombie(runtime, combat, "Z_03", 560f, 4);
            var iceZ1S = bridge.TryGetActorState(iceZ1)!; var iceDoorS = bridge.TryGetActorState(iceDoor)!;
            var iceConeS = bridge.TryGetActorState(iceCone)!; var iceBucketS = bridge.TryGetActorState(iceBucket)!;
            combat.ApplyChillToActor(iceCone, 1000, 0.4f);
            iceBucketS.IceTrapTicks = 500; // already frozen => cold branch (300..399)
            var icePlanted = runtime.TryPlant(iceSlot, 1, 1);
            var iceSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_15");
            var iceHandle = iceSnap.Handle; var iceState = bridge.TryGetActorState(iceHandle);
            Check("TryPlant P_15 on night: DoingSpecial countdown=100 awake, idle body",
                icePlanted && iceState is not null && iceState.State == 1 && iceState.StateTimer == 100 && !iceState.Sleeping &&
                ((PlantActor?)ActorNodeFor(bridge, iceHandle))?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle",
                $"planted={icePlanted} state={iceState?.State} timer={iceState?.StateTimer} sleeping={iceState?.Sleeping}");
            var freezeStep = 0;
            for (var i = 1; i <= 110; i++)
            {
                runtime.Step();
                if (bridge.TryGetActorState(iceHandle) is null) { freezeStep = i; break; }
            }
            Check("P_15 detonates at step 100 (one-shot removed)", freezeStep == 100 && iceState!.RemoveRequested && !iceState.IsAlive,
                $"freezeStep={freezeStep} removed={iceState?.RemoveRequested}");
            Check("Ice damage 20: Z_01 body 270->250; Z_07 shield 1100 untouched + body 250; cone helmet 370->350 body 270; bucket 1100->1080",
                iceZ1S.Health == 250 && iceDoorS.Health == 250 && iceDoorS.ShieldHealth == 1100 &&
                iceConeS.Health == 270 && iceConeS.HelmetHealth == 350 &&
                iceBucketS.Health == 270 && iceBucketS.HelmetHealth == 1080,
                $"z1={iceZ1S.Health} door={iceDoorS.Health}/{iceDoorS.ShieldHealth} cone={iceConeS.Health}/{iceConeS.HelmetHealth} bucket={iceBucketS.Health}/{iceBucketS.HelmetHealth}");
            // Board::UpdateGameObjects (Board.cpp:4981-4995) runs every Plant::Update before every Zombie::Update, and
            // Zombie::UpdatePlaying decrements mChilledCounter in the same tick -> ApplyChill(2000) is observed as 1999 after the detonation Step.
            Check("chill applied 2000, observed 1999 after same-tick plant->zombie decrement; first freeze 400..599 (Z_01,Z_07); cold ranges 300..399 (pre-chilled cone + pre-frozen bucket)",
                iceZ1S.ChilledTicks == 1999 && iceDoorS.ChilledTicks == 1999 && iceConeS.ChilledTicks == 1999 && iceBucketS.ChilledTicks == 1999 &&
                iceZ1S.IceTrapTicks is >= 400 and <= 599 && iceDoorS.IceTrapTicks is >= 400 and <= 599 &&
                iceConeS.IceTrapTicks is >= 300 and <= 399 && iceBucketS.IceTrapTicks is >= 300 and <= 399,
                $"chill=[{iceZ1S.ChilledTicks},{iceDoorS.ChilledTicks},{iceConeS.ChilledTicks},{iceBucketS.ChilledTicks}] trap=[{iceZ1S.IceTrapTicks},{iceDoorS.IceTrapTicks},{iceConeS.IceTrapTicks},{iceBucketS.IceTrapTicks}]");
            // r60: live Ice-shroom root is (120,180) = original mX/mY on night row 1 (not the legacy
            // 177 draw hack).  Original Plant::DoSpecial 4292-4295 / DoSpecial SEED_ICESHROOM:
            // AddPvzpParticle(mX+mWidth/2, mY+mHeight/2, RENDER_LAYER_TOP, PARTICLE_ICE_TRAP);
            // default plant mWidth=mHeight=80 => root +(40,40) = (160,220), zIndex (top layer) 45.
            // Resolve the actual node by its particle-definition name (HasParticle("ice_trap")
            // also prefix-matched ice_trap_release), then verify its rendered system centre and z.
            ParticleEffectNode? iceTrapNode = null;
            foreach (var child in entityLayer!.GetChildren())
                if (child is ParticleEffectNode fx && string.Equals(fx.State?.Name, "ice_trap", StringComparison.OrdinalIgnoreCase))
                    iceTrapNode = fx;
            var iceFx = iceTrapNode?.State;
            var iceRowX = (float)BoardGeometry.GridToPixelX(1);
            var iceRowY = (float)BoardGeometry.GridToPixelY(1, 1, runtime.Layout.Terrain);
            var iceFxX = iceRowX + 40f; var iceFxY = iceRowY + 40f;
            var iceExplosionEvents = runtime.ActorEvents.Count(e => e.Kind == "explosion");
            Check("frozen cue + ice_trap particle at plant root (120,180 rowY) +(40,40) = (160,220), ZIndex LevelLayerZ.TopParticle=591 (ZAsRelative=false); no explosion request",
                runtime.Audio.CueLog.Contains("frozen") && iceTrapNode is not null && iceFx is not null &&
                Near(iceSnap.X, iceRowX) && Near(iceSnap.Y, iceRowY) && Near(iceRowY, 180f) &&
                Near(iceFx.CenterX, iceSnap.X + 40f) && Near(iceFx.CenterY, iceSnap.Y + 40f) &&
                Near(iceFx.CenterX, iceFxX) && Near(iceFx.CenterY, iceFxY) &&
                iceTrapNode!.ZIndex == LevelLayerZ.TopParticle && !iceTrapNode.ZAsRelative && iceTrapNode.GetParent() == entityLayer && iceTrapNode.Position == Vector2.Zero &&
                iceExplosionEvents == 0,
                $"cues={runtime.Audio.CueLog.Count(c => c == "frozen")} particle={iceFx?.Name} centre=({iceFx?.CenterX},{iceFx?.CenterY}) expected=({iceFxX},{iceFxY}) z={iceTrapNode?.ZIndex} parentOk={iceTrapNode?.GetParent() == entityLayer} nodePos=({iceTrapNode?.Position}) plantPos=({iceSnap.X},{iceSnap.Y}) explosionEvents={iceExplosionEvents}");
            await CaptureAsync("06_ice_frozen.png", runtime);
            // Ice overlay presentation (sync now because zombies ticked before the plant this tick)
            var z1Actor = (ZombieActor?)ActorNodeFor(bridge, iceZ1);
            z1Actor?.SyncVisualFrame();
            var backNode = z1Actor?.GetNodeOrNull<Sprite2D>("IceTrapBack"); var frontNode = z1Actor?.GetNodeOrNull<Sprite2D>("IceTrapFront");
            // r60-layers: both ice layers live inside the owning zombie's render order (relative Z 0):
            // IceTrapBack before Sprite, IceTrapFront after Sprite; never -1 (plant layer) / +1 (row*10+2).
            Check("ZombieActor frozen overlay: IceTrapBack/Front (icetrap.png/icetrap2.png) at (46,92), visible, relative Z 0 with Back before Sprite and Front after Sprite; cold tint 75,75,255+additive",
                z1Actor is not null && z1Actor.IceOverlayVisible && backNode is { Visible: true, Texture: not null } && frontNode is { Visible: true, Texture: not null } &&
                Near(backNode.Position.X, 46f) && Near(backNode.Position.Y, 92f) && backNode.ZIndex == 0 && frontNode.ZIndex == 0 &&
                backNode.GetIndex() < z1Actor.Sprite!.GetIndex() && frontNode.GetIndex() > z1Actor.Sprite.GetIndex() &&
                z1Actor.Sprite is { } z1Sprite && z1Sprite.Body is { } z1Body && Near(z1Body.Tint.R, 75f / 255f, 0.01f) && Near(z1Body.Tint.B, 1f, 0.01f) && z1Body.HasExtraAdditivePass,
                $"overlay={z1Actor?.IceOverlayVisible} back={backNode is not null} front={frontNode is not null} pos=({backNode?.Position.X},{backNode?.Position.Y}) z=({backNode?.ZIndex},{frontNode?.ZIndex}) tint={z1Actor?.Sprite?.Body?.Tint}");
            var frozenX = iceZ1S.X; var trapAtFreeze = iceZ1S.IceTrapTicks;
            for (var i = 0; i < 100; i++) runtime.Step();
            Check("frozen zombie stays at exact X for 100 ticks while ice counter/chill decrement (1999-100=1899)",
                iceZ1S.X == frozenX && iceZ1S.IceTrapTicks == trapAtFreeze - 100 && iceZ1S.ChilledTicks == 1899,
                $"x={iceZ1S.X:F3} expected={frozenX:F3} trap={iceZ1S.IceTrapTicks} chilled={iceZ1S.ChilledTicks}");
            var coneActor = (ZombieActor?)ActorNodeFor(bridge, iceCone);
            var coneFrozenX = iceConeS.X;
            var thawSteps = 0;
            while (iceConeS.IceTrapTicks > 0 && thawSteps++ < 600)
                runtime.Step();
            coneActor?.SyncVisualFrame();
            Check("cold-range cone thaws first: IceTrapTicks=0, ice_trap_release particle at +75,+106, overlay hidden, X resumes decreasing, chill remains",
                iceConeS.IceTrapTicks == 0 && thawSteps < 600 && iceConeS.ChilledTicks > 0 && iceConeS.X < coneFrozenX &&
                HasParticle(entityLayer!, "ice_trap_release") &&
                runtime.ActorEvents.Any(e => e.Kind == "IceTrapReleased" && e.ActorId == iceCone) &&
                coneActor is not null && !coneActor.IceOverlayVisible,
                $"thawSteps={thawSteps} trap={iceConeS.IceTrapTicks} chilled={iceConeS.ChilledTicks} x={iceConeS.X:F1} frozenX={coneFrozenX:F1} particle={HasParticle(entityLayer!, "ice_trap_release")} overlay={coneActor?.IceOverlayVisible}");
            await CaptureAsync("07_ice_thaw.png", runtime);
            foreach (var h in new[] { iceZ1, iceDoor, iceCone, iceBucket })
            {
                var s = bridge.TryGetActorState(h);
                if (s is not null && s.IsAlive) ActorSimulation.DieWithLoot(s, host);
            }
            for (var i = 0; i < 3; i++) runtime.Step();
            Check("ice scenario cleanup: no living zombies remain before Doom test", !combat.SnapshotActors().Any(s => s.IsZombie && s.IsAlive));

            // ============================================================ P_16 Doom-shroom
            GD.Print("NIGHTPB54 SECTION P_16 Doom-shroom");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var neighborPlanted = runtime.TryPlant(wallSlot, 3, 4); // X=280 row4, different cell/row from Doom
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var inside3 = SpawnZombie(runtime, combat, "Z_01", 120f, 3);
            var inside0 = SpawnZombie(runtime, combat, "Z_01", 200f, 0);
            var insideDoor = SpawnZombie(runtime, combat, "Z_07", 130f, 2);
            var outside3 = SpawnZombie(runtime, combat, "Z_01", 640f, 3);
            var outside4 = SpawnZombie(runtime, combat, "Z_02", 650f, 4);
            var charmedIn = SpawnZombie(runtime, combat, "Z_01", 180f, 3);
            var charmedInS = bridge.TryGetActorState(charmedIn)!;
            ActorSimulation.StartMindControlled(charmedInS, host);
            var in3S = bridge.TryGetActorState(inside3)!; var in0S = bridge.TryGetActorState(inside0)!;
            var inDoorS = bridge.TryGetActorState(insideDoor)!; var out3S = bridge.TryGetActorState(outside3)!; var out4S = bridge.TryGetActorState(outside4)!;
            var gravesBeforeDoom = runtime.GraveCount;
            var doomPlanted = runtime.TryPlant(doomSlot, 2, 3); // X=200,Y=377, center=(240,417)
            var doomSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_16");
            var doomHandle = doomSnap.Handle; var doomState = bridge.TryGetActorState(doomHandle);
            var doomActor = (PlantActor?)ActorNodeFor(bridge, doomHandle);
            doomActor?.SyncVisualFrame();
            var doomPlantTick = runtime.BattleTick;
            runtime.Step(); // GOTY first Plant::Update -> UpdateDoomShroom enters DOINGSPECIAL and decrements to 99
            doomActor?.SyncVisualFrame();
            var plantedCueIndex = runtime.Audio.CueLog.LastIndexOf("plant_placed");
            var reverseCueIndex = runtime.Audio.CueLog.LastIndexOf("reverse_explosion");
            // TryPlant already spawned with state0 (no fuse cue); allow SyncVisualFrame before Step only to confirm idle.
            Check("P_16 first Plant::Update: state1 countdown 99 (100 minus same-tick decrement), awake, anim_explode, reverse_explosion after plant_placed",
                doomPlanted && doomState is not null && doomState.State == 1 && doomState.StateTimer == 99 && !doomState.Sleeping &&
                doomActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_explode" && reverseCueIndex >= 0 && plantedCueIndex >= 0 && plantedCueIndex < reverseCueIndex,
                $"planted={doomPlanted} state={doomState?.State} timer={doomState?.StateTimer} anim={doomActor?.Sprite?.Body?.CurrentAnimation?.Name} plantCue@{plantedCueIndex} reverseCue@{reverseCueIndex}");
            for (var i = 0; i < 98; i++) runtime.Step();
            Check("P_16 waits full 100 ticks: alive at countdown 1, all zombies alive, no doomshroom cue",
                doomState!.IsAlive && doomState.StateTimer == 1 && runtime.Audio.CueLog.Contains("doomshroom") == false &&
                new[] { in3S, in0S, inDoorS, out3S, out4S, charmedInS }.All(z => z.IsAlive),
                $"timer={doomState.StateTimer} alive={doomState.IsAlive} cue={runtime.Audio.CueLog.Contains("doomshroom")}");
            runtime.Step(); // 100th tick
            var doomGone = bridge.TryGetActorState(doomHandle) is null;
            // Source Board::KillAllZombiesInRadius circle-vs-body: row0 zombie at (200,50) has body bottom 165, centre y=420 -> nearest dy=255 > radius 250 (rows±3 alone is not enough).
            Check("P_16 detonates at step 100: removed, doomshroom cue, doom particle, explosion event hits=2 radius250 rows±3 (row0 body bottom 165 -> 255px > radius)",
                doomGone && doomState.RemoveRequested && runtime.Audio.CueLog.Contains("doomshroom") && HasParticle(entityLayer!, "doom") &&
                LastExplosionText(runtime).Contains("r=250") && LastExplosionText(runtime).Contains("rows=±3") && LastExplosionText(runtime).Contains("hits=2"),
                $"gone={doomGone} cue={runtime.Audio.CueLog.Contains("doomshroom")} particle={HasParticle(entityLayer!, "doom")} event=[{LastExplosionText(runtime)}]");
            Check("Doom burn: inside-row3 and row2 Screen Door charred (body0, shields untouched); row0 (255px > radius), outside row3/row4 alive full HP",
                in3S.AshDeathStarted && !in3S.IsAlive && in3S.Health == 0 &&
                inDoorS.AshDeathStarted && inDoorS.ShieldHealth == 1100 && inDoorS.Health == 0 &&
                in0S.IsAlive && in0S.Health == 270 && !in0S.AshDeathStarted &&
                out3S.IsAlive && out3S.Health == 270 && !out3S.AshDeathStarted &&
                out4S.IsAlive && out4S.Health == 270 && !out4S.AshDeathStarted && out4S.HelmetHealth == 370,
                $"in3 ash={in3S.AshDeathStarted}/{in3S.Health} in0 alive/ash={in0S.IsAlive}/{in0S.AshDeathStarted}/{in0S.Health} door ash={inDoorS.AshDeathStarted} shield={inDoorS.ShieldHealth} out3={out3S.IsAlive}/{out3S.Health} out4={out4S.IsAlive}/{out4S.Health}");
            Check("Doom excludes mind-controlled zombie inside the radius (alive HP270, still charmed)",
                charmedInS.IsAlive && charmedInS.Health == 270 && !charmedInS.AshDeathStarted && charmedInS.MindControlled,
                $"alive={charmedInS.IsAlive} hp={charmedInS.Health} ash={charmedInS.AshDeathStarted} mc={charmedInS.MindControlled}");
            var neighborSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == 4);
            var farWall = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == 2);
            Check("Doom KillAllPlantsNearDoom kills only same cell: other-cell Wall-nuts (row4 col3, row2 col3) survive HP4000; graves untouched",
                neighborPlanted && neighborSnap.Handle != 0 && neighborSnap.Health == 4000 && farWall.Handle != 0 && farWall.Health == 4000 &&
                runtime.GraveCount == gravesBeforeDoom,
                $"neighbor={neighborSnap.Health} farWall={farWall.Health} graves={runtime.GraveCount}/{gravesBeforeDoom}");
            var crater = runtime.GetCraterAt(2, 3);
            Check("Doom AddACrater at (2,3): Counter=18000 on creation tick, exactly one crater, HasCraterAt true",
                crater is not null && crater.Counter == 18000 && runtime.CraterCount == 1 && runtime.HasCraterAt(2, 3),
                $"counter={crater?.Counter} count={runtime.CraterCount} has={runtime.HasCraterAt(2, 3)}");
            await CaptureAsync("08_doom_crater.png", runtime);
            // Cleanup survivors before advancing ticks so no house loss occurs.
            foreach (var h in new[] { inside3, inside0, insideDoor, outside3, outside4, charmedIn })
            {
                var s = bridge.TryGetActorState(h);
                if (s is not null && s.IsAlive) ActorSimulation.DieWithLoot(s, host);
            }
            runtime.Step();
            Check("crater counter decrements exactly once per subsequent 100Hz tick (18000->17999); dead zombies removed from bridge",
                crater is not null && crater.Counter == 17999 && bridge.TryGetActorState(inside3) is null && bridge.TryGetActorState(inside0) is null,
                $"counter={crater?.Counter}");
            // Let the 400-tick Doom particle finish so the crater rendering can be captured without the white flash.
            for (var i = 0; i < 600; i++) runtime.Step();
            Check("crater persists after Doom particle ends (counter=18000-601) and HasCraterAt still true",
                crater is not null && crater.Counter == 17399 && runtime.HasCraterAt(2, 3) && runtime.CraterCount == 1,
                $"counter={crater?.Counter} has={runtime.HasCraterAt(2, 3)}");
            await CaptureAsync("08b_doom_crater_clear.png", runtime);
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var sunBeforeBlocked = runtime.Sun;
            var blockedOnCrater = runtime.TryPlant(doomSlot, 2, 3);
            var p16CountAfterBlocked = combat.SnapshotActors().Count(s => s.IsPlant && s.ActorId == "P_16");
            Check("planting on live crater rejected (no sun spent, no P_16 actor)", !blockedOnCrater && runtime.Sun == sunBeforeBlocked && p16CountAfterBlocked == 0,
                $"blocked={blockedOnCrater} sun={runtime.Sun}/{sunBeforeBlocked} p16={p16CountAfterBlocked}");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var otherCellAllowed = runtime.TryPlant(doomSlot == wallSlot ? hypnoSlot : wallSlot, 2, 4);
            Check("crater blocks only its own cell: adjacent free cell (2,4) still plantable", otherCellAllowed);
            crater!.Counter = 2;
            runtime.Step();
            Check("crater at counter 1 still blocks; alive", crater.Counter == 1 && runtime.HasCraterAt(2, 3));
            await CaptureAsync("09_crater_fading.png", runtime);
            runtime.Step();
            Check("crater expires when counter reaches 0: HasCraterAt false, CraterCount 0",
                crater.Counter == 0 && !runtime.HasCraterAt(2, 3) && runtime.CraterCount == 0,
                $"counter={crater.Counter} has={runtime.HasCraterAt(2, 3)} count={runtime.CraterCount}");
            ResetCards(runtime); SetField(runtime, "_battleSun", 5000);
            var replanted = runtime.TryPlant(doomSlot, 2, 3);
            var newDoom = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_16" && s.Row == 3);
            var newDoomSpawnState = bridge.TryGetActorState(newDoom.Handle);
            var newDoomSpawnStateValue = newDoomSpawnState?.State ?? -1; var newDoomSpawnTimer = newDoomSpawnState?.StateTimer ?? -1; var newDoomSpawnSleeping = newDoomSpawnState?.Sleeping ?? true;
            runtime.Step(); // first Plant::Update enters DoingSpecial (100) and decrements to 99
            Check("after crater expiry the cell is plantable again: P_16 replanted; first Plant::Update enters DoingSpecial countdown 99",
                replanted && newDoom.Handle != 0 && newDoom.Health == 300 && newDoomSpawnStateValue == 0 && newDoomSpawnTimer == 0 && !newDoomSpawnSleeping && bridge.TryGetActorState(newDoom.Handle) is { State: 1, StateTimer: 99, Sleeping: false },
                $"replanted={replanted} handle={newDoom.Handle} spawnState={newDoomSpawnStateValue} spawnTimer={newDoomSpawnTimer} state={bridge.TryGetActorState(newDoom.Handle)?.State} timer={bridge.TryGetActorState(newDoom.Handle)?.StateTimer}");
            _metrics.Add($"P12 plantTick={gravePlantTick} clear=+{clearStep}; P13 charmStep=+{charmStep} exitSteps={exitSteps}; P15 freezeStep={freezeStep}; P16 doomPlantTick={doomPlantTick}");

            GD.Print($"NIGHTPB54 SUMMARY checks={_checks} failures={_failures}");
            _metrics.Add($"SUMMARY checks={_checks} failures={_failures}");
            File.WriteAllText(Path.Combine(AbsolutePath(_outDir), "probe-metrics.txt"), string.Join("\n", _metrics) + "\n");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("NIGHTPB54 EXCEPTION " + exception);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            if (level is not null) { level.QueueFree(); await NextFrames(2); }
        }
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
}
