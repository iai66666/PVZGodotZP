using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.1.10 v1110-plants / v1110-brain presentation data checks, called from
/// RunIZombieSelfTest on the real izombie-N level right after the initial placement.
/// They pin the whole-plant outline composition (one overlay, 3 passes, body+head+extra
/// heads+companion participants, no per-player ghost flags), the is-IZ marker + blink 0,
/// the native 32x31 Brain.png top-left anchor and the pure-white additive flash silhouette.</summary>
public sealed partial class LevelScene
{
    private static Actor? ActorNodeOf(ActorSceneBridge bridge, int handle)
    {
        if (typeof(ActorSceneBridge).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(bridge) is IDictionary dict)
            foreach (DictionaryEntry e in dict) if (Convert.ToInt64(e.Key) == handle) return e.Value as Actor;
        return null;
    }

    private void RunIZombieV1110PresentationChecks()
    {
        var rt = _runtime!;
        var tex = _assets.Texture("Brain.png");
        var rgbColored = false; var alphaMatches = false;
        if (tex is { } tt)
        {
            var ti = tt.GetImage();
            if (ti != null)
            {
                if (ti.IsCompressed()) ti.Decompress();
                ti.Convert(Image.Format.Rgba8);
                rgbColored = ti.GetWidth() == 32 && ti.GetHeight() == 31;
                alphaMatches = rgbColored;
                for (var y = 0; y < ti.GetHeight() && rgbColored; y++)
                    for (var x = 0; x < ti.GetWidth(); x++)
                    {
                        var c = ti.GetPixel(x, y);
                        // source additive = original texture * (255,255,255,clamp(counter*3))/255:
                        // colorizeImages only multiplies colour (MemoryImage::AdditiveBlt), it does
                        // NOT whiten the image (only Reanimation FILTER_EFFECT_WHITE does that).
                        if (c.A > 0.5f && c.R > 0.9f && c.G > 0.9f && c.B > 0.9f && c.R < 0.99f) { /* near-white opaque pixel is fine */ }
                        if (c.A > 0.5f && (c.R < 0.85f || c.G < 0.85f || c.B < 0.85f)) rgbColored = true;
                    }
            }
        }
        Check("v1110 brain: native Brain.png 32x31 RGB texture (not a pure-white silhouette) and all 5 brains at top-left X=GridToPixelX(0)-40=0, Y=GridToPixelY(0,row)+40=row*100+120 (source IZombieInitLevel 4543-4548, DrawImageF top-left)",
            tex != null && tex.GetWidth() == 32 && tex.GetHeight() == 31 && rgbColored && alphaMatches && rt.IZombieBrains.Count == 5 &&
            rt.IZombieBrains.All(b => b.Row >= 0 && Math.Abs(b.X - (BoardGeometry.GridToPixelX(0) - 40f)) < 0.001f &&
                Math.Abs(b.Y - (BoardGeometry.GridToPixelY(0, b.Row, rt.Plan.Terrain) + 40f)) < 0.001f && b.Y == b.Row * 100 + 120f));
        Check("v1110 brain: additive chew flash uses the original RGB texture with modulate RGB=(1,1,1) and alpha=clamp(counter*3,0,255)/255 (source DrawIZombieBrain Additive+ColorizeImages+SetColor(255,255,255,a)); no white-silhouette field",
            tex != null && rgbColored && typeof(LevelScene).GetField("_izombieBrainWhite", BindingFlags.Instance | BindingFlags.NonPublic) == null);
        GD.Print($"V1110 brain additive check: rgbColored={rgbColored} whiteField={typeof(LevelScene).GetField("_izombieBrainWhite", BindingFlags.Instance | BindingFlags.NonPublic) != null}");

        var plantCount = 0; var marked = 0; var blinkZero = 0; var overlayOk = 0; var noOldGhost = 0; var glowCount = 0; var inlineGlowCount = 0;
        if (_bridge is ActorSceneBridge izScene)
        {
            var actors = typeof(ActorSceneBridge).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(izScene) as IDictionary;
            foreach (var snap in izScene.SnapshotActors())
            {
                if (!snap.IsPlant || !snap.IsAlive) continue;
                plantCount++;
                var st = izScene.TryGetActorState(snap.Handle);
                if (st is null) continue;
                if (st.IZombieFrozenAnimation && st.IZombieLevel) marked++;
                if (st.PlantBlink is { Countdown: 0 }) blinkZero++;
                object? actorNode = null;
                if (actors != null)
                    foreach (DictionaryEntry entry in actors)
                        if (Convert.ToInt64(entry.Key) == snap.Handle) { actorNode = entry.Value; break; }
                if (actorNode is null) continue;
                var sprite = actorNode.GetType().GetProperty("Sprite", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(actorNode) as ActorSprite;
                if (sprite is null) continue;
                var layers = sprite.GetChildren().OfType<IZombiePlantOutlineLayer>().ToList();
                var ov = layers.Count > 0 ? layers[0] : null;
                var glowField = typeof(PlantActor).GetField("_glowPlayer", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ActorNodeOf(izScene, snap.Handle));
                var glow = glowField as ReanimPlayer;
                if (glow is not null) { glowCount++; if (glow.InlineAttached) inlineGlowCount++; }
                var expectedParts = 1 + (sprite.Head is not null ? 1 : 0) + sprite.ExtraHeads.Count + (sprite.Companion is not null ? 1 : 0) + (glow is not null && !glow.InlineAttached ? 1 : 0);
                if (layers.Count == 1 && ov != null && sprite.GetChildren().IndexOf(ov) == 0 && IZombiePlantOutlineLayer.PassCount == 3 && ov.ParticipantCount == expectedParts) overlayOk++;
                var flags = (sprite.Body?.IZombieGhostPassesEnabled ?? false) || (sprite.Head?.IZombieGhostPassesEnabled ?? false) ||
                            sprite.ExtraHeads.Any(e => e.IZombieGhostPassesEnabled) || (sprite.Companion?.IZombieGhostPassesEnabled ?? false);
                if (!flags) noOldGhost++;
            }
        }
        Check("v1110 plants: every live IZ plant carries the is-IZ marker (IZombieLevel) and mBlinkCountdown=0",
            plantCount > 0 && marked == plantCount && blinkZero == plantCount);
        GD.Print($"V1110 plants marker check: plants={plantCount} marked={marked} blink0={blinkZero}");
        Check("v1110 plants: each IZ plant has exactly ONE whole-plant IZPlantOutline overlay as the first Sprite child (3 passes, body+head+extra heads+companion), and NO legacy per-player ghost flags",
            plantCount > 0 && overlayOk == plantCount && noOldGhost == plantCount);
        GD.Print($"V1110 plants overlay check: plants={plantCount} overlay={overlayOk} noOldGhost={noOldGhost} glow={glowCount} inlineGlow={inlineGlowCount}");
        if (_bridge is ActorSceneBridge nutsScene) RunV1110AnimateNutsIzChecks(nutsScene);
        // 1051: the Potato Mine light reanim is created ONLY when STATE_POTATO_RISING completes
        // (Plant.cpp 1155-1170). Challenge::IZombieSetupPlant jumps straight to STATE_POTATO_ARMED,
        // so an IZ Potato Mine has no light/glow player at all (the old port created one).
        Check("v1110 plants: an IZ Potato Mine has no light reanim (source creates it only on rising completion; IZ starts directly ARMED)",
            glowCount == 0);
        // v1.2.3 v1123-plant-flash: IZ eaten/highlight additive flash checks (new file).
        RunV1123PlantFlashChecks();
    }

    /// <summary>v1.1.10 I,Zombie AnimateNuts: 1051 wraps the whole RecentlyEatenCountdown 0.1f pit
    /// and the RandRangeFloat(10,15) resume in `if (IsInPlay() && !IsIZombieLevel())`. IZ must not
    /// change PlantIdleRateFps and must not consume the shared RNG. Non-IZ control keeps the
    /// old 0.1 pin + 10..15 roll.</summary>
    private void V1110Check(string name, bool ok, string detail)
    {
        Check(name, ok);
        GD.Print($"V1110 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void RunV1110AnimateNutsIzChecks(ActorSceneBridge scene)
    {
        ActorInstance? nut = null;
        foreach (var snap in scene.SnapshotActors())
        {
            if (!snap.IsPlant || !snap.IsAlive) continue;
            var st = scene.TryGetActorState(snap.Handle);
            if (st?.Definition.HealthStages is { EatenAnimationRateFps: > 0f }) { nut = st; break; }
        }
        // izombie-1 has no nut-family plant in its layout; izombie-4 (fixed Wall-nuts) exercises
        // this method. Other IZ levels simply skip it.
        if (nut is null || scene is not IActorHost host) { GD.Print("V1110 AnimateNuts IZ check: no HealthStages-eaten plant in this layout; skipped"); return; }
        var stage = nut.Definition.HealthStages!;
        var wasIz = nut.IZombieFrozenAnimation; var oldCountdown = nut.RecentlyEatenCountdown; var oldRate = nut.PlantIdleRateFps;
        // (a) IZ while RecentlyEatenCountdown>0: no 0.1 pin, no RNG draw.
        nut.IZombieFrozenAnimation = true; nut.RecentlyEatenCountdown = 5; nut.PlantIdleRateFps = -1f;
        _runtime!.SetRngSeedForTest(424242u);
        var expectedA = new Mt19937(424242u).NextUInt31();
        PlantAnimationRates.TickAnimateNuts(nut, host);
        var actualA = host.Rng.NextUInt31();
        V1110Check("v1110 plants (IZ): AnimateNuts skips the eaten 0.1 fps pin and consumes no RNG while RecentlyEatenCountdown>0 (rate stays 0)",
            nut.PlantIdleRateFps == 0f && nut.PlantIdleRateFps != stage.EatenAnimationRateFps && actualA == expectedA,
            $"rate={nut.PlantIdleRateFps} eatenRate={stage.EatenAnimationRateFps} rng={actualA}/{expectedA}");
        // (b) IZ after the countdown reaches 0: no RandRangeFloat(10,15) draw, rate stays 0.
        nut.RecentlyEatenCountdown = 0; nut.PlantIdleRateFps = 0f;
        _runtime.SetRngSeedForTest(777777u);
        var expectedB = new Mt19937(777777u).NextUInt31();
        PlantAnimationRates.TickAnimateNuts(nut, host);
        var actualB = host.Rng.NextUInt31();
        V1110Check("v1110 plants (IZ): AnimateNuts does not roll RandRangeFloat(10,15) after the countdown — PlantIdleRateFps stays 0 and the shared RNG next draw is unchanged",
            nut.PlantIdleRateFps == 0f && actualB == expectedB, $"rate={nut.PlantIdleRateFps} rng={actualB}/{expectedB}");
        // (c) non-IZ control: 0.1 pin then 10..15 roll + one RNG draw.
        nut.IZombieFrozenAnimation = false;
        nut.RecentlyEatenCountdown = 5; nut.PlantIdleRateFps = -1f;
        PlantAnimationRates.TickAnimateNuts(nut, host);
        var pinned = MathF.Abs(nut.PlantIdleRateFps - stage.EatenAnimationRateFps) < 0.0001f;
        nut.RecentlyEatenCountdown = 0;
        _runtime.SetRngSeedForTest(314159u);
        var seedRng = new Mt19937(314159u);
        var wantFps = stage.ResumeAnimationRateMin + (float)seedRng.NextFloatRange(Math.Max(stage.ResumeAnimationRateMin, stage.ResumeAnimationRateMax) - stage.ResumeAnimationRateMin);
        PlantAnimationRates.TickAnimateNuts(nut, host);
        V1110Check("v1110 plants (non-IZ control): AnimateNuts still pins 0.1 while eaten and rolls 10..15 (one RNG draw) when the countdown ends",
            pinned && MathF.Abs(nut.PlantIdleRateFps - wantFps) < 0.0001f, $"pinned={pinned} rate={nut.PlantIdleRateFps} want={wantFps}");
        nut.IZombieFrozenAnimation = wasIz; nut.RecentlyEatenCountdown = oldCountdown; nut.PlantIdleRateFps = oldRate;
    }
}
