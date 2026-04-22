using FluentAssertions;
using GameOptimizer.Infrastructure.Detectors;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Detectors;

public class NetshTcpGlobalProbeTests
{
    private const string SampleOutput = """

        TCP Global Parameters
        ----------------------------------------------
        Receive-Side Scaling State          : enabled
        Receive Segment Coalescing State    : enabled
        RFC 1323 Timestamps                 : disabled
        Initial RTO                         : 1000
        Receive Window Auto-Tuning Level    : normal
        """;

    [Theory]
    [InlineData("Receive Segment Coalescing State", "enabled")]
    [InlineData("RFC 1323 Timestamps", "disabled")]
    [InlineData("Initial RTO", "1000")]
    public void ParseOutput_extraiHeaderValuePairs(string header, string expected)
    {
        var map = NetshTcpGlobalProbe.ParseOutput(SampleOutput)
            .ToDictionary(p => p.Header, p => p.Value, StringComparer.OrdinalIgnoreCase);
        map.Should().ContainKey(header).WhoseValue.Should().Be(expected);
    }

    [Fact]
    public void ParseOutput_ignoraLinhasSemDoisPontos()
    {
        var pairs = NetshTcpGlobalProbe.ParseOutput("TCP Global Parameters\n---\nheader: value\n").ToList();
        pairs.Should().ContainSingle().Which.Should().Be(("header", "value"));
    }

    [Fact]
    public void ParseOutput_ignoraEntradaVazia()
    {
        NetshTcpGlobalProbe.ParseOutput(string.Empty).Should().BeEmpty();
    }
}
