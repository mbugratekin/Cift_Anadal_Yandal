using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProgramTakipNotuDuzenlemeTests
{
    private static ProgramTakipNotuDuzenleModeli Gecerli() => new()
    {
        NotId = Guid.NewGuid(), ProgramId = Guid.NewGuid(), Metin = "Takip notu", Surum = new byte[8], Gerekce = "Hatalı not bilgisi düzeltildi."
    };

    private static bool Dogrula(ProgramTakipNotuDuzenleModeli model) => Validator.TryValidateObject(
        model, new ValidationContext(model), new List<ValidationResult>(), true);

    // Gecersiz giris ve iptal, Identity/SQL bagimliliklarina erisilmeden donmelidir.
    private static ProgramTakipNotuServisi Servis() => new(null!, null!, null!,
        NullLogger<ProgramTakipNotuServisi>.Instance);

    [Fact]
    public void NotVeProgramKimlikleriZorunludur()
    {
        var model = Gecerli();
        Assert.True(Dogrula(model));
        model.NotId = Guid.Empty;
        Assert.False(Dogrula(model));
        model.NotId = Guid.NewGuid();
        model.ProgramId = Guid.Empty;
        Assert.False(Dogrula(model));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public void SurumSekizBaytOlmalidir(int uzunluk)
    {
        var model = Gecerli();
        model.Surum = uzunluk < 0 ? null! : new byte[uzunluk];
        Assert.False(Dogrula(model));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public void BosMetinReddedilir(string? metin)
    {
        var model = Gecerli();
        model.Metin = metin!;
        Assert.False(Dogrula(model));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void MetinSiniriKorunur(int uzunluk, bool beklenen)
    {
        var model = Gecerli();
        model.Metin = new string('a', uzunluk);
        Assert.Equal(beklenen, Dogrula(model));
    }

    [Fact]
    public void MetinDegistirilmezVeSunucuAlanlariFormdaYoktur()
    {
        var model = Gecerli();
        model.Metin = "  takip  ";
        Assert.True(Dogrula(model));
        Assert.Equal("  takip  ", model.Metin);
        Assert.Equal(new[] { "Gerekce", "Metin", "NotId", "ProgramId", "Surum" },
            typeof(ProgramTakipNotuDuzenleModeli).GetProperties().Select(p => p.Name).OrderBy(n => n).ToArray());
    }

    [Fact]
    public async Task GecersizGirisSqlVeyaIdentityCagirmadanReddedilir()
    {
        var servis = Servis();
        var actor = Guid.NewGuid();
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.EkleAsync(actor, null!));
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.EkleAsync(actor, new()));
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.EkleAsync(Guid.Empty,
            new() { ProgramId = Guid.NewGuid(), Metin = "Not" }));
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.DuzenleAsync(actor, null!));
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.DuzenleAsync(actor, new()));
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.DuzenleAsync(Guid.Empty, Gecerli()));
        var model = Gecerli();
        model.Surum = new byte[7];
        Assert.Equal(ProgramTakipNotuSonucu.Gecersiz, await servis.DuzenleAsync(actor, model));
    }

    [Fact]
    public async Task IptalYutulmaz()
    {
        var token = new CancellationToken(true);
        var servis = Servis();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servis.EkleAsync(Guid.NewGuid(),
            new() { ProgramId = Guid.NewGuid(), Metin = "Not" }, token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servis.DuzenleAsync(Guid.NewGuid(), Gecerli(), token));
    }
}
