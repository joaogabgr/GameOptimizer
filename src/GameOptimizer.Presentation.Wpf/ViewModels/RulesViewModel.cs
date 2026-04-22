using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public sealed partial class RulesViewModel : ObservableObject
{
    private readonly IRuleRepository _repo;
    private readonly ICommandHandler<ApplyRuleCommand, ApplyRuleResult> _apply;
    private readonly ICommandHandler<RevertRuleCommand, RevertRuleResult> _revert;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<RuleRow> Rules { get; } = new();

    public RulesViewModel(
        IRuleRepository repo,
        ICommandHandler<ApplyRuleCommand, ApplyRuleResult> apply,
        ICommandHandler<RevertRuleCommand, RevertRuleResult> revert,
        IDialogService dialogs)
    {
        _repo = repo;
        _apply = apply;
        _revert = revert;
        _dialogs = dialogs;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        Rules.Clear();
        var list = await _repo.GetAllAsync();
        foreach (var r in list.OrderByDescending(r => r.Impact))
        {
            Rules.Add(RuleRow.From(r));
        }
    }

    [RelayCommand]
    private async Task ApplyAsync(RuleRow? row)
    {
        if (row is null)
        {
            return;
        }
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário", "Reabra o app como administrador.");
            return;
        }
        if (!_dialogs.Confirm($"Aplicar {row.Name}?",
            $"Impacto: {row.Impact}\nRisco: {row.Risk}\n\n" +
            "Um ponto de restauração do Windows será criado antes da aplicação.\nContinuar?"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _apply.HandleAsync(new ApplyRuleCommand(row.Id));
            StatusMessage = result.Success
                ? $"OK — {row.Name} aplicada."
                : $"Falha — {result.ErrorMessage}";
            if (!result.Success)
            {
                _dialogs.Error("Falha ao aplicar", result.ErrorMessage ?? "Erro desconhecido");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RevertAsync(RuleRow? row)
    {
        if (row is null)
        {
            return;
        }
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário", "Reabra o app como administrador.");
            return;
        }
        if (!_dialogs.Confirm($"Reverter {row.Name}?", "A última aplicação desta regra será revertida."))
        {
            return;
        }
        IsBusy = true;
        try
        {
            var result = await _revert.HandleAsync(new RevertRuleCommand(row.Id));
            StatusMessage = result.Success ? $"OK — {row.Name} revertida." : $"Falha — {result.ErrorMessage}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed class RuleRow
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Impact { get; init; } = "";
    public string Risk { get; init; } = "";
    public string RequiresReboot { get; init; } = "";

    public static RuleRow From(OptimizationRule r) => new()
    {
        Id = r.Id,
        Name = r.Name,
        Category = r.Category.ToString(),
        Impact = r.Impact.ToString(),
        Risk = r.Risk.ToString(),
        RequiresReboot = r.RequiresReboot ? "sim" : "não",
    };
}
