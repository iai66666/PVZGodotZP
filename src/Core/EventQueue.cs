namespace PVZGodotZP.Core;

/// <summary>A single presentation-facing simulation event. Consumed in FIFO order per tick.</summary>
public readonly struct SimEvent
{
    public SimEvent(int type, EntityId source, int a = 0, int b = 0, int c = 0)
    {
        Type = type;
        Source = source;
        A = a;
        B = b;
        C = c;
    }

    public int Type { get; }
    public EntityId Source { get; }
    public int A { get; }
    public int B { get; }
    public int C { get; }
}

public sealed class EventQueue
{
    private readonly Queue<SimEvent> _queue = new();

    public int Count => _queue.Count;

    public void Enqueue(in SimEvent evt) => _queue.Enqueue(evt);

    public bool TryDequeue(out SimEvent evt) => _queue.TryDequeue(out evt);

    public void Clear() => _queue.Clear();

    public SimEvent[] Drain()
    {
        var result = _queue.ToArray();
        _queue.Clear();
        return result;
    }
}
