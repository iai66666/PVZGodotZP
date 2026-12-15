using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r21 runtime SeedPacket acceptance probe. Loads the real LevelScene (--level=1-1 or 1-2,
/// --start-phase=battle), freezes the 100 Hz clock after battle starts, then drives real
/// runtime state (sun / PlantDef.Cost / reanim texture override / selection / planting) and
/// saves full 800x600 viewports + 50x70 card crops for every step. Run at --fixed-fps 30
/// and 60; because every step seeks/steps the same runtime ticks, the card crops must be
/// byte-identical between both runs.
///   godot --path . --resolution 800x600 --fixed-fps 30 -- --scene=res://src/Dev/SeedPacketR21Probe.tscn
///        --level=1-2 --start-phase=battle --mute --max-fps=30 --r21-out=work/cards-r21/run30
/// </summary>
public partial class SeedPacketR21Probe : Node
{
    private string _outDir = "work/cards-r21/probe";
    private string _levelId = "1-2";
    private string _tag = string.Empty;
    private int _fps = 60;
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private GameData? _data;
    private LevelAssets? _assets;
    private RuntimeSeedPacketRenderer? _packets;
    private MenuFont? _priceFont;
    private MethodInfo? _cardArtRect;
    private int _captures;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target) as T;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r21-out=", StringComparison.Ordinal)) _outDir = raw["--r21-out=".Length..];
            else if (raw.StartsWith("--r21-tag=", StringComparison.Ordinal)) _tag = raw["--r21-tag=".Length..];
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _levelId = raw["--level=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal) &&
                     int.TryParse(raw["--max-fps=".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps))
                _fps = fps;
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"R21 PROBE ready level={_levelId} fps={_fps} out={_outDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task RunAsync()
    {
        try
        {
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
            if (packed == null)
                throw new InvalidOperationException("LevelScene.tscn missing");
            _level = packed.Instantiate<LevelScene>();
            AddChild(_level);
            _runtime = Field<LevelRuntime>(_level, "_runtime");
            _data = Field<GameData>(_level, "_data");
            _assets = Field<LevelAssets>(_level, "_assets");
            _packets = Field<RuntimeSeedPacketRenderer>(_level, "_packetRenderer");
            _priceFont = Field<MenuFont>(_level, "_fontPrice");
            _cardArtRect = typeof(LevelScene).GetMethod("CardArtRect", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_runtime == null || _data == null || _assets == null || _packets == null || _priceFont == null || _cardArtRect == null)
                throw new InvalidOperationException("LevelScene reflection failed (runtime/data/assets/packetRenderer/fontPrice/CardArtRect)");
            CheckPriceFont();
            var guard = 0;
            while (_runtime.Phase != LevelPhase.Battle && guard++ < 600)
                await NextFrames();
            if (_runtime.Phase != LevelPhase.Battle)
                throw new InvalidOperationException($"never reached Battle (phase={_runtime.Phase})");
            // Deterministic captures: freeze the clock and only Step/Seek explicitly.
            Engine.TimeScale = 0.0;
            await NextFrames(4);

            var cards = _runtime.BattleCards.ToList();
            if (cards.Count == 0)
                throw new InvalidOperationException("battle has no seed bank cards");
            var targetSlot = cards.Count - 1;
            var targetSeed = cards[targetSlot].SeedId;
            var targetDef = _data.GetPlant(targetSeed);
            var originalCost = targetDef.Cost;

            // Fix the probe's battle sun to 50 for both levels (1-1 legitimately starts at
            // 150 and 1-2 at 50) so the 1-1/1-2 crops exercise identical style states.
            if (_runtime.Sun != 50)
            {
                GD.Print($"R21 MUTATE sun level-start {_runtime.Sun} -> 50 (probe baseline only)");
                SetSun(50);
            }
            await Capture("01_battle_start_sun50");

            // CollectSun() only counts collected sun in the runtime (no money change); set the
            // live battle sun directly for a deterministic both-affordable style capture.
            SetSun(125);
            GD.Print($"R21 MUTATE sun 50 -> {_runtime.Sun} (affordability: peashooter 100 / sunflower 50)");
            await Capture("02_both_bright_sun125");

            // 1) cost linkage: edit PlantDef.Cost only; the next frame must draw the new price.
            targetDef.Cost = originalCost + 25;
            GD.Print($"R21 MUTATE cost seed={targetSeed} from={originalCost} to={targetDef.Cost} (affordable at sun={_runtime.Sun})");
            await Capture("03_cost_plus25");
            targetDef.Cost = 150;
            GD.Print($"R21 MUTATE cost seed={targetSeed} to={targetDef.Cost} (unaffordable at sun={_runtime.Sun} → gray 128)");
            await Capture("04_cost150_gray");
            targetDef.Cost = originalCost;
            GD.Print($"R21 MUTATE cost seed={targetSeed} restored={targetDef.Cost}");
            await Capture("05_cost_restored");

            // 2) texture linkage: re-point one symbol of the plant's own idle first frame.
            if (!_packets.TryGetPlantArt(targetSeed, out var art) || !art.HasPlant)
                throw new InvalidOperationException($"runtime plant art missing for {targetSeed}");
            var definition = _assets.Reanim(art.BodyDefinition)
                             ?? throw new InvalidOperationException($"reanim definition missing {art.BodyDefinition}");
            var symbol = art.ImageSymbols.FirstOrDefault(s => s.Contains("HEAD", StringComparison.OrdinalIgnoreCase))
                         ?? art.ImageSymbols.FirstOrDefault()
                         ?? throw new InvalidOperationException("no image symbols in first frame");
            var originalTexture = definition.GetTexture(symbol)?.Texture
                                  ?? throw new InvalidOperationException($"no texture for {symbol}");
            var swapped = MakeChangedTexture(originalTexture, out var swappedImage);
            swappedImage.SavePng(Path.Combine(AbsolutePath(_outDir), "sunflower_or_target_texture_swapped.png"));
            var buildsBefore = _packets.RasterizedCount;
            definition.OverrideTexture(symbol, swapped);
            GD.Print($"R21 MUTATE texture seed={targetSeed} symbol={symbol} originalTexture={originalTexture.GetInstanceId()} " +
                     $"swappedTexture={swapped.GetInstanceId()} buildsBefore={buildsBefore}");
            await Capture("06_texture_swapped");
            GD.Print($"R21 MUTATE texture rebuildCount={_packets.RasterizedCount - buildsBefore} " +
                     $"reason={_packets.LastRebuildReason} (must be 1 / source-key-changed)");
            if (_packets.RasterizedCount - buildsBefore != 1)
                throw new InvalidOperationException("texture override did not trigger exactly one cached-frame rebuild");
            definition.OverrideTexture(symbol, originalTexture);
            await Capture("07_texture_restored");

            // 3) style linkage: selected (Deactivate → full 70 px dark, price stays black).
            var selectedBefore = _runtime.Sun;
            if (!_runtime.SelectBattleCard(targetSlot))
                throw new InvalidOperationException($"SelectBattleCard({targetSlot}) failed at sun={_runtime.Sun}");
            GD.Print($"R21 MUTATE selected slot={targetSlot} seed={targetSeed} sun={selectedBefore} selected={_runtime.SelectedCard}");
            await Capture("08_selected_full_dark");
            _runtime.CancelBattleSelection(false);
            await Capture("09_selection_cancelled");

            // 4) style linkage: cooldown after planting (partial dark clip = round(68*p)+2).
            var plantOk = _runtime.TryPlant(targetSlot, 2, 2);
            GD.Print($"R21 MUTATE plant slot={targetSlot} seed={targetSeed} grid=(2,2) ok={plantOk} sun={_runtime.Sun} " +
                     $"cooldown={_runtime.BattleCards[targetSlot].CooldownTicks}/{_runtime.BattleCards[targetSlot].RechargeTicks}");
            if (!plantOk)
                throw new InvalidOperationException($"TryPlant({targetSlot},2,2) failed");
            await Capture("10_cooldown_start");
            var stepped = 0;
            while (_runtime.BattleCards[targetSlot].CooldownTicks > 375 && stepped++ < 900)
                _runtime.Step();
            GD.Print($"R21 MUTATE cooldown stepped={stepped} remaining={_runtime.BattleCards[targetSlot].CooldownTicks}");
            await Capture("11_cooldown_half");
            stepped = 0;
            while (_runtime.BattleCards[targetSlot].CooldownTicks > 0 && stepped++ < 900)
                _runtime.Step();
            GD.Print($"R21 MUTATE cooldown done stepped={stepped} remaining={_runtime.BattleCards[targetSlot].CooldownTicks}");
            await Capture("12_cooldown_done");

            GD.Print($"R21 PROBE DONE level={_levelId} fps={_fps} captures={_captures} rasterized={_packets.RasterizedCount} " +
                     $"artRequests={_packets.ArtRequests} hits={_packets.ArtCacheHits} misses={_packets.ArtCacheMisses} " +
                     $"tick={_runtime.BattleTick} sun={_runtime.Sun}");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R21 PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private void SetSun(int value)
    {
        var field = typeof(LevelRuntime).GetField("_battleSun", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("LevelRuntime._battleSun not found");
        field.SetValue(_runtime, value);
    }

    private void CheckPriceFont()
    {
        var width50 = _priceFont!.Measure("50", 1f);
        var width100 = _priceFont.Measure("100", 1f);
        var width125 = _priceFont.Measure("125", 1f);
        var ascent = SeedPacketLayout.CostAscent;
        var baselineAt8 = SeedPacketLayout.CostBaselineY(8f, ascent);
        GD.Print($"R22 PRICE font={_priceFont.Name} base={_priceFont.Base} lineHeight={_priceFont.LineHeight} " +
                 $"nativeAscent={ascent.ToString("0.##", CultureInfo.InvariantCulture)} " +
                 $"width50={width50.ToString("0.##", CultureInfo.InvariantCulture)} " +
                 $"width100={width100.ToString("0.##", CultureInfo.InvariantCulture)} " +
                 $"width125={width125.ToString("0.##", CultureInfo.InvariantCulture)} " +
                 $"baselineAtY8={baselineAt8.ToString("0.##", CultureInfo.InvariantCulture)}");
        if (_priceFont.Base != 10 || _priceFont.LineHeight != 12 ||
            width50 != 14f || width100 != 20f || width125 != 20f ||
            SeedPacketLayout.CostAscent != 10f || baselineAt8 != 72f)
            throw new InvalidOperationException("r22 Pico129 price metrics drifted from native ascent=10/base=10/widths 14,20,20/baseline72");
    }

    private static ImageTexture MakeChangedTexture(Texture2D original, out Image changedImage)
    {
        var image = original.GetImage();
        if (image == null || image.IsEmpty())
            throw new InvalidOperationException("source texture returned an empty image");
        if (image.IsCompressed())
            image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        var width = image.GetWidth();
        var height = image.GetHeight();
        var bytes = image.GetData();
        for (var i = 0; i + 3 < bytes.Length; i += 4)
        {
            if (bytes[i + 3] == 0)
                continue;
            bytes[i] = 255;
            bytes[i + 1] = (byte)(32 + (i / 4) % 96);
            bytes[i + 2] = 220;
        }
        changedImage = Image.CreateFromData(width, height, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(changedImage);
    }

    private async Task Capture(string name)
    {
        await NextFrames(3);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image is null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var dir = AbsolutePath(_outDir);
        var cardsDir = Path.Combine(dir, "cards");
        Directory.CreateDirectory(cardsDir);
        var path = Path.Combine(dir, _tag + name + ".png");
        var err = image.SavePng(path);
        if (err != Error.Ok)
            throw new InvalidOperationException($"SavePng failed {err}: {path}");
        _captures++;
        LogState(name);
        var cardCount = _runtime!.BattleCards.Count;
        for (var slot = 0; slot < cardCount; slot++)
        {
            var rect = (Rect2)(_cardArtRect!.Invoke(_level, new object[] { slot }) ?? default(Rect2));
            var crop = image.GetRegion(new Rect2I((int)rect.Position.X, (int)rect.Position.Y, 50, 70));
            var cropPath = Path.Combine(cardsDir, $"{_tag}{name}_slot{slot}_{_runtime.BattleCards[slot].SeedId}.png");
            var cropErr = crop.SavePng(cropPath);
            if (cropErr != Error.Ok)
                throw new InvalidOperationException($"crop SavePng failed {cropErr}: {cropPath}");
        }
        GD.Print($"R21 SHOT name={name} path={path} tick={_runtime.BattleTick} sun={_runtime.Sun}");
    }

    private void LogState(string name)
    {
        var cards = _runtime!.BattleCards;
        GD.Print($"R21 STATE step={name} phase={_runtime.Phase} battleTick={_runtime.BattleTick} timeline={_runtime.TimelineTick} " +
                 $"sun={_runtime.Sun} selected={_runtime.SelectedCard} cards={string.Join(",", cards.Select(c => c.SeedId))}");
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var card = cards[slot];
            var cost = _data!.GetPlant(card.SeedId).Cost;
            var selected = _runtime.SelectedCard == slot;
            var style = SeedPacketLayout.ResolveStyle(_runtime.Phase == LevelPhase.Battle, _runtime.Sun, cost, selected,
                card.CooldownTicks, card.RechargeTicks, true);
            _packets!.TryGetPlantArt(card.SeedId, out var art);
            GD.Print($"R21 PACKET step={name} slot={slot} seed={card.SeedId} cost={cost} cooldown={card.CooldownTicks}/{card.RechargeTicks} " +
                     $"selected={selected} gray={style.Grayness} percentDark={style.PercentDark.ToString("0.####", CultureInfo.InvariantCulture)} " +
                     $"darkHeight={SeedPacketLayout.DarkHeight(style.PercentDark).ToString("0.##", CultureInfo.InvariantCulture)} " +
                     $"artKey={art.SourceDigest} body={art.BodyDefinition}/{art.BodyAnimation}@{art.BodyStartFrame} " +
                     $"head={art.HeadDefinition}/{art.HeadAnimation}@{art.HeadStartFrame} parts={art.PartCount} symbols={art.ImageSymbols.Count}");
        }
    }
}
