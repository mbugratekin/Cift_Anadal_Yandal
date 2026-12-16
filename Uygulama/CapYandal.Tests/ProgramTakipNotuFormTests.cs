using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProgramTakipNotuFormTests
{
    private static ProgramTakipNotuEkleModeli Gecerli() => new()
    {
        ProgramId = Guid.NewGuid(), Metin = "Takip notu"
    };

    private static bool Dogrula(ProgramTakipNotuEkleModeli model) => Validator.TryValidateObject(
        model, new ValidationContext(model), new List<ValidationResult>(), validateAllProperties: true);

    [Fact]
    public void ProgramIdZorunludur()
    {
        var model = Gecerli();
        model.ProgramId = Guid.Empty;
        Assert.False(Dogrula(model));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public void BosNotReddedilir(string? metin)
    {
        var model = Gecerli();
        model.Metin = metin!;
        Assert.False(Dogrula(model));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void NotUzunluguSinirlanir(int uzunluk, bool beklenen)
    {
        var model = Gecerli();
        model.Metin = new string('a', uzunluk);
        Assert.Equal(beklenen, Dogrula(model));
    }

    [Fact]
    public void MetinGirdisiDegistirilmedenKorunur()
    {
        const string metin = "  not metni  ";
        var model = Gecerli();
        model.Metin = metin;
        Assert.True(Dogrula(model));
        Assert.Equal(metin, model.Metin);
    }
}
