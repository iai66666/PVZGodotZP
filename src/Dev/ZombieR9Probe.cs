using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r9 zombie acceptance probe (headless; manual 30/60/144 ActorFrameClock):
///  - anim_eat runs at local 36fps via the normalized 100Hz cursor;
///  - StartBlend(20) on entering eating;
///  - chomp cue + target plant ChewEffect at timed events 0.14/0.68 (not on 4-tick bites);
///  - additive white flash 25-tick decay/gap;
///  - Actor.SetAnimationsFrozen / ReanimPlayer.SetFrozen / LimbParticleNode.SetFrozen;
///  - headless bleed deterministic at 30/60/144.
/// </summary>
public partial class ZombieR9Probe : Node2D
{
    private int _checks;
    private int _failures;

    public override void _Ready()
    {
        var assets = new LevelAssets();
        var catalog = ActorCatalog.LoadEmbedded();
        var library = assets.ReanimLibrary;
        if (library is null)
        {
            GD.PrintErr("ZOMBIE R9 PROBE FAIL: no reanim library");
            GetTree().Quit(1);
            return;
        }

        var signatures = new Dictionary<int, string>();
        var chompLists = new Dictionary<int, List<int>>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var sig = RunEating(library, catalog, fps, out var relChomps, out var info);
            signatures[fps] = sig;
            chompLists[fps] = relChomps;
            GD.Print($"R9 EAT fps={fps} {info} chomps=[{string.Join(",", relChomps)}]");
        }
        Check(signatures[30] == signatures[60] && signatures[30] == signatures[144],
            "eat/flash tick signature differs across 30/60/144");
        if (signatures[30] != signatures[60])
        {
            var a = signatures[30];
            var b = signatures[60];
            var i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            GD.PrintErr($"R9 DIFF 30vs60 at {i}: A=[{a.Substring(Math.Max(0, i - 60), Math.Min(180, a.Length - Math.Max(0, i - 60)))}]");
            GD.PrintErr($"R9 DIFF 30vs60 at {i}: B=[{b.Substring(Math.Max(0, i - 60), Math.Min(180, b.Length - Math.Max(0, i - 60)))}]");
        }
        Check(chompLists[30].SequenceEqual(chompLists[60]) && chompLists[30].SequenceEqual(chompLists[144]),
            "chomp relative ticks differ across 30/60/144");
        // r57: the shared-RNG PlantInitialize rate+blink draws shift this seed's zombie entry to
        // tick 7; the plant is eaten at tick 304, one tick before the sixth reanim beat (305).
        // Beat spacing is unchanged: five chomp timers within the plant's life.
        Check(chompLists[30].SequenceEqual(new[] { 16, 76, 127, 187, 238 }),
            $"chomp ticks [{string.Join(",", chompLists[30])}] != [16,76,127,187,238]");

        RunFreeze(library, catalog);

