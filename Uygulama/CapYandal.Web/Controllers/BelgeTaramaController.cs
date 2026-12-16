using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Controllers;

[AllowAnonymous]
[IgnoreAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/ic-tarama")]
public sealed class BelgeTaramaController(AppDbContext db, BelgeDeposu depo, BelgeTaramaIsciErisimi erisim,
    TimeProvider saat) : Controller
{
    [HttpGet("bekleyen")]
    public async Task<IActionResult> Bekleyen(CancellationToken ct, string? sonrasi = null)
    {
        if (!erisim.Izinli(Request)) return NotFound();
        if (sonrasi is { Length: > 40 }) return BadRequest();
        var kayitlar = db.BelgeTaramaKayitlari.AsNoTracking();
        var bekleyenler = kayitlar.Where(x => x.Durum == BelgeTaramaDurumu.Bekliyor);
        if (!string.IsNullOrEmpty(sonrasi))
        {
            var onceki = await kayitlar.Where(x => x.Anahtar == sonrasi)
                .Select(x => new { x.KayitAni, x.Anahtar }).SingleOrDefaultAsync(ct);
            if (onceki is not null)
                bekleyenler = bekleyenler.Where(x => x.KayitAni > onceki.KayitAni ||
                    (x.KayitAni == onceki.KayitAni && string.Compare(x.Anahtar, onceki.Anahtar) > 0));
        }
        return Ok(await bekleyenler.OrderBy(x => x.KayitAni).ThenBy(x => x.Anahtar).Take(10)
            .Select(x => new { x.Anahtar, x.Sha256, x.Boyut }).ToListAsync(ct));
    }

    [HttpGet("dosya/{anahtar}")]
    public async Task<IActionResult> Dosya(string anahtar, CancellationToken ct)
    {
        if (!erisim.Izinli(Request) || anahtar.Length > 40) return NotFound();
        var satir = await db.BelgeTaramaKayitlari.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Anahtar == anahtar && x.Durum == BelgeTaramaDurumu.Bekliyor, ct);
        if (satir is null) return NotFound();
        try
        {
            return File(await depo.KarantinadanOkuAsync(satir, ct), "application/octet-stream", satir.Anahtar);
        }
        catch (Exception hata) when (hata is IOException or InvalidDataException) { return NotFound(); }
    }

    [HttpPost("sonuc")]
    [RequestSizeLimit(1024)]
    public async Task<IActionResult> Sonuc([FromBody] TaramaSonucu? girdi, CancellationToken ct)
    {
        if (!erisim.Izinli(Request)) return NotFound();
        if (!ModelState.IsValid || girdi?.Anahtar is not { Length: <= 40 } ||
            girdi.Sha256 is not { Length: 64 } || girdi.TemizMi is not bool temiz) return BadRequest();

        var durum = temiz ? BelgeTaramaDurumu.Temiz : BelgeTaramaDurumu.Reddedildi;
        var an = saat.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var degisti = await db.BelgeTaramaKayitlari.Where(x =>
            x.Anahtar == girdi.Anahtar && x.Sha256 == girdi.Sha256 && x.Durum == BelgeTaramaDurumu.Bekliyor)
            .ExecuteUpdateAsync(update => update
                .SetProperty(x => x.Durum, durum).SetProperty(x => x.TaramaAni, an), ct);
        if (degisti == 0 && !await db.BelgeTaramaKayitlari.AnyAsync(x =>
            x.Anahtar == girdi.Anahtar && x.Sha256 == girdi.Sha256 && x.Durum == durum, ct))
            return Conflict();
        if (degisti == 1)
        {
            db.DegisiklikGecmisi.Add(new()
            {
                Id = Guid.NewGuid(), VarlikTuru = "BelgeTaramaKaydi", VarlikAnahtari = girdi.Anahtar,
                Islem = "BelgeTaramasiTamamlandi", IslemAni = an,
                OncekiDeger = JsonSerializer.Serialize(new { Durum = "Güvenlik taraması bekleniyor" }),
                YeniDeger = JsonSerializer.Serialize(new { Durum = temiz ? "Güvenlik taraması tamamlandı" : "Güvenlik taramasında reddedildi" })
            });
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);
        if (!temiz) depo.Kaldir(girdi.Anahtar);
        return NoContent();
    }

    public sealed record TaramaSonucu(
        [Required, MaxLength(40)] string Anahtar,
        [Required, StringLength(64, MinimumLength = 64)] string Sha256, bool? TemizMi);
}
