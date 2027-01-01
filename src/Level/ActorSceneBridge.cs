using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Level;

/// <summary>
/// actor-runtime 的场景适配器：把 ActorCatalog + Godot Actor/Sprite 接到 LevelScene。
/// 预览与战斗都走 Actor.Spawn 的同一条路径；预览只是 aiEnabled=false + isPreview=true。
/// 场景只管 entityLayer 挂点、每 tick 推进、伤害/投射物请求转发；Actor 自己持世界坐标与状态。
/// </summary>
public sealed partial class ActorSceneBridge : IActorSceneBridge, IActorHost, IActorCombatBridge, IActorStagedSpawnBridge, IActorHealthOverlayHost
{
    private readonly Dictionary<long, Actor> _actors = new();
    private readonly Dictionary<long, int> _dyingTicks = new();
    private readonly List<ActorSpawnRequest> _requests = new();
    // Followers spawned from a zombie component during Tick (Dancer summon). They are promoted
    // into _actors after the current iteration so the dictionary is never mutated while iterated.
    private readonly List<Actor> _pendingSummons = new();
    // r109: wave followers pre-created in the trigger tick (RNG/health identical to the original
    // same-tick SpawnZombieWave loop) but hidden and not ticked/targetable until their release tick.
    // They are not in _actors, not in SnapshotActors, not in SpawnRequests and own no ground shadow.
    private readonly Dictionary<long, StagedWaveActor> _stagedActors = new();
    private List<ActorSceneEvent>? _stagingEventsSink;
    private sealed class StagedWaveActor
    {
        public Actor Actor = null!;
        public ActorSpawnRequest Request;
        public List<ActorSceneEvent> Events = new();
    }
    private readonly LevelAssets _assets;
    private readonly ActorCatalog? _catalog;
    private Node2D? _entityLayer;
    private IActorSceneHost? _host;
    private GroundShadowLayer? _groundShadows;
    private readonly List<GroundShadowItem> _groundShadowItems = new();
    private int _activeCount;
    // r102: snapshot / zombie-list caches. A cached list is never mutated after it has been
    // handed out: when the live state changes (or membership changes) a NEW list is built so
    // references held by earlier callers keep their original snapshot contents.
    private List<ActorSnapshot>? _snapshotCache;
    private List<ActorInstance>? _zombieInstancesCache;
    private List<ActorInstance>? _plantInstancesCache;
    // Tick-scoped read cache used only by LevelRuntime.UpdateProjectiles. Unlike the public
    // SnapshotActors() validity probe (which must notice direct external state mutations), this
    // list is rebuilt when a bridge combat mutator invalidates it and at the start of each
    // 100 Hz bridge tick. All callers in one projectile pass only read it.
    private List<ActorSnapshot>? _tickSnapshotCache;
    // Fast empty-board guard for TorchwoodZones(): counts anything on the entity layer that
    // owns a torchwood component, regardless of aliveness. Rebuilt only on membership changes.
    // A non-zero count keeps the original live scan so mid-tick death/removal semantics are exact.
    private int _torchwoodComponentActorCount;
    // r102: direct children of the entity layer that are advanced by SyncTickDrivenLimbParticles.
    // Rebuilt whenever a child enters or leaves the layer (ChildEnteredTree/ChildExitingTree).
    private List<Node>? _tickDrivenChildren;
    private Node2D? _tickDrivenChildrenLayer;
    // r102: true when at least one live zombie is mind-controlled. Recomputed at the start of
    // every bridge Tick (and set by the MindControlled actor event) so the very common
    // "no charmed zombie on the board" case can skip the per-zombie opposite-state scan in
    // TryGetZombieFoodTarget without changing its result.
    private bool _anyMindControlledZombie;
    // r113: true only while the level is really laid out as the 16:9 stage (WsOffsetX > 0).
    // LevelScene updates this from the live visible rect; it gates the wave entrance fade alone.
    public bool WidescreenStageActive { get; set; }

    // r139/r141: level-scoped health readout switches + shared font style. Default OFF for every new
    // ActorSceneBridge/LevelScene; LevelScene resets these on rebuild/restart/leave.
    private bool _plantHealthDisplayEnabled;
    private bool _zombieHealthDisplayEnabled;
    private HealthOverlayStyle? _healthOverlayStyle;
    // r141: per-row dedicated CanvasItem layers, children of EntityRoot. Plant layer z=row*10+5,
    // zombie layer z=row*10+6; labels are their children (local z=0), never Actor children.
    private readonly Node2D?[] _healthPlantLayers = new Node2D?[HealthOverlayRules.MaxRows];
    private readonly Node2D?[] _healthZombieLayers = new Node2D?[HealthOverlayRules.MaxRows];
    public bool PlantHealthDisplayEnabled => _plantHealthDisplayEnabled;
    public bool ZombieHealthDisplayEnabled => _zombieHealthDisplayEnabled;
    public HealthOverlayStyle? HealthOverlayStyle => _healthOverlayStyle;
    /// <summary>r139/r141: horizontal visible span in content/world X; LevelScene updates from WsSpan() each frame (default 4:3 800x600).</summary>
    public float HealthOverlayLeftLimit { get; set; } = HealthOverlayRules.DefaultLeftLimit;
    public float HealthOverlayRightLimit { get; set; } = HealthOverlayRules.DefaultRightLimit;

    /// <summary>r141: create the 12 row health layers under EntityRoot (idempotent; reuse across runtime rebuilds).</summary>
    private void EnsureHealthOverlayLayers()
    {
        if (_healthOverlayStyle == null || _entityLayer == null || !GodotObject.IsInstanceValid(_entityLayer))
            return;
        if (_entityLayer.GetParent() is not Node2D entityRoot)
            return;
        var ready = true;
        for (var row = 0; row < HealthOverlayRules.MaxRows && ready; row++)
        {
            var p = _healthPlantLayers[row];
            var z = _healthZombieLayers[row];
            if (p == null || !GodotObject.IsInstanceValid(p) || p.GetParent() != entityRoot ||
                z == null || !GodotObject.IsInstanceValid(z) || z.GetParent() != entityRoot)
                ready = false;
        }
        if (ready) return;
        for (var row = 0; row < HealthOverlayRules.MaxRows; row++)
        {
            var oldPlant = _healthPlantLayers[row];
            var oldZombie = _healthZombieLayers[row];
            if (oldPlant != null && GodotObject.IsInstanceValid(oldPlant) && oldPlant.GetParent() == entityRoot) oldPlant.QueueFree();
            if (oldZombie != null && GodotObject.IsInstanceValid(oldZombie) && oldZombie.GetParent() == entityRoot) oldZombie.QueueFree();
            var plant = new Node2D
            {
                Name = HealthOverlayRules.PlantHealthLayerName(row),
                ZIndex = HealthOverlayRules.PlantHealthLayerZ(row),
                ZAsRelative = true,
            };
            entityRoot.AddChild(plant);
            _healthPlantLayers[row] = plant;
            var zombie = new Node2D
            {
                Name = HealthOverlayRules.ZombieHealthLayerName(row),
                ZIndex = HealthOverlayRules.ZombieHealthLayerZ(row),
                ZAsRelative = true,
            };
            entityRoot.AddChild(zombie);
            _healthZombieLayers[row] = zombie;
        }
    }

    /// <summary>r141: Actor.Bind calls this once for a non-preview battle actor; label lives in its row+kind health layer.</summary>
    public HealthOverlayLabel? CreateHealthOverlayLabel(Actor actor)
    {
        if (actor == null || _healthOverlayStyle == null)
            return null;
        var state = actor.State;
        if (state == null || state.IsPreview || state.Row < 0 || state.Row >= HealthOverlayRules.MaxRows)
            return null;
        EnsureHealthOverlayLayers();
        var row = state.Row;
        var layer = state.IsZombie ? _healthZombieLayers[row] : _healthPlantLayers[row];
        if (layer == null || !GodotObject.IsInstanceValid(layer))
            return null;
        var label = new HealthOverlayLabel
        {
            Name = HealthOverlayRules.NodeName,
            ZIndex = 0,
            ZAsRelative = true,
            Visible = false,
        };
        layer.AddChild(label);
        return label;
    }

    private void ClearHealthOverlayLabels()
    {
        for (var row = 0; row < HealthOverlayRules.MaxRows; row++)
        {
            ClearHealthOverlayLayer(_healthPlantLayers[row]);
            ClearHealthOverlayLayer(_healthZombieLayers[row]);
        }
    }

    private static void ClearHealthOverlayLayer(Node2D? layer)
    {
        if (layer == null || !GodotObject.IsInstanceValid(layer)) return;
        foreach (var child in layer.GetChildren())
            if (child is HealthOverlayLabel)
                child.QueueFree();
    }

    /// <summary>r139/r141: set both switches/style together, then immediately refresh every live actor (works while paused).</summary>
    public void ConfigureHealthOverlay(HealthOverlayStyle? style, bool plantEnabled, bool zombieEnabled)
    {
        _healthOverlayStyle = style;
        _plantHealthDisplayEnabled = plantEnabled;
        _zombieHealthDisplayEnabled = zombieEnabled;
        EnsureHealthOverlayLayers();
        RefreshHealthOverlays();
    }

    /// <summary>r139/r141: push current switches/style + live health to every spawned actor without waiting for a simulation tick.</summary>
    public void RefreshHealthOverlays()
    {
        foreach (var pair in _actors)
            if (GodotObject.IsInstanceValid(pair.Value))
                pair.Value.RefreshHealthOverlay();
        foreach (var pair in _stagedActors)
            if (pair.Value.Actor != null && GodotObject.IsInstanceValid(pair.Value.Actor))
                pair.Value.Actor.RefreshHealthOverlay();
    }

    public ActorSceneBridge(LevelAssets assets)
    {
        _assets = assets;
        try
        {
            _catalog = ActorCatalog.LoadEmbedded();
        }
        catch (Exception exception)
        {
            Error = exception.Message;
            GD.PrintErr($"LEVEL actor catalog failed: {exception.Message}");
        }
    }

    public string Name => "actor-runtime";
    public string? Error { get; }
    public bool RendersVisuals => _catalog != null && _assets.ReanimLibrary != null;
    /// <summary>R71: frozen r99 save-replay golden rig sets this to keep the pre-fix insertion tick
    /// order because its recorded expected digests are an immutable compatibility contract. Live
    /// gameplay/probes leave false and use source Board.cpp 4981-4995 plants-before-zombies.</summary>
    public bool PreserveLegacyInsertionTickOrder { get; set; }
    public int ActiveCount => _activeCount;
    public IReadOnlyList<ActorSpawnRequest> SpawnRequests => _requests;

    public void Initialize(Node2D entityLayer, IActorSceneHost host)
    {
        HookTickDrivenChildren(entityLayer);
        _entityLayer = entityLayer;
        _host = host;
        EnsureHealthOverlayLayers();
        _snapshotCache = null;
        _anyMindControlledZombie = false;
        InvalidateActorLists();
        InstallGroundShadows();
    }

    /// <summary>
    /// Board::Draw ground-layer shadows: zombie plantshadow top-left at (mPosX+23, mPosY+92)
    /// and pea IMAGE_PEA_SHADOWS at (mPosX+3, mShadowY=rowY+67 on flat day rows).
    ///
    /// r92 USER-REQUESTED LAYER ORDER (deviation from the reference): PvZ-Portable draws these
    /// items at RENDER_LAYER_GROUND=200000+row*10000+3, which is BELOW gravestones
    /// (RENDER_LAYER_GRAVE_STONE=301000+row*10000+3; Board.cpp:507,6205). The user explicitly
    /// wants zombie shadows ABOVE tombstones and below actors/plants. GroundShadowLayer keeps
    /// its legacy source/controller node under EntityRoot, but now draws through per-row
    /// GroundShadowRowLayer children of EntityLayer with ZIndex=row*10: they are inserted here
    /// before any actor spawn, tie with that row's plant z (row*10) and therefore paint after
    /// GraveLayer (row*10-1) and before the actors (plants row*10, zombies row*10+1).
    /// </summary>
    private void InstallGroundShadows()
    {
        if (_entityLayer?.GetParent() is not { } entityRoot)
            return;
        entityRoot.GetNodeOrNull<GroundShadowLayer>("GroundShadowLayer")?.QueueFree();
        var terrain = (_host?.Layout ?? new BoardLayout(TerrainKind.Day, 5)).Terrain;
        _groundShadows = new GroundShadowLayer
        {
            Name = "GroundShadowLayer",
            ZIndex = -3, // legacy controller value (probes read Source from this node); row proxies draw
            PlantShadow = _assets.Texture("plantshadow.png"),
            NightPlantShadow = _assets.Texture("plantshadow2.png"),
            // W5 M10: BACKGROUND_6_BOSS is a night roof (Board::StageIsNight includes bg6);
            // the resolved plan carries that palette separately from TerrainKind.Roof.
            StageIsNight = _host is LevelRuntime nightRuntime ? nightRuntime.Plan.IsStageNight : BoardGeometry.StageIsNight(terrain),
            PeaShadow = _assets.Texture("pea_shadows.png"),
            Source = BuildGroundShadowItems,
            RowOrdered = true,
            RowLayerParent = _entityLayer,
        };
        entityRoot.AddChild(_groundShadows);
    }

    /// <summary>R52 Zombie::DrawShadow 9540: PvzpAnimateCurveFloat(2000,100,mAltitude,0.1,1.5,LINEAR).</summary>
    private static float BungeeShadowScale(float altitude)
    {
        var t = (altitude - 2000f) / (100f - 2000f);
        if (t <= 0f) return 0.1f;
        if (t >= 1f) return 1.5f;
        return 0.1f + (1.5f - 0.1f) * t;
    }

    private IReadOnlyList<GroundShadowItem> BuildGroundShadowItems()
    {
        _groundShadowItems.Clear();
        var layout = _host?.Layout ?? new BoardLayout(TerrainKind.Day, 5);
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            // r92: ShowsGroundShadow is the original Zombie::HasShadow gate: false in Vaulting
            // and GraveRising (rising from grave / PHASE_DANCER_RISING), true while a mower
            // squash (PHASE_ZOMBIE_MOWERED) is still on the board, false for normal dying / ash
            // / removed. The item is rebuilt from live state.X every redraw, so it keeps
            // following X and scale in every visible state.
            if (!state.IsZombie || !state.ShowsGroundShadow)
                continue;
            if (state.Definition.Shadow is not { } shadow ||
                !string.Equals(shadow.Layer, "ground", System.StringComparison.OrdinalIgnoreCase))
                continue;
            // Zombie::DrawShadow offsets from mPosY, and this actor's origin *is* mPosY
            // (both battle rowY-40 and street preview slots). Using the row's GridToPixelY
            // here would drop the shadow another 40 px below the feet.
            // r42: state.X/Y is logical raw mPos; the body reanim/ground shadow share the
            // data-driven visual root offset (source overlay origin = mPos+(15,-8)), so the
            // world top-left is state + visualRootOffset + shadow.OffsetX/Y. For the normal
            // zombie that is state+(23,92) = original (mPosX+23,mPosY+92).
            // r87: charm makes source IsWalkingBackwards() true, selecting the shadow X branch
            // from data. The body sprite mirror/+90 stays on ActorSprite and never touches this item.
            // r132 LittleTrouble: Zombie::DrawShadow 9383-9403 scales the cel by mScaleZombie and
            // shifts the anchor by (s*20-20) plus the type slope (Football forward 21*s).
            // GroundShadowWorldY is unchanged by mScaleZombie (all branches add constants).
            // Zombie::DrawShadow keys its X branch on IsWalkingBackwards() 5081-5109: all
            // mind-controlled zombies, DIGGER RISING/STUNNED/WALKING (33/36/37), and YETI
            // running (!mHasObject). The shared predicate drives both the Digger +14 branch
            // (actors.json Z_18 BackwardsOffsetX=-1 => world X+14) and the Yeti +20 branch.
            var shadowBackwards = ZombieAttackRules.IsWalkingBackwards(state);
            // R52 Zombie::DrawShadow 9537-9546 Bungee: aScale = linear curve(2000→100, .1→1.5)
            // and +mAltitude pins the shadow to the ground while body mBodyY=-altitude.
            var isBungeeShadow = state.IsBungeeZombie;
            var shadowScale = isBungeeShadow ? BungeeShadowScale(state.Altitude) : state.ZombieScale;
            _groundShadowItems.Add(new GroundShadowItem(
                state.Definition.GroundShadowWorldX(state.X, shadowBackwards, state.ZombieScale),
                // W4 Z_17 / R163: Zombie::DrawShadow 9638-9646 adds mAltitude after the body's
                // -mAltitude (mBodyY) for IsFlying()/HEIGHT_FALLING/PHASE_IMP_GETTING_THROWN/
                // bouncing Pogo/Bungee/HEIGHT_UP_LADDER. The two cancel, so the shadow parameter
                // stays at the ground anchor mPosY: pass altitude 0 when ShadowAddsAltitude.
                // (Before R163 this passed -mAltitude, which made the thrown Imp's shadow bob
                // with the parabola instead of gliding along the straight ground line.)
                // Other zombies keep the helper's ordinary -mAltitude body offset.
                state.Definition.GroundShadowWorldY(state.Y,
                    isBungeeShadow || state.ShadowAddsAltitude ? 0f : state.Altitude),
                isBungeeShadow ? shadowScale : shadow.ScaleX * state.ZombieScale,
                isBungeeShadow ? shadowScale : shadow.ScaleY * state.ZombieScale,
                GroundShadowKind.Zombie, 0, state.Row,
                actor.WaveSpawnFadeAlpha, isBungeeShadow));
        }

