using FluentAssertions;
using GameOptimizer.Application.Abstractions;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GameOptimizer.Application.Tests.Optimizations;

public class ApplyAllRecommendedCommandHandlerTests
{
    private static OptimizationRule Rule(string id, RiskLevel risk = RiskLevel.Safe, ImpactLevel impact = ImpactLevel.Medium)
        => new(id, id, "", RuleCategory.OperatingSystem, impact, risk,
               true, false, false, Array.Empty<AntiCheatType>());

    private static DiagnosticFinding Finding(OptimizationRule rule, DetectionState state = DetectionState.Recommended)
        => new(rule, state);

    private static HardwareProfile Hw() => new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("RTX", GpuVendor.Nvidia, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1000, 500),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", 22631, "10.0"));

    private static Mock<IRuleApplier> MockApplier(string ruleId, bool informational = false)
    {
        var m = new Mock<IRuleApplier>();
        m.SetupGet(a => a.RuleId).Returns(ruleId);
        m.SetupGet(a => a.IsInformational).Returns(informational);
        return m;
    }

    private static (ApplyAllRecommendedCommandHandler handler, Mock<ICommandHandler<ApplyRuleCommand, ApplyRuleResult>> applyMock)
        Build(IReadOnlyList<DiagnosticFinding> findings, IEnumerable<IRuleApplier> appliers)
    {
        var diag = new Mock<IQueryHandler<RunFullDiagnosticQuery, DiagnosticReport>>();
        diag.Setup(x => x.HandleAsync(It.IsAny<RunFullDiagnosticQuery>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiagnosticReport(Hw(), Array.Empty<AntiCheatType>(), findings));

        var apply = new Mock<ICommandHandler<ApplyRuleCommand, ApplyRuleResult>>();
        apply.Setup(x => x.HandleAsync(It.IsAny<ApplyRuleCommand>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(new ApplyRuleResult(true, "sp-1", null));

        return (new ApplyAllRecommendedCommandHandler(
            diag.Object, apply.Object, appliers, NullLogger<ApplyAllRecommendedCommandHandler>.Instance),
            apply);
    }

    [Fact]
    public async Task HandleAsync_ignoraRegrasInformativas_mesmoQueRecomendadas()
    {
        var real = Rule("power_plan_ultimate");
        var info = Rule("gpu_panel_advisory");
        var findings = new[] { Finding(real), Finding(info) };
        var appliers = new[]
        {
            MockApplier("power_plan_ultimate").Object,
            MockApplier("gpu_panel_advisory", informational: true).Object,
        };

        var (handler, apply) = Build(findings, appliers);
        var result = await handler.HandleAsync(new ApplyAllRecommendedCommand());

        result.TotalCandidates.Should().Be(1);
        result.Applied.Should().Be(1);
        apply.Verify(x => x.HandleAsync(
            It.Is<ApplyRuleCommand>(c => c.RuleId == "power_plan_ultimate"),
            It.IsAny<CancellationToken>()), Times.Once);
        apply.Verify(x => x.HandleAsync(
            It.Is<ApplyRuleCommand>(c => c.RuleId == "gpu_panel_advisory"),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_incluiModeratePorDefault()
    {
        var safe = Rule("a_safe", RiskLevel.Safe);
        var moderate = Rule("b_moderate", RiskLevel.Moderate);
        var findings = new[] { Finding(safe), Finding(moderate) };
        var appliers = new[] { MockApplier("a_safe").Object, MockApplier("b_moderate").Object };

        var (handler, apply) = Build(findings, appliers);
        var result = await handler.HandleAsync(new ApplyAllRecommendedCommand());

        result.TotalCandidates.Should().Be(2);
        result.Applied.Should().Be(2);
    }

    [Fact]
    public async Task HandleAsync_comIncludeModerateFalse_filtraModerate()
    {
        var safe = Rule("a_safe", RiskLevel.Safe);
        var moderate = Rule("b_moderate", RiskLevel.Moderate);
        var findings = new[] { Finding(safe), Finding(moderate) };
        var appliers = new[] { MockApplier("a_safe").Object, MockApplier("b_moderate").Object };

        var (handler, _) = Build(findings, appliers);
        var result = await handler.HandleAsync(new ApplyAllRecommendedCommand(IncludeModerate: false));

        result.TotalCandidates.Should().Be(1);
    }

    [Fact]
    public async Task HandleAsync_ignoraRegrasOptimal()
    {
        var rec = Rule("rec");
        var opt = Rule("opt");
        var findings = new[] { Finding(rec), Finding(opt, DetectionState.Optimal) };
        var appliers = new[] { MockApplier("rec").Object, MockApplier("opt").Object };

        var (handler, _) = Build(findings, appliers);
        var result = await handler.HandleAsync(new ApplyAllRecommendedCommand());

        result.TotalCandidates.Should().Be(1);
    }
}
