namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Métricas temporais de uma inicialização do Windows, extraídas de
/// <c>Microsoft-Windows-Diagnostics-Performance/Operational</c> (Event ID 100).
///
/// <para><see cref="TotalBoot"/> = <see cref="MainPath"/> + <see cref="PostBootIdle"/> (+ overhead).</para>
/// <para><see cref="MainPath"/> alto → drivers/hardware lentos.</para>
/// <para><see cref="PostBootIdle"/> alto → programas de startup consumindo recursos.</para>
/// </summary>
public sealed record BootMetrics(
    DateTimeOffset BootAt,
    TimeSpan TotalBoot,
    TimeSpan MainPath,
    TimeSpan PostBootIdle)
{
    /// <summary>True se o boot total passou de 90s — limiar clássico.</summary>
    public bool IsSlowBoot => TotalBoot.TotalSeconds > 90;

    /// <summary>True se o PostBootIdle domina o boot (>60% do total).</summary>
    public bool StartupProgramsDominate =>
        TotalBoot.TotalMilliseconds > 0 &&
        PostBootIdle.TotalMilliseconds / TotalBoot.TotalMilliseconds > 0.60;
}
