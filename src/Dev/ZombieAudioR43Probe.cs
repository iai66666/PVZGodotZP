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
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r43 / R42A2-02 probe: zombie ambient groan Foley.
/// Headless run: Godot_console.exe --headless --path . res://src/Dev/ZombieAudioR43Probe.tscn
/// Verifies: real AudioDirector cue pools/pitch/Foley flags, all OGG files decode, the
/// 100 ms Foley replay guard and 8-voice cap, and a real LevelRuntime + ActorSceneBridge
/// synthetic battle where one on-board Z_01 groans at its shared-RNG mGroanCounter tick
/// (400..500) then again after the 500..1499 reset, with no per-wave zombie_spawned cue.
/// </summary>
public partial class ZombieAudioR43Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "GROAN43 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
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
            RunCueTableChecks(catalog);
            RunAudioResourceChecks();
            RunRuntimeChecks(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("GROAN43 EXCEPTION " + ex);
        }
        GD.Print($"GROAN43 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static IDictionary? CueTable() =>
        typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;

    private void RunCueTableChecks(ActorCatalog catalog)
    {
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload present", director is not null);
        var cues = CueTable();
        Check("AudioDirector.Cues table found", cues is not null);
        if (cues is null) return;
        var expected = new (string Cue, string[] Files, float PitchSemis)[]
        {
            ("zombie_groan", new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg" }, 0f),
            ("zombie_brains", new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg", "sukhbir4.ogg", "sukhbir5.ogg", "sukhbir6.ogg" }, 0f),
            ("zombie_low_groan", new[] { "lowgroan.ogg", "lowgroan2.ogg" }, 2f),
            ("zombie_appear_zamboni", new[] { "zamboni.ogg" }, 5f),
            ("zombie_appear_dolphin", new[] { "dolphin_appears.ogg" }, 0f),
            ("zombie_appear_balloon", new[] { "ballooninflate.ogg" }, 10f),
        };
        foreach (var (cue, files, semis) in expected)
        {
            var present = cues.Contains(cue);
            Check($"cue '{cue}' registered", present);
            if (!present) continue;
            var def = cues[cue]!;
            var t = def.GetType();
            var gotFiles = t.GetProperty("Files")!.GetValue(def) as string[] ?? Array.Empty<string>();
            var jitter = (float)t.GetProperty("PitchJitter")!.GetValue(def)!;
            var gotSemis = (float)t.GetProperty("PitchSemitonesUp")!.GetValue(def)!;
            var foley = (bool)t.GetProperty("Foley")!.GetValue(def)!;
            Check($"cue '{cue}' pool={files.Length} pitchJitter=0 pitchSemisUp={semis:F0} foley=true",
                gotFiles.SequenceEqual(files) && MathF.Abs(jitter) < 0.0001f && MathF.Abs(gotSemis - semis) < 0.0001f && foley,
                $"files=[{string.Join(",", gotFiles)}] jitter={jitter:F3} semis={gotSemis:F1} foley={foley}");
        }
        Check("legacy per-wave cue 'zombie_spawned' removed", !cues.Contains("zombie_spawned"));
        Check("data Z_24 Gargantuar audio.groanCue=zombie_low_groan", catalog.Get("Z_24").Audio?.GroanCue == "zombie_low_groan");
        Check("data Z_26 Boss audio.groanCue='' (silent)", catalog.Get("Z_26").Audio?.GroanCue == "");
        Check("data appear cues Z_13/Z_15/Z_17",
            catalog.Get("Z_13").Audio?.AppearCue == "zombie_appear_zamboni" &&
            catalog.Get("Z_15").Audio?.AppearCue == "zombie_appear_dolphin" &&
            catalog.Get("Z_17").Audio?.AppearCue == "zombie_appear_balloon");
        Check("ordinary Z_01..Z_05 have no appear cue",
            new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_05" }.All(id => string.IsNullOrEmpty(catalog.Get(id).Audio?.AppearCue)));
    }

    private void RunAudioResourceChecks()
    {
        var director = AudioDirector.Instance;
        var cues = CueTable();
        if (director is null || cues is null) return;
        var files = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var cue in new[] { "zombie_groan", "zombie_brains", "zombie_low_groan", "zombie_appear_zamboni", "zombie_appear_dolphin", "zombie_appear_balloon" })
        {
            if (!cues.Contains(cue)) continue;
            var def = cues[cue]!;
            var list = def.GetType().GetProperty("Files")!.GetValue(def) as string[] ?? Array.Empty<string>();
            foreach (var f in list) files.Add(f);
        }
        var srcDir = @"D:\all\项目\DSH工作区\assets\pak\sounds";
        foreach (var file in files)
        {
            var path = director.ResolveSfxPath(file);
            var exists = !string.IsNullOrEmpty(path) && File.Exists(path);
            if (!exists) { Check($"sfx {file} resolves", false, "<missing>"); continue; }
            var len = 0d; var decodes = false;
            try
            {
                var stream = AudioStreamOggVorbis.LoadFromFile(path!);
                decodes = stream is not null;
                len = stream?.GetLength() ?? 0d;
            }
            catch (Exception ex) { GD.PrintErr("GROAN43 decode " + file + ": " + ex.Message); }
            var src = Path.Combine(srcDir, file);
            var sameAsOriginal = !File.Exists(src) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path!))) == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(src)));
            Check($"sfx {file} exists in startup_slice + decodes OGG + matches local original", decodes && len > 0.1d && sameAsOriginal,
                $"len={len:F3}s path={path} sameAsOriginal={sameAsOriginal}");
        }

        // 100 ms same-Foley guard + 8 voice slots (local 0x514fe0 / 0x515020).
        if (!cues.Contains("zombie_groan")) return;
        var groandef = cues["zombie_groan"]!;
        var gt = groandef.GetType();
        var startedField = gt.GetField("FoleyStarted")!;
        var lastField = gt.GetField("LastStartMsec")!;
        var voicesProp = gt.GetProperty("FoleyVoices")!;
        var voices = (List<AudioStreamPlayer>)voicesProp.GetValue(groandef)!;
        director.PlayCue("zombie_groan");
        var t1 = (ulong)lastField.GetValue(groandef)!;
        Check("first zombie_groan call starts a real voice with a decoded stream",
            (bool)startedField.GetValue(groandef)! && t1 > 0 && voices.Count == 1 && voices[0].Stream is not null && voices[0].Stream.GetLength() > 0.1d,
            $"voices={voices.Count} playing={voices[0].Playing} len={(voices[0].Stream?.GetLength() ?? 0d):F3}s");
        director.PlayCue("zombie_groan");
        var t2 = (ulong)lastField.GetValue(groandef)!;
        Check("second zombie_groan within <100 ms is suppressed (same start time, no new voice)",
            t2 == t1 && voices.Count == 1, $"last={t1}->{t2} voices={voices.Count}");
        OS.DelayMsec(130);
        director.PlayCue("zombie_groan");
        var t3 = (ulong)lastField.GetValue(groandef)!;
        Check("zombie_groan after >100 ms is accepted again", t3 > t2, $"last={t2}->{t3} voices={voices.Count}");

        // Bypass only the time guard to exercise the 8-slot cap in one frame.
        for (var i = 0; i < 12; i++)
        {
            lastField.SetValue(groandef, 0UL);
            director.PlayCue("zombie_groan");
        }
        var playing = voices.Count(v => v.Playing);
        Check("zombie_groan Foley voice pool never exceeds 8 instances", voices.Count <= 8 && voices.Count >= 1,
            $"voices={voices.Count} playing={playing} (12 calls, time guard bypassed)");
        Check("all Foley voices are valid AudioStreamPlayers under AudioDirector",
            voices.All(v => GodotObject.IsInstanceValid(v) && v.GetParent() == director));
        // Reset start time so other probes/tests in this process are unaffected for this cue.
        lastField.SetValue(groandef, 0UL);
    }

    private void RunRuntimeChecks(LevelAssets assets, GameData data)
    {
        var runtimeDef = SyntheticDefinition(100000, "ZOMBIE");
        var rig = NewRig(assets, data, runtimeDef, 20261216u);
        if (rig is null) return;
        var (runtime, bridge, audio, layer) = rig.Value;
        var rowY = BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;
        var cueBase = audio.CueLog.Count;
        var handle = bridge.Spawn(new ActorSpawnRequest("Z_01", 700f, rowY, 0, true, false, string.Empty, Array.Empty<string>()));
        Check("synthetic battle: normal Z_01 spawned via real bridge", handle.Id != 0 && runtime.AliveZombieCount == 1,
            $"handle={handle.Id} alive={runtime.AliveZombieCount} phase={runtime.Phase}");
        Check("spawn itself emits no groan and no zombie_spawned cue",
            !audio.CueLog.Skip(cueBase).Any(c => c is "zombie_groan" or "zombie_brains" or "zombie_spawned"),
            "cues=[" + string.Join(",", audio.CueLog.Skip(cueBase)) + "]");
        var groanCues = new[] { "zombie_groan", "zombie_brains" };
        var firstTick = -1; var firstCue = "";
        for (var i = 1; i <= 520 && firstTick < 0; i++)
        {
            runtime.Step();
            var count = audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c));
            if (count > 0)
            {
                firstTick = i;
                firstCue = audio.CueLog.Skip(cueBase).Last(c => groanCues.Contains(c));
            }
        }
        Check("real runtime first per-zombie groan at tick 400..500 after spawn (shared RNG mGroanCounter)",
            firstTick >= 400 && firstTick <= 500 && (firstCue == "zombie_groan" || firstCue == "zombie_brains"),
            $"firstTick={firstTick} cue={firstCue}");
        Check("no per-wave zombie_spawned cue was ever logged", !audio.CueLog.Contains("zombie_spawned"),
            "zombieGroanLog=[" + string.Join(",", audio.CueLog.Skip(cueBase).Where(c => c.StartsWith("zombie_"))) + "]");

        // With OnBoardZombieCount==1 the check always succeeds; the next groan is the reset
        // countdown Rand(1000)+500 later (no other zombies can add draws).
        var secondTick = -1; var secondCue = "";
        for (var i = 1; i <= 1510 && secondTick < 0; i++)
        {
            runtime.Step();
            var count = audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c));
            if (count >= 2)
            {
                secondTick = i;
                secondCue = audio.CueLog.Skip(cueBase).Last(c => groanCues.Contains(c));
            }
        }
        var gap = secondTick;
        Check("second groan arrives after a 500..1499 tick reset (shared Rand(1000)+500)",
            gap >= 500 && gap <= 1499 && (secondCue == "zombie_groan" || secondCue == "zombie_brains"),
            $"gap={gap} cue={secondCue} totalGroans={audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c))}");
        Check("groan cue log entries are per-zombie Foley names only",
            audio.CueLog.Skip(cueBase).Where(c => groanCues.Contains(c)).All(c => c == firstCue || c == secondCue));

        // Wave test: a script wave of 3 zombies must not play any per-wave zombie cue.
        var waveDef = SyntheticDefinition(1, "ZOMBIE", 3);
        var waveRig = NewRig(assets, data, waveDef, 20261217u);
        if (waveRig is null) return;
        var (wruntime, wbridge, waudio, wlayer) = waveRig.Value;
        var wBase = waudio.CueLog.Count;
        var guard = 0;
        while (wruntime.AliveZombieCount < 3 && guard++ < 30) wruntime.Step();
        Check("script wave of 3 Z_01 spawned on-board in the real runtime", wruntime.AliveZombieCount == 3,
            $"alive={wruntime.AliveZombieCount} steps={guard}");
        Check("wave spawn emits no zombie_spawned and no immediate groan",
            !waudio.CueLog.Skip(wBase).Contains("zombie_spawned") &&
            !waudio.CueLog.Skip(wBase).Any(c => c is "zombie_groan" or "zombie_brains"),
            "waveCues=[" + string.Join(",", waudio.CueLog.Skip(wBase)) + "]");
        for (var i = 0; i < 300; i++) wruntime.Step();
        Check("no zombie_spawned cue during 300 further wave ticks", !waudio.CueLog.Skip(wBase).Contains("zombie_spawned"));
        wbridge.Clear(); wlayer.QueueFree();
        bridge.Clear(); layer.QueueFree();
    }

    private static LevelDefinition SyntheticDefinition(int firstCountdown, string zombie, int count = 1) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = "r43-groan-synthetic",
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
            FirstCountdown = firstCountdown,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = firstCountdown, Flag = false, HugeWave = false, Zombies = Enumerable.Repeat(zombie, count).ToList() },
            },
        },
    };

    private (LevelRuntime Runtime, ActorSceneBridge Bridge, LevelAudioBridge Audio, Node2D Layer)? NewRig(
        LevelAssets assets, GameData data, LevelDefinition definition, uint seed)
    {
        try
        {
            var plan = LevelInterpreter.Interpret(definition, data);
            var layer = new Node2D { Name = "GroanR43Layer_" + seed };
            AddChild(layer);
            var bridge = new ActorSceneBridge(assets);
            var audio = new LevelAudioBridge(this);
            var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
                seed: seed, playerName: "GroanR43", deferStartupAudio: false,
                chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
                chooserPolicy: SeedChooserPolicyKind.UnlockCount);
            if (runtime.Phase == LevelPhase.Chooser)
                runtime.ConfirmChooser(new[] { "PEASHOOTER" });
            var guard = 0;
            while (runtime.Phase != LevelPhase.Battle && guard++ < 3000)
                runtime.Step();
            Check($"synthetic seed={seed} reached Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} guard={guard}");
            if (runtime.Phase != LevelPhase.Battle) return null;
            return (runtime, bridge, audio, layer);
        }
        catch (Exception ex)
        {
            Check("synthetic rig seed=" + seed + " built", false, ex.Message);
            return null;
        }
    }
}
