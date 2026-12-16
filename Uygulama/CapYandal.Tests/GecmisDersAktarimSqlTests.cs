using System.Data.Common;
using System.Text.Json;
using System.Security.Claims;
using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Controllers;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Ogrenci;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Sohbet;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.Hesap;
using CapYandal.Web.Services.Eposta;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    // Birleşik kabul — yalnız sahip olunan GUID DB'de gerçek migration ve doğrulanmış başlangıç yedeği kullanılır.
    [SqlServerFact]
    public async Task TopluIlkAktarimKilitMukkerrerVeAraHataGeriAlmasiniKorur()
    {
        var name = "CapYandal_Kabul_" + Guid.NewGuid().ToString("N");
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
        string Cs(string database) => new SqlConnectionStringBuilder { DataSource = "lpc:localhost", InitialCatalog = database,
            IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10 }.ConnectionString;
        var created = false; string? backupPath = null;
        Exception? originalError = null;
        var temporaryRoot = Path.Combine(Path.GetTempPath(), name); var ownTemporaryRoot = false;
        var uploadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync();
        async Task Execute(string sql)
        {
            await using var command = admin.CreateCommand(); command.CommandTimeout = 90; command.CommandText = sql;
            if (backupPath is not null) command.Parameters.AddWithValue("@backup", backupPath);
            await command.ExecuteNonQueryAsync();
        }
        try
        {
            await Execute($"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{name}];"); created = true;
            await using (var path = admin.CreateCommand())
            {
                path.CommandText = "SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))";
                var directory = Assert.IsType<string>(await path.ExecuteScalarAsync());
                backupPath = directory.TrimEnd('\\', '/') + "\\" + name + "_Bos.bak";
            }
            await Execute($"BACKUP DATABASE [{name}] TO DISK=@backup WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM;");
            var failure = new IkinciSatirHatasi();
            var services = new ServiceCollection(); services.AddLogging(); services.AddSingleton<TimeProvider>(TimeProvider.System);
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(Cs(name)).AddInterceptors(failure));
            services.AddIdentityCore<UygulamaKullanicisi>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();
            services.AddScoped<HesapErisimi>(); services.AddScoped<DersDenemeServisi>(); services.AddScoped<GecmisDersAktarimServisi>();
            services.AddScoped<DersListeOkumaServisi>();
            services.AddScoped<DersListeServisi>();
            services.AddScoped<DersOnayServisi>();
            services.AddScoped<ProgramTakipNotuServisi>();
            services.AddScoped<AkademikKosulServisi>();
            services.AddScoped<SohbetServisi>();
            services.AddScoped<GorusmeBilgisiServisi>();
            services.AddScoped<KayitKapisiServisi>();
            services.AddScoped<CapYandal.Web.Services.Dersler.SablonKayitServisi>();
            await using (var provider = services.BuildServiceProvider())
            {
                var coordinator = Guid.NewGuid(); var student = Guid.NewGuid(); var head = Guid.NewGuid();
                var program = Guid.NewGuid(); var template = Guid.NewGuid(); var period = Guid.NewGuid(); var secondPeriod = Guid.NewGuid();
                var course1 = Guid.NewGuid(); var course2 = Guid.NewGuid(); var futurePeriod = Guid.NewGuid(); var httpPeriod = Guid.NewGuid();
                var password = Guid.NewGuid().ToString("N")[..16] + "aA1!";
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(name, db.Database.GetDbConnection().Database);
                    await db.Database.MigrateAsync();
                    Assert.False(db.Database.HasPendingModelChanges());
                    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                    var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                    foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.Ogrenci, UygulamaRolleri.BolumBaskani })
                        Assert.True((await roles.CreateAsync(new(role))).Succeeded);
                    foreach (var (id, role, login) in new[] { (coordinator, UygulamaRolleri.Koordinator, "sentetik.aktarim"),
                        (student, UygulamaRolleri.Ogrenci, "000000081"), (head, UygulamaRolleri.BolumBaskani, "sentetik.baskan") })
                    {
                        var user = new UygulamaKullanicisi { Id = id, UserName = login, OgrenciNo = role == UygulamaRolleri.Ogrenci ? login : null,
                            Email = id + "@test.invalid", Ad = "Sentetik", Soyad = "Aktarım", EmailConfirmed = true, AktifMi = true,
                            KisiselEposta = role == UygulamaRolleri.Ogrenci ? "sentetik@example.invalid" : null };
                        Assert.True((await users.CreateAsync(user, password)).Succeeded);
                        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
                    }
                    db.DersSablonlari.Add(new() { Id = template, Tur = OgrenciProgramTuru.YanDal, HedefBolum = "Bilgisayar Mühendisliği",
                        Ad = "Sentetik katalog", OlusturanKullaniciId = coordinator, OlusturulmaAni = DateTimeOffset.UtcNow });
                    db.OgrenciProgramlari.Add(new() { Id = program, OgrenciId = student, Tur = OgrenciProgramTuru.YanDal,
                        HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = "Sentetik", MufredatSablonId = template, BaslangicTarihi = new(2024, 9, 1) });
                    db.Donemler.AddRange(new Donem { Id = period, AkademikYilBaslangici = 2024, Yariyil = AkademikYariyil.Guz, Kod = "s24g", Ad = "2024 Güz" },
                        new Donem { Id = secondPeriod, AkademikYilBaslangici = 2024, Yariyil = AkademikYariyil.Bahar, Kod = "s24b", Ad = "2025 Bahar" },
                        new Donem { Id = Guid.NewGuid(), AkademikYilBaslangici = 2026, Yariyil = AkademikYariyil.Guz, Kod = "s26g", Ad = "2026 Güz", IslemDonemiMi = true },
                        new Donem { Id = futurePeriod, AkademikYilBaslangici = 2027, Yariyil = AkademikYariyil.Guz, Kod = "s27g", Ad = "2027 Güz" },
                        new Donem { Id = httpPeriod, AkademikYilBaslangici = 2023, Yariyil = AkademikYariyil.Guz, Kod = "s23g", Ad = "2023 Güz" });
                    foreach (var (id, code) in new[] { (course1, "3310081"), (course2, "3310082") })
                    {
                        db.Dersler.Add(new() { Id = id, Tur = OgrenciProgramTuru.YanDal, HedefBolum = "Bilgisayar Mühendisliği", Kod = code, Ad = "Sentetik ders " + code, Akts = 5 });
                        db.SablonDersleri.Add(new() { SablonId = template, DersId = id, Kod = code, Ad = "Sentetik ders " + code, Akts = 5, Kredi = 3, Tur = DersTuru.Zorunlu, MufredatYariyili = 1 });
                    }
                    await db.SaveChangesAsync();
                }
                async Task<GecmisDersAktarimModeli> Input(Guid targetPeriod)
                {
                    using var scope = provider.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    return new() { ProgramId = program, DonemId = targetPeriod, Gerekce = "Sentetik eski onaylı transkript ve katalog eşleşmesi doğrulandı.",
                        ProgramSurum = Convert.ToBase64String((await db.OgrenciProgramlari.SingleAsync()).RowVersion),
                        SablonSurum = Convert.ToBase64String((await db.DersSablonlari.SingleAsync()).RowVersion),
                        DonemSurum = Convert.ToBase64String((await db.Donemler.SingleAsync(x => x.Id == targetPeriod)).RowVersion),
                        Satirlar = [new() { DersId = course1, Durum = DersDenemeDurumu.Gecti, Not = "AA", GecilenDonemId = targetPeriod },
                            new() { DersId = course2, Durum = DersDenemeDurumu.Kaldi, Not = "FF" }] };
                }
                async Task<DersDenemeSonucu> Submit(Guid actor, GecmisDersAktarimModeli input)
                {
                    using var scope = provider.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var tracked = await db.OgrenciProgramlari.SingleAsync(x => x.Id == program);
                    var result = (await scope.ServiceProvider.GetRequiredService<GecmisDersAktarimServisi>().AktarAsync(actor, input, default)).Sonuc;
                    Assert.Equal(EntityState.Unchanged, db.Entry(tracked).State);
                    return result;
                }
                var input = await Input(period);
                Assert.Equal(DersDenemeSonucu.IzinYok, await Submit(head, input));
                Assert.Equal(DersDenemeSonucu.IzinYok, await Submit(student, input));
                var stale = await Input(period); stale.SablonSurum = "AAAAAAAAAAA=";
                Assert.Equal(DersDenemeSonucu.Cakisma, await Submit(coordinator, stale));
                Assert.Equal(DersDenemeSonucu.Basarili, await Submit(coordinator, input));
                Assert.Equal(DersDenemeSonucu.Cakisma, await Submit(coordinator, input));
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var list = await db.DersSecimleri.SingleAsync(); Assert.True(list.GecmisAktarimiMi && list.OgrenciKilidi); Assert.Equal(DersSecimiDurumu.Onaylandi, list.Durum);
                    Assert.Equal(2, await db.DersDenemeleri.CountAsync(x => x.Kaynak == DersKayitKaynagi.GecmisAktarim));
                    Assert.Equal(2, await db.DersDenemeSurumleri.CountAsync(x => x.OnayDurumu == KayitOnayDurumu.Onaylandi && x.SurumNo == 1));
                    Assert.Equal(1, await db.DersListeSurumleri.CountAsync());
                    var read = await scope.ServiceProvider.GetRequiredService<DersListeOkumaServisi>().OkuAsync(student, true, 2024, 1, default);
                    var entry = Assert.Single(read!.Listeler); Assert.True(entry.GecmisAktarimiMi); Assert.False(entry.Duzenlenebilir);
                    Assert.All(entry.Denemeler!, x => Assert.False(x.Duzenlenebilir));
                    var available = await scope.ServiceProvider.GetRequiredService<GecmisDersAktarimServisi>().SeceneklerAsync(coordinator, program, default);
                    Assert.DoesNotContain(available!.Donemler, x => x.Id == period);
                    var snapshot = await db.DersSecimKalemleri.FirstAsync();
                    var forged = await scope.ServiceProvider.GetRequiredService<DersDenemeServisi>().KaydetAsync(coordinator, new() {
                        ProgramId = program, DonemId = period, DersSecimKalemiId = snapshot.Id, Durum = DersDenemeDurumu.Alindi,
                        Gerekce = "Sentetik kaynak değiştirme denemesi", OnayDurumu = KayitOnayDurumu.Onaylandi });
                    Assert.Equal(DersDenemeSonucu.Cakisma, forged.Sonuc);

                    var admission = await db.OgrenciProgramlari.SingleAsync(x => x.Id == program);
                    var originalYear = admission.KabulAkademikYilBaslangici;
                    var originalTerm = admission.KabulYariyili;
                    admission.KabulAkademikYilBaslangici = 2026;
                    admission.KabulYariyili = AkademikYariyil.Guz;
                    await db.SaveChangesAsync();
                    var historyService = scope.ServiceProvider.GetRequiredService<GecmisDersAktarimServisi>();
                    var beforeAdmission = await historyService.SeceneklerAsync(coordinator, program, default);
                    Assert.Empty(beforeAdmission!.Donemler);
                    Assert.Equal(DersDenemeSonucu.Gecersiz, (await historyService.AktarAsync(coordinator, await Input(secondPeriod), default)).Sonuc);
                    Assert.False(await db.DersSecimleri.AnyAsync(x => x.DonemId == secondPeriod));
                    admission.KabulAkademikYilBaslangici = originalYear;
                    admission.KabulYariyili = originalTerm;
                    await db.SaveChangesAsync();
                }
                var failed = await Input(secondPeriod); failed.Gerekce = "SENTETIK_HATA"; failure.Etkin = true;
                Assert.Equal(DersDenemeSonucu.Basarisiz, await Submit(coordinator, failed)); failure.Etkin = false;
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.False(await db.DersSecimleri.AnyAsync(x => x.DonemId == secondPeriod));
                    Assert.False(await db.DersSecimKalemleri.AnyAsync(x => x.DonemId == secondPeriod));
                    Assert.False(await db.DersDenemeleri.AnyAsync(x => x.DonemId == secondPeriod));
                    Assert.Equal(2, await db.DersDenemeSurumleri.CountAsync()); Assert.Equal(3, await db.DegisiklikGecmisi.CountAsync());
                }
                var racingInput = await Input(secondPeriod);
                var race = await Task.WhenAll(Submit(coordinator, racingInput), Submit(coordinator, racingInput));
                Assert.Equal(1, race.Count(x => x == DersDenemeSonucu.Basarili));
                Assert.Equal(1, race.Count(x => x == DersDenemeSonucu.Cakisma));
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(2, await db.DersSecimleri.CountAsync()); Assert.Equal(4, await db.DersDenemeleri.CountAsync());
                    Assert.Equal(4, await db.DersDenemeSurumleri.CountAsync()); Assert.Equal(6, await db.DegisiklikGecmisi.CountAsync());
                }
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var list = await db.DersSecimleri.AsNoTracking().SingleAsync(x => x.DonemId == period);
                    var snapshot = await db.DersSecimKalemleri.AsNoTracking().SingleAsync(x => x.ListeId == list.Id && x.DersId == course1);
                    var attempt = await db.DersDenemeleri.AsNoTracking().SingleAsync(x => x.DersSecimKalemiId == snapshot.Id);
                    var command = new DersDenemeModeli { ProgramId = program, DonemId = period, DersSecimKalemiId = snapshot.Id,
                        DenemeId = attempt.Id, BeklenenSurum = 1, Durum = DersDenemeDurumu.Gecti, Not = "AA", GecilenDonemId = futurePeriod,
                        OnayDurumu = KayitOnayDurumu.Onaylandi, Gerekce = "Sentetik yanlış dönem denemesi" };
                    var grades = scope.ServiceProvider.GetRequiredService<DersDenemeServisi>();
                    Assert.Equal(DersDenemeSonucu.Gecersiz, (await grades.KaydetAsync(coordinator, command)).Sonuc);
                    // Normal liste düzeltmesi için kayıt kapısının açık olması gerekir.
                    db.DersKayitKapilari.Add(new() { DonemId = period, AcikMi = true });
                    await db.SaveChangesAsync();
                    var templateVersion = Convert.ToBase64String((await db.DersSablonlari.AsNoTracking().SingleAsync()).RowVersion);
                    Assert.Equal(DersListeSonucu.Gecersiz, (await scope.ServiceProvider.GetRequiredService<DersListeServisi>().DuzeltAsync(coordinator,
                        new(list.Id, Convert.ToBase64String(list.RowVersion), templateVersion, [course1], "Sentetik kişisel liste düzeltmesi"))).Sonuc);
                    Assert.Equal(DersOnaySonucu.Basarili, await scope.ServiceProvider.GetRequiredService<DersOnayServisi>().OnaylaAsync(coordinator,
                        new(list.Id, Convert.ToBase64String(list.RowVersion), DersSecimiDurumu.Reddedildi, "Sentetik kilitli liste düzeltme öncesi karar")));
                    list = await db.DersSecimleri.AsNoTracking().SingleAsync(x => x.DonemId == period);
                    var correction = await scope.ServiceProvider.GetRequiredService<DersListeServisi>().DuzeltAsync(coordinator,
                        new(list.Id, Convert.ToBase64String(list.RowVersion), templateVersion, [course1], "Sentetik kişisel liste düzeltmesi"));
                    Assert.Equal(DersListeSonucu.Basarili, correction.Sonuc);
                    command.GecilenDonemId = period;
                    Assert.Equal(DersDenemeSonucu.Gecersiz, (await grades.KaydetAsync(coordinator, command)).Sonuc);
                    Assert.Equal(4, await db.DersDenemeSurumleri.CountAsync());
                }
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var notes = scope.ServiceProvider.GetRequiredService<ProgramTakipNotuServisi>();
                    await GeriAlmaKontrolu(provider, failure, "ProgramTakipNotuEkle", async () => Assert.Equal(ProgramTakipNotuSonucu.Basarisiz,
                        await notes.EkleAsync(coordinator, new() { ProgramId = program, Metin = "Sentetik kalıcı özel not" })));
                    Assert.Equal(ProgramTakipNotuSonucu.Basarili, await notes.EkleAsync(coordinator, new() { ProgramId = program, Metin = "Sentetik kalıcı özel not" }));
                    var row = notes.SonKayit!;
                    var edit = new ProgramTakipNotuDuzenleModeli { ProgramId = program, NotId = row.Id, Surum = Convert.FromBase64String(row.Surum), Metin = "Sentetik düzeltilmiş özel not" };
                    Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await notes.DuzenleAsync(coordinator, edit));
                    edit.Gerekce = "Sentetik yazım düzeltmesi";
                    await GeriAlmaKontrolu(provider, failure, "ProgramTakipNotuDuzenle", async () => Assert.Equal(ProgramTakipNotuSonucu.Basarisiz, await notes.DuzenleAsync(coordinator, edit)));
                    Assert.Equal(ProgramTakipNotuSonucu.IzinYok, await notes.DuzenleAsync(head, edit));
                    Assert.Equal(ProgramTakipNotuSonucu.Basarili, await notes.DuzenleAsync(coordinator, edit));
                    var editAudit = await db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.VarlikAnahtari == row.Id.ToString() && x.Islem == "ProgramTakipNotuDuzenle");
                    using (var oldText = JsonDocument.Parse(editAudit.OncekiDeger!)) Assert.Equal(row.Metin, oldText.RootElement.GetProperty("Metin").GetString());
                    using (var editText = JsonDocument.Parse(editAudit.YeniDeger!)) Assert.Equal(edit.Gerekce, editText.RootElement.GetProperty("Gerekce").GetString());
                    row = notes.SonKayit!;
                    var cancel = new ProgramTakipNotuSilModeli { ProgramId = program, NotId = row.Id, Surum = Convert.FromBase64String(row.Surum) };
                    Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await notes.SilAsync(coordinator, cancel));
                    cancel.Gerekce = "  Sentetik hatalı not iptali  ";
                    await GeriAlmaKontrolu(provider, failure, "ProgramTakipNotuIptal", async () => Assert.Equal(ProgramTakipNotuSonucu.Basarisiz, await notes.SilAsync(coordinator, cancel)));
                    Assert.Equal(ProgramTakipNotuSonucu.IzinYok, await notes.SilAsync(head, cancel));
                    Assert.Equal(ProgramTakipNotuSonucu.IzinYok, await notes.SilAsync(student, cancel));
                    Assert.Equal(ProgramTakipNotuSonucu.Basarili, await notes.SilAsync(coordinator, cancel));
                    db.ChangeTracker.Clear();
                    var retained = await db.ProgramTakipNotlari.SingleAsync(x => x.Id == row.Id);
                    Assert.True(retained.SilindiMi); Assert.Equal(row.Metin, retained.Metin);
                    var audit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == row.Id.ToString() && x.Islem == "ProgramTakipNotuIptal");
                    using var after = JsonDocument.Parse(audit.YeniDeger!);
                    Assert.Equal(cancel.Gerekce.Trim(), after.RootElement.GetProperty("Gerekce").GetString());
                    using var previousNote = JsonDocument.Parse(audit.OncekiDeger!);
                    Assert.Equal(row.Metin, previousNote.RootElement.GetProperty("Metin").GetString());
                    Assert.Equal(ProgramTakipNotuSonucu.Bulunamadi, await notes.SilAsync(coordinator, cancel));
                }
                using (var scope = provider.CreateScope())
                {
                    var rules = scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var firstRule = new AkademikKuralGirdisi(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.TekEsik, 2.70m, null, null, "Sentetik ilk açıklama");
                    var removedRule = firstRule with { Amac = GanoKontrolAmaci.Tamamlama, Aciklama = "Sentetik kaldırılacak kural" };
                    var firstSave = await rules.KaydetAsync(coordinator, new(OgrenciProgramTuru.YanDal, null, [firstRule, removedRule]));
                    Assert.Equal(AkademikKosulDurumu.Basarili, firstSave.Durum);
                    var original = await rules.OkuAsync(coordinator, OgrenciProgramTuru.YanDal);
                    var changed = original.Kurallar![0] with { NormalEsik = 2.80m, Aciklama = "Sentetik güncel açıklama" };
                    var secondSave = await rules.KaydetAsync(coordinator, new(OgrenciProgramTuru.YanDal, firstSave.SurumId, [changed]));
                    Assert.Equal(AkademikKosulDurumu.Basarili, secondSave.Durum);
                    var audit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == secondSave.SurumId!.Value.ToString());
                    using var before = JsonDocument.Parse(audit.OncekiDeger!); using var after = JsonDocument.Parse(audit.YeniDeger!);
                    var beforeRules = before.RootElement.GetProperty("Kurallar"); var afterRules = after.RootElement.GetProperty("Kurallar");
                    Assert.Equal(2, beforeRules.GetArrayLength()); Assert.Equal(1, afterRules.GetArrayLength());
                    Assert.Equal(2.70m, beforeRules[0].GetProperty("NormalEsik").GetDecimal());
                    Assert.Equal(2.80m, afterRules[0].GetProperty("NormalEsik").GetDecimal());
                    Assert.Equal("Sentetik güncel açıklama", afterRules[0].GetProperty("Aciklama").GetString());
                    Assert.Contains(beforeRules.EnumerateArray(), x => x.GetProperty("Aciklama").GetString() == "Sentetik kaldırılacak kural");
                    var count = await db.DegisiklikGecmisi.CountAsync(); failure.KuralAuditHatasi = true;
                    Assert.Equal(AkademikKosulDurumu.Basarisiz, (await rules.KaydetAsync(coordinator,
                        new(OgrenciProgramTuru.YanDal, secondSave.SurumId, [changed with { NormalEsik = 2.90m }]))).Durum);
                    failure.KuralAuditHatasi = false;
                    Assert.Equal(2, await db.AkademikKosulSurumleri.CountAsync());
                    Assert.Equal(3, await db.KosulDegerleri.CountAsync()); Assert.Equal(count, await db.DegisiklikGecmisi.CountAsync());
                }
                using (var scope = provider.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var controller = new DersTalebiController(scope.ServiceProvider.GetRequiredService<SohbetServisi>()) {
                        ControllerContext = new() { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, student.ToString()), new Claim(ClaimTypes.Role, UygulamaRolleri.Ogrenci)], "Sentetik")) } } };
                    var request = new DersTalebiModeli { IstekId = Guid.NewGuid(), DersKodu = "3311999", DersAdi = "Sentetik katalog dışı ders", Aciklama = "Sentetik talep" };
                    Assert.IsType<OkResult>(await controller.Gonder(request, default));
                    Assert.IsType<OkResult>(await controller.Gonder(request, default));
                    var message = await db.SohbetMesajlari.SingleAsync(x => x.Id == request.IstekId);
                    Assert.Equal(student, message.OgrenciId); Assert.Equal(student, message.GonderenKullaniciId);
                    Assert.Equal(request.MesajMetni(), message.Metin);
                    request.DersAdi = "Farklı içerik";
                    Assert.IsType<ConflictObjectResult>(await controller.Gonder(request, default));
                    Assert.Equal(1, await db.SohbetMesajlari.CountAsync()); Assert.Equal(2, await db.Dersler.CountAsync());
                    Assert.Equal(2, await db.DersSecimleri.CountAsync());
                }
                Assert.False(Directory.Exists(temporaryRoot)); Directory.CreateDirectory(temporaryRoot); ownTemporaryRoot = true;
                var httpDavetEtkin = false; var httpDavetMail = new BellekEpostaGonderici();
                var httpIlkDavetEtkin = false; var httpIlkDavetMail = new BellekEpostaGonderici();
                await using (var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("ConnectionStrings:CapYandal", Cs(name));
                    builder.UseEnvironment("Development"); builder.ConfigureLogging(log => log.ClearProviders());
                    builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?> {
                        ["ConnectionStrings:CapYandal"] = Cs(name), ["EpostaGonderimi:Etkin"] = "false" }));
                    builder.ConfigureTestServices(testServices =>
                    {
                        testServices.RemoveAll<AppDbContext>();
                        testServices.AddScoped(_ => new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(name)).AddInterceptors(failure).Options));
                        testServices.AddScoped(sp => new PersonelErisimServisi(sp.GetRequiredService<AppDbContext>(),
                            sp.GetRequiredService<UserManager<UygulamaKullanicisi>>(), sp.GetRequiredService<HesapErisimi>(), httpDavetMail,
                            httpDavetEtkin ? Options.Create(new EpostaGonderimOptions { Etkin = true, UygulamaAdresi = "https://example.invalid" })
                                : sp.GetRequiredService<IOptions<EpostaGonderimOptions>>(), TimeProvider.System, NullLogger<PersonelErisimServisi>.Instance));
                        testServices.AddScoped(sp => new IlkDavetServisi(sp.GetRequiredService<UserManager<UygulamaKullanicisi>>(),
                            sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<HesapErisimi>(), httpIlkDavetMail,
                            httpIlkDavetEtkin ? Options.Create(new EpostaGonderimOptions { Etkin = true, UygulamaAdresi = "https://example.invalid" })
                                : sp.GetRequiredService<IOptions<EpostaGonderimOptions>>(), NullLogger<IlkDavetServisi>.Instance));
                        testServices.RemoveAll<BelgeDeposu>();
                        testServices.AddSingleton(new BelgeDeposu(Path.Combine(temporaryRoot, "belgeler"), Path.Combine(temporaryRoot, "webroot"), BelgeDenetimTestVerisi.Denetim()));
                        testServices.AddDataProtection().UseEphemeralDataProtectionProvider();
                        foreach (var descriptor in testServices.Where(x => x.ServiceType == typeof(IHostedService) && x.ImplementationType?.Namespace?.StartsWith("CapYandal.Web", StringComparison.Ordinal) == true).ToArray())
                            testServices.Remove(descriptor);
                    });
                }))
                {
                    using (var scope = factory.Services.CreateScope()) Assert.Equal(name, scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database);
                    var clientNumber = 0;
                    HttpClient Client()
                    {
                        var address = IPAddress.Parse("192.0.2." + ++clientNumber);
                        return new(new Microsoft.AspNetCore.Mvc.Testing.Handlers.CookieContainerHandler {
                            InnerHandler = factory.Server.CreateHandler(context => context.Connection.RemoteIpAddress = address)
                        }) { BaseAddress = new("https://localhost") };
                    }
                    using var coord = Client(); using var pupil = Client(); using var principal = Client();
                    async Task<HttpResponseMessage> Post(HttpClient client, string path, Dictionary<string, string> fields, string page)
                    {
                        using var response = await client.GetAsync(page); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                        var html = await response.Content.ReadAsStringAsync();
                        var token = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
                        Assert.True(token.Success); fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
                        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
                    }
                    foreach (var (client, login) in new[] { (coord, "sentetik.aktarim"), (pupil, "000000081"), (principal, "sentetik.baskan") })
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Hesap/Giris", new() { ["KullaniciAdi"] = login, ["Parola"] = password }, "/Hesap/Giris")).StatusCode);
                    var chatPage = "/Panel/Sohbet?dersTalebi=true"; var requestId = Guid.NewGuid();
                    var fields = new Dictionary<string, string> { ["IstekId"] = requestId.ToString(), ["DersKodu"] = "3311888", ["DersAdi"] = "Sentetik HTTP <script>talep</script>", ["OgrenciId"] = head.ToString() };
                    Assert.Equal(HttpStatusCode.BadRequest, (await pupil.PostAsync("/DersTalebi/Gonder", new FormUrlEncodedContent(fields))).StatusCode);
                    var emptyFields = new Dictionary<string, string>(fields) { ["DersKodu"] = " " };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(pupil, "/DersTalebi/Gonder", emptyFields, chatPage)).StatusCode);
                    await GeriAlmaKontrolu(factory.Services, failure, "MesajGonder", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(pupil, "/DersTalebi/Gonder", fields, chatPage)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/DersTalebi/Gonder", fields, chatPage)).StatusCode);
                    Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/DersTalebi/Gonder", fields, chatPage)).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await principal.PostAsync("/DersTalebi/Gonder", new FormUrlEncodedContent(fields))).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await principal.GetAsync("/GecmisDersAktarim/Secenekler?programId=" + program)).StatusCode);
                    var detail = "/Panel/OgrenciAyrintisi?id=" + program;
                    using var detailResponse = await coord.GetAsync(detail); Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
                    var detailHtml = WebUtility.HtmlDecode(await detailResponse.Content.ReadAsStringAsync());
                    Assert.Contains("Not Takibi", detailHtml);
                    Assert.DoesNotContain("gecmis-aktarim-form", detailHtml);
                    var historyHtml = WebUtility.HtmlDecode(await (await coord.GetAsync("/Panel/DersGecmisi?programId=" + program)).Content.ReadAsStringAsync());
                    Assert.Contains("Geçmiş ders ve notlar", historyHtml);
                    Assert.DoesNotContain("<script>talep</script>", await (await pupil.GetAsync("/Panel/Sohbet")).Content.ReadAsStringAsync());
                    using var optionsResponse = await coord.GetAsync("/GecmisDersAktarim/Secenekler?programId=" + program);
                    Assert.Equal(HttpStatusCode.OK, optionsResponse.StatusCode);
                    using var optionsJson = JsonDocument.Parse(await optionsResponse.Content.ReadAsStringAsync());
                    var options = optionsJson.RootElement;
                    var periodOption = options.GetProperty("donemler").EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == httpPeriod);
                    var historyFields = new Dictionary<string, string> { ["ProgramId"] = program.ToString(), ["DonemId"] = httpPeriod.ToString(),
                        ["ProgramSurum"] = options.GetProperty("programSurum").GetString()!, ["SablonSurum"] = options.GetProperty("sablonSurum").GetString()!,
                        ["DonemSurum"] = periodOption.GetProperty("surum").GetString()!, ["Gerekce"] = "Sentetik HTTP dayanak kontrolü",
                        ["Satirlar[0].DersId"] = course1.ToString(), ["Satirlar[0].Durum"] = "3", ["Satirlar[0].Not"] = "AA", ["Satirlar[0].GecilenDonemId"] = httpPeriod.ToString() };
                    Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/GecmisDersAktarim/Kaydet", new FormUrlEncodedContent(historyFields))).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await pupil.PostAsync("/GecmisDersAktarim/Kaydet", new FormUrlEncodedContent(historyFields))).StatusCode);
                    var invalidHistory = new Dictionary<string, string>(historyFields) { ["Gerekce"] = " " };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/GecmisDersAktarim/Kaydet", invalidHistory, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/GecmisDersAktarim/Kaydet", historyFields, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/GecmisDersAktarim/Kaydet", historyFields, detail)).StatusCode);
                    var privateText = "Sentetik yalnız koordinatör notu <script>not</script>";
                    using var addNote = await Post(coord, "/ProgramTakipNotlari/Ekle", new() { ["ProgramId"] = program.ToString(), ["Metin"] = privateText }, detail);
                    Assert.Equal(HttpStatusCode.OK, addNote.StatusCode);
                    using var noteJson = JsonDocument.Parse(await addNote.Content.ReadAsStringAsync());
                    var note = noteJson.RootElement.GetProperty("not");
                    var noteFields = new Dictionary<string, string> { ["ProgramId"] = program.ToString(), ["NotId"] = note.GetProperty("id").GetString()!,
                        ["Surum"] = note.GetProperty("surum").GetString()!, ["Metin"] = "Sentetik HTTP düzeltilmiş özel not" };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/ProgramTakipNotlari/Duzenle", noteFields, detail)).StatusCode);
                    noteFields["Gerekce"] = "Sentetik HTTP düzeltme gerekçesi";
                    using var editNote = await Post(coord, "/ProgramTakipNotlari/Duzenle", noteFields, detail);
                    Assert.Equal(HttpStatusCode.OK, editNote.StatusCode);
                    using var editJson = JsonDocument.Parse(await editNote.Content.ReadAsStringAsync());
                    noteFields["Surum"] = editJson.RootElement.GetProperty("not").GetProperty("surum").GetString()!;
                    using var headDetail = await principal.GetAsync(detail); Assert.Equal(HttpStatusCode.OK, headDetail.StatusCode);
                    Assert.DoesNotContain("Sentetik HTTP düzeltilmiş özel not", WebUtility.HtmlDecode(await headDetail.Content.ReadAsStringAsync()));
                    noteFields.Remove("Gerekce");
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/ProgramTakipNotlari/Sil", noteFields, detail)).StatusCode);
                    noteFields["Gerekce"] = "Sentetik HTTP iptal gerekçesi";
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/ProgramTakipNotlari/Sil", noteFields, detail)).StatusCode);

                    // Belge kabulü — istek, gerekçeli ret, yeni sürüm, onay ve kalıcı öğrenci kilidi gerçek HTTP'den geçer.
                    var documentRequest = Guid.NewGuid();
                    var askFields = new Dictionary<string, string> { ["IstekId"] = documentRequest.ToString(), ["ProgramId"] = program.ToString(),
                        ["DonemId"] = period.ToString(), ["Tur"] = "2", ["Metin"] = "Sentetik dönem transkriptini yükleyin." };
                    Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/BelgeInceleme/Iste", new FormUrlEncodedContent(askFields))).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/BelgeInceleme/Iste", askFields, detail)).StatusCode);
                    await GeriAlmaKontrolu(factory.Services, failure, "BelgeIste", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/BelgeInceleme/Iste", askFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/BelgeInceleme/Iste", askFields, detail)).StatusCode);
                    var normalList = Guid.NewGuid(); var activeItem = Guid.NewGuid(); var removedItem = Guid.NewGuid();
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        // Geçmiş aktarımı olmayan ikinci liste, öğrenci dönem notu kapısını temsil eder.
                        var normalPeriod = Guid.NewGuid();
                        db.Donemler.Add(new() { Id = normalPeriod, AkademikYilBaslangici = 2025, Yariyil = AkademikYariyil.Guz, Kod = "s25g", Ad = "2025 Güz" });
                        db.DersSecimleri.Add(new() { Id = normalList, ProgramId = program, DonemId = normalPeriod, SablonId = template,
                            GonderenKullaniciId = student, GonderimAni = DateTimeOffset.UtcNow, Durum = DersSecimiDurumu.Onaylandi,
                            OnaylayanKullaniciId = coordinator, OnayAni = DateTimeOffset.UtcNow, OgrenciKilidi = true });
                        foreach (var (itemId, courseId, code, removed) in new[] { (activeItem, course1, "3310081", false), (removedItem, course2, "3310082", true) })
                            db.DersSecimKalemleri.Add(new() { Id = itemId, ListeId = normalList, ProgramId = program, DonemId = normalPeriod, SablonId = template,
                                DersId = courseId, DersKoduKopyasi = code, DersAdiKopyasi = "Sentetik normal dönem dersi", AktsKopyasi = 5, KrediKopyasi = 3,
                                TurKopyasi = DersTuru.Zorunlu, MufredatYariyiliKopyasi = 1, EkleyenKullaniciId = student, EklenmeAni = DateTimeOffset.UtcNow,
                                IptalAni = removed ? DateTimeOffset.UtcNow : null, IptalEdenKullaniciId = removed ? coordinator : null, IptalGerekcesi = removed ? "Sentetik liste düzeltmesi" : null });
                        await db.SaveChangesAsync();
                    }
                    async Task<Dictionary<string, string>> GradeFields()
                    {
                        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        return new() { ["ProgramId"] = program.ToString(), ["DonemId"] = (await db.DersSecimleri.SingleAsync(x => x.Id == normalList)).DonemId.ToString(),
                            ["DersSecimKalemiId"] = activeItem.ToString(), ["Durum"] = "2", ["OnayDurumu"] = "1", ["Not"] = "AA", ["BeklenenSurum"] = "0" };
                    }
                    var gradeFields = await GradeFields();
                    using var missingTranscript = await Post(pupil, "/DersDeneme/Kaydet", gradeFields, "/Panel/Ogrenci");
                    Assert.Equal(HttpStatusCode.BadRequest, missingTranscript.StatusCode); Assert.Contains("transkript", await missingTranscript.Content.ReadAsStringAsync());
                    var removedGrade = new Dictionary<string, string>(gradeFields) { ["DersSecimKalemiId"] = removedItem.ToString() };
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/DersDeneme/Kaydet", removedGrade, "/Panel/Ogrenci")).StatusCode);
                    async Task<HttpStatusCode> UploadDocument(string label)
                    {
                        var page = await (await pupil.GetAsync("/Panel/Ogrenci")).Content.ReadAsStringAsync();
                        var token = Regex.Match(page, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
                        using var body = new MultipartFormDataContent();
                        foreach (var (key, value) in new Dictionary<string, string> { ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
                            ["programId"] = program.ToString(), ["donemId"] = period.ToString(), ["tur"] = "2", ["istekId"] = documentRequest.ToString() })
                            body.Add(new StringContent(value), key);
                        var bytes = new ByteArrayContent(BelgeDenetimTestVerisi.Pdf(label));
                        bytes.Headers.ContentType = new("application/pdf"); body.Add(bytes, "file", label + ".pdf");
                        using var response = await pupil.PostAsync("/Evrak/Yukle", body);
                        using var scope = factory.Services.CreateScope();
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        foreach (var key in await db.Belgeler.Where(x => x.EkBelgeIstegiId == documentRequest).Select(x => x.DepolamaAnahtari).ToListAsync())
                        {
                            Assert.NotNull(key); Assert.Matches(@"\A[a-f0-9]{32}\.pdf\z", key);
                            uploadedPaths.Add(Path.Combine(temporaryRoot, "belgeler", key));
                        }
                        return response.StatusCode;
                    }
                    async Task<Belge> LatestDocument()
                    {
                        using var scope = factory.Services.CreateScope();
                        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Belgeler.AsNoTracking()
                            .Where(x => x.EkBelgeIstegiId == documentRequest).OrderByDescending(x => x.KisiselSurumNo).FirstAsync();
                    }
                    var beforePersonalFiles = Directory.GetFiles(Path.Combine(temporaryRoot, "belgeler")).Order().ToArray();
                    await GeriAlmaKontrolu(factory.Services, failure, "KisiselEvrakGonder", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, await UploadDocument("ilk")));
                    await GeriAlmaKontrolu(factory.Services, failure, "BelgeIstegineYanit", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, await UploadDocument("ilk")));
                    Assert.Equal(beforePersonalFiles, Directory.GetFiles(Path.Combine(temporaryRoot, "belgeler")).Order().ToArray());
                    Assert.Equal(HttpStatusCode.OK, await UploadDocument("ilk"));
                    var firstDocument = await LatestDocument();
                    var decisionFields = new Dictionary<string, string> { ["ProgramId"] = program.ToString(), ["BelgeId"] = firstDocument.Id.ToString(),
                        ["Surum"] = Convert.ToBase64String(firstDocument.RowVersion), ["Karar"] = "3" };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode);
                    decisionFields["Gerekce"] = "Sentetik eksik sayfa";
                    await GeriAlmaKontrolu(factory.Services, failure, "BelgeKarari", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode));
                    await GeriAlmaKontrolu(factory.Services, failure, "BelgeIstegiKarari", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.OK, await UploadDocument("duzeltilmis"));
                    var secondDocument = await LatestDocument(); Assert.Equal(2, secondDocument.KisiselSurumNo);
                    Assert.Equal(firstDocument.KisiselBelgeSerisiId, secondDocument.KisiselBelgeSerisiId);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode);
                    decisionFields["BelgeId"] = secondDocument.Id.ToString(); decisionFields["Surum"] = Convert.ToBase64String(secondDocument.RowVersion); decisionFields["Karar"] = "2";
                    await GeriAlmaKontrolu(factory.Services, failure, "OgrenciYenilemeKilidi", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/BelgeInceleme/Karar", decisionFields, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, await UploadDocument("kilitli"));
                    // Başka dönem transkripti yeterli değildir; öğrenci kendi dönemine yüklediğinde ön onay beklemeden not yollar.
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(pupil, "/DersDeneme/Kaydet", gradeFields, "/Panel/Ogrenci")).StatusCode);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var depot = scope.ServiceProvider.GetRequiredService<BelgeDeposu>();
                        using var stream = new MemoryStream(BelgeDenetimTestVerisi.Pdf("normal transkript"));
                        var file = new FormFile(stream, 0, stream.Length, "file", "donem.pdf") { Headers = new HeaderDictionary(), ContentType = "application/pdf" };
                        var uploaded = await scope.ServiceProvider.GetRequiredService<EvrakKayitServisi>().GonderAsync(student, program, Guid.Parse(gradeFields["DonemId"]), normalList, file, KisiselBelgeTuru.CapYanDalTranskripti, null, null);
                        Assert.Equal(EvrakKayitKodu.Basarili, uploaded.Kod);
                        var doc = await db.Belgeler.SingleAsync(x => x.Id == uploaded.BelgeId);
                        Assert.Equal(BelgeOnayDurumu.OnayBekliyor, doc.OnayDurumu);
                        Assert.Matches(@"\A[a-f0-9]{32}\.pdf\z", doc.DepolamaAnahtari!);
                        uploadedPaths.Add(Path.Combine(temporaryRoot, "belgeler", doc.DepolamaAnahtari!));
                    }
                    await GeriAlmaKontrolu(factory.Services, failure, "DersDenemesiKaydet", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(pupil, "/DersDeneme/Kaydet", gradeFields, "/Panel/Ogrenci")).StatusCode));
                    using var gradeResponse = await Post(pupil, "/DersDeneme/Kaydet", gradeFields, "/Panel/Ogrenci"); Assert.Equal(HttpStatusCode.OK, gradeResponse.StatusCode);
                    using var gradeJson = JsonDocument.Parse(await gradeResponse.Content.ReadAsStringAsync());
                    gradeFields["DenemeId"] = gradeJson.RootElement.GetProperty("denemeId").GetString()!; gradeFields["BeklenenSurum"] = "1";
                    var approveGrade = new Dictionary<string, string>(gradeFields) { ["OnayDurumu"] = "2", ["Durum"] = "3", ["GecilenDonemId"] = gradeFields["DonemId"], ["Not"] = "BA" };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/DersDeneme/Kaydet", approveGrade, detail)).StatusCode);
                    approveGrade["Gerekce"] = "Sentetik transkriptte BA olduğu doğrulandı";
                    await GeriAlmaKontrolu(factory.Services, failure, "DersDenemesiSurumle", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/DersDeneme/Kaydet", approveGrade, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/DersDeneme/Kaydet", approveGrade, detail)).StatusCode);
                    gradeFields["BeklenenSurum"] = "2";
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/DersDeneme/Kaydet", gradeFields, "/Panel/Ogrenci")).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/DersDeneme/Kaydet", approveGrade, detail)).StatusCode);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var attemptId = Guid.Parse(gradeFields["DenemeId"]);
                        var history = await db.DersDenemeSurumleri.Where(x => x.DenemeId == attemptId).OrderBy(x => x.SurumNo).ToListAsync();
                        Assert.Equal(2, history.Count); Assert.Equal("AA", history[0].Not); Assert.Equal("BA", history[1].Not);
                        Assert.Equal(KayitOnayDurumu.OnayBekliyor, history[0].OnayDurumu); Assert.Equal(KayitOnayDurumu.Onaylandi, history[1].OnayDurumu);
                        Assert.False(await db.DersDenemeleri.AnyAsync(x => x.DersSecimKalemiId == removedItem));
                        var reader = scope.ServiceProvider.GetRequiredService<DersListeOkumaServisi>();
                        var overview = await reader.OkuAsync(student, false, 2025, 1, default);
                        var progress = Assert.Single(overview!.Listeler).Ilerleme!;
                        Assert.Equal(1, progress.TamamlananSayisi); Assert.Equal(1, progress.KalanSayisi);
                        Assert.Equal(5m, progress.TamamlananAkts); Assert.Equal(3m, progress.TamamlananKredi);
                        Assert.DoesNotContain(progress.Dersler, x => x.DersId != course1 && x.DersId != course2);
                        var html = await (await pupil.GetAsync("/Panel/OnayTakip")).Content.ReadAsStringAsync();
                        Assert.Contains("Bu dönem için gönderilmiş ders listesi bulunmuyor.", WebUtility.HtmlDecode(html));
                        Assert.DoesNotContain("name=\"yil\"", html);
                        var currentOverview = await reader.OkuAsync(student, false, 2026, 1, default);
                        Assert.Empty(currentOverview!.Listeler);
                        var coordinatorOverview = await reader.OkuAsync(coordinator, false, 2026, 1, default);
                        var notSubmitted = Assert.Single(coordinatorOverview!.Listeler);
                        Assert.Null(notSubmitted.ListeId);
                        Assert.True(notSubmitted.Duzenlenebilir); // Kapalı dönemde boş liste için mazeretli koordinatör kaydı.
                    }
                    using var download = await coord.GetAsync($"/kisisel-belgeler/{firstDocument.Id}/indir"); Assert.Equal(HttpStatusCode.OK, download.StatusCode);
                    Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
                    Assert.Equal(BelgeDenetimTestVerisi.Pdf("ilk"), await download.Content.ReadAsByteArrayAsync());
                    using var inlinePreview = await coord.GetAsync($"/kisisel-belgeler/{firstDocument.Id}/goruntule"); Assert.Equal(HttpStatusCode.OK, inlinePreview.StatusCode);
                    Assert.Equal("nosniff", Assert.Single(inlinePreview.Headers.GetValues("X-Content-Type-Options")));
                    Assert.Equal("sandbox; default-src 'none'", Assert.Single(inlinePreview.Headers.GetValues("Content-Security-Policy")));
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        Assert.Equal(BelgeOnayDurumu.Reddedildi, (await db.Belgeler.SingleAsync(x => x.Id == firstDocument.Id)).OnayDurumu);
                        Assert.Equal(BelgeOnayDurumu.Onaylandi, (await db.Belgeler.SingleAsync(x => x.Id == secondDocument.Id)).OnayDurumu);
                        Assert.True((await db.KisiselBelgeSerileri.SingleAsync(x => x.Id == secondDocument.KisiselBelgeSerisiId)).OgrenciKilidi);
                    }
                    // Liste yaşam döngüsü — aynı HTTP sözleşmesinde ret/yeniden gönderim, kalıcı kilit ve gerekçeli düzeltme.
                    Guid currentPeriodId; string templateVersion;
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        currentPeriodId = (await db.Donemler.SingleAsync(x => x.IslemDonemiMi)).Id;
                        templateVersion = Convert.ToBase64String((await db.DersSablonlari.SingleAsync(x => x.Id == template)).RowVersion);
                    }
                    var listFields = new Dictionary<string, string> { ["ProgramId"] = program.ToString(), ["DonemId"] = currentPeriodId.ToString(),
                        ["SablonSurum"] = templateVersion, ["Dersler[0]"] = course1.ToString(), ["Yil"] = "2026", ["Yariyil"] = "1" };
                    const string coursePage = "/Panel/DersKaydi?yil=2026&yariyil=1";
                    Assert.Equal(HttpStatusCode.BadRequest, (await pupil.PostAsync("/Ders/Gonder", new FormUrlEncodedContent(listFields))).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        db.DersKayitKapilari.Add(new() { DonemId = currentPeriodId, AcikMi = true }); await db.SaveChangesAsync();
                    }
                    var inventedCourse = new Dictionary<string, string>(listFields) { ["Dersler[0]"] = Guid.NewGuid().ToString() };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(pupil, "/Ders/Gonder", inventedCourse, coursePage)).StatusCode);
                    async Task ExpectRedirect(HttpClient client, string path, Dictionary<string, string> values, string source)
                    {
                        using var response = await Post(client, path, values, source);
                        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                        if (path == "/OgrenciKayit/Ekle") Assert.Equal("/OgrenciKayit/Ekle", response.Headers.Location!.OriginalString);
                        else Assert.StartsWith("/Panel/", response.Headers.Location!.OriginalString);
                    }
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiGonder", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode));
                    await ExpectRedirect(pupil, "/Ders/Gonder", listFields, coursePage);
                    async Task<DersSecimi> CurrentList()
                    {
                        using var scope = factory.Services.CreateScope();
                        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().DersSecimleri.AsNoTracking()
                            .SingleAsync(x => x.ProgramId == program && x.DonemId == currentPeriodId);
                    }
                    var submitted = await CurrentList(); Assert.Equal(DersSecimiDurumu.OnayBekliyor, submitted.Durum); Assert.False(submitted.OgrenciKilidi);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode);
                    var currentPendingReplay = new Dictionary<string, string>(listFields) { ["ListeSurum"] = Convert.ToBase64String(submitted.RowVersion), ["Dersler[1]"] = course2.ToString() };
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(pupil, "/Ders/Gonder", currentPendingReplay, coursePage)).StatusCode);
                    Assert.Equal(submitted.RowVersion, (await CurrentList()).RowVersion);
                    using (var stateResponse = await pupil.GetAsync("/Panel/OgrenciDurumu"))
                    {
                        Assert.Equal(HttpStatusCode.OK, stateResponse.StatusCode);
                        using var stateJson = JsonDocument.Parse(await stateResponse.Content.ReadAsStringAsync());
                        Assert.Contains(stateJson.RootElement.GetProperty("listeler").EnumerateArray(), x => x.GetProperty("id").GetGuid() == submitted.Id);
                    }
                    Assert.Equal(HttpStatusCode.Redirect, (await principal.GetAsync("/Panel/OgrenciDurumu")).StatusCode);
                    var listDecision = new Dictionary<string, string> { ["ListeId"] = submitted.Id.ToString(), ["ListeSurum"] = Convert.ToBase64String(submitted.RowVersion),
                        ["Karar"] = "3", ["Yil"] = "2026", ["Yariyil"] = "1" };
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Ders/Karar", listDecision, detail)).StatusCode);
                    listDecision["Gerekce"] = "Sentetik eksik ders seçimi";
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiReddet", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Ders/Karar", listDecision, detail)).StatusCode));
                    await ExpectRedirect(coord, "/Ders/Karar", listDecision, detail);
                    var rejected = await CurrentList(); Assert.False(rejected.OgrenciKilidi);
                    listFields["ListeSurum"] = Convert.ToBase64String(rejected.RowVersion); listFields["Dersler[1]"] = course2.ToString();
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiYenidenGonder", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode));
                    await ExpectRedirect(pupil, "/Ders/Gonder", listFields, coursePage);
                    var resubmitted = await CurrentList(); Assert.Equal(DersSecimiDurumu.OnayBekliyor, resubmitted.Durum);
                    listDecision["ListeSurum"] = Convert.ToBase64String(resubmitted.RowVersion); listDecision["Karar"] = "2"; listDecision.Remove("Gerekce");
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/Ders/Karar", listDecision, detail)).StatusCode);
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiOnayla", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Ders/Onayla", listDecision, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/Ders/Onayla", new FormUrlEncodedContent(new Dictionary<string,string>(listDecision) { ["__RequestVerificationToken"] = "gecersiz" }))).StatusCode);
                    await ExpectRedirect(coord, "/Ders/Onayla", listDecision, detail);
                    var approved = await CurrentList(); Assert.True(approved.OgrenciKilidi);
                    listFields["ListeSurum"] = Convert.ToBase64String(approved.RowVersion);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode);
                    var correction = new Dictionary<string, string>(listFields) { ["ListeId"] = approved.Id.ToString(), ["Dersler[0]"] = course2.ToString() };
                    correction.Remove("Dersler[1]");
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Ders/Duzelt", correction, detail)).StatusCode);
                    correction["Gerekce"] = "Sentetik kişisel listeden bir ders gerekçeli çıkarıldı";
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Ders/Duzelt", correction, detail)).StatusCode);
                    listDecision["ListeSurum"] = Convert.ToBase64String(approved.RowVersion); listDecision["Karar"] = "3"; listDecision["Gerekce"] = "Sentetik kilitli liste düzeltme öncesi karar";
                    await ExpectRedirect(coord, "/Ders/Karar", listDecision, detail);
                    var unlockedForEdit = await CurrentList(); Assert.True(unlockedForEdit.OgrenciKilidi); Assert.Equal(DersSecimiDurumu.Reddedildi, unlockedForEdit.Durum);
                    correction["ListeSurum"] = Convert.ToBase64String(unlockedForEdit.RowVersion);
                    correction.Remove("Gerekce");
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Ders/Duzelt", correction, detail)).StatusCode);
                    correction["Gerekce"] = "Sentetik kişisel listeden bir ders gerekçeli çıkarıldı";
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiDuzelt", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Ders/Duzelt", correction, detail)).StatusCode));
                    await ExpectRedirect(coord, "/Ders/Duzelt", correction, detail);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/Ders/Duzelt", correction, detail)).StatusCode);
                    var corrected = await CurrentList(); Assert.True(corrected.OgrenciKilidi); Assert.Equal(DersSecimiDurumu.OnayBekliyor, corrected.Durum);
                    listFields["ListeSurum"] = Convert.ToBase64String(corrected.RowVersion);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(pupil, "/Ders/Gonder", listFields, coursePage)).StatusCode);
                    listDecision["ListeSurum"] = Convert.ToBase64String(corrected.RowVersion); listDecision["Karar"] = "2"; listDecision.Remove("Gerekce");
                    await ExpectRedirect(coord, "/Ders/Karar", listDecision, detail);
                    listDecision["ListeSurum"] = Convert.ToBase64String((await CurrentList()).RowVersion); listDecision["Karar"] = "4";
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Ders/Karar", listDecision, detail)).StatusCode);
                    listDecision["Gerekce"] = "Sentetik liste iptali";
                    await GeriAlmaKontrolu(factory.Services, failure, "DersListesiIptal", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Ders/Karar", listDecision, detail)).StatusCode));
                    await ExpectRedirect(coord, "/Ders/Karar", listDecision, detail);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var versions = await db.DersListeSurumleri.Where(x => x.ListeId == submitted.Id).OrderBy(x => x.SurumNo).ToListAsync();
                        Assert.Equal(new[] { DersSecimiDurumu.OnayBekliyor, DersSecimiDurumu.Reddedildi, DersSecimiDurumu.OnayBekliyor,
                            DersSecimiDurumu.Onaylandi, DersSecimiDurumu.Reddedildi, DersSecimiDurumu.OnayBekliyor, DersSecimiDurumu.Onaylandi, DersSecimiDurumu.IptalEdildi }, versions.Select(x => x.Durum));
                        Assert.Equal(8, await db.DegisiklikGecmisi.CountAsync(x => x.VarlikTuru == nameof(DersSecimi) && x.VarlikAnahtari == submitted.Id.ToString()));
                        var copies = await db.DersSecimKalemleri.Where(x => x.ListeId == submitted.Id).ToListAsync(); Assert.Equal(2, copies.Count);
                        Assert.NotNull(copies.Single(x => x.DersId == course1).IptalAni); Assert.Null(copies.Single(x => x.DersId == course2).IptalAni);
                        Assert.All(versions, x => Assert.NotEmpty(x.KopyaJson));
                        var progress = Assert.Single((await scope.ServiceProvider.GetRequiredService<DersListeOkumaServisi>().OkuAsync(student, false, 2026, 1, default))!.Listeler).Ilerleme!;
                        Assert.Equal(5m, progress.TamamlananAkts); // Bu listedeki iptal, başka dönemin onaylı başarısını değiştirmez.
                    }
                    // Katalog değişse de geçmiş liste/not/sürüm kopyaları ve tamamlanan kredi aynı kalır.
                    string snapshotsBefore, gradesBefore;
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        snapshotsBefore = JsonSerializer.Serialize(await db.DersSecimKalemleri.AsNoTracking().OrderBy(x => x.Id).ToListAsync());
                        gradesBefore = JsonSerializer.Serialize(await db.DersDenemeSurumleri.AsNoTracking().OrderBy(x => x.Id).ToListAsync());
                        templateVersion = Convert.ToBase64String((await db.DersSablonlari.SingleAsync(x => x.Id == template)).RowVersion);
                    }
                    var catalogFields = new Dictionary<string, string> { ["SablonId"] = template.ToString(), ["Surum"] = templateVersion,
                        ["Dersler[0].DersId"] = course1.ToString(), ["Dersler[0].Kod"] = "3310081", ["Dersler[0].Ad"] = "Sentetik güncel katalog dersi",
                        ["Dersler[0].Kredi"] = "6", ["Dersler[0].Akts"] = "9", ["Dersler[0].MufredatYariyili"] = "3", ["Dersler[0].Tur"] = "3",
                        ["Dersler[1].DersId"] = course2.ToString(), ["Dersler[1].Cikar"] = "true",
                        ["Dersler[2].Kod"] = "3310099", ["Dersler[2].Ad"] = "Sentetik yeni katalog dersi", ["Dersler[2].Kredi"] = "2", ["Dersler[2].Akts"] = "4",
                        ["Dersler[2].MufredatYariyili"] = "4", ["Dersler[2].Tur"] = "3" };
                    Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/Sablon/Kaydet", new FormUrlEncodedContent(catalogFields))).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/Sablon/Kaydet", catalogFields, coursePage)).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/Sablon/Kaydet", catalogFields, detail)).StatusCode);
                    var truncatedCatalog = catalogFields.Where(x => !x.Key.StartsWith("Dersler[1]", StringComparison.Ordinal)).ToDictionary(x => x.Key, x => x.Value);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/Sablon/Kaydet", truncatedCatalog, detail)).StatusCode);
                    await GeriAlmaKontrolu(factory.Services, failure, "SablonDuzenle", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Sablon/Kaydet", catalogFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/Sablon/Kaydet", catalogFields, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/Sablon/Kaydet", catalogFields, detail)).StatusCode);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var catalogRows = await db.SablonDersleri.AsNoTracking().Where(x => x.SablonId == template).ToListAsync();
                        Assert.Equal(3, catalogRows.Count); Assert.False(catalogRows.Single(x => x.DersId == course2).EtkinMi);
                        var changed = catalogRows.Single(x => x.DersId == course1); Assert.Equal(9m, changed.Akts); Assert.Equal(6m, changed.Kredi);
                        Assert.Contains(catalogRows, x => x.Kod == "3310099" && x.EtkinMi);
                        Assert.Equal(snapshotsBefore, JsonSerializer.Serialize(await db.DersSecimKalemleri.AsNoTracking().OrderBy(x => x.Id).ToListAsync()));
                        Assert.Equal(gradesBefore, JsonSerializer.Serialize(await db.DersDenemeSurumleri.AsNoTracking().OrderBy(x => x.Id).ToListAsync()));
                        var reader = scope.ServiceProvider.GetRequiredService<DersListeOkumaServisi>();
                        var panel = Assert.Single((await reader.OkuAsync(student, true, 2026, 1, default))!.Listeler);
                        Assert.Equal(5m, panel.Ilerleme!.TamamlananAkts); Assert.Equal(3m, panel.Ilerleme.TamamlananKredi);
                        Assert.DoesNotContain(panel.Secenekler, x => x.DersId == course2);
                        Assert.Contains(panel.Secenekler, x => x.Kod == "3310099");
                        var audit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == template.ToString() && x.Islem == "SablonDuzenle");
                        Assert.Contains("3310082", audit.OncekiDeger!); Assert.Contains("3310099", audit.YeniDeger!);
                    }
                    // GANO düzeltmesi — ilk kayıt kaynaklıdır; sonraki sayı/kaynak değişikliği gerekçeli, sonuçlar append-only.
                    var ganoFields = new Dictionary<string, string> { ["ProgramId"] = program.ToString(), ["Donem"] = "2026 Güz",
                        ["AnaDalGano"] = "3,10", ["AnaDalKaynak"] = "Sentetik transkript" };
                    await GeriAlmaKontrolu(factory.Services, failure, "GanoEkle", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    Guid ganoRecordId; int originalResults;
                    async Task RefreshGanoVersion()
                    {
                        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var row = await db.GanoKontrolKayitlari.AsNoTracking().SingleAsync(x => x.ProgramId == program && x.DonemId == currentPeriodId && x.Kapsam == GanoKapsami.AnaDal);
                        ganoFields["AnaDalSurum"] = Convert.ToBase64String(row.RowVersion);
                    }
                    await RefreshGanoVersion();
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        ganoRecordId = (await db.GanoKontrolKayitlari.SingleAsync(x => x.ProgramId == program)).Id;
                        originalResults = await db.GanoKontrolSonuclari.CountAsync(x => x.GanoKaydiId == ganoRecordId); Assert.True(originalResults > 0);
                    }
                    ganoFields["AnaDalKaynak"] = "Sentetik öğrenci işleri";
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    ganoFields["Gerekce"] = "  Sentetik kaynak adı doğrulandı  ";
                    await GeriAlmaKontrolu(factory.Services, failure, "GanoDuzenle", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    await RefreshGanoVersion();
                    using (var scope = factory.Services.CreateScope())
                        Assert.Equal(originalResults, await scope.ServiceProvider.GetRequiredService<AppDbContext>().GanoKontrolSonuclari.CountAsync(x => x.GanoKaydiId == ganoRecordId));
                    ganoFields["AnaDalGano"] = "3,20"; ganoFields.Remove("Gerekce");
                    Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    ganoFields["Gerekce"] = "Sentetik sayısal düzeltme dayanağı";
                    await GeriAlmaKontrolu(factory.Services, failure, "GanoDuzenle", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/Gano/Kaydet", ganoFields, detail)).StatusCode);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var corrections = await db.DegisiklikGecmisi.Where(x => x.VarlikAnahtari == ganoRecordId.ToString() && x.Islem == "GanoDuzenle").OrderBy(x => x.IslemAni).ToListAsync();
                        Assert.Equal(2, corrections.Count);
                        using var sourceAudit = JsonDocument.Parse(corrections[0].YeniDeger!); using var numberAudit = JsonDocument.Parse(corrections[1].YeniDeger!);
                        Assert.Equal("Sentetik kaynak adı doğrulandı", sourceAudit.RootElement.GetProperty("Gerekce").GetString());
                        Assert.Equal("Sentetik sayısal düzeltme dayanağı", numberAudit.RootElement.GetProperty("Gerekce").GetString());
                        using var oldNumber = JsonDocument.Parse(corrections[1].OncekiDeger!);
                        Assert.Equal(3.10m, oldNumber.RootElement.GetProperty("Gano").GetDecimal()); Assert.Equal(3.20m, numberAudit.RootElement.GetProperty("Gano").GetDecimal());
                        Assert.Contains(await db.GanoKontrolSonuclari.Where(x => x.GanoKaydiId == ganoRecordId).ToListAsync(), x => x.GanoKopyasi == 3.10m && x.KaynakKopyasi == "Sentetik transkript");
                        Assert.Contains(await db.GanoKontrolSonuclari.Where(x => x.GanoKaydiId == ganoRecordId).ToListAsync(), x => x.GanoKopyasi == 3.20m && x.KaynakKopyasi == "Sentetik öğrenci işleri");
                    }
                    // Hesap oluşturma audit'i — güvenli gerçek alanlar ve audit hatasında Identity/program tam rollback.
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        templateVersion = Convert.ToBase64String((await db.DersSablonlari.SingleAsync(x => x.Id == template)).RowVersion);
                    }
                    var nameFields = new Dictionary<string, string> { ["SablonId"] = template.ToString(),
                        ["Surum"] = templateVersion, ["MufredatAdi"] = "Sentetik kabul müfredatı" };
                    await GeriAlmaKontrolu(factory.Services, failure, "MufredatAdiGuncelle", async () =>
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/Sablon/AdDegistir", nameFields, detail)).StatusCode));
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/Sablon/AdDegistir", nameFields, detail)).StatusCode);
                    // Güncel otomatik atama için bağımsız fixture müfredatı ve etkin kaynak bölüm.
                    using (var registrationScope = factory.Services.CreateScope())
                    {
                        var registrationDb = registrationScope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var version = new Mufredat { Id = Guid.NewGuid(), Ad = "Kabul müfredatı", BaslangicYili = 2020,
                            OlusturanKullaniciId = coordinator, OlusturmaAni = DateTimeOffset.UtcNow };
                        registrationDb.Mufredatlar.Add(version);
                        if (!await registrationDb.KaynakAnaDallar.AnyAsync(x => x.Tur == OgrenciProgramTuru.YanDal && x.Ad == "Matematik"))
                            registrationDb.KaynakAnaDallar.Add(new() { Id = Guid.NewGuid(), Tur = OgrenciProgramTuru.YanDal, Ad = "Matematik" });
                        var assigned = await registrationDb.DersSablonlari.SingleAsync(x => x.Id == template);
                        assigned.MufredatId = version.Id; assigned.EtkinMi = true;
                        await registrationDb.SaveChangesAsync();
                    }
                    var registration = new Dictionary<string, string> { ["OgrenciNo"] = "000000097", ["Ad"] = "SentetikYeni", ["Soyad"] = "Kayıt",
                        ["KurumsalEposta"] = "sentetik.yeni@selcuk.edu.tr", ["KaynakAnaDal"] = "Matematik", ["Tur"] = "2", ["MufredatSablonId"] = template.ToString(),
                        ["BaslangicTarihi"] = "2025-09-01", ["KabulAkademikYilBaslangici"] = "2025", ["KabulYariyili"] = "1" };
                    registration["ProtokolSurumu"] = "kisisel";
                    registration["ProtokolDayanagi"] = "Örnek ders planı";
                    registration["KisiselPlan.BelgeAdi"] = "Örnek ders planı";
                    registration["KisiselPlan.BelgeSurumu"] = "1";
                    registration["KisiselPlan.ToplamAkts"] = "4";
                    registration["KisiselPlan.ZorunluDersler"] = "9999001 | Örnek ders | 4";
                    await ExpectRedirect(coord, "/OgrenciKayit/Ekle", registration, detail);
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/PersonelHesap/Hazirla", new() { ["Ad"] = "SentetikPersonel", ["Soyad"] = "Hazırlık",
                        ["KullaniciAdi"] = "sentetik.hazirlik", ["KurumsalEposta"] = "sentetik.personel@selcuk.edu.tr", ["Rol"] = UygulamaRolleri.BolumBaskani }, detail)).StatusCode);
                    httpIlkDavetEtkin = true;
                    try
                    {
                        var inviteFields = new Dictionary<string, string> { ["ogrenciNo"] = "000000097" };
                        Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/OgrenciKayit/DavetGonder", new FormUrlEncodedContent(inviteFields))).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/OgrenciKayit/DavetGonder", new(inviteFields), coursePage)).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/OgrenciKayit/DavetGonder", new(inviteFields), detail)).StatusCode);
                        failure.IlkDavetAuditHatasi = true;
                        try { await ExpectRedirect(coord, "/OgrenciKayit/DavetGonder", new(inviteFields), detail); }
                        finally { failure.IlkDavetAuditHatasi = false; }
                        Assert.Equal(0, httpIlkDavetMail.CagriSayisi);
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            Assert.False(await db.DegisiklikGecmisi.AnyAsync(x => x.Islem == "IlkDavetTalebi"));
                            Assert.False(await db.UserTokens.AnyAsync(x => x.Name == "AktifIlkDavetId"));
                        }
                        await ExpectRedirect(coord, "/OgrenciKayit/DavetGonder", new(inviteFields), detail);
                        Assert.Equal(1, httpIlkDavetMail.CagriSayisi);
                        var acceptedLink = new Uri(Regex.Match(httpIlkDavetMail.Ileti!.Govde, @"https://\S+").Value);
                        var acceptedQuery = QueryHelpers.ParseQuery(acceptedLink.Query);
                        httpIlkDavetMail.Sonuc = EpostaGonderimSonucu.DevreDisi;
                        try { await ExpectRedirect(coord, "/OgrenciKayit/DavetGonder", new(inviteFields), detail); }
                        finally { httpIlkDavetMail.Sonuc = EpostaGonderimSonucu.SmtpSunucusuKabulEtti; }
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            var audits = await db.DegisiklikGecmisi.AsNoTracking().Where(x => x.Islem == "IlkDavetTalebi").OrderBy(x => x.IslemAni).ToListAsync();
                            Assert.Equal(2, audits.Count); Assert.All(audits, x => Assert.Equal(coordinator, x.YapanKullaniciId));
                            using var before = JsonDocument.Parse(audits[0].OncekiDeger!);
                            Assert.False(before.RootElement.GetProperty("OncekiDavetVardi").GetBoolean());
                            using var after = JsonDocument.Parse(audits[1].OncekiDeger!);
                            Assert.True(after.RootElement.GetProperty("OncekiDavetVardi").GetBoolean());
                            var targetId = Guid.Parse(acceptedQuery["UserId"]!);
                            Assert.All(audits, x => Assert.Equal(targetId.ToString(), x.VarlikAnahtari));
                            Assert.Equal(acceptedQuery["DavetId"].ToString(), (await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == targetId && x.Name == "AktifIlkDavetId")).Value);
                            Assert.True(await scope.ServiceProvider.GetRequiredService<IlkDavetServisi>().GecerliMiAsync(targetId, acceptedQuery["DavetId"], acceptedQuery["Token"]));
                            foreach (var audit in audits)
                                foreach (var secret in new[] { "Token", "PasswordHash", "SecurityStamp", "https://", acceptedQuery["DavetId"].ToString(), acceptedQuery["Token"].ToString() })
                                    Assert.DoesNotContain(secret, audit.OncekiDeger! + audit.YeniDeger!);
                        }
                    }
                    finally { httpIlkDavetEtkin = false; }
                    var failedRegistration = new Dictionary<string, string>(registration) { ["OgrenciNo"] = "000000098", ["KurumsalEposta"] = "sentetik.geri@selcuk.edu.tr" };
                    failure.HesapOlusturmaAuditHatasi = true;
                    try { Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/OgrenciKayit/Ekle", failedRegistration, detail)).StatusCode); }
                    finally { failure.HesapOlusturmaAuditHatasi = false; }
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var createdStudent = await db.Users.AsNoTracking().SingleAsync(x => x.OgrenciNo == "000000097");
                        var createdProgram = await db.OgrenciProgramlari.AsNoTracking().SingleAsync(x => x.OgrenciId == createdStudent.Id);
                        var createdAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.Islem == "OgrenciKaydi" && x.VarlikAnahtari == createdProgram.Id.ToString());
                        using var createdJson = JsonDocument.Parse(createdAudit.YeniDeger!);
                        Assert.Equal("SentetikYeni", createdJson.RootElement.GetProperty("Kullanici").GetProperty("Ad").GetString());
                        Assert.Equal("000000097", createdJson.RootElement.GetProperty("Kullanici").GetProperty("OgrenciNo").GetString());
                        Assert.Equal("000000097@ogr.selcuk.edu.tr", createdJson.RootElement.GetProperty("Kullanici").GetProperty("Email").GetString());
                        Assert.Equal(coordinator, createdAudit.YapanKullaniciId);
                        var staff = await db.Users.AsNoTracking().SingleAsync(x => x.UserName == "sentetik.hazirlik");
                        var staffAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.Islem == "HesapHazirla" && x.VarlikAnahtari == staff.Id.ToString());
                        using var staffJson = JsonDocument.Parse(staffAudit.YeniDeger!);
                        Assert.Equal("SentetikPersonel", staffJson.RootElement.GetProperty("Ad").GetString());
                        Assert.Equal("sentetik.personel@selcuk.edu.tr", staffJson.RootElement.GetProperty("Email").GetString());
                        Assert.False(staff.AktifMi); Assert.Null(staff.PasswordHash); Assert.False(await db.UserRoles.AnyAsync(x => x.UserId == staff.Id));
                        foreach (var value in new[] { createdAudit.YeniDeger!, staffAudit.YeniDeger! })
                            foreach (var secret in new[] { "PasswordHash", "SecurityStamp", "Token", "Parola" }) Assert.DoesNotContain(secret, value);
                        Assert.False(await db.Users.AnyAsync(x => x.OgrenciNo == "000000098" || x.Email == "sentetik.geri@selcuk.edu.tr"));
                        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "OgrenciKaydi"));
                        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                        var mail = new BellekEpostaGonderici();
                        var mailOptions = Options.Create(new EpostaGonderimOptions { Etkin = true, UygulamaAdresi = "https://example.invalid" });
                        var staffMail = new BellekEpostaGonderici();
                        var staffInvitations = new PersonelErisimServisi(db, userManager, scope.ServiceProvider.GetRequiredService<HesapErisimi>(),
                            staffMail, mailOptions, TimeProvider.System, NullLogger<PersonelErisimServisi>.Instance);
                        Assert.Equal(PersonelHesapSonucu.IzinYok, await staffInvitations.DavetEtAsync(student, staff.Id));
                        Assert.Equal(0, staffMail.CagriSayisi);
                        // Audit hatası mail göndermeden geri döner; dış commit yarım davet bırakmaz.
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            failure.PersonelDavetAuditHatasi = true;
                            try { Assert.Equal(PersonelHesapSonucu.Basarisiz, await staffInvitations.DavetEtAsync(coordinator, staff.Id)); }
                            finally { failure.PersonelDavetAuditHatasi = false; }
                            await external.CommitAsync();
                        }
                        Assert.Equal(0, staffMail.CagriSayisi);
                        Assert.False(await db.UserTokens.AnyAsync(x => x.UserId == staff.Id && x.Name == "AktifPersonelParolaId"));
                        Assert.False(await db.DegisiklikGecmisi.AnyAsync(x => x.Islem == "PersonelDavetTalebi"));
                        Assert.Equal(PersonelHesapSonucu.Gonderildi, await staffInvitations.DavetEtAsync(coordinator, staff.Id));
                        var staffRequest = await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == staff.Id && x.Name == "AktifPersonelParolaId");
                        var invitationAudit = await db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.Islem == "PersonelDavetTalebi");
                        Assert.Equal(coordinator, invitationAudit.YapanKullaniciId); Assert.Equal(staff.Id.ToString(), invitationAudit.VarlikAnahtari);
                        Assert.True(invitationAudit.IslemAni > DateTimeOffset.UtcNow.AddMinutes(-5));
                        using (var oldRequest = JsonDocument.Parse(invitationAudit.OncekiDeger!)) Assert.False(oldRequest.RootElement.GetProperty("BekleyenDavet").GetBoolean());
                        using (var newRequest = JsonDocument.Parse(invitationAudit.YeniDeger!)) Assert.True(newRequest.RootElement.GetProperty("BekleyenDavet").GetBoolean());
                        Assert.DoesNotContain(staffRequest.Value!, invitationAudit.OncekiDeger! + invitationAudit.YeniDeger!);
                        foreach (var secret in new[] { "Token", "PasswordHash", "SecurityStamp", "https://", staff.Email! })
                            Assert.DoesNotContain(secret, invitationAudit.OncekiDeger! + invitationAudit.YeniDeger!);
                        staffMail.Sonuc = EpostaGonderimSonucu.DevreDisi;
                        Assert.Equal(PersonelHesapSonucu.DevreDisi, await staffInvitations.DavetEtAsync(coordinator, staff.Id));
                        Assert.Equal(staffRequest.Value, (await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == staff.Id && x.Name == "AktifPersonelParolaId")).Value);
                        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "PersonelDavetTalebi"));
                        var invitations = new IlkDavetServisi(userManager, db, scope.ServiceProvider.GetRequiredService<HesapErisimi>(), mail, mailOptions, NullLogger<IlkDavetServisi>.Instance);
                        var inviteCount = await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "IlkDavetTalebi");
                        var oldInvitation = (await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == createdStudent.Id && x.Name == "AktifIlkDavetId")).Value;
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            failure.IlkDavetAuditHatasi = true;
                            try { Assert.Equal(IlkDavetSonucu.Basarisiz, await invitations.GonderAsync(coordinator, "000000097")); }
                            finally { failure.IlkDavetAuditHatasi = false; }
                            await external.CommitAsync();
                        }
                        Assert.Equal(0, mail.CagriSayisi);
                        Assert.Equal(oldInvitation, (await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == createdStudent.Id && x.Name == "AktifIlkDavetId")).Value);
                        Assert.Equal(inviteCount, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "IlkDavetTalebi"));
                        // Sağlam audit olsa da caller transaction commit'i belirsizken mail gönderilmez.
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            Assert.Equal(IlkDavetSonucu.Basarisiz, await invitations.GonderAsync(coordinator, "000000097"));
                            await external.CommitAsync();
                        }
                        Assert.Equal(0, mail.CagriSayisi);
                        Assert.Equal(oldInvitation, (await db.UserTokens.AsNoTracking().SingleAsync(x => x.UserId == createdStudent.Id && x.Name == "AktifIlkDavetId")).Value);
                        Assert.Equal(inviteCount, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "IlkDavetTalebi"));
                        Assert.Equal(IlkDavetSonucu.Gonderildi, await invitations.GonderAsync(coordinator, "000000097"));
                        var previousInvitation = QueryHelpers.ParseQuery(new Uri(Regex.Match(mail.Ileti!.Govde, @"https://\S+").Value).Query);
                        Assert.Equal(IlkDavetSonucu.Gonderildi, await invitations.GonderAsync(coordinator, "000000097"));
                        var invitationUrl = Regex.Match(mail.Ileti!.Govde, @"https://\S+").Value;
                        var invitationQuery = QueryHelpers.ParseQuery(new Uri(invitationUrl).Query);
                        var firstPassword = Guid.NewGuid().ToString("N")[..16] + "cC3!";
                        var initialPassword = new IlkSifreModel { UserId = createdStudent.Id, DavetId = invitationQuery["DavetId"]!, Token = invitationQuery["Token"]!,
                            YeniParola = firstPassword, YeniParolaTekrar = firstPassword };
                        Assert.Equal(createdStudent.Email, mail.Ileti.Alici); Assert.Contains("24 saat", mail.Ileti.Govde);
                        Assert.False(await invitations.GecerliMiAsync(createdStudent.Id, previousInvitation["DavetId"], previousInvitation["Token"]));
                        Assert.False(await invitations.GecerliMiAsync(createdStudent.Id, initialPassword.DavetId, previousInvitation["Token"]));
                        Assert.False(await invitations.GecerliMiAsync(Guid.NewGuid(), initialPassword.DavetId, initialPassword.Token));
                        Assert.False(await invitations.GecerliMiAsync(createdStudent.Id, initialPassword.DavetId, "bozuk!"));
                        await IlkDavetGecerlilikSinirlari(scope.ServiceProvider, invitations, initialPassword, createdProgram.Id);
                        var disabledInvitations = new IlkDavetServisi(userManager, db, scope.ServiceProvider.GetRequiredService<HesapErisimi>(), mail,
                            Options.Create(new EpostaGonderimOptions { Etkin = false }), NullLogger<IlkDavetServisi>.Instance);
                        var sentCount = mail.CagriSayisi;
                        Assert.Equal(IlkDavetSonucu.DevreDisi, await disabledInvitations.GonderAsync(coordinator, "000000097"));
                        Assert.Equal(IlkDavetSonucu.IzinYok, await invitations.GonderAsync(createdStudent.Id, "000000097"));
                        Assert.Equal(sentCount, mail.CagriSayisi);
                        mail.Firlat = true;
                        try
                        {
                            Assert.Equal(IlkDavetSonucu.Basarisiz, await invitations.GonderAsync(coordinator, "000000097"));
                            Assert.True(await invitations.GecerliMiAsync(createdStudent.Id, initialPassword.DavetId, initialPassword.Token));
                            var invitedUser = (await userManager.FindByIdAsync(createdStudent.Id.ToString()))!;
                            Assert.True((await userManager.SetAuthenticationTokenAsync(invitedUser, "CapYandal", "AktifIlkDavetId", Guid.NewGuid().ToString("N"))).Succeeded);
                            Assert.Equal(IlkDavetSonucu.Basarisiz, await invitations.GonderAsync(coordinator, "000000097"));
                            Assert.True(await invitations.GecerliMiAsync(createdStudent.Id, initialPassword.DavetId, initialPassword.Token));
                            Assert.True(await db.OgrenciProgramlari.AnyAsync(x => x.Id == createdProgram.Id));
                        }
                        finally { mail.Firlat = false; }
                        // Audit hatası çağıranın transaction'ını bozmaz; callercommit de yarım parola bırakmaz.
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            failure.ParolaAuditHatasi = true;
                            try { Assert.Equal(SifreSifirlamaSonucu.BaglantiGecersiz, await invitations.OlusturAsync(initialPassword)); }
                            finally { failure.ParolaAuditHatasi = false; }
                            await external.CommitAsync();
                        }
                        var initialUser = await userManager.FindByIdAsync(createdStudent.Id.ToString()); await db.Entry(initialUser!).ReloadAsync();
                        Assert.False(await userManager.HasPasswordAsync(initialUser!)); Assert.False(initialUser!.EmailConfirmed);
                        Assert.True(await invitations.GecerliMiAsync(createdStudent.Id, initialPassword.DavetId, initialPassword.Token));
                        using var initialClient = Client();
                        var initialPath = new Uri(invitationUrl).PathAndQuery;
                        var initialFields = new Dictionary<string, string> { ["UserId"] = initialPassword.UserId.ToString(), ["DavetId"] = initialPassword.DavetId,
                            ["Token"] = initialPassword.Token, ["YeniParola"] = firstPassword, ["YeniParolaTekrar"] = firstPassword };
                        using (var initialPage = await initialClient.GetAsync(initialPath)) Assert.Contains("Şifremi oluştur", await initialPage.Content.ReadAsStringAsync());
                        Assert.Equal(HttpStatusCode.BadRequest, (await initialClient.PostAsync(initialPath, new FormUrlEncodedContent(initialFields))).StatusCode);
                        using (var weakPassword = await Post(initialClient, initialPath, new(initialFields) { ["YeniParola"] = "abcdefghijk", ["YeniParolaTekrar"] = "abcdefghijk" }, initialPath))
                        {
                            Assert.Equal(HttpStatusCode.OK, weakPassword.StatusCode);
                            Assert.Contains("Şifre koşulları sağlanmadı", WebUtility.HtmlDecode(await weakPassword.Content.ReadAsStringAsync()));
                        }
                        using (var acceptedPassword = await Post(initialClient, initialPath, initialFields, initialPath))
                        {
                            Assert.Equal(HttpStatusCode.Redirect, acceptedPassword.StatusCode); Assert.Equal("/Hesap/Giris?yeniParola=true", acceptedPassword.Headers.Location!.ToString());
                            Assert.False(acceptedPassword.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(x => x.StartsWith("__Host-CapYandal=", StringComparison.Ordinal)));
                        }
                        using (var expiredPage = await initialClient.GetAsync(initialPath)) Assert.Contains("Bağlantı geçersiz", await expiredPage.Content.ReadAsStringAsync());
                        Assert.Equal(SifreSifirlamaSonucu.BaglantiGecersiz, await invitations.OlusturAsync(initialPassword));
                        Assert.Equal(IlkDavetSonucu.UygunDegil, await invitations.GonderAsync(coordinator, "000000097"));
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(initialClient, "/Hesap/Giris", new() { ["KullaniciAdi"] = "000000097", ["Parola"] = firstPassword }, "/Hesap/Giris")).StatusCode);
                        var initialAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.Islem == "IlkParolaOlustur" && x.VarlikAnahtari == createdStudent.Id.ToString());
                        Assert.Equal(createdStudent.Id, initialAudit.YapanKullaniciId);
                        var resets = new SifreSifirlamaServisi(userManager, db, mail, mailOptions, NullLogger<SifreSifirlamaServisi>.Instance);
                        await resets.TalepEtAsync("000000097");
                        var resetUrl = Regex.Match(mail.Ileti!.Govde, @"https://\S+").Value;
                        var resetQuery = QueryHelpers.ParseQuery(new Uri(resetUrl).Query);
                        var resetPassword = Guid.NewGuid().ToString("N")[..16] + "dD4!";
                        var resetInput = new SifreSifirlamaModel { UserId = createdStudent.Id, ResetId = resetQuery["ResetId"]!, Token = resetQuery["Token"]!,
                            YeniParola = resetPassword, YeniParolaTekrar = resetPassword };
                        mail.Sonuc = EpostaGonderimSonucu.DevreDisi;
                        try
                        {
                            Assert.True((await userManager.SetAuthenticationTokenAsync(initialUser,"CapYandal","SonKurtarmaTalepAni",
                                DateTimeOffset.UtcNow.AddMinutes(-2).ToString("O",System.Globalization.CultureInfo.InvariantCulture))).Succeeded);
                            await resets.TalepEtAsync("000000097");
                            Assert.True(await resets.BaglantiGecerliMiAsync(createdStudent.Id, resetInput.ResetId, resetInput.Token));
                        }
                        finally { mail.Sonuc = EpostaGonderimSonucu.SmtpSunucusuKabulEtti; }
                        mail.Firlat = true;
                        try
                        {
                            Assert.True((await userManager.SetAuthenticationTokenAsync(initialUser,"CapYandal","SonKurtarmaTalepAni",
                                DateTimeOffset.UtcNow.AddMinutes(-2).ToString("O",System.Globalization.CultureInfo.InvariantCulture))).Succeeded);
                            await resets.TalepEtAsync("000000097");
                            Assert.True(await resets.BaglantiGecerliMiAsync(createdStudent.Id, resetInput.ResetId, resetInput.Token));
                        }
                        finally { mail.Firlat = false; }
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            failure.ParolaAuditHatasi = true;
                            try { Assert.Equal(SifreSifirlamaSonucu.BaglantiGecersiz, await resets.SifirlaAsync(resetInput)); }
                            finally { failure.ParolaAuditHatasi = false; }
                            await external.CommitAsync();
                        }
                        Assert.True(await userManager.CheckPasswordAsync(initialUser, firstPassword));
                        Assert.False(await userManager.CheckPasswordAsync(initialUser, resetPassword));
                        Assert.True(await resets.BaglantiGecerliMiAsync(createdStudent.Id, resetInput.ResetId, resetInput.Token));
                        Assert.Equal(SifreSifirlamaSonucu.Basarili, await resets.SifirlaAsync(resetInput));
                        Assert.Equal(SifreSifirlamaSonucu.BaglantiGecersiz, await resets.SifirlaAsync(resetInput));
                        Assert.True(await userManager.CheckPasswordAsync(initialUser, resetPassword));
                        var resetAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.Islem == "ParolaSifirla" && x.VarlikAnahtari == createdStudent.Id.ToString());
                        Assert.Equal(createdStudent.Id, resetAudit.YapanKullaniciId);
                        foreach (var value in new[] { initialAudit.OncekiDeger!, initialAudit.YeniDeger!, resetAudit.OncekiDeger!, resetAudit.YeniDeger! })
                            foreach (var secret in new[] { firstPassword, resetPassword, initialPassword.Token, resetInput.Token, "PasswordHash", "SecurityStamp", "ResetId", "DavetId" })
                                Assert.DoesNotContain(secret, value);
                    }
                    // Davet ucu — gerçek cookie/CSRF/rol sınırı ve audit hatasında gönderim yokluğu.
                    Guid invitedStaffId;
                    using (var scope = factory.Services.CreateScope())
                        invitedStaffId = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(x => x.UserName == "sentetik.hazirlik")).Id;
                    var staffFields = new Dictionary<string, string> { ["id"] = invitedStaffId.ToString() };
                    httpDavetEtkin = true;
                    try
                    {
                        Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/PersonelHesap/Davet", new FormUrlEncodedContent(staffFields))).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/PersonelHesap/Davet", new(staffFields), coursePage)).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/PersonelHesap/Davet", new(staffFields), detail)).StatusCode);
                        Assert.Equal(HttpStatusCode.NotFound, (await Post(coord, "/PersonelHesap/Davet", new() { ["id"] = Guid.Empty.ToString() }, detail)).StatusCode);
                        failure.PersonelDavetAuditHatasi = true;
                        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/PersonelHesap/Davet", new(staffFields), detail)).StatusCode); }
                        finally { failure.PersonelDavetAuditHatasi = false; }
                        Assert.Equal(0, httpDavetMail.CagriSayisi);
                        Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/PersonelHesap/Davet", staffFields, detail)).StatusCode);
                        Assert.Equal(1, httpDavetMail.CagriSayisi);
                        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var requests = await db.DegisiklikGecmisi.AsNoTracking().Where(x => x.Islem == "PersonelDavetTalebi").OrderBy(x => x.IslemAni).ToListAsync();
                        Assert.Equal(2, requests.Count); Assert.All(requests, x => Assert.Equal(coordinator, x.YapanKullaniciId));
                        using var oldRequest = JsonDocument.Parse(requests[1].OncekiDeger!);
                        Assert.True(oldRequest.RootElement.GetProperty("BekleyenDavet").GetBoolean());
                        var staffUser = await db.Users.AsNoTracking().SingleAsync(x => x.Id == invitedStaffId);
                        Assert.False(staffUser.AktifMi); Assert.Null(staffUser.PasswordHash); Assert.False(await db.UserRoles.AnyAsync(x => x.UserId == invitedStaffId));
                    }
                    finally { httpDavetEtkin = false; }
                    // Personel zinciri — gerçek davet/ilk parola/rol ataması ve audit hatasında yarım hesap yokluğu.
                    httpDavetEtkin = true;
                    try
                    {
                        using var staffClient = Client();
                        var staffLink = new Uri(Regex.Match(httpDavetMail.Ileti!.Govde, @"https://\S+").Value);
                        var staffConfirmation = QueryHelpers.ParseQuery(staffLink.Query).ToDictionary(x => x.Key, x => x.Value.ToString());
                        var permanentPassword = Guid.NewGuid().ToString("N")[..16] + "fF6!";
                        staffConfirmation["YeniParola"] = staffConfirmation["YeniParolaTekrar"] = permanentPassword;
                        var staffGate = new Dictionary<string, string> { ["KullaniciId"] = invitedStaffId.ToString(), ["Rol"] = UygulamaRolleri.BolumBaskani };
                        Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/PersonelHesap/GorevAta", new(staffGate), detail)).StatusCode);
                        Assert.Equal(HttpStatusCode.BadRequest, (await staffClient.PostAsync("/PersonelErisim/Onayla", new FormUrlEncodedContent(staffConfirmation))).StatusCode);
                        var mailCount = httpDavetMail.CagriSayisi; failure.PersonelOnayAuditHatasi = true;
                        try
                        {
                            using var failedConfirmation = await Post(staffClient, "/PersonelErisim/Onayla", new(staffConfirmation), staffLink.PathAndQuery);
                            Assert.Equal(HttpStatusCode.OK, failedConfirmation.StatusCode);
                            Assert.Contains("İşlem tamamlanamadı", WebUtility.HtmlDecode(await failedConfirmation.Content.ReadAsStringAsync()));
                        }
                        finally { failure.PersonelOnayAuditHatasi = false; }
                        Assert.Equal(mailCount, httpDavetMail.CagriSayisi); // Parola belirleme ikinci e-posta üretmez.
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            var pending = await db.Users.AsNoTracking().SingleAsync(x => x.Id == invitedStaffId);
                            Assert.Null(pending.PasswordHash); Assert.False(pending.EmailConfirmed); Assert.False(pending.ParolaDegisikligiZorunlu);
                            Assert.False(await db.DegisiklikGecmisi.AnyAsync(x => x.VarlikAnahtari == invitedStaffId.ToString() && x.Islem == "PersonelParolaBelirle"));
                            Assert.True(await scope.ServiceProvider.GetRequiredService<PersonelErisimServisi>().GecerliMiAsync(new() {
                                UserId = invitedStaffId, RequestId = staffConfirmation["RequestId"], Token = staffConfirmation["Token"] }));
                        }
                        using (var confirmationPage = await staffClient.GetAsync(staffLink.PathAndQuery))
                        {
                            var html = await confirmationPage.Content.ReadAsStringAsync();
                            var token = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
                            staffConfirmation["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
                        }
                        var confirmations = await Task.WhenAll(staffClient.PostAsync("/PersonelErisim/Onayla", new FormUrlEncodedContent(staffConfirmation)),
                            staffClient.PostAsync("/PersonelErisim/Onayla", new FormUrlEncodedContent(staffConfirmation)));
                        try { Assert.Equal(1, confirmations.Count(x => x.StatusCode == HttpStatusCode.Redirect)); Assert.Equal(1, confirmations.Count(x => x.StatusCode == HttpStatusCode.OK)); }
                        finally { foreach (var response in confirmations) response.Dispose(); }
                        Assert.Equal(mailCount, httpDavetMail.CagriSayisi);
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            var pending = await db.Users.AsNoTracking().SingleAsync(x => x.Id == invitedStaffId);
                            Assert.False(pending.AktifMi); Assert.True(pending.EmailConfirmed); Assert.False(pending.ParolaDegisikligiZorunlu);
                            Assert.Null(pending.GeciciParolaBitisAni); Assert.False(await db.UserRoles.AnyAsync(x => x.UserId == invitedStaffId));
                            var entry = await db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.VarlikAnahtari == invitedStaffId.ToString() && x.Islem == "PersonelParolaBelirle");
                            Assert.Equal(invitedStaffId, entry.YapanKullaniciId);
                            using var before = JsonDocument.Parse(entry.OncekiDeger!); using var after = JsonDocument.Parse(entry.YeniDeger!);
                            Assert.False(before.RootElement.GetProperty("ParolaHazir").GetBoolean()); Assert.True(after.RootElement.GetProperty("ParolaHazir").GetBoolean());
                            foreach (var secret in new[] { permanentPassword, staffConfirmation["Token"], "PasswordHash", "SecurityStamp" }) Assert.DoesNotContain(secret, entry.OncekiDeger + entry.YeniDeger);
                        }
                        Assert.Equal(HttpStatusCode.OK, (await Post(staffClient, "/Hesap/Giris", new() { ["KullaniciAdi"] = "sentetik.hazirlik", ["Parola"] = permanentPassword }, "/Hesap/Giris")).StatusCode);
                        using (var awaitingAssignment = await staffClient.GetAsync("/Panel/BolumBaskani")) Assert.Equal(HttpStatusCode.Redirect, awaitingAssignment.StatusCode);
                        Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/PersonelHesap/GorevAta", new FormUrlEncodedContent(staffGate))).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/PersonelHesap/GorevAta", new(staffGate), detail)).StatusCode);
                        failure.PersonelAtamaAuditHatasi = true;
                        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/PersonelHesap/GorevAta", new(staffGate), detail)).StatusCode); }
                        finally { failure.PersonelAtamaAuditHatasi = false; }
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            Assert.False((await db.Users.AsNoTracking().SingleAsync(x => x.Id == invitedStaffId)).AktifMi);
                            Assert.False(await db.UserRoles.AnyAsync(x => x.UserId == invitedStaffId));
                            Assert.True(await db.UserTokens.AnyAsync(x => x.UserId == invitedStaffId && x.Name == "PersonelHazirlananGorev"));
                            Assert.False(await db.DegisiklikGecmisi.AnyAsync(x => x.VarlikAnahtari == invitedStaffId.ToString() && x.Islem == "IlkGorevAta"));
                        }
                        Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/PersonelHesap/GorevAta", new(staffGate), detail)).StatusCode);
                        Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/PersonelHesap/GorevAta", new(staffGate), detail)).StatusCode);
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            var assignment = await db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.VarlikAnahtari == invitedStaffId.ToString() && x.Islem == "IlkGorevAta");
                            Assert.Equal(coordinator, assignment.YapanKullaniciId);
                            using var before = JsonDocument.Parse(assignment.OncekiDeger!); using var after = JsonDocument.Parse(assignment.YeniDeger!);
                            Assert.False(before.RootElement.GetProperty("AktifMi").GetBoolean()); Assert.True(after.RootElement.GetProperty("AktifMi").GetBoolean());
                            Assert.False(await db.UserTokens.AnyAsync(x => x.UserId == invitedStaffId && x.Name == "PersonelHazirlananGorev"));
                        }
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(staffClient, "/Hesap/Giris", new() { ["KullaniciAdi"] = "sentetik.hazirlik", ["Parola"] = permanentPassword }, "/Hesap/Giris")).StatusCode);
                        Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync("/Panel/Ogrenciler")).StatusCode);
                        Assert.Equal(HttpStatusCode.Redirect, (await principal.GetAsync("/Panel/Ogrenciler")).StatusCode);
                        using (var scope = factory.Services.CreateScope())
                        {
                            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                            var assignedStaff = await db.Users.SingleAsync(x => x.Id == invitedStaffId);
                            assignedStaff.AktifMi = false;
                            Assert.True((await users.RemoveFromRoleAsync(assignedStaff, UygulamaRolleri.BolumBaskani)).Succeeded);
                            var originalHead = await db.Users.SingleAsync(x => x.Id == head);
                            originalHead.AktifMi = true;
                            Assert.True((await users.AddToRoleAsync(originalHead, UygulamaRolleri.BolumBaskani)).Succeeded);
                            await db.SaveChangesAsync();
                        }
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(principal, "/Hesap/Giris", new() { ["KullaniciAdi"] = "sentetik.baskan", ["Parola"] = password }, "/Hesap/Giris")).StatusCode);
                    }
                    finally { httpDavetEtkin = false; }
                    Assert.Equal(HttpStatusCode.BadRequest, (await pupil.PostAsync("/Hesap/Kurulum", new FormUrlEncodedContent(new Dictionary<string,string> { ["KisiselEposta"] = "sentetik.bekleyen@example.invalid" }))).StatusCode);
                    await GeriAlmaKontrolu(factory.Services, failure, "KisiselEpostaTalep", async () => Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/Hesap/Kurulum", new() { ["KisiselEposta"] = "sentetik.bekleyen@example.invalid" }, "/Panel/Ogrenci")).StatusCode));
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/Hesap/Kurulum",
                        new() { ["KisiselEposta"] = "sentetik.bekleyen@example.invalid" }, "/Panel/Ogrenci")).StatusCode);
                    Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/Hesap/KisiselEpostaKaydet", new() { ["KisiselEposta"] = "sentetik.bekleyen@example.invalid" }, "/Panel/Ogrenci")).StatusCode);
                    using (var image = new SKBitmap(300, 400))
                    {
                        image.Erase(new SKColor(255, 248, 227));
                        using (var canvas = new SKCanvas(image))
                        using (var paint = new SKPaint { Color = new SKColor(232, 206, 113), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2 })
                        {
                            canvas.Scale(2.5f); canvas.DrawRect(new SKRect(1, 1, 119, 159), paint);
                            paint.Style = SKPaintStyle.Fill; paint.Color = new SKColor(21, 49, 101);
                            canvas.Translate(24, 44); canvas.Scale(3);
                            canvas.DrawCircle(12, 7, 4.3f, paint);
                            using var body = new SKPath(); body.MoveTo(3, 22); body.LineTo(3, 19);
                            body.ArcTo(new SKRect(3, 10, 21, 28), 180, 180, false); body.LineTo(21, 22); body.Close();
                            canvas.DrawPath(body, paint);
                        }
                        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 90);
                        var photoPage = await (await pupil.GetAsync("/Panel/Ogrenci")).Content.ReadAsStringAsync();
                        var photoToken = Regex.Match(photoPage, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(photoToken.Success);
                        async Task<HttpResponseMessage> UploadPhoto()
                        {
                            using var multipart = new MultipartFormDataContent();
                            multipart.Add(new StringContent(WebUtility.HtmlDecode(photoToken.Groups[1].Value)), "__RequestVerificationToken");
                            multipart.Add(new StringContent("true"), "onay");
                            var content = new ByteArrayContent(encoded.ToArray()); content.Headers.ContentType = new("image/jpeg"); multipart.Add(content, "fotograf", "sentetik.jpg");
                            return await pupil.PostAsync("/Profil/FotografOnayla", multipart);
                        }
                        await GeriAlmaKontrolu(factory.Services, failure, "ProfilFotografiOnayla", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await UploadPhoto()).StatusCode));
                        Assert.Equal(HttpStatusCode.Redirect, (await UploadPhoto()).StatusCode);
                    }
                    using var oldSession = Client();
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(oldSession, "/Hesap/Giris", new() { ["KullaniciAdi"] = "000000081", ["Parola"] = password }, "/Hesap/Giris")).StatusCode);
                    var newPassword = Guid.NewGuid().ToString("N")[..16] + "bB2!";
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/Hesap/ParolaDegistir", new() { ["MevcutParola"] = password,
                        ["YeniParola"] = newPassword, ["YeniParolaTekrar"] = newPassword }, "/Hesap/ParolaDegistir")).StatusCode);
                    Assert.Contains("/Hesap/Giris", (await oldSession.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var persisted = await db.SohbetMesajlari.SingleAsync(x => x.Id == requestId);
                        Assert.Equal(student, persisted.OgrenciId); Assert.Equal(student, persisted.GonderenKullaniciId);
                        Assert.Equal(2, await db.SohbetMesajlari.CountAsync());
                        var photoAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == student.ToString() && x.Islem == "ProfilFotografiOnayla");
                        using var photoMetadata = JsonDocument.Parse(photoAudit.YeniDeger!);
                        Assert.True(photoMetadata.RootElement.GetProperty("BoyutBayt").GetInt32() > 0);
                        Assert.Equal(64, photoMetadata.RootElement.GetProperty("Sha256").GetString()!.Length);
                        Assert.DoesNotContain("JpegIcerik", photoAudit.YeniDeger!);
                        var passwordAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == student.ToString() && x.Islem == "ParolaDegistir");
                        Assert.DoesNotContain(password, passwordAudit.YeniDeger!); Assert.DoesNotContain(newPassword, passwordAudit.YeniDeger!);
                        Assert.DoesNotContain("PasswordHash", passwordAudit.YeniDeger!); Assert.DoesNotContain("SecurityStamp", passwordAudit.YeniDeger!);
                        var emailAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == student.ToString() && x.Islem == "KisiselEpostaTalep");
                        using var emailMetadata = JsonDocument.Parse(emailAudit.YeniDeger!);
                        Assert.Equal("sentetik.bekleyen@example.invalid", emailMetadata.RootElement.GetProperty("BekleyenKisiselEposta").GetString());
                        Assert.DoesNotContain("Token", emailAudit.YeniDeger!);
                        await using (var external = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
                        {
                            failure.HesapAuditHatasi = true;
                            var emails = scope.ServiceProvider.GetRequiredService<IKisiselEpostaKurulumServisi>();
                            Assert.Equal(KisiselEpostaTalepSonucu.Basarisiz, await emails.TalepEtAsync(student, "sentetik.hata@example.invalid"));
                            failure.HesapAuditHatasi = false; await external.CommitAsync();
                        }
                        db.ChangeTracker.Clear();
                        Assert.Equal("sentetik.bekleyen@example.invalid", (await db.Users.SingleAsync(x => x.Id == student)).BekleyenKisiselEposta);
                        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(x => x.VarlikAnahtari == student.ToString() && x.Islem == "KisiselEpostaTalep"));
                        var sender = new BellekEpostaGonderici();
                        var verifiedEmails = new KisiselEpostaKurulumServisi(scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>(), db,
                            scope.ServiceProvider.GetRequiredService<HesapErisimi>(), sender, Options.Create(new EpostaGonderimOptions { Etkin = true, UygulamaAdresi = "https://example.invalid" }),
                            NullLogger<KisiselEpostaKurulumServisi>.Instance);
                        Assert.Equal(KisiselEpostaTalepSonucu.Gonderildi, await verifiedEmails.TalepEtAsync(student, "sentetik.onay@example.invalid"));
                        var link = Regex.Match(sender.Ileti!.Govde, @"https://\S+").Value; Assert.NotEmpty(link);
                        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
                        Assert.True(await verifiedEmails.DogrulaAsync(student, query["RequestId"], query["Token"]));
                        var verifiedAudit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == student.ToString() && x.Islem == "KisiselEpostaDogrula");
                        Assert.DoesNotContain(query["Token"].ToString(), verifiedAudit.YeniDeger!);
                        Assert.DoesNotContain("RequestId", verifiedAudit.YeniDeger!);
                        using var verifiedMetadata = JsonDocument.Parse(verifiedAudit.YeniDeger!);
                        Assert.True(verifiedMetadata.RootElement.GetProperty("KisiselEpostaOnayliMi").GetBoolean());
                        // Yukarıdaki doğrudan doğrulama servisi security stamp'i yeniler; sonraki HTTP kabulü yeni oturumla başlar.
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(pupil, "/Hesap/Giris", new() { ["KullaniciAdi"] = "000000081", ["Parola"] = newPassword }, "/Hesap/Giris")).StatusCode);

                        // Kalıcı sohbet eki ve bildirim — gerçek multipart/CSRF, idempotent nonce, yetkili indirme ve okundu.
                        var attachedMessage = Guid.NewGuid(); var coordinatorChat = "/Panel/Sohbet?ogrenciId=" + student;
                        async Task<int> Unread(HttpClient client)
                        {
                            using var response = await client.GetAsync("/Sohbet/Bildirimler"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); return json.RootElement.GetProperty("toplam").GetInt32();
                        }
                        var unreadBefore = await Unread(pupil);
                        async Task<HttpStatusCode> SendAttachment(string text)
                        {
                            var page = await (await coord.GetAsync(coordinatorChat)).Content.ReadAsStringAsync();
                            var token = Regex.Match(page, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
                            using var body = new MultipartFormDataContent();
                            body.Add(new StringContent(WebUtility.HtmlDecode(token.Groups[1].Value)), "__RequestVerificationToken");
                            body.Add(new StringContent(attachedMessage.ToString()), "IstekId"); body.Add(new StringContent(student.ToString()), "OgrenciId");
                            body.Add(new StringContent(text), "Metin");
                            var content = new ByteArrayContent(BelgeDenetimTestVerisi.Pdf("sohbet eki"));
                            content.Headers.ContentType = new("application/pdf"); body.Add(content, "Ek", "ek.pdf");
                            using var request = new HttpRequestMessage(HttpMethod.Post, "/Sohbet/Gonder") { Content = body };
                            request.Headers.Accept.ParseAdd("application/json"); using var response = await coord.SendAsync(request);
                            using var inner = factory.Services.CreateScope();
                            var file = await inner.ServiceProvider.GetRequiredService<AppDbContext>().SohbetMesajEkleri.AsNoTracking().SingleOrDefaultAsync(x => x.SohbetMesajiId == attachedMessage);
                            if (file is not null) { Assert.Matches(@"\A[a-f0-9]{32}\.pdf\z", file.DepolamaAnahtari); uploadedPaths.Add(Path.Combine(temporaryRoot, "belgeler", file.DepolamaAnahtari)); }
                            return response.StatusCode;
                        }
                        var filesBeforeMessage = Directory.GetFiles(Path.Combine(temporaryRoot, "belgeler")).Order().ToArray();
                        await GeriAlmaKontrolu(factory.Services, failure, "MesajGonder", async () =>
                            Assert.Equal(HttpStatusCode.ServiceUnavailable, await SendAttachment("Sentetik ekli koordinatör mesajı")));
                        Assert.Equal(filesBeforeMessage, Directory.GetFiles(Path.Combine(temporaryRoot, "belgeler")).Order().ToArray());
                        Assert.Equal(HttpStatusCode.OK, await SendAttachment("Sentetik ekli koordinatör mesajı"));
                        Assert.Equal(unreadBefore + 1, await Unread(pupil));
                        Assert.Equal(HttpStatusCode.OK, await SendAttachment("Sentetik ekli koordinatör mesajı"));
                        Assert.Equal(HttpStatusCode.Conflict, await SendAttachment("Aynı nonce farklı içerik"));
                        var attachment = await db.SohbetMesajEkleri.AsNoTracking().SingleAsync(x => x.SohbetMesajiId == attachedMessage);
                        var attachmentUrl = "/Sohbet/Ek?id=" + attachment.Id;
                        using (var response = await pupil.GetAsync(attachmentUrl))
                        {
                            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
                            Assert.Equal(BelgeDenetimTestVerisi.Pdf("sohbet eki"), await response.Content.ReadAsByteArrayAsync());
                        }
                        Assert.Equal(HttpStatusCode.Redirect, (await principal.GetAsync(attachmentUrl)).StatusCode);
                        var ownFile = Path.Combine(temporaryRoot, "belgeler", attachment.DepolamaAnahtari);
                        var originalBytes = await File.ReadAllBytesAsync(ownFile);
                        try { await File.WriteAllBytesAsync(ownFile, [1, 2, 3]); Assert.Equal(HttpStatusCode.NotFound, (await pupil.GetAsync(attachmentUrl)).StatusCode); }
                        finally { await File.WriteAllBytesAsync(ownFile, originalBytes); }
                        var seenFields = new Dictionary<string, string> { ["OgrenciId"] = student.ToString(), ["Mesajlar[0]"] = attachedMessage.ToString() };
                        Assert.Equal(HttpStatusCode.BadRequest, (await pupil.PostAsync("/Sohbet/Okundu", new FormUrlEncodedContent(seenFields))).StatusCode);
                        await GeriAlmaKontrolu(factory.Services, failure, "MesajlarOkundu", async () =>
                            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(pupil, "/Sohbet/Okundu", seenFields, "/Panel/Sohbet")).StatusCode));
                        Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/Sohbet/Okundu", seenFields, "/Panel/Sohbet")).StatusCode);
                        Assert.Equal(HttpStatusCode.OK, (await Post(pupil, "/Sohbet/Okundu", seenFields, "/Panel/Sohbet")).StatusCode);
                        Assert.Equal(unreadBefore, await Unread(pupil));
                        Assert.Contains((await Post(coord, "/Sohbet/Sil", new() { ["OgrenciId"] = student.ToString(), ["MesajId"] = attachedMessage.ToString(), ["Onay"] = "true" }, coordinatorChat)).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
                        var kept = await db.SohbetMesajlari.AsNoTracking().SingleAsync(x => x.Id == attachedMessage);
                        Assert.Equal("Sentetik ekli koordinatör mesajı", kept.Metin); Assert.Null(kept.KaldirmaAni); Assert.NotNull(kept.OkunmaAni);
                        Assert.Equal(1, await db.SohbetMesajEkleri.CountAsync(x => x.SohbetMesajiId == attachedMessage));
                        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "MesajlarOkundu" && x.YapanKullaniciId == student));
                    }
                    // Kayıt sonrası otomatik davet — gerçek POST aynı istekte parolasız hesabı ve bağlantıyı hazırlar.
                    var automaticRegistration = new Dictionary<string, string>(registration) { ["OgrenciNo"] = "000000096", ["KurumsalEposta"] = "sentetik.otomatik@selcuk.edu.tr" };
                    var automaticMailCount = httpIlkDavetMail.CagriSayisi; httpIlkDavetEtkin = true;
                    try
                    {
                        await ExpectRedirect(coord, "/OgrenciKayit/Ekle", automaticRegistration, detail);
                        Assert.Equal(automaticMailCount + 1, httpIlkDavetMail.CagriSayisi); Assert.Equal("000000096@ogr.selcuk.edu.tr", httpIlkDavetMail.Ileti!.Alici);
                        using var usersPage = await coord.GetAsync("/Panel/Ogrenciler");
                        Assert.Contains("e-posta sunucusuna iletildi", WebUtility.HtmlDecode(await usersPage.Content.ReadAsStringAsync()));
                        using var scope = factory.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var automaticUser = await db.Users.AsNoTracking().SingleAsync(x => x.OgrenciNo == "000000096");
                        Assert.Null(automaticUser.PasswordHash); Assert.False(automaticUser.EmailConfirmed);
                        Assert.True(await db.OgrenciProgramlari.AnyAsync(x => x.OgrenciId == automaticUser.Id));
                    }
                    finally { httpIlkDavetEtkin = false; }
                    // Oturum audit'i — gerçek cookie/CSRF ve yazım hatasında yeni giriş/çıkış cookie'sinin kapatılması.
                    using var sessionClient = Client();
                    var loginFields = new Dictionary<string, string> { ["KullaniciAdi"] = "sentetik.aktarim", ["Parola"] = password };
                    int loginCount, logoutCount;
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        loginCount = await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "OturumGiris");
                        logoutCount = await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "OturumCikis");
                    }
                    failure.OturumAuditHatasi = true;
                    try
                    {
                        using var failedLogin = await Post(sessionClient, "/Hesap/Giris", new(loginFields), "/Hesap/Giris");
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, failedLogin.StatusCode);
                        var cookies = failedLogin.Headers.GetValues("Set-Cookie").Where(x => x.StartsWith("__Host-CapYandal=", StringComparison.Ordinal)).ToArray();
                        Assert.NotEmpty(cookies); Assert.Contains("__Host-CapYandal=;", cookies[^1]);
                        using var afterFailedLogin = await sessionClient.GetAsync("/Panel/Ogrenciler");
                        Assert.Equal(HttpStatusCode.Redirect, afterFailedLogin.StatusCode); Assert.Contains("/Hesap/Giris", afterFailedLogin.Headers.Location!.ToString());
                    }
                    finally { failure.OturumAuditHatasi = false; }
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(sessionClient, "/Hesap/Giris", new(loginFields), "/Hesap/Giris")).StatusCode);
                    Assert.Equal(HttpStatusCode.BadRequest, (await sessionClient.PostAsync("/Hesap/Cikis", new FormUrlEncodedContent(new Dictionary<string, string>()))).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(sessionClient, "/Hesap/Cikis", new(), "/Panel/Ogrenciler")).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await Post(sessionClient, "/Hesap/Giris", new(loginFields), "/Hesap/Giris")).StatusCode);
                    failure.OturumAuditHatasi = true;
                    try
                    {
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(sessionClient, "/Hesap/Cikis", new(), "/Panel/Ogrenciler")).StatusCode);
                        using var afterLogout = await sessionClient.GetAsync("/Panel/Koordinator");
                        Assert.Equal(HttpStatusCode.Redirect, afterLogout.StatusCode); Assert.Contains("/Hesap/Giris", afterLogout.Headers.Location!.ToString());
                    }
                    finally { failure.OturumAuditHatasi = false; }
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        Assert.Equal(loginCount + 2, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "OturumGiris"));
                        Assert.Equal(logoutCount + 1, await db.DegisiklikGecmisi.CountAsync(x => x.Islem == "OturumCikis"));
                        var events = await db.DegisiklikGecmisi.AsNoTracking().Where(x => x.VarlikTuru == "Oturum").ToListAsync();
                        foreach (var item in events)
                        {
                            Assert.Equal(item.YapanKullaniciId.ToString(), item.VarlikAnahtari);
                            using var before = JsonDocument.Parse(item.OncekiDeger!); using var after = JsonDocument.Parse(item.YeniDeger!);
                            Assert.Equal(item.Islem == "OturumCikis", before.RootElement.GetProperty("OturumAcik").GetBoolean());
                            Assert.Equal(item.Islem == "OturumGiris", after.RootElement.GetProperty("OturumAcik").GetBoolean());
                            foreach (var secret in new[] { password, "Cookie", "Token", "SecurityStamp", "PasswordHash", "sentetik.aktarim" })
                                Assert.DoesNotContain(secret, item.OncekiDeger! + item.YeniDeger!);
                        }
                    }
                    // Hız sınırı kapatılmadı: aynı istemcinin11.isteği429, ayrı istemci etkilenmez.
                    using var limitedClient = Client();
                    var invalidLogin = new Dictionary<string, string> { ["KullaniciAdi"] = "sentetik.bulunmayan", ["Parola"] = "SentetikYanlis1!" };
                    for (var attempt = 0; attempt < 10; attempt++)
                        Assert.Equal(HttpStatusCode.OK, (await Post(limitedClient, "/Hesap/Giris", new(invalidLogin), "/Hesap/Giris")).StatusCode);
                    Assert.Equal(HttpStatusCode.TooManyRequests, (await Post(limitedClient, "/Hesap/Giris", new(invalidLogin), "/Hesap/Giris")).StatusCode);
                    using var independentClient = Client();
                    Assert.Equal(HttpStatusCode.OK, (await Post(independentClient, "/Hesap/Giris", invalidLogin, "/Hesap/Giris")).StatusCode);
                    // Anonim talepler — alıcı/hesap adı yok, sahte aktör yok; DB/EF istisnası yalnız teknik olay içindir.
                    using var requestClient = Client(); int requestCount;
                    using (var scope = factory.Services.CreateScope())
                        requestCount = await scope.ServiceProvider.GetRequiredService<AppDbContext>().DegisiklikGecmisi.CountAsync(x => x.VarlikTuru == "GuvenlikTalebi");
                    failure.AnonimAuditHatasi = true;
                    try
                    {
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(requestClient, "/Hesap/Giris", new(loginFields), "/Hesap/Giris")).StatusCode);
                        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(requestClient, "/Hesap/SifremiUnuttum", new() { ["KullaniciAdi"] = "sentetik.aktarim" }, "/Hesap/SifremiUnuttum")).StatusCode);
                        using var afterFailure = await requestClient.GetAsync("/Panel/Ogrenciler");
                        Assert.Equal(HttpStatusCode.Redirect, afterFailure.StatusCode); Assert.Contains("/Hesap/Giris", afterFailure.Headers.Location!.ToString());
                    }
                    finally { failure.AnonimAuditHatasi = false; }
                    using (var scope = factory.Services.CreateScope())
                        Assert.Equal(requestCount, await scope.ServiceProvider.GetRequiredService<AppDbContext>().DegisiklikGecmisi.CountAsync(x => x.VarlikTuru == "GuvenlikTalebi"));
                    foreach (var account in new[] { "sentetik.aktarim", "sentetik.bulunmayan" })
                    {
                        using var response = await Post(requestClient, "/Hesap/SifremiUnuttum", new() { ["KullaniciAdi"] = account }, "/Hesap/SifremiUnuttum");
                        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); Assert.Equal("/Hesap/SifremiUnuttumSonuc", response.Headers.Location!.ToString());
                    }
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var requests = await db.DegisiklikGecmisi.AsNoTracking().Where(x => x.VarlikTuru == "GuvenlikTalebi").ToListAsync();
                        Assert.Equal(requestCount + 2, requests.Count);
                        foreach (var item in requests)
                        {
                            Assert.Null(item.YapanKullaniciId); Assert.Equal(item.Id.ToString(), item.VarlikAnahtari);
                            Assert.Equal("null", item.OncekiDeger); Assert.Equal("{\"TalepAlindi\":true}", item.YeniDeger);
                            foreach (var secret in new[] { "sentetik.aktarim", "sentetik.bulunmayan", password, "Token", "Cookie", "Email" })
                                Assert.DoesNotContain(secret, item.OncekiDeger + item.YeniDeger);
                        }
                        var invalidActor = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync(
                            $"INSERT INTO [DegisiklikGecmisi] ([Id],[VarlikTuru],[VarlikAnahtari],[Islem],[YapanKullaniciId],[IslemAni]) VALUES ({Guid.NewGuid()},N'DersSecimi',N'sentetik',N'DersListesiDuzelt',NULL,{DateTimeOffset.UtcNow})"));
                        Assert.Equal(547, invalidActor.Number); Assert.Contains("CK_Denetim_Aktor", invalidActor.Message);
                        var immutableId = requests[0].Id;
                        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [DegisiklikGecmisi] SET [Islem]=[Islem] WHERE [Id]={immutableId}"));
                        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM [DegisiklikGecmisi] WHERE [Id]={immutableId}"));
                        Assert.True(await db.DegisiklikGecmisi.AnyAsync(x => x.Id == immutableId));
                    }
                    using (var history = await principal.GetAsync("/IslemGecmisi"))
                    {
                        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
                        Assert.Contains("Kimlik doğrulanmamış", WebUtility.HtmlDecode(await history.Content.ReadAsStringAsync()));
                    }
                    Assert.Equal(HttpStatusCode.Redirect, (await pupil.GetAsync("/IslemGecmisi")).StatusCode);
                    await SayisalKurallarKabul(factory.Services, failure, coordinator, student, program, futurePeriod, coord, pupil, principal, Post, detail);
                    await GenelBelgeDenetimi(factory.Services, failure, coord, pupil, coordinator, Path.Combine(temporaryRoot, "belgeler"), uploadedPaths);
                    await KalanServisDenetimleri(provider, failure, coordinator, student, head);
                    using var guardCoord = Client(); using var guardStudent = Client(); using var guardHead = Client();
                    foreach (var (client, login, secret) in new[] { (guardCoord, "sentetik.aktarim", password), (guardStudent, "000000081", newPassword), (guardHead, "sentetik.baskan", password) })
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Hesap/Giris", new() { ["KullaniciAdi"] = login, ["Parola"] = secret }, "/Hesap/Giris")).StatusCode);
                    await ButunPostKorumaDenetimi(factory.Services, [guardCoord, guardStudent, guardHead]);
                    if (Environment.GetEnvironmentVariable("CAPYANDAL_ORNEK_KABUL") == "1")
                    {
                        httpIlkDavetEtkin = true;
                        try { await OnOgrenciIlkGirisVeFotografKabul(factory.Services, coord, template, httpIlkDavetMail, password, Client, Post); }
                        finally { httpIlkDavetEtkin = false; }
                    }
                    await EkranKabulAsync(factory, password, newPassword, program, student);
                    byte[] programVersion; string? oldStamp;
                    using (var scope = factory.Services.CreateScope()) { var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); programVersion = (await db.OgrenciProgramlari.AsNoTracking().SingleAsync(x => x.Id == program)).RowVersion; oldStamp = (await db.Users.AsNoTracking().SingleAsync(x => x.Id == student)).SecurityStamp; }
                    var programDecision = new Dictionary<string,string> { ["ProgramId"] = program.ToString(), ["Karar"] = "2", ["Gerekce"] = "Sentetik manuel sertifika kararı", ["Surum"] = Convert.ToBase64String(programVersion) };
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, "/ProgramKarar/Kaydet", programDecision, detail)).StatusCode);
                    programDecision["UyariSonrasiTekrar"] = "true";
                    await GeriAlmaKontrolu(factory.Services, failure, "ManuelProgramKarari", async () => Assert.Equal(HttpStatusCode.ServiceUnavailable, (await Post(coord, "/ProgramKarar/Kaydet", programDecision, detail)).StatusCode));
                    using (var scope = factory.Services.CreateScope()) { var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); Assert.Equal(oldStamp, (await db.Users.AsNoTracking().SingleAsync(x => x.Id == student)).SecurityStamp); }
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, "/ProgramKarar/Kaydet", programDecision, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Redirect, (await guardStudent.GetAsync("/Panel/Ogrenci")).StatusCode);
                }
            }
            // Sentetik satırlar tek tek silinmez; boş başlangıç yedeğine dönüş ve yokluk doğrulanır.
            await Execute($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [{name}] FROM DISK=@backup WITH REPLACE,CHECKSUM; ALTER DATABASE [{name}] SET MULTI_USER;");
            await using var empty = new SqlConnection(Cs(name)); await empty.OpenAsync();
            await using var absent = empty.CreateCommand(); absent.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";
            Assert.Equal(0, Convert.ToInt32(await absent.ExecuteScalarAsync()));
        }
        catch (Exception error) { originalError = error; throw; }
        finally
        {
            var cleanupErrors = new List<Exception>();
            async Task Clean(Func<Task> action)
            {
                try { await action(); } catch (Exception error) { cleanupErrors.Add(error); }
            }
            if (created)
            {
                await Clean(async () => {
                    Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
                    await Execute($"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END");
                });
            }
            await Clean(async () => {
                await using var gone = admin.CreateCommand(); gone.CommandText = "SELECT DB_ID(@name)"; gone.Parameters.AddWithValue("@name", name);
                Assert.True(await gone.ExecuteScalarAsync() is null or DBNull);
            });
            if (ownTemporaryRoot)
            {
                void VerifyRoot() => Assert.Equal(Path.GetFullPath(Path.Combine(Path.GetTempPath(), name)), Path.GetFullPath(temporaryRoot));
                await Clean(() => {
                    VerifyRoot(); var vault = Path.Combine(temporaryRoot, "belgeler");
                    foreach (var uploadedPath in uploadedPaths)
                    {
                        Assert.Equal(Path.GetFullPath(vault), Path.GetDirectoryName(Path.GetFullPath(uploadedPath)));
                        Assert.Matches(@"\A[a-f0-9]{32}\.pdf\z", Path.GetFileName(uploadedPath));
                        File.Delete(uploadedPath);
                    }
                    if (Directory.Exists(vault)) { Assert.Empty(Directory.EnumerateFileSystemEntries(vault)); Directory.Delete(vault, false); }
                    return Task.CompletedTask;
                });
                await Clean(() => { VerifyRoot(); Directory.Delete(temporaryRoot, false); return Task.CompletedTask; });
                await Clean(() => { VerifyRoot(); Assert.False(Directory.Exists(temporaryRoot)); return Task.CompletedTask; });
            }
            // Yalnız boş başlangıç CHECKSUM yedeği kanıt olarak SQL yedek dizininde tutulur; sentetik veri içermez.
            if (cleanupErrors.Count > 0)
            {
                if (originalError is not null) cleanupErrors.Insert(0, originalError);
                throw new AggregateException("Kabul temizliğinin bütün adımları doğrulanamadı.", cleanupErrors);
            }
        }
    }

    private sealed class IkinciSatirHatasi : SaveChangesInterceptor
    {
        public bool Etkin { get; set; }
        public bool KuralAuditHatasi { get; set; }
        public bool HesapAuditHatasi { get; set; }
        public bool HesapOlusturmaAuditHatasi { get; set; }
        public bool ParolaAuditHatasi { get; set; }
        public bool PersonelDavetAuditHatasi { get; set; }
        public bool IlkDavetAuditHatasi { get; set; }
        public bool OturumAuditHatasi { get; set; }
        public bool AnonimAuditHatasi { get; set; }
        public bool PersonelOnayAuditHatasi { get; set; }
        public bool PersonelAtamaAuditHatasi { get; set; }
        public string? EkAuditIslemi { get; set; }
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (EkAuditIslemi is not null && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == EkAuditIslemi))
                throw new InvalidOperationException("Sentetik ek servis denetim hatası");
            if (Etkin && eventData.Context!.ChangeTracker.Entries<DersDenemeSurumu>().Any(x => x.State == EntityState.Added && x.Entity.Gerekce == "SENTETIK_HATA"))
                throw new InvalidOperationException("Sentetik ikinci satır hatası");
            if (KuralAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "AkademikKosulSurumuEkle"))
                throw new InvalidOperationException("Sentetik kural denetim kaydı hatası");
            if (HesapAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem is "KisiselEpostaTalep" or "KisiselEpostaDogrula"))
                throw new InvalidOperationException("Sentetik hesap denetim kaydı hatası");
            if (HesapOlusturmaAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem is "OgrenciKaydi" or "HesapHazirla"))
                throw new InvalidOperationException("Sentetik hesap oluşturma denetim kaydı hatası");
            if (ParolaAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem is "IlkParolaOlustur" or "ParolaSifirla"))
                throw new InvalidOperationException("Sentetik parola denetim kaydı hatası");
            if (PersonelDavetAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "PersonelDavetTalebi"))
                throw new InvalidOperationException("Sentetik personel davet denetim kaydı hatası");
            if (IlkDavetAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "IlkDavetTalebi"))
                throw new InvalidOperationException("Sentetik öğrenci davet denetim kaydı hatası");
            if (OturumAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem is "OturumGiris" or "OturumCikis"))
                throw new InvalidOperationException("Sentetik oturum denetim kaydı hatası");
            if (AnonimAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.VarlikTuru == "GuvenlikTalebi"))
                throw new InvalidOperationException("Sentetik anonim denetim kaydı hatası");
            if (PersonelOnayAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "PersonelParolaBelirle"))
                throw new InvalidOperationException("Sentetik personel onay denetim kaydı hatası");
            if (PersonelAtamaAuditHatasi && eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "IlkGorevAta"))
                throw new InvalidOperationException("Sentetik personel atama denetim kaydı hatası");
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
    private sealed class BellekEpostaGonderici : IEpostaGonderici
    {
        public EpostaIletisi? Ileti { get; private set; }
        public int CagriSayisi { get; private set; }
        public EpostaGonderimSonucu Sonuc { get; set; } = EpostaGonderimSonucu.SmtpSunucusuKabulEtti;
        public bool Firlat { get; set; }
        public Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi ileti, CancellationToken cancellationToken = default)
        {
            Ileti = ileti; CagriSayisi++;
            if (Firlat) throw new InvalidOperationException("Sentetik gönderim hatası");
            return Task.FromResult(Sonuc);
        }
    }
}
