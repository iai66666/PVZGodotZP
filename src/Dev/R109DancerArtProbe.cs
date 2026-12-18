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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r109-dancer-art real-window probe.
///   mode=almanac: real MainMenu -> Almanac -> ShowZombie(DANCING_ZOMBIE / BACKUP_DANCER),
///                 verifies live body scale 1.0, shadow geometry and screenshots.
///   mode=dancer : real LevelRuntime + ActorSceneBridge + ZombieActor (synthetic 5-row day
///                 level, no shipped level id): backup/dancer head-drop and arm-drop track
///                 states, the damaged upper-arm image override and screenshots.
/// </summary>
public partial class R109DancerArtProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r109-dancer-art/out/probe";
    private string _mode = "dancer";
    private int _checks, _failures;
    private LevelAssets _assets = null!;
    private GameData _data = null!;
    private ActorCatalog _catalog = null!;
    private Control? _content;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--mode=", StringComparison.Ordinal)) _mode = raw[7..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R109 ABORT: real window required");
            GetTree().Quit(2); return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print($"R109 begin mode={_mode} out={_out} {WidescreenLayout.DescribeState()} {HdTexturePack.Describe()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R109 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static bool NearV(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;
    private static string V(Vector2 v) => FormattableString.Invariant($"({v.X:F2},{v.Y:F2})");
    private static string Fmt(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }
    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 4000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R109 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_mode == "almanac") await RunAlmanacAsync();
            else if (_mode == "dancer") await RunDancerAsync();
            else Check("known mode", false, _mode);
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("R109 EXCEPTION " + exception);
        }
        GD.Print($"R109 SUMMARY mode={_mode} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ almanac
    private static readonly string[] AllPlantIds = AlmanacCatalog.Embedded.Plants.Select(p => p.Id).ToArray();
    private static readonly string[] AllZombieIds = AlmanacCatalog.Embedded.Zombies.Select(z => z.Id).ToArray();

    private string WriteProfile(string name)
    {
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R109", ["Language"] = "en", ["Level"] = 30,
            ["Unlocks"] = AllPlantIds.ToList(), ["AdventureFinished"] = true, ["Purchases"] = 0,
            ["Coins"] = 12, ["CoinsEarnedTotal"] = 12, ["DidntPurchasePacketUpgrade"] = 0,
            ["SeenPlants"] = AllPlantIds.ToList(), ["SeenZombies"] = AllZombieIds.ToList(),
            ["AlmanacPopupPending"] = false,
        };
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<SelectorMenuScreen> NewMenuAsync()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("all_unlocked"));
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 3000);
        Check("menu Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(6);
        Call(menu, "OpenAlmanac", false);
        await Frames(4);
        Check("almanac open", menu.ActiveAlmanac != null);
        return menu;
    }

    private async Task RunAlmanacAsync()
    {
        GD.Print($"R109 ALMANAC begin wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} hdActive={HdTexturePack.Active}.");
        var menu = await NewMenuAsync();
        var overlay = menu.ActiveAlmanac ?? throw new Exception("almanac missing");
        var clip = (Control)Raw(overlay, "_liveClip")!;
        var catalog = AlmanacCatalog.Embedded;
        var layout = catalog.Layout;
        var tag = $"{(MenuSettings.Widescreen16x9 ? "wide" : "43")}_{(MenuSettings.HdTextures ? "hd" : "nohd")}";
        Check("almanac uses the requested HD mode", HdTexturePack.Active == MenuSettings.HdTextures,
            $"active={HdTexturePack.Active} requested={MenuSettings.HdTextures}");
        var texShadow = Raw(overlay, "_texPlantShadow") as Texture2D;
        Check("almanac shadow texture is 86x36", texShadow != null && texShadow.GetWidth() == 86 && texShadow.GetHeight() == 36,
            $"shadow={texShadow?.GetWidth()}x{texShadow?.GetHeight()}");

        foreach (var idx in new[] { 8, 9 })
        {
            var z = catalog.Zombies.First(x => x.TypeIndex == idx);
            overlay.ShowZombie(idx);
            await Frames(3);
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            if (body == null) { Check($"almanac {idx} {z.Id} live body exists", false); continue; }
            var bodyAbs = clip.Position + body.Position;
            var shadowAbs = shadow == null ? Vector2.Zero : clip.Position + shadow.Position;
            var g = z.LiveShadowGeometry;
            var shadowCenter = shadowAbs + new Vector2(43, 18);
            var expectedBody = new Vector2(layout.ZombiePositionX + z.LiveDx + 15f + z.LiveImageOffsetX + 30f * (1f - z.LiveScale),
                layout.ZombiePositionY + z.LiveDy + z.LiveImageOffsetY + z.LiveBodyY - 8f + 120f * (1f - z.LiveScale));
            GD.Print($"R109 ALMANAC {idx} {z.Id} body={V(bodyAbs)} scale={Fmt(body.Scale.X)} shadow={V(shadowAbs)} shadowScale={Fmt(shadow?.Scale.X ?? -1f)} shadowCentre={V(shadowCenter)} liveDx={z.LiveDx} liveDy={z.LiveDy} liveScale={z.LiveScale} geom=({g?.OffsetX},{g?.OffsetY},{g?.ScaleX}) clip={V(clip.Position)} hd={HdTexturePack.Active}");
            Check($"almanac {z.Id}: live body uses 1.0 preview scale at mPos+(15,-8) = (574,167)",
                NearV(bodyAbs, new Vector2(574f, 167f)) && NearV(body.Scale, Vector2.One),
                $"body={V(bodyAbs)} scale={V(body.Scale)}");
            Check($"almanac {z.Id}: shadow follows 1.0 scale: top-left (578,267), centre (621,285) == mPos+(62,110)",
                shadow != null && g != null && NearV(shadowAbs, new Vector2(578f, 267f)) && NearV(shadow.Scale, Vector2.One) &&
                NearV(shadowCenter, new Vector2(layout.ZombiePositionX + 62f, layout.ZombiePositionY + 110f)),
                $"shadow={V(shadowAbs)} shadowScale={V(shadow?.Scale ?? Vector2.Zero)} centre={V(shadowCenter)}");
            Check($"almanac {z.Id}: shadow centre relative to 1.0 body origin is (47,118) (same as standard zombie)",
                NearV(shadowCenter - bodyAbs, new Vector2(47f, 118f)), $"delta={V(shadowCenter - bodyAbs)}");
            Check($"almanac {z.Id}: almanac data liveScale=1.0 and shadow geometry scale=(1,1) with offset (19,92)",
                MathF.Abs(z.LiveScale - 1f) < 0.0001f && g != null && g.OffsetX == 19f && g.OffsetY == 92f && g.ScaleX == 1f && g.ScaleY == 1f,
                $"liveScale={z.LiveScale} geom={g?.OffsetX},{g?.OffsetY},{g?.ScaleX},{g?.ScaleY}");
            await Shot($"almanac_{(idx == 8 ? "dancer" : "backup")}_{tag}");
        }
        // control: standard zombie keeps the r108 r-source values
        overlay.ShowZombie(0);
        await Frames(3);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            Check("Zombie control unchanged: body (574,167) scale 1, shadow (582,267) scale 1",
                body != null && NearV(clip.Position + body.Position, new Vector2(574f, 167f)) && NearV(body.Scale, Vector2.One) &&
                shadow != null && NearV(clip.Position + shadow.Position, new Vector2(582f, 267f)) && NearV(shadow.Scale, Vector2.One),
                $"body={V(clip.Position + (body?.Position ?? Vector2.Zero))} shadow={V(clip.Position + (shadow?.Position ?? Vector2.Zero))}");
            await Shot($"almanac_zombie_{tag}");
        }
        // Dancer and backup live earring visible while intact (must not be hidden before DropHead)
        overlay.ShowZombie(9); await Frames(3);
        var intactBody = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
        Check("almanac backup intact keeps anim_earing visible (head hide is not applied before DropHead)",
            intactBody != null && intactBody.IsTrackVisibleNow("anim_earing"), $"visible={intactBody?.IsTrackVisibleNow("anim_earing")}");
    }

    // ------------------------------------------------------------------ gameplay
    private sealed class Rig
    {
        public LevelRuntime Runtime = null!;
        public ActorSceneBridge Bridge = null!;
        public LevelAudioBridge Audio = null!;
        public Node2D Layer = null!;
    }

    private Control EnsureContent()
    {
        if (_content != null && GodotObject.IsInstanceValid(_content)) return _content;
        var root = new Control { Name = "R109Content" };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        WidescreenLayout.AttachContentRoot(root, allowOverflow: true);
        var bg = new ColorRect
        {
            Name = "R109Backdrop",
            Color = new Color(0.10f, 0.24f, 0.22f, 1f),
            Position = new Vector2(-300f, 0f),
            Size = new Vector2(1600f, 600f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ZIndex = -100,
        };
        root.AddChild(bg);
        _content = root;
        return root;
    }

    private Rig NewRig(uint seed, string name)
    {
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1, Id = "r109-dancer-synthetic-" + name, Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 5, PlayableRows = new List<int> { 0, 1, 2, 3, 4 } },
            StartingSun = 50,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
        };
        var plan = LevelInterpreter.Interpret(definition, _data);
        var content = EnsureContent();
        var layer = new Node2D { Name = "R109Layer_" + name };
        content.AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, audio, bridge, layer,
            seed: seed, playerName: "R109", deferStartupAudio: false,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 3000)
            runtime.Step();
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer };
    }

    private (ActorSceneHandle Handle, ZombieActor? Actor) SpawnZombie(Rig rig, string actorId, float x, int row, bool ai = true)
    {
        var y = ((IActorHost)rig.Bridge).GetRowY(row);
        var h = rig.Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, row, ai, false, string.Empty, Array.Empty<string>()));
        var node = rig.Layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.Handle == h.Id);
        return (h, node);
    }

    private static void DisposeRig(Rig rig)
    {
        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }

    private async Task RunDancerAsync()
    {
        _assets = new LevelAssets();
        _data = GameDataLoader.LoadEmbedded();
        _catalog = ActorCatalog.LoadEmbedded();
        await Frames(2);
        EnsureContent();
        await Frames(2);
        GD.Print($"R109 DANCER begin wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} hdActive={HdTexturePack.Active} {WidescreenLayout.DescribeState()}");
        Check("dancer probe requested HD mode active", HdTexturePack.Active == MenuSettings.HdTextures, $"active={HdTexturePack.Active} req={MenuSettings.HdTextures}");
        var tag = $"{(MenuSettings.Widescreen16x9 ? "wide" : "43")}_{(MenuSettings.HdTextures ? "hd" : "nohd")}";

        await DancerCaseAsync("Z_10", 0x109Au, "backup", tag);
        await DancerCaseAsync("Z_09", 0x109Bu, "dancer", tag);
        await ControlZombieCaseAsync(tag);
    }

    private static string TrackState(ReanimPlayer body, params string[] tracks) =>
        string.Join(",", tracks.Select(t => $"{t}={(body.HiddenTracks.Contains(t) ? "HIDDEN" : body.IsTrackVisibleNow(t) ? "vis" : "off")}"));

    private async Task DancerCaseAsync(string actorId, uint seed, string who, string tag)
    {
        var def = _catalog.Get(actorId);
        var ds = def.DamageStates!;
        GD.Print($"R109 DATA {who} {actorId} armHide=[{string.Join(",", ds.ArmHideTracks)}] armUpperTrack={ds.ArmUpperTrack} armUpperImage={ds.ArmUpperImage} armUpperFile={ds.ArmUpperImageFile} headHide=[{string.Join(",", ds.HeadHidePrefixes)}]");
        var headTracks = who == "backup"
            ? new[] { "anim_head1", "anim_head2", "anim_hair", "anim_earing" }
            : new[] { "anim_head1", "anim_head2", "anim_hair" };
        var bodyTracks = new[] { "Zombie_Jackson_body1", "Zombie_Jackson_colar", "Zombie_Jackson_innerarm_upper", "Zombie_Jackson_innerarm_lower" };

        // ---- (1) intact
        {
            var rig = NewRig(seed, who + "_intact");
            var (h, actor) = SpawnZombie(rig, actorId, 610f, 2);
            rig.Runtime.Step();
            await Frames(3);
            var body = actor?.Sprite?.Body;
            GD.Print($"R109 INTACT {who} actor={(actor != null)} body={(body != null)} anim={body?.CurrentAnimation?.Name} tracks: {TrackState(body!, headTracks.Concat(bodyTracks).ToArray())}");
            Check($"{who} intact: actor + body bound, head/hair/earring tracks visible", actor != null && body != null &&
                headTracks.All(t => body.IsTrackVisibleNow(t)),
                $"anim={body?.CurrentAnimation?.Name} state={actor?.State.State} tracks=[{TrackState(body!, headTracks.ToArray())}]");
            Check($"{who} intact: no damaged-arm override before DropArm",
                body != null && !body.TrackImageOverrides.ContainsKey(ds.ArmUpperTrack), $"upper={ds.ArmUpperTrack} overrides={body?.TrackImageOverrides.Count ?? -1}");
            await Shot($"{who}_intact_{tag}");
            DisposeRig(rig);
            await Frames(1);
        }

        // ---- (2) arm drop only (health stays > head threshold)
        {
            var rig = NewRig(seed + 1, who + "_arm");
            var (h, actor) = SpawnZombie(rig, actorId, 610f, 2);
            rig.Runtime.Step();
            await Frames(2);
            var st = actor!.State;
            var dmg = who == "backup" ? 100 : 200; // backup 270->170 <180; dancer 500->300 <333
            rig.Bridge.ApplyDamageToActor(h.Id, dmg, DamageKind.Normal);
            rig.Runtime.Step();
            await Frames(4);
            var body = actor.Sprite?.Body;
            GD.Print($"R109 ARM {who} health={st.Health}/{st.MaxHealth} arm={st.ArmDropped} head={st.HeadDropped} alive={st.IsAlive} anim={body?.CurrentAnimation?.Name} tracks: {TrackState(body!, "Zombie_outerarm_lower", "Zombie_outerarm_hand", "Zombie_Jackson_outerarm_upper", "Zombie_Jackson_innerarm_upper")}");
            Check($"{who} arm damage: ArmDropped only, health {st.Health}, HeadDropped false", st.ArmDropped && !st.HeadDropped && st.IsAlive && st.Health == (who == "backup" ? 170 : 300), $"health={st.Health}");
            Check($"{who} arm: forearm lower+hand hidden, upper arm still visible", body != null &&
                !body.IsTrackVisibleNow("Zombie_outerarm_lower") && !body.IsTrackVisibleNow("Zombie_outerarm_hand") &&
                body.IsTrackVisibleNow("Zombie_Jackson_outerarm_upper") && body.IsTrackVisibleNow("Zombie_Jackson_innerarm_upper"),
                TrackState(body!, "Zombie_outerarm_lower", "Zombie_outerarm_hand", "Zombie_Jackson_outerarm_upper", "Zombie_Jackson_innerarm_upper"));
            Check($"{who} arm: limb particle exists (Zombie_outerarm_lower)", actor.LimbParticles.Any(p => p.Name.ToString().Contains("Zombie_outerarm_lower")),
                $"limbs={actor.LimbParticles.Count} [{string.Join(",", actor.LimbParticles.Select(p => p.Name.ToString()))}]");
            var hasOverride = !string.IsNullOrWhiteSpace(ds.ArmUpperTrack) && body != null && body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var sym) && !string.IsNullOrEmpty(sym);
            string file = string.Empty;
            if (hasOverride && body!.Definition?.GetTexture(body.TrackImageOverrides[ds.ArmUpperTrack]) is { } info) file = info.SourcePath;
            GD.Print($"R109 ARMIMG {who} override={(hasOverride ? body!.TrackImageOverrides[ds.ArmUpperTrack] : "<none>")} file={file}");
            var normFile = file.Replace('\\', '/');
            var expectedFile = ds.ArmUpperImageFile.Replace('\\', '/');
            var expectedLeaf = expectedFile.Substring(expectedFile.LastIndexOf('/') + 1);
            var fileIsExpected = normFile.EndsWith(expectedFile, StringComparison.OrdinalIgnoreCase) ||
                (HdTexturePack.Active && normFile.Contains("/hd_texture_pack/", StringComparison.OrdinalIgnoreCase) &&
                 normFile.Contains(expectedLeaf, StringComparison.OrdinalIgnoreCase));
            Check($"{who} arm: damaged upper-arm image override is the bone/stump image",
                hasOverride && body!.TrackImageOverrides[ds.ArmUpperTrack] == ds.ArmUpperImage && !string.IsNullOrWhiteSpace(ds.ArmUpperImageFile) &&
                fileIsExpected,
                $"override={(hasOverride ? body!.TrackImageOverrides[ds.ArmUpperTrack] : "<none>")} expected={ds.ArmUpperImage} file={file} expectedFile={ds.ArmUpperImageFile} hd={HdTexturePack.Active}");
            await Shot($"{who}_arm_{tag}");
            // Let the detached forearm/hand particle separate from the body so the stump is visible.
            for (var i = 0; i < 40 && st.IsAlive; i++) rig.Runtime.Step();
            await Frames(2);
            Check($"{who} arm: bone override persists 40 ticks later (detached limb separated)",
                st.IsAlive && st.ArmDropped && !st.HeadDropped && body != null &&
                body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var sym2) && sym2 == ds.ArmUpperImage &&
                !body.IsTrackVisibleNow("Zombie_outerarm_lower") && body.IsTrackVisibleNow("Zombie_Jackson_outerarm_upper"),
                $"health={st.Health} override={(body != null && body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var s3) ? s3 : "<none>")} {TrackState(body!, "Zombie_outerarm_lower", "Zombie_outerarm_hand", "Zombie_Jackson_outerarm_upper")}");
            await Shot($"{who}_arm_plus40_{tag}");
            // Dance rhythm: frames 12..22 of the 23-frame cycle play anim_armraise (arms up), which
            // exposes the outer upper arm. Step until that clip is current for a clear stump shot.
            var raiseReached = false;
            for (var i = 0; i < 900 && st.IsAlive; i++)
            {
                rig.Runtime.Step();
                if (string.Equals(body?.CurrentAnimation?.Name, "anim_armraise", StringComparison.Ordinal)) { raiseReached = true; break; }
            }
            if (raiseReached) { await Frames(2); await Shot($"{who}_arm_raise_{tag}"); }
            Check($"{who} arm: reached anim_armraise pose with bone override still active", raiseReached && body != null &&
                body.CurrentAnimation?.Name == "anim_armraise" && body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var sym3) && sym3 == ds.ArmUpperImage,
                $"anim={body?.CurrentAnimation?.Name} overrides={body?.TrackImageOverrides.Count}");
            DisposeRig(rig);
            await Frames(1);
        }

        // ---- (3) head drop (arm necessarily dropped first on the real damage path)
        {
            var rig = NewRig(seed + 2, who + "_head");
            var (h, actor) = SpawnZombie(rig, actorId, 610f, 2);
            rig.Runtime.Step();
            await Frames(2);
            var st = actor!.State;
            var dmg = who == "backup" ? 185 : 340; // backup 270->85 <90; dancer 500->160 <166
            rig.Bridge.ApplyDamageToActor(h.Id, dmg, DamageKind.Normal);
            rig.Runtime.Step();
            await Frames(4);
            var body = actor.Sprite?.Body;
            GD.Print($"R109 HEAD {who} health={st.Health}/{st.MaxHealth} arm={st.ArmDropped} head={st.HeadDropped} alive={st.IsAlive} phase={st.Phase} anim={body?.CurrentAnimation?.Name} tracks: {TrackState(body!, headTracks.Concat(bodyTracks).ToArray())}");
            Check($"{who} head damage: HeadDropped + ArmDropped, zombie still alive at health {st.Health}", st.HeadDropped && st.ArmDropped && st.IsAlive && st.Health == (who == "backup" ? 85 : 160), $"health={st.Health} alive={st.IsAlive}");
            Check($"{who} head: every head accessory track hidden: [{string.Join(",", headTracks)}]",
                body != null && headTracks.All(t => !body.IsTrackVisibleNow(t)),
                TrackState(body!, headTracks));
            Check($"{who} head: headless body anim tracks untouched (body1/colar/innerarm upper+lower visible)",
                body != null && bodyTracks.All(t => body.IsTrackVisibleNow(t)), TrackState(body!, bodyTracks));
            Check($"{who} both: arm bone override persists after head drop", body != null &&
                body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var s) && s == ds.ArmUpperImage,
                $"override={(body != null && body.TrackImageOverrides.TryGetValue(ds.ArmUpperTrack, out var s2) ? s2 : "<none>")}");
            await Shot($"{who}_head_{tag}");
            // continue the real 100 Hz simulation briefly: locks must survive animation/variant sync
            for (var i = 0; i < 12 && st.IsAlive; i++) rig.Runtime.Step();
            await Frames(2);
            GD.Print($"R109 HEAD+12 {who} health={st.Health} arm={st.ArmDropped} head={st.HeadDropped} alive={st.IsAlive} phase={st.Phase} anim={body?.CurrentAnimation?.Name} tracks: {TrackState(body!, headTracks.Concat(bodyTracks).ToArray())}");
            Check($"{who} head: hides persist 12 ticks later (no variant/replay re-shows earring/hair); body anim intact",
                st.HeadDropped && body != null && headTracks.All(t => !body.IsTrackVisibleNow(t)) && bodyTracks.All(t => body.IsTrackVisibleNow(t)),
                $"alive={st.IsAlive} tracks=[{TrackState(body!, headTracks.Concat(bodyTracks).ToArray())}]");
            await Shot($"{who}_head_plus12_{tag}");
            DisposeRig(rig);
            await Frames(1);
        }
    }

    private async Task ControlZombieCaseAsync(string tag)
    {
        var def = _catalog.Get("Z_01");
        var ds = def.DamageStates!;
        var rig = NewRig(0x109Cu, "zombie_control");
        var (h, actor) = SpawnZombie(rig, "Z_01", 610f, 2);
        rig.Runtime.Step();
        await Frames(2);
        var st = actor!.State;
        rig.Bridge.ApplyDamageToActor(h.Id, 100, DamageKind.Normal); // 270->170 <180
        rig.Runtime.Step();
        await Frames(3);
        var body = actor.Sprite?.Body;
        Check("Z_01 control arm: normal outerarm_upper2 override, lower+hand hidden",
            st.ArmDropped && !st.HeadDropped && body != null && !body.IsTrackVisibleNow("Zombie_outerarm_lower") &&
            !body.IsTrackVisibleNow("Zombie_outerarm_hand") && body.IsTrackVisibleNow("Zombie_outerarm_upper") &&
            body.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var sym) && sym == "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2",
            $"arm={st.ArmDropped} override={(body != null && body.TrackImageOverrides.TryGetValue("Zombie_outerarm_upper", out var s) ? s : "<none>")}");
        rig.Bridge.ApplyDamageToActor(h.Id, 85, DamageKind.Normal); // ->85 <90 head
        rig.Runtime.Step();
        await Frames(3);
        Check("Z_01 control head: anim_head/anim_hair hidden, body anim tracks visible",
            st.HeadDropped && body != null && !body.IsTrackVisibleNow("anim_head1") && !body.IsTrackVisibleNow("anim_hair") &&
            body.IsTrackVisibleNow("Zombie_body") && body.IsTrackVisibleNow("Zombie_outerarm_upper"),
            $"head={st.HeadDropped} tracks=[{TrackState(body!, "anim_head1", "anim_hair", "Zombie_body", "Zombie_outerarm_upper")}]");
        await Shot($"zombie_control_{tag}");
        DisposeRig(rig);
        await Frames(1);
    }
}
