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
    private const int EdgeDelayTicks = 6;
    private static string PType(BattleProjectile p) => p is ThreepeaterPeaProjectile ? "ThreepeaterPea" : p.GetType().Name;

    private async Task PartEdgeAsync()
    {
        L("=== PART B: 3-3 real-window edge-lane compensation with r127b 6-tick delayed compensated straight (top row0 / bottom row5 / interior row4) ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(23).Definition.SeedBank.Chooser!.Pool;
        await RunEdgeVolleyAsync("top_row0", "3-3", 23, pool, Picks33, 1, 0, new[] { 1, 0 },
            new[] { 1, 0 }, new[] { 1, 0, 0 }, 0, "r127_edge_top");
        await RunEdgeVolleyAsync("bottom_row5", "3-3", 23, pool, Picks33, 1, 5, new[] { 4, 5 },
            new[] { 5, 4 }, new[] { 5, 4, 5 }, 5, "r127_edge_bottom");
        // 3-3 is a pool board: rows 2/3 are water. Use the other interior land row 4.
        await RunEdgeVolleyAsync("interior_row4", "3-3", 23, pool, Picks33, 1, 4, new[] { 3, 4, 5 },
            new[] { 5, 4, 3 }, new[] { 5, 4, 3 }, -1, "r127_edge_mid");
        await BoundaryFlightAsync();
    }

    private async Task RunEdgeVolleyAsync(string name, string levelId, int ordinal, IReadOnlyList<string> pool,
        IReadOnlyList<string> picks, int col, int row, int[] targetRows, int[] immediateRows, int[] finalRows,
        int delayedRow, string profileName)
    {
        L("--- edge case " + name + " plant=(" + col + "," + row + ") targetRows=[" + string.Join(",", targetRows) +
          "] immediateRows=[" + string.Join(",", immediateRows) + "] finalRows=[" + string.Join(",", finalRows) +
          "] delayedRow=" + delayedRow + " ---");
        var (scene, rt) = await BootBattleAsync(levelId, ordinal, pool, picks, profileName);
        var terrain = rt.Plan.Terrain;
        var rows = rt.Plan.Rows;
        var hasDelay = delayedRow >= 0;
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
        var shooter = state.GetComponent<ShooterComponent>();
        Check(name + ": shooter component reads data shooter.edgeCompensationDelayTicks=6 (100 Hz ticks = 60 ms)",
            shooter != null && shooter.EdgeCompensationDelayTicks == EdgeDelayTicks, "delay=" + shooter?.EdgeCompensationDelayTicks);

        var targets = new List<(int Row, long Handle, ActorInstance? State)>();
        foreach (var tr in targetRows)
        {
            var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, tr);
            if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
            targets.Add((tr, zh, zs));
            Check(name + ": frozen Z_01 target spawned on row " + tr + " at x=650 with probe Health 1000", zh != 0 && zs != null && zs.Row == tr && zs.Health == 1000, "x=" + zs?.X + " hp=" + zs?.Health);
        }
        await Frames(2);

        Check(name + ": no stray projectiles before the volley", rt.Projectiles.Count == 0 && rt.ProjectileRequests.Count == reqMark, "projectiles=" + rt.Projectiles.Count);

        state.AttackCooldown = 1;
        var steps = 0;
        while (steps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var volleyTick = rt.Tick;
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        var straightExpected = immediateRows.Select(r => r == row).ToArray();
        Check(name + " r127b: release tick has ONLY the " + immediateRows.Length + " immediate pea(s) rows=[" + string.Join(",", immediateRows) + "]; the compensated straight (row " + delayedRow + ") is NOT spawned yet",
            reqs.Count == immediateRows.Length && reqs.Select(q => q.Row).SequenceEqual(immediateRows) &&
            (hasDelay ? shooter!.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == EdgeDelayTicks : shooter!.PendingEdgeShotCount == 0),
            "requests=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":vx" + F(q.VelocityX) + ":dv" + F(q.VelocityY) + ":so" + F(q.ShadowOffsetY) + ":tp" + q.ThreepeaterMotion)) + "] pending=" + shooter?.PendingEdgeShotCount + " remaining=" + shooter?.PendingEdgeShotTicksRemaining);
        if (reqs.Count != immediateRows.Length) { scene.QueueFree(); await Frames(2); return; }
        var originOk = reqs.All(q => MathF.Abs(q.X - (state.X + 45f)) < 0.001f && MathF.Abs(q.Y - (state.Y + 10f)) < 0.001f &&
                                     MathF.Abs(q.VelocityX - 3.33f) < 0.0001f && q.Damage == 20 && q.ProjectileId == "PEA" && q.OwnerActorId == (int)handle);
        Check(name + ": all immediate requests share the original origin (mX+45,mY+10)=(" + F(state.X + 45f) + "," + F(state.Y + 10f) + "), speed 3.33, damage 20, PEA", originOk,
            "origin=" + state.X + "+45," + state.Y + "+10");
        Check(name + ": immediate types: " + straightExpected.Count(b => b) + " straight SpawnProjectileRequest on row " + row + " + " + straightExpected.Count(b => !b) + " MOTION_THREEPEATER off-row request(s); off-row keeps velY/shadows/decay",
            Enumerable.Range(0, reqs.Count).All(i => reqs[i].ThreepeaterMotion == !straightExpected[i]) &&
            Enumerable.Range(0, reqs.Count).Where(i => straightExpected[i]).All(i => reqs[i].VelocityY == 0f && reqs[i].ShadowOffsetY == 0f) &&
            Enumerable.Range(0, reqs.Count).Where(i => !straightExpected[i]).All(i => reqs[i].ThreepeaterMotion && MathF.Abs(MathF.Abs(reqs[i].VelocityY) - 3f) < 0.0001f && MathF.Abs(MathF.Abs(reqs[i].ShadowOffsetY) - 80f) < 0.0001f && MathF.Abs(reqs[i].VelocityYDecay - 0.97f) < 0.0001f),
            string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP vy" + F(q.VelocityY) + " sh" + F(q.ShadowOffsetY) + " decay" + FF(q.VelocityYDecay) : "STRAIGHT"))));

        var fresh = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
        var types = string.Join(",", fresh.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id));
        Check(name + " r127b: real runtime holds exactly " + immediateRows.Length + " fresh BattleProjectile(s) at the release tick (" + types + "); no delayed object exists yet",
            fresh.Count == immediateRows.Length && fresh.Select(p => p.Id).Distinct().Count() == immediateRows.Length && fresh.Select(p => p.Row).SequenceEqual(immediateRows),
            "ids=" + string.Join(",", fresh.Select(p => p.Id)) + " rows=" + string.Join(",", fresh.Select(p => p.Row)));
        Check(name + ": immediate projectile types match requests (straight positions exact PeaProjectile; off-row ThreepeaterPeaProjectile), damage 20 each",
            Enumerable.Range(0, fresh.Count).All(i => (fresh[i].GetType() == typeof(ThreepeaterPeaProjectile)) == !straightExpected[i]) && fresh.All(p => p.Damage == 20),
            "types=" + string.Join(",", fresh.Select(p => p.GetType().Name)));
        var straightIdx = Enumerable.Range(0, fresh.Count).Where(i => straightExpected[i]).ToList();
        var immediateStraight = straightIdx.Count > 0 ? fresh[straightIdx[0]] : null;
        Check(name + ": first same-tick motion step: all X = mX+45+3.33=" + F(state.X + 45f + 3.33f) + "; immediate straight Y=mY+10",
            fresh.All(p => MathF.Abs(p.X - (state.X + 45f + 3.33f)) < 0.02f) &&
            straightIdx.All(i => MathF.Abs(fresh[i].Y - (state.Y + 10f)) < 0.001f && MathF.Abs(fresh[i].VelocityX - 3.33f) < 0.0001f),
            string.Join(";", fresh.Select(p => "r" + p.Row + " (" + F(p.X) + "," + F(p.Y) + ") vx" + F(p.VelocityX))));
        var offFresh = fresh.Where(p => p is ThreepeaterPeaProjectile).ToList();
        Check(name + ": off-row pea already moved vertically on the first tick (" + string.Join(",", offFresh.Select(p => F(p.Y - (state.Y + 10f)))) + " from origin); straight ones did not",
            offFresh.Count == immediateRows.Count(r => r != row) && offFresh.All(p => MathF.Abs(MathF.Abs(p.Y - (state.Y + 10f)) - 3.0f) < 0.02f),
            "offRows=" + string.Join(",", offFresh.Select(p => p.Row + "@" + F(p.Y))));

        int ShotCount(int mark) => rt.ActorEvents.Skip(mark).Count(e => e.Kind == "Shot" && e.ActorId == (int)handle);
        List<int> ShotValues(int mark) => rt.ActorEvents.Skip(mark).Where(e => e.Kind == "Shot" && e.ActorId == (int)handle).Select(e => e.Value).ToList();
        int ShootCues(int mark) => rt.Audio.CueLog.Skip(mark).Count(c => c == "shoot");
        Check(name + ": release tick has " + immediateRows.Length + " independent Shot events (Value=34) and " + immediateRows.Length + " shoot cues",
            ShotCount(eventMark) == immediateRows.Length && ShotValues(eventMark).All(v => v == 34) && ShootCues(cueMark) == immediateRows.Length,
            "shots=" + ShotCount(eventMark) + " values=[" + string.Join(",", ShotValues(eventMark)) + "] shootCues=" + ShootCues(cueMark));
        Check(name + ": source cadence unchanged: ShotTick=34 (Counter-1), ShotActive true", state.ShotTick == 34 && state.ShotActive, "tick=" + state.ShotTick + " active=" + state.ShotActive);
        if (name == "top_row0")
        {
            // r127b save/replay note: the mid-level snapshot stores seed+actions only (no raw
            // actor/component fields). Capturing it inside the pending window still works and the
            // v1 JSON round-trips unchanged; a replay re-derives the same 100 Hz countdown.
            var snapOk = rt.TryCaptureMidlevelSnapshot(out var snap, out var snapErr);
            var json = snapOk ? LevelRuntime.SerializeMidlevelSnapshot(snap!) : string.Empty;
            LevelMidlevelSnapshot? snapRead = null;
            var parsedOk = snapOk && LevelRuntime.TryParseMidlevelSnapshot(json, out snapRead, out _);
            Check("r127b snapshot: mid-level capture/serialize/parse inside the pending delay window succeeds (v1 schema unchanged; seed+actions summary; pending is derived from deterministic 100 Hz replay)",
                snapOk && parsedOk && snapRead!.TargetTick == rt.Tick && snapRead.Seed == rt.Seed && snapRead.Actions.Count == snap!.Actions.Count && snapRead.Phase == "Battle",
                "ok=" + snapOk + " parsed=" + parsedOk + " err=" + snapErr + " target=" + snap?.TargetTick + " tick=" + rt.Tick + " actions=" + snap?.Actions.Count);
        }

        var heads = sprite.ExtraHeads;
        var headAnims = string.Join(",", heads.Select(h => h.CurrentAnimation?.Name));
        Check(name + ": ALL THREE attached heads play anim_shooting1/2/3 from the release tick (r127 animation unchanged by r127b delay)",
            heads.Count == 3 && heads[0].CurrentAnimation?.Name == "anim_shooting1" && heads[1].CurrentAnimation?.Name == "anim_shooting2" && heads[2].CurrentAnimation?.Name == "anim_shooting3", "heads=" + headAnims);
        Check(name + ": the 3 head shooting clips are in lock-step at ShotTick 34: same cursor 6.8, same speed 1.667, equal blend counter 0",
            heads[0].MaxBlendCounter == heads[1].MaxBlendCounter && heads[1].MaxBlendCounter == heads[2].MaxBlendCounter &&
            MathF.Abs(heads[0].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[1].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[2].Cursor - 6.8f) < 0.005f &&
            MathF.Abs(heads[0].Speed - heads[1].Speed) < 1e-4f && MathF.Abs(heads[0].Speed - heads[2].Speed) < 1e-4f,
            "cursors=" + string.Join(",", heads.Select(h => F(h.Cursor))) + " speeds=" + string.Join(",", heads.Select(h => F(h.Speed))) + " blend=" + string.Join(",", heads.Select(h => h.MaxBlendCounter)));
        // Probe-only: after the volley was observed, stop this shooter from launching a second
        // cycle while the real flight/collision of these three projectiles is being observed.
        state.AttackCooldown = 1000000;
        L("VOL " + name + " tick=" + volleyTick + " immediate=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP" : "S"))) + "] pending=" + shooter?.PendingEdgeShotCount + " remaining=" + shooter?.PendingEdgeShotTicksRemaining + " headAnims=" + headAnims);
        await CaptureAsync("edge_" + name + "_volley_immediate");

        // ---- r127b: 5 more ticks must not release the compensated straight; tick +6 must.
        if (hasDelay)
        {
            var eventMid = rt.ActorEvents.Count;
            var cueMid = rt.Audio.CueLog.Count;
            var reqMid = rt.ProjectileRequests.Count;
            for (var i = 0; i < EdgeDelayTicks - 1; i++) rt.Step();
            Check(name + " r127b: +5 ticks after release (rt.Tick=" + rt.Tick + ") still only " + immediateRows.Length + " requests/projectiles; pending countdown 6 -> 1",
                rt.Tick == volleyTick + EdgeDelayTicks - 1 && rt.ProjectileRequests.Count == reqMid && rt.Projectiles.Count == immediateRows.Length &&
                shooter!.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == 1 && ShotCount(eventMark) == immediateRows.Length && ShootCues(cueMark) == immediateRows.Length,
                "tick=" + rt.Tick + " projectiles=" + rt.Projectiles.Count + " pending=" + shooter?.PendingEdgeShotTicksRemaining + " shots=" + ShotCount(eventMark));
            var cueBeforeDelayed = rt.Audio.CueLog.Count;
            var eventsBeforeDelayed = rt.ActorEvents.Count;
            rt.Step();
            var delayedReq = rt.ProjectileRequests.Skip(reqMid).ToList();
            var freshNow = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
            var centreReq = reqs[Array.IndexOf(immediateRows, row)];
            var delayedProj = freshNow.LastOrDefault();
            Check(name + " r127b: EXACTLY at releaseTick+6 (rt.Tick=" + rt.Tick + ") the delayed compensated straight pea appears; pending -> 0",
                rt.Tick == volleyTick + EdgeDelayTicks && delayedReq.Count == 1 && shooter!.PendingEdgeShotCount == 0 && rt.ProjectileRequests.Count == reqMark + 3 &&
                rt.Projectiles.Count == 3 && freshNow.Count == 3,
                "tick=" + rt.Tick + " newReq=[" + string.Join(";", delayedReq.Select(q => "r" + q.Row + ":tp" + q.ThreepeaterMotion + ":x" + F(q.X) + ":y" + F(q.Y))) + "] pending=" + shooter?.PendingEdgeShotCount + " proj=" + rt.Projectiles.Count);
            Check(name + " r127b: delayed request row=" + delayedRow + " is byte-identical to the centre straight request (same X/Y=mX+45,mY+10, vx 3.33, dmg 20, PEA, ThreepeaterMotion=false) — same trajectory params",
                delayedReq.Count == 1 && delayedReq[0].Equals(centreReq) && delayedReq[0].Row == row && delayedReq[0].Row == delayedRow && !delayedReq[0].ThreepeaterMotion && delayedReq[0].VelocityY == 0f && delayedReq[0].ShadowOffsetY == 0f,
                "delayed=[" + (delayedReq.Count > 0 ? "r" + delayedReq[0].Row + ":x" + F(delayedReq[0].X) + ":y" + F(delayedReq[0].Y) + ":vx" + F(delayedReq[0].VelocityX) + ":dmg" + delayedReq[0].Damage : "-") + "] centreEq=" + (delayedReq.Count == 1 && delayedReq[0].Equals(centreReq)));
            Check(name + " r127b: delayed projectile is a NEW independent PeaProjectile (distinct id, row " + delayedRow + ", first-tick X=mX+45+3.33, Y=mY+10, damage 20)",
                delayedProj != null && delayedProj.GetType() == typeof(PeaProjectile) && freshNow.Select(p => p.Id).Distinct().Count() == 3 &&
                delayedProj!.Row == delayedRow && MathF.Abs(delayedProj.X - (state.X + 45f + 3.33f)) < 0.02f && MathF.Abs(delayedProj.Y - (state.Y + 10f)) < 0.001f && delayedProj.Damage == 20,
                "delayed=" + (delayedProj == null ? "null" : PType(delayedProj!) + ":id" + delayedProj.Id + ":r" + delayedProj.Row + " (" + F(delayedProj.X) + "," + F(delayedProj.Y) + ")") + " ids=[" + string.Join(",", freshNow.Select(p => p.Id)) + "]");
            var delayedEvents = rt.ActorEvents.Skip(eventsBeforeDelayed).Where(e => e.Kind == "Shot" && e.ActorId == (int)handle).ToList();
            var delayedCues = rt.Audio.CueLog.Skip(cueBeforeDelayed).ToList();
            Check(name + " r127b: the delayed pea has its OWN Shot event and sound cue on tick+6 (Value=40 = ShotTick 34+6; shoot cue added this tick)",
                delayedEvents.Count == 1 && delayedEvents[0].Value == 40 && ShotCount(eventMark) == 3 && ShotValues(eventMark).SequenceEqual(new[] { 34, 34, 40 }) &&
                delayedCues.Count == 1 && delayedCues[0] == "shoot" && ShootCues(cueMark) == 3,
                "delayedShots=[" + string.Join(",", delayedEvents.Select(e => e.Value)) + "] all=[" + string.Join(",", ShotValues(eventMark)) + "] delayedCues=[" + string.Join(",", delayedCues) + "] allCues=" + ShootCues(cueMark) + " shotTick=" + state.ShotTick);
            Check(name + " r127b: ShotTick/ShotFrame at delayed release = 40 / 8.0 (advance happened before the pending tick), still ShotActive",
                state.ShotTick == 40 && state.ShotActive && MathF.Abs(state.ShotFrame - 8.0f) < 0.001f, "shotTick=" + state.ShotTick + " frame=" + F(state.ShotFrame));
            await CaptureAsync("edge_" + name + "_volley_delayed");
        }
        else
        {
            var reqMid = rt.ProjectileRequests.Count;
            for (var i = 0; i < EdgeDelayTicks; i++) rt.Step();
            Check(name + " r127b control: interior volley has NO pending shot; +6 ticks add no projectile (still 3 requests / 3 projectiles, Shot events all 34, 3 cues)",
                rt.Tick == volleyTick + EdgeDelayTicks && rt.ProjectileRequests.Count == reqMid && rt.Projectiles.Count == 3 && shooter!.PendingEdgeShotCount == 0 &&
                ShotCount(eventMark) == 3 && ShotValues(eventMark).SequenceEqual(new[] { 34, 34, 34 }) && ShootCues(cueMark) == 3,
                "tick=" + rt.Tick + " reqs=" + (rt.ProjectileRequests.Count - reqMark) + " proj=" + rt.Projectiles.Count + " shots=[" + string.Join(",", ShotValues(eventMark)) + "] pending=" + shooter?.PendingEdgeShotCount);
        }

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
            if (targets.All(t => t.State!.Health <= initialHp - 20 * finalRows.Count(r => r == t.Row))) break;
        }
        foreach (var t in targets)
        {
            var wantHits = finalRows.Count(r => r == t.Row);
            var log = changeLog[t.Row];
            var dmg = rt.ActorEvents.Skip(damageMark).Where(e => e.Kind == "Damaged" && e.ActorId == (int)t.Handle).Select(e => e.Value).ToList();
            Check(name + ": row " + t.Row + " zombie HP 1000 -> " + (initialHp - 20 * wantHits) + " exactly (" + wantHits + " x 20 real projectile damage)",
                t.State!.Health == initialHp - 20 * wantHits, "hp=" + t.State.Health + " changes=[" + string.Join(" ", log.Select(l => "t" + l.Step + ":" + l.Hp)) + "]");
            Check(name + ": row " + t.Row + " zombie got " + wantHits + " separate Damaged event(s) of 20 (each pea hits once; compensated straight is never one 40-damage double hit)",
                dmg.Count == wantHits && dmg.All(v => v == 20), "events=[" + string.Join(",", dmg) + "]");
            if (wantHits == 2)
            {
                Check(name + ": row " + t.Row + " two straight peas hit as TWO separate -20 HP steps, the delayed one EXACTLY 6 ticks after the immediate one",
                    log.Count == 2 && log[0].Hp == initialHp - 20 && log[1].Hp == initialHp - 40 && log[1].Step - log[0].Step == EdgeDelayTicks,
                    "changes=[" + string.Join(" ", log.Select(l => "t" + l.Step + ":" + l.Hp)) + "] (no same-tick -40 overlap)");
            }
            else if (wantHits == 1)
            {
                Check(name + ": row " + t.Row + " single pea hits once in one -20 HP step", log.Count == 1 && log[0].Hp == initialHp - 20,
                    "changes=[" + string.Join(" ", log.Select(l => "t" + l.Step + ":" + l.Hp)) + "]");
            }
        }
        Check(name + ": all 3 real projectiles were consumed by their hits (runtime projectile list empty, no linger)", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        L("HIT " + name + " " + string.Join(" | ", targets.Select(t => "r" + t.Row + "=" + t.State!.Health + "[" + string.Join(" ", changeLog[t.Row].Select(l => "t" + l.Step + ":" + l.Hp)) + "]")));
        await CaptureAsync("edge_" + name + "_after_hit");

        // no extra damage after the volley: projectiles are gone (hit once only)
        var afterHp = targets.ToDictionary(t => t.Row, t => t.State!.Health);
        var shotCountAfterHit = ShotCount(eventMark);
        for (var i = 0; i < 40; i++) rt.Step();
        var afterHpNow = string.Join(",", targets.Select(t => "r" + t.Row + "=" + t.State!.Health));
        Check(name + ": next 40 ticks add no further damage (each projectile hit exactly once); HP stays [" + string.Join(",", afterHp.Select(kv => "r" + kv.Key + "=" + kv.Value)) + "]",
            targets.All(t => t.State!.Health == afterHp[t.Row]) && rt.Projectiles.Count == 0 && ShotCount(eventMark) == shotCountAfterHit,
            "now=[" + afterHpNow + "] projectiles=" + rt.Projectiles.Count + " requests=" + rt.ProjectileRequests.Count + " shotTick=" + state.ShotTick + " active=" + state.ShotActive + " cooldown=" + state.AttackCooldown);
        Check(name + ": shot clip completes normally: ShotActive false", !state.ShotActive, "shotTick=" + state.ShotTick);

        scene.QueueFree();
        await Frames(3);
    }

    private static string span3(ActorSprite? s) => s == null ? "null" : string.Join(",", s.ExtraHeads.Select(h => h.CurrentAnimation?.Name));

    private async Task BoundaryFlightAsync()
    {
        L("--- boundary flight: top-row volley; immediate 2 fly, targets removed before the delay, the committed compensated straight still releases at +6 and all 3 expire at the real window ---");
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
        var volleyTick = rt.Tick;
        var shooter = state.GetComponent<ShooterComponent>();
        var fresh = rt.Projectiles.ToList();
        var window = rt.ProjectileWindow;
        L("BOUNDARY_START tag=" + _tag + " windowLeft=" + F(window.Left) + " windowRight=" + F(window.Right) + " ids=[" + string.Join(",", fresh.Select(p => p.Id)) + "] types=[" + string.Join(",", fresh.Select(PType)) + "] rows=[" + string.Join(",", fresh.Select(p => p.Row)) + "] pending=" + shooter?.PendingEdgeShotCount);
        Check("BND r127b: release tick has 2 fresh projectiles (r1 ThreepeaterPea + r0 PeaProjectile) and 1 pending compensated straight; targets are removed BEFORE the delay",
            fresh.Count == 2 && fresh.Select(p => p.Row).SequenceEqual(new[] { 1, 0 }) && fresh.Select(PType).SequenceEqual(new[] { "ThreepeaterPea", "PeaProjectile" }) &&
            shooter != null && shooter.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == EdgeDelayTicks, "count=" + fresh.Count);
        // Prevent any later volley while the boundary flight is observed; kill all targets now.
        state.AttackCooldown = 1000000;
        KillAllZombies(rt);
        for (var i = 0; i < EdgeDelayTicks - 1; i++) rt.Step();
        Check("BND: +5 ticks after release, targets are gone and still only 2 projectiles exist; pending=1 remaining=1",
            rt.Tick == volleyTick + EdgeDelayTicks - 1 && rt.Projectiles.Count == 2 && shooter!.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == 1,
            "tick=" + rt.Tick + " projectiles=" + rt.Projectiles.Count + " pending=" + shooter?.PendingEdgeShotTicksRemaining);
        rt.Step();
        var committed = rt.Projectiles.ToList();
        var ids = committed.Select(p => p.Id).ToList();
        Check("BND r127b: the committed delayed compensated straight STILL releases at releaseTick+6 even though all targets were removed (pending was already committed at volley); 3 projectiles now",
            rt.Tick == volleyTick + EdgeDelayTicks && committed.Count == 3 && committed.Select(p => p.Row).SequenceEqual(new[] { 1, 0, 0 }) &&
            committed.Select(PType).SequenceEqual(new[] { "ThreepeaterPea", "PeaProjectile", "PeaProjectile" }) && ids.Distinct().Count() == 3 && shooter!.PendingEdgeShotCount == 0,
            "tick=" + rt.Tick + " ids=[" + string.Join(",", ids) + "] types=[" + string.Join(",", committed.Select(PType)) + "] rows=[" + string.Join(",", committed.Select(p => p.Row)) + "]");
        var maxX = ids.ToDictionary(i => i, i => float.MinValue);
        var guard = 0;
        while (guard++ < 900 && ids.Any(id => rt.Projectiles.Any(p => p.Id == id)))
        {
            rt.Step();
            foreach (var p in rt.Projectiles)
                if (maxX.ContainsKey(p.Id)) maxX[p.Id] = MathF.Max(maxX[p.Id], p.X);
        }
        var remaining = rt.Projectiles.Count(p => ids.Contains(p.Id));
        L("BOUNDARY_END tag=" + _tag + " steps=" + guard + " remaining=" + remaining + " maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND after targets are removed all 3 projectiles fly out and expire normally (no hang / exception; remaining=0)", remaining == 0 && guard < 900, "steps=" + guard + " remaining=" + remaining);
        Check("BND each projectile was alive to within one motion tick of the real despawn right edge (" + F(window.Right) + ") and none crossed it while still listed",
            ids.All(i => maxX[i] <= window.Right + 0.01f && maxX[i] > window.Right - 3.4f), "maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND the two overlapped straight peas (centre + compensated) expire as two independent projectiles (two ids both reach the right edge)", ids.Count == 3 && ids.Distinct().Count() == 3);
        scene.QueueFree();
        await Frames(3);
    }

    private async Task PartTorchwoodAsync()
    {
        L("=== PART C: 3-10 TORCHWOOD conversion of the centre straight pea and the r127b delayed compensated straight pea ===");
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

        var cueMark = rt.Audio.CueLog.Count;
        p3.AttackCooldown = 1;
        var steps = 0;
        while (steps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var volleyTick = rt.Tick;
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        var fresh = rt.Projectiles.ToList();
        var shooter = p3.GetComponent<ShooterComponent>();
        Check("C6 r127b top-row release tick: 2 requests rows [1,0] (row1 TP + row0 centre straight); compensated row0 straight is pending (1 left, 6 ticks)",
            reqs.Count == 2 && reqs.Select(q => q.Row).SequenceEqual(new[] { 1, 0 }) && reqs.Count(q => !q.ThreepeaterMotion) == 1 && shooter!.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == EdgeDelayTicks,
            "rows=" + string.Join(",", reqs.Select(q => q.Row)) + " straight=" + reqs.Count(q => !q.ThreepeaterMotion) + " pending=" + shooter?.PendingEdgeShotTicksRemaining);
        Check("C7 release tick: row0 centre is a plain PeaProjectile, row1 off-row is ThreepeaterPeaProjectile — only 2 projectiles",
            fresh.Count == 2 && fresh.Count(p => p.GetType() == typeof(PeaProjectile)) == 1 && fresh.Count(p => p is ThreepeaterPeaProjectile) == 1 &&
            fresh.Single(p => p.GetType() == typeof(PeaProjectile)).Row == 0 && fresh.Single(p => p is ThreepeaterPeaProjectile).Row == 1,
            "types=" + string.Join(",", fresh.Select(p => "r" + p.Row + ":" + p.GetType().Name)));
        var centreId = fresh.Single(p => p.GetType() == typeof(PeaProjectile)).Id;
        p3.AttackCooldown = 1000000; // probe-only: observe this one volley's conversion + flight only
        await CaptureAsync("torchwood_volley_before_convert");
        var freshAtDelay = new List<BattleProjectile>();
        var stillPendingAt5 = false;
        var straightIdsBefore = new List<int>();
        for (var i = 0; i < EdgeDelayTicks - 1; i++) rt.Step();
        stillPendingAt5 = shooter!.PendingEdgeShotCount == 1 && shooter.PendingEdgeShotTicksRemaining == 1 && rt.Projectiles.Count == 2 && rt.ProjectileRequests.Count == reqMark + 2;
        rt.Step();
        freshAtDelay = rt.Projectiles.ToList();
        var afterDelay = freshAtDelay.Where(p => p.Row == 0 && p.GetType() == typeof(PeaProjectile)).ToList();
        var delayedId = afterDelay.Count == 2 ? afterDelay.Select(p => p.Id).Max() : -1;
        straightIdsBefore = afterDelay.Select(p => p.Id).OrderBy(v => v).ToList();
        Check("C8 r127b: +6 ticks after release the delayed compensated straight pea has appeared as a second plain PeaProjectile on row 0 (two row0 straight peas now, ids " + string.Join(",", straightIdsBefore) + "); still pending at +5: " + stillPendingAt5,
            stillPendingAt5 && rt.Tick == volleyTick + EdgeDelayTicks && afterDelay.Count == 2 && rt.ProjectileRequests.Count == reqMark + 3 &&
            freshAtDelay.Count == 3 && delayedId != centreId && delayedId > 0 && rt.Projectiles.Where(p => p is ThreepeaterPeaProjectile).Count() == 1,
            "types=" + string.Join(",", freshAtDelay.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id)));
        await CaptureAsync("torchwood_two_straight_before_convert");

        // Stepping until both row-0 straight peas have crossed TORCHWOOD and been converted.
        // The delayed pea starts 6 ticks later from the same origin at the same speed, so its
        // conversion is expected exactly 6 ticks after the centre one; the off-row pea never converts.
        var convertSteps = 0;
        var firstConvertStep = -1;
        var firstConvertHadTwo = false;
        var convertedBoth = false;
        var fireCueCountAtFirst = -1;
        while (convertSteps++ < 260)
        {
            rt.Step();
            var row0 = rt.Projectiles.Where(p => p.Row == 0).ToList();
            var fireInLoop = row0.Where(p => p is FirePeaProjectile).ToList();
            if (firstConvertStep < 0 && fireInLoop.Count == 1)
            {
                firstConvertStep = convertSteps;
                firstConvertHadTwo = fireInLoop.Count == 2;
                fireCueCountAtFirst = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
            }
            if (row0.Count == 2 && row0.All(p => p is FirePeaProjectile)) { convertedBoth = true; break; }
        }
        var afterConvert = rt.Projectiles.ToList();
        var fire = afterConvert.Where(p => p is FirePeaProjectile).ToList();
        var three = afterConvert.Where(p => p is ThreepeaterPeaProjectile).ToList();
        var firstFireId = fire.Count == 2 ? fire.OrderBy(p => p.Id).First().Id : -1;
        Check("C9 r127b: TORCHWOOD converts BOTH row-0 straight peas (centre first, then the delayed compensated one) to FirePeaProjectile; no plain straight pea remains",
            convertedBoth && fire.Count == 2 && !firstConvertHadTwo && firstConvertStep > 0,
            "steps=" + convertSteps + " firstConvertAtStep=" + firstConvertStep + " types=" + string.Join(",", afterConvert.Select(p => "r" + p.Row + ":" + PType(p))));
        Check("C10 the two conversions are 6 ticks apart (same origin/speed, delayed pea released 6 ticks later) and each converted fireball keeps its original straight-pea id",
            firstConvertStep > 0 && convertSteps - firstConvertStep == EdgeDelayTicks && fire.Select(p => p.Id).OrderBy(v => v).SequenceEqual(straightIdsBefore) &&
            fireCueCountAtFirst == 1,
            "firstConvertStep=" + firstConvertStep + " bothConvertedStep=" + convertSteps + " delta=" + (convertSteps - firstConvertStep) + " ids=[" + string.Join(",", fire.Select(p => p.Id)) + "] before=[" + string.Join(",", straightIdsBefore) + "] firepeaCuesAtFirst=" + fireCueCountAtFirst);
        Check("C11 the off-row ThreepeaterPea on row 1 is NOT Torchwood-convertible and stays ThreepeaterPeaProjectile (MOTION_THREEPEATER)", three.Count == 1 && !three[0].CanConvertAtTorchwood && three[0].Motion == ProjectileMotionKind.Threepeater,
            "three=" + three.Count + " motion=" + three.FirstOrDefault()?.Motion);
        var fireCues = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
        Check("C12 two firepea conversion cues (one per straight pea on its own tick; the off-row pea does not convert)", fireCues == 2, "firepeaCues=" + fireCues);
        await CaptureAsync("torchwood_converted_two_fireballs");

        // hit outcomes: two 40-damage fireball direct hits on row0 (6 ticks apart) + one 20 off-row pea on row1
        var hpLog = targets.ToDictionary(t => t.Row, t => new List<int> { 1000 });
        var hpStepLog0 = new List<int>();
        var hitSteps = 0;
        while (hitSteps++ < 600)
        {
            rt.Step();
            foreach (var t in targets)
                if (t.State!.Health != hpLog[t.Row][^1])
                {
                    hpLog[t.Row].Add(t.State.Health);
                    if (t.Row == 0) hpStepLog0.Add(hitSteps);
                }
            if (targets[0].State!.Health <= 1000 - 80 && targets[1].State!.Health <= 1000 - 20) break;
        }
        Check("C13 row0 target HP 1000 -> 960 -> 920 in TWO -40 steps, the delayed compensated fireball hitting EXACTLY 6 ticks after the centre fireball (old same-tick overlap is gone)",
            targets[0].State!.Health == 920 && hpLog[0].Count == 3 && hpLog[0][1] == 960 && hpLog[0][2] == 920 &&
            hpStepLog0.Count == 2 && hpStepLog0[1] - hpStepLog0[0] == EdgeDelayTicks,
            "hp=" + targets[0].State.Health + " history=[" + string.Join(",", hpLog[0]) + "] hpChangeSteps=[" + string.Join(",", hpStepLog0) + "] delta=" + (hpStepLog0.Count == 2 ? hpStepLog0[1] - hpStepLog0[0] : -1) + " steps=" + hitSteps);
        Check("C14 row1 target HP 1000 -> 980: the single off-row ThreepeaterPea still hits for 20 (not converted)", targets[1].State!.Health == 980,
            "hp=" + targets[1].State.Health + " history=[" + string.Join(",", hpLog[1]) + "]");
        Check("C15 all projectiles consumed by their hits after conversion", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        await CaptureAsync("torchwood_after_hit");

        scene.QueueFree();
        await Frames(3);
    }
}
