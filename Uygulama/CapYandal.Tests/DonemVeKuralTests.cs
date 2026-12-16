using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Ogrenci;
using Xunit;

namespace CapYandal.Tests;

public sealed class DonemVeKuralTests
{
    [Fact]
    public void DonemSirasiGuzBaharSonrakiGuzVeSinirlari()
    {
        var guz = AkademikDonemSirasi.Kod(2026, 1);
        Assert.Equal(guz + 1, AkademikDonemSirasi.Kod(2026, 2));
        Assert.Equal(guz + 2, AkademikDonemSirasi.Kod(2027, 1));
        Assert.True(AkademikDonemSirasi.Kapsar(guz, guz + 1, guz + 1));
        Assert.False(AkademikDonemSirasi.Kapsar(guz, guz + 1, guz + 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => AkademikDonemSirasi.Kod(2026, 3));
    }
    [Fact]
    public void CapIlkDususteKesinAltSinirYokIkinciDususteIhlal()
    {
        Assert.Equal(GanoSonucRengi.Sari, GanoEsikKontrolu.CapDevam(2.49m, 2.72m, null, 1, 0, false)!.Renk);
        Assert.Equal(GanoSonucRengi.Kirmizi, GanoEsikKontrolu.CapDevam(2.71m, 2.72m, null, 1, 1, false)!.Renk);
        Assert.Equal(GanoSonucRengi.Yesil, GanoEsikKontrolu.CapDevam(2.72m, 2.72m, null, 1, 0, false)!.Renk);
        Assert.Null(GanoEsikKontrolu.CapDevam(2.49m, 2.72m, null, 1, 0, true)!.Renk);
    }
    [Fact]
    public void IzinArdisikligiKeserVeIslemDonemiHenuzSayilmaz()
    {
        Assert.Equal(2, DersKayitBoslukKurali.Say(10, 12, new HashSet<int>(), new HashSet<int>(), []));
        Assert.Equal(0, DersKayitBoslukKurali.Say(12, 12, new HashSet<int>(), new HashSet<int>(), []));
        Assert.Equal(0, DersKayitBoslukKurali.Say(10, 12, new HashSet<int>(), new HashSet<int>(), [(11, 11)]));
        Assert.Equal(1, DersKayitBoslukKurali.Say(10, 12, new HashSet<int>(), new HashSet<int>(), [(10, 10)]));
        Assert.Null(DersKayitBoslukKurali.Say(10, 12, new HashSet<int>(), new HashSet<int> { 11 }, []));
        Assert.Equal(0, DersKayitBoslukKurali.Say(10, 12, new HashSet<int> { 11 }, new HashSet<int>(), []));
    }
    [Fact]
    public void AktsOtuzDegilGonderilenSurumunDegeridir()
    {
        var progress = new DersIlerlemeModeli([new(Guid.NewGuid(), "3310001", "Sentetik", 3, 30, true, false, 1)], 0);
        var oldRule = new SayisalKuralGirdisi(SayisalOlcut.TamamlananAkts, null, 30, null, "Sentetik eski sürüm");
        var newRule = oldRule with { AltSinir = 36, Dayanak = "Sentetik yeni sürüm" };
        Assert.Equal("Aralikta", SayisalKuralKurali.Degerlendir(oldRule, progress, true, 0).Durum);
        Assert.Equal("Uyari", SayisalKuralKurali.Degerlendir(newRule, progress, true, 0).Durum);
        Assert.Equal(30, oldRule.AltSinir);
    }
}
