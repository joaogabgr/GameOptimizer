using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Persistence;

public class EfRuleExecutionRepositoryTests : IAsyncLifetime
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"goefr-{Guid.NewGuid():N}.db");
    private IDbContextFactory<GameOptimizerDbContext> _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new TestDbContextFactory($"Data Source={_dbPath}");
        await using var ctx = await _factory.CreateDbContextAsync();
        await ctx.Database.EnsureCreatedAsync();
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            try
            {
                File.Delete(_dbPath);
            }
            catch (IOException)
            {
                // Lock residual — deixa a cleanup do sistema lidar.
            }
        }
        return Task.CompletedTask;
    }

    private EfRuleExecutionRepository MakeRepo(Guid sessionId) =>
        new(_factory, new FixedSessionContext(sessionId));

    [Fact]
    public async Task AddAndGetLastSuccessful_retornaExecucaoRecente()
    {
        var session = Guid.NewGuid();
        var repo = MakeRepo(session);

        var e1 = RuleExecution.Successful("rule_a", "{\"x\":1}", null);
        await repo.AddAsync(e1);

        await Task.Delay(10);
        var e2 = RuleExecution.Successful("rule_a", "{\"x\":2}", null);
        await repo.AddAsync(e2);

        var last = await repo.GetLastSuccessfulAsync("rule_a");
        last.Should().NotBeNull();
        last!.Id.Should().Be(e2.Id);
    }

    [Fact]
    public async Task GetLastSuccessful_ignoraReverts()
    {
        var repo = MakeRepo(Guid.NewGuid());
        await repo.AddAsync(RuleExecution.Successful("rule_b", "{}", null));
        var revert = new RuleExecution(
            Guid.NewGuid(), "rule_b", DateTimeOffset.UtcNow.AddSeconds(10),
            true, wasRevert: true, null, null, null);
        await repo.AddAsync(revert);

        var last = await repo.GetLastSuccessfulAsync("rule_b");
        last!.WasRevert.Should().BeFalse();
    }

    [Fact]
    public async Task GetSessionExecutions_filtraPorSessionERetornaSomenteNaoRevert()
    {
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();

        await MakeRepo(sessionA).AddAsync(RuleExecution.Successful("rule_x", "{}", null));
        await MakeRepo(sessionA).AddAsync(RuleExecution.Successful("rule_y", "{}", null));
        await MakeRepo(sessionB).AddAsync(RuleExecution.Successful("rule_z", "{}", null));

        var results = await MakeRepo(Guid.Empty).GetSessionExecutionsAsync(sessionA);
        results.Select(r => r.RuleId).Should().BeEquivalentTo(new[] { "rule_x", "rule_y" });
    }

    [Fact]
    public async Task GetLastSessionId_retornaSessaoDaExecucaoMaisRecente()
    {
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();

        await MakeRepo(sessionA).AddAsync(RuleExecution.Successful("old", "{}", null));
        await Task.Delay(10);
        await MakeRepo(sessionB).AddAsync(RuleExecution.Successful("new", "{}", null));

        var last = await MakeRepo(Guid.Empty).GetLastSessionIdAsync();
        last.Should().Be(sessionB);
    }

    private sealed class TestDbContextFactory : IDbContextFactory<GameOptimizerDbContext>
    {
        private readonly DbContextOptions<GameOptimizerDbContext> _options;
        public TestDbContextFactory(string conn) =>
            _options = new DbContextOptionsBuilder<GameOptimizerDbContext>().UseSqlite(conn).Options;

        public GameOptimizerDbContext CreateDbContext() => new(_options);
        public Task<GameOptimizerDbContext> CreateDbContextAsync(CancellationToken ct = default)
            => Task.FromResult(new GameOptimizerDbContext(_options));
    }

    private sealed class FixedSessionContext : SessionContext
    {
        public FixedSessionContext(Guid id) => SessionId = id;
    }
}
