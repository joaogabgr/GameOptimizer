using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Abstractions;

namespace GameOptimizer.Application.Optimizations;

/// <summary>
/// Retorna os Ids de regras cujo <see cref="IRuleApplier"/> é apenas informativo
/// (exige ação manual do usuário — não muda o sistema). Usado pela UI para
/// separar visualmente "otimizações automáticas" de "ações manuais pendentes".
/// </summary>
public sealed record ListInformationalRulesQuery : IQuery<IReadOnlySet<string>>;

public sealed class ListInformationalRulesQueryHandler
    : IQueryHandler<ListInformationalRulesQuery, IReadOnlySet<string>>
{
    private readonly IEnumerable<IRuleApplier> _appliers;

    public ListInformationalRulesQueryHandler(IEnumerable<IRuleApplier> appliers)
        => _appliers = appliers;

    public Task<IReadOnlySet<string>> HandleAsync(ListInformationalRulesQuery query, CancellationToken ct = default)
    {
        var set = _appliers
            .Where(a => a.IsInformational)
            .Select(a => a.RuleId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Task.FromResult<IReadOnlySet<string>>(set);
    }
}
