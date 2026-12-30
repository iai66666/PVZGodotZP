using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelScene
{
    // v1.1.0 evidence-only real-window driver for V128-40 / V110-43:
    //   --vasebreaker-demo=award --vasebreaker-demo-out=<dir> on a fresh profile with
    //   --scene=res://src/Scenes/LevelScene.tscn --level=P-SP-1 --start-phase=battle --max-fps=60
    // Scripted visual proof: kill the zombies spawned by vases and open every vase (non-zombie
    // vase last so Challenge::ScaryPotterOpenPot's completion check fires), collect the trophy,
    // wait for the classic GOT_TROPHY AwardScreen, capture it, then press the displayed primary
    // button at its real rect (AwardPrimaryRectFor). No gameplay effect unless the flag is set.
    private bool _vaseDemoInit;
    private string _vaseDemoMode = string.Empty;
    private string _vaseDemoOut = string.Empty;
    private int _vaseDemoStage;
    private int _vaseDemoPhase;
    private int _vaseDemoPhaseFrame;
    private readonly HashSet<string> _vaseDemoShots = new();
    private readonly List<(string Name, int AtFrame)> _vaseDemoPending = new();

    private void TickVasebreakerAwardDemo()
    {
        if (!_vaseDemoInit)
        {
            _vaseDemoInit = true;
            foreach (var raw in OS.GetCmdlineUserArgs())
            {
                if (raw.StartsWith("--vasebreaker-demo=", StringComparison.Ordinal))
                    _vaseDemoMode = raw["--vasebreaker-demo=".Length..].Trim().ToLowerInvariant();
                else if (raw.StartsWith("--vasebreaker-demo-out=", StringComparison.Ordinal))
                    _vaseDemoOut = raw["--vasebreaker-demo-out=".Length..].Trim();
            }
            if (_vaseDemoMode.Length > 0 && _vaseDemoOut.Length > 0)
            {
                System.IO.Directory.CreateDirectory(_vaseDemoOut);
                GD.Print($"VASEDEMO begin mode={_vaseDemoMode} out={_vaseDemoOut} timeScale={Engine.TimeScale:F2}");
            }
        }
        if ((_vaseDemoMode != "award" && _vaseDemoMode != "lefpeater") || _runtime == null || _vaseDemoOut.Length == 0) return;
        VaseDemoFlushShots();
        if (_runtime.Phase == LevelPhase.Battle)
        {
            if (_vaseDemoMode == "lefpeater") VaseDemoLefpeaterStep();
            else VaseDemoBattleStep();
        }
        else if (_runtime.Phase == LevelPhase.Won && _vaseDemoMode == "award") VaseDemoAwardScreenStep();
    }

    private void VaseDemoBattleStep()
    {
        if (!_runtime!.IsVasebreakerPuzzleMode) return;
        if (_runtime.LevelAwardActive)
        {
            if (_runtime.LevelAwardLanded && _runtime.CollectLevelAward())
            {
                _vaseDemoPhase = 1;
                GD.Print($"VASEDEMO trophy collected tick={_runtime.BattleTick} phase={_runtime.Phase}");
            }
            return;
        }
        if (_vaseDemoPhase >= 1) return; // waiting for the board fade -> Phase.Won
        if (_runtime.ScaryPotterDaveTalking)
        {
            if (_runtime.ScaryPotterBattleDaveDialogueActive) _runtime.AdvanceScaryPotterDaveDialogue();
            return;
        }
        // 1) Kill every zombie (scripted visual-proof shortcut, logged).
        if (_bridge is IActorCombatBridge combat)
        {
            var anyKilled = false;
            foreach (var snap in combat.SnapshotActors().ToArray())
            {
                if (!snap.IsAlive || !snap.IsZombie) continue;
                combat.ApplyDamageToActor(snap.Handle, 1_000_000, DamageKind.Normal);
                anyKilled = true;
            }
            if (anyKilled) return; // wait one frame so dead zombies no longer count as alive
        }
        // 2) Open exactly one vase: zombie vases first, keep a non-zombie vase for last so the
        //    final OpenPot call sees PotCount==0 && AliveEnemyZombieCount==0.
        ScaryPotRuntime? pick = null;
        foreach (var pot in _runtime.ScaryPots)
            if (pot.IsAlive && !string.IsNullOrEmpty(pot.ZombieId)) { pick = pot; break; }
        if (pick == null)
            foreach (var pot in _runtime.ScaryPots)
                if (pot.IsAlive) { pick = pot; break; }
        if (pick == null) return;
        _runtime.ScaryPotterOpenPot(pick);
        _vaseDemoStage++;
        GD.Print($"VASEDEMO open count={_vaseDemoStage} potsLeft={_runtime.ScaryPotterPotCount} " +
                 $"zombies={_runtime.AliveEnemyZombieCount} award={_runtime.LevelAwardActive} tick={_runtime.BattleTick}");
    }

    /// <summary>Evidence mode lefpeater (use on P-SP-2): open vases until the LEFTPEATER usable
    /// seed packet appears, click it with the real Coin hit test, move the pointer to the first
    /// valid planting cell and capture the held mirrored cursor + translucent preview.</summary>
    private void VaseDemoLefpeaterStep()
    {
        if (!_runtime!.IsVasebreakerPuzzleMode) return;
        if (_vaseDemoPhase >= 2)
        {
            if (_vaseDemoShots.Contains("sp_lefpeater_cursor"))
            {
                _demoPointer = null;
                GD.Print($"VASEDEMO done mode={_vaseDemoMode} shots={_vaseDemoShots.Count} timeScale={Engine.TimeScale:F2}");
                _vaseDemoMode = string.Empty;
                GetTree().Quit();
            }
            return;
        }
        if (_runtime.ScaryPotterDaveTalking)
        {
            if (_runtime.ScaryPotterBattleDaveDialogueActive) _runtime.AdvanceScaryPotterDaveDialogue();
            return;
        }
        if (_vaseDemoPhase == 1)
        {
            // Cursor picked up: find the first legal cell, move the demo pointer there and wait
            // two frames for the real cursor/preview update, then capture.
            if (_demoPointer == null)
            {
                // Prefer a cell near the middle of the lawn so the held cursor (mouse-90,-130)
                // and the cell preview stay visible inside the viewport in the evidence shot.
                var best = int.MaxValue;
                for (var col = 0; col < BoardGeometry.Columns; col++)
                for (var row = 0; row < _plan.Rows; row++)
                {
                    if (!_runtime.CanPlantUsableSeedAt(col, row)) continue;
                    var distance = Math.Abs(col - 4) + Math.Abs(row - 2);
                    if (distance >= best) continue;
                    best = distance;
                    _demoPointer = new Vector2(BoardGeometry.GridToPixelX(col) + 40f,
                        BoardGeometry.GridToPixelY(col, row, _plan.Terrain) + 50f);
                    GD.Print($"VASEDEMO lefpeater valid cell=({col},{row}) pointer=({_demoPointer.Value.X:F0},{_demoPointer.Value.Y:F0})");
                }
            }
            if (_demoPointer != null)
            {
                VaseDemoShotOnce("sp_lefpeater_cursor");
                _vaseDemoPhase = 2;
            }
            return;
        }
        // Kill every zombie first (scripted visual proof shortcut).
        if (_bridge is IActorCombatBridge combat)
        {
            var anyKilled = false;
            foreach (var snap in combat.SnapshotActors().ToArray())
            {
                if (!snap.IsAlive || !snap.IsZombie) continue;
                combat.ApplyDamageToActor(snap.Handle, 1_000_000, DamageKind.Normal);
                anyKilled = true;
            }
            if (anyKilled) return;
        }
        // A LEFTPEATER usable packet is on the ground: click it through the real Coin hit test.
        foreach (var packet in _runtime.UsableSeedPackets)
        {
            if (!packet.IsAlive || packet.Collected ||
                !string.Equals(packet.SeedId, "LEFTPEATER", StringComparison.OrdinalIgnoreCase)) continue;
            if (_runtime.TryCollectUsableSeedAt(new Vector2(packet.X + 25f, packet.Y + 35f)))
            {
                _vaseDemoPhase = 1;
                GD.Print($"VASEDEMO lefpeater in hand seed={_runtime.UsableSeedInHandId} actor={_runtime.UsableSeedInHandActorId}");
            }
            return;
        }
        // Open one more vase: zombie vases first, then any remaining.
        ScaryPotRuntime? pick = null;
        foreach (var pot in _runtime.ScaryPots)
            if (pot.IsAlive && !string.IsNullOrEmpty(pot.ZombieId)) { pick = pot; break; }
        if (pick == null)
            foreach (var pot in _runtime.ScaryPots)
                if (pot.IsAlive) { pick = pot; break; }
        if (pick == null)
        {
            GD.Print("VASEDEMO lefpeater: no LEFTPEATER usable packet in this level; quitting");
            VaseDemoQuit();
            return;
        }
        _runtime.ScaryPotterOpenPot(pick);
        _vaseDemoStage++;
    }
    private void VaseDemoAwardScreenStep()
    {
        if (_vaseDemoPhase < 1) return;
        if (_vaseDemoPhase == 1)
        {
            _vaseDemoPhase = 2;
            _vaseDemoPhaseFrame = _frames;
            GD.Print($"VASEDEMO AWARDSCREEN entered key={_definition.Id} " +
                     $"reward={_runtime!.AwardScreenReward?.EffectiveKind} " +
                     $"label={AwardPrimaryLabelForDisplay(_runtime.AwardScreenReward)} " +
                     $"adventure={_runtime.IsAdventureMode} menuVisible={AwardMainMenuVisible}");
        }
        if (_vaseDemoPhase == 2 && _frames >= _vaseDemoPhaseFrame + 210)
            VaseDemoShotOnce("sp_award_screen");
        if (_vaseDemoPhase == 2 && _vaseDemoShots.Contains("sp_award_screen"))
        {
            _vaseDemoPhase = 3;
            var rect = AwardPrimaryRectFor(_runtime!.AwardScreenReward);
            GD.Print($"VASEDEMO award primary click center=({rect.GetCenter().X:F0},{rect.GetCenter().Y:F0}) " +
                     $"label={AwardPrimaryLabelForDisplay(_runtime.AwardScreenReward)} " +
                     $"menuVisible={AwardMainMenuVisible}");
            // Activating the primary starts the Puzzle-page transition synchronously; the scene
            // node may be detached by the time routing returns, so keep the SceneTree reference.
            var tree = GetTree();
            HandleAwardScreenClick(rect.GetCenter());
            GD.Print($"VASEDEMO done mode={_vaseDemoMode} shots={_vaseDemoShots.Count} timeScale={Engine.TimeScale:F2}");
            _vaseDemoMode = string.Empty;
            tree.Quit();
        }
    }

    private void VaseDemoShotOnce(string name)
    {
        if (_vaseDemoShots.Contains(name)) return;
        foreach (var pending in _vaseDemoPending)
            if (pending.Name == name) return;
        _vaseDemoPending.Add((name, _frames + 2));
    }

    /// <summary>Same one-frame viewport lag as the IZ demo: capture two frames after the trigger.
    /// </summary>
    private void VaseDemoFlushShots()
    {
        if (_vaseDemoPending.Count == 0) return;
        for (var i = 0; i < _vaseDemoPending.Count; i++)
        {
            var (name, atFrame) = _vaseDemoPending[i];
            if (_frames < atFrame) continue;
            _vaseDemoPending.RemoveAt(i--);
            if (!_vaseDemoShots.Add(name)) continue;
            var image = GetViewport().GetTexture().GetImage();
            if (image == null) continue;
            var path = System.IO.Path.Combine(_vaseDemoOut, name + ".png");
            var err = image.SavePng(path);
            GD.Print($"VASEDEMO shot name={name} path={path} result={err} battleTick={_runtime!.BattleTick} " +
                     $"phase={_runtime.Phase} timeScale={Engine.TimeScale:F2} frames={_frames}");
        }
    }

    private void VaseDemoQuit()
    {
        GD.Print($"VASEDEMO done mode={_vaseDemoMode} shots={_vaseDemoShots.Count} timeScale={Engine.TimeScale:F2}");
        _vaseDemoMode = string.Empty;
        GetTree().Quit();
    }
}
