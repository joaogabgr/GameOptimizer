namespace GameOptimizer.Infrastructure.Persistence;

/// <summary>
/// Mantém um <see cref="Guid"/> por execução do app (uma run = uma session).
/// Usado para agrupar execuções que devem ser revertidas juntas.
/// </summary>
public class SessionContext
{
    public Guid SessionId { get; protected set; } = Guid.NewGuid();
}
