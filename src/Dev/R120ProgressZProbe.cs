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

namespace PVZGodotZP.Dev;

/// <summary>
/// r120 real-window probe for the user-reported HUD layer defect:
/// "the bottom-right level progress bar and level text are below the zombies".
/// One authoritative UI-top band (LevelLayerZ.TopUi = HighestBoardZ + 2) must sit above every
/// board row layer (6-row pool: row 5 + offset 8) and above every zombie-attached/particle layer.
/// Captures the real viewport PNG while a conehead passes over the flag meter + level text and
/// audits every pixel of the bottom-right HUD rectangle: HUD-only, HUD hidden, zombie hidden.
/// Engine.TimeScale=0, explicit rt.Step(): deterministic, real window only.
/// </summary>
public partial class R120ProgressZProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly JsonSerializerOptions JsonOpts = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // content-local HUD draw space (before the right-anchored +WsOffsetX transform).
    private const float RoiX0 = 500f, RoiX1 = 772f, RoiY0 = 566f, RoiY1 = 600f;
    private const float LabelX1 = 600f;

    private string _outDir = "work/r120-probe";
    private string _tag = "run";
    private string _levelId = "3-1";
    private string _locale = "zh-Hans";
    private bool _expectWide;
    private bool _expectHd;
    private int _passed, _failed;
    private string _obsPath = string.Empty;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => "(" + F(v.X) + "," + F(v.Y) + ")";

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R120 PASS " : "R120 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static object? Prop(object? o, string name) => o?.GetType().GetProperty(name, Flags)?.GetValue(o);
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static object? Call(object o, string name, params object?[] args) =>
        (o.GetType().GetMethod(name, Flags) ?? throw new Exception("missing method " + name)).Invoke(o, args);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static CanvasItem? Layer(LevelScene s, string field) => s.GetType().GetField(field, Flags)?.GetValue(s) as CanvasItem;

    private void Observe(Dictionary<string, object?> record) =>
        File.AppendAllText(_obsPath, JsonSerializer.Serialize(record, JsonOpts) + "\n");

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--level=", StringComparison.Ordinal)) _levelId = arg[8..];
            else if (arg.StartsWith("--expect-locale=", StringComparison.Ordinal)) _locale = arg[16..];
            else if (arg.StartsWith("--expect-wide=", StringComparison.Ordinal)) _expectWide = arg[14..] == "true";
            else if (arg.StartsWith("--expect-hd=", StringComparison.Ordinal)) _expectHd = arg[12..] == "true";
        }
        _outDir = Path.GetFullPath(_outDir);
        _obsPath = Path.Combine(_outDir, _tag + "_observations.jsonl");
        _ = RunAsync();
    }

    // ---------------------------------------------------------------- effective z
    /// <summary>Same accumulation Godot uses for CanvasItem.ZIndex with ZAsRelative (default true).</summary>
    private static int EffZ(CanvasItem item)
    {
        var z = 0;
        CanvasItem? cur = item;
        while (cur != null)
        {
            z += cur.ZIndex;
            if (!cur.ZAsRelative) break;
            cur = cur.GetParent() as CanvasItem;
        }
        return z;
    }

    private static void Collect(Node node, List<CanvasItem> into)
    {
        if (node is CanvasItem ci) into.Add(ci);
        foreach (var child in node.GetChildren()) Collect(child, into);
    }

    private static bool InSubtree(Node node, Node ancestor)
    {
        for (Node? cur = node; cur != null; cur = cur.GetParent())
            if (ReferenceEquals(cur, ancestor)) return true;
        return false;
    }

    private static (int Z, string Name) BoardMaxObserved(LevelScene scene)
    {
        var items = new List<CanvasItem>();
        foreach (var field in new[] { "_entityRoot", "_mowerLayer", "_decorLayer", "_stageLayer", "_mowerShadowLayer", "_sodRollLayer", "_sodParticles" })
            if (Layer(scene, field) is { } root) Collect(root, items);
        var entityRoot = Layer(scene, "_entityRoot") as Node;
        var punctuation = entityRoot?.GetNodeOrNull<Node>("PunctuationLayer");
        var best = int.MinValue;
        var name = string.Empty;
        foreach (var it in items)
        {
            if (punctuation != null && InSubtree(it, punctuation)) continue; // suns/coins: user rule above the seed bank
            var z = EffZ(it);
            if (z > best) { best = z; name = it.Name.ToString(); }
        }
        return (best, name);
    }

    private static List<string> ZombieNodes(LevelRuntime rt)
    {
        var result = new List<string>();
        var dict = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (DictionaryEntry entry in dict)
        {
            if (entry.Value is not Actor actor || !actor.State.IsZombie) continue;
            var list = new List<CanvasItem>();
            Collect(actor, list);
            var max = list.Count == 0 ? actor.ZIndex : list.Max(EffZ);
            result.Add(actor.State.ActorId.Value + "@row" + actor.State.Row + ":eff=" + max + ",root=" + actor.ZIndex + ",x=" + F(actor.State.X));
        }
        return result;
    }

    private static int MaxZombieObserved(LevelRuntime rt, out string maxNode)
    {
        var best = int.MinValue;
        maxNode = string.Empty;
        var dict = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (DictionaryEntry entry in dict)
        {
            if (entry.Value is not Actor actor || !actor.State.IsZombie) continue;
            var list = new List<CanvasItem>();
            Collect(actor, list);
            foreach (var ci in list)
            {
                var z = EffZ(ci);
                if (z > best) { best = z; maxNode = actor.State.ActorId.Value + "/" + ci.Name; }
            }
        }
        return best == int.MinValue ? 0 : best;
    }

    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (DictionaryEntry entry in dict)
            if (entry.Value is Actor a && a.State.Handle == handle) return a;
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

    // ---------------------------------------------------------------- capture
    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
        var file = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(file);
        Check("capture " + name, err == Error.Ok && File.Exists(file), "file=" + Path.GetFileName(file) + " size=" + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private static bool Same(Color a, Color b) =>
        a.R8 == b.R8 && a.G8 == b.G8 && a.B8 == b.B8 && a.A8 == b.A8;

    private static bool Gold(Color c) => c.R8 >= 150 && c.G8 >= 110 && c.B8 <= 130 && c.R8 - c.B8 >= 50;

    // Owned/Kept/OpaqueOverwritten/HiddenByBoard are measured against the NO-ZOMBIE full frame:
    // a pixel is HUD-owned when HUD-only == full-no-zombie (the HUD is opaque above the board there).
    private readonly record struct Audit(int HudDrawn, int Owned, int Kept, int OpaqueOverwritten, int HiddenByBoard,
        int ZombieBoardDelta, int ZombieUnderHud, int RepeatDiff, int GoldHud, int GoldFull);

    private static Audit AuditHud(Image f, Image b, Image h, Image f0, Image b0, Image fRep, int x0, int y0, int x1, int y1)
    {
        var clear = h.GetPixel(0, 0);
        int hud = 0, owned = 0, kept = 0, over = 0, hidden = 0, zd = 0, zu = 0, rep = 0, gh = 0, gf = 0;
        for (var y = Math.Max(0, y0); y <= Math.Min(f.GetHeight() - 1, y1); y++)
        for (var x = Math.Max(0, x0); x <= Math.Min(f.GetWidth() - 1, x1); x++)
        {
            var pf = f.GetPixel(x, y); var pb = b.GetPixel(x, y); var ph = h.GetPixel(x, y);
            var pf0 = f0.GetPixel(x, y); var pb0 = b0.GetPixel(x, y); var pr = fRep.GetPixel(x, y);
            if (!Same(pf, pr)) rep++;
            var hDrawn = !Same(ph, clear);
            if (hDrawn)
            {
                hud++;
                if (Gold(ph)) gh++;
            }
            var ownedHere = hDrawn && Same(pf0, ph); // HUD is opaque over the board in the no-zombie frame
            if (ownedHere)
            {
                owned++;
                if (Same(pf, ph) && Same(pf, pf0)) kept++; else over++;
                if (Same(pf, pb)) hidden++;
            }
            var bDiffB0 = !Same(pb, pb0);
            if (bDiffB0) zd++;
            if (bDiffB0 && ownedHere) zu++;
            if (Gold(pf)) gf++;
        }
        return new Audit(hud, owned, kept, over, hidden, zd, zu, rep, gh, gf);
    }

    // ---------------------------------------------------------------- level lifecycle
    private string WriteProfile(string name, string language, LevelDef level)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = language, ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<LevelScene> OpenLevel(LevelDef level)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r120_" + _tag, _locale, level));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", _levelId);
        SetFld(scene, "_seed", 120120u);
        AddChild(scene);
        await Frames(4);
        return scene;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<bool> ReachBattle(LevelScene scene, LevelRuntime rt, LevelDef level)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            var pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        await Frames(2);
        return rt.Phase == LevelPhase.Battle;
    }

    // ---------------------------------------------------------------- layer audit
    private void CheckLayerStack(LevelScene scene, string context)
    {
        var hud = Layer(scene, "_hudLayer");
        var wave = Layer(scene, "_waveWarningLayer");
        var tooltip = Layer(scene, "_tooltipLayer");
        var daveBubble = Layer(scene, "_daveLayer");
        var daveActor = Layer(scene, "_daveActorLayer");
        var overlay = Layer(scene, "_overlayLayer");
        var entityRoot = Layer(scene, "_entityRoot");
        var punctuation = entityRoot?.GetNodeOrNull<Node>("PunctuationLayer") as CanvasItem;
        var entityLayer = Layer(scene, "_entityLayer");
        var mowerLayer = Layer(scene, "_mowerLayer");
        var plantPreview = Layer(scene, "_plantPreviewLayer");
        var plantCursor = Layer(scene, "_plantCursorLayer");
        var hammerCursor = Layer(scene, "_hammerCursorLayer");

        Check(context + ": LevelLayerZ is derived from the highest board band (EntityRoot + (MaxRows-1)*RowStride + HighestRowOffset)",
            LevelLayerZ.RowStride == RowBandZ.Stride && LevelLayerZ.EntityRoot == 5 && BoardGeometry.MaxRows == 6 &&
            LevelLayerZ.HighestBoardZ == LevelLayerZ.EntityRoot + (BoardGeometry.MaxRows - 1) * LevelLayerZ.RowStride + LevelLayerZ.HighestRowOffset &&
            LevelLayerZ.HighestBoardZ == 590 && LevelLayerZ.TopParticle == 591 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle && LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == 594 && LevelLayerZ.TopUi == 595,
            "rowStride=" + LevelLayerZ.RowStride + " root=" + LevelLayerZ.EntityRoot + " topRow=" + LevelLayerZ.TopRow +
            " offset=" + LevelLayerZ.HighestRowOffset + " boardTop=" + LevelLayerZ.HighestBoardZ +
            " preview=" + LevelLayerZ.CursorPreview + " topUi=" + LevelLayerZ.TopUi);
        Check(context + ": R17 seam HighestBoard < TopParticle=CursorPreview < Fog/Storm < AboveFog < TopUi (R16-V02 + R17-M02)",
            LevelLayerZ.TopParticle == LevelLayerZ.HighestBoardZ + 1 && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle &&
            LevelLayerZ.Fog > LevelLayerZ.TopParticle && LevelLayerZ.AboveFog == LevelLayerZ.Fog + 1 &&
            LevelLayerZ.TopUi == LevelLayerZ.AboveFog + 1 && LevelLayerZ.TopUi > LevelLayerZ.HighestBoardZ,
            "boardTop=" + LevelLayerZ.HighestBoardZ + " topParticle=" + LevelLayerZ.TopParticle + " preview=" + LevelLayerZ.CursorPreview + " fog=" + LevelLayerZ.Fog + " topUi=" + LevelLayerZ.TopUi);

        if (hud == null || wave == null || tooltip == null || overlay == null || entityRoot == null || punctuation == null || entityLayer == null || mowerLayer == null || plantPreview == null)
        {
            Check(context + ": required layer nodes exist", false);
            return;
        }
        Check(context + ": HudLayer is on the TopUi band (level label + flag meter draw here)",
            EffZ(hud) == LevelLayerZ.Hud && EffZ(hud) == LevelLayerZ.TopUi && hud.Name == "HudLayer",
            "hudEff=" + EffZ(hud) + " raw=" + hud.ZIndex + " expected=" + LevelLayerZ.Hud);
        Check(context + ": HudLayer effective z > the highest POSSIBLE board z (row 5 + offset 8)",
            EffZ(hud) > LevelLayerZ.HighestBoardZ, "hudEff=" + EffZ(hud) + " highestBoardZ=" + LevelLayerZ.HighestBoardZ);
        Check(context + ": wave warning layer shares the HUD band and is the later HUD sibling",
            EffZ(wave) == LevelLayerZ.WaveWarning && EffZ(wave) == EffZ(hud) &&
            wave.GetParent() == hud.GetParent() && wave.GetIndex() > hud.GetIndex(),
            "waveEff=" + EffZ(wave) + " hudEff=" + EffZ(hud) + " index=" + wave.GetIndex() + "/" + hud.GetIndex());

        var named = new (string Name, CanvasItem? Node, int Expected)[]
        {
            ("HudLayer", hud, LevelLayerZ.Hud), ("WaveWarningLayer", wave, LevelLayerZ.WaveWarning),
            ("PunctuationLayer", punctuation, LevelLayerZ.TopUi + 7), ("TooltipLayer", tooltip, LevelLayerZ.Tooltip),
            ("DaveBubbleLayer", daveBubble, LevelLayerZ.Dave), ("DaveActorLayer", daveActor, LevelLayerZ.Dave),
            ("OverlayLayer", overlay, LevelLayerZ.Overlay), ("AwardRaysLayer", Layer(scene, "_awardRaysLayer"), LevelLayerZ.AwardRays),
            ("AwardLayer", Layer(scene, "_awardLayer"), LevelLayerZ.Award), ("AwardStarsLayer", Layer(scene, "_awardStarsLayer"), LevelLayerZ.AwardStars),
            ("AwardFadeLayer", Layer(scene, "_awardFadeLayer"), LevelLayerZ.AwardFade), ("FinalWaveBanner", Layer(scene, "_finalWaveBanner"), LevelLayerZ.FinalWaveBanner),
            ("AwardScreenLayer", Layer(scene, "_awardScreenLayer"), LevelLayerZ.AwardScreen), ("AwardScreenPlantLayer", Layer(scene, "_awardScreenPlantLayer"), LevelLayerZ.AwardScreenPlant),
            ("AwardButtonGlowLayer", Layer(scene, "_awardButtonGlowLayer"), LevelLayerZ.AwardButtonGlow),
            ("PlantCursorLayer", plantCursor, LevelLayerZ.PlantCursor),
            ("WhackPowParticles", Layer(scene, "_whackPowLayer"), LevelLayerZ.WhackPow),
            ("AwardScreenFadeLayer", Layer(scene, "_awardScreenFadeLayer"), LevelLayerZ.AwardScreenFade),
            ("CutsceneDarkLayer", Layer(scene, "_cutsceneDarkLayer"), LevelLayerZ.CutsceneDark),
            ("ZombiesWonLayer", Layer(scene, "_zombiesWonLayer"), LevelLayerZ.ZombiesWon),
            ("GameOverLayer", Layer(scene, "_gameOverLayer"), LevelLayerZ.GameOver),
            ("ExplosionFlashLayer", Layer(scene, "_explosionFlashLayer"), LevelLayerZ.ExplosionFlash),
            ("PauseLayer", Layer(scene, "_pauseLayer"), LevelLayerZ.Pause),
            ("PauseZombieLayer", Layer(scene, "_pauseZombieLayer"), LevelLayerZ.PauseZombie),
            ("PauseTextLayer", Layer(scene, "_pauseTextLayer"), LevelLayerZ.PauseText),
            ("PlantPreviewLayer", plantPreview, LevelLayerZ.CursorPreview),
        };
        var allMatch = true;
        var parts = new List<string>();
        foreach (var e in named)
        {
            if (e.Node == null) { parts.Add(e.Name + "=null"); allMatch = false; continue; }
            var z = EffZ(e.Node);
            parts.Add(e.Name + "=" + z + "/" + e.Expected);
            if (z != e.Expected) allMatch = false;
        }
        Check(context + ": all UI-top/above-UI/screen-fade/preview layers use derived LevelLayerZ values (not ad-hoc offsets)",
            allMatch && (hammerCursor == null || EffZ(hammerCursor) == LevelLayerZ.HammerCursor), string.Join(" ", parts) + " HammerCursorLayer=" + (hammerCursor == null ? "whack-only/null" : EffZ(hammerCursor).ToString()));

        var punct = EffZ(punctuation);
        var ordered = EffZ(hud) < punct && punct < EffZ(tooltip) && EffZ(tooltip) < EffZ(daveBubble!) &&
                      EffZ(daveBubble!) == EffZ(daveActor!) && EffZ(daveBubble!) < EffZ(overlay) &&
                      EffZ(overlay) < EffZ(Layer(scene, "_awardRaysLayer")!) && EffZ(Layer(scene, "_awardLayer")!) < EffZ(Layer(scene, "_awardStarsLayer")!) &&
                      EffZ(Layer(scene, "_awardStarsLayer")!) <= EffZ(Layer(scene, "_awardScreenLayer")!) &&
                      EffZ(Layer(scene, "_awardScreenLayer")!) < EffZ(Layer(scene, "_pauseLayer")!) &&
                      EffZ(Layer(scene, "_pauseLayer")!) < EffZ(Layer(scene, "_pauseZombieLayer")!) &&
                      EffZ(Layer(scene, "_pauseZombieLayer")!) < EffZ(Layer(scene, "_pauseTextLayer")!);
        Check(context + ": preserved UI order HUD < suns/coins < tooltip < Dave < overlay < award < pause", ordered,
            "hud=" + EffZ(hud) + " punctuation=" + punct + " tooltip=" + EffZ(tooltip) + " dave=" + EffZ(daveBubble!) +
            " overlay=" + EffZ(overlay) + " awardStars=" + EffZ(Layer(scene, "_awardStarsLayer")!) +
            " awardScreen=" + EffZ(Layer(scene, "_awardScreenLayer")!) + " pause=" + EffZ(Layer(scene, "_pauseLayer")!) +
            " pauseText=" + EffZ(Layer(scene, "_pauseTextLayer")!));

        var boardMax = BoardMaxObserved(scene);
        Check(context + ": every observed board-scope/TOP-particle node is inside the derived HighestBoardZ..TopParticle band (590..591)",
            boardMax.Z <= LevelLayerZ.TopParticle, "boardMax=" + boardMax.Z + " node=" + boardMax.Name + " highestBoardZ=" + LevelLayerZ.HighestBoardZ + " topParticle=" + LevelLayerZ.TopParticle);
        Check(context + ": HudLayer is above EVERY observed board-scope node (actors, mowers, particles, previews)",
            EffZ(hud) > boardMax.Z, "hudEff=" + EffZ(hud) + " boardMax=" + boardMax.Z + " node=" + boardMax.Name);
        Check(context + ": EntityRoot/MowerLayer/PlantPreviewLayer root z stayed at the unchanged band bases",
            entityRoot.ZIndex == 5 && mowerLayer.ZIndex == 5 && plantPreview.ZIndex == LevelLayerZ.CursorPreview,
            "entityRoot=" + entityRoot.ZIndex + " mowerLayer=" + mowerLayer.ZIndex + " preview=" + plantPreview.ZIndex);
        var mowerOk = mowerLayer.ZIndex == 5;
        var mowerDetail = new List<string>();
        if (typeof(LevelScene).GetField("_mowerNodes", Flags)?.GetValue(scene) is IDictionary mowerNodes)
        {
            foreach (DictionaryEntry me in mowerNodes)
            {
                if (me.Value is not CanvasItem mn) continue;
                var mowerRow = (int)me.Key;
                mowerDetail.Add("r" + mowerRow + "=" + EffZ(mn));
                if (EffZ(mn) != 5 + RowBandZ.Mower(mowerRow) || mn.ZIndex != RowBandZ.Mower(mowerRow) || mn.GetParent() != mowerLayer || EffZ(mn) >= EffZ(hud)) mowerOk = false;
            }
        }
        Check(context + ": mower band uses RowBandZ.Mower(row) (MowerLayer 5 + row*100+60; row-5 mower 565 < HUD 594)",
            mowerOk && mowerDetail.Count == Runtime(scene).Layout.Rows,
            "mowerEff=[" + string.Join(",", mowerDetail) + "] mowerLayer=" + mowerLayer.ZIndex + " hudEff=" + EffZ(hud));

        Observe(new Dictionary<string, object?>
        {
            ["kind"] = "layers", ["context"] = context, ["level"] = _levelId, ["tag"] = _tag,
            ["hudEff"] = EffZ(hud), ["waveEff"] = EffZ(wave), ["punctuationEff"] = punct,
            ["tooltipEff"] = EffZ(tooltip), ["daveEff"] = EffZ(daveBubble!), ["overlayEff"] = EffZ(overlay),
            ["pauseEff"] = EffZ(Layer(scene, "_pauseLayer")!), ["pauseTextEff"] = EffZ(Layer(scene, "_pauseTextLayer")!),
            ["boardMax"] = boardMax.Z, ["boardMaxNode"] = boardMax.Name, ["highestBoardZ"] = LevelLayerZ.HighestBoardZ,
            ["topUi"] = LevelLayerZ.TopUi, ["allMatch"] = allMatch,
        });
    }

    private (int X0, int Y0, int X1, int Y1) RoiPixels(Image img, LevelScene scene, float x0, float y0, float x1, float y1)
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var sx = img.GetWidth() / visible.X;
        var sy = img.GetHeight() / visible.Y;
        var half = (float)(Prop(scene, "WsOffsetX") ?? 0f);
        var px0 = (int)MathF.Ceiling((scene.Position.X + x0 + half) * sx);
        var px1 = (int)MathF.Floor((scene.Position.X + x1 + half) * sx) - 1;
        var py0 = (int)MathF.Ceiling((scene.Position.Y + y0) * sy);
        var py1 = (int)MathF.Floor((scene.Position.Y + y1) * sy) - 1;
        return (Math.Clamp(px0, 0, img.GetWidth() - 1), Math.Clamp(py0, 0, img.GetHeight() - 1),
            Math.Clamp(px1, 0, img.GetWidth() - 1), Math.Clamp(py1, 0, img.GetHeight() - 1));
    }

    private void AuditAndObserve(string name, LevelScene scene, Image f, Image frep, Image f0, Image b, Image b0, Image h, float x0, float x1)
    {
        var full = RoiPixels(f, scene, x0, RoiY0, x1, RoiY1);
        var a = AuditHud(f, b, h, f0, b0, frep, full.X0, full.Y0, full.X1, full.Y1);
        Check(name + ": real zombie visibly occupies the HUD rectangle when HUD is hidden (board-only delta > 300)",
            a.ZombieBoardDelta > 300 && a.ZombieUnderHud > 100,
            "zombieBoardDelta=" + a.ZombieBoardDelta + " zombieUnderOpaqueHud=" + a.ZombieUnderHud + " roiPx=[" + full.X1 + "," + full.Y1 + "]");
        Check(name + ": HUD was really drawn there and owns opaque pixels above the no-zombie board",
            a.HudDrawn > 400 && a.Owned > 200, "hudDrawn=" + a.HudDrawn + " owned=" + a.Owned);
        Check(name + ": NO HUD-owned pixel is overwritten by the zombie (with-zombie full == no-zombie full at every one)",
            a.Kept == a.Owned && a.OpaqueOverwritten == 0,
            "owned=" + a.Owned + " kept=" + a.Kept + " overwritten=" + a.OpaqueOverwritten + " zombieUnderHud=" + a.ZombieUnderHud + " repeatDiff=" + a.RepeatDiff);
        // hiddenByBoard is diagnostic only: a HUD pixel that happens to equal the board pixel below it
        // (e.g. both pure black) is not an occlusion. Occlusion is caught by kept==owned above.
        Check(name + ": full capture is stable between repeated frames (no unrelated animation noise)",
            a.RepeatDiff == 0, "repeatDiff=" + a.RepeatDiff);
        Observe(new Dictionary<string, object?>
        {
            ["kind"] = "audit", ["name"] = name, ["level"] = _levelId, ["tag"] = _tag, ["wide"] = _expectWide, ["hd"] = _expectHd,
            ["label"] = name, ["roiPx"] = new[] { full.X0, full.Y0, full.X1, full.Y1 }, ["roiContent"] = new[] { x0, RoiY0, x1, RoiY1 },
            ["hudDrawn"] = a.HudDrawn, ["owned"] = a.Owned, ["kept"] = a.Kept, ["opaqueOverwritten"] = a.OpaqueOverwritten,
            ["hiddenByBoard"] = a.HiddenByBoard, ["zombieBoardDelta"] = a.ZombieBoardDelta, ["zombieUnderHud"] = a.ZombieUnderHud,
            ["repeatDiff"] = a.RepeatDiff, ["goldHud"] = a.GoldHud, ["goldFull"] = a.GoldFull,
        });
        GD.Print("R120 AUDIT tag=" + _tag + " name=" + name + " hudDrawn=" + a.HudDrawn + " owned=" + a.Owned + " kept=" + a.Kept +
                 " overwritten=" + a.OpaqueOverwritten + " hiddenByBoard=" + a.HiddenByBoard +
                 " zombieBoardDelta=" + a.ZombieBoardDelta + " zombieUnderHud=" + a.ZombieUnderHud +
                 " repeatDiff=" + a.RepeatDiff + " goldHud=" + a.GoldHud + " goldFull=" + a.GoldFull +
                 " roiPx=[" + full.X0 + "," + full.Y0 + "," + full.X1 + "," + full.Y1 + "]");
    }

    // ---------------------------------------------------------------- scenario
    private async Task RunLevelAsync()
    {
        LevelScene? scene = null;
        try
        {
            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == _levelId) ?? throw new Exception("missing level " + _levelId);
            scene = await OpenLevel(level);
            var rt = Runtime(scene);
            var opened = await ReachBattle(scene, rt, level);
            Check("reaches real Battle " + _levelId, opened, "phase=" + rt.Phase + " rows=" + rt.Layout.Rows + " terrain=" + rt.Plan.Terrain);
            if (!opened) return;
            Check(_levelId + ": PlayableRows=6 (six-row pool board)", rt.Layout.Rows == 6, "rows=" + rt.Layout.Rows);
            var guard = 0;
            while (rt.MowerPhaseFor(Math.Min(1, rt.Layout.Rows - 1)) != MowerPhase.Idle && guard++ < 3000) rt.Step();
            KillAllZombies(rt);
            guard = 0;
            while (rt.Phase == LevelPhase.Battle && (rt.ProgressMeterWidth == 0 || rt.WaveIndex == 0) && guard++ < 200000)
            {
                if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
                rt.Step();
            }
            Check(_levelId + ": first wave spawned -> native flag meter width > 0 while in Battle",
                rt.Phase == LevelPhase.Battle && rt.WaveIndex >= 1 && rt.ProgressMeterWidth > 0,
                "phase=" + rt.Phase + " wave=" + rt.WaveIndex + "/" + rt.WaveCount + " meterWidth=" + rt.ProgressMeterWidth + " battleTick=" + rt.BattleTick);
            KillAllZombies(rt);
            for (var i = 0; i < 3 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
            rt.ClearBoardAdvice();
            KillAllZombies(rt);
            await Frames(2);
            var meterVisible = (bool)(typeof(LevelScene).GetMethod("IsFlagMeterVisible", Flags)!.Invoke(scene, null) ?? false);
            Check(_levelId + ": native IsFlagMeterVisible() true at the overlap moment (flag meter + plaque + level label drawn)",
                meterVisible && rt.Phase == LevelPhase.Battle, "phase=" + rt.Phase + " meterWidth=" + rt.ProgressMeterWidth + " visible=" + meterVisible + " guard=" + guard);

            CheckLayerStack(scene, _levelId + " battle");

            // ---- spawn coneheads passing the bottom-right HUD at row 5.
            var bridge = Bridge(rt);
            var handles = new List<long>();
            foreach (var x in new[] { 510f, 565f, 620f, 685f })
            {
                var spawnHandle = bridge.Spawn(new ActorSpawnRequest("Z_03", x, BoardGeometry.GridToPixelY(0, 5, rt.Plan.Terrain) - 40f, 5, false, false, string.Empty, Array.Empty<string>()));
                Check(_levelId + ": spawn conehead Z_03 row5 x=" + F(x), spawnHandle.Id > 0, "handle=" + spawnHandle.Id);
                if (spawnHandle.Id > 0) handles.Add(spawnHandle.Id);
            }
            for (var i = 0; i < 2 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
            await Frames(3);
            var actors = handles.Select(h => NodeFor(rt, h)).Where(a => a != null).Cast<Actor>().ToList();
            Check(_levelId + ": four coneheads live in row 5 (highest row)", actors.Count == 4 && actors.All(a => a.State.Row == 5 && a.State.X >= 500f && a.State.X <= 690f),
                string.Join(" | ", actors.Select(a => a.State.ActorId.Value + " row=" + a.State.Row + " x=" + F(a.State.X) + " z=" + a.ZIndex + " visible=" + a.Visible)));
            var zNodes = ZombieNodes(rt);
            var zombieMax = MaxZombieObserved(rt, out var zombieMaxNode);
            GD.Print("R120 ZOMBIE tag=" + _tag + " nodes=[" + string.Join(" ; ", zNodes) + "] max=" + zombieMax + " maxNode=" + zombieMaxNode);
            Check(_levelId + ": zombie root z follows RowBandZ.ZombieBody(row) (row5 -> relative 510, effective 515) and stays inside HighestBoardZ",
                actors.All(a => a.ZIndex == RowBandZ.ZombieBody(5)) && zombieMax <= LevelLayerZ.HighestBoardZ,
                "roots=" + string.Join(",", actors.Select(a => a.ZIndex)) + " zombieMaxEff=" + zombieMax + " node=" + zombieMaxNode + " highestBoardZ=" + LevelLayerZ.HighestBoardZ);
            Check(_levelId + ": HUD effective z is strictly above the highest live zombie-attached node at row 5",
                EffZ(Layer(scene, "_hudLayer")!) > zombieMax, "hudEff=" + EffZ(Layer(scene, "_hudLayer")!) + " zombieMaxEff=" + zombieMax + " node=" + zombieMaxNode);

            var boardAfterSpawn = BoardMaxObserved(scene);
            Check(_levelId + ": after spawning row-5 zombies the observed board maximum stays <= TopParticle (591) and below HUD",
                boardAfterSpawn.Z <= LevelLayerZ.TopParticle && boardAfterSpawn.Z < EffZ(Layer(scene, "_hudLayer")!),
                "boardMax=" + boardAfterSpawn.Z + " node=" + boardAfterSpawn.Name + " hudEff=" + EffZ(Layer(scene, "_hudLayer")!));

            // ---- real-window pixel audit (Engine.TimeScale=0; capture set with no rt.Step in between)
            var f = await Shot("overlap_full");
            var frep = await Shot("overlap_full_repeat");
            if (f == null || frep == null) return;
            var hud = Layer(scene, "_hudLayer")!;

            foreach (var a in actors) a.Visible = false;
            await Frames(2);
            var f0 = await Shot("overlap_noz_full");
            foreach (var a in actors) a.Visible = true;
            await Frames(2);

            hud.Visible = false;
            await Frames(2);
            var b = await Shot("overlap_board_only");
            foreach (var a in actors) a.Visible = false;
            await Frames(2);
            var b0 = await Shot("overlap_board_only_noz");
            foreach (var a in actors) a.Visible = true;
            hud.Visible = true;
            await Frames(2);
            if (f0 == null || b == null || b0 == null) return;
            var vis = new List<(CanvasItem Item, bool WasVisible)>();
            foreach (var child in scene.GetChildren())
            {
                if (child is not CanvasItem ci) continue;
                vis.Add((ci, ci.Visible));
                ci.Visible = ReferenceEquals(ci, hud);
            }
            await Frames(2);
            var hudOnly = await Shot("overlap_hud_only");
            foreach (var (ci, was) in vis) ci.Visible = was;
            await Frames(2);
            if (hudOnly == null) return;

            var span = GetViewport().GetVisibleRect().Size;
            var half = (float)(Prop(scene, "WsOffsetX") ?? 0f);
            var sx = f.GetWidth() / span.X; var sy = f.GetHeight() / span.Y;
            GD.Print("R120 GEOM tag=" + _tag + " visible=" + V(span) + " shot=" + f.GetWidth() + "x" + f.GetHeight() +
                     " scale=" + F(sx) + " rootPos=" + V(scene.Position) + " WsOffsetX=" + F(half) +
                     " zh=" + Fld<LevelLocalization>(scene, "_loc").IsChinese);
            Check(_levelId + ": zoom/layout matches the requested mode (wide flag = real offset > 0; 4:3 offset = 0)",
                _expectWide ? half > 100f : half < 0.01f, "WsOffsetX=" + F(half) + " visible=" + V(span) + " shot=" + f.GetWidth() + "x" + f.GetHeight());
            Check(_levelId + ": locale matches expectation (zh draws localized level text on the HUD)", Fld<LevelLocalization>(scene, "_loc").IsChinese == (_locale == "zh-Hans"),
                "locale=" + _locale + " isChinese=" + Fld<LevelLocalization>(scene, "_loc").IsChinese);

            AuditAndObserve(_levelId + " HUD whole bottom-right rect (meter+label)", scene, f, frep, f0, b, b0, hudOnly, RoiX0, RoiX1);
            AuditAndObserve(_levelId + " label rect", scene, f, frep, f0, b, b0, hudOnly, RoiX0, LabelX1);
            AuditAndObserve(_levelId + " flag-meter rect", scene, f, frep, f0, b, b0, hudOnly, LabelX1, RoiX1);

            // ---- stress the very top of the board band: a real Splash reanim at row5 highest offset 85 -> effective 590.
            rt.RequestSplash(640f, 320f, RowBandZ.HighestEffect(5), 1f, 1f);
            await Frames(2);
            if (rt.SplashEffects.Count > 0)
            {
                var topBand = BoardMaxObserved(scene);
                Check("band-top stress: row-5 +85 (eff 590) plus TOP-particle layers (591 = TopParticle) are still below the HUD band (594)",
                    topBand.Z == LevelLayerZ.TopParticle && EffZ(Layer(scene, "_hudLayer")!) > topBand.Z,
                    "boardMax=" + topBand.Z + " node=" + topBand.Name + " hudEff=" + EffZ(Layer(scene, "_hudLayer")!));
            }
            else Check("band-top stress: RequestSplash materialised a row-5 +85 node", false, "SplashEffects.Count=0");

            // ---- same band: huge-wave warning layer above the board; capture while the warning is active.
            SetFld(rt, "_hugeWaveCountdown", 400); // same state SpawnWave sets for the 750-tick ADVICE_HUGE_WAVE window
            await Frames(3);
            var warn = Layer(scene, "_waveWarningLayer")!;
            var warningActive = rt.HugeWaveWarningActive;
            var waveShot = await Shot("overlap_wave_warning");
            Check("wave warning layer is active, on the TopUi band and above every board/zombie node",
                warningActive && EffZ(warn) == LevelLayerZ.TopUi && EffZ(warn) > BoardMaxObserved(scene).Z,
                "active=" + warningActive + " warnEff=" + EffZ(warn) + " hudEff=" + EffZ(Layer(scene, "_hudLayer")!) + " boardMax=" + BoardMaxObserved(scene).Z + " countdown=" + rt.HugeWaveCountdown);

            // ---- pause dialog (Space GAME PAUSED) above the shifted HUD.
            Call(scene, "SetPaused", true, true);
            await Frames(3);
            var pauseLayer = Layer(scene, "_pauseLayer")!;
            var pauseZombie = Layer(scene, "_pauseZombieLayer")!;
            var pauseText = Layer(scene, "_pauseTextLayer")!;
            Check("GAME PAUSED dialog opens with tree paused and all pause layers strictly above the TopUi HUD",
                GetTree().Paused && Fld<bool>(scene, "_paused") && Fld<bool>(scene, "_pauseDialog") &&
                EffZ(pauseLayer) > EffZ(Layer(scene, "_hudLayer")!) && EffZ(pauseZombie) > EffZ(pauseLayer) && EffZ(pauseText) > EffZ(pauseZombie) &&
                EffZ(pauseLayer) > BoardMaxObserved(scene).Z,
                "paused=" + GetTree().Paused + " pauseEff=" + EffZ(pauseLayer) + " pauseZombieEff=" + EffZ(pauseZombie) + " pauseTextEff=" + EffZ(pauseText) +
                " hudEff=" + EffZ(Layer(scene, "_hudLayer")!) + " treePaused=" + GetTree().Paused);
            var pauseShot = await Shot("overlap_pause_dialog");
            if (pauseShot != null)
            {
                // The dialog is drawn on top: the GAME PAUSED title band must differ from the un-paused capture.
                var visNow = GetViewport().GetVisibleRect().Size;
                var psx = pauseShot.GetWidth() / visNow.X; var psy = pauseShot.GetHeight() / visNow.Y;
                var changed = 0;
                for (var y = (int)(100 * psy); y < (int)(390 * psy); y++)
                for (var x = (int)(180 * psx); x < (int)(620 * psx); x++)
                    if (!Same(pauseShot.GetPixel(x, y), f.GetPixel(x, y))) changed++;
                Check("GAME PAUSED dialog pixels are visibly drawn over the paused frame (dialog rect delta > 10000)", changed > 10000, "dialogDelta=" + changed);
            }
            Call(scene, "SetPaused", false, false);
            await Frames(3);
            Check("un-pause restores the live battle frame and the TopUi HUD is still above the board",
                !GetTree().Paused && rt.Phase == LevelPhase.Battle && EffZ(Layer(scene, "_hudLayer")!) == LevelLayerZ.TopUi &&
                EffZ(Layer(scene, "_hudLayer")!) > BoardMaxObserved(scene).Z, "phase=" + rt.Phase);
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R120 EXCEPTION " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { if (GetTree().Paused) { Call(scene, "SetPaused", false, false); GetTree().Paused = false; } scene.QueueFree(); await Frames(3); } }
            catch (Exception ex) { GD.PrintErr("R120 cleanup " + ex.Message); GetTree().Paused = false; }
        }
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            if (File.Exists(_obsPath)) File.Delete(_obsPath);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            GD.Print("R120 BEGIN tag=" + _tag + " level=" + _levelId + " locale=" + _locale + " wide=" + _expectWide + " hd=" + _expectHd + " out=" + _outDir);
            if (DisplayServer.GetName() == "headless")
            {
                Check("real window required (not headless)", false, "headless");
                GD.Print("R120 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed);
                GetTree().Quit(2);
                return;
            }
            await RunLevelAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R120 EXCEPTION root " + ex);
        }
        GD.Print("R120 SUMMARY tag=" + _tag + " level=" + _levelId + " locale=" + _locale + " wide=" + _expectWide + " hd=" + _expectHd + " pass=" + _passed + " fail=" + _failed);
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
