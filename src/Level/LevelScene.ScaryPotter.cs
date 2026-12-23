using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r141 4-5 Scary Potter view: per-row pot grid items (GridItem::DrawScaryPot 315-401),
/// COIN_USABLE_SEED_PACKET cards (Coin::Draw 977-997), the one-shot Hammer reanim
/// (Challenge::ScaryPotterMalletPot 3803-3814, 1.0.0.1051 layer anim_open_pot), and the
/// runtime-owned VASE_SHATTER particle layer. All state comes from LevelRuntime.ScaryPotter.
/// </summary>
public sealed partial class LevelScene
{
    private LevelDrawLayer[] _scaryPotLayers = Array.Empty<LevelDrawLayer>();
    private LevelDrawLayer? _usableSeedLayer;
    private Node2D? _scaryPotterMalletLayer;
    private ReanimPlayer? _scaryPotterMalletPlayer;
    private ParticleStateLayer? _scaryPotterShatterLayer;
    private bool _scaryPotterMalletWasVisible;
    private string _scaryPotterMalletAnimation = string.Empty;
    private int _scaryPotterRakeChargesApplied;
    private int _scaryPotterHoveredPotId = -1;
    private LevelDrawLayer[] _scaryPotterHighlightLayers = Array.Empty<LevelDrawLayer>();

    private void EnsureScaryPotterLayers()
    {
        if (_plan.ScaryPotter is null) return;
        _scaryPotLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        for (var row = 0; row < _scaryPotLayers.Length; row++)
        {
            var rowCopy = row;
            // Same z as GraveLayer (row*10-1) but added later, so a pot draws over a grave and
            // below the row's plants (row*10), matching MakeRenderOrder(RENDER_LAYER_PLANT,row,0).
            var layer = new LevelDrawLayer
            {
                Name = $"ScaryPotLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                ZIndex = row * 10 - 1,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawScaryPotRow(canvas, rowCopy),
            };
            _entityLayer.AddChild(layer);
            _scaryPotLayers[row] = layer;
        }
        _scaryPotterHighlightLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        for (var row = 0; row < _scaryPotterHighlightLayers.Length; row++)
        {
            var rowCopy = row;
            // r141 GridItem::DrawScaryPot 388-398: highlighted draws the same row1 cel a second
            // time with DRAWMODE_ADDITIVE + Color(255,255,255,196).
            var highlight = new LevelDrawLayer
            {
                Name = $"ScaryPotHighlightLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                ZIndex = row * 10 - 1,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                DrawAction = canvas => DrawScaryPotHighlightRow(canvas, rowCopy),
            };
            _entityLayer.AddChild(highlight);
            _scaryPotterHighlightLayers[row] = highlight;
        }
        _scaryPotterMalletLayer = new Node2D { Name = "ScaryPotterMalletLayer", ZIndex = 55 };
        _entityLayer.AddChild(_scaryPotterMalletLayer);
        var plan = _plan.ScaryPotter!;
        var definition = _assets.Reanim(plan.HammerReanim);
        if (definition?.FindAnimation(plan.HammerAnimation) is { } animation)
        {
            _scaryPotterMalletAnimation = plan.HammerAnimation;
            _scaryPotterMalletPlayer = new ReanimPlayer
            {
                Name = "ScaryPotterMallet",
                AutoAdvance = false,
                Visible = false,
                Position = Vector2.Zero,
            };
            _scaryPotterMalletLayer.AddChild(_scaryPotterMalletPlayer);
            _scaryPotterMalletPlayer.Configure(definition, plan.HammerAnimation, loop: false,
                speed: plan.HammerAnimRate / Math.Max(1f, definition.Fps));
            _scaryPotterMalletPlayer.AutoAdvance = false;
            GD.Print($"LEVEL scary potter mallet view reanim={plan.HammerReanim}/{plan.HammerAnimation} " +
                     $"frames={animation.FrameCount} fps={definition.Fps} rate={plan.HammerAnimRate}");
        }
        else
        {
            GD.PushWarning($"LEVEL scary potter mallet reanim '{plan.HammerReanim}/{plan.HammerAnimation}' missing");
        }

        // COIN_USABLE_SEED_PACKET renders at RENDER_LAYER_FOG (above cursor preview, below HUD).
        _usableSeedLayer = new LevelDrawLayer
        {
            Name = "UsableSeedPacketLayer",
            MouseFilter = MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = LevelLayerZ.Fog,
            DrawAction = DrawUsableSeedPackets,
        };
        AddChild(_usableSeedLayer);

        // PARTICLE_VASE_SHATTER is added at RENDER_LAYER_GROUND (below actors; above the stage).
        _scaryPotterShatterLayer = new ParticleStateLayer
        {
            Name = "VaseShatterParticles",
            ZIndex = -5,
            TextureResolver = _assets.Texture,
            Source = () => _runtime.ScaryPotterShatterParticles,
        };
        _entityLayer.AddChild(_scaryPotterShatterLayer);
    }

