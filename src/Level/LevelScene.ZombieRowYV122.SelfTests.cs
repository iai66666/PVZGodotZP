using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.2.2 row-y: 1051 Zombie::GetPosYBasedOnRow 7951-7976 adds ZOMBIE_BALLOON -30
/// and ZOMBIE_POGO -16 to Board::GetPosYBasedOnRow(mPosX+40,row)-30. Pure formula +
/// ActorSimulation spawn/walk for all 33 zombie definitions in every terrain, plus actual
/// LevelScene bridge spawn/walk for the current real runtime terrain. Run with
/// --selftest-row-y (optionally --level=DAY/POOL/ROOF id) in a windowed or headless process.</summary>
public sealed partial class LevelScene
{
    private static readonly string[] RowY122Ids = Enumerable.Range(1, 33).Select(i => $"Z_{i:D2}").ToArray();

    /// <summary>Independent transcription of 1051 Board.cpp 9099-9159 + Zombie.cpp 7951-7976.</summary>
    private static float RowY122Expected(TerrainKind terrain, float zombieX, int row, float rowYOffset)
    {
        float boardY;
        if (terrain == TerrainKind.Roof)
        {
            var sampleX = zombieX + 40f;
            var slope = sampleX < 440f ? (440f - sampleX) * 0.25f : 0f;
            boardY = row * 85f + 70f + slope;
        }
        else if (terrain is TerrainKind.Pool or TerrainKind.Fog)
            boardY = row * 85f + 80f;
        else
            boardY = row * 100f + 80f;
        return boardY - 30f + rowYOffset;
    }

    private void RowY122Check(string name, bool ok, string detail)
    {
        Check(name, ok);
        GD.Print($"ROWY122 {(ok ? "PASS" : "FAIL")} {name} :: {detail}");
    }

