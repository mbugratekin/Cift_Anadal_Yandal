using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Models;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CapYandal.Tests;

public sealed class TakipNotuIptalTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public async Task GerekcesizDuzenlemeVeriyeErisilmedenReddedilir(string? reason)
    {
        var input = new ProgramTakipNotuDuzenleModeli { ProgramId = Guid.NewGuid(), NotId = Guid.NewGuid(), Surum = new byte[8], Metin = "Yeni metin", Gerekce = reason! };
        var service = new ProgramTakipNotuServisi(null!, null!, null!, NullLogger<ProgramTakipNotuServisi>.Instance);
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await service.DuzenleAsync(Guid.NewGuid(), input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public async Task GerekcesizIptalVeriyeErisilmedenReddedilir(string? reason)
    {
        var input = new ProgramTakipNotuSilModeli { ProgramId = Guid.NewGuid(), NotId = Guid.NewGuid(), Surum = new byte[8], Gerekce = reason! };
        Assert.False(Validator.TryValidateObject(input, new(input), new List<ValidationResult>(), true));
        var service = new ProgramTakipNotuServisi(null!, null!, null!, NullLogger<ProgramTakipNotuServisi>.Instance);
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await service.SilAsync(Guid.NewGuid(), input));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void GerekceUzunluguSinirlanir(int length, bool expected)
    {
        var input = new ProgramTakipNotuSilModeli { ProgramId = Guid.NewGuid(), NotId = Guid.NewGuid(), Surum = new byte[8], Gerekce = new string('a', length) };
        Assert.Equal(expected, Validator.TryValidateObject(input, new(input), new List<ValidationResult>(), true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KaliciNotFizikselSilinemezVeIptaliKaldirilamaz(bool physicalDelete)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var note = new ProgramTakipNotu { Id = Guid.NewGuid(), Metin = "Kalıcı not", SilindiMi = true }; db.Attach(note);
        if (physicalDelete) db.Remove(note); else note.SilindiMi = false;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
}
