using System.Text.Json;
using GameOptimizer.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GameOptimizer.Infrastructure.Persistence;

/// <summary>
/// Garante criação do banco SQLite e importa o <c>history.json</c> legado
/// (Sprints 2–5) uma única vez, renomeando o arquivo após import.
/// </summary>
public sealed class DatabaseInitializer
{
    private readonly IDbContextFactory<GameOptimizerDbContext> _factory;
    private readonly ILogger<DatabaseInitializer> _logger;

    public DatabaseInitializer(IDbContextFactory<GameOptimizerDbContext> factory, ILogger<DatabaseInitializer> logger)
    {
        _factory = factory;
        _logger = logger;
    }

    public async Task EnsureReadyAsync(CancellationToken ct = default)
    {
        await using var ctx = await _factory.CreateDbContextAsync(ct).ConfigureAwait(false);
        await ctx.Database.EnsureCreatedAsync(ct).ConfigureAwait(false);

        var jsonPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GameOptimizer", "history.json");

        if (!File.Exists(jsonPath))
        {
            return;
        }

        var hasAny = await ctx.RuleExecutions.AsNoTracking().AnyAsync(ct).ConfigureAwait(false);
        if (hasAny)
        {
            return; // Já migrado.
        }

        try
        {
            await using var stream = File.OpenRead(jsonPath);
            var imported = await JsonSerializer
                .DeserializeAsync<List<LegacyJsonRecord>>(stream, cancellationToken: ct)
                .ConfigureAwait(false);
            if (imported is null || imported.Count == 0)
            {
                return;
            }

            foreach (var r in imported)
            {
                ctx.RuleExecutions.Add(new RuleExecutionEntity
                {
                    Id = r.Id,
                    RuleId = r.RuleId,
                    ExecutedAt = r.ExecutedAt,
                    Success = r.Success,
                    WasRevert = r.WasRevert,
                    PreviousStateJson = r.PreviousStateJson,
                    ErrorMessage = r.ErrorMessage,
                    SystemRestorePointSequence = r.SystemRestorePointSequence,
                    SessionId = null, // sessões só existem pós-Sprint 6.
                });
            }
            await ctx.SaveChangesAsync(ct).ConfigureAwait(false);
            File.Move(jsonPath, jsonPath + ".imported", overwrite: true);
            _logger.LogInformation("{Count} execuções importadas do history.json legado", imported.Count);
        }
#pragma warning disable CA1031
        catch (Exception ex)
#pragma warning restore CA1031
        {
            _logger.LogWarning(ex, "Falha ao importar history.json — ignorando");
        }
    }

    private sealed record LegacyJsonRecord(
        Guid Id, string RuleId, DateTimeOffset ExecutedAt, bool Success, bool WasRevert,
        string? PreviousStateJson, string? ErrorMessage, string? SystemRestorePointSequence);
}
