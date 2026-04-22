using FluentAssertions;
using GameOptimizer.Domain.ValueObjects;
using Xunit;

namespace GameOptimizer.Domain.Tests.ValueObjects;

public class BootMetricsTests
{
    [Theory]
    [InlineData(30, false)]
    [InlineData(90, false)]
    [InlineData(91, true)]
    public void IsSlowBoot_quandoTotalAcimaDe90s(double totalSeconds, bool expected)
    {
        var b = new BootMetrics(
            DateTimeOffset.UtcNow,
            TimeSpan.FromSeconds(totalSeconds),
            TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(5));
        b.IsSlowBoot.Should().Be(expected);
    }

    [Fact]
    public void StartupProgramsDominate_quandoPostBootMaiorQue60PorcentoDoTotal()
    {
        var b = new BootMetrics(
            DateTimeOffset.UtcNow,
            TotalBoot: TimeSpan.FromSeconds(100),
            MainPath: TimeSpan.FromSeconds(20),
            PostBootIdle: TimeSpan.FromSeconds(70));
        b.StartupProgramsDominate.Should().BeTrue();
    }

    [Fact]
    public void StartupProgramsDominate_falsoQuandoMainPathDomina()
    {
        var b = new BootMetrics(
            DateTimeOffset.UtcNow,
            TotalBoot: TimeSpan.FromSeconds(100),
            MainPath: TimeSpan.FromSeconds(80),
            PostBootIdle: TimeSpan.FromSeconds(10));
        b.StartupProgramsDominate.Should().BeFalse();
    }

    [Fact]
    public void StartupProgramsDominate_falsoSeTotalZero()
    {
        var b = new BootMetrics(DateTimeOffset.UtcNow, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
        b.StartupProgramsDominate.Should().BeFalse();
    }
}
