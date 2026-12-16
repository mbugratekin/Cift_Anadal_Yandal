using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public sealed class KurumsalEpostaAlaniTests
{
    [Theory]
    [InlineData("000000001@ogr.selcuk.edu.tr")]
    [InlineData("000000001@OGR.SELCUK.EDU.TR")]
    [InlineData("000000001@ogr.selcuk.edu.tr.example.invalid")]
    [InlineData("000000001@baskaogr.selcuk.edu.tr")]
    public void OgrenciAltAlaniPersonelKaydindaReddedilir(string address)
    {
        Assert.False(Validator.TryValidateProperty(address,
            new ValidationContext(new PersonelHesapModeli()) { MemberName = "KurumsalEposta" }, []));
    }
    [Theory]
    [InlineData("sentetik@selcuk.edu.tr", true)]
    [InlineData("sentetik@SELCUK.EDU.TR", true)]
    [InlineData("sentetik@seluk.edu.tr", false)]
    [InlineData("sentetik@example.invalid", false)]
    [InlineData("sentetik@ogrenci.selcuk.edu.tr", false)]
    [InlineData("sentetik@selcuk.edu.tr.example.invalid", false)]
    [InlineData("sentetik@baskaselcuk.edu.tr", false)]
    [InlineData("sentetik@@selcuk.edu.tr", false)]
    [InlineData("@selcuk.edu.tr", false)]
    [InlineData("sentetik\nx@selcuk.edu.tr", false)]
    [InlineData("", false)]
    public void PersonelKaydindaTamKurumsalAlanAdiGerekir(string address, bool valid)
    {
        foreach (var model in new object[] { new PersonelHesapModeli { KurumsalEposta = address } })
        {
            var actual = model.GetType().GetProperty("KurumsalEposta")!.GetValue(model);
            Assert.Equal(valid, Validator.TryValidateProperty(actual,
                new ValidationContext(model) { MemberName = "KurumsalEposta" }, new List<ValidationResult>()));
        }
    }
}
