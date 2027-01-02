using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.0.28 I,Zombie presentation: per-row brain layers (normal on the plant render
/// order, squished on the grave order), custom zombie seed-bank HUD (packet_0 background +
/// ReanimatorCache-style zombie thumbnails + price + sun), board/card click routing and the
/// Puzzle-page record/navigation glue.</summary>
public sealed partial class LevelScene
{
    private const string IZombieSelectPage = "puzzle";
    private LevelDrawLayer[]? _izombieBrainLayers;
    private LevelDrawLayer[]? _izombieSquishedBrainLayers;
    private LevelDrawLayer[]? _izombieBrainAdditiveLayers;
    private int _izombieStreakPersisted;
    private bool _izombieWasAlreadyBeaten;
    // Evidence-only automation: --izombie-auto-dave clicks through the IZ1 Dave lines every
    // 45 rendered frames and logs frame/phase/timeline/bank so the 2200..2203 dialogue and the
    // post-dialogue HUD appearance can be verified at real 1x. No gameplay effect otherwise.
    private bool _izombieAutoDave;
    private int _izombieAutoDaveFrames;
    // v1.1.0 evidence-only 1x demo (real window): --izombie-demo=preview|chew|squish
    // --izombie-demo-out=<dir>. Drives the same runtime cursor/placement/brain paths and saves
    // viewport frames at scheduler events. No gameplay effect unless the flag is present.
    private bool _izombieDemoInit;
    private string _izombieDemoMode = string.Empty;
    private string _izombieDemoOut = string.Empty;
    private int _izombieDemoStage;
    private bool _izombieDemoFlag1, _izombieDemoFlag2;
    private readonly HashSet<string> _izombieDemoShots = new();
    private readonly List<(string Name, int AtFrame)> _izombieDemoPendingShots = new();
    private int _izombieDemoPhase;
    private int _izombieDemoPhaseFrame;

    private bool IsIZombieDefinition => _runtime != null && _runtime.IZombieActive;

    /// <summary>Original gChallengeDefs.mChallengeName key for I,Zombie P-IZ levels.</summary>
    public static string IZombieNameKey(string? levelId)
    {
        if (string.Equals(levelId, "izombie-endless", StringComparison.OrdinalIgnoreCase)) return "I_ZOMBIE_ENDLESS";
        if (levelId != null && levelId.StartsWith("izombie-", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(levelId.AsSpan("izombie-".Length), out var n) && n >= 1 && n <= 9) return $"I_ZOMBIE_{n}";
        return string.Empty;
    }

    private void EnsureIZombieLayers()
    {
        if (_plan.MinigameMode != "izombie") return;
        _izombieBrainLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        _izombieSquishedBrainLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        _izombieBrainAdditiveLayers = new LevelDrawLayer[BoardGeometry.MaxRows];
        var brain = _assets.Texture("Brain.png");
        // v1.1.10 (corrected): source additive flash = ORIGINAL Brain.png texture ×
        // Color(255,255,255,clamp(counter*3)) with BlendMode Add. Graphics::DrawImageF passes
        // mColorizeImages ? mColor : White and MemoryImage::AdditiveBlt only multiplies colour
        // (it does not whiten the image; only Reanimation FILTER_EFFECT_WHITE replaces pixels).
        GD.Print($"IZ brain texture native={(brain?.GetWidth() ?? -1)}x{(brain?.GetHeight() ?? -1)} additive=originalRGB+alpha filter=Nearest");
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
        {
            var rowCopy = row;
            var normal = new LevelDrawLayer
            {
                Name = $"IZombieBrainLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                // GridItem::mRenderOrder = MakeRenderOrder(PLANT,row,0); plant slot draws it.
                ZIndex = RowBandZ.Plant(row),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawIZombieBrainRow(canvas, rowCopy, brain, false),
            };
            _entityLayer.AddChild(normal);
            _izombieBrainLayers[row] = normal;
            var additive = new LevelDrawLayer
            {
                Name = $"IZombieBrainAdditiveLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                ZIndex = RowBandZ.Plant(row),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
                DrawAction = canvas => DrawIZombieBrainAdditiveRow(canvas, rowCopy, brain),
            };
            _entityLayer.AddChild(additive);
            _izombieBrainAdditiveLayers[row] = additive;
            var squished = new LevelDrawLayer
            {
                Name = $"IZombieSquishedBrainLayer_{row}",
                MouseFilter = MouseFilterEnum.Ignore,
                Size = new Vector2(ReferenceWidth, ReferenceHeight),
                // IZombieSquishBrain: mRenderOrder = MakeRenderOrder(GRAVE_STONE,row,0).
                ZIndex = RowBandZ.Grave(row),
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
                DrawAction = canvas => DrawIZombieBrainRow(canvas, rowCopy, brain, true),
            };
            _entityLayer.AddChild(squished);
            _izombieSquishedBrainLayers[row] = squished;
        }
    }

    private void DrawIZombieBrainRow(CanvasItem canvas, int row, Texture2D? texture, bool squished)
    {
        if (texture is null || _runtime is null || !_runtime.IZombieActive) return;
        var brains = _runtime.IZombieBrains;
        for (var i = 0; i < brains.Count; i++)
        {
            var brain = brains[i];
            if (brain.Row != row) continue;
            if (squished)
            {
                // GridItem::DrawIZombieBrain 112-115: SQUISHED draws the brain at y+20 scaled (1,0.25).
                if (!brain.Alive && brain.Squished)
                    canvas.DrawTextureRect(texture,
                        new Rect2(brain.X, brain.Y + 20f, texture.GetWidth(), texture.GetHeight() * 0.25f), false);
                continue;
            }
            if (!brain.Alive) continue;
            // 118-125: while the EAT_ALL_BRAINS advice is on screen the brain is drawn with
            // GetFlashingColor(mMainCounter,75) (ColorizeImages).
            var modulate = Colors.White;
            if (_runtime.BoardAdviceKey == "ADVICE_I_ZOMBIE_EAT_ALL_BRAINS" &&
                _runtime.BoardAdviceTicksRemaining > 0)
            {
                var gray = WhackTutorialRules.FlashGray(_runtime.BattleTick, 75) / 255f;
                modulate = new Color(gray, gray, gray, 1f);
            }
            // Source DrawImageF(Brain, mPosX, mPosY): top-left anchored native 32x31, no scaling.
            canvas.DrawTexture(texture, new Vector2(brain.X, brain.Y), modulate);
            // v1.1.10 v116-awards: I,Zombie brain health display when the plant-health overlay is on.
            DrawIZombieBrainHealth(canvas, brain);
        }
    }


    /// <summary>GridItem::DrawIZombieBrain 126-134: when mTransparentCounter>0 the brain is drawn
    /// a second time with DRAWMODE_ADDITIVE and Color(255,255,255,ClampInt(counter*3,0,255)).
    /// This row layer uses additive blend and is inserted after the normal brain layer.</summary>
    private void DrawIZombieBrainAdditiveRow(CanvasItem canvas, int row, Texture2D? texture)
    {
        if (texture is null || _runtime is null || !_runtime.IZombieActive) return;
        var brains = _runtime.IZombieBrains;
        for (var i = 0; i < brains.Count; i++)
        {
            var brain = brains[i];
            if (brain.Row != row || !brain.Alive || brain.Squished || brain.TransparentCounter <= 0) continue;
            var alpha = Mathf.Clamp(brain.TransparentCounter * 3, 0, 255) / 255f;
            // Source GridItem::DrawIZombieBrain 126-134: DRAWMODE_ADDITIVE + SetColorizeImages(true)
            // + Color(255,255,255,clamp(counter*3,0,255)) then DrawImageF(IMAGE_BRAIN) — the
            // ORIGINAL texture multiplied by alpha only (colorizeImages is a colour multiply, not
            // a white replacement). Layer material is BlendMode Add. The old bug was the constant
            // TransparentCounter (stuck ~24 → always-on additive), not the colour formula.
            canvas.DrawTexture(texture, new Vector2(brain.X, brain.Y), new Color(1f, 1f, 1f, alpha));
        }
    }
    private void SyncIZombieViews()
    {
        if (_izombieBrainLayers is null) return;
        foreach (var layer in _izombieBrainLayers) layer.QueueRedraw();
        if (_izombieBrainAdditiveLayers is not null)
            foreach (var layer in _izombieBrainAdditiveLayers) layer.QueueRedraw();
        if (_izombieSquishedBrainLayers is not null)
            foreach (var layer in _izombieSquishedBrainLayers) layer.QueueRedraw();
    }

    private Rect2 IZombieCardRect(int slot, float bankOffset)
    {
        var count = Math.Max(1, _runtime!.BattleCards.Count);
        // CutScene / CancelIntro bank X: standard banks are at x=10 once Battle starts.
        var bankSlide = _runtime.SeedBankOffsetX - SeedBankX;
        return new Rect2(SeedPacketX(slot, count) + bankSlide, SeedPacketY + bankOffset,
            SeedPacketWidth, SeedPacketHeight);
    }

    /// <summary>Zombie packet card art: packet_0 frame + cached idle zombie thumbnail (original
    /// ReanimatorCache::DrawCachedZombie in SeedPacket::Draw), dimmed while inactive or
    /// unaffordable, black Pico129 price; the bank sun number turns red on the 70-tick
    /// mOutOfMoneyCounter flash.</summary>
    private void DrawIZombieHud(CanvasItem canvas, float bankOffset)
    {
        var bankX = _runtime!.SeedBankOffsetX;
        var bank = TransparentEdgeBleed.Load(_assets.Texture("SeedBank.png"), "SeedBank.png", this);
        if (bank != null)
            canvas.DrawTexture(bank, new Vector2(bankX, bankOffset));
        var cards = _runtime.BattleCards;
        var extraWidth = SeedBankExtraWidth(Math.Max(1, cards.Count));
        if (extraWidth > 0 && bank != null)
        {
            var source = new Rect2(446 - extraWidth - 12, 0, extraWidth + 12, 87);
            canvas.DrawTextureRectRegion(bank,
                new Rect2(bankX + 446 - 12, bankOffset, extraWidth + 12, 87), source);
        }
        // v1.1.0: the zombie packets are real CardCatalog identities (cards.json) drawn by
        // RuntimeSeedPacketRenderer exactly like SeedPacket::Draw: IMAGE_SEEDS cel 2 (or the
        // identity's PacketBackgroundCel), cached-zombie art from the 200x210 ReanimatorCache
        // frame scaled by the source aScale/aOffset, grayness/percentDark and Pico129 price.
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var card = cards[slot];
            var art = IZombieCardRect(slot, bankOffset);
            var selected = _runtime.IZombieSelectedSlot == slot;
            // v1.3.0 v130-price-display: 1051 SeedPacket::Draw 618 GetCurrentPlantCost(zombie
            // seed) = Plant::GetCost table (no accelerated pricing in I,Zombie) = the same
            // card.Cost the IZ click handler charges. Use the runtime cost function for both the
            // grayness check and the printed price (displayCostOverride) so data and charge agree.
            var liveCost = _runtime.GetCurrentPlantCost(card);
            var style = _runtime.Phase == LevelPhase.Battle
                ? SeedPacketPresentation.BattleStyle(true, _runtime.SpendableSun, liveCost, selected,
                    card.CooldownTicks, card.RechargeTicks, drawCost: true)
                : SeedPacketPresentation.CutsceneStyle(_runtime.SeedBankCutsceneDarken, true);
            if (_packetRenderer.CardCatalog.Contains(card.SeedId))
            {
                _packetRenderer.Draw(canvas, card.SeedId, art.Position, 1f, style, _fontPrice,
                    displayCostOverride: liveCost);
            }
            else
            {
                GD.PrintErr($"LEVEL izombie HUD missing card identity seed={card.SeedId}");
            }
        }
        if (_fontSun != null)
        {
            // Before Battle the bank shows the raw level startingSun (150); Battle reads the
            // live wallet like Board::SeedBank::Draw.
            var sun = _runtime.Phase == LevelPhase.Battle
                ? Math.Max(_runtime.Sun, 0) : Math.Max(_plan.StartingSun, 0);
            var red = _runtime.IZombieOutOfMoneyCounter > 0;
            _fontSun.DrawCentered(canvas, sun.ToString(CultureInfo.InvariantCulture),
                new Vector2(bankX + 39f, 73.5f + bankOffset), 1f, red ? Colors.Red : Colors.Black);
        }
    }

    private void HandleIZombieBattleClick(Vector2 position)
    {
        if (_runtime!.IZombieHasSelection)
        {
            _runtime.IZombieBoardClick(position);
            return;
        }
        var bankOffset = _runtime.SeedBankSlideOffsetY;
        if (bankOffset <= -86.5f) return;
        var click = WsLeftHud(position);
        for (var i = 0; i < _runtime.BattleCards.Count; i++)
        {
            if (IZombieCardRect(i, bankOffset).Grow(2f).HasPoint(click))
            {
                _runtime.IZombieCardClicked(i);
                return;
            }
        }
    }

    /// <summary>Original UpdatePlayerProfileForFinishingLevel for the I,Zombie modes:
    /// IZ1..9 increment mChallengeRecords[index] (>=1 = trophy); ENDLESS never becomes beaten,
    /// it stores the best completed-stage streak. Nothing else on the adventure profile is
    /// touched (the mode never advances the adventure).</summary>
    private bool PersistIZombieCompletion(string source)
    {
        _awardSaveFailed = false;
        var key = _definition.Id;
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var before = UserProfileStore.GetChallengeRecord(profile, key);
            _izombieWasAlreadyBeaten = before > 0;
            if (_runtime!.IsIZombieEndless)
            {
                var streak = Math.Max(0, _runtime.IZombieClearedStages);
                UserProfileStore.ApplyChallengeRecord(profile, key, streak, ChallengeRecordUpdate.Maximum);
                _izombieWasAlreadyBeaten = false;
                _izombieStreakPersisted = Math.Max(_izombieStreakPersisted, streak);
            }
            else
            {
                UserProfileStore.ApplyChallengeRecord(profile, key, 1, ChallengeRecordUpdate.Add);
                // v1.2.1: 1051 UpdatePlayerProfileForFinishingLevel 1403-1422 — a first-time
                // I, Zombie clear sets the separate mHasNewIZombie flag (I_ZOMBIE_3 before
                // AdventureFinished is excluded; replays and ENDLESS never set it). The Puzzle
                // page constructor consumes it and plays SetUnlockChallengeIndex(IZ).
                if (ChallengeMenuCatalog.MarksNewIZombie(key, profile.AdventureFinished, before))
                    profile.HasNewIZombie = true;
            }
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _awardSavedLevel = profile.Level;
            _awardSavedAdventureFinished = profile.AdventureFinished;
            _awardCompletionPersisted = true;
            _awardNextLevelId = string.Empty;
            GD.Print($"LEVEL izombie COMPLETION saved source={source} key={key} recordBefore={before} " +
                     $"clearedStages={_runtime.IZombieClearedStages} alreadyBeaten={_izombieWasAlreadyBeaten} " +
                     $"adventureLevel={profile.Level} adventureFinished={profile.AdventureFinished} " +
                     $"noAdventureAdvance=true path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            return true;
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            GD.PrintErr($"LEVEL izombie COMPLETION save failed source={source}: {exception.Message}");
            return false;
        }
    }

    /// <summary>Called right after PersistLevelCompletion for a Won IZ1..9 board. First clear
    /// (trophy) keeps the native GOT_TROPHY AwardScreen; a replay (money bag award coin) goes
    /// straight back to the Puzzle page like LawnApp::CheckForGameEnd 1468-1484.</summary>
    private void ContinueIZombieAfterWin(string source)
    {
        if (!IsIZombieDefinition || _runtime!.IsIZombieEndless) return;
        if (!_izombieWasAlreadyBeaten)
        {
            GD.Print($"LEVEL izombie first trophy source={source} key={_definition.Id} -> GOT_TROPHY AwardScreen");
            return;
        }
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested) return;
        _awardNextLevelRequested = true;
        GD.Print($"LEVEL izombie replay source={source} key={_definition.Id} -> Puzzle page (no AwardScreen)");
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        _audio.StopMusic(0.2f);
        if (_selfTest || !IsInsideTree()) return;
        CallDeferred(nameof(ReturnAfterIZombieWinNoAward));
    }

    private void ReturnAfterIZombieWinNoAward()
    {
        if (!IsInsideTree() || _runtime == null || _runtime.Phase != LevelPhase.Won) return;
        ReturnToIZombieSelectPage("replay-no-award");
    }

    private void ReturnToIZombieSelectPage(string source)
    {
        GD.Print($"LEVEL izombie RETURN source={source} page={IZombieSelectPage}");
        ChallengeMenuRoute.ReturnToSelectPage(IZombieSelectPage);
    }

    /// <summary>ENDLESS streak persistence while the run continues: every completed stage
    /// (the 500-tick FadeOutLevel advice window uses mSurvivalStage+1) raises
    /// RecordChallenge(izombie-endless, completed, Maximum) (PuzzleSaveStreak 5061-5073).</summary>
    private Sprite2D? _izCursorSprite;
    private Sprite2D? _izPreviewSprite;
    private string _izCursorArtKey = string.Empty;
    private Texture2D? _izCursorTexture;
    private Vector2 _izCursorNativeSize = new(200f, 210f);

    /// <summary>v1.1.0 CursorObject::Draw / CursorPreview::Draw for I,Zombie zombie seeds.
    /// 1051: the held seed uses Plant::DrawSeedType -> ReanimatorCache::DrawCachedZombie
    /// (200x210 cached zombie frame, PvZ-Portable ReanimationLawn.cpp / Mewnojs
    /// ReanimatorCache.MakeCachedZombieFrame) at IZ offsets: cursor origin mouse-(25,35) +
    /// DrawSeedType(-10, PlantDrawHeightOffset-10-15) + IZ(-55,-70) = mouse+(-90,-130) for
    /// PlantDrawHeightOffset 0; grid preview at GridToPixel + (-49, heightOffset-78), Gargantuar
    /// -30 more, tinted Color(255,255,255,100). Preview only exists when CanPlantAt==OK (no red
    /// highlight in 1051); invalid cells simply hide it, the held cursor stays.</summary>
    private void UpdateIZombieCursorPreview()
    {
        if (_runtime == null || !_runtime.IZombieActive)
        {
            if (_izCursorSprite is not null) _izCursorSprite.Visible = false;
            if (_izPreviewSprite is not null) _izPreviewSprite.Visible = false;
            return;
        }
        if (_plantCursorLayer == null || _plantPreviewLayer == null) return;
        if (_izCursorSprite is null)
        {
            _izCursorSprite = new Sprite2D
            {
                Name = "IZombieCursorGhost", Centered = false, Visible = false,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            };
            _plantCursorLayer.AddChild(_izCursorSprite);
        }
        if (_izPreviewSprite is null)
        {
            _izPreviewSprite = new Sprite2D
            {
                Name = "IZombieGridPreview", Centered = false, Visible = false,
                TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            };
            _plantPreviewLayer.AddChild(_izPreviewSprite);
        }
        var slot = _runtime.IZombieSelectedSlot;
        var active = !_paused && _runtime.Phase == LevelPhase.Battle && !_runtime.HouseEntryActive &&
                     _runtime.LevelAwardFadeAlpha <= 0.001f && slot >= 0 && slot < _runtime.BattleCards.Count &&
                     _runtime.SeedBankSlideOffsetY > -70f;
        if (!active)
        {
            _izCursorSprite.Visible = false;
            _izPreviewSprite.Visible = false;
            return;
        }
        var card = _runtime.BattleCards[slot];
        var key = card.SeedId;
        if (!string.Equals(_izCursorArtKey, key, StringComparison.Ordinal))
        {
            _izCursorArtKey = key;
            _izCursorTexture = null;
            if (_packetRenderer.CardCatalog.TryGet(card.SeedId, out var identity) &&
                _packetRenderer.TryGetCardArt(identity, out var art) && art.HasPlant)
            {
                _izCursorTexture = art.HighResolutionFrame ?? art.NativeFrame;
                _izCursorNativeSize = new Vector2(Math.Max(1, art.NativeWidth), Math.Max(1, art.NativeHeight));
            }
        }
        if (_izCursorTexture is null)
        {
            _izCursorSprite.Visible = false;
            _izPreviewSprite.Visible = false;
            return;
        }
        var mouse = _demoPointer ?? GetLocalMousePosition();
        if (!WsSpan().HasPoint(mouse))
        {
            _izCursorSprite.Visible = false;
            _izPreviewSprite.Visible = false;
            return;
        }
        _izCursorSprite.Texture = _izCursorTexture;
        _izCursorSprite.Scale = _izCursorNativeSize / new Vector2(_izCursorTexture.GetWidth(), _izCursorTexture.GetHeight());
        _izCursorSprite.Position = mouse + new Vector2(-25f, -35f) + new Vector2(-65f, -95f);
        _izCursorSprite.Modulate = Colors.White;
        _izCursorSprite.Visible = true;
        // CursorPreview::Update: grid only inside the board; visible iff CanPlantAt == OK.
        var gridX = -1;
        var gridY = -1;
        var pointerBoardBottom = _plan.Terrain is TerrainKind.Pool or TerrainKind.Fog
            ? BoardY + _plan.Rows * BoardGeometry.RowHeightPool
            : BoardY + _plan.Rows * CellHeight;
        if (mouse.X >= BoardX && mouse.X < BoardX + BoardGeometry.Columns * CellWidth &&
            mouse.Y >= BoardY && mouse.Y < pointerBoardBottom)
        {
            gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(mouse.X));
            gridY = BoardGeometry.PixelToGridY((int)mouse.X, (int)MathF.Floor(mouse.Y), _plan.Terrain, _plan.Rows);
        }
        if (gridX >= 0 && gridY >= 0 && gridY < _plan.Rows &&
            IZombieRules.CanPlaceZombie(_plan.Id, card.SeedId, gridX))
        {
            _izPreviewSprite.Texture = _izCursorTexture;
            _izPreviewSprite.Scale = _izCursorNativeSize / new Vector2(_izCursorTexture.GetWidth(), _izCursorTexture.GetHeight());
            var offsetY = string.Equals(card.SeedId, "GARGANTUAR", StringComparison.OrdinalIgnoreCase) ? -108f : -78f;
            var cell = new Vector2(BoardGeometry.GridToPixelX(gridX),
                BoardGeometry.GridToPixelY(gridX, gridY, _plan.Terrain)) + new Vector2(-49f, offsetY);
            _plantPreviewLayer.ZIndex = PlantPreviewZForRow(gridY);
            _izPreviewSprite.Position = cell;
            _izPreviewSprite.Modulate = new Color(1f, 1f, 1f, 100f / 255f);
            _izPreviewSprite.Visible = true;
        }
        else
        {
            _izPreviewSprite.Visible = false;
        }
    }
    private void TickIZombieDemo()
    {
        if (!_izombieDemoInit)
        {
            _izombieDemoInit = true;
            foreach (var raw in OS.GetCmdlineUserArgs())
            {
                if (raw.StartsWith("--izombie-demo=", StringComparison.Ordinal))
                    _izombieDemoMode = raw["--izombie-demo=".Length..].Trim().ToLowerInvariant();
                else if (raw.StartsWith("--izombie-demo-out=", StringComparison.Ordinal))
                    _izombieDemoOut = raw["--izombie-demo-out=".Length..].Trim();
            }
            if (_izombieDemoMode.Length > 0 && _izombieDemoOut.Length > 0)
            {
                System.IO.Directory.CreateDirectory(_izombieDemoOut);
                GD.Print($"IZDEMO begin mode={_izombieDemoMode} out={_izombieDemoOut} timeScale={Engine.TimeScale:F2}");
            }
        }
        if (_izombieDemoMode.Length == 0 || _runtime == null || _izombieDemoOut.Length == 0) return;
        IZDemoFlushShots();
        if (_izombieDemoMode == "chew" && _runtime.Phase != LevelPhase.Battle && _izombieDemoPhase >= 2)
        {
            TickIZombieChewAwardFlow();
            return;
        }
        if (_runtime.Phase != LevelPhase.Battle) return;
        var bt = _runtime.BattleTick;
        switch (_izombieDemoMode)
        {
            case "preview":
                if (bt >= 20 && !_izombieDemoFlag1) { _runtime.IZombieCardClicked(0); _izombieDemoFlag1 = true; }
                if (_izombieDemoFlag1 && !_izombieDemoFlag2)
                {
                    _demoPointer = IZDemoCellPoint(IZombieRules.ColumnLimit(_plan.Id), 2);
                    _izombieDemoFlag2 = true;
                }
                if (bt >= 55) IZDemoShotOnce("iz_preview_valid");
                if (bt >= 80 && _izombieDemoStage == 0)
                {
                    _demoPointer = IZDemoCellPoint(0, 2); // invalid: left of the red line -> no grid preview
                    _izombieDemoStage = 1;
                }
                if (bt >= 110)
                {
                    _demoPointer = null;
                    IZDemoShotOnce("iz_preview_invalid");
                    if (_izombieDemoShots.Contains("iz_preview_invalid")) IZDemoQuit();
                }
                break;
            case "chew":
                if (bt >= 12) IZDemoShotOnce("iz_battle_initial");
                if (bt >= 24 && _izombieDemoStage == 0)
                {
                    IZDemoKillPlants();
                    _izombieDemoStage = 1;
                }
                if (_izombieDemoStage >= 1 && _izombieDemoStage <= 5 && bt >= 40 + (_izombieDemoStage - 1) * 8)
                {
                    var rows = new[] { 2, 0, 1, 3, 4 };
                    var row = rows[_izombieDemoStage - 1];
                    if (_runtime.IZombieScore >= _izombieDemoStage - 1 && _runtime.IZombieScore < 5 &&
                        _runtime.IZombieSelectedSlot < 0 && !_runtime.LevelAwardActive)
                    {
                        GrantIZombieSun(100);
                        var slot = IZDemoCardSlot("ZOMBIE");
                        if (slot >= 0)
                        {
                            _runtime.IZombieCardClicked(slot);
                            if (_runtime.IZombieSelectedSlot == slot)
                                _runtime.IZombieBoardClick(IZDemoCellPoint(IZombieRules.ColumnLimit(_plan.Id) + 1, row));
                        }
                        _izombieDemoStage++;
                    }
                }
                foreach (var brain in _runtime.IZombieBrains)
                {
                    if (brain.Alive && brain.TransparentCounter > 0)
                    {
                        IZDemoShotOnce("iz_brain_chew");
                        break;
                    }
                }
                if (_runtime.IZombieScore >= 1) IZDemoShotOnce("iz_brain_score1");
                if (_runtime.IZombieScore >= 5 && _runtime.LevelAwardActive) IZDemoShotOnce("iz_award");
                if (_izombieDemoShots.Contains("iz_award") && _izombieDemoPhase == 0)
                {
                    _izombieDemoPhase = 1;
                    GD.Print($"IZDEMO award dropped reward={_runtime.AwardScreenReward?.EffectiveKind} " +
                             $"labelIfWon={AwardPrimaryLabelForDisplay(_runtime.AwardScreenReward)} adventure={_runtime.IsAdventureMode}");
                }
                if (_izombieDemoPhase == 1 && _runtime.LevelAwardActive && _runtime.LevelAwardLanded &&
                    _runtime.CollectLevelAward())
                {
                    _izombieDemoPhase = 2;
                    GD.Print($"IZDEMO award collected tick={_runtime.BattleTick}");
                }
                break;
            case "chewflash":
                if (bt >= 24 && _izombieDemoStage == 0)
                {
                    IZDemoKillPlants();
                    GrantIZombieSun(100);
                    var slot = IZDemoCardSlot("ZOMBIE");
                    if (slot >= 0)
                    {
                        _runtime.IZombieCardClicked(slot);
                        if (_runtime.IZombieSelectedSlot == slot)
                            _runtime.IZombieBoardClick(IZDemoCellPoint(IZombieRules.ColumnLimit(_plan.Id) + 1, 2));
                    }
                    _izombieDemoStage = 1;
                }
                if (_izombieDemoStage == 1)
                {
                    foreach (var brain in _runtime.IZombieBrains)
                    {
                        if (!brain.Alive || brain.TransparentCounter <= 0) continue;
                        // The eating zombie covers the brain in the 1x frame; remove the scripted
                        // eater right after the first bite so the additive flash (counter*3,
                        // 25-tick decay) is visible in the capture. No gameplay effect otherwise.
                        IZDemoKillZombies();
                        GD.Print("IZDEMO chewflash kill eater after first bite (scripted visual proof only)");
                        IZDemoShotOnce("iz_brain_additive");
                        _izombieDemoStage = 2;
                        break;
                    }
                }
                if (_izombieDemoStage == 2 && _izombieDemoShots.Contains("iz_brain_additive")) IZDemoQuit();
                break;
            case "squish":
                if (bt >= 12) IZDemoShotOnce("iz_battle_initial");
                if (bt >= 24 && _izombieDemoStage == 0)
                {
                    IZDemoKillPlants();
                    GrantIZombieSun(400);
                    var slot = IZDemoCardSlot("GARGANTUAR");
                    if (slot >= 0)
                    {
                        _runtime.IZombieCardClicked(slot);
                        if (_runtime.IZombieSelectedSlot == slot)
                            _runtime.IZombieBoardClick(IZDemoCellPoint(IZombieRules.ColumnLimit(_plan.Id) + 1, 1));
                    }
                    _izombieDemoStage = 1;
                }
                if (_izombieDemoStage >= 1 && _runtime.Phase == LevelPhase.Battle)
                {
                    if (_bridge is ActorSceneBridge sc)
                    {
                        foreach (var snap in sc.SnapshotActors())
                        {
                            if (!snap.IsZombie || !snap.IsAlive) continue;
                            var st = sc.TryGetActorState(snap.Handle);
                            if (st is null || st.Definition.LegacyId != "GARGANTUAR") continue;
                            if (st.State == GargantuarComponent.StateSmashing) IZDemoShotOnce("iz_garg_smash");
                            if (st.State == GargantuarComponent.StateSmashing && st.GargantuarAnimationTime >= 0.64f)
                                IZDemoShotOnce("iz_garg_squished");
                        }
                    }
                    // Wait for BOTH queued captures (the 2-frame lag used to let the smash shot
                    // alone satisfy this and quit before iz_garg_squished was flushed).
                    if (_izombieDemoShots.Contains("iz_garg_smash") &&
                        _izombieDemoShots.Contains("iz_garg_squished") &&
                        _runtime.IZombieBrains.Any(b => b.Row == 1 && b.Squished)) IZDemoQuit();
                }
                break;
        }
    }

    /// <summary>Evidence flow after the IZ first-clear trophy is collected: wait for Phase.Won,
    /// let the 180-tick AwardScreen fade finish, capture the AwardScreen (primary label), then
    /// invoke the real primary-button click at its displayed rect and log the route.</summary>
    private void TickIZombieChewAwardFlow()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Won) return;
        if (_izombieDemoPhase == 2)
        {
            _izombieDemoPhase = 3;
            _izombieDemoPhaseFrame = _frames;
            GD.Print($"IZDEMO AWARDSCREEN entered reward={_runtime.AwardScreenReward?.EffectiveKind} " +
                     $"label={AwardPrimaryLabelForDisplay(_runtime.AwardScreenReward)} adventure={_runtime.IsAdventureMode} " +
                     $"menuVisible={AwardMainMenuVisible}");
        }
        if (_izombieDemoPhase == 3 && _frames >= _izombieDemoPhaseFrame + 210)
            IZDemoShotOnce("iz_award_screen");
        if (_izombieDemoPhase == 3 && _izombieDemoShots.Contains("iz_award_screen"))
        {
            _izombieDemoPhase = 4;
            var rect = AwardPrimaryRectFor(_runtime.AwardScreenReward);
            GD.Print($"IZDEMO award primary click center=({rect.GetCenter().X:F0},{rect.GetCenter().Y:F0}) " +
                     $"label={AwardPrimaryLabelForDisplay(_runtime.AwardScreenReward)} " +
                     $"menuVisible={AwardMainMenuVisible}");
            // The primary starts the Puzzle-page transition synchronously and can detach this
            // node; keep the SceneTree reference before routing.
            var tree = GetTree();
            HandleAwardScreenClick(rect.GetCenter());
            _izombieDemoPhase = 5;
            GD.Print($"IZDEMO done mode={_izombieDemoMode} shots={_izombieDemoShots.Count} timeScale={Engine.TimeScale:F2}");
            _izombieDemoMode = string.Empty;
            tree.Quit();
        }
    }
    private Vector2 IZDemoCellPoint(int col, int row) =>
        new(BoardGeometry.GridToPixelX(Math.Clamp(col, 0, 8)) + 40f,
            BoardGeometry.GridToPixelY(Math.Clamp(col, 0, 8), row, _plan.Terrain) + 50f);

    private int IZDemoCardSlot(string seedId)
    {
        for (var i = 0; i < _runtime!.BattleCards.Count; i++)
            if (string.Equals(_runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private void IZDemoKillPlants()
    {
        if (_bridge is not IActorCombatBridge combat) return;
        foreach (var snapshot in combat.SnapshotActors().ToArray())
            if (snapshot.IsAlive && snapshot.IsPlant)
                combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Shovel);
        GD.Print("IZDEMO kill plants (scripted visual proof only)");
    }

    /// <summary>Evidence helper: GetViewport().GetTexture().GetImage() during _Process returns the
    /// PREVIOUS rendered frame (it lags the runtime by one frame). Queue the capture two frames
    /// ahead so the HUD (IZombieScore) and transient overlays in the PNG match the logged state.</summary>
    private void IZDemoKillZombies()
    {
        // Immediate DieNoLoot removal: an ordinary damage kill leaves the death animation in
        // front of the brain for ~1s, hiding the additive flash. Evidence-only, no loot.
        if (_bridge is ActorSceneBridge bridge)
        {
            bridge.RemoveAllZombiesNoLoot();
            return;
        }
        if (_bridge is not IActorCombatBridge combat) return;
        foreach (var snapshot in combat.SnapshotActors().ToArray())
            if (snapshot.IsAlive && snapshot.IsZombie)
                combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
    }

    private void IZDemoShotOnce(string name)
    {
        if (_izombieDemoShots.Contains(name)) return;
        foreach (var pending in _izombieDemoPendingShots)
            if (pending.Name == name) return;
        _izombieDemoPendingShots.Add((name, _frames + 2));
    }

    private void IZDemoFlushShots()
    {
        if (_izombieDemoPendingShots.Count == 0) return;
        for (var i = 0; i < _izombieDemoPendingShots.Count; i++)
        {
            var (name, atFrame) = _izombieDemoPendingShots[i];
            if (_frames < atFrame) continue;
            _izombieDemoPendingShots.RemoveAt(i--);
            if (!_izombieDemoShots.Add(name)) continue;
            var image = GetViewport().GetTexture().GetImage();
            if (image == null) continue;
            var path = System.IO.Path.Combine(_izombieDemoOut, name + ".png");
            var err = image.SavePng(path);
            GD.Print($"IZDEMO shot name={name} path={path} result={err} battleTick={_runtime!.BattleTick} " +
                     $"score={_runtime.IZombieScore} timeScale={Engine.TimeScale:F2} frames={_frames}");
        }
    }

    private void IZDemoQuit()
    {
        GD.Print($"IZDEMO done mode={_izombieDemoMode} shots={_izombieDemoShots.Count} timeScale={Engine.TimeScale:F2}");
        _izombieDemoMode = string.Empty;
        GetTree().Quit();
    }
    private void TickIZombieAutoDave()
    {
        TickIZombieDemo();
        TickVasebreakerAwardDemo();
        TickPlantZombieTongueDemo();
        TickWallnutBowlingDemo();
        if (!_izombieAutoDave || _runtime == null) return;
        var iz = _runtime.IZombieActive;
        if (_frames % 10 == 0 && _runtime.Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.Battle)
            GD.Print($"IZDEMO frame={_frames} phase={_runtime.Phase} timeline={_runtime.TimelineTick} " +
                     $"battle={_runtime.BattleTick} bankY={_runtime.SeedBankSlideOffsetY:F1} " +
                     $"daveIdx={_runtime.DaveMessageIndex} cards={_runtime.BattleCards.Count}");
        if (!iz || _runtime.Phase != LevelPhase.Intro || !_runtime.DaveDialogueActive) return;
        _izombieAutoDaveFrames++;
        if (_izombieAutoDaveFrames < 45) return;
        _izombieAutoDaveFrames = 0;
        var before = _runtime.DaveMessageIndex;
        _runtime.AdvanceDaveDialogue();
        GD.Print($"IZDEMO frame={_frames} advance dave {before} -> {_runtime.DaveMessageIndex}");
    }

    private void SyncIZombieProgress()
    {
        if (_runtime == null || !_runtime.IsIZombieEndless || _selfTest) return;
        var cleared = _runtime.IZombieClearedStages;
        if (cleared < _izombieStreakPersisted) _izombieStreakPersisted = cleared;
        if (cleared <= _izombieStreakPersisted) return;
        try
        {
            var stored = UserProfileStore.RecordChallenge(_definition.Id, cleared, ChallengeRecordUpdate.Maximum);
            _izombieStreakPersisted = cleared;
            GD.Print($"LEVEL izombie ENDLESS streak persisted key={_definition.Id} cleared={cleared} stored={stored}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL izombie ENDLESS streak save failed: {exception.Message}");
        }
    }

    /// <summary>v1.2.7 v1127-mobile-save: I,Zombie ENDLESS completed a round and the new round is
    /// fully established (stage N+1, counter=0, new layout). Save the resume slot so a mobile
    /// kill/background loss still resumes at the start of the new round. No-op in selftest and
    /// while a resume prompt/pending restore is active.</summary>
    private void OnIZombieEndlessRoundStarted()
    {
        _roundAutoSaveCount++;
        if (_selfTest || _resumePrompt || _pendingResume != null) return;
        var saved = SaveCurrentLevelResume("izombie-round-save");
        GD.Print($"LEVEL izombie ENDLESS round auto-save saved={saved} stage={_runtime?.IZombieStage} " +
                 $"cleared={_runtime?.IZombieClearedStages} counter={_runtime?.IZombieNextStageCounter} tick={_runtime?.Tick} battle={_runtime?.BattleTick}");
    }
}
