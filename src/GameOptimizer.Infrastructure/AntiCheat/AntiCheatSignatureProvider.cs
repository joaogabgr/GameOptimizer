using System.Reflection;
using System.Text.Json;
using GameOptimizer.Domain.Enums;

namespace GameOptimizer.Infrastructure.AntiCheat;

public interface IAntiCheatSignatureProvider
{
    IReadOnlyList<AntiCheatSignature> GetAll();
}

/// <summary>
/// Carrega assinaturas de <c>AntiCheatSignatures.json</c> embedido no assembly de Infrastructure.
/// Cache singleton — leitura única no boot.
/// </summary>
public sealed class EmbeddedAntiCheatSignatureProvider : IAntiCheatSignatureProvider
{
    private readonly Lazy<IReadOnlyList<AntiCheatSignature>> _signatures;

    public EmbeddedAntiCheatSignatureProvider()
    {
        _signatures = new Lazy<IReadOnlyList<AntiCheatSignature>>(LoadEmbedded);
    }

    public IReadOnlyList<AntiCheatSignature> GetAll() => _signatures.Value;

    private static IReadOnlyList<AntiCheatSignature> LoadEmbedded()
    {
        var assembly = typeof(EmbeddedAntiCheatSignatureProvider).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .FirstOrDefault(r => r.EndsWith("AntiCheatSignatures.json", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Resource AntiCheatSignatures.json não encontrado.");

        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        return Parse(stream);
    }

    internal static IReadOnlyList<AntiCheatSignature> Parse(Stream stream)
    {
        using var doc = JsonDocument.Parse(stream);
        var list = new List<AntiCheatSignature>();
        foreach (var entry in doc.RootElement.GetProperty("signatures").EnumerateArray())
        {
            var type = Enum.Parse<AntiCheatType>(entry.GetProperty("type").GetString()!, ignoreCase: true);
            list.Add(new AntiCheatSignature(
                type,
                entry.GetProperty("displayName").GetString() ?? type.ToString(),
                entry.GetProperty("kernelLevel").GetBoolean(),
                GetStringArray(entry, "games"),
                GetStringArray(entry, "processes"),
                GetStringArray(entry, "drivers"),
                entry.TryGetProperty("notes", out var notes) ? notes.GetString() ?? "" : ""));
        }
        return list;
    }

    private static IReadOnlyList<string> GetStringArray(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }
        return arr.EnumerateArray().Select(e => e.GetString() ?? string.Empty).Where(s => s.Length > 0).ToList();
    }
}
