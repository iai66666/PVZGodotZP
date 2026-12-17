using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;
using MenuButton = PVZGodotZP.UI.Menus.MenuButton;

namespace PVZGodotZP.Dev;

/// <summary>
/// selector-r18 acceptance probe. Drives the real Godot Viewport with synthetic mouse and
/// keyboard events (Viewport.PushInput), never calling MenuButton handlers directly, and
/// compares every hover/down/release observation with the PvZ-Portable GameSelector polygon
/// geometry (mPolygonShape[4] + Resize rect). Windowed only; PVZ_PROFILE_PATH is mandatory.
/// </summary>
public partial class SelectorHitR18Probe : Node
{
    private sealed class Spec
    {
        public string Kind = string.Empty;
        public Vector2 Size;
        public Vector2[] Polygon = Array.Empty<Vector2>();
    }

    private sealed class Sample
    {
        public string Name = string.Empty;
        public string Group = string.Empty;
        public Vector2 Local;
        public bool Expected;
        public bool RealInput = true;
    }

    private static readonly Vector2 Neutral = new(300f, 592f);

    // Source: PvZ-Portable GameSelector.cpp:90-94,109-113,128-132,147-151.
    private static readonly Dictionary<string, Spec> ModeSpecs = new(StringComparer.Ordinal)
    {
        ["Adventure"] = new()
        {
            Kind = "Adventure",
            Size = new Vector2(330f, 125f),
            Polygon = new Vector2[] { new(7f, 1f), new(328f, 30f), new(314f, 125f), new(1f, 78f) },
        },
        ["MiniGames"] = new()
        {
            Kind = "MiniGames",
            Size = new Vector2(313f, 130f),
            Polygon = new Vector2[] { new(4f, 2f), new(312f, 51f), new(296f, 130f), new(7f, 77f) },
        },
        ["Puzzle"] = new()
        {
            Kind = "Puzzle",
            Size = new Vector2(286f, 121f),
            Polygon = new Vector2[] { new(2f, 0f), new(281f, 55f), new(268f, 121f), new(3f, 60f) },
        },
        ["Survival"] = new()
        {
            Kind = "Survival",
            Size = new Vector2(266f, 124f),
            Polygon = new Vector2[] { new(7f, 1f), new(267f, 62f), new(257f, 124f), new(7f, 57f) },
        },
    };

    private static readonly Dictionary<string, string> ModeButtonKinds = new(StringComparer.Ordinal)
    {
        ["Adventure"] = "Adventure",
        ["StartAdventure"] = "Adventure",
        ["MiniGames"] = "MiniGames",
        ["Puzzle"] = "Puzzle",
        ["Survival"] = "Survival",
    };

    // Source: GameSelector.cpp:203-238 (Resize, plus the draw offsets already in MakeLabelButton).
    private static readonly Dictionary<string, Vector2> LabelSizes = new(StringComparer.Ordinal)
    {
        ["OptionsBag"] = new Vector2(81f, 54f),
        ["HelpBag"] = new Vector2(48f, 55f),
        ["QuitBag"] = new Vector2(57f, 37f),
        // r75: r67-shop's original store entry (GameSelector: store button 130x89 at (405,484),
        // plain rectangle, no polygon, no draw offset). It joins _buttons only once unlocked
        // (AdventureFinished || Level >= 25), so profiles seeded by the non-"new" cases expose it.
        ["StoreButton"] = new Vector2(130f, 89f),
    };

    private static readonly Dictionary<string, Vector2> LabelOffsets = new(StringComparer.Ordinal)
    {
        ["OptionsBag"] = new Vector2(0f, 15f),
        ["HelpBag"] = new Vector2(0f, 30f),
        ["QuitBag"] = new Vector2(5f, 5f),
        ["StoreButton"] = Vector2.Zero,
    };

    private string _case = "unlocked";
    private string _outDir = "work/r18-selector-hit/probe";
    private string _language = "en";
    private int _fps = 60;
    private int _passed;
    private int _failed;
    private bool _finished;
    private bool _leftHeld;
    private Vector2 _mouse = new(-1000f, -1000f);
    private SelectorMenuScreen? _menu;
    private readonly Dictionary<string, int> _presses = new(StringComparer.OrdinalIgnoreCase);

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => Field(target, name) as T;

