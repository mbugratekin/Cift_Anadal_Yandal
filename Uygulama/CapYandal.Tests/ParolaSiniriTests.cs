using System.ComponentModel.DataAnnotations;
using System.Net;
using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public sealed class ParolaSiniriTests
{
    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void UcYeniParolaModeliAyniAraligiKullanir(int length, bool expected)
    {
        foreach (var model in new object[] { new IlkSifreModel(), new SifreDegistirModel(), new SifreSifirlamaModel() })
            Assert.Equal(expected, Validator.TryValidateProperty("Aa1!" + new string('x', length - 4),
                new ValidationContext(model) { MemberName = "YeniParola" }, []));
    }

    [Theory]
    [InlineData("Aa1! abc")]
    [InlineData(" Aa1!abc")]
    [InlineData("Aa1!abc ")]
    [InlineData("Aa1!\tabc")]
    public void ParolaModelleriBoslukKarakterleriniReddeder(string password)
    {
        foreach (var model in new object[] { new GirisModel(), new IlkSifreModel(), new SifreDegistirModel(), new SifreSifirlamaModel() })
        {
            var member = model is GirisModel ? "Parola" : "YeniParola";
            var errors = new List<ValidationResult>();
            Assert.False(Validator.TryValidateProperty(password,
                new ValidationContext(model) { MemberName = member }, errors));
            Assert.Contains(errors, error => error.ErrorMessage == "Şifrede boşluk kullanılamaz.");
        }
    }

    [Theory]
    [InlineData("koordinator hesap")]
    [InlineData(" koordinator")]
    [InlineData("koordinator ")]
    [InlineData("koordinator\thesap")]
    public void KullaniciAdiModelleriBoslukKarakterleriniReddeder(string userName)
    {
        foreach (var model in new object[] { new GirisModel(), new SifreSifirlamaTalebiModel(), new PersonelHesapModeli() })
        {
            var errors = new List<ValidationResult>();
            Assert.False(Validator.TryValidateProperty(userName,
                new ValidationContext(model) { MemberName = "KullaniciAdi" }, errors));
            Assert.Contains(errors, error => error.ErrorMessage == "Kullanıcı adında boşluk kullanılamaz.");
        }
    }
}

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task YeniParolaSinirlariVeGuvenlikBasliklariSunucudaKorunur()
    {
        await using var fixture = await Fixture.Create();
        var initial = await fixture.Client.GetAsync("/Hesap/Giris");
        var cookies = initial.Headers.GetValues("Set-Cookie").ToArray();
        Assert.Contains(cookies, c => c.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
        Assert.All(cookies, c => Assert.Contains("secure", c, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        var page = await fixture.Client.GetAsync("/Hesap/ParolaDegistir");
        Assert.Equal("nosniff", Assert.Single(page.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(page.Headers.GetValues("Referrer-Policy")));
        Assert.Equal("SAMEORIGIN", Assert.Single(page.Headers.GetValues("X-Frame-Options")));
        var csp = Assert.Single(page.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("style-src 'self';", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.Contains("object-src 'none'", csp);
        Assert.Contains("frame-ancestors 'self'", csp);
        foreach (var length in new[] { 7, 21 })
        {
            var invalid = "Aa1!" + new string('x', length - 4);
            var rejected = await fixture.Post("/Hesap/ParolaDegistir", new Dictionary<string, string> {
                ["MevcutParola"] = fixture.Password, ["YeniParola"] = invalid, ["YeniParolaTekrar"] = invalid });
            Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
            Assert.Contains("8–20", WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));
        }
        var valid = "Aa1!abcd";
        var changed = await fixture.Post("/Hesap/ParolaDegistir", new Dictionary<string, string> {
            ["MevcutParola"] = fixture.Password, ["YeniParola"] = valid, ["YeniParolaTekrar"] = valid });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        Assert.Equal("/Hesap/Giris", changed.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login(valid)).StatusCode);
    }

    [SqlServerFact]
    public async Task ParolaDegistirHizSiniriOnBirinciIstekteDevreyeGirer()
    {
        await using var fixture = await Fixture.Create();
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        var page = await fixture.Client.GetAsync("/Hesap/ParolaDegistir");
        var html = await page.Content.ReadAsStringAsync();
        var match = System.Text.RegularExpressions.Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success);
        var token = WebUtility.HtmlDecode(match.Groups[1].Value);
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["MevcutParola"] = "yanlis-" + Guid.NewGuid().ToString("N"),
            ["YeniParola"] = "Aa1!abcd9",
            ["YeniParolaTekrar"] = "Aa1!abcd9"
        };
        for (var attempt = 0; attempt < 9; attempt++)
            Assert.Equal(HttpStatusCode.OK, (await fixture.Client.PostAsync("/Hesap/ParolaDegistir", new FormUrlEncodedContent(fields))).StatusCode);
        var throttled = await fixture.Client.PostAsync("/Hesap/ParolaDegistir", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.Equal("60", Assert.Single(throttled.Headers.GetValues("Retry-After")));
    }
}
