using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class Mt19937Tests
{
    // Standard MT19937 reference vectors (init_genrand).
    [Fact]
    public void Seed5489_MatchesReferenceSequence()
    {
        var rng = new Mt19937(5489);
        var expected = new uint[] { 3499211612u, 581869302u, 3890346734u, 3586334585u, 545404204u };

        foreach (var value in expected)
        {
            Assert.Equal(value, rng.NextUInt32());
        }
    }

    [Fact]
    public void Seed1_MatchesReferenceSequence()
    {
        var rng = new Mt19937(1);
        var expected = new uint[] { 1791095845u, 4282876139u, 3093770124u, 4005303368u, 491263u };

        foreach (var value in expected)
        {
            Assert.Equal(value, rng.NextUInt32());
        }
    }

    // Original 1.0.0.1051 Rand helpers mask the tempered output to 31 bits.
    [Fact]
    public void Seed5489_MaskedOutput_MatchesOriginalRandMask()
    {
        var rng = new Mt19937(5489);
        var expected = new uint[] { 1351727964u, 581869302u, 1742863086u, 1438850937u, 545404204u };

        foreach (var value in expected)
        {
            Assert.Equal(value, rng.NextUInt31());
        }
    }

    [Fact]
    public void NextBelow_Is31BitModulo()
    {
        var rng = new Mt19937(5489);
        var expected = new[] { 964, 302, 86, 937, 204 };

        foreach (var value in expected)
        {
            Assert.Equal(value, rng.NextBelow(1000));
        }
    }

    [Fact]
    public void NextFloatRange_UsesOne31BitDraw()
    {
        var rng = new Mt19937(5489);

        Assert.Equal(1351727964u / 2147483647.0, rng.NextFloatRange(1.0), 12);
        Assert.InRange(rng.NextFloatRange(0.15), 0.0, 0.15);
    }

    [Fact]
    public void SameSeed_ProducesSameSequence()
    {
        var a = new Mt19937(123456);
        var b = new Mt19937(123456);

        for (var i = 0; i < 5000; i++)
        {
            Assert.Equal(a.NextUInt32(), b.NextUInt32());
        }
    }

    [Fact]
    public void NextDouble_IsInUnitInterval()
    {
        var rng = new Mt19937(7);
        for (var i = 0; i < 10_000; i++)
        {
            var value = rng.NextDouble();
            Assert.InRange(value, 0.0, 0.9999999999999999);
        }
    }

    [Fact]
    public void NextRange_RespectsBounds()
    {
        var rng = new Mt19937(42);
        for (var i = 0; i < 10_000; i++)
        {
            var value = rng.NextRange(425, 700);
            Assert.InRange(value, 425, 699);
        }
    }

    [Fact]
    public void NextBelow_RejectsNonPositiveRange()
    {
        var rng = new Mt19937(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextBelow(0));
    }

    [Fact]
    public void StateHash_ChangesAfterDraw()
    {
        var rng = new Mt19937(99);
        var before = rng.StateHash();
        rng.NextUInt32();

        Assert.NotEqual(before, rng.StateHash());
    }
}
