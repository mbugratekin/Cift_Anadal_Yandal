using System.Text.Json;
using System.Text.RegularExpressions;
using CapYandal.Web.Data.Entities;

namespace CapYandal.Web.Services.DersKaydi;

public sealed record ProtokolDersi(string Kod, string Ad, decimal Akts);
public sealed record ProtokolYuvasi(int Yariyil, int Adet, decimal Akts, DersTuru Tur = DersTuru.Teknik);
public sealed record ProtokolDipnotu(int No, string KaynakKod, string HedefKod, int? Yariyil, string? TekHakGrubu, bool AcilisDogrulamasiGerekli = false, DersTuru YuvaTuru = DersTuru.Teknik);
public sealed record DersProtokolu(string Surum, string Ad, string Tarih, ProtokolDersi[] Zorunlu,
    ProtokolYuvasi[] Yuvalar, ProtokolDipnotu[] Dipnotlar)
{
    public decimal ToplamAkts => Zorunlu.Sum(x => x.Akts) + Yuvalar.Sum(x => x.Adet * x.Akts);
}

public sealed record ProtokolBasarisi(string Kod, string Ad, DersTuru? Tur, int? Yariyil, decimal Akts,
    DersDenemeDurumu Durum, string? Gerekce);
public sealed record ProtokolIlerlemeSatiri(string Ad, decimal Akts, string? Tamamlayan, int? DipnotNo = null);
public sealed record ProtokolOzeti(IReadOnlyList<ProtokolIlerlemeSatiri> Satirlar, IReadOnlyList<string> Inceleme)
{
    public int TamamlananDers => Satirlar.Count(x => x.Tamamlayan is not null);
    public decimal TamamlananAkts => Satirlar.Where(x => x.Tamamlayan is not null).Sum(x => x.Akts);
    public decimal KalanAkts => Satirlar.Where(x => x.Tamamlayan is null).Sum(x => x.Akts);
}

public static class ProtokolKatalogu
{
    private static readonly DersProtokolu EemKasim = Yukle("eem-bilgisayar-20261104");
    private static readonly DersProtokolu EemHaziran = Yukle("eem-bilgisayar-20260604");
    private static readonly DersProtokolu MakineHaziran = Yukle("makine-bilgisayar-20260604");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static DersProtokolu? Bul(string surum) => surum switch
    {
        "eem-bilgisayar-20261104" => EemKasim,
        "eem-bilgisayar-20260604" => EemHaziran,
        "makine-bilgisayar-20260604" => MakineHaziran,
        _ => null
    };

    // Sürümü seçmek koordinatöre aittir. EEM için güncel belge ilk sıradadır.
    public static IReadOnlyList<DersProtokolu> Atanabilir(OgrenciProgrami program)
    {
        if (program.Tur != OgrenciProgramTuru.Cap || !Desteklenen(program)) return [];
        if (Esit(program.KaynakAnaDal, "Elektrik-Elektronik Mühendisliği") ||
            Esit(program.KaynakAnaDal, "Elektrik Elektronik Mühendisliği")) return [EemKasim, EemHaziran];
        return Esit(program.KaynakAnaDal, "Makine Mühendisliği") ? [MakineHaziran] : [];
    }

    public static bool Desteklenen(OgrenciProgrami program) =>
        Esit(program.HedefBolum, "Bilgisayar Mühendisliği") && program.Tur is OgrenciProgramTuru.Cap or OgrenciProgramTuru.YanDal;

    public static string Kopyala(DersProtokolu belge) => JsonSerializer.Serialize(belge, Json);

    public static DersProtokolu? KayitliBelge(ProgramProtokolu atama)
    {
        if (atama.TanimJson is null) return Bul(atama.ProtokolSurumu);
        try
        {
            var belge = JsonSerializer.Deserialize<DersProtokolu>(atama.TanimJson, Json);
            if (belge is null || belge.Surum != atama.ProtokolSurumu) return null;
            if (belge.Surum != EemKasim.Surum) return belge;

            // Eski Kasım nüshalarında aynı seçmeli satırın eşleşmesi eksikti.
            return belge with
            {
                Dipnotlar = belge.Dipnotlar.Select(dipnot => dipnot.No is 4 or 5 && dipnot.TekHakGrubu is null
                    ? dipnot with { TekHakGrubu = EemKasim.Dipnotlar.Single(x => x.No == dipnot.No).TekHakGrubu }
                    : dipnot).ToArray()
            };
        }
        catch (JsonException) { return null; }
    }

    private static bool Esit(string a, string b) => string.Equals(a.Trim(), b, StringComparison.OrdinalIgnoreCase);

    private static DersProtokolu Yukle(string surum)
    {
        using var stream = typeof(ProtokolKatalogu).Assembly.GetManifestResourceStream("Protokoller." + surum + ".json")
            ?? throw new InvalidOperationException("Protokol kaynağı bulunamadı.");
        var belge = JsonSerializer.Deserialize<DersProtokolu>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (belge is null || belge.Surum != surum)
            throw new InvalidOperationException("Protokol sürümü kaynakla uyuşmuyor.");
        return belge;
    }
}

