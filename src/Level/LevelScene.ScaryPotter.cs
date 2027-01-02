using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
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
    private ParticleStateLayer? _puzzleScreenFlashLayer;
    private bool _scaryPotterMalletWasVisible;
    private string _scaryPotterMalletAnimation = string.Empty;
    private int _scaryPotterRakeChargesApplied;
    private int _scaryPotterHoveredPotId = -1;
    private LevelDrawLayer[] _scaryPotterHighlightLayers = Array.Empty<LevelDrawLayer>();
    private readonly List<ReanimPlayer> _scaryPotterRakePlayers = new();
    private string _scaryPotterRakeAnimation = string.Empty;
    private int _scaryPotterRakeFrameCount;
    private bool _scaryPotterRakeViewMissingLogged;
    // R165: one offscreen tight ReanimPlayer per revealed zombie pot content. Replaces the
    // earlier simplified head icon with the actual original cached zombie pose.
    private readonly Dictionary<string, SubViewport?> _scaryPotZombieViewports = new();

    private void EnsureRakeLayers()
    {
        // Round8: RAKE is a generic GridItem on every level (profile STORE_ITEM_RAKE). The
        // player node is created lazily in SyncScaryPotterRakeViews; only the shared definition
        // is loaded here, before EnsureScaryPotterLayers returns for non-ScaryPotter plans.
        // r141 round6 GridItem::DrawGridItem 116-120 draws the attached reanimation after the
        // type-specific draw (RAKE's own case draws nothing). Board::CreateRakeReanim 1555-1562
        // adds REANIM_RAKE at (mPosX+20,mPosY), rate0, PLAY_ONCE_AND_HOLD; EN asset 8 frames fps20,
        // anim_all because the JSON has no anim_* track.
        // after its type-specific draw (the RAKE case itself draws nothing). Board::CreateRakeReanim
        // 1555-1562 adds REANIM_RAKE=reanim/Rake.reanim at (mPosX+20,mPosY), rate 0,
        // PLAY_ONCE_AND_HOLD. EN 1.0.0.1051 asset: 8 frames, fps20, tracks Layer1/Layer2; the
        // asset-pipeline JSON has no anim_* track so the loader's anim_all covers frame0..7.
        var rakeDefinition = _assets.Reanim("Rake");
        var rakeAnimation = rakeDefinition?.FindAnimation("anim_all");
        if (rakeDefinition != null && rakeAnimation != null)
        {
            _scaryPotterRakeAnimation = rakeAnimation.Name;
            _scaryPotterRakeFrameCount = rakeAnimation.FrameCount;
            GD.Print($"LEVEL rake view reanim=Rake/{_scaryPotterRakeAnimation} frames={_scaryPotterRakeFrameCount} fps={rakeDefinition.Fps}");
        }
        else
        {
            GD.PushWarning("LEVEL scary potter rake reanim 'Rake/anim_all' missing");
        }


    }


    /// <summary>R165 original ReanimatorCache::DrawCachedZombie equivalent for Plantern pot reveal:
    /// lazily builds a transparent SubViewport cropped to the actual zombie reanim's idle
    /// pose and returns its texture. Only visual reveal uses it; spawned zombies/collision are unchanged.</summary>
    private SubViewport? GetScaryPotterZombieViewport(string zombieId)
    {
        if (_scaryPotZombieViewports.TryGetValue(zombieId, out var cached)) return cached;
        SubViewport? viewport = null;
        try
        {
            _actorCatalog ??= ActorCatalog.LoadEmbedded();
            if (_actorCatalog.TryGetByLegacyId(zombieId, out var actorDef) && actorDef.Reanim is { } visual && !string.IsNullOrWhiteSpace(visual.Body))
            {
                var definition = _assets.Reanim(visual.Body);
                if (definition != null)
                {
                    var animName = visual.BodyIdle;
                    if (definition.FindAnimation(animName) == null)
                        animName = definition.FindAnimation("anim_idle") != null ? "anim_idle" : definition.FirstAnimation?.Name ?? string.Empty;
                    if (animName.Length > 0)
                    {
                        viewport = new SubViewport
                        {
                            Name = "PotReveal_" + zombieId,
                            Size = new Vector2I(300, 300),
                            TransparentBg = true,
                            Disable3D = true,
                            GuiDisableInput = true,
                            RenderTargetClearMode = SubViewport.ClearMode.Always,
                            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                        };
                        AddChild(viewport);
                        var player = new ReanimPlayer { Name = "RevealZombie", AutoAdvance = false, Position = Vector2.Zero };
                        viewport.AddChild(player);
                        player.Configure(definition, animName, loop: true, speed: 0f);
                        player.SeekNormalized(0f);
                        if (player.TryGetCurrentInkBoundsLocal(out var bounds) && bounds.Size.X > 1f && bounds.Size.Y > 1f)
                        {
                            const float revealPad = 4f;
                            var w = Mathf.Min(300, Mathf.CeilToInt(bounds.Size.X + revealPad * 2f));
                            var h = Mathf.Min(300, Mathf.CeilToInt(bounds.Size.Y + revealPad * 2f));
                            viewport.Size = new Vector2I(Math.Max(1, w), Math.Max(1, h));
                            player.Position = new Vector2(revealPad - bounds.Position.X, revealPad - bounds.Position.Y);
                        }
                        player.QueueRedraw();
                    }
                }
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL scary potter zombie reveal viewport failed id={zombieId}: {exception.Message}");
            viewport = null;
        }
        _scaryPotZombieViewports[zombieId] = viewport;
        return viewport;
    }
    /// <summary>v1.2.6 v1126-puzzle-transitions: PARTICLE_SCREEN_FLASH at RENDER_LAYER_TOP
    /// (1051 PuzzleNextStageClear / SpawnLevelAward AddTodParticle(400,300,RENDER_LAYER_TOP,
    /// PARTICLE_SCREEN_FLASH)). Kept as a dedicated top-level ParticleStateLayer above every
    /// actor and below the HUD (same slot as the Beghouled screen flash) with
    /// IncludeFullscreenParticles=true because screen_flash has particleFlags 512
    /// (PARTICLE_FULLSCREEN). Source list: LevelRuntime.PuzzleScreenFlashes.
    private void EnsurePuzzleScreenFlashLayer()
    {
        if (_puzzleScreenFlashLayer is not null && GodotObject.IsInstanceValid(_puzzleScreenFlashLayer)) return;
        _puzzleScreenFlashLayer = new ParticleStateLayer
        {
            Name = "PuzzleScreenFlashParticles",
            ZIndex = LevelLayerZ.TopParticle,
            IncludeFullscreenParticles = true,
            TextureResolver = _assets.Texture,
            Source = () => _runtime != null ? _runtime.PuzzleScreenFlashes : Array.Empty<ParticleEffectState>(),
        };
        AddChild(_puzzleScreenFlashLayer);
    }

    private void EnsureScaryPotterLayers()
    {
        EnsurePuzzleScreenFlashLayer();
        EnsureRakeLayers();
        if (_plan.ScaryPotter is null)
        {
            // v1.0.21 Raining Seeds spells + Seeing Stars ghost outline layer.
            EnsureRainsStarsLayers();
            return;
        }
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
                ZIndex = RowBandZ.Grave(row),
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
                ZIndex = RowBandZ.Grave(row),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                DrawAction = canvas => DrawScaryPotHighlightRow(canvas, rowCopy),
            };
            _entityLayer.AddChild(highlight);
            _scaryPotterHighlightLayers[row] = highlight;
        }
        _scaryPotterMalletLayer = new Node2D { Name = "ScaryPotterMalletLayer", ZIndex = LevelLayerZ.TopParticleLocal };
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
        if (_runtime is null) return;
        // Round8: RAKE is generic to every level. Its charge persistence and visible
        // REANIM_RAKE run before the ScaryPotter-only guard; all pot/hammer/usable layers are
        // still ScaryPotterActive-only.
        PersistScaryPotterRakeSpends();
        SyncScaryPotterRakeViews();
        // v1.0.21 Raining Seeds usable packets and Seeing Stars ghost outlines (no-op otherwise).
        SyncRainsStarsViews();
        if (!_runtime.ScaryPotterActive) return;
        UpdateScaryPotterHover();
        foreach (var layer in _scaryPotLayers) layer.QueueRedraw();
        foreach (var layer in _scaryPotterHighlightLayers) layer.QueueRedraw();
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

    /// <summary>Draws the attached REANIM_RAKE for every live rake. mAnimTime is runtime state
    /// updated by ScaryPotterRakeRules (Reanimation::Update semantics); the player is a manual
    /// cursor, frame position = mAnimTime * (FrameCount - 1) because GetFrameTime uses
    /// mFrameCount-1 for PLAY_ONCE_AND_HOLD (Reanimator.cpp 912-917).</summary>
    private void SyncScaryPotterRakeViews()
    {
        if (_runtime is null) return;
        var rakes = _runtime.ScaryPotterRakes;
        if (string.IsNullOrEmpty(_scaryPotterRakeAnimation))
        {
            foreach (var hidden in _scaryPotterRakePlayers) hidden.Visible = false;
            if (!_scaryPotterRakeViewMissingLogged && rakes.Count > 0)
            {
                _scaryPotterRakeViewMissingLogged = true;
                GD.PushWarning("LEVEL scary potter rake is alive but Rake reanim/anim_all is unavailable");
            }
            return;
        }
        while (_scaryPotterRakePlayers.Count < rakes.Count)
        {
            var index = _scaryPotterRakePlayers.Count;
            var definition = _assets.Reanim("Rake");
            var player = new ReanimPlayer
            {
                Name = $"ScaryPotterRake_{index}",
                AutoAdvance = false,
                Visible = false,
            };
            _entityLayer.AddChild(player);
            player.Configure(definition!, _scaryPotterRakeAnimation, loop: false, speed: 1f);
            player.AutoAdvance = false;
            _scaryPotterRakePlayers.Add(player);
        }
        for (var i = 0; i < _scaryPotterRakePlayers.Count; i++)
        {
            var player = _scaryPotterRakePlayers[i];
            if (i >= rakes.Count || !rakes[i].IsAlive)
            {
                player.Visible = false;
                continue;
            }
            var rake = rakes[i];
            player.Visible = true;
            // GridItem mRenderOrder = MakeRenderOrder(GRAVE_STONE,row,9): same band as the pot
            // draw layers (row*10-1) while this layer is a later sibling, drawn after them.
            player.ZIndex = RowBandZ.Grave(rake.Row);
            player.Position = new Vector2(
                BoardGeometry.GridToPixelX(rake.Column) + ScaryPotterRakeRules.RakeReanimXOffset,
                BoardGeometry.GridToPixelY(rake.Column, rake.Row, _plan.Terrain));
            var framePosition = Mathf.Clamp(rake.AnimTime, 0f, 1f) * Math.Max(0, _scaryPotterRakeFrameCount - 1);
            player.SeekFramePosition(framePosition);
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
                // R144 GridItem::DrawScaryPot: the shadow parameter is (aXPos-5,aYPos+72)
                // fed to PvzpDrawImageCelCenterScaledF at 1.3. Unlike a scale==1 early path,
                // this fixes the UNSCALED 86x36 centre at param+cel/2: top-left = param +
                // cel/2*(1-scale). The old code subtracted scaled half-size (sw/sh*0.5),
                // sliding the shadow 43px left (and 3px up). Keep all other shadows untouched.
                const float scale = 1.3f;
                var (left, top) = ShadowGeometry.CenterScaledTopLeft(x - 5f, y + 72f,
                    86f, 36f, scale, scale);
                canvas.DrawTextureRect(shadow,
                    new Rect2(left, top, 86f * scale, 36f * scale), false);
            }
            if (potTexture == null) continue;
            var column = Math.Clamp((int)pot.State, 0, 2);
            if (pot.TransparentCounter > 0)
            {
                // R165 GridItem::DrawScaryPot 324-387: when the Plantern's mTransparentCounter > 0,
                // draw the back cel, then the revealed seed/zombie/sun content, then the front
                // cel at alpha lerp(255 -> 58) over counter 0..50. This is the only gameplay use
                // of Plantern in Vasebreaker; no state beyond the visual is revealed to the player.
                canvas.DrawTextureRectRegion(potTexture, new Rect2(x, y, 80f, 101f),
                    new Rect2(column * 80f, 0f, 80f, 101f), Colors.White);
                if (pot.IsSeed)
                {
                    // v1.1.0: LEFTPEATER is a registered CardIdentity whose cached REPEATER
                    // illustration is drawn mirrored (Plant::DrawSeedType 4181-4184), so the
                    // Plantern reveal shows the same mirrored packet art as the original.
                    var seedArtId = pot.SeedId;
                    _packetRenderer.Draw(canvas, seedArtId, new Vector2(x + 23f, y + 33f), 0.7f,
                        new SeedPacketStyle(0f, 255, false), _fontPrice);
                }
                else if (pot.IsSun)
                {
                    var sunTexture = _assets.Texture("reanim/textures/reanim/Sun1.png");
                    if (sunTexture != null)
                    {
                        for (var i = 0; i < pot.SunCount; i++)
                        {
                            var ox = 42f; var oy = 62f;
                            switch (i) { case 1: ox += 3; oy -= 20; break; case 2: ox -= 6; oy -= 10; break; case 3: ox += 6; oy -= 5; break; }
                            canvas.DrawTextureRect(sunTexture, new Rect2(x + ox - 24f, y + oy - 24f, 48f, 48f), false, Colors.White);
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(pot.ZombieId))
                {
                    // R165 proper original zombie illustration (not the earlier simplified head):
                    // a tight SubViewport with the zombie's real ReanimPlayer body idle pose.
                    var zombieViewport = GetScaryPotterZombieViewport(pot.ZombieId);
                    if (zombieViewport != null)
                    {
                        var vpTex = zombieViewport.GetTexture();
                        var vw = Math.Max(1, zombieViewport.Size.X);
                        var vh = Math.Max(1, zombieViewport.Size.Y);
                        var k = Math.Min(56f / vw, 58f / vh);
                        k = Math.Min(k, 1f);
                        var dw = vw * k; var dh = vh * k;
                        canvas.DrawTextureRect(vpTex, new Rect2(x + 40f - dw * 0.5f, y + 54f - dh * 0.5f, dw, dh), false, Colors.White);
                    }
                }
                var fade = 255f - 197f * Math.Clamp(pot.TransparentCounter / 50f, 0f, 1f);
                canvas.DrawTextureRectRegion(potTexture, new Rect2(x, y, 80f, 101f),
                    new Rect2(column * 80f, 101f, 80f, 101f), new Color(1f, 1f, 1f, fade / 255f));
                continue;
            }
            canvas.DrawTextureRectRegion(potTexture,
                new Rect2(x, y, 80f, 101f),
                new Rect2(column * 80f, 101f, 80f, 101f), Colors.White);
        }
    }

    /// <summary>Coin::Draw 977-997. Grayness: collected=128; near expiry alternating 192;
    /// else 255. DrawSeedPacket(..., aCost=false) == SeedPacketStyle(0, grayness, drawCost:false).</summary>
    private void DrawUsableSeedPackets(CanvasItem canvas)
    {
        if (_runtime is null || !_runtime.UsableSeedPacketsActive) return;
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
                // Coin::GetDisappearTime 1498-1518: Raining Seeds packets expire at 750 ticks.
                var disappearTime = packet.FromSky
                    ? RainingSeedsRules.DisappearTicks
                    : VasebreakerRules.UsableSeedDisappearTicks;
                if (packet.DisappearCounter > disappearTime - 300 && packet.DisappearCounter % 60 < 30)
                    grayness = 192;
            }
            var alpha = packet.FadeTicks > 0
                ? Mathf.Clamp(packet.FadeTicks / (float)VasebreakerRules.UsableSeedFadeTicks, 0f, 1f)
                : 1f;
            if (alpha <= 0.001f) continue;
            var style = new SeedPacketStyle(0f, grayness, false);
            // v1.1.0: SEED_LEFTPEATER packet art is the REPEATER illustration mirrored in place
            // (CardCatalog identity LEFTPEATER, mirrorX; Plant::DrawSeedType 4181-4184).
            var packetArtId = packet.SeedId;
            // v1.2.6 fix-usable-packet-scale: 1051 Coin::Draw 965-985 COIN_USABLE_SEED_PACKET calls
            // DrawSeedPacket(g,(int)mPosX,(int)mPosY,mUsableSeedType,SEED_NONE,0.0f,aGrayness,false,false)
            // WITHOUT reading mScale/SetScale (mScale only drives the FROM_PLANT fall simulation;
            // only COIN_FINAL_SEED_PACKET explicitly SetScale). packet.Scale therefore stays a pure
            // runtime simulation/FullState field and must NOT scale the drawn packet: it is always
            // the full 50x70 card (1.0f) from the first visible frame.
            _packetRenderer.Draw(canvas, packetArtId, new Vector2(packet.X, packet.Y),
                UsableSeedPacketRenderScale(packet.Scale), style, _fontPrice, null, alpha);
        }
    }

    /// <summary>1051 Coin::Draw 965-985: COIN_USABLE_SEED_PACKET draws the full 1x packet
    /// regardless of the COIN_MOTION_FROM_PLANT mScale (0.4 -> 1.0) simulation field. Kept as a
    /// named helper so the selftest can pin the constant without a renderer.
    internal const float UsableSeedPacketDrawScale = 1f;
    internal static float UsableSeedPacketRenderScale(float simulationScale) => UsableSeedPacketDrawScale;
}
