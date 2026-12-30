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
    private int _izombieStreakPersisted;
    private bool _izombieWasAlreadyBeaten;
    // Evidence-only automation: --izombie-auto-dave clicks through the IZ1 Dave lines every
    // 45 rendered frames and logs frame/phase/timeline/bank so the 2200..2203 dialogue and the
    // post-dialogue HUD appearance can be verified at real 1x. No gameplay effect otherwise.
    private bool _izombieAutoDave;
    private int _izombieAutoDaveFrames;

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
        var brain = _assets.Texture("Brain.png");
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
                if (!brain.Alive && brain.Squished)
                    canvas.DrawTextureRect(texture,
                        new Rect2(brain.X, brain.Y + 20f, texture.GetWidth(), texture.GetHeight() * 0.25f), false);
                continue;
            }
            if (!brain.Alive) continue;
            // GridItem::DrawIZombieBrain 110-137: chewed brains get a white additive pass
            // (mTransparentCounter>0). The port draws the plain brain with a lightened modulate.
            var transparent = Math.Clamp(brain.TransparentCounter, 0, 25) / 25f;
            var modulate = new Color(1f + transparent * 0.6f, 1f + transparent * 0.6f, 1f + transparent * 0.6f, 1f);
            canvas.DrawTexture(texture, new Vector2(brain.X, brain.Y), modulate);
        }
    }

    private void SyncIZombieViews()
    {
        if (_izombieBrainLayers is null) return;
        foreach (var layer in _izombieBrainLayers) layer.QueueRedraw();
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
        var bank = _assets.Texture("SeedBank.png");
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
        var packetBackground = _assets.Texture("packet_0.png");
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var card = cards[slot];
            var art = IZombieCardRect(slot, bankOffset);
            var selected = _runtime.IZombieSelectedSlot == slot;
            var inactive = card.CooldownTicks > 0;
            var gray = inactive ? 0.45f : (_runtime.SpendableSun < card.Cost ? 0.62f : 1f);
            if (selected) gray = 1f;
            var modulate = new Color(gray, gray, gray, 1f);
            if (packetBackground != null)
                canvas.DrawTexture(packetBackground, art.Position, modulate);
            var viewport = GetScaryPotterZombieViewport(card.CardId);
            if (viewport != null)
            {
                var tex = viewport.GetTexture();
                var size = new Vector2(viewport.Size.X, viewport.Size.Y);
                if (tex != null && size.X > 0f && size.Y > 0f)
                {
                    const float boxW = 44f, boxH = 46f;
                    var scale = MathF.Min(boxW / size.X, boxH / size.Y);
                    var w = size.X * scale;
                    var h = size.Y * scale;
                    var dest = new Rect2(art.Position.X + (SeedPacketWidth - w) * 0.5f,
                        art.Position.Y + 3f + (boxH - h) * 0.5f, w, h);
                    var tint = selected ? Colors.White : modulate;
                    canvas.DrawTextureRect(tex, dest, false, tint);
                }
            }
            _fontPrice?.DrawCentered(canvas, card.Cost.ToString(CultureInfo.InvariantCulture),
                new Vector2(art.Position.X + 37f, art.Position.Y + 64f), 1f, Colors.Black);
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
    private void TickIZombieAutoDave()
    {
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
}
