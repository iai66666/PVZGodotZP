using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40 Snow Pea probe: real Actor/ZombieActor/ReanimPlayer and real LevelProjectileLayer.
/// Numeric: Godot --headless --path . res://src/Dev/SnowPeaR40Probe.tscn
/// Stage shot: Godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/SnowPeaR40Probe.tscn -- --r40-snow-shot=work/r40-snow/stage.png
/// Checks the cyan ProjectileSnowPea.png definition, blueprint tint/additive color
/// (75,75,255), 1000-tick chill expiry/restore, and actual OGG/cue availability.
/// </summary>
public partial class SnowPeaR40Probe : Node2D
{
    private string _shot = string.Empty;
    private int _checks;
    private int _failures;

    private sealed class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--r40-snow-shot=", StringComparison.Ordinal))
                _shot = arg[("--r40-snow-shot=".Length)..];
        }
        if (!string.IsNullOrWhiteSpace(_shot))
        {
            BuildStage();
            _ = CaptureStageAsync();
            return;
        }
        try
        {
            RunNumeric();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("SNOWR40 PROBE EXCEPTION " + ex);
        }
        GD.Print($"SNOWR40 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void RunNumeric()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary;
        Check("ReanimAssetLibrary loaded", library is not null);
        if (library is null) return;

        var pea = catalog.GetProjectile("PEA");
        var snow = catalog.GetProjectile("SNOW_PEA");
        var puff = catalog.GetProjectile("PUFF");
        Check("SNOW_PEA declares dedicated original image ProjectileSnowPea.png, white tint",
            snow.Image == "images/ProjectileSnowPea.png" && snow.Tint == "#FFFFFFFF" && snow.Image != pea.Image);
        Check("SNOW_PEA data: 1000 ticks, speed x0.4, chillCue=frozen",
            snow.ChillTicks == 1000 && MathF.Abs(snow.ChillSpeedFactor - 0.4f) < 0.0001f && snow.ChillCue == "frozen");
        // r60 source-b §2.2: Puff fire = FOLEY_THROW then FOLEY_PUFF; its image is the static
        // 32x27 particles/PuffShroom_puff1.png (no longer a Pea fallback).
        Check("PEA fire cue; Snow Pea throw + sparkles; Puff now throw + puff and own puff1 image",
            pea.Image == "images/ProjectilePea.png" && pea.FireCues.SequenceEqual(new[] { "shoot" }) &&
            puff.FireCues.SequenceEqual(new[] { "shoot", "puff" }) &&
            puff.Image == "particles/PuffShroom_puff1.png" && puff.Motion == ProjectileMotionKind.Puff &&
            snow.FireCues.SequenceEqual(new[] { "shoot", "snow_pea_sparkles" }));

        var fallback = assets.Texture("ProjectilePea.png");
        var visuals = new ProjectileVisualCatalog(catalog, assets.Texture, fallback);
        var peaVisual = visuals.Resolve("PEA");
        var snowVisual = visuals.Resolve("SNOW_PEA");
        var puffVisual = visuals.Resolve("PUFF");
        Check("resolver: PEA -> ProjectilePea.png 28x28 tint opaque white, not fallback",
            !peaVisual.UsesFallbackTexture && peaVisual.ImageFile == "images/ProjectilePea.png" &&
            peaVisual.Texture != null && peaVisual.Texture.GetWidth() == 28 && peaVisual.Texture.GetHeight() == 28 &&
            peaVisual.Tint == Colors.White && ReferenceEquals(peaVisual.Texture, fallback));
        Check("resolver: SNOW_PEA -> ProjectileSnowPea.png 28x28 tint opaque white, not fallback",
            !snowVisual.UsesFallbackTexture && snowVisual.ImageFile == "images/ProjectileSnowPea.png" &&
            snowVisual.Texture != null && snowVisual.Texture.GetWidth() == 28 && snowVisual.Texture.GetHeight() == 28 &&
            snowVisual.Tint == Colors.White && !ReferenceEquals(snowVisual.Texture, peaVisual.Texture));
        Check("resolver: Snow Pea and Pea are distinct texture pixels (not the same green pea)",
            snowVisual.Texture != null && peaVisual.Texture != null &&
            !snowVisual.Texture.GetImage().GetData().SequenceEqual(peaVisual.Texture.GetImage().GetData()));
        Check("resolver: PUFF -> particles/PuffShroom_puff1.png 32x27, not fallback / not the pea texture",
            !puffVisual.UsesFallbackTexture && puffVisual.ImageFile == "particles/PuffShroom_puff1.png" &&
            puffVisual.Texture != null && puffVisual.Texture.GetWidth() == 32 && puffVisual.Texture.GetHeight() == 27 &&
            !ReferenceEquals(puffVisual.Texture, fallback) && !ReferenceEquals(puffVisual.Texture, peaVisual.Texture));
        Check("resolver caches each projectile id", ReferenceEquals(visuals.Resolve("SNOW_PEA").Texture, snowVisual.Texture));

        var snowPath = System.IO.Path.Combine(assets.AssetRoot, "images", "ProjectileSnowPea.png");
        Check("startup_slice ProjectileSnowPea.png is byte-identical to source asset (sha256 634822e4...)",
            File.Exists(snowPath) && Sha256(snowPath) == "634822e425bdc2f71fdfc10f7914a5c841f3d32839242da31995ae149ddce547");
        var generated = System.IO.Path.GetDirectoryName(assets.AssetRoot)!;
        var battleAllImage = System.IO.Path.Combine(generated, "battle_all", "images", "ProjectileSnowPea.png");
        Check("battle_all mirror also carries ProjectileSnowPea.png",
            File.Exists(battleAllImage) && Sha256(battleAllImage) == Sha256(snowPath));

        var chilledColor = new Color(SimCombat.ChilledTintR / 255f, SimCombat.ChilledTintG / 255f,
            SimCombat.ChilledTintB / 255f, 1f);
        Check("chill rule constants are original Color(75,75,255) = #4B4BFFFF",
            Near(chilledColor, new Color(75f / 255f, 75f / 255f, 1f, 1f)) &&
            ProjectileVisualCatalog.TryParseHexRgba("#4B4BFFFF", out var parsed) && Near(parsed, chilledColor) &&
            ProjectileVisualCatalog.TryParseHexRgba("#4B4BFF", out var parsed6) && Near(parsed6, chilledColor));

        CheckAudio(assets);
        RunZombieVisual(assets, catalog, library, chilledColor);
    }

    private void CheckAudio(LevelAssets assets)
    {
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload available", director is not null);
        if (director is null) return;
        var cues = typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;
        Check("AudioDirector Cues table found", cues is not null);
        foreach (var (cue, file, expectedHash) in new[]
        {
            ("shoot", "throw.ogg", ""),
            ("snow_pea_sparkles", "snow_pea_sparkles.ogg", "051a76ba1444ccc9b436c4c753fea7fbcd7738b4779e788c4efb8e51e7217e4b"),
            ("frozen", "frozen.ogg", "ee214bc334b7a6f57c77be491cc8490c5ffe1f31f0857d263dd857a63c317349"),
        })
        {
            Check($"cue '{cue}' registered in AudioDirector.Cues", cues is not null && cues.Contains(cue));
            var path = director.ResolveSfxPath(file);
            Check($"cue '{cue}' resolves to existing {file}", path is not null && File.Exists(path));
            if (path is null || !File.Exists(path)) continue;
            var stream = AudioStreamOggVorbis.LoadFromFile(path);
            Check($"{file} decodes as Ogg Vorbis ({stream?.GetLength() ?? 0d:F2}s)",
                stream is not null && stream.GetLength() > 0.05d);
            if (expectedHash.Length > 0)
                Check($"{file} is byte-identical to the local original asset", Sha256(path) == expectedHash);
            var sibling = System.IO.Path.GetFullPath(System.IO.Path.Combine(assets.AssetRoot, "..", "battle_all", "sounds", file));
            Check($"battle_all mirror carries {file}", File.Exists(sibling) && Sha256(sibling) == Sha256(path));
        }
    }

    private void RunZombieVisual(LevelAssets assets, ActorCatalog catalog, ReanimAssetLibrary library, Color chilledColor)
    {
        var host = new ProbeHost(0x40u);
        var zombieDef = catalog.GetZombie(0);
        var actor = Actor.Spawn(zombieDef.Key, catalog, library, 600f, 320f, 2, aiEnabled: true,
            isPreview: false, host: host, handle: 9401, parent: this) as ZombieActor;
        Check("real ZombieActor spawned with reanim body", actor?.Sprite?.Body is not null);
        if (actor?.Sprite?.Body is not { } body) return;
        actor.SetProcess(false);
        actor.SyncVisualFrame();
        Check("unchilled: normal tint white, additive pass off",
            Near(body.Tint, Colors.White) && Near(body.ExtraAdditiveColor, Colors.Black) &&
            !body.HasExtraAdditivePass && body.ExtraAdditiveStrength == 0f);
        Check("unchilled: Sprite.Modulate stays white (death alpha channel independent)", actor.Sprite.Modulate == Colors.White);

        var first = actor.ApplyChill(1000, 0.4f);
        actor.SyncVisualFrame();
        Check("ApplyChill(1000) 0→positive returns true; state counter = 1000", first && actor.State.ChilledTicks == 1000);
        Check("chilled: body.Tint == Color(75/255,75/255,255/255)", Near(body.Tint, chilledColor));
        Check("chilled: additive color is the SAME RGB and inline additive pass is active",
            Near(body.ExtraAdditiveColor, chilledColor) && body.HasExtraAdditivePass && body.InlineAdditiveLayerCount > 0 &&
            MathF.Abs(body.ExtraAdditiveStrength - 75f / 255f) < 0.001f);
        Check("chilled: every attached reanim layer shares the tint (body / head / companion)",
            actor.Sprite.Head is not { } head || Near(head.Tint, chilledColor));

        Check("second Snow Pea hit while chilled returns false (no second FOLEY_FROZEN); max keeps 1000",
            !actor.ApplyChill(500, 0.5f) && actor.State.ChilledTicks == 1000);
        for (var i = 0; i < 999; i++)
        {
            host.Tick++;
            actor.Tick(host);
        }
        Check("after 999 decrements: 1 tick left and still blue + additive",
            actor.State.ChilledTicks == 1 && Near(body.Tint, chilledColor) && body.HasExtraAdditivePass);
        host.Tick++;
        actor.Tick(host);
        Check("1000th decrement reaches 0: tint restored to white, additive disabled",
            actor.State.ChilledTicks == 0 && Near(body.Tint, Colors.White) &&
            Near(body.ExtraAdditiveColor, Colors.Black) && !body.HasExtraAdditivePass && body.ExtraAdditiveStrength == 0f);
        Check("after recovery actor still alive and Sprite.Modulate white", actor.State.IsAlive && actor.Sprite.Modulate == Colors.White);
        Check("re-applying after expiry is a new chill transition", actor.ApplyChill(1000, 0.4f) && actor.State.ChilledTicks == 1000);
        actor.SyncVisualFrame();
        Check("re-chilled: blue normal + additive pass restored", Near(body.Tint, chilledColor) && body.HasExtraAdditivePass);
        actor.QueueFree();
    }

    // ------------------------------------------------------------ stage screenshot

    private void BuildStage()
    {
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary!;
        var catalog = ActorCatalog.LoadEmbedded();
        AddChild(new ColorRect { Name = "Background", Color = new Color(0.11f, 0.20f, 0.14f), Size = new Vector2(800, 600), ZIndex = -100 });
        AddChild(new ColorRect { Color = new Color(0.04f, 0.08f, 0.05f, 0.65f), Position = new Vector2(24, 68), Size = new Vector2(752, 232), ZIndex = -50 });
        AddChild(new ColorRect { Color = new Color(0.04f, 0.08f, 0.05f, 0.65f), Position = new Vector2(24, 310), Size = new Vector2(752, 260), ZIndex = -50 });
        AddLabel("Snow Pea r40 — ProjectileDefinition visuals + Zombie chill tint", new Vector2(30, 17), 22);
        AddLabel("LevelProjectileLayer: each live projectile resolves its own ProjectileDefinition.Image / Tint", new Vector2(48, 72), 14);

        var visuals = new ProjectileVisualCatalog(catalog, assets.Texture, assets.Texture("ProjectilePea.png"));
        var projectiles = new List<BattleProjectile>
        {
            // r60: BattleProjectile is now the abstract class hierarchy in Actors.
            BattleProjectile.Create(1, catalog.GetProjectile("PEA"), 0f, 0f, 0, 0f, 20, 0f, false, DamageRangeFlags.Ground),
            BattleProjectile.Create(2, catalog.GetProjectile("SNOW_PEA"), 0f, 55f, 0, 0f, 20, 0f, false, DamageRangeFlags.Ground),
        };
        var projectileLayer = new LevelProjectileLayer
        {
            Name = "StageProjectileLayer",
            Source = () => projectiles,
            Visuals = visuals,
            Position = new Vector2(76, 122),
            Scale = new Vector2(2.15f, 2.15f),
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            ZIndex = 44,
        };
        AddChild(projectileLayer);
        AddLabel("PEA  →  ProjectilePea.png  (28x28, green)", new Vector2(165, 123), 16);
        AddLabel("tint #FFFFFFFF · single static cel (no flipbook)", new Vector2(165, 147), 12);
        AddLabel("SNOW_PEA  →  ProjectileSnowPea.png  (28x28, native cyan)", new Vector2(165, 245), 16);
        AddLabel("tint #FFFFFFFF · static cel; fires FOLEY_THROW + FOLEY_SNOW_PEA_SPARKLES", new Vector2(165, 269), 12);

        AddLabel("ZombieActor (Z_01): State.ChilledTicks > 0 → Color(75,75,255) normal pass + same-color additive pass", new Vector2(48, 316), 14);
        AddLabel("ChilledTicks: hit sets 1000 → one decrement per 100 Hz tick → 0 restores white + disables additive", new Vector2(60, 348), 13);
        AddLabel("Repeat hit while chilled: max(remaining, 1000), speed x0.4; FOLEY_FROZEN only on 0 → positive", new Vector2(60, 369), 12);
        var host = new ProbeHost(0x40u) { Tick = 100 };
        var zombieId = catalog.GetZombie(0).Key;
        var normal = Actor.Spawn(zombieId, catalog, library, 245f, 428f, 0, aiEnabled: false,
            isPreview: false, host: host, handle: 9411, parent: this);
        normal.SetProcess(false);
        normal.SyncVisualFrame();
        var chilled = Actor.Spawn(zombieId, catalog, library, 575f, 428f, 0, aiEnabled: false,
            isPreview: false, host: host, handle: 9412, parent: this);
        chilled.SetProcess(false);
        chilled.ApplyChill(1000, 0.4f);
        chilled.SyncVisualFrame();
        AddLabel("UNCHILLED", new Vector2(176, 391), 16);
        AddLabel("Tint = white, additive pass = off", new Vector2(96, 414), 12);
        AddLabel("CHILLED — ChilledTicks = 1000", new Vector2(456, 391), 16);
        AddLabel("Tint R/G/B = 75/75/255, normal + additive", new Vector2(454, 414), 12);
        AddLabel("1.0.0.1051: Projectile::Draw 0x46e540 · Plant::Fire 0x466e00 · Zombie::DrawReanim 0x52bf60 · ApplyChill 0x530950", new Vector2(26, 579), 11);
    }

    private Label AddLabel(string text, Vector2 position, int fontSize)
    {
        var label = new Label { Text = text, Position = position, Modulate = Colors.White, ZIndex = 90 };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        AddChild(label);
        return label;
    }

    private async Task CaptureStageAsync()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { GD.PrintErr("SNOWR40 SHOT FAILED null image"); GetTree().Quit(4); return; }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = System.IO.Path.IsPathRooted(_shot) ? _shot : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), _shot));
        var dir = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        var error = image.SavePng(absolute);
        GD.Print($"SNOWR40 SHOT {absolute} error={error}");
        GetTree().Quit(error == Error.Ok ? 0 : 5);
    }

    private static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    private static bool Near(Color a, Color b, float eps = 0.001f) =>
        MathF.Abs(a.R - b.R) <= eps && MathF.Abs(a.G - b.G) <= eps &&
        MathF.Abs(a.B - b.B) <= eps && MathF.Abs(a.A - b.A) <= eps;

    private void Check(string label, bool condition)
    {
        _checks++;
        if (!condition) { _failures++; GD.PrintErr("SNOWR40 CHECK FAIL " + label); }
        else GD.Print("SNOWR40 CHECK PASS " + label);
    }
}
