using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Hesap;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task DokumanlarEskiAnahtarlaDaYalnizYeniGorunumuAcar()
    {
        await using var fixture = await Fixture.Create(role: UygulamaRolleri.Koordinator);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        foreach (var address in new[] { "/Panel/Dokumanlar", "/Panel/Dokumanlar?yeni=false" })
        {
            var html = WebUtility.HtmlDecode(await fixture.Client.GetStringAsync(address));
            Assert.Contains("documents-new", html);
            Assert.DoesNotContain("Eski Dökümanlar görünümü", html);
        }
    }

    [SqlServerFact]
    public async Task PersonelBaglantidaParolaBelirlerIkinciPostaVeKendiligindenRolYoktur()
    {
        await using var fixture = await Fixture.Create(role: UygulamaRolleri.Koordinator, emailEnabled: true);
        using var scope = fixture.Factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<PersonelErisimServisi>();
        var created = await service.HazirlaAsync(fixture.User.Id, new PersonelHesapModeli
        {
            Ad = "Sentetik", Soyad = "Personel", KullaniciAdi = "test-" + Guid.NewGuid().ToString("N"),
            KurumsalEposta = Guid.NewGuid().ToString("N") + "@selcuk.edu.tr", Rol = UygulamaRolleri.BolumBaskani
        });
        Assert.Equal(PersonelHesapSonucu.Hazirlandi, created.Durum);
        Assert.Equal(PersonelHesapSonucu.Gonderildi, await service.DavetEtAsync(fixture.User.Id, created.Id!.Value));
        var link = Regex.Match(fixture.EpostaGonderici.Iletiler.Last().Govde, @"https://[^\s]+").Value;
        Assert.NotEmpty(link);
        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        var fields = new Dictionary<string, string> { ["UserId"] = query["UserId"].ToString(), ["RequestId"] = query["RequestId"].ToString(), ["Token"] = query["Token"].ToString() };
        var get = await fixture.Client.GetStringAsync(link);
        Assert.Contains("YeniParola", get);
        var empty = await fixture.Post("/PersonelErisim/Onayla", fields, link);
        Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        Assert.Contains("Şifrenizi belirleyin", WebUtility.HtmlDecode(await empty.Content.ReadAsStringAsync()));
        fields["YeniParola"] = "aaaaaaaa"; fields["YeniParolaTekrar"] = "aaaaaaaa";
        Assert.Contains("Şifre koşulları", WebUtility.HtmlDecode(await (await fixture.Post("/PersonelErisim/Onayla", fields, link)).Content.ReadAsStringAsync()));
        var password = Guid.NewGuid().ToString("N")[..12] + "aA1!";
        fields["YeniParola"] = password; fields["YeniParolaTekrar"] = password + "x";
        Assert.Contains("Şifreler aynı", WebUtility.HtmlDecode(await (await fixture.Post("/PersonelErisim/Onayla", fields, link)).Content.ReadAsStringAsync()));
        fields["YeniParolaTekrar"] = password;
        var mailCount = fixture.EpostaGonderici.Iletiler.Count;
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Post("/PersonelErisim/Onayla", fields, link)).StatusCode);
        Assert.Equal(mailCount, fixture.EpostaGonderici.Iletiler.Count);
        using var check = fixture.Factory.Services.CreateScope();
        var users = check.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(created.Id.Value.ToString()))!;
        Assert.True(await users.CheckPasswordAsync(user, password)); Assert.True(user.EmailConfirmed);
        Assert.False(user.AktifMi); Assert.False(user.ParolaDegisikligiZorunlu); Assert.Null(user.GeciciParolaBitisAni);
        Assert.Empty(await users.GetRolesAsync(user));
        Assert.DoesNotContain("name=\"YeniParola\"", await fixture.Client.GetStringAsync(link));
    }
}
