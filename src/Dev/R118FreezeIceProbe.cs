
using System;
using System.Collections;
using System.Collections.Generic;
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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>r118 real-window freeze/ice audit probe. Engine.TimeScale=0, explicit rt.Step.</summary>
public partial class R118FreezeIceProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r118-probe";
    private string _tag = "r118";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R118 PASS " : "R118 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");

    private static readonly string[] Pool310 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT",
    };
    private static readonly string[] Picks = { "PEASHOOTER", "SUNFLOWER", "ICE_SHROOM", "LILY_PAD", "SQUASH", "TALL_NUT" };

    private string WriteProfile(string name, int ordinal, IReadOnlyList<string> unlocks)
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), "size=" + image.GetWidth() + "x" + image.GetHeight());
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelScene scene, long handle)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var nl = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).ToList();
        if (nl.Count == 0) return (0, null);
        return (nl[0].Handle, StateOf(rt, nl[0].Handle));
    }

    private static bool PlantIce(LevelScene scene, LevelRuntime rt, int col, int row)
    {
        var slot = Slot(rt, "ICE_SHROOM");
        if (slot < 0) return false;
        rt.BattleCards[slot].CooldownTicks = 0;
        SetFld(rt, "_battleSun", 999999);
        var beforePlants = Snap(rt).Where(s => s.IsPlant && s.IsAlive).Select(s => s.Handle).ToHashSet();
        if (!rt.TryPlant(slot, col, row)) return false;
        var st = Snap(rt).Where(s => s.IsPlant && s.IsAlive && !beforePlants.Contains(s.Handle)).Select(s => StateOf(rt, s.Handle)).FirstOrDefault();
        if (st is null) return false;
        // 3-10 is a daytime pool board: the nocturnal Ice-shroom is asleep after planting
        // (PlantSleepRules). Wake it (Coffee Bean's effect in the source) so the real
        // IceBlastComponent countdown runs in the probe.
        st.Sleeping = false;
        return true;
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static void KillZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return;
        foreach (var s in combat.SnapshotActors().ToList())
            if (s.IsZombie && s.IsAlive) combat.KillActorWithLoot(s.Handle);
    }


    // ------------------------------------------------------------------ S1 dancer/backup clip hold
    private async Task RunDancerAsync(LevelScene scene, LevelRuntime rt)
    {
        var (dh, dancer) = SpawnAt(scene, rt, "Z_09", 560f, 0);
        Check("dancer spawned", dh != 0 && dancer != null);
        var guard = 0;
        while (dancer!.State != DancerComponent.StateDancingLeft && guard++ < 3000) rt.Step();
        Check("dancer reaches DANCING_LEFT", dancer.State == DancerComponent.StateDancingLeft, "ticks=" + guard + " state=" + dancer.State);
        var (bh, backup) = SpawnAt(scene, rt, "Z_10", 480f, 4);
        Check("standalone backup in DANCING_LEFT", bh != 0 && backup != null && backup.State == BackupDancerComponent.StateDancingLeft);
        guard = 0;
        while (guard++ < 900 && NightZombieRules.DanceFrame(rt.Tick + 100, 20, 23) <= 11) rt.Step();
        var dn = ActorNode(scene, dh) as ZombieActor;
        var bn = ActorNode(scene, bh) as ZombieActor;
        var dbody = dn?.Sprite?.Body; var bbody = bn?.Sprite?.Body;
        GD.Print("R118 NOTE pre-freeze clips: dancer=" + (dbody?.CurrentAnimation?.Name ?? "<null>") + " backup=" + (bbody?.CurrentAnimation?.Name ?? "<null>") + " tick=" + rt.Tick + " frame=" + NightZombieRules.DanceFrame(rt.Tick, 20, 23));
        Check("plant ice for dancers", PlantIce(scene, rt, 0, 0));
        // r130: never pin the frozen clip to one rhythm phase. r129's fuller pool street
        // lineup consumes more shared-RNG draws before battle (and changes actor iteration
        // order), so on the detonation tick the Ice-shroom may update the troupe before its
        // normal walk/armraise clip switch. The DANCING_LEFT contract is the global 23x20
        // rhythm: anim_walk (frames 0..11) and anim_armraise (frames 12..22) are both legal.
        // The freeze contract is instead: the clip/render cursor present in the first frozen
        // snapshot must survive the entire IceTrapTicks interval (HoldBodyForIceTrap).
        guard = 0;
        while (dancer.IceTrapTicks == 0 && guard++ < 200) rt.Step();
        var dFrozenTick = rt.Tick;
        var dFrozenClip = dbody!.CurrentAnimation?.Name ?? "";
        var bFrozenClip = bbody!.CurrentAnimation?.Name ?? "";
        var dcur = dbody.Cursor; var bcur = bbody.Cursor;
        GD.Print("R118 NOTE freeze snapshot: tick=" + dFrozenTick + " dancer=" + dFrozenClip +
                 " backup=" + bFrozenClip + " cursor=" + F(dcur) + "/" + F(bcur) +
                 " phaseFrame=" + NightZombieRules.DanceFrame(dFrozenTick, 20, 23));
        Check("dancer frozen by real Ice-shroom detonation", dancer.IceTrapTicks > 0, "waitTicks=" + guard + " ice=" + dancer.IceTrapTicks);
        Check("backup frozen too", backup!.IceTrapTicks > 0, "ice=" + backup.IceTrapTicks);
        rt.Step(); // next tick: SyncVisualFrame runs with IceTrapTicks>0 -> HoldBodyForIceTrap
        var dclip = dbody.CurrentAnimation?.Name ?? "";
        var bclip = bbody.CurrentAnimation?.Name ?? "";
        GD.Print("R118 NOTE freeze hold: tick=" + dFrozenTick + "->" + rt.Tick +
                 " snapshot=" + dFrozenClip + "/" + bFrozenClip + " held=" + dclip + "/" + bclip +
                 " cursor=" + F(dcur) + "/" + F(bcur) + " nowCursor=" + F(dbody.Cursor) + "/" + F(bbody.Cursor));
        bool dLegal = dFrozenClip is "anim_walk" or "anim_armraise";
        bool bLegal = bFrozenClip is "anim_walk" or "anim_armraise";
        Check("dancer frozen clip equals pre-hold snapshot", dclip == dFrozenClip && dLegal && Math.Abs(dbody.Cursor - dcur) < 1e-6,
            "snapshot=" + dFrozenClip + " held=" + dclip + " tick=" + dFrozenTick + " cursor=" + F(dcur) + " now=" + F(dbody.Cursor));
        Check("backup frozen clip equals pre-hold snapshot", bclip == bFrozenClip && bLegal && Math.Abs(bbody.Cursor - bcur) < 1e-6,
            "snapshot=" + bFrozenClip + " held=" + bclip + " tick=" + dFrozenTick + " cursor=" + F(bcur) + " now=" + F(bbody.Cursor));
        Check("dancer AutoAdvance false while frozen", !dbody.AutoAdvance);
        Check("backup AutoAdvance false while frozen", !bbody.AutoAdvance);
        var dx0 = dancer.X; var dtimer0 = dancer.StateTimer;
        for (var i = 0; i < 40; i++) rt.Step();
        Check("dancer frozen 40 ticks: clip unchanged across dance-frame boundary",
            (dbody.CurrentAnimation?.Name ?? "") == dclip && dclip == dFrozenClip,
            "snapshotTick=" + dFrozenTick + " frame=" + NightZombieRules.DanceFrame(rt.Tick, 20, 23) +
            " clip=" + dbody.CurrentAnimation?.Name + " was=" + dclip);
        Check("backup frozen 40 ticks: clip unchanged", (bbody.CurrentAnimation?.Name ?? "") == bclip && bclip == bFrozenClip);
        Check("dancer cursor unchanged over 40 frozen ticks", Math.Abs(dbody.Cursor - dcur) < 1e-6, F(dbody.Cursor) + " vs " + F(dcur));
        Check("backup cursor unchanged over 40 frozen ticks", Math.Abs(bbody.Cursor - bcur) < 1e-6, F(bbody.Cursor) + " vs " + F(bcur));
        Check("dancer StateTimer unchanged while frozen", dancer.StateTimer == dtimer0);
        Check("dancer X unchanged while frozen", Math.Abs(dancer.X - dx0) < 1e-6);
        for (var i = 0; i < 10; i++) { dbody._Process(0.05); bbody._Process(0.05); }
        Check("dancer cursor holds against 10x render _Process(0.05)", Math.Abs(dbody.Cursor - dcur) < 1e-6, F(dbody.Cursor));
        Check("backup cursor holds against 10x render _Process(0.05)", Math.Abs(bbody.Cursor - bcur) < 1e-6, F(bbody.Cursor));
        await Shot("dancer_frozen");
        guard = 0;
        while (dancer.IceTrapTicks > 0 && guard++ < 900) rt.Step();
        Check("dancer thaw at IceTrapTicks==0", dancer.IceTrapTicks == 0, "thawAfter=" + guard);
        Check("dancer thaw tick: ice overlay hidden", dn!.IceOverlayVisible == false);
        Check("dancer thaw tick: IceTrapReleased recorded", rt.ActorEvents.Any(e => e.Kind == "IceTrapReleased" && e.ActorId == (int)dh));
        await Shot("dancer_thaw");
        for (var i = 0; i < 3; i++) rt.Step();
        Check("dancer resumes after thaw (clip/cursor/auto)",
            (dbody.CurrentAnimation?.Name ?? "") != dclip || Math.Abs(dbody.Cursor - dcur) > 1e-6 || dbody.AutoAdvance,
            "clip=" + dbody.CurrentAnimation?.Name + " auto=" + dbody.AutoAdvance + " cursor=" + F(dbody.Cursor));
        // leave S1 actors for S2 to clean up
    }

    private static readonly string[] All14 =
    {
        "Z_01", "Z_02", "Z_03", "Z_04", "Z_05", "Z_06", "Z_07", "Z_08", "Z_09", "Z_10", "Z_12", "Z_13", "Z_14", "Z_15",
    };

    // ------------------------------------------------------------------ S2 all 14 freeze/thaw
    private async Task RunAll14Async(LevelScene scene, LevelRuntime rt)
    {
        KillZombies(rt);
        for (var i = 0; i < 60; i++) rt.Step();
        // Snorkel / Dolphin Rider: drive to their in-pool states with real components.
        var (sh, snorkel) = SpawnAt(scene, rt, "Z_12", 735f, 2);
        var (fh, dolphin) = SpawnAt(scene, rt, "Z_15", 735f, 3);
        var guard = 0;
        while ((snorkel!.SnorkelPhase != SnorkelPhase.WalkingInPool || dolphin!.DolphinPhase != DolphinRiderPhase.Riding) && guard++ < 1200) rt.Step();
        Check("snorkel in pool WalkingInPool", snorkel.SnorkelPhase == SnorkelPhase.WalkingInPool && snorkel.InPool, "guard=" + guard + " x=" + F(snorkel.X));
        Check("dolphin riding in pool", dolphin.DolphinPhase == DolphinRiderPhase.Riding && dolphin.InPool, "x=" + F(dolphin.X));

        var tracked = new List<(string Id, long Handle, ActorInstance State)>
        {
            ("Z_12", sh, snorkel), ("Z_15", fh, dolphin),
        };
        var placements = new (string Id, float X, int Row)[]
        {
            ("Z_02", 520f, 0), ("Z_03", 590f, 0), ("Z_05", 660f, 0),
            ("Z_06", 520f, 1), ("Z_07", 590f, 1), ("Z_08", 660f, 1),
            ("Z_01", 500f, 2), ("Z_04", 570f, 2), ("Z_09", 640f, 2),
            ("Z_10", 500f, 3), ("Z_13", 620f, 4), ("Z_14", 760f, 5),
        };
        // Z_14 must slide on an ice trail (the source only spawns a bobsled team when
        // Board::CanAddBobSled; without mIceTimer/mIceMinX it takes TakeDamage(6,8) every tick
        // past the ice end and crashes). Lay the row-5 trail like a Zamboni would.
        rt.ExtendIceTrail(5, 0f);
        var hand = 0;
        foreach (var pl in placements)
        {
            var (h, st) = SpawnAt(scene, rt, pl.Id, pl.X, pl.Row);
            if (h != 0 && st != null) tracked.Add((pl.Id, h, st));
            else Check("spawn " + pl.Id, false);
        }
        Check("all 14 zombie types spawned", tracked.Count == 14, "count=" + tracked.Count);
        Check("plant ice for all14", PlantIce(scene, rt, 0, 0));
        guard = 0;
        while (rt.IceTrapCounter == 0 && guard++ < 200) rt.Step();
        Check("board IceTrapCounter armed by IceZombies", rt.IceTrapCounter > 0, "counter=" + rt.IceTrapCounter + " wait=" + guard);
        var poolAtDet = rt.PoolEffectCounter;

        var expectedInPool = new HashSet<string> { "Z_12", "Z_15", "Z_01", "Z_04" };
        foreach (var t in tracked)
        {
            var z = t.State;
            if (t.Id is "Z_13" or "Z_14")
            {
                Check(t.Id + " not frozen and not chilled (source CanBeChilled false)", z.IceTrapTicks == 0 && z.ChilledTicks == 0,
                    "ice=" + z.IceTrapTicks + " chill=" + z.ChilledTicks);
                continue;
            }
            Check(t.Id + " frozen by Ice-shroom", z.IceTrapTicks > 0, "ice=" + z.IceTrapTicks);
            if (expectedInPool.Contains(t.Id))
                Check(t.Id + " in-pool HitIceTrap = 300", z.IceTrapTicks == 300, "ice=" + z.IceTrapTicks + " inPool=" + z.InPool);
            else
                Check(t.Id + " fresh out-of-pool 400..599", z.IceTrapTicks is >= 400 and <= 599, "ice=" + z.IceTrapTicks);
            Check(t.Id + " chilled 2000", z.ChilledTicks == 2000, "chill=" + z.ChilledTicks);
        }
        // team followers: all Z_14 members never chilled/frozen while sled exists
        var team = Snap(rt).Where(s => s.IsZombie && s.ActorId == "Z_14" && s.IsAlive).ToList();
        foreach (var m in team)
        {
            var st = StateOf(rt, m.Handle);
            Check("Z_14 team member handle=" + m.Handle + " no ice/chill", st != null && st.IceTrapTicks == 0 && st.ChilledTicks == 0);
        }
        Check("Z_14 team has leader + 3 followers", team.Count == 4, "count=" + team.Count);
        rt.Step(); // next tick: overlay/auto-advance state reflects the freeze (SyncVisualFrame after Step)

        // snapshot frozen cursors
        var frozen = tracked.Where(t => t.State.IceTrapTicks > 0).ToDictionary(t => t.Id, t => t.State);
        var x0 = frozen.ToDictionary(kv => kv.Key, kv => kv.Value.X);
        var local0 = frozen.ToDictionary(kv => kv.Key, kv => kv.Value.WalkLocalFrame);
        var timer0 = frozen.ToDictionary(kv => kv.Key, kv => kv.Value.StateTimer);
        var age0 = tracked.ToDictionary(t => t.Id, t => t.State.AgeTicks);
        var snorkelAnim0 = snorkel.SnorkelAnimTime; var dolphinAnim0 = dolphin.DolphinAnimTime;

        foreach (var t in tracked)
        {
            var node = ActorNode(scene, t.Handle) as ZombieActor;
            var visible = node?.IceOverlayVisible == true;
            var shouldShow = t.State.IceTrapTicks > 0 && !expectedInPool.Contains(t.Id);
            Check(t.Id + " ice overlay visible == frozen && !mInPool", visible == shouldShow, "visible=" + visible + " should=" + shouldShow);
        }
        // back/front texture: GOTY DrawIceTrap back=IMAGE_ICETRAP2, front=IMAGE_ICETRAP
        var z2node = ActorNode(scene, tracked.First(t => t.Id == "Z_02").Handle) as ZombieActor;
        if (z2node != null)
        {
            var back = Fld<Sprite2D?>(z2node, "_iceBack"); var front = Fld<Sprite2D?>(z2node, "_iceFront");
            var backExpected = LimbParticleTextures.Load("images/icetrap2.png");
            var frontExpected = LimbParticleTextures.Load("images/icetrap.png");
            Check("ice back texture is icetrap2 (thin edge)", ReferenceEquals(back?.Texture, backExpected), "path=" + (back?.Texture?.ResourcePath ?? "") + " same=" + ReferenceEquals(back?.Texture, backExpected));
            Check("ice front texture is icetrap (ice block)", ReferenceEquals(front?.Texture, frontExpected), "path=" + (front?.Texture?.ResourcePath ?? "") + " same=" + ReferenceEquals(front?.Texture, frontExpected));
        }
        var pw0 = rt.PoolEffectCounter;
        var ice0 = frozen.ToDictionary(kv => kv.Key, kv => kv.Value.IceTrapTicks);
        var movingX0 = tracked.Where(t => t.Id is "Z_13" or "Z_14").ToDictionary(t => t.Id, t => t.State.X);
        await Shot("all14_frozen");
        for (var i = 0; i < 50; i++) rt.Step();
        Check("pool water animation counter frozen while IceTrapCounter>0", rt.PoolEffectCounter == pw0, "pool=" + rt.PoolEffectCounter + " was " + pw0);
        foreach (var id in frozen.Keys)
        {
            var z = frozen[id];
            Check(id + " X held over 50 frozen ticks", Math.Abs(z.X - x0[id]) < 1e-6, F(z.X) + " vs " + F(x0[id]));
            Check(id + " WalkLocalFrame held over 50 frozen ticks", Math.Abs(z.WalkLocalFrame - local0[id]) < 1e-6, F(z.WalkLocalFrame));
            Check(id + " StateTimer held over 50 frozen ticks", z.StateTimer == timer0[id], z.StateTimer + " vs " + timer0[id]);
            Check(id + " IceTrapTicks decremented exactly 50", z.IceTrapTicks == ice0[id] - 50, z.IceTrapTicks + " was " + ice0[id]);
        }
        Check("snorkel anim cursor held", snorkel.SnorkelAnimTime == snorkelAnim0);
        Check("dolphin anim cursor held", dolphin.DolphinAnimTime == dolphinAnim0);
        // Z_13 / Z_14 kept moving: their X changed after 50 ticks
        foreach (var t in tracked.Where(t => t.Id is "Z_13" or "Z_14"))
            Check(t.Id + " kept moving while others frozen", Math.Abs(t.State.X - movingX0[t.Id]) > 0.01f,
                F(t.State.X - movingX0[t.Id]) + " state=" + t.State.BobsledState + " pc=" + t.State.BobsledPhaseCounter + " speed=" + F(t.State.Speed) + " phase=" + t.State.Phase + " team=" + t.State.IsBobsledTeamWithSled + " ice=" + t.State.IceTrapTicks);
        foreach (var t in tracked)
            Check(t.Id + " AgeTicks advanced 50", t.State.AgeTicks == age0[t.Id] + 50, "age=" + t.State.AgeTicks);

        // thaw loop: per-tick state
        var thawedAt = new Dictionary<string, int>();
        var prevX = frozen.ToDictionary(kv => kv.Key, kv => kv.Value.X);
        for (var i = 0; i < 900 && thawedAt.Count < frozen.Count; i++)
        {
            rt.Step();
            foreach (var id in frozen.Keys)
            {
                if (thawedAt.ContainsKey(id)) continue;
                var z = frozen[id];
                if (z.IceTrapTicks == 0)
                {
                    thawedAt[id] = rt.Tick;
                    var node = ActorNode(scene, z.Handle) as ZombieActor;
                    Check(id + " thaw tick overlay hidden", node?.IceOverlayVisible == false);
                    Check(id + " resumed on thaw tick (walk moved or gait cursor advanced)",
                        Math.Abs(z.X - prevX[id]) > 1e-6 || Math.Abs(z.WalkLocalFrame - local0[id]) > 1e-6 ||
                        (z.Definition.BackupDancer is not null && z.WalkBlocked),
                        "dX=" + F(z.X - prevX[id]) + " local=" + F(z.WalkLocalFrame) + " was " + F(local0[id]));
                    Check(id + " IceTrapReleased event on thaw", rt.ActorEvents.Any(e => e.Kind == "IceTrapReleased" && e.ActorId == (int)z.Handle));
                }
                else prevX[id] = z.X;
            }
        }
        Check("all frozen zombies eventually thawed", thawedAt.Count == frozen.Count, "thawed=" + thawedAt.Count + " of " + frozen.Count);
        GD.Print("R118 THAW ticks " + string.Join(",", thawedAt.OrderBy(kv => kv.Value).Select(kv => kv.Key + "@" + kv.Value)));
        await Shot("all14_thawed");
        for (var i = 0; i < 3; i++) rt.Step();
        Check("pool water animation resumes after IceTrapCounter==0", rt.PoolEffectCounter > pw0, "pool=" + rt.PoolEffectCounter);
        Check("board IceTrapCounter reached 0", rt.IceTrapCounter == 0);
    }

    // ------------------------------------------------------------------ S3 frozen pool edge gate
    private async Task RunPoolEdgeAsync(LevelScene scene, LevelRuntime rt)
    {
        KillZombies(rt);
        for (var i = 0; i < 120; i++) rt.Step();
        var whileClearing = 0;
        while (rt.IceTrapCounter > 0 && whileClearing++ < 500) rt.Step();
        var (h, z) = SpawnAt(scene, rt, "Z_01", 690f, 2);
        Check("pool edge Z_01 spawned at x=690 row2 (land side of pool)", h != 0 && z != null);
        rt.RequestBoardIceTrap(300);
        var pool0 = rt.PoolEffectCounter;
        var guard = 0;
        while (z!.IceTrapTicks == 0 && guard++ < 300) rt.Step();
        Check("zombie reaching frozen water edge gets board IceTrap countdown", z.IceTrapTicks > 0, "ice=" + z.IceTrapTicks + " board=" + rt.IceTrapCounter + " wait=" + guard + " x=" + F(z.X));
        Check("gate froze it before entering pool (mInPool false, x<680)", !z.InPool && z.X < 680f, "x=" + F(z.X) + " inPool=" + z.InPool);
        Check("gate countdown equals board countdown at that tick", Math.Abs(z.IceTrapTicks - rt.IceTrapCounter) <= 1, z.IceTrapTicks + " vs " + rt.IceTrapCounter);
        Check("gate chilled 2000", z.ChilledTicks == 2000, "chill=" + z.ChilledTicks);
        var node = ActorNode(scene, h) as ZombieActor;
        Check("gate-frozen zombie shows ice overlay (not mInPool yet)", node?.IceOverlayVisible == true);
        await Shot("pool_edge_frozen");
        for (var i = 0; i < 30; i++) rt.Step();
        Check("gate zombie frozen in place", Math.Abs(z.X - 0) >= 0 && z.IceTrapTicks > 0);
        var xf = z.X;
        for (var i = 0; i < 20; i++) rt.Step();
        Check("gate zombie X held", Math.Abs(z.X - xf) < 1e-6);
        Check("pool water counter held while board ice active", rt.PoolEffectCounter == pool0, "pool=" + rt.PoolEffectCounter + " was " + pool0);
        while ((z.IceTrapTicks > 0 || rt.IceTrapCounter > 0) && guard++ < 800) rt.Step();
        Check("gate zombie thawed when board ice expires", z.IceTrapTicks == 0 && rt.IceTrapCounter == 0, "ice=" + z.IceTrapTicks + " board=" + rt.IceTrapCounter);
        for (var i = 0; i < 4; i++) rt.Step();
        Check("after thaw it enters pool membership and walks on", z.InPool && z.X < 680f, "inPool=" + z.InPool + " x=" + F(z.X));
        Check("pool water animation resumed", rt.PoolEffectCounter > pool0);
    }

    // ------------------------------------------------------------------ S4 ice cancels coral / pool rise
    private async Task RunCoralAsync(LevelScene scene, LevelRuntime rt)
    {
        KillZombies(rt);
        for (var i = 0; i < 140; i++) rt.Step();
        var g = 0; while (rt.IceTrapCounter > 0 && g++ < 500) rt.Step();
        var baseTotal = rt.PoolRiseSpawnedTotal;
        Check("3-10 poolRise data: count 3", rt.Plan.PoolRiseCount == 3, "count=" + rt.Plan.PoolRiseCount);
        Check("3-10 poolRise candidates NORMAL/CONE/PAIL weights 4000/4000/3000",
            rt.Plan.PoolRiseZombies.Count == 3 && rt.Plan.PoolRiseZombies[0].Weight == 4000 &&
            rt.Plan.PoolRiseZombies[1].Weight == 4000 && rt.Plan.PoolRiseZombies[2].Weight == 3000);
        // (a) the real final-wave countdown path (mRiseFromGraveCounter 200 -> 0 -> SpawnZombiesFromGraves -> pool pass)
        SetFld(rt, "_riseFromGraveCounter", 6);
        for (var i = 0; i < 20 && rt.PoolRiseSpawnedTotal <= baseTotal; i++) rt.Step();
        Check("final-wave rise counter 0 triggers 3 pool risers (3-10)", rt.PoolRiseSpawnedTotal == baseTotal + 3,
            "total=" + rt.PoolRiseSpawnedTotal + " was " + baseTotal);
        var handles = rt.PoolRiseSpawnedHandles.Skip(baseTotal).ToList();
        foreach (var hh in handles)
        {
            var s = StateOf(rt, hh)!;
            var col = (int)MathF.Round((s.X + 25f - 40f) / 80f);
            Check("pool riser handle=" + hh + " pool state (GraveRising, InPool, alt -150, timer 50, col 5..8, row 2..3)",
                s.GraveRising && s.InPool && Math.Abs(s.Altitude + 150f) < 0.01f && s.StateTimer == 50 &&
                col >= 5 && col <= 8 && (s.Row == 2 || s.Row == 3) && s.ActorId.Value is "Z_01" or "Z_02" or "Z_03",
                "id=" + s.ActorId + " col=" + col + " row=" + s.Row + " x=" + F(s.X) + " alt=" + F(s.Altitude) + " timer=" + s.StateTimer);
        }
        await Shot("coral_spawned");
        rt.Step();
        var first = StateOf(rt, handles[0])!;
        Check("pool rise altitude after 1 tick = PoolAltitudeForCounter(49)", Math.Abs(first.Altitude - GraveRiseRules.PoolAltitudeForCounter(49)) < 0.01f, F(first.Altitude));
        for (var i = 0; i < 49; i++) rt.Step();
        var risen = handles.Select(hh => StateOf(rt, hh)!).ToList();
        Check("pool risers complete at 50 ticks: altitude -40, not rising, InPool", risen.All(s => Math.Abs(s.Altitude + 40f) < 0.01f && !s.GraveRising && s.InPool),
            string.Join(";", risen.Select(s => F(s.Altitude) + "/" + s.GraveRising + "/" + s.InPool)));
        await Shot("coral_risen");
        var xs = risen.Select(s => s.X).ToList();
        for (var i = 0; i < 10; i++) rt.Step();
        Check("pool risers walk after rising", risen.Where((s, i) => s.X < xs[i] - 0.01f).Count() == risen.Count);

        // (b) the ice cancel: freeze the pool during the 200-tick rise countdown.
        KillZombies(rt);
        for (var i = 0; i < 140; i++) rt.Step();
        g = 0; while (rt.IceTrapCounter > 0 && g++ < 500) rt.Step();
        var before = rt.PoolRiseSpawnedTotal;
        SetFld(rt, "_riseFromGraveCounter", 250);
        Check("plant ice for coral cancel", PlantIce(scene, rt, 0, 0));
        g = 0; while (rt.IceTrapCounter == 0 && g++ < 200) rt.Step();
        Check("ice armed before rise countdown reaches 0", rt.IceTrapCounter > 0, "board=" + rt.IceTrapCounter);
        g = 0;
        while (!rt.PoolRiseCancelledByIce && g++ < 400) rt.Step();
        Check("frozen pool cancels final-wave pool risers (ice cancels coral)", rt.PoolRiseCancelledByIce, "after=" + g + " board=" + rt.IceTrapCounter + " riseCounter=" + rt.FinalWaveGraveRiseCountdown);
        Check("cancelled pass spawned 0 zombies", rt.PoolRiseSpawnedTotal == before, "total=" + rt.PoolRiseSpawnedTotal + " was " + before);
        Check("cancel happened while board ice still active", rt.IceTrapCounter > 0, "board=" + rt.IceTrapCounter);
        await Shot("coral_cancelled");
        for (var i = 0; i < 400; i++) rt.Step();
        Check("no delayed pool risers after the ice expires", rt.PoolRiseSpawnedTotal == before, "total=" + rt.PoolRiseSpawnedTotal);
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_" + _tag, 30, Pool310));
            var (scene, rt) = await BootAsync("3-10");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 200000) rt.Step();
            if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, Picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000) rt.Step();
            Check("3-10 battle reached", rt.Phase == LevelPhase.Battle, "tick=" + rt.Tick + " cards=" + rt.BattleCards.Count);
            FreezeWaves(rt);
            SetFld(rt, "_battleSun", 999999);
            await RunDancerAsync(scene, rt);
            await RunAll14Async(scene, rt);
            await RunPoolEdgeAsync(scene, rt);
            await RunCoralAsync(scene, rt);
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.GetType().Name + ": " + ex.Message + " | " + (ex.StackTrace?.Split('\n').FirstOrDefault() ?? ""));
            GD.PrintErr("R118 EXCEPTION " + ex);
        }
        finally
        {
            GD.Print("R118 SUMMARY pass=" + _passed + " fail=" + _failed);
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}