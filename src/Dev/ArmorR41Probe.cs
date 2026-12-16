using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 armor probe. Runs against the real ActorCatalog, real AudioDirector cue table / OGG
/// files, real ActorSceneBridge + LevelAudioBridge and a synthetic generic one-row LevelRuntime
/// (no shipped level id): PEA projectiles are injected through LevelRuntime.SpawnProjectile and
/// stepped by the real 100 Hz runtime. Verifies:
///  - armor classes from actors.json (helm 1/2/3/4/8/9, shield 1/2/3);
///  - local 0x46dd30 impact foley: bucket = shield_hit only (55th breaking hit still armor,
///    56th body hit = plain hit); cone = plastichit + hit for 19 hits then plain hit;
///    door shield = hit + shield_hit per shield hit (55) then plain hit; newspaper = plain hit only;
///  - layered HP pools and their clearing; wave-health formula body+helm+0.2*shield from 0x412e30;
///  - shieldhit.ogg/shieldhit2.ogg/plastichit.ogg/plastichit2.ogg exist and decode as OGG.
/// Numeric run: Godot_console.exe --headless --path . res://src/Dev/ArmorR41Probe.tscn
/// </summary>
public partial class ArmorR41Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "ARMOR41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            RunDataChecks(catalog);
            RunAudioChecks(assets);
            RunRuntimeScenarios(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("ARMOR41 EXCEPTION " + ex);
        }
        GD.Print($"ARMOR41 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunDataChecks(ActorCatalog catalog)
    {
        var expected = new (string Id, int Ht, int St, int Hh, int Sh)[]
        {
            ("Z_02", 1, 0, 370, 0), ("Z_03", 2, 0, 1100, 0), ("Z_06", 0, 2, 0, 150),
            ("Z_07", 0, 1, 0, 1100), ("Z_08", 3, 0, 1400, 0), ("Z_18", 4, 0, 100, 0),
            ("Z_22", 0, 3, 0, 500), ("Z_28", 8, 0, 1100, 0), ("Z_32", 9, 0, 2200, 0),
        };
        foreach (var e in expected)
        {
            var armor = catalog.Get(e.Id).FindComponent("armor");
            var ok = armor is not null && armor.GetInt("helmetType", 0) == e.Ht &&
                     armor.GetInt("shieldType", 0) == e.St && armor.GetInt("helmetHealth", 0) == e.Hh &&
                     armor.GetInt("shieldHealth", 0) == e.Sh;
            Check($"data {e.Id}: helmetType={e.Ht} shieldType={e.St} helmetHealth={e.Hh} shieldHealth={e.Sh}", ok,
                armor is null ? "armor component missing" :
                $"got ht={armor.GetInt("helmetType", 0)} st={armor.GetInt("shieldType", 0)} hh={armor.GetInt("helmetHealth", 0)} sh={armor.GetInt("shieldHealth", 0)}");
        }
        var plain = catalog.Get("Z_01").FindComponent("armor")!;
        Check("data Z_01: helmetType=0 shieldType=0 (control; omitted params default to 0)", plain.GetInt("helmetType", 0) == 0 && plain.GetInt("shieldType", 0) == 0);

        Check("rules PEA(no helm) -> [hit]", ArmorFoley.ProjectileImpactCues(0).SequenceEqual(new[] { "hit" }));
        Check("rules PAIL(2) -> [shield_hit] only", ArmorFoley.ProjectileImpactCues(2).SequenceEqual(new[] { "shield_hit" }));
        Check("rules CONE(1)/FOOTBALL(3)/DIGGER(4) -> [plastichit, hit]",
            new[] { 1, 3, 4 }.All(t => ArmorFoley.ProjectileImpactCues(t).SequenceEqual(new[] { "plastichit", "hit" })));
        Check("rules BOBSLED(7)/WALLNUT(8)/TALLNUT(9) -> [hit] only",
            new[] { 7, 8, 9 }.All(t => ArmorFoley.ProjectileImpactCues(t).SequenceEqual(new[] { "hit" })));
        Check("rules TakeShieldDamage foley gate: DOOR/LADDER yes, NEWSPAPER no, flags 0x8/0x2 suppress",
            ArmorFoley.PlaysShieldHit(1, DamageFlags.None) && ArmorFoley.PlaysShieldHit(3, DamageFlags.None) &&
            !ArmorFoley.PlaysShieldHit(2, DamageFlags.None) &&
            !ArmorFoley.PlaysShieldHit(1, DamageFlags.DoesntCauseFlash) &&
            !ArmorFoley.PlaysShieldHit(1, DamageFlags.HitsShieldAndBody) &&
            (int)DamageFlags.DoesntCauseFlash == 8 && (int)DamageFlags.HitsShieldAndBody == 2);
        Check("rules wave HP 0x412e30: body+helm+0.2f*shield trunc per zombie",
            ArmorHealth.WaveHealth(270, 1100, 0) == 1370 && ArmorHealth.WaveHealth(270, 0, 1100) == 490 &&
            ArmorHealth.WaveHealth(270, 0, 150) == 300 && ArmorHealth.WaveHealth(500, 0, 500) == 600 &&
            ArmorHealth.WaveHealth(270, 370, 0) == 640);
    }

    private void RunAudioChecks(LevelAssets assets)
    {
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload present", director is not null);
        if (director is null) return;
        var cues = typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;
        Check("AudioDirector.Cues table found", cues is not null);
        if (cues is null) return;
        // r45: impact cues are original Foley rows (FoleyRules.Plan + shared board RNG), not
        // non-Foley pitch-jitter approximations: 0 dB, pitchRange drawn BEFORE core, candidate
        // count = original mSfxID array. hit/splat/mower_splat all share FOLEY_SPLAT type 1.
        foreach (var (cue, files, foleyType, pitchRange) in new[]
        {
            ("plastichit", new[] { "plastichit.ogg", "plastichit2.ogg" }, 0x3A, 5f),
            ("shield_hit", new[] { "shieldhit.ogg", "shieldhit2.ogg" }, 0x2E, 10f),
            ("hit", new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, 0x01, 10f),
        })
        {
            Check($"cue '{cue}' registered", cues.Contains(cue));
            if (!cues.Contains(cue)) continue;
            var def = cues[cue]!;
            var t = def.GetType();
            var gotFiles = t.GetProperty("Files")!.GetValue(def) as string[] ?? Array.Empty<string>();
            var gotJitter = (float)t.GetProperty("PitchJitter")!.GetValue(def)!;
            var gotFoley = (bool)t.GetProperty("Foley")!.GetValue(def)!;
            var gotType = (int)t.GetProperty("FoleyType")!.GetValue(def)!;
            var gotPitch = (float)t.GetProperty("PitchSemitonesUp")!.GetValue(def)!;
            var gotBefore = (bool)t.GetProperty("FoleyPitchBeforeCore")!.GetValue(def)!;
            var gotVol = (float)t.GetProperty("VolumeDb")!.GetValue(def)!;
            Check($"r45 cue '{cue}' foley type={foleyType} pool=[{string.Join(",", files)}] pitchRange={pitchRange:F0} preCore=true 0dB",
                gotFiles.SequenceEqual(files) && gotFoley && gotType == foleyType && MathF.Abs(gotPitch - pitchRange) < 0.0001f &&
                gotBefore && MathF.Abs(gotJitter) < 0.0001f && MathF.Abs(gotVol) < 0.0001f,
                $"files=[{string.Join(",", gotFiles)}] foley={gotFoley} type={gotType} pitchRange={gotPitch:F1} beforeCore={gotBefore} jitter={gotJitter:F3} vol={gotVol:F2}");
        }
        var hashes = new Dictionary<string, string>
        {
            ["plastichit.ogg"] = "06286767bd85b0a53ed06833827b87bb9a19eb07d30e5030046cf319615dd167",
            ["plastichit2.ogg"] = "a5d52d28ee4ae58d0cfa4e02f510da901026dca1e58c87a1211a22e59916bc63",
            ["shieldhit.ogg"] = "e4a64885abec080aaa964c3a4a00e9799f78f0e29ab7eb28ea42d3ac7b84f542",
            ["shieldhit2.ogg"] = "ecc450a13adcab2c126c817ab83218faf60a7ad97288ee3b21673d0dcf9e5bde",
        };
        foreach (var (file, hash) in hashes)
        {
            var path = director.ResolveSfxPath(file);
            var exists = !string.IsNullOrEmpty(path) && File.Exists(path);
            Check($"sfx {file} resolves under startup_slice", exists, path ?? "<null>");
            if (!exists) continue;
            var gotHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path!))).ToLowerInvariant();
            Check($"{file} sha256 == EN 1.0.0.1051 main.pak entry", gotHash == hash, gotHash[..16]);
            try
            {
                var stream = AudioStreamOggVorbis.LoadFromFile(path!);
                Check($"{file} decodes via AudioStreamOggVorbis.LoadFromFile", stream is not null && stream.GetLength() > 0.05d,
                    $"len={(stream?.GetLength() ?? 0d):F3}s");
            }
            catch (Exception ex)
            {
                Check($"{file} decodes via AudioStreamOggVorbis.LoadFromFile", false, ex.Message);
            }
        }
        // r45: impact Foley now draws from the shared board stream in original order:
        // wrapper RandFloat(pitchRange) BEFORE core, then Rand(candidate count) when accepted.
        try
        {
            var probes = new (string Cue, float PitchRange, string[] Files, int Update, uint Seed)[]
            {
                ("plastichit", 5f, new[] { "plastichit.ogg", "plastichit2.ogg" }, 9000, 0xA45A1u),
                ("shield_hit", 10f, new[] { "shieldhit.ogg", "shieldhit2.ogg" }, 9100, 0xA45A2u),
                ("hit", 10f, new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, 9200, 0xA45A3u),
            };
            foreach (var item in probes)
            {
                var rng = new Mt19937(item.Seed);
                var reference = new Mt19937(item.Seed);
                var expectedPitch = (float)(reference.NextUInt31() / 2147483647.0 * item.PitchRange);
                var expectedVariant = reference.NextBelow(item.Files.Length);
                var beforeHash = rng.StateHash();
                director.PlayCueWithBoardRandom(item.Cue, rng, item.Update);
                var afterHash = rng.StateHash();
                var nextLive = rng.NextUInt32(); var nextRef = reference.NextUInt32();
                var def = cues[item.Cue]!;
                var t = def.GetType();
                var voices = t.GetProperty("FoleyVoices")!.GetValue(def) as List<AudioStreamPlayer> ?? new();
                var started = voices.LastOrDefault();
                Check($"r45 '{item.Cue}' Foley plan: RandFloat({item.PitchRange:F0}) then Rand({item.Files.Length}), exact shared stream",
                    director.LastFoleyCue == item.Cue && director.LastFoleyStarted && director.LastFoleyPitchDrawn &&
                    MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
                    director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
                    director.LastFoleyFile == item.Files[expectedVariant] &&
                    director.LastFoleyRngHashBefore == beforeHash && director.LastFoleyRngHashAfter == afterHash &&
                    director.LastFoleyUpdateCount == item.Update && nextLive == nextRef &&
                    started is not null && started.Stream is not null && started.Playing &&
                    MathF.Abs(started.VolumeDb) < 1e-4f &&
                    MathF.Abs(started.PitchScale - FoleyRules.PitchScale(expectedPitch)) < 1e-4f,
                    $"variant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile} pitch={director.LastFoleyPitchSemitones:F4} nextSame={nextLive == nextRef} voices={voices.Count}");
            }
        }
        catch (Exception ex)
        {
            Check("r45 impact Foley shared-RNG checks", false, ex.Message);
        }
    }

    private sealed class Rig
    {
        public LevelRuntime Runtime = null!;
        public ActorSceneBridge Bridge = null!;
        public LevelAudioBridge Audio = null!;
        public Node2D Layer = null!;
        public int Handle;
        public float RowY;
        public IActorCombatBridge Combat => Bridge;
        public ActorSnapshot Snap() => Combat.SnapshotActors().First(s => s.Handle == Handle);
    }

    private static LevelDefinition SyntheticDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = "r41-armor-synthetic",
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script",
            Count = 1,
            FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private Rig NewRig(LevelAssets assets, GameData data, string zombieId, uint seed)
    {
        var definition = SyntheticDefinition();
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "ArmorR41Layer_" + zombieId };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "ArmorR41", deferStartupAudio: false, // deferStartupAudio would keep ResumeAudioSilent=true without a Ready cue
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 2000)
            runtime.Step();
        var rowY = BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;
        // Spawn through the real bridge; AI disabled so the zombie stands at x=700 and no
        // headless bleed/random walking perturbs the deterministic layered-HP arithmetic.
        var handle = bridge.Spawn(new ActorSpawnRequest(zombieId, 700f, rowY, 0, false, false, string.Empty, Array.Empty<string>()));
        var rig = new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer, Handle = handle.Id, RowY = rowY };
        Check($"{zombieId}: real LevelRuntime Battle + ActorSceneBridge spawned a real actor", runtime.Phase == LevelPhase.Battle && handle.Id != 0 && rig.Snap().Handle == handle.Id,
            $"phase={runtime.Phase} handle={handle.Id} actor={handle.ActorId}");
        return rig;
    }

    private static void DisposeRig(Rig rig)
    {
        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }

    private (ActorSnapshot Before, ActorSnapshot After, List<string> Cues) HitPea(Rig rig, string projectileId = "PEA", int damage = 20)
    {
        var before = rig.Snap();
        var mark = rig.Audio.CueLog.Count;
        rig.Runtime.SpawnProjectile(new ActorProjectileRequest(0, projectileId, before.X + 1f, rig.RowY + 40f,
            0, 3.33f, damage));
        rig.Runtime.Step();
        var after = rig.Snap();
        var cues = rig.Audio.CueLog.Skip(mark).ToList();
        return (before, after, cues);
    }

    private static bool Prefix(List<string> cues, string[] expected) =>
        cues.Count >= expected.Length && expected.SequenceEqual(cues.Take(expected.Length));

    private static int WaveTotal(Rig rig)
    {
        var field = typeof(LevelRuntime).GetField("_waveZombieHandles", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var dict = (Dictionary<int, List<int>>)field.GetValue(rig.Runtime)!;
        dict[0] = new List<int> { rig.Handle };
        var method = typeof(LevelRuntime).GetMethod("TotalZombiesHealthInWave", BindingFlags.NonPublic | BindingFlags.Instance)!;
        return (int)method.Invoke(rig.Runtime, new object[] { 0 })!;
    }

    private void RunRuntimeScenarios(LevelAssets assets, GameData data)
    {
        RunBucket(assets, data);
        RunCone(assets, data);
        RunDoor(assets, data);
        RunNewspaper(assets, data);
        RunPlainControl(assets, data);
    }

    private void RunBucket(LevelAssets assets, GameData data)
    {
        var rig = NewRig(assets, data, "Z_03", 0x41B003u);
        var s0 = rig.Snap();
        Check("bucket spawn: body270/helm1100/helmType2/shieldType0, layered (not 1370 body)", s0.Health == 270 && s0.HelmetHealth == 1100 && s0.HelmetType == 2 && s0.ShieldType == 0,
            $"body={s0.Health} helm={s0.HelmetHealth} ht={s0.HelmetType} st={s0.ShieldType}");
        Check("runtime TotalZombiesHealthInWave(bucket)=1370", WaveTotal(rig) == 1370, WaveTotal(rig).ToString());
        var mismatches = new List<string>();
        for (var hit = 1; hit <= 69; hit++)
        {
            var (before, after, cues) = HitPea(rig);
            var expected = hit <= 55 ? new[] { "shield_hit" } : new[] { "hit" };
            if (!Prefix(cues, expected))
                mismatches.Add($"hit{hit}:got[{string.Join(",", cues)}] exp-prefix[{string.Join(",", expected)}]");
            if (hit == 54)
                Check("bucket hit54: helm=20 type=2 body=270 (not yet broken)", after.HelmetHealth == 20 && after.HelmetType == 2 && after.Health == 270,
                    $"helm={after.HelmetHealth} ht={after.HelmetType} body={after.Health}");
            if (hit == 55)
                Check("bucket hit55: breaking hit still shield_hit (pre-hit pail), helm=0 type=0, body=270; waveHP=270",
                    cues.SequenceEqual(new[] { "shield_hit" }) && after.HelmetHealth == 0 && after.HelmetType == 0 && after.Health == 270 && WaveTotal(rig) == 270,
                    $"cues=[{string.Join(",", cues)}] helm={after.HelmetHealth} ht={after.HelmetType} body={after.Health} wave={WaveTotal(rig)}");
            if (hit == 56)
                Check("bucket hit56: first body hit plays plain hit only, body=250; waveHP=250",
                    Prefix(cues, new[] { "hit" }) && !cues.Contains("shield_hit") && after.Health == 250 && WaveTotal(rig) == 250,
                    $"cues=[{string.Join(",", cues)}] body={after.Health} wave={WaveTotal(rig)}");
            if (hit == 69)
                Check("bucket hit69: body=0, IsAlive=false; helmet pool stays separate 0", after.Health == 0 && !after.IsAlive && after.HelmetHealth == 0,
                    $"body={after.Health} alive={after.IsAlive}");
        }
        Check("bucket real runtime: 55x shield_hit-only (incl. break) then 14x plain hit prefix; no plastichit", mismatches.Count == 0 && !rig.Audio.CueLog.Contains("plastichit"),
            mismatches.Count == 0 ? $"cueLog={rig.Audio.CueLog.Count}" : string.Join(" ; ", mismatches.Take(4)));
        DisposeRig(rig);
    }

    private void RunCone(LevelAssets assets, GameData data)
    {
        var rig = NewRig(assets, data, "Z_02", 0x41C002u);
        var s0 = rig.Snap();
        Check("cone spawn: body270/helm370/helmType1/shieldType0", s0.Health == 270 && s0.HelmetHealth == 370 && s0.HelmetType == 1 && s0.ShieldType == 0,
            $"body={s0.Health} helm={s0.HelmetHealth} ht={s0.HelmetType} st={s0.ShieldType}");
        Check("runtime TotalZombiesHealthInWave(cone)=640", WaveTotal(rig) == 640, WaveTotal(rig).ToString());
        var mismatches = new List<string>();
        for (var hit = 1; hit <= 32; hit++)
        {
            var (before, after, cues) = HitPea(rig);
            var expected = hit <= 19 ? new[] { "plastichit", "hit" } : new[] { "hit" };
            if (!Prefix(cues, expected))
                mismatches.Add($"hit{hit}:got[{string.Join(",", cues)}] exp-prefix[{string.Join(",", expected)}]");
            if (hit == 18)
                Check("cone hit18: helm=10 type=1 body=270", after.HelmetHealth == 10 && after.HelmetType == 1 && after.Health == 270,
                    $"helm={after.HelmetHealth} ht={after.HelmetType} body={after.Health}");
            if (hit == 19)
                Check("cone hit19: plastichit+hit, hem 0 with overflow 10 -> body=260, type=0; waveHP=260",
                    Prefix(cues, new[] { "plastichit", "hit" }) && after.HelmetHealth == 0 && after.Health == 260 && after.HelmetType == 0 && WaveTotal(rig) == 260,
                    $"cues=[{string.Join(",", cues)}] helm={after.HelmetHealth} body={after.Health} ht={after.HelmetType} wave={WaveTotal(rig)}");
            if (hit == 20)
                Check("cone hit20: after type cleared -> plain hit only, body=240", Prefix(cues, new[] { "hit" }) && !cues.Contains("plastichit") && after.Health == 240,
                    $"cues=[{string.Join(",", cues)}] body={after.Health}");
            if (hit == 32)
                Check("cone hit32: body=0, IsAlive=false", after.Health == 0 && !after.IsAlive, $"body={after.Health} alive={after.IsAlive}");
        }
        Check("cone real runtime: 19x [plastichit,hit] (incl. break) then 13x [hit]; no shield_hit", mismatches.Count == 0 && !rig.Audio.CueLog.Contains("shield_hit"),
            mismatches.Count == 0 ? $"cueLog={rig.Audio.CueLog.Count}" : string.Join(" ; ", mismatches.Take(4)));
        DisposeRig(rig);
    }

    private void RunDoor(LevelAssets assets, GameData data)
    {
        var rig = NewRig(assets, data, "Z_07", 0x41D007u);
        var s0 = rig.Snap();
        Check("screen-door spawn: body270/shield1100/shieldType1(door)/helmType0", s0.Health == 270 && s0.ShieldHealth == 1100 && s0.ShieldType == 1 && s0.HelmetType == 0,
            $"body={s0.Health} shield={s0.ShieldHealth} st={s0.ShieldType} ht={s0.HelmetType}");
        Check("runtime TotalZombiesHealthInWave(door)=490 (270+1100*0.2)", WaveTotal(rig) == 490, WaveTotal(rig).ToString());
        var mismatches = new List<string>();
        for (var hit = 1; hit <= 56; hit++)
        {
            var (before, after, cues) = HitPea(rig);
            var expected = hit <= 55 ? new[] { "hit", "shield_hit" } : new[] { "hit" };
            if (!Prefix(cues, expected) || (hit == 56 && cues.Contains("shield_hit")))
                mismatches.Add($"hit{hit}:got[{string.Join(",", cues)}] exp-prefix[{string.Join(",", expected)}]");
            if (hit == 1)
                Check("door hit1: impact hit then TakeShieldDamage shield_hit; shield=1080 body=270; waveHP=486",
                    cues.SequenceEqual(new[] { "hit", "shield_hit" }) && after.ShieldHealth == 1080 && after.Health == 270 && WaveTotal(rig) == 486,
                    $"cues=[{string.Join(",", cues)}] shield={after.ShieldHealth} body={after.Health} wave={WaveTotal(rig)}");
            if (hit == 55)
                Check("door hit55: breaking hit still hit+shield_hit, shield=0 type=0 body=270; waveHP=270",
                    Prefix(cues, new[] { "hit", "shield_hit" }) && after.ShieldHealth == 0 && after.ShieldType == 0 && after.Health == 270 && WaveTotal(rig) == 270,
                    $"cues=[{string.Join(",", cues)}] shield={after.ShieldHealth} st={after.ShieldType} body={after.Health} wave={WaveTotal(rig)}");
            if (hit == 56)
                Check("door hit56: shield gone -> plain hit only, body=250", Prefix(cues, new[] { "hit" }) && !cues.Contains("shield_hit") && after.Health == 250,
                    $"cues=[{string.Join(",", cues)}] body={after.Health}");
        }
        Check("door real runtime: 55x [hit,shield_hit] then 1x [hit]; no plastichit", mismatches.Count == 0 && !rig.Audio.CueLog.Contains("plastichit"),
            mismatches.Count == 0 ? $"cueLog={rig.Audio.CueLog.Count}" : string.Join(" ; ", mismatches.Take(4)));
        DisposeRig(rig);
    }

    private void RunNewspaper(LevelAssets assets, GameData data)
    {
        var rig = NewRig(assets, data, "Z_06", 0x41E006u);
        var s0 = rig.Snap();
        Check("newspaper spawn: body270/shield150/shieldType2(newspaper)/helmType0", s0.Health == 270 && s0.ShieldHealth == 150 && s0.ShieldType == 2 && s0.HelmetType == 0,
            $"body={s0.Health} shield={s0.ShieldHealth} st={s0.ShieldType} ht={s0.HelmetType}");
        Check("runtime TotalZombiesHealthInWave(newspaper)=300 (270+150*0.2)", WaveTotal(rig) == 300, WaveTotal(rig).ToString());
        var mismatches = new List<string>();
        for (var hit = 1; hit <= 10; hit++)
        {
            var (before, after, cues) = HitPea(rig);
            if (!Prefix(cues, new[] { "hit" }) || cues.Contains("shield_hit"))
                mismatches.Add($"hit{hit}:got[{string.Join(",", cues)}]");
            if (hit == 7)
                Check("newspaper hit7: shield=10 type=2 body=270; no shield_hit cue", after.ShieldHealth == 10 && after.ShieldType == 2 && after.Health == 270 && !cues.Contains("shield_hit"),
                    $"shield={after.ShieldHealth} st={after.ShieldType} body={after.Health} cues=[{string.Join(",", cues)}]");
            if (hit == 8)
                Check("newspaper hit8: shield 10 -> 0, overflow 10 -> body=260, type=0; cue stays plain hit only; waveHP=260",
                    after.ShieldHealth == 0 && after.ShieldType == 0 && after.Health == 260 && Prefix(cues, new[] { "hit" }) && !cues.Contains("shield_hit") && WaveTotal(rig) == 260,
                    $"shield={after.ShieldHealth} st={after.ShieldType} body={after.Health} cues=[{string.Join(",", cues)}] wave={WaveTotal(rig)}");
        }
        Check("newspaper real runtime: every hit plays plain hit only, never shield_hit (NEWSPAPER silent in TakeShieldDamage)",
            mismatches.Count == 0 && !rig.Audio.CueLog.Contains("shield_hit"), string.Join(" ; ", mismatches.Take(4)));
        DisposeRig(rig);
    }

    private void RunPlainControl(LevelAssets assets, GameData data)
    {
        var rig = NewRig(assets, data, "Z_01", 0x41F001u);
        Check("plain control: body270 helm0 shield0, waveHP=270", rig.Snap().Health == 270 && rig.Snap().HelmetHealth == 0 && rig.Snap().ShieldHealth == 0 && WaveTotal(rig) == 270);
        var all = new List<string>();
        for (var hit = 1; hit <= 3; hit++)
        {
            var (_, after, cues) = HitPea(rig);
            all.AddRange(cues);
            if (hit == 3)
                Check("plain control hit3: body=210 and only plain hit cues", after.Health == 210 && cues.SequenceEqual(new[] { "hit" }), $"body={after.Health} cues=[{string.Join(",", cues)}]");
        }
        Check("plain control real runtime: only 'hit', no armor cue", all.All(c => c == "hit") && all.Count == 3, $"cues=[{string.Join(",", all)}]");
        DisposeRig(rig);
    }
}
