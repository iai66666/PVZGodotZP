using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class ActorRuntimeTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Catalog_UsesUnifiedIdsInIntroductionOrder()
    {
        var catalog = Catalog;

        Assert.Equal(49, catalog.Plants.Count);
        Assert.Equal(33, catalog.Zombies.Count);

        for (var i = 0; i < catalog.Plants.Count; i++)
            Assert.Equal($"P_{i + 1:00}", catalog.Plants[i].Id);

        for (var i = 0; i < catalog.Zombies.Count; i++)
            Assert.Equal($"Z_{i + 1:00}", catalog.Zombies[i].Id);

        Assert.Equal("P_01", catalog.GetPlant(0).Id);
        Assert.Equal("PEASHOOTER", catalog.GetPlant(0).LegacyId);
        Assert.Equal("P_02", catalog.GetPlant(1).Id);
        Assert.Equal("SUNFLOWER", catalog.GetPlant(1).LegacyId);
        Assert.Equal("Z_01", catalog.GetZombie(0).Id);
        Assert.Equal("ZOMBIE", catalog.GetZombie(0).LegacyId);
        Assert.Equal("Z_02", catalog.GetZombie(2).Id);
        Assert.Equal("CONEHEAD_ZOMBIE", catalog.GetZombie(2).LegacyId);
        Assert.Equal(2, catalog.GetZombie(2).LegacyIndex);
    }

    [Fact]
    public void Catalog_AcceptsCountsAbove49And33_FromDefinitions()
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ActorCatalog.EmbeddedResource)!;
        using var reader = new StreamReader(stream);
        var root = JsonNode.Parse(reader.ReadToEnd())!.AsObject();

        var plants = root["plants"]!.AsArray();
        var plant = plants[^1]!.DeepClone().AsObject();
        plant["actorId"] = "P_50";
        plant["legacyId"] = "SYNTHETIC_R22_PLANT";
        plant["legacyIndex"] = 49;
        plants.Add(plant);

        var zombies = root["zombies"]!.AsArray();
        var zombie = zombies[^1]!.DeepClone().AsObject();
        zombie["actorId"] = "Z_34";
        zombie["legacyId"] = "SYNTHETIC_R22_ZOMBIE";
        zombie["legacyIndex"] = 33;
        zombies.Add(zombie);

        var catalog = ActorCatalog.FromJson(root.ToJsonString(), "<synthetic 50/34>");

        Assert.Equal(50, catalog.Plants.Count);
        Assert.Equal(34, catalog.Zombies.Count);
        Assert.Equal("P_50", catalog.GetPlant(49).Id);
        Assert.Equal("Z_34", catalog.GetZombie(33).Id);
        Assert.Equal("SYNTHETIC_R22_PLANT", catalog.GetPlant(49).LegacyId);
    }

    [Fact]
    public void LegacyTablesCarryTheSameUnifiedIds()
    {
        var data = GameDataLoader.LoadEmbedded();
        Assert.Equal("P_01", data.GetPlant(0).ActorId);
        Assert.Equal("P_02", data.GetPlant(1).ActorId);
        Assert.Equal("Z_01", data.GetZombie(0).ActorId);
        Assert.Equal("Z_02", data.GetZombie(2).ActorId);
    }

    [Fact]
    public void Catalog_HasNoRandomHairAndNoMustache()
    {
        var catalog = Catalog;

        foreach (var zombie in catalog.Zombies)
        {
            Assert.NotNull(zombie.Appearance);
            if (zombie.LegacyId is "GARGANTUAR" or "IMP" or "BOSS")
            {
                // W5 M8 source Gargantuar/Imp explicitly set mVariant=false (no tongue/hair variant).
                Assert.Equal(0f, zombie.Appearance!.VariantChance, 3);
                Assert.Empty(zombie.Appearance.VariantTracks);
                Assert.Empty(zombie.Appearance.ForcedHiddenTracks);
                continue;
            }
            Assert.Equal(0.2f, zombie.Appearance!.VariantChance, 3);
            Assert.Equal(new[] { "anim_tongue" }, zombie.Appearance.VariantTracks);
            Assert.DoesNotContain(zombie.Appearance.VariantTracks, t => t.Equals("anim_hair", StringComparison.OrdinalIgnoreCase));
            Assert.Contains("Zombie_mustache", zombie.Appearance.ForcedHiddenTracks);

            if (zombie.Reanim is not null)
                Assert.DoesNotContain(zombie.Reanim.VisibleTracks, t => t.Equals("Zombie_mustache", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void Catalog_ShootersHaveRealMuzzleTracks()
    {
        var catalog = Catalog;
        var shooters = catalog.Plants.Where(p => p.HasComponent("shooter")).ToList();

        Assert.NotEmpty(shooters);
        foreach (var shooter in shooters)
        {
            var fixedOrigin = shooter.Shoot is { OriginX: not null, OriginY: not null };
            if (shooter.Muzzle is null)
            {
                // r116 3-3 Threepeater: Plant::Fire's fixed (mX+45,mY+10) origin, never a muzzle track.
                Assert.True(fixedOrigin, shooter.Id + " shooter without muzzle must declare a fixed shoot origin");
            }
            else
            {
                Assert.False(string.IsNullOrWhiteSpace(shooter.Muzzle.Track));
                Assert.Contains(shooter.Muzzle.Follow, new[] { "head", "body" });
            }
            Assert.True(catalog.TryGetProjectile(shooter.Projectile, out _));
            Assert.NotNull(shooter.Shoot);
        }
        var threepeater = catalog.Get("P_19");
        Assert.Null(threepeater.Muzzle);
        Assert.Equal("multiHead", threepeater.Shoot!.Layer);
        Assert.Equal(45f, threepeater.Shoot.OriginX);
        Assert.Equal(10f, threepeater.Shoot.OriginY);
        Assert.Equal(3, threepeater.Reanim!.AttachmentLayers.Count);
    }

    [Fact]
    public void AnimationContracts_MatchOriginalSourceValues()
    {
        var catalog = Catalog;
        var pea = catalog.GetPlant(0).Shoot!;
        Assert.Equal("head", pea.Layer);
        Assert.Equal(35f, pea.Rate);
        Assert.Equal(35, pea.Counter);
        Assert.Equal(34, pea.FireTick);
        Assert.Equal(11.9f, pea.FireFrame, 3);
        Assert.Equal(54, pea.StartFrame);
        Assert.Equal(25, pea.FrameCount);

        var puff = catalog.GetPlant(8).Shoot!;
        Assert.Equal("body", puff.Layer);
        Assert.Equal(35f, puff.Rate);
        Assert.Equal(29, puff.Counter);
        Assert.Equal(28, puff.FireTick);
        Assert.Equal(9.8f, puff.FireFrame, 3);
        Assert.Equal(40f, puff.OriginX);
        Assert.Equal(40f, puff.OriginY);

        var zombie = catalog.GetZombie(0).Walk!;
        Assert.Equal("anim_walk", zombie.Animation);
        Assert.Equal(44, zombie.StartFrame);
        Assert.Equal(90, zombie.EndFrame);
        Assert.Equal(47, zombie.FrameCount);
        Assert.Equal(49.8f, zombie.Distance, 2);
        Assert.Equal(47, zombie.GroundX.Count);
        Assert.Contains(zombie.PlantedRanges, r => r.StartFrame == 61 && r.EndFrame == 66);
        Assert.Contains(zombie.PlantedRanges, r => r.StartFrame == 84 && r.EndFrame == 90);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void ShooterShotTicks_AreFrameRateIndependent(int fps)
    {
        var shots = RunShooterAtFps(fps, seconds: 10, out var ticks);

        Assert.Equal(1000, ticks);
        // Local 1.0.0.1051 Plant::UpdateShooter 0x45F8A0: mLaunchCounter--; when <=0
        // it resets to mLaunchRate - Rand(15) (136..150 for mLaunchRate 150) and calls
        // FindTargetAndFire. r57 PlantInitialize consumes generic body rate, generic blink
        // 400+Rand(400), launch Rand(151)=109, then the pea override 15..20; periodic generic
        // blink pre-rolls (400+Rand(400)) run after the shooter tick on the shared RNG.
        // The shooting animation still releases at FireTick=34 elapsed ticks (+34).
        var expected = ReferencePeashooterShotTicks(1234, 1000);
        Assert.Equal(new long[] { 143, 282, 421, 567, 710, 858 }, expected);
        Assert.Equal(expected, shots);
        for (var i = 1; i < shots.Count; i++)
            Assert.InRange(shots[i] - shots[i - 1], 136, 150);
    }

    [Fact]
    public void ShooterUsesTheVisualMuzzleEveryFrame()
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        var host = new RecordingHost(7)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };

        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);

        // r57 PlantInitialize order: generic body rate 10..15, generic blink 400+Rand(400),
        // then ShooterComponent.OnSpawn mLaunchCounter = Rand(mLaunchRate+1) = Rand(151),
        // then the pea-family override 15..20. Seed 7 rolls initial counter 5: no shot
        // before launch tick 5, the anim_shooting counter then runs 34 ticks and releases
        // at tick 39. The reset at tick 5 is 150-Rand(15)=137, so the second launch is
        // tick 142 and its release is tick 176 (the generic blink countdown stays above 0
        // through the window, so it consumes no token before this reset draw).
        var referenceRng = new Mt19937(7);
        _ = referenceRng.NextFloatRange(5f); // generic PlantInitialize body rate
        _ = referenceRng.NextBelow(400); // generic PlantInitialize blink countdown
        var initialCounter = referenceRng.NextBelow(151);
        _ = referenceRng.NextFloatRange(5f); // pea-family override 15..20
        var firstLaunchTick = Math.Max(1, initialCounter);
        var firstFireTick = firstLaunchTick + 34;
        Assert.Equal(5, firstLaunchTick);
        Assert.Equal(39, firstFireTick);
        while (host.Tick < firstFireTick - 1)
        {
            host.Tick++;
            actor.SetVisualMuzzle(7f, 8f);
            ActorSimulation.Step(actor, host);
            Assert.Empty(host.Projectiles);
        }

        Assert.Equal(firstFireTick - 1, host.Tick);
        Assert.Empty(host.Projectiles);
        Assert.True(actor.ShotActive);

        host.Tick++;
        actor.SetVisualMuzzle(9f, 10f);
        ActorSimulation.Step(actor, host);

        var first = Assert.Single(host.Projectiles);
        Assert.Equal(49f, first.X, 3);
        Assert.Equal(290f, first.Y, 3);
        Assert.False(actor.ShotActive);
        Assert.Equal(34, actor.ShotTick);
        Assert.True(actor.ShotFrame >= definition.Shoot!.FireFrame);

        // Second launch is the first reset value (137) after the first launch: tick 142.
        var resetCounter = 150 - referenceRng.NextBelow(15);
        Assert.Equal(137, resetCounter);
        var secondFireTick = firstLaunchTick + resetCounter + 34;
        Assert.Equal(176, secondFireTick);
        while (host.Projectiles.Count < 2 && host.Tick < secondFireTick + 10)
        {
            host.Tick++;
            actor.SetVisualMuzzle(11f, 12f);
            ActorSimulation.Step(actor, host);
        }

        Assert.Equal(2, host.Projectiles.Count);
        Assert.Equal(secondFireTick, host.Tick);
        Assert.Equal(34, host.Events.Last(e => e.Type == ActorEventType.Shot).A);
        Assert.Equal(51f, host.Projectiles[1].X, 3);
        Assert.Equal(292f, host.Projectiles[1].Y, 3);
    }

    [Fact]
    public void MuzzleSolver_FollowsTheTrackOnEveryFrame()
    {
        var head = new FakeTrackSpace("idle_mouth");
        var muzzle = new MuzzleDefinition
        {
            Follow = "head",
            Track = "idle_mouth",
            OffsetX = 2f,
            OffsetY = 3f,
            FallbackX = 40f,
            FallbackY = -5f,
        };

        for (var frame = 0; frame < 20; frame++)
        {
            head.Point = new ActorPoint(10f + frame, 20f + frame * 2f);
            Assert.True(MuzzleSolver.TryResolve(muzzle, head, null, out var point));
            Assert.Equal(head.Point.X + 2f, point.X, 3);
            Assert.Equal(head.Point.Y + 3f, point.Y, 3);
        }

        Assert.False(MuzzleSolver.TryResolve(muzzle, new FakeTrackSpace("other"), null, out var fallback));
        Assert.Equal(new ActorPoint(40f, -5f), fallback);
    }

    [Fact]
    public void MuzzleSolver_PixelOffsetsAreNotScaledByTheTrack()
    {
        // Plant::GetPeaHeadOffset returns only anim_stem's mTransX/mTransY; Plant::Fire then
        // adds (24,-33) board pixels. The stem's 0.555 track scale must not shrink them.
        var body = new FakeTrackSpace("anim_stem") { Point = new ActorPoint(42f, 46f) };
        var muzzle = new MuzzleDefinition
        {
            Follow = "body",
            Track = "anim_stem",
            OffsetX = 24f,
            OffsetY = -33f,
            OffsetInPixels = true,
        };

        Assert.True(MuzzleSolver.TryResolve(muzzle, null, body, out var point));
        Assert.Equal(66f, point.X, 3);
        Assert.Equal(13f, point.Y, 3);
    }

    [Fact]
    public void ZombiePreviewIdleVariantsMatchSource()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(20261214);
        var idle2 = 0;
        var idle = 0;

        for (var i = 0; i < 1000; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, zombie, i, 1000f, 200f, 2, 0,
                aiEnabled: false, host, isPreview: true);
            Assert.True(actor.IdleChosen);
            Assert.InRange(actor.IdleStartNormalized, 0f, 0.99f);
            if (actor.IdleAnimation == "anim_idle2")
            {
                idle2++;
                Assert.InRange(actor.IdleRateFps, 12f, 24f);
            }
            else
            {
                Assert.Equal("anim_idle", actor.IdleAnimation);
                idle++;
                Assert.InRange(actor.IdleRateFps, 12f, 18f);
            }
        }

        Assert.InRange(idle2, 700, 800);
        Assert.InRange(idle, 200, 300);
    }

    [Fact]
    public void ZombieWalkVariantsAreFiftyFifty()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(77);
        var walk2 = 0;
        var walk = 0;

        for (var i = 0; i < 400; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, zombie, i, 800f, 280f, 2, 0,
                aiEnabled: true, host);
            if (actor.WalkAnimation == "anim_walk2")
                walk2++;
            else
            {
                Assert.Equal("anim_walk", actor.WalkAnimation);
                walk++;
            }
        }

        Assert.InRange(walk2, 160, 240);
        Assert.InRange(walk, 160, 240);
    }

    [Fact]
    public void TongueVariant_MatchesTheOriginalRand5Rule()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(123456);
        var reference = new Mt19937(123456);

        for (var i = 0; i < 200; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, zombie, i, 780f, 280f, 2, 0, true, host);
            // Spawn order: variant (!Rand(5)) first, then Zombie::Initialize PickRandomSpeed,
            // StartWalkAnim PickRandomSpeed (the kept value), then Rand(2) clip selection.
            var expectedVariant = reference.NextBelow(5) == 0;
            reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
            reference.NextFloatRange(0.37f - 0.23f);
            reference.NextFloatRange(0.37f - 0.23f);
            reference.NextBelow(2); // StartWalkAnim walk2/walk variant
            Assert.Equal(expectedVariant, actor.Variant);
        }

        var count = 0;
        const int samples = 10000;
        for (var i = 0; i < samples; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, zombie, i, 780f, 280f, 2, 0, true, host);
            if (actor.Variant)
                count++;
        }

        Assert.InRange(count, 1850, 2150); // 20% +/- 1.5%
    }

    [Fact]
    public void PreviewAndBattleUseTheSameActorState_OnlyAiFlagDiffers()
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        var previewHost = new RecordingHost(1)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var preview = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, aiEnabled: false, previewHost);
        preview.IsPreview = true;

        for (var i = 0; i < 200; i++)
        {
            previewHost.Tick++;
            ActorSimulation.Step(preview, previewHost);
        }

        Assert.Empty(previewHost.Projectiles);
        Assert.Equal(definition.Health, preview.Health);

        var battleHost = new RecordingHost(1)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var battle = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, aiEnabled: true, battleHost);
        // r57 seed 1 PlantInitialize order: generic rate, generic blink 400+Rand(400), launch
        // counter Rand(151)=129, pea override 15..20; the shot animation releases at +34.
        var referenceRng = new Mt19937(1);
        _ = referenceRng.NextFloatRange(5f);
        _ = referenceRng.NextBelow(400);
        var expectedFireTick = referenceRng.NextBelow(151) + 34;
        _ = referenceRng.NextFloatRange(5f);
        Assert.Equal(163, expectedFireTick);
        for (var i = 0; i < expectedFireTick - 1; i++)
        {
            battleHost.Tick++;
            ActorSimulation.Step(battle, battleHost);
        }
        Assert.Empty(battleHost.Projectiles);
        battleHost.Tick++;
        ActorSimulation.Step(battle, battleHost);
        Assert.Single(battleHost.Projectiles);
    }

    [Fact]
    public void ZombieWalk_UsesGroundTrackRateAndDisplacement()
    {
        var catalog = Catalog;
        var definition = catalog.GetZombie(0);
        var walk = definition.Walk!;
        var host = new RecordingHost(9);
        var zombie = ActorSimulation.Spawn(catalog, definition, 1, 700f, 280f, 2, 0, true, host);

        Assert.True(zombie.GaitDriven);
        Assert.Equal(0, zombie.WalkFrame);
        Assert.Equal(walk.AnimRateFps(zombie.Speed, zombie.WalkAnimation), zombie.WalkRateFps, 3);

        var expectedRate = zombie.Speed * (walk.FrameCount / walk.Distance) * 47f / walk.Scale;
        Assert.Equal(expectedRate, zombie.WalkRateFps, 3);

        var ground = walk.GroundFor(zombie.WalkAnimation);
        var startX = zombie.X;
        var maxStep = 0f;
        for (var i = 0; i < 1200; i++)
        {
            var frameBefore = zombie.WalkFrame;
            var xBefore = zombie.X;
            host.Tick++;
            ActorSimulation.Step(zombie, host);
            // Zombie::UpdateZombieWalking: every 100 Hz tick moves by the _ground delta
            // between the frame the clip is at and the next one, at its rate (getTrackVelocity).
            var at = Math.Min(walk.FrameCount - 2, frameBefore);
            var expected = -(ground[at + 1] - ground[at]) * walk.PixelsPerUnit * (zombie.WalkRateFps / 100f);
            // X is a float near hundreds of pixels, so one tick's sub-pixel delta is read to 3 places.
            Assert.Equal(expected, zombie.X - xBefore, 3);
            maxStep = MathF.Max(maxStep, MathF.Abs(zombie.X - xBefore));
        }

        Assert.True(maxStep < 0.5f, $"walk displacement must be continuous per tick, got {maxStep:F3} px");
        var average = (startX - zombie.X) / 1200f;
        // Source pace: about 47/100 of mVelX (raw _ground units are board pixels); the exact
        // per-tick deltas are asserted above, this guards the overall speed.
        Assert.True(average >= zombie.Speed * 0.45f && average <= zombie.Speed * 0.50f,
            $"average={average:F5} speed={zombie.Speed:F5} rate={zombie.WalkRateFps:F4} anim={zombie.WalkAnimation}");
    }

    [Fact]
    public void WalkerMovesAndEatsThroughGenericComponents()
    {
        var catalog = Catalog;
        var zombieDef = catalog.GetZombie(0);
        var host = new RecordingHost(9);
        var zombie = ActorSimulation.Spawn(catalog, zombieDef, 1, 700f, 280f, 2, 0, true, host);

        for (var i = 0; i < 100; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }

        Assert.True(zombie.X < 700f);
        Assert.Equal(ActorPhase.Walking, zombie.Phase);

        host.Plant = new ActorTarget(42, ActorId.Plant(4), 600f, 280f, 2, 4000);
        zombie.X = 610f;
        // Attack begins on the next _ground frame event, then the first bite is 4 ticks later.
        for (var i = 0; i < 40; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }

        Assert.NotEmpty(host.DamageRequests);
        Assert.Equal(4, host.DamageRequests[0].Damage);
    }

    [Fact]
    public void PoleVaulterVaultsAndLandsAheadOfThePlant()
    {
        var catalog = Catalog;
        var zombieDef = catalog.GetZombie(3); // legacy ZombieType index 3 = pole vaulter
        var host = new RecordingHost(3)
        {
            Plant = new ActorTarget(42, ActorId.Plant(4), 500f, 280f, 2, 300),
        };
        // r60: UpdateZombiePolevaulter runs every 100Hz tick (not only on a _ground frame
        // event). This scripted host returns its Plant unconditionally; start just inside
        // the PRE_VAULT attack trigger (original mX<=p+79) so the jump is the usual ~1px arc.
        var zombie = ActorSimulation.Spawn(catalog, zombieDef, 1, 580.8f, 280f, 2, 0, true, host);

        for (var i = 0; i < 30 && zombie.Phase == ActorPhase.Walking; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.Equal(ActorPhase.Vaulting, zombie.Phase);
        // Original UpdateZombiePolevaulter: anim_jump 43 frames at 24fps PLAY_ONCE_AND_HOLD,
        // mAnimRate=24 => aAnimDuration=43/24*100=179.1667, finishing on tick 180.
        Assert.Equal(180, zombie.VaultDurationTicks);
        Assert.Equal(180, zombie.VaultTicks);
        Assert.Equal(0, zombie.VaultElapsedTicks);
        Assert.True(zombie.VaultPoleDropped); // mHasObject=false on jump-start tick
        Assert.Equal("anim_run", zombie.WalkAnimation);
        Assert.InRange(zombie.Speed, 0.66f, 0.68f);
        var triggerX = zombie.X;
        var jumpDistance = MathF.Truncate(triggerX) - 500f - 80f; // aJumpDistance = mX - plant.mX - 80
        var expectedVelocity = jumpDistance / (43f * 100f / 24f);
        Assert.Equal(expectedVelocity, zombie.VaultSpeed, 4);

        // Still in IN_VAULT on elapsed ticks 1..179; the jump cursor holds the final frame on 179.
        for (var i = 0; i < 179; i++)
        {
            host.Tick++;
            ActorSimulation.Step(zombie, host);
        }
        Assert.Equal(ActorPhase.Vaulting, zombie.Phase);
        Assert.Equal(179, zombie.VaultElapsedTicks);
        Assert.Equal(1, zombie.VaultTicks);
        Assert.False(zombie.Vaulted);

        // Tick 180: loopCount>0 => mPosX -=150, POST_VAULT, StartWalkAnim(0): ordinary speed
        // .23...37 reroll and anim_walk become active.
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        Assert.True(zombie.Vaulted);
        Assert.Equal(ActorPhase.Walking, zombie.Phase);
        Assert.Equal(180, zombie.VaultElapsedTicks);
        Assert.Equal(0, zombie.VaultTicks);
        var expectedLand = triggerX - 180f * expectedVelocity - 150f; // mPosX -= mVelX; loop-end -150
        // 180 repeated float subtractions leave a few thousandths of drift from the closed form.
        Assert.Equal(expectedLand, zombie.X, 1);
        Assert.InRange(zombie.X, 429.5f, 431.0f); // plant.X -70 + trigger fractional X (mX=580 jumpDistance 0)
        Assert.InRange(triggerX, 580f, 581f); // every-tick trigger just inside p+79; mX=580 => jumpDistance 0
        Assert.InRange(zombie.Speed, 0.23f, 0.37f);
        Assert.Equal("anim_walk", zombie.WalkAnimation);
        var postWalk = zombieDef.Vault!.PostVaultWalk!;
        Assert.Equal(postWalk.AnimRateFps(zombie.Speed, "anim_walk"), zombie.WalkRateFps, 3);
        Assert.Equal(0, zombie.WalkFrame);

        // First post-vault walk tick uses anim_walk's own _ground samples, not anim_run's.
        var landX = zombie.X;
        host.Tick++;
        ActorSimulation.Step(zombie, host);
        var expectedStep = -(postWalk.GroundX[1] - postWalk.GroundX[0]) * postWalk.PixelsPerUnit * (zombie.WalkRateFps / 100f);
        Assert.Equal(landX + expectedStep, zombie.X, 3);
        Assert.True(zombie.X < landX);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void FrameClock_ConsumesTheSameTicksAtAnyRenderRate(int fps)
    {
        var clock = new ActorFrameClock();
        for (var frame = 0; frame < fps * 10; frame++)
            clock.Advance(1d / fps);

        Assert.Equal(1000, clock.Tick);
        Assert.InRange(clock.Alpha, 0f, 1f);
    }

    /// <summary>
    /// Independent model of local PlantInitialize (r57 order) + UpdateShooter + UpdateBlink for
    /// a Peashooter: generic body rate 10..15, generic blink 400+Rand(400), launch counter
    /// Rand(151), pea-family override 15..20; each tick UpdateShooter's reset Rand(15) runs
    /// before UpdateBlink's generic DoBlink pre-roll 400+Rand(400). Shoots at reset+34.
    /// </summary>
    private static List<long> ReferencePeashooterShotTicks(uint seed, int ticks)
    {
        var rng = new Mt19937(seed);
        _ = rng.NextFloatRange(5f);
        var blinkCountdown = 400 + rng.NextBelow(400);
        var counter = rng.NextBelow(151);
        _ = rng.NextFloatRange(5f);
        var shots = new List<long>();
        long? pendingFireTick = null;
        for (long tick = 1; tick <= ticks; tick++)
        {
            if (pendingFireTick == tick)
            {
                shots.Add(tick);
                pendingFireTick = null;
            }
            counter--;
            if (counter <= 0)
            {
                counter = 150 - rng.NextBelow(15);
                pendingFireTick = tick + 34;
            }
            if (blinkCountdown > 0)
            {
                blinkCountdown--;
                if (blinkCountdown == 0)
                    blinkCountdown = 400 + rng.NextBelow(400);
            }
        }
        return shots;
    }

    private static List<long> RunShooterAtFps(int fps, int seconds, out long finalTick)
    {
        var catalog = Catalog;
        var definition = catalog.GetPlant(0);
        var host = new RecordingHost(1234)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var actor = ActorSimulation.Spawn(catalog, definition, 1, 40f, 280f, 2, 2, true, host);
        var clock = new ActorFrameClock();
        var shots = new List<long>();
        var lastCount = 0;
        long simulationTick = 0;

        var frames = fps * seconds;
        for (var frame = 0; frame < frames; frame++)
        {
            var steps = clock.Advance(1d / fps);
            for (var step = 0; step < steps; step++)
            {
                simulationTick++;
                host.Tick = (int)simulationTick;
                ActorSimulation.Step(actor, host);
                if (host.Projectiles.Count != lastCount)
                {
                    lastCount = host.Projectiles.Count;
                    shots.Add(simulationTick);
                }
            }
        }

        finalTick = clock.Tick;
        return shots;
    }

    private sealed class FakeTrackSpace(string track) : IMuzzleSpace
    {
        public string Track { get; } = track;
        public ActorPoint Point { get; set; }
        public bool HasTrack(string trackName) => string.Equals(trackName, Track, StringComparison.Ordinal);
        public ActorPoint GetTrackPointLocal(string trackName, float offsetX, float offsetY) =>
            new(Point.X + offsetX, Point.Y + offsetY);
        public ActorPoint GetTrackOriginLocal(string trackName) => Point;
    }

    private sealed class RecordingHost : IActorHost
    {
        public RecordingHost(uint seed) => Rng = new Mt19937(seed);

        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public ActorTarget? Plant { get; set; }
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<(ActorInstance Source, ActorTarget Target, int Damage)> DamageRequests { get; } = new();
        public List<SunRequest> Suns { get; } = new();
        public List<ExplosionRequest> Explosions { get; } = new();
        public List<ChompRequest> Chomps { get; } = new();
        public List<string> Cues { get; } = new();

        public float GetRowY(int row) => 80f + row * 100f;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Zombie.GetValueOrDefault();
            return Zombie.HasValue;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Plant.GetValueOrDefault();
            return Plant.HasValue;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));

        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) =>
            DamageRequests.Add((source, target, damage));

        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) =>
            Explosions.Add(new ExplosionRequest(source.Handle, damage, radiusColumns, radiusRows, source.X, source.Y, source.Row));

        public void SunRequest(ActorInstance source, int value, float x, float y) =>
            Suns.Add(new SunRequest(source.Handle, value, x, y));

        public void ChompRequest(ActorInstance source, ActorTarget target) =>
            Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));

        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);

        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