public static class ProtokolIlerlemeKurali
{
    public static ProtokolOzeti Hesapla(DersProtokolu protokol, IEnumerable<ProtokolBasarisi> basarilar)
    {
        var satirlar = new List<ProtokolIlerlemeSatiri>();
        var inceleme = new List<string>();
        var dipnotlar = protokol.Dipnotlar.ToDictionary(x => x.HedefKod, StringComparer.Ordinal);
        var zorunluKodlar = protokol.Zorunlu.Select(x => x.Kod).ToHashSet(StringComparer.Ordinal);
        var adaylar = new Dictionary<string, (ProtokolBasarisi Ders, ProtokolDipnotu? Dipnot)>(StringComparer.Ordinal);

        foreach (var grup in basarilar.GroupBy(x => x.Kod, StringComparer.Ordinal).OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var gecenler = grup.Where(x => x.Durum == DersDenemeDurumu.Gecti).ToArray();
            var aday = gecenler.FirstOrDefault();
            if (aday is not null)
            {
                if (gecenler.Select(x => x.Akts).Distinct().Skip(1).Any() ||
                    !zorunluKodlar.Contains(grup.Key) && gecenler.Select(x => (x.Tur, x.Yariyil)).Distinct().Skip(1).Any())
                {
                    inceleme.Add($"{grup.Key} dersinin geçti kayıtlarında yarıyıl, tür veya AKTS uyuşmuyor.");
                    continue;
                }
                adaylar.Add(grup.Key, (aday, null));
                continue;
            }

            var muafiyetler = grup.Where(x => x.Durum == DersDenemeDurumu.Muaf).ToArray();
            if (muafiyetler.Length == 0) continue;
            if (!dipnotlar.TryGetValue(grup.Key, out var dipnot))
            {
                inceleme.Add($"{grup.Key} muafiyeti bu sürümün dipnotlarıyla eşleşmiyor.");
                continue;
            }
            var muaf = muafiyetler.FirstOrDefault(x => x.Gerekce is not null &&
                Regex.IsMatch(x.Gerekce, $@"(?<![0-9]){Regex.Escape(dipnot.KaynakKod)}(?![0-9])") &&
                (!dipnot.AcilisDogrulamasiGerekli || x.Gerekce.Split('\n').Any(s =>
                    s.Trim() == "Dersin ilgili dönemde açıldığı doğrulandı.")));
            if (muaf is null)
                inceleme.Add($"{grup.Key} için dipnot {dipnot.No} kapsamındaki {dipnot.KaynakKod} kaynak dersi{(dipnot.AcilisDogrulamasiGerekli ? " ve dersin ilgili dönemde açıldığı" : "")} onay gerekçesinde doğrulanmalı.");
            else
                adaylar.Add(grup.Key, (muaf, dipnot));
        }

        var iptalEdilecek = new HashSet<string>(StringComparer.Ordinal);
        var muafAdaylari = adaylar.Values.Where(x => x.Dipnot is not null).Select(x => x.Dipnot!).ToArray();
        foreach (var grup in muafAdaylari.GroupBy(x => x.KaynakKod).Where(g => g.Skip(1).Any()))
        {
            inceleme.Add($"{grup.Key} kaynak dersi birden fazla muafiyeti tamamlayamaz. Koordinatör incelemeli.");
            iptalEdilecek.UnionWith(grup.Select(x => x.HedefKod));
        }
        foreach (var grup in muafAdaylari.Where(x => x.TekHakGrubu is not null)
                     .GroupBy(x => x.TekHakGrubu).Where(g => g.Skip(1).Any()))
        {
            inceleme.Add($"{string.Join(" ve ", grup.Select(x => x.No).Order())} numaralı dipnotlar birlikte uygulanamaz. Koordinatör incelemeli.");
            iptalEdilecek.UnionWith(grup.Select(x => x.HedefKod));
        }
        foreach (var kod in iptalEdilecek) adaylar.Remove(kod);

        foreach (var zorunlu in protokol.Zorunlu)
        {
            adaylar.Remove(zorunlu.Kod, out var aday);
            if (aday.Ders is not null && aday.Dipnot is null && aday.Ders.Akts != zorunlu.Akts)
            {
                inceleme.Add($"{zorunlu.Kod} dersinin kayıtlı AKTS değeri protokolle uyuşmuyor.");
                aday = default;
            }
            satirlar.Add(new($"{zorunlu.Kod} — {zorunlu.Ad}", zorunlu.Akts,
                aday.Ders?.Kod, aday.Dipnot?.No));
        }

        foreach (var yuva in protokol.Yuvalar)
        {
            var uygun = adaylar.Values.Where(x => x.Dipnot is not null
                    ? x.Dipnot.Yariyil == yuva.Yariyil && x.Dipnot.YuvaTuru == yuva.Tur
                    : x.Ders.Tur == yuva.Tur && x.Ders.Yariyil == yuva.Yariyil && x.Ders.Akts == yuva.Akts)
                .OrderBy(x => x.Dipnot is not null).ThenBy(x => x.Ders.Kod, StringComparer.Ordinal).Take(yuva.Adet).ToArray();
            for (var i = 0; i < yuva.Adet; i++)
            {
                var aday = i < uygun.Length ? uygun[i] : default;
                if (aday.Ders is not null) adaylar.Remove(aday.Ders.Kod);
                satirlar.Add(new($"{yuva.Yariyil}. yarıyıl {(yuva.Tur == DersTuru.Sosyal ? "sosyal" : "teknik")} seçmeli {i + 1}", yuva.Akts,
                    aday.Ders is null ? null : $"{aday.Ders.Kod} {aday.Ders.Ad}", aday.Dipnot?.No));
            }
        }
        return new(satirlar, inceleme);
    }
}

public sealed record ProgramProtokolGorunumu(Guid ProgramId, ProgramProtokolu? Kayit, DersProtokolu? Belge,
    ProtokolOzeti? Ozet, IReadOnlyList<DersProtokolu> Atanabilir, bool KisiselProtokolGirilebilir);
