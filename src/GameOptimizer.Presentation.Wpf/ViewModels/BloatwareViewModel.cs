using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Bloatware;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

[SupportedOSPlatform("windows")]
public sealed partial class BloatwareViewModel : ObservableObject
{
    private readonly IQueryHandler<ListBloatwareQuery, IReadOnlyList<BloatwarePackage>> _list;
    private readonly ICommandHandler<RemoveBloatwareCommand, RemoveBloatwareResult> _remove;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private int _installedCount;
    [ObservableProperty] private int _selectedCount;

    public ObservableCollection<BloatwareRow> Items { get; } = new();

    public BloatwareViewModel(
        IQueryHandler<ListBloatwareQuery, IReadOnlyList<BloatwarePackage>> list,
        ICommandHandler<RemoveBloatwareCommand, RemoveBloatwareResult> remove,
        IDialogService dialogs)
    {
        _list = list;
        _remove = remove;
        _dialogs = dialogs;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        try
        {
            Items.Clear();
            var list = await _list.HandleAsync(new ListBloatwareQuery());
            foreach (var p in list.OrderByDescending(p => p.IsInstalled).ThenBy(p => p.Category))
            {
                var row = new BloatwareRow(p) { IsSelected = p.IsInstalled };
                row.PropertyChanged += (_, __) => RecalculateSelected();
                Items.Add(row);
            }
            InstalledCount = list.Count(p => p.IsInstalled);
            StatusMessage = InstalledCount == 0
                ? "✅ Nenhum bloatware conhecido detectado."
                : $"{InstalledCount} pacote(s) bloatware instalado(s).";
            RecalculateSelected();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RemoveSelectedAsync()
    {
        if (!AdminChecker.IsRunningAsAdmin())
        {
            _dialogs.Error("Administrador necessário",
                "Remoção de bloatware exige privilégios de Administrador.");
            return;
        }

        var selected = Items.Where(i => i.IsSelected && i.IsInstalled).ToList();
        if (selected.Count == 0)
        {
            _dialogs.Info("Nada selecionado", "Marque os pacotes que deseja remover.");
            return;
        }

        if (!_dialogs.Confirm($"Remover {selected.Count} pacote(s)?",
            "Os pacotes selecionados serão desinstalados de todos os usuários e removidos da\n" +
            "imagem de provisionamento (não voltarão em atualizações do Windows).\n\n" +
            "Esta operação não é totalmente reversível (precisa reinstalar pelo Store).\n\n" +
            "Continuar?"))
        {
            return;
        }

        IsBusy = true;
        var removed = 0;
        var failed = new List<string>();
        try
        {
            foreach (var item in selected)
            {
                var result = await _remove.HandleAsync(new RemoveBloatwareCommand(item.Id));
                if (result.Success)
                {
                    removed++;
                }
                else
                {
                    failed.Add($"{item.Name}: {result.ErrorMessage}");
                }
            }
            var msg = $"✅ Removidos: {removed} de {selected.Count}";
            if (failed.Count > 0)
            {
                msg += "\n\n⚠ Falhas:\n" + string.Join("\n", failed);
            }
            _dialogs.Info("Remoção concluída", msg);
            await LoadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void SelectAll() => SetAllSelected(true);

    [RelayCommand]
    private void SelectNone() => SetAllSelected(false);

    private void SetAllSelected(bool value)
    {
        foreach (var row in Items.Where(i => i.IsInstalled))
        {
            row.IsSelected = value;
        }
    }

    private void RecalculateSelected()
        => SelectedCount = Items.Count(i => i.IsSelected && i.IsInstalled);
}

public sealed partial class BloatwareRow : ObservableObject
{
    public string Id { get; }
    public string Name { get; }
    public string Category { get; }
    public bool IsInstalled { get; }
    public bool IsProvisioned { get; }
    public string StatusText { get; }

    [ObservableProperty] private bool _isSelected;

    public BloatwareRow(BloatwarePackage p)
    {
        Id = p.Id;
        Name = p.DisplayName;
        Category = p.Category;
        IsInstalled = p.IsInstalled;
        IsProvisioned = p.IsProvisioned;
        StatusText = p.IsInstalled
            ? (p.IsProvisioned ? "instalado + provisionado" : "instalado")
            : (p.IsProvisioned ? "provisionado apenas" : "ausente");
    }
}
