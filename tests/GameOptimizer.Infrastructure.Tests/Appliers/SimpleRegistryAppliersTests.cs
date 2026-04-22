using FluentAssertions;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Registry;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

/// <summary>
/// Validação dos 4 appliers simples que apenas setam DWORDs:
/// AppsBackground, WinUpdateP2pOff, GameModeOn, XboxGameBarOff.
/// Cobre: snapshot captura estado atual, apply escreve valor correto,
/// revert restaura (ou deleta se não existia).
/// </summary>
public class SimpleRegistryAppliersTests
{
    private static readonly OptimizationRule AnyRule = new(
        "x", "x", "", RuleCategory.OperatingSystem,
        ImpactLevel.Medium, RiskLevel.Safe,
        true, false, false, Array.Empty<AntiCheatType>());

    [Fact]
    public async Task AppsBackground_apply_escrevePolicyEUserFlag()
    {
        var reader = new Mock<IRegistryReader>();
        var writer = new Mock<IRegistryWriter>();
        var applier = new AppsBackgroundApplier(reader.Object, writer.Object);

        await applier.ApplyAsync(AnyRule);

        writer.Verify(w => w.WriteDword(RegistryHive.LocalMachine,
            AppsBackgroundApplier.PolicyKey, AppsBackgroundApplier.PolicyValue, 2), Times.Once);
        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            AppsBackgroundApplier.UserKey, AppsBackgroundApplier.UserValue, 1), Times.Once);
    }

    [Fact]
    public async Task AppsBackground_revert_restauraValoresCapturados()
    {
        var reader = new Mock<IRegistryReader>();
        reader.Setup(r => r.ReadDword(RegistryHive.LocalMachine,
            AppsBackgroundApplier.PolicyKey, AppsBackgroundApplier.PolicyValue)).Returns(1);
        reader.Setup(r => r.ReadDword(RegistryHive.CurrentUser,
            AppsBackgroundApplier.UserKey, AppsBackgroundApplier.UserValue)).Returns((int?)null);
        var writer = new Mock<IRegistryWriter>();
        var applier = new AppsBackgroundApplier(reader.Object, writer.Object);

        var snapshot = await applier.CaptureSnapshotAsync(AnyRule);
        await applier.RevertAsync(AnyRule, snapshot);

        writer.Verify(w => w.WriteDword(RegistryHive.LocalMachine,
            AppsBackgroundApplier.PolicyKey, AppsBackgroundApplier.PolicyValue, 1), Times.Once);
        writer.Verify(w => w.DeleteValue(RegistryHive.CurrentUser,
            AppsBackgroundApplier.UserKey, AppsBackgroundApplier.UserValue), Times.Once);
    }

    [Fact]
    public async Task WinUpdateP2pOff_apply_escreveZero()
    {
        var reader = new Mock<IRegistryReader>();
        var writer = new Mock<IRegistryWriter>();
        var applier = new WinUpdateP2pOffApplier(reader.Object, writer.Object);

        await applier.ApplyAsync(AnyRule);

        writer.Verify(w => w.WriteDword(RegistryHive.LocalMachine,
            WinUpdateP2pOffApplier.KeyPath, WinUpdateP2pOffApplier.ValueName, 0), Times.Once);
    }

    [Fact]
    public async Task GameModeOn_apply_escreveAmbasChaves()
    {
        var reader = new Mock<IRegistryReader>();
        var writer = new Mock<IRegistryWriter>();
        var applier = new GameModeOnApplier(reader.Object, writer.Object);

        await applier.ApplyAsync(AnyRule);

        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            GameModeOnApplier.KeyPath, GameModeOnApplier.AutoEnabled, 1), Times.Once);
        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            GameModeOnApplier.KeyPath, GameModeOnApplier.AllowAuto, 1), Times.Once);
    }

    [Fact]
    public async Task XboxGameBarOff_apply_zeraTresFlags()
    {
        var reader = new Mock<IRegistryReader>();
        var writer = new Mock<IRegistryWriter>();
        var applier = new XboxGameBarOffApplier(reader.Object, writer.Object);

        await applier.ApplyAsync(AnyRule);

        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.GameBarKey, XboxGameBarOffApplier.UseNexusKey, 0), Times.Once);
        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.GameDvrKey, XboxGameBarOffApplier.AppCaptureEnabled, 0), Times.Once);
        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser,
            XboxGameBarOffApplier.SystemGameConfigKey, XboxGameBarOffApplier.GameDvrEnabled, 0), Times.Once);
    }
}
