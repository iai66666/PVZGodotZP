using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>Round49 W5 M1 5-1 real-window dual-resolution probe (800x600 / 1280x720).</summary>
public partial class R49W5M1Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213u;
    private static int _passed, _failed;
    private string _outDir = "work/w5-research/m1-r49/probe";
    private string _tag = "r49w5";
    private bool _wide;
    private static SceneTree _tree = null!;

    private sealed class R87ShotCase
    {
        public string Seed = "", ActorId = "", ProjectileId = "";
        public int Col, Row, Slot = -1; public bool PotApplies, Lob, Planted;
        public ActorInstance? State; public Actor? Node;
        public bool Captured; public int CapStep = -1; public long CapId;
        public int CapRow; public float ProjX, ProjY, ActorX, ActorY, MuzzleY, BaseX, BaseY;
        public float? OriginY; public float SlopeDelta, SpawnY, SourceY, DrawHeightOffset;
        public bool Pot; public string ShootLayer = "";
    }

    private sealed class R93Obs
    {
        public float X, Y, VX, VY, TimeValue, LastTimeValue, AlphaInterp, ScaleInterp;
        public int Age, Duration, CrossFadeAge, CrossFadeTotal;
        public readonly float[] FieldInterpX = new float[8];
        public readonly float[] FieldInterpY = new float[8];
    }
    private sealed class R93Model
    {
        public float X, Y, VX, VY, TimeValue, LastTimeValue;
        public int Age, Duration;
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R49 PASS " : "R49 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { Check("capture " + name, false, "no viewport image"); return null; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = img.SavePng(path);
        Check("capture " + name, e == Error.Ok && File.Exists(path), path);
        return img;
    }

    /// <summary>R60: effective CanvasItem z by walking relative parents; used for row0/StageLayer absolute checks.</summary>
    private static int EffectiveZ(CanvasItem? item)
    {
        var z = 0;
        for (Node? n = item; n is CanvasItem ci; n = n.GetParent())
        {
            z += ci.ZIndex;
            if (!ci.ZAsRelative) break;
        }
        return z;
    }

    private static int ChangedPixels(Image? a, Image? b)
    {
        if (a is null || b is null || a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight()) return -1;
        var n = 0;
        for (var y = 0; y < a.GetHeight(); y++)
            for (var x = 0; x < a.GetWidth(); x++)
            {
                var p = a.GetPixel(x, y); var q = b.GetPixel(x, y);
                if (MathF.Abs(p.R - q.R) + MathF.Abs(p.G - q.G) + MathF.Abs(p.B - q.B) + MathF.Abs(p.A - q.A) > 0.01f) n++;
            }
        return n;
    }

    private static T Fld<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        return (T)f.GetValue(o)!;
    }

    private static void SetFld(object o, string name, object? value)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        f.SetValue(o, value);
    }

    private static object? Prop(object? o, string name) =>
        o?.GetType().GetProperty(name, Flags)?.GetValue(o);

    private static object? PrivField(object? o, string name) =>
        o?.GetType().GetField(name, Flags)?.GetValue(o);
    private static object? PrivFieldDeep(object? o, string name)
    {
        for (var t = o?.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f is not null) return f.GetValue(o);
        }
        return null;
    }
    private static List<(int Age, float X, float Y)> ParticleSnapshots(ParticleEffectState state)
    {
        var result = new List<(int Age, float X, float Y)>();
        var emitters = (System.Collections.IEnumerable)PrivField(state, "_emitters")!;
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)PrivField(emitter, "Particles")!;
            foreach (var particle in particles)
                result.Add(((int)(PrivField(particle, "Age") ?? -1), (float)(PrivField(particle, "X") ?? float.NaN), (float)(PrivField(particle, "Y") ?? float.NaN)));
        }
        return result;
    }
    private static int MaxCrossFadeAge(ParticleEffectState state)
    {
        var max = 0;
        var emitters = (System.Collections.IEnumerable)PrivField(state, "_emitters")!;
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)PrivField(emitter, "Particles")!;
            foreach (var particle in particles)
                max = Math.Max(max, (int)(PrivField(particle, "CrossFadeAge") ?? 0));
        }
        return max;
    }
    private static List<float> RenderAlphas(ParticleEffectState state)
    {
        var items = new List<ParticleRenderItem>(); state.FillRenderItems(items);
        return items.Select(i => i.Alpha).ToList();
    }
    private static List<ParticleRenderItem> R93Items(ParticleEffectState state)
    {
        var items = new List<ParticleRenderItem>(); state.FillRenderItems(items); return items;
    }
    private static List<R93Obs> R93Snapshots(ParticleEffectState state)
    {
        var result = new List<R93Obs>();
        var emitters = (System.Collections.IEnumerable)PrivField(state, "_emitters")!;
        foreach (var emitter in emitters)
        {
            var particles = (System.Collections.IEnumerable)PrivField(emitter, "Particles")!;
            foreach (var p in particles)
            {
                var interp = (float[])PrivField(p, "Interp")!;
                var o = new R93Obs { X = (float)PrivField(p, "X")!, Y = (float)PrivField(p, "Y")!, VX = (float)PrivField(p, "VX")!, VY = (float)PrivField(p, "VY")!,
                    TimeValue = (float)PrivField(p, "TimeValue")!, LastTimeValue = (float)PrivField(p, "LastTimeValue")!,
                    Age = (int)PrivField(p, "Age")!, Duration = (int)PrivField(p, "Duration")!,
                    CrossFadeAge = (int)PrivField(p, "CrossFadeAge")!, CrossFadeTotal = (int)PrivField(p, "CrossFadeTotal")!,
                    AlphaInterp = interp[3], ScaleInterp = interp[7] };
                Array.Copy((float[])PrivField(p, "FieldInterpX")!, o.FieldInterpX, 8);
                Array.Copy((float[])PrivField(p, "FieldInterpY")!, o.FieldInterpY, 8);
                result.Add(o);
            }
        }
        return result;
    }
    private static R93Model R93Init(R93Obs o) => new R93Model { X = o.X, Y = o.Y, VX = o.VX, VY = o.VY, TimeValue = o.TimeValue, LastTimeValue = o.LastTimeValue, Age = o.Age, Duration = o.Duration };
    private static void R93SourceStep(ParticleEmitterDefinition def, R93Obs o, R93Model m)
    {
        var age = m.Age; var dur = m.Duration;
        if (age >= dur) age = (def.ParticleFlags & 16) != 0 ? 0 : dur - 1; // source crossfade holds only at duration
        var tv = dur > 1 ? age / (float)(dur - 1) : 0f;
        for (var i = 0; i < def.ParticleFields.Count && i < 8; i++)
        {
            var f = def.ParticleFields[i]; var x = f.X.Evaluate(tv, o.FieldInterpX[i]); var y = f.Y.Evaluate(tv, o.FieldInterpY[i]);
            if (f.FieldType == 1) { m.VX *= 1f - x; m.VY *= 1f - y; }
            else if (f.FieldType == 2) { m.VX += 0.01f * x; m.VY += 0.01f * y; }
            else if (f.FieldType == 6) { m.X += x - f.X.EvaluateFromLast(m.LastTimeValue, o.FieldInterpX[i]); m.Y += y - f.Y.EvaluateFromLast(m.LastTimeValue, o.FieldInterpY[i]); }
        }
        m.X += m.VX; m.Y += m.VY; m.Age = age + 1; m.LastTimeValue = tv; m.TimeValue = tv;
    }

    private static string? SpriteClipName(object? actorNode)
    {
        var sprite = Prop(actorNode, "Sprite");
        var body = Prop(sprite, "Body");
        var anim = Prop(body, "CurrentAnimation");
        return anim is null ? null : (string?)Prop(anim, "Name");
    }

    private static bool CanPlantSeedAtProbe(LevelRuntime rt, string actorId, int x, int y) =>
        (bool)typeof(LevelRuntime).GetMethod("CanPlantSeedAt", Flags)!.Invoke(rt, new object[] { actorId, x, y })!;

    private static string Digest(LevelRuntime rt)
    {
        var combat = (IActorCombatBridge)rt.Bridge;
        return string.Join(";", combat.SnapshotActors().Select(s =>
            $"{s.Handle}:{s.ActorId}:{s.Row}:{s.X.ToString("F3", CultureInfo.InvariantCulture)}:{s.Y.ToString("F3", CultureInfo.InvariantCulture)}:{s.Health}:{s.IsAlive}:{s.BungeePhase}:{s.BungeeDropImmune}"));
    }

    private static float WsOffsetForR49(LevelScene scene)
    {
        // WidescreenLayout.ContentOffset uses the actual visible window; the scene root is moved
        // by exactly that content offset. Probe reflection avoids touching private WsOffsetX.
        var visible = scene.GetViewport().GetVisibleRect().Size;
        return WidescreenLayout.ContentOffset(visible).X;
    }

    private string WriteProfile(string name, int ordinal, bool finished, bool roofCleaner = false)
    {
        var data = GameDataLoader.LoadEmbedded();
        // Real first-run profile at 5-1: 4-10 already awarded CABBAGE_PULT (seed index 32), so
        // the available bank is exactly seeds 0..32; FLOWER_POT (#33) is the next reward.
        var list = data.Plants.Where(p => p.SeedIndex <= 32).Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        list.RemoveAll(id => string.Equals(id, "FLOWER_POT", StringComparison.OrdinalIgnoreCase));
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = finished, ["Purchases"] = 0,
        };
        if (roofCleaner)
            payload["StorePurchases"] = new Dictionary<string, int> { ["ROOF_CLEANER"] = 1 };
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.LoadOrCreate();
    }

    public override void _Ready()
    {
        _tree = GetTree();
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            MenuSettings.EnsureLoaded();
            MenuSettings.Widescreen16x9 = _wide;
            MenuSettings.Acceleration3D = true;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            PVZGodotZP.UI.WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            Check("real window (not headless)", DisplayServer.GetName() != "headless", "display=" + DisplayServer.GetName());
            Check("window visible size", _wide ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()}");

            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var lv = data.Levels.FirstOrDefault(l => l.Definition.Id == "5-1") ?? throw new Exception("5-1 missing");
            var def = lv.Definition;
            Check("5-1 data v3 capability true roof5 playable0..4 bg5 -220 seedbank6 slots6",
                def.SchemaVersion == 3 && def.Capabilities?.LevelScene == true && def.Terrain.Kind == "roof" &&
                def.Terrain.Rows == 5 && def.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4 }) &&
                def.Background?.Texture == "background5.jpg" && def.Background?.OffsetX == -220 &&
                def.Presentation?.Background == "background5.jpg" && def.Presentation?.BackgroundOffsetX == -220 &&
                def.Presentation?.SeedBankSlots == 6 && def.SeedBank.Mode == "chooser" && def.SeedBank.Capacity == 10,
                $"schema={def.SchemaVersion} cap={def.Capabilities?.LevelScene} terrain={def.Terrain?.Kind} bg={def.Background?.Texture}/{def.Background?.OffsetX} slots={def.Presentation?.SeedBankSlots}");
            Check("5-1 chooser pool 33 required6 includes CABBAGE_PULT not FLOWER_POT; allowed legacy ids match",
                def.SeedBank.Chooser is { Required: 6 } ch && ch.Pool.Count == 33 && ch.Pool.Contains("CABBAGE_PULT") &&
                !ch.Pool.Contains("FLOWER_POT") && def.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUNGEE_ZOMBIE" }),
                $"pool={def.SeedBank.Chooser?.Pool.Count} required={def.SeedBank.Chooser?.Required} allowed=[{string.Join(",", def.AllowedZombies)}]");
            Check("5-1 music grazetheroof loopOffset; Dave 1201; reward FLOWER_POT; countdown1800 replay1800; 10 waves flag9 BUNGEE at5/9",
                def.Music.Track == "grazetheroof" && Math.Abs((double)def.Music.LoopOffsetSeconds - 3.999637188208617) < 0.00001 &&
                def.Dave?.Variants.Count == 1 && def.Dave.Variants[0].StartKey == 1201 &&
                def.Reward?.Seeds.SequenceEqual(new[] { "FLOWER_POT" }) == true &&
                def.Waves.Count == 10 && def.Waves.FirstCountdown == 1800 && def.FirstCountdownReplay == 1800 &&
                def.Waves.Points.FlagWaves.SequenceEqual(new[] { 9 }) &&
                def.Waves.Points.Budgets[5].ForcedZombies.Contains("BUNGEE_ZOMBIE") &&
                def.Waves.Points.Budgets[9].ForcedZombies.Contains("BUNGEE_ZOMBIE") &&
                def.Waves.Points.Budgets[5].IntroZombie == "BUNGEE_ZOMBIE" && def.Waves.Points.Budgets[9].IntroZombie == "BUNGEE_ZOMBIE",
                $"music={def.Music.Track}/{def.Music.LoopOffsetSeconds} dave={def.Dave?.Variants.FirstOrDefault()?.StartKey} reward={string.Join(",", (def.Reward?.Seeds ?? new List<string>()))} waves={def.Waves.Count} budgets={def.Waves.Points.Budgets.Count}");
            var intro = def.Intro;
            Check("5-1 intro roof: house PLAYERS_ROOF, types Z_01/Z_02/Z_21, duration8380, lawn550 ready1830",
                intro?.HouseLabel?.TextKey == "PLAYERS_ROOF" &&
                intro.StreetZombies?.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_21" }) == true &&
                intro.StreetZombies?.Capacity == 10 &&
                intro.DurationTicks == 8380 && def.Lawn?.MowerEntryTicks == 550 &&
                def.ReadySetPlant is { Enabled: true, DurationTicks: 1830 },
                $"label={intro?.HouseLabel?.TextKey} types=[{string.Join(",", (intro?.StreetZombies?.Types ?? new List<string>()))}] dur={intro?.DurationTicks} lawn={def.Lawn?.MowerEntryTicks} ready={def.ReadySetPlant?.DurationTicks}");
            var impl5 = data.Levels.Where(l => l.Definition.Area == 5 && LevelSceneRoute.IsImplemented(l.Definition, data)).Select(l => l.Definition.Id).ToList();
            Check("R93/M3 boundary: exactly 5-1+5-2+5-3 implemented among 5-x; 5-4..5-9 legacy pending, 5-10 cap false",
                impl5.SequenceEqual(new[] { "5-1", "5-2", "5-3" }) && LevelSceneRoute.IsImplemented("5-3", data) &&
                !LevelSceneRoute.IsImplemented("5-10", data) &&
                data.Levels.First(l => l.Definition.Id == "5-10").Definition.Capabilities?.LevelScene == false,
                $"impl5=[{string.Join(",", impl5)}] impl52={LevelSceneRoute.IsImplemented("5-2", data)} impl510={LevelSceneRoute.IsImplemented("5-10", data)}");
            Check("P_33/P_34/Z_21 implemented data", catalog.Get("P_33").Status == ActorImplementationStatus.Implemented &&
                catalog.Get("P_34").Status == ActorImplementationStatus.Implemented &&
                catalog.Get("Z_21").Status == ActorImplementationStatus.Implemented,
                $"P33={catalog.Get("P_33").Status} P34={catalog.Get("P_34").Status} Z21={catalog.Get("Z_21").Status}");

            var profilePath = WriteProfile("W5M1", 41, false);
            var before = ReadProfile(profilePath);
            Check("pre-run profile Level41, FLOWER_POT locked", before.Level == 41 && !before.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase),
                $"level={before.Level} hasPot={before.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase)}");
            OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            var scene = packed.Instantiate<LevelScene>();
            SetFld(scene, "_levelId", "5-1");
            SetFld(scene, "_seed", Seed);
            AddChild(scene);
            await Frames(3);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            Check("booted real 5-1 Intro roof: phase Intro, chooser enabled, BattleTick0, 0 pots yet",
                rt.Definition.Id == "5-1" && rt.Phase == LevelPhase.Intro && rt.ChooserEnabled && rt.BattleTick == 0 &&
                rt.RoofFlowerPotsPlaced == 0 && rt.StageHasFog == false && rt.Plan.Terrain == TerrainKind.Roof,
                $"phase={rt.Phase} chooser={rt.ChooserEnabled} bt={rt.BattleTick} pots={rt.RoofFlowerPotsPlaced} terrain={rt.Plan.Terrain}");
            var bridge = (ActorSceneBridge)rt.Bridge;
            var actorMap = (System.Collections.IDictionary)Fld<object>(bridge, "_actors");
            var rngAfterPreview = Fld<Mt19937>(rt, "_rng");
            var postPreviewHash = rngAfterPreview.StateHash();
            var expectedNextSky = rngAfterPreview.Clone().NextRange(425, 701);
            var previewStates = rt.PreviewHandles.Select(h => bridge.TryGetActorState(h.Id)).ToList();
            var previewB = previewStates.FirstOrDefault(s => s is { IsBungeeZombie: true });
            var previewBNode = previewB is null ? null : actorMap[(long)previewB.Handle];
            var previewSlots = rt.StreetSlots;
            var previewSlotOk = previewSlots.Count == 9 && previewStates.Count == 9 && previewB is not null;
            var previewNormalCells = new HashSet<(int, int)>();
            var previewRow4 = new List<(int Column, float BaseY, float X, float Y)>();
            for (var pi = 0; pi < previewSlots.Count && pi < previewStates.Count && previewSlotOk; pi++)
            {
                var ps = previewStates[pi]; var psNode = actorMap[(long)ps!.Handle]; var pslot = previewSlots[pi];
                if (ps.IsBungeeZombie)
                {
                    previewSlotOk &= pslot.Column == 0 && pslot.Row == 0 && MathF.Abs(pslot.X - 950f) < 0.01f &&
                        MathF.Abs(pslot.Y - 50f) < 0.01f && ps.Row == 0 && ps.IsPreview &&
                        ps.BungeePhase == BungeeComponent.Cutscene;
                }
                else
                {
                    var bx = 830f + pslot.Column * 56f - 5f;
                    var by = 70f + pslot.Row * 90f + (pslot.Column % 2 == 1 ? 30f : 0f) -
                        (pslot.Row * 2 - pslot.Column * 7 + 30f);
                    if (pslot.Row == 4)
                    {
                        // R54 CutScene.cpp 172-180: row4 under CanShowAlmanac/Store takes X-only
                        // jitter (no Y draw); Y must equal the roof-corrected base exactly.
                        previewSlotOk &= pslot.X >= bx && pslot.X <= bx + 14f && MathF.Abs(pslot.Y - by) < 0.01f && ps.Row == -2;
                        previewRow4.Add((pslot.Column, by, pslot.X, pslot.Y));
                    }
                    else
                    {
                        previewSlotOk &= !(pslot.Column == 0 && pslot.Row == 0) && pslot.X >= bx && pslot.X <= bx + 14f &&
                            pslot.Y >= by && pslot.Y <= by + 14f && ps.Row == -2;
                    }
                    previewNormalCells.Add((pslot.Column, pslot.Row));
                }
            }
            previewSlotOk &= previewNormalCells.Count == 8 && previewRow4.Count >= 1 &&
                previewRow4[0].Column == 2 && MathF.Abs(previewRow4[0].X - 940f) < 0.01f &&
                MathF.Abs(previewRow4[0].Y - 406f) < 0.01f &&
                rt.StreetPreview!.CandidateCounts.GetValueOrDefault(StreetPreviewRules.LegacyZombieBungee) == 1 &&
                rt.StreetPreview.Count == 9 && rt.StreetPreview.TotalCandidateCount == 19;
            var previewAlpha = new HashSet<int>(); var previewCurveOk = previewB is not null; var previewClipDrop = previewB is not null;
            var previewSamples = 0;
            void SamplePreview()
            {
                if (previewB is null || !previewB.IsAlive) return;
                previewSamples++; previewAlpha.Add((int)MathF.Round(previewB.Altitude));
                if (MathF.Abs(previewB.Altitude - BungeeComponent.CutsceneAltitudeFor(previewB.StateTimer)) > 0.01f) previewCurveOk = false;
                if (!string.Equals(SpriteClipName(previewBNode), "anim_drop", StringComparison.Ordinal)) previewClipDrop = false;
            }
            SamplePreview();
            await Shot("01_intro");
            var guard = 0;
            while (rt.Phase == LevelPhase.Intro && guard++ < 50000)
            {
                rt.SeekTo(rt.TimelineTick + 1);
                SamplePreview();
            }
            Check("R52 5-1 roof street preview: no normal zombie at roof-forbidden (0,0); roof (row*2-col*7+30, x-5) coords; Bungee fixed (950,50) row0 no grid; candidate cap1 total19",
                previewSlotOk,
                $"slots=[{string.Join(";", previewSlots.Select(s => $"({s.Column},{s.Row})@{s.X},{s.Y}"))}] row4=[{string.Join(";", previewRow4.Select(r => $"c{r.Column} baseY{F(r.BaseY)} @{F(r.X)},{F(r.Y)}"))}] cand20={rt.StreetPreview?.CandidateCounts.GetValueOrDefault(20)} total={rt.StreetPreview?.TotalCandidateCount} ok={previewSlotOk}");
            Check("R54 preview RNG parity after row4 X-only + Bungee two discarded jitter draws: old post-preview hash F53490D0556E37D3 replaced; post hash=" + postPreviewHash.ToString("X16") + " nextSky=" + expectedNextSky,
                postPreviewHash != 0xF53490D0556E37D3UL && expectedNextSky == 591,
                $"postPreviewHash={postPreviewHash:X16} expectedNextSky={expectedNextSky}");
            Check("R52 Bungee preview runs PHASE_BUNGEE_CUTSCENE: anim_drop loop + source sin-curve altitude 40→0→40 sampled from 100Hz ticks",
                previewSamples > 20 && previewAlpha.Count >= 12 && previewCurveOk && previewClipDrop,
                $"samples={previewSamples} distinctAlts={previewAlpha.Count} min={previewAlpha.DefaultIfEmpty().Min()} max={previewAlpha.DefaultIfEmpty().Max()} curveOk={previewCurveOk} clipDrop={previewClipDrop} phase={previewB?.BungeePhase} clip={SpriteClipName(previewBNode)}");
            // ---- R60 REVIEW5-VIS5-01: chooser preview Bungee row0 shadow/body visible above lowered StageLayer ----
            var previewShadows = (GroundShadowLayer)PrivField(bridge, "_groundShadows")!;
            var previewBungeeShadowLayer0 = previewShadows.BungeeRowLayers[0];
            var previewStage = Fld<LevelDrawLayer>(scene, "_stageLayer");
            await Frames(2);
            var previewShadowItems = Fld<List<GroundShadowItem>>(bridge, "_groundShadowItems");
            var previewBungeeShadowItem = previewShadowItems.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie && i.BungeeShadow && i.Row == 0 && MathF.Abs(i.X - 943f) < 2f && MathF.Abs(i.Y - 142f) < 2f);
            var previewBodyNode = previewBNode as CanvasItem;
            var previewShadowOn = await Shot("01c_chooser_preview_bungee_shadow_on");
            previewBungeeShadowLayer0.Visible = false; var previewShadowOff = await Shot("01c_chooser_preview_bungee_shadow_off"); previewBungeeShadowLayer0.Visible = true; await Frames(2);
            var previewShadowDiff = ChangedPixels(previewShadowOn, previewShadowOff);
            var previewShadowEff = EffectiveZ(previewBungeeShadowLayer0); var previewStageEff = EffectiveZ(previewStage); var previewBodyEff = EffectiveZ(previewBodyNode);
            Check("R60 chooser preview Bungee row0 shadow visible: BungeeShadowRow_0 eff > StageLayer eff, still below preview body; item@943,142 s1.5 present; actual on/off pixels >0",
                previewB is not null && previewBodyNode is not null && previewBungeeShadowLayer0.ZIndex == RowBandZ.BungeeShadow(0) && previewShadowEff > previewStageEff && previewBodyEff > previewShadowEff &&
                MathF.Abs(previewBungeeShadowItem.ScaleX - 1.5f) < 0.01f && previewShadowDiff > 0,
                $"phase={rt.Phase} shadowLocal={previewBungeeShadowLayer0.ZIndex} shadowEff={previewShadowEff} stageEff={previewStageEff} bodyEff={previewBodyEff} item=({F(previewBungeeShadowItem.X)},{F(previewBungeeShadowItem.Y)}) s={previewBungeeShadowItem.ScaleX} diffPixels={previewShadowDiff}");
            var previewBodyOn = await Shot("01d_chooser_preview_bungee_body_on");
            if (previewBodyNode is not null) previewBodyNode.Visible = false;
            var previewBodyOff = await Shot("01d_chooser_preview_bungee_body_off");
            if (previewBodyNode is not null) previewBodyNode.Visible = true; await Frames(2);
            var previewBodyDiff = ChangedPixels(previewBodyOn, previewBodyOff);
            Check("R60 chooser preview Bungee row0 body actually drawn above StageLayer (pixel on/off diff >0, not only Visible=true)",
                previewBodyNode is not null && previewBodyNode.Visible && previewBodyEff > previewStageEff && previewBodyDiff > 0,
                $"bodyVisible={previewBodyNode?.Visible} bodyEff={previewBodyEff} stageEff={previewStageEff} bodyPixels={previewBodyDiff}");

            Check("5-1 intro reaches chooser (pool 33 required6)", rt.Phase == LevelPhase.Chooser &&
                rt.ChooserPoolSeedIds.Count == 33 && rt.ChooserRequiredCount == 6,
                $"phase={rt.Phase} guard={guard} pool={rt.ChooserPoolSeedIds.Count} req={rt.ChooserRequiredCount}");
            // R71: choose the real 5-1 cards needed for true card-plant regressions (Chomper,
            // Potato Mine, Blover) alongside the previously required Cabbage/Spikeweed; no test
            // fills Column manually any more.
            var r71PreferredCards = new[] { "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "BLOVER", "PEASHOOTER" };
            var r71ChosenList = r71PreferredCards.Where(id => rt.ChooserPoolSeedIds.Contains(id)).ToList();
            foreach (var pid in rt.ChooserPoolSeedIds)
                if (r71ChosenList.Count < rt.ChooserRequiredCount && !r71ChosenList.Contains(pid)) r71ChosenList.Add(pid);
            var chosen = r71ChosenList.Take(rt.ChooserRequiredCount).ToArray();
            rt.ConfirmChooser(chosen);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 50000) rt.SeekTo(rt.TimelineTick + 1);
            Check("5-1 chooser confirm → natural lawn/ready → battle; battle music grazetheroof; 25 preplaced pots",
                rt.Phase == LevelPhase.Battle && rt.BattleTick >= 1 && rt.RoofFlowerPotsPlaced == 25 &&
                rt.Audio.LastMusicTrack == "grazetheroof" && rt.Definition.Music.Track == "grazetheroof",
                $"phase={rt.Phase} bt={rt.BattleTick} pots={rt.RoofFlowerPotsPlaced} music={rt.Audio.LastMusicTrack} guard={guard}");
            Check("R54 sky-sun countdown comes from the post-preview next consumer: cloned post-preview RNG predicts it (both windows), observed=" + rt.SkySunCountdown,
                Math.Abs(rt.SkySunCountdown - expectedNextSky) <= 1 && expectedNextSky == 591,
                $"SkySunCountdown={rt.SkySunCountdown} expectedNextSky={expectedNextSky} BattleTick={rt.BattleTick}");
            var combat = (IActorCombatBridge)rt.Bridge;
            var snap = combat.SnapshotActors();
            var pots = snap.Where(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34").ToList();
            var cellsOk = Enumerable.Range(0, 5).All(row => Enumerable.Range(0, 5).All(col =>
                pots.Any(s => s.Row == row && MathF.Abs(s.X - (40f + col * 80f)) < 0.6f &&
                    MathF.Abs(s.Y - BoardGeometry.GridToPixelY(col, row, TerrainKind.Roof)) < 0.6f)));
            var mowerCount = ((System.Collections.IDictionary)Fld<object>(rt, "_mowers")).Count;
            Check("roof has zero mowers without ROOF_CLEANER purchase (Board::InitLawnMowers 1616-1637)",
                mowerCount == 0 && !rt.RoofCleanerOwned, $"mowers={mowerCount} owned={rt.RoofCleanerOwned}");
            Check("25 preplaced FLOWER_POT at roof cols0..4 rows0..4 with actual column-slope Y, base slot",
                pots.Count == 25 && pots.All(p => p.IsBasePlant) && cellsOk,
                $"pots={pots.Count} base={pots.Count(p => p.IsBasePlant)} cellsOk={cellsOk} first={pots.FirstOrDefault().X}/{pots.FirstOrDefault().Y}");
            var battleDigest = Digest(rt);
            var battleHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(battleDigest)))[..16];
            GD.Print($"R49 DIGEST battle={battleHash} len={battleDigest.Length} tag={_tag}");
            await Frames(2);
            await Shot("02_battle_25_pots");

            SetFld(rt, "_battleSun", 500);
            var slot = -1; for (var i = 0; i < rt.BattleCards.Count; i++) if (rt.BattleCards[i].SeedId == "CABBAGE_PULT") { slot = i; break; }
            Check("CABBAGE_PULT card selected from real chooser", slot >= 0 && rt.SelectBattleCard(slot), $"slot={slot} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            var bareReject = !rt.CanPlantSelectedAt(5, 2) && !rt.TryPlantSelected(5, 2);
            var potAdvice = rt.PlantingAdviceKeyForSelected(5, 2);
            var locEarly = Fld<LevelLocalization>(scene, "_loc");
            Check("R52 first 5-1 bare roof planting advice = ADVICE_PLANT_NEED_POT1 + original EN text",
                bareReject && potAdvice == "ADVICE_PLANT_NEED_POT1" &&
                locEarly.Text(potAdvice, string.Empty) == "You can only plant in flower pots",
                $"key={potAdvice} text='{locEarly.Text(potAdvice, string.Empty)}'");
            var spSlot = -1;
            for (var si = 0; si < rt.BattleCards.Count; si++)
                if (rt.Bridge.TryGetActorDefinition(rt.BattleCards[si].ActorId, out var sdef) && sdef.HasComponent("spikeweed")) spSlot = si;
            var spSelected = spSlot >= 0 && rt.SelectBattleCard(spSlot);
            var groundAdvice = spSelected ? rt.PlantingAdviceKeyForSelected(5, 2) : string.Empty;
            var backToCabbage = spSelected && rt.SelectBattleCard(slot);
            Check("R52 roof Spikeweed advice = ADVICE_PLANTING_NEEDS_GROUND (source text), then Cabbage reselect restores",
                spSelected && groundAdvice == "ADVICE_PLANTING_NEEDS_GROUND" &&
                locEarly.Text(groundAdvice, string.Empty) == "Spikeweeds can only be planted on solid ground" && backToCabbage,
                $"slot={spSlot} selected={spSelected} key={groundAdvice} text='{locEarly.Text(groundAdvice, string.Empty)}' back={backToCabbage} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            // ---- R75 REVIEW13-VIS-01: empty-pot planting-cell ghost includes source FlowerPotHeightOffset (real cards/pots) ----
            var r75Grid = PrivField(scene, "_plantGridPreview") as Node2D;
            var r75ChompSlot = -1; for (var r75si = 0; r75si < rt.BattleCards.Count; r75si++) if (rt.BattleCards[r75si].SeedId == "CHOMPER") r75ChompSlot = r75si;
            var r75ChompSelected = r75ChompSlot >= 0 && rt.SelectBattleCard(r75ChompSlot);
            SetFld(scene, "_demoPointer", new Vector2(120f, 300f));
            await Frames(2);
            var r75ChompGhostY = r75Grid?.GlobalPosition.Y ?? -999f; var r75ChompGhostVisible = r75Grid?.Visible ?? false;
            rt.BattleCards[r75ChompSlot].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
            var r75ChompPlanted = r75ChompSelected && rt.TryPlantSelected(1, 1);
            await Frames(1);
            var r75ChompSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_07" && s.Row == 1 && MathF.Abs(s.X - 120f) < 0.6f);
            var r75ChompNode = r75ChompSnap.Handle == 0 ? null : actorMap[(long)r75ChompSnap.Handle];
            var r75ChompSprite = Prop(r75ChompNode, "Sprite") as Node2D;
            var r75ChompActualY = r75ChompSprite?.GlobalPosition.Y ?? -999f;
            Check("R75 REVIEW13-VIS-01 Chomper empty-pot ghost: real card-selected pointer(120,300) grid(1,1) ghost GlobalPosition.Y=225 (not235) equals real planted P_07 sprite GlobalY225; selected ghost includes FlowerPotHeightOffset -10",
                r75ChompGhostVisible && MathF.Abs(r75ChompGhostY - 225f) < 0.1f && r75ChompPlanted && MathF.Abs(r75ChompActualY - 225f) < 0.1f && MathF.Abs(r75ChompGhostY - r75ChompActualY) < 0.1f,
                $"selected={r75ChompSelected} slot={r75ChompSlot} ghostVisible={r75ChompGhostVisible} ghostY={r75ChompGhostY:F3} planted={r75ChompPlanted} actualY={r75ChompActualY:F3} snapY={r75ChompSnap.Y:F3} offset={(r75ChompSnap.Handle == 0 ? -999f : bridge.TryGetActorState(r75ChompSnap.Handle)!.Definition.FlowerPotHeightOffsetY)} boardX={BoardGeometry.GridToPixelX(1)} boardY={BoardGeometry.GridToPixelY(1, 1, TerrainKind.Roof)}");
            if (r75ChompSnap.Handle != 0) ActorSimulation.ApplyDamage(bridge.TryGetActorState(r75ChompSnap.Handle)!, 999999, DamageKind.Shovel, bridge);
            rt.Step();
            rt.SelectBattleCard(slot);
            rt.BattleCards[slot].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
            SetFld(scene, "_demoPointer", new Vector2(40f, 375f));
            await Frames(2);
            var r75CabGhostY = r75Grid?.GlobalPosition.Y ?? -999f; var r75CabGhostVisible = r75Grid?.Visible ?? false;

            Check("bare roof cell (5,2) rejects Cabbage-pult (needs pot)", bareReject &&
                !combat.SnapshotActors().Any(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 440f),
                $"can={rt.CanPlantSelectedAt(5, 2)}");
            var potCan = rt.CanPlantSelectedAt(0, 2);
            var planted = rt.TryPlantSelected(0, 2);
            var cabbages = combat.SnapshotActors().Where(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2).ToList();
            Check("cell (0,2) preplaced pot accepts CABBAGE_PULT; plant at x40 row2 on slope Y0",
                potCan && planted && cabbages.Count == 1 && MathF.Abs(cabbages[0].X - 40f) < 0.6f &&
                MathF.Abs(cabbages[0].Y - BoardGeometry.GridToPixelY(0, 2, TerrainKind.Roof)) < 0.6f,
                $"can={potCan} planted={planted} cabbages={cabbages.Count} x={cabbages.FirstOrDefault().X} y={cabbages.FirstOrDefault().Y}");
            rt.Step();
            var potHandles = pots.Where(p => p.Row == 2 && MathF.Abs(p.X - 40f) < 0.6f).Select(p => p.Handle).ToList();
            var potUnder = potHandles.Count == 1 ? bridge.TryGetActorState(potHandles[0]) : null;
            Check("canopy pot under Cabbage-pult has anim rate 0 after cover (Plant.cpp 495-500)",
                potUnder is not null && potUnder.BodyAnimationRateFps == 0f,
                $"potUnder={potUnder?.BodyAnimationRateFps}");
            // ---- R50 dynamic FlowerPot draw offset: remove the pot; top plant shifts by +5 (Cabbage seed) ----
            var potForCabbage = pots.First(p => p.Row == 2 && MathF.Abs(p.X - 40f) < 0.6f);
            var cabNode = ((System.Collections.IDictionary)Fld<object>(bridge, "_actors"))[(long)cabbages[0].Handle];
            var cabSprite = cabNode.GetType().GetProperty("Sprite", Flags)?.GetValue(cabNode) as Node2D;
            var r75CabActualY = cabSprite?.GlobalPosition.Y ?? -999f;
            Check("R75 REVIEW13-VIS-01 Cabbage-pult empty-pot ghost: real selected Cabbage pointer(40,375) grid(0,2) ghost GlobalPosition.Y=335 (not340) equals real planted P_33 sprite GlobalY335; selected ghost includes FlowerPotHeightOffset -5",
                r75CabGhostVisible && MathF.Abs(r75CabGhostY - 335f) < 0.1f && MathF.Abs(r75CabActualY - 335f) < 0.1f && MathF.Abs(r75CabGhostY - r75CabActualY) < 0.1f,
                $"ghostVisible={r75CabGhostVisible} ghostY={r75CabGhostY:F3} actualSpriteGlobalY={r75CabActualY:F3} cabSpriteLocalY={cabSprite?.Position.Y:F3} stateY={cabbages[0].Y:F3} offset={(potUnder is null ? 0f : potUnder.Definition.FlowerPotHeightOffsetY)} defOff={(bridge.TryGetActorState(cabbages[0].Handle)?.Definition.PlantDrawHeightOffset ?? 999f):F1} boardY={BoardGeometry.GridToPixelY(0, 2, TerrainKind.Roof)}");
            var cabYBefore = cabSprite?.Position.Y ?? 0f;
            combat.ApplyDamageToActor(potForCabbage.Handle, 99999, DamageKind.Shovel, DamageFlags.None);
            rt.Step();
            var cabYAfter = cabSprite?.Position.Y ?? 0f;
            Check("R50 dynamic FlowerPot draw offset: pot removed → Cabbage ActorSprite Y shifts +5 (pot -5→0)",
                cabSprite is { Visible: true } && MathF.Abs((cabYAfter - cabYBefore) - 5f) < 0.05f,
                $"before={cabYBefore:F3} after={cabYAfter:F3} delta={cabYAfter - cabYBefore:F3}");

            var targetHandle = rt.Bridge.Spawn(new ActorSpawnRequest("Z_07", 420f,
                BoardGeometry.GetZombiePosYBasedOnRow(420f, 2, TerrainKind.Roof), 2, false, false,
                string.Empty, Array.Empty<string>()));
            var targetSnap0 = combat.SnapshotActors().FirstOrDefault(s => s.Handle == targetHandle.Id);
            var sawLob = false; float minZ = 0f, maxZ = 0f;
            var lobTypes = new HashSet<string>();
            var hitGuard = 0; var hitDone = false; ActorSnapshot targetSnap1 = default;
            var cabFlightShot = false; var cabVisualOk = false;
            for (; hitGuard < 900; hitGuard++)
            {
                rt.Step();
                foreach (var p in rt.Projectiles)
                {
                    if (p is LobbedProjectile lob)
                    {
                        sawLob = true; lobTypes.Add(lob.ProjectileId);
                        if (lob.Z < minZ) minZ = lob.Z; if (lob.Z > maxZ) maxZ = lob.Z;
                    }
                }
                if (!cabFlightShot && rt.Projectiles.OfType<LobbedProjectile>().Any(pl => pl.AgeTicks >= 40))
                {
                    cabFlightShot = true;
                    var visualCatalog = Prop(Fld<object>(scene, "_projectileLayer"), "Visuals");
                    var vis = visualCatalog!.GetType().GetMethod("Resolve", Flags)!.Invoke(visualCatalog, new object[] { "CABBAGE" });
                    var tex = Prop(vis, "Texture") as Texture2D;
                    var fallback = (bool)(Prop(vis, "UsesFallbackTexture") ?? true);
                    cabVisualOk = !fallback && tex is not null && tex.GetWidth() == 30 && tex.GetHeight() == 27;
                    await Shot("03a_cabbage_flight");
                }
                var s1 = combat.SnapshotActors().FirstOrDefault(s => s.Handle == targetHandle.Id);
                if (s1.IsAlive && s1.Health < 270)
                {
                    hitDone = true; targetSnap1 = s1; break;
                }
            }
            Check("R52 CABBAGE flying art resolves to real 30x27 reanim texture (not green-pea fallback) and mid-flight frame rendered",
                cabFlightShot && cabVisualOk, $"flightShot={cabFlightShot} visualOk={cabVisualOk}");
            Check("Cabbage-pult emits a real LobbedProjectile CABBAGE and arcs (rise minZ<0 then hit)",
                sawLob && lobTypes.Contains("CABBAGE") && minZ < -50f && hitDone,
                $"saw={sawLob} minZ={F(minZ)} maxZ={F(maxZ)} hit={hitDone} ticks={hitGuard} types=[{string.Join(",", lobTypes)}]");
            Check("LOBBED hit bypasses shield: Z_07 shield 1100 unchanged, body 270→230 (40 dmg)",
                targetSnap0.IsAlive && targetSnap0.ShieldHealth == 1100 && hitDone &&
                targetSnap1.Health == 230 && targetSnap1.ShieldHealth == 1100,
                $"before hp={targetSnap0.Health} shield={targetSnap0.ShieldHealth}; after hp={targetSnap1.Health} shield={targetSnap1.ShieldHealth} ticks={hitGuard}");
            await Frames(1);
            await Shot("03_cabbage_planted");
            if (targetSnap1.IsAlive) combat.KillActorWithLoot(targetHandle.Id);

            // ---- R50 Bungee-held plant follows carrier altitude (real Z_21 component lift) ----
            var cabBaseY = cabSprite?.Position.Y ?? 0f;
            var cabShadowNode = cabSprite?.GetNodeOrNull<Node2D>("Shadow");
            var cabShadowBaseWorldY = cabSprite is null || cabShadowNode is null ? 0f : cabSprite.Position.Y + cabShadowNode.Position.Y;
            var cabInst = bridge.TryGetActorState(cabbages[0].Handle);
            // R69 REVIEW10-MECH-01: settle any previous target practice shot, then give the held
            // Cabbage a short cooldown so the ability gate is observable (entry tick decrements once
            // before BungeeStealTarget sets OnBungeeState=1; all Grabbing/Rising ticks must freeze).
            var cabSettleGuard = 0;
            while (cabInst.ShotActive && cabInst.IsAlive && cabSettleGuard++ < 250) rt.Step();
            cabInst.AttackCooldown = 10;
            var heldShotsBefore = cabInst.ShotsFired;
            var bh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 40f,
                BoardGeometry.GetZombiePosYBasedOnRow(40f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var heldBungee = bridge.TryGetActorState(bh.Id);
            var heldNode = actorMap[(long)heldBungee.Handle];
            heldBungee.BungeePhase = BungeeComponent.AtBottom;
            heldBungee.BungeeTargetCol = 0; heldBungee.BungeeTargetPlantHandle = 0;
            heldBungee.Row = 2; heldBungee.X = 40f;
            heldBungee.Y = BoardGeometry.GetZombiePosYBasedOnRow(40f, 2, TerrainKind.Roof);
            heldBungee.Altitude = 0f; heldBungee.StateTimer = 0; heldBungee.BungeeAnimElapsed = 0;
            heldNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(heldNode, null);
            var heldZInitial = (int)Prop(heldNode, "ZIndex")!;
            // R56 REVIEW3-MECH-01: actual CanvasItem ground-shadow layers. Normal row layer stays
            // at Plant(row); Bungee gets its own lower proxy below the initial Bungee body.
            var groundShadowLayer = (GroundShadowLayer)PrivField(bridge, "_groundShadows")!;
            var bungeeShadowLayer2 = groundShadowLayer.BungeeRowLayers[2];
            var normalShadowLayer2 = groundShadowLayer.RowLayers[2];
            var atBottomShadowLayerZ = bungeeShadowLayer2.ZIndex;
            var atBottomLayerBelow = heldZInitial == RowBandZ.BungeeInitial(2) && heldZInitial < RowBandZ.Plant(2) &&
                normalShadowLayer2.ZIndex == RowBandZ.GroundShadow(2) &&
                normalShadowLayer2.ZIndex > RowBandZ.Grave(2) && normalShadowLayer2.ZIndex < heldZInitial &&
                atBottomShadowLayerZ == RowBandZ.BungeeShadow(2) && atBottomShadowLayerZ < heldZInitial;
            await Frames(2);
            var atBottomShadowItems = Fld<List<GroundShadowItem>>(bridge, "_groundShadowItems");
            var atBottomBungeeShadow = atBottomShadowItems.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie &&
                i.BungeeShadow && i.Row == 2 && MathF.Abs(i.X - (heldBungee.X - 7f)) < 0.1f &&
                MathF.Abs(i.Y - (heldBungee.Y + 92f)) < 0.1f);
            Check("R56 Bungee AtBottom alt=0 scale=1.5: actual BungeeShadowRow_2 z < initial root Grave z < plant; normal row shadow layer stays Plant(row); dedicated Bungee shadow only",
                atBottomLayerBelow && atBottomBungeeShadow.ScaleX == 1.5f && atBottomBungeeShadow.ScaleY == 1.5f &&
                atBottomShadowItems.Where(i => i.BungeeShadow).All(i => i.Row == 2),
                $"initZ={heldZInitial} bungeeShadowLayerZ={atBottomShadowLayerZ} normalRowLayerZ={normalShadowLayer2.ZIndex} graveZ={RowBandZ.Grave(2)} plantZ={RowBandZ.Plant(2)} itemScale={atBottomBungeeShadow.ScaleX}");
            bungeeShadowLayer2.Visible = true;
            await Shot("03a_atbottom_bungee_shadow_on");
            bungeeShadowLayer2.Visible = false;
            await Shot("03a_atbottom_bungee_shadow_off");
            bungeeShadowLayer2.Visible = true;
            rt.Step();
            var heldTarget = PrivField(heldNode, "_bungeeTargetNode") as CanvasItem;
            var heldZGrabbing = (int)Prop(heldNode, "ZIndex")!;
            var heldTargetAbs = heldZGrabbing + (heldTarget?.ZIndex ?? 0);
            var heldLayerOk = heldZInitial == RowBandZ.BungeeInitial(2) && heldZInitial < RowBandZ.Plant(2) &&
                heldZGrabbing == RowBandZ.Projectile(2) &&
                heldTargetAbs == ActorRenderOrderRules.BungeeTargetZIndex(2) && heldTargetAbs > heldZGrabbing + 2;
            var grabbedOk = cabInst.OnBungeeState == 1 && !PlantStackRules.IsNotOnGround(cabInst) &&
                heldBungee.BungeePhase == BungeeComponent.Grabbing &&
                heldBungee.BungeeTargetPlantHandle == cabInst.Handle && heldTarget is not null && heldTarget.Visible && heldLayerOk;
            var riseGuard = 0;
            while (heldBungee.IsAlive && heldBungee.BungeePhase != BungeeComponent.Rising && riseGuard++ < 200) rt.Step();
            for (var i = 0; i < 18 && heldBungee.IsAlive; i++) rt.Step();
            var heldAlt = heldBungee.Altitude;
            var heldAbilityOk = cabInst.AttackCooldown == 9 && cabInst.ShotsFired == heldShotsBefore && !cabInst.ShotActive;
            Check("R69 held Cabbage UpdateAbilities gate: entry tick Cabbage ticks once (cooldown10→9), then BungeeStealTarget sets OnBungeeState=1; during all Grabbing+Rising ticks cooldown stays9, ShotsFired unchanged, ShotActive=false (no shoot while held)",
                heldAbilityOk,
                $"onBungeeState={cabInst.OnBungeeState} cooldown={cabInst.AttackCooldown} shots={cabInst.ShotsFired}/before={heldShotsBefore} shotActive={cabInst.ShotActive} settle={cabSettleGuard} phase={heldBungee.BungeePhase}");
            var heldY = cabSprite?.Position.Y ?? 0f;
            var expectedHeldDelta = (heldBungee.Y + 40f - cabInst.Y) - heldAlt;
            var expectedShadowDelta = new Vector2(heldBungee.X - cabInst.X, heldBungee.Y + 40f - cabInst.Y - heldAlt);
            var gotShadowDelta = Prop(cabSprite, "DynamicShadowOffset") is Vector2 sd ? sd : new Vector2(9999, 9999);
            var cabShadowWorldY = cabSprite is null || cabShadowNode is null ? 0f : cabSprite.Position.Y + cabShadowNode.Position.Y;
            var shadowFollowed = MathF.Abs((cabShadowWorldY - cabShadowBaseWorldY) - expectedShadowDelta.Y) < 0.1f;
            var heldZOk = (int)Prop(cabNode, "ZIndex")! == (int)Prop(heldNode, "ZIndex")! + 1;
            Check("R50/R52 Bungee-held plant: real AtBottom→Grabbing→Rising, Sprite+shadow rise with altitude, NotOnGround true, z=carrier+1 below ARMS",
                grabbedOk && cabInst.OnBungeeState == 2 && PlantStackRules.IsNotOnGround(cabInst) && heldBungee.BungeePhase == BungeeComponent.Rising && heldAlt > 100f &&
                MathF.Abs((heldY - cabBaseY) - expectedHeldDelta) < 0.1f && (gotShadowDelta - expectedShadowDelta).Length() < 0.1f && shadowFollowed && heldZOk &&
                !ReferenceEquals(cabSprite, null) && cabSprite!.Visible,
                $"grabbed={grabbedOk} layerOk={heldLayerOk} initZ={heldZInitial} grabZ={heldZGrabbing} targetAbs={heldTargetAbs} targetRule={ActorRenderOrderRules.BungeeTargetZIndex(2)} state={cabInst.OnBungeeState} notGround={PlantStackRules.IsNotOnGround(cabInst)} phase={heldBungee.BungeePhase} alt={heldAlt:F1} baseY={cabBaseY:F2} heldY={heldY:F2} observedDelta={heldY - cabBaseY:F2} expected={expectedHeldDelta:F2} shadow={gotShadowDelta} expectedShadow={expectedShadowDelta} shadowDeltaObs={cabShadowWorldY - cabShadowBaseWorldY:F3} shadowFollowed={shadowFollowed} shadowNode={(cabShadowNode is not null)} zOK={heldZOk}");
            await Frames(1);
            await Shot("03b_bungee_holding_plant");
            var cleanupGuard = 0;
            while (heldBungee.IsAlive && cleanupGuard++ < 200) rt.Step();
            Check("R50 Bungee-held plant cleanup: carrier Rising exits at altitude600 → DieNoLoot; rising plant is removed/released",
                !heldBungee.IsAlive && (!cabInst.IsAlive || cabInst.OnBungeeState == 0),
                $"bungeeAlive={heldBungee.IsAlive} plantAlive={cabInst.IsAlive} state={cabInst.OnBungeeState} cleanupGuard={cleanupGuard}");

            // ---- R56 REVIEW3-MECH-02: empty target must NOT switch Bungee to PROJECTILE layer ----
            var eh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var emptyB = bridge.TryGetActorState(eh.Id);
            var emptyNode = actorMap[(long)emptyB.Handle];
            emptyB.BungeePhase = BungeeComponent.AtBottom; emptyB.BungeeTargetCol = 5; emptyB.BungeeTargetPlantHandle = 0;
            emptyB.Row = 2; emptyB.X = 440f; emptyB.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
            emptyB.Altitude = 0f; emptyB.StateTimer = 0; emptyB.BungeeAnimElapsed = 0;
            rt.Step();
            var emptyZ = (int)Prop(emptyNode, "ZIndex")!;
            var emptyTargetNode = PrivField(emptyNode, "_bungeeTargetNode") as CanvasItem;
            var emptyTargetAbs = emptyZ + (emptyTargetNode?.ZIndex ?? 0);
            var emptyLayerOk = emptyB.BungeePhase == BungeeComponent.Grabbing && emptyB.BungeeTargetPlantHandle == 0 &&
                !emptyB.BungeeProjectileLayer && emptyZ == RowBandZ.BungeeInitial(2) && emptyZ < RowBandZ.Plant(2) &&
                groundShadowLayer.BungeeRowLayers[2].ZIndex < emptyZ &&
                emptyTargetNode is { Visible: true } && emptyTargetAbs == ActorRenderOrderRules.BungeeTargetZIndex(2) &&
                !combat.SnapshotActors().Any(s => s.IsPlant && s.IsAlive && s.Row == 2 && MathF.Abs(s.X - 440f) < 0.6f);
            Check("R56 StealTarget on empty col5 row2: Grabbing with no plant/target must stay initial Grave layer below plant/shadow-above fix; paper target still above, flag false",
                emptyLayerOk,
                $"phase={emptyB.BungeePhase} top={emptyB.BungeeTargetPlantHandle} flag={emptyB.BungeeProjectileLayer} z={emptyZ} init={RowBandZ.BungeeInitial(2)} plant={RowBandZ.Plant(2)} shadowZ={groundShadowLayer.BungeeRowLayers[2].ZIndex} targetVis={emptyTargetNode?.Visible} targetAbs={emptyTargetAbs}");
            await Frames(1);
            await Shot("03d_bungee_empty_target_stays_grave");
            ActorSimulation.DieNoLoot(emptyB, bridge);
            rt.Step();

            // ---- R58 REVIEW4-MECH-02: Bungee reanim StartBlend on state switches (idle5, grab20) ----
            var blh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var blendB = bridge.TryGetActorState(blh.Id);
            var blendNode = actorMap[(long)blendB.Handle];
            // Natural dive landing (review5 repro): live Z_21 Diving at altitude8 → one Step lands
            // through BungeeLanding, which sets AtBottom/StateTimer300/BungeeAnimElapsed0.
            blendB.BungeePhase = BungeeComponent.Diving; blendB.BungeeTargetCol = 8; blendB.BungeeTargetPlantHandle = 0;
            blendB.BungeeRelatedHandle = 0;
            blendB.Row = 2; blendB.X = 440f; blendB.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
            blendB.Altitude = 8f; blendB.StateTimer = 0; blendB.BungeeAnimElapsed = 0;
            rt.Step();
            var blendSprite = Prop(blendNode, "Sprite");
            var blendBody = Prop(blendSprite!, "Body") ?? PrivField(blendSprite!, "Body");
            string BlendClip() => (Prop(blendBody!, "CurrentAnimation") is { } ca ? Prop(ca, "Name")?.ToString() : null) ?? "";
            int BlendCounter() => Convert.ToInt32(Prop(blendBody!, "MaxBlendCounter") ?? -1);
            float BlendCursorRaw() => Convert.ToSingle(Prop(blendBody!, "Cursor") ?? -1f);
            float BlendCursor()
            {
                var anim = Prop(blendBody!, "CurrentAnimation");
                var frames = Convert.ToSingle(Prop(anim!, "FrameCount") ?? 1f);
                return BlendCursorRaw() / MathF.Max(1f, frames - 1f);
            }
            void ReSyncBlend() => blendNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(blendNode, null);
            var idleSwitchClip = BlendClip();
            var idleSwitchCounter = BlendCounter();
            var idleSwitchCursor = BlendCursor();
            var idleBlendActive = (bool)(Prop(blendBody!, "HasActiveBlend") ?? false);
            ReSyncBlend(); ReSyncBlend();
            var idleSameTickCounter = BlendCounter(); var idleSameTickCursor = BlendCursor();
            // R60 REVIEW5-MECH-02: freeze immediately after the AtBottom entry tick (T0=4).
            var frozenSeq = new List<int>(); var frozenCursors = new List<float>(); var frozenElapsed = new List<int>();
            blendB.IceTrapTicks = 300;
            for (var bi = 0; bi < 6; bi++)
            {
                rt.Step();
                frozenSeq.Add(BlendCounter()); frozenCursors.Add(BlendCursor()); frozenElapsed.Add(blendB.BungeeAnimElapsed);
            }
            var frozenStateTimer = blendB.StateTimer; var frozenPhase = blendB.BungeePhase; var frozenIce = blendB.IceTrapTicks;
            blendB.IceTrapTicks = 0;
            rt.Step();
            var idleAfterThawCounter = BlendCounter(); var idleAfterThawCursor = BlendCursor(); var idleAfterThawElapsed = blendB.BungeeAnimElapsed;
            blendB.StateTimer = 0;
            rt.Step();
            var grabSwitchClip = BlendClip();
            var grabSwitchCounter = BlendCounter();
            var grabSwitchCursor = BlendCursor();
            var grabBlendActive = (bool)(Prop(blendBody!, "HasActiveBlend") ?? false);
            ReSyncBlend(); ReSyncBlend();
            var grabSameTickCounter = BlendCounter(); var grabSameTickCursor = BlendCursor();
            rt.Step();
            var grabTick1Counter = BlendCounter(); var grabTick1Cursor = BlendCursor();
            rt.Step();
            var grabTick2Counter = BlendCounter(); var grabTick2Cursor = BlendCursor();
            var idleOk = idleSwitchClip == "anim_idle" && idleSwitchCounter == 4 && MathF.Abs(idleSwitchCursor - 0.512f) < 0.002f && idleBlendActive &&
                idleSameTickCounter == 4 && MathF.Abs(idleSameTickCursor - idleSwitchCursor) < 1e-5f &&
                frozenSeq.SequenceEqual(new[] { 3, 2, 1, 0, 0, 0 }) && frozenElapsed.All(x => x == 0) && frozenPhase == BungeeComponent.AtBottom && frozenStateTimer == 300 && frozenIce == 294 &&
                frozenCursors.All(x => MathF.Abs(x - 0.512f) < 0.002f) && idleAfterThawCounter == 0 && MathF.Abs(idleAfterThawCursor - 0.524f) < 0.002f && idleAfterThawElapsed == 1;
            var grabOk = grabSwitchClip == "anim_grab" && grabSwitchCounter == 19 && MathF.Abs(grabSwitchCursor - 0.016f) < 0.002f && grabBlendActive &&
                grabSameTickCounter == 19 && MathF.Abs(grabSameTickCursor - grabSwitchCursor) < 1e-5f &&
                grabTick1Counter == 18 && MathF.Abs(grabTick1Cursor - 0.032f) < 0.002f &&
                grabTick2Counter == 17 && MathF.Abs(grabTick2Cursor - 0.048f) < 0.002f;
            Check("R60 Bungee reanim blends are source end-of-tick: AtBottom entry T0 counter=4 norm=.512 (5→4 same tick); frozen 6 steps counters=[3,2,1,0,0,0] (T0-inclusive 4,3,2,1,0,0) while elapsed/cursor/timer stay frozen; thaw resumes norm=.524; empty-target Grabbing entry counter=19 norm=.016, next 18/.032,17/.048; same-tick Sync repeated no extra decrement",
                idleOk && grabOk,
                $"idleClip={idleSwitchClip} T0counter={idleSwitchCounter} T0norm={idleSwitchCursor:F3} sameTick=[counter{idleSameTickCounter},norm{idleSameTickCursor:F3}] active={idleBlendActive}; frozen=[{string.Join(",", frozenSeq)}] T0incl=[4,{string.Join(",", frozenSeq)}] frozenElapsed=[{string.Join(",", frozenElapsed)}] frozenCursor={string.Join("/", frozenCursors.Select(x => x.ToString("F3")))} ice={frozenIce} timer={frozenStateTimer} phase={frozenPhase}; thaw idlenorm={idleAfterThawCursor:F3} elapsed={idleAfterThawElapsed} counter={idleAfterThawCounter}; grabClip={grabSwitchClip} T0counter={grabSwitchCounter} T0norm={grabSwitchCursor:F3} sameTick=[counter{grabSameTickCounter},norm{grabSameTickCursor:F3}] active={grabBlendActive} next=[{grabTick1Counter}/{grabTick1Cursor:F3},{grabTick2Counter}/{grabTick2Cursor:F3}]; flag={blendB.BungeeProjectileLayer}");
            ActorSimulation.DieNoLoot(blendB, bridge);
            rt.Step();

            // ---- R62 REVIEW6-MECH-01/VIS6-01: real chilled Bungee rate/cursor + Grabbing loop duration; CanBeFrozen only AtBottom ----
            var coldH = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var coldB = bridge.TryGetActorState(coldH.Id);
            var coldNode = actorMap[(long)coldB.Handle];
            var coldDivingCanChill = IceTrapRules.CanBeChilled(coldB);
            var coldDivingCanFreeze = IceTrapRules.CanBeFrozen(coldB);
            coldB.BungeePhase = BungeeComponent.Diving; coldB.BungeeTargetCol = 8; coldB.BungeeTargetPlantHandle = 0;
            coldB.BungeeRelatedHandle = 0; coldB.Row = 2; coldB.X = 440f;
            coldB.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
            coldB.Altitude = 8f; coldB.StateTimer = 0; coldB.BungeeAnimElapsed = 0;
            rt.Step(); // natural Diving altitude8 -> AtBottom landing tick T0
            var coldSprite = Prop(coldNode, "Sprite");
            var coldBody = Prop(coldSprite!, "Body") ?? PrivField(coldSprite!, "Body");
            float ColdRawCursor() => Convert.ToSingle(Prop(coldBody!, "Cursor") ?? -1f);
            float ColdNorm()
            {
                var anim = Prop(coldBody!, "CurrentAnimation");
                var frames = Convert.ToSingle(Prop(anim!, "FrameCount") ?? 1f);
                return ColdRawCursor() / MathF.Max(1f, frames - 1f);
            }
            float ColdSpeed() => Convert.ToSingle(Prop(coldBody!, "Speed") ?? -1f);
            int ColdCounter() => Convert.ToInt32(Prop(coldBody!, "MaxBlendCounter") ?? -1);
            var coldLandingNorm = ColdNorm(); var coldLandingCounter = ColdCounter();
            var coldAtBottomCanChill = IceTrapRules.CanBeChilled(coldB);
            var coldAtBottomCanFreeze = IceTrapRules.CanBeFrozen(coldB);
            var coldApply = ActorSimulation.ApplyChill(coldB, 1000, 0.4f);
            var coldNorms = new List<float>(); var coldCounters = new List<int>();
            var coldPrev = coldLandingNorm; var coldStepOk = true;
            for (var ci = 0; ci < 8; ci++)
            {
                rt.Step();
                var cn = ColdNorm(); coldNorms.Add(cn); coldCounters.Add(ColdCounter());
                if (MathF.Abs((cn - coldPrev) - 0.006f) > 0.0008f) coldStepOk = false;
                coldPrev = cn;
            }
            var coldAfter8Norm = coldNorms[^1]; var coldAfter8Speed = ColdSpeed();
            Check("R62 real chilled Bungee AtBottom: ApplyChill(1000,.4) returns true; each 100Hz tick advances anim mAnimTime +0.006 (rate24→12), norms .512→.518→…→.560; Body.Speed 1.0; blend 4→3,2,1,0; timer300 still ticks to292",
                coldApply && MathF.Abs(coldLandingNorm - 0.512f) < 0.002f && coldLandingCounter == 4 && coldStepOk &&
                coldNorms.Count == 8 && MathF.Abs(coldNorms[0] - 0.518f) < 0.002f && MathF.Abs(coldAfter8Norm - 0.560f) < 0.002f &&
                coldCounters.SequenceEqual(new[] { 3, 2, 1, 0, 0, 0, 0, 0 }) && MathF.Abs(coldAfter8Speed - 1.0f) < 0.01f &&
                coldB.ChilledTicks == 992 && coldB.BungeeAnimElapsed == 8 && coldB.StateTimer == 292 && coldB.BungeePhase == BungeeComponent.AtBottom && coldB.IceTrapTicks == 0 &&
                coldDivingCanChill && coldAtBottomCanChill && !coldDivingCanFreeze && coldAtBottomCanFreeze,
                $"apply={coldApply} T0norm={coldLandingNorm:F3} T0counter={coldLandingCounter} norms=[{string.Join(",", coldNorms.Select(x => x.ToString("F3")))}] deltaOk={coldStepOk} counters=[{string.Join(",", coldCounters)}] speed={coldAfter8Speed:F2} chilled={coldB.ChilledTicks} elapsed={coldB.BungeeAnimElapsed} timer={coldB.StateTimer} phase={coldB.BungeePhase} ice={coldB.IceTrapTicks} CanChillD/A/B={coldDivingCanChill}/{coldAtBottomCanChill}; CanFreezeD/A/B={coldDivingCanFreeze}/{coldAtBottomCanFreeze}");
            coldB.StateTimer = 0;
            rt.Step(); // AtBottom->Grabbing entry tick
            var coldGrabEntryNorm = ColdNorm(); var coldGrabEntryCounter = ColdCounter();
            var coldGrabCanChill = IceTrapRules.CanBeChilled(coldB); var coldGrabCanFreeze = IceTrapRules.CanBeFrozen(coldB);
            var coldGrabEntryElapsed = coldB.BungeeAnimElapsed; var coldGrabEntryChilled = coldB.ChilledTicks;
            var coldGrabNorms = new List<float> { coldGrabEntryNorm }; var coldGrabCounters = new List<int> { coldGrabEntryCounter };
            var coldStepsFromEntry = 0;
            for (var ci = 0; ci < 4; ci++)
            {
                rt.Step(); coldStepsFromEntry++;
                coldGrabNorms.Add(ColdNorm()); coldGrabCounters.Add(ColdCounter());
            }
            var coldGrabGuard = 0;
            while (coldB.IsAlive && coldB.BungeePhase == BungeeComponent.Grabbing && coldGrabGuard++ < 300)
            {
                rt.Step(); coldStepsFromEntry++;
            }
            var coldPhaseAfterGrab = coldB.BungeePhase; var coldRaiseNorm = ColdNorm(); var coldRaiseSpeed = ColdSpeed();
            var coldGrabChilledTicks = coldB.ChilledTicks;
            var coldGrabOk = MathF.Abs(coldGrabEntryNorm - 0.008f) < 0.002f && coldGrabEntryCounter == 19 &&
                coldGrabNorms.Count >= 5 && MathF.Abs(coldGrabNorms[1] - 0.016f) < 0.002f && MathF.Abs(coldGrabNorms[2] - 0.024f) < 0.002f &&
                MathF.Abs(coldGrabNorms[3] - 0.032f) < 0.002f && MathF.Abs(coldGrabNorms[4] - 0.040f) < 0.002f &&
                coldGrabEntryChilled > 0 && coldGrabChilledTicks > 0 && coldGrabCanChill && !coldGrabCanFreeze &&
                coldB.IceTrapTicks == 0 && coldStepsFromEntry == 125 && coldPhaseAfterGrab == BungeeComponent.Rising &&
                MathF.Abs(coldRaiseNorm - (0.5f * 36f * 0.01f / 13f)) < 0.002f && MathF.Abs(coldRaiseSpeed - 1.5f) < 0.02f;
            Check("R62 chilled Bungee Grabbing: entry norm .008 + each tick .008 (.016,.024,.032,.040), entry blend19; Grabbing exits by anim mAnimTime/loop at T0+125 ticks (warm63), ChilledTicks still>0; Grabbing CanBeFrozen=false while CanBeChilled=true/IceTrap=0; Rising raise rate36→18 (norm .0138, Speed1.5)",
                coldGrabOk,
                $"entryNorm={coldGrabEntryNorm:F3} entryCounter={coldGrabEntryCounter} grabNorms=[{string.Join(",", coldGrabNorms.Select(x => x.ToString("F3")))}] counters=[{string.Join(",", coldGrabCounters)}] stepsFromEntry={coldStepsFromEntry} phaseAfter={coldPhaseAfterGrab} chilled={coldGrabChilledTicks} CanChill={coldGrabCanChill} CanFreeze={coldGrabCanFreeze} ice={coldB.IceTrapTicks} raiseNorm={coldRaiseNorm:F4} raiseSpeed={coldRaiseSpeed:F2}");
            ActorSimulation.DieNoLoot(coldB, bridge);
            rt.Step();

            // ---- R64 REVIEW7-MECH-01: mixed warm→chilled Grabbing at k=49..63; source float mAnimTime rounding matches exact lift tick ----
            var mixedExpected = new Dictionary<int, int> { [49] = 76, [50] = 76, [51] = 75, [55] = 71, [60] = 66, [62] = 64, [63] = 63 };
            var mixedObserved = new List<string>(); var mixedOk = true;
            foreach (var mk in mixedExpected.Keys)
            {
                var mh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                    BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                    string.Empty, Array.Empty<string>()));
                var mb = bridge.TryGetActorState(mh.Id);
                mb.BungeePhase = BungeeComponent.AtBottom; mb.BungeeTargetCol = 8; mb.BungeeTargetPlantHandle = 0;
                mb.BungeeRelatedHandle = 0; mb.Row = 2; mb.X = 440f;
                mb.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
                mb.Altitude = 0f; mb.StateTimer = 0; mb.BungeeAnimElapsed = 0; mb.ChilledTicks = 0; mb.IceTrapTicks = 0;
                rt.Step(); // entry tick = first warm update (AtBottom->Grabbing empty target)
                var mkEntryOk = mb.BungeePhase == BungeeComponent.Grabbing && mb.BungeeAnimElapsed == 0;
                for (var mi = 1; mi < mk; mi++) rt.Step(); // k-1 additional warm updates; phase still Grabbing
                var mkApplied = bridge.ApplyChillToActor((int)mb.Handle, 1000, 0.4f);
                var mkSteps = mk - 1; var mkGuard = 0;
                while (mb.IsAlive && mb.BungeePhase == BungeeComponent.Grabbing && mkGuard++ < 300)
                {
                    rt.Step(); mkSteps++;
                }
                var mkExpected = mixedExpected[mk]; var mkThisOk = mkEntryOk && mkApplied && mb.BungeePhase == BungeeComponent.Rising && mkSteps == mkExpected;
                mixedOk &= mkThisOk; mixedObserved.Add($"k{mk}:{mkSteps}/exp{mkExpected}/applied{mkApplied}/phase{mb.BungeePhase}");
                ActorSimulation.DieNoLoot(mb, bridge);
                rt.Step();
            }
            Check("R64 real-window mixed warm→chilled Grabbing k=49,50,51,55,60,62,63: bridge.ApplyChillToActor(1000,.4) true after k warm updates; lift stepsAfterEntry match float32 source 76,76,75,71,66,64,63 (double previously 75/74/70/65/63 at k50..62)",
                mixedOk,
                $"mix=[{string.Join(";", mixedObserved)}]");

            // ---- R66 REVIEW8-MECH-01: REANIM_LOOP float32 add→while subtract1; warm/ chilled-from-landing full299tick oracle ----
            float LoopModelStep(float p, float rate, int frames)
            {
                p = (float)((double)p + (double)0.01f * rate / frames);
                while (p >= 1.0f) p -= 1.0f;
                return p;
            }
            var loopWarmOk = true; var loopChilledOk = true; var loopWarmFramesOk = true; var loopChilledFramesOk = true;
            var warm124Report = ""; var chilled248Report = ""; var loopWarmFinal = ""; var loopChilledFinal = "";
            for (var loopCase = 0; loopCase < 2; loopCase++)
            {
                var lchilled = loopCase == 1;
                var lh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                    BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                    string.Empty, Array.Empty<string>()));
                var lb = bridge.TryGetActorState(lh.Id);
                var ln = actorMap[(long)lb.Handle];
                lb.BungeePhase = BungeeComponent.Diving; lb.BungeeTargetCol = 8; lb.BungeeTargetPlantHandle = 0;
                lb.BungeeRelatedHandle = 0; lb.Row = 2; lb.X = 440f;
                lb.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
                lb.Altitude = 8f; lb.StateTimer = 0; lb.BungeeAnimElapsed = 0; lb.ChilledTicks = 0; lb.IceTrapTicks = 0;
                rt.Step(); // natural landing T0: progress = float wrap(.5f + idle step), blend5 already consumed same tick
                var ls = Prop(ln, "Sprite"); var lbody = Prop(ls!, "Body") ?? PrivField(ls!, "Body");
                var lanim = Prop(lbody!, "CurrentAnimation");
                var lframes = Convert.ToSingle(Prop(lanim!, "FrameCount") ?? 1f);
                var lstart = Convert.ToInt32(Prop(lanim!, "StartFrame") ?? 0);
                var lsrc = LoopModelStep(0.5f, 24f, 20);
                var lok = lb.BungeePhase == BungeeComponent.AtBottom && lb.BungeeAnimProgress == lsrc;
                if (lchilled) lok &= ActorSimulation.ApplyChill(lb, 1000, 0.4f);
                var lframesOk = true;
                for (var li = 1; li <= 299; li++)
                {
                    rt.Step();
                    lsrc = LoopModelStep(lsrc, lchilled ? 12f : 24f, 20);
                    if (lb.BungeeAnimProgress != lsrc) lok = false;
                    var lcursor = Convert.ToSingle(Prop(lbody!, "Cursor") ?? -1f);
                    var lglobalFrame = Convert.ToInt32(Prop(lbody!, "CurrentGlobalFrame") ?? -1);
                    var lexpectedFrame = lstart + Math.Min((int)MathF.Floor(lsrc * (lframes - 1f)), (int)lframes - 1);
                    if (lglobalFrame != lexpectedFrame) lframesOk = false;
                    if (!lchilled && li == 124)
                        warm124Report = $"t124:p={lb.BungeeAnimProgress:R}/src={lsrc:R} norm={lcursor / (lframes - 1f):R} cursor={lcursor:R} frame={lglobalFrame} expectedFrame={lexpectedFrame} clip={Prop(lanim!, "Name")}";
                    if (lchilled && li == 248)
                        chilled248Report = $"t248:p={lb.BungeeAnimProgress:R}/src={lsrc:R} norm={lcursor / (lframes - 1f):R} cursor={lcursor:R} frame={lglobalFrame} expectedFrame={lexpectedFrame} clip={Prop(lanim!, "Name")}";
                }
                if (lchilled) { loopChilledOk = lok; loopChilledFramesOk = lframesOk; loopChilledFinal = $"p={lb.BungeeAnimProgress:R}/src={lsrc:R} chilled={lb.ChilledTicks} phase={lb.BungeePhase}"; }
                else { loopWarmOk = lok; loopWarmFramesOk = lframesOk; loopWarmFinal = $"p={lb.BungeeAnimProgress:R}/src={lsrc:R} timer={lb.StateTimer} phase={lb.BungeePhase}"; }
                ActorSimulation.DieNoLoot(lb, bridge);
                rt.Step();
            }
            Check("R66 REANIM_LOOP: real Z21 warm AtBottom 299 ticks & chilled-from-landing 299 ticks: every-tick BungeeAnimProgress == float32 add→while subtract1 source model and CurrentGlobalFrame matches model; warm t124 progress≈1.788e-6/frame0 (not 1.999998/frame18), chilled t248 progress≈.9999976/frame18 (not 2.000005/frame0)",
                loopWarmOk && loopChilledOk && loopWarmFramesOk && loopChilledFramesOk,
                $"warm[{loopWarmFinal}] {warm124Report}; chilled[{loopChilledFinal}] {chilled248Report}");

            // ---- R69/R71 REVIEW11-MECH-01: REAL card-planted Chomper/PotatoMine (no manual Column) + Bungee target-column rules ----
            foreach (var rz in combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList())
                ActorSimulation.DieNoLoot(bridge.TryGetActorState(rz)!, bridge);
            rt.Step();
            int R71CardSlot(string seedId)
            {
                for (var csi = 0; csi < rt.BattleCards.Count; csi++)
                    if (rt.BattleCards[csi].SeedId == seedId) return csi;
                return -1;
            }
            ActorInstance? R71PlantCard(string seedId, int col, int row)
            {
                var csi = R71CardSlot(seedId);
                if (csi < 0) return null;
                rt.BattleCards[csi].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
                if (!rt.TryPlant(csi, col, row)) return null;
                var x = 40f + col * 80f;
                var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == rt.BattleCards[csi].ActorId && s.Row == row && MathF.Abs(s.X - x) < 0.6f);
                return snap.Handle == 0 ? null : bridge.TryGetActorState(snap.Handle);
            }
            var r69Chomp = R71PlantCard("CHOMPER", 1, 2);
            var r69ChompReal = r69Chomp is { IsAlive: true, IsPlant: true } && r69Chomp.Column == 0 && PlantStackRules.CellColumn(r69Chomp) == 1 && MathF.Abs(r69Chomp.X - 120f) < 0.6f;
            var r69ChompB = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 120f,
                BoardGeometry.GetZombiePosYBasedOnRow(120f, 2, TerrainKind.Roof), 2, true, false, string.Empty, Array.Empty<string>()));
            var r69Cb = bridge.TryGetActorState(r69ChompB.Id);
            r69Cb.BungeePhase = BungeeComponent.AtBottom; r69Cb.BungeeTargetCol = 1; r69Cb.BungeeTargetPlantHandle = 0;
            r69Cb.Row = 2; r69Cb.X = 120f; r69Cb.Y = BoardGeometry.GetZombiePosYBasedOnRow(120f, 2, TerrainKind.Roof);
            r69Cb.Altitude = 0f; r69Cb.StateTimer = 1000000; r69Cb.BungeeAnimElapsed = 0;
            ActorTarget r69ChompTarget = default; ActorTarget r69ChompOtherTarget = default;
            var r69ChompQuerySame = r69Chomp is not null && bridge.TryGetZombieTargetInAttackRect(r69Chomp, r69Chomp.X + 80f, r69Chomp.X + 120f, 0f, 60f, out r69ChompTarget);
            r69Cb.BungeeTargetCol = 0;
            var r69ChompQueryOther = r69Chomp is not null && bridge.TryGetZombieTargetInAttackRect(r69Chomp, r69Chomp.X + 80f, r69Chomp.X + 120f, 0f, 60f, out r69ChompOtherTarget);
            r69Cb.BungeeTargetCol = 1;
            rt.Step();
            var r69ChompOk = r69ChompReal && r69Chomp is not null && !r69ChompQuerySame && r69ChompQueryOther && r69Chomp.State == MeleeConsumeComponent.StateReady && r69Chomp.TargetHandle == 0 &&
                r69Cb.IsAlive && r69Cb.BungeePhase == BungeeComponent.AtBottom && r69Cb.BungeeTargetCol == 1;
            Check("R69/R71 REAL CARD-planted Chomper at cell(1,2): ActorInstance.Column stays0 but X-derived CellColumn=1; targetCol==1 Bungee query false and Chomper stays READY/TargetHandle0 after Step (no bite); targetCol0 control query true; no manual Column mutation",
                r69ChompOk,
                $"planted={r69Chomp is not null} real={r69ChompReal} colField={r69Chomp?.Column} cellCol={(r69Chomp is null ? -1 : PlantStackRules.CellColumn(r69Chomp))} x={F(r69Chomp?.X ?? -1)} sameColQuery={r69ChompQuerySame} sameTarget={(r69ChompQuerySame ? r69ChompTarget.Handle : 0)} otherColQuery={r69ChompQueryOther} otherTarget={(r69ChompQueryOther ? r69ChompOtherTarget.Handle : 0)} chompState={r69Chomp?.State} chompTarget={r69Chomp?.TargetHandle} bTargetCol={r69Cb.BungeeTargetCol} bPhase={r69Cb.BungeePhase} bAlive={r69Cb.IsAlive} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            await Shot("03j_chomper_does_not_bite_bungee");
            ActorSimulation.DieNoLoot(r69Cb, bridge);
            if (r69Chomp is { IsAlive: true }) ActorSimulation.ApplyDamage(r69Chomp, 999999, DamageKind.Shovel, bridge);
            rt.Step();

            var r69Mine = R71PlantCard("POTATO_MINE", 1, 3);
            var r69MineReal = r69Mine is { IsAlive: true, IsPlant: true } && r69Mine.Column == 0 && PlantStackRules.CellColumn(r69Mine) == 1 && MathF.Abs(r69Mine.X - 120f) < 0.6f;
            if (r69Mine is not null) { r69Mine.State = ProximityMineComponent.StateArmed; r69Mine.StateTimer = 0; } // harness shortens the real card's burial arming only
            var r69MineB = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 40f,
                BoardGeometry.GetZombiePosYBasedOnRow(40f, 3, TerrainKind.Roof), 3, true, false, string.Empty, Array.Empty<string>()));
            var r69Mb = bridge.TryGetActorState(r69MineB.Id);
            r69Mb.BungeePhase = BungeeComponent.AtBottom; r69Mb.BungeeTargetCol = 0; r69Mb.BungeeTargetPlantHandle = 0;
            r69Mb.Row = 3; r69Mb.X = 40f; r69Mb.Y = BoardGeometry.GetZombiePosYBasedOnRow(40f, 3, TerrainKind.Roof);
            r69Mb.Altitude = 0f; r69Mb.StateTimer = 1000000; r69Mb.BungeeAnimElapsed = 0;
            ActorTarget r69MineTarget = default; ActorTarget r69MineOtherTarget = default;
            var r69MineQueryAdj = r69Mine is not null && bridge.TryGetZombieTargetInRange(r69Mine, r69Mine.X, r69Mine.X + 55f, 30f, out r69MineTarget);
            r69Mb.BungeeTargetCol = 1;
            var r69MineQuerySame = r69Mine is not null && bridge.TryGetZombieTargetInRange(r69Mine, r69Mine.X, r69Mine.X + 55f, 30f, out r69MineOtherTarget);
            r69Mb.BungeeTargetCol = 0;
            rt.Step();
            var r69MineOk = r69MineReal && r69Mine is not null && !r69MineQueryAdj && r69MineQuerySame && r69Mine.IsAlive && r69Mine.State == ProximityMineComponent.StateArmed &&
                r69Mb.IsAlive && r69Mb.BungeePhase == BungeeComponent.AtBottom && r69Mb.Health == r69Mb.MaxHealth && r69Mb.BungeeTargetCol == 0;
            Check("R69/R71 REAL CARD-planted armed Potato Mine at cell(1,3): Column stays0 but CellColumn=1; adjacent-left-col Bungee targetCol0 query false and real Step does NOT explode mine/kill Bungee; targetCol1 control query true; no manual Column mutation",
                r69MineOk,
                $"planted={r69Mine is not null} real={r69MineReal} colField={r69Mine?.Column} cellCol={(r69Mine is null ? -1 : PlantStackRules.CellColumn(r69Mine))} x={F(r69Mine?.X ?? -1)} adjQuery={r69MineQueryAdj} sameColQuery={r69MineQuerySame} sameColTarget={(r69MineQuerySame ? r69MineOtherTarget.Handle : 0)} mineAlive={r69Mine?.IsAlive} mineState={r69Mine?.State} bAlive={r69Mb.IsAlive} bHp={r69Mb.Health}/{r69Mb.MaxHealth} bTargetCol={r69Mb.BungeeTargetCol} bPhase={r69Mb.BungeePhase}");
            await Shot("03k_potato_mine_ignores_adjacent_bungee");
            ActorSimulation.DieNoLoot(r69Mb, bridge);
            if (r69Mine is { IsAlive: true }) ActorSimulation.ApplyDamage(r69Mine, 999999, DamageKind.Shovel, bridge);
            rt.Step();

            // ---- R71 REVIEW11-MECH-02: REAL card-planted Blover DOINGSPECIAL disappears while held (pre-gate countdown), ability timer frozen ----
            var r71Blover = R71PlantCard("BLOVER", 1, 1);
            var r71BloverReal = r71Blover is { IsAlive: true, IsPlant: true } && r71Blover.Column == 0 && PlantStackRules.CellColumn(r71Blover) == 1;
            var r71DoSpecialGuard = 0;
            while (r71Blover is { IsAlive: true } && r71Blover.State != BloverComponent.StateDoingSpecial && r71DoSpecialGuard++ < 120) rt.Step();
            var r71DoSpecial = r71Blover is { State: BloverComponent.StateDoingSpecial } && r71Blover.StateTimer == 0 && r71Blover.SquishDisappearCountdown == 200;
            var r71Bh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 120f,
                BoardGeometry.GetZombiePosYBasedOnRow(120f, 1, TerrainKind.Roof), 1, true, false, string.Empty, Array.Empty<string>()));
            var r71Bb = bridge.TryGetActorState(r71Bh.Id);
            r71Bb.BungeePhase = BungeeComponent.AtBottom; r71Bb.BungeeTargetCol = 1; r71Bb.BungeeTargetPlantHandle = 0;
            r71Bb.Row = 1; r71Bb.X = 120f; r71Bb.Y = BoardGeometry.GetZombiePosYBasedOnRow(120f, 1, TerrainKind.Roof);
            r71Bb.Altitude = 0f; r71Bb.StateTimer = 150; r71Bb.BungeeAnimElapsed = 0;
            for (var r71i = 0; r71i < 150; r71i++) rt.Step();
            var r71GrabOk = r71Bb.BungeePhase == BungeeComponent.Grabbing && r71Bb.BungeeTargetPlantHandle == r71Blover?.Handle && r71Blover is not null && r71Blover.OnBungeeState == 1;
            var r71GrabStateTimer = r71Blover?.StateTimer ?? -1; var r71GrabCd = r71Blover?.SquishDisappearCountdown ?? -1; var r71GrabBungeePhase = r71Bb.BungeePhase;
            var r71CdSeq = new List<int>();
            for (var r71i = 0; r71i < 51 && r71Blover is not null; r71i++)
            {
                rt.Step();
                r71CdSeq.Add(r71Blover.SquishDisappearCountdown);
            }
            var r71DeadOk = r71Blover is not null && r71Blover.SquishDisappearCountdown == -1 && r71Blover.StateTimer == r71GrabStateTimer && r71CdSeq.Count == 51 &&
                r71CdSeq.Take(50).SequenceEqual(Enumerable.Range(1, 50).Select(j => 50 - j)) && r71CdSeq[50] == -1 &&
                (r71Blover.RemoveRequested || !r71Blover.IsAlive || !bridge.TryGetActorState((int)r71Blover.Handle).IsAlive);
            var r71StillGrabbingAtDeath = r71Bb.IsAlive && r71Bb.BungeePhase == BungeeComponent.Grabbing;
            Check("R71 REAL CARD Blover at(1,1): natural DOINGSPECIAL cd200; Bungee AtBottom StateTimer150 grabs same tick plant pre-gate cd=50; while held Grabbing cd decrements 49..0 then -1/Die at +51 (not frozen, not delayed to BungeeDie), while StateTimer (ability tail) stays frozen and Bungee still Grabbing",
                r71BloverReal && r71DoSpecial && r71GrabOk && r71CdSeq.Count == 51 && r71GrabCd == 50 && r71DeadOk && r71StillGrabbingAtDeath,
                $"planted={r71Blover is not null} real={r71BloverReal} colField={r71Blover?.Column} cellCol={(r71Blover is null ? -1 : PlantStackRules.CellColumn(r71Blover))} doSpecial={r71DoSpecial} guard={r71DoSpecialGuard} grab={r71GrabOk} grabPhase={r71GrabBungeePhase} cdAtGrab={r71GrabCd} stateTimerAtGrab={r71GrabStateTimer} cdSeq=[{string.Join(",", r71CdSeq)}] deadOk={r71DeadOk} bAlive={r71Bb.IsAlive} bPhase={r71Bb.BungeePhase} removeReq={r71Blover?.RemoveRequested} plantAlive={r71Blover?.IsAlive} stillGrabbingAtDeath={r71StillGrabbingAtDeath}");
            await Shot("03l_held_blover_pregate_countdown_dead_while_grabbing");
            ActorSimulation.DieNoLoot(r71Bb, bridge);
            rt.Step();

            // ---- R71 REVIEW11-MECH-03: source plants-before-zombies tick order even when Bungee is older than a newly card-planted Cabbage ----
            var r71OrderB = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 200f,
                BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof), 0, true, false, string.Empty, Array.Empty<string>()));
            var r71Ob = bridge.TryGetActorState(r71OrderB.Id);
            r71Ob.BungeePhase = BungeeComponent.AtBottom; r71Ob.BungeeTargetCol = 2; r71Ob.BungeeTargetPlantHandle = 0;
            r71Ob.Row = 0; r71Ob.X = 200f; r71Ob.Y = BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof);
            r71Ob.Altitude = 0f; r71Ob.StateTimer = 0; r71Ob.BungeeAnimElapsed = 0;
            rt.BattleCards[slot].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
            var r71CabbagePlanted = rt.TryPlant(slot, 2, 0);
            var r71CabSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 0 && MathF.Abs(s.X - 200f) < 0.6f);
            var r71Cab = r71CabSnap.Handle == 0 ? null : bridge.TryGetActorState(r71CabSnap.Handle);
            if (r71Cab is not null) r71Cab.AttackCooldown = 10;
            var r71OldBungeeFirst = r71Cab is not null && r71Ob.Handle < r71Cab.Handle;
            rt.Step();
            var r71OrderOk = r71CabbagePlanted && r71Cab is not null && r71OldBungeeFirst && r71Cab.OnBungeeState == 1 && r71Cab.AttackCooldown == 9 &&
                r71Ob.BungeePhase == BungeeComponent.Grabbing && r71Ob.BungeeTargetPlantHandle == r71Cab.Handle;
            Check("R71 plants-before-zombies tick: older Bungee(handle<spawned-later Cabbage) AtBottom StateTimer0 targetCol2(row0), then REAL CARD Cabbage planted on pot(2,0) with cooldown10; one Step => Cabbage ticks first 10→9 then is grabbed OnBungeeState1; Bungee Grabbing targets it (not insertion-order lost tick)",
                r71OrderOk,
                $"planted={r71CabbagePlanted} oldBungeeFirst={r71OldBungeeFirst} bH={r71Ob.Handle} cabH={r71Cab?.Handle} cooldown={r71Cab?.AttackCooldown} onBungee={r71Cab?.OnBungeeState} bPhase={r71Ob.BungeePhase} bTarget={r71Ob.BungeeTargetPlantHandle} cabX={F(r71Cab?.X ?? -1)} colField={r71Cab?.Column} cellCol={(r71Cab is null ? -1 : PlantStackRules.CellColumn(r71Cab))}");
            ActorSimulation.DieNoLoot(r71Ob, bridge);
            if (r71Cab is { IsAlive: true }) ActorSimulation.ApplyDamage(r71Cab, 999999, DamageKind.Shovel, bridge);
            rt.Step();

            // ---- R52 MECH-01/02: grabbed empty pot denies planting; frozen Bungee state stops; Rising pot NotOnGround; thaw resumes ----

            // ---- R52 MECH-01/02: grabbed empty pot denies planting; frozen Bungee state stops; Rising pot NotOnGround; thaw resumes ----
            var freezePotSnap = pots.First(p => p.Row == 4 && MathF.Abs(p.X - 360f) < 0.6f);
            var fh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 360f,
                BoardGeometry.GetZombiePosYBasedOnRow(360f, 4, TerrainKind.Roof), 4, true, false,
                string.Empty, Array.Empty<string>()));
            var freezeB = bridge.TryGetActorState(fh.Id);
            freezeB.BungeePhase = BungeeComponent.AtBottom; freezeB.BungeeTargetCol = 4; freezeB.BungeeTargetPlantHandle = 0;
            freezeB.Row = 4; freezeB.X = 360f;
            freezeB.Y = BoardGeometry.GetZombiePosYBasedOnRow(360f, 4, TerrainKind.Roof);
            freezeB.Altitude = 0f; freezeB.StateTimer = 0; freezeB.BungeeAnimElapsed = 0;
            rt.Step();
            var freezePot = bridge.TryGetActorState(freezePotSnap.Handle);
            var grabbedEmpty = freezeB.BungeePhase == BungeeComponent.Grabbing && freezePot.OnBungeeState == 1 &&
                freezeB.BungeeTargetPlantHandle == freezePot.Handle &&
                !PlantStackRules.IsNotOnGround(freezePot) &&
                !CanPlantSeedAtProbe(rt, "P_33", 4, 4) && !CanPlantSeedAtProbe(rt, "P_34", 4, 4);
            Check("R52 Grabbing empty pot: OnBungeeState=1 keeps plant in NotOnGround=false but under-pot not live; Cabbage & FlowerPot both rejected",
                grabbedEmpty, $"phase={freezeB.BungeePhase} potState={freezePot.OnBungeeState} notGround={PlantStackRules.IsNotOnGround(freezePot)} veg={CanPlantSeedAtProbe(rt, "P_33", 4, 4)} pot={CanPlantSeedAtProbe(rt, "P_34", 4, 4)}");
            freezeB.IceTrapTicks = 300;
            var fzElapsed = freezeB.BungeeAnimElapsed; var fzPhase = freezeB.BungeePhase; var fzState = freezeB.StateTimer;
            rt.Step();
            var frozenGate = freezeB.BungeePhase == fzPhase && freezeB.BungeeAnimElapsed == fzElapsed && freezeB.StateTimer == fzState && freezePot.OnBungeeState == 1;
            for (var fi = 0; fi < 20; fi++) rt.Step();
            frozenGate &= freezeB.BungeePhase == BungeeComponent.Grabbing && freezeB.BungeeAnimElapsed == fzElapsed && freezePot.OnBungeeState == 1;
            freezeB.IceTrapTicks = 0;
            rt.Step();
            var resumeOk = freezeB.BungeeAnimElapsed == fzElapsed + 1 && freezeB.BungeePhase == BungeeComponent.Grabbing;
            var thawGuard = 0;
            while (freezeB.IsAlive && freezeB.BungeePhase != BungeeComponent.Rising && thawGuard++ < 200) rt.Step();
            var risingPotOk = freezeB.BungeePhase == BungeeComponent.Rising && PlantStackRules.IsNotOnGround(freezePot) &&
                CanPlantSeedAtProbe(rt, "P_34", 4, 4) && !CanPlantSeedAtProbe(rt, "P_33", 4, 4);
            Check("R52 ice-frozen Bungee GRABBING: 21 ticks do not dec counter/advance animation/phase; thaw resumes to Rising; NotOnGround pot leaves cell empty for FlowerPot (veg still needs pot)",
                frozenGate && resumeOk && risingPotOk,
                $"frozenGate={frozenGate} resume={resumeOk} phase={freezeB.BungeePhase} potState={freezePot.OnBungeeState} notGround={PlantStackRules.IsNotOnGround(freezePot)} potCan={CanPlantSeedAtProbe(rt, "P_34", 4, 4)} vegCan={CanPlantSeedAtProbe(rt, "P_33", 4, 4)} thawGuard={thawGuard}");
            var freezeCleanGuard = 0;
            while (freezeB.IsAlive && freezeCleanGuard++ < 200) rt.Step();

            // ---- R52 MECH-04a: Jalapeno/explosion burn on GRABBING Bungee releases empty pot and runs burned-300, no charred/AshDeath ----
            var bgPotSnap = pots.First(p => p.Row == 4 && MathF.Abs(p.X - 280f) < 0.6f);
            var bgh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 280f,
                BoardGeometry.GetZombiePosYBasedOnRow(280f, 4, TerrainKind.Roof), 4, true, false,
                string.Empty, Array.Empty<string>()));
            var burnG = bridge.TryGetActorState(bgh.Id);
            burnG.BungeePhase = BungeeComponent.AtBottom; burnG.BungeeTargetCol = 3; burnG.BungeeTargetPlantHandle = 0;
            burnG.Row = 4; burnG.X = 280f; burnG.Y = BoardGeometry.GetZombiePosYBasedOnRow(280f, 4, TerrainKind.Roof);
            burnG.Altitude = 0f; burnG.StateTimer = 0; burnG.BungeeAnimElapsed = 0;
            rt.Step();
            var bgPot = bridge.TryGetActorState(bgPotSnap.Handle);
            var burnGStart = burnG.BungeePhase == BungeeComponent.Grabbing && bgPot.OnBungeeState == 1;
            var burnGrabbingApplied = ActorSimulation.ApplyBurn(burnG, bridge, DamageKind.Explosion);
            var burnGrabbingNow = burnGrabbingApplied && burnG.IsBurnedPhase && burnG.BurnedPhaseCounter == 300 &&
                !burnG.AshDeathStarted && bgPot.OnBungeeState == 0 && burnG.BungeeTargetPlantHandle == 0;
            for (var bi = 0; bi < 299; bi++) rt.Step();
            var burnStill299 = burnG.IsBurnedPhase && burnG.BurnedPhaseCounter == 1;
            rt.Step();
            Check("R52 Bungee burn GRABBING: BungeeDropPlant resets pot immediately; PHASE_BURNED counter300 (not charred AshDeath), DieWithLoot at300 → removed",
                burnGStart && burnGrabbingNow && burnStill299 && !burnG.IsAlive && bridge.TryGetActorState((int)burnG.Handle) is null,
                $"start={burnGStart} applied={burnGrabbingApplied} burned={burnG.IsBurnedPhase} counter={burnG.BurnedPhaseCounter} ash={burnG.AshDeathStarted} potState={bgPot.OnBungeeState} targetHandle={burnG.BungeeTargetPlantHandle} still299={burnStill299} alive={burnG.IsAlive} registered={bridge.TryGetActorState((int)burnG.Handle) is not null}");

            // ---- R52 MECH-04b: burn on RISING Bungee keeps held plant until burned-300 DieWithLoot -> BungeeDie cleanup kills it ----
            rt.BattleCards[slot].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
            var planted2 = rt.TryPlant(slot, 1, 2);
            var cab2Snap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2 && MathF.Abs(s.X - 120f) < 0.6f);
            var brh = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 120f,
                BoardGeometry.GetZombiePosYBasedOnRow(120f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var burnR = bridge.TryGetActorState(brh.Id);
            burnR.BungeePhase = BungeeComponent.AtBottom; burnR.BungeeTargetCol = 1; burnR.BungeeTargetPlantHandle = 0;
            burnR.Row = 2; burnR.X = 120f; burnR.Y = BoardGeometry.GetZombiePosYBasedOnRow(120f, 2, TerrainKind.Roof);
            burnR.Altitude = 0f; burnR.StateTimer = 0; burnR.BungeeAnimElapsed = 0;
            rt.Step();
            var cab2 = bridge.TryGetActorState(cab2Snap.Handle);
            var burnRGuard = 0;
            while (burnR.IsAlive && burnR.BungeePhase != BungeeComponent.Rising && burnRGuard++ < 200) rt.Step();
            var burnRStart = cab2.OnBungeeState == 2 && burnR.BungeePhase == BungeeComponent.Rising;
            var burnRisingApplied = ActorSimulation.ApplyBurn(burnR, bridge, DamageKind.Explosion);
            var burnRisingKeep = burnRisingApplied && burnR.IsBurnedPhase && cab2.IsAlive && cab2.OnBungeeState == 2 && burnR.BungeeTargetPlantHandle == cab2.Handle;
            for (var bi = 0; bi < 300; bi++) rt.Step();
            Check("R52 Bungee burn RISING: held plant stays attached through burned-300; DieWithLoot→BungeeDie cleanup kills/releases plant, no dangling OnBungeeState",
                planted2 && burnRStart && burnRisingKeep && !burnR.IsAlive && !cab2.IsAlive && cab2.OnBungeeState == 0,
                $"plant2={planted2} start={burnRStart} applied={burnRisingApplied} keepDuringBurn={burnRisingKeep} burnAlive={burnR.IsAlive} plantAlive={cab2.IsAlive} plantState={cab2.OnBungeeState} guard={burnRGuard}");

            // ---- R56 REVIEW3-MECH-01/02: real Grabbing Bungee hit particle layer + ice release; valid target keeps PROJECTILE layer ----
            for (var zi = 0; zi < 2; zi++)
            {
                rt.BattleCards[slot].CooldownTicks = 0; SetFld(rt, "_battleSun", 500);
                var pcol = 2 + zi;
                var okPlant = rt.TryPlant(slot, pcol, 2);
                if (!okPlant) { planted2 = false; }
            }
            foreach (var zi in combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList())
                ActorSimulation.DieNoLoot(bridge.TryGetActorState(zi)!, bridge);
            rt.Step();
            var shooterA = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2 && MathF.Abs(s.X - 200f) < 0.6f);
            var baitB = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2 && MathF.Abs(s.X - 280f) < 0.6f);
            var phv = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 280f,
                BoardGeometry.GetZombiePosYBasedOnRow(280f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var particleBungee = bridge.TryGetActorState(phv.Id);
            var particleNode = actorMap[(long)particleBungee.Handle];
            particleBungee.BungeePhase = BungeeComponent.AtBottom; particleBungee.BungeeTargetCol = 3; particleBungee.BungeeTargetPlantHandle = 0;
            particleBungee.Row = 2; particleBungee.X = 280f; particleBungee.Y = BoardGeometry.GetZombiePosYBasedOnRow(280f, 2, TerrainKind.Roof);
            particleBungee.Altitude = 0f; particleBungee.StateTimer = 0; particleBungee.BungeeAnimElapsed = 0;
            rt.Step();
            particleBungee.IceTrapTicks = 10000; // freeze the valid GRABBING Bungee while the Cabbage hits it (test harness)
            var particleRootZ = (int)Prop(particleNode, "ZIndex")!;
            var bungeeHitLayers = Fld<ProjectileParticleLayer[]>(scene, "_bungeeHitParticleRowLayers");
            var normalHitLayers = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers");
            var bungeeHitLayer = bungeeHitLayers[2];
            var normalHitLayer = normalHitLayers[2];
            var fxBefore = rt.ProjectileParticles.SpawnedEffects;
            var hitFxGuard = 0;
            while (particleBungee.IsAlive && particleBungee.Health >= 450 && hitFxGuard++ < 900) rt.Step();
            var anchoredFx = rt.ProjectileParticles.RenderItems.Where(s => s.AnchorHandle == particleBungee.Handle).ToList();
            var hitLayerOk = particleBungee.Health < 450 && rt.ProjectileParticles.SpawnedEffects > fxBefore &&
                particleRootZ == RowBandZ.Projectile(2) && particleRootZ == 250 &&
                bungeeHitLayer.ZIndex == RowBandZ.At(2, RowBandZ.ProjectileSlot + 3) && bungeeHitLayer.ZIndex > particleRootZ &&
                normalHitLayer.ZIndex == RowBandZ.HitParticle(2) && normalHitLayer.ZIndex < particleRootZ &&
                anchoredFx.Count > 0 && anchoredFx.All(s => bungeeHitLayer.SpriteFilter!(s) && !normalHitLayer.SpriteFilter!(s));
            Check("R56 natural Cabbage hit on real GRABBING Bungee: attached hit particles routed to BungeeHitParticlesRow_2 z=253 > rootZ=250 (normal row layer still245), root layer stays PROJECTILE from valid target",
                hitLayerOk,
                $"shooterA={(shooterA.IsAlive)} baitB={(baitB.IsAlive)} grabState={baitB.OnBungeeState} phase={particleBungee.BungeePhase} flag={particleBungee.BungeeProjectileLayer} rootZ={particleRootZ} hp={particleBungee.Health} fxBefore={fxBefore} fxNow={rt.ProjectileParticles.SpawnedEffects} anchored={anchoredFx.Count} bungeeLayerZ={bungeeHitLayer.ZIndex} normalLayerZ={normalHitLayer.ZIndex} guard={hitFxGuard}");
            await Frames(1);
            await Shot("03e_bungee_grabbing_hit_fx");
            particleBungee.IceTrapTicks = 1;
            rt.Step();
            var parentNode = ((Node)particleNode).GetParent();
            var iceFxNodes = parentNode.GetChildren().OfType<Node>()
                .Where(n => n.Name.ToString().StartsWith("ParticleEffect_ice_trap_release", StringComparison.Ordinal)).ToList();
            var iceFxNode = iceFxNodes.LastOrDefault() as CanvasItem;
            var expectedIceZ = ActorRenderOrderRules.ZombieEffectZ(particleBungee, 0);
            Check("R56/R58 Bungee Grabbing ice thaw event: ICE_TRAP_RELEASE particle z=253 > root250/ARMS252 but strictly < targetAbs254 (target now drawn after attached particle)",
                iceFxNode is not null && iceFxNode.ZIndex == expectedIceZ && expectedIceZ > particleRootZ &&
                expectedIceZ < ActorRenderOrderRules.BungeeTargetZIndex(2) && particleBungee.IceTrapTicks == 0,
                $"iceFx={iceFxNode is not null} iceZ={iceFxNode?.ZIndex} expected={expectedIceZ} rootZ={particleRootZ} targetAbs={ActorRenderOrderRules.BungeeTargetZIndex(2)} iceTicks={particleBungee.IceTrapTicks} count={iceFxNodes.Count}");
            ActorSimulation.DieNoLoot(particleBungee, bridge);
            rt.Step();

            // ---- R58 REVIEW4-MECH-01/O1 + VIS4-01: initial-layer Bungee hit/thaw vs ordinary Z_01 shadow and paper target ----
            var ih = rt.Bridge.Spawn(new ActorSpawnRequest("Z_21", 440f,
                BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, true, false,
                string.Empty, Array.Empty<string>()));
            var initB = bridge.TryGetActorState(ih.Id);
            var initNode = actorMap[(long)initB.Handle];
            initB.BungeePhase = BungeeComponent.AtBottom; initB.BungeeTargetCol = 5; initB.BungeeTargetPlantHandle = 0;
            initB.Row = 2; initB.X = 440f; initB.Y = BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof);
            initB.Altitude = 0f; initB.StateTimer = 0; initB.BungeeAnimElapsed = 0; initB.IceTrapTicks = 10000;
            rt.Step(); // frozen AtBottom, empty target remains initial layer
            var initRootZ = (int)Prop(initNode, "ZIndex")!;
            var initSprite = Prop(initNode, "Sprite") as Node2D;
            var initArms = PrivField(initNode, "_bungeeArmsPlayer") as Node2D;
            var initArmsAbs = initRootZ + (int)Prop(initSprite, "ZIndex")! + (initArms?.ZIndex ?? 0);
            var z01h = rt.Bridge.Spawn(new ActorSpawnRequest("Z_01", 445f,
                BoardGeometry.GetZombiePosYBasedOnRow(445f, 2, TerrainKind.Roof), 2, false, false,
                string.Empty, Array.Empty<string>()));
            var z01 = bridge.TryGetActorState(z01h.Id);
            await Frames(2);
            var initShadowItems = Fld<List<GroundShadowItem>>(bridge, "_groundShadowItems");
            var z01Shadow = initShadowItems.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie && !i.BungeeShadow &&
                i.Row == 2 && MathF.Abs(i.X - (z01.X + 23f)) < 0.1f && MathF.Abs(i.Y - (z01.Y + 92f)) < 0.1f);
            var z01ShadowRect = new Rect2(z01Shadow.X, z01Shadow.Y, 86f, 36f);
            var bungeeBodyRect = new Rect2(initB.X - 20f, initB.Y + 22f, 110f, 94f);
            var initShadowBelowOk = initRootZ == RowBandZ.BungeeInitial(2) && initRootZ < RowBandZ.Plant(2) &&
                initArmsAbs == RowBandZ.BungeeInitial(2) + 2 &&
                normalShadowLayer2.ZIndex == RowBandZ.GroundShadow(2) && normalShadowLayer2.ZIndex > RowBandZ.Grave(2) &&
                normalShadowLayer2.ZIndex < initRootZ && bungeeShadowLayer2.ZIndex < initRootZ &&
                z01ShadowRect.Intersects(bungeeBodyRect);
            Check("R58 initial Bungee AtBottom (frozen, alt0): normal GroundShadowRow_2 = GroundShadow(191) > Grave(190) and < BungeeInitial root193 / cargo194 / ARMS195; ordinary Z_01 shadow rect overlaps Bungee body yet is below it",
                initShadowBelowOk,
                $"initRootZ={initRootZ} initArmsAbs={initArmsAbs} normalShadowZ={normalShadowLayer2.ZIndex} graveZ={RowBandZ.Grave(2)} bungeeShadowZ={bungeeShadowLayer2.ZIndex} plantZ={RowBandZ.Plant(2)} z01Shadow=({F(z01Shadow.X)},{F(z01Shadow.Y)})+86x36 body=({F(bungeeBodyRect.Position.X)},{F(bungeeBodyRect.Position.Y)})+110x94 intersects={z01ShadowRect.Intersects(bungeeBodyRect)}");
            await Shot("03f_bungee_initial_z01_shadow_on");
            normalShadowLayer2.Visible = false;
            await Frames(2);
            await Shot("03f_bungee_initial_z01_shadow_off");
            normalShadowLayer2.Visible = true;
            await Frames(2);
            var initialHitLayers = Fld<ProjectileParticleLayer[]>(scene, "_bungeeInitialHitParticleRowLayers");
            var initHitLayer = initialHitLayers[2];
            var initFxBefore = rt.ProjectileParticles.SpawnedEffects;
            var initHitGuard = 0;
            while (initB.IsAlive && initB.Health >= 450 && initHitGuard++ < 1200) rt.Step();
            var initAnchored = rt.ProjectileParticles.RenderItems.Where(s => s.AnchorHandle == initB.Handle).ToList();
            var initHitOk = initB.Health < 450 && rt.ProjectileParticles.SpawnedEffects > initFxBefore &&
                initHitLayer.ZIndex == RowBandZ.BungeeInitialHit(2) && initHitLayer.ZIndex > initArmsAbs &&
                initHitLayer.ZIndex < RowBandZ.Plant(2) && initHitLayer.ZIndex > normalShadowLayer2.ZIndex &&
                initAnchored.Count > 0 && initAnchored.All(s => initHitLayer.SpriteFilter!(s) && !normalHitLayer.SpriteFilter!(s) && !bungeeHitLayer.SpriteFilter!(s));
            Check("R58 initial-layer Bungee hit by real Cabbage: BungeeInitialHitParticlesRow_2 z=196 > shadows191/192, root193, ARMS195; < plant200; normal/Bungee-projectile hit filters reject; anchored sprites routed initial layer",
                initHitOk,
                $"initPhase={initB.BungeePhase} flag={initB.BungeeProjectileLayer} root={initRootZ} arms={initArmsAbs} hp={initB.Health} fxBefore={initFxBefore} fxNow={rt.ProjectileParticles.SpawnedEffects} anchored={initAnchored.Count} initHitZ={initHitLayer.ZIndex} normalShadowZ={normalShadowLayer2.ZIndex} bungeeShadowZ={bungeeShadowLayer2.ZIndex} plant={RowBandZ.Plant(2)} guard={initHitGuard}");
            var iceNodesBeforeThaw = parentNode.GetChildren().OfType<Node>().Select(n => n.GetInstanceId()).ToHashSet();
            var initIceBefore = initB.IceTrapTicks;
            initB.IceTrapTicks = 1;
            rt.Step();
            var initNewChildren = parentNode.GetChildren().OfType<Node>()
                .Where(n => !iceNodesBeforeThaw.Contains(n.GetInstanceId())).ToList();
            // Duplicate sibling name makes Godot auto-rename the newly added particle node to
            // @Node2D@N (the old Grabbing thaw node is still alive at z253); select the new child.
            var initIceNodes = initNewChildren.OfType<CanvasItem>().ToList();
            var initIceFx = initIceNodes.LastOrDefault();
            var initExpectedIceZ = ActorRenderOrderRules.ZombieEffectZ(initB, 0);
            Check("R58 initial-layer thaw ICE_TRAP_RELEASE: event z=197 > BungeeInitialHit196 > ARMS195 > shadows191/192 > root193, but < plant200 and < targetAbs254",
                initIceFx is not null && initExpectedIceZ == RowBandZ.BungeeInitialEffect(2) && initIceFx.ZIndex == initExpectedIceZ &&
                initIceFx.ZIndex > initHitLayer.ZIndex && initIceFx.ZIndex > initArmsAbs && initIceFx.ZIndex < RowBandZ.Plant(2) &&
                initIceFx.ZIndex < ActorRenderOrderRules.BungeeTargetZIndex(2),
                $"initIce={initIceFx is not null} iceZ={initIceFx?.ZIndex} expected={initExpectedIceZ} iceBefore={initIceBefore} iceNow={initB.IceTrapTicks} phase={initB.BungeePhase} flag={initB.BungeeProjectileLayer} hitLayerZ={initHitLayer.ZIndex} rootZ={initRootZ} armsZ={initArmsAbs} normalShadowZ={normalShadowLayer2.ZIndex} plantZ={RowBandZ.Plant(2)} targetAbs={ActorRenderOrderRules.BungeeTargetZIndex(2)} newChildren=[{string.Join(",", initNewChildren.Select(n => n.Name.ToString() + ":z" + ((n as CanvasItem)?.ZIndex ?? -999))) }]");
            await Frames(1);
            await Shot("03g_bungee_initial_hit_thaw_above_shadow");
            ActorSimulation.DieNoLoot(initB, bridge);
            var z01State = bridge.TryGetActorState(z01h.Id);
            if (z01State is { IsAlive: true }) ActorSimulation.DieNoLoot(z01State, bridge);
            rt.Step();
            foreach (var handleA in new[] { shooterA.Handle, baitB.Handle })
            {
                var stA = bridge.TryGetActorState(handleA);
                if (stA is { IsAlive: true }) ActorSimulation.ApplyDamage(stA, 99999, DamageKind.Shovel, bridge);
            }
            rt.Step();

            var planBungee = true;
            foreach (var w in new[] { 5, 9 })
            {
                var hit = false;
                foreach (var t in rt.WaveZombiePlan[w])
                    if (rt.Bridge.TryGetActorIdForZombie(t, out var aid) && aid == "Z_21") hit = true;
                if (!hit) planBungee = false;
            }
            Check("5-1 wave plan contains Z_21 BUNGEE at budget indices 5 and 9", planBungee,
                $"plan5=[{string.Join(",", rt.WaveZombiePlan[5])}] plan9=[{string.Join(",", rt.WaveZombiePlan[9])}]");
            var bungeeWaves = new HashSet<int>();
            var waveGuard = 0;
            while (rt.Phase == LevelPhase.Battle && !rt.LevelAwardActive && rt.WaveIndex < rt.WaveCount && waveGuard++ < 250000)
            {
                rt.Step();
                var now = combat.SnapshotActors();
                if (now.Any(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_21"))
                    bungeeWaves.Add(Math.Clamp(rt.WaveIndex - 1, 0, rt.WaveCount - 1));
                if (rt.WaveIndex < rt.WaveCount)
                    foreach (var z in now.Where(s => s.IsZombie && s.IsAlive).ToList())
                        combat.KillActorWithLoot(z.Handle);
            }
            Check("natural 5-1 wave table reaches final wave index 10; BUNGEE observed live at wave5 and plan contains 5/9",
                rt.WaveIndex == 10 && rt.WaveCount == 10 && planBungee && bungeeWaves.Contains(5),
                $"waveIndex={rt.WaveIndex} waveGuard={waveGuard} bungeeWaves=[{string.Join(",", bungeeWaves.OrderBy(x => x))}] phase={rt.Phase}");
            Check("final wave spawned real living zombies (before sky drop; 200-tick delay scheduled)",
                rt.AliveEnemyZombieCount > 0 && rt.FinalWaveGraveRiseCountdown > 0 && rt.SkyDropSpawnedCount == 0,
                $"alive={rt.AliveEnemyZombieCount} rise={rt.FinalWaveGraveRiseCountdown} sky={rt.SkyDropSpawnedCount}");

            var skyGuard = 0;
            while (rt.SkyDropSpawnedCount < 2 && skyGuard++ < 300 && rt.Phase == LevelPhase.Battle)
            {
                rt.Step();
                // Final-wave followers are released one per stagger tick; observe the forced wave9
                // BUNGEE while it is genuinely live (before the +200t sky-drop carriers exist).
                if (rt.SkyDropSpawnedCount == 0 && rt.WaveIndex == 10 && rt.PendingWaveSpawnCount > 0 &&
                    combat.SnapshotActors().Any(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_21"))
                    bungeeWaves.Add(9);
            }
            Check("wave9 final-wave forced BUNGEE observed live before sky-drop carriers spawn",
                bungeeWaves.Contains(9), $"bungeeWaves=[{string.Join(",", bungeeWaves.OrderBy(x => x))}] pending={rt.PendingWaveSpawnCount}");
            rt.Step(); // let the newly dropped actors sync their carried visual once
            var carriers = rt.SkyDropCarrierHandles.Select(h => bridge.TryGetActorState(h)).ToList();
            var drops = rt.SkyDropDroppedHandles.Select(h => bridge.TryGetActorState(h)).ToList();
            var skyValid = rt.SkyDropSpawnedCount == 2 && carriers.Count == 2 && carriers.All(c => c is not null) &&
                drops.Count == 2 && drops.All(d => d is not null) &&
                carriers.All(c => c!.IsBungeeZombie && c.BungeePhase == BungeeComponent.Diving && c.Altitude > 2500f &&
                    c.BungeeRelatedHandle != 0 && c.Row is >= 0 and <= 4) &&
                drops.All(d => d!.BungeeDropImmune && d.IsZombie && d.IsAlive && d.Row is >= 0 and <= 4) &&
                carriers.Zip(drops, (c, d) => (int)c!.BungeeTargetCol is >= 4 and <= 8 && MathF.Abs((c.X - 15f) - d!.X) < 0.01f).All(ok => ok);
            Check("last wave +200t sky drop: 2 BUNGEE carriers Diving alt>2500 with related dropped zombie immune, cells x4..8 y0..4",
                skyValid, $"sky={rt.SkyDropSpawnedCount} guard={skyGuard} carriers=[{string.Join(",", carriers.Select(c => c is null ? "null" : $"ph{c.BungeePhase}/alt{F(c.Altitude)}/col{c.BungeeTargetCol}"))}] drops=[{string.Join(",", drops.Select(d => d is null ? "null" : $"imm{d.BungeeDropImmune}/x{F(d.X)}"))}]");
            var cargoSprites = drops.Select(d =>
            {
                var node = actorMap[d!.Handle];
                return node.GetType().GetProperty("Sprite", Flags)?.GetValue(node) as CanvasItem;
            }).ToList();
            var carrierSprites = carriers.Select(c =>
            {
                var node = actorMap[c!.Handle];
                return node.GetType().GetProperty("Sprite", Flags)?.GetValue(node) as CanvasItem;
            }).ToList();
            Check("R50 carried cargo ActorSprite visible/follows carrier altitude, carrier anim_raise used for sky drop",
                cargoSprites.All(s => s is { Visible: true }) && carrierSprites.All(s => s is { Visible: true }) &&
                drops.All(d => d!.BungeeCarrierHandle != 0) && carriers.All(c => c!.BungeeRelatedHandle != 0),
                $"cargoVisible=[{string.Join(",", cargoSprites.Select(s => s?.Visible))}] carrierVisible=[{string.Join(",", carrierSprites.Select(s => s?.Visible))}] handles=[{string.Join(",", drops.Select(d => d!.BungeeCarrierHandle))}]")
            ;
            var bungeeAuxOk = true; var bungeeAuxDetail = "";
            var carrierNodes = carriers.Select(c => actorMap[c!.Handle]).ToList();
            var dropNodes = drops.Select(d => actorMap[d!.Handle]).ToList();
            for (var bi = 0; bi < carriers.Count; bi++)
            {
                var cn = carrierNodes[bi]; var cs = carrierSprites[bi];
                var cord = PrivField(cn, "_bungeeCordNode") as Node2D;
                var arms = PrivField(cn, "_bungeeArmsPlayer") as Node2D;
                var tgt = PrivField(cn, "_bungeeTargetNode") as CanvasItem;
                var body = Prop(cs, "Body");
                var hiddenSet = Prop(body, "HiddenTracks") as System.Collections.IEnumerable;
                var hiddenCount = hiddenSet?.Cast<object>().Count() ?? 0;
                var carrierRow = carriers[bi]!.Row;
                var carrierZ = (int)Prop(cn, "ZIndex")!;
                var cargoZ = (int)Prop(dropNodes[bi], "ZIndex")!;
                var spriteZ = (int)Prop(cs, "ZIndex")!;
                var armsAbs = carrierZ + spriteZ + (arms?.ZIndex ?? 0);
                var targetAbs = carrierZ + (tgt?.ZIndex ?? 0);
                // R54 W5R2-MECH-02: initial Bungee layer is below plants (-3 grave slot + cargo/arms +1/+2),
                // not the ordinary zombie body slot; target is independent at projectile-band +1 equivalent.
                bungeeAuxOk &= cord is not null && cord.Visible && Prop(cord, "CordTexture") is Texture2D &&
                    arms is not null && arms.ZIndex == 2 && arms.GetParent() == cs &&
                    tgt is not null && Prop(tgt, "Texture") is Texture2D && !tgt.Visible &&
                    hiddenCount >= 4 &&
                    carrierZ == RowBandZ.BungeeInitial(carrierRow) && carrierZ < RowBandZ.Plant(carrierRow) &&
                    cargoZ == carrierZ + 1 && armsAbs == carrierZ + 2 && armsAbs < RowBandZ.Plant(carrierRow) &&
                    targetAbs == ActorRenderOrderRules.BungeeTargetZIndex(carrierRow) && targetAbs > armsAbs;
                bungeeAuxDetail += $"c{bi}:cord={cord?.Visible}/tex{Prop(cord, "CordTexture") is Texture2D} armsZ={arms?.ZIndex}/parent{arms?.GetParent() == cs} armsAbs={armsAbs} hidden={hiddenCount} target={tgt?.Visible} targetAbs={targetAbs} carrierZ={carrierZ} cargoZ={cargoZ} plantZ={RowBandZ.Plant(carrierRow)}; ";
            }
            Check("R52 Bungee aux: cord texture/node visible, paper target hidden with cargo, ARMS overlay group z+2 with base arms hidden, cargo z+1",
                bungeeAuxOk, bungeeAuxDetail);
            await Frames(2);
            var shItems = Fld<List<GroundShadowItem>>(bridge, "_groundShadowItems");
            var bungeeShadowOk = carriers.All(c => c is not null && shItems.Any(i =>
                i.Kind == GroundShadowKind.Zombie && i.Row == c.Row &&
                MathF.Abs(i.X - (c.X - 7f)) < 0.1f && MathF.Abs(i.Y - (c.Y + 92f)) < 0.1f &&
                MathF.Abs(i.ScaleX - 0.1f) < 0.001f && MathF.Abs(i.ScaleY - 0.1f) < 0.001f));
            Check("R54 Bungee altitude shadow: itemX == state.X-7 (GetDrawPos -18 accounted), pinned Y+92, high-alt scale .1 (2000→100 .1→1.5)",
                bungeeShadowOk, $"items={shItems.Count} carriers=[{string.Join(";", carriers.Select(c => c is null ? "null" : $"row{c.Row} alt{F(c.Altitude)} X{F(c.X)} Y{F(c.Y)}"))}] bshadow=[{string.Join(";", shItems.Where(i => i.Kind == GroundShadowKind.Zombie).Take(8).Select(i => $"r{i.Row}@{F(i.X)},{F(i.Y)} s{F(i.ScaleX)}"))}]");
            await Shot("04_bungee_sky_drop");
            var dropGuard = 0; var released = false; var carrierRising = false; var releasedDrops = 0; var midShot = false;
            while (dropGuard++ < 800 && rt.Phase == LevelPhase.Battle && !released)
            {
                rt.Step();
                if (!midShot && carriers.Any(c => c is { IsAlive: true } && c.Altitude < 150f))
                {
                    midShot = true;
                    await Shot("04b_bungee_descending");
                }
                foreach (var d in drops)
                {
                    if (d is { IsAlive: true, BungeeDropImmune: false } && d.Phase == ActorPhase.Walking) released = true;
                }
                if (released)
                {
                    releasedDrops = drops.Count(d => d is { IsAlive: true, BungeeDropImmune: false });
                    carrierRising = carriers.Any(c => c is { IsAlive: true, BungeePhase: BungeeComponent.Rising });
                }
            }
            Check("Bungee landing releases dropped cargo: dropImmune false, Phase Walking, carrier Rising (within 800t)",
                released && releasedDrops >= 1 && carrierRising,
                $"released={released} drops={releasedDrops} carrierRising={carrierRising} guard={dropGuard}");

            var clearGuard = 0;
            while (rt.Phase == LevelPhase.Battle && !rt.LevelAwardActive && clearGuard++ < 5000)
            {
                foreach (var z in combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList())
                    combat.KillActorWithLoot(z);
                rt.Step();
            }
            Check("5-1 final wave cleared → WinLevel seed award FLOWER_POT active",
                rt.Phase == LevelPhase.Battle && rt.LevelAwardActive && rt.LevelAwardKind == "seed" &&
                rt.LevelAwardSeedId == "FLOWER_POT" && ReferenceEquals(rt.LevelAwardReward, rt.Definition.Reward),
                $"phase={rt.Phase} active={rt.LevelAwardActive} kind={rt.LevelAwardKind} seed={rt.LevelAwardSeedId} clearGuard={clearGuard}");
            await Shot("05_flower_pot_seed_packet");
            var awardLandGuard = 0;
            while (!rt.LevelAwardLanded && rt.LevelAwardActive && awardLandGuard++ < 900) rt.Step();
            var collected = rt.LevelAwardLanded && rt.CollectLevelAward();
            var wonAt = -1;
            for (var t = 1; t <= 700; t++) { rt.Step(); if (rt.Phase == LevelPhase.Won) { wonAt = t; break; } }
            Check("FLOWER_POT seed packet lands and real CollectLevelAward→600t fade→Phase.Won",
                collected && wonAt == 600 && rt.Phase == LevelPhase.Won && !rt.LevelAwardActive,
                $"landed={rt.LevelAwardLanded} landedTicks={rt.LevelAwardLandedTicks} collected={collected} wonAt={wonAt} phase={rt.Phase}");
            await Frames(8);
            var saved = ReadProfile(profilePath);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            Check("5-1 completion persists Level41→42 and unlock FLOWER_POT once; AdventureFinished false",
                persisted && saved.Level == 42 && saved.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase) &&
                saved.Unlocks.Count(u => string.Equals(u, "FLOWER_POT", StringComparison.OrdinalIgnoreCase)) == 1 &&
                !saved.AdventureFinished && (def.Completion?.FinishesAdventure ?? false) == false,
                $"persisted={persisted} level={saved.Level} hasPot={saved.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase)} finish={saved.AdventureFinished}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(3);
            var screenLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
            var awardSeed = (string?)typeof(LevelScene).GetProperty("AwardSeedId", Flags)?.GetValue(scene) ?? string.Empty;
            var loc = scene.GetType().GetField("_loc", Flags)!.GetValue(scene)!;
            var title = (string)(typeof(LevelScene).GetMethod("AwardTitleFor", Flags)!.Invoke(null, new object?[] { loc, def.Reward }) ?? string.Empty);
            var plantName = (string)(typeof(LevelScene).GetMethod("AwardPlantNameFor", Flags)!.Invoke(null, new object?[] { loc, "FLOWER_POT" }) ?? string.Empty);
            Check("AwardScreen shows FLOWER_POT unlock (NEW PLANT title, plant name, overlay visible after fade-in)",
                rt.Phase == LevelPhase.Won && rt.AwardScreenTicks >= 180 && screenLayer?.Visible == true &&
                string.Equals(awardSeed, "FLOWER_POT", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(plantName) && title.Contains("NEW PLANT", StringComparison.OrdinalIgnoreCase),
                $"ticks={rt.AwardScreenTicks} visible={screenLayer?.Visible} seed={awardSeed} title='{title}' name='{plantName}'");
            Check("R93/M3 boundary after5-1 win: next5-2 routed and5-3 now v3 routed; 5-4..5-9 legacy pending, 5-10 cap false",
                LevelSceneRoute.IsImplemented("5-2", data) && LevelSceneRoute.GetUnsupportedReason(data.Levels.First(l => l.Definition.Id == "5-2").Definition, data) is null &&
                LevelSceneRoute.IsImplemented("5-3", data) && !LevelSceneRoute.IsImplemented("5-4", data) && !LevelSceneRoute.IsImplemented("5-10", data),
                $"impl52={LevelSceneRoute.IsImplemented("5-2", data)} impl53={LevelSceneRoute.IsImplemented("5-3", data)} impl510={LevelSceneRoute.IsImplemented("5-10", data)}");
            GD.Print($"R49 VALUES tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} potCount={pots.Count} cabbageHitHealth={targetSnap1.Health} shield={targetSnap1.ShieldHealth} bungeeWaves=[{string.Join(",", bungeeWaves.OrderBy(x => x))}] sky={rt.SkyDropSpawnedCount} releasedDrops={releasedDrops} awardSeed={awardSeed} savedLevel={saved.Level} hasFlowerPot={saved.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase)}");
            GD.Print($"R49 DIGEST battleHash={battleHash} battleLen={battleDigest.Length} tag={_tag}");
            await Shot("06_award_flower_pot");
            scene.QueueFree(); await Frames(2);

            // ---- R50 RoofCleaner owned mode: second real 5-1 boot with StorePurchases ROOF_CLEANER=1 ----
            {
                var rcProfilePath = WriteProfile("W5M1RC", 41, false, roofCleaner: true);
                OS.SetEnvironment("PVZ_PROFILE_PATH", rcProfilePath);
                var sceneRc = packed.Instantiate<LevelScene>();
                SetFld(sceneRc, "_levelId", "5-1");
                SetFld(sceneRc, "_seed", Seed);
                AddChild(sceneRc); await Frames(3);
                var rtRc = Fld<LevelRuntime>(sceneRc, "_runtime");
                var gRc = 0;
                while (rtRc.Phase == LevelPhase.Intro && gRc++ < 50000) rtRc.SeekTo(rtRc.TimelineTick + 1);
                if (rtRc.Phase == LevelPhase.Chooser)
                    rtRc.ConfirmChooser(rtRc.ChooserPoolSeedIds.Take(rtRc.ChooserRequiredCount).ToArray());
                gRc = 0;
                while (rtRc.Phase != LevelPhase.Battle && gRc++ < 50000) rtRc.SeekTo(rtRc.TimelineTick + 1);
                var mowers = (System.Collections.IDictionary)Fld<object>(rtRc, "_mowers");
                var mowerNodes = (System.Collections.IDictionary)Fld<object>(sceneRc, "_mowerNodes");
                var allRoof = rtRc.RoofCleanerOwned && mowers.Count == 5 &&
                    Enumerable.Range(0, 5).All(r => rtRc.MowerIsRoofCleaner(r) && !rtRc.MowerIsPoolCleaner(r));
                var nodesRoof = mowerNodes.Count == 5 && mowerNodes.Values.Cast<object>().All(node =>
                {
                    var bd = node.GetType().GetProperty("Definition", Flags)?.GetValue(node);
                    return bd is not null && Equals(bd.GetType().GetProperty("Name", Flags)?.GetValue(bd), "RoofCleaner");
                });
                Check("R50 ROOF_CLEANER owned: 5 roof cleaner runtimes/nodes load RoofCleaner reanim (not LawnMower/PoolCleaner)",
                    rtRc.Phase == LevelPhase.Battle && allRoof && nodesRoof,
                    $"phase={rtRc.Phase} owned={rtRc.RoofCleanerOwned} mowers={mowers.Count} nodes={mowerNodes.Count} allRoof={allRoof} nodesRoof={nodesRoof} guard={gRc}");
                await Frames(2);
                await Shot("07_roof_cleaner_idle");
                var rcZ = rtRc.Bridge.Spawn(new ActorSpawnRequest("Z_01", -15f,
                    BoardGeometry.GetZombiePosYBasedOnRow(-15f, 0, TerrainKind.Roof), 0, true, false,
                    string.Empty, Array.Empty<string>()));
                rtRc.Step();
                for (var i = 0; i < 5; i++) rtRc.Step();
                var zSnap = ((IActorCombatBridge)rtRc.Bridge).SnapshotActors().FirstOrDefault(s => s.Handle == rcZ.Id);
                Check("R50 RoofCleaner triggers on zombie overlap: MowerPhase Running and 9-frame timeline advances at rate70",
                    rtRc.MowerPhaseFor(0) == MowerPhase.Running && rtRc.MowerAnimFrame(0) > 0f && rtRc.MowerAnimFrame(0) < 9f,
                    $"phase={rtRc.MowerPhaseFor(0)} frame={rtRc.MowerAnimFrame(0):F3} time={rtRc.MowerAnimTime(0):F3} zombie={rcZ.Id} mowerX={rtRc.MowerX(0):F2} mowerY={rtRc.MowerY(0):F2} z=({zSnap.X:F1},{zSnap.Y:F1},row={zSnap.Row},alive={zSnap.IsAlive},left={zSnap.BodyLeft:F1},w={zSnap.BodyWidth:F1},hp={zSnap.Health})");
                await Frames(2);
                await Shot("08_roof_cleaner_triggered");
                // ---- R60 REVIEW5-VIS5-01/data: row0 battle ordinary shadow & initial Bungee body actually visible above StageLayer ----
                var bridgeRc = (ActorSceneBridge)rtRc.Bridge;
                var actorMapRc = (System.Collections.IDictionary)Fld<object>(bridgeRc, "_actors");
                var stageRc = Fld<LevelDrawLayer>(sceneRc, "_stageLayer");
                var stageRcEff = EffectiveZ(stageRc);
                var shadowRc = (GroundShadowLayer)PrivField(bridgeRc, "_groundShadows")!;
                var row0NormalShadow = shadowRc.RowLayers[0];
                var z0rH = rtRc.Bridge.Spawn(new ActorSpawnRequest("Z_01", 440f,
                    BoardGeometry.GetZombiePosYBasedOnRow(440f, 0, TerrainKind.Roof), 0, false, false,
                    string.Empty, Array.Empty<string>()));
                var z0r = bridgeRc.TryGetActorState(z0rH.Id);
                var z0rNode = actorMapRc[(long)z0r.Handle] as CanvasItem;
                await Frames(2);
                var row0ShadowOn = await Shot("07b_row0_z01_shadow_on");
                row0NormalShadow.Visible = false;
                var row0ShadowOff = await Shot("07b_row0_z01_shadow_off");
                row0NormalShadow.Visible = true;
                await Frames(2);
                var row0ShadowPixelDiff = ChangedPixels(row0ShadowOn, row0ShadowOff);
                var row0ShadowItems = Fld<List<GroundShadowItem>>(bridgeRc, "_groundShadowItems");
                var row0ShadowItem = row0ShadowItems.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie && !i.BungeeShadow && i.Row == 0 && MathF.Abs(i.X - (z0r.X + 23f)) < 0.2f && MathF.Abs(i.Y - (z0r.Y + 92f)) < 0.2f);
                var row0NormalShadowEff = EffectiveZ(row0NormalShadow);
                Check("R60 battle row0 ordinary Z_01 shadow visible: GroundShadowRow_0 eff > StageLayer eff, above Grave, below actor; real on/off pixels >0",
                    stageRc.ZIndex == LevelLayerZ.Stage && z0r.IsAlive && row0NormalShadow.ZIndex == RowBandZ.GroundShadow(0) && row0NormalShadowEff > stageRcEff &&
                    row0NormalShadowEff > LevelLayerZ.EntityRoot + RowBandZ.Grave(0) && row0NormalShadowEff < EffectiveZ(z0rNode) && row0ShadowPixelDiff > 0 &&
                    row0ShadowItem.X != 0f,
                    $"stageZ={stageRc.ZIndex} stageEff={stageRcEff} shadowZ={row0NormalShadow.ZIndex} shadowEff={row0NormalShadowEff} z01ActorEff={EffectiveZ(z0rNode)} graveEff={LevelLayerZ.EntityRoot + RowBandZ.Grave(0)} item=({F(row0ShadowItem.X)},{F(row0ShadowItem.Y)}) diffPixels={row0ShadowPixelDiff}");
                var rbH = rtRc.Bridge.Spawn(new ActorSpawnRequest("Z_21", 680f,
                    BoardGeometry.GetZombiePosYBasedOnRow(680f, 0, TerrainKind.Roof), 0, true, false,
                    string.Empty, Array.Empty<string>()));
                var row0Bungee = bridgeRc.TryGetActorState(rbH.Id);
                var row0BungeeNode = actorMapRc[(long)row0Bungee.Handle] as CanvasItem;
                row0Bungee.BungeePhase = BungeeComponent.AtBottom; row0Bungee.BungeeTargetCol = 8; row0Bungee.BungeeTargetPlantHandle = 0;
                row0Bungee.Row = 0; row0Bungee.X = 680f; row0Bungee.Y = BoardGeometry.GetZombiePosYBasedOnRow(680f, 0, TerrainKind.Roof);
                row0Bungee.Altitude = 0f; row0Bungee.StateTimer = 10000; row0Bungee.BungeeAnimElapsed = 0;
                row0BungeeNode!.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(row0BungeeNode, null);
                await Frames(2);
                var row0BungeeSprite = Prop(row0BungeeNode, "Sprite") as CanvasItem;
                var row0BungeeEff = EffectiveZ(row0BungeeNode);
                var row0BungeeOn = await Shot("07c_row0_bungee_atbottom_body_on");
                // Actor._Process SyncVisualFrame re-shows a live Sprite.Visible; pause its process
                // during the A/B so only the Bungee body/ARMS Sprite is hidden (cord/target remain).
                row0BungeeNode.SetProcess(false);
                if (row0BungeeSprite is not null) row0BungeeSprite.Visible = false;
                var row0BungeeOff = await Shot("07c_row0_bungee_atbottom_body_off");
                if (row0BungeeSprite is not null) row0BungeeSprite.Visible = true;
                row0BungeeNode.SetProcess(true);
                await Frames(2);
                var row0BungeePixelDiff = ChangedPixels(row0BungeeOn, row0BungeeOff);
                Check("R60 battle row0 initial Bungee AtBottom body visible above StageLayer: root eff > stage, < plant eff; Sprite visible; hiding only Sprite yields >0 pixels",
                    row0Bungee.IsBungeeZombie && row0Bungee.BungeePhase == BungeeComponent.AtBottom && !row0Bungee.BungeeProjectileLayer &&
                    row0BungeeNode.ZIndex == RowBandZ.BungeeInitial(0) && row0BungeeEff > stageRcEff && row0BungeeEff < LevelLayerZ.EntityRoot + RowBandZ.Plant(0) &&
                    row0BungeeSprite is { Visible: true } && row0BungeePixelDiff > 0,
                    $"rootLocal={row0BungeeNode.ZIndex} rootEff={row0BungeeEff} stageEff={stageRcEff} plantEff={LevelLayerZ.EntityRoot + RowBandZ.Plant(0)} spriteVisible={row0BungeeSprite?.Visible} diffPixels={row0BungeePixelDiff}");
                sceneRc.QueueFree(); await Frames(2);
            }

            // ---- R73 REVIEW12-MECH-01: live snapshot tick-order compatibility (new=true source plants-first; old/false=legacy insertion) ----
            {
                var r73ProfilePath = WriteProfile("W5M1R73", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r73ProfilePath);
                var scene73 = packed.Instantiate<LevelScene>();
                SetFld(scene73, "_levelId", "5-1"); SetFld(scene73, "_seed", Seed);
                AddChild(scene73); await Frames(3);
                var rt73 = Fld<LevelRuntime>(scene73, "_runtime");
                var bridge73 = (ActorSceneBridge)rt73.Bridge;
                var g73 = 0;
                while (rt73.Phase == LevelPhase.Intro && g73++ < 50000) rt73.SeekTo(rt73.TimelineTick + 1);
                var freshDefault = rt73.Phase == LevelPhase.Chooser && rt73.PlantsFirstTickOrder && !bridge73.PreserveLegacyInsertionTickOrder;
                var capChooser = rt73.TryCaptureMidlevelSnapshot(out var chooserSnap73, out var capChooserErr);
                var chooserJson73 = LevelRuntime.SerializeMidlevelSnapshot(chooserSnap73);
                var chooserNewOk = capChooser && chooserSnap73.PlantsFirstTickOrder && chooserJson73.Contains("\"PlantsFirstTickOrder\":true", StringComparison.Ordinal);
                var r73Chosen = new[] { "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "BLOVER", "PEASHOOTER" }.Where(id => rt73.ChooserPoolSeedIds.Contains(id)).ToArray();
                rt73.ConfirmChooser(r73Chosen);
                g73 = 0; while (rt73.Phase != LevelPhase.Battle && g73++ < 50000) rt73.SeekTo(rt73.TimelineTick + 1);
                var capBattle = rt73.TryCaptureMidlevelSnapshot(out var battleSnap73, out var capBattleErr);
                var battleJson73 = LevelRuntime.SerializeMidlevelSnapshot(battleSnap73);
                var battleNewOk = capBattle && battleSnap73.PlantsFirstTickOrder && battleJson73.Contains("\"PlantsFirstTickOrder\":true", StringComparison.Ordinal) &&
                    rt73.PlantsFirstTickOrder && !bridge73.PreserveLegacyInsertionTickOrder;
                var parsedChooser73 = LevelMidlevelCodec.TryParse(chooserJson73, out var oldChooser73, out var oldParseErr);
                // ReplayMidlevelSnapshot requires a freshly constructed runtime: boot new fresh scenes for replay.
                var replayNewOk = false; var replayNewErr = "";
                var recaptureNew = false; var recaptureErr = ""; LevelMidlevelSnapshot? battleSnapNew2 = null; var recaptureJsonNew = "";
                var modeNewAfter = false; var freshNewBefore = false;
                var newResumeSourceOrderOk = false; var newOrderDetail = "";
                {
                    var scene73New = packed.Instantiate<LevelScene>();
                    SetFld(scene73New, "_levelId", "5-1"); SetFld(scene73New, "_seed", Seed);
                    AddChild(scene73New); await Frames(3);
                    var rt73New = Fld<LevelRuntime>(scene73New, "_runtime");
                    var bridge73New = (ActorSceneBridge)rt73New.Bridge;
                    freshNewBefore = rt73New.Tick == 0 && rt73New.PlantsFirstTickOrder && !bridge73New.PreserveLegacyInsertionTickOrder;
                    replayNewOk = rt73New.ReplayMidlevelSnapshot(battleSnap73, out replayNewErr);
                    modeNewAfter = rt73New.PlantsFirstTickOrder && !bridge73New.PreserveLegacyInsertionTickOrder;
                    recaptureNew = rt73New.TryCaptureMidlevelSnapshot(out battleSnapNew2, out recaptureErr);
                    recaptureJsonNew = recaptureNew ? LevelRuntime.SerializeMidlevelSnapshot(battleSnapNew2!) : "";
                    var newRecaptureOk = recaptureNew && battleSnapNew2!.PlantsFirstTickOrder && recaptureJsonNew.Contains("\"PlantsFirstTickOrder\":true", StringComparison.Ordinal);
                    Check("R73 new live capture writes PlantsFirstTickOrder=true (fresh runtime default plants-first, omitted only if false); fresh-runtime ReplayMidlevelSnapshot of new snapshot succeeds and keeps source plants-first; recapture remains true",
                        freshDefault && chooserNewOk && battleNewOk && freshNewBefore && replayNewOk && modeNewAfter && newRecaptureOk,
                        $"freshDefault={freshDefault} capChooser={capChooser} chooserBool={chooserSnap73?.PlantsFirstTickOrder} chooserHasTrue={(chooserJson73?.Contains("PlantsFirstTickOrder") ?? false)} err={capChooserErr}; phase={rt73.Phase} g={g73} capBattle={capBattle} battleBool={battleSnap73?.PlantsFirstTickOrder} battleHasTrue={battleJson73.Contains("\"PlantsFirstTickOrder\":true")} capErr={capBattleErr}; freshNewBefore={freshNewBefore} replayNew={replayNewOk} err={replayNewErr} runtimeBool={rt73New.PlantsFirstTickOrder} bridgeLegacy={bridge73New.PreserveLegacyInsertionTickOrder} recapture={recaptureNew} recaptureBool={battleSnapNew2?.PlantsFirstTickOrder} recaptureHasTrue={recaptureJsonNew.Contains("PlantsFirstTickOrder")} recErr={recaptureErr}");
                    // After replaying the NEW snapshot the resumed live bridge must actually tick source plants-first.
                    var r73OldB = rt73New.Bridge.Spawn(new ActorSpawnRequest("Z_21", 200f,
                        BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof), 0, true, false, string.Empty, Array.Empty<string>()));
                    var r73Ob = bridge73New.TryGetActorState(r73OldB.Id);
                    r73Ob.BungeePhase = BungeeComponent.AtBottom; r73Ob.BungeeTargetCol = 2; r73Ob.BungeeTargetPlantHandle = 0;
                    r73Ob.Row = 0; r73Ob.X = 200f; r73Ob.Y = BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof);
                    r73Ob.Altitude = 0f; r73Ob.StateTimer = 0; r73Ob.BungeeAnimElapsed = 0;
                    var r73CabSlot = -1; for (var csi = 0; csi < rt73New.BattleCards.Count; csi++) if (rt73New.BattleCards[csi].SeedId == "CABBAGE_PULT") r73CabSlot = csi;
                    if (r73CabSlot >= 0) { rt73New.BattleCards[r73CabSlot].CooldownTicks = 0; SetFld(rt73New, "_battleSun", 500); }
                    var r73CabPlanted = r73CabSlot >= 0 && rt73New.TryPlant(r73CabSlot, 2, 0);
                    var r73CabSnap = ((IActorCombatBridge)rt73New.Bridge).SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 0 && MathF.Abs(s.X - 200f) < 0.6f);
                    var r73Cab = r73CabSnap.Handle == 0 ? null : bridge73New.TryGetActorState(r73CabSnap.Handle);
                    if (r73Cab is not null) r73Cab.AttackCooldown = 10;
                    rt73New.Step();
                    newResumeSourceOrderOk = r73CabPlanted && r73Cab is not null && r73Ob.Handle < r73Cab.Handle && r73Cab.OnBungeeState == 1 && r73Cab.AttackCooldown == 9 &&
                        r73Ob.BungeePhase == BungeeComponent.Grabbing && r73Ob.BungeeTargetPlantHandle == r73Cab.Handle;
                    newOrderDetail = $"planted={r73CabPlanted} bH={r73Ob.Handle} cabH={r73Cab?.Handle} cooldown={r73Cab?.AttackCooldown} onBungee={r73Cab?.OnBungeeState} bPhase={r73Ob.BungeePhase} bTarget={r73Ob.BungeeTargetPlantHandle} bridgeLegacy={bridge73New.PreserveLegacyInsertionTickOrder}";
                    if (!replayNewOk) { ActorSimulation.DieNoLoot(r73Ob, bridge73New); if (r73Cab is { IsAlive: true }) ActorSimulation.ApplyDamage(r73Cab, 999999, DamageKind.Shovel, bridge73New); }
                    scene73New.QueueFree(); await Frames(2);
                }
                Check("R73 after replaying new snapshot=true, resumed live bridge ticks plants before zombies: older Bungee(handle<spawned later Cabbage) AtBottom targetCol2 row0, real card Cabbage cooldown10→9 then grabbed (source order active)",
                    replayNewOk && newResumeSourceOrderOk,
                    newOrderDetail);

                // Old/missing field snapshot: replay a Chooser snapshot with PlantsFirstTickOrder=false on a fresh runtime.
                if (oldChooser73 is not null) oldChooser73.PlantsFirstTickOrder = false;
                var oldPayload73 = oldChooser73 is null ? "" : LevelMidlevelCodec.Serialize(oldChooser73);
                var oldOmitted = parsedChooser73 && oldChooser73 is not null && !oldPayload73.Contains("PlantsFirstTickOrder", StringComparison.Ordinal);
                var replayOldOk = false; var replayOldErr = "";
                var recaptureOld = false; var recaptureOldErr = ""; LevelMidlevelSnapshot? oldSnapAgain73 = null; var oldAgainJson = "";
                var legacyModeAfter = false;
                {
                    var scene73Old = packed.Instantiate<LevelScene>();
                    SetFld(scene73Old, "_levelId", "5-1"); SetFld(scene73Old, "_seed", Seed);
                    AddChild(scene73Old); await Frames(3);
                    var rt73Old = Fld<LevelRuntime>(scene73Old, "_runtime");
                    var bridge73Old = (ActorSceneBridge)rt73Old.Bridge;
                    if (oldChooser73 is not null) replayOldOk = rt73Old.ReplayMidlevelSnapshot(oldChooser73, out replayOldErr);
                    legacyModeAfter = replayOldOk && rt73Old.Phase == LevelPhase.Chooser && !rt73Old.PlantsFirstTickOrder && bridge73Old.PreserveLegacyInsertionTickOrder;
                    recaptureOld = rt73Old.TryCaptureMidlevelSnapshot(out oldSnapAgain73, out recaptureOldErr);
                    oldAgainJson = recaptureOld ? LevelRuntime.SerializeMidlevelSnapshot(oldSnapAgain73!) : "";
                    var oldMemoryOk = recaptureOld && !oldSnapAgain73!.PlantsFirstTickOrder && !oldAgainJson.Contains("PlantsFirstTickOrder", StringComparison.Ordinal);
                    Check("R73 legacy snapshot (missing/false PlantsFirstTickOrder) is still accepted: fresh-runtime live ReplayMidlevelSnapshot succeeds in legacy insertion order (bridge.PreserveLegacy=true), remembers false so recapture omits field/keeps old byte semantics; serializer false omits and true round-trips (Core also tests all old fixtures)",
                        oldOmitted && replayOldOk && legacyModeAfter && oldMemoryOk,
                        $"parsedOld={parsedChooser73} err={oldParseErr} oldOmitted={oldOmitted} replayOld={replayOldOk} err={replayOldErr} phase={rt73Old.Phase} runtimeBool={rt73Old.PlantsFirstTickOrder} bridgeLegacy={bridge73Old.PreserveLegacyInsertionTickOrder} recapture={recaptureOld} recaptureBool={oldSnapAgain73?.PlantsFirstTickOrder} oldAgainHasField={oldAgainJson.Contains("PlantsFirstTickOrder")} recErr={recaptureOldErr}");
                    await Frames(2); await Shot("09_r73_legacy_chooser_snapshot_replayed");
                    scene73Old.QueueFree(); await Frames(2);
                }
                // ---- R75 REVIEW13-VIS-02: late-failed legacy replay -> fail-closed RebuildActorsAndRuntime must reset shared bridge to fresh runtime default (plants-first), new capture true ----
                {
                    var r75ProfilePath = WriteProfile("W5M1R75", 41, false);
                    OS.SetEnvironment("PVZ_PROFILE_PATH", r75ProfilePath);
                    var tamperParsed = LevelMidlevelCodec.TryParse(chooserJson73, out var tamperedSnap75, out var tamperErr);
                    if (tamperedSnap75 is not null) { tamperedSnap75.PlantsFirstTickOrder = false; tamperedSnap75.Sun += 1; } // old snapshot format: missing tick-order field + late summary mismatch
                    var tamperedJson75 = tamperedSnap75 is null ? "" : LevelRuntime.SerializeMidlevelSnapshot(tamperedSnap75);
                    var tamperedProfile = UserProfileStore.LoadOrCreate();
                    UserProfileStore.SaveMidlevelResume(tamperedProfile, "5-1", tamperedJson75);
                    var scene75 = packed.Instantiate<LevelScene>();
                    SetFld(scene75, "_levelId", "5-1"); SetFld(scene75, "_seed", Seed);
                    AddChild(scene75);
                    // _Ready performs PrepareResumeAtStartup -> ReplayMidlevelSnapshot -> fail-closed
                    // ClearCurrentLevelResume + RebuildActorsAndRuntime synchronously. Capture the
                    // post-rebuild fresh state immediately (before real-time frames can advance it).
                    var rt75 = Fld<LevelRuntime>(scene75, "_runtime");
                    var bridge75 = (ActorSceneBridge)rt75.Bridge;
                    var fbPhase75 = rt75.Phase; var fbTick75 = rt75.Tick; var fbPrompt75 = Fld<bool>(scene75, "_resumePrompt");
                    var fbRuntimeOrder75 = rt75.PlantsFirstTickOrder; var fbBridgeLegacy75 = bridge75.PreserveLegacyInsertionTickOrder;
                    var fbResumeNull75 = UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate()) is null;
                    var lateFailFallbackOk = tamperParsed && tamperedSnap75 is not null && !tamperedSnap75.PlantsFirstTickOrder &&
                        !tamperedJson75.Contains("PlantsFirstTickOrder", StringComparison.Ordinal) &&
                        fbPhase75 == LevelPhase.Intro && fbTick75 == 0 && !fbPrompt75 &&
                        fbRuntimeOrder75 && !fbBridgeLegacy75 && fbResumeNull75;
                    await Frames(2);
                    var g75 = 0; while (rt75.Phase == LevelPhase.Intro && g75++ < 50000) rt75.SeekTo(rt75.TimelineTick + 1);
                    var r75Chosen = new[] { "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "BLOVER", "PEASHOOTER" }.Where(id => rt75.ChooserPoolSeedIds.Contains(id)).ToArray();
                    if (rt75.Phase == LevelPhase.Chooser) rt75.ConfirmChooser(r75Chosen);
                    g75 = 0; while (rt75.Phase != LevelPhase.Battle && g75++ < 50000) rt75.SeekTo(rt75.TimelineTick + 1);
                    var r75OldB = rt75.Bridge.Spawn(new ActorSpawnRequest("Z_21", 200f,
                        BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof), 0, true, false, string.Empty, Array.Empty<string>()));
                    var r75Ob = bridge75.TryGetActorState(r75OldB.Id);
                    r75Ob.BungeePhase = BungeeComponent.AtBottom; r75Ob.BungeeTargetCol = 2; r75Ob.BungeeTargetPlantHandle = 0;
                    r75Ob.Row = 0; r75Ob.X = 200f; r75Ob.Y = BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Roof);
                    r75Ob.Altitude = 0f; r75Ob.StateTimer = 0; r75Ob.BungeeAnimElapsed = 0;
                    var r75CabSlot = -1; for (var csi = 0; csi < rt75.BattleCards.Count; csi++) if (rt75.BattleCards[csi].SeedId == "CABBAGE_PULT") r75CabSlot = csi;
                    if (r75CabSlot >= 0) { rt75.BattleCards[r75CabSlot].CooldownTicks = 0; SetFld(rt75, "_battleSun", 500); }
                    var r75CabPlanted = r75CabSlot >= 0 && rt75.TryPlant(r75CabSlot, 2, 0);
                    var r75CabSnap = ((IActorCombatBridge)rt75.Bridge).SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 0 && MathF.Abs(s.X - 200f) < 0.6f);
                    var r75Cab = r75CabSnap.Handle == 0 ? null : bridge75.TryGetActorState(r75CabSnap.Handle);
                    if (r75Cab is not null) r75Cab.AttackCooldown = 10;
                    rt75.Step();
                    var fallbackSourceOrderOk = r75CabPlanted && r75Cab is not null && r75Ob.Handle < r75Cab.Handle && r75Cab.OnBungeeState == 1 && r75Cab.AttackCooldown == 9 &&
                        r75Ob.BungeePhase == BungeeComponent.Grabbing && r75Ob.BungeeTargetPlantHandle == r75Cab.Handle;
                    var cap75 = rt75.TryCaptureMidlevelSnapshot(out var snap75, out var cap75Err);
                    var json75 = cap75 ? LevelRuntime.SerializeMidlevelSnapshot(snap75) : "";
                    var newFlagAfterFallbackOk = cap75 && snap75.PlantsFirstTickOrder && json75.Contains("\"PlantsFirstTickOrder\":true", StringComparison.Ordinal);
                    Check("R75 REVIEW13-VIS-02 legacy late-fail (tampered Sun+1, missing field) fail-closed → RebuildActorsAndRuntime reuses bridge but fresh runtime resets legacy flag: Phase Intro/tick0/resume cleared; runtime true & bridgeLegacy false; real battle old Bungee h<spawned Cabbage cooldown10→9 then grabbed (source order restored); new capture PlantsFirstTickOrder=true JSON true",
                        lateFailFallbackOk && fallbackSourceOrderOk && newFlagAfterFallbackOk,
                        $"tamperParsed={tamperParsed} tamperErr={tamperErr} lateFailFallback={lateFailFallbackOk} fbPhase={fbPhase75} fbTick={fbTick75} fbPrompt={fbPrompt75} fbRtBool={fbRuntimeOrder75} fbBridgeLegacy={fbBridgeLegacy75} fbResumeNull={fbResumeNull75} nowPhase={rt75.Phase} nowTick={rt75.Tick} nowPrompt={Fld<bool>(scene75, "_resumePrompt")} rtBool={rt75.PlantsFirstTickOrder} bridgeLegacy={bridge75.PreserveLegacyInsertionTickOrder} planted={r75CabPlanted} bH={r75Ob.Handle} cabH={r75Cab?.Handle} cooldown={r75Cab?.AttackCooldown} onBungee={r75Cab?.OnBungeeState} bPhase={r75Ob.BungeePhase} bTarget={r75Ob.BungeeTargetPlantHandle} cap={cap75} capBool={snap75?.PlantsFirstTickOrder} capHasTrue={json75.Contains("\"PlantsFirstTickOrder\":true")} capErr={cap75Err}");
                    ActorSimulation.DieNoLoot(r75Ob, bridge75);
                    if (r75Cab is { IsAlive: true }) ActorSimulation.ApplyDamage(r75Cab, 999999, DamageKind.Shovel, bridge75);
                    rt75.Step();
                    await Frames(1); await Shot("10_r75_late_fail_fallback_fresh_source_order");
                    scene75.QueueFree(); await Frames(2);
                }
                // ---- R75 REVIEW13-VIS-03: runtime gameplay Sun target is original (45,30) on both windows; real first sky-sun collection credits at the same tick; wide offset is presentation-only ----
                {
                    var sunGameplayTargetOk = rt73.SunCollectTarget == new Vector2(45f, 30f) &&
                        rt73.CoinCollectTarget == new Vector2(CoinRules.CoinBankTargetX, CoinRules.CoinBankTargetY);
                    var beforeSpawnSun = rt73.Sun;
                    var sunWait = 0; while (rt73.Suns.Count == 0 && sunWait++ < 4000 && rt73.Phase == LevelPhase.Battle) rt73.Step();
                    var firstSkySun = rt73.Suns.Count > 0 ? rt73.Suns[0] : default;
                    var sunSpawnOk = firstSkySun.Id != 0 && firstSkySun.Value > 0;
                    var collectTick = rt73.BattleTick; var collectStep = rt73.Tick;
                    var sunCollected = sunSpawnOk && rt73.CollectSunAt(new Vector2(firstSkySun.X, firstSkySun.Y));
                    var syncSunViews73 = typeof(LevelScene).GetMethod("SyncSunViews", Flags)!;
                    var sunViewMap73 = (System.Collections.IDictionary)PrivField(scene73, "_sunViews")!;
                    var sunView73 = sunSpawnOk && sunViewMap73[firstSkySun.Id] is SunSprite sv0 ? sv0 : null;
                    var lastSunScale73 = -1f; var lastSunAlpha73 = -1f; var lastSunViewX73 = float.NaN; var lastSunRuntimeDistance73 = -1f; var lastSunViewDistance73 = -1f; var lastSunTokenX73 = float.NaN; var lastSunCollectionDistance73 = -1f;
                    var arrivalSteps = 0;
                    var r81SunSweepOk = true; var r81SunSweepSamples = 0;
                    while (rt73.Sun == beforeSpawnSun && arrivalSteps++ < 300)
                    {
                        rt73.Step();
                        syncSunViews73.Invoke(scene73, null);
                        var liveSun73 = rt73.Suns.FirstOrDefault(s => s.Id == firstSkySun.Id);
                        if (liveSun73.Id != 0 && sunViewMap73[liveSun73.Id] is SunSprite liveSunView73 && liveSunView73.Player is not null)
                        {
                            lastSunScale73 = liveSunView73.Player.Scale.X; lastSunAlpha73 = liveSunView73.Player.Opacity;
                            lastSunViewX73 = liveSunView73.Position.X; lastSunTokenX73 = liveSun73.X; lastSunCollectionDistance73 = liveSun73.CollectionDistance;
                            lastSunRuntimeDistance73 = new Vector2(liveSun73.X, liveSun73.Y).DistanceTo(rt73.SunCollectTarget);
                            lastSunViewDistance73 = liveSunView73.Position.DistanceTo(rt73.SunCollectTarget + new Vector2(-WsOffsetForR49(scene73), 0f));
                            r81SunSweepSamples++;
                            var r81SunExpScale = SunCoinRules.CollectedScaleForValue(liveSun73.Value, liveSun73.CollectionDistance);
                            var r81SunExpAlpha = Mathf.Clamp(liveSun73.CollectionDistance * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f);
                            if (!liveSun73.HasCollectionDistance || MathF.Abs(lastSunScale73 - r81SunExpScale) > 0.001f || MathF.Abs(lastSunAlpha73 - r81SunExpAlpha) > 0.001f)
                                r81SunSweepOk = false;
                        }
                    }
                    var arrivalBattleTick = rt73.BattleTick; var arrivalStep = rt73.Tick;
                    var latencyBattleTicks = arrivalBattleTick - collectTick; var latencySteps = arrivalStep - collectStep;
                    var expX = firstSkySun.X; var expY = firstSkySun.Y; var expectedFlightTicks = 0;
                    while (sunSpawnOk && expectedFlightTicks < 300 && MathF.Sqrt((45f - expX) * (45f - expX) + (30f - expY) * (30f - expY)) >= SunCoinRules.CollectArriveDistance)
                    { expX += (45f - expX) / SunCoinRules.CollectStepDivisor; expY += (30f - expY) / SunCoinRules.CollectStepDivisor; expectedFlightTicks++; }
                    var sunCreditOk = sunCollected && rt73.Sun == beforeSpawnSun + firstSkySun.Value && latencyBattleTicks == expectedFlightTicks + 1;
                    var vis03Detail = $"sunTarget=({rt73.SunCollectTarget.X:F1},{rt73.SunCollectTarget.Y:F1}) coinTarget=({rt73.CoinCollectTarget.X:F1},{rt73.CoinCollectTarget.Y:F1}) rootX={(Prop(scene73, "Position") is Vector2 r75RootV ? r75RootV.X : -999f):F1} firstSkySun=({firstSkySun.X:F1},{firstSkySun.Y:F1}) value={firstSkySun.Value} spawnWait={sunWait} collectBattleTick={collectTick} collectTick={collectStep} arrivalBattleTick={arrivalBattleTick} arrivalTick={arrivalStep} latencyBattleTicks={latencyBattleTicks} latencySteps={latencySteps} expectedFlightTicks={expectedFlightTicks} sunBefore={beforeSpawnSun} sunAfter={rt73.Sun} collectedCount={rt73.SunCollectedCount}";
                    GD.Print($"R49 VIS03 tag={_tag} wide={(_wide ? 1 : 0)} {vis03Detail}");
                    Check("R81 full-flight sky sun sweep (all displayed collected ticks): HasCollectionDistance=true and SunSprite Player.Scale.X/Opacity equal source pre-move clamp formulas from token.CollectionDistance every tick (not post-move geometry); same sequence both windows",
                        r81SunSweepOk && r81SunSweepSamples >= 79, $"samples={r81SunSweepSamples} sweepOk={r81SunSweepOk} lastPre={lastSunCollectionDistance73:F4}");
                    Check("R75 REVIEW13-VIS-03 runtime SunCollectTarget fixed original content (45,30) and CoinCollectTarget original on this window; real first sky sun clicked via CollectSunAt credits exactly at original-target flight latency (same battle tick/state both 800 and wide; no window-dependent gameplay target)",
                        sunGameplayTargetOk && sunSpawnOk && sunCreditOk,
                        vis03Detail);
                    // R78 REVIEW14-VIS-01: the last displayed sun uses its actual visual position
                    // (token + -shift*progress) and that same-space HUD target for scale/alpha.
                    var r78Shift = WsOffsetForR49(scene73);
                    // R79 REVIEW15-MECH-01: scale/alpha must use the PRE-move collection
                    // distance saved on the token (source Coin.cpp 670-689), not post-move geometry.
                    var r78SunScaleExpected = SunCoinRules.CollectedScaleForValue(firstSkySun.Value, lastSunCollectionDistance73);
                    var r78SunAlphaExpected = Mathf.Clamp(lastSunCollectionDistance73 * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f);
                    var r78SunOk = lastSunScale73 > 0f && MathF.Abs(lastSunScale73 - r78SunScaleExpected) < 0.001f &&
                        MathF.Abs(lastSunAlpha73 - r78SunAlphaExpected) < 0.001f &&
                        MathF.Abs(lastSunScale73 - 0.5f) < 0.002f && MathF.Abs(lastSunAlpha73 - 0.35f) < 0.002f &&
                        lastSunCollectionDistance73 > lastSunRuntimeDistance73 &&
                        MathF.Abs(lastSunViewDistance73 - lastSunRuntimeDistance73) < 0.01f &&
                        MathF.Abs((lastSunTokenX73 - lastSunViewX73) - r78Shift) < 0.02f;
                    GD.Print($"R49 R78 SUN tag={_tag} wide={(_wide ? 1 : 0)} rootShift={r78Shift:F1} lastTokenX={lastSunTokenX73:F3} lastViewX={lastSunViewX73:F3} runtimeDist={lastSunRuntimeDistance73:F4} visibleDist={lastSunViewDistance73:F4} collectionDistancePre={lastSunCollectionDistance73:F4} PlayerScale={lastSunScale73:F4} PlayerOpacity={lastSunAlpha73:F4} expectedScale={r78SunScaleExpected:F4} expectedAlpha={r78SunAlphaExpected:F4}");
                    Check("R79/R78 collected sky sun last visible frame: SunSprite scale/alpha uses token pre-move CollectionDistance (not post-move geometry; pre>post); both windows give 0.5/0.35 at endpoint, R78 display position/offset -shift and visible geometric distance==runtime post-move distance preserved",
                        r78SunOk, $"scale={lastSunScale73:F4} alpha={lastSunAlpha73:F4} viewDist={lastSunViewDistance73:F4} runtimeDist={lastSunRuntimeDistance73:F4} tokenX={lastSunTokenX73:F3} viewX={lastSunViewX73:F3} shift={r78Shift:F1} expectedScale={r78SunScaleExpected:F4} expectedAlpha={r78SunAlphaExpected:F4}");

                    // Real AddCoin path (SpawnCoinForTest) -> real CollectCoinAt; sample the last
                    // displayed CoinSprite frame, including its parent presentation offset.
                    var r78CoinsBefore = rt73.CoinsCollected;
                    var r78CoinId = rt73.SpawnCoinForTest(CoinKind.Gold, 300, 300, CoinSpawnMotion.Coin);
                    var syncCoinViews73 = typeof(LevelScene).GetMethod("SyncCoinViews", Flags)!;
                    var coinViewMap73 = (System.Collections.IDictionary)PrivField(scene73, "_coinViews")!;
                    syncCoinViews73.Invoke(scene73, null);
                    var r78CoinSpawned = rt73.Coins.FirstOrDefault(c => c.Id == r78CoinId);
                    var r78CoinClick = r78CoinId != 0 && rt73.CollectCoinAt(new Vector2(r78CoinSpawned.X + 30f, r78CoinSpawned.Y + 30f));
                    var r78CoinScale = -1f; var r78CoinAlpha = -1f; var r78CoinViewX = float.NaN; var r78CoinTokenX = float.NaN;
                    var r78CoinRuntimeDistance = -1f; var r78CoinViewDistance = -1f; var r78CoinSteps = 0; var r79CoinCollectionDistance = -1f;
                    var r81CoinSweepOk = true; var r81CoinSweepSamples = 0;
                    while (r78CoinId != 0 && rt73.Coins.Any(c => c.Id == r78CoinId) && r78CoinSteps++ < 300)
                    {
                        rt73.Step();
                        syncCoinViews73.Invoke(scene73, null);
                        var liveCoin73 = rt73.Coins.FirstOrDefault(c => c.Id == r78CoinId);
                        if (liveCoin73.Id != 0 && coinViewMap73[liveCoin73.Id] is CoinSprite liveCoinView73)
                        {
                            r78CoinScale = liveCoinView73.AppliedScale; r78CoinAlpha = liveCoinView73.AppliedAlpha;
                            r78CoinViewX = liveCoinView73.Position.X; r78CoinTokenX = liveCoin73.X; r79CoinCollectionDistance = liveCoin73.CollectionDistance;
                            r78CoinRuntimeDistance = new Vector2(liveCoin73.X, liveCoin73.Y).DistanceTo(rt73.CoinCollectTarget);
                            r78CoinViewDistance = (new Vector2(liveCoin73.X, liveCoin73.Y) + new Vector2(liveCoinView73.Position.X, liveCoinView73.Position.Y)).DistanceTo(rt73.CoinCollectTarget + new Vector2(-r78Shift, 0f));
                            r81CoinSweepSamples++;
                            var r81CoinExpScale = Mathf.Clamp(liveCoin73.CollectionDistance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
                            var r81CoinExpAlpha = Mathf.Clamp(liveCoin73.CollectionDistance * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f);
                            if (!liveCoin73.HasCollectionDistance || MathF.Abs(r78CoinScale - r81CoinExpScale) > 0.001f || MathF.Abs(r78CoinAlpha - r81CoinExpAlpha) > 0.001f)
                                r81CoinSweepOk = false;
                        }
                    }
                    // R79 REVIEW15-MECH-01: pre-move mCollectionDistance is the source scale-alpha input.
                    var r78CoinScaleExpected = Mathf.Clamp(r79CoinCollectionDistance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
                    var r78CoinAlphaExpected = Mathf.Clamp(r79CoinCollectionDistance * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f);
                    var r79GoldAnchorOk = MathF.Abs(r79CoinCollectionDistance - 12.0200968f) < 0.0005f &&
                        MathF.Abs(r78CoinScale - 0.60100484f) < 0.000005f && MathF.Abs(r78CoinAlpha - 0.420703388f) < 0.000002f &&
                        MathF.Abs(r78CoinScale - r78CoinScaleExpected) < 0.000005f && MathF.Abs(r78CoinAlpha - r78CoinAlphaExpected) < 0.000002f;
                    var r78CoinOk = r78CoinId != 0 && r78CoinClick && r78CoinSteps < 300 && rt73.CoinsCollected > r78CoinsBefore &&
                        r78CoinScale > 0f && MathF.Abs(r78CoinScale - r78CoinScaleExpected) < 0.001f && MathF.Abs(r78CoinAlpha - r78CoinAlphaExpected) < 0.001f &&
                        r79CoinCollectionDistance > r78CoinRuntimeDistance && r79GoldAnchorOk &&
                        MathF.Abs(r78CoinViewDistance - r78CoinRuntimeDistance) < 0.01f &&
                        MathF.Abs((-r78CoinViewX) - r78Shift) < 0.02f;
                    GD.Print($"R49 R78 COIN tag={_tag} wide={(_wide ? 1 : 0)} rootShift={r78Shift:F1} coinId={r78CoinId} steps={r78CoinSteps} lastTokenX={r78CoinTokenX:F3} parentOffsetX={r78CoinViewX:F3} runtimeDist={r78CoinRuntimeDistance:F4} visibleDist={r78CoinViewDistance:F4} collectionDistancePre={r79CoinCollectionDistance:F7} AppliedScale={r78CoinScale:F9} AppliedAlpha={r78CoinAlpha:F9} expectedScale={r78CoinScaleExpected:F9} expectedAlpha={r78CoinAlphaExpected:F9} sourceGoldAnchor={r79GoldAnchorOk} coinsCollectedBefore={r78CoinsBefore} after={rt73.CoinsCollected}");
                    Check("R81 full-flight gold coin sweep (every displayed collected tick): HasCollectionDistance=true and CoinSprite AppliedScale/AppliedAlpha equal source pre-move formulas from token.CollectionDistance every tick; same sequence both windows; real AddCoin→CollectCoinAt",
                        r81CoinSweepOk && r81CoinSweepSamples >= 71, $"samples={r81CoinSweepSamples} sweepOk={r81CoinSweepOk} lastPre={r79CoinCollectionDistance:F7}");
                    Check("R79 REVIEW15-MECH-01 collected gold coin last visible frame: real AddCoin→CollectCoinAt path; CoinSprite AppliedScale/AppliedAlpha use token pre-move CollectionDistance (prevRd12.0200968) → source anchors 0.60100484/0.420703388 both windows; R78 display parent offset reaches -shift and geometric visible distance==runtime post-move distance preserved",
                        r78CoinOk, $"click={r78CoinClick} spawnedId={r78CoinId} steps={r78CoinSteps} tokenX={r78CoinTokenX:F3} parentX={r78CoinViewX:F3} runtimeDist={r78CoinRuntimeDistance:F4} viewDist={r78CoinViewDistance:F4} scale={r78CoinScale:F6} alpha={r78CoinAlpha:F6} expectedScale={r78CoinScaleExpected:F6} expectedAlpha={r78CoinAlphaExpected:F6}");

                    // ---- R81 REVIEW16-MECH-01: Collected-but-not-yet-updated gap frames ----
                    var r81PrevAuto = MenuSettings.AutoCollect;
                    MenuSettings.AutoCollect = false;
                    // Manual sun: CollectSunAt -> 0-tick Advance(0.004) -> Sync (no UpdateSuns yet).
                    rt73.SpawnSun(25, 400, 200);
                    var r81SunId = rt73.Suns.Max(s => s.Id);
                    syncSunViews73.Invoke(scene73, null);
                    var r81PreSunTok = rt73.Suns.First(s => s.Id == r81SunId);
                    var r81PreSunView = sunViewMap73[r81SunId] as SunSprite;
                    var r81PreSunScale = r81PreSunView?.Player?.Scale.X ?? -1f;
                    var r81SunClick = rt73.CollectSunAt(new Vector2(r81PreSunTok.X, r81PreSunTok.Y));
                    var r81ZeroTickBefore = rt73.Tick;
                    rt73.Advance(0.004);
                    var r81ZeroTickAfter = rt73.Tick;
                    syncSunViews73.Invoke(scene73, null);
                    var r81GapSun = rt73.Suns.First(s => s.Id == r81SunId);
                    var r81GapSunView = sunViewMap73[r81SunId] as SunSprite;
                    var r81GapSunScale = r81GapSunView?.Player?.Scale.X ?? -1f; var r81GapSunAlpha = r81GapSunView?.Player?.Opacity ?? -1f;
                    var r81SunGapOk = r81SunClick && r81GapSun.Collected && !r81GapSun.HasCollectionDistance && r81ZeroTickBefore == r81ZeroTickAfter &&
                        r81GapSunView?.Player is not null && MathF.Abs(r81GapSunScale - r81PreSunScale) < 0.001f &&
                        MathF.Abs(r81GapSunAlpha - 0.35f) < 0.001f && r81PreSunScale > 0.51f;
                    rt73.Step();
                    syncSunViews73.Invoke(scene73, null);
                    var r81AfterSun = rt73.Suns.First(s => s.Id == r81SunId);
                    var r81AfterSunView = sunViewMap73[r81SunId] as SunSprite;
                    var r81AfterSunScaleExpected = SunCoinRules.CollectedScaleForValue(r81AfterSun.Value, r81AfterSun.CollectionDistance);
                    var r81SunAfterOk = r81AfterSun.HasCollectionDistance && r81AfterSunView?.Player is not null &&
                        MathF.Abs(r81AfterSunView.Player.Scale.X - r81AfterSunScaleExpected) < 0.001f &&
                        MathF.Abs(r81AfterSunView.Player.Opacity - Mathf.Clamp(r81AfterSun.CollectionDistance * SunCoinRules.CollectAlphaFactor, SunCoinRules.CollectAlphaMin, 1f)) < 0.001f;
                    Check("R81 REVIEW16 manual Sun zero-tick frame: CollectSunAt→Advance(0.004) does not tick UpdateSuns; token.Collected=true/HasCollectionDistance=false; Player.Scale keeps pre-collect old Scale (not .5×valueScale) and opacity .35 (cd0); next real Step sets Has=true and pre-move formula",
                        r81SunGapOk && r81SunAfterOk,
                        $"click={r81SunClick} tick={r81ZeroTickBefore}->{r81ZeroTickAfter} preScale={r81PreSunScale:F4} gapScale={r81GapSunScale:F4} gapAlpha={r81GapSunAlpha:F4} gapHas={r81GapSun.HasCollectionDistance} afterHas={r81AfterSun.HasCollectionDistance} afterScale={r81AfterSunView?.Player?.Scale.X:F4} expectedAfterScale={r81AfterSunScaleExpected:F4} afterAlpha={r81AfterSunView?.Player?.Opacity:F4} cd={r81AfterSun.CollectionDistance:F4}");

                    // Manual coin: SpawnCoinForTest -> CollectCoinAt -> same zero-tick Advance(0.004).
                    var r81CoinId = rt73.SpawnCoinForTest(CoinKind.Silver, 500, 300, CoinSpawnMotion.Coin);
                    syncCoinViews73.Invoke(scene73, null);
                    var r81PreCoinTok = rt73.Coins.First(c => c.Id == r81CoinId);
                    var r81PreCoinView = coinViewMap73[r81CoinId] as CoinSprite;
                    var r81PreCoinScale = r81PreCoinView?.AppliedScale ?? -1f;
                    var r81CoinClick = rt73.CollectCoinAt(new Vector2(r81PreCoinTok.X + 30f, r81PreCoinTok.Y + 30f));
                    var r81CoinZeroBefore = rt73.Tick;
                    rt73.Advance(0.004);
                    var r81CoinZeroAfter = rt73.Tick;
                    syncCoinViews73.Invoke(scene73, null);
                    var r81GapCoin = rt73.Coins.First(c => c.Id == r81CoinId);
                    var r81GapCoinView = coinViewMap73[r81CoinId] as CoinSprite;
                    var r81GapCoinScale = r81GapCoinView?.AppliedScale ?? -1f; var r81GapCoinAlpha = r81GapCoinView?.AppliedAlpha ?? -1f;
                    var r81CoinGapOk = r81CoinClick && r81GapCoin.Collected && !r81GapCoin.HasCollectionDistance && r81CoinZeroBefore == r81CoinZeroAfter &&
                        r81GapCoinView is not null && MathF.Abs(r81GapCoinScale - r81PreCoinScale) < 0.001f &&
                        MathF.Abs(r81GapCoinAlpha - 0.35f) < 0.001f && r81PreCoinScale > 0.51f;
                    rt73.Step();
                    syncCoinViews73.Invoke(scene73, null);
                    var r81AfterCoin = rt73.Coins.First(c => c.Id == r81CoinId);
                    var r81AfterCoinView = coinViewMap73[r81CoinId] as CoinSprite;
                    var r81AfterCoinScaleExpected = Mathf.Clamp(r81AfterCoin.CollectionDistance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
                    var r81CoinAfterOk = r81AfterCoin.HasCollectionDistance && r81AfterCoinView is not null &&
                        MathF.Abs(r81AfterCoinView.AppliedScale - r81AfterCoinScaleExpected) < 0.001f &&
                        MathF.Abs(r81AfterCoinView.AppliedAlpha - Mathf.Clamp(r81AfterCoin.CollectionDistance * CoinRules.CollectAlphaFactor, CoinRules.CollectAlphaMin, 1f)) < 0.001f;
                    Check("R81 REVIEW16 manual coin zero-tick frame: CollectCoinAt→Advance(0.004) no collected UpdateCoins; Collected=true/HasCollectionDistance=false; AppliedScale keeps pre-collect old Scale and AppliedAlpha=.35; next real Step Has=true and pre-move formula",
                        r81CoinGapOk && r81CoinAfterOk,
                        $"click={r81CoinClick} tick={r81CoinZeroBefore}->{r81CoinZeroAfter} preScale={r81PreCoinScale:F4} gapScale={r81GapCoinScale:F4} gapAlpha={r81GapCoinAlpha:F4} gapHas={r81GapCoin.HasCollectionDistance} afterHas={r81AfterCoin.HasCollectionDistance} afterScale={r81AfterCoinView?.AppliedScale:F4} expectedAfterScale={r81AfterCoinScaleExpected:F4} afterAlpha={r81AfterCoinView?.AppliedAlpha:F4} cd={r81AfterCoin.CollectionDistance:F4}");

                    // Auto Collect ON: production SpawnSun/SpawnCoinForTest hooks set Collected at creation (before any collected update).
                    MenuSettings.AutoCollect = true;
                    rt73.SpawnSun(25, 520, 220);
                    var r81AutoSunId = rt73.Suns.Max(s => s.Id);
                    syncSunViews73.Invoke(scene73, null);
                    var r81AutoSun = rt73.Suns.First(s => s.Id == r81AutoSunId);
                    var r81AutoSunView = sunViewMap73[r81AutoSunId] as SunSprite;
                    var r81AutoSunGapScale = r81AutoSunView?.Player?.Scale.X ?? -1f; var r81AutoSunGapAlpha = r81AutoSunView?.Player?.Opacity ?? -1f;
                    var r81AutoSunGapOk = r81AutoSun.Collected && !r81AutoSun.HasCollectionDistance && r81AutoSun.Scale > 0.51f &&
                        r81AutoSunView?.Player is not null && MathF.Abs(r81AutoSunGapScale - r81AutoSun.Scale) < 0.001f && MathF.Abs(r81AutoSunGapAlpha - 0.35f) < 0.001f;
                    rt73.Step(); syncSunViews73.Invoke(scene73, null);
                    var r81AutoSunAfter = rt73.Suns.First(s => s.Id == r81AutoSunId);
                    var r81AutoSunAfterView = sunViewMap73[r81AutoSunId] as SunSprite;
                    var r81AutoSunAfterScaleExpected = SunCoinRules.CollectedScaleForValue(r81AutoSunAfter.Value, r81AutoSunAfter.CollectionDistance);
                    var r81AutoSunAfterOk = r81AutoSunAfter.HasCollectionDistance && r81AutoSunAfterView?.Player is not null &&
                        MathF.Abs(r81AutoSunAfterView.Player.Scale.X - r81AutoSunAfterScaleExpected) < 0.001f && r81AutoSunAfterView.Player.Scale.X > 0.51f;
                    Check("R81 REVIEW16 AutoCollect ON spawn sun first frame: production SpawnSun returns Collected=true immediately before any UpdateSuns; HasCollectionDistance=false; Player.Scale retains token.Scale(old) NOT .5×valueScale, alpha .35; next Step Has=true and pre-move formula (no 1-frame pop)",
                        r81AutoSunGapOk && r81AutoSunAfterOk,
                        $"spawnCollected={r81AutoSun.Collected} spawnHas={r81AutoSun.HasCollectionDistance} tokenScale={r81AutoSun.Scale:F4} firstScale={r81AutoSunGapScale:F4} firstAlpha={r81AutoSunGapAlpha:F4} afterHas={r81AutoSunAfter.HasCollectionDistance} afterScale={r81AutoSunAfterView?.Player?.Scale.X:F4} expectedAfter={r81AutoSunAfterScaleExpected:F4} cd={r81AutoSunAfter.CollectionDistance:F4}");

                    var r81AutoCoinId = rt73.SpawnCoinForTest(CoinKind.Gold, 500, 300, CoinSpawnMotion.Coin);
                    syncCoinViews73.Invoke(scene73, null);
                    var r81AutoCoin = rt73.Coins.First(c => c.Id == r81AutoCoinId);
                    var r81AutoCoinView = coinViewMap73[r81AutoCoinId] as CoinSprite;
                    var r81AutoCoinGapScale = r81AutoCoinView?.AppliedScale ?? -1f; var r81AutoCoinGapAlpha = r81AutoCoinView?.AppliedAlpha ?? -1f;
                    var r81AutoCoinGapOk = r81AutoCoin.Collected && !r81AutoCoin.HasCollectionDistance && r81AutoCoin.Scale > 0.51f &&
                        r81AutoCoinView is not null && MathF.Abs(r81AutoCoinGapScale - r81AutoCoin.Scale) < 0.001f && MathF.Abs(r81AutoCoinGapAlpha - 0.35f) < 0.001f;
                    rt73.Step(); syncCoinViews73.Invoke(scene73, null);
                    var r81AutoCoinAfter = rt73.Coins.First(c => c.Id == r81AutoCoinId);
                    var r81AutoCoinAfterView = coinViewMap73[r81AutoCoinId] as CoinSprite;
                    var r81AutoCoinAfterScaleExpected = Mathf.Clamp(r81AutoCoinAfter.CollectionDistance * CoinRules.CollectScaleFactor, CoinRules.CollectScaleMin, 1f);
                    var r81AutoCoinAfterOk = r81AutoCoinAfter.HasCollectionDistance && r81AutoCoinAfterView is not null &&
                        MathF.Abs(r81AutoCoinAfterView.AppliedScale - r81AutoCoinAfterScaleExpected) < 0.001f && r81AutoCoinAfterView.AppliedScale > 0.51f;
                    Check("R81 REVIEW16 AutoCollect ON spawn Gold coin first frame: production AddCoin auto hook Collected=true before first UpdateCoins; HasCollectionDistance=false; AppliedScale keeps token.Scale(old 1) NOT .5, AppliedAlpha .35; next Step Has=true and pre-move formula (no 1-frame pop)",
                        r81AutoCoinGapOk && r81AutoCoinAfterOk,
                        $"spawnCollected={r81AutoCoin.Collected} spawnHas={r81AutoCoin.HasCollectionDistance} tokenScale={r81AutoCoin.Scale:F4} firstScale={r81AutoCoinGapScale:F4} firstAlpha={r81AutoCoinGapAlpha:F4} afterHas={r81AutoCoinAfter.HasCollectionDistance} afterScale={r81AutoCoinAfterView?.AppliedScale:F4} expectedAfter={r81AutoCoinAfterScaleExpected:F4} cd={r81AutoCoinAfter.CollectionDistance:F4}");
                    MenuSettings.AutoCollect = r81PrevAuto;
                }
                scene73.QueueFree(); await Frames(2);
            }

            // ---- R83 REVIEW19-MECH-01/02: fresh real 5-1 Battle for synchronous FlowerPot reroll and pre-slope lob gate ----
            {
                var r83ProfilePath = WriteProfile("W5M1R83", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r83ProfilePath);
                var scene83 = packed.Instantiate<LevelScene>();
                SetFld(scene83, "_levelId", "5-1"); SetFld(scene83, "_seed", Seed);
                AddChild(scene83); await Frames(3);
                var rt83 = Fld<LevelRuntime>(scene83, "_runtime");
                var bridge83 = (ActorSceneBridge)rt83.Bridge;
                var combat83 = (IActorCombatBridge)rt83.Bridge;
                var g83 = 0; while (rt83.Phase == LevelPhase.Intro && g83++ < 50000) rt83.SeekTo(rt83.TimelineTick + 1);
                var r83Chosen = new[] { "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "BLOVER", "PEASHOOTER" }.Where(id => rt83.ChooserPoolSeedIds.Contains(id)).ToArray();
                if (rt83.Phase == LevelPhase.Chooser) rt83.ConfirmChooser(r83Chosen);
                g83 = 0; while (rt83.Phase != LevelPhase.Battle && g83++ < 50000) rt83.SeekTo(rt83.TimelineTick + 1);
                var r83CabSlot = -1; for (var csi = 0; csi < rt83.BattleCards.Count; csi++) if (rt83.BattleCards[csi].SeedId == "CABBAGE_PULT") r83CabSlot = csi;
                // --- FlowerPot: shared-RNG hash + preceding-consumer rate oracle at actual shovel death ---
                SetFld(rt83, "_battleSun", 500); if (r83CabSlot >= 0) rt83.BattleCards[r83CabSlot].CooldownTicks = 0;
                var r83PotPlanted = r83CabSlot >= 0 && rt83.TryPlant(r83CabSlot, 1, 1);
                var r83PotSnap = combat83.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34" && s.Row == 1 && MathF.Abs(s.X - 120f) < 0.6f);
                var r83PotCabSnap = combat83.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 1 && MathF.Abs(s.X - 120f) < 4f);
                rt83.Step();
                var r83PotState = r83PotSnap.Handle == 0 ? null : bridge83.TryGetActorState(r83PotSnap.Handle);
                var r83PotCabState = r83PotCabSnap.Handle == 0 ? null : bridge83.TryGetActorState(r83PotCabSnap.Handle);
                var r83PotRateCovered = r83PotState?.BodyAnimationRateFps ?? -99f;
                var r83PriorConsumer = (float)bridge83.Rng.NextFloatRange(7f); // preceding shared-RNG consumer
                var r83RngClone = bridge83.Rng.Clone();
                var r83ExpectedPotRate = 10f + (float)r83RngClone.NextFloatRange(5f);
                var r83PreHash = bridge83.Rng.StateHash();
                var r83ShovelOk = r83PotCabState is not null && combat83.ApplyDamageToActor((int)r83PotCabState.Handle, 999999, DamageKind.Shovel, DamageFlags.None);
                var r83PotAfter = r83PotSnap.Handle == 0 ? null : bridge83.TryGetActorState(r83PotSnap.Handle);
                var r83PotRateAtDeath = r83PotAfter?.BodyAnimationRateFps ?? -99f;
                var r83HashAtDeath = bridge83.Rng.StateHash(); var r83ExpectedHash = r83RngClone.StateHash();
                var r83HashBeforeDelayedTick = r83HashAtDeath; var r83RateBeforeDelayedTick = r83PotRateAtDeath;
                if (r83PotAfter is not null) r83PotAfter.GetComponent<FlowerPotComponent>()!.Tick(r83PotAfter, new ActorContext(r83PotAfter, bridge83));
                var r83DelayedTickHash = bridge83.Rng.StateHash(); var r83DelayedTickRate = r83PotAfter?.BodyAnimationRateFps ?? -99f;
                var r83PotSyncOk = r83PotPlanted && r83ShovelOk && r83PotState is not null && r83PotCabState is not null &&
                    MathF.Abs(r83PotRateCovered) < 0.001f && MathF.Abs(r83PotRateAtDeath - r83ExpectedPotRate) < 0.0001f &&
                    r83HashAtDeath == r83ExpectedHash && r83PreHash != r83HashAtDeath &&
                    r83DelayedTickHash == r83HashBeforeDelayedTick && MathF.Abs(r83DelayedTickRate - r83RateBeforeDelayedTick) < 0.0001f;
                GD.Print($"R49 R83 POT tag={_tag} wide={(_wide ? 1 : 0)} planted={r83PotPlanted} shovelOk={r83ShovelOk} coveredRate={r83PotRateCovered:F4} priorConsumer={r83PriorConsumer:R} expectedRate={r83ExpectedPotRate:R} deathRate={r83PotRateAtDeath:R} preHash={r83PreHash:X16} deathHash={r83HashAtDeath:X16} expectedHash={r83ExpectedHash:X16} delayedHash={r83DelayedTickHash:X16} delayedRate={r83DelayedTickRate:R}");
                Check("R83 REVIEW19-MECH-01 FlowerPot uncovered reroll at real shovel Plant::Die point: preceding shared-RNG consumer then death takes NEXT token synchronously (rate==10+oracle nextFloat(5)); RNG StateHash equals oracle after exactly one draw and changes from preHash; delayed FlowerPotComponent.Tick draws no RNG and keeps same rate (no next-tick delay)",
                    r83PotSyncOk,
                    $"planted={r83PotPlanted} coveredRate={r83PotRateCovered:F4} expectedRate={r83ExpectedPotRate:R} deathRate={r83PotRateAtDeath:R} preHash={r83PreHash:X16} deathHash={r83HashAtDeath:X16} expectedHash={r83ExpectedHash:X16} delayedSameHash={r83DelayedTickHash == r83HashBeforeDelayedTick} delayedSameRate={MathF.Abs(r83DelayedTickRate - r83RateBeforeDelayedTick) < 0.0001f}");

                // --- Lobbed projectile: real Cabbage-pult on roof (0,2) vs Z_21 AT_BOTTOM at x411 row2 ---
                SetFld(rt83, "_battleSun", 500); if (r83CabSlot >= 0) rt83.BattleCards[r83CabSlot].CooldownTicks = 0;
                var r83LobCabPlanted = r83CabSlot >= 0 && rt83.TryPlant(r83CabSlot, 0, 2);
                var r83LobCabSnap = combat83.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2 && MathF.Abs(s.X - 40f) < 4f);
                var r83LobCabState = r83LobCabSnap.Handle == 0 ? null : bridge83.TryGetActorState(r83LobCabSnap.Handle);
                var r83BungeeH = rt83.Bridge.Spawn(new ActorSpawnRequest("Z_21", 411f, 210f, 2, true, false, string.Empty, Array.Empty<string>()));
                var r83BungeeState = bridge83.TryGetActorState(r83BungeeH.Id);
                r83BungeeState.BungeePhase = BungeeComponent.AtBottom; r83BungeeState.StateTimer = 100000;
                r83BungeeState.Altitude = 0f; r83BungeeState.Row = 2; r83BungeeState.X = 411f; r83BungeeState.Y = 210f;
                r83BungeeState.SetBodySpanOverride(-20f, 110f); r83BungeeState.BodyTopOffset = 22f; r83BungeeState.BungeeAnimElapsed = 0;
                if (r83LobCabState is not null) r83LobCabState.AttackCooldown = 1;
                var r83Hp0 = combat83.SnapshotActors().FirstOrDefault(s => s.Handle == r83BungeeH.Id).Health;
                var r83ZPre115 = float.NaN; var r83ZPre116 = float.NaN; var r83ZPost116 = float.NaN;
                var r83Allow115 = true; var r83Allow116 = true; var r83HpAt116 = -1; var r83LastLiveAge = -1; var r83HitAge = -1; var r83HpAfterHit = -1;
                for (var gLob = 0; gLob < 600; gLob++)
                {
                    rt83.Step();
                    var r83LiveLob = rt83.Projectiles.OfType<LobbedProjectile>().FirstOrDefault(pl => pl.ProjectileId == "CABBAGE");
                    if (r83LiveLob is not null)
                    {
                        r83LastLiveAge = r83LiveLob.AgeTicks;
                        if (r83LiveLob.AgeTicks == 115) { r83ZPre115 = r83LiveLob.PreSlopeZ; r83Allow115 = r83LiveLob.CollisionAllowedThisTick; }
                        if (r83LiveLob.AgeTicks == 116) { r83ZPre116 = r83LiveLob.PreSlopeZ; r83ZPost116 = r83LiveLob.Z; r83Allow116 = r83LiveLob.CollisionAllowedThisTick; r83HpAt116 = combat83.SnapshotActors().FirstOrDefault(s => s.Handle == r83BungeeH.Id).Health; }
                    }
                    var r83HpNow = combat83.SnapshotActors().FirstOrDefault(s => s.Handle == r83BungeeH.Id).Health;
                    if (r83HpNow < r83Hp0)
                    {
                        r83HitAge = r83LiveLob?.AgeTicks ?? (r83LastLiveAge + 1); r83HpAfterHit = r83HpNow; break;
                    }
                }
                var r83LobOk = r83LobCabPlanted && r83LobCabState is not null && r83HitAge == 117 &&
                    MathF.Abs(r83ZPre115 - (-37.0465279f)) < 0.02f && MathF.Abs(r83ZPre116 - (-30.6919518f)) < 0.02f &&
                    MathF.Abs(r83ZPost116 - (-29.9190331f)) < 0.02f && r83ZPost116 > -30f && !r83Allow116 && r83HpAt116 == r83Hp0 &&
                    r83HpAfterHit == r83Hp0 - 40;
                GD.Print($"R49 R83 LOB tag={_tag} wide={(_wide ? 1 : 0)} planted={r83LobCabPlanted} age115pre={r83ZPre115:R} allow115={r83Allow115} age116pre={r83ZPre116:R} age116post={r83ZPost116:R} allow116={r83Allow116} hp0={r83Hp0} hpAt116={r83HpAt116} hitAge={r83HitAge} hpAfter={r83HpAfterHit} lastLiveAge={r83LastLiveAge}");
                Check("R83 REVIEW19-MECH-02 real roof Cabbage lob vs Bungee AT_BOTTOM: age116 PreSlopeZ==-30.6919518 <= -30 blocks collision even though post-slope Z==-29.9190331 > -30; Bungee HP unchanged at age116; next age117 allowed and real hit drops HP by40 (hitAge117, not early age116); final post-slope Z/slope handoff preserved",
                    r83LobOk,
                    $"planted={r83LobCabPlanted} age115pre={r83ZPre115:R} allow115={r83Allow115} age116pre={r83ZPre116:R} age116post={r83ZPost116:R} allow116={r83Allow116} hp0={r83Hp0} hpAt116={r83HpAt116} hpAfter={r83HpAfterHit} hitAge={r83HitAge} lastLiveAge={r83LastLiveAge}");
                await Frames(1); await Shot("11_r83_lob_preslope_gate");
                scene83.QueueFree(); await Frames(2);
            }

            // ---- R84 REVIEW20-VIS-01: covered FlowerPot presentation speed/cursor freeze (real Sprite.Body) ----
            {
                var r84ProfilePath = WriteProfile("W5M1R84V", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r84ProfilePath);
                var scene84 = packed.Instantiate<LevelScene>();
                SetFld(scene84, "_levelId", "5-1"); SetFld(scene84, "_seed", Seed);
                AddChild(scene84); await Frames(3);
                var rt84 = Fld<LevelRuntime>(scene84, "_runtime"); var bridge84 = (ActorSceneBridge)rt84.Bridge; var combat84 = (IActorCombatBridge)rt84.Bridge;
                var g84 = 0; while (rt84.Phase == LevelPhase.Intro && g84++ < 50000) rt84.SeekTo(rt84.TimelineTick + 1);
                var r84Chosen = new[] { "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "BLOVER", "PEASHOOTER" }.Where(id => rt84.ChooserPoolSeedIds.Contains(id)).Take(rt84.ChooserRequiredCount).ToArray();
                if (rt84.Phase == LevelPhase.Chooser) rt84.ConfirmChooser(r84Chosen);
                g84 = 0; while (rt84.Phase != LevelPhase.Battle && g84++ < 50000) rt84.SeekTo(rt84.TimelineTick + 1);
                var r84CabSlot = -1; for (var csi = 0; csi < rt84.BattleCards.Count; csi++) if (rt84.BattleCards[csi].SeedId == "CABBAGE_PULT") r84CabSlot = csi;
                SetFld(rt84, "_battleSun", 500); if (r84CabSlot >= 0) rt84.BattleCards[r84CabSlot].CooldownTicks = 0;
                var r84PotPlanted = r84CabSlot >= 0 && rt84.TryPlant(r84CabSlot, 1, 1);
                var r84PotSnap = combat84.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34" && s.Row == 1 && MathF.Abs(s.X - 120f) < 0.6f);
                var r84CabSnap = combat84.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 1 && MathF.Abs(s.X - 120f) < 8f);
                // Seed a nonzero idle cursor while the pot is still uncovered/moving, then cover it:
                // the freeze assertion below must hold on a real mid-cycle cursor, not only at zero.
                var r84SeedMap = (System.Collections.IDictionary)PrivField(bridge84, "_actors")!;
                var r84SeedNode = r84PotSnap.Handle == 0 ? null : r84SeedMap[(long)r84PotSnap.Handle];
                if (r84SeedNode is not null)
                {
                    r84SeedNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(r84SeedNode, null);
                    var r84SeedBody = Prop(Prop(r84SeedNode, "Sprite"), "Body");
                    if (r84SeedBody is not null)
                    {
                        var r84SeedAdvance = r84SeedBody.GetType().GetMethods(Flags).First(m => m.Name == "Advance" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(float));
                        r84SeedAdvance.Invoke(r84SeedBody, new object[] { 0.02f }); r84SeedAdvance.Invoke(r84SeedBody, new object[] { 0.02f });
                    }
                }
                rt84.Step();
                var r84PotState = r84PotSnap.Handle == 0 ? null : bridge84.TryGetActorState(r84PotSnap.Handle);
                var r84CabState = r84CabSnap.Handle == 0 ? null : bridge84.TryGetActorState(r84CabSnap.Handle);
                var r84ActorMap = (System.Collections.IDictionary)PrivField(bridge84, "_actors")!;
                var r84PotNode = r84PotSnap.Handle == 0 ? null : r84ActorMap[(long)r84PotSnap.Handle];
                var r84CabNode = r84CabSnap.Handle == 0 ? null : r84ActorMap[(long)r84CabSnap.Handle];
                var r84PotRate = r84PotState?.BodyAnimationRateFps ?? -1f;
                if (r84PotNode is not null) r84PotNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(r84PotNode, null);
                var r84PotSprite = Prop(r84PotNode, "Sprite"); var r84PotBody = Prop(r84PotSprite, "Body");
                var r84PotSpeed = r84PotBody is null ? -1f : (float)(Prop(r84PotBody, "Speed") ?? -1f);
                var r84PotCursor0 = r84PotBody is null ? -1f : (float)(Prop(r84PotBody, "Cursor") ?? -1f);
                if (r84PotBody is not null)
                {
                    var r84Advance = r84PotBody.GetType().GetMethods(Flags).First(m => m.Name == "Advance" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(float));
                    r84Advance.Invoke(r84PotBody, new object[] { 0.01f }); r84Advance.Invoke(r84PotBody, new object[] { 0.01f }); r84Advance.Invoke(r84PotBody, new object[] { 0.01f });
                }
                var r84PotCursor1 = r84PotBody is null ? -1f : (float)(Prop(r84PotBody, "Cursor") ?? -1f);
                var r84CoveredOk = r84PotPlanted && r84PotState is not null && MathF.Abs(r84PotRate) < 0.001f && r84PotBody is not null &&
                    MathF.Abs(r84PotSpeed) < 0.001f && MathF.Abs(r84PotCursor1 - r84PotCursor0) < 0.0001f;
                // Non-pot rate0 is the unset sentinel: it must keep the old base-fps fallback (Speed 1), not freeze.
                var r84CabOriginalRate = r84CabState?.BodyAnimationRateFps ?? -1f;
                var r84CabSpeedZero = -1f;
                if (r84CabState is not null && r84CabNode is not null)
                {
                    r84CabState.BodyAnimationRateFps = 0f;
                    r84CabNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(r84CabNode, null);
                    var r84CabBody = Prop(Prop(r84CabNode, "Sprite"), "Body"); r84CabSpeedZero = r84CabBody is null ? -1f : (float)(Prop(r84CabBody, "Speed") ?? -1f);
                    r84CabState.BodyAnimationRateFps = r84CabOriginalRate;
                }
                var r84OtherPlantOk = r84CabState is not null && r84CabOriginalRate > 0f && MathF.Abs(r84CabSpeedZero - 1f) < 0.001f;
                Check("R84 REVIEW20-VIS-01 covered FlowerPot rate0 freezes presentation: real ActorSprite.Body.Speed==0 while token rate==0 (covered), Body.Advance(0.01)x3 leaves Cursor unchanged; other non-pot plant rate0 still uses baseFps fallback Speed==1 (not mistakenly frozen)",
                    r84CoveredOk && r84OtherPlantOk,
                    $"planted={r84PotPlanted} simRate={r84PotRate:F4} potSpeed={r84PotSpeed:F6} cursor0={r84PotCursor0:F6} cursor1={r84PotCursor1:F6} cursorDelta={r84PotCursor1 - r84PotCursor0:F6} cabOriginalRate={r84CabOriginalRate:F4} cabRate0Speed={r84CabSpeedZero:F6}");
                await Frames(1); await Shot("12_r84_covered_pot_frozen_presentation");
                scene84.QueueFree(); await Frames(2);
            }

            // ---- R84 REVIEW20-MECH-01: real 5-1 Squash jumps pot(4,2)→col5, dies at landing but must reroll original-col pot ----
            {
                var r84ProfilePath = WriteProfile("W5M1R84S", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r84ProfilePath);
                var scene85 = packed.Instantiate<LevelScene>();
                SetFld(scene85, "_levelId", "5-1"); SetFld(scene85, "_seed", Seed);
                AddChild(scene85); await Frames(3);
                var rt85 = Fld<LevelRuntime>(scene85, "_runtime"); var bridge85 = (ActorSceneBridge)rt85.Bridge; var combat85 = (IActorCombatBridge)rt85.Bridge;
                var g85 = 0; while (rt85.Phase == LevelPhase.Intro && g85++ < 50000) rt85.SeekTo(rt85.TimelineTick + 1);
                var r84SChosen = new[] { "SQUASH", "CABBAGE_PULT", "SPIKEWEED", "CHOMPER", "POTATO_MINE", "PEASHOOTER" }.Where(id => rt85.ChooserPoolSeedIds.Contains(id)).Take(rt85.ChooserRequiredCount).ToArray();
                if (rt85.Phase == LevelPhase.Chooser) rt85.ConfirmChooser(r84SChosen);
                g85 = 0; while (rt85.Phase != LevelPhase.Battle && g85++ < 50000) rt85.SeekTo(rt85.TimelineTick + 1);
                var r84SquashSlot = -1; for (var csi = 0; csi < rt85.BattleCards.Count; csi++) if (rt85.BattleCards[csi].SeedId == "SQUASH") r84SquashSlot = csi;
                var r84Pot4X = BoardGeometry.GridToPixelX(4); var r84Pot5X = BoardGeometry.GridToPixelX(5);
                SetFld(rt85, "_battleSun", 500); if (r84SquashSlot >= 0) rt85.BattleCards[r84SquashSlot].CooldownTicks = 0;
                var r84SquashPlanted = r84SquashSlot >= 0 && rt85.TryPlant(r84SquashSlot, 4, 2);
                var r84Pot4Snap = combat85.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34" && s.Row == 2 && MathF.Abs(s.X - r84Pot4X) < 0.6f);
                var r84SquashSnap = combat85.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 2);
                var r84Pot4 = r84Pot4Snap.Handle == 0 ? null : bridge85.TryGetActorState(r84Pot4Snap.Handle);
                var r84Squash = r84SquashSnap.Handle == 0 ? null : bridge85.TryGetActorState(r84SquashSnap.Handle);
                rt85.Step();
                var r84Pot4RateBefore = r84Pot4?.BodyAnimationRateFps ?? -1f;
                // Decoy live FlowerPot at landing column 5: old dynamic CellColumn(squash.X) would roll this one.
                var r84DecoyH = rt85.Bridge.Spawn(new ActorSpawnRequest("P_34", r84Pot5X,
                    BoardGeometry.GridToPixelY(5, 2, TerrainKind.Roof), 2, true, false, string.Empty, Array.Empty<string>()));
                var r84Decoy = bridge85.TryGetActorState(r84DecoyH.Id);
                const float r84DecoyRateSentinel = 1.2345f;
                r84Decoy.BodyAnimationRateFps = r84DecoyRateSentinel;
                var r84Z01H = rt85.Bridge.Spawn(new ActorSpawnRequest("Z_01", 440f,
                    BoardGeometry.GetZombiePosYBasedOnRow(440f, 2, TerrainKind.Roof), 2, false, false, string.Empty, Array.Empty<string>()));
                var r84Z01 = bridge85.TryGetActorState(r84Z01H.Id);
                var r84ActorMap85 = (System.Collections.IDictionary)PrivField(bridge85, "_actors")!;
                var r84SquashNode = r84Squash is null ? null : r84ActorMap85[(long)r84Squash.Handle];
                var r85AirCross = false; var r85LandHold = false; var r85CrossStep = -1; var r85LandStep = -1;
                var r85CrossX = float.NaN; var r85CrossDraw = float.NaN; var r85CrossDynamic = float.NaN; var r85CrossHelper = float.NaN; var r85CrossShadowY = float.NaN;
                var r85LandX = float.NaN; var r85LandY = float.NaN; var r85LandDraw = float.NaN; var r85LandDynamic = float.NaN; var r85LandHelper = float.NaN; var r85LandShadowY = float.NaN;
                var r86DustFound = false; var r86DustCount = 0; var r86DustCenterX = float.NaN; var r86DustCenterY = float.NaN; var r86DustZ = int.MinValue;
                var r85NodeType = r84SquashNode?.GetType().FullName ?? "null"; var r85SpriteType = "unset"; var r85FieldNames = "";
                var r84PreHash = bridge85.Rng.StateHash(); var r84HashBeforeDeath = r84PreHash;
                var r84DeathStep = -1; var r84Pot4RateAtDeath = -1f; var r84DecoyAtDeath = -999f; var r84HashAtDeath = 0UL; var r84DeathX = float.NaN; var r84DeathColumn = -1; var r84PlantColumn = -1;
                var r84PreDeathClone = bridge85.Rng.Clone();
                for (var gStep = 0; gStep < 500 && r84Squash is not null; gStep++)
                {
                    r84HashBeforeDeath = bridge85.Rng.StateHash(); r84PreDeathClone = bridge85.Rng.Clone();
                    rt85.Step();
                    if (r84SquashNode is not null)
                    {
                        r84SquashNode.GetType().GetMethod("SyncVisualFrame", Flags)!.Invoke(r84SquashNode, null);
                        var r85Sprite = Prop(r84SquashNode, "Sprite");
                        r85SpriteType = r85Sprite?.GetType().FullName ?? "null";
                        r85FieldNames = r85Sprite is null ? "" : string.Join(",", r85Sprite.GetType().GetFields(Flags).Select(f => f.Name));
                        if (r85Sprite is not null)
                        {
                            var r85Draw = (float)(PrivFieldDeep(r85Sprite, "_drawHeightOffsetY") ?? float.NaN);
                            var r85Dynamic = (float)(PrivFieldDeep(r85Sprite, "_dynamicDrawHeightOffsetY") ?? float.NaN);
                            var r85Shadow = PrivFieldDeep(r85Sprite, "_shadow");
                            var r85ShadowY = r85Shadow is null ? float.NaN : ((Vector2)(Prop(r85Shadow, "Position") ?? Vector2.Zero)).Y;
                            var r85Helper = (float)(typeof(Actor).GetMethod("PlantDrawHeightOffsetFor", Flags)!.Invoke(null, new object?[] { r84Squash, bridge85 }) ?? float.NaN);
                            if (!r85AirCross && r84Squash.State == SquashComponent.StateRising && PlantStackRules.CellColumn(r84Squash.X) >= 5)
                            {
                                r85AirCross = true; r85CrossStep = gStep; r85CrossX = r84Squash.X; r85CrossDraw = r85Draw;
                                r85CrossDynamic = r85Dynamic; r85CrossHelper = r85Helper; r85CrossShadowY = r85ShadowY;
                            }
                            if (!r85LandHold && r84Squash.State == SquashComponent.StateDoneFalling)
                            {
                                r85LandHold = true; r85LandStep = gStep; r85LandX = r84Squash.X; r85LandY = r84Squash.Y; r85LandDraw = r85Draw;
                                r85LandDynamic = r85Dynamic; r85LandHelper = r85Helper; r85LandShadowY = r85ShadowY;
                                // R86 REVIEW22-MECH-01: capture the real dust_squash node spawned by this land tick.
                                var r86DustNodes = scene85.FindChildren("ParticleEffect_dust_squash*", "", true, false).OfType<ParticleEffectNode>().ToList();
                                if (r86DustNodes.Count == 0) { await Frames(1); r86DustNodes = scene85.FindChildren("ParticleEffect_dust_squash*", "", true, false).OfType<ParticleEffectNode>().ToList(); }
                                r86DustCount = r86DustNodes.Count;
                                if (r86DustNodes.Count > 0 && r86DustNodes[0].State is { } r86DustState)
                                {
                                    r86DustFound = true; r86DustCenterX = r86DustState.CenterX; r86DustCenterY = r86DustState.CenterY; r86DustZ = r86DustNodes[0].ZIndex;
                                }
                            }
                        }
                    }
                    if (r84Squash.RemoveRequested)
                    {
                        r84DeathStep = gStep; r84Pot4RateAtDeath = r84Pot4?.BodyAnimationRateFps ?? -1f;
                        r84DecoyAtDeath = r84Decoy.BodyAnimationRateFps; r84HashAtDeath = bridge85.Rng.StateHash();
                        r84DeathX = r84Squash.X; r84DeathColumn = PlantStackRules.CellColumn(r84Squash.X); r84PlantColumn = r84Squash.PlantCellColumn;
                        break;
                    }
                }
                var r86DustOk = r85LandHold && r86DustFound && r86DustCount == 1 &&
                    MathF.Abs(r86DustCenterX - (r85LandX + 40f)) < 0.01f && MathF.Abs(r86DustCenterY - (r85LandY + 69f)) < 0.01f &&
                    MathF.Abs(r86DustCenterY - (r85LandY + 80f)) > 10f && r86DustZ == RowBandZ.Dust(2);
                GD.Print($"R49 R86 ROOF DUST tag={_tag} wide={(_wide ? 1 : 0)} landStep={r85LandStep} actorX={r85LandX:R} actorY={r85LandY:R} dustFound={r86DustFound} dustCount={r86DustCount} center=({r86DustCenterX:R},{r86DustCenterY:R}) expected=({r85LandX + 40f:R},{r85LandY + 69f:R}) oldWrongY={r85LandY + 80f:R} dustZ={r86DustZ}");
                Check("R86 REVIEW22-MECH-01 real roof Squash land tick dust_squash center == (mX+40, mY+69) (host.Terrain==Roof), NOT ground-80/mY+80: particle node State.Center uses roof data offset69 (11px higher), X/Z preserved",
                    r86DustOk,
                    $"landStep={r85LandStep} actor=({r85LandX:R},{r85LandY:R}) dustCount={r86DustCount} center=({r86DustCenterX:R},{r86DustCenterY:R}) expected=({r85LandX + 40f:R},{r85LandY + 69f:R}) ground80=({r85LandX + 40f:R},{r85LandY + 80f:R}) z={r86DustZ} expectedZ={RowBandZ.Dust(2)}");
                var r85DrawOk = r85AirCross && r85LandHold &&
                    MathF.Abs(r85CrossHelper - (-5f)) < 0.01f && MathF.Abs(r85LandHelper - (-5f)) < 0.01f &&
                    MathF.Abs(r85CrossDraw - (-5f)) < 0.01f && MathF.Abs(r85CrossDynamic) < 0.001f &&
                    MathF.Abs(r85LandDraw - (-5f)) < 0.01f && MathF.Abs(r85LandDynamic) < 0.001f &&
                    float.IsFinite(r85CrossShadowY) && float.IsFinite(r85LandShadowY);
                GD.Print($"R49 R85 DRAW tag={_tag} wide={(_wide ? 1 : 0)} firstAirCross={r85AirCross} crossStep={r85CrossStep} crossX={r85CrossX:R} crossState=Rising crossHelper={r85CrossHelper:R} drawHeight={r85CrossDraw:R} dynamicDrawDelta={r85CrossDynamic:R} shadowY={r85CrossShadowY:R} landingHold={r85LandHold} landStep={r85LandStep} landX={r85LandX:R} landState=DoneFalling landHelper={r85LandHelper:R} drawHeightLand={r85LandDraw:R} dynamicDrawDeltaLand={r85LandDynamic:R} shadowYLand={r85LandShadowY:R}");
                GD.Print($"R49 R85 DEBUG node={r85NodeType} sprite={r85SpriteType} fields={r85FieldNames}");
                Check("R85 REVIEW21-MECH-01 real roof Squash from pot(4,2) stays over moving X into col5: at first airborne cross (StateRising X>=440) and during landed hold (StateDoneFalling), PlantDrawHeightOffsetFor/actorSprite draw height remains -5 and dynamic draw delta stays 0 (body and shadow do not drop 5px); shadow node exists/y tracked; invariant PlantCellColumn==4 preserved",
                    r85DrawOk,
                    $"cross={r85AirCross}@{r85CrossStep} x={r85CrossX:R} helper={r85CrossHelper:R} draw={r85CrossDraw:R} dynamic={r85CrossDynamic:R} shadowY={r85CrossShadowY:R}; land={r85LandHold}@{r85LandStep} x={r85LandX:R} helper={r85LandHelper:R} draw={r85LandDraw:R} dynamic={r85LandDynamic:R} shadowY={r85LandShadowY:R}");
                var r84NextFloatFromPreDeath = (float)r84PreDeathClone.NextFloatRange(5f);
                var r84ExpectedDeathHash = r84PreDeathClone.StateHash();
                var r84SquashOk = r84SquashPlanted && r84Squash is not null && r84Pot4 is not null && r84DeathStep >= 0 &&
                    MathF.Abs(r84Pot4RateBefore) < 0.001f && r84PlantColumn == 4 && r84DeathColumn == 5 && r84DeathX >= r84Pot5X && r84DeathX < r84Pot5X + 80f &&
                    MathF.Abs(r84Pot4RateAtDeath - (10f + r84NextFloatFromPreDeath)) < 0.0001f &&
                    r84Pot4RateAtDeath >= 10f && r84Pot4RateAtDeath <= 15f && MathF.Abs(r84DecoyAtDeath - r84DecoyRateSentinel) < 0.0001f &&
                    r84HashAtDeath != r84HashBeforeDeath && r84HashAtDeath == r84ExpectedDeathHash;
                GD.Print($"R49 R84 SQUASH tag={_tag} wide={(_wide ? 1 : 0)} planted={r84SquashPlanted} pot4X={r84Pot4X:F1} pot5X={r84Pot5X:F1} pot4RateBefore={r84Pot4RateBefore:R} deathStep={r84DeathStep} deathX={r84DeathX:R} deathColumn={r84DeathColumn} plantCellColumn={r84PlantColumn} pot4RateAtDeath={r84Pot4RateAtDeath:R} decoyRate={r84DecoyAtDeath:R} decoySentinel={r84DecoyRateSentinel:R} preDeathHash={r84HashBeforeDeath:X16} deathHash={r84HashAtDeath:X16} expectedHash={r84ExpectedDeathHash:X16} preDeathNextFloat5={r84NextFloatFromPreDeath:R}");
                Check("R84 REVIEW20-MECH-01 real 5-1 Squash on pot(4,2) jumps to landing x449 col5 and dies: invariant PlantCellColumn remains4 while CellColumn(X) moves to5; original pot(4,2) covered rate0→10..15 at death, landing-column decoy pot stays sentinel (not rerolled), shared RNG hash advances at death (original pot gets the roll)",
                    r84SquashOk,
                    $"planted={r84SquashPlanted} rateBefore={r84Pot4RateBefore:R} deathStep={r84DeathStep} deathX={r84DeathX:R} deathCol={r84DeathColumn} plantCol={r84PlantColumn} rateDeath={r84Pot4RateAtDeath:R} decoy={r84DecoyAtDeath:R} hashBefore={r84HashBeforeDeath:X16} hashDeath={r84HashAtDeath:X16}");
                await Frames(1); await Shot("13_r84_squash_landing_col_pot_reroll");
                scene85.QueueFree(); await Frames(2);
            }

            // ---- R87 REVIEW24-VIS-01: all Plant::Fire shooters on roof pots get one -5 Y tail; Starfruit bypass gets none; Cabbage lob gets -5 once ----
            {
                var r87ProfilePath = WriteProfile("W5M1R87", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r87ProfilePath);
                var scene86 = packed.Instantiate<LevelScene>();
                SetFld(scene86, "_levelId", "5-1"); SetFld(scene86, "_seed", Seed);
                AddChild(scene86); await Frames(3);
                var rt86 = Fld<LevelRuntime>(scene86, "_runtime"); var bridge86 = (ActorSceneBridge)rt86.Bridge; var combat86 = (IActorCombatBridge)rt86.Bridge;
                SetFld(rt86, "_waveCountdown", 1000000000);
                var g86 = 0; while (rt86.Phase == LevelPhase.Intro && g86++ < 50000) rt86.SeekTo(rt86.TimelineTick + 1);
                var r87Chosen = new[] { "PEASHOOTER", "REPEATER", "THREEPEATER", "CACTUS", "CABBAGE_PULT", "STARFRUIT" };
                if (rt86.Phase == LevelPhase.Chooser) rt86.ConfirmChooser(r87Chosen);
                g86 = 0; while (rt86.Phase != LevelPhase.Battle && g86++ < 50000) rt86.SeekTo(rt86.TimelineTick + 1);
                SetFld(rt86, "_waveCountdown", 1000000000); SetFld(rt86, "_skySunCountdown", 1000000000); SetFld(rt86, "_battleSun", 1000000);
                var r87ActorMap = (System.Collections.IDictionary)PrivField(bridge86, "_actors")!;
                var r87Cases = new List<R87ShotCase>
                {
                    new() { Seed="PEASHOOTER", ActorId="P_01", ProjectileId="PEA", Col=0, Row=0, PotApplies=true },
                    new() { Seed="REPEATER", ActorId="P_08", ProjectileId="PEA", Col=1, Row=1, PotApplies=true },
                    new() { Seed="THREEPEATER", ActorId="P_19", ProjectileId="PEA", Col=2, Row=2, PotApplies=true },
                    new() { Seed="CACTUS", ActorId="P_27", ProjectileId="SPIKE", Col=3, Row=3, PotApplies=true },
                    new() { Seed="CABBAGE_PULT", ActorId="P_33", ProjectileId="CABBAGE", Col=4, Row=4, PotApplies=true, Lob=true },
                    new() { Seed="STARFRUIT", ActorId="P_30", ProjectileId="STAR", Col=1, Row=0, PotApplies=false },
                };
                foreach (var c in r87Cases)
                {
                    for (var i = 0; i < rt86.BattleCards.Count; i++) if (string.Equals(rt86.BattleCards[i].SeedId, c.Seed, StringComparison.OrdinalIgnoreCase)) c.Slot = i;
                    if (c.Slot < 0) continue;
                    rt86.BattleCards[c.Slot].CooldownTicks = 0;
                    c.Planted = rt86.TryPlant(c.Slot, c.Col, c.Row);
                    var r87Snap = bridge86.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == c.ActorId && s.Row == c.Row && MathF.Abs(s.X - BoardGeometry.GridToPixelX(c.Col)) < 0.6f);
                    if (r87Snap.Handle != 0) { c.State = bridge86.TryGetActorState(r87Snap.Handle); c.Node = r87ActorMap[(long)r87Snap.Handle] as Actor; }
                }
                for (var row = 0; row < 5; row++)
                    rt86.Bridge.Spawn(new ActorSpawnRequest("Z_01", 560f, BoardGeometry.GetZombiePosYBasedOnRow(560f, row, TerrainKind.Roof), row, false, false, string.Empty, Array.Empty<string>()));
                var r87Setup = r87Cases.All(c => c.Planted && c.State is not null && c.Node is not null) && rt86.RoofFlowerPotsPlaced == 25;
                Check("R87 setup real 5-1 chooser six cards (PEA/REPEATER/THREEPEATER/CACTUS/CABBAGE/STARFRUIT) planted on preplaced roof pots + real targets; no synthetic shooter/pot",
                    r87Setup,
                    $"phase={rt86.Phase} pots={rt86.RoofFlowerPotsPlaced} " + string.Join("; ", r87Cases.Select(c => $"{c.Seed}:slot={c.Slot},planted={c.Planted},actor={(c.State?.ActorId.Value ?? "null")},col={c.Col},row={c.Row},x={c.State?.X:R},y={c.State?.Y:R},pot={bridge86.HasFlowerPotAt(c.Col, c.Row)}")));
                if (r87Setup)
                {
                    var r87Seen = new HashSet<int>(); var r87CapturedAt = -1;
                    for (var step = 0; step < 1800; step++)
                    {
                        rt86.Step();
                        foreach (var c in r87Cases) c.Node?.SyncVisualFrame();
                        foreach (var pr in rt86.Projectiles)
                        {
                            if (!r87Seen.Add(pr.Id)) continue;
                            foreach (var c in r87Cases)
                            {
                                if (c.Captured || c.State is null) continue;
                                if (pr.Row != c.Row || !string.Equals(pr.ProjectileId, c.ProjectileId, StringComparison.OrdinalIgnoreCase)) continue;
                                if (pr.X < c.State.X - 1f) continue;
                                var st = c.State; var shoot = st.ActiveShoot ?? st.Definition.Shoot;
                                c.Captured = true; c.CapStep = step; c.CapId = pr.Id; c.CapRow = pr.Row; c.ProjX = pr.X; c.ProjY = pr.Y;
                                c.ActorX = st.X; c.ActorY = st.Y; c.MuzzleY = st.MuzzleLocalY; c.OriginY = shoot?.OriginY; c.ShootLayer = shoot?.Layer ?? "";
                                c.BaseX = shoot?.OriginX is float ox ? st.X + ox : st.X + st.MuzzleLocalX;
                                c.BaseY = shoot?.OriginY is float oy ? st.Y + oy : st.Y + st.MuzzleLocalY;
                                c.Pot = bridge86.HasFlowerPotAt(c.Col, c.Row);
                                c.SlopeDelta = c.Lob ? BoardGeometry.GetPosYBasedOnRow(pr.X, pr.Row, TerrainKind.Roof) - BoardGeometry.GetPosYBasedOnRow(c.BaseX, pr.Row, TerrainKind.Roof) : 0f;
                                c.SpawnY = pr.Y - c.SlopeDelta;
                                c.SourceY = c.PotApplies ? c.BaseY - 5f : c.BaseY;
                                c.DrawHeightOffset = c.Node?.Sprite is null ? float.NaN : (float)(PrivFieldDeep(c.Node.Sprite, "_drawHeightOffsetY") ?? float.NaN);
                            }
                        }
                        if (r87CapturedAt < 0 && r87Cases.All(c => c.Captured)) r87CapturedAt = step;
                        if (r87CapturedAt >= 0 && step >= r87CapturedAt + 3) break;
                    }
                    foreach (var c in r87Cases)
                    {
                        var r87Detail = $"seed={c.Seed} captured={c.Captured} capStep={c.CapStep} id={c.CapId} projId={c.ProjectileId} row={c.CapRow} actor=({c.ActorX:R},{c.ActorY:R}) col={c.Col} pot={c.Pot} shootLayer={c.ShootLayer} originY={(c.OriginY?.ToString("R", CultureInfo.InvariantCulture) ?? "null")} muzzleY={c.MuzzleY:R} base=({c.BaseX:R},{c.BaseY:R}) slopeDelta={c.SlopeDelta:R} proj=({c.ProjX:R},{c.ProjY:R}) spawnY={c.SpawnY:R} sourceExpectedY={c.SourceY:R} delta={c.SpawnY - c.SourceY:R} drawHeightOffset={c.DrawHeightOffset:R}";
                        if (c.Seed == "STARFRUIT")
                        {
                            var r87StarOk = c.Captured && c.Pot && MathF.Abs(c.SpawnY - c.BaseY) < 0.02f && MathF.Abs(c.SpawnY - (c.ActorY + 25f)) < 0.02f && MathF.Abs(c.SpawnY - (c.BaseY - 5f)) > 0.1f;
                            Check("R87 negative-control STARFRUIT on roof pot (real StarFruitFire direct bypass): first STAR Y = mY+25, NO Plant::Fire -5 pot tail (not mistaken for a shooter origin)", r87StarOk, r87Detail);
                        }
                        else if (c.Seed == "CABBAGE_PULT")
                        {
                            var r87LobOk = c.Captured && c.Pot && MathF.Abs(c.SpawnY - c.SourceY) < 0.02f && MathF.Abs(c.SpawnY - (c.BaseY - 5f)) < 0.02f && MathF.Abs(c.SpawnY - (c.BaseY - 10f)) > 0.1f;
                            Check("R87 control CABBAGE_PULT lobbed Fire on roof pot: source mY-12 plus shared Plant::Fire -5 ONCE (spawnY=baseY-5, NOT double -10); slope handoff undone; no regression", r87LobOk, r87Detail);
                        }
                        else
                        {
                            var r87FireOk = c.Captured && c.Pot && MathF.Abs(c.SpawnY - c.SourceY) < 0.02f && MathF.Abs(c.SpawnY - (c.BaseY - 5f)) < 0.02f && MathF.Abs(c.SpawnY - c.BaseY) > 0.1f;
                            Check($"R87 REVIEW24-VIS-01 {c.Seed} real roof-pot first shot: source Plant.cpp 4658-4660 Plant::Fire pot tail applied exactly once: spawnY={F(c.SpawnY)} == actorY+muzzle/origin base-5 = {F(c.SourceY)} (old missing -5 would be base {F(c.BaseY)}); Shot X/Z/damage path unchanged", r87FireOk, r87Detail);
                        }
                    }
                }
                await Frames(1); await Shot("14_r87_fire_shooters_pot_origin");
                scene86.QueueFree(); await Frames(2);
            }

            // ---- R88 REVIEW25-VIS-01/02: SnowPea real roof-pot shot: muzzle SNOWPEA_PUFF + attached SNOWPEA_TRAIL ----
            {
                var r88ProfilePath = WriteProfile("W5M1R88", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r88ProfilePath);
                var scene87 = packed.Instantiate<LevelScene>();
                SetFld(scene87, "_levelId", "5-1"); SetFld(scene87, "_seed", Seed);
                AddChild(scene87); await Frames(3);
                var rt88 = Fld<LevelRuntime>(scene87, "_runtime"); var bridge88 = (ActorSceneBridge)rt88.Bridge; var combat88 = (IActorCombatBridge)rt88.Bridge;
                SetFld(rt88, "_waveCountdown", 1000000000);
                var g88 = 0; while (rt88.Phase == LevelPhase.Intro && g88++ < 50000) rt88.SeekTo(rt88.TimelineTick + 1);
                var r88Chosen = new[] { "SNOW_PEA", "CABBAGE_PULT", "CHOMPER", "SPIKEWEED", "POTATO_MINE", "PEASHOOTER" }.Where(id => rt88.ChooserPoolSeedIds.Contains(id)).Take(rt88.ChooserRequiredCount).ToArray();
                if (rt88.Phase == LevelPhase.Chooser) rt88.ConfirmChooser(r88Chosen);
                g88 = 0; while (rt88.Phase != LevelPhase.Battle && g88++ < 50000) rt88.SeekTo(rt88.TimelineTick + 1);
                SetFld(rt88, "_waveCountdown", 1000000000); SetFld(rt88, "_skySunCountdown", 1000000000); SetFld(rt88, "_battleSun", 1000000);
                var r88SnowSlot = -1; for (var csi = 0; csi < rt88.BattleCards.Count; csi++) if (rt88.BattleCards[csi].SeedId == "SNOW_PEA") r88SnowSlot = csi;
                if (r88SnowSlot >= 0) rt88.BattleCards[r88SnowSlot].CooldownTicks = 0;
                var r88Planted = r88SnowSlot >= 0 && rt88.TryPlant(r88SnowSlot, 0, 1);
                var r88Snap = combat88.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_06" && s.Row == 1 && MathF.Abs(s.X - 40f) < 0.6f);
                var r88Snow = r88Snap.Handle == 0 ? null : bridge88.TryGetActorState(r88Snap.Handle);
                var r88ActorMap = (System.Collections.IDictionary)PrivField(bridge88, "_actors")!;
                var r88Node = r88Snap.Handle == 0 ? null : r88ActorMap[(long)r88Snap.Handle] as Actor;
                var r88TargetH = rt88.Bridge.Spawn(new ActorSpawnRequest("Z_01", 560f, BoardGeometry.GetZombiePosYBasedOnRow(560f, 1, TerrainKind.Roof), 1, false, false, string.Empty, Array.Empty<string>()));
                Check("R88 setup real fresh 5-1 SNOW_PEA real chooser card planted on preplaced pot(0,1)+real Z_01 row1", r88Planted && r88Snow is not null && r88Node is not null && rt88.RoofFlowerPotsPlaced == 25 && bridge88.HasFlowerPotAt(0, 1), $"slot={r88SnowSlot} planted={r88Planted} phase={rt88.Phase} pots={rt88.RoofFlowerPotsPlaced} actor=({r88Snow?.X:R},{r88Snow?.Y:R}) col={r88Snow?.PlantCellColumn} shootFireParticle={r88Snow?.Definition.Shoot?.FireParticle} trail={r88Snow?.ProjectileDefinition?.TrailParticle}");
                var r88Captured = false; var r88ShotStep = -1; var r88ProjId = -1; var r88ProjXAtShot = float.NaN; var r88ProjYAtShot = float.NaN; var r88SpawnX = float.NaN; var r88SpawnY = float.NaN;
                var r88ActorX = float.NaN; var r88ActorY = float.NaN; var r88MuzzleX = float.NaN; var r88MuzzleY = float.NaN; var r88TrailBefore = rt88.ProjectileTrailsSpawned;
                ParticleEffectNode? r88PuffNode = null; ParticleEffectState? r88TrailState = null; var r88SnowNames = ""; var r88PuffDrawn = -1; var r88PuffMissing = -1;
                var r88PuffCenterX = float.NaN; var r88PuffCenterY = float.NaN; var r88PuffZ = int.MinValue; var r88PuffEmitters = -1; var r88PuffDur0 = -1; var r88PuffDur1 = -1;
                var r88TrailCenterX = float.NaN; var r88TrailCenterY = float.NaN; var r88TrailSpawned = -1; var r88TrailDur = -1; var r88TrailDefEmitters = -1;
                for (var r88Step = 0; r88Step < 400 && !r88Captured && r88Node is not null; r88Step++)
                {
                    rt88.Step(); r88Node.SyncVisualFrame();
                    var r88Proj = rt88.Projectiles.FirstOrDefault(pr => pr.ProjectileId == "SNOW_PEA" && pr.Row == 1);
                    if (r88Proj is null) continue;
                    r88Captured = true; r88ShotStep = r88Step; r88ProjId = r88Proj.Id; r88ProjXAtShot = r88Proj.X; r88ProjYAtShot = r88Proj.Y;
                    r88SpawnX = r88Proj.X - r88Proj.VelocityX; r88SpawnY = r88Proj.Y; // straight SNOW_PEA already advanced one 3.33 tick
                    r88ActorX = r88Snow!.X; r88ActorY = r88Snow.Y; r88MuzzleX = r88Snow.MuzzleLocalX; r88MuzzleY = r88Snow.MuzzleLocalY;
                    r88SnowNames = string.Join(",", scene87.FindChildren("*", "", true, false).OfType<Node>().Select(n => n.Name.ToString()).Where(n => n.Contains("snow", StringComparison.OrdinalIgnoreCase)).ToArray());
                    r88PuffNode = scene87.FindChildren("ParticleEffect_snowpea_puff*", "", true, false).OfType<ParticleEffectNode>().FirstOrDefault();
                    r88TrailState = rt88.ProjectileTrails.FirstOrDefault(s => s.Name == "snowpea_trail");
                    r88TrailSpawned = rt88.ProjectileTrailsSpawned - r88TrailBefore;
                    if (r88PuffNode?.State is { } r88PS) { r88PuffCenterX = r88PS.CenterX; r88PuffCenterY = r88PS.CenterY; r88PuffEmitters = r88PS.Definition.Emitters.Count; r88PuffDur0 = r88PS.EmitterDuration(0); r88PuffDur1 = r88PS.EmitterDuration(1); r88PuffZ = r88PuffNode.ZIndex; }
                    if (r88TrailState is { } r88TS) { r88TrailCenterX = r88TS.CenterX; r88TrailCenterY = r88TS.CenterY; r88TrailDur = r88TS.EmitterDuration(0); r88TrailDefEmitters = r88TS.Definition.Emitters.Count; }
                }
                await Frames(1); // let the real muzzle ParticleEffectNode draw/resolve its textures at the shot frame
                if (r88PuffNode is not null && GodotObject.IsInstanceValid(r88PuffNode)) { r88PuffDrawn = r88PuffNode.DrawnItemCount; r88PuffMissing = r88PuffNode.MissingTextureCount; }
                var r88PuffGoneTick = -1; var r88PuffMaxSpawned = 0; var r88PuffFinalFinished = false; var r88TrailGoneTick = -1; var r88TrailFollowCount = 0; var r88TrailMaxUpdates = 0; var r88TrailAgeAt20 = -1; var r88TrailFinished = false; var r88TrailUpdatesAtGone = -1;
                var r88HitTick = -1; var r88PreHitUpdates = -1; var r88UpdatesAtHit = -1; var r88CrossFadeAgeAtHit = -1; var r88RemovedAfterHit = -1;
                var r88PreHitAlphas = new List<float>(); var r88HitAlphas = new List<float>(); var r88HitAlphaMin = float.NaN;
                var r88SourceDef = r88TrailState?.Definition.Emitters[0]; var r88FadeDef = r88TrailState?.Definition.Emitters.FirstOrDefault(e => e.Name == "FadeOut");
                var r88HitSnap = new List<R93Obs>(); var r88SrcModels = new List<R93Model>();
                var r88SrcComparisons = 0; var r88SrcAlphaTicks = 0; var r88SrcScaleTicks = 0; var r88SrcPosTicks = 0; var r88SrcFirstDiff = -1; var r88SrcAgeAdvanced = false; var r88SrcCountMismatch = false;
                var r88SrcMaxAlphaDiff = 0f; var r88SrcMaxScaleDiff = 0f; var r88SrcMaxPosDiff = 0f;
                if (r88Captured)
                {
                    for (var r88Tick = 1; r88Tick <= 500 && (r88PuffGoneTick < 0 || r88TrailGoneTick < 0); r88Tick++)
                    {
                        var r88PreHitCount = rt88.ProjectileHitCount; var r88PreStepUpdates = r88TrailState?.Updates ?? -1;
                        var r88PreStepAlphas = r88TrailState is null ? new List<float>() : RenderAlphas(r88TrailState);
                        var r88PreStepSnap = r88TrailState is null ? new List<R93Obs>() : R93Snapshots(r88TrailState);
                        rt88.Step(); r88Node!.SyncVisualFrame();
                        if (r88TrailState is not null && r88HitTick < 0 && rt88.ProjectileHitCount > r88PreHitCount)
                        {
                            r88HitTick = r88Tick; r88PreHitUpdates = r88PreStepUpdates; r88UpdatesAtHit = r88TrailState.Updates;
                            r88CrossFadeAgeAtHit = MaxCrossFadeAge(r88TrailState);
                            r88PreHitAlphas = r88PreStepAlphas; r88HitAlphas = RenderAlphas(r88TrailState);
                            if (r88HitAlphas.Count > 0) r88HitAlphaMin = r88HitAlphas.Min();
                            r88HitSnap = r88PreStepSnap; r88SrcModels = r88HitSnap.Select(R93Init).ToList();
                        }
                        if (r88PuffNode is not null && GodotObject.IsInstanceValid(r88PuffNode))
                        {
                            r88PuffNode.SyncToHostTick(bridge88.TickValue);
                            if (r88PuffNode.State is { } r88PState)
                            {
                                r88PuffMaxSpawned = Math.Max(r88PuffMaxSpawned, r88PState.TotalSpawned);
                                if (r88PState.Finished && r88PuffGoneTick < 0) { r88PuffGoneTick = r88Tick; r88PuffFinalFinished = true; }
                            }
                        }
                        var r88TrailAlive = r88TrailState is not null && rt88.ProjectileTrails.Any(s => ReferenceEquals(s, r88TrailState));
                        if (r88TrailAlive)
                        {
                            var r88Owner = rt88.Projectiles.FirstOrDefault(pr => pr.Id == r88ProjId);
                            if (r88Owner is not null && MathF.Abs(r88TrailState!.CenterX - (r88Owner.X + 8f)) < 0.05f && MathF.Abs(r88TrailState.CenterY - (r88Owner.Y + 13f)) < 0.05f) r88TrailFollowCount++;
                            r88TrailMaxUpdates = Math.Max(r88TrailMaxUpdates, r88TrailState!.Updates);
                            if (r88TrailState.Updates == 20) r88TrailAgeAt20 = r88TrailState.EmitterAge(0);
                            var r88SinceHit = r88HitTick >= 0 ? r88Tick - r88HitTick : -1;
                            if (r88SinceHit >= 1 && r88SinceHit <= 48 && r88SourceDef is not null && r88FadeDef is not null && r88SrcModels.Count > 0)
                            {
                                for (var si = 0; si < r88HitSnap.Count; si++) { R93SourceStep(r88SourceDef, r88HitSnap[si], r88SrcModels[si]); if (MathF.Abs(r88SrcModels[si].TimeValue - r88HitSnap[si].TimeValue) > 0.0001f) r88SrcAgeAdvanced = true; }
                                var r88Items = R93Items(r88TrailState);
                                if (r88Items.Count != r88HitSnap.Count) r88SrcCountMismatch = true;
                                var r88TA = r88FadeDef.ParticleAlpha.Evaluate(r88SinceHit / 49f, 0f); var r88Frac = (r88SinceHit + 1) / 49f;
                                var r88TickA = 0f; var r88TickS = 0f; var r88TickP = 0f;
                                for (var si = 0; si < r88HitSnap.Count && si < r88Items.Count; si++)
                                {
                                    var r88SrcA = r88SourceDef.ParticleAlpha.Evaluate(r88SrcModels[si].TimeValue, r88HitSnap[si].AlphaInterp);
                                    var r88ExpA = r88SrcA + (r88TA - r88SrcA) * r88Frac;
                                    var r88ExpS = r88SourceDef.ParticleScale.Evaluate(r88SrcModels[si].TimeValue, r88HitSnap[si].ScaleInterp);
                                    var r88dA = MathF.Abs(r88Items[si].Alpha - r88ExpA); var r88dS = MathF.Abs(r88Items[si].ScaleX - r88ExpS);
                                    var r88dP = MathF.Max(MathF.Abs(r88Items[si].X - r88SrcModels[si].X), MathF.Abs(r88Items[si].Y - r88SrcModels[si].Y));
                                    r88SrcMaxAlphaDiff = MathF.Max(r88SrcMaxAlphaDiff, r88dA); r88SrcMaxScaleDiff = MathF.Max(r88SrcMaxScaleDiff, r88dS); r88SrcMaxPosDiff = MathF.Max(r88SrcMaxPosDiff, r88dP);
                                    r88TickA = MathF.Max(r88TickA, r88dA); r88TickS = MathF.Max(r88TickS, r88dS); r88TickP = MathF.Max(r88TickP, r88dP); r88SrcComparisons++;
                                }
                                if (r88TickA > 0.0005f) { r88SrcAlphaTicks++; if (r88SrcFirstDiff < 0) r88SrcFirstDiff = r88SinceHit; }
                                if (r88TickS > 0.002f) r88SrcScaleTicks++;
                                if (r88TickP > 0.05f) r88SrcPosTicks++;
                            }
                        }
                        else if (r88TrailState is not null && r88TrailGoneTick < 0)
                        {
                            r88TrailGoneTick = r88Tick; r88TrailFinished = r88TrailState.Finished; r88TrailUpdatesAtGone = r88TrailState.Updates;
                            if (r88HitTick >= 0) r88RemovedAfterHit = r88TrailGoneTick - r88HitTick;
                        }
                    }
                    await Frames(1); // flush QueueFree of the finished muzzle node
                }
                var r88PuffFreed = r88PuffNode is null || !GodotObject.IsInstanceValid(r88PuffNode) || r88PuffNode.IsQueuedForDeletion();
                var r88SpawnOk = r88Captured && MathF.Abs(r88SpawnX - 101.6f) < 0.05f && MathF.Abs(r88SpawnY - 265.7f) < 0.05f && MathF.Abs(r88SpawnX - (r88ActorX + r88MuzzleX)) < 0.02f && MathF.Abs(r88SpawnY - (r88ActorY + r88MuzzleY - 5f)) < 0.02f;
                var r88PuffOk = r88PuffNode is not null && r88SnowNames.Contains("snowpea_puff", StringComparison.OrdinalIgnoreCase) && MathF.Abs(r88PuffCenterX - (r88SpawnX + 8f)) < 0.05f && MathF.Abs(r88PuffCenterY - (r88SpawnY + 13f)) < 0.05f && r88PuffZ == RowBandZ.At(1, RowBandZ.MowerSlot + 1) && r88PuffEmitters == 2 && r88PuffDur0 == 20 && r88PuffDur1 == 20 && r88PuffDrawn > 0 && r88PuffMissing == 0;
                var r88PuffLifeOk = r88PuffGoneTick == 20 && r88PuffFinalFinished && r88PuffMaxSpawned > 0 && r88PuffFreed;
                var r88TrailInitOk = r88TrailState is not null && r88TrailSpawned == 1 && r88TrailDur == 20 && r88TrailDefEmitters == 2 && r88TrailMaxUpdates >= 20 && r88TrailAgeAt20 == 0;
                var r88TrailFollowOk = r88TrailFollowCount > 0 && r88TrailGoneTick > 20 && r88TrailFinished && rt88.ProjectileTrailCrossFades >= 1;
                var r88HitAlphaOk = r88PreHitAlphas.Count > 0 && r88HitAlphas.Count == r88PreHitAlphas.Count;
                if (r88HitAlphaOk) for (var ai = 0; ai < r88PreHitAlphas.Count; ai++) { var expectedA = r88PreHitAlphas[ai] + (1f - r88PreHitAlphas[ai]) * (1f / 49f); if (MathF.Abs(r88HitAlphas[ai] - expectedA) > 0.0002f) r88HitAlphaOk = false; }
                var r88HitOk = r88HitTick >= 0 && r88PreHitUpdates >= 0 && r88UpdatesAtHit == r88PreHitUpdates && r88CrossFadeAgeAtHit == 1 && r88RemovedAfterHit == 50 && r88HitAlphaOk;
                var r88SrcOk = r88HitTick >= 0 && r88SourceDef is not null && r88FadeDef is not null && r88SrcAgeAdvanced && !r88SrcCountMismatch && r88SrcComparisons == r88HitSnap.Count * 48 && r88SrcAlphaTicks == 0 && r88SrcScaleTicks == 0 && r88SrcPosTicks == 0;
                GD.Print($"R49 R88 SNOWPEA tag={_tag} wide={(_wide ? 1 : 0)} captured={r88Captured} step={r88ShotStep} actor=({r88ActorX:R},{r88ActorY:R}) muzzleLocal=({r88MuzzleX:R},{r88MuzzleY:R}) projShot=({r88ProjXAtShot:R},{r88ProjYAtShot:R}) spawn=({r88SpawnX:R},{r88SpawnY:R}) puffNode={r88PuffNode != null} puffCenter=({r88PuffCenterX:R},{r88PuffCenterY:R}) puffZ={r88PuffZ} puffEmitters={r88PuffEmitters} puffDurs={r88PuffDur0}/{r88PuffDur1} puffDrawn={r88PuffDrawn} puffMissing={r88PuffMissing} snowNames=[{r88SnowNames}] puffGoneTick={r88PuffGoneTick} puffMaxSpawned={r88PuffMaxSpawned} puffFreed={r88PuffFreed} trailSpawned={r88TrailSpawned} trailCenterShot=({r88TrailCenterX:R},{r88TrailCenterY:R}) trailDur={r88TrailDur} trailDefEmitters={r88TrailDefEmitters} trailFollowCount={r88TrailFollowCount} trailMaxUpdates={r88TrailMaxUpdates} trailAgeAt20={r88TrailAgeAt20} trailGoneTick={r88TrailGoneTick} trailUpdatesGone={r88TrailUpdatesAtGone} trailFinished={r88TrailFinished} trailCrossFades={rt88.ProjectileTrailCrossFades}");
                Check("R88 REVIEW25-VIS-01 real 5-1 SNOW_PEA on preplaced pot(0,1) first shot: spawn=(101.6,265.7) post-pot; real scene *snow* contains ParticleEffect_snowpea_puff node, State.Center=(shotX+8,shotY+13)=(109.6,278.7), Z=RowBandZ.At(row1,MowerSlot+1)=161 (source MAKERENDERORDER row mower+1, not top400000), 2 emitters/duration20, texture draw resolves no missing; node finishes/disappears after20 ticks",
                    r88SpawnOk && r88PuffOk && r88PuffLifeOk, $"spawn={r88SpawnX:R},{r88SpawnY:R} puffCenter={r88PuffCenterX:R},{r88PuffCenterY:R} puffZ={r88PuffZ} dur={r88PuffDur0}/{r88PuffDur1} drawn={r88PuffDrawn} missing={r88PuffMissing} goneTick={r88PuffGoneTick} maxSpawned={r88PuffMaxSpawned} freed={r88PuffFreed} snowNames=[{r88SnowNames}]");
                Check("R88 REVIEW25-VIS-02 real SNOW_PEA projectile spawns attached snowpea_trail (source Projectile.cpp118-123 mPos+(8,13), z400000 attach): runtime trail spawned1 at shot anchor; 20-tick SnowFlakes loop (flags41) follows projectile each tick, on hit detaches then FadeOut finishes/disappears; trail State.Name snowpea_trail and definition has2 emitters incl FadeOut",
                    r88TrailInitOk && r88TrailFollowOk, $"trailCenterAtShot=({r88TrailCenterX:R},{r88TrailCenterY:R}) spawnAnchor=({r88SpawnX+8f:R},{r88SpawnY+13f:R}) dur={r88TrailDur} defEmitters={r88TrailDefEmitters} followCount={r88TrailFollowCount} maxUpdates={r88TrailMaxUpdates} ageAt20={r88TrailAgeAt20} goneTick={r88TrailGoneTick} updatesGone={r88TrailUpdatesAtGone} finished={r88TrailFinished} crossFades={rt88.ProjectileTrailCrossFades}");
                GD.Print($"R49 R92 HIT tag={_tag} wide={(_wide ? 1 : 0)} hitTick={r88HitTick} preHitUpdates={r88PreHitUpdates} updatesAtHit={r88UpdatesAtHit} crossFadeAgeAtHit={r88CrossFadeAgeAtHit} hitAlphaOk={r88HitAlphaOk} preVis={r88PreHitAlphas.Count} hitVis={r88HitAlphas.Count} hitAlphaMin={r88HitAlphaMin:R} crossFades={rt88.ProjectileTrailCrossFades} goneTick={r88TrailGoneTick} removedAfterHit={r88RemovedAfterHit} updatesAtGone={r88TrailUpdatesAtGone}");
                Check("R92 REVIEW28-MECH-01 real SnowPea attached trail hit tick: source emitter not Step (UpdatesAtHit==preHitUpdates), but CrossFade target initialized at hit with age1/fraction1/49 (rendered alpha blend applied) and target own alpha timeValue0; hit+1..48 fraction(n+1)/49 & timeValue n/49, hit+49 age50 alpha0 invisible, hit+50 deleted/Finished/removed (source system mDead hit+51 separate); hit+51 no longer project Finished; attached Step→Translate unchanged",
                    r88HitOk, $"hitTick={r88HitTick} preHitUpdates={r88PreHitUpdates} updatesAtHit={r88UpdatesAtHit} crossFadeAgeAtHit={r88CrossFadeAgeAtHit} hitAlphaOk={r88HitAlphaOk} preVis={r88PreHitAlphas.Count} hitVis={r88HitAlphas.Count} hitAlphaMin={r88HitAlphaMin:R} goneTick={r88TrailGoneTick} removedAfterHit={r88RemovedAfterHit} crossFades={rt88.ProjectileTrailCrossFades} updatesAtGone={r88TrailUpdatesAtGone}");
                GD.Print($"R49 R93 SOURCE tag={_tag} wide={(_wide ? 1 : 0)} hitSnapCount={r88HitSnap.Count} comparisons={r88SrcComparisons} sourceAgeAdvanced={r88SrcAgeAdvanced} sourceMismatchTicks={r88SrcAlphaTicks} firstN={r88SrcFirstDiff} maxAlphaDiff={r88SrcMaxAlphaDiff:R} scaleMismatchTicks={r88SrcScaleTicks} maxScaleDiff={r88SrcMaxScaleDiff:R} posMismatchTicks={r88SrcPosTicks} maxPosDiff={r88SrcMaxPosDiff:R} countMismatch={r88SrcCountMismatch}");
                Check("R93 REVIEW29-MECH-01 real SnowPea FadeOut full chain: source particle continues normal UpdateParticle aging/fields during fade (holds only at duration-1), per-tick source alpha & scale & position match independent model for all48 ticks; R92 target age/fraction/timeValue timetable and hit+50 unchanged",
                    r88SrcOk, $"hitSnapCount={r88HitSnap.Count} comparisons={r88SrcComparisons} sourceAgeAdvanced={r88SrcAgeAdvanced} sourceMismatchTicks={r88SrcAlphaTicks} firstN={r88SrcFirstDiff} maxAlphaDiff={r88SrcMaxAlphaDiff:R} scaleMismatchTicks={r88SrcScaleTicks} maxScaleDiff={r88SrcMaxScaleDiff:R} posMismatchTicks={r88SrcPosTicks} maxPosDiff={r88SrcMaxPosDiff:R} countMismatch={r88SrcCountMismatch}");
                await Shot("15_r88_snowpea_puff_and_trail");
                scene87.QueueFree(); await Frames(2);
            }

            // ---- R89 REVIEW26: Torchwood SnowPea→Pea kills its trail at conversion; flags41 DONT_FOLLOW ages stay in place; Puff/Scaredy row z ----
            {
                var r89ProfilePath = WriteProfile("W5M1R89", 41, false);
                OS.SetEnvironment("PVZ_PROFILE_PATH", r89ProfilePath);
                var scene89 = packed.Instantiate<LevelScene>();
                SetFld(scene89, "_levelId", "5-1"); SetFld(scene89, "_seed", Seed);
                AddChild(scene89); await Frames(3);
                var rt89 = Fld<LevelRuntime>(scene89, "_runtime"); var bridge89 = (ActorSceneBridge)rt89.Bridge; var combat89 = (IActorCombatBridge)rt89.Bridge;
                SetFld(rt89, "_waveCountdown", 1000000000);
                var g89 = 0; while (rt89.Phase == LevelPhase.Intro && g89++ < 50000) rt89.SeekTo(rt89.TimelineTick + 1);
                var r89Chosen = new[] { "SNOW_PEA", "TORCHWOOD", "CABBAGE_PULT", "CHOMPER", "SPIKEWEED", "PEASHOOTER" }.Where(id => rt89.ChooserPoolSeedIds.Contains(id)).Take(rt89.ChooserRequiredCount).ToArray();
                if (rt89.Phase == LevelPhase.Chooser) rt89.ConfirmChooser(r89Chosen);
                g89 = 0; while (rt89.Phase != LevelPhase.Battle && g89++ < 50000) rt89.SeekTo(rt89.TimelineTick + 1);
                SetFld(rt89, "_waveCountdown", 1000000000); SetFld(rt89, "_skySunCountdown", 1000000000); SetFld(rt89, "_battleSun", 1000000);
                var r89SnowSlot = -1; var r89TorchSlot = -1; for (var csi = 0; csi < rt89.BattleCards.Count; csi++) { if (rt89.BattleCards[csi].SeedId == "SNOW_PEA") r89SnowSlot = csi; if (rt89.BattleCards[csi].SeedId == "TORCHWOOD") r89TorchSlot = csi; }
                if (r89SnowSlot >= 0) rt89.BattleCards[r89SnowSlot].CooldownTicks = 0; if (r89TorchSlot >= 0) rt89.BattleCards[r89TorchSlot].CooldownTicks = 0;
                var r89SnowPlanted = r89SnowSlot >= 0 && rt89.TryPlant(r89SnowSlot, 0, 1);
                var r89TorchPlanted = r89TorchSlot >= 0 && rt89.TryPlant(r89TorchSlot, 2, 1);
                var r89SnowSnap = combat89.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_06" && s.Row == 1 && MathF.Abs(s.X - 40f) < 0.6f);
                var r89TorchSnap = combat89.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_23" && s.Row == 1 && MathF.Abs(s.X - 200f) < 0.6f);
                var r89Snow = r89SnowSnap.Handle == 0 ? null : bridge89.TryGetActorState(r89SnowSnap.Handle);
                var r89Torch = r89TorchSnap.Handle == 0 ? null : bridge89.TryGetActorState(r89TorchSnap.Handle);
                var r89ActorMap = (System.Collections.IDictionary)PrivField(bridge89, "_actors")!;
                var r89SnowNode = r89SnowSnap.Handle == 0 ? null : r89ActorMap[(long)r89SnowSnap.Handle] as Actor;
                rt89.Bridge.Spawn(new ActorSpawnRequest("Z_01", 560f, BoardGeometry.GetZombiePosYBasedOnRow(560f, 1, TerrainKind.Roof), 1, false, false, string.Empty, Array.Empty<string>()));
                Check("R89 setup real fresh 5-1 SNOW_PEA(0,1) + TORCHWOOD(2,1) real chooser cards on preplaced pots + real Z_01 row1", r89SnowPlanted && r89TorchPlanted && r89Snow is not null && r89Torch is not null && r89SnowNode is not null && rt89.RoofFlowerPotsPlaced == 25, $"snow={r89SnowPlanted}@({r89Snow?.X:R},{r89Snow?.Y:R}) torch={r89TorchPlanted}@({r89Torch?.X:R},{r89Torch?.Y:R}) pots={rt89.RoofFlowerPotsPlaced}");
                var r89Captured = false; var r89ShotStep = -1; var r89ProjId = -1; var r89ShotX = float.NaN; var r89ShotY = float.NaN; ParticleEffectState? r89TrailState = null;
                for (var r89Step = 0; r89Step < 500 && !r89Captured && r89SnowNode is not null; r89Step++)
                {
                    rt89.Step(); r89SnowNode.SyncVisualFrame();
                    var r89Pr = rt89.Projectiles.FirstOrDefault(pr => pr.ProjectileId == "SNOW_PEA" && pr.Row == 1);
                    if (r89Pr is null) continue;
                    r89Captured = true; r89ShotStep = r89Step; r89ProjId = r89Pr.Id; r89ShotX = r89Pr.X; r89ShotY = r89Pr.Y;
                    r89TrailState = rt89.ProjectileTrails.FirstOrDefault(s => s.Name == "snowpea_trail");
                }
                var r89TrailUpdatesAtShot = r89TrailState?.Updates ?? -1; var r89TrailCenterAtShotX = r89TrailState?.CenterX ?? float.NaN;
                var r89Age20 = ""; var r89SawAge1 = false; var r89Pairs = 0; var r89MovedWithEmitter = 0; var r89NotFollowed = 0; var r89CenterAdvance = 0f; var r89ParticleAdvance = 0f;
                var r89Converted = false; var r89ConversionStep = -1; var r89SameIdPea = false; var r89TrailAliveAtConversion = true; var r89TrailFinishedAtConversion = false; var r89LiveAtConversion = -1; var r89UpdatesAtConversion = -1; var r89TotalAtConversion = -1;
                var r89PrevSnap = r89TrailState is null ? new List<(int Age, float X, float Y)>() : ParticleSnapshots(r89TrailState);
                var r89PrevCenterX = r89TrailState?.CenterX ?? float.NaN;
                for (var r89Step = r89ShotStep + 1; r89Captured && r89Step < 800 && !r89Converted; r89Step++)
                {
                    rt89.Step(); r89SnowNode!.SyncVisualFrame();
                    var r89Pr = rt89.Projectiles.FirstOrDefault(pr => pr.Id == r89ProjId);
                    if (r89Pr is not null && string.Equals(r89Pr.ProjectileId, "PEA", StringComparison.OrdinalIgnoreCase))
                    {
                        r89Converted = true; r89ConversionStep = r89Step; r89SameIdPea = r89Pr.Id == r89ProjId;
                        r89TrailAliveAtConversion = r89TrailState is not null && rt89.ProjectileTrails.Any(s => ReferenceEquals(s, r89TrailState));
                        r89TrailFinishedAtConversion = r89TrailState?.Finished ?? false;
                        r89LiveAtConversion = r89TrailState?.LiveParticleCount ?? -1; r89UpdatesAtConversion = r89TrailState?.Updates ?? -1; r89TotalAtConversion = r89TrailState?.TotalSpawned ?? -1;
                        break;
                    }
                    if (r89Pr is null || r89TrailState is null) continue;
                    if (!rt89.ProjectileTrails.Any(s => ReferenceEquals(s, r89TrailState))) continue;
                    var r89Snap = ParticleSnapshots(r89TrailState); var r89CenterX = r89TrailState.CenterX; var r89CenterDx = r89CenterX - r89PrevCenterX;
                    foreach (var r89Old in r89PrevSnap)
                    {
                        var r89Found = false; (int Age, float X, float Y) r89Match = default;
                        foreach (var r89New in r89Snap) if (r89New.Age == r89Old.Age + 1) { r89Match = r89New; r89Found = true; break; }
                        if (!r89Found) continue;
                        r89Pairs++; var r89ParticleDx = r89Match.X - r89Old.X; r89ParticleAdvance += r89ParticleDx; r89CenterAdvance += r89CenterDx;
                        if (MathF.Abs(r89CenterDx) > 0.5f) { if (MathF.Abs(r89ParticleDx - r89CenterDx) < 0.05f) r89MovedWithEmitter++; else r89NotFollowed++; }
                    }
                    if (r89TrailState.Updates == 20) r89Age20 = string.Join(",", r89Snap.Select(p => p.Age).OrderByDescending(a => a).ToArray());
                    if (r89Snap.Any(p => p.Age == 1)) r89SawAge1 = true;
                    r89PrevSnap = r89Snap; r89PrevCenterX = r89CenterX;
                }
                var r89FreezeUpdates = r89TrailState?.Updates ?? -1; var r89FreezeTotal = r89TrailState?.TotalSpawned ?? -1;
                for (var r89After = 0; r89Converted && r89After < 30; r89After++) { rt89.Step(); r89SnowNode!.SyncVisualFrame(); }
                var r89NoReappear = r89TrailState is not null && !rt89.ProjectileTrails.Any(s => ReferenceEquals(s, r89TrailState));
                var r89Frozen = r89TrailState is not null && r89TrailState.Updates == r89FreezeUpdates && r89TrailState.TotalSpawned == r89FreezeTotal && r89TrailState.LiveParticleCount == 0 && r89TrailState.Finished;
                var r89ConvertedPr = rt89.Projectiles.FirstOrDefault(pr => pr.Id == r89ProjId);
                var r89KillOk = r89Converted && r89SameIdPea && r89ConvertedPr is not null && r89ConvertedPr.ProjectileId == "PEA" && r89TrailState is not null && !r89TrailAliveAtConversion && r89TrailFinishedAtConversion && r89LiveAtConversion == 0 && r89UpdatesAtConversion == r89FreezeUpdates && r89NoReappear && r89Frozen;
                var r89FlagsOk = r89Captured && r89TrailState is not null && r89Age20 == "16,11,6,1" && r89SawAge1 && r89Pairs > 0 && r89MovedWithEmitter == 0 && r89NotFollowed > 0;
                GD.Print($"R49 R89 TORCH tag={_tag} wide={(_wide ? 1 : 0)} shotStep={r89ShotStep} prId={r89ProjId} shotProj=({r89ShotX:R},{r89ShotY:R}) trailAtShot alive={r89TrailState != null} updates={r89TrailUpdatesAtShot} centerX={r89TrailCenterAtShotX:R} converted={r89Converted} convStep={r89ConversionStep} sameIdPea={r89SameIdPea} convPrId={r89ConvertedPr?.ProjectileId} trailAliveAtConv={r89TrailAliveAtConversion} trailFinishedAtConv={r89TrailFinishedAtConversion} liveAtConv={r89LiveAtConversion} updatesAtConv={r89UpdatesAtConversion} totalAtConv={r89TotalAtConversion} frozen={r89Frozen} freezeUpdates={r89FreezeUpdates} noReappear={r89NoReappear} age20=[{r89Age20}] sawAge1={r89SawAge1} pairs={r89Pairs} movedWithEmitter={r89MovedWithEmitter} notFollowed={r89NotFollowed} centerAdvance={r89CenterAdvance:R} particleAdvance={r89ParticleAdvance:R}");
                Check("R89 REVIEW26-MECH-01 real TORCHWOOD×SNOW_PEA same numeric projectile id converts SNOW_PEA→PEA and immediately kills its attached snowpea_trail at conversion tick without FadeOut: trail not active/finished, liveParticles0, Updates/TotalSpawned frozen no reappear for next30ticks (source ConvertToPea AttachmentDie/ParticleSystemDie, not AttachmentCrossFade)",
                    r89KillOk, $"converted={r89Converted} convStep={r89ConversionStep} sameIdPea={r89SameIdPea} trailAliveAtConv={r89TrailAliveAtConversion} finishedAtConv={r89TrailFinishedAtConversion} liveAtConv={r89LiveAtConversion} updatesAtConv={r89UpdatesAtConversion} totalAtConv={r89TotalAtConversion} freezeUpdates={r89FreezeUpdates} frozen={r89Frozen} noReappear={r89NoReappear} nowId={r89ConvertedPr?.ProjectileId}");
                Check("R89 REVIEW26-VIS-01/02 real SnowPeaTrail flags41: particles spawn age1 and show expected [16,11,6,1] at the 20-tick loop boundary; DONT_FOLLOW bit5 leaves live particles in world behind advancing emitter (no existing particle moves by full center delta: movedWithEmitter==0, notFollowed>0); particle age/position/cumulative advance measured across ticks before Torchwood conversion",
                    r89FlagsOk, $"age20=[{r89Age20}] sawAge1={r89SawAge1} checkedPairs={r89Pairs} movedWithEmitter={r89MovedWithEmitter} notFollowed={r89NotFollowed} centerAdvance={r89CenterAdvance:R} particleAdvance={r89ParticleAdvance:R}");
                await Shot("16_r89_torchwood_snowpea_trail_killed");
                scene89.QueueFree(); await Frames(2);
            }
        }
        catch (Exception exception)
        {
            Check("R49 completed without exception", false, exception.ToString());
            try { Engine.TimeScale = 0.0; } catch { }
        }
        GD.Print($"R49 SUMMARY tag={_tag} pass={_passed} fail={_failed} out={_outDir}");
        _tree.Quit(_failed == 0 ? 0 : 1);
    }
}
