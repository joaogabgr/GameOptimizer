using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Domain.Abstractions;

public interface IDriverUpdateSource
{
    /// <summary>Nome curto da fonte (ex: "WindowsUpdate") para telemetria/UI.</summary>
    string Name { get; }

    /// <summary>Consulta updates candidatos para os drivers já instalados.</summary>
    Task<IReadOnlyList<AvailableDriverUpdate>> CheckAsync(
        IReadOnlyList<InstalledDriver> installed,
        CancellationToken ct = default);
}
