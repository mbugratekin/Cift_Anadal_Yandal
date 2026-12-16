using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Dersler;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Text.RegularExpressions;

namespace CapYandal.Deneme;

// Teslim verisinde kabul yılına göre eski/yeni müfredat ilişkisini hazırlar.
internal static class TeslimMufredatlari
{
    internal static async Task HazirlaAsync(IServiceProvider services, string root)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        await PersonelHesabiniDuzenle("ilker.ozkan", "koordinator", "Koordinatör", "Hesabı", "koordinator@selcuk.edu.tr");
        await PersonelHesabiniDuzenle("fatih.basciftci", "bolum.baskani", "Bölüm Başkanı", "Hesabı", "bolum.baskani@selcuk.edu.tr");
        var accountHtml = await File.ReadAllTextAsync(Path.Combine(root, "BASLANGIC.html"));
        foreach (var login in new[] { "koordinator", "bolum.baskani", "900000102", "900000107" })
        {
            var match = Regex.Match(accountHtml, $"<tr><td>{Regex.Escape(login)}</td><td>([^<]+)</td></tr>");
            var user = await users.FindByNameAsync(login);
            if (!match.Success || user is null) throw new InvalidOperationException("Teslim hesabı dosya ile eşleşmedi: " + login);
            var password = WebUtility.HtmlDecode(match.Groups[1].Value);
            if (!await users.CheckPasswordAsync(user, password))
            {
                var token = await users.GeneratePasswordResetTokenAsync(user);
                var reset = await users.ResetPasswordAsync(user, token, password);
                if (!reset.Succeeded) throw new InvalidOperationException("Teslim hesabı parolası doğrulanamadı: " + login);
            }
        }
        var actor = await db.Users.Where(x => x.UserName == "koordinator" || x.UserName == "ilker.ozkan")
            .Select(x => x.Id).SingleAsync();

        var versions = await db.Mufredatlar.OrderBy(x => x.BaslangicYili).ToListAsync();
        if (versions.Count != 0)
        {
            var production = versions.Where(x => x.Ad is not ("Taslak/Deneme Müfredatı" or "Test Müfredatı")).OrderBy(x=>x.BaslangicYili).ToArray();
            if (production.Length == 2)
            {
                production[0].Ad="Eski Müfredat"; production[0].BaslangicYili=2022;
                production[1].Ad="Yeni Müfredat"; production[1].BaslangicYili=2023;
                var linked=await db.DersSablonlari.Where(x=>x.MufredatId==production[0].Id||x.MufredatId==production[1].Id).ToListAsync();
                foreach(var template in linked) template.MufredatAdi=template.MufredatId==production[0].Id?"Eski Müfredat":"Yeni Müfredat";
                var savedPrograms=await db.OgrenciProgramlari.ToListAsync();
                foreach(var program in savedPrograms.Where(x=>x.MufredatSablonId.HasValue&&x.KabulAkademikYilBaslangici.HasValue))
                {
                    var curriculumId=program.KabulAkademikYilBaslangici>=2023?production[1].Id:production[0].Id;
                    var target=linked.Single(x=>x.MufredatId==curriculumId&&x.Tur==program.Tur&&x.KaynakAnaDal==(program.Tur==OgrenciProgramTuru.Cap?program.KaynakAnaDal:null));
                    if(program.MufredatSablonId==target.Id)continue;
                    program.MufredatSablonId=target.Id;
                }
                await db.SaveChangesAsync();
                await YandalAdiniSadelestir();
                await DenemeMufredatiniHazirla();
                return;
            }
            throw new InvalidOperationException("Beklenmeyen müfredat sürümleri var; otomatik değiştirilmedi.");
        }

        var oldTemplates = await db.DersSablonlari
            .Where(x => x.HedefBolum == "Bilgisayar Mühendisliği").OrderBy(x => x.Tur).ThenBy(x => x.KaynakAnaDal).ToListAsync();
        if (oldTemplates.Count != 3 || oldTemplates.Any(x => x.MufredatId != null))
            throw new InvalidOperationException("Başlangıç müfredatları beklenen üç program listesiyle eşleşmedi.");

        var now = DateTimeOffset.UtcNow;
        var oldVersion = new Mufredat { Id = Guid.NewGuid(), Ad = "Eski Müfredat", BaslangicYili = 2022,
            EtkinMi = true, OlusturanKullaniciId = actor, OlusturmaAni = now };
        var newVersion = new Mufredat { Id = Guid.NewGuid(), Ad = "Yeni Müfredat", BaslangicYili = 2023,
            EtkinMi = true, OlusturanKullaniciId = actor, OlusturmaAni = now };
        db.Mufredatlar.AddRange(oldVersion, newVersion);

        var newTemplates = new Dictionary<Guid, Guid>();
        foreach (var oldTemplate in oldTemplates)
        {
            oldTemplate.MufredatId = oldVersion.Id;
            oldTemplate.MufredatAdi = oldVersion.Ad;
            if (oldTemplate.Tur == OgrenciProgramTuru.YanDal) oldTemplate.Ad = "Yan Dal";
            var newId = Guid.NewGuid();
            newTemplates[oldTemplate.Id] = newId;
            db.DersSablonlari.Add(new DersSablonu {
                Id = newId, MufredatId = newVersion.Id, Tur = oldTemplate.Tur, HedefBolum = oldTemplate.HedefBolum,
                KaynakAnaDal = oldTemplate.KaynakAnaDal, Ad = oldTemplate.Ad, MufredatNo = oldTemplate.MufredatNo + 1,
                MufredatAdi = newVersion.Ad, EtkinMi = true, OlusturanKullaniciId = actor, OlusturulmaAni = now });
        }
        await db.SaveChangesAsync();
        await DenemeMufredatiniHazirla();

