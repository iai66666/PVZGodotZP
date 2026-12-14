using System;
using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class ProjectileParticlesTests
{
    [Fact]
    public void ForwardPeaContactsZombieBodyAtZombieMinusFour()
    {
        const float zombieX = 500f;

        // Projectile::GetProjectileRect = [mX-15, mX+40]; Zombie::mZombieRect = [mX+36, mX+78].
        Assert.False(ProjectileCollision.OverlapsZombieBody(zombieX - 5f, zombieX, peaFamily: true));
        Assert.True(ProjectileCollision.OverlapsZombieBody(zombieX - 4f, zombieX, peaFamily: true));
        Assert.True(ProjectileCollision.OverlapsZombieBody(zombieX + 40f, zombieX, peaFamily: true));
        Assert.False(ProjectileCollision.OverlapsZombieBody(zombieX + 94f, zombieX, peaFamily: true));

        // Non-pea projectiles start at mX (no left overhang): contact is at mX+40 >= zX+36.
        Assert.False(ProjectileCollision.OverlapsZombieBody(zombieX - 5f, zombieX, peaFamily: false));
        Assert.True(ProjectileCollision.OverlapsZombieBody(zombieX - 4f, zombieX, peaFamily: false));
    }

    [Fact]
    public void TryFindHitRejectsOldSymmetricAirWallDistance()
    {
        var projectile = new ProjectileInstance
        {
            Definition = new ProjectileDefinition { Id = "PEA", Speed = 3.33f },
            X = 500f - 34f,
            Row = 2,
        };
        var target = new ProjectileTarget(7, 500f, 280f, 2, true);

        Assert.False(ProjectileMotion.TryFindHit(projectile, new[] { target }, out _));

        projectile.X = 500f - 4f;
        Assert.True(ProjectileMotion.TryFindHit(projectile, new[] { target }, out var hit));
        Assert.Equal(7, hit.Handle);
    }

    [Fact]
    public void TryFindHitChoosesLeftmostOverlappingZombie()
    {
        var projectile = new ProjectileInstance
        {
            Definition = new ProjectileDefinition { Id = "PEA" },
            X = 500f,
            Row = 2,
        };
        var targets = new[]
        {
            new ProjectileTarget(1, 600f, 0f, 2, true),
            new ProjectileTarget(2, 500f, 0f, 2, true),
            new ProjectileTarget(3, 490f, 0f, 2, true),
            new ProjectileTarget(4, 700f, 0f, 1, true),
        };

        Assert.True(ProjectileMotion.TryFindHit(projectile, targets, out var hit));
        Assert.Equal(3, hit.Handle);
    }

    [Fact]
    public void PeaSplatAttachesOnTheZombieBodyNotAtTheCulledPoint()
    {
        var kind = ProjectileHitParticles.KindFor("PEA");
        Assert.Equal(ProjectileSplatKind.Pea, kind);

        // Forward pea contact: pX = zX - 4, so Projectile::DoImpact aSplatPosX = zX - 7.
        var (x, y) = ProjectileHitParticles.ZombieAttachedPosition(kind, 496f, 250f, 500f, 240f);

        // aPosX = (496 - 3) + 52 - 500 = 45; aPosY = clamp(250 + 12 - 240, 20, 100) = 22.
        Assert.Equal(545f, x, 3);
        Assert.Equal(262f, y, 3);
    }

    [Fact]
    public void SnowPeaAndPuffUseTheirOriginalSplatOffsets()
    {
        Assert.Equal(ProjectileSplatKind.SnowPea, ProjectileHitParticles.KindFor("SNOW_PEA"));
        Assert.Equal(ProjectileSplatKind.Puff, ProjectileHitParticles.KindFor("PUFF"));

        var snow = ProjectileHitParticles.WorldPosition(ProjectileSplatKind.SnowPea, 300f, 200f);
        Assert.Equal(297f, snow.X, 3);
        Assert.Equal(212f, snow.Y, 3);

        var puff = ProjectileHitParticles.WorldPosition(ProjectileSplatKind.Puff, 300f, 200f);
        Assert.Equal(292f, puff.X, 3);
        Assert.Equal(212f, puff.Y, 3);
    }

    [Fact]
    public void PeaSplatSpawnsFlashPlusBitsAndExpiresInTwentyTicks()
    {
        var system = new ProjectileParticleSystem(seed: 12345u);
        system.Spawn(ProjectileSplatKind.Pea, 400f, 300f, 2);

        Assert.Equal(1, system.ActiveEffects);
        Assert.InRange(system.ActiveParticles, 7, 10);
        var first = system.RenderItems;
        Assert.InRange(first.Count, 7, 10);
        Assert.Contains(first, p => p.Texture == "PeaSplats.png" && Math.Abs(p.Alpha - 0.9f) < 0.001f);
        Assert.All(first.Where(p => p.Texture == "PeaParticles.png"), p => Assert.Equal(1f, p.Alpha, 3));

        for (var i = 0; i < 20; i++)
            system.Advance();

        Assert.Equal(0, system.ActiveEffects);
        Assert.Empty(system.RenderItems);
    }

    [Fact]
    public void PuffSplatHasOnlyBitsAndExpires()
    {
        var system = new ProjectileParticleSystem(seed: 999u);
        system.Spawn(ProjectileSplatKind.Puff, 150f, 150f, 0);

        Assert.All(system.RenderItems, p => Assert.Equal("PuffShroomPuff2.png", p.Texture));
        Assert.InRange(system.RenderItems.Count, 6, 9);

        for (var i = 0; i < 20; i++)
            system.Advance();
        Assert.Empty(system.RenderItems);
    }

    [Fact]
    public void ParticleSimulationIsDeterministicForTheSameSeed()
    {
        var a = new ProjectileParticleSystem(seed: 7u);
        var b = new ProjectileParticleSystem(seed: 7u);
        foreach (var system in new[] { a, b })
            system.Spawn(ProjectileSplatKind.Pea, 420f, 260f, 1);

        Assert.Equal(a.RenderItems.Count, b.RenderItems.Count);
        for (var i = 0; i < a.RenderItems.Count; i++)
        {
            Assert.Equal(a.RenderItems[i].X, b.RenderItems[i].X, 3);
            Assert.Equal(a.RenderItems[i].Y, b.RenderItems[i].Y, 3);
            Assert.Equal(a.RenderItems[i].CelX, b.RenderItems[i].CelX);
            Assert.Equal(a.RenderItems[i].Rotation, b.RenderItems[i].Rotation, 3);
        }
    }

    [Fact]
    public void ZombieAttachedParticlesFollowTheAnchor()
    {
        var system = new ProjectileParticleSystem(seed: 4u);
        system.Spawn(ProjectileSplatKind.Pea, 500f, 300f, 2, anchorHandle: 42, anchorX: 500f, anchorY: 300f);
        var before = system.RenderItems[0];

        system.FollowAnchors(handle => handle == 42 ? (510f, 303f) : null);
        var after = system.RenderItems[0];

        Assert.Equal(before.X + 10f, after.X, 3);
        Assert.Equal(before.Y + 3f, after.Y, 3);

        // A world-space splat (anchor 0) must not move when the zombie resolves.
        system.Spawn(ProjectileSplatKind.Pea, 200f, 200f, 2);
        var worldBefore = system.RenderItems.Last(p => p.Texture == "PeaSplats.png" && Math.Abs(p.X - 200f) < 1f);
        system.FollowAnchors(_ => (999f, 999f));
        var worldAfter = system.RenderItems.Last(p => p.Texture == "PeaSplats.png" && Math.Abs(p.X - 200f) < 1f);
        Assert.Equal(worldBefore.X, worldAfter.X, 3);
        Assert.Equal(worldBefore.Y, worldAfter.Y, 3);
    }
}
