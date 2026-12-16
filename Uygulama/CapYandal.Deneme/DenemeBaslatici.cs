using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Dersler;
using CapYandal.Web.Services.Eposta;
using CapYandal.Web.Services.Hesap;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CapYandal.Deneme;

// Yalnız yerel, kullanıcı tarafından başlatılan araç. Web uygulamasına test kapısı eklemez.
internal static class DenemeBaslatici
{
    internal const string Address = "https://localhost:7298";
    public static async Task Main(string[] args)
    {
        if (args.Length is < 2 or > 3 || args[0] != "--yerel-deneme" || args.Length == 3 && args[2] is not ("--inceleme-senaryolari" or "--sunum-fotograflari" or "--sunum-otuz-ogrenci" or "--sunum-belgeleri" or "--sunum-ret-ornekleri" or "--sunum-ders-kayitlari" or "--makine-mufredatlari" or "--sunum-tamamlama" or "--sunum-uc-yil" or "--sunum-kredi" or "--teslim-mufredatlari" or "--akademik-kapanis" or "--ekran-guncelle" or "--telefon-test" or "--sunum-tutarlilik" or "--sunum-kullanici-testi" or "--sunum-son-duzeltme") || !OperatingSystem.IsWindows())
            throw new InvalidOperationException("UYGULAMAYI_AC.ps1 üzerinden başlatın.");
        var repo = Path.GetFullPath(args[1]);
        var outputRoot = Path.GetFullPath(Path.Combine(repo, "output"));
        var root = Path.GetFullPath(Environment.GetEnvironmentVariable("CAPYANDAL_CALISMA_KLASORU")
            ?? Path.Combine(outputRoot, "yerel-deneme"));
        var relativeRoot = Path.GetRelativePath(outputRoot, root);
        if (Path.IsPathRooted(relativeRoot) || relativeRoot == ".." || relativeRoot.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Çalışma klasörü yalnız proje output dizini altında olabilir.");
        if (!Directory.Exists(root)) throw new InvalidOperationException("Özel çalışma klasörü başlatıcı tarafından hazırlanmalı.");
        // İkinci başlatma ilk ortamı değiştiremez. Kilit süreç kapanınca kendiliğinden bırakılır.
        using var processLock = new FileStream(Path.Combine(root, "calisiyor.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var stateFile = Path.Combine(root, "ortam.json");
        var fresh = !File.Exists(stateFile);
        var state = fresh ? new Ortam("CapYandal_Deneme_" + Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), false)
            : JsonSerializer.Deserialize<Ortam>(await File.ReadAllTextAsync(stateFile))!;
        if (!Regex.IsMatch(state.Database, @"\ACapYandal_Deneme_[a-f0-9]{32}\z") || !Regex.IsMatch(state.Owner, @"\A[a-f0-9]{32}\z"))
            throw new InvalidOperationException("Deneme veritabanı kimliği geçersiz; hiçbir veriye dokunulmadı.");
        string Cs(string name) => new SqlConnectionStringBuilder { DataSource = "lpc:localhost", InitialCatalog = name,
            IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, ConnectTimeout = 10 }.ConnectionString;
        await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync();
        if (fresh)
        {
            // Yeni GUID hedefi dışında hiçbir DB oluşturulmaz/değiştirilmez; DROP/RESTORE yoktur.
            await using var create = admin.CreateCommand();
            create.CommandText = $"IF DB_ID(N'{state.Database}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{state.Database}];";
            await create.ExecuteNonQueryAsync();
            await File.WriteAllTextAsync(stateFile, JsonSerializer.Serialize(state));
            await using var mark = new SqlConnection(Cs(state.Database)); await mark.OpenAsync();
            await using var cmd = mark.CreateCommand();
            cmd.CommandText = "EXEC sys.sp_addextendedproperty @name=N'CapYandal_DenemeSahibi', @value=@owner";
            cmd.Parameters.AddWithValue("@owner", state.Owner); await cmd.ExecuteNonQueryAsync();
        }
        var initialize = fresh;
        await using (var verify = new SqlConnection(Cs(state.Database)))
        {
            await verify.OpenAsync(); await using var cmd = verify.CreateCommand();
            cmd.CommandText = "SELECT CONVERT(nvarchar(128),value) FROM sys.extended_properties WHERE class=0 AND name=N'CapYandal_DenemeSahibi'";
            if (!string.Equals(await cmd.ExecuteScalarAsync() as string, state.Owner, StringComparison.Ordinal))
                throw new InvalidOperationException("Veritabanı sahipliği doğrulanamadı.");
            if (!state.Ready)
            {
                cmd.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";
                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) != 0)
                    throw new InvalidOperationException("Önceki ilk kurulum tamamlanmamış. Kayıtlar korundu; otomatik silme/yeniden oluşturma yapılmadı.");
                initialize = true; // Yalnız sahipliği doğrulanmış, tamamen boş ilk kurulum sürdürülür.
            }
        }
        if (initialize || args.Length == 3)
        {
            await using var backup = admin.CreateCommand(); backup.CommandTimeout = 90;
            var backupName = initialize ? "IlkBos" : "Inceleme_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            backup.CommandText = $"DECLARE @p nvarchar(4000)=RTRIM(CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')))+N'\\{state.Database}_{backupName}.bak'; BACKUP DATABASE [{state.Database}] TO DISK=@p WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@p WITH CHECKSUM;";
            await backup.ExecuteNonQueryAsync();
        }
        await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(state.Database)).Options))
        {
            if (initialize) await db.Database.MigrateAsync();
            else if (args.Length == 3 && args[2] is "--akademik-kapanis" or "--ekran-guncelle" or "--sunum-uc-yil")
            {
                var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
                if (pending.Any(x => x is not ("20261019204545_ProgramDonemIzni" or "20261020065828_EsnekAltSinirVeIzinKoruma"
                    or "20261020171451_DersBazindaDuzeltmeTalebi" or "20261020173553_OrtakMufredatSurumleri" or "20261020191730_SayisalNotAlani" or "20261022052705_SohbetIletisimEpostasi")))
                    throw new InvalidOperationException("Beklenmeyen migration var; uygulanmadı.");
                await db.Database.MigrateAsync();
            }
            else if ((await db.Database.GetPendingMigrationsAsync()).Any())
                throw new InvalidOperationException("Deneme şeması güncellenmeli; mevcut kayıtlar üzerinde otomatik migration yapılmadı.");
        }
        if (args.Length == 3 && args[2] is ("--sunum-tutarlilik" or "--sunum-kullanici-testi") &&
            (!Path.GetFileName(root).StartsWith("toplu-izole-", StringComparison.Ordinal) || File.Exists(Path.Combine(root, "gmail-demo.etkin"))))
            throw new InvalidOperationException("Tutarlılık hazırlığı yalnız SMTP kapalı izole sunum kopyasında çalışır.");
        if (args.Length == 3 && args[2] == "--sunum-son-duzeltme" &&
            (!Path.GetFileName(root).StartsWith("sunum-hazirlik-", StringComparison.Ordinal) || File.Exists(Path.Combine(root, "gmail-demo.etkin"))))
            throw new InvalidOperationException("Son hazırlık yalnız ayrı sunum kopyasında çalışır.");
        var mailbox = new YerelPostaKutusu(root);
        var useSmtp = File.Exists(Path.Combine(root, "gmail-demo.etkin"));
        var telefonTesti = args.Length == 3 && args[2] == "--telefon-test";
        var testAdresi = telefonTesti ? $"https://{TelefonHttps.Adres}:7305" : Address;
        await using var web = new WebApplicationFactory<global::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("ConnectionStrings:CapYandal", Cs(state.Database));
            builder.UseContentRoot(Path.Combine(repo, "Uygulama", "CapYandal.Web"));
            builder.ConfigureLogging(log => { log.ClearProviders(); log.AddSimpleConsole(); log.SetMinimumLevel(LogLevel.Warning); });
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddJsonFile(Path.Combine(root, "belge-denetimi.json"), optional: true, reloadOnChange: false);
                // Ayrı ve kaldırılabilir deneme sırrı; okul/üretim ayarlarına karışmaz.
                if (useSmtp) config.AddUserSecrets("CapYandal-Temporary-Gmail-Demo");
                config.AddInMemoryCollection(new Dictionary<string, string?> {
                    ["ConnectionStrings:CapYandal"] = Cs(state.Database), ["EpostaGonderimi:Etkin"] = useSmtp ? "true" : "false"
                });
                if (telefonTesti) config.AddInMemoryCollection(new Dictionary<string, string?> { ["EpostaGonderimi:UygulamaAdresi"] = testAdresi });
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<AppDbContext>();
                services.AddScoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(state.Database)).Options));
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<AyarlanabilirDenemeSaati>();
                services.AddSingleton<TimeProvider>(sp => sp.GetRequiredService<AyarlanabilirDenemeSaati>());
                if (!useSmtp)
                {
                    services.RemoveAll<IEpostaGonderici>(); services.AddSingleton<IEpostaGonderici>(mailbox);
                    services.AddSingleton<IOptions<EpostaGonderimOptions>>(Options.Create(new EpostaGonderimOptions { Etkin = true, UygulamaAdresi = testAdresi }));
                }
                services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(root, "anahtarlar")))
                    .ProtectKeysWithDpapi().SetApplicationName("CapYandal.Deneme." + state.Database);
                services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, o => o.Cookie.Name = "__Host-CapYandalDeneme");
                services.RemoveAll<BelgeDeposu>();
                services.AddSingleton(sp => new BelgeDeposu(Path.Combine(root, "belgeler"), Path.Combine(repo, "Uygulama", "CapYandal.Web", "wwwroot"),
                    new BelgeIcerikDenetimi()));
            });
        });
        using var telefonSertifikasi = args.Length == 3 && args[2] == "--telefon-test" ? TelefonHttps.Sertifika() : null;
        web.UseKestrel(o => {
            o.Listen(IPAddress.Loopback, 7298, endpoint => endpoint.UseHttps());
            if (telefonSertifikasi is not null)
                o.Listen(TelefonHttps.Adres, 7305, endpoint => endpoint.UseHttps(telefonSertifikasi));
        });
        web.StartServer();
        if (args.Length == 3 && args[2] == "--sunum-son-duzeltme")
        {
            await SunumSonDuzeltme.HazirlaAsync(web.Services, root);
            return;
        }
        if (args.Length == 3 && args[2] == "--sunum-kullanici-testi")
        {
            await KullaniciTestiSunumu.HazirlaAsync(web.Services, repo, root);
            return;
        }
        if (args.Length == 3 && args[2] == "--sunum-tutarlilik")
        {
            await SunumTutarliligi.HazirlaAsync(web.Services);
            return;
        }
        if (args.Length == 3 && args[2] == "--teslim-mufredatlari")
        {
            await TeslimMufredatlari.HazirlaAsync(web.Services, root);
            return;
        }
        if (args.Length == 3 && args[2] == "--sunum-kredi")
        {
            await SunumKrediTamamlama.HazirlaAsync(web.Services);
            return;
        }
        if (args.Length == 3 && args[2] == "--sunum-uc-yil")
        {
            await UcYillikSunumVerisi.HazirlaAsync(web.Services, repo);
            return;
        }
        if (args.Length == 3 && args[2] == "--ekran-guncelle")
        {
            await SunumFotograflari.HazirlaAsync(web.Services, repo);
            await KapanisSunumVerisi.HazirlaAsync(web.Services);
            Console.WriteLine("Yedek doğrulandı; ekran şeması ve bilinen sentetik portreler güncellendi. Parola, davet ve akademik dönem değiştirilmedi.");
            return;
        }
        if (args.Length == 3 && args[2] == "--akademik-kapanis")
        {
            await AkademikKapanis.HazirlaAsync(web.Services);
            return;
        }
        if (initialize)
        {
            await Hazirla(web.Services, repo, root);
            await File.WriteAllTextAsync(stateFile, JsonSerializer.Serialize(state with { Ready = true }));
        }
        // İlk kurulum dışında davet yalnız koordinatörün açık işlemiyle gönderilir.
        if (args.Length == 3 && args[2] == "--sunum-tamamlama")
        {
            await SunumTamamlama.HazirlaAsync(web.Services,repo,root);
            return;
        }
        if (args.Length == 3 && args[2] == "--makine-mufredatlari")
        {
            await MakineMufredatlari.HazirlaAsync(web.Services);
            return;
        }
        if (args.Length == 3 && args[2] == "--inceleme-senaryolari") await IncelemeSenaryolari.HazirlaAsync(web.Services, root);
        if (args.Length == 3 && args[2] == "--sunum-fotograflari") await SunumFotograflari.HazirlaAsync(web.Services, repo);
        if (args.Length == 3 && args[2] == "--sunum-otuz-ogrenci") await OtuzOgrenciSunumu.HazirlaAsync(web.Services, repo);
        if (args.Length == 3 && args[2] == "--sunum-belgeleri")
        {
            await SunumBelgeleri.HazirlaAsync(web.Services, repo);
            return;
        }
        if (args.Length == 3 && args[2] == "--sunum-ret-ornekleri")
        {
            await SunumRetOrnekleri.HazirlaAsync(web.Services);
            return; // Yalnız açık hazırlık komutu; sunucu/posta başlatılmaz.
        }
        if (args.Length == 3 && args[2] == "--sunum-ders-kayitlari")
        {
            await SunumDersKayitlari.HazirlaAsync(web.Services);
            return;
        }
        using (var scope = web.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "ayse.yalcin" || u.UserName == "koordinator" || u.UserName == "deneme.koordinator").Select(u => u.Id).SingleAsync();
            var pending = await db.Users.Where(u => u.OgrenciNo != null && u.PasswordHash == null &&
                db.OgrenciProgramlari.Any(p => p.OgrenciId == u.Id && p.AktifMi))
                .Select(u => u.OgrenciNo!).ToListAsync();
            foreach (var number in pending)
            {
                // Arayüz güncellemesi için yeniden başlatmak, açık ve geçerli kullanıcı davetini bozmaz.
                var valid = false;
                var mailDirectory = Path.Combine(root, "postalar");
                if (!useSmtp && Directory.Exists(mailDirectory))
                    foreach (var path in Directory.GetFiles(mailDirectory, "*.html").OrderByDescending(Path.GetFileName))
                    {
                        var html = await File.ReadAllTextAsync(path);
                        if (!html.Contains("Alıcı: " + number + "@ogr.selcuk.edu.tr", StringComparison.Ordinal)) continue;
                        var link = WebUtility.HtmlDecode(Regex.Match(html, "href=\"([^\"]+)\"").Groups[1].Value);
                        if (Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.GetLeftPart(UriPartial.Authority) == Address && uri.AbsolutePath == "/Hesap/ParolaOlustur")
                        {
                            var query = QueryHelpers.ParseQuery(uri.Query);
                            if (Guid.TryParse(query["UserId"], out var id))
                                valid = await scope.ServiceProvider.GetRequiredService<IlkDavetServisi>().GecerliMiAsync(id, query["DavetId"], query["Token"]);
                        }
                        break;
                    }
                if (valid) continue;
                var delivered = await scope.ServiceProvider.GetRequiredService<IlkDavetServisi>().GonderAsync(actor, number);
                if (useSmtp && delivered != IlkDavetSonucu.Gonderildi)
                    Console.WriteLine("Bir öğrenci daveti gönderilemedi; kayıt korundu. SMTP ayarını kontrol edin.");
                else Check(delivered, IlkDavetSonucu.Gonderildi);
            }
        }
        await GirisBilgileri.YazAsync(root);
        Console.WriteLine("\nÇAP / Yan Dal Otomasyonu: " + Address + "/Hesap/Giris");
        Console.WriteLine("Giriş bilgileri: " + Path.Combine(root, "GIRIS_BILGILERI.html"));
        Console.WriteLine(useSmtp ? "E-posta gönderimi yapılandırılmış alıcıya yönlendirilir." : "E-postalar: " + Path.Combine(root, "EPOSTALAR.html"));
        Console.WriteLine("Kayıtlar kalıcıdır. Durdurmak için Ctrl+C. " + (useSmtp ? "Gerçek e-posta gönderimi açık." : "Gerçek posta gönderilmez."));
        if (Environment.GetEnvironmentVariable("CAPYANDAL_DENEME_TARAYICI") != "0")
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Address + "/Hesap/Giris") { UseShellExecute = true });
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.TrySetResult(); };
        using var registration = web.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(() => stop.TrySetResult());
        await stop.Task;
    }

    private static async Task Hazirla(IServiceProvider services, string repo, string root)
    {
        using var scope = services.CreateScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>(); var users = sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani, UygulamaRolleri.Ogrenci })
            IdentityCheck(await roles.CreateAsync(new(role)));
        var staff = new List<(string Login, string Password)>(); Guid actor = default;
        foreach (var (login, role, first, last) in new[] {
            ("koordinator", UygulamaRolleri.Koordinator, "Koordinatör", "Hesabı"),
            ("bolum.baskani", UygulamaRolleri.BolumBaskani, "Bölüm Başkanı", "Hesabı") })
        {
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) + "aA1!";
            var email = role == UygulamaRolleri.Koordinator ? "koordinator@selcuk.edu.tr" : "bolum.baskani@selcuk.edu.tr";
            var user = new UygulamaKullanicisi { Id = Guid.NewGuid(), UserName = login, Email = email,
                Ad = first, Soyad = last, EmailConfirmed = true, AktifMi = true };
            IdentityCheck(await users.CreateAsync(user, password)); IdentityCheck(await users.AddToRoleAsync(user, role));
            if (role == UygulamaRolleri.Koordinator) actor = user.Id;
            staff.Add((login, password));
        }
        db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = "TeslimOrtamı", VarlikAnahtari = db.Database.GetDbConnection().Database,
            Islem = "IlkKurulum", YapanKullaniciId = actor, IslemAni = DateTimeOffset.UtcNow,
            YeniDeger = "Ara sınav için gerçek kişilere ait olmayan başlangıç kayıtları." });
        await db.SaveChangesAsync();
        using var catalogue = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(repo, "Gelistirme", "Veri", "2026-2027-resmi-katalog.json")));
        var all = catalogue.RootElement.GetProperty("Dersler").EnumerateArray().ToArray();
        var templates = new Dictionary<string, Guid>(); var service = sp.GetRequiredService<SablonKayitServisi>();
        foreach (var protocol in catalogue.RootElement.GetProperty("CapProtokolleri").EnumerateArray())
        {
            var source = protocol.GetProperty("KaynakAnaDal").GetString()!;
            var codes = protocol.GetProperty("ZorunluKodlar").EnumerateArray().Select(x => x.GetString()).ToHashSet();
            templates[source] = await Template(1, source, "2026–2027 ÇAP — " + source, all.Where(x => codes.Contains(x.GetProperty("Kod").GetString()) || x.GetProperty("Tur").GetInt32() == 1));
        }
        // Doğrulanmış yan dal protokolü yok: gerçek katalogdan seçilen bu alt küme yalnız işlev denemesidir.
        var yanDal = await Template(2, null, "2026–2027 Yan Dal", all.Where(x => new[] { "3301156", "3301351", "3301352", "3301354", "3301454", "3301455" }.Contains(x.GetProperty("Kod").GetString())));
        var names = new[] { ("Deniz", "Yılmaz"), ("Eren", "Kaya"), ("Elif", "Demir"), ("Arda", "Çelik"), ("İpek", "Şahin"),
            ("Duru", "Yıldız"), ("Bora", "Aydın"), ("Selin", "Arslan"), ("Mert", "Koç"), ("Ece", "Aksoy") };
        var sources = templates.Keys.ToArray();
        var curriculum = new Mufredat { Id = Guid.NewGuid(), Ad = "2026–2027", BaslangicYili = 2026, EtkinMi = true, OlusturanKullaniciId = actor, OlusturmaAni = DateTimeOffset.UtcNow };
        db.Mufredatlar.Add(curriculum);
        foreach (var templateId in templates.Values.Append(yanDal))
            (await db.DersSablonlari.SingleAsync(x => x.Id == templateId)).MufredatId = curriculum.Id;
        foreach (var source in sources)
            foreach (var kind in new[] { OgrenciProgramTuru.Cap, OgrenciProgramTuru.YanDal })
                if (!await db.KaynakAnaDallar.AnyAsync(x => x.Tur == kind && x.Ad == source)) db.KaynakAnaDallar.Add(new() { Id = Guid.NewGuid(), Tur = kind, Ad = source, EtkinMi = true });
        await db.SaveChangesAsync();
        for (var i = 0; i < names.Length; i++)
        {
            var source = sources[i % 2]; var number = (900000101 + i).ToString();
            Check(await sp.GetRequiredService<OgrenciKayitServisi>().EkleAsync(actor, new() {
                OgrenciNo = number, Ad = names[i].Item1, Soyad = names[i].Item2, KurumsalEposta = number + "@ogr.selcuk.edu.tr",
                KaynakAnaDal = source, Tur = i < 5 ? OgrenciProgramTuru.Cap : OgrenciProgramTuru.YanDal,
                MufredatSablonId = i < 5 ? templates[source] : yanDal,
                ProtokolSurumu = "kisisel", ProtokolDayanagi = "Örnek ders planı", KisiselPlan = new() { BelgeAdi = "Örnek ders planı", BelgeSurumu = "1", ToplamAkts = "4", ZorunluDersler = "3301156 | Bilgisayar Mühendisliğine Giriş | 4" },
                KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz }), OgrenciKayitSonucu.Basarili);
        }
        // Teslim listesinde her program türünün pasif durum görünümü servis ve denetim iziyle hazırlanır.
        foreach (var kind in new[] { OgrenciProgramTuru.Cap, OgrenciProgramTuru.YanDal })
        {
            var hedefNo = kind == OgrenciProgramTuru.Cap ? "900000101" : "900000106";
            var passive = await db.OgrenciProgramlari.AsNoTracking()
                .Where(x => x.Tur == kind && db.Users.Any(u => u.Id == x.OgrenciId && u.OgrenciNo == hedefNo))
                .Select(x => new { x.Id, x.RowVersion }).SingleAsync();
            Check(await sp.GetRequiredService<ProgramKararServisi>().KaydetAsync(actor, new ProgramKararModeli
            {
                ProgramId = passive.Id, Karar = ProgramKararTuru.KayitKapatma,
                Gerekce = "Öğrencinin program kaydı koordinatör kararıyla kapatıldı.", Surum = passive.RowVersion
            }), ProgramKararSonucu.Basarili);
        }
        var period = await db.Donemler.SingleOrDefaultAsync(x => x.AkademikYilBaslangici == 2026 && x.Yariyil == AkademikYariyil.Guz);
        if (period is null)
        {
            period = new Donem { Id = Guid.NewGuid(), AkademikYilBaslangici = 2026, Yariyil = AkademikYariyil.Guz, Kod = "2026-Guz", Ad = "2026–2027 Güz" };
            db.Donemler.Add(period);
        }
        period.IslemDonemiMi = true;
        await db.SaveChangesAsync();
        Check(await sp.GetRequiredService<KayitKapisiServisi>().KaydetAsync(actor, new() { Yil = 2026, Yariyil = 1, Niyet = 1, Baslangic = "", Bitis = "" }), KayitKapiSonucu.Basarili);
        var html = new StringBuilder("<!doctype html><html lang=tr><meta charset=utf-8><title>ÇAP/YDP Öğrenci Takip Otomasyonu</title><body style='font:16px system-ui;max-width:960px;margin:40px auto;color:#173466'><h1>ÇAP/YDP Öğrenci Takip Otomasyonu</h1>");
        html.Append($"<p><a href='{Address}/Hesap/Giris'>Uygulamaya giriş yap</a> · <a href='EPOSTALAR.html'>E-postalar</a></p><p>Bu dosya değerlendirme hesaplarının ilk şifrelerini içerir; paylaşmayın.</p><h2>Personel</h2><table border=1 cellpadding=10><tr><th>Kullanıcı adı</th><th>İlk şifre</th></tr>");
        foreach (var item in staff) html.Append($"<tr><td>{item.Login}</td><td>{item.Password}</td></tr>");
        html.Append("</table><h2>Öğrenciler</h2><p>Posta kutusunda öğrenci numaranıza ait en yeni bağlantıyı açın; kendi şifrenizi belirleyin. Sonraki girişlerde öğrenci numarası ve o şifre kullanılır.</p><ol>");
        for (var i = 0; i < names.Length; i++) html.Append($"<li>{900000101 + i} — {names[i].Item1} {names[i].Item2} — {(i < 5 ? "ÇAP" : "Yan dal")} — {sources[i % 2]}</li>");
        html.Append("</ol><h2>Kontrol akışı</h2><ol><li>Aktif ÇAP öğrencisi 900000102'nin davetinden kendi şifrenizi oluşturun ve öğrenci olarak giriş yapın.</li><li>Ders Kaydı ekranından listeyi seçip gönderin.</li><li>Sohbetten mesaj/dosya gönderin; belgeleri ve profilinizi inceleyin.</li><li>Çıkış yapıp koordinatör olarak girin; öğrencinin listesini inceleyip karar verin.</li><li>Başka öğrenciyle girip önceki öğrencinin özel listesinin görünmediğini kontrol edin.</li><li>Bölüm başkanı hesabıyla salt-okunur ekranları inceleyin.</li></ol><p>ÇAP listeleri kaynak bölümlerin protokollerinden; yan dal listesi değerlendirme akışını göstermek üzere hazırlanmıştır. Önceden kişisel ders listesi veya akademik onay atanmadı. Kayıt kapısını koordinatör yönetir. Yeni e-posta geldiğinde E-postalar sayfasını yenileyin.</p></body></html>");
        await File.WriteAllTextAsync(Path.Combine(root, "BASLANGIC.html"), html.ToString());

        async Task<Guid> Template(int kind, string? source, string name, IEnumerable<JsonElement> courses)
        {
            Check(await service.EkleAsync(actor, new() { Tur = kind, KaynakAnaDal = source, MufredatNo = 1, MufredatAdi = name }), SablonKayitSonucu.Basarili);
            var template = await db.DersSablonlari.SingleAsync(x => x.MufredatAdi == name);
            Check(await service.KaydetAsync(actor, new() { SablonId = template.Id, Surum = Convert.ToBase64String(template.RowVersion), Dersler = courses.Select(x => new SablonDersGirdisi {
                Kod = x.GetProperty("Kod").GetString(), Ad = x.GetProperty("Ad").GetString(), Kredi = x.GetProperty("Kredi").GetString(),
                Akts = x.GetProperty("Akts").GetString(), MufredatYariyili = x.GetProperty("MufredatYariyili").GetInt32(), Tur = x.GetProperty("Tur").GetInt32() }).ToList() }), SablonKayitSonucu.Basarili);
            return template.Id;
        }
    }
    private static void Check<T>(T actual, T expected) { if (!Equals(actual, expected)) throw new InvalidOperationException($"Başlangıç hazırlığı durduruldu: {typeof(T).Name} / {actual}"); }
    private static void IdentityCheck(IdentityResult result) { if (!result.Succeeded) throw new InvalidOperationException("Başlangıç hesabı hazırlanamadı: " + string.Join(",", result.Errors.Select(e => e.Code))); }
    private sealed record Ortam(string Database, string Owner, bool Ready);
}

