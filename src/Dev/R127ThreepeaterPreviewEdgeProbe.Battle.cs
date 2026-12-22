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
        L("=== PART B (r136): 3-3 real-window edge-lane compensation, same-tick 3 peas, compensated straight body CENTRED on the corresponding head mouth (top row0=head3 / bottom row5=head1): origin = mouth cel centre - projectile draw centre ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(23).Definition.SeedBank.Chooser!.Pool;
        await RunEdgeVolleyAsync("top_row0", "3-3", 23, pool, Picks33, 1, 0, new[] { 1, 0 },
            new[] { 1, 0, 0 }, 2, 2, "r127_edge_top");
        await RunEdgeVolleyAsync("bottom_row5", "3-3", 23, pool, Picks33, 1, 5, new[] { 4, 5 },
            new[] { 5, 5, 4 }, 0, 0, "r127_edge_bottom");
        // 3-3 is a pool board: rows 2/3 are water. Use the other interior land row 4.
        await RunEdgeVolleyAsync("interior_row4", "3-3", 23, pool, Picks33, 1, 4, new[] { 3, 4, 5 },
            new[] { 5, 4, 3 }, -1, -1, "r127_edge_mid");
        await BoundaryFlightAsync();
    }

    private async Task RunEdgeVolleyAsync(string name, string levelId, int ordinal, IReadOnlyList<string> pool,
        IReadOnlyList<string> picks, int col, int row, int[] targetRows, int[] expectedRows,
        int compensatedIndex, int mouthLayer, string profileName)
    {
        L("--- edge case " + name + " plant=(" + col + "," + row + ") targetRows=[" + string.Join(",", targetRows) +
          "] expectedRows=[" + string.Join(",", expectedRows) + "] compensatedShotIndex=" + compensatedIndex + " mouthLayer=" + mouthLayer + " ---");
        var (scene, rt) = await BootBattleAsync(levelId, ordinal, pool, picks, profileName);
        var lv = scene;
        var terrain = rt.Plan.Terrain;
        var rows = rt.Plan.Rows;
        var hasComp = compensatedIndex >= 0;
        Check(name + ": 6-row pool board / THREEPEATER card available", rows == 6 && Slot(rt, "THREEPEATER") >= 0);

        var beforeIds = rt.Projectiles.Select(p => p.Id).ToHashSet();
        var reqMark = rt.ProjectileRequests.Count;
        var eventMark = rt.ActorEvents.Count;
        var cueMark = rt.Audio.CueLog.Count;

        Check(name + ": plant THREEPEATER at col " + col + " row " + row, Plant(rt, "THREEPEATER", col, row));
        var (handle, state) = await WaitPlantAsync(rt, col, row);
        var node = ActorNode(lv, handle);
        var sprite = node?.Sprite;
        Check(name + ": plant state/node/sprite at grid origin, x=" + BoardGeometry.GridToPixelX(col) + " y=" + BoardGeometry.GridToPixelY(col, row, terrain),
            state != null && MathF.Abs(state.X - BoardGeometry.GridToPixelX(col)) < 0.01f && MathF.Abs(state.Y - BoardGeometry.GridToPixelY(col, row, terrain)) < 0.01f && state.Row == row && sprite is { ExtraHeads.Count: 3 },
            "state=" + state?.X + "," + state?.Y + " row=" + state?.Row + " heads=" + span3(sprite));
        if (state == null || sprite == null) { scene.QueueFree(); await Frames(2); return; }

        var layers = state.Definition.Reanim!.AttachmentLayers;
        Check(name + ": r135 no delay data/property: shooter params lack edgeCompensationDelayTicks, ShooterComponent has no Pending*/Delay* members, P19 layers carry mouthTrack [mouth1,mouth2,mouth3] with live tracks in ThreePeater reanim",
            !state.Definition.Components.Single(c => c.Type == "shooter").TryGet("edgeCompensationDelayTicks", out _) &&
            typeof(ShooterComponent).GetProperty("EdgeCompensationDelayTicks") == null && typeof(ShooterComponent).GetProperty("PendingEdgeShotCount") == null &&
            layers.Select(l => l.MouthTrack).SequenceEqual(new[] { "ThreePeater_mouth1", "ThreePeater_mouth2", "ThreePeater_mouth3" }) &&
            sprite.ExtraHeads.All(h => h.Definition?.FindTrack(layers[sprite.ExtraHeads.ToList().IndexOf(h)].MouthTrack) != null),
            "mouthTracks=[" + string.Join(",", layers.Select(l => l.MouthTrack)) + "]");

        var targets = new List<(int Row, long Handle, ActorInstance? State)>();
        foreach (var tr in targetRows)
        {
            var (zh, zs) = SpawnAt(lv, rt, "Z_01", 650f, tr);
            if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
            targets.Add((tr, zh, zs));
            Check(name + ": frozen Z_01 target spawned on row " + tr + " at x=650 with probe Health 1000", zh != 0 && zs != null && zs.Row == tr && zs.Health == 1000, "x=" + zs?.X + " hp=" + zs?.Health);
        }
        await Frames(2);
        Check(name + ": no stray projectiles before the volley", rt.Projectiles.Count == 0 && rt.ProjectileRequests.Count == reqMark, "projectiles=" + rt.Projectiles.Count);

        // --- run to the tick right before the release (ShotTick 33, head pose synced to 33).
        state.AttackCooldown = 1;
        var preSteps = 0;
        while (preSteps++ < 400 && !(state.ShotActive && state.ShotTick == 33)) rt.Step();
        Check(name + ": reached ShotTick 33 (the tick before release) with a synced visual shoot pose", state.ShotActive && state.ShotTick == 33, "tick=" + rt.Tick + " shotTick=" + state.ShotTick);
        var mouthBefore = Vector2.Zero;
        var mouthOkBefore = false;
        if (hasComp)
        {
            mouthOkBefore = sprite.TryGetHeadMouthLocal(mouthLayer, out mouthBefore);
            var trackName = layers[mouthLayer].MouthTrack;
            var player = sprite.ExtraHeads[mouthLayer];
            Check(name + " r135: live head mouth is available from the current visual shoot pose: layer " + mouthLayer + " head player=" + player.CurrentAnimation?.Name + " track=" + trackName + " -> actor-local mouth (" + F(mouthBefore.X) + "," + F(mouthBefore.Y) + "); old fixed origin was (45,10)",
                mouthOkBefore && player.CurrentAnimation?.Name == "anim_shooting" + (mouthLayer + 1) && player.HasTrack(trackName) &&
                (MathF.Abs(mouthBefore.X - 45f) + MathF.Abs(mouthBefore.Y - 10f) > 1f),
                "mouth=" + F(mouthBefore.X) + "," + F(mouthBefore.Y) + " oldOriginDelta=" + F(MathF.Abs(mouthBefore.X - 45f) + MathF.Abs(mouthBefore.Y - 10f)));
        }
        await CaptureAsync("edge_" + name + "_prerelease_pose33");

        // --- the release tick: all three peas spawn on the SAME rt.Step.
        var volleyTick = rt.Tick;
        rt.Step();
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        Check(name + " r135: the release tick (rt.Tick=" + rt.Tick + ") spawns all 3 requests at once — no delay/pending shot: rows=[" + string.Join(",", reqs.Select(q => q.Row)) + "]",
            reqs.Count == 3 && reqs.Select(q => q.Row).SequenceEqual(expectedRows) && rt.Tick == volleyTick + 1 && state.ShotTick == 34,
            "count=" + reqs.Count + " rows=[" + string.Join(",", reqs.Select(q => q.Row)) + "] tick=" + rt.Tick + " shotTick=" + state.ShotTick);
        if (reqs.Count != 3)
        {
            scene.QueueFree(); await Frames(2); return;
        }
        var isTp = expectedRows.Select(r => r != row).ToArray();
        Check(name + ": request kinds: off-row request(s) are MOTION_THREEPEATER, in-row request(s) are plain straight SpawnProjectileRequest (3 total, same tick)",
            Enumerable.Range(0, 3).All(i => reqs[i].ThreepeaterMotion == isTp[i]) &&
            Enumerable.Range(0, 3).Where(i => !isTp[i]).All(i => reqs[i].VelocityY == 0f && reqs[i].ShadowOffsetY == 0f) &&
            Enumerable.Range(0, 3).Where(i => isTp[i]).All(i => MathF.Abs(MathF.Abs(reqs[i].VelocityY) - 3f) < 0.0001f && MathF.Abs(MathF.Abs(reqs[i].ShadowOffsetY) - 80f) < 0.0001f && MathF.Abs(reqs[i].VelocityYDecay - 0.97f) < 0.0001f),
            string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP vy" + F(q.VelocityY) + " sh" + F(q.ShadowOffsetY) + " decay" + FF(q.VelocityYDecay) : "STRAIGHT"))));
        Check(name + ": all 3 requests keep vx 3.33 / dmg 20 / PEA", reqs.All(q => MathF.Abs(q.VelocityX - 3.33f) < 0.0001f && q.Damage == 20 && q.ProjectileId == "PEA" && q.OwnerActorId == (int)handle));

        // --- runtime projectiles right after the release Step (UpdateProjectiles advanced one motion tick).
        var fresh = rt.Projectiles.Where(p => !beforeIds.Contains(p.Id)).ToList();
        var types = string.Join(",", fresh.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id));
        Check(name + ": real runtime holds exactly 3 fresh BattleProjectile objects with distinct ids (" + types + ")",
            fresh.Count == 3 && fresh.Select(p => p.Id).Distinct().Count() == 3 && fresh.Select(p => p.Row).SequenceEqual(expectedRows), "ids=" + string.Join(",", fresh.Select(p => p.Id)));
        Check(name + ": projectile types match requests: in-row shots are exact PeaProjectile, off-row shots ThreepeaterPeaProjectile; damage 20 each",
            Enumerable.Range(0, 3).All(i => (fresh[i].GetType() == typeof(ThreepeaterPeaProjectile)) == isTp[i]) && fresh.All(p => p.Damage == 20),
            "types=" + string.Join(",", fresh.Select(p => p.GetType().Name)));

        // r136: the compensated straight pea's logical (X,Y) is the TOP-LEFT of its drawn cel.
        // Derive the centre offset from the real texture + this projectile's ResolveDraw
        // (never a hardcoded 14): the PEA texture is 28x28 -> frame (X..X+28,Y..Y+28) -> (14,14).
        var projLayerForDraw = Fld<LevelProjectileLayer>(lv, "_projectileLayer");
        var peaTexture = projLayerForDraw.Visuals!.Resolve("PEA").Texture!;
        var compProjForDraw = hasComp ? fresh[compensatedIndex] : null;
        var compDrawFrame = hasComp ? compProjForDraw!.ResolveDraw(peaTexture.GetWidth(), peaTexture.GetHeight()) : default;
        var compDrawCentre = hasComp
            ? new Vector2(compDrawFrame.X - compProjForDraw!.X + compDrawFrame.Width * 0.5f,
                          compDrawFrame.Y - compProjForDraw.Y + compDrawFrame.Height * 0.5f)
            : Vector2.Zero;
        if (hasComp)
            Check(name + " r136: projectile draw-centre offset comes from the real texture + ResolveDraw: texture=" + peaTexture.GetWidth() + "x" + peaTexture.GetHeight() +
                  " frameOffset=(" + F(compDrawFrame.X - compProjForDraw!.X) + "," + F(compDrawFrame.Y - compProjForDraw.Y) + ") size=" + F(compDrawFrame.Width) + "x" + F(compDrawFrame.Height) +
                  " -> centre offset=(" + F(compDrawCentre.X) + "," + F(compDrawCentre.Y) + "), PEA 28x28 -> (14,14), not a product literal",
                MathF.Abs(compDrawCentre.X - 14f) < 0.001f && MathF.Abs(compDrawCentre.Y - 14f) < 0.001f &&
                peaTexture.GetWidth() == 28 && peaTexture.GetHeight() == 28 && compDrawFrame.Width == 28 && compDrawFrame.Height == 28,
                "tex=" + peaTexture.GetWidth() + "x" + peaTexture.GetHeight() + " frameOff=(" + F(compDrawFrame.X - compProjForDraw!.X) + "," + F(compDrawFrame.Y - compProjForDraw.Y) + ") size=" + F(compDrawFrame.Width) + "x" + F(compDrawFrame.Height) + " centre=(" + F(compDrawCentre.X) + "," + F(compDrawCentre.Y) + ")");

        // Origins (r136): ONLY the compensated shot = actor.XY + mouth cel centre - projectile draw centre.
        var originParts = new List<string>();
        var originsOk = true;
        for (var i = 0; i < 3; i++)
        {
            if (i == compensatedIndex)
            {
                originParts.Add("r" + reqs[i].Row + "@mouthCentreMinusDrawCentre(" + F(reqs[i].X) + "," + F(reqs[i].Y) + ")");
                originsOk &= mouthOkBefore &&
                    MathF.Abs(reqs[i].X - (state.X + mouthBefore.X - compDrawCentre.X)) < 0.01f &&
                    MathF.Abs(reqs[i].Y - (state.Y + mouthBefore.Y - compDrawCentre.Y)) < 0.01f;
            }
            else
            {
                originParts.Add("r" + reqs[i].Row + "@old(" + F(reqs[i].X) + "," + F(reqs[i].Y) + ")");
                originsOk &= MathF.Abs(reqs[i].X - (state.X + 45f)) < 0.001f && MathF.Abs(reqs[i].Y - (state.Y + 10f)) < 0.001f;
            }
        }
        Check(name + " r136: ONLY the compensated shot (index " + compensatedIndex + ") uses the head mouth: request == actor.XY + mouthBefore - drawCentre (body centre at mouth, logical top-left origin); the other two keep mX+45,mY+10 unchanged",
            originsOk, string.Join(" ", originParts) + " actor=(" + F(state.X) + "," + F(state.Y) + ") drawCentre=(" + F(compDrawCentre.X) + "," + F(compDrawCentre.Y) + ") mouth=(" + F(mouthBefore.X) + "," + F(mouthBefore.Y) + ")");
        if (hasComp)
        {
            var comp = reqs[compensatedIndex];
            var oldX = state.X + 45f; var oldY = state.Y + 10f;
            Check(name + " r136: compensated request is NOT at the old fixed origin (45,10): moved (" + F(comp.X - oldX) + "," + F(comp.Y - oldY) + ") = (mouth - drawCentre) delta from old origin",
                MathF.Abs(comp.X - oldX) + MathF.Abs(comp.Y - oldY) > 2f &&
                MathF.Abs((comp.X - oldX) - (mouthBefore.X - 45f - compDrawCentre.X)) < 0.01f && MathF.Abs((comp.Y - oldY) - (mouthBefore.Y - 10f - compDrawCentre.Y)) < 0.01f,
                "oldOrigin=(" + F(oldX) + "," + F(oldY) + ") compReq=(" + F(comp.X) + "," + F(comp.Y) + ") delta=(" + F(comp.X - oldX) + "," + F(comp.Y - oldY) + ")");
            // Post-SyncVisualFrame pose (ShotTick 34) vs the pose the projectile was sampled from (ShotTick 33):
            var mouthAfterOk = sprite.TryGetHeadMouthLocal(mouthLayer, out var mouthAfter);
            var drift = (mouthAfter - mouthBefore).Length();
            Check(name + " r135: mouth point read at fire time equals the last presented shoot pose (ShotTick 33); after SyncVisualFrame the ShotTick 34 pose moves only " + F(drift) + " px (1 tick of head settle, acceptable cache-last-frame), and the shoot pose is the corresponding head3/head1 animation",
                mouthAfterOk && drift < 4f && sprite.ExtraHeads[mouthLayer].CurrentAnimation?.Name == "anim_shooting" + (mouthLayer + 1) && state.ShotTick == 34,
                "mouth33=(" + F(mouthBefore.X) + "," + F(mouthBefore.Y) + ") mouth34=(" + F(mouthAfter.X) + "," + F(mouthAfter.Y) + ") drift=" + F(drift) + " headAnim=" + sprite.ExtraHeads[mouthLayer].CurrentAnimation?.Name);
        }
        else
        {
            Check(name + " r135 control: interior row never queries a mouth — all three requests are at the original mX+45,mY+10", originsOk, string.Join(" ", originParts));
        }

        var firstTickOk = true;
        for (var i = 0; i < 3; i++)
        {
            firstTickOk &= MathF.Abs(fresh[i].X - (reqs[i].X + 3.33f)) < 0.02f;
            if (isTp[i])
                firstTickOk &= MathF.Abs(fresh[i].Y - (reqs[i].Y + (expectedRows[i] > row ? 3.0f : -3.0f))) < 0.02f;
            else
                firstTickOk &= MathF.Abs(fresh[i].Y - reqs[i].Y) < 0.001f;
        }
        Check(name + ": first motion tick: X=requestX+3.33 for all 3; straight Y stays at its request Y (r136 compensated straight: mouth Y - draw-centre offset) and TP Y moves ±3.0 from the old origin",
            firstTickOk, string.Join(";", fresh.Select((p, i) => "r" + p.Row + " req(" + F(reqs[i].X) + "," + F(reqs[i].Y) + ") -> (" + F(p.X) + "," + F(p.Y) + ")")));
        if (hasComp)
        {
            var compProj = fresh[compensatedIndex];
            var expCompX = state.X + mouthBefore.X - compDrawCentre.X + 3.33f;
            var expCompY = state.Y + mouthBefore.Y - compDrawCentre.Y;
            Check(name + " r136: the compensated PeaProjectile (id " + compProj.Id + ") after its first motion tick: (" + F(compProj.X) + "," + F(compProj.Y) + ") == (actor.X + mouth.x - drawCentre.x + 3.33, actor.Y + mouth.y - drawCentre.y)",
                MathF.Abs(compProj.X - expCompX) < 0.02f && MathF.Abs(compProj.Y - expCompY) < 0.001f,
                "expected=(" + F(expCompX) + "," + F(expCompY) + ") drawCentre=(" + F(compDrawCentre.X) + "," + F(compDrawCentre.Y) + ")");
        }

        int ShotCount(int mark) => rt.ActorEvents.Skip(mark).Count(e => e.Kind == "Shot" && e.ActorId == (int)handle);
        List<int> ShotValues(int mark) => rt.ActorEvents.Skip(mark).Where(e => e.Kind == "Shot" && e.ActorId == (int)handle).Select(e => e.Value).ToList();
        int ShootCues(int mark) => rt.Audio.CueLog.Skip(mark).Count(c => c == "shoot");
        Check(name + " r135: 3 Shot events on the SAME release tick (Value=34) + 3 shoot cues, no delayed event — r127b delay fully removed",
            ShotCount(eventMark) == 3 && ShotValues(eventMark).SequenceEqual(new[] { 34, 34, 34 }) && ShootCues(cueMark) == 3,
            "shots=" + ShotCount(eventMark) + " values=[" + string.Join(",", ShotValues(eventMark)) + "] shootCues=" + ShootCues(cueMark));
        Check(name + ": source cadence unchanged: ShotTick=34 (Counter-1), ShotActive true", state.ShotTick == 34 && state.ShotActive, "tick=" + state.ShotTick + " active=" + state.ShotActive);

        var heads = sprite.ExtraHeads;
        var headAnims = string.Join(",", heads.Select(h => h.CurrentAnimation?.Name));
        Check(name + ": ALL THREE attached heads play anim_shooting1/2/3 from the release tick",
            heads.Count == 3 && heads[0].CurrentAnimation?.Name == "anim_shooting1" && heads[1].CurrentAnimation?.Name == "anim_shooting2" && heads[2].CurrentAnimation?.Name == "anim_shooting3", "heads=" + headAnims);
        Check(name + ": the 3 head shooting clips are in lock-step at ShotTick 34: same cursor 6.8, same speed 1.667, equal blend counter",
            heads[0].MaxBlendCounter == heads[1].MaxBlendCounter && heads[1].MaxBlendCounter == heads[2].MaxBlendCounter &&
            MathF.Abs(heads[0].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[1].Cursor - 6.8f) < 0.005f && MathF.Abs(heads[2].Cursor - 6.8f) < 0.005f &&
            MathF.Abs(heads[0].Speed - heads[1].Speed) < 1e-4f && MathF.Abs(heads[0].Speed - heads[2].Speed) < 1e-4f,
            "cursors=" + string.Join(",", heads.Select(h => F(h.Cursor))) + " speeds=" + string.Join(",", heads.Select(h => F(h.Speed))) + " blend=" + string.Join(",", heads.Select(h => h.MaxBlendCounter)));

        // Probe-only: after the volley was observed, stop this shooter from launching a second
        // cycle while the real flight/collision of these three projectiles is being observed.
        state.AttackCooldown = 1000000;
        L("VOL " + name + " tick=" + volleyTick + " reqs=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":" + (q.ThreepeaterMotion ? "TP" : "S") + "@(" + F(q.X) + "," + F(q.Y) + ")")) + "] headAnims=" + headAnims);
        await CaptureAsync("edge_" + name + "_volley");

        // ---- r136 pixel proof: isolate ONLY the compensated pea via the projectile layer Source,
        // then diff against the same frame with no projectiles. The pose/board is identical in all
        // three captures (no Step between them; Engine.TimeScale=0). The diff bbox must be the
        // drawn PEA rect at (origin+3.33, originY) AND its opaque bbox centre must be the mouth
        // point after removing that one 3.33px first-tick motion (r135 was +14,+14 down-right).
        if (hasComp)
        {
            var projLayer = Fld<LevelProjectileLayer>(lv, "_projectileLayer");
            var origSource = projLayer.Source!;
            var compProj = fresh[compensatedIndex];
            var draw = compProj.ResolveDraw(peaTexture.GetWidth(), peaTexture.GetHeight());
            // r136: the top-row pea is now centred on the upper head mouth (y~79..107), whose top
            // is covered by the HUD's seed bank (z65) in the normal frame. For the pure pixel
            // CENTRE measurement only, hide the HUD for the two isolation captures and restore
            // it immediately after; game state/pose/projectiles are untouched.
            var hudLayer = Fld<CanvasItem>(lv, "_hudLayer");
            var hudWasVisible = hudLayer.Visible;
            hudLayer.Visible = false;
            hudLayer.QueueRedraw();
            projLayer.Source = () => new[] { compProj };
            projLayer.QueueRedraw();
            var imgCompOnly = await CaptureAsync("edge_" + name + "_only_compensated_pea");
            projLayer.Source = () => Array.Empty<BattleProjectile>();
            projLayer.QueueRedraw();
            var imgNoBullets = await CaptureAsync("edge_" + name + "_no_projectile_layer");
            projLayer.Source = origSource;
            projLayer.QueueRedraw();
            hudLayer.Visible = hudWasVisible;
            hudLayer.QueueRedraw();
            await Frames(1);
            var peaBox = DiffBox(imgNoBullets, imgCompOnly);
            // Map the world-local drawn PEA rect (DrawTextureRectRegion top-left at X,Y) to
            // screenshot pixels: content x = frame.X + entityRoot.Position.X + lv.Position.X, then * shotScale.
            var entityRoot = Fld<Node2D>(lv, "_entityRoot");
            var visible = GetViewport().GetVisibleRect().Size;
            var shotScale = imgCompOnly.GetWidth() / visible.X;
            float SX(float wx) => (wx + entityRoot.Position.X + lv.Position.X) * shotScale;
            float SY(float wy) => (wy + entityRoot.Position.Y + lv.Position.Y) * shotScale;
            var expX0 = SX(draw.X); var expY0 = SY(draw.Y);
            var expX1 = SX(draw.X + draw.Width); var expY1 = SY(draw.Y + draw.Height);
            L("PEA_PIXEL " + name + " frame=(" + F(draw.X) + "," + F(draw.Y) + "," + F(draw.Width) + "," + F(draw.Height) + ") expectedShotRect=(" + F(expX0) + "," + F(expY0) + "," + F(expX1) + "," + F(expY1) + ") diffBox=" + peaBox + " shotScale=" + F(shotScale) + " entityRoot=" + entityRoot.Position + " lvPos=" + lv.Position);
            var inside = !peaBox.Empty && peaBox.MinX >= expX0 - 3f && peaBox.MinY >= expY0 - 3f && peaBox.MaxX <= expX1 + 3f && peaBox.MaxY <= expY1 + 3f;
            var fills = !peaBox.Empty && (peaBox.MaxX - peaBox.MinX) >= (expX1 - expX0) * 0.6f && (peaBox.MaxY - peaBox.MinY) >= (expY1 - expY0) * 0.6f && peaBox.Count > 250;
            Check(name + " r136 PIXEL: isolating only the compensated pea via LevelProjectileLayer.Source yields a non-empty sprite diff bbox inside the drawn PEA rect (ResolveDraw top-left = its mouth-minus-centre projectile origin + this tick) and filling most of it",
                inside && fills, "bbox=" + peaBox + " exp=" + F(expX0) + "," + F(expY0) + "," + F(expX1) + "," + F(expY1) + " count=" + peaBox.Count);

            // r136 centre proof: opaque bbox centre vs the mouth point (screenshot pixels).
            var bboxCx = (peaBox.MinX + peaBox.MaxX) * 0.5f;
            var bboxCy = (peaBox.MinY + peaBox.MaxY) * 0.5f;
            var mouthShotX = SX(state.X + mouthBefore.X);
            var mouthShotY = SY(state.Y + mouthBefore.Y);
            var motionPx = (compProj.X - reqs[compensatedIndex].X) * shotScale; // exactly one 3.33 first-tick motion in shot px
            var centreDx = bboxCx - mouthShotX;
            var centreDy = bboxCy - mouthShotY;
            L("PEA_CENTRE " + name + " bboxCentre=(" + F(bboxCx) + "," + F(bboxCy) + ") mouthShot=(" + F(mouthShotX) + "," + F(mouthShotY) + ") bboxCentre-minus-mouth=(" + F(centreDx) + "," + F(centreDy) + ") motionThisTick=" + F(motionPx) + " preMotionCentreOffset=(" + F(centreDx - motionPx) + "," + F(centreDy) + ") oldR135CentreOffsetFromMouth=(17.33,14)");
            Check(name + " r136 PIXEL: opaque compensated-pea bbox centre, after removing this tick's 3.33px horizontal motion, is the mouth point within ±1px: centre-minus-mouth == (motionThisTick, 0) — NOT the r135 14px down-right bias",
                !peaBox.Empty && MathF.Abs(centreDx - motionPx) <= 1f && MathF.Abs(centreDy) <= 1f,
                "bboxCentre=(" + F(bboxCx) + "," + F(bboxCy) + ") mouthShot=(" + F(mouthShotX) + "," + F(mouthShotY) + ") delta=(" + F(centreDx) + "," + F(centreDy) + ") expected=(+" + F(motionPx) + ",0)");
            Check(name + " r136 PIXEL: no down-right 14px bias remains: |bboxCentre.y - mouth.y| <= 1px (old r135 was +14px) and |bboxCentre.x - mouth.x - firstTick3.33| <= 1px (old r135 was +17.33px)",
                !peaBox.Empty && MathF.Abs(centreDy) <= 1f && MathF.Abs(centreDx - motionPx) <= 1f,
                "bboxCentre-minus-mouth=(" + F(centreDx) + "," + F(centreDy) + ") expected=(" + F(motionPx) + ",0)");

            // The same pixel bbox vs the OLD fixed origin (45,10) rect must still be clearly different.
            var oldRectX = SX(state.X + 45f + 3.33f); var oldRectY = SY(state.Y + 10f);
            L("PEA_PIXEL " + name + " oldOriginDrawRect=(" + F(oldRectX) + "," + F(oldRectY) + "," + F(oldRectX + draw.Width * shotScale) + "," + F(oldRectY + draw.Height * shotScale) + ")");
            Check(name + " r136 PIXEL: the compensated pea pixels are NOT at the old fixed (45,10) origin: pixel bbox differs by > 2 px",
                !peaBox.Empty && (MathF.Abs(peaBox.MinX - oldRectX) > 2f || MathF.Abs(peaBox.MinY - oldRectY) > 2f),
                "pixelMin=(" + peaBox.MinX + "," + peaBox.MinY + ") oldRectTL=(" + F(oldRectX) + "," + F(oldRectY) + ")");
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
        }
        Check(name + ": all 3 real projectiles were consumed by their hits (runtime projectile list empty, no linger)", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        L("HIT " + name + " " + string.Join(" | ", targets.Select(t => "r" + t.Row + "=" + t.State!.Health + "[" + string.Join(" ", changeLog[t.Row].Select(l => "t" + l.Step + ":" + l.Hp)) + "]")));
        await CaptureAsync("edge_" + name + "_after_hit");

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
        L("--- boundary flight (r135): top-row volley = 3 immediate peas from their (mouth/old) origins; targets removed after release; all 3 expire at the real window ---");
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
        var window = rt.ProjectileWindow;
        var ids = fresh.Select(p => p.Id).ToList();
        Check("BND r135: the release tick immediately has 3 fresh projectiles (rows [1 ThreepeaterPea, 0 PeaProjectile centre, 0 PeaProjectile compensated@mouth]) — no pending shot",
            fresh.Count == 3 && fresh.Select(p => p.Row).SequenceEqual(new[] { 1, 0, 0 }) && fresh.Select(PType).SequenceEqual(new[] { "ThreepeaterPea", "PeaProjectile", "PeaProjectile" }) && ids.Distinct().Count() == 3,
            "ids=[" + string.Join(",", ids) + "] types=[" + string.Join(",", fresh.Select(PType)) + "]");
        // Prevent any later volley while the boundary flight is observed; kill all targets immediately.
        state.AttackCooldown = 1000000;
        KillAllZombies(rt);
        var maxX = ids.ToDictionary(i => i, i => float.MinValue);
        var guard = 0;
        while (guard++ < 900 && ids.Any(id => rt.Projectiles.Any(p => p.Id == id)))
        {
            rt.Step();
            foreach (var p in rt.Projectiles)
                if (maxX.ContainsKey(p.Id)) maxX[p.Id] = MathF.Max(maxX[p.Id], p.X);
        }
        var remaining = rt.Projectiles.Count(p => ids.Contains(p.Id));
        L("BOUNDARY_START tag=" + _tag + " windowLeft=" + F(window.Left) + " windowRight=" + F(window.Right) + " ids=[" + string.Join(",", ids) + "] rows=[1,0,0]");
        L("BOUNDARY_END tag=" + _tag + " steps=" + guard + " remaining=" + remaining + " maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND after targets are removed all 3 projectiles fly out and expire normally (no hang / exception; remaining=0)", remaining == 0 && guard < 900, "steps=" + guard + " remaining=" + remaining);
        Check("BND each projectile was alive to within one motion tick of the real despawn right edge (" + F(window.Right) + ") and none crossed it while still listed",
            ids.All(i => maxX[i] <= window.Right + 0.01f && maxX[i] > window.Right - 3.4f), "maxX=[" + string.Join(",", ids.Select(i => F(maxX[i]))) + "] right=" + F(window.Right));
        Check("BND the two straight peas (centre + compensated mouth-origin) expire as two independent projectiles (two ids both reach the right edge)", ids.Count == 3 && ids.Distinct().Count() == 3);
        scene.QueueFree();
        await Frames(3);
    }

    private async Task PartTorchwoodAsync()
    {
        L("=== PART C (r136): 3-10 TORCHWOOD conversion of the centre straight pea and the compensated head-mouth-centred (top-left origin) straight pea ===");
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
        var node3 = ActorNode(scene, h3);
        var sprite3 = node3?.Sprite;
        if (sprite3 == null) { scene.QueueFree(); await Frames(2); return; }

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
        var preSteps = 0;
        while (preSteps++ < 400 && !(p3.ShotActive && p3.ShotTick == 33)) rt.Step();
        sprite3.TryGetHeadMouthLocal(2, out var mouth3);
        rt.Step();
        var reqs = rt.ProjectileRequests.Skip(reqMark).ToList();
        var fresh = rt.Projectiles.ToList();
        var projLayerC = Fld<LevelProjectileLayer>(scene, "_projectileLayer");
        var peaTexC = projLayerC.Visuals!.Resolve("PEA").Texture!;
        var compHalfC = Vector2.Zero;
        if (fresh.Count == 3)
        {
            var cf = fresh[2];
            var cfr = cf.ResolveDraw(peaTexC.GetWidth(), peaTexC.GetHeight());
            compHalfC = new Vector2(cfr.X - cf.X + cfr.Width * 0.5f, cfr.Y - cf.Y + cfr.Height * 0.5f);
        }
        Check("C6 r136 top-row release tick: 3 requests rows [1,0,0] at once — row1 TP@old, row0 centre straight@old(45,10), row0 compensated straight@(head3 mouth centre − ResolveDraw draw-centre offset " + F(compHalfC.X) + "," + F(compHalfC.Y) + "); no delay",
            reqs.Count == 3 && reqs.Select(q => q.Row).SequenceEqual(new[] { 1, 0, 0 }) && reqs.Count(q => !q.ThreepeaterMotion) == 2 &&
            MathF.Abs(reqs[1].X - (p3.X + 45f)) < 0.001f && MathF.Abs(reqs[1].Y - (p3.Y + 10f)) < 0.001f &&
            MathF.Abs(reqs[2].X - (p3.X + mouth3.X - compHalfC.X)) < 0.01f && MathF.Abs(reqs[2].Y - (p3.Y + mouth3.Y - compHalfC.Y)) < 0.01f &&
            MathF.Abs(reqs[0].X - (p3.X + 45f)) < 0.001f && MathF.Abs(reqs[0].Y - (p3.Y + 10f)) < 0.001f,
            "reqs=[" + string.Join(";", reqs.Select(q => "r" + q.Row + ":tp" + q.ThreepeaterMotion + "@(" + F(q.X) + "," + F(q.Y) + ")")) + "] mouth3=(" + F(mouth3.X) + "," + F(mouth3.Y) + ") drawCentre=(" + F(compHalfC.X) + "," + F(compHalfC.Y) + ")");
        Check("C7 release tick: 2 plain PeaProjectiles on row0 (centre@old origin and compensated@head3 mouth centre minus draw centre) + 1 ThreepeaterPeaProjectile row1; 3 distinct ids; positions show the two row0 peas start from different origins",
            fresh.Count == 3 && fresh.Count(p => p.GetType() == typeof(PeaProjectile)) == 2 && fresh.Count(p => p is ThreepeaterPeaProjectile) == 1 &&
            fresh.Select(p => p.Id).Distinct().Count() == 3 && fresh.Where(p => p.Row == 0).Select(p => p.X).Distinct().Count() == 2 &&
            fresh.Single(p => p is ThreepeaterPeaProjectile).Row == 1,
            "types=" + string.Join(",", fresh.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id + "@(" + F(p.X) + "," + F(p.Y) + ")")));
        p3.AttackCooldown = 1000000; // probe-only: observe this one volley's conversion + flight only
        await CaptureAsync("torchwood_volley_before_convert");

        // Step until both row0 straight peas crossed TORCHWOOD and became FirePeaProjectile; record per-id conversion step.
        var convertSteps = 0;
        var firstConvertStep = -1;
        var firstConvertHadTwo = false;
        var convertedBoth = false;
        var fireCueCountAtFirst = -1;
        var convStep = new Dictionary<int, int>();
        var straightIdsBefore = fresh.Where(p => p.GetType() == typeof(PeaProjectile)).Select(p => p.Id).OrderBy(v => v).ToList();
        while (convertSteps++ < 200)
        {
            rt.Step();
            foreach (var p in rt.Projectiles.Where(p => p.Row == 0 && p is FirePeaProjectile))
                if (!convStep.ContainsKey(p.Id)) convStep[p.Id] = convertSteps;
            var row0 = rt.Projectiles.Where(p => p.Row == 0).ToList();
            var fireNow = row0.Where(p => p is FirePeaProjectile).ToList();
            if (firstConvertStep < 0 && fireNow.Count >= 1)
            {
                firstConvertStep = convertSteps;
                firstConvertHadTwo = fireNow.Count == 2;
                fireCueCountAtFirst = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
            }
            if (row0.Count == 2 && row0.All(p => p is FirePeaProjectile)) { convertedBoth = true; break; }
        }
        var afterConvert = rt.Projectiles.ToList();
        var fire = afterConvert.Where(p => p is FirePeaProjectile).ToList();
        var three = afterConvert.Where(p => p is ThreepeaterPeaProjectile).ToList();
        var convList = convStep.OrderBy(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => kv.Key + "@step" + kv.Value).ToList();
        Check("C8 r136: TORCHWOOD converts BOTH row0 straight peas (centre + compensated head-mouth-centred one) to FirePeaProjectile; no plain straight pea remains",
            convertedBoth && fire.Count == 2, "steps=" + convertSteps + " conversions=[" + string.Join(",", convList) + "] types=" + string.Join(",", afterConvert.Select(p => "r" + p.Row + ":" + PType(p))));
        Check("C9 converted fireballs keep the two original straight-pea ids (same Id/position/velocity: each converts independently, from its own origin)",
            fire.Count == 2 && fire.Select(p => p.Id).OrderBy(v => v).SequenceEqual(straightIdsBefore) && fire.Select(p => p.X).Distinct().Count() == 2,
            "before=[" + string.Join(",", straightIdsBefore) + "] after=[" + string.Join(",", fire.Select(p => p.Id + "@" + F(p.X) + "," + F(p.Y))) + "]");
        Check("C10 the two conversions happen independently (not forced to the same tick): both ids present in convStep, centre first; first convert had only 1 fireball, firepeaCuesAtFirst=" + fireCueCountAtFirst,
            convStep.Count == 2 && firstConvertStep > 0 && !firstConvertHadTwo && convStep.Values.Min() == firstConvertStep, "delta=" + (convStep.Count == 2 ? Math.Abs(convStep.Values.Max() - convStep.Values.Min()) : -1));
        Check("C11 the off-row ThreepeaterPea on row 1 stays ThreepeaterPeaProjectile (MOTION_THREEPEATER) because there is no Torchwood on its row; it is convertible in general (r143)", three.Count == 1 && three[0].CanConvertAtTorchwood && three[0].Motion == ProjectileMotionKind.Threepeater,
            "three=" + three.Count + " motion=" + three.FirstOrDefault()?.Motion);
        var fireCues = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
        Check("C12 two firepea conversion cues (one per straight pea; the off-row pea does not convert)", fireCues == 2, "firepeaCues=" + fireCues);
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
        Check("C13 row0 target HP 1000 -> 920 in TWO -40 hit steps (centre fireball + compensated-mouth fireball each hit once; they start from different origins so may land on different ticks)",
            targets[0].State!.Health == 920 && hpLog[0].Count == 3 && hpLog[0][1] == 960 && hpLog[0][2] == 920, "hp=" + targets[0].State.Health + " history=[" + string.Join(",", hpLog[0]) + "] steps=" + hitSteps);
        Check("C14 row1 target HP 1000 -> 980: the single off-row ThreepeaterPea still hits for 20 (not converted)", targets[1].State!.Health == 980,
            "hp=" + targets[1].State.Health + " history=[" + string.Join(",", hpLog[1]) + "]");
        Check("C15 all projectiles consumed by their hits after conversion", rt.Projectiles.Count == 0, "remaining=" + rt.Projectiles.Count);
        await CaptureAsync("torchwood_after_hit");

        scene.QueueFree();
        await Frames(3);
    }

    /// <summary>r143: a TORCHWOOD on the Threepeater's adjacent lane (row1 while the plant is at
    /// row0). Plant::UpdateTorchwood matches the projectile's own row, and the off-row
    /// MOTION_THREEPEATER pea has mRow=1, so it converts on that lane. The converted object must
    /// remain in the same arc (Motion=Threepeater, velY decay/shadowY continue), hit for 40 and
    /// make one FireImpact.</summary>
    private async Task PartSideTorchwoodAsync()
    {
        L("=== PART D (r143): TORCHWOOD on the adjacent lane converts the off-row Threepeater pea ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(30).Definition.SeedBank.Chooser!.Pool;
        var (scene, rt) = await BootBattleAsync("3-10", 30, pool, Picks310, "r127_side_torch");
        var reqMark = rt.ProjectileRequests.Count;
        Check("D1 plant THREEPEATER at (1,0)", Plant(rt, "THREEPEATER", 1, 0));
        var (h3, p3) = await WaitPlantAsync(rt, 1, 0);
        Check("D2 plant TORCHWOOD at (3,1), the adjacent lane below the Threepeater", Plant(rt, "TORCHWOOD", 3, 1));
        long twh = 0; ActorInstance? tw = null;
        for (var i = 0; i < 60 && tw == null; i++) { rt.Step(); (twh, tw) = PlantAt(rt, 3, 1); }
        Check("D3 TORCHWOOD actor present at (3,1), x=280, torchwood component",
            tw != null && tw.Row == 1 && Math.Abs(tw.X - 280f) < 0.01f && tw.Definition.HasComponent("torchwood"),
            "handle=" + twh + " x=" + tw?.X + " row=" + tw?.Row);
        if (p3 == null || tw == null) { scene.QueueFree(); await Frames(2); return; }

        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, 1);
        if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; SetProp(zs, "Health", 1000); }
        Check("D4 frozen row1 target at x=650, Health 1000 (only row1 has a target)",
            zh != 0 && zs != null && zs.Health == 1000 && zs.Row == 1);
        await Frames(2);

        p3.AttackCooldown = 1;
        var preSteps = 0;
        while (preSteps++ < 400 && rt.ProjectileRequests.Count == reqMark) rt.Step();
        var fresh = rt.Projectiles.ToList();
        var off = fresh.OfType<ThreepeaterPeaProjectile>().FirstOrDefault(p => p.Row == 1);
        Check("D5 the volley released a row1 ThreepeaterPeaProjectile (motion=Threepeater) beside the row0 straight peas; it is convertible now (r143)",
            off != null && off.CanConvertAtTorchwood && off.Motion == ProjectileMotionKind.Threepeater && fresh.Count == 3,
            "fresh=[" + string.Join(",", fresh.Select(p => "r" + p.Row + ":" + PType(p) + ":id" + p.Id)) + "]");
        if (off == null) { scene.QueueFree(); await Frames(2); return; }
        p3.AttackCooldown = 1000000;
        var offId = off.Id;
        var cueMark = rt.Audio.CueLog.Count;
        var fireImpactMark = rt.FireImpacts.Count;
        ThreepeaterFirePeaProjectile? converted = null;
        var beforeX = 0f; var beforeY = 0f; var beforeV = 0f; var beforeShadow = 0f; var beforeAge = 0;
        var convertStep = 0;
        var otherFire = 0;
        for (var s = 1; s <= 300; s++)
        {
            var before = rt.Projectiles.FirstOrDefault(p => p.Id == offId);
            if (before == null) break;
            beforeX = before.X; beforeY = before.Y; beforeShadow = before.ShadowY; beforeAge = before.AgeTicks;
            beforeV = before is ThreepeaterPeaProjectile tp ? tp.VelocityY : 0f;
            rt.Step();
            var after = rt.Projectiles.FirstOrDefault(p => p.Id == offId);
            if (after is ThreepeaterFirePeaProjectile cf) { converted = cf; convertStep = s; break; }
            if (after == null) break;
        }
        Check("D6 the row1 off-row pea is converted by the row1 Torchwood to a ThreepeaterFirePeaProjectile (FIRE_PEA, IsFireball, same Id, HitTorchwoodGridX=3)",
            converted != null && converted.ProjectileId == "FIRE_PEA" && converted.IsFireball && converted.Id == offId &&
            converted.HitTorchwoodGridX == 3 && converted.Damage == 40 && converted.FireAnimRate >= 50f && converted.FireAnimRate <= 80f,
            "step=" + convertStep + " type=" + (rt.Projectiles.FirstOrDefault(p => p.Id == offId)?.GetType().Name ?? "missing"));
        if (converted != null)
        {
            otherFire = rt.Projectiles.Count(p => p.Id != offId && p.IsFireball);
            Check("D7 the conversion changes only mProjectileType: the same off-row arc continues (X/Y/ShadowY/Age + one Step; velY x0.97), not a straight fireball",
                converted.Motion == ProjectileMotionKind.Threepeater &&
                Math.Abs(converted.X - (beforeX + converted.VelocityX)) < 0.02f &&
                Math.Abs(converted.Y - (beforeY + beforeV)) < 0.01f &&
                Math.Abs(converted.VelocityY - beforeV * 0.97f) < 0.01f &&
                Math.Abs(converted.ShadowY - (beforeShadow + beforeV * 0.97f)) < 0.03f &&
                converted.AgeTicks == beforeAge + 1 && converted.FireElapsedTicks == 1 &&
                !converted.SuppressHitTest && !converted.CanConvertAtTorchwood,
                "old=(" + F(beforeX) + "," + F(beforeY) + ",v" + F(beforeV) + ",sh" + F(beforeShadow) + ",age" + beforeAge + ")" +
                " new=(" + F(converted.X) + "," + F(converted.Y) + ",v" + F(converted.VelocityY) + ",sh" + F(converted.ShadowY) + ",age" + converted.AgeTicks + ",fire" + converted.FireElapsedTicks + ")");
            Check("D8 the row0 straight peas are not converted by the row1 Torchwood (the lane row gate remains)",
                otherFire == 0 && rt.Projectiles.Any(p => p.Row == 0 && p.GetType() == typeof(PeaProjectile)),
                "otherFire=" + otherFire + " types=[" + string.Join(",", rt.Projectiles.Select(p => "r" + p.Row + ":" + PType(p))) + "]");
        }
        var cueCount = rt.Audio.CueLog.Skip(cueMark).Count(c => c == "firepea");
        Check("D9 exactly one firepea conversion cue for the one converted off-row pea", cueCount == 1, "firepeaCues=" + cueCount);
        await CaptureAsync("side_torch_offrow_firepea");

        var hitGuard = 0;
        while (hitGuard++ < 300 && zs!.Health == 1000) rt.Step();
        Check("D10 the converted off-row fireball hits the row1 target for 40 (1000 -> 960) and creates a FireImpact",
            zs!.Health == 960 && rt.FireImpacts.Count > fireImpactMark,
            "hp=" + zs.Health + " guard=" + hitGuard + " impacts=" + rt.FireImpacts.Count + " remain=" + rt.Projectiles.Count);
        await CaptureAsync("side_torch_offrow_after_hit");

        scene.QueueFree();
        await Frames(3);
    }
}
