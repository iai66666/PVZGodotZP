using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace PVZGodotZP.Level;

// v1.0.12 cursor regression probe: real-window TOW TREE_FOOD cursor must use the same
// CursorObject widget origin as Zen (Update: mouse + (-25,-35); Draw: IMAGE_TREEFOOD -15,0).
// Launch TreeOfWisdomScene directly with:
//   --tow-cursor-probe=<absolute directory> --window-size=800x600
// The probe freezes simulation, takes a no-cursor reference frame, enters TREE_FOOD cursor
// state, then checks the changed-pixel bbox against the original RGBA alpha bbox and offsets.
public partial class TreeOfWisdomScene
{
    private bool _towCursorProbeStarted;

    private void MaybeStartTowCursorProbe()
    {
        if (_towCursorProbeStarted) return;
        string? outDir = null;
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--tow-cursor-probe=", StringComparison.Ordinal))
                outDir = arg.Substring("--tow-cursor-probe=".Length);
        if (string.IsNullOrWhiteSpace(outDir)) return;
        _towCursorProbeStarted = true;
        _ = RunTowCursorProbeAsync(outDir);
    }

    private static async Task TowProbePostDraw(Node node)
    {
        await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
        await node.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }

    private async Task RunTowCursorProbeAsync(string outDir)
    {
        try
        {
            PauseSimulation = true;
            ManualClock = true;
            if (!Path.IsPathRooted(outDir)) outDir = ProjectSettings.GlobalizePath(outDir);
            Directory.CreateDirectory(outDir);
            await TowProbePostDraw(this);
            await TowProbePostDraw(this);
            if (_assetProblem.Length > 0 || _runtime == null || _hud == null)
            {
                GD.PrintErr($"TOW CURSOR RESULT checks=1 failures=1 problem=[{_assetProblem}]");
                GetTree().Quit(2);
                return;
            }

            // Pick a point on open background outside the tree hover rect and below the tool
            // bar, so the only changed pixels below y=100 are the cursor image.
            var pointer = new Vector2(80f, 350f);
            ProbeMouseOverride = pointer;
            ProbeRefreshHud();
            await TowProbePostDraw(this);
            var baseImage = GetViewport().GetTexture().GetImage();
            var basePath = Path.Combine(outDir, "tow_cursor_before_no_cursor.png");
            baseImage.SavePng(basePath);

            ProbePickUpTreeFood();
            ProbeRefreshHud();
            await TowProbePostDraw(this);
            var withCursor = GetViewport().GetTexture().GetImage();
            var afterPath = Path.Combine(outDir, "tow_cursor_treefood.png");
            withCursor.SavePng(afterPath);

            var tex = _texTreeFoodCursor;
            var texImage = tex?.GetImage();
            var w = texImage?.GetWidth() ?? 0;
            var h = texImage?.GetHeight() ?? 0;
            int ax0 = int.MaxValue, ay0 = int.MaxValue, ax1 = -1, ay1 = -1;
            if (texImage != null)
            {
                for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                        if (texImage.GetPixel(x, y).A > 0.02f)
                        {
                            if (x < ax0) ax0 = x; if (y < ay0) ay0 = y;
                            if (x > ax1) ax1 = x; if (y > ay1) ay1 = y;
                        }
            }
            int dx0 = int.MaxValue, dy0 = int.MaxValue, dx1 = -1, dy1 = -1, changed = 0;
            for (var y = 100; y < Math.Min(600, Math.Min(baseImage.GetHeight(), withCursor.GetHeight())); y++)
                for (var x = 0; x < Math.Min(800, Math.Min(baseImage.GetWidth(), withCursor.GetWidth())); x++)
                {
                    var a = baseImage.GetPixel(x, y); var b = withCursor.GetPixel(x, y);
                    if (MathF.Abs(a.R - b.R) <= 0.002f && MathF.Abs(a.G - b.G) <= 0.002f && MathF.Abs(a.B - b.B) <= 0.002f) continue;
                    changed++;
                    if (x < dx0) dx0 = x; if (y < dy0) dy0 = y;
                    if (x > dx1) dx1 = x; if (y > dy1) dy1 = y;
                }

            var origin = ZenGardenScene.CursorWidgetOrigin;
            var localX = -15f; var localY = 0f;
            var tx = (int)MathF.Round(pointer.X + origin.X + localX);
            var ty = (int)MathF.Round(pointer.Y + origin.Y + localY);
            var ex0 = tx + ax0; var ey0 = ty + ay0; var ex1 = tx + ax1; var ey1 = ty + ay1;
            var active = _cursorFood && _mouse == pointer;
            var alphaOk = texImage != null && texImage.GetPixel(0, 0).A < 0.01f && texImage.GetPixel(w / 2, h / 2).A > 0.9f;
            var bboxOk = changed > 0 && Math.Abs(dx0 - ex0) <= 1 && Math.Abs(dy0 - ey0) <= 1 &&
                         Math.Abs(dx1 - ex1) <= 1 && Math.Abs(dy1 - ey1) <= 1;
            var ok = active && alphaOk && bboxOk;
            GD.Print($"TOWPROBE CURSOR pointer=({pointer.X},{pointer.Y}) local=({localX},{localY}) origin=({origin.X},{origin.Y}) imageTopLeft=({tx},{ty}) offset=({tx - (int)pointer.X},{ty - (int)pointer.Y}) tex={w}x{h} alphaBBox=({ax0},{ay0})-({ax1},{ay1}) diff=({dx0},{dy0})-({dx1},{dy1}) changed={changed} expected=({ex0},{ey0})-({ex1},{ey1}) active={active} alphaOk={alphaOk} bboxOk={bboxOk}");
            GD.Print($"TOWPROBE SHOT before={basePath} after={afterPath}");
            GD.Print($"TOW CURSOR RESULT checks=3 failures={(ok ? 0 : 1)}");
            GetTree().Quit(ok ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr("TOW cursor probe exception: " + exception);
            GetTree().Quit(3);
        }
    }
}
