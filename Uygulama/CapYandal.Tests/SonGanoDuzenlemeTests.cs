using System.Data;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Gorusme_IletisimEpostasiDegisir_HesapAdresiDegismez()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var original = await db.Users.AsNoTracking().Where(u => u.Id == fixture.User.Id).Select(u => u.Email).SingleAsync();
        var service = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Hesap.GorusmeBilgisiServisi>();
        var saved = await service.KaydetAsync(fixture.User.Id, new("A Blok", "204", [], null) { IletisimEpostasi = "iletisim@example.edu.tr" });
        Assert.Equal(200, saved.Durum);
        Assert.Equal("iletisim@example.edu.tr", (await service.OkuAsync(fixture.User.Id, sohbetAdresi: true)).Single(p => p.KullaniciId == fixture.User.Id).IletisimEpostasi);
        Assert.Equal(original, await db.Users.Where(u => u.Id == fixture.User.Id).Select(u => u.Email).SingleAsync());
        Assert.Equal(400, (await service.KaydetAsync(fixture.User.Id, new("", "", [], saved.Surum) { IletisimEpostasi = "adres-degil" })).Durum);
        Assert.Equal(409, (await service.KaydetAsync(fixture.User.Id, new("", "", [], null) { IletisimEpostasi = "baska@example.edu.tr" })).Durum);
    }

    [SqlServerFact]
    public async Task Gano_EskiBaharDuzeltilinceKendiRengiVeSonrakiDusmeHakkiGuncellenir()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        program.KabulAkademikYilBaslangici = 2024; program.KabulYariyili = AkademikYariyil.Guz;
        await db.SaveChangesAsync();
        var rules = scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>();
        Assert.Equal(AkademikKosulDurumu.Basarili, (await rules.KaydetAsync(fixture.User.Id,
            new(OgrenciProgramTuru.Cap, null, [new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam,
                GanoKontrolTuru.DusmeHakki, 2.72m, 2.50m, 1, "Sentetik tek toplam düşüş hakkı")]))).Durum);
        var service = scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        foreach (var period in new[] { "2024 Güz", "2025 Bahar", "2025 Güz", "2026 Bahar", "2026 Güz" })
            Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id,
                new() { ProgramId = program.Id, Donem = period, AnaDalGano = period == "2026 Güz" ? "2.60" : "3.20", AnaDalKaynak = "Sentetik transkript" }));
        async Task<GanoKontrolKaydi> Row(int year, AkademikYariyil semester) => await (
            from g in db.GanoKontrolKayitlari join d in db.Donemler on g.DonemId equals d.Id
            where g.ProgramId == program.Id && g.Kapsam == GanoKapsami.AnaDal && d.AkademikYilBaslangici == year && d.Yariyil == semester select g).SingleAsync();
        async Task<GanoSonucRengi?> Color(GanoKontrolKaydi row) => await db.GanoKontrolSonuclari
            .Where(s => s.GanoKaydiId == row.Id).OrderByDescending(s => s.RevizyonNo).Select(s => s.Renk).FirstAsync();
        var old = await Row(2024, AkademikYariyil.Bahar); var last = await Row(2026, AkademikYariyil.Guz);
        Assert.Equal(GanoSonucRengi.Sari, await Color(last));
        foreach (var (value, expectedOld, expectedLast) in new[] {
            ("2.20", GanoSonucRengi.Kirmizi, GanoSonucRengi.Kirmizi),
            ("3.20", GanoSonucRengi.Yesil, GanoSonucRengi.Sari) })
        {
            await db.Entry(old).ReloadAsync();
            Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id,
                new() { ProgramId = program.Id, Donem = "2025 Bahar", AnaDalGano = value,
                    AnaDalKaynak = "Sentetik transkript", AnaDalSurum = Convert.ToBase64String(old.RowVersion), Gerekce = "Sentetik geçmiş düzeltmesi" }));
            Assert.Equal(expectedOld, await Color(old)); Assert.Equal(expectedLast, await Color(last));
        }
    }
}
