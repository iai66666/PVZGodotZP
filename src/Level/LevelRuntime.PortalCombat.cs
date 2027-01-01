using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.0.21 portal_combat + invisighoul runtime (1051 Challenge.cpp 3143-3507,
/// 1636-1642/1807-1854, Board.cpp 2625-2633, Zombie.cpp 6217-6227/9314, Plant.cpp 4841-4930).
/// Data-driven by LevelDefinition.PortalCombat / InvisiGhoul; no level-id branches.</summary>
public sealed partial class LevelRuntime
{
    private sealed class PortalParticleRuntime
    {
        public ParticleEffectState State = null!;
        public int Row;
        public int PortalSerial;
    }

    private readonly List<PortalCombatPortal> _portalCombatPortals = new();
    private readonly List<PortalParticleRuntime> _portalParticles = new();
    private readonly List<ParticleEffectState>?[] _portalParticleRows = CreatePortalParticleRows();
    private int _portalCombatCounter;
    private int _nextPortalSerial = 1;

    private static List<ParticleEffectState>?[] CreatePortalParticleRows()
    {
        var rows = new List<ParticleEffectState>?[BoardGeometry.MaxRows];
        for (var i = 0; i < rows.Length; i++)
            rows[i] = new List<ParticleEffectState>();
        return rows;
    }

    public bool PortalCombatActive => Definition.PortalCombat is { Enabled: true };
    public bool InvisiGhoulActive => Definition.InvisiGhoul is { Enabled: true };
    public int PortalCombatCounter => _portalCombatCounter;
    public int PortalCombatRelocations { get; private set; }
    public int PortalCombatLastWarningTick { get; private set; } = -1;
    public int PortalCombatLastRelocateTick { get; private set; } = -1;
    public IReadOnlyList<PortalCombatPortal> PortalCombatPortals => _portalCombatPortals;
    /// <summary>Live portal particle states for one board row (scene layer source).</summary>
    public IReadOnlyList<ParticleEffectState> PortalParticlesForRow(int row) =>
        row >= 0 && row < _portalParticleRows.Length ? _portalParticleRows[row]! : Array.Empty<ParticleEffectState>();

    /// <summary>Board::InitLevel reset before StartBattle (InitializeBattle).</summary>
    private void ResetPortalCombat()
    {
        _portalCombatPortals.Clear();
        _portalParticles.Clear();
        for (var i = 0; i < _portalParticleRows.Length; i++)
            _portalParticleRows[i]!.Clear();
        _portalCombatCounter = 0;
        _nextPortalSerial = 1;
        PortalCombatRelocations = 0;
        PortalCombatLastWarningTick = -1;
        PortalCombatLastRelocateTick = -1;
    }

    /// <summary>Challenge::StartLevel 507-510 → PortalStart 3143-3179. Called at StartBattle.
    /// Creates the four open portals and sets counter 9000; wave/conveyor counters are 200
    /// via FirstCountdownReplay/StartCountdownTicks data.</summary>
    private void StartPortalCombatLevel()
    {
        if (Definition.PortalCombat is not { Enabled: true } cfg)
            return;
        _portalCombatCounter = cfg.StartCounterTicks;
        foreach (var spawn in cfg.Portals)
        {
            var kind = string.Equals(spawn.Kind, "square", StringComparison.OrdinalIgnoreCase)
                ? PortalKind.Square : PortalKind.Circle;
            var portal = PortalCombatPortal.Open(_nextPortalSerial++, kind, spawn.Column, spawn.Row);
            _portalCombatPortals.Add(portal);
            Audio.PlayCue("portal");
            GD.Print($"LEVEL portal open serial={portal.Serial} kind={kind} col={portal.Column} row={portal.Row} " +
                     $"counter={_portalCombatCounter}");
        }
    }

    /// <summary>Board::Update → UpdateGridItems (before UpdateGame/Bridge.Tick). Advances the
    /// attached portal reanimations at 12 fps and manages GridItem::UpdatePortal pulse switch,
    /// particle creation, disappear completion/GridItemDie. Grid item reanims are attachments
    /// so EffectSystem::Update does not advance them; only this path does (once per tick).</summary>
    private void UpdatePortalGridItems()
    {
        if (_portalCombatPortals.Count == 0 && _portalParticles.Count == 0)
            return;
        AdvancePortalParticles();
        for (var i = _portalCombatPortals.Count - 1; i >= 0; i--)
        {
            var portal = _portalCombatPortals[i];
            portal.TickAnimation();
            if (portal.IsOpen)
            {
                if (!portal.Looping && portal.AnimName == "anim_appear" && portal.LoopCount > 0)
                {
                    portal.SwitchToPulse();
                    SpawnPortalParticle(portal);
                    GD.Print($"LEVEL portal pulse serial={portal.Serial} col={portal.Column} row={portal.Row} " +
                             $"tick={BattleTick}");
                }
            }
            else if (portal.AnimationFinished)
            {
                KillPortalParticles(portal.Serial);
                GD.Print($"LEVEL portal die serial={portal.Serial} tick={BattleTick}");
                _portalCombatPortals.RemoveAt(i);
            }
        }
    }

    private void AdvancePortalParticles()
    {
        for (var i = _portalParticles.Count - 1; i >= 0; i--)
        {
            var particle = _portalParticles[i];
            particle.State.Step();
            if (!particle.State.Finished)
                continue;
            _portalParticleRows[particle.Row]?.Remove(particle.State);
            _portalParticles.RemoveAt(i);
        }
    }

    private void SpawnPortalParticle(PortalCombatPortal portal)
    {
        var key = PortalCombatRules.ParticleKey(portal.Kind);
        if (!ParticleCatalog.TryGet(key, out var definition))
        {
            GD.PushWarning($"LEVEL portal particle '{key}' missing from ParticleCatalog");
            return;
        }
        var rowZeroY = BoardGeometry.GridToPixelY(0, portal.Row, Plan.Terrain);
        var (x, y) = PortalCombatRules.ParticlePosition(portal.Kind, portal.Column, portal.Row, rowZeroY);
        // Presentation-only deterministic seed: GridItem::UpdatePortal AddTodParticle does not
        // consume the shared board RNG.
        var seed = unchecked((uint)portal.Serial * 2654435761u ^ (uint)(BattleTick + 1) * 2246822519u ^ 0x504F5254u);
        var state = new ParticleEffectState(definition, x, y, seed);
        _portalParticles.Add(new PortalParticleRuntime { State = state, Row = portal.Row, PortalSerial = portal.Serial });
        if (portal.Row >= 0 && portal.Row < _portalParticleRows.Length)
            _portalParticleRows[portal.Row]!.Add(state);
        portal.ParticleSpawned = true;
        GD.Print($"LEVEL portal particle add serial={portal.Serial} kind={key} x={x:F1} y={y:F1} row={portal.Row}");
    }

    private void KillPortalParticles(int portalSerial)
    {
        for (var i = _portalParticles.Count - 1; i >= 0; i--)
        {
            var particle = _portalParticles[i];
            if (particle.PortalSerial != portalSerial)
                continue;
            particle.State.KillImmediately();
            if (particle.Row >= 0 && particle.Row < _portalParticleRows.Length)
                _portalParticleRows[particle.Row]!.Remove(particle.State);
            _portalParticles.RemoveAt(i);
        }
    }

    /// <summary>Challenge::Update 2204-2207 → UpdatePortalCombat. Runs after UpdateWaves/Fog/
    /// conveyor (called by Step after TickConveyorAfterWaves) and consumes shared RNG only
    /// when MoveAPortal picks (two NextBelow draws: portal then grid).</summary>
    private void TickPortalCombatAfterWaves()
    {
        if (Definition.PortalCombat is not { Enabled: true } cfg)
            return;
        for (var i = 0; i < _portalCombatPortals.Count; i++)
        {
            var portal = _portalCombatPortals[i];
            if (portal.IsOpen)
                UpdatePortal(portal);
        }
        if (_levelAwardActive || _levelAwardCollecting || Phase == LevelPhase.Won)
        {
            if (BoardAdviceKey == "ADVICE_PORTAL_RELOCATING")
                ClearBoardAdvice();
            return;
        }
        _portalCombatCounter--;
        if (_portalCombatCounter == cfg.RelocateWarningTicks)
        {
            ShowBoardAdvice("ADVICE_PORTAL_RELOCATING");
            PortalCombatLastWarningTick = BattleTick;
            GD.Print($"LEVEL portal warning tick={BattleTick} counter={_portalCombatCounter}");
        }
        else if (_portalCombatCounter <= 0)
        {
            if (BoardAdviceKey == "ADVICE_PORTAL_RELOCATING")
                ClearBoardAdvice();
            _portalCombatCounter = cfg.RelocateEveryTicks;
            MoveAPortal();
        }
    }

    /// <summary>Challenge::UpdatePortal 3182-3255 for one open portal.
    /// Portals are processed in grid-item creation order; zombies in board order;
    /// projectiles in _projectiles order; mowers in row order.</summary>
    private void UpdatePortal(PortalCombatPortal portal)
    {
        var other = PortalCombatRules.GetOtherPortal(_portalCombatPortals, portal);
        if (other is null)
            return;

        if (Bridge is IActorCombatBridge combat && Bridge is ActorSceneBridge sceneBridge)
        {
            foreach (var zombie in combat.SnapshotActors())
            {
                if (!zombie.IsZombie || !zombie.IsAlive || zombie.Row != portal.Row)
                    continue;
                var state = sceneBridge.TryGetActorState(zombie.Handle);
                if (state is null || state.LastPortalX == portal.Column)
                    continue;
                var walkingBackwards = zombie.MindControlled;
                if (!PortalCombatRules.TryZombieTeleport(portal.Column, portal.Row, other.Column, other.Row,
                        zombie.X, zombie.Body.Left, zombie.Body.Width, walkingBackwards, out var newX, out var newRow))
                    continue;
                // Zombie.cpp 3200-3205: after writing the destination mPosX, SetRow and
                // aZombie->GetPosYBasedOnRow(newRow) include THIS zombie's type offset.
                var newY = GetRowYForRow(Plan, newRow, newX) + state.RowYOffset;
                if (!sceneBridge.TeleportZombieForPortal(zombie.Handle, newX, newRow, newY, other.Column))
                    continue;
                GD.Print($"LEVEL portal zombie handle={zombie.Handle} from=({portal.Column},{portal.Row}) " +
                         $"to=({other.Column},{other.Row}) x={newX:F1} y={newY:F1} tick={BattleTick}");
            }
        }

        for (var i = 0; i < _projectiles.Count; i++)
        {
            var projectile = _projectiles[i];
            if (projectile.Motion != ProjectileMotionKind.Straight || projectile.Row != portal.Row ||
                projectile.LastPortalX == portal.Column)
                continue;
            if (!PortalCombatRules.TryProjectileTeleport(portal.Column, portal.Row, other.Column, other.Row,
                    projectile.X, projectile.Y, projectile.ShadowY,
                    projectile.CollisionLeftExtend, (int)projectile.CollisionRightExtend,
                    out var newX, out var newY, out var newShadowY, out var newRow))
                continue;
            projectile.LastPortalX = other.Column;
            projectile.PortalTeleport(newX, newY, newShadowY, newRow);
            GD.Print($"LEVEL portal projectile id={projectile.Id} type={projectile.ProjectileId} " +
                     $"from=({portal.Column},{portal.Row}) to=({other.Column},{other.Row}) " +
                     $"x={newX:F1} y={newY:F1} tick={BattleTick}");
        }

        foreach (var mower in _mowers.Values)
        {
            if (mower.Phase != MowerPhase.Running || mower.Row != portal.Row ||
                mower.LastPortalX == portal.Column)
                continue;
            if (Math.Abs((int)mower.X + 45 - (portal.Column * 80 + 25)) > 20)
                continue;
            var oldRow = mower.Row;
            mower.X = other.Column * 80f + 25f;
            mower.Row = other.Row;
            mower.Y += (other.Row - oldRow) * 100f;
            mower.LastPortalX = other.Column;
            GD.Print($"LEVEL portal mower from=({portal.Column},{oldRow}) to=({other.Column},{other.Row}) " +
                     $"x={mower.X:F1} y={mower.Y:F1} tick={BattleTick}");
            // 1051 Challenge::UpdatePortal mower branch 3251 calls aLawnMower->Update() right after
            // the teleport in the same Challenge::Update tick: that mower runs one full LawnMower
            // update (row collision/MowZombie, chomp speed, movement, pool/bounds, reanim) now.
            if (Bridge is IActorCombatBridge mowerCombat)
            {
                AdvanceMowerCombat(mowerCombat, mower);
                GD.Print($"LEVEL portal mower same-tick Update row={mower.Row} x={mower.X:F1} y={mower.Y:F1} " +
                         $"chomp={mower.ChompTicks} runTicks={mower.RunTicks} kills={mower.Kills} phase={mower.Phase}");
            }
        }
    }

    /// <summary>Challenge::MoveAPortal 3286-3333: pick one open portal (all weights 1), pick
    /// a free grid cell (x outer 0..9, y inner 0..4) whose column AND row both differ from
    /// the other portal of that pair, append a new portal of the same type (OpenPortal), then
    /// close the old one. Both weighted picks consume the shared board RNG (NextBelow).</summary>
    private void MoveAPortal()
    {
        var open = new List<PortalCombatPortal>();
        foreach (var portal in _portalCombatPortals)
            if (portal.IsOpen) open.Add(portal);
        if (open.Count == 0)
            return;
        var chosen = open[_rng.NextBelow(open.Count)];
        var other = PortalCombatRules.GetOtherPortal(_portalCombatPortals, chosen);
        if (other is null)
            return;
        var cells = new List<(int X, int Y)>();
        for (var x = 0; x < 10; x++)
        for (var y = 0; y < 5; y++)
        {
            if (PortalCombatRules.GetPortalAt(_portalCombatPortals, x, y) is not null)
                continue;
            if (other.Column == x || other.Row == y)
                continue;
            cells.Add((x, y));
        }
        if (cells.Count == 0)
            return;
        var cell = cells[_rng.NextBelow(cells.Count)];
        var oldColumn = chosen.Column;
        var oldRow = chosen.Row;
        var movedKind = chosen.Kind;
        var newPortal = PortalCombatPortal.Open(_nextPortalSerial++, movedKind, cell.X, cell.Y);
        _portalCombatPortals.Add(newPortal);
        chosen.BeginClose();
        KillPortalParticles(chosen.Serial);
        Audio.PlayCue("portal");
        PortalCombatRelocations++;
        PortalCombatLastRelocateTick = BattleTick;
        GD.Print($"LEVEL portal relocate count={PortalCombatRelocations} kind={movedKind} " +
                 $"old=({oldColumn},{oldRow}) new=({cell.X},{cell.Y}) tick={BattleTick} " +
                 $"other=({other.Column},{other.Row})");
    }

    /// <summary>Board::PickRowForNewZombie 2625-2628 override: Portal Combat row weight.
    /// Returns null when not in Portal Combat so the normal mower-protection formula applies.</summary>
    private float? PortalRowWeightOverride(int row)
    {
        if (Definition.PortalCombat is not { Enabled: true } cfg)
            return null;
        return PortalCombatRules.RowSpawnWeight(_portalCombatPortals, row,
            cfg.RowWeightNearMower, cfg.RowWeightWithPortal, cfg.RowWeightWithoutPortal);
    }

    /// <summary>Board::PickRowForNewZombie 2630-2633: Invisi-ghoul wave<=3 zeroes row 5.
    /// Returns null for every other row/wave so the normal weight applies.</summary>
    private float? InvisiGhoulRowWeightOverride(int row, int waveIndex)
    {
        if (Definition.InvisiGhoul is not { Enabled: true } cfg)
            return null;
        return waveIndex <= cfg.BottomRowExcludedThroughWave && row == 5 ? 0f : null;
    }

    /// <summary>Zombie.cpp 6217-6227/9314: in Invisi-ghoul every battle zombie skips its body
    /// reanim AND shadow; wave/street preview zombies (mFromWave==ZOMBIE_WAVE_UI) stay visible.
    /// Presentation checks this through IActorHost.IsZombieBodyRenderVisible.</summary>
    public bool IsZombieBodyRenderVisible(ActorInstance state)
    {
        if (Definition.InvisiGhoul is not { Enabled: true, HideBattleBodies: true })
            return true;
        if (!state.IsZombie || state.IsPreview)
            return true;
        return false;
    }

    /// <summary>1051 Plant::FindTargetZombie 4841-4930 portal branch for PEASHOOTER/CACTUS/
    /// REPEATER: row check replaced by CanTargetZombieWithPortals; attack-rect overlap is
    /// skipped entirely; leftmost zombie rect X wins (strict &gt; keeps first on ties).</summary>
    public bool TryGetPortalCombatTarget(ActorInstance actor, DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        if (Definition.PortalCombat is not { Enabled: true } || Bridge is not IActorCombatBridge combat)
            return false;
        var seed = actor.Definition.LegacyId;
        if (seed is not ("PEASHOOTER" or "CACTUS" or "REPEATER"))
            return false;
        var plantColumn = actor.PlantCellColumn >= 0 ? actor.PlantCellColumn : (int)(actor.X / 80f);
        ActorSnapshot? best = null;
        var bestLeft = float.PositiveInfinity;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            if (!snapshot.EffectedByDamage(rangeFlags))
                continue;
            if (!PortalCombatRules.CanTargetZombieWithPortals(_portalCombatPortals, plantColumn, actor.Row,
                    snapshot.Row, snapshot.X))
                continue;
            var left = snapshot.X + snapshot.Body.Left;
            if (best is null || left < bestLeft)
            {
                best = snapshot;
                bestLeft = left;
            }
        }
        if (best is not { } chosen)
            return false;
        target = new ActorTarget(chosen.Handle, new ActorId(chosen.ActorId), chosen.X, chosen.Y, chosen.Row,
            chosen.Health, null, true, false);
        return true;
    }
}
