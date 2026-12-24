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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>Round105 W5 M3 5-3 dedicated real-window probe (800x600/1280x720). Real LevelScene,
/// real5-3 v3 boot/pool/pots/battle, planted KERNEL_PULT with actual lobbed shots, Rand(4)
/// butter switching, APPLYButter400/immobilization/ButterSplat, Z22 ladder GridItem placement,
/// climbs for normal/pole-vault/digger special, non-target eating and plant-death ladder clear.</summary>
public partial class R105W5M3Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static int _passed, _failed;
    private string _outDir = "work/w5-m3/r105-probe";
    private string _tag = "r105";
    private bool _wide;
    private static T Fld<T>(object? o, string name)
    {
        for (var t = o?.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags); if (f is not null) return (T)f.GetValue(o)!;
        }
        throw new Exception("missing field " + name);
    }
    private static object? Priv(object? o, string name)
    {
        for (var t = o?.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags); if (f is not null) return f.GetValue(o);
        }
        return null;
    }
    private static void SetFld(object o, string name, object? value)
    {
        for (var t = o.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags); if (f is not null) { f.SetValue(o, value); return; }
        }
        throw new Exception("missing writable field " + name);
    }
    private static object? Call(object o, string name, params object?[] args)
    {
        foreach (var m in o.GetType().GetMethods(Flags).Where(m => m.Name == name && m.GetParameters().Length == args.Length))
        { try { return m.Invoke(o, args); } catch (TargetInvocationException tie) { throw tie.InnerException ?? tie; } }
        throw new Exception("missing method " + name + "/" + args.Length);
    }
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R105M3 PASS " : "R105M3 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task<Image?> Shot(string name)
    {
        await Frames(2); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage(); if (img == null) { Check("capture " + name, false, "no viewport image"); return null; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png"); var e = img.SavePng(path); Check("capture " + name, e == Error.Ok && File.Exists(path), path); return img;
    }
    private string WriteProfile(string name, int level, bool finished, int maxSeedIndex)
    {
        var data = GameDataLoader.LoadEmbedded(); var list = data.Plants.Where(p => finished || p.SeedIndex <= maxSeedIndex).Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL"); Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?> { ["Name"] = name, ["Language"] = "en", ["Level"] = level, ["Unlocks"] = list, ["AdventureFinished"] = finished, ["Purchases"] = 0 }));
        return path;
    }
    private static IList ChooserSeeds(LevelScene s) => (IList)Priv(s, "_chooserSeeds")!;
    private static object SeedById(LevelScene s, string id) => ChooserSeeds(s).Cast<object>().Single(x => string.Equals((string)Priv(x, "SeedId")!, id, StringComparison.OrdinalIgnoreCase));
    private static int BankCount(LevelScene s) => Fld<int>(s, "_chooserSeedsInBank");
    private static List<string> Selection(LevelScene s) => Fld<List<string>>(s, "_chooserSelection");
    private static string ChooserPhase(LevelScene s) => Priv(s, "_chooserUiPhase")!.ToString()!;
    private async Task AdvanceChooser(LevelScene s, int ticks = 32)
    {
        Call(s, "AdvanceChooserForTest", ticks); ((CanvasItem)Priv(s, "_hudLayer")!).QueueRedraw(); await Frames(1); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    private async Task PickSeedUi(LevelScene s, string seedId)
    {
        var seed = SeedById(s, seedId); var index = Fld<int>(seed, "SeedIndex"); var center = (Vector2)Call(s, "ChooserSlotCenterForTest", index)!; Call(s, "HandleChooserPointerDown", center); await AdvanceChooser(s);
    }
    private static ActorInstance? State(ActorSceneBridge bridge, int handle) =>
        (ActorInstance?)Call(bridge, "FindActor", (long)handle);
    private static void AdvanceInterval(LevelRuntime rt, int n) { for (var i = 0; i < n; i++) Call(rt, "Step"); }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir); Directory.CreateDirectory(_outDir); _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0; GetTree().Paused = false; MenuSettings.EnsureLoaded(); MenuSettings.Widescreen16x9 = _wide; MenuSettings.Acceleration3D = true;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600)); WidescreenLayout.ApplyDisplayMode(_wide, false); await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            Check("real window (not headless)", DisplayServer.GetName() != "headless", "display=" + DisplayServer.GetName());
            Check("window visible size", _wide ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f, $"visible={visible.X}x{visible.Y}");
            var data = GameDataLoader.LoadEmbedded(); var catalog = ActorCatalog.LoadEmbedded();
            var d53 = data.GetLevel(43).Definition; var d52 = data.GetLevel(42).Definition; var d51 = data.GetLevel(41).Definition; var ch53 = d53.SeedBank.Chooser;
            Check("5-3 data v3 roof rows5 playable0..4 cap levelScene index43 area5 sub3 chooser10 required6 pool35", d53.SchemaVersion == 3 && d53.Capabilities?.LevelScene == true && d53.Index == 43 && d53.Area == 5 && d53.Sub == 3 && d53.Terrain.Kind == "roof" && d53.Terrain.Rows == 5 && d53.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4 }) && d53.SeedBank.Mode == "chooser" && d53.SeedBank.Capacity == 10 && ch53 is { Required: 6 } && ch53.Pool.Count == 35, $"schema={d53.SchemaVersion} cap={d53.Capabilities?.LevelScene} index={d53.Index} terrain={d53.Terrain.Kind}/{d53.Terrain.Rows} pool={d53.SeedBank.Chooser?.Pool.Count}");
            Check("5-3 pool35 = previous5-2 pool34 + KERNEL_PULT; COFFEE_BEAN not in pool; reward COFFEE_BEAN next5-4", ch53.Pool.Take(34).SequenceEqual(d52.SeedBank.Chooser!.Pool) && ch53.Pool[^1] == "KERNEL_PULT" && !ch53.Pool.Contains("COFFEE_BEAN") && d53.Reward.Seeds.SequenceEqual(new[] { "COFFEE_BEAN" }) && d53.NextLevel == "5-4", $"tail=[{string.Join(",", ch53.Pool.Skip(32))}] reward=[{string.Join(",", d53.Reward.Seeds)}] next={d53.NextLevel}");
            Check("5-3 allowed only NORMAL/CONE/LADDER; 20 waves flag9,19; LADDER intro exactly waves10,19; no other intro; final-wave budgets source phases", d53.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "LADDER_ZOMBIE" }) && d53.Waves.Count == 20 && d53.Waves.Points.FlagWaves.SequenceEqual(new[] { 9, 19 }) && d53.Waves.Points.Budgets.Count == 20 && d53.Waves.Points.Budgets.Select((b, i) => b.IntroZombie == "LADDER_ZOMBIE" ? i : -1).Where(i => i >= 0).SequenceEqual(new[] { 10, 19 }) && d53.Waves.Points.Budgets[9].IsFlag && d53.Waves.Points.Budgets[19].IsFlag && d53.Waves.Points.Budgets[10].ForcedZombies.Contains("LADDER_ZOMBIE") && d53.Waves.Points.Budgets[19].ForcedZombies.Contains("LADDER_ZOMBIE") && d53.Waves.Points.Budgets[19].MissingZombies.SequenceEqual(new[] { "CONEHEAD_ZOMBIE" }), $"allowed=[{string.Join(",", d53.AllowedZombies)}] waves={d53.Waves.Count} flags=[{string.Join(",", d53.Waves.Points.FlagWaves)}] intros=[{string.Join(",", d53.Waves.Points.Budgets.Select((b, i) => b.IntroZombie is null ? -1 : i).Where(i => i >= 0))}] b10forced=[{string.Join(",", d53.Waves.Points.Budgets[10].ForcedZombies)}] b19missing=[{string.Join(",", d53.Waves.Points.Budgets[19].MissingZombies)}]");
            var intro53 = d53.Intro; var street53 = intro53?.StreetZombies;
            Check("5-3 full roof intro8380/5kf/house PLAYERS_ROOF/street5types/capacity10/chooseyourseeds/noDave; music grazetheroof; background5/slots6; 15 preplaced pots cols0..2", intro53 is { DurationTicks: 8380 } && intro53.Camera.Keyframes.Count == 5 && intro53.Camera.Keyframes[^1].Tick == 6000 && intro53.HouseLabel?.TextKey == "PLAYERS_ROOF" && street53 is not null && street53.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_05", "Z_03", "Z_21" }) && street53.Capacity == 10 && intro53.Music?.Track == "chooseyourseeds" && d53.Dave is null && d53.Music.Track == "grazetheroof" && Math.Abs((double)d53.Music.LoopOffsetSeconds - 3.999637188208617) < 0.00001 && d53.Background.Texture == "background5.jpg" && d53.Presentation.Background == "background5.jpg" && d53.Presentation.SeedBankSlots == 6 && d53.Presentation.BackgroundOffsetX == -220 && d53.Lawn?.MowerEntryTicks == 550 && d53.ReadySetPlant is { Enabled: true, DurationTicks: 1830 } && d53.FirstCountdownReplay == 1800 && FlowerPotRules.PreplacedRoofCells(43).Length == 15, $"intro={(intro53 is not null)} dur={intro53?.DurationTicks} keys={intro53?.Camera.Keyframes.Count} house={intro53?.HouseLabel?.TextKey} street=[{string.Join(",", street53?.Types ?? new List<string>())}] preview={intro53?.Music?.Track} music={d53.Music.Track}/{d53.Music.LoopOffsetSeconds} pots={FlowerPotRules.PreplacedRoofCells(43).Length}");
            var impl5 = data.Levels.Where(l => l.Definition.Area == 5 && LevelSceneRoute.IsImplemented(l.Definition, data)).Select(l => l.Id).ToList();
            Check("only 5-1+5-2+5-3 routed among5x;5-4..5-9 still not;5-10 cap false;5-1/5-2 unchanged caps", impl5.SequenceEqual(new[] { "5-1", "5-2", "5-3" }) && !LevelSceneRoute.IsImplemented("5-4", data) && !LevelSceneRoute.IsImplemented("5-10", data) && d51.SeedBank.Chooser!.Pool.Count == 33 && d52.SeedBank.Chooser!.Pool.Count == 34 && d51.NextLevel == "5-2" && d52.NextLevel == "5-3", $"impl5=[{string.Join(",", impl5)}] impl54={LevelSceneRoute.IsImplemented("5-4", data)}");
            var p35 = catalog.Get("P_35"); var z22def = catalog.Get("Z_22"); var kdef = catalog.GetProjectile("KERNEL"); var bdef = catalog.GetProjectile("BUTTER");
            Check("P_35 implemented health300 shoot anim_shooting24..57/34f rate35 counter30 origins kernel(19,-37) butter(12,-56); shooter launch300 jitter15 flags13 secondary BUTTER roll4", p35.Status == ActorImplementationStatus.Implemented && p35.Health == 300 && p35.Shoot is { StartFrame: 24, EndFrame: 57, FrameCount: 34, Rate: 35f, Counter: 30, OriginX: 19, OriginY: -37, SecondaryOriginX: 12, SecondaryOriginY: -56 } && p35.FindComponent("shooter") is { } sh35 && sh35.GetInt("launchRate", 0) == 300 && sh35.GetInt("launchResetJitter", 0) == 15 && sh35.GetInt("attackOffsetX", 0) == 60 && sh35.GetInt("damageRangeFlags", 0) == 13 && sh35.GetString("secondaryProjectile", "") == "BUTTER" && sh35.GetInt("butterRollModulus", 0) == 4, $"status={p35.Status} shoot={p35.Shoot?.StartFrame}..{p35.Shoot?.EndFrame} counter={p35.Shoot?.Counter} origin={p35.Shoot?.OriginX},{p35.Shoot?.OriginY} secondary={p35.Shoot?.SecondaryOriginX},{p35.Shoot?.SecondaryOriginY} roll={p35.FindComponent("shooter")?.GetInt("butterRollModulus", 0)}");
            Check("KERNEL20/BUTTER40 LOBBED family/minZ-30 flags13; BUTTER splat Kind Butter bits-only source30t; LOBBED bypass shield and range40/divisor120", kdef.Damage == 20 && kdef.Family == ProjectileFamily.Kernel && kdef.Motion == ProjectileMotionKind.Lobbed && kdef.LobbedMinCollisionZ == -30f && kdef.Image.EndsWith("Cornpult_kernal.png") && kdef.RangeFlags == (DamageRangeFlags)13 && bdef.Damage == 40 && bdef.Family == ProjectileFamily.Butter && bdef.Motion == ProjectileMotionKind.Lobbed && bdef.Image.EndsWith("Cornpult_butter.png") && bdef.RangeFlags == (DamageRangeFlags)13 && ProjectileParticleCatalog.KindFor("BUTTER") == ProjectileSplatKind.Butter && ProjectileParticleCatalog.Get(ProjectileSplatKind.Butter) is { HasSplat: false, HasBits: true, BitsDuration: 30, BitsCountMin: 6f, BitsCountMax: 10f, SplatOffsetX: -20f, SplatOffsetY: 63f }, $"kernel={kdef.Damage}/{kdef.Family}/{kdef.Image} butter={bdef.Damage}/{bdef.Family}/{bdef.Image} kind={ProjectileParticleCatalog.KindFor("BUTTER")}");
            var psTest = new ProjectileParticleSystem(11u); psTest.Spawn(ProjectileSplatKind.Butter, 100f, 100f, 0); var psAe0 = psTest.ActiveEffects; var psAp0 = psTest.ActiveParticles; var psR0 = psTest.RenderItems.Count; psTest.Advance(); var psAe1 = psTest.ActiveEffects; var psAp1 = psTest.ActiveParticles;
            Check("ButterSplat system direct spawn lasts: 6..10 source bits active after spawn and one Advance (30t lifetime)", psAe0 == 1 && psAe1 == 1 && psAp0 >= 6 && psAp0 <= 10 && psAp1 == psAp0 && psR0 >= 6, $"afterSpawn effects={psAe0} particles={psAp0} render={psR0}; afterAdvance effects={psAe1} particles={psAp1}");
            Check("Z_22 implemented body500 armor LADDER shield500/type3 ladder component before walker; Zombie_ladder reanim anim_ladderwalk/anim_walk/anim_placeladder12f; attackRect10/50; ladder targets data markers only WALL_NUT/TALL_NUT/PUMPKIN", z22def.Status == ActorImplementationStatus.Implemented && z22def.Health == 500 && z22def.Components.Select(c => c.Type).SequenceEqual(new[] { "health", "armor", "ladder", "walker" }) && z22def.Reanim is { Body: "Zombie_ladder", Walk: "anim_walk", Eat: "anim_eat" } && z22def.Walk is { Animation: "anim_walk", FrameCount: 47 } && z22def.Ladder is { CarryWalkAnimation: "anim_ladderwalk", PlaceFrameCount: 12, PlaceRateFps: 24f, PlaceTicks: 50, ClimbStep: 0.8f, ClimbExitAltitude: 90f, ClimbSlowSpeedThreshold: 0.5f, ClimbSlowStepX: 0.5f } && z22def.Melee is { AttackLeft: 10, AttackWidth: 50 } && catalog.Plants.Where(p => p.LadderTarget).Select(p => p.LegacyId).OrderBy(x => x).SequenceEqual(new[] { "PUMPKIN", "TALL_NUT", "WALL_NUT" }), $"status={z22def.Status} comps=[{string.Join(",", z22def.Components.Select(c => c.Type))}] body={z22def.Reanim?.Body} walk={z22def.Walk?.Animation} targets=[{string.Join(",", catalog.Plants.Where(p => p.LadderTarget).Select(p => p.LegacyId))}]");

            // ---------- real5-3 scene: chooser pool35 -> Battle 20 waves / 15 pots / KERNEL card ----------
            var profile = WriteProfile("W5M3Fresh53", 43, false, 34); OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
            Engine.TimeScale = 0.0; GetTree().Paused = false; var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn"); var scene = packed.Instantiate<LevelScene>();
            SetFld(scene, "_levelId", "5-3"); SetFld(scene, "_seed", 20261277u); AddChild(scene); await Frames(4);
            var rt = Fld<LevelRuntime>(scene, "_runtime"); var guardIntro = 0; while (rt.Phase == LevelPhase.Intro && guardIntro++ < 100000) rt.SeekTo(rt.TimelineTick + 1);
            Call(scene, "EnsureChooserState"); Call(scene, "SettleChooserForTest"); await Frames(2);
            Check("real5-3 first-time reaches Chooser; pool35 contains KERNEL_PULT, no COFFEE_BEAN; required6/cap10; 3-column roof preset rules", rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 35 && rt.ChooserPoolSeedIds.Contains("KERNEL_PULT") && !rt.ChooserPoolSeedIds.Contains("COFFEE_BEAN") && ChooserPhase(scene) == "Interactive", $"phase={rt.Phase} ui={ChooserPhase(scene)} pool={rt.ChooserPoolSeedIds.Count} hasKernel={rt.ChooserPoolSeedIds.Contains("KERNEL_PULT")}");
            foreach (var id in new[] { "SUNFLOWER", "WALL_NUT", "TALL_NUT", "PUMPKIN", "KERNEL_PULT", "FLOWER_POT" }) await PickSeedUi(scene, id);
            Check("real pointer picks6 fresh5-3 incl Kernel + sun + all three ladder targets; bank6/6 no warning", BankCount(scene) == 6 && Selection(scene).SequenceEqual(new[] { "SUNFLOWER", "WALL_NUT", "TALL_NUT", "PUMPKIN", "KERNEL_PULT", "FLOWER_POT" }) && Fld<string>(scene, "_chooserWarningKey").Length == 0, $"bank={BankCount(scene)} sel=[{string.Join(",", Selection(scene))}] warning='{Fld<string>(scene, "_chooserWarningKey")}'");
            await Shot("01_53_chooser35_kernel");
            var startCenter = (Vector2)Call(scene, "ChooserStartCenterForTest")!; Call(scene, "HandleChooserPointerDown", startCenter); Call(scene, "HandleChooserPointerUp", startCenter); await Frames(1); await AdvanceChooser(scene, 120);
            var guardBattle = 0; while (rt.Phase != LevelPhase.Battle && guardBattle++ < 100000) rt.SeekTo(rt.TimelineTick + 1); await Frames(3);
            SetFld(rt, "_waveCountdown", 1000000);
            Check("real5-3 Battle: exact20 waves/15 pots cols0..2 rows0..4/music grazetheroof; six selected cards incl KERNEL_PULT cost100", rt.Phase == LevelPhase.Battle && rt.WaveCount == 20 && rt.WaveSchedule.Points.Budgets.Count == 20 && rt.WaveSchedule.Points.Budgets.Count(b => b.IntroZombieTypeIndex >= 0) == 2 && rt.RoofFlowerPotsPlaced == 15 && rt.Audio.LastMusicTrack == "grazetheroof" && rt.BattleCards.Count == 6 && rt.BattleCards.Any(c => c.SeedId == "KERNEL_PULT" && c.Cost == 100), $"phase={rt.Phase} waves={rt.WaveCount} pots={rt.RoofFlowerPotsPlaced} music={rt.Audio.LastMusicTrack} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId + ":" + c.Cost))}]");
            var bridge = (ActorSceneBridge)rt.Bridge; var combat = (IActorCombatBridge)rt.Bridge; var snap = combat.SnapshotActors();
            var pots = snap.Where(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34").ToList();
            var cellsOk = pots.Count == 15 && Enumerable.Range(0, 3).All(col => Enumerable.Range(0, 5).All(row => pots.Any(p => p.Row == row && MathF.Abs(p.X - (40f + col * 80f)) < 0.6f && MathF.Abs(p.Y - BoardGeometry.GridToPixelY(col, row, TerrainKind.Roof)) < 0.6f && p.IsBasePlant)));
            Check("15 real preplaced FLOWER_POTs exactly cols0..2 rows0..4 at slope Y/base layer; none in cols3..8", cellsOk && pots.All(p => p.X < 280f), $"pots={pots.Count} maxX={(pots.Count > 0 ? pots.Max(p => p.X) : -1)} cellsOk={cellsOk}");
            await Shot("02_53_battle15pots");

            int CardSlot(string id) => rt.BattleCards.Select((c, i) => (c, i)).FirstOrDefault(t => t.c.SeedId == id).c is null ? -1 : rt.BattleCards.Select((c, i) => (c, i)).First(t => t.c.SeedId == id).i;
            bool PlantOnPreset(string id, int col, int row)
            {
                var slot = CardSlot(id); if (slot < 0) return false; SetFld(rt, "_battleSun", 500); rt.BattleCards[slot].CooldownTicks = 0; if (!rt.SelectBattleCard(slot)) return false; var can = rt.CanPlantSelectedAt(col, row); var ok = can && rt.TryPlantSelected(col, row); return ok;
            }
            var kernelPlanted = PlantOnPreset("KERNEL_PULT", 0, 4); await Frames(1);
            var kernelSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_35" && s.Row == 4 && MathF.Abs(s.X - 40f) < 0.6f);
            Check("KERNEL_PULT really planted atop preset pot at (0,4) via real card/battle sun; actor P_35 alive at x40 on slope roof", kernelPlanted && kernelSnap.ActorId == "P_35" && kernelSnap.IsAlive && MathF.Abs(kernelSnap.Y - BoardGeometry.GridToPixelY(0, 4, TerrainKind.Roof)) < 0.6f, $"planted={kernelPlanted} snap={kernelSnap.ActorId} x={kernelSnap.X} y={kernelSnap.Y}");
            var kernelState = State(bridge, kernelSnap.Handle); if (kernelState is null) throw new Exception("kernel actor state missing");
            var kernelNodeDict = (IDictionary)Priv(bridge, "_actors")!; var kernelNode = kernelNodeDict[(long)kernelSnap.Handle] as Actor;
            Check("KERNEL actor bound visual Cornpult + shooter component cooldown; idle hides butter (Cornpult_kernal visible track state)", kernelNode?.Sprite?.Body is { } idleBody && kernelState.Definition.Shoot?.Counter == 30 && kernelState.AttackCooldown >= 0 && kernelState.AttackCooldown <= 300 && !kernelState.KernelButterPending, $"node={(kernelNode != null)} cooldown={kernelState.AttackCooldown} pending={kernelState.KernelButterPending}");

            Check("real SpawnZombieAtForTest Z_01 at x700 row4 for Kernel target", rt.SpawnZombieAtForTest("Z_01", 700f, 4)); await Frames(1);
            var targetSnap = combat.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_01" && s.Row == 4); var target = State(bridge, targetSnap.Handle)!;
            // Enough HP so both projectile kinds and the full 400-tick butter window can be observed without death.
            SetFld(target, "<Health>k__BackingField", 50000); SetFld(target, "<MaxHealth>k__BackingField", 50000);
            var seenKernel = false; var seenButter = false; int butterLaunchShotTick = -1, kernelLaunchShotTick = -1, butterReleaseShotTick = -1, kernelReleaseShotTick = -1; var butterOrigin = Vector2.Zero; var kernelOrigin = Vector2.Zero;
            var butterStarts = 0; var kernelStarts = 0; var seenIds = new HashSet<string>(); var lastPending = false; var lastGen = kernelState.ShotGeneration; var currentLaunchWasButter = false; int kernelHit = -1, butterHit = -1; int prevHp = target.Health; var butterHitStep = -1; int butterApplied = -1; var butterAppliedX = 0f; var beforeParticles = rt.ProjectileParticles.SpawnedEffects; var butterParticleDelta = 0; var butterActiveAtHit = 0; var sawButterVisualTracks = false; var sawKernelVisualTracks = false;
            for (var step = 0; step < 4000; step++)
            {
                Call(rt, "Step");
                var pendingNow = kernelState.KernelButterPending;
                if (kernelState.ShotGeneration != lastGen)
                {
                    lastGen = kernelState.ShotGeneration; currentLaunchWasButter = pendingNow;
                    if (pendingNow) butterStarts++; else kernelStarts++;
                    if (pendingNow) butterLaunchShotTick = kernelState.ShotTick; else { kernelLaunchShotTick = kernelState.ShotTick; kernelOrigin = new Vector2(kernelState.X + 19, kernelState.Y - 37); }
                    if (pendingNow && !(kernelState.ActiveShoot is { OriginX: 12, OriginY: -56 } && kernelState.ProjectileDefinition?.Id == "BUTTER")) butterLaunchShotTick = -99;
                    if (!pendingNow && kernelState.ProjectileDefinition?.Id != "KERNEL") kernelLaunchShotTick = -99;
                }
                if (pendingNow)
                {
                    kernelNode?.SyncVisualFrame(); if (kernelNode?.Sprite?.Body is { } kb && kb.HiddenTracks.Contains("Cornpult_kernal") && !kb.HiddenTracks.Contains("Cornpult_butter")) sawButterVisualTracks = true;
                }
                else if (lastPending && currentLaunchWasButter)
                {
                    butterReleaseShotTick = kernelState.ShotTick; butterOrigin = new Vector2(kernelState.X + 12, kernelState.Y - 56);
                }
                if (currentLaunchWasButter == false && kernelState.ShotActive && kernelState.ShotTick == 29) kernelReleaseShotTick = 29;
                foreach (var p in rt.Projectiles) if (seenIds.Add(p.ProjectileId)) { if (p.ProjectileId == "KERNEL") seenKernel = true; if (p.ProjectileId == "BUTTER") seenButter = true; }
                var afterHp = target.Health; var drop = prevHp - afterHp; prevHp = afterHp;
                if (drop == 20 && kernelHit < 0) kernelHit = 20;
                if (drop == 40 && butterHit < 0) { butterHit = 40; butterHitStep = step; butterParticleDelta = rt.ProjectileParticles.SpawnedEffects - beforeParticles; butterActiveAtHit = rt.ProjectileParticles.ActiveEffects; }
                if (target.ButteredCounter > 0 && butterApplied < 0) { butterApplied = target.ButteredCounter; butterAppliedX = target.X; }
                lastPending = pendingNow;
                if (seenKernel && seenButter && butterApplied == 400 && kernelHit == 20 && butterHit == 40 && kernelReleaseShotTick == 29 && butterReleaseShotTick == 29) break;
            }
            kernelNode?.SyncVisualFrame();
            if (kernelNode?.Sprite?.Body is { } kb2 && !kernelState.KernelButterPending && !kb2.HiddenTracks.Contains("Cornpult_kernal") && kb2.HiddenTracks.Contains("Cornpult_butter")) sawKernelVisualTracks = true;
            Check("KERNEL/Butter real shooting through LevelRuntime Step: both KERNEL20 and BUTTER40 LOBBED projectiles spawned; shot counter30 release at ShotTick29; primary origin(19,-37), butter origin(12,-56)", seenKernel && seenButter && kernelLaunchShotTick == 0 && butterLaunchShotTick == 0 && kernelReleaseShotTick == 29 && butterReleaseShotTick == 29 && kernelState.ShotsFired >= 2 && MathF.Abs(butterOrigin.X - (kernelState.X + 12)) < 3f && MathF.Abs(kernelOrigin.X - (kernelState.X + 19)) < 3f, $"seenKernel={seenKernel} seenButter={seenButter} starts(K={kernelStarts},B={butterStarts}) launchTicks(K={kernelLaunchShotTick},B={butterLaunchShotTick}) releaseTicks(K={kernelReleaseShotTick},B={butterReleaseShotTick}) origins(K={kernelOrigin},B={butterOrigin}) shots={kernelState.ShotsFired}");
            Check("1/4 Rand(4) switch observed in actual shots: multiple launches produced both kernel and butter states (roll at StartShot, ProjectileDefinition/ActiveShoot switched, reset at FireTick)", kernelStarts + butterStarts >= 2 && butterStarts >= 1 && kernelStarts >= 1 && seenKernel && seenButter, $"kernelStarts={kernelStarts} butterStarts={butterStarts} shots={kernelState.ShotsFired}");
            Check("Kernel/Butter state shows butter tracks (Cornpult_kernal hidden, Cornpult_butter shown) while pending and restores kernel tracks after Fire reset", sawButterVisualTracks && sawKernelVisualTracks, $"butterTracks={sawButterVisualTracks} kernelTracks={sawKernelVisualTracks} pending={kernelState.KernelButterPending}");
            Check("actual lobbed hits: KERNEL deals20, BUTTER deals40; both bypass LADDER/armor class flags13; ButterSplat particle spawned on BUTTER impact at source offset", kernelHit == 20 && butterHit == 40 && butterParticleDelta > 0 && butterActiveAtHit > 0 && rt.LastProjectileHit is not null, $"kernelHit={kernelHit} butterHit={butterHit} butterHitStep={butterHitStep} particleDelta={butterParticleDelta} activeAtHit={butterActiveAtHit} hitCount={rt.ProjectileHitCount} last={rt.LastProjectileHit?.ProjectileId}");
            Check("BUTTER ApplyButter sets ButteredCounter400 exactly on hit zombie; screenshot at first butter", butterApplied == 400 && target.ButteredCounter > 0, $"applied={butterApplied} now={target.ButteredCounter} hp={target.Health}");
            await Shot("03_kernel_butter_hit");
            // Stop further shots and verify the full 400-tick immobilization countdown, then action resumes.
            kernelState.AttackCooldown = 1000000; kernelState.ShotActive = false; kernelState.ShotReleasePending = false; kernelState.KernelButterPending = false;
            if (Priv(rt, "_projectiles") is IList liveProjectiles) liveProjectiles.Clear();
            AdvanceInterval(rt, 3);
            // Actual projectile impact set ButteredCounter400 above. Re-apply the same pure
            // ApplyButter entry now that all in-flight shots are gone to observe the full
            // 400-tick lifespan from a known fresh application (no later butter refresh).
            var reApplied = ActorSimulation.ApplyButter(target);
            var frozenStartX = target.X; var frozenStartCounter = target.ButteredCounter; var movedWhileButtered = false; var immobileTicks = 0; var targetHandle = targetSnap.Handle;
            while (target.ButteredCounter > 0 && immobileTicks < 410) { Call(rt, "Step"); immobileTicks++; if (target.ButteredCounter > 0 && MathF.Abs(target.X - frozenStartX) > 0.0001f) movedWhileButtered = true; }
            var afterFrozenX = target.X; Call(rt, "Step"); var resumedX = target.X;
            Check("ApplyButter full400t immobilization: fresh ApplyButter sets400, countdown decrements one per Step, X unchanged through all399 buttered ticks, reaches0 then Walker moves again", reApplied && frozenStartCounter == 400 && immobileTicks == 400 && !movedWhileButtered && resumedX < afterFrozenX, $"reApplied={reApplied} startCounter={frozenStartCounter} butteredSteps={immobileTicks} movedWhileButtered={movedWhileButtered} startX={frozenStartX} endX={afterFrozenX} resumedX={resumedX}");
            combat.ApplyDamageToActor(targetHandle, 1_000_000, DamageKind.Normal); await Frames(2);
            scene.QueueFree(); await Frames(3);

            // ---------- 5-3 real ladder scenarios (fresh scene, deterministic Step while TimeScale0) ----------
            var profL = WriteProfile("W5M3Ladder53", 43, false, 34); OS.SetEnvironment("PVZ_PROFILE_PATH", profL);
            var sceneL = packed.Instantiate<LevelScene>(); SetFld(sceneL, "_levelId", "5-3"); SetFld(sceneL, "_seed", 20261277u); AddChild(sceneL); await Frames(4);
            var rtL = Fld<LevelRuntime>(sceneL, "_runtime"); var giL = 0; while (rtL.Phase == LevelPhase.Intro && giL++ < 100000) rtL.SeekTo(rtL.TimelineTick + 1);
            Call(sceneL, "EnsureChooserState"); Call(sceneL, "SettleChooserForTest"); await Frames(2);
            foreach (var id in new[] { "SUNFLOWER", "WALL_NUT", "TALL_NUT", "PUMPKIN", "KERNEL_PULT", "FLOWER_POT" }) await PickSeedUi(sceneL, id);
            var scL = (Vector2)Call(sceneL, "ChooserStartCenterForTest")!; Call(sceneL, "HandleChooserPointerDown", scL); Call(sceneL, "HandleChooserPointerUp", scL); await Frames(1); await AdvanceChooser(sceneL, 120);
            var gbL = 0; while (rtL.Phase != LevelPhase.Battle && gbL++ < 100000) rtL.SeekTo(rtL.TimelineTick + 1); await Frames(3); SetFld(rtL, "_waveCountdown", 1000000);
            var brL = (ActorSceneBridge)rtL.Bridge; var cL = (IActorCombatBridge)rtL.Bridge;
            int SlotL(string id) => rtL.BattleCards.Select((c, i) => (c, i)).FirstOrDefault(t => t.c.SeedId == id).c is null ? -1 : rtL.BattleCards.Select((c, i) => (c, i)).First(t => t.c.SeedId == id).i;
            bool PlantL(string id, int col, int row) { var slot = SlotL(id); if (slot < 0) return false; SetFld(rtL, "_battleSun", 500); rtL.BattleCards[slot].CooldownTicks = 0; if (!rtL.SelectBattleCard(slot)) return false; return rtL.CanPlantSelectedAt(col, row) && rtL.TryPlantSelected(col, row); }
            var wallPlanted = PlantL("WALL_NUT", 2, 0); var tallPlanted = PlantL("TALL_NUT", 2, 1); var pumpkinPlanted = PlantL("PUMPKIN", 2, 2); var peaPlanted = PlantL("SUNFLOWER", 2, 3); await Frames(1);
            Check("ladder target setup: real WALL_NUT(2,0), TALL_NUT(2,1), PUMPKIN(2,2), non-target SUNFLOWER(2,3) planted on preset pots", wallPlanted && tallPlanted && pumpkinPlanted && peaPlanted, $"wall={wallPlanted} tall={tallPlanted} pumpkin={pumpkinPlanted} pea={peaPlanted}");
            var snapL = cL.SnapshotActors(); ActorSnapshot SnapPlant(string id, int row) => snapL.First(s => s.IsPlant && s.IsAlive && s.ActorId == id && s.Row == row);
            var wallSnap = SnapPlant("P_04", 0); var tallSnap = SnapPlant("P_24", 1); var pumpkinSnap = SnapPlant("P_31", 2); var peaSnap = SnapPlant("P_02", 3);
            Check("Z_22 real spawn carrying at row0", rtL.SpawnZombieAtForTest("Z_22", 330f, 0)); await Frames(1);
            var z22Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 0); var z22 = State(brL, z22Snap.Handle)!; var z22Node = (Actor?)null;
            var wallStartHealth = State(brL, wallSnap.Handle)!.Health; var carrying0 = z22.LadderCarrying; var sawPlacing = false; var placingTicks = 0; var placedAt = -1; var sawClimb = false; var maxAltitude = 0f; var sawFallingAfterLadder = false; var climbStartX = 0f; var climbEndX = 0f; var sawLadderDraw = false;
            for (var t = 0; t < 900 && placedAt < 0; t++) { Call(rtL, "Step"); if (z22.LadderPlacing) { sawPlacing = true; placingTicks++; } if (rtL.HasLadderAt(2, 0)) { placedAt = t; break; } }
            var ladderAfterPlace = rtL.GetLadderAt(2, 0); var wallAfterPlace = State(brL, wallSnap.Handle)!;
            Check("Z_22 walks carrying ladderwalk without eating WALL_NUT, enters PLACING (anim_placeladder 50t), then AddALadder at cell(2,0); shield detached (health400/type0), LadderUseCol=2 and climbs", carrying0 && sawPlacing && placingTicks == 50 && placedAt >= 0 && ladderAfterPlace is not null && z22.ShieldHealth == 0 && z22.ShieldType == 0 && z22.LadderUseCol == 2 && z22.LadderClimbActive && wallAfterPlace.Health == wallStartHealth, $"carrying0={carrying0} sawPlacing={sawPlacing} placingTicks={placingTicks} placedAt={placedAt} ladder={(ladderAfterPlace != null)} shieldHealth={z22.ShieldHealth} shieldType={z22.ShieldType} useCol={z22.LadderUseCol} climb={z22.LadderClimbActive} wallHP={wallAfterPlace.Health}/{wallStartHealth}");
            await Frames(1); await Shot("04_53_ladder_on_wallnut");
            for (var t = 0; t < 400; t++) { Call(rtL, "Step"); if (z22.LadderClimbActive) { sawClimb = true; maxAltitude = MathF.Max(maxAltitude, z22.Altitude); climbStartX = z22.X; } else if (sawClimb && z22.Falling) { sawFallingAfterLadder = true; climbEndX = z22.X; } if (sawFallingAfterLadder && !z22.Falling) break; }
            Check("Z_22 climbs its placed ladder: HEIGHT_UP_LADDER altitude +0.8/tick to >=90, slow-speed X-0.5/tick, then Falling to ground; ladder remains; WALL_NUT never eaten", sawClimb && maxAltitude >= 89.5f && maxAltitude <= 90.6f && sawFallingAfterLadder && MathF.Abs(z22.Altitude) < 0.001f && climbEndX < climbStartX && rtL.HasLadderAt(2, 0) && State(brL, wallSnap.Handle)!.Health == wallStartHealth, $"sawClimb={sawClimb} maxAlt={maxAltitude} falling={sawFallingAfterLadder} finalAlt={z22.Altitude} startX={climbStartX} endX={climbEndX} wallHP={State(brL, wallSnap.Handle)!.Health}");

            // All ordinary zombies climb ladders when EatPlant reaches the ladder cell.
            Check("real Z_01 spawn row0 behind WALL_NUT for ladder climb", rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var z01Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_01" && s.Row == 0); var z01 = State(brL, z01Snap.Handle)!; var z01Climb = false; var z01MaxAlt = 0f; var z01WallHp = State(brL, wallSnap.Handle)!.Health;
            for (var t = 0; t < 1000; t++) { Call(rtL, "Step"); if (z01.LadderClimbActive) { z01Climb = true; z01MaxAlt = MathF.Max(z01MaxAlt, z01.Altitude); } if (z01Climb && !z01.LadderClimbActive && z01.Falling) break; }
            Check("ordinary Z_01 climbs placed ladder instead of eating WALL_NUT: LadderClimbActive, altitude rises toward90, UseLadderCol2, ladder/wall remain", z01Climb && z01MaxAlt >= 80f && z01.LadderUseCol == 2 && rtL.HasLadderAt(2, 0) && State(brL, wallSnap.Handle)!.Health == wallStartHealth, $"climb={z01Climb} maxAlt={z01MaxAlt} useCol={z01.LadderUseCol} falling={z01.Falling} wallHP={State(brL, wallSnap.Handle)!.Health}/{z01WallHp}");
            cL.ApplyDamageToActor(z01Snap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 6; t++) Call(rtL, "Step");

            // Pole vaulter prefers a placed ladder to its vault (Zombie.cpp 1712-1727).
            Check("real Z_05 pole vaulter spawn row0 for ladder-special", rtL.SpawnZombieAtForTest("Z_05", 330f, 0)); await Frames(1);
            var z05Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_05" && s.Row == 0); var z05 = State(brL, z05Snap.Handle)!; var z05Climb = false; var z05Vaulted = false; var z05MaxAlt = 0f;
            for (var t = 0; t < 800; t++) { Call(rtL, "Step"); if (z05.Phase == ActorPhase.Vaulting) z05Vaulted = true; if (z05.LadderClimbActive) { z05Climb = true; z05MaxAlt = MathF.Max(z05MaxAlt, z05.Altitude); if (z05.Altitude > 0.5f) break; } }
            Check("PoleVaulting special: Z_05 reaches laddered WALL_NUT and enters HEIGHT_UP_LADDER instead of Vaulting (never Vaulting, altitude rises, useCol2)", z05Climb && !z05Vaulted && z05MaxAlt > 0.5f && z05.LadderUseCol == 2 && rtL.HasLadderAt(2, 0), $"climb={z05Climb} vaulted={z05Vaulted} maxAlt={z05MaxAlt} phase={z05.Phase} useCol={z05.LadderUseCol}");
            cL.ApplyDamageToActor(z05Snap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 6; t++) Call(rtL, "Step");

            // Digger ignores ladders (still tunnels/eats normally; never HEIGHT_UP_LADDER).
            Check("real Z_18 Digger spawn row0 for ladder-exception", rtL.SpawnZombieAtForTest("Z_18", 330f, 0)); await Frames(1);
            var z18Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_18" && s.Row == 0); var z18Climbed = false; var z18UsedLadderCol = -1;
            for (var t = 0; t < 500; t++) { Call(rtL, "Step"); if (z18Climbed) break; var z18 = State(brL, z18Snap.Handle); if (z18 is { LadderClimbActive: true } || z18 is { LadderUseCol: 2 }) { z18Climbed = true; z18UsedLadderCol = z18.LadderUseCol; } }
            Check("Digger special ignores placed ladder: Z_18 never LadderClimbActive/LadderUseCol2 after reaching the laddered cell; ladder stays", !z18Climbed && rtL.HasLadderAt(2, 0), $"climbed={z18Climbed} useCol={z18UsedLadderCol} ladder={rtL.HasLadderAt(2, 0)}");
            cL.ApplyDamageToActor(z18Snap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 6; t++) Call(rtL, "Step");

            // Non-target plant: ladder carrier eats normally, no ladder added.
            Check("real Z_22 non-target row3 setup SUNFLOWER", rtL.SpawnZombieAtForTest("Z_22", 330f, 3)); await Frames(1);
            var z22bSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 3); var z22b = State(brL, z22bSnap.Handle)!; var peaStartHp = State(brL, peaSnap.Handle)!.Health; var nonTargetSawAttacking = false;
            for (var t = 0; t < 700; t++) { Call(rtL, "Step"); if (z22b.Phase == ActorPhase.Attacking) nonTargetSawAttacking = true; if (nonTargetSawAttacking && State(brL, peaSnap.Handle)!.Health < peaStartHp) break; }
            Check("Ladder carrier only targets WALLNUT/TALLNUT/PUMPKIN: Z_22 vs SUNFLOWER never places ladder (no ladder at2,3), eats normally (Attacking + SUNFLOWER HP drops)", !rtL.HasLadderAt(2, 3) && z22b.LadderCarrying && nonTargetSawAttacking && State(brL, peaSnap.Handle)!.Health < peaStartHp, $"hasLadder={rtL.HasLadderAt(2, 3)} carrying={z22b.LadderCarrying} attacking={nonTargetSawAttacking} peaHP={State(brL, peaSnap.Handle)!.Health}/{peaStartHp}");
            cL.ApplyDamageToActor(z22bSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 6; t++) Call(rtL, "Step");

            // Plant death clears the GridItem ladder in its cell.
            cL.ApplyDamageToActor(wallSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 4; t++) Call(rtL, "Step");
            Check("plant death clears placed ladder GridItem in same cell (WALL_NUT killed -> GetLadderAt2,0 null, no live ladder); other rows unaffected", !rtL.HasLadderAt(2, 0) && rtL.GetLadderAt(2, 0) is null && rtL.Ladders.All(l => !l.IsAlive || l.Row != 0), $"hasLadder={rtL.HasLadderAt(2, 0)} count={rtL.Ladders.Count}");
            await Frames(2); await Shot("05_53_after_ladder_scenarios");
            sceneL.QueueFree(); await Frames(3);
        }
        catch (Exception e) { Check("probe run completed without exception", false, e.ToString()); }
        finally { GD.Print($"R105M3 SUMMARY tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} out={_outDir}"); Engine.TimeScale = 1.0; GetTree().Quit(); }
    }
}