    private void RunZombieRowYV122SelfTest()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var defs = RowY122Ids.Select(id => catalog.Get(id)).ToArray();
        var terrains = new[] { TerrainKind.Day, TerrainKind.Night, TerrainKind.Pool, TerrainKind.Fog, TerrainKind.Roof };
        RowY122Check("row-y v122: 33 authoritative zombie definitions loaded",
            defs.Length == 33 && defs.All(d => d.Kind == ActorKind.Zombie), string.Join(",", defs.Select(d => d.Id)));
        var balloon = defs.Single(d => d.Id == "Z_17");
        var pogo = defs.Single(d => d.Id == "Z_19");
        RowY122Check("row-y v122: BALLOON Z_17 data RowYOffset=-30; POGO Z_19=-16; all other zombies 0",
            balloon.Balloon != null && balloon.Balloon.RowYOffset == -30f &&
            pogo.Pogo != null && pogo.Pogo.RowYOffset == -16f &&
            defs.Where(d => d.Id is not ("Z_17" or "Z_19")).All(d => (d.Balloon?.RowYOffset ?? 0f) == 0f && (d.Pogo?.RowYOffset ?? 0f) == 0f),
            $"Z17 balloon={balloon.Balloon?.RowYOffset} Z19 pogo={pogo.Pogo?.RowYOffset}");
        // Pure Board formula table (all rows, representative X and both slope threshold views).
        var geometryOk = true; var geomDetail = string.Empty;
        foreach (var terrain in terrains)
        {
            var rows = BoardGeometry.RowsFor(terrain);
            var xs = terrain == TerrainKind.Roof ? new[] { 0f, 100f, 200f, 399.5f, 400f, 500f, 780f } : new[] { 0f, 400f, 780f };
            foreach (var row in Enumerable.Range(0, rows))
            foreach (var x in xs)
            {
                var exp = RowY122Expected(terrain, x, row, 0f);
                var act = BoardGeometry.GetZombiePosYBasedOnRow(x, row, terrain);
                if (MathF.Abs(exp - act) > 0.001f) { geometryOk = false; geomDetail += $" {terrain}/r{row}/x{x}={act}!=exp{exp};"; }
            }
        }
        RowY122Check("row-y v122: BoardGeometry ordinary Zombie anchor table all terrains/rows/x", geometryOk,
            geomDetail.Length > 0 ? geomDetail : "Day/Night 50+100r; Pool/Fog 50+85r; Roof 40+85r+slope(440-(x+40)); slope only x<400");
        var arg3995 = BoardGeometry.GetPosYBasedOnRow(439.5f, 2, TerrainKind.Roof);
        var arg400 = BoardGeometry.GetPosYBasedOnRow(440f, 2, TerrainKind.Roof);
        var z3995 = BoardGeometry.GetZombiePosYBasedOnRow(399.5f, 2, TerrainKind.Roof);
        var z400 = BoardGeometry.GetZombiePosYBasedOnRow(400f, 2, TerrainKind.Roof);
        RowY122Check("row-y v122: roof slope boundaries Board arg<440 and Zombie mPosX<400 (x+40)",
            MathF.Abs(arg3995 - arg400 - 0.125f) < 0.001f && MathF.Abs(z3995 - z400 - 0.125f) < 0.001f && arg400 == 240f && z400 == 210f,
            $"Board(arg439.5={arg3995},440={arg400}); Zombie(x399.5={z3995},400={z400}); special Z17 x400={RowY122Expected(TerrainKind.Roof,400,2,-30f)} Z19 x400={RowY122Expected(TerrainKind.Roof,400,2,-16f)} x0 Z17={RowY122Expected(TerrainKind.Roof,0,2,-30f)} Z19={RowY122Expected(TerrainKind.Roof,0,2,-16f)}");
        // Pure ActorSimulation: every definition in every terrain. Flat rows cover every row;
        // Roof covers every row at high X plus row2 at both slope sides and the x=400 boundary.
        long handle = 1220000;
        foreach (var terrain in terrains)
        {
            var rows = BoardGeometry.RowsFor(terrain);
            var samples = new List<(int Row, float X)>();
            for (var row = 0; row < rows; row++) samples.Add((row, terrain == TerrainKind.Roof ? 520f : 520f));
            if (terrain == TerrainKind.Roof)
                foreach (var x in new[] { 0f, 200f, 399.5f, 400f, 500f }) samples.Add((2, x));
            var spawnOk = true; var walkOk = true; var details = new List<string>(); var spawns = 0; var walks = 0; var worst = 0f;
            foreach (var def in defs)
            {
                var offset = def.Balloon?.RowYOffset ?? def.Pogo?.RowYOffset ?? 0f;
                foreach (var (row, x) in samples)
                {
                    var host = new NullActorHost((uint)(0x122000 + handle)) { Terrain = terrain };
                    var actor = ActorSimulation.Spawn(catalog, def, handle++, x, 0f, row, 0, true, host);
                    spawns++;
                    // Bungee Initialize Picks its target row/X/Y inside OnSpawn; every other type
                    // keeps the generic Initialize mPosY from the requested (row,x), even Boss
                    // which later overrides X only and then catches up at 1 px/tick.
                    var expected = def.HasComponent("bungee")
                        ? RowY122Expected(terrain, actor.X, actor.Row, offset)
                        : RowY122Expected(terrain, x, row, offset);
                    var isBungee = def.HasComponent("bungee");
                    if (MathF.Abs(actor.Y - expected) > 0.01f || actor.RowYOffset != offset || (!isBungee && actor.Row != row))
                    {
                        spawnOk = false; if (details.Count < 16) details.Add($"spawn {def.Id}/{terrain}/r{row}/x{actor.X}: gotY={actor.Y} exp={expected} off={actor.RowYOffset}/{offset}");
                    }
                    var initialResidual = MathF.Abs(actor.Y - RowY122Expected(terrain, actor.X, actor.Row, offset));
                    for (var t = 0; t < 8; t++) ActorSimulation.Step(actor, host);
                    walks++;
                    if (!actor.IsAlive) continue;
                    var wantAfter = RowY122Expected(terrain, actor.X, actor.Row, actor.RowYOffset);
                    var residual = MathF.Abs(actor.Y - wantAfter);
                    // Ordinary actors track the source anchor within 1px. A pinned Boss sample on
                    // the roof starts at its pre-OnSpawn X=0 anchor then X becomes700; source
                    // UpdateZombiePosition closes exactly 1px/tick, so after 8 ticks its residual
                    // must be initialGap-8 (not hidden under a loose max bound). Keep worstResidual
                    // only for the steady-state <=1px population so the summary cannot mislead.
                    float allowedResidual;
                    if (initialResidual > 1.001f)
                        allowedResidual = MathF.Abs(MathF.Max(0f, initialResidual - 8f)) + 0.05f;
                    else
                    {
                        allowedResidual = 1.001f;
                        worst = MathF.Max(worst, residual);
                    }
                    if (residual > allowedResidual)
                    {
                        walkOk = false; if (details.Count < 16) details.Add($"walk8 {def.Id}/{terrain}/r{row}/x{actor.X}: gotY={actor.Y} want={wantAfter} residual={residual} allowed={allowedResidual} off={actor.RowYOffset}");
                    }
                }
            }
            var sampleText = $"rows={rows} spawns={spawns} walked8={walks} worstResidual={worst:F4}";
            RowY122Check($"row-y v122 pure spawn: all33 x {terrain}", spawnOk, sampleText + (details.Count > 0 ? " | " + string.Join(" ; ", details.Take(6)) : ""));
            RowY122Check($"row-y v122 pure walk8: all33 x {terrain} still on source anchor (<=1px)", walkOk, sampleText + (details.Count > 0 ? " | " + string.Join(" ; ", details.Skip(6).Take(6)) : ""));
        }

