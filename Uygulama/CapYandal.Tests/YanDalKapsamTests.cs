using CapYandal.Web.Models;
using CapYandal.Web.Services.Gano;
using Xunit;

namespace CapYandal.Tests;

public sealed class YanDalKapsamTests
{
    [Fact]
    public void HavuzSecimVeBasariBirbirininYerineSayilmaz()
    {
        var ilerleme = new DersIlerlemeModeli([new(Guid.NewGuid(), "TEST", "Sentetik ders", 3, 5, true, false, 1)], 0);
        var ek = new SayisalEkVeri(60, 6, 30);
        foreach (var (olcut, beklenen) in new[] { (SayisalOlcut.HavuzAkts, 60m), (SayisalOlcut.SecilenDers, 6m), (SayisalOlcut.SecilenAkts, 30m), (SayisalOlcut.TamamlananAkts, 5m) })
        {
            var kural = new SayisalKuralGirdisi(olcut, null, beklenen, null, "Sentetik test");
            Assert.Equal(beklenen, SayisalKuralKurali.Degerlendir(kural, ilerleme, true, null, ek: ek).Deger);
            Assert.Equal("Aralikta", SayisalKuralKurali.Degerlendir(kural, ilerleme, true, null, ek: ek).Durum);
            Assert.Equal("Uyari", SayisalKuralKurali.Degerlendir(kural with { AltSinir = beklenen + 1 }, ilerleme, true, null, ek: ek).Durum);
            Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(kural, ilerleme, true, null, kapsamBelirli: false, ek: ek).Durum);
        }
        var secim = new SayisalKuralGirdisi(SayisalOlcut.SecilenAkts, null, 30, null, "Sentetik test");
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(secim, ilerleme, false, null, ek: ek).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(secim, ilerleme, true, null).Durum);
        Assert.NotNull(SayisalKuralKurali.Hata([secim with { Olcut = SayisalOlcut.SecilenDers, AltSinir = 6.5m }]));
    }
}
