using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r39 generic explosion FX helper for NON-ACTOR explosion sources (Wall-nut Bowling
/// Explode-o-nut / future items). Actor-owned explosions (CherryBomb, PotatoMine) keep using
/// their existing component → Actor.OnActorEvent paths. This helper is level-agnostic:
///   var hits = combat.ApplyAreaDamage(new AreaDamageSpec(cx, cy, 90f, row, 1, 1800));
///   if (hits &gt; 0 or always) ExplosionFx.SpawnPowie(entityLayer, cx, cy, library, host, seed);
///   audio.PlayCue("bowlingimpact2"); audio.PlayCue("cherrybomb");
/// where (cx,cy) is the explosion centre (original Wall-nut Bowling: the bowling nut's centre),
/// seed is any deterministic per-explosion uint. The node is parented to entityLayer (the same
/// layer ActorSceneBridge syncs from IActorHost.Tick) and outlives nothing else — remove it
/// after State.Finished, or let LevelScene clear the layer on level exit.
/// </summary>
public static class ExplosionFx
{
    /// <summary>R16-V01/M01: source Plant.cpp:2413 EXPLODE_O_NUT Powie uses RENDER_LAYER_TOP 400000.
    /// Keep the source absolute layer here and resolve through Actor.ParticleCanvasZ at spawn
    /// (→LevelLayerZ.TopParticle591 with ZAsRelative=false), never a stale relative 45.</summary>
    public const int PowieZIndex = 400000;

    /// <summary>Spawns the original PARTICLE_POWIE (particles.json "powie", 3 emitters) at the
    /// given world-space centre. Returns null when the catalog has no powie system.</summary>
    public static ParticleEffectNode? SpawnPowie(Node2D parent, float worldX, float worldY,
        ReanimAssetLibrary? library, IActorHost host, uint seed, int zIndex = PowieZIndex)
    {
        if (parent is null || host is null || !ParticleCatalog.TryGet("powie", out var definition))
            return null;
        var state = new ParticleEffectState(definition, worldX, worldY, seed);
        var node = new ParticleEffectNode
        {
            Name = "ParticleEffect_powie",
            ZIndex = Actor.ParticleCanvasZ(zIndex),
            ZAsRelative = !Actor.IsTopCanvasParticleZ(zIndex),
        };
        node.Configure(state, library, host, host.Tick);
        parent.AddChild(node);
        node.Position = Vector2.Zero; // state coordinates are already in parent/entity world space
        return node;
    }
}
