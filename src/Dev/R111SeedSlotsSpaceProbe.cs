using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r111 real-window + headless probe for the seed-slot visibility change and the
/// Space/Enter cutscene-skip removal.
///   --case=slots --level=1-2 --tag=... --out=... --profile=... --expect-slots=6 --expect-cards=2
///       [--pick=N] [--expect-chooser=0/1] [--interact=1]
///   --case=keys   (Space/Enter must not skip Intro/LawnLay/ReadySetPlant; Battle pause and
///                  Dave dialogue advance must stay; explicit runtime.SkipIntro/SeekTo work)
///   --case=dave   (1-5 first-adventure Dave line: Space and Enter still advance dialogue)
/// Every runtime check is a real LevelScene with the real runtime; the probe only reflects
/// private draw/layout helpers to inspect the visible bank state. No gameplay data is altered.
/// </summary>
public partial class R111SeedSlotsSpaceProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _case = "slots";
    private string _levelId = "1-2";
    private string _tag = "r111";
    private string _out = "work/r111-seed-slots-space/out";
    private string _profile = string.Empty;
    private int _expectSlots = -1;
    private int _expectCards = -1;
    private int _pick = 0;
    private int _expectChooser = -1;
    private bool _interact = false;
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _levelId = raw[8..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--profile=", StringComparison.Ordinal)) _profile = raw[10..];
            else if (raw.StartsWith("--expect-slots=", StringComparison.Ordinal)) _expectSlots = int.Parse(raw[15..]);
            else if (raw.StartsWith("--expect-cards=", StringComparison.Ordinal)) _expectCards = int.Parse(raw[15..]);
            else if (raw.StartsWith("--pick=", StringComparison.Ordinal)) _pick = int.Parse(raw[7..]);
            else if (raw.StartsWith("--expect-chooser=", StringComparison.Ordinal)) _expectChooser = int.Parse(raw[17..]);
            else if (raw.Equals("--interact=1", StringComparison.Ordinal)) _interact = true;
        }
        if (!Path.IsPathRooted(_out)) _out = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), _out));
        Directory.CreateDirectory(_out);
        GD.Print($"R111 begin case={_case} level={_levelId} tag={_tag} out={_out} headless={DisplayServer.GetName() == "headless"} " +
                 $"viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R111 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task RunAsync()
    {
        try
        {
            if (_profile.Length > 0) OS.SetEnvironment("PVZ_PROFILE_PATH", _profile);
            if (_case == "slots") await RunSlotsAsync();
            else if (_case == "keys") await RunKeysAsync();
            else if (_case == "dave") await RunDaveAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R111 SUMMARY tag={_tag} case={_case} checks={_checks} failures={_failures}");
        GetTree().Paused = false;
        Engine.TimeScale = 1.0;
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task<(LevelScene Level, LevelRuntime Rt)> BootAsync(string levelId)
    {
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        SetRaw(level, "_levelId", levelId);
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        for (var i = 0; i < 30 && Raw(level, "_runtime") is not LevelRuntime; i++) await NextFrame();
        var rt = Raw(level, "_runtime") as LevelRuntime ?? throw new Exception("runtime missing for " + levelId);
        await Frames(2);
        return (level, rt);
    }

    private async Task DisposeAsync(LevelScene level)
    {
        if (IsInstanceValid(level)) level.QueueFree();
        GetTree().Paused = false;
        await Frames(3);
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R111 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} visible={GetViewport().GetVisibleRect().Size}");
        return image;
    }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task ClickAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await Frames(2);
    }

    private async Task SendKeyAsync(Key keycode, bool release = true)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        if (release)
            GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await Frames(1);
    }

    // ---------------- r111 slot layout / silhouettes / interactions ----------------
    private async Task RunSlotsAsync()
    {
        var (level, rt) = await BootAsync(_levelId);
        var hadChooser = rt.ChooserEnabled;
        if (_expectChooser >= 0)
            Check("chooser decision untouched", (hadChooser ? 1 : 0) == _expectChooser,
                $"show={hadChooser} available={rt.ChooserDecision?.AvailableCount} cap={rt.ChooserDecision?.EffectiveCapacity}");
        rt.SeekTo(rt.BattleStartTick + 10);
        if (rt.Phase == LevelPhase.Chooser)
        {
            var pool = rt.ChooserPoolSeedIds;
            var required = Math.Max(1, rt.ChooserRequiredCount);
            var want = _pick > 0 ? _pick : Math.Min(required, pool.Count);
            want = Math.Clamp(want, 1, pool.Count);
            if (hadChooser) rt.ConfirmChooser(pool.Take(want).ToArray());
            GD.Print($"R111 chooser confirm picks={want} required={required} pool={pool.Count} selected=[{string.Join(",", rt.ChooserSelected)}]");
            rt.SeekTo(rt.BattleStartTick + 10);
        }
        await Frames(3);
        Check("reached Battle via explicit SeekTo (test API retained)", rt.Phase == LevelPhase.Battle,
            $"phase={rt.Phase} timeline={rt.TimelineTick} battle={rt.BattleTick}");

        var slots = (int)(Call(level, "BankSlotCount") ?? -1);
        var cards = rt.BattleCards.Count;
        var effCap = SeedChooserPolicy.EffectiveCapacity(rt.Definition, rt.PacketUpgrades);
        GD.Print($"R111 STATE level={_levelId} slots={slots} cards={cards} purchases={rt.PacketUpgrades} " +
                 $"effectiveCapacity={effCap} dataCapacity={rt.Definition.SeedBank?.Capacity} " +
                 $"chooserDecisionCap={rt.ChooserDecision?.EffectiveCapacity} chooserShow={hadChooser} " +
                 $"auto={rt.AutoCardSeedIds.Count} seedBankSlots={rt.Definition.Presentation?.SeedBankSlots} " +
                 $"wide={MenuSettings.Widescreen16x9} visible={GetViewport().GetVisibleRect().Size} root={level.Position} " +
                 $"wsOffset={(float)(Prop(level, "WsOffsetX") ?? -1f):F1} viewportRaw={GetViewport().GetTexture()?.GetSize()}");
        if (_expectSlots >= 0) Check("bank slot layout == expected", slots == _expectSlots, $"slots={slots} expected={_expectSlots}");
        if (_expectCards >= 0) Check("real card count == expected (deck limit unchanged)", cards == _expectCards, $"cards={cards} expected={_expectCards}");
        Check("all empty capacity slots are laid out after the real cards", slots >= cards && slots == Math.Max(slots, Math.Min(10, effCap)),
            $"slots={slots} cards={cards} cap={effCap}");
        Check("card capacity / unlock policy fields unchanged", rt.PacketUpgrades >= 0 && (rt.ChooserDecision == null || rt.ChooserDecision.EffectiveCapacity == effCap) &&
              (rt.Definition.SeedBank?.Capacity ?? 10) >= 1, $"purchases={rt.PacketUpgrades} cap={effCap}");

        // Original SeedPacketX table: card positions must stay the canonical layout for the count.
        var cardRects = new List<Rect2>();
        var allRectsOk = true;
        var rectLog = new List<string>();
        for (var i = 0; i < slots; i++)
        {
            var r = (Rect2)(Call(level, "CardArtRect", i) ?? default(Rect2));
            cardRects.Add(r);
            var ex = slots <= 7 ? 10 + 85 + i * 59 : slots == 8 ? 10 + 81 + i * 54 : slots == 9 ? 10 + 80 + i * 52 : 10 + 79 + i * 51;
            var ok = Near(r.Position, new Vector2(ex, 8f)) && Near(r.Size, new Vector2(50f, 70f));
            if (!ok) allRectsOk = false;
            if (i < Math.Max(cards + 2, 8)) rectLog.Add($"{i}:({r.Position.X:F0},{r.Position.Y:F0})");
        }
        Check("card/silhouette rects use canonical capacity table, y=8, 50x70", allRectsOk && slots > 0,
            $"slots={slots} rects=[{string.Join(" ", rectLog)}]");
        if (cards > 0)
        {
            var r0 = cardRects[0];
            Check("real first card coordinates unchanged", Near(r0.Position, new Vector2(slots <= 7 ? 95f : slots == 8 ? 91f : slots == 9 ? 90f : 89f, 8f)), $"r0={r0.Position}");
        }
        var bankWidth = 446f + (slots <= 6 ? 0 : slots == 7 ? 60 : slots == 8 ? 76 : slots == 9 ? 112 : 153);
        var last = slots > 0 ? cardRects[slots - 1] : default;
        Check("last laid-out slot fits the tiled bank background", slots > 0 && last.End.X <= bankWidth && last.Position.X >= 86f,
            $"last={last} bankWidth={bankWidth}");
        Check("empty-slot silhouette texture present", ((LevelAssets)(Raw(level, "_assets") ?? throw new Exception("assets missing"))).Texture("SeedPacketSilhouette.png") != null);

        // Park the real OS pointer in the lawn before the clean capture so no stale
        // card tooltip from a previous probe run is baked into the evidence shot.
        Input.WarpMouse(new Vector2(GetViewport().GetVisibleRect().Size.X * 0.5f, 300f));
        await Frames(3);
        await Shot($"{_tag}_battle");

        if (_interact && slots > cards)
        {
            var emptyCenter = cardRects[cards].GetCenter();
            // Pick the first card the current battle sun can actually pay for (1-2 starts with 50:
            // Sunflower slot 1; Peashooter slot 0 is correctly rejected as too expensive).
            var targetSlot = -1;
            for (var i = 0; i < cards; i++)
                if (rt.BattleCards[i].CooldownTicks == 0 && rt.BattleCards[i].Cost <= rt.Sun) { targetSlot = i; break; }
            if (targetSlot < 0) targetSlot = 0;
            var targetCenter = cardRects[targetSlot].GetCenter();
            var flash0 = (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1);
            var sun0 = rt.Sun;
            await ClickAsync(emptyCenter);
            Check("click on empty slot selects nothing (no buzzer/flash/sun change)",
                rt.SelectedCard == -1 && rt.Sun == sun0 && (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1) == flash0,
                $"selected={rt.SelectedCard} flash={Raw(level, "_sunMoneyFlashUntilTick")} emptyCenter={emptyCenter}");
            await Shot($"{_tag}_empty_click");
            await ClickAsync(targetCenter);
            Check("affordable real card still selects on mouse down at its canonical center", rt.SelectedCard == targetSlot,
                $"selected={rt.SelectedCard} targetSlot={targetSlot} center={targetCenter}");
            await Shot($"{_tag}_card_selected");
            await ClickAsync(emptyCenter);
            Check("clicking an empty slot while holding a card drops it like blank (never selects empty)", rt.SelectedCard == -1,
                $"selected={rt.SelectedCard}");

            await ClickAsync(targetCenter);
            var selectedForPlant = rt.SelectedCard == targetSlot;
            var planted = selectedForPlant && rt.TryPlant(targetSlot, 2, 2);
            var cd = rt.BattleCards[targetSlot].CooldownTicks;
            Check("real card selects and plants normally (cooldown starts)", planted && cd > 0 && rt.SelectedCard == -1,
                $"slot={targetSlot} selectedForPlant={selectedForPlant} planted={planted} cooldown={cd} sun={rt.Sun} plants={rt.PlantsPlaced}");
            await Frames(1);
            SetRaw(level, "_sunMoneyFlashUntilTick", -1);
            await ClickAsync(targetCenter);
            var flashAfterCd = (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1);
            Check("cooldown card click is rejected with original 70-tick flash and no selection",
                rt.SelectedCard == -1 && rt.BattleCards[targetSlot].CooldownTicks > 0 &&
                flashAfterCd == rt.Tick + 70,
                $"selected={rt.SelectedCard} cooldown={rt.BattleCards[targetSlot].CooldownTicks} flash={flashAfterCd} tick={rt.Tick}");
            await Shot($"{_tag}_cooldown");

            // r109 empty-slot hotkey remains a silent no-op (R109 probe also covers the full matrix).
            rt.CancelBattleSelection(playDropSound: false);
            await Frames(1);
            var flashKey = (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1);
            var sunBeforeKey = rt.Sun;
            if (cards < 3 && slots >= 3)
            {
                await SendKeyAsync(Key.Key3);
                Check("hotkey 3 on an empty slot stays a silent no-op", rt.SelectedCard == -1 &&
                    (int)(Raw(level, "_sunMoneyFlashUntilTick") ?? -1) == flashKey && rt.Sun == sunBeforeKey,
                    $"selected={rt.SelectedCard} flash={Raw(level, "_sunMoneyFlashUntilTick")} before={flashKey}");
            }

            // Real-pointer hover (synthetic PushInput does not update GetLocalMousePosition).
            var off = (float)(Prop(level, "WsOffsetX") ?? 0f);
            var scale = DisplayServer.WindowGetSize().X / Math.Max(1f, GetViewport().GetVisibleRect().Size.X);
            var emptyHud = new Vector2(emptyCenter.X, emptyCenter.Y);
            var warpReached = await WarpHudAsync(level, emptyHud, off, scale);
            GD.Print($"R111 HOVER warpReached={warpReached} targetHud={emptyHud} local={level.GetLocalMousePosition()} off={off} scale={scale}");
            if (warpReached)
            {
                Check("real-pointer hover over empty slot has no seed tooltip target", (int)(Call(level, "HoveredCardSlot") ?? -2) == -1,
                    $"hovered={Call(level, "HoveredCardSlot")} local={level.GetLocalMousePosition()}");
                await Shot($"{_tag}_hover_empty");
                var cardHoverReached = await WarpHudAsync(level, targetCenter, off, scale);
                Check("real-pointer hover over the real card still resolves its slot", cardHoverReached && (int)(Call(level, "HoveredCardSlot") ?? -2) == targetSlot,
                    $"reached={cardHoverReached} hovered={Call(level, "HoveredCardSlot")} want={targetSlot} local={level.GetLocalMousePosition()}");
                await Shot($"{_tag}_hover_card");
            }
            else
            {
                GD.Print("R111 INFO real pointer warp not reachable; hover target check deferred to R97/R102/R109");
            }
        }
        await DisposeAsync(level);
    }

    private async Task<bool> WarpHudAsync(LevelScene level, Vector2 hudPoint, float offset, float windowScale)
    {
        var localTarget = hudPoint - new Vector2(offset, 0f);
        var candidates = new[] { hudPoint, hudPoint * windowScale, localTarget };
        foreach (var candidate in candidates)
        {
            Input.WarpMouse(candidate);
            for (var i = 0; i < 16; i++)
            {
                await NextFrame();
                if (level.GetLocalMousePosition().DistanceTo(localTarget) <= 1.5f) return true;
            }
        }
        return false;
    }

    // ---------------- r111 Space/Enter no longer skip intro/preview animations ----------------
    private async Task RunKeysAsync()
    {
        var (level, rt) = await BootAsync("1-2");
        Check("keys: 1-2 boots in Intro at tick 0", rt.Phase == LevelPhase.Intro && rt.TimelineTick == 0,
            $"phase={rt.Phase} timeline={rt.TimelineTick}");
        rt.SeekTo(1000);
        var introTick = rt.TimelineTick;
        Check("keys: explicit SeekTo fast-forwards Intro to t=1000", rt.Phase == LevelPhase.Intro && introTick == 1000,
            $"phase={rt.Phase} tick={introTick}");
        await SendKeyAsync(Key.Space);
        Check("keys: Space in plain Intro does NOT skip Intro", rt.Phase == LevelPhase.Intro && rt.TimelineTick == introTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={introTick}");
        await SendKeyAsync(Key.Enter);
        Check("keys: Enter in plain Intro does NOT skip Intro", rt.Phase == LevelPhase.Intro && rt.TimelineTick == introTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={introTick}");

        rt.SeekTo(Math.Min(rt.LawnEndTick - 1, rt.IntroEndTick + 100));
        var lawnTick = rt.TimelineTick;
        Check("keys: reached LawnLay via explicit SeekTo", rt.Phase == LevelPhase.LawnLay,
            $"phase={rt.Phase} tick={lawnTick} introEnd={rt.IntroEndTick} lawnEnd={rt.LawnEndTick}");
        await SendKeyAsync(Key.Space);
        Check("keys: Space in LawnLay does NOT seek to BattleStartTick", rt.Phase == LevelPhase.LawnLay && rt.TimelineTick == lawnTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={lawnTick}");
        await SendKeyAsync(Key.Enter);
        Check("keys: Enter in LawnLay does NOT seek to BattleStartTick", rt.Phase == LevelPhase.LawnLay && rt.TimelineTick == lawnTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={lawnTick}");

        rt.SeekTo(rt.ReadySetPlantStartTick + 100);
        var readyTick = rt.TimelineTick;
        Check("keys: reached ReadySetPlant via explicit SeekTo", rt.Phase == LevelPhase.ReadySetPlant,
            $"phase={rt.Phase} tick={readyTick} readyStart={rt.ReadySetPlantStartTick} battleStart={rt.BattleStartTick}");
        await SendKeyAsync(Key.Space);
        Check("keys: Space in ReadySetPlant does NOT seek to BattleStartTick", rt.Phase == LevelPhase.ReadySetPlant && rt.TimelineTick == readyTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={readyTick}");
        await SendKeyAsync(Key.Enter);
        Check("keys: Enter in ReadySetPlant does NOT seek to BattleStartTick", rt.Phase == LevelPhase.ReadySetPlant && rt.TimelineTick == readyTick,
            $"phase={rt.Phase} tick={rt.TimelineTick} before={readyTick}");

        rt.SeekTo(rt.BattleStartTick + 10);
        Check("keys: explicit SeekTo reached Battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} battle={rt.BattleTick}");
        await SendKeyAsync(Key.Space);
        Check("keys: Space in Battle still opens the original GAME PAUSED dialog", (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_pauseDialog") ?? false),
            $"paused={Raw(level, "_paused")} dialog={Raw(level, "_pauseDialog")}");
        await SendKeyAsync(Key.Escape);
        Check("keys: Escape closes the pause dialog back to Battle", !(bool)(Raw(level, "_paused") ?? true) && rt.Phase == LevelPhase.Battle);
        await SendKeyAsync(Key.Enter);
        Check("keys: Enter in Battle keeps the same original pause behavior", (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_pauseDialog") ?? false));
        await SendKeyAsync(Key.Escape);
        Check("keys: second Escape resumes Battle", !(bool)(Raw(level, "_paused") ?? true));
        await DisposeAsync(level);

        // Explicit test fast-forward API stays available for probes (never bound to a player key).
        var (level2, rt2) = await BootAsync("1-2");
        rt2.SkipIntro();
        Check("keys: explicit runtime.SkipIntro() API still fast-forwards Intro", rt2.Phase == LevelPhase.LawnLay && rt2.TimelineTick == rt2.IntroEndTick,
            $"phase={rt2.Phase} tick={rt2.TimelineTick} introEnd={rt2.IntroEndTick}");
        rt2.SeekTo(rt2.BattleStartTick + 10);
        Check("keys: explicit runtime.SeekTo(BattleStartTick) API still works", rt2.Phase == LevelPhase.Battle && rt2.BattleTick >= 10,
            $"phase={rt2.Phase} battle={rt2.BattleTick}");
        await DisposeAsync(level2);
    }

    // ---------------- r111 Dave dialogue Space/Enter advance stays ----------------
    private async Task RunDaveAsync()
    {
        var (level, rt) = await BootAsync("1-5");
        Check("dave: 1-5 first-adventure Dave script active", rt.DaveAvailable && rt.DaveVariantId == "shovel-first",
            $"available={rt.DaveAvailable} variant={rt.DaveVariantId}");
        var guard = 0;
        while (rt.Phase == LevelPhase.Intro && !rt.DaveDialogueActive && guard++ < 20000) rt.Step();
        Check("dave: reached an active dialogue line", rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive,
            $"phase={rt.Phase} tick={rt.TimelineTick} msg={rt.DaveMessageIndex} guard={guard}");
        var beforeMsg = rt.DaveMessageIndex;
        var beforeTick = rt.TimelineTick;
        await SendKeyAsync(Key.Space);
        Check("dave: Space advances the current Dave line (cutscene advance preserved)",
            rt.Phase == LevelPhase.Intro && rt.DaveMessageIndex != beforeMsg && rt.TimelineTick == beforeTick,
            $"before={beforeMsg} after={rt.DaveMessageIndex} tick={rt.TimelineTick} phase={rt.Phase}");
        var midMsg = rt.DaveMessageIndex;
        await SendKeyAsync(Key.Enter);
        Check("dave: Enter advances the current Dave line too",
            rt.Phase == LevelPhase.Intro && rt.DaveMessageIndex != midMsg && rt.TimelineTick == beforeTick,
            $"before={midMsg} after={rt.DaveMessageIndex} tick={rt.TimelineTick} phase={rt.Phase}");
        var midTick = rt.TimelineTick;
        rt.SeekTo(rt.BattleStartTick + 10);
        Check("dave: explicit SeekTo still bypasses remaining dialogue for probes",
            rt.Phase == LevelPhase.Battle && rt.BattleTick >= 10,
            $"phase={rt.Phase} battle={rt.BattleTick} (started from timeline={midTick})");
        await DisposeAsync(level);
    }
}
