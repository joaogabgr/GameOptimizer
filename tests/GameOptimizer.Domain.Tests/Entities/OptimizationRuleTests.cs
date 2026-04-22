using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Xunit;

namespace GameOptimizer.Domain.Tests.Entities;

public class OptimizationRuleTests
{
    private static OptimizationRule MakeRule(
        ImpactLevel impact = ImpactLevel.Medium,
        IEnumerable<AntiCheatType>? acSafe = null,
        int minBuild = 0) =>
        new(
            id: "test_rule",
            name: "Test",
            description: "desc",
            category: RuleCategory.OperatingSystem,
            impact: impact,
            risk: RiskLevel.Safe,
            reversible: true,
            requiresReboot: false,
            requiresAdmin: false,
            antiCheatSafeFor: acSafe ?? Array.Empty<AntiCheatType>(),
            minWindowsBuild: minBuild);

    [Fact]
    public void Construtor_comIdVazio_deveLancar()
    {
        var act = () => new OptimizationRule(
            " ", "n", "d", RuleCategory.OperatingSystem,
            ImpactLevel.Medium, RiskLevel.Safe,
            true, false, false, Array.Empty<AntiCheatType>());

        act.Should().Throw<ArgumentException>().WithParameterName("id");
    }

    [Fact]
    public void Construtor_comImpactoPlacebo_deveLancar()
    {
        var act = () => MakeRule(impact: ImpactLevel.Placebo);
        act.Should().Throw<ArgumentException>().WithParameterName("impact");
    }

    [Fact]
    public void IsAntiCheatCompatible_comNone_sempreVerdadeiro()
    {
        var rule = MakeRule();
        rule.IsAntiCheatCompatible(AntiCheatType.None).Should().BeTrue();
    }

    [Fact]
    public void IsAntiCheatCompatible_comAcNaoListado_deveRetornarFalso()
    {
        var rule = MakeRule(acSafe: new[] { AntiCheatType.EasyAntiCheat });
        rule.IsAntiCheatCompatible(AntiCheatType.Vanguard).Should().BeFalse();
    }

    [Fact]
    public void IsAntiCheatCompatible_comAcListado_deveRetornarVerdadeiro()
    {
        var rule = MakeRule(acSafe: new[] { AntiCheatType.Vanguard, AntiCheatType.EasyAntiCheat });
        rule.IsAntiCheatCompatible(AntiCheatType.Vanguard).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 19041, true)]
    [InlineData(22000, 22631, true)]
    [InlineData(22000, 19041, false)]
    public void IsCompatibleWithBuild_respeitaMinBuild(int minBuild, int sysBuild, bool expected)
    {
        var rule = MakeRule(minBuild: minBuild);
        rule.IsCompatibleWithBuild(sysBuild).Should().Be(expected);
    }
}
