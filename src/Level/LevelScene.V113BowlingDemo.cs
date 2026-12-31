using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 v113-bowlingplants evidence-only real-window driver (in-process; no OS
/// input). Enabled only with --wnb-demo=roll|vault --wnb-demo-out=<dir> on level 1-5
/// (--start-phase=battle --max-fps=60, Engine.TimeScale=1). roll: place WALL_NUT /
/// EXPLODE_O_NUT / GIANT_WALLNUT (the latter two via the selftest card grant because the
/// 1-5 conveyor pool is 85/15 and GIANT belongs to WNB2) and capture the unchanged rolling
/// visuals. vault: place a WALL_NUT, spawn Z_05 just before it and capture the in-place
/// IN_VAULT jump + the POST_VAULT landing (LandShiftX 150 per Zombie.cpp 1713). Pure
/// presentation/evidence; no effect when the flag is absent.</summary>
public sealed partial class LevelScene
{
    private bool _wnbDemoInit;
    private string _wnbDemoMode = string.Empty;
    private string _wnbDemoOut = string.Empty;
    private int _wnbDemoStage;
    private int _wnbDemoStartFrame;
    private int _wnbDemoVaultHandle;
    private int _wnbDemoEnteredFrame = -1;
    private int _wnbDemoLandedFrame = -1;
    private readonly HashSet<string> _wnbDemoShots = new();
    private readonly List<(string Name, int AtFrame)> _wnbDemoPending = new();

    private void TickWallnutBowlingDemo()
    {
        if (!_wnbDemoInit)
        {
            _wnbDemoInit = true;
            foreach (var raw in OS.GetCmdlineUserArgs())
            {
                if (raw.StartsWith("--wnb-demo=", StringComparison.Ordinal))
                    _wnbDemoMode = raw["--wnb-demo=".Length..].Trim().ToLowerInvariant();
                else if (raw.StartsWith("--wnb-demo-out=", StringComparison.Ordinal))
                    _wnbDemoOut = raw["--wnb-demo-out=".Length..].Trim();
            }
            if (_wnbDemoMode.Length > 0 && _wnbDemoOut.Length > 0)
            {
                System.IO.Directory.CreateDirectory(_wnbDemoOut);
                GD.Print($"WNBDEMO begin mode={_wnbDemoMode} level={_definition.Id} out={_wnbDemoOut} " +
                         $"timeScale={Engine.TimeScale:F2} maxFps={Engine.MaxFps}");
            }
        }
        if (_wnbDemoMode.Length == 0 || _runtime == null || _wnbDemoOut.Length == 0) return;
        WnbDemoFlushShots();
        if (_runtime.Phase != LevelPhase.Battle) return;
        if (_wnbDemoMode == "roll")
        {
            if (_wnbDemoStage == 0 && _frames >= 15)
            {
                var ok1 = WnbDemoPlace("WALL_NUT", 2, 2);
                var ok2 = WnbDemoPlace("EXPLODE_O_NUT", 2, 1);
                var ok3 = WnbDemoPlace("GIANT_WALLNUT", 2, 3);
                _wnbDemoStage = 1;
                _wnbDemoStartFrame = _frames;
                GD.Print($"WNBDEMO roll placed wall={ok1} explode={ok2} giant={ok3} nuts={_runtime.BowlingNuts.Count} " +
                         $"cards={_runtime.BattleCards.Count}");
            }
            if (_wnbDemoStage == 1 && _frames >= _wnbDemoStartFrame + 24)
            {
                WnbDemoShotOnce("wnb_nuts");
                _wnbDemoStage = 2;
            }
            if (_wnbDemoStage == 2 && _wnbDemoShots.Contains("wnb_nuts"))
            {
                foreach (var n in _runtime.BowlingNuts)
                    GD.Print($"WNBDEMO roll nut card={n.CardId} x={n.X:F1} y={n.Y:F1} row={n.Row} rate={n.RateFps:F2} " +
                             $"giant={n.Giant} explosive={n.Explosive} plantHandle={n.ActorHandle}");
                GD.Print($"WNBDEMO done mode=roll shots={_wnbDemoShots.Count} timeScale={Engine.TimeScale:F2}");
                _wnbDemoMode = string.Empty;
                GetTree().Quit();
            }
            return;
        }
        if (_wnbDemoMode != "vault" || _bridge is not ActorSceneBridge scene) return;
        if (_wnbDemoStage == 0 && _frames >= 15)
        {
            var placed = WnbDemoPlace("WALL_NUT", 2, 2);
            var nut = _runtime.BowlingNuts.LastOrDefault();
            if (nut != null)
            {
                var spawnX = nut.X + 30f;
                _wnbDemoVaultHandle = WnbDemoSpawnZombie("Z_05", spawnX, 2);
                _wnbDemoStage = 1;
                _wnbDemoStartFrame = _frames;
                GD.Print($"WNBDEMO vault placed={placed} nutX={nut.X:F1} plantHandle={nut.ActorHandle} " +
                         $"spawnZ05={_wnbDemoVaultHandle} atX={spawnX:F1} row=2");
            }
            return;
        }
        if (_wnbDemoStage < 1 || _wnbDemoVaultHandle == 0) return;
        var z = scene.TryGetActorState(_wnbDemoVaultHandle);
        if (z == null) return;
        if (_wnbDemoEnteredFrame < 0 && z.Phase == ActorPhase.Vaulting)
        {
            _wnbDemoEnteredFrame = _frames;
            GD.Print($"WNBDEMO vault IN_VAULT frame={_frames} x={z.X:F2} vaultSpeed={z.VaultSpeed:F4} " +
                     $"nutX={_runtime.BowlingNuts.LastOrDefault()?.X:F1}");
        }
        if (_wnbDemoEnteredFrame >= 0 && _wnbDemoLandedFrame < 0 && z.Vaulted && z.Phase == ActorPhase.Walking)
        {
            _wnbDemoLandedFrame = _frames;
            GD.Print($"WNBDEMO vault landed frame={_frames} x={z.X:F2} phase={z.Phase} vaulted={z.Vaulted} " +
                     $"nutX={_runtime.BowlingNuts.LastOrDefault()?.X:F1}");
        }
        if (_wnbDemoStage == 1 && _wnbDemoEnteredFrame >= 0 && _wnbDemoLandedFrame < 0 &&
            _frames >= _wnbDemoEnteredFrame + 25)
        {
            WnbDemoShotOnce("wnb_vault_mid");
            _wnbDemoStage = 2;
        }
        if (_wnbDemoStage == 2 && _wnbDemoLandedFrame >= 0 && _frames >= _wnbDemoLandedFrame + 6)
        {
            WnbDemoShotOnce("wnb_vault_landed");
            _wnbDemoStage = 3;
        }
        if (_wnbDemoStage == 3 && _wnbDemoShots.Contains("wnb_vault_landed"))
        {
            var nutNow = _runtime.BowlingNuts.LastOrDefault();
            var plantAlive = nutNow != null && scene.TryGetActorState(nutNow.ActorHandle) is { IsAlive: true };
            GD.Print($"WNBDEMO vault summary enteredFrame={_wnbDemoEnteredFrame} landedFrame={_wnbDemoLandedFrame} " +
                     $"zX={z.X:F2} zPhase={z.Phase} vaulted={z.Vaulted} vaultSpeed={z.VaultSpeed:F4} " +
                     $"nutX={nutNow?.X:F1} nutActorAlive={plantAlive} timeScale={Engine.TimeScale:F2} " +
                     $"maxFps={Engine.MaxFps}");
            GD.Print($"WNBDEMO done mode=vault shots={_wnbDemoShots.Count} timeScale={Engine.TimeScale:F2}");
            _wnbDemoMode = string.Empty;
            GetTree().Quit();
        }
    }

    private bool WnbDemoPlace(string cardId, int gridX, int gridY)
    {
        var slot = -1;
        for (var i = 0; i < _runtime!.BattleCards.Count; i++)
            if (string.Equals(_runtime.BattleCards[i].CardId, cardId, StringComparison.OrdinalIgnoreCase)) { slot = i; break; }
        if (slot < 0)
        {
            if (!_runtime.WallnutBowlingGrantCardForTest(cardId))
            {
                GD.Print($"WNBDEMO grant failed card={cardId}");
                return false;
            }
            for (var i = 0; i < _runtime.BattleCards.Count; i++)
                if (string.Equals(_runtime.BattleCards[i].CardId, cardId, StringComparison.OrdinalIgnoreCase)) { slot = i; break; }
        }
        if (slot < 0 || !_runtime.SelectBattleCard(slot))
        {
            GD.Print($"WNBDEMO select failed card={cardId} slot={slot}");
            return false;
        }
        var ok = _runtime.TryPlantSelected(gridX, gridY);
        GD.Print($"WNBDEMO place card={cardId} slot={slot} grid=({gridX},{gridY}) ok={ok} " +
                 $"nuts={_runtime.BowlingNuts.Count}");
        return ok;
    }

    private int WnbDemoSpawnZombie(string actorId, float x, int row)
    {
        if (_bridge is not ActorSceneBridge scene) return 0;
        var before = new HashSet<int>();
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie) before.Add(s.Handle);
        if (!_runtime!.SpawnZombieAtForTest(actorId, x, row)) return 0;
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return s.Handle;
        return 0;
    }

    private void WnbDemoShotOnce(string name)
    {
        if (_wnbDemoShots.Contains(name)) return;
        foreach (var pending in _wnbDemoPending)
            if (pending.Name == name) return;
        _wnbDemoPending.Add((name, _frames + 2));
    }

    private void WnbDemoFlushShots()
    {
        if (_wnbDemoPending.Count == 0) return;
        for (var i = 0; i < _wnbDemoPending.Count; i++)
        {
            var (name, atFrame) = _wnbDemoPending[i];
            if (_frames < atFrame) continue;
            _wnbDemoPending.RemoveAt(i--);
            if (!_wnbDemoShots.Add(name)) continue;
            var image = GetViewport().GetTexture().GetImage();
            if (image == null) continue;
            var path = System.IO.Path.Combine(_wnbDemoOut, name + ".png");
            var err = image.SavePng(path);
            GD.Print($"WNBDEMO shot name={name} path={path} result={err} frames={_frames} timeScale={Engine.TimeScale:F2}");
        }
    }
}
