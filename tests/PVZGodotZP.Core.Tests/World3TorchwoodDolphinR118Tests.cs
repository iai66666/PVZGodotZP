using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 8 (3-8): P_23 TORCHWOOD / FIRE_PEA conversion data, Z_15 DOLPHIN_RIDER
/// pure 100Hz state machine and the 3-8 v3 migration. Real-window evidence: R116World3R118Probe.</summary>
public class World3TorchwoodDolphinR118Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly DamageRangeFlags Ground = DamageRangeFlags.Ground;

    private sealed class SimHost : IActorHost
    {
        public SimHost(uint seed = 1u, TerrainKind terrain = TerrainKind.Pool) { Rng = new Mt19937(seed); Terrain = terrain; }
        public Mt19937 Rng { get; }
        public TerrainKind Terrain { get; set; }
        public int Tick { get; private set; }
        public bool IsNight => false;
        public int RowCount => 6;
        public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
        public float GetRowY(int row) => BoardGeometry.GridToPixelY(0, row, Terrain) - 40f;
        public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
        public int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, Terrain);
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorInstance> Plants { get; } = new();
        public int ZombiesOnScreenCount => Zombies.Count;
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
        public List<(long Owner, string ProjectileId, float X, float Y, int Row, float VelocityX)> Projectiles { get; } = new();
        public List<(ActorInstance Source, ActorTarget Target, int Damage, DamageKind Kind)> Damages { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<(long Handle, ZombieLootReason Reason)> LootRequests { get; } = new();
        public void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason) => LootRequests.Add((actor.Handle, reason));
        public void Advance() => Tick++;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Plants)
            {
                if (!other.IsPlant || !other.IsAlive || other.Row != actor.Row) continue;
                if (!ZombieAttackRules.OverlapsPlantForTarget(actor, other.X)) continue;
                if (best is null || other.X > best.X) best = other;
            }
            if (best is null) return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
                best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction) => Projectiles.Add((owner.Handle, projectile.Id, x, y, row, direction * projectile.Speed));
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            Damages.Add((source, target, damage, kind));
            var victim = Plants.FirstOrDefault(p => p.Handle == target.Handle) ?? Zombies.FirstOrDefault(z => z.Handle == target.Handle);
            if (victim is not null) ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }

    private static ActorInstance SpawnPlant(SimHost host, string id, float x, int row, long handle = 100)
    {
        var catalog = Catalog;
        var p = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetGridPixelY((int)(x / 80), row), row, 0, true, host);
        host.Plants.Add(p);
        return p;
    }

    private static ActorInstance SpawnDolphin(SimHost host, float x, int row = 2, long handle = 200)
    {
        var catalog = Catalog;
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_15"), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

    private static bool Hit(ActorInstance actor, DamageRangeFlags flags) =>
        CombatEligibility.EffectedByDamage(actor.Phase, actor.MindControlled, flags);

    private static bool HitPhase(ActorPhase phase, DamageRangeFlags flags) =>
        CombatEligibility.EffectedByDamage(phase, false, flags);

    private static void Step(SimHost host, ActorInstance actor)
    {
        host.Advance();
        ActorSimulation.Step(actor, host);
    }

    private static int AdvanceUntil(SimHost host, ActorInstance actor, Func<bool> condition, int maxTicks)
    {
        var ticks = 0;
        while (!condition() && ticks < maxTicks)
        {
            if (actor.RemoveRequested) break;
            Step(host, actor);
            ticks++;
        }
        return ticks;
    }

    // ------------------------------------------------------------------ data

    [Fact]
    public void Level38_V3Migration_KeepsChooserWavesDolphinAndTallNutReward()
    {
        var data = Data;
        var def = data.GetLevel(28).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal("background3.jpg", def.Background?.Texture);
        Assert.Equal(-220, def.Background?.OffsetX);
        Assert.Equal(8380, def.Intro?.DurationTicks);
        Assert.Equal(550, def.Lawn?.MowerEntryTicks);
        Assert.True(def.ReadySetPlant?.Enabled);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.Equal(23, def.SeedBank.Chooser!.Pool.Count);
        Assert.Equal("TORCHWOOD", def.SeedBank.Chooser.Pool[^1]);
        var pool37 = data.GetLevel(27).Definition.SeedBank.Chooser!.Pool;
        Assert.Equal(pool37, def.SeedBank.Chooser.Pool.Take(22).ToArray());
        Assert.Equal(6, def.SeedBank.Chooser.Required);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("3-9", def.NextLevel);
        Assert.Equal(new[] { "TALL_NUT" }, def.Reward!.Seeds.ToArray());
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(1800, plan.Waves.FirstCountdownTicks);
        var budgets = plan.Waves.Points!.Budgets;
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points.FlagWaveIndices.ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 1, 4, 5, 5, 5, 6, 6, 6, 7, 4 }, budgets.Select(b => b.SpendBudget).ToArray());
        var dolphin = data.GetZombie("DOLPHIN_RIDER_ZOMBIE").TypeIndex;
        var cone = data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex;
        Assert.Equal(dolphin, budgets[10].IntroZombieTypeIndex);
        Assert.Equal(new[] { dolphin }, budgets[10].ForcedZombieTypeIndices.ToArray());
        Assert.Empty(budgets[10].MissingZombieTypeIndices);
        Assert.Equal(dolphin, budgets[19].IntroZombieTypeIndex);
        Assert.Equal(9, budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(dolphin, budgets[19].ForcedZombieTypeIndices[^1]);
        Assert.Equal(new[] { cone }, budgets[19].MissingZombieTypeIndices.ToArray());
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.Equal(42, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data))); // R93: 5-2 second roof route
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-2", data));
        Assert.Equal(3, data.GetLevel(32).Definition.SchemaVersion);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(32).Definition, data));
    }

    [Fact]
    public void P23_Torchwood_Implemented_And_FirePeaProjectileData()
    {
        var cat = Catalog;
        var torch = cat.Get("P_23");
        Assert.Equal(ActorImplementationStatus.Implemented, torch.Status);
        Assert.Equal("Torchwood", torch.Reanim!.Body);
        Assert.NotNull(torch.Shadow);
        Assert.NotNull(torch.BodyRate);
        Assert.NotNull(torch.Blink);
        Assert.Equal("health,torchwood", string.Join(",", torch.Components.Select(c => c.Type)));
        var c = torch.FindComponent("torchwood")!;
        Assert.Equal(50f, c.GetFloat("attackOffsetX", 0));
        Assert.Equal(30f, c.GetFloat("attackWidth", 0));
        Assert.Equal(80f, c.GetFloat("attackHeight", 0));
        Assert.Equal("PEA", c.GetString("peaProjectile", ""));
        Assert.Equal("SNOW_PEA", c.GetString("snowPeaProjectile", ""));
        Assert.Equal("FIRE_PEA", c.GetString("fireProjectile", ""));
        Assert.Equal("firepea", c.GetString("convertCue", ""));
        Assert.True(cat.TryGetProjectile("FIRE_PEA", out var fire));
        Assert.Equal(ProjectileFamily.Fireball, fire.Family);
        Assert.Equal(40, fire.Damage);
        Assert.Equal(13, fire.SplashDamage);
        Assert.Equal(40, fire.MaxSplashDamage);
        Assert.Equal(100f, fire.SplashRadiusX);
        Assert.Equal("FirePea", fire.Reanim);
        Assert.Equal("anim_all", fire.Animation);
        Assert.Equal(50f, fire.FireReanimRateMin);
        Assert.Equal(80f, fire.FireReanimRateMax);
        Assert.Equal("JalapenoFire", fire.ImpactReanim);
        Assert.Equal(0.25f, fire.ImpactReanimTime);
        Assert.Equal(24f, fire.ImpactReanimRateFps);
        Assert.Equal(0.7f, fire.ImpactReanimScaleX);
        Assert.Equal(0.4f, fire.ImpactReanimScaleY);
        Assert.True(fire.ClearColdOnHit);
        Assert.Equal(DamageRangeFlags.Ground, fire.RangeFlags);
        Assert.Equal(9, cat.ProjectileDefinitions.Count); // W5 M1: + CABBAGE (r150: STAR + BACK_PEA, r144: + SPIKE)
        // r116 3-9: P_24 TALL_NUT is implemented now (reanim/award-card metadata kept).
        var tall = cat.Get("P_24");
        Assert.Equal(ActorImplementationStatus.Implemented, tall.Status);
        Assert.Equal("Tallnut", tall.Reanim!.Body);
        Assert.Equal("anim_idle", tall.Reanim.BodyIdle);
        Assert.Null(tall.DolphinRider);
        Assert.DoesNotContain("P_24", new[] { "P_23" });
    }

    [Fact]
    public void Z15_DolphinRider_Implemented_DataContract()
    {
        var z = Catalog.Get("Z_15");
        Assert.Equal(ActorImplementationStatus.Implemented, z.Status);
        Assert.Equal("DOLPHIN_RIDER_ZOMBIE", z.LegacyId);
        Assert.True(z.PoolOnly);
        Assert.Equal("health,armor,dolphinrider,walker", string.Join(",", z.Components.Select(c => c.Type)));
        Assert.Equal("Zombie_dolphinrider", z.Reanim!.Body);
        Assert.Equal("anim_walk", z.Reanim.Walk);
        Assert.Equal(42, z.Reanim.EatFrameCount);
        Assert.NotNull(z.Walk);
        Assert.Equal("anim_swim", z.Walk!.Animation);
        Assert.Equal(42, z.Walk.FrameCount);
        Assert.Equal(61.3f, z.Walk.Distance, 2);
        var d = z.DolphinRider!;
        Assert.Equal("anim_walkdolphin", d.WalkDolphin.Animation);
        Assert.Equal(39, d.WalkDolphin.FrameCount);
        Assert.Equal("anim_walk", d.WalkWithout.Animation);
        Assert.Equal(39, d.WalkWithout.FrameCount);
        Assert.Equal(d.WalkDolphin.GroundX, d.WalkWithout.GroundX);
        Assert.Equal(700f, d.EnterPoolMinX);
        Assert.Equal(720f, d.EnterPoolMaxX);
        Assert.Equal(45, d.JumpInPoolFrames);
        Assert.Equal(16f, d.JumpInPoolRateFps);
        Assert.Equal(0.56f, d.JumpInPoolSplashTime);
        Assert.Equal(-70f, d.MountShiftX);
        Assert.Equal("anim_ride", d.RideAnimation);
        Assert.Equal(5, d.RideFrames);
        Assert.Equal(12f, d.RideRateFps);
        Assert.Equal(-29f, d.RideAttackLeft);
        Assert.Equal(70f, d.RideAttackWidth);
        Assert.Equal(-40f, d.ExitAltitude);
        Assert.Equal(1f, d.OutOfPoolAltitudeStep);
        Assert.Equal(0.89f, d.WalkSpeedMin);
        Assert.Equal(0.91f, d.WalkSpeedMax);
        Assert.Equal(0.23f, d.PoolWalkSpeedMin);
        Assert.Equal(0.37f, d.PoolWalkSpeedMax);
        Assert.Equal("anim_dolphinjump", d.JumpAnimation);
        Assert.Equal(23, d.JumpFrames);
        Assert.Equal(10f, d.JumpRateFps);
        Assert.Equal(120, d.JumpTicks);
        Assert.Equal(0.5f, d.JumpSpeed);
        Assert.Equal(10f, d.JumpAltitudeMax);
        Assert.Equal(0.49f, d.JumpSplashTime);
        Assert.Equal(94f, d.LandShiftX);
        Assert.Equal(30f, d.LandAttackLeft);
        Assert.Equal(30f, d.LandAttackWidth);
        Assert.Equal(20f, d.LandBodyLeft);
        Assert.Equal(42f, d.LandBodyWidth);
        Assert.Equal("anim_swim", d.LandWalkAnimation);
        Assert.Equal(39, z.Death!.AnimationFrames);
        Assert.Equal(24f, z.Death.RateMin);
        Assert.Equal(30f, z.Death.RateMax);
        Assert.Equal(string.Empty, z.Death.AlternativeAnimation);
        Assert.NotNull(z.DamageStates);
        Assert.Equal("Zombie_dolphinrider_outerarm_upper", z.DamageStates!.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_DOLPHINRIDER_OUTERARM_UPPER2", z.DamageStates.ArmUpperImage);
        Assert.Equal(2, z.FindComponent("walker")!.GetInt("spawnSpeedRolls", 0));
        Assert.Equal(2, z.FindComponent("walker")!.GetInt("eatIntervalTicks", 0) / 2);
    }

    [Fact]
    public void Fireball_Helpers_FlagsSplashAndCollisionRect()
    {
        Assert.Equal(DamageFlags.HitsShieldAndBody, FirePeaProjectile.FireballDamageFlags);
        Assert.Equal(13, FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 0));
        Assert.Equal(13, FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 1));
        Assert.Equal(13, FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 3));
        Assert.Equal(10, FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 4));
        Assert.Equal(1, FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 1000));
        Assert.True(Catalog.TryGetProjectile("FIRE_PEA", out var def));
        var fire = BattleProjectile.Create(1, def, 100f, 200f, 0, 3.33f, 40, 300f, false, Ground);
        var f = Assert.IsType<FirePeaProjectile>(fire);
        Assert.True(f.IsFireball);
        Assert.Equal("FIRE_PEA", f.ProjectileId);
        Assert.Equal(40, f.Damage);
        Assert.Equal(0, f.CollisionLeftExtend);
        Assert.Equal(30f, f.CollisionRightExtend);
        Assert.False(f.CanConvertAtTorchwood);
        Assert.False(f.SuppressHitTest);
        Assert.Equal(ProjectileSplatKind.None, f.SplatKind);
        // GetProjectileRect (mX, mY, 30, 40): right edge X+30, no 15px left extension.
        Assert.True(f.OverlapsZombieBody(70f)); // body 106..148 intersects [100,130]
        Assert.False(f.OverlapsZombieBody(20f)); // body 56..98 < 100
        Assert.False(f.OverlapsZombieBody(102f)); // body 138..180 > 130
        // Same zombie positions against the ordinary PEA rect [85,140]: both cases collide.
        Assert.True(Catalog.TryGetProjectile("PEA", out var peaDef));
        var pea = BattleProjectile.Create(2, peaDef, 100f, 200f, 0, 3.33f, 20, 300f, false, Ground);
        Assert.True(pea.OverlapsZombieBody(20f));
        Assert.True(pea.OverlapsZombieBody(102f));
        Assert.Equal(ProjectileSplatKind.Pea, pea.SplatKind);
        Assert.True(pea.CanConvertAtTorchwood);
        // ConvertTo(PEA->FIRE_PEA) keeps Id/Age/position/shadow and applies the rolled rate.
        pea.AdvanceMotion();
        var converted = pea.ConvertTo(def, 5, 63.5f);
        var cf = Assert.IsType<FirePeaProjectile>(converted);
        Assert.Equal(pea.Id, converted.Id);
        Assert.Equal(1, converted.AgeTicks);
        Assert.Equal(pea.X, converted.X);
        Assert.Equal(5, converted.HitTorchwoodGridX);
        Assert.Equal(63.5f, cf.FireAnimRate);
        Assert.Equal(40, converted.Damage);
    }

    [Fact]
    public void CombatEligibility_DolphinPhases_UseSourceRangeFlags()
    {
        Assert.False(HitPhase(ActorPhase.DolphinIntoPool, Ground));
        Assert.False(HitPhase(ActorPhase.DolphinIntoPool, (DamageRangeFlags)13));
        Assert.True(HitPhase(ActorPhase.DolphinIntoPool, DamageRangeFlags.OffGround));
        Assert.False(HitPhase(ActorPhase.DolphinInJump, Ground));
        Assert.False(HitPhase(ActorPhase.DolphinInJump, (DamageRangeFlags)13));
        Assert.True(HitPhase(ActorPhase.DolphinInJump, DamageRangeFlags.OffGround));
        Assert.True(HitPhase(ActorPhase.DolphinRiding, Ground));
        Assert.True(HitPhase(ActorPhase.DolphinRiding, (DamageRangeFlags)13));
        Assert.True(HitPhase(ActorPhase.Walking, Ground));
        Assert.True(HitPhase(ActorPhase.Walking, (DamageRangeFlags)13));
    }

    // ------------------------------------------------------------------ Z_15 state machine

    [Fact]
    public void DolphinRider_RidesInPool_ThenJumpsFirstPlant_AndLosesDolphin()
    {
        var host = new SimHost(0x51u);
        var z = SpawnDolphin(host, 732f, 2, 201);
        Assert.Equal(DolphinRiderPhase.Walking, z.DolphinPhase);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.InRange(z.Speed, 0.89f, 0.91f);
        Assert.False(z.InPool);
        Assert.False(z.Variant);
        Assert.True(z.ComponentOwnsWalk);
        Assert.True(z.ChewBlocked);
        // r139 AfterSpawn: anim_walkdolphin installed before the first tick/visual sync, with
        // the first hard-cut pending (original PlayZombieReanim blend 0).
        Assert.Same(z.Definition.DolphinRider!.WalkDolphin, z.WalkOverride);
        Assert.Equal("anim_walkdolphin", z.WalkAnimation);
        Assert.True(z.WalkHardCutPending);
        Assert.True(z.WalkVariantRollDisabled);
        Step(host, z);
        Assert.Same(z.Definition.DolphinRider!.WalkDolphin, z.WalkOverride);
        Assert.Equal("anim_walkdolphin", z.WalkAnimation);
        var ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.IntoPool, 120);
        Assert.True(ticks < 120);
        // r139: the phase test uses (int)mPosX <= 720, so the trigger can be at X=720.6;
        // INTO_POOL no longer moves (the decoded anim_jumpinpool _ground x is constant).
        Assert.InRange(z.X, 700f, 721f);
        Assert.Equal(720, (int)MathF.Truncate(z.X));
        Assert.Equal(ActorPhase.DolphinIntoPool, z.Phase);
        Assert.True(z.ComponentOwnsWalk);
        Assert.InRange(z.Speed, 0.89f, 0.91f);
        Assert.False(z.InPool);
        Assert.False(Hit(z, Ground));
        Assert.True(Hit(z, DamageRangeFlags.OffGround));
        // 45 frames @16fps -> 281.25 ticks -> Riding on tick 282 after the transition tick.
        // During the full INTO_POOL clip X must not move at all (the old code slid ~254 px).
        var intoX = z.X;
        var intoTicks = 0;
        var slideTicks = 0;
        while (z.DolphinPhase == DolphinRiderPhase.IntoPool && intoTicks++ < 400)
        {
            var beforeX = z.X;
            Step(host, z);
            if (z.DolphinPhase == DolphinRiderPhase.IntoPool && MathF.Abs(z.X - beforeX) > 0.0001f) slideTicks++;
        }
        ticks = intoTicks;
        Assert.Equal(0, slideTicks);
        Assert.InRange(ticks, 275, 290);
        Assert.True(z.InPool);
        Assert.Equal(ActorPhase.DolphinRiding, z.Phase);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.True(z.HasAttackRectOverride);
        Assert.Equal(-29f, ZombieAttackRules.GetAttackRect(z).Left);
        Assert.Equal(70f, ZombieAttackRules.GetAttackRect(z).Width);
        Assert.InRange(z.Speed, 0.89f, 0.91f);
        Assert.False(z.HasBodySpanOverride);
        Assert.True(Hit(z, Ground));
        Assert.True(z.ComponentOwnsWalk);
        // Completion: one -70 mount shift, then the normal RIDING mVelX move in the same tick.
        Assert.InRange(z.X, intoX - 70.92f, intoX - 70.88f);
        // r139: RIDING anim_ride rate is mOriginalAnimRate 12fps, halved to 6fps under chill;
        // INTO_POOL@16 / IN_JUMP@10 are not ApplyAnimRate branches and stay unhalved.
        var rideT0 = z.DolphinAnimTime;
        z.ChilledTicks = 200;
        Step(host, z);
        Assert.Equal(0.012f, z.DolphinAnimTime - rideT0, 4);
        z.ChilledTicks = 0;
        // First plant: a Torchwood (top of a LilyPad cell) at column 4 x=360.
        var torch = SpawnPlant(host, "P_23", 360f, 2, 101);
        ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.InJump, 500);
        Assert.True(ticks < 500);
        Assert.Equal(ActorPhase.DolphinInJump, z.Phase);
        Assert.Equal(0.5f, z.Speed, 3);
        Assert.Equal(120, z.DolphinJumpCounter);
        Assert.Equal(-40f, ZombieAttackRules.GetAttackRect(z).Left);
        Assert.Equal(100f, ZombieAttackRules.GetAttackRect(z).Width);
        Assert.False(Hit(z, Ground));
        Assert.True(Hit(z, DamageRangeFlags.OffGround));
        var hpBefore = z.Health;
        ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.WalkingInPool, 400);
        Assert.InRange(ticks, 225, 240);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.ComponentOwnsWalk);
        Assert.False(z.ChewBlocked);
        Assert.True(z.InPool);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.True(z.HasAttackRectOverride);
        Assert.Equal(30f, z.AttackLeftOverride);
        Assert.Equal(30f, z.AttackWidthOverride);
        Assert.True(z.HasBodySpanOverride);
        Assert.Equal(20f, ZombieBodySpan.From(z).Left);
        Assert.Equal(42f, ZombieBodySpan.From(z).Width);
        Assert.Null(z.WalkOverride);
        Assert.Equal("anim_swim", z.WalkAnimation);
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.Equal(hpBefore, z.Health);
        Assert.True(Hit(z, Ground));
        // Second plant (Peashooter on the ground at column 2 x=200): the on-foot dolphin rider eats it.
        var food = SpawnPlant(host, "P_01", 200f, 2, 102);
        ticks = AdvanceUntil(host, z, () => z.Phase == ActorPhase.Attacking, 900);
        Assert.True(ticks < 900);
        Assert.Equal(DolphinRiderPhase.WalkingInPool, z.DolphinPhase);
        var foodHp = food.Health;
        for (var i = 0; i < 60; i++) Step(host, z);
        Assert.True(food.Health < foodHp);
        Assert.Contains(host.Damages, d => d.Target.Handle == food.Handle && d.Kind == DamageKind.Eaten && d.Damage == 4);
        ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.WalkingWithoutDolphin, 8000);
        Assert.True(ticks < 8000);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.True(z.ChewBlocked);
        Assert.False(z.ComponentOwnsWalk);
        Assert.True(z.InPool);
        Assert.Equal(-40f, z.Altitude, 3);
        Assert.Same(z.Definition.DolphinRider!.WalkWithout, z.WalkOverride);
        Assert.Equal("anim_walk", z.WalkAnimation);
        Assert.InRange(z.Speed, 0.89f, 0.91f);
        for (var i = 0; i < 20; i++) Step(host, z);
        Assert.Equal(-20f, z.Altitude, 3);
        Assert.True(z.InPool);
        for (var i = 0; i < 25; i++) Step(host, z);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.False(z.InPool);
        Assert.Equal(DolphinRiderPhase.WalkingWithoutDolphin, z.DolphinPhase);
    }

    [Fact]
    public void DolphinRider_Death_ImmediateOutsideWalkingInPool_DeathClipInside()
    {
        var host = new SimHost(0x52u);
        var riding = SpawnDolphin(host, 732f, 2, 210);
        AdvanceUntil(host, riding, () => riding.DolphinPhase == DolphinRiderPhase.Riding, 500);
        Assert.True(ActorSimulation.ApplyDamage(riding, 100000, DamageKind.Normal, host));
        Assert.True(riding.RemoveRequested);
        Assert.True(riding.ImmediateBodyRemoval);
        Assert.False(riding.DeathStarted);
        Assert.Equal(ActorPhase.Dead, riding.Phase);

        var host2 = new SimHost(0x53u);
        SpawnPlant(host2, "P_23", 360f, 2, 101);
        var pool = SpawnDolphin(host2, 732f, 2, 211);
        AdvanceUntil(host2, pool, () => pool.DolphinPhase == DolphinRiderPhase.WalkingInPool, 1300);
        Assert.Equal(DolphinRiderPhase.WalkingInPool, pool.DolphinPhase);
        Assert.True(ActorSimulation.ApplyDamage(pool, 100000, DamageKind.Normal, host2));
        Assert.False(pool.RemoveRequested);
        Assert.True(pool.DeathStarted);
        Assert.False(pool.ImmediateBodyRemoval);
        Assert.Equal(ActorPhase.Dying, pool.Phase);
        Assert.Equal("anim_death", pool.DeathAnimation);
        Assert.InRange(pool.DeathRateFps, 24f, 30f);
        Assert.InRange(pool.DeathAnimationTicks, 130, 170);
        for (var i = 0; i < 800 && !pool.RemoveRequested; i++) Step(host2, pool);
        Assert.True(pool.RemoveRequested);
    }
}
