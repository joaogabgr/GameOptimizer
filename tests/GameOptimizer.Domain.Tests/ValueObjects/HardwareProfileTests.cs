using FluentAssertions;
using GameOptimizer.Domain.ValueObjects;
using Xunit;

namespace GameOptimizer.Domain.Tests.ValueObjects;

public class HardwareProfileTests
{
    [Theory]
    [InlineData(3200, 3200, false)]
    [InlineData(2400, 3200, true)]
    [InlineData(0, 3200, false)]
    public void Memory_LikelyXmpDisabled_respeitaRegra(uint configured, uint supported, bool expected)
    {
        var mem = new MemoryInfo(16_000_000_000, configured, supported, 2);
        mem.LikelyXmpDisabled.Should().Be(expected);
    }

    [Fact]
    public void Storage_FreePercent_deveCalcularCorretamente()
    {
        var s = new StorageInfo("SSD", true, 1000, 250);
        s.FreePercent.Should().BeApproximately(25d, 0.001);
    }

    [Fact]
    public void Storage_FreePercent_comSizeZero_retornaZero()
    {
        var s = new StorageInfo("X", true, 0, 0);
        s.FreePercent.Should().Be(0);
    }

    [Theory]
    [InlineData(19041, true, false)]
    [InlineData(22000, false, true)]
    [InlineData(22631, false, true)]
    public void WindowsInfo_detectaVersao(int build, bool w10, bool w11)
    {
        var info = new WindowsInfo("Windows", build, "10.0");
        info.IsWindows10.Should().Be(w10);
        info.IsWindows11.Should().Be(w11);
    }
}