    private void SyncScaryPotterViews()
    {
        if (_runtime is null || !_runtime.ScaryPotterActive) return;
        UpdateScaryPotterHover();
        foreach (var layer in _scaryPotLayers) layer.QueueRedraw();
        foreach (var layer in _scaryPotterHighlightLayers) layer.QueueRedraw();
        PersistScaryPotterRakeSpends();
        if (_usableSeedLayer != null)
        {
            // The usable packet lives at RENDER_LAYER_FOG screen space relative to the board:
            // reuse the cursor-preview layer's camera/board-shift position.
            _usableSeedLayer.Position = _plantPreviewLayer.Position;
            _usableSeedLayer.QueueRedraw();
        }
        if (_scaryPotterMalletPlayer != null)
        {
            var active = _runtime.ScaryPotterMalletActive;
            _scaryPotterMalletPlayer.Visible = active;
            if (active)
            {
                if (!_scaryPotterMalletWasVisible)
                {
                    _scaryPotterMalletPlayer.Play(_scaryPotterMalletAnimation, loop: false,
                        speed: _plan.ScaryPotter!.HammerAnimRate /
                               Math.Max(1f, _assets.Reanim(_plan.ScaryPotter!.HammerReanim)?.Fps ?? 12f));
                }
                _scaryPotterMalletPlayer.Position = new Vector2(
                    BoardGeometry.GridToPixelX(_runtime.ScaryPotterMalletGridX),
                    BoardGeometry.GridToPixelY(_runtime.ScaryPotterMalletGridX, _runtime.ScaryPotterMalletGridY, _plan.Terrain));
                var frames = _scaryPotterMalletPlayer.CurrentAnimation?.FrameCount ?? 8;
                var cursor = _runtime.ScaryPotterMalletAge * (_plan.ScaryPotter!.HammerAnimRate / 100f);
                _scaryPotterMalletPlayer.SeekFramePosition(Math.Min(cursor, Math.Max(0f, frames - 0.001f)));
            }
            _scaryPotterMalletWasVisible = active;
        }
    }

    /// <summary>Board::UpdateMousePosition sets GridItem.mHighlighted when the ScaryPot hit
    /// test succeeds (Board.cpp 3144-3160). Only the normal cursor can hit a pot (4254-4267).</summary>
    private void UpdateScaryPotterHover()
    {
        if (_runtime is null || _runtime.Phase != LevelPhase.Battle || _paused || _treePaused ||
            _runtime.HouseEntryActive || _runtime.ScaryPotterDaveTalking || _runtime.ScaryPotterMalletActive ||
            _runtime.SelectedCard >= 0 || _runtime.ShovelSelected || _runtime.UsableSeedInHand)
        {
            _scaryPotterHoveredPotId = -1;
            return;
        }
        var mouse = GetLocalMousePosition();
        _scaryPotterHoveredPotId = _runtime.UpdateScaryPotterHover(mouse);
    }

    private void DrawScaryPotHighlightRow(CanvasItem canvas, int row)
    {
        if (_runtime is null || !_runtime.ScaryPotterActive || _scaryPotterHoveredPotId < 0) return;
        var potTexture = _assets.Texture("Scary_Pot.png");
        if (potTexture == null) return;
        foreach (var pot in _runtime.ScaryPots)
        {
            if (!pot.IsAlive || pot.Row != row || pot.Id != _scaryPotterHoveredPotId) continue;
            var x = BoardGeometry.GridToPixelX(pot.Column) - 5f;
            var y = BoardGeometry.GridToPixelY(pot.Column, pot.Row, _plan.Terrain) - 15f;
            var column = Math.Clamp((int)pot.State, 0, 2);
            canvas.DrawTextureRectRegion(potTexture, new Rect2(x, y, 80f, 101f),
                new Rect2(column * 80f, 101f, 80f, 101f), new Color(1f, 1f, 1f, 196f / 255f));
        }
    }

