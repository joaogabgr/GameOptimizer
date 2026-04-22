using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.History;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly IQueryHandler<ListHistoryQuery, IReadOnlyList<RuleExecution>> _list;
    private readonly ICommandHandler<RollbackSessionCommand, RollbackSessionResult> _rollback;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _statusMessage = string.Empty;

    public ObservableCollection<HistoryRow> Items { get; } = new();

    public HistoryViewModel(
        IQueryHandler<ListHistoryQuery, IReadOnlyList<RuleExecution>> list,
        ICommandHandler<RollbackSessionCommand, RollbackSessionResult> rollback,
        IDialogService dialogs)
    {
        _list = list;
        _rollback = rollback;
        _dialogs = dialogs;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Items.Clear();
        var history = await _list.HandleAsync(new ListHistoryQuery(100));
        foreach (var h in history)
        {
            Items.Add(HistoryRow.From(h));
        }
        StatusMessage = $"{Items.Count} execução(ões) no histórico.";
    }

    [RelayCommand]
    private async Task RollbackLastSessionAsync()
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário", "Reabra o app como administrador.");
            return;
        }
        if (!_dialogs.Confirm("Rollback de sessão",
            "Isso vai reverter TODAS as aplicações bem-sucedidas da sessão mais recente. Continuar?"))
        {
            return;
        }
        var result = await _rollback.HandleAsync(new RollbackSessionCommand(null));
        StatusMessage = result.Success
            ? $"OK — {result.RevertedCount} regra(s) revertidas da sessão {result.SessionId}."
            : $"Falha parcial/total: {result.ErrorMessage}";
        await LoadAsync();
    }
}

public sealed class HistoryRow
{
    public string When { get; init; } = "";
    public string RuleId { get; init; } = "";
    public string Status { get; init; } = "";
    public string Revert { get; init; } = "";

    public static HistoryRow From(RuleExecution e) => new()
    {
        When = e.ExecutedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss"),
        RuleId = e.RuleId,
        Status = e.Success ? "OK" : "FALHA",
        Revert = e.WasRevert ? "sim" : "não",
    };
}
