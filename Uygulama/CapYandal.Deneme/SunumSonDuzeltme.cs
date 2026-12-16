using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız doğrulanmış yeni sunum kopyasını hazırlar; ana/test veritabanlarını değiştirmez.
internal static class SunumSonDuzeltme
{
    internal static async Task HazirlaAsync(IServiceProvider services, string root)
    {
        if (!Path.GetFileName(root).StartsWith("sunum-hazirlik-", StringComparison.Ordinal) ||
            File.Exists(Path.Combine(root, "gmail-demo.etkin"))) throw new InvalidOperationException("Ayrı sunum kopyası gerekli.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var students = await db.Users.Where(x => x.OgrenciNo != null).OrderBy(x => x.OgrenciNo).ToListAsync();
        if (students.Count != 28 || students.Any(x => !Regex.IsMatch(x.OgrenciNo!, @"\A900000[12][0-9]{2}\z")))
            throw new InvalidOperationException("Başlangıç öğrenci kümesi farklı.");
        var actor = await db.Users.SingleAsync(x => x.UserName == "koordinator");
        var credentials = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in new[] { "BASLANGIC.html", "KULLANICI_TESTI_GIRISLERI.html" })
            foreach (Match row in Regex.Matches(await File.ReadAllTextAsync(Path.Combine(root, file)), @"<tr>\s*<td>([^<]+)</td>\s*<td>([^<]+)</td>\s*</tr>"))
                credentials[WebUtility.HtmlDecode(row.Groups[1].Value)] = WebUtility.HtmlDecode(row.Groups[2].Value);
        await using var tx = await db.Database.BeginTransactionAsync();
        var oldLabel = await db.Mufredatlar.SingleOrDefaultAsync(x => x.Ad == "Test Müfredatı");
        if (oldLabel is not null)
        {
            var previousName = oldLabel.Ad;
            oldLabel.Ad = $"{oldLabel.BaslangicYili} Müfredatı";
            foreach (var item in await db.DersSablonlari.Where(x => x.MufredatId == oldLabel.Id).ToListAsync())
                item.MufredatAdi = oldLabel.Ad;
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "Mufredat", VarlikAnahtari = oldLabel.Id.ToString(),
                Islem = "SablonAdDegistir", YapanKullaniciId = actor.Id, IslemAni = DateTimeOffset.UtcNow,
                OncekiDeger = JsonSerializer.Serialize(new { Ad = previousName }), YeniDeger = JsonSerializer.Serialize(new { oldLabel.Ad }) });
        }
        var templates = await db.DersSablonlari.Where(x => x.Tur == OgrenciProgramTuru.YanDal && x.EtkinMi && db.SablonDersleri.Any(d => d.SablonId == x.Id && d.EtkinMi)).ToListAsync();
        var source = await db.SablonDersleri.AsNoTracking().Where(x => x.Kod == "3301552" && x.EtkinMi && x.Akts == 5)
            .OrderBy(x => x.SablonId).FirstAsync();
        foreach (var template in templates)
        {
            var total = await db.SablonDersleri.Where(x => x.SablonId == template.Id && x.EtkinMi).SumAsync(x => x.Akts ?? 0);
            if (total == 30) continue;
            if (total != 25) throw new InvalidOperationException($"Yan Dal katalog toplamı beklenmedik: {template.Id} / {total}.");
            var course = await db.Dersler.SingleOrDefaultAsync(x => x.Tur == OgrenciProgramTuru.YanDal && x.KaynakAnaDal == null && x.Kod == source.Kod);
            if (course is null)
            {
                course = new() { Id = Guid.NewGuid(), Tur = OgrenciProgramTuru.YanDal, HedefBolum = "Bilgisayar Mühendisliği", Kod = source.Kod!, Ad = source.Ad!, Akts = source.Akts!.Value };
                db.Dersler.Add(course);
            }
            db.SablonDersleri.Add(new() { SablonId = template.Id, DersId = course.Id, Kod = source.Kod, Ad = source.Ad,
                Kredi = source.Kredi, Akts = source.Akts, MufredatYariyili = source.MufredatYariyili, Tur = source.Tur });
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "DersSablonu", VarlikAnahtari = template.Id.ToString(),
                Islem = "SablonDuzenle", YapanKullaniciId = actor.Id, IslemAni = DateTimeOffset.UtcNow,
                OncekiDeger = "{\"Akts\":25}", YeniDeger = JsonSerializer.Serialize(new { Akts = 30, DersKodu = source.Kod, Gerekce = "Sunum kataloğu mevcut derslerden tamamlandı; resmî Yan Dal protokolü olarak kullanılmaz." }) });
            await db.SaveChangesAsync();
        }
        var html = new StringBuilder("<!doctype html><html lang=tr><meta charset=utf-8><title>Giriş Bilgileri</title><table>");
        foreach (var student in students)
        {
            var number = student.OgrenciNo!;
            if (!credentials.TryGetValue(number, out var password) || !await users.CheckPasswordAsync(student, password))
            {
                password = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)) + "aA1!";
                if (await users.HasPasswordAsync(student) && !(await users.RemovePasswordAsync(student)).Succeeded)
                    throw new InvalidOperationException("Sunum erişimi hazırlanamadı.");
                if (!(await users.AddPasswordAsync(student, password)).Succeeded) throw new InvalidOperationException("Sunum parolası hazırlanamadı.");
                db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "OgrenciProgrami",
                    VarlikAnahtari = (await db.OgrenciProgramlari.SingleAsync(x => x.OgrenciId == student.Id)).Id.ToString(),
                    Islem = "SunumGirisHazirla", YapanKullaniciId = actor.Id, IslemAni = DateTimeOffset.UtcNow,
                    YeniDeger = "{\"ErisimHazir\":true}" });
            }
            html.Append($"<tr><td>{number}</td><td>{WebUtility.HtmlEncode(password)}</td></tr>");
        }
        html.Append("</table></html>");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        await File.WriteAllTextAsync(Path.Combine(root, "KULLANICI_TESTI_GIRISLERI.html"), html.ToString());
        await GirisBilgileri.YazAsync(root);
        Console.WriteLine("Sunum kataloğu 30 AKTS; 28 öğrenci giriş bilgisi hazır. Mevcut dönem ve geçmişler korundu.");
    }
}
