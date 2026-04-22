using FluentAssertions;
using GameOptimizer.Infrastructure.Detectors;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class SsdTrimDetectorTests
{
    private const string SampleEnabled =
        "NTFS DisableDeleteNotify = 0   (Disabled)\r\n" +
        "ReFS DisableDeleteNotify = 0   (Disabled)\r\n";

    private const string SampleDisabled =
        "NTFS DisableDeleteNotify = 1   (Enabled)\r\n" +
        "ReFS DisableDeleteNotify is not currently set\r\n";

    [Fact]
    public void ParseBehavior_lêNtfsEReFsComTrimAtivo()
    {
        SsdTrimDetector.ParseBehavior(SampleEnabled, "NTFS").Should().Be(0);
        SsdTrimDetector.ParseBehavior(SampleEnabled, "ReFS").Should().Be(0);
    }

    [Fact]
    public void ParseBehavior_lêNtfsComoDesabilitado()
    {
        SsdTrimDetector.ParseBehavior(SampleDisabled, "NTFS").Should().Be(1);
    }

    [Fact]
    public void ParseBehavior_retornaNullQuandoAusente()
    {
        SsdTrimDetector.ParseBehavior(SampleDisabled, "ReFS").Should().BeNull();
    }

    [Fact]
    public void ParseBehavior_caseInsensitive()
    {
        SsdTrimDetector.ParseBehavior("ntfs DisableDeleteNotify = 0", "NTFS").Should().Be(0);
    }
}
