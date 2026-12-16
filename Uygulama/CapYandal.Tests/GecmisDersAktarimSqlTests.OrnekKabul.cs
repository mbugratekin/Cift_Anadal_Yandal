using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Security;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    // Normal HTTP formları, gerçek Identity bağlantısı ve yalnız bellek e-posta taşıyıcısı.
    // Kalıcı veri/SMTP veya uygulamada herkese açık test endpoint'i oluşturmaz.
    private static async Task OnOgrenciIlkGirisVeFotografKabul(
        IServiceProvider services, HttpClient coordinator, Guid yanDalTemplate,
        BellekEpostaGonderici mail, string password, Func<HttpClient> client,
        Func<HttpClient, string, Dictionary<string, string>, string, Task<HttpResponseMessage>> post)
    {
        var portraitRoot = Environment.GetEnvironmentVariable("CAPYANDAL_TEST_PORTRE_KLASORU")
            ?? throw new InvalidOperationException("Beş kullanıcı test portresinin klasörü gerekli.");
        var sources = new[] { "Elektrik-Elektronik Mühendisliği", "Makine Mühendisliği" };
        var templates = new Dictionary<string, Guid>();
        foreach (var source in sources)
        {
            using var added = await post(coordinator, "/Sablon/Ekle", new()
            {
                ["Tur"] = "1", ["KaynakAnaDal"] = source, ["MufredatNo"] = "1",
                ["MufredatAdi"] = "Sentetik 2026 ÇAP - " + source
            }, "/Panel/AkademikKosullar");
            Assert.Equal(HttpStatusCode.OK, added.StatusCode);
            using var scope = services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var template = await db.DersSablonlari.AsNoTracking().SingleAsync(x => x.MufredatAdi == "Sentetik 2026 ÇAP - " + source);
            templates.Add(source, template.Id);
            // Yeni ve ileride değişebilecek kod önekleri gerçek katalog POST'unda kabul edilir.
            using var saved = await post(coordinator, "/Sablon/Kaydet", new()
            {
                ["SablonId"] = template.Id.ToString(), ["Surum"] = Convert.ToBase64String(template.RowVersion),
                ["Dersler[0].Kod"] = "3301156", ["Dersler[0].Ad"] = "Sentetik giriş dersi",
                ["Dersler[0].Kredi"] = "3", ["Dersler[0].Akts"] = "4", ["Dersler[0].Tur"] = "1", ["Dersler[0].MufredatYariyili"] = "1",
                ["Dersler[1].Kod"] = "3321156", ["Dersler[1].Ad"] = "Sentetik gelecek kod denetimi",
                ["Dersler[1].Kredi"] = "3", ["Dersler[1].Akts"] = "4", ["Dersler[1].Tur"] = "1", ["Dersler[1].MufredatYariyili"] = "1"
            }, "/Panel/Dokumanlar");
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(2, await db.SablonDersleri.CountAsync(x => x.SablonId == template.Id));
        }

        var names = new[] { ("Deniz", "Yılmaz"), ("Eren", "Kaya"), ("Elif", "Demir"), ("Arda", "Çelik"), ("İpek", "Şahin"),
            ("Duru", "Yıldız"), ("Bora", "Aydın"), ("Selin", "Arslan"), ("Mert", "Koç"), ("Ece", "Aksoy") };
        var sampleIds = new List<Guid>(); var hashes = new HashSet<string>();
        for (var index = 0; index < names.Length; index++)
        {
            var number = "900000" + (101 + index); var source = sources[index % sources.Length];
            var fields = new Dictionary<string, string>
            {
                ["OgrenciNo"] = number, ["Ad"] = names[index].Item1, ["Soyad"] = names[index].Item2,
                ["KurumsalEposta"] = "sentetik.kabul." + number + "@selcuk.edu.tr", ["KaynakAnaDal"] = source,
                ["Tur"] = index < 5 ? "1" : "2", ["MufredatSablonId"] = (index < 5 ? templates[source] : yanDalTemplate).ToString(),
                ["BaslangicTarihi"] = "2026-09-21", ["KabulAkademikYilBaslangici"] = "2026", ["KabulYariyili"] = "1"
            };
            if (index == 0)
            {
                var calls = mail.CagriSayisi;
                using var rejected = await post(coordinator, "/OgrenciKayit/Ekle", new(fields) { ["KurumsalEposta"] = "sentetik@example.invalid" }, "/OgrenciKayit/Ekle");
                Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
                Assert.Contains("@selcuk.edu.tr", WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));
                using var rejectedStaff = await post(coordinator, "/PersonelHesap/Hazirla", new()
                {
                    ["Ad"] = "Sentetik", ["Soyad"] = "Alan", ["KullaniciAdi"] = "sentetik.alan.reddi",
                    ["KurumsalEposta"] = "sentetik@selcuk.edu.tr.example.invalid", ["Rol"] = UygulamaRolleri.BolumBaskani
                }, "/PersonelHesap");
                Assert.Equal(HttpStatusCode.BadRequest, rejectedStaff.StatusCode);
                Assert.Equal(calls, mail.CagriSayisi);
                using var scope = services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.False(await db.Users.AnyAsync(x => x.OgrenciNo == number || x.UserName == "sentetik.alan.reddi"));
            }

            var before = mail.CagriSayisi;
            using (var registered = await post(coordinator, "/OgrenciKayit/Ekle", fields, "/OgrenciKayit/Ekle"))
                Assert.Equal(HttpStatusCode.Redirect, registered.StatusCode);
            Assert.Equal(before + 1, mail.CagriSayisi); Assert.Equal(fields["KurumsalEposta"], mail.Ileti!.Alici);
            var link = new Uri(Regex.Match(mail.Ileti.Govde, @"https://\S+").Value);
            var query = QueryHelpers.ParseQuery(link.Query).ToDictionary(x => x.Key, x => x.Value.ToString());
            var id = Guid.Parse(query["UserId"]); sampleIds.Add(id);
            using var student = client();
            var firstPassword = new Dictionary<string, string>(query) { ["YeniParola"] = password, ["YeniParolaTekrar"] = password };
            using (var initialized = await post(student, link.PathAndQuery, firstPassword, link.PathAndQuery))
                Assert.Equal(HttpStatusCode.Redirect, initialized.StatusCode);
            using (var usedLink = await student.GetAsync(link.PathAndQuery))
                Assert.Contains("Bağlantı geçersiz", WebUtility.HtmlDecode(await usedLink.Content.ReadAsStringAsync()));
            using (var loggedIn = await post(student, "/Hesap/Giris", new() { ["KullaniciAdi"] = number, ["Parola"] = password }, "/Hesap/Giris"))
                Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);
            using (var panel = await student.GetAsync("/Panel/Ogrenci")) Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
            using (var contact = await post(student, "/Hesap/KisiselEpostaKaydet", new()
                { ["KisiselEposta"] = "sentetik.iletisim." + number + "@example.invalid" }, "/Panel/Ogrenci"))
                Assert.Equal(HttpStatusCode.OK, contact.StatusCode);

            var portraitIndex = index < 3 ? index + 1 : index is >= 5 and < 7 ? index - 1 : 0;
            if (portraitIndex > 0)
            {
                var bytes = await File.ReadAllBytesAsync(Path.Combine(portraitRoot, "portre-" + portraitIndex + ".png"));
                var html = await (await student.GetAsync("/Panel/Ogrenci")).Content.ReadAsStringAsync();
                var token = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
                async Task<HttpResponseMessage> Upload()
                {
                    using var form = new MultipartFormDataContent();
                    form.Add(new StringContent(WebUtility.HtmlDecode(token.Groups[1].Value)), "__RequestVerificationToken");
                    form.Add(new StringContent("true"), "onay");
                    var content = new ByteArrayContent(bytes); content.Headers.ContentType = new("image/png");
                    form.Add(content, "fotograf", "portre-" + portraitIndex + ".png");
                    return await student.PostAsync("/Profil/FotografOnayla", form);
                }
                using (var upload = await Upload()) Assert.Equal(HttpStatusCode.Redirect, upload.StatusCode);
                using (var duplicate = await Upload()) Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
                using var photo = await student.GetAsync("/Profil/Fotograf"); Assert.Equal(HttpStatusCode.OK, photo.StatusCode);
                Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);
                var normalized = await photo.Content.ReadAsByteArrayAsync();
                using var bitmap = SKBitmap.Decode(normalized); Assert.NotNull(bitmap);
                Assert.Equal(300, bitmap.Width); Assert.Equal(400, bitmap.Height);
                Assert.True(hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(normalized))));
            }
            else
            {
                using var noPhoto = await student.GetAsync("/Profil/Fotograf"); Assert.Equal(HttpStatusCode.NotFound, noPhoto.StatusCode);
            }
            using var scopeCheck = services.CreateScope(); var stored = scopeCheck.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await stored.Users.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.True(user.EmailConfirmed); Assert.NotNull(user.PasswordHash);
            Assert.Equal(fields["KurumsalEposta"], user.Email);
            Assert.EndsWith("@example.invalid", user.BekleyenKisiselEposta);
            Assert.False(user.KisiselEpostaOnayliMi);
        }
        using var finalScope = services.CreateScope(); var finalDb = finalScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(10, await finalDb.OgrenciProgramlari.CountAsync(x => sampleIds.Contains(x.OgrenciId)));
        Assert.Equal(5, await finalDb.KullaniciFotograflari.CountAsync(x => sampleIds.Contains(x.KullaniciId)));
        Assert.Equal(5, hashes.Count);
    }
}
