using FluentAssertions;
using GameOptimizer.Application.Optimizations;
using GameOptimizer.Domain.Abstractions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GameOptimizer.Application.Tests.Optimizations;

public class ApplyRuleCommandHandlerTests
{
    private static readonly HardwareProfile Hardware = new(
        new CpuInfo("CPU", "Intel", 6, 12, 4000),
        new GpuInfo("RTX", GpuVendor.Nvidia, 0, "1.0"),
        new MemoryInfo(16_000_000_000, 3200, 3200, 2),
        new StorageInfo("SSD", true, 1000, 500),
        new MotherboardInfo("ASUS", "Z490", "v1"),
        new WindowsInfo("Windows 11", 22631, "10.0"));

    private static OptimizationRule Rule(string id = "r1") => new(
        id, id, "", RuleCategory.OperatingSystem,
        ImpactLevel.Medium, RiskLevel.Safe,
        true, false, false,
        new[] { AntiCheatType.Vanguard, AntiCheatType.EasyAntiCheat });

    private static (ApplyRuleCommandHandler handler, Mock<IRuleApplier> applier, Mock<IRuleExecutionRepository> execs)
        MakeHandler(OptimizationRule rule, IEnumerable<AntiCheatType>? runningAc = null, string? restorePoint = "sp-1")
    {
        var rules = new Mock<IRuleRepository>();
        rules.Setup(x => x.GetByIdAsync(rule.Id, It.IsAny<CancellationToken>())).ReturnsAsync(rule);

        var hw = new Mock<IHardwareInspector>();
        hw.Setup(x => x.GetProfileAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Hardware);

        var ac = new Mock<IAntiCheatDetector>();
        ac.Setup(x => x.DetectRunningAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(runningAc?.ToList() ?? new List<AntiCheatType>());

        var restore = new Mock<ISystemRestoreService>();
        restore.Setup(x => x.CreateRestorePointAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(restorePoint);

        var applier = new Mock<IRuleApplier>();
        applier.SetupGet(x => x.RuleId).Returns(rule.Id);
        applier.Setup(x => x.CaptureSnapshotAsync(rule, It.IsAny<CancellationToken>())).ReturnsAsync("{}");
        applier.Setup(x => x.ApplyAsync(rule, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var execs = new Mock<IRuleExecutionRepository>();

        var handler = new ApplyRuleCommandHandler(
            rules.Object, new[] { applier.Object }, ac.Object, hw.Object,
            restore.Object, execs.Object, NullLogger<ApplyRuleCommandHandler>.Instance);

        return (handler, applier, execs);
    }

    [Fact]
    public async Task Apply_comCaminhoFeliz_criaRestorePointECapturaSnapshotEAplicaEPersiste()
    {
        var rule = Rule();
        var (handler, applier, execs) = MakeHandler(rule);

        var result = await handler.HandleAsync(new ApplyRuleCommand(rule.Id));

        result.Success.Should().BeTrue();
        result.RestorePointSequence.Should().Be("sp-1");
        applier.Verify(x => x.CaptureSnapshotAsync(rule, It.IsAny<CancellationToken>()), Times.Once);
        applier.Verify(x => x.ApplyAsync(rule, It.IsAny<CancellationToken>()), Times.Once);
        execs.Verify(x => x.AddAsync(
            It.Is<RuleExecution>(e => e.Success && !e.WasRevert && e.RuleId == rule.Id),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Apply_quandoApplierLanca_persisteFailedEnaoExplode()
    {
        var rule = Rule();
        var (handler, applier, execs) = MakeHandler(rule);
        applier.Setup(x => x.ApplyAsync(rule, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("kaboom"));

        var result = await handler.HandleAsync(new ApplyRuleCommand(rule.Id));

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Be("kaboom");
        execs.Verify(x => x.AddAsync(
            It.Is<RuleExecution>(e => !e.Success), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Apply_comAnticheatIncompativel_naoAplicaEnaoCriaRestorePoint()
    {
        var rule = Rule();
        var (handler, applier, _) = MakeHandler(rule, runningAc: new[] { AntiCheatType.Vac });

        var result = await handler.HandleAsync(new ApplyRuleCommand(rule.Id));

        result.Success.Should().BeFalse();
        applier.Verify(x => x.ApplyAsync(It.IsAny<OptimizationRule>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Apply_regraInexistente_retornaErroClaro()
    {
        var rules = new Mock<IRuleRepository>();
        rules.Setup(x => x.GetByIdAsync("missing", It.IsAny<CancellationToken>())).ReturnsAsync((OptimizationRule?)null);

        var handler = new ApplyRuleCommandHandler(
            rules.Object, Array.Empty<IRuleApplier>(),
            Mock.Of<IAntiCheatDetector>(),
            Mock.Of<IHardwareInspector>(),
            Mock.Of<ISystemRestoreService>(),
            Mock.Of<IRuleExecutionRepository>(),
            NullLogger<ApplyRuleCommandHandler>.Instance);

        var result = await handler.HandleAsync(new ApplyRuleCommand("missing"));

        result.Success.Should().BeFalse();
        result.ErrorMessage.Should().Contain("não encontrada");
    }
}
