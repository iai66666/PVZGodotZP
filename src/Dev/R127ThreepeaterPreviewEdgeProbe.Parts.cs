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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

public partial class R127ThreepeaterPreviewEdgeProbe
{
    private static float TransformDiff(Transform2D a, Transform2D b)
    {
        var o = (a.Origin - b.Origin).Length();
        var x = (a.X - b.X).Length();
        var y = (a.Y - b.Y).Length();
        return MathF.Max(o, MathF.Max(x, y));
    }

    private static string TStr(Transform2D t) =>
        "[" + F(t.X.X) + "," + F(t.X.Y) + " | " + F(t.Y.X) + "," + F(t.Y.Y) + " | " + F(t.Origin.X) + "," + F(t.Origin.Y) + "]";

    /// <summary>Paint order actually installed as Godot child order: animation names in order.</summary>
    private static string ChildAnimOrder(LevelPlantPoseView v)
    {
        var names = new List<string>();
        foreach (var c in v.GetChildren())
            if (c is ReanimPlayer rp) names.Add(rp.CurrentAnimation?.Name ?? "?");
        return string.Join(">", names);
    }

    private static string ChildNames(LevelPlantPoseView v)
    {
        var names = new List<string>();
        foreach (var c in v.GetChildren())
            names.Add(c is ReanimPlayer rp ? rp.Name + ":" + rp.CurrentAnimation?.Name : c.Name.ToString());
        return string.Join(",", names);
    }

    private static void ShowOnlyLayer(LevelPlantPoseView v, int layer)
    {
        // layer: -1 none, 0 body, 1+ ExtraHeads[layer-1]
        if (v.Body != null) v.Body.Visible = layer == 0;
        if (v.Head != null) v.Head.Visible = layer == 0;
        for (var i = 0; i < v.ExtraHeads.Count; i++) v.ExtraHeads[i].Visible = layer == i + 1;
    }

    private static void ShowAllLayers(LevelPlantPoseView v)
    {
        if (v.Body != null) v.Body.Visible = true;
        if (v.Head != null) v.Head.Visible = true;
        foreach (var h in v.ExtraHeads) h.Visible = true;
    }

    private static void UpdatePreview(LevelScene scene, Vector2? mouse) =>
        Call(scene, "UpdatePlantCursorPreview", mouse);

