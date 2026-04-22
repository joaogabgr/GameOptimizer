using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Common;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class BcdeditHypervisorApplierTests
{
    private static readonly OptimizationRule Rule = new(
        "disable_hypervisor_launch", "x", "",
        RuleCategory.Security, ImpactLevel.MediumHigh, RiskLevel.Moderate,
        true, true, true, new[] { AntiCheatType.EasyAntiCheat });

    [Fact]
    public async Task Apply_executaBcdeditSetOff()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit",
            It.Is<IReadOnlyList<string>>(a => a.Contains("off")),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "", ""));

        var applier = new BcdeditHypervisorApplier(runner.Object);

        await applier.ApplyAsync(Rule);

        runner.Verify(x => x.RunAsync("bcdedit",
            It.Is<IReadOnlyList<string>>(a =>
                a.Count == 3 && a[0] == "/set" && a[1] == "hypervisorlaunchtype" && a[2] == "off"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Apply_comBcdeditFalhando_lancaExcecao()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(5, "", "Access denied"));

        var applier = new BcdeditHypervisorApplier(runner.Object);

        var act = () => applier.ApplyAsync(Rule);
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*bcdedit falhou*");
    }

    [Fact]
    public async Task CaptureSnapshot_retornaValorAtualDoBcd()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit",
            It.Is<IReadOnlyList<string>>(a => a.SequenceEqual(new[] { "/enum", "{current}" })),
            It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "hypervisorlaunchtype    Auto\n", ""));

        var applier = new BcdeditHypervisorApplier(runner.Object);
        var snapshot = await applier.CaptureSnapshotAsync(Rule);

        snapshot.Should().Contain("Auto");
    }

    [Fact]
    public async Task Revert_usaValorDoSnapshot()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "", ""));

        var applier = new BcdeditHypervisorApplier(runner.Object);

        await applier.RevertAsync(Rule, "{\"previous\":\"Auto\"}");

        runner.Verify(x => x.RunAsync("bcdedit",
            It.Is<IReadOnlyList<string>>(a => a.Contains("auto")),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
