using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r54 night plants B: generic GraveConsume / CharmOnBite / IceBlast / DoomBlast.
/// Every timing, geometry, cue, particle, sleep flag and component switch is read from actors.json.
/// </summary>
public class NightPlantsBR54Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    // ------------------------------------------------------------------ test host
    private sealed class NightHost : IActorHost
    {
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; } = new(0x54B0u);
        public Dictionary<long, ActorInstance> Actors { get; } = new();
        public List<ActorInstance> Plants { get; } = new();
        public List<ActorInstance> Zombies { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public List<(ActorInstance Source, ActorTarget Target, int Damage, DamageKind Kind)> DamageRequests { get; } = new();
        public List<ExplosionSpec> ExplosionSpecs { get; } = new();
        public List<(ActorInstance Source, float WorldX, int Row, int DurationTicks)> Craters { get; } = new();
        public List<(ActorInstance Source, float WorldX, int Row)> KillPlantsRequests { get; } = new();
        public HashSet<(int Column, int Row)> Graves { get; } = new();
        public int GraveConsumeAttempts { get; private set; }
        public int GravesConsumed { get; private set; }
        public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;

        public float GetRowY(int row) => 240f + row * 100f;
        public ActorInstance? FindActor(long handle) => Actors.TryGetValue(handle, out var actor) && actor.IsAlive ? actor : null;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            ActorInstance? best = null;
            foreach (var other in Plants)
            {
                if (!other.IsPlant || !other.IsAlive || other.Row != actor.Row)
                    continue;
                if (other.X > actor.X + 20f || actor.X - other.X > 60f)
                    continue;
                if (best is null || other.X > best.X)
                    best = other;
            }
            if (best is null)
                return false;
            target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health, best.Definition, best.CanBeEaten, best.Sleeping);
            return true;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind)
        {
            DamageRequests.Add((source, target, damage, kind));
            if (Actors.TryGetValue(target.Handle, out var victim))
                ActorSimulation.ApplyDamage(victim, damage, kind, this);
        }

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }

        public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec)
        {
            ExplosionSpecs.Add(spec);
            foreach (var zombie in Zombies.ToArray())
            {
                if (!zombie.IsAlive || zombie.MindControlled)
                    continue;
                var area = new AreaDamageSpec(spec.CenterX, spec.CenterY, spec.RadiusPixels, spec.Row, spec.RowSpan,
                    spec.Damage, DamageKind.Explosion, spec.Flags);
                if (!AreaDamageFilter.Hits(in area, zombie.X, zombie.Y, zombie.Row,
                        ZombieBodySpan.From(zombie.Definition)))
                    continue;
                ActorSimulation.ApplyDamage(zombie, spec.Damage, DamageKind.Explosion, this, spec.Flags);
            }
        }

        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);

        public bool TryConsumeGraveStoneAt(float worldX, int row)
        {
            GraveConsumeAttempts++;
            var col = BoardGeometry.PixelToGridX((int)MathF.Floor(worldX));
            if (!Graves.Remove((col, row)))
                return false;
            GravesConsumed++;
            return true;
        }

        public void KillPlantsInCellRequest(ActorInstance source, float worldX, int row)
        {
            KillPlantsRequests.Add((source, worldX, row));
            var col = BoardGeometry.PixelToGridX((int)MathF.Floor(worldX));
            var gx = BoardGeometry.GridToPixelX(col);
            foreach (var plant in Plants.ToArray())
            {
                if (!plant.IsAlive || plant.Row != row || MathF.Abs(plant.X - gx) >= 30f)
                    continue;
                ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Explosion, this);
            }
        }

        public void CraterRequest(ActorInstance source, float worldX, int row, int durationTicks) =>
            Craters.Add((source, worldX, row, durationTicks));
    }

    private static readonly ActorCatalog Cat = Catalog;

    private static ActorInstance Spawn(NightHost host, string id, long handle, float x, float y, int row)
    {
        var definition = Cat.Get(id);
        var actor = ActorSimulation.Spawn(Cat, definition, handle, x, y, row, 0, true, host);
        host.Actors[handle] = actor;
        if (actor.IsPlant) host.Plants.Add(actor); else host.Zombies.Add(actor);
        return actor;
    }

    private static void StepAll(NightHost host)
    {
        host.Tick++;
        foreach (var actor in host.Actors.Values.ToArray())
            ActorSimulation.Step(actor, host);
    }

    // ------------------------------------------------------------------ data
    [Fact]
    public void Data_P12P13P15P16_GenericComponentsVisualsAndPlacement()
    {
        var p12 = Cat.Get("P_12"); var p13 = Cat.Get("P_13"); var p15 = Cat.Get("P_15"); var p16 = Cat.Get("P_16");
        Assert.Equal(ActorImplementationStatus.Implemented, p12.Status);
        Assert.True(p12.Placement!.RequiresGrave);
        Assert.Equal("Gravebuster", p12.Reanim!.Body);
        Assert.Equal("anim_land", p12.StateAnimations!.Single(s => s.State == 0).Animation);
        Assert.False(p12.StateAnimations!.Single(s => s.State == 0).Loop);
        Assert.Equal("anim_idle", p12.StateAnimations!.Single(s => s.State == 1).Animation);
        Assert.True(p12.StateAnimations!.Single(s => s.State == 1).Loop);
        var grave = p12.FindComponent("graveConsume")!;
        Assert.Equal(60, grave.GetInt("landingTicks", 0));
        Assert.Equal(400, grave.GetInt("eatTicks", 0));
        Assert.Equal(30f, grave.GetFloat("eatingSinkOffsetY", 0));
        Assert.Equal("gravebusterchomp", grave.GetString("landingCue", ""));
        Assert.Equal("grave_buster", grave.GetString("startParticle", ""));
        Assert.Equal("grave_buster_die", grave.GetString("clearedParticle", ""));
        Assert.Null(p12.Shadow); // GOTY Plant::DrawShadow seed GRAVEBUSTER returns early.

        Assert.Equal("Hypnoshroom", p13.Reanim!.Body);
        Assert.Equal("anim_idle", p13.Reanim!.BodyIdle);
        var charm = p13.FindComponent("charmOnBite")!;
        Assert.True(charm.GetBool("nocturnal", false));
        Assert.Equal("floop", charm.GetString("charmCue", ""));
        Assert.Equal("mindcontrolled", charm.GetString("controlCue", ""));
        Assert.Equal(0.17f, charm.GetFloat("charmSpeed", 0), 3);
        Assert.Equal(18, charm.GetInt("animTicksPerFrame", 0));
        Assert.Equal("mind_control", charm.GetString("particle", ""));
        Assert.Equal(60f, charm.GetFloat("particleOffsetX", 0));
        Assert.Equal(40f, charm.GetFloat("particleOffsetY", 0));
        Assert.NotNull(p13.Shadow);
        Assert.Equal(-3f, p13.Shadow!.OffsetX); Assert.Equal(51f, p13.Shadow!.OffsetY); // r60: raw source parameter relative to mY=rowY (height 0)
        Assert.Equal(-40f, p12.PlantDrawHeightOffset); // r60 data: Grave Buster PlantDrawHeightOffset
        Assert.Equal(0f, p13.PlantDrawHeightOffset);
        Assert.Equal(0f, p15.PlantDrawHeightOffset);
        Assert.Equal(0f, p16.PlantDrawHeightOffset);

        Assert.Equal("Iceshroom", p15.Reanim!.Body);
        var ice = p15.FindComponent("iceBlast")!;
        Assert.True(ice.GetBool("nocturnal", false));
        Assert.Equal(100, ice.GetInt("delayTicks", 0));
        Assert.Equal(2000, ice.GetInt("chillTicks", 0));
        Assert.Equal(400, ice.GetInt("freezeMinTicks", 0)); Assert.Equal(600, ice.GetInt("freezeMaxTicks", 0));
        Assert.Equal(300, ice.GetInt("coldFreezeMinTicks", 0)); Assert.Equal(400, ice.GetInt("coldFreezeMaxTicks", 0));
        Assert.Equal(20, ice.GetInt("damage", 0)); Assert.Equal(1, ice.GetInt("damageFlagsRaw", 0));
        Assert.Equal("ice_trap", ice.GetString("blastParticle", "")); Assert.Equal(400000, ice.GetInt("blastParticleZIndex", 0));
        Assert.NotNull(p15.Shadow);

        Assert.Equal("DoomShroom", p16.Reanim!.Body);
        var explode = p16.StateAnimations!.Single(s => s.State == 1);
        Assert.Equal("anim_explode", explode.Animation); Assert.False(explode.Loop); Assert.Equal(23f, explode.RateFps);
        var doom = p16.FindComponent("doomBlast")!;
        Assert.True(doom.GetBool("nocturnal", false));
        Assert.Equal(100, doom.GetInt("delayTicks", 0));
        Assert.Equal(250f, doom.GetFloat("radiusPixels", 0)); Assert.Equal(3, doom.GetInt("rowSpan", 0));
        Assert.Equal(1800, doom.GetInt("damage", 0)); Assert.True(doom.GetBool("burn", false));
        Assert.Equal("reverse_explosion", doom.GetString("fuseCue", "")); Assert.Equal("doomshroom", doom.GetString("detonationCue", ""));
        Assert.Equal("doom", doom.GetString("detonationParticle", "")); Assert.Equal(400000, doom.GetInt("detonationParticleZIndex", 0));
        Assert.Equal(18000, doom.GetInt("craterTicks", 0));
        Assert.NotNull(p16.Shadow);

        // Generic zombie melee override for Football (GOTY mZombieRect Rect(50,0,57,115)).
        var football = Cat.Get("Z_08");
        Assert.Equal(50f, football.Melee!.BodyLeft); Assert.Equal(57f, football.Melee!.BodyWidth);
        // r60: plain/armored/newspaper/screen-door zombies declare the original wide attack rect
        // (20,0,50,115); default-rect actors such as Z_09 keep no melee override.
        Assert.Equal((20f, 50f), (Cat.Get("Z_01").Melee!.AttackLeft, Cat.Get("Z_01").Melee!.AttackWidth));
        Assert.Null(Cat.Get("Z_09").Melee);
    }

    [Fact]
    public void ParticleCatalog_HasNightPlantSystemsAndGrids()
    {
        foreach (var key in new[] { "grave_buster", "grave_buster_die", "mind_control", "ice_trap", "ice_trap_release", "doom" })
            Assert.True(ParticleCatalog.TryGet(key, out _), key);
        var catalog = ParticleCatalog.Default;
        Assert.Equal(8, catalog.Images["IMAGE_ROCKSMALL"].Columns); Assert.Equal(2, catalog.Images["IMAGE_ROCKSMALL"].Rows);
        Assert.Equal(8, catalog.Images["IMAGE_DIRTSMALL"].Columns); Assert.Equal(2, catalog.Images["IMAGE_DIRTSMALL"].Rows);
        Assert.Equal(3, catalog.Images["IMAGE_SNOWFLAKES"].Columns);
        Assert.Equal(4, catalog.Images["IMAGE_ICETRAP_PARTICLES"].Columns);
        Assert.Equal(3, catalog.Images["IMAGE_DOOMSHROOM_EXPLOSION_BASE"].Columns);
        Assert.Equal(11, catalog.Systems["doom"].Emitters.Count);
        Assert.Equal(2, catalog.Systems["ice_trap"].Emitters.Count);
    }

    [Fact]
    public void FoleyTable_HasGraveBusterChompRow54AndFloopRow68()
    {
        Assert.True(FoleyCueTable.TryGet("gravebusterchomp", out var chomp));
        Assert.Equal(54, chomp.FoleyType); Assert.Equal(new[] { "gravebusterchomp.ogg" }, chomp.Candidates); Assert.Equal(0f, chomp.PitchRange);
        Assert.True(FoleyCueTable.TryGet("floop", out var floop));
        Assert.Equal(68, floop.FoleyType); Assert.Equal(new[] { "floop.ogg" }, floop.Candidates); Assert.Equal(0f, floop.PitchRange);
    }

    // ------------------------------------------------------------------ Grave Buster
    [Fact]
    public void GraveBuster_Land60ThenEat400_ClearsOnlyAtTick460_WithOriginalParticlesAndCue()
    {
        var host = new NightHost();
        host.Graves.Add((5, 2));
        var plant = Spawn(host, "P_12", 101, BoardGeometry.GridToPixelX(5), 240f, 2);
        var grave = plant.GetComponent<GraveConsumeComponent>()!;
        // r92: anim_land has 7 frames at the rolled PlantInitialize body rate (10..15 fps);
        // original switches on Reanimation::mLoopCount>0, i.e. ceil(7*100/rate) updates to finish
        // plus the next update's loop check. No fixed 60-tick timer any more.
        var landTicks = (int)Math.Ceiling(7 * 100.0 / plant.BodyAnimationRateFps) + 1;
        Assert.InRange(landTicks, 48, 71);
        Assert.Equal(0, plant.State); Assert.Equal(landTicks, plant.StateTimer); Assert.False(plant.Sleeping);
        Assert.Equal(new[] { "gravebusterchomp" }, host.Cues);
        Assert.False(grave.Completed);

        for (var i = 0; i < landTicks - 1; i++) StepAll(host);
        Assert.Equal(0, plant.State); Assert.Equal(1, plant.StateTimer);
        Assert.Contains((5, 2), host.Graves);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "grave_buster");

        host.Tick++; ActorSimulation.Step(plant, host); // step landTicks
        Assert.Equal(1, plant.State); Assert.Equal(400, plant.StateTimer);
        var start = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "grave_buster");
        Assert.Equal(480f, start.X); Assert.Equal(280f, start.Y); Assert.Equal(RowBandZ.Dust(plant.Row), start.A);
        Assert.Equal(plant.Handle, start.ActorHandle);

        for (var i = 0; i < 200; i++) StepAll(host);
        Assert.Equal(200, plant.StateTimer); Assert.True(plant.IsAlive); Assert.Contains((5, 2), host.Graves);
        for (var i = 0; i < 199; i++) StepAll(host);
        Assert.Equal(1, plant.StateTimer); Assert.True(plant.IsAlive); Assert.Contains((5, 2), host.Graves);
        Assert.Equal(0, host.GravesConsumed);

        host.Tick++; ActorSimulation.Step(plant, host); // step landTicks + 400
        Assert.False(plant.IsAlive); Assert.True(plant.RemoveRequested); Assert.True(grave.Completed);
        Assert.DoesNotContain((5, 2), host.Graves); Assert.Equal(1, host.GravesConsumed); Assert.Equal(1, host.GraveConsumeAttempts);
        var die = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "grave_buster_die");
        Assert.Equal(480f, die.X); Assert.Equal(320f, die.Y); Assert.Equal(RowBandZ.Dust(plant.Row), die.A);
        Assert.Single(host.Cues, c => c == "gravebusterchomp");
    }

    [Fact]
    public void GraveBuster_DestroyedBeforeCompletion_DoesNotClearGraveOrPlayDieParticle()
    {
        var host = new NightHost();
        host.Graves.Add((6, 2));
        var plant = Spawn(host, "P_12", 102, BoardGeometry.GridToPixelX(6), 240f, 2);
        var landTicks = (int)Math.Ceiling(7 * 100.0 / plant.BodyAnimationRateFps) + 1;
        for (var i = 0; i < landTicks + 10; i++) StepAll(host); // landing at rolled rate + 10 eating
        Assert.Equal(1, plant.State); Assert.Equal(400 - 10, plant.StateTimer);
        Assert.True(ActorSimulation.ApplyDamage(plant, 9999, DamageKind.Eaten, host));
        Assert.False(plant.IsAlive);
        for (var i = 0; i < 50; i++) StepAll(host);
        Assert.Contains((6, 2), host.Graves); Assert.Equal(0, host.GraveConsumeAttempts);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "grave_buster_die");
    }

    [Fact]
    public void GraveBuster_MissingGraveAtCompletion_StillPlaysClearedParticleAndDies()
    {
        var host = new NightHost();
        var plant = Spawn(host, "P_12", 103, BoardGeometry.GridToPixelX(7), 240f, 2);
        for (var i = 0; i < 460; i++) StepAll(host);
        Assert.False(plant.IsAlive); Assert.Equal(0, host.GravesConsumed); Assert.Equal(1, host.GraveConsumeAttempts);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "grave_buster_die");
        Assert.Single(host.Cues, c => c == "gravebusterchomp");
    }

    // ------------------------------------------------------------------ Hypno-shroom
    [Fact]
    public void Hypno_AwakeBite_NoDamage_FloopAndMindControlOnce_ThenReversesAndIgnoresPlants()
    {
        var host = new NightHost();
        var hypno = Spawn(host, "P_13", 201, 120f, 240f, 2);
        var zombie = Spawn(host, "Z_01", 202, 180f, 240f, 2);
        Assert.False(hypno.Sleeping);
        Assert.True(host.TryGetPlantTarget(zombie, out var pre) && pre.Handle == hypno.Handle && pre.Definition!.Id == "P_13");

        var firstAttacking = false;
        var steps = 0;
        while (!zombie.MindControlled && steps++ < 1200)
        {
            host.Tick++;
            ActorSimulation.Step(hypno, host);
            ActorSimulation.Step(zombie, host);
            if (zombie.Phase == ActorPhase.Attacking && hypno.IsAlive)
            {
                firstAttacking = true;
                Assert.Equal(300, hypno.Health); // awake Hypno takes no bite damage
            }
            Assert.DoesNotContain(host.DamageRequests, r => r.Target.Handle == hypno.Handle);
        }
        Assert.True(firstAttacking, "zombie should have started eating the awake Hypno");
        Assert.True(steps < 1200);
        Assert.True(zombie.MindControlled);
        Assert.False(hypno.IsAlive); Assert.True(hypno.RemoveRequested);
        Assert.Equal(0.17f, zombie.Speed, 4);
        var floopIndex = host.Cues.IndexOf("floop");
        var mcIndex = host.Cues.IndexOf("mindcontrolled");
        Assert.True(floopIndex >= 0 && mcIndex > floopIndex);
        Assert.DoesNotContain("chomp", host.Cues);
        var mc = Assert.Single(host.Events, e => e.Type == ActorEventType.MindControlled);
        Assert.Equal(zombie.Handle, mc.ActorHandle);
        var particle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "mind_control");
        Assert.Equal(zombie.X + 60f, particle.X); Assert.Equal(zombie.Y + 40f, particle.Y); Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(zombie), particle.A);

        // StopEating -> StartWalkAnim rerolls speed with the ordinary PickRandomSpeed range.
        var xAtCharm = zombie.X;
        host.Tick++; ActorSimulation.Step(zombie, host);
        Assert.InRange(zombie.Speed, 0.23f, 0.37f);
        for (var i = 0; i < 12; i++) { host.Tick++; ActorSimulation.Step(zombie, host); }
        Assert.True(zombie.X > xAtCharm, "mind-controlled zombie walks backwards (X increases)");

        // A plant in the charmed zombie's path is never targeted/eaten by it.
        var bystander = Spawn(host, "P_04", 203, 520f, 240f, 2);
        for (var i = 0; i < 120; i++)
        {
            host.Tick++;
            ActorSimulation.Step(bystander, host);
            ActorSimulation.Step(zombie, host);
            Assert.NotEqual(ActorPhase.Attacking, zombie.Phase);
        }
        Assert.True(bystander.IsAlive); Assert.Equal(4000, bystander.Health);
        Assert.True(zombie.X > xAtCharm + 10f);

        // A normal zombie placed in reach fights the charmed zombie; both take chew damage (4 bypass flash/shield).
        var rival = Spawn(host, "Z_01", 204, zombie.X + 14f, 240f, 2);
        Assert.True(ZombieMeleeRules.TryFindFoodTarget(zombie, host.Zombies, out var t1) && t1.Handle == rival.Handle);
        Assert.True(ZombieMeleeRules.TryFindFoodTarget(rival, host.Zombies, out var t2) && t2.Handle == zombie.Handle);
        var charmedHp = zombie.Health; var rivalHp = rival.Health;
        for (var i = 0; i < 30; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(rival, host);
        }
        Assert.True(zombie.Health < charmedHp, $"charmed zombie should be edible; hp {charmedHp}->{zombie.Health}");
        Assert.True(rival.Health < rivalHp, $"charmed zombie should eat rival; hp {rivalHp}->{rival.Health}");

        // After the rival is removed the charmed zombie walks right and leaves the board at x>850 via DieNoLoot.
        ActorSimulation.DieWithLoot(rival, host);
        var exitSteps = 0;
        while (zombie.IsAlive && zombie.X <= 860f && exitSteps++ < 8000)
        {
            host.Tick++; ActorSimulation.Step(zombie, host);
        }
        Assert.True(exitSteps < 8000);
        Assert.True(zombie.X > 850f); Assert.False(zombie.IsAlive); Assert.True(zombie.RemoveRequested);
        Assert.True(zombie.ImmediateBodyRemoval);
    }

    [Fact]
    public void Hypno_DaySleeping_IsEatenNormallyWithoutCharm()
    {
        var host = new NightHost { IsNight = false };
        var hypno = Spawn(host, "P_13", 211, 120f, 240f, 2);
        Assert.True(hypno.Sleeping);
        var zombie = Spawn(host, "Z_01", 212, 200f, 240f, 2);
        var steps = 0;
        while (hypno.IsAlive && steps++ < 2000)
        {
            host.Tick++;
            ActorSimulation.Step(hypno, host);
            ActorSimulation.Step(zombie, host);
        }
        Assert.False(hypno.IsAlive); Assert.True(steps < 2000);
        Assert.False(zombie.MindControlled);
        Assert.Contains(host.DamageRequests, r => r.Target.Handle == hypno.Handle && r.Kind == DamageKind.Eaten);
        Assert.DoesNotContain("floop", host.Cues); Assert.DoesNotContain("mindcontrolled", host.Cues);
    }

    // ------------------------------------------------------------------ Ice-shroom
    [Fact]
    public void IceShroom_After100Ticks_FreezesFirst400to599_Cold300to399_Chills2000_Deals20BypassShield()
    {
        var host = new NightHost();
        var z1 = Spawn(host, "Z_01", 301, 500f, 240f, 2);
        var door = Spawn(host, "Z_07", 302, 520f, 240f, 2);
        var preChilled = Spawn(host, "Z_02", 303, 540f, 240f, 2);
        preChilled.ApplyChill(1000, 0.4f);
        var preFrozen = Spawn(host, "Z_03", 304, 560f, 240f, 2);
        preFrozen.IceTrapTicks = 500; // cold via mIceTrapCounter!=0; decrements every Step
        var ice = Spawn(host, "P_15", 300, 120f, 240f, 2);
        Assert.Equal(1, ice.State); Assert.Equal(100, ice.StateTimer); Assert.False(ice.Sleeping);
        Assert.DoesNotContain("frozen", host.Cues);

        for (var t = 0; t < 99; t++)
        {
            host.Tick++;
            foreach (var z in new[] { z1, door, preChilled, preFrozen }) ActorSimulation.Step(z, host);
            ActorSimulation.Step(ice, host);
        }
        Assert.True(ice.IsAlive); Assert.Equal(1, ice.StateTimer);
        Assert.All(new[] { z1, door, preChilled, preFrozen }, z => Assert.True(z.Health == 270));

        host.Tick++;
        foreach (var z in new[] { z1, door, preChilled, preFrozen }) ActorSimulation.Step(z, host);
        ActorSimulation.Step(ice, host); // 100th tick: DoSpecial
        Assert.False(ice.IsAlive); Assert.True(ice.RemoveRequested); Assert.True(ice.GetComponent<IceBlastComponent>()!.Detonated);

        Assert.Equal(250, z1.Health); Assert.Equal(270 - 20, door.Health); Assert.Equal(1100, door.ShieldHealth); // bypass shield
        Assert.Equal(350, preChilled.HelmetHealth); Assert.Equal(270, preChilled.Health);
        Assert.Equal(1080, preFrozen.HelmetHealth); Assert.Equal(270, preFrozen.Health);
        Assert.All(new[] { z1, door, preChilled, preFrozen }, z => Assert.Equal(2000, z.ChilledTicks));
        Assert.InRange(z1.IceTrapTicks, 400, 599);
        Assert.InRange(door.IceTrapTicks, 400, 599);
        Assert.InRange(preChilled.IceTrapTicks, 300, 399);
        Assert.InRange(preFrozen.IceTrapTicks, 300, 399); // both prior chilled and prior frozen count as "cold"
        Assert.Contains("frozen", host.Cues);
        var particle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "ice_trap");
        Assert.Equal(160f, particle.X); Assert.Equal(280f, particle.Y); Assert.Equal(400000, particle.A);
        Assert.Empty(host.ExplosionSpecs);
    }

    [Fact]
    public void IceShroom_FrozenZombieDoesNotMove_ThawsWithIceTrapRelease_AndChillContinues()
    {
        var host = new NightHost();
        var zombie = Spawn(host, "Z_01", 311, 500f, 240f, 2);
        var ice = Spawn(host, "P_15", 310, 120f, 240f, 2);
        for (var t = 0; t < 100; t++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            ActorSimulation.Step(ice, host);
        }
        Assert.False(ice.IsAlive);
        Assert.InRange(zombie.IceTrapTicks, 400, 599);
        var frozenX = zombie.X; var frozenTicks = zombie.IceTrapTicks;
        for (var t = 0; t < 100; t++) { host.Tick++; ActorSimulation.Step(zombie, host); }
        Assert.Equal(frozenX, zombie.X);
        Assert.Equal(frozenTicks - 100, zombie.IceTrapTicks);
        Assert.True(zombie.ChilledTicks > 0);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.IceTrapReleased);

        var releaseStep = -1;
        var xBeforeThaw = zombie.X;
        var xBeforeThawStep = zombie.X;
        for (var t = 0; t < 700 && frozenTicks - 100 - t > 0; t++)
        {
            xBeforeThawStep = zombie.X;
            host.Tick++; ActorSimulation.Step(zombie, host);
            if (zombie.IceTrapTicks == 0) { releaseStep = t; break; }
        }
        Assert.True(releaseStep >= 0);
        Assert.True(zombie.X < xBeforeThaw, "thaw tick resumes walking immediately (UpdatePlaying decrements before actions)");
        var released = Assert.Single(host.Events, e => e.Type == ActorEventType.IceTrapReleased);
        Assert.Equal(zombie.Handle, released.ActorHandle);
        var releaseParticle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "ice_trap_release");
        Assert.Equal(xBeforeThawStep + 75f, releaseParticle.X); Assert.Equal(zombie.Y + 106f, releaseParticle.Y); Assert.Equal(ActorRenderOrderRules.ZombieEffectZ(zombie, 0), releaseParticle.A);
        Assert.True(zombie.ChilledTicks > 0); // freeze range (300..599) < 2000 chill, so chill remains at thaw
        Assert.True(zombie.ChilledTicks <= 2000);
        Assert.True(zombie.IsAlive);
    }

    [Fact]
    public void IceShroom_SkipsMindControlledZombie_AndDaySleepDoesNothing()
    {
        var host = new NightHost();
        var charmed = Spawn(host, "Z_01", 321, 500f, 240f, 1);
        Assert.True(ActorSimulation.StartMindControlled(charmed, host));
        var ice = Spawn(host, "P_15", 320, 120f, 240f, 2);
        for (var t = 0; t < 100; t++)
        {
            host.Tick++;
            ActorSimulation.Step(charmed, host);
            ActorSimulation.Step(ice, host);
        }
        Assert.False(ice.IsAlive);
        Assert.Equal(270, charmed.Health); Assert.Equal(0, charmed.ChilledTicks); Assert.Equal(0, charmed.IceTrapTicks);
        Assert.True(charmed.MindControlled);

        var dayHost = new NightHost { IsNight = false };
        var sleeper = Spawn(dayHost, "P_15", 322, 120f, 240f, 2);
        Assert.True(sleeper.Sleeping); Assert.Equal(0, sleeper.State); Assert.Equal(0, sleeper.StateTimer);
        var z = Spawn(dayHost, "Z_01", 323, 500f, 240f, 2);
        for (var t = 0; t < 200; t++) StepAll(dayHost);
        Assert.True(sleeper.IsAlive); Assert.True(sleeper.Sleeping); Assert.Equal(0, sleeper.StateTimer);
        Assert.True(z.ChilledTicks == 0 && z.IceTrapTicks == 0 && z.Health == 270);
        Assert.DoesNotContain("frozen", dayHost.Cues);
    }

    [Fact]
    public void IceShroom_SourceOrderPlantThenZombie_ChillIs1999AfterDetonation_And1899After100MoreFrozenTicks()
    {
        var host = new NightHost();
        var zombie = Spawn(host, "Z_01", 311, 500f, 240f, 2);
        var ice = Spawn(host, "P_15", 310, 120f, 240f, 2);
        // Source Board::UpdateGameObjects updates plants before zombies. HitIceTrap sets
        // ChilledTicks=2000/IceTrap=RandRangeInt(400,600); the same tick's UpdatePlaying
        // unconditionally decrements both counters (Zombie.cpp 4617-4633, 7526-7544).
        for (var t = 0; t < 100; t++)
        {
            host.Tick++;
            ActorSimulation.Step(ice, host);
            ActorSimulation.Step(zombie, host);
        }
        Assert.False(ice.IsAlive);
        Assert.InRange(zombie.IceTrapTicks, 400, 599);
        Assert.Equal(1999, zombie.ChilledTicks); // not 2000
        var frozenX = zombie.X; var frozenTicks = zombie.IceTrapTicks;
        for (var t = 0; t < 100; t++) { host.Tick++; ActorSimulation.Step(zombie, host); }
        Assert.Equal(frozenX, zombie.X);          // stays exact X (combined failure was only chilled count)
        Assert.Equal(frozenTicks - 100, zombie.IceTrapTicks);
        Assert.Equal(1899, zombie.ChilledTicks); // not 1900
    }

    [Fact]
    public void Doom_Radius250_Row0AtY50MissesBy5px_ProductionRow2AndRow3OnlyAreInside()
    {
        // Source Board::KillAllZombiesInRadius circle-vs-GetZombieRect. Doom at grid(2,3)
        // has center (240,420); a row0 Z_01 at X200 has mPosY=50 and body rect y50..165.
        // Nearest y=165 -> dy255 > radius250: geometric miss (not a burn-filter bug).
        Assert.Equal(50f, BoardGeometry.GetZombiePosYBasedOnRow(200f, 0, TerrainKind.Day));
        var spec = new AreaDamageSpec(240f, 420f, 250f, 3, 3, 1800, DamageKind.Explosion,
            DamageFlags.Burn, DamageRangeFlags.All);
        Assert.False(AreaDamageFilter.Hits(spec, 200f, 50f, 0));
        Assert.True(AreaDamageFilter.Hits(spec, 130f, 250f, 2)); // row2 ScreenDoor rect inside
        Assert.True(AreaDamageFilter.Hits(spec, 120f, 350f, 3)); // row3 ordinary inside
        Assert.False(AreaDamageFilter.Hits(spec, 640f, 350f, 3)); // outside horizontal radius
    }

    // ------------------------------------------------------------------ Doom-shroom
    [Fact]
    public void DoomShroom_After100Ticks_BurnRadius250Rows3_KillsSameCell_AddsCrater18000()
    {
        var host = new NightHost();
        var neighbor = Spawn(host, "P_04", 500, BoardGeometry.GridToPixelX(4), 240f, 2);
        var inside = Spawn(host, "Z_01", 601, 150f, 240f, 2);
        var outside = Spawn(host, "Z_01", 602, 600f, 240f, 2);
        var otherRow = Spawn(host, "Z_01", 603, 300f, 240f, 0);
        var farRow = Spawn(host, "Z_02", 604, 700f, 240f, 4);
        var charmed = Spawn(host, "Z_01", 605, 300f, 240f, 2);
        charmed.X = 250f; // inside radius, same row as Doom; mind control excludes it from area damage
        Assert.True(ActorSimulation.StartMindControlled(charmed, host));
        var doom = Spawn(host, "P_16", 510, BoardGeometry.GridToPixelX(3), 240f, 2);
        // GOTY: PlantInitialize only creates the fungus; UpdateDoomShroom enters DOINGSPECIAL on
        // the first awake Plant::Update (after DoPlantingEffects).
        Assert.Equal(0, doom.State); Assert.Equal(0, doom.StateTimer); Assert.DoesNotContain("reverse_explosion", host.Cues); Assert.DoesNotContain("doomshroom", host.Cues);
        StepAll(host); // 1st tick: enter DoingSpecial (100) then the same-tick countdown decrement -> 99
        Assert.Equal(1, doom.State); Assert.Equal(99, doom.StateTimer); Assert.Contains("reverse_explosion", host.Cues);
        Assert.DoesNotContain("doomshroom", host.Cues);

        for (var t = 0; t < 98; t++) StepAll(host);
        Assert.True(doom.IsAlive); Assert.Equal(1, doom.StateTimer);
        Assert.True(inside.IsAlive && outside.IsAlive && otherRow.IsAlive && farRow.IsAlive && charmed.IsAlive);
        Assert.Empty(host.ExplosionSpecs);

        StepAll(host); // 100th tick
        Assert.False(doom.IsAlive); Assert.True(doom.RemoveRequested);
        var spec = Assert.Single(host.ExplosionSpecs);
        Assert.Equal(1800, spec.Damage); Assert.Equal(250f, spec.RadiusPixels); Assert.Equal(3, spec.RowSpan); Assert.Equal(2, spec.Row);
        Assert.Equal(320f, spec.CenterX); Assert.Equal(280f, spec.CenterY); Assert.Equal(DamageFlags.Burn, spec.Flags);
        Assert.Contains("doomshroom", host.Cues);
        var particle = Assert.Single(host.Events, e => e.Type == ActorEventType.Particle && e.Text == "doom");
        Assert.Equal(320f, particle.X); Assert.Equal(280f, particle.Y); Assert.Equal(400000, particle.A);
        var craterReq = Assert.Single(host.Craters);
        Assert.Equal(280f, craterReq.WorldX); Assert.Equal(2, craterReq.Row); Assert.Equal(18000, craterReq.DurationTicks);
        Assert.Single(host.KillPlantsRequests);

        // Inside radius (row 2 x150 and row 0 x300): charred death, armor untouched.
        Assert.True(inside.AshDeathStarted); Assert.False(inside.IsAlive); Assert.True(inside.RemoveRequested); Assert.Equal(0, inside.Health);
        Assert.True(otherRow.AshDeathStarted); Assert.False(otherRow.IsAlive);
        // Outside radius / mind-controlled: unaffected.
        Assert.True(outside.IsAlive); Assert.Equal(270, outside.Health); Assert.False(outside.AshDeathStarted);
        Assert.True(farRow.IsAlive); Assert.Equal(270, farRow.Health); Assert.False(farRow.AshDeathStarted);
        Assert.True(charmed.IsAlive); Assert.Equal(270, charmed.Health); Assert.False(charmed.AshDeathStarted);
        // Adjacent-cell plant survives; Doom's own cell (it was the only plant there) is cleared by the request.
        Assert.True(neighbor.IsAlive); Assert.Equal(4000, neighbor.Health);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.AshDeath && e.ActorHandle == inside.Handle);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.AshDeath && e.ActorHandle == otherRow.Handle);
    }

    [Fact]
    public void DoomShroom_DaySleeping_DoesNotTickCountdownOrCue()
    {
        var host = new NightHost { IsNight = false };
        var doom = Spawn(host, "P_16", 521, 280f, 240f, 2);
        Assert.True(doom.Sleeping); Assert.Equal(0, doom.State); Assert.Equal(0, doom.StateTimer);
        Assert.Empty(host.Cues);
        var z = Spawn(host, "Z_01", 522, 150f, 240f, 2);
        for (var t = 0; t < 150; t++) StepAll(host);
        Assert.True(doom.IsAlive); Assert.True(doom.Sleeping); Assert.Equal(0, doom.StateTimer);
        Assert.Empty(host.ExplosionSpecs); Assert.Empty(host.Craters); Assert.DoesNotContain("doomshroom", host.Cues);
        Assert.True(z.IsAlive); Assert.Equal(270, z.Health);
    }
}
