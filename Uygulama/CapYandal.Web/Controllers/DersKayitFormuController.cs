using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Controllers;

[Authorize(Roles = UygulamaRolleri.Ogrenci + "," + UygulamaRolleri.Koordinator + "," + UygulamaRolleri.BolumBaskani)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DersKayitFormuController(AppDbContext db, UserManager<UygulamaKullanicisi> users,
    HesapErisimi access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Form01(Guid listeId, CancellationToken ct)
    {
        if (listeId == Guid.Empty) return NotFound();
        var actor = await users.GetUserAsync(User);
        if (actor is null) return Challenge();
        var permission = await access.OkuAsync(actor);
        if (!permission.Izinli || permission.ParolaDegisikligiGerekli || permission.OgrenciKurulumuGerekli ||
            permission.Roller.Length != 1) return Forbid();
        var student = permission.Roller[0] == UygulamaRolleri.Ogrenci;
        var rows = await (from liste in db.DersSecimleri.AsNoTracking()
            join program in db.OgrenciProgramlari on liste.ProgramId equals program.Id
            join owner in db.Users on program.OgrenciId equals owner.Id
            join donem in db.Donemler on liste.DonemId equals donem.Id
            join kalem in db.DersSecimKalemleri on liste.Id equals kalem.ListeId
            where liste.Id == listeId && liste.Durum == DersSecimiDurumu.Onaylandi && !liste.GecmisAktarimiMi &&
                kalem.ProgramId == program.Id && kalem.DonemId == donem.Id && kalem.IptalAni == null &&
                program.HedefBolum == "Bilgisayar Mühendisliği" && program.Tur == OgrenciProgramTuru.Cap &&
                (!student || (program.OgrenciId == actor.Id && program.AktifMi))
            orderby kalem.MufredatYariyiliKopyasi, kalem.DersKoduKopyasi
            select new { owner.OgrenciNo, owner.Ad, owner.Soyad, program.KaynakAnaDal, program.HedefBolum,
                donem.AkademikYilBaslangici, donem.Yariyil, kalem.DersKoduKopyasi, kalem.DersAdiKopyasi, kalem.AktsKopyasi })
            .ToListAsync(ct);
        if (rows.FirstOrDefault() is not { OgrenciNo: { Length: > 0 } number } form) return NotFound();

        var bytes = Form01Belgesi.Olustur(number, $"{form.Ad} {form.Soyad}".Trim(), form.KaynakAnaDal, form.HedefBolum,
            form.AkademikYilBaslangici, form.Yariyil, rows.Select(r => new Form01Dersi(r.DersKoduKopyasi, r.DersAdiKopyasi, r.AktsKopyasi)).ToArray());
        return File(bytes, Form01Belgesi.IcerikTuru, "FORM01-Ders-Kayit-Formu.docx");
    }
}
