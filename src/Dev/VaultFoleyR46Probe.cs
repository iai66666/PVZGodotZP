using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r46 / R45A-02 real-runtime probe: drives LevelRuntime + ActorSceneBridge + LevelAudioBridge
/// + AudioDirector (real Foley bank, real OGG streams, shared board Mt19937) through a live
/// Z_05 pole-vaulter jump over a real P_04 Wall-nut target.
///   single:     anim_jump timed cue 0.2 -> grassstep at VaultElapsedTicks 36,
///               0.4 -> polevault at 72; exact RandFloat(2)/Rand(1) + RandFloat(5)/Rand(1)
///               four shared tokens before the landing PickRandomSpeed/Rand(2); bank types
///               0x4A/0x4E each start one real voice; no cues at other vault ticks.
///   repeated:   two successive vaults in one runtime each emit both cues, accepted.
///   queued:     two Z_05 spawned same tick at same X; both vaults emit two cues each and
///               the per-type 10-update guard admits one candidate per type when their
///               triggers are <10 updates apart (second still draws wrapper pitch).
/// </summary>
public partial class VaultFoleyR46Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "VAULTFOLEY46 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private sealed class Rig
    {
        public required LevelRuntime R;
        public required ActorSceneBridge B;
        public required LevelAudioBridge A;
        public required Node2D Layer;
    }

    private static LevelDefinition VaultLevel(string id) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1, Id = id, Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 5000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag }; AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed,
            playerName: "VaultFoleyR46", deferStartupAudio: false,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 3000) runtime.Step();
        if (runtime.Phase != LevelPhase.Battle) throw new Exception("rig did not reach Battle: " + runtime.Phase);
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }

    private static float RowY => BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;

    private static ActorSceneHandle SpawnWallNut(Rig rig) =>
        rig.B.Spawn(new ActorSpawnRequest("P_04", 500f, RowY, 0, false, false, string.Empty, Array.Empty<string>()));

    private static ActorSceneHandle SpawnVaulter(Rig rig, float x) =>
        rig.B.Spawn(new ActorSpawnRequest("Z_05", x, RowY, 0, true, false, string.Empty, Array.Empty<string>()));

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var director = AudioDirector.Instance;
            Check("AudioDirector autoload present", director is not null);
            if (director is not null)
            {
                foreach (var (cue, file, type, range) in new[]
                         {
                             ("grassstep", "grassstep.ogg", 0x4A, 2f),
                             ("polevault", "polevault.ogg", 0x4E, 5f),
                         })
                {
                    var spec = FoleyCueTable.Get(cue);
                    var path = director.ResolveSfxPath(file);
                    Check($"row {cue}: type 0x{type:X2}, PitchRange {range}, one candidate {file}, asset resolvable",
                        spec.FoleyType == type && spec.PitchRange == range && spec.VariantCount == 1 &&
                        spec.Candidates[0] == file && spec.PitchBeforeCore && !spec.Loop && !spec.OneAtATime &&
                        !string.IsNullOrEmpty(path) && File.Exists(path),
                        $"type=0x{spec.FoleyType:X2} range={spec.PitchRange} candidates=[{string.Join(",", spec.Candidates)}] path={path}");
                }
                RunSingleVault(assets, data, director);
                RunRepeatedVaults(assets, data, director);
                RunQueuedVaulters(assets, data, director);
            }
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("VAULTFOLEY46 EXCEPTION " + ex);
        }
        GD.Print($"VAULTFOLEY46 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunSingleVault(LevelAssets assets, GameData data, AudioDirector director)
    {
        var rig = Make(assets, data, VaultLevel("r46-vault-single"), 20261216u, "R46VaultSingle");
        var vault = ActorCatalog.LoadEmbedded().Get("Z_05").Vault!;
        var nut = SpawnWallNut(rig);
        Check("single: real P_04 Wall-nut target spawned in same row", nut.Id != 0, $"nutHandle={nut.Id} rowY={RowY:F1}");
        var beforeSpawnCues = rig.A.CueLog.Count;
        var handle = SpawnVaulter(rig, 560f);
        var state = rig.B.TryGetActorState(handle.Id);
        if (state is null) { Check("single: Z_05 actor state exists", false); return; }
        var approach = 0;
        while (state.Phase == ActorPhase.Walking && approach++ < 300) rig.R.Step();
        Check("single: real Z_05 reaches Vaulting (elapsed 0)",
            state.Phase == ActorPhase.Vaulting && state.VaultElapsedTicks == 0 && approach < 300,
            $"approach={approach} tick={rig.R.Tick} phase={state.Phase} elapsed={state.VaultElapsedTicks} x={state.X:F2}");
        if (state.Phase != ActorPhase.Vaulting) { rig.Layer.QueueFree(); return; }

        var vaultStart = rig.R.Tick;
        var startHash = rig.R.Rng.StateHash();
        var reference = rig.R.Rng.Clone();
        var grassPitch = (float)(reference.NextUInt31() / 2147483647.0 * 2.0);
        _ = reference.NextBelow(1); // accepted candidate draw: grassstep candidate 0
        var afterGrass = reference.Clone();
        var polePitch = (float)(reference.NextUInt31() / 2147483647.0 * 5.0);
        _ = reference.NextBelow(1); // accepted candidate draw: polevault candidate 0
        var afterPole = reference.Clone();

        var newGrassOk = false; var newPoleOk = false; var strayCues = 0; var rngMismatch = 0;
        var detailGrass = ""; var detailPole = ""; var firstRngMismatch = "";
        for (var elapsed = 1; elapsed <= 179; elapsed++)
        {
            var cueBase = rig.A.CueLog.Count;
            var stepStartHash = rig.R.Rng.StateHash();
            rig.R.Step();
            var newCues = rig.A.CueLog.Skip(cueBase).ToList();
            if (elapsed == 36)
            {
                var ok = newCues.Count == 1 && newCues[0] == "grassstep" && director.LastFoleyCue == "grassstep" &&
                         director.LastFoleyStarted && !director.LastFoleyReused && director.LastFoleyPitchDrawn &&
                         director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 &&
                         director.LastFoleyFile == "grassstep.ogg" && director.LastFoleyUpdateCount == rig.R.Tick &&
                         director.LastFoleyRngHashBefore == stepStartHash && director.LastFoleyRngHashAfter == afterGrass.StateHash() &&
                         MathF.Abs(director.LastFoleyPitchSemitones - grassPitch) < 1e-4f;
                newGrassOk = ok;
                detailGrass = $"elapsed={elapsed} cues=[{string.Join(",", newCues)}] pitch={director.LastFoleyPitchSemitones:F4}/{grassPitch:F4} file={director.LastFoleyFile} started={director.LastFoleyStarted} variant={director.LastFoleyVariantDrawn}/{director.LastFoleyVariant} update={director.LastFoleyUpdateCount}/{rig.R.Tick}";
                // Bank voice actually created for type 0x4A with the original OGG stream and pitch.
                if (rig.A.FoleyBank is not null && rig.A.FoleyBank.TryGetPool(0x4A, out var gp))
                {
                    var voice = gp.Voices.FirstOrDefault();
                    var voiceOk = voice is not null && voice.Stream is not null && MathF.Abs(voice.VolumeDb) < 1e-4f &&
                                  MathF.Abs(voice.PitchScale - FoleyRules.PitchScale(grassPitch)) < 1e-4f && voice.Playing;
                    newGrassOk &= voiceOk && gp.Starts.Count == 1 && gp.Starts[0] == rig.R.Tick;
                    detailGrass += $" bankVoices={gp.Voices.Count} starts=[{string.Join(",", gp.Starts)}] stream={(voice?.Stream is not null)} playing={voice?.Playing} volDb={voice?.VolumeDb:F1} scale={voice?.PitchScale:F4}/{FoleyRules.PitchScale(grassPitch):F4}";
                }
                else newGrassOk = false;
            }
            else if (elapsed == 72)
            {
                var ok = newCues.Count == 1 && newCues[0] == "polevault" && director.LastFoleyCue == "polevault" &&
                         director.LastFoleyStarted && !director.LastFoleyReused && director.LastFoleyPitchDrawn &&
                         director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 &&
                         director.LastFoleyFile == "polevault.ogg" && director.LastFoleyUpdateCount == rig.R.Tick &&
                         director.LastFoleyRngHashBefore == afterGrass.StateHash() && director.LastFoleyRngHashAfter == afterPole.StateHash() &&
                         MathF.Abs(director.LastFoleyPitchSemitones - polePitch) < 1e-4f;
                newPoleOk = ok;
                detailPole = $"elapsed={elapsed} cues=[{string.Join(",", newCues)}] pitch={director.LastFoleyPitchSemitones:F4}/{polePitch:F4} file={director.LastFoleyFile} started={director.LastFoleyStarted} variant={director.LastFoleyVariantDrawn}/{director.LastFoleyVariant} update={director.LastFoleyUpdateCount}/{rig.R.Tick}";
                if (rig.A.FoleyBank is not null && rig.A.FoleyBank.TryGetPool(0x4E, out var pp))
                {
                    var voice = pp.Voices.FirstOrDefault();
                    var voiceOk = voice is not null && voice.Stream is not null && MathF.Abs(voice.VolumeDb) < 1e-4f &&
                                  MathF.Abs(voice.PitchScale - FoleyRules.PitchScale(polePitch)) < 1e-4f && voice.Playing;
                    newPoleOk &= voiceOk && pp.Starts.Count == 1 && pp.Starts[0] == rig.R.Tick;
                    detailPole += $" bankVoices={pp.Voices.Count} starts=[{string.Join(",", pp.Starts)}] stream={(voice?.Stream is not null)} playing={voice?.Playing} volDb={voice?.VolumeDb:F1} scale={voice?.PitchScale:F4}/{FoleyRules.PitchScale(polePitch):F4}";
                }
                else newPoleOk = false;
            }
            else if (newCues.Count != 0) strayCues++;

            var expectedHash = elapsed < 36 ? startHash : elapsed < 72 ? afterGrass.StateHash() : afterPole.StateHash();
            if (rig.R.Rng.StateHash() != expectedHash)
            {
                rngMismatch++;
                if (firstRngMismatch.Length == 0)
                    firstRngMismatch = $"elapsed={elapsed} tick={rig.R.Tick} got={rig.R.Rng.StateHash()} expected={expectedHash} cues=[{string.Join(",", newCues)}]";
            }
            if (state.VaultElapsedTicks != elapsed || state.Phase != ActorPhase.Vaulting) { strayCues++; }
        }

        Check("single: grassstep at VaultElapsedTicks=36 via real bridge/bank: RandFloat(2.0)+Rand(1), real grassstep.ogg voice at 0 dB, wrapper pitch exact",
            newGrassOk, detailGrass);
        Check("single: polevault at VaultElapsedTicks=72 via real bridge/bank: RandFloat(5.0)+Rand(1), real polevault.ogg voice at 0 dB, wrapper pitch exact",
            newPoleOk, detailPole);
        Check("single: no other cue emitted on any other vault tick (179 IN_VAULT updates)",
            strayCues == 0, $"stray={strayCues}");
        Check("single: board RNG consumes exactly the 4 timed-event draws before landing (2 before tick36, 2 more at tick72); no draws on other ticks",
            rngMismatch == 0, rngMismatch == 0 ? $"vaultStartTick={vaultStart} startHash={startHash} afterPole={afterPole.StateHash()}" : firstRngMismatch);

        var observedCues = rig.A.CueLog.Skip(beforeSpawnCues).ToList();
        Check("single: full CueLog has exactly grassstep then polevault at board ticks vaultStart+36 / vaultStart+72",
            observedCues.SequenceEqual(new[] { "grassstep", "polevault" }),
            $"cues=[{string.Join(",", observedCues)}] vaultStart={vaultStart} expectTicks={vaultStart + 36},{vaultStart + 72}");

        // Landing tick: no extra cue; post-vault PickRandomSpeed then Rand(2) follow the four Foley draws.
        var cuesBeforeLanding = rig.A.CueLog.Count;
        var postSpeed = vault.PostVaultSpeedMin + (float)reference.NextFloatRange(vault.PostVaultSpeedMax - vault.PostVaultSpeedMin);
        _ = reference.NextBelow(2); // anim_walk2 absent, the original still consumes Rand(2)
        var afterLanding = reference.Clone();
        rig.R.Step();
        Check("single: landing tick 180 adds no cue; PickRandomSpeed+Rand(2) come after the 4 Foley draws (exact final RNG)",
            state.Vaulted && state.Phase == ActorPhase.Walking && rig.A.CueLog.Count == cuesBeforeLanding &&
            MathF.Abs(state.Speed - postSpeed) < 1e-6f && rig.R.Rng.StateHash() == afterLanding.StateHash(),
            $"vaulted={state.Vaulted} phase={state.Phase} speed={state.Speed:F6}/{postSpeed:F6} rng={rig.R.Rng.StateHash()}/{afterLanding.StateHash()} cuesDelta={rig.A.CueLog.Count - cuesBeforeLanding}");
        GD.Print($"VAULTFOLEY46 SINGLE seed=20261216 vaultStartTick={vaultStart} cues=[{string.Join(",", observedCues)}] ticks=[{vaultStart + 36},{vaultStart + 72}] grassPitch={grassPitch:F5} polePitch={polePitch:F5} hashBefore={startHash} hashAfterVault={afterPole.StateHash()}");
        rig.Layer.QueueFree();
    }

    private void RunRepeatedVaults(LevelAssets assets, GameData data, AudioDirector director)
    {
        var rig = Make(assets, data, VaultLevel("r46-vault-repeated"), 424242u, "R46VaultRepeated");
        var nut = SpawnWallNut(rig);
        var ok = nut.Id != 0; var detail = new List<string>();
        var lastGrassTick = -1; var lastPoleTick = -1;
        for (var round = 1; round <= 2; round++)
        {
            var beforeCues = rig.A.CueLog.Count;
            var handle = SpawnVaulter(rig, 560f);
            var state = rig.B.TryGetActorState(handle.Id);
            if (state is null) { ok = false; detail.Add($"r{round}:nostate"); break; }
            var approach = 0;
            while (state.Phase == ActorPhase.Walking && approach++ < 300) rig.R.Step();
            if (state.Phase != ActorPhase.Vaulting) { ok = false; detail.Add($"r{round}:no-vault:{state.Phase}"); break; }
            var startTick = rig.R.Tick;
            var recorded = new List<(string Cue, int Tick, bool Started, bool Pitch, bool Variant, float PitchValue, string File)>();
            for (var elapsed = 1; elapsed <= 180; elapsed++)
            {
                var cb = rig.A.CueLog.Count;
                rig.R.Step();
                var nc = rig.A.CueLog.Skip(cb).ToList();
                if (nc.Count == 1 && (nc[0] == "grassstep" || nc[0] == "polevault"))
                    recorded.Add((nc[0], rig.R.Tick, director.LastFoleyStarted, director.LastFoleyPitchDrawn,
                        director.LastFoleyVariantDrawn, director.LastFoleyPitchSemitones, director.LastFoleyFile));
                else if (nc.Count > 0)
                    recorded.Add((string.Join("+", nc), rig.R.Tick, false, false, false, 0f, string.Empty));
            }
            var roundOk = state.Vaulted && state.Phase == ActorPhase.Walking &&
                          recorded.Count == 2 &&
                          recorded[0].Cue == "grassstep" && recorded[0].Tick == startTick + 36 &&
                          recorded[1].Cue == "polevault" && recorded[1].Tick == startTick + 72 &&
                          recorded.All(r => r.Started && r.Pitch && r.Variant &&
                              (r.Cue == "grassstep" ? r.File == "grassstep.ogg" && r.PitchValue >= 0f && r.PitchValue <= 2f : r.Cue == "polevault" && r.File == "polevault.ogg" && r.PitchValue >= 0f && r.PitchValue <= 5f));
            ok &= roundOk;
            if (recorded.Count == 2)
            {
                lastGrassTick = recorded[0].Tick;
                lastPoleTick = recorded[1].Tick;
            }
            detail.Add($"r{round}:start={startTick} cues=[{string.Join(",", recorded.Select(r => r.Cue + "@" + r.Tick + ":" + r.Started + "/" + r.Variant))}] vaulted={state.Vaulted}");
            // Isolate the next round from this actor's later ambient groans while keeping
            // the same runtime and its per-type Foley bank (guard starts remain).
            rig.B.Remove(handle);
        }
        Check("repeated: two successive vaults in one real runtime each emit accepted grassstep@+36 and polevault@+72 (4 cues, 4 accepted candidates)",
            ok, string.Join(" | ", detail));
        var bank = rig.A.FoleyBank;
        var startsOk = bank is not null && bank.TryGetPool(0x4A, out var gp) && bank.TryGetPool(0x4E, out var pp) &&
                       gp.Starts.Count >= 1 && pp.Starts.Count >= 1 &&
                       gp.Starts[^1] == lastGrassTick && pp.Starts[^1] == lastPoleTick &&
                       gp.Voices.Any(v => v.Stream is not null) && pp.Voices.Any(v => v.Stream is not null);
        // Starts are per-slot current start times (a finished voice's slot is reused), so the
        // first vault's starts may be overwritten; its acceptance is asserted from the real
        // director.LastFoley* fields above. The final vault's starts must remain current.
        Check("repeated: same runtime Foley bank holds real streams and current per-type starts from the final vault",
            startsOk, bank is not null && bank.TryGetPool(0x4A, out var gp2) && bank.TryGetPool(0x4E, out var pp2) ?
                $"grassStarts=[{string.Join(",", gp2.Starts)}] poleStarts=[{string.Join(",", pp2.Starts)}] expectedLast=[{lastGrassTick},{lastPoleTick}]" : "no bank");
        rig.Layer.QueueFree();
    }

    private void RunQueuedVaulters(LevelAssets assets, GameData data, AudioDirector director)
    {
        var rig = Make(assets, data, VaultLevel("r46-vault-queued"), 20261216u, "R46VaultQueued");
        var nut = SpawnWallNut(rig);
        var beforeCues = rig.A.CueLog.Count;
        var hA = SpawnVaulter(rig, 560f);
        var hB = SpawnVaulter(rig, 560f);
        var a = rig.B.TryGetActorState(hA.Id);
        var b = rig.B.TryGetActorState(hB.Id);
        if (a is null || b is null) { Check("queued: two Z_05 actor states exist", false); return; }
        var trigA = -1; var trigB = -1;
        var guard = 0;
        while (!(a.Vaulted && b.Vaulted) && guard++ < 600)
        {
            rig.R.Step();
            if (trigA < 0 && a.Phase == ActorPhase.Vaulting) trigA = rig.R.Tick;
            if (trigB < 0 && b.Phase == ActorPhase.Vaulting) trigB = rig.R.Tick;
        }
        var delta = Math.Abs(trigB - trigA);
        var cues = rig.A.CueLog.Skip(beforeCues).Where(c => c == "grassstep" || c == "polevault").ToList();
        var bank = rig.A.FoleyBank;
        AudioDirector.FoleyPool? gp = null; AudioDirector.FoleyPool? pp = null;
        var hasPools = bank is not null && bank.TryGetPool(0x4A, out gp) && bank.TryGetPool(0x4E, out pp);
        var grassStarts = hasPools ? gp!.Starts.ToList() : new List<int>();
        var poleStarts = hasPools ? pp!.Starts.ToList() : new List<int>();
        var expectAccepted = delta < 10 ? 1 : 2; // trigger delta == event delta for both types
        var grassExpectedTicks = new[] { trigA + 36, trigB + 36 }.Distinct().OrderBy(t => t).ToList();
        var poleExpectedTicks = new[] { trigA + 72, trigB + 72 }.Distinct().OrderBy(t => t).ToList();
        var ok = a.Vaulted && b.Vaulted && trigA > 0 && trigB > 0 &&
                 cues.Count(c => c == "grassstep") == 2 && cues.Count(c => c == "polevault") == 2 &&
                 cues.Take(2).All(c => c == "grassstep") && cues.Skip(2).All(c => c == "polevault") &&
                 hasPools && grassStarts.Count == expectAccepted && poleStarts.Count == expectAccepted &&
                 grassStarts.SequenceEqual(grassExpectedTicks.Take(expectAccepted)) &&
                 poleStarts.SequenceEqual(poleExpectedTicks.Take(expectAccepted));
        Check("queued: two same-tick Z_05 vaulters both reach Vaulted; 2 grassstep + 2 polevault cues at trigger+36/+72; guard admits expected candidates per type",
            ok,
            $"trigA={trigA} trigB={trigB} delta={delta} vaulted={a.Vaulted}/{b.Vaulted} cues=[{string.Join(",", cues)}] grassStarts=[{string.Join(",", grassStarts)}] poleStarts=[{string.Join(",", poleStarts)}] expectAccepted={expectAccepted} rng={rig.R.Rng.StateHash()}");
        var tokens = 4 + grassStarts.Count + poleStarts.Count; // pitch float per cue request + accepted Rand(1)
        GD.Print($"VAULTFOLEY46 QUEUED seed=20261216 trigA={trigA} trigB={trigB} delta={delta} cues=[{string.Join(",", cues)}] accepted={grassStarts.Count + poleStarts.Count} wrapperPitches=4 timedFoleyTokenDraws={tokens}");
        rig.Layer.QueueFree();
    }
}
