using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r24-plants headless + visual probe: CherryBomb fuse animation / Powie particle / cues and
/// Wall-nut health-stage appearance / stage particle / chomp_soft small particle / eaten
/// slowdown, all through the real Godot Actor/Sprite/ParticleEffectNode classes.
/// Numeric: godot --headless --path . res://src/Dev/PlantsR24Probe.tscn
/// Stage shot: ... -- --r24-shot=work/r24-plants/stage.png
/// </summary>
public partial class PlantsR24Probe : Node2D
{
    private string _shot = string.Empty;
    private int _checks;
    private int _failures;

    private sealed class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) { Rng = new Mt19937(seed); }
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();
        public Dictionary<long, Actor> Actors { get; } = new();
        public ActorTarget? ZombieTarget { get; set; }
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (ZombieTarget is { } t) { target = t; return true; }
            target = default;
            return false;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) => ExplosionSpecs.Add(spec);
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt)
        {
            // Mirrors ActorSceneBridge.ReportActorEvent: dispatch to the actor named by ActorHandle.
            if (Actors.TryGetValue(evt.ActorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
                actor.OnActorEvent(evt);
            Events.Add(evt);
        }
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--r24-shot=", StringComparison.Ordinal)) _shot = arg[("--r24-shot=".Length)..];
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
            GD.PrintErr("R24 PROBE EXCEPTION " + ex);
        }
        GD.Print($"R24 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private void RunNumeric()
    {
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary!;
        var catalog = ActorCatalog.LoadEmbedded();
        Check("asset library + actor catalog loaded (particles.json validation passed)", library is not null);
        CheckParticleCatalog(library);
        CheckPlantShadows(library, catalog);
        CheckAudio();
        CheckAudio();

        RunCherryFuse(library, catalog);
        RunWallnutStages(library, catalog);
        RunWallnutBlink(library, catalog);
        RunBridgeIntegration(assets, catalog);
        RunPotatoMineR39(library, catalog);
    }

    // ------------------------------------------------------------ particle catalog / textures

    private void CheckParticleCatalog(ReanimAssetLibrary library)
    {
        var particles = ParticleCatalog.Default;
        Check("particle catalog: powie 3 emitters, wallnut large/small 1 emitter",
            particles.Systems["powie"].Emitters.Count == 3 &&
            particles.Systems["wallnut_eat_large"].Emitters.Count == 1 &&
            particles.Systems["wallnut_eat_small"].Emitters.Count == 1);
        var expected = new Dictionary<string, (string File, int Cols, int Rows, int W, int H)>
        {
            ["IMAGE_EXPLOSIONCLOUD"] = ("particles/ExplosionCloud.png", 1, 1, 80, 80),
            ["IMAGE_EXPLOSIONPOWIE"] = ("particles/ExplosionPowie.png", 1, 1, 200, 200),
            ["IMAGE_WALLNUTPARTICLESLARGE"] = ("particles/WallnutParticlesLarge.png", 5, 1, 90, 18),
            ["IMAGE_WALLNUTPARTICLESSMALL"] = ("particles/WallnutParticlesSmall.png", 5, 1, 40, 8),
            // r39 potato mine (decoded particles_decoded/PotatoMine*.json; textures from r6_en/en)
            ["IMAGE_REANIM_POTATOMINE_MASHED"] = ("reanim/PotatoMine_mashed.png", 1, 1, 132, 93),
            ["IMAGE_POTATOMINE_PARTICLES"] = ("particles/PotatoMine_particles.png", 6, 1, 138, 26),
            ["IMAGE_EXPLOSIONSPUDOW"] = ("particles/ExplosionSpudow.png", 1, 1, 200, 200),
            ["IMAGE_POTATOMINEFLASH"] = ("particles/PotatoMineFlash.png", 1, 1, 32, 32),
            // resources.xml: DIRTSMALL path="dirtsmall" cols="8" rows="2" (40x40 cels).
            ["IMAGE_DIRTSMALL"] = ("images/dirtsmall.png", 8, 2, 320, 80),
        };
        // r56 oracle upkeep: later rounds (r39/r54) legitimately added night/ice/doom particle
        // sheets (particles.json HEAD has 18). This r24 block owns the 9 below; keep validating
        // those entries instead of pinning the global count to the r24-era total of 9.
        Check($"particle image table still contains the 9 r24/potato texture sheets (now {particles.Images.Count} total incl. later rounds)",
            particles.Images.Count >= expected.Count && expected.Keys.All(particles.Images.ContainsKey));
        Check("particle catalog: potato_mine 5 emitters, potato_mine_rise 1 emitter",
            particles.Systems["potato_mine"].Emitters.Count == 5 &&
            particles.Systems["potato_mine_rise"].Emitters.Count == 1);
        foreach (var (symbol, want) in expected)
        {
            Check($"particles.Images[{symbol}] = {want.File} {want.Cols}x{want.Rows}",
                particles.Images.TryGetValue(symbol, out var image) && image.File == want.File &&
                image.Columns == want.Cols && image.Rows == want.Rows);
            var texture = LimbParticleTextures.Load(want.File, library);
            Check($"texture {want.File} loads as {want.W}x{want.H}",
                texture is not null && texture.GetWidth() == want.W && texture.GetHeight() == want.H);
        }
    }

    private void CheckAudio()
    {
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload available", director is not null);
        if (director is null)
            return;
        var cuesField = typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static);
        var cues = cuesField?.GetValue(null) as System.Collections.IDictionary;
        Check("AudioDirector has the Cues table", cues is not null);
        foreach (var (cue, file) in new[]
                 {
                     ("cherrybomb", "cherrybomb.ogg"), ("reverse_explosion", "reverse_explosion.ogg"),
                     ("juicy", "juicy.ogg"), ("chomp_soft", "chompsoft.ogg"),
                 })
        {
            Check($"cue '{cue}' exists in AudioDirector.Cues", cues is not null && cues.Contains(cue));
            var path = director.ResolveSfxPath(file);
            Check($"cue '{cue}' -> {file} resolves under a registered asset root", path is not null && File.Exists(path));
            var stream = path is null ? null : AudioStreamOggVorbis.LoadFromFile(path);
            Check($"cue '{cue}' -> {file} decodes as Ogg Vorbis ({stream?.GetLength() ?? 0d:F2}s)",
                stream is not null && stream.GetLength() > 0.1d);
        }
    }

    // ------------------------------------------------------------ CherryBomb

    // ------------------------------------------------------------ plant shadow data template (r24-shadow)

    private void CheckPlantShadows(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var template = catalog.Get("P_02").Shadow;
        Check("shadow template P_02 exists", template is not null);
        foreach (var id in new[] { "P_01", "P_02", "P_03", "P_04" })
        {
            var shadow = catalog.Get(id).Shadow;
            Check($"{id} shadow matches the P_02 template: plantshadow.png, source param (-3,51), scale 1, actor-local z 0",
                shadow is not null && template is not null && shadow.Texture == template.Texture &&
                shadow.OffsetX == template.OffsetX && shadow.OffsetY == template.OffsetY &&
                shadow.ScaleX == template.ScaleX && shadow.ScaleY == template.ScaleY &&
                shadow.ZIndex == template.ZIndex && shadow.Layer == template.Layer &&
                shadow.Texture == "plantshadow.png" && shadow.OffsetX == -3f && shadow.OffsetY == 51f &&
                shadow.ScaleX == 1f && shadow.ScaleY == 1f && shadow.ZIndex == 0 && shadow.Layer == "actor");
        }
        var templateTexture = ActorShadow.LoadTexture(library.RootPath, template?.Texture ?? "plantshadow.png");
        Check("shadow texture plantshadow.png loads through the P_02 template path as 86x36",
            templateTexture is not null && templateTexture.GetWidth() == 86 && templateTexture.GetHeight() == 36);
        var templatePath = Path.GetFullPath(Path.Combine(library.RootPath, "..", "images", "plantshadow.png"));
        Check($"shadow template file exists on the same startup_slice path: {templatePath}",
            File.Exists(templatePath) && templatePath.Replace('\\', '/').EndsWith("startup_slice/images/plantshadow.png"));
        var implementedWithoutShadow = catalog.Plants
            .Where(p => p.Status == ActorImplementationStatus.Implemented && p.Reanim is not null && p.Shadow is null)
            .Select(p => p.Id).ToList();
        Check($"shadow guard: P_03/P_04 are no longer in the implemented-without-shadow set (remaining legacy: {string.Join(",", implementedWithoutShadow)})",
            !implementedWithoutShadow.Contains("P_03") && !implementedWithoutShadow.Contains("P_04"));
        Check("shadow guard warns for remaining implemented plants without shadow & not for P_03/P_04",
            implementedWithoutShadow.All(id => catalog.Warnings.Any(w => w.Contains(id) && w.Contains("shadow"))) &&
            !catalog.Warnings.Any(w => w.Contains("shadow") && (w.Contains("P_03") || w.Contains("P_04"))));
    }

    private void RunCherryFuse(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var host = new ProbeHost(0x24u) { Tick = 1000 };
        var effectsBefore = ChildrenOfType<ParticleEffectNode>();
        var cherry = Actor.Spawn(ActorId.Parse("P_03"), catalog, library, 240f, 300f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 9101, parent: this);
        host.Actors[cherry.Handle] = cherry;
        var sprite = cherry.Sprite!;
        var body = sprite.Body!;
        var cherryShadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Check("CherryBomb Sprite owns a visible ActorShadow child built from actors.json shadow data (86x36, source param (-3,51), scale 1, z 0)",
            cherryShadow is { Visible: true, Texture: not null, ZIndex: 0 } &&
            cherryShadow.Position == new Vector2(-3, 51) && cherryShadow.ShadowScale == Vector2.One &&
            cherryShadow.Texture.GetWidth() == 86 && cherryShadow.Texture.GetHeight() == 36);
        Check("CherryBomb shadow child is added before the Body (drawn underneath, same actor-local z=0)",
            cherryShadow is not null && body.GetIndex() > cherryShadow.GetIndex());
        var anim = body.CurrentAnimation;

        Check("CherryBomb body starts on anim_explode (not anim_idle)", anim?.Name == "anim_explode");
        Check("CherryBomb anim_explode is the 14-frame clip 0..13",
            anim is not null && anim.StartFrame == 0 && anim.EndFrame == 13 && anim.FrameCount == 14);
        var effectiveFps = body.Speed * (body.Definition?.Fps ?? 0f);
        Check($"CherryBomb fuse reanim rate {effectiveFps:F2} fps is within the original RandRangeFloat(10,15)",
            effectiveFps >= 9.999f && effectiveFps <= 15.001f);
        // r57 / R56-A01-A02: PlantInitialize order is generic body rate RandRangeFloat(10,15)
        // (local 0x45db60 / GOTY Plant.cpp:168), then generic mBlinkCountdown=400+Rand(400)
        // (ghidra_r21_plantall.txt:865-866 / GOTY :184), then the fuse cue; the old fuse-local
        // duplicate rate draw is gone, so the generic draw is the only rate token before the cue.
        var fuseReference = new Mt19937(0x24u);
        var fuseExpected = 10f + (float)fuseReference.NextFloatRange(5f);
        var blinkExpected = 400 + fuseReference.NextBelow(400);
        Check($"CherryBomb fuse rate is the shared PlantInitialize draw (10..15), then generic blink 400+Rand(400), before the cue | stored={cherry.State.FuseAnimationRateFps:F4} expected={fuseExpected:F4} blink={cherry.State.PlantBlink?.Countdown}/{blinkExpected} rngEqual={host.Rng.StateHash() == fuseReference.StateHash()}",
            Mathf.Abs(cherry.State.FuseAnimationRateFps - fuseExpected) < 0.0001f &&
            Mathf.Abs(effectiveFps - fuseExpected) < 0.001f &&
            cherry.State.PlantBlink is not null && cherry.State.PlantBlink.Countdown == blinkExpected &&
            host.Rng.StateHash() == fuseReference.StateHash());
        Check("CherryBomb fuse clip is playing one-shot (not finished/not looping at spawn)",
            body.IsPlaying && !body.IsFinished && body.Cursor < 0.001f);
        Check("CherryBomb spawn cue is exactly reverse_explosion",
            host.Cues.Count == 1 && host.Cues[0] == "reverse_explosion");
        Check("CherryBomb FuseExplosion countdown starts at 100", cherry.State.StateTimer == 100);
        Check("CherryBomb data-driven component: FuseTicks=100 Radius=115 RowSpan=1",
            catalog.Get("P_03").FindComponent("fuseExplosion") is { } fuseDef &&
            fuseDef.GetInt("fuseTicks", -1) == 100 && fuseDef.GetFloat("radiusPixels", -1f) == 115f &&
            fuseDef.GetInt("rowSpan", -1) == 1);

        // Advance the real reanim clip: it must finish & hold without ever switching to idle.
        var dt = 1f / 60f;
        var frames = 0;
        while (!body.IsFinished && frames < 400)
        {
            body.Advance(dt);
            frames++;
            if (frames == 12) cherry.SyncVisualFrame();
        }
        Check($"CherryBomb anim_explode reaches its one-shot end ({frames} render frames @60fps, {frames / 60f:F2}s)",
            body.IsFinished && frames is > 40 and < 120);
        var heldCursor = body.Cursor;
        for (var i = 0; i < 5; i++) { body.Advance(dt); cherry.SyncVisualFrame(); }
        Check("CherryBomb finished fuse clip holds its last frame; SyncVisualFrame never restarts anim_idle",
            body.CurrentAnimation?.Name == "anim_explode" && Mathf.Abs(body.Cursor - heldCursor) < 0.0005f && body.IsFinished);

        // 99 ticks: still alive, nothing exploded.
        for (var i = 0; i < 99; i++)
        {
            host.Tick++;
            cherry.Tick(host);
        }
        Check("CherryBomb after 99 ticks: timer=1, alive, no explosion, no detonation cue",
            cherry.State.StateTimer == 1 && cherry.State.IsAlive && !cherry.State.RemoveRequested &&
            host.ExplosionSpecs.Count == 0 && host.Cues.Count == 1 && cherry.Sprite!.Visible);
        Check("CherryBomb no Powie effect before detonation", ChildrenOfType<ParticleEffectNode>().Count == effectsBefore.Count);

        host.Tick++; // tick 100
        cherry.Tick(host);

        Check("CherryBomb detonates on exactly tick 100", host.ExplosionSpecs.Count == 1);
        var spec = host.ExplosionSpecs.Count > 0 ? host.ExplosionSpecs[0] : default;
        Check($"CherryBomb explosion spec: center=(mX+40,mY+40)=({spec.CenterX},{spec.CenterY}) radius={spec.RadiusPixels} rows=±{spec.RowSpan} damage={spec.Damage} row={spec.Row}",
            spec.Damage == 1800 && spec.CenterX == 280f && spec.CenterY == 340f && spec.RadiusPixels == 115f &&
            spec.RowSpan == 1 && spec.Row == 2 && spec.ActorHandle == cherry.Handle);
        Check("CherryBomb detonation cue order = reverse_explosion, cherrybomb, juicy",
            host.Cues.SequenceEqual(new[] { "reverse_explosion", "cherrybomb", "juicy" }));
        var boom = host.Events.Where(e => e.Type == ActorEventType.Explosion).ToList();
        Check("CherryBomb Explosion event carries the detonation centre (280,340)",
            boom.Count == 1 && boom[0].X == 280f && boom[0].Y == 340f && boom[0].A == 1800 && boom[0].B == 115 && boom[0].C == 1);
        Check("CherryBomb removes itself on the detonation tick (RequestRemove, sprite hidden, no corpse)",
            cherry.State.RemoveRequested && !cherry.State.IsAlive && !cherry.Sprite!.Visible && cherry.Phase == ActorPhase.Dead);
        Check("CherryBomb detonation hides its Sprite shadow on the same tick (no floating shadow after Die)",
            cherryShadow is not null && !cherryShadow.Visible);

        var effects = ChildrenOfType<ParticleEffectNode>();
        var powie = effects.LastOrDefault(e => e.State?.Name == "powie");
        Check("CherryBomb detonation spawns one Powie ParticleEffectNode as a sibling of the actor",
            effects.Count == effectsBefore.Count + 1 && powie is not null && powie.GetParent() == this);
        if (powie?.State is { } powieState)
        {
            Check("Powie node ZIndex=LevelLayerZ.TopParticle=591 (RENDER_LAYER_TOP source 400000 -> Actor.ParticleCanvasZ top band, ZAsRelative=false)",
                powie.ZIndex == LevelLayerZ.TopParticle && !powie.ZAsRelative);
            Check($"Powie system centre = ({powieState.CenterX},{powieState.CenterY})",
                powieState.CenterX == 280f && powieState.CenterY == 340f);
            Check($"Powie constructor ran first Update for all 3 emitters (spawned={powieState.TotalSpawned} >= 3 live={powieState.LiveParticleCount})",
                powieState.TotalSpawned >= 3 && powieState.LiveParticleCount >= 3);
            Check("Powie renders IMAGE_EXPLOSIONPOWIE + IMAGE_EXPLOSIONCLOUD at Update 0", HasSymbol(powie, "IMAGE_EXPLOSIONPOWIE") && HasSymbol(powie, "IMAGE_EXPLOSIONCLOUD"));
            Check("Powie particle texture lookups all resolve (MissingTextureCount=0 after manual texture probe)", TexturePathsResolve(library));

            // The actor is removed at the end of the bridge tick; the sibling effect must survive.
            RemoveChild(cherry);
            cherry.Free();
            Check("Powie ParticleEffectNode survives after its CherryBomb actor is freed",
                GodotObject.IsInstanceValid(powie) && powie.GetParent() == this && powie.State is not null);

            var baseTick = host.Tick; // 1100 == spawn host tick
            powie.SyncToHostTick(baseTick + 49);
            Check($"Powie word present through Update 49 (updates={powieState.Updates})", HasSymbol(powie, "IMAGE_EXPLOSIONPOWIE"));
            powie.SyncToHostTick(baseTick + 50);
            Check($"Powie word emitter ends at Update 50 (updates={powieState.Updates}), clouds remain live={powieState.LiveParticleCount}",
                !HasSymbol(powie, "IMAGE_EXPLOSIONPOWIE") && powieState.LiveParticleCount > 0 && !powieState.Finished);
            powie.SyncToHostTick(baseTick + 199);
            Check("Powie still active at Update 199", !powieState.Finished && powieState.Updates == 199);
            powie.SyncToHostTick(baseTick + 200);
            Check($"Powie finishes after 200 updates (finished={powieState.Finished}, updates={powieState.Updates}, spawned={powieState.TotalSpawned}) and is queue-freed",
                powieState.Finished && powieState.Updates == 200 && powieState.LiveParticleCount == 0 &&
                powieState.TotalSpawned == 29 && powie.IsQueuedForDeletion());
            powie.Free();
        }

        // Preview stays idle and silent (no fuse clip, no cue, no ticking).
        var previewHost = new ProbeHost(0x25u);
        var preview = Actor.Spawn(ActorId.Parse("P_03"), catalog, library, 240f, 300f, 2,
            aiEnabled: false, isPreview: true, host: previewHost, handle: 9102, parent: this);
        Check("CherryBomb preview stays on anim_idle and plays no reverse_explosion cue",
            preview.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" && previewHost.Cues.Count == 0);
        RemoveChild(preview);
        preview.Free();
    }

    private bool TexturePathsResolve(ReanimAssetLibrary library)
    {
        foreach (var (_, image) in ParticleCatalog.Default.Images)
            if (LimbParticleTextures.Load(image.File, library) is null)
                return false;
        return true;
    }

    private static bool HasSymbol(ParticleEffectNode node, string symbol)
    {
        if (node.State is null)
            return false;
        var items = new List<ParticleRenderItem>();
        node.State.FillRenderItems(items);
        return items.Any(i => i.ImageSymbol == symbol);
    }

    // ------------------------------------------------------------ Wallnut

    private void RunWallnutStages(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var host = new ProbeHost(0x44u) { Tick = 2000 };
        var walnut = Actor.Spawn(ActorId.Parse("P_04"), catalog, library, 160f, 277f, 1,
            aiEnabled: true, isPreview: false, host: host, handle: 9201, parent: this);
        host.Actors[walnut.Handle] = walnut;
        var sprite = walnut.Sprite!;
        var body = sprite.Body!;
        var walnutShadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Check("Wall-nut Sprite owns a visible ActorShadow child (plantshadow.png 86x36 at source param (-3,51), scale 1, z 0, before Body)",
            walnutShadow is { Visible: true, Texture: not null, ZIndex: 0 } &&
            walnutShadow.Position == new Vector2(-3, 51) && walnutShadow.ShadowScale == Vector2.One &&
            walnutShadow.Texture.GetWidth() == 86 && walnutShadow.Texture.GetHeight() == 36 &&
            body.GetIndex() > walnutShadow.GetIndex());
        const string face = "anim_face";
        const string cracked1 = "IMAGE_REANIM_WALLNUT_CRACKED1";
        const string cracked2 = "IMAGE_REANIM_WALLNUT_CRACKED2";

        Check("Wall-nut idle clip is anim_idle (0..16) at definition fps=12",
            body.CurrentAnimation?.Name == "anim_idle" && body.Definition!.Fps == 12f);
        var tex1 = body.Definition.GetTexture(cracked1);
        var tex2 = body.Definition.GetTexture(cracked2);
        Check("Wall-nut CRACKED1/2 aliases registered on the body reanim definition",
            tex1 is not null && tex2 is not null && tex1.Texture.GetWidth() == 100 && tex2.Texture.GetWidth() == 100 &&
            tex1.Texture.GetHeight() == 100 && tex2.Texture.GetHeight() == 100 && tex1.CelWidth == 100 && tex2.CelWidth == 100 &&
            tex1.Texture.GetWidth() == body.Definition.GetTexture("IMAGE_REANIM_WALLNUT_BODY")!.Texture.GetWidth());
        Check("CRACKED images come from the newly extracted Wallnut_cracked1/2.png files",
            (tex1?.SourcePath ?? "").EndsWith("Wallnut_cracked1.png", StringComparison.OrdinalIgnoreCase) &&
            (tex2?.SourcePath ?? "").EndsWith("Wallnut_cracked2.png", StringComparison.OrdinalIgnoreCase));
        Check("Wall-nut anim_face track exists and draws the BODY image while idle frames 0..16 are current",
            body.HasTrack(face) && body.IsTrackVisibleNow(face) && body.CurrentGlobalFrame is >= 0 and <= 16);
        Check("Full health: no image override on anim_face", !sprite.HasTrackImageOverride(face));

        var before = ChildrenOfType<ParticleEffectNode>().Count;
        walnut.ApplyDamage(1334); // 4000 -> 2666: exactly 2/3 -> still pristine
        walnut.SyncVisualFrame();
        Check("HP 2666 (= max*2/3): still pristine, no override, no particle",
            walnut.State.Health == 2666 && !sprite.HasTrackImageOverride(face) && ChildrenOfType<ParticleEffectNode>().Count == before);

        walnut.ApplyDamage(1); // 2665 < 2666 -> CRACKED1 + one WALLNUT_EAT_LARGE
        walnut.SyncVisualFrame();
        Check("HP 2665 (< max*2/3): anim_face override -> IMAGE_REANIM_WALLNUT_CRACKED1",
            walnut.State.Health == 2665 && sprite.HasTrackImageOverride(face) &&
            body.TrackImageOverrides.TryGetValue(face, out var sym1) && sym1 == cracked1 &&
            sprite.BodyDefinition!.GetTexture(sym1) is not null);
        var effects1 = ChildrenOfType<ParticleEffectNode>();
        var large1 = effects1.LastOrDefault(e => e.State?.Name == "wallnut_eat_large");
        Check("Entering CRACKED1 emits exactly one wallnut_eat_large particle", effects1.Count == before + 1 && large1 is not null);
        if (large1?.State is { } largeState)
        {
            Check($"Stage particle at plant+(40,10)=({largeState.CenterX},{largeState.CenterY}), ZIndex=RowBandZ.Dust(1)=175 (legacy offset 4 mapped by RowBandZ.EffectSlotFromLegacyOffset)",
                largeState.CenterX == 200f && largeState.CenterY == 287f && large1!.ZIndex == RowBandZ.At(1, RowBandZ.DustSlot) && large1.GetParent() == this);
            large1.SyncToHostTick(host.Tick + 12);
            Check($"wallnut_eat_large renders IMAGE_WALLNUTPARTICLESLARGE after 12 updates (spawned={largeState.TotalSpawned}, live={largeState.LiveParticleCount})",
                HasSymbol(large1, "IMAGE_WALLNUTPARTICLESLARGE") && largeState.TotalSpawned > 0);
        }
        walnut.SyncVisualFrame();
        walnut.SyncVisualFrame();
        Check("Repeated SyncVisualFrame in the same stage does not re-emit the stage particle",
            ChildrenOfType<ParticleEffectNode>().Count == before + 1);

        walnut.ApplyDamage(2665 - 1333); // -> 1333: exactly max/3 -> still CRACKED1, no new particle
        walnut.SyncVisualFrame();
        Check("HP 1333 (= max/3): still CRACKED1, no new particle",
            walnut.State.Health == 1333 && body.TrackImageOverrides.TryGetValue(face, out var sym1333) && sym1333 == cracked1 &&
            ChildrenOfType<ParticleEffectNode>().Count == before + 1);

        walnut.ApplyDamage(1); // 1332 < 1333 -> CRACKED2 + second WALLNUT_EAT_LARGE
        walnut.SyncVisualFrame();
        Check("HP 1332 (< max/3): anim_face override -> IMAGE_REANIM_WALLNUT_CRACKED2",
            walnut.State.Health == 1332 && body.TrackImageOverrides.TryGetValue(face, out var sym2) && sym2 == cracked2);
        var effects2 = ChildrenOfType<ParticleEffectNode>();
        Check("Entering CRACKED2 emits a second wallnut_eat_large particle (not periodic)",
            effects2.Count == before + 2 && effects2.Count(e => e.State?.Name == "wallnut_eat_large") == 2);
        walnut.ApplyDamage(100); // 1232 -> still CRACKED2, no third particle
        walnut.SyncVisualFrame();
        Check("Further damage inside CRACKED2 does not emit another particle",
            walnut.State.Health == 1232 && body.TrackImageOverrides.TryGetValue(face, out var symStill) && symStill == cracked2 &&
            ChildrenOfType<ParticleEffectNode>().Count == before + 2);

        // Clear override path (health restored above 2666): AnimateNuts' else SetImageOverride(nullptr).
        var healthProperty = typeof(ActorInstance).GetProperty("Health")!;
        healthProperty.SetValue(walnut.State, 4000);
        walnut.SyncVisualFrame();
        Check("HP back to 4000 clears the anim_face override (no override key, authored BODY draws again)",
            !sprite.HasTrackImageOverride(face) && !body.TrackImageOverrides.ContainsKey(face) && body.IsTrackVisibleNow(face));

        // r56 / O-01: Plant::AnimateNuts' eaten slowdown and resume roll now live in the
        // simulation (ActorSimulation.Step -> PlantAnimationRates.TickAnimateNuts) and consume
        // the shared board RNG on the tick the countdown reaches zero. Presentation reads the
        // stored rate; it must not draw anything on SyncVisualFrame.
        var rngBeforeEat = host.Rng.StateHash();
        walnut.State.RecentlyEatenCountdown = 25;
        host.Tick++;
        walnut.Tick(host); // TickEatenCountdowns 25->24, then AnimateNuts pins 0.1 fps
        var slowFps = body.Speed * body.Definition.Fps;
        Check($"RecentlyEatenCountdown>0: body rate {slowFps:F3} fps = original 0.1 fps (countdown={walnut.State.RecentlyEatenCountdown} rate={walnut.State.PlantIdleRateFps:F4})",
            Mathf.Abs(slowFps - 0.1f) < 0.0005f && body.CurrentAnimation?.Name == "anim_idle" &&
            walnut.State.RecentlyEatenCountdown == 24 && Mathf.Abs(walnut.State.PlantIdleRateFps - 0.1f) < 0.0001f);
        Check("Eaten slowdown consumes no shared board RNG (pinned ticks)",
            host.Rng.StateHash() == rngBeforeEat);
        for (var i = 0; i < 23; i++)
        {
            host.Tick++;
            ActorSimulation.Step(walnut.State, host);
        }
        walnut.SyncVisualFrame();
        Check("Countdown still positive at 1: 0.1 fps persisted with no shared RNG draw",
            walnut.State.RecentlyEatenCountdown == 1 && Mathf.Abs(body.Speed * body.Definition.Fps - 0.1f) < 0.0005f &&
            host.Rng.StateHash() == rngBeforeEat);
        var rngBeforeResume = host.Rng.Clone();
        var expectedResume = 10f + (float)rngBeforeResume.NextFloatRange(5f);
        walnut.State.RecentlyEatenCountdown = 0;
        host.Tick++;
        ActorSimulation.Step(walnut.State, host); // AnimateNuts: rate 0.1 < 1 -> shared RandRangeFloat(10,15)
        walnut.SyncVisualFrame();
        var resumedFps = body.Speed * body.Definition.Fps;
        Check($"Countdown expired: idle rate resumes from shared board RNG RandRangeFloat(10,15) -> {resumedFps:F2} fps (expected {expectedResume:F2})",
            Mathf.Abs(resumedFps - expectedResume) < 0.001f && body.CurrentAnimation?.Name == "anim_idle");
        Check("Resume roll consumed exactly one shared board RNG token at the AnimateNuts tick",
            host.Rng.StateHash() == rngBeforeResume.StateHash());
        walnut.SyncVisualFrame();
        Check("Resume rate is stable across render syncs and consumes no further RNG",
            Mathf.Abs(body.Speed * body.Definition.Fps - resumedFps) < 0.0001f &&
            host.Rng.StateHash() == rngBeforeResume.StateHash());

        // Chew particle event (WalkerComponent emits it with the eater mouth position).
        var chewBefore = ChildrenOfType<ParticleEffectNode>().Count;
        walnut.OnActorEvent(new ActorEvent(ActorEventType.ChewParticle, walnut.State.Handle, walnut.State.ActorId, 999,
            0, 0, 0, 333f, 444f));
        var effects3 = ChildrenOfType<ParticleEffectNode>();
        var small = effects3.LastOrDefault(e => e.State?.Name == "wallnut_eat_small");
        Check("ChewParticle event on the Wall-nut spawns wallnut_eat_small at the event position, ZIndex=RowBandZ.Projectile(1)=150",
            effects3.Count == chewBefore + 1 && small is not null && small.State!.CenterX == 333f &&
            small.State.CenterY == 444f && small.ZIndex == RowBandZ.Projectile(walnut.State.Row) && small.GetParent() == this);
        if (small?.State is { } smallState)
        {
            small.SyncToHostTick(host.Tick + 10);
            Check($"wallnut_eat_small renders IMAGE_WALLNUTPARTICLESSMALL after 10 updates (spawned={smallState.TotalSpawned})",
                HasSymbol(small, "IMAGE_WALLNUTPARTICLESSMALL") && smallState.TotalSpawned >= 1);
        }

        Check("Wall-nut cue list stayed empty through health-stage changes (no stage cues declared)",
            host.Cues.Count == 0);
        Check("Wall-nut shadow is still visible while alive after the stage changes", walnutShadow?.Visible == true);
        walnut.ApplyDamage(9999, DamageKind.Eaten);
        walnut.SyncVisualFrame();
        Check("Wall-nut death hides the Sprite shadow and body immediately (Plant::Die no corpse)",
            !walnut.State.IsAlive && !walnut.Sprite!.Visible && walnutShadow is not null && !walnutShadow.Visible);
        RemoveChild(walnut);
        walnut.Free();
    }


    // ------------------------------------------------------------ Wallnut blink (r24-blink)

    /// <summary>
    /// Drives the real PlantActor through 100 Hz Actor.Tick: verifies the generic blink data
    /// contract, the attached Blink ReanimPlayer (clip names/ranges/rate/cursor/overlay),
    /// full-last-frame duration, 1000..1999 repeat gap, and compatibility with CRACKED2 + eaten flash/slowdown.
    /// </summary>
    private void RunWallnutBlink(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var host = new ProbeHost(0x55u) { Tick = 4000 };
        var walnut = (PlantActor)Actor.Spawn(ActorId.Parse("P_04"), catalog, library, 160f, 277f, 1,
            aiEnabled: true, isPreview: false, host: host, handle: 9501, parent: this);
        host.Actors[walnut.Handle] = walnut;
        var sprite = walnut.Sprite!;
        var body = sprite.Body!;
        var blink = walnut.BlinkState;
        Check("Wallnut blink scheduler initialised from actors.json blink data; no Blink layer at spawn",
            blink is not null && blink.Countdown is >= 1000 and <= 1999 && walnut.BlinkLayer is null);
        if (blink is null) return;
        var initial = blink.Countdown;

        var previewHost = new ProbeHost(0x56u);
        var preview = (PlantActor)Actor.Spawn(ActorId.Parse("P_04"), catalog, library, 400f, 277f, 1,
            aiEnabled: false, isPreview: true, host: previewHost, handle: 9502, parent: this);
        Check("Wallnut preview has no blink scheduler/layer and stays on anim_idle",
            preview.BlinkState is null && preview.BlinkLayer is null &&
            preview.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle");
        RemoveChild(preview);
        preview.Free();

        ReanimPlayer? layer = null;
        var startedTick = -1;
        for (var i = 1; i <= 2200; i++)
        {
            host.Tick++;
            walnut.Tick(host);
            if (walnut.BlinkLayer is { } found)
            {
                startedTick = i;
                layer = found;
                break;
            }
        }
        Check($"Wallnut first blink fires on exactly the initial countdown tick {initial} (in original 1000..1999)",
            layer is not null && startedTick == initial && initial is >= 1000 and <= 1999 && blink.Active);
        if (layer is null)
        {
            RemoveChild(walnut);
            walnut.Free();
            return;
        }
        var animName = blink.ActiveAnimation;
        var animDef = sprite.BodyDefinition!.FindAnimation(animName);
        var range = animName switch
        {
            "anim_blink_twitch" => (Start: 17, End: 21),
            "anim_blink_twice" => (Start: 23, End: 29),
            "anim_blink_thrice" => (Start: 31, End: 41),
            _ => (Start: -1, End: -1),
        };
        Check($"first blink uses a Wallnut blink clip from data ({animName}: {range.Start}..{range.End})",
            animDef is not null && range.Start >= 0 && animDef.StartFrame == range.Start &&
            animDef.EndFrame == range.End && animDef.FrameCount == range.End - range.Start + 1);
        // r60-layers: the blink attachment belongs to the plant slot (relative Z 0), never plant+1 = zombie layer.
        Check("Blink layer: child of Sprite added after Body, relative ZIndex 0 (plant layer), manual 15 fps one-shot on the body reanim definition",
            layer.Name == "Blink" && layer.GetParent() == sprite && layer.GetIndex() > body.GetIndex() && layer.ZIndex == 0 && layer.ZAsRelative &&
            layer.AutoAdvance == false && layer.CurrentAnimation?.Name == animName &&
            Mathf.Abs(layer.Speed * sprite.BodyDefinition!.Fps - 15f) < 0.01f && !layer.IsFinished && layer.IsPlaying);
        Check("at blink start cursor=0 → CurrentGlobalFrame = clip StartFrame; blink track visible on the layer",
            blink.ActiveElapsedTicks == 0 && Mathf.Abs(layer.Cursor) < 0.01f &&
            layer.CurrentGlobalFrame == range.Start && layer.GetVisibleTrackNames().Contains(animName));
        Check("body keeps anim_idle and still draws anim_face under the blink overlay",
            body.CurrentAnimation?.Name == "anim_idle" && body.GetVisibleTrackNames().Contains("anim_face") && sprite.Visible);
        var expectedOverlay = body.GetAttachOverlayTransform("anim_face", 0);
        Check("blink overlay transform = body anim_face current * inverse(base pose 0) (GetAttachmentOverlayMatrix analogue)",
            (layer.OverlayTransform.Origin - expectedOverlay.Origin).Length() < 0.01f &&
            Mathf.Abs(layer.OverlayTransform.X.X - expectedOverlay.X.X) < 0.001f &&
            Mathf.Abs(layer.OverlayTransform.Y.Y - expectedOverlay.Y.Y) < 0.001f);
        Check("blink layer does not disturb the body's authored anim_face texture (no override at full health)",
            !sprite.HasTrackImageOverride("anim_face"));

        var frames = animDef!.FrameCount;
        var duration = blink.ActiveDurationTicks;
        Check($"clip duration {duration} ticks = ceil({frames}f / 15fps * 100Hz) full-last-frame hold",
            duration == (int)Math.Ceiling(frames * 100f / 15f));
        var gapAfterFirst = blink.Countdown; // DoBlink rolled 1000 + Rand(1000)
        Check($"DoBlink rolls the next interval 1000..1999 ticks (got {gapAfterFirst})", gapAfterFirst is >= 1000 and <= 1999);

        var cursorOk = true;
        var frameSequence = new List<int>();
        var hiddenGapSeen = false;
        for (var k = 1; k < duration; k++)
        {
            host.Tick++;
            walnut.Tick(host);
            var bl = walnut.BlinkLayer;
            if (bl is null) { cursorOk = false; break; }
            var expectedLocal = Mathf.Min(frames - 0.0001f, k * 0.15f);
            if (Mathf.Abs(bl.Cursor - expectedLocal) > 0.001f) cursorOk = false;
            var expectedFrame = animDef.StartFrame + Math.Min((int)MathF.Floor(k * 0.15f), frames - 1);
            if (bl.CurrentGlobalFrame != expectedFrame) cursorOk = false;
            if (!frameSequence.Contains(bl.CurrentGlobalFrame)) frameSequence.Add(bl.CurrentGlobalFrame);
            if (!bl.GetVisibleTrackNames().Contains(animName)) hiddenGapSeen = true;
            if (bl.CurrentAnimation?.Name != animName) cursorOk = false;
        }
        _ = hiddenGapSeen;
        Check($"blink cursor advances 0.15 frame/tick at 100Hz for all {duration - 1} following ticks; global frames visited {string.Join(",", frameSequence)}",
            cursorOk && frameSequence.Count >= 3);
        host.Tick++;
        walnut.Tick(host);
        Check("blink ends after its full-last-frame duration: layer child removed, scheduler inactive, body keeps anim_idle",
            walnut.BlinkLayer is null && !blink.Active && blink.CompletedBlinks == 1 && blink.StartedBlinks == 1 &&
            body.CurrentAnimation?.Name == "anim_idle" && sprite.Visible &&
            sprite.GetNodeOrNull<ReanimPlayer>("Blink") is null && body.GetVisibleTrackNames().Contains("anim_face"));

        var steps = 0;
        var second = false;
        for (var i = 0; i < 2500; i++)
        {
            host.Tick++;
            walnut.Tick(host);
            steps++;
            if (walnut.BlinkLayer is not null) { second = true; break; }
        }
        Check($"second blink starts exactly on the repeat countdown: {duration} active ticks + {steps} further ticks = {duration + steps} (rolled {gapAfterFirst})",
            second && steps + duration == gapAfterFirst && blink.StartedBlinks == 2 && blink.Active);
        RemoveChild(walnut);
        walnut.Free();

        // ---- cracked2 + eaten flash + eaten slowdown compatibility (same schedule, separate actor)
        var host2 = new ProbeHost(0x57u) { Tick = 5000 };
        var cracked = (PlantActor)Actor.Spawn(ActorId.Parse("P_04"), catalog, library, 320f, 277f, 2,
            aiEnabled: true, isPreview: false, host: host2, handle: 9503, parent: this);
        host2.Actors[cracked.Handle] = cracked;
        var crackedSprite = cracked.Sprite!;
        var crackedBody = crackedSprite.Body!;
        cracked.ApplyDamage(3100, DamageKind.Normal); // 4000 -> 900: cracked2
        cracked.SyncVisualFrame();
        Check("compatibility fixture: Wallnut at 900 HP shows CRACKED2 on anim_face",
            cracked.State.Health == 900 && crackedSprite.HasTrackImageOverride("anim_face") &&
            crackedBody.TrackImageOverrides.TryGetValue("anim_face", out var c2) && c2 == "IMAGE_REANIM_WALLNUT_CRACKED2");
        var crackedBlink = cracked.BlinkState!;
        for (var i = 0; i < 2200 && cracked.BlinkLayer is null; i++)
        {
            host2.Tick++;
            cracked.Tick(host2);
        }
        var crackedLayer = cracked.BlinkLayer;
        Check("CRACKED2 Wallnut still blinks (no cracked suppression for Wall-nut; only TALLNUT+CRACKED2 is suppressed in DoBlink)",
            crackedLayer is not null && crackedBlink.Active);
        if (crackedLayer is not null)
        {
            Check("CRACKED2 override persists while the blink overlay is drawn over the cracked body",
                crackedBody.TrackImageOverrides.TryGetValue("anim_face", out var c2now) && c2now == "IMAGE_REANIM_WALLNUT_CRACKED2" &&
                crackedBody.GetVisibleTrackNames().Contains("anim_face") &&
                crackedLayer.GetVisibleTrackNames().Contains(crackedBlink.ActiveAnimation) && crackedBody.CurrentAnimation?.Name == "anim_idle");
            Check("cracked blink layer uses the same 15 fps clip from data",
                Mathf.Abs(crackedLayer.Speed * crackedSprite.BodyDefinition!.Fps - 15f) < 0.01f &&
                crackedBlink.ActiveDurationTicks == (int)Math.Ceiling(crackedBlink.ActiveFrames * 100f / 15f));

            // Eaten flash propagation (PropogateColorToAttachments) and eaten slowdown.
            cracked.State.EatenFlashCountdown = 30;
            cracked.SyncVisualFrame();
            var flashExpected = 30 * 3f / 255f;
            Check("eaten flash additive is propagated to the blink layer (UpdateReanimColor -> PropogateColorToAttachments)",
                Mathf.Abs(crackedBody.ExtraAdditiveStrength - flashExpected) < 0.001f &&
                Mathf.Abs(crackedLayer.ExtraAdditiveStrength - flashExpected) < 0.001f);
            cracked.State.RecentlyEatenCountdown = 50;
            cracked.SyncVisualFrame();
            Check("while being eaten the body slows to 0.1 fps (CRACKED2 override intact) and the blink layer keeps its own 15 fps rate",
                Mathf.Abs(crackedBody.Speed * 12f - 0.1f) < 0.001f &&
                Mathf.Abs(crackedLayer.Speed * 12f - 15f) < 0.01f &&
                crackedBody.TrackImageOverrides.TryGetValue("anim_face", out var c2eaten) && c2eaten == "IMAGE_REANIM_WALLNUT_CRACKED2");
            var activeBefore = crackedBlink.ActiveElapsedTicks;
            var stillActiveThroughEat = true;
            var eatenTicks = Mathf.Min(12, crackedBlink.ActiveDurationTicks - 1 - crackedBlink.ActiveElapsedTicks);
            for (var i = 0; i < eatenTicks; i++)
            {
                host2.Tick++;
                cracked.Tick(host2);
                if (cracked.BlinkLayer is null || cracked.State.RecentlyEatenCountdown <= 0) { stillActiveThroughEat = false; break; }
            }
            Check($"blink continues on its own 15 fps cursor while RecentlyEatenCountdown>0 and body slowed ({eatenTicks} ticks sampled)",
                stillActiveThroughEat && cracked.BlinkLayer is not null &&
                crackedBlink.ActiveElapsedTicks == activeBefore + eatenTicks &&
                Mathf.Abs(crackedBody.Speed * 12f - 0.1f) < 0.001f);
            // Finish the clip and confirm the layer is removed, cracked appearance unaffected.
            for (var i = 0; i < 100 && cracked.BlinkLayer is not null; i++)
            {
                host2.Tick++;
                cracked.Tick(host2);
            }
            var c2endOk = crackedBody.TrackImageOverrides.TryGetValue("anim_face", out var c2end) && c2end == "IMAGE_REANIM_WALLNUT_CRACKED2";
            Check("after the blink clip ends the layer is removed; CRACKED2 override and body anim_idle remain",
                cracked.BlinkLayer is null && !crackedBlink.Active &&
                crackedBody.CurrentAnimation?.Name == "anim_idle" && c2endOk && crackedSprite.HasTrackImageOverride("anim_face"));
        }
        RemoveChild(cracked);
        cracked.Free();
    }

    // ------------------------------------------------------------ real ActorSceneBridge integration

    private sealed class ProbeSceneHost : IActorSceneHost
    {
        public int Tick { get; set; }
        public BoardLayout Layout => new(TerrainKind.Day, 5);
        public Mt19937 Rng { get; } = new(0x77u);
        public List<ActorSceneEvent> Reports { get; } = new();
        public List<string> Cues { get; } = new();
        public List<ActorProjectileRequest> Projectiles { get; } = new();
        public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;
        public void SpawnProjectile(ActorProjectileRequest request) => Projectiles.Add(request);
        public void Report(ActorSceneEvent sceneEvent) => Reports.Add(sceneEvent);
        public void PlayCue(string cue) => Cues.Add(cue);
        public int NextRandom(int maxExclusive) => Rng.NextBelow(maxExclusive);
        public void SpawnSun(int value, float worldX, float worldY) { }
        public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale) { }
    }

    /// <summary>
    /// Drives the production ActorSceneBridge (not just the Actor classes): real Spawn/Tick,
    /// ReportActorEvent dispatch, pixel explosion request, ParticleEffectNode tick sync and
    /// the Wall-nut chew cue/particle path through the bridge's ActorTarget.Definition.
    /// </summary>
    private void RunBridgeIntegration(LevelAssets assets, ActorCatalog catalog)
    {
        _ = catalog;
        var layer = new Node2D { Name = "BridgeEntityLayer" };
        AddChild(layer);
        var sceneHost = new ProbeSceneHost { Tick = 5000 };
        var bridge = new ActorSceneBridge(assets);
        Check("bridge: renders visuals (catalog + reanim library) and has no error", bridge.RendersVisuals && bridge.Error is null);
        bridge.Initialize(layer, sceneHost);

        const int row = 2;
        var plantX = (float)BoardGeometry.GridToPixelX(2);
        var rowTop = (float)BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        var cherry = bridge.Spawn(new ActorSpawnRequest("P_03", plantX, rowTop - 3f, row, true, false, string.Empty, Array.Empty<string>()));
        Check("bridge: P_03 spawned with a real handle", cherry.Id != 0);
        Check("bridge: spawn cue reverse_explosion reached IActorSceneHost.PlayCue",
            sceneHost.Cues.SequenceEqual(new[] { "reverse_explosion" }));

        var cx = plantX + 40f;
        var cy = rowTop - 3f + 40f;
        float ZombieY(int r) => (float)BoardGeometry.GridToPixelY(0, r, TerrainKind.Day) - 40f;
        var sameHit = bridge.Spawn(new ActorSpawnRequest("Z_01", cx + 79f, ZombieY(row), row, false, false, string.Empty, Array.Empty<string>()));
        var sameMiss = bridge.Spawn(new ActorSpawnRequest("Z_01", cx + 80f, ZombieY(row), row, false, false, string.Empty, Array.Empty<string>()));
        var upRowHit = bridge.Spawn(new ActorSpawnRequest("Z_01", cx - 160f, ZombieY(row - 1), row - 1, false, false, string.Empty, Array.Empty<string>()));
        var downRowHit = bridge.Spawn(new ActorSpawnRequest("Z_01", cx + 60f, ZombieY(row + 1), row + 1, false, false, string.Empty, Array.Empty<string>()));
        var rowPlus2 = bridge.Spawn(new ActorSpawnRequest("Z_01", cx, ZombieY(row + 2), row + 2, false, false, string.Empty, Array.Empty<string>()));
        var rowMinus2 = bridge.Spawn(new ActorSpawnRequest("Z_01", cx, ZombieY(row - 2), row - 2, false, false, string.Empty, Array.Empty<string>()));

        bool Alive(ActorSceneHandle h) => bridge.SnapshotActors().Any(s => s.Handle == h.Id && s.IsAlive);
        for (var t = 5001; t <= 5099; t++) { sceneHost.Tick = t; bridge.Tick(t); }
        Check("bridge: after 99 ticks CherryBomb is still alive and no zombie is hurt yet",
            Alive(cherry) && Alive(sameHit) && Alive(sameMiss) && Alive(upRowHit) && Alive(downRowHit) &&
            Alive(rowPlus2) && Alive(rowMinus2) && !sceneHost.Reports.Any(r => r.Kind == "explosion"));

        sceneHost.Tick = 5100;
        bridge.Tick(5100);
        Check("bridge: tick 100 pixel explosion kills same-row boundary hit (dx=115 inclusive), row±1 hits",
            !Alive(sameHit) && !Alive(upRowHit) && !Alive(downRowHit));
        Check("bridge: tick 100 explosion leaves same-row miss (dx=116), row+2 and row-2 zombies alive",
            Alive(sameMiss) && Alive(rowPlus2) && Alive(rowMinus2));
        Check("bridge: CherryBomb actor is gone after the detonation tick", !Alive(cherry));
        var explosionReport = sceneHost.Reports.LastOrDefault(r => r.Kind == "explosion");
        Check($"bridge: explosion report carries pixel geometry + hits=3 ({explosionReport.Text})",
            explosionReport.Text is not null && explosionReport.Text.Contains("hits=3") &&
            explosionReport.Text.Contains("r=115") && explosionReport.Text.Contains("rows=±1"));
        Check("bridge: cues cherrybomb + juicy delivered at detonation",
            sceneHost.Cues.Count(c => c == "cherrybomb") == 1 && sceneHost.Cues.Count(c => c == "juicy") == 1);
        var powieNode = layer.GetChildren().OfType<ParticleEffectNode>().LastOrDefault(n => n.State?.Name == "powie");
        Check("bridge: Powie ParticleEffectNode parented under the entity layer and survives the removed CherryBomb actor",
            powieNode is not null && powieNode.GetParent() == layer && GodotObject.IsInstanceValid(powieNode));
        // ActorSceneBridge.Tick removes the handle and QueueFree()s the node on this tick; the
        // node may still be listed until the frame ends (IsQueuedForDeletion), so accept both.
        var leftover = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == cherry.Id);
        Check("bridge: CherryBomb Actor node is removed/queued-for-deletion from the entity layer; Powie node is still valid",
            (leftover is null || leftover.IsQueuedForDeletion()) && powieNode is not null && GodotObject.IsInstanceValid(powieNode));
        if (powieNode?.State is { } powieAfter)
        {
            // Bridge.Tick already syncs ParticleEffectNodes at the end of each tick: the effect
            // spawned at tick 5100 has Updates 0 then; drive more bridge ticks and confirm growth.
            var before = powieAfter.Updates;
            for (var t = 5101; t <= 5110; t++) { sceneHost.Tick = t; bridge.Tick(t); }
            Check($"bridge: SyncTickDrivenLimbParticles advances Powie by one Update per bridge tick ({before} -> {powieAfter.Updates})",
                powieAfter.Updates == before + 10 && powieAfter.Updates == 10 && !powieAfter.Finished);
        }

        // ---- Wall-nut chew feedback through the real bridge (chewed target Definition in ActorTarget)
        const int nutRow = 1;
        var nutX = (float)BoardGeometry.GridToPixelX(1);
        var nutTop = (float)BoardGeometry.GridToPixelY(0, nutRow, TerrainKind.Day);
        var walnut = bridge.Spawn(new ActorSpawnRequest("P_04", nutX, nutTop - 3f, nutRow, true, false, string.Empty, Array.Empty<string>()));
        var eater = bridge.Spawn(new ActorSpawnRequest("Z_01", nutX + 45f, ZombieY(nutRow), nutRow, true, false, string.Empty, Array.Empty<string>()));
        var cuesBefore = sceneHost.Cues.Count(c => c == "chomp_soft");
        // r60 original chew geometry: the Wall-nut at X=120 has FindTarget rect [130,190]; the
        // Z_01 spawned at X=165 has attack rect [185,235] => overlap 5 (<20), so it first walks
        // in (attack starts at X<=150) and only then chews.  The old 140-tick (5111..5250)
        // window was sized for the legacy immediate-chew range and cuts off after the first
        // timed chew (.14).  Run 300 ticks so the real walk + two .14/.68 chew beats complete;
        // wallnut_eat_small lives 200 ticks (particles.json systemDuration=200), so the second
        // and later chew particles are still live nodes with Updates>0 at the end of the loop.
        const int chewTicks = 300;
        for (var t = 5111; t < 5111 + chewTicks; t++) { sceneHost.Tick = t; bridge.Tick(t); }
        var chewNodes = layer.GetChildren().OfType<ParticleEffectNode>().Where(n => n.State?.Name == "wallnut_eat_small").ToList();
        Check($"bridge: chewing a Wall-nut emits chomp_soft (count={sceneHost.Cues.Count(c => c == "chomp_soft") - cuesBefore}) and no plain chomp",
            sceneHost.Cues.Count(c => c == "chomp_soft") - cuesBefore >= 2 && !sceneHost.Cues.Contains("chomp"));
        Check("bridge: chewing a Wall-nut spawns wallnut_eat_small ParticleEffectNodes under the entity layer at ZIndex RowBandZ.Projectile(1)=150",
            chewNodes.Count >= 2 && chewNodes.All(n => n.GetParent() == layer && n.ZIndex == RowBandZ.Projectile(nutRow) && n.State!.Updates > 0));
        var walnutSnap = bridge.SnapshotActors().FirstOrDefault(s => s.Handle == walnut.Id);
        Check($"bridge: Wall-nut is being eaten via the real bridge (health={walnutSnap.Health} < 4000, alive)",
            walnutSnap.IsAlive && walnutSnap.Health < 4000 && walnutSnap.Health > 0);

        // Health-stage override + stage particle through the bridge's ApplyDamageToActor + Tick sync.
        var largeBefore = layer.GetChildren().OfType<ParticleEffectNode>().Count(n => n.State?.Name == "wallnut_eat_large");
        bridge.ApplyDamageToActor(walnut.Id, 1335, DamageKind.Normal); // crosses below max*2/3 -> CRACKED1
        sceneHost.Tick++;
        bridge.Tick(sceneHost.Tick);
        var walnutActor = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == walnut.Id);
        Check("bridge: Wall-nut crossed to CRACKED1 after damage and anim_face override is set",
            walnutActor?.Sprite is { } ws && ws.HasTrackImageOverride("anim_face") &&
            ws.Body!.TrackImageOverrides.TryGetValue("anim_face", out var bridgeSym) && bridgeSym == "IMAGE_REANIM_WALLNUT_CRACKED1");
        var largeAfter = layer.GetChildren().OfType<ParticleEffectNode>().Count(n => n.State?.Name == "wallnut_eat_large");
        Check("bridge: crossing the threshold emitted one wallnut_eat_large node with Updates advancing each tick",
            largeAfter == largeBefore + 1);

        bridge.Clear();
    }

    private List<T> ChildrenOfType<T>() where T : Node =>
        GetChildren().OfType<T>().Where(GodotObject.IsInstanceValid).ToList();

    // ------------------------------------------------------------ r39 potato mine / chomper visuals

    private void RunPotatoMineR39(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var host = new ProbeHost(0x59u) { Tick = 9000 };
        var mine = (PlantActor)Actor.Spawn(ActorId.Parse("P_05"), catalog, library, 220f, 277f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 9601, parent: this);
        host.Actors[mine.Handle] = mine;
        mine.SetProcess(false);
        var sprite = mine.Sprite!;
        var body = sprite.Body!;
        Check("r39 mine spawn: buried body clip anim_idle (1 frame), shadow visible, no glow player yet",
            body.CurrentAnimation?.Name == "anim_idle" && sprite.GetNodeOrNull<ActorShadow>("Shadow") is { Visible: true } &&
            sprite.GetNodeOrNull<ReanimPlayer>("MineGlow") is null && mine.State.State == 0 && mine.State.StateTimer == 1500);

        for (var i = 0; i < 1500; i++) { host.Tick++; mine.Tick(host); }
        Check("r39 mine after 1500 ticks: State 1 rising, body anim_rise at 18fps one-shot, cue dirt_rise, rise particle spawned",
            mine.State.State == 1 && mine.State.StateTimer == 106 &&
            body.CurrentAnimation?.Name == "anim_rise" && MathF.Abs(body.Speed * 12f - 18f) < 0.01f &&
            host.Cues.Count(c => c == "dirt_rise") == 1 &&
            ChildrenOfType<ParticleEffectNode>().Any(n => n.State?.Name == "potato_mine_rise"));
        var riseNode = ChildrenOfType<ParticleEffectNode>().LastOrDefault(n => n.State?.Name == "potato_mine_rise");
        if (riseNode?.State is { } riseState)
        {
            var riseItems = new List<ParticleRenderItem>();
            for (var i = 0; i < 30 && riseState.TotalSpawned == 0; i++) riseState.Step();
            riseState.FillRenderItems(riseItems);
            GD.Print($"R24 RISE fx spawned={riseState.TotalSpawned} items={riseItems.Count} symbols={string.Join(",", riseItems.Select(it => it.ImageSymbol).Distinct())}");
            Check("r39 rise particle emits DIRTSMALL (IMAGE_DIRTSMALL) near (mine.X+40, mine.Y+40)",
                riseState.TotalSpawned > 0 && riseItems.Count > 0 && riseItems.All(it => it.ImageSymbol == "IMAGE_DIRTSMALL"));
        }

        for (var i = 0; i < 105; i++) { host.Tick++; mine.Tick(host); }
        Check("r39 mine still rising at +105 ticks (State 1, timer 1, still anim_rise)", mine.State.State == 1 && mine.State.StateTimer == 1 && body.CurrentAnimation?.Name == "anim_rise");
        host.Tick++; mine.Tick(host);
        var glow = sprite.GetNodeOrNull<ReanimPlayer>("MineGlow");
        Check("r39 mine at +106 ticks: State 2 armed, body anim_armed loop at [12..15]fps",
            mine.State.State == 2 && body.CurrentAnimation?.Name == "anim_armed" &&
            body.Speed * 12f >= 12f - 0.001f && body.Speed * 12f <= 15f + 0.001f);
        Check("r39 mine armed: attached MineGlow player exists (child of Sprite, after Body), anim_glow playing at armed-2 fps, only anim_glow track visible",
            glow is not null && glow.GetIndex() > body.GetIndex() &&
            glow!.CurrentAnimation?.Name == "anim_glow" &&
            MathF.Abs(glow.Speed * 12f - (body.Speed * 12f - 2f)) < 0.01f &&
            glow.GetVisibleTrackNames().Count == 1 && glow.GetVisibleTrackNames()[0] == "anim_glow");
        if (glow is not null && sprite.BodyDefinition is { } glowDef)
        {
            var hiddenNames = glowDef.Tracks.Select(t => t.Name)
                .Where(n => !string.Equals(n, "anim_glow", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Check("r39 MineGlow HiddenTracks covers every non-glow track (distinct names; PotatoMine has duplicate rock track names)",
                glow.HiddenTracks.Count == hiddenNames.Count && hiddenNames.All(n => glow.HiddenTracks.Contains(n)) && !glow.HiddenTracks.Contains("anim_glow"));
        }
        Check("r39 armed overlay equals body anim_light attach delta at base frame 20",
            glow is not null && body.HasTrack("anim_light") &&
            glow.OverlayTransform == body.GetAttachOverlayTransform("anim_light", 20));

        // Same-row zombie at the right edge of the attack rect: target.X - mine.X = +19 → explode.
        var targetDef = catalog.Get("Z_01");
        host.ZombieTarget = new ActorTarget(9801, ActorId.Parse("Z_01"), mine.State.X + 19f, 240f, 2, 270, targetDef);
        var fxBefore = ChildrenOfType<ParticleEffectNode>().Count(n => n.State?.Name == "potato_mine");
        host.Tick++; mine.Tick(host);
        var spec = host.ExplosionSpecs.LastOrDefault();
        Check("r39 mine explosion at +19: ExplosionSpec center=actor+(20,40), radius 60, rowSpan 0, damage 1800, same row & handle",
            host.ExplosionSpecs.Count == 1 && spec.Damage == 1800 && MathF.Abs(spec.CenterX - (mine.State.X + 20f)) < 0.01f &&
            MathF.Abs(spec.CenterY - (mine.State.Y + 40f)) < 0.01f && spec.RadiusPixels == 60f && spec.RowSpan == 0 &&
            spec.Row == mine.State.Row && spec.ActorHandle == mine.Handle);
        Check("r39 mine detonation: cue potato_mine, Explosion event centre, actor hidden/removed same tick",
            host.Cues.Count(c => c == "potato_mine") == 1 && mine.State.RemoveRequested && !sprite.Visible &&
            host.Events.Any(ev => ev.Type == ActorEventType.Explosion && MathF.Abs(ev.X - spec.CenterX) < 0.01f));
        var fxNodes = ChildrenOfType<ParticleEffectNode>().Where(n => n.State?.Name == "potato_mine").ToList();
        Check("r39 mine detonation: PARTICLE_POTATO_MINE node spawned (5 emitters) beside the actor",
            fxNodes.Count == fxBefore + 1 && fxNodes.Last().State!.Definition.Emitters.Count == 5);
    }

    // ------------------------------------------------------------ stage screenshot

    private void BuildStage()
    {
        var assets = new LevelAssets();
        var library = assets.ReanimLibrary!;
        var catalog = ActorCatalog.LoadEmbedded();
        AddChild(new ColorRect { Name = "Background", Color = new Color(0.18f, 0.30f, 0.15f), Size = new Vector2(800, 600), ZIndex = -100 });
        var host = new ProbeHost(0x24u) { Tick = 100 };
        // Cherry fuse frames.
        foreach (var (x, step) in new[] { (70f, 0), (200f, 5), (330f, 10) })
        {
            var cherry = Actor.Spawn(ActorId.Parse("P_03"), catalog, library, x, 110f, 0,
                aiEnabled: true, isPreview: false, host: host, handle: 9300 + step, parent: this);
            cherry.SetProcess(false);
            var body = cherry.Sprite!.Body!;
            body.AutoAdvance = false;
            body.SeekFramePosition(step);
            body.QueueRedraw();
            var fuseLabel = new Label { Text = $"anim_explode f{step}", Position = new Vector2(x - 10, 192), Modulate = Colors.White, ZIndex = 90 };
            fuseLabel.AddThemeFontSizeOverride("font_size", 14);
            AddChild(fuseLabel);
        }
        // Powie at 10 updates (word + clouds).
        var powieState = new ParticleEffectState(ParticleCatalog.Default.Systems["powie"], 590f, 110f, 0xC0FFEEu);
        for (var i = 0; i < 10; i++) powieState.Step();
        // Powie at Update 35 → word + spread clouds (right side).
        var powieLate = new ParticleEffectState(ParticleCatalog.Default.Systems["powie"], 590f, 300f, 0xC0FFEEu);
        for (var i = 0; i < 24; i++) powieLate.Step();
        foreach (var (state, y) in new[] { (powieState, 110f), (powieLate, 300f) })
        {
            var node = new ParticleEffectNode { Name = "StagePowie", ZIndex = 45, ManualStep = true };
            node.Configure(state, library, null, 0, tickDriven: false);
            AddChild(node);
        }
        var powieLabel = new Label { Text = "Powie: updates 10 (top) / 24 (bottom)", Position = new Vector2(470, 398), Modulate = Colors.White, ZIndex = 90 };
        powieLabel.AddThemeFontSizeOverride("font_size", 14);
        AddChild(powieLabel);

        // Wall-nut: pristine, cracked1, cracked2 (same real actors, healed via state).
        foreach (var (x, hp, label) in new[] { (110f, 4000, "Wallnut 4000\nfresh (BODY)"), (250f, 2000, "Wallnut 2000\nCRACKED1 (<2666)"), (400f, 900, "Wallnut 900\nCRACKED2 + blink") })
        {
            var nut = Actor.Spawn(ActorId.Parse("P_04"), catalog, library, x, 330f, 3, aiEnabled: true, isPreview: false,
                host: host, handle: 9400 + (int)x, parent: this);
            if (hp < 4000) ActorSimulation.ApplyDamage(nut.State, 4000 - hp, DamageKind.Normal, host);
            if (hp == 900 && nut is PlantActor blinkNut)
            {
                // Advance the real actor until a data-driven eyelid blink (twice 23..29 / thrice
                // 31..41; the rare 10% twitch is a mouth patch) fires, then step 7 ticks to local
                // frame 1.05 = BLINK2 (fully closed eyes) for the shot.
                var eyelidBlink = false;
                for (var i = 0; i < 9000; i++)
                {
                    host.Tick++;
                    blinkNut.Tick(host);
                    if (blinkNut.BlinkLayer is not null && blinkNut.BlinkState is { } bs && bs.ActiveAnimation != "anim_blink_twitch")
                    {
                        eyelidBlink = true;
                        break;
                    }
                }
                if (eyelidBlink)
                {
                    for (var i = 0; i < 7 && blinkNut.BlinkLayer is not null; i++)
                    {
                        host.Tick++;
                        blinkNut.Tick(host);
                    }
                }
                GD.Print($"R24 STAGE blink x={x} eyelidBlink={eyelidBlink} layer={(blinkNut.BlinkLayer is not null)} anim={blinkNut.BlinkState?.ActiveAnimation} active={blinkNut.BlinkState?.Active} elapsed={blinkNut.BlinkState?.ActiveElapsedTicks} cursor={blinkNut.BlinkLayer?.Cursor} tracks={(blinkNut.BlinkLayer is null ? "-" : string.Join(",", blinkNut.BlinkLayer.GetVisibleTrackNames()))}");
            }
            nut.SetProcess(false);
            nut.SyncVisualFrame();
            var body = nut.Sprite!.Body!;
            body.AutoAdvance = false;
            body.SeekFramePosition(8f);
            nut.SyncVisualFrame();
            body.QueueRedraw();
            nut.Sprite.QueueRedraw();
            var nutLabel = new Label { Text = label, Position = new Vector2(x - 52, 455), Modulate = Colors.White, ZIndex = 90 };
            nutLabel.AddThemeFontSizeOverride("font_size", 13);
            AddChild(nutLabel);
        }
        // One wallnut_eat_large particle at each cracked nut (real system, 12 updates).
        foreach (var x in new[] { 250f, 400f })
        {
            var state = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_large"], x + 40f - 70f, 330f + 10f, x == 250f ? 0xBEEF1u : 0xBEEF2u);
            for (var i = 0; i < 14; i++) state.Step();
            var node = new ParticleEffectNode { Name = "StageLarge", ZIndex = 3 * 10 + 4, ManualStep = true };
            node.Configure(state, library, null, 0, tickDriven: false);
            AddChild(node);
        }
        // Small chew particle near a mouth point.
        var smallState = new ParticleEffectState(ParticleCatalog.Default.Systems["wallnut_eat_small"], 565f, 420f, 0x5EEDu);
        for (var i = 0; i < 12; i++) smallState.Step();
        var smallNode = new ParticleEffectNode { Name = "StageSmall", ZIndex = 44, ManualStep = true };
        smallNode.Configure(smallState, library, null, 0, tickDriven: false);
        AddChild(smallNode);
        var particleLabel = new Label { Text = "WALLNUT_EAT_LARGE (stage change)\nWALLNUT_EAT_SMALL (chew beat, right)", Position = new Vector2(500, 500), Modulate = Colors.White, ZIndex = 90 };
        particleLabel.AddThemeFontSizeOverride("font_size", 14);
        AddChild(particleLabel);
    }

    private async Task CaptureStageAsync()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image is null) { GD.PrintErr("R24 SHOT FAILED null image"); GetTree().Quit(4); return; }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = System.IO.Path.IsPathRooted(_shot) ? _shot : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), _shot));
        var dir = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        var error = image.SavePng(absolute);
        GD.Print($"R24 SHOT {absolute} error={error}");
        GetTree().Quit(error == Error.Ok ? 0 : 5);
    }

    private void Check(string label, bool condition)
    {
        _checks++;
        if (!condition) { _failures++; GD.PrintErr("R24 CHECK FAIL " + label); }
        else GD.Print("R24 CHECK PASS " + label);
    }
}
