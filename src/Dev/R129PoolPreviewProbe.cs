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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r129 real-window SeedChooser verification for 3-1..3-10 (and a legacy 1-10 smoke).
/// Uses the real LevelScene / LevelRuntime / ActorSceneBridge / ReanimPlayer in a non-headless
/// Godot window with Engine.TimeScale=0, explicit chooser advance and no production-state edits.
/// For every pool level: checks the data/type plan, all actor states and clips, distinct 5x5
/// cells (Zamboni right column/no jitter, Pole Vaulter never front pool col), saves the real
/// chooser frame, then isolates each preview actor in the actual rendered frame to prove that
/// it has pixels inside the viewport (not only the old normal/cone pair). Closes and reopens
/// the level/same chooser; finally instantiates all 14 implemented zombie reanims off-screen.
/// </summary>
public partial class R129PoolPreviewProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r129-probe";
    private string _tag = "r129";
    private string _locale = "en";
    private uint _seed = 20261213u;
    private string _levels = "3-1,3-2,3-3,3-4,3-5,3-6,3-7,3-8,3-9,3-10";
    private bool _reopen = true;
    private int _passed, _failed;

    private static readonly Dictionary<string, (string Body, string[] Idle, string KeyTrack)> VisualSpecs = new()
    {
        ["Z_01"] = ("Zombie", new[] { "anim_idle", "anim_idle2" }, ""),
        ["Z_02"] = ("Zombie", new[] { "anim_idle", "anim_idle2" }, "anim_cone"),
        ["Z_03"] = ("Zombie", new[] { "anim_idle", "anim_idle2" }, "anim_bucket"),
        ["Z_05"] = ("Zombie_polevaulter", new[] { "anim_idle" }, ""),
        ["Z_06"] = ("Zombie_paper", new[] { "anim_idle" }, "Zombie_paper_paper"),
        ["Z_08"] = ("Zombie_football", new[] { "anim_idle" }, "zombie_football_helmet"),
        ["Z_12"] = ("Zombie_snorkle", new[] { "anim_idle" }, ""),
        ["Z_13"] = ("Zombie_zamboni", new[] { "anim_drive" }, "Zombie_zamboni_1"),
        ["Z_15"] = ("Zombie_dolphinrider", new[] { "anim_idle" }, "Zombie_dolphinrider_dolphinbody1"),
        // r144: StageHasPool forced Ducky preview reuses the Zombie reanim and its always-active
        // ducky type arm; the key track proves the ducky tube is visible in the real window.
        ["Z_11"] = ("Zombie", new[] { "anim_idle", "anim_idle2" }, "Zombie_duckytube"),
    };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string JoinSeq(IEnumerable<string> items) => string.Join(",", items);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R129 PASS " : "R129 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R129 LOG " + s);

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

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--locale=", StringComparison.Ordinal)) _locale = arg[9..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--levels=", StringComparison.Ordinal)) _levels = arg[9..];
            else if (arg.StartsWith("--reopen=", StringComparison.Ordinal)) _reopen = !string.Equals(arg[9..], "false", StringComparison.OrdinalIgnoreCase);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int ordinal)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Distinct().ToList();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = _locale, ["Level"] = ordinal, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 3,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootChooserAsync(string levelId, bool chooser = true)
    {
        var data = GameDataLoader.LoadEmbedded();
        var level = data.Levels.First(entry => entry.Definition.Id == levelId).Definition;
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r129_" + levelId.Replace('-', '_') + "_" + _tag, level.Index));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        if (chooser)
        {
            rt.SeekTo(rt.IntroEndTick);
            await Frames(2);
            typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 300 });
            await Frames(2);
        }
        else
        {
            // No interactive chooser (legacy 1-10; 3-5/3-10 conveyor since R5-P3): the street
            // group is visible during the intro preview hold (camera 380). CutScene's pan-left
            // start is 4500 ms + mCrazyDaveTime (daveShift); R129 previously used raw 4500 and
            // for 3-5 (dave 701 → shift 2500) landed at effective tick 2000, camera -126, so
            // all 14 masks were empty. Seek to the effective 4500 hold in absolute timeline.
            var daveShift = Fld<int>(rt, "_daveShiftTicks");
            rt.SeekTo(4500 + daveShift);
            await Frames(2);
        }
        return (scene, rt);
    }

    private async Task<Image> GrabImageAsync()
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("null viewport image");
    }

    private async Task<Image> CaptureAsync(string name)
    {
        var image = await GrabImageAsync();
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static List<Actor> PreviewActors(LevelScene scene)
    {
        var bridge = Fld<ActorSceneBridge>(scene, "_bridge");
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(bridge)!;
        var result = new List<Actor>();
        foreach (DictionaryEntry entry in actors)
            if (entry.Value is Actor actor && actor.State.IsPreview) result.Add(actor);
        return result.OrderBy(actor => actor.Handle).ToList();
    }

    private static string ChooserUiPhase(LevelScene scene) =>
        typeof(LevelScene).GetField("_chooserUiPhase", Flags)?.GetValue(scene)?.ToString() ?? "?";

    private sealed class PixelMask
    {
        public byte[] Bits = Array.Empty<byte>();
        public int Width, Height, Pixels, MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1, BoundaryHits, RightHits, BottomHits, LeftHits, TopHits;
        public string Box => Pixels == 0 ? "empty" : $"({MinX},{MinY})-({MaxX},{MaxY})";
    }

    private static PixelMask MeasureMask(byte[] data, byte[] baseline, int width, int height)
    {
        var channels = data.Length / Math.Max(1, width * height);
        if (baseline.Length != data.Length || channels < 3) return new PixelMask { Width = width, Height = height };
        var bits = new byte[width * height];
        var mask = new PixelMask { Bits = bits, Width = width, Height = height };
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var p = y * width + x;
            var i = p * channels;
            var different = false;
            for (var c = 0; c < channels; c++)
                if (data[i + c] != baseline[i + c]) { different = true; break; }
            if (!different) continue;
            bits[p] = 1;
            mask.Pixels++;
            if (x < mask.MinX) mask.MinX = x;
            if (x > mask.MaxX) mask.MaxX = x;
            if (y < mask.MinY) mask.MinY = y;
            if (y > mask.MaxY) mask.MaxY = y;
            if (x == 0 || x == width - 1 || y == 0 || y == height - 1) mask.BoundaryHits++;
            if (x == width - 1) mask.RightHits++;
            if (y == height - 1) mask.BottomHits++;
            if (x == 0) mask.LeftHits++;
            if (y == 0) mask.TopHits++;
        }
        return mask;
    }

    /// <summary>R5-P3/R7-P1/R10-P1 source-derived boundary allowance. The source
    /// (CutScene.cpp 130-180,219-264; PlaceAZombie 141/178-179) has no "silhouette must not
    /// touch viewport edge" rule. It legally places previews in street grid columns/rows
    /// 0..4 (ordinary types; rightmost column forbids row0; pool forbids column0).
    /// Two viewport-neighbour edges are therefore source-legal:
    ///  - RIGHT edge: only for the rightmost street column (gridX==gridColumns-1), where
    ///    X=4*56+830+Rand(15)=1054..1068 and wide silhouettes may reach viewport right
    ///    (R7-P1: 3-2 Z_08 Football at (4,3) X=1058; bbox right799/1279).
    ///  - BOTTOM edge: only for the bottom street row (gridY==gridRows-1), where
    ///    Y=gridY*90+70+(odd col?+30)+Rand(15) is the stage foot line and silhouettes may
    ///    reach viewport bottom (R10-P1: 3-7 Z_12 Snorkel at col3 bottom row; bottom=599/719).
    /// Both are allowed for ANY actor type in that slot (no actor-id/px-magic exception).
    /// LEFT/TOP contacts and RIGHT/BOTTOM contacts from non-matching rows/columns still fail.
    /// The real visibility assertion (pixels>=60, all planned actors visible) stays intact.
    /// Caller passes the actor's real street slot column+row and the data grid size.</summary>
    private static bool PreviewBoundaryAllowed(int slotColumn, int slotRow, int gridColumns, int gridRows, PixelMask mask)
    {
        if (mask.LeftHits > 0 || mask.TopHits > 0) return false;
        if (mask.RightHits > 0 && slotColumn != gridColumns - 1) return false;
        if (mask.BottomHits > 0 && slotRow != gridRows - 1) return false;
        return true;
    }

    private async Task<List<PixelMask>> MeasurePreviewPixelsAsync(string levelId, List<Actor> actors, Image finalImage, LevelRuntime rt)
    {
        foreach (var actor in actors) actor.Visible = false;
        var baseline = await GrabImageAsync();
        var baselineData = baseline.GetData();
        int width = finalImage.GetWidth(), height = finalImage.GetHeight();
        Check($"{levelId} pixel baseline dimensions", baseline.GetWidth() == width && baseline.GetHeight() == height &&
              baselineData.Length == width * height * 4, $"shot={width}x{height} bytes={baselineData.Length}");
        var masks = new List<PixelMask>(actors.Count);
        for (var i = 0; i < actors.Count; i++)
        {
            actors[i].Visible = true;
            var image = await GrabImageAsync();
            var mask = MeasureMask(image.GetData(), baselineData, width, height);
            masks.Add(mask);
            actors[i].Visible = false;
            var actor = actors[i];
            var slotColumn = i < rt.StreetSlots.Count ? rt.StreetSlots[i].Column : -1;
            var slotRow = i < rt.StreetSlots.Count ? rt.StreetSlots[i].Row : -1;
            var grid = rt.Definition.Intro!.StreetZombies!;
            Check($"{levelId} visible pixels {actor.State.ActorId.Value}#{i}", mask.Pixels >= 60 && PreviewBoundaryAllowed(slotColumn, slotRow, grid.GridColumns, grid.GridRows, mask),
                $"pixels={mask.Pixels} bbox={mask.Box} boundaryHits={mask.BoundaryHits} rightHits={mask.RightHits} bottomHits={mask.BottomHits} leftHits={mask.LeftHits} topHits={mask.TopHits} col={slotColumn} row={slotRow}");
        }
        foreach (var actor in actors) actor.Visible = true;
        await Frames(2);
        var union = new byte[width * height];
        int unionCount = 0, overlap = 0, maxCover = 0, sum = masks.Sum(mask => mask.Pixels);
        foreach (var mask in masks)
            for (var p = 0; p < union.Length; p++)
                if (mask.Bits[p] != 0)
                {
                    if (union[p] == 0) unionCount++;
                    else if (union[p] == 1) overlap++;
                    if (++union[p] > maxCover) maxCover = union[p];
                }
        L($"pixels level={levelId} shot={width}x{height} actors={actors.Count} sumMaskPixels={sum} unionPixels={unionCount} " +
          $"overlapPixels={overlap} maxCover={maxCover} overlapPct={F(100f * overlap / Math.Max(1, unionCount))}");
        Check($"{levelId} non-empty isolated actor mask union", unionCount > 0 && sum > 0, $"union={unionCount} sum={sum}");
        return masks;
    }

    /// <summary>R6-P1: the old ExpectedPoolMix arrays were a default-seed (20261213) snapshot
    /// and failed on seed 424243. Recompute the expected preview mix from the ACTUAL composed
    /// wave table of this run (rt.WaveZombiePlan) using CutScene::PlaceStreetZombies 505-591:
    /// count all waves skipping FLAG, non-stormy YETI and pool BOBSLED; Bungee/Bobsled cap 1;
    /// StageHasPool forces DUCKY_TUBE count=1 (total already fixed); capacity comes from the
    /// level's streetZombies.capacity (10/15 LittleTrouble/18 MiniBoss data); large pass
    /// (Zamboni) places one first; small pass in ascending TypeIndex does clamp(count*cap/total,
    /// 1, count). This is an independent source-formula expectation, not a copy of plan.Entries.</summary>
    private static List<(string Id, int Count)> ExpectedPoolMixForCurrentSeed(LevelRuntime rt)
    {
        var data = rt.Data;
        var street = rt.Definition.Intro!.StreetZombies!;
        var flagType = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        var bungeeType = data.GetZombie("BUNGEE_ZOMBIE").TypeIndex;
        var counts = new Dictionary<int, int>();
        var total = 0;
        foreach (var wave in rt.WaveZombiePlan)
        foreach (var typeIndex in wave)
        {
            if (typeIndex == flagType) continue;
            if (!rt.IsStormyNight && typeIndex == StreetPreviewRules.LegacyZombieYeti) continue;
            if (StreetPreviewRules.IsSkippedPoolCandidate(typeIndex)) continue; // pool BOBSLED
            counts[typeIndex] = counts.TryGetValue(typeIndex, out var c) ? c + 1 : 1;
            total++;
            if (typeIndex == bungeeType || typeIndex == StreetPreviewRules.LegacyZombieBobsled) counts[typeIndex] = 1;
        }
        counts[StreetPreviewRules.LegacyZombieDuckyTube] = 1; // 555-558 StageHasPool overwrite
        var result = new List<(string Id, int Count)>();
        foreach (var pair in counts.OrderBy(p => p.Key))
            if (StreetPreviewRules.IsLargeStreetPreviewZombie(pair.Key) && pair.Value > 0)
                result.Add((data.GetZombie(pair.Key).ActorId, 1));
        foreach (var pair in counts.OrderBy(p => p.Key))
        {
            if (StreetPreviewRules.IsLargeStreetPreviewZombie(pair.Key) || pair.Value <= 0) continue;
            var n = Math.Clamp(pair.Value * street.Capacity / Math.Max(1, total), 1, pair.Value);
            result.Add((data.GetZombie(pair.Key).ActorId, n));
        }
        return result;
    }

    private async Task<(int Count, string Ids, string Slots)> VerifyPoolAsync(string levelId, LevelScene scene, LevelRuntime rt)
    {
        var data = rt.Data;
        var level = rt.Definition;
        var plan = rt.StreetPreview ?? throw new InvalidOperationException("no StreetPreview");
        var street = level.Intro!.StreetZombies!;
        var allowedIds = level.AllowedZombies.Select(id => data.GetZombie(id).ActorId).ToArray();
        Check($"{levelId} data types == AllowedZombies actor ids", street.Types.SequenceEqual(allowedIds),
            $"allowed=[{JoinSeq(allowedIds)}] types=[{JoinSeq(street.Types)}]");
        // R5-P3: 3-5 (LittleTrouble conveyor) and 3-10 (MiniBoss conveyor) have no interactive
        // chooser in current data. For them assert the actual non-chooser intro preview state;
        // chooser levels keep the original real+interactive assertion unchanged.
        var chooserLevel = rt.ChooserEnabled;
        var realInteractiveOrConveyor = DisplayServer.GetName() != "headless" &&
            (chooserLevel
                ? rt.Phase == LevelPhase.Chooser && ChooserUiPhase(scene) == "Interactive"
                : rt.Phase == LevelPhase.Intro && !rt.UsesSeedChooser && rt.IsConveyorActive && ChooserUiPhase(scene) != "Interactive");
        Check($"{levelId} preview real+{(chooserLevel ? "chooser interactive" : "conveyor-intro no-chooser")}+english",
            realInteractiveOrConveyor && !rt.Assets.Localization.IsChinese,
            $"display={DisplayServer.GetName()} phase={rt.Phase} chooser={chooserLevel} usesChooser={rt.UsesSeedChooser} conveyor={rt.IsConveyorActive} ui={ChooserUiPhase(scene)} zh={rt.Assets.Localization.IsChinese} tick={rt.TimelineTick} camera={rt.CameraX:F1} introEnd={rt.IntroEndTick}");
        // R6-P1: expected mix is recomputed from the current seed's composed wave table via
        // the source formula; no default-seed hardcoded snapshot. (Previously 9 mix + 9 reopen
        // failures on seed 424243 because ExpectedIds returned the default-seed actor list.)
        var expectedMixEntries = ExpectedPoolMixForCurrentSeed(rt);
        var expectedIds = string.Join(",", expectedMixEntries.SelectMany(part => Enumerable.Repeat(part.Id, part.Count)));
        var expectedMix = string.Join(",", expectedMixEntries.Select(part => $"{part.Id}x{part.Count}"));
        var actualMix = string.Join(",", plan.Entries.Where(entry => entry.Count > 0).Select(entry => $"{entry.ActorId}x{entry.Count}"));
        Check($"{levelId} plan mix equals source-formula recomputation for current seed", actualMix == expectedMix && string.Join(",", plan.ActorIds) == expectedIds,
            $"seed={_seed} count={plan.Count} mix=[{actualMix}] expected=[{expectedMix}]");
        var bobsledType = data.GetZombie("ZOMBIE_BOBSLED_TEAM").TypeIndex;
        var rawBobsled = rt.WaveZombiePlan.Sum(wave => wave.Count(type => type == bobsledType));
        Check($"{levelId} Bobsled is present in raw waves but absent from preview", !plan.ActorIds.Contains("Z_14") &&
            !plan.CandidateCounts.ContainsKey(bobsledType) && (allowedIds.Contains("Z_14") ? rawBobsled > 0 : true),
            $"rawBobsled={rawBobsled} planBobsled={plan.ActorIds.Count(id => id == "Z_14")} candidates={plan.TotalCandidateCount}/{plan.CandidateCount}");
        var shownKinds = plan.ActorIds.Distinct().ToArray();
        var expectedKinds = allowedIds.Where(id => id != "Z_14").ToArray();
        Check($"{levelId} every allowed implemented non-Bobsled type is planned", expectedKinds.All(kind => shownKinds.Contains(kind)),
            $"kinds=[{JoinSeq(shownKinds)}] expected=[{JoinSeq(expectedKinds)}]");
        Check($"{levelId} plan totals are internally consistent", plan.Count == plan.ActorIds.Count && plan.Count == plan.Entries.Sum(e => e.Count) &&
            plan.TotalCandidateCount == plan.CandidateTypeIndices.Count && plan.TotalCandidateCount == plan.CandidateCounts.Values.Sum() && plan.TotalCandidateCount == plan.CandidateCount,
            $"count={plan.Count} candidateTotal={plan.TotalCandidateCount} entriesSum={plan.Entries.Sum(e => e.Count)}");
        var zamboni = plan.Entries.SingleOrDefault(entry => StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex));
        if (expectedKinds.Contains("Z_13"))
        {
            Check($"{levelId} Zamboni is the one large preview placed first", zamboni != null && zamboni.Count == 1 && zamboni.DerivedCount == 1 &&
                zamboni.CandidateCount > 0 && plan.ActorIds[0] == "Z_13", $"entry={(zamboni == null ? "missing" : $"{zamboni.ActorId}x{zamboni.Count}(c={zamboni.CandidateCount})")} first={plan.ActorIds[0]}");
        }

        var actors = PreviewActors(scene);
        Check($"{levelId} actor nodes equal plan in order", actors.Count == plan.Count && rt.PreviewHandles.Count == plan.Count &&
            actors.Select(a => a.State.ActorId.Value).SequenceEqual(plan.ActorIds) &&
            rt.PreviewHandles.Select(h => h.ActorId).SequenceEqual(plan.ActorIds), $"actors={actors.Count} plan={plan.Count} handles={rt.PreviewHandles.Count}");
        var cells = new HashSet<(int, int)>();
        var slotsOk = true; var slotDetail = "";
        for (var i = 0; i < actors.Count; i++)
        {
            var actor = actors[i];
            var s = actor.State;
            var id = s.ActorId.Value;
            var slot = rt.StreetSlots[i];
            var col = slot.Column; var row = slot.Row;
            var distinct = cells.Add((col, row));
            var inside = col >= 0 && col < street.GridColumns && row >= 0 && row < street.GridRows && !(col == 4 && row == 0);
            var matches = Math.Abs(s.X - slot.X) < 0.01f && Math.Abs(s.Y - slot.Y) < 0.01f &&
                          Math.Abs(actor.Position.X - s.X) < 0.01f && Math.Abs(actor.Position.Y - s.Y) < 0.01f;
            var baseX = street.OriginX + col * street.StepX;
            var baseY = street.OriginY + row * street.StepY + (col % 2 == 1 ? street.OddColumnYOffset : 0);
            bool jitterOk;
            if (id == "Z_13")
            {
                jitterOk = col == 4 && row >= 1 && Math.Abs(slot.X - (baseX - 52)) < 0.01f && Math.Abs(slot.Y - (baseY - 10)) < 0.01f;
            }
            else
            {
                // r132 LittleTrouble (3-5): jitterMin = street.JitterOffsetX/Y = -25 with
                // jitterX/Y=50 → slot ∈ [base-25, base+25); regular 15-arg layouts default 0.
                // Source LevelSceneMath.ApplyStreetZombieJitter: x=baseX+jitterMinX+Rand(jitterX),
                // y=baseY+jitterMinY+Rand(jitterY). This is data-driven, not a 3-5 special case.
                var minX = baseX + street.JitterOffsetX;
                var minY = baseY + street.JitterOffsetY;
                jitterOk = slot.X >= minX && slot.X < minX + street.JitterX && slot.Y >= minY && slot.Y < minY + street.JitterY;
                if (id == "Z_05") jitterOk &= col >= 2;
            }
            var ok = distinct && inside && matches && jitterOk;
            if (!ok) { slotsOk = false; slotDetail += $" #{i}:{id}@({col},{row}) state=({F(s.X)},{F(s.Y)}) slot=({F(slot.X)},{F(slot.Y)}) distinct={distinct} inside={inside} matches={matches} jitter={jitterOk};"; }
            var spec = VisualSpecs[id];
            var body = actor.Sprite?.Body;
            var anim = body?.CurrentAnimation?.Name ?? "";
            var tracks = body?.GetVisibleTrackNames() ?? new List<string>();
            var tracksOk = string.IsNullOrEmpty(spec.KeyTrack) || tracks.Any(track => string.Equals(track, spec.KeyTrack, StringComparison.OrdinalIgnoreCase));
            var okVisual = s.IsPreview && s.IsZombie && s.IsAlive && actor.Visible && !s.AiEnabled && s.Row == -2 &&
                           body != null && body.Definition?.Name == spec.Body && spec.Idle.Contains(anim) && (body.LastDrawnPartCount >= 10) && tracksOk;
            Check($"{levelId} preview actor {id}#{i} state+reanim", okVisual,
                $"actor={id} cell=({col},{row}) state=({F(s.X)},{F(s.Y)}) body={body?.Definition?.Name} anim={anim} frame={body?.CurrentGlobalFrame} parts={body?.LastDrawnPartCount} tracks={tracks.Count} keyTrack={(string.IsNullOrEmpty(spec.KeyTrack) ? "-" : tracksOk.ToString())}");
            L($"actor level={levelId} i={i} id={id} legacy={s.Definition.LegacyIndex} body={body?.Definition?.Name} anim={anim} cell=({col},{row}) x={F(s.X)} y={F(s.Y)} parts={body?.LastDrawnPartCount} tracks=[{JoinSeq(tracks)}]");
        }
        Check($"{levelId} distinct valid cells + expected slot geometry", slotsOk && cells.Count == actors.Count,
            $"cells={cells.Count}/{actors.Count} slots=[{JoinSeq(rt.StreetSlots.Select(s => $"({s.Column},{s.Row})@{F(s.X)},{F(s.Y)}"))}]{slotDetail}");

        var finalImage = await CaptureAsync(levelId + "_chooser");
        var masks = await MeasurePreviewPixelsAsync(levelId, actors, finalImage, rt);
        Check($"{levelId} all planned actors have visible pixels", masks.Count == actors.Count && masks.All(mask => mask.Pixels >= 60),
            $"masks=[{JoinSeq(masks.Select((m, i) => $"{actors[i].State.ActorId.Value}:{m.Pixels}"))}]");
        var boundaryViolations = Enumerable.Range(0, actors.Count)
            .Where(i => !PreviewBoundaryAllowed(rt.StreetSlots[i].Column, rt.StreetSlots[i].Row, street.GridColumns, street.GridRows, masks[i])).ToList();
        Check($"{levelId} boundary contact only source-legal edges (rightmost column right edge; bottom row bottom edge; any actor type)",
            boundaryViolations.Count == 0,
            $"edgeHits=[{JoinSeq(masks.Select(m => m.BoundaryHits.ToString(CultureInfo.InvariantCulture)))}] rightHits=[{JoinSeq(masks.Select(m => m.RightHits.ToString(CultureInfo.InvariantCulture)))}] bottomHits=[{JoinSeq(masks.Select(m => m.BottomHits.ToString(CultureInfo.InvariantCulture)))}] violations=[{JoinSeq(boundaryViolations.Select(i => actors[i].State.ActorId.Value + '#' + i))}]");
        var observation = (plan.Count, expectedIds, JoinSeq(rt.StreetSlots.Select(s => $"{s.Column},{s.Row}@{F(s.X)},{F(s.Y)}")));
        L($"plan level={levelId} count={plan.Count} kinds={shownKinds.Length} kinds=[{JoinSeq(shownKinds)}] entrants=[{string.Join(";", plan.Entries.Select(e => $"{e.ActorId}:{e.Count}/{e.CandidateCount}"))}] candidates={plan.CandidateCount}/{plan.TotalCandidateCount} rawBobsled={rawBobsled}");
        return observation;
    }

    private async Task VerifyLegacyAsync(string levelId, LevelScene scene, LevelRuntime rt)
    {
        var plan = rt.StreetPreview ?? throw new InvalidOperationException("legacy preview missing");
        var actors = PreviewActors(scene);
        // r149/R4-D2: 1-10 is the adventure MiniBoss level 10 and takes capacity 18
        // (CutScene.cpp 566-569). Source count 15 = Z_01x6, Z_02x5, Z_05x2, Z_03x2.
        var expected = levelId == "1-10"
            ? new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_02", "Z_02", "Z_02", "Z_02", "Z_02", "Z_05", "Z_05", "Z_03", "Z_03" }
            : Array.Empty<string>();
        var ok = rt.Phase == LevelPhase.Intro && actors.Count == plan.Count &&
                 actors.Select(a => a.State.ActorId.Value).SequenceEqual(plan.ActorIds) &&
                 (expected.Length == 0 || plan.ActorIds.SequenceEqual(expected));
        Check($"{levelId} legacy chooser plan/actors intact", ok, $"phase={rt.Phase} plan=[{JoinSeq(plan.ActorIds)}] actors={actors.Count} allowed=[{JoinSeq(rt.Definition.AllowedZombies)}]");
        var finalImage = await CaptureAsync(levelId + "_chooser");
        var masks = await MeasurePreviewPixelsAsync(levelId, actors, finalImage, rt);
        Check($"{levelId} legacy actors visible in real window", masks.Count == actors.Count && masks.All(mask => mask.Pixels >= 60),
            $"masks=[{JoinSeq(masks.Select((m, i) => $"{actors[i].State.ActorId.Value}:{m.Pixels}"))}]");
    }

    private async Task SweepImplementedReanimsAsync(LevelRuntime rt)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var implementedCount = catalog.Zombies.Count(zombie => zombie.Status == ActorImplementationStatus.Implemented);
        var library = rt.Assets.ReanimLibrary ?? throw new InvalidOperationException("no reanim library");
        var layer = new Node2D { Name = "R129CatalogSweep", Visible = false };
        AddChild(layer);
        var count = 0; var good = 0;
        foreach (var definition in catalog.Zombies.Where(zombie => zombie.Status == ActorImplementationStatus.Implemented))
        {
            count++;
            var actor = Actor.Spawn(new ActorId(definition.Id), catalog, library, 900f, 100f, -2, 0,
                aiEnabled: false, isPreview: true, host: new NullActorHost(_seed), parent: layer);
            await Frames(1);
            var body = actor.Sprite?.Body;
            var tracks = body?.GetVisibleTrackNames() ?? new List<string>();
            var clip = body?.CurrentAnimation?.Name ?? "";
            var ok = definition.Reanim is not null && body?.Definition?.Name == definition.Reanim.Body && clip.Length > 0 && tracks.Count > 0;
            if (ok) good++;
            Check($"catalog implemented reanim {definition.Id} {definition.LegacyId}", ok,
                $"body={body?.Definition?.Name} clip={clip} tracks={tracks.Count} parts={body?.LastDrawnPartCount}");
            actor.QueueFree();
        }
        layer.QueueFree();
        await Frames(2);
        Check($"all {implementedCount} implemented zombie reanims load and instantiate", count == implementedCount && good == implementedCount, $"good={good}/{count}");
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            GD.Print($"R129 BEGIN tag={_tag} seed={_seed} locale={_locale} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize().X}x{DisplayServer.WindowGetSize().Y}");
            var data = GameDataLoader.LoadEmbedded();
            var swept = false;
            foreach (var levelId in _levels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var isPoolLevel = levelId.StartsWith("3-", StringComparison.Ordinal);
                var defForChooser = data.Levels.First(entry => entry.Definition.Id == levelId).Definition;
                // R5-P3: data, not the "3-*" prefix, decides whether a real chooser exists.
                // 3-5/3-10 seedBank.mode=conveyor; they are captured in the Intro preview.
                var poolChooserLevel = isPoolLevel && string.Equals(defForChooser.SeedBank?.Mode, "chooser", StringComparison.OrdinalIgnoreCase);
                var (scene, rt) = await BootChooserAsync(levelId, chooser: poolChooserLevel);
                var visible = GetViewport().GetVisibleRect().Size;
                var size = DisplayServer.WindowGetSize();
                GD.Print($"R129 WINDOW level={levelId} display={DisplayServer.GetName()} window={size.X}x{size.Y} visible={F(visible.X)}x{F(visible.Y)} tag={_tag} locale={_locale}");
                if (isPoolLevel)
                {
                    var observation = await VerifyPoolAsync(levelId, scene, rt);
                    if (!swept) { await SweepImplementedReanimsAsync(rt); swept = true; }
                    scene.QueueFree();
                    await Frames(6);
                    if (_reopen)
                    {
                        var (scene2, rt2) = await BootChooserAsync(levelId, chooser: poolChooserLevel);
                        var plan2 = rt2.StreetPreview ?? throw new InvalidOperationException("reopen preview missing");
                        var actors2 = PreviewActors(scene2);
                        var ids2 = string.Join(",", plan2.ActorIds);
                        var slots2 = string.Join(",", rt2.StreetSlots.Select(s => $"{s.Column},{s.Row}@{F(s.X)},{F(s.Y)}"));
                        var chooserState2 = poolChooserLevel
                            ? rt2.Phase == LevelPhase.Chooser && ChooserUiPhase(scene2) == "Interactive"
                            : rt2.Phase == LevelPhase.Intro && !rt2.UsesSeedChooser && rt2.IsConveyorActive && ChooserUiPhase(scene2) != "Interactive";
                        var ok = chooserState2 && plan2.Count == observation.Count &&
                                 ids2 == observation.Ids && slots2 == observation.Slots && actors2.Count == observation.Count &&
                                 actors2.Select(a => a.State.ActorId.Value).SequenceEqual(plan2.ActorIds) &&
                                 actors2.All(a => a.Visible && a.State.IsAlive && a.Sprite?.Body?.CurrentAnimation?.Name is { Length: > 0 });
                        Check($"{levelId} close/reopen same preview (chooser or conveyor intro)", ok, $"oldCount={observation.Count} newCount={plan2.Count} actors={actors2.Count} ui={ChooserUiPhase(scene2)} sameSlots={slots2 == observation.Slots}");
                        await CaptureAsync(levelId + "_reopen_chooser");
                        scene2.QueueFree();
                        await Frames(6);
                    }
                }
                else
                {
                    await VerifyLegacyAsync(levelId, scene, rt);
                    scene.QueueFree();
                    await Frames(6);
                }
            }
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R129 EXCEPTION " + ex);
        }
        GD.Print($"R129 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} window={DisplayServer.WindowGetSize().X}x{DisplayServer.WindowGetSize().Y} visible={GetViewport().GetVisibleRect().Size.X:F0}x{GetViewport().GetVisibleRect().Size.Y:F0}");
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
