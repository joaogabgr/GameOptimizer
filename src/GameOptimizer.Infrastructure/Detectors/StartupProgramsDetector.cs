using System.Runtime.Versioning;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Detectors;

/// <summary>
/// Enumera programas de inicialização via chaves <c>Run</c> em HKCU e HKLM.
/// Limite heurístico: mais de 6 entradas dispara recomendação de limpeza.
/// Não aborda tarefas agendadas (Sprint 2).
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class StartupProgramsDetector : IRuleDetector
{
    public string RuleId => "cleanup_startup";

    private const int Threshold = 6;

    private readonly IRegistryReader _registry;

    public StartupProgramsDetector(IRegistryReader registry) => _registry = registry;

    public Task<DiagnosticFinding> InspectAsync(OptimizationRule rule, HardwareProfile hardware, CancellationToken ct = default)
    {
        var entries = new List<string>();
        entries.AddRange(Read(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run"));
        entries.AddRange(Read(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"));

        var finding = entries.Count > Threshold
            ? new DiagnosticFinding(rule, DetectionState.Recommended,
                currentValue: $"{entries.Count} programas ({string.Join(", ", entries.Take(5))}...)",
                desiredValue: $"<= {Threshold} entradas essenciais")
            : new DiagnosticFinding(rule, DetectionState.Optimal,
                currentValue: $"{entries.Count} programas");

        return Task.FromResult(finding);
    }

    private IEnumerable<string> Read(RegistryHive hive, string path)
    {
        if (!_registry.KeyExists(hive, path))
        {
            return Array.Empty<string>();
        }
        return _registry.GetValueNames(hive, path);
    }
}
