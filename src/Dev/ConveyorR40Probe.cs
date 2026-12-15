using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40 conveyor acceptance probe. Boots the REAL LevelScene on 1-5 / 1-10 in Battle,
/// freezes the simulation clock (Engine.TimeScale=0) and drives the REAL viewport with
/// InputEventMouseButton/Motion/Key so every screenshot is taken at an exact BattleTick.
/// It therefore produces identical frames at --fixed-fps 30 and 60 for pixel comparison.
/// Probe-only: wave countdown is parked far in the future to capture a clean belt gallery.
///   Godot_console.exe --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/ConveyorR40Probe.tscn
///       --level=1-10 --start-phase=battle --max-fps=60 --mute --r40-fps=60 --r40-out=work/conveyor-r40/probe/f60_110
/// </summary>
public partial class ConveyorR40Probe : Node
{
    private const int RestTick = 2264; // 1-5: 6 cards; 1-10: first card at offset 0, sixth enters at x=585
    private const int GalleryTick = 4800; // after one card was used: belt refills to 10 resting packets
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private string _outDir = "work/conveyor-r40/probe";
    private string _profileDir = "work/conveyor-r40/profiles";
    private string _levelArg = "1-5";
    private int _fps = 60;
    private int _passed;
    private int _failed;
    private int _captures;
    private bool _finished;
    private LevelScene? _scene;
    private LevelRuntime? _runtime;
    private Vector2 _mouse = new(-1000f, -1000f);
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r40-out=", StringComparison.Ordinal)) _outDir = raw["--r40-out=".Length..];
            else if (raw.StartsWith("--r40-profile-dir=", StringComparison.Ordinal)) _profileDir = raw["--r40-profile-dir=".Length..];
            else if (raw.StartsWith("--r40-fps=", StringComparison.Ordinal)) int.TryParse(raw["--r40-fps=".Length..], out _fps);
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _levelArg = raw["--level=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        _profileDir = _profileDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        GD.Print($"R40 CONVEYOR PROBE ready level={_levelArg} fps={_fps} out={_outDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value) =>
        target.GetType().GetField(name, Flags)!.SetValue(target, value);

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R40 PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R40 FAIL " + name + " detail=" + detail);
        }
    }

    private void Finish(int exitCode)
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R40 SUMMARY level={_levelArg} fps={_fps} pass={_passed} fail={_failed} captures={_captures}");
        GetTree().Quit(exitCode);
    }

    private string WriteProfile()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").ToList();
        var level = _levelArg == "1-10" ? 10 : 5;
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "ConveyorR40Probe",
            ["Language"] = "en",
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(_profileDir), $"profile_{_levelArg.Replace('-', '_')}_{_fps}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<Image> Shot(string name)
    {
        await NextFrames(2);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), name + ".png");
        var error = image.SavePng(path);
        if (error != Error.Ok)
            throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        if (_runtime != null)
        {
            var cardText = string.Join(",", _runtime.BattleCards.Select(card => $"{card.CardId}@{card.OffsetX.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
            File.AppendAllText(Path.Combine(AbsolutePath(_outDir), "states.tsv"),
                $"{name}\t{_runtime.BattleTick}\t{_runtime.ConveyorBeltFrame}\t{_runtime.SelectedCard}\t{cardText}\n");
        }
        GD.Print($"R40 SHOT name={name} path={path}");
        return image;
    }

    private void MoveMouse(Vector2 point)
    {
        var e = new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        };
        _mouse = point;
        GetViewport().PushInput(e, true);
    }

    private void PressMouse(Vector2 point)
    {
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
    }

    private void ReleaseMouse(Vector2 point)
    {
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
    }

    private async Task ClickAt(Vector2 point, int postFrames = 2)
    {
        MoveMouse(point);
        await NextFrames(1);
        PressMouse(point);
        await NextFrames(1);
        ReleaseMouse(point);
        await NextFrames(postFrames);
    }

    private async Task PressEscape()
    {
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false }, true);
        await NextFrames(2);
    }

    private static string CardsText(LevelRuntime runtime) => string.Join(" ", runtime.BattleCards.Select(
        card => $"[{card.Slot}:{card.CardId}@{card.OffsetX:0.#}]"));

    private static float[] Offsets(LevelRuntime runtime) => runtime.BattleCards.Select(card => card.OffsetX).ToArray();

    private static bool Same(float[] a, params float[] b) => a.Length == b.Length && a.Zip(b).All(pair => MathF.Abs(pair.First - pair.Second) < 0.001f);

    private async Task RunAsync()
    {
        try
        {
            var profile = WriteProfile();
            OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
            Engine.TimeScale = 1.0;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                         ?? throw new InvalidOperationException("LevelScene.tscn missing");
            _scene = packed.Instantiate<LevelScene>();
            AddChild(_scene);
            var rt = Field<LevelRuntime>(_scene, "_runtime")
                     ?? throw new InvalidOperationException("LevelScene._runtime missing");
            _runtime = rt;
            var statesPath = Path.Combine(AbsolutePath(_outDir), "states.tsv");
            if (File.Exists(statesPath)) File.Delete(statesPath);
            // Quiet, probe-only belt gallery: park the next-wave countdown before the first
            // zombie exists so seeking to tick 4800 stays in Battle. No production rule.
            SetField(rt, "_waveCountdown", 1_000_000_000);
            SetField(rt, "_waveCountdownStart", 1_000_000_000);
            // Freeze the 100 Hz clock; exact BattleTicks are then reached with SeekTo.
            Engine.TimeScale = 0.0;
            await NextFrames(3);
            var frozenTick = rt.BattleTick;
            await NextFrames(2);
            var stable = rt.BattleTick == frozenTick;
            Check("level boots into Battle on the generic conveyor mode", rt.Phase == LevelPhase.Battle && rt.IsConveyorActive &&
                !rt.UsesStandardSeedBankHud, $"level={rt.Definition.Id} phase={rt.Phase} conveyor={rt.IsConveyorActive} tick={rt.BattleTick}");
            Check("Engine.TimeScale=0 freezes the 100 Hz BattleTick for deterministic 30/60 frames", stable,
                $"tick1={frozenTick} tick2={rt.BattleTick} fps={_fps}");
            if (!stable || rt.Phase != LevelPhase.Battle) { Finish(2); return; }

            var is110 = rt.Definition.Id == "1-10";
            var entryBase = is110 ? 200 : 0; // first 1-10 card spawns at BattleTick 200; 1-5 starts with WALL_NUT.
            var bootTick = rt.BattleTick;
            var start = rt.BattleStartTick;
            GD.Print($"R40 BOOT level={rt.Definition.Id} fps={_fps} battleStart={start} bootTick={bootTick} " +
                     $"frame={rt.ConveyorBeltFrame} cards={CardsText(rt)}");

            async Task ShiftTo(int battleTick, string name)
            {
                rt.SeekTo(start + battleTick);
                await NextFrames(1);
                var first = rt.BattleCards.Count > 0 ? rt.BattleCards[0].OffsetX : float.NaN;
                var visible = rt.BattleCards.Count > 0
                    ? ConveyorHudLayout.VisiblePart(0, first, rt.SeedBankSlideOffsetY).Width
                    : 0f;
                GD.Print($"R40 STATE name={name} wantTick={battleTick} tick={rt.BattleTick} frame={rt.ConveyorBeltFrame} " +
                         $"bankY={rt.SeedBankSlideOffsetY:0.##} first={visible:0.#}px cards={CardsText(rt)}");
                return;
            }

            // --- A. entering packet: ClipRect(90,0,501,600) reveals it pixel-by-pixel. ---
            if (is110)
            {
                // Before the first spawn (tick 201) the belt has no packet yet.
                await ShiftTo(entryBase - 1, "entry_pre_spawn");
                Check("1-10 before first spawn: belt has zero packets", rt.BattleCards.Count == 0, CardsText(rt));
                await Shot("00_entry_pre_spawn");
                await ShiftTo(entryBase + 3, "entry_hidden");
                Check("entering packet hidden while entirely right of x=591 (offset 515 -> x=606)",
                    rt.BattleCards.Count == 1 && MathF.Abs(rt.BattleCards[0].OffsetX - 515f) < 0.001f &&
                    ConveyorHudLayout.VisiblePart(0, rt.BattleCards[0].OffsetX, rt.SeedBankSlideOffsetY).Width == 0f,
                    CardsText(rt));
            }
            else
            {
                // 1-5 opens with WALL_NUT at offset ~511..515; it is still fully clipped.
                await NextFrames(1);
                var w0 = rt.BattleCards.Count > 0
                    ? ConveyorHudLayout.VisiblePart(0, rt.BattleCards[0].OffsetX, rt.SeedBankSlideOffsetY).Width : -1f;
                Check("1-5 opening WALL_NUT hidden while entirely right of x=591",
                    rt.BattleCards.Count == 1 && rt.BattleCards[0].CardId == "WALL_NUT" && w0 == 0f, CardsText(rt));
            }
            await Shot("00_entry_hidden");

            (int Delta, float Offset, float VisibleWidth, string Name)[] entry =
            {
                (64, 499f, 1f, "01_entry_sliver_1px"),
                (140, 480f, 20f, "02_entry_partial_20px"),
                (256, 451f, 49f, "03_entry_partial_49px"),
                (260, 450f, 50f, "04_entry_full_50px"),
            };
            foreach (var (delta, offset, width, name) in entry)
            {
                await ShiftTo(entryBase + delta, name);
                var card = rt.BattleCards.Count > 0 ? rt.BattleCards[0] : null;
                var vis = card == null ? default : ConveyorHudLayout.VisiblePart(0, card.OffsetX, rt.SeedBankSlideOffsetY);
                Check($"entry {name}: offset={offset} visibleWidth={width} (right edge clipped at 591, not skipped)",
                    card != null && MathF.Abs(card.OffsetX - offset) < 0.001f && MathF.Abs(vis.Width - width) < 0.001f &&
                    (width >= 50f || MathF.Abs(vis.Right - 591f) < 0.001f) && MathF.Abs(vis.X - (91f + offset)) < 0.001f,
                    $"offset={card?.OffsetX} vis=[{vis.X},{vis.Right}) width={vis.Width} expected={width}");
                await Shot(name);
            }

            // --- B. rest state at BattleTick 2264. ---
            await ShiftTo(RestTick, "rest_bright");
            var restOffsets = Offsets(rt);
            var expectedRest = is110
                ? new[] { 0f, 48f, 97f, 146f, 195f, 244f }
                : new[] { 0f, 0f, 47f, 96f, 145f, 194f };
            Check("tick 2264: conveyor spawned to 6 packets with the source entry-slide offsets",
                rt.BattleCards.Count == 6 && Same(restOffsets, expectedRest),
                $"cards={CardsText(rt)} expected=[{string.Join(",", expectedRest)}]");
            var sixOffset = is110 ? 244f : 194f;
            var sixRect = ConveyorHudLayout.VisiblePart(5, sixOffset, rt.SeedBankSlideOffsetY);
            GD.Print($"R40 REST level={rt.Definition.Id} tick={rt.BattleTick} frame={rt.ConveyorBeltFrame} " +
                     $"sixth=[{sixRect.X},{sixRect.Right}) w={sixRect.Width} cards={CardsText(rt)}");
            MoveMouse(new Vector2(400f, 300f));
            await NextFrames(2);
            await Shot("05_rest_bright_cursor_neutral");

            // --- C. real viewport click selects the resting conveyor packet (stays on belt). ---
            var beforeCount = rt.BattleCards.Count;
            var beforeIds = rt.BattleCards.Select(card => card.CardId).ToArray();
            var beforeOffsets = Offsets(rt);
            await ClickAt(new Vector2(116f, 43f), 2);
            var cursor = _scene.GetLocalMousePosition();
            Check("real mouse click on conveyor packet at (116,43) selects slot 0 (stays on belt, count unchanged)",
                rt.SelectedCard == 0 && rt.BattleCards.Count == beforeCount &&
                Same(Offsets(rt), beforeOffsets) && rt.BattleCards[0].CardId == beforeIds[0],
                $"selected={rt.SelectedCard} mouse={cursor} cards={CardsText(rt)}");
            MoveMouse(new Vector2(400f, 300f));
            await NextFrames(2);
            var selectedStyle = ConveyorHudLayout.PacketStyle(rt.SelectedCard == 0);
            Check("selected conveyor packet draws Deactivate() style: percentDark=1, h=70, RGB64, no price",
                selectedStyle.PercentDark == 1f && selectedStyle.DrawCost == false &&
                SeedPacketLayout.DarkHeight(selectedStyle.PercentDark) == 70f && SeedPacketLayout.DarkRGB == 64,
                $"selected={rt.SelectedCard} style={selectedStyle}");
            await Shot("06_selected_dark");

            // --- D. Esc = silent RefreshSeedPacketFromCursor -> Activate(), instant bright. ---
            await PressEscape();
            Check("Esc cancels instantly: selected=-1, packet count/id/offset unchanged (no removal, no tween)",
                rt.SelectedCard == -1 && rt.BattleCards.Count == beforeCount &&
                Same(Offsets(rt), beforeOffsets) && rt.BattleCards[0].CardId == beforeIds[0] &&
                rt.BattleTick == RestTick,
                $"selected={rt.SelectedCard} tick={rt.BattleTick} cards={CardsText(rt)}");
            await Shot("07_cancelled_bright");

            // --- E. select again with real click, then plant on lawn cell (0,0) = (80,130). ---
            // 1-10 (adventure board): force sun below zero to exercise the FromConveyor pick-up /
            // plant gate bypass (SeedPacket::CanPickUp HasConveyorBeltSeedBank branch); restore it after.
            var normalSun = rt.Sun;
            if (is110) SetField(rt, "_battleSun", -5);
            await ClickAt(new Vector2(116f, 43f), 2);
            Check("second real click selects the same conveyor packet again (free pick-up ignores sun=-5)", rt.SelectedCard == 0,
                $"selected={rt.SelectedCard} sun={rt.Sun}");
            await ClickAt(new Vector2(80f, 130f), 3);
            if (is110)
            {
                Check("conveyor packet plants on lawn even with sun=-5 (FromConveyor bypasses price/recharge gate)",
                    rt.SelectedCard == -1 && rt.PlantsPlaced == 1 && rt.BattleCards.Count == beforeCount - 1,
                    $"selected={rt.SelectedCard} placed={rt.PlantsPlaced} sun={rt.Sun}");
                SetField(rt, "_battleSun", normalSun);
            }
            var afterUse = Offsets(rt);
            var expectedAfterUse = is110
                ? new[] { 99f, 148f, 197f, 246f, 295f }
                : new[] { 51f, 98f, 147f, 196f, 245f };
            Check("use on lawn removes the used packet immediately and offsets every survivor by +51 (RemoveSeed)",
                rt.SelectedCard == -1 && rt.BattleCards.Count == beforeCount - 1 &&
                Same(afterUse, expectedAfterUse) && rt.PlantsPlaced == 1 && rt.Phase == LevelPhase.Battle,
                $"selected={rt.SelectedCard} placed={rt.PlantsPlaced} tick={rt.BattleTick} cards={CardsText(rt)} expected=[{string.Join(",", expectedAfterUse)}]");
            // Survivors were at slots 1.. before; compare screen X to prove position is preserved (+1 px source math).
            var screenDeltaOk = true;
            for (var i = 0; i < rt.BattleCards.Count; i++)
            {
                var oldX = ConveyorHudLayout.PacketLeft(i + 1, beforeOffsets[i + 1]);
                var newX = ConveyorHudLayout.PacketLeft(i, afterUse[i]);
                if (MathF.Abs(newX - (oldX + 1f)) > 0.001f) screenDeltaOk = false;
            }
            Check("RemoveSeed screen X: old slot i+1 -> new slot i with offset+51 = old screen X + 1px (no left jump, no tween)",
                screenDeltaOk);
            await Shot("08_used_offset_plus51_immediate");

            // --- F. the normal UpdateConveyorBelt slide (1 px / 4 ticks) resumes from there. ---
            for (var i = 0; i < 40; i++) rt.Step();
            await NextFrames(1);
            var afterSlide = Offsets(rt);
            var expectedSlide = expectedAfterUse.Select(value => value - 10f).ToArray();
            Check("next 40 ticks slide every survivor left 10px (offset-1 per 4 ticks), same tick as manual Step",
                rt.BattleTick == RestTick + 40 && Same(afterSlide, expectedSlide),
                $"tick={rt.BattleTick} cards={CardsText(rt)} expected=[{string.Join(",", expectedSlide)}]");
            await Shot("09_used_slide_40ticks");

            // --- G. later: the belt refilled to 10 resting packets, standard 50x70 row 91..591. ---
            await ShiftTo(GalleryTick, "gallery_full_row");
            Check("tick 4800: belt refilled to 10 packets all at offset 0 (standard 50px spacing; last right edge=591)",
                rt.BattleCards.Count == 10 && rt.BattleCards.All(card => MathF.Abs(card.OffsetX) < 0.001f) &&
                rt.BattleCards.All(card => card.FromConveyor) && rt.Phase == LevelPhase.Battle &&
                MathF.Abs(ConveyorHudLayout.VisiblePart(9, 0f, rt.SeedBankSlideOffsetY).Width - 50f) < 0.001f,
                $"tick={rt.BattleTick} frame={rt.ConveyorBeltFrame} cards={CardsText(rt)}");
            MoveMouse(new Vector2(400f, 300f));
            await NextFrames(1);
            await Shot("10_gallery_full_row_10cards");

            Finish(_failed == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R40 EXCEPTION {exception}");
            _failed++;
            Finish(2);
        }
    }
}
