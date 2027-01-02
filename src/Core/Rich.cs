using System.Net;
using System.Text;
using System.Text.RegularExpressions;
namespace Govori.Core;

/// Оформление причёсанного текста: «## », «- », «1. » и **жирный**.
/// Программам с оформлением отдаётся HTML, остальным чистый текст без звёздочек и решёток.
static class Rich
{
    static readonly Regex Bold = new(@"\*\*(.+?)\*\*"), Number = new(@"^(\d+)\. (.*)$");

    public static bool Has(string md) => md.Contains("**") || md.Split('\n').Any(l => l.StartsWith("## ") || l.StartsWith("- ") || Number.IsMatch(l));

    public static string Plain(string md) => string.Join('\n', md.Split('\n').Select(l => Bold.Replace(l.StartsWith("## ") ? l[3..] : l, "$1")));

    static string Inline(string s) => Bold.Replace(WebUtility.HtmlEncode(s), "<b>$1</b>");

    public static string Html(string md)
    {
        var b = new StringBuilder(); string open = ""; var para = new List<string>();
        void Para() { if (para.Count > 0) b.Append("<p>").AppendJoin("<br>", para).Append("</p>"); para.Clear(); }
        void List(string tag, string start = "") { if (open == tag) return; if (open != "") b.Append($"</{open}>"); if (tag != "") b.Append($"<{tag}{start}>"); open = tag; }
        foreach (var l in md.Split('\n').Select(x => x.Trim()))
        {
            if (l.Length == 0) { Para(); continue; }   // пустая строка между пунктами список не разрывает
            if (l.StartsWith("- ")) { Para(); List("ul"); b.Append("<li>" + Inline(l[2..]) + "</li>"); }
            else if (Number.Match(l) is { Success: true } m) { Para(); List("ol", $" start=\"{m.Groups[1].Value}\""); b.Append("<li>" + Inline(m.Groups[2].Value) + "</li>"); }
            else if (l.StartsWith("## ")) { Para(); List(""); b.Append("<h3>" + Inline(l[3..]) + "</h3>"); }
            else { List(""); para.Add(Inline(l)); }
        }
        Para(); List("");
        return b.ToString();
    }

    /// Формат буфера «HTML Format»: в заголовке смещения в байтах UTF-8.
    public static string Clip(string md)
    {
        const string head = "Version:0.9\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string pre = "<html><body><!--StartFragment-->", post = "<!--EndFragment--></body></html>";
        int h = string.Format(head, 0, 0, 0, 0).Length, n = Encoding.UTF8.GetByteCount(Html(md));
        return string.Format(head, h, h + pre.Length + n + post.Length, h + pre.Length, h + pre.Length + n) + pre + Html(md) + post;
    }
}
