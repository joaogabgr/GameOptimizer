using System.Collections.ObjectModel;
using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Games;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Presentation.Wpf.Services;

namespace GameOptimizer.Presentation.Wpf.ViewModels;

/// <summary>
/// VM da aba Jogos. Reutiliza o backend existente (DetectGamesQuery +
/// GetGameTweaksQuery + ApplyGameTweaksCommand + RevertGameTweaksCommand)
/// que já cuida de snapshot/revert via IRuleExecutionRepository.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class GamesViewModel : ObservableObject
{
    private readonly IQueryHandler<DetectGamesQuery, IReadOnlyList<DetectedGameEntry>> _detect;
    private readonly IQueryHandler<GetGameTweaksQuery, GameTweaksResult> _getTweaks;
    private readonly ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult> _apply;
    private readonly ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult> _revert;
    private readonly IDialogService _dialogs;

    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private int _detectedCount;
    [ObservableProperty] private int _readOnlyCount;

    public ObservableCollection<DetectedGameRow> Items { get; } = new();

    public GamesViewModel(
        IQueryHandler<DetectGamesQuery, IReadOnlyList<DetectedGameEntry>> detect,
        IQueryHandler<GetGameTweaksQuery, GameTweaksResult> getTweaks,
        ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult> apply,
        ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult> revert,
        IDialogService dialogs)
    {
        _detect = detect;
        _getTweaks = getTweaks;
        _apply = apply;
        _revert = revert;
        _dialogs = dialogs;
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        IsBusy = true;
        try
        {
            Items.Clear();
            StatusMessage = "Procurando jogos instalados...";
            var detected = await _detect.HandleAsync(new DetectGamesQuery());

            foreach (var entry in detected.OrderBy(e => e.Game.DisplayName))
            {
                var row = new DetectedGameRow(entry, _getTweaks, _apply, _revert, _dialogs);
                Items.Add(row);
                await row.LoadTweaksAsync();
            }

            DetectedCount = detected.Count;
            ReadOnlyCount = detected.Count(e => e.IsReadOnly);
            StatusMessage = detected.Count == 0
                ? "Nenhum jogo conhecido detectado (CS2, Fortnite, Apex, Valorant)."
                : $"{DetectedCount} jogo(s) detectado(s)" +
                  (ReadOnlyCount > 0 ? $" · {ReadOnlyCount} read-only (anti-cheat)" : string.Empty);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            StatusMessage = $"❌ Falha: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed partial class DetectedGameRow : ObservableObject
{
    private readonly DetectedGameEntry _entry;
    private readonly IQueryHandler<GetGameTweaksQuery, GameTweaksResult> _getTweaks;
    private readonly ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult> _apply;
    private readonly ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult> _revert;
    private readonly IDialogService _dialogs;

    public string ProfileId => _entry.ProfileId;
    public string DisplayName => _entry.Game.DisplayName;
    public string Vendor => _entry.Game.Vendor.ToString();
    public string InstallPath => _entry.Game.InstallPath ?? "?";
    public bool IsReadOnly => _entry.IsReadOnly;
    public string ReadOnlyReason => IsReadOnly
        ? "Anti-cheat bloqueia tweaks automáticos"
        : string.Empty;

    [ObservableProperty] private string _tweakSummary = "Carregando...";
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<GameTweakRow> Tweaks { get; } = new();

    public DetectedGameRow(
        DetectedGameEntry entry,
        IQueryHandler<GetGameTweaksQuery, GameTweaksResult> getTweaks,
        ICommandHandler<ApplyGameTweaksCommand, ApplyGameTweaksResult> apply,
        ICommandHandler<RevertGameTweaksCommand, ApplyGameTweaksResult> revert,
        IDialogService dialogs)
    {
        _entry = entry;
        _getTweaks = getTweaks;
        _apply = apply;
        _revert = revert;
        _dialogs = dialogs;
    }

    public async Task LoadTweaksAsync()
    {
        if (IsReadOnly)
        {
            TweakSummary = "Tweaks não aplicáveis (anti-cheat ativo)";
            return;
        }

        try
        {
            var result = await _getTweaks.HandleAsync(new GetGameTweaksQuery(ProfileId));
            Tweaks.Clear();
            foreach (var t in result.Tweaks)
            {
                Tweaks.Add(new GameTweakRow(t));
            }
            var needsChange = result.Tweaks.Count(t => !t.IsAlreadyOptimal);
            TweakSummary = result.Tweaks.Count == 0
                ? "Nenhum tweak disponível"
                : $"{result.Tweaks.Count} tweak(s) · {needsChange} pendente(s)";
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            TweakSummary = $"Erro: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (IsReadOnly)
        {
            _dialogs.Error("Bloqueado", ReadOnlyReason);
            return;
        }

        if (!_dialogs.Confirm($"Aplicar tweaks do {DisplayName}?",
            "Vamos escrever a config recomendada no autoexec.cfg (ou equivalente) do jogo.\n" +
            "A config atual é salva como snapshot — você pode reverter pela aba Histórico ou pelo botão Reverter desta linha.\n\n" +
            "Continuar?"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _apply.HandleAsync(new ApplyGameTweaksCommand(ProfileId));
            if (result.Success)
            {
                _dialogs.Info("Tweaks aplicados",
                    $"Config atualizada para {DisplayName}.\n" +
                    "Reinicie o jogo para ver o efeito.");
                await LoadTweaksAsync();
            }
            else
            {
                _dialogs.Error("Falha", result.ErrorMessage ?? "Erro desconhecido.");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RevertAsync()
    {
        if (!_dialogs.Confirm($"Reverter {DisplayName}?",
            "Vou restaurar a config do jogo para o último snapshot capturado. Continuar?"))
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _revert.HandleAsync(new RevertGameTweaksCommand(ProfileId));
            _dialogs.Info(result.Success ? "Revertido" : "Falha ao reverter",
                result.ErrorMessage ?? "Config anterior restaurada.");
            await LoadTweaksAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed class GameTweakRow
{
    public string Key { get; }
    public string? Current { get; }
    public string Recommended { get; }
    public string Rationale { get; }
    public string StatusIcon { get; }

    public GameTweakRow(GameTweak t)
    {
        Key = t.Key;
        Current = t.CurrentValue;
        Recommended = t.RecommendedValue;
        Rationale = t.Rationale;
        StatusIcon = t.IsAlreadyOptimal ? "✓" : "⚠";
    }
}
