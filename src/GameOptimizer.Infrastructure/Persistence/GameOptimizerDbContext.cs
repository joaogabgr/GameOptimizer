using GameOptimizer.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace GameOptimizer.Infrastructure.Persistence;

/// <summary>
/// DbContext SQLite em <c>%LOCALAPPDATA%\GameOptimizer\data.db</c>.
/// Usa <c>Database.EnsureCreated()</c> em vez de Migrations — schema é simples
/// (uma tabela). Quando novos campos forem adicionados em sprints futuras,
/// migramos para Migrations formais preservando dados.
/// </summary>
public sealed class GameOptimizerDbContext : DbContext
{
    public DbSet<RuleExecutionEntity> RuleExecutions => Set<RuleExecutionEntity>();

    public GameOptimizerDbContext(DbContextOptions<GameOptimizerDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // SQLite não suporta ordenação nativa de DateTimeOffset — convertemos para long (UtcTicks).
        var dateTimeOffsetToTicks = new ValueConverter<DateTimeOffset, long>(
            v => v.UtcTicks,
            v => new DateTimeOffset(v, TimeSpan.Zero));

        var re = modelBuilder.Entity<RuleExecutionEntity>();
        re.HasKey(x => x.Id);
        re.Property(x => x.RuleId).IsRequired().HasMaxLength(128);
        re.Property(x => x.ExecutedAt).IsRequired().HasConversion(dateTimeOffsetToTicks);
        re.HasIndex(x => x.RuleId);
        re.HasIndex(x => x.ExecutedAt);
        re.HasIndex(x => x.SessionId);
    }
}
