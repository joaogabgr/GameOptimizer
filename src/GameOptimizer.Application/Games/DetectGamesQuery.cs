using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Application.Games;

/// <summary>
/// Enumera jogos detectados no sistema através dos <see cref="Domain.Abstractions.IGameProfile"/>s registrados.
/// </summary>
public sealed record DetectGamesQuery : IQuery<IReadOnlyList<DetectedGameEntry>>;

public sealed record DetectedGameEntry(string ProfileId, DetectedGame Game, bool IsReadOnly);
