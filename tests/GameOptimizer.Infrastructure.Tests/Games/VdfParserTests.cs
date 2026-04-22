using FluentAssertions;
using GameOptimizer.Infrastructure.Games;
using Xunit;

namespace GameOptimizer.Infrastructure.Tests.Games;

public class VdfParserTests
{
    [Fact]
    public void Parse_libraryfolders_leTodosOsPaths()
    {
        const string vdf = """
            "libraryfolders"
            {
                "0"
                {
                    "path"    "C:\\Program Files (x86)\\Steam"
                    "label"   ""
                }
                "1"
                {
                    "path"    "D:\\SteamLibrary"
                    "label"   ""
                }
            }
            """;

        var parsed = VdfParser.Parse(vdf);
        parsed.Children["libraryfolders"].Children["0"].Values["path"]
            .Should().Be(@"C:\Program Files (x86)\Steam");
        parsed.Children["libraryfolders"].Children["1"].Values["path"]
            .Should().Be(@"D:\SteamLibrary");
    }

    [Fact]
    public void Parse_appmanifest_leInstalldir()
    {
        const string vdf = """
            "AppState"
            {
                "appid"       "730"
                "name"        "Counter-Strike 2"
                "installdir"  "Counter-Strike Global Offensive"
            }
            """;

        var parsed = VdfParser.Parse(vdf);
        parsed.GetValue("AppState", "installdir").Should().Be("Counter-Strike Global Offensive");
        parsed.GetValue("AppState", "appid").Should().Be("730");
    }

    [Fact]
    public void Parse_suportaComentariosDeLinha()
    {
        const string vdf = """
            // comentário no topo
            "root"
            {
                "key"  "value" // comentário inline
            }
            """;

        var parsed = VdfParser.Parse(vdf);
        parsed.Children["root"].Values["key"].Should().Be("value");
    }

    [Fact]
    public void GetValue_retornaNullSePathInexistente()
    {
        var parsed = VdfParser.Parse(""" "k" "v" """);
        parsed.GetValue("inexistente").Should().BeNull();
        parsed.GetValue("a", "b", "c").Should().BeNull();
    }
}
