using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenSlot.Api.Notifications;

/// <summary>E-postanın üst kısmında görünen ad ve vurgu rengi: işletme e-postalarında işletmenin kendisi, diğerlerinde OpenSlot.</summary>
public record EmailBrand(string Name, string Color)
{
    public static readonly EmailBrand OpenSlot = new("OpenSlot", "#6D28D9");
}

/// <summary>
/// Düz metin bildirimi HTML e-postaya döker. Metnin kendisi değişmez (işletmenin panelden yazdığı şablonlar dahil);
/// yalnızca biçim çıkarılır:
/// <list type="bullet">
/// <item>boş satırla ayrılan her blok bir paragraftır; "Merhaba …" ile başlayan ilk blok selamlamadır,</item>
/// <item>tümü "Etiket: değer" olan satırlar (en az iki) ayrıntı tablosu olur,</item>
/// <item>tek başına duran bağlantı düğme olur (altında düz hâli de yazılır),</item>
/// <item>son blok yalnızca işletmenin adıysa imza olarak gösterilir.</item>
/// </list>
/// E-posta programları için: yalnızca tablolar ve satır içi stiller, dış görsel ve yazı tipi yok. Metin her zaman
/// HTML olarak kodlanır; işletmenin yazdığı metin biçimlendirme ya da betik olarak çalışmaz.
/// </summary>
public static partial class EmailHtml
{
    private const string Ink = "#262433";
    private const string Muted = "#6b6880";
    private const string Line = "#e7e5ef";
    private const string Page = "#f4f3f8";
    private const string Soft = "#f8f7fb";
    private const string Font = "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif";
    private static readonly CultureInfo Tr = new("tr-TR");

    public static string Render(EmailBrand brand, string? subject, string body)
    {
        var color = HexColor().IsMatch(brand.Color) ? brand.Color : EmailBrand.OpenSlot.Color;
        var onColor = IsLight(color) ? Ink : "#ffffff";
        var name = brand.Name.Trim().Length > 0 ? brand.Name.Trim() : EmailBrand.OpenSlot.Name;
        var isPlatform = name == EmailBrand.OpenSlot.Name;

        var blocks = BlankLine().Split(body.Replace("\r\n", "\n").Trim())
            .Select(b => b.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList())
            .Where(b => b.Count > 0).ToList();

        var content = new StringBuilder();
        string? preheader = null;
        for (var i = 0; i < blocks.Count; i++)
        {
            var lines = blocks[i];
            var single = lines.Count == 1 ? lines[0] : null;

            if (i == 0 && lines[0].StartsWith("Merhaba", StringComparison.OrdinalIgnoreCase) && lines.Count == 1)
                content.Append($"<p style=\"margin:0 0 16px;font-size:20px;line-height:28px;font-weight:700;color:{Ink}\">{E(single!)}</p>");
            else if (single is not null && StandaloneUrl().IsMatch(single))
                content.Append(Button(single, color, onColor));
            else if (lines.Count >= 2 && lines.All(l => DetailLine().IsMatch(l)))
                content.Append(Details(lines));
            else if (i == blocks.Count - 1 && i > 0 && single is not null && single == name)
                content.Append($"<p style=\"margin:24px 0 0;font-size:15px;line-height:22px;font-weight:600;color:{Ink}\">{E(single)}</p>");
            else
            {
                preheader ??= string.Join(" ", lines);
                content.Append($"<p style=\"margin:0 0 16px;font-size:15px;line-height:24px;color:{Ink}\">{string.Join("<br>", lines.Select(Linkify))}</p>");
            }
        }

        var initial = name[..1].ToUpper(Tr);
        var footer = isPlatform
            ? "Bu e-posta OpenSlot tarafından gönderildi."
            : $"Bu e-posta {E(name)} adına OpenSlot randevu sistemiyle gönderildi.";
        if (preheader is { Length: > 110 }) preheader = preheader[..110].TrimEnd() + "…";

        return $"""
            <!doctype html>
            <html lang="tr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <meta name="color-scheme" content="light"><meta name="supported-color-schemes" content="light"><title>{E(subject ?? name)}</title></head>
            <body style="margin:0;padding:0;background:{Page};-webkit-text-size-adjust:100%">
            <div style="display:none;max-height:0;overflow:hidden;opacity:0;color:{Page}">{E(preheader ?? "")}</div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{Page}" style="background:{Page}"><tr><td align="center" style="padding:32px 12px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:560px;font-family:{Font}">
            <tr><td style="padding:0 4px 16px">
            <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>
            <td width="36" height="36" align="center" valign="middle" bgcolor="{color}" style="width:36px;height:36px;background:{color};border-radius:10px;font-size:17px;font-weight:700;color:{onColor};font-family:{Font}">{E(initial)}</td>
            <td style="padding-left:10px;font-size:17px;font-weight:700;color:{Ink};font-family:{Font}">{E(name)}</td>
            </tr></table>
            </td></tr>
            <tr><td bgcolor="#ffffff" style="background:#ffffff;border:1px solid {Line};border-radius:16px;padding:32px 28px 28px">
            {content}
            </td></tr>
            <tr><td style="padding:20px 8px 0;text-align:center;font-size:12px;line-height:18px;color:{Muted};font-family:{Font}">{footer}</td></tr>
            </table>
            </td></tr></table>
            </body></html>
            """;
    }

