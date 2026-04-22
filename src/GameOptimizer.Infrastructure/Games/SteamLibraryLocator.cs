using System.Runtime.Versioning;
using GameOptimizer.Infrastructure.Registry;

namespace GameOptimizer.Infrastructure.Games;

/// <summary>
/// Localiza o diretório de instalação de um jogo Steam pelo App ID.
/// Lê <c>HKCU\Software\Valve\Steam\SteamPath</c> e varre <c>libraryfolders.vdf</c>
/// nos diretórios de biblioteca secundários.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class SteamLibraryLocator
{
    private readonly IRegistryReader _registry;

    public SteamLibraryLocator(IRegistryReader registry) => _registry = registry;

    /// <summary>Diretório raiz do Steam ou null se não instalado.</summary>
    public string? GetSteamPath()
        => _registry.ReadString(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath")
           ?? _registry.ReadString(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");

    /// <summary>
    /// Retorna o install path do jogo cujo <paramref name="appId"/> bate, ou null.
    /// </summary>
    public string? FindGameInstallPath(string appId)
    {
        var steam = GetSteamPath();
        if (string.IsNullOrEmpty(steam))
        {
            return null;
        }

        foreach (var library in EnumerateLibraries(steam))
        {
            var manifestFile = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
            if (!File.Exists(manifestFile))
            {
                continue;
            }
            try
            {
                var manifest = VdfParser.Parse(File.ReadAllText(manifestFile));
                var installDir = manifest.GetValue("AppState", "installdir");
                if (!string.IsNullOrEmpty(installDir))
                {
                    var candidate = Path.Combine(library, "steamapps", "common", installDir);
                    if (Directory.Exists(candidate))
                    {
                        return candidate;
                    }
                }
            }
#pragma warning disable CA1031
            catch
#pragma warning restore CA1031
            {
                // manifest corrompido ou inacessível — segue pra próxima library.
            }
        }
        return null;
    }

    private static IEnumerable<string> EnumerateLibraries(string steamPath)
    {
        yield return steamPath;
        var libFile = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        if (!File.Exists(libFile))
        {
            yield break;
        }

        VdfParser.VdfNode parsed;
        try
        {
            parsed = VdfParser.Parse(File.ReadAllText(libFile));
        }
#pragma warning disable CA1031
        catch
#pragma warning restore CA1031
        {
            yield break;
        }

        if (!parsed.Children.TryGetValue("libraryfolders", out var root))
        {
            yield break;
        }

        foreach (var (_, entry) in root.Children)
        {
            if (entry.Values.TryGetValue("path", out var path) && Directory.Exists(path))
            {
                yield return path;
            }
        }
    }
}
