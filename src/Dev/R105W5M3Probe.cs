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
    /// <summary>R112 independent source oracle for one UpdateZombieWalking _ground step
    /// (same formula as AdvanceGait, re-derived from the pre-tick state fields).</summary>
    private static float GroundGaitDelta(ActorInstance actor)
    {
        var walk = actor.ActiveWalk;
        if (walk is null) return 0f;
        var ground = walk.GroundFor(actor.WalkAnimation);
        if (ground.Count < walk.FrameCount) return 0f;
        var frame = Math.Clamp(actor.WalkFrame, 0, walk.FrameCount - 2);
        var delta = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (actor.WalkRateFps / 100f) * actor.ZombieScale;
        return delta * (ZombieAttackRules.IsWalkingBackwards(actor) ? -1f : 1f);
    }
    private static Node? FindDescendantNamed(Node root, string part)
    {
        if (root.Name.ToString().Contains(part, StringComparison.Ordinal)) return root;
        foreach (var child in root.GetChildren()) { var hit = FindDescendantNamed(child, part); if (hit != null) return hit; }
        return null;
    }
    private static bool HasDescendantNamed(Node root, string part) => FindDescendantNamed(root, part) != null;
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
            Check("5-3 full roof intro8380/5kf/house PLAYERS_ROOF/street3types[Z_01,Z_02,Z_22]/capacity10/chooseyourseeds/noDave; music grazetheroof; background5/slots6; 15 preplaced pots cols0..2", intro53 is { DurationTicks: 8380 } && intro53.Camera.Keyframes.Count == 5 && intro53.Camera.Keyframes[^1].Tick == 6000 && intro53.HouseLabel?.TextKey == "PLAYERS_ROOF" && street53 is not null && street53.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_22" }) && street53.Capacity == 10 && intro53.Music?.Track == "chooseyourseeds" && d53.Dave is null && d53.Music.Track == "grazetheroof" && Math.Abs((double)d53.Music.LoopOffsetSeconds - 3.999637188208617) < 0.00001 && d53.Background.Texture == "background5.jpg" && d53.Presentation.Background == "background5.jpg" && d53.Presentation.SeedBankSlots == 6 && d53.Presentation.BackgroundOffsetX == -220 && d53.Lawn?.MowerEntryTicks == 550 && d53.ReadySetPlant is { Enabled: true, DurationTicks: 1830 } && d53.FirstCountdownReplay == 1800 && FlowerPotRules.PreplacedRoofCells(43).Length == 15, $"intro={(intro53 is not null)} dur={intro53?.DurationTicks} keys={intro53?.Camera.Keyframes.Count} house={intro53?.HouseLabel?.TextKey} street=[{string.Join(",", street53?.Types ?? new List<string>())}] preview={intro53?.Music?.Track} music={d53.Music.Track}/{d53.Music.LoopOffsetSeconds} pots={FlowerPotRules.PreplacedRoofCells(43).Length}");
            var impl5 = data.Levels.Where(l => l.Definition.Area == 5 && LevelSceneRoute.IsImplemented(l.Definition, data)).Select(l => l.Id).ToList();
            Check("only 5-1+5-2+5-3 routed among5x;5-4..5-9 still not;5-10 cap false;5-1/5-2 unchanged caps", impl5.SequenceEqual(new[] { "5-1", "5-2", "5-3" }) && !LevelSceneRoute.IsImplemented("5-4", data) && !LevelSceneRoute.IsImplemented("5-10", data) && d51.SeedBank.Chooser!.Pool.Count == 33 && d52.SeedBank.Chooser!.Pool.Count == 34 && d51.NextLevel == "5-2" && d52.NextLevel == "5-3", $"impl5=[{string.Join(",", impl5)}] impl54={LevelSceneRoute.IsImplemented("5-4", data)}");
            var p35 = catalog.Get("P_35"); var z22def = catalog.Get("Z_22"); var kdef = catalog.GetProjectile("KERNEL"); var bdef = catalog.GetProjectile("BUTTER");
            Check("P_35 implemented health300 shoot anim_shooting24..57/34f rate35 counter30 origins kernel(19,-37) butter(12,-56); shooter launch300 jitter15 flags13 secondary BUTTER roll4", p35.Status == ActorImplementationStatus.Implemented && p35.Health == 300 && p35.Shoot is { StartFrame: 24, EndFrame: 57, FrameCount: 34, Rate: 35f, Counter: 30, OriginX: 19, OriginY: -37, SecondaryOriginX: 12, SecondaryOriginY: -56 } && p35.FindComponent("shooter") is { } sh35 && sh35.GetInt("launchRate", 0) == 300 && sh35.GetInt("launchResetJitter", 0) == 15 && sh35.GetInt("attackOffsetX", 0) == 60 && sh35.GetInt("damageRangeFlags", 0) == 13 && sh35.GetString("secondaryProjectile", "") == "BUTTER" && sh35.GetInt("butterRollModulus", 0) == 4, $"status={p35.Status} shoot={p35.Shoot?.StartFrame}..{p35.Shoot?.EndFrame} counter={p35.Shoot?.Counter} origin={p35.Shoot?.OriginX},{p35.Shoot?.OriginY} secondary={p35.Shoot?.SecondaryOriginX},{p35.Shoot?.SecondaryOriginY} roll={p35.FindComponent("shooter")?.GetInt("butterRollModulus", 0)}");
            var butterBitsProfile = ProjectileParticleCatalog.Get(ProjectileSplatKind.Butter)!;
            Check("R106 KERNEL20 rot0 speed-.2..-.08 minZ-30 scale.95 / BUTTER40 rot-.8796459 speed-.08..-.02 minZ-32 scale.8 LOBBED flags13; Butter bits6..10 spin-200..200 t0 dist1 offset-20,63", kdef.Damage == 20 && kdef.Family == ProjectileFamily.Kernel && kdef.Motion == ProjectileMotionKind.Lobbed && kdef.LobbedRotationStart == 0f && kdef.LobbedRotationSpeedMin == -0.2f && kdef.LobbedRotationSpeedMax == -0.08f && kdef.LobbedMinCollisionZ == -30f && kdef.DrawScale == 0.95f && kdef.Image.EndsWith("Cornpult_kernal.png") && kdef.RangeFlags == (DamageRangeFlags)13 && bdef.Damage == 40 && bdef.Family == ProjectileFamily.Butter && bdef.Motion == ProjectileMotionKind.Lobbed && MathF.Abs(bdef.LobbedRotationStart + 0.879645943f) < 1e-6f && bdef.LobbedRotationSpeedMin == -0.08f && bdef.LobbedRotationSpeedMax == -0.02f && bdef.LobbedMinCollisionZ == -32f && bdef.DrawScale == 0.8f && bdef.Image.EndsWith("Cornpult_butter.png") && bdef.RangeFlags == (DamageRangeFlags)13 && ProjectileParticleCatalog.KindFor("BUTTER") == ProjectileSplatKind.Butter && butterBitsProfile is { HasSplat: false, HasBits: true, BitsDuration: 30, BitsCountMin: 6f, BitsCountMax: 10f, SplatOffsetX: -20f, SplatOffsetY: 63f } && butterBitsProfile.BitsSpinSpeed.Evaluate(0f, 0f) == -200f && butterBitsProfile.BitsSpinSpeed.Evaluate(0f, 1f) == 200f && butterBitsProfile.BitsRadiusMax == 20f, $"kernel={kdef.Damage}/{kdef.Family}/{kdef.Image} butter={bdef.Damage}/{bdef.Family}/{bdef.Image} kind={ProjectileParticleCatalog.KindFor("BUTTER")}");
            var psTest = new ProjectileParticleSystem(11u); psTest.Spawn(ProjectileSplatKind.Butter, 100f, 100f, 0); var psAe0 = psTest.ActiveEffects; var psAp0 = psTest.ActiveParticles; var psR0 = psTest.RenderItems.Count; psTest.Advance(); var psAe1 = psTest.ActiveEffects; var psAp1 = psTest.ActiveParticles;
            Check("ButterSplat system direct spawn lasts: 6..10 source bits active after spawn and one Advance (30t lifetime)", psAe0 == 1 && psAe1 == 1 && psAp0 >= 6 && psAp0 <= 10 && psAp1 == psAp0 && psR0 >= 6, $"afterSpawn effects={psAe0} particles={psAp0} render={psR0}; afterAdvance effects={psAe1} particles={psAp1}");
            Check("Z_22 implemented body500 armor LADDER shield500/type3 ladder component before walker; Zombie_ladder reanim anim_ladderwalk/anim_walk/anim_placeladder12f; attackRect10/50; ladder targets data markers only WALL_NUT/TALL_NUT/PUMPKIN; R106 damageStates + shield damage1/2/particle", z22def.DamageStates is { ArmUpperTrack: "Zombie_ladder_outerarm_upper", ArmUpperImage: "IMAGE_REANIM_ZOMBIE_LADDER_OUTERARM_UPPER2", ArmTrack: "Zombie_outerarm_hand", ArmParticle.Image: "reanim/Zombie_outerarm_hand.png", HeadParticle.Image: "particles/ZombieLadderHead.png" } zds && z22def.ArmorAppearance?.Shield is { Track: "Zombie_ladder_1", Stages.Count: 2, Depleted.Particle: not null, Depleted.ParticleActorOffsetX: 31f, Depleted.ParticleActorOffsetY: 80f } zshield && zshield.Stages[0].ImageFile == "reanim/Zombie_ladder_1_damage1.png" && zshield.Stages[1].ImageFile == "reanim/Zombie_ladder_1_damage2.png" && zshield.Depleted!.Particle!.Image == "reanim/Zombie_ladder_1_damage2.png" && zshield.Depleted.Particle.DurationTicks == 100 && zshield.Depleted.Particle.LaunchAngleMin == 100f && zshield.Depleted.Particle.LaunchSpeed == 2f && zshield.Depleted.Particle.GravityPerTick == 0.17f && zshield.Depleted.Particle.SpinSpeedMin == -500f && zshield.Depleted.Particle.SpinSpeedMax == -400f && z22def.Status == ActorImplementationStatus.Implemented && z22def.Health == 500 && z22def.Components.Select(c => c.Type).SequenceEqual(new[] { "health", "armor", "ladder", "walker" }) && z22def.Reanim is { Body: "Zombie_ladder", Walk: "anim_walk", Eat: "anim_eat" } && z22def.Walk is { Animation: "anim_walk", FrameCount: 47 } && z22def.Ladder is { CarryWalkAnimation: "anim_ladderwalk", PlaceFrameCount: 12, PlaceRateFps: 24f, PlaceTicks: 50, ClimbStep: 0.8f, ClimbExitAltitude: 90f, ClimbSlowSpeedThreshold: 0.5f, ClimbSlowStepX: 0.5f } && z22def.Melee is { AttackLeft: 10, AttackWidth: 50 } && catalog.Plants.Where(p => p.LadderTarget).Select(p => p.LegacyId).OrderBy(x => x).SequenceEqual(new[] { "PUMPKIN", "TALL_NUT", "WALL_NUT" }), $"status={z22def.Status} comps=[{string.Join(",", z22def.Components.Select(c => c.Type))}] body={z22def.Reanim?.Body} walk={z22def.Walk?.Animation} targets=[{string.Join(",", catalog.Plants.Where(p => p.LadderTarget).Select(p => p.LegacyId))}]");

            // ---------- R106 ApplyButter source CanBeFrozen matrix (pure actors, shared host) ----------
            var gateHost = new NullActorHost(0x106u); long gateHandle = 0x106000;
            ActorInstance GateSpawn(string id) => ActorSimulation.Spawn(catalog, catalog.Get(id), gateHandle++, 100f, 100f, 0, 0, false, gateHost);
            var gateBungee = GateSpawn("Z_21"); gateBungee.BungeePhase = BungeeComponent.Diving;
            var gateBungeeDivingRejected = !ActorSimulation.ApplyButter(gateBungee, gateHost) && gateBungee.ButteredCounter == 0;
            gateBungee.BungeePhase = BungeeComponent.AtBottom;
            var gateBungeeBottomApplied = ActorSimulation.ApplyButter(gateBungee, gateHost) && gateBungee.ButteredCounter == 400;
            var gateCatapult = GateSpawn("Z_23");
            var gateCatapultApplied = ActorSimulation.ApplyButter(gateCatapult, gateHost) && gateCatapult.ButteredCounter == 400;
            var gateVault = GateSpawn("Z_05"); gateVault.Phase = ActorPhase.Vaulting;
            var gateVaultRejected = !ActorSimulation.ApplyButter(gateVault, gateHost) && gateVault.ButteredCounter == 0;
            gateVault.Phase = ActorPhase.Walking;
            var gateVaultWalkingApplied = ActorSimulation.ApplyButter(gateVault, gateHost) && gateVault.ButteredCounter == 400;
            var gatePogo = GateSpawn("Z_19"); gatePogo.State = PogoComponent.StateBouncing;
            var gatePogoBounceRejected = !ActorSimulation.ApplyButter(gatePogo, gateHost) && gatePogo.ButteredCounter == 0;
            gatePogo.State = PogoComponent.StateNormal; gatePogo.Altitude = 25f;
            var gatePogoApplied = ActorSimulation.ApplyButter(gatePogo, gateHost) && gatePogo.ButteredCounter == 400 && gatePogo.Altitude == 0f;
            var gateDigger = GateSpawn("Z_18"); gateDigger.Underground = true;
            var gateDiggerUndergroundRejected = !ActorSimulation.ApplyButter(gateDigger, gateHost);
            gateDigger.Underground = false;
            var gateDiggerNormalApplied = ActorSimulation.ApplyButter(gateDigger, gateHost) && gateDigger.ButteredCounter == 400;
            var gateJack = GateSpawn("Z_16"); gateJack.State = JackInTheBoxComponent.StatePopping;
            var gateJackPoppingRejected = !ActorSimulation.ApplyButter(gateJack, gateHost);
            gateJack.State = 0;
            var gateJackNormalApplied = ActorSimulation.ApplyButter(gateJack, gateHost) && gateJack.ButteredCounter == 400;
            var gateBalloon = GateSpawn("Z_17");
            var gateBalloonFlyingRejected = !ActorSimulation.ApplyButter(gateBalloon, gateHost);
            var gateDropHead = GateSpawn("Z_01"); var gateDropApplied = ActorSimulation.ApplyButter(gateDropHead, gateHost) && gateDropHead.ButteredCounter == 400;
            var gateDropDamage = ActorSimulation.ApplyDamage(gateDropHead, 200, DamageKind.Normal, gateHost);
            var gateDropHeadCleared = gateDropHead.HeadDropped && gateDropHead.ButteredCounter == 0 && !gateDropHead.Immobilized;
            Check("R106 ApplyButter uses IceTrapRules.CanBeFrozen: BUNGEE Diving rejected but AT_BOTTOM sets400; CATAPULT allowed; Vaulting rejected/Walking allowed; bouncing POGO rejected/normal sets400+alt0; Digger underground rejected/normal allowed; Jack popping rejected/normal allowed; Flying balloon rejected", gateBungeeDivingRejected && gateBungeeBottomApplied && gateCatapultApplied && gateVaultRejected && gateVaultWalkingApplied && gatePogoBounceRejected && gatePogoApplied && gateDiggerUndergroundRejected && gateDiggerNormalApplied && gateJackPoppingRejected && gateJackNormalApplied && gateBalloonFlyingRejected, $"bungeeDive={gateBungeeDivingRejected} bungeeBottom={gateBungeeBottomApplied} catapult={gateCatapultApplied} vaultReject={gateVaultRejected} vaultWalk={gateVaultWalkingApplied} pogoBounceReject={gatePogoBounceRejected} pogoApplyAlt0={gatePogoApplied} diggerUndergroundReject={gateDiggerUndergroundRejected} diggerNormal={gateDiggerNormalApplied} jackPoppingReject={gateJackPoppingRejected} jackNormal={gateJackNormalApplied} balloonFlyingReject={gateBalloonFlyingRejected}");
            Check("R106 Zombie::DropHead clears butter: buttered Z_01 takes200 body (270→70 <1/3) -> HeadDropped=true, ButteredCounter=0, Immobilized=false immediately", gateDropApplied && gateDropHeadCleared, $"dropApplied={gateDropApplied} damaged={gateDropDamage} head={gateDropHead.HeadDropped} butter={gateDropHead.ButteredCounter} immobilized={gateDropHead.Immobilized}");

            // ---------- R107 universal butter immobilization across non-Walker components + death zeroing ----------
            var freezeHost = new NullActorHost(0x107u); long freezeHandle = 0x107000;
            ActorInstance FreezeSpawn(string id) { var a = ActorSimulation.Spawn(catalog, catalog.Get(id), freezeHandle++, 100f, 100f, 0, 0, true, freezeHost); freezeHost.Zombies.Add(a); return a; }
            var freezeJack = FreezeSpawn("Z_16"); var jackComp = freezeJack.GetComponent<JackInTheBoxComponent>()!; var jackSongBefore = jackComp.SongPlaying; var stopBefore = freezeHost.StopCues.Count; var freezeJackApplied = ActorSimulation.ApplyButter(freezeJack, freezeHost); var jackSongStopped = jackSongBefore && !jackComp.SongPlaying && freezeHost.StopCues.Skip(stopBefore).Contains(jackComp.Spec.StartCue); freezeJack.StateTimer = 50; var jackState0 = freezeJack.State;
            var freezeDigger = FreezeSpawn("Z_18"); freezeDigger.Underground = false; freezeDigger.OffGroundOnly = false; freezeDigger.Phase = ActorPhase.Walking; freezeDigger.StateTimer = 50; var diggerState0 = freezeDigger.State; var freezeDiggerApplied = ActorSimulation.ApplyButter(freezeDigger, freezeHost);
            var freezePaper = FreezeSpawn("Z_06"); freezePaper.State = NewspaperComponent.StateMaddending; freezePaper.StateTimer = 50; var freezePaperApplied = ActorSimulation.ApplyButter(freezePaper, freezeHost);
            var freezeDancer = FreezeSpawn("Z_09"); freezeDancer.StateTimer = 50; var dancerState0 = freezeDancer.State; var freezeDancerApplied = ActorSimulation.ApplyButter(freezeDancer, freezeHost);
            var freezePogo = FreezeSpawn("Z_19"); freezePogo.State = PogoComponent.StateNormal; freezePogo.StateTimer = 50; var pogoState0 = freezePogo.State; var freezePogoApplied = ActorSimulation.ApplyButter(freezePogo, freezeHost);
            var freezeBalloon = FreezeSpawn("Z_17"); freezeBalloon.Flying = false; freezeBalloon.State = BalloonComponent.StateWalking; freezeBalloon.Phase = ActorPhase.Walking; freezeBalloon.StateTimer = 50; var balloonState0 = freezeBalloon.State; var freezeBalloonApplied = ActorSimulation.ApplyButter(freezeBalloon, freezeHost);
            var freezeBungee = GateSpawn("Z_21"); freezeBungee.AiEnabled = true; freezeBungee.BungeePhase = BungeeComponent.AtBottom; freezeBungee.StateTimer = 50; var freezeBungeeAnim0 = freezeBungee.BungeeAnimElapsed; var freezeBungeeApplied = ActorSimulation.ApplyButter(freezeBungee, gateHost);
            for (var t = 0; t < 60; t++) { ActorSimulation.Step(freezeJack, freezeHost); ActorSimulation.Step(freezeDigger, freezeHost); ActorSimulation.Step(freezePaper, freezeHost); ActorSimulation.Step(freezeDancer, freezeHost); ActorSimulation.Step(freezePogo, freezeHost); ActorSimulation.Step(freezeBalloon, freezeHost); }
            for (var t = 0; t < 30; t++) ActorSimulation.Step(freezeBungee, gateHost);
            var allFrozenTimers = freezeJack.StateTimer == 50 && freezeJack.State == jackState0 && freezeDigger.StateTimer == 50 && freezeDigger.State == diggerState0 && freezePaper.State == NewspaperComponent.StateMaddending && freezePaper.StateTimer == 50 && freezeDancer.State == dancerState0 && freezeDancer.StateTimer == 50 && freezePogo.State == pogoState0 && freezePogo.StateTimer == 50 && freezeBalloon.State == balloonState0 && freezeBalloon.StateTimer == 50 && freezeBungee.StateTimer == 50 && freezeBungee.BungeeAnimElapsed == freezeBungeeAnim0;
            Check("R107 butter frozen by shared IsImmobilizied: 60 Steps freeze Jack timer/song, Digger, Newspaper gasp, Dancer, Pogo, Balloon walking; Bungee AT_BOTTOM 30 Steps freeze; all counters400-60/30", freezeJackApplied && freezeDiggerApplied && freezePaperApplied && freezeDancerApplied && freezePogoApplied && freezeBalloonApplied && freezeBungeeApplied && allFrozenTimers && freezeJack.ButteredCounter == 340 && freezeDigger.ButteredCounter == 340 && freezePaper.ButteredCounter == 340 && freezeDancer.ButteredCounter == 340 && freezePogo.ButteredCounter == 340 && freezeBalloon.ButteredCounter == 340 && freezeBungee.ButteredCounter == 370 && jackSongStopped, $"applied(J={freezeJackApplied},D={freezeDiggerApplied},N={freezePaperApplied},Da={freezeDancerApplied},Po={freezePogoApplied},Ba={freezeBalloonApplied},Bu={freezeBungeeApplied}) timersOk={allFrozenTimers} timers(J={freezeJack.StateTimer}/{freezeJack.State}:{jackState0},D={freezeDigger.StateTimer}/{freezeDigger.State}:{diggerState0},N={freezePaper.StateTimer}/{freezePaper.State},Da={freezeDancer.StateTimer}/{freezeDancer.State}:{dancerState0},Po={freezePogo.StateTimer}/{freezePogo.State}:{pogoState0},Ba={freezeBalloon.StateTimer}/{freezeBalloon.State}:{balloonState0},Bu={freezeBungee.StateTimer}/{freezeBungee.BungeeAnimElapsed}:{freezeBungeeAnim0}) counters(J={freezeJack.ButteredCounter},D={freezeDigger.ButteredCounter},N={freezePaper.ButteredCounter},Da={freezeDancer.ButteredCounter},Po={freezePogo.ButteredCounter},Ba={freezeBalloon.ButteredCounter},Bu={freezeBungee.ButteredCounter}) jackSongBefore={jackSongBefore} stopped={jackSongStopped} stopCues=[{string.Join(",", freezeHost.StopCues)}]");

            var mowButter = GateSpawn("Z_01"); var mowApplied = ActorSimulation.ApplyButter(mowButter, gateHost); var mowRet = ActorSimulation.ApplyDamage(mowButter, 1800, DamageKind.Mower, gateHost);
            var burnButter = GateSpawn("Z_01"); var burnApplied = ActorSimulation.ApplyButter(burnButter, gateHost); var burnRet = burnButter.ApplyBurn();
            var deathButter = GateSpawn("Z_01"); var deathApplied = ActorSimulation.ApplyButter(deathButter, gateHost); var deathRet = ActorSimulation.ApplyDamage(deathButter, 10000, DamageKind.Normal, gateHost);
            var dieLootButter = GateSpawn("Z_01"); var dieLootApplied = ActorSimulation.ApplyButter(dieLootButter, gateHost); var dieLootRet = ActorSimulation.DieWithLoot(dieLootButter, gateHost);
            Check("R107 MowDown/ApplyBurn/PlayDeathAnim/DieWithLoot clear ButteredCounter=0 (no butter overlay survives death); MowSquash/Ash/DeathStarted/Remove states set", mowApplied && mowButter.MowerSquashStarted && mowButter.ButteredCounter == 0 && burnApplied && burnRet && burnButter.AshDeathStarted && burnButter.ButteredCounter == 0 && deathApplied && deathRet && deathButter.DeathStarted && deathButter.ButteredCounter == 0 && dieLootApplied && dieLootRet && dieLootButter.RemoveRequested && dieLootButter.ButteredCounter == 0, $"mower(applied={mowApplied},ret={mowRet},squash={mowButter.MowerSquashStarted},butter={mowButter.ButteredCounter}) burn(applied={burnApplied},ret={burnRet},ash={burnButter.AshDeathStarted},butter={burnButter.ButteredCounter}) death(applied={deathApplied},ret={deathRet},started={deathButter.DeathStarted},butter={deathButter.ButteredCounter}) dieLoot(applied={dieLootApplied},ret={dieLootRet},removed={dieLootButter.RemoveRequested},butter={dieLootButter.ButteredCounter})");

            // ---------- real5-3 scene: chooser pool35 -> Battle 20 waves / 15 pots / KERNEL card ----------
            var profile = WriteProfile("W5M3Fresh53", 43, false, 34); OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
            Engine.TimeScale = 0.0; GetTree().Paused = false; var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn"); var scene = packed.Instantiate<LevelScene>();
            SetFld(scene, "_levelId", "5-3"); SetFld(scene, "_seed", 20261277u); AddChild(scene); await Frames(4);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            var previewIds53 = rt.PreviewHandles.Select(h => h.ActorId).ToList();
            Check("R106 real5-3 intro street preview contains LADDER Z_22 and only real wave-candidate types: Z_01x6+Z_02x2+Z_22x1=9, no Z_05/Z_03/Z_21", previewIds53.Count == 9 && previewIds53.Count(id => id == "Z_01") == 6 && previewIds53.Count(id => id == "Z_02") == 2 && previewIds53.Count(id => id == "Z_22") == 1 && !previewIds53.Contains("Z_05") && !previewIds53.Contains("Z_03") && !previewIds53.Contains("Z_21") && rt.StreetSlots.Count == 9, $"preview=[{string.Join(",", previewIds53.GroupBy(x => x).Select(g => g.Key + "x" + g.Count()))}] slots={rt.StreetSlots.Count}");
            var previewBridge = (ActorSceneBridge)rt.Bridge;
            var previewZ22Handle = rt.PreviewHandles.First(h => h.ActorId == "Z_22").Id;
            var previewZ22 = State(previewBridge, previewZ22Handle)!;
            Check("R107 off-board preview Z_22 keeps single generic PickRandomSpeed range .23..37 (no on-board carrying reroll)", previewZ22.IsPreview && previewZ22.Speed >= 0.23f && previewZ22.Speed <= 0.37f, $"previewZ22 speed={previewZ22.Speed}");
            var guardIntro = 0; while (rt.Phase == LevelPhase.Intro && guardIntro++ < 100000) rt.SeekTo(rt.TimelineTick + 1);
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
            var requestCursor = rt.ProjectileRequests.Count; var kernelRotationStart = float.NaN; var butterRotationStart = float.NaN; var kernelRotationSpeed = float.NaN; var butterRotationSpeed = float.NaN; var realKernelScale = float.NaN; var realButterScale = float.NaN;
            kernelOrigin = new Vector2(float.NaN, float.NaN); butterOrigin = kernelOrigin;
            var butterStarts = 0; var kernelStarts = 0; var seenIds = new HashSet<string>(); var lastPending = false; var lastGen = kernelState.ShotGeneration; var currentLaunchWasButter = false; int kernelHit = -1, butterHit = -1; int prevHp = target.Health;
            var cueCursor = rt.Audio.CueLog.Count; var kernelImpactCues = new List<string>(); var butterImpactCues = new List<string>(); var butterHitStep = -1; int butterApplied = -1; var butterAppliedX = 0f; var beforeParticles = rt.ProjectileParticles.SpawnedEffects; var butterParticleDelta = 0; var butterActiveAtHit = 0; var sawButterVisualTracks = false; var sawKernelVisualTracks = false;
            for (var step = 0; step < 4000; step++)
            {
                Call(rt, "Step");
                var stepCues = rt.Audio.CueLog.Skip(cueCursor).ToList(); cueCursor = rt.Audio.CueLog.Count;
                while (requestCursor < rt.ProjectileRequests.Count)
                {
                    var request = rt.ProjectileRequests[requestCursor++];
                    if (request.ProjectileId == "KERNEL" && float.IsNaN(kernelOrigin.X)) kernelOrigin = new Vector2(request.X, request.Y);
                    if (request.ProjectileId == "BUTTER" && float.IsNaN(butterOrigin.X)) butterOrigin = new Vector2(request.X, request.Y);
                }
                foreach (var liveLob in rt.Projectiles.OfType<LobbedProjectile>())
                {
                    if (liveLob.ProjectileId == "KERNEL" && float.IsNaN(kernelRotationSpeed)) { kernelRotationSpeed = liveLob.RotationSpeed; kernelRotationStart = liveLob.Rotation - liveLob.RotationSpeed; realKernelScale = liveLob.DrawScale; }
                    if (liveLob.ProjectileId == "BUTTER" && float.IsNaN(butterRotationSpeed)) { butterRotationSpeed = liveLob.RotationSpeed; butterRotationStart = liveLob.Rotation - liveLob.RotationSpeed; realButterScale = liveLob.DrawScale; }
                }
                var pendingNow = kernelState.KernelButterPending;
                if (kernelState.ShotGeneration != lastGen)
                {
                    lastGen = kernelState.ShotGeneration; currentLaunchWasButter = pendingNow;
                    if (pendingNow) butterStarts++; else kernelStarts++;
                    if (pendingNow) butterLaunchShotTick = kernelState.ShotTick; else kernelLaunchShotTick = kernelState.ShotTick;
                    if (pendingNow && !(kernelState.ActiveShoot is { OriginX: 12, OriginY: -56 } && kernelState.ProjectileDefinition?.Id == "BUTTER")) butterLaunchShotTick = -99;
                    if (!pendingNow && kernelState.ProjectileDefinition?.Id != "KERNEL") kernelLaunchShotTick = -99;
                }
                if (pendingNow)
                {
                    kernelNode?.SyncVisualFrame(); if (kernelNode?.Sprite?.Body is { } kb && kb.HiddenTracks.Contains("Cornpult_kernal") && !kb.HiddenTracks.Contains("Cornpult_butter")) sawButterVisualTracks = true;
                }
                else if (lastPending && currentLaunchWasButter)
                {
                    butterReleaseShotTick = kernelState.ShotTick;
                }
                if (currentLaunchWasButter == false && kernelState.ShotActive && kernelState.ShotTick == 29) kernelReleaseShotTick = 29;
                foreach (var p in rt.Projectiles) if (seenIds.Add(p.ProjectileId)) { if (p.ProjectileId == "KERNEL") seenKernel = true; if (p.ProjectileId == "BUTTER") seenButter = true; }
                var afterHp = target.Health; var drop = prevHp - afterHp; prevHp = afterHp;
                if (drop == 20 && kernelHit < 0) { kernelHit = 20; kernelImpactCues = stepCues; }
                if (drop == 40 && butterHit < 0) { butterHit = 40; butterHitStep = step; butterParticleDelta = rt.ProjectileParticles.SpawnedEffects - beforeParticles; butterActiveAtHit = rt.ProjectileParticles.ActiveEffects; butterImpactCues = stepCues; }
                if (target.ButteredCounter > 0 && butterApplied < 0) { butterApplied = target.ButteredCounter; butterAppliedX = target.X; }
                lastPending = pendingNow;
                if (seenKernel && seenButter && butterApplied == 400 && kernelHit == 20 && butterHit == 40 && kernelReleaseShotTick == 29 && butterReleaseShotTick == 29) break;
            }
            kernelNode?.SyncVisualFrame();
            if (kernelNode?.Sprite?.Body is { } kb2 && !kernelState.KernelButterPending && !kb2.HiddenTracks.Contains("Cornpult_kernal") && kb2.HiddenTracks.Contains("Cornpult_butter")) sawKernelVisualTracks = true;
            var potDelta = ActorSimulation.PlantFirePotOffsetY(kernelState, bridge);
            var expKernelOrigin = new Vector2(kernelState.X + 19f, kernelState.Y - 37f + potDelta);
            var expButterOrigin = new Vector2(kernelState.X + 12f, kernelState.Y - 56f + potDelta);
            Check("R106 real projectile spawn requests on preset pot (-5): KERNEL at mX+19/Y-37-5 and BUTTER at mX+12/Y-56-5; shot counter30 release at ShotTick29", seenKernel && seenButter && kernelLaunchShotTick == 0 && butterLaunchShotTick == 0 && kernelReleaseShotTick == 29 && butterReleaseShotTick == 29 && kernelState.ShotsFired >= 2 && potDelta == -5f && kernelOrigin.DistanceTo(expKernelOrigin) < 0.01f && butterOrigin.DistanceTo(expButterOrigin) < 0.01f, $"seenKernel={seenKernel} seenButter={seenButter} starts(K={kernelStarts},B={butterStarts}) launchTicks(K={kernelLaunchShotTick},B={butterLaunchShotTick}) releaseTicks(K={kernelReleaseShotTick},B={butterReleaseShotTick}) actualSpawn(K={kernelOrigin},B={butterOrigin}) expected(K={expKernelOrigin},B={expButterOrigin}) potDelta={potDelta} shots={kernelState.ShotsFired}");
            Check("R106 live projectile values: KERNEL rotationStart~0 speed[-.2,-.08] scale.95; BUTTER rotationStart-.879645943 speed[-.08,-.02] scale.8", MathF.Abs(kernelRotationStart) < 1e-5f && kernelRotationSpeed >= -0.2f && kernelRotationSpeed <= -0.08f && realKernelScale == 0.95f && MathF.Abs(butterRotationStart + 0.879645943f) < 1e-5f && butterRotationSpeed >= -0.08f && butterRotationSpeed <= -0.02f && realButterScale == 0.8f, $"live KERNEL start={kernelRotationStart} speed={kernelRotationSpeed} scale={realKernelScale}; BUTTER start={butterRotationStart} speed={butterRotationSpeed} scale={realButterScale}");
            Check("1/4 Rand(4) switch observed in actual shots: multiple launches produced both kernel and butter states (roll at StartShot, ProjectileDefinition/ActiveShoot switched, reset at FireTick)", kernelStarts + butterStarts >= 2 && butterStarts >= 1 && kernelStarts >= 1 && seenKernel && seenButter, $"kernelStarts={kernelStarts} butterStarts={butterStarts} shots={kernelState.ShotsFired}");
            Check("Kernel/Butter state shows butter tracks (Cornpult_kernal hidden, Cornpult_butter shown) while pending and restores kernel tracks after Fire reset", sawButterVisualTracks && sawKernelVisualTracks, $"butterTracks={sawButterVisualTracks} kernelTracks={sawKernelVisualTracks} pending={kernelState.KernelButterPending}");
            Check("actual lobbed hits: KERNEL deals20, BUTTER deals40; both bypass LADDER/armor class flags13; ButterSplat particle spawned on BUTTER impact at source offset", kernelHit == 20 && butterHit == 40 && butterParticleDelta > 0 && butterActiveAtHit > 0 && rt.LastProjectileHit is not null, $"kernelHit={kernelHit} butterHit={butterHit} butterHitStep={butterHitStep} particleDelta={butterParticleDelta} activeAtHit={butterActiveAtHit} hitCount={rt.ProjectileHitCount} last={rt.LastProjectileHit?.ProjectileId}");
            Check("R108 real impact audio: KERNEL hit only kernel_splat (no generic hit/plastichit/shield_hit); BUTTER hit butter with no generic hit; target Z_01 has no helmet", kernelImpactCues.Contains("kernel_splat") && !kernelImpactCues.Contains("hit") && !kernelImpactCues.Contains("plastichit") && !kernelImpactCues.Contains("shield_hit") && butterImpactCues.Contains("butter") && !butterImpactCues.Contains("hit"), $"kernelHitCues=[{string.Join(",", kernelImpactCues)}] butterHitCues=[{string.Join(",", butterImpactCues)}]");
            var r108KernelGround = ArmorFoley.ProjectileImpactCuesFor("KERNEL");
            var r108ButterGround = ArmorFoley.ProjectileImpactCuesFor("BUTTER");
            Check("R108 targetless ground PlayImpactSound(nullptr): KERNEL→kernel_splat only; BUTTER→butter only (same projectile-type route as DoImpact(null))", r108KernelGround.SequenceEqual(new[] { "kernel_splat" }) && r108ButterGround.SequenceEqual(new[] { "butter" }), $"kernelGround=[{string.Join(",", r108KernelGround)}] butterGround=[{string.Join(",", r108ButterGround)}]");
            Check("R108 explicit impact cue matrix: KERNEL suppresses helmet+splat (none/cone/pail→kernel_splat only); BUTTER=butter(+pail shield_hit/cone plastichit, never splat); generic cone stays plastichit+hit", ArmorFoley.ProjectileImpactCuesFor("KERNEL", ArmorFoley.HelmetNone).SequenceEqual(new[] { "kernel_splat" }) && ArmorFoley.ProjectileImpactCuesFor("KERNEL", ArmorFoley.HelmetTrafficCone).SequenceEqual(new[] { "kernel_splat" }) && ArmorFoley.ProjectileImpactCuesFor("KERNEL", ArmorFoley.HelmetPail).SequenceEqual(new[] { "kernel_splat" }) && ArmorFoley.ProjectileImpactCuesFor("BUTTER", ArmorFoley.HelmetNone).SequenceEqual(new[] { "butter" }) && ArmorFoley.ProjectileImpactCuesFor("BUTTER", ArmorFoley.HelmetTrafficCone).SequenceEqual(new[] { "butter", "plastichit" }) && ArmorFoley.ProjectileImpactCuesFor("BUTTER", ArmorFoley.HelmetPail).SequenceEqual(new[] { "butter", "shield_hit" }) && ArmorFoley.ProjectileImpactCues(1).SequenceEqual(new[] { "plastichit", "hit" }), $"Knone=[{string.Join(",", ArmorFoley.ProjectileImpactCuesFor("KERNEL", 0))}] Bnone=[{string.Join(",", ArmorFoley.ProjectileImpactCuesFor("BUTTER", 0))}] Bcone=[{string.Join(",", ArmorFoley.ProjectileImpactCuesFor("BUTTER", 1))}] Bpail=[{string.Join(",", ArmorFoley.ProjectileImpactCuesFor("BUTTER", 2))}]");
            Check("BUTTER ApplyButter sets ButteredCounter400 exactly on hit zombie; screenshot at first butter", butterApplied == 400 && target.ButteredCounter > 0, $"applied={butterApplied} now={target.ButteredCounter} hp={target.Health}");
            var targetNodeDict = (IDictionary)Priv(bridge, "_actors")!;
            var targetNode = targetNodeDict[(long)targetSnap.Handle] as Actor;
            targetNode?.SyncVisualFrame();
            var butterOverlay = targetNode?.GetNodeOrNull<Sprite2D>("Sprite/DrawButter");
            // R108 independent world oracle: source DrawButter top-left = world trackCenter("anim_head1")-(29,36).
            // Actual world = actor mPos (State) + Sprite.Position + overlay Spritelocal Position (no shared product formula).
            var butterTrackWorld = Vector2.Zero;
            var butterTrackWorldOk = targetNode?.TryGetBodyTrackCenterStageWorld("anim_head1", out butterTrackWorld) == true;
            var butterExpectedWorld = butterTrackWorld - new Vector2(29f, 36f);
            var butterActualWorld = new Vector2(target.X + (targetNode?.Sprite?.Position.X ?? 0f) + (butterOverlay?.Position.X ?? 0f), target.Y + (targetNode?.Sprite?.Position.Y ?? 0f) + (butterOverlay?.Position.Y ?? 0f));
            var butterPosOk = butterOverlay is not null && butterTrackWorldOk && butterActualWorld.DistanceTo(butterExpectedWorld) < 0.01f;
            Check("R106/R108 Zombie::DrawButter visible persistent top-left overlay while ButteredCounter>0: original Cornpult_butter_splat.png 52x49, independent world oracle State+Sprite.Position+overlay.Position == anim_head1 world trackCenter-(29,36); Centered=false, relative Z=0", butterOverlay is not null && butterOverlay.Visible && butterOverlay.Texture?.GetWidth() == 52 && butterOverlay.Texture?.GetHeight() == 49 && target.ButteredCounter > 0 && !butterOverlay.Centered && butterOverlay.ZIndex == 0 && butterPosOk, $"node={(targetNode != null)} overlay={(butterOverlay != null)} visible={butterOverlay?.Visible} size={butterOverlay?.Texture?.GetWidth()}x{butterOverlay?.Texture?.GetHeight()} centered={butterOverlay?.Centered} z={butterOverlay?.ZIndex} spritePos={targetNode?.Sprite?.Position} overlayLocal={butterOverlay?.Position} actualWorld={butterActualWorld} trackWorld={butterTrackWorld} expectedWorld={butterExpectedWorld} counter={target.ButteredCounter}");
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
            targetNode?.SyncVisualFrame();
            Check("ApplyButter full400t immobilization: fresh ApplyButter sets400, countdown decrements one per Step, X unchanged through all399 buttered ticks, reaches0 then Walker moves again; DrawButter hides at0", reApplied && frozenStartCounter == 400 && immobileTicks == 400 && !movedWhileButtered && resumedX < afterFrozenX && butterOverlay is not null && !butterOverlay.Visible, $"reApplied={reApplied} startCounter={frozenStartCounter} butteredSteps={immobileTicks} movedWhileButtered={movedWhileButtered} startX={frozenStartX} endX={afterFrozenX} resumedX={resumedX} overlayVisibleAt0={butterOverlay?.Visible}");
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
            var ladderLayersL = (IList)Priv(sceneL, "_ladderLayers")!;
            var ladderLayerZ = ladderLayersL.Count > 0 ? ((LevelDrawLayer)ladderLayersL[0]).ZIndex : -999;
            Check("R106 ladder GridItem layer below same-row zombies: layer ZIndex=ZombieBodySlot(10)-1=9, strictly < RowBandZ.ZombieBody(0)=10", ladderLayerZ == RowBandZ.ZombieBodySlot - 1 && ladderLayerZ < RowBandZ.ZombieBody(0), $"layerZ={ladderLayerZ} zombieBodyZ={RowBandZ.ZombieBody(0)}");
            var snapL = cL.SnapshotActors(); ActorSnapshot SnapPlant(string id, int row) => snapL.First(s => s.IsPlant && s.IsAlive && s.ActorId == id && s.Row == row);
            var wallSnap = SnapPlant("P_04", 0); var tallSnap = SnapPlant("P_24", 1); var pumpkinSnap = SnapPlant("P_31", 2); var peaSnap = SnapPlant("P_02", 3);
            Check("Z_22 real spawn carrying at row0", rtL.SpawnZombieAtForTest("Z_22", 330f, 0)); await Frames(1);
            var z22Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 0); var z22 = State(brL, z22Snap.Handle)!; var z22Node = (Actor?)null;
            var z22SpawnSpeed = z22.Speed;
            var placeCueBase = rtL.Audio.CueLog.Count;
            var wallStartHealth = State(brL, wallSnap.Handle)!.Health; var carrying0 = z22.LadderCarrying; var sawPlacing = false; var placingTicks = 0; var placedAt = -1; var sawClimb = false; var maxAltitude = 0f; var sawFallingAfterLadder = false; var climbStartX = 0f; var climbEndX = 0f; var sawLadderDraw = false;
            var z22PlacingNode = ((IDictionary)Priv(brL, "_actors")!)[(long)z22Snap.Handle] as Actor;
            var placeT0Cursor = -1f; var placeT0Blend = -1; var placeT0Remaining = -1; var placeT0XDelta = 999f; var placeT0Clip = string.Empty; var placeT1Cursor = -1f; var placeT1Blend = -1; var placeLastCursor = -1f; var placeLastBlend = -1; var placeLastRemaining = -1;
            for (var t = 0; t < 900 && placedAt < 0; t++) {
                var placeXBeforeStep = z22.X; var placeWasPlacing = z22.LadderPlacing; Call(rtL, "Step");
                if (z22.LadderPlacing) {
                    if (!sawPlacing) { sawPlacing = true; placingTicks++; z22PlacingNode?.SyncVisualFrame(); var pb = z22PlacingNode?.Sprite?.Body; placeT0Cursor = pb?.Cursor ?? -1f; placeT0Blend = pb?.MaxBlendCounter ?? -1; placeT0Clip = pb?.CurrentAnimation?.Name ?? string.Empty; placeT0Remaining = z22.LadderPlacementTicks; placeT0XDelta = z22.X - placeXBeforeStep; }
                    else { placingTicks++; if (placingTicks == 2) { z22PlacingNode?.SyncVisualFrame(); var pb1 = z22PlacingNode?.Sprite?.Body; placeT1Cursor = pb1?.Cursor ?? -1f; placeT1Blend = pb1?.MaxBlendCounter ?? -1; } if (placingTicks == 51) { z22PlacingNode?.SyncVisualFrame(); var pbl = z22PlacingNode?.Sprite?.Body; placeLastCursor = pbl?.Cursor ?? -1f; placeLastBlend = pbl?.MaxBlendCounter ?? -1; placeLastRemaining = z22.LadderPlacementTicks; } }
                }
                if (rtL.HasLadderAt(2, 0)) { placedAt = t; break; }
            }
            var ladderAfterPlace = rtL.GetLadderAt(2, 0); var wallAfterPlace = State(brL, wallSnap.Handle)!;
            var z22PostDetachSpeed = z22.Speed;
            Check("R107 Ladder carrying PickRandomSpeed .79..81 on-board spawn; after placing DetachShield StartWalkAnim(0) ordinary .23..37", z22SpawnSpeed >= 0.79f && z22SpawnSpeed <= 0.81f && z22PostDetachSpeed >= 0.23f && z22PostDetachSpeed <= 0.37f, $"spawnSpeed={z22SpawnSpeed} afterDetachSpeed={z22PostDetachSpeed} placedAt={placedAt}");
            var placeCues = rtL.Audio.CueLog.Skip(placeCueBase).ToList();
            Check("R106 SOUND_LADDER_ZOMBIE PlaySample on ladder placement completion: exactly one direct sample cue ladder_zombie.ogg on the AddALadder tick", placeCues.Count(c => c == "ladder_zombie") == 1, $"newCues=[{string.Join(",", placeCues)}]");
            Check("Z_22 walks carrying ladderwalk without eating WALL_NUT, enters PLACING (anim_placeladder float32 51 UpdateReanim), then AddALadder on next tick at cell(2,0); shield detached (health400/type0), LadderUseCol=2 and climbs", carrying0 && sawPlacing && placingTicks == 51 && placedAt == 275 && ladderAfterPlace is not null && z22.ShieldHealth == 0 && z22.ShieldType == 0 && z22.LadderUseCol == 2 && z22.LadderClimbActive && wallAfterPlace.Health == wallStartHealth, $"carrying0={carrying0} sawPlacing={sawPlacing} placingTicks={placingTicks} placedAt={placedAt} ladder={(ladderAfterPlace != null)} shieldHealth={z22.ShieldHealth} shieldType={z22.ShieldType} useCol={z22.LadderUseCol} climb={z22.LadderClimbActive} wallHP={wallAfterPlace.Health}/{wallStartHealth}");
            Check("R114/R116 warm Z22 PLACING float32 clock: T0 anim_placeladder cursor≈.22 blend10→9 remaining50 dX0; T1 .44/blend8; loop reached update#51 (T50 placing state rem0 cursor11.0 blend0); AddALadder next tick → 51 placing states / transition+51 steps", placeT0Clip == "anim_placeladder" && MathF.Abs(placeT0Cursor - 0.22f) < 0.01f && placeT0Blend == 9 && placeT0Remaining == 50 && placeT0XDelta == 0f && MathF.Abs(placeT1Cursor - 0.44f) < 0.01f && placeT1Blend == 8 && MathF.Abs(placeLastCursor - 11.0f) < 0.01f && placeLastBlend == 0 && placeLastRemaining == 0 && placingTicks == 51 && placedAt >= 0, $"T0 clip={placeT0Clip} cursor={placeT0Cursor} blend={placeT0Blend} remaining={placeT0Remaining} dX={placeT0XDelta}; T1 cursor={placeT1Cursor} blend={placeT1Blend}; last cursor={placeLastCursor} blend={placeLastBlend} remaining={placeLastRemaining}; placingTicks={placingTicks} placedAt={placedAt}");
            await Frames(1); await Shot("04_53_ladder_on_wallnut");
            for (var t = 0; t < 400; t++) { Call(rtL, "Step"); if (z22.LadderClimbActive) { sawClimb = true; maxAltitude = MathF.Max(maxAltitude, z22.Altitude); climbStartX = z22.X; } else if (sawClimb && z22.Falling) { sawFallingAfterLadder = true; climbEndX = z22.X; } if (sawFallingAfterLadder && !z22.Falling) break; }
            Check("Z_22 climbs its placed ladder: HEIGHT_UP_LADDER altitude +0.8/tick to >=90, slow-speed X-0.5/tick, then Falling to ground; ladder remains; WALL_NUT never eaten", sawClimb && maxAltitude >= 89.5f && maxAltitude <= 90.6f && sawFallingAfterLadder && MathF.Abs(z22.Altitude) < 0.001f && climbEndX < climbStartX && rtL.HasLadderAt(2, 0) && State(brL, wallSnap.Handle)!.Health == wallStartHealth, $"sawClimb={sawClimb} maxAlt={maxAltitude} falling={sawFallingAfterLadder} finalAlt={z22.Altitude} startX={climbStartX} endX={climbEndX} wallHP={State(brL, wallSnap.Handle)!.Health}");

            // All ordinary zombies climb ladders when EatPlant reaches the ladder cell.
            Check("real Z_01 spawn row0 behind WALL_NUT for ladder climb", rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var z01Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 0); var z01 = State(brL, z01Snap.Handle)!; var z01Climb = false; var z01MaxAlt = 0f; var z01WallHp = State(brL, wallSnap.Handle)!.Health;
            foreach (var zv in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) { var zs = State(brL, zv.Handle); if (zs != null) zs.GroanCounter = 1_000_000; }
            var z01SpeedBefore = z01.Speed; var z01AnimBefore = z01.WalkAnimation; var z01DrawsAtClimb = -1; var z01SawAttacking = false; var z01AteFlag = false;
            var z01Node = ((IDictionary)Priv(brL, "_actors")!)[(long)z01Snap.Handle] as Actor;
            var z01AgeAtClimb = -1; var z01ClimbTicks = 0; var z01ClimbLocal0 = 0f; var z01ClimbCursor0 = -1f; var z01ClimbStartX = 0f; var z01ClimbStartAlt = 0f;
            var z01ClimbMidLocal = 0f; var z01ClimbMidCursor = -1f; var z01ClimbMidAlt = -1f; var z01ClimbMidX = 0f; var z01ClimbMidRate = 0f; var z01ClimbMidExpectedX = 0f; var z01ClimbMidGaitTotal = 0f;
            var z01ExpectedClimbX = 0f; var z01ExpectedGaitTotal = 0f; var z01ClimbSlowStep = (z01.Definition.Ladder ?? new LadderDefinition()).ClimbSlowStepX; var z01ClimbSlowThreshold = (z01.Definition.Ladder ?? new LadderDefinition()).ClimbSlowSpeedThreshold;
            for (var t = 0; t < 1000; t++) {
                if (z01Climb && z01.LadderClimbActive) { var preGait = GroundGaitDelta(z01); var preSlow = z01.Speed < z01ClimbSlowThreshold ? z01ClimbSlowStep : 0f; z01ExpectedClimbX += preGait - preSlow; z01ExpectedGaitTotal += preGait; }
                var r110RngBefore = brL.Rng.Clone(); Call(rtL, "Step");
                if (z01.Phase == ActorPhase.Attacking) z01SawAttacking = true;
                if (z01.EatingActive) z01AteFlag = true;
                if (!z01Climb && z01.LadderClimbActive) {
                    var dd = 0; var zz = r110RngBefore; while (dd < 8 && zz.StateHash() != brL.Rng.StateHash()) { zz.NextUInt32(); dd++; } z01DrawsAtClimb = dd;
                    z01Climb = true; z01AgeAtClimb = z01.AgeTicks; z01ClimbLocal0 = z01.WalkLocalFrame; z01ClimbStartX = z01.X; z01ClimbStartAlt = z01.Altitude; z01MaxAlt = MathF.Max(z01MaxAlt, z01.Altitude); z01ExpectedClimbX = z01.X; z01ExpectedGaitTotal = 0f;
                    z01Node?.SyncVisualFrame(); z01ClimbCursor0 = z01Node?.Sprite?.Body?.Cursor ?? -1f;
                } else if (z01Climb && z01.LadderClimbActive) {
                    z01ClimbTicks++; z01MaxAlt = MathF.Max(z01MaxAlt, z01.Altitude);
                    if (z01ClimbTicks == 4) { z01Node?.SyncVisualFrame(); z01ClimbMidLocal = z01.WalkLocalFrame; z01ClimbMidCursor = z01Node?.Sprite?.Body?.Cursor ?? -1f; z01ClimbMidAlt = z01.Altitude; z01ClimbMidX = z01.X; z01ClimbMidRate = z01.WalkRateFps; z01ClimbMidExpectedX = z01ExpectedClimbX; z01ClimbMidGaitTotal = z01ExpectedGaitTotal; }
                }
                if (z01Climb && !z01.LadderClimbActive && z01.Falling) break;
            }
            Check("R111/R112/R116 ordinary Z_01 walks into pre-placed ladder ONLY on global eat beat: ageAtClimb%4==0, no Attacking/mIsEating, no walker reroll (speed/anim unchanged; R116 completion +1t makes this Step coincide with an unrelated Z22 meal Rand draw, so raw global draws 0 or1; isolated Core pins zero walker draws); mid-climb +4t WalkLocalFrame/Body.Cursor advance, altitude +3.2 & X = slow -0.5 + per-tick _ground gait delta (source oracle, not Ladder-only -2.0)", z01Climb && z01MaxAlt >= 80f && z01.LadderUseCol == 2 && rtL.HasLadderAt(2, 0) && State(brL, wallSnap.Handle)!.Health == wallStartHealth && (z01DrawsAtClimb == 0 || z01DrawsAtClimb == 1) && !z01SawAttacking && !z01AteFlag && z01.Speed == z01SpeedBefore && z01.WalkAnimation == z01AnimBefore && z01AgeAtClimb > 0 && z01AgeAtClimb % 4 == 0 && z01ClimbMidLocal != z01ClimbLocal0 && MathF.Abs(z01ClimbMidCursor - z01ClimbCursor0) > 0.01f && MathF.Abs(z01ClimbMidAlt - (z01ClimbStartAlt + 3.2f)) < 0.05f && MathF.Abs(z01ClimbMidX - z01ClimbMidExpectedX) < 0.05f && z01ClimbMidGaitTotal < -0.1f && z01ClimbMidRate > 0f, $"climb={z01Climb} maxAlt={z01MaxAlt} useCol={z01.LadderUseCol} falling={z01.Falling} wallHP={State(brL, wallSnap.Handle)!.Health}/{z01WallHp} climbStepDraws={z01DrawsAtClimb} sawAttacking={z01SawAttacking} ateFlag={z01AteFlag} speed={z01SpeedBefore}->{z01.Speed} anim={z01AnimBefore}->{z01.WalkAnimation} ageAtClimb={z01AgeAtClimb} mod4={(z01AgeAtClimb % 4)} midLocal={z01ClimbLocal0}->{z01ClimbMidLocal} midCursor={z01ClimbCursor0}->{z01ClimbMidCursor} midAlt={z01ClimbStartAlt}->{z01ClimbMidAlt} midX={z01ClimbStartX}->{z01ClimbMidX} expectedMidX={z01ClimbMidExpectedX} expectedMidGaitTotal={z01ClimbMidGaitTotal} finalExpectedX={z01ExpectedClimbX} finalGaitTotal={z01ExpectedGaitTotal} midRate={z01ClimbMidRate}");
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
            var z22bSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 3); var z22b = State(brL, z22bSnap.Handle)!; var peaStartHp = State(brL, peaSnap.Handle)!.Health; var nonTargetSawAttacking = false; var nonTargetEatAnim = string.Empty; Actor? z22bNode = null;
            var actorDictL = (IDictionary)Priv(brL, "_actors")!;
            for (var t = 0; t < 700; t++) { Call(rtL, "Step"); if (z22b.Phase == ActorPhase.Attacking) { nonTargetSawAttacking = true; if (nonTargetEatAnim.Length == 0) { z22bNode = actorDictL[(long)z22bSnap.Handle] as Actor; z22bNode?.SyncVisualFrame(); nonTargetEatAnim = z22bNode?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty; } } if (nonTargetSawAttacking && State(brL, peaSnap.Handle)!.Health < peaStartHp) break; }
            Check("R106 Ladder carrier only targets WALLNUT/TALLNUT/PUMPKIN: Z_22 vs SUNFLOWER never places ladder (no ladder at2,3), eats normally with dedicated anim_laddereat clip (Attacking + SUNFLOWER HP drops)", !rtL.HasLadderAt(2, 3) && z22b.LadderCarrying && nonTargetSawAttacking && nonTargetEatAnim == "anim_laddereat" && State(brL, peaSnap.Handle)!.Health < peaStartHp, $"hasLadder={rtL.HasLadderAt(2, 3)} carrying={z22b.LadderCarrying} attacking={nonTargetSawAttacking} eatAnim={nonTargetEatAnim} peaHP={State(brL, peaSnap.Handle)!.Health}/{peaStartHp}");
            var eatBeforeBreak = z22b.EatAnimTime; var eatLastBeforeBreak = z22b.EatAnimLastTime; var speedBeforeShieldBreak = z22b.Speed;
            cL.ApplyDamageToActor(z22bSnap.Handle, 500, DamageKind.Normal); z22bNode?.SyncVisualFrame();
            Check("R107 shield break while eating non-ladder target: source DetachShield resets EatAnimTime=0/EatAnimLastTime=-1, keeps Attacking and starts anim_eat at frame0; no StartWalkAnim/PickRandomSpeed RNG (speed unchanged)", eatBeforeBreak > 0f && eatLastBeforeBreak != -1f && z22b.Phase == ActorPhase.Attacking && z22b.ShieldHealth == 0 && z22b.ShieldType == 0 && !z22b.LadderCarrying && z22b.EatAnimTime == 0f && z22b.EatAnimLastTime == -1f && z22b.Speed == speedBeforeShieldBreak && z22bNode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_eat", $"eatBefore={eatBeforeBreak} eatLastBefore={eatLastBeforeBreak} phase={z22b.Phase} shield={z22b.ShieldHealth}/{z22b.ShieldType} carrying={z22b.LadderCarrying} eatTimeAfter={z22b.EatAnimTime} eatLastAfter={z22b.EatAnimLastTime} speed={speedBeforeShieldBreak}->{z22b.Speed} clip={z22bNode?.Sprite?.Body?.CurrentAnimation?.Name}");
            cL.ApplyDamageToActor(z22bSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 6; t++) Call(rtL, "Step");

            // Plant death clears the GridItem ladder in its cell.
            cL.ApplyDamageToActor(wallSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 4; t++) Call(rtL, "Step");
            Check("plant death clears placed ladder GridItem in same cell (WALL_NUT killed -> GetLadderAt2,0 null, no live ladder); other rows unaffected", !rtL.HasLadderAt(2, 0) && rtL.GetLadderAt(2, 0) is null && rtL.Ladders.All(l => !l.IsAlive || l.Row != 0), $"hasLadder={rtL.HasLadderAt(2, 0)} count={rtL.Ladders.Count}");

            // Clear any earlier test zombies before long ladder runs (otherwise a survivor reaches the house and ends the Battle phase).
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 6; t++) Call(rtL, "Step");
            // ---------- R106 Z22 shield damage stages 1/2, depleted PARTICLE_ZOMBIE_LADDER and carrying cancellation ----------
            Check("R106 real Z22 spawn row4 for shield-break test", rtL.SpawnZombieAtForTest("Z_22", 330f, 4)); await Frames(1);
            var shieldSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 4); var shieldZ = State(brL, shieldSnap.Handle)!;
            var shieldNode = actorDictL[(long)shieldSnap.Handle] as Actor;
            var priorArmorParticles = sceneL.FindChildren("*", "Node2D", true, false).OfType<LimbParticleNode>().ToHashSet();
            string ShieldOverride() => shieldNode?.Sprite?.Body?.TrackImageOverrides.TryGetValue("Zombie_ladder_1", out var symbol) == true ? symbol : string.Empty;
            var shieldInitialOk = shieldZ.LadderCarrying && shieldZ.ShieldHealth == 500 && ShieldOverride().Length == 0;
            cL.ApplyDamageToActor(shieldSnap.Handle, 200, DamageKind.Normal); shieldNode?.SyncVisualFrame();
            var stage1 = ShieldOverride(); var after200 = shieldZ.ShieldHealth;
            cL.ApplyDamageToActor(shieldSnap.Handle, 200, DamageKind.Normal); shieldNode?.SyncVisualFrame();
            var stage2 = ShieldOverride(); var after400 = shieldZ.ShieldHealth;
            var carryingBeforeBreak = shieldZ.LadderCarrying;
            cL.ApplyDamageToActor(shieldSnap.Handle, 100, DamageKind.Normal); shieldNode?.SyncVisualFrame(); await Frames(1);
            var shieldParticleNode = sceneL.FindChildren("*", "Node2D", true, false).OfType<LimbParticleNode>().FirstOrDefault(n => !priorArmorParticles.Contains(n));
            var shieldDropParticleSeen = shieldParticleNode is not null;
            var shieldDropExpectedPos = new Vector2(shieldZ.X + 31f, shieldZ.Y + 80f);
            var shieldDropPosOk = shieldParticleNode is Node2D shieldParticle2D && shieldParticle2D.Position.DistanceTo(shieldDropExpectedPos) < 0.01f;
            Check("R106/R107 Z22 LADDER shield damage stages: 500→300 DAMAGE1 override, 300→100 DAMAGE2; 100→0 depleted PARTICLE_ZOMBIE_LADDER limb node at fixed actor mPos+(31,80) (not track center)", shieldInitialOk && after200 == 300 && stage1 == "IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE1" && after400 == 100 && stage2 == "IMAGE_REANIM_ZOMBIE_LADDER_1_DAMAGE2" && shieldDropParticleSeen && shieldDropPosOk, $"initial={shieldInitialOk} shield={after200}:{stage1} → {after400}:{stage2} particle={shieldDropParticleSeen} pos={((shieldParticleNode as Node2D)?.Position)} expected={shieldDropExpectedPos} posOk={shieldDropPosOk} afterBreak={shieldZ.ShieldHealth} sprite={(shieldNode?.Sprite != null)} body={(shieldNode?.Sprite?.Body != null)} armor={(shieldNode?.State.Definition.ArmorAppearance?.Shield != null)} appliedStage={Priv(shieldNode, "_shieldStage")} overrides={shieldNode?.Sprite?.Body?.TrackImageOverrides.Count}");
            Check("R106 shield depletion while carrying cancels LADDER phase: LadderCarrying=false, not LadderPlacing/Climb, WalkOverride=null, WalkAnimation=anim_walk, ShieldType0; anim_ladderwalk no longer displayed", carryingBeforeBreak && shieldZ.ShieldHealth == 0 && shieldZ.ShieldType == 0 && !shieldZ.LadderCarrying && !shieldZ.LadderPlacing && !shieldZ.LadderClimbActive && shieldZ.WalkOverride is null && shieldZ.WalkAnimation == "anim_walk", $"carryingBefore={carryingBeforeBreak} shield={shieldZ.ShieldHealth}/{shieldZ.ShieldType} carrying={shieldZ.LadderCarrying} placing={shieldZ.LadderPlacing} climb={shieldZ.LadderClimbActive} override={shieldZ.WalkOverride?.Animation ?? "null"} walkAnim={shieldZ.WalkAnimation}");
            for (var t = 0; t < 120; t++) Call(rtL, "Step");
            Check("R106 shield-broken Z22 never places an air ladder: after120 further Steps LadderCarrying=false and no ladder at its row4 cell", !shieldZ.LadderCarrying && !rtL.HasLadderAt(2, 4) && rtL.Ladders.All(l => l.Row != 4), $"carrying={shieldZ.LadderCarrying} hasLadder44={rtL.HasLadderAt(2, 4)}");
            cL.ApplyDamageToActor(shieldSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R106 any non-flying plant Die clears ladder in that cell even if another ladderTarget stays alive ----------
            var innerWallPlanted = PlantL("WALL_NUT", 2, 2); await Frames(1);
            var snapMulti = cL.SnapshotActors(); var innerWallSnap = snapMulti.FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04" && s.Row == 2);
            Check("R106 multi-plant cell setup: WALL_NUT planted inside still-alive PUMPKIN at(2,2) on preset POT", innerWallPlanted && innerWallSnap.ActorId == "P_04" && snapMulti.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_31" && s.Row == 2), $"planted={innerWallPlanted} innerWall={innerWallSnap.ActorId} pumpkinAlive={snapMulti.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_31" && s.Row == 2)}");
            Check("R106 real Z22 spawn row2 for multi-plant ladder death", rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            for (var t = 0; t < 1200 && !rtL.HasLadderAt(2, 2); t++) Call(rtL, "Step");
            var ladder22Placed = rtL.HasLadderAt(2, 2);
            cL.ApplyDamageToActor(innerWallSnap.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            var pumpkinStillAliveAfterInnerDeath = cL.SnapshotActors().Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_31" && s.Row == 2);
            Check("R106 Plant::Die ANY non-flying plant clears cell ladder: kill interior WALL_NUT while PUMPKIN/POT remain alive -> ladder at(2,2) removed immediately", ladder22Placed && pumpkinStillAliveAfterInnerDeath && !rtL.HasLadderAt(2, 2) && rtL.GetLadderAt(2, 2) is null, $"placedBefore={ladder22Placed} pumpkinAliveAfter={pumpkinStillAliveAfterInnerDeath} ladderAfter={rtL.HasLadderAt(2, 2)}");

            // ---------- R107 placement target disappears: back to CARRYING with StartWalkAnim(0) reroll (.79..81, ladderwalk, no Rand2) ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 6; t++) Call(rtL, "Step");
            Check("R107 fallback setup: spawn fresh Z22 row1 beside live TALL_NUT", rtL.SpawnZombieAtForTest("Z_22", 330f, 1)); await Frames(1);
            var fallbackSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.ActorId == "Z_22" && s.Row == 1); var fallbackZ = State(brL, fallbackSnap.Handle)!;
            for (var t = 0; t < 600 && !fallbackZ.LadderPlacing; t++) Call(rtL, "Step");
            var fallbackEnteredPlacing = fallbackZ.LadderPlacing; var fallbackSpeedBefore = fallbackZ.Speed;
            cL.ApplyDamageToActor(tallSnap.Handle, 1_000_000, DamageKind.Normal);
            var fbT = 0; while (fallbackZ.LadderPlacing && fbT++ < 80) Call(rtL, "Step");
            var fallbackSpeedAfter = fallbackZ.Speed; var fallbackNode = actorDictL[(long)fallbackSnap.Handle] as Actor; fallbackNode?.SyncVisualFrame();
            Check("R107 target disappears during placement: after countdown fallback LadderCarrying stays true/LadderPlacing false/ComponentOwnsWalk false; StartWalkAnim(0) rerolls PickRandomSpeed in .79..81 (new draw) and plays anim_ladderwalk, no ladder was placed", fallbackEnteredPlacing && fbT < 80 && !fallbackZ.LadderPlacing && fallbackZ.LadderCarrying && !fallbackZ.ComponentOwnsWalk && fallbackSpeedAfter >= 0.79f && fallbackSpeedAfter <= 0.81f && fallbackSpeedAfter != fallbackSpeedBefore && fallbackZ.WalkOverride?.Animation == "anim_ladderwalk" && fallbackZ.WalkAnimation == "anim_ladderwalk" && fallbackNode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_ladderwalk" && !rtL.HasLadderAt(2, 1), $"enteredPlacing={fallbackEnteredPlacing} countdownTicks={fbT} placing={fallbackZ.LadderPlacing} carrying={fallbackZ.LadderCarrying} owns={fallbackZ.ComponentOwnsWalk} speed={fallbackSpeedBefore}->{fallbackSpeedAfter} override={fallbackZ.WalkOverride?.Animation} walkAnim={fallbackZ.WalkAnimation} clip={fallbackNode?.Sprite?.Body?.CurrentAnimation?.Name} hasLadder={rtL.HasLadderAt(2, 1)}");
            cL.ApplyDamageToActor(fallbackSnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R109 carrying StopEating→StartWalkAnim(20): actual presentation StartBlend=20 (not hard cut) ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            var r109SunPlanted = PlantL("SUNFLOWER", 2, 1); await Frames(1);
            var r109SunSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_02" && s.Row == 1);
            Check("R109 blend20 setup: plant fresh SUNFLOWER row1 (non-ladder target)", r109SunPlanted && r109SunSnap.ActorId == "P_02" && rtL.SpawnZombieAtForTest("Z_22", 330f, 1)); await Frames(1);
            var r109CarrySnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 1); var r109Carry = State(brL, r109CarrySnap.Handle)!; var r109CarryNode = actorDictL[(long)r109CarrySnap.Handle] as Actor;
            for (var t = 0; t < 1600 && !r109Carry.EatingActive; t++) Call(rtL, "Step");
            r109CarryNode?.SyncVisualFrame(); var r109EatingClip = r109CarryNode?.Sprite?.Body?.CurrentAnimation?.Name;
            // SUNFLOWER sits on a preset POT: both are non-ladder food; kill the whole cell's
            // live plants so TryGetPlantTarget becomes empty and StopEating truly runs.
            foreach (var r109Food in cL.SnapshotActors().Where(s => s.IsPlant && s.IsAlive && s.Row == 1).ToList()) cL.ApplyDamageToActor(r109Food.Handle, 1_000_000, DamageKind.Normal);
            var r109GoneT = 0; while (r109Carry.Phase != ActorPhase.Walking && r109GoneT++ < 12) Call(rtL, "Step");
            r109CarryNode?.SyncVisualFrame(); var r109CarryBody = r109CarryNode?.Sprite?.Body;
            var r109CarryWalk = r109Carry.ActiveWalk!; var r109CarryPerTick = r109Carry.WalkRateFps / 100f * ((r109CarryWalk.FrameCount - 1f) / r109CarryWalk.FrameCount);
            Check("R109/R113 carrying Z22 eats SUNFLOWER (anim_laddereat), target dies -> StopEating StartWalkAnim(20): hardCut=false, same-tick UpdateReanim local==perTick (not0) & real Body blendCounter20→19, clip=anim_ladderwalk", r109EatingClip == "anim_laddereat" && r109GoneT < 12 && r109Carry.Phase == ActorPhase.Walking && r109Carry.LadderCarrying && !r109Carry.WalkHardCutPending && r109Carry.WalkAnimation == "anim_ladderwalk" && r109CarryBody?.CurrentAnimation?.Name == "anim_ladderwalk" && r109CarryBody?.HasActiveBlend == true && r109CarryBody?.MaxBlendCounter == 19 && r109Carry.WalkLocalFrame > 0.1f && MathF.Abs(r109Carry.WalkLocalFrame - r109CarryPerTick) < 0.01f, $"eatingClip={r109EatingClip} goneTicks={r109GoneT} phase={r109Carry.Phase} carrying={r109Carry.LadderCarrying} hardCut={r109Carry.WalkHardCutPending} walkAnim={r109Carry.WalkAnimation} actualClip={r109CarryBody?.CurrentAnimation?.Name} activeBlend={r109CarryBody?.HasActiveBlend} blendCounter={r109CarryBody?.MaxBlendCounter} local={r109Carry.WalkLocalFrame} perTick={r109CarryPerTick}");
            cL.ApplyDamageToActor(r109CarrySnap.Handle, 1_000_000, DamageKind.Normal); for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R109 ordinary zombie already eating a WALL_NUT, then a Z22 places a ladder in that cell ----------
            var r109WallPlanted = PlantL("WALL_NUT", 2, 4); await Frames(1);
            var r109WallSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04" && s.Row == 4);
            Check("R109 interrupt setup: plant WALL_NUT row4; spawn ordinary Z_01 to eat it before any ladder exists", r109WallPlanted && r109WallSnap.ActorId == "P_04" && rtL.SpawnZombieAtForTest("Z_01", 330f, 4)); await Frames(1);
            var r109EaterSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 4); var r109Eater = State(brL, r109EaterSnap.Handle)!; var r109EaterNode = actorDictL[(long)r109EaterSnap.Handle] as Actor;
            var r109EntryT = 0; for (; r109EntryT < 1600 && r109Eater.Phase != ActorPhase.Attacking; r109EntryT++) Call(rtL, "Step");
            r109EaterNode?.SyncVisualFrame(); var r109BeforeSpeed = r109Eater.Speed; var r109EatClip = r109EaterNode?.Sprite?.Body?.CurrentAnimation?.Name; var r109NoLadderYet = !rtL.HasLadderAt(2, 4);
            var r109EntryPhase = r109Eater.Phase; var r109EntryActive = r109Eater.EatingActive; var r109EntryEatTime = r109Eater.EatAnimTime;
            var r109PlacerSpawned = rtL.SpawnZombieAtForTest("Z_22", 330f, 4); await Frames(1);
            var r109InterruptT = 0; while (!r109Eater.LadderClimbActive && r109InterruptT++ < 900) Call(rtL, "Step");
            var r109LadderSeen = rtL.HasLadderAt(2, 4); r109EaterNode?.SyncVisualFrame(); var r109EaterBody = r109EaterNode?.Sprite?.Body;
            var r109TriggerWalk = r109Eater.ActiveWalk!; var r109TriggerPerTick = r109Eater.WalkRateFps / 100f * ((r109TriggerWalk.FrameCount - 1f) / r109TriggerWalk.FrameCount);
            Check("R109/R112 normal Z_01 already eating WALL_NUT, ladder appears later: TryStopForLadder StopEating StartWalkAnim(20) rerolls Speed(.23..37 changed)+walk clip(anim_walk/anim_walk2), hardCut=false, same-tick UpdateReanim local=perTick≈.1539 & real Body blend 20→19, LadderClimbActive/useCol2", r109NoLadderYet && r109PlacerSpawned && r109LadderSeen && r109InterruptT < 900 && r109EatClip == "anim_eat" && r109Eater.Phase == ActorPhase.Walking && r109Eater.LadderClimbActive && r109Eater.LadderUseCol == 2 && r109Eater.AgeTicks % 4 == 0 && r109Eater.Speed >= 0.23f && r109Eater.Speed <= 0.37f && r109Eater.Speed != r109BeforeSpeed && (r109Eater.WalkAnimation == "anim_walk" || r109Eater.WalkAnimation == "anim_walk2") && r109EaterNode?.Sprite?.Body?.CurrentAnimation?.Name == r109Eater.WalkAnimation && !r109Eater.WalkHardCutPending && r109EaterBody?.HasActiveBlend == true && r109EaterBody?.MaxBlendCounter == 19 && r109Eater.WalkLocalFrame > 0.1f && MathF.Abs(r109Eater.WalkLocalFrame - r109TriggerPerTick) < 0.01f, $"triggerLocal={r109Eater.WalkLocalFrame} triggerPerTick={r109TriggerPerTick} entryT={r109EntryT} entryPhase={r109EntryPhase} entryEatingActive={r109EntryActive} entryEatTime={r109EntryEatTime} noLadderYet={r109NoLadderYet} placerSpawned={r109PlacerSpawned} ladderSeen={r109LadderSeen} interruptTicks={r109InterruptT} triggerAge={r109Eater.AgeTicks} eatClip={r109EatClip} phase={r109Eater.Phase} climb={r109Eater.LadderClimbActive} useCol={r109Eater.LadderUseCol} speed={r109BeforeSpeed}->{r109Eater.Speed} walkAnim={r109Eater.WalkAnimation} actualClip={r109EaterBody?.CurrentAnimation?.Name} hardCut={r109Eater.WalkHardCutPending} activeBlend={r109EaterBody?.HasActiveBlend} blendCounter={r109EaterBody?.MaxBlendCounter}");

            // ---------- R111/R112 mid-climb: same-tick UpdateReanim already made blend19/local≈.1539; next 4 ticks blend19→15, local→≈.769 and X gets slow-0.5 PLUS _ground gait ----------
            var r111Blend0 = r109EaterBody?.MaxBlendCounter ?? -1; var r111Local0 = r109Eater.WalkLocalFrame; var r111Alt0 = r109Eater.Altitude; var r111X0 = r109Eater.X;
            var r111Walk = r109Eater.ActiveWalk!; var r111PerTick = r109Eater.WalkRateFps / 100f * ((r111Walk.FrameCount - 1f) / r111Walk.FrameCount); var r111ExpectedLocal = r111Local0; var r111ExpectedX = r111X0; var r111GaitTotal = 0f;
            var r111Spec = r109Eater.Definition.Ladder ?? new LadderDefinition();
            for (var k = 0; k < 4; k++) { var g = GroundGaitDelta(r109Eater); var slow = r109Eater.Speed < r111Spec.ClimbSlowSpeedThreshold ? r111Spec.ClimbSlowStepX : 0f; r111ExpectedX += g - slow; r111GaitTotal += g; r111ExpectedLocal += r111PerTick; Call(rtL, "Step"); r109EaterNode?.SyncVisualFrame(); }
            var r111Body = r109EaterNode?.Sprite?.Body; var r111Local4 = r109Eater.WalkLocalFrame; var r111Blend4 = r111Body?.MaxBlendCounter ?? -1; var r111Alt4 = r109Eater.Altitude; var r111X4 = r109Eater.X;
            Check("R111/R112 mid-climb: after trigger+4 real ticks local0→≈.769/Body.Cursor follows (rate>0), blend19→15 still active; altitude +3.2 only; X = slow-.5 + per-tick _ground gait (source oracle, not -2.0 Ladder-only)", r109Eater.LadderClimbActive && r111Local4 != r111Local0 && r109Eater.WalkRateFps > 0f && r111Blend0 == 19 && r111Blend4 == 15 && r111Body?.HasActiveBlend == true && MathF.Abs((r111Body?.Cursor ?? -1f) - r111Local4) < 0.01f && r111Body?.CurrentAnimation?.Name == r109Eater.WalkAnimation && MathF.Abs(r111Alt4 - (r111Alt0 + 3.2f)) < 0.05f && MathF.Abs(r111Local4 - r111ExpectedLocal) < 0.01f && MathF.Abs(r111X4 - r111ExpectedX) < 0.05f && r111GaitTotal < -0.05f, $"climb={r109Eater.LadderClimbActive} local={r111Local0}->{r111Local4} expectedLocal={r111ExpectedLocal} cursor={r111Body?.Cursor} rate={r109Eater.WalkRateFps} blend={r111Blend0}->{r111Blend4} activeBlend={r111Body?.HasActiveBlend} clip={r111Body?.CurrentAnimation?.Name}/{r109Eater.WalkAnimation} alt={r111Alt0}->{r111Alt4} x={r111X0}->{r111X4} expectedX={r111ExpectedX} gaitTotal={r111GaitTotal}");
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R110 HeadDropped still Attacking + ladder appears: stays Attacking, never climbs; each tick only bleed Rand(5) = 1 raw draw ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            var r110WallPlanted = PlantL("WALL_NUT", 2, 0); await Frames(1);
            var r110WallSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04" && s.Row == 0);
            Check("R110 headless setup: plant fresh WALL_NUT row0 + spawn Z_01 (no ladder yet)", r110WallPlanted && r110WallSnap.ActorId == "P_04" && rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var r110Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 0); var r110Z = State(brL, r110Snap.Handle)!; r110Z.GroanCounter = 1_000_000;
            for (var t = 0; t < 1600 && !r110Z.EatingActive; t++) Call(rtL, "Step");
            var r110EatingBefore = r110Z.EatingActive && r110Z.Phase == ActorPhase.Attacking && r110Z.Health == 270;
            cL.ApplyDamageToActor(r110Snap.Handle, 200, DamageKind.Normal);
            var r110HeadAfter = r110Z.HeadDropped && r110Z.Phase == ActorPhase.Attacking && r110Z.EatingActive && r110Z.Health == 70;
            var r110Speed0 = r110Z.Speed; var r110Anim0 = r110Z.WalkAnimation; var r110WallHp0 = State(brL, r110WallSnap.Handle)!.Health; var r110LadderAdded = rtL.AddLadderAt(2, 0);
            var r110Draws = new List<int>(); var r110BadState = false;
            for (var t = 0; t < 4; t++) {
                var rngBefore = brL.Rng.Clone(); Call(rtL, "Step"); var dd = 0; var zz = rngBefore; while (dd < 8 && zz.StateHash() != brL.Rng.StateHash()) { zz.NextUInt32(); dd++; } r110Draws.Add(dd);
                if (!r110Z.IsAlive || !r110Z.HeadDropped || !r110Z.EatingActive || r110Z.Phase != ActorPhase.Attacking || r110Z.LadderClimbActive || r110Z.LadderUseCol != -1) r110BadState = true;
            }
            Check("R110 HeadDropped+Attacking Z_01 with ladder appearing: remains Attacking/EatingActive/HeadDropped, no climb/useCol, speed+anim+wallHP unchanged; 4 real Steps each consume exactly 1 bleed Rand(5) draw (no StopEating 2 extra draws)", r110EatingBefore && r110HeadAfter && r110LadderAdded && !r110BadState && r110Draws.Count == 4 && r110Draws.All(d => d == 1) && r110Z.Speed == r110Speed0 && r110Z.WalkAnimation == r110Anim0 && State(brL, r110WallSnap.Handle)!.Health == r110WallHp0, $"eatingBefore={r110EatingBefore} headAfter={r110HeadAfter} ladderAdded={r110LadderAdded} badState={r110BadState} draws=[{string.Join(",", r110Draws)}] phase={r110Z.Phase} eatingActive={r110Z.EatingActive} headDropped={r110Z.HeadDropped} climb={r110Z.LadderClimbActive} useCol={r110Z.LadderUseCol} speed={r110Speed0}->{r110Z.Speed} anim={r110Anim0}->{r110Z.WalkAnimation} wallHP={State(brL, r110WallSnap.Handle)!.Health}/{r110WallHp0} health={r110Z.Health}");
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R112 pre-beat Attacking && !EatingActive window: ladder arrives -> 0draw, original walk clip/cursor continues, hard-cut (no blend20) ----------
            rtL.RemoveLadderAt(2, 0);
            Check("R112 pre-beat ladder setup: remove row0 ladder, reuse live WALL_NUT, spawn ordinary Z_01", State(brL, r110WallSnap.Handle)!.IsAlive && rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var pbSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 0); var pbZ = State(brL, pbSnap.Handle)!; pbZ.GroanCounter = 1_000_000; var pbNode = actorDictL[(long)pbSnap.Handle] as Actor;
            for (var t = 0; t < 1600 && !(pbZ.Phase == ActorPhase.Attacking && !pbZ.EatingActive); t++) Call(rtL, "Step");
            pbNode?.SyncVisualFrame(); var pbLocal0 = pbZ.WalkLocalFrame; var pbSpeed0 = pbZ.Speed; var pbAnim0 = pbZ.WalkAnimation; var pbCursor0 = pbNode?.Sprite?.Body?.Cursor ?? -1f; var pbClip0 = pbNode?.Sprite?.Body?.CurrentAnimation?.Name;
            var pbLadderAdded = rtL.AddLadderAt(2, 0); var pbDrawsAtClimb = -1; var pbAgeAtClimb = -1; var pbHardCutAtTransition = false;
            for (var t = 0; t < 16 && !pbZ.LadderClimbActive; t++) { var rngBefore = brL.Rng.Clone(); Call(rtL, "Step"); if (pbZ.LadderClimbActive) { var dd = 0; var zz = rngBefore; while (dd < 8 && zz.StateHash() != brL.Rng.StateHash()) { zz.NextUInt32(); dd++; } pbDrawsAtClimb = dd; pbAgeAtClimb = pbZ.AgeTicks; pbHardCutAtTransition = pbZ.WalkHardCutPending; } }
            pbNode?.SyncVisualFrame(); var pbBody = pbNode?.Sprite?.Body;
            Check("R112 pre-beat Attacking&&!EatingActive ladder arrives: 0draw, enter Walking/climb without StartWalkAnim; preserved walk cursor/frame advances (not reset0), speed/anim unchanged, pose->walk hardCut blend0, actual Body clip=anim_walk and no active blend20", pbLadderAdded && pbAgeAtClimb > 0 && pbAgeAtClimb % 4 == 0 && pbDrawsAtClimb == 0 && !pbZ.EatingActive && pbZ.Phase == ActorPhase.Walking && pbZ.LadderClimbActive && pbZ.LadderUseCol == 2 && pbSpeed0 == pbZ.Speed && pbAnim0 == pbZ.WalkAnimation && pbLocal0 > 0.01f && pbCursor0 > 0.01f && pbZ.WalkLocalFrame != pbLocal0 && !pbZ.WalkHardCutPending && pbBody?.CurrentAnimation?.Name == pbAnim0 && pbBody?.HasActiveBlend == false && MathF.Abs((pbBody?.Cursor ?? -1f) - pbZ.WalkLocalFrame) < 0.01f, $"local0={pbLocal0} cursor0={pbCursor0} clip0={pbClip0} anim0={pbAnim0} ageAtClimb={pbAgeAtClimb} mod4={(pbAgeAtClimb % 4)} draws={pbDrawsAtClimb} phase={pbZ.Phase} climb={pbZ.LadderClimbActive} speed={pbSpeed0}->{pbZ.Speed} anim={pbZ.WalkAnimation} localAfter={pbZ.WalkLocalFrame} hardCutAtTransition={pbHardCutAtTransition} hardCutAfterSync={pbZ.WalkHardCutPending} actualClip={pbBody?.CurrentAnimation?.Name} activeBlend={pbBody?.HasActiveBlend} cursor={pbBody?.Cursor}");
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R113 headless Walking Z01: !mHasHead gate stops target acquisition; keeps walking, never Attacking, no bite ----------
            rtL.RemoveLadderAt(2, 0);
            Check("R113 headless walking setup: reuse live WALL_NUT row0, spawn fresh Z_01 while Walking", State(brL, r110WallSnap.Handle)!.IsAlive && rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var hwSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 0); var hwZ = State(brL, hwSnap.Handle)!; hwZ.GroanCounter = 1_000_000;
            var hwT = 0; while (!brL.TryGetPlantTarget(hwZ, out _) && hwT++ < 1600) Call(rtL, "Step");
            var hwInRangeWalking = hwZ.Phase == ActorPhase.Walking && brL.TryGetPlantTarget(hwZ, out _);
            cL.ApplyDamageToActor(hwSnap.Handle, 200, DamageKind.Normal); var hwHp0 = State(brL, r110WallSnap.Handle)!.Health; var hwX0 = hwZ.X;
            var hwBad = !hwZ.HeadDropped || hwZ.Phase != ActorPhase.Walking; var hwSawAttacking = false;
            for (var t = 0; t < 20; t++) { Call(rtL, "Step"); if (hwZ.Phase == ActorPhase.Attacking) hwSawAttacking = true; if (!hwZ.IsAlive || hwZ.Phase != ActorPhase.Walking || hwZ.EatingActive || State(brL, r110WallSnap.Handle)!.Health != hwHp0) hwBad = true; }
            Check("R113 HeadDropped walking Z_01 never acquires plant: after damage270→70 inside CHEW range, 20 real ticks stay Walking/EatingActive=false, no Attacking, no bite (wall HP4000→4000), X continues decreasing (gait not frozen)", hwInRangeWalking && hwZ.HeadDropped && !hwSawAttacking && !hwBad && hwZ.X < hwX0 && State(brL, r110WallSnap.Handle)!.Health == hwHp0, $"inRangeWalking={hwInRangeWalking} walkTicksToRange={hwT} headDropped={hwZ.HeadDropped} phase={hwZ.Phase} eatingActive={hwZ.EatingActive} sawAttacking={hwSawAttacking} bad={hwBad} x={hwX0}->{hwZ.X} wallHP={State(brL, r110WallSnap.Handle)!.Health}/{hwHp0} health={hwZ.Health}");
            // ---------- R113 ordinary Z_01 StopEating (target dies, no ladder): same-tick clock perTick, blend20→19, no X that tick ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            Check("R113 ordinary StopEating setup: fresh Z_01 starts eating live WALL_NUT row0", rtL.SpawnZombieAtForTest("Z_01", 330f, 0)); await Frames(1);
            var oeSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 0); var oeZ = State(brL, oeSnap.Handle)!; oeZ.GroanCounter = 1_000_000; var oeNode = actorDictL[(long)oeSnap.Handle] as Actor;
            for (var t = 0; t < 1600 && !oeZ.EatingActive; t++) Call(rtL, "Step");
            for (var t = 0; t < 5; t++) Call(rtL, "Step");
            var oeWasEating = oeZ.EatingActive;
            // Both WALL_NUT and its preset POT are live food in this real scene; kill all row0 plants so TryGetPlantTarget is truly empty.
            foreach (var oeFood in cL.SnapshotActors().Where(s => s.IsPlant && s.IsAlive && s.Row == 0).ToList()) cL.ApplyDamageToActor(oeFood.Handle, 1_000_000, DamageKind.Normal);
            var oeX0 = oeZ.X; var oeRngBefore = brL.Rng.Clone(); Call(rtL, "Step");
            var oeDraws = 0; var oeClone = oeRngBefore; while (oeDraws < 16 && oeClone.StateHash() != brL.Rng.StateHash()) { oeClone.NextUInt32(); oeDraws++; }
            oeNode?.SyncVisualFrame(); var oeBody = oeNode?.Sprite?.Body; var oeWalk = oeZ.ActiveWalk!; var oePerTick = oeZ.WalkRateFps / 100f * ((oeWalk.FrameCount - 1f) / oeWalk.FrameCount);
            Check("R113 ordinary Z_01 target dies -> StopEating StartWalkAnim(20) same-tick UpdateReanim: local==perTick (not0), real Body blend20→19, X unchanged & WalkDeltaX=0 this tick, draws=2; clip anim_walk/anim_walk2", oeWasEating && oeZ.Phase == ActorPhase.Walking && !oeZ.EatingActive && !oeZ.WalkHardCutPending && MathF.Abs(oeZ.WalkLocalFrame - oePerTick) < 0.01f && oeZ.WalkLocalFrame > 0.1f && oeBody?.HasActiveBlend == true && oeBody?.MaxBlendCounter == 19 && oeZ.X == oeX0 && oeZ.WalkDeltaX == 0f && oeDraws == 2 && oeBody?.CurrentAnimation?.Name == oeZ.WalkAnimation, $"wasEating={oeWasEating} phase={oeZ.Phase} eatingActive={oeZ.EatingActive} hardCut={oeZ.WalkHardCutPending} local={oeZ.WalkLocalFrame} perTick={oePerTick} cursor={oeBody?.Cursor} rate={oeZ.WalkRateFps} blend={oeBody?.MaxBlendCounter} activeBlend={oeBody?.HasActiveBlend} clip={oeBody?.CurrentAnimation?.Name}/{oeZ.WalkAnimation} x={oeX0}->{oeZ.X} dx={oeZ.WalkDeltaX} draws={oeDraws}");

            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R114 pre-beat fake Attacking + HeadDropped: recover source Walking gait, hardcut fake pose blend, bleed only ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            var hdPlantSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_31");
            Check("R114 pre-beat HeadDropped setup: live row2 PUMPKIN (no ladder) + fresh Z_01", hdPlantSnap.ActorId == "P_31" && !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_01", 330f, 2)); await Frames(1);
            var hdSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 2); var hdZ = State(brL, hdSnap.Handle)!; hdZ.GroanCounter = 1_000_000; var hdNode = actorDictL[(long)hdSnap.Handle] as Actor;
            for (var t = 0; t < 1600 && !(hdZ.Phase == ActorPhase.Attacking && !hdZ.EatingActive); t++) Call(rtL, "Step");
            // Ensure the drop occurs inside the review's non-eat-beat window (age%4!=0); if the
            // fake pose entry itself happened on a beat, wait one non-beat tick in Attacking.
            if (hdZ.Phase == ActorPhase.Attacking && !hdZ.EatingActive && hdZ.AgeTicks % 4 == 0) Call(rtL, "Step");
            hdNode?.SyncVisualFrame(); var hdPreAge = hdZ.AgeTicks; var hdLocal0 = hdZ.WalkLocalFrame; var hdX0 = hdZ.X; var hdSpeed0 = hdZ.Speed; var hdAnim0 = hdZ.WalkAnimation; var hdHp0 = State(brL, hdPlantSnap.Handle)!.Health; var hdPreClip = hdNode?.Sprite?.Body?.CurrentAnimation?.Name;
            cL.ApplyDamageToActor(hdSnap.Handle, 200, DamageKind.Normal);
            var hdAfterDamage = hdZ.HeadDropped && hdZ.Phase == ActorPhase.Attacking && !hdZ.EatingActive;
            var hdRngBefore = brL.Rng.Clone(); Call(rtL, "Step"); var hdDraws0 = 0; var hdClone = hdRngBefore; while (hdDraws0 < 8 && hdClone.StateHash() != brL.Rng.StateHash()) { hdClone.NextUInt32(); hdDraws0++; }
            hdNode?.SyncVisualFrame(); var hdBody = hdNode?.Sprite?.Body; var hdLocal1 = hdZ.WalkLocalFrame; var hdX1 = hdZ.X; var hdClip1 = hdBody?.CurrentAnimation?.Name; var hdB1 = hdBody?.HasActiveBlend;
            var hdBad = !hdZ.IsAlive || !hdZ.HeadDropped || hdZ.Phase != ActorPhase.Walking || hdZ.EatingActive || hdZ.LadderClimbActive; var hdDraws = new List<int> { hdDraws0 }; var hdPrevX = hdX1; var hdPrevLocal = hdLocal1;
            for (var t = 0; t < 10; t++) { var rb = brL.Rng.Clone(); Call(rtL, "Step"); var dd = 0; var cc = rb; while (dd < 8 && cc.StateHash() != brL.Rng.StateHash()) { cc.NextUInt32(); dd++; } hdDraws.Add(dd); if (!hdZ.IsAlive || !hdZ.HeadDropped || hdZ.Phase != ActorPhase.Walking || hdZ.EatingActive || !(hdZ.X < hdPrevX) || State(brL, hdPlantSnap.Handle)!.Health != hdHp0) hdBad = true; hdPrevX = hdZ.X; hdPrevLocal = hdZ.WalkLocalFrame; }
            Check("R114 HeadDropped in pre-beat fake Attacking (non-eat-beat) recovers source Walking next tick: gait clock/X continue every tick, actual clip=original anim_walk, fake pose blended cleared (HasActiveBlend=false), wallHP unchanged, only 1 bleed draw each tick", hdAfterDamage && hdZ.HeadDropped && !hdBad && hdPreAge > 0 && hdPreAge % 4 != 0 && hdLocal1 != hdLocal0 && hdX1 < hdX0 && hdClip1 == hdAnim0 && hdB1 == false && hdSpeed0 == hdZ.Speed && hdZ.WalkAnimation == hdAnim0 && State(brL, hdPlantSnap.Handle)!.Health == hdHp0 && hdDraws.All(d => d == 1), $"preAge={hdPreAge} mod4={(hdPreAge % 4)} afterDamagePose={hdAfterDamage} phaseAfter1={hdZ.Phase} headDropped={hdZ.HeadDropped} eatingActive={hdZ.EatingActive} local0={hdLocal0}->{hdLocal1} x0={hdX0}->{hdX1} xFinal={hdZ.X} speed={hdSpeed0}->{hdZ.Speed} anim={hdAnim0} clipPre={hdPreClip} clipAfter={hdClip1} activeBlendAfter={hdB1} draws=[{string.Join(",", hdDraws)}] wallHP={State(brL, hdPlantSnap.Handle)!.Health}/{hdHp0} health={hdZ.Health}");

            // ---------- R115 PLACING mid HeadDropped: placement completion frozen (no AddALadder/climb), anim_placeladder keeps advancing to final hold ----------
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");
            var r115Plant = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_31");
            Check("R115 placing-headless setup: live row2 PUMPKIN, no ladder at2,2, spawn fresh Z_22", r115Plant.ActorId == "P_31" && !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var r115Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var r115Z = State(brL, r115Snap.Handle)!; r115Z.GroanCounter = 1_000_000; var r115Node = actorDictL[(long)r115Snap.Handle] as Actor;
            var r115Guard = 0; while (!r115Z.LadderPlacing && r115Guard++ < 1600) Call(rtL, "Step");
            var r115Entered = r115Z.LadderPlacing && r115Z.LadderPlacementTicks == 50 && r115Z.LadderPlacingAnimTicks == 1;
            for (var t = 0; t < 5; t++) Call(rtL, "Step");
            var r115Rem0 = r115Z.LadderPlacementTicks; var r115Anim0 = r115Z.LadderPlacingAnimTicks; var r115X0 = r115Z.X; var r115Shield0 = r115Z.ShieldHealth;
            r115Node?.SyncVisualFrame(); var r115Body0 = r115Node?.Sprite?.Body; var r115CursorPre = r115Body0?.Cursor ?? -1f; var r115BlendPre = r115Body0?.MaxBlendCounter ?? -1; var r115ClipPre = r115Body0?.CurrentAnimation?.Name ?? string.Empty;
            cL.ApplyDamageToActor(r115Snap.Handle, 400, DamageKind.Normal, DamageFlags.BypassShield);
            var r115HitState = r115Z.Health == 100 && r115Z.HeadDropped && r115Z.LadderPlacing && r115Z.LadderPlacementTicks == r115Rem0 && r115Z.LadderPlacingAnimTicks == r115Anim0 && r115Z.ShieldHealth == r115Shield0 && r115Shield0 == 500;
            var r115Bad = false; var r115PrevCursor = r115CursorPre; var r115CursorMonotone = true;
            for (var t = 0; t < 80; t++) { Call(rtL, "Step"); r115Node?.SyncVisualFrame(); var cb = r115Node?.Sprite?.Body; var cur = cb?.Cursor ?? -1f; if (cur < r115PrevCursor - 0.001f) r115CursorMonotone = false; r115PrevCursor = cur; if (!r115Z.IsAlive || !r115Z.HeadDropped || !r115Z.LadderPlacing || r115Z.LadderPlacementTicks != r115Rem0 || r115Z.LadderClimbActive || rtL.HasLadderAt(2, 2) || r115Z.Phase != ActorPhase.Walking || r115Z.X != r115X0) r115Bad = true; }
            r115Node?.SyncVisualFrame(); var r115Body = r115Node?.Sprite?.Body; var r115FinalCursor = r115Body?.Cursor ?? -1f; var r115FinalBlend = r115Body?.MaxBlendCounter ?? -1; var r115FinalClip = r115Body?.CurrentAnimation?.Name ?? string.Empty;
            Check("R115 Z22 PLACING mid HeadDropped (BypassShield body500→100 at rem45): completion frozen rem45/no AddALadder/no climb/X unchanged; anim_placeladder keeps advancing elapsed→50 final cursor11.0 blend→0 hold; alive bleeding only", r115Entered && r115HitState && !r115Bad && r115CursorMonotone && r115Z.LadderPlacementTicks == r115Rem0 && r115Rem0 == 45 && r115Z.LadderPlacingAnimTicks == 51 && r115Z.LadderPlacingLoopReached && r115Z.LadderPlacing && !rtL.HasLadderAt(2, 2) && !r115Z.LadderClimbActive && r115FinalClip == "anim_placeladder" && r115ClipPre == "anim_placeladder" && MathF.Abs(r115FinalCursor - 11f) < 0.01f && r115FinalBlend == 0 && r115Z.X == r115X0 && r115Z.Health < 100 && r115Z.Health > 0 && r115Z.Phase == ActorPhase.Walking, $"entered={r115Entered} rem0={r115Rem0} anim0={r115Anim0} hitState={r115HitState} bad={r115Bad} monotone={r115CursorMonotone} remFinal={r115Z.LadderPlacementTicks} animFinal={r115Z.LadderPlacingAnimTicks} placing={r115Z.LadderPlacing} hasLadder={rtL.HasLadderAt(2, 2)} climb={r115Z.LadderClimbActive} clipPre={r115ClipPre} clipFinal={r115FinalClip} cursorPre={r115CursorPre} cursorFinal={r115FinalCursor} blendPre={r115BlendPre} blendFinal={r115FinalBlend} x={r115X0}->{r115Z.X} shield0={r115Shield0} health={r115Z.Health}");
            foreach (var oldZ in cL.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList()) cL.ApplyDamageToActor(oldZ.Handle, 1_000_000, DamageKind.Normal);
            for (var t = 0; t < 4; t++) Call(rtL, "Step");

            // ---------- R116 chilled-at-entry PLACING: source float32 rate12 → T0 cursor .11/blend9, 101 steps to AddALadder ----------
            var r116PlantSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_31");
            Check("R116 chilled-at-entry setup: live row2 PUMPKIN, no ladder2,2, spawn Z22 then bridge ApplyChillToActor(6000,.4)", r116PlantSnap.ActorId == "P_31" && !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var ceSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var ceZ = State(brL, ceSnap.Handle)!; ceZ.GroanCounter = 1_000_000; var ceNode = actorDictL[(long)ceSnap.Handle] as Actor;
            var ceChillApplied = cL.ApplyChillToActor(ceSnap.Handle, 6000, 0.4f); var ceChilledAtWalk = ceZ.ChilledTicks;
            var ceGuard = 0; while (!ceZ.LadderPlacing && ceGuard++ < 1600) Call(rtL, "Step");
            ceNode?.SyncVisualFrame(); var ceBody0 = ceNode?.Sprite?.Body; var ceT0Cursor = ceBody0?.Cursor ?? -1f; var ceT0Blend = ceBody0?.MaxBlendCounter ?? -1; var ceT0Clip = ceBody0?.CurrentAnimation?.Name ?? string.Empty; var ceT0Time = ceZ.LadderPlacingAnimTime; var ceT0AnimTicks = ceZ.LadderPlacingAnimTicks; var ceT0Rem = ceZ.LadderPlacementTicks; var ceT0Chilled = ceZ.ChilledTicks > 0;
            var ceSteps = 0; var cePlacingTicks = 1; var ceT1Cursor = -1f; var ceT1Blend = -1; var ceLastCursor = -1f; var ceLastBlend = -1; var ceLastAnimTicks = 0; var ceLastRem = -1; var ceBad = false; var cePrevCursor = ceT0Cursor; var ceCursorBad = false;
            while (!rtL.HasLadderAt(2, 2) && ceSteps < 200) { Call(rtL, "Step"); ceSteps++; if (ceZ.LadderPlacing) { cePlacingTicks++; ceNode?.SyncVisualFrame(); var ceb = ceNode?.Sprite?.Body; var cec = ceb?.Cursor ?? -1f; if (ceSteps == 1) { ceT1Cursor = cec; ceT1Blend = ceb?.MaxBlendCounter ?? -1; } if (ceZ.LadderPlacingAnimTicks <= 100 && MathF.Abs((cec - cePrevCursor) - 0.11f) > 0.002f) ceCursorBad = true; cePrevCursor = cec; ceLastCursor = cec; ceLastBlend = ceb?.MaxBlendCounter ?? -1; ceLastAnimTicks = ceZ.LadderPlacingAnimTicks; ceLastRem = ceZ.LadderPlacementTicks; if (!ceZ.LadderPlacing || ceZ.LadderClimbActive) ceBad = true; } }
            Check("R116 chilled-at-entry Z22 PLACING (bridge ApplyChillToActor): T0 anim_placeladder cursor=.11(not.22)/blend9/time=.01/animTicks1/rem50; T1 .22/blend8; every chilled tick step≈.11; loop at update#101 (T100 time1 cursor11 blend0 rem0), AddALadder next tick → 101 placing states/101 steps, climb/shield0", ceChillApplied && ceChilledAtWalk > 0 && ceT0Chilled && ceT0Clip == "anim_placeladder" && MathF.Abs(ceT0Cursor - 0.11f) < 0.01f && ceT0Blend == 9 && ceT0AnimTicks == 1 && ceT0Rem == 50 && MathF.Abs(ceT0Time - 0.01f) < 0.0001f && MathF.Abs(ceT1Cursor - 0.22f) < 0.01f && ceT1Blend == 8 && !ceCursorBad && !ceBad && ceSteps == 101 && cePlacingTicks == 101 && ceLastAnimTicks == 101 && MathF.Abs(ceLastCursor - 11f) < 0.01f && ceLastBlend == 0 && ceLastRem == 0 && rtL.HasLadderAt(2, 2) && ceZ.LadderClimbActive && !ceZ.LadderPlacing && ceZ.ShieldHealth == 0 && State(brL, r116PlantSnap.Handle)!.Health == 4000, $"chillApplied={ceChillApplied} chilledAtWalk={ceChilledAtWalk} T0Clip={ceT0Clip} T0cursor={ceT0Cursor} T0blend={ceT0Blend} T0time={ceT0Time} T0anim={ceT0AnimTicks} T0rem={ceT0Rem} T0chilled={ceT0Chilled} T1cursor={ceT1Cursor} T1blend={ceT1Blend} cursorBad={ceCursorBad} bad={ceBad} steps={ceSteps} placingTicks={cePlacingTicks} lastCursor={ceLastCursor} lastBlend={ceLastBlend} lastAnim={ceLastAnimTicks} lastRem={ceLastRem} ladder={rtL.HasLadderAt(2, 2)} climb={ceZ.LadderClimbActive} shield={ceZ.ShieldHealth}");
            cL.ApplyDamageToActor(ceSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 2); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R116 mid-chill: 6 warm updates (.12, cursor1.32) then bridge chill → first +.11, 90 more steps to AddALadder ----------
            Check("R116 mid-chill setup: fresh Z22 row2 toward live PUMPKIN with no ladder", !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var cmSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var cmZ = State(brL, cmSnap.Handle)!; cmZ.GroanCounter = 1_000_000; var cmNode = actorDictL[(long)cmSnap.Handle] as Actor;
            var cmGuard = 0; while (!cmZ.LadderPlacing && cmGuard++ < 1600) Call(rtL, "Step");
            for (var t = 0; t < 5; t++) Call(rtL, "Step"); cmNode?.SyncVisualFrame(); var cmBody = cmNode?.Sprite?.Body; var cmAtChillAnim = cmZ.LadderPlacingAnimTicks; var cmAtChillRem = cmZ.LadderPlacementTicks; var cmAtChillCursor = cmBody?.Cursor ?? -1f; var cmAtChillBlend = cmBody?.MaxBlendCounter ?? -1; var cmAtChillTime = cmZ.LadderPlacingAnimTime;
            var cmChillApplied = cL.ApplyChillToActor(cmSnap.Handle, 6000, 0.4f);
            var cmSteps = 0; var cmFirstCursor = -1f; var cmFirstBlend = -1; var cmLastCursor = -1f; var cmLastBlend = -1; var cmLastAnim = 0; var cmLastRem = -1; var cmBad = false;
            while (!rtL.HasLadderAt(2, 2) && cmSteps < 200) { Call(rtL, "Step"); cmSteps++; if (cmZ.LadderPlacing) { cmNode?.SyncVisualFrame(); var cmb = cmNode?.Sprite?.Body; var cmc = cmb?.Cursor ?? -1f; if (cmSteps == 1) { cmFirstCursor = cmc; cmFirstBlend = cmb?.MaxBlendCounter ?? -1; } cmLastCursor = cmc; cmLastBlend = cmb?.MaxBlendCounter ?? -1; cmLastAnim = cmZ.LadderPlacingAnimTicks; cmLastRem = cmZ.LadderPlacementTicks; if (!cmZ.LadderPlacing || cmZ.LadderClimbActive) cmBad = true; } }
            Check("R116 mid-chill Z22 PLACING: 6 warm updates T0+5 calm → animTicks6/rem45/time≈.12/cursor1.32/blend4; bridge chill then every chilled tick cursor+.11 (first 1.43≈not +.22); loop at update#95 total (89 after chill T94 time1 cursor11 blend0 rem0), AddALadder on step90 after chill → total transition+95 steps; warm6→chill90 model; climb/shield0", cmChillApplied && cmAtChillAnim == 6 && cmAtChillRem == 45 && MathF.Abs(cmAtChillCursor - 1.32f) < 0.01f && cmAtChillBlend == 4 && MathF.Abs(cmAtChillTime - 0.12f) < 0.0001f && MathF.Abs((cmFirstCursor - cmAtChillCursor) - 0.11f) < 0.003f && cmFirstBlend == 3 && !cmBad && cmSteps == 90 && cmLastAnim == 95 && cmLastRem == 0 && MathF.Abs(cmLastCursor - 11f) < 0.01f && cmLastBlend == 0 && rtL.HasLadderAt(2, 2) && cmZ.LadderClimbActive && !cmZ.LadderPlacing && cmZ.ShieldHealth == 0, $"chill={cmChillApplied} atChill anim={cmAtChillAnim} rem={cmAtChillRem} cursor={cmAtChillCursor} blend={cmAtChillBlend} time={cmAtChillTime}; firstAfterChill cursor={cmFirstCursor} blend={cmFirstBlend} delta={(cmFirstCursor - cmAtChillCursor)}; bad={cmBad} stepsAfterChill={cmSteps} lastCursor={cmLastCursor} lastBlend={cmLastBlend} lastAnim={cmLastAnim} lastRem={cmLastRem} ladder={rtL.HasLadderAt(2, 2)} climb={cmZ.LadderClimbActive} shield={cmZ.ShieldHealth}");
            cL.ApplyDamageToActor(cmSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 2); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R116 chill expires: warm T0 then ApplyChill(20) → 19 chilled updates, rate returns to24, loop at update#60 / AddALadder step60 ----------
            Check("R116 chill-expiry setup: fresh Z22 row2 toward live PUMPKIN, no ladder", !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var cxSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var cxZ = State(brL, cxSnap.Handle)!; cxZ.GroanCounter = 1_000_000; var cxNode = actorDictL[(long)cxSnap.Handle] as Actor;
            var cxGuard = 0; while (!cxZ.LadderPlacing && cxGuard++ < 1600) Call(rtL, "Step");
            cxNode?.SyncVisualFrame(); var cxBody0 = cxNode?.Sprite?.Body; var cxT0Cursor = cxBody0?.Cursor ?? -1f; var cxT0Blend = cxBody0?.MaxBlendCounter ?? -1; var cxT0Time = cxZ.LadderPlacingAnimTime;
            var cxChillApplied = cL.ApplyChillToActor(cxSnap.Handle, 20, 0.4f);
            var cxSteps = 0; var cxChilledUpdates = 0; var cxFirstChilledCursor = -1f; var cxFirstChilledBlend = -1; var cxLastCursor = -1f; var cxLastBlend = -1; var cxLastAnim = 0; var cxLastRem = -1; var cxBad = false;
            while (!rtL.HasLadderAt(2, 2) && cxSteps < 200) { Call(rtL, "Step"); cxSteps++; var cxWasChilled = cxZ.ChilledTicks > 0; if (cxWasChilled) cxChilledUpdates++; if (cxZ.LadderPlacing) { cxNode?.SyncVisualFrame(); var cxb = cxNode?.Sprite?.Body; var cxc = cxb?.Cursor ?? -1f; if (cxSteps == 1) { cxFirstChilledCursor = cxc; cxFirstChilledBlend = cxb?.MaxBlendCounter ?? -1; } cxLastCursor = cxc; cxLastBlend = cxb?.MaxBlendCounter ?? -1; cxLastAnim = cxZ.LadderPlacingAnimTicks; cxLastRem = cxZ.LadderPlacementTicks; if (!cxZ.LadderPlacing || cxZ.LadderClimbActive) cxBad = true; } }
            Check("R116 chill20-after-transition expiry: T0 warm cursor.22/time.02/blend9; ApplyChill20(.4) → first tick cursor.33(delta.11)/blend8, exactly19 chilled updates then warm; float32 loop at update#60 (pre-add cursor11 blend0 rem0 animTicks60), AddALadder on step60, climb/shield0", cxChillApplied && MathF.Abs(cxT0Cursor - 0.22f) < 0.01f && cxT0Blend == 9 && MathF.Abs(cxT0Time - 0.02f) < 0.0001f && MathF.Abs(cxFirstChilledCursor - 0.33f) < 0.01f && cxFirstChilledBlend == 8 && cxChilledUpdates == 19 && cxSteps == 60 && !cxBad && cxLastAnim == 60 && MathF.Abs(cxLastCursor - 11f) < 0.01f && cxLastBlend == 0 && cxLastRem == 0 && rtL.HasLadderAt(2, 2) && cxZ.LadderClimbActive && !cxZ.LadderPlacing && cxZ.ShieldHealth == 0, $"chill={cxChillApplied} T0cursor={cxT0Cursor} T0blend={cxT0Blend} T0time={cxT0Time} firstChilledCursor={cxFirstChilledCursor} firstChilledBlend={cxFirstChilledBlend} chilledUpdates={cxChilledUpdates} steps={cxSteps} bad={cxBad} lastCursor={cxLastCursor} lastBlend={cxLastBlend} lastAnim={cxLastAnim} lastRem={cxLastRem} ladder={rtL.HasLadderAt(2, 2)} climb={cxZ.LadderClimbActive} shield={cxZ.ShieldHealth}");
            cL.ApplyDamageToActor(cxSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 2); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R117 butter during PLACING T0..T9: frozen blend clock must still decrement once per 100Hz Host.Tick ----------
            Check("R117 butter frozen PLACING setup: fresh Z22 row2 toward live PUMPKIN; real bridge ApplyButterToActor after T0", !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var r117bSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var r117bZ = State(brL, r117bSnap.Handle)!; r117bZ.GroanCounter = 1_000_000; var r117bNode = actorDictL[(long)r117bSnap.Handle] as Actor;
            var r117bGuard = 0; while (!r117bZ.LadderPlacing && r117bGuard++ < 1600) Call(rtL, "Step");
            r117bNode?.SyncVisualFrame(); var r117bBody0 = r117bNode?.Sprite?.Body; var bT0Blend = r117bBody0?.MaxBlendCounter ?? -1; var bT0Cursor = r117bBody0?.Cursor ?? -1f; var bT0Time = r117bZ.LadderPlacingAnimTime; var bT0Anim = r117bZ.LadderPlacingAnimTicks; var bT0Rem = r117bZ.LadderPlacementTicks; var bT0Clip = r117bBody0?.CurrentAnimation?.Name ?? string.Empty;
            var bApply = cL.ApplyButterToActor(r117bSnap.Handle); var bAfterApplyBlend = r117bNode?.Sprite?.Body?.MaxBlendCounter ?? -1; var bAfterApplyCounter = r117bZ.ButteredCounter; var bAfterApplyPlacing = r117bZ.LadderPlacing;
            var b1 = -1; var b9 = -1; var b399 = -1; var b400 = -1; var b409 = -1; var bActive1 = false; var bActive9 = false; var bActive399 = false; var bActive400 = false; var bActive409 = false; var bTime400 = -1f; var bTime409 = -1f; var bCursor400 = -1f; var bCursor409 = -1f; var bAnim400 = -1; var bAnim409 = -1; var bRem400 = -1; var bCounter400 = -1; var bFrozenTimeBad = false; var bFrozenClockBad = false; var bFrozenCursorBad = false; var bSteps = 0;
            while (!rtL.HasLadderAt(2, 2) && bSteps < 520) { Call(rtL, "Step"); bSteps++; r117bNode?.SyncVisualFrame(); if (bSteps == 1) r117bNode?.SyncVisualFrame(); if (bSteps == 1) r117bNode?.SyncVisualFrame(); var bd = r117bNode?.Sprite?.Body; var bc = bd?.MaxBlendCounter ?? -1; var ba = bd?.HasActiveBlend ?? false; var bt = r117bZ.LadderPlacingAnimTime; var bcu = bd?.Cursor ?? -1f; if (bSteps == 1) { b1 = bc; bActive1 = ba; } if (bSteps == 9) { b9 = bc; bActive9 = ba; } if (bSteps == 399) { b399 = bc; bActive399 = ba; if (bt != bT0Time || r117bZ.LadderPlacingAnimTicks != 1 || bcu != bT0Cursor) bFrozenTimeBad = true; } if (bSteps == 400) { b400 = bc; bActive400 = ba; bTime400 = bt; bCursor400 = bcu; bAnim400 = r117bZ.LadderPlacingAnimTicks; bRem400 = r117bZ.LadderPlacementTicks; bCounter400 = r117bZ.ButteredCounter; } if (bSteps == 409) { b409 = bc; bActive409 = ba; bTime409 = bt; bCursor409 = bcu; bAnim409 = r117bZ.LadderPlacingAnimTicks; } if (bSteps < 400 && (bt != bT0Time || r117bZ.LadderPlacingAnimTicks != 1 || bcu != bT0Cursor)) bFrozenClockBad = true; if (bSteps < 400 && r117bZ.LadderPlacementTicks != bT0Rem) bFrozenCursorBad = true; }
            Check("R117 butter bridge ApplyButterToActor at PLACING T0: T0 blend9/cursor.22/time.02/anim1/rem50; immediate Apply keeps9/counter400; k1=8(active; repeated Sync same Host.Tick does not decrement extra), k9=0(active false), k399=0; animTime/cursor/animTicks/rem frozen k1..k399; thaw k400 time.04/animTicks2/cursor.44/blend0/rem49; k409 blend0; no thaw catch-up; AddALadder timing unchanged at step450", bApply && bAfterApplyCounter == 400 && bAfterApplyPlacing && bT0Clip == "anim_placeladder" && bT0Blend == 9 && MathF.Abs(bT0Cursor - 0.22f) < 0.01f && MathF.Abs(bT0Time - 0.02f) < 0.0001f && bT0Anim == 1 && bT0Rem == 50 && bAfterApplyBlend == 9 && b1 == 8 && bActive1 && b9 == 0 && !bActive9 && b399 == 0 && !bActive399 && b400 == 0 && !bActive400 && b409 == 0 && !bActive409 && !bFrozenTimeBad && !bFrozenClockBad && !bFrozenCursorBad && MathF.Abs(bTime400 - 0.04f) < 0.0001f && bAnim400 == 2 && MathF.Abs(bCursor400 - 0.44f) < 0.01f && bRem400 == 49 && MathF.Abs(bTime409 - 0.22f) < 0.001f && bAnim409 == 11 && bCounter400 == 0 && bSteps == 450 && rtL.HasLadderAt(2, 2) && r117bZ.LadderClimbActive && !r117bZ.LadderPlacing && r117bZ.ShieldHealth == 0, $"apply={bApply} afterApply blend={bAfterApplyBlend} counter={bAfterApplyCounter} placing={bAfterApplyPlacing}; T0 blend={bT0Blend} cursor={bT0Cursor} time={bT0Time} anim={bT0Anim} rem={bT0Rem} clip={bT0Clip}; k1={b1}/{bActive1} k9={b9}/{bActive9} k399={b399}/{bActive399} k400={b400}/{bActive400} k409={b409}/{bActive409}; k400 time={bTime400} cursor={bCursor400} anim={bAnim400} rem={bRem400} counter={bCounter400}; k409 time={bTime409} cursor={bCursor409} anim={bAnim409}; frozenTimeBad={bFrozenTimeBad} clockBad={bFrozenClockBad} cursorBad={bFrozenCursorBad}; steps={bSteps} ladder={rtL.HasLadderAt(2, 2)} climb={r117bZ.LadderClimbActive} shield={r117bZ.ShieldHealth}");
            cL.ApplyDamageToActor(r117bSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 2); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R117 IceTrap during PLACING: same unconditional 100Hz blend decrement (ice coverage) ----------
            Check("R117 ice frozen PLACING setup: fresh Z22 row2 toward live PUMPKIN; set real IceTrapTicks=400 after T0", !rtL.HasLadderAt(2, 2) && rtL.SpawnZombieAtForTest("Z_22", 330f, 2)); await Frames(1);
            var r117iSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 2); var r117iZ = State(brL, r117iSnap.Handle)!; r117iZ.GroanCounter = 1_000_000; var r117iNode = actorDictL[(long)r117iSnap.Handle] as Actor;
            var r117iGuard = 0; while (!r117iZ.LadderPlacing && r117iGuard++ < 1600) Call(rtL, "Step");
            r117iNode?.SyncVisualFrame(); var r117iBody0 = r117iNode?.Sprite?.Body; var iT0Blend = r117iBody0?.MaxBlendCounter ?? -1; var iT0Cursor = r117iBody0?.Cursor ?? -1f; var iT0Time = r117iZ.LadderPlacingAnimTime;
            r117iZ.IceTrapTicks = 400; r117iNode?.SyncVisualFrame(); var iAfterApplyBlend = r117iNode?.Sprite?.Body?.MaxBlendCounter ?? -1; var iAfterApplyCounter = r117iZ.IceTrapTicks;
            var i1 = -1; var i9 = -1; var i399 = -1; var i400 = -1; var i409 = -1; var iActive1 = false; var iActive9 = false; var iActive399 = false; var iActive400 = false; var iActive409 = false; var iTime400 = -1f; var iTime409 = -1f; var iCursor400 = -1f; var iCursor409 = -1f; var iAnim400 = -1; var iAnim409 = -1; var iRem400 = -1; var iCounter400 = -1; var iFrozenBad = false; var iSteps = 0;
            while (!rtL.HasLadderAt(2, 2) && iSteps < 520) { Call(rtL, "Step"); iSteps++; r117iNode?.SyncVisualFrame(); if (iSteps == 1) r117iNode?.SyncVisualFrame(); if (iSteps == 1) r117iNode?.SyncVisualFrame(); var id = r117iNode?.Sprite?.Body; var ic = id?.MaxBlendCounter ?? -1; var ia = id?.HasActiveBlend ?? false; var it = r117iZ.LadderPlacingAnimTime; var icu = id?.Cursor ?? -1f; if (iSteps == 1) { i1 = ic; iActive1 = ia; } if (iSteps == 9) { i9 = ic; iActive9 = ia; } if (iSteps == 399) { i399 = ic; iActive399 = ia; } if (iSteps == 400) { i400 = ic; iActive400 = ia; iTime400 = it; iCursor400 = icu; iAnim400 = r117iZ.LadderPlacingAnimTicks; iRem400 = r117iZ.LadderPlacementTicks; iCounter400 = r117iZ.IceTrapTicks; } if (iSteps == 409) { i409 = ic; iActive409 = ia; iTime409 = it; iCursor409 = icu; iAnim409 = r117iZ.LadderPlacingAnimTicks; } if (iSteps < 400 && (it != iT0Time || r117iZ.LadderPlacingAnimTicks != 1 || icu != iT0Cursor || r117iZ.LadderPlacementTicks != 50)) iFrozenBad = true; }
            Check("R117 IceTrap400 during PLACING T0..T9: T0 blend9 .22/time.02, set IceTrapTicks400 immediate Sync keeps9; frozen k1=8, k9=0, k399=0 (same repeated-Sync safe); animTime/cursor/animTicks/rem stay frozen; thaw k400 time.04/animTicks2/cursor.44/blend0/rem49; k409 blend0 no catch-up; AddALadder still step450", r117iZ.LadderPlacing || rtL.HasLadderAt(2, 2) ? (iT0Blend == 9 && MathF.Abs(iT0Cursor - 0.22f) < 0.01f && MathF.Abs(iT0Time - 0.02f) < 0.0001f && iAfterApplyCounter == 400 && iAfterApplyBlend == 9 && i1 == 8 && iActive1 && i9 == 0 && !iActive9 && i399 == 0 && !iActive399 && i400 == 0 && !iActive400 && i409 == 0 && !iActive409 && !iFrozenBad && MathF.Abs(iTime400 - 0.04f) < 0.0001f && iAnim400 == 2 && MathF.Abs(iCursor400 - 0.44f) < 0.01f && iRem400 == 49 && iCounter400 == 0 && MathF.Abs(iTime409 - 0.22f) < 0.001f && iAnim409 == 11 && iSteps == 450 && rtL.HasLadderAt(2, 2) && r117iZ.LadderClimbActive && r117iZ.ShieldHealth == 0) : false, $"T0 blend={iT0Blend} cursor={iT0Cursor} time={iT0Time}; afterSet blend={iAfterApplyBlend} ice={iAfterApplyCounter}; k1={i1}/{iActive1} k9={i9}/{iActive9} k399={i399}/{iActive399} k400={i400}/{iActive400} k409={i409}/{iActive409}; k400 time={iTime400} cursor={iCursor400} anim={iAnim400} rem={iRem400} ice={iCounter400}; k409 time={iTime409} cursor={iCursor409} anim={iAnim409}; frozenBad={iFrozenBad}; steps={iSteps} ladder={rtL.HasLadderAt(2, 2)} climb={r117iZ.LadderClimbActive} shield={r117iZ.ShieldHealth}");
            cL.ApplyDamageToActor(r117iSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 2); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R118 FROZENWALK: StopEating→StartWalkAnim(20) blend19 then butter T0; all frozen body blends decrement per host tick ----------
            var fwPlants = cL.SnapshotActors().Where(s => s.IsPlant && s.IsAlive && s.Row == 2).ToList();
            Check("R118 FROZENWALK setup: live row2 PUMPKIN/POT, fresh Z_01 eats then whole cell killed -> StopEating StartWalkAnim20 -> bridge ApplyButterToActor", fwPlants.Count >= 1 && rtL.SpawnZombieAtForTest("Z_01", 330f, 2)); await Frames(1);
            var fwSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 2); var fwZ = State(brL, fwSnap.Handle)!; fwZ.GroanCounter = 1_000_000; var fwNode = actorDictL[(long)fwSnap.Handle] as Actor;
            var fwGuard = 0; while (!fwZ.EatingActive && fwGuard++ < 1600) Call(rtL, "Step"); for (var t = 0; t < 5; t++) Call(rtL, "Step"); var fwEating = fwZ.EatingActive;
            foreach (var fwPlant in cL.SnapshotActors().Where(s => s.IsPlant && s.IsAlive && s.Row == 2).ToList()) cL.ApplyDamageToActor(fwPlant.Handle, 1_000_000, DamageKind.Normal);
            Call(rtL, "Step"); fwNode?.SyncVisualFrame(); var fwBody0 = fwNode?.Sprite?.Body; var fwLocal0 = fwZ.WalkLocalFrame; var fwX0 = fwZ.X; var fwSpeed0 = fwZ.Speed; var fwAnim0 = fwZ.WalkAnimation; var fwT0Blend = fwBody0?.MaxBlendCounter ?? -1; var fwT0Active = fwBody0?.HasActiveBlend ?? false; var fwT0Clip = fwBody0?.CurrentAnimation?.Name ?? string.Empty;
            var fwApply = cL.ApplyButterToActor(fwSnap.Handle); var fwAfterApplyBlend = fwNode?.Sprite?.Body?.MaxBlendCounter ?? -1; var fwAfterApplyCounter = fwZ.ButteredCounter; var fwAfterApplyAuto = fwNode?.Sprite?.Body?.AutoAdvance ?? true;
            var fwK = new Dictionary<int,int>(); var fwActive = new Dictionary<int,bool>(); var fwBadFrozen = false; var fwFrozenSteps = 0; var fwK400X = -1f; var fwK400Local = -1f; var fwK400Counter = -1; var fwK400Phase = ActorPhase.Dead;
            for (var k = 1; k <= 409; k++) { Call(rtL, "Step"); fwNode?.SyncVisualFrame(); if (k == 1) fwNode?.SyncVisualFrame(); if (k == 1) fwNode?.SyncVisualFrame(); var fb = fwNode?.Sprite?.Body; var fwc = fb?.MaxBlendCounter ?? -1; if (k==1||k==2||k==10||k==18||k==19||k==20||k==399||k==400||k==409) { fwK[k]=fwc; fwActive[k]=fb?.HasActiveBlend ?? false; } if (k == 400) { fwK400X = fwZ.X; fwK400Local = fwZ.WalkLocalFrame; fwK400Counter = fwZ.ButteredCounter; fwK400Phase = fwZ.Phase; } if (k < 400) { fwFrozenSteps++; if (fwZ.ButteredCounter != 400 - k || fwZ.X != fwX0 || fwZ.WalkLocalFrame != fwLocal0 || fwZ.Speed != fwSpeed0 || fwZ.WalkAnimation != fwAnim0 || fb?.AutoAdvance != false || (fb?.Cursor ?? -1f) != fwLocal0) fwBadFrozen = true; } }
            var fwAfter409Clip = fwNode?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            Check("R118 FROZENWALK StopEating→StartWalkAnim20 real Z01: T0 Walking/EatingActivefalse/clip anim_walk/local>0/real body blend19 active; bridge ApplyButter true counter400 & immediate blend still19 AutoAdvancefalse; frozen k1=18,k2=17,k10=9,k18=1,k19=0,k20=0,k399=0 (k1 repeated Sync still18); 399t X/local/speed/anim frozen; thaw k400 counter0 walk resumes X<X0/local moved blend0; k409 blend0", fwEating && fwZ.Phase == ActorPhase.Walking && !fwZ.EatingActive && fwT0Clip == fwAnim0 && fwT0Blend == 19 && fwT0Active && fwLocal0 > 0.01f && fwApply && fwAfterApplyCounter == 400 && fwAfterApplyBlend == 19 && fwAfterApplyAuto == false && !fwBadFrozen && fwFrozenSteps == 399 && fwK.GetValueOrDefault(1) == 18 && fwActive.GetValueOrDefault(1) && fwK.GetValueOrDefault(2) == 17 && fwK.GetValueOrDefault(10) == 9 && fwK.GetValueOrDefault(18) == 1 && fwK.GetValueOrDefault(19) == 0 && !fwActive.GetValueOrDefault(19) && fwK.GetValueOrDefault(20) == 0 && fwK.GetValueOrDefault(399) == 0 && fwK.GetValueOrDefault(400) == 0 && fwK.GetValueOrDefault(409) == 0 && !fwActive.GetValueOrDefault(409) && fwK400Counter == 0 && fwK400Phase == ActorPhase.Walking && fwK400X < fwX0 && fwK400Local != fwLocal0 && fwAfter409Clip == fwAnim0, $"eating={fwEating} T0clip={fwT0Clip}/{fwAnim0} blend={fwT0Blend}/{fwT0Active} local0={fwLocal0} x0={fwX0} apply={fwApply} afterApply blend={fwAfterApplyBlend} counter={fwAfterApplyCounter} auto={fwAfterApplyAuto}; k=[{string.Join(",", fwK.Select(kv => kv.Key + ":" + kv.Value + (fwActive.GetValueOrDefault(kv.Key) ? "A" : "")))}]; badFrozen={fwBadFrozen} k400 counter={fwK400Counter} phase={fwK400Phase} x={fwK400X} local={fwK400Local} x0={fwX0} local0={fwLocal0}");
            cL.ApplyDamageToActor(fwSnap.Handle, 1_000_000, DamageKind.Explosion); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R118 FROZENCLIMB: ordinary Z01 eating WALL_NUT row4 interrupted by added ladder -> BeginClimb blend19 then butter T0 ----------
            rtL.RemoveLadderAt(2, 4); var fcWallSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 4 && s.ActorId == "P_04"); var fcWall = fcWallSnap.ActorId == "P_04" ? State(brL, fcWallSnap.Handle)! : null;
            Check("R118 FROZENCLIMB setup: live row4 WALL_NUT (no ladder), fresh Z_01 eats then AddLadderAt(2,4) → next eat beat BeginClimb blend19 → bridge ApplyButter", fcWall is not null && fcWall.IsAlive && !rtL.HasLadderAt(2, 4) && rtL.SpawnZombieAtForTest("Z_01", 330f, 4)); await Frames(1);
            var fcSnap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 4); var fcZ = State(brL, fcSnap.Handle)!; fcZ.GroanCounter = 1_000_000; var fcNode = actorDictL[(long)fcSnap.Handle] as Actor;
            var fcGuard = 0; while (!fcZ.EatingActive && fcGuard++ < 1600) Call(rtL, "Step"); for (var t = 0; t < 5; t++) Call(rtL, "Step"); var fcEating = fcZ.EatingActive; var fcLadderAdded = rtL.AddLadderAt(2, 4);
            var fcJump = 0; while (!fcZ.LadderClimbActive && fcJump++ < 16) Call(rtL, "Step");
            fcNode?.SyncVisualFrame(); var fcBody0 = fcNode?.Sprite?.Body; var fcLocal0 = fcZ.WalkLocalFrame; var fcX0 = fcZ.X; var fcSpeed0 = fcZ.Speed; var fcAnim0 = fcZ.WalkAnimation; var fcT0Blend = fcBody0?.MaxBlendCounter ?? -1; var fcT0Active = fcBody0?.HasActiveBlend ?? false; var fcT0Clip = fcBody0?.CurrentAnimation?.Name ?? string.Empty;
            var fcApply = cL.ApplyButterToActor(fcSnap.Handle); var fcAfterApplyBlend = fcNode?.Sprite?.Body?.MaxBlendCounter ?? -1; var fcAfterApplyCounter = fcZ.ButteredCounter; var fcAfterApplyAuto = fcNode?.Sprite?.Body?.AutoAdvance ?? true;
            var fcK = new Dictionary<int,int>(); var fcActive = new Dictionary<int,bool>(); var fcBadFrozen = false; var fcFrozenSteps = 0; var fcK400X = -1f; var fcK400Local = -1f; var fcK400Alt = -1f; var fcK400Counter = -1;
            for (var k = 1; k <= 409; k++) { Call(rtL, "Step"); fcNode?.SyncVisualFrame(); if (k == 1) fcNode?.SyncVisualFrame(); if (k == 1) fcNode?.SyncVisualFrame(); var cb = fcNode?.Sprite?.Body; var cc = cb?.MaxBlendCounter ?? -1; if (k==1||k==2||k==10||k==18||k==19||k==20||k==399||k==400||k==409) { fcK[k]=cc; fcActive[k]=cb?.HasActiveBlend ?? false; } if (k == 400) { fcK400X = fcZ.X; fcK400Local = fcZ.WalkLocalFrame; fcK400Alt = fcZ.Altitude; fcK400Counter = fcZ.ButteredCounter; } if (k < 400) { fcFrozenSteps++; if (fcZ.ButteredCounter != 400 - k || fcZ.X != fcX0 || fcZ.Altitude != 0f || fcZ.WalkLocalFrame != fcLocal0 || fcZ.Speed != fcSpeed0 || fcZ.WalkAnimation != fcAnim0 || !fcZ.LadderClimbActive || cb?.AutoAdvance != false || (cb?.Cursor ?? -1f) != fcLocal0) fcBadFrozen = true; } }
            var fcK409Alt = fcZ.Altitude; var fcAfter409Climb = fcZ.LadderClimbActive; var fcAfter409Clip = fcNode?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            Check("R118 FROZENCLIMB eating→AddLadder→BeginClimb real Z01 row4: T0 LadderClimbActive/PhaseWalking/EatingActivefalse/clip=orig anim/local>0/real body blend19 active/alt0; ApplyButter true counter400 immediate blend19 AutoAdvancefalse; frozen k1=18,k2=17,k10=9,k18=1,k19=0,k20=0,k399=0 (repeat Sync safe); 399t X/local/alt0/speed/anim frozen; thaw k400 counter0 alt.8/X<X0/local moved/blend0/climb true; k409 blend0 alt>.8", fcEating && fcLadderAdded && fcZ.LadderClimbActive && fcZ.Phase == ActorPhase.Walking && !fcZ.EatingActive && fcT0Clip == fcAnim0 && fcT0Blend == 19 && fcT0Active && fcLocal0 > 0.01f && fcApply && fcAfterApplyCounter == 400 && fcAfterApplyBlend == 19 && fcAfterApplyAuto == false && !fcBadFrozen && fcFrozenSteps == 399 && fcK.GetValueOrDefault(1) == 18 && fcActive.GetValueOrDefault(1) && fcK.GetValueOrDefault(2) == 17 && fcK.GetValueOrDefault(10) == 9 && fcK.GetValueOrDefault(18) == 1 && fcK.GetValueOrDefault(19) == 0 && !fcActive.GetValueOrDefault(19) && fcK.GetValueOrDefault(20) == 0 && fcK.GetValueOrDefault(399) == 0 && fcK.GetValueOrDefault(400) == 0 && fcK.GetValueOrDefault(409) == 0 && !fcActive.GetValueOrDefault(409) && fcK400Counter == 0 && MathF.Abs(fcK400Alt - 0.8f) < 0.01f && fcK400X < fcX0 && fcK400Local != fcLocal0 && fcAfter409Climb && fcK409Alt > 0.8f && fcAfter409Clip == fcAnim0, $"eating={fcEating} added={fcLadderAdded} jumpTicks={fcJump} T0clip={fcT0Clip}/{fcAnim0} blend={fcT0Blend}/{fcT0Active} local0={fcLocal0} x0={fcX0} apply={fcApply} afterApply blend={fcAfterApplyBlend} counter={fcAfterApplyCounter} auto={fcAfterApplyAuto}; k=[{string.Join(",", fcK.Select(kv => kv.Key + ":" + kv.Value + (fcActive.GetValueOrDefault(kv.Key) ? "A" : "")))}]; badFrozen={fcBadFrozen} k400 counter={fcK400Counter} alt={fcK400Alt} x={fcK400X} local={fcK400Local} x0={fcX0} local0={fcLocal0} k409alt={fcK409Alt} climbAfter={fcAfter409Climb}");
            cL.ApplyDamageToActor(fcSnap.Handle, 1_000_000, DamageKind.Explosion); rtL.RemoveLadderAt(2, 4); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R119 FROZENEAT A1: butter on non-switch eating tick (pre blend19) must NOT double-decrement (immediate stays19, k19=0) ----------
            var fe1WallSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 4 && s.ActorId == "P_04");
            Check("R119 FROZENEAT-A1 setup: live row4 WALL_NUT + fresh Z_01 starts eating (A0 switched blend20 → A1 pre blend19)", fe1WallSnap.ActorId == "P_04" && rtL.SpawnZombieAtForTest("Z_01", 330f, 4)); await Frames(1);
            var fe1Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 4); var fe1Z = State(brL, fe1Snap.Handle)!; fe1Z.GroanCounter = 1_000_000; var fe1Node = actorDictL[(long)fe1Snap.Handle] as Actor;
            var fe1Guard = 0; while (fe1Z.Phase != ActorPhase.Attacking && fe1Guard++ < 1600) Call(rtL, "Step"); fe1Node?.SyncVisualFrame(); var fe1A0Body = fe1Node?.Sprite?.Body; var fe1A0Blend = fe1A0Body?.MaxBlendCounter ?? -1; var fe1A0Clip = fe1A0Body?.CurrentAnimation?.Name ?? string.Empty;
            Call(rtL, "Step"); fe1Node?.SyncVisualFrame(); var fe1PreBody = fe1Node?.Sprite?.Body; var fe1PreBlend = fe1PreBody?.MaxBlendCounter ?? -1; var fe1PreActive = fe1PreBody?.HasActiveBlend ?? false; var fe1PreEatTime = fe1Z.EatAnimTime; var fe1PreCursor = fe1PreBody?.Cursor ?? -1f; var fe1PreX = fe1Z.X; var fe1PreEating = fe1Z.EatingActive;
            var fe1Apply = cL.ApplyButterToActor(fe1Snap.Handle); var fe1AfterApplyBlend = fe1Node?.Sprite?.Body?.MaxBlendCounter ?? -1; var fe1AfterCounter = fe1Z.ButteredCounter; var fe1AfterAuto = fe1Node?.Sprite?.Body?.AutoAdvance ?? true;
            var fe1K = new Dictionary<int,int>(); var fe1Active = new Dictionary<int,bool>(); var fe1Bad = false;
            for (var k = 1; k <= 409; k++) { Call(rtL, "Step"); fe1Node?.SyncVisualFrame(); if (k == 1) fe1Node?.SyncVisualFrame(); if (k == 1) fe1Node?.SyncVisualFrame(); var b = fe1Node?.Sprite?.Body; var bc = b?.MaxBlendCounter ?? -1; if (k==1||k==2||k==17||k==18||k==19||k==20||k==399||k==400||k==409) { fe1K[k]=bc; fe1Active[k]=b?.HasActiveBlend ?? false; } if (k < 400) { if (fe1Z.ButteredCounter != 400 - k || fe1Z.EatAnimTime != fe1PreEatTime || (b?.Cursor ?? -1f) != fe1PreCursor || fe1Z.X != fe1PreX || fe1Z.Phase != ActorPhase.Attacking || fe1Z.EatingActive != fe1PreEating || b?.AutoAdvance != false || (k > 19 && (b?.HasActiveBlend ?? true))) fe1Bad = true; } }
            Check("R119 FROZENEAT non-switch tick pre19 (A0 is first PhaseAttacking tick, +1 Step; this live seed is already EatingActive at A1): T0 switched blend20; A1 EatAnimTime/cursor normal sync→pre blend19; bridge ApplyButter immediate blend STAYS19 (not18), counter400 AutoAdvancefalse; frozen k1=18,k2=17,k17=2,k18=1,k19=0,k20=0,k399=0; k400 thaw blend0 counter0; 399t EatAnimTime/cursor/X/EatingActive frozen; k409 blend0", fe1Z.Phase == ActorPhase.Attacking && fe1A0Blend == 20 && fe1A0Clip == "anim_eat" && fe1PreBlend == 19 && fe1PreActive && fe1Apply && fe1AfterCounter == 400 && fe1AfterApplyBlend == 19 && fe1AfterAuto == false && !fe1Bad && fe1K.GetValueOrDefault(1) == 18 && fe1Active.GetValueOrDefault(1) && fe1K.GetValueOrDefault(2) == 17 && fe1K.GetValueOrDefault(17) == 2 && fe1K.GetValueOrDefault(18) == 1 && fe1K.GetValueOrDefault(19) == 0 && !fe1Active.GetValueOrDefault(19) && fe1K.GetValueOrDefault(20) == 0 && fe1K.GetValueOrDefault(399) == 0 && fe1K.GetValueOrDefault(400) == 0 && fe1K.GetValueOrDefault(409) == 0, $"A0blend={fe1A0Blend} A0clip={fe1A0Clip} preBlend={fe1PreBlend}/{fe1PreActive} preEating={fe1PreEating} preEat={fe1PreEatTime} preCursor={fe1PreCursor} preX={fe1PreX} apply={fe1Apply} afterApply={fe1AfterApplyBlend} counter={fe1AfterCounter} auto={fe1AfterAuto} k=[{string.Join(",", fe1K.Select(kv => kv.Key + ":" + kv.Value + (fe1Active.GetValueOrDefault(kv.Key) ? "A" : "")))}] bad={fe1Bad}");
            cL.ApplyDamageToActor(fe1Snap.Handle, 1_000_000, DamageKind.Explosion); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R119 FROZENEAT A4: EatingActive blend16 butter → immediate stays16, k1=15 … k15=1 k16=0 (not immediate15/k15=0) ----------
            var fe4WallSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 4 && s.ActorId == "P_04");
            Check("R119 FROZENEAT-A4 setup: live row4 WALL_NUT + fresh Z_01 reaches EatingActive at A4 (blend16 active)", fe4WallSnap.ActorId == "P_04" && rtL.SpawnZombieAtForTest("Z_01", 330f, 4)); await Frames(1);
            var fe4Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01" && s.Row == 4); var fe4Z = State(brL, fe4Snap.Handle)!; fe4Z.GroanCounter = 1_000_000; var fe4Node = actorDictL[(long)fe4Snap.Handle] as Actor;
            var fe4Guard = 0; while (fe4Z.Phase != ActorPhase.Attacking && fe4Guard++ < 1600) Call(rtL, "Step"); for (var t = 0; t < 4; t++) Call(rtL, "Step"); fe4Node?.SyncVisualFrame(); var fe4PreBody = fe4Node?.Sprite?.Body; var fe4PreBlend = fe4PreBody?.MaxBlendCounter ?? -1; var fe4PreActive = fe4PreBody?.HasActiveBlend ?? false; var fe4PreEatTime = fe4Z.EatAnimTime; var fe4PreCursor = fe4PreBody?.Cursor ?? -1f; var fe4PreX = fe4Z.X; var fe4PreEating = fe4Z.EatingActive; var fe4PreClip = fe4PreBody?.CurrentAnimation?.Name ?? string.Empty;
            var fe4Apply = cL.ApplyButterToActor(fe4Snap.Handle); var fe4AfterApplyBlend = fe4Node?.Sprite?.Body?.MaxBlendCounter ?? -1; var fe4AfterCounter = fe4Z.ButteredCounter; var fe4AfterAuto = fe4Node?.Sprite?.Body?.AutoAdvance ?? true;
            var fe4K = new Dictionary<int,int>(); var fe4Active = new Dictionary<int,bool>(); var fe4Bad = false;
            for (var k = 1; k <= 409; k++) { Call(rtL, "Step"); fe4Node?.SyncVisualFrame(); if (k == 1) fe4Node?.SyncVisualFrame(); if (k == 1) fe4Node?.SyncVisualFrame(); var b = fe4Node?.Sprite?.Body; var bc = b?.MaxBlendCounter ?? -1; if (k==1||k==2||k==14||k==15||k==16||k==17||k==399||k==400||k==409) { fe4K[k]=bc; fe4Active[k]=b?.HasActiveBlend ?? false; } if (k < 400) { if (fe4Z.ButteredCounter != 400 - k || fe4Z.EatAnimTime != fe4PreEatTime || (b?.Cursor ?? -1f) != fe4PreCursor || fe4Z.X != fe4PreX || fe4Z.Phase != ActorPhase.Attacking || fe4Z.EatingActive != fe4PreEating || b?.AutoAdvance != false || (k > 16 && (b?.HasActiveBlend ?? true))) fe4Bad = true; } }
            Check("R119 FROZENEAT A4 EatingActive non-switch tick (pre16): T0-4 normal blend20→…→16 active; bridge ApplyButter immediate blend STAYS16 (not15), counter400 AutoAdvancefalse; frozen k1=15,k2=14,k14=2,k15=1,k16=0,k17=0,k399=0; k400 thaw blend0 counter0; 399t EatAnimTime/cursor/X/EatingActive frozen; k409 blend0", fe4Z.Phase == ActorPhase.Attacking && fe4PreClip == "anim_eat" && fe4PreBlend == 16 && fe4PreActive && fe4PreEating && fe4Apply && fe4AfterCounter == 400 && fe4AfterApplyBlend == 16 && fe4AfterAuto == false && !fe4Bad && fe4K.GetValueOrDefault(1) == 15 && fe4Active.GetValueOrDefault(1) && fe4K.GetValueOrDefault(2) == 14 && fe4K.GetValueOrDefault(14) == 2 && fe4K.GetValueOrDefault(15) == 1 && fe4K.GetValueOrDefault(16) == 0 && !fe4Active.GetValueOrDefault(16) && fe4K.GetValueOrDefault(17) == 0 && fe4K.GetValueOrDefault(399) == 0 && fe4K.GetValueOrDefault(400) == 0 && fe4K.GetValueOrDefault(409) == 0, $"clip={fe4PreClip} preBlend={fe4PreBlend}/{fe4PreActive} preEating={fe4PreEating} preEat={fe4PreEatTime} preCursor={fe4PreCursor} preX={fe4PreX} apply={fe4Apply} afterApply={fe4AfterApplyBlend} counter={fe4AfterCounter} auto={fe4AfterAuto} k=[{string.Join(",", fe4K.Select(kv => kv.Key + ":" + kv.Value + (fe4Active.GetValueOrDefault(kv.Key) ? "A" : "")))}] bad={fe4Bad}");
            cL.ApplyDamageToActor(fe4Snap.Handle, 1_000_000, DamageKind.Explosion); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            // ---------- R120 R15-DATA-01: Z22 EatingActive on non-ladder SUNFLOWER, same tick shield break 500 -> DetachShield must restart anim_eat at cursor0/blend20 even with same-tick butter freeze ----------
            var r120OldPea = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.ActorId == "P_02");
            if (r120OldPea.ActorId == "P_02") cL.ApplyDamageToActor(r120OldPea.Handle, 1_000_000, DamageKind.Normal); await Frames(1);
            var r120Planted = PlantL("SUNFLOWER", 2, 3); await Frames(1);
            var r120PeaSnap = cL.SnapshotActors().LastOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.ActorId == "P_02");
            Check("R120 shieldbreak+butter setup: fresh SUNFLOWER row3 on preset FLOWER_POT; spawn fresh Z_22 carrying ladder shield500", r120Planted && r120PeaSnap.ActorId == "P_02" && rtL.SpawnZombieAtForTest("Z_22", 330f, 3)); await Frames(1);
            var r120Snap = cL.SnapshotActors().Last(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_22" && s.Row == 3); var r120Z = State(brL, r120Snap.Handle)!; r120Z.GroanCounter = 1_000_000; var r120Node = actorDictL[(long)r120Snap.Handle] as Actor;
            var r120Guard = 0; while (!(r120Z.Phase == ActorPhase.Attacking && r120Z.EatingActive && r120Z.LadderCarrying && r120Z.ShieldHealth == 500) && r120Guard++ < 1600) Call(rtL, "Step");
            for (var t = 0; t < 30; t++) Call(rtL, "Step"); r120Node?.SyncVisualFrame(); var r120BodyPre = r120Node?.Sprite?.Body; var r120PreClip = r120BodyPre?.CurrentAnimation?.Name ?? string.Empty; var r120PreCursor = r120BodyPre?.Cursor ?? -1f; var r120PreBlend = r120BodyPre?.MaxBlendCounter ?? -1; var r120PreActive = r120BodyPre?.HasActiveBlend ?? false; var r120PreEat = r120Z.EatAnimTime; var r120Speed0 = r120Z.Speed; var r120PreEating = r120Z.EatingActive; var r120PreCarry = r120Z.LadderCarrying;
            var r120Rng = brL.Rng.Clone();
            cL.ApplyDamageToActor(r120Snap.Handle, 500, DamageKind.Normal);
            var r120HitState = r120Z.ShieldHealth == 0 && r120Z.ShieldType == 0 && !r120Z.LadderCarrying && r120Z.EatingActive && r120Z.Phase == ActorPhase.Attacking && r120Z.EatAnimTime == 0f && r120Z.EatAnimLastTime == -1f && r120Z.EatRestartPending && r120Z.Speed == r120Speed0;
            var r120Butter = cL.ApplyButterToActor(r120Snap.Handle); var r120Draws = 0; var r120Clone = r120Rng; while (r120Draws < 8 && r120Clone.StateHash() != brL.Rng.StateHash()) { r120Clone.NextUInt32(); r120Draws++; }
            r120Node?.SyncVisualFrame(); var r120BodyPost = r120Node?.Sprite?.Body; var r120PostEatTime = r120Z.EatAnimTime; var r120PostCounter = r120Z.ButteredCounter; var r120PostShield = r120Z.ShieldHealth; var r120PostCarry = r120Z.LadderCarrying; var r120PostEating = r120Z.EatingActive; var r120PostPhase = r120Z.Phase; var r120PostSpeed = r120Z.Speed; var r120PostClip = r120BodyPost?.CurrentAnimation?.Name ?? string.Empty; var r120PostCursor = r120BodyPost?.Cursor ?? -1f; var r120PostBlend = r120BodyPost?.MaxBlendCounter ?? -1; var r120PostActive = r120BodyPost?.HasActiveBlend ?? false; var r120PostAuto = r120BodyPost?.AutoAdvance ?? true;
            var r120K = new Dictionary<int,int>(); var r120Active = new Dictionary<int,bool>(); var r120Bad = false; var r120Clips = new Dictionary<int,string>();
            for (var k = 1; k <= 409; k++) { Call(rtL, "Step"); r120Node?.SyncVisualFrame(); if (k == 1) r120Node?.SyncVisualFrame(); if (k == 1) r120Node?.SyncVisualFrame(); var b = r120Node?.Sprite?.Body; var bc = b?.MaxBlendCounter ?? -1; if (k==1||k==2||k==18||k==19||k==20||k==30||k==399||k==400||k==409) { r120K[k]=bc; r120Active[k]=b?.HasActiveBlend ?? false; r120Clips[k]=b?.CurrentAnimation?.Name ?? string.Empty; } if (k < 400) { if (r120Z.ButteredCounter != 400 - k || r120Z.EatAnimTime != 0f || (b?.Cursor ?? -1f) != 0f || r120Z.Phase != ActorPhase.Attacking || !r120Z.EatingActive || r120Z.LadderCarrying || (b?.CurrentAnimation?.Name ?? string.Empty) != "anim_eat") r120Bad = true; } }
            Check("R120 Z22 eating non-ladder SUNFLOWER (anim_laddereat steady) same tick ApplyDamage500 breaks LADDER shield -> DetachShield pending restart consumed by same-tick ApplyButter frozen Sync: immediate clip=anim_eat cursor0 blend20 active, Attacking/EatingActive true, carryfalse/shield0, speed same (no StartWalkAnim; Core pins simulation RNG unchanged; real bridge visual draws are host visual effects shown in detail); frozen k1=19A,k2=18A,k18=2A,k19=1A,k20=0,k30=0,k399=0; k400 thaw blend0 still anim_eat/counter0; k409 blend0; k1 repeated Sync still19", r120PreClip == "anim_laddereat" && r120PreCursor > 0.1f && r120PreBlend == 0 && !r120PreActive && r120PreEat > 0.1f && r120PreEating && r120PreCarry && r120HitState && r120Butter && r120PostClip == "anim_eat" && r120PostCursor == 0f && r120PostBlend == 20 && r120PostActive && r120PostAuto == false && r120PostEatTime == 0f && r120PostCounter == 400 && r120PostShield == 0 && !r120PostCarry && r120PostPhase == ActorPhase.Attacking && r120PostEating && r120PostSpeed == r120Speed0 && !r120Bad && r120K.GetValueOrDefault(1) == 19 && r120Active.GetValueOrDefault(1) && r120K.GetValueOrDefault(2) == 18 && r120K.GetValueOrDefault(18) == 2 && r120K.GetValueOrDefault(19) == 1 && r120K.GetValueOrDefault(20) == 0 && !r120Active.GetValueOrDefault(20) && r120K.GetValueOrDefault(30) == 0 && r120K.GetValueOrDefault(399) == 0 && r120K.GetValueOrDefault(400) == 0 && r120K.GetValueOrDefault(409) == 0 && r120Clips.GetValueOrDefault(20) == "anim_eat" && r120Clips.GetValueOrDefault(399) == "anim_eat" && r120Clips.GetValueOrDefault(400) == "anim_eat" && r120Clips.GetValueOrDefault(409) == "anim_eat" && r120Z.ButteredCounter == 0 && r120Z.Phase == ActorPhase.Attacking, $"preClip={r120PreClip} preCursor={r120PreCursor} preBlend={r120PreBlend}/{r120PreActive} preEat={r120PreEat} preEating={r120PreEating} preCarry={r120PreCarry} speed0={r120Speed0}; hitState={r120HitState} shield={r120Z.ShieldHealth} carry={r120Z.LadderCarrying} eating={r120Z.EatingActive} phase={r120Z.Phase} eatTime={r120Z.EatAnimTime}; butter={r120Butter} draws={r120Draws} postClip={r120PostClip} postCursor={r120PostCursor} postBlend={r120PostBlend}/{r120PostActive} auto={r120PostAuto} postEat={r120PostEatTime} postCounter={r120PostCounter} postShield={r120PostShield} postCarry={r120PostCarry} postEating={r120PostEating} postPhase={r120PostPhase} postSpeed={r120PostSpeed}/{r120Speed0} bridgeDraws={r120Draws}; k=[{string.Join(",", r120K.Select(kv => kv.Key + ":" + kv.Value + (r120Active.GetValueOrDefault(kv.Key) ? "A" : "") + "/" + r120Clips.GetValueOrDefault(kv.Key)))}] bad={r120Bad} finalCounter={r120Z.ButteredCounter} finalPhase={r120Z.Phase} finalEating={r120Z.EatingActive} finalSpeed={r120Z.Speed}");
            cL.ApplyDamageToActor(r120Snap.Handle, 1_000_000, DamageKind.Explosion); for (var t = 0; t < 2; t++) Call(rtL, "Step");

            await Frames(2); await Shot("05_53_after_ladder_scenarios");
            sceneL.QueueFree(); await Frames(3);
        }
        catch (Exception e) { Check("probe run completed without exception", false, e.ToString()); }
        finally { GD.Print($"R105M3 SUMMARY tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} out={_outDir}"); Engine.TimeScale = 1.0; GetTree().Quit(); }
    }
}
