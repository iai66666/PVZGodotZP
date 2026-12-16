using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r21-sunflower headless + visual probe.
/// Numeric: godot --headless --path . res://src/Dev/SunflowerR21Probe.tscn
/// Stage shot: ... -- --r21-shot=work/r21-sunflower/after.png --r21-label=AFTER [--r21-flash=25]
/// </summary>
public partial class SunflowerR21Probe : Node2D
{
    private string _shot = string.Empty;
    private string _label = string.Empty;
    private int _flash = 25;
    private int _checks;
    private int _failures;

    private sealed partial class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) { Rng = new Mt19937(seed); }
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<SunRequest> Suns { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) => Suns.Add(new SunRequest(source.Handle, value, x, y));
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--r21-shot=", StringComparison.Ordinal)) _shot = arg[("--r21-shot=".Length)..];
            else if (arg.StartsWith("--r21-label=", StringComparison.Ordinal)) _label = arg[("--r21-label=".Length)..];
            else if (arg.StartsWith("--r21-flash=", StringComparison.Ordinal)) int.TryParse(arg[("--r21-flash=".Length)..], out _flash);
        }
        if (!string.IsNullOrWhiteSpace(_shot))
        {
            BuildStage();
            _ = CaptureStageAsync();
            return;
        }
        RunNumeric();
        GD.Print($"R21 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void RunNumeric()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary!;
        var sunflower = catalog.GetPlant(1);
        var shadow = sunflower.Shadow;
        Check("P_02 has generic Plant shadow source parameter (-3,51) plantshadow.png z=0 (r60 relative to original mY=rowY)",
            shadow is { Texture: "plantshadow.png", OffsetX: -3f, OffsetY: 51f, ScaleX: 1f, ScaleY: 1f, ZIndex: 0 });
        Check("P_02 shadow texture loads from the real bundle",
            shadow is not null && ActorShadow.LoadTexture(library.RootPath, shadow.Texture) is { } tex && tex.GetWidth() == 86 && tex.GetHeight() == 36);
        Check("P_01 keeps its generic Plant shadow", catalog.GetPlant(0).Shadow is { Texture: "plantshadow.png", OffsetX: -3f, OffsetY: 51f });

        var trace30 = RunProducer(30, out var summary30);
        var trace60 = RunProducer(60, out var summary60);
        GD.Print("R21 PRODUCER 30fps " + summary30);
        GD.Print("R21 PRODUCER 60fps " + summary60);
        Check("P_02 producer trace identical at 30 and 60 FPS (ticks/glow/sun resets)", trace30 == trace60);
        RunGenericFlashLayers(catalog, library);
    }

    private string RunProducer(int fps, out string summary)
    {
        const uint seed = 0x21u;
        var catalog = ActorCatalog.LoadEmbedded();
        var library = new LevelAssets().ReanimLibrary!;
        var host = new ProbeHost(seed);
        var actor = Actor.Spawn(ActorId.Parse("P_02"), catalog, library, 80f, 300f, 1,
            aiEnabled: true, isPreview: false, host: host, handle: 7000 + fps);
        var body = actor.Sprite!.Body!;
        var shadowNode = actor.Sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Check($"{fps}fps P_02 sprite owns a visible ActorShadow at source param (-3,51) with texture",
            shadowNode is { Visible: true, Texture: not null, Position: var pos, ZIndex: 0 } && pos == new Vector2(-3, 51));
        var initial = actor.State.StateTimer;
        Check($"{fps}fps P_02 initial launch counter is original 300..1250 (got {initial})", initial is >= 300 and <= 1250);
        var clock = new ActorFrameClock();
        var trace = new StringBuilder();
        var productionTicks = new List<int>();
        var firstGlowTick = -1;
        var glowMismatch = 0;
        var strengthMismatch = 0;
        var layerMismatch = 0;
        var headTrackIncluded = false;
        var resetOutOfRange = 0;
        var dt = 1d / fps;
        var frames = fps * 70;
        for (var frame = 0; frame < frames; frame++)
        {
            // ReanimPlayer auto-advances in real time; keeps the production glow layers
            // drawing at the render rate while the simulation stays on 100 Hz ticks.
            body.Advance((float)dt);
            var steps = clock.Advance(dt);
            for (var step = 0; step < steps; step++)
            {
                host.Tick++;
                var beforeFlash = actor.State.EatenFlashCountdown;
                var sunBefore = host.Suns.Count;
                actor.Tick(host);
                var produced = host.Suns.Count > sunBefore;
                var timer = actor.State.StateTimer;
                var glow = produced ? 100 : timer <= 100 ? Math.Max(0, 100 - timer) : 0;
                var expectedFlash = Math.Max(Math.Max(0, beforeFlash - 1), glow);
                if (actor.State.EatenFlashCountdown != expectedFlash)
                    glowMismatch++;
                if (expectedFlash > 0 && firstGlowTick < 0)
                {
                    firstGlowTick = host.Tick;
                    Check($"{fps}fps production glow starts at launch counter 99 with flash 1",
                        timer == 99 && actor.State.EatenFlashCountdown == 1);
                }
                var expectedStrength = Mathf.Clamp(expectedFlash * 3f, 0f, 255f) / 255f;
                if (Math.Abs(body.ExtraAdditiveStrength - expectedStrength) > 0.0005f)
                    strengthMismatch++;
                if (body.HasExtraAdditivePass != (expectedStrength > 0f))
                    layerMismatch++;
                if (produced)
                {
                    productionTicks.Add(host.Tick);
                    Check($"{fps}fps production tick flash=100 white",
                        actor.State.EatenFlashCountdown == 100 && Math.Abs(body.ExtraAdditiveStrength - 1f) < 0.0005f);
                    var req = host.Suns[^1];
                    Check($"{fps}fps produced sun request is actor origin + (30,30)",
                        req.Value == 25 && req.X == actor.State.X + 30f && req.Y == actor.State.Y + 30f);
                    if (timer < 2350 || timer > 2500)
                        resetOutOfRange++;
                    var order = body.AdditiveLayerTrackOrder;
                    var ascending = order.Count > 0;
                    for (var i = 1; i < order.Count; i++) ascending &= order[i - 1] < order[i];
                    var normal = body.GetNodeOrNull<CanvasItem>($"Track_{order[0]:00}_Norm");
                    var add = body.GetNodeOrNull<CanvasItem>($"Track_{order[^1]:00}_Add");
                    var addMat = add?.Material as CanvasItemMaterial;
                    Check($"{fps}fps P_02 inline additive layers are ordered normal/add pairs in original track order",
                        ascending && body.InlineAdditiveLayerCount == order.Count * 2 &&
                        body.GetNodeOrNull<ReanimPlayer>("ExtraAdditivePass") is null &&
                        normal is { Visible: true } && (normal.Material is null) &&
                        add is { Visible: true } && addMat is { BlendMode: CanvasItemMaterial.BlendModeEnum.Add });
                    Check($"{fps}fps P_02 face track anim_idle (27) is included in inline additive rendering",
                        order.Contains(27));
                    headTrackIncluded |= order.Contains(27);
                }
                trace.Append(host.Tick.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(timer.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(actor.State.EatenFlashCountdown.ToString(CultureInfo.InvariantCulture)).Append(':')
                     .Append(produced ? '1' : '0').Append(';');
            }
        }
        Check($"{fps}fps P_02 glow ramp matches linear(100-counter) max prior flash on every tick", glowMismatch == 0);
        Check($"{fps}fps P_02 additive strength matches clamp(flash*3,0,255)/255 on every tick", strengthMismatch == 0);
        Check($"{fps}fps P_02 inline layers active iff strength>0, hidden when flash decays to zero", layerMismatch == 0);
        Check($"{fps}fps P_02 produced first+repeat suns (count={productionTicks.Count})",
            productionTicks.Count >= 3 && productionTicks[0] == initial && resetOutOfRange == 0 && headTrackIncluded);
        Check($"{fps}fps P_02 glow starts exactly 100 ticks before first production",
            firstGlowTick >= 0 && productionTicks.Count > 0 && productionTicks[0] - firstGlowTick == 99);
        var intervals = new List<int>();
        for (var i = 1; i < productionTicks.Count; i++) intervals.Add(productionTicks[i] - productionTicks[i - 1]);
        Check($"{fps}fps P_02 repeat production intervals are 2350..2500", intervals.All(i => i is >= 2350 and <= 2500));
        Check($"{fps}fps P_02 final flash returned to zero and layers hidden",
            actor.State.EatenFlashCountdown == 0 && !body.HasExtraAdditivePass && body.InlineAdditiveLayerCount > 0);
        summary = $"initial={initial} glowTick={firstGlowTick} productions=[{string.Join(",", productionTicks)}] " +
                  $"intervals=[{string.Join(",", intervals)}] layerPairs={body.AdditiveLayerTrackOrder.Count} sunReqs={host.Suns.Count}";
        actor.Free();
        return trace.ToString();
    }

    private void RunGenericFlashLayers(ActorCatalog catalog, ReanimAssetLibrary library)
    {
        foreach (var (actorId, layered) in new[] { ("P_02", false), ("P_01", true) })
        {
            var host = new ProbeHost(99u);
            var actor = Actor.Spawn(ActorId.Parse(actorId), catalog, library, 200f, 300f, 1,
                aiEnabled: false, isPreview: false, host: host, handle: 8000 + (layered ? 1 : 0));
            actor.State.EatenFlashCountdown = 25;
            actor.SyncVisualFrame();
            var body = actor.Sprite!.Body!;
            var layers = new[] { body, actor.Sprite.Head }.Where(p => p is not null).Select(p => p!).ToArray();
            Check($"{actorId} chew flash active on {layers.Length} reanim layer(s), generic inline path",
                layers.Length == (layered ? 2 : 1) && layers.All(p => p.HasExtraAdditivePass && p.InlineAdditiveLayerCount > 0));
            Check($"{actorId} no whole-model ExtraAdditivePass child on any flash layer",
                layers.All(p => p.GetNodeOrNull<ReanimPlayer>("ExtraAdditivePass") is null));
            foreach (var p in layers)
            {
                Check($"{actorId} {p.Name}: layer track order ascending and normal/add interleaved",
                    p.AdditiveLayerTrackOrder.SequenceEqual(p.AdditiveLayerTrackOrder.OrderBy(i => i)) &&
                    p.InlineAdditiveLayerCount == p.AdditiveLayerTrackOrder.Count * 2 &&
                    p.GetChild(p.GetChildCount() - 2).Name.ToString().EndsWith("_Norm") &&
                    p.GetChild(p.GetChildCount() - 1).Name.ToString().EndsWith("_Add"));
            }
            for (var t = 0; t < 25; t++)
            {
                host.Tick++;
                actor.Tick(host);
            }
            Check($"{actorId} chew flash expires after 25 ticks and hides inline layers",
                actor.State.EatenFlashCountdown == 0 && layers.All(p => !p.HasExtraAdditivePass && p.ExtraAdditiveStrength == 0f));
            actor.Free();
        }
    }

    private void BuildStage()
    {
        var bg = new ColorRect { Name = "StageBackground", Color = new Color(0.22f, 0.36f, 0.17f), Position = Vector2.Zero, Size = new Vector2(800, 600), ZIndex = -10 };
        AddChild(bg);
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary!;
        var host = new ProbeHost(0x21u);
        var left = Actor.Spawn(ActorId.Parse("P_02"), catalog, library, 225f, 190f, 0, aiEnabled: false, isPreview: false, host: host, handle: 2101, parent: this);
        var right = Actor.Spawn(ActorId.Parse("P_02"), catalog, library, 435f, 190f, 0, aiEnabled: false, isPreview: false, host: host, handle: 2102, parent: this);
        foreach (var (actor, flash) in new[] { (left, 0), (right, _flash) })
        {
            actor.SetProcess(false);
            actor.State.EatenFlashCountdown = flash;
            actor.SyncVisualFrame();
            var body = actor.Sprite?.Body;
            if (body is not null)
            {
                body.AutoAdvance = false;
                body.SeekNormalized(0.30f);
            }
            actor.SyncVisualFrame();
            var bodyAfter = actor.Sprite?.Body;
            GD.Print($"R21 STAGE actor={(actor == left ? "left" : "right")} flash={flash} shadow={actor.Sprite?.GetNodeOrNull<Node2D>("Shadow") != null} bodyVisible={bodyAfter?.Visible} particles={bodyAfter?.GetVisibleTrackNames().Count} inlineLayers={bodyAfter?.InlineAdditiveLayerCount} active={bodyAfter?.HasExtraAdditivePass}");
        }
        AddChild(new Label { Text = _label, Position = new Vector2(24, 14), Modulate = Colors.White, ZIndex = 10 });
        AddChild(new Label { Text = "P_02 flash=0", Position = new Vector2(190, 455), Modulate = Colors.White, ZIndex = 10 });
        AddChild(new Label { Text = $"P_02 flash={_flash}", Position = new Vector2(395, 455), Modulate = Colors.White, ZIndex = 10 });
    }

    private async Task CaptureStageAsync()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { GD.PrintErr("R21 SHOT FAILED null image"); GetTree().Quit(4); return; }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = System.IO.Path.IsPathRooted(_shot) ? _shot : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), _shot));
        var dir = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        var error = image.SavePng(absolute);
        GD.Print($"R21 SHOT {absolute} error={error}");
        GetTree().Quit(error == Error.Ok ? 0 : 5);
    }

    private void Check(string label, bool condition)
    {
        _checks++;
        if (!condition) { _failures++; GD.PrintErr("R21 CHECK FAIL " + label); }
        else GD.Print("R21 CHECK PASS " + label);
    }
}
