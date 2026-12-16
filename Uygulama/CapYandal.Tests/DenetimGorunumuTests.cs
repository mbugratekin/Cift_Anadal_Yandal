using CapYandal.Web.Services.Denetim;
using Xunit;

namespace CapYandal.Tests;

public sealed class DenetimGorunumuTests
{
    [Fact]
    public void BelgeVeAdresKayitlariAnlasilirEtiketVeDegerlerleGosterilir()
    {
        Assert.Equal("Belge inceleme kararı kaydedildi", DenetimGorunumu.IslemAdi("BelgeKarari"));
        Assert.Equal("Öğrenci belgesi", DenetimGorunumu.VarlikAdi("KisiselBelgeSerisi"));
        var result=DenetimGorunumu.DegisiklikleriOku(null,"{\"KisiselTur\":5,\"KisiselSurumNo\":1,\"BekleyenKisiselEposta\":\"ogrenci@example.com\"}","Belge");
        Assert.Contains(result.Degisiklikler,x=>x.Alan=="Belge türü"&&x.Sonraki=="Diğer belge");
        Assert.Contains(result.Degisiklikler,x=>x.Alan=="Belge sürümü"&&x.Sonraki=="1");
        Assert.Contains(result.Degisiklikler,x=>x.Alan=="Doğrulanmayı bekleyen kişisel e-posta");
    }
    [Fact]
    public void NotSurumuZarfiEskiVeYeniNotuKaybetmedenOkunur()
    {
        var result = DenetimGorunumu.DegisiklikleriOku(
            "{\"Durum\":2,\"Not\":\"BB\",\"OnayDurumu\":1}",
            "{\"Deneme\":{\"Kaynak\":3},\"Surum\":{\"Durum\":3,\"Not\":\"AA\",\"OnayDurumu\":2,\"Gerekce\":\"Transkript düzeltmesi\"}}", "DersDenemesi");
        Assert.Contains(result.Degisiklikler, x => x.Alan == "Durum" && x.Onceki == "Alındı" && x.Sonraki == "Geçti");
        Assert.Contains(result.Degisiklikler, x => x.Alan == "Not" && x.Onceki == "BB" && x.Sonraki == "AA");
        Assert.Contains(result.Degisiklikler, x => x.Alan == "Onay durumu" && x.Sonraki == "Onaylandı");
        Assert.Equal("Transkript düzeltmesi", result.Gerekce);
    }

    [Fact]
    public void DondurmaDonemKodlariAkademikYilaDonusur()
    {
        var result = DenetimGorunumu.DegisiklikleriOku(null, "{\"Baslangic\":4054,\"Bitis\":4055}", "ProgramDonemIzni");
        Assert.Contains(result.Degisiklikler, x => x.Alan == "Başlangıç" && x.Sonraki == "2027–2028 Güz");
        Assert.Contains(result.Degisiklikler, x => x.Alan == "Bitiş" && x.Sonraki == "2027–2028 Bahar");
    }

    [Fact]
    public void DurumVeKapsamVarligaGoreTurkcelesir_HamJsonSayaciGosterilmez()
    {
        var list=DenetimGorunumu.DegisiklikleriOku("{\"Durum\":1}","{\"Durum\":3,\"Deneme\":{\"Id\":1},\"Aciklama\":\"Kontrol\"}","DersSecimi");
        Assert.Contains(list.Degisiklikler,x=>x.Alan=="Durum"&&x.Onceki=="Onay bekliyor"&&x.Sonraki=="Düzeltme istendi");
        Assert.Contains(list.Degisiklikler,x=>x.Alan=="Açıklama");
        Assert.DoesNotContain(list.Degisiklikler,x=>x.Alan=="Deneme");
        var gano=DenetimGorunumu.DegisiklikleriOku(null,"{\"Kapsam\":1}","GanoKontrolKaydi");
        Assert.Equal("Ana Dal",Assert.Single(gano.Degisiklikler).Sonraki);
    }

    [Fact]
    public void TeknikIslemAdiVeJsonOkunabilirDegisikligeDonusur()
    {
        var result = DenetimGorunumu.DegisiklikleriOku(
            "{\"Gano\":2.60,\"Kaynak\":\"Transkript\"}",
            "{\"Gano\":2.85,\"Kaynak\":\"Transkript\",\"Gerekce\":\"Transkript düzeltmesi\"}");

        Assert.Equal("GANO kaydı güncellendi", DenetimGorunumu.IslemAdi("GanoDuzenle"));
        var change = Assert.Single(result.Degisiklikler);
        Assert.Equal("GANO", change.Alan);
        Assert.Equal("2,6", change.Onceki);
        Assert.Equal("2,85", change.Sonraki);
        Assert.Equal("Transkript düzeltmesi", result.Gerekce);
    }

    [Fact]
    public void TeknikKimliklerGorunurDegisiklikListesineAlinmaz()
    {
        var result = DenetimGorunumu.DegisiklikleriOku(
            "{\"ProgramId\":\"11111111-1111-1111-1111-111111111111\",\"Durum\":1}",
            "{\"ProgramId\":\"11111111-1111-1111-1111-111111111111\",\"Durum\":2,\"KararGerekcesi\":\"Uygun\"}");

        var change = Assert.Single(result.Degisiklikler);
        Assert.Equal("Durum", change.Alan);
        Assert.Equal("Uygun", result.Gerekce);
    }

    [Fact]
    public void SonuIdVeAniOlanTeknikAlanlarYalnizAyrintidaKalir()
    {
        var result = DenetimGorunumu.DegisiklikleriOku(null,
            "{\"GonderenKullaniciId\":\"11111111-1111-1111-1111-111111111111\",\"GonderimAni\":\"2026-10-23T10:00:00+03:00\",\"TalepAlindi\":true}");

        var change = Assert.Single(result.Degisiklikler);
        Assert.Equal("Talep alındı", change.Alan);
        Assert.Equal("Evet", change.Sonraki);
    }
}
