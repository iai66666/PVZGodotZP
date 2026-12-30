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
///   * AddTrophySparkle 407-412 + TrophySparkle.xml: two emitters at the FIXED screen/board
///     coordinates (85,380) and (85,510) (SparkleBottom EmitterOffsetY=130; they do NOT ride
///     BG_Left), IMAGE_ICE_SPARKLES 20x20 x 3 frames, rates .5/.9, lifetimes 70-100/80-150
///     ticks, circle radius [0 40], alpha 0..20% = 1 then linear to 0 at 80%, and the XML
///     ParticleSpinSpeed "0 -100 0" = -1 degree per 100 Hz tick (TodParticle.cpp 638-642),
///     rotating each sprite around its centre.
///   * UpdateTooltip 650-682 + ToolTipWidget.cpp: FIXED screen hover [50,135)x[325,550]
///     (y upper bound inclusive; does not follow the trophy), silver at (20,495), gold
///     Pluralize(mFinishedAdventure) at (32,510), PICO129/cn12, 100px wrap.
///     v1.0.27 V127-08: CN runs the 汉化第二版 PICO129 (data/Pico129.txt LayerSetAscent 12,
///     EN 10) and gdi42 advances CN glyphs by cell_w = BMFont xadvance - 1. Applying the
///     cn12 BMFont's own base 10 / xadvance 13 produced a 199x40 silver box instead of the
///     original 184x46 (and 141x16 gold instead of 130x18).
///   * v1.0.27: trophy cel draw/hit reads the live BG_Left transform of the background player
///     (_background, which actually draws it) + (10,390); no clamp. Content-root offset is
///     removed only when converting fixed screen coords to local (16:9 = +133).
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
    // TrophySparkle.xml ParticleSpinSpeed "0 -100 0": TodParticle.cpp 638-642 evaluates the
    // track * 0.01 per 100 Hz update and adds DEG_TO_RAD(...) to mSpinPosition, i.e. -1 degree
    // per centisecond = -100 degrees/second, applied around the particle centre.
    private const float TrophySparkleSpinDegreesPerSecond = -100f;
    // CN_V2 (汉化第二版) PICO129 override: data/Pico129.txt LayerSetAscent Main 12 (EN 1051: 10),
    // and gdi42.dll advances each CN glyph by cell_w = BMFont xadvance - 1 (the same convention
    // already verified for the CN dialog/prompt in Level/CnV2FontText.cs). The tooltip's own
    // glyphs stay cn12; only its original CN layout metrics are applied.
    private const float CnV2TooltipAscent = 12f;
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
        public float Spin;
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
    /// <summary>Largest |spin| (radians) among live sparkles for the motion/font probe.</summary>
    public float TrophySparkleMaxAbsSpin
    {
        get
        {
            var max = 0f;
            foreach (var p in _trophySparkles) max = MathF.Max(max, MathF.Abs(p.Spin));
            return max;
        }
    }
    public float TrophySparkleFirstX => _trophySparkles.Count > 0 ? _trophySparkles[0].X + Position.X : -1f;
    public float TrophySparkleFirstY => _trophySparkles.Count > 0 ? _trophySparkles[0].Y + Position.Y : -1f;
    public int TrophySparklesSpawned { get; private set; }
    public int TrophySparkleMaxLive { get; private set; }
    public int TrophySparkleCount => _trophySparkles.Count;
    public bool TrophySparkleActive => _trophySparkleActive;
    public bool TrophySparkleLayerVisible => _trophySparkleLayer != null && _trophySparkleLayer.Visible;
    /// <summary>v1.0.29: true while the 1051 selector itself would not be drawn: Store/Almanac
    /// (GameSelector::Draw 485-486 early return) and the port's full-screen replacement pages
    /// (Challenge / MoreSettings / Help-Award / Credits). Window dialogs do not suppress it.</summary>
    public bool TrophySelectorDrawSuppressed =>
        IsStoreOverlayOpen() || IsAlmanacOverlayOpen() || IsChallengeMenuOpen() || IsMoreSettingsOpen() ||
        IsTrophyCreditsOpen() || (_helpOverlay != null && GodotObject.IsInstanceValid(_helpOverlay));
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
    public IReadOnlyList<string> TrophyTooltipLines => _trophyTooltipLines;
    public Rect2 TrophyTooltipBoxScreen => _trophyTooltipBoxScreen;
    public string TrophyTooltipFontName => _trophyTooltipFont?.Name ?? string.Empty;
    public float TrophyTooltipAscent => _trophyTooltipFont == null ? 0f :
        TrophyTooltipIsCnV2 ? CnV2TooltipAscent : _trophyTooltipFont.Base;
    private bool TrophyTooltipIsCnV2 => _localization?.IsChinese == true;
    public CreditScreenOverlay? ActiveTrophyCredits => IsTrophyCreditsOpen() ? _trophyCreditsOverlay : null;

    public bool IsTrophyCreditsOpen() =>
        _trophyCreditsOverlay != null && GodotObject.IsInstanceValid(_trophyCreditsOverlay);

    /// <summary>1051 GameSelector::Draw 534-542: cel 157x269 at the LIVE
    /// SelectorScreen_BG_Left transform + (10, 390). BG_Left is drawn by the real background
    /// ReanimPlayer (the foreground player hides that track); reading the background player's
    /// current pose is what makes the trophy rise/swing with the painted background and the
    /// foreground tombstone from frame 0 of anim_open through Sign/Idle.
    /// v1.0.27: the v1.0.26 visible-span clamp is removed. It pinned the trophy at y=331 during
    /// anim_open (the opening trophy legitimately starts partly below the 600px board) and at
    /// x=10 in 4:3 windows while BG_Left was moving (baseline CSV: first 15 frames pinned in
    /// every mode, all 149 frames pinned with 800x600+Widescreen16x9=ON).</summary>
    public Rect2 TrophyItemRectLocal =>
        new(TrophyTrackOriginLocal + new Vector2(TrophyOffsetX, TrophyOffsetY), new Vector2(TrophyCelWidth, TrophyCelHeight));
    public Rect2 TrophyItemOriginalRectLocal => TrophyItemRectLocal;
    public bool TrophyItemClamped => false;
    public Rect2 TrophyVisibleSpanLocal => WidescreenLayout.VisibleSpanInContent(this);
    /// <summary>1051 GameSelector::UpdateTooltip 657-659: FIXED screen hover region
    /// [50,135) x [325,550] (x upper-exclusive, y upper-INCLUSIVE). It does NOT follow the trophy /
    /// BG_Left: during anim_open the cel moves while the hot zone stays at these board coordinates.
    /// v1.0.27 T10: previously derived from the item rect, which (BG_Left idle y=-79.8) put it at
    /// y=245.2..470.2 — 80px too high and 1px short at the bottom. 16:9 note: screen coordinates
    /// here are the 1051 board/screen coordinates; the content root's +133 offset is applied by
    /// subtracting Position when converting to local (same visual spot at 16:9 and 4:3).</summary>
    public Rect2 TrophyHoverRectScreen => new(TrophyHoverX, TrophyHoverY, TrophyHoverWidth, TrophyHoverHeight);
    public Rect2 TrophyHoverRectLocal => new(TrophyHoverRectScreen.Position - Position, TrophyHoverRectScreen.Size);
    /// <summary>Exact 1051 predicate in content-root local coordinates: x∈[50,135), y∈[325,550].</summary>
    public bool TrophyHoverContainsLocal(Vector2 local)
    {
        var screen = local + Position;
        return screen.X >= TrophyHoverX && screen.X < TrophyHoverX + TrophyHoverWidth &&
               screen.Y >= TrophyHoverY && screen.Y <= TrophyHoverY + TrophyHoverHeight;
    }
    public Rect2 TrophyItemRectScreen =>
        new(TrophyItemRectLocal.Position + Position, new Vector2(TrophyCelWidth, TrophyCelHeight));

    /// <summary>Live BG_Left pose from the player that actually draws it (_background). _menu
    /// hides BG_Left and keeps its own cursor; reading it was the v1.0.26 mismatch (during Sign
    /// the foreground cursor was one frame behind the background). A missing player yields an
    /// off-screen sentinel so a stale trophy can never be painted at the origin.</summary>
    private Vector2 GetTrophyTrackOriginLocal()
    {
        if (_background == null || !GodotObject.IsInstanceValid(_background))
            return new Vector2(-99999f, -99999f);
        return _background.GetTrackTransform("SelectorScreen_BG_Left").Origin;
    }
    public Vector2 TrophyTrackOriginLocal => GetTrophyTrackOriginLocal();
    /// <summary>Foreground reference for the motion probe (tombstone/stone tracks live on _menu).</summary>
    public Vector2 TrophyForegroundReferenceLocal =>
        _menu != null && GodotObject.IsInstanceValid(_menu)
            ? _menu.GetTrackTransform("SelectorScreen_BG_Right").Origin
            : new Vector2(-99999f, -99999f);
    public Vector2 TrophyForegroundSignLocal =>
        _menu != null && GodotObject.IsInstanceValid(_menu)
            ? _menu.GetTrackTransform("woodsign1").Origin
            : new Vector2(-99999f, -99999f);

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
        // v1.0.27 V127-13: the original GameSelector ctor SyncProfile sets mHasTrophy and Draw
        // paints the trophy from the very first rendered frame. InitializeTrophy runs in _Ready,
        // but UpdateTrophy used to run only at the end of _Process, so frame 0 (FramePostDraw
        // after AddChild(MainMenu)) had the item layer still hidden. Sync once here so the item
        // layer is visible/redrawn before the first draw; _Process keeps driving it afterwards.
        UpdateTrophy(0.0);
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
        // HasOpenDialog() excludes the Options overlay (it is gated separately in
        // IsMenuEntryInteractive), but 1051 modal dialogs own the mouse; include it here so the
        // trophy hover/tooltip is hidden while Options is open (and restored after closing).
        var modal = HasOpenDialog() || (_options != null && GodotObject.IsInstanceValid(_options));
        // v1.0.29: 1051 GameSelector::Draw 537-547 draws the trophy every frame regardless of
        // window dialogs (Quit/Options/Profile/ModeLocked/message boxes); dialogs are drawn on
        // top by the widget manager (port: dialog ZIndex 3000-4000 vs trophy 35/sparkle 70).
        // The only Draw-time selector suppression in 1051 is the early return at 485-486 for
        // DIALOG_STORE / DIALOG_ALMANAC; the port's other full-screen replacement pages
        // (Challenge, MoreSettings, Help/Award, Credits) likewise cover the selector. Window
        // dialogs must NOT hide the trophy layer any more.
        var suppressed = TrophySelectorDrawSuppressed;
        var showItem = hasTrophy && !suppressed && _phase != Phase.Error;
        if (_trophyItemLayer.Visible != showItem)
            _trophyItemLayer.Visible = showItem;
        if (showItem)
            _trophyItemLayer.QueueRedraw();

        // 1051 GameSelector::Update 692-694 updates mTrophyParticle unconditionally (no
        // GetDialog/modal check); SyncProfile 429-434 is the only place that dies the system and
        // AddTrophySparkle runs at anim_sign completion (783-784 / SyncProfile 474-475). The
        // port therefore keeps the particle system alive and advancing through every dialog;
        // the sparkle layer is hidden only while the selector itself is not drawn (Store/
        // Almanac early return, full-screen Challenge/MoreSettings/Help/Credits). Closing such
        // a page resumes the same sparkle system/seed instead of restarting it.
        var sparkleActive = hasTrophy && _phase is Phase.Sign or Phase.Idle;
        if (sparkleActive != _trophySparkleActive)
        {
            if (sparkleActive)
                BeginTrophySparkles();
            else
                StopTrophySparkles();
        }
        var sparkleVisible = sparkleActive && !suppressed;
        if (_trophySparkleLayer != null && _trophySparkleLayer.Visible != sparkleVisible)
            _trophySparkleLayer.Visible = sparkleVisible;
        if (sparkleActive)
        {
            AdvanceTrophySparkles(Mathf.Clamp((float)delta, 0f, 0.1f));
            TrophySparkleMaxLive = Math.Max(TrophySparkleMaxLive, _trophySparkles.Count);
            if (sparkleVisible)
                _trophySparkleLayer?.QueueRedraw();
        }

        // Modal dialogs own the mouse; the tooltip/hover stay hidden while any modal is open
        // (1051 UpdateTooltip 652 blocks DIALOG_MESSAGE; other dialogs intercept the pointer).
        // Closing the dialog re-evaluates this each frame, so hover+tooltip restore immediately.
        var canHover = hasTrophy && !modal && !_transitioning &&
                       _phase is Phase.Opening or Phase.Sign or Phase.Idle;
        _trophyHovered = canHover && _trophyTooltipFont != null && showItem &&
                        TrophyHoverContainsLocal(TrophyPointerLocal);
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
        if (dt <= 0f)
            return;
        // 1051 GameSelector::AddTrophySparkle 407-411: AddTodParticle(85, 380) and the XML's
        // SparkleBottom EmitterOffsetY 130 -> Sparkle at FIXED screen (85,380)/(85,510).
        // TodParticle systems are independent of the menu reanim, so the emitters do NOT ride
        // BG_Left/trophy during anim_open. v1.0.27 T9: the old item-relative anchor inherited
        // BG_Left's -79.8 idle offset and floated the particles ~80px too high. The draw layer is
        // in the content root (centered at Position in 16:9), so convert screen -> local here.
        var top = new Vector2(TrophySparkleX, TrophySparkleTopY) - Position;
        var bottom = new Vector2(TrophySparkleX, TrophySparkleBottomY) - Position;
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
            particle.Spin += Mathf.DegToRad(TrophySparkleSpinDegreesPerSecond) * dt;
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
            Spin = 0f,
            Frame = _trophySparkleRng.RandiRange(0, TrophySparkleFrameCount - 1),
        });
        TrophySparklesSpawned++;
    }

    private void DrawTrophyItem(CanvasItem canvas)
    {
        if (_trophyAtlas == null || !TrophyHasTrophy)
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
            // T11: TodParticle rotates each particle by its accumulated mSpinPosition around the
            // particle centre. DrawSetTransform is local to this CanvasItem; reset after each quad.
            canvas.DrawSetTransform(new Vector2(particle.X, particle.Y), particle.Spin, Vector2.One);
            canvas.DrawTextureRectRegion(_trophySparkleSheet,
                new Rect2(-TrophySparkleFrameSize * 0.5f, -TrophySparkleFrameSize * 0.5f, TrophySparkleFrameSize, TrophySparkleFrameSize),
                source, new Color(1f, 1f, 1f, alpha));
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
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
            maxWidth = Mathf.Max(maxWidth, MeasureTrophyTooltip(font, line));
        var width = maxWidth + 10f;
        var ascent = TrophyTooltipIsCnV2 ? CnV2TooltipAscent : font.Base;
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

    /// <summary>CN_V2 layout measure: the gdi42 TextOut hook advances CN glyphs by
    /// cell_w = BMFont xadvance - 1 (CnV2FontText.cs). EN keeps the 1051 Pico129 BMFont
    /// xadvance. With cn12 (CJK 13 / comma 7) the CN cell widths become 12 / 6, giving the
    /// original 174px silver line, 120px gold line, and the 184 / 130px tooltip boxes.</summary>
    private float MeasureTrophyTooltip(MenuFont font, string text)
    {
        if (!TrophyTooltipIsCnV2)
            return font.Measure(text, 1f);
        var width = 0f;
        foreach (var character in text)
        {
            if (font.TryGetGlyph(character, out var glyph))
                width += Math.Max(1, glyph.XAdvance - 1);
        }
        return width;
    }

    /// <summary>ToolTipWidget::GetLines 25-62 verbatim: split on spaces/newlines and break a
    /// line only at a delimiter once its width has reached mGetsLinesWidth (100 for the empty
    /// title/warning case). CJK chunks are not split per character, exactly like the original.</summary>
    private List<string> WrapTrophyTooltip(string text, MenuFont font, float getsLinesWidth)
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
                lineWidth += MeasureTrophyTooltip(font, label[index].ToString());
                index++;
            }
            if (index < label.Length && lineWidth < getsLinesWidth && label[index] != '\n')
            {
                lineWidth += MeasureTrophyTooltip(font, label[index].ToString());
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
        // ToolTipWidget::Draw 148-152: FillRect(255,255,200 over the whole box) then
        // DrawRect(Black, width-1, height-1) as a 1px ring ON the box bounds. Godot's unfilled
        // DrawRect centers the stroke on the boundary, which put the ring at x-1/y-1 (cream
        // started at the box origin and the outer pixels sat 1px up-left of the 1051 box).
        // A black fill plus an inset cream fill reproduces the original pixel ring exactly:
        // outer border x20..203/y495..540, cream interior x21..202/y496..539 (CN 184x46).
        canvas.DrawRect(new Rect2(origin, size), Colors.Black);
        canvas.DrawRect(new Rect2(origin + new Vector2(1f, 1f), size - new Vector2(2f, 2f)),
            new Color(1f, 1f, 200f / 255f, 1f));
        var ascent = TrophyTooltipIsCnV2 ? CnV2TooltipAscent : _trophyTooltipFont.Base;
        var baseline = origin.Y + 1f + ascent;
        foreach (var line in _trophyTooltipLines)
        {
            DrawTrophyTooltipLine(canvas, _trophyTooltipFont, line, origin.X + size.X * 0.5f, baseline, Colors.Black);
            baseline += ascent + 2f;
        }
    }

    private void DrawTrophyTooltipLine(CanvasItem canvas, MenuFont font, string text, float centerX,
        float baselineY, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        var width = (int)MeasureTrophyTooltip(font, text);
        if (TrophyTooltipIsCnV2)
        {
            // ToolTipWidget::Draw 187: DrawString(aPosX + (mWidth - StringWidth)/2, aPosY +
            // GetAscent()). In CN_V2 the gdi42 hook draws each cn12 glyph at the pen origin
            // (xoffset 0) and advances by cell_w; the ink top is baseline - 10 (cn12 base),
            // so ascent 12 puts the 3 lines' ink at 498..509 / 512..523 / 526..537, matching
            // the 800x600 CN_V2 reference capture exactly.
            var pen = Mathf.Floor(centerX - width * 0.5f);
            foreach (var character in text)
            {
                if (!font.TryGetGlyph(character, out var glyph))
                    continue;
                if (glyph.Width > 0 && glyph.Height > 0)
                {
                    canvas.DrawTextureRectRegion(font.Page,
                        new Rect2(pen + glyph.XOffset, baselineY + glyph.YOffset, glyph.Width, glyph.Height),
                        new Rect2(glyph.X, glyph.Y, glyph.Width, glyph.Height), color);
                }
                pen += Math.Max(1, glyph.XAdvance - 1);
            }
            return;
        }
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
        var over = TrophyHoverContainsLocal(local);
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
            OpenTrophyCreditsConfirm();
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