    private static string PhaseOf(SelectorMenuScreen menu) => Field(menu, "_phase")?.ToString() ?? "?";

    private static bool Flag(object target, string name) => Field(target, name) is bool value && value;

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r18-case=", StringComparison.Ordinal))
                _case = raw["--r18-case=".Length..];
            else if (raw.StartsWith("--r18-out=", StringComparison.Ordinal))
                _outDir = raw["--r18-out=".Length..];
            else if (raw.StartsWith("--r18-lang=", StringComparison.Ordinal))
                _language = raw["--r18-lang=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        if (UserProfileStore.ProfilePath == UserProfileStore.DefaultProfilePath)
        {
            GD.PrintErr("R18 ABORT: PVZ_PROFILE_PATH must point to an isolated profile for the probe");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R18 begin case={_case} fps={_fps} lang={_language} path={UserProfileStore.ProfilePath}");
        _ = RunAsync();
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R18 PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr($"R18 FAIL {name} detail={detail}");
        }
    }

    private void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        GD.Print($"R18 SUMMARY pass={_passed} fail={_failed} case={_case} fps={_fps} lang={_language}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitIdle(int timeoutFrames)
    {
        for (var i = 0; i < timeoutFrames; i++)
        {
            if (PhaseOf(_menu!) == "Idle")
                return true;
            await NextFrame();
        }
        return PhaseOf(_menu!) == "Idle";
    }

    private async Task ShotNow(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr($"R18 SHOT FAILED {name}: null image");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var directory = ProjectSettings.GlobalizePath("res://" + _outDir.TrimEnd('/'));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R18 SHOT name={name} path={path} error={error}");
    }

    private void SeedProfile()
    {
        var path = ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath);
        if (File.Exists(path))
            File.Delete(path);
        var profile = UserProfileStore.LoadOrCreate();
        profile.Name = "HitPlayer";
        if (_case == "new")
        {
            profile.Level = 1;
            profile.Unlocks = new List<string> { "SUNFLOWER" };
            profile.AdventureFinished = false;
        }
        else
        {
            profile.Level = 50;
            profile.Unlocks = new List<string> { "SUNFLOWER", "WALLNUT" };
            profile.AdventureFinished = true;
        }
        UserProfileStore.SetLanguage(profile, _language);
        UserProfileStore.Save(profile);
        var saved = UserProfileStore.LoadOrCreate();
        GD.Print($"R18 seeded case={_case} name={saved.Name} level={saved.Level} unlocks=[{string.Join(",", saved.Unlocks)}] " +
                 $"adventureFinished={saved.AdventureFinished} lang={saved.Language}");
    }

    private static Dictionary<string, MenuButton> Buttons(SelectorMenuScreen menu)
    {
        var result = new Dictionary<string, MenuButton>(StringComparer.OrdinalIgnoreCase);
        foreach (var fieldName in new[] { "_buttons", "_labelButtons" })
            if (Field(menu, fieldName) is IEnumerable list)
                foreach (var item in list)
                    if (item is MenuButton button)
                        result[button.Name.ToString()] = button;
        return result;
    }

    private static bool SourceHit(Vector2 point, Vector2 size, Vector2[]? polygon)
    {
        // GameSelector's WidgetContainer::GetWidgetAtHelper requires GetInsetRect().Contains
        // first (Rect.h:93: x>=0 && y>=0 && x<width && y<height), then
        // NewLawnButton::IsPointVisible runs PvzpIsPointInPolygon (PvzpCommon.cpp:1246-1261).
        if (point.X < 0f || point.Y < 0f || point.X >= size.X || point.Y >= size.Y)
            return false;
        if (polygon == null)
            return true;
        for (var i = 0; i < polygon.Length; i++)
        {
            var cur = polygon[i];
            var next = polygon[(i + 1) % polygon.Length];
            var edge = next - cur;
            var perp = new Vector2(-edge.Y, edge.X);
            if (perp.Dot(point - cur) < 0f)
                return false;
        }
        return true;
    }

    private static Vector2 PolygonCenter(Vector2[] polygon)
    {
        var center = Vector2.Zero;
        foreach (var v in polygon)
            center += v;
        return center / polygon.Length;
    }

