using System.Management;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Infrastructure.SystemRestore;

/// <summary>
/// Cria pontos de restauração via WMI SystemRestore.CreateRestorePoint.
/// Requer que System Restore esteja habilitado na unidade do sistema.
/// Requer privilégios de administrador.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiSystemRestoreService : ISystemRestoreService
{
    private const int BeginSystemChange = 100;
    private const int ModifySettings = 12;

    private readonly ILogger<WmiSystemRestoreService> _logger;

    public WmiSystemRestoreService(ILogger<WmiSystemRestoreService> logger) => _logger = logger;

    public Task<string?> CreateRestorePointAsync(string description, CancellationToken ct = default)
    {
        try
        {
            var path = new ManagementPath
            {
                Server = ".",
                NamespacePath = @"\\.\root\default",
                RelativePath = "SystemRestore",
            };
            using var cls = new ManagementClass(path, new ObjectGetOptions());
            var inParams = cls.GetMethodParameters("CreateRestorePoint");
            inParams["Description"] = description;
            inParams["RestorePointType"] = ModifySettings;
            inParams["EventType"] = BeginSystemChange;

            var outParams = cls.InvokeMethod("CreateRestorePoint", inParams, null);
            var rc = Convert.ToInt32(outParams?["ReturnValue"] ?? -1);
            if (rc == 0)
            {
                _logger.LogInformation("Ponto de restauração criado: {Desc}", description);
                return Task.FromResult<string?>(description);
            }

            _logger.LogWarning("CreateRestorePoint retornou {Rc}", rc);
            return Task.FromResult<string?>(null);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogError(ex, "Falha ao criar ponto de restauração");
            return Task.FromResult<string?>(null);
        }
    }
}
