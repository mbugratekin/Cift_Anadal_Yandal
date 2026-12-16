using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Services.DersKaydi;

public sealed record DersDolulugu(string Kod, OgrenciProgramTuru Tur, int Sayi);

// Sayılar etkin liste kalemlerinden türetilir. Böylece yeniden gönderim ikinci bir yer tüketmez.
public sealed class SecmeliKontenjanOkuma
{
    public required Dictionary<string, SecmeliKontenjan> Sinirlar { get; init; }
    public required IReadOnlyList<DersDolulugu> Doluluk { get; init; }

    public bool Dolu(string kod, OgrenciProgramTuru tur)
    {
        if (!Sinirlar.TryGetValue(kod, out var k) || k.Sinir(tur) is not int sinir) return false;
        return Doluluk.Where(x => StringComparer.OrdinalIgnoreCase.Equals(x.Kod, kod) && (k.Ortak != null || x.Tur == tur))
            .Sum(x => x.Sayi) >= sinir;
    }

    public static async Task<SecmeliKontenjanOkuma> OkuAsync(AppDbContext db, Guid donemId, Guid? haricProgram,
        CancellationToken ct, bool tumDersler = false)
    {
        var sinirlar = await db.SecmeliKontenjanlar.AsNoTracking().Where(x => x.DonemId == donemId)
            .ToDictionaryAsync(x => x.DersKodu, StringComparer.OrdinalIgnoreCase, ct);
        var kodlar = sinirlar.Keys.ToArray();
        var kayitlar = from k in db.DersSecimKalemleri.AsNoTracking()
                       join l in db.DersSecimleri on k.ListeId equals l.Id
                       join p in db.OgrenciProgramlari on l.ProgramId equals p.Id
                       where l.DonemId == donemId && !l.GecmisAktarimiMi && k.IptalAni == null &&
                           p.HedefBolum == "Bilgisayar Mühendisliği" && (haricProgram == null || p.Id != haricProgram) &&
                           (k.TurKopyasi == DersTuru.Teknik || k.TurKopyasi == DersTuru.Sosyal) &&
                           (l.Durum == DersSecimiDurumu.OnayBekliyor || l.Durum == DersSecimiDurumu.Onaylandi ||
                            l.Durum == DersSecimiDurumu.Reddedildi &&
                            db.DersDuzeltmeTalepleri.Any(r => r.ListeId == l.Id && r.KapatilmaAni == null) &&
                            !db.DersDuzeltmeTalepleri.Any(r => r.KalemId == k.Id && r.KapatilmaAni == null))
                       select new { k.DersKoduKopyasi, p.Tur, k.ProgramId };
        if (!tumDersler) kayitlar = kayitlar.Where(x => kodlar.Contains(x.DersKoduKopyasi));
        var doluluk = !tumDersler && kodlar.Length == 0 ? [] : await kayitlar.Distinct()
            .GroupBy(x => new { x.DersKoduKopyasi, x.Tur })
            .Select(g => new DersDolulugu(g.Key.DersKoduKopyasi, g.Key.Tur, g.Count())).ToListAsync(ct);
        return new() { Sinirlar = sinirlar, Doluluk = doluluk };
    }
}
