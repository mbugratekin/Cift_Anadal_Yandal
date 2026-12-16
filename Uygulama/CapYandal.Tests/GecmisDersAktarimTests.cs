using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Controllers;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class GecmisDersAktarimTests
{
    private static GecmisDersAktarimModeli Input() => new() { ProgramId = Guid.NewGuid(), DonemId = Guid.NewGuid(),
        ProgramSurum = "AAAAAAAAAAA=", DonemSurum = "AAAAAAAAAAA=", SablonSurum = "AAAAAAAAAAA=", Gerekce = "Eski onaylı transkript kontrol edildi.",
        Satirlar = [new() { DersId = Guid.NewGuid(), Durum = DersDenemeDurumu.Kaldi, Not = "FF" }] };
    private static bool Valid(object value) => Validator.TryValidateObject(value, new(value), new List<ValidationResult>(), true);

    [Fact]
    public void TopluAktarimIlkKatalogKimliginiVeGerekceyiIster()
    {
        var model = Input(); Assert.True(Valid(model));
        model.Gerekce = " "; Assert.False(Valid(model));
        model = Input(); model.Satirlar[0].DersId = Guid.Empty; Assert.False(Valid(model));
        model = Input(); model.ProgramId = Guid.Empty; Assert.False(Valid(model));
    }
    [Fact]
    public void MukkerrerBosVeAsiriSatirlarReddedilir()
    {
        var model = Input(); model.Satirlar.Add(model.Satirlar[0]); Assert.False(Valid(model));
        model = Input(); model.Satirlar.Clear(); Assert.False(Valid(model));
        model.Satirlar = Enumerable.Range(0, 101).Select(_ => new GecmisDersSatiri { DersId = Guid.NewGuid() }).ToList(); Assert.False(Valid(model));
        model.Satirlar = [null!]; Assert.False(Valid(model));
    }
    [Fact]
    public void GecilenDonemVeNotUzunluguDogrulanir()
    {
        var model = Input(); model.Satirlar[0].Durum = DersDenemeDurumu.Gecti; Assert.False(Valid(model));
        model.Satirlar[0].GecilenDonemId = model.DonemId; Assert.True(Valid(model));
        model.Satirlar[0].Not = new string('A', 33); Assert.False(Valid(model));
        model.Satirlar[0].Not = "AA"; model.Satirlar[0].Durum = DersDenemeDurumu.Muaf; Assert.False(Valid(model));
    }
    [Fact]
    public void MuafAktarimiHarfVeSayisalNotuKoruyabilir()
    {
        var model = Input();
        model.Satirlar[0].Durum = DersDenemeDurumu.Muaf;
        model.Satirlar[0].Not = "M";
        Assert.True(Valid(model));
        model.Satirlar[0].Not = "AA";
        model.Satirlar[0].SayisalNot = 92;
        Assert.True(Valid(model));
        model.Satirlar[0].Not = "M";
        model.Satirlar[0].Durum = DersDenemeDurumu.Kaldi;
        Assert.False(Valid(model));
    }
    [Fact]
    public async Task GecersizKomutVeriyeErismez()
    {
        var service = new GecmisDersAktarimServisi(null!, null!, null!, null!, TimeProvider.System, NullLogger<GecmisDersAktarimServisi>.Instance);
        Assert.Equal(DersDenemeSonucu.Gecersiz, (await service.AktarAsync(Guid.Empty, Input(), default)).Sonuc);
        var model = Input(); model.Satirlar.Clear();
        Assert.Equal(DersDenemeSonucu.Gecersiz, (await service.AktarAsync(Guid.NewGuid(), model, default)).Sonuc);
    }
    [Fact]
    public void AktarimYalnizKoordinatorVeCsrfPostIleAciktir()
    {
        var controller = typeof(GecmisDersAktarimController);
        Assert.Equal(UygulamaRolleri.Koordinator, Assert.Single(controller.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()).Roles);
        var method = controller.GetMethod("Kaydet")!;
        Assert.Single(method.GetCustomAttributes(typeof(HttpPostAttribute), true));
        Assert.Single(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ListeKaynakIsaretiDegistirilemez(bool initial)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var row = new DersSecimi { Id = Guid.NewGuid(), GecmisAktarimiMi = initial }; db.Attach(row);
        row.GecmisAktarimiMi = !initial;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
}
