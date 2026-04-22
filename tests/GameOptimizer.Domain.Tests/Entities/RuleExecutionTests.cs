using FluentAssertions;
using GameOptimizer.Domain.Entities;
using Xunit;

namespace GameOptimizer.Domain.Tests.Entities;

public class RuleExecutionTests
{
    [Fact]
    public void Successful_produzEstadoCompleto()
    {
        var e = RuleExecution.Successful("rule", "{}", "seq-1");
        e.Success.Should().BeTrue();
        e.WasRevert.Should().BeFalse();
        e.RuleId.Should().Be("rule");
        e.PreviousStateJson.Should().Be("{}");
        e.SystemRestorePointSequence.Should().Be("seq-1");
        e.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void Failed_produzEstadoDeErro()
    {
        var e = RuleExecution.Failed("rule", "boom");
        e.Success.Should().BeFalse();
        e.ErrorMessage.Should().Be("boom");
        e.PreviousStateJson.Should().BeNull();
    }

    [Fact]
    public void Construtor_comIdVazio_deveLancar()
    {
        var act = () => new RuleExecution(Guid.NewGuid(), "", DateTimeOffset.UtcNow,
            true, false, null, null, null);
        act.Should().Throw<ArgumentException>();
    }
}