        var oldIds = oldTemplates.Select(x => x.Id).ToArray();
        var courses = await db.SablonDersleri.AsNoTracking().Where(x => oldIds.Contains(x.SablonId)).ToListAsync();
        foreach (var course in courses)
            db.SablonDersleri.Add(new SablonDersi { SablonId = newTemplates[course.SablonId], DersId = course.DersId,
                MufredatYariyili = course.MufredatYariyili, Tur = course.Tur, EtkinMi = course.EtkinMi,
                Kod = course.Kod, Ad = course.Ad, Akts = course.Akts, Kredi = course.Kredi });

        var programs = await db.OgrenciProgramlari.ToListAsync();
        foreach (var program in programs.Where(x => x.KabulAkademikYilBaslangici >= 2023 && x.MufredatSablonId.HasValue))
            program.MufredatSablonId = newTemplates[program.MufredatSablonId!.Value];

        db.DegisiklikGecmisi.Add(new DegisiklikGecmisi { Id = Guid.NewGuid(), VarlikTuru = nameof(Mufredat),
            VarlikAnahtari = newVersion.Id.ToString(), Islem = "TeslimMufredatSurumleri", YapanKullaniciId = actor, IslemAni = now,
            YeniDeger = JsonSerializer.Serialize(new { EskiBaslangic = 2022, YeniBaslangic = 2023, ProgramSayisi = programs.Count }) });
        await db.SaveChangesAsync();

        var mismatch = await (from list in db.DersSecimleri
                              join program in db.OgrenciProgramlari on list.ProgramId equals program.Id
                              where list.SablonId != program.MufredatSablonId
                              select list.Id).CountAsync();
        if (mismatch != 0) throw new InvalidOperationException("Geçmiş ders listesi ile program müfredatı eşleşmiyor.");
        Console.WriteLine("Teslim müfredatları hazır: Eski Müfredat ve Yeni Müfredat; 2023 kabul sınırına göre atamalar doğrulandı.");

        async Task YandalAdiniSadelestir()
        {
            var denemeId = await db.Mufredatlar.Where(x => x.Ad == "Taslak/Deneme Müfredatı" || x.Ad == "Test Müfredatı").Select(x => (Guid?)x.Id).SingleOrDefaultAsync();
            var yandalSablonlari = await db.DersSablonlari.Where(x => x.Tur == OgrenciProgramTuru.YanDal && x.MufredatId != denemeId).ToListAsync();
            if (yandalSablonlari.Count != 2 || yandalSablonlari.Any(x => x.MufredatId == null))
                throw new InvalidOperationException("Yan Dal müfredat sürümleri doğrulanamadı; adlar değiştirilmedi.");
            var degisenler = yandalSablonlari.Where(x => x.Ad != "Yan Dal").ToArray();
            if (degisenler.Length == 0) return;
            foreach (var sablon in degisenler) sablon.Ad = "Yan Dal";
            db.DegisiklikGecmisi.Add(new DegisiklikGecmisi { Id = Guid.NewGuid(), VarlikTuru = nameof(DersSablonu),
                VarlikAnahtari = "YanDalDersListeleri", Islem = "TeslimYandalAdiSadelestir", YapanKullaniciId = actor,
                IslemAni = DateTimeOffset.UtcNow, YeniDeger = JsonSerializer.Serialize(new { Ad = "Yan Dal", SurumSayisi = degisenler.Length }) });
            await db.SaveChangesAsync();
        }

        async Task DenemeMufredatiniHazirla()
        {
            var existingTest=await db.Mufredatlar.SingleOrDefaultAsync(x => x.Ad == "Taslak/Deneme Müfredatı" || x.Ad == "Test Müfredatı");
            if(existingTest is not null)
            {
                existingTest.Ad="Test Müfredatı";existingTest.BaslangicYili=2027;
                foreach(var template in await db.DersSablonlari.Where(x=>x.MufredatId==existingTest.Id).ToListAsync()) template.MufredatAdi=existingTest.Ad;
                await db.SaveChangesAsync();return;
            }
            var result = await scope.ServiceProvider.GetRequiredService<MufredatYonetimiServisi>().EkleAsync(actor,
                new MufredatEkleModel { Ad = "Test Müfredatı", BaslangicYili = 2027 }, CancellationToken.None);
            if (result != SablonKayitSonucu.Basarili) throw new InvalidOperationException("Deneme müfredatı hazırlanamadı: " + result);
        }

        async Task PersonelHesabiniDuzenle(string eskiAd, string yeniAd, string ad, string soyad, string eposta)
        {
            var user = await users.FindByNameAsync(yeniAd) ?? await users.FindByNameAsync(eskiAd)
                ?? throw new InvalidOperationException("Teslim personel hesabı bulunamadı: " + yeniAd);
            user.Ad = ad; user.Soyad = soyad;
            var nameResult = await users.SetUserNameAsync(user, yeniAd);
            var mailResult = await users.SetEmailAsync(user, eposta);
            user.EmailConfirmed = true;
            var updateResult = await users.UpdateAsync(user);
            if (!nameResult.Succeeded || !mailResult.Succeeded || !updateResult.Succeeded)
                throw new InvalidOperationException("Teslim personel hesabı güncellenemedi: " + yeniAd);
        }
    }
}
