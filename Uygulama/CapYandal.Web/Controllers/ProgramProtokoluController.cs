using System.Security.Claims;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Controllers;

[Authorize(Roles = UygulamaRolleri.Koordinator), AutoValidateAntiforgeryToken]
public sealed class ProgramProtokoluController(AppDbContext db, HesapErisimi access, TimeProvider saat) : Controller
{
    [HttpPost, RequestSizeLimit(65536)]
    public async Task<IActionResult> Ata(Guid programId, string? surum, string? dayanak, KisiselProtokolGirdisi kisisel, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId)) return Challenge();
        var actor = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == actorId, ct);
        if (actor is null) return Challenge();
        var permission = await access.OkuAsync(actor);
        if (!permission.Izinli || permission.ParolaDegisikligiGerekli ||
            permission.Roller.Length != 1 || permission.Roller[0] != UygulamaRolleri.Koordinator) return Forbid();

        if (!ModelState.IsValid || programId == Guid.Empty) return BadRequest();
        var program = await db.OgrenciProgramlari.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == programId && x.AktifMi, ct);
        if (program is null || !ProtokolKatalogu.Desteklenen(program)) return Forbid();
        dayanak = dayanak?.Trim();
        if (string.IsNullOrWhiteSpace(dayanak) || dayanak.Length > 500 || dayanak.Any(char.IsControl))
            return Bildir("Öğrenciye ait imzalı protokolün dayanağını yazın.");

        if (await db.ProgramProtokolleri.AnyAsync(x => x.ProgramId == programId, ct))
            return Bildir("Bu programın protokol sürümü daha önce kaydedilmiş.");

        DersProtokolu tanim;
        if (surum == "kisisel")
        {
            var sonuc = kisisel.Oku();
            if (sonuc.Belge is null) return Bildir(sonuc.Hata!);
            tanim = sonuc.Belge;
        }
        else
        {
            var hazir = ProtokolKatalogu.Atanabilir(program).SingleOrDefault(x => x.Surum == surum);
            if (hazir is null) return Forbid();
            tanim = hazir;
        }

        var now = saat.GetUtcNow();
        db.Add(new ProgramProtokolu { ProgramId = programId, ProtokolSurumu = tanim.Surum,
            Dayanak = dayanak, TanimJson = ProtokolKatalogu.Kopyala(tanim), AtayanKullaniciId = actorId, AtamaAni = now });
        db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "ProgramProtokolu",
            VarlikAnahtari = programId.ToString(), Islem = "ProtokolAta", YapanKullaniciId = actorId,
            IslemAni = now, YeniDeger = JsonSerializer.Serialize(new { tanim.Surum, tanim.Ad, tanim.Tarih, tanim.ToplamAkts, Dayanak = dayanak }) });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Bildir("Bu programın protokol sürümü başka bir işlemde kaydedilmiş.");
        }
        return Bildir("Protokol sürümü kaydedildi.", kaydedildi: true);

        IActionResult Bildir(string mesaj, bool kaydedildi = false)
        {
            if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase))
            {
                if (!kaydedildi) return BadRequest(new { mesaj });
                TempData["ProgramProtokoluSonucu"] = mesaj;
                return Json(new { adres = Url.Action(nameof(PanelController.DersGecmisi), "Panel", new { programId }) });
            }
            TempData["ProgramProtokoluSonucu"] = mesaj;
            return RedirectToAction(nameof(PanelController.DersGecmisi), "Panel", new { programId });
        }
    }
}