        // Actual LevelScene runtime + actual bridge for the level supplied on the command line.
        var terrainNow = _runtime.Plan.Terrain;
        var rowNow = Math.Min(2, _runtime.Layout.Rows - 1);
        // Real Boss OnSpawn overrides mPosX=700 without rewriting the Initialize Y. Use the
        // same final X for the real-runtime table so every type is sampled at its canonical
        // spawn anchor; pure ActorSimulation above separately covers left-slope Roof X and
        // the Boss 1px/tick catch-up behavior from a pinned non-700 X.
        var xNow = terrainNow == TerrainKind.Roof ? 700f : 520f;
        if (_runtime.Bridge is not ActorSceneBridge sceneBridge) { Check("row-y v122 real runtime actor bridge", false); return; }
        var realHandles = new List<int>(); var realOk = true; var realWalkOk = true; var realDetails = new List<string>(); var realCount = 0;
        foreach (var id in RowY122Ids)
        {
            var h = sceneBridge.Spawn(new ActorSpawnRequest(id, xNow, 0f, rowNow, true, false, string.Empty, Array.Empty<string>()));
            var state = sceneBridge.TryGetActorState(h.Id);
            if (state is null) { realOk = false; realDetails.Add($"{id}: no state"); continue; }
            realHandles.Add(h.Id); realCount++;
            // Bungee picks its target row inside Spawn; compare with its actual final row.
            var want = RowY122Expected(terrainNow, state.X, state.Row, state.RowYOffset);
            if (MathF.Abs(state.Y - want) > 0.01f || state.RowYOffset != (state.Definition.Balloon?.RowYOffset ?? state.Definition.Pogo?.RowYOffset ?? 0f))
            { realOk = false; realDetails.Add($"{id}: gotY={state.Y} want={want} off={state.RowYOffset}"); }
        }
        RowY122Check($"row-y v122 REAL runtime spawn: all33 at {_definition.Id}/{terrainNow} row={rowNow} x={xNow}", realOk,
            $"spawned={realCount}/33 " + (realDetails.Count > 0 ? string.Join(" ; ", realDetails.Take(8)) : "all State.Y == source mPosY incl Z17 -30 / Z19 -16"));
        // Let the real production runtime step these actors through the actual bridge.
        for (var t = 0; t < 4; t++) _runtime.Step();
        foreach (var h in realHandles)
        {
            var state = sceneBridge.TryGetActorState(h);
            if (state is null || !state.IsAlive) continue;
            var want = RowY122Expected(terrainNow, state.X, state.Row, state.RowYOffset);
            var residual = MathF.Abs(state.Y - want);
            if (residual > 1.001f) { realWalkOk = false; realDetails.Add($"{state.ActorId}: after4 Y={state.Y} want={want} residual={residual} off={state.RowYOffset}"); }
        }
        RowY122Check($"row-y v122 REAL runtime step4: all33 remain on source anchor at {_definition.Id}/{terrainNow}", realWalkOk,
            (realDetails.Count > 0 ? string.Join(" ; ", realDetails.Take(8)) : "all surviving actors within 1px/tick source anchor"));
        // Actual bridge summon override (`SpawnSummonedZombie`): backup uses leader GetPosY this call;
        // POGO/BALLOON summoned by other code keep their type RowYOffset after the explicit X/Y write.
        var leadHandle = sceneBridge.Spawn(new ActorSpawnRequest("Z_09", terrainNow == TerrainKind.Roof ? 260f : 540f, 0f, rowNow, true, false, string.Empty, Array.Empty<string>()));
        var leaderState = sceneBridge.TryGetActorState(leadHandle.Id);
        var summonX = terrainNow == TerrainKind.Roof ? 430f : 620f;
        var backupHandle = leaderState is null ? 0 : sceneBridge.SpawnSummonedZombie(leaderState, "Z_10", rowNow, summonX, 0);
        var backupState = backupHandle == 0 ? null : sceneBridge.FindActor(backupHandle);
        var wantBackup = leaderState is null ? float.NaN : RowY122Expected(terrainNow, leaderState.X, rowNow, leaderState.RowYOffset) + (backupState?.RowYOffset ?? 0f);
        RowY122Check("row-y v122 summon backup: source SummonBackupDancer uses leader GetPosY(X+40,row)",
            leaderState is not null && backupState is not null && backupState.Row == rowNow && MathF.Abs(backupState.Y - wantBackup) < 0.01f,
            $"terrain={terrainNow} leaderX={leaderState?.X:F3} summonX={summonX} backupY={backupState?.Y:F3} expected={wantBackup:F3}");
        var pogoH = leaderState is null ? 0 : sceneBridge.SpawnSummonedZombie(leaderState, "Z_19", rowNow, summonX, 0);
        var pogoSt = pogoH == 0 ? null : sceneBridge.FindActor(pogoH);
        var wantPogo = RowY122Expected(terrainNow, summonX, rowNow, -16f);
        RowY122Check("row-y v122 summon POGO override keeps -16 RowYOffset",
            pogoSt is not null && pogoSt.RowYOffset == -16f && MathF.Abs(pogoSt.Y - wantPogo) < 0.01f,
            $"terrain={terrainNow} x={summonX} y={pogoSt?.Y:F3} expected={wantPogo:F3} offset={pogoSt?.RowYOffset}");
        var balloonH = leaderState is null ? 0 : sceneBridge.SpawnSummonedZombie(leaderState, "Z_17", rowNow, summonX, 0);
        var balloonSt = balloonH == 0 ? null : sceneBridge.FindActor(balloonH);
        var wantBalloon = RowY122Expected(terrainNow, summonX, rowNow, -30f);
        RowY122Check("row-y v122 summon BALLOON override keeps -30 RowYOffset",
            balloonSt is not null && balloonSt.RowYOffset == -30f && MathF.Abs(balloonSt.Y - wantBalloon) < 0.01f,
            $"terrain={terrainNow} x={summonX} y={balloonSt?.Y:F3} expected={wantBalloon:F3} offset={balloonSt?.RowYOffset}");
        GD.Print($"LEVEL ROWY V122 SELFTEST done passes={_selftestPasses} failures={_selftestFailures} terrain={terrainNow} rows={_runtime.Layout.Rows} level={_definition.Id}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }
}
