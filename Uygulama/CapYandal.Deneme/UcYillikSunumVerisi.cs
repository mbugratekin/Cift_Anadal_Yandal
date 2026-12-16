using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız sahipliği/yedeği başlatıcıda doğrulanmış teslim DB'si. Var olan liste/not/belge silinmez.
internal static class UcYillikSunumVerisi
{
    internal static async Task HazirlaAsync(IServiceProvider services, string repo)
    {
        using var scope = services.CreateScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var students = await db.Users.Where(u => u.OgrenciNo != null).ToListAsync();
        var expected = Enumerable.Range(900000101,10).Select(x=>x.ToString()).ToArray();
        if (students.Count != 10 || students.Any(u => !expected.Contains(u.OgrenciNo!) || u.Email != $"{u.OgrenciNo}@ogr.selcuk.edu.tr"))
            throw new InvalidOperationException("Teslim öğrenci kümesi doğrulanamadı.");
        var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        var current = await db.Donemler.AsNoTracking().SingleAsync(d => d.IslemDonemiMi);
        if (current.AkademikYilBaslangici is < 2026 or > 2027)
            throw new InvalidOperationException("Beklenmeyen sunum dönemi; mevcut dönem değiştirilmedi.");
        for (var year = 2024; year <= 2026; year++)
        foreach (var semester in new[] { AkademikYariyil.Guz, AkademikYariyil.Bahar })
            if (!await db.Donemler.AnyAsync(d => d.AkademikYilBaslangici == year && d.Yariyil == semester))
                db.Donemler.Add(new() { Id = Guid.NewGuid(), AkademikYilBaslangici = year, Yariyil = semester,
                    Kod = $"{year}-{(int)semester}", Ad = $"{year}–{year + 1} {(semester == AkademikYariyil.Guz ? "Güz" : "Bahar")}" });
        await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var programs = await db.OgrenciProgramlari.OrderBy(p => p.Id).ToListAsync();
        var number = students.ToDictionary(s => s.Id, s => s.OgrenciNo!);
        foreach (var program in programs)
        {
            // Her türde son aktif öğrenci yeni ve boş kalır; diğer aktif örnekler geçmiş dönemlere dağıtılır.
            var no = number[program.OgrenciId];
            if (program.AktifMi && no is not ("900000105" or "900000110") && program.KabulAkademikYilBaslangici == 2026)
            {
                var previous = new { program.KabulAkademikYilBaslangici, program.KabulYariyili, program.BaslangicTarihi };
                program.KabulAkademikYilBaslangici = 2024; program.KabulYariyili = AkademikYariyil.Guz;
                program.BaslangicTarihi = new DateOnly(2024, 9, 1);
                db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "OgrenciProgrami", VarlikAnahtari = program.Id.ToString(),
                    YapanKullaniciId = actor, IslemAni = DateTimeOffset.UtcNow, Islem = "TeslimGecmisSenaryosu",
                    OncekiDeger = JsonSerializer.Serialize(previous), YeniDeger = JsonSerializer.Serialize(new { KabulYili = 2024, Gerekce = "Teslim incelemesi için geçmiş dönem örneği" }) });
                await db.SaveChangesAsync();
            }
        }
        db.ChangeTracker.Clear();
        var periods = await db.Donemler.AsNoTracking().Where(d => d.AkademikYilBaslangici >= 2024 && d.AkademikYilBaslangici <= 2026 &&
            (d.AkademikYilBaslangici < current.AkademikYilBaslangici || d.AkademikYilBaslangici == current.AkademikYilBaslangici && (int)d.Yariyil < (int)current.Yariyil))
            .OrderBy(d => d.AkademikYilBaslangici).ThenBy(d => d.Yariyil).ToListAsync();
        var history = sp.GetRequiredService<GecmisDersAktarimServisi>();
        var gano = sp.GetRequiredService<GanoKayitServisi>();
        var uploads = sp.GetRequiredService<EvrakKayitServisi>();
        var count = 0;
        foreach (var program in programs)
        {
            var no = number[program.OgrenciId];
            if (!program.AktifMi || no is "900000105" or "900000110") { Console.WriteLine($"Boş/pasif teslim örneği korundu: {no}"); continue; }
            // Etkin dönemde farklı onay durumları gösterilir; mevcut gönderi asla ezilmez.
            if (program.AktifMi && program.MufredatSablonId is Guid templateId &&
                !await db.DersSecimleri.AnyAsync(l => l.ProgramId == program.Id && l.DonemId == current.Id))
            {
                db.ChangeTracker.Clear();
                var courses = await db.SablonDersleri.AsNoTracking().Where(c => c.SablonId == templateId && c.EtkinMi)
                    .OrderBy(c => c.Kod).Take(5).ToListAsync();
                if (courses.Count == 0 || courses.Any(c => c.Kod is null || c.Ad is null || c.Akts is null))
                    throw new InvalidOperationException("Eksik müfredat dersi: " + no);
                var now = DateTimeOffset.UtcNow;
                var list = new DersSecimi { Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = current.Id, SablonId = templateId,
                    GonderenKullaniciId = program.OgrenciId, GonderimAni = now, Durum = DersSecimiDurumu.OnayBekliyor };
                db.DersSecimleri.Add(list);
                foreach (var c in courses) db.DersSecimKalemleri.Add(new() { Id = Guid.NewGuid(), ListeId = list.Id,
                    ProgramId = program.Id, DonemId = current.Id, SablonId = templateId, DersId = c.DersId,
                    DersKoduKopyasi = c.Kod!, DersAdiKopyasi = c.Ad!, AktsKopyasi = c.Akts!.Value, KrediKopyasi = c.Kredi,
                    TurKopyasi = c.Tur, MufredatYariyiliKopyasi = c.MufredatYariyili, EkleyenKullaniciId = program.OgrenciId, EklenmeAni = now });
                db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "DersSecimi", VarlikAnahtari = list.Id.ToString(),
                    YapanKullaniciId = actor, IslemAni = now, Islem = "TeslimGuncelListe", YeniDeger = "{\"Aciklama\":\"Teslim incelemesi için ders listesi\"}" });
                await db.SaveChangesAsync();
                var mode = int.Parse(no[^1..]) % 3;
                if (mode != 0)
                {
                    var decision = await sp.GetRequiredService<DersOnayServisi>().KararVerAsync(actor,
                        new(list.Id, Convert.ToBase64String(list.RowVersion), mode == 1 ? DersSecimiDurumu.Onaylandi : DersSecimiDurumu.Reddedildi,
                            mode == 2 ? "İki dersin müfredatla eşleşmesini yeniden kontrol edin." : null));
                    if (decision != DersOnaySonucu.Basarili) throw new InvalidOperationException("Ders listesi karar örneği: " + decision);
                }
            }
            foreach (var period in periods.Where(d => d.AkademikYilBaslangici >= program.KabulAkademikYilBaslangici))
            {
                db.ChangeTracker.Clear();
                var options = await history.SeceneklerAsync(actor, program.Id, default);
                var available = options?.Donemler.SingleOrDefault(d => d.Id == period.Id);
                if (available is not null && options!.Dersler.Count > 0)
                {
                    var rows = options.Dersler.Skip(((period.AkademikYilBaslangici - 2024) * 2 + (int)period.Yariyil - 1) * 2)
                        .Take(3).ToList();
                    if (rows.Count == 0) rows = options.Dersler.Take(3).ToList();
                    var result = await history.AktarAsync(actor, new() { ProgramId = program.Id, DonemId = period.Id,
                        ProgramSurum = options.ProgramSurum, SablonSurum = options.SablonSurum, DonemSurum = available.Surum,
                        Gerekce = "Geçmiş dönem transkriptindeki ders ve notlar koordinatör tarafından aktarıldı.",
                        Satirlar = rows.Select((r, i) => new GecmisDersSatiri { DersId = r.Id, Not = i == 2 ? "FF" : "BB",
                            SayisalNot = i == 2 ? 35 : 77, Durum = i == 2 ? DersDenemeDurumu.Kaldi : DersDenemeDurumu.Gecti,
                            GecilenDonemId = i == 2 ? null : period.Id }).ToList() }, default);
                    if (result.Sonuc != DersDenemeSonucu.Basarili) throw new InvalidOperationException($"Geçmiş aktarımı: {no} / {period.Ad} / {result.Sonuc}");
                }
                db.ChangeTracker.Clear();
                var old = await db.GanoKontrolKayitlari.AsNoTracking().Where(g => g.ProgramId == program.Id && g.DonemId == period.Id).ToListAsync();
                var main = old.SingleOrDefault(g => g.Kapsam == GanoKapsami.AnaDal);
                var extra = old.SingleOrDefault(g => g.Kapsam != GanoKapsami.AnaDal);
                var sıra = periods.IndexOf(period); var sonHane = int.Parse(no[^1..]);
                var anaDal = sonHane % 3 switch { 0 when sıra >= 2 => 2.40m, 1 when sıra == 1 => 2.60m, _ => 3.20m };
                var programGano = program.Tur == OgrenciProgramTuru.YanDal && sonHane % 3 == 0 && sıra >= 2 ? 1.80m : 3.10m;
                var resultGano = await gano.KaydetAsync(actor, new() { ProgramId = program.Id,
                    Donem = $"{period.AkademikYilBaslangici + (period.Yariyil == AkademikYariyil.Bahar ? 1 : 0)} {(period.Yariyil == AkademikYariyil.Guz ? "Güz" : "Bahar")}",
                    AnaDalGano = (main?.Gano ?? anaDal).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ProgramGano = (extra?.Gano ?? programGano).ToString(System.Globalization.CultureInfo.InvariantCulture),
                    AnaDalKaynak = main?.Kaynak ?? "Onaylı ana dal transkripti", Gerekce = "Geçmiş ders ve GANO kayıtlarının dönem uyumu kontrol edildi.",
                    AnaDalSurum = main is null ? null : Convert.ToBase64String(main.RowVersion), ProgramSurum = extra is null ? null : Convert.ToBase64String(extra.RowVersion) });
                if (resultGano != GanoKayitSonucu.Basarili) throw new InvalidOperationException($"GANO: {no} / {period.Ad} / {resultGano}");
                db.ChangeTracker.Clear();
                var text = $"{period.Ad}: ders listesi ve transkript kontrolü tamamlandı.";
                if (!await db.SohbetMesajlari.AnyAsync(m => m.OgrenciId == program.OgrenciId && m.Metin == text))
                {
                    var sent = new DateTimeOffset(period.AkademikYilBaslangici + (period.Yariyil == AkademikYariyil.Bahar ? 1 : 0), period.Yariyil == AkademikYariyil.Guz ? 10 : 3, 15, 12, 0, 0, TimeSpan.FromHours(3));
                    db.SohbetMesajlari.Add(new() { Id = Guid.NewGuid(), OgrenciId = program.OgrenciId, GonderenKullaniciId = program.OgrenciId, Metin = text, GonderimAni = sent, OkunmaAni = sent.AddMinutes(10) });
                    db.SohbetMesajlari.Add(new() { Id = Guid.NewGuid(), OgrenciId = program.OgrenciId, GonderenKullaniciId = actor, Metin = "Belgelerinizi ve notlarınızı dönem üzerinden kontrol edebilirsiniz.", GonderimAni = sent.AddMinutes(11) });
                    await db.SaveChangesAsync();
                }
                count++;
            }
            Console.WriteLine($"Teslim geçmişi hazır: {no}");
        }
        Console.WriteLine($"Üç yıllık sunum: {count} öğrenci-dönem kontrol edildi. Mevcut notlar/listeler/parolalar silinmedi veya değiştirilmedi.");
    }
}
