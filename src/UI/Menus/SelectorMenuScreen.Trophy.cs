using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Credits;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.26 GameSelector sunflower trophy rules (EN 1.0.0.1051 GameSelector.cpp 407-480, 534-544,
/// 650-682; LawnApp.cpp 3262-3277). Pure rules so LevelScene.SelfTests can assert them headless.
///</summary>
public static class MainMenuTrophyRules
{
    /// <summary>1051 LawnApp::TrophiesNeedForGoldSunflower uses 48 (20 Challenge + 10 Survival +
    /// 18 Puzzle). The current port catalogs only 39 awardable trophies (Puzzle has 9 Scary
    /// Potter cells, no I,Zombie/Vasebreaker entries yet), so product gating asks for every
    /// currently awardable trophy instead of an unreachable strict 48 (lead decision v1.0.26).
    /// Kept as the original reference value; ChallengeMenuCatalog owns the live threshold.</summary>
    public const int OriginalGoldSunflowerTrophyTotal = ChallengeMenuCatalog.OriginalGoldSunflowerTrophyTotal;

    /// <summary>1051 mHasTrophy = HasFinishedAdventure() &amp;&amp; !IsTrialStageLocked(). The port has
    /// no trial-stage lock state (no Trial symbols), so AdventureFinished is the whole test.</summary>
    public static bool HasTrophy(UserProfile? profile) => profile?.AdventureFinished == true;

    /// <summary>1051 LawnApp::EarnedGoldTrophy() = HasFinishedAdventure() &amp;&amp; need &lt;= 0.</summary>
    public static bool EarnedGoldTrophy(UserProfile? profile) =>
        profile != null && ChallengeMenuCatalog.EarnedGoldTrophy(profile.AdventureFinished, profile.ChallengeRecords);

    /// <summary>1051 mFinishedAdventure normalized to at least 1 for an old save that only has
    /// AdventureFinished=true (UserProfileStore.NormalizeProfile 1256-1263 already does this).</summary>
    public static int AdventureClears(UserProfile? profile) =>
        Math.Max(1, profile?.AdventureClears ?? 1);

    /// <summary>LawnApp::Pluralize 3262-3270: count == 1 -> singular, otherwise plural; every
    /// path replaces {COUNT} with the decimal count.</summary>
    public static string Pluralize(int count, string singular, string plural)
    {
        var template = count == 1 ? singular : plural;
        return template.Replace("{COUNT}", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}

/// <summary>
/// v1.0.26 main-menu silver/gold sunflower trophy port of 1051 GameSelector:
///   * Draw 534-544: IMAGE_SUNFLOWER_TROPHY cel 0 (silver) / cel 1 (gold) at the live
///     SelectorScreen_BG_Left transform + (10, 390). The layer is track-relative so the 16:9
///     selector art (BG_Left x=-133, content root offset +133) keeps the original screen spot.
///   * AddTrophySparkle 407-412 + TrophySparkle.xml: two emitters at track +(85,380) and
///     +(85,510), IMAGE_ICE_SPARKLES 20x20 x 3 frames, rates .5/.9, lifetimes 70-100/80-150
///     ticks, circle radius [0 40], alpha 0..20% = 1 then linear to 0 at 80%.
///   * UpdateTooltip 650-682 + ToolTipWidget.cpp: hover [50,135)x[325,550), silver at
///     (20,495), gold Pluralize(mFinishedAdventure) at (32,510), PICO129/cn12, 100px wrap.
///   * PORT EXTENSION (explicit user request, not in 1051): clicking the visible trophy opens
///     the full CreditScreenOverlay (Zombies on Your Lawn MV) and MAIN MENU returns to this
///     same selector with the title theme restored. CreditScreenOverlay itself is untouched.
/// The shared SelectorMenuScreen.cs only gains narrow hooks: InitializeTrophy,
/// UpdateTrophy, OnTrophyProfileChanged, IsTrophyCreditsOpen in HasOpenDialog, and
/// mouse-motion/button forwarding to the trophy handlers at the top of _Input.
/// </summary>
public partial class SelectorMenuScreen
{
    private const int TrophyItemZIndex = 35;
    private const int TrophySparkleZIndex = 70;
    private const int TrophyTooltipZIndex = 80;
    private const float TrophyOffsetX = 10f;
    private const float TrophyOffsetY = 390f;
    private const float TrophyHoverX = 50f;
    private const float TrophyHoverY = 325f;
    private const float TrophyHoverWidth = 85f;
    private const float TrophyHoverHeight = 225f;
    private const float TrophySparkleX = 85f;
    private const float TrophySparkleTopY = 380f;
    private const float TrophySparkleBottomY = 510f; // SparkleBottom EmitterOffsetY 130
    private const float TrophySparkleRadius = 40f;
    private const float TrophySparkleFrameSize = 20f;
    private const int TrophySparkleFrameCount = 3;
    private const float TrophyCelWidth = 157f;
    private const float TrophyCelHeight = 269f;
    private const int TrophyCelSilver = 0;
    private const int TrophyCelGold = 1;
    private const string TrophySilverTooltipKey = "SILVER_SUNFLOWER_TOOLTIP";
    private const string TrophyGoldTooltipKey = "GOLD_SUNFLOWER_TOOLTIP";
    private const string TrophyGoldTooltipPluralKey = "GOLD_SUNFLOWER_TOOLTIP_PLURAL";
    private const string EnglishSilverTooltip =
        "Collect all the trophies in mini-games, puzzle, & survival to get the Gold Sunflower Trophy!";
    private const string EnglishGoldTooltip = "You've finished \nadventure 1 time!";
    private const string EnglishGoldTooltipPlural = "You've finished \nadventure {COUNT} times!";

    private sealed class TrophySparkleState
    {
        public float X;
        public float Y;
        public float Age;
        public float Life;
        public int Frame;
    }

    private AlmanacDrawLayer? _trophyItemLayer;
    private AlmanacDrawLayer? _trophySparkleLayer;
    private AlmanacDrawLayer? _trophyTooltipLayer;
    private Texture2D? _trophyAtlas;
    private Texture2D? _trophySparkleSheet;
    private MenuFont? _trophyTooltipFont;
    private readonly List<TrophySparkleState> _trophySparkles = new();
    private readonly RandomNumberGenerator _trophySparkleRng = new();
    private bool _trophySparkleActive;
    private float _trophySparkleTopAccum;
    private float _trophySparkleBottomAccum;
    private int _trophySparkleSessions;
    private Vector2 _trophyPointerViewport;
    private bool _trophyPointerFromEvent;
    private bool _trophyHovered;
    private bool _trophyPressed;
    private bool _trophyTooltipVisible;
    private string _trophyTooltipKey = string.Empty;
    private string _trophyTooltipText = string.Empty;
    private List<string> _trophyTooltipLines = new();
    private Rect2 _trophyTooltipBoxScreen;
    private CreditScreenOverlay? _trophyCreditsOverlay;
    private LevelAssets? _trophyCreditsAssets;

    // ---------------------------------------------------------------- observability (probes)
    public bool TrophyAtlasLoaded => _trophyAtlas != null;
    public bool TrophySparkleSheetLoaded => _trophySparkleSheet != null;
    public int TrophySparklesSpawned { get; private set; }
    public int TrophySparkleMaxLive { get; private set; }
    public int TrophySparkleCount => _trophySparkles.Count;
    public bool TrophySparkleActive => _trophySparkleActive;
    public bool TrophySparkleLayerVisible => _trophySparkleLayer != null && _trophySparkleLayer.Visible;
    public bool TrophyTooltipLayerVisible => _trophyTooltipLayer != null && _trophyTooltipLayer.Visible;
    public bool TrophyItemLayerVisible => _trophyItemLayer != null && _trophyItemLayer.Visible;
    public bool TrophyHasTrophy => MainMenuTrophyRules.HasTrophy(_userProfile);
    public bool TrophyIsGold => MainMenuTrophyRules.EarnedGoldTrophy(_userProfile);
    public int TrophyAdventureClears => MainMenuTrophyRules.AdventureClears(_userProfile);
    public int TrophyAvailableCount => ChallengeMenuCatalog.TrophiesAvailable();
    public int TrophyEarnedCount => ChallengeMenuCatalog.TrophiesAllPages(_userProfile?.ChallengeRecords);
    public int TrophyCelIndex => TrophyIsGold ? TrophyCelGold : TrophyCelSilver;
    public Vector2 TrophyPointerLocal => _trophyPointerFromEvent
        ? GetGlobalTransformWithCanvas().AffineInverse() * _trophyPointerViewport
        : GetLocalMousePosition();
    public bool TrophyHovered => _trophyHovered;
    public bool TrophyTooltipVisible => _trophyTooltipVisible;
    public string TrophyTooltipKey => _trophyTooltipKey;
    public string TrophyTooltipText => _trophyTooltipText;
    public int TrophyTooltipLineCount => _trophyTooltipLines.Count;
    public Rect2 TrophyTooltipBoxScreen => _trophyTooltipBoxScreen;
    public string TrophyTooltipFontName => _trophyTooltipFont?.Name ?? string.Empty;
    public CreditScreenOverlay? ActiveTrophyCredits => IsTrophyCreditsOpen() ? _trophyCreditsOverlay : null;

    public bool IsTrophyCreditsOpen() =>
        _trophyCreditsOverlay != null && GodotObject.IsInstanceValid(_trophyCreditsOverlay);

    /// <summary>1051 GameSelector::Draw 534-542 original rectangle: SelectorScreen_BG_Left
    /// current transform + (10, 390), cel size 157x269.</summary>
    public Rect2 TrophyItemOriginalRectLocal =>
        new(TrophyTrackOriginLocal + new Vector2(TrophyOffsetX, TrophyOffsetY), new Vector2(TrophyCelWidth, TrophyCelHeight));
    public Rect2 TrophyVisibleSpanLocal => WidescreenLayout.VisibleSpanInContent(this);

    private static bool TrophyRectFullyInside(Rect2 rect, Rect2 span) =>
        span.Position.X <= rect.Position.X && rect.End.X <= span.End.X &&
        span.Position.Y <= rect.Position.Y && rect.End.Y <= span.End.Y;

    /// <summary>Effective draw/hit rectangle. 1051 puts the trophy at track+(10,390). In the
    /// port's Widescreen16x9=ON mode the 16:9 variant shifts BG_Left by -133; a 4:3 (800x600)
    /// window crops those overflow bands, which would hide the trophy at content x=-123.
    /// Lead decision v1.0.26: if the original rect is not completely inside the visible span,
    /// clamp it to span.Left+10 (same vertical position) so it is always fully visible.
    /// 16:9 ON and 4:3 OFF (where the original rect fits) keep the untouched 1051 position.</summary>
    public Rect2 TrophyItemRectLocal
    {
        get
        {
            var original = TrophyItemOriginalRectLocal;
            var span = TrophyVisibleSpanLocal;
            if (TrophyRectFullyInside(original, span))
                return original;
            var x = span.Position.X + TrophyOffsetX;
            var y = original.Position.Y;
            if (y + original.Size.Y > span.End.Y)
                y = span.End.Y - original.Size.Y;
            if (y < span.Position.Y)
                y = span.Position.Y;
            return new Rect2(x, y, original.Size);
        }
    }
    public bool TrophyItemClamped => TrophyItemRectLocal.Position != TrophyItemOriginalRectLocal.Position;
    /// <summary>1051 UpdateTooltip hover region [50,135)x[325,550) in board/screen coordinates:
    /// item top-left + (40,-65), 85x225. Tying it to the effective (possibly clamped) item keeps
    /// the original screen-space hover box wherever the trophy is drawn.</summary>
    public Rect2 TrophyHoverRectLocal
    {
        get
        {
            var item = TrophyItemRectLocal;
            return new Rect2(item.Position + new Vector2(TrophyHoverX - TrophyOffsetX, TrophyHoverY - TrophyOffsetY),
                new Vector2(TrophyHoverWidth, TrophyHoverHeight));
        }
    }
    public Rect2 TrophyItemRectScreen =>
        new(TrophyItemRectLocal.Position + Position, new Vector2(TrophyCelWidth, TrophyCelHeight));
    public Rect2 TrophyHoverRectScreen =>
        new(TrophyHoverRectLocal.Position + Position, new Vector2(TrophyHoverWidth, TrophyHoverHeight));

    private Vector2 GetTrophyTrackOriginLocal() =>
        _menu != null && GodotObject.IsInstanceValid(_menu)
            ? _menu.GetTrackTransform("SelectorScreen_BG_Left").Origin
            : Vector2.Zero;
    private Vector2 TrophyTrackOriginLocal => GetTrophyTrackOriginLocal();

    private void InitializeTrophy()
    {
        if (_trophyItemLayer != null)
            return;
        // StartupAssets/MenuAssets resolve relative to the startup_slice root directly (no
        // automatic images/ prefix). Use the localized overlay when the locale ships one.
        _trophyAtlas = _localization?.Texture("images/Sunflower_trophy.png") ??
                       _assets.Texture("images/Sunflower_trophy.png");
        _trophySparkleSheet = _localization?.Texture("images/ice_sparkles.png") ??
                              _assets.Texture("images/ice_sparkles.png");
        _trophyTooltipFont = _localization?.IsChinese == true
            ? (_localization.SmallFont ?? _font12)
            : (_assets.Font("Pico129") ?? _font12);
        _trophySparkleRng.Seed = 20261226;
        _trophyItemLayer = CreateTrophyLayer("TrophyItemLayer", TrophyItemZIndex, DrawTrophyItem);
        _trophySparkleLayer = CreateTrophyLayer("TrophySparkleLayer", TrophySparkleZIndex, DrawTrophySparkles);
        _trophyTooltipLayer = CreateTrophyLayer("TrophyTooltipLayer", TrophyTooltipZIndex, DrawTrophyTooltip);
        GD.Print($"STARTUP selector trophy init hasTrophy={TrophyHasTrophy} gold={TrophyIsGold} " +
                 $"clears={TrophyAdventureClears} earned={TrophyEarnedCount}/{TrophyAvailableCount} " +
                 $"atlas={_trophyAtlas != null} sparkleSheet={_trophySparkleSheet != null} font={_trophyTooltipFont?.Name ?? "null"}");
    }

    private AlmanacDrawLayer CreateTrophyLayer(string name, int zIndex, Action<CanvasItem> draw)
    {
        var layer = new AlmanacDrawLayer
        {
            Name = name,
            Position = Vector2.Zero,
            Size = new Vector2(800f, 600f),
            MouseFilter = MouseFilterEnum.Ignore,
            ZIndex = zIndex,
            Visible = false,
            DrawAction = draw,
        };
        AddChild(layer);
        return layer;
    }

    /// <summary>Called at the end of _Process (after the Opening/Sign/Idle transition for this frame).</summary>
    private void UpdateTrophy(double delta)
    {
        if (_trophyItemLayer == null || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var hasTrophy = TrophyHasTrophy;
        var modal = HasOpenDialog();
        var showItem = hasTrophy && !modal && _phase != Phase.Error;
        if (_trophyItemLayer.Visible != showItem)
            _trophyItemLayer.Visible = showItem;
        if (showItem)
            _trophyItemLayer.QueueRedraw();

        // SyncProfile kills the sparkle system and recreates it only outside SELECTOR_OPEN;
        // the port starts after anim_open (Sign) and stops once Starting/Error/modals take over.
        var sparkleActive = hasTrophy && !modal && !_transitioning && _phase is Phase.Sign or Phase.Idle;
        if (sparkleActive != _trophySparkleActive)
        {
            if (sparkleActive)
                BeginTrophySparkles();
            else
                StopTrophySparkles();
        }
        if (_trophySparkleLayer != null && _trophySparkleLayer.Visible != sparkleActive)
            _trophySparkleLayer.Visible = sparkleActive;
        if (sparkleActive)
        {
            AdvanceTrophySparkles(Mathf.Clamp((float)delta, 0f, 0.1f));
            TrophySparkleMaxLive = Math.Max(TrophySparkleMaxLive, _trophySparkles.Count);
            _trophySparkleLayer?.QueueRedraw();
        }

        var canHover = hasTrophy && !modal && !_transitioning &&
                       _phase is Phase.Opening or Phase.Sign or Phase.Idle;
        _trophyHovered = canHover && _trophyTooltipFont != null && showItem &&
                        TrophyHoverRectLocal.HasPoint(TrophyPointerLocal);
        UpdateTrophyTooltip();
    }

    private void BeginTrophySparkles()
    {
        _trophySparkles.Clear();
        _trophySparkleTopAccum = 0f;
        _trophySparkleBottomAccum = 0f;
        _trophySparkleSessions++;
        _trophySparkleRng.Seed = (ulong)(20261226 + _trophySparkleSessions);
        _trophySparkleActive = true;
        if (_trophySparkleLayer != null)
            _trophySparkleLayer.Visible = true;
    }

    private void StopTrophySparkles()
    {
        _trophySparkleActive = false;
        _trophySparkles.Clear();
        _trophySparkleTopAccum = 0f;
        _trophySparkleBottomAccum = 0f;
        if (_trophySparkleLayer != null)
        {
            _trophySparkleLayer.Visible = false;
            _trophySparkleLayer.QueueRedraw();
        }
    }

    private void AdvanceTrophySparkles(float dt)
    {
        if (dt <= 0f || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        // 1051 AddTodParticle(85,380) / SparkleBottom offsetY 130: relative to the original
        // trophy top-left (track+10,390) that is +(75,-10) and +(75,120). Anchoring to the
        // effective (visibility-guarded) item keeps the sparkles on the trophy in every mode.
        var item = TrophyItemRectLocal.Position;
        var top = item + new Vector2(TrophySparkleX - TrophyOffsetX, TrophySparkleTopY - TrophyOffsetY);
        var bottom = item + new Vector2(TrophySparkleX - TrophyOffsetX, TrophySparkleBottomY - TrophyOffsetY);
        _trophySparkleTopAccum += 0.5f * dt;
        while (_trophySparkleTopAccum >= 1f)
        {
            _trophySparkleTopAccum -= 1f;
            SpawnTrophySparkle(top, 0.70f, 1.00f);
        }
        _trophySparkleBottomAccum += 0.9f * dt;
        while (_trophySparkleBottomAccum >= 1f)
        {
            _trophySparkleBottomAccum -= 1f;
            SpawnTrophySparkle(bottom, 0.80f, 1.50f);
        }
        for (var i = _trophySparkles.Count - 1; i >= 0; i--)
        {
            var particle = _trophySparkles[i];
            particle.Age += dt;
            if (particle.Age >= particle.Life)
                _trophySparkles.RemoveAt(i);
        }
    }

    private void SpawnTrophySparkle(Vector2 emitter, float minLife, float maxLife)
    {
        var radius = _trophySparkleRng.RandfRange(0f, TrophySparkleRadius);
        var angle = _trophySparkleRng.RandfRange(0f, Mathf.Tau);
        _trophySparkles.Add(new TrophySparkleState
        {
            X = emitter.X + Mathf.Cos(angle) * radius,
            Y = emitter.Y + Mathf.Sin(angle) * radius,
            Age = 0f,
            Life = _trophySparkleRng.RandfRange(minLife, maxLife),
            Frame = _trophySparkleRng.RandiRange(0, TrophySparkleFrameCount - 1),
        });
        TrophySparklesSpawned++;
    }

    private void DrawTrophyItem(CanvasItem canvas)
    {
        if (_trophyAtlas == null || !TrophyHasTrophy || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var destination = TrophyItemRectLocal;
        var cel = TrophyCelIndex;
        var source = new Rect2(cel * TrophyCelWidth, 0f, TrophyCelWidth, TrophyCelHeight);
        canvas.DrawTextureRectRegion(_trophyAtlas, destination, source, Colors.White);
    }

    private void DrawTrophySparkles(CanvasItem canvas)
    {
        if (_trophySparkleSheet == null)
            return;
        foreach (var particle in _trophySparkles)
        {
            var t = particle.Life <= 0f ? 1f : Mathf.Clamp(particle.Age / particle.Life, 0f, 1f);
            // TrophySparkle.xml ParticleAlpha: 0 1, 20 1, 80 0 (percent of lifetime).
            var alpha = t <= 0.2f ? 1f : Mathf.Clamp((0.8f - t) / 0.6f, 0f, 1f);
            if (alpha <= 0.001f)
                continue;
            var source = new Rect2(particle.Frame * TrophySparkleFrameSize, 0f, TrophySparkleFrameSize, TrophySparkleFrameSize);
            var dest = new Rect2(particle.X - TrophySparkleFrameSize * 0.5f,
                particle.Y - TrophySparkleFrameSize * 0.5f, TrophySparkleFrameSize, TrophySparkleFrameSize);
            canvas.DrawTextureRectRegion(_trophySparkleSheet, dest, source, new Color(1f, 1f, 1f, alpha));
        }
    }

    private void UpdateTrophyTooltip()
    {
        if (_trophyTooltipLayer == null)
            return;
        if (!_trophyHovered || _trophyTooltipFont == null)
        {
            _trophyTooltipVisible = false;
            _trophyTooltipText = string.Empty;
            _trophyTooltipKey = string.Empty;
            _trophyTooltipLines.Clear();
            if (_trophyTooltipLayer.Visible)
                _trophyTooltipLayer.Visible = false;
            return;
        }
        var gold = TrophyIsGold;
        var clears = TrophyAdventureClears;
        string key;
        string text;
        if (gold)
        {
            var singular = TrophyString(TrophyGoldTooltipKey, EnglishGoldTooltip);
            var plural = TrophyString(TrophyGoldTooltipPluralKey, EnglishGoldTooltipPlural);
            key = clears == 1 ? TrophyGoldTooltipKey : TrophyGoldTooltipPluralKey;
            text = MainMenuTrophyRules.Pluralize(clears, singular, plural);
        }
        else
        {
            key = TrophySilverTooltipKey;
            text = TrophyString(TrophySilverTooltipKey, EnglishSilverTooltip);
        }
        var font = _trophyTooltipFont;
        var lines = WrapTrophyTooltip(text, font, 100f);
        var maxWidth = 0f;
        foreach (var line in lines)
            maxWidth = Mathf.Max(maxWidth, font.Measure(line, 1f));
        var width = maxWidth + 10f;
        var ascent = font.Base;
        var height = 6f + lines.Count * ascent + lines.Count * 2f - 2f;
        // GameSelector::UpdateTooltip 664-672 then ToolTipWidget::Draw 129-146: original board
        // (screen) coordinates, clamped to the 800x600 board with mMaxBottom=600.
        var x = gold ? 32f : 20f;
        var y = gold ? 510f : 495f;
        if (x < 0f) x = 0f;
        else if (x + width > 800f) x = 800f - width;
        if (y < 0f) y = 0f;
        else if (y + height > 600f) y = 600f - height;
        _trophyTooltipKey = key;
        _trophyTooltipText = text;
        _trophyTooltipLines = lines;
        _trophyTooltipBoxScreen = new Rect2(x, y, width, height);
        _trophyTooltipVisible = true;
        if (!_trophyTooltipLayer.Visible)
            _trophyTooltipLayer.Visible = true;
        _trophyTooltipLayer.QueueRedraw();
    }

    private string TrophyString(string key, string fallback)
    {
        var value = _localization?.Get(key, fallback);
        return string.IsNullOrEmpty(value) ? fallback : value;
    }

    /// <summary>ToolTipWidget::GetLines 25-62 verbatim: split on spaces/newlines and break a
    /// line only at a delimiter once its width has reached mGetsLinesWidth (100 for the empty
    /// title/warning case). CJK chunks are not split per character, exactly like the original.</summary>
    private static List<string> WrapTrophyTooltip(string text, MenuFont font, float getsLinesWidth)
    {
        var lines = new List<string>();
        var label = text.Replace("\r", string.Empty);
        var index = 0;
        var start = 0;
        var lineWidth = 0f;
        while (index < label.Length)
        {
            while (index < label.Length && label[index] != ' ' && label[index] != '\n')
            {
                lineWidth += font.Measure(label[index].ToString(), 1f);
                index++;
            }
            if (index < label.Length && lineWidth < getsLinesWidth && label[index] != '\n')
            {
                lineWidth += font.Measure(label[index].ToString(), 1f);
                index++;
            }
            else
            {
                lines.Add(label.Substring(start, index - start));
                lineWidth = 0f;
                if (index < label.Length && label[index] == '\n')
                    index++;
                while (index < label.Length && label[index] == ' ')
                    index++;
                start = index;
            }
        }
        return lines;
    }

    private void DrawTrophyTooltip(CanvasItem canvas)
    {
        if (!_trophyTooltipVisible || _trophyTooltipFont == null)
            return;
        var box = _trophyTooltipBoxScreen;
        // The draw layer lives in the content root's local space; the box was computed in
        // the original 800x600 board (screen) space, so remove the root's 16:9 center offset.
        var origin = box.Position - Position;
        var size = box.Size;
        canvas.DrawRect(new Rect2(origin, size), new Color(1f, 1f, 200f / 255f, 1f));
        canvas.DrawRect(new Rect2(origin, size - new Vector2(1f, 1f)), Colors.Black, false, 1f);
        var ascent = _trophyTooltipFont.Base;
        var baseline = origin.Y + 1f + ascent;
        foreach (var line in _trophyTooltipLines)
        {
            DrawTrophyTooltipLine(canvas, _trophyTooltipFont, line, origin.X + size.X * 0.5f, baseline, Colors.Black);
            baseline += ascent + 2f;
        }
    }

    private static void DrawTrophyTooltipLine(CanvasItem canvas, MenuFont font, string text, float centerX,
        float baselineY, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        var width = (int)font.Measure(text, 1f);
        var bounds = font.InkBounds(text, 1f);
        var x = centerX - width / 2f;
        font.Draw(canvas, text, new Vector2(x + bounds.Left, baselineY + bounds.Top), 1f, color);
    }

    /// <summary>GameSelector::SyncProfile 429-434 + 471-475: profile changed -> kill the old
    /// sparkle system; UpdateTrophy recreates it for the new profile outside SELECTOR_OPEN.</summary>
    private void OnTrophyProfileChanged()
    {
        _trophyPressed = false;
        StopTrophySparkles();
        _trophyHovered = false;
        _trophyTooltipVisible = false;
        _trophyTooltipText = string.Empty;
        _trophyTooltipKey = string.Empty;
        _trophyTooltipLines.Clear();
        if (_trophyTooltipLayer != null)
            _trophyTooltipLayer.Visible = false;
        _trophyItemLayer?.QueueRedraw();
        _trophyTooltipLayer?.QueueRedraw();
        GD.Print($"STARTUP selector trophy_sync hasTrophy={TrophyHasTrophy} gold={TrophyIsGold} " +
                 $"clears={TrophyAdventureClears} earned={TrophyEarnedCount}/{TrophyAvailableCount}");
    }

    // ---------------------------------------------------------------- port extension: click -> MV

    private bool CanClickTrophy() =>
        _phase is Phase.Sign or Phase.Idle && !_transitioning && !HasOpenDialog() && !IsTrophyCreditsOpen() &&
        TrophyHasTrophy && _userProfile != null;

    /// <summary>Mouse position in this content root's local coordinates (same space as
    /// TrophyHoverRectLocal). _Input runs before GUI dispatch, so the viewport coordinates of
    /// the event are converted with the live canvas transform (works outside the 800 rect
    /// in 16:9, where the trophy/tooltip occupy the left overflow band).</summary>
    private Vector2 TrophyEventLocal(InputEventMouseButton mouse) =>
        GetGlobalTransformWithCanvas().AffineInverse() * mouse.Position;

    /// <summary>Track the pointer from real input events in content-local coordinates. This is
    /// the same coordinate space as TrophyHoverRectLocal and also works in the 16:9 overflow
    /// band left of the 800-wide root rect (and for synthetic Input.ParseInputEvent motion).</summary>
    private void TrackTrophyPointer(Vector2 viewportPosition)
    {
        _trophyPointerViewport = viewportPosition;
        _trophyPointerFromEvent = true;
    }

    private void HandleTrophyMouseButton(InputEventMouseButton mouse)
    {
        TrackTrophyPointer(mouse.Position);
        if (mouse.ButtonIndex != MouseButton.Left)
            return;
        if (!CanClickTrophy())
        {
            _trophyPressed = false;
            return;
        }
        var local = TrophyEventLocal(mouse);
        var over = TrophyHoverRectLocal.HasPoint(local);
        if (mouse.Pressed)
        {
            if (!over)
                return;
            _trophyPressed = true;
            PlaySound(_tap);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!_trophyPressed)
            return;
        _trophyPressed = false;
        GetViewport().SetInputAsHandled();
        if (over)
            OpenTrophyCredits("mouse");
    }

    /// <summary>PORT EXTENSION (not in 1051): click the visible sunflower trophy to replay the
    /// complete Credit MV on the main menu. Uses the same LevelAssets construction as
    /// AlmanacOverlay; CreditScreenOverlay itself is only constructed and subscribed to.</summary>
    public bool OpenTrophyCredits(string source = "trophy")
    {
        if (!CanClickTrophy() || IsTrophyCreditsOpen())
            return false;
        LevelAssets creditsAssets;
        try
        {
            creditsAssets = new LevelAssets(_assets.RootPath);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"STARTUP selector: trophy credits assets failed: {exception.Message}");
            return false;
        }
        var overlay = new CreditScreenOverlay
        {
            Name = "CreditScreenOverlay",
            Assets = creditsAssets,
            Loc = creditsAssets.Localization,
        };
        overlay.MainMenuRequested = () => OnTrophyCreditsMainMenuRequested(overlay);
        _trophyCreditsAssets = creditsAssets;
        _trophyCreditsOverlay = overlay;
        _trophyPressed = false;
        // The title theme is StartupTransition's own Music-bus player; the MV plays through
        // AudioDirector. Stop the title theme for the MV, exactly like the Help paper note.
        StartupTransition.Instance?.StopMenuMusic();
        AddChild(overlay);
        MoveChild(overlay, GetChildCount() - 1);
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        UpdateMenuEntryButtons(0.0);
        _trophyItemLayer?.QueueRedraw();
        GD.Print($"STARTUP selector trophy_credits_open source={source} overlay={overlay.GetType().Name} " +
                 $"gold={TrophyIsGold} clears={TrophyAdventureClears} earned={TrophyEarnedCount}/{TrophyAvailableCount}");
        return true;
    }

    private void OnTrophyCreditsMainMenuRequested(CreditScreenOverlay overlay)
    {
        if (!ReferenceEquals(overlay, _trophyCreditsOverlay))
            return;
        _trophyCreditsOverlay = null;
        _trophyCreditsAssets = null;
        if (GodotObject.IsInstanceValid(overlay))
            overlay.QueueFree();
        AudioDirector.Instance?.StopMusic(0f);
        StartupTransition.Instance?.EnsureMenuMusic(_assets.Sound("menu_bgm.ogg"));
        _trophyPressed = false;
        UpdateChangeUserHotspot();
        UpdateChangeUserVisual();
        UpdateMenuEntryButtons(0.0);
        LogEvent("trophy_credits_close -> selector (title music restored)");
        QueueRedraw();
    }
}