    /// <summary>r141 Board::PlaceRake decrements mPlayerInfo->mPurchases[STORE_ITEM_RAKE]. The
    /// port persists that delta into UserProfile.StorePurchases["RAKE"] once per consumed charge.
    /// Replay re-runs the same spend; TryRestorePendingResume baselines _scaryPotterRakeChargesApplied.</summary>
    private void PersistScaryPotterRakeSpends()
    {
        if (_runtime is null || _runtime.IsReplayingResume || _selfTest) return;
        var used = _runtime.ScaryPotterRakeChargesUsed;
        if (used <= _scaryPotterRakeChargesApplied) return;
        var delta = used - _scaryPotterRakeChargesApplied;
        _scaryPotterRakeChargesApplied = used;
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            profile.StorePurchases.TryGetValue("RAKE", out var owned);
            profile.StorePurchases["RAKE"] = Math.Max(0, owned - delta);
            UserProfileStore.Save(profile);
            GD.Print($"LEVEL scary potter rake charge persisted delta={delta} remaining={Math.Max(0, owned - delta)}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL scary potter rake charge persist failed: {exception.Message}");
        }
    }

    /// <summary>GridItem::DrawScaryPot: shadow at (aXPos-5, aYPos+72) centre-scaled 1.3 (86x36),
    /// then cel column state-QUESTION at row 1 of Scary_Pot.png (80x101 cels), at
    /// GridToPixelX-5, GridToPixelY-15. mTransparentCounter is always 0 in 4-5 (no Plantern).</summary>
    private void DrawScaryPotRow(CanvasItem canvas, int row)
    {
        if (_runtime is null || !_runtime.ScaryPotterActive) return;
        var potTexture = _assets.Texture("Scary_Pot.png");
        var shadow = _assets.Texture("plantshadow2.png");
        foreach (var pot in _runtime.ScaryPots)
        {
            if (!pot.IsAlive || pot.Row != row) continue;
            var x = BoardGeometry.GridToPixelX(pot.Column) - 5f;
            var y = BoardGeometry.GridToPixelY(pot.Column, pot.Row, _plan.Terrain) - 15f;
            if (shadow != null)
            {
                const float sw = 86f * 1.3f;
                const float sh = 36f * 1.3f;
                canvas.DrawTextureRect(shadow,
                    new Rect2(x - 5f - sw * 0.5f, y + 72f - sh * 0.5f, sw, sh), false);
            }
            if (potTexture == null) continue;
            var column = Math.Clamp((int)pot.State, 0, 2);
            canvas.DrawTextureRectRegion(potTexture,
                new Rect2(x, y, 80f, 101f),
                new Rect2(column * 80f, 101f, 80f, 101f), Colors.White);
        }
    }

    /// <summary>Coin::Draw 977-997. Grayness: collected=128; near expiry alternating 192;
    /// else 255. DrawSeedPacket(..., aCost=false) == SeedPacketStyle(0, grayness, drawCost:false).</summary>
    private void DrawUsableSeedPackets(CanvasItem canvas)
    {
        if (_runtime is null || !_runtime.ScaryPotterActive) return;
        foreach (var packet in _runtime.UsableSeedPackets)
        {
            if (!packet.IsAlive) continue;
            var grayness = 255;
            if (packet.Collected)
            {
                grayness = 128;
            }
            else
            {
                var disappearTime = VasebreakerRules.UsableSeedDisappearTicks;
                if (packet.DisappearCounter > disappearTime - 300 && packet.DisappearCounter % 60 < 30)
                    grayness = 192;
            }
            var alpha = packet.FadeTicks > 0
                ? Mathf.Clamp(packet.FadeTicks / (float)VasebreakerRules.UsableSeedFadeTicks, 0f, 1f)
                : 1f;
            if (alpha <= 0.001f) continue;
            var style = new SeedPacketStyle(0f, grayness, false);
            _packetRenderer.Draw(canvas, packet.SeedId, new Vector2(packet.X, packet.Y),
                packet.Scale, style, _fontPrice, null, alpha);
        }
    }
}
