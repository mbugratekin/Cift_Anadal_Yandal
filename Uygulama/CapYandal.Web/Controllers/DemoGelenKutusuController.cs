using System.Security.Cryptography;
using System.Text;
using CapYandal.Web.Data;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Eposta;
using CapYandal.Web.Services.Hesap;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CapYandal.Web.Controllers;

[AllowAnonymous]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class DemoGelenKutusuController(
    IOptions<EpostaGonderimOptions> ayarlar, DemoEpostaKutusu kutu, IlkDavetServisi davet,
    ISifreSifirlamaServisi sifirlama, IKisiselEpostaKurulumServisi adresDogrulama, AppDbContext db,
    IDataProtectionProvider protection, TimeProvider saat, PersonelErisimServisi personelErisim) : Controller
{
    private const string Cerez = "__Secure-CapYandalDemoKutu";
    private readonly ITimeLimitedDataProtector oturum =
        protection.CreateProtector("CapYandal.DemoGelenKutusu.v1").ToTimeLimitedDataProtector();

    public sealed record Satir(Guid Id, DateTimeOffset Tarih, DemoEpostaTuru Tur, bool Acilabilir, string? Numara = null, string? Ogrenci = null, string? Eposta = null);
    public sealed record KutuModeli(string OgrenciNo, string AdSoyad, IReadOnlyList<Satir> Iletiler, bool Sunum = false, bool Personel = false, bool PersonelSekmesi = false);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct, string? ogrenciNo = null, bool personel = false)
    {
        if (ayarlar.Value.DemoSunumEtkin)
        {
            if (User.Identity?.IsAuthenticated != true) return Challenge();
            if (!ayarlar.Value.DemoSunumIzinli(User)) return Forbid();
            if (personel)
            {
                if (!ayarlar.Value.DemoPersonelDaveti) return NotFound();
                var personelSatirlari = new List<Satir>();
                foreach (var ileti in kutu.PersonelIletileri())
                    personelSatirlari.Add(new(ileti.Id, ileti.Tarih, ileti.Tur, await GecerliMiAsync(ileti, ct), Eposta: ileti.Alici));
                return View(new KutuModeli("", "", personelSatirlari, Sunum: true, Personel: true, PersonelSekmesi: true));
            }
            return await SunumKutusuAsync(ogrenciNo, ct);
        }

        if (!DemoAcik()) return NotFound();
        ogrenciNo = OturumNumarasi();
        if (ogrenciNo is null) return View("Erisim");
        var ogrenci = await db.Users.AsNoTracking()
            .Where(u => u.OgrenciNo == ogrenciNo && u.AktifMi)
            .Select(u => new { u.Ad, u.Soyad }).SingleOrDefaultAsync(ct);
        if (ogrenci is null) return NotFound();

        var satirlar = new List<Satir>();
        foreach (var ileti in kutu.Oku(ogrenciNo))
            satirlar.Add(new(ileti.Id, ileti.Tarih, ileti.Tur, await GecerliMiAsync(ileti, ct)));
        return View(new KutuModeli(ogrenciNo, $"{ogrenci.Ad} {ogrenci.Soyad}".Trim(), satirlar));
    }

    private async Task<IActionResult> SunumKutusuAsync(string? ogrenciNo, CancellationToken ct)
    {
        ogrenciNo = ogrenciNo?.Trim();
        var numaralar = kutu.Numaralar();
        var ogrenciler = await db.Users.AsNoTracking()
            .Where(u => u.AktifMi && u.OgrenciNo != null && numaralar.Contains(u.OgrenciNo) &&
                        (string.IsNullOrEmpty(ogrenciNo) || u.OgrenciNo == ogrenciNo))
            .Select(u => new { Numara = u.OgrenciNo!, u.Ad, u.Soyad }).ToListAsync(ct);
        var satirlar = new List<Satir>();
        foreach (var ogrenci in ogrenciler)
        foreach (var ileti in kutu.Oku(ogrenci.Numara))
            satirlar.Add(new(ileti.Id, ileti.Tarih, ileti.Tur, await GecerliMiAsync(ileti, ct),
                ogrenci.Numara, $"{ogrenci.Ad} {ogrenci.Soyad}".Trim(), ileti.Alici));
        return View("Index", new KutuModeli(ogrenciNo ?? "", "",
            satirlar.OrderByDescending(s => s.Tarih).ToArray(), Sunum: true, PersonelSekmesi: ayarlar.Value.DemoPersonelDaveti));
    }

    [HttpPost, EnableRateLimiting(HesapGuvenligi.GirisSiniri), RequestSizeLimit(4096)]
    public IActionResult Erisim(string? kod)
    {
        if (!DemoAcik()) return NotFound();
        var parcalar = kod is { Length: 53 } ? kod.Split('.', 2) : [];
        if (parcalar.Length != 2 || !OzetOku(parcalar[0], out var ozet) ||
            !CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(parcalar[1])), Convert.FromHexString(ozet)))
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View("Erisim", true);
        }

        var simdi = saat.GetUtcNow();
        var bitis = ayarlar.Value.DemoErisimSonu!.Value;
        var son = bitis < simdi.AddMinutes(30) ? bitis : simdi.AddMinutes(30);
        Response.Cookies.Append(Cerez, oturum.Protect($"{parcalar[0]}.{ozet}", son), new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict,
            Path = $"{Request.PathBase}/DemoGelenKutusu", Expires = son
        });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Ac(Guid id, CancellationToken ct, string? numara = null, bool personel = false)
    {
        if (ayarlar.Value.DemoSunumEtkin && !ayarlar.Value.DemoSunumIzinli(User))
            return User.Identity?.IsAuthenticated == true ? Forbid() : Challenge();

        var ogrenciNo = ayarlar.Value.DemoSunumEtkin ? numara : OturumNumarasi();
        if (personel && !ayarlar.Value.DemoSunumIzinli(User)) return NotFound();
        var iletiler = personel ? kutu.PersonelIletileri() : ogrenciNo is null ? [] : kutu.Oku(ogrenciNo);
        var ileti = iletiler.SingleOrDefault(i => i.Id == id);
        if (ileti is null) return NotFound();
        if (ileti.Baglanti is null || !await GecerliMiAsync(ileti, ct))
            return RedirectToAction(nameof(Index), new { personel });
        return LocalRedirect(ileti.Baglanti.PathAndQuery);
    }

    private bool DemoAcik() => !ayarlar.Value.DemoSunumEtkin && ayarlar.Value.DemoEtkin &&
        ayarlar.Value.DemoErisimOzetleri.Count > 0 && ayarlar.Value.DemoErisimSonu > saat.GetUtcNow();

    private bool OzetOku(string numara, out string ozet)
    {
        ozet = "";
        if (!ayarlar.Value.DemoIzinli(numara) ||
            !ayarlar.Value.DemoErisimOzetleri.TryGetValue(numara, out var deger)) return false;
        ozet = deger.ToUpperInvariant();
        return true;
    }

    private string? OturumNumarasi()
    {
        if (!DemoAcik() || !Request.Cookies.TryGetValue(Cerez, out var deger)) return null;
        try
        {
            var parcalar = oturum.Unprotect(deger).Split('.', 2);
            return parcalar.Length == 2 && OzetOku(parcalar[0], out var ozet) &&
                string.Equals(parcalar[1], ozet, StringComparison.Ordinal) ? parcalar[0] : null;
        }
        catch (CryptographicException) { return null; }
    }

    private async Task<bool> GecerliMiAsync(DemoEpostaKutusu.Ileti ileti, CancellationToken ct)
    {
        if (ileti.Baglanti is null) return false;
        var sorgu = QueryHelpers.ParseQuery(ileti.Baglanti.Query);
        if (!Guid.TryParse(sorgu["UserId"], out var kullaniciId)) return false;
        var token = sorgu["Token"].ToString();
        return ileti.Tur switch
        {
            DemoEpostaTuru.IlkSifre => await davet.GecerliMiAsync(kullaniciId, sorgu["DavetId"], token, ct),
            DemoEpostaTuru.SifreSifirlama => await sifirlama.BaglantiGecerliMiAsync(kullaniciId, sorgu["ResetId"], token, ct),
            DemoEpostaTuru.KisiselAdresDogrulama =>
                await adresDogrulama.BekleyenAdresiOkuAsync(kullaniciId, sorgu["RequestId"], token, ct) is not null,
            DemoEpostaTuru.PersonelDaveti => await personelErisim.GecerliMiAsync(new()
            {
                UserId = kullaniciId, RequestId = sorgu["RequestId"].ToString(), Token = token
            }, ct),
            _ => false
        };
    }
}
