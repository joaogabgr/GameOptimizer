using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Gera sempre uma recomendação (impacto ALTO) pro usuário ajustar manualmente
/// o painel de controle da GPU — NVIDIA Control Panel ou AMD Adrenalin.
/// Evitamos tocar nos blobs binários proprietários do driver: são versionados e
/// quebram entre releases. O ganho de latência/FPS é alto mas a ação é manual.
/// </summary>
public sealed class GpuDriverAdvisor : IRuleDetector
{
    public string RuleId => "gpu_panel_advisory";

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var advice = hardware.Gpu.Vendor switch
        {
            GpuVendor.Nvidia => BuildNvidiaAdvice(),
            GpuVendor.Amd => BuildAmdAdvice(),
            GpuVendor.Intel => "iGPU Intel: poucos tweaks disponíveis. Manter driver atualizado.",
            _ => "GPU não reconhecida — ignorando.",
        };

        if (hardware.Gpu.Vendor == GpuVendor.Unknown)
        {
            return Task.FromResult(new DiagnosticFinding(rule, DetectionState.NotApplicable, reason: advice));
        }

        return Task.FromResult(new DiagnosticFinding(
            rule, DetectionState.Recommended,
            currentValue: $"GPU {hardware.Gpu.Name}",
            desiredValue: advice,
            reason: "Ajuste manual — alto impacto em latência"));
    }

    private static string BuildNvidiaAdvice() =>
        "NVIDIA Control Panel → Manage 3D Settings: " +
        "Low Latency Mode=Ultra, Power Mgmt=Prefer Max Performance, VSync=Off, " +
        "Shader Cache=Unlimited, Max Frame Rate=refresh-3, Monitor Tech=G-SYNC Compatible.";

    private static string BuildAmdAdvice() =>
        "AMD Adrenalin: Anti-Lag clássico ON (NÃO Anti-Lag+ em CS2/Valorant), " +
        "Wait for Vertical Refresh=Always Off, Texture Filtering=Performance, " +
        "Radeon Boost e Chill=Off em competitivo.";
}
