using FluentAssertions;
using GameOptimizer.Domain.Enums;
using GameOptimizer.Infrastructure.Drivers;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Drivers;

public class DriverCategoryClassifierTests
{
    [Theory]
    [InlineData("{4d36e968-e325-11ce-bfc1-08002be10318}", DriverCategory.Display)]
    [InlineData("{4d36e96c-e325-11ce-bfc1-08002be10318}", DriverCategory.Audio)]
    [InlineData("{4d36e972-e325-11ce-bfc1-08002be10318}", DriverCategory.Network)]
    [InlineData("{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}", DriverCategory.Bluetooth)]
    [InlineData("{36fc9e60-c465-11cf-8056-444553540000}", DriverCategory.Usb)]
    [InlineData("{4d36e979-e325-11ce-bfc1-08002be10318}", DriverCategory.Printer)]
    [InlineData("{4d36e96a-e325-11ce-bfc1-08002be10318}", DriverCategory.Storage)]
    [InlineData("{4d36e96f-e325-11ce-bfc1-08002be10318}", DriverCategory.Input)]
    public void Classify_mapeiaGuidsConhecidos(string guid, DriverCategory expected)
        => DriverCategoryClassifier.Classify(guid).Should().Be(expected);

    [Fact]
    public void Classify_aceitaGuidSemChaves()
        => DriverCategoryClassifier.Classify("4d36e968-e325-11ce-bfc1-08002be10318")
            .Should().Be(DriverCategory.Display);

    [Fact]
    public void Classify_eCaseInsensitive()
        => DriverCategoryClassifier.Classify("{4D36E968-E325-11CE-BFC1-08002BE10318}")
            .Should().Be(DriverCategory.Display);

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("{00000000-0000-0000-0000-000000000000}")]
    [InlineData("not-a-guid")]
    public void Classify_retornaOutherParaDesconhecidoOuVazio(string? guid)
        => DriverCategoryClassifier.Classify(guid).Should().Be(DriverCategory.Other);
}
