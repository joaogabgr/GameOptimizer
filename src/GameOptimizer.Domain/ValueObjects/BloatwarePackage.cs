namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Pacote UWP/MSIX candidato a remoção do Windows.
/// </summary>
public sealed record BloatwarePackage(
    string Id,
    string Pattern,
    string DisplayName,
    string Category,
    bool IsInstalled,
    bool IsProvisioned);
