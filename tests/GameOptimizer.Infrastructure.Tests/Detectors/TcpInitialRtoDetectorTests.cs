using FluentAssertions;
using GameOptimizer.Infrastructure.Detectors;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class TcpInitialRtoDetectorTests
{
    [Theory]
    [InlineData("1000", 1000)]
    [InlineData("300", 300)]
    [InlineData("1000 ms", 1000)]
    [InlineData("  500 ms ", 500)]
    public void TryParseMilliseconds_extraiNumero(string input, int expected)
        => TcpInitialRtoDetector.TryParseMilliseconds(input).Should().Be(expected);

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("ms")]
    public void TryParseMilliseconds_retornaNullQuandoInvalido(string input)
        => TcpInitialRtoDetector.TryParseMilliseconds(input).Should().BeNull();
}
