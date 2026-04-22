using FluentAssertions;
using GameOptimizer.Infrastructure.Games;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Games;

public class IniFileTests : IDisposable
{
    private readonly string _tempPath;

    public IniFileTests()
    {
        _tempPath = Path.Combine(Path.GetTempPath(), $"goini-{Guid.NewGuid():N}.ini");
    }

    [Fact]
    public void Get_leValoresExistentes()
    {
        File.WriteAllText(_tempPath, """
            [General]
            FrameRateLimit=60.000000
            Fullscreen=true

            [Video]
            VSync=false
            """);

        var ini = IniFile.Load(_tempPath);
        ini.Get("General", "FrameRateLimit").Should().Be("60.000000");
        ini.Get("Video", "VSync").Should().Be("false");
        ini.Get("General", "Inexistente").Should().BeNull();
    }

    [Fact]
    public async Task Set_atualizaValorExistenteSemCriarDuplicata()
    {
        File.WriteAllText(_tempPath, """
            [General]
            FrameRateLimit=60
            """);

        var ini = IniFile.Load(_tempPath);
        ini.Set("General", "FrameRateLimit", "240");
        await ini.SaveAsync(_tempPath);

        var saved = await File.ReadAllTextAsync(_tempPath);
        saved.Should().Contain("FrameRateLimit=240");
        saved.Should().NotContain("FrameRateLimit=60");
    }

    [Fact]
    public async Task Set_criaSectionQuandoNaoExiste()
    {
        File.WriteAllText(_tempPath, """
            [Existing]
            k=v
            """);

        var ini = IniFile.Load(_tempPath);
        ini.Set("NewSection", "key", "val");
        await ini.SaveAsync(_tempPath);

        var reloaded = IniFile.Load(_tempPath);
        reloaded.Get("NewSection", "key").Should().Be("val");
        reloaded.Get("Existing", "k").Should().Be("v");
    }

    [Fact]
    public async Task Load_arquivoInexistente_permitePopular()
    {
        var ini = IniFile.Load(_tempPath);
        ini.Set("Section", "key", "val");
        await ini.SaveAsync(_tempPath);

        File.Exists(_tempPath).Should().BeTrue();
        IniFile.Load(_tempPath).Get("Section", "key").Should().Be("val");
    }

    public void Dispose()
    {
        if (File.Exists(_tempPath))
        {
            File.Delete(_tempPath);
        }
    }
}
