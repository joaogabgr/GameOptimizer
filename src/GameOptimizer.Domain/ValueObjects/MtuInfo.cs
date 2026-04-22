namespace GameOptimizer.Domain.ValueObjects;

/// <summary>
/// Resultado de uma descoberta de MTU em uma interface.
/// </summary>
public sealed record MtuInfo(
    string InterfaceName,
    int CurrentMtu,
    int? OptimalMtu,
    bool HasInternet)
{
    /// <summary>True se a MTU atual está abaixo do ótimo descoberto.</summary>
    public bool IsSuboptimal => OptimalMtu.HasValue && CurrentMtu < OptimalMtu.Value;
}
