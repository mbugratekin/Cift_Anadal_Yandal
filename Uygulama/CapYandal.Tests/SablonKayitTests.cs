using System.Data;
using System.Net;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Dersler;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class SablonGirdiTests
{
    [Theory]
    [InlineData("3301156", true)] [InlineData("3311156", true)] [InlineData("3321156", true)]
    [InlineData("330115", false)] [InlineData("33011566", false)] [InlineData("330A156", false)]
    public void DersKopyasiSabitKodOnekineBagliDegildir(string code, bool valid)
    {
        var templateId = Guid.NewGuid();
        var row = new SablonDersi
        {
            SablonId = templateId, DersId = Guid.NewGuid(), EtkinMi = true,
            Kod = code, Ad = "Sentetik ders", Akts = 4m, Kredi = 3m,
            MufredatYariyili = 1, Tur = DersTuru.Zorunlu
        };
        Assert.Equal(valid, DersSnapshotKurali.Olustur(row, templateId, out var snapshot));
        if (valid) Assert.Equal(code, snapshot!.Kod);
        else Assert.Null(snapshot);
    }

    [Theory]
    [InlineData("3311101", true)] [InlineData("3301101", true)] [InlineData("3321101", true)] [InlineData("00123", false)]
    [InlineData("331110", false)] [InlineData("33111011", false)] [InlineData("3310000", true)]
    [InlineData("BLM101", false)] [InlineData("123-45", false)]
    [InlineData("12.5", false)] [InlineData("١٢٣", false)]
    public void KodYalnizRakam(string code, bool valid) =>
        Assert.Equal(valid, SablonKayitServisi.GirdiGecerli(new() { SablonId = Guid.NewGuid(), Dersler = [Row(code)] }));
    [Theory]
    [InlineData("0", true)] [InlineData("5,25", true)] [InlineData("9999.99", true)]
    [InlineData("-1", false)] [InlineData("5.123", false)] [InlineData("1e2", false)] [InlineData("10000", false)]
    public void AktsSinirlari(string text, bool valid) => Assert.Equal(valid, SablonKayitServisi.AktsOku(text, out _));

    [Fact]
    public void KodTekrariVeEksikAlanReddedilir()
    {
        var model = new SablonKaydetModeli { SablonId = Guid.NewGuid(), Dersler = [Row("3311101"), Row("3311101")] };
        Assert.False(SablonKayitServisi.GirdiGecerli(model));
        model.Dersler.RemoveAt(1); Assert.True(SablonKayitServisi.GirdiGecerli(model));
        model.Dersler[0].Ad = ""; Assert.False(SablonKayitServisi.GirdiGecerli(model));
    }
    [Theory]
    [InlineData(null, true)] [InlineData(" ", true)] [InlineData("0", true)]
    [InlineData("3,5", true)] [InlineData("9999.99", true)] [InlineData("9999,99", true)]
    [InlineData("10000", false)] [InlineData("1.234", false)] [InlineData("-1", false)] [InlineData("abc", false)]
    public void KrediSinirlari(string? text, bool valid)
    {
        Assert.Equal(valid, SablonKayitServisi.KrediOku(text, out var value));
        if (string.IsNullOrWhiteSpace(text)) Assert.Null(value);
        var row = Row("3311101"); row.Kredi = text;
        Assert.Equal(valid, SablonKayitServisi.GirdiGecerli(new() { SablonId = Guid.NewGuid(), Dersler = [row] }));
    }
    [Theory]
    [InlineData(0, false)] [InlineData(1, true)] [InlineData(8, true)] [InlineData(9, false)]
    public void PlanYariyiliBirdenSekizeKadar(int semester, bool valid)
    {
        var row = Row("3311101"); row.MufredatYariyili = semester;
        Assert.Equal(valid, SablonKayitServisi.GirdiGecerli(new() { SablonId = Guid.NewGuid(), Dersler = [row] }));
    }

    [Theory]
    [InlineData(null, true, null)]
    [InlineData("", true, null)]
    [InlineData("   ", true, null)]
    [InlineData("2026 Müfredatı", true, "2026 Müfredatı")]
    [InlineData("  2026   Müfredatı  ", true, "2026 Müfredatı")]
    [InlineData("ÇAP - Elektrik 1", true, "ÇAP - Elektrik 1")]
    public void MufredatAdiDogrulamaVeNormalizasyon(string? text, bool valid, string? expected)
    {
        Assert.Equal(valid, SablonKayitServisi.MufredatAdiOku(text, out var name));
        if (valid) Assert.Equal(expected, name);
        var model = new SablonKaydetModeli { SablonId = Guid.NewGuid(), Dersler = [Row("3311101")], MufredatAdi = text };
        Assert.Equal(valid, SablonKayitServisi.GirdiGecerli(model));
    }

    [Fact]
    public void MufredatAdiYuzKarakteriAsamaz()
    {
        var over100 = new string('A', 101);
        Assert.False(SablonKayitServisi.MufredatAdiOku(over100, out _));
        var model = new SablonKaydetModeli { SablonId = Guid.NewGuid(), Dersler = [Row("3311101")], MufredatAdi = over100 };
        Assert.False(SablonKayitServisi.GirdiGecerli(model));
    }
    private static SablonDersGirdisi Row(string code) => new() { Kod = code, Ad = "Yapay ders", Akts = "5", MufredatYariyili = 1, Tur = 3 };
}

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Sablon_YeniBolumVeTekEtkinSablon()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var source = "Yapay yeni bölüm " + Guid.NewGuid().ToString("N");
        Assert.Equal(SablonKayitSonucu.Basarili, await service.EkleAsync(fixture.User.Id, new() { Tur = 1, KaynakAnaDal = " " + source + " " }));
        var template = await db.DersSablonlari.SingleAsync(t => t.KaynakAnaDal == source);
        Assert.Equal("Bilgisayar Mühendisliği", template.HedefBolum); Assert.True(template.EtkinMi);
        Assert.Equal(fixture.User.Id, template.OlusturanKullaniciId); Assert.NotEqual(default, template.OlusturulmaAni);
        Assert.Equal(SablonKayitSonucu.Cakisma, await service.EkleAsync(fixture.User.Id, new() { Tur = 1, KaynakAnaDal = source }));
        Assert.Equal(SablonKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, new() { Tur = 1, KaynakAnaDal = " " }));
        Assert.Equal(SablonKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, new() { Tur = 2, KaynakAnaDal = source }));
        Assert.Equal(SablonKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, new() { Tur = 3 }));
        Assert.Equal(1, await db.DersSablonlari.CountAsync(t => t.KaynakAnaDal == source));
        var audit = await db.DegisiklikGecmisi.SingleAsync(a => a.VarlikAnahtari == template.Id.ToString());
        Assert.Equal("SablonEkle", audit.Islem); Assert.Equal("null", audit.OncekiDeger);
    }

    [SqlServerFact]
    public async Task Sablon_PasiflestirGecmisKorunurYenidenAcmaVeSurum()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var (template, _, row, snapshot) = await SablonOrnegi(fixture, db);
        var old = Convert.ToBase64String(template.RowVersion);
        Assert.Equal(SablonKayitSonucu.Basarili, await service.DurumAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = old, EtkinMi = false }));
        db.ChangeTracker.Clear();
        var current = await db.DersSablonlari.SingleAsync(t => t.Id == template.Id);
        Assert.False(current.EtkinMi);
        Assert.True((await db.SablonDersleri.SingleAsync(r => r.SablonId == template.Id && r.DersId == row.DersId)).EtkinMi);
        Assert.False((await db.SablonDonemDersleri.SingleAsync(r => r.SablonId == template.Id)).SecimeAcikMi);
        Assert.Equal("Örnek ders", (await db.DersSecimKalemleri.SingleAsync(r => r.Id == snapshot.Id)).DersAdiKopyasi);
        Assert.True((await db.OgrenciProgramlari.SingleAsync()).AktifMi);
        Assert.Equal(SablonKayitSonucu.Cakisma, await service.DurumAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = old, EtkinMi = true }));
        var latest = Convert.ToBase64String(current.RowVersion);
        Assert.Equal(SablonKayitSonucu.Basarili, await service.DurumAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = latest, EtkinMi = true }));
        Assert.False((await db.SablonDonemDersleri.SingleAsync(r => r.SablonId == template.Id)).SecimeAcikMi);
        Assert.Equal(2, await db.DegisiklikGecmisi.CountAsync(a => a.VarlikAnahtari == template.Id.ToString()));
    }

    [SqlServerFact]
    public async Task Sablon_MufredatlarBirlikteKullanilirNumaraTekrarKullanilmaz()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var (template, _, _, _) = await SablonOrnegi(fixture, db);
        var programId = (await db.OgrenciProgramlari.SingleAsync()).Id;
        Assert.Equal(SablonKayitSonucu.Basarili, await service.DurumAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = Convert.ToBase64String(template.RowVersion), EtkinMi = false }));
        var version = Convert.ToBase64String(template.RowVersion);
        Assert.Equal(SablonKayitSonucu.Cakisma, await service.EkleAsync(fixture.User.Id, new() { Tur = (int)template.Tur, KaynakAnaDal = template.KaynakAnaDal }));
        Assert.Equal(SablonKayitSonucu.Basarili, await service.EkleAsync(fixture.User.Id, new() { Tur = (int)template.Tur, KaynakAnaDal = template.KaynakAnaDal, MufredatNo = 2 }));
        Assert.Equal(SablonKayitSonucu.Basarili, await service.DurumAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = version, EtkinMi = true }));
        Assert.Equal(2, await db.DersSablonlari.CountAsync(t => t.EtkinMi && t.Tur == template.Tur && t.KaynakAnaDal == template.KaynakAnaDal));
        Assert.Equal(2, await db.DersSablonlari.CountAsync(t => t.Tur == template.Tur && t.KaynakAnaDal == template.KaynakAnaDal));
        Assert.Equal(template.Id, (await db.OgrenciProgramlari.AsNoTracking().SingleAsync(p => p.Id == programId)).MufredatSablonId);
    }

    [SqlServerFact]
    public async Task Mufredat_YanlisKapsamVeEksikAtamaHesapOlusturmaz()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var templateId = await KayitMufredatiEkle(fixture, OgrenciProgramTuru.Cap);
        var service = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Ogrenci.OgrenciKayitServisi>();
        var model = new OgrenciKayitModel { OgrenciNo = "000000014", Ad = "Yapay", Soyad = "Öğrenci",
            KurumsalEposta = "yapay@selcuk.edu.tr", KaynakAnaDal = "Başka bölüm", Tur = OgrenciProgramTuru.Cap,
            MufredatSablonId = templateId,
            KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz };
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, model));
        model.KaynakAnaDal = "Test ana dalı"; model.Tur = OgrenciProgramTuru.YanDal;
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, model));
        model.Tur = OgrenciProgramTuru.Cap; model.MufredatSablonId = null;
        model.KabulAkademikYilBaslangici = 2019; // İlk mevcut müfredat 2020; otomatik atanabilecek sürüm yok.
        Assert.Equal(CapYandal.Web.Services.Ogrenci.OgrenciKayitSonucu.Gecersiz, await service.EkleAsync(fixture.User.Id, model));
        Assert.False(await db.Users.AnyAsync(u => u.OgrenciNo == model.OgrenciNo));
    }

    [SqlServerFact]
    public async Task Sablon_YonetimHttpCsrfVeBeyazTablo()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await fixture.Login();
        var source = "Yapay HTTP bölüm " + Guid.NewGuid().ToString("N");
        var fields = new Dictionary<string, string> { ["Tur"] = "1", ["KaynakAnaDal"] = source, ["MufredatAdi"] = "Sentetik HTTP müfredatı" };
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Sablon/Ekle", new FormUrlEncodedContent(fields))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/Sablon/Ekle", fields, "/Panel/Dokumanlar")).StatusCode);
        var template = await db.DersSablonlari.SingleAsync(t => t.KaynakAnaDal == source);
        var academic = await fixture.Client.GetAsync("/Panel/AkademikKosullar");
        Assert.Equal(HttpStatusCode.OK, academic.StatusCode);
        var academicHtml = WebUtility.HtmlDecode(await academic.Content.ReadAsStringAsync());
        Assert.Contains("Sentetik HTTP müfredatı", academicHtml);
        Assert.DoesNotContain("İsmini düzenle", academicHtml);
        Assert.DoesNotContain("/Sablon/AdDegistir", academicHtml);
        var state = new Dictionary<string, string> { ["SablonId"] = template.Id.ToString(), ["Surum"] = Convert.ToBase64String(template.RowVersion), ["EtkinMi"] = "false" };
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Sablon/Durum", new FormUrlEncodedContent(state))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/Sablon/Durum", state, "/Panel/Dokumanlar")).StatusCode);
        var html = WebUtility.HtmlDecode(await (await fixture.Client.GetAsync("/Panel/Dokumanlar")).Content.ReadAsStringAsync());
        Assert.DoesNotContain("template-management-table", html); Assert.DoesNotContain("template-create", html);
        Assert.False((await db.DersSablonlari.AsNoTracking().SingleAsync(t => t.Id == template.Id)).EtkinMi);
        Assert.DoesNotContain($"data-template-id=\"{template.Id}\"", html);
    }

    private static async Task<(DersSablonu Template, Ders Course, SablonDersi Row, DersSecimKalemi Snapshot)> SablonOrnegi(Fixture fixture, AppDbContext db)
    {
        var student = await DavetOgrencisiEkle(fixture);
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        // Katalog düzenleme testinin tek dersli, bağımsız şablonu; davet için hazırlanan ortak müfredat korunur.
        var source = "Yalıtılmış katalog " + Guid.NewGuid().ToString("N");
        var template = new DersSablonu { Id = Guid.NewGuid(), Ad = source, KaynakAnaDal = source,
            Tur = program.Tur, HedefBolum = program.HedefBolum, MufredatNo = 1,
            OlusturanKullaniciId = fixture.User.Id };
        db.DersSablonlari.Add(template);
        program.MufredatSablonId = template.Id; program.KaynakAnaDal = source;
        var course = new Ders { Id = Guid.NewGuid(), Tur = template.Tur, HedefBolum = template.HedefBolum,
            KaynakAnaDal = template.KaynakAnaDal, Kod = "3311101", Ad = "Örnek ders", Akts = 5 };
        var row = new SablonDersi { SablonId = template.Id, DersId = course.Id, MufredatYariyili = 1, Tur = DersTuru.Zorunlu,
            Kod = course.Kod, Ad = course.Ad, Akts = course.Akts };
        var period = new Donem { Id = Guid.NewGuid(), AkademikYilBaslangici = 2042, Yariyil = AkademikYariyil.Guz,
            Ad = "2042 Güz", Kod = Guid.NewGuid().ToString() };
        var opening = new SablonDonemDersi { SablonId = template.Id, DersId = course.Id, DonemId = period.Id, SecimeAcikMi = true };
        var selection = new DersSecimi { Id = Guid.NewGuid(), ProgramId = program.Id, DonemId = period.Id, SablonId = template.Id,
            GonderenKullaniciId = student.Id, GonderimAni = DateTimeOffset.UtcNow };
        var snapshot = new DersSecimKalemi { Id = Guid.NewGuid(), ListeId = selection.Id, ProgramId = program.Id, DonemId = period.Id,
            SablonId = template.Id, DersId = course.Id, DersKoduKopyasi = course.Kod, DersAdiKopyasi = course.Ad,
            AktsKopyasi = course.Akts, EkleyenKullaniciId = student.Id, EklenmeAni = DateTimeOffset.UtcNow };
        db.AddRange(course, row, period, opening, selection, snapshot); await db.SaveChangesAsync();
        return (template, course, row, snapshot);
    }

    private static SablonDersGirdisi SablonInput(SablonDersi row, string? code = null) => new()
    { DersId = row.DersId, Kod = code ?? row.Kod, Ad = row.Ad, Akts = "5", MufredatYariyili = row.MufredatYariyili, Tur = (int)row.Tur };

    [SqlServerFact]
    public async Task Sablon_IsolateDuzenlemeGonderiVeKatalogKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var (template, course, row, snapshot) = await SablonOrnegi(fixture, db);
        var other = new DersSablonu { Id = Guid.NewGuid(), Ad = "Eski örnek şablon", EtkinMi = false, Tur = template.Tur, MufredatNo = 2,
            HedefBolum = template.HedefBolum, KaynakAnaDal = template.KaynakAnaDal, OlusturanKullaniciId = fixture.User.Id };
        var otherRow = new SablonDersi { SablonId = other.Id, DersId = course.Id, MufredatYariyili = 1, Tur = DersTuru.Zorunlu,
            Kod = row.Kod, Ad = row.Ad, Akts = row.Akts };
        db.AddRange(other, otherRow); await db.SaveChangesAsync();
        var request = new SablonKaydetModeli { SablonId = template.Id, Surum = Convert.ToBase64String(template.RowVersion), Dersler = [SablonInput(row, "3311201")] };
        request.Dersler[0].Ad = "Güncel şablon dersi"; request.Dersler[0].Akts = "6,25"; request.Dersler[0].Kredi = "3,5";
        Assert.Equal(SablonKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id, request));
        db.ChangeTracker.Clear();
        var edited = await db.SablonDersleri.SingleAsync(r => r.SablonId == template.Id);
        Assert.Equal("3311201", edited.Kod); Assert.Equal(6.25m, edited.Akts);
        Assert.Equal(3.5m, edited.Kredi);
        Assert.Null((await db.SablonDersleri.SingleAsync(r => r.SablonId == other.Id)).Kredi);
        Assert.Equal("Örnek ders", (await db.Dersler.SingleAsync(d => d.Id == course.Id)).Ad);
        Assert.Equal("3311101", (await db.SablonDersleri.SingleAsync(r => r.SablonId == other.Id)).Kod);
        var saved = await db.DersSecimKalemleri.SingleAsync(s => s.Id == snapshot.Id);
        Assert.Equal("3311101", saved.DersKoduKopyasi); Assert.Equal(5m, saved.AktsKopyasi);
        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(a => a.VarlikAnahtari == template.Id.ToString() && a.Islem == "SablonDuzenle"));
        Assert.Equal(SablonKayitSonucu.Cakisma, await service.KaydetAsync(fixture.User.Id, request));
        var audit = await db.DegisiklikGecmisi.SingleAsync(a => a.VarlikAnahtari == template.Id.ToString() && a.Islem == "SablonDuzenle");
        Assert.Contains("\"Kredi\":3.5", audit.YeniDeger);
        var clear = SablonInput(edited, edited.Kod); clear.Kredi = " ";
        Assert.Equal(SablonKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = Convert.ToBase64String((await db.DersSablonlari.SingleAsync(t => t.Id == template.Id)).RowVersion), Dersler = [clear] }));
        Assert.Null((await db.SablonDersleri.SingleAsync(r => r.SablonId == template.Id)).Kredi);
    }

    [SqlServerFact]
    public async Task Sablon_EksikFormVeAraHataAtomikGeriAlinir()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var (template, _, row, _) = await SablonOrnegi(fixture, db);
        var version = Convert.ToBase64String(template.RowVersion);
        Assert.Equal(SablonKayitSonucu.Cakisma, await service.KaydetAsync(fixture.User.Id,
            new() { SablonId = template.Id, Surum = version }));
        var request = new SablonKaydetModeli { SablonId = template.Id, Surum = version, Dersler = [SablonInput(row, "3311999"),
            new() { Kod = "3311101", Ad = "Yeni örnek", Akts = "5", MufredatYariyili = 1, Tur = 3 }] };
        Assert.Equal(SablonKayitSonucu.Gecersiz, await service.KaydetAsync(fixture.User.Id, request));
        var saved = await db.SablonDersleri.SingleAsync(r => r.SablonId == template.Id);
        Assert.True(saved.EtkinMi); Assert.Equal("3311101", saved.Kod);
        Assert.Equal(version, Convert.ToBase64String((await db.DersSablonlari.SingleAsync(t => t.Id == template.Id)).RowVersion));
        Assert.False(await db.DegisiklikGecmisi.AnyAsync(a => a.VarlikAnahtari == template.Id.ToString()));
    }

    [SqlServerFact]
    public async Task Sablon_CikarGeriEkleGecmisVeDonemAcikligi()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<SablonKayitServisi>();
        var (template, course, row, snapshot) = await SablonOrnegi(fixture, db);
        Assert.Equal(SablonKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id, new() { SablonId = template.Id,
            Surum = Convert.ToBase64String(template.RowVersion), Dersler = [new() { DersId = row.DersId, Cikar = true }] }));
        db.ChangeTracker.Clear();
        Assert.False((await db.SablonDersleri.SingleAsync(r => r.SablonId == template.Id)).EtkinMi);
        var current = await db.DersSablonlari.SingleAsync(t => t.Id == template.Id);
        Assert.Equal(SablonKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id, new() { SablonId = template.Id,
            Surum = Convert.ToBase64String(current.RowVersion), Dersler = [new() { Kod = course.Kod, Ad = "Tekrar örnek", Akts = "4", MufredatYariyili = 2, Tur = 1 }] }));
        Assert.Single(await db.SablonDersleri.Where(r => r.SablonId == template.Id).ToListAsync());
        Assert.False((await db.SablonDonemDersleri.SingleAsync(o => o.SablonId == template.Id)).SecimeAcikMi);
        Assert.Equal("Örnek ders", (await db.DersSecimKalemleri.SingleAsync(s => s.Id == snapshot.Id)).DersAdiKopyasi);
    }

    [SqlServerFact]
    public async Task Sablon_HttpCsrfYetkiVeGorunum()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (template, _, row, _) = await SablonOrnegi(fixture, db);
        await fixture.Login();
        var fields = new Dictionary<string, string> { ["SablonId"] = template.Id.ToString(), ["Surum"] = Convert.ToBase64String(template.RowVersion),
            ["Dersler[0].DersId"] = row.DersId.ToString(), ["Dersler[0].Kod"] = row.Kod!, ["Dersler[0].Ad"] = "HTTP örnek",
            ["Dersler[0].Akts"] = "5", ["Dersler[0].MufredatYariyili"] = "1", ["Dersler[0].Tur"] = "3" };
        Assert.Equal(HttpStatusCode.BadRequest, (await fixture.Client.PostAsync("/Sablon/Kaydet", new FormUrlEncodedContent(fields))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/Sablon/Kaydet", fields, "/Panel/Dokumanlar")).StatusCode);
        Assert.Contains("template-form", await (await fixture.Client.GetAsync("/Panel/Dokumanlar")).Content.ReadAsStringAsync());
    }

    [SqlServerFact]
    public async Task Sablon_OgrenciBaskanPersonelYazamaz()
    {
        foreach (var role in new[] { UygulamaRolleri.Ogrenci, UygulamaRolleri.BolumBaskani, "PersonelYetkilisi" })
        {
            await using var denied = await Fixture.Create(role, isolationLevel: IsolationLevel.Serializable);
            await denied.Login();
            if (role == "PersonelYetkilisi")
            {
                // Kaldırılmış dördüncü rol geçerli oturum oluşturamaz; anonim CSRF ile de panel açılmaz.
                var blocked = await denied.Post("/Sablon/Kaydet", new Dictionary<string, string>(), "/Hesap/Giris");
                Assert.Equal(HttpStatusCode.Found, blocked.StatusCode);
                Assert.Contains("/Hesap/Giris", blocked.Headers.Location!.ToString());
                continue;
            }
            var response = await denied.Post("/Sablon/Kaydet", new Dictionary<string, string> { ["SablonId"] = Guid.NewGuid().ToString() }, "/Hesap/ParolaDegistir");
            Assert.Equal(HttpStatusCode.Found, response.StatusCode); Assert.Contains("/Hesap/Yetkisiz", response.Headers.Location!.ToString());
            foreach (var path in new[] { "/Sablon/Ekle", "/Sablon/Durum" })
            {
                var managed = await denied.Post(path, new Dictionary<string, string> { ["Tur"] = "1", ["KaynakAnaDal"] = "Yapay bölüm" }, "/Hesap/ParolaDegistir");
                Assert.Equal(HttpStatusCode.Found, managed.StatusCode); Assert.Contains("/Hesap/Yetkisiz", managed.Headers.Location!.ToString());
            }
            if (role != "PersonelYetkilisi")
                Assert.DoesNotContain("template-form", await (await denied.Client.GetAsync("/Panel/Dokumanlar")).Content.ReadAsStringAsync());
        }
    }
}
