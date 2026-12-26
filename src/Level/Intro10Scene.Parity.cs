using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>R160: one live REANIM_SPLASH node in Intro10 (LevelScene.Splash.cs equivalent).</summary>
public sealed class IntroSplashVisual
{
    public ReanimPlayer Player = null!;
    public int LastAge = -1;
}

/// <summary>
/// R160 Intro10 presentation parity with LevelScene. Every node here reads the SAME real
/// LevelRuntime state StepIntro10Diorama advances; there is no private simulation/list.
/// Audio is untouched (the Intro10 runtime keeps its whole LevelAudioBridge silent).
/// </summary>
public sealed partial class Intro10Scene
{
    // ------------------------------------------------------------------ pool water

    /// <summary>Visible viewport span expressed in EntityRoot-local (board) coordinates. PoolWaterEffect
    /// subtracts cameraX from vertex x and compares against this rect's coordinates; here the pan lives
    /// on the EntityRoot transform, so cameraX is 0 and the clip is shifted by -EntityRoot.Position.</summary>
    private Rect2 IntroPoolVisibleLocalClip()
    {
        var visible = WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);
        return new Rect2(visible.Position - _entityRoot.Position, visible.Size);
    }

    private void DrawIntroPoolWater(CanvasItem canvas)
    {
        if (_runtime == null || _assets == null)
            return;
        _poolWaterEffect ??= new PoolWaterEffect(_assets);
        if (!_poolWaterEffect.Ready)
            return;
        _poolWaterEffect.DrawBaseAndShading(canvas, _runtime.PoolEffectCounter, 0f,
            IntroPoolVisibleLocalClip(), BoardGeometry.StageIsNight(_terrainKind));
    }

    private void DrawIntroPoolCaustic(CanvasItem canvas)
    {
        if (_runtime == null || _assets == null)
            return;
        _poolWaterEffect ??= new PoolWaterEffect(_assets);
        if (!_poolWaterEffect.Ready)
            return;
        _poolWaterEffect.DrawCaustic(canvas, _runtime.PoolEffectCounter, 0f,
            IntroPoolVisibleLocalClip(), BoardGeometry.StageIsNight(_terrainKind));
    }

    // ------------------------------------------------------------------ per-frame presentation sync

    private void SyncParityViews()
    {
        if (_runtime == null || _entityRoot == null)
            return;
        SyncSunViews();
        SyncCoinViews();
        SyncSplashNodes();
        if (!_entityRoot.Visible)
            return;
        _poolWaterLayer.QueueRedraw();
        _poolCausticLayer.QueueRedraw();
        _poolSparklyLayer.QueueRedraw();
        _plantingParticleLayer.QueueRedraw();
        _poolPlantingParticleLayer.QueueRedraw();
        _projectileTrailLayer.QueueRedraw();
    }

    // ------------------------------------------------------------------ suns / coins

    /// <summary>LevelScene.SyncSunViews for the 1-0 board (no HUD/wide-shift anchoring: the board
    /// world root already carries the cutscene pan and 1-0 has no seed bank / sun counter UI).</summary>
    private void SyncSunViews()
    {
        var alive = _aliveViewIds;
        alive.Clear();
        var target = _runtime.SunCollectTarget;
        foreach (var sun in _runtime.Suns)
        {
            alive.Add(sun.Id);
            if (!_sunViews.TryGetValue(sun.Id, out var view))
            {
                var definition = _assets.Reanim("Sun");
                if (definition == null)
                    break;
                view = new SunSprite { Name = "Sun" + sun.Id };
                _punctuationLayer.AddChild(view);
                view.Configure(definition);
                _sunViews[sun.Id] = view;
            }
            var position = new Vector2(sun.X, sun.Y);
            view.Apply(sun, target, position);
        }
        if (_sunViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _sunViews.Keys)
                if (!alive.Contains(id)) (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale)
                {
                    _sunViews[id].QueueFree();
                    _sunViews.Remove(id);
                }
            }
        }
        SortPunctuationViews();
    }

    /// <summary>LevelScene.SyncCoinViews for the 1-0 board (same CoinSprite/reanim textures).</summary>
    private void SyncCoinViews()
    {
        if (_punctuationLayer == null)
            return;
        var alive = _aliveViewIds;
        alive.Clear();
        var target = _runtime.CoinCollectTarget;
        foreach (var coin in _runtime.Coins)
        {
            alive.Add(coin.Id);
            if (!_coinViews.TryGetValue(coin.Id, out var view))
            {
                var definition = _assets.Reanim(coin.Kind switch
                {
                    CoinKind.Silver => "Coin_silver",
                    CoinKind.Gold => "Coin_gold",
                    _ => "Diamond",
                });
                if (definition == null)
                    continue;
                EnsureCoinTextures();
                view = new CoinSprite { Name = "Coin" + coin.Id };
                _punctuationLayer.AddChild(view);
                view.Configure(coin, definition, _coinGlowTexture,
                    coin.Kind == CoinKind.Silver ? _coinSilverDollarTexture : _coinGoldDollarTexture,
                    _coinAwardGlowTexture);
                _coinViews[coin.Id] = view;
            }
            var position = new Vector2(coin.X, coin.Y);
            view.Apply(coin, target, position);
        }
        if (_coinViews.Count > alive.Count)
        {
            List<int>? stale = null;
            foreach (var id in _coinViews.Keys)
                if (!alive.Contains(id)) (stale ??= new List<int>()).Add(id);
            if (stale != null)
            {
                foreach (var id in stale)
                {
                    _coinViews[id].QueueFree();
                    _coinViews.Remove(id);
                }
            }
        }
        SortPunctuationViews();
    }

    /// <summary>LevelScene.SortPunctuationViews: one shared DrawOrder list, last child on top.</summary>
    private void SortPunctuationViews()
    {
        var layer = _punctuationLayer;
        if (layer == null || (_coinViews.Count == 0 && _sunViews.Count == 0))
            return;
        var ordered = _punctuationOrder;
        ordered.Clear();
        foreach (var view in _coinViews.Values)
            ordered.Add((view.DrawOrder, view));
        foreach (var view in _sunViews.Values)
            ordered.Add((view.DrawOrder, view));
        ordered.Sort((a, b) =>
        {
            var byOrder = a.Order.CompareTo(b.Order);
            return byOrder != 0 ? byOrder : a.View.GetIndex().CompareTo(b.View.GetIndex());
        });
        for (var i = 0; i < ordered.Count; i++)
        {
            var view = ordered[i].View;
            if (!GodotObject.IsInstanceValid(view) || view.IsQueuedForDeletion() || view.GetParent() != layer)
                continue;
            if (view.GetIndex() != i)
                layer.MoveChild(view, i);
        }
    }

    private void EnsureCoinTextures()
    {
        if (_coinGlowTexture != null && _coinSilverDollarTexture != null && _coinGoldDollarTexture != null &&
            _coinAwardGlowTexture != null && _coinBankTexture != null)
            return;
        var library = _assets.ReanimLibrary;
        _coinGlowTexture ??= LoadReanimFileTexture(library, "reanim/CoinGlow.png");
        _coinSilverDollarTexture ??= LoadReanimFileTexture(library, "reanim/coin_silver_dollar.png");
        _coinGoldDollarTexture ??= LoadReanimFileTexture(library, "reanim/coin_gold_dollar.png");
        _coinAwardGlowTexture ??= LoadReanimFileTexture(library, "AwardPickupGlow.png");
        if (_coinBankTexture == null)
        {
            var bankOriginal = Path.Combine(_assets.AssetRoot, "images", "coinbank.png");
            _coinBankTexture = LoadIntroAbsoluteTexture(HdTexturePack.Resolve("images/coinbank.png") ?? bankOriginal,
                bankOriginal, _assets.AssetRoot);
        }
    }

    private static Texture2D? LoadIntroAbsoluteTexture(string path, string? originalPath = null, string? assetRoot = null)
    {
        if (!File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        var texture = ImageTexture.CreateFromImage(image);
        if (originalPath != null)
            HdTexturePack.RegisterHotSwap(texture, image, originalPath, assetRoot);
        return texture;
    }

    private static Texture2D? LoadReanimFileTexture(ReanimAssetLibrary? library, string relative)
    {
        var originalPath = library?.ResolveOriginalImagePath(relative);
        var path = library?.ResolveImagePath(relative);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        var texture = ImageTexture.CreateFromImage(image);
        HdTexturePack.RegisterHotSwap(texture, image, originalPath, library?.AssetRootPath);
        return texture;
    }

    // ------------------------------------------------------------------ splash reanims

    /// <summary>LevelScene.SyncSplashNodes equivalent: REANIM_SPLASH play-once, seeked on the
    /// runtime's 100 Hz AnimTime, at the request's row-band z.</summary>
    private void SyncSplashNodes()
    {
        if (_runtime == null) return;
        var states = _runtime.SplashEffects;
        if (states.Count == 0 && _splashNodes.Count == 0) return;
        var live = new HashSet<int>();
        foreach (var state in states)
        {
            live.Add(state.Serial);
            if (!_splashNodes.TryGetValue(state.Serial, out var node))
            {
                var definition = _assets.Reanim("Splash");
                if (definition is null) continue;
                var player = new ReanimPlayer
                {
                    Name = "Splash_" + state.Serial,
                    AutoAdvance = false,
                    ZIndex = state.ZIndex,
                };
                try { player.Configure(definition, definition.FirstAnimation?.Name ?? "anim_all", loop: false, speed: 1f); }
                catch (Exception) { player.QueueFree(); continue; }
                player.PlayFrameRange("splash", 0, Math.Max(0, definition.TimelineFrames - 1), loop: false, speed: 1f);
                player.AutoAdvance = false;
                node = new IntroSplashVisual { Player = player };
                _entityRoot.AddChild(player);
                _splashNodes[state.Serial] = node;
            }
            var body = node.Player;
            body.Position = new Vector2(state.X, state.Y);
            body.Scale = new Vector2(state.ScaleX, state.ScaleY);
            var frames = Math.Max(1, body.Definition?.TimelineFrames ?? LevelRuntime.SplashTimelineFrames);
            body.SeekFramePosition(Math.Clamp(state.AnimTime, 0f, 0.999999f) * (frames - 1));
            node.LastAge = state.AgeTicks;
        }
        if (_splashNodes.Count != live.Count)
        {
            _splashDeadKeys.Clear();
            foreach (var key in _splashNodes.Keys)
                if (!live.Contains(key)) _splashDeadKeys.Add(key);
            foreach (var key in _splashDeadKeys)
            {
                if (_splashNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead.Player))
                    dead.Player.QueueFree();
            }
        }
    }

    // ------------------------------------------------------------------ health bars (A / S hotkeys)

    public bool PlantHealthDisplayEnabled => _plantHealthDisplayEnabled;
    public bool ZombieHealthDisplayEnabled => _zombieHealthDisplayEnabled;
    public void TogglePlantHealthDisplay() => SetPlantHealthDisplayEnabled(!_plantHealthDisplayEnabled);
    public void ToggleZombieHealthDisplay() => SetZombieHealthDisplayEnabled(!_zombieHealthDisplayEnabled);

    public void SetPlantHealthDisplayEnabled(bool enabled)
    {
        if (_plantHealthDisplayEnabled == enabled) return;
        _plantHealthDisplayEnabled = enabled;
        ApplyHealthOverlayState("plant-toggle");
    }

    public void SetZombieHealthDisplayEnabled(bool enabled)
    {
        if (_zombieHealthDisplayEnabled == enabled) return;
        _zombieHealthDisplayEnabled = enabled;
        ApplyHealthOverlayState("zombie-toggle");
    }

    private void ApplyHealthOverlayState(string source)
    {
        if (_bridge is ActorSceneBridge healthHost)
            healthHost.ConfigureHealthOverlay(_healthOverlayStyle, _plantHealthDisplayEnabled, _zombieHealthDisplayEnabled);
        GD.Print("INTRO10 health_overlay plant=" + _plantHealthDisplayEnabled + " zombie=" + _zombieHealthDisplayEnabled +
                 " source=" + source + " phase=" + (_runtime != null ? _runtime.Phase.ToString() : "none"));
    }

    private void SyncHealthOverlayViewLimits()
    {
        if (_bridge is not ActorSceneBridge host) return;
        var span = WidescreenLayout.VisibleSpanInContent(GetViewport().GetVisibleRect().Size);
        host.HealthOverlayLeftLimit = span.Position.X + HealthOverlayRules.ScreenEdgeMarginLogical;
        host.HealthOverlayRightLimit = span.End.X - HealthOverlayRules.ScreenEdgeMarginLogical;
    }

    /// <summary>LevelScene.HandleBattleHotkey wires MenuSettings HotkeyPlantHealthIndex /
    /// HotkeyZombieHealthIndex to the same two toggles; 1-0 keeps its other gameplay keys inert,
    /// but these two pure display switches are safe and match ordinary levels (default OFF).</summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
            return;
        if (MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex) == key.Keycode)
        {
            TogglePlantHealthDisplay();
            GetViewport().SetInputAsHandled();
        }
        else if (MenuSettings.GetHotkey(MenuSettings.HotkeyZombieHealthIndex) == key.Keycode)
        {
            ToggleZombieHealthDisplay();
            GetViewport().SetInputAsHandled();
        }
    }
}
