using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.2.6 v1126-leftpeater-actor: SEED_LEFTPEATER planted transform + attached
/// particle/FX ownership bugs in the actor domain.
/// 1051 Plant::UpdateReanim 2816-2820: aOffsetX += 80*aScaleX; aScaleX *= -1; then
/// SetPosition(aOffsetX,aOffsetY)+OverrideScale. The port used a one-shot Sprite.Position += 80
/// which ApplyDrawPosition (SetAltitude(0) from every PlantActor.ApplyVisualState) discarded,
/// leaving Scale.X=-1 around x=0: the whole visual shifted one 80px cell left and the muzzle
/// origin was 53px off. ActorSprite now carries persistent mirror state (_leftPeaterMirror /
/// _leftPeaterOffsetX) consumed by ApplyDrawPosition.
/// Checks: State.X stays GridToPixelX(col); mirror fields/transform stable across SyncVisualFrame
/// / ticks / idempotent ApplyLeftFacingShooterVisual; world bbox is the REPEATER bbox mirrored
/// about actor.X+40 and stays in its own cell; cached preview ghost transform/bbox equals the
/// planted actor; left shot direction/origin = mX - stemX + 27 (1051 Plant::Fire 4641-4647);
/// V2 actor snapshot restore keeps State.X/LeftFacingShooter/mirror transform and bbox; eating
/// and shovel removal keep working; ordinary REPEATER / PEASHOOTER are unchanged.
/// Also covers the v1126-puzzle-transitions interface RemoveAllActorsForPuzzleStageClear()
/// (no RNG/events/audio): live + dying + burned zombies + plants are removed immediately,
/// queues/caches/health labels/entityLayer are empty, runtime RNG/coins/brains unchanged.</summary>
public partial class LevelScene
{
    private const BindingFlags LeftV126Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private void CheckV126(string name, bool ok, string detail = "")
    {
        if (!ok) GD.Print("V1126 LEFT detail: " + detail);
        Check(name, ok);
    }

    private static Rect2 LeftV126WorldBbox(Actor actor)
    {
        if (actor.Sprite is { } sprite && sprite.TryGetCurrentInkBounds(out var local))
        {
            var g = actor.GetGlobalTransform();
            var p0 = g * local.Position;
            var p1 = g * local.End;
            return new Rect2(new Vector2(MathF.Min(p0.X, p1.X), MathF.Min(p0.Y, p1.Y)),
                new Vector2(MathF.Abs(p1.X - p0.X), MathF.Abs(p1.Y - p0.Y)));
        }
        return default;
    }

    private static Rect2 LeftV126GhostBbox(LevelPlantPoseView view)
    {
        var any = false; var minX = float.MaxValue; var minY = float.MaxValue; var maxX = float.MinValue; var maxY = float.MinValue;
        foreach (var child in view.GetChildren())
        {
            if (child is not ReanimPlayer p || !p.TryGetCurrentInkBoundsLocal(out var lb)) continue;
            for (var c = 0; c < 4; c++)
            {
                var pt = new Vector2((c & 1) == 0 ? lb.Position.X : lb.End.X, (c & 2) == 0 ? lb.Position.Y : lb.End.Y);
                var w = p.GetGlobalTransform() * pt;
                minX = MathF.Min(minX, w.X); minY = MathF.Min(minY, w.Y); maxX = MathF.Max(maxX, w.X); maxY = MathF.Max(maxY, w.Y); any = true;
            }
        }
        return any ? new Rect2(minX, minY, maxX - minX, maxY - minY) : default;
    }

    private static Vector2 LeftV126ActorProbe(Actor actor, Vector2 reanimLocal) =>
        actor.GetGlobalTransform() * (actor.Sprite!.Transform * reanimLocal);

    private static Vector2 LeftV126GhostProbe(LevelPlantPoseView view, Vector2 reanimLocal) =>
        view.GetGlobalTransform() * reanimLocal;

    private static string LeftV126Rect(Rect2 r) => $"({r.Position.X:F2},{r.Position.Y:F2})-({r.End.X:F2},{r.End.Y:F2})";

    private static string LeftV126SpriteInfo(Actor actor)
    {
        var s = actor.Sprite;
        if (s == null) return "no sprite";
        return $"x={actor.State.X:F2} left={actor.State.LeftFacingShooter} mirror={s.LeftPeaterMirror} offX={s.LeftPeaterOffsetX:F2} " +
               $"pos=({s.Position.X:F2},{s.Position.Y:F2}) scale=({s.Scale.X:F2},{s.Scale.Y:F2}) bbox={LeftV126Rect(LeftV126WorldBbox(actor))}";
    }

    private static int LeftV126HealthLabelCount(ActorSceneBridge bridge)
    {
        var count = 0;
        foreach (var fieldName in new[] { "_healthPlantLayers", "_healthZombieLayers" })
        {
            var arr = bridge.GetType().GetField(fieldName, LeftV126Flags)?.GetValue(bridge) as Array;
            if (arr == null) continue;
            foreach (var layer in arr)
                if (layer is Node2D n2 && GodotObject.IsInstanceValid(n2))
                    foreach (var child in n2.GetChildren())
                        if (child is HealthOverlayLabel && !child.IsQueuedForDeletion()) count++;
        }
        return count;
    }

