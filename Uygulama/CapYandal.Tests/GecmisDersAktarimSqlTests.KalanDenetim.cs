using CapYandal.Web.Data;
using CapYandal.Web.Models;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Dersler;
using CapYandal.Web.Services.Hesap;
using CapYandal.Web.Services.Sohbet;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    // Ek denetim matrisi — aynı kabul DB'sinde her çağrı ayrı kapsam; audit hatası iş verisini de geri alır.
    private static async Task KalanServisDenetimleri(ServiceProvider provider, IkinciSatirHatasi failure,
        Guid koordinator, Guid ogrenci, Guid baskan)
    {
        async Task<T> Islem<S, T>(Func<S, Task<T>> islem) where S : notnull
        { using var scope = provider.CreateScope(); return await islem(scope.ServiceProvider.GetRequiredService<S>()); }
        async Task<T> Oku<T>(Func<AppDbContext, Task<T>> sorgu)
        { using var scope = provider.CreateScope(); return await sorgu(scope.ServiceProvider.GetRequiredService<AppDbContext>()); }
        async Task Denetim(string islem, string hedef, string onceki, string yeni)
        {
            var kayit = await Oku(db => db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.Islem == islem && x.VarlikAnahtari == hedef));
            Assert.Equal(koordinator, kayit.YapanKullaniciId);
            Assert.True(kayit.IslemAni > DateTimeOffset.UtcNow.AddMinutes(-10));
            Assert.Contains(onceki, kayit.OncekiDeger ?? "null"); Assert.Contains(yeni, kayit.YeniDeger!);
        }
        var gorusme = new GorusmeGirdisi("A Blok", "204", [new(2, "14:00", "16:30")], null);
        Task<GorusmeCevabi> Gorusme(Guid kisi, GorusmeGirdisi model) => Islem<GorusmeBilgisiServisi, GorusmeCevabi>(s => s.KaydetAsync(kisi, model));
        Assert.Equal(403, (await Gorusme(ogrenci, gorusme)).Durum);
        Assert.Equal(403, (await Gorusme(baskan, gorusme)).Durum);
        Assert.Equal(400, (await Gorusme(koordinator, gorusme with { Araliklar = [new(2, "16:30", "14:00")] })).Durum);
        failure.EkAuditIslemi = "Kaydet";
        try { Assert.Equal(503, (await Gorusme(koordinator, gorusme)).Durum); }
        finally { failure.EkAuditIslemi = null; }
        Assert.False(await Oku(db => db.PersonelGorusmeBilgileri.AnyAsync(x => x.KullaniciId == koordinator)));
        var cevap = await Gorusme(koordinator, gorusme); Assert.Equal(200, cevap.Durum);
        Assert.Equal(409, (await Gorusme(koordinator, gorusme)).Durum);
        await Denetim("Kaydet", koordinator.ToString(), "null", "204");
        failure.EkAuditIslemi = "Kaydet";
        try { Assert.Equal(503, (await Gorusme(koordinator, gorusme with { Surum = cevap.Surum, Oda = "205" })).Durum); }
        finally { failure.EkAuditIslemi = null; }
        Assert.Equal("204", await Oku(db => db.PersonelGorusmeBilgileri.Where(x => x.KullaniciId == koordinator).Select(x => x.Oda).SingleAsync()));

        var kapi = new KayitKapisiModel { Yil = 2098, Yariyil = 1, Niyet = 1, Baslangic = "", Bitis = "" };
        Task<KayitKapiSonucu> Kapi(Guid kisi, KayitKapisiModel model) => Islem<KayitKapisiServisi, KayitKapiSonucu>(s => s.KaydetAsync(kisi, model));
        Assert.Equal(KayitKapiSonucu.IzinYok, await Kapi(ogrenci, kapi));
        Assert.Equal(KayitKapiSonucu.IzinYok, await Kapi(baskan, kapi));
        Assert.Equal(KayitKapiSonucu.Cakisma, await Kapi(koordinator, kapi));
        Assert.False(await Oku(db => db.Donemler.AnyAsync(x => x.AkademikYilBaslangici == 2098)));
        var oncekiIslemDonemi = await Oku(async db =>
        {
            var onceki = await db.Donemler.SingleAsync(x => x.IslemDonemiMi);
            onceki.IslemDonemiMi = false;
            await db.SaveChangesAsync();
            db.Donemler.Add(new()
            {
                Id = Guid.NewGuid(), AkademikYilBaslangici = kapi.Yil,
                Yariyil = CapYandal.Web.Data.Entities.AkademikYariyil.Guz,
                Kod = "audit98g", Ad = "2098 Güz", IslemDonemiMi = true
            });
            await db.SaveChangesAsync();
            return onceki.Id;
        });
        failure.EkAuditIslemi = "KayitKapisiYonetildi";
        try { Assert.Equal(KayitKapiSonucu.Basarisiz, await Kapi(koordinator, kapi)); }
        finally { failure.EkAuditIslemi = null; }
        Assert.False(await Oku(db => db.DersKayitKapilari.AnyAsync(x => x.DonemId == db.Donemler.Where(d => d.IslemDonemiMi).Select(d => d.Id).Single())));
        Assert.Equal(KayitKapiSonucu.Basarili, await Kapi(koordinator, kapi));
        var donem = await Oku(db => db.Donemler.AsNoTracking().SingleAsync(x => x.AkademikYilBaslangici == 2098));
        var gate = await Oku(db => db.DersKayitKapilari.AsNoTracking().SingleAsync(x => x.DonemId == donem.Id));
        Assert.True(gate.AcikMi);
        await Denetim("KayitKapisiYonetildi", donem.Id.ToString(), "false", "true");
        Assert.Equal(KayitKapiSonucu.Cakisma, await Kapi(koordinator, kapi));
        kapi.Surum = Convert.ToBase64String(gate.RowVersion); kapi.Niyet = 2;
        failure.EkAuditIslemi = "KayitKapisiYonetildi";
        try { Assert.Equal(KayitKapiSonucu.Basarisiz, await Kapi(koordinator, kapi)); }
        finally { failure.EkAuditIslemi = null; }
        Assert.True(await Oku(db => db.DersKayitKapilari.Where(x => x.DonemId == donem.Id).Select(x => x.AcikMi).SingleAsync()));
        Assert.Equal(KayitKapiSonucu.Basarili, await Kapi(koordinator, kapi));
        Assert.False(await Oku(db => db.DersKayitKapilari.Where(x => x.DonemId == donem.Id).Select(x => x.AcikMi).SingleAsync()));

        await Oku(async db =>
        {
            (await db.Donemler.SingleAsync(x => x.IslemDonemiMi)).IslemDonemiMi = false;
            await db.SaveChangesAsync();
            (await db.Donemler.SingleAsync(x => x.Id == oncekiIslemDonemi)).IslemDonemiMi = true;
            return await db.SaveChangesAsync();
        });

        var mufredat = new SablonEkleModeli { Tur = 2, MufredatNo = 98765, MufredatAdi = "Sentetik denetim müfredatı" };
        Task<SablonKayitSonucu> Ekle(Guid kisi) => Islem<SablonKayitServisi, SablonKayitSonucu>(s => s.EkleAsync(kisi, mufredat));
        Assert.Equal(SablonKayitSonucu.IzinYok, await Ekle(ogrenci));
        failure.EkAuditIslemi = "SablonEkle";
        try { Assert.Equal(SablonKayitSonucu.Basarisiz, await Ekle(koordinator)); }
        finally { failure.EkAuditIslemi = null; }
        Assert.False(await Oku(db => db.DersSablonlari.AnyAsync(x => x.MufredatNo == 98765)));
        Assert.Equal(SablonKayitSonucu.Basarili, await Ekle(koordinator));
        Assert.Equal(SablonKayitSonucu.Cakisma, await Ekle(koordinator));
        var sablon = await Oku(db => db.DersSablonlari.AsNoTracking().SingleAsync(x => x.MufredatNo == 98765));
        await Denetim("SablonEkle", sablon.Id.ToString(), "null", "98765");
        var durum = new SablonDurumModeli { SablonId = sablon.Id, Surum = Convert.ToBase64String(sablon.RowVersion), EtkinMi = false };
        failure.EkAuditIslemi = "SablonPasiflestir";
        try { Assert.Equal(SablonKayitSonucu.Basarisiz, await Islem<SablonKayitServisi, SablonKayitSonucu>(s => s.DurumAsync(koordinator, durum))); }
        finally { failure.EkAuditIslemi = null; }
        Assert.True(await Oku(db => db.DersSablonlari.Where(x => x.Id == sablon.Id).Select(x => x.EtkinMi).SingleAsync()));
        Assert.Equal(SablonKayitSonucu.Basarili, await Islem<SablonKayitServisi, SablonKayitSonucu>(s => s.DurumAsync(koordinator, durum)));
        Assert.Equal(SablonKayitSonucu.Cakisma, await Islem<SablonKayitServisi, SablonKayitSonucu>(s => s.DurumAsync(koordinator, durum)));
        await Denetim("SablonPasiflestir", sablon.Id.ToString(), "true", "false");

        var nonce = Guid.NewGuid();
        Assert.Equal(SohbetSonucu.Basarili, await Islem<SohbetServisi, SohbetSonucu>(s => s.GonderAsync(koordinator,
            new() { OgrenciId = ogrenci, Metin = "Sentetik sabitleme denetimi", IstekId = nonce })));
        var mesaj = await Oku(db => db.SohbetMesajlari.AsNoTracking().SingleAsync(x => x.Id == nonce));
        Assert.Null(typeof(SohbetServisi).GetMethod("SabitleAsync"));
        Assert.False(mesaj.SabitlendiMi);
    }
}
