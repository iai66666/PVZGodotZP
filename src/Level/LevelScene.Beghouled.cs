using System;
using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>v1.0.21 Beghouled / Beghouled Twist presentation and input helpers.</summary>
public sealed partial class LevelScene
{
    private bool BeghouledActive => _runtime != null && _runtime.BeghouledActive;

    private ParticleStateLayer? _beghouledScreenFlashLayer;

    /// <summary>PARTICLE_SCREEN_FLASH at RENDER_LAYER_TOP: a dedicated particle layer at
    /// LevelLayerZ.TopParticle (above every plant/zombie, below Fog/HUD, matching the original
    /// 400000 layer). The runtime advances BeghouledScreenFlashes once per Battle tick.</summary>
    private void EnsureBeghouledScreenFlashLayer()
    {
        _beghouledScreenFlashLayer = new ParticleStateLayer
        {
            Name = "BeghouledScreenFlashParticles",
            ZIndex = LevelLayerZ.TopParticle,
            // screen_flash has particleFlags 512 (PARTICLE_FULLSCREEN); the layer skips those
            // emitters unless this is set, so PARTICLE_SCREEN_FLASH is otherwise invisible.
            IncludeFullscreenParticles = true,
            TextureResolver = _assets.Texture,
            Source = () => _runtime != null && _runtime.BeghouledActive
                ? _runtime.BeghouledScreenFlashes : Array.Empty<ParticleEffectState>(),
        };
        AddChild(_beghouledScreenFlashLayer);
    }

