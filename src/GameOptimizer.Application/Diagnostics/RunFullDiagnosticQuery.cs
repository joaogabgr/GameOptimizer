using GameOptimizer.Application.Abstractions;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Diagnostics;

/// <summary>
/// Executa o diagnóstico completo do sistema (read-only).
/// </summary>
public sealed record RunFullDiagnosticQuery : IQuery<DiagnosticReport>;
