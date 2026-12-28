using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    // ================================================================== coins (Zen session only)

    internal sealed class ZenCoin
    {
        public CoinKind Kind;
        public float X, Y, VelX, VelY, GroundY;
        public bool HitGround, Collected, Scored;
        public int DisappearCounter, FadeCount, CollectTicks;
        public ReanimPlayer? Node;
        public void Destroy()
        {
            if (Node != null && GodotObject.IsInstanceValid(Node)) Node.QueueFree();
            Node = null;
        }
    }

    private readonly List<ZenCoin> _coins = new();
    private int _pottedCollectedSession;
    private int _chocolateCollectedSession;

    internal int CoinsCollectedSession => _pottedCollectedSession + _chocolateCollectedSession;
    internal int CoinCount => _coins.Count;

    private static readonly Vector2 ZenCoinCollectTarget = new(442f, 558f);

    internal void SpawnCoins(IReadOnlyList<ZenCoinSpawn> coins)
    {
        if (coins == null) return;
        foreach (var c in coins) AddCoin(c.Kind, c.X, c.Y);
    }

    /// <summary>Board::AddCoin(..., COIN_MOTION_COIN): mVelY=-3-RandRangeFloat(0,2),
    /// mVelX=-0.5+RandRangeFloat(0,1), mGroundY=clamp(mPosY+45+Rand(20), 80, 521).</summary>
    internal ZenCoin? AddCoin(CoinKind kind, int posX, int posY)
    {
        var coin = new ZenCoin
        {
            Kind = kind, X = posX, Y = posY,
            VelY = -3f - (float)_rng.NextFloatRange(2.0),
            VelX = -0.5f + (float)_rng.NextFloatRange(1.0),
        };
        coin.GroundY = Mathf.Clamp(posY + 45 + _rng.NextBelow(20), 80, 521);
        var defName = kind switch { CoinKind.Gold => "Coin_gold", CoinKind.Diamond => "Diamond", _ => "Coin_silver" };
        var def = _assets.Reanim(defName);
        if (def != null)
        {
            var anim = def.FirstAnimation?.Name ?? "anim_all";
            var player = new ReanimPlayer { Name = "ZenCoin", AutoAdvance = true, ZIndex = 600 };
            player.Configure(def, anim, loop: true, speed: 1f);
            _entityLayer.AddChild(player);
            coin.Node = player;
        }
        _coins.Add(coin);
        ApplyCoinVisual(coin);
        // Coin.cpp:1310-1321 PlayLaunchSound: diamond and chocolate/present coins get FOLEY_CHIME.
        if (kind is CoinKind.Diamond or CoinKind.Chocolate or CoinKind.AwardChocolate or CoinKind.PresentPlant
            or CoinKind.AwardPresent or CoinKind.PresentMinigames or CoinKind.PresentPuzzleMode)
            PlayZenFoley("chime", "Coin::PlayLaunchSound");
        return coin;
    }

    private void TickCoins()
    {
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var c = _coins[i];
            if (c.Collected)
            {
                if (UpdateCollected(c))
                {
                    c.Destroy();
                    _coins.RemoveAt(i);
                    continue;
                }
            }
            else if (c.FadeCount > 0)
            {
                c.FadeCount--;
                if (c.FadeCount == 0)
                {
                    c.Destroy();
                    _coins.RemoveAt(i);
                    continue;
                }
            }
            else
            {
                UpdateFall(c);
            }
            ApplyCoinVisual(c);
        }
    }

    private void UpdateFall(ZenCoin c)
    {
        if (c.Y + c.VelY < c.GroundY)
        {
            c.Y += c.VelY;
            c.VelY += 0.15f; // COIN_MOTION_COIN gravity
            c.X += c.VelX;
            if (c.X > 800f - 30f)
            {
                c.X = 800f - 30f;
                c.VelX = -0.4f - (float)_rng.NextFloatRange(0.4);
            }
            else if (c.X < 0f)
            {
                c.X = 0f;
                c.VelX = 0.4f + (float)_rng.NextFloatRange(0.4);
            }
            return;
        }
        if (!c.HitGround)
        {
            c.HitGround = true;
            // Coin.cpp:1323-1330 PlayGroundSound: only COIN_GOLD plays FOLEY_MONEYFALLS.
            if (c.Kind == CoinKind.Gold) PlayZenFoley("moneyfalls", "Coin::PlayGroundSound");
        }
        c.Y = c.GroundY;
        c.X = Mathf.Round(c.X);
        c.DisappearCounter++;
        if (c.DisappearCounter >= 6000) // GetDisappearTime() for Zen Garden coins = 6000 ticks
            c.FadeCount = 15;
    }

    internal void CollectCoin(ZenCoin c)
    {
        if (c == null || c.Collected) return;
        c.Collected = true;
        c.CollectTicks = 0;
        // Coin::PlayCollectSound (Coin.cpp:1332-1372): silver/gold => FOLEY_COIN (pitch range 10);
        // diamond => SOUND_DIAMOND (PlaySample, no pitch/guard); chocolate/present => FOLEY_PRIZE.
        switch (c.Kind)
        {
            case CoinKind.Silver:
            case CoinKind.Gold:
                PlayZenFoley("coin_collected", "Coin::PlayCollectSound");
                break;
            case CoinKind.Diamond:
                PlaySfx("diamond.ogg");
                break;
            case CoinKind.Chocolate:
            case CoinKind.AwardChocolate:
            case CoinKind.PresentPlant:
            case CoinKind.AwardPresent:
            case CoinKind.PresentMinigames:
            case CoinKind.PresentPuzzleMode:
                PlayZenFoley("prize", "Coin::PlayCollectSound");
                break;
        }
    }

    /// <summary>Click hit test over the coin list (source iterates top-most / latest first).</summary>
    private bool TryClickCoin(Vector2 point)
    {
        for (var i = _coins.Count - 1; i >= 0; i--)
        {
            var c = _coins[i];
            if (c.Collected) continue;
            // Coin::MouseHitTest: every Zen money coin has mWidth=mHeight=60 (Coin.cpp).
            var rect = new Rect2(c.X, c.Y, 60f, 60f);
            if (rect.HasPoint(point))
            {
                CollectCoin(c);
                return true;
            }
        }
        return false;
    }

    /// <summary>Coin::UpdateCollected for Zen money: fly to original content (442,558), award on
    /// distance &lt; 12 and rely on ScoreCoin adding the wallet value (1/5/100).</summary>
    private bool UpdateCollected(ZenCoin c)
    {
        var dx = MathF.Abs(c.X - ZenCoinCollectTarget.X);
        var dy = MathF.Abs(c.Y - ZenCoinCollectTarget.Y);
        var distance = MathF.Sqrt(dx * dx + dy * dy);
        if (c.X > ZenCoinCollectTarget.X) c.X -= dx / 21f;
        else if (c.X < ZenCoinCollectTarget.X) c.X += dx / 21f;
        if (c.Y > ZenCoinCollectTarget.Y) c.Y -= dy / 21f;
        else if (c.Y < ZenCoinCollectTarget.Y) c.Y += dy / 21f;
        c.CollectTicks++;
        if (distance < 12f)
        {
            ScoreCoin(c);
            return true;
        }
        return false;
    }

    private void ScoreCoin(ZenCoin c, bool fromLeave = false)
    {
        if (c.Scored) return;
        c.Scored = true;
        var value = CoinRules.GetCoinValue(c.Kind);
        _coinsCollected += value; // Board::mCoinsCollected (Bank) accumulates every scored coin
        try
        {
            UserProfileStore.AddCoins(_profile, value);
        }
        catch (Exception exception)
        {
            GD.PushWarning("ZEN coin wallet add failed: " + exception.Message);
        }
        if (!fromLeave) Persist();
        GD.Print($"ZEN coin scored kind={c.Kind} value={value} wallet={_profile.Coins}");
    }

    private void ApplyCoinVisual(ZenCoin c)
    {
        if (c.Node == null || !GodotObject.IsInstanceValid(c.Node)) return;
        var scale = 1f;
        var alpha = 1f;
        if (c.Collected)
        {
            var dx = MathF.Abs(c.X - ZenCoinCollectTarget.X);
            var dy = MathF.Abs(c.Y - ZenCoinCollectTarget.Y);
            var dist = MathF.Sqrt(dx * dx + dy * dy);
            scale = Mathf.Clamp(0.5f + dist * 0.004f, 0.5f, 1f);
            alpha = Mathf.Clamp(0.35f + dist * 0.005f, 0.35f, 1f);
        }
        else if (c.FadeCount > 0)
        {
            alpha = Mathf.Clamp(c.FadeCount / 15f, 0f, 1f);
        }
        var pos = c.Kind == CoinKind.Diamond
            ? new Vector2(c.X + 15f - 18f * scale, c.Y + 17f - 13f * scale)
            : new Vector2(c.X + 9f, c.Y + 9f);
        c.Node.Position = pos;
        c.Node.Scale = new Vector2(scale, scale);
        c.Node.Opacity = alpha;
    }

    // ================================================================== ZEN_TOOL grid item

    private sealed class ZenToolItem
    {
        public ZenTool Tool;
        public bool GoldWatering;
        public int PosX, PosY;
        public ReanimPlayer? Player;
        public string Animation = "anim_all";
        public int LoopsDone;
        public void Destroy()
        {
            if (Player != null && GodotObject.IsInstanceValid(Player)) Player.QueueFree();
            Player = null;
        }
    }

    // Native ZenGarden can have several GRIDITEM_ZEN_TOOL grid items active at once
    // (ZenGarden.cpp:1765-1789 iterates every grid item); rapid tool use must never replace
    // an un-finished tool. Stored in creation order; each is ticked/settled independently.
    private readonly List<ZenToolItem> _toolItems = new();
    internal int ProbeToolItemCount => _toolItems.Count;
    internal int ProbeToolNodeCount
    {
        get
        {
            var n = 0;
            if (_entityLayer != null)
                foreach (var child in _entityLayer.GetChildren())
                    if (child is ReanimPlayer rp && (rp.Name == "ZenTool" || rp.HasMeta("zen_tool"))) n++;
            return n;
        }
    }

    private void BeginFeedingTool(ZenPlantView target, ZenTool tool)
    {
        var p = GetPlant(target.Index);
        if (p == null) return;
        var px = target.PixelX;
        var py = target.PixelY;
        var item = new ZenToolItem { Tool = tool, PosX = px + 40, PosY = py + 40 };
        ReanimDefinition? def;
        string anim;
        float rateFps = -1f; // <=0: use the reanim definition's own FPS (source PlayReanim animRate 0 = default)
        Vector2 pos;
        if (tool == ZenTool.WateringCan)
        {
            def = _assets.Reanim("ZenGarden_wateringcan");
            var gold = ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan;
            if (gold)
            {
                item.GoldWatering = true;
                item.PosX = Mathf.RoundToInt(_pointer.X);
                item.PosY = Mathf.RoundToInt(_pointer.Y);
                anim = "anim_water_area";
                rateFps = 8f;
                pos = new Vector2(item.PosX, item.PosY);
            }
            else
            {
                anim = "anim_water";
                pos = new Vector2(px + 32, py);
            }
            PlayZenFoley("watering", "MouseDownWithFeedingTool");
        }
        else if (tool == ZenTool.Fertilizer)
        {
            def = _assets.Reanim("ZenGarden_fertilizer");
            anim = "anim_all";
            pos = new Vector2(px, py);
            ConsumeRaw(ZenStoreIds.Fertilizer, 1);
            PlayZenFoley("fertilizer", "MouseDownWithFeedingTool");
        }
        else if (tool == ZenTool.BugSpray)
        {
            def = _assets.Reanim("ZenGarden_bugspray");
            anim = "anim_all";
            pos = new Vector2(px + 54, py);
            ConsumeRaw(ZenStoreIds.BugSpray, 1);
            PlayZenFoley("bugspray", "MouseDownWithFeedingTool");
        }
        else if (tool == ZenTool.Phonograph)
        {
            def = _assets.Reanim("ZenGarden_phonograph");
            anim = "anim_all";
            rateFps = 20f;
            pos = new Vector2(px + 20, py + 34);
            PlayZenFoley("phonograph", "MouseDownWithFeedingTool");
        }
        else
        {
            return;
        }
        if (def == null) return;
        if (def.FindAnimation(anim) == null) anim = def.FirstAnimation?.Name ?? "anim_all";
        var fps = MathF.Max(1f, def.Fps);
        // GridItem ZEN_TOOL uses RENDER_LAYER_ABOVE_UI (800000), i.e. above Board's top UI.
        var player = new ReanimPlayer { Name = "ZenTool", AutoAdvance = true, ZIndex = 2300, Position = pos };
        var playSpeed = rateFps > 0f ? rateFps / fps : 1f;
        player.Configure(def, anim, loop: false, speed: playSpeed);
        _entityLayer.AddChild(player);
        item.Player = player;
        item.Animation = anim;
        player.SetMeta("zen_tool", true);
        _toolItems.Add(item);
    }

    private void ConsumeRaw(string id, int delta)
    {
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var raw = ZenStoreIds.GetRaw(_profile.StorePurchases, id);
        ZenStoreIds.SetRaw(_profile.StorePurchases, id, Math.Max(0, raw - delta));
    }

    private void TickToolItem()
    {
        if (_toolItems.Count == 0) return;
        for (var i = _toolItems.Count - 1; i >= 0; i--)
        {
            var item = _toolItems[i];
            var player = item.Player;
            if (player == null || !GodotObject.IsInstanceValid(player)) continue; // source: null reanim leaves the tool alive
            if (!player.IsFinished) continue;
            if (item.Tool == ZenTool.Phonograph && item.LoopsDone < 1)
            {
                // ZenToolUpdate: aPlayTime = 2 for phonograph, 1 for every other tool.
                item.LoopsDone++;
                var def = player.Definition;
                var fps = MathF.Max(1f, def?.Fps ?? 20f);
                player.Play(item.Animation, loop: false, speed: 20f / fps);
                continue;
            }
            _toolItems.RemoveAt(i);
            item.Destroy();
            ApplyFeedingTool(item.PosX, item.PosY, item.Tool, item.GoldWatering);
        }
    }

    // ================================================================== Stinky the Snail

    private StinkyRuntimeState? _stinky;
    private ReanimPlayer? _stinkyPlayer;
    private ReanimPlayer? _stinkyZPlayer;
    private float _stinkyAnimRate = 6f;

    // G09 / 1051 GridItem.h NUM_MOTION_TRAIL_FRAMES=12 + GridItem::DrawStinky: while high on
    // chocolate and walking, keep the last 12 frame samples and draw every ODD sample as a
    // translucent Stinky ghost at its old position/anim cursor (alpha 64→16 over i=0..11).
    private const int StinkyMotionTrailFrames = 12;
    private struct StinkyTrailFrame { public float X, Y, Cursor; }
    private readonly List<StinkyTrailFrame> _stinkyTrail = new();
    private readonly List<ReanimPlayer> _stinkyTrailGhosts = new();
    internal int ProbeStinkyMotionTrailCount => _stinky?.MotionTrailCount ?? 0;
    internal int ProbeStinkyTrailGhostCount
    {
        get { var n = 0; foreach (var g in _stinkyTrailGhosts) if (g != null && GodotObject.IsInstanceValid(g) && g.Visible) n++; return n; }
    }

    private void UpdateStinkyMotionTrail(bool high)
    {
        if (_stinky == null) return;
        if (!high || (_stinky.State != StinkyActivity.WalkingLeft && _stinky.State != StinkyActivity.WalkingRight))
        {
            _stinky.MotionTrailCount = 0;
            _stinkyTrail.Clear();
            return;
        }
        if (_stinkyTrail.Count == StinkyMotionTrailFrames) _stinkyTrail.RemoveAt(StinkyMotionTrailFrames - 1);
        _stinkyTrail.Insert(0, new StinkyTrailFrame
        {
            X = _stinky.PosX, Y = _stinky.PosY, Cursor = _stinkyPlayer?.Cursor ?? 0f,
        });
        _stinky.MotionTrailCount = _stinkyTrail.Count;
    }

    private void SyncStinkyTrailGhosts()
    {
        if (_stinky == null || _stinkyPlayer == null || !GodotObject.IsInstanceValid(_stinkyPlayer)) return;
        var used = 0;
        var animName = _stinkyPlayer.CurrentAnimation?.Name ?? string.Empty;
        for (var i = 1; i < _stinkyTrail.Count; i += 2)
        {
            while (_stinkyTrailGhosts.Count <= used)
            {
                var def = _stinkyPlayer.Definition;
                if (def == null) return;
                var ghost = new ReanimPlayer { Name = "StinkyTrailGhost", AutoAdvance = false, ZIndex = _stinkyPlayer.ZIndex - 1 };
                _entityLayer.AddChild(ghost);
                ghost.Configure(def, "anim_crawl", loop: true, speed: 1f);
                ghost.AutoAdvance = false;
                _stinkyTrailGhosts.Add(ghost);
            }
            var g = _stinkyTrailGhosts[used];
            if (!GodotObject.IsInstanceValid(g)) { used++; continue; }
            var frame = _stinkyTrail[i];
            if (animName.Length > 0 && !string.Equals(g.CurrentAnimation?.Name, animName, StringComparison.OrdinalIgnoreCase))
                g.Play(animName, loop: true, speed: 1f);
            g.Scale = _stinkyPlayer.Scale;
            // Original: g->mTransX/Y += frame.pos - stinky.pos while drawing the same reanim.
            g.Position = _stinkyPlayer.Position + new Vector2(frame.X - _stinky.PosX, frame.Y - _stinky.PosY);
            g.SeekFramePosition(frame.Cursor);
            var alpha = i <= 11 ? 64f + (16f - 64f) * (i / 11f) : 16f; // TodAnimateCurve(0,11,i,64,16)
            g.Opacity = alpha / 255f;
            g.ZIndex = _stinkyPlayer.ZIndex - 1;
            g.Visible = true;
            used++;
        }
        for (var k = used; k < _stinkyTrailGhosts.Count; k++)
            if (GodotObject.IsInstanceValid(_stinkyTrailGhosts[k])) _stinkyTrailGhosts[k].Visible = false;
    }

    private bool HasStinky() => _stinky != null;

    private void AddStinky()
    {
        var state = State;
        if (state == null) return;
        if (!StinkyRules.ShouldAddStinky(_profile.StorePurchases, _garden)) return;
        if (!state.HasSeenStinky)
        {
            // AddStinky: first visit records HasSeenStinky and sets the purchase unix time.
            state.HasSeenStinky = true;
            _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            ZenStoreIds.SetRaw(_profile.StorePurchases, ZenStoreIds.StinkyTheSnail, StinkyRules.Now32(_clock));
            Persist();
        }
        _stinky = new StinkyRuntimeState
        {
            PosX = state.StinkyPosX, PosY = state.StinkyPosY,
            GoalX = state.StinkyPosX, GoalY = state.StinkyPosY,
        };
        var def = _assets.Reanim("Stinky");
        if (def != null)
        {
            var player = new ReanimPlayer { Name = "Stinky", ZIndex = 300 };
            _entityLayer.AddChild(player);
            player.Configure(def, "anim_idle", loop: true, speed: 1f);
            _stinkyPlayer = player;
        }
        if (state.StinkyPosX == 0)
        {
            PickStinkyGoal();
            _stinky.PosX = _stinky.GoalX;
            _stinky.PosY = _stinky.GoalY;
        }
        if (StinkyRules.ShouldBeAwake(state, _profile.StorePurchases, _clock))
        {
            _stinky.State = StinkyActivity.WalkingLeft;
            PlayStinkyAnimation("anim_crawl", loop: true, 6f);
        }
        else
        {
            _stinky.PosY = StinkyRules.SleepPositionY;
            FinishFallingAsleep(0, suppressAdvice: false);
        }
        ApplyStinkyVisual();
    }

    private void DestroyStinky()
    {
        ReleaseSleepingZ();
        _stinkyTrail.Clear();
        foreach (var g in _stinkyTrailGhosts)
            if (g != null && GodotObject.IsInstanceValid(g)) g.QueueFree();
        _stinkyTrailGhosts.Clear();
        if (_stinkyPlayer != null && GodotObject.IsInstanceValid(_stinkyPlayer)) _stinkyPlayer.QueueFree();
        _stinkyPlayer = null;
        _stinky = null;
    }

    private void PlayStinkyAnimation(string animation, bool loop, float rateFps)
    {
        if (_stinkyPlayer == null || !GodotObject.IsInstanceValid(_stinkyPlayer)) return;
        var def = _stinkyPlayer.Definition;
        if (def?.FindAnimation(animation) == null) return;
        _stinkyAnimRate = rateFps;
        _stinkyPlayer.Play(animation, loop, rateFps / MathF.Max(1f, def.Fps));
        _stinkyPlayer.Visible = true;
    }

    private void PickStinkyGoal()
    {
        if (_stinky == null) return;
        var coins = new List<StinkyCoinCandidate>(_coins.Count);
        foreach (var c in _coins)
            coins.Add(new StinkyCoinCandidate(c.X, c.Y, c.GroundY, c.Collected, c.Kind, c.DisappearCounter));
        var spots = new List<StinkySpot>();
        foreach (var pl in ZenGardenGrid.GetPlacements(_garden))
            spots.Add(new StinkySpot(pl.PixelX, pl.PixelY, FindViewAtGrid(pl.GridX, pl.GridY) != null));
        var outcome = StinkyRules.PickGoal(_stinky, coins, spots, _rng);
        if (outcome.StartedTurn && _stinkyPlayer?.CurrentAnimation?.Name is { } current)
        {
            if (!string.Equals(current, "anim_turn", StringComparison.OrdinalIgnoreCase))
                PlayStinkyAnimation("anim_turn", loop: false, 6f);
        }
    }

    private void FinishFallingAsleep(int blendTicks, bool suppressAdvice = false)
    {
        if (_stinky == null) return;
        var state = State;
        if (_stinkyPlayer != null)
        {
            PlayStinkyAnimation("anim_out", loop: false, 14f);
            _stinkyPlayer.Speed = 0f;
        }
        _stinky.State = StinkyActivity.Sleeping;
        _stinky.PosY = StinkyRules.SleepPositionY;
        EnsureSleepingZ();
        if (!suppressAdvice && state != null && !state.HasWokenStinky)
            ShowAdvice("ADVICE_STINKY_SLEEPING", ticks: 1500); // MESSAGE_STYLE_HINT_LONG
        GD.Print($"ZEN stinky sleeping at {_stinky.PosX:0},{_stinky.PosY:0}");
    }

    /// <summary>StinkyFinishFallingAsleep attaches REANIM_SLEEPING (our exported 'Z' reanim:
    /// z1/z2/z3 tracks) to the shell attachment with offset (34,39), animRate 3, loop.
    /// The attachment is drawn as a sibling anchored at the shell track point; it is hidden
    /// while the chocolate cursor is selected (source AssignRenderGroupToPrefix("z",HIDDEN)).</summary>
    private void EnsureSleepingZ()
    {
        if (_stinkyZPlayer != null && GodotObject.IsInstanceValid(_stinkyZPlayer)) return;
        if (_stinkyPlayer == null || _stinky == null) return;
        var def = _assets.Reanim("Z");
        if (def == null) return;
        var z = new ReanimPlayer { Name = "StinkySleepingZ" };
        _entityLayer.AddChild(z);
        z.Configure(def, def.FirstAnimation?.Name ?? "anim_all", loop: true, speed: 3f / MathF.Max(1f, def.Fps));
        // Original AttachReanim(shell track attachment, sleeping, 34, 39): the Z reanim is
        // drawn inline at the shell track with the (34,39) host-local offset (ReanimPlayer's
        // OverlayTransform plays that role). No sibling approximation any more.
        z.OverlayTransform = new Transform2D(0f, new Vector2(34f, 39f));
        if (!_stinkyPlayer.AttachInline(z, "shell"))
        {
            GD.PushWarning("ZEN sleeping Z: Stinky shell track attach failed");
            z.QueueFree();
            return;
        }
        _stinkyZPlayer = z;
        SetSleepingZTrackGroup(_cursorTool != ZenTool.Chocolate);
    }

    private void ReleaseSleepingZ()
    {
        if (_stinkyZPlayer != null && GodotObject.IsInstanceValid(_stinkyZPlayer))
        {
            if (_stinkyPlayer != null && GodotObject.IsInstanceValid(_stinkyPlayer)) _stinkyPlayer.DetachInline(_stinkyZPlayer);
            _stinkyZPlayer.QueueFree();
        }
        _stinkyZPlayer = null;
    }

    /// <summary>AssignRenderGroupToPrefix("z", HIDDEN/NORMAL) for the sleeping Z attachment.</summary>
    private void SetSleepingZTrackGroup(bool visible)
    {
        if (_stinkyZPlayer == null || !GodotObject.IsInstanceValid(_stinkyZPlayer)) return;
        var tracks = _stinkyZPlayer.Definition?.Tracks;
        if (tracks == null) return;
        foreach (var t in tracks)
        {
            if (!t.Name.StartsWith("z", StringComparison.OrdinalIgnoreCase)) continue;
            if (visible) _stinkyZPlayer.HiddenTracks.Remove(t.Name);
            else _stinkyZPlayer.HiddenTracks.Add(t.Name);
        }
        _stinkyZPlayer.QueueRedraw();
    }

    private void StartFallingAsleep()
    {
        if (_stinky == null) return;
        PlayStinkyAnimation("anim_in", loop: false, 6f);
        _stinky.State = StinkyActivity.FallingAsleep;
    }

    private void WakeStinkyFromClick()
    {
        var state = State;
        if (_stinky == null || state == null) return;
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        StinkyRules.WakeStinky(state, _profile.StorePurchases, _clock);
        ReleaseSleepingZ();
        PlaySfx("tap.ogg");
        ClearAdvice();
        if (_stinkyPlayer != null)
            PlayStinkyAnimation("anim_out", loop: false, 6f);
        _stinky.State = StinkyActivity.WakingUp;
        Persist();
        GD.Print("ZEN stinky wake by click");
    }

    private void TickStinky()
    {
        var state = State;
        if (_stinky == null || state == null) return;
        if (StinkyRules.NormalizeStinkyTimestamps(state, _profile.StorePurchases, _clock))
        {
            Persist();
            GD.Print("ZEN stinky timestamps reset (future value)");
        }
        var high = StinkyRules.IsStinkyHighOnChocolate(state, _clock);
        UpdateStinkyMotionTrail(high);

        if (_stinky.State == StinkyActivity.FallingAsleep)
        {
            if (_stinkyPlayer != null && _stinkyPlayer.IsFinished) FinishFallingAsleep(20);
            ApplyStinkyVisual();
            return;
        }
        if (_stinky.State == StinkyActivity.Sleeping)
        {
            SetSleepingZTrackGroup(_cursorTool != ZenTool.Chocolate);
            if (StinkyRules.ShouldBeAwake(state, _profile.StorePurchases, _clock))
                WakeStinkyFromTimer();
            ApplyStinkyVisual();
            return;
        }
        if (_stinky.State == StinkyActivity.WakingUp)
        {
            if (_stinkyPlayer != null && _stinkyPlayer.IsFinished)
            {
                _stinky.State = StinkyActivity.WalkingLeft;
                PlayStinkyAnimation("anim_crawl", loop: true, 6f);
                PickStinkyGoal();
            }
            ApplyStinkyVisual();
            return;
        }

        if (!StinkyRules.ShouldBeAwake(state, _profile.StorePurchases, _clock))
        {
            if (_stinky.PosY < StinkyRules.SleepPositionY)
            {
                if (_stinky.GoalY != StinkyRules.SleepPositionY + 10f)
                    _stinky.GoalY = StinkyRules.SleepGoalY;
            }
            else
            {
                if (_stinky.State == StinkyActivity.WalkingLeft)
                {
                    StartFallingAsleep();
                    ApplyStinkyVisual();
                    return;
                }
                if (_stinky.State == StinkyActivity.WalkingRight)
                {
                    _stinky.State = StinkyActivity.TurningLeft;
                    PlayStinkyAnimation("anim_turn", loop: false, 6f);
                    _stinky.MotionTrailCount = 0;
                    _stinkyTrail.Clear();
                    _stinky.GoalX = _stinky.PosX;
                    _stinky.GoalY = _stinky.PosY;
                    ApplyStinkyVisual();
                    return;
                }
            }
        }

        if (_stinky.GoalCounter > 0) _stinky.GoalCounter--;

        // StinkyPhaseCollect: Stinky::Collect inside radius 20 (any coin type).
        foreach (var c in _coins)
        {
            var candidate = new StinkyCoinCandidate(c.X, c.Y, c.GroundY, c.Collected, c.Kind, c.DisappearCounter);
            if (StinkyRules.ShouldCollectCoin(candidate, _stinky.PosX, _stinky.PosY)) CollectCoin(c);
        }

        var animName = _stinkyPlayer?.CurrentAnimation?.Name ?? string.Empty;
        if (_stinky.State == StinkyActivity.WalkingLeft || _stinky.State == StinkyActivity.WalkingRight)
        {
            if (_cursorTool == ZenTool.Chocolate && !high)
            {
                if (!string.Equals(animName, "anim_idle", StringComparison.OrdinalIgnoreCase))
                    PlayStinkyAnimation("anim_idle", loop: true, 6f);
            }
            else if (!string.Equals(animName, "anim_crawl", StringComparison.OrdinalIgnoreCase))
            {
                PlayStinkyAnimation("anim_crawl", loop: true, 6f);
            }
        }

        var deltaX = _stinky.PosX - _stinky.GoalX;
        var deltaY = _stinky.PosY - _stinky.GoalY;
        var speedY = 0.5f;
        var animRate = high ? 12f : 6f;
        var trackVelocity = StinkyGroundVelocity(animRate);
        var speedX = trackVelocity * 15f;
        if (high)
        {
            speedY = 1.0f;
            speedX = MathF.Max(speedX, 0.5f);
        }
        else if (_cursorTool == ZenTool.Chocolate)
        {
            speedY = 0f;
            speedX = 0f;
        }
        var absDeltaY = MathF.Abs(deltaY);
        var t = Mathf.Clamp((absDeltaY - 20f) / (5f - 20f), 0f, 1f);
        speedY *= 1.0f + (0.2f - 1.0f) * t;

        if (_stinky.State == StinkyActivity.WalkingLeft)
        {
            _stinky.PosX -= speedX;
            if (_stinky.PosX < _stinky.GoalX) _stinky.PosX = _stinky.GoalX;
        }
        else if (_stinky.State == StinkyActivity.WalkingRight)
        {
            _stinky.PosX += speedX;
            if (_stinky.PosX > _stinky.GoalX) _stinky.PosX = _stinky.GoalX;
        }

        if (_stinky.State == StinkyActivity.WalkingLeft || _stinky.State == StinkyActivity.WalkingRight)
        {
            if (MathF.Abs(deltaY) < speedY) _stinky.PosY = _stinky.GoalY;
            else if (deltaY > 0f) _stinky.PosY -= speedY;
            else _stinky.PosY += speedY;

            if (MathF.Abs(deltaX) < 5f && MathF.Abs(deltaY) < 5f) PickStinkyGoal();
            else if (_stinky.GoalCounter == 0) PickStinkyGoal();
        }

        if (_stinky.State == StinkyActivity.TurningLeft && _stinkyPlayer != null && _stinkyPlayer.IsFinished)
        {
            _stinky.State = StinkyActivity.WalkingLeft;
            PlayStinkyAnimation("anim_crawl", loop: true, 6f);
        }
        else if (_stinky.State == StinkyActivity.TurningRight && _stinkyPlayer != null && _stinkyPlayer.IsFinished)
        {
            _stinky.State = StinkyActivity.WalkingRight;
            PlayStinkyAnimation("anim_crawl", loop: true, 6f);
        }

        if (_stinkyPlayer != null && GodotObject.IsInstanceValid(_stinkyPlayer))
        {
            _stinkyPlayer.Speed = animRate / MathF.Max(1f, _stinkyPlayer.Definition?.Fps ?? 20f);
        }
        ApplyStinkyVisual();
    }

    private void WakeStinkyFromTimer()
    {
        if (_stinky == null) return;
        ReleaseSleepingZ();
        if (_stinkyPlayer != null) PlayStinkyAnimation("anim_out", loop: false, 6f);
        _stinky.State = StinkyActivity.WakingUp;
        if (_stinkyPlayer != null) _stinkyPlayer.Speed = 6f / MathF.Max(1f, _stinkyPlayer.Definition?.Fps ?? 20f);
    }

    private float StinkyGroundVelocity(float animRate)
    {
        var def = _stinkyPlayer?.Definition;
        var track = def?.FindTrack("_ground");
        if (track == null || track.Frames.Length < 2) return 0.05f;
        var frame = Mathf.Clamp(_stinkyPlayer!.CurrentGlobalFrame, 0, track.Frames.Length - 2);
        var dis = track.Frames[frame + 1].X - track.Frames[frame].X;
        return dis * 0.01f * animRate;
    }

    private void ApplyStinkyVisual()
    {
        if (_stinky == null || _stinkyPlayer == null || !GodotObject.IsInstanceValid(_stinkyPlayer)) return;
        var right = _stinky.State == StinkyActivity.WalkingRight || _stinky.State == StinkyActivity.TurningLeft;
        if (right)
        {
            _stinkyPlayer.Scale = new Vector2(-0.8f, 0.8f);
            _stinkyPlayer.Position = new Vector2(_stinky.PosX + 69f, _stinky.PosY);
        }
        else
        {
            _stinkyPlayer.Scale = new Vector2(0.8f, 0.8f);
            _stinkyPlayer.Position = new Vector2(_stinky.PosX, _stinky.PosY);
        }
        _stinkyPlayer.ZIndex = 100 + Mathf.RoundToInt(_stinky.PosY - 30f);
        // GridItem::Draw 215-220: highlighted Stinky is an additive white copy at alpha196.
        _stinkyPlayer.SetExtraAdditiveColor(_hoverStinky ? new Color(1f, 1f, 1f, 196f / 255f) : Colors.Black);
        SyncStinkyTrailGhosts();
    }

    private bool StinkyHitTest(Vector2 point)
    {
        if (_stinky == null) return false;
        var canClick = (_cursorTool == ZenTool.Chocolate && !StinkyRules.IsStinkyHighOnChocolate(State!, _clock))
                       || (_cursorTool == null && _stinky.State == StinkyActivity.Sleeping);
        if (!canClick) return false;
        var rect = new Rect2(_stinky.PosX - 6f, _stinky.PosY - 10f, 84f, 90f);
        return rect.HasPoint(point);
    }

    private void ClearEntities()
    {
        foreach (var ti in _toolItems) ti.Destroy();
        _toolItems.Clear();
        foreach (var c in _coins) c.Destroy();
        _coins.Clear();
        foreach (var f in _oneShotFx) if (f.Node != null && GodotObject.IsInstanceValid(f.Node)) f.Node.QueueFree();
        _oneShotFx.Clear();
        DestroyStinky();
        _hoverStinky = false;
    }

    private bool _hoverStinky;
}
