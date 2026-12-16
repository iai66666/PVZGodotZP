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
public sealed class ActorSceneBridge : IActorSceneBridge, IActorHost, IActorCombatBridge
{
    private readonly Dictionary<long, Actor> _actors = new();
    private readonly Dictionary<long, int> _dyingTicks = new();
    private readonly List<ActorSpawnRequest> _requests = new();
    // Followers spawned from a zombie component during Tick (Dancer summon). They are promoted
    // into _actors after the current iteration so the dictionary is never mutated while iterated.
    private readonly List<Actor> _pendingSummons = new();
    private readonly LevelAssets _assets;
    private readonly ActorCatalog? _catalog;
    private Node2D? _entityLayer;
    private IActorSceneHost? _host;
    private GroundShadowLayer? _groundShadows;
    private readonly List<GroundShadowItem> _groundShadowItems = new();
    private int _activeCount;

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
    public int ActiveCount => _activeCount;
    public IReadOnlyList<ActorSpawnRequest> SpawnRequests => _requests;

    public void Initialize(Node2D entityLayer, IActorSceneHost host)
    {
        _entityLayer = entityLayer;
        _host = host;
        InstallGroundShadows();
    }

    /// <summary>
    /// Board::Draw ground-layer shadows (RENDER_LAYER_GROUND+3): zombie plantshadow top-left
    /// at (mPosX+23, mPosY+92) and pea IMAGE_PEA_SHADOWS at (mPosX+3, mShadowY=rowY+67
    /// on flat day rows). The layer sits
    /// under EntityRoot so every shadow is below plants/zombies and never follows flight Y.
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
            ZIndex = -3,
            PlantShadow = _assets.Texture("plantshadow.png"),
            NightPlantShadow = _assets.Texture("plantshadow2.png"),
            StageIsNight = BoardGeometry.StageIsNight(terrain),
            PeaShadow = _assets.Texture("pea_shadows.png"),
            Source = BuildGroundShadowItems,
        };
        entityRoot.AddChild(_groundShadows);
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
            if (!state.IsZombie || !state.IsAlive)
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
            _groundShadowItems.Add(new GroundShadowItem(
                state.Definition.GroundShadowWorldX(state.X),
                state.Definition.GroundShadowWorldY(state.Y),
                shadow.ScaleX, shadow.ScaleY, GroundShadowKind.Zombie));
        }

        if (_host is LevelRuntime runtime)
        {
            foreach (var projectile in runtime.Projectiles)
            {
                // Projectile::DrawShadow (FUN_0046e8c0): top-left = (mPosX + type dx, mShadowY)
                // where mShadowY = the ground-row anchor tracked at spawn (GridToPixelY+67 on
                // day rows), NOT the 28x28 pea image's flight Y. PEA dx=+3 scale 1;
                // SNOW_PEA dx=-1 scale 1.3; night/fog use IMAGE_PEA_SHADOWS cel column 1.
                if (!ProjectileShadow.TryAnchor(projectile.ProjectileId, projectile.X, projectile.ShadowY,
                        projectile.Row, layout.Terrain, projectile.ShadowOnHighGround, out var anchor))
                    continue;
                var kind = string.Equals(projectile.ProjectileId, "SNOW_PEA", StringComparison.OrdinalIgnoreCase)
                    ? GroundShadowKind.SnowPea
                    : GroundShadowKind.Pea;
                _groundShadowItems.Add(new GroundShadowItem(anchor.X, anchor.Y, anchor.ScaleX, anchor.ScaleY,
                    kind, anchor.CelCol));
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
                previewPosition: request.PreviewPosition);
            actor.State.IsPreview = request.IsPreview;
            actor.State.AiEnabled = request.AiEnabled;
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
                actor.ZIndex = 5 + (int)Math.Clamp(request.WorldY / 20f, 0f, 40f);
            }
            else
            {
                actor.ZIndex = 5 + Math.Max(0, request.Row) * 10;
            }
            _actors[actor.Handle] = actor;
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
            GD.PrintErr($"LEVEL actor spawn failed id={request.ActorId}: {exception}");
            return default;
        }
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
        List<long>? finished = null;
        foreach (var (handle, actor) in _actors)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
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
                    remove = ticks > limit;
                }
                if (remove)
                    (finished ??= new List<long>()).Add(handle);
            }
        }
        if (_pendingSummons.Count > 0)
        {
            foreach (var summoned in _pendingSummons)
            {
                if (GodotObject.IsInstanceValid(summoned))
                    _actors[summoned.Handle] = summoned;
            }
            _pendingSummons.Clear();
            _activeCount = _actors.Count;
        }
        if (finished != null)
        {
            foreach (var handle in finished)
            {
                if (_actors.Remove(handle, out var actor) && GodotObject.IsInstanceValid(actor))
                {
                    // Manual sibling limb particles (normal DropArm/DropHead) must not
                    // freeze when their owner leaves via DieNoLoot/ash in this same tick.
                    actor.PrepareForRemoval();
                    actor.QueueFree();
                }
                _dyingTicks.Remove(handle);
            }
            _activeCount = _actors.Count;
        }
        // r10: mower DropHead/DropArm particles live in the app particle system, not on
        // the actor, and update once per 100 Hz board tick. Advance tick-driven limb
        // particles at the end of every bridge tick so the spawn tick renders age 1
        // (PvzpParticleEmitter::SpawnParticle's immediate UpdateParticle) and a frame that
        // consumes several ticks never leaves them one frame behind.
        SyncTickDrivenLimbParticles(tick);
    }

    private void SyncTickDrivenLimbParticles(int tick)
    {
        if (_entityLayer is null)
            return;
        foreach (var child in _entityLayer.GetChildren())
        {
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
        _actors.Clear();
        _pendingSummons.Clear();
        _dyingTicks.Clear();
        _requests.Clear();
        _activeCount = 0;
        _entityLayer = null;
        _host = null;
        _groundShadows = null;
    }

    // IActorHost -----------------------------------------------------------------
    public int TickValue => _host?.Tick ?? 0;
    int IActorHost.Tick => _host?.Tick ?? 0;
    public bool IsNight => _host is { } host && BoardGeometry.StageIsNight(host.Layout.Terrain);
    public Mt19937 Rng => _host?.Rng ?? new Mt19937(1);
    public int RowCount => _host?.Layout.Rows ?? 5;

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

    /// <summary>r54 ice-shroom IceZombies: all on-board zombies in board (spawn) order, including
    /// pending summoned backup dancers that were appended to the original mZombies list.</summary>
    public IReadOnlyList<ActorInstance> ZombieInstances
    {
        get
        {
            var list = new List<ActorInstance>();
            foreach (var actor in _actors.Values)
                if (GodotObject.IsInstanceValid(actor) && actor.State.IsZombie && !actor.State.IsPreview)
                    list.Add(actor.State);
            foreach (var pending in _pendingSummons)
                if (GodotObject.IsInstanceValid(pending) && pending.State.IsZombie && !pending.State.IsPreview)
                    list.Add(pending.State);
            return list;
        }
    }

    /// <summary>
    /// Original Zombie::SummonBackupDancer → Board::AddZombie(backup, wave) then overwrite
    /// row/x/altitude/phase/relatedLeader. The actor's normal Initialize RNG draws are consumed
    /// (variant, x roll, groan, walker speed/variant) and the explicit X replaces the rolled one.
    /// Returns 0 when the row cannot hold zombies or the id is unknown.
    /// </summary>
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
            var y = GetRowY(row);
            var actor = Actor.Spawn(id, _catalog, _assets.ReanimLibrary, x, y, row, column: 0,
                aiEnabled: true, isPreview: false, host: this, handle: 0, idleAnimation: null,
                hideTracks: null, parent: _entityLayer, rollInitializeSpawnX: true,
                isFlagWave: false, previewPosition: null, relatedLeaderHandle: leader.Handle,
                summonSlot: slot);
            // SummonBackupDancer overwrites the rolled mPosX/mPosY with the slot values.
            actor.State.X = x;
            actor.State.Y = y;
            actor.Position = new Vector2(x, y);
            actor.SyncVisualFrame();
            _pendingSummons.Add(actor);
            _requests.Add(new ActorSpawnRequest(actorId, x, y, row, true, false, string.Empty,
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
    public bool HasLevelAwardDropped =>
        _host is LevelRuntime runtime && (runtime.LevelAwardActive || runtime.Phase == LevelPhase.Won);

    public float GetRowY(int row)
    {
        var layout = _host?.Layout ?? new BoardLayout(TerrainKind.Day, 5);
        var clamped = Math.Clamp(row, 0, layout.Rows - 1);
        // Zombie reanim origin sits 40 px above the row baseline in the original view.
        return BoardGeometry.GridToPixelY(0, clamped, layout.Terrain) - 40f;
    }

    public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            if (other.State.Row != actor.Row || other.State.X < actor.X - 20f)
                continue;
            if (other.State.MindControlled)
                continue; // EffectedByDamage: plant shots do not target a Hypno-charmed zombie
            if (best == null || other.State.X < best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health, best.Definition);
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
        if (source is null)
            return 0;
        var row = spec.Row;
        var hits = 0;
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.Row != row)
                continue;
            if (snapshot.MindControlled)
                continue;
            if (!RowAreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Row))
                continue;
            ApplyDamageToActor(snapshot.Handle, spec.Damage, spec.Kind, spec.Flags);
            hits++;
        }
        return hits;
    }

    /// <summary>
    /// UpdateScaredyShroom threat scan: living zombies within |row-actor.Row| &lt;= rowSpan
    /// whose GetZombieRect overlaps the inclusive circle (center, radius) by
    /// GetCircleRectOverlap. Uses the shared ordinary zombie body rect and ignores the
    /// result ordering (the original only needs the boolean).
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
            if (Math.Abs(other.State.Row - actor.Row) > Math.Max(0, rowSpan))
                continue;
            if (other.State.MindControlled)
                continue;
            if (!ExplosionGeometry.OverlapsZombieBody(centerX, centerY, radiusPixels, other.State.X, other.State.Y))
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
    /// GetRectOverlap is [attackLeft,attackRight] vs [zX+36,zX+78]; a zombie in ActorPhase.Attacking
    /// (mIsEating) widens the allowance by eatingExtraRange (aExtraRange=30 for Potato Mine).
    /// Highest weight = leftmost zombie body. Pole-vaulters are skipped while carrying/walking
    /// pre-vault and during the vault, matching the original PRE_VAULT/IN_VAULT exclusion.
    /// </summary>
    public bool TryGetZombieTargetInRange(ActorInstance actor, float attackLeft, float attackRight,
        float eatingExtraRange, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsZombie || !other.State.IsAlive)
                continue;
            if (other.State.Row != actor.Row || other.State.HeadDropped)
                continue;
            if (other.State.MindControlled)
                continue;
            if (other.State.HasComponent("vault") &&
                (other.State.Phase == ActorPhase.Vaulting || !other.State.Vaulted))
                continue;
            var zombieLeft = other.State.X + ExplosionGeometry.ZombieBodyLeft;
            var overlap = MathF.Min(attackRight, zombieLeft + ExplosionGeometry.ZombieBodyWidth) -
                          MathF.Max(attackLeft, zombieLeft);
            var extraRange = other.State.Phase == ActorPhase.Attacking ? MathF.Max(0f, eatingExtraRange) : 0f;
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
    /// attackRight] and every same-row living headed zombie body [zX+36,zX+78].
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
            if (other.State.Row != actor.Row || other.State.HeadDropped)
                continue;
            if (other.State.MindControlled)
                continue;
            var allowed = other.State.Phase == ActorPhase.Attacking
                ? MathF.Max(extraRange, eatingExtraRange)
                : extraRange;
            if (!MeleeTargetRules.IsInRange(attackLeft, attackRight, other.State.X, allowed))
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

    public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        foreach (var other in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(other) || !other.State.IsPlant || !other.State.IsAlive)
                continue;
            if (other.State.Row != actor.Row)
                continue;
            if (!other.State.CanBeEaten)
            {
                // Original Zombie::FindPlantTarget overlap>=20 against the ordinary zombie
                // attack rect [zX+20,zX+70] and plant rect [pX+10,pX+70]. It is used only
                // for a protected-but-still-selectable plant (armed/rising Potato Mine) so
                // the walker cannot stop at the legacy +60 boundary outside the mine's
                // FindTargetZombie aExtraRange=30 trigger (+49 max). The mine remains a
                // valid target: the walker enters Attacking and plays its eat pose, while
                // WalkerComponent and ActorSimulation reject every bite because CanBeEaten
                // is false. Edible plants keep the legacy target window unchanged.
                var zombieAttackLeft = actor.X + 20f;
                var zombieAttackRight = actor.X + 70f;
                var plantLeft = other.State.X + 10f;
                var plantRight = other.State.X + 70f;
                if (MathF.Min(zombieAttackRight, plantRight) - MathF.Max(zombieAttackLeft, plantLeft) < 20f)
                    continue;
            }
            else if (other.State.X > actor.X + 20f || actor.X - other.State.X > 60f)
            {
                continue;
            }
            if (best == null || other.State.X > best.X)
                best = other.State;
        }
        if (best == null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health, best.Definition,
            best.CanBeEaten, best.Sleeping);
        return true;
    }

    public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, int direction)
    {
        _host?.SpawnProjectile(new ActorProjectileRequest((int)owner.Handle, projectile.Id, x, y, row,
            direction * projectile.Speed, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage,
            projectile.ChillTicks, projectile.ChillSpeedFactor, projectile.MaxAgeTicks, projectile.ChillCue));
    }

    public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
    {
        if (_actors.TryGetValue(target.Handle, out var victim) && GodotObject.IsInstanceValid(victim))
        {
            if (ActorSimulation.ApplyDamage(victim.State, damage, kind, this))
                GD.Print($"LEVEL actor died handle={target.Handle} by {source.ActorId}");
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
            if (Math.Abs(snapshot.Row - source.Row) > Math.Max(0, radiusRows))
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
            spec.Row, rowSpan, spec.Damage, DamageKind.Explosion, spec.Flags));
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
        _host?.Report(new ActorSceneEvent("sun", (int)source.Handle, value, $"{x:F1},{y:F1}"));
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

    public void ReportActorEvent(in ActorEvent evt)
    {
        if (_actors.TryGetValue(evt.ActorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
            actor.OnActorEvent(evt);
        _host?.Report(new ActorSceneEvent(evt.Type.ToString(), (int)evt.ActorHandle, evt.A, evt.ActorId.ToString()));
    }

    public void PlayCue(string cue) => _host?.PlayCue(cue);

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

    public bool TryConsumeGraveStoneAt(float worldX, int row) =>
        _host is LevelRuntime runtime && runtime.TryConsumeGraveAt(worldX, row);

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

    public IReadOnlyList<ActorSnapshot> SnapshotActors()
    {
        var list = new List<ActorSnapshot>(_actors.Count);
        foreach (var actor in _actors.Values)
        {
            if (!GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            list.Add(new ActorSnapshot((int)state.Handle, state.ActorId.ToString(), state.IsZombie, state.IsPlant,
                state.X, state.Y, state.Row, state.Health, state.IsAlive, state.HeadDropped,
                state.MowerSquashStarted, state.HelmetHealth, state.HelmetMaxHealth,
                state.ShieldHealth, state.ShieldMaxHealth,
                state.ActiveHelmetType, state.ActiveShieldType, state.Definition.ExcludeFromWaveHealth,
                state.MindControlled, state.IceTrapTicks));
        }
        return list;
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
        if (died)
            GD.Print($"LEVEL actor died handle={handle} damage={damage}");
        return died;
    }

    public int ApplyHelmetOnlyDamage(int handle, int damage)
    {
        if (!_actors.TryGetValue(handle, out var actor) || !GodotObject.IsInstanceValid(actor))
            return 0;
        return ActorSimulation.ApplyHelmetOnlyDamage(actor.State, damage, this);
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
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            if (snapshot.MindControlled)
                continue; // EffectedByDamage(flags 127/other): player area attacks skip mind-controlled zombies
            if (!AreaDamageFilter.Hits(in spec, snapshot.X, snapshot.Y, snapshot.Row))
                continue;
            ApplyDamageToActor(snapshot.Handle, spec.Damage, spec.Kind, spec.Flags);
            hits++;
        }
        return hits;
    }

    // r39 SnowPea: original Projectile::DoImpact → Zombie::ApplyChill (ChilledTicks=1000, speed
    // x0.4 for SNOW_PEA). LevelRuntime calls this after the damage of a projectile whose
    // definition declares ChillTicks > 0. No effect on missing/dead/non-zombie handles.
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
        return newlyChilled;
    }
}
