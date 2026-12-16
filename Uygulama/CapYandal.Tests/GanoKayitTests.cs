using System.Data;
using System.Net;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class GanoGirisTests
{
    [Theory]
    [InlineData("2026 Bahar", true, 2026, AkademikYariyil.Bahar)]
    [InlineData("2026 Güz", true, 2026, AkademikYariyil.Guz)]
    [InlineData("2026 Yaz", false, 0, AkademikYariyil.Guz)]
    [InlineData("2026-2027 Güz", false, 0, AkademikYariyil.Guz)]
    public void GanoDonemSecimi(string text, bool valid, int year, AkademikYariyil semester)
    {
        Assert.Equal(valid, GanoKayitServisi.DonemiOku(text, out var y, out var s));
        if (valid) { Assert.Equal(year, y); Assert.Equal(semester, s); }
    }

    [Theory]
    [InlineData("0", true)] [InlineData("4.00", true)] [InlineData("2,81", true)]
    [InlineData("", true)] [InlineData("-1", false)] [InlineData("4.01", false)]
    [InlineData("2.811", false)] [InlineData("1e0", false)]
    public void GanoSinirlari(string value, bool valid) => Assert.Equal(valid, GanoKayitServisi.GanoyuOku(value, out _));

    [Theory]
    [InlineData(2025, AkademikYariyil.Bahar, "2026 Güz")]
    [InlineData(2026, AkademikYariyil.Guz, "2027 Bahar")]
    [InlineData(2036, AkademikYariyil.Guz, "2037 Bahar")]
    [InlineData(9998, AkademikYariyil.Guz, null)]
    public void SiradakiDonem(int year, AkademikYariyil semester, string? expected) =>
        Assert.Equal(expected, GanoKayitServisi.SonrakiDonem(year, semester));
}

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Gano_BilinenIlkKabulDonemiSari_BilinmeyenGecmisNotr()
    {
        foreach (var known in new[] { true, false })
        {
            await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
            var student = await DavetOgrencisiEkle(fixture);
            using var scope = fixture.Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var program = await db.OgrenciProgramlari.SingleAsync(x => x.OgrenciId == student.Id);
            program.KabulAkademikYilBaslangici = known ? 2026 : null;
            program.KabulYariyili = known ? AkademikYariyil.Guz : null;
            await db.SaveChangesAsync();
            var rules = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Gano.AkademikKosulServisi>();
            var saved = await rules.KaydetAsync(fixture.User.Id, new(OgrenciProgramTuru.Cap, null,
                [new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.DusmeHakki, 2.72m, 2.50m, 1, "ÇAP devam koşulu") ]));
            Assert.Equal(CapYandal.Web.Services.Gano.AkademikKosulDurumu.Basarili, saved.Durum);
            var result = await scope.ServiceProvider.GetRequiredService<GanoKayitServisi>().KaydetAsync(fixture.User.Id,
                new() { ProgramId = program.Id, Donem = "2026 Güz", AnaDalGano = "2.60", AnaDalKaynak = "Test transkripti" });
            Assert.Equal(GanoKayitSonucu.Basarili, result);
            var output = await db.GanoKontrolSonuclari.SingleAsync(x => x.GanoKopyasi == 2.60m);
            Assert.Equal(known ? GanoSonucKodu.Istisna : GanoSonucKodu.BelirsizGecmisEksik, output.SonucKodu);
            Assert.Equal(known ? GanoSonucRengi.Sari : (GanoSonucRengi?)null, output.Renk);
        }
    }

    [SqlServerFact]
    public async Task Gano_YazmaYetkisiVeGecersizGirisKayitUretmez()
    {
        foreach (var role in new[] { UygulamaRolleri.Ogrenci, UygulamaRolleri.BolumBaskani, "PersonelYetkilisi" })
        {
            await using var fixture = await Fixture.Create(role, isolationLevel: IsolationLevel.Serializable);
            await fixture.Login();
            if (role == "PersonelYetkilisi")
            {
                var blocked = await fixture.Post("/Gano/Kaydet", new Dictionary<string, string>(), "/Hesap/Giris");
                Assert.Equal(HttpStatusCode.Found, blocked.StatusCode);
                Assert.Contains("/Hesap/Giris", blocked.Headers.Location!.ToString());
                continue;
            }
            var response = await fixture.Post("/Gano/Kaydet", new Dictionary<string, string>
            { ["ProgramId"] = Guid.NewGuid().ToString(), ["Donem"] = "2026 Güz", ["ProgramGano"] = "3" }, "/Hesap/ParolaDegistir");
            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            Assert.Contains("/Hesap/Yetkisiz", response.Headers.Location?.OriginalString);
        }
        await using var coordinator = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(coordinator);
        using var scope = coordinator.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        foreach (var invalid in new[] { "4.01", "2.811", "-1", "" })
            Assert.Equal(GanoKayitSonucu.Gecersiz, await service.KaydetAsync(coordinator.User.Id,
                new() { ProgramId = program.Id, Donem = "2038 Güz", ProgramGano = invalid }));
        Assert.False(await db.GanoKontrolKayitlari.AnyAsync(g => g.ProgramId == program.Id));
    }

    [SqlServerFact]
    public async Task Gano_HttpKayitDuzenlemeCsrfVeGecmis()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        await fixture.Login();
        var detail = $"/Panel/OgrenciAyrintisi?id={program.Id}";
        var fields = new Dictionary<string, string> { ["ProgramId"] = program.Id.ToString(), ["Donem"] = "2029 Bahar", ["AnaDalGano"] = "0", ["AnaDalKaynak"] = "Sentetik transkript", ["ProgramGano"] = "4.00" };
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Gano/Kaydet", new FormUrlEncodedContent(fields))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/Gano/Kaydet", fields, detail)).StatusCode);
        db.ChangeTracker.Clear();
        var period = await db.Donemler.SingleAsync(d => d.AkademikYilBaslangici == 2028 && d.Yariyil == AkademikYariyil.Bahar);
        Assert.Null(period.BaslangicTarihi); Assert.Null(period.BitisTarihi); Assert.False(period.IslemDonemiMi);
        var records = await db.GanoKontrolKayitlari.Where(g => g.ProgramId == program.Id).ToListAsync();
        Assert.Equal(2, records.Count);
        var ana = records.Single(g => g.Kapsam == GanoKapsami.AnaDal);
        var cap = records.Single(g => g.Kapsam == GanoKapsami.Cap);
        Assert.Equal(0m, ana.Gano); Assert.Equal(4m, cap.Gano);
        Assert.Equal(HttpStatusCode.Conflict, (await fixture.Post("/Gano/Kaydet", fields, detail)).StatusCode);
        fields["AnaDalSurum"] = Convert.ToBase64String(ana.RowVersion);
        fields["ProgramSurum"] = Convert.ToBase64String(cap.RowVersion);
        var stale = fields["ProgramSurum"];
        fields["ProgramGano"] = "2.81";
        fields["Gerekce"] = "Sentetik transkript düzeltmesi";
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/Gano/Kaydet", fields, detail)).StatusCode);
        db.ChangeTracker.Clear();
        var edited = await db.GanoKontrolKayitlari.SingleAsync(g => g.Id == cap.Id);
        Assert.Equal(2.81m, edited.Gano); Assert.Equal(fixture.User.Id, edited.DuzeltenKullaniciId);
        Assert.Equal(cap.GirenKullaniciId, edited.GirenKullaniciId);
        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(a => a.VarlikAnahtari == cap.Id.ToString() && a.Islem == "GanoDuzenle"));
        Assert.Equal(HttpStatusCode.Conflict, (await fixture.Post("/Gano/Kaydet", fields, detail)).StatusCode);
        Assert.NotEqual(stale, Convert.ToBase64String(edited.RowVersion));
        var html = await (await fixture.Client.GetAsync(detail)).Content.ReadAsStringAsync();
        Assert.Contains("2029 Bahar", html); Assert.Contains("2,81", html);
        Assert.Contains("data-next-period=\"2029 G", html);
        Assert.DoesNotContain("GANO ekleme ve eski kaydı düzenleme henüz", html);
    }

    [SqlServerFact]
    public async Task Gano_EskiTarihVeAralikDisiKayitKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        var period = new Donem { Id = Guid.NewGuid(), AkademikYilBaslangici = 2019, Yariyil = AkademikYariyil.Guz,
            Ad = "2019 Güz", Kod = Guid.NewGuid().ToString(), BaslangicTarihi = new(2019, 9, 1), BitisTarihi = new(2020, 1, 15) };
        var record = new GanoKontrolKaydi { Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = period.Id,
            Kapsam = GanoKapsami.Cap, Gano = 2m, GirenKullaniciId = fixture.User.Id, DegisiklikAni = DateTimeOffset.UtcNow };
        db.Add(period); db.Add(record); await db.SaveChangesAsync();
        Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id, new() { ProgramId = program.Id,
            Donem = "2019 Güz", ProgramGano = "3", Gerekce = "Sentetik eski transkript düzeltmesi", ProgramSurum = Convert.ToBase64String(record.RowVersion) }));
        Assert.Equal(new DateOnly(2019, 9, 1), period.BaslangicTarihi); Assert.Equal(new DateOnly(2020, 1, 15), period.BitisTarihi);
        Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id, new() { ProgramId = program.Id, Donem = "2018 Bahar", ProgramGano = "3" }));
        Assert.Equal(GanoKayitSonucu.Bulunamadi, await service.KaydetAsync(fixture.User.Id, new() { ProgramId = Guid.NewGuid(), Donem = "2026 Güz", ProgramGano = "3" }));
        Assert.Equal(GanoKayitSonucu.IzinYok, await service.KaydetAsync(student.Id, new() { ProgramId = program.Id, Donem = "2026 Güz", ProgramGano = "3" }));
    }

    [SqlServerFact]
    public async Task Gano_UzakYilVeAyniTakvimYilindaIkiDonem()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        foreach (var term in new[] { "2037 Bahar", "2037 Güz" })
            Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id,
                new() { ProgramId = program.Id, Donem = term, ProgramGano = "3" }));
        Assert.Equal(2, await db.GanoKontrolKayitlari.CountAsync(g => g.ProgramId == program.Id));
        Assert.True(await db.Donemler.AnyAsync(d => d.AkademikYilBaslangici == 2036 && d.Yariyil == AkademikYariyil.Bahar));
        Assert.True(await db.Donemler.AnyAsync(d => d.AkademikYilBaslangici == 2037 && d.Yariyil == AkademikYariyil.Guz));
    }
}
