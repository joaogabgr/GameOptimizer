using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Application.Telemetry;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

/// <summary>
/// ViewModel central da UX — coleta todos os sinais (regras + performance +
/// anticheats) e expõe um botão único "Otimizar Tudo" para o usuário casual.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class DiagnosticViewModel : ObservableObject
{
    private readonly IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport> _diagnose;
    private readonly IQueryHandler<TakePerformanceSnapshotQuery, PerformanceSnapshot> _perf;
    private readonly IQueryHandler<ListInformationalRulesQuery, IReadOnlySet<string>> _infoRules;
    private readonly ICommandHandler<ApplyAllRecommendedCommand, ApplyAllRecommendedResult> _applyAll;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isOptimizing;
    [ObservableProperty] private string _hardwareSummary = "Clique em Re-executar para iniciar...";
    [ObservableProperty] private string _antiCheatSummary = string.Empty;
    [ObservableProperty] private string _findingsSummary = string.Empty;
    [ObservableProperty] private int _recommendedCount;
    [ObservableProperty] private int _automatedRecommendedCount;
    [ObservableProperty] private int _manualActionCount;

    // Performance live card
    [ObservableProperty] private string _cpuText = "-";
    [ObservableProperty] private double _cpuPercent;
    [ObservableProperty] private bool _cpuCritical;
    [ObservableProperty] private string _memoryText = "-";
    [ObservableProperty] private double _memoryUsedPercent;
    [ObservableProperty] private bool _memoryCritical;
    [ObservableProperty] private string _diskText = "-";
    [ObservableProperty] private double _diskBusyPercent;
    [ObservableProperty] private bool _diskCritical;
    [ObservableProperty] private string _queueText = "-";

    public ObservableCollection<FindingRow> Findings { get; } = new();
    public ObservableCollection<FindingRow> ManualActions { get; } = new();

    public DiagnosticViewModel(
        IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport> diagnose,
        IQueryHandler<TakePerformanceSnapshotQuery, PerformanceSnapshot> perf,
        IQueryHandler<ListInformationalRulesQuery, IReadOnlySet<string>> infoRules,
        ICommandHandler<ApplyAllRecommendedCommand, ApplyAllRecommendedResult> applyAll,
        IDialogService dialogs)
    {
        _diagnose = diagnose;
        _perf = perf;
        _infoRules = infoRules;
        _applyAll = applyAll;
        _dialogs = dialogs;
    }

    /// <summary>Roda diagnóstico + snapshot de performance.</summary>
    [RelayCommand]
    private async Task RunAsync()
    {
        IsLoading = true;
        try
        {
            // Diagnóstico + perf + informational set em paralelo — ganha ~500ms.
            var diagTask = _diagnose.HandleAsync(new RunFullDiagnosticQuery());
            var perfTask = _perf.HandleAsync(new TakePerformanceSnapshotQuery());
            var infoTask = _infoRules.HandleAsync(new ListInformationalRulesQuery());

            var report = await diagTask;
            var informational = await infoTask;
            RenderHardware(report);
            RenderFindings(report, informational);

            var snap = await perfTask;
            RenderPerformance(snap);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Botão gigante "Otimizar Tudo" — aplica tudo que é safe recomendado.</summary>
    [RelayCommand]
    private async Task OptimizeAllAsync()
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário",
                "Para otimizar o sistema o app precisa ser reaberto como Administrador.\n\n" +
                "Feche e reabra pelo botão amarelo no topo da janela.");
            return;
        }

        if (AutomatedRecommendedCount == 0)
        {
            _dialogs.Info("Nada a otimizar", "Seu sistema já está configurado corretamente.");
            return;
        }

        if (!_dialogs.Confirm("Otimizar tudo?",
            $"Serão aplicadas {AutomatedRecommendedCount} otimização(ões) automáticas " +
            "(incluindo as marcadas como 'com ressalva').\n\n" +
            "Um ponto de restauração do Windows será criado antes de qualquer mudança.\n" +
            "Você pode reverter depois pela aba Histórico → Rollback última sessão.\n\n" +
            "Continuar?"))
        {
            return;
        }

        IsOptimizing = true;
        try
        {
            var result = await _applyAll.HandleAsync(new ApplyAllRecommendedCommand(
                IncludeModerate: true));

            var message = $"✅ Aplicadas: {result.Applied} de {result.TotalCandidates}";
            if (result.FailedRuleIds.Count > 0)
            {
                message += "\n\n⚠ Falhas:\n" + string.Join("\n", result.FailedRuleIds);
            }
            _dialogs.Info("Otimização concluída", message);

            // Re-diagnostica para atualizar a UI com o novo estado.
            await RunAsync();
        }
        finally
        {
            IsOptimizing = false;
        }
    }

    [RelayCommand]
    private async Task RefreshPerformanceAsync()
    {
        var snap = await _perf.HandleAsync(new TakePerformanceSnapshotQuery());
        RenderPerformance(snap);
    }

    private void RenderHardware(DiagnosticReport report)
    {
        var hw = report.Hardware;
        HardwareSummary =
            $"{hw.Cpu.Name}   •   {hw.Gpu.Name}   •   " +
            $"{hw.Memory.TotalBytes / 1_073_741_824.0:F1} GB RAM   •   " +
            $"Windows {hw.Windows.BuildNumber}";

        AntiCheatSummary = report.RunningAntiCheats.Count == 0
            ? "Nenhum anticheat ativo — todas as regras elegíveis"
            : "Anticheat(s) ativo(s): " + string.Join(", ", report.RunningAntiCheats);
    }

    private void RenderFindings(DiagnosticReport report, IReadOnlySet<string> informationalRuleIds)
    {
        Findings.Clear();
        ManualActions.Clear();
        foreach (var f in report.Findings.OrderByDescending(f => f.Rule.Impact))
        {
            Findings.Add(FindingRow.From(f));
        }

        var recs = report.Findings.Where(f => f.State == DetectionState.Recommended).ToList();
        var automated = recs.Where(f => !informationalRuleIds.Contains(f.Rule.Id)).ToList();
        var manual = recs.Where(f => informationalRuleIds.Contains(f.Rule.Id)).ToList();

        foreach (var f in manual.OrderByDescending(f => f.Rule.Impact))
        {
            ManualActions.Add(FindingRow.From(f));
        }

        RecommendedCount = recs.Count;
        AutomatedRecommendedCount = automated.Count;
        ManualActionCount = manual.Count;

        FindingsSummary = RecommendedCount == 0
            ? "✅ Sistema já está otimizado"
            : $"{AutomatedRecommendedCount} otimizações automáticas"
              + (manual.Count > 0 ? $" + {manual.Count} ação(ões) manual(is)" : string.Empty);
    }

    private void RenderPerformance(PerformanceSnapshot s)
    {
        CpuPercent = s.CpuPercent;
        CpuText = $"{s.CpuPercent:F0}%";
        CpuCritical = s.CpuBottleneck;

        var usedMb = s.TotalMemoryMB - s.AvailableMemoryMB;
        MemoryUsedPercent = s.TotalMemoryMB == 0 ? 0 : (double)usedMb / s.TotalMemoryMB * 100;
        MemoryText = $"{usedMb / 1024.0:F1} / {s.TotalMemoryMB / 1024.0:F1} GB";
        MemoryCritical = s.MemoryBottleneck;

        DiskBusyPercent = 100 - s.DiskIdlePercent;
        DiskText = $"{DiskBusyPercent:F0}% ocupado";
        DiskCritical = s.DiskBottleneck;

        QueueText = $"Fila scheduler: {s.ProcessorQueueLength} (limite: {s.LogicalThreads * 2})";
    }
}

public sealed class FindingRow
{
    public string RuleId { get; init; } = "";
    public string Name { get; init; } = "";
    public string State { get; init; } = "";
    public string Current { get; init; } = "";
    public string Desired { get; init; } = "";
    public string Reason { get; init; } = "";
    public string Impact { get; init; } = "";
    public string Risk { get; init; } = "";
    public string StateIcon { get; init; } = "";

    public static FindingRow From(DiagnosticFinding f) => new()
    {
        RuleId = f.Rule.Id,
        Name = f.Rule.Name,
        State = f.State.ToString(),
        Reason = f.Reason ?? string.Empty,
        StateIcon = f.State switch
        {
            DetectionState.Recommended => "⚠",
            DetectionState.Optimal => "✓",
            DetectionState.BlockedByAntiCheat => "🔒",
            DetectionState.NotApplicable => "—",
            _ => "?",
        },
        Current = f.CurrentValue ?? "-",
        Desired = f.DesiredValue ?? "-",
        Impact = f.Rule.Impact.ToString(),
        Risk = f.Rule.Risk.ToString(),
    };
}
