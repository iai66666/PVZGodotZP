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

/// <summary>r116 world-3 step 9 (3-9): P_24 TALL_NUT data/health-stage/blink contracts, the
/// TallNut pole-vault &amp; dolphin-jump blockers, and the 3-9 v3 migration (24 cards, 30 waves,
/// note3 reward). Real-window evidence: R116World3R119Probe.</summary>
public class World3TallNutR119Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private sealed class SimHost : IActorHost
    {
        public SimHost(uint seed = 1u, TerrainKind terrain = TerrainKind.Pool) { Rng = new Mt19937(seed); Terrain = terrain; }
        public Mt19937 Rng { get; }
        public TerrainKind Terrain { get; set; }
        public int Tick { get; private set; }
        public bool IsNight => false;
        public int RowCount => Terrain == TerrainKind.Pool ? 6 : 5;
        public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
        public float GetRowY(int row) => BoardGeometry.GetZombiePosYBasedOnRow(0f, row, Terrain);
        public float GetZombieRowY(float zombiePosX, int row) => BoardGeometry.GetZombiePosYBasedOnRow(zombiePosX, row, Terrain);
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
                if (other.Definition.HasComponent("tangleKelp") || other.Definition.HasComponent("spikeweed")) continue;
                if (!ZombieAttackRules.OverlapsPlantForTarget(actor, other.X)) continue;
                var otherIsBase = other.Definition.Placement?.IsAquaticBase == true;
                var bestIsBase = best?.Definition.Placement?.IsAquaticBase == true;
                if (best is null || other.X > best.X || (other.X == best.X && bestIsBase && !otherIsBase)) best = other;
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

    private static ActorInstance SpawnZombie(SimHost host, string id, float x, int row, long handle = 200)
    {
        var catalog = Catalog;
        var z = ActorSimulation.Spawn(catalog, catalog.Get(id), handle, x, host.GetRowY(row), row, 0, true, host);
        host.Zombies.Add(z);
        return z;
    }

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

    [Fact]
    public void Level39_V3Migration_KeepsChooserWavesNote3RewardAndNextPending()
    {
        var data = Data;
        var def = data.GetLevel(29).Definition;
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
        Assert.Equal(24, def.SeedBank.Chooser!.Pool.Count);
        Assert.Equal("TALL_NUT", def.SeedBank.Chooser.Pool[^1]);
        var pool38 = data.GetLevel(28).Definition.SeedBank.Chooser!.Pool;
        Assert.Equal(pool38, def.SeedBank.Chooser.Pool.Take(23).ToArray());
        Assert.Equal(6, def.SeedBank.Chooser.Required);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("3-10", def.NextLevel);
        var reward = def.Reward!;
        Assert.Equal("note", reward.EffectiveKind);
        Assert.Empty(reward.Seeds);
        Assert.Equal(0, reward.Money);
        Assert.Equal("note3", reward.NoteId);
        Assert.Equal("FOUND_NOTE", reward.EffectiveAwardTitleKey);
        Assert.Equal("ZombieNoteSmall.png", reward.EffectiveDropTexture);
        Assert.Equal("award_pickup_arrow", reward.DropPickupEffect);
        Assert.Equal("black", reward.EffectiveFade);
        Assert.True(reward.IsBlackFade);
        Assert.True(reward.IsPaperAward);
        Assert.Equal(string.Empty, reward.EffectiveAwardMusic);
        Assert.Equal("background1.jpg", reward.EffectiveNoteBackgroundTexture);
        Assert.Equal(-700f, reward.EffectiveNoteBackgroundX);
        Assert.Equal(-300f, reward.EffectiveNoteBackgroundY);
        Assert.Equal(2800f, reward.EffectiveNoteBackgroundWidth);
        Assert.Equal(1200f, reward.EffectiveNoteBackgroundHeight);
        Assert.Equal("ZombieNote.png", reward.EffectiveNotePaperTexture);
        Assert.Equal(80f, reward.EffectiveNotePaperX);
        Assert.Equal(80f, reward.EffectiveNotePaperY);
        Assert.Equal("ZombieNote3.png", reward.EffectiveNoteTextTexture);
        Assert.Equal(120f, reward.EffectiveNoteTextX);
        Assert.Equal(117f, reward.EffectiveNoteTextY);
        Assert.Empty(reward.GetUnlockIds());
        Assert.Equal(30, plan.Waves.WaveCount);
        Assert.Equal(1800, plan.Waves.FirstCountdownTicks);
        Assert.Equal(new[] { 9, 19, 29 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        var budgets = plan.Waves.Points!.Budgets;
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 9, 7, 8, 8, 8, 9, 9, 9, 10, 10, 0 }, budgets.Select(b => b.SpendBudget).ToArray());
        var normal = data.GetZombie("ZOMBIE").TypeIndex;
        var flag = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        Assert.Equal(5, budgets[9].ForcedZombieTypeIndices.Count);
        Assert.Equal(new[] { normal, normal, normal, normal, flag }, budgets[9].ForcedZombieTypeIndices.ToArray());
        Assert.Empty(budgets[9].MissingZombieTypeIndices);
        Assert.Equal(8, budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(7, budgets[19].ForcedZombieTypeIndices.Count(t => t == normal));
        Assert.Equal(flag, budgets[19].ForcedZombieTypeIndices[^1]);
        Assert.Empty(budgets[19].MissingZombieTypeIndices);
        var b29 = budgets[29];
        Assert.Equal(9, b29.ForcedZombieTypeIndices.Count);
        Assert.Equal(8, b29.ForcedZombieTypeIndices.Count(t => t == normal));
        Assert.Equal(flag, b29.ForcedZombieTypeIndices[^1]);
        var missing = new[] {"CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE"}.Select(id => data.GetZombie(id).TypeIndex).ToArray();
        Assert.Equal(missing, b29.MissingZombieTypeIndices.ToArray());
        Assert.Equal(-5, b29.PointsAfterMissing);
        Assert.Equal(0, b29.SpendBudget);
        Assert.Equal(-1, b29.IntroZombieTypeIndex);
        Assert.All(budgets, b => Assert.Equal(-1, b.IntroZombieTypeIndex));
        Assert.True(LevelSceneRoute.IsImplemented("3-9", data));
        Assert.Equal(49, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data))); // W5 M4: 5-4 routed too
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-2", data));
        Assert.Equal(3, data.GetLevel(32).Definition.SchemaVersion);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(32).Definition, data));
    }

    [Fact]
    public void P24_TallNut_Implemented_DataContract()
    {
        var cat = Catalog;
        var tall = cat.Get("P_24");
        Assert.Equal(ActorImplementationStatus.Implemented, tall.Status);
        Assert.Equal("TALL_NUT", tall.LegacyId);
        Assert.Equal(8000, tall.Health);
        Assert.Equal("health,tallNut", string.Join(",", tall.Components.Select(c => c.Type)));
        var block = tall.FindComponent("tallNut")!;
        Assert.Equal(0.60f, block.GetFloat("vaultBlockStartTime", 0));
        Assert.Equal(0.70f, block.GetFloat("vaultBlockEndTime", 0));
        Assert.Equal(0.30f, block.GetFloat("dolphinBlockTime", 0));
        Assert.Equal("bonk", block.GetString("bonkCue", ""));
        Assert.Equal("tall_nut_block", block.GetString("blockParticle", ""));
        Assert.Equal(60f, block.GetFloat("blockParticleOffsetX", 0));
        Assert.Equal(-20f, block.GetFloat("blockParticleOffsetY", 0));
        Assert.Equal(1, block.GetInt("blockParticleZOffset", 0));
        Assert.Equal(30f, block.GetFloat("vaultBlockFallHeight", 0));
        Assert.Equal(25f, block.GetFloat("dolphinBlockOffsetX", 0));
        Assert.Equal(30f, block.GetFloat("dolphinBlockAltitude", 0));
        Assert.True(ActorCatalog.KnownComponentTypes.Contains("tallNut"));
        Assert.Equal("Tallnut", tall.Reanim!.Body);
        Assert.Equal("anim_idle", tall.Reanim.BodyIdle);
        Assert.Null(tall.Placement);
        Assert.NotNull(tall.BodyRate);
        Assert.NotNull(tall.Shadow);
        Assert.Equal(-3f, tall.Shadow!.OffsetX);
        Assert.Equal(54f, tall.Shadow.OffsetY);
        Assert.Equal(1.3f, tall.Shadow.ScaleX);
        Assert.Equal(1.3f, tall.Shadow.ScaleY);
        var hs = tall.HealthStages!;
        Assert.Equal(new[] { "cracked2", "cracked1" }, hs.Stages.Select(s => s.Id).ToArray());
        Assert.Equal(new[] { "anim_idle", "anim_idle" }, hs.Stages.Select(s => s.Track).ToArray());
        Assert.Equal(new[] { "IMAGE_REANIM_TALLNUT_CRACKED2", "IMAGE_REANIM_TALLNUT_CRACKED1" }, hs.Stages.Select(s => s.ImageSymbol).ToArray());
        Assert.Equal(new[] { "reanim/Tallnut_cracked2.png", "reanim/Tallnut_cracked1.png" }, hs.Stages.Select(s => s.ImageFile).ToArray());
        Assert.All(hs.Stages, s => Assert.Equal("wallnut_eat_large", s.Particle));
        Assert.All(hs.Stages, s => Assert.Equal(40f, s.ParticleOffsetX));
        Assert.All(hs.Stages, s => Assert.Equal(-22f, s.ParticleOffsetY));
        Assert.All(hs.Stages, s => Assert.Equal(4, s.ParticleZOffset));
        Assert.Equal("cracked2", hs.StageFor(2665, 8000)!.Id);
        Assert.Equal("cracked1", hs.StageFor(2666, 8000)!.Id);
        Assert.Equal("cracked1", hs.StageFor(5332, 8000)!.Id);
        Assert.Null(hs.StageFor(5333, 8000));
        Assert.Null(hs.StageFor(8000, 8000));
        Assert.Equal(0.1f, hs.EatenAnimationRateFps);
        Assert.Equal(10f, hs.ResumeAnimationRateMin);
        Assert.Equal(15f, hs.ResumeAnimationRateMax);
        Assert.True(hs.BlockBlinkInLastStage);
        var chew = tall.ChewFeedback!;
        Assert.Equal("chomp_soft", chew.SoundCue);
        Assert.Equal("wallnut_eat_small", chew.Particle);
        Assert.Equal(37f, chew.EmitterOffsetX);
        Assert.Equal(40f, chew.EmitterOffsetY);
        Assert.Equal(305000, chew.ParticleZIndex);
        var blink = tall.Blink!;
        Assert.Equal(15f, blink.RateFps);
        Assert.Equal(400, blink.InitialDelayMinTicks);
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(1000, blink.InitialOverrideMinTicks);
        Assert.Equal(1000, blink.InitialOverrideJitterTicks);
        Assert.Equal(400, blink.PreRollMinTicks);
        Assert.Equal(400, blink.PreRollJitterTicks);
        Assert.Equal(1000, blink.RepeatDelayMinTicks);
        Assert.Equal(1000, blink.RepeatDelayJitterTicks);
        Assert.Equal("anim_idle", blink.AttachTrack);
        Assert.Equal("body", blink.AttachTo);
        Assert.Equal(10, blink.ClipRoll);
        Assert.Equal(new[] { "anim_blink_twice", "anim_blink_thrice" }, blink.Clips.Select(c => c.Animation).ToArray());
        Assert.Equal(new[] { 7, 3 }, blink.Clips.Select(c => c.Weight).ToArray());
        Assert.Equal(new[] { 7, 11 }, blink.Clips.Select(c => c.Frames).ToArray());
        Assert.True(ParticleCatalog.TryGet("tall_nut_block", out var tallBlock));
        Assert.Equal(1, tallBlock.Emitters.Count);
        Assert.Equal("IMAGE_STAR40", tallBlock.Emitters[0].Image);
        var particles = ParticleCatalog.Default;
        Assert.True(particles.Images.ContainsKey("IMAGE_STAR40"));
        Assert.Equal("images/Star40.png", particles.Images["IMAGE_STAR40"].File);
        Assert.Equal(1, particles.Images["IMAGE_STAR40"].Columns);
        Assert.Equal(1, particles.Images["IMAGE_STAR40"].Rows);
    }

    [Fact]
    public void TallNut_Blink_HealthStageBlock_AndEatenRate_FollowSourceRules()
    {
        var host = new SimHost(0x71u, TerrainKind.Pool);
        var tall = SpawnPlant(host, "P_24", 360f, 2, 101);
        Assert.Equal(8000, tall.Health);
        Assert.Equal(8000, tall.MaxHealth);
        Assert.NotNull(tall.PlantBlink);
        Assert.InRange(tall.PlantBlink!.Countdown, 1000, 1999); // nut-family initial override after the generic 400+Rand(400)
        // Healthy TallNut: DoBlink pre-roll 400+Rand(400), repeat 1000+Rand(1000), then Rand(10) clip bucket.
        tall.PlantBlink.Countdown = 1;
        Step(host, tall);
        Assert.True(tall.PlantBlink.Active);
        Assert.InRange(tall.PlantBlink.Countdown, 1000, 1999);
        Assert.Contains(tall.PlantBlink.ActiveAnimation, new[] { "anim_blink_twice", "anim_blink_thrice" });
        // Stage 1: cracked1 at hp < 5333 (2666..5332); still blinks normally.
        ActorSimulation.ApplyDamage(tall, 2668, DamageKind.Normal, host); // 8000-2668 = 5332
        Assert.Equal(5332, tall.Health);
        Assert.Equal("cracked1", tall.Definition.HealthStages!.StageFor(tall.Health, tall.MaxHealth)!.Id);
        tall.PlantBlink.EndBlink();
        tall.PlantBlink.Countdown = 1;
        Step(host, tall);
        Assert.True(tall.PlantBlink.Active);
        Assert.InRange(tall.PlantBlink.Countdown, 1000, 1999);
        // Stage 2: cracked2 at hp < 2666. DoBlink burns only the unconditional 400+Rand(400)
        // pre-roll and returns: no repeat 1000+Rand(1000), no clip draw/overlay.
        ActorSimulation.ApplyDamage(tall, 2667, DamageKind.Normal, host); // 5332-2667 = 2665
        Assert.Equal(2665, tall.Health);
        Assert.Equal("cracked2", tall.Definition.HealthStages!.StageFor(tall.Health, tall.MaxHealth)!.Id);
        tall.PlantBlink.EndBlink();
        tall.PlantBlink.Countdown = 1;
        Step(host, tall);
        Assert.False(tall.PlantBlink.Active);
        Assert.InRange(tall.PlantBlink.Countdown, 400, 799);
        // AnimateNuts eaten slowdown: 0.1 fps while mRecentlyEatenCountdown > 0, then the
        // resume roll RandRangeFloat(10,15) on the tick the countdown reaches 0.
        tall.RecentlyEatenCountdown = 3;
        for (var i = 0; i < 2; i++) Step(host, tall);
        Assert.Equal(0.1f, tall.PlantIdleRateFps);
        Assert.True(tall.RecentlyEatenCountdown > 0);
        while (tall.RecentlyEatenCountdown > 0) Step(host, tall);
        Assert.InRange(tall.PlantIdleRateFps, 10f, 15f);
    }

    [Fact]
    public void PoleVault_IsBlockedByTallNut_AndStillJumpsOrdinaryPlant()
    {
        // Baseline (3-4/3-8): Z_05 vaults over the first ordinary plant and lands beyond it.
        var hostA = new SimHost(0x72u, TerrainKind.Day);
        var ordinary = SpawnPlant(hostA, "P_01", 200f, 2, 101);
        var zA = SpawnZombie(hostA, "Z_05", 300f, 2, 201);
        var approachA = AdvanceUntil(hostA, zA, () => zA.Phase == ActorPhase.Vaulting, 600);
        Assert.True(approachA < 600, "Z_05 should enter Vaulting at the first plant");
        var triggerA = zA.X;
        var vaultTicksA = AdvanceUntil(hostA, zA, () => zA.Phase != ActorPhase.Vaulting, 500);
        Assert.InRange(vaultTicksA, 170, 190);
        Assert.True(zA.Vaulted);
        Assert.Equal(ActorPhase.Walking, zA.Phase);
        Assert.InRange(zA.X, ordinary.X - 72f, ordinary.X - 68f); // triggerX - 150 = plant.X - 70 (lands 70px beyond the plant)
        Assert.DoesNotContain("bonk", hostA.Cues);
        Assert.DoesNotContain(hostA.Events, e => e.Type == ActorEventType.Particle && e.Text == "tall_nut_block");
        // TallNut: the timed 0.6..0.7 re-find bonks and ends the vault AT the plant.
        var host = new SimHost(0x73u, TerrainKind.Day);
        var tall = SpawnPlant(host, "P_24", 200f, 2, 102);
        var z = SpawnZombie(host, "Z_05", 300f, 2, 202);
        var approach = AdvanceUntil(host, z, () => z.Phase == ActorPhase.Vaulting, 600);
        Assert.True(approach < 600);
        Assert.False(z.Vaulted);
        var cuesBefore = host.Cues.Count;
        var eventsBefore = host.Events.Count;
        var vaultTicks = AdvanceUntil(host, z, () => z.Phase != ActorPhase.Vaulting, 500);
        Assert.InRange(vaultTicks, 100, 140); // first tick with mAnimTime > 0.6 = tick 108 of the 180-tick jump
        Assert.True(z.Vaulted);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal(tall.X, z.X, 3);
        // r119 PvZ-Portable Zombie.cpp:1764-1766: the pole-vaulter bonk subtracts 30 from
        // mPosY directly (actor.Y) and leaves mAltitude untouched. It is not the Dolphin
        // bonk, which sets Altitude=30 instead. Day row2 mPosY=250 -> 220.
        Assert.Equal(250f, host.GetZombieRowY(z.X, z.Row), 3);
        Assert.Equal(220f, z.Y, 3);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.True(z.Falling);
        Assert.True(z.VaultBonkFalling);
        var cue = host.Cues.Skip(cuesBefore).ToArray();
        Assert.Contains("bonk", cue);
        Assert.Contains("grassstep", cue); // .2 and .4 timed cues fired before the .6 window
        Assert.Contains("polevault", cue);
        Assert.Equal("bonk", cue[^1]); // the .6..0.7 bonk is the last vault cue
        var particle = host.Events.Skip(eventsBefore).Single(e => e.Type == ActorEventType.Particle && e.Text == "tall_nut_block");
        Assert.Equal(tall.X + 60f, particle.X, 3);
        Assert.Equal(tall.Y - 20f, particle.Y, 3);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(z), particle.A);
        Assert.Equal(z.Handle, particle.ActorHandle);
        Assert.Equal(200f + 60f, particle.X, 3);
        // Zombie::GetAttackRect after aJumpEnds: back to the ordinary melee rect (50,20,115).
        Assert.Equal(50f, ZombieAttackRules.GetAttackRect(z).Left);
        Assert.Equal(20f, ZombieAttackRules.GetAttackRect(z).Width);
        // r119 source UpdateZombieFalling: for the pole-vaulter bonk mAltitude starts at 0, so
        // HEIGHT_FALLING clears on the next awake tick; the same tick returns to WALKING and
        // UpdateZombiePosition restores logical mPosY at 1 px/tick (220 -> 250 over 30 ticks).
        Step(host, z);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.Equal(221f, z.Y, 3);
        Assert.False(z.Falling);
        Assert.False(z.VaultBonkFalling);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        for (var i = 0; i < 29; i++) Step(host, z);
        Assert.Equal(250f, z.Y, 3);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.True(z.X > tall.X - 40f, $"TallNut vault bonk must not pass the plant (x={z.X})");
        var eatTicks = AdvanceUntil(host, z, () => z.Phase == ActorPhase.Attacking, 120);
        Assert.True(eatTicks < 120, $"bonked zombie should stop and eat the TallNut (x={z.X}, phase={z.Phase})");
        Assert.True(tall.IsAlive);
        var hp = tall.Health;
        for (var i = 0; i < 60; i++) Step(host, z);
        Assert.True(tall.Health < hp);
        // r119: the source-correct one-tick fall frees the walker 29 ticks earlier than the old
        // Altitude=30 surrogate, so these 60 ticks include the additional chew ticks (20 more HP).
        // The only damage source remains this zombie chewing: 4 HP per bite, bounded by the window.
        Assert.InRange(hp - tall.Health, 1, 60);
        Assert.True(tall.Health > 7800); // no explosion/other hit: only bites from one zombie
    }

    [Fact]
    public void DolphinRider_JumpIsBlockedByTallNut_TopOfLilyPadTargetStillBlocks()
    {
        var host = new SimHost(0x74u, TerrainKind.Pool);
        var pad = SpawnPlant(host, "P_17", 360f, 2, 100);
        var tall = SpawnPlant(host, "P_24", 360f, 2, 101); // top of LilyPad cell
        var z = SpawnZombie(host, "Z_15", 732f, 2, 201);
        var ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.Riding, 500);
        Assert.True(ticks < 500);
        ticks = AdvanceUntil(host, z, () => z.DolphinPhase == DolphinRiderPhase.InJump, 500);
        Assert.True(ticks < 500);
        Assert.Equal(ActorPhase.DolphinInJump, z.Phase);
        // The top plant (TallNut) is the vault target, not the LilyPad base.
        Assert.True(host.TryGetPlantTarget(z, out var jumpTarget));
        Assert.Equal(tall.Handle, jumpTarget.Handle);
        var waterCuesBefore = host.Cues.Count(c => c == "zombie_entering_water");
        var cuesBefore = host.Cues.Count;
        var eventsBefore = host.Events.Count;
        ticks = AdvanceUntil(host, z, () => z.DolphinPhase != DolphinRiderPhase.InJump, 300);
        Assert.InRange(ticks, 60, 85); // ShouldTriggerTimedEvent(0.30): after ~69 ticks at 10 fps / 23 frames
        Assert.Equal(DolphinRiderPhase.WalkingInPool, z.DolphinPhase);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.InRange(z.X, 384.8f, 385.0f); // mPosX = 360 + 25 = 385 (minus the same-tick post-landing walk step)
        Assert.Equal(30f, z.Altitude, 3);
        Assert.True(z.Falling);
        Assert.False(z.ChewBlocked);
        Assert.True(z.InPool);
        Assert.Equal(30f, z.AttackLeftOverride);
        Assert.Equal(30f, z.AttackWidthOverride);
        Assert.Equal(20f, z.BodySpanLeftOverride);
        Assert.Equal(42f, z.BodySpanWidthOverride);
        Assert.Equal("anim_swim", z.WalkAnimation);
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.Contains("bonk", host.Cues.Skip(cuesBefore));
        Assert.Equal(waterCuesBefore, host.Cues.Count(c => c == "zombie_entering_water")); // no .49 in-water event after the .30 bonk
        var particle = host.Events.Skip(eventsBefore).Single(e => e.Type == ActorEventType.Particle && e.Text == "tall_nut_block");
        Assert.Equal(420f, particle.X, 3);
        Assert.Equal(tall.Y - 20f, particle.Y, 3);
        Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(z), particle.A);
        Assert.Equal(z.Handle, particle.ActorHandle);
        // HEIGHT_FALLING: 30 -> 0 one per tick; CheckIfPreyCaught is blocked until it ends.
        Step(host, z);
        Assert.Equal(29f, z.Altitude, 3);
        for (var i = 0; i < 20; i++) Step(host, z);
        Assert.True(z.Falling);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal(DolphinRiderPhase.WalkingInPool, z.DolphinPhase);
        for (var i = 0; i < 9; i++) Step(host, z);
        Assert.Equal(0f, z.Altitude, 3);
        Assert.False(z.Falling);
        Assert.True(z.X > tall.X - 40f, $"TallNut dolphin bonk must not pass the plant (x={z.X})");
        var eatTicks = AdvanceUntil(host, z, () => z.Phase == ActorPhase.Attacking, 120);
        Assert.True(eatTicks < 120, $"bonked dolphin rider should stop and eat the TallNut (x={z.X}, phase={z.Phase})");
        var hp = tall.Health;
        for (var i = 0; i < 60; i++) Step(host, z);
        Assert.True(tall.Health < hp);
        Assert.True(pad.IsAlive);
        Assert.True(tall.IsAlive);
    }
}
