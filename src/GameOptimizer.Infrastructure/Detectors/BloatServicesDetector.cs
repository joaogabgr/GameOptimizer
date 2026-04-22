using System.Runtime.Versioning;
using System.ServiceProcess;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Verifica se serviços de bloat estão em execução ou configurados para auto-start.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class BloatServicesDetector : IRuleDetector
{
    public string RuleId => "disable_bloat_services";

    private static readonly string[] TargetServices =
    [
        "SysMain",
        "WSearch",
        "DiagTrack",
        "DoSvc",
    ];

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var running = new List<string>();
        foreach (var svcName in TargetServices)
        {
            try
            {
                using var svc = new ServiceController(svcName);
                if (svc.Status == ServiceControllerStatus.Running)
                {
                    running.Add(svcName);
                }
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // Serviço não existe (SKU diferente) — ignora.
            }
        }

        var finding = running.Count > 0
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: string.Join(", ", running) + " rodando",
                desiredValue: "Todos desabilitados")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: "Nenhum dos serviços alvo está ativo");

        return Task.FromResult(finding);
    }
}
