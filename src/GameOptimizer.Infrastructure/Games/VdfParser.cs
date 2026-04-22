namespace GameOptimizer.Infrastructure.Games;

/// <summary>
/// Parser minimalista para Valve KeyValues (VDF), suficiente para ler
/// <c>libraryfolders.vdf</c> e <c>appmanifest_*.acf</c>. Não cobre todos os edge cases,
/// mas suporta strings entre aspas, nested objects e comentários simples.
/// </summary>
internal static class VdfParser
{
    public sealed class VdfNode
    {
        public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, VdfNode> Children { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? GetValue(params string[] path)
        {
            VdfNode cur = this;
            for (var i = 0; i < path.Length - 1; i++)
            {
                if (!cur.Children.TryGetValue(path[i], out var next))
                {
                    return null;
                }
                cur = next;
            }
            return cur.Values.TryGetValue(path[^1], out var v) ? v : null;
        }
    }

    public static VdfNode Parse(string text)
    {
        var root = new VdfNode();
        var stack = new Stack<VdfNode>();
        stack.Push(root);

        var i = 0;
        string? pendingKey = null;
        while (i < text.Length)
        {
            var c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }
                continue;
            }
            if (c == '{')
            {
                if (pendingKey is null)
                {
                    throw new FormatException("VDF: '{' sem chave");
                }
                var child = new VdfNode();
                stack.Peek().Children[pendingKey] = child;
                stack.Push(child);
                pendingKey = null;
                i++;
                continue;
            }
            if (c == '}')
            {
                stack.Pop();
                i++;
                continue;
            }
            if (c == '"')
            {
                var token = ReadQuoted(text, ref i);
                if (pendingKey is null)
                {
                    pendingKey = token;
                }
                else
                {
                    stack.Peek().Values[pendingKey] = token;
                    pendingKey = null;
                }
                continue;
            }
            // Token não entre aspas (raro em VDFs Steam modernos, mas resistente)
            var raw = ReadBareToken(text, ref i);
            if (pendingKey is null)
            {
                pendingKey = raw;
            }
            else
            {
                stack.Peek().Values[pendingKey] = raw;
                pendingKey = null;
            }
        }

        return root;
    }

    private static string ReadQuoted(string s, ref int i)
    {
        i++; // skip opening quote
        var start = i;
        var sb = new System.Text.StringBuilder();
        while (i < s.Length)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                sb.Append(s[i + 1]);
                i += 2;
                continue;
            }
            if (s[i] == '"')
            {
                i++;
                return sb.ToString();
            }
            sb.Append(s[i]);
            i++;
        }
        return s[start..];
    }

    private static string ReadBareToken(string s, ref int i)
    {
        var start = i;
        while (i < s.Length && !char.IsWhiteSpace(s[i]) && s[i] != '"' && s[i] != '{' && s[i] != '}')
        {
            i++;
        }
        return s[start..i];
    }
}
