using System.Reflection;
using System.Text.Json;

namespace GameOptimizer.Infrastructure.Bloatware;

/// <summary>
/// Catálogo embedded de pacotes bloatware — whitelist estrita.
/// Remover qualquer pacote fora dessa lista requer editar <c>BloatwarePackages.json</c> +
/// recompilar (proteção contra remoção acidental de componentes essenciais).
/// </summary>
internal sealed class BloatwarePackageCatalog
{
    public sealed record CatalogEntry(string Id, string Pattern, string DisplayName, string Category);

    public IReadOnlyList<CatalogEntry> Entries { get; }

    public BloatwarePackageCatalog()
    {
        var assembly = typeof(BloatwarePackageCatalog).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(r => r.EndsWith("BloatwarePackages.json", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("BloatwarePackages.json não encontrado.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        using var doc = JsonDocument.Parse(stream);
        var list = new List<CatalogEntry>();
        foreach (var entry in doc.RootElement.GetProperty("packages").EnumerateArray())
        {
            list.Add(new CatalogEntry(
                entry.GetProperty("id").GetString() ?? string.Empty,
                entry.GetProperty("pattern").GetString() ?? string.Empty,
                entry.GetProperty("displayName").GetString() ?? string.Empty,
                entry.TryGetProperty("category", out var cat) ? cat.GetString() ?? "misc" : "misc"));
        }
        Entries = list;
    }

    public CatalogEntry? FindById(string id)
        => Entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
}
