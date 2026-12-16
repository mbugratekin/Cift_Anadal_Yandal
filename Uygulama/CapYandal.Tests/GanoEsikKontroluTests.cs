using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services;
using Xunit;

namespace CapYandal.Tests;

public sealed class GanoEsikKontroluTests
{
    [Fact]
    public void GanoSifirVeDortGecerliSinirlardir()
    {
        foreach (var value in new[] { 0m, 4m })
        {
            var result = GanoEsikKontrolu.TekEsik(value, value)!;
            Assert.Equal(GanoSonucKodu.Normal, result.Kod);
            Assert.Equal(GanoSonucRengi.Yesil, result.Renk);
        }
    }

    [Fact]
    public void DusukDonemSayaciTasmasiAcikcaHataVerir() =>
        Assert.Throws<OverflowException>(() =>
            GanoEsikKontrolu.CapDevam(2.60m, 2.72m, 2.50m, 1, int.MaxValue, false));

    [Theory]
    [InlineData("2.72", 0, false, GanoSonucKodu.Normal, GanoSonucRengi.Yesil)]
    [InlineData("2.50", 0, false, GanoSonucKodu.Istisna, GanoSonucRengi.Sari)]
    [InlineData("2.71", 0, false, GanoSonucKodu.Istisna, GanoSonucRengi.Sari)]
    [InlineData("2.49", 0, true, GanoSonucKodu.Ihlal, GanoSonucRengi.Kirmizi)]
    [InlineData("2.60", 1, true, GanoSonucKodu.Ihlal, GanoSonucRengi.Kirmizi)]
    [InlineData("2.72", 2, true, GanoSonucKodu.Normal, GanoSonucRengi.Yesil)]
    public void CapSinirlariVeKesinIhlalOnceligi(string input, int previous, bool missing, GanoSonucKodu code, GanoSonucRengi color)
    {
        var value = decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture);
        var result = GanoEsikKontrolu.CapDevam(value, 2.72m, 2.50m, 1, previous, missing)!;
        Assert.Equal(code, result.Kod);
        Assert.Equal(color, result.Renk);
        Assert.Equal(missing, result.GecmisEksikMi);
        Assert.Equal(previous + (value < 2.72m ? 1 : 0), result.BilinenDusukDonemSayisi);
    }

    [Fact]
    public void EksikGecmistenIlkDususuVarsaymaz()
    {
        var result = GanoEsikKontrolu.CapDevam(2.60m, 2.72m, 2.50m, 1, 0, true)!;
        Assert.Equal(GanoSonucKodu.BelirsizGecmisEksik, result.Kod);
        Assert.Null(result.Renk);
        Assert.True(result.GecmisEksikMi);
    }

    [Fact]
    public void IzinSayisiVeEsiklerSabitKodlanmaz()
    {
        Assert.Equal(GanoSonucKodu.Istisna, GanoEsikKontrolu.CapDevam(2.40m, 2.80m, 2.20m, 3, 2, false)!.Kod);
        Assert.Equal(GanoSonucKodu.Ihlal, GanoEsikKontrolu.CapDevam(2.40m, 2.80m, 2.20m, 3, 3, false)!.Kod);
        Assert.Equal(GanoSonucKodu.Ihlal, GanoEsikKontrolu.CapDevam(2.71m, 2.72m, null, 0, 0, true)!.Kod);
        Assert.Equal(GanoSonucKodu.Istisna, GanoEsikKontrolu.CapDevam(2.00m, 2.72m, null, 2, 0, false)!.Kod);
    }

    [Fact]
    public void NormalDonemOncekiSayaciSifirlamazVeTekrarCagriSayaciArttirmaz()
    {
        var normal = GanoEsikKontrolu.CapDevam(3m, 2.72m, 2.50m, 1, 1, false)!;
        Assert.Equal(1, normal.BilinenDusukDonemSayisi);
        var low = GanoEsikKontrolu.CapDevam(2.60m, 2.72m, 2.50m, 1, 1, false)!;
        Assert.Equal(GanoSonucKodu.Ihlal, low.Kod);
        Assert.Equal(low, GanoEsikKontrolu.CapDevam(2.60m, 2.72m, 2.50m, 1, 1, false));
    }

    [Fact]
    public void DevreDisiVeGirilmemisDegerRenklenmez()
    {
        Assert.Null(GanoEsikKontrolu.CapDevam(null, 2.72m, 2.50m, 1, 0, true));
        var disabled = GanoEsikKontrolu.CapDevam(1m, 2.72m, 2.50m, 1, 0, false, etkinMi: false)!;
        Assert.Equal(GanoSonucKodu.DevreDisi, disabled.Kod);
        Assert.Null(disabled.Renk);
        Assert.Null(disabled.BilinenDusukDonemSayisi);
    }

    [Theory]
    [InlineData("2.30", GanoSonucKodu.Normal)]
    [InlineData("2.29", GanoSonucKodu.Ihlal)]
    public void TekEsikteEsitlikNormaldir(string input, GanoSonucKodu code) =>
        Assert.Equal(code, GanoEsikKontrolu.TekEsik(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture), 2.30m)!.Kod);

    [Fact]
    public void GecersizGanoVeAyarlarSessizceYuvarlanmaz()
    {
        foreach (var value in new[] { -0.01m, 4.01m })
            Assert.Throws<ArgumentOutOfRangeException>(() => GanoEsikKontrolu.TekEsik(value, 2.72m));
        Assert.Equal(GanoSonucKodu.Ihlal, GanoEsikKontrolu.TekEsik(2.725m, 2.73m)!.Kod);
        Assert.Throws<ArgumentException>(() => GanoEsikKontrolu.CapDevam(3m, 2.50m, 2.72m, 1, 0, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => GanoEsikKontrolu.CapDevam(3m, 2.72m, 2.50m, -1, 0, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => GanoEsikKontrolu.CapDevam(3m, 2.72m, 2.50m, 1, -1, false));
    }
}