    private static List<Sample> BuildModeSamples(Spec spec)
    {
        var list = new List<Sample>();
        var poly = spec.Polygon;
        var size = spec.Size;
        var center = PolygonCenter(poly);
        void Add(string name, string group, Vector2 local, bool real = true) => list.Add(new Sample
        {
            Name = name, Group = group, Local = local,
            Expected = SourceHit(local, size, poly), RealInput = real,
        });

        Add("center", "center", center);
        for (var i = 0; i < poly.Length; i++)
        {
            var v = poly[i];
            var inward = (center - v).Normalized();
            // Points exactly on a strict Godot/original rect boundary are covered by the
            // direct HitTest grid; real clicks at those points can flip by a float ULP.
            var onBboxBoundary = v.X <= 0f || v.Y <= 0f ||
                                 (v.X >= size.X && v.X <= size.X + 0.5f) ||
                                 (v.Y >= size.Y && v.Y <= size.Y + 0.5f);
            Add($"v{i}", "vertex", v, !onBboxBoundary);
            Add($"v{i}_in3", "corner-in", v + inward * 3f);
        }
        for (var i = 0; i < poly.Length; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Length];
            var edge = b - a;
            var inward = new Vector2(-edge.Y, edge.X) / edge.Length(); // left normal = inside
            var mid = (a + b) * 0.5f;
            Add($"e{i}_mid", "edge-on", mid);
            Add($"e{i}_in2", "edge-in", mid + inward * 2f);
            Add($"e{i}_out2", "edge-out", mid - inward * 2f);
        }
        Add("bbox0", "bbox-corner", new Vector2(1f, 1f));
        Add("bbox1", "bbox-corner", new Vector2(size.X - 1f, 1f));
        Add("bbox2", "bbox-corner", new Vector2(1f, size.Y - 1f));
        Add("bbox3", "bbox-corner", new Vector2(size.X - 1f, size.Y - 1f));

