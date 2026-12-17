using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r54 night-terrain probe: boots the REAL LevelScene/LevelRuntime for generic night levels
/// (no level-specific production branches) and verifies grave placement/occupancy, the night
/// sky-sun RNG gate, grave clearing, planting restrictions and conveyor grave-buster weights.
///   Godot_..._console.exe --path . --resolution 800x600 --fixed-fps 60 -- \
///     --scene=res://src/Dev/NightTerrainR54Probe.tscn --night-out=work/night-r54
/// </summary>
public partial class NightTerrainR54Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/night-r54";
    private int _passed;
    private int _failed;
    private int _captures;
    private bool _canCapture;
    private bool _finished;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => RawField(target, name) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--night-out=", StringComparison.Ordinal))
                _outDir = raw["--night-out=".Length..];
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        _canCapture = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        GD.Print($"R54 NIGHT PROBE start out={_outDir} display={DisplayServer.GetName()} capture={_canCapture}");
        _ = RunAsync();
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R54 NIGHT PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R54 NIGHT FAIL " + name + " detail=" + detail);
        }
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R54 NIGHT SUMMARY pass={_passed} fail={_failed} captures={_captures}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "NightR54Probe",
            ["Language"] = "en",
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync(string levelId, int profileLevel)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("profile_" + levelId.Replace('-', '_'), profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
        return (level, runtime);
    }

    private static void SelectSix(LevelRuntime runtime, bool includeGraveBuster = false)
    {
        var pool = runtime.ChooserPoolSeedIds.ToList();
        if (includeGraveBuster)
        {
            var grave = pool.First(id => string.Equals(id, "GRAVE_BUSTER", StringComparison.OrdinalIgnoreCase));
            var rest = pool.Where(id => !string.Equals(id, "GRAVE_BUSTER", StringComparison.OrdinalIgnoreCase)).Take(5).ToList();
            rest.Add(grave);
            runtime.ConfirmChooser(rest);
        }
        else
        {
            runtime.ConfirmChooser(pool.Take(6).ToList());
        }
    }

    private static int AdvanceTimelineToBattle(LevelRuntime runtime, bool includeGraveBuster, out ulong hashBeforeBattle)
    {
        hashBeforeBattle = 0;
        var rng = Field<Mt19937>(runtime, "_rng")!;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 20000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
                SelectSix(runtime, includeGraveBuster);
            if (runtime.Phase == LevelPhase.ReadySetPlant)
                hashBeforeBattle = rng.StateHash();
            runtime.Step();
        }
        return guard;
    }

    private async Task<Image?> CaptureAsync(LevelScene level, string fileName)
    {
        if (!_canCapture) return null;
        await NextFrames(2);
        var texture = GetViewport().GetTexture();
        var image = texture?.GetImage();
        if (image == null) return null;
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok) throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R54 NIGHT SHOT {fileName} path={path}");
        return image;
    }

    private static void Close(LevelScene level)
    {
        level.QueueFree();
    }

    private void VerifyStaticPlans()
    {
        // Source-night.md table: per-level grave totals (A local binary). Test-only expectation table.
        var expected = new Dictionary<string, int>
        {
            ["2-1"] = 4, ["2-2"] = 4, ["2-3"] = 4, ["2-4"] = 7, ["2-5"] = 0,
            ["2-6"] = 7, ["2-7"] = 11, ["2-8"] = 7, ["2-9"] = 11, ["2-10"] = 13,
        };
        var data = GameDataLoader.LoadEmbedded();
        foreach (var pair in expected)
        {
            var id = pair.Key;
            var index = 10 + int.Parse(id.Split('-')[1]);
            var definition = data.GetLevelDefinition(index);
            Check($"plan {id} id/index", definition.Id == id && definition.Index == index, $"id={definition.Id} index={definition.Index}");
            var plan = LevelInterpreter.Interpret(definition, data);
            Check($"plan {id} terrain=night", plan.Terrain == TerrainKind.Night, plan.Terrain.ToString());
            Check($"plan {id} skySun=false", !plan.SkySunEnabled);
            Check($"plan {id} initialSkySunRoll=false", !plan.RollsInitialSkySun, $"roll={plan.RollsInitialSkySun}");
            if (id == "2-5")
            {
                Check("plan 2-5 whack no graves", plan.Graves.Count == 0 && plan.GraveRevealTicks == 0,
                    $"graves={plan.Graves.Count} reveal={plan.GraveRevealTicks}");
                continue;
            }
            Check($"plan {id} graves={pair.Value}", plan.Graves.Sum(s => s.Count) == pair.Value,
                $"sum={plan.Graves.Sum(s => s.Count)} cols=[{string.Join(",", plan.Graves.Select(s => $"{s.Column}:{s.Count}"))}]");
            Check($"plan {id} grave reveal=1000", plan.GraveRevealTicks == 1000, plan.GraveRevealTicks.ToString());
        }
        var def21 = data.GetLevelDefinition(11);
        Check("plan 2-1 columns 6:1,7:1,8:2",
            string.Join(",", def21.Graves!.Columns.Select(c => $"{c.Column}:{c.Count}")) == "6:1,7:1,8:2");
        var def28 = data.GetLevelDefinition(18);
        Check("plan 2-8 local 7-grave group 5:1,6:1,7:2,8:3",
            string.Join(",", def28.Graves!.Columns.Select(c => $"{c.Column}:{c.Count}")) == "5:1,6:1,7:2,8:3");
        var def210 = data.GetLevelDefinition(20);
        Check("plan 2-10 conveyor grave-buster condition",
            def210.ConveyorMode == "weighted_pool" && def210.Conveyor is { } conv &&
            conv.Pool.Any(entry => entry.CardId == "GRAVE_BUSTER" && entry.RequiresUncoveredGraves && entry.Weight == 20));
    }

    private async Task RunAsync()
    {
        try
        {
            VerifyStaticPlans();
            await RunLevel21Async();
            await RunLevel24GraveBusterAsync();
            await RunLevel210ConveyorAsync();
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R54 NIGHT EXCEPTION " + exception);
        }
        Finish();
    }

    private async Task RunLevel21Async()
    {
        var (level, rt) = await BootAsync("2-1", 12);
        Check("2-1 boot intro", rt.Phase == LevelPhase.Intro && rt.TimelineTick == 0, $"phase={rt.Phase} tick={rt.TimelineTick}");
        Check("2-1 Dave first-201 tutorial active with +2500 cutscene shift",
            rt.DaveAvailable && rt.DaveVariantId == "first-201" && rt.DaveShiftTicks == 2500 && rt.IntroEndTick == 8500,
            $"available={rt.DaveAvailable} variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} introEnd={rt.IntroEndTick}");
        Check("2-1 UsesSkySun=false and no initial sky roll", !rt.UsesSkySun && !rt.Plan.RollsInitialSkySun, $"planSkySun={rt.Plan.SkySunEnabled} planRoll={rt.Plan.RollsInitialSkySun} planTerrain={rt.Plan.Terrain}");
        Check("2-1 grave count 4 at init", rt.GraveCount == 4, $"graves={rt.GraveCount}");
        var sites = rt.Graves.ToList();
        Check("2-1 grave columns 6x1 7x1 8x2",
            sites.Count(g => g.Column == 6) == 1 && sites.Count(g => g.Column == 7) == 1 && sites.Count(g => g.Column == 8) == 2,
            string.Join(",", sites.Select(g => $"({g.Column},{g.Row}){g.Counter}")));
        Check("2-1 grave positions unique", sites.Select(g => (g.Column, g.Row)).Distinct().Count() == 4);
        Check("2-1 grave counters initial negative", sites.All(g => g.Counter is <= 0 and >= -49),
            string.Join(",", sites.Select(g => g.Counter)));
        Check("2-1 graveless disabled before reveal", !rt.GravesEnabled && !sites.Any(g => g.IsVisible));
        Check("2-1 timeline reveal window shifted by Dave +2500", rt.GraveRevealStartTick == 8500 && rt.GraveRevealEndTick == 9500,
            $"start={rt.GraveRevealStartTick} end={rt.GraveRevealEndTick}");

        // Drive the real first-adventure 2-1 flow: Dave 201..207 advances through the public
        // dialogue API (the GUI click path is covered by R67DaveProbe), then normal chooser.
        var guard = 0;
        while (rt.TimelineTick < rt.IntroEndTick && rt.Phase != LevelPhase.Battle && guard++ < 6000)
        {
            if (rt.Phase == LevelPhase.Chooser && !rt.ChooserConfirmed)
            {
                SelectSix(rt);
                continue;
            }
            if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive)
            {
                rt.AdvanceDaveDialogue();
                continue;
            }
            rt.Step();
        }
        GD.Print($"R54 NIGHT CHECKPOINT after intro: phase={rt.Phase} timeline={rt.TimelineTick} enabled={rt.GravesEnabled} counters=[{string.Join(",", rt.Graves.Select(g => g.Counter))}]");
        Check("2-1 graves enabled at Dave-shifted intro end 8500", rt.GravesEnabled && rt.TimelineTick == 8500, $"timeline={rt.TimelineTick} phase={rt.Phase}");
        // Capture the grave rise mid-animation (~8930 timeline, counters partially risen).
        while (rt.TimelineTick < 8930 && rt.Phase is LevelPhase.Intro or LevelPhase.LawnLay && guard++ < 3000)
            rt.Step();
        Check("2-1 graves visibly rising mid-reveal", rt.Graves.Any(g => g.IsVisible && !g.IsFullyRisen),
            $"tick={rt.TimelineTick} counters=[{string.Join(",", rt.Graves.Select(g => g.Counter))}]");
        await CaptureAsync(level, "2-1_graves_rising.png");

        var rng = Field<Mt19937>(rt, "_rng")!;
        ulong hashBeforeBattle = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 5000)
        {
            if (rt.Phase == LevelPhase.ReadySetPlant) hashBeforeBattle = rng.StateHash();
            rt.Step();
        }
        Check("2-1 reaches battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} tick={rt.TimelineTick}");
        Check("2-1 battle start=11880 (Dave +2500, then mower 550 / reveal 1000 / Ready 1830)",
            rt.BattleStartTick == 11880 && rt.IntroEndTick == 8500 && rt.LawnEndTick == 10050 && rt.ReadySetPlantStartTick == 10050,
            $"battleStart={rt.BattleStartTick} introEnd={rt.IntroEndTick} lawnEnd={rt.LawnEndTick} readyStart={rt.ReadySetPlantStartTick}");
        Check("2-1 no sky sun RNG draw on battle init", hashBeforeBattle != 0 && rng.StateHash() == hashBeforeBattle,
            $"before={hashBeforeBattle:X} after={rng.StateHash():X}");
        Check("2-1 sky sun state disabled", rt.SkySunCountdown == 0 && rt.SkySunsFallen == 0 && rt.Suns.Count == 0,
            $"countdown={rt.SkySunCountdown} fallen={rt.SkySunsFallen} suns={rt.Suns.Count}");
        Check("2-1 all graves fully risen at battle", rt.GraveCount == 4 && rt.Graves.All(g => g.IsAlive && g.IsFullyRisen),
            string.Join(",", rt.Graves.Select(g => g.Counter)));
        await NextFrames(3);
        await CaptureAsync(level, "2-1_battle_night.png");

        // No sky sun over battle ticks (2000 ticks >> first sky countdown 425..700).
        for (var i = 0; i < 800; i++) rt.Step();
        Check("2-1 no sky sun after 800 battle ticks", rt.SkySunsFallen == 0 && rt.SkySunCountdown == 0 && rt.Suns.Count == 0,
            $"tick={rt.BattleTick} fallen={rt.SkySunsFallen} countdown={rt.SkySunCountdown} suns={rt.Suns.Count}");

        // Normal card cannot be planted on a grave; empty normal grass still works.
        SetField(rt, "_battleSun", 5000);
        var grave = rt.Graves[0];
        Check("2-1 slot0 is non-grave plant", rt.BattleCards.Count > 0 && rt.BattleCards[0].SeedId != "GRAVE_BUSTER",
            rt.BattleCards.Count > 0 ? rt.BattleCards[0].SeedId : "<none>");
        var selected = rt.SelectBattleCard(0);
        Check("2-1 select normal card", selected);
        var sunBefore = rt.Sun;
        var plantsBefore = rt.PlantsPlaced;
        Check("2-1 normal card rejected on grave", !rt.CanPlantSelectedAt(grave.Column, grave.Row) && !rt.TryPlantSelected(grave.Column, grave.Row),
            $"cell=({grave.Column},{grave.Row})");
        Check("2-1 rejected grave plant has no cost/plant side effect", rt.Sun == sunBefore && rt.PlantsPlaced == plantsBefore && rt.Graves.All(g => g.IsAlive));
        Check("2-1 normal card accepted on empty grass", rt.TryPlantSelected(0, 0), $"sunLeft={rt.Sun} plants={rt.PlantsPlaced}");

        // Generic grave-clear API used by plant components.
        var col = grave.Column; var row = grave.Row;
        var countBefore = rt.GraveCount;
        Check("2-1 TryConsumeGraveAt true for live grave", rt.TryConsumeGraveAt(col, row));
        Check("2-1 cleared grave no longer blocks", !rt.HasGraveAt(col, row) && rt.GraveCount == countBefore - 1 && rt.GravesCleared == 1);
        Check("2-1 second consume returns false", !rt.TryConsumeGraveAt(col, row) && rt.GraveCount == countBefore - 1);
        SetField(rt, "_battleSun", 5000);
        Check("2-1 cleared grave no longer occupies planting cell",
            rt.SelectBattleCard(1) && rt.CanPlantSelectedAt(col, row));
        Close(level);
        await NextFrames(2);
    }

    private async Task RunLevel24GraveBusterAsync()
    {
        var (level, rt) = await BootAsync("2-4", 14);
        Check("2-4 grave count 7 at init", rt.GraveCount == 7, rt.GraveCount.ToString());
        var guard = AdvanceTimelineToBattle(rt, includeGraveBuster: true, out var hashBeforeBattle);
        Check("2-4 reaches battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} guard={guard}");
        Check("2-4 battle=9380 and all 7 graves fully risen", rt.BattleStartTick == 9380 && rt.GraveCount == 7 && rt.Graves.All(g => g.IsFullyRisen),
            $"start={rt.BattleStartTick} count={rt.GraveCount}");
        var rng = Field<Mt19937>(rt, "_rng")!;
        Check("2-4 night battle init keeps RNG", hashBeforeBattle != 0 && rng.StateHash() == hashBeforeBattle);
        await NextFrames(2);
        await CaptureAsync(level, "2-4_battle_night.png");

        var slot = rt.BattleCards.ToList().FindIndex(card => string.Equals(card.SeedId, "GRAVE_BUSTER", StringComparison.OrdinalIgnoreCase));
        Check("2-4 Grave Buster in selected battle cards", slot >= 0, $"cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
        if (slot < 0) { Close(level); await NextFrames(2); return; }
        SetField(rt, "_battleSun", 5000);
        Check("2-4 select Grave Buster", rt.SelectBattleCard(slot));
        var grave = rt.Graves.First(g => g.IsAlive);
        Check("2-4 Grave Buster only allowed on grave",
            !rt.CanPlantSelectedAt(0, 0) && rt.CanPlantSelectedAt(grave.Column, grave.Row),
            $"empty(0,0)=false grave=({grave.Column},{grave.Row})");
        var beforeSun = rt.Sun; var beforeCount = rt.GraveCount;
        Check("2-4 Grave Buster planted on grave", rt.TryPlantSelected(grave.Column, grave.Row), $"sun={rt.Sun}");
        Check("2-4 planting Grave Buster consumes sun but not grave", rt.Sun == beforeSun - 75 && rt.GraveCount == beforeCount && rt.HasGraveAt(grave.Column, grave.Row));
        for (var i = 0; i < 620 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
        Check("2-4 Grave Buster clears its grave after eating", !rt.HasGraveAt(grave.Column, grave.Row) && rt.GraveCount == beforeCount - 1 && rt.GravesCleared == 1,
            $"battleTick={rt.BattleTick} count={rt.GraveCount} cleared={rt.GravesCleared} graveAlive={rt.GetGraveAt(grave.Column, grave.Row)?.IsAlive} actorCount={rt.ActorEvents.Count}");
        Close(level);
        await NextFrames(2);
    }

    private async Task RunLevel210ConveyorAsync()
    {
        var (level, rt) = await BootAsync("2-10", 20);
        Check("2-10 grave count 13 at init", rt.GraveCount == 13, rt.GraveCount.ToString());
        Check("2-10 is conveyor", rt.IsConveyorActive && rt.Plan.CardSelection == CardSelectionMode.Conveyor);
        var guard = AdvanceTimelineToBattle(rt, includeGraveBuster: false, out var hashBeforeBattle);
        Check("2-10 reaches battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} guard={guard}");
        Check("2-10 battle=9380 all 13 graves risen", rt.BattleStartTick == 9380 && rt.GraveCount == 13 && rt.Graves.All(g => g.IsFullyRisen),
            $"start={rt.BattleStartTick} count={rt.GraveCount}");
        var rng210 = Field<Mt19937>(rt, "_rng")!;
        Check("2-10 no sky sun RNG draw", !rt.UsesSkySun && !rt.Plan.RollsInitialSkySun && rt.SkySunCountdown == 0 && rt.SkySunsFallen == 0 &&
            hashBeforeBattle != 0 && rng210.StateHash() == hashBeforeBattle,
            $"usesSkySun={rt.UsesSkySun} roll={rt.Plan.RollsInitialSkySun} countdown={rt.SkySunCountdown} before={hashBeforeBattle:X} after={rng210.StateHash():X}");
        await NextFrames(2);
        await CaptureAsync(level, "2-10_battle_night.png");

        var conveyor = RawField(rt, "_conveyor") ?? throw new InvalidOperationException("conveyor missing");
        var trySpawn = conveyor.GetType().GetMethod("TrySpawn", Flags) ?? throw new InvalidOperationException("TrySpawn missing");
        var addCard = conveyor.GetType().GetMethod("AddCard", Flags) ?? throw new InvalidOperationException("AddCard missing");
        var cards = Field<List<BattleCardState>>(rt, "_battleCards")!;
        // With uncovered graves the conditional pool entry can be drawn.
        var sawGraveBuster = false;
        for (var i = 0; i < 80 && !sawGraveBuster; i++)
        {
            cards.Clear();
            trySpawn.Invoke(conveyor, null);
            sawGraveBuster = cards.Any(card => card.CardId == "GRAVE_BUSTER");
        }
        Check("2-10 Grave Buster weighted draw possible while 13 graves remain", sawGraveBuster);

        // Consume graves until exactly one remains; seeding one GRAVE_BUSTER on the belt covers it.
        foreach (var g in rt.Graves.Where(g => g.IsAlive).Take(12).ToList())
            rt.TryConsumeGraveAt(g.Column, g.Row);
        Check("2-10 one uncovered grave left", rt.GraveCount == 1, rt.GraveCount.ToString());
        var sawExtraWithCovered = false;
        var alwaysHadOther = true;
        for (var i = 0; i < 60; i++)
        {
            cards.Clear();
            addCard.Invoke(conveyor, new object[] { "GRAVE_BUSTER" });
            var before = cards.Count;
            trySpawn.Invoke(conveyor, null);
            if (cards.Count <= before) alwaysHadOther = false;
            if (cards.Count(card => card.CardId == "GRAVE_BUSTER") > 1) sawExtraWithCovered = true;
        }
        Check("2-10 covered single grave removes Grave Buster weight (belt card counts)", !sawExtraWithCovered && alwaysHadOther,
            $"extra={sawExtraWithCovered} alwaysOther={alwaysHadOther}");

        // Zero graves: never draw Grave Buster; other pool entries still supply the belt.
        foreach (var g in rt.Graves.Where(g => g.IsAlive).ToList())
            rt.TryConsumeGraveAt(g.Column, g.Row);
        Check("2-10 all graves consumed", rt.GraveCount == 0);
        var sawForbidden = false;
        var draws = 0;
        for (var i = 0; i < 120; i++)
        {
            cards.Clear();
            trySpawn.Invoke(conveyor, null);
            if (cards.Count == 0) continue;
            draws++;
            if (cards.Any(card => card.CardId == "GRAVE_BUSTER")) sawForbidden = true;
        }
        Check("2-10 zero graves => GRAVE_BUSTER weight 0 (120 draws)", !sawForbidden && draws == 120,
            $"draws={draws} forbidden={sawForbidden}");
        Close(level);
        await NextFrames(2);
    }
}
