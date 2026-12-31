using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.0.21 owner r165-minigame: data-driven runtime hooks for Column, Bobsled Bonanza,
/// Zombies on Speed and the Final Boss challenge. No level-id branches; field names are data.</summary>
public sealed partial class LevelRuntime
{
    public bool ColumnLikeActive => Definition.ColumnLike is { Enabled: true };
    public int ColumnLikeInterWaveCountdownTicks => ColumnLikeActive ? Definition.ColumnLike!.InterWaveCountdownTicks : 0;
    public bool SpeedChallengeActive => Definition.SpeedChallenge is { Enabled: true };
    public bool BobsledBonanzaActive => Definition.BobsledBonanza is { Enabled: true };

    /// <summary>Challenge::StartLevel 206-216: every non-pool row mIceMinX=400 and mIceTimer=0x7FFFFFFF.</summary>
    private void ApplyBobsledBonanzaIce()
    {
        if (Definition.BobsledBonanza is not { Enabled: true } cfg)
            return;
        for (var row = 0; row < Plan.Rows; row++)
        {
            if (cfg.ExcludePoolRows && BoardGeometry.IsWaterRow(Plan.Terrain, row))
                continue;
            _iceMinX[row] = cfg.IceMinX;
            _iceTimer[row] = Math.Max(1, cfg.IceTicks);
            GD.Print($"LEVEL bobsled ice init row={row} minX={_iceMinX[row]:F1} ticks={_iceTimer[row]}");
        }
    }

    /// <summary>Board::Planting 3892-3918: Column Like You See 'Em plants the SAME seed in every
    /// other row of the chosen column that passes the shared CanPlantAt predicate. One sun cost
    /// / one card use (TryPlant already charged it). WALL_NUT/TALL_NUT and PUMPKIN first remove
    /// the same-kind normal plant in that row, exactly like the source loop.</summary>
    private static readonly HashSet<string> ColumnReplaceSameNormal = new(StringComparer.OrdinalIgnoreCase)
    {
        "WALL_NUT", "TALL_NUT",
    };

    private void ApplyColumnLikePlanting(BattleCardState card, int gridX, int gridY, string placementActorId, string imitaterTargetId)
    {
        if (!ColumnLikeActive || Bridge is not IActorCombatBridge combat)
            return;
        // 1051 Board::Planting 3703 uses aPlantingSeedType = GetSeedTypeInCursor(): an Imitater
        // card is its copied target type. The source column loop (3982-3988) kills the same-kind
        // plant using that effective type, not the IMITATER packet id.
        Bridge.TryGetActorDefinition(placementActorId, out var placedDefinition);
        var placementSeedId = placedDefinition?.LegacyId ?? card.CardId;
        var isPumpkin = FirstAidRules.IsPumpkin(placementSeedId);
        var rowX = BoardGeometry.GridToPixelX(gridX);
        for (var row = 0; row < Plan.Rows; row++)
        {
            if (row == gridY)
                continue;
            if (!CanPlantSeedAt(placementActorId, gridX, row))
                continue;
            FindPlantsAtCell(rowX, row, out _, out var pumpkinPlant, out var normalPlant);
            if (ColumnReplaceSameNormal.Contains(placementSeedId) && normalPlant is { } normal &&
                string.Equals(SnapshotDefinition(normal).LegacyId, placementSeedId, StringComparison.OrdinalIgnoreCase))
                combat.ApplyDamageToActor(normal.Handle, 1_000_000, DamageKind.Shovel);
            if (isPumpkin && pumpkinPlant is { } pumpkin &&
                string.Equals(SnapshotDefinition(pumpkin).LegacyId, placementSeedId, StringComparison.OrdinalIgnoreCase))
                combat.ApplyDamageToActor(pumpkin.Handle, 1_000_000, DamageKind.Shovel);
            var rowY = BoardGeometry.GridToPixelY(gridX, row, Plan.Terrain);
            var handle = Bridge.Spawn(new ActorSpawnRequest(card.ActorId, rowX, rowY, row,
                true, false, string.Empty, Array.Empty<string>(),
                ImitaterTargetId: imitaterTargetId, IsImitaterCopy: false));
            if (handle.Id == 0)
                continue;
            _plantHandles.Add(handle);
            _plantsPlaced++;
            GD.Print($"LEVEL column plant id={card.ActorId} grid=({gridX},{row}) sunLeft={_battleSun}");
        }
    }

    /// <summary>Challenge::Update 1949-1952 (GAMEMODE_CHALLENGE_SPEED): while SCENE_PLAYING,
    /// mBoard->UpdateGame() is called a SECOND time after Board::Update's own UpdateGame. In
    /// this port Board::UpdateGameObjects is Bridge.Tick (+mower advance) and the rest of
    /// UpdateGame maps to UpdateBattle; mMainCounter (BattleTick) and every countdown advance
    /// twice per board update, while the challenge-level timers (conveyor etc.) stay once.</summary>
    private void RunSpeedSecondGameUpdate()
    {
        if (!SpeedChallengeActive || Phase != LevelPhase.Battle)
            return;
        Bridge.Tick(Tick);
        (Bridge as ActorSceneBridge)?.RefreshHighGroundStates(Plan.Terrain);
        CleanupLaddersWithoutPlants();
        AdvanceMowers();
        BattleTick++;
        // B05-B07: only the UpdateGame portion (UpdateGameObjects equivalents + sun/wave/ice/fog/
        // progress/counters); never the outer EffectSystem/reanim, GridItems, Dave/Challenge or
        // UpdateLevelEndSequence (mower gold coins) a second time.
        UpdateBattle(gameUpdateOnly: true);
    }
}
