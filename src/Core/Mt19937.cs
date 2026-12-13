namespace PVZGodotZP.Core;

/// <summary>
/// MT19937 (32-bit Mersenne Twister) with the standard init_genrand seeding.
/// The original game uses a 624-word Mersenne Twister; the range-reduction used by
/// the original Rand(range) helper is NOT yet confirmed, so NextBelow is documented
/// as provisional and must not be treated as bit-compatible with the original.
/// </summary>
public sealed class Mt19937
{
    private const int N = 624;
    private const int M = 397;
    private const uint MatrixA = 0x9908B0DFu;
    private const uint UpperMask = 0x80000000u;
    private const uint LowerMask = 0x7FFFFFFFu;

    private readonly uint[] _state = new uint[N];
    private int _index = N;

    public Mt19937(uint seed)
    {
        Seed(seed);
    }

    public void Seed(uint seed)
    {
        _state[0] = seed;
        for (var i = 1; i < N; i++)
        {
            _state[i] = 1812433253u * (_state[i - 1] ^ (_state[i - 1] >> 30)) + (uint)i;
        }

        _index = N;
    }

    public uint NextUInt32()
    {
        if (_index >= N)
        {
            Twist();
        }

        var y = _state[_index++];
        y ^= y >> 11;
        y ^= (y << 7) & 0x9D2C5680u;
        y ^= (y << 15) & 0xEFC60000u;
        y ^= y >> 18;
        return y;
    }

    /// <summary>Uniform double in [0,1) using 53 random bits.</summary>
    public double NextDouble()
    {
        var a = NextUInt32() >> 5;
        var b = NextUInt32() >> 6;
        return (a * 67108864.0 + b) / 9007199254740992.0;
    }

    /// <summary>Provisional range reduction (modulo). Not verified against the original game.</summary>
    public int NextBelow(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        }

        return (int)(NextUInt32() % (uint)maxExclusive);
    }

    public int NextRange(int minInclusive, int maxExclusive) =>
        maxExclusive <= minInclusive
            ? throw new ArgumentOutOfRangeException(nameof(maxExclusive))
            : minInclusive + NextBelow(maxExclusive - minInclusive);

    /// <summary>Stable snapshot hash of the generator state, used by world state hashing.</summary>
    public ulong StateHash()
    {
        var h = 14695981039346656037UL;
        for (var i = 0; i < N; i++)
        {
            h = (h ^ _state[i]) * 1099511628211UL;
        }

        return (h ^ (uint)_index) * 1099511628211UL;
    }

    private void Twist()
    {
        for (var i = 0; i < N; i++)
        {
            var y = (_state[i] & UpperMask) | (_state[(i + 1) % N] & LowerMask);
            _state[i] = _state[(i + M) % N] ^ (y >> 1) ^ ((y & 1) != 0 ? MatrixA : 0u);
        }

        _index = 0;
    }
}
