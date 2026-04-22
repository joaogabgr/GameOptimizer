using FluentAssertions;
using GameOptimizer.Domain.ValueObjects;
using Xunit;

namespace GameOptimizer.Domain.Tests.ValueObjects;

public class PerformanceSnapshotTests
{
    private static PerformanceSnapshot Make(
        double cpu = 30, long ram = 4000, long total = 16000,
        double diskIdle = 80, long queue = 2, int threads = 8) =>
        new(DateTimeOffset.UtcNow, cpu, ram, total, diskIdle, queue, threads);

    [Theory]
    [InlineData(50.0, false)]
    [InlineData(85.0, false)]
    [InlineData(86.0, true)]
    public void CpuBottleneck_respeitaLimiar85(double cpu, bool expected)
        => Make(cpu: cpu).CpuBottleneck.Should().Be(expected);

    [Theory]
    [InlineData(2000L, 16000L, false)]
    [InlineData(1600L, 16000L, false)]
    [InlineData(1000L, 16000L, true)]
    public void MemoryBottleneck_quandoRamAbaixoDe10Porcento(long available, long total, bool expected)
        => Make(ram: available, total: total).MemoryBottleneck.Should().Be(expected);

    [Theory]
    [InlineData(30.0, false)]
    [InlineData(20.0, false)]
    [InlineData(19.0, true)]
    public void DiskBottleneck_respeitaLimiar20(double idle, bool expected)
        => Make(diskIdle: idle).DiskBottleneck.Should().Be(expected);

    [Theory]
    [InlineData(16L, 8, false)]
    [InlineData(17L, 8, true)]
    public void SchedulerBottleneck_quandoFilaMaiorQue2xThreads(long queue, int threads, bool expected)
        => Make(queue: queue, threads: threads).SchedulerBottleneck.Should().Be(expected);

    [Fact]
    public void HasAnyBottleneck_agregaTodosOsIndicadores()
    {
        Make(cpu: 90).HasAnyBottleneck.Should().BeTrue();
        Make(ram: 100).HasAnyBottleneck.Should().BeTrue();
        Make(diskIdle: 5).HasAnyBottleneck.Should().BeTrue();
        Make(queue: 100, threads: 4).HasAnyBottleneck.Should().BeTrue();
        Make().HasAnyBottleneck.Should().BeFalse();
    }
}
