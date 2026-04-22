using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class StartupCleanupApplierTests
{
    private static readonly OptimizationRule Rule = new(
        "cleanup_startup", "x", "",
        RuleCategory.OperatingSystem, ImpactLevel.High, RiskLevel.Safe,
        true, false, false, Array.Empty<AntiCheatType>());

    private const string HkcuPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string HklmPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

    private static (Mock<IRegistryReader> reader, Mock<IRegistryWriter> writer) MakeMocks(
        params (RegistryHive Hive, string Path, string Name, string Data)[] entries)
    {
        var reader = new Mock<IRegistryReader>();
        var writer = new Mock<IRegistryWriter>();

        reader.Setup(r => r.KeyExists(It.IsAny<RegistryHive>(), It.IsAny<string>())).Returns(true);

        foreach (var loc in new[] { (RegistryHive.CurrentUser, HkcuPath), (RegistryHive.LocalMachine, HklmPath) })
        {
            var names = entries.Where(e => e.Hive == loc.Item1 && e.Path == loc.Item2)
                               .Select(e => e.Name).ToList();
            reader.Setup(r => r.GetValueNames(loc.Item1, loc.Item2)).Returns(names);
        }
        foreach (var e in entries)
        {
            reader.Setup(r => r.ReadString(e.Hive, e.Path, e.Name)).Returns(e.Data);
        }
        return (reader, writer);
    }

    [Fact]
    public async Task ApplyAsync_deletaApenasEntradasNoWhitelist()
    {
        var (reader, writer) = MakeMocks(
            (RegistryHive.CurrentUser, HkcuPath, "OneDriveSetup", "C:\\onedrive.exe"),
            (RegistryHive.CurrentUser, HkcuPath, "Spotify",       "C:\\spotify.exe"),
            (RegistryHive.CurrentUser, HkcuPath, "MyLegitApp",    "C:\\app.exe"));

        var applier = new StartupCleanupApplier(reader.Object, writer.Object);
        await applier.ApplyAsync(Rule);

        writer.Verify(w => w.DeleteValue(RegistryHive.CurrentUser, HkcuPath, "OneDriveSetup"), Times.Once);
        writer.Verify(w => w.DeleteValue(RegistryHive.CurrentUser, HkcuPath, "Spotify"), Times.Once);
        writer.Verify(w => w.DeleteValue(RegistryHive.CurrentUser, HkcuPath, "MyLegitApp"), Times.Never);
    }

    [Fact]
    public async Task CaptureSnapshotAsync_preservaDadosParaRevert()
    {
        var (reader, writer) = MakeMocks(
            (RegistryHive.CurrentUser, HkcuPath, "Discord", "C:\\discord.exe"));

        var applier = new StartupCleanupApplier(reader.Object, writer.Object);
        var snapshot = await applier.CaptureSnapshotAsync(Rule);

        snapshot.Should().Contain("Discord");
        snapshot.Should().Contain("C:\\\\discord.exe"); // JSON escape
    }

    [Fact]
    public async Task RevertAsync_restauraValoresCapturados()
    {
        var (reader, writer) = MakeMocks(
            (RegistryHive.CurrentUser, HkcuPath, "OneDriveSetup", "C:\\onedrive.exe"));

        var applier = new StartupCleanupApplier(reader.Object, writer.Object);
        var snapshot = await applier.CaptureSnapshotAsync(Rule);
        await applier.RevertAsync(Rule, snapshot);

        writer.Verify(w => w.WriteString(
            RegistryHive.CurrentUser, HkcuPath, "OneDriveSetup", "C:\\onedrive.exe"), Times.Once);
    }

    [Fact]
    public void IsInformational_eFalse()
    {
        var (reader, writer) = MakeMocks();
        GameOptimizer.Domain.Abstractions.IRuleApplier applier =
            new StartupCleanupApplier(reader.Object, writer.Object);
        applier.IsInformational.Should().BeFalse();
    }
}
