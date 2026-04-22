using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Detecta propriedades avançadas de adaptadores de rede sob a classe GUID
/// <c>{4d36e972-e325-11ce-bfc1-08002be10318}</c>. Para cada subchave NNNN que representa
/// uma NIC física, checa keywords comuns:
///  - <c>*InterruptModeration</c>  (0 = off desejado em low-latency)
///  - <c>*FlowControl</c>          (mantém default)
///  - <c>PnPCapabilities</c>       (0x100 desabilita "Allow computer to turn off this device")
///  - <c>EnableGreenEthernet</c>   (0 desejado)
/// Recomenda se qualquer NIC física tem configuração sub-ótima.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NicAdvancedDetector : IRuleDetector
{
    public string RuleId => "nic_advanced_tweaks";

    internal const string ClassPath =
        @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

    private readonly IRegistryReader _reader;

    public NicAdvancedDetector(IRegistryReader reader) => _reader = reader;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var physicalGuids = GetPhysicalInterfaceGuids();
        var subKeys = _reader.GetSubKeyNames(RegistryHive.LocalMachine, ClassPath);
        var suboptimal = new List<string>();
        var checkedCount = 0;

        foreach (var sub in subKeys)
        {
            if (!IsNumericAdapterKey(sub))
            {
                continue;
            }

            var path = $@"{ClassPath}\{sub}";
            var instanceId = _reader.ReadString(RegistryHive.LocalMachine, path, "NetCfgInstanceId");
            if (string.IsNullOrEmpty(instanceId) || !physicalGuids.Contains(instanceId))
            {
                continue;
            }

            checkedCount++;
            var interruptMod = _reader.ReadDword(RegistryHive.LocalMachine, path, "*InterruptModeration");
            var pnpCaps = _reader.ReadDword(RegistryHive.LocalMachine, path, "PnPCapabilities");
            var greenEth = _reader.ReadDword(RegistryHive.LocalMachine, path, "EnableGreenEthernet");

            if (interruptMod == 1 || (pnpCaps ?? 0) != 0x100 || greenEth == 1)
            {
                var name = _reader.ReadString(RegistryHive.LocalMachine, path, "DriverDesc") ?? sub;
                suboptimal.Add(name);
            }
        }

        if (checkedCount == 0)
        {
            return Task.FromResult(new DiagnosticFinding(
                rule, DetectionState.NotApplicable,
                reason: "Nenhuma NIC física detectada"));
        }

        return Task.FromResult(suboptimal.Count > 0
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: string.Join(", ", suboptimal),
                desiredValue: "Interrupt Moderation off + Power Mgmt desabilitado")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: $"{checkedCount} NIC(s) física(s) configurada(s)"));
    }

    private static HashSet<string> GetPhysicalInterfaceGuids() =>
        NetworkInterface
            .GetAllNetworkInterfaces()
            .Where(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                         ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                         ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet ||
                         ni.NetworkInterfaceType == NetworkInterfaceType.FastEthernetT)
            .Select(ni => ni.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool IsNumericAdapterKey(string name)
        => name.Length == 4 && name.All(char.IsDigit);
}