        if (_host is LevelRuntime runtime)
        {
            foreach (var projectile in runtime.Projectiles)
            {
                // Projectile::DrawShadow (FUN_0046e8c0): top-left = (mPosX + type dx, mShadowY)
                // where mShadowY = the ground-row anchor tracked at spawn (GridToPixelY+67 on
                // day rows), NOT the 28x28 pea image's flight Y. PEA dx=+3 scale 1;
                // SNOW_PEA dx=-1 scale 1.3; night/fog use IMAGE_PEA_SHADOWS cel column 1.
                // r60: the projectile class owns its shadow policy (PuffProjectile: none).
                if (!projectile.TryGroundShadowAnchor(layout.Terrain, out var anchor))
                    continue;
                // W5 M10 BACKGROUND_6_BOSS: the projectile shadow uses the night cel palette,
                // just like StageIsNight() does for the ordinary Night/Fog terrain atlases.
                if (runtime.Plan.IsStageNight)
                    anchor = anchor with { CelCol = ProjectileShadow.NightCelCol };
                var kind = projectile is SnowPeaProjectile ? GroundShadowKind.SnowPea : GroundShadowKind.Pea;
                _groundShadowItems.Add(new GroundShadowItem(anchor.X, anchor.Y, anchor.ScaleX, anchor.ScaleY,
                    kind, anchor.CelCol, projectile.Row));
            }
        }

