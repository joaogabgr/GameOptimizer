using FluentAssertions;
using GameOptimizer.Application.Drivers;
using GameOptimizer.Domain.Entities;
using GameOptimizer.Domain.Enums;
using Xunit;

namespace GameOptimizer.Application.Tests.Drivers;

public class DriverUpdateCorrelatorTests
{
    private static InstalledDriver Inst(string hwId, string? version, string name = "Device")
        => new(
            DeviceId: $"id-{name}",
            DeviceName: name,
            Category: DriverCategory.Display,
            HardwareId: hwId,
            Version: version,
            DriverDate: null,
            Provider: "Vendor",
            InfName: "oem.inf",
            IsSigned: true,
            ClassGuid: "{4d36e968-e325-11ce-bfc1-08002be10318}");

    private static AvailableDriverUpdate Upd(string hwId, string version, string id = "u")
        => new(id, hwId, $"Update {version}", version, null, "Vendor",
               DriverUpdateSource.WindowsUpdate, 0, true);

    [Fact]
    public void NormalizeHardwareId_truncaSubsysERev()
    {
        DriverUpdateCorrelator.NormalizeHardwareId("PCI\\VEN_10DE&DEV_1F82&SUBSYS_ABCD1043&REV_A1")
            .Should().Be("PCI\\VEN_10DE&DEV_1F82");
    }

    [Fact]
    public void NormalizeHardwareId_caseInsensitive()
    {
        DriverUpdateCorrelator.NormalizeHardwareId("pci\\ven_10de&dev_1f82")
            .Should().Be("PCI\\VEN_10DE&DEV_1F82");
    }

    [Theory]
    [InlineData(null, "0.0")]
    [InlineData("", "0.0")]
    [InlineData("1.2.3.4", "1.2.3.4")]
    [InlineData("v1.2", "1.2")]
    [InlineData("lixo", "0.0")]
    public void ParseVersion_toleraFormatos(string? raw, string expected)
    {
        DriverUpdateCorrelator.ParseVersion(raw).ToString().Should().Be(expected);
    }

    [Fact]
    public void Correlate_marcaOutdatedQuandoVersaoMaior()
    {
        var installed = new[] { Inst("PCI\\VEN_10DE&DEV_1F82&SUBSYS_X&REV_A1", "536.40.0.0") };
        var updates = new[] { Upd("PCI\\VEN_10DE&DEV_1F82", "551.86.0.0") };

        var result = DriverUpdateCorrelator.Correlate(installed, updates);

        result.Should().HaveCount(1);
        result[0].State.Should().Be(DriverUpdateState.Outdated);
        result[0].Update.Should().NotBeNull();
        result[0].Update!.NewVersion.Should().Be("551.86.0.0");
    }

    [Fact]
    public void Correlate_marcaUpToDateQuandoVersaoIgualOuMenor()
    {
        var installed = new[] { Inst("PCI\\VEN_10DE&DEV_1F82", "551.86.0.0") };
        var updates = new[] { Upd("PCI\\VEN_10DE&DEV_1F82", "551.86.0.0") };

        var result = DriverUpdateCorrelator.Correlate(installed, updates);

        result[0].State.Should().Be(DriverUpdateState.UpToDate);
        result[0].Update.Should().BeNull("não expomos update quando já atualizado");
    }

    [Fact]
    public void Correlate_retornaUnknownSemUpdateCorrespondente()
    {
        var installed = new[] { Inst("USB\\VID_046D&PID_C52B", "1.0.0.0") };
        var updates = Array.Empty<AvailableDriverUpdate>();

        var result = DriverUpdateCorrelator.Correlate(installed, updates);

        result[0].State.Should().Be(DriverUpdateState.Unknown);
        result[0].Update.Should().BeNull();
    }

    [Fact]
    public void Correlate_escolheMaiorVersaoEntreMultiplosCandidatos()
    {
        var installed = new[] { Inst("PCI\\VEN_8086&DEV_A123", "22.40.0.0") };
        var updates = new[]
        {
            Upd("PCI\\VEN_8086&DEV_A123", "22.60.0.0", "u1"),
            Upd("PCI\\VEN_8086&DEV_A123", "23.80.0.0", "u2"),
            Upd("PCI\\VEN_8086&DEV_A123", "23.10.0.0", "u3"),
        };

        var result = DriverUpdateCorrelator.Correlate(installed, updates);

        result[0].Update!.UpdateId.Should().Be("u2");
        result[0].Update!.NewVersion.Should().Be("23.80.0.0");
    }
}
