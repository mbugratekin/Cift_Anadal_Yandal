namespace CapYandal.Web.Models;

// Yalnız bilinen sunum üreticisinin öneki gizlenir; kalıcı mesaj ve denetim izi değiştirilmez.
public static class SunumGorunumu
{
    public static string? GerekceMetni(string? text)
        => string.IsNullOrWhiteSpace(text) ? null : text;
    public static string BelgeAdi(string name)
    {
        if (name.Equals("CANLI_SENTETIK_DENEME.pdf", StringComparison.OrdinalIgnoreCase))
            return "ogrenci-ek-belgesi.pdf";
        // Yalnız bilinen sunum dosya adı; depo anahtarı, seri ve denetim kaydı değişmez.
        if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"\Akullanici-testi-900000[12][0-9]{2}-.+\.pdf\z")) return name;
        return name["kullanici-testi-".Length..]
            .Replace("tarayici-tam-surum", "belge-v2", StringComparison.Ordinal)
            .Replace("tarayici-yukleme", "belge-v1", StringComparison.Ordinal);
    }
    public static string BelgeSecimiAdi(string label)
    {
        var separator = label.LastIndexOf(" / ", StringComparison.Ordinal);
        return separator < 0 ? BelgeAdi(label) : label[..(separator + 3)] + BelgeAdi(label[(separator + 3)..]);
    }
    public static string SohbetMetni(string text) => text ?? "";
}
