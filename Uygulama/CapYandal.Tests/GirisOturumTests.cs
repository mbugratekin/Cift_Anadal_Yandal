using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Eposta;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace CapYandal.Tests;

[Collection("Yalıtılmış SQL kabul")]
public sealed partial class GirisOturumTests
{
    private sealed class CapturingEpostaGonderici : IEpostaGonderici
    {
        private readonly List<EpostaIletisi> iletiler = [];
        public IReadOnlyList<EpostaIletisi> Iletiler => iletiler;
        public bool BildirimHatasi { get; set; }
        public bool DogrulamaHatasi { get; set; }
        public bool DavetHatasi { get; set; }
        public bool SifirlamaHatasi { get; set; }
        public EpostaGonderimSonucu? SifirlamaSonucu { get; set; }

        public Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi ileti, CancellationToken cancellationToken = default)
        {
            if (DavetHatasi && ileti.Konu == "Selçuk Üniversitesi ÇAP / Yan Dal — öğrenci hesabınız")
                throw new InvalidOperationException("Sentetik ilk davet hatası.");
            if (DogrulamaHatasi && ileti.Konu == "ÇAP / Yan Dal kişisel e-posta doğrulama")
                throw new InvalidOperationException("Sentetik doğrulama gönderim hatası.");
            if (BildirimHatasi && ileti.Konu == "ÇAP / Yan Dal şifreniz değiştirildi")
                throw new InvalidOperationException("Sentetik bildirim gönderim hatası.");
            if (ileti.Konu == "ÇAP / Yan Dal şifre sıfırlama")
            {
                if (SifirlamaHatasi)
                    throw new InvalidOperationException("Sentetik parola sıfırlama gönderim hatası.");
                if (SifirlamaSonucu is { } ozelSonuc && ozelSonuc != EpostaGonderimSonucu.SmtpSunucusuKabulEtti)
                    return Task.FromResult(ozelSonuc);
            }
            iletiler.Add(ileti);
            return Task.FromResult(EpostaGonderimSonucu.SmtpSunucusuKabulEtti);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required SqlConnection Connection { get; init; }
        public required SqlTransaction Transaction { get; init; }
        public required WebApplicationFactory<Program> Factory { get; init; }
        public required HttpClient Client { get; init; }
        public required UygulamaKullanicisi User { get; init; }
        public required string Password { get; init; }
        public required TestClock Clock { get; init; }
        public required CapturingEpostaGonderici EpostaGonderici { get; init; }

        public static async Task<Fixture> Create(string role = UygulamaRolleri.Ogrenci, bool personalConfirmed = true,
            bool activeProgram = true, bool forcedChange = false, bool accountActive = true,
            bool institutionalConfirmed = true, bool emailEnabled = false, bool expiredTokens = false,
            System.Data.IsolationLevel isolationLevel = System.Data.IsolationLevel.Serializable)
        {
            var connection = new SqlConnection(YalitilmisSqlKabul.Baglanti);
            await connection.OpenAsync();
            var transaction = (SqlTransaction)await connection.BeginTransactionAsync(isolationLevel);
            var clock = new TestClock();
            var emailSender = new CapturingEpostaGonderici();
            var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
            builder.UseSetting("ConnectionStrings:CapYandal", YalitilmisSqlKabul.Baglanti);
                builder.UseEnvironment("Development");
                builder.ConfigureLogging(logging => logging.ClearProviders());
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<AppDbContext>();
                    services.RemoveAll<IEpostaGonderici>();
                    services.AddSingleton<IEpostaGonderici>(emailSender);
                    services.RemoveAll<IOptions<EpostaGonderimOptions>>();
                    services.AddSingleton<IOptions<EpostaGonderimOptions>>(Options.Create(new EpostaGonderimOptions
                    {
                        Etkin = emailEnabled,
                        Sunucu = "smtp.example.invalid",
                        Port = 587,
                        GonderenAdresi = "sender@example.invalid",
                        TestAlicisi = "test@example.invalid",
                        UygulamaAdresi = "https://localhost"
                    }));
                    services.ConfigureApplicationCookie(options => options.TimeProvider = clock);
                    if (expiredTokens)
                        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromSeconds(-1));
                    services.AddScoped(_ =>
                    {
                        var database = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
                        database.Database.UseTransaction(transaction);
                        return database;
                    });
                });
            });
            try
            {
                using var scope = factory.Services.CreateScope();
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = role })).Succeeded);
                var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                var student = role == UygulamaRolleri.Ogrenci;
                var user = new UygulamaKullanicisi
                {
                    Id = Guid.NewGuid(), UserName = student ? "000000010" : "personel.test", Ad = "Test", Soyad = "Kullanıcısı",
                    OgrenciNo = student ? "000000010" : null,
                    Email = $"kurumsal-{Guid.NewGuid():N}@test.invalid", EmailConfirmed = institutionalConfirmed,
                    KisiselEposta = student && personalConfirmed ? $"kisisel-{Guid.NewGuid():N}@test.invalid" : null,
                    KisiselEpostaOnayliMi = student && personalConfirmed, AktifMi = accountActive,
                    ParolaDegisikligiZorunlu = forcedChange,
                    GeciciParolaBitisAni = forcedChange ? DateTimeOffset.UtcNow.AddMinutes(20) : null,
                    LockoutEnabled = true
                };
                const string password = "Mv8!rK2#qZ6%uH4@";
                Assert.True((await users.CreateAsync(user, password)).Succeeded);
                Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
                if (student)
                {
                    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    database.Add(new OgrenciProgrami
                    {
                        Id = Guid.NewGuid(), OgrenciId = user.Id, Tur = OgrenciProgramTuru.Cap,
                        HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = "Test kaynak bölümü",
                        BaslangicTarihi = new DateOnly(2000, 9, 1), AktifMi = activeProgram
                    });
                    await database.SaveChangesAsync();
                }
                return new Fixture
                {
                    Connection = connection, Transaction = transaction, Factory = factory, User = user, Password = password,
                    Clock = clock, EpostaGonderici = emailSender,
                    Client = factory.CreateClient(new WebApplicationFactoryClientOptions
                    {
                        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = true
                    })
                };
            }
            catch
            {
                await factory.DisposeAsync();
                await transaction.RollbackAsync();
                await connection.DisposeAsync();
                throw;
            }
        }

        public async Task<HttpResponseMessage> Post(string path, IDictionary<string, string> fields, string? tokenPath = null)
        {
            var getPath = tokenPath ?? path;
            if (getPath is "/Hesap/Kurulum" or "/Hesap/KisiselEpostaKaydet") getPath = "/Panel/Ogrenci";
            var get = await Client.GetAsync(getPath);
            var html = await get.Content.ReadAsStringAsync();
            var match = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            Assert.True(match.Success, "Formda CSRF belirteci bulunamadı.");
            fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(match.Groups[1].Value);
            return await Client.PostAsync(path, new FormUrlEncodedContent(fields));
        }

        public Task<HttpResponseMessage> Login(string? password = null, string? returnUrl = null) => Post("/Hesap/Giris", new Dictionary<string, string>
        {
            ["KullaniciAdi"] = User.UserName!, ["Parola"] = password ?? Password, ["DonusAdresi"] = returnUrl ?? ""
        });

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await Factory.DisposeAsync();
            await Transaction.RollbackAsync();
            await Transaction.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private static async Task<UygulamaKullanicisi> DavetOgrencisiEkle(Fixture fixture)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = UygulamaRolleri.Ogrenci })).Succeeded);
        var service = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Ogrenci.OgrenciKayitServisi>();
        var templateId = await KayitMufredatiEkle(fixture, OgrenciProgramTuru.Cap);
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Basarili,
            await service.EkleAsync(fixture.User.Id, new CapYandal.Web.Models.OgrenciKayitModel
            {
                OgrenciNo = "000000011", Ad = "Test", Soyad = "Öğrencisi", KurumsalEposta = $"davet-{Guid.NewGuid():N}@selcuk.edu.tr",
                KaynakAnaDal = "Test ana dalı", Tur = OgrenciProgramTuru.Cap, MufredatSablonId = templateId,
                ProtokolSurumu = "kisisel", ProtokolDayanagi = "Örnek ders planı", KisiselPlan = new() { BelgeAdi = "Örnek ders planı", BelgeSurumu = "1", ToplamAkts = "4", ZorunluDersler = "9999001 | Kayıt test dersi | 4" },
                KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz
            }));
        return (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>().FindByNameAsync("000000011"))!;
    }

    private static async Task<Guid> KayitMufredatiEkle(Fixture fixture, OgrenciProgramTuru kind)
    {
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var template = new DersSablonu { Id = Guid.NewGuid(), Tur = kind,
            HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = kind == OgrenciProgramTuru.Cap ? "Test ana dalı" : null,
            Ad = "Yapay kayıt müfredatı", MufredatAdi = "Yapay kayıt müfredatı", MufredatNo = 1, OlusturanKullaniciId = fixture.User.Id, OlusturulmaAni = DateTimeOffset.UtcNow };
        var version = new Mufredat { Id = Guid.NewGuid(), Ad = template.MufredatAdi, BaslangicYili = 2020,
            OlusturanKullaniciId = fixture.User.Id, OlusturmaAni = DateTimeOffset.UtcNow };
        template.MufredatId = version.Id;
        var course = new Ders { Id = Guid.NewGuid(), Kod = "9999001", Ad = "Kayıt test dersi", Akts = 4,
            Tur = kind, HedefBolum = template.HedefBolum, KaynakAnaDal = template.KaynakAnaDal };
        db.Mufredatlar.Add(version); db.Dersler.Add(course);
        db.KaynakAnaDallar.Add(new() { Id = Guid.NewGuid(), Tur = kind, Ad = "Test ana dalı" });
        db.SablonDersleri.Add(new SablonDersi { SablonId = template.Id, DersId = course.Id, Kod = course.Kod,
            Ad = course.Ad, Kredi = 3, Akts = course.Akts, MufredatYariyili = 1, Tur = DersTuru.Zorunlu });
        db.DersSablonlari.Add(template); await db.SaveChangesAsync();
        return template.Id;
    }

    [SqlServerFact]
    public async Task KoordinatorOgrenciKaydiParolasizVeGecmisleOlusur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope = fixture.Factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = UygulamaRolleri.Ogrenci })).Succeeded);
        await fixture.Login();
        var templateId = await KayitMufredatiEkle(fixture, OgrenciProgramTuru.YanDal);
        var formHtml = await Body(await fixture.Client.GetAsync("/OgrenciKayit/Ekle"));
        Assert.Contains("class=\"account-box registration-box\"", formHtml);
        Assert.Contains("class=\"registration-grid\"", formHtml);
        Assert.Contains("class=\"panel-nav\"", formHtml);
        Assert.Contains("aria-label=\"Koordinatör menüsü\"", formHtml);
        Assert.Contains("aria-current=\"page\"", formHtml);
        Assert.DoesNotContain("class=\"site-header\"", formHtml);
        Assert.DoesNotContain("class=\"account-nav\"", formHtml);
        Assert.DoesNotContain("<select name=\"MufredatSablonId\"", formHtml);
        Assert.Contains("KabulAkademikYilBaslangici", formHtml);
        Assert.DoesNotContain("name=\"BaslangicTarihi\"", formHtml);
        var fields = new Dictionary<string, string>
        {
            ["OgrenciNo"] = "000000011", ["Ad"] = " Test ", ["Soyad"] = " Öğrencisi ",
            ["KurumsalEposta"] = $"ogrenci-{Guid.NewGuid():N}@selcuk.edu.tr",
            ["KaynakAnaDal"] = " Test ana dalı ", ["Tur"] = "2", ["BaslangicTarihi"] = "2026-10-01",
            ["MufredatSablonId"] = templateId.ToString(),
            ["ProtokolSurumu"] = "kisisel", ["ProtokolDayanagi"] = "Örnek ders planı",
            ["KisiselPlan.BelgeAdi"] = "Örnek ders planı", ["KisiselPlan.BelgeSurumu"] = "1",
            ["KisiselPlan.ToplamAkts"] = "4", ["KisiselPlan.ZorunluDersler"] = "9999001 | Kayıt test dersi | 4",
            ["KabulAkademikYilBaslangici"] = "2026", ["KabulYariyili"] = "1",
            ["HedefBolum"] = "Başka bölüm", ["EmailConfirmed"] = "true", ["Rol"] = UygulamaRolleri.Koordinator,
            ["Parola"] = "BuAlanKaydedilmez1!"
        };
        var response = await fixture.Post("/OgrenciKayit/Ekle", fields);
        var errorItems = Regex.Matches(await Body(response), "<li>(.*?)</li>", RegexOptions.Singleline);
        Assert.True(response.StatusCode == HttpStatusCode.Redirect,
            string.Join("; ", errorItems.Select(match => Regex.Replace(match.Groups[1].Value, "<[^>]+>", ""))));
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user = await database.Users.SingleAsync(user => user.OgrenciNo == "000000011");
        Assert.Equal("000000011", user.UserName); Assert.Null(user.PasswordHash);
        Assert.False(user.EmailConfirmed); Assert.Null(user.KisiselEposta);
        Assert.Equal("Test", user.Ad);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        Assert.Equal(new[] { UygulamaRolleri.Ogrenci }, (await users.GetRolesAsync(user)).ToArray());
        var program = await database.OgrenciProgramlari.SingleAsync(program => program.OgrenciId == user.Id);
        Assert.Equal("Bilgisayar Mühendisliği", program.HedefBolum);
        Assert.Equal(templateId, program.MufredatSablonId);
        Assert.Equal(new DateOnly(2026, 9, 1), program.BaslangicTarihi);
        Assert.Equal("Test ana dalı", program.KaynakAnaDal); Assert.Equal(OgrenciProgramTuru.YanDal, program.Tur);
        Assert.True(await database.DegisiklikGecmisi.AnyAsync(entry => entry.VarlikAnahtari == program.Id.ToString() && entry.YapanKullaniciId == fixture.User.Id));
        Assert.Empty(fixture.EpostaGonderici.Iletiler);
        var duplicate = await fixture.Post("/OgrenciKayit/Ekle", fields);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Contains("zaten kayıtlı", await Body(duplicate));
        Assert.Equal(1, await database.OgrenciProgramlari.CountAsync(program => program.OgrenciId == user.Id));
    }

    [SqlServerFact]
    public async Task KayitRolHatasindaYarimHesapBirakmaz()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope = fixture.Factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Ogrenci.OgrenciKayitServisi>();
        var templateId = await KayitMufredatiEkle(fixture, OgrenciProgramTuru.Cap);
        var model = new CapYandal.Web.Models.OgrenciKayitModel
        {
            OgrenciNo = "000000012", Ad = "Test", Soyad = "Öğrencisi", KurumsalEposta = $"test-{Guid.NewGuid():N}@selcuk.edu.tr",
            KaynakAnaDal = "Test ana dalı", Tur = OgrenciProgramTuru.Cap, MufredatSablonId = templateId,
            ProtokolSurumu = "kisisel", ProtokolDayanagi = "Örnek ders planı", KisiselPlan = new() { BelgeAdi = "Örnek ders planı", BelgeSurumu = "1", ToplamAkts = "4", ZorunluDersler = "9999001 | Kayıt test dersi | 4" },
                KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz
        };
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Basarisiz, await service.EkleAsync(fixture.User.Id, model));
        using var checkScope = fixture.Factory.Services.CreateScope();
        var database = checkScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await database.Users.AnyAsync(user => user.OgrenciNo == model.OgrenciNo));
        model.KaynakAnaDal = " ";
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, model));
    }

    [SqlServerFact]
    public async Task DigerRollerOgrenciEkleyemez()
    {
        foreach (var role in new[] { UygulamaRolleri.Ogrenci, UygulamaRolleri.BolumBaskani, "PersonelYetkilisi" })
        {
        await using var fixture = await Fixture.Create(role);
        await fixture.Login();
        var response = await fixture.Client.GetAsync("/OgrenciKayit/Ekle");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var deniedPath = role == "PersonelYetkilisi" ? "/Hesap/Giris" : "/Hesap/Yetkisiz";
        Assert.Contains(deniedPath, response.Headers.Location!.ToString());
        var forbiddenPost = await fixture.Client.PostAsync("/OgrenciKayit/Ekle", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Contains(deniedPath, forbiddenPost.Headers.Location!.ToString());
        }
    }

    [SqlServerFact]
    public async Task OgrenciKaydiCsrfOlmadanReddedilir()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        await fixture.Login();
        var response = await fixture.Client.PostAsync("/OgrenciKayit/Ekle", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<string> Body(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static Uri ResetLink(EpostaIletisi message)
    {
        var match = Regex.Match(message.Govde, @"https://[^\s]+");
        Assert.True(match.Success);
        return new Uri(match.Value);
    }

    private static Dictionary<string, string> ResetFields(Uri link, string password)
    {
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query);
        return new Dictionary<string, string>
        {
            ["UserId"] = query["UserId"].ToString(),
            ["ResetId"] = query["ResetId"].ToString(),
            ["Token"] = query["Token"].ToString(),
            ["YeniParola"] = password,
            ["YeniParolaTekrar"] = password
        };
    }

    private static Dictionary<string, string> ConfirmationFields(Uri link)
    {
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(link.Query);
        return new Dictionary<string, string>
        {
            ["UserId"] = query["UserId"].ToString(), ["RequestId"] = query["RequestId"].ToString(),
            ["Token"] = query["Token"].ToString()
        };
    }

    [SqlServerFact]
    public async Task KisiselEpostaKurulumu_OnaydanOncePanelAcikOnayTekKullanimliVeKurumsalAdresDegismez()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false, emailEnabled: true);
        await fixture.Login();
        var address = "student.personal@example.invalid";
        var request = await fixture.Post("/Hesap/Kurulum", new Dictionary<string, string> { ["KisiselEposta"] = address });
        Assert.Equal(HttpStatusCode.Redirect, request.StatusCode);
        var message = Assert.Single(fixture.EpostaGonderici.Iletiler);
        Assert.Equal(address, message.Alici);
        var link = ResetLink(message);
        var confirmationPage = await fixture.Client.GetAsync(link.PathAndQuery);
        Assert.Contains("Kişisel e-posta doğrulama", await Body(confirmationPage));
        await KaydetOnizleme("KisiselEpostaDogrulama", await confirmationPage.Content.ReadAsStringAsync());
        var panel = await fixture.Client.GetAsync("/Panel/Ogrenci");
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        var panelHtml = await Body(panel);
        Assert.Contains(address, panelHtml);
        Assert.Contains("Doğrulanmadı", panelHtml);
        await KaydetOnizleme("OgrenciDogrulanmamisAdres", await panel.Content.ReadAsStringAsync());
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
                .FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.Null(user.KisiselEposta);
            Assert.False(user.KisiselEpostaOnayliMi);
            Assert.Equal(address, user.BekleyenKisiselEposta);
        }
        var confirmed = await fixture.Post(link.PathAndQuery, ConfirmationFields(link), tokenPath: link.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, confirmed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
                .FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.Equal(address, user.KisiselEposta);
            Assert.True(user.KisiselEpostaOnayliMi);
            Assert.Null(user.BekleyenKisiselEposta);
            Assert.Equal(fixture.User.Email, user.Email);
            Assert.True(user.EmailConfirmed);
        }
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Post(link.PathAndQuery,
            ConfirmationFields(link), tokenPath: "/Hesap/ParolaDegistir")));
        // Yeni talep eski doğrulanmış adresi değiştirmez; yeni doğrulama beklenir.
        var changed = await fixture.Post("/Hesap/Kurulum", new Dictionary<string, string>
            { ["KisiselEposta"] = "other@example.invalid" }, tokenPath: "/Hesap/ParolaDegistir");
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal(2, fixture.EpostaGonderici.Iletiler.Count);
        using var yenilemeScope = fixture.Factory.Services.CreateScope();
        var eskiAdresli = (await yenilemeScope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>().FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.Equal(address, eskiAdresli.KisiselEposta);
        Assert.True(eskiAdresli.KisiselEpostaOnayliMi);
        Assert.Equal("other@example.invalid", eskiAdresli.BekleyenKisiselEposta);
    }

    [SqlServerFact]
    public async Task KisiselEpostaKurulumu_YeniAdresEskiBaglantiyiGecersizlestirirVeAnonimOnayOturumAcmaz()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false, emailEnabled: true);
        await fixture.Login();
        foreach (var address in new[] { "first@example.invalid", "corrected@example.invalid" })
            await fixture.Post("/Hesap/Kurulum", new Dictionary<string, string> { ["KisiselEposta"] = address });
        Assert.Equal(2, fixture.EpostaGonderici.Iletiler.Count);
        var oldLink = ResetLink(fixture.EpostaGonderici.Iletiler[0]);
        var activeLink = ResetLink(fixture.EpostaGonderici.Iletiler[1]);
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(oldLink.PathAndQuery)));
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Post(oldLink.PathAndQuery,
            ConfirmationFields(oldLink), tokenPath: activeLink.PathAndQuery)));
        await fixture.Post("/Hesap/Cikis", new Dictionary<string, string>(), tokenPath: "/Hesap/Kurulum");
        var confirmed = await fixture.Post(activeLink.PathAndQuery, ConfirmationFields(activeLink), tokenPath: activeLink.PathAndQuery);
        Assert.Contains("/Hesap/Giris", confirmed.Headers.Location!.ToString());
        Assert.DoesNotContain(confirmed.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            value => value.StartsWith("__Host-CapYandal="));
        Assert.Contains("/Hesap/Giris", (await fixture.Client.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
        using var scope = fixture.Factory.Services.CreateScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
            .FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.Equal("corrected@example.invalid", user.KisiselEposta);
    }

    [SqlServerFact]
    public async Task KisiselEpostaAnaSayfaKaydi_EskiOnayliAdresiKorurCsrfVeDogrulamaGerektirir()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        await fixture.Login();
        var eski = fixture.User.KisiselEposta;
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Hesap/KisiselEpostaKaydet",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["KisiselEposta"] = "new@example.invalid" }))).StatusCode);
        var hatali = await fixture.Post("/Hesap/KisiselEpostaKaydet", new Dictionary<string, string> { ["KisiselEposta"] = "yanlis" });
        Assert.Equal(HttpStatusCode.BadRequest, hatali.StatusCode);
        var yeni = await fixture.Post("/Hesap/KisiselEpostaKaydet", new Dictionary<string, string> { ["KisiselEposta"] = "new@example.invalid" });
        Assert.Equal(HttpStatusCode.OK, yeni.StatusCode);
        Assert.Single(fixture.EpostaGonderici.Iletiler);
        var ayni = await fixture.Post("/Hesap/KisiselEpostaKaydet", new Dictionary<string, string> { ["KisiselEposta"] = "new@example.invalid" });
        Assert.Contains("\"degisti\":false", await ayni.Content.ReadAsStringAsync());
        Assert.Single(fixture.EpostaGonderici.Iletiler);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>().FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.Equal(eski, user.KisiselEposta);
            Assert.True(user.KisiselEpostaOnayliMi);
            Assert.Equal("new@example.invalid", user.BekleyenKisiselEposta);
        }
        var link = ResetLink(fixture.EpostaGonderici.Iletiler[0]);
        var onay = await fixture.Post(link.PathAndQuery, ConfirmationFields(link), link.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, onay.StatusCode);
        using var sonScope = fixture.Factory.Services.CreateScope();
        var son = (await sonScope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>().FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.Equal("new@example.invalid", son.KisiselEposta);
        Assert.Null(son.BekleyenKisiselEposta);
    }

    [SqlServerFact]
    public async Task KisiselEpostaKurulumu_KapaliGondericiAdresKaydederVeCsrfOlmadanTalepYapilamaz()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false);
        Assert.Contains("/Hesap/Giris", (await fixture.Client.GetAsync("/Hesap/Kurulum")).Headers.Location!.ToString());
        await fixture.Login();
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Hesap/Kurulum",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["KisiselEposta"] = "test@example.invalid" }))).StatusCode);
        var response = await fixture.Post("/Hesap/Kurulum", new Dictionary<string, string> { ["KisiselEposta"] = "test@example.invalid" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var panel = await fixture.Client.GetAsync("/Panel/Ogrenci");
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        Assert.Contains("doğrulama e-postası gönderilmedi", await Body(panel));
        Assert.Empty(fixture.EpostaGonderici.Iletiler);
        using var scope = fixture.Factory.Services.CreateScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
            .FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.Equal("test@example.invalid", user.BekleyenKisiselEposta);
        Assert.Null(user.KisiselEposta);
        Assert.False(user.KisiselEpostaOnayliMi);
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
            .GetAuthenticationTokenAsync(user, "CapYandal", "KisiselEpostaKurulumId"));
    }

    [SqlServerFact]
    public async Task KisiselEpostaKurulumu_GonderimHatasiOnayTaklidiYapmazPanelErisiminiEngellemez()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false, emailEnabled: true);
        await fixture.Login();
        fixture.EpostaGonderici.DogrulamaHatasi = true;
        var response = await fixture.Post("/Hesap/Kurulum",
            new Dictionary<string, string> { ["KisiselEposta"] = "test@example.invalid" });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(fixture.EpostaGonderici.Iletiler);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        using var scope = fixture.Factory.Services.CreateScope();
        var user = (await scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
            .FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.False(user.KisiselEpostaOnayliMi);
        Assert.Equal("test@example.invalid", user.BekleyenKisiselEposta);
    }

    [SqlServerFact]
    public async Task KisiselEpostaKurulumu_SuresiDolmusVeyaSonradanPasiflesenHesabinBaglantisiReddedilir()
    {
        foreach (var expired in new[] { true, false })
        {
            await using var fixture = await Fixture.Create(personalConfirmed: false, emailEnabled: true, expiredTokens: expired);
            await fixture.Login();
            await fixture.Post("/Hesap/Kurulum", new Dictionary<string, string> { ["KisiselEposta"] = "test@example.invalid" });
            var link = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));
            await fixture.Post("/Hesap/Cikis", new Dictionary<string, string>(), tokenPath: "/Hesap/Kurulum");
            if (!expired)
            {
                using var scope = fixture.Factory.Services.CreateScope();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
                var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var program = await database.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == user.Id);
                program.AktifMi = false;
                await database.SaveChangesAsync();
            }
            Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
            Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Post(link.PathAndQuery,
                ConfirmationFields(link), tokenPath: "/Hesap/Giris")));
            using var checkScope = fixture.Factory.Services.CreateScope();
            var current = (await checkScope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>()
                .FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.False(current.KisiselEpostaOnayliMi);
            Assert.Null(current.KisiselEposta);
        }
    }

    [SqlServerFact]
    public async Task ParolaSifirlamaTalebi_UygunOlmayanHesaplaraVeKapaliGondericideIletiHazirlamaz()
    {
        foreach (var state in new[] { "program", "kurumsal", "gonderici" })
        {
            await using var fixture = await Fixture.Create(
                activeProgram: state != "program",
                institutionalConfirmed: state != "kurumsal",
                emailEnabled: state != "gonderici");
            var response = await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string>
            {
                ["KullaniciAdi"] = fixture.User.UserName!
            });
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Hesap/SifremiUnuttumSonuc", response.Headers.Location!.ToString());
            Assert.Empty(fixture.EpostaGonderici.Iletiler);
        }
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_YenidenTalepteEskiBaglantiGetVePostIcinGecersizdir()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        for (var request = 0; request < 2; request++)
        {
            if(request>0) await KurtarmaBeklemesiniGecir(fixture);
            Assert.Equal(HttpStatusCode.Redirect, (await fixture.Post("/Hesap/SifremiUnuttum",
                new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! })).StatusCode);
        }

        Assert.Equal(2, fixture.EpostaGonderici.Iletiler.Count);
        var oldLink = ResetLink(fixture.EpostaGonderici.Iletiler[0]);
        var activeLink = ResetLink(fixture.EpostaGonderici.Iletiler[1]);
        Assert.NotEqual(oldLink, activeLink);
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(oldLink.PathAndQuery)));
        var rejected = await fixture.Post(oldLink.PathAndQuery,
            ResetFields(oldLink, Guid.NewGuid().ToString("N")[..16] + "aA1!"), tokenPath: activeLink.PathAndQuery);
        Assert.Contains("Bağlantı kullanılamıyor", await Body(rejected));
        Assert.Contains("Yeni şifre belirle", await Body(await fixture.Client.GetAsync(activeLink.PathAndQuery)));

        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True(await users.CheckPasswordAsync(user, fixture.Password));
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_SmtpGonderimHatasindaOncekiGecerliBaglantiyiKorur()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Post("/Hesap/SifremiUnuttum",
            new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! })).StatusCode);
        var deliveredLink = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));

        fixture.EpostaGonderici.SifirlamaSonucu = EpostaGonderimSonucu.DevreDisi;
        try
        {
            await KurtarmaBeklemesiniGecir(fixture);
            Assert.Equal(HttpStatusCode.Redirect, (await fixture.Post("/Hesap/SifremiUnuttum",
                new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! })).StatusCode);
        }
        finally { fixture.EpostaGonderici.SifirlamaSonucu = null; }

        fixture.EpostaGonderici.SifirlamaHatasi = true;
        try
        {
            await KurtarmaBeklemesiniGecir(fixture);
            Assert.Equal(HttpStatusCode.Redirect, (await fixture.Post("/Hesap/SifremiUnuttum",
                new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! })).StatusCode);
        }
        finally { fixture.EpostaGonderici.SifirlamaHatasi = false; }

        Assert.Single(fixture.EpostaGonderici.Iletiler);
        Assert.Contains("Yeni şifre belirle", await Body(await fixture.Client.GetAsync(deliveredLink.PathAndQuery)));
        var newPassword = Guid.NewGuid().ToString("N")[..16] + "aA1!";
        var accepted = await fixture.Post(deliveredLink.PathAndQuery,
            ResetFields(deliveredLink, newPassword), tokenPath: deliveredLink.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True(await users.CheckPasswordAsync(user, newPassword));
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_BaglantidanSonraErisimKosuluKaybedilirseParolaDegismez()
    {
        foreach (var state in new[] { "program", "kurumsal", "rol" })
        {
            await using var fixture = await Fixture.Create(emailEnabled: true);
            await fixture.Post("/Hesap/SifremiUnuttum",
                new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! });
            var link = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));
            using (var scope = fixture.Factory.Services.CreateScope())
            {
                var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
                if (state == "rol")
                    Assert.True((await users.RemoveFromRoleAsync(user, UygulamaRolleri.Ogrenci)).Succeeded);
                else if (state == "program")
                {
                    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var program = await database.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == user.Id);
                    program.AktifMi = false;
                    await database.SaveChangesAsync();
                }
                else
                {
                    if (state == "kurumsal") user.EmailConfirmed = false;
                    Assert.True((await users.UpdateAsync(user)).Succeeded);
                }
            }

            Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
            var rejected = await fixture.Post(link.PathAndQuery,
                ResetFields(link, Guid.NewGuid().ToString("N")[..16] + "aA1!"), tokenPath: "/Hesap/SifremiUnuttum");
            Assert.Contains("Bağlantı kullanılamıyor", await Body(rejected));
            using var checkScope = fixture.Factory.Services.CreateScope();
            var checkUsers = checkScope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var currentUser = (await checkUsers.FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.True(await checkUsers.CheckPasswordAsync(currentUser, fixture.Password));
        }
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_PolitikayaUymayanParolaBaglantiyiTuketmez()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        await fixture.Post("/Hesap/SifremiUnuttum",
            new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! });
        var link = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));
        var rejected = await fixture.Post(link.PathAndQuery, ResetFields(link, "abcdefghijk"), tokenPath: link.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        Assert.Contains("Yeni şifre şifre koşullarına uygun değil", await Body(rejected));
        Assert.Contains("Yeni şifre belirle", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));

        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.True(await users.CheckPasswordAsync(user, fixture.Password));
        }
        var accepted = await fixture.Post(link.PathAndQuery,
            ResetFields(link, Guid.NewGuid().ToString("N")[..16] + "aA1!"), tokenPath: link.PathAndQuery);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.Contains("/Hesap/Giris", accepted.Headers.Location!.ToString());
    }

    [SqlServerFact]
    public async Task ParolaSifirlamaTalebi_HesapVarliginiAciklamazVeKurumsalAdreseIletiHazirlar()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);

        var known = await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string>
        {
            ["KullaniciAdi"] = fixture.User.UserName!
        });
        var unknown = await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string>
        {
            ["KullaniciAdi"] = "999999999"
        });

        Assert.Equal(HttpStatusCode.Redirect, known.StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, unknown.StatusCode);
        Assert.Equal(known.Headers.Location!.ToString(), unknown.Headers.Location!.ToString());
        Assert.Single(fixture.EpostaGonderici.Iletiler);
        Assert.Equal(fixture.User.Email, fixture.EpostaGonderici.Iletiler[0].Alici);
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_KisiselAdresiOlmadanKurumsalAdreseGonderir()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false, emailEnabled: true);
        await fixture.Post("/Hesap/SifremiUnuttum",
            new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! });
        var message = Assert.Single(fixture.EpostaGonderici.Iletiler);
        Assert.Equal(fixture.User.Email, message.Alici);
        var link = ResetLink(message);
        var newPassword = Guid.NewGuid().ToString("N")[..16] + "aA1!";
        var reset = await fixture.Post(link.PathAndQuery, ResetFields(link, newPassword));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Contains("/Hesap/Giris", reset.Headers.Location!.ToString());
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True(user.EmailConfirmed);
        Assert.Null(user.KisiselEposta);
        Assert.False(user.KisiselEpostaOnayliMi);
        Assert.True(await users.CheckPasswordAsync(user, newPassword));
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_DisTransactionCommitOlmadanBasariBildirimiGondermez()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        await fixture.Post("/Hesap/SifremiUnuttum",
            new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! });
        var link = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));
        fixture.EpostaGonderici.BildirimHatasi = true;
        var newPassword = Guid.NewGuid().ToString("N")[..16] + "aA1!";
        var reset = await fixture.Post(link.PathAndQuery, ResetFields(link, newPassword));
        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Contains("/Hesap/Giris", reset.Headers.Location!.ToString());
        Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True(await users.CheckPasswordAsync(user, newPassword));
        Assert.False(await users.CheckPasswordAsync(user, fixture.Password));
        Assert.Single(fixture.EpostaGonderici.Iletiler);
    }

    [SqlServerFact]
    public async Task ParolaSifirlama_LinkTekKullanimliParolayiDegistirirVeEskiOturumuIptalEder()
    {
        await using var fixture = await Fixture.Create(emailEnabled: true);
        var login = await fixture.Login();
        var oldCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("__Host-CapYandal=")).Split(';')[0];

        var request = await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string>
        {
            ["KullaniciAdi"] = fixture.User.UserName!
        });
        Assert.Equal(HttpStatusCode.Redirect, request.StatusCode);
        var message = Assert.Single(fixture.EpostaGonderici.Iletiler);
        var linkMatch = Regex.Match(message.Govde, @"https://[^\s]+");
        Assert.True(linkMatch.Success);
        var resetUri = new Uri(linkMatch.Value);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync(resetUri.PathAndQuery)).StatusCode);

        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(resetUri.Query);
        var newPassword = Guid.NewGuid().ToString("N")[..16] + "aA1!";
        var reset = await fixture.Post(resetUri.PathAndQuery, new Dictionary<string, string>
        {
            ["UserId"] = query["UserId"].ToString(),
            ["ResetId"] = query["ResetId"].ToString(),
            ["Token"] = query["Token"].ToString(),
            ["YeniParola"] = newPassword,
            ["YeniParolaTekrar"] = newPassword
        }, tokenPath: resetUri.PathAndQuery);

        Assert.Equal(HttpStatusCode.Redirect, reset.StatusCode);
        Assert.Contains("/Hesap/Giris", reset.Headers.Location!.ToString());
        // Bu fikstürün dış transaction'ı henüz commit edilmedi; başarı bildirimi gönderilmez.
        Assert.Single(fixture.EpostaGonderici.Iletiler);
        Assert.DoesNotContain(newPassword, message.Govde);
        Assert.DoesNotContain(fixture.Password, message.Govde);
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.False(await users.CheckPasswordAsync(user, fixture.Password));
        Assert.True(await users.CheckPasswordAsync(user, newPassword));

        var reusedLink = await fixture.Client.GetAsync(resetUri.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, reusedLink.StatusCode);
        Assert.Contains("Bağlantı kullanılamıyor", await Body(reusedLink));

        using var oldClient = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false
        });
        oldClient.DefaultRequestHeaders.Add("Cookie", oldCookie);
        Assert.Contains("/Hesap/Giris", (await oldClient.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
    }

    [SqlServerFact]
    public async Task AnonimPanelVeCsrfOlmadanPostReddedilir()
    {
        await using var fixture = await Fixture.Create();
        var login = await Body(await fixture.Client.GetAsync("/Hesap/Giris"));
        Assert.Contains("src=\"/images/selcuk-logo-obis-cizgili.png?v=", login);
        Assert.Contains("class=\"login-logo-art login-logo-lined\"", login);
        Assert.Contains("class=\"login-logo-wordmark\"", login);
        Assert.DoesNotContain("selcuk-logo.png", login);
        var panel = await fixture.Client.GetAsync("/Panel/Ogrenci");
        Assert.Equal(HttpStatusCode.Redirect, panel.StatusCode);
        Assert.StartsWith("https://localhost/Hesap/Giris", panel.Headers.Location!.ToString());
        var post = await fixture.Client.PostAsync("/Hesap/Giris", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["KullaniciAdi"] = fixture.User.UserName!, ["Parola"] = fixture.Password
        }));
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);

        foreach (var (username, password) in new[]
        {
            ("", ""), (fixture.User.UserName!, ""), ("", fixture.Password)
        })
        {
            var empty = await fixture.Post("/Hesap/Giris", new Dictionary<string, string>
            {
                ["KullaniciAdi"] = username, ["Parola"] = password
            });
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.DoesNotContain("validation-summary-errors", await Body(empty));
            Assert.Equal(HttpStatusCode.Redirect, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        }
        var wrong = await fixture.Login(password: fixture.Password + "Yanlis");
        Assert.Contains("Bilgilerinizi kontrol edip tekrar deneyin.", await Body(wrong));
        Assert.DoesNotContain("Giriş yapılamadı.", await Body(wrong));
        Assert.Contains("validation-summary-errors", await Body(wrong));
    }

    [SqlServerFact]
    public async Task GecerliGirisGuvenliCookieUretirDisAdreseYonlendirmez()
    {
        await using var fixture = await Fixture.Create();
        var response = await fixture.Login(returnUrl: "https://test.invalid");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Hesap", response.Headers.Location!.ToString());
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("__Host-CapYandal="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        Assert.Equal("no-store", (await fixture.Client.GetAsync("/Panel/Ogrenci")).Headers.CacheControl?.NoStore == true ? "no-store" : "");
    }

    [SqlServerFact]
    public async Task UcRolBirbirininPanelineErisemez()
    {
        var cases = new[]
        {
            (UygulamaRolleri.Ogrenci, "/Panel/Ogrenci"), (UygulamaRolleri.Koordinator, "/Panel/Koordinator"),
            (UygulamaRolleri.BolumBaskani, "/Panel/BolumBaskani")
        };
        foreach (var (role, ownPath) in cases)
        {
            await using var fixture = await Fixture.Create(role);
            Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
            var own = await fixture.Client.GetAsync(ownPath);
            if (role == UygulamaRolleri.Ogrenci) Assert.Equal(HttpStatusCode.OK, own.StatusCode);
            else
            {
                Assert.Equal(HttpStatusCode.Redirect, own.StatusCode);
                Assert.Equal("/Panel/Ogrenciler", own.Headers.Location!.ToString());
                Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync(own.Headers.Location)).StatusCode);
            }
            foreach (var (_, otherPath) in cases.Where(item => item.Item2 != ownPath))
            {
                var denied = await fixture.Client.GetAsync(otherPath);
                Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
                Assert.Contains("/Hesap/Yetkisiz", denied.Headers.Location!.ToString());
            }
        }
    }

    [SqlServerFact]
    public async Task RolPaneliYalnizKendiBolumleriniGosterir()
    {
        var cases = new[]
        {
            (UygulamaRolleri.Ogrenci, "/Panel/Ogrenci", new[] { "Sohbet", "Dokümanlar", "Onay Takip" }, new[] { "Ders Kaydı", "Ayarlar", "Personel Hesapları", "Öğrenciler" }),
            (UygulamaRolleri.Koordinator, "/Panel/Ogrenciler", new[] { "Öğrenciler", "Onay Takip", "Dokümanlar", "Akademik Koşullar", "Hesap Yönetimi" }, new[] { "Personel Hesapları", "GANO Geçmişi", "Dönemler", "Şablonlar", "Zimbra", "<span>Ana Sayfa</span>" }),
            (UygulamaRolleri.BolumBaskani, "/Panel/Ogrenciler", new[] { "Öğrenciler", "Dokümanlar", "Akademik Koşullar" }, new[] { "Sohbet", "Zimbra", "Ayarlar", "Hesap Yönetimi", "GANO Geçmişi", "Dönemler", "Şablonlar", "<span>Ana Sayfa</span>" })
        };
        foreach (var (role, path, allowed, hidden) in cases)
        {
            await using var fixture = await Fixture.Create(role);
            await fixture.Login();
            var response = await fixture.Client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await Body(response);
            foreach (var text in allowed) Assert.Contains(text, html);
            foreach (var text in hidden) Assert.DoesNotContain(text, html);
            Assert.DoesNotContain("Hazırlanıyor", html);
            Assert.Contains("class=\"panel-nav\"", html);
            Assert.Contains("Öğrenci Evrakları", html);
            Assert.Contains("href=\"/Panel/Evrak\"", html);
            Assert.Contains("class=\"panel-emblem\"", html);
            Assert.Contains(role == UygulamaRolleri.Ogrenci ? "Öğrenci" : role == UygulamaRolleri.Koordinator ? "Koordinatör" : "Bölüm Başkanı", html);
            Assert.Contains("class=\"panel-account\"", html);
            Assert.Contains("class=\"panel-topbar\"", html);
            Assert.Contains("<p class=\"panel-system-title\"><span>Selçuk Üniversitesi Bilgisayar Mühendisliği</span> <span>Çift Anadal / Yan Dal Otomasyonu</span></p>", html);
            Assert.True(html.IndexOf("class=\"panel-topbar\"", StringComparison.Ordinal) < html.IndexOf("class=\"panel-account\"", StringComparison.Ordinal));
            Assert.True(html.IndexOf("class=\"panel-account\"", StringComparison.Ordinal) < html.IndexOf("class=\"panel-nav\"", StringComparison.Ordinal));
            Assert.DoesNotContain("Program Bilgilerim", html);
            if (role == UygulamaRolleri.Ogrenci)
            {
                Assert.Contains("Program Bilgileri", html);
                Assert.Contains("photo-form", html);
                Assert.Contains("id=\"panel-sayfa-basligi\" class=\"panel-page-heading\"", html);
                Assert.DoesNotContain("class=\"panel-context\"", html);
                Assert.DoesNotContain("<dt>Fakülte</dt>", html);
                Assert.DoesNotContain("JPG/PNG · En fazla", html);
                Assert.Contains("<dt>Öğrenci E-postası</dt>", html);
                Assert.DoesNotContain("ÇAP / Yan Dal Bölümü", html);
                Assert.DoesNotContain("<dt>Durum</dt>", html);
                Assert.Contains("Ders Takibi", html);
                Assert.Contains("<th scope=\"col\">Ana Dal</th>", html);
                Assert.DoesNotContain("Hedef Bölüm", html);
                Assert.Contains("student-programs", html);
                Assert.DoesNotContain("Kişisel E-postayı Değiştir", html);
                Assert.Contains("id=\"personal-email\"", html);
                Assert.DoesNotContain("<span>Ders Kaydı</span>", html);
                Assert.Contains("aria-label=\"Not Takibi\"", html);
                Assert.Contains("href=\"/Panel/DersGecmisi\"", html);
                Assert.DoesNotContain("class=\"menu-label-connector\"", html);
                Assert.DoesNotContain("viewBox=\"0 0 48 24\"", html);
            }
            else
            {
                Assert.DoesNotContain("aria-label=\"Personel bilgileri\"", html);
                Assert.DoesNotContain("personal-email-change", html);
                Assert.DoesNotContain("Kişisel E-postayı Değiştir", html);
                Assert.DoesNotContain("/Gorusme/Kaydet", html);
                if (role == UygulamaRolleri.Koordinator)
                {
                    var chat = await Body(await fixture.Client.GetAsync("/Panel/Sohbet"));
                    Assert.Contains("/Gorusme/Kaydet", chat);
                    Assert.Contains("id=\"meeting-text\"", chat);
                    Assert.DoesNotContain("(isteğe bağlı)", chat);
                    Assert.Contains("/js/gorusme.js", chat);
                    Assert.DoesNotContain("name=\"GorusmeMetni\" required", chat);
                }
            }
            Assert.Contains("src=\"/images/selcuk-amblem-resmi.png?v=", html);
            Assert.DoesNotContain("viewBox=\"40 0 155 98\"", html);
            Assert.DoesNotContain("selcuk-logo.png", html);
            Assert.Contains("aria-current=\"page\"", html);
            Assert.Contains("class=\"menu-icon\"", html);
            Assert.DoesNotContain("class=\"role-menu\"", html);
            Assert.Contains("name=\"__RequestVerificationToken\"", html);
            await KaydetOnizleme(path.Split('/')[2], await response.Content.ReadAsStringAsync());
        }
    }

    private static async Task KaydetOnizleme(string name, string html)
    {
        var directory = Environment.GetEnvironmentVariable("CAPYANDAL_PANEL_GORSEL_DIR");
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        var preview = Regex.Replace(html, "<input[^>]*name=\"(?:__RequestVerificationToken|UserId|RequestId|Token)\"[^>]*>", "");
        preview = preview.Replace("<head>", "<head><base href=\"/\" />");
        preview = preview.Replace("</body>", "<script>document.addEventListener('submit',e=>e.preventDefault());document.addEventListener('click',e=>{if(e.target.closest('a'))e.preventDefault();});</script></body>");
        await File.WriteAllTextAsync(Path.Combine(directory, name + ".html"), preview);
    }

    private static byte[] TestFotografi()
    {
        using var bitmap = new SkiaSharp.SKBitmap(300, 400);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap)) canvas.Clear(SkiaSharp.SKColors.White);
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [SqlServerFact]
    public async Task OgrenciListesiYetkiliRollerdePasifVeKapaliKayitlariKorur()
    {
        foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani })
        {
            await using var fixture = await Fixture.Create(role);
            using (var scope = fixture.Factory.Services.CreateScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = UygulamaRolleri.Ogrenci })).Succeeded);
                var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                var owners = new List<UygulamaKullanicisi>();
                foreach (var (number, active) in new[] { ("000000021", true), ("000000022", false) })
                {
                    var student = new UygulamaKullanicisi
                    {
                        Id = Guid.NewGuid(), UserName = number, NormalizedUserName = number, OgrenciNo = number,
                        Email = $"ogrenci-{number}@test.invalid", NormalizedEmail = $"OGRENCI-{number}@TEST.INVALID",
                        Ad = active ? "Örnek" : "<script>alert(1)</script>", Soyad = "Öğrenci",
                        AktifMi = active, SecurityStamp = Guid.NewGuid().ToString()
                    };
                    database.Add(student);
                    owners.Add(student);
                    database.Add(new OgrenciProgrami
                    {
                        Id = Guid.NewGuid(), OgrenciId = student.Id, Tur = active ? OgrenciProgramTuru.Cap : OgrenciProgramTuru.YanDal,
                        HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = "Test kaynak bölümü",
                        BaslangicTarihi = new DateOnly(2000, 9, 1), AktifMi = active
                    });
                }
                await database.SaveChangesAsync();
                foreach (var owner in owners)
                {
                    var added = await users.AddToRoleAsync(owner, UygulamaRolleri.Ogrenci);
                    Assert.True(added.Succeeded, string.Join("; ", added.Errors.Select(error => error.Description)));
                }
            }
            await fixture.Login();
            var response = await fixture.Client.GetAsync("/Panel/Ogrenciler");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl!.NoStore);
            var html = await Body(response);
            Assert.Contains("000000021", html);
            Assert.Contains("000000022", html);
            Assert.DoesNotContain("<th scope=\"col\">Durum</th>", html);
            Assert.DoesNotContain("<th scope=\"col\">Ana Dal</th>", html);
            Assert.DoesNotContain("İlk parola daveti gönder", html);
            Assert.DoesNotContain("Hesap Durumu", html);
            Assert.DoesNotContain("Program Durumu", html);
            Assert.Contains("caption", html);
            Assert.Contains("panel-topbar", html);
            Assert.Contains("panel-workspace student-programs", html);
            Assert.DoesNotContain("panel-context", html);
            Assert.DoesNotContain("class=\"page-heading\"", html);
            var raw = await response.Content.ReadAsStringAsync();
            await KaydetOnizleme(role == UygulamaRolleri.Koordinator ? "Koordinator-Ogrenciler" : "BolumBaskani-Ogrenciler", raw);
            Assert.DoesNotContain("<script>alert(1)</script>", raw);
            Assert.Contains("&lt;script&gt;", raw);
            var ayrintiYolu = Regex.Match(raw, "href=\"(/Panel/OgrenciAyrintisi[^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(ayrintiYolu);
            var ayrinti = await fixture.Client.GetAsync(ayrintiYolu);
            Assert.Equal(HttpStatusCode.OK, ayrinti.StatusCode);
            Assert.True(ayrinti.Headers.CacheControl!.NoStore);
            var ayrintiHtml = await Body(ayrinti);
            Assert.Contains("Test kaynak bölümü", ayrintiHtml);
            Assert.Contains("Program Takibi", ayrintiHtml);
            Assert.Contains("ÇAP GANO", ayrintiHtml);
            Assert.Contains("Ana Dal GANO", ayrintiHtml);
            Assert.Contains("Akademik dönem", ayrintiHtml);
            Assert.Contains("Henüz GANO kaydı yok.", ayrintiHtml);
            Assert.Contains("Aktif", ayrintiHtml);
            if (role == UygulamaRolleri.Koordinator)
            {
                Assert.Contains("Davet gönder", ayrintiHtml);
                Assert.DoesNotContain("Hesap daveti", ayrintiHtml);
                Assert.True(ayrintiHtml.IndexOf("student-invitation-form", StringComparison.Ordinal) < ayrintiHtml.IndexOf("student-information", StringComparison.Ordinal));
                Assert.Contains("/OgrenciKayit/DavetGonder", ayrintiHtml);
                Assert.Contains("__RequestVerificationToken", ayrintiHtml);
                using var scope = fixture.Factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var owner = await db.Users.SingleAsync(u => u.OgrenciNo == "000000021");
                owner.EmailConfirmed = true;
                await db.SaveChangesAsync();
                Assert.DoesNotContain("student-invitation-form", await Body(await fixture.Client.GetAsync(ayrintiYolu)));
            }
            else Assert.DoesNotContain("student-invitation-form", ayrintiHtml);
            await KaydetOnizleme(role == UygulamaRolleri.Koordinator ? "Koordinator-OgrenciAyrintisi" : "BolumBaskani-OgrenciAyrintisi", await ayrinti.Content.ReadAsStringAsync());
            var dokumanlar = await fixture.Client.GetAsync("/Panel/Dokumanlar");
            Assert.Equal(HttpStatusCode.OK, dokumanlar.StatusCode);
            Assert.Contains("Ders Katalogları", await Body(dokumanlar));
            await KaydetOnizleme(role == UygulamaRolleri.Koordinator ? "Koordinator-Dokumanlar" : "BolumBaskani-Dokumanlar", await dokumanlar.Content.ReadAsStringAsync());
            Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync("/Panel/OgrenciAyrintisi?id=" + Guid.NewGuid())).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync(ayrintiYolu.Replace("OgrenciAyrintisi", "OgrenciFotografi"))).StatusCode);
            var passive = await Body(await fixture.Client.GetAsync("/Panel/Ogrenciler?durum=Pasif&tur=YanDal"));
            Assert.Contains("000000022", passive);
            Assert.DoesNotContain("000000021", passive);
            var search = await Body(await fixture.Client.GetAsync("/Panel/Ogrenciler?arama=000000021"));
            Assert.Contains("000000021", search);
            Assert.DoesNotContain("000000022", search);
            var empty = await Body(await fixture.Client.GetAsync("/Panel/Ogrenciler?arama=bulunmayan-kayit"));
            Assert.Contains("Aradığınız öğrenci kaydı bulunamadı", empty);
            Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.GetAsync("/Panel/Ogrenciler?tur=Baska" )).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.GetAsync("/Panel/Ogrenciler?arama=" + new string('x', 101))).StatusCode);
        }
    }

    [SqlServerFact]
    public async Task OgrenciPersonelOgrenciListesineErisemez()
    {
        foreach (var role in new[] { UygulamaRolleri.Ogrenci })
        {
            await using var fixture = await Fixture.Create(role);
            var anonymous = await fixture.Client.GetAsync("/Panel/Ogrenciler");
            Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
            Assert.StartsWith("https://localhost/Hesap/Giris", anonymous.Headers.Location!.ToString());
            await fixture.Login();
            var rejected = await fixture.Client.GetAsync("/Panel/Ogrenciler");
            Assert.Equal(HttpStatusCode.Redirect, rejected.StatusCode);
            Assert.StartsWith("https://localhost/Hesap/Yetkisiz", rejected.Headers.Location!.ToString());
            foreach (var path in new[] { "/Panel/OgrenciAyrintisi", "/Panel/OgrenciFotografi" })
            {
                var yasak = await fixture.Client.GetAsync(path + "?id=" + Guid.NewGuid());
                Assert.Equal(HttpStatusCode.Redirect, yasak.StatusCode);
                Assert.StartsWith("https://localhost/Hesap/Yetkisiz", yasak.Headers.Location!.ToString());
            }
        }
    }

    private static async Task<HttpResponseMessage> FotoGonder(Fixture fixture, bool confirmation = true, bool csrf = true,
        string tokenPath = "/Panel/Ogrenci", byte[]? bytes = null)
    {
        using var content = new MultipartFormDataContent();
        var photo = new ByteArrayContent(bytes ?? TestFotografi());
        photo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        content.Add(photo, "fotograf", "fotograf.png");
        content.Add(new StringContent(confirmation ? "true" : "false"), "onay");
        content.Add(new StringContent(Guid.NewGuid().ToString()), "kullaniciId"); // Untrusted ownership input is ignored.
        if (csrf)
        {
            var html = await Body(await fixture.Client.GetAsync(tokenPath));
            var match = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
            Assert.True(match.Success);
            content.Add(new StringContent(WebUtility.HtmlDecode(match.Groups[1].Value)), "__RequestVerificationToken");
        }
        return await fixture.Client.PostAsync("/Profil/FotografOnayla", content);
    }

    [SqlServerFact]
    public async Task FotografOnaySonrasiTekSeferlikVeKendiHesabinaAittir()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Login();
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync("/Profil/Fotograf")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await FotoGonder(fixture)).StatusCode);
        var image = await fixture.Client.GetAsync("/Profil/Fotograf?kullaniciId=" + Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/jpeg", image.Content.Headers.ContentType!.MediaType);
        Assert.Contains("no-store", image.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.Conflict, (await FotoGonder(fixture)).StatusCode);
        var html = await Body(await fixture.Client.GetAsync("/Panel/Ogrenci"));
        Assert.DoesNotContain("photo-form", html);
        using var scope = fixture.Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var stored = Assert.Single(await database.KullaniciFotograflari.AsNoTracking().ToListAsync());
        Assert.Equal(fixture.User.Id, stored.KullaniciId);
        Assert.Equal(await image.Content.ReadAsByteArrayAsync(), stored.JpegIcerik);
    }

    [SqlServerFact]
    public async Task BaskaHesabinFotografiKimligiVerilseBileGorunmez()
    {
        await using var fixture = await Fixture.Create();
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var other = new UygulamaKullanicisi
            {
                Id = Guid.NewGuid(), UserName = "000000011", NormalizedUserName = "000000011", OgrenciNo = "000000011",
                SecurityStamp = Guid.NewGuid().ToString(), AktifMi = true
            };
            database.Add(other);
            database.Add(new KullaniciFotografi { KullaniciId = other.Id, JpegIcerik = [1], OnayAni = DateTimeOffset.UtcNow });
            await database.SaveChangesAsync();
            await fixture.Login();
            Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync("/Profil/Fotograf?kullaniciId=" + other.Id)).StatusCode);
        }
    }

    [SqlServerFact]
    public async Task FotografEskiOturumlaRolHesapVeyaSonAktifProgramKapanincaAcilmaz()
    {
        foreach (var mode in new[] { "Rol", "Program" })
        {
            await using var fixture = await Fixture.Create();
            await fixture.Login();
            await FotoGonder(fixture);
            using (var scope = fixture.Factory.Services.CreateScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                var user = await users.FindByIdAsync(fixture.User.Id.ToString());
                if (mode == "Rol") Assert.True((await users.RemoveFromRoleAsync(user!, UygulamaRolleri.Ogrenci)).Succeeded);
                else
                {
                    var program = await database.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == fixture.User.Id);
                    program.AktifMi = false;
                    await database.SaveChangesAsync();
                }
            }
            var rejected = await fixture.Client.GetAsync("/Profil/Fotograf");
            Assert.Equal(HttpStatusCode.Redirect, rejected.StatusCode);
            Assert.StartsWith("https://localhost/Hesap/Giris", rejected.Headers.Location!.ToString());
        }
    }

    [SqlServerFact]
    public async Task FotografCsrfVeKaliciOnayGerektirir()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Login();
        Assert.Equal(HttpStatusCode.BadRequest, (await FotoGonder(fixture, csrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await FotoGonder(fixture, confirmation: false)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await FotoGonder(fixture, bytes: [1, 2, 3])).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync("/Profil/Fotograf")).StatusCode);
    }

    [SqlServerFact]
    public async Task PersonelVeKurulumuEksikOgrenciFotografaErisemez()
    {
        foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani })
        {
            await using var fixture = await Fixture.Create(role);
            await fixture.Login();
            var denied = await fixture.Client.GetAsync("/Profil/Fotograf");
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.Contains("/Hesap/Yetkisiz", denied.Headers.Location!.ToString());
            var deniedPost = await FotoGonder(fixture, tokenPath: "/Hesap/ParolaDegistir");
            Assert.Equal(HttpStatusCode.Redirect, deniedPost.StatusCode);
            Assert.Contains("/Hesap/Yetkisiz", deniedPost.Headers.Location!.ToString());
        }
        await using var student = await Fixture.Create(personalConfirmed: false);
        await student.Login();
        var setup = await student.Client.GetAsync("/Profil/Fotograf");
        Assert.Equal(HttpStatusCode.NotFound, setup.StatusCode);
    }

    [SqlServerFact]
    public async Task KapaliHesapPasifProgramVeDogrulanmamisKurumsalAdresGirisYapamaz()
    {
        foreach (var (account, program, confirmed) in new[] { (true, false, true), (true, true, false) })
        {
            await using var fixture = await Fixture.Create(accountActive: account, activeProgram: program, institutionalConfirmed: confirmed);
            var response = await fixture.Login();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Bilgilerinizi kontrol edip tekrar deneyin.", await Body(response));
            Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
                value => value.StartsWith("__Host-CapYandal="));
        }
    }

    [SqlServerFact]
    public async Task OgrenciTekDurumuProgramdanPersonelDurumuHesaptanAlinir()
    {
        foreach (var role in new[] { UygulamaRolleri.Ogrenci, UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani, "PersonelYetkilisi" })
        {
            await using var fixture = await Fixture.Create(role, accountActive: false, emailEnabled: true);
            var response = await fixture.Login();
            if (role != UygulamaRolleri.Ogrenci)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Contains("Bilgilerinizi kontrol edip tekrar deneyin.", await Body(response));
                continue;
            }
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
            await fixture.Post("/Hesap/Cikis", new Dictionary<string, string>(), "/Panel/Ogrenci");
            await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string> { ["KullaniciAdi"] = fixture.User.UserName! });
            var link = ResetLink(Assert.Single(fixture.EpostaGonderici.Iletiler));
            Assert.Contains("Yeni şifre belirle", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
            using var scope = fixture.Factory.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var program = await database.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == fixture.User.Id);
            program.AktifMi = false;
            await database.SaveChangesAsync();
            Assert.Contains("Bağlantı kullanılamıyor", await Body(await fixture.Client.GetAsync(link.PathAndQuery)));
            Assert.Equal(HttpStatusCode.OK, (await fixture.Login()).StatusCode);
        }
    }

    [SqlServerFact]
    public async Task GirilmemisKisiselAdresPanelErisiminiEngellemez()
    {
        await using var fixture = await Fixture.Create(personalConfirmed: false);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        var panel = await fixture.Client.GetAsync("/Panel/Ogrenci");
        Assert.Equal(HttpStatusCode.OK, panel.StatusCode);
        Assert.Contains("personal-email-form", await Body(panel));
        await KaydetOnizleme("Ogrenci", await panel.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Hesap/ParolaDegistir")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Hesap/SifremiUnuttum")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Client.GetAsync("/Hesap/Kurulum")).StatusCode);
        var logout = await fixture.Post("/Hesap/Cikis", new Dictionary<string, string>(), "/Hesap/Kurulum");
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Contains("/Hesap/Giris", (await fixture.Client.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
    }

    [SqlServerFact]
    public async Task RolKaldirmaHesapKapatmaVeProgramPasifligiEskiCookieyiReddeder()
    {
        foreach (var operation in new[] { "rol", "program" })
        {
            await using var fixture = await Fixture.Create();
            await fixture.Login();
            using var scope = fixture.Factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
            if (operation == "rol") Assert.True((await users.RemoveFromRoleAsync(user, UygulamaRolleri.Ogrenci)).Succeeded);
            else
            {
                var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var program = await database.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == user.Id);
                program.AktifMi = false;
                await database.SaveChangesAsync();
            }
            var response = await fixture.Client.GetAsync("/Panel/Ogrenci");
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Hesap/Giris", response.Headers.Location!.ToString());
        }
    }

    [SqlServerFact]
    public async Task YanlisParolaBesDenemedeKilitlemeYapar()
    {
        await using var fixture = await Fixture.Create();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var response = await fixture.Login("yanlis-" + Guid.NewGuid().ToString("N"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Bilgilerinizi kontrol edip tekrar deneyin.", await Body(response));
        }
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True(await users.IsLockedOutAsync(user));
        Assert.Equal(HttpStatusCode.OK, (await fixture.Login()).StatusCode);
    }

    [SqlServerFact]
    public async Task OturumSuresiDoluncaEskiCookieReddedilir()
    {
        await using var fixture = await Fixture.Create();
        await fixture.Login();
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        fixture.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenci")).StatusCode);
        fixture.Clock.Advance(TimeSpan.FromHours(8));
        Assert.Contains("/Hesap/Giris", (await fixture.Client.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
    }

    [SqlServerFact]
    public async Task RolDegisikligiEskiRoleSahipCookieyiReddeder()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        await fixture.Login();
        using var scope = fixture.Factory.Services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        Assert.True((await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = UygulamaRolleri.BolumBaskani })).Succeeded);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True((await users.RemoveFromRoleAsync(user, UygulamaRolleri.Koordinator)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, UygulamaRolleri.BolumBaskani)).Succeeded);
        Assert.Contains("/Hesap/Giris", (await fixture.Client.GetAsync("/Panel/Koordinator")).Headers.Location!.ToString());
    }

    [SqlServerFact]
    public async Task GirisHizSiniriOnBirinciIstekteDevreyeGirer()
    {
        await using var fixture = await Fixture.Create();
        for (var attempt = 0; attempt < 10; attempt++)
            Assert.Equal(HttpStatusCode.OK, (await fixture.Login("yanlis-" + Guid.NewGuid().ToString("N"))).StatusCode);
        var response = await fixture.Login();
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("60", response.Headers.GetValues("Retry-After").Single());
    }

    [SqlServerFact]
    public async Task PersonelGeciciParoladaZorunluDegisimVeEskiOturumIptali()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, forcedChange: true);
        var login = await fixture.Login();
        var oldCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("__Host-CapYandal=")).Split(';')[0];
        Assert.Equal("/Hesap/ParolaDegistir", (await fixture.Client.GetAsync("/Panel/Koordinator")).Headers.Location!.ToString());
        var newPassword = Guid.NewGuid().ToString("N")[..16] + "bB2!";
        var changed = await fixture.Post("/Hesap/ParolaDegistir", new Dictionary<string, string>
        {
            ["MevcutParola"] = fixture.Password, ["YeniParola"] = newPassword, ["YeniParolaTekrar"] = newPassword
        });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal("/Hesap/Giris", changed.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login(newPassword)).StatusCode);
        var panelRedirect = await fixture.Client.GetAsync("/Panel/Koordinator");
        Assert.Equal(HttpStatusCode.Redirect, panelRedirect.StatusCode);
        Assert.Equal("/Panel/Ogrenciler", panelRedirect.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenciler")).StatusCode);
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.False(user.ParolaDegisikligiZorunlu);
        Assert.Null(user.GeciciParolaBitisAni);
        Assert.False(await users.CheckPasswordAsync(user, fixture.Password));
        Assert.True(await users.CheckPasswordAsync(user, newPassword));
        using var oldClient = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false
        });
        oldClient.DefaultRequestHeaders.Add("Cookie", oldCookie);
        Assert.Contains("/Hesap/Giris", (await oldClient.GetAsync("/Panel/Koordinator")).Headers.Location!.ToString());
    }
}