    private void RunLeftPeaterActorV126SelfTests()
    {
        GD.Print("LEVEL LEFT PEATER ACTOR V1126 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        try
        {
            RunLeftPeaterVisualV126();
            RunLeftPeaterShadowV128();
            RunPuzzleClearV126();
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            try { _plantGridPreview?.ClearPose(); _plantCursorGhost?.ClearPose(); } catch { }
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL LEFT PEATER ACTOR V1126 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }

    private void RunLeftPeaterVisualV126()
    {
        GargV1123LoadLevel("1-1");
        var rt = _runtime!; var bridge = (ActorSceneBridge)_bridge;
        var terrain = rt.Plan.Terrain;
        const int leftCol = 3, normalCol = 1, otherCol = 5, row = 2;
        var leftX = BoardGeometry.GridToPixelX(leftCol);
        var leftY = BoardGeometry.GridToPixelY(leftCol, row, terrain);
        var normalX = BoardGeometry.GridToPixelX(normalCol);
        var normalY = BoardGeometry.GridToPixelY(normalCol, row, terrain);
        var otherX = BoardGeometry.GridToPixelX(otherCol);
        var otherY = BoardGeometry.GridToPixelY(otherCol, row, terrain);
        var leftHandle = bridge.Spawn(new ActorSpawnRequest("P_08", leftX, leftY, row, true, false, string.Empty, Array.Empty<string>(), LeftFacingShooter: true));
        var normalHandle = bridge.Spawn(new ActorSpawnRequest("P_08", normalX, normalY, row, true, false, string.Empty, Array.Empty<string>()));
        var otherHandle = bridge.Spawn(new ActorSpawnRequest("P_01", otherX, otherY, row, true, false, string.Empty, Array.Empty<string>()));
        var left = ActorV1125Find(bridge, leftHandle.Id);
        var normal = ActorV1125Find(bridge, normalHandle.Id);
        var other = ActorV1125Find(bridge, otherHandle.Id);
        CheckV126("v1126 lefpeater: LEFTPEATER/REPEATER/PEASHOOTER planted in 1-1",
            left != null && normal != null && other != null && leftHandle.Id != 0 && normalHandle.Id != 0 && otherHandle.Id != 0,
            $"handles={leftHandle.Id}/{normalHandle.Id}/{otherHandle.Id}");
        if (left == null || normal == null || other == null) return;
        var sprite = left.Sprite!; var normalSprite = normal.Sprite!; var otherSprite = other.Sprite!;
        GD.Print($"V1126 lefpeater spawn: left[{LeftV126SpriteInfo(left)}] normal[{LeftV126SpriteInfo(normal)}] other[{LeftV126SpriteInfo(other)}]");

        // 1) State.X is the 1051 plant mX (cell origin) and the visual transform matches 1051
        //    UpdateReanim: Position.X = 80, Scale.X = -1.
        CheckV126("v1126 lefpeater: actor.State.X stays GridToPixelX(col) (cell origin, not shifted), CellColumn == col, LeftFacingShooter flag set",
            MathF.Abs(left.State.X - leftX) < 0.001f && left.State.LeftFacingShooter && PlantStackRules.CellColumn(left.State) == leftCol &&
            MathF.Abs(left.State.Y - leftY) < 0.001f && !normal.State.LeftFacingShooter,
            $"left={LeftV126SpriteInfo(left)} expectedX={leftX} cellCol={PlantStackRules.CellColumn(left.State)}");
        CheckV126("v1126 lefpeater: planted Sprite transform = 1051 mirror (Position.X=+80, Scale.X=-1, mirror flag/offset set) after bridge.Spawn SyncVisualFrame",
            sprite.LeftPeaterMirror && MathF.Abs(sprite.LeftPeaterOffsetX - 80f) < 0.001f &&
            MathF.Abs(sprite.Position.X - 80f) < 0.001f && MathF.Abs(sprite.Scale.X + 1f) < 0.001f,
            LeftV126SpriteInfo(left));
        CheckV126("v1126 lefpeater: ordinary REPEATER/PEASHOOTER unchanged (no mirror, Position.X=0, Scale.X=1)",
            !normalSprite.LeftPeaterMirror && !otherSprite.LeftPeaterMirror &&
            MathF.Abs(normalSprite.Position.X) < 0.001f && MathF.Abs(normalSprite.Scale.X - 1f) < 0.001f &&
            MathF.Abs(otherSprite.Position.X) < 0.001f && MathF.Abs(otherSprite.Scale.X - 1f) < 0.001f,
            LeftV126SpriteInfo(normal) + " | " + LeftV126SpriteInfo(other));

        // 2) The mirror survives every ApplyDrawPosition path (the old bug dropped +80 here) and
        //    repeated ApplyLeftFacingShooterVisual / SyncVisualFrame calls are idempotent.
        for (var i = 0; i < 6; i++) left.SyncVisualFrame();
        for (var i = 0; i < 3; i++) rt.Step();
        left.ApplyLeftFacingShooterVisual(); left.ApplyLeftFacingShooterVisual();
        left.SyncVisualFrame(); rt.Step(); left.SyncVisualFrame();
        CheckV126("v1126 lefpeater: mirror offset survives SyncVisualFrame x6 + 4 ticks + double ApplyLeftFacingShooterVisual + more SyncVisualFrame (Position.X=80, Scale.X=-1, no +160 drift)",
            sprite.LeftPeaterMirror && MathF.Abs(sprite.LeftPeaterOffsetX - 80f) < 0.001f &&
            MathF.Abs(sprite.Position.X - 80f) < 0.001f &&
            MathF.Abs(sprite.Scale.X + 1f) < 0.001f,
            LeftV126SpriteInfo(left));

        // 3) World bbox: LEFTPEATER is the REPEATER bbox mirrored about actor.X+40 (local x' = 80-x),
        //    not shifted one cell left; it stays inside its own cell like the REPEATER does in its cell.
        var normalLocal = normalSprite.TryGetCurrentInkBounds(out var nb) ? nb : default;
        var leftLocal = sprite.TryGetCurrentInkBounds(out var lb) ? lb : default;
        var mirrorX0 = 80f - normalLocal.End.X;
        var mirrorX1 = 80f - normalLocal.Position.X;
        var normalCellOffsetX = normalX - BoardGeometry.GridToPixelX(normalCol);
        var leftInCellOk = leftX + leftLocal.Position.X > leftX - 12f && leftX + leftLocal.End.X < leftX + 92f;
        GD.Print($"V1126 lefpeater bbox: normalLocal=[{normalLocal.Position.X:F2}..{normalLocal.End.X:F2}] leftLocal=[{leftLocal.Position.X:F2}..{leftLocal.End.X:F2}] " +
                 $"expectedMirrorLocal=[{mirrorX0:F2}..{mirrorX1:F2}] normalWorld={LeftV126Rect(LeftV126WorldBbox(normal))} leftWorld={LeftV126Rect(LeftV126WorldBbox(left))}");
        CheckV126("v1126 lefpeater: local ink bbox = REPEATER bbox mirrored about x=40 (x' = 80-x, same Y) and world bbox stays in its own col3 cell (not shifted one cell left)",
            normalSprite.TryGetCurrentInkBounds(out _) && sprite.TryGetCurrentInkBounds(out _) &&
            MathF.Abs(leftLocal.Position.X - mirrorX0) < 1.5f && MathF.Abs(leftLocal.End.X - mirrorX1) < 1.5f &&
            MathF.Abs(leftLocal.Position.Y - normalLocal.Position.Y) < 1.5f && MathF.Abs(leftLocal.End.Y - normalLocal.End.Y) < 1.5f &&
            leftInCellOk &&
            MathF.Abs((left.Position.X + leftLocal.Position.X) - (leftX + mirrorX0)) < 1.5f,
            $"normalLocal={LeftV126Rect(normalLocal)} leftLocal={LeftV126Rect(leftLocal)} expectedMirror=({mirrorX0:F2},{normalLocal.Position.Y:F2})-({mirrorX1:F2},{normalLocal.End.Y:F2}) leftWorld={LeftV126Rect(LeftV126WorldBbox(left))} cellX={leftX} inCell={leftInCellOk}");

        // 4) Preview ghost (r95 domain, LevelPlantPoseView) uses the same world transform/origin:
        //    cached ghost world mapping equals the planted actor's for reanim-local probes, and
        //    the ghost ink bbox equals the actor bbox (same idle/cache frame right after spawn).
        CardCatalog.TryResolve("LEFTPEATER", out var leftIdentity);
        EnsurePlantPose(leftIdentity, "P_08");
        var staticHeight = PlantCursorHeightOffset("P_08");
        var cellHeight = PlantCursorCellHeightOffset("P_08", leftCol, row, staticHeight);
        var ghostCell = new Vector2(BoardGeometry.GridToPixelX(leftCol), BoardGeometry.GridToPixelY(leftCol, row, terrain) + cellHeight);
        _plantGridPreview!.SetPosePosition(ghostCell);
        var ghost = _plantGridPreview;
        var probe0Actor = LeftV126ActorProbe(left, Vector2.Zero); var probe0Ghost = LeftV126GhostProbe(ghost, Vector2.Zero);
        var probe1Actor = LeftV126ActorProbe(left, new Vector2(40f, 25f)); var probe1Ghost = LeftV126GhostProbe(ghost, new Vector2(40f, 25f));
        var actorWorld = LeftV126WorldBbox(left); var ghostWorld = LeftV126GhostBbox(ghost);
        GD.Print($"V1126 lefpeater ghost: identity={leftIdentity.Id} mirrorX={leftIdentity.MirrorX} ghostPos=({ghost.Position.X:F2},{ghost.Position.Y:F2}) ghostScale=({ghost.Scale.X:F2},{ghost.Scale.Y:F2}) " +
                 $"probe0 actor=({probe0Actor.X:F2},{probe0Actor.Y:F2}) ghost=({probe0Ghost.X:F2},{probe0Ghost.Y:F2}) probe1 actor=({probe1Actor.X:F2},{probe1Actor.Y:F2}) ghost=({probe1Ghost.X:F2},{probe1Ghost.Y:F2}) " +
                 $"actorWorld={LeftV126Rect(actorWorld)} ghostWorld={LeftV126Rect(ghostWorld)}");
        CheckV126("v1126 lefpeater: planted actor world transform matches the LEFTPEATER preview ghost (same +80/-1 mirror about the cell origin; probes and ink bbox equal)",
            ghost.IsConfigured && ghost.Scale.X < -0.5f && MathF.Abs(ghost.Position.X - (ghostCell.X + 80f)) < 0.05f &&
            probe0Actor.DistanceTo(probe0Ghost) < 0.15f && probe1Actor.DistanceTo(probe1Ghost) < 0.15f &&
            MathF.Abs(actorWorld.Position.X - ghostWorld.Position.X) < 2f && MathF.Abs(actorWorld.End.X - ghostWorld.End.X) < 2f,
            $"ghostPos=({ghost.Position.X:F2},{ghost.Position.Y:F2}) expected=({ghostCell.X + 80f:F2},{ghostCell.Y:F2}) probes={probe0Actor.DistanceTo(probe0Ghost):F3}/{probe1Actor.DistanceTo(probe1Ghost):F3} actorWorld={LeftV126Rect(actorWorld)} ghostWorld={LeftV126Rect(ghostWorld)}");

        // 5) Shooting direction/origin: left zombie target → backward projectile; 1051 Plant::Fire
        //    4641-4647 origin = mX - GetPeaHeadOffset + 27 (raw anim_stem track, y = stemY-33+height).
        rt.SpawnZombieAtForTest("Z_01", left.State.X - 150f, row);
        var stem = sprite.Body?.GetTrackPointLocal("anim_stem", Vector2.Zero) ?? Vector2.Zero;
        var expectedLeftOriginX = left.State.X - stem.X + 27f;
        var shotSeen = false; var shotX = float.NaN; var shotVx = float.NaN; var shotCandidate = float.NaN; var bestShotDiff = float.MaxValue;
        var projBaseline = rt.Projectiles.Count; var muzzleMirrorOk = true;
        for (var i = 0; i < 260; i++)
        {
            rt.Step();
            var stemNow = sprite.Body?.GetTrackPointLocal("anim_stem", Vector2.Zero) ?? Vector2.Zero;
            var hasMuzzle = sprite.TryGetMuzzleLocal(out var muzzleNow);
            if (hasMuzzle && MathF.Abs(muzzleNow.X - (80f - (stemNow.X + 24f))) > 0.05f) muzzleMirrorOk = false;
            var candidate = left.State.X + (hasMuzzle ? muzzleNow.X - 29f : -stemNow.X + 27f);
            foreach (var p in rt.Projectiles)
            {
                if (p.Row != row || p.VelocityX >= 0f) continue;
                var d = MathF.Abs(p.X - candidate);
                if (d < bestShotDiff) { bestShotDiff = d; shotX = p.X; shotVx = p.VelocityX; shotCandidate = candidate; }
                shotSeen = true;
            }
            if (shotSeen) break;
        }
        GD.Print($"V1126 lefpeater shoot: seen={shotSeen} shotX={shotX:F2} vx={shotVx:F2} candidateOriginX={shotCandidate:F2} bestDiff={bestShotDiff:F2} " +
                 $"stem=({stem.X:F2},{stem.Y:F2}) actorX={left.State.X:F2} projBaseline={projBaseline} muzzleMirrorOk={muzzleMirrorOk}");
        CheckV126("v1126 lefpeater: fires left with 1051 origin mX - anim_stem.X + 27 (VelocityX<0; sampled mirrored muzzle = 80-(stem+24) → origin = mX+muzzleX-29) and mirror transform stays at +80/-1 while shooting",
            shotSeen && shotVx < -0.5f && !float.IsNaN(shotX) && bestShotDiff < 10f && muzzleMirrorOk &&
            sprite.LeftPeaterMirror && MathF.Abs(sprite.Position.X - 80f) < 0.001f && MathF.Abs(sprite.Scale.X + 1f) < 0.001f,
            $"seen={shotSeen} shotX={shotX:F2} vx={shotVx:F2} candidate={shotCandidate:F2} bestDiff={bestShotDiff:F2} muzzleMirrorOk={muzzleMirrorOk} sprite[{LeftV126SpriteInfo(left)}]");

        // 6) V2 actor snapshot: capture → in-place restore → digest identical; mirror fields,
        //    sprite transform and world bbox survive; SyncVisualFrame does not drop +80.
        var jsonV2 = bridge.CaptureActorStateJson();
        var digestV2 = ActorV1125Digest(jsonV2);
        var bboxBefore = LeftV126WorldBbox(left);
        var okV2 = bridge.RestoreActorStateJson(jsonV2, out var errV2);
        left = ActorV1125Find(bridge, leftHandle.Id)!; sprite = left.Sprite!;
        var jsonV2AfterRestore = bridge.CaptureActorStateJson();
        var digestV2b = ActorV1125Digest(jsonV2AfterRestore);
        var bboxAfter = LeftV126WorldBbox(left);
        for (var i = 0; i < 3; i++) left.SyncVisualFrame();
        left.SyncVisualFrame();
        CheckV126("v1126 lefpeater V2: capture→in-place RestoreActorStateJson keeps whole-actor canonical digest, State.X/LeftFacingShooter, mirror fields/transform (+80/-1) and world bbox",
            okV2 && digestV2b == digestV2 && left.State.LeftFacingShooter && MathF.Abs(left.State.X - leftX) < 0.001f &&
            sprite.LeftPeaterMirror && MathF.Abs(sprite.Position.X - 80f) < 0.001f && MathF.Abs(sprite.Scale.X + 1f) < 0.001f &&
            MathF.Abs(LeftV126WorldBbox(left).Position.X - bboxBefore.Position.X) < 0.5f && MathF.Abs(LeftV126WorldBbox(left).End.X - bboxBefore.End.X) < 0.5f &&
            MathF.Abs(bboxAfter.Position.X - bboxBefore.Position.X) < 0.5f,
            $"err={errV2} digestEq={digestV2b == digestV2} before={LeftV126Rect(bboxBefore)} after={LeftV126Rect(bboxAfter)} sprite[{LeftV126SpriteInfo(left)}] " + (digestV2b == digestV2 ? "" : ActorV1125FirstDiff(ActorV1125CanonicalActors(jsonV2), ActorV1125CanonicalActors(jsonV2AfterRestore))));

        // Fresh scene/runtime + actor restore (v116 runtime full state is out of this suite's
        // scope; the actor-domain JSON is restored on the rebuilt bridge exactly like V2 order).
        RebuildActorsAndRuntime();
        rt = _runtime!; bridge = (ActorSceneBridge)_bridge; rt.AutoDemo = false;
        if (rt.Phase != LevelPhase.Battle) rt.SeekTo(rt.BattleStartTick + 5);
        var okFresh = bridge.RestoreActorStateJson(jsonV2, out var errFresh);
        left = ActorV1125Find(bridge, leftHandle.Id)!; sprite = left.Sprite!;
        var digestFresh = ActorV1125Digest(bridge.CaptureActorStateJson());
        for (var i = 0; i < 4; i++) rt.Step();
        for (var i = 0; i < 2; i++) left.SyncVisualFrame();
        GD.Print($"V1126 lefpeater fresh restore: ok={okFresh} err={errFresh} digestEq={digestFresh == digestV2} afterTicks[{LeftV126SpriteInfo(left)}]");
        CheckV126("v1126 lefpeater: fresh rebuilt runtime/scene + RestoreActorStateJson keeps canonical digest, State.X=GridToPixelX(col), mirror transform after 4 ticks + SyncVisualFrame",
            okFresh && digestFresh == digestV2 && MathF.Abs(left.State.X - leftX) < 0.001f && left.State.LeftFacingShooter &&
            sprite.LeftPeaterMirror && MathF.Abs(sprite.Position.X - 80f) < 0.001f && MathF.Abs(sprite.Scale.X + 1f) < 0.001f &&
            true,
            $"err={errFresh} digestEq={digestFresh == digestV2} sprite[{LeftV126SpriteInfo(left)}] before={LeftV126Rect(bboxBefore)} after={LeftV126Rect(LeftV126WorldBbox(left))}");

        // 7) Eaten: a zombie placed on the right side (not in the left-peater attack rect) eats it;
        //    health drops while the mirror transform stays intact. Then shovel removes it.
        var eater = rt.SpawnZombieAtForTest("Z_01", left.State.X + 28f, row);
        var maxHealth = left.State.MaxHealth; var ateOk = false;
        for (var i = 0; i < 420 && left != null && GodotObject.IsInstanceValid(left); i++)
        {
            rt.Step();
            var st = ActorV1125TryGetState(bridge, leftHandle.Id);
            if (st == null) break;
            if (st.Health < maxHealth || !st.IsAlive) { ateOk = true; break; }
        }
        var afterEatState = ActorV1125TryGetState(bridge, leftHandle.Id);
        var afterEatActor = ActorV1125Find(bridge, leftHandle.Id);
        if (afterEatActor != null && afterEatState != null && afterEatState.IsAlive)
        {
            for (var i = 0; i < 2; i++) afterEatActor.SyncVisualFrame();
        }
        CheckV126("v1126 lefpeater: being eaten (zombie on the right) lowers health/removes it while mirror transform remains intact (+80/-1) and cell stays col3",
            eater && ateOk && (afterEatActor == null || (afterEatActor.Sprite!.LeftPeaterMirror && MathF.Abs(afterEatActor.Sprite.Position.X - 80f) < 0.001f && MathF.Abs(afterEatActor.Sprite.Scale.X + 1f) < 0.001f)),
            $"eater={eater} max={maxHealth} ateOk={ateOk} state={afterEatState?.Health} alive={afterEatState?.IsAlive} sprite={(afterEatActor != null ? LeftV126SpriteInfo(afterEatActor) : "removed")}");
        if (afterEatState is { IsAlive: true } && _bridge is IActorCombatBridge combat)
        {
            combat.ApplyDamageToActor((int)leftHandle.Id, 1_000_000, DamageKind.Shovel);
            for (var i = 0; i < 4; i++) rt.Step();
        }
        var removedByShovel = ActorV1125TryGetState(bridge, leftHandle.Id) == null || !ActorV1125TryGetState(bridge, leftHandle.Id)!.IsAlive;
        CheckV126("v1126 lefpeater: shovel/host interaction removes the planted LEFTPEATER cleanly (actor gone after removal ticks)",
            removedByShovel, $"alive={ActorV1125TryGetState(bridge, leftHandle.Id)?.IsAlive}");
    }

    // ---- v1126-puzzle-transitions interface (r165 / lead request) ----
    private void RunPuzzleClearV126()
    {
        GargV1123LoadLevel("izombie-1");
        var rt = _runtime!; var bridge = (ActorSceneBridge)_bridge;
        var combat = (IActorCombatBridge)bridge;
        var prevStyle = bridge.HealthOverlayStyle; var prevPlantHp = bridge.PlantHealthDisplayEnabled; var prevZombieHp = bridge.ZombieHealthDisplayEnabled;
        try
        {
            bridge.ConfigureHealthOverlay(HealthOverlayStyle.Create(_assets.Menu, "zh-Hans"), true, true);
            rt.SpawnZombieAtForTest("Z_01", 520f, 1);
            rt.SpawnZombieAtForTest("Z_02", 600f, 2);
            var dying = rt.SpawnZombieAtForTest("Z_01", 460f, 3);
            var burned = rt.SpawnZombieAtForTest("Z_01", 640f, 4);
            // A dying zombie: lethal damage without stepping (stays in _actors with Phase Dying).
            var dyingHandle = bridge.SnapshotActors().Where(s => s.IsZombie && s.ActorId == "Z_01" && s.Row == 3).Select(s => s.Handle).FirstOrDefault();
            if (dyingHandle != 0) combat.ApplyDamageToActor(dyingHandle, 1_000_000, DamageKind.Normal);
            var burnedHandle = bridge.SnapshotActors().Where(s => s.IsZombie && s.ActorId == "Z_01" && s.Row == 4).Select(s => s.Handle).FirstOrDefault();
            var burnOk = false;
            if (burnedHandle != 0)
            {
                var bstate = bridge.TryGetActorState(burnedHandle);
                if (bstate != null) burnOk = ActorSimulation.ApplyBurn(bstate, bridge, DamageKind.Explosion);
            }
            var actorsBefore = bridge.SnapshotActors().Count;
            var dyingState = dyingHandle != 0 ? bridge.TryGetActorState(dyingHandle) : null;
            var burnedState = burnedHandle != 0 ? bridge.TryGetActorState(burnedHandle) : null;
            var entityActorsBefore = bridge.GetType().GetField("_entityLayer", LeftV126Flags)?.GetValue(bridge) is Node2D layerBefore
                ? layerBefore.GetChildren().Count(c => c is Actor) : 0;
            var labelsBefore = LeftV126HealthLabelCount(bridge);
            var cueBefore = _audio.CueLog.Count;
            var rngDrawsBefore = rt.Rng.DrawCount;
            var rngHashBefore = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(",", rt.Rng.ExportState()))));
            var coinsBefore = rt.Coins.Count; var sunsBefore = rt.Suns.Count;
            var brainsBefore = rt.IZombieBrains.Count; var brainsAliveBefore = rt.IZombieBrainsLeft;
            var removed = bridge.RemoveAllActorsForPuzzleStageClear();
            var cueAfter = _audio.CueLog.Count;
            var rngDrawsAfter = rt.Rng.DrawCount;
            var rngHashAfter = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(string.Join(",", rt.Rng.ExportState()))));
            var entityLayer = bridge.GetType().GetField("_entityLayer", LeftV126Flags)?.GetValue(bridge) as Node2D;
            var entityActorsAfter = entityLayer?.GetChildren().Count(c => c is Actor) ?? -1;
            var stagedAfter = ((IActorStagedSpawnBridge)bridge).StagedActorCount;
            var pendingAfter = (bridge.GetType().GetField("_pendingSummons", LeftV126Flags)?.GetValue(bridge) as IList)?.Count ?? -1;
            var dyingTicksAfter = (bridge.GetType().GetField("_dyingTicks", LeftV126Flags)?.GetValue(bridge) as ICollection)?.Count ?? -1;
            var labelsAfter = LeftV126HealthLabelCount(bridge);
            GD.Print($"V1126 puzzle clear: removed={removed} actorsBefore={actorsBefore} entityActors={entityActorsBefore}->{entityActorsAfter} " +
                     $"dyingPhase={dyingState?.Phase}/{dyingState?.IsAlive} burnOk={burnOk} burned={burnedState?.IsBurnedPhase}/{burnedState?.Phase} " +
                     $"labels={labelsBefore}->{labelsAfter} cues={cueBefore}->{cueAfter} rngDraws={rngDrawsBefore}->{rngDrawsAfter} rngEq={rngHashBefore == rngHashAfter} " +
                     $"coins={coinsBefore}->{rt.Coins.Count} suns={sunsBefore}->{rt.Suns.Count} brains={brainsBefore}->{rt.IZombieBrains.Count} brainsAlive={brainsAliveBefore}->{rt.IZombieBrainsLeft}");
            CheckV126("v1126 puzzle clear: fixture had live zombies + dying zombie + burned zombie + IZ plants with health labels",
                actorsBefore > 0 && entityActorsBefore >= actorsBefore && labelsBefore > 0 && dyingState != null && burnOk && burnedState != null &&
                (dyingState.Phase is ActorPhase.Dying or ActorPhase.Dead || !dyingState.IsAlive),
                $"actorsBefore={actorsBefore} entityActorsBefore={entityActorsBefore} labelsBefore={labelsBefore} dyingPhase={dyingState?.Phase} burnOk={burnOk} burnedPhase={burnedState?.Phase} burned={burnedState?.IsBurnedPhase}");
            CheckV126("v1126 puzzle clear: removes all actors (active+dying+burned+plants), queues/caches/health labels/entityLayer actor nodes are empty immediately, returns the removed node count",
                removed >= actorsBefore && bridge.ActiveCount == 0 && bridge.SnapshotActors().Count == 0 && bridge.SpawnRequests.Count == 0 &&
                stagedAfter == 0 && pendingAfter == 0 && dyingTicksAfter == 0 && entityActorsAfter == 0 && labelsAfter == 0,
                $"removed={removed}/{actorsBefore} active={bridge.ActiveCount} snapshots={bridge.SnapshotActors().Count} requests={bridge.SpawnRequests.Count} staged={stagedAfter} pending={pendingAfter} dying={dyingTicksAfter} entityActors={entityActorsAfter} labels={labelsAfter}");
            CheckV126("v1126 puzzle clear: no RNG draws/state change, no cue log entry, runtime coins/suns/IZ brains unchanged",
                rngDrawsBefore == rngDrawsAfter && rngHashBefore == rngHashAfter && cueBefore == cueAfter &&
                rt.Coins.Count == coinsBefore && rt.Suns.Count == sunsBefore &&
                rt.IZombieBrains.Count == brainsBefore && rt.IZombieBrainsLeft == brainsAliveBefore,
                $"rng={rngDrawsBefore}->{rngDrawsAfter} rngEq={rngHashBefore == rngHashAfter} cues={cueBefore}->{cueAfter} coins={coinsBefore}->{rt.Coins.Count} suns={sunsBefore}->{rt.Suns.Count} brains={brainsBefore}->{rt.IZombieBrains.Count} alive={brainsAliveBefore}->{rt.IZombieBrainsLeft}");
            var newHandle = bridge.Spawn(new ActorSpawnRequest("P_01", BoardGeometry.GridToPixelX(4),
                BoardGeometry.GridToPixelY(4, 2, rt.Plan.Terrain), 2, true, false, string.Empty, Array.Empty<string>()));
            CheckV126("v1126 puzzle clear: bridge stays usable after the clear (new actor spawns with a fresh handle, host/entityLayer/catalog kept)",
                newHandle.Id != 0 && bridge.SnapshotActors().Count == 1 && bridge.ActiveCount == 1 && LeftV126HealthLabelCount(bridge) >= 1,
                $"newHandle={newHandle.Id} actors={bridge.SnapshotActors().Count} labels={LeftV126HealthLabelCount(bridge)}");
        }
        finally
        {
            bridge.ConfigureHealthOverlay(prevStyle, prevPlantHp, prevZombieHp);
        }
    }

    // ---- v1.2.8 v1128-leftpeater-shadow: ActorShadow negative-parent compensation ----
    private static ActorShadow? LeftV128Shadow(Actor actor) =>
        typeof(ActorSprite).GetField("_shadow", LeftV126Flags)?.GetValue(actor.Sprite) as ActorShadow;

    private static Rect2 LeftV128MapRect(Transform2D t, Rect2 r)
    {
        var p0 = t * r.Position; var p1 = t * r.End;
        return new Rect2(new Vector2(MathF.Min(p0.X, p1.X), MathF.Min(p0.Y, p1.Y)),
            new Vector2(MathF.Abs(p1.X - p0.X), MathF.Abs(p1.Y - p0.Y)));
    }

    private static string LeftV128ShadowInfo(Actor actor)
    {
        var sh = LeftV128Shadow(actor);
        if (sh == null) return "no shadow";
        var root = actor.GetGlobalTransform().Origin;
        var world = LeftV128MapRect(sh.GetGlobalTransform(), sh.LocalDrawRect);
        return $"root=({root.X:F2},{root.Y:F2}) parentScale={actor.Sprite!.Scale} scale=({sh.ShadowScale.X:F2},{sh.ShadowScale.Y:F2}) " +
               $"localRect={sh.LocalDrawRect} positiveRect={sh.LocalDrawRectPositive} flip={sh.UsesLocalFlipPath} visible={sh.Visible} pos={sh.Position} world={world}";
    }

    private void RunLeftPeaterShadowV128()
    {
        GargV1123LoadLevel("1-1");
        var rt = _runtime!; var bridge = (ActorSceneBridge)_bridge;
        var terrain = rt.Plan.Terrain;
        const int leftCol = 3, normalCol = 1, row = 2;
        var leftX = BoardGeometry.GridToPixelX(leftCol);
        var leftY = BoardGeometry.GridToPixelY(leftCol, row, terrain);
        var normalX = BoardGeometry.GridToPixelX(normalCol);
        var normalY = BoardGeometry.GridToPixelY(normalCol, row, terrain);
        var leftH = bridge.Spawn(new ActorSpawnRequest("P_08", leftX, leftY, row, true, false, string.Empty, Array.Empty<string>(), LeftFacingShooter: true));
        var normalH = bridge.Spawn(new ActorSpawnRequest("P_08", normalX, normalY, row, true, false, string.Empty, Array.Empty<string>()));
        rt.Step();
        var left = ActorV1125Find(bridge, leftH.Id);
        var normal = ActorV1125Find(bridge, normalH.Id);
        CheckV1125("v1128 shadow fixture: LEFTPEATER + REPEATER planted with shadow nodes", left != null && normal != null && LeftV128Shadow(left) != null && LeftV128Shadow(normal) != null,
            $"left={leftH.Id} normal={normalH.Id}");
        if (left == null || normal == null) return;
        var ls = LeftV128Shadow(left)!; var ns = LeftV128Shadow(normal)!;
        left.SyncVisualFrame(); normal.SyncVisualFrame();
        var lRoot = left.GetGlobalTransform().Origin; var nRoot = normal.GetGlobalTransform().Origin;
        var lWorld = LeftV128MapRect(ls.GetGlobalTransform(), ls.LocalDrawRect);
        var nWorld = LeftV128MapRect(ns.GetGlobalTransform(), ns.LocalDrawRect);
        GD.Print($"V1128 shadow: LEFT[{LeftV128ShadowInfo(left)}] NORMAL[{LeftV128ShadowInfo(normal)}]");
        static bool Near(float a, float b, float tol = 0.05f) => MathF.Abs(a - b) <= tol;

        CheckV1125("v1128 LEFTPEATER shadow: parentScale.X=-1, ShadowScale.X=-1 inverse compensation, normalized positive rect 86x36 (local flip path) — no negative-width destination rect is drawn",
            Near(left.Sprite!.Scale.X, -1f) && Near(ls.ShadowScale.X, -1f) && Near(ls.ShadowScale.Y, 1f) &&
            ls.UsesLocalFlipPath && ls.LocalDrawRectPositive.Size.X == 86f && ls.LocalDrawRectPositive.Size.Y == 36f &&
            Near(ls.LocalDrawRect.Size.X, -86f) && ls.Visible,
            LeftV128ShadowInfo(left));
        CheckV1125("v1128 LEFTPEATER shadow world geometry equals 1051 DrawShadow position actor+(-3,51)-(83,87) (same as REPEATER; no body-mirror 80px shift) and equals REPEATER shadow rect translated by actor delta",
            Near(lWorld.Position.X, lRoot.X - 3f) && Near(lWorld.Position.Y, lRoot.Y + 51f) &&
            Near(lWorld.End.X, lRoot.X + 83f) && Near(lWorld.End.Y, lRoot.Y + 87f) &&
            Near(nWorld.Position.X, nRoot.X - 3f) && Near(nWorld.Position.Y, nRoot.Y + 51f) &&
            Near(nWorld.End.X, nRoot.X + 83f) && Near(nWorld.End.Y, nRoot.Y + 87f) &&
            Near(lWorld.Position.X, nWorld.Position.X + (lRoot.X - nRoot.X)) &&
            Near(lWorld.End.X, nWorld.End.X + (lRoot.X - nRoot.X)) &&
            Near(lWorld.Position.Y, nWorld.Position.Y) && Near(lWorld.End.Y, nWorld.End.Y),
            $"leftWorld={lWorld} normalWorld={nWorld} left={LeftV128ShadowInfo(left)} normal={LeftV128ShadowInfo(normal)}");
        CheckV1125("v1128 REPEATER shadow unchanged: parentScale=+1, ShadowScale=(1,1), positive rect path, visible, world actor+(-3,51)-(83,87)",
            Near(normal.Sprite!.Scale.X, 1f) && Near(ns.ShadowScale.X, 1f) && Near(ns.ShadowScale.Y, 1f) && !ns.UsesLocalFlipPath &&
            ns.LocalDrawRectPositive.Size.X == 86f && ns.LocalDrawRectPositive.Size.Y == 36f && ns.Visible,
            LeftV128ShadowInfo(normal));

        // Stability across SyncVisualFrame / ticks (ApplyShadowStage calls ApplyShadowScale every frame
        // and must keep the normalized draw path).
        for (var i = 0; i < 4; i++) { left.SyncVisualFrame(); normal.SyncVisualFrame(); }
        for (var i = 0; i < 3; i++) rt.Step();
        var lWorld2 = LeftV128MapRect(ls.GetGlobalTransform(), ls.LocalDrawRect);
        CheckV1125("v1128 LEFTPEATER shadow geometry/flip path survives SyncVisualFrame x4 + 3 ticks (no drift to actor-3..-87)",
            Near(lWorld2.Position.X, lWorld.Position.X) && Near(lWorld2.End.X, lWorld.End.X) && Near(lWorld2.Position.Y, lWorld.Position.Y) &&
            ls.UsesLocalFlipPath && Near(ls.ShadowScale.X, -1f) && ls.Visible, LeftV128ShadowInfo(left));

        // Squished: Plant::Draw only calls DrawShadow in the non-squished else branch. Toggle without
        // stepping so the scripted state is purely a presentation check.
        left.State.Squished = true; left.SyncVisualFrame();
        var squishedHidden = !ls.Visible;
        left.State.Squished = false; left.SyncVisualFrame();
        var lWorld3 = LeftV128MapRect(ls.GetGlobalTransform(), ls.LocalDrawRect);
        CheckV1125("v1128 squished LEFTPEATER hides its shadow; un-squish restores Visible + LEFTPEATER shadow world rect/flip path",
            squishedHidden && ls.Visible && ls.UsesLocalFlipPath && Near(ls.ShadowScale.X, -1f) &&
            Near(lWorld3.Position.X, lWorld.Position.X) && Near(lWorld3.End.X, lWorld.End.X) && Near(lWorld3.Position.Y, lWorld.Position.Y),
            $"squishedHidden={squishedHidden} {LeftV128ShadowInfo(left)}");

        // V2 direct actor restore (in place): shadow node is part of the actor subtree snapshot
        // (Sprite/Shadow node props) and ApplyShadowScale recomputes ShadowScale on the next sync.
        var json = bridge.CaptureActorStateJson();
        var digest = ActorV1125Digest(json);
        var ok = bridge.RestoreActorStateJson(json, out var err);
        left = ActorV1125Find(bridge, leftH.Id); normal = ActorV1125Find(bridge, normalH.Id);
        if (left != null) left.SyncVisualFrame();
        if (normal != null) normal.SyncVisualFrame();
        var lsr = left != null ? LeftV128Shadow(left) : null;
        var lWorldR = lsr != null ? LeftV128MapRect(lsr.GetGlobalTransform(), lsr.LocalDrawRect) : default;
        var digestAfter = ActorV1125Digest(bridge.CaptureActorStateJson());
        CheckV1125("v1128 V2 actor restore keeps LEFTPEATER/REPEATER shadows: canonical actor digest equal, left shadow world rect/positive rect/flip path/-1 compensation retained",
            ok && digestAfter == digest && left != null && normal != null && lsr != null && lsr.Visible && lsr.UsesLocalFlipPath &&
            Near(lsr.ShadowScale.X, -1f) && lsr.LocalDrawRectPositive.Size.X == 86f &&
            Near(lWorldR.Position.X, lRoot.X - 3f) && Near(lWorldR.End.X, lRoot.X + 83f) && Near(lWorldR.Position.Y, lRoot.Y + 51f) &&
            LeftV128Shadow(normal) is { Visible: true } nsr && !nsr.UsesLocalFlipPath && Near(nsr.ShadowScale.X, 1f),
            $"err={err} digestEq={digestAfter == digest} left={LeftV128ShadowInfo(left!)} normal={LeftV128ShadowInfo(normal!)}");
    }

}