    /// <summary>Board::MouseDown for a Beghouled battle: card clicks first (original
    /// SeedPacket::MouseDown intercepts them), otherwise the 8x5 board drag/twist start.</summary>
    private void HandleBeghouledBattleClick(Vector2 position)
    {
        if (!BeghouledActive) return;
        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (CardArtRect(i).Grow(4).HasPoint(WsLeftHud(position)))
            {
                _runtime.BeghouledCardClicked(i);
                return;
            }
        }
        _runtime.BeghouledBoardMouseDown(position);
    }

    /// <summary>The three upgrade cards reuse the real plant card face; only the Beghouled
    /// price (1000/500/250 instead of the adventure prices) differs. Shuffle/Crater are the
    /// two original button packets: seeds.png cels 4 and 3 with no plant illustration.
    /// </summary>
    private CardIdentity BeghouledCardIdentity(BattleCardState card)
    {
        if (_packetRenderer.CardCatalog.TryGet(card.SeedId, out var source))
        {
            return new CardIdentity
            {
                Id = source.Id,
                DisplayNameKey = source.DisplayNameKey,
                TooltipKey = source.TooltipKey,
                FallbackName = source.FallbackName,
                FallbackTooltip = source.FallbackTooltip,
                Cost = card.Cost,
                ShowPrice = source.ShowPrice,
                PacketBackgroundCel = source.PacketBackgroundCel,
                RechargeTicks = source.RechargeTicks,
                IsPlant = source.IsPlant,
                SeedIndex = source.SeedIndex,
                ActorId = source.ActorId,
                ArtKind = source.ArtKind,
                Reanim = source.Reanim,
                Animation = source.Animation,
                AnimTime = source.AnimTime,
                ExtraAnimations = source.ExtraAnimations,
                HiddenAnimTracks = source.HiddenAnimTracks,
                ArtTint = source.ArtTint,
                ArtScaleX = source.ArtScaleX,
                ArtScaleY = source.ArtScaleY,
                ArtOffsetX = source.ArtOffsetX,
                ArtOffsetY = source.ArtOffsetY,
                ActorArtAnimation = source.ActorArtAnimation,
                ActorArtAnimTime = source.ActorArtAnimTime,
                ActorArtCacheScaleX = source.ActorArtCacheScaleX,
                ActorArtCacheScaleY = source.ActorArtCacheScaleY,
                ActorArtCacheWidth = source.ActorArtCacheWidth,
                ActorArtCacheHeight = source.ActorArtCacheHeight,
                ActorArtCacheOriginX = source.ActorArtCacheOriginX,
                ActorArtCacheOriginY = source.ActorArtCacheOriginY,
                ActorArtScaleX = source.ActorArtScaleX,
                ActorArtScaleY = source.ActorArtScaleY,
                ActorArtOffsetX = source.ActorArtOffsetX,
                ActorArtOffsetY = source.ActorArtOffsetY,
                SheetTexture = source.SheetTexture,
                SheetColumn = source.SheetColumn,
                SheetRow = source.SheetRow,
                SheetMaxScale = source.SheetMaxScale,
                ActorArtEvidence = source.ActorArtEvidence,
                ImageFile = source.ImageFile,
                ImageX = source.ImageX,
                ImageY = source.ImageY,
                ImageWidth = source.ImageWidth,
                ImageHeight = source.ImageHeight,
                Source = source.Source,
                Evidence = source.Evidence,
            };
        }
        return new CardIdentity
        {
            Id = card.SeedId,
            Cost = card.Cost,
            ShowPrice = true,
            PacketBackgroundCel = card.SeedId == "BEGHOULED_SHUFFLE" ? 4 : 3,
            ArtKind = CardArtKind.None,
            Source = "beghouled",
        };
    }

    /// <summary>Beghouled seed bank: original bank frame + sun counter, plus the dynamic 0..5
    /// packets. Inactive packets (bought upgrades / Crater with no crater) use the original
    /// percentDark=1, grayness=64 appearance (SeedPacket.cpp 613-655).
    /// </summary>
    private void DrawBeghouledHud(CanvasItem canvas, float bankOffset)
    {
        var bankX = _runtime.SeedBankOffsetX;
        var bank = TransparentEdgeBleed.Load(_assets.Texture("SeedBank.png"), "SeedBank.png", this);
        if (bank != null)
            canvas.DrawTexture(bank, new Vector2(bankX, bankOffset));
        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            var card = _runtime.BattleCards[i];
            var origin = CardArtRect(i).Position;
            var active = _runtime.BeghouledCardActive(i);
            // The shared packet renderer looks prices up by card id (adventure 200/75/125).
            // Beghouled's 1000/500/250 must win, so DrawCost is disabled here and the Pico129
            // digits are drawn below with the Beghouled cost (SeedPacket::Draw always draws it).
            var style = active
                ? (SeedPacketLayout.ResolveStyle(true, _runtime.SpendableSun, card.Cost, false,
                    card.CooldownTicks, card.RechargeTicks, drawCost: true) with { DrawCost = false })
                : new SeedPacketStyle(1f, 64, false);
            _packetRenderer.Draw(canvas, BeghouledCardIdentity(card), origin, 1f, style, _fontPrice);
            DrawBeghouledPrice(canvas, origin, card.Cost);
        }
        if (_fontSun != null)
        {
            var sun = _runtime.Phase == LevelPhase.Battle ? _runtime.Sun : _plan.StartingSun;
            var sunText = Math.Max(sun, 0).ToString(CultureInfo.InvariantCulture);
            _fontSun.DrawCentered(canvas, sunText, new Vector2(bankX + 39f, 73.5f + bankOffset), 1f,
                (SunMoneyIsRed() || _runtime.BeghouledOutOfMoneyFlashOn)
                    ? new Color(1f, 0f, 0f) : Colors.Black);
        }
    }

    /// <summary>RuntimeSeedPacket.DrawCore step 4 price geometry, with the Beghouled cost.</summary>
    private void DrawBeghouledPrice(CanvasItem canvas, Vector2 origin, int cost)
    {
        if (_fontPrice == null || cost < 0) return;
        var text = SeedPacketLayout.CostText(cost);
        var advance = _fontPrice.Measure(text, 1f);
        var originX = SeedPacketLayout.CostOriginX(origin.X, advance, 1f);
        var baselineY = SeedPacketLayout.CostBaselineY(origin.Y, SeedPacketLayout.CostAscent, 1f);
        var bounds = _fontPrice.InkBounds(text, 1f);
        _fontPrice.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top),
            1f, Colors.Black);
    }

    /// <summary>CutScene::AnimateBoard 1153-1174 for the standard day intro (no chooser/sod/
    /// grave/Dave/fog/boss): seed bank Y slides -87..0 at cutscene ticks 4000..4250 and X slides
    /// 0..10 at 4750..6000, both CalcPosition = PvzpAnimateCurve CURVE_EASE_IN_OUT = S(S(t)),
    /// S(t) = 3t² - 2t³. The generic port HUD hides the bank during Intro for every level;
    /// Beghouled draws it explicitly so the original cutscene bank slide is visible.</summary>
    private void DrawBeghouledIntroBank(CanvasItem canvas)
    {
        if (_runtime == null || !BeghouledActive || _runtime.Phase != LevelPhase.Intro) return;
        var t = _runtime.EffectiveCutsceneTick;
        float y;
        if (t <= 4000) y = -87f;
        else if (t >= 4250) y = 0f;
        else y = Mathf.Lerp(-87f, 0f, BeghouledEaseInOut((t - 4000) / 250f));
        float x;
        if (t <= 4750) x = 0f;
        else if (t >= 6000) x = 10f;
        else x = Mathf.Lerp(0f, 10f, BeghouledEaseInOut((t - 4750) / 1250f));
        var bank = TransparentEdgeBleed.Load(_assets.Texture("SeedBank.png"), "SeedBank.png", this);
        if (bank != null) canvas.DrawTexture(bank, new Vector2(x, y));
        if (_fontSun != null)
            _fontSun.DrawCentered(canvas, "0", new Vector2(x + 39f, 73.5f + y), 1f, Colors.Black);
    }

    private static float BeghouledEaseInOut(float t)
    {
        t = Mathf.Clamp(t, 0f, 1f);
        var s = 3f * t * t - 2f * t * t * t;
        return 3f * s * s - 2f * s * s * s;
    }

    /// <summary>Board::UpdateToolTip 3400-3422: Beghouled packet label keys (the tooltip shows
    /// this description, not the plant name).</summary>
    private static string BeghouledTooltipKey(string seedId) => seedId switch
    {
        "REPEATER" => "BEGHOULED_REPEATER_UPGRADE_TOOLTIP",
        "FUME_SHROOM" => "BEGHOULED_FUMESHROOM_UPGRADE_TOOLTIP",
        "TALL_NUT" => "BEGHOULED_TALLNUT_UPGRADE_TOOLTIP",
        "BEGHOULED_SHUFFLE" => "BEGHOULED_SHUFFLE_TOOLTIP",
        "BEGHOULED_CRATER" => "BEGHOULED_CRATER_TOOLTIP",
        _ => string.Empty,
    };

    private static string BeghouledTooltipFallback(string seedId) => seedId switch
    {
        "REPEATER" => "Upgrade all Peashooters into Repeaters",
        "FUME_SHROOM" => "Upgrade all Puff-shrooms into Fume-shrooms",
        "TALL_NUT" => "Upgrade all Wall-nuts into Tall-nuts",
        "BEGHOULED_SHUFFLE" => "Drag plants",
        "BEGHOULED_CRATER" => "Fill in the craters",
        _ => string.Empty,
    };

    /// <summary>Board::DrawProgressMeter 6621-6625: Beghouled replaces the flag/plaque text
    /// with "score/75 MATCHES" in the original gold (224,187,98) at meter centre.
    /// </summary>
    private void DrawBeghouledMatchLabel(CanvasItem canvas)
    {
        // v1.0.28 M02: 1051 Board::DrawProgressMeter 6696-6701 + 6756: the match string is
        // StrFormat("%d / %d %s", score, 75, [MATCHES]), DwarvenTodcraft12, colour (224,187,98),
        // drawn at (679, 589) BEFORE the LEVEL PROGRESS plaque. TodDrawString y is the baseline
        // (ZombiquariumScene.Draw 663-668 already uses the same baseline-589 convention); the old
        // port centred an 18px ink box at y=594.5, overlaying the localized plaque text, and
        // omitted the source spaces around '/'.
        var font = _loc.IsChinese
            ? _assets.Font("cn12") ?? _fontSmall ?? _fontHint ?? _fontSun
            : _assets.Font("DwarvenTodcraft12") ?? _fontSmall ?? _fontHint ?? _fontSun;
        if (font == null) return;
        // v1.0.28 M22: CN_V2 reference f_tour_53 shows the bottom label 『宝石迷阵 0/75 比赛』;
        // the port's cn_shared MATCHES string is 『达成』 (a different CN localisation), so use
        // the CN_V2 wording for the in-level label. EN keeps [MATCHES] = Matches.
        var matchesWord = _loc.IsChinese ? "比赛" : _loc.Text("MATCHES", "Matches");
        var text = $"{_runtime.BeghouledScore} / 75 {matchesWord}";
        DrawFontBaselineCentered(canvas, font, text, 679f, 589f, 1f,
            new Color(224f / 255f, 187f / 255f, 98f / 255f));
    }

    /// <summary>Challenge::DrawBeghouled 2087-2120: IMAGE_CRATER cel 1 at (gridX-8, gridY+40)
    /// for every eaten cell, then the original rotating 2x2 Twist overlay (alpha 128).
    /// </summary>
    private void DrawBeghouledCratersAndOverlay(CanvasItem canvas, int row)
    {
        var crater = _assets.Texture("crater.png");
        if (crater != null)
        {
            var celWidth = crater.GetWidth() / 2f;
            var celHeight = crater.GetHeight();
            for (var x = 0; x < 8; x++)
            {
                if (!_runtime.BeghouledCraterAt(x, row)) continue;
                var pos = new Vector2(BoardGeometry.GridToPixelX(x) - 8f,
                    BoardGeometry.GridToPixelY(x, row, _plan.Terrain) + 40f);
                canvas.DrawTextureRectRegion(crater, new Rect2(pos, new Vector2(celWidth, celHeight)),
                    new Rect2(celWidth, 0f, celWidth, celHeight));
            }
        }
        if (_runtime.BeghouledTwist && _runtime.BeghouledHoverX >= 0 && _runtime.BeghouledHoverY == row)
        {
            // Original Challenge::DrawBeghouled 2100-2117: IMAGE_BEGHOULED_TWIST_OVERLAY
            // (177x177, images/Beghouled_Twist_overlay.png extracted from the 1051 CN main.pak,
            // SHA256 verified) centered at (GridX+80, GridY+100), 1x scale, rotated
            // -mMainCounter%1000 * 2*PI*0.001 and drawn with Color(255,255,255,128).
            // BltMatrix with center=true maps source [-w/2..w/2] through this transform.
            var pointer = _runtime.BeghouledPointer;
            var pointerOnCoin = _runtime.BeghouledPointerHitsCoinOrSun() ||
                (_runtime.LevelAwardActive && LevelAwardHitRect().HasPoint(pointer));
            var overlay = _assets.Texture("Beghouled_Twist_overlay.png");
            if (overlay != null && !pointerOnCoin)
            {
                var center = new Vector2(BoardGeometry.GridToPixelX(_runtime.BeghouledHoverX) + 80f,
                    BoardGeometry.GridToPixelY(_runtime.BeghouledHoverX, row, _plan.Terrain) + 100f);
                // v1.0.28 M04: 1051 Challenge::DrawBeghouled 2351-2366 rotates the twist overlay by
                // -mMainCounter * 2*PI * 0.01f (EN1051 Challenge.cpp:2361), i.e. one full turn every
                // 100 ticks (1 s). The old port used 0.001f (10 s per turn), 10x too slow. Modulo 100
                // is rotation-equivalent and avoids float drift; mMainCounter is BattleTick.
                var rotation = -((_runtime.BattleTick % 100) * 2f * MathF.PI * 0.01f);
                canvas.DrawSetTransform(center, rotation, Vector2.One);
                canvas.DrawTexture(overlay,
                    new Vector2(-overlay.GetWidth() * 0.5f, -overlay.GetHeight() * 0.5f),
                    new Color(1f, 1f, 1f, 128f / 255f));
                canvas.DrawSetTransform(Vector2.Zero);
            }
        }
    }
}
