using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public sealed class OgrenciKayitModelTests
{
    private static OgrenciKayitModel Gecerli() => new()
    {
        OgrenciNo = "000000010", Ad = "Test", Soyad = "Öğrencisi",
        KaynakAnaDal = "Test ana dalı",
        Tur = OgrenciProgramTuru.Cap, MufredatSablonId = Guid.NewGuid(),
        KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz
    };

    private static bool DogrulaAlan(OgrenciKayitModel model, string property) => Validator.TryValidateProperty(
        typeof(OgrenciKayitModel).GetProperty(property)!.GetValue(model), new ValidationContext(model) { MemberName = property }, []);

    private static bool Dogrula(OgrenciKayitModel model) => Validator.TryValidateObject(
        model, new ValidationContext(model), new List<ValidationResult>(), true);

    [Theory]
    [InlineData("000000010", true)]
    [InlineData("123456789", true)]
    [InlineData("12345678", false)]
    [InlineData("1234567890", false)]
    [InlineData("12345678a", false)]
    [InlineData("１２３４５６７８９", false)]
    [InlineData("123456789\n", false)]
    [InlineData(" 123456789", false)]
    public void NumaraMetinVeDokuzRakamdir(string number, bool expected)
    {
        var model = Gecerli(); model.OgrenciNo = number;
        Assert.Equal(expected, DogrulaAlan(model, nameof(model.OgrenciNo)));
        Assert.Equal(number, model.OgrenciNo);
    }

    [Theory]
    [InlineData(OgrenciProgramTuru.Cap, true)]
    [InlineData(OgrenciProgramTuru.YanDal, true)]
    [InlineData((OgrenciProgramTuru)0, false)]
    [InlineData((OgrenciProgramTuru)99, false)]
    [InlineData(null, false)]
    public void TekProgramTuruSecilir(OgrenciProgramTuru? type, bool expected)
    {
        var model = Gecerli(); model.Tur = type;
        Assert.Equal(expected, DogrulaAlan(model, nameof(model.Tur)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void AnaDalSiniriKorunur(int length, bool expected)
    {
        var model = Gecerli(); model.KaynakAnaDal = new string('A', length);
        Assert.Equal(expected, DogrulaAlan(model, nameof(model.KaynakAnaDal)));
    }

    [Fact]
    public void MetinlerKirpilirBosAnaDalReddedilir()
    {
        var model = Gecerli();
        model.Ad = " Test "; model.Soyad = " Öğrencisi ";
        model.KaynakAnaDal = " Test ana dalı ";
        Assert.True(DogrulaAlan(model, nameof(model.KaynakAnaDal)));
        Assert.Equal("Test", model.Ad); Assert.Equal("Öğrencisi", model.Soyad);
        Assert.Equal("Test ana dalı", model.KaynakAnaDal);
        model.KaynakAnaDal = " \t\n "; Assert.False(DogrulaAlan(model, nameof(model.KaynakAnaDal)));
    }

    [Theory]
    [InlineData("Ad", " ")]
    [InlineData("Soyad", " ")]
    public void ZorunluKimlikAlanlariDogrulanir(string property, string value)
    {
        var model = Gecerli(); typeof(OgrenciKayitModel).GetProperty(property)!.SetValue(model, value);
        Assert.False(Dogrula(model));
    }

    [Fact]
    public void KabulYiliVeDonemiZorunludur()
    {
        var model = Gecerli(); model.KabulAkademikYilBaslangici = null; Assert.False(Dogrula(model));
        model = Gecerli(); model.KabulYariyili = null; Assert.False(Dogrula(model));
    }

    [Fact]
    public void HedefVeYetkiAlanlariGirdiDegildir()
    {
        foreach (var field in new[] { "HedefBolum", "AktifMi", "EmailConfirmed", "Rol", "Parola", "BaslangicTarihi" })
            Assert.Null(typeof(OgrenciKayitModel).GetProperty(field));
    }
}
