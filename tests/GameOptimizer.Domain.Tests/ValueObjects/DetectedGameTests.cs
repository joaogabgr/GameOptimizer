using FluentAssertions;
using GameOptimizer.Domain.ValueObjects;
using Xunit;

namespace GameOptimizer.Domain.Tests.ValueObjects;

public class DetectedGameTests
{
    [Theory]
    [InlineData("on", "on", true)]
    [InlineData("on", "off", false)]
    [InlineData(null, "on", false)]
    [InlineData("ON", "on", true)]
    public void GameTweak_IsAlreadyOptimal_comparaIgnorandoCase(string? current, string recommended, bool expected)
    {
        var tweak = new GameTweak("k", current, recommended, "why");
        tweak.IsAlreadyOptimal.Should().Be(expected);
    }
}
