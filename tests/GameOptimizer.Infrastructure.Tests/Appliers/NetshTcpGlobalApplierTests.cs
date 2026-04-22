using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Common;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class NetshTcpGlobalApplierTests
{
    private static readonly OptimizationRule AnyRule = new(
        "tcp_disable_rsc", "RSC off", "",
        RuleCategory.Network, ImpactLevel.Medium, RiskLevel.Safe,
        true, false, true, Array.Empty<AntiCheatType>());

    [Fact]
    public void ParseParamFromGlobalOutput_extraiValorDaLinha()
    {
        var runner = new Mock<IProcessRunner>();
        var applier = new NetshTcpGlobalApplier("tcp_disable_rsc", "rsc", "disabled", runner.Object);

        const string sample = """
            ----------------------------------------------
            TCP Global Parameters
            ----------------------------------------------
            Receive-Side Scaling State         : enabled
            Receive Segment Coalescing State   : enabled
            ECN Capability                     : disabled
            """;

        applier.ParseParamFromGlobalOutput(sample, "rsc").Should().Be("enabled");
    }

    [Fact]
    public void ParseParamFromGlobalOutput_labelDesconhecido_retornaVazio()
    {
        var runner = new Mock<IProcessRunner>();
        var applier = new NetshTcpGlobalApplier("x", "inexistente", "disabled", runner.Object);
        applier.ParseParamFromGlobalOutput("linha unica sem match", "inexistente").Should().BeEmpty();
    }

    [Fact]
    public async Task ApplyAsync_chamaNetshComValorDesejado()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("netsh", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "", ""));

        var applier = new NetshTcpGlobalApplier("tcp_disable_rsc", "rsc", "disabled", runner.Object);
        await applier.ApplyAsync(AnyRule);

        runner.Verify(x => x.RunAsync("netsh",
            It.Is<IReadOnlyList<string>>(a => a.Contains("rsc=disabled")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ApplyAsync_falhaNoNetsh_lancaExcecao()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("netsh", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(1, "", "access denied"));

        var applier = new NetshTcpGlobalApplier("tcp_disable_rsc", "rsc", "disabled", runner.Object);
        var act = () => applier.ApplyAsync(AnyRule);
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*netsh falhou*");
    }
}
