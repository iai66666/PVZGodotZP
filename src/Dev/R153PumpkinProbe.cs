using System;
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
/// r153 real-window acceptance probe for W4 P_31 PUMPKIN (4:3 and 16:9). Boots the real routed
/// 4-1 LevelScene (LevelRuntime/ActorSceneBridge/PlantActor/ZombieActor/AudioDirector) and
/// drives real TryPlant/SelectShovel/TryUseShovelAt/Step plus the real chew pipeline.
/// Usage: godot --path . -- --scene=res://src/Dev/R153PumpkinProbe.tscn --out=DIR --tag=name --wide=0
/// </summary>
public partial class R153PumpkinProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r153-pumpkin-probe";
    private string _tag = "r153";
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R153 PASS " : "R153 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }
    private static object? Field(object o, string name) => o.GetType().GetField(name, Flags)!.GetValue(o);
    private static void SetField(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static object? Call(object o, string name, params object?[] args)
    {
        var m = o.GetType().GetMethods(Flags).FirstOrDefault(x => x.Name == name && x.GetParameters().Length == args.Length)
            ?? throw new Exception($"method {name}/{args.Length} not found on {o.GetType().Name}");
        return m.Invoke(o, args);
    }
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static ActorInstance? StateFor(LevelRuntime rt, long handle) => NodeFor(rt, handle)?.State;
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToArray())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private static bool ShadowVisible(Actor actor)
    {
        var s = typeof(ActorSprite).GetField("_shadow", Flags)!.GetValue(actor.Sprite!);
        return s is CanvasItem ci && ci.Visible;
    }
    private static List<ActorSnapshot> Cell(LevelRuntime rt, int col, int row)
    {
        var x = BoardGeometry.GridToPixelX(col);
        return Snap(rt).Where(s => s.IsPlant && s.IsAlive && s.Row == row && MathF.Abs(s.X - x) < 30f).ToList();
    }

    private string WriteProfile(LevelDef level, string name)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(level, "r153_" + _tag + "_" + levelId.Replace('-', '_')));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        if (typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene) is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            IReadOnlyList<string> pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        return (scene, rt);
    }

    private static int SlotOf(LevelRuntime rt, string seedId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            PVZGodotZP.UI.Menus.MenuSettings.EnsureLoaded();
            PVZGodotZP.UI.Menus.MenuSettings.Widescreen16x9 = _wide;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            PVZGodotZP.UI.WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            var display = DisplayServer.GetName();
            GD.Print($"R153 META tag={_tag} wide={_wide} display={display} visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} out={_outDir}");
            Check("real window (not headless)", display != "headless", "display=" + display);
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y}");

            var catalog = ActorCatalog.LoadEmbedded();
            var data = GameDataLoader.LoadEmbedded();
            var p31 = catalog.Get("P_31");
            Check("P_31 PUMPKIN implemented: HP4000 cost125 recharge3000, pumpkin component, anim_idle, shadow (-3,61) 1.4, stages 1/3+2/3",
                p31.Status == ActorImplementationStatus.Implemented && p31.Health == 4000 &&
                p31.Components.Any(c => c.Type == "pumpkin") && p31.Pumpkin is { RenderOrder: 2, BackTrack: "Pumpkin_back", FrontTrack: "Pumpkin_front" } &&
                p31.Reanim is { Body: "Pumpkin", BodyIdle: "anim_idle" } && p31.PlantRect is { Left: 0f, Width: 100f } &&
                p31.Shadow is { OffsetX: -3f, OffsetY: 61f, ScaleX: 1.4f, ScaleY: 1.4f } &&
                p31.HealthStages is { Stages.Count: 2 } hs && hs.Stages[0].Id == "damage3" && hs.Stages[1].Id == "damage1" &&
                p31.Blink is { } bl && bl.Clips.Count == 0 && p31.BodyRate is { InitialMinFps: 10f, InitialMaxFps: 15f } &&
                data.GetPlant("PUMPKIN").Cost == 125 && data.GetPlant("PUMPKIN").RechargeTicks == 3000,
                $"status={p31.Status} hp={p31.Health} shadow={p31.Shadow?.OffsetY}");

            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "4-1") ?? throw new Exception("4-1 missing");
            (scene, var rt) = await OpenBattle(level, "4-1");
            if (rt is null) { Check("LevelScene 4-1 battle opened", false, "runtime null"); return; }
            Check("battle reached 4-1 fog + pool", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Fog,
                $"phase={rt.Phase} terrain={rt.Plan.Terrain} tick={rt.BattleTick}");
            KillAllZombies(rt); rt.Step(); KillAllZombies(rt); rt.Step();
            SetField(rt, "_waveCountdown", 10_000_000);
            SetField(rt, "_battleSun", 100_000);
            var bridge = (ActorSceneBridge)rt.Bridge;
            var combat = (IActorCombatBridge)rt.Bridge;
            var host = (IActorHost)rt.Bridge;
            var addBattleCard = typeof(LevelRuntime).GetMethod("AddBattleCard", Flags)!;
            foreach (var seedId in new[] { "WALL_NUT", "TALL_NUT", "SPIKEWEED", "TANGLE_KELP", "LILY_PAD", "PEASHOOTER", "PUMPKIN" })
                if (SlotOf(rt, seedId) < 0) addBattleCard.Invoke(rt, new object?[] { rt.BattleCards.Count, seedId });
            Check("probe injected real battle cards (WALL_NUT..PUMPKIN) with affordable sun",
                SlotOf(rt, "PUMPKIN") >= 0 && SlotOf(rt, "WALL_NUT") >= 0 && SlotOf(rt, "LILY_PAD") >= 0 && rt.SpendableSun >= 100000,
                $"cards={rt.BattleCards.Count} sun={rt.SpendableSun}");

            bool Use(string seed, int col, int row, out int handle)
            {
                var slot = SlotOf(rt, seed);
                rt.BattleCards[slot].CooldownTicks = 0;
                var before = Snap(rt).Where(s => s.IsPlant).Select(s => s.Handle).ToHashSet();
                var ok = rt.TryPlant(slot, col, row);
                handle = 0;
                if (ok)
                    handle = Snap(rt).Where(s => s.IsPlant && !before.Contains(s.Handle)).Select(s => s.Handle).FirstOrDefault();
                return ok;
            }

            // ------------------------------------------------------------ TryPlant stacking
            var okWall = Use("WALL_NUT", 1, 0, out var hWall);
            var okPump = Use("PUMPKIN", 1, 0, out var hPump);
            Check("real TryPlant: Wall-nut then Pumpkin in the same land cell both succeed", okWall && okPump && hWall != 0 && hPump != 0,
                $"wall={hWall} pumpkin={hPump}");
            var cell1 = Cell(rt, 1, 0);
            Check("cell(1,0) holds 2 live plants: normal Wall-nut + pumpkin slot", cell1.Count == 2 &&
                cell1.Any(s => s.Handle == hWall && !s.IsPumpkinPlant) && cell1.Any(s => s.Handle == hPump && s.IsPumpkinPlant) &&
                cell1.All(s => s.Row == 0 && s.X == 120f && s.Y == 80f),
                string.Join(";", cell1.Select(s => $"{s.ActorId}@{s.X},{s.Y} pump={s.IsPumpkinPlant}")));
            var wallState = StateFor(rt, hWall); var pumpState = StateFor(rt, hPump);
            Check("stacked HP: shell 4000 and Wall-nut 4000 untouched at plant time",
                pumpState is { Health: 4000, MaxHealth: 4000 } && wallState is { Health: 4000, MaxHealth: 4000 });

            var sunBefore = rt.Sun;
            rt.BattleCards[SlotOf(rt, "PUMPKIN")].CooldownTicks = 0;
            var dupOk = rt.TryPlant(SlotOf(rt, "PUMPKIN"), 1, 0);
            Check("second pumpkin in an occupied shell cell rejected (CanPlantAt 2845-2856), no sun spent",
                !dupOk && rt.Sun == sunBefore && Cell(rt, 1, 0).Count == 2);
            rt.BattleCards[SlotOf(rt, "PEASHOOTER")].CooldownTicks = 0;
            var intoNormalOk = rt.TryPlant(SlotOf(rt, "PEASHOOTER"), 1, 0);
            Check("Peashooter rejected into a cell whose normal slot is occupied (2890-2911)", !intoNormalOk && Cell(rt, 1, 0).Count == 2);

            // Shell first, inner plant afterwards (allowed: aNormalPlant null).
            var okPumpFirst = Use("PUMPKIN", 3, 0, out var hPump3);
            var okPeaInside = Use("PEASHOOTER", 3, 0, out var hPea3);
            Check("real TryPlant: Pumpkin first then Peashooter inside the empty shell succeeds",
                okPumpFirst && okPeaInside && Cell(rt, 3, 0).Count == 2,
                $"pump={okPumpFirst}/{hPump3} pea={okPeaInside}/{hPea3}");

            // Land Tall-nut + pumpkin stack.
            var okTall = Use("TALL_NUT", 4, 0, out var hTall);
            var okPump4 = Use("PUMPKIN", 4, 0, out var hPump4);
            Check("real TryPlant: Tall-nut + Pumpkin stack on land", okTall && okPump4 && Cell(rt, 4, 0).Count == 2,
                $"tall={okTall}/{hTall} pumpkin={okPump4}/{hPump4}");

            // Land Spikeweed + pumpkin stack.
            var okSpike = Use("SPIKEWEED", 5, 0, out var hSpike);
            var okPump5 = Use("PUMPKIN", 5, 0, out var hPump5);
            Check("real TryPlant: Spikeweed + Pumpkin stack on land", okSpike && okPump5 && Cell(rt, 5, 0).Count == 2,
                $"spike={okSpike}/{hSpike} pumpkin={okPump5}/{hPump5}");

            // Water planting constraints.
            var okKelpWater = Use("TANGLE_KELP", 3, 2, out var hKelp3);
            var okPumpNoLily = Use("PUMPKIN", 3, 2, out var hBadPump);
            Check("water: Tangle Kelp plants directly on a pool square; Pumpkin over it without a Lily Pad rejected",
                okKelpWater && !okPumpNoLily && hBadPump == 0 && Cell(rt, 3, 2).Count == 1,
                $"kelp={okKelpWater} pumpNoLily={okPumpNoLily}");
            var okLilyAfterKelp = Use("LILY_PAD", 3, 2, out _);
            Check("water: Lily Pad cannot be added on a cell whose normal slot already holds Tangle Kelp (CanPlantAt 2808)",
                !okLilyAfterKelp && Cell(rt, 3, 2).Count == 1);
            var okLily5 = Use("LILY_PAD", 5, 2, out var hLily5);
            var okKelpOnLily = Use("TANGLE_KELP", 5, 2, out _);
            var okPumpOnLily = Use("PUMPKIN", 5, 2, out var hPumpLily);
            Check("water: Tangle Kelp rejected on a Lily Pad cell (same source branch); Pumpkin on that Lily Pad is accepted",
                okLily5 && !okKelpOnLily && okPumpOnLily && Cell(rt, 5, 2).Count == 2,
                $"lily={okLily5}/{hLily5} kelpOnLily={okKelpOnLily} pumpOnLily={okPumpOnLily}/{hPumpLily}");

            // Build the exact source stack LilyPad(under) + TangleKelp(normal) + Pumpkin at col4 row2 via
            // bridge spawn for the two unreachable-by-plant ordering steps, then real TryPlant the shell.
            var sx = (float)BoardGeometry.GridToPixelX(4);
            var sy = (float)BoardGeometry.GridToPixelY(4, 2, TerrainKind.Fog);
            var lilyh = bridge.Spawn(new ActorSpawnRequest("P_17", sx, sy, 2, true, false, string.Empty, Array.Empty<string>()));
            var kelph = bridge.Spawn(new ActorSpawnRequest("P_20", sx, sy, 2, true, false, string.Empty, Array.Empty<string>()));
            var okPumpWater = Use("PUMPKIN", 4, 2, out var hPumpWater);
            Check("water with Lily Pad: Pumpkin stacks on Tangle Kelp (CanPlantAt 2823-2829 exception)",
                okPumpWater && Cell(rt, 4, 2).Count == 3 && Cell(rt, 4, 2).Count(s => s.IsPumpkinPlant) == 1,
                $"pump={okPumpWater}/{hPumpWater} cell={string.Join(",", Cell(rt, 4, 2).Select(s => s.ActorId))}");

            // Deny: plain pumpkin on water without Lily Pad.
            var okPlainWaterPump = Use("PUMPKIN", 6, 2, out _);
            Check("water: plain Pumpkin without any Lily Pad rejected (NOT_ON_WATER)", !okPlainWaterPump && Cell(rt, 6, 2).Count == 0);

            await Frames(2);
            // ------------------------------------------------------------ presentation
            var wallActor = NodeFor(rt, hWall); var pumpActor = NodeFor(rt, hPump);
            var pea3Actor = NodeFor(rt, hPea3); var pump3Actor = NodeFor(rt, hPump3);
            if (wallActor?.Sprite is { } ws && pumpActor?.Sprite is { } ps && pea3Actor?.Sprite is { } p3s && pump3Actor?.Sprite is { } pp3s)
            {
                Check("Pumpkin presentation: Body 'Pumpkin' anim_idle, shadow node visible",
                    ps.BodyDefinition?.Name == "Pumpkin" && ps.Body?.CurrentAnimation?.Name == "anim_idle" && ShadowVisible(pumpActor) && ShadowVisible(wallActor),
                    $"body={ps.BodyDefinition?.Name} anim={ps.Body?.CurrentAnimation?.Name}");
                var overlay = ws.PumpkinBack;
                Check("inner Wall-nut draws the shell back group: overlay visible, anim_idle, before Body, only Pumpkin_back shown",
                    overlay is { Visible: true } && overlay.CurrentAnimation?.Name == "anim_idle" &&
                    overlay.GetIndex() < ws.Body!.GetIndex() && overlay.HiddenTracks.Contains("Pumpkin_front") && overlay.HiddenTracks.Contains("anim_idle") &&
                    !overlay.HiddenTracks.Contains("Pumpkin_back") &&
                    ps.Body!.HiddenTracks.Contains("Pumpkin_back"),
                    $"ov={(overlay is null ? "null" : overlay.Visible + "/" + overlay.CurrentAnimation?.Name)} idx={(overlay?.GetIndex())}<{ws.Body?.GetIndex()}");
                Check("overlay mirrors the shell body cursor/speed and the actor order is normal-before-pumpkin (CalcRenderOrder)",
                    overlay is not null && MathF.Abs(overlay.Cursor - ps.Body!.Cursor) < 0.001f &&
                    MathF.Abs(overlay.Speed - ps.Body.Speed) < 0.0001f &&
                    wallActor.GetIndex() < pumpActor.GetIndex() && pea3Actor.GetIndex() < pump3Actor.GetIndex() &&
                    wallActor.ZIndex == pumpActor.ZIndex && pea3Actor.ZIndex == pump3Actor.ZIndex,
                    $"wallIdx={wallActor.GetIndex()} pumpIdx={pumpActor.GetIndex()} peaIdx={pea3Actor.GetIndex()} pump3Idx={pump3Actor.GetIndex()} z={wallActor.ZIndex}/{pumpActor.ZIndex}");
            }
            else Check("presentation actor lookup", false, "missing actors");

            // Spare empty shell for health-stage art + empty-shell back-group check.
            var okEmpty = Use("PUMPKIN", 7, 0, out var hEmpty);
            await Frames(2);
            var emptyActor = NodeFor(rt, hEmpty);
            if (okEmpty && emptyActor?.Sprite is { } es && es.Body is { } eb)
            {
                Check("empty Pumpkin draws its own Pumpkin_back: Body does not hide it and no overlay exists",
                    !eb.HiddenTracks.Contains("Pumpkin_back") && es.PumpkinBack is null);
                Check("Pumpkin health-stage art: full HP → no override",
                    !eb.TrackImageOverrides.ContainsKey("Pumpkin_front"),
                    $"overrides=[{string.Join(",", eb.TrackImageOverrides.Keys)}]");
                combat.ApplyDamageToActor(hEmpty, 1334, DamageKind.Normal);
                await Frames(2);
                Check("health 2666 (== 4000*2/3) still has no override (< is strict)",
                    StateFor(rt, hEmpty)!.Health == 2666 && !eb.TrackImageOverrides.ContainsKey("Pumpkin_front"),
                    $"hp={StateFor(rt, hEmpty)!.Health}");
                combat.ApplyDamageToActor(hEmpty, 1, DamageKind.Normal);
                await Frames(2);
                Check("health 2665 → AnimatePumpkin DAMAGE1 override on Pumpkin_front",
                    StateFor(rt, hEmpty)!.Health == 2665 && eb.TrackImageOverrides.TryGetValue("Pumpkin_front", out var ov1) &&
                    ov1 == "IMAGE_REANIM_PUMPKIN_DAMAGE1", $"hp={StateFor(rt, hEmpty)!.Health} ov={eb.TrackImageOverrides.GetValueOrDefault("Pumpkin_front")}");
                await Shot("pumpkin_damage1");
                combat.ApplyDamageToActor(hEmpty, 1333, DamageKind.Normal);
                await Frames(2);
                Check("health 1332 (< 4000/3) → AnimatePumpkin DAMAGE3 override (DAMAGE2 asset is never selected)",
                    StateFor(rt, hEmpty)!.Health == 1332 && eb.TrackImageOverrides.TryGetValue("Pumpkin_front", out var ov3) &&
                    ov3 == "IMAGE_REANIM_PUMPKIN_DAMAGE3", $"hp={StateFor(rt, hEmpty)!.Health} ov={eb.TrackImageOverrides.GetValueOrDefault("Pumpkin_front")}");
                await Shot("pumpkin_damage3");
            }
            else Check("spare empty pumpkin planted", false, $"ok={okEmpty}");

            // ------------------------------------------------------------ target ordering (real actors)
            {
                var zt = bridge.Spawn(new ActorSpawnRequest("Z_01", 365f, 0f, 0, false, false, string.Empty, Array.Empty<string>()));
                var zs = StateFor(rt, zt.Id);
                Check("Chew query on real Tall-nut+Pumpkin cell returns the pumpkin (EATING order)",
                    zs is not null && bridge.TryGetPlantTarget(zs, out var chewT) && chewT.Handle == hPump4);
                Check("Vault query on the same cell returns the Tall-nut (ONLY_NORMAL_POSITION top filter)",
                    zs is not null && bridge.TryGetPlantTarget(zs, ZombiePlantAttackType.Vault, out var vaultT) && vaultT.Handle == hTall);
                if (zt.Id != 0) bridge.Remove(zt);
                rt.Step();
            }

            // ------------------------------------------------------------ presentation shots before shovel
            await Shot("pumpkin_stack_wall");

            // ------------------------------------------------------------ shovel tests
            // (a) Edge click on the col3 shell+Peashooter shell removes ONLY the shell.
            {
                var shellSnap = Snap(rt).First(s => s.Handle == hPump3);
                var center = new Vector2(shellSnap.X + 40f, shellSnap.Y + 40f);
                var edge = new Vector2(shellSnap.X + 70f, shellSnap.Y + 60f); // dist 36.06 ∈ [25,50], y>Y+25
                var centerTarget = rt.FindShovelTarget(center);
                var edgeTarget = rt.FindShovelTarget(edge);
                Check("shovel: centre of a filled pumpkin cell targets the normal Peashooter, rim targets the Pumpkin",
                    centerTarget?.Handle == hPea3 && edgeTarget?.Handle == hPump3,
                    $"center={(centerTarget?.ActorId)} edge={(edgeTarget?.ActorId)}");
                var sel = rt.SelectShovel(); var dug = rt.TryUseShovelAt(edge);
                Check("shovel rim: SelectShovel + TryUseShovelAt(edge) removes the shell, Peashooter survives",
                    sel && dug && Snap(rt).All(s => s.Handle != hPump3 || !s.IsAlive) &&
                    Snap(rt).Any(s => s.Handle == hPea3 && s.IsAlive),
                    $"sel={sel} dug={dug} " + string.Join(";", Cell(rt, 3, 0).Select(s => s.ActorId)));
                await Frames(2);
                var wall3Actor = NodeFor(rt, hPea3);
                Check("after shell removal the inner Peashooter overlay is hidden and its own Body is drawn",
                    wall3Actor?.Sprite?.PumpkinBack is { Visible: false } || wall3Actor?.Sprite?.PumpkinBack is null);
            }
            // (b) Centre dig on col1 Wall-nut shell removes the inner Wall-nut and leaves the shell.
            {
                var shellSnap = Snap(rt).First(s => s.Handle == hPump);
                var center = new Vector2(shellSnap.X + 40f, shellSnap.Y + 40f);
                var tgt = rt.FindShovelTarget(center);
                var sel = rt.SelectShovel(); var dug = rt.TryUseShovelAt(center);
                Check("shovel centre: digs the inner Wall-nut first, Pumpkin shell survives (DIGGING_ORDER has no pumpkin)",
                    tgt?.Handle == hWall && sel && dug && Snap(rt).Any(s => s.Handle == hPump && s.IsAlive) &&
                    Snap(rt).All(s => s.Handle != hWall || !s.IsAlive),
                    $"tgt={tgt?.ActorId} sel={sel} dug={dug}");
                await Frames(2);
                var shellActor = NodeFor(rt, hPump);
                Check("empty shell after centre dig shows both back+front in its own body again",
                    shellActor?.Sprite?.Body is { } sb && !sb.HiddenTracks.Contains("Pumpkin_back"),
                    $"hidden={shellActor?.Sprite?.Body?.HiddenTracks.Count}");
                var tgt2 = rt.FindShovelTarget(center);
                var sel2 = rt.SelectShovel(); var dug2 = rt.TryUseShovelAt(center);
                Check("with no inner normal, the centre click now targets and digs the empty shell",
                    tgt2?.Handle == hPump && sel2 && dug2 && Snap(rt).All(s => s.Handle != hPump || !s.IsAlive),
                    $"tgt2={tgt2?.ActorId} sel={sel2} dug={dug2}");
            }
            // (c) centre of a filled cell never hits the shell in SpecialPlantHitTest (minDist 25).
            {
                var shellSnap = Snap(rt).First(s => s.Handle == hPump4);
                var center = new Vector2(shellSnap.X + 40f, shellSnap.Y + 40f);
                var tgt = rt.FindShovelTarget(center);
                Check("shovel centre on Tall-nut+Pumpkin cell targets Tall-nut (not the shell)", tgt?.Handle == hTall,$"tgt={tgt?.ActorId}");
                // Don't dig Tall-nut here: leave the stack intact for the screenshot.
                rt.CancelBattleSelection(playDropSound: false);
            }
            // (d) empty shell over Lily Pad: the top-centre point (y <= mY+25) cannot dig the Lily Pad while a pumpkin exists.
            {
                var lilySnap = Snap(rt).First(s => s.Handle == hLily5);
                var px = lilySnap.X; var py = lilySnap.Y;
                var topPoint = new Vector2(px + 40f, py + 20f);
                var blocked = rt.FindShovelTarget(topPoint);
                // Now dig the empty shell at the centre, then the same point digs the Lily Pad.
                var center = new Vector2(px + 40f, py + 40f);
                var shellTgt = rt.FindShovelTarget(center);
                var sel = rt.SelectShovel(); var dug = rt.TryUseShovelAt(center);
                var afterShell = rt.FindShovelTarget(topPoint);
                Check("shovel: Lily Pad is not targetable while the empty Pumpkin exists (top point y<=mY+25), then becomes targetable",
                    blocked is null && shellTgt?.Handle == hPumpLily && sel && dug && afterShell?.Handle == hLily5,
                    $"blocked={blocked?.ActorId} shell={shellTgt?.ActorId} sel={sel} dug={dug} after={afterShell?.ActorId}");
            }

            await Shot("pumpkin_tallnut_stack");

            // ------------------------------------------------------------ real chew pipeline: 1000 bites
            var okWall1 = Use("WALL_NUT", 2, 1, out var hWallChew);
            var okPump6 = Use("PUMPKIN", 2, 1, out var hPumpChew);
            Check("real TryPlant: chew-pipeline Wall-nut + Pumpkin on row 1 col 2", okWall1 && okPump6 && Cell(rt, 2, 1).Count == 2);
            var wallChew = StateFor(rt, hWallChew); var pumpChew = StateFor(rt, hPumpChew);
            var zc = bridge.Spawn(new ActorSpawnRequest("Z_01", 215f, 0f, 1, true, false, string.Empty, Array.Empty<string>()));
            var zcs = StateFor(rt, zc.Id);
            Check("real Z_01 spawned just in front of the stacked cell (AI enabled)", zcs is { IsAlive: true, IsZombie: true } && zc.Id != 0,
                $"handle={zc.Id} x={zcs?.X} row={zcs?.Row}");
            var bites = new List<int>();
            var prevHp = pumpChew!.Health;
            var firstBiteTick = -1; var lastBiteTick = -1; var innerUntouched = true; var guardChew = 0;
            var startTick = rt.BattleTick;
            while (pumpChew.IsAlive && guardChew++ < 6000)
            {
                rt.Step();
                if (pumpChew.Health != prevHp)
                {
                    if (prevHp - pumpChew.Health != 4) Check("chew delta must be 4 HP", false, $"delta={prevHp - pumpChew.Health} tick={rt.BattleTick}");
                    if (lastBiteTick >= 0 && rt.BattleTick - lastBiteTick != 4)
                        Check("chew cadence must be 4 ticks", false, $"gap={rt.BattleTick - lastBiteTick} tick={rt.BattleTick}");
                    firstBiteTick = firstBiteTick < 0 ? rt.BattleTick : firstBiteTick;
                    lastBiteTick = rt.BattleTick;
                    bites.Add(rt.BattleTick);
                    prevHp = pumpChew.Health;
                }
                if (pumpChew.IsAlive && wallChew!.Health != 4000) innerUntouched = false;
            }
            Check("real shell chew: exactly 1000 bites of 4 HP every 4 ticks, 3996 ticks first→last, inner Wall-nut never damaged while shell alive",
                bites.Count == 1000 && pumpChew.Health == 0 && firstBiteTick > 0 && lastBiteTick - firstBiteTick == 3996 && innerUntouched &&
                wallChew is { Health: 4000 } && StartEndTicks(bites, out var gapsOk) && gapsOk,
                $"bites={bites.Count} hp={pumpChew.Health} first={firstBiteTick} last={lastBiteTick} wall={wallChew?.Health} steps={guardChew} start={startTick}");
            var afterSteps = 0;
            while (wallChew!.Health == 4000 && afterSteps++ < 100) rt.Step();
            Check("after shell death the Wall-nut is exposed and takes the next 4-HP bite",
                wallChew.Health == 3996 && !pumpChew.IsAlive, $"wall={wallChew.Health} afterSteps={afterSteps}");
            var digest = $"battleTick={rt.BattleTick} bites={bites.Count} first={firstBiteTick} last={lastBiteTick} wall={wallChew.Health} pumpHp={pumpChew.Health}";
            if (zc.Id != 0) bridge.Remove(zc);
            rt.Step();
            await Shot("pumpkin_shell_gone_wall_exposed");

            // ------------------------------------------------------------ explosion circle uses the per-plant rect
            {
                // col8 row0 (x=680): Peashooter then Pumpkin. A radius-10 circle at x+95,y+40 touches only the
                // pumpkin's [x,x+100] rect (default normal rect ends at x+70).
                var okInner = Use("PEASHOOTER", 8, 0, out var hPea8);
                var okShell = Use("PUMPKIN", 8, 0, out var hPump8);
                var shellSnap = Snap(rt).First(s => s.Handle == hPump8);
                var hits = host.KillAllPlantsInRadiusRequest(null!, shellSnap.X + 95f, shellSnap.Y + 40f, 10f);
                Check("KillAllPlantsInRadius circle uses Pumpkin GetPlantRect [mX,mX+100]: radius 10 at mX+95 hits only the shell",
                    okInner && okShell && hits == 1 && Snap(rt).All(s => s.Handle != hPump8 || !s.IsAlive) && Snap(rt).Any(s => s.Handle == hPea8 && s.IsAlive),
                    $"hits={hits}");
                rt.Step();
                // col7 row1 (land): Wall-nut + Pumpkin; circle centre hits both (separately) -> 2 hits, both dead.
                var okInner2 = Use("WALL_NUT", 7, 1, out var hWall7);
                var okShell2 = Use("PUMPKIN", 7, 1, out var hPump7);
                var shellSnap2 = Snap(rt).First(s => s.Handle == hPump7);
                var hits2 = host.KillAllPlantsInRadiusRequest(null!, shellSnap2.X + 40f, shellSnap2.Y + 40f, 20f);
                Check("KillAllPlantsInRadius hits shell and inner separately (2 hits, both dead; no HP transfer)",
                    okInner2 && okShell2 && hits2 == 2 && Snap(rt).All(s => (s.Handle != hPump7 && s.Handle != hWall7) || !s.IsAlive),
                    $"hits={hits2}");
                rt.Step();
            }

            // ------------------------------------------------------------ Spikeweed shell + attack
            {
                var spikeState = StateFor(rt, hSpike); var pump5State = StateFor(rt, hPump5);
                var zs = bridge.Spawn(new ActorSpawnRequest("Z_01", 445f, 0f, 0, true, false, string.Empty, Array.Empty<string>()));
                var z = StateFor(rt, zs.Id);
                var g = 0;
                while (z!.Phase == ActorPhase.Walking && g++ < 80) rt.Step();
                var targetOk = z.Phase == ActorPhase.Attacking && bridge.TryGetPlantTarget(z, out var t) && t.Handle == hPump5;
                Check("Spikeweed + Pumpkin: a real Z_01 attacks the cell and its CHEW target is the Pumpkin shell", targetOk,
                    $"phase={z.Phase} hp={pump5State!.Health}");
                var g2 = 0;
                while (z.Health == 270 && g2++ < 300) rt.Step();
                Check("Spikeweed keeps damaging the eater while the shell is being chewed (zombie HP < 270, spike HP 300)",
                    z.Health < 270 && spikeState!.Health == 300 && pump5State!.Health < 4000,
                    $"zHp={z.Health} spikeHp={spikeState?.Health} pumpHp={pump5State?.Health} g2={g2}");
                // Kill the shell: the spike must remain alive and unchewable.
                combat.ApplyDamageToActor(hPump5, 1_000_000, DamageKind.Normal);
                rt.Step();
                var g3 = 0;
                while (z.Phase == ActorPhase.Attacking && g3++ < 120) rt.Step();
                Check("after the shell dies the zombie stops eating: Spikeweed survives (not a chew target) and is not targeted",
                    spikeState!.IsAlive && spikeState.Health == 300 && z.Phase != ActorPhase.Attacking &&
                    !bridge.TryGetPlantTarget(z, out _), $"phase={z.Phase} spikeHp={spikeState.Health} g3={g3}");
                if (zs.Id != 0) bridge.Remove(zs);
                rt.Step();
            }

            await Frames(2);
            // Final layer/child-order assertion over every live plant actor in the scene.
            if (scene is not null)
            {
                var layer = typeof(LevelScene).GetField("_entityLayer", Flags)?.GetValue(scene) as Node2D;
                var kids = layer?.GetChildren().OfType<Actor>().Where(a => a.State.IsPlant && !a.State.IsPreview && a.State.IsAlive).ToList();
                var sortedOk = true;
                if (kids is not null && kids.Count > 1)
                {
                    for (var i = 1; i < kids.Count; i++)
                    {
                        var a = kids[i - 1]; var b = kids[i];
                        if (a.State.Row != b.State.Row) continue;
                        var ka = PlantStackRules.RenderOrderOffset(a.State.Definition, a.State.X);
                        var kb = PlantStackRules.RenderOrderOffset(b.State.Definition, b.State.X);
                        if (ka > kb) sortedOk = false;
                    }
                }
                Check("same-row plant actor child order is the source CalcRenderOrder offset*5-mX+800 (left/above normal/pumpkin/under)",
                    sortedOk, $"plants={kids?.Count}");
            }

            GD.Print($"R153 DIGEST tag={_tag} wide={_wide} {digest}");
            GD.Print($"R153 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
        }
        catch (Exception exception)
        {
            Check("probe exception", false, exception.ToString());
            GD.PrintErr(exception.ToString());
        }
        finally
        {
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

    private static bool StartEndTicks(List<int> bites, out bool gapsOk)
    {
        gapsOk = true;
        for (var i = 1; i < bites.Count; i++) if (bites[i] - bites[i - 1] != 4) gapsOk = false;
        return bites.Count == 1000;
    }
}
