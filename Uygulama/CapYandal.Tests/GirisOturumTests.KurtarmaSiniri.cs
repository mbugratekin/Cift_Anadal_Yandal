using System.Globalization;
using System.Net;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    private static async Task KurtarmaBeklemesiniGecir(Fixture fixture)
    {
        using var scope=fixture.Factory.Services.CreateScope();
        var users=scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user=(await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        Assert.True((await users.SetAuthenticationTokenAsync(user,"CapYandal","SonKurtarmaTalepAni",
            DateTimeOffset.UtcNow.AddMinutes(-2).ToString("O",CultureInfo.InvariantCulture))).Succeeded);
    }

    [SqlServerFact]
    public async Task OgrenciVePersonelKurtarmaTekrariBirDakikadaBaglantiyiEzmez()
    {
        foreach(var role in new[]{UygulamaRolleri.Ogrenci,UygulamaRolleri.Koordinator})
        {
            await using var fixture=await Fixture.Create(role:role,emailEnabled:true);
            var fields=new Dictionary<string,string>{{"KullaniciAdi",fixture.User.UserName!}};
            Assert.Equal(HttpStatusCode.Redirect,(await fixture.Post("/Hesap/SifremiUnuttum",fields)).StatusCode);
            var first=Assert.Single(fixture.EpostaGonderici.Iletiler);
            Assert.Equal(HttpStatusCode.Redirect,(await fixture.Post("/Hesap/SifremiUnuttum",fields)).StatusCode);
            Assert.Equal(first,Assert.Single(fixture.EpostaGonderici.Iletiler));
            await KurtarmaBeklemesiniGecir(fixture);
            Assert.Equal(HttpStatusCode.Redirect,(await fixture.Post("/Hesap/SifremiUnuttum",fields)).StatusCode);
            Assert.Equal(2,fixture.EpostaGonderici.Iletiler.Count);
            Assert.NotEqual(first.Govde,fixture.EpostaGonderici.Iletiler.Last().Govde);
        }
    }
}
