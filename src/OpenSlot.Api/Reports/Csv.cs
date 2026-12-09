using System.Globalization;
using System.Text;

namespace OpenSlot.Api.Reports;

/// <summary>
/// RAP-04: Excel'in Türkçe ayarlarıyla doğrudan açılan CSV: UTF-8 BOM (Türkçe karakterler bozulmaz),
/// ';' ayırıcı ve virgüllü ondalık. Müşteri adı gibi kullanıcı verisi "=", "+", "-", "@" ile başlıyorsa
/// başına ' eklenir: dosya Excel'de açılınca formül olarak çalıştırılmaz (CSV/formül enjeksiyonu).
/// </summary>
public sealed class Csv
{
    public static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private readonly StringBuilder _sb = new();

    public Csv Row(params object?[] cells)
    {
        _sb.AppendJoin(';', cells.Select(Format));
        _sb.Append("\r\n");
        return this;
    }

    public static string Format(object? value) => value switch
    {
        null => "",
        string s => Quote(Neutralize(s)),
        DateTime d => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        double v => v.ToString("0.##", Tr),
        decimal v => v.ToString("0.##", Tr),
        IFormattable f => f.ToString(null, Tr),
        _ => Quote(Neutralize(value.ToString() ?? ""))
    };

    /// <summary>Oran (0..1) → yüzde sayısı ("85,3"); boşsa boş hücre.</summary>
    public static double? Percent(double? rate) => rate is { } r ? Math.Round(r * 100, 1) : null;

    internal static string Neutralize(string s) =>
        s.Length > 0 && s[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + s : s;

    private static string Quote(string s) =>
        s.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    public byte[] ToBytes() => Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(_sb.ToString())).ToArray();
    public override string ToString() => _sb.ToString();
}