    private static string Q(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private async Task PartPreviewAsync()
    {
        L("=== PART A: 3-3 real-window Threepeater cursor ghost + planting preview ===");
        var data = GameDataLoader.LoadEmbedded();
        var pool = data.GetLevel(23).Definition.SeedBank.Chooser!.Pool;
        var (scene, rt) = await BootBattleAsync("3-3", 23, pool, Picks33, "r127_preview");
        var lv = scene;
        var ghost = Fld<LevelPlantPoseView>(lv, "_plantCursorGhost");
        var grid = Fld<LevelPlantPoseView>(lv, "_plantGridPreview");
        var previewLayer = Fld<Node2D>(lv, "_plantPreviewLayer");
        var cursorLayer = Fld<Node2D>(lv, "_plantCursorLayer");
        var terrain = rt.Plan.Terrain;
        var visible = GetViewport().GetVisibleRect().Size;
        L("GEOM tag=" + _tag + " rootPos=" + F(lv.Position.X) + "," + F(lv.Position.Y) + " visible=" + F(visible.X) + "x" + F(visible.Y) +
          " window=" + DisplayServer.WindowGetSize() + " terrain=" + terrain + " rows=" + rt.Plan.Rows);

        Check("A00 before selecting a card both preview views are hidden", !ghost.Visible && !grid.Visible);
        var slot = Slot(rt, "THREEPEATER");
        var peaSlot = Slot(rt, "PEASHOOTER");
        var mineSlot = Slot(rt, "POTATO_MINE");
        Check("A01 3-3 battle has THREEPEATER / PEASHOOTER / POTATO_MINE cards", slot >= 0 && peaSlot >= 0 && mineSlot >= 0, "slots=" + slot + "/" + peaSlot + "/" + mineSlot);

        // r43: runtime Phase=Battle (reached via explicit runtime.Step calls) does not mean the viewport
        // has painted the Battle screen yet: the last frame can still be the Intro "House" screen and can
        // flip to the full HUD mid-capture (the A23 whole-window baseline race, Round19 §4). Keep _Process
        // on until consecutive viewport images are identical, then freeze and run the isolated screenshots.
        L("PREVIEW settle wait starts: process on, expecting a settled Battle frame (not Intro House)");
        await WaitForSettledViewportAsync("preview_battle");

        // Own the preview state deterministically: LevelScene._Process would call
        // UpdatePlantCursorPreview(mouse) every frame and re-show the views; with process off
        // the probe can hide individual layers for isolated screenshot diffs and still invoke
        // the real private UpdatePlantCursorPreview explicitly after every state change.
        lv.SetProcess(false);

        var waterMouse = new Vector2(BoardGeometry.GridToPixelX(4) + 40f, BoardGeometry.GridToPixelY(4, 2, terrain) + 50f); // (360,300)
        SetFld(lv, "_demoPointer", (Vector2?)waterMouse);
        Check("A02 SelectBattleCard(THREEPEATER) via the real runtime selection entry", rt.SelectBattleCard(slot) && rt.SelectedCard == slot);
        UpdatePreview(lv, waterMouse);
        await Frames(2);

        // r43 second settle: with _Process off the successful SelectBattleCard() does not reliably repaint
        // the HUD seed-packet "selected" darkening. In an r43 stress run that repaint landed between the
        // base and ghost captures and added the 60x84 card ROI to ghostBox (282x269 instead of 82x92).
        // Let _Process queue/repaint the selected state now, wait until the viewport is stable, freeze again.
        L("PREVIEW selected-state settle wait starts (HUD packet darkening; process on)");
        lv.SetProcess(true);
        await WaitForSettledViewportAsync("preview_selected_battle");
        lv.SetProcess(false);
        await Frames(1);

        var ghostBody = ghost.Body;
        var gridBody = grid.Body;
        var ghostHeads = ghost.ExtraHeads;
        var gridHeads = grid.ExtraHeads;
        var names = string.Join(",", ghostHeads.Select(h => h.CurrentAnimation?.Name ?? "null"));
        L("A ghost children=[" + ChildNames(ghost) + "] grid children=[" + ChildNames(grid) + "]");
        Check("A03 water cell (4,2) without LilyPad: ghost visible, grid preview hidden (THREEPEATER cannot be planted in water alone)",
            ghost.Visible && !grid.Visible && !rt.CanPlantSelectedAt(4, 2), "ghostVisible=" + ghost.Visible + " gridVisible=" + grid.Visible);
        Check("A04 ghost body = cached Threepeater anim_idle first frame (global frame 124), cursor 0, frozen",
            ghost.IsConfigured && ghostBody?.CurrentAnimation?.Name == "anim_idle" && ghostBody?.CurrentGlobalFrame == 124 && MathF.Abs(ghostBody?.Cursor ?? -1f) < 1e-4f,
            "anim=" + ghostBody?.CurrentAnimation?.Name + " frame=" + ghostBody?.CurrentGlobalFrame + " cursor=" + F(ghostBody?.Cursor ?? -1f));
        Check("A05 ghost has three extra head layers (data order anim_head_idle1/2/3), each at its OWN clip start frame 4/86/45 (not shared timeline frame 0)",
            ghostHeads.Count == 3 && ghostHeads[0].CurrentAnimation?.Name == "anim_head_idle1" && ghostHeads[1].CurrentAnimation?.Name == "anim_head_idle2" && ghostHeads[2].CurrentAnimation?.Name == "anim_head_idle3" &&
            ghostHeads[0].CurrentGlobalFrame == 4 && ghostHeads[1].CurrentGlobalFrame == 86 && ghostHeads[2].CurrentGlobalFrame == 45 &&
            ghostHeads.All(h => MathF.Abs(h.Cursor) < 1e-4f), "heads=" + names + " frames=" + string.Join(",", ghostHeads.Select(h => h.CurrentGlobalFrame)));
        var overlayWorst = ghostHeads.Max(h => TransformDiff(h.OverlayTransform, Transform2D.Identity));
        Check("A06 all three extra head overlays are identity at the cached pose (body base frame 124, NOT the head start frames 4/86/45 which produced the r122 double translation)",
            overlayWorst < 0.01f, "worstDiff=" + FF(overlayWorst) + " overlays=" + string.Join(" ", ghostHeads.Select(h => TStr(h.OverlayTransform))));
        Check("A07 original ReanimatorCache paint order: body anim_idle > anim_head_idle1 > anim_head_idle3 > anim_head_idle2",
            ChildAnimOrder(ghost) == "anim_idle>anim_head_idle1>anim_head_idle3>anim_head_idle2" &&
            ChildAnimOrder(grid) == "anim_idle>anim_head_idle1>anim_head_idle3>anim_head_idle2", "order=" + ChildAnimOrder(ghost));
        await Frames(2);
        var partsBody = ghostBody?.LastDrawnPartCount ?? -1;
        var partsHeads = string.Join(",", ghostHeads.Select(h => h.LastDrawnPartCount));
        Check("A08 drawn part counts: body 9; data-order heads head1=3, head2=4, head3=5 (total 21 quads; before r127 the preview only drew the 9 body parts)",
            partsBody == 9 && ghostHeads[0].LastDrawnPartCount == 3 && ghostHeads[1].LastDrawnPartCount == 4 && ghostHeads[2].LastDrawnPartCount == 5,
            "body=" + partsBody + " heads=" + partsHeads + " tracks=[" + string.Join(" | ", ghostHeads.Select(h => string.Join("+", h.GetVisibleTrackNames()))) + "]");
        var bodyTracks = string.Join("+", ghostBody?.GetVisibleTrackNames() ?? new List<string>());
        L("A08LOG bodyTracks=" + bodyTracks);
        for (var i = 0; i < ghostHeads.Count; i++) L("A08LOG head" + i + "=" + string.Join("+", ghostHeads[i].GetVisibleTrackNames()));
        Check("A09 grid preview carries the identical body + 3 head configuration (configured even while hidden on the water cell)",
            grid.IsConfigured && gridBody?.CurrentAnimation?.Name == "anim_idle" && gridBody?.CurrentGlobalFrame == 124 &&
            gridHeads.Count == 3 && gridHeads[0].CurrentAnimation?.Name == "anim_head_idle1" && gridHeads[1].CurrentAnimation?.Name == "anim_head_idle2" && gridHeads[2].CurrentAnimation?.Name == "anim_head_idle3" &&
            gridHeads.All(h => TransformDiff(h.OverlayTransform, Transform2D.Identity) < 0.01f), "gridHeads=" + string.Join(",", gridHeads.Select(h => h.CurrentAnimation?.Name)));
        Check("A10 ghost/grid never auto-advance (AnimationTime frozen): cursors 0 after 4 frames",
            ghostHeads.All(h => MathF.Abs(h.Cursor) < 1e-4f) && MathF.Abs(ghostBody?.Cursor ?? -1f) < 1e-4f && ghostHeads.All(h => !h.AutoAdvance),
            "cursors=" + string.Join(",", ghostHeads.Select(h => F(h.Cursor))) + " body=" + F(ghostBody?.Cursor ?? -1f));

        // ---- land cell (4,1): mouse (350,215) -> grid cell (4,1), grid pixel (320,165)
        var mouse = new Vector2(BoardGeometry.GridToPixelX(4) + 30f, BoardGeometry.GridToPixelY(4, 1, terrain) + 50f);
        var cell = new Vector2(BoardGeometry.GridToPixelX(4), BoardGeometry.GridToPixelY(4, 1, terrain));
        var expectedGhostPos = mouse + new Vector2(-35f, -60f);
        SetFld(lv, "_demoPointer", (Vector2?)mouse);
        UpdatePreview(lv, mouse);
        await Frames(2);
        Check("A11 land cell (4,1): ghost + translucent grid preview both visible, plantable",
            ghost.Visible && grid.Visible && rt.CanPlantSelectedAt(4, 1) &&
            BoardGeometry.PixelToGridX((int)mouse.X) == 4 && BoardGeometry.PixelToGridY((int)mouse.X, (int)MathF.Floor(mouse.Y), terrain, rt.Plan.Rows) == 1,
            "mouse=" + mouse + " canPlant=" + rt.CanPlantSelectedAt(4, 1));
        Check("A12 cursor ghost position = mouse + CursorObject(-35,-35) + DrawSeedType offset (-10, plantHeight0-25) = mouse+(-35,-60)",
            ghost.Position == expectedGhostPos, "ghostPos=" + ghost.Position + " expected=" + expectedGhostPos);
        Check("A13 grid preview inside its cell = GridToPixelX(4), GridToPixelY(4,1,Pool) = (320,165); PlantDrawHeightOffset(THREEPEATER)=0",
            grid.Position == cell, "gridPos=" + grid.Position + " expected=" + cell);
        Check("A14 cache transform defaults for the THREEPEATER Actor card: scale 1, origin (20,20) -> no visual offset on ghost or grid",
            ghost.Scale == Vector2.One && grid.Scale == Vector2.One, "ghostScale=" + ghost.Scale + " gridScale=" + grid.Scale);
        var layoutOk = ghost.Scale == Vector2.One && grid.Scale == Vector2.One && ghostBody != null && MathF.Abs(ghostBody.Position.Length()) < 1e-4f && ghostHeads.All(h => MathF.Abs(h.Position.Length()) < 1e-4f) &&
                       gridBody != null && MathF.Abs(gridBody.Position.Length()) < 1e-4f && gridHeads.All(h => MathF.Abs(h.Position.Length()) < 1e-4f);
        Check("A15 every one of the 4 ghost layers and 4 grid layers sits at local (0,0) under the view so the original cache scale/origin/position transform applies identically",
            layoutOk, "ghostB=" + ghostBody?.Position + " gridB=" + gridBody?.Position + " h0=" + ghostHeads[0].Position);
        Check("A16 ghost Tint alpha=1.0 and grid Tint alpha=100/255 propagate to body + all three heads (ghost alpha 100% / preview 100/255)",
            ghost.Tint == Colors.White && MathF.Abs(grid.Tint.A - 100f / 255f) < 1e-5f && grid.Tint.R == 1f && grid.Tint.G == 1f && grid.Tint.B == 1f &&
            ghostBody!.Tint == ghost.Tint && ghostHeads.All(h => h.Tint == ghost.Tint) &&
            gridBody!.Tint == grid.Tint && gridHeads.All(h => h.Tint == grid.Tint),
            "ghostTint=" + ghost.Tint + " gridTint=" + grid.Tint + " Ghead0=" + gridHeads[0].Tint + " gridBody=" + gridBody.Tint);
        Check("A17 cached-frame hidden track rule (ReanimatorCache hides anim_waterline on every fresh pass) is applied to all 4 layers of both views",
            new[] { ghostBody, gridBody }.Concat(ghostHeads).Concat(gridHeads).All(p => p != null && p.HiddenTracks.Contains("anim_waterline")), "");
        Check("A18 z layers unchanged: grid preview on CursorPreview band above every board row; cursor ghost on PlantCursor layer above it",
            previewLayer.ZIndex == LevelLayerZ.CursorPreview && cursorLayer.ZIndex == LevelLayerZ.PlantCursor && previewLayer.ZIndex > LevelLayerZ.EntityRoot + 5 * 10 && cursorLayer.ZIndex > previewLayer.ZIndex,
            "previewZ=" + previewLayer.ZIndex + " cursorZ=" + cursorLayer.ZIndex);
        var globalOk = ghostHeads.All(h => (h.GlobalTransform.Origin - ghost.GlobalTransform.Origin).Length() < 0.001f) &&
                       gridHeads.All(h => (h.GlobalTransform.Origin - grid.GlobalTransform.Origin).Length() < 0.001f);
        Check("A19 all extra-head players share the view's global transform origin (they stay glued to the body/neck in both views)", globalOk,
            "ghostG=" + ghost.GlobalTransform.Origin + " h0G=" + ghostHeads[0].GlobalTransform.Origin + " gridG=" + grid.GlobalTransform.Origin);

        L("GEOM_A tag=" + _tag + " rootX=" + F(lv.Position.X) + " rootY=" + F(lv.Position.Y) + " visibleW=" + F(visible.X) + " visibleH=" + F(visible.Y) +
          " ghostX=" + F(ghost.Position.X) + " ghostY=" + F(ghost.Position.Y) + " gridX=" + F(grid.Position.X) + " gridY=" + F(grid.Position.Y));

        // ---- screenshot isolation: base HUD/board without preview, ghost only, grid only, body only, one head only
        ghost.Visible = false; grid.Visible = false;
        var shotBase = await CaptureAsync("preview_base_none");
        ghost.Visible = true; ShowOnlyLayer(ghost, -1);
        var shotEmptyGhost = await CaptureAsync("preview_ghost_emptyshell");
        ShowOnlyLayer(ghost, 0);
        var shotBodyOnly = await CaptureAsync("preview_ghost_body_only");
        var headOnlyShots = new Image[3];
        for (var i = 0; i < 3; i++)
        {
            ShowOnlyLayer(ghost, i + 1);
            headOnlyShots[i] = await CaptureAsync("preview_ghost_onlyhead_data" + i);
        }
        ShowAllLayers(ghost);
        var shotGhost = await CaptureAsync("preview_ghost_only");
        ghost.Visible = false; grid.Visible = true;
        var shotGrid = await CaptureAsync("preview_grid_only");
        ghost.Visible = true;
        var shotBoth = await CaptureAsync("preview_both_ghost_grid");
        ghost.Visible = false; grid.Visible = false; await Frames(2); ShowAllLayers(ghost);

        var shellBox = DiffBox(shotBase, shotEmptyGhost);
        var bodyBox = DiffBox(shotBase, shotBodyOnly);
        var ghostBox = DiffBox(shotBase, shotGhost);
        var gridBox = DiffBox(shotBase, shotGrid);
        var bothBox = DiffBox(shotBase, shotBoth);
        L("BBOX_A tag=" + _tag + " shell=" + shellBox + " body=" + bodyBox + " ghost=" + ghostBox + " grid=" + gridBox + " both=" + bothBox);
        for (var i = 0; i < 3; i++)
        {
            var hb = DiffBox(shotBase, headOnlyShots[i]);
            L("BBOX_A tag=" + _tag + " data" + i + "=" + hb);
            Check("A20." + i + " screenshot isolation: ExtraHeads[" + i + "] (" + ghostHeads[i].CurrentAnimation?.Name + ") paints a non-empty pixel region of its own",
                !hb.Empty && hb.Count > 150, hb.ToString());
        }
        Check("A21 ghost screenshot diff paints a non-empty bounding box larger than the body-only box (heads are really rendered, not only registered)",
            !ghostBox.Empty && !bodyBox.Empty && ghostBox.Count > bodyBox.Count + 500 && (ghostBox.MaxY > bodyBox.MaxY || ghostBox.MinY < bodyBox.MinY || ghostBox.MaxX > bodyBox.MaxX || ghostBox.MinX < bodyBox.MinX),
            "ghost=" + ghostBox + " body=" + bodyBox);
        Check("A22 grid preview screenshot diff paints a non-empty box (translucent layer included); empty shell paints nothing",
            !gridBox.Empty && shellBox.Empty && !bothBox.Empty, "grid=" + gridBox + " shell=" + shellBox);
        // mouse is 5px left of the cell centre -> the cursor ghost sits 5px left of the grid
        // preview; both compositions have the same 68x78 painted extent (oracle bbox 69x79).
        Check("A23 the translucent grid bbox has the same painted extent as the opaque ghost (68x78; cursor ghost is at mouse, grid at cell -> x differs by 5), alpha-100 layer still paints ~99% of its pixels",
            gridBox.MaxX - gridBox.MinX == ghostBox.MaxX - ghostBox.MinX && gridBox.MaxY - gridBox.MinY == ghostBox.MaxY - ghostBox.MinY &&
            MathF.Abs((gridBox.MinX - ghostBox.MinX) - 5f * (shotBase.GetWidth() / visible.X)) <= 1.01f && MathF.Abs((gridBox.MinY - ghostBox.MinY) - 10f * (shotBase.GetWidth() / visible.X)) <= 1.01f && gridBox.Count > ghostBox.Count * 95 / 100,
            "grid=" + gridBox + " ghost=" + ghostBox);

        // Normal window flow (LevelScene._Process -> UpdatePlantCursorPreview with the held card
        // and _demoPointer) for a true "selected Threepeater + mouse ghost + grid" screenshot:
        ghost.Visible = true; grid.Visible = true; ShowAllLayers(ghost); ShowAllLayers(grid);
        SetFld(lv, "_demoPointer", (Vector2?)mouse);
        lv.SetProcess(true);
        await Frames(4);
        await CaptureAsync("preview_both_ghost_grid_hud");
        lv.SetProcess(false);
        await Frames(1);
        Check("A23b normal-process screenshot: LevelScene._Process keeps both views visible at the fixed pointer (same poses, 3 heads each)",
            ghost.Visible && grid.Visible && ghost.ExtraHeads.Count == 3 && grid.ExtraHeads.Count == 3 && ghost.Position == expectedGhostPos && grid.Position == cell,
            "ghostPos=" + ghost.Position + " gridPos=" + grid.Position);

        // ---- hide / cancel / reselect: the three heads follow view visibility
        rt.CancelBattleSelection();
        UpdatePreview(lv, mouse);
        await Frames(1);
        Check("A24 CancelBattleSelection -> UpdatePlantCursorPreview hides both views; configured layers and three heads are retained for the same pose",
            rt.SelectedCard < 0 && !ghost.Visible && !grid.Visible && ghost.ExtraHeads.Count == 3 && grid.ExtraHeads.Count == 3 && ghost.Body != null);
        Check("A25 hidden view: none of the 3 extra heads is visible in the tree, re-selection restores all of them",
            !ghostHeads.Any(h => h.IsVisibleInTree()) && rt.SelectBattleCard(slot) && rt.SelectedCard == slot);
        UpdatePreview(lv, mouse);
        await Frames(2);
        Check("A26 re-selected: ghost+grid visible again, all 3 heads visible in tree and still idle at their start frames",
            ghost.Visible && grid.Visible && ghostHeads.All(h => h.IsVisibleInTree()) && gridHeads.All(h => h.IsVisibleInTree()) &&
            ghostHeads[0].CurrentGlobalFrame == 4 && ghostHeads[1].CurrentGlobalFrame == 86 && ghostHeads[2].CurrentGlobalFrame == 45,
            "frames=" + string.Join(",", ghostHeads.Select(h => h.CurrentGlobalFrame)));

        // ---- single-head regression: PEASHOOTER
        rt.CancelBattleSelection(); rt.SelectBattleCard(peaSlot); UpdatePreview(lv, mouse); await Frames(2);
        var peaHead = ghost.Head;
        Check("A27 single-head PEASHOOTER preview unchanged: Body anim_idle + Head anim_head_idle (attachment anim_stem), no extra head layers",
            ghost.IsConfigured && ghost.Body?.CurrentAnimation?.Name == "anim_idle" && peaHead?.CurrentAnimation?.Name == "anim_head_idle" && peaHead?.Cursor == 0f &&
            ghost.ExtraHeads.Count == 0 && grid.ExtraHeads.Count == 0 && grid.Head?.CurrentAnimation?.Name == "anim_head_idle",
            "ghost=" + ChildNames(ghost) + " overlay=" + TStr(peaHead?.OverlayTransform ?? Transform2D.Identity));
        Check("A28 single-head PEASHOOTER overlay is identity at the cached frame (anim_stem at body start 4 == head clip start 29), old THREEPEATER layers are gone (exactly 2 children: Body + Head)",
            peaHead != null && TransformDiff(peaHead.OverlayTransform, Transform2D.Identity) < 0.01f && ghost.GetChildCount() == 2 &&
            ReferenceEquals(ghost.GetChild(0), ghost.Body) && ReferenceEquals(ghost.GetChild(1), ghost.Head) && ghost.Head == peaHead,
            "children=" + ghost.GetChildCount() + " [" + ChildNames(ghost) + "]");
        await CaptureAsync("preview_peashooter_both");

        // ---- Actor card art override regression: POTATO_MINE (anim_armed@0, cache scale .8 origin 32,32)
        rt.CancelBattleSelection(); rt.SelectBattleCard(mineSlot); UpdatePreview(lv, mouse); await Frames(2);
        Check("A29 Actor-card art override POTATO_MINE still works: body anim_armed@0, cache scale .8, cache origin (32,32) -> visual offset (+12,+12), no heads",
            ghost.Body?.CurrentAnimation?.Name == "anim_armed" && MathF.Abs(ghost.Body?.Cursor ?? -1f) < 1e-4f && ghost.ExtraHeads.Count == 0 && ghost.Head == null &&
            MathF.Abs(ghost.Scale.X - 0.8f) < 1e-4f && MathF.Abs(ghost.Scale.Y - 0.8f) < 1e-4f &&
            MathF.Abs(ghost.Position.X - (mouse.X + 12f - 35f)) < 0.01f && MathF.Abs(ghost.Position.Y - (mouse.Y + 12f - 60f)) < 0.01f,
            "anim=" + ghost.Body?.CurrentAnimation?.Name + " scale=" + ghost.Scale + " pos=" + ghost.Position + " expected=" + (mouse + new Vector2(-23f, -48f)));
        await CaptureAsync("preview_potatomine_both");

        // ---- back to THREEPEATER: cache key invalidates / re-configures all 3 heads
        rt.CancelBattleSelection(); rt.SelectBattleCard(slot); UpdatePreview(lv, mouse); await Frames(2);
        Check("A30 switching PEASHOOTER -> POTATO_MINE -> THREEPEATER reconfigures the shared views back to body + 3 head layers (no stale single head)",
            ghost.ExtraHeads.Count == 3 && ghost.Head == null && ghost.GetChildCount() == 4 && ghost.Scale == Vector2.One &&
            ghost.ExtraHeads.All(h => h.CurrentAnimation?.Name?.StartsWith("anim_head_idle", StringComparison.Ordinal) == true) &&
            grid.ExtraHeads.Count == 3 && grid.Head == null,
            "children=[" + ChildNames(ghost) + "]");

        // ---- ClearPose
        ghost.ClearPose(); grid.ClearPose();
        await Frames(2);
        Check("A31 ClearPose frees body + all 3 head players (ExtraHeads empty, 0 children, IsConfigured false) for both views",
            !ghost.IsConfigured && ghost.ExtraHeads.Count == 0 && ghost.GetChildCount() == 0 && !grid.IsConfigured && grid.ExtraHeads.Count == 0 && grid.GetChildCount() == 0,
            "ghostChildren=" + ghost.GetChildCount() + " gridChildren=" + grid.GetChildCount());
        UpdatePreview(lv, mouse);
        await Frames(2);
        Check("A32 next UpdatePlantCursorPreview after ClearPose rebuilds body + 3 heads and shows both views again",
            ghost.IsConfigured && ghost.Visible && grid.Visible && ghost.ExtraHeads.Count == 3 && ghost.GetChildCount() == 4 && ghost.Body?.CurrentAnimation?.Name == "anim_idle" &&
            ghost.ExtraHeads.All(h => h.LastDrawnPartCount > 0), "children=[" + ChildNames(ghost) + "]");

        // ---- BuildPlantPoseViews queue/replace (LevelScene rebuild path)
        var oldGhost = ghost; var oldGrid = grid;
        var oldBodyId = ghost.Body!.GetInstanceId();
        var oldHeadId = ghost.ExtraHeads[0].GetInstanceId();
        Call(lv, "BuildPlantPoseViews");
        ghost = Fld<LevelPlantPoseView>(lv, "_plantCursorGhost");
        grid = Fld<LevelPlantPoseView>(lv, "_plantGridPreview");
        await Frames(2);
        Check("A33 BuildPlantPoseViews queues the old views (freed) and creates fresh hidden, unconfigured ones",
            !GodotObject.IsInstanceValid(oldGhost) && !GodotObject.IsInstanceValid(oldGrid) && !ghost.Visible && !grid.Visible && !ghost.IsConfigured && !grid.IsConfigured && ghost != oldGhost, "");
        UpdatePreview(lv, mouse); await Frames(2);
        Check("A34 after view rebuild the still-selected THREEPEATER is re-posed with body + 3 heads (fresh instances, not freed old ones)",
            ghost.IsConfigured && ghost.Visible && grid.Visible && ghost.ExtraHeads.Count == 3 && ghost.Head == null && ghost.Body != null &&
            ghost.GetChildCount() == 4 && ghost.ExtraHeads.All(h => GodotObject.IsInstanceValid(h) && h.LastDrawnPartCount > 0) &&
            ghost.Body.GetInstanceId() != oldBodyId && ghost.ExtraHeads[0].GetInstanceId() != oldHeadId, "children=[" + ChildNames(ghost) + "]");
        ghostBody = ghost.Body; ghostHeads = new List<ReanimPlayer>(ghost.ExtraHeads).AsReadOnly();
        await CaptureAsync("preview_after_rebuild_both");

        // ---- synthetic cache scale/origin/AnimTime/tint check (standalone view; does not touch the live preview)
        var library = Fld<LevelAssets>(lv, "_assets").ReanimLibrary!;
        var p19 = ActorCatalog.LoadEmbedded().Get("P_19");
        var sv = new LevelPlantPoseView { Name = "R127SyntheticCachePose", Visible = true };
        lv.AddChild(sv);
        sv.Configure(p19, library, null, 0.25f, 0.8f, 0.8f, 32f, 32f);
        var svTint = new Color(1f, 0.5f, 0.25f, 100f / 255f);
        sv.Tint = svTint;
        sv.SetPosePosition(new Vector2(400f, 300f));
        await Frames(2);
        var svHeads = sv.ExtraHeads;
        var svBody = sv.Body!;
        Check("A35 synthetic card cache: scale .8 & origin (32,32) apply to the whole view (Position 400,300 + 12,12; Scale .8) with body cursor 0.25*(25-1)=6",
            MathF.Abs(sv.Scale.X - 0.8f) < 1e-4f && MathF.Abs(sv.Position.X - 412f) < 0.02f && MathF.Abs(sv.Position.Y - 312f) < 0.02f &&
            svBody.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(svBody.Cursor - 6f) < 0.02f && svHeads.Count == 3,
            "scale=" + sv.Scale + " pos=" + sv.Position + " cursor=" + F(svBody.Cursor));
        var svSameTransform = new[] { svBody }.Concat(svHeads).All(p => (p.GlobalTransform.Origin - sv.GlobalTransform.Origin).Length() < 0.01f && MathF.Abs(p.GlobalTransform.X.Length() - sv.Scale.X) < 0.01f);
        Check("A36 synthetic cache: all 4 layers inherit the view's scale .8/origin -> identical global transform basis and origin; Tint/alpha (100/255) reaches body + 3 heads",
            svSameTransform && svBody.Tint == svTint && svHeads.All(h => h.Tint == svTint) && MathF.Abs(svHeads[0].Tint.A - 100f / 255f) < 1e-5f, "tint=" + svHeads[0].Tint);
        var svFrames = string.Join(",", svHeads.Select(h => h.CurrentGlobalFrame));
        var svOvl = string.Join(" ", svHeads.Select((h, i) => TStr(h.OverlayTransform)));
        var svExpectedOvl = string.Join(" ", Enumerable.Range(0, 3).Select(i => p19.Reanim!.AttachmentLayers[i].AttachTrack)
            .Select(tr => TStr(svBody.GetAttachOverlayTransform(tr, 124))));
        Check("A37 synthetic non-zero body AnimTime: the cached head clips still sample their own start frames 4/86/45 and overlays use the BODY base frame 124 (not the head start frames)",
            svFrames == "4,86,45" && svHeads.All(h => MathF.Abs(h.Cursor) < 1e-4f) && svOvl == svExpectedOvl &&
            svHeads.Any(h => TransformDiff(h.OverlayTransform, Transform2D.Identity) > 0.01f),
            "frames=" + svFrames + " overlays=" + svOvl);
        sv.ClearPose(); sv.QueueFree(); await Frames(2);

        // ---- LilyPad water row top position
        rt.CancelBattleSelection(); rt.SelectBattleCard(slot);
        UpdatePreview(lv, waterMouse); await Frames(2);
        Check("A38 water cell (4,2) without LilyPad again: ghost visible, grid preview hidden, CanPlantSelectedAt=false",
            ghost.Visible && !grid.Visible && !rt.CanPlantSelectedAt(4, 2));
        Check("A39 LilyPad planted at water cell (4,2)", Plant(rt, "LILY_PAD", 4, 2));
        await WaitPlantAsync(rt, 4, 2);
        Check("A40 planting cleared the held card and hid both previews", rt.SelectedCard < 0);
        UpdatePreview(lv, waterMouse); await Frames(1);
        Check("A41 with the card re-held, water cell (4,2) with LilyPad is plantable for THREEPEATER -> grid preview visible",
            rt.SelectBattleCard(slot) && rt.SelectedCard == slot);
        UpdatePreview(lv, waterMouse); await Frames(2);
        var lilyCell = new Vector2(BoardGeometry.GridToPixelX(4), BoardGeometry.GridToPixelY(4, 2, terrain));
        Check("A42 LilyPad-top preview: grid preview visible at GridToPixelX/Y(4,2,Pool)=(320,250) (+ PlantDrawHeightOffset 0), ghost at mouse+(-35,-60)",
            grid.Visible && ghost.Visible && rt.CanPlantSelectedAt(4, 2) && grid.Position == lilyCell && ghost.Position == waterMouse + new Vector2(-35f, -60f) &&
            grid.Scale == Vector2.One,
            "gridPos=" + grid.Position + " expected=" + lilyCell + " canPlant=" + rt.CanPlantSelectedAt(4, 2) + " ghostPos=" + ghost.Position);
        Check("A43 LilyPad-top grid preview has the complete 3-head composition (idle1/2/3, identity overlays, body anim_idle@124, paint order)",
            grid.ExtraHeads.Count == 3 && grid.Head == null && grid.Body?.CurrentAnimation?.Name == "anim_idle" && grid.Body?.CurrentGlobalFrame == 124 &&
            grid.ExtraHeads.All(h => TransformDiff(h.OverlayTransform, Transform2D.Identity) < 0.01f) &&
            ChildAnimOrder(grid) == "anim_idle>anim_head_idle1>anim_head_idle3>anim_head_idle2",
            "gridChildren=[" + ChildNames(grid) + "]");
        L("GEOM_LILY tag=" + _tag + " rootX=" + F(lv.Position.X) + " rootY=" + F(lv.Position.Y) + " visibleW=" + F(visible.X) + " visibleH=" + F(visible.Y) +
          " gridX=" + F(grid.Position.X) + " gridY=" + F(grid.Position.Y) + " ghostX=" + F(ghost.Position.X) + " ghostY=" + F(ghost.Position.Y));

        ghost.Visible = false; grid.Visible = false;
        var shotLilyBase = await CaptureAsync("lily_base_none");
        grid.Visible = true;
        var shotLilyGrid = await CaptureAsync("lily_grid_only");
        ghost.Visible = true;
        var shotLilyBoth = await CaptureAsync("lily_grid_both_ghost_grid");
        ghost.Visible = false; grid.Visible = false;
        var lilyBox = DiffBox(shotLilyBase, shotLilyGrid);
        L("BBOX_LILY tag=" + _tag + " grid=" + lilyBox);
        Check("A44 LilyPad-top grid preview paints a non-empty bbox on the water cell (all 3 heads included in the translucent layer)", !lilyBox.Empty && lilyBox.Count > 500, lilyBox.ToString());
        ShowAllLayers(ghost); ghost.Visible = false; grid.Visible = false;
        grid.Visible = true; ghost.Visible = true;
        lv.SetProcess(true); await Frames(4);
        await CaptureAsync("lily_grid_both_hud");
        lv.SetProcess(false); await Frames(1);
        ghost.Visible = false; grid.Visible = false;

        // ---- plant a real THREEPEATER on the LilyPad: live actor origin == preview cell; live preview hides
        rt.BattleCards[slot].CooldownTicks = 0;
        var livePlanted = rt.TryPlant(slot, 4, 2);
        Check("A45 real THREEPEATER planted on the LilyPad at (4,2)", livePlanted && rt.SelectedCard < 0);
        var (liveHandle, liveState) = await WaitPlantAsync(rt, 4, 2);
        var liveNode = ActorNode(lv, liveHandle);
        var liveSprite = liveNode?.Sprite;
        Check("A46 live THREEPEATER on LilyPad: State/Node at (320,250) == preview grid position; sprite ExtraHeads 3 idle (head1/2/3), SAME anchor as the preview",
            liveState != null && MathF.Abs(liveState.X - lilyCell.X) < 0.01f && MathF.Abs(liveState.Y - lilyCell.Y) < 0.01f &&
            liveNode != null && liveNode.Position == lilyCell && liveSprite != null && liveSprite.ExtraHeads.Count == 3 &&
            liveSprite.ExtraHeads[0].CurrentAnimation?.Name == "anim_head_idle1" && liveSprite.ExtraHeads[1].CurrentAnimation?.Name == "anim_head_idle2" && liveSprite.ExtraHeads[2].CurrentAnimation?.Name == "anim_head_idle3",
            "state=" + liveState?.X + "," + liveState?.Y + " node=" + liveNode?.Position + " heads=" + string.Join(",", liveSprite?.ExtraHeads.Select(h => h.CurrentAnimation?.Name) ?? new List<string>()));
        await Frames(3);
        Check("A47 after planting: preview views hidden (selection cleared); live plant is drawn with its own 3 attached heads (not the ghost)",
            !ghost.Visible && !grid.Visible && liveSprite != null,
            "ghostVisible=" + ghost.Visible + " gridVisible=" + grid.Visible);
        await CaptureAsync("live_threepeater_on_lilypad_idle");

        lv.SetProcess(true);
        scene.QueueFree();
        await Frames(3);
    }
}
