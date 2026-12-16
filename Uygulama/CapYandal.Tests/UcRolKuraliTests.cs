using System.ComponentModel.DataAnnotations;
using System.Reflection;
using CapYandal.Web.Controllers;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Paneller;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CapYandal.Tests;

public sealed class UcRolKuraliTests
{
    [Theory]
    [InlineData(UygulamaRolleri.Ogrenci, true)]
    [InlineData(UygulamaRolleri.Koordinator, true)]
    [InlineData(UygulamaRolleri.BolumBaskani, true)]
    [InlineData("PersonelYetkilisi", false)]
    [InlineData("Admin", false)]
    [InlineData("koordinator", false)]
    [InlineData("", false)]
    public void YalnizUcTanimliRolKabulEdilir(string rol, bool beklenen) =>
        Assert.Equal(beklenen, UygulamaRolleri.GecerliTekRol([rol]));

    [Fact]
    public void BosTekrarliVeyaBirlesikRollerReddedilir()
    {
        Assert.False(UygulamaRolleri.GecerliTekRol([]));
        Assert.False(UygulamaRolleri.GecerliTekRol([UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani]));
        Assert.False(UygulamaRolleri.GecerliTekRol([UygulamaRolleri.Ogrenci, UygulamaRolleri.Koordinator]));
        Assert.False(UygulamaRolleri.GecerliTekRol([UygulamaRolleri.Koordinator, UygulamaRolleri.Koordinator]));
        Assert.False(UygulamaRolleri.GecerliTekRol([UygulamaRolleri.Koordinator, "PersonelYetkilisi"]));
    }

    [Theory]
    [InlineData("PersonelYetkilisi")]
    [InlineData("Admin")]
    [InlineData("Koordinator,BolumBaskani")]
    [InlineData("Ogrenci,Koordinator")]
    [InlineData("Koordinator,PersonelYetkilisi")]
    public async Task EskiVeBirlesikRolProgramSorgusunaGirmedenReddedilir(string roller)
    {
        await using var db = VeriBaglantisiOlmadan();
        using var users = new RolOkumaYoneticisi(db, roller.Split(','));
        var answer = await new HesapErisimi(db, users).OkuAsync(new()
            { Id = Guid.NewGuid(), AktifMi = true, EmailConfirmed = true });
        Assert.False(answer.Izinli);
        Assert.False(answer.ParolaDegisikligiGerekli);
    }

    [Theory]
    [InlineData(UygulamaRolleri.Koordinator, true, true, true)]
    [InlineData(UygulamaRolleri.BolumBaskani, true, true, true)]
    [InlineData(UygulamaRolleri.Koordinator, false, true, false)]
    [InlineData(UygulamaRolleri.BolumBaskani, true, false, false)]
    public async Task PersonelEtkinlikVeDogrulamaGerektirir(string rol, bool aktif, bool dogrulanmis, bool beklenen)
    {
        await using var db = VeriBaglantisiOlmadan();
        using var users = new RolOkumaYoneticisi(db, [rol]);
        var result = await new HesapErisimi(db, users).OkuAsync(new()
            { Id = Guid.NewGuid(), AktifMi = aktif, EmailConfirmed = dogrulanmis });
        Assert.Equal(beklenen, result.Izinli);
    }

    [Fact]
    public void PersonelVeGorusmeYazmaUclariYalnizKoordinatoreAciktir()
    {
        Assert.Equal(UygulamaRolleri.Koordinator, typeof(PersonelHesapController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Equal(UygulamaRolleri.Koordinator, typeof(GorusmeController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        foreach (var action in new[] { "Hazirla", "Davet", "GorevAta" })
            Assert.NotNull(typeof(PersonelHesapController).GetMethod(action)!.GetCustomAttribute<HttpPostAttribute>());
        Assert.Null(typeof(PanelController).GetMethod("Personel"));
        Assert.Null(typeof(PanelController).Assembly.GetType("CapYandal.Web.Controllers.PersonelGorevDevriController"));
    }

    [Fact]
    public void GorevAtamaModeliBosKimlikVeYanlisRoluKabulEtmez()
    {
        Assert.False(Gecerli(new() { KullaniciId = Guid.Empty, Rol = UygulamaRolleri.Koordinator }));
        Assert.False(Gecerli(new() { KullaniciId = Guid.NewGuid(), Rol = UygulamaRolleri.Ogrenci }));
        Assert.False(Gecerli(new() { KullaniciId = Guid.NewGuid(), Rol = "PersonelYetkilisi" }));
        Assert.True(Gecerli(new() { KullaniciId = Guid.NewGuid(), Rol = UygulamaRolleri.Koordinator }));
        Assert.True(Gecerli(new() { KullaniciId = Guid.NewGuid(), Rol = UygulamaRolleri.BolumBaskani }));
    }

    [Fact]
    public void HesapYonetimiOgrenciVeBaskanMenusundeYoktur()
    {
        Assert.Contains("Hesap Yönetimi", PanelBolumleri.Koordinator);
        Assert.DoesNotContain("Hesap Yönetimi", PanelBolumleri.Ogrenci);
        Assert.DoesNotContain("Hesap Yönetimi", PanelBolumleri.Baskan);
        Assert.DoesNotContain("Zimbra", PanelBolumleri.Koordinator);
    }

    private static bool Gecerli(PersonelGorevAtaModeli model) =>
        Validator.TryValidateObject(model, new(model), [], true);

    private static AppDbContext VeriBaglantisiOlmadan() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer("Server=not-used.invalid;Database=NotUsed;Integrated Security=True").Options);

    private sealed class RolOkumaYoneticisi(AppDbContext db, string[] roller) : UserManager<UygulamaKullanicisi>(
        new UserStore<UygulamaKullanicisi, IdentityRole<Guid>, AppDbContext, Guid>(db),
        Microsoft.Extensions.Options.Options.Create(new IdentityOptions()), new PasswordHasher<UygulamaKullanicisi>(), [], [],
        new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), new ServiceCollection().BuildServiceProvider(),
        NullLogger<UserManager<UygulamaKullanicisi>>.Instance)
    {
        public override Task<IList<string>> GetRolesAsync(UygulamaKullanicisi user) => Task.FromResult<IList<string>>(roller);
    }
}
