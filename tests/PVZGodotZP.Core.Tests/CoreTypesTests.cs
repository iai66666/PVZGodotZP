using PVZGodotZP.Core;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class EntityPoolTests
{
    private sealed class Dummy
    {
        public EntityId Id { get; init; }
    }

    [Fact]
    public void Allocate_UsesAscendingSlots()
    {
        var pool = new EntityPool<Dummy>(EntityKind.Plant);

        var a = pool.Allocate(id => new Dummy { Id = id });
        var b = pool.Allocate(id => new Dummy { Id = id });

        Assert.Equal(0, a.Slot);
        Assert.Equal(1, b.Slot);
        Assert.Equal(2, pool.Count);
    }

    [Fact]
    public void FreeThenAllocate_BumpsGenerationAndInvalidatesOldHandle()
    {
        var pool = new EntityPool<Dummy>(EntityKind.Plant);
        var first = pool.Allocate(id => new Dummy { Id = id });

        Assert.True(pool.Free(first));
        var second = pool.Allocate(id => new Dummy { Id = id });

        Assert.Equal(first.Slot, second.Slot);
        Assert.Equal(first.Generation + 1, second.Generation);
        Assert.False(pool.TryGet(first, out _));
        Assert.True(pool.TryGet(second, out _));
    }

    [Fact]
    public void Active_IsOrderedBySlot()
    {
        var pool = new EntityPool<Dummy>(EntityKind.Plant);
        var a = pool.Allocate(id => new Dummy { Id = id });
        var b = pool.Allocate(id => new Dummy { Id = id });
        pool.Free(a);
        var c = pool.Allocate(id => new Dummy { Id = id });

        var slots = pool.Active().Select(pair => pair.Id.Slot).ToArray();

        Assert.Equal(new[] { 0, 1 }, slots);
        Assert.Equal(0, c.Slot);
        Assert.Equal(1, b.Slot);
    }

    [Fact]
    public void WrongKind_IsRejected()
    {
        var pool = new EntityPool<Dummy>(EntityKind.Plant);
        var id = pool.Allocate(x => new Dummy { Id = x });
        var wrongKind = new EntityId(EntityKind.Zombie, id.Slot, id.Generation);

        Assert.False(pool.TryGet(wrongKind, out _));
    }
}

public class EventQueueTests
{
    [Fact]
    public void Events_AreFifo()
    {
        var queue = new EventQueue();
        queue.Enqueue(new SimEvent(1, default, 10));
        queue.Enqueue(new SimEvent(2, default, 20));

        Assert.True(queue.TryDequeue(out var first));
        Assert.Equal(1, first.Type);
        Assert.Equal(10, first.A);
        Assert.Equal(1, queue.Count);
    }

    [Fact]
    public void Drain_ReturnsAllAndClears()
    {
        var queue = new EventQueue();
        queue.Enqueue(new SimEvent(1, default));
        queue.Enqueue(new SimEvent(2, default));

        var drained = queue.Drain();

        Assert.Equal(2, drained.Length);
        Assert.Equal(0, queue.Count);
    }
}

public class EntityIdTests
{
    [Fact]
    public void Default_IsInvalid() => Assert.False(default(EntityId).IsValid);

    [Fact]
    public void Ordering_IsKindThenSlotThenGeneration()
    {
        var plantSlot1 = new EntityId(EntityKind.Plant, 1, 1);
        var zombieSlot0 = new EntityId(EntityKind.Zombie, 0, 1);

        Assert.True(plantSlot1 < zombieSlot0);
        Assert.True(new EntityId(EntityKind.Plant, 0, 1) < plantSlot1);
    }
}
