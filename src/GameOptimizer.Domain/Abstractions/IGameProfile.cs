using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;

namespace GameOptimizer.Domain.Abstractions;

/// <summary>
/// Contrato para perfis de jogos específicos. Cada jogo concreto (CS2, Fortnite,
/// Apex, Valorant) implementa essa interface. Sprint 4.
/// </summary>
public interface IGameProfile
{
    /// <summary>Identificador técnico (ex: <c>cs2</c>).</summary>
    string Id { get; }

    /// <summary>Nome humano (ex: "Counter-Strike 2").</summary>
    string DisplayName { get; }

    GameStoreVendor Vendor { get; }

    /// <summary>
    /// True se o profile apenas detecta o jogo e gera alerta, sem escrever configs.
    /// Usado por jogos com anticheat kernel (Valorant/Vanguard).
    /// </summary>
    bool IsReadOnlyProfile { get; }

    /// <summary>
    /// Tenta localizar o jogo no sistema. Retorna null se não estiver instalado.
    /// </summary>
    Task<DetectedGame?> DetectAsync(CancellationToken ct = default);

    /// <summary>
    /// Lista os tweaks recomendados vs estado atual. Lê os configs atuais.
    /// </summary>
    Task<IReadOnlyList<GameTweak>> GetTweaksAsync(DetectedGame game, CancellationToken ct = default);

    /// <summary>
    /// Captura snapshot (conteúdo dos configs) para revert. JSON.
    /// </summary>
    Task<string> CaptureSnapshotAsync(DetectedGame game, CancellationToken ct = default);

    /// <summary>
    /// Aplica os tweaks. Deve lançar se <see cref="IsReadOnlyProfile"/>.
    /// </summary>
    Task ApplyAsync(DetectedGame game, CancellationToken ct = default);

    /// <summary>
    /// Reverte usando snapshot serializado pelo mesmo profile.
    /// </summary>
    Task RevertAsync(DetectedGame game, string snapshotJson, CancellationToken ct = default);
}
