using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>r116 3-6: one live DoFwoosh flame node (Board::DoFwoosh REANIM_JALAPENO_FIRE).</summary>
public sealed class FwooshFlameNode
{
    public ReanimPlayer Player = null!;
    public int LastDoneTick = -1;
    public bool Done;
}

public partial class LevelScene
{
    private readonly List<LevelDrawLayer> _iceLayers = new();
    private readonly Dictionary<long, FwooshFlameNode> _fwooshFlameNodes = new();
    private readonly List<long> _fwooshDeadKeys = new();

    /// <summary>r116 3-6: ground ice layers, z row*10-3 (Board::GetIceZPos: RENDER_LAYER_GROUND
    /// row offset 2 -> under craters/plants/zombies of the same row, above the stage art).</summary>
    private void BuildIceLayers()
    {
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var iceRow = row;
            var iceLayer = new LevelDrawLayer
            {
                Name = $"IceLayer_{iceRow}",
                MouseFilter = MouseFilterEnum.Ignore,
                ZIndex = RowBandZ.Ice(iceRow),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawIceTrail(canvas, iceRow),
            };
            _entityLayer.AddChild(iceLayer);
            _iceLayers.Add(iceLayer);
        }
    }

    /// <summary>Board::DrawIce (Board.cpp 5849-5876): image ice.png tiled from mIceMinX[row]+13
    /// to 800 at y=GridToPixelY(8,row)+20, ice_cap.png at mIceMinX[row]; alpha = clamp(255*
    /// mIceTimer[row]/10,0,255) while the timer is below 10 (the melt fade).</summary>
    private void DrawIceTrail(CanvasItem canvas, int row)
    {
        if (_runtime is null) return;
        var timer = _runtime.IceTimer(row);
        if (timer == 0) return;
        var ice = _assets.Texture("ice.png");
        var cap = _assets.Texture("ice_cap.png");
        if (ice is null) return;
        var posY = BoardGeometry.GridToPixelY(8, row, _plan.Terrain) + 20;
        var color = new Color(1f, 1f, 1f, Mathf.Clamp(timer / 10f, 0f, 1f));
        var width = ice.GetWidth();
        var height = ice.GetHeight();
        var minX = (int)_runtime.IceMinX(row);
        var beginningX = minX + 13;
        var deltaX = 0;
        for (var posX = beginningX; posX < 800; posX += deltaX)
        {
            if (posX == beginningX)
            {
                deltaX = (800 - beginningX) % width;
                if (deltaX == 0) deltaX = width;
            }
            else deltaX = width;
            var src = new Rect2(width - deltaX, 0, deltaX, height);
            var dst = new Rect2(posX, posY, deltaX, height);
            canvas.DrawTextureRectRegion(ice, dst, src, color);
        }
        // v1.0.28 S09: the source draws ICE_CAP at mIceMinX on an 800px-wide screen, so any
        // part at x >= 800 is off-screen (e.g. the survival stage-clear 500-tick timer sets
        // every row to 500 with mIceMinX unchanged at 800). This port's 16:9 side band exposes
        // that off-board area; clip the cap to the 800px board so 1280x720 shows exactly the
        // visible portion the original 800x600 frame shows.
        if (cap is not null && minX < 800)
        {
            var capWidth = Math.Min(cap.GetWidth(), 800 - minX);
            if (capWidth > 0)
                canvas.DrawTextureRectRegion(cap, new Rect2(minX, posY, capWidth, cap.GetHeight()),
                    new Rect2(0, 0, capWidth, cap.GetHeight()), color);
        }
    }

    /// <summary>r116 3-6 Board::DoFwoosh/UpdateFwoosh presentation: the runtime owns the 100 Hz
    /// countdown and done flags; this only creates/frees the 12 ReanimPlayer nodes and seeks
    /// anim_flame (rate 12*RandRangeFloat(.7,1.3), loop) or anim_done (15 fps once-hold).</summary>
    private void SyncFwooshNodes()
    {
        if (_runtime is null) return;
        var states = _runtime.FwooshStates;
        if (states.Count == 0 && _fwooshFlameNodes.Count == 0) return;
        var live = new HashSet<long>();
        foreach (var state in states)
        {
            for (var i = 0; i < state.Flames.Length; i++)
            {
                // v1.0.15: a newer DoFwoosh on the same row ReanimationDie'd this live slot
                // (Board.cpp 9622-9630). anim_done slots are left alone (9661).
                var doneTick = state.DoneAtTick[i];
                if (doneTick == FwooshRuntime.Killed) continue;
                var key = ((long)state.Serial << 8) | (uint)i;
                live.Add(key);
                if (!_fwooshFlameNodes.TryGetValue(key, out var node))
                {
                    var definition = _assets.Reanim(state.Reanim);
                    if (definition is null) continue;
                    var player = new ReanimPlayer
                    {
                        Name = $"FwooshFlame_{state.Serial}_{i}",
                        AutoAdvance = false,
                        ZIndex = state.ZIndex,
                    };
                    try { player.Configure(definition, state.Animation, loop: true, speed: 1f); }
                    catch (Exception) { player.QueueFree(); continue; }
                    player.AutoAdvance = false;
                    // Board.cpp 9636: mLoopType = REANIM_LOOP_FULL_LAST_FRAME (last cel is a
                    // real displayed frame for one full interval, GetFrameTime aFrameCount=3).
                    player.FullLastFrameLoop = true;
                    node = new FwooshFlameNode { Player = player };
                    _entityRoot.AddChild(player);
                    _fwooshFlameNodes[key] = node;
                }
                var flame = state.Flames[i];
                var done = doneTick >= 0;
                var body = node.Player;
                body.Position = new Vector2(flame.X, flame.Y);
                body.Scale = new Vector2(flame.ScaleX, flame.ScaleY);
                if (!done)
                {
                    if (node.Done)
                    {
                        node.Done = false;
                        node.Player.Play(state.Animation, true, 1f);
                        node.Player.AutoAdvance = false;
                        node.Player.FullLastFrameLoop = true;
                    }
                    var frames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
                    var fps = (body.Definition?.Fps ?? state.BaseRateFps) * flame.RateMultiplier;
                    var frame = state.ElapsedTicks * fps / 100f;
                    var wrapped = ((frame % frames) + frames) % frames;
                    body.SeekFramePosition(wrapped);
                }
                else
                {
                    if (!node.Done)
                    {
                        node.Done = true;
                        node.LastDoneTick = doneTick;
                        node.Player.Play(state.DoneAnimation, false, 1f);
                        node.Player.AutoAdvance = false;
                    }
                    var frames = Math.Max(1, body.CurrentAnimation?.FrameCount ?? 1);
                    var frame = (state.ElapsedTicks - doneTick) * state.DoneRateFps / 100f;
                    body.SeekFramePosition(Math.Min(frames - 1, Math.Max(0f, frame)));
                }
            }
        }
        if (_fwooshFlameNodes.Count != live.Count)
        {
            _fwooshDeadKeys.Clear();
            foreach (var key in _fwooshFlameNodes.Keys)
                if (!live.Contains(key)) _fwooshDeadKeys.Add(key);
            foreach (var key in _fwooshDeadKeys)
            {
                if (_fwooshFlameNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
            }
        }
    }
}
