using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Inspeciona cada interface de rede ativa (via NetworkInterface), localiza a chave
/// correspondente em HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{GUID}
/// e checa TcpAckFrequency + TCPNoDelay. Recomenda se pelo menos uma interface ativa
/// ainda tem Nagle habilitado.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NagleDetector : IRuleDetector
{
    public string RuleId => "disable_nagle";

    private readonly IRegistryReader _registry;

    public NagleDetector(IRegistryReader registry) => _registry = registry;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        const string basePath = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        var activeGuids = NetworkInterface
            .GetAllNetworkInterfaces()
            .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                         ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(ni => ni.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var interfaceNames = _registry.GetSubKeyNames(RegistryHive.LocalMachine, basePath);
        var nagleOnAny = false;
        var checkedCount = 0;

        foreach (var ifaceGuid in interfaceNames)
        {
            if (!activeGuids.Contains(ifaceGuid))
            {
                continue;
            }

            checkedCount++;
            var ackFrequency = _registry.ReadDword(RegistryHive.LocalMachine, $@"{basePath}\{ifaceGuid}", "TcpAckFrequency") ?? 2;
            var tcpNoDelay = _registry.ReadDword(RegistryHive.LocalMachine, $@"{basePath}\{ifaceGuid}", "TCPNoDelay") ?? 0;

            if (ackFrequency != 1 || tcpNoDelay != 1)
            {
                nagleOnAny = true;
            }
        }

        if (checkedCount == 0)
        {
            return Task.FromResult(new DiagnosticFinding(
                rule, DetectionState.NotApplicable,
                reason: "Nenhuma interface de rede ativa encontrada"));
        }

        var finding = nagleOnAny
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: "Nagle ativo em 1+ interfaces",
                desiredValue: "TcpAckFrequency=1 e TCPNoDelay=1")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: "Nagle já desabilitado em interfaces ativas");

        return Task.FromResult(finding);
    }
}
