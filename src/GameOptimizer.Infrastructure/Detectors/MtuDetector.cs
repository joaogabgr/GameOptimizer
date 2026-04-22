using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Detecção rápida (sub-ms) de MTU: enumera interfaces físicas ativas e lê
/// <see cref="IPv4InterfaceProperties.Mtu"/>. Não executa probing por ping —
/// isso só ocorre quando a regra é aplicada (<c>MtuApplier</c>).
///
/// <para>Heurística: se a interface tiver MTU == 1500 (default Windows), marca
/// como "inspecionar" porque uma análise ICMP pode descobrir se o ISP/VPN
/// fragmenta pacotes maiores que 1492.</para>
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class MtuDetector : IRuleDetector
{
    public string RuleId => "mtu_optimization";

    private const int WindowsDefault = 1500;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var interfaces = SafeActiveInterfaces();
        if (interfaces.Count == 0)
        {
            return Task.FromResult(new DiagnosticFinding(rule, DetectionState.NotApplicable,
                reason: "Nenhuma interface de rede ativa"));
        }

        var summary = string.Join(", ", interfaces.Select(i => $"{Shorten(i.Name)}={i.Mtu}"));

        // Se alguma interface tem MTU menor que o default (provável PPPoE/VPN), já sabemos que está "ajustada".
        // Se TODAS estão em 1500, pode valer um probing ICMP real — marca como Recommended.
        var allDefault = interfaces.All(i => i.Mtu == WindowsDefault);
        if (allDefault)
        {
            return Task.FromResult(new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: summary,
                desiredValue: "probing ICMP para descobrir MTU real do caminho",
                reason: "todas as interfaces estão na MTU default (1500) — vale checar se o ISP/VPN fragmenta"));
        }

        return Task.FromResult(new DiagnosticFinding(rule, DetectionState.Optimal,
            currentValue: summary));
    }

    private static List<(string Name, int Mtu)> SafeActiveInterfaces()
    {
        var list = new List<(string Name, int Mtu)>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up)
            {
                continue;
            }
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }
            try
            {
                var props = nic.GetIPProperties().GetIPv4Properties();
                if (props is null)
                {
                    continue;
                }
                list.Add((nic.Name, props.Mtu));
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // alguns adaptadores virtuais recusam GetIPv4Properties
            }
        }
        return list;
    }

    private static string Shorten(string name) => name.Length <= 24 ? name : name[..24] + "…";
}
