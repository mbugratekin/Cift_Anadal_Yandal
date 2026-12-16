using System.Data;
using System.Net;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Hesap;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task UcRol_SentetikHesapVeAuditRollbackSonrasiYoktur()
    {
        Guid actorId, targetId;
        await using (var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, isolationLevel: IsolationLevel.Serializable))
        {
            actorId = fixture.User.Id;
            using var scope = fixture.Factory.Services.CreateScope();
            var accounts = scope.ServiceProvider.GetRequiredService<PersonelErisimServisi>();
            var result = await accounts.HazirlaAsync(actorId, new()
            {
                Ad = "Sentetik", Soyad = "Yokluk", KullaniciAdi = "sentetik.yokluk",
                KurumsalEposta = $"yokluk-{Guid.NewGuid():N}@selcuk.edu.tr", Rol = UygulamaRolleri.BolumBaskani
            });
            Assert.Equal(PersonelHesapSonucu.Hazirlandi, result.Durum);
            targetId = result.Id!.Value;
        }
        await using var connection = new SqlConnection(YalitilmisSqlKabul.Baglanti);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME(), (SELECT COUNT(*) FROM Kullanicilar WHERE Id IN (@actor,@target)), (SELECT COUNT(*) FROM DegisiklikGecmisi WHERE YapanKullaniciId=@actor OR VarlikAnahtari=@key)";
        command.Parameters.AddWithValue("@actor", actorId);
        command.Parameters.AddWithValue("@target", targetId);
        command.Parameters.AddWithValue("@key", targetId.ToString());
        await using var rows = await command.ExecuteReaderAsync();
        Assert.True(await rows.ReadAsync());
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", rows.GetString(0));
        Assert.Equal(0, rows.GetInt32(1));
        Assert.Equal(0, rows.GetInt32(2));
    }

    [SqlServerFact]
    public async Task UcRol_BaskanDenetimGecmisiniYalnizOkur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.BolumBaskani);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), YapanKullaniciId = fixture.User.Id,
                IslemAni = DateTimeOffset.UtcNow, VarlikTuru = "ProgramTakipNotu", VarlikAnahtari = "denetim",
                Islem = "ProgramTakipNotuDuzenle", OncekiDeger = "{\"Metin\":\"eski\"}", YeniDeger = "{\"Metin\":\"<script>sentetik</script>\"}" });
            await db.SaveChangesAsync();
        }
        await fixture.Login();
        var response = await fixture.Client.GetAsync("/IslemGecmisi");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Koordinatör notu", WebUtility.HtmlDecode(html));
        Assert.Contains("&lt;script&gt;sentetik&lt;/script&gt;", html);
        Assert.DoesNotContain("<script>sentetik</script>", html);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await fixture.Client.PostAsync("/IslemGecmisi", new FormUrlEncodedContent([]))).StatusCode);
    }

    [SqlServerFact]
    public async Task UcRol_EskiYetkilininHesabiKorunurAmaGirisReddedilir()
    {
        await using var fixture = await Fixture.Create("PersonelYetkilisi");
        var response = await fixture.Login();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bilgilerinizi kontrol edip tekrar deneyin.", await Body(response));
        Assert.DoesNotContain(response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            x => x.StartsWith("__Host-CapYandal="));
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = await users.FindByIdAsync(fixture.User.Id.ToString());
        Assert.NotNull(user);
        Assert.Equal(new[] { "PersonelYetkilisi" }, await users.GetRolesAsync(user));
    }

    [SqlServerFact]
    public async Task UcRol_BaskanHesapVeGorusmeYazamaz()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.BolumBaskani);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync("/Panel/Ogrenciler")).StatusCode);
        foreach (var path in new[] { "/PersonelHesap/Hazirla", "/PersonelHesap/Davet", "/PersonelHesap/GorevAta", "/Gorusme/Kaydet" })
        {
            var denied = await fixture.Client.PostAsync(path, new FormUrlEncodedContent([]));
            Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
            Assert.Contains("/Hesap/Yetkisiz", denied.Headers.Location!.ToString());
        }
        var html = await Body(await fixture.Client.GetAsync("/Panel/Ogrenciler"));
        Assert.DoesNotContain("Hesap Yönetimi", html);
        Assert.DoesNotContain("/Gorusme/Kaydet", html);
    }

    [SqlServerFact]
    public async Task UcRol_BirlesikRolEskiCookieyiVeYeniGirisiReddeder()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        await fixture.Login();
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            Assert.True((await roles.CreateAsync(new() { Id = Guid.NewGuid(), Name = UygulamaRolleri.BolumBaskani })).Succeeded);
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var user = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
            Assert.True((await users.AddToRoleAsync(user, UygulamaRolleri.BolumBaskani)).Succeeded);
        }
        var denied = await fixture.Client.GetAsync("/Panel/Koordinator");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("/Hesap/Giris", denied.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await fixture.Login()).StatusCode);
    }

    [SqlServerFact]
    public async Task UcRol_KoordinatorHazirHesabaIlkGoreviVerirEskiDavetiReddeder()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, emailEnabled: true,
            isolationLevel: IsolationLevel.Serializable);
        await fixture.Login();
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            Assert.True((await roles.CreateAsync(new() { Id = Guid.NewGuid(), Name = UygulamaRolleri.BolumBaskani })).Succeeded);
        }
        var fields = new Dictionary<string, string>
        {
            ["Ad"] = "Sentetik", ["Soyad"] = "Görevli", ["KullaniciAdi"] = "sentetik.yeni",
            ["KurumsalEposta"] = $"hazirlik-{Guid.NewGuid():N}@selcuk.edu.tr", ["Rol"] = UygulamaRolleri.BolumBaskani
        };
        Assert.Equal(HttpStatusCode.OK, (await fixture.Post("/PersonelHesap/Hazirla", fields, "/PersonelHesap")).StatusCode);
        Guid targetId;
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var user = (await users.FindByNameAsync("sentetik.yeni"))!;
            targetId = user.Id;
            Assert.False(user.AktifMi);
            Assert.Empty(await users.GetRolesAsync(user));
        }
        var command = new Dictionary<string, string> { ["KullaniciId"] = targetId.ToString(), ["Rol"] = UygulamaRolleri.BolumBaskani };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await fixture.Client.PostAsync("/PersonelHesap/GorevAta", new FormUrlEncodedContent(command))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await fixture.Post("/PersonelHesap/GorevAta", new Dictionary<string, string>(command), "/PersonelHesap")).StatusCode);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var user = (await users.FindByIdAsync(targetId.ToString()))!;
            Assert.True((await users.AddPasswordAsync(user, fixture.Password)).Succeeded);
            user.EmailConfirmed = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }
        Assert.Equal(HttpStatusCode.OK,
            (await fixture.Post("/PersonelHesap/GorevAta", new Dictionary<string, string>(command), "/PersonelHesap")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await fixture.Post("/PersonelHesap/GorevAta", new Dictionary<string, string>(command), "/PersonelHesap")).StatusCode);
        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = (await users.FindByIdAsync(targetId.ToString()))!;
            Assert.True(user.AktifMi);
            Assert.Equal(new[] { UygulamaRolleri.BolumBaskani }, await users.GetRolesAsync(user));
            Assert.Null(await users.GetAuthenticationTokenAsync(user, "CapYandal", "PersonelHazirlananGorev"));
            Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(x => x.VarlikTuru == "PersonelGorevAtama" && x.VarlikAnahtari == targetId.ToString()));
            var before = fixture.EpostaGonderici.Iletiler.Count;
            var sender = scope.ServiceProvider.GetRequiredService<PersonelErisimServisi>();
            Assert.Equal(PersonelHesapSonucu.UygunDegil, await sender.DavetEtAsync(fixture.User.Id, targetId));
            Assert.Equal(before, fixture.EpostaGonderici.Iletiler.Count);
        }
    }

    [SqlServerFact]
    public async Task UcRol_KapatilanKoordinatorDavetTokeniVeyaEpostaUretemez()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator, emailEnabled: true,
            isolationLevel: IsolationLevel.Serializable);
        using var scope = fixture.Factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var accounts = scope.ServiceProvider.GetRequiredService<PersonelErisimServisi>();
        var prepared = await accounts.HazirlaAsync(fixture.User.Id, new PersonelHesapModeli
        {
            Ad = "Sentetik", Soyad = "Hazırlık", KullaniciAdi = "sentetik.bekleyen",
            KurumsalEposta = $"bekleyen-{Guid.NewGuid():N}@selcuk.edu.tr", Rol = UygulamaRolleri.BolumBaskani
        });
        Assert.Equal(PersonelHesapSonucu.Hazirlandi, prepared.Durum);
        var actor = (await users.FindByIdAsync(fixture.User.Id.ToString()))!;
        actor.AktifMi = false;
        Assert.True((await users.UpdateAsync(actor)).Succeeded);
        Assert.Equal(PersonelHesapSonucu.IzinYok, await accounts.DavetEtAsync(actor.Id, prepared.Id!.Value));
        Assert.Empty(fixture.EpostaGonderici.Iletiler);
        var target = (await users.FindByIdAsync(prepared.Id.Value.ToString()))!;
        Assert.Null(await users.GetAuthenticationTokenAsync(target, "CapYandal", "AktifPersonelParolaId"));
    }
}
