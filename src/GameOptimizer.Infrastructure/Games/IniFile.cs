using System.Text;

namespace GameOptimizer.Infrastructure.Games;

/// <summary>
/// Leitor/gravador minimalista de arquivos INI usados por Unreal Engine e similares.
/// Preserva ordem das linhas, comentários e linhas vazias. Case-insensitive para chaves.
/// </summary>
internal sealed class IniFile
{
    private readonly List<Section> _sections = new();

    private sealed class Section
    {
        public required string Header { get; init; } // incluindo colchetes ou string vazia para pré-header
        public List<string> Lines { get; } = new();
    }

    public static IniFile Load(string path)
    {
        var ini = new IniFile();
        if (!File.Exists(path))
        {
            ini._sections.Add(new Section { Header = string.Empty });
            return ini;
        }

        Section current = new() { Header = string.Empty };
        ini._sections.Add(current);
        foreach (var raw in File.ReadAllLines(path))
        {
            var trimmed = raw.Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                current = new Section { Header = trimmed };
                ini._sections.Add(current);
                continue;
            }
            current.Lines.Add(raw);
        }
        return ini;
    }

    public string? Get(string section, string key)
    {
        var sec = FindSection(section);
        if (sec is null)
        {
            return null;
        }
        foreach (var line in sec.Lines)
        {
            var trimmed = line.TrimStart();
            if (trimmed.StartsWith(';') || trimmed.StartsWith('#'))
            {
                continue;
            }
            var eq = trimmed.IndexOf('=', StringComparison.Ordinal);
            if (eq <= 0)
            {
                continue;
            }
            var name = trimmed[..eq].TrimEnd();
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
            {
                return trimmed[(eq + 1)..].Trim();
            }
        }
        return null;
    }

    public void Set(string section, string key, string value)
    {
        var sec = FindSection(section);
        if (sec is null)
        {
            sec = new Section { Header = $"[{section}]" };
            _sections.Add(sec);
        }

        for (var i = 0; i < sec.Lines.Count; i++)
        {
            var trimmed = sec.Lines[i].TrimStart();
            if (trimmed.StartsWith(';') || trimmed.StartsWith('#'))
            {
                continue;
            }
            var eq = trimmed.IndexOf('=', StringComparison.Ordinal);
            if (eq <= 0)
            {
                continue;
            }
            var name = trimmed[..eq].TrimEnd();
            if (string.Equals(name, key, StringComparison.OrdinalIgnoreCase))
            {
                sec.Lines[i] = $"{key}={value}";
                return;
            }
        }

        sec.Lines.Add($"{key}={value}");
    }

    public async Task SaveAsync(string path, CancellationToken ct = default)
    {
        var sb = new StringBuilder();
        foreach (var sec in _sections)
        {
            if (!string.IsNullOrEmpty(sec.Header))
            {
                sb.AppendLine(sec.Header);
            }
            foreach (var line in sec.Lines)
            {
                sb.AppendLine(line);
            }
        }
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        await File.WriteAllTextAsync(path, sb.ToString(), ct).ConfigureAwait(false);
    }

    private Section? FindSection(string name)
    {
        var header = $"[{name}]";
        return _sections.FirstOrDefault(s =>
            string.Equals(s.Header, header, StringComparison.OrdinalIgnoreCase));
    }
}
