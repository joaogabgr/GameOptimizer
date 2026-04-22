using FluentAssertions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.AntiCheat;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.AntiCheat;

public class ComprehensiveAntiCheatDetectorTests
{
    private static AntiCheatSignature Sig(AntiCheatType t, string[] procs, string[] drivers, bool kernel = true) =>
        new(t, t.ToString(), kernel, Array.Empty<string>(), procs, drivers, "");

    private static Mock<IAntiCheatSignatureProvider> MakeProvider(params AntiCheatSignature[] sigs)
    {
        var p = new Mock<IAntiCheatSignatureProvider>();
        p.Setup(x => x.GetAll()).Returns(sigs);
        return p;
    }

    private static Mock<ISystemDriverEnumerator> MakeDrivers(params string[] running)
    {
        var d = new Mock<ISystemDriverEnumerator>();
        d.Setup(x => x.GetRunningDriverNamesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>(running, StringComparer.OrdinalIgnoreCase));
        return d;
    }

    [Fact]
    public async Task Detect_semEvidencia_retornaVazio()
    {
        var detector = new ComprehensiveAntiCheatDetector(
            MakeProvider(Sig(AntiCheatType.Vanguard, new[] { "vgc" }, new[] { "vgk" })).Object,
            MakeDrivers().Object);

        var result = await detector.DetectDetailedAsync();
        result.Should().BeEmpty();
    }

    [Fact]
    public async Task Detect_matchPorDriver_retornaDeteccaoComEvidencia()
    {
        var detector = new ComprehensiveAntiCheatDetector(
            MakeProvider(Sig(AntiCheatType.Vanguard, new[] { "vgc" }, new[] { "vgk" })).Object,
            MakeDrivers("vgk", "nvlddmkm").Object);

        var result = await detector.DetectDetailedAsync();

        result.Should().ContainSingle();
        result[0].Type.Should().Be(AntiCheatType.Vanguard);
        result[0].MatchedDrivers.Should().ContainSingle().Which.Should().Be("vgk");
        result[0].MatchedProcesses.Should().BeEmpty();
    }

    [Fact]
    public async Task Detect_multiplosAnticheats_retornaTodos()
    {
        var detector = new ComprehensiveAntiCheatDetector(
            MakeProvider(
                Sig(AntiCheatType.Vanguard, new[] { "vgc" }, new[] { "vgk" }),
                Sig(AntiCheatType.Ricochet, Array.Empty<string>(), new[] { "RicochetDrv" }))
                .Object,
            MakeDrivers("vgk", "RicochetDrv").Object);

        var result = await detector.DetectDetailedAsync();
        result.Select(r => r.Type).Should().BeEquivalentTo(
            new[] { AntiCheatType.Vanguard, AntiCheatType.Ricochet });
    }

    [Fact]
    public async Task DetectRunning_retornaSomenteTipos()
    {
        var detector = new ComprehensiveAntiCheatDetector(
            MakeProvider(Sig(AntiCheatType.BattlEye, Array.Empty<string>(), new[] { "BEDaisy" })).Object,
            MakeDrivers("BEDaisy").Object);

        var result = await detector.DetectRunningAsync();
        result.Should().ContainSingle().Which.Should().Be(AntiCheatType.BattlEye);
    }
}
