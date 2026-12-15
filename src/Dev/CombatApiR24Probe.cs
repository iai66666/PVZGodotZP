using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r24 combat API probe through the real ActorSceneBridge: helmet-only conehead nut900
/// (370 absorbed, 530 discarded, body270 alive; helmet drop visual; fallback1800 kills),
/// shield flags, generic ApplyAreaDamage 90px/row±1 (explode-o-nut shape), and the existing
/// pixel ExplosionRequest/CherryBomb wrapper still reporting hits and killing by geometry.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --quit-after 3000 --path . res://src/Dev/CombatApiR24Probe.tscn
/// </summary>
public partial class CombatApiR24Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "COMBATR24 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        var layer = new Node2D { Name = "CombatEntityLayer" };
        AddChild(layer);
        try
        {
            var assets = new LevelAssets();
            var catalog = ActorCatalog.LoadEmbedded();
            var host = new ProbeSceneHost { Tick = 1000 };
            var bridge = new ActorSceneBridge(assets);
            Check("bridge renders visuals and catalog loaded", bridge.RendersVisuals && bridge.Error is null, bridge.Error ?? "");
            bridge.Initialize(layer, host);
            RunChecks(bridge, host, catalog, layer);
            bridge.Clear();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("COMBATR24 EXCEPTION " + ex);
        }
        GD.Print("COMBATR24 SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static ActorSnapshot Snap(IActorCombatBridge bridge, int handle) =>
        bridge.SnapshotActors().FirstOrDefault(s => s.Handle == handle);

    private void RunChecks(ActorSceneBridge bridge, ProbeSceneHost host, ActorCatalog catalog, Node2D layer)
    {
        IActorCombatBridge combat = bridge;
        float RowTop(int row) => (float)BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        float ZombieY(int row) => RowTop(row) - 40f;
        ActorSceneHandle SpawnZombie(string id, float x, int row, bool ai = false) =>
            bridge.Spawn(new ActorSpawnRequest(id, x, ZombieY(row), row, ai, false, string.Empty, Array.Empty<string>()));
        void TickOnce() { host.Tick++; bridge.Tick(host.Tick); }

        // ---------- 1. helmet-only conehead red nut (900) / body stays alive ----------
        var cone = SpawnZombie("Z_02", 620f, 2);
        var cone0 = Snap(combat, cone.Id);
        Check("snapshot exposes live armor fields: Z_02 helmet=370/max370 shield=0/body270",
            cone0.HelmetHealth == 370 && cone0.HelmetMaxHealth == 370 && cone0.HasHelmet && !cone0.HasShield &&
            cone0.ShieldMaxHealth == 0 && cone0.Health == 270 && cone0.IsAlive, $"helm={cone0.HelmetHealth}/{cone0.HelmetMaxHealth} shield={cone0.ShieldHealth} body={cone0.Health}");
        var absorbed = combat.ApplyHelmetOnlyDamage(cone.Id, 900);
        var cone1 = Snap(combat, cone.Id);
        Check("bridge ApplyHelmetOnlyDamage(cone,900) returns 370 and leaves body270/alive/helmet0 (overflow discarded)",
            absorbed == 370 && cone1.HelmetHealth == 0 && cone1.Health == 270 && cone1.IsAlive && cone1.HasHelmet == false &&
            !host.Reports.Any(r => r.Kind == "Died" && r.ActorId == cone.Id),
            $"absorbed={absorbed} helmet={cone1.HelmetHealth} body={cone1.Health} alive={cone1.IsAlive}");
        Check("bridge second helmet-only hit with zero helmet returns 0 and does not hurt body270",
            combat.ApplyHelmetOnlyDamage(cone.Id, 900) == 0 && Snap(combat, cone.Id).Health == 270 && Snap(combat, cone.Id).IsAlive);
        TickOnce();
        var coneActor = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == cone.Id);
        Check("armor presentation reacts to helmet-only zero: anim_cone hidden, anim_hair restored on cone Actor",
            coneActor?.Sprite?.Body is { } coneBody && coneBody.HiddenTracks.Contains("anim_cone") &&
            !coneBody.HiddenTracks.Contains("anim_hair") && coneBody.IsTrackVisibleNow("anim_hair"),
            coneActor?.Sprite?.Body is { } cb ? "hidden=" + string.Join(",", cb.HiddenTracks) : "actor missing");
        Check("bridge falling back to ApplyDamageToActor(cone,1800,Normal) now kills the 270 body",
            combat.ApplyDamageToActor(cone.Id, 1800, DamageKind.Normal) && !Snap(combat, cone.Id).IsAlive && Snap(combat, cone.Id).Health == 0);

        // ---------- 2. flags overload: generic shield rules remain available ----------
        var door = SpawnZombie("Z_07", 650f, 1);
        var doorSnap = Snap(combat, door.Id);
        Check("Z_07 snapshot has shield1100 no helmet body270", doorSnap.ShieldHealth == 1100 && doorSnap.HasShield && !doorSnap.HasHelmet && doorSnap.Health == 270);
        Check("ApplyDamageToActor(..., flags.BypassShield) skips shield: shield1100 body170",
            !combat.ApplyDamageToActor(door.Id, 100, DamageKind.Normal, DamageFlags.BypassShield) &&
            Snap(combat, door.Id).ShieldHealth == 1100 && Snap(combat, door.Id).Health == 170);
        var door2 = SpawnZombie("Z_07", 660f, 3);
        Check("ApplyDamageToActor(..., flags.HitsShieldAndBody): shield1000 and body170 both take full100",
            !combat.ApplyDamageToActor(door2.Id, 100, DamageKind.Normal, DamageFlags.HitsShieldAndBody) &&
            Snap(combat, door2.Id).ShieldHealth == 1000 && Snap(combat, door2.Id).Health == 170);
        var bucket = SpawnZombie("Z_03", 680f, 0);
        Check("ApplyDamageToActor(bucket,900,Explosion,flags.HelmetOnly) = false, helmet200/body270/alive",
            !combat.ApplyDamageToActor(bucket.Id, 900, DamageKind.Explosion, DamageFlags.HelmetOnly) &&
            Snap(combat, bucket.Id).HelmetHealth == 200 && Snap(combat, bucket.Id).Health == 270 && Snap(combat, bucket.Id).IsAlive);

        // ---------- 3. generic ApplyAreaDamage: 90px inclusive circle vs body rect, row±1 ----------
        const float cx = 380f;
        var top2 = RowTop(2);
        var centerX = cx;
        var centerY = top2 + 60f; // inside row2 body rectangle top..top+115
        // same row: body right = zombieX+78. x=cx-168 -> nearest x=cx-90 (inclusive); x=cx-169 -> dx=91 miss.
        var sameHit = SpawnZombie("Z_01", centerX - 168f, 2);
        var sameMiss = SpawnZombie("Z_01", centerX - 169f, 2);
        var row1Hit = SpawnZombie("Z_01", centerX - 50f, 1);
        var row3Hit = SpawnZombie("Z_01", centerX - 50f, 3);
        var row0Miss = SpawnZombie("Z_01", centerX - 50f, 0);
        var row4Miss = SpawnZombie("Z_01", centerX - 50f, 4);
        var explosionsBefore = host.Reports.Count(r => r.Kind == "explosion");
        var hits = combat.ApplyAreaDamage(new AreaDamageSpec(centerX, centerY, 90f, 2, 1, 1800));
        Check("ApplyAreaDamage(90px,row±1,1800): hits=3 exactly sameHit + row1 + row3, pure damage emits no explosion report",
            hits == 3 && host.Reports.Count(r => r.Kind == "explosion") == explosionsBefore,
            $"hits={hits} reports={host.Reports.Count(r => r.Kind == "explosion")}");
        Check("ApplyAreaDamage kills same-row inclusive90 + row±1 hits, leaves 91px miss and row±2 alive",
            !Snap(combat, sameHit.Id).IsAlive && !Snap(combat, row1Hit.Id).IsAlive && !Snap(combat, row3Hit.Id).IsAlive &&
            Snap(combat, sameMiss.Id).IsAlive && Snap(combat, row0Miss.Id).IsAlive && Snap(combat, row4Miss.Id).IsAlive &&
            Snap(combat, sameMiss.Id).Health == 270 && Snap(combat, row0Miss.Id).Health == 270 && Snap(combat, row4Miss.Id).Health == 270);
        Check("ApplyAreaDamage(0 damage) is a no-op returning 0",
            combat.ApplyAreaDamage(new AreaDamageSpec(centerX, centerY, 90f, 2, 1, 0)) == 0 && Snap(combat, sameMiss.Id).IsAlive);

        // ---------- 4. legacy ExplosionRequest(in ExplosionSpec) routes through the same implementation ----------
        var ex = 430f; // isolated from the still-alive shield test targets above
        var exCenterY = RowTop(2) + 60f;
        var legacyHit = SpawnZombie("Z_01", ex - 100f, 2);
        var legacySameHit2 = SpawnZombie("Z_01", ex, 2);
        var legacyNeighbour = SpawnZombie("Z_01", ex, 1);
        var legacyMiss = SpawnZombie("Z_01", ex + 180f, 2);
        var legacyFarRow = SpawnZombie("Z_01", ex, 4);
        var source = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == legacyHit.Id)?.State;
        Check("legacy explosion has a source state for the in ExplosionSpec overload", source is not null);
        if (source is not null)
        {
            var before = host.Reports.Count(r => r.Kind == "explosion");
            bridge.ExplosionRequest(source, new ExplosionSpec(987654, 1800, ex, exCenterY, 90f, 1, 2));
            var report = host.Reports.LastOrDefault(r => r.Kind == "explosion");
            Check("legacy pixel ExplosionRequest(90px,row±1): source report r=90 rows=±1 hits=3, kills 2 same-row + neighbor",
                host.Reports.Count(r => r.Kind == "explosion") == before + 1 && report.ActorId == 987654 &&
                report.Text is not null && report.Text.Contains("r=90") && report.Text.Contains("rows=±1") && report.Text.Contains("hits=3") &&
                !Snap(combat, legacyHit.Id).IsAlive && !Snap(combat, legacySameHit2.Id).IsAlive && !Snap(combat, legacyNeighbour.Id).IsAlive && Snap(combat, legacyMiss.Id).IsAlive && Snap(combat, legacyFarRow.Id).IsAlive,
                report.Text ?? "<no report>");
        }
    }

    private sealed class ProbeSceneHost : IActorSceneHost
    {
        public int Tick { get; set; }
        public BoardLayout Layout => new(TerrainKind.Day, 5);
        public Mt19937 Rng { get; } = new(0x247u);
        public List<ActorSceneEvent> Reports { get; } = new();
        public List<string> Cues { get; } = new();
        public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;
        public void SpawnProjectile(ActorProjectileRequest request) { }
        public void Report(ActorSceneEvent sceneEvent) => Reports.Add(sceneEvent);
        public void PlayCue(string cue) => Cues.Add(cue);
        public int NextRandom(int maxExclusive) => Rng.NextBelow(maxExclusive);
        public void SpawnSun(int value, float worldX, float worldY) { }
        public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale) { }
    }
}
