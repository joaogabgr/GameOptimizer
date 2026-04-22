using FluentAssertions;
using GameOptimizer.Application.Diagnostics;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GameOptimizer.Application.Tests.Diagnostics;

public class RunFullDiagnosticQueryHandlerTests
{
    private static HardwareProfile MakeHardware(int build = 22631) => new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("RTX 4070", GpuVendor.Nvidia, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1000, 500),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", build, "10.0"));

    private static OptimizationRule MakeRule(
        string id = "r1",
        IEnumerable<AntiCheatType>? safeFor = null,
        int minBuild = 0) => new(
            id, id, "", RuleCategory.OperatingSystem,
            ImpactLevel.Medium, RiskLevel.Safe,
            true, false, false,
            safeFor ?? new[] { AntiCheatType.Vanguard, AntiCheatType.EasyAntiCheat },
            minBuild);

    [Fact]
    public async Task Handle_comRegraCompativel_chamaDetectorECriaFinding()
    {
        var rule = MakeRule();
        var hardware = MakeHardware();

        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(hardware);

        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AntiCheatType>());

        var repo = new Mock<IRuleRepository>();
        repo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OptimizationRule> { rule });

        var detector = new Mock<IRuleDetector>();
        detector.SetupGet(x => x.RuleId).Returns("r1");
        detector.Setup(x => x.InspectAsync(rule, hardware, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DiagnosticFinding(rule, DetectionState.Recommended, "off", "on"));

        var handler = new RunFullDiagnosticQueryHandler(
            hw.Object, ac.Object, repo.Object,
            new[] { detector.Object },
            NullLogger<RunFullDiagnosticQueryHandler>.Instance);

        var report = await handler.HandleAsync(new RunFullDiagnosticQuery());

        report.Findings.Should().ContainSingle();
        report.Findings[0].State.Should().Be(DetectionState.Recommended);
    }

    [Fact]
    public async Task Handle_comBuildIncompativel_marcaNotApplicable()
    {
        var rule = MakeRule(minBuild: 99_999);
        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(MakeHardware(build: 22000));
        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AntiCheatType>());
        var repo = new Mock<IRuleRepository>();
        repo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OptimizationRule> { rule });

        var handler = new RunFullDiagnosticQueryHandler(
            hw.Object, ac.Object, repo.Object,
            Array.Empty<IRuleDetector>(),
            NullLogger<RunFullDiagnosticQueryHandler>.Instance);

        var report = await handler.HandleAsync(new RunFullDiagnosticQuery());
        report.Findings[0].State.Should().Be(DetectionState.NotApplicable);
    }

    [Fact]
    public async Task Handle_comAnticheatIncompativel_bloqueiaRegra()
    {
        var rule = MakeRule(safeFor: new[] { AntiCheatType.EasyAntiCheat });
        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(MakeHardware());
        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AntiCheatType> { AntiCheatType.Vanguard });
        var repo = new Mock<IRuleRepository>();
        repo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OptimizationRule> { rule });

        var handler = new RunFullDiagnosticQueryHandler(
            hw.Object, ac.Object, repo.Object,
            Array.Empty<IRuleDetector>(),
            NullLogger<RunFullDiagnosticQueryHandler>.Instance);

        var report = await handler.HandleAsync(new RunFullDiagnosticQuery());
        report.Findings[0].State.Should().Be(DetectionState.BlockedByAntiCheat);
        report.Findings[0].Reason.Should().Contain("Vanguard");
    }

    [Fact]
    public async Task Handle_semDetectorRegistrado_marcaUnknown()
    {
        var rule = MakeRule(id: "sem-detector");
        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(MakeHardware());
        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AntiCheatType>());
        var repo = new Mock<IRuleRepository>();
        repo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OptimizationRule> { rule });

        var handler = new RunFullDiagnosticQueryHandler(
            hw.Object, ac.Object, repo.Object,
            Array.Empty<IRuleDetector>(),
            NullLogger<RunFullDiagnosticQueryHandler>.Instance);

        var report = await handler.HandleAsync(new RunFullDiagnosticQuery());
        report.Findings[0].State.Should().Be(DetectionState.Unknown);
    }

    [Fact]
    public async Task Handle_detectorQueLanca_naoPropagaECapturaUnknown()
    {
        var rule = MakeRule();
        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(MakeHardware());
        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<AntiCheatType>());
        var repo = new Mock<IRuleRepository>();
        repo.Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<OptimizationRule> { rule });

        var detector = new Mock<IRuleDetector>();
        detector.SetupGet(x => x.RuleId).Returns("r1");
        detector.Setup(x => x.InspectAsync(It.IsAny<OptimizationRule>(), It.IsAny<HardwareProfile>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("boom"));

        var handler = new RunFullDiagnosticQueryHandler(
            hw.Object, ac.Object, repo.Object,
            new[] { detector.Object },
            NullLogger<RunFullDiagnosticQueryHandler>.Instance);

        var report = await handler.HandleAsync(new RunFullDiagnosticQuery());
        report.Findings[0].State.Should().Be(DetectionState.Unknown);
        report.Findings[0].Reason.Should().Be("boom");
    }
}
