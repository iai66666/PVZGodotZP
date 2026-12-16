using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40 Potato Mine end-to-end acceptance probe. It uses the real LevelAssets, PlantActor,
/// ActorSceneBridge and LevelRuntime with a synthetic generic one-row test level (no
/// shipped level id): plant P_05 via TryPlant, let the scripted Z_01 walk to it and
/// require the mine's own explosion to kill that zombie. Also checks the original body
/// transform 0.8 @ (+12,+12), actor-local raw 86x36 shadow, DIRTSMALL 8x2 cel grid and
/// the armed mine rejecting Eaten damage from a real walker.
///</summary>
public partial class MineR40Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "MINER40 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var library = assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
            await RunVisualAndRiseParticle(library, catalog);
            RunCardArtCheck(assets, data);
            RunAwardCardCheck(assets, data);
            RunBridgeEatAndKill(assets);
            RunLevelRuntimeIntegration(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("MINER40 EXCEPTION " + ex);
        }
        GD.Print("MINER40 SUMMARY checks=" + _checks + " failures=" + _failures);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private async Task RunVisualAndRiseParticle(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        var layer = new Node2D { Name = "MineR40VisualLayer" };
        AddChild(layer);
        var host = new NullActorHost(0x405u);
        var mine = (PlantActor)Actor.Spawn(ActorId.Parse("P_05"), catalog, library, 200f, 277f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 8401, parent: layer);
        mine.SetProcess(false);
        var sprite = mine.Sprite!;
        var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        Check("P05 real PlantActor body uses FUN_00463920 seed4 transform scale .8 offset (+12,+12) and buried anim_idle",
            sprite.Position == new Vector2(12f, 12f) && sprite.Scale == new Vector2(0.8f, 0.8f) &&
            sprite.Body?.CurrentAnimation?.Name == "anim_idle",
            $"pos={sprite.Position} scale={sprite.Scale} anim={sprite.Body?.CurrentAnimation?.Name}");
        var effectiveScale = sprite.Scale * (shadow?.ShadowScale ?? Vector2.Zero);
        var effectivePos = sprite.Position + sprite.Scale * (shadow?.Position ?? Vector2.Zero);
        Check("P05 shadow remains actor-local raw 86x36 at source parameter (-3,+51) (scale 1): effective scale 1.0, not shrunk by body .8",
            shadow is not null && shadow.Texture is { } shadowTex && shadowTex.GetWidth() == 86 && shadowTex.GetHeight() == 36 &&
            effectivePos.DistanceTo(new Vector2(-3f, 51f)) < 0.001f && effectiveScale.DistanceTo(Vector2.One) < 0.001f &&
            shadow.LocalDrawRect.Position == Vector2.Zero && shadow.LocalDrawRect.Size == new Vector2(107.5f, 45f) &&
            shadow.Visible && shadow.ZIndex == 0,
            $"effectivePos={effectivePos} effectiveScale={effectiveScale} nodePos={shadow?.Position} nodeScale={shadow?.ShadowScale}");

        for (var i = 0; i < 1500; i++) { host.Advance(); mine.Tick(host); }
        var riseNode = layer.GetChildren().OfType<ParticleEffectNode>()
            .LastOrDefault(n => n.State?.Name == "potato_mine_rise");
        Check("P05 at tick 1500 enters rising and spawns potato_mine_rise at actor+(40,40) on the plant's own render order",
            mine.State.State == ProximityMineComponent.StateRising && riseNode is not null &&
            MathF.Abs(riseNode.State!.CenterX - (mine.WorldX + 40f)) < 0.01f &&
            MathF.Abs(riseNode.State.CenterY - (mine.WorldY + 40f)) < 0.01f && riseNode.ZIndex == mine.ZIndex,
            $"state={mine.State.State} z={riseNode?.ZIndex}/{mine.ZIndex} center=({riseNode?.State?.CenterX},{riseNode?.State?.CenterY})");
        for (var i = 0; i < 30 && riseNode is not null; i++)
        {
            host.Advance(); mine.Tick(host); riseNode.SyncToHostTick(host.Tick);
        }
        if (riseNode?.State is { } riseState)
        {
            var items = new List<ParticleRenderItem>();
            riseState.FillRenderItems(items);
            riseNode.QueueRedraw();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var grid = ParticleCatalog.Default.Images["IMAGE_DIRTSMALL"];
            Check("rise DIRTSMALL uses 8x2 grid (40x40 cels), all items frame 0..7 row 0, draws with zero missing textures",
                grid.Columns == 8 && grid.Rows == 2 && riseState.TotalSpawned > 0 && items.Count > 0 &&
                items.All(it => it.ImageSymbol == "IMAGE_DIRTSMALL" && it.Frame >= 0 && it.Frame < 8 && it.ImageRow == 0) &&
                riseNode.MissingTextureCount == 0 && riseNode.DrawnItemCount == items.Count,
                $"grid={grid.Columns}x{grid.Rows} spawned={riseState.TotalSpawned} items={items.Count} drawn={riseNode.DrawnItemCount} missing={riseNode.MissingTextureCount}");
        }
        else
        {
            Check("rise DIRTSMALL node exists for live drawing", false);
        }
    }

    private void RunCardArtCheck(LevelAssets assets, GameData data)
    {
        var catalog = CardCatalog.LoadEmbedded(data);
        var identityOk = catalog.TryGet("POTATO_MINE", out var card);
        var renderer = new RuntimeSeedPacketRenderer(assets, data, catalog);
        var built = renderer.TryGetPlantArt("POTATO_MINE", out var art);
        var sheet = assets.Texture("packet_plants.png");
        Check("P05 card face uses configurable original packet_plants cel0 at <=1x and cached anim_armed frame at >1x",
            identityOk && card.HasSheetArt && card.HasActorArtOverride && card.SheetTexture == "packet_plants.png" &&
            card.SheetColumn == 0 && card.SheetRow == 0 && card.SheetMaxScale == 1f &&
            card.ActorArtAnimation == "anim_armed" && MathF.Abs(card.ActorArtCacheScaleX - 0.8f) < 0.001f &&
            card.ActorArtCacheOriginX == 32f && card.ActorArtCacheOriginY == 32f &&
            sheet is not null && sheet.GetWidth() == 650 && sheet.GetHeight() == 70 &&
            built && art.BodyAnimation == "anim_armed" && art.BodyAnimTime == 0f && art.NativeWidth == 120 && art.NativeHeight == 120 &&
            art.HasContentBounds,
            $"anim={art.BodyAnimation} cache={art.NativeWidth}x{art.NativeHeight} content=({art.ContentLeft},{art.ContentTop})-({art.ContentRight},{art.ContentBottom}) sheet={(sheet is null ? "missing" : sheet.GetWidth() + "x" + sheet.GetHeight())}");
    }

    private void RunAwardCardCheck(LevelAssets assets, GameData data)
    {
        // A real LevelScene without entering _Ready: feed only the fields BuildAwardPlantPose
        // reads, with a synthetic generic seed reward (not a shipped level id). P05 has an
        // ActorArt override, so it must yield no live anim_idle pose and let DrawAward's
        // existing DrawAwardPacketFallback use RuntimeSeedPacketRenderer at 2x.
        var scene = new LevelScene { Name = "MineR40AwardProbe" };
        var type = typeof(LevelScene);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var plantLayer = new Node2D { Name = "AwardPlantProbeLayer" };
        void Set(string field, object value) =>
            (type.GetField(field, flags) ?? throw new MissingFieldException("LevelScene." + field)).SetValue(scene, value);
        Set("_assets", assets);
        Set("_data", data);
        Set("_packetRenderer", new RuntimeSeedPacketRenderer(assets, data, CardCatalog.LoadEmbedded(data)));
        Set("_bridge", new ActorSceneBridge(assets));
        Set("_awardScreenPlantLayer", plantLayer);
        Set("_definition", new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = "r40-award-art-test",
            Reward = new LevelRewardDefinition { Kind = "seed", Seeds = new List<string> { "POTATO_MINE" } },
        });
        try
        {
            (type.GetMethod("BuildAwardPlantPose", flags) ?? throw new MissingMethodException("BuildAwardPlantPose")).Invoke(scene, null);
            var pose = type.GetField("_awardPlantPose", flags)!.GetValue(scene);
            Check("LevelScene.BuildAwardPlantPose: P05 ActorArtOverride skips the live anim_idle pose so DrawAward uses the cached armed 2x packet",
                pose is null && plantLayer.GetChildCount() == 0,
                $"pose={(pose is null ? "null-as-expected" : pose.GetType().Name)} children={plantLayer.GetChildCount()}");
        }
        finally
        {
            plantLayer.Free();
            scene.Free();
        }
    }

    private void RunBridgeEatAndKill(LevelAssets assets)
    {
        var layer = new Node2D { Name = "MineR40BridgeLayer" };
        AddChild(layer);
        var host = new ProbeSceneHost { Tick = 7000 };
        var bridge = new ActorSceneBridge(assets);
        bridge.Initialize(layer, host);
        IActorCombatBridge combat = bridge;
        var mineSpawn = bridge.Spawn(new ActorSpawnRequest("P_05", 200f, 277f, 2, true, false,
            string.Empty, Array.Empty<string>()));
        for (var i = 0; i < 1606; i++) { host.Tick++; bridge.Tick(host.Tick); }
        var mine = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == mineSpawn.Id);
        Check("real bridge P05 reaches armed after 1500+106 ticks, CanBeEaten=false, health 300",
            mine is PlantActor && mine.State.State == ProximityMineComponent.StateArmed && !mine.State.CanBeEaten &&
            mine.State.Health == 300 && combat.SnapshotActors().Single(s => s.Handle == mineSpawn.Id).Health == 300);
        Check("ApplyDamageToActor(armed mine,4,Eaten) is rejected: health stays 300 and no damage report",
            !combat.ApplyDamageToActor(mineSpawn.Id, 4, DamageKind.Eaten) && mine!.State.Health == 300 &&
            combat.SnapshotActors().Single(s => s.Handle == mineSpawn.Id).IsAlive &&
            !host.Reports.Any(r => r.Kind == "damage") );

        var zSpawn = bridge.Spawn(new ActorSpawnRequest("Z_01", mine!.State.X + 60f, 240f, 2, true, false,
            string.Empty, Array.Empty<string>()));
        var reportsBefore = host.Reports.Count;
        var minMineHealth = 300;
        var sawAttackPose = false;
        var attackDx = float.NaN;
        var exploded = false;
        var ticks = 0;
        for (; ticks < 1200; ticks++)
        {
            host.Tick++; bridge.Tick(host.Tick);
            var zombieNow = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == zSpawn.Id);
            if (zombieNow is not null && zombieNow.State.Phase == ActorPhase.Attacking)
            {
                sawAttackPose = true;
                attackDx = zombieNow.State.X - mine.State.X;
            }
            var mineSnap = combat.SnapshotActors().FirstOrDefault(s => s.Handle == mineSpawn.Id);
            if (mineSnap.Handle == mineSpawn.Id && mineSnap.IsAlive)
                minMineHealth = Math.Min(minMineHealth, mineSnap.Health);
            if (host.Reports.Skip(reportsBefore).Any(r => r.Kind == "explosion")) { exploded = true; break; }
        }
        var reports = host.Reports.Skip(reportsBefore).ToList();
        var explosion = reports.LastOrDefault(r => r.Kind == "explosion");
        var zombieAliveAfter = combat.SnapshotActors().Any(s => s.Handle == zSpawn.Id && s.IsAlive);
        var zombieActorAfter = layer.GetChildren().OfType<Actor>().FirstOrDefault(a => a.Handle == zSpawn.Id);
        var diedReport = reports.Any(r => r.Kind == "Died" && r.ActorId == zSpawn.Id);
        Check("real bridge: armed mine stays targetable/enters eat pose at original attack reach, takes no bite damage, then self-triggers and kills Z_01",
            exploded && sawAttackPose && attackDx >= -40f - 0.01f && attackDx <= 30f + 0.01f && minMineHealth == 300 &&
            !zombieAliveAfter && diedReport &&
            (zombieActorAfter is null || zombieActorAfter.State.Health == 0) &&
            !reports.Any(r => r.Kind == "damage") && explosion.Text is not null && explosion.Text.Contains("hits=1"),
            $"ticks={ticks} sawAttack={sawAttackPose} attackDx={attackDx:F2} minMineHp={minMineHealth} zombieAliveAfter={zombieAliveAfter} diedReport={diedReport} explosion={explosion.Text} reports=[{string.Join(",", reports.Select(r => r.Kind))}]");
        var fx = layer.GetChildren().OfType<ParticleEffectNode>().LastOrDefault(n => n.State?.Name == "potato_mine");
        Check("real bridge mine kill spawns original 5-emitter PARTICLE_POTATO_MINE at detonation",
            fx?.State is { } fxState && fxState.Definition.Emitters.Count == 5 &&
            MathF.Abs(fxState.CenterX - (mine.State.X + 40f)) < 0.01f &&
            MathF.Abs(fxState.CenterY - (mine.State.Y + 40f)) < 0.01f,
            $"fx={(fx?.State?.Name ?? "missing")} center=({fx?.State?.CenterX},{fx?.State?.CenterY})");
        bridge.Clear();
    }

    private void RunLevelRuntimeIntegration(LevelAssets assets, GameData data)
    {
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r40-mine-runtime-test",
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 25,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "POTATO_MINE" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 1,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 1, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
        };
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "MineR40RuntimeLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        IActorCombatBridge combat = bridge;
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: 0x40A1u, playerName: "Miner40", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "POTATO_MINE" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        Check("synthetic generic level enters chooser; confirming POTATO_MINE gives one card and 25 sun",
            runtime.Phase == LevelPhase.Chooser && runtime.ChooserEnabled);
        runtime.ConfirmChooser(new[] { "POTATO_MINE" });
        Check("real LevelRuntime Battle card slot 0 is POTATO_MINE; TryPlant(0,col=1,row=0) spawns a real actor",
            runtime.Phase == LevelPhase.Battle && runtime.BattleCards.Count == 1 &&
            runtime.BattleCards[0].SeedId == "POTATO_MINE" && runtime.Sun == 25 && runtime.TryPlant(0, 1, 0) &&
            runtime.PlantsPlaced == 1 && runtime.Sun == 0 && layer.GetChildren().OfType<PlantActor>().Count() == 1);
        var mineActor = layer.GetChildren().OfType<PlantActor>().FirstOrDefault();
        var mineHandle = mineActor?.Handle ?? 0;
        var mineX = mineActor?.State.X ?? 0f;
        var mineY = mineActor?.State.Y ?? 0f;
        var minMineHealth = 300;
        var sawArmed = false;
        var firstArmedBattleTick = -1;
        var sawZombie = false;
        var sawRuntimeEatPose = false;
        var explosionTick = -1;
        uint zombieHandle = 0;
        for (var i = 0; i < 12000; i++)
        {
            runtime.Step();
            var snaps = combat.SnapshotActors();
            var mineSnap = snaps.FirstOrDefault(s => s.Handle == mineHandle);
            if (mineSnap.IsAlive)
            {
                minMineHealth = Math.Min(minMineHealth, mineSnap.Health);
                if (mineActor!.State.State == ProximityMineComponent.StateArmed)
                {
                    sawArmed = true;
                    if (firstArmedBattleTick < 0) firstArmedBattleTick = runtime.BattleTick;
                }
            }
            var zombie = snaps.FirstOrDefault(s => s.IsZombie);
            if (zombie.Handle != 0 && zombie.IsAlive)
            {
                sawZombie = true; zombieHandle = (uint)zombie.Handle;
                if (layer.GetChildren().OfType<ZombieActor>().Any(z => z.Handle == zombie.Handle && z.State.Phase == ActorPhase.Attacking))
                    sawRuntimeEatPose = true;
            }
            if (runtime.ActorEvents.Any(e => e.Kind == "explosion"))
            {
                explosionTick = runtime.BattleTick;
                break;
            }
            if (runtime.Phase != LevelPhase.Battle) break;
        }
        var finalSnaps = combat.SnapshotActors();
        var finalZombieAlive = finalSnaps.Any(s => s.Handle == (int)zombieHandle && s.IsAlive);
        var zombieDiedReport = runtime.ActorEvents.Any(e => e.Kind == "Died" && e.ActorId == (int)zombieHandle);
        var explosionEvent = runtime.ActorEvents.LastOrDefault(e => e.Kind == "explosion");
        var componentExplosionEvent = runtime.ActorEvents.Any(e => e.Kind == "Explosion" && e.ActorId == (int)mineHandle);
        var plantMineEvent = layer.GetChildren().OfType<ParticleEffectNode>().Any(n => n.State?.Name == "potato_mine");
        Check("LevelRuntime+real ActorSceneBridge: armed mine lets Z_01 enter eat pose with zero bite damage, self-detonates and kills it with original flags 0x12",
            sawArmed && firstArmedBattleTick == 1606 && sawZombie && sawRuntimeEatPose && explosionTick > 1606 && minMineHealth == 300 && zombieHandle != 0 &&
            !finalZombieAlive && zombieDiedReport && !layer.GetChildren().OfType<Actor>().Any(a => a.State.IsZombie && a.State.IsAlive) &&
            runtime.AliveZombieCount == 0 && explosionEvent.Text is not null && explosionEvent.Text.Contains("hits=1") &&
            componentExplosionEvent && plantMineEvent,
            $"mineX={mineX} mineY={mineY} firstArmedBattleTick={firstArmedBattleTick} sawZombie={sawZombie} sawEatPose={sawRuntimeEatPose} explosionBattleTick={explosionTick} minMineHp={minMineHealth} aliveZombies={runtime.AliveZombieCount} diedReport={zombieDiedReport} report={explosionEvent.Text}");
        var runtimeReports = runtime.ActorEvents.Where(e => e.Kind == "damage").ToList();
        Check("runtime never observed Eaten damage to the mine before detonation",
            runtimeReports.Count == 0, $"damageReports={runtimeReports.Count}");
    }

    private sealed class ProbeSceneHost : IActorSceneHost
    {
        public int Tick { get; set; }
        public BoardLayout Layout => new(TerrainKind.Day, 5);
        public Mt19937 Rng { get; } = new(0x24u);
        public List<ActorSceneEvent> Reports { get; } = new();
        public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;
        public void SpawnProjectile(ActorProjectileRequest request) { }
        public void Report(ActorSceneEvent sceneEvent) => Reports.Add(sceneEvent);
        public void PlayCue(string cue) { }
        public int NextRandom(int maxExclusive) => Rng.NextBelow(maxExclusive);
        public void SpawnSun(int value, float worldX, float worldY) { }
        public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale) { }
    }
}
