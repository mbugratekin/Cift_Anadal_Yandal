using CapYandal.Web.Controllers;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Sohbet;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CapYandal.Tests;

public sealed class KaliciArsivKorumaTests
{
    [Fact]
    public void SilmeUclariVeEskiSilmeServisleriMevcutDegildir()
    {
        Assert.Null(typeof(SohbetController).GetMethod("Sil"));
        Assert.Null(typeof(SohbetController).GetMethod("Sabitle"));
        Assert.Null(typeof(SohbetServisi).GetMethod("SabitleAsync"));
        Assert.Null(typeof(EvrakController).GetMethod("Sil"));
        Assert.Null(typeof(SohbetServisi).GetMethod("SilAsync"));
        Assert.Null(typeof(SohbetController).Assembly.GetType("CapYandal.Web.Services.Belgeler.EvrakSilmeServisi"));
        Assert.Null(typeof(SohbetController).Assembly.GetType("CapYandal.Web.Services.Sohbet.SohbetTemizlikServisi"));
        Assert.Null(typeof(SohbetController).Assembly.GetType("CapYandal.Web.Services.Sohbet.SohbetTemizlikZamanlayici"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task KaliciMesajSilinemezVeyaMetniDegistirilemez(bool silme)
    {
        await using var db = Baglantisiz();
        var mesaj = new SohbetMesaji
        {
            Id = Guid.NewGuid(), OgrenciId = Guid.NewGuid(), GonderenKullaniciId = Guid.NewGuid(),
            Metin = "Özgün kalıcı mesaj", GonderimAni = DateTimeOffset.UtcNow
        };
        db.Attach(mesaj);
        if (silme) db.Remove(mesaj); else mesaj.Metin = "Değiştirilmiş metin";
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task MesajOkunmaVeSabitlemeGuncellemesiKorumaTarafindanEngellenmez()
    {
        await using var db = Baglantisiz();
        var mesaj = new SohbetMesaji
        {
            Id = Guid.NewGuid(), OgrenciId = Guid.NewGuid(), GonderenKullaniciId = Guid.NewGuid(),
            Metin = "Özgün kalıcı mesaj", GonderimAni = DateTimeOffset.UtcNow
        };
        db.Attach(mesaj);
        mesaj.OkunmaAni = DateTimeOffset.UtcNow;
        mesaj.SabitlendiMi = true;
        Assert.Equal(1, db.SaveChanges(false));
        Assert.Equal(1, await db.SaveChangesAsync(false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArsivBelgesiSilinemezVeyaDosyaKimligiDegistirilemez(bool silme)
    {
        await using var db = Baglantisiz();
        var belge = new Belge
        {
            Id = Guid.NewGuid(), Kapsam = BelgeKapsami.Kisisel, Tur = "Transkript",
            YukleyenKullaniciId = Guid.NewGuid(), YuklemeAni = DateTimeOffset.UtcNow,
            DosyaAdi = "transkript.pdf", Sha256 = new string('A', 64), DepolamaAnahtari = "anahtar-1"
        };
        db.Attach(belge);
        if (silme) db.Remove(belge); else belge.Sha256 = new string('B', 64);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task BelgeIncelemeKarariGuncellemesiKorumaTarafindanEngellenmez()
    {
        await using var db = Baglantisiz();
        var belge = new Belge
        {
            Id = Guid.NewGuid(), Kapsam = BelgeKapsami.Kisisel, Tur = "Transkript",
            YukleyenKullaniciId = Guid.NewGuid(), YuklemeAni = DateTimeOffset.UtcNow,
            OnayDurumu = BelgeOnayDurumu.OnayBekliyor
        };
        db.Attach(belge);
        belge.OnayDurumu = BelgeOnayDurumu.Onaylandi;
        belge.KararAni = DateTimeOffset.UtcNow;
        Assert.Equal(1, db.SaveChanges(false));
        Assert.Equal(1, await db.SaveChangesAsync(false));
    }

    [Theory]
    [InlineData("IptalMetni")]
    [InlineData("ProgramId")]
    [InlineData("OlusturanKullaniciId")]
    [InlineData("OlusturmaAni")]
    public async Task IptalEdilmisTakipNotuMetniVeyaKimlikAlanlariDegistirilemez(string alan)
    {
        await using var db = Baglantisiz();
        var not = new ProgramTakipNotu
        {
            Id = Guid.NewGuid(), ProgramId = Guid.NewGuid(), OlusturanKullaniciId = Guid.NewGuid(),
            OlusturmaAni = DateTimeOffset.UtcNow, Metin = "Özgün takip notu", SilindiMi = alan == "IptalMetni"
        };
        db.Attach(not);
        switch (alan)
        {
            case "IptalMetni": not.Metin = "Sonradan değiştirilen iptal metni"; break;
            case "ProgramId": not.ProgramId = Guid.NewGuid(); break;
            case "OlusturanKullaniciId": not.OlusturanKullaniciId = Guid.NewGuid(); break;
            case "OlusturmaAni": not.OlusturmaAni = DateTimeOffset.UtcNow.AddDays(1); break;
        }
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData("GenelBelgeId")]
    [InlineData("IcerikTuru")]
    [InlineData("ArsivDonemId")]
    [InlineData("KisiselTur")]
    [InlineData("EkBelgeIstegiId")]
    public async Task ArsivBelgesiIkincilKimlikAlanlariDegistirilemez(string alan)
    {
        await using var db = Baglantisiz();
        var belge = new Belge
        {
            Id = Guid.NewGuid(), Kapsam = BelgeKapsami.Kisisel, Tur = "Transkript",
            ProgramId = Guid.NewGuid(), GenelBelgeId = Guid.NewGuid(), ArsivDonemId = Guid.NewGuid(),
            EkBelgeIstegiId = Guid.NewGuid(), KisiselTur = KisiselBelgeTuru.CapYanDalTranskripti,
            IcerikTuru = "application/pdf", YukleyenKullaniciId = Guid.NewGuid(), YuklemeAni = DateTimeOffset.UtcNow,
            DosyaAdi = "transkript.pdf", Sha256 = new string('A', 64), DepolamaAnahtari = "anahtar-1"
        };
        db.Attach(belge);
        switch (alan)
        {
            case "GenelBelgeId": belge.GenelBelgeId = Guid.NewGuid(); break;
            case "IcerikTuru": belge.IcerikTuru = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"; break;
            case "ArsivDonemId": belge.ArsivDonemId = Guid.NewGuid(); break;
            case "KisiselTur": belge.KisiselTur = KisiselBelgeTuru.ImzaliForm; break;
            case "EkBelgeIstegiId": belge.EkBelgeIstegiId = Guid.NewGuid(); break;
        }
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private static AppDbContext Baglantisiz() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer("Server=not-used.invalid;Database=NotUsed;Integrated Security=True")
        .AddInterceptors(new KaydiBastir()).Options);

    private sealed class KaydiBastir : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
            InterceptionResult<int>.SuppressWithResult(1);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }
}
