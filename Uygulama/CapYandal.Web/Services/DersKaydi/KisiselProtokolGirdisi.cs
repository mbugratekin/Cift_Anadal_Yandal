using System.Globalization;
using System.Text.RegularExpressions;
using CapYandal.Web.Data.Entities;

namespace CapYandal.Web.Services.DersKaydi;

public sealed class KisiselProtokolGirdisi
{
    public string? BelgeAdi { get; set; }
    public string? BelgeSurumu { get; set; }
    public string? ToplamAkts { get; set; }
    public string? ZorunluDersler { get; set; }
    public string? SecmeliYuvalar { get; set; }
    public string? Muafiyetler { get; set; }

    public (DersProtokolu? Belge, string? Hata) Oku()
    {
        if (!Metin(BelgeAdi, 150) || !Metin(BelgeSurumu, 80) || !Akts(ToplamAkts, out var toplam))
            return (null, "İmzalı belgenin adını, tarihini veya sürümünü ve yazılı toplam AKTS değerini girin.");

        var dersler = new Dictionary<string, ProtokolDersi>(StringComparer.Ordinal);
        var yuvalar = new Dictionary<(int, DersTuru), ProtokolYuvasi>();
        var dipnotlar = new Dictionary<string, ProtokolDipnotu>(StringComparer.Ordinal);
        var dipnotNumaralari = new HashSet<int>();

        foreach (var s in Satirlar(ZorunluDersler))
        {
            if (s.Length != 3 || !Kod(s[0]) || !Metin(s[1], 150) || !Akts(s[2], out var akts) ||
                !dersler.TryAdd(s[0], new(s[0], s[1], akts)))
                return (null, "Zorunlu ders satırı: ders kodu | ders adı | AKTS. Bir ders kodunu bir kez girin.");
        }

        foreach (var s in Satirlar(SecmeliYuvalar))
        {
            if (s.Length != 4 || !TamSayi(s[0], 1, 12, out var yariyil) || !SecmeliTuru(s[1], out var tur) ||
                !TamSayi(s[2], 1, 30, out var adet) || !Akts(s[3], out var akts) ||
                !yuvalar.TryAdd((yariyil, tur), new(yariyil, adet, akts, tur)))
                return (null, "Seçmeli satırı: yarıyıl | teknik veya sosyal | adet | her dersin AKTS değeri. Her yarıyıl ve türü bir kez girin.");
        }

        foreach (var s in Satirlar(Muafiyetler))
        {
            if (s.Length is < 3 or > 7 || !TamSayi(s[0], 1, 999, out var no) || !Kod(s[1]) || !Kod(s[2]) || s[1] == s[2] ||
                !dipnotNumaralari.Add(no))
                return (null, "Muafiyet satırının ilk üç alanı: dipnot numarası | kaynak ders kodu | muaf olunan ders kodu.");

            var zorunlu = dersler.ContainsKey(s[2]);
            int? yar = null;
            var tur = DersTuru.Teknik;
            if (!zorunlu)
            {
                if (s.Length < 5 || !TamSayi(s[3], 1, 12, out var y) || !SecmeliTuru(s[4], out tur) || !yuvalar.ContainsKey((y, tur)))
                    return (null, "Seçmeli muafiyeti için dipnot satırındaki 4. ve 5. alana mevcut yuvanın yarıyılını ve türünü yazın.");
                yar = y;
            }
            else if (s.Length >= 4 && s[3].Length > 0 || s.Length >= 5 && s[4].Length > 0)
                return (null, "Zorunlu ders muafiyetinde dipnotun yarıyıl ve tür alanlarını boş bırakın.");

            var grup = s.Length >= 6 && s[5].Length > 0 ? s[5] : null;
            var acilis = s.Length == 7 && s[6] == "açılış";
            if (grup is not null && !Kod(grup) || s.Length == 7 && s[6].Length > 0 && !acilis ||
                !dipnotlar.TryAdd(s[2], new(no, s[1], s[2], yar, grup, acilis, tur)))
                return (null, "Bir hedef ders için tek muafiyet satırı kullanın. Tek hak grubu varsa kısa bir grup kodu, açılış şartı varsa “açılış” yazın.");
        }

        if (dersler.Count + yuvalar.Values.Sum(x => x.Adet) is < 1 or > 150 || dipnotlar.Count > 100)
            return (null, "Protokolde 1–150 ders yükümlülüğü ve en fazla 100 dipnot bulunabilir.");

        var belge = new DersProtokolu("kisisel-" + Guid.NewGuid().ToString("N"), BelgeAdi!.Trim(), BelgeSurumu!.Trim(),
            dersler.Values.ToArray(), yuvalar.Values.OrderBy(x => x.Yariyil).ThenBy(x => x.Tur).ToArray(),
            dipnotlar.Values.OrderBy(x => x.No).ToArray());
        return belge.ToplamAkts == toplam
            ? (belge, null)
            : (null, "Zorunlu derslerin ve seçmeli yuvaların AKTS toplamı, imzalı belgedeki toplamla eşleşmiyor.");
    }

    private static IEnumerable<string[]> Satirlar(string? text) => (text ?? "").Split('\n',
        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split('|', StringSplitOptions.TrimEntries));

    private static bool Metin(string? x, int size) =>
        x is not null && x.Trim().Length is > 0 && x.Length <= size && !x.Any(char.IsControl);
    private static bool Kod(string x) => x.Length <= 50 && Regex.IsMatch(x, @"\A[A-Z0-9][A-Z0-9-]*\z");
    private static bool TamSayi(string x, int min, int max, out int n) =>
        int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= min && n <= max;
    private static bool Akts(string? x, out decimal result) =>
        decimal.TryParse(x?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result) &&
        result is > 0 and <= 600 && decimal.Round(result, 2) == result;

    private static bool SecmeliTuru(string x, out DersTuru tur)
    {
        tur = x switch { "teknik" => DersTuru.Teknik, "sosyal" => DersTuru.Sosyal, _ => 0 };
        return tur != 0;
    }
}
