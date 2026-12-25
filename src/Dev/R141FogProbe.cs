using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r141 W4 fog acceptance probe.
///   Runtime part (always): a REAL LevelRuntime + ActorSceneBridge, synthetic fog level data
///   (terrain.kind=fog, fog { enabled:true, leftColumn:5 }, intro 6000 + sod 6000..8000 + mower 550 + ready 1830).
///   Covers Board::InitLevel init, intro fade + cutscene roll-in at 5950 (fog levels have sod=0;
///   mFogTime=1400 shifts ReadySetPlantStart to 7950 and BattleStart to 9780), battle state,
///   StageHasPool water rows (LILY_PAD + SEA_SHROOM real planting), Blover 4000 / 2000 curve,
///   31-cell Plantern and 5-cell Torchwood clearing with real plant actors (P_26/P_23), a removed
///   plant stops clearing, plus a before/after digest. Scene part also asserts fog pool water
///   (night textures) is drawn and Fog house game-over art bg4 overlay/mask.
///   Scene part (real window only): the synthetic level is serialized to a temp JSON, installed as
///   a LevelLoader external override (index 1) and boots the shipped LevelScene.tscn so the real
///   FogLayer is rendered at 800x600 (--wide=0) or 1280x720 (--wide=1) with screenshots.
/// Usage: godot --path . --scene=res://src/Dev/R141FogProbe.tscn -- --out=DIR --tag=name --wide=1 --mute
/// </summary>
public partial class R141FogProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r141-fog-probe/runs";
    private string _tag = "r141fog";
    private bool _wide;
    private bool _sceneOnly;
    private int _passed;
    private int _failed;
    private LevelAssets? _assets;

    private static string Fm(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private static bool Near(float a, float b, float tol = 1e-3f) => MathF.Abs(a - b) <= tol;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R141 PASS " : "R141 FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await NextFrame();
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "null viewport image"); return null; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static LevelDefinition SyntheticLevel()
    {
        return new LevelDefinition
        {
            SchemaVersion = 3,
            Index = 1,
            Id = "r141-fog-probe",
            Area = 4,
            Sub = 1,
            Type = "adventure",
            DisplayName = "r141 fog probe",
            Capabilities = new LevelCapabilitiesDefinition { LevelScene = true },
            Terrain = new LevelTerrainDefinition { Kind = "fog", Rows = 6, PlayableRows = new List<int> { 0, 1, 2, 3, 4, 5 } },
            StartingSun = 500,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 4, Seeds = new List<string> { "PLANTERN", "TORCHWOOD", "LILY_PAD", "SEA_SHROOM" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
            Music = new LevelMusicDefinition { Track = "mainmusic", VolumeDb = -30.0 },
            Presentation = new LevelPresentationDefinition { Background = "background4.jpg", BackgroundOffsetX = -220 },
            Background = new LevelBackgroundDefinition { Texture = "background4.jpg", OffsetX = -220, OffsetY = 0, CameraX = 0 },
            Intro = new LevelIntroDefinition
            {
                DurationTicks = 6000,
                Camera = new LevelCameraDefinition
                {
                    Easing = "linear",
                    Keyframes = new List<LevelCameraKeyframeDefinition>
                    {
                        new() { Tick = 0, X = 0f }, new() { Tick = 6000, X = 0f },
                    },
                },
            },
            // r141 follow-up: fog levels have NO sod roll (CutScene::StartLevelIntro 679-688 sets
            // mSodTime only for first-time adventure levels 1/2/4), mower entry 550, then mFogTime 1400.
            Lawn = new LevelLawnDefinition { MowerEntryTicks = 550 },
            ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = true, DurationTicks = 1830, Cue = "readysetplant.ogg" },
            Fog = new LevelFogDefinition { Enabled = true, LeftColumn = 5 },
        };
    }

    public override void _Ready()
    {
        Engine.TimeScale = 0.0;
        Engine.MaxFps = 60;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw == "--wide=1") _wide = true;
            else if (raw == "--scene-only") _sceneOnly = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        GD.Print($"R141 begin tag={_tag} wide={_wide} headless={DisplayServer.GetName() == "headless"} out={_outDir}");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            if (!_sceneOnly)
                await RuntimePartAsync();
            if (DisplayServer.GetName() != "headless")
                await ScenePartAsync();
            else
                GD.Print("R141 headless: real-window LevelScene part skipped");
        }
        catch (Exception exception)
        {
            Check("probe completed without exception", false, exception.ToString());
        }
        GD.Print($"R141 SUMMARY pass={_passed} fail={_failed} tag={_tag} wide={_wide} out={_outDir}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static SeedChooserProfile FullProfile(GameData data) => new()
    {
        Level = 1,
        Unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").ToArray(),
        AdventureFinished = false,
        Purchases = 0,
        Coins = 500,
    };

    private static readonly string[] Picks = { "PLANTERN", "TORCHWOOD", "LILY_PAD", "SEA_SHROOM" };

    // ------------------------------------------------------------------ real runtime part

    private static ulong Digest(LevelRuntime rt)
    {
        ulong h = 1469598103934665603UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        Mix((ulong)rt.TimelineTick); Mix((ulong)rt.BattleTick); Mix((ulong)rt.FogBlownCountDown);
        Mix((ulong)BitConverter.SingleToInt32Bits(rt.FogOffset)); Mix((ulong)(rt.StageHasFog ? 1 : 0));
        Mix((ulong)rt.FogLeftColumn);
        for (var x = 0; x < FogRules.Columns; x++)
            for (var y = 0; y < FogRules.FogRows; y++)
                Mix((ulong)rt.FogOpacityAt(x, y));
        return h;
    }

    private async Task RuntimePartAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        _assets = new LevelAssets();
        var def = SyntheticLevel();
        var plan = LevelInterpreter.Interpret(def, data);
        Check("interpreter: FogPlan enabled left=5 rollIn=null fogTimeTicks=null, terrain fog 6 rows; IsWaterRow fog 2/3 true",
            plan.Fog is { Enabled: true, LeftColumn: 5, RollInTickOverride: null, FogTimeTicksOverride: null } && plan.Terrain == TerrainKind.Fog && plan.Rows == 6 &&
            BoardGeometry.IsWaterRow(TerrainKind.Fog, 2) && BoardGeometry.IsWaterRow(TerrainKind.Fog, 3) &&
            !BoardGeometry.IsWaterRow(TerrainKind.Fog, 0) && !BoardGeometry.IsWaterRow(TerrainKind.Night, 2));

        var container = new Node2D { Name = "R141FogRuntimeContainer" };
        AddChild(container);
        var layer = new Node2D { Name = "R141FogRuntimeLayer", ZIndex = 10 };
        container.AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var rt = new LevelRuntime(data, def, plan, _assets, audio, bridge, layer, seed: 0xF141A1u,
            playerName: "R141", deferStartupAudio: true, chooserProfile: FullProfile(data),
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        try
        {
            var zero = true;
            for (var x = 0; x < 9; x++) for (var y = 0; y < 7; y++) zero &= rt.FogOpacityAt(x, y) == 0;
            Check("Board::InitLevel init: StageHasFog, left=5, countdown=200, offset=665, 9x7 grid zero, rollInTick=5950, fogShift=1400, Phase=Intro",
                rt.StageHasFog && rt.FogLeftColumn == 5 && rt.FogBlownCountDown == 200 && Near(rt.FogOffset, 665f) && zero &&
                rt.FogRollInTick == 5950 && rt.FogShiftTicks == 1400 && rt.LawnEndTick == 7950 && rt.BattleStartTick == 9780 && rt.Phase == LevelPhase.Intro,
                $"fog={rt.StageHasFog} left={rt.FogLeftColumn} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} rollIn={rt.FogRollInTick} shift={rt.FogShiftTicks} lawnEnd={rt.LawnEndTick} battle={rt.BattleStartTick} phase={rt.Phase}");
            Check("offset at init is 1065-left*80 (left 5 -> 665); _gridCelLook was already rolled (0..19)",
                Near(rt.FogOffset, 1065f - 5 * 80f) && rt.GridCelLookAt(0, 0) is >= 0 and < 20 && rt.GridCelLookAt(4, 6) == rt.GridCelLookAt(4, 0));

            var guard = 0;
            while (rt.TimelineTick < 1000 && guard++ < 100000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            Check("intro 100 ticks: fade-in +1 (left=100, others=100, y=6 same, x<5 zero)",
                rt.TimelineTick == 1000 && rt.FogOpacityAt(5, 0) == 100 && rt.FogOpacityAt(6, 0) == 100 &&
                rt.FogOpacityAt(6, 6) == 100 && rt.FogOpacityAt(4, 0) == 0 && rt.FogOpacityAt(5, 6) == 100,
                $"t={rt.TimelineTick} (5,0)={rt.FogOpacityAt(5, 0)} (6,6)={rt.FogOpacityAt(6, 6)} (4,0)={rt.FogOpacityAt(4, 0)}");

            while (rt.TimelineTick < 3000 && guard++ < 100000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            var saturated = rt.FogOpacityAt(5, 0) == 200 && rt.FogOpacityAt(5, 6) == 200;
            for (var x = 6; x < 9; x++) for (var y = 0; y < 7; y++) saturated &= rt.FogOpacityAt(x, y) == 255;
            for (var x = 0; x < 5; x++) for (var y = 0; y < 7; y++) saturated &= rt.FogOpacityAt(x, y) == 0;
            Check("intro 300 ticks: saturated (left column capped 200, others 255, x<5 zero), offset still max 665, countdown 200",
                saturated && Near(rt.FogOffset, 665f) && rt.FogBlownCountDown == 200,
                $"t={rt.TimelineTick} (5,0)={rt.FogOpacityAt(5, 0)} (8,6)={rt.FogOpacityAt(8, 6)} off={Fm(rt.FogOffset)} cd={rt.FogBlownCountDown}");

            while (rt.TimelineTick < 5950 && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            Check("cutscene roll-in starts only AFTER tick 5950 (strict >; sod=0 for fog levels): at 5950 countdown=200 offset=665 (pre-chooser phase Intro, after chooser phase LawnLay)",
                rt.TimelineTick == 5950 && rt.FogBlownCountDown == 200 && Near(rt.FogOffset, 665f) && rt.Phase is LevelPhase.Intro or LevelPhase.LawnLay,
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} phase={rt.Phase}");
            if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks);
            rt.Step();
            var at199 = FogRules.UpdateFogOffset(665f, 199, 5, true);
            Check("tick 5960: countdown 200->199 and offset = intro curve(200,0,199,max,0,EASE_OUT)",
                rt.TimelineTick == 5960 && rt.FogBlownCountDown == 199 && Near(rt.FogOffset, at199, 0.001f),
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} want={Fm(at199)}");

            while (rt.TimelineTick < 6100 && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            // 200 decrements x 10 ms = 2000 ms after 5950 -> roll-in ends at 7950 = ReadySetPlantStart.
            Check("roll-in mid-way at timeline 6100: countdown=185, offset = intro curve(countdown 185)",
                rt.TimelineTick == 6100 && rt.FogBlownCountDown == 185 &&
                Near(rt.FogOffset, FogRules.UpdateFogOffset(665f, 185, 5, true), 0.001f),
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)}");
            while (rt.TimelineTick < 7950 && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            // mFogTime shift: ReadySetPlant starts at 7950 (not 6550) = 6000 intro + 550 mower + 1400 fog;
            // roll-in countdown reaches 0 on this same tick; BattleStart = 7950 + 1830 = 9780.
            Check("mFogTime shift: at 7950 countdown=0, offset~0, Phase=ReadySetPlant, LawnEndTick=7950, BattleStartTick=9780, FogShiftTicks=1400",
                rt.TimelineTick == 7950 && rt.FogBlownCountDown == 0 && rt.FogOffset < 0.02f && rt.Phase == LevelPhase.ReadySetPlant &&
                rt.LawnEndTick == 7950 && rt.BattleStartTick == 9780 && rt.FogShiftTicks == 1400 && rt.FogOpacityAt(5, 0) == 200,
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} phase={rt.Phase} lawnEnd={rt.LawnEndTick} battle={rt.BattleStartTick} shift={rt.FogShiftTicks} (5,0)={rt.FogOpacityAt(5, 0)}");

            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            var battleOffset = rt.FogOffset;
            Check("Battle reached at timeline 9780 (6000+550 mower+1400 fog+1830 ready, no sod): countdown=0, offset frozen tiny, cards=[PLANTERN,TORCHWOOD,LILY_PAD,SEA_SHROOM]",
                rt.Phase == LevelPhase.Battle && rt.TimelineTick == 9780 && rt.BattleTick == 1 && rt.FogBlownCountDown == 0 &&
                battleOffset < 0.02f && rt.BattleCards.Count == 4 && rt.BattleCards.Any(c => c.SeedId == "PLANTERN") && rt.BattleCards.Any(c => c.SeedId == "TORCHWOOD") &&
                rt.BattleCards.Any(c => c.SeedId == "LILY_PAD") && rt.BattleCards.Any(c => c.SeedId == "SEA_SHROOM"),
                $"t={rt.TimelineTick} bt={rt.BattleTick} cd={rt.FogBlownCountDown} off={Fm(battleOffset)} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            var battleDigest = Digest(rt);
            GD.Print($"R141 DIGEST battle {battleDigest:X16} timeline={rt.TimelineTick} battleTick={rt.BattleTick} cd={rt.FogBlownCountDown} offsetBits={BitConverter.SingleToInt32Bits(rt.FogOffset)} left={rt.FogLeftColumn}");

            for (var i = 0; i < 50; i++) rt.Step();
            Check("battle +50 ticks without fog events: countdown stays 0, offset frozen (block skipped), grid maxed",
                rt.BattleTick == 51 && rt.FogBlownCountDown == 0 && Near(rt.FogOffset, battleOffset, 1e-6f) && rt.FogOpacityAt(5, 0) == 200 && rt.FogOpacityAt(8, 6) == 255);

            // r141 follow-up: fog rows 2/3 are Board::StageHasPool water rows (like Pool rows 2/3).
            Check("fog water rows: BoardGeometry.IsWaterRow(Fog,2/3)=true, 0/1/4/5=false; runtime Layout.IsWaterRow(2)=true; HasPool(Fog)=true",
                BoardGeometry.IsWaterRow(TerrainKind.Fog, 2) && BoardGeometry.IsWaterRow(TerrainKind.Fog, 3) &&
                !BoardGeometry.IsWaterRow(TerrainKind.Fog, 0) && !BoardGeometry.IsWaterRow(TerrainKind.Fog, 1) &&
                !BoardGeometry.IsWaterRow(TerrainKind.Fog, 4) && !BoardGeometry.IsWaterRow(TerrainKind.Fog, 5) &&
                rt.Layout.IsWaterRow(2) && rt.Layout.IsWaterRow(3) && !rt.Layout.IsWaterRow(4) && BoardGeometry.HasPool(rt.Plan.Terrain));
            var planternProbeSlot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "PLANTERN");
            var lilySlot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "LILY_PAD");
            var seaSlot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "SEA_SHROOM");
            var blockedOnWater = !rt.TryPlant(planternProbeSlot, 7, 3);
            var lilyPlanted = lilySlot >= 0 && rt.TryPlant(lilySlot, 6, 2);
            // Board::CanPlantAt 2801-2808: SEASHROOM needs IsPoolSquare and (aNormalPlant || aUnderPlant)==false,
            // so it is rejected on top of the LilyPad and must go in an empty water cell.
            var seaOnLilyRejected = !rt.TryPlant(seaSlot, 6, 2);
            var seaPlanted = seaSlot >= 0 && rt.TryPlant(seaSlot, 7, 3);
            var afterWaterPlant = bridge.SnapshotActors();
            Check("fog water planting: land PLANTERN on empty water row rejected; LILY_PAD(6,2) succeeds as P_17; SEA_SHROOM on LilyPad rejected (CanPlantAt 2808) and at empty water (7,3) succeeds as P_25",
                blockedOnWater && lilyPlanted && seaOnLilyRejected && seaPlanted &&
                afterWaterPlant.Any(s => s.IsPlant && s.ActorId == "P_17" && s.Row == 2 && s.IsAlive) &&
                afterWaterPlant.Any(s => s.IsPlant && s.ActorId == "P_25" && s.Row == 3 && s.IsAlive) &&
                rt.FogBlownCountDown == 0 && Near(rt.FogOffset, battleOffset, 1e-6f),
                $"blockedOnWater={blockedOnWater} lily={lilyPlanted} seaOnLilyRejected={seaOnLilyRejected} sea={seaPlanted} actors=[{string.Join(",", afterWaterPlant.Where(s => s.IsPlant).Select(s => s.ActorId + "@" + s.Row))}]");

            var planternSlot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "PLANTERN");
            var planted = planternSlot >= 0 && rt.TryPlant(planternSlot, 6, 5);
            Check("TryPlant PLANTERN at grid (6,5) on fog board (real P_26 actor, health 300)", planted,
                $"slot={planternSlot} cards={rt.BattleCards.Count}");
            if (planted)
            {
                rt.Step();
                Check("UpdateFog: refill then ClearFogAroundPlant(size 4, col6 row5): center 255-6=249, y=6 249, left cap 200-6=194, outside 255, x<5 stays 0",
                    rt.FogOpacityAt(6, 5) == 249 && rt.FogOpacityAt(6, 6) == 249 && rt.FogOpacityAt(5, 5) == 194 &&
                    rt.FogOpacityAt(8, 3) == 249 && rt.FogOpacityAt(8, 2) == 255 && rt.FogOpacityAt(4, 5) == 0,
                    $"c={rt.FogOpacityAt(6, 5)} y6={rt.FogOpacityAt(6, 6)} left={rt.FogOpacityAt(5, 5)} (8,3)={rt.FogOpacityAt(8, 3)} (8,2)={rt.FogOpacityAt(8, 2)} (4,5)={rt.FogOpacityAt(4, 5)}");
                rt.Step();
                Check("next tick: refill +3 then clear -6 => 249->252->246 (continuous clearing, not one-shot)",
                    rt.FogOpacityAt(6, 5) == 246, $"center={rt.FogOpacityAt(6, 5)}");

                // Second real PLANTERN spawned directly at (5,2) to observe the excluded dx+dy==5 corners
                // (with col 6 those corners fall outside the fog area x>=5).
                var extraHandle = bridge.Spawn(new ActorSpawnRequest("P_26", BoardGeometry.GridToPixelX(5),
                    BoardGeometry.GridToPixelY(0, 2, TerrainKind.Fog), 2, true, false, string.Empty, Array.Empty<string>()));
                Check("direct real P_26 spawn at grid (5,2) for the corner mask", extraHandle.Id != 0, $"handle={extraHandle.Id}");
                rt.Step();
                // (8,4) is also inside the first Plantern's mask (dx=2,dy=-1 from (6,5)), so only row-0 (8,0)
                // isolates the excluded |dx|=3,|dy|=2 corner of the (5,2) Plantern.
                Check("Plantern corner exclusion: at (5,2) |dx|=3,|dy|=2 -> (8,0) stays 255; (8,1),(8,2) cleared 249; left col (5,0),(5,2)=194",
                    rt.FogOpacityAt(8, 0) == 255 && rt.FogOpacityAt(8, 1) == 249 && rt.FogOpacityAt(8, 2) == 249 &&
                    rt.FogOpacityAt(5, 0) == 194 && rt.FogOpacityAt(5, 2) == 194,
                    $"corner(8,0)={rt.FogOpacityAt(8, 0)} (8,1)={rt.FogOpacityAt(8, 1)} (8,2)={rt.FogOpacityAt(8, 2)} (5,0)={rt.FogOpacityAt(5, 0)} (5,2)={rt.FogOpacityAt(5, 2)}");

                if (bridge is IActorCombatBridge combatExtra)
                {
                    var snap2 = combatExtra.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_26" && s.Row == 2);
                    var killed2 = snap2.Handle != 0 && combatExtra.ApplyDamageToActor(snap2.Handle, 1000000, DamageKind.Normal);
                    Check("extra P_26 at (5,2) killed through the normal combat API", killed2, $"handle={snap2.Handle}");
                    rt.Step();
                    Check("after the (5,2) Plantern dies: (8,1) refills 249->252, while the first Plantern at (6,5) continues 243->240",
                        rt.FogOpacityAt(8, 1) == 252 && rt.FogOpacityAt(6, 5) == 240,
                        $"(8,1)={rt.FogOpacityAt(8, 1)} (6,5)={rt.FogOpacityAt(6, 5)}");
                    rt.Step(); rt.Step();
                    Check("2 more ticks: extra area (8,1)->255 capped; first Plantern cell 240->237->234",
                        rt.FogOpacityAt(8, 1) == 255 && rt.FogOpacityAt(6, 5) == 234,
                        $"(8,1)={rt.FogOpacityAt(8, 1)} (6,5)={rt.FogOpacityAt(6, 5)}");
                }

                var beforeBlow = rt.FogOpacityAt(6, 5);
                rt.BlowFogWithBlover();
                Check("BlowFogWithBlover interface sets countdown=4000 (Plant.cpp 4276), grid unchanged until next tick",
                    rt.FogBlownCountDown == 4000 && rt.FogOpacityAt(6, 5) == beforeBlow && beforeBlow == 234);
                rt.Step();
                var afterBlow1 = FogRules.UpdateFogOffset(battleOffset, 4000, 5, false);
                var expectBlowCenter = Math.Min(255, beforeBlow + 20) - 40;
                Check("blover tick 1: offset linear blow-open (4.98), countdown 3999, fade-in +20 then fade-out -40 -> 214",
                    rt.FogBlownCountDown == 3999 && Near(rt.FogOffset, afterBlow1, 0.002f) && rt.FogOffset > 4f && rt.FogOffset < 6f &&
                    rt.FogOpacityAt(6, 5) == expectBlowCenter && expectBlowCenter == 214,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} want={Fm(afterBlow1)} center={rt.FogOpacityAt(6, 5)} wantCenter={expectBlowCenter}");

                guard = 0;
                while (rt.FogBlownCountDown > 2000 && guard++ < 5000) rt.Step();
                // While the fog is blown open mFogOffset=665 -> aFogOffsetX=(offset+50)/100=7: the clearing
                // window moves 7 columns LEFT of the Plantern and leaves the fog area, so +20 refills it to 255.
                Check("countdown 2000: offset max 665 => aFogOffsetX=7 moves the clearing window off-grid; +20 refills center to 255",
                    rt.FogBlownCountDown == 2000 && Near(rt.FogOffset, 665f, 0.001f) && rt.FogOpacityAt(6, 5) == 255 &&
                    (int)((rt.FogOffset + 50f) / 100f) == 7,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)} offX={(int)((rt.FogOffset + 50f) / 100f)} bt={rt.BattleTick}");
                rt.Step();
                Check("countdown 1999: speed switches to +1 (capped 255), offset still max (used old 2000), clearing window still off-grid",
                    rt.FogBlownCountDown == 1999 && Near(rt.FogOffset, 665f, 0.001f) && rt.FogOpacityAt(6, 5) == 255,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)}");
                rt.Step();
                var slideAt1999 = FogRules.UpdateFogOffset(665f, 1999, 5, false);
                Check("next tick: offset starts 2000..0 slide-in (~664.3), countdown 1998, grid still 255 while offX=7",
                    rt.FogBlownCountDown == 1998 && Near(rt.FogOffset, slideAt1999, 0.002f) && rt.FogOpacityAt(6, 5) == 255 && slideAt1999 < 665f,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} want={Fm(slideAt1999)} center={rt.FogOpacityAt(6, 5)}");

                guard = 0;
                while (rt.FogBlownCountDown > 1000 && guard++ < 5000) rt.Step();
                var offX1000 = (int)((rt.FogOffset + 50f) / 100f);
                // Offset is computed from the PRE-decrement countdown: display cd=1000 uses age 1001.
                var wantAtCd1000 = FogRules.UpdateFogOffset(665f, 1001, 5, false);
                Check("countdown 1000: offset=curve(age 1001)=166.58 -> aFogOffsetX=2 -> clearing window reaches the Plantern again; cells eroded to 0 (+1/-2)",
                    rt.FogBlownCountDown == 1000 && Near(rt.FogOffset, wantAtCd1000, 0.002f) && Near(rt.FogOffset, 166.58f, 0.02f) && offX1000 == 2 &&
                    rt.FogOpacityAt(6, 5) == 0 && rt.FogOpacityAt(5, 5) == 0,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} want={Fm(wantAtCd1000)} offX={offX1000} center={rt.FogOpacityAt(6, 5)} left={rt.FogOpacityAt(5, 5)}");

                guard = 0;
                while (rt.FogBlownCountDown > 0 && guard++ < 5000) rt.Step();
                Check("blover 4000 ticks consumed: countdown=0, offset ~0 (tiny residual), Plantern cells stay cleared to 0",
                    rt.FogBlownCountDown == 0 && rt.FogOffset < 0.02f && rt.FogOpacityAt(6, 5) == 0,
                    $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)}");

                // Remove the first Plantern: clearing must stop; the grid then refills at +3 per tick.
                if (bridge is IActorCombatBridge combat)
                {
                    var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_26" && s.Row == 5);
                    var killed = snap.Handle != 0 && combat.ApplyDamageToActor(snap.Handle, 1000000, DamageKind.Normal);
                    Check("first P_26 Plantern (row 5) killed through the normal combat API", killed, $"handle={snap.Handle}");
                    rt.Step();
                    Check("dead Plantern no longer clears: cell 0->3 (+3 normal refill)", rt.FogOpacityAt(6, 5) == 3, $"center={rt.FogOpacityAt(6, 5)}");
                    rt.Step(); rt.Step();
                    Check("3 ticks after death: 0->3->6->9 (+3 per tick, no -6)", rt.FogOpacityAt(6, 5) == 9, $"center={rt.FogOpacityAt(6, 5)}");
                    guard = 0;
                    while (rt.FogOpacityAt(6, 5) < 255 && guard++ < 100) rt.Step();
                    Check("dead Plantern: cell fully refills back to 255 at +3/tick (~85 ticks)", rt.FogOpacityAt(6, 5) == 255 && rt.FogOpacityAt(6, 6) == 255,
                        $"center={rt.FogOpacityAt(6, 5)} y6={rt.FogOpacityAt(6, 6)}");
                    while (rt.FogOpacityAt(8, 1) < 255 && guard++ < 100) rt.Step();
                }

                var torchSlot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "TORCHWOOD");
                var torchPlanted = torchSlot >= 0 && rt.TryPlant(torchSlot, 7, 1);
                Check("TryPlant TORCHWOOD at grid (7,1) (real P_23 actor)", torchPlanted, $"slot={torchSlot}");
                if (torchPlanted)
                {
                    rt.Step();
                    Check("Torchwood size 1 = 5-cell cross cleared (7,1),(6,1),(8,1),(7,0),(7,2)=249; (7,3)=255",
                        rt.FogOpacityAt(7, 1) == 249 && rt.FogOpacityAt(6, 1) == 249 && rt.FogOpacityAt(8, 1) == 249 &&
                        rt.FogOpacityAt(7, 0) == 249 && rt.FogOpacityAt(7, 2) == 249 && rt.FogOpacityAt(7, 3) == 255,
                        $"center={rt.FogOpacityAt(7, 1)} up={rt.FogOpacityAt(7, 0)} right={rt.FogOpacityAt(8, 1)} below={rt.FogOpacityAt(7, 3)}");
                    rt.Step(); rt.Step();
                    Check("Torchwood continuous: 249+3-6=246 then 243 (refill +3, clear -6 every tick)",
                        rt.FogOpacityAt(7, 1) == 243, $"center={rt.FogOpacityAt(7, 1)}");
                }
                GD.Print($"R141 DIGEST after {Digest(rt):X16} battleTick={rt.BattleTick} timeline={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)}");
            }
        }
        finally
        {
            rt.Bridge.Clear();
            container.QueueFree();
            await Frames(2);
        }
    }

    // ------------------------------------------------------------------ real LevelScene part

    private string WriteSyntheticLevelJson(LevelDefinition def)
    {
        var opts = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        var path = Path.Combine(_outDir, _tag + "_synthetic_level.json");
        File.WriteAllText(path, JsonSerializer.Serialize(def, opts));
        return path;
    }

    private string WriteProfile()
    {
        var data = GameDataLoader.LoadEmbedded();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R141Probe", ["Language"] = "en", ["Level"] = 1,
            ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 500,
        };
        var path = Path.Combine(_outDir, _tag + "_profile.json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task ScenePartAsync()
    {
        // Window / UI mode first; LevelScene._Ready calls WidescreenLayout.ApplyDisplayMode and
        // AttachContentRoot using the live visible rect.
        MenuSettings.EnsureLoaded();
        MenuSettings.Widescreen16x9 = _wide;
        Engine.TimeScale = 0.0;
        DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
        // LevelScene._Ready would do this too; set the stretch/aspect first so GetVisibleRect is the
        // live 16:9 visible span (1066.67x600) before we compute the expected content offset.
        WidescreenLayout.ApplyDisplayMode(_wide, false);
        await Frames(4);
        var visible = GetViewport().GetVisibleRect().Size;
        GD.Print($"R141 scene visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()} {WidescreenLayout.DescribeState()}");
        Check("window/visible rect is 4:3 800x600 or 16:9 ~1066x600",
            _wide ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
            $"visible={visible.X}x{visible.Y}");

        var def = SyntheticLevel();
        var jsonPath = WriteSyntheticLevelJson(def);
        LevelLoader.ConfigureExternalOverrides(jsonPath, null);
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile());

        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(scene, "r141-fog-probe");
        AddChild(scene);
        await Frames(3);
        var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", F)!.GetValue(scene)!;
        var fogLayer = (LevelDrawLayer?)typeof(LevelScene).GetField("_fogLayer", F)!.GetValue(scene);
        var entityRoot = (Node2D)typeof(LevelScene).GetField("_entityRoot", F)!.GetValue(scene)!;
        var plantPreview = (Node2D)typeof(LevelScene).GetField("_plantPreviewLayer", F)!.GetValue(scene)!;
        var hudLayer = (Control)typeof(LevelScene).GetField("_hudLayer", F)!.GetValue(scene)!;
        var rootOffset = WidescreenLayout.ContentOffset(visible);

        try
        {
            Check("real LevelScene booted r141-fog-probe synthetic v3 level from external override: Intro, StageHasFog left=5, countdown=200 offset=665",
                rt.Phase == LevelPhase.Intro && rt.StageHasFog && rt.FogLeftColumn == 5 && rt.FogBlownCountDown == 200 && Near(rt.FogOffset, 665f) && scene.Name == "LevelScene",
                $"phase={rt.Phase} terrain={rt.Layout.Terrain} fog={rt.StageHasFog} left={rt.FogLeftColumn} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)}");
            Check("R17 FogLayer seam: board590 < TOP=CursorPreview591 < Fog593 < AboveFog594 < Hud595; Fog strictly above preview/TOP (R17-M02 tie restored, R16-V02 kept)",
                fogLayer != null && fogLayer.Name == "FogLayer" && fogLayer.ZIndex == LevelLayerZ.Fog &&
                LevelLayerZ.TopParticle > LevelLayerZ.HighestBoardZ && LevelLayerZ.CursorPreview == LevelLayerZ.TopParticle &&
                LevelLayerZ.Fog == 593 && LevelLayerZ.AboveFog == LevelLayerZ.Fog + 1 && LevelLayerZ.TopUi == LevelLayerZ.AboveFog + 1 &&
                plantPreview.ZIndex == LevelLayerZ.CursorPreview && plantPreview.ZIndex == LevelLayerZ.TopParticle &&
                fogLayer.ZIndex > plantPreview.ZIndex && fogLayer.ZIndex < hudLayer.ZIndex && LevelLayerZ.TopUi == hudLayer.ZIndex,
                $"z={fogLayer?.ZIndex} previewZ={plantPreview.ZIndex} previewIdx={plantPreview.GetIndex()} fogIdx={fogLayer?.GetIndex()} hudZ={hudLayer.ZIndex}");
            await Frames(2);
            Check("FogLayer follows EntityRoot content-root position (not viewport pixels); at Intro camera 0 both are 0",
                fogLayer != null && fogLayer.Position == entityRoot.Position && Near(fogLayer.Position.X, 0f, 0.01f),
                $"fogPos={fogLayer?.Position} entityPos={entityRoot.Position}");
            Check("content root offset applied by WidescreenLayout only (root.Position.X = 0 at 4:3, 133.33 at 16:9); stage fog coords stay absolute",
                Near(scene.Position.X, rootOffset.X, 0.05f) && (_wide ? rootOffset.X > 130f : rootOffset.X == 0f),
                $"rootX={Fm(scene.Position.X)} offset={rootOffset} visible={visible.X}x{visible.Y}");

            // r141 follow-up: fog StageHasPool -> PoolEffectDraw(g, StageIsNight()=true): night textures/0x30 caustic.
            var poolEffect = (PoolWaterEffect?)typeof(LevelScene).GetField("_poolWaterEffect", F)!.GetValue(scene);
            Check("fog StageHasPool draws pool water: _poolWaterEffect != null, Ready, NightReady (pool_base_night/pool_shading_night), LastDrawNight=true, FramesDrawn>0, triangles>0",
                poolEffect != null && poolEffect.Ready && poolEffect.NightReady && poolEffect.LastDrawNight &&
                poolEffect.FramesDrawn > 0 && poolEffect.LastDrawnTriangles > 0,
                $"effect={(poolEffect != null)} ready={poolEffect?.Ready} nightReady={poolEffect?.NightReady} lastNight={poolEffect?.LastDrawNight} frames={poolEffect?.FramesDrawn} tris={poolEffect?.LastDrawnTriangles}");
            var sceneAssets = (LevelAssets)typeof(LevelScene).GetField("_assets", F)!.GetValue(scene)!;
            var houseArt = typeof(LevelScene).GetMethod("HouseGameOverArtFor", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, new object[] { TerrainKind.Fog });
            string? H(string n) => houseArt?.GetType().GetProperty(n)?.GetValue(houseArt)?.ToString();
            var houseInteriorPos = (Vector2?)houseArt?.GetType().GetProperty("InteriorPosition")?.GetValue(houseArt);
            var houseMaskPos = (Vector2?)houseArt?.GetType().GetProperty("MaskPosition")?.GetValue(houseArt);
            Check("HouseGameOverArtFor(Fog): background4 interior overlay (-172,246) + mask (-173,133); both textures load (50x200, 184x341)",
                houseArt != null && H("InteriorOverlay") == "background4_gameover_interior_overlay.png" && H("Mask") == "background4_gameover_mask.png" &&
                houseInteriorPos == new Vector2(-172f, 246f) && houseMaskPos == new Vector2(-173f, 133f) &&
                sceneAssets.Texture("background4_gameover_interior_overlay.png")?.GetSize() == new Vector2(50, 200) &&
                sceneAssets.Texture("background4_gameover_mask.png")?.GetSize() == new Vector2(184, 341),
                $"art={(houseArt != null)} overlay={H("InteriorOverlay")}@{(houseInteriorPos?.ToString() ?? "null")} mask={H("Mask")}@{(houseMaskPos?.ToString() ?? "null")}");

            var guard = 0;
            while (rt.TimelineTick < 5000 && guard++ < 100000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            await Frames(3);
            Check("pre-roll-in at timeline <5950: countdown 200, offset 665 (fog cells live at x>=1050 off the 800 stage -> invisible)",
                rt.TimelineTick < 5950 && rt.FogBlownCountDown == 200 && Near(rt.FogOffset, 665f) &&
                (5 * 80 + rt.FogOffset - 15) > 800f,
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} leftCellX={Fm(5 * 80 + rt.FogOffset - 15f)}");
            await Shot("00_intro_before_rollin");

            while (rt.TimelineTick < 6100 && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            await Frames(3);
            Check("roll-in mid-way at timeline 6100: countdown 185, offset=intro curve(185) (fog sliding in)",
                rt.TimelineTick == 6100 && rt.FogBlownCountDown == 185 &&
                Near(rt.FogOffset, FogRules.UpdateFogOffset(665f, 185, 5, true), 0.001f),
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} want={Fm(FogRules.UpdateFogOffset(665f, 185, 5, true))} phase={rt.Phase}");
            await Shot("01a_intro_fog_rolling_in");
            guard = 0;
            while (rt.TimelineTick < 8000 && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            await Frames(3);
            Check("roll-in finished by 7950 = ReadySetPlantStart (fog shift 1400): at 8000 countdown 0, offset<0.02, grid saturated, Phase=ReadySetPlant",
                rt.TimelineTick == 8000 && rt.FogBlownCountDown == 0 && rt.FogOffset < 0.02f && rt.Phase == LevelPhase.ReadySetPlant &&
                rt.FogOpacityAt(5, 0) == 200 && rt.FogOpacityAt(8, 6) == 255,
                $"t={rt.TimelineTick} cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} phase={rt.Phase} (5,0)={rt.FogOpacityAt(5, 0)} (8,6)={rt.FogOpacityAt(8, 6)}");
            await Shot("01b_intro_fog_rolled_in");

            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(Picks); else rt.Step();
            }
            await Frames(3);
            Check("real LevelScene Battle reached at timeline 9780 (fog shift 1400 + ready 1830): fog grid saturated (5,0)=200 (8,6)=255, battle digest logged",
                rt.Phase == LevelPhase.Battle && rt.FogOpacityAt(5, 0) == 200 && rt.FogOpacityAt(8, 6) == 255 && rt.TimelineTick == 9780 && rt.BattleTick == 1 &&
                rt.FogShiftTicks == 1400 && rt.BattleStartTick == 9780,
                $"phase={rt.Phase} t={rt.TimelineTick} bt={rt.BattleTick} shift={rt.FogShiftTicks} battleStart={rt.BattleStartTick} (5,0)={rt.FogOpacityAt(5, 0)} (8,6)={rt.FogOpacityAt(8, 6)}");
            Check("battle: FogLayer.Position == EntityRoot.Position (0 at camera 0); global==root offset; not a screen-pixel position",
                fogLayer != null && fogLayer.Position == entityRoot.Position && Near(fogLayer.Position.X, 0f, 0.001f) &&
                Near(fogLayer.GlobalPosition.X, scene.Position.X, 0.05f),
                $"fogLocal={fogLayer?.Position} entity={entityRoot.Position} fogGlobal={fogLayer?.GlobalPosition} root={scene.Position}");
            var leftCellStageX = 5 * 80 + rt.FogOffset - 15f;
            Check("left fog cell stage X = 5*80+offset-15 = 385 (same both windows); screen X = rootX+385",
                Near(leftCellStageX, 385f, 0.02f) && Near(scene.Position.X + leftCellStageX, rootOffset.X + 385f, 0.05f),
                $"stageX={Fm(leftCellStageX)} screenX={Fm(scene.Position.X + leftCellStageX)} want={Fm(rootOffset.X + 385f)}");
            // r141 F1: 16:9 visible content-right = 933.33 while the original 4:3 single x==8 copy ends at 915.
            var spanBattle = WidescreenLayout.VisibleSpanInContent(visible);
            var visibleRightLocal = spanBattle.End.X - fogLayer!.Position.X;
            var copiesDrawn = (int)typeof(LevelScene).GetField("_lastFogRightCopyCount", F)!.GetValue(scene)!;
            var coveredRightX = (float)typeof(LevelScene).GetField("_lastFogCoveredRightX", F)!.GetValue(scene)!;
            var hwBase = 8 * 80 + rt.FogOffset - 15f;
            var hwWantedCopies = _wide ? 3 : 1; // R144: wide adds one extra copy (2 boundary + 1)
            var hwWantedCovered = FogRules.RightColumnCoveredRight(hwBase, FogRules.HardwareCelWidth, hwWantedCopies);
            Check("r141 F1 wide fog right edge: 16:9 copies=2 covered>=visibleRightLocal (actual 933; single copy only 915.0166 leaves a gap); 4:3 copies=1 covered=915 (original formula unchanged)",
                copiesDrawn == hwWantedCopies && Near(coveredRightX, hwWantedCovered, 0.01f) &&
                (_wide
                    ? coveredRightX >= visibleRightLocal - 0.01f && visibleRightLocal > 915.5f &&
                      FogRules.RightColumnCoveredRight(hwBase, FogRules.HardwareCelWidth, 1) < visibleRightLocal
                    : Near(coveredRightX, 915f, 0.05f) && Near(visibleRightLocal, 800f, 0.01f)),
                $"wide={_wide} copies={copiesDrawn} coveredRight={Fm(coveredRightX)} visibleRightLocal={Fm(visibleRightLocal)} singleCopyRight={Fm(FogRules.RightColumnCoveredRight(hwBase, FogRules.HardwareCelWidth, 1))} hwBase={Fm(hwBase)} rootX={Fm(scene.Position.X)}");
            Check("F1 coverage is render-only: fog logic columns/look/opacity untouched (columns=9, left=5, offset/grid digest same across windows)",
                FogRules.Columns == 9 && rt.FogLeftColumn == 5 && rt.FogOpacityAt(8, 6) == 255 && Near(rt.FogOffset, 0.0166f, 0.01f));
            var digest = Digest(rt);
            GD.Print($"R141 DIGEST scene-battle {digest:X16} timeline={rt.TimelineTick} battleTick={rt.BattleTick} cd={rt.FogBlownCountDown} offsetBits={BitConverter.SingleToInt32Bits(rt.FogOffset)} left={rt.FogLeftColumn} wide={(_wide ? 1 : 0)} rootX={Fm(scene.Position.X)}");
            await Shot("02_battle_full_fog");

            var pslot = rt.BattleCards.ToList().FindIndex(c => c.SeedId == "PLANTERN");
            var planted = pslot >= 0 && rt.TryPlant(pslot, 6, 5);
            rt.Step();
            await Frames(3);
            Check("real scene: TryPlant PLANTERN(6,5) + 1 tick -> fog cleared center 249 / row6 249 / left col 194",
                planted && rt.FogOpacityAt(6, 5) == 249 && rt.FogOpacityAt(6, 6) == 249 && rt.FogOpacityAt(5, 5) == 194 && rt.FogOpacityAt(8, 3) == 249,
                $"planted={planted} center={rt.FogOpacityAt(6, 5)} y6={rt.FogOpacityAt(6, 6)} left={rt.FogOpacityAt(5, 5)} (8,3)={rt.FogOpacityAt(8, 3)}");
            await Shot("03_plantern_clearing");
            rt.Step();
            await Frames(2);
            Check("real scene: second tick center 246 (refill+3, clear-6 continuous)", rt.FogOpacityAt(6, 5) == 246, $"center={rt.FogOpacityAt(6, 5)}");

            rt.BlowFogWithBlover();
            for (var i = 0; i < 60; i++) rt.Step();
            await Frames(3);
            Check("real scene after Blover interface + 60 ticks: countdown 3940, offset max 665 (fog blown open), clearing window shifted off-grid so cell refilled to 255",
                rt.FogBlownCountDown == 3940 && Near(rt.FogOffset, 665f, 0.001f) && rt.FogOpacityAt(6, 5) == 255,
                $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)}");
            await Shot("04_blover_fog_open");

            while (rt.FogBlownCountDown > 1000) rt.Step();
            await Frames(3);
            Check("real scene Blover slide-in at countdown 1000: offset=curve(age 1001)=166.58, clearing window shifted left reaches Plantern again",
                rt.FogBlownCountDown == 1000 && Near(rt.FogOffset, FogRules.UpdateFogOffset(665f, 1001, 5, false), 0.002f) && Near(rt.FogOffset, 166.58f, 0.02f) && rt.FogOpacityAt(6, 5) == 0,
                $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)}");
            await Shot("05_blover_fog_returning");

            guard = 0;
            while (rt.FogBlownCountDown > 0 && guard++ < 3000) rt.Step();
            await Frames(3);
            Check("real scene after Blover sequence: countdown 0, offset ~0, fog restored; live Plantern has cleared its 31 cells to 0",
                rt.FogBlownCountDown == 0 && rt.FogOffset < 0.02f && rt.FogOpacityAt(6, 5) == 0 && rt.FogOpacityAt(8, 3) == 0,
                $"cd={rt.FogBlownCountDown} off={Fm(rt.FogOffset)} center={rt.FogOpacityAt(6, 5)} (8,3)={rt.FogOpacityAt(8, 3)}");
            await Shot("06_fog_restored_plantern_cleared");

            // 3D acceleration switch -> fog_software.png (3 cols, (+10,+3), white tint).
            var accelBefore = MenuSettings.Acceleration3D;
            MenuSettings.Acceleration3D = false;
            await Frames(3);
            await Shot("07_software_fog");
            var swCopies = (int)typeof(LevelScene).GetField("_lastFogRightCopyCount", F)!.GetValue(scene)!;
            var swCovered = (float)typeof(LevelScene).GetField("_lastFogCoveredRightX", F)!.GetValue(scene)!;
            var swBase = 8 * 80 + rt.FogOffset - 15f + 10f;
            var swWantedCopies = _wide ? 3 : 1; // R144: wide adds one extra copy
            var swWantedCovered = FogRules.RightColumnCoveredRight(swBase, FogRules.SoftwareCelWidth, swWantedCopies);
            Check("r141 F1 software fog (189w, +10) right-edge coverage: 16:9 copies=2 covered=984; 4:3 copies=1 covered=904; both cover visibleRightLocal",
                swCopies == swWantedCopies && Near(swCovered, swWantedCovered, 0.03f) && swCovered >= visibleRightLocal - 0.01f,
                $"wide={_wide} copies={swCopies} covered={Fm(swCovered)} wanted={Fm(swWantedCovered)} visibleRightLocal={Fm(visibleRightLocal)}");
            MenuSettings.Acceleration3D = accelBefore;
            await Frames(3);
            Check("software/hardware fog texture both load from startup_slice images (fog.jpg / fog_software.png)",
                _assets?.Texture("images/fog.jpg") != null && _assets?.Texture("images/fog_software.png") != null);
            // r141 user-reported: the hardware fog .jpg is a PopCap RGB+underscore-mask pair.
            // A raw fog.jpg draw produced opaque rectangular cloud blocks with hard edges (the
            // same omission class as the earlier pool_base/pool_shading alpha bug). The composed
            // texture must have both transparent and opaque alpha from fog_.jpg.
            var maskTex = _assets?.Texture("images/fog_.jpg");
            var compTex = (Texture2D?)typeof(LevelScene).GetField("_fogHardwareComposed", F)?.GetValue(scene);
            var compImg = compTex?.GetImage();
            var alphaRangeOk = false;
            if (compImg != null)
            {
                if (compImg.IsCompressed()) compImg.Decompress();
                var data = compImg.GetData();
                var minA = 255; var maxA = 0;
                for (var i = 3; i < data.Length; i += 4) { minA = Math.Min(minA, data[i]); maxA = Math.Max(maxA, data[i]); }
                alphaRangeOk = minA < 40 && maxA > 240;
            }
            Check("r141 fog hardware uses the PopCap fog_.jpg alpha mask: composed RGBA has soft cloud alpha (not opaque tile blocks)",
                maskTex != null && compImg != null && compImg.GetWidth() == 1680 && compImg.GetHeight() == 190 && alphaRangeOk,
                $"mask={(maskTex != null)} comp={(compImg != null)} alphaRangeOk={alphaRangeOk}");
        }
        finally
        {
            LevelLoader.ClearExternalOverrides();
            if (GodotObject.IsInstanceValid(scene)) scene.QueueFree();
            await Frames(3);
        }
    }
}