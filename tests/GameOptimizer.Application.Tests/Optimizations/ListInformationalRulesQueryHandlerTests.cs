using FluentAssertions;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Domain.Abstractions;
using Moq;
using Xunit;

namespace GameOptimizer.Application.Tests.Optimizations;

public class ListInformationalRulesQueryHandlerTests
{
    private static IRuleApplier Applier(string id, bool info)
    {
        var m = new Mock<IRuleApplier>();
        m.SetupGet(a => a.RuleId).Returns(id);
        m.SetupGet(a => a.IsInformational).Returns(info);
        return m.Object;
    }

    [Fact]
    public async Task HandleAsync_retornaApenasRegrasInformativas()
    {
        var appliers = new[]
        {
            Applier("a_real", false),
            Applier("b_info", true),
            Applier("c_real", false),
            Applier("d_info", true),
        };
        var handler = new ListInformationalRulesQueryHandler(appliers);

        var result = await handler.HandleAsync(new ListInformationalRulesQuery());

        result.Should().BeEquivalentTo(new[] { "b_info", "d_info" });
    }

    [Fact]
    public async Task HandleAsync_retornaVazioSeTodasSaoReais()
    {
        var appliers = new[] { Applier("a", false), Applier("b", false) };
        var handler = new ListInformationalRulesQueryHandler(appliers);

        var result = await handler.HandleAsync(new ListInformationalRulesQuery());

        result.Should().BeEmpty();
    }
}
