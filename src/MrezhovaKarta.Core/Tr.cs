using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MrezhovaKarta.Core;

/// <summary>The messages built in code: Bulgarian and English stand next to each other, the other languages are in
/// i18n/*.json, section "messages", with the English text as the key ({0}, {1}… for the values).
/// Texts already saved in the history stay in the language they were written in.</summary>
public static partial class Tr
{
    private static Translation? _other;
    private static bool _bulgarian = true;

    /// <summary>Set by the program together with the window language.</summary>
    public static void Use(string code)
    {
        _other = code is "bg" or "en" ? null : Translation.Load(code);
        _bulgarian = code == "bg";
    }

    public static string T(string bg, string en) => _bulgarian ? bg : _other?.Messages.GetValueOrDefault(en) ?? en;

    public static string T(Message bg, Message en) =>
        _bulgarian ? bg.ToString() : _other?.Messages.GetValueOrDefault(en.Template) is { } t ? en.Fill(t) : en.ToString();

    /// <summary>An interpolated text that remembers where its values are.</summary>
    [InterpolatedStringHandler]
    public sealed partial class Message(int literalLength, int formattedCount)
    {
        private readonly StringBuilder _template = new(literalLength + 3 * formattedCount);
        private readonly List<string> _values = new(formattedCount);

        public string Template => _template.ToString();

        public void AppendLiteral(string s) => _template.Append(s);

        public void AppendFormatted<T>(T value, string? format = null)
        {
            _template.Append('{').Append(_values.Count).Append('}');
            _values.Add((value is IFormattable f ? f.ToString(format, null) : value?.ToString()) ?? "");
        }

        public string Fill(string template) =>
            Place().Replace(template, m => int.Parse(m.Groups[1].Value) is var i && i < _values.Count ? _values[i] : m.Value);

        public override string ToString() => Fill(Template);

        [GeneratedRegex(@"\{(\d{1,2})\}")]
        private static partial Regex Place();
    }
}

/// <summary>One i18n/*.json file: the texts of the windows (by key) and the messages built in code (by English text).</summary>
public sealed record Translation(Dictionary<string, string> Window, Dictionary<string, string> Messages)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static Translation Load(string code)
    {
        using var s = typeof(Translation).Assembly.GetManifestResourceStream($"i18n.{code}.json")
                      ?? throw new FileNotFoundException($"i18n/{code}.json");
        return JsonSerializer.Deserialize<Translation>(s, Json)!;
    }
}
