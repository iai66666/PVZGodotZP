using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Dev;

/// <summary>
/// r42 zombie visual-root acceptance probe (real Actor/LevelRuntime/bridge, no level-id branches).
/// Source: Zombie::UpdateReanim (FUN_0052C310) draws the body reanim overlay at
/// (mPosX+15, mPosY-8); logical State.X/Y and all hit rectangles stay at raw mPos.
/// Asserts: all 33 zombie definitions; Sprite=(15,-8) for every zombie reanim; ground shadow
/// world top-left = state+(23,92) = (543,132) for state (520,40); real street preview Actors
/// from LevelRuntime; real 1-1 preview spawn path; plants unchanged; moving shadow follows;
/// projectile hit uses raw mPos+36 not Sprite global; limb/armor/ash presentation follows root.
/// Run (windowed 800x600 for screenshots):
///   Godot_v4.8..._console.exe --path . --resolution 800x600 --fixed-fps 60 --
///     --scene=res://src/Dev/ZombieVisualRootR42Probe.tscn --r42-out=D:\...\shots --mute
/// </summary>
public partial class ZombieVisualRootR42Probe : Node2D
{
    private string _outDir = "work/zroot-r42/shots";
    private int _checks;
    private int _failures;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r42-out=", StringComparison.Ordinal))
                _outDir = raw["--r42-out=".Length..];
        }
        Directory.CreateDirectory(_outDir);
        GD.Print($"R42 probe out={_outDir}");
        _ = RunAsync();
    }

    private async Task NextFrame(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string label, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R42 " + (ok ? "PASS " : "FAIL ") + label + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture().GetImage();
        var path = Path.Combine(_outDir, name);
        var err = img.SavePng(path);
        Check($"real screenshot {name} 800x600 saved", err == Error.Ok && img.GetWidth() == 800 && img.GetHeight() == 600,
            $"path={path} size={img.GetWidth()}x{img.GetHeight()} err={err}");
    }

    private async Task RunAsync()
    {
        try
        {
            var assets = new LevelAssets();
            var catalog = ActorCatalog.LoadEmbedded();
            var data = GameDataLoader.LoadEmbedded();
            CheckDataContract(catalog);
            await CheckDirectActorRoots(assets, catalog);
            await CheckStreetPreviewRuntime(assets, data);
            await CheckBattleRootAndProjectile(assets, data);
            await CheckLimbArmorParticles(assets, data);
            await CheckAshCorpse(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R42 EXCEPTION " + ex);
        }
        GD.Print($"R42 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void CheckDataContract(ActorCatalog catalog)
    {
        var zombies = catalog.Zombies;
        Check("catalog has 33 zombies", zombies.Count == 33, $"count={zombies.Count}");
        Check("all 33 zombie definitions carry visualRootOffset (15,-8) with source evidence",
            zombies.All(z => z.VisualRootOffset is { } r && r.X == 15f && r.Y == -8f && !string.IsNullOrWhiteSpace(r.Evidence)),
            string.Join(",", zombies.Where(z => z.VisualRootOffset is null).Select(z => z.Id)));
        Check("all 49 plants carry no visualRootOffset and their reanim-local offsets remain untouched",
            catalog.Plants.All(p => p.VisualRootOffset is null && p.VisualRootOffsetX == 0f && p.VisualRootOffsetY == 0f));
        var z01 = zombies.Single(z => z.Id == "Z_01");
        Check("Z_01 actor-local shadow data stays (8,100); world resolves to state+(23,92)",
            z01.Shadow is { OffsetX: 8f, OffsetY: 100f } && z01.GroundShadowWorldX(520f) == 543f && z01.GroundShadowWorldY(40f) == 132f,
            $"shadow=({z01.Shadow?.OffsetX},{z01.Shadow?.OffsetY}) world=({z01.GroundShadowWorldX(520f)},{z01.GroundShadowWorldY(40f)})");
        var z05 = zombies.Single(z => z.Id == "Z_05");
        Check("Z_05 special shadow data stays (21,111); world resolves to state+(36,103)",
            z05.Shadow is { OffsetX: 21f, OffsetY: 111f } && z05.GroundShadowWorldX(520f) == 556f && z05.GroundShadowWorldY(40f) == 143f,
            $"shadow=({z05.Shadow?.OffsetX},{z05.Shadow?.OffsetY}) world=({z05.GroundShadowWorldX(520f)},{z05.GroundShadowWorldY(40f)})");
    }

    private async Task CheckDirectActorRoots(LevelAssets assets, ActorCatalog catalog)
    {
        var container = new Node2D { Name = "R42DirectRoots" };
        AddChild(container);
        var visualZombies = catalog.Zombies.Where(z => z.Reanim is not null).ToList();
        Check("10 zombie definitions carry a body reanim (all spawn through Actor.Spawn)", visualZombies.Count == 10,
            string.Join(",", visualZombies.Select(z => z.Id)));
        foreach (var def in visualZombies)
        {
            var actor = Actor.Spawn(ActorId.Parse(def.Id), catalog, assets.ReanimLibrary!, 520f, 40f, 0,
                aiEnabled: false, isPreview: true, host: null, parent: container);
            await NextFrame();
            var sprite = actor.Sprite;
            var ok = actor.State.X == 520f && actor.State.Y == 40f &&
                     actor.Position == new Vector2(520f, 40f) &&
                     sprite is not null && sprite.Position == new Vector2(15f, -8f) &&
                     sprite.GlobalPosition == new Vector2(535f, 32f) &&
                     sprite.Scale == Vector2.One && sprite.Visible;
            Check($"{def.Id} Actor.Spawn preview: logical root state(520,40), Sprite(15,-8) -> global(535,32) scale1", ok,
                $"state=({actor.State.X},{actor.State.Y}) actorPos={actor.Position} spritePos={sprite?.Position} spriteGlobal={sprite?.GlobalPosition}");
            if (def.Id == "Z_04")
            {
                Check("Z_04 flag companion is attached under the shifted Sprite (global = sprite global)",
                    sprite?.Companion is { Visible: true } c && c.GlobalPosition.DistanceTo(sprite.GlobalPosition) < 0.01f,
                    $"companion={sprite?.Companion?.GlobalPosition} sprite={sprite?.GlobalPosition}");
            }
            Check($"{def.Id} ground-layer zombie has no duplicate ActorShadow child inside Sprite",
                sprite?.GetNodeOrNull<ActorShadow>("Shadow") is null);
            actor.QueueFree();
            await NextFrame();
        }

        var pea = Actor.Spawn(ActorId.Parse("P_01"), catalog, assets.ReanimLibrary!, 520f, 40f, 0,
            aiEnabled: false, isPreview: true, host: null, parent: container);
        await NextFrame();
        Check("P_01 plant is untouched: Actor root=state, Sprite=(0,0) -> global(520,40)",
            pea.Position == new Vector2(520f, 40f) && pea.Sprite is not null &&
            pea.Sprite.Position == Vector2.Zero && pea.Sprite.GlobalPosition == new Vector2(520f, 40f),
            $"spritePos={pea.Sprite?.Position} spriteGlobal={pea.Sprite?.GlobalPosition}");
        pea.QueueFree();
        await NextFrame();

        var mine = Actor.Spawn(ActorId.Parse("P_05"), catalog, assets.ReanimLibrary!, 520f, 40f, 0,
            aiEnabled: false, isPreview: true, host: null, parent: container);
        await NextFrame();
        var mineShadow = mine.Sprite?.GetNodeOrNull<ActorShadow>("Shadow");
        Check("P_05 plant is untouched: Sprite=(12,12) scale(.8,.8), ActorShadow global=State+(-3,54)",
            mine.Sprite is not null && mine.Sprite.Position == new Vector2(12f, 12f) &&
            mine.Sprite.Scale == new Vector2(0.8f, 0.8f) &&
            mineShadow is not null && mineShadow.GlobalPosition.DistanceTo(new Vector2(517f, 94f)) < 0.05f,
            $"spritePos={mine.Sprite?.Position} scale={mine.Sprite?.Scale} shadowGlobal={mineShadow?.GlobalPosition}");
        mine.QueueFree();
        await NextFrame();
        container.QueueFree();
        await NextFrame();
    }

    private async Task CheckStreetPreviewRuntime(LevelAssets assets, GameData data)
    {
        var def = data.GetLevelDefinition(1);
        var plan = LevelInterpreter.Interpret(def, data);
        var container = new Node2D { Name = "R42StreetPreview" };
        AddChild(container);
        var bg = new ColorRect { Color = new Color(0.23f, 0.50f, 0.24f), Position = Vector2.Zero, Size = new Vector2(1600f, 800f), ZIndex = -100 };
        container.AddChild(bg);
        var layer = new Node2D { Name = "StreetPreviewLayer", ZIndex = 10 };
        container.AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var profile = new SeedChooserProfile
        {
            Level = 1,
            Unlocks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" },
        };
        var rt = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: 0x42u,
            playerName: "R42", deferStartupAudio: true, chooserProfile: profile,
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        await NextFrame(2);
        var actors = layer.GetChildren().OfType<ZombieActor>().Where(a => a.State.IsPreview && a.State.IsAlive).ToList();
        Check("real street preview: LevelRuntime constructor SpawnPreviewActors creates preview ZombieActors through the bridge",
            rt.PreviewSpawned && actors.Count == rt.PreviewHandles.Count && actors.Count > 0,
            $"previewSpawned={rt.PreviewSpawned} actors={actors.Count} handles={rt.PreviewHandles.Count} slots={rt.StreetSlots.Count}");
        var gsl = container.GetChildren().OfType<GroundShadowLayer>().FirstOrDefault();
        var shadowItems = gsl?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var allOk = actors.Count > 0;
        var details = new List<string>();
        foreach (var actor in actors)
        {
            var s = actor.State;
            var hasSlot = rt.StreetSlots.Any(slot => MathF.Abs(slot.X - s.X) < 0.01f && MathF.Abs(slot.Y - s.Y) < 0.01f);
            var ok = hasSlot && actor.Position == new Vector2(s.X, s.Y) &&
                     actor.Sprite is not null && actor.Sprite.Position == new Vector2(15f, -8f) &&
                     actor.Sprite.GlobalPosition == new Vector2(s.X + 15f, s.Y - 8f);
            var shadowOk = shadowItems.Any(item => item.Kind == GroundShadowKind.Zombie &&
                MathF.Abs(item.X - (s.X + 23f)) < 0.01f && MathF.Abs(item.Y - (s.Y + 92f)) < 0.01f);
            allOk &= ok && shadowOk;
            details.Add($"state=({s.X:F0},{s.Y:F0}) spriteGlobal=({actor.Sprite?.GlobalPosition.X:F0},{actor.Sprite?.GlobalPosition.Y:F0}) slot={hasSlot} shadow={shadowOk}");
        }
        Check("street previews use raw slot = State (mPos); Sprite global=slot+(15,-8); shadow=slot+(23,92)",
            allOk, string.Join(" | ", details.Take(5)));

        // Real screenshot of the street preview at the original chooser-equivalent camera 380.
        container.Position = new Vector2(-380f, 0f);
        if (actors.Count > 0)
        {
            var first = actors.OrderBy(a => a.State.X).First();
            var overlay = new R42MarkerOverlay
            {
                ZIndex = 1000,
                StatePos = new Vector2(first.State.X, first.State.Y),
                VisualRoot = new Vector2(first.State.X + 15f, first.State.Y - 8f),
                ShadowRect = new Rect2(first.State.X + 23f, first.State.Y + 92f, 86f, 36f),
                HitRect = new Rect2(first.State.X + 36f, first.State.Y, 42f, 115f),
            };
            container.AddChild(overlay);
            overlay.QueueRedraw();
        }
        await NextFrame(2);
        await Shot("r42_street_preview_camera380.png");
        rt.Bridge.Clear();
        container.QueueFree();
        await NextFrame(2);
    }

    private static LevelDefinition Synthetic(string seedId, int sun = 500)
    {
        return new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r42-synthetic-" + seedId.ToLowerInvariant(),
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = sun,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { seedId } },
            AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script",
                Count = 1,
                FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
        };
    }

    private async Task<(LevelRuntime Runtime, Node2D Container, Node2D Layer)> MakeBattleRuntime(
        LevelAssets assets, GameData data, string name, uint seed)
    {
        var def = Synthetic("PEASHOOTER");
        var plan = LevelInterpreter.Interpret(def, data);
        var container = new Node2D { Name = "R42Container_" + name };
        AddChild(container);
        var bg = new ColorRect
        {
            Color = new Color(0.23f, 0.50f, 0.24f), Position = Vector2.Zero,
            Size = new Vector2(800f, 600f), ZIndex = -100,
        };
        container.AddChild(bg);
        var layer = new Node2D { Name = "R42Layer_" + name, ZIndex = 10 };
        container.AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var profile = new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } };
        var rt = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed,
            playerName: "R42", deferStartupAudio: true, chooserProfile: profile,
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (rt.Phase == LevelPhase.Chooser)
            rt.ConfirmChooser(new[] { "PEASHOOTER" });
        for (var guard = 0; guard < 200 && rt.Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant; guard++)
            rt.Step();
        await NextFrame(2);
        return (rt, container, layer);
    }

    private async Task CheckBattleRootAndProjectile(LevelAssets assets, GameData data)
    {
        var (rt, container, layer) = await MakeBattleRuntime(assets, data, "battle", 0x42A1u);
        Check("synthetic runtime reaches Battle", rt.Phase == LevelPhase.Battle, rt.Phase.ToString());
        var spawned = rt.SpawnZombieAtForTest("Z_01", 520f, 0);
        await NextFrame(2);
        var za = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsAlive);
        if (za?.Sprite is null)
        {
            Check("battle Z_01 actor bound", false, "missing ZombieActor/Sprite");
            container.QueueFree();
            await NextFrame();
            return;
        }
        var st = za.State;
        GD.Print($"R42 BATTLE spawned={spawned} state=({st.X:F1},{st.Y:F1}) actorPos=({za.Position.X:F1},{za.Position.Y:F1}) " +
                 $"spritePos=({za.Sprite.Position.X:F1},{za.Sprite.Position.Y:F1}) spriteGlobal=({za.Sprite.GlobalPosition.X:F1},{za.Sprite.GlobalPosition.Y:F1}) " +
                 $"spriteScale=({za.Sprite.Scale.X:F2},{za.Sprite.Scale.Y:F2}) anim={za.Sprite.Body?.CurrentAnimation?.Name}");
        Check("battle Z_01 state=(520,40), actor node root=(520,40), Sprite local=(15,-8) -> global=(535,32), scale1, visible",
            spawned && st.X == 520f && st.Y == 40f && za.Position == new Vector2(520f, 40f) &&
            za.Sprite.Position == new Vector2(15f, -8f) && za.Sprite.GlobalPosition == new Vector2(535f, 32f) &&
            za.Sprite.Scale == Vector2.One && za.Sprite.Visible,
            $"spriteGlobal={za.Sprite.GlobalPosition}");
        var gsl = container.GetChildren().OfType<GroundShadowLayer>().FirstOrDefault();
        var items = gsl?.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var zitems = items.Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
        var zi = zitems.Count == 1 ? zitems[0] : default;
        Check("battle Z_01 ground shadow item world top-left=(543,132) [state+(23,92)], 86x36 scale1, single item",
            gsl is not null && gsl.ZIndex == -3 && zitems.Count == 1 &&
            zi.X == 543f && zi.Y == 132f && zi.ScaleX == 1f && zi.ScaleY == 1f,
            $"layerZ={gsl?.ZIndex} count={zitems.Count} item=({zi.X},{zi.Y}) scale=({zi.ScaleX},{zi.ScaleY})");
        Check("battle Z_01 zombie Sprite has no duplicate actor-local shadow (ground layer owns it)",
            za.Sprite.GetNodeOrNull<ActorShadow>("Shadow") is null);

        var overlay = new R42MarkerOverlay
        {
            ZIndex = 1000,
            StatePos = new Vector2(520f, 40f),
            VisualRoot = new Vector2(535f, 32f),
            ShadowRect = new Rect2(543f, 132f, 86f, 36f),
            HitRect = new Rect2(556f, 40f, 42f, 115f),
        };
        container.AddChild(overlay);
        overlay.QueueRedraw();
        await NextFrame(2);
        await Shot("r42_battle_z01_520_40.png");
        overlay.QueueFree();
        await NextFrame();

        // Ground shadow + Sprite follow the logical mPos while walking.
        var moved = false;
        for (var i = 0; i < 20 && !moved; i++)
        {
            rt.Step();
            moved = st.X < 520f - 0.01f;
        }
        var itemsAfter = gsl!.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var ziAfter = itemsAfter.FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie);
        Check("after walking: State.X<520 while Sprite global=State+(15,-8) and shadow TL=State+(23,92) follow",
            moved && za.Sprite.GlobalPosition.DistanceTo(new Vector2(st.X + 15f, st.Y - 8f)) < 0.01f &&
            MathF.Abs(ziAfter.X - (st.X + 23f)) < 0.01f && MathF.Abs(ziAfter.Y - (st.Y + 92f)) < 0.01f,
            $"moved={moved} state=({st.X:F2},{st.Y:F2}) spriteGlobal={za.Sprite.GlobalPosition} shadow=({ziAfter.X:F2},{ziAfter.Y:F2})");
        rt.Bridge.Clear();
        container.QueueFree();
        await NextFrame(2);

        // ---- Real Pea projectile hit uses raw mPos hit rectangle, not Sprite global. ----
        var (rt2, c2, l2) = await MakeBattleRuntime(assets, data, "pea_hit", 0x42A2u);
        var planted = rt2.TryPlant(0, 1, 0);
        var hitSpawned = rt2.SpawnZombieAtForTest("Z_01", 520f, 0);
        await NextFrame(2);
        var zh = l2.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsAlive);
        Check("battle click/plant path: TryPlant P_01 in column 1 succeeds independently of zombie visual root",
            planted && hitSpawned && zh is not null, $"planted={planted} spawned={hitSpawned}");
        if (zh?.Sprite is not null)
        {
            zh.SetAiEnabled(false);
            zh.SyncVisualFrame();
            await NextFrame();
            var hst = zh.State;
            var hitFound = false;
            var hit = default(ProjectileHitRecord);
            var prevShotX = float.NaN;
            for (var i = 0; i < 1500 && !hitFound; i++)
            {
                if (rt2.Projectiles.Count > 0)
                    prevShotX = rt2.Projectiles[0].X;
                rt2.Step();
                if (rt2.LastProjectileHit is { } record)
                {
                    hit = record;
                    hitFound = true;
                }
            }
            Check("real Pea hit tick exists for stationary zombie at State.X=520", hitFound && hst.X == 520f,
                $"found={hitFound} stateX={hst.X}");
            if (hitFound)
            {
                var firstOverlapX = 520f + 36f - 40f; // GetProjectileRect right (x+40) vs raw mPos+36
                Check("Pea hit uses raw mPos+36: previous x+40 < 520+36 <= hit x+40 (hit x does not include +15 Sprite shift)",
                    float.IsFinite(prevShotX) && prevShotX < firstOverlapX &&
                    hit.ProjectileX + 40f >= 520f + 36f - 0.001f &&
                    hit.ProjectileX < 520f && hit.ProjectileX < 531f && MathF.Abs(hit.ZombieX - 520f) < 0.01f,
                    $"prevX={prevShotX:F2} hitX={hit.ProjectileX:F2} hitX+40={hit.ProjectileX + 40f:F2} rawRight=556 prevX<{firstOverlapX:F1}<=hitX<520<531 visualShift hitZombieX={hit.ZombieX:F2}");
                Check("after Pea hit State.X remains raw 520; Sprite global still (535,32) [not (520,40)]",
                    MathF.Abs(zh.State.X - 520f) < 0.01f && zh.Sprite.GlobalPosition == new Vector2(535f, 32f),
                    $"stateX={zh.State.X} spriteGlobal={zh.Sprite.GlobalPosition}");
            }
        }
        rt2.Bridge.Clear();
        c2.QueueFree();
        await NextFrame(2);
    }

    private async Task CheckLimbArmorParticles(LevelAssets assets, GameData data)
    {
        var (rt, container, layer) = await MakeBattleRuntime(assets, data, "limbs", 0x42B1u);
        rt.SpawnZombieAtForTest("Z_01", 520f, 0);
        await NextFrame(2);
        var z = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsAlive);
        if (z?.Sprite?.Body is null)
        {
            Check("limb test Z_01 bound", false);
        }
        else
        {
            z.SetAiEnabled(false);
            z.SyncVisualFrame();
            await NextFrame();
            var body = z.Sprite.Body;
            var armLocal = body.GetTrackCenterLocal("Zombie_outerarm_lower");
            var headLocal = body.GetTrackCenterLocal("anim_head1");
            var armWorld = z.Sprite.ToGlobal(armLocal);
            var headWorld = z.Sprite.ToGlobal(headLocal);
            Check("Sprite.ToGlobal(track centre) includes visual root: State+(15,-8)+local (pre-fix State+local)",
                armWorld.DistanceTo(new Vector2(z.State.X + 15f + armLocal.X, z.State.Y - 8f + armLocal.Y)) < 0.05f &&
                MathF.Abs(armLocal.X) > 0.01f && MathF.Abs(armLocal.Y) > 0.01f,
                $"armLocal=({armLocal.X:F2},{armLocal.Y:F2}) armWorld=({armWorld.X:F2},{armWorld.Y:F2}) state=({z.State.X},{z.State.Y})");
            z.ApplyDamage(190);
            z.SyncVisualFrame();
            var limbs = z.LimbParticles.ToList();
            var armNode = limbs.FirstOrDefault(n => n.State?.Definition.Image == "particles/ZombieArm.png");
            var headNode = limbs.FirstOrDefault(n => n.State?.Definition.Image == "particles/ZombieHead.png");
            Check("Z_01 190 dmg: arm+head dropped and both limb particles spawned",
                z.State.ArmDropped && z.State.HeadDropped && armNode is not null && headNode is not null,
                $"armDropped={z.State.ArmDropped} headDropped={z.State.HeadDropped} limbs={string.Join(",", limbs.Select(n => n.State?.Definition.Image))}");
            Check("arm/head limb particles spawn at Sprite.ToGlobal(track centre) = State+(15,-8)+local",
                armNode is not null && headNode is not null &&
                armNode.GlobalPosition.DistanceTo(armWorld) < 0.05f && headNode.GlobalPosition.DistanceTo(headWorld) < 0.05f,
                $"armParticle={armNode?.GlobalPosition} want={armWorld}; headParticle={headNode?.GlobalPosition} want={headWorld}");
            Check("limb particle anchor is NOT the pre-fix raw-state+local (differs by +15,-8)",
                armNode is not null && (armNode.GlobalPosition - (new Vector2(z.State.X, z.State.Y) + armLocal)).Length() > 10f,
                $"particleStateDiff={(armNode?.GlobalPosition ?? Vector2.Zero) - new Vector2(z.State.X, z.State.Y)}");
        }
        rt.Bridge.Clear();
        container.QueueFree();
        await NextFrame(2);

        // Armor drop particle: Z_03 bucket helmet depleted at anim_bucket track centre.
        var (rt2, c2, l2) = await MakeBattleRuntime(assets, data, "armor_drop", 0x42B2u);
        rt2.SpawnZombieAtForTest("Z_03", 700f, 0);
        await NextFrame(2);
        var zb = l2.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsAlive);
        if (zb?.Sprite?.Body is null)
        {
            Check("armor-drop test Z_03 bound", false);
        }
        else
        {
            zb.SetAiEnabled(false);
            zb.SyncVisualFrame();
            await NextFrame();
            var armorLocal = zb.Sprite.Body.GetTrackCenterLocal("anim_bucket");
            var armorWorld = zb.Sprite.ToGlobal(armorLocal);
            zb.ApplyDamage(1100);
            zb.SyncVisualFrame();
            var armorNode = l2.GetChildren().OfType<LimbParticleNode>()
                .FirstOrDefault(n => n.Name.ToString().StartsWith("ArmorDropParticle_helmet", StringComparison.Ordinal));
            Check("Z_03 bucket depleted (1100): armor drop particle follows visual root at Sprite.ToGlobal(anim_bucket centre)",
                zb.State.HelmetHealth == 0 && zb.State.IsAlive && armorNode is not null &&
                armorNode.GlobalPosition.DistanceTo(armorWorld) < 0.05f &&
                armorNode.GlobalPosition.DistanceTo(new Vector2(zb.State.X, zb.State.Y) + armorLocal) > 10f,
                $"helmet={zb.State.HelmetHealth} particle={armorNode?.GlobalPosition} want={armorWorld} rawAnchor={new Vector2(zb.State.X, zb.State.Y) + armorLocal}");
        }
        rt2.Bridge.Clear();
        c2.QueueFree();
        await NextFrame(2);
    }

    private async Task CheckAshCorpse(LevelAssets assets, GameData data)
    {
        var (rt, container, layer) = await MakeBattleRuntime(assets, data, "ash", 0x42C1u);
        rt.SpawnZombieAtForTest("Z_01", 520f, 0);
        await NextFrame(2);
        var z = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsAlive);
        if (z is null)
        {
            Check("ash test Z_01 bound", false);
            container.QueueFree();
            await NextFrame();
            return;
        }
        var st = z.State;
        var burn = ActorSimulation.ApplyBurn(st, (IActorHost)rt.Bridge, DamageKind.Explosion);
        await NextFrame(1);
        var corpse = layer.GetChildren().OfType<AshCorpseNode>().FirstOrDefault();
        Check("ApplyBurn charred death spawns AshCorpseNode at State+(15,-8)+(7,-2)=State+(22,-10)=(542,30) [original mPosX+22,mPosY-10]",
            burn && st.AshDeathStarted && corpse is not null &&
            corpse.Position.DistanceTo(new Vector2(542f, 30f)) < 0.01f &&
            MathF.Abs(corpse.Position.X - st.X - 22f) < 0.01f && MathF.Abs(corpse.Position.Y - st.Y + 10f) < 0.01f &&
            z.Sprite is { Visible: false },
            $"burn={burn} ash={st.AshDeathStarted} corpse={corpse?.Position} state=({st.X},{st.Y}) spriteVisible={z.Sprite?.Visible}");
        container.QueueFree();
        await NextFrame(2);
    }
}

public partial class R42MarkerOverlay : Node2D
{
    public Vector2 StatePos;
    public Vector2 VisualRoot;
    public Rect2 ShadowRect;
    public Rect2 HitRect;

    public override void _Draw()
    {
        var red = new Color(1f, 0.15f, 0.15f);
        var green = new Color(0.15f, 1f, 0.2f);
        var cyan = new Color(0.1f, 0.9f, 1f);
        var yellow = new Color(1f, 0.9f, 0.15f);
        DrawLine(StatePos + new Vector2(-10f, 0f), StatePos + new Vector2(10f, 0f), red, 1.5f);
        DrawLine(StatePos + new Vector2(0f, -10f), StatePos + new Vector2(0f, 10f), red, 1.5f);
        DrawLine(VisualRoot + new Vector2(-10f, 0f), VisualRoot + new Vector2(10f, 0f), green, 1.5f);
        DrawLine(VisualRoot + new Vector2(0f, -10f), VisualRoot + new Vector2(0f, 10f), green, 1.5f);
        DrawRect(ShadowRect, cyan, false, 1.5f);
        DrawRect(HitRect, yellow, false, 1.5f);
    }
}
