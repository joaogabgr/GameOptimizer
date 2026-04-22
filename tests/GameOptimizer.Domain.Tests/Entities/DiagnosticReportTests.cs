using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using Xunit;

namespace GameOptimizer.Domain.Tests.Entities;

public class DiagnosticReportTests
{
    private static HardwareProfile MakeHardware() => new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("GPU", GpuVendor.Nvidia, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1_000_000_000, 500_000_000),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", 22631, "10.0.22631"));

    private static OptimizationRule MakeRule(string id, ImpactLevel impact, RiskLevel risk) =>
        new(id, id, "", RuleCategory.OperatingSystem, impact, risk,
            true, false, false, Array.Empty<AntiCheatType>());

    [Fact]
    public void Recommendations_deveOrdenarPorImpactoDescRiscoAsc()
    {
        var r1 = MakeRule("a", ImpactLevel.Medium, RiskLevel.Safe);
        var r2 = MakeRule("b", ImpactLevel.High, RiskLevel.Moderate);
        var r3 = MakeRule("c", ImpactLevel.High, RiskLevel.Safe);
        var findings = new[]
        {
            new DiagnosticFinding(r1, DetectionState.Recommended),
            new DiagnosticFinding(r2, DetectionState.Recommended),
            new DiagnosticFinding(r3, DetectionState.Recommended),
            new DiagnosticFinding(MakeRule("d", ImpactLevel.Low, RiskLevel.Safe), DetectionState.Optimal),
        };

        var report = new DiagnosticReport(MakeHardware(), Array.Empty<AntiCheatType>(), findings);

        var recs = report.Recommendations().Select(f => f.Rule.Id).ToArray();
        recs.Should().Equal("c", "b", "a");
    }

    [Fact]
    public void Recommendations_naoDeveIncluirOptimalOuBloqueado()
    {
        var r1 = MakeRule("a", ImpactLevel.High, RiskLevel.Safe);
        var r2 = MakeRule("b", ImpactLevel.High, RiskLevel.Safe);
        var findings = new[]
        {
            new DiagnosticFinding(r1, DetectionState.Recommended),
            new DiagnosticFinding(r2, DetectionState.BlockedByAntiCheat),
        };
        var report = new DiagnosticReport(MakeHardware(), Array.Empty<AntiCheatType>(), findings);
        report.Recommendations().Should().ContainSingle().Which.Rule.Id.Should().Be("a");
    }
}
