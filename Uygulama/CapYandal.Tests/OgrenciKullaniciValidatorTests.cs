using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using Xunit;

namespace CapYandal.Tests;

public sealed class OgrenciKullaniciValidatorTests
{
    [Theory]
    [InlineData("000000001", "000000001", true)]
    [InlineData("123456789", "123456789", true)]
    [InlineData("12345678", "12345678", false)]
    [InlineData("1234567890", "1234567890", false)]
    [InlineData("12345678a", "12345678a", false)]
    [InlineData("12345678 ", "12345678 ", false)]
    [InlineData("１２３４５６７８９", "１２３４５６７８９", false)]
    [InlineData("123456789", "987654321", false)]
    [InlineData("123456789", null, false)]
    public async Task NumaraVeKullaniciAdiBicimiSunucudaKorunur(string number, string? username, bool expected)
    {
        var user = new UygulamaKullanicisi { OgrenciNo = number, UserName = username };
        var result = await new OgrenciKullaniciValidator().ValidateAsync(null!, user);
        Assert.Equal(expected, result.Succeeded);
    }

    [Fact]
    public async Task PersonelKullaniciAdiDokuzRakamlaraSinirlanmaz()
    {
        var user = new UygulamaKullanicisi { UserName = "personel.test" };
        var result = await new OgrenciKullaniciValidator().ValidateAsync(null!, user);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task GeciciOgrenciParolasiReddedilir()
    {
        var user = new UygulamaKullanicisi
        {
            OgrenciNo = "000000001", UserName = "000000001", ParolaDegisikligiZorunlu = true
        };
        var result = await new OgrenciKullaniciValidator().ValidateAsync(null!, user);
        Assert.False(result.Succeeded);
    }
}