        return _groundShadowItems;
    }

    public ActorSceneHandle Spawn(ActorSpawnRequest request)
    {
        if (!RendersVisuals || _host == null || _entityLayer == null ||
            !ActorId.TryParse(request.ActorId, out var id))
        {
            return default;
        }

        // r109: events reported synchronously by Actor.Spawn (the Spawned event) are buffered for
        // a staged follower and emitted when it is released onto the board, so observable spawn
        // events/ticks stay spread across the stagger window.
        _stagingEventsSink = request.Staged ? new List<ActorSceneEvent>() : null;
        try
        {
            var actor = Actor.Spawn(
                id,
                _catalog!,
                _assets.ReanimLibrary!,
                request.WorldX,
                request.WorldY,
                request.Row,
                column: 0,
                aiEnabled: request.AiEnabled,
                isPreview: request.IsPreview,
                host: this,
                idleAnimation: request.IdleAnimation,
                hideTracks: request.HideTracks,
                parent: _entityLayer,
                rollInitializeSpawnX: request.RollInitializeSpawnX,
                isFlagWave: request.IsFlagWave,
                previewPosition: request.PreviewPosition,
                zombieScale: request.ZombieScale,
                zombieHealthDivisor: request.ZombieHealthDivisor,
                groanPitchMin: request.GroanPitchMin,
                groanPitchMax: request.GroanPitchMax,
                bodyHealthOverride: request.BodyHealthOverride,
                previewPoolAppearance: request.PreviewPoolAppearance);
            var stagedEvents = _stagingEventsSink;
            _stagingEventsSink = null;
            actor.State.IsPreview = request.IsPreview;
            actor.State.AiEnabled = request.AiEnabled;
            if (request.LeftFacingShooter)
            {
                actor.State.LeftFacingShooter = true;
                actor.ApplyLeftFacingShooterVisual();
            }
            // R152 F-09: assign live mOnHighGround from the source board predicate at spawn.
            if (_host is LevelRuntime spawnRuntime)
            {
                actor.State.OnHighGround = actor.State.IsZombie
                    ? BoardGeometry.IsZombieOnHighGround(actor.State.X, actor.State.Row, spawnRuntime.Plan.Terrain)
                    : actor.State.IsPlant && BoardGeometry.IsHighGround(spawnRuntime.Plan.Terrain,
                        PlantStackRules.CellColumn(actor.State), actor.State.Row);
                actor.State.OnHighGroundUpdates++;
            }
            if (!string.IsNullOrEmpty(request.ImitaterTargetId))
            {
                actor.State.ImitaterTargetId = request.ImitaterTargetId;
                actor.State.IsImitaterCopy = request.IsImitaterCopy;
                if (!request.IsImitaterCopy && _catalog != null)
                {
                    var targetDef = _catalog.Plants.FirstOrDefault(x => string.Equals(x.LegacyId, request.ImitaterTargetId, StringComparison.OrdinalIgnoreCase));
                    if (targetDef != null)
                    {
                        actor.State.ImitaterTargetIsBasePlant = targetDef.Placement?.IsAquaticBase == true || targetDef.HasComponent("flowerPot");
                        actor.State.ImitaterTargetIsPumpkinPlant = targetDef.HasComponent("pumpkin");
                        actor.State.ImitaterTargetIsFlyingPlant = targetDef.PlantFlying;
                    }
                }
            }
            // r46 / critic-r45-a R45A-03: the preview position resolver (street-grid Y/X
            // jitter) runs inside Actor.Spawn before Actor.Bind, after this preview's
            // Zombie::Initialize draws. That resolved State is the only valid presentation
            // position: replace the request's pre-jitter WorldX/WorldY with State.X/Y here,
            // BEFORE ZIndex or any other presentation reads request.WorldY. ZIndex, Position,
            // SpawnRequests, the returned handle and events then all consume the same final
            // jittered Y, while the caller's draw order, RNG and final positions stay unchanged.
            request = request with { WorldX = actor.State.X, WorldY = actor.State.Y };
            if (request.IsPreview)
            {
                // r7b: do NOT force PlayBody(request.IdleAnimation) here. Actor.Bind already ran
                // ChooseIdle + ZombieActor.OnBound→ApplyIdleVariant, which plays the rolled
                // anim_idle / anim_idle2 at its rolled rate and start position; forcing
                // "anim_idle" again overwrote that roll and made every preview look identical.
                // R121: ordinary previews keep their final-Y bucket. Preview Bungee uses the
                // source GROUND-layer ordering (below every normal preview, root5/arms max7
                // vs ordinary min8); battle Bungee still takes BattleZIndex below.
                actor.ZIndex = ActorRenderOrderRules.PreviewZIndexFor(actor.State.IsBungeeZombie, actor.State.Y);
            }
            else
            {
                actor.ZIndex = ActorRenderOrderRules.BattleZIndex(actor.State);
                // r113: only a live (not staged) right-edge wave zombie starts fading here, and
                // only on the real 16:9 stage. Its spawn tick is elapsed 0 -> alpha 0.
                if (request.WaveEntranceFade && !request.Staged && actor.State.IsZombie && WidescreenStageActive)
                    actor.BeginWaveSpawnFade();
            }
            if (request.Staged)
            {
                // Created now (all RNG rolls/health already happened in the original trigger-tick
                // order) but dormant: no _Process visual sync, no bridge Tick, no snapshot, no
                // shadow, no request record. ReleaseStagedActor makes it a normal board member.
                actor.Visible = false;
                actor.SetProcess(false);
                _stagedActors[actor.Handle] = new StagedWaveActor
                {
                    Actor = actor,
                    Request = request with { Staged = false },
                    Events = stagedEvents ?? new List<ActorSceneEvent>(),
                };
                GD.Print($"LEVEL actor staged id={id} handle={actor.Handle} x={actor.State.X:F1} " +
                         $"y={actor.State.Y:F1} row={request.Row} ai={request.AiEnabled} tick={_host.Tick}");
                return new ActorSceneHandle((int)actor.Handle, id.ToString(), actor.State.X, actor.State.Y,
                    request.Row, request.AiEnabled);
            }
            _actors[actor.Handle] = actor;
            InvalidateActorLists();
            SyncBossBungeeLayer(); // R163: set BungeeAboveBoss + ZIndex for a Bungee spawned into a Boss board
            if (actor.State.IsPlant && !actor.State.IsPreview)
                SortPlantActorsBySourceRenderOrder();
            // v1.0.5: a normal render frame no longer repeats ApplyVisualState (100 Hz Tick
            // owns that state pass). Present the newly spawned/preview actor once now, after
            // all spawn-time state/ZIndex adjustments, so the pre-first-tick frame is valid
            // (initial animation pose, ink bounds, health-anchor placement). Staged actors
            // are already presented by ReleaseStagedActor's SyncVisualFrame.
            actor.SyncVisualFrame();
            // r44: wave requests carry RollInitializeSpawnX and therefore do not know their
            // X until ActorSimulation.Spawn has drawn it in the original RNG order. Record
            // the actually spawned state (rolled X/Y for waves, resolved jitter for previews /
            // explicit spawns) so SpawnRequests and the selftests observe real positions.
            _requests.Add(request);
            _activeCount = _actors.Count;
            GD.Print($"LEVEL actor spawned id={id} handle={actor.Handle} x={actor.State.X:F1} " +
                     $"y={actor.State.Y:F1} row={request.Row} ai={request.AiEnabled} preview={request.IsPreview} " +
                     $"variant={actor.State.Variant} speed={actor.State.Speed:F4} anim={actor.State.WalkAnimation}");
            return new ActorSceneHandle((int)actor.Handle, id.ToString(), actor.State.X, actor.State.Y,
                request.Row, request.AiEnabled);
        }
        catch (Exception exception)
        {
            _stagingEventsSink = null;
            GD.PrintErr($"LEVEL actor spawn failed id={request.ActorId}: {exception}");
            return default;
        }
    }

    // IActorStagedSpawnBridge ---------------------------------------------
    public int StagedActorCount => _stagedActors.Count;

    public bool ReleaseStagedActor(int handle)
    {
        if (!_stagedActors.Remove(handle, out var staged))
            return false;
        var actor = staged.Actor;
        if (_host == null || !GodotObject.IsInstanceValid(actor))
            return false;
        actor.Visible = true;
        actor.SetProcess(true);
        actor.State.AiEnabled = staged.Request.AiEnabled;
        // r113: r109 staged followers start their fade exactly at release, never at the trigger
        // tick while hidden. Release tick is elapsed 0 -> alpha 0.
        if (staged.Request.WaveEntranceFade && actor.State.IsZombie && WidescreenStageActive)
            actor.BeginWaveSpawnFade();
        actor.SyncVisualFrame();
        _actors[handle] = actor;
        _requests.Add(staged.Request);
        _activeCount = _actors.Count;
        InvalidateActorLists();
        foreach (var sceneEvent in staged.Events)
            _host.Report(sceneEvent);
        GD.Print($"LEVEL actor spawned id={actor.ActorId} handle={actor.Handle} x={actor.State.X:F1} " +
                 $"y={actor.State.Y:F1} row={staged.Request.Row} ai={staged.Request.AiEnabled} preview={staged.Request.IsPreview} " +
                 $"variant={actor.State.Variant} speed={actor.State.Speed:F4} anim={actor.State.WalkAnimation} released=1");
        return true;
    }

    public int StagedZombieWaveHealth(int handle)
    {
        if (!_stagedActors.TryGetValue(handle, out var staged) || !GodotObject.IsInstanceValid(staged.Actor))
            return 0;
        var state = staged.Actor.State;
        if (!state.IsZombie || !state.IsAlive || state.Definition.ExcludeFromWaveHealth)
            return 0;
        return ArmorHealth.WaveHealth(Math.Max(0, state.Health), Math.Max(0, state.HelmetHealth),
            Math.Max(0, state.ShieldHealth));
    }

    public void SetAiEnabled(ActorSceneHandle handle, bool enabled)
    {
        if (_actors.TryGetValue(handle.Id, out var actor))
            actor.SetAiEnabled(enabled);
    }

    public void SetPlantHighlight(int handle, bool highlighted)
    {
        if (_actors.TryGetValue(handle, out var actor) && GodotObject.IsInstanceValid(actor) && actor is PlantActor plant)
            plant.SetHighlighted(highlighted);
    }

    public void Remove(ActorSceneHandle handle)
    {
        if (!_actors.Remove(handle.Id, out var actor))
            return;
        InvalidateActorLists();
        if (GodotObject.IsInstanceValid(actor))
        {
            actor.PrepareForRemoval();
            actor.Remove();
            actor.QueueFree();
        }
        _activeCount = _actors.Count;
    }

    public void Tick(int tick)
    {
        _ = tick;
        _tickSnapshotCache = null;
        _anyMindControlledZombie = false;
        foreach (var candidate in _actors.Values)
        {
            if (GodotObject.IsInstanceValid(candidate) && candidate.State.IsZombie && candidate.State.MindControlled)
            {
                _anyMindControlledZombie = true;
                break;
            }
        }
        List<long>? finished = null;
        // R71 REVIEW11-MECH-03 / Board.cpp 4981-4995: every plant's Update (including the
        // OnBungeeState UpdateAbilities gate) runs BEFORE any zombie updates, regardless of
        // spawn/insertion order. Use a stable two-phase snapshot: plants in their existing
        // relative order first, then all non-plants (zombies keep their relative order). This
        // restores the source-catch tick: a newly planted Cabbage still ticks its cooldown
        // before the older Bungee's BungeeStealTarget sets OnBungeeState=1 later in the tick.
        // r141 4-5: iterate a snapshot so an explosion hook spawning actors into _actors is safe;
        // new actors still first tick on the next 100 Hz update.
        var tickSnapshot = _actors.ToArray();
        Actor[] orderedActors;
        if (!PreserveLegacyInsertionTickOrder)
        {
            // Source live board: stable two-phase plants then non-plants. Only the frozen r99
            // save-replay golden rig opts into the legacy insertion order; its expected digests
            // are a compatibility contract (docs/SAVE_COMPATIBILITY.md) and must not be rewritten
            // to hide the plant-first change. Real-window gameplay and all live probes use this.
            var twoPhase = new List<Actor>(tickSnapshot.Length);
            for (var oi = 0; oi < tickSnapshot.Length; oi++)
                if (tickSnapshot[oi].Value.State.IsPlant) twoPhase.Add(tickSnapshot[oi].Value);
            for (var oi = 0; oi < tickSnapshot.Length; oi++)
                if (!tickSnapshot[oi].Value.State.IsPlant) twoPhase.Add(tickSnapshot[oi].Value);
            orderedActors = twoPhase.ToArray();
        }
        else
        {
            // Frozen r99 golden replay compatibility: the golden rig predates the source
            // plant-first fix; its recorded behavior hashes use this legacy order.
            orderedActors = new Actor[tickSnapshot.Length];
            for (var oi = 0; oi < tickSnapshot.Length; oi++) orderedActors[oi] = tickSnapshot[oi].Value;
        }
        foreach (var actor in orderedActors)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var handle = actor.Handle;
            actor.Tick(this);
            if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead || actor.State.RemoveRequested)
            {
                _dyingTicks.TryGetValue(handle, out var ticks);
                _dyingTicks[handle] = ticks + 1;
                // Z_01 owns the source death timeline (death clip + 100-tick mZombieFade);
                // it asks for removal itself. Legacy actors keep the old 200-tick fallback.
                var remove = actor.State.RemoveRequested;
                if (!remove)
                {
                    var limit = actor.State.HasOriginalDeathTimeline ? 600 : 200;
                    // r116 3-7: ZOMBONI DAMAGE_SPIKE dying keeps Phase=Dying for the source 280-tick
                    // wheelie countdown (Zombie.cpp 9258-9276) before RemoveRequested is set; do not
                    // let the legacy 200-tick fallback drop it at tick 201.
                    if (actor.State.ZamboniSpikeDeathActive || actor.State.CatapultSpikeDeathActive)
                        limit = 600;
                    remove = ticks > limit;
                }
                if (remove)
                    (finished ??= new List<long>()).Add(handle);
            }
        }
        // R50: a Bungee-held plant may tick BEFORE its carrier (older handle); its visual sync
        // would use the previous tick's carrier altitude. Source draws after all board updates,
        // so re-sync held plants once after the whole actor pass to remove the one-tick/8px lag.
        foreach (var actor in _actors.Values)
        {
            if (GodotObject.IsInstanceValid(actor) && actor.State.IsPlant && actor.State.OnBungeeState != 0)
                actor.SyncVisualFrame();
        }
        if (_pendingSummons.Count > 0)
        {
            foreach (var summoned in _pendingSummons)
            {
                if (GodotObject.IsInstanceValid(summoned))
                {
                    // v1.0.24: summoning components may still be modifying the pending actor
                    // after SpawnSummonedZombie's initial presentation (e.g. Boss SpawnBungees
                    // picks the final target cell/row and Altitude right after the call). Present
                    // once more at the same-tick promotion, after every caller override, so no
                    // stale pre-target/pre-altitude position or label can render for a frame.
                    summoned.SyncVisualFrame();
                    _actors[summoned.Handle] = summoned;
                }
            }
            _pendingSummons.Clear();
            _activeCount = _actors.Count;
            InvalidateActorLists();
        }
        if (finished != null)
        {
            foreach (var handle in finished)
            {
                if (_actors.Remove(handle, out var actor) && GodotObject.IsInstanceValid(actor))
                {
                    // R52: source BungeeDie runs from DieNoLoot at the actual removal (Zombie.cpp
                    // 7441-7444), after any dying timeline; bridge removal is the port equivalent.
                    // Idempotent (BungeeCleanupDone); instant DieNoLoot already ran it earlier.
                    BungeeComponent.CleanupOnDeath(actor.State, this);
                    // Manual sibling limb particles (normal DropArm/DropHead) must not
                    // freeze when their owner leaves via DieNoLoot/ash in this same tick.
                    actor.PrepareForRemoval();
                    actor.QueueFree();
                }
                _dyingTicks.Remove(handle);
            }
            _activeCount = _actors.Count;
            InvalidateActorLists();
        }
        // r10: mower DropHead/DropArm particles live in the app particle system, not on
        // the actor, and update once per 100 Hz board tick. Advance tick-driven limb
        // particles at the end of every bridge tick so the spawn tick renders age 1
        // (PvzpParticleEmitter::SpawnParticle's immediate UpdateParticle) and a frame that
        // consumes several ticks never leaves them one frame behind.
        SyncTickDrivenLimbParticles(tick);
        SyncBossBungeeLayer();
    }

    /// <summary>R163 user rule: on a board that has a Zomboss, flag every Bungee so all its
    /// composite layers use ActorRenderOrderRules.BungeeOverBossZ (the free 500..549 band above
    /// the Boss actor's whole z, 210 for its row-2 slot). Re-evaluated after every 100 Hz tick
    /// and after spawn/removal so the relation holds in every Bungee phase and clears when the
    /// Boss leaves the board.</summary>
    public bool BossOnBoard { get; private set; }

    private void SyncBossBungeeLayer()
    {
        var boss = false;
        foreach (var candidate in _actors.Values)
        {
            if (GodotObject.IsInstanceValid(candidate) && candidate.State.IsBossZombie &&
                !candidate.State.RemoveRequested)
            {
                boss = true;
                break;
            }
        }
        BossOnBoard = boss;
        foreach (var candidate in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(candidate)) continue;
            var state = candidate.State;
            if (!state.IsBungeeZombie) continue;
            if (state.BungeeAboveBoss == boss) continue;
            state.BungeeAboveBoss = boss;
            candidate.ZIndex = ActorRenderOrderRules.BattleZIndex(state);
        }
    }

    private void HookTickDrivenChildren(Node2D? layer)
    {
        if (_tickDrivenChildrenLayer is not null)
        {
            if (GodotObject.IsInstanceValid(_tickDrivenChildrenLayer))
            {
                _tickDrivenChildrenLayer.ChildEnteredTree -= OnTickDrivenChildrenChanged;
                _tickDrivenChildrenLayer.ChildExitingTree -= OnTickDrivenChildrenChanged;
            }
            _tickDrivenChildrenLayer = null;
        }
        _tickDrivenChildren = null;
        _tickDrivenChildrenLayer = layer;
        if (layer is not null)
        {
            layer.ChildEnteredTree += OnTickDrivenChildrenChanged;
            layer.ChildExitingTree += OnTickDrivenChildrenChanged;
        }
    }

    private void OnTickDrivenChildrenChanged(Node node) => _tickDrivenChildren = null;

    // r102: the zombie/plant membership lists depend only on _actors / _pendingSummons
    // membership (IsZombie/IsPlant/IsPreview are fixed for an actor's lifetime), so every
    // membership mutation drops both cached lists. A dropped list is never mutated again.
    private void InvalidateActorLists()
    {
        _zombieInstancesCache = null;
        _plantInstancesCache = null;
        var torchwoodCount = 0;
        foreach (var actor in _actors.Values)
        {
            if (GodotObject.IsInstanceValid(actor) && actor.State.Definition.HasComponent("torchwood"))
                torchwoodCount++;
        }
        _torchwoodComponentActorCount = torchwoodCount;
    }

    private void SyncTickDrivenLimbParticles(int tick)
    {
        if (_entityLayer is null)
            return;
        // r102: GetChildren() builds a fresh managed array every tick. Cache the direct
        // children that this loop can act on and rebuild the cache only when the entity
        // layer's child set changes (signals above). Iteration order is the layer's order.
        var children = _tickDrivenChildren;
        if (children is null)
        {
            children = new List<Node>(_entityLayer.GetChildCount());
            foreach (var child in _entityLayer.GetChildren())
            {
                if (child is LimbParticleNode or ParticleEffectNode or AshCorpseNode)
                    children.Add(child);
            }
            _tickDrivenChildren = children;
        }
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            if (child is LimbParticleNode { ManualStep: false } particle && GodotObject.IsInstanceValid(particle))
                particle.SyncToHostTick(tick);
            else if (child is ParticleEffectNode effect && GodotObject.IsInstanceValid(effect))
                effect.SyncToHostTick(tick);
            else if (child is AshCorpseNode corpse && GodotObject.IsInstanceValid(corpse))
                corpse.SyncToHostTick(tick);
        }
    }

    public void Clear()
    {
        foreach (var actor in _actors.Values)
        {
            if (GodotObject.IsInstanceValid(actor))
                actor.QueueFree();
        }
        foreach (var staged in _stagedActors.Values)
        {
            if (GodotObject.IsInstanceValid(staged.Actor))
                staged.Actor.QueueFree();
        }
        _stagedActors.Clear();
        _stagingEventsSink = null;
        _actors.Clear();
        _pendingSummons.Clear();
        _dyingTicks.Clear();
        _requests.Clear();
        _activeCount = 0;
        _snapshotCache = null;
        _anyMindControlledZombie = false;
        InvalidateActorLists();
        ClearHealthOverlayLabels();
        HookTickDrivenChildren(null);
        _entityLayer = null;
        _host = null;
        _groundShadows = null;
    }

    // IActorHost -----------------------------------------------------------------
    public int TickValue => _host?.Tick ?? 0;
    int IActorHost.Tick => _host?.Tick ?? 0;
    int IActorHost.MainCounter => _host is LevelRuntime runtime ? runtime.BattleTick : 0;
    public bool BattlePhaseActive => _host is not LevelRuntime runtime || runtime.Phase == LevelPhase.Battle;
    /// <summary>v1.1.0 G01: 1051 Plant::Update 2880-2884 keeps on-board plants ticking during
    /// SCENE_LEVEL_INTRO only for Wall-nut Bowling. The host flag is the same runtime mode used
    /// by source IsWallnutBowlingLevel().</summary>
    public bool IsWallnutBowlingLevel => _host is LevelRuntime runtime && runtime.WallnutBowlingActive;
    public void PlaySampleSfx(string id, float volumeDb = 0f)
    {
        if (_host is LevelRuntime runtime) runtime.Audio.PlaySfx(id, volumeDb);
    }
    public void BossDeathStarted(ActorInstance boss)
    {
        if (_host is LevelRuntime runtime) runtime.OnBossDeathStarted(boss);
    }
    public bool IsNight => _host is LevelRuntime runtime
        ? runtime.Plan.IsStageNight
        : _host is { } host && BoardGeometry.StageIsNight(host.Layout.Terrain);
    /// <summary>r116: pool water rows for the zombie waterline clip (Pool rows 2,3 only).</summary>
    public bool IsWaterRow(int row) => _host is { } host && host.Layout.IsWaterRow(row);
    /// <summary>r94: original mApp-&gt;mGameScene == SCENE_ZOMBIES_WON gate for DrawDancerReanim.</summary>
    public bool ZombiesWonScene =>
        _host is LevelRuntime { HouseEntryActive: true } ||
        _host is LevelRuntime { Phase: LevelPhase.Lost };
    public Mt19937 Rng => _host?.Rng ?? new Mt19937(1);
    public int RowCount => _host?.Layout.Rows ?? 5;
    public TerrainKind Terrain => _host?.Layout.Terrain ?? TerrainKind.Day;
    /// <summary>R163 original Board::mLevel (0-based): LevelPlan.Index is the 1-based adventure index.</summary>
    public int OriginalLevelIndex => _host is LevelRuntime runtime ? runtime.Plan.Index - 1 : -1;

    /// <summary>v1.0.16: 1051 LawnApp::IsFinalBossLevel; Boss.Enabled is the final Boss data
    /// (5-10 adventure / final boss challenge), false for ordinary 5-5 BungeeBlitz.</summary>
    public bool IsFinalBossLevel => _host is LevelRuntime bossRuntime && bossRuntime.IsBossLevelActive;
    /// <summary>v1.0.16: original Board::GetBossZombie for Bungee DrawBungeeCord top clip.</summary>
    public ActorInstance? FindBossZombie()
    {
        if (_host is LevelRuntime bossRuntime && bossRuntime.BossHandle != 0)
            return TryGetActorState((int)bossRuntime.BossHandle);
        return null;
    }

    /// <summary>Board::CountZombiesOnScreen: living, headed, not mind-controlled, on-board zombies.</summary>
    public int ZombiesOnScreenCount
    {
        get
        {
            var count = 0;
            foreach (var actor in _actors.Values)
            {
                if (!GodotObject.IsInstanceValid(actor))
                    continue;
                var state = actor.State;
                if (state.IsZombie && !state.IsPreview && state.IsAlive && !state.HeadDropped)
                    count++;
            }
            return count;
        }
    }

    /// <summary>Force one live actor's presentation pass after a late-tick state write.
    /// EN1051 Challenge::UpdateBeghouled runs after Plant::Animate and its hint countdown is read by
    /// the same tick's draw; Bridge.Tick already ran this tick, so the Beghouled hint calls this to
    /// make mEatenFlashCountdown=300 visible on the trigger tick instead of one tick later.</summary>
    public bool RefreshActorVisual(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor)) return false;
        actor.ApplyVisualState();
        return true;
    }

    /// <summary>Generic relation lookup used by dancer/backup components (living or pending summoned actors).</summary>
    public ActorInstance? FindActor(long handle)
    {
        if (_actors.TryGetValue(handle, out var actor) && GodotObject.IsInstanceValid(actor) && actor.State.IsAlive)
            return actor.State;
        foreach (var pending in _pendingSummons)
        {
            if (pending.Handle == handle && GodotObject.IsInstanceValid(pending) && pending.State.IsAlive)
                return pending.State;
        }
        return null;
    }

    /// <summary>r118 A-09: BobsledBurn/BobsledDie must find team members while burned, when
    /// IsAlive is false (PHASE_ZOMBIE_BURNED counts as dead/dying in the source).</summary>
    public ActorInstance? FindTeamActor(long handle)
    {
        if (_actors.TryGetValue(handle, out var actor) && GodotObject.IsInstanceValid(actor) &&
            !actor.State.RemoveRequested)
            return actor.State;
        foreach (var pending in _pendingSummons)
            if (pending.Handle == handle && GodotObject.IsInstanceValid(pending) && !pending.State.RemoveRequested)
                return pending.State;
        return null;
    }

    /// <summary>r54 ice-shroom IceZombies: all on-board zombies in board (spawn) order, including
    /// pending summoned backup dancers that were appended to the original mZombies list.</summary>
    public IReadOnlyList<ActorInstance> ZombieInstances => EnsureZombieInstances();

    private List<ActorInstance> EnsureZombieInstances()
    {
        // r102: rebuild only after a membership change (all _actors/_pendingSummons
        // mutations invalidate the cached lists). The cached list is never modified afterwards,
        // so a reference retained across a membership change still sees its old snapshot.
        var cached = _zombieInstancesCache;
        if (cached != null)
            return cached;
        var list = new List<ActorInstance>(_actors.Count + _pendingSummons.Count);
        foreach (var actor in _actors.Values)
            if (GodotObject.IsInstanceValid(actor) && actor.State.IsZombie && !actor.State.IsPreview)
                list.Add(actor.State);
        foreach (var pending in _pendingSummons)
            if (GodotObject.IsInstanceValid(pending) && pending.State.IsZombie && !pending.State.IsPreview)
                list.Add(pending.State);
        _zombieInstancesCache = list;
        return list;
    }

    /// <summary>r102: plant member list in 1051 Board::mPlants append order (monotonic actor
    /// Handle); the dictionary iteration order is not safe after upgrade removals/free-slot
    /// reuse. Rebuilt only when membership changes.</summary>
    private List<ActorInstance> EnsurePlantInstances()
    {
        var cached = _plantInstancesCache;
        if (cached != null)
            return cached;
        var list = new List<ActorInstance>(_actors.Count);
        foreach (var actor in _actors.Values)
            if (GodotObject.IsInstanceValid(actor) && actor.State.IsPlant)
                list.Add(actor.State);
        // 1051 Board::mPlants is APPEND order (Plant::Die removes, AddPlant appends). _actors is
        // a Dictionary: an upgrade removes the old plant, and the next plant inserted (e.g. a
        // Pumpkin in the same cell) reuses that freed entry, so dictionary enumeration can put
        // the later plant first. Actor handles are Interlocked.Increment monotonic, therefore
        // ascending Handle is the true board append order. Gargantuar/REDEYE SMASH's
        // FindPlantTarget(CHEW) needs it: Spikerock planted before a later Pumpkin is the first
        // qualifying target (1051 Zombie.cpp 2086-2101 / Plant.cpp 649-652 IsSpiky early return).
        list.Sort((a, b) => a.Handle.CompareTo(b.Handle));
        _plantInstancesCache = list;
        return list;
    }

    /// <summary>
    /// r102 IActorHost override: same rules and board order as
    /// ZombieMeleeRules.TryFindFoodTarget(actor, ZombieInstances, out target), reading the
    /// cached zombie list directly (no IReadOnlyList interface dispatch per candidate and
    /// no re-checks for facts that list membership already guarantees: non-null, valid,
    /// IsZombie, !IsPreview).
    /// </summary>
    public bool TryGetZombieFoodTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        if (actor is null || !actor.IsZombie)
            return false;
        // Opposite mind-control state is required for a rival food target. With no charmed
        // zombie on the board (the common case) no actor can have an opposite-state rival.
        if (!_anyMindControlledZombie)
            return false;
        var zombies = EnsureZombieInstances();
        for (var i = 0; i < zombies.Count; i++)
        {
            var other = zombies[i];
            if (ReferenceEquals(other, actor) || !other.IsAlive || other.IsPreview)
                continue;
            if (other.Row != actor.Row || other.MindControlled == actor.MindControlled)
                continue;
            var overlap = ZombieMeleeRules.HorizontalOverlap(actor, other);
            if (overlap < 20f && !(overlap >= 0f && other.IsEating))
                continue;
            target = new ActorTarget(other.Handle, other.ActorId, other.X, other.Y, other.Row, other.Health,
                other.Definition, other.CanBeEaten, other.Sleeping);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Original Zombie::SummonBackupDancer → Board::AddZombie(backup, wave) then overwrite
    /// row/x/altitude/phase/relatedLeader. The actor's normal Initialize RNG draws are consumed
    /// (variant, x roll, groan, walker speed/variant) and the explicit X replaces the rolled one.
    /// Returns 0 when the row cannot hold zombies or the id is unknown.
    /// </summary>
    /// <summary>R164 IActorHost: Board::RowCanHaveZombieType for a component summon (same
    /// predicate as the wave row picker; the host runtime owns the level's PlayableRows).</summary>
    public bool RowCanHaveZombieType(string actorId, int row) =>
        _host is LevelRuntime runtime
            ? runtime.RowCanHaveZombieTypeForSummon(actorId, row)
            : row >= 0 && row < RowCount;

    public long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot)
    {
        if (!RendersVisuals || _host == null || _entityLayer == null || _catalog == null ||
            _assets.ReanimLibrary == null)
            return 0;
        if (leader is null || row < 0 || row >= RowCount)
            return 0;
        if (!ActorId.TryParse(actorId, out var id) || !_catalog.TryGet(id, out _))
            return 0;
        try
        {
            // r119: normal/summoned Initialize samples mPosY from Board::GetPosYBasedOnRow(mPosX+40,row).
            // v1.2.2: source SummonBackupDancer (Zombie.cpp 2787-2788) overwrites mPosY with
            // THIS->GetPosYBasedOnRow(theRow): the leader X+40 and leader type offset (Dancer=0),
            // not the backup slot X. Other summoners keep their own X-based Initialize Y here;
            // type offsets (Pogo/Balloon) are re-applied to the override below.
            var y = !string.IsNullOrEmpty(leader.Definition.Dancer?.SummonActorId) &&
                    string.Equals(actorId, leader.Definition.Dancer.SummonActorId, StringComparison.OrdinalIgnoreCase)
                ? GetZombieRowY(leader.X, row) + leader.RowYOffset
                : GetZombieRowY(x, row);
            var actor = Actor.Spawn(id, _catalog, _assets.ReanimLibrary, x, y, row, column: 0,
                aiEnabled: true, isPreview: false, host: this, handle: 0, idleAnimation: null,
                hideTracks: null, parent: _entityLayer, rollInitializeSpawnX: true,
                isFlagWave: false, previewPosition: null, relatedLeaderHandle: leader.Handle,
                summonSlot: slot);
            // The post-Initialize placement overrides mPosX, and mPosY only where the source
            // caller does. Actor.Spawn already applied OnSpawn RowYOffset to its Initialize Y;
            // re-apply the same persistent type offset after this explicit Y override so POGO
            // (-16) and BALLOON (-30) cannot lose their source GetPosYBasedOnRow offset.
            var finalY = y + actor.State.RowYOffset;
            actor.State.X = x;
            actor.State.Y = finalY;
            actor.Position = new Vector2(x, finalY);
            actor.SyncVisualFrame();
            _pendingSummons.Add(actor);
            InvalidateActorLists();
            _requests.Add(new ActorSpawnRequest(actorId, x, finalY, row, true, false, string.Empty,
                Array.Empty<string>(), false, false, null));
            GD.Print($"LEVEL actor summoned id={id} handle={actor.Handle} leader={leader.Handle} " +
                     $"slot={slot} row={row} x={x:F1}");
            return actor.Handle;
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL actor summon failed id={actorId}: {exception}");
            return 0;
        }
    }

    /// <summary>R163 IActorHost: Board::PickRowForNewZombie(theZombieType) for a component
    /// summoner (Zombie::BossSpawnAttack 9813 passes ZOMBIE_NORMAL). LevelRuntime routes it
    /// to the shared WaveRowPicker (same array/counters as normal waves, 0.01 mower-loss
    /// weights included). A bridge without a LevelRuntime keeps a uniform fallback.</summary>
    public int PickRowForNewZombie(string zombieActorId) =>
        _host is LevelRuntime runtime ? runtime.PickRowForNewZombie(zombieActorId) : Rng.NextBelow(RowCount);

    /// <summary>R163 IActorHost: Zombie::UpdateBossFireball (Zombie.cpp 10152-10161). Runs
    /// after SquishAllInSquare; squishes only the mower(s) in the fireball row whose mPosX
    /// lies strictly in (fireballX, fireballX+50). Does not write the mower-loss wave.</summary>
    public int BossFireballMowerRequest(ActorInstance source, int row, float fireballX)
    {
        _ = source;
        return _host is LevelRuntime runtime ? runtime.SquishMowersInBossFireball(row, fireballX) : 0;
    }

    /// <summary>
    /// Board zombie-list size read by Zombie::UpdatePlaying 0x52b34a..0x52b35c for the
    /// ambient groan chance Rand(size)==0. Every non-preview zombie still in the board
    /// list counts, including a dying actor whose removal timeline has not finished
    /// (original mZombies.mSize keeps dying zombies until they are removed).
    /// </summary>
    public int OnBoardZombieCount
    {
        get
        {
            var count = 0;
            foreach (var actor in _actors.Values)
            {
                if (GodotObject.IsInstanceValid(actor) && actor.State.IsZombie && !actor.State.IsPreview)
                    count++;
            }
            return count;
        }
    }

    /// <summary>
    /// Board::HasLevelAwardDropped (local 0x413a40): the award is falling/collecting or
    /// the level has been won. Ambient groans skip playing and do not reset the counter.
    /// </summary>
    /// v1.0.28: delegate to the runtime property, which also includes the survival
    /// 500-tick stage-clear window (1051 mLevelAwardSpawned || mNextSurvivalStageCounter).
    public bool HasLevelAwardDropped =>
        _host is LevelRuntime runtime && runtime.HasLevelAwardDropped;
    public bool IsFinalWaveStarted => _host is LevelRuntime runtime && runtime.WaveIndex >= runtime.WaveCount;
    public bool LastStandPreparationActive =>
        _host is LevelRuntime runtime && runtime.IsLastStandMode && !runtime.LastStandOnslaughtActive;
    public void BossDefeated(ActorInstance boss) { if (_host is LevelRuntime runtime) runtime.OnBossDefeated(boss); }
    public void KillOtherZombiesForBoss(long bossHandle)
    {
        foreach (var id in _actors.Keys.ToArray())
        {
            if (id == bossHandle || !_actors.TryGetValue(id, out var actor) || !GodotObject.IsInstanceValid(actor)) continue;
            var state = actor.State;
            if (!state.IsZombie || state.IsPreview || !state.IsAlive) continue;
            // Zombie::DieWithLoot -> Zombie::BossDie for another live boss: that boss also
            // destroys its own active fire/ice ball (Zombie.cpp 10466-10494). Clear it before
            // the forced removal so a second boss cannot leave a ball in flight.
            state.GetComponent<BossComponent>()?.ClearOnBossBoardWipe();
            ActorSimulation.DieNoLoot(state, this);
        }
    }
    public void MarigoldCoinRequest(ActorInstance source, bool gold)
    {
        if (_host is not LevelRuntime runtime) return;
        _ = runtime.SpawnCoinForTest(gold ? CoinKind.Gold : CoinKind.Silver, (int)source.X, (int)source.Y, CoinSpawnMotion.Coin);
    }

    /// <summary>r94 IActorHost: a real backup actor was summoned; the runtime owns the
    /// row-layered PARTICLE_DANCER_RISE state (same 100 Hz row particle pool as grave rise).</summary>
    public void BackupDancerSummoned(ActorInstance leader, ActorInstance backup)
    {
        _ = leader;
        if (_host is LevelRuntime runtime && backup is not null)
            runtime.RequestDancerRiseParticle(backup);
    }

    /// <summary>r119: original Zombie::GetPosYBasedOnRow at mPosX=0. The old rowTop-40</summary>
    public float GetRowY(int row) => GetZombieRowY(0f, row);

    /// <summary>r119: original Zombie::GetPosYBasedOnRow(theRow) samples Board::GetPosYBasedOnRow</summary>
    public float GetZombieRowY(float zombiePosX, int row)
    {
        var layout = _host?.Layout ?? new BoardLayout(TerrainKind.Day, 5);
        var clamped = Math.Clamp(row, 0, layout.Rows - 1);
        // r119: mPosY = Board::GetPosYBasedOnRow(mPosX + 40, row) - 30. The old rowTop-40
        // constant was 10 px too high on every flat row and ignored the roof slope entirely.
        return BoardGeometry.GetZombiePosYBasedOnRow(zombiePosX, clamped, layout.Terrain);
    }

    /// <summary>r116 3-2: real board cell origin for Plant::UpdateSquash GridToPixelX/Y.</summary>
    public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);

    public int GetGridPixelY(int column, int row)
    {
        var layout = _host?.Layout ?? new BoardLayout(TerrainKind.Day, 5);
        var clamped = Math.Clamp(row, 0, layout.Rows - 1);
        return BoardGeometry.GridToPixelY(column, clamped, layout.Terrain);
    }

    /// <summary>
    /// r135: live head-mouth query for ShooterComponent's edge-lane compensation pea. Reads
    /// the actual ActorSprite: the attached head ReanimPlayer's current shoot pose track centre
    /// (mouthTrack of that reanim.attachmentLayers entry) under the body attach overlay,
    /// scaled/offset to actor-root-local exactly like the Peashooter muzzle. False for actors
    /// without a visual or without a mouthTrack so bare/headless hosts keep the original origin.
    /// </summary>
    public bool TryGetHeadMouthPoint(ActorInstance actor, int headLayerIndex, out ActorPoint point)
    {
        point = default;
        if (!_actors.TryGetValue(actor.Handle, out var node) || !GodotObject.IsInstanceValid(node))
            return false;
        var sprite = node.Sprite;
        if (sprite is null || !GodotObject.IsInstanceValid(sprite))
            return false;
        if (!sprite.TryGetHeadMouthLocal(headLayerIndex, out var mouth))
            return false;
        point = new ActorPoint(mouth.X, mouth.Y);
        return true;
    }

    /// <summary>W4: live Zombie::GetTrackPosition world point for the body reanim's track
    /// centre (stick break particle, Magnet-shroom item origins). Reads the live ActorSprite
    /// body pose through Actor.TryGetBodyTrackCenterStageWorld; false when unbound/absent.</summary>
    public bool TryGetActorTrackCenter(ActorInstance actor, string track, out ActorPoint point)
    {
        point = default;
        if (!_actors.TryGetValue(actor.Handle, out var node) || !GodotObject.IsInstanceValid(node))
            return false;
        if (!node.TryGetBodyTrackCenterStageWorld(track, out var world))
            return false;
        point = new ActorPoint(world.X, world.Y);
        return true;
    }

    /// <summary>v1.0.21 ZomBotany: Actor.X/Y + raw body track translation (no overlay / no half-cel).</summary>
    public bool TryGetActorTrackOrigin(ActorInstance actor, string track, out ActorPoint point)
    {
        point = default;
        if (!_actors.TryGetValue(actor.Handle, out var node) || !GodotObject.IsInstanceValid(node))
            return false;
        if (!node.TryGetBodyTrackOriginStageWorld(track, out var world))
            return false;
        point = new ActorPoint(world.X, world.Y);
        return true;
    }

    /// <summary>
    /// r136: centre of the projectile sprite relative to its logical (X,Y). Uses the same
    /// resolved texture as LevelProjectileLayer (ProjectileDefinition.Image, falling back to
    /// ProjectilePea.png) and the exact BattleProjectile subclass the spawn request produces,
    /// calling BattleProjectile.ResolveDraw(textureWidth, textureHeight) at the origin. For the
    /// PEA 28x28 straight cel the frame is (0,0,28,28) -> (14,14); nothing is hardcoded, so any
    /// future straight projectile size/placement follows its own definition + ResolveDraw.
    /// </summary>
    public bool TryGetProjectileDrawCenterOffset(ProjectileDefinition projectile, out ActorPoint offset)
    {
        offset = default;
        if (projectile is null)
            return false;
        var texture = string.IsNullOrWhiteSpace(projectile.Image) ? null : _assets.Texture(projectile.Image);
        texture ??= _assets.Texture("ProjectilePea.png");
        if (texture is null)
            return false;
        var sample = BattleProjectile.Create(0, projectile, 0f, 0f, 0,
            0f, projectile.Damage > 0 ? projectile.Damage : 1, 0f, false, projectile.RangeFlags);
        var frame = sample.ResolveDraw(texture.GetWidth(), texture.GetHeight());
        offset = new ActorPoint(frame.X + frame.Width * 0.5f, frame.Y + frame.Height * 0.5f);
        return true;
    }

    public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            if (!ZombieAttackRules.TargetRowMatches(other.State.Row, other.State.IsBossZombie, actor.Row) ||
                other.State.X < actor.X - 20f)
                continue;
            // r60: legacy nearest-target query uses default ground reach; production shooters/
            // fume now call TryGetZombieTargetInAttackSpan with their own data flags.
            if (!CombatEligibility.EffectedByDamage(other.State, DamageRangeFlags.Ground))
                continue; // EffectedByDamage: no Vaulting, no Hypno-charmed zombie
            if (best == null || other.State.X < best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health, best.Definition);
        return true;
    }

    /// <summary>
    /// r60 original Plant::FindTargetZombie for ranged plant weapons (GetPlantAttackRect):
    /// scans EVERY live same-row zombie, requires EffectedByDamage(rangeFlags), then tests
    /// GetRectOverlap(attackRect, zombie body rect) &gt;= 0. The body rect is the zombie's
    /// data ZombieBodySpan (ordinary [zX+36,zX+78], Football [zX+50,zX+107]). Highest weight
    /// is -aZombieRect.mX so the leftmost qualifying zombie wins.
    /// Headless zombies remain valid (the original only skips them for mine/chomper/tanglekelp).
    /// Geometry is horizontal only: every same-row zombie shares the flat row top (mY), so the
    /// 80px tall attack rect and the 115px body rect always overlap vertically on this terrain.
    /// </summary>
    public bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
        DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            // R162 B: Plant::FindTargetZombie 4783-4786 — boss row deviation is forced to 0.
            if (!ZombieAttackRules.TargetRowMatches(other.State.Row, other.State.IsBossZombie, actor.Row))
                continue;
            if (!CombatEligibility.EffectedByDamage(other.State, rangeFlags))
                continue;
            if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, other.State.X,
                    ZombieBodySpan.From(other.State)))
                continue;
            if (best == null || other.State.X < best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
            best.Definition, best.CanBeEaten, best.Sleeping);
        return true;
    }

    /// <summary>
    /// Generic row-area damage (Fume-shroom): every living zombie of the source row whose
    /// body rect has strictly positive horizontal overlap with [AttackLeft, AttackRight].
    /// Each hit goes through ApplyDamageToActor with the spec's flags, so Fume's 0b10
    /// HitsShieldAndBody reduces shield and body/helmet by the same 20 damage.
    /// </summary>
    public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec)
    {
        return RowAreaDamageRequest(source, in spec, null);
    }

    /// <summary>
    /// r60 per-victim ordering overload. Plant::DoRowAreaDamage loops the board zombie list
    /// (spawn order here: SnapshotActors walks _actors insertion order), calls TakeDamage for
    /// each eligible same-row strict-overlap zombie, then plays FOLEY_SPLAT immediately. The
    /// onHit callback fires right after each ApplyDamageToActor so the splat cue interleaves
    /// with the damage exactly like the original loop; FOLEY_FUME is played later by Fire().
    /// </summary>
    public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec, Action? onHit)
    {
        if (source is null)
            return 0;
        var row = spec.Row;
        var hits = 0;
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive ||
                !ZombieAttackRules.TargetRowMatches(snapshot.Row, snapshot.IsBoss, spec.Row))
                continue;
            if (!snapshot.EffectedByDamage(spec.RangeFlags))
                continue;
            if (!RowAreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Row, snapshot.Body, snapshot.IsBoss))
                continue;
            ApplyDamageToActor(snapshot.Handle, spec.Damage, spec.Kind, spec.Flags);
            hits++;
            onHit?.Invoke();
        }
        return hits;
    }

    /// <summary>
    /// r116 3-2 Plant::DoSquashDamage (Plant.cpp:1405-1423): one pass over the board zombie
    /// list in spawn order, same row, EffectedByDamage(rangeFlags=13), signed overlap against
    /// the current attack rect strictly greater than the per-victim threshold (football -20,
    /// others 0), then TakeDamage(1800, flags 0x12) through the ordinary flags-aware pipeline.
    /// Returns the number of victims that matched and were sent through ApplyDamageToActor.
    /// </summary>
    public int SquashDamageRequest(ActorInstance source, in SquashDamageSpec spec)
    {
        if (source is null || spec.Damage <= 0 || spec.AttackRight <= spec.AttackLeft)
            return 0;
        var hits = 0;
        var zombies = EnsureZombieInstances();
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            if (!SquashTargetRules.HitsForDamage(in spec, zombie))
                continue;
            ApplyDamageToActor((int)zombie.Handle, spec.Damage, DamageKind.Normal, spec.Flags);
            hits++;
        }
        return hits;
    }

    /// <summary>
    /// UpdateScaredyShroom threat scan: living zombies within |row-actor.Row| &lt;= rowSpan
    /// whose GetZombieRect overlaps the inclusive circle (center, radius) by
    /// GetCircleRectOverlap. Uses the zombie's data body rect (ZombieBodySpan: Football
    /// 50/57) and ignores the result ordering (the original only needs the boolean).
    /// </summary>
    public bool TryGetZombieNearPoint(ActorInstance actor, float centerX, float centerY,
        float radiusPixels, int rowSpan, out ActorTarget target)
    {
        target = default;
        ActorInstance? found = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            // R162 B follow-up (extra same-class parity): UpdateScaredyShroom (Plant.cpp
            // 1313-1320) uses aDiffY = boss ? 0 : row-actorRow; the boss is waived across rows.
            var threatRowDiff = other.State.IsBossZombie ? 0 : other.State.Row - actor.Row;
            if (Math.Abs(threatRowDiff) > Math.Max(0, rowSpan))
                continue;
            // r60: Scaredy threat scan = default ground weapon reach; CombatEligibility
            // excludes Vaulting (IN_VAULT) and mind-controlled zombies exactly like
            // Zombie::EffectedByDamage(1).
            if (!CombatEligibility.EffectedByDamage(other.State, DamageRangeFlags.Ground))
                continue;
            if (!ExplosionGeometry.OverlapsZombieBody(centerX, centerY, radiusPixels, other.State.X,
                    other.State.Y, ZombieBodySpan.From(other.State), other.State.Altitude))
                continue;
            if (found == null || other.State.Handle < found.Handle)
                found = other.State;
        }
        if (found == null)
            return false;
        target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y,
            found.Row, found.Health, found.Definition, found.CanBeEaten, found.Sleeping);
        return true;
    }

    /// <summary>
    /// Original Plant::FindTargetZombie for point-blank attack rects (r40 P_05). Scans every
    /// same-row living headed zombie, not only the shooter-nearest query above. Horizontal
    /// GetRectOverlap is [attackLeft,attackRight] vs the zombie's data body rect
    /// ([zX+36,zX+78] default, Football [zX+50,zX+107]); a zombie in ActorPhase.Attacking
    /// (mIsEating) widens the allowance by eatingExtraRange (aExtraRange=30 for Potato Mine).
    /// Highest weight = leftmost zombie body. Pole-vaulters are skipped while carrying/walking
    /// pre-vault and during the vault, matching the original PRE_VAULT/IN_VAULT exclusion;
    /// a post-vault PoleVaulter uses the data PointBlankAttackInsetLeft=40 quirk
    /// (GOTY Plant.cpp:4858-4862: mX += 40; mWidth -= 40), leaving only [x+40,x+55].
    /// </summary>
    public bool TryGetZombieTargetInRange(ActorInstance actor, float attackLeft, float attackRight,
        float eatingExtraRange, DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            if (!ZombieAttackRules.TargetRowMatches(other.State.Row, other.State.IsBossZombie, actor.Row) || other.State.HeadDropped)
                continue;
            // R162 B: original Plant::FindTargetZombie calls EffectedByDamage(GetDamageRangeFlags)
            // before the rect test. This point-blank query is the generic proximity mine only
            // (POTATO_MINE data rangeFlags=77: Ground|Submerged|Dog|Underground). It lacks Flying,
            // so an airborne Balloon must not trigger the armed mine (it used to pick the balloon,
            // detonate, and deal no damage because 77 does not reach Flying targets).
            if (rangeFlags != 0 && !CombatEligibility.EffectedByDamage(other.State, rangeFlags))
                continue;
            if (TangleKelpTargetRules.PlantSkipsTangleKelpTarget(actor) &&
                TangleKelpTargetRules.IsTangleKelpTarget(other.State))
                continue;
            if (other.State.MindControlled)
                continue;
            if (ZombieAttackRules.IsPointBlankExcluded(other.State))
                continue;
            if (PogoComponent.PotatoMineSkipsTarget(actor, other.State))
                continue;
            var (left, right) = ZombieAttackRules.GetPointBlankAttackSpan(other.State, attackLeft, attackRight);
            var overlap = ZombieAttackRules.PointBlankOverlap(other.State, left, right);
            var extraRange = other.State.IsEating ? MathF.Max(0f, eatingExtraRange) : 0f;
            if (overlap < -extraRange)
                continue;
            if (best == null || other.State.X < best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
            best.Definition, best.CanBeEaten, best.Sleeping);
        return true;
    }

    /// <summary>
    /// Original Plant::FindTargetZombie for the generic melee-consume attack rect (local
    /// 1.0.0.1051 0x4675c0): horizontal GetRectOverlap 0x41c820 between [attackLeft,
    /// attackRight] and every same-row living headed zombie data body (ZombieBodySpan:
    /// ordinary [zX+36,zX+78], Football [zX+50,zX+107]).
    /// extraRange is the allowance for a non-eating candidate (the Chomper passes 60 only
    /// while its state is STATE_CHOMPER_BITING 0xA); eatingExtraRange is the allowance for
    /// a zombie in its eating pose (mIsEating maps to ActorPhase.Attacking). The highest
    /// weight is -zombieRect.x, i.e. the leftmost qualifying zombie body wins. Other
    /// plants' plants do not block the query, matching the original's melee reach through
    /// a Wall-nut or any other plant in the same row.
    /// </summary>
    public bool TryGetZombieTargetInAttackRect(ActorInstance actor, float attackLeft, float attackRight,
        float extraRange, float eatingExtraRange, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            if (!ZombieAttackRules.TargetRowMatches(other.State.Row, other.State.IsBossZombie, actor.Row) || other.State.HeadDropped)
                continue;
            if (TangleKelpTargetRules.PlantSkipsTangleKelpTarget(actor) &&
                TangleKelpTargetRules.IsTangleKelpTarget(other.State))
                continue;
            if (other.State.MindControlled)
                continue;
            // r60: Chomper's original FindTargetZombie checks EffectedByDamage(9): a mid-jump
            // Vaulting zombie is not a chomp/melee subject.
            if (!CombatEligibility.EffectedByDamage(other.State, DamageRangeFlags.Ground | DamageRangeFlags.Dog))
                continue;
            if (PogoComponent.ChomperSkipsTarget(actor, other.State))
                continue;
            var allowed = other.State.IsEating
                ? MathF.Max(extraRange, eatingExtraRange)
                : extraRange;
            if (!MeleeTargetRules.IsInRange(attackLeft, attackRight, other.State.X, allowed,
                    ZombieBodySpan.From(other.State)))
                continue;
            if (best == null || other.State.X < best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
            best.Definition, best.CanBeEaten, best.Sleeping);
        return true;
    }

    // v1.1.0 I,Zombie brain meal bridge: WalkerComponent -> IActorHost -> LevelRuntime.
    public bool IZombieBrainInReach(ActorInstance actor) =>
        (_host as LevelRuntime)?.IZombieBrainInReach(actor) == true;
    public void IZombieBrainBite(ActorInstance actor) =>
        (_host as LevelRuntime)?.IZombieBrainBite(actor);
    public bool IZombieBrainChewEffect(ActorInstance actor) =>
        (_host as LevelRuntime)?.IZombieBrainChewEffect(actor) == true;
    // v1.2.3 Gargantuar IZ brain smash (doSmash entry + .64 squish) — GargantuarComponent -> host.
    public bool IZombieGargantuarBrainInReach(ActorInstance actor) =>
        (_host as LevelRuntime)?.IZombieGargantuarBrainInReach(actor) == true;
    public bool IZombieGargantuarSquishBrainTimedEvent(ActorInstance actor) =>
        (_host as LevelRuntime)?.IZombieGargantuarSquishBrainTimedEvent(actor) == true;
    public void IZombiePlantEatSunDrop(ActorInstance plant, int amount) =>
        (_host as LevelRuntime)?.IZombiePlantEatSunDrop(plant, amount);
    public void IZombiePlantDropRemainingSun(ActorInstance plant) =>
        (_host as LevelRuntime)?.IZombiePlantDropRemainingSun(plant);

    public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) =>
        TryGetPlantTarget(actor, ZombiePlantAttackType.Chew, out target);

    /// <summary>r153: Zombie::FindPlantTarget(attackType) through the original four-slot
    /// Board::GetPlantsOnLawn / GetTopPlantAt / CanTargetPlant / GetPlantRect rules
    /// (Board.cpp 2167-2275; Zombie.cpp 6350-6448; Plant.cpp 5138-5158). The plant list is
    /// the cached _actors insertion order (original mPlants order); the first qualifying
    /// plant wins (no distance sort).</summary>
    public bool TryGetPlantTarget(ActorInstance actor, ZombiePlantAttackType attackType, out ActorTarget target)
    {
        target = default;
        var found = PlantStackRules.FindPlantTarget(actor, attackType, EnsurePlantInstances(), this);
        if (found is null)
            return false;
        target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
            found.Definition, found.CanBeEaten, found.Sleeping);
        return true;
    }

    public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, int direction)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            direction * projectile.Speed, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            projectile.RangeFlags, projectile));
    }

    /// <summary>r144: Plant::Fire 4680 per-shot mDamageRangeFlags (Cactus low 1 / high 2).
    /// Explicit interface implementation: default interface members are dispatched reliably only
    /// through an explicit implementation, not through a new public class method.</summary>
    void IActorHost.SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, int direction, DamageRangeFlags rangeFlags)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            direction * projectile.Speed, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            rangeFlags, projectile));
    }

    /// <summary>W5 P_33 MOTION_LOBBED request: velocities are already the Plant::Fire target-arc values.</summary>
    public void SpawnLobbedProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, float velocityX, float velocityY, float velocityZ, float accelerationZ, DamageRangeFlags rangeFlags)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            velocityX, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            rangeFlags, projectile, velocityY, 0f, false, 0.97f, 0f, velocityZ, accelerationZ));
    }

    /// <summary>W4 P_30: Starfruit PROJECTILE_STAR request with independent velocityX/velocityY
    /// and the shared-RNG rolled rotationSpeed.</summary>
    void IActorHost.SpawnStarfruitProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
        float x, float y, int row, float velocityX, float velocityY, DamageRangeFlags rangeFlags, float rotationSpeed)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            velocityX, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            rangeFlags, projectile, velocityY, 0f, false, 0.97f, rotationSpeed));
    }

    /// <summary>r116 3-3: Threepeater off-row pea (MOTION_THREEPEATER) request with the source
    /// initial velocityY, shadowY delta and per-tick decay; see ActorProjectileRequest.</summary>
    public void SpawnThreepeaterProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
        float x, float y, int row, float velocityY, float shadowOffsetY, float velocityDecay)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            projectile.Speed, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            projectile.RangeFlags, projectile, velocityY, shadowOffsetY, true, velocityDecay));
    }

    /// <summary>r116 3-3 IActorHost: row-explicit FindTargetZombie scan (Threepeater).</summary>
    public bool TryGetZombieTargetInRow(int row, float attackLeft, float attackRight,
        DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        var zombies = EnsureZombieInstances();
        ActorInstance? best = null;
        for (var i = 0; i < zombies.Count; i++)
        {
            var other = zombies[i];
            if (!other.IsAlive || !ZombieAttackRules.TargetRowMatches(other.Row, other.IsBossZombie, row))
                continue;
            if (!CombatEligibility.EffectedByDamage(other, rangeFlags))
                continue;
            if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, other.X,
                    ZombieBodySpan.From(other)))
                continue;
            if (best == null || other.X < best.X)
                best = other;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
            best.Definition, best.CanBeEaten, best.Sleeping);
        return true;
    }

    /// <summary>R147 P44 Plant::FindTargetZombie CATTAIL special 4771-4906: all rows; only
    /// EffectedByDamage(11) gates; weight=-Distance2D(plant+40, zombieRect centre) with a
    /// +10000 flying bonus; strict > means ties keep the first actor in board order.
    /// v1.0.29: selection is delegated to CattailTargetingRules.Select, shared with in-flight
    /// HomingSpike retargeting so fresh and retarget candidates always use one rule.</summary>
    /// <summary>v1.1.4 V114: read-only observability counter incremented on every Cattail target
    /// query that reaches the bridge (ShooterComponent.Tick -> TryGetCattailTarget). It has no
    /// gameplay effect; selftests/probes use it to prove the G01 preview gate never invokes
    /// Cattail target selection outside SCENE_PLAYING.</summary>
    public int CattailTargetQueries { get; private set; }

    public bool TryGetCattailTarget(ActorInstance actor, DamageRangeFlags flags, out ActorTarget target)
    {
        CattailTargetQueries++;
        target = default;
        var best = CattailTargetingRules.Select(SnapshotActors(),
            actor.X + CattailTargetingRules.PlantCenterOffset,
            actor.Y + CattailTargetingRules.PlantCenterOffset, flags);
        if (best is not { } pick)
            return false;
        target = new ActorTarget(pick.Handle, new ActorId(pick.ActorId), pick.X, pick.Y, pick.Row, pick.Health, null);
        return true;
    }

    /// <summary>v1.0.21 IActorHost portal targeting (1051 Plant::FindTargetZombie 4841-4869).</summary>
    public bool UsesPortalCombatTargeting => _host is LevelRuntime portalRuntime && portalRuntime.PortalCombatActive;

    public bool TryGetPortalCombatTarget(ActorInstance actor, DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        return _host is LevelRuntime portalTargetRuntime &&
            portalTargetRuntime.TryGetPortalCombatTarget(actor, rangeFlags, out target);
    }

    /// <summary>v1.0.21 IActorHost Invisi-ghoul visibility predicate (Zombie.cpp 6217/9314).</summary>
    public bool IsZombieBodyRenderVisible(ActorInstance state) =>
        _host is not LevelRuntime invisibilityRuntime || invisibilityRuntime.IsZombieBodyRenderVisible(state);

    public void SpawnHomingProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, long targetHandle)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            projectile.Speed, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue,
            projectile.RangeFlags, projectile, TargetHandle: targetHandle));
    }

    /// <summary>R147 P46 host coin view for Gold Magnet: live _coins list in creation order.</summary>
    public IReadOnlyList<GoldMagnetCoinInfo> GoldMagnetCoins()
    {
        if (_host is LevelRuntime runtime) return runtime.GoldMagnetCoins();
        return Array.Empty<GoldMagnetCoinInfo>();
    }

    public bool GoldMagnetTakeCoin(int coinId)
    {
        if (_host is LevelRuntime runtime) return runtime.GoldMagnetTakeCoin(coinId);
        return false;
    }

    public void GoldMagnetCreditRequest(int value)
    {
        if (_host is LevelRuntime runtime) runtime.GoldMagnetCreditRequest(value);
    }

    public void GoldMagnetShowBankRequest()
    {
        if (_host is LevelRuntime runtime) runtime.GoldMagnetShowBankRequest();
    }

    /// <summary>R149 P49: host morph request delegates to the runtime so the new target actor is
    /// also registered in _plantHandles (same battle card/cost/cooldown already spent).</summary>
    public void ReplaceImitaterRequest(ActorInstance actor)
    {
        if (_host is LevelRuntime runtime) runtime.ReplaceImitaterActor(actor);
    }

    public void SpawnCobProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        float clickTargetX, float clickTargetY)
    {
        // Plant::Fire 4758-4768: velX=.001, velY=0, velZ=-8, accZ=0, flags127.
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, owner.Row,
            0.001f, projectile.Damage > 0 ? projectile.Damage : 300, 0, 1f, projectile.MaxAgeTicks, "",
            (DamageRangeFlags)127, projectile, VelocityY: 0f, LobbedVelocityZ: -8f,
            LobbedAccelerationZ: 0f, CobTargetX: clickTargetX, CobTargetY: clickTargetY));
    }

    public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
    {
        if (_actors.TryGetValue(target.Handle, out var victim) && GodotObject.IsInstanceValid(victim))
        {
            if (ActorSimulation.ApplyDamage(victim.State, damage, kind, this))
            {
                if (CombatTrace.Enabled)
                    GD.Print($"LEVEL actor died handle={target.Handle} by {source.ActorId}");
            }
        }
        _host?.Report(new ActorSceneEvent("damage", (int)source.Handle, damage, source.ActorId.ToString()));
    }

    public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows)
    {
        var centerX = source.X;
        var centerY = source.Y;
        var radiusX = Math.Max(60f, (radiusColumns + 1) * 80f);
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            // R162 B follow-up (extra same-class parity): legacy column overload still mirrors
            // Board::KillAllZombiesInRadius 9382-9388 boss aRowDist=0.
            var rowDiff = snapshot.IsBoss ? 0 : snapshot.Row - source.Row;
            if (Math.Abs(rowDiff) > Math.Max(0, radiusRows))
                continue;
            if (Math.Abs(snapshot.X - centerX) > radiusX)
                continue;
            ApplyDamageToActor(snapshot.Handle, damage, DamageKind.Explosion);
        }
        _host?.Report(new ActorSceneEvent("explosion", (int)source.Handle, damage,
            $"r={radiusColumns}x{radiusRows}"));
        _ = centerY;
    }

    /// <summary>
    /// r24 pixel-geometry explosion: original Board::KillAllZombiesInRadius (EN 0x41d8a0 called
    /// from DoSpecial 0x4666a0 with row, mX+40, mY+40, radius 115, rowRange 1). A zombie is hit
    /// when |zombie.Row - centre.Row| &lt;= RowSpan and the inclusive circle overlaps its body
    /// rectangle Rect(mX+36, rowTop, 42, 115) (ProjectileCollision constants; actor Y is
    /// rowTop-40). Damage kind stays Explosion; the old column approximation is used only by
    /// the legacy overload above (ProximityMine until its own migration).
    /// </summary>
    public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec)
    {
        _ = source;
        var rowSpan = Math.Max(0, spec.RowSpan);
        // Keep the legacy host request/event shape, but share the exact damage path with
        // the public generic area-damage API (same geometry, alive-zombie filter, hit count).
        var hits = ApplyAreaDamage(new AreaDamageSpec(spec.CenterX, spec.CenterY, spec.RadiusPixels,
            spec.Row, rowSpan, spec.Damage, DamageKind.Explosion, spec.Flags, spec.RangeFlags));
        _host?.Report(new ActorSceneEvent("explosion", (int)spec.ActorHandle, spec.Damage,
            $"c=({spec.CenterX:F1},{spec.CenterY:F1}) r={spec.RadiusPixels:F0} rows=±{rowSpan} hits={hits}"));
    }

    public void SunRequest(ActorInstance source, int value, float x, float y)
    {
        // Coin::CoinInitialize COIN_MOTION_FROM_PLANT (GOTY Coin.cpp:330-335): three shared-RNG
        // draws in this order: mVelY=-1.7-RandFloat(1.7), mVelX=-0.4+RandFloat(0.8),
        // mGroundY=mPosY+15+Rand(20). Our x/y is the Sun reanim centre, so the top-left shift
        // cancels in the centre-space ground target (y+15+Rand). startScale=0.4.
        var velocityY = -1.7f - (float)Rng.NextFloatRange(1.7);
        var velocityX = -0.4f + (float)Rng.NextFloatRange(0.8);
        var groundY = y + 15f + Rng.NextBelow(20);
        _host?.SpawnProducedSun(value, x, y, velocityX, velocityY, groundY, SunCoinRules.PlantInitialScale);
        // r109 Big Sun: the physical SunToken is scaled by SpawnProducedSun above; the
        // diagnostic scene event reports the same effective value (base value when OFF).
        _host?.Report(new ActorSceneEvent("sun", (int)source.Handle, LevelRuntime.EffectiveSunValue(value),
            $"{x:F1},{y:F1}"));
    }

    public void ChompRequest(ActorInstance source, ActorTarget target)
    {
        if (_actors.TryGetValue(target.Handle, out var victim) && GodotObject.IsInstanceValid(victim))
        {
            // Local 1.0.0.1051 0x4614f9 → Zombie::DieWithLoot 0x5302f0 (not TakeDamage(1800)/
            // PlayDeathAnim): the swallowed zombie is removed immediately, with no corpse,
            // death clip, limb/armor drops or fading timeline. Sync now so the sprite+shadow
            // are hidden on this tick before the bridge's end-of-tick QueueFree.
            if (ActorSimulation.DieWithLoot(victim.State, this))
                victim.SyncVisualFrame();
        }
        _host?.Report(new ActorSceneEvent("chomp", (int)source.Handle, (int)target.Handle, source.ActorId.ToString()));
    }

    /// <summary>r66 IActorHost: the actor's one DropLoot request reaches the board RNG owner.</summary>
    public void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason)
    {
        if (_host is LevelRuntime runtime)
        {
            // r67-almanac: record the defeated zombie at the same (unfiltered) point where the
            // original Zombie::DropLoot calls AlmanacPlayerDefeatedZombie, before loot filters.
            runtime.NoteZombieDefeatedForAlmanac(actor);
            runtime.RequestZombieLoot(actor, reason);
        }
    }

    /// <summary>r87 IActorHost: generic world-point DropLootPiece (graveConsume equipment).</summary>
    public void RequestLootPiece(float posX, float posY, int dropFactor, ZombieLootReason reason)
    {
        if (_host is LevelRuntime runtime)
            runtime.RequestLootPiece(posX, posY, dropFactor, reason);
    }

    public void ReportActorEvent(in ActorEvent evt)
    {
        if (_stagingEventsSink != null)
        {
            _stagingEventsSink.Add(new ActorSceneEvent(evt.Type.ToString(), (int)evt.ActorHandle, evt.A,
                evt.ActorId.ToString()));
            return;
        }
        if (evt.Type == ActorEventType.MindControlled)
            _anyMindControlledZombie = true;
        if (_actors.TryGetValue(evt.ActorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
            actor.OnActorEvent(evt);
        _host?.Report(new ActorSceneEvent(evt.Type.ToString(), (int)evt.ActorHandle, evt.A, evt.ActorId.ToString()));
    }

    public void PlayCue(string cue) => _host?.PlayCue(cue);
    public void PlayCue(string cue, float pitchSemitones) => _host?.PlayCue(cue, pitchSemitones);

    // r114 presentation-only accessibility effects: neither request is an ActorSceneEvent, so
    // the golden save event list/digest and every gameplay record stay byte-identical.
    public void ScreenShakeRequest(int amountX, int amountY, int ticks) =>
        (_host as LevelRuntime)?.RequestScreenShake(amountX, amountY, ticks);

    public void ScreenFlashRequest(ExplosionFlashKind kind) =>
        (_host as LevelRuntime)?.RequestScreenFlash(kind);

    // r118 residual-b B-01: original AddReanimation(..., REANIM_SPLASH) requested by a component.
    // Presentation-only; LevelRuntime owns the 100 Hz lifetime (no shared RNG, no hit boxes).
    public void SplashRequest(float x, float y, int zIndex, float scaleX, float scaleY) =>
        (_host as LevelRuntime)?.RequestSplash(x, y, zIndex, scaleX, scaleY);

    // r54 night plants: Doom-shroom same-cell plant kill + crater, bridge -> LevelRuntime.
    public void KillPlantsInCellRequest(ActorInstance source, float worldX, int row)
    {
        var gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(worldX));
        var gridPixelX = BoardGeometry.GridToPixelX(gridX);
        var handles = new List<int>();
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row)
                continue;
            if (MathF.Abs(snapshot.X - gridPixelX) >= 30f)
                continue;
            handles.Add(snapshot.Handle);
        }
        foreach (var handle in handles)
            ApplyDamageToActor(handle, 1_000_000, DamageKind.Explosion);
        // r116: both layers of the water cell (top plant + LilyPad base) are in handles, as
        // original KillAllPlantsNearDoom walks every plant in the cell.
    }

    public void CraterRequest(ActorInstance source, float worldX, int row, int durationTicks)
    {
        (_host as LevelRuntime)?.AddCrater(worldX, row, durationTicks);
    }

    // IActorSceneBridge extras ---------------------------------------------------
    public bool TryGetActorIdForSeed(int seedIndex, out string actorId)
    {
        actorId = string.Empty;
        try
        {
            if (_catalog == null)
                return false;
            actorId = _catalog.GetPlant(seedIndex).Id;
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    public bool TryGetActorDefinition(string actorId, out ActorDefinition definition)
    {
        definition = null!;
        if (_catalog == null || !ActorId.TryParse(actorId, out var id))
            return false;
        return _catalog.TryGet(id, out definition);
    }

    public bool HasGraveStoneAt(int column, int row) =>
        _host is LevelRuntime runtime && runtime.HasGraveAt(column, row);
    /// <summary>W5: a live non-pot plant in the cell (FlowerPot anim rate freeze / restore).</summary>
    public bool HasPlantAbovePotAt(int column, int row)
    {
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsPlant || !state.IsAlive || state.IsPreview || state.Row != row ||
                state.Definition.HasComponent("flowerpot"))
                continue;
            if (PlantStackRules.CellColumn(state) == column)
                return true;
        }
        return false;
    }

    /// <summary>W5: Board::GetFlowerPotAt live FlowerPot in the cell (not bungee-grabbed yet).</summary>
    public bool HasFlowerPotAt(int column, int row)
    {
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsPlant || !state.IsAlive || state.IsPreview || state.Row != row ||
                !state.Definition.HasComponent("flowerPot") || PlantStackRules.IsNotOnGround(state))
                continue;
            if (PlantStackRules.CellColumn(state) == column)
                return true;
        }
        return false;
    }

    public bool TryConsumeGraveStoneAt(float worldX, int row) =>
        _host is LevelRuntime runtime && runtime.TryConsumeGraveAt(worldX, row);
    public bool HasLadderAt(int column, int row) =>
        _host is LevelRuntime ladderHost && ladderHost.HasLadderAt(column, row);
    /// <summary>W5 M4 magnet×ladder debt: expose LevelRuntime placed GridItem_LADDERs and
    /// forward the picked-ladder GridItemDie request to that real host store.</summary>
    public IReadOnlyList<MagnetLadderItem> MagnetLadders =>
        _host is LevelRuntime ladderHost ? ladderHost.MagnetLadderItems() : Array.Empty<MagnetLadderItem>();
    public bool TryFindMagnetLadder(ActorInstance plant, out IReadOnlyList<MagnetLadderItem> ladders)
    {
        _ = plant;
        ladders = MagnetLadders;
        return ladders.Count > 0;
    }
    public void MagnetLadderRequest(ActorInstance plant, in MagnetLadderItem ladder)
    {
        _ = plant;
        if (_host is LevelRuntime ladderHost) ladderHost.MagnetLadderRequest(in ladder);
    }
    public bool AddLadderAt(int column, int row) =>
        _host is LevelRuntime ladderHost && ladderHost.AddLadderAt(column, row);

    public bool TryGetActorIdForZombie(int typeIndex, out string actorId)
    {
        actorId = string.Empty;
        try
        {
            if (_catalog == null)
                return false;
            actorId = _catalog.GetZombie(typeIndex).Id;
            return true;
        }
        catch (KeyNotFoundException)
        {
            return false;
        }
    }

    // IActorCombatBridge ---------------------------------------------------------
    /// <summary>
    /// r44 read-only diagnostic: the live ActorInstance state for a handle (includes
    /// Variant / Speed / GroanCounter / WalkAnimation, which ActorSnapshot omits).
    /// Returns null for unknown handles. Used by SpawnRngR44Probe to verify real Z_05 waves.
    /// </summary>
    public ActorInstance? TryGetActorState(int handle)
    {
        if (_actors.TryGetValue(handle, out var actor) && GodotObject.IsInstanceValid(actor))
            return actor.State;
        return null;
    }

    /// <summary>
    /// v1.0.24: several spawn paths consume the original Initialize X roll and then overwrite
    /// State.X/Y/row/altitude later in the same tick (grave/pool/whack rise, scary-pot first X,
    /// Bungee sky drop / Blitz carrier+dropped bind). Bridge.Spawn already ran one initial
    /// SyncVisualFrame, leaving this newly added node's Position and health label at the rolled
    /// right-edge X until the node first processes on a later frame. Callers that override the
    /// final placement MUST present again through here after all overrides and before returning
    /// to the frame. Presentation only: RNG order, simulation state and ordinary waves are not
    /// touched.
    /// </summary>
    public bool ResyncSpawnedActorAfterStateOverride(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor) || actor.State is null)
            return false;
        actor.SyncVisualFrame();
        return true;
    }

    /// <summary>v1.1.3 v113-bowlingplants: Wall-nut Bowling nuts are real plant actors (P_04 /
    /// P_50 / P_51) in the unified plant list, but the mode keeps its already-validated
    /// ReanimPlayer rolling visuals (_bowlingNutNodes) and the manual shadow layer. Hide the
    /// plant actor's own presentation so nothing is drawn twice. Presentation only; state,
    /// components and plant queries are untouched.</summary>
    public bool SetActorPresentationVisible(int handle, bool visible)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        actor.Visible = visible;
        return true;
    }

    /// <summary>v1.0.21 Challenge::UpdatePortal zombie branch: mX/mPosX, SetRow, mY/mPosY,
    /// mLastPortalX then refresh the visual root (same as SetRow's render-order rewrite).</summary>
    public bool TeleportZombieForPortal(int handle, float x, int row, float y, int lastPortalX)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor) ||
            actor.State is null || !actor.State.IsZombie || !actor.State.IsAlive)
            return false;
        var state = actor.State;
        state.X = x;
        state.Row = row;
        state.Y = y;
        state.LastPortalX = lastPortalX;
        _snapshotCache = null;
        _tickSnapshotCache = null;
        InvalidateActorLists();
        actor.SyncVisualFrame();
        return true;
    }

    /// <summary>v1.0.13: chooser preview actors are simulated by StepChooserPreviewActors instead of
    /// Bridge.Tick. After StepPreviewClock mutates their state (Bungee StateTimer/Altitude/
    /// BungeeAnimProgress), run the same per-tick presentation pass Actor.Tick(host) would run.
    /// Without it state advances but Bungee's seek-driven ReanimPlayer stays on frame 0 and
    /// ActorSprite altitude never changes (chooser street preview appears frozen).</summary>
    public bool ApplyPreviewVisualState(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor) ||
            actor.State is null || !actor.State.IsPreview)
            return false;
        actor.ApplyVisualState();
        return true;
    }


    public IReadOnlyList<ActorSnapshot> SnapshotActors()
    {
        // r102: a snapshot is a read-only copy of live actor state at this call. Reuse the
        // previous list only when comparing every actor, in iteration order, shows that all
        // snapshot fields are still identical. Any change - including a state mutation made
        // directly through an ActorInstance reference, without going through this bridge -
        // makes the comparison fail and builds a NEW list; lists handed out earlier are
        // therefore never modified and remain valid snapshots for their holders.
        if (_snapshotCache is { } cached && SnapshotMatchesCache(cached))
            return cached;
        var list = BuildSnapshotList();
        _snapshotCache = list;
        return list;
    }

    /// <summary>
    /// Fast, tick-scoped read-only snapshots for UpdateProjectiles. The public
    /// SnapshotActors() below deliberately revalidates every field so direct external state
    /// mutations remain visible; that costs O(actors) per projectile. This cache is cleared
    /// at each Bridge.Tick and by every combat mutator used by the projectile pass, so its
    /// contents match what SnapshotActors() would return at each read site.
    /// </summary>
    public IReadOnlyList<ActorSnapshot> TickScopedSnapshots() =>
        _tickSnapshotCache ??= BuildSnapshotList();

    public void InvalidateTickScopedSnapshots() => _tickSnapshotCache = null;

    private List<ActorSnapshot> BuildSnapshotList()
    {
        var list = new List<ActorSnapshot>(_actors.Count);
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            list.Add(MakeActorSnapshot(actor.State));
        }
        return list;
    }

    private static ActorSnapshot MakeActorSnapshot(ActorInstance state)
    {
        var body = ZombieBodySpan.From(state);
        var imitaterTemplate = state.IsPlant && !state.IsImitaterCopy && !string.IsNullOrEmpty(state.ImitaterTargetId) &&
            state.GetComponent<ImitaterComponent>() != null;
        var isBaseLayer = imitaterTemplate ? state.ImitaterTargetIsBasePlant :
            state.Definition.Placement?.IsAquaticBase == true || state.Definition.HasComponent("flowerPot");
        var isPumpkinLayer = imitaterTemplate ? state.ImitaterTargetIsPumpkinPlant : state.Definition.HasComponent("pumpkin");
        return new ActorSnapshot((int)state.Handle, state.ActorId.Value, state.IsZombie, state.IsPlant,
            state.X, state.Y, state.Row, state.Health, state.IsAlive, state.HeadDropped,
            state.MowerSquashStarted, state.HelmetHealth, state.HelmetMaxHealth,
            state.ShieldHealth, state.ShieldMaxHealth,
            state.ActiveHelmetType, state.ActiveShieldType, state.Definition.ExcludeFromWaveHealth,
            state.MindControlled, state.IceTrapTicks, state.Phase, body.Left, body.Width,
            isBaseLayer,
            state.IsSubmergedForDamage, state.IsFireResistant,
            state.Altitude, state.Flying, state.Underground, state.OffGroundOnly,
            state.Definition.Digger is not null, isPumpkinLayer,
            state.IsBobsledTeamWithSled, state.GraveRising, state.InPool, state.IsTangleKelpTarget,
            state.IsMowDownPuffType, state.IsBossZombie, state.IsBungeeZombie, state.IsBalloonZombie,
            state.IsCatapultZombie, state.IsZamboniZombie, state.Definition.Dancer is not null,
            state.BungeePhase, state.BungeeDropImmune, state.OnBungeeState, state.BodyTopOffset,
            state.Sleeping, state.WakeUpCounter,
            state.IsZombie && state.Definition.HasComponent("imp") && state.State == ImpComponent.StateThrown,
            state.Definition.Melee?.BodyHeight ?? 115f, state.OnHighGround, state.Definition.BoardEdgeX,
            !state.IsBossZombie || CombatEligibility.IsBossDamageExposed(state),
            ActorRenderOrderRules.IsHighOffsetZombie(state));
    }

    /// <summary>R152 F-09: source Plant::IsOnHighGround(mPlantCol,row) and
    /// Zombie::IsOnHighGround(PixelToGridX(mX+75,row)); assign ActorInstance.OnHighGround after
    /// each bridge tick. Retail tables currently resolve false for every cell, but this is now
    /// a real board-derived value consumed by snapshots/Gloom/Cob instead of an unset default.</summary>
    public void RefreshHighGroundStates(TerrainKind terrain)
    {
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor)) continue;
            var state = actor.State;
            state.OnHighGround = state.IsZombie
                ? BoardGeometry.IsZombieOnHighGround(state.X, state.Row, terrain)
                : state.IsPlant && BoardGeometry.IsHighGround(terrain, PlantStackRules.CellColumn(state), state.Row);
            state.OnHighGroundUpdates++;
        }
    }

    private bool SnapshotMatchesCache(List<ActorSnapshot> cached)
    {
        var index = 0;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            if (index >= cached.Count)
                return false;
            if (!MatchesCached(cached[index], actor.State))
                return false;
            index++;
        }
        return index == cached.Count;
    }

    // r102: field-by-field comparison of a cached ActorSnapshot with the live ActorInstance.
    // Same equality as the record struct's generated Equals (float.Equals semantics) but
    // without its per-field EqualityComparer calls or constructing a throw-away snapshot.
    private static bool MatchesCached(ActorSnapshot s, ActorInstance state)
    {
        var imitaterTemplate = state.IsPlant && !state.IsImitaterCopy && !string.IsNullOrEmpty(state.ImitaterTargetId) &&
            state.GetComponent<ImitaterComponent>() != null;
        var expectedBaseLayer = imitaterTemplate ? state.ImitaterTargetIsBasePlant :
            state.Definition.Placement?.IsAquaticBase == true || state.Definition.HasComponent("flowerPot");
        var expectedPumpkinLayer = imitaterTemplate ? state.ImitaterTargetIsPumpkinPlant : state.Definition.HasComponent("pumpkin");
        if (s.Handle != (int)state.Handle ||
            !string.Equals(s.ActorId, state.ActorId.Value, StringComparison.Ordinal) ||
            s.IsZombie != state.IsZombie || s.IsPlant != state.IsPlant ||
            !s.X.Equals(state.X) || !s.Y.Equals(state.Y) || s.Row != state.Row || s.Health != state.Health ||
            s.IsAlive != state.IsAlive || s.HeadDropped != state.HeadDropped ||
            s.MowerSquashStarted != state.MowerSquashStarted ||
            s.HelmetHealth != state.HelmetHealth || s.HelmetMaxHealth != state.HelmetMaxHealth ||
            s.ShieldHealth != state.ShieldHealth || s.ShieldMaxHealth != state.ShieldMaxHealth ||
            s.HelmetType != state.ActiveHelmetType || s.ShieldType != state.ActiveShieldType ||
            s.ExcludeFromWaveHealth != state.Definition.ExcludeFromWaveHealth ||
            s.MindControlled != state.MindControlled || s.IceTrapTicks != state.IceTrapTicks ||
            s.Phase != state.Phase ||
            s.IsBasePlant != expectedBaseLayer ||
            s.SourceSubmerged != state.IsSubmergedForDamage ||
            s.FireResistant != state.IsFireResistant ||
            !s.Altitude.Equals(state.Altitude) ||
            s.Flying != state.Flying ||
            s.Underground != state.Underground || s.OffGroundOnly != state.OffGroundOnly ||
            s.StarEarlyDiggerSkip != (state.Definition.Digger is not null) ||
            s.IsPumpkinPlant != expectedPumpkinLayer ||
            s.IsBobsledTeamWithSled != state.IsBobsledTeamWithSled ||
            s.GraveRising != state.GraveRising || s.InPool != state.InPool ||
            s.IsTangleKelpTarget != state.IsTangleKelpTarget ||
            s.MowDownPuffType != state.IsMowDownPuffType || s.IsBoss != state.IsBossZombie ||
            s.IsBungee != state.IsBungeeZombie || s.IsBalloon != state.IsBalloonZombie ||
            s.IsCatapult != state.IsCatapultZombie || s.IsZamboni != state.IsZamboniZombie ||
            s.IsDancer != (state.Definition.Dancer is not null) ||
            s.HighRenderOffset != ActorRenderOrderRules.IsHighOffsetZombie(state) ||
            s.BungeePhase != state.BungeePhase || s.BungeeDropImmune != state.BungeeDropImmune ||
            s.OnBungeeState != state.OnBungeeState || !s.BodyTopOffset.Equals(state.BodyTopOffset) ||
            s.Sleeping != state.Sleeping || s.WakeUpCounter != state.WakeUpCounter ||
            s.ImpThrownOffGroundOnly != (state.IsZombie && state.Definition.HasComponent("imp") &&
                state.State == ImpComponent.StateThrown) ||
            !s.BodyHeight.Equals(state.Definition.Melee?.BodyHeight ?? 115f) || s.OnHighGround != state.OnHighGround ||
            s.BossExposed != (!state.IsBossZombie || CombatEligibility.IsBossDamageExposed(state)))
            return false;
        var body = ZombieBodySpan.From(state);
        return s.BodyLeft.Equals(body.Left) && s.BodyWidth.Equals(body.Width);
    }

    public bool ApplyDamageToActor(int handle, int damage, DamageKind kind)
        => ApplyDamageToActor(handle, damage, kind, DamageFlags.None);

    public bool ApplyDamageToActor(int handle, int damage, DamageKind kind, DamageFlags flags)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        if (flags.HasFlag(DamageFlags.HelmetOnly))
        {
            // Same as the dedicated helmet-only call: never kills, even when the numeric
            // damage exceeds remaining HelmetHealth. Returns false (body did not die).
            ApplyHelmetOnlyDamage(handle, damage);
            return false;
        }
        var died = ActorSimulation.ApplyDamage(actor.State, damage, kind, this, flags);
        if (died && CombatTrace.Enabled)
            GD.Print($"LEVEL actor died handle={handle} damage={damage}");
        // R121 R16-DATA/MECH: DetachShield during LADDER eating raises EatRestartPending; source
        // applies PlayZombieReanim immediately in this projectile-impact tick (before any butter).
        // Sync the same tick once the pending restart exists so the no-butter shield-break path
        // shows anim_eat frame0/blend20 immediately, not one tick late. Butter path still works:
        // this Sync consumes pending and stamps the R119 guard; ApplyButterToActor's same-tick
        // Sync then sees the guard and does not decrement again.
        if (actor.State.EatRestartPending)
            actor.SyncVisualFrame();
        _tickSnapshotCache = null;
        return died;
    }

    public int ApplyHelmetOnlyDamage(int handle, int damage)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return 0;
        var dealt = ActorSimulation.ApplyHelmetOnlyDamage(actor.State, damage, this);
        _tickSnapshotCache = null;
        return dealt;
    }

    public int ApplyShieldOnlyDamage(int handle, int damage)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return 0;
        var dealt = ActorSimulation.ApplyShieldOnlyDamage(actor.State, damage, this);
        if (actor.State.EatRestartPending)
            actor.SyncVisualFrame(); // R121: same-tick DetachShield eating restart presentation
        _tickSnapshotCache = null;
        return dealt;
    }

    /// <summary>Generic immediate DieWithLoot removal for non-actor kill sources (whack hammer).</summary>
    public bool KillActorWithLoot(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        if (!ActorSimulation.DieWithLoot(actor.State, this))
            return false;
        // Same visual sync as ChompRequest: sprite+shadow hide on this tick before QueueFree.
        actor.SyncVisualFrame();
        return true;
    }

    /// <summary>r166 R6-D1: run MowDown puff branch DropHead(0)/DropArm(0)/DropHelm(0)/DropShield(0)
    /// on the live node before the same-tick DieWithLoot, then SyncVisualFrame so limb and armor
    /// particles are created while the body tracks still exist (they outlive the removed actor).</summary>
    /// <summary>R20: presentation half of Zombie::PlayDeathAnim 8956 AttachmentReanimTypeDie.
    /// Not an ActorSceneEvent: no golden save event stream change; directly kills the attached
    /// one-shots of the requested source reanimation type on the live actor.</summary>
    public void AttachmentReanimTypeDie(long actorHandle, string reanimName)
    {
        if (_actors.TryGetValue(actorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
            actor.KillAttachedOneShotReanim(reanimName);
    }

    public bool ApplyMowDownPuffDropParts(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        if (!actor.State.IsZombie || actor.State.RemoveRequested || actor.State.Phase == ActorPhase.Dead)
            return false;
        ActorSimulation.ApplyMowDownPuffDropParts(actor.State, this);
        actor.SyncVisualFrame();
        return true;
    }

    /// <summary>
    /// Generic pixel-geometry area damage used by explode-o-nut and any other radial attack:
    /// Board::KillAllZombiesInRadius circle-vs-zombie-rect check + |row-Row| &lt;= RowSpan.
    /// Calls the normal flags-aware damage pipeline on every matching living zombie and
    /// returns the hit count. No source event or FX is emitted here; callers own reporting.
    /// </summary>
    public int ApplyAreaDamage(in AreaDamageSpec spec)
    {
        if (spec.Damage <= 0 || float.IsNaN(spec.CenterX) || float.IsNaN(spec.CenterY) ||
            float.IsNaN(spec.RadiusPixels) || spec.RadiusPixels < 0f)
            return 0;
        var hits = 0;
        foreach (var snapshot in SnapshotActors())
        {
            // Board::KillAllZombiesInRadius 9377 only skips mDead (Phase Dead here). Source
            // EffectedByDamage 8088-8101 lets a DYING/BURNED target through only when the
            // damage-range mask carries DAMAGES_DYING (bit5; Cherry/Jalapeno/Doom/Cob = 127).
            // ApplyBurn on such a target is the immediate DieWithLoot table 8694-8711 (R5-02).
            if (!CombatEligibility.CanReceiveAreaDamage(snapshot.IsZombie, snapshot.IsAlive, snapshot.Phase, spec.RangeFlags))
                continue;
            // r60: Zombie::EffectedByDamage(theDamageRangeFlags) reach gate (Vaulting only
            // accepts OffGround bit4, mind-controlled only ONLY_MINDCONTROLLED 128).
            if (!snapshot.EffectedByDamage(spec.RangeFlags))
                continue;
            // R162 B follow-up: GetZombieRect is the live data body rect (top offset + height);
            // boss (90x430 at top 80) needs these to reach a cross-row explosion's inclusive circle.
            if (!AreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Y, snapshot.Row, snapshot.Body, snapshot.Altitude,
                    snapshot.IsBoss, snapshot.BodyTopOffset, snapshot.BodyHeight))
                continue;
            ApplyDamageToActor(snapshot.Handle, spec.Damage, spec.Kind, spec.Flags);
            hits++;
        }
        // R163 Board::KillAllZombiesInRadius 9402-9417: every live GRIDITEM_LADDER in the
        // (2*rowRange+1)^2 grid square around PixelToGrid*KeepOnBoard(center) dies too. This
        // runs for EVERY caller of the original function (Cherry/Doom/Explode-o-nut via
        // ExplosionSpec, Potato Mine rowSpan 0) — Cob Cannon has its own R151 square path.
        if (_host is LevelRuntime ladderRuntime)
            ladderRuntime.ClearLaddersInGridSquare(spec.CenterX, spec.CenterY, Math.Max(0, spec.RowSpan));
        return hits;
    }

    // r39 SnowPea: original Projectile::DoImpact → Zombie::ApplyChill (ChilledTicks=1000, speed
    // x0.4 for SNOW_PEA). LevelRuntime calls this after the damage of a projectile whose
    // definition declares ChillTicks > 0. No effect on missing/dead/non-zombie handles.
    /// <summary>r102: direct live-state count (same filter/order as SnapshotActors() + count).</summary>
    public int CountAliveZombies(bool enemyOnly = false)
    {
        var count = 0;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (state.IsZombie && state.IsAlive && (!enemyOnly || !state.MindControlled))
                count++;
        }
        return count;
    }

    /// <summary>r102: direct live-state last-alive-zombie scan (same order as SnapshotActors()).</summary>
    public bool TryGetLastAliveZombie(out float x, out float y)
    {
        x = 0f;
        y = 0f;
        var found = false;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsZombie || !state.IsAlive)
                continue;
            x = state.X;
            y = state.Y;
            found = true;
        }
        return found;
    }

    /// <summary>
    /// v1.1.0 S22: Zombie::GetZombieRect (Zombie.cpp 8258-8275) centre of the last living
    /// zombie, exactly as Zombie::TrySpawnLevelAward 7104-7106 computes aCenterX/aCenterY:
    ///   rect.mX = (int)mX + mirrored mZombieRect.mX; rect.mWidth = mZombieRect.mWidth
    ///   rect.mY = (int)(mY + mBodyY) with mBodyY = -mAltitude + mZombieRect.mY; height = BodyHeight
    ///   aCenterX = rect.mX + rect.mWidth / 2 (integer division)
    ///   aCenterY = rect.mY + rect.mHeight / 2 (integer division)
    /// The mirrored span comes from ZombieBodySpan.From(state) (IsWalkingBackwards aware);
    /// BodyTopOffset is mZombieRect.mY (0 ordinary, 17 PogoBreak), Altitude is mAltitude and
    /// the body height is the definition Melee.BodyHeight (115 default). ClipHeight has no
    /// live board value (mClipHeight is a draw-time value; GetDrawPos reports 0 for these).
    /// Only enemy zombies qualify: TrySpawnLevelAward 7091 only fires when
    /// AreEnemyZombiesOnScreen() is false (mind-controlled zombies do not count), so the
    /// trigger zombie is the last living non-mind-controlled one.
    /// </summary>
    public bool TryGetLastAliveZombieAwardCenter(out float x, out float y)
    {
        x = 0f;
        y = 0f;
        var found = false;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsZombie || !state.IsAlive || state.MindControlled)
                continue;
            var center = ZombieAwardGeometry.RectCenter(state);
            x = center.X;
            y = center.Y;
            found = true;
        }
        return found;
    }

    /// <summary>
    /// v1.1.0 S24: Board::RemoveAllZombies (Board.cpp 2701-2711) as called by
    /// Zombie::TrySpawnLevelAward 7108-7111 on the non-repick survival final: every zombie
    /// that is not already dead/dying gets DieNoLoot() (death animation continues, no loot).
    /// Returns the number of live zombies killed.
    /// </summary>
    public int RemoveAllZombiesNoLoot()
    {
        var killed = 0;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsZombie || state.IsPreview || !state.IsAlive)
                continue;
            ActorSimulation.DieNoLoot(state, this);
            actor.SyncVisualFrame();
            killed++;
        }
        if (killed > 0)
            _tickSnapshotCache = null;
        return killed;
    }

    /// <summary>
    /// v1.1.0 S19: Board::FreezeEffectsForCutscene (Board.cpp 1252-1274, only reachable
    /// effect branch is REANIM_SLEEPING). The survival repick calls FreezeEffectsForCutscene(true)
    /// from InitSurvivalStage 1281 and (false) from StartLevel 1693. Freeze: every live sleeping
    /// plant's Zzz reanimation gets mAnimRate = 0 (SleepReanimFrozen, Zzz stays on screen at its
    /// current frame). Unfreeze: in board order each REANIM_SLEEPING re-rolls
    /// RandRangeFloat(6,8) on the shared board RNG (same draw as PlantSleep's
    /// rateMin + NextFloatRange(rateMax - rateMin)) and resumes at that rate. Returns the
    /// number of sleeping reanimations touched (one RNG draw each when unfreezing).
    /// </summary>
    public int FreezeSleepingReanims(bool freeze)
    {
        var count = 0;
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!PlantSleepRules.SetSleepReanimFrozen(state, freeze, freeze ? null : Rng))
                continue;
            actor.SyncVisualFrame();
            count++;
        }
        return count;
    }

    /// <summary>W5 M3: Projectile::DoImpact butter branch calls Zombie::ApplyButter after TakeDamage.</summary>
    public bool ApplyButterToActor(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        if (!ActorSimulation.ApplyButter(actor.State, this))
            return false;
        actor.SyncVisualFrame();
        _tickSnapshotCache = null;
        return true;
    }

    public bool ApplyChillToActor(int handle, int ticks, float speedFactor)
    {
        if (ticks <= 0 || !_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        if (!actor.State.IsZombie || !actor.State.IsAlive)
            return false;
        var newlyChilled = ActorSimulation.ApplyChill(actor.State, ticks, speedFactor);
        // Projectile::DoImpact → DrawReanim happen in the same update; reflect the new
        // countdown on the live reanim now rather than waiting for the next render frame.
        actor.SyncVisualFrame();
        _tickSnapshotCache = null;
        return newlyChilled;
    }

    // -------------------------------------------------------------------------------
    // r116 3-6 JALAPENO / ZOMBONI / BOBSLED host requests (IActorHost)
    // -------------------------------------------------------------------------------
    /// <summary>Plant::BurnRow 4227-4257: every same-row zombie passing EffectedByDamage(rangeFlags)
    /// gets RemoveColdEffects() then ApplyBurn(); whole row, no geometry limit.</summary>
    public int RowBurnRequest(ActorInstance source, int row, DamageRangeFlags rangeFlags)
    {
        var handles = new List<long>();
        foreach (var snapshot in SnapshotActors())
        {
            // Plant::BurnRow 4231-4239 skips only mDead; EffectedByDamage(rangeFlags) carries
            // DAMAGES_DYING for Jalapeno (flags 127), so DYING/BURNED zombies are included.
            // R162 B follow-up: Plant.cpp 4235 accepts (ZOMBIE_BOSS || mRow == theRow).
            if (!ZombieAttackRules.TargetRowMatches(snapshot.Row, snapshot.IsBoss, row)) continue;
            if (!CombatEligibility.CanReceiveAreaDamage(snapshot.IsZombie, snapshot.IsAlive, snapshot.Phase, rangeFlags)) continue;
            if (!snapshot.EffectedByDamage(rangeFlags)) continue;
            handles.Add(snapshot.Handle);
        }
        var hits = 0;
        foreach (var handle in handles)
        {
            if (!_actors.TryGetValue(handle, out var node) || !GodotObject.IsInstanceValid(node)) continue;
            var state = node.State;
            if (state.Phase == ActorPhase.Dead || state.RemoveRequested) continue;
            hits++;
            // Zombie::RemoveColdEffects 8654-8666 clears mIceTrapCounter and mChilledCounter
            // before BurnRow 4237 calls ApplyBurn.
            state.RemoveColdEffects();
            ActorSimulation.ApplyBurn(state, this, DamageKind.Explosion);
        }
        // R163 Plant::BurnRow 4242-4250: every GRIDITEM_LADDER whose gridY == theRow dies.
        if (_host is LevelRuntime burnLadderRuntime)
            burnLadderRuntime.ClearLaddersInRow(row);
        // Plant::BurnRow 4252-4256 runs AFTER the zombie loop: destroy the boss ice ball only
        // when the burning row equals mFireballRow. Other ashes use ExplosionRequest, not this
        // row burn, so they never reach here.
        DestroyBossIceballInRow(row);
        _host?.Report(new ActorSceneEvent("rowburn", (int)source.Handle, hits, $"row={row}"));
        return hits;
    }

    /// <summary>Board::DoFwoosh: presentation-only flame row owned by LevelRuntime.</summary>
    public void FwooshRequest(ActorInstance source, in FwooshSpec spec)
    {
        if (_host is LevelRuntime runtime)
            runtime.RequestFwoosh(in spec);
    }

    public void SetIceTimerRequest(int row, int ticks)
    {
        if (_host is LevelRuntime runtime)
            runtime.SetIceTimer(row, ticks);
    }

    // r118 GOTY Plant::IceZombies board pool freeze (mBoard->mIceTrapCounter = 300): the
    // IceBlastComponent Detonate call lands on the same LevelRuntime that owns the pool
    // counter, the CheckForPool gate (BoardIceTrapTicks) and SpawnZombiesFromPool.
    public void BoardIceTrapRequest(int ticks)
    {
        // Plant::IceZombies 4220-4224 runs after HitIceTrap on all zombies: destroy the active
        // FIRE ball only. Other paths never call this.
        DestroyBossFireballWithIceShroom();
        if (_host is LevelRuntime runtime)
            runtime.RequestBoardIceTrap(ticks);
    }

    private void DestroyBossIceballInRow(int row)
    {
        foreach (var node in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(node) || !node.State.IsBossZombie) continue;
            var boss = node.State.GetComponent<BossComponent>();
            if (boss is null || !boss.DestroyIceballByJalapeno(row)) continue;
            // 1051 Zombie::BossDestroyIceballInRow 10040-10056: death snow particle at
            // overlay+(80,80), z TOP (400000), then die the ball and remove all ice trails.
            var ballY = BoardGeometry.GetPosYBasedOnRow(boss.FireballX + 75f, boss.FireRow, Terrain) - 90f;
            if (node is ZombieActor zombie)
            {
                zombie.SpawnBossIceballDeathEffect(boss.FireballX + 80f, ballY + 80f);
                zombie.RemoveBossBallTrailParticles(fire: false);
            }
        }
    }

    private void DestroyBossFireballWithIceShroom()
    {
        foreach (var node in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(node) || !node.State.IsBossZombie) continue;
            var boss = node.State.GetComponent<BossComponent>();
            if (boss is null || !boss.DestroyFireballByIceShroom()) continue;
            // 1051 Zombie::BossDestroyFireball 10059-10079: six ring explosions consume the
            // six RandRangeFloat(20,25) draws, then die the ball and remove all fire trails.
            if (_host is LevelRuntime runtime)
                runtime.SpawnBossFireMeltExplosions(boss.FireballX, boss.FireRow);
            if (node is ZombieActor zombie)
                zombie.RemoveBossBallTrailParticles(fire: true);
        }
    }

    public int BoardIceTrapTicks => _host is LevelRuntime runtime ? runtime.IceTrapCounter : 0;

    /// <summary>W4 P_28 Blover: Plant::BlowAwayFliers 4276 mFogBlownCountDown=4000, wired to the
    /// r141 LevelRuntime.BlowFogWithBlover() field writer (unconditional; no fog on 4-10 is fine).</summary>
    public void BloverBlowRequest(ActorInstance source)
    {
        _ = source;
        if (_host is LevelRuntime runtime) runtime.BlowFogWithBlover();
    }

    public void ZamboniIceRequest(ActorInstance source, int row, float iceX)
    {
        if (_host is LevelRuntime runtime)
            runtime.ExtendIceTrail(row, iceX);
    }

    public bool HasIceAtRow(int row) => _host is LevelRuntime runtime && runtime.IceTimer(row) != 0;
    public bool CanAddBobSled() => _host is LevelRuntime runtime && runtime.CanAddBobSled();
    public int IceTimerAtRow(int row) => _host is LevelRuntime runtime ? runtime.IceTimer(row) : 0;
    public float IceMinXAtRow(int row) => _host is LevelRuntime runtime ? runtime.IceMinX(row) : 800f;
    public void EnsureIceTimerAtLeast(int row, int ticks)
    {
        if (_host is LevelRuntime runtime && runtime.IceTimer(row) < ticks)
            runtime.SetIceTimer(row, Math.Max(0, ticks));
    }

    /// <summary>Zombie::CheckSquish/SquishAllInSquare: every plant in the overlapped cell is
    /// squished. FOLEY_SQUISH shares the chomp.ogg/chomp2.ogg pool (pitch 0).</summary>
    public int SquishRequest(ActorInstance source, int row)
    {
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row) continue;
            // r116 3-7 Zombie::CheckSquish 6573: && !aPlant->IsSpiky(). A spiky plant is never
            // smashed by a driving Zomboni; its own attack tick destroys the Zomboni instead.
            if (!_actors.TryGetValue(snapshot.Handle, out var plantActor) ||
                !GodotObject.IsInstanceValid(plantActor)) continue;
            if (PlantStackRules.IsSpiky(plantActor.State)) continue; // 1051 Zombie.cpp 6482 !IsSpiky()
            // r153: Plant::GetPlantRect is per-definition (TALLNUT / PUMPKIN special spans).
            if (!PlantStackRules.OverlapsPlantForTarget(source, plantActor.State)) continue;
            // R164 Zombie::CheckSquish 6573: && CanTargetPlant(aPlant, theAttackType) for
            // ATTACKTYPE_DRIVE_OVER (Zombie.cpp 6376-6387). Awake CHERRY_BOMB/JALAPENO/DOOM/ICE
            // are not drive-over targets at all (Zomboni/Catapult pass them; sleeping DOOM/ICE
            // are targeted and only mSquished). Direct SquishAllInSquare callers (boss fireball/
            // stomp/RV, Gargantuar) never consult CanTargetPlant and are unchanged.
            if (!PlantStackRules.CanTargetPlant(source, plantActor.State, ZombiePlantAttackType.DriveOver,
                    EnsurePlantInstances(), this)) continue;
            // R162 B: Zombie::CheckSquish 6570-6575 uses GetPlantRect overlap, then
            // SquishAllInSquare(aPlant->mPlantCol,...) with the column stored at planting.
            // SUN_SHROOM/PUFF_SHROOM shift their visual X by up to ±5 around the cell
            // (e.g. col1 X=115); re-deriving the column from that jittered X with
            // PixelToGridX(115) yields col0, so |115-40| >= 30 made the squish miss and a
            // driving ZOMBONI passed through certain rows without crushing the plant.
            // Use the planted cell column, exactly like the original mPlantCol.
            var column = PlantStackRules.CellColumn(plantActor.State);
            return SquishPlantsInCellRequest(source, column, row, 0, driveOver: true);
        }
        return 0;
    }

    public int SquishPlantsInCellRequest(ActorInstance source, int column, int row, int selectedTargetHandle = 0, bool driveOver = false)
    {
        // v1.1.0 V110-22 (1051 Zombie.cpp 2086-2101, Gargantuar/REDEYE SMASH): the hammer
        // target from FindPlantTarget(CHEW) is resolved first. If it is a Spikerock, the source
        // applies 20 spike damage to the Gargantuar and one SpikeRockTakeDamage(50), and calls
        // SquishAllInSquare(CHEW) ONLY when that rock then died (mPlantHealth <= 0). If the rock
        // survived, the rest of the cell is not touched at all (previously this port squished
        // the Pumpkin/other cell plants unconditionally and never required the rock to die).
        var gargantuarSource = source.Definition.HasComponent("gargantuar");
        if (gargantuarSource && selectedTargetHandle != 0)
        {
            foreach (var snapshot in SnapshotActors())
            {
                if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row ||
                    snapshot.Handle != selectedTargetHandle) continue;
                if (!_actors.TryGetValue(snapshot.Handle, out var targetActor) ||
                    !GodotObject.IsInstanceValid(targetActor)) continue;
                if (PlantStackRules.CellColumn(targetActor.State) != column) continue;
                if (!PlantStackRules.IsSpikerock(targetActor.State)) continue;
                var rock = targetActor.State;
                var sp = rock.Definition.FindComponent("spikeweed");
                if (sp is not null && rock.GetComponent<SpikeweedComponent>() is { } rockComponent)
                {
                    var dmg = sp.GetInt("gargantuarCounterDamage", 20);
                    if (dmg > 0) ApplyDamageToActor((int)source.Handle, dmg, DamageKind.Normal, DamageFlags.Spike);
                    rockComponent.SpikeRockTakeDamage(rock, sp.GetInt("vehicleSelfDamage", 50), this);
                }
                if (!PlantStackRules.GargantuarSmashSquishesRestOfCell(true, !(rock.IsAlive && rock.Health > 0))) return 0;
                break;
            }
        }
        var handles = new List<int>();
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != row) continue;
            if (!_actors.TryGetValue(snapshot.Handle, out var cellActor) || !GodotObject.IsInstanceValid(cellActor)) continue;
            // R163 r163-garg-extra: SquishAllInSquare (Zombie.cpp 6483-6503) selects by the
            // planted mPlantCol, never by the drawn/jittered mX. Puff/Sun/Sea jitter (±5/±4)
            // can put mX across a PixelToGridX boundary (e.g. col1 X=115 => PixelToGridX 0)
            // while mPlantCol stays 1. The old |X - GridToPixelX(column)|<30 proximity filter
            // is not the source rule and would break for any jittered/wide-X plant; use the
            // fixed PlantCellColumn exactly like the source (same helper as SquishRequest).
            if (PlantStackRules.CellColumn(cellActor.State) != column) continue;
            // 1051 Zombie.cpp 6391-6410 SquishAllInSquare: ATTACKTYPE_DRIVE_OVER skips
            // IsSpiky (6491-6494), and SEED_SPIKEROCK is never passed to Plant::Squish (6496).
            // The Gargantuar/REDEYE Spikerock counter for the selected hammer target already ran
            // in the pre-pass above (Zombie.cpp 2089-2097); rocks in the cell are never squished.
            if (PlantStackRules.IsSpiky(cellActor.State))
            {
                var gargantuar = gargantuarSource;
                if ((gargantuar || driveOver) &&
                    PlantStackRules.SquishAllInSquareSkips(cellActor.State.Definition, driveOver))
                    continue;
                if (!gargantuar)
                {
                    // Direct Plant::Squish callers (boss stomp/RV, Zombie.cpp 9753-9762 and
                    // 9900-9909) squish every plant of the cell, including Spikeweed/Spikerock;
                    // those callers go through this host method with driveOver=false, so keep
                    // that path unchanged. Gargantuar SMASH uses SquishAllInSquare semantics.
                }
                // Gargantuar CHEW + plain Spikeweed: source only excludes SEED_SPIKEROCK, so an
                // ordinary Spikeweed inside a Pumpkin is squished together with the shell.
            }
            handles.Add(snapshot.Handle);
        }
        var squished = 0;
        foreach (var handle in handles)
        {
            if (!_actors.TryGetValue(handle, out var plantActor) || !GodotObject.IsInstanceValid(plantActor))
                continue;
            var plant = plantActor.State;
            if (!plant.IsPlant || !plant.IsAlive)
                continue;
            // Plant::Squish: DoSpecial instant plants, don't squish an active Squash, otherwise
            // enter the 500-tick mSquished state. Ordinary plants stay alive/targetable in the
            // plant slot until the source countdown expires in ActorSimulation.Step.
            if (ActorSimulation.SquishPlant(plant, new ActorContext(plant, this)))
                squished++;
        }
        _host?.Report(new ActorSceneEvent("squish", (int)source.Handle, squished, $"col={column} row={row}"));
        return squished;
    }
    // -------------------------------------------------------------------------------
    // r116 3-8 P_23 TORCHWOOD / FIRE_PEA / Z_15 DOLPHIN_RIDER bridge support
    // -------------------------------------------------------------------------------
    /// <summary>TorchwoodComponent.Tick -> Plant::UpdateTorchwood runs inside the actor tick,
    /// like the original plant update before the projectile loop. LevelRuntime owns the pool.</summary>
    public void TorchwoodConvertRequest(ActorInstance source)
    {
        if (_host is LevelRuntime runtime)
            runtime.ApplyTorchwoodConversion(source);
    }

    /// <summary>Live torchwood attack spans in _actors (board insertion) order.  AttackLeft =
    /// trunc(mX) + attackOffsetX; AttackRight = AttackLeft + attackWidth; Column = PixelToGridX(mX).
    /// The component parameters are the only source of geometry (no actor id switch).</summary>
    public IReadOnlyList<TorchwoodZone> TorchwoodZones()
    {
        // Every straight pea asks for zones once per 100 Hz tick. With no Torchwood on the
        // board the original scan allocated an empty list and still walked every actor.
        if (_torchwoodComponentActorCount == 0)
            return Array.Empty<TorchwoodZone>();
        var zones = new List<TorchwoodZone>();
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (!state.IsPlant || !state.IsAlive)
                continue;
            var component = state.Definition.FindComponent("torchwood");
            if (component is null)
                continue;
            var x = MathF.Truncate(state.X);
            var left = x + component.GetFloat("attackOffsetX", 50f);
            var right = left + component.GetFloat("attackWidth", 30f);
            var column = BoardGeometry.PixelToGridX((int)x);
            zones.Add(new TorchwoodZone(column, state.Row, left, right,
                component.GetString("peaProjectile", "PEA"),
                component.GetString("snowPeaProjectile", "SNOW_PEA"),
                component.GetString("fireProjectile", "FIRE_PEA"),
                component.GetString("convertCue", "firepea"),
                component.GetString("snowConvertCue", "throw")));
        }
        return zones;
    }

    public bool TryGetProjectileDefinition(string projectileId, out ProjectileDefinition definition)
    {
        if (_catalog is not null && _catalog.TryGetProjectile(projectileId, out definition!))
            return true;
        definition = null!;
        return false;
    }

    /// <summary>Zombie::RemoveColdEffects 8654-8666: clears mIceTrapCounter and mChilledCounter.
    /// Used by the FIRE_PEA direct hit before DoSplashDamage (Projectile.cpp 831-834).</summary>
    public bool RemoveColdEffectsFromActor(int handle)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return false;
        var state = actor.State;
        if (!state.IsZombie || !state.IsAlive)
            return false;
        state.RemoveColdEffects();
        actor.SyncVisualFrame();
        _tickSnapshotCache = null;
        return true;
    }
}
