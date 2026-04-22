namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Criação de pontos de restauração do Windows antes de mutações.
/// </summary>
public interface ISystemRestoreService
{
    /// <summary>
    /// Cria um ponto de restauração. Retorna a sequência (se disponível) ou null se falhar.
    /// </summary>
    Task<string?> CreateRestorePointAsync(string description, CancellationToken ct = default);
}
