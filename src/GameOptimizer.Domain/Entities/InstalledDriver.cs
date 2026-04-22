using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Domain.Entities;

/// <summary>
/// Um driver atualmente carregado no sistema, conforme enumerado via
/// Win32_PnPSignedDriver. <see cref="HardwareId"/> é a chave de correlação
/// contra fontes externas de atualização (Windows Update, vendor, etc.).
/// </summary>
public sealed record InstalledDriver(
    string DeviceId,
    string DeviceName,
    DriverCategory Category,
    string? HardwareId,
    string? Version,
    DateTimeOffset? DriverDate,
    string? Provider,
    string? InfName,
    bool IsSigned,
    string? ClassGuid);
