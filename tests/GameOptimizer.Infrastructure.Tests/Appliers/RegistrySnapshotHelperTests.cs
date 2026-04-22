using FluentAssertions;
using GameOptimizer.Infrastructure.Appliers.Snapshot;
using GameOptimizer.Infrastructure.Registry;
using Moq;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class RegistrySnapshotHelperTests
{
    [Fact]
    public void CaptureDword_valorExistente_marcaExistedTrue()
    {
        var reader = new Mock<IRegistryReader>();
        reader.Setup(r => r.ReadDword(RegistryHive.CurrentUser, "k", "v")).Returns(42);

        var entry = RegistrySnapshotHelper.CaptureDword(reader.Object, RegistryHive.CurrentUser, "k", "v");

        entry.Existed.Should().BeTrue();
        entry.DwordValue.Should().Be(42);
        entry.Kind.Should().Be("DWord");
    }

    [Fact]
    public void CaptureDword_valorAusente_marcaExistedFalse()
    {
        var reader = new Mock<IRegistryReader>();
        reader.Setup(r => r.ReadDword(RegistryHive.CurrentUser, "k", "v")).Returns((int?)null);

        var entry = RegistrySnapshotHelper.CaptureDword(reader.Object, RegistryHive.CurrentUser, "k", "v");

        entry.Existed.Should().BeFalse();
    }

    [Fact]
    public void Restore_seNaoExistia_deletaValor()
    {
        var writer = new Mock<IRegistryWriter>();
        var entry = new RegistrySnapshotEntry("CurrentUser", "k", "v", "DWord", null, null, false);

        RegistrySnapshotHelper.Restore(writer.Object, entry);

        writer.Verify(w => w.DeleteValue(RegistryHive.CurrentUser, "k", "v"), Times.Once);
    }

    [Fact]
    public void Restore_seExistiaDword_escreveValor()
    {
        var writer = new Mock<IRegistryWriter>();
        var entry = new RegistrySnapshotEntry("CurrentUser", "k", "v", "DWord", 42, null, true);

        RegistrySnapshotHelper.Restore(writer.Object, entry);

        writer.Verify(w => w.WriteDword(RegistryHive.CurrentUser, "k", "v", 42), Times.Once);
    }

    [Fact]
    public void Restore_seExistiaString_escreveValor()
    {
        var writer = new Mock<IRegistryWriter>();
        var entry = new RegistrySnapshotEntry("CurrentUser", "k", "v", "String", null, "hello", true);

        RegistrySnapshotHelper.Restore(writer.Object, entry);

        writer.Verify(w => w.WriteString(RegistryHive.CurrentUser, "k", "v", "hello"), Times.Once);
    }
}