        var bleedLists = new Dictionary<int, string>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var bleed = RunBleed(library, catalog, fps, out var changes);
            bleedLists[fps] = bleed;
            GD.Print($"R9 BLEED fps={fps} hits={changes.Count} {bleed}");
        }
        Check(bleedLists[30] == bleedLists[60] && bleedLists[30] == bleedLists[144],
            "headless bleed tick sequence differs across 30/60/144");

        GD.Print($"ZOMBIE R9 PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private string RunEating(ReanimAssetLibrary library, ActorCatalog catalog, int fps,
        out List<int> relChomps, out string info)
    {
        var host = new ProbeHost(21);
        var plant = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 200f, 280f, 2, 2, true, false, host, 10);
        plant.SetAiEnabled(false); // pixel/tick stable: plant does not shoot the eater
        var zombie = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 230f, 280f, 2, 0, true, false, host, 11);
        host.Register(plant);
        host.Register(zombie);
        var pbody = plant.Sprite!.Body!;
        var phead = plant.Sprite.Head!;
        var zbody = zombie.Sprite!.Body!;
        var clock = new ActorFrameClock();
        var dt = 1d / fps;
        var sig = new StringBuilder();
        int entry = -1;
        int targetEnd = -1;
        int blendEntry = -1, blend1 = -1, blend20 = -1;
        bool cursorRelationOk = true, flashFormulaOk = true, zeroGapSeen = false;
        var flashAt = new Dictionary<int, int>();
        var done = false;
        for (var frame = 0; frame < fps * 12 && !done; frame++)
        {
            var steps = clock.Advance(dt);
            for (var s = 0; s < steps; s++)
            {
                if (done) break;
                host.Tick++;
                plant.Tick(host);
                zombie.Tick(host);
                var tick = host.Tick;
                if (entry < 0 && zombie.State.Phase == ActorPhase.Attacking)
                {
                    entry = tick;
                    targetEnd = entry + 340;
                    blendEntry = zbody.MaxBlendCounter;
                }
                if (entry > 0)
                {
                    if (tick == entry + 1) blend1 = zbody.MaxBlendCounter;
                    if (tick == entry + 20) blend20 = zbody.MaxBlendCounter;
                    flashAt[tick] = plant.State.EatenFlashCountdown;
                    if (zombie.State.Phase == ActorPhase.Attacking && !zombie.State.HeadDropped)
                    {
                        if (MathF.Abs(zbody.Cursor - zombie.State.EatAnimTime * 39f) > 0.002f)
                            cursorRelationOk = false;
                        if (zbody.CurrentAnimation?.Name != "anim_eat")
                            cursorRelationOk = false;
                    }
                    if (plant.State.IsAlive && plant.Sprite.Visible)
                    {
                        var expected = Mathf.Clamp(plant.State.EatenFlashCountdown * 3f, 0f, 255f) / 255f;
                        if (MathF.Abs(pbody.ExtraAdditiveStrength - expected) > 0.002f ||
                            MathF.Abs(phead.ExtraAdditiveStrength - expected) > 0.002f)
                            flashFormulaOk = false;
                    }
                    var chompCount = host.Cues.Count(c => c == "chomp");
                    sig.Append(tick - entry).Append(':').Append((int)zombie.State.Phase).Append(':')
                        .Append(zombie.State.EatAnimTime.ToString("F5")).Append(':')
                        .Append(plant.State.EatenFlashCountdown).Append(':').Append(chompCount).Append(':')
                        .Append(zbody.CurrentAnimation?.Name ?? "-").Append(':').Append(zbody.Cursor.ToString("F4"))
                        .Append(':').Append(pbody.ExtraAdditiveStrength.ToString("F4")).Append(';');
                    if (tick >= targetEnd)
                        done = true;
                }
            }
            // ActorSprite nodes auto-advance only when Godot calls _Process; emulate that
            // per rendered frame for the auto players (zombie gait/eat are seek-driven).
            if (!plant.AnimationsFrozen && pbody.AutoAdvance) pbody.Advance((float)dt);
            if (!plant.AnimationsFrozen && phead.AutoAdvance) phead.Advance((float)dt);
        }

        Check(entry > 0, $"{fps}fps zombie never entered Attacking");
        Check(plant.State.RemoveRequested, $"{fps}fps plant not eaten");
        Check(host.DamageTicks.Count == 75, $"{fps}fps bite count {host.DamageTicks.Count} != 75");
        for (var i = 1; i < host.DamageTicks.Count; i++)
            Check(host.DamageTicks[i] - host.DamageTicks[i - 1] == 4, $"{fps}fps bite gap != 4 at #{i}");
        Check(zbody.CurrentAnimation?.Name == "anim_eat" || zombie.State.Phase != ActorPhase.Attacking,
            $"{fps}fps not driving anim_eat while attacking");
        Check(blendEntry == 20, $"{fps}fps StartBlend on eating entry {blendEntry} != 20");
        Check(blend1 == 19, $"{fps}fps blend tick after entry {blend1} != 19");
        Check(blend20 == 0, $"{fps}fps blend not finished at entry+20 ({blend20})");
        Check(cursorRelationOk, $"{fps}fps eat cursor != normalized*39 while attacking");
        Check(flashFormulaOk, $"{fps}fps additive strength != clamp(countdown*3,0,255)/255");
        Check(flashAt.TryGetValue(entry + 16, out var f16) && f16 == 25, $"{fps}fps first chomp flash {f16} != 25");
        Check(flashAt.TryGetValue(entry + 17, out var f17) && f17 == 24, $"{fps}fps flash did not decay 25->24 ({f17})");
        Check(flashAt.TryGetValue(entry + 41, out var f41) && f41 == 0, $"{fps}fps flash not 0 at entry+41 ({f41})");
        for (var d = 41; d <= 75; d++)
            if (flashAt.TryGetValue(entry + d, out var fz) && fz == 0) zeroGapSeen = true;
        Check(zeroGapSeen, $"{fps}fps no fully-dark flash gap between chomp beats");
        Check(flashAt.TryGetValue(entry + 4, out var f4) && f4 == 0, $"{fps}fps bite refreshed flash ({f4})");
        relChomps = host.ChompTicks.Where(t => t >= entry).Select(t => t - entry).ToList();
        Check(relChomps.SequenceEqual(host.ChewTicks.Where(t => t >= entry).Select(t => t - entry)),
            $"{fps}fps chomp cue ticks != ChewEffect event ticks");
        Check(host.GulpTicks.Count == 1, $"{fps}fps gulp count {host.GulpTicks.Count} != 1");
        // r42: Zombie::UpdateEating only bites when the global mZombieAge % 4 == 0. The
        // entry tick switches to Attacking after the walking step, so the first bite is the
        // next multiple of 4 strictly after entry and the 75th (lethal) bite follows 74*4
        // ticks later. Gulp is emitted on that lethal bite; entry+300 came from the old
        // countdown model (entry=9: firstBite=12, gulp=12+74*4=308, not 309).
        var expectedFirstBite = (entry / 4 + 1) * 4;
        var expectedGulpTick = expectedFirstBite + (75 - 1) * 4;
        Check(host.GulpTicks.Count == 1 && host.GulpTicks[0] == expectedGulpTick &&
              host.DamageTicks.Count == 75 && host.DamageTicks[0] == expectedFirstBite &&
              host.DamageTicks[^1] == expectedGulpTick,
            $"{fps}fps gulp tick {(host.GulpTicks.Count > 0 ? host.GulpTicks[0] : -1)} != age%4 last bite {expectedGulpTick} " +
            $"(entry={entry} firstBite={(host.DamageTicks.Count > 0 ? host.DamageTicks[0] : -1)}/{expectedFirstBite} lastBite={(host.DamageTicks.Count > 0 ? host.DamageTicks[^1] : -1)})");
        var firstChomp = host.ChompTicks.FirstOrDefault();
        info = $"entry={entry} expectedFirstBite={expectedFirstBite} firstBite={(host.DamageTicks.Count > 0 ? host.DamageTicks[0] : -1)} bites=75 lastBite={(host.DamageTicks.Count > 0 ? host.DamageTicks[^1] : -1)} expectedGulp={expectedGulpTick} firstChomp={firstChomp} gulp={(host.GulpTicks.Count > 0 ? host.GulpTicks[0] : -1)} blend={blendEntry}/{blend1}/{blend20} cursorOk={cursorRelationOk} formulaOk={flashFormulaOk} sigLen={sig.Length}";
        return sig.ToString();
    }

    private void RunFreeze(ReanimAssetLibrary library, ActorCatalog catalog)
    {
        // Auto-advancing plant idle (ReanimPlayer.AutoAdvance=true).
        var host = new ProbeHost(5);
        var plant = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 200f, 280f, 2, 2, true, false, host, 40);
        host.Register(plant);
        plant.Tick(host);
        var body = plant.Sprite!.Body!;
        var head = plant.Sprite.Head!;
        Check(body.AutoAdvance && head.AutoAdvance, "freeze setup: plant idle not auto advancing");
        body.Advance(0.05f);
        head.Advance(0.05f);
        var bodyCursor = body.Cursor;
        var headCursor = head.Cursor;
        plant.SetAnimationsFrozen(true);
        Check(plant.AnimationsFrozen && plant.Sprite.AnimationsFrozen && body.IsFrozen && head.IsFrozen,
            "SetAnimationsFrozen(true) did not mark actor/sprite/body/head frozen");
        Check(!body.IsProcessing() && !head.IsProcessing() && !plant.Sprite.IsProcessing(),
            "frozen ReanimPlayers/ActorSprite still processing");
        body.Advance(0.5f);
        head.Advance(0.5f);
        body._Process(0.5);
        head._Process(0.5);
        plant._Process(0.5);
        plant.SyncVisualFrame();
        Check(MathF.Abs(body.Cursor - bodyCursor) < 1e-6f && MathF.Abs(head.Cursor - headCursor) < 1e-6f,
            $"frozen plant cursors moved ({bodyCursor}->{body.Cursor}, {headCursor}->{head.Cursor})");
        plant.SetAnimationsFrozen(false);
        Check(!plant.AnimationsFrozen && !body.IsFrozen && body.IsProcessing() && body.AutoAdvance,
            "unfreeze did not restore auto process/flags");
        body.Advance(0.1f);
        Check(MathF.Abs(body.Cursor - bodyCursor) > 1e-5f, "unfrozen ReanimPlayer did not resume advancing");

        // Freeze during eating: additive flash frame + eat cursor hold, resume afterwards.
        host = new ProbeHost(21);
        var p2 = Actor.Spawn(ActorId.Parse("P_01"), catalog, library, 200f, 280f, 2, 2, true, false, host, 50);
        p2.SetAiEnabled(false);
        var z2 = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 230f, 280f, 2, 0, true, false, host, 51);
        host.Register(p2);
        host.Register(z2);
        var guard = 0;
        while (host.ChompTicks.Count == 0 && guard++ < 600)
        {
            host.Tick++;
            p2.Tick(host);
            z2.Tick(host);
        }
        Check(host.ChompTicks.Count == 1, "freeze/eat setup: no first chomp");
        var zb = z2.Sprite!.Body!;
        var pb = p2.Sprite!.Body!;
        var zCursor = zb.Cursor;
        var flash = p2.State.EatenFlashCountdown;
        var strength = pb.ExtraAdditiveStrength;
        var passBefore = pb.HasExtraAdditivePass;
        z2.SetAnimationsFrozen(true);
        p2.SetAnimationsFrozen(true);
        z2._Process(0.5);
        p2._Process(0.5);
        zb.Advance(0.5f);
        pb.Advance(0.5f);
        p2.SyncVisualFrame();
        Check(MathF.Abs(zb.Cursor - zCursor) < 1e-6f, "frozen eating zombie cursor moved");
        Check(p2.State.EatenFlashCountdown == flash && MathF.Abs(pb.ExtraAdditiveStrength - strength) < 1e-6f && pb.HasExtraAdditivePass == passBefore,
            "frozen plant flash/strength/pass changed");
        z2.SetAnimationsFrozen(false);
        p2.SetAnimationsFrozen(false);
        host.Tick++;
        p2.Tick(host);
        z2.Tick(host);
        Check(p2.State.EatenFlashCountdown == flash - 1,
            $"eat flash did not resume decaying after unfreeze ({flash}->{p2.State.EatenFlashCountdown})");
        Check(zb.Cursor > zCursor, "eat cursor did not resume after unfreeze");

        // Limb particle tick-driven auto step freezes without losing its state.
        var particle = new LimbParticleNode { Name = "R9FreezeParticle" };
        AddChild(particle);
        particle.SetFrozen(true);
        Check(particle.IsFrozen && !particle.IsProcessing(), "LimbParticleNode.SetFrozen(true) did not stop processing");
        particle.SetFrozen(false);
        Check(!particle.IsFrozen && particle.IsProcessing(), "LimbParticleNode.SetFrozen(false) did not restore");
        particle.QueueFree();
    }

    private string RunBleed(ReanimAssetLibrary library, ActorCatalog catalog, int fps, out List<(int Tick, int Damage)> changes)
    {
        var host = new ProbeHost(17);
        var zombie = Actor.Spawn(ActorId.Parse("Z_01"), catalog, library, 700f, 280f, 2, 0, true, false, host, 70);
        host.Register(zombie);
        ActorSimulation.ApplyDamage(zombie.State, 181, DamageKind.Normal, host); // 89 < max/3
        Check(zombie.State.HeadDropped, $"{fps}fps headless setup failed");
        host.Rng.Seed(2026);
        changes = new List<(int, int)>();
        var clock = new ActorFrameClock();
        var dt = 1d / fps;
        var lastHealth = zombie.State.Health;
        var done = false;
        for (var frame = 0; frame < fps * 20 && !done; frame++)
        {
            var steps = clock.Advance(dt);
            for (var s = 0; s < steps; s++)
            {
                host.Tick++;
                zombie.Tick(host);
                if (zombie.State.Health != lastHealth)
                {
                    changes.Add((host.Tick, lastHealth - zombie.State.Health));
                    lastHealth = zombie.State.Health;
                }
                if (!zombie.State.IsAlive)
                {
                    done = true;
                    break;
                }
            }
        }
        Check(changes.Count >= 15, $"{fps}fps headless bleed hits too few: {changes.Count}");
        Check(changes.All(c => c.Damage == 1), $"{fps}fps headless bleed damage != 1");
        Check(zombie.State.Health == 0, $"{fps}fps headless zombie did not bleed out (health={zombie.State.Health})");
        Check(host.Events.Count(e => e.Type == ActorEventType.Died) == 1, $"{fps}fps death count != 1");
        return string.Join(",", changes.Select(c => $"{c.Tick}:{c.Damage}"));
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition) return;
        _failures++;
        GD.PrintErr("ZOMBIE R9 PROBE FAIL: " + message);
    }

    private sealed class ProbeHost : IActorHost
    {
        private readonly Dictionary<long, Actor> _actors = new();
        public ProbeHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<int> ChompTicks { get; } = new();
        public List<int> ChewTicks { get; } = new();
        public List<int> GulpTicks { get; } = new();
        public List<int> DamageTicks { get; } = new();
        public void Register(Actor actor) => _actors[actor.Handle] = actor;
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            foreach (var candidate in _actors.Values)
            {
                if (!GodotObject.IsInstanceValid(candidate)) continue;
                var p = candidate.State;
                if (!p.IsPlant || !p.IsAlive || p.Row != actor.Row) continue;
                if (p.X > actor.X + 20f || actor.X - p.X > 60f) continue;
                target = new ActorTarget(p.Handle, p.ActorId, p.X, p.Y, p.Row, p.Health);
                return true;
            }
            target = default;
            return false;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageTicks.Add(Tick);
            if (_actors.TryGetValue(target.Handle, out var victim) && GodotObject.IsInstanceValid(victim))
                ActorSimulation.ApplyDamage(victim.State, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt)
        {
            Events.Add(evt);
            if (evt.Type == ActorEventType.ChewEffect) ChewTicks.Add(Tick);
            if (_actors.TryGetValue(evt.ActorHandle, out var actor) && GodotObject.IsInstanceValid(actor))
                actor.OnActorEvent(evt);
        }
        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            if (cue == "chomp") ChompTicks.Add(Tick);
            if (cue == "gulp") GulpTicks.Add(Tick);
        }
    }
}
