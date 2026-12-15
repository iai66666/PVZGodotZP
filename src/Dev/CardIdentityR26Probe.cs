using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r26-card-identity dev probe. Pure renderer harness: draws CardIdentity cards with the
/// real RuntimeSeedPacketRenderer on a neutral 800x600 board, captures crops and checks
/// (in work/r26-cards/analyze.py) EXPLODE_O_NUT non-Actor art, price omission, gray/cooldown
/// behavior, the 1-10 seven-card pool, and image-backed non-Actor cards.
/// Run at --fixed-fps 30 and 60; all captures must be byte-identical between fps.
///   godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/CardIdentityR26Probe.tscn
///        --max-fps=60 --r26-out=work/r26-cards/run60
/// </summary>
public partial class CardIdentityR26Probe : Node
{
    private string _outDir = "work/r26-cards/probe";
    private int _fps = 60;
    private LevelAssets? _assets;
    private GameData? _data;
    private CardCatalog? _catalog;
    private RuntimeSeedPacketRenderer? _renderer;
    private R26Canvas? _canvas;
    private MenuFont? _fontPrice;
    private readonly List<(string Name, Vector2 Pos)> _shots = new();
    private readonly List<Action<CanvasItem>> _drawOps = new();
    private float _animOffset;
    private bool _animMode;
    private int _captures;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r26-out=", StringComparison.Ordinal)) _outDir = raw["--r26-out=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal) &&
                     int.TryParse(raw["--max-fps=".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps))
                _fps = fps;
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"R26 PROBE ready fps={_fps} out={_outDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RunAsync()
    {
        try
        {
            _assets = new LevelAssets();
            _data = GameDataLoader.LoadEmbedded();
            _catalog = CardCatalog.LoadEmbedded(_data);
            _renderer = new RuntimeSeedPacketRenderer(_assets, _data, _catalog);
            _fontPrice = _assets.Font("Pico129");
            if (_fontPrice == null)
                throw new InvalidOperationException("Pico129 font missing");
            GD.Print($"R26 CATALOG count={_catalog.Count} plants={_data.Plants.Count} defaultCount={CardCatalog.Default.Count}");
            AssertIdentity("EXPLODE_O_NUT");
            AssertIdentity("WALL_NUT");
            AssertIdentity("SUNFLOWER");

            _canvas = new R26Canvas { Name = "R26Canvas", Position = Vector2.Zero, Size = new Vector2(800, 600),
                MouseFilter = Control.MouseFilterEnum.Ignore, DrawAction = DrawBoard };
            AddChild(_canvas);
            BuildBoard();
            await NextFrames(3);

            foreach (var shot in _shots)
            {
                await Capture(shot.Name, shot.Pos, 50, 70, Path.Combine(AbsolutePath(_outDir), _shotIndex(shot.Name) + "_" + shot.Name + ".png"));
            }
            await Capture("identity_cards_full", Vector2.Zero, 800, 600, Path.Combine(AbsolutePath(_outDir), "00_identity_cards_full.png"),
                includeCrop: false);

            // Deterministic slide-in animation frames (same entry motion as source 2.4:
            // new card starts at +515 px and moves left 1 px per 4 ticks = 0.25 px/tick).
            _animMode = true;
            var animDir = Path.Combine(AbsolutePath(_outDir), "anim");
            Directory.CreateDirectory(animDir);
            var ticks = new[] { 0, 400, 800, 1200, 1600, 2060 };
            for (var i = 0; i < ticks.Length; i++)
            {
                _animOffset = MathF.Max(0f, 515f - ticks[i] * 0.25f);
                _canvas!.QueueRedraw();
                await NextFrames(2);
                var image = GetViewport().GetTexture().GetImage()
                            ?? throw new InvalidOperationException("viewport image is null");
                if (image.GetWidth() != 800 || image.GetHeight() != 600)
                    image.Resize(800, 600, Image.Interpolation.Bilinear);
                var path = Path.Combine(animDir, $"entry_{i}_{ticks[i]}ticks.png");
                var err = image.SavePng(path);
                if (err != Error.Ok)
                    throw new InvalidOperationException($"SavePng failed {err}: {path}");
                _captures++;
                GD.Print($"R26 ANIM frame={i} ticks={ticks[i]} offset={_animOffset.ToString("0.##", CultureInfo.InvariantCulture)} path={path}");
            }
            _animMode = false;

            GD.Print($"R26 PROBE DONE fps={_fps} captures={_captures} rasterized={_renderer.RasterizedCount} " +
                     $"artRequests={_renderer.ArtRequests} hits={_renderer.ArtCacheHits} misses={_renderer.ArtCacheMisses}");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R26 PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private static string _shotIndex(string name) => "crop_" + name;

    private void AssertIdentity(string cardId)
    {
        if (!_catalog!.TryGet(cardId, out var id))
            throw new InvalidOperationException($"card identity missing: {cardId}");
        GD.Print($"R26 ID card={id.Id} nameKey={id.DisplayNameKey} tooltipKey={id.TooltipKey} fallback=\"{id.FallbackName}\" " +
                 $"cost={(id.Cost.HasValue ? id.Cost.Value.ToString(CultureInfo.InvariantCulture) : "null")} showPrice={id.ShowPrice} hasPrice={id.HasPrice} " +
                 $"recharge={id.RechargeTicks} isPlant={id.IsPlant} seedIndex={id.SeedIndex} actorId=\"{id.ActorId}\" " +
                 $"art={id.ArtKind} reanim=\"{id.Reanim}\" anim=\"{id.Animation}\" animTime={id.AnimTime.ToString("0.###", CultureInfo.InvariantCulture)} " +
                 $"tint=({id.ArtTint.R},{id.ArtTint.G},{id.ArtTint.B},{id.ArtTint.A}) source={id.Source}");
    }

    private void AddCard(string name, string cardId, float x, float y, SeedPacketStyle style)
    {
        var pos = new Vector2(x, y);
        _shots.Add((name, pos));
        _drawOps.Add(c => _renderer!.Draw(c, cardId, pos, 1f, style, _fontPrice));
    }

    private void AddIdentity(string name, CardIdentity identity, Vector2 pos, SeedPacketStyle style)
    {
        _shots.Add((name, pos));
        _drawOps.Add(c => _renderer!.Draw(c, identity, pos, 1f, style, _fontPrice));
    }

    private void BuildBoard()
    {
        var conveyor = new SeedPacketStyle(0f, SeedPacketLayout.FullGrayness, false); // free, no cooldown, no price
        // Row 1: 1-5 Wall-nut Bowling card ids. WALL_NUT normal (price 50) is the reference;
        // conveyor style omits the price; EXPLODE_O_NUT must never draw a price.
        AddCard("01_wallnut_normal", "WALL_NUT", 20, 20, SeedPacketStyle.Normal);
        AddCard("02_wallnut_conveyor_noprice", "WALL_NUT", 80, 20, conveyor);
        AddCard("03_explode_conveyor", "EXPLODE_O_NUT", 140, 20, conveyor);
        AddCard("04_explode_normalstyle_still_noprice", "EXPLODE_O_NUT", 200, 20, SeedPacketStyle.Normal);
        AddCard("05_explode_gray128", "EXPLODE_O_NUT", 260, 20, new SeedPacketStyle(0f, SeedPacketLayout.UnaffordableGrayness, false));
        AddCard("06_explode_cooldown_half", "EXPLODE_O_NUT", 320, 20, new SeedPacketStyle(0.5f, SeedPacketLayout.FullGrayness, false));
        AddCard("07_explode_full_dark", "EXPLODE_O_NUT", 380, 20, new SeedPacketStyle(1f, SeedPacketLayout.FullGrayness, false));
        AddCard("08_explode_seed_alias", "SEED_EXPLODE_O_NUT", 440, 20, conveyor);
        AddCard("09_wallnut_gray128", "WALL_NUT", 500, 20, new SeedPacketStyle(0f, SeedPacketLayout.UnaffordableGrayness, false));

        // Row 2: 1-10 conveyor pool (source-15-110 §2.3: Pea20 Cherry20 Wallnut15 Repeater20
        // SnowPea10 Chomper5 PotatoMine10) drawn with free/conveyor style → no price glyph.
        var pool10 = new[] { "PEASHOOTER", "CHERRY_BOMB", "WALL_NUT", "REPEATER", "SNOW_PEA", "CHOMPER", "POTATO_MINE" };
        for (var i = 0; i < pool10.Length; i++)
            AddCard($"10_pool10_conveyor_{pool10[i]}", pool10[i], 20 + i * 60, 110, conveyor);
        // Row 3: same seven in normal style (price visible) for the price-region diff check.
        for (var i = 0; i < pool10.Length; i++)
            AddCard($"11_pool10_normal_{pool10[i]}", pool10[i], 20 + i * 60, 190, SeedPacketStyle.Normal);

        // Row 4: image-backed non-Actor card demo (synthetic identity; art = existing raw
        // Wallnut_body.png texture, explicit 40x40 rect at card-local (5,12)).
        var imageBase = new CardIdentity
        {
            Id = "R26_IMAGE_CARD",
            DisplayNameKey = "R26_IMAGE_CARD",
            TooltipKey = "R26_IMAGE_CARD_TOOLTIP",
            FallbackName = "Image Card",
            Cost = null,
            ShowPrice = false,
            RechargeTicks = 0,
            IsPlant = false,
            ArtKind = CardArtKind.Image,
            ImageFile = "reanim/textures/reanim/Wallnut_body.png",
            ImageX = 5f,
            ImageY = 12f,
            ImageWidth = 40f,
            ImageHeight = 40f,
            Source = "probe-synthetic",
        };
        var imagePriced = new CardIdentity
        {
            Id = "R26_IMAGE_PRICED", DisplayNameKey = "R26_IMAGE_PRICED", TooltipKey = "R26_IMAGE_PRICED_TOOLTIP",
            FallbackName = "Image Priced", Cost = 25, ShowPrice = true, RechargeTicks = 0, IsPlant = false,
            ArtKind = CardArtKind.Image, ImageFile = "reanim/textures/reanim/Wallnut_body.png",
            ImageX = 5f, ImageY = 12f, ImageWidth = 40f, ImageHeight = 40f, Source = "probe-synthetic",
        };
        var imageHiddenCost = new CardIdentity
        {
            Id = "R26_IMAGE_HIDDEN", DisplayNameKey = "R26_IMAGE_HIDDEN", TooltipKey = "R26_IMAGE_HIDDEN_TOOLTIP",
            FallbackName = "Image Hidden Price", Cost = 25, ShowPrice = false, RechargeTicks = 0, IsPlant = false,
            ArtKind = CardArtKind.Image, ImageFile = "reanim/textures/reanim/Wallnut_body.png",
            ImageX = 5f, ImageY = 12f, ImageWidth = 40f, ImageHeight = 40f, Source = "probe-synthetic",
        };
        var baseOnly = new CardIdentity
        {
            Id = "R26_BASE_ONLY", DisplayNameKey = "R26_BASE_ONLY", TooltipKey = "R26_BASE_ONLY_TOOLTIP",
            FallbackName = "Base Only", Cost = null, ShowPrice = false, RechargeTicks = 0, IsPlant = false,
            ArtKind = CardArtKind.None, Source = "probe-synthetic",
        };
        var imageFit = new CardIdentity
        {
            Id = "R26_IMAGE_FIT", DisplayNameKey = "R26_IMAGE_FIT", TooltipKey = "R26_IMAGE_FIT_TOOLTIP",
            FallbackName = "Image Fit", Cost = null, ShowPrice = false, RechargeTicks = 0, IsPlant = false,
            ArtKind = CardArtKind.Image, ImageFile = "reanim/textures/reanim/Wallnut_body.png",
            Source = "probe-synthetic",
        };
        AddIdentity("12_image_noprice", imageBase, new Vector2(20, 280), conveyor);
        AddIdentity("13_image_priced25", imagePriced, new Vector2(80, 280), SeedPacketStyle.Normal);
        AddIdentity("14_image_cost_hidden", imageHiddenCost, new Vector2(140, 280), SeedPacketStyle.Normal);
        AddIdentity("15_base_only", baseOnly, new Vector2(200, 280), conveyor);
        AddIdentity("16_image_fit_default", imageFit, new Vector2(260, 280), conveyor);
    }

    private void DrawBoard(CanvasItem canvas)
    {
        canvas.DrawRect(new Rect2(0, 0, 800, 600), new Color(0.13f, 0.105f, 0.08f));
        if (_animMode)
        {
            // Only the 1-10 conveyor pool row, sliding as a unit from +515 px to rest.
            var conveyor = new SeedPacketStyle(0f, SeedPacketLayout.FullGrayness, false);
            var pool10 = new[] { "PEASHOOTER", "CHERRY_BOMB", "WALL_NUT", "REPEATER", "SNOW_PEA", "CHOMPER", "POTATO_MINE" };
            for (var i = 0; i < pool10.Length; i++)
                _renderer!.Draw(canvas, pool10[i], new Vector2(20 + i * 60 + _animOffset, 110), 1f, conveyor, _fontPrice);
            return;
        }
        foreach (var op in _drawOps)
            op(canvas);
    }

    private async Task Capture(string name, Vector2 pos, int width, int height, string path, bool includeCrop = true)
    {
        _canvas!.QueueRedraw();
        await NextFrames(3);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image is null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        if (includeCrop)
        {
            var crop = image.GetRegion(new Rect2I((int)pos.X, (int)pos.Y, width, height));
            var cropErr = crop.SavePng(path);
            if (cropErr != Error.Ok)
                throw new InvalidOperationException($"crop SavePng failed {cropErr}: {path}");
        }
        else
        {
            var err = image.SavePng(path);
            if (err != Error.Ok)
                throw new InvalidOperationException($"SavePng failed {err}: {path}");
        }
        _captures++;
        GD.Print($"R26 SHOT name={name} path={path} viewport={image.GetWidth()}x{image.GetHeight()}");
    }
}

public partial class R26Canvas : Control
{
    public Action<CanvasItem>? DrawAction { get; set; }
    public override void _Draw() => DrawAction?.Invoke(this);
}
