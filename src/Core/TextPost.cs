using System.Text.RegularExpressions;
namespace Govori.Core;

static class TextPost
{
    const RegexOptions O = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    static readonly Regex Para = new(@"[ ,;]*(?<![\p{L}\d])(новый абзац|new paragraph)(?![\p{L}\d])[.,;!]?\s*", O);
    static readonly Regex Line = new(@"[ ,;]*(?<![\p{L}\d])(новая строка|с новой строки|new line)(?![\p{L}\d])[.,;!]?\s*", O);

    public static string Apply(string t, Settings s)
    {
        t = t.Trim();
        foreach (var r in s.Replacements)
        {
            if (string.IsNullOrWhiteSpace(r.From)) continue;
            var from = Regex.Escape(r.From.Trim()).Replace(@"\ ", @"[\s-]+");
            t = Regex.Replace(t, $@"(?<![\p{{L}}\d]){from}(?![\p{{L}}\d])", _ => r.To.Trim(), O);
        }
        if (s.VoiceCommands)
        {
            t = Para.Replace(t, "\n\n");
            t = Line.Replace(t, "\n");
            t = Regex.Replace(t, @"(?<=\n)\p{Ll}", m => m.Value.ToUpperInvariant());
        }
        return t;
    }
}
