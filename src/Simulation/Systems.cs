namespace PVZGodotZP.Simulation;

public interface ISimSystem
{
    void Update(World world);
}

/// <summary>
/// Runs registered systems in the fixed 1.0.0.1051 order. Missing systems are legal no-ops,
/// which lets the vertical slice grow one system at a time without changing the order contract.
/// </summary>
public sealed class SimulationPipeline
{
    private readonly ISimSystem?[] _systems = new ISimSystem?[Core.SimSystemOrder.Count];

    public void Set(Core.SimSystemId id, ISimSystem system)
    {
        _systems[(int)id] = system;
    }

    public ISimSystem? Get(Core.SimSystemId id) => _systems[(int)id];

    public void Run(World world)
    {
        foreach (var id in Core.SimSystemOrder.Fixed)
        {
            _systems[(int)id]?.Update(world);
        }
    }
}

public sealed class NoOpSystem : ISimSystem
{
    public static readonly NoOpSystem Instance = new();

    private NoOpSystem()
    {
    }

    public void Update(World world)
    {
    }
}

/// <summary>Minimal card cooldown tick-down. Full seed-packet behavior lands with the 1-1 slice.</summary>
public sealed class CardCooldownSystem : ISimSystem
{
    public static readonly CardCooldownSystem Instance = new();

    private CardCooldownSystem()
    {
    }

    public void Update(World world)
    {
        for (var i = 0; i < world.Cards.Length; i++)
        {
            ref var card = ref world.Cards[i];
            if (card.Active && card.CooldownTicks > 0)
            {
                card.CooldownTicks--;
            }
        }
    }
}