    private static string Button(string url, string color, string onColor)
    {
        var href = E(url);
        return $"""
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0 12px"><tr>
            <td bgcolor="{color}" style="background:{color};border-radius:10px">
            <a href="{href}" target="_blank" style="display:inline-block;padding:13px 26px;font-size:15px;font-weight:700;color:{onColor};text-decoration:none;font-family:{Font}">{ButtonLabel(url)}</a>
            </td></tr></table>
            <p style="margin:0 0 20px;font-size:12px;line-height:18px;color:{Muted}">Düğme çalışmazsa bu bağlantıyı tarayıcınıza yapıştırın:<br><a href="{href}" target="_blank" style="color:{Muted};word-break:break-all">{href}</a></p>
            """;
    }

    private static string ButtonLabel(string url) =>
        url.Contains("/dogrula/") ? "Kaydı tamamla"
        : url.Contains("/sifre-yenile/") ? "Şifreyi yenile"
        : url.Contains("/degerlendir") || url.Contains("/d#") ? "Değerlendir"
        : url.Contains("/bekleme") || url.Contains("/b#") ? "Randevuyu onayla"
        : url.Contains("/panel/#/admin") ? "Panelde aç"
        : url.Contains("/panel") ? "Panele giriş yap"
        : "Bağlantıyı aç";

    private static string Details(List<string> lines)
    {
        var rows = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            var m = DetailLine().Match(lines[i]);
            var border = i == 0 ? "" : $"border-top:1px solid {Line};";
            rows.Append($"<tr><td style=\"{border}padding:10px 16px;font-size:13px;line-height:20px;color:{Muted};white-space:nowrap;vertical-align:top\">{E(m.Groups[1].Value.Trim())}</td>"
                        + $"<td style=\"{border}padding:10px 16px 10px 0;font-size:14px;line-height:20px;font-weight:600;color:{Ink};vertical-align:top\">{Linkify(m.Groups[2].Value.Trim())}</td></tr>");
        }
        return $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" border=\"0\" bgcolor=\"{Soft}\" style=\"margin:4px 0 20px;background:{Soft};border:1px solid {Line};border-radius:12px\">{rows}</table>";
    }

    /// <summary>Metni kodlar, içindeki http(s) bağlantılarını tıklanır yapar.</summary>
    private static string Linkify(string text)
    {
        var sb = new StringBuilder();
        var last = 0;
        foreach (Match m in InlineUrl().Matches(text))
        {
            var url = m.Value.TrimEnd('.', ',', ';', ':', ')', '!', '?');
            sb.Append(E(text[last..m.Index]));
            sb.Append($"<a href=\"{E(url)}\" target=\"_blank\" style=\"color:inherit;text-decoration:underline\">{E(url)}</a>");
            last = m.Index + url.Length;
        }
        sb.Append(E(text[last..]));
        return sb.ToString();
    }

    /// <summary>HTML kodlaması. WebUtility.HtmlEncode Türkçe harfleri de (ö → &amp;#246;) kodlar; burada yalnızca gerekenler.</summary>
    private static string E(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");

    private static bool IsLight(string hex)
    {
        double Channel(int i)
        {
            var c = int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber) / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
        var l = 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
        // Koyu yazı (Ink, parlaklık ~0,02) beyaz yazıdan daha karşıtsa renk açıktır.
        return (l + 0.05) / 0.07 > 1.05 / (l + 0.05);
    }

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}$")] private static partial Regex HexColor();
    [GeneratedRegex(@"\n[ \t]*\n")] private static partial Regex BlankLine();
    [GeneratedRegex(@"^https?://\S+$")] private static partial Regex StandaloneUrl();
    [GeneratedRegex(@"https?://[^\s<>""]+")] private static partial Regex InlineUrl();
    [GeneratedRegex(@"^([^:]{1,30}):\s+(\S.*)$")] private static partial Regex DetailLine();
}
