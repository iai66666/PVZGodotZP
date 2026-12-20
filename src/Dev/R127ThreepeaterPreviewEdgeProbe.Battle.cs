using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

public partial class R127ThreepeaterPreviewEdgeProbe
{
    private static string PType(BattleProjectile p) => p is ThreepeaterPeaProjectile ? "ThreepeaterPea" : p.GetType().Name;

    private async Task PartEdgeAsync()
    {
        L("=== PART B: 3-3 real-window edge-lane compensation (top row 0 / bottom row 5 / interior row 2) ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(23).Definition.SeedBank.Chooser!.Pool;
        await RunEdgeVolleyAsync("top_row0", "3-3", 23, pool, Picks33, 1, 0, new[] { 1, 0 }, new[] { 1, 0, 0 }, "r127_edge_top");
        await RunEdgeVolleyAsync("bottom_row5", "3-3", 23, pool, Picks33, 1, 5, new[] { 4, 5 }, new[] { 5, 5, 4 }, "r127_edge_bottom");
        // 3-3 is a pool board: rows 2/3 are water. Use the other interior land row 4 (neighbours 5 and 3).
        await RunEdgeVolleyAsync("interior_row4", "3-3", 23, pool, Picks33, 1, 4, new[] { 3, 4, 5 }, new[] { 5, 4, 3 }, "r127_edge_mid");
        await BoundaryFlightAsync();
    }

    private async Task RunEdgeVolleyAsync(string name, string levelId, int ordinal, IReadOnlyList<string> pool,
        IReadOnlyList<string> picks, int col, int row, int[] targetRows, int[] expectedRows, string profileName)
    {
        L("--- edge case " + name + " plant=(" + col + "," + row + ") targetRows=[" + string.Join(",", targetRows) + "] expectedRows=[" + string.Join(",", expectedRows) + "] ---");
        var (scene, rt) = await BootBattleAsync(levelId, ordinal, pool, picks, profileName);
        var terrain = rt.Plan.Terrain;
        var rows = rt.Plan.Rows;
        Check(name + ": 6-row pool board / THREEPEATER card available", rows == 6 && Slot(rt, "THREEPEATER") >= 0);

        var beforeIds = rt.Projectiles.Select(p => p.Id).ToHashSet();
        var reqMark = rt.ProjectileRequests.Count;
        var eventMark = rt.ActorEvents.Count;
        var cueMark = rt.Audio.CueLog.Count;

        Check(name + ": plant THREEPEATER at col " + col + " row " + row, Plant(rt, "THREEPEATER", col, row));
        var (handle, state) = await WaitPlantAsync(rt, col, row);
        var node = ActorNode(scene, handle);
        var sprite = node?.Sprite;
        Check(name + ": plant state/node/sprite at grid origin, x=" + BoardGeometry.GridToPixelX(col) + " y=" + BoardGeometry.GridToPixelY(col, row, terrain),
            state != null && MathF.Abs(state.X - BoardGeometry.GridToPixelX(col)) < 0.01f && MathF.Abs(state.Y - BoardGeometry.GridToPixelY(col, row, terrain)) < 0.01f && state.Row == row && sprite is { ExtraHeads.Count: 3 },
            "state=" + state?.X + "," + state?.Y + " row=" + state?.Row + " heads=" + span3(sprite));
        if (state == null || sprite == null) { scene.QueueFree(); await Frames(2); return; }

        var targets = new List<(int Row, long Handle, ActorInstance? State)>();
        foreach (var tr in targetRows)
        {
            var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, tr);
            if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
            targets.Add((tr, zh, zs));
            Check(name + ": frozen Z_01 target spawned on row " + tr + " at x=650 with probe Health 1000", zh != 0 && zs != null && zs.Row == tr && zs.Health == 1000, "x=" + zs?.X + " hp=" + zs?.Health);
        }
        await Frames(2);

        // sanity: before the shot no other projectiles and all targets at 1000
        Check(name + ": no stray projectiles before the volley", rt.Projectiles.Count == 0 && rt.ProjectileRequests.Count == reqMark, "projectiles=" + rt.Projectiles.Count);

        state.AttackCooldown = 1;
        var steps = 0;
        while (steps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        Check(name + ": exactly 3 new SpawnProjectile requests appear on the volley (release step " + steps + ")",
            reqs.Count == 3, "count=" + reqs.Count + " requests=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":vx" + F(q.VelocityX) + ":dv" + F(q.VelocityY) + ":so" + F(q.ShadowOffsetY) + ":tp" + q.ThreepeaterMotion)) + "]");
        Check(name + ": request rows = [" + string.Join(",", expectedRows) + "] in attached-head fire order (head1 rowBelow, head2 centre, head3 rowAbove); every row is on-board [0," + rows + ")",
            reqs.Count == 3 && reqs.Select(q => q.Row).SequenceEqual(expectedRows) && reqs.All(q => q.Row >= 0 && q.Row < rows),
            "rows=[" + string.Join(",", reqs.Select(q => q.Row)) + "]");
        var originOk = reqs.All(q => MathF.Abs(q.X - (state.X + 45f)) < 0.001f && MathF.Abs(q.Y - (state.Y + 10f)) < 0.001f &&
                                     MathF.Abs(q.VelocityX - 3.33f) < 0.0001f && q.Damage == 20 && q.ProjectileId == "PEA" && q.OwnerActorId == (int)handle);
        Check(name + ": all 3 requests share the original origin (mX+45,mY+10)=(" + F(state.X + 45f) + "," + F(state.Y + 10f) + "), speed 3.33, damage 20, PEA", originOk && reqs.Count == 3,
            "origin=" + state.X + "+45," + state.Y + "+10");

        var straightExpected = expectedRows.Select(r => r == row).ToArray();
        var kindOk = reqs.Count == 3 && Enumerable.Range(0, 3).All(i => reqs[i].ThreepeaterMotion == !straightExpected[i]);
        Check(name + ": out-of-bounds lane compensated through the row==actor.Row branch: " + expectedRows.Count(r => r == row) + " straight SpawnProjectileRequest(s) (ThreepeaterMotion=false, velY 0, shadow 0) on row " + row +
              " + " + expectedRows.Count(r => r != row) + " MOTION_THREEPEATER off-row request(s)", kindOk &&
            Enumerable.Range(0, 3).Where(i => straightExpected[i]).All(i => reqs[i].VelocityY == 0f && reqs[i].ShadowOffsetY == 0f && !reqs[i].ThreepeaterMotion) &&
            Enumerable.Range(0, 3).Where(i => !straightExpected[i]).All(i => reqs[i].ThreepeaterMotion && MathF.Abs(MathF.Abs(reqs[i].VelocityY) - 3f) < 0.0001f && MathF.Abs(MathF.Abs(reqs[i].ShadowOffsetY) - 80f) < 0.0001f && MathF.Abs(reqs[i].VelocityYDecay - 0.97f) < 0.0001f),
            string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP vy" + F(q.VelocityY) + " sh" + F(q.ShadowOffsetY) + " decay" + FF(q.VelocityYDecay) : "STRAIGHT"))));
        var straightIdx = Enumerable.Range(0, 3).Where(i => straightExpected[i]).ToList();
        if (straightIdx.Count == 2)
        {
            Check(name + ": the two same-row straight requests are two separate list entries with byte-identical fields (not one double-damage pea)",
                reqs[straightIdx[0]].Equals(reqs[straightIdx[1]]) && reqs.Count == 3, "idx=" + string.Join(",", straightIdx));
        }

        var fresh = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
        var types = string.Join(",", fresh.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id));
        Check(name + ": real runtime holds exactly 3 fresh BattleProjectile objects with distinct ids (" + types + ")",
            fresh.Count == 3 && fresh.Select(p => p.Id).Distinct().Count() == 3 && fresh.Select(p => p.Row).SequenceEqual(expectedRows),
            "ids=" + string.Join(",", fresh.Select(p => p.Id)) + " rows=" + string.Join(",", fresh.Select(p => p.Row)));
        Check(name + ": projectile types match the requests: straight positions are exact PeaProjectile (not ThreepeaterPea); off-row positions are ThreepeaterPeaProjectile",
            fresh.Count == 3 && Enumerable.Range(0, 3).All(i => (fresh[i].GetType() == typeof(ThreepeaterPeaProjectile)) == !straightExpected[i]) && fresh.All(p => p.Damage == 20),
            "types=" + string.Join(",", fresh.Select(p => p.GetType().Name)));
        Check(name + ": first same-tick motion step visible: all X = mX+45+3.33=" + F(state.X + 45f + 3.33f) + "; the straight peas stay at Y=mY+10=" + F(state.Y + 10f) + " and are pixel-identical in X/Y/velocity",
            fresh.Count == 3 && fresh.All(p => MathF.Abs(p.X - (state.X + 45f + 3.33f)) < 0.02f) &&
            Enumerable.Range(0, 3).Where(i => straightExpected[i]).All(i => MathF.Abs(fresh[i].Y - (state.Y + 10f)) < 0.001f && MathF.Abs(fresh[i].VelocityX - 3.33f) < 0.0001f) &&
            (straightIdx.Count != 2 || (fresh[straightIdx[0]].X == fresh[straightIdx[1]].X && fresh[straightIdx[0]].Y == fresh[straightIdx[1]].Y && fresh[straightIdx[0]].VelocityX == fresh[straightIdx[1]].VelocityX && fresh[straightIdx[0]].Damage == fresh[straightIdx[1]].Damage)),
            string.Join(";", fresh.Select(p => "r" + p.Row + " (" + F(p.X) + "," + F(p.Y) + ") vx" + F(p.VelocityX))));
        var offFresh = fresh.Where(p => p is ThreepeaterPeaProjectile).ToList();
        Check(name + ": off-row projectile moves vertically on the first tick (" + string.Join(",", offFresh.Select(p => F(p.Y - (state.Y + 10f)))) + " from origin), straight ones do not",
            offFresh.Count == expectedRows.Count(r => r != row) && offFresh.All(p => MathF.Abs(MathF.Abs(p.Y - (state.Y + 10f)) - 3.0f) < 0.02f),
            "offRows=" + string.Join(",", offFresh.Select(p => p.Row + "@" + F(p.Y))));

        var shots = rt.ActorEvents.Skip(eventMark).Where(e => e.Kind == "Shot" && e.ActorId == (int)handle).ToList();
        var shootCues = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "shoot");
        Check(name + ": 3 Shot events on the same release tick (Value=34), 3 shoot cues (one per head/projectile)", shots.Count == 3 && shots.All(e => e.Value == 34) && shootCues == 3,
            "shots=" + shots.Count + " values=[" + string.Join(",", shots.Select(e => e.Value)) + "] shootCues=" + shootCues);
        Check(name + ": source cadence unchanged: ShotTick=34 (Counter-1), ShotActive true", state.ShotTick == 34 && state.ShotActive, "tick=" + state.ShotTick + " active=" + state.ShotActive);

        var heads = sprite.ExtraHeads;
        var headAnims = string.Join(",", heads.Select(h => h.CurrentAnimation?.Name));
        var shootingOk = heads.Count == 3 && heads[0].CurrentAnimation?.Name == "anim_shooting1" && heads[1].CurrentAnimation?.Name == "anim_shooting2" && heads[2].CurrentAnimation?.Name == "anim_shooting3";
        Check(name + ": ALL THREE attached heads play anim_shooting1/2/3 on this release tick (r127: the compensated out-of-bounds head is no longer idle)", shootingOk, "heads=" + headAnims);
        Check(name + ": the 3 head shooting clips are in lock-step at ShotTick 34: same source cursor 34*20/100=6.8, same speed, equal blend counter (all consumed 10 blend ticks together -> 0)",
            heads[0].MaxBlendCounter == heads[1].MaxBlendCounter && heads[1].MaxBlendCounter == heads[2].MaxBlendCounter &&
            MathF.Abs(heads[0].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[1].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[2].Cursor - 6.8f) < 0.005f &&
            MathF.Abs(heads[0].Speed - heads[1].Speed) < 1e-4f && MathF.Abs(heads[0].Speed - heads[2].Speed) < 1e-4f,
            "cursors=" + string.Join(",", heads.Select(h => F(h.Cursor))) + " speeds=" + string.Join(",", heads.Select(h => F(h.Speed))) + " blend=" + string.Join(",", heads.Select(h => h.MaxBlendCounter)));
        // Probe-only: after the volley was observed, stop this shooter from launching a second
        // cycle while the real flight/collision of these three projectiles is being observed.
        state.AttackCooldown = 1000000;
        L("VOL " + name + " tick=" + rt.Tick + " reqs=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP" : "S"))) + "] headAnims=" + headAnims + " worldZ=" + node?.ZIndex);
        await CaptureAsync("edge_" + name + "_volley");

        // ---- wait for the real collision pipeline: HP must fall exactly 20 per projectile
        var initialHp = 1000;
        var lastHp = targets.ToDictionary(t => t.Row, t => initialHp);
        var changeLog = targets.ToDictionary(t => t.Row, t => new List<(int Step, int Hp)>());
        var damageMark = rt.ActorEvents.Count;
        var hitSteps = 0;
        while (hitSteps++ < 500)
        {
            rt.Step();
            foreach (var t in targets)
            {
                var hp = t.State!.Health;
                if (hp != lastHp[t.Row]) { changeLog[t.Row].Add((hitSteps, hp)); lastHp[t.Row] = hp; }
            }
            if (targets.All(t => t.State!.Health <= initialHp - 20 * expectedRows.Count(r => r == t.Row))) break;
        }
        foreach (var t in targets)
        {
            var wantHits = expectedRows.Count(r => r == t.Row);
            var log = changeLog[t.Row];
            var dmg = rt.ActorEvents.Skip(damageMark).Where(e => e.Kind == "Damaged" && e.ActorId == (int)t.Handle).Select(e => e.Value).ToList();
            Check(name + ": row " + t.Row + " zombie HP 1000 -> " + (initialHp - 20 * wantHits) + " exactly (" + wantHits + " x 20 real projectile damage)",
                t.State!.Health == initialHp - 20 * wantHits, "hp=" + t.State.Health + " changes=[" + string.Join(" ", log.Select(l => "t" + l.Step + ":" + l.Hp)) + "]");
            Check(name + ": row " + t.Row + " zombie got " + wantHits + " separate Damaged event(s) of 20 (each pea hits once; extra straight pea is never one 40-damage double hit)",
                dmg.Count == wantHits && dmg.All(v => v == 20), "events=[" + string.Join(",", dmg) + "]");
            if (wantHits == 2)
            {
                Check(name + ": row " + t.Row + " two straight peas hit in the SAME tick, a single -40 HP step (overlapped but independently counted)",
                    log.Count == 1 && log[0].Hp == initialHp - 40, "changes=[" + string.Join(" ", log.Select(l => "t" + l.Step + ":" + l.Hp)) + "]");
            }
        }
        Check(name + ": all 3 real projectiles were consumed by their hits (runtime projectile list empty, no linger)", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        await CaptureAsync("edge_" + name + "_after_hit");

        // no extra damage after the volley: projectiles are gone (hit once only)
        var afterHp = targets.ToDictionary(t => t.Row, t => t.State!.Health);
        for (var i = 0; i < 40; i++) rt.Step();
        var afterHpNow = string.Join(",", targets.Select(t => "r" + t.Row + "=" + t.State!.Health));
        Check(name + ": next 40 ticks add no further damage (each projectile hit exactly once); HP stays [" + string.Join(",", afterHp.Select(kv => "r" + kv.Key + "=" + kv.Value)) + "]",
            targets.All(t => t.State!.Health == afterHp[t.Row]) && rt.Projectiles.Count == 0,
            "now=[" + afterHpNow + "] projectiles=" + rt.Projectiles.Count + " requests=" + rt.ProjectileRequests.Count + " shotTick=" + state.ShotTick + " active=" + state.ShotActive + " cooldown=" + state.AttackCooldown);
        Check(name + ": shot clip completes normally: ShotActive false", !state.ShotActive, "shotTick=" + state.ShotTick);

        scene.QueueFree();
        await Frames(3);
    }

    private static string span3(ActorSprite? s) => s == null ? "null" : string.Join(",", s.ExtraHeads.Select(h => h.CurrentAnimation?.Name));

    private async Task BoundaryFlightAsync()
    {
        L("--- boundary flight: top-row volley with targets removed after release; all 3 (2 straight + 1 TP) expire at the real window ---");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(23).Definition.SeedBank.Chooser!.Pool;
        var (scene, rt) = await BootBattleAsync("3-3", 23, pool, Picks33, "r127_boundary");
        var reqMark = rt.ProjectileRequests.Count;
        Check("BND plant THREEPEATER at (1,0)", Plant(rt, "THREEPEATER", 1, 0));
        var (handle, state) = await WaitPlantAsync(rt, 1, 0);
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, 1);
        if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
        Check("BND target in row 1 triggers the volley", zh != 0 && state != null);
        if (state == null) { scene.QueueFree(); await Frames(2); return; }
        state.AttackCooldown = 1;
        var steps = 0;
        while (steps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var fresh = rt.Projectiles.ToList();
        var ids = fresh.Select(p => p.Id).ToList();
        var window = rt.ProjectileWindow;
        L("BOUNDARY_START tag=" + _tag + " windowLeft=" + F(window.Left) + " windowRight=" + F(window.Right) + " ids=[" + string.Join(",", ids) + "] types=[" + string.Join(",", fresh.Select(PType)) + "] rows=[" + string.Join(",", fresh.Select(p => p.Row)) + "]");
        Check("BND 3 fresh projectiles exist (2 straight row0 + 1 Threepeater row1) before targets are removed", fresh.Count == 3 && fresh.Select(p => p.Row).SequenceEqual(new[] { 1, 0, 0 }), "count=" + fresh.Count);
        // Prevent any later volley while the boundary flight is observed.
        state.AttackCooldown = 1000000;
        KillAllZombies(rt);
        var maxX = ids.ToDictionary(i => i, i => float.MinValue);
        var minAge = ids.ToDictionary(i => i, i => 0);
        var guard = 0;
        while (guard++ < 900 && ids.Any(id => rt.Projectiles.Any(p => p.Id == id)))
        {
            rt.Step();
            foreach (var p in rt.Projectiles)
                if (maxX.ContainsKey(p.Id)) { maxX[p.Id] = MathF.Max(maxX[p.Id], p.X); minAge[p.Id] = p.AgeTicks; }
        }
        var remaining = rt.Projectiles.Count(p => ids.Contains(p.Id));
        L("BOUNDARY_END tag=" + _tag + " steps=" + guard + " remaining=" + remaining + " maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND after targets are removed all 3 projectiles fly out and expire normally (no hang / exception; remaining=0)", remaining == 0 && guard < 900, "steps=" + guard + " remaining=" + remaining);
        Check("BND each projectile was alive to within one motion tick of the real despawn right edge (" + F(window.Right) + ") and none crossed it while still listed",
            ids.All(i => maxX[i] <= window.Right + 0.01f && maxX[i] > window.Right - 3.4f), "maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND the two overlapped straight peas expire as two independent projectiles (two ids both reach the right edge)", ids.Count == 3 && ids.Distinct().Count() == 3);
        scene.QueueFree();
        await Frames(3);
    }

    private async Task PartTorchwoodAsync()
    {
        L("=== PART C: 3-10 TORCHWOOD conversion of the compensated straight pea ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(30).Definition.SeedBank.Chooser!.Pool;
        var (scene, rt) = await BootBattleAsync("3-10", 30, pool, Picks310, "r127_torchwood");
        var slot = Slot(rt, "THREEPEATER");
        var twSlot = Slot(rt, "TORCHWOOD");
        Check("C1 3-10 chooser includes THREEPEATER + TORCHWOOD cards in the battle bank (six picks)", slot >= 0 && twSlot >= 0 && rt.BattleCards.Count == 6, "cards=" + string.Join(",", rt.BattleCards.Select(c => c.SeedId)));
        var reqMark = rt.ProjectileRequests.Count;
        Check("C2 plant THREEPEATER at (1,0)", Plant(rt, "THREEPEATER", 1, 0));
        var (h3, p3) = await WaitPlantAsync(rt, 1, 0);
        Check("C3 plant TORCHWOOD at (3,0), x=" + BoardGeometry.GridToPixelX(3), Plant(rt, "TORCHWOOD", 3, 0));
        // WaitPlant looks for the non-base plant at its cell; torchwood is at col3 row0
        long twh = 0; ActorInstance? tw = null;
        for (var i = 0; i < 60 && tw == null; i++) { rt.Step(); (twh, tw) = PlantAt(rt, 3, 0); }
        Check("C4 TORCHWOOD actor present at (3,0) with torchwood component", tw != null && tw.Definition.HasComponent("torchwood"), "handle=" + twh + " x=" + tw?.X);
        if (p3 == null || tw == null) { scene.QueueFree(); await Frames(2); return; }

        var targets = new List<(int Row, long Handle, ActorInstance? State)>();
        foreach (var tr in new[] { 0, 1 })
        {
            var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, tr);
            if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
            targets.Add((tr, zh, zs));
        }
        Check("C5 two frozen Z_01 targets at x=650 rows 0 and 1, Health 1000", targets.All(t => t.Handle != 0 && t.State != null && t.State.Health == 1000));
        await Frames(2);

        p3.AttackCooldown = 1;
        var steps = 0;
        while (steps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        var fresh = rt.Projectiles.ToList();
        Check("C6 top-row volley: 3 requests rows [1,0,0] with two straight requests on row 0 (one centre + one compensated)", reqs.Count == 3 && reqs.Select(q => q.Row).SequenceEqual(new[] { 1, 0, 0 }) && reqs.Count(q => !q.ThreepeaterMotion) == 2,
            "rows=" + string.Join(",", reqs.Select(q => q.Row)) + " straight=" + reqs.Count(q => !q.ThreepeaterMotion));
        var peaReqIds = reqs.Select((q, i) => (q, i)).Where(t => !t.q.ThreepeaterMotion).Select(t => t.i).ToList();
        var straightIds = fresh.Where(p => p.GetType() == typeof(PeaProjectile)).Select(p => p.Id).OrderBy(v => v).ToList();
        Check("C7 right after volley the row-0 straight projectiles are still plain PeaProjectile (not yet at TORCHWOOD); row-1 off-row pea is ThreepeaterPeaProjectile",
            fresh.Count == 3 && fresh.Count(p => p.GetType() == typeof(PeaProjectile)) == 2 && fresh.Count(p => p is ThreepeaterPeaProjectile) == 1 &&
            fresh.Where(p => p.GetType() == typeof(PeaProjectile)).All(p => p.Row == 0) && fresh.Single(p => p is ThreepeaterPeaProjectile).Row == 1,
            "types=" + string.Join(",", fresh.Select(p => "r" + p.Row + ":" + p.GetType().Name)));
        await CaptureAsync("torchwood_volley_before_convert");
        var straightIdsBefore = fresh.Where(p => p.GetType() == typeof(PeaProjectile)).Select(p => p.Id).ToList();
        p3.AttackCooldown = 1000000; // probe-only: observe this one volley's conversion + flight only
        var cueMark = rt.Audio.CueLog.Count;

        // run until the two row-0 straight peas have crossed TORCHWOOD and been converted
        var convertSteps = 0;
        var sawConversion = false;
        while (convertSteps++ < 200)
        {
            rt.Step();
            var row0 = rt.Projectiles.Where(p => p.Row == 0).ToList();
            if (row0.Count == 2 && row0.All(p => p is FirePeaProjectile)) { sawConversion = true; break; }
        }
        var afterConvert = rt.Projectiles.ToList();
        var fire = afterConvert.Where(p => p is FirePeaProjectile).ToList();
        var three = afterConvert.Where(p => p is ThreepeaterPeaProjectile).ToList();
        Check("C8 TORCHWOOD converts BOTH row-0 straight peas (centre + compensated extra) to FirePeaProjectile in the same tick; no plain straight pea remains", sawConversion && fire.Count == 2,
            "steps=" + convertSteps + " types=" + string.Join(",", afterConvert.Select(p => "r" + p.Row + ":" + PType(p))));
        Check("C9 converted fireballs keep the two original straight projectile ids (same Id, position, velocity: each converts independently)", fire.Count == 2 && fire.Select(p => p.Id).OrderBy(v => v).SequenceEqual(straightIdsBefore.OrderBy(v => v)),
            "before=[" + string.Join(",", straightIdsBefore) + "] after=[" + string.Join(",", fire.Select(p => p.Id)) + "]");
        Check("C10 the off-row ThreepeaterPea on row 1 is NOT Torchwood-convertible and stays ThreepeaterPeaProjectile (MOTION_THREEPEATER)", three.Count == 1 && !three[0].CanConvertAtTorchwood && three[0].Motion == ProjectileMotionKind.Threepeater,
            "three=" + three.Count + " motion=" + three.FirstOrDefault()?.Motion);
        var fireCues = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
        Check("C11 two firepea conversion cues (one per straight pea; the off-row pea does not convert)", fireCues == 2, "firepeaCues=" + fireCues);
        await CaptureAsync("torchwood_converted_two_fireballs");

        // hit outcomes: two 40-damage fireball direct hits on row0 + one 20 off-row pea on row1
        var hpLog = targets.ToDictionary(t => t.Row, t => new List<int> { 1000 });
        var hitSteps = 0;
        while (hitSteps++ < 600)
        {
            rt.Step();
            foreach (var t in targets)
                if (t.State!.Health != hpLog[t.Row][^1]) hpLog[t.Row].Add(t.State.Health);
            if (targets[0].State!.Health <= 1000 - 80 && targets[1].State!.Health <= 1000 - 20) break;
        }
        Check("C12 row0 target HP 1000 -> 920: two converted fireballs each hit once for 40 (compensated extra straight pea became a second fireball)", targets[0].State!.Health == 920,
            "hp=" + targets[0].State.Health + " history=[" + string.Join(",", hpLog[0]) + "] steps=" + hitSteps);
        Check("C13 row1 target HP 1000 -> 980: the single off-row ThreepeaterPea still hits for 20 (not converted)", targets[1].State!.Health == 980,
            "hp=" + targets[1].State.Health + " history=[" + string.Join(",", hpLog[1]) + "]");
        Check("C14 all projectiles consumed by their hits after conversion", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        await CaptureAsync("torchwood_after_hit");

        scene.QueueFree();
        await Frames(3);
    }
}
