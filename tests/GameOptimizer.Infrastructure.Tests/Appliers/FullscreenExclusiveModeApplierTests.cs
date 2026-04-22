using FluentAssertions;
using GameOptimizer.Infrastructure.Appliers;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Appliers;

public class FullscreenExclusiveModeApplierTests
{
    [Fact]
    public void MergeFlags_quandoVazio_retornaApenasFlagPadrao()
        => FullscreenExclusiveModeApplier.MergeFlags(string.Empty)
            .Should().Be("~ DISABLEDXMAXIMIZEDWINDOWEDMODE");

    [Fact]
    public void MergeFlags_quandoJaContemFlag_naoDuplica()
    {
        var existing = "~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE";
        FullscreenExclusiveModeApplier.MergeFlags(existing).Should().Be(existing);
    }

    [Fact]
    public void MergeFlags_preservaFlagsExistentesEAdiciona()
    {
        var existing = "~ HIGHDPIAWARE";
        FullscreenExclusiveModeApplier.MergeFlags(existing)
            .Should().Be("~ HIGHDPIAWARE DISABLEDXMAXIMIZEDWINDOWEDMODE");
    }

    [Fact]
    public void MergeFlags_caseInsensitive_reconheceFlagExistente()
    {
        var existing = "~ disabledxmaximizedwindowedmode";
        FullscreenExclusiveModeApplier.MergeFlags(existing).Should().Be(existing);
    }
}
