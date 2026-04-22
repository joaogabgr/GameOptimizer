using FluentAssertions;
using GameOptimizer.Infrastructure.Appliers;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class BcdeditDynamicTickApplierTests
{
    [Fact]
    public void ParseDynamicTick_quandoPresenteYes_retornaYes()
    {
        const string output = """
            Windows Boot Loader
            -------------------
            identifier              {current}
            disabledynamictick      Yes
            useplatformclock        No
            """;
        BcdeditDynamicTickApplier.ParseDynamicTick(output).Should().Be("Yes");
    }

    [Fact]
    public void ParseDynamicTick_quandoPresenteNo_retornaNo()
    {
        const string output = "disabledynamictick      No\r\n";
        BcdeditDynamicTickApplier.ParseDynamicTick(output).Should().Be("No");
    }

    [Fact]
    public void ParseDynamicTick_quandoAusente_retornaNull()
    {
        const string output = "identifier              {current}\r\nuseplatformclock        Yes";
        BcdeditDynamicTickApplier.ParseDynamicTick(output).Should().BeNull();
    }

    [Fact]
    public void ParseDynamicTick_caseInsensitive()
    {
        BcdeditDynamicTickApplier.ParseDynamicTick("DISABLEDYNAMICTICK Yes").Should().Be("Yes");
    }
}
