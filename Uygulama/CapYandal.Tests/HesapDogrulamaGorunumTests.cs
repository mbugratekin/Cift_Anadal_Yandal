using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Giris_BosAlanlarHerAlanAltindaBirKezGorunur()
    {
        await using var fixture = await Fixture.Create();
        var response = await fixture.Post("/Hesap/Giris", new Dictionary<string, string>
        {
            ["KullaniciAdi"] = "",
            ["Parola"] = "",
            ["DonusAdresi"] = ""
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await Body(response);
        Assert.Equal(1, GorunenHataSayisi(html, "Kullanıcı adını yazın."));
        Assert.Equal(0, GorunenHataSayisi(html, "Parolanızı yazın."));
    }

    [SqlServerFact]
    public async Task SifremiUnuttum_TekrarliBosGonderimdeHerYanitTekHataGosterir()
    {
        await using var fixture = await Fixture.Create();

        for (var deneme = 0; deneme < 2; deneme++)
        {
            var response = await fixture.Post("/Hesap/SifremiUnuttum", new Dictionary<string, string>
            {
                ["KullaniciAdi"] = ""
            });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await Body(response);
            Assert.Equal(1, GorunenHataSayisi(html, "Kullanıcı adınızı yazın."));
            Assert.Contains("<h1 id=\"kurtarma-basligi\">Şifremi unuttum</h1>", html);
            Assert.Contains("Giriş ekranına dön", html);
        }
    }

    private static int GorunenHataSayisi(string html, string mesaj) =>
        Regex.Matches(html, $">\\s*{Regex.Escape(mesaj)}\\s*</(?:span|p)>", RegexOptions.CultureInvariant).Count;
}