        if (spec.Kind == "Adventure")
        {
            // GameSelector Resize height=125 while the PNG is 330x120: source polygon hits
            // this band below the PNG but the old Godot texture rect missed it.
            Add("ext_310_123", "resize-height-extension", new Vector2(310f, 123f));
            Add("ext_312_121", "resize-height-extension", new Vector2(312f, 121f));
        }
        else if (spec.Kind == "Survival")
        {
            // Resize is 266x124 while the PNG is 266x123. P1(267,62) lies beyond width=266,
            // so the original outer rect clips the polygon at x=266.
            Add("ext_256.5_123.5", "resize-height-extension", new Vector2(256.5f, 123.5f));
            Add("clip_in_265.9_61.95", "resize-width-clip-in", new Vector2(265.9f, 61.95f));
            Add("clip_out_266.5_62.05", "resize-width-clip-out", new Vector2(266.5f, 62.05f));
        }
        return list;
    }

    private static List<Sample> BuildLabelSamples(Vector2 size)
    {
        var list = new List<Sample>();
        var w = size.X;
        var h = size.Y;
        void Add(string name, string group, Vector2 local) => list.Add(new Sample
        {
            Name = name, Group = group, Local = local,
            Expected = SourceHit(local, size, null), RealInput = true,
        });
        Add("center", "center", new Vector2(w * 0.5f, h * 0.5f));
        Add("corner_tl", "corner-in", new Vector2(1f, 1f));
        Add("corner_tr", "corner-in", new Vector2(w - 1f, 1f));
        Add("corner_bl", "corner-in", new Vector2(1f, h - 1f));
        Add("corner_br", "corner-in", new Vector2(w - 1f, h - 1f));
        Add("left_edge_in", "edge-in", new Vector2(0.5f, h * 0.5f));
        Add("right_edge_in", "edge-in", new Vector2(w - 0.5f, h * 0.5f));
        Add("top_edge_in", "edge-in", new Vector2(w * 0.5f, 0.5f));
        Add("bottom_edge_in", "edge-in", new Vector2(w * 0.5f, h - 0.5f));
        Add("left_edge_out", "edge-out", new Vector2(-0.5f, h * 0.5f));
        Add("right_edge_out", "edge-out", new Vector2(w + 0.5f, h * 0.5f));
        Add("top_edge_out", "edge-out", new Vector2(w * 0.5f, -0.5f));
        Add("bottom_edge_out", "edge-out", new Vector2(w * 0.5f, h + 0.5f));
        // Original mButtonOffset only offsets art; the whole Resize rect is clickable.
        Add("padding_top", "resize-padding", new Vector2(w * 0.5f, 3f));
        Add("padding_bottom", "resize-padding", new Vector2(w * 0.5f, h - 3f));
        return list;
    }

    private void ValidateGeometry(MenuButton button, Vector2[]? polygon, Vector2 expectedSize)
    {
        var name = button.Name.ToString();
        Check($"{name}: control hit rect equals source Resize {expectedSize.X}x{expectedSize.Y}",
            button.Size == expectedSize, $"actual={button.Size}");
        var polygonOk = polygon == null
            ? button.HitPolygon == null
            : button.HitPolygon != null && button.HitPolygon.Length == polygon.Length &&
              button.HitPolygon.Zip(polygon, (a, b) => a == b).All(equal => equal);
        Check($"{name}: HitPolygon {(polygon == null ? "is null (source plain rect)" : "equals mPolygonShape[4]")}",
            polygonOk, $"actual={button.HitPolygon?.Length.ToString() ?? "null"}");

        long total = 0;
        long mismatch = 0;
        var width = Mathf.CeilToInt(expectedSize.X);
        var height = Mathf.CeilToInt(expectedSize.Y);
        for (var y = 0; y <= height + 1; y++)
        {
            for (var x = 0; x <= width + 1; x++)
            {
                foreach (var offset in new[] { 0f, 0.5f })
                {
                    var p = new Vector2(x + offset, y + offset);
                    total++;
                    if (button.HitTest(p) != SourceHit(p, expectedSize, polygon))
                        mismatch++;
                }
            }
        }
        Check($"{name}: HitTest agrees with polygon∩Resize-rect oracle on {total} local grid points",
            mismatch == 0, $"mismatch={mismatch}");
    }

    private void MoveMouse(Vector2 point)
    {
        var e = new InputEventMouseMotion
        {
            Position = point,
            GlobalPosition = point,
            Relative = point - _mouse,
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

    private void PushEscape()
    {
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false }, true);
    }

    private async Task<bool> ProbeSample(MenuButton button, Sample s, bool takeShot)
    {
        var name = button.Name.ToString();
        var before = _presses.GetValueOrDefault(name);
        var global = button.GlobalPosition + s.Local;
        MoveMouse(global);
        await NextFrame();
        var hovered = GetViewport().GuiGetHoveredControl();
        var hoveredThis = ReferenceEquals(hovered, button);
        var hoverField = Flag(button, "_hovered");
        var ok = hoveredThis == s.Expected && hoverField == s.Expected;
        var notes = new List<string>();
        var pressTested = false;

        if (takeShot)
            await ShotNow($"hover_{name}_{s.Name}");

        if (!s.RealInput)
        {
            ok &= button.HitTest(s.Local) == s.Expected;
            notes.Add("direct-boundary");
        }
        else if (s.Expected)
        {
            PressMouse(global);
            await NextFrame();
            pressTested = true;
            var down = Flag(button, "_pressed");
            var pressedHovered = button.IsPressedAndHovered;
            ok &= down && pressedHovered;
            if (!down || !pressedHovered)
                notes.Add($"inside-down pressedFlag={down} pressedHovered={pressedHovered}");
            if (s.Name == "center")
                await ShotNow($"press_{name}_center");

            MoveMouse(Neutral);
            await NextFrame();
            var stillDown = Flag(button, "_pressed");
            var hoverAfterDrag = Flag(button, "_hovered");
            ok &= stillDown && !hoverAfterDrag && !button.IsPressedAndHovered;
            if (!stillDown || hoverAfterDrag)
                notes.Add($"drag-out pressedFlag={stillDown} hover={hoverAfterDrag}");

            ReleaseMouse(Neutral);
            await NextFrame();
            var afterUp = Flag(button, "_pressed");
            var firedOnDragOut = _presses.GetValueOrDefault(name) != before;
            ok &= !afterUp && !firedOnDragOut;
            if (afterUp || firedOnDragOut)
                notes.Add($"drag-out-release pressedFlag={afterUp} pressedCount={_presses.GetValueOrDefault(name)}");
        }
        else
        {
            if (hovered is MenuButton && !hoveredThis)
            {
                // Some excluded bbox corners sit under a neighbouring button (e.g. the old
                // MiniGames rect's top-right corner is inside Adventure's polygon). Do not
                // press there: the neighbour legitimately owns the pointer in that overlap.
                notes.Add($"hover-other={hovered.Name}");
            }
            else
            {
                PressMouse(global);
                await NextFrame();
                pressTested = true;
                var down = Flag(button, "_pressed");
                var pressedHovered = button.IsPressedAndHovered;
                ok &= !down && !pressedHovered;
                if (down || pressedHovered)
                    notes.Add($"outside-down pressedFlag={down} pressedHovered={pressedHovered}");
                ReleaseMouse(global);
                await NextFrame();
                var afterUp = Flag(button, "_pressed");
                var fired = _presses.GetValueOrDefault(name) != before;
                ok &= !afterUp && !fired;
                if (afterUp || fired)
                    notes.Add($"outside-release pressedFlag={afterUp} pressedCount={_presses.GetValueOrDefault(name)}");
            }
        }

        GD.Print($"R18 PT button={name} group={s.Group} name={s.Name} local=({s.Local.X:F2},{s.Local.Y:F2}) " +
                 $"expected={s.Expected} hovered={hoveredThis} hoveredControl={(hovered == null ? "null" : hovered.Name.ToString())} " +
                 $"hoverFlag={hoverField} pressTested={pressTested} result={(ok ? "ok" : "FAIL")}" +
                 (notes.Count > 0 ? " notes=" + string.Join(";", notes) : string.Empty));
        return ok;
    }

    private async Task<(int ok, int total, int oldFalsePositive, int oldFalseNegative)> RunSamples(
        MenuButton button, List<Sample> samples, Func<Sample, bool> shotFilter, Vector2? oldHitSize = null)
    {
        var okCount = 0;
        int oldFp = 0;
        int oldFn = 0;
        // Mode stones used normal.GetSize() as their old Control rect. Label buttons already
        // used their source Resize size (not the smaller art texture size) and stay unchanged.
        var oldSize = oldHitSize ?? button.Normal?.GetSize() ?? Vector2.Zero;
        foreach (var s in samples)
        {
            var oldHit = new Rect2(Vector2.Zero, oldSize).HasPoint(s.Local);
            if (oldHit != s.Expected)
            {
                if (oldHit) oldFp++;
                else oldFn++;
            }
            if (await ProbeSample(button, s, shotFilter(s)))
                okCount++;
            else
                await ShotNow($"FAIL_{button.Name}_{s.Name}");
        }
        return (okCount, samples.Count, oldFp, oldFn);
    }

    private async Task TestModeButton(MenuButton button, Spec spec)
    {
        var name = button.Name.ToString();
        var samples = BuildModeSamples(spec);
        var result = await RunSamples(button, samples,
            s => s.Name == "center" || s.Name == "bbox3" && name is "Adventure" or "StartAdventure");
        Check($"{name}: real-Viewport hover/down/cancel matches source at all {result.total} sampled points",
            result.ok == result.total, $"ok={result.ok}/{result.total}");
        Check($"{name}: sampled polygon∩rect differs from the old PNG texture rect (old falsePos={result.oldFalsePositive}, falseNeg={result.oldFalseNegative})",
            result.oldFalsePositive + result.oldFalseNegative > 0,
            $"oldFalsePos={result.oldFalsePositive} oldFalseNeg={result.oldFalseNegative}");
        GD.Print($"R18 SHAPE button={name} points={result.total} ok={result.ok} oldFalsePos={result.oldFalsePositive} oldFalseNeg={result.oldFalseNegative}");
        MoveMouse(Neutral);
        await NextFrame();
    }

    private async Task TestLabelButton(MenuButton button, string name)
    {
        var size = LabelSizes[name];
        var samples = BuildLabelSamples(size);
        var result = await RunSamples(button, samples, s => s.Name == "center" && name == "OptionsBag", size);
        Check($"{name}: real-Viewport rect hit unchanged at all {result.total} sampled points",
            result.ok == result.total, $"ok={result.ok}/{result.total}");
        Check($"{name}: original plain-rect semantics produce no changed sample", result.oldFalsePositive + result.oldFalseNegative == 0,
            $"diff={result.oldFalsePositive + result.oldFalseNegative}");
        MoveMouse(Neutral);
        await NextFrame();
    }

    private async Task<(bool hovered, bool down)> PressButtonCenter(MenuButton button, Spec spec)
    {
        var global = button.GlobalPosition + PolygonCenter(spec.Polygon);
        MoveMouse(Neutral);
        await NextFrame();
        MoveMouse(global);
        await NextFrame();
        var hovered = ReferenceEquals(GetViewport().GuiGetHoveredControl(), button) && Flag(button, "_hovered");
        PressMouse(global);
        await NextFrame();
        var down = Flag(button, "_pressed") && button.IsPressedAndHovered;
        ReleaseMouse(global);
        await NextFrame();
        return (hovered, down);
    }

    private async Task RunAsync()
    {
        try
        {
            SeedProfile();
            var scene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn");
            _menu = scene.Instantiate<SelectorMenuScreen>();
            AddChild(_menu);
            var idle = await WaitIdle(_fps * 15);
            Check("reaches Idle before timeout", idle, PhaseOf(_menu));
            if (!idle)
            {
                Finish();
                return;
            }
            MoveMouse(Neutral);
            await NextFrame();

            var buttons = Buttons(_menu);
            // r75: the non-"new" profiles are already past the StoreRules unlock gate, so the menu
            // exposes the r67-shop StoreButton alongside the original seven buttons (8 total).
            var expectedNames = _case == "new"
                ? new[] { "StartAdventure", "MiniGames", "Puzzle", "Survival", "OptionsBag", "HelpBag", "QuitBag" }
                : new[] { "Adventure", "MiniGames", "Puzzle", "Survival", "OptionsBag", "HelpBag", "QuitBag", "StoreButton" };
            Check($"Idle exposes the exact {expectedNames.Length} expected buttons", expectedNames.All(buttons.ContainsKey) && buttons.Count == expectedNames.Length,
                string.Join(",", buttons.Keys.OrderBy(k => k)));
            foreach (var kv in buttons)
            {
                var buttonName = kv.Key;
                _presses[buttonName] = 0;
                kv.Value.Pressed += () => _presses[buttonName]++;
            }

            foreach (var kv in buttons)
            {
                if (ModeButtonKinds.TryGetValue(kv.Key, out var kind))
                {
                    var spec = ModeSpecs[kind];
                    ValidateGeometry(kv.Value, spec.Polygon, spec.Size);
                }
                else
                {
                    ValidateGeometry(kv.Value, null, LabelSizes[kv.Key]);
                    Check($"{kv.Key}: art offset still matches original mButtonOffset", kv.Value.TextureOffset == LabelOffsets[kv.Key],
                        $"actual={kv.Value.TextureOffset} expected={LabelOffsets[kv.Key]}");
                }
            }

            var idleHovered = GetViewport().GuiGetHoveredControl();
            Check("pointer parked on menu background does not hover a button",
                buttons.Values.All(b => !Flag(b, "_hovered")) && idleHovered is not MenuButton, $"hovered={idleHovered?.Name.ToString() ?? "null"}");
            await ShotNow("idle");

            // All four mode stones (or StartAdventure for a new profile) via real Viewport input.
            foreach (var kv in buttons)
            {
                if (ModeButtonKinds.TryGetValue(kv.Key, out var kind))
                    await TestModeButton(kv.Value, ModeSpecs[kind]);
            }
            // Options / Help / Quit keep the original plain Resize rectangle.
            foreach (var name in new[] { "OptionsBag", "HelpBag", "QuitBag" })
                await TestLabelButton(buttons[name], name);
            Check("QuitBag never emitted Pressed during cancel/drag-out probes", _presses["QuitBag"] == 0,
                $"pressedCount={_presses["QuitBag"]}");

            // Full click activation on the three mode stones: real down+up at the centroid.
            foreach (var name in new[] { "MiniGames", "Puzzle", "Survival" })
            {
                var button = buttons[name];
                var spec = ModeSpecs[ModeButtonKinds[name]];
                var before = _presses[name];
                var (hovered, down) = await PressButtonCenter(button, spec);
                var after = _presses[name];
                var up = !Flag(button, "_pressed");
                Check($"{name}: real left click inside the polygon fires Pressed exactly once", hovered && down && up && after == before + 1,
                    $"hovered={hovered} down={down} releasedClean={up} pressCount={after} before={before}");
                MoveMouse(Neutral);
                await NextFrame();
            }

            // Help: real click opens the original AWARD_HELP_ZOMBIENOTE generic-note overlay
            // (no placeholder toast). Escape closes the note without opening Options.
            {
                var help = buttons["HelpBag"];
                var helpSize = LabelSizes["HelpBag"];
                var before = _presses["HelpBag"];
                var global = help.GlobalPosition + helpSize * 0.5f;
                MoveMouse(global);
                await NextFrame();
                var hovered = ReferenceEquals(GetViewport().GuiGetHoveredControl(), help) && Flag(help, "_hovered");
                PressMouse(global);
                await NextFrame();
                var down = Flag(help, "_pressed") && help.IsPressedAndHovered;
                ReleaseMouse(global);
                await NextFrame();
                Check("HelpBag: real left click on the original rect fires Pressed once",
                    hovered && down && !Flag(help, "_pressed") && _presses["HelpBag"] == before + 1,
                    $"hovered={hovered} down={down} pressCount={_presses["HelpBag"]} before={before}");
                var helpOverlay = Field(_menu, "_helpOverlay") as HelpNoteOverlay;
                var toast = Field<MenuToast>(_menu, "_toast");
                var openedNote = helpOverlay != null && GodotObject.IsInstanceValid(helpOverlay) &&
                                helpOverlay.FadeAlpha > 0.8f &&
                                (toast == null || !toast.Message.Contains("placeholder", StringComparison.OrdinalIgnoreCase));
                Check("HelpBag opens HelpNoteOverlay with the original paper note fade (not placeholder toast)",
                    openedNote, $"overlay={helpOverlay != null} fade={helpOverlay?.FadeAlpha:F2} toast={toast?.Message ?? "<null>"}");
                if (openedNote)
                {
                    PushEscape();
                    await NextFrame();
                    await NextFrame();
                    Check("Escape closes the Help note and returns to Idle without opening Options",
                        Field(_menu, "_helpOverlay") == null && Field(_menu, "_options") == null && PhaseOf(_menu) == "Idle",
                        $"help={Field(_menu, "_helpOverlay")?.GetType().Name ?? "null"} options={Field(_menu, "_options")?.GetType().Name ?? "null"} phase={PhaseOf(_menu)}");
                }
                MoveMouse(Neutral);
                await NextFrame();
            }

            // Options: click opens the overlay; Escape closes it; modal blocks the mode stones.
            {
                var options = buttons["OptionsBag"];
                var optionsSize = LabelSizes["OptionsBag"];
                var before = _presses["OptionsBag"];
                var global = options.GlobalPosition + optionsSize * 0.5f;
                MoveMouse(global);
                await NextFrame();
                var hovered = ReferenceEquals(GetViewport().GuiGetHoveredControl(), options) && Flag(options, "_hovered");
                PressMouse(global);
                await NextFrame();
                var down = Flag(options, "_pressed") && options.IsPressedAndHovered;
                ReleaseMouse(global);
                await NextFrame();
                await NextFrame();
                var opened = Field(_menu, "_options") is OptionsOverlay && GodotObject.IsInstanceValid(Field(_menu, "_options") as OptionsOverlay);
                Check("OptionsBag: real left click inside the rect fires Pressed once and opens OptionsOverlay",
                    hovered && down && !Flag(options, "_pressed") && _presses["OptionsBag"] == before + 1 && opened,
                    $"hovered={hovered} down={down} pressCount={_presses["OptionsBag"]} opened={opened}");
                if (opened)
                    await ShotNow("options_opened");

                var mini = buttons["MiniGames"];
                var miniSpec = ModeSpecs[ModeButtonKinds["MiniGames"]];
                MoveMouse(Neutral);
                await NextFrame();
                MoveMouse(mini.GlobalPosition + PolygonCenter(miniSpec.Polygon));
                await NextFrame();
                var underlying = GetViewport().GuiGetHoveredControl();
                Check("OptionsOverlay modal blocks hover on the underlying mode stone",
                    !ReferenceEquals(underlying, mini) && !Flag(mini, "_hovered"),
                    $"underlying={underlying?.Name.ToString() ?? "null"} miniHovered={Flag(mini, "_hovered")}");
                MoveMouse(Neutral);
                await NextFrame();

                PushEscape();
                await NextFrame();
                await NextFrame();
                Check("Escape closes the click-opened OptionsOverlay and returns to Idle menu",
                    Field(_menu, "_options") == null && PhaseOf(_menu) == "Idle",
                    $"options={Field(_menu, "_options")?.GetType().Name ?? "null"} phase={PhaseOf(_menu)}");
                if (Field(_menu, "_options") == null)
                    await ShotNow("options_closed");
            }

            // Existing keyboard entry: Escape opens Options from Idle; Escape again closes it.
            {
                var openedBefore = Field(_menu, "_options") != null;
                PushEscape();
                await NextFrame();
                await NextFrame();
                var opened = Field(_menu, "_options") is OptionsOverlay;
                PushEscape();
                await NextFrame();
                await NextFrame();
                var closed = Field(_menu, "_options") == null;
                Check("keyboard Escape opens Options from Idle and Escape again closes it",
                    !openedBefore && opened && closed && PhaseOf(_menu) == "Idle",
                    $"openedBefore={openedBefore} opened={opened} closed={closed} phase={PhaseOf(_menu)}");
                MoveMouse(Neutral);
                await NextFrame();
                MoveMouse(buttons["MiniGames"].GlobalPosition + PolygonCenter(ModeSpecs["MiniGames"].Polygon));
                await NextFrame();
                Check("keyboard-tested menu still routes real hover to MiniGames",
                    ReferenceEquals(GetViewport().GuiGetHoveredControl(), buttons["MiniGames"]) && Flag(buttons["MiniGames"], "_hovered"),
                    $"hovered={GetViewport().GuiGetHoveredControl()?.Name.ToString() ?? "null"}");
                MoveMouse(Neutral);
                await NextFrame();
            }

            // Quit in a dedicated case: only the final full click may leave the process.
            if (_case == "quit")
            {
                var quit = buttons["QuitBag"];
                var quitSize = LabelSizes["QuitBag"];
                var global = quit.GlobalPosition + quitSize * 0.5f;
                MoveMouse(global);
                await NextFrame();
                var hovered = ReferenceEquals(GetViewport().GuiGetHoveredControl(), quit) && Flag(quit, "_hovered");
                PressMouse(global);
                await NextFrame();
                var down = Flag(quit, "_pressed") && quit.IsPressedAndHovered;
                var before = _presses["QuitBag"];
                GD.Print($"R18 QUIT_CLICK_SENT hovered={hovered} down={down} pressCountBefore={before}");
                ReleaseMouse(global);
                await NextFrame();
                await NextFrame();
                Check("QuitBag real click did not quit", false, $"phase={PhaseOf(_menu)} pressCount={_presses["QuitBag"]}");
                Finish();
                return;
            }

            // Adventure / StartAdventure click LAST: it enters Starting (450-tick hand animation).
            {
                var advName = _case == "new" ? "StartAdventure" : "Adventure";
                var adv = buttons[advName];
                var spec = ModeSpecs["Adventure"];
                var before = _presses[advName];
                var global = adv.GlobalPosition + PolygonCenter(spec.Polygon);
                MoveMouse(Neutral);
                await NextFrame();
                MoveMouse(global);
                await NextFrame();
                var hovered = ReferenceEquals(GetViewport().GuiGetHoveredControl(), adv) && Flag(adv, "_hovered");
                PressMouse(global);
                await NextFrame();
                var down = Flag(adv, "_pressed") && adv.IsPressedAndHovered;
                ReleaseMouse(global);
                await NextFrame();
                await NextFrame();
                var starting = PhaseOf(_menu) == "Starting";
                Check($"{advName}: real left click inside the source polygon starts Adventure (phase Starting)",
                    hovered && down && starting && _presses[advName] == before + 1 && !adv.IsPressedAndHovered,
                    $"hovered={hovered} down={down} phase={PhaseOf(_menu)} pressCount={_presses[advName]} before={before}");
                await ShotNow("adventure_starting");
            }

            GD.Print($"R18 buttons={string.Join(",", buttons.Keys.OrderBy(k => k))} presses=" +
                     string.Join(",", _presses.OrderBy(k => k.Key).Select(k => k.Key + ":" + k.Value)));
            Finish();
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R18 EXCEPTION " + exception);
            Finish();
        }
    }
}
