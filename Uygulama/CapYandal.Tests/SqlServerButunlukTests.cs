using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CapYandal.Tests;

// Gerçek SQL Server testleri yalnız açık opt-in ile çalışır; her test rollback yapar.
public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CAPYANDAL_SQL_TESTLERI") != "1")
            Skip = "Yerel SQL testleri için CAPYANDAL_SQL_TESTLERI=1 ayarlanmalıdır.";
    }
}

[Collection("Yalıtılmış SQL kabul")]
public sealed class SqlServerButunlukTests
{
    private static string Connection => YalitilmisSqlKabul.Baglanti;

    private static async Task Veritabaninda(Func<AppDbContext, Task> test)
    {
        // Başka sunucu/veritabanı yapılandırması alınmaz; veritabanı yaratılmaz/silinmez.
        await using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(Connection).Options);
        await using var transaction = await context.Database.BeginTransactionAsync();
        try { await test(context); }
        finally { await transaction.RollbackAsync(); }
    }

    private static UygulamaKullanicisi Kullanici(string number = "000000001") => new()
    {
        Id = Guid.NewGuid(), OgrenciNo = number, UserName = number,
        NormalizedUserName = number, SecurityStamp = Guid.NewGuid().ToString(), AktifMi = true
    };

    private static Donem DonemKaydi(int year = 2000, bool selected = false) => new()
    {
        Id = Guid.NewGuid(), AkademikYilBaslangici = year, Yariyil = AkademikYariyil.Guz,
        Ad = "Test dönemi", Kod = $"TEST-{year}",
        BaslangicTarihi = new DateOnly(year, 9, 1), BitisTarihi = new DateOnly(year + 1, 1, 31),
        IslemDonemiMi = selected
    };

    private static async Task<(UygulamaKullanicisi User, OgrenciProgrami Program, Donem Period)> TemelKayitlar(AppDbContext context)
    {
        var user = Kullanici();
        var program = new OgrenciProgrami
        {
            Id = Guid.NewGuid(), OgrenciId = user.Id, Tur = OgrenciProgramTuru.Cap,
            HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = "Test kaynak bölümü",
            BaslangicTarihi = new DateOnly(2000, 9, 1)
        };
        var period = DonemKaydi();
        context.AddRange(user, program, period);
        await context.SaveChangesAsync();
        return (user, program, period);
    }

    private static GanoKontrolKaydi GanoKaydi(Guid program, Guid period, Guid user, decimal value = 2.72m) => new()
    {
        Id = Guid.NewGuid(), ProgramId = program, DonemId = period,
        GirenKullaniciId = user, Kapsam = GanoKapsami.AnaDal, Gano = value,
        DegisiklikAni = DateTimeOffset.UtcNow
    };

    [SqlServerFact]
    public Task FotografTekilligiBoyutuVeKullaniciBaglantisiSqlIleKorunur() => Veritabaninda(async context =>
    {
        var user = Kullanici();
        context.Add(user);
        context.Add(new KullaniciFotografi
        {
            KullaniciId = user.Id, JpegIcerik = [1], OnayAni = DateTimeOffset.UtcNow
        });
        await context.SaveChangesAsync();
        // Raw inserts test SQL constraints, not EF's same-key tracking protection. Data is rolled back.
        var duplicate = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO KullaniciFotograflari (KullaniciId, JpegIcerik, OnayAni) VALUES ({user.Id}, {new byte[] { 2 }}, {DateTimeOffset.UtcNow})"));
        Assert.Contains(duplicate.Number, new[] { 2601, 2627 });
        var missingOwner = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO KullaniciFotograflari (KullaniciId, JpegIcerik, OnayAni) VALUES ({Guid.NewGuid()}, {new byte[] { 2 }}, {DateTimeOffset.UtcNow})"));
        Assert.Equal(547, missingOwner.Number);
        var emptyContent = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE KullaniciFotograflari SET JpegIcerik = {Array.Empty<byte>()} WHERE KullaniciId = {user.Id}"));
        Assert.Equal(547, emptyContent.Number);
        var ownerDelete = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM Kullanicilar WHERE Id = {user.Id}"));
        Assert.Equal(547, ownerDelete.Number);
        Assert.Equal(new byte[] { 1 }, await context.KullaniciFotograflari.AsNoTracking()
            .Where(p => p.KullaniciId == user.Id).Select(p => p.JpegIcerik).SingleAsync());
    });

    [SqlServerFact]
    public Task OgrenciNumarasiBasindakiSifirlaSaklanirVeTekildir() => Veritabaninda(async context =>
    {
        var user = Kullanici();
        context.Add(user);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        Assert.Equal("000000001", (await context.Users.SingleAsync(u => u.Id == user.Id)).OgrenciNo);
        context.Add(Kullanici());
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Contains(((SqlException)error.InnerException!).Number, new[] { 2601, 2627 });
    });

    [SqlServerFact]
    public Task BosKullaniciAdiVeAsciiDisiNumaraSqlCheckIleReddedilir() => Veritabaninda(async context =>
    {
        var user = Kullanici();
        context.Add(user);
        await context.SaveChangesAsync();
        var nullError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Kullanicilar SET UserName = NULL WHERE Id = {user.Id}"));
        Assert.Equal(547, nullError.Number);
        foreach (var invalid in new[] { "12345678a", "12345678 ", "１２３４５６７８９", "12345678" })
        {
            var error = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE Kullanicilar SET OgrenciNo = {invalid}, UserName = {invalid} WHERE Id = {user.Id}"));
            Assert.Equal(547, error.Number);
        }
    });

    [SqlServerFact]
    public Task EnFazlaBirIslemDonemiOlur() => Veritabaninda(async context =>
    {
        context.AddRange(DonemKaydi(2000, true), DonemKaydi(2001, false));
        await context.SaveChangesAsync();
        context.Add(DonemKaydi(2002, true));
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Contains(((SqlException)error.InnerException!).Number, new[] { 2601, 2627 });
    });

    [SqlServerFact]
    public Task AyniHedefteIkiAktifProgramReddedilir() => Veritabaninda(async context =>
    {
        var (_, program, _) = await TemelKayitlar(context);
        context.Add(new OgrenciProgrami
        {
            Id = Guid.NewGuid(), OgrenciId = program.OgrenciId, Tur = OgrenciProgramTuru.YanDal,
            HedefBolum = program.HedefBolum, KaynakAnaDal = program.KaynakAnaDal,
            BaslangicTarihi = program.BaslangicTarihi
        });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Contains(((SqlException)error.InnerException!).Number, new[] { 2601, 2627 });
    });

    [SqlServerFact]
    public Task GanoSiniriTekilligiVeGecmisSilmeKorunur() => Veritabaninda(async context =>
    {
        var (user, program, period) = await TemelKayitlar(context);
        var record = GanoKaydi(program.Id, period.Id, user.Id);
        context.Add(record);
        await context.SaveChangesAsync();
        var rangeError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE GanoKontrolKayitlari SET Gano = {4.01m} WHERE Id = {record.Id}"));
        Assert.Equal(547, rangeError.Number);
        var deleteError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM OgrenciProgramlari WHERE Id = {program.Id}"));
        Assert.Equal(547, deleteError.Number);
        context.Add(GanoKaydi(program.Id, period.Id, user.Id));
        var duplicateError = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Contains(((SqlException)duplicateError.InnerException!).Number, new[] { 2601, 2627 });
    });

    [SqlServerFact]
    public Task BilgisayarMuhendisligiDisindaHedefReddedilir() => Veritabaninda(async context =>
    {
        var (_, program, _) = await TemelKayitlar(context);
        var error = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE OgrenciProgramlari SET HedefBolum = {"Kapsam dışı test bölümü"} WHERE Id = {program.Id}"));
        Assert.Equal(547, error.Number);
    });

    [SqlServerFact]
    public Task CapKaynakVeYanDalOrtakKapsamSqlIleKorunur() => Veritabaninda(async context =>
    {
        var course = new Ders
        {
            Id = Guid.NewGuid(), Tur = OgrenciProgramTuru.Cap, HedefBolum = "Bilgisayar Mühendisliği",
            KaynakAnaDal = "Test kaynak bölümü", Kod = "TEST001", Ad = "Test dersi", Akts = 5m
        };
        context.Add(course);
        await context.SaveChangesAsync();
        var capError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Dersler SET KaynakAnaDal = NULL WHERE Id = {course.Id}"));
        Assert.Equal(547, capError.Number);
        var minorError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Dersler SET Tur = 2 WHERE Id = {course.Id}"));
        Assert.Equal(547, minorError.Number);
        await context.Database.ExecuteSqlInterpolatedAsync($"UPDATE Dersler SET Tur = 2, KaynakAnaDal = NULL WHERE Id = {course.Id}");
    });

    [SqlServerFact]
    public Task BelgeBoyutuBosOlamazVeGonderiProgramiDegistirilemez() => Veritabaninda(async context =>
    {
        var (user, program, period) = await TemelKayitlar(context);
        var submission = new EvrakGonderimi
        {
            Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = period.Id,
            GonderenKullaniciId = user.Id, GonderimAni = DateTimeOffset.UtcNow
        };
        var document = new Belge
        {
            Id = Guid.NewGuid(), Kapsam = BelgeKapsami.Kisisel, Tur = "Test evrakı",
            ProgramId = program.Id, EvrakGonderimiId = submission.Id,
            YukleyenKullaniciId = user.Id, YuklemeAni = DateTimeOffset.UtcNow,
            DosyaAdi = "test.pdf", IcerikTuru = "application/pdf", BoyutBayt = 10,
            DepolamaAnahtari = Guid.NewGuid().ToString("N")
        };
        context.AddRange(submission, document);
        await context.SaveChangesAsync();
        var sizeError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Belgeler SET BoyutBayt = NULL WHERE Id = {document.Id}"));
        Assert.Equal(547, sizeError.Number);
        var otherUser = Kullanici("000000002");
        var otherProgram = new OgrenciProgrami
        {
            Id = Guid.NewGuid(), OgrenciId = otherUser.Id, Tur = program.Tur,
            HedefBolum = program.HedefBolum, KaynakAnaDal = program.KaynakAnaDal,
            BaslangicTarihi = program.BaslangicTarihi
        };
        context.AddRange(otherUser, otherProgram);
        await context.SaveChangesAsync();
        var ownerError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE Belgeler SET ProgramId = {otherProgram.Id} WHERE Id = {document.Id}"));
        Assert.Equal(547, ownerError.Number);
    });

    [SqlServerFact]
    public Task NormalSonucRenksizOlamazBelirsizSonucRenkliOlamaz() => Veritabaninda(async context =>
    {
        var (user, program, period) = await TemelKayitlar(context);
        var record = GanoKaydi(program.Id, period.Id, user.Id);
        var set = new KosulKumesi
        {
            Id = Guid.NewGuid(), ProgramTuru = program.Tur, Kapsam = GanoKapsami.AnaDal,
            YururlukBaslangici = period.BaslangicTarihi!.Value, OlusturanKullaniciId = user.Id
        };
        var rule = new KosulDegeri
        {
            Id = Guid.NewGuid(), KosulKumesiId = set.Id, KuralKodu = "TEST",
            DegerlendirmeTuru = KosulDegerlendirmeTuru.Otomatik
        };
        var result = new GanoKontrolSonucu
        {
            Id = Guid.NewGuid(), GanoKaydiId = record.Id, KosulKumesiId = set.Id,
            KuralKodu = rule.KuralKodu, SonucKodu = GanoSonucKodu.Normal,
            Renk = GanoSonucRengi.Yesil, KontrolEdenKullaniciId = user.Id
        };
        context.AddRange(record, set, rule, result);
        await context.SaveChangesAsync();
        var nullError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE GanoKontrolSonuclari SET Renk = NULL WHERE Id = {result.Id}"));
        Assert.Equal(547, nullError.Number);
        var colorError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE GanoKontrolSonuclari SET SonucKodu = 4 WHERE Id = {result.Id}"));
        Assert.Equal(547, colorError.Number);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE GanoKontrolSonuclari SET SonucKodu = 4, Renk = NULL WHERE Id = {result.Id}");
    });

    [SqlServerFact]
    public Task DersKalemiFarkliListeDonemineBaglanamaz() => Veritabaninda(async context =>
    {
        var (user, program, period) = await TemelKayitlar(context);
        var otherPeriod = DonemKaydi(2001);
        var template = new DersSablonu
        {
            Id = Guid.NewGuid(), Tur = program.Tur, HedefBolum = program.HedefBolum,
            KaynakAnaDal = program.KaynakAnaDal, Ad = "Test şablonu", OlusturanKullaniciId = user.Id
        };
        var course = new Ders
        {
            Id = Guid.NewGuid(), Tur = program.Tur, HedefBolum = program.HedefBolum,
            KaynakAnaDal = program.KaynakAnaDal, Kod = "TEST001", Ad = "Test dersi", Akts = 5
        };
        var member = new SablonDersi
        {
            SablonId = template.Id, DersId = course.Id, MufredatYariyili = 1, Tur = DersTuru.Zorunlu
        };
        var opening = new SablonDonemDersi
        {
            SablonId = template.Id, DonemId = period.Id, DersId = course.Id, SecimeAcikMi = true
        };
        var otherOpening = new SablonDonemDersi
        {
            SablonId = template.Id, DonemId = otherPeriod.Id, DersId = course.Id, SecimeAcikMi = true
        };
        var list = new DersSecimi
        {
            Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = period.Id,
            SablonId = template.Id, GonderenKullaniciId = user.Id, GonderimAni = DateTimeOffset.UtcNow
        };
        var item = new DersSecimKalemi
        {
            Id = Guid.NewGuid(), ListeId = list.Id, ProgramId = program.Id, DonemId = period.Id,
            SablonId = template.Id, DersId = course.Id, DersKoduKopyasi = course.Kod,
            DersAdiKopyasi = course.Ad, AktsKopyasi = course.Akts, EkleyenKullaniciId = user.Id
        };
        context.AddRange(otherPeriod, template, course, member, opening, otherOpening, list, item);
        await context.SaveChangesAsync();
        var periodError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE DersSecimKalemleri SET DonemId = {otherPeriod.Id} WHERE Id = {item.Id}"));
        Assert.Equal(547, periodError.Number);
        var approvalError = await Assert.ThrowsAsync<SqlException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE DersSecimleri SET Durum = 2 WHERE Id = {list.Id}"));
        Assert.Equal(547, approvalError.Number);
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE DersSecimleri SET Durum = 2, OnaylayanKullaniciId = {user.Id}, OnayAni = {DateTimeOffset.UtcNow} WHERE Id = {list.Id}");
    });

    [SqlServerFact]
    public Task EskiRowVersionIleDegisiklikReddedilir() => Veritabaninda(async context =>
    {
        var period = DonemKaydi();
        context.Add(period);
        await context.SaveChangesAsync();
        var oldVersion = period.RowVersion.ToArray();
        period.Ad = "Birinci düzenleme";
        await context.SaveChangesAsync();
        Assert.False(oldVersion.SequenceEqual(period.RowVersion));
        context.Entry(period).Property(p => p.RowVersion).OriginalValue = oldVersion;
        period.Ad = "Eski veriden düzenleme";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());
    });
}
