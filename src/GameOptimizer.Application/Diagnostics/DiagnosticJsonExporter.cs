using System.Text.Json;
using GameOptimizer.Domain.Entities;

namespace GameOptimizer.Application.Diagnostics;

/// <summary>
/// Serializa um <see cref="DiagnosticReport"/> para JSON humano-legível (indentado).
/// </summary>
public static class DiagnosticJsonExporter
{
    public static async Task WriteAsync(DiagnosticReport report, string path, CancellationToken ct = default)
    {
        var dto = new
        {
            report.GeneratedAt,
            report.Hardware,
            RunningAntiCheats = report.RunningAntiCheats.Select(a => a.ToString()),
            Findings = report.Findings.Select(f => new
            {
                RuleId = f.Rule.Id,
                RuleName = f.Rule.Name,
                Category = f.Rule.Category.ToString(),
                Impact = f.Rule.Impact.ToString(),
                Risk = f.Rule.Risk.ToString(),
                State = f.State.ToString(),
                f.CurrentValue,
                f.DesiredValue,
                f.Reason,
            }),
        };
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, dto,
            new JsonSerializerOptions { WriteIndented = true },
            cancellationToken: ct).ConfigureAwait(false);
    }
}
