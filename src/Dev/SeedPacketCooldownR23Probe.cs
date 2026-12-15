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

namespace PVZGodotZP.Dev;

/// <summary>
/// r23 SeedPacket cooldown acceptance probe. Boots the real LevelScene (1-1 / 1-2),
/// freezes the 100 Hz clock and drives real runtime state:
///   user  : 1-2 sun=250 -> plant Sunflower -> sun=200, Pea bright (user screenshot);
///           1-1 natural Peashooter cooldown baseline (natural sun=150 -> plant Pea -> sun=50);
///           375/750 half cooldown captured at natural sun, sun=0 (unaffordable), sun=500.
///   sync  : fresh runtime, sun=500, both 1-2 cards planted in the same tick; captures
///           every 30 ticks of the 750-tick cooldown for both cards + key steps and
///           same-card affordability variants at remaining 375. Measures elapsed ticks
///           from planting to cooldown==0 for each card.
///   data  : edits PlantDef.RechargeTicks (Sunflower 750 -> 1250), rebuilds the battle
///           runtime from the modified PlantDef, verifies card.RechargeTicks==1250 and
///           the cooldown lasts 1250 ticks, half=625.
/// Run at --fixed-fps 30 and 60; every capture is taken after the same manual Step()
/// calls, so the crops must be byte-identical between both runs.
/// </summary>
public partial class SeedPacketCooldownR23Probe : Node
{
    private string _outDir = "work/r23-cardcd/probe";
    private string _levelId = "1-2";
    private string _tag = string.Empty;
    private int _fps = 60;
    private LevelScene? _level;
    private LevelRuntime? _runtime;
    private GameData? _data;
    private RuntimeSeedPacketRenderer? _packets;
    private MethodInfo? _cardArtRect;
    private int _captures;
    private int _checks;
    private int _failures;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target) as T;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r23-out=", StringComparison.Ordinal)) _outDir = raw["--r23-out=".Length..];
            else if (raw.StartsWith("--r23-tag=", StringComparison.Ordinal)) _tag = raw["--r23-tag=".Length..];
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _levelId = raw["--level=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal) &&
                     int.TryParse(raw["--max-fps=".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var fps))
                _fps = fps;
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(Path.Combine(AbsolutePath(_outDir), "cards"));
        GD.Print($"R23 PROBE ready level={_levelId} fps={_fps} tag={_tag} out={_outDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    private static string F(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (!condition)
        {
            _failures++;
            GD.PrintErr($"R23 CHECK FAIL {message}");
        }
        else
        {
            GD.Print($"R23 CHECK ok {message}");
        }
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
            _packets = Field<RuntimeSeedPacketRenderer>(_level, "_packetRenderer");
            _cardArtRect = typeof(LevelScene).GetMethod("CardArtRect", BindingFlags.Instance | BindingFlags.NonPublic);
            if (_runtime == null || _data == null || _packets == null || _cardArtRect == null)
                throw new InvalidOperationException("LevelScene reflection failed (runtime/data/packetRenderer/CardArtRect)");
            var guard = 0;
            while (_runtime.Phase != LevelPhase.Battle && guard++ < 900)
                await NextFrames();
            if (_runtime.Phase != LevelPhase.Battle)
                throw new InvalidOperationException($"never reached Battle (phase={_runtime.Phase})");
            Engine.TimeScale = 0.0;
            await NextFrames(4);
            GD.Print($"R23 BOOT level={_levelId} fps={_fps} phase={_runtime.Phase} tick={_runtime.BattleTick} timeline={_runtime.TimelineTick} sun={_runtime.Sun} cards=[{string.Join(",", _runtime.BattleCards.Select(c => c.SeedId))}]");
            LogGeometryAndArt("boot");

            // -----------------------------------------------------------------
            // 1. User screenshot scenario + natural 1-1 baseline.
            // -----------------------------------------------------------------
            GD.Print("R23 PHASE user");
            var userCards = _runtime.BattleCards;
            // 1-2 user screenshot scenario = Sunflower (the cheap card that stays affordable);
            // 1-1 natural baseline = Peashooter planted from the natural 150 sun.
            var wantedSeed = _levelId == "1-1" ? "PEASHOOTER" : "SUNFLOWER";
            var targetSlot = -1;
            for (var i = 0; i < userCards.Count; i++)
                if (string.Equals(userCards[i].SeedId, wantedSeed, StringComparison.Ordinal)) targetSlot = i;
            if (targetSlot < 0) targetSlot = 0;
            var target = userCards[targetSlot];
            var naturalBattleSun = _runtime.Sun;
            var userStartSun = _levelId == "1-1" ? naturalBattleSun : 250;
            GD.Print($"R23 USER naturalBattleSun={naturalBattleSun} probeStartSun={userStartSun} targetSlot={targetSlot} targetSeed={target.SeedId}");
            SetSun(userStartSun);
            await Capture($"{_tag}user01_before_plant");
            Check(TryPlant(targetSlot, 2, 2), $"user plant slot={targetSlot} seed={target.SeedId} grid=(2,2)");
            Check(target.CooldownTicks == target.RechargeTicks, $"user cooldown starts at RechargeTicks {target.CooldownTicks}/{target.RechargeTicks}");
            GD.Print($"R23 USER afterPlant sun={_runtime.Sun} targetCooldown={target.CooldownTicks}/{target.RechargeTicks} tick={_runtime.BattleTick}");
            await Capture($"{_tag}user02_cd_start");
            var halfTarget = target.RechargeTicks / 2;
            var halfSteps = 0;
            while (target.CooldownTicks > halfTarget && halfSteps++ < 3000)
                _runtime.Step();
            Check(target.CooldownTicks == halfTarget, $"user cooldown half remaining={target.CooldownTicks}/{target.RechargeTicks} afterSteps={halfSteps}");
            GD.Print($"R23 USER half tick={_runtime.BattleTick} sun={_runtime.Sun} targetCooldown={target.CooldownTicks}/{target.RechargeTicks} steps={halfSteps}");
            await Capture($"{_tag}user03_cd_half_naturalSun");
            var naturalHalfSun = _runtime.Sun;
            SetSun(0);
            await Capture($"{_tag}user04_cd_half_sun0_unaffordable");
            SetSun(500);
            await Capture($"{_tag}user05_cd_half_sun500_affordable");
            SetSun(naturalHalfSun);
            await Capture($"{_tag}user06_cd_half_naturalSun_restored");
            var doneSteps = 0;
            while (target.CooldownTicks > 0 && doneSteps++ < 3000)
                _runtime.Step();
            Check(target.CooldownTicks == 0 && halfSteps + doneSteps == target.RechargeTicks,
                $"user cooldown elapsed={halfSteps + doneSteps} recharge={target.RechargeTicks}");
            GD.Print($"R23 TIMING phase=user slot={targetSlot} seed={target.SeedId} recharge={target.RechargeTicks} elapsedSteps={halfSteps + doneSteps} tick={_runtime.BattleTick}");
            await Capture($"{_tag}user07_cd_done");

            // -----------------------------------------------------------------
            // 2. Synchronized cooldown: both cards planted at the same tick, sun=500.
            // -----------------------------------------------------------------
            GD.Print("R23 PHASE sync");
            ResetToBattle();
            SetSun(500);
            await Capture($"{_tag}sync00_bright_all");
            var syncCards = _runtime.BattleCards;
            for (var i = 0; i < syncCards.Count; i++)
            {
                Check(TryPlant(i, i + 1, 2), $"sync plant slot={i} seed={syncCards[i].SeedId} grid=({i + 1},2)");
                Check(syncCards[i].CooldownTicks == syncCards[i].RechargeTicks, $"sync slot={i} seed={syncCards[i].SeedId} cooldown starts {syncCards[i].CooldownTicks}/{syncCards[i].RechargeTicks}");
                Check(syncCards[i].RechargeTicks == _data.GetPlant(syncCards[i].SeedId).RechargeTicks, $"sync slot={i} RechargeTicks comes from PlantDef data {syncCards[i].RechargeTicks}");
            }
            var syncPlantedTick = _runtime.BattleTick;
            var syncZeroAt = Enumerable.Repeat(-1, syncCards.Count).ToArray();
            var totalSyncSteps = 0;
            GD.Print($"R23 SYNC planted tick={syncPlantedTick} sun={_runtime.Sun} cards=[{string.Join(",", syncCards.Select(c => $"{c.SeedId}:{c.CooldownTicks}/{c.RechargeTicks}"))}]");
            await Capture($"{_tag}sync01_cd_start");
            void AdvanceTo(int remaining)
            {
                var stepGuard = 0;
                while (stepGuard++ < 5000 && _runtime.BattleCards.Any(c => c.CooldownTicks > remaining))
                {
                    _runtime.Step();
                    totalSyncSteps++;
                    for (var i = 0; i < _runtime.BattleCards.Count; i++)
                        if (_runtime.BattleCards[i].CooldownTicks <= 0 && syncZeroAt[i] < 0)
                            syncZeroAt[i] = totalSyncSteps;
                }
                var actual = string.Join(",", _runtime.BattleCards.Select(c => $"{c.SeedId}:{c.CooldownTicks}/{c.RechargeTicks}"));
                Check(_runtime.BattleCards.All(c => c.CooldownTicks == remaining), $"sync advanceTo({remaining}) actual=[{actual}] steps={totalSyncSteps} tick={_runtime.BattleTick}");
            }
            var schedule = new List<int>();
            for (var r = 720; r >= 30; r -= 30) schedule.Add(r);
            schedule.Add(375);
            schedule.Add(38);
            schedule.Add(1);
            schedule.Add(0);
            schedule.Sort((a, b) => b.CompareTo(a));
            foreach (var remaining in schedule)
            {
                AdvanceTo(remaining);
                if (remaining == 600)
                {
                    await Capture($"{_tag}sync02_cd600");
                }
                else if (remaining == 375)
                {
                    await Capture($"{_tag}sync03_cd375_affordable");
                    SetSun(0);
                    await Capture($"{_tag}sync04_cd375_sun0");
                    SetSun(80);
                    await Capture($"{_tag}sync05_cd375_sun80");
                    SetSun(500);
                    await Capture($"{_tag}sync06_cd375_sun500_restored");
                }
                else if (remaining == 150)
                {
                    await Capture($"{_tag}sync07_cd150");
                }
                else if (remaining == 38)
                {
                    await Capture($"{_tag}sync08_cd38");
                }
                else if (remaining == 1)
                {
                    await Capture($"{_tag}sync09_cd1");
                }
                else if (remaining == 0)
                {
                    await Capture($"{_tag}sync10_cd0_ready");
                }
                else
                {
                    await Capture($"{_tag}sweep_r{remaining:000}", fullScreen: false);
                }
            }
            Check(totalSyncSteps == 750, $"sync total Step() calls={totalSyncSteps} (stock RechargeTicks=750)");
            for (var i = 0; i < syncCards.Count; i++)
            {
                Check(syncZeroAt[i] == syncCards[i].RechargeTicks, $"sync TIMING slot={i} seed={syncCards[i].SeedId} elapsedTicks={syncZeroAt[i]} recharge={syncCards[i].RechargeTicks}");
                GD.Print($"R23 TIMING phase=sync slot={i} seed={syncCards[i].SeedId} recharge={syncCards[i].RechargeTicks} measuredTicks={syncZeroAt[i]} plantedTick={syncPlantedTick} zeroAtTick={syncPlantedTick + syncZeroAt[i]} tickNow={_runtime.BattleTick}");
            }

            // -----------------------------------------------------------------
            // 3. Data-driven recharge: edit PlantDef.RechargeTicks, rebuild runtime.
            // -----------------------------------------------------------------
            var sunflowerDef = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, "SUNFLOWER", StringComparison.Ordinal));
            if (_levelId == "1-2" && sunflowerDef != null)
            {
                GD.Print("R23 PHASE data");
                var oldRecharge = sunflowerDef.RechargeTicks;
                sunflowerDef.RechargeTicks = 1250;
                GD.Print($"R23 MUTATE data seed=SUNFLOWER rechargeTicks {oldRecharge}->{sunflowerDef.RechargeTicks}");
                ResetToBattle();
                var dataCards = _runtime.BattleCards;
                LogGeometryAndArt("data");
                var dataSunSlot = -1;
                for (var i = 0; i < dataCards.Count; i++)
                {
                    var card = dataCards[i];
                    var def = _data.GetPlant(card.SeedId);
                    GD.Print($"R23 DATA cardSlot={i} seed={card.SeedId} cardRecharge={card.RechargeTicks} defRecharge={def.RechargeTicks}");
                    Check(card.RechargeTicks == def.RechargeTicks, $"data slot={i} seed={card.SeedId} card.RechargeTicks={card.RechargeTicks} mirrors PlantDef.RechargeTicks={def.RechargeTicks}");
                    if (string.Equals(card.SeedId, "SUNFLOWER", StringComparison.Ordinal)) dataSunSlot = i;
                }
                Check(dataSunSlot >= 0 && dataCards[dataSunSlot].RechargeTicks == 1250, "data sunflower card.RechargeTicks==1250 after runtime rebuild");
                SetSun(500);
                await Capture("data00_override_bright");
                if (dataSunSlot >= 0)
                {
                    Check(TryPlant(dataSunSlot, 4, 2), "data plant sunflower slot=" + dataSunSlot + " grid=(4,2)");
                    Check(dataCards[dataSunSlot].CooldownTicks == 1250, $"data sunflower CooldownTicks starts at 1250 (actual {dataCards[dataSunSlot].CooldownTicks})");
                    await Capture("data01_override_cd_start");
                    var dataHalfSteps = 0;
                    while (dataCards[dataSunSlot].CooldownTicks > 625 && dataHalfSteps++ < 4000)
                        _runtime.Step();
                    Check(dataCards[dataSunSlot].CooldownTicks == 625, $"data sunflower half cooldown remaining={dataCards[dataSunSlot].CooldownTicks}/1250 afterSteps={dataHalfSteps}");
                    await Capture("data02_override_cd_half625");
                    var dataDoneSteps = 0;
                    while (dataCards[dataSunSlot].CooldownTicks > 0 && dataDoneSteps++ < 4000)
                        _runtime.Step();
                    Check(dataCards[dataSunSlot].CooldownTicks == 0 && dataHalfSteps + dataDoneSteps == 1250,
                        $"data sunflower cooldown elapsed={dataHalfSteps + dataDoneSteps} expected=1250 (halfSteps={dataHalfSteps} doneSteps={dataDoneSteps})");
                    GD.Print($"R23 TIMING phase=data slot={dataSunSlot} seed=SUNFLOWER recharge={dataCards[dataSunSlot].RechargeTicks} measuredTicks={dataHalfSteps + dataDoneSteps} halfSteps={dataHalfSteps}");
                    await Capture("data03_override_cd_done");
                }
            }

            GD.Print($"R23 PROBE DONE level={_levelId} fps={_fps} captures={_captures} checks={_checks} failures={_failures} rasterized={_packets.RasterizedCount}");
            GetTree().Quit(_failures == 0 ? 0 : 3);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R23 PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private Rect2 CardRect(int slot) =>
        (Rect2)(_cardArtRect!.Invoke(_level, new object[] { slot }) ?? default(Rect2));

    private void SetSun(int value)
    {
        var field = typeof(LevelRuntime).GetField("_battleSun", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("LevelRuntime._battleSun not found");
        var before = _runtime!.Sun;
        field.SetValue(_runtime, value);
        GD.Print($"R23 MUTATE sun {before}->{value} tick={_runtime.BattleTick}");
    }

    private bool TryPlant(int slot, int gridX, int gridY)
    {
        var card = _runtime!.BattleCards[slot];
        var ok = _runtime.TryPlant(slot, gridX, gridY);
        GD.Print($"R23 PLANT slot={slot} seed={card.SeedId} grid=({gridX},{gridY}) ok={ok} sun={_runtime.Sun} cooldown={card.CooldownTicks}/{card.RechargeTicks} tick={_runtime.BattleTick}");
        return ok;
    }

    private void ResetToBattle()
    {
        var rebuild = typeof(LevelScene).GetMethod("RebuildActorsAndRuntime", BindingFlags.Instance | BindingFlags.NonPublic)
                      ?? throw new InvalidOperationException("LevelScene.RebuildActorsAndRuntime not found");
        rebuild.Invoke(_level, null);
        _runtime = Field<LevelRuntime>(_level!, "_runtime") ?? throw new InvalidOperationException("runtime missing after rebuild");
        _packets = Field<RuntimeSeedPacketRenderer>(_level!, "_packetRenderer") ?? throw new InvalidOperationException("renderer missing after rebuild");
        var apply = typeof(LevelScene).GetMethod("ApplyStartPhase", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new InvalidOperationException("LevelScene.ApplyStartPhase not found");
        apply.Invoke(_level, new object[] { "battle" });
        GD.Print($"R23 RESET phase={_runtime.Phase} tick={_runtime.BattleTick} timeline={_runtime.TimelineTick} cards=[{string.Join(",", _runtime.BattleCards.Select(c => c.SeedId))}]");
        if (_runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException("ResetToBattle did not reach Battle (phase=" + _runtime.Phase + ")");
    }

    private void LogGeometryAndArt(string phase)
    {
        var cards = _runtime!.BattleCards;
        GD.Print($"R23 GEOM phase={phase} layout={SeedPacketLayout.Width}x{SeedPacketLayout.Height} plantFrame={SeedPacketLayout.PlantFrameScreenWidth}x{SeedPacketLayout.PlantFrameScreenHeight} plantOrigin=({F(SeedPacketLayout.PlantFrameOriginX)},{F(SeedPacketLayout.PlantFrameOriginY)}) darkRGB={SeedPacketLayout.DarkRGB} fullGray={SeedPacketLayout.FullGrayness} unaffordableGray={SeedPacketLayout.UnaffordableGrayness}");
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var card = cards[slot];
            var plant = _data!.GetPlant(card.SeedId);
            var rect = CardRect(slot);
            GD.Print($"R23 CARD phase={phase} slot={slot} seed={card.SeedId} actor={card.ActorId} cost={plant.Cost} cardRecharge={card.RechargeTicks} dataRecharge={plant.RechargeTicks} rect=({rect.Position.X},{rect.Position.Y},{rect.Size.X},{rect.Size.Y})");
            Check(Math.Abs(rect.Size.X - 50f) < 0.001f && Math.Abs(rect.Size.Y - 70f) < 0.001f, $"geometry slot={slot} seed={card.SeedId} card rect {rect.Size.X}x{rect.Size.Y} == 50x70");
            Check(card.RechargeTicks == plant.RechargeTicks, $"recharge slot={slot} seed={card.SeedId} card={card.RechargeTicks} data={plant.RechargeTicks}");
            if (_packets!.TryGetPlantArt(card.SeedId, out var art))
            {
                var nw = art.NativeFrame?.GetWidth() ?? 0;
                var nh = art.NativeFrame?.GetHeight() ?? 0;
                var hw = art.HalfFrame?.GetWidth() ?? 0;
                var hh = art.HalfFrame?.GetHeight() ?? 0;
                GD.Print($"R23 ART phase={phase} slot={slot} seed={card.SeedId} key={art.SourceDigest} body={art.BodyDefinition}/{art.BodyAnimation}@{art.BodyStartFrame} animTime={F(art.BodyAnimTime)} framePos={F(art.BodyFramePosition)} parts={art.PartCount} symbols={art.ImageSymbols.Count} native={nw}x{nh} half={hw}x{hh}");
                Check(nw == 120 && nh == 120 && hw == 60 && hh == 60, $"art slot={slot} seed={card.SeedId} cached frames 120x120/native 60x60/half");
            }
            else
            {
                Check(false, $"art slot={slot} seed={card.SeedId} missing");
            }
        }
    }

    private async Task Capture(string name, bool fullScreen = true)
    {
        await NextFrames(3);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image is null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var dir = AbsolutePath(_outDir);
        var cardsDir = Path.Combine(dir, "cards");
        if (fullScreen)
        {
            var path = Path.Combine(dir, name + ".png");
            var err = image.SavePng(path);
            if (err != Error.Ok)
                throw new InvalidOperationException($"SavePng failed {err}: {path}");
        }
        _captures++;
        LogState(name);
        var cards = _runtime!.BattleCards;
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var rect = CardRect(slot);
            var crop = image.GetRegion(new Rect2I((int)rect.Position.X, (int)rect.Position.Y, 50, 70));
            var cropPath = Path.Combine(cardsDir, $"{name}_slot{slot}_{cards[slot].SeedId}.png");
            var cropErr = crop.SavePng(cropPath);
            if (cropErr != Error.Ok)
                throw new InvalidOperationException($"crop SavePng failed {cropErr}: {cropPath}");
        }
        if (fullScreen)
            GD.Print($"R23 SHOT name={name} tick={_runtime.BattleTick} sun={_runtime.Sun}");
    }

    private void LogState(string name)
    {
        var cards = _runtime!.BattleCards;
        GD.Print($"R23 STATE name={name} phase={_runtime.Phase} battleTick={_runtime.BattleTick} timeline={_runtime.TimelineTick} sun={_runtime.Sun} selected={_runtime.SelectedCard} cards={string.Join(",", cards.Select(c => c.SeedId))}");
        for (var slot = 0; slot < cards.Count; slot++)
        {
            var card = cards[slot];
            var cost = _data!.GetPlant(card.SeedId).Cost;
            var selected = _runtime.SelectedCard == slot;
            var style = SeedPacketLayout.ResolveStyle(_runtime.Phase == LevelPhase.Battle, _runtime.Sun, cost, selected,
                card.CooldownTicks, card.RechargeTicks, true);
            var expectedBase = style.Grayness != 255 ? style.Grayness : style.PercentDark > 0f ? 128 : 255;
            GD.Print($"R23 PACKET step={name} slot={slot} seed={card.SeedId} cost={cost} cooldown={card.CooldownTicks}/{card.RechargeTicks} selected={selected} gray={style.Grayness} percentDark={F(style.PercentDark)} darkHeight={F(SeedPacketLayout.DarkHeight(style.PercentDark))} expectedBaseGray={expectedBase}");
        }
    }
}
