using System.Data;
using System.Security.Claims;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Paneller;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Controllers;

[Authorize(Roles = UygulamaRolleri.Koordinator), AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SecmeliKontenjanController(AppDbContext db, TimeProvider saat) : Controller
{
    private static IQueryable<DersAdi> Secmeliler(AppDbContext db) =>
        from satir in db.SablonDersleri.AsNoTracking()
        join sablon in db.DersSablonlari on satir.SablonId equals sablon.Id
        join ders in db.Dersler on satir.DersId equals ders.Id
        where sablon.HedefBolum == "Bilgisayar Mühendisliği" && sablon.EtkinMi && satir.EtkinMi && ders.EtkinMi &&
            (sablon.MufredatId == null || db.Mufredatlar.Any(m => m.Id == sablon.MufredatId && m.EtkinMi)) &&
            (satir.Tur == DersTuru.Teknik || satir.Tur == DersTuru.Sosyal)
        select new DersAdi { Kod = satir.Kod ?? ders.Kod, Ad = satir.Ad ?? ders.Ad };

    private sealed class DersAdi { public string Kod { get; init; } = ""; public string Ad { get; init; } = ""; }

    [HttpGet]
    public IActionResult Index()
    {
        return RedirectToAction("AkademikKosullar", "Panel");
    }

    [NonAction]
    public static async Task<SecmeliKontenjanPaneli> OkuAsync(AppDbContext db, CancellationToken ct)
    {
        var donem = await db.Donemler.AsNoTracking().SingleOrDefaultAsync(d => d.IslemDonemiMi, ct);
        if (donem == null) return new SecmeliKontenjanPaneli(Guid.Empty, "", []);
        var kayit = await SecmeliKontenjanOkuma.OkuAsync(db, donem.Id, null, ct, tumDersler: true);
        var katalog = await Secmeliler(db).Distinct().OrderBy(d => d.Kod).ThenBy(d => d.Ad).ToListAsync(ct);
        var kodlar = katalog.ToLookup(d => d.Kod, StringComparer.OrdinalIgnoreCase);
        var satirlar = kodlar.Select(g => g.Key).Union(kayit.Sinirlar.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k).Select(kod => {
                kayit.Sinirlar.TryGetValue(kod, out var s);
                var sayilar = kayit.Doluluk.Where(x => StringComparer.OrdinalIgnoreCase.Equals(x.Kod, kod));
                return new SecmeliKontenjanSatiri(kod, kodlar[kod].FirstOrDefault()?.Ad ?? "Katalogda pasif",
                    s?.Ortak, s?.Cap, s?.YanDal, sayilar.Where(x => x.Tur == OgrenciProgramTuru.Cap).Sum(x => x.Sayi),
                    sayilar.Where(x => x.Tur == OgrenciProgramTuru.YanDal).Sum(x => x.Sayi), s == null ? null : Convert.ToBase64String(s.RowVersion));
            }).ToList();
        return new SecmeliKontenjanPaneli(donem.Id, donem.Ad, satirlar);
    }

    [HttpPost]
    public async Task<IActionResult> Kaydet(KontenjanKomutu model, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor)) return Challenge();
        if (!ModelState.IsValid || model.Kod.Length != 7 || model.Kod.Any(c => c is < '0' or > '9') ||
            model.Bicim is not ("ortak" or "ayri" or "sinirsiz") ||
            model.Bicim == "ortak" && model.Ortak == null || model.Bicim == "ayri" && (model.Cap == null || model.YanDal == null))
            return Bildir("Seçtiğiniz biçim için sıfır veya daha büyük bir kontenjan girin.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var donem = await db.Donemler.FromSqlInterpolated($"SELECT * FROM [Donemler] WITH (UPDLOCK,HOLDLOCK) WHERE [Id] = {model.DonemId}")
            .SingleOrDefaultAsync(ct);
        if (donem?.IslemDonemiMi != true) return Bildir("İşlem dönemi değişti. Güncel dönemi kontrol edin.");
        var row = await db.SecmeliKontenjanlar.FindAsync([model.DonemId, model.Kod], ct);
        if (model.Surum != (row == null ? null : Convert.ToBase64String(row.RowVersion)))
            return Bildir("Kontenjan başka bir işlemde değişti. Güncel değeri kontrol edin.");
        if (!await Secmeliler(db).AnyAsync(d => d.Kod == model.Kod, ct) && !(row != null && model.Bicim == "sinirsiz"))
            return Bildir("Etkin bir seçmeli ders seçin.");
        var eski = Deger(row);
        if (model.Bicim == "sinirsiz")
        {
            if (row == null) return RedirectToAction("AkademikKosullar", "Panel");
            row.Ortak = null;
            row.Cap = null;
            row.YanDal = null;
        }
        else
        {
            var durum = await SecmeliKontenjanOkuma.OkuAsync(db, model.DonemId, null, ct, tumDersler: true);
            var sayilar = durum.Doluluk.Where(x => StringComparer.OrdinalIgnoreCase.Equals(x.Kod, model.Kod)).ToList();
            var cap = sayilar.Where(x => x.Tur == OgrenciProgramTuru.Cap).Sum(x => x.Sayi);
            var yanDal = sayilar.Where(x => x.Tur == OgrenciProgramTuru.YanDal).Sum(x => x.Sayi);
            if (model.Bicim == "ortak" ? model.Ortak < cap + yanDal : model.Cap < cap || model.YanDal < yanDal)
                return Bildir("Kontenjan, yer ayırmış öğrenci sayısından küçük olamaz.");
            if (row == null) { row = new() { DonemId = donem.Id, DersKodu = model.Kod }; db.Add(row); }
            row.Ortak = model.Bicim == "ortak" ? model.Ortak : null;
            row.Cap = model.Bicim == "ayri" ? model.Cap : null;
            row.YanDal = model.Bicim == "ayri" ? model.YanDal : null;
        }
        var yeni = Deger(row);
        if (eski != yeni)
        {
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = nameof(SecmeliKontenjan),
                VarlikAnahtari = $"{donem.Id}/{model.Kod}", Islem = "Seçmeli ders kontenjanı güncellendi",
                OncekiDeger = eski, YeniDeger = yeni, IslemAni = saat.GetUtcNow(), YapanKullaniciId = actor });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        return Bildir($"{model.Kod} için kontenjan kaydedildi.");
    }

    private IActionResult Bildir(string metin) { TempData["KontenjanMesaji"] = metin; return RedirectToAction("AkademikKosullar", "Panel"); }
    private static string? Deger(SecmeliKontenjan? row) => row == null ? null :
        JsonSerializer.Serialize(new { row.DersKodu, row.Ortak, row.Cap, row.YanDal });
}