internal sealed class YerelPostaKutusu(string root) : IEpostaGonderici
{
    private readonly SemaphoreSlim gate = new(1, 1);
    public async Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi ileti, CancellationToken cancellationToken = default)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var dir = Path.Combine(root, "postalar"); Directory.CreateDirectory(dir);
            var file = DateTime.UtcNow.ToString("yyyyMMddHHmmssfffffff") + "_" + Guid.NewGuid().ToString("N") + ".html";
            var body = WebUtility.HtmlEncode(ileti.Govde);
            body = Regex.Replace(body, @"https://localhost:7298/[^\s<]+", m => $"<a href=\"{m.Value}\">{m.Value}</a>");
            await File.WriteAllTextAsync(Path.Combine(dir, file), "<!doctype html><meta charset=utf-8><title>E-posta</title><h1>E-posta önizlemesi</h1><h2>" + WebUtility.HtmlEncode(ileti.Konu) + "</h2><p>Alıcı: " + WebUtility.HtmlEncode(ileti.Alici) + "</p><pre style='white-space:pre-wrap;overflow-wrap:anywhere'>" + body + "</pre>", cancellationToken);
            // En yeni ileti en üstte. Dosyalar web kökünün dışındadır; HTTP'den sunulmaz.
            var links = Directory.GetFiles(dir, "*.html").OrderByDescending(Path.GetFileName).Select(p =>
            {
                var saved = File.ReadAllText(p);
                var recipient = Regex.Match(saved, @"<p>Alıcı: ([^<]+)</p>").Groups[1].Value;
                var subject = Regex.Match(saved, @"<h2>([^<]+)</h2>").Groups[1].Value;
                return $"<li><a href='postalar/{Path.GetFileName(p)}'>{recipient} — {subject}</a> <small>{Path.GetFileName(p)[..14]}</small></li>";
            });
            var emailHtml = "<!doctype html><meta charset=utf-8><title>E-postalar — ÇAP / Yan Dal Otomasyonu</title><h1>E-postalar</h1><p>E-posta içeriklerini buradan inceleyebilirsiniz. Bağlantılar hesap erişimi sağlar; dosyayı paylaşmayın. Yeni e-posta için sayfayı yenileyin.</p><ul>" + string.Join("", links) + "</ul>";
            await File.WriteAllTextAsync(Path.Combine(root, "EPOSTALAR.html"), emailHtml, cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "POSTA_KUTUSU.html"), emailHtml, cancellationToken); // Eski bağlantılar korunur.
            return EpostaGonderimSonucu.SmtpSunucusuKabulEtti;
        }
        finally { gate.Release(); }
    }
}

