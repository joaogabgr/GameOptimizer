using System.Text.Json;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Infrastructure.Persistence;

/// <summary>
/// Persistência em arquivo JSON em <c>%LOCALAPPDATA%\GameOptimizer\history.json</c>.
/// Substituído por EF Core/SQLite na Sprint 6, mas suficiente para rollback em Sprint 2.
/// </summary>
public sealed class JsonRuleExecutionRepository : IRuleExecutionRepository
{
    private readonly string _path;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public JsonRuleExecutionRepository()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameOptimizer");
        Directory.CreateDirectory(dir);
        _path = Path.Combine(dir, "history.json");
    }

    public async Task AddAsync(RuleExecution execution, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var list = await LoadAsync(ct).ConfigureAwait(false);
            list.Add(execution);
            await SaveAsync(list, ct).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<RuleExecution?> GetLastSuccessfulAsync(string ruleId, CancellationToken ct = default)
    {
        var list = await LoadAsync(ct).ConfigureAwait(false);
        return list
            .Where(r => r.Success && !r.WasRevert &&
                        string.Equals(r.RuleId, ruleId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.ExecutedAt)
            .FirstOrDefault();
    }

    public async Task<IReadOnlyList<RuleExecution>> GetHistoryAsync(int limit = 50, CancellationToken ct = default)
    {
        var list = await LoadAsync(ct).ConfigureAwait(false);
        return list.OrderByDescending(r => r.ExecutedAt).Take(limit).ToList();
    }

    public Task<IReadOnlyList<RuleExecution>> GetSessionExecutionsAsync(Guid sessionId, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<RuleExecution>>(Array.Empty<RuleExecution>());

    public Task<Guid?> GetLastSessionIdAsync(CancellationToken ct = default)
        => Task.FromResult<Guid?>(null);

    private async Task<List<RuleExecution>> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(_path))
        {
            return [];
        }
        await using var stream = File.OpenRead(_path);
        try
        {
            var list = await JsonSerializer.DeserializeAsync<List<RuleExecutionDto>>(stream, cancellationToken: ct)
                       .ConfigureAwait(false);
            return list?.Select(d => d.ToDomain()).ToList() ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task SaveAsync(IEnumerable<RuleExecution> list, CancellationToken ct)
    {
        var dtos = list.Select(RuleExecutionDto.From).ToList();
        var tmp = _path + ".tmp";
        await using (var stream = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(stream, dtos,
                new JsonSerializerOptions { WriteIndented = true },
                cancellationToken: ct).ConfigureAwait(false);
        }
        File.Move(tmp, _path, overwrite: true);
    }

    private sealed record RuleExecutionDto(
        Guid Id, string RuleId, DateTimeOffset ExecutedAt, bool Success, bool WasRevert,
        string? PreviousStateJson, string? ErrorMessage, string? SystemRestorePointSequence)
    {
        public RuleExecution ToDomain() => new(
            Id, RuleId, ExecutedAt, Success, WasRevert,
            PreviousStateJson, ErrorMessage, SystemRestorePointSequence);

        public static RuleExecutionDto From(RuleExecution e) => new(
            e.Id, e.RuleId, e.ExecutedAt, e.Success, e.WasRevert,
            e.PreviousStateJson, e.ErrorMessage, e.SystemRestorePointSequence);
    }
}
