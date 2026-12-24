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
/// r40 ash-death visual probe (real ActorSceneBridge + Godot nodes, no level ids):
///  - Zombie_charred reanim json + 16 new PNGs all load, fps 15, 43 frames, anim_crumble;
///  - generic ApplyAreaDamage(1800, Explosion, Flags.Burn) on Z_01/Z_02/Z_03/Z_07:
///    body &lt; 1800 -> ash death, armor untouched, original actor hidden (never anim_death),
///    sibling AshCorpseNode (rate 0.9..1.1, position State+visualRootOffset(15,-8)+burn(7,-2)
///    = mPos+(22,-10), z = RowBandZ.ZombieBody(row), parent = layer);
///  - corpse timeline is tick-driven at 100 Hz: exact mAnimTime float32 accumulation and
///    removal on the TotalTicks tick; render FPS cannot change it (AutoAdvance=false);
///  - Gargantuar 3000 and Redeye 6000 survive 1800 (1200 / 4200) with no ash corpse;
///  - P_03 CherryBomb 100-tick fuse → burn ExplosionSpec → 3 nearby zombies ash-killed,
///    powie spawned, cherrybomb/juicy cues, far zombie untouched;
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --quit-after 6000 --path . res://src/Dev/AshR40Probe.tscn
/// </summary>
public partial class AshR40Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "ASHR40 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        var layer = new Node2D { Name = "AshEntityLayer" };
        AddChild(layer);
        try
        {
            var assets = new LevelAssets();
            var catalog = ActorCatalog.LoadEmbedded();
            var host = new ProbeSceneHost { Tick = 5000 };
            var bridge = new ActorSceneBridge(assets);
            Check("bridge renders visuals and catalog loaded", bridge.RendersVisuals && bridge.Error is null, bridge.Error ?? "");
            bridge.Initialize(layer, host);
            CheckCharredAssets(assets);
            CheckBurnAreaAndCorpseTimeline(bridge, host, layer);
            CheckGargantuarSurvives(bridge, host, layer);
            CheckCherryBombIntegration(bridge, host, layer);
            bridge.Clear();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("ASHR40 EXCEPTION " + ex);
        }
        GD.Print("ASHR40 SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void CheckCharredAssets(LevelAssets assets)
    {
        var library = assets.ReanimLibrary;
        Check("reanim library available", library is not null);
        var definition = library!.LoadDefinition("Zombie_charred");
        Check("Zombie_charred: fps=15 timeline=43 anim_crumble=43 frames",
            MathF.Abs(definition.Fps - 15f) < 0.0001f && definition.TimelineFrames == 43 &&
            definition.FindAnimation("anim_crumble") is { StartFrame: 0, EndFrame: 42, FrameCount: 43 },
            $"fps={definition.Fps} timeline={definition.TimelineFrames} anims={definition.Animations.Count}");
        var missingText = string.Join(',', definition.MissingImageSymbols);
        Check("Zombie_charred: 17 image symbols resolved, 0 missing (16 new png + existing Zombie_hair.png)",
            definition.ImageFiles.Count == 17 && definition.MissingImageSymbols.Count == 0,
            $"images={definition.ImageFiles.Count} missing={definition.MissingImageSymbols.Count}: {missingText}");
        var smoke = definition.GetTexture("IMAGE_REANIM_ZOMBIE_CHARRED1");
        var pile = definition.GetTexture("IMAGE_REANIM_ZOMBIE_CHARRED_PILE1");
        var eyes = definition.GetTexture("IMAGE_REANIM_ZOMBIE_CHARRED_EYES2");
        Check("Zombie_charred textures loaded with non-zero size",
            smoke is not null && smoke.Texture.GetWidth() > 0 && pile is not null && pile.Texture.GetWidth() > 0 &&
            eyes is not null && eyes.Texture.GetWidth() > 0,
            $"charred1={smoke?.Texture.GetWidth()}x{smoke?.Texture.GetHeight()} pile1={pile?.Texture.GetWidth()}x{pile?.Texture.GetHeight()}");
        Check("Zombie_charred.json is discoverable under startup_slice/reanim/json",
            library.FindDefinitionFile("Zombie_charred") is { Length: > 0 } path && path.Replace('\\', '/').EndsWith("reanim/json/Zombie_charred.json"),
            library.FindDefinitionFile("Zombie_charred") ?? "<missing>");
    }

    private void CheckBurnAreaAndCorpseTimeline(ActorSceneBridge bridge, ProbeSceneHost host, Node2D layer)
    {
        IActorCombatBridge combat = bridge;
        float RowTop(int row) => (float)BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        float ZombieY(int row) => RowTop(row) - 40f;
        ActorSceneHandle SpawnZombie(string id, float x, int row) =>
            bridge.Spawn(new ActorSpawnRequest(id, x, ZombieY(row), row, false, false, string.Empty, Array.Empty<string>()));
        void TickOnce() { host.Tick++; bridge.Tick(host.Tick); }
        Actor? FindActor(int handle) => layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == handle);
        List<AshCorpseNode> ActiveCorpses() => layer.GetChildren().OfType<AshCorpseNode>()
            .Where(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion()).ToList();

        var z01 = SpawnZombie("Z_01", 520f, 2);
        var z02 = SpawnZombie("Z_02", 570f, 2);
        var z03 = SpawnZombie("Z_03", 620f, 2);
        var z07 = SpawnZombie("Z_07", 670f, 2);
        var handles = new[] { z01.Id, z02.Id, z03.Id, z07.Id };
        var actors = handles.Select(FindActor).ToArray();
        Check("4 zombies spawned through bridge (actor nodes bound for all)", actors.All(a => a is not null));
        var pre = combat.SnapshotActors().Where(s => handles.Contains(s.Handle)).ToDictionary(s => s.Handle);
        Check("pre-burn armor: Z_02 helm370 Z_03 helm1100 Z_07 shield1100 body270",
            pre[z02.Id].HelmetMaxHealth == 370 && pre[z03.Id].HelmetMaxHealth == 1100 && pre[z07.Id].ShieldMaxHealth == 1100 &&
            pre.Values.All(s => s.Health == 270 && s.IsAlive));

        var reportsBefore = host.Reports.Count;
        var killTick = host.Tick;
        var hits = combat.ApplyAreaDamage(new AreaDamageSpec(600f, RowTop(2) + 60f, 300f, 2, 0, 1800,
            DamageKind.Explosion, DamageFlags.Burn));
        Check("ApplyAreaDamage(1800, Explosion, Flags.Burn): hits=4 all below-1800 bodies", hits == 4, $"hits={hits}");
        Check("after ApplyAreaDamage the dead handles are still snapshotted as dead (IsAlive=false, Health=0)",
            combat.SnapshotActors().Where(s => handles.Contains(s.Handle)).All(s => !s.IsAlive && s.Health == 0));
        for (var i = 0; i < actors.Length; i++)
        {
            var a = actors[i]!;
            Check($"{a.ActorId.Value}: ash death selected (AshDeathStarted, health0, no DeathStarted, armor untouched)",
                a.State.AshDeathStarted && !a.State.DeathStarted && a.State.Health == 0 && !a.State.IsAlive &&
                a.State.RemoveRequested && a.State.Phase == ActorPhase.Dead && Math.Clamp(a.State.AshRateFactor, 0.9f, 1.1f) == a.State.AshRateFactor,
                $"ash={a.State.AshDeathStarted} death={a.State.DeathStarted} hp={a.State.Health} rate={a.State.AshRateFactor:F4}");
        }
        Check("cone/bucket helmet + door shield health were not read or reduced by the charred branch",
            actors[1]!.State.HelmetHealth == 370 && actors[2]!.State.HelmetHealth == 1100 && actors[3]!.State.ShieldHealth == 1100);
        var addedReports = host.Reports.Skip(reportsBefore).ToList();
        var ashReports = addedReports.Where(r => r.Kind == "AshDeath").ToList();
        var diedReports = addedReports.Count(r => r.Kind == "Died" && handles.Contains(r.ActorId));
        var limbReports = addedReports.Count(r => r.Kind is "ArmDropped" or "HeadDropped");
        Check("bridge reported 4 AshDeath + 4 Died + no Arm/HeadDropped for the charred kills",
            ashReports.Count == 4 && ashReports.All(r => handles.Contains(r.ActorId)) && diedReports == 4 && limbReports == 0,
            $"ash={ashReports.Count} died={diedReports} limbs={limbReports}");

        // Died is dispatched synchronously by ReportActorEvent(evt) -> Actor.OnActorEvent, so the
        // charred corpse node already exists at tick T before the bridge's own Tick(tick) runs.
        var corpses = ActiveCorpses();
        Check("Died event synchronously spawned 4 AshCorpseNodes at tick T (before bridge.Tick)",
            corpses.Count == 4 && corpses.All(c => c.StartTick == killTick),
            $"corpses={corpses.Count} start=[{string.Join(',', corpses.Select(c => c.StartTick))}] killTick={killTick}");
        Check("at spawn: mAnimTime 0, 0 Updates, not finished, ReanimPlayer AutoAdvance=false",
            corpses.All(c => c.UpdatesApplied == 0 && c.AnimTime == 0f && !c.Finished && c.Player is { AutoAdvance: false }));
        Check("corpse reanim/anim = Zombie_charred / anim_crumble, 43 frames, parent layer, z = RowBandZ.ZombieBody(2) = 210",
            corpses.All(c => c.ReanimName == "Zombie_charred" && c.AnimationName == "anim_crumble" && c.FrameCount == 43 &&
                c.GetParent() == layer && c.ZIndex == RowBandZ.ZombieBody(2) && c.Player?.CurrentAnimation?.Name == "anim_crumble"),
            string.Join(" | ", corpses.Select(c => $"{c.Name}:{c.ReanimName}/{c.AnimationName} z={c.ZIndex} parent={c.GetParent()?.Name}")));
        // corpse positions: State stays raw mPos; visual root offset (15,-8) + burn (7,-2) = +22,-10
        var expectedPositions = actors.Select(a => new Vector2(
            a!.State.X + a.State.Definition.VisualRootOffsetX + 7f,
            a.State.Y + a.State.Definition.VisualRootOffsetY - 2f)).ToList();
        Check("corpse positions = State + visualRootOffset(15,-8) + burn(7,-2) [mPosX+22,mPosY-10]",
            corpses.All(c => expectedPositions.Any(p => p.DistanceTo(c.Position) < 0.01f)),
            string.Join(" | ", corpses.Select(c => $"{c.Position.X:F1},{c.Position.Y:F1}")));
        Check("corpse rate fps = 15 * State.AshRateFactor; State factor in [0.9,1.1]; step = 0.01*rate/43",
            corpses.All(c => { var rate = 15f * c.RateFactor; return c.RateFactor >= 0.9f - 1e-6f && c.RateFactor <= 1.1f + 1e-6f &&
                MathF.Abs(c.RateFps - rate) < 0.001f && MathF.Abs(c.StepPerTick - 0.01f * rate / 43f) < 1e-7f; }),
            string.Join(",", corpses.Select(c => $"{c.RateFactor:F4}/{c.RateFps:F3}fps/{c.TotalTicks}t")));
        Check("the 4 shared-RNG rolls produce distinct charred rates (not a constant)",
            corpses.Select(c => c.RateFactor).Distinct().Count() > 1);

        // Track every corpse tick by tick: float32 mAnimTime accumulation, cursor, exact removal tick.
        var tracked = corpses.Select(c => new CorpseTrack(c)).ToList();
        var timeMismatches = 0;
        var cursorMismatches = 0;
        var lifecycleMismatches = 0;
        var removedHandlesOnFirstTick = false;
        var maxTotal = tracked.Max(t => t.Total);
        for (var updates = 1; updates <= maxTotal + 2; updates++)
        {
            TickOnce();
            if (updates == 1)
                removedHandlesOnFirstTick = combat.SnapshotActors().All(s => !handles.Contains(s.Handle));
            foreach (var t in tracked)
            {
                var node = t.Corpse;
                if (updates < t.Total)
                {
                    var expected = t.ExpectedTime(updates);
                    if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion() || node.Finished || node.UpdatesApplied != updates)
                        lifecycleMismatches++;
                    else
                    {
                        if (MathF.Abs(node.AnimTime - expected) > 1e-6f) timeMismatches++;
                        // r122 Reanimation::GetFrameTime for PLAY_ONCE maps mAnimTime over (frameCount-1)
                        // intervals, not frameCount: cursor == mAnimTime*(count-1) (the old check encoded t*N).
                        var corpseFrames = Math.Max(1f, node.AnimationFrameCount);
                        var expectedCursor = expected * (corpseFrames - 1f);
                        if (MathF.Abs(node.Player!.Cursor - expectedCursor) > 0.03f) cursorMismatches++;
                    }
                }
                else if (updates == t.Total)
                {
                    if (!node.Finished || !node.IsQueuedForDeletion() || MathF.Abs(node.AnimTime - 1f) > 1e-6f) lifecycleMismatches++;
                }
            }
        }
        Check("bridge.Tick removed the 4 dead handles from snapshots on its first tick while corpses survived", removedHandlesOnFirstTick);
        Check("tick-driven float32 mAnimTime matches Reanimation::Update on every tick (all 4 corpses)", timeMismatches == 0, $"mismatches={timeMismatches}");
        Check("ReanimPlayer cursor follows the tick-driven normalized time (no render-delta advance)", cursorMismatches == 0, $"mismatches={cursorMismatches}");
        Check("all corpses finish exactly on StartTick+TotalTicks and QueueFree themselves; none finish early",
            lifecycleMismatches == 0 && ActiveCorpses().Count == 0,
            $"mismatches={lifecycleMismatches} activeLeft={ActiveCorpses().Count} totals=[{string.Join(',', tracked.Select(t => t.Total))}]");
        Check("TotalTicks within 15fps*[0.9,1.1] over 43 frames (261..319 ticks)",
            tracked.All(t => t.Total >= 260 && t.Total <= 320),
            string.Join(",", tracked.Select(t => t.Total)));
        Check("original actors never played anim_death: Sprite hidden, body animation not a death clip, State.DeathStarted false",
            actors.All(a => a!.Sprite is { Visible: false } && a.Sprite!.Body?.CurrentAnimation?.Name is not ("anim_death" or "anim_death2") && !a.State.DeathStarted),
            string.Join(" | ", actors.Select(a => $"{a!.ActorId.Value}:{a.Sprite?.Visible}:{a.Sprite?.Body?.CurrentAnimation?.Name}")));
    }

    private sealed class CorpseTrack
    {
        public CorpseTrack(AshCorpseNode corpse)
        {
            Corpse = corpse;
            Total = corpse.TotalTicks;
            Step = corpse.StepPerTick;
        }
        public AshCorpseNode Corpse { get; }
        public int Total { get; }
        public float Step { get; }
        public float ExpectedTime(int updates)
        {
            var time = 0f;
            for (var i = 0; i < updates; i++) time += Step;
            return time;
        }
    }

    private void CheckGargantuarSurvives(ActorSceneBridge bridge, ProbeSceneHost host, Node2D layer)
    {
        IActorCombatBridge combat = bridge;
        float RowTop(int row) => (float)BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        float ZombieY(int row) => RowTop(row) - 40f;
        ActorSceneHandle SpawnZombie(string id, float x, int row) =>
            bridge.Spawn(new ActorSpawnRequest(id, x, ZombieY(row), row, false, false, string.Empty, Array.Empty<string>()));
        var garg = SpawnZombie("Z_24", 300f, 1);
        var redeye = SpawnZombie("Z_33", 360f, 1);
        var before = combat.SnapshotActors().Where(s => s.Handle == garg.Id || s.Handle == redeye.Id).ToDictionary(s => s.Handle);
        Check("Gargantuar 3000 / Redeye 6000 spawned", before[garg.Id].Health == 3000 && before[redeye.Id].Health == 6000);
        var ashBefore = host.Reports.Count(r => r.Kind == "AshDeath");
        var diedBefore = host.Reports.Count(r => r.Kind == "Died");
        var hits = combat.ApplyAreaDamage(new AreaDamageSpec(330f, RowTop(1) + 60f, 300f, 1, 0, 1800,
            DamageKind.Explosion, DamageFlags.Burn));
        host.Tick++;
        bridge.Tick(host.Tick);
        var after = combat.SnapshotActors().Where(s => s.Handle == garg.Id || s.Handle == redeye.Id).ToDictionary(s => s.Handle);
        var ashDelta = host.Reports.Count(r => r.Kind == "AshDeath") - ashBefore;
        var deadDelta = host.Reports.Count(r => r.Kind == "Died") - diedBefore;
        var activeCorpses = layer.GetChildren().OfType<AshCorpseNode>().Count(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion());
        Check("burn on body>=1800: hits=2, Garg 3000→1200 alive, Redeye 6000→4200 alive, no Died/AshDeath, no corpse",
            hits == 2 && after.ContainsKey(garg.Id) && after[garg.Id].Health == 1200 && after[garg.Id].IsAlive &&
            after[redeye.Id].Health == 4200 && after[redeye.Id].IsAlive && ashDelta == 0 && deadDelta == 0 && activeCorpses == 0,
            $"hits={hits} garg={after[garg.Id].Health} redeye={after[redeye.Id].Health} ashDelta={ashDelta} deadDelta={deadDelta} corpses={activeCorpses}");
        var actors = layer.GetChildren().OfType<Actor>().Where(a => a.Handle == garg.Id || a.Handle == redeye.Id).ToList();
        var actorDetail = string.Join(" | ", actors.Select(a => $"{a.Handle}:{a.ActorId.Value}:ash={a.State.AshDeathStarted}:death={a.State.DeathStarted}:vis={a.Sprite?.Visible}:hp={a.State.Health}:phase={a.State.Phase}"));
        Check("Garg/Redeye state: no AshDeathStarted, no DeathStarted (Z_24/Z_33 have no reanim sprite in actor data)",
            actors.Count == 2 && actors.All(a => !a.State.AshDeathStarted && !a.State.DeathStarted), actorDetail);
        // Configurable per-actor BurnDefinition through the real bridge on a zombie that has a
        // reanim Sprite: threshold 400 / damage 100 makes body 500 take the non-charred branch.
        var pole = SpawnZombie("Z_05", 460f, 1);
        var poleActor = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == pole.Id);
        Check("Z_05 visual zombie spawned with reanim Sprite", poleActor?.Sprite is not null && poleActor.Sprite.Visible);
        if (poleActor is not null)
        {
            poleActor.State.Definition.Burn = new BurnDefinition { Threshold = 400, Damage = 100 };
            var poleDied = combat.ApplyDamageToActor(pole.Id, 1800, DamageKind.Explosion, DamageFlags.Burn);
            host.Tick++;
            bridge.Tick(host.Tick);
            Check("per-actor burn override (threshold400/damage100): Z_05 body500 takes 100 → 400 alive, not ash, sprite visible",
                !poleDied && poleActor.State.Health == 400 && poleActor.State.IsAlive && !poleActor.State.AshDeathStarted && !poleActor.State.DeathStarted && poleActor.Sprite is { Visible: true },
                $"died={poleDied} hp={poleActor.State.Health} ash={poleActor.State.AshDeathStarted} death={poleActor.State.DeathStarted} vis={poleActor.Sprite?.Visible}");
            bridge.Remove(new ActorSceneHandle(pole.Id, "Z_05", 460f, ZombieY(1), 1, false));
        }
        // clean up survivors from the bridge so the next stage's hit count is unambiguous
        bridge.Remove(new ActorSceneHandle(garg.Id, "Z_24", 300f, ZombieY(1), 1, false));
        bridge.Remove(new ActorSceneHandle(redeye.Id, "Z_33", 360f, ZombieY(1), 1, false));
    }

    private void CheckCherryBombIntegration(ActorSceneBridge bridge, ProbeSceneHost host, Node2D layer)
    {
        IActorCombatBridge combat = bridge;
        float RowTop(int row) => (float)BoardGeometry.GridToPixelY(0, row, TerrainKind.Day);
        float ZombieY(int row) => RowTop(row) - 40f;
        ActorSceneHandle SpawnZombie(string id, float x, int row) =>
            bridge.Spawn(new ActorSpawnRequest(id, x, ZombieY(row), row, false, false, string.Empty, Array.Empty<string>()));
        void TickOnce() { host.Tick++; bridge.Tick(host.Tick); }
        Actor? FindActor(int handle) => layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == handle);

        const float plantX = 360f;
        var plantY = RowTop(3) + 20f; // centre = actor+(40,40) = (400, rowTop+60), inside the row body rect
        var near1 = SpawnZombie("Z_01", 430f, 3);
        var near2 = SpawnZombie("Z_02", 450f, 3);
        var near3 = SpawnZombie("Z_03", 410f, 4);
        var far = SpawnZombie("Z_01", 560f, 3);
        var nearActors = new[] { FindActor(near1.Id)!, FindActor(near2.Id)!, FindActor(near3.Id)! };
        var farActor = FindActor(far.Id)!;
        Check("Cherry stage zombies + far control spawned", nearActors.All(a => a is not null) && farActor is not null &&
            nearActors[0].State.HelmetHealth == 0 && nearActors[1].State.HelmetHealth == 370 && nearActors[2].State.HelmetHealth == 1100);
        var plantHandle = bridge.Spawn(new ActorSpawnRequest("P_03", plantX, plantY, 3, true, false, string.Empty, Array.Empty<string>()));
        Check("P_03 CherryBomb spawned alive with fuseExplosion burn param", plantHandle.Id > 0 &&
            FindActor(plantHandle.Id)?.State is { Health: 300 } plantState && plantState.Definition.FindComponent("fuseExplosion")?.GetBool("burn", false) == true);
        var reportsMark = host.Reports.Count;
        var corpseMark = layer.GetChildren().OfType<AshCorpseNode>().Count(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion());
        var cueBefore = host.Cues.Count;

        for (var i = 0; i < 99; i++) TickOnce();
        var reports99 = host.Reports.Skip(reportsMark).ToList();
        Check("CherryBomb fuse: 99 ticks no explosion, no ash/death report",
            reports99.All(r => r.Kind != "explosion" && r.Kind != "AshDeath" && r.Kind != "Died") &&
            combat.SnapshotActors().Any(s => s.Handle == plantHandle.Id));
        for (var i = 0; i < 4; i++) TickOnce(); // tick 100 detonates; tick 101 syncs+removes dead zombies

        var stageReports = host.Reports.Skip(reportsMark).ToList();
        var explosion = stageReports.LastOrDefault(r => r.Kind == "explosion");
        Check("tick100 CherryBomb explosion report: r=115 rows=±1 hits=3 (near3 in row4, far excluded)",
            explosion.Kind == "explosion" && explosion.Text is not null && explosion.Text.Contains("r=115") &&
            explosion.Text.Contains("rows=±1") && explosion.Text.Contains("hits=3"), explosion.Text ?? "<none>");
        Check("CherryBomb detected as gone after detonation; far zombie still alive at 270",
            combat.SnapshotActors().All(s => s.Handle != plantHandle.Id) &&
            combat.SnapshotActors().Any(s => s.Handle == far.Id && s.IsAlive && s.Health == 270) && farActor.State.IsAlive);
        var ashEvents = stageReports.Where(r => r.Kind == "AshDeath").Select(r => r.ActorId).ToList();
        var deathsDelta = stageReports.Count(r => r.Kind == "Died");
        Check("CherryBomb burn=true killed all 3 near zombies as AshDeath (not the far control)",
            ashEvents.Count == 3 && ashEvents.Contains(near1.Id) && ashEvents.Contains(near2.Id) && ashEvents.Contains(near3.Id) &&
            !ashEvents.Contains(far.Id) && deathsDelta == 3,
            $"ash=[{string.Join(',', ashEvents)}] deadCount={deathsDelta}");
        Check("near actors: ash state set, no normal death anim, sprite hidden; armor health untouched (370/1100)",
            nearActors.All(a => a.State.AshDeathStarted && !a.State.DeathStarted && a.State.Health == 0 && a.Sprite is { Visible: false } &&
                a.Sprite!.Body?.CurrentAnimation?.Name is not ("anim_death" or "anim_death2")) &&
            nearActors[1].State.HelmetHealth == 370 && nearActors[2].State.HelmetHealth == 1100,
            string.Join(" | ", nearActors.Select(a => $"{a.ActorId.Value} ash={a.State.AshDeathStarted} anim={a.Sprite?.Body?.CurrentAnimation?.Name}")));
        var newCorpses = layer.GetChildren().OfType<AshCorpseNode>().Where(c => GodotObject.IsInstanceValid(c) && !c.IsQueuedForDeletion()).ToList();
        Check("3 independent charred corpse nodes spawned as layer siblings after the actors were freed (far zombie gets none)",
            newCorpses.Count == corpseMark + 3 && newCorpses.All(c => c.GetParent() == layer && c.AnimationName == "anim_crumble"),
            $"corpses before={corpseMark} now={newCorpses.Count}");
        var cuesText = string.Join(',', host.Cues.Skip(cueBefore));
        Check("CherryBomb Powie particle spawned at the explosion centre and cherrybomb/juicy cues played",
            layer.GetChildren().OfType<ParticleEffectNode>().Any(n => n.Name.ToString().StartsWith("ParticleEffect_powie")) &&
            host.Cues.Skip(cueBefore).Contains("cherrybomb") && host.Cues.Skip(cueBefore).Contains("juicy"),
            $"cues=[{cuesText}]");
        Check("new Cherry corpses advanced exactly once per bridge tick after spawn (UpdatesApplied == host.Tick - StartTick >= 1)",
            newCorpses.Count >= 3 && newCorpses.All(c => c.UpdatesApplied == host.Tick - c.StartTick && c.UpdatesApplied >= 1),
            string.Join(",", newCorpses.Select(c => $"{c.Name}:start={c.StartTick},updates={c.UpdatesApplied},host={host.Tick}")));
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
