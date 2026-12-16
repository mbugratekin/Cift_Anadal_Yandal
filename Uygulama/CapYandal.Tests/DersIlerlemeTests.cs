using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Xunit;

namespace CapYandal.Tests;

public sealed class DersIlerlemeTests
{
    private static DersIlerlemeGirdisi Row() => new(Guid.NewGuid(), Guid.NewGuid(), "3311001", "Sentetik ders", 3, 5,
        true, false, Guid.NewGuid(), KayitOnayDurumu.Onaylandi, DersDenemeDurumu.Gecti);

    [Theory]
    [InlineData(KayitOnayDurumu.Onaylandi, DersDenemeDurumu.Gecti, true)]
    [InlineData(KayitOnayDurumu.Onaylandi, DersDenemeDurumu.Muaf, true)]
    [InlineData(KayitOnayDurumu.OnayBekliyor, DersDenemeDurumu.Gecti, false)]
    [InlineData(KayitOnayDurumu.Reddedildi, DersDenemeDurumu.Gecti, false)]
    [InlineData(KayitOnayDurumu.IptalEdildi, DersDenemeDurumu.Gecti, false)]
    [InlineData(KayitOnayDurumu.Onaylandi, DersDenemeDurumu.Kaldi, false)]
    public void YalnizOnayliBasariTamamlanir(KayitOnayDurumu approval, DersDenemeDurumu state, bool completed)
    {
        var model = DersIlerlemeKurali.Hesapla([Row() with { Karar = approval, Durum = state }], 0);
        Assert.Equal(completed ? 1 : 0, model.TamamlananSayisi);
        Assert.Equal(completed ? 5m : 0m, model.TamamlananAkts);
    }

    [Fact]
    public void TekrarlarTekKrediSayilirVeBasarisizDenemeGecmisiDegistirmez()
    {
        var row = Row(); var repeat = row with { KalemId = Guid.NewGuid(), DenemeId = Guid.NewGuid(), Durum = DersDenemeDurumu.Kaldi, Akts = 7, Kredi = 4 };
        var model = DersIlerlemeKurali.Hesapla([row, repeat], 0);
        Assert.Equal(1, model.TamamlananSayisi); Assert.Equal(3m, model.TamamlananKredi); Assert.Equal(5m, model.TamamlananAkts);
        Assert.Equal(2, Assert.Single(model.Dersler).DenemeSayisi);
    }

    [Fact]
    public void BasariliKopyalarinDegerleriCelisirseTahminYapilmaz()
    {
        var row = Row(); var second = row with { KalemId = Guid.NewGuid(), DenemeId = Guid.NewGuid(), Akts = 6, Kredi = 4 };
        var model = DersIlerlemeKurali.Hesapla([row, second], 0);
        Assert.True(Assert.Single(model.Dersler).KopyaCeliskisi); Assert.Null(model.TamamlananKredi); Assert.Null(model.TamamlananAkts);
    }

    [Fact]
    public void CikarilanDersinOnayliBasarisiKorunurAmaBasarisizDersKalanaEklenmez()
    {
        var passed = Row() with { Cikarildi = true, ListeOnayli = false };
        var removed = Row() with { Cikarildi = true, Durum = DersDenemeDurumu.Kaldi };
        var model = DersIlerlemeKurali.Hesapla([passed, removed], 0);
        Assert.Equal(1, model.TamamlananSayisi); Assert.Equal(0, model.KalanSayisi);
    }

    [Fact]
    public void BekleyenListeVeyaBilinmeyenKrediKesinToplamOlmaz()
    {
        var pending = Row() with { ListeOnayli = false, Karar = KayitOnayDurumu.OnayBekliyor };
        var remaining = Row() with { DenemeId = null, Karar = null, Durum = null, Kredi = null };
        var model = DersIlerlemeKurali.Hesapla([pending, remaining], 1);
        Assert.Equal(1, model.BekleyenListeSayisi); Assert.Equal(0, model.TamamlananSayisi); Assert.Equal(1, model.KalanSayisi);
        Assert.Null(model.KalanKredi); Assert.Equal(5m, model.KalanAkts);
    }

    [Fact]
    public void BosProgramIcinSahteKuralVeyaBasariUretilmez()
    {
        var model = DersIlerlemeKurali.Hesapla([], 0);
        Assert.Empty(model.Dersler); Assert.Equal(0m, model.TamamlananAkts); Assert.Equal(0m, model.KalanAkts);
    }

    [Fact]
    public void KredisizBasariliDersKrediYukuOlusturmaz()
    {
        var model = DersIlerlemeKurali.Hesapla([Row() with { Kredi = 0m, Akts = 5m }], 0);
        Assert.Equal(1, model.TamamlananSayisi);
        Assert.Equal(0m, model.TamamlananKredi);
        Assert.Equal(5m, model.TamamlananAkts);
    }
}
