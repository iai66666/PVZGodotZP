using System;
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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>r119 real-window/real-LevelRuntime probe for the global zombie Y anchor.
/// Source oracle: PvZ-Portable Zombie::GetPosYBasedOnRow and Board::GetPosYBasedOnRow.
/// Checks all 14 implemented zombie types across the target terrain, glyph anchors, world
/// shadows, ice overlays, pool waterline clip, charred/limb effects, mower squash and Zamboni.</summary>
public partial class R119ZombieRowYProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] All14 = { "Z_01","Z_02","Z_03","Z_04","Z_05","Z_06","Z_07","Z_08","Z_09","Z_10","Z_12","Z_13","Z_14","Z_15" };
    private string _outDir = "work/r119-probe";
    private string _tag = "run";
    private string _level = "3-1";
    private int _passed, _failed;
    private Image? _lastShot;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => $"({F(v.X)},{F(v.Y)})";
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R119 Y PASS " : "R119 Y FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

    /// <summary>Independent transcription of PvZ-Portable Zombie.cpp:8006-8030 / Board.cpp:8943-9001.</summary>
    private static float SourceZombieY(TerrainKind terrain, float posX, int row)
    {
        var sx = posX + 40f;
        float boardY = terrain == TerrainKind.Roof
            ? row * 85f + 80f - 10f + (sx < 440f ? (440f - sx) * 0.25f : 0f) // Board.cpp 1063-1071: roof rows are NORMAL, no high-ground -30
            : terrain is TerrainKind.Pool or TerrainKind.Fog ? row * 85f + 80f : row * 100f + 80f;
        return boardY - 30f;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--level=", StringComparison.Ordinal)) _level = arg[8..];
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, LevelDef level)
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

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        _lastShot = image;
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r119_" + _tag, level));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, _level);
        AddChild(scene);
        await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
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

    private static string ExpectedBaseDetail(TerrainKind terrain, int row)
    {
        var values = new List<string>();
        for (var r = 0; r < BoardGeometry.RowsFor(terrain); r++)
            values.Add($"r{r}:top={BoardGeometry.GridToPixelY(0, r, terrain)} zombieY={F(SourceZombieY(terrain, 600, r))}");
        return $"{terrain} rows={BoardGeometry.RowsFor(terrain)} " + string.Join(" ", values);
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == _level) ?? throw new Exception("missing level " + _level);
            var terrain = TerrainKind.Day;
            LevelPlan? probePlan = LevelInterpreter.Interpret(level.Definition, data);
            terrain = probePlan.Terrain;
            GD.Print($"R119 Y META level={_level} terrain={terrain} rows={BoardGeometry.RowsFor(terrain)} script={_tag}");
            GD.Print("R119 Y TABLE " + ExpectedBaseDetail(terrain, 0));
            // --- static source oracle table (all terrains; Fog is six rows in source)
            foreach (var (t, expectRows) in new[] { (TerrainKind.Day,5),(TerrainKind.Night,5),(TerrainKind.Pool,6),(TerrainKind.Fog,6),(TerrainKind.Roof,5) })
            {
                var ok = BoardGeometry.RowsFor(t) == expectRows;
                for (var row = 0; row < expectRows; row++)
                    foreach (var x in new[] { 0f, 100f, 260f, 399f, 400f, 500f, 780f })
                        ok &= MathF.Abs(BoardGeometry.GetZombiePosYBasedOnRow(x, row, t) - SourceZombieY(t, x, row)) < 0.001f;
                Check($"static source row formula {t} rows={expectRows}", ok, ExpectedBaseDetail(t, 0));
            }

            (scene, var rt) = await OpenBattle(level);
            if (rt is null) { Check($"LevelScene battle opened {_level}", false, "runtime null (route pending?)"); return; }
            Check($"battle reached {_level}", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Layout.Rows}");
            Check("parsed terrain matches requested target", rt.Plan.Terrain == terrain && rt.Layout.Rows == BoardGeometry.RowsFor(terrain), $"plan={rt.Plan.Terrain}");
            var kill = 0; while (rt.MowerPhaseFor(Math.Min(1, rt.Layout.Rows - 1)) != MowerPhase.Idle && kill++ < 3000) rt.Step();
            KillAllZombies(rt); if (rt.BattleTick > 0) rt.Step();
            var bridge = Bridge(rt);
            var shadowLayer = Fld<GroundShadowLayer>(bridge, "_groundShadows");
            if (terrain == TerrainKind.Roof)
            {
                var expectedIdleMowerY = BoardGeometry.GetPosYBasedOnRow(-160f + 40f, 2, terrain) + 23f;
                Check("roof idle mower mPosY stays initial sample from mPosX=-160 (403 at row2)", MathF.Abs(rt.MowerY(2) - expectedIdleMowerY) < 0.02f && MathF.Abs(expectedIdleMowerY - 403f) < 0.02f,
                    $"mowerX={F(rt.MowerX(2))} mowerY={F(rt.MowerY(2))} expectedInit={F(expectedIdleMowerY)} liveFormulaAtIdle={F(BoardGeometry.GetPosYBasedOnRow(rt.MowerX(2) + 40f, 2, terrain) + 23f)}");
            }
            var terrainName = terrain.ToString().ToLowerInvariant();
            var handles = new List<(string Id,long Handle,Actor Actor,ActorInstance State,float Expected)>();
            var rows = rt.Layout.Rows;
            // --- all 14 implemented zombies: spawn overwrites a stale y with source mPosY.
            for (var i = 0; i < All14.Length; i++)
            {
                var id = All14[i]; var row = i % rows; var lane = i / rows;
                var x = terrain == TerrainKind.Roof ? ((lane & 1) == 0 ? 260f + lane * 12f : 470f + lane * 15f) : 560f + lane * 86f;
                var staleY = BoardGeometry.GridToPixelY(0, row, terrain) - 40f; // old rowTop-40 callers
                var h = bridge.Spawn(new ActorSpawnRequest(id, x, staleY, row, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id); var st = actor?.State;
                if (actor is null || st is null) { Check($"spawn {id}", false, "no actor node"); continue; }
                var expected = SourceZombieY(terrain, st.X, row);
                handles.Add((id, h.Id, actor, st, expected));
                Check($"{terrain} {id} spawn State.Y=source mPosY row={row} x={F(st.X)}", MathF.Abs(st.Y - expected) < 0.01f,
                    $"Y={F(st.Y)} expected={F(expected)} oldRowTop-40={F(staleY)} actorPosY={F(actor.Position.Y)}");
                Check($"{terrain} {id} root Position copies State.Y", MathF.Abs(actor.Position.Y - st.Y) < 0.01f && MathF.Abs(st.Y - expected) < 0.01f, $"actorPos={V(actor.Position)} stateY={F(st.Y)}");
                var reanim = st.Definition.Reanim;
                var rootLocalY = (reanim?.OffsetY ?? 0f) + st.Definition.VisualRootOffsetY;
                if (reanim is not null) rootLocalY += 120f * (1f - reanim.ScaleY);
                var sprite = actor.Sprite;
                Check($"{terrain} {id} Sprite offset follows corrected root", sprite is not null && MathF.Abs(sprite.Position.Y - rootLocalY) < 0.05f,
                    $"spriteLocalY={F(sprite?.Position.Y ?? float.NaN)} expectedLocal={F(rootLocalY)} worldSpriteY={F(st.Y + rootLocalY)}");
                if (st.Definition.Shadow is { } shadow && string.Equals(shadow.Layer, "ground", StringComparison.OrdinalIgnoreCase))
                {
                    var items = shadowLayer.Source!();
                    // r122 Zombie::DrawShadow 9383-9384 uses aDrawPos.mBodyY=-mAltitude; Z_14's
                    // sliding leader spawns with altitude -10 so its shadow parameter is 10px lower.
                    var expShadowY = st.Y + st.Definition.VisualRootOffsetY + shadow.OffsetY - st.Altitude;
                    var expShadowX = st.Definition.GroundShadowWorldX(st.X, st.MindControlled);
                    var found = items.Any(it => it.Kind == GroundShadowKind.Zombie && it.Row == row && MathF.Abs(it.X - expShadowX) < 0.05f && MathF.Abs(it.Y - expShadowY) < 0.05f);
                    Check($"{terrain} {id} ground shadow world Y=mPosY+visualRoot+offset", found, $"shadowYExpected={F(expShadowY)} shadowX={F(expShadowX)} baselineShift={F(SourceZombieY(terrain, st.X, row) - (staleY))}");
                }
            }
            await Shot("all14_" + terrainName);
            // --- ice trap drawn by the actual actor; local and world Y follow mPosY.
            if (handles.FirstOrDefault(h => h.Id == "Z_01").Actor is ZombieActor iceActor)
            {
                var st = iceActor.State; var expectedAnchor = SourceZombieY(terrain, st.X, st.Row);
                st.IceTrapTicks = 500; iceActor.SyncVisualFrame(); await Frames(1);
                var back = iceActor.GetNodeOrNull<Sprite2D>("IceTrapBack"); var front = iceActor.GetNodeOrNull<Sprite2D>("IceTrapFront");
                var localExpected = 92f - st.Altitude;
                var worldExpected = iceActor.GlobalPosition.Y + localExpected;
                Check("ice trap overlay visible for frozen land zombie", iceActor.IceOverlayVisible && back is { Visible: true } && front is { Visible: true }, $"back={back?.Position} front={front?.Position}");
                Check("ice trap world Y=correct zombie mPosY+92-altitude", MathF.Abs(worldExpected - (expectedAnchor + localExpected)) < 0.02f && MathF.Abs(iceActor.GlobalPosition.Y - expectedAnchor) < 0.02f,
                    $"actorGlobalY={F(iceActor.GlobalPosition.Y)} local={F(localExpected)} worldY={F(worldExpected)} expectedAnchor={F(expectedAnchor)}");
                await Shot("ice_land_" + terrainName);
                st.IceTrapTicks = 0; iceActor.SyncVisualFrame();
            }
            // --- clear line-up then the terrain-specific live behavior.
            KillAllZombies(rt); rt.Step(); await Frames(1);
            Check("lineup cleared", Bridge(rt).OnBoardZombieCount == 0, $"aliveCount={Bridge(rt).OnBoardZombieCount}");

            if (terrain == TerrainKind.Pool)
            {
                var poolRow = 2; var sx = 520f; var stale = BoardGeometry.GridToPixelY(0, poolRow, terrain) - 40f;
                var h = bridge.Spawn(new ActorSpawnRequest("Z_01", sx, stale, poolRow, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id)!; var st = actor.State;
                for (var i = 0; i < 46; i++) { rt.Step(); if (i == 0 || i == 45) await Frames(1); }
                var expected = SourceZombieY(terrain, st.X, poolRow);
                Check("pool walker reached source pool depth with corrected mPosY", st.InPool && st.PoolHeight == PoolHeight.Normal && MathF.Abs(st.Altitude + 40f) < 0.01f && MathF.Abs(st.Y - expected) < 0.01f,
                    $"inPool={st.InPool} alt={F(st.Altitude)} stateY={F(st.Y)} expected={F(expected)} x={F(st.X)}");
                var body = actor.Sprite?.Body;
                var localClip = body?.ClipBottomLocal ?? float.NaN;
                var worldClip = body is not null && body.ClipBottomLocal is { } cb ? (body.GlobalTransform * new Vector2(0f, cb)).Y : float.NaN;
                Check("pool walking waterline clip local = 121-(-alt-7)", body is { ClipMaterialActive: true } && MathF.Abs(localClip - (121f - (-st.Altitude - 7f))) < 0.05f, $"clipLocal={F(localClip)} alt={F(st.Altitude)} worldClip={F(worldClip)}");
                Check("pool waterline world Y = mPosY+120 = rowTop+90 (was rowTop+80)", MathF.Abs(worldClip - (expected + 120f)) < 0.1f, $"worldClip={F(worldClip)} expected={F(expected + 120f)} spriteBodyGlobalY={F(body?.GlobalPosition.Y ?? float.NaN)}");
                await Shot("pool_zombie_walking_in_water");
                KillAllZombies(rt); rt.Step(); await Frames(1);
            }
            if (terrain == TerrainKind.Roof)
            {
                var row = 2; var h = bridge.Spawn(new ActorSpawnRequest("Z_01", 440f, BoardGeometry.GridToPixelY(0, row, terrain) - 40f, row, true, false, string.Empty, Array.Empty<string>()));
                var z = NodeFor(rt, h.Id)!; var st = z.State; var maxErr = 0f; var maxStep = 0f; var prevY = st.Y; var started = st.Y;
                for (var i = 0; i < 360; i++)
                {
                    rt.Step();
                    var desired = SourceZombieY(TerrainKind.Roof, st.X, row);
                    maxErr = MathF.Max(maxErr, MathF.Abs(st.Y - desired)); maxStep = MathF.Max(maxStep, MathF.Abs(st.Y - prevY)); prevY = st.Y;
                }
                Check("roof live walk samples X-slope: 360 ticks, max |Y-desired|<=1.001", st.X < 400f && maxErr <= 1.001f && maxStep <= 1.0002f,
                    $"x={F(st.X)} y={F(st.Y)} desired={F(SourceZombieY(TerrainKind.Roof, st.X,row))} startY={F(started)} maxErr={F(maxErr)} maxStep={F(maxStep)} xCrossed={st.X < 400f}");
                await Shot("roof_walker_on_slope");
                KillAllZombies(rt); rt.Step(); await Frames(1);
            }
            else
            {
                var row = Math.Min(2, rows - 1); var h = bridge.Spawn(new ActorSpawnRequest("Z_01", 520f, BoardGeometry.GridToPixelY(0, row, terrain) - 40f, row, true, false, string.Empty, Array.Empty<string>()));
                var z = NodeFor(rt, h.Id)!; var st = z.State; var exp = SourceZombieY(terrain, st.X, row); var ok = MathF.Abs(st.Y - exp) < 0.01f;
                for (var i = 0; i < 40; i++) { rt.Step(); ok &= MathF.Abs(st.Y - SourceZombieY(terrain, st.X, row)) < 0.01f; }
                Check($"{terrain} ordinary walker Y remains original mPosY across 40 ticks", ok, $"row={row} y={F(st.Y)} expected={F(SourceZombieY(terrain, st.X,row))} x={F(st.X)}");
                KillAllZombies(rt); rt.Step(); await Frames(1);
            }

            // --- mower squash on a land row (5-row Day row2, 6-row Pool land row4).
            if (terrain is TerrainKind.Day or TerrainKind.Pool)
            {
                var mrow = terrain == TerrainKind.Pool ? 4 : 2; var h = bridge.Spawn(new ActorSpawnRequest("Z_01", -10f, BoardGeometry.GridToPixelY(0, mrow, terrain) - 40f, mrow, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id)!; var st = actor.State; var expected = SourceZombieY(terrain, st.X, mrow);
                Check($"mower test zombie starts source mPosY {terrain} row={mrow}", MathF.Abs(st.Y - expected) < 0.01f, $"y={F(st.Y)} expected={F(expected)} x={F(st.X)}");
                rt.Step(); await Frames(1);
                var mowerY = rt.MowerY(mrow);
                Check($"mower X overlap triggers source MowDown (no Y-only/false hit) {terrain}", st.MowerSquashStarted && rt.MowerX(mrow) > -21f,
                    $"squash={st.MowerSquashStarted} mowerX={F(rt.MowerX(mrow))} zombieX={F(st.X)} zombieY={F(st.Y)} mowerY={F(mowerY)} rects=[mowerY {F(mowerY)}..{F(mowerY + 80)}] [zTop {F(st.Y - st.Altitude)}..{F(st.Y - st.Altitude + 115)}]");
                for (var i = 0; i < 14; i++) { rt.Step(); await Frames(1); }
                Check($"mower squash keeps corrected zombie mPosY and body root {terrain}", st.MowerSquashStarted && MathF.Abs(st.Y - expected) < 0.01f && MathF.Abs(actor.Position.Y - expected) < 0.01f,
                    $"tick={st.MowerSquashTicks} frame={F(st.MowerSquashFrame)} zombieY={F(st.Y)} actorPos={V(actor.Position)} mowerX={F(rt.MowerX(mrow))} mowerY={F(mowerY)}");
                await Shot("mower_squash_" + terrainName);
                var guard = 0; while (st.MowerSquashStarted && !st.RemoveRequested && guard++ < 90) { rt.Step(); await Frames(1); }
                Check($"mower squash completes and removes victim {terrain}", st.RemoveRequested && rt.MowerKills(mrow) >= 1, $"remove={st.RemoveRequested} kills={rt.MowerKills(mrow)} guard={guard}");
                await Frames(1); rt.Step(); await Frames(1);
            }
            // --- Zamboni hit by ordinary mower: Zombie::MowDown special branch (explosion, no squash overlay).
            if (terrain == TerrainKind.Day)
            {
                var mrow = 2; var h = bridge.Spawn(new ActorSpawnRequest("Z_13", -10f, BoardGeometry.GridToPixelY(0, mrow, terrain) - 40f, mrow, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id)!; var st = actor.State; var expected = SourceZombieY(terrain, st.X, mrow); var killsBefore = rt.MowerKills(mrow);
                rt.Step(); await Frames(1);
                Check("Zamboni ordinary-mower victim uses special explosion path, not LawnMowered squash", st.RemoveRequested && st.ImmediateBodyRemoval && !st.MowerSquashStarted && rt.MowerKills(mrow) == killsBefore + 1,
                    $"mowerKills={rt.MowerKills(mrow)} before={killsBefore} zamboniY={F(st.Y)} expected={F(expected)} mowerY+ etc explosion=(mPos+80, mPos+60)=({F(st.X+80)},{F(st.Y+60)})");
                Check("Zamboni anchor still source mPosY at mower hit", MathF.Abs(st.Y - expected) < 0.01f, $"stateY={F(st.Y)} expected={F(expected)}");
                await Frames(1); rt.Step(); await Frames(1);
            }
            // --- PoolCleaner idle anchor + adjacent zombie anchor on a 6-row board.
            if (terrain == TerrainKind.Pool)
            {
                var mrow = 2; var mowerX = rt.MowerX(mrow); var mowerY = rt.MowerY(mrow);
                var expectedMowerY = rowBoardTop(terrain, mrow) + 23f;
                var node = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes")[mrow];
                Check("PoolCleaner r118 anchor preserved on 6-row pool", rt.MowerIsPoolCleaner(mrow) && rt.MowerPoolHeight(mrow) == PoolMowerHeight.Land && MathF.Abs(node.Position.Y - (expectedMowerY + 11f)) < 0.05f,
                    $"mowerX={F(mowerX)} mowerMPosY={F(expectedMowerY)} nodePos={V(node.Position)} expectedY={F(expectedMowerY + 11f)}");
                var h = bridge.Spawn(new ActorSpawnRequest("Z_01", 76f, BoardGeometry.GridToPixelY(0, mrow, terrain) - 40f, mrow, true, false, string.Empty, Array.Empty<string>()));
                var st = NodeFor(rt, h.Id)!.State; await Frames(1);
                Check("pool row2 adjacent zombie state.Y=source mPosY (220), not rowTop-40(210) or rowTop(250)", MathF.Abs(st.Y - 220f) < 0.01f, $"stateY={F(st.Y)} poolCleanerNodeY={F(node.Position.Y)} zombieSpriteWorldY={F(st.Y + st.Definition.VisualRootOffsetY)}");
                await Shot("pool_cleaner_and_row2_zombie");
                KillAllZombies(rt); rt.Step(); await Frames(1);
            }
            // --- charred death uses same actor State.Y as anchor (+visual root + burn offset).
            {
                var row = Math.Min(2, rows - 1); var h = bridge.Spawn(new ActorSpawnRequest("Z_01", 520f, BoardGeometry.GridToPixelY(0, row, terrain) - 40f, row, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id) as ZombieActor; var st = actor!.State; var expectedAnchor = SourceZombieY(terrain, st.X, row);
                var burnDef = st.Definition.Burn ?? BurnDefinition.Default;
                var ok = ActorSimulation.ApplyDamage(st, 1800, DamageKind.Explosion, bridge, DamageFlags.Burn);
                actor.SyncVisualFrame(); await Frames(1);
                var corpse = actor.AshCorpse; var expectedY = expectedAnchor + st.Definition.VisualRootOffsetY + burnDef.OffsetY;
                Check($"charred corpse Y anchored to same mPosY {terrain}", ok && st.AshDeathStarted && corpse is not null && MathF.Abs(corpse.Position.Y - expectedY) < 0.05f,
                    $"stateY={F(st.Y)} alive={st.IsAlive} ashStarted={st.AshDeathStarted} corpseY={F(corpse?.Position.Y ?? float.NaN)} expected={F(expectedY)} visualRoot={F(st.Definition.VisualRootOffsetY)} burnOffset={F(burnDef.OffsetY)}");
                await Shot("charred_" + terrainName);
                await Frames(1); rt.Step(); await Frames(1);
            }
            // --- limb drop world origin follows State.Y after refresh; arm-only hit on a fresh zombie.
            {
                var row = Math.Min(1, rows - 1); var h = bridge.Spawn(new ActorSpawnRequest("Z_01", 520f, BoardGeometry.GridToPixelY(0, row, terrain) - 40f, row, true, false, string.Empty, Array.Empty<string>()));
                var actor = NodeFor(rt, h.Id) as ZombieActor; var st = actor!.State; var beforeY = st.Y;
                // Head threshold is <90 of270: put health at91, take2 -> critical DropHead while alive.
                bridge.ApplyDamageToActor(h.Id, 179, DamageKind.Normal); // 270 -> 91, above head threshold
                bridge.ApplyDamageToActor(h.Id, 2, DamageKind.Normal); // 91 -> 89, drops head while alive
                actor.SyncVisualFrame(); await Frames(1);
                var limb = actor.LimbParticles.FirstOrDefault();
                var offsetFromState = limb is null ? float.NaN : limb.Position.Y - st.Y;
                var ok = st.HeadDropped && st.IsAlive && limb is not null && st.Y == beforeY && offsetFromState > 0f && offsetFromState < 200f;
                Check($"head-drop limb world origin is attached to corrected State.Y {terrain}", ok, $"stateY={F(st.Y)} limbPosY={F(limb?.Position.Y ?? float.NaN)} offsetFromState={F(offsetFromState)} limbCount={actor.LimbParticles.Count}");
                await Shot("limb_head_" + terrainName);
                KillAllZombies(rt); rt.Step(); await Frames(1);
            }
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString().Replace("\n", " | "));
        }
        finally
        {
            GD.Print($"R119 Y SUMMARY level={_level} tag={_tag} pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 2);
        }
    }

    private static float rowBoardTop(TerrainKind terrain, int row) =>
        terrain == TerrainKind.Roof ? row * 85f + 70f : terrain is TerrainKind.Pool or TerrainKind.Fog ? row * 85f + 80f : row * 100f + 80f;
}
