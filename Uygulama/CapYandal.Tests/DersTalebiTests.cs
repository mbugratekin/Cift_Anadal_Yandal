using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Controllers;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CapYandal.Tests;

public sealed class DersTalebiTests
{
    private static DersTalebiModeli Input() => new() { IstekId = Guid.NewGuid(), DersKodu = "3311000", DersAdi = "Sentetik ders", Aciklama = "Katalogda bulunamadı." };
    private static bool Valid(object model) => Validator.TryValidateObject(model, new(model), new List<ValidationResult>(), true);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(" \t ")]
    public void BosKodVeyaAdlaTaslakGonderilemez(string? text)
    {
        var input = Input(); input.DersKodu = text!; Assert.False(Valid(input));
        input = Input(); input.DersAdi = text!; Assert.False(Valid(input));
    }
    [Fact]
    public void KimlikUzunlukVeKontrolKarakterleriDogrulanir()
    {
        var input = Input(); input.IstekId = Guid.Empty; Assert.False(Valid(input));
        input = Input(); input.DersKodu = new string('1', 51); Assert.False(Valid(input));
        input = Input(); input.DersAdi = new string('A', 251); Assert.False(Valid(input));
        input = Input(); input.Aciklama = new string('A', 1001); Assert.False(Valid(input));
        input = Input(); input.DersKodu = "3311000\nDers adı:"; Assert.False(Valid(input));
    }
    [Fact]
    public void MesajAlanlardanHazirlanirVeKatalogKomutuDegildir()
    {
        var input = Input(); input.DersAdi = "  Sentetik ders  "; Assert.True(Valid(input));
        Assert.Contains("Ders adı: Sentetik ders\n", input.MesajMetni());
        Assert.True(input.MesajMetni().Length < 2000);
        Assert.DoesNotContain(typeof(DersTalebiModeli).GetProperties(), p => p.Name is "OgrenciId" or "ProgramId" or "Metin");
    }
    [Fact]
    public void TalepPostuOgrenciVeCsrfIleSinirlidir()
    {
        Assert.Equal(UygulamaRolleri.Ogrenci, Assert.Single(typeof(DersTalebiController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()).Roles);
        var post = typeof(DersTalebiController).GetMethod("Gonder")!;
        Assert.Single(post.GetCustomAttributes(typeof(HttpPostAttribute), true));
        Assert.Single(post.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true));
    }
}
