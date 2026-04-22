using FluentAssertions;
using GameOptimizer.Infrastructure.Appliers;
using GameOptimizer.Infrastructure.Detectors;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class PowerPlanDetectorTests
{
    [Theory]
    [InlineData(
        "GUID do Esquema de Energia: 59d27ba8-8ae1-485e-a08e-33d1fa875464  (Desempenho Máximo)",
        "59d27ba8-8ae1-485e-a08e-33d1fa875464", "Desempenho Máximo")]
    [InlineData(
        "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)",
        "381b4222-f694-41f0-9685-ff5bb260df2e", "Balanced")]
    [InlineData(
        "Power Scheme GUID: e9a42b02-d5df-448d-aa00-03f14749eb61  (Ultimate Performance)",
        "e9a42b02-d5df-448d-aa00-03f14749eb61", "Ultimate Performance")]
    public void ParseActiveScheme_leGuidENome(string line, string expectedGuid, string expectedName)
    {
        var (guid, name) = PowerPlanDetector.ParseActiveScheme(line);
        guid.Should().Be(expectedGuid);
        name.Should().Be(expectedName);
    }

    [Theory]
    [InlineData("Ultimate Performance", true)]
    [InlineData("High Performance", true)]
    [InlineData("Desempenho Máximo", true)]
    [InlineData("Desempenho Maximo", true)] // sem acento
    [InlineData("Alto desempenho", true)]
    [InlineData("Maximum Performance", true)]
    [InlineData("Balanced", false)]
    [InlineData("Equilibrado", false)]
    [InlineData("Power Saver", false)]
    [InlineData("", false)]
    public void IsOptimalByName_casaNomesDeAltaPerformance(string name, bool expected)
        => PowerPlanDetector.IsOptimalByName(name).Should().Be(expected);

    [Fact]
    public void FindGuidWithOptimalName_identificaPlanoOemNoListOutput()
    {
        const string output =
            "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)\r\n" +
            "Power Scheme GUID: 59d27ba8-8ae1-485e-a08e-33d1fa875464  (Desempenho Máximo)\r\n" +
            "Power Scheme GUID: a1841308-3541-4fab-bc81-f71556f20b4a  (Economia de energia)\r\n";

        PowerPlanApplier.FindGuidWithOptimalName(output)
            .Should().Be("59d27ba8-8ae1-485e-a08e-33d1fa875464");
    }

    [Fact]
    public void FindGuidWithOptimalName_retornaNullSeNenhumPlanoOtimo()
    {
        const string output =
            "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Equilibrado)\r\n";

        PowerPlanApplier.FindGuidWithOptimalName(output).Should().BeNull();
    }
}
