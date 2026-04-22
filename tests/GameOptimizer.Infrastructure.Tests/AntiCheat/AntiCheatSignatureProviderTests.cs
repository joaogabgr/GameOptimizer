using System.Text;
using FluentAssertions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.AntiCheat;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.AntiCheat;

public class AntiCheatSignatureProviderTests
{
    [Fact]
    public void Parse_arquivoJsonCompleto_retornaTodasSignatures()
    {
        const string json = """
            {
              "signatures": [
                {
                  "type": "Vanguard",
                  "displayName": "Riot Vanguard",
                  "kernelLevel": true,
                  "games": ["Valorant"],
                  "processes": ["vgc", "vgtray"],
                  "drivers": ["vgk"],
                  "notes": "kernel"
                }
              ]
            }
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var list = EmbeddedAntiCheatSignatureProvider.Parse(stream);

        list.Should().ContainSingle();
        list[0].Type.Should().Be(AntiCheatType.Vanguard);
        list[0].Processes.Should().BeEquivalentTo(new[] { "vgc", "vgtray" });
        list[0].Drivers.Should().BeEquivalentTo(new[] { "vgk" });
        list[0].KernelLevel.Should().BeTrue();
    }

    [Fact]
    public void Parse_arraysVazios_naoExplode()
    {
        const string json = """
            {
              "signatures": [
                { "type": "Vac", "displayName": "VAC", "kernelLevel": false,
                  "games": [], "processes": [], "drivers": [] }
              ]
            }
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var list = EmbeddedAntiCheatSignatureProvider.Parse(stream);

        list.Should().ContainSingle();
        list[0].Processes.Should().BeEmpty();
        list[0].Drivers.Should().BeEmpty();
        list[0].Notes.Should().BeEmpty();
    }

    [Fact]
    public void Provider_embutido_carregaDoAssembly()
    {
        var provider = new EmbeddedAntiCheatSignatureProvider();
        var all = provider.GetAll();
        all.Should().NotBeEmpty();
        all.Should().Contain(s => s.Type == AntiCheatType.Vanguard);
        all.Should().Contain(s => s.Type == AntiCheatType.Ricochet);
    }
}
