using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Common;
using GameOptimizer.Infrastructure.Detectors;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class HypervisorLaunchDetectorTests
{
    private static readonly HardwareProfile Hw = new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("RTX", GpuVendor.Nvidia, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1000, 500),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", 22631, "10.0"));

    private static readonly OptimizationRule Rule = new(
        "disable_hypervisor_launch", "x", "",
        RuleCategory.Security, ImpactLevel.MediumHigh, RiskLevel.Moderate,
        true, true, true, new[] { AntiCheatType.EasyAntiCheat });

    [Theory]
    [InlineData("hypervisorlaunchtype    Off", "Off")]
    [InlineData("hypervisorlaunchtype    Auto", "Auto")]
    [InlineData("HyperVisorLaunchType Auto", "Auto")]
    [InlineData("description            Windows", null)]
    public void ParseHypervisorLaunch_extraiValorCorreto(string line, string? expected)
    {
        HypervisorLaunchDetector.ParseHypervisorLaunch(line).Should().Be(expected);
    }

    [Fact]
    public async Task Inspect_comOff_retornaOptimal()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "hypervisorlaunchtype    Off", ""));

        var detector = new HypervisorLaunchDetector(runner.Object);
        var finding = await detector.InspectAsync(Rule, Hw);

        finding.State.Should().Be(DetectionState.Optimal);
    }

    [Fact]
    public async Task Inspect_comAuto_retornaRecommended()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, "hypervisorlaunchtype    Auto", ""));

        var detector = new HypervisorLaunchDetector(runner.Object);
        var finding = await detector.InspectAsync(Rule, Hw);

        finding.State.Should().Be(DetectionState.Recommended);
        finding.CurrentValue.Should().Be("Auto");
    }

    [Fact]
    public async Task Inspect_comBcdeditFalhando_retornaUnknown()
    {
        var runner = new Mock<IProcessRunner>();
        runner.Setup(x => x.RunAsync("bcdedit", It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(5, "", "Access denied"));

        var detector = new HypervisorLaunchDetector(runner.Object);
        var finding = await detector.InspectAsync(Rule, Hw);

        finding.State.Should().Be(DetectionState.Unknown);
    }
}
