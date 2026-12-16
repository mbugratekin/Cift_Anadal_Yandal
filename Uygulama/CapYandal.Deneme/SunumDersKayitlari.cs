using System.Data;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız başlatıcının sahiplik/yedek kontrollerinden sonra açık sunum komutuyla çalışır.
internal static class SunumDersKayitlari
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider; var db = sp.GetRequiredService<AppDbContext>();
        var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "deneme.koordinator" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        var current = await db.Donemler.AsNoTracking().SingleAsync(d => d.IslemDonemiMi);
        if (current.AkademikYilBaslangici != 2026 || current.Yariyil != AkademikYariyil.Guz)
            throw new InvalidOperationException("Sunum işlem dönemi değişmiş.");
        var programs = await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users on p.OgrenciId equals u.Id
            where u.OgrenciNo != null orderby u.OgrenciNo select new { P = p, N = u.OgrenciNo }).ToListAsync();
        if (programs.Count != 10 || programs.Any(x => string.Compare(x.N,"900000101")<0 || string.Compare(x.N,"900000110")>0))
            throw new InvalidOperationException("5 ÇAP ve 5 Yan Dal teslim öğrencisi doğrulanamadı.");
        async Task<Guid> Ekle(OgrenciProgrami program, Guid periodId, int semester)
        {
            var existing = await db.DersSecimleri.AsNoTracking().SingleOrDefaultAsync(l => l.ProgramId == program.Id && l.DonemId == periodId);
            if (existing is not null) return existing.Id;
            if (!program.AktifMi || program.MufredatSablonId is not { } templateId) throw new InvalidOperationException("Aktif program/müfredat yok.");
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var courses = await db.SablonDersleri.AsNoTracking().Where(c => c.SablonId == templateId && c.EtkinMi)
                .OrderBy(c => c.MufredatYariyili).ThenBy(c => c.Kod).ToListAsync();
            var chosen = courses.Where(c => (c.MufredatYariyili % 2 == 0 ? 2 : 1) == semester).Take(7).ToArray();
            if (chosen.Length == 0) throw new InvalidOperationException("İstenen yarıyıl için ders örneği yok.");
            var now = DateTimeOffset.UtcNow;
            var list = new DersSecimi { Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = periodId,
                SablonId = templateId, GonderenKullaniciId = actor, GonderimAni = now, Durum = DersSecimiDurumu.OnayBekliyor };
            db.DersSecimleri.Add(list);
            foreach (var course in chosen)
            {
                if (!DersSnapshotKurali.Olustur(course, templateId, out var copy) || copy is null) throw new InvalidOperationException("Ders kopyası doğrulanamadı.");
                db.DersSecimKalemleri.Add(new() { Id = Guid.NewGuid(), ListeId = list.Id, ProgramId = program.Id, DonemId = periodId,
                    SablonId = templateId, DersId = copy.DersId, DersKoduKopyasi = copy.Kod, DersAdiKopyasi = copy.Ad,
                    AktsKopyasi = copy.Akts, KrediKopyasi = copy.Kredi, TurKopyasi = copy.Tur,
                    MufredatYariyiliKopyasi = copy.MufredatYariyili, EkleyenKullaniciId = actor, EklenmeAni = now });
            }
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), YapanKullaniciId = actor, VarlikTuru = nameof(DersSecimi),
                VarlikAnahtari = list.Id.ToString(), Islem = "TeslimOrnekListesiHazirla", IslemAni = now,
                YeniDeger = JsonSerializer.Serialize(new { list.ProgramId, list.DonemId, list.SablonId, Dersler = chosen.Select(c => c.Kod).ToArray(),
                    Aciklama = "Uygulama tesliminde ders kaydı akışını göstermek için hazırlanan örnek liste." }) });
            await db.SaveChangesAsync(); await tx.CommitAsync(); db.ChangeTracker.Clear(); return list.Id;
        }
        foreach (var row in programs.Where(x => x.P.AktifMi && x.N is not ("900000105" or "900000110")))
            await Ekle(row.P, current.Id, 1);
        foreach (var number in new[] { "900000104" })
        {
            db.ChangeTracker.Clear();
            var approved = await (from l in db.DersSecimleri.AsNoTracking() join p in db.OgrenciProgramlari on l.ProgramId equals p.Id
                join u in db.Users on p.OgrenciId equals u.Id where u.OgrenciNo == number && l.DonemId == current.Id select l).SingleAsync();
            if (approved.Durum == DersSecimiDurumu.OnayBekliyor)
            {
                var result = await sp.GetRequiredService<DersOnayServisi>().KararVerAsync(actor,
                    new(approved.Id, Convert.ToBase64String(approved.RowVersion)));
                if (result != DersOnaySonucu.Basarili) throw new InvalidOperationException("Onaylı teslim örneği hazırlanamadı: " + number);
            }
        }
        var past = await db.Donemler.AsNoTracking().SingleAsync(d => d.AkademikYilBaslangici == 2025 && d.Yariyil == AkademikYariyil.Bahar);
        var student = programs.Single(x => x.N == "900000103").P;
        if (student.KabulAkademikYilBaslangici > past.AkademikYilBaslangici) throw new InvalidOperationException("Kabul öncesi dönem kullanılamaz.");
        var pastId = await Ekle(student, past.Id, 2);
        var prior = await db.DersSecimleri.AsNoTracking().SingleAsync(l => l.Id == pastId);
        if (!prior.GecmisAktarimiMi && prior.Durum == DersSecimiDurumu.OnayBekliyor)
        {
            var result = await sp.GetRequiredService<DersOnayServisi>().KararVerAsync(actor, new(prior.Id, Convert.ToBase64String(prior.RowVersion)));
            if (result != DersOnaySonucu.Basarili) throw new InvalidOperationException("Geçmiş dönem listesi onaylanamadı: " + result);
        }
        Console.WriteLine("Eksik aktif listeler ve 900000103 için 2026 Bahar not giriş örneği hazır; mevcut listeler/kapalı programlar/parolalar korundu.");
    }
}
