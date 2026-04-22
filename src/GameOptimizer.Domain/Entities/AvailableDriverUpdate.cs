using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Um driver disponível em alguma fonte (Windows Update, fabricante, etc.) que pode
/// ser candidato a substituir um <see cref="InstalledDriver"/>. <see cref="UpdateId"/>
/// é opaco e usado pela infra-estrutura para a instalação (ex: UpdateID da WUA COM).
/// </summary>
public sealed record AvailableDriverUpdate(
    string UpdateId,
    string HardwareId,
    string Title,
    string? NewVersion,
    DateTimeOffset? NewDate,
    string? Provider,
    DriverUpdateSource Source,
    long SizeBytes,
    bool IsWhql);
