using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>v1.2.5 v1125-runtime-state: LevelRuntime full-state selftests (codec V2, real deep
/// runtime capture/restore on the live 1-1 scene state, injected projectiles + particle systems,
/// representative adventure / IZ / SP / survival / minigame levels with NullActorSceneBridge,
/// gzip+base64 path and RNG-next-draw equality). Runs at the end of the clean 1-1 selftest.</summary>
public sealed partial class LevelScene
{
    private void V125FullCheck(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"V125FULL {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private static uint V125RuntimeSeed(LevelRuntime rt) =>
        (uint)(typeof(LevelRuntime).GetField("_seed", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(rt) ?? 0u);

    private LevelRuntime V125CreateRuntime(LevelDefinition definition, LevelPlan plan,
        IActorSceneBridge bridge, uint seed)
    {
        var rt = new LevelRuntime(_data, definition, plan, _assets, _audio, bridge, _entityLayer,
            seed, "Player", deferStartupAudio: true);
        if (bridge is NullActorSceneBridge nullBridge)
            nullBridge.Initialize(_entityLayer, rt);
        return rt;
    }

    private static string V125DriveToBattle(LevelRuntime rt, int battleSteps)
    {
        var guard = 0;
        while (rt.Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant && guard++ < 6000)
        {
            rt.Step();
            if (rt.Phase == LevelPhase.Chooser) break;
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            var need = Math.Max(0, rt.ChooserRequiredCount);
            var picks = new List<string>();
            foreach (var seedId in rt.ChooserPoolSeedIds)
            {
                if (picks.Count >= need) break;
                if (!picks.Contains(seedId, StringComparer.OrdinalIgnoreCase)) picks.Add(seedId);
            }
            rt.ConfirmChooser(picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 6000) rt.Step();
        }
        for (var i = 0; i < battleSteps && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        return $"phase={rt.Phase} tick={rt.Tick} battle={rt.BattleTick}";
    }

    private static string V125Summary(LevelRuntime rt) =>
        $"tick={rt.Tick} timeline={rt.TimelineTick} battle={rt.BattleTick} phase={rt.Phase} sun={rt.Sun} " +
        $"plants={rt.PlantsPlaced} wave={rt.WaveIndex} selected={rt.SelectedCard} cards={rt.BattleCards.Count} " +
        $"projectiles={rt.Projectiles.Count} suns={rt.Suns.Count} coins={rt.Coins.Count}";

    private void RunFullStateV125SelfTests()
    {
        GD.Print("LEVEL FULLSTATE V125 SELFTEST begin");
        RunFullStateV125CodecChecks();
        RunFullStateV125LiveRuntimeChecks();
        RunFullStateV125InjectedEntityChecks();
        RunFullStateV125RepresentativeLevelChecks();
    }

    private static string V125DiffFieldSummary(string jsonA, string jsonB)
    {
        try
        {
            using var docA = System.Text.Json.JsonDocument.Parse(jsonA);
            using var docB = System.Text.Json.JsonDocument.Parse(jsonB);
            if (!docA.RootElement.TryGetProperty("fields", out var fieldsA) ||
                !docB.RootElement.TryGetProperty("fields", out var fieldsB)) return "no-fields";
            var mapB = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in fieldsB.EnumerateObject()) mapB[property.Name] = property.Value.GetRawText();
            var diffs = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in fieldsA.EnumerateObject())
            {
                seen.Add(property.Name);
                var rawA = property.Value.GetRawText();
                if (!mapB.TryGetValue(property.Name, out var rawB)) { diffs.Add(property.Name + ":missingB"); continue; }
                if (!string.Equals(rawA, rawB, StringComparison.Ordinal))
                    diffs.Add(property.Name + ":" + rawA.Length + "/" + rawB.Length);
            }
            foreach (var name in mapB.Keys) if (!seen.Contains(name)) diffs.Add(name + ":missingA");
            return diffs.Count == 0 ? "identical" : string.Join(",", diffs.Take(24));
        }
        catch (Exception exception)
        {
            return "diff-error:" + exception.Message;
        }
    }

    private static string V125DiffDigestSections(string sectionsA, string sectionsB)
    {
        var a = sectionsA.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var b = sectionsB.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var diffs = new List<string>();
        for (var i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            var left = i < a.Length ? a[i] : "-";
            var right = i < b.Length ? b[i] : "-";
            if (!string.Equals(left, right, StringComparison.Ordinal)) diffs.Add(left + " vs " + right);
        }
        return diffs.Count == 0 ? "same" : string.Join(" | ", diffs.Take(12));
    }

    private static string V125BridgeSummary(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return "no-combat-bridge";
        var actors = combat.SnapshotActors().OrderBy(a => a.Handle).ToList();
        var text = string.Join(",", actors.Take(4).Select(a =>
            $"{a.Handle}:{a.ActorId}:{a.X:F2}:{a.Y:F2}:{a.Row}:{a.Health}:{a.IsAlive}"));
        return $"n={actors.Count} [{text}]";
    }

    private void RunFullStateV125CodecChecks()
    {
        const string digest = "0123456789abcdef";
        var full = new LevelFullStateSnapshot
        {
            Schema = 1, Digest = digest,
            RuntimeStateJson = "{\"schema\":\"pvz.runtimestate/1\",\"fields\":{}}",
            ActorStateJson = "{\"actor\":1}", SceneStateJson = "{\"scene\":1}",
        };
        var v2 = new LevelMidlevelSnapshot
        {
            Version = LevelMidlevelSnapshot.FullStateVersion, LevelId = "1-1", TargetTick = 10,
            TimelineTick = 10, BattleTick = 5, Phase = nameof(LevelPhase.Battle), StateDigest = digest,
            FullState = full,
        };
        var validated = LevelMidlevelCodec.Validate(v2, out var validateError);
        var payload = LevelMidlevelCodec.Serialize(v2);
        var parsed = LevelMidlevelCodec.TryParse(payload, out var roundTrip, out var parseError);
        V125FullCheck("v1.2.5 fullstate codec: V2 payload validates + serializes + round-trips (FullState fields preserved)",
            validated && parsed && string.IsNullOrEmpty(validateError) && string.IsNullOrEmpty(parseError) &&
            roundTrip.Version == 2 && roundTrip.FullState is { } rtFull && rtFull.Digest == digest &&
            rtFull.RuntimeStateJson == full.RuntimeStateJson && rtFull.ActorStateJson == full.ActorStateJson &&
            rtFull.SceneStateJson == full.SceneStateJson && roundTrip.StateDigest == digest,
            $"valid={validated} parse={parsed} bytes={payload.Length} err={validateError}/{parseError}");
        var noFull = new LevelMidlevelSnapshot
        {
            Version = 2, LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle),
        };
        var noFullRejected = !LevelMidlevelCodec.Validate(noFull, out _);
        var badSchema = new LevelMidlevelSnapshot
        {
            Version = 2, LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle),
            FullState = new LevelFullStateSnapshot { Schema = 2, Digest = digest, RuntimeStateJson = "{}" },
        };
        var badSchemaRejected = !LevelMidlevelCodec.Validate(badSchema, out _);
        var badDigest = new LevelMidlevelSnapshot
        {
            Version = 2, LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle),
            FullState = new LevelFullStateSnapshot { Schema = 1, Digest = "nothex", RuntimeStateJson = "{}" },
        };
        var badDigestRejected = !LevelMidlevelCodec.Validate(badDigest, out _);
        var badEncoding = new LevelMidlevelSnapshot
        {
            Version = 2, LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle),
            FullState = new LevelFullStateSnapshot
            {
                Schema = 1, Digest = digest, Encoding = "zlib", RuntimeStateJson = "abc",
            },
        };
        var badEncodingRejected = !LevelMidlevelCodec.Validate(badEncoding, out _);
        var noRuntime = new LevelMidlevelSnapshot
        {
            Version = 2, LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle),
            FullState = new LevelFullStateSnapshot { Schema = 1, Digest = digest, RuntimeStateJson = "" },
        };
        var noRuntimeRejected = !LevelMidlevelCodec.Validate(noRuntime, out _);
        var legacyV1 = new LevelMidlevelSnapshot { LevelId = "1-1", TargetTick = 1, Phase = nameof(LevelPhase.Battle) };
        var v1Accepted = LevelMidlevelCodec.Validate(legacyV1, out _);
        V125FullCheck("v1.2.5 fullstate codec: V1 (no FullState) still validates; V2 without FullState/bad schema/digest/encoding/runtime JSON is rejected",
            noFullRejected && badSchemaRejected && badDigestRejected && badEncodingRejected && noRuntimeRejected && v1Accepted,
            $"noFull={noFullRejected} schema={badSchemaRejected} digest={badDigestRejected} encoding={badEncodingRejected} runtime={noRuntimeRejected} v1={v1Accepted}");
        var attached = LevelMidlevelCodec.AttachFullState(
            new LevelMidlevelSnapshot { LevelId = "1-1" }, full);
        V125FullCheck("v1.2.5 fullstate codec: AttachFullState sets Version=2, FullState and StateDigest=full.Digest",
            attached.Version == 2 && ReferenceEquals(attached.FullState, full) && attached.StateDigest == digest);
    }

    private void RunFullStateV125LiveRuntimeChecks()
    {
        var rt = _runtime;
        if (rt == null)
        {
            V125FullCheck("v1.2.5 fullstate live runtime available", false);
            return;
        }
        var json1 = string.Empty;
        var captured = false; var captureError = string.Empty;
        try { captured = rt.TryCaptureFullStateJson(out json1, out captureError); }
        catch (Exception exception) { captureError = exception.Message; }
        V125FullCheck("v1.2.5 fullstate live 1-1: TryCaptureFullStateJson succeeds on the current deep runtime state",
            captured && json1.Length > 0,
            $"ok={captured} bytes={json1.Length} err={captureError}");
        if (!captured) return;
        var seed = V125RuntimeSeed(rt);
        // Use the runtime's own bridge so the digest actor section is held constant: this isolates
        // runtime-state completeness from r163's actor restore (r165's live V2 integration test
        // restores the actor bridge too and compares the digest after that restore). The digest is
        // measured AFTER constructing r2 on purpose: constructing a fresh runtime over the shared
        // bridge normalizes the bridge's actor snapshot cache that the previous scene fixture left
        // stale (5 cached vs 10 live actors); both runtimes then hash the same live actor set.
        var r2 = new LevelRuntime(_data, _definition, _plan, _assets, _audio, rt.Bridge, _entityLayer,
            seed, _playerName, deferStartupAudio: true);
        var digest1 = rt.ComputeResumeStateDigest();
        var restored = r2.RestoreFullStateJson(json1, out var restoreError);
        V125FullCheck("v1.2.5 fullstate live 1-1: fresh runtime RestoreFullStateJson succeeds without replay/Step",
            restored, restoreError);
        if (restored)
        {
            var digest2 = r2.ComputeResumeStateDigest();
            var recaptured = r2.CaptureFullStateJson();
            var fieldDiff = V125DiffFieldSummary(json1, recaptured);
            var digestDiff = V125DiffDigestSections(rt.ResumeDigestSections, r2.ResumeDigestSections);
            var cardsEqual = r2.BattleCards.Count == rt.BattleCards.Count &&
                r2.BattleCards.Zip(rt.BattleCards).All(pair =>
                    pair.First.SeedId == pair.Second.SeedId && pair.First.CooldownTicks == pair.Second.CooldownTicks &&
                    Math.Abs(pair.First.OffsetX - pair.Second.OffsetX) < 0.0001f);
            var rngStateEqual = r2.Rng.StateHash() == rt.Rng.StateHash() && r2.Rng.StateIndex == rt.Rng.StateIndex;
            V125FullCheck("v1.2.5 fullstate live 1-1: digest equals save-time digest; Tick/Timeline/BattleTimeline/Phase/Sun/cards match; RNG state hash+index equal",
                digest2 == digest1 && r2.Tick == rt.Tick && r2.TimelineTick == rt.TimelineTick &&
                r2.BattleTick == rt.BattleTick && r2.Phase == rt.Phase && r2.Sun == rt.Sun &&
                r2.PlantsPlaced == rt.PlantsPlaced && r2.WaveIndex == rt.WaveIndex &&
                r2.SelectedCard == rt.SelectedCard && cardsEqual && rngStateEqual,
                $"digest={digest1}/{digest2} {V125Summary(rt)} | {V125Summary(r2)} fieldDiff=[{fieldDiff}] digestDiff=[{digestDiff}]");
            V125FullCheck("v1.2.5 fullstate live 1-1: re-capturing the restored runtime is byte-identical to the saved runtime JSON",
                recaptured == json1, $"saved={json1.Length} recaptured={recaptured.Length} fieldDiff=[{fieldDiff}]");
            // DTO built on rt BEFORE any further RNG draw (rt is still exactly at the saved state).
            var fullSnap = rt.CaptureFullStateSnapshot(null, null);
            V125FullCheck("v1.2.5 fullstate live 1-1: CaptureFullStateSnapshot DTO (Schema=1, Digest=digest, RuntimeStateJson, null actor/scene)",
                fullSnap.Schema == 1 && fullSnap.Digest == digest1 && fullSnap.RuntimeStateJson == json1 &&
                fullSnap.ActorStateJson == null && fullSnap.SceneStateJson == null && fullSnap.Encoding == null,
                $"digest={digest1}/{fullSnap.Digest} runtimeBytes={json1.Length}/{fullSnap.RuntimeStateJson.Length} encoding={fullSnap.Encoding ?? "-"}");
            var nextA = rt.Rng.NextUInt32();
            var nextB = r2.Rng.NextUInt32();
            V125FullCheck("v1.2.5 fullstate live 1-1: the next shared-RNG draw after restore equals the original next draw (restore consumed none)",
                nextA == nextB, $"next={nextA}/{nextB} rtDrawCount={rt.Rng.DrawCount} r2DrawCount={r2.Rng.DrawCount}");
        }
    }

    private void RunFullStateV125InjectedEntityChecks()
    {
        var level = ResolveLevel("2-6");
        var definition = level.Definition;
        var plan = LevelInterpreter.Interpret(definition, _data);
        var bridge = new NullActorSceneBridge();
        var rA = V125CreateRuntime(definition, plan, bridge, 20261213u);
        var driven = V125DriveToBattle(rA, 80);
        rA.SpawnProjectile(new ActorProjectileRequest(0, "PEA", 120f, 150f, 2, 3.33f, 20));
        rA.SpawnProjectile(new ActorProjectileRequest(0, "SNOW_PEA", 90f, 250f, 3, 2.5f, 20,
            ChillTicks: 1000, ChillSpeedFactor: 0.4f));
        rA.SpawnProjectile(new ActorProjectileRequest(0, "PUFF", 200f, 350f, 4, 3.33f, 20, MaxAgeTicks: 75));
        rA.ProjectileParticles.Spawn(ProjectileSplatKind.Pea, 130f, 170f, 2);
        rA.ProjectileParticles.Spawn(ProjectileSplatKind.SnowPea, 160f, 270f, 3);
        rA.PlantingParticles.Spawn(140f, 160f, 1);
        for (var i = 0; i < 12; i++) rA.Step();
        var before = V125Summary(rA) + $" pp={rA.ProjectileParticles.ActiveEffects} plantP={rA.PlantingParticles.ActiveEffects}";
        var captured = rA.TryCaptureFullStateJson(out var jsonA, out var captureError);
        var digestA = rA.ComputeResumeStateDigest();
        var rB = V125CreateRuntime(definition, plan, new NullActorSceneBridge(), 20261213u);
        var restoreError = string.Empty;
        var restored = captured && rB.RestoreFullStateJson(jsonA, out restoreError);
        var digestB = restored ? rB.ComputeResumeStateDigest() : string.Empty;
        var recaptured = restored ? rB.CaptureFullStateJson() : string.Empty;
        var counts = restored && rB.Projectiles.Count == rA.Projectiles.Count &&
            rB.ProjectileParticles.ActiveEffects == rA.ProjectileParticles.ActiveEffects &&
            rB.ProjectileParticles.ActiveParticles == rA.ProjectileParticles.ActiveParticles &&
            rB.PlantingParticles.ActiveEffects == rA.PlantingParticles.ActiveEffects &&
            rB.PlantingParticles.ActiveParticles == rA.PlantingParticles.ActiveParticles;
        V125FullCheck("v1.2.5 fullstate injected projectiles+particles: capture/restore digest equal, re-capture byte-identical, projectile/particle counts + positions equal",
            captured && restored && digestA == digestB && recaptured == jsonA && counts &&
            rA.Projectiles.Count == 3 && rA.ProjectileParticles.ActiveEffects == 2 && rA.PlantingParticles.ActiveEffects == 1 &&
            rB.Projectiles.Zip(rA.Projectiles).All(pair =>
                Math.Abs(pair.First.X - pair.Second.X) < 0.0001f && Math.Abs(pair.First.Y - pair.Second.Y) < 0.0001f &&
                pair.First.Id == pair.Second.Id && pair.First.ProjectileId == pair.Second.ProjectileId),
            $"captured={captured} restored={restored} bytes={jsonA.Length} digest={digestA}/{digestB} {before} err={captureError}/{restoreError} fieldDiff=[{V125DiffFieldSummary(jsonA, recaptured)}]");
        // gzip+base64 path: compress the runtime JSON + dummy actor/scene strings, restore into a
        // third runtime; actor/scene handed back to the caller must be decompressed JSON.
        if (captured)
        {
            var actorDummy = "{\"schema\":\"pvz.actorstate/1\",\"actors\":[]}";
            var sceneDummy = "{\"schema\":\"pvz.scenestate/1\",\"chooserSelection\":[]}";
            var compressed = new LevelFullStateSnapshot
            {
                Schema = 1, Digest = digestA, Encoding = LevelRuntime.FullStateGzipBase64,
                RuntimeStateJson = LevelRuntime.CompressFullStateString(jsonA),
                ActorStateJson = LevelRuntime.CompressFullStateString(actorDummy),
                SceneStateJson = LevelRuntime.CompressFullStateString(sceneDummy),
            };
            var rC = V125CreateRuntime(definition, plan, new NullActorSceneBridge(), 20261213u);
            var compressedOk = rC.RestoreFullStateSnapshot(compressed, out var actorOut, out var sceneOut, out var compError);
            V125FullCheck("v1.2.5 fullstate gzip+base64 path: RestoreFullStateSnapshot decompresses runtime/actor/scene (actor/scene returned clear), digest+recapture equal",
                compressedOk && actorOut == actorDummy && sceneOut == sceneDummy &&
                rC.ComputeResumeStateDigest() == digestA && rC.CaptureFullStateJson() == jsonA,
                $"ok={compressedOk} compressedRuntime={compressed.RuntimeStateJson.Length} rawRuntime={jsonA.Length} err={compError}");
            var badEncoding = new LevelFullStateSnapshot
            {
                Schema = 1, Digest = digestA, Encoding = "zlib", RuntimeStateJson = jsonA,
            };
            V125FullCheck("v1.2.5 fullstate: unknown Encoding is rejected without restoring",
                !rC.RestoreFullStateSnapshot(badEncoding, out _, out _, out var badEncodingError) &&
                badEncodingError.Contains("encoding", StringComparison.OrdinalIgnoreCase), badEncodingError);
        }
    }

    private void RunFullStateV125RepresentativeLevelChecks()
    {
        var ids = new[] { "2-6", "4-1", "4-5", "P-IZ-1", "P-SP-1", "survival-day", "MG-BEGHOULED", "MG-SLOT_MACHINE" };
        foreach (var id in ids)
        {
            try
            {
                var level = ResolveLevel(id);
                var definition = level.Definition;
                var plan = LevelInterpreter.Interpret(definition, _data);
                var rA = V125CreateRuntime(definition, plan, new NullActorSceneBridge(), 20261213u);
                var state = V125DriveToBattle(rA, 160);
                var captured = rA.TryCaptureFullStateJson(out var jsonA, out var captureError);
                var digestA = rA.ComputeResumeStateDigest();
                var rB = V125CreateRuntime(definition, plan, new NullActorSceneBridge(), 20261213u);
                var restoreError = string.Empty;
                var restored = captured && rB.RestoreFullStateJson(jsonA, out restoreError);
                var digestB = restored ? rB.ComputeResumeStateDigest() : string.Empty;
                var recaptured = restored ? rB.CaptureFullStateJson() : string.Empty;
                var stateB = restored ? V125Summary(rB) : "-";
                var nextA = captured ? rA.Rng.NextUInt32() : 0u;
                var nextB = restored ? rB.Rng.NextUInt32() : 1u;
                V125FullCheck($"v1.2.5 fullstate {id}: capture -> fresh runtime restore -> digest equal, re-capture byte-identical, RNG next draw equal ({state})",
                    captured && restored && digestA == digestB && recaptured == jsonA && nextA == nextB &&
                    rA.Tick == rB.Tick && rA.BattleTick == rB.BattleTick && rA.Phase == rB.Phase && rA.Sun == rB.Sun,
                    $"captured={captured} restored={restored} bytes={jsonA.Length} {state} -> {stateB} digest={digestA}/{digestB} next={nextA}/{nextB} err={captureError}/{restoreError} fieldDiff=[{V125DiffFieldSummary(jsonA, recaptured)}]");
            }
            catch (Exception exception)
            {
                V125FullCheck($"v1.2.5 fullstate {id}: fixture ran without exception", false, exception.GetType().Name + ": " + exception.Message);
            }
        }
    }
}
