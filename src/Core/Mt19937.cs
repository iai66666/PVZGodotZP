namespace PVZGodotZP.Core;

/// <summary>
/// MT19937 (32-bit Mersenne Twister) with the standard init_genrand seeding.
/// The original 1.0.0.1051 Rand helpers consume the tempered output with a 31-bit mask:
///   Rand(n)       = (output &amp; 0x7fffffff) % n
///   RandFloat(r)  = (output &amp; 0x7fffffff) / 2147483647.0 * r
/// (verified against the wave-re Ghidra data and its replay test vectors). <see cref="NextUInt32"/>
/// keeps the standard 32-bit sequence for reference-vector tests; gameplay helpers use the
/// masked <see cref="NextUInt31"/> path.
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
    /// <summary>v1.1.6 V116-saves: total 32-bit draws (diagnostic + pause RNG journal).</summary>
    public long DrawCount { get; private set; }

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
        DrawCount++;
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

    /// <summary>Tempered output masked to 31 bits, matching the original game's Rand helpers.</summary>
    public uint NextUInt31() => NextUInt32() & 0x7FFFFFFFu;

    /// <summary>v1.1.6 V116-saves: discard exactly n draws to replay RNG draws that happened
    /// during a real-time pause (storm state machine), without changing any other state.</summary>
    public void Skip(int count)
    {
        for (var i = 0; i < count; i++) _ = NextUInt32();
    }

    /// <summary>Uniform double in [0,1) using 53 random bits. Note: the original uses
    /// <see cref="NextFloatRange"/> (one 31-bit draw); this helper is kept for non-gameplay code.</summary>
    public double NextDouble()
    {
        var a = NextUInt32() >> 5;
        var b = NextUInt32() >> 6;
        return (a * 67108864.0 + b) / 9007199254740992.0;
    }

    /// <summary>Original integer Rand(n): one 31-bit masked draw modulo <paramref name="maxExclusive"/>.</summary>
    public int NextBelow(int maxExclusive)
    {
        if (maxExclusive <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxExclusive));
        }

        return (int)(NextUInt31() % (uint)maxExclusive);
    }

    /// <summary>Original RandFloat(range): one 31-bit masked draw scaled to [0, range].
    /// The upper bound is inclusive because the original divides by 2147483647.0.</summary>
    public double NextFloatRange(double range)
    {
        if (range < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(range));
        }

        return NextUInt31() / 2147483647.0 * range;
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

    /// <summary>Snapshot copy of the generator state (used by reference oracles/probes to
    /// replay the exact next draw without advancing the live board stream).</summary>
    public Mt19937 Clone()
    {
        var copy = new Mt19937(0);
        Array.Copy(_state, copy._state, N);
        copy._index = _index;
        return copy;
    }

    /// <summary>v1.1.6 V116-saves: snapshot the generator state (624 state words + current
    /// index) so resume can restore the exact stream after wall-clock presentation draws
    /// (storm/rain chooser or pause ticks) that are not part of the action journal.</summary>
    public uint[] ExportState()
    {
        var state = new uint[N];
        Array.Copy(_state, state, N);
        return state;
    }

    public int StateIndex => _index;

    /// <summary>Restore a state exported by <see cref="ExportState"/>. Returns false for a
    /// malformed state (wrong length or index outside 0..N) without mutating the generator.</summary>
    public bool TryRestoreState(uint[]? state, int index)
    {
        if (state == null || state.Length != N || index < 0 || index > N)
            return false;
        Array.Copy(state, _state, N);
        _index = index;
        return true;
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
