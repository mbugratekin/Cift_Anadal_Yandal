using CapYandal.Web.Models;
using Xunit;
namespace CapYandal.Tests;
public sealed class SunumGorunumuTests
{
    [Fact] public void KararBelgesiSecimindeBilinenAdGorunumuKorunur()
    {
        Assert.Equal("Kişisel evrak / ogrenci-ek-belgesi.pdf",SunumGorunumu.BelgeSecimiAdi("Kişisel evrak / CANLI_SENTETIK_DENEME.pdf"));
        Assert.Equal("Kişisel evrak / 900000102-ogrenci-belgesi-v1.pdf",SunumGorunumu.BelgeSecimiAdi("Kişisel evrak / kullanici-testi-900000102-ogrenci-belgesi-v1.pdf"));
        Assert.Equal("Kişisel evrak / test-sonuclari.pdf",SunumGorunumu.BelgeSecimiAdi("Kişisel evrak / test-sonuclari.pdf"));
    }
    [Fact] public void CanliKontrolDosyasininSunumAdiAnlasilirOlur()
    {
        Assert.Equal("ogrenci-ek-belgesi.pdf", SunumGorunumu.BelgeAdi("CANLI_SENTETIK_DENEME.pdf"));
        Assert.Equal("arastirma-deneme.pdf", SunumGorunumu.BelgeAdi("arastirma-deneme.pdf"));
    }
    [Fact] public void SohbetVeGerekceOzgunAnlaminiKorur()
    {
        Assert.Equal("SENTETİK UÇTAN UCA TEST: belge düzeltmesi tamamlandı.", SunumGorunumu.SohbetMetni("SENTETİK UÇTAN UCA TEST: belge düzeltmesi tamamlandı."));
        Assert.Equal("SENTETİK SUNUM: Sağlık raporu", SunumGorunumu.GerekceMetni("SENTETİK SUNUM: Sağlık raporu"));
        Assert.Equal("Bu araştırma sentetik veri kullanır.", SunumGorunumu.SohbetMetni("Bu araştırma sentetik veri kullanır."));
    }
    [Fact] public void GercekAciklamaVeDosyaAdiDegismez()
    {
        const string reason="Sentetik veri içeren resmî ek incelenmelidir.";
        Assert.Equal(reason,SunumGorunumu.GerekceMetni(reason));
        Assert.Equal("test-sonuclari.pdf",SunumGorunumu.BelgeAdi("test-sonuclari.pdf"));
        Assert.Equal("kullanici-testi-123456789-belge.pdf",SunumGorunumu.BelgeAdi("kullanici-testi-123456789-belge.pdf"));
    }
    [Fact] public void GercekIdariOnayDegildirVeTestGerekcesiGizlenmez()
    {
        Assert.Equal("Sentetik test: imza eksik", SunumGorunumu.GerekceMetni("Sentetik test: imza eksik"));
        Assert.Equal("Sentetik kullanıcı testi belge incelemesi; gerçek idari onay değildir.", SunumGorunumu.GerekceMetni("Sentetik kullanıcı testi belge incelemesi; gerçek idari onay değildir."));
        Assert.Equal("900000108-belge-v2.pdf", SunumGorunumu.BelgeAdi("kullanici-testi-900000108-tarayici-tam-surum.pdf"));
    }
}
