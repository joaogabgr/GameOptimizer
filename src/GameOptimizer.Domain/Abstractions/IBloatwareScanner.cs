using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

public interface IBloatwareScanner
{
    /// <summary>Lista todos os pacotes candidatos conhecidos com flags de instalação.</summary>
    Task<IReadOnlyList<BloatwarePackage>> ScanAsync(CancellationToken ct = default);

    /// <summary>Remove um pacote pelo Id do catálogo (AllUsers + Provisioned).</summary>
    Task<bool> RemoveAsync(string packageId, CancellationToken ct = default);
}
