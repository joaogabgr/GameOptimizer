using FluentAssertions;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GameOptimizer.Application.Tests.Optimizations;

public class RevertRuleCommandHandlerTests
{
    private static OptimizationRule Rule(string id = "r1") => new(
        id, id, "", RuleCategory.OperatingSystem,
        ImpactLevel.Medium, RiskLevel.Safe,
        true, false, false, Array.Empty<AntiCheatType>());

    [Fact]
    public async Task Revert_comIdEspecificado_chamaRevertAsyncEPersistaMarkerRevert()
    {
        var rule = Rule();
        var exec = RuleExecution.Successful(rule.Id, "{\"foo\":1}", null);

        var rules = new Mock<IRuleRepository>();
        rules.Setup(x => x.GetByIdAsync(rule.Id, It.IsAny<CancellationToken>())).ReturnsAsync(rule);

        var applier = new Mock<IRuleApplier>();
        applier.SetupGet(x => x.RuleId).Returns(rule.Id);

        var execs = new Mock<IRuleExecutionRepository>();
        execs.Setup(x => x.GetLastSuccessfulAsync(rule.Id, It.IsAny<CancellationToken>()))
             .ReturnsAsync(exec);

        var handler = new RevertRuleCommandHandler(
            rules.Object, new[] { applier.Object }, execs.Object,
            NullLogger<RevertRuleCommandHandler>.Instance);

        var result = await handler.HandleAsync(new RevertRuleCommand(rule.Id));

        result.Success.Should().BeTrue();
        applier.Verify(x => x.RevertAsync(rule, "{\"foo\":1}", It.IsAny<CancellationToken>()), Times.Once);
        execs.Verify(x => x.AddAsync(
            It.Is<RuleExecution>(e => e.WasRevert && e.Success && e.RuleId == rule.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Revert_semHistorico_retornaErro()
    {
        var execs = new Mock<IRuleExecutionRepository>();
        execs.Setup(x => x.GetLastSuccessfulAsync("r1", It.IsAny<CancellationToken>()))
             .ReturnsAsync((RuleExecution?)null);

        var handler = new RevertRuleCommandHandler(
            Mock.Of<IRuleRepository>(),
            Array.Empty<IRuleApplier>(),
            execs.Object,
            NullLogger<RevertRuleCommandHandler>.Instance);

        var result = await handler.HandleAsync(new RevertRuleCommand("r1"));

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Nenhuma aplicação");
    }

    [Fact]
    public async Task Revert_semIdUsaHistoricoGeral()
    {
        var rule = Rule("x");
        var exec = RuleExecution.Successful("x", "{}", null);

        var rules = new Mock<IRuleRepository>();
        rules.Setup(x => x.GetByIdAsync("x", It.IsAny<CancellationToken>())).ReturnsAsync(rule);

        var applier = new Mock<IRuleApplier>();
        applier.SetupGet(a => a.RuleId).Returns("x");

        var execs = new Mock<IRuleExecutionRepository>();
        execs.Setup(x => x.GetHistoryAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync(new[] { exec });

        var handler = new RevertRuleCommandHandler(
            rules.Object, new[] { applier.Object }, execs.Object,
            NullLogger<RevertRuleCommandHandler>.Instance);

        var result = await handler.HandleAsync(new RevertRuleCommand(null));

        result.Success.Should().BeTrue();
        result.RuleId.Should().Be("x");
    }
}
