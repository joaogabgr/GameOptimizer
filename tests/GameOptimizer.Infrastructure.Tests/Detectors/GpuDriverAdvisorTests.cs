using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using GameOptimizer.Infrastructure.Detectors;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class GpuDriverAdvisorTests
{
    private static HardwareProfile HwWith(GpuVendor vendor) => new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("Test", vendor, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1000, 500),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", 22631, "10.0"));

    private static readonly OptimizationRule Rule = new(
        "gpu_panel_advisory", "x", "",
        RuleCategory.Gpu, ImpactLevel.High, RiskLevel.Safe,
        true, false, false, Array.Empty<AntiCheatType>());

    [Theory]
    [InlineData(GpuVendor.Nvidia, "Low Latency Mode=Ultra")]
    [InlineData(GpuVendor.Amd, "Anti-Lag clássico ON")]
    public async Task Inspect_sugereInstrucoesPorFabricante(GpuVendor vendor, string esperado)
    {
        var advisor = new GpuDriverAdvisor();
        var finding = await advisor.InspectAsync(Rule, HwWith(vendor));
        finding.State.Should().Be(DetectionState.Recommended);
        finding.DesiredValue.Should().Contain(esperado);
    }

    [Fact]
    public async Task Inspect_gpuDesconhecida_retornaNotApplicable()
    {
        var advisor = new GpuDriverAdvisor();
        var finding = await advisor.InspectAsync(Rule, HwWith(GpuVendor.Unknown));
        finding.State.Should().Be(DetectionState.NotApplicable);
    }
}
