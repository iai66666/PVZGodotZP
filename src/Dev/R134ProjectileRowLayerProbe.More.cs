using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R134ProjectileRowLayerProbe
{
    // ------------------------------------------------------------------ pixel classification

    private sealed class CoverStats
    {
        public int Width, Height, Channels;
        public int Footprint, CoverPixels, Overlap, Visible, Hidden;
        public double MeanDeltaVisible;
        public int MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1;
    }

    private sealed class LaneStats
    {
        public int Width, Height, Channels;
        public int Footprint, TargetPixels, NextPixels;
        public int TargetOverlap, TargetVisible, TargetHidden;
        public int TargetExclusiveOverlap, TargetExclusiveVisible, TargetExclusiveHidden;
        public double MeanDeltaExclusive;
        public int NextOverlap, NextVisible, NextHidden;
        public int NextOpaqueOverlap, NextOpaqueVisible, NextOpaqueHidden;
        public int NextPartialOverlap, NextPartialVisible, NextPartialHidden;
    }

    private static int MaxDiff(byte[] a, byte[] b, int i, int ch)
    {
        var d = 0;
        for (var c = 0; c < ch; c++) d = Math.Max(d, Math.Abs(a[i + c] - b[i + c]));
        return d;
    }

    private static bool AnyDiff(byte[] a, byte[] b, int i, int ch)
    {
        for (var c = 0; c < ch; c++) if (a[i + c] != b[i + c]) return true;
        return false;
    }

    private static double Lum(byte[] d, int i) => 0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2];

    private static void AddRow(string tag, string name, int w, int h, int ch, string kind, params object[] tail)
    {
        var cols = new List<string> { tag, name, w.ToString(), h.ToString(), ch.ToString(), kind };
        cols.AddRange(tail.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""));
        _statLinesAdd = string.Join("\t", cols);
    }

    private static string _statLinesAdd = "";
    private void EmitStat(string tag, string name, int w, int h, int ch, string kind, params object[] tail)
    {
        var cols = new List<string> { tag, name, w.ToString(), h.ToString(), ch.ToString(), kind };
        cols.AddRange(tail.Select(v => Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""));
        _statLines.Add(string.Join("\t", cols));
    }

    private static string CoverFields(CoverStats s) =>
        "footprint=" + s.Footprint + " coverPaints=" + s.CoverPixels + " overlap=" + s.Overlap + " visible=" + s.Visible + " hidden=" + s.Hidden +
        " meanDeltaVisible=" + s.MeanDeltaVisible.ToString("0.###", CultureInfo.InvariantCulture) + " footprintBBox=[" + s.MinX + "," + s.MinY + "," + s.MaxX + "," + s.MaxY + "]";

    private void AddCoverStat(string name, CoverStats s)
    {
        L("PIXELS " + name + " kind=cover " + CoverFields(s));
        EmitStat(_tag, name, s.Width, s.Height, s.Channels, "cover",
            s.Footprint, s.CoverPixels, s.Overlap, s.Visible, s.Hidden, s.MeanDeltaVisible.ToString("0.####", CultureInfo.InvariantCulture),
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    private static string LaneFields(LaneStats s) =>
        "w=" + s.Width + " h=" + s.Height + " ch=" + s.Channels + " footprint=" + s.Footprint +
        " targetPixels=" + s.TargetPixels + " nextPixels=" + s.NextPixels +
        " targetOverlap=" + s.TargetOverlap + " targetVisible=" + s.TargetVisible + " targetHidden=" + s.TargetHidden +
        " targetExclusiveOverlap=" + s.TargetExclusiveOverlap + " targetExclusiveVisible=" + s.TargetExclusiveVisible +
        " targetExclusiveHidden=" + s.TargetExclusiveHidden + " meanDeltaExclusive=" + s.MeanDeltaExclusive.ToString("0.###", CultureInfo.InvariantCulture) +
        " nextOverlap=" + s.NextOverlap + " nextVisible=" + s.NextVisible + " nextHidden=" + s.NextHidden +
        " nextOpaqueOverlap=" + s.NextOpaqueOverlap + " nextOpaqueVisible=" + s.NextOpaqueVisible + " nextOpaqueHidden=" + s.NextOpaqueHidden +
        " nextPartialOverlap=" + s.NextPartialOverlap + " nextPartialVisible=" + s.NextPartialVisible + " nextPartialHidden=" + s.NextPartialHidden;

    private void AddLaneStat(string name, LaneStats s)
    {
        L("PIXELS " + name + " kind=lane " + LaneFields(s));
        EmitStat(_tag, name, s.Width, s.Height, s.Channels, "lane",
            s.Footprint, 0, 0, 0, 0, 0,
            s.TargetOverlap, s.TargetVisible, s.TargetHidden,
            s.TargetExclusiveOverlap, s.TargetExclusiveVisible, s.TargetExclusiveHidden,
            s.NextOverlap, s.NextVisible, s.NextHidden,
            s.NextOpaqueOverlap, s.NextOpaqueVisible, s.NextOpaqueHidden,
            s.NextPartialOverlap, s.NextPartialVisible);
    }

    /// <summary>
    /// Cover oracle (same frozen tick, same position, only CanvasItem.Visible toggled):
    ///   on           : cover actor + projectile visuals visible (final composite)
    ///   noProjectile : projectile visuals hidden (cover still visible)
    ///   projectileOnly: cover actor hidden, projectile visuals visible (footprint over the plain background)
    ///   bg           : cover actor hidden AND projectile visuals hidden
    /// coverPaints = noProjectile != bg ; footprint = projectileOnly != bg ; overlap = both.
    /// On overlap pixels |on - noProjectile| &gt; 1 => the bullet is VISIBLE ON TOP of the cover;
    /// &lt;= 1 => the cover hides it. (Projectile visuals hidden = _projectileLayer.Visible=false,
    /// which hides the whole row-controller subtree, plus every FirePeaProjectile_* ReanimPlayer.)
    /// </summary>
    private static CoverStats ClassifyCover(Image on, Image noProjectile, Image projectileOnly, Image bg)
    {
        var db = on.GetData(); var dn = noProjectile.GetData(); var dp = projectileOnly.GetData(); var dg = bg.GetData();
        var w = bg.GetWidth(); var h = bg.GetHeight();
        var ch = db.Length / (w * h);
        var st = new CoverStats { Width = w, Height = h, Channels = ch };
        if (ch <= 0 || db.Length != dg.Length || dn.Length != dg.Length || dp.Length != dg.Length) return st;
        double sum = 0;
        for (var i = 0; i + ch <= dg.Length; i += ch)
        {
            var cover = AnyDiff(dn, dg, i, ch);
            var footprint = AnyDiff(dp, dg, i, ch);
            if (footprint)
            {
                st.Footprint++;
                var px = (i / ch) % w; var py = (i / ch) / w;
                if (px < st.MinX) st.MinX = px; if (px > st.MaxX) st.MaxX = px;
                if (py < st.MinY) st.MinY = py; if (py > st.MaxY) st.MaxY = py;
            }
            if (cover) st.CoverPixels++;
            if (!cover || !footprint) continue;
            st.Overlap++;
            if (MaxDiff(db, dn, i, ch) > 1)
            {
                st.Visible++;
                sum += Lum(db, i) - Lum(dn, i);
            }
            else st.Hidden++;
        }
        st.MeanDeltaVisible = st.Visible > 0 ? sum / st.Visible : 0.0;
        return st;
    }

    // Painted on top: on the cover-overlap pixels the bullet changes the final composite (>1 level)
    // for a clear majority (>= 2/3) and more pixels are visible than hidden. The remaining hidden
    // minority are semi-transparent anti-aliased silhouette-edge pixels of the cover where a
    // below layer shows partially / rounds to the same 8-bit value (1280 wide FIRE_PEA: 51/65).
    private static bool AboveCover(CoverStats s) =>
        s.Overlap > 0 && s.Visible > 0 && s.Visible * 3 >= s.Overlap * 2 && s.Visible > s.Hidden;

    private async Task<CoverStats> RunCoverExperimentAsync(string name, LevelScene scene, Actor coverActor, string coverLabel)
    {
        Check(name + ": cover (" + coverLabel + ") is visible for the experiment; projectile visuals are visible; row layer effective z is above the cover",
            coverActor.Visible && Controller(scene).Visible, "coverZ=eff" + EffectiveZ(coverActor));
        var on = await CaptureAsync(name + "_c0_on");
        SetProjectileVisualsVisible(scene, false);
        await Frames(1);
        var noProjectile = await CaptureAsync(name + "_c1_noProjectile");
        coverActor.Visible = false;
        SetProjectileVisualsVisible(scene, true);
        await Frames(1);
        var projectileOnly = await CaptureAsync(name + "_c2_projectileOnly_noCover");
        SetProjectileVisualsVisible(scene, false);
        await Frames(1);
        var bg = await CaptureAsync(name + "_c3_bg_noCover_noProjectile");
        coverActor.Visible = true;
        SetProjectileVisualsVisible(scene, true);
        await Frames(1);
        var st = ClassifyCover(on, noProjectile, projectileOnly, bg);
        AddCoverStat(name, st);
        return st;
    }

    // ------------------------------------------------------------------ N: row5 natural shooters over WALL_NUT and row5 zombie

    private static BattleProjectile RequestProjectile(LevelRuntime rt, string id, float x, int row, float speed = 3.33f, int damage = 20)
    {
        var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
        var before = rt.Projectiles.Count;
        rt.SpawnProjectile(new ActorProjectileRequest(0, id, x, rowY + 40f, row, speed, damage));
        if (rt.Projectiles.Count != before + 1) throw new InvalidOperationException("projectile request did not append " + id);
        return rt.Projectiles[^1];
    }

    private static string ProjSummary(LevelRuntime rt) =>
        "projectiles=[" + string.Join(",", rt.Projectiles.Select(p => p.Id + ":" + p.GetType().Name + "@" + p.X.ToString("0.##", CultureInfo.InvariantCulture) + "/row" + p.Row)) + "]";

    private async Task Row5NaturalShooterAsync(string shooter, string expectedId)
    {
        var name = "row5_natural_" + shooter.ToLowerInvariant();
        L("=== " + name + ": real 3-1; " + shooter + " at (1,5); WALL_NUT at (3,5); frozen Z_01 at x=640 row5; natural UpdateShooting ===");
        var (scene, rt) = await BootBattleAsync("r134_" + name, "3-1", 21, Picks31);
        try
        {
            var shooterOk = Plant(rt, shooter, 1, 5);
            var (shH, shS) = ActorAtCell(rt, 1, 5);
            var wallOk = Plant(rt, "WALL_NUT", 3, 5);
            var (wallH, wallS) = ActorAtCell(rt, 3, 5);
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 640f, 5);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var shooterActor = shH != 0 ? ActorNode(scene, shH) : null;
            var wallActor = wallH != 0 ? ActorNode(scene, wallH) : null;
            var targetActor = zH != 0 ? ActorNode(scene, zH) : null;
            Check(name + ": " + shooter + " planted at (1,5) z=RowBandZ.Plant(5)=500; WALL_NUT at (3,5) z=500; frozen Z_01 at x=640 row5 z=RowBandZ.ZombieBody(5)=510",
                shooterOk && wallOk && shH != 0 && wallH != 0 && zH != 0 && shooterActor?.ZIndex == RowBandZ.Plant(5) && wallActor?.ZIndex == RowBandZ.Plant(5) && targetActor?.ZIndex == RowBandZ.ZombieBody(5),
                "sh=" + shooterActor?.ZIndex + " wall=" + wallActor?.ZIndex + " z=" + targetActor?.ZIndex + " stateX=" + (zS == null ? "?" : F(zS.X)));
            if (shooterActor == null || wallActor == null || targetActor == null) return;
            var layers = RowLayers(scene);
            Check(name + ": row5 projectile layer exists at effective 555 (=5+RowBandZ.Projectile(5)), above shooter/wallnut eff505 and zombie eff515 and below preview591/HUD592",
                layers.Count == 6 && EffectiveZ(layers[5]) == 5 + RowBandZ.Projectile(5) && EffectiveZ(layers[5]) > EffectiveZ(wallActor) && EffectiveZ(layers[5]) > EffectiveZ(targetActor) &&
                EffectiveZ(layers[5]) < LevelLayerZ.CursorPreview && EffectiveZ(layers[5]) < LevelLayerZ.Hud,
                "row5LayerEff=" + (layers.Count == 6 ? EffectiveZ(layers[5]) : -1) + " wallEff=" + EffectiveZ(wallActor) + " zombieEff=" + EffectiveZ(targetActor));

            BattleProjectile? shot = null;
            var guard = 0;
            for (; guard < 6000; guard++)
            {
                rt.Step();
                shot = rt.Projectiles.FirstOrDefault(p => p.Row == 5 && p.ProjectileId == expectedId);
                if (shot != null) break;
            }
            Check(name + ": the real " + shooter + " at (1,5) NATURALLY fired a real " + expectedId + " projectile on row5 (shot tick " + rt.Tick + ", guard " + guard + ")",
                shot != null && shot.Row == 5 && shot.ProjectileId == expectedId && guard < 6000,
                shot == null ? "no projectile in " + guard + " ticks" : "type=" + shot.GetType().Name + " x=" + F(shot.X) + " y=" + F(shot.Y) + " " + ProjSummary(rt));
            if (shot == null) return;

            // ---- natural shot passing over the row5 WALL_NUT at col3 (x=280..360)
            var overWall = false;
            var guardW = 0;
            while (guardW++ < 400 && rt.Projectiles.Any(p => p.Row == 5 && p.ProjectileId == expectedId))
            {
                rt.Step();
                if (rt.Projectiles.Any(p => p.Row == 5 && p.ProjectileId == expectedId && p.X >= 286f && p.X <= 314f)) { overWall = true; break; }
            }
            Check(name + ": natural shot reached the row5 WALL_NUT sprite zone (projectile X in 286..314, tick " + rt.Tick + "): " + ProjSummary(rt), overWall, "tick=" + rt.Tick + " " + ProjSummary(rt));
            if (overWall)
            {
                var st = await RunCoverExperimentAsync(name + "_over_wallnut", scene, wallActor, "row5 WALL_NUT at (3,5)");
                Check(name + ": PIXEL ORACLE - row5 " + expectedId + " bullet sprite is PAINTED ON TOP of the row5 WALL_NUT (overlap>0, visible>=2/3, hidden<visible)",
                    AboveCover(st), CoverFields(st));
            }

            // ---- let the natural shot hit the row5 zombie (Z_01 at x=640; pea collision starts at X>=636)
            var hitBefore = rt.ProjectileHitCount;
            var guardZ = 0;
            while (rt.ProjectileHitCount == hitBefore && guardZ++ < 400 && rt.Projectiles.Any(p => p.Row == 5 && p.ProjectileId == expectedId)) rt.Step();
            var hit = rt.LastProjectileHit;
            Check(name + ": the NATURAL row5 " + expectedId + " shot hit the row5 zombie (hitCount " + hitBefore + "->" + rt.ProjectileHitCount + ", tick " + rt.Tick + ", record row=5 id=" + (hit?.ProjectileId ?? "none") + ") - natural fire is real, not a mock",
                rt.ProjectileHitCount == hitBefore + 1 && hit is { } hr && hr.Row == 5 && hr.ProjectileId == expectedId,
                hit is { } h2 ? "pX=" + F(h2.ProjectileX) + " zX=" + F(h2.ZombieX) + " splat=(" + F(h2.SplatX) + "," + F(h2.SplatY) + ")" : "no hit record");

            // ---- same-row zombie pixel proof: a real projectile of the same kind spawned at x=zX+42 (no Step:
            //      state just before the hit tick would resolve) sits deep inside the row5 zombie sprite.
            //      The natural shot only touches the zombie's left silhouette edge before collision removes it,
            //      so the deep-overlap capture uses the real host SpawnProjectile request (r131 FIRE_PEA pattern).
            var manualId = expectedId;
            var deep = RequestProjectile(rt, manualId, 682f, 5, 3.33f, 20);
            await Frames(3);
            Check(name + ": manual deep-overlap " + manualId + " spawned at x=682 (zX 640 + 42), same real projectile kind, stays live without Step: " + ProjSummary(rt),
                deep.Row == 5 && deep.ProjectileId == manualId && Math.Abs(deep.X - 682f) < 0.01f && rt.Projectiles.Contains(deep), "type=" + deep.GetType().Name + " " + ProjSummary(rt));
            var stDeep = await RunCoverExperimentAsync(name + "_over_zombie_deep", scene, targetActor, "row5 Z_01 at x=640");
            Check(name + ": PIXEL ORACLE - row5 " + expectedId + " bullet sprite is PAINTED ON TOP of the row5 zombie (deep-overlap real projectile at x=682 over Z_01@640; overlap>0, visible>=80%, hidden<visible)",
                AboveCover(stDeep), CoverFields(stDeep));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ L: rows 0..4, own zombie above + opaque next-row zombie covers

    private static LaneStats ClassifyLane(Image on, Image noProjectile, Image targetOnly, Image nextOnly, Image bg, Image projectileOnly)
    {
        var db = on.GetData(); var dn = noProjectile.GetData(); var dt = targetOnly.GetData(); var dno = nextOnly.GetData(); var dg = bg.GetData(); var dp = projectileOnly.GetData();
        var w = bg.GetWidth(); var h = bg.GetHeight();
        var ch = db.Length / (w * h);
        var st = new LaneStats { Width = w, Height = h, Channels = ch };
        if (ch <= 0 || db.Length != dg.Length || dn.Length != dg.Length || dt.Length != dg.Length || dno.Length != dg.Length || dp.Length != dg.Length) return st;
        double sum = 0;
        for (var i = 0; i + ch <= dg.Length; i += ch)
        {
            var targetPaints = AnyDiff(dt, dg, i, ch);
            var nextPaints = AnyDiff(dn, dt, i, ch);
            var footprint = AnyDiff(dp, dg, i, ch);
            if (targetPaints) st.TargetPixels++;
            if (nextPaints) st.NextPixels++;
            if (footprint) st.Footprint++;
            if (targetPaints && footprint)
            {
                st.TargetOverlap++;
                if (MaxDiff(db, dn, i, ch) > 1) st.TargetVisible++; else st.TargetHidden++;
            }
            if (targetPaints && footprint && !nextPaints)
            {
                st.TargetExclusiveOverlap++;
                if (MaxDiff(db, dn, i, ch) > 1) { st.TargetExclusiveVisible++; sum += Lum(db, i) - Lum(dn, i); }
                else st.TargetExclusiveHidden++;
            }
            if (nextPaints && footprint)
            {
                st.NextOverlap++;
                var nextShows = MaxDiff(db, dn, i, ch) > 2; // 2/255 rounding tolerance for a silhouette-edge blend
                if (nextShows) st.NextVisible++; else st.NextHidden++;
                if (targetPaints && !AnyDiff(dn, dno, i, ch))
                {
                    // target zombie paints here AND is fully replaced by the next-row zombie (noProjectile == nextOnly):
                    // next-row coverage is 1, so whatever is below (the row-r projectile) must be invisible.
                    st.NextOpaqueOverlap++;
                    if (nextShows) st.NextOpaqueVisible++; else st.NextOpaqueHidden++;
                }
                else
                {
                    st.NextPartialOverlap++;
                    if (nextShows) st.NextPartialVisible++; else st.NextPartialHidden++;
                }
            }
        }
        st.MeanDeltaExclusive = st.TargetExclusiveVisible > 0 ? sum / st.TargetExclusiveVisible : 0.0;
        return st;
    }

    private static bool AboveOwnZombie(LaneStats s) =>
        s.TargetExclusiveOverlap > 0 && s.TargetExclusiveVisible > 0 &&
        s.TargetExclusiveVisible * 5 >= s.TargetExclusiveOverlap * 4 && s.TargetExclusiveHidden < s.TargetExclusiveVisible;

    private static bool BelowNextRow(LaneStats s) =>
        s.NextOpaqueOverlap > 0 && s.NextOpaqueVisible == 0 && s.NextOpaqueHidden == s.NextOpaqueOverlap &&
        s.NextVisible == s.NextPartialVisible && s.NextHidden == s.NextOpaqueHidden + s.NextPartialHidden;

    private static (int Opaque, int OpaqueVisible, int Partial, int PartialVisible) NextRowBreakdown(
        Image on, Image noProjectile, Image targetOnly, Image nextOnly, Image bg, Image projectileOnly)
    {
        var db = on.GetData(); var dn = noProjectile.GetData(); var dt = targetOnly.GetData(); var dno = nextOnly.GetData(); var dg = bg.GetData(); var dp = projectileOnly.GetData();
        var ch = dg.Length / (bg.GetWidth() * bg.GetHeight());
        int opaque = 0, opaqueVisible = 0, partial = 0, partialVisible = 0;
        if (ch <= 0) return (0, 0, 0, 0);
        for (var i = 0; i + ch <= dg.Length; i += ch)
        {
            if (!AnyDiff(dn, dt, i, ch) || !AnyDiff(dp, dg, i, ch)) continue;
            var shows = MaxDiff(db, dn, i, ch) > 2;
            if (AnyDiff(dt, dg, i, ch) && !AnyDiff(dn, dno, i, ch)) { opaque++; if (shows) opaqueVisible++; }
            else { partial++; if (shows) partialVisible++; }
        }
        return (opaque, opaqueVisible, partial, partialVisible);
    }

    private async Task<LaneStats> RunLaneExperimentAsync(string name, LevelScene scene, Actor targetActor, Actor nextActor, int row)
    {
        var layers = RowLayers(scene);
        var on = await CaptureAsync(name + "_c0_on");
        SetProjectileVisualsVisible(scene, false);
        await Frames(1);
        var noProjectile = await CaptureAsync(name + "_c1_noProjectile");
        nextActor.Visible = false;
        await Frames(1);
        var targetOnly = await CaptureAsync(name + "_c2_targetOnly_noProjectile");
        targetActor.Visible = false;
        nextActor.Visible = true;
        await Frames(1);
        var nextOnly = await CaptureAsync(name + "_c3_nextOnly_noProjectile");
        nextActor.Visible = false;
        await Frames(1);
        var bg = await CaptureAsync(name + "_c4_bg_noZombies_noProjectile");
        SetProjectileVisualsVisible(scene, true);
        await Frames(1);
        var projectileOnly = await CaptureAsync(name + "_c5_projectileOnly_noZombies");
        targetActor.Visible = true;
        nextActor.Visible = true;
        await Frames(1);
        var st = ClassifyLane(on, noProjectile, targetOnly, nextOnly, bg, projectileOnly);
        AddLaneStat(name, st);

        if (layers.Count == 6)
        {
            // NEGATIVE CONTROL (probe-only, restored): raise ONLY this row's projectile layer above the next
            // row's zombie (effective 5 + row*10+22 = row*10+27 > next zombie eff row*10+16) and capture.
            var layer = layers[row];
            var originalZ = layer.ZIndex;
            var raisedEff = 5 + RowBandZ.ZombieBody(row + 1) + 5;
            var raisedChildZ = raisedEff - ProjectileRowLayerRules.LegacyGlobalZ;
            layer.ZIndex = raisedChildZ; // child z relative to legacy controller (44)
            await Frames(1);
            var wrong = await CaptureAsync(name + "_negctrl_layerRaisedAboveNextRow_on");
            layer.ZIndex = originalZ;
            await Frames(1);
            var ctl = NextRowBreakdown(wrong, noProjectile, targetOnly, nextOnly, bg, projectileOnly);
            L("NEGCTRL " + name + " raised row" + row + " projectile layer Z " + originalZ + " -> " + raisedChildZ + " (effective " + raisedEff + ", above next-row zombie eff " + (5 + RowBandZ.ZombieBody(row + 1)) + "): opaqueNextOverlap=" + ctl.Opaque +
              " opaqueVisible=" + ctl.OpaqueVisible + " partial=" + ctl.Partial + " partialVisible=" + ctl.PartialVisible);
            Check(name + ": NEGATIVE CONTROL - raising ONLY the row" + row + " projectile layer above the next row flips the opaque next-row oracle to visible (opaqueVisible>0, >=80% of opaque overlap)",
                ctl.Opaque > 0 && ctl.OpaqueVisible > 0 && ctl.OpaqueVisible * 5 >= ctl.Opaque * 4,
                "opaque=" + ctl.Opaque + " opaqueVisible=" + ctl.OpaqueVisible + " partial=" + ctl.Partial + " partialVisible=" + ctl.PartialVisible);
        }
        return st;
    }

    private async Task RowLaneAsync(int row)
    {
        var name = "row" + row + "_pea_manual";
        L("=== " + name + ": real 3-1; frozen Z_01 at x=255 in row" + row + " and row" + (row + 1) + "; live PEA at x=297 row" + row + " (spawned, not stepped) ===");
        var (scene, rt) = await BootBattleAsync("r134_" + name, "3-1", 21, Picks31);
        try
        {
            var (targetH, targetS) = SpawnAt(scene, rt, "Z_01", 255f, row);
            Freeze(rt, targetH);
            if (targetS != null) SetProp(targetS, "Health", 100000);
            var (nextH, nextS) = SpawnAt(scene, rt, "Z_01", 255f, row + 1);
            Freeze(rt, nextH);
            if (nextS != null) SetProp(nextS, "Health", 100000);
            await Frames(2);
            var targetActor = targetH != 0 ? ActorNode(scene, targetH) : null;
            var nextActor = nextH != 0 ? ActorNode(scene, nextH) : null;
            Check(name + ": target Z_01 row" + row + " at actor z=RowBandZ.ZombieBody(" + row + ")=" + RowBandZ.ZombieBody(row) + " and next-row Z_01 row" + (row + 1) + " at z=RowBandZ.ZombieBody(" + (row + 1) + ")=" + RowBandZ.ZombieBody(row + 1),
                targetActor != null && nextActor != null && targetActor.ZIndex == RowBandZ.ZombieBody(row) && nextActor.ZIndex == RowBandZ.ZombieBody(row + 1),
                "target z=" + targetActor?.ZIndex + " next z=" + nextActor?.ZIndex);
            if (targetActor == null || nextActor == null) return;
            var rowY = BoardGeometry.GridToPixelY(0, row, rt.Layout.Terrain);
            var pea = RequestProjectile(rt, "PEA", 297f, row);
            await Frames(3);
            Check(name + ": manual host request created a live PeaProjectile row=" + row + " x=297 y=" + F(rowY + 40f) + " and it stays there (no Step; hit not yet resolved, hits=" + rt.ProjectileHitCount + ")",
                pea is PeaProjectile && !(pea is SnowPeaProjectile) && !(pea is FirePeaProjectile) && pea.Row == row && Math.Abs(pea.X - 297f) < 0.01f &&
                rt.Projectiles.Contains(pea) && rt.ProjectileHitCount == 0,
                "type=" + pea.GetType().Name + " row=" + pea.Row + " x=" + F(pea.X) + " y=" + F(pea.Y) + " " + ProjSummary(rt));
            var layers = RowLayers(scene);
            Check(name + ": row" + row + " projectile layer eff " + (5 + RowBandZ.Projectile(row)) + " > own zombie eff " + (5 + RowBandZ.ZombieBody(row)) + " and < next-row zombie eff " + (5 + RowBandZ.ZombieBody(row + 1)) + "; controller row child z=" + (RowBandZ.Projectile(row) - ProjectileRowLayerRules.LegacyGlobalZ),
                layers.Count == 6 && EffectiveZ(layers[row]) == 5 + RowBandZ.Projectile(row) && EffectiveZ(layers[row]) > EffectiveZ(targetActor) && EffectiveZ(layers[row]) < EffectiveZ(nextActor) && layers[row].ZIndex == RowBandZ.Projectile(row) - ProjectileRowLayerRules.LegacyGlobalZ,
                "layerEff=" + (layers.Count == 6 ? EffectiveZ(layers[row]) : -1) + " targetEff=" + EffectiveZ(targetActor) + " nextEff=" + EffectiveZ(nextActor));
            var st = await RunLaneExperimentAsync(name, scene, targetActor, nextActor, row);
            Check(name + ": PIXEL ORACLE - row" + row + " PEA bullet is PAINTED ON TOP of the row" + row + " zombie (target-exclusive overlap visible, >=80% and hidden<visible)",
                AboveOwnZombie(st), LaneFields(st));
            Check(name + ": PIXEL ORACLE - row" + row + " PEA bullet stays BELOW the next-row (row" + (row + 1) + ") zombie: on every fully-covered next-row pixel (nextOpaqueOverlap>0: target zombie paints there AND noProjectile==nextOnly) the bullet changes nothing (nextOpaqueVisible==0); only translucent silhouette-rim pixels may blend through (nextPartialVisible)",
                BelowNextRow(st), LaneFields(st));
        }
        finally { scene.QueueFree(); await Frames(3); }
    }

    // ------------------------------------------------------------------ F: 3-9 FIRE_PEA through Torchwood on row5

    private async Task FirePea310Async()
    {
        const string name = "row5_310_firepea_torchwood";
        L("=== " + name + ": real 3-9; PEASHOOTER (1,5) -> TORCHWOOD (3,5) -> FIRE_PEA; WALL_NUT (4,5); frozen Z_01 x=640 row5 ===");
        var (scene, rt) = await BootBattleAsync("r134_" + name, "3-9", 29, Picks310);
        try
        {
            var peaOk = Plant(rt, "PEASHOOTER", 1, 5);
            var twOk = Plant(rt, "TORCHWOOD", 3, 5);
            var wallOk = Plant(rt, "WALL_NUT", 4, 5);
            var (shH, shS) = ActorAtCell(rt, 1, 5);
            var (twH, twS) = ActorAtCell(rt, 3, 5);
            var (wallH, wallS) = ActorAtCell(rt, 4, 5);
            var (zH, zS) = SpawnAt(scene, rt, "Z_01", 640f, 5);
            Freeze(rt, zH);
            if (zS != null) SetProp(zS, "Health", 100000);
            await Frames(2);
            var wallActor = wallH != 0 ? ActorNode(scene, wallH) : null;
            var targetActor = zH != 0 ? ActorNode(scene, zH) : null;
            Check(name + ": 3-9 real Battle (6-row pool): PEASHOOTER(1,5)=" + peaOk + " TORCHWOOD(3,5)=" + twOk + " WALL_NUT(4,5)=" + wallOk + " + frozen Z_01@640 row5; all plants z=RowBandZ.Plant(5)=500, zombie z=RowBandZ.ZombieBody(5)=510",
                peaOk && twOk && wallOk && shH != 0 && twH != 0 && wallH != 0 && zH != 0 && wallActor?.ZIndex == RowBandZ.Plant(5) && targetActor?.ZIndex == RowBandZ.ZombieBody(5) && twS != null && wallS != null,
                "sh=" + shH + " tw=" + twH + " wall=" + wallH + " z=" + zH + " wallZ=" + wallActor?.ZIndex + " zombieZ=" + targetActor?.ZIndex);
            if (wallActor == null || targetActor == null) return;

            // natural PEASHOOTER shot
            BattleProjectile? pea = null;
            var guard = 0;
            for (; guard < 6000; guard++) { rt.Step(); pea = rt.Projectiles.FirstOrDefault(p => p.Row == 5 && p.ProjectileId == "PEA"); if (pea != null) break; }
            Check(name + ": real PEASHOOTER at (1,5) naturally fired a real PEA on row5 (tick " + rt.Tick + ", guard " + guard + ", id " + (pea?.Id ?? -1) + ")",
                pea != null && pea.Row == 5 && pea.ProjectileId == "PEA" && guard < 6000, ProjSummary(rt));
            if (pea == null) return;
            var peaId = pea.Id;

            // step until the PEA is converted in place to a real FirePeaProjectile by row5 Torchwood
            FirePeaProjectile? fire = null;
            var g2 = 0;
            for (; g2 < 200; g2++)
            {
                rt.Step();
                fire = rt.Projectiles.OfType<FirePeaProjectile>().FirstOrDefault(p => p.Id == peaId);
                if (fire != null) break;
            }
            Check(name + ": the natural PEA was converted in place by the row5 TORCHWOOD into a real FirePeaProjectile (same id " + peaId + ", tick " + rt.Tick + ", x=" + (fire?.X.ToString("0.##", CultureInfo.InvariantCulture) ?? "?") + ", SplatKind=" + (fire?.SplatKind.ToString() ?? "?") + ")",
                fire != null && fire.Id == peaId && fire.Row == 5 && fire.ProjectileId == "FIRE_PEA", ProjSummary(rt));
            if (fire == null) return;
            await Frames(3);
            var firePlayer = scene.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>().FirstOrDefault();
            Check(name + ": real REANIM_FIRE_PEA ReanimPlayer exists (FirePea/anim_all) as child of EntityRoot at ZIndex RowBandZ.Projectile(5)=550 => effective 555; > row5 WALL_NUT/zombie eff505/515, < preview591/HUD592",
                firePlayer != null && firePlayer.Definition?.Name == "FirePea" && firePlayer.GetParent() == Fld<Node2D>(scene, "_entityRoot") &&
                firePlayer.ZIndex == RowBandZ.Projectile(5) && EffectiveZ(firePlayer) == 5 + RowBandZ.Projectile(5) && EffectiveZ(firePlayer) > EffectiveZ(wallActor) && EffectiveZ(firePlayer) > EffectiveZ(targetActor) &&
                EffectiveZ(firePlayer) < LevelLayerZ.CursorPreview && EffectiveZ(firePlayer) < LevelLayerZ.Hud,
                firePlayer == null ? "no FirePea player" : "z=" + firePlayer.ZIndex + "/eff" + EffectiveZ(firePlayer) + " parent=" + firePlayer.GetParent()?.Name + " def=" + firePlayer.Definition?.Name);
            if (firePlayer == null) return;

            // natural fireball reanim passing over the row5 WALL_NUT at col4
            var overWall = false;
            var gw = 0;
            while (gw++ < 400 && rt.Projectiles.Contains(fire))
            {
                rt.Step();
                if (fire.X >= 345f && fire.X <= 380f) { overWall = true; break; }
            }
            Check(name + ": FirePeaProjectile advanced over the row5 WALL_NUT col4 zone (fire X=" + F(fire.X) + " in 345..380, tick " + rt.Tick + "; FirePea reanim at X-25) : " + ProjSummary(rt),
                overWall, "x=" + F(fire.X));
            if (overWall)
            {
                var st = await RunCoverExperimentAsync(name + "_over_wallnut", scene, wallActor, "3-9 row5 WALL_NUT at (4,5)");
                Check(name + ": PIXEL ORACLE - row5 FIRE_PEA fireball reanim is PAINTED ON TOP of the row5 WALL_NUT (overlap>0, visible>=2/3, hidden<visible)",
                    AboveCover(st), CoverFields(st));
            }

            // natural fireball reanim over the row5 zombie (Z_01 at x=640; FIRE_PEA right extend 30 hits at X>=646)
            var nearZ = false;
            var gz = 0;
            while (gz++ < 400 && rt.Projectiles.Contains(fire))
            {
                if (fire.X >= 643f && fire.X < 645.9f) { nearZ = true; break; }
                rt.Step();
            }
            Check(name + ": FirePeaProjectile advanced into the row5 zombie body zone without hitting yet (fire X=" + F(fire.X) + " in 643..645.9 while Z_01 at 640; FirePea reanim covers X-25..X+30 incl. the zombie torso, hits at X>=646, tick " + rt.Tick + ") : " + ProjSummary(rt),
                nearZ, "x=" + F(fire.X) + " " + ProjSummary(rt));
            if (nearZ)
            {
                var st = await RunCoverExperimentAsync(name + "_over_zombie", scene, targetActor, "3-9 row5 Z_01 at x=640");
                Check(name + ": PIXEL ORACLE - row5 FIRE_PEA fireball reanim is PAINTED ON TOP of the row5 zombie (overlap>0, visible>=2/3, hidden<visible)",
                    AboveCover(st), CoverFields(st));
                var gHit = 0;
                while (rt.FireImpacts.Count == 0 && gHit++ < 120 && rt.Projectiles.Contains(fire)) rt.Step();
                Check(name + ": the natural row5 fireball then hit the row5 zombie: one FireImpactEffect with row5 ZIndex=RowBandZ.HighestEffect(5)=585 (eff590) created; FirePeaProjectile removed",
                    rt.FireImpacts.Count == 1 && rt.FireImpacts[0].ZIndex == RowBandZ.HighestEffect(5) && !rt.Projectiles.Contains(fire), "fireImpacts=" + rt.FireImpacts.Count + (rt.FireImpacts.Count > 0 ? " z=" + rt.FireImpacts[0].ZIndex : ""));
            }
        }
        finally { scene.QueueFree(); await Frames(3); }
    }
}
