using CapYandal.Web.Models;
using CapYandal.Web.Services.Gano;
using Xunit;

namespace CapYandal.Tests;

public sealed class SayisalKuralKuraliTests
{
    private static SayisalKuralGirdisi Kural(SayisalOlcut olcut = SayisalOlcut.TamamlananDers, decimal? alt = 2, decimal? ust = null)
        => new(olcut, null, alt, ust, "Sentetik dayanak; gerçek yönerge eşiği değildir.");
    [Fact]
    public void DegerDayanakVeCakismaDogrulanir()
    {
        Assert.Null(SayisalKuralKurali.Hata([]));
        Assert.Null(SayisalKuralKurali.Hata([Kural()]));
        Assert.NotNull(SayisalKuralKurali.Hata([Kural(alt: null)]));
        Assert.NotNull(SayisalKuralKurali.Hata([Kural(alt: 3, ust: 2)]));
        Assert.NotNull(SayisalKuralKurali.Hata([Kural(alt: 1.5m)]));
        Assert.NotNull(SayisalKuralKurali.Hata([Kural() with { Dayanak = "" }]));
        Assert.NotNull(SayisalKuralKurali.Hata([Kural(), Kural() with { MufredatId = Guid.NewGuid() }]));
        Assert.Null(SayisalKuralKurali.Hata([Kural() with { MufredatId = Guid.NewGuid() }, Kural() with { MufredatId = Guid.NewGuid() }]));
        Assert.Null(SayisalKuralKurali.Oku("{}")); Assert.Null(SayisalKuralKurali.Oku("[{\"Olcut\":999}]"));
    }
    [Fact]
    public void BilinenOnayliDersKrediVeAktsAyarlanabilirAraliklaKarsilastirilir()
    {
        var progress = new DersIlerlemeModeli([new(Guid.NewGuid(), "3310001", "Sentetik onaylı", 3, 5, true, false, 1),
            new(Guid.NewGuid(), "3310002", "Sentetik kalan", 4, 6, false, false, 1)], 0);
        foreach (var (olcut, deger) in new[] { (SayisalOlcut.TamamlananDers, 1m), (SayisalOlcut.TamamlananKredi, 3m), (SayisalOlcut.TamamlananAkts, 5m) })
        {
            var exact = SayisalKuralKurali.Degerlendir(Kural(olcut, deger, deger), progress, true, null);
            Assert.Equal(deger, exact.Deger); Assert.Equal("Aralikta", exact.Durum);
            Assert.Equal("Uyari", SayisalKuralKurali.Degerlendir(Kural(olcut, deger + 1), progress, true, null).Durum);
            Assert.Equal("Uyari", SayisalKuralKurali.Degerlendir(Kural(olcut, null, deger - 1), progress, true, null).Durum);
        }
    }
    [Fact]
    public void OnaysizVeEksikKayitUygunSayilmaz()
    {
        var progress = new DersIlerlemeModeli([new(Guid.NewGuid(), "3310001", "Sentetik", null, null, true, true, 1)], 0);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(), progress, false, null).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(), progress, true, null).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(), new([], 0), true, null).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.TamamlananAkts), progress, true, null).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.BasvuruYariyili), progress, true, null).Durum);
        Assert.Equal("Belirsiz", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.KabuldenSonraGecenDonem), progress, true, null).Durum);
        Assert.Equal("Aralikta", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.KabuldenSonraGecenDonem, 2, 4), progress, true, 2).Durum);
        Assert.Equal("Uyari", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.KabuldenSonraGecenDonem, 2, 4), progress, true, 5).Durum);
        Assert.Equal("Aralikta", SayisalKuralKurali.Degerlendir(Kural(SayisalOlcut.KabuldenSonraGecenDonem, 2, 4), progress, true, 2, false).Durum);
    }
}
