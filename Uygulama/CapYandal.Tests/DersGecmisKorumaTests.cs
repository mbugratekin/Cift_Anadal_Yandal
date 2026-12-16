using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class DersGecmisKorumaTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task GerekcesizListeDuzeltmesiVeriyeErismez(string? reason)
    {
        var service = new DersListeServisi(null!, null!, null!, TimeProvider.System, NullLogger<DersListeServisi>.Instance);
        var result = await service.DuzeltAsync(Guid.NewGuid(), new(Guid.NewGuid(), "AAAAAAAAAAA=", null, [], reason));
        Assert.Equal(DersListeSonucu.Gecersiz, result.Sonuc);
    }

    [Fact]
    public async Task GerekceSiniriVeriyeErisilmedenDogrulanir()
    {
        var service = new DersListeServisi(null!, null!, null!, TimeProvider.System, NullLogger<DersListeServisi>.Instance);
        var result = await service.DuzeltAsync(Guid.NewGuid(), new(Guid.NewGuid(), "AAAAAAAAAAA=", null, [], new string('A', 2001)));
        Assert.Equal(DersListeSonucu.Gecersiz, result.Sonuc);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EskiDersKopyasiDegistirilemezVeyaSilinemez(bool delete)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var row = new DersSecimKalemi { Id = Guid.NewGuid(), DersAdiKopyasi = "Önceki ders" };
        db.Attach(row);
        if (delete) db.Entry(row).State = EntityState.Deleted;
        else { row.DersAdiKopyasi = "Yeni katalog adı"; db.Entry(row).Property(x => x.DersAdiKopyasi).IsModified = true; }
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public void AktifDersTekligiIptalEdilmisKopyayiSilmedenKorunur()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var type = db.Model.FindEntityType(typeof(DersSecimKalemi))!;
        var index = Assert.Single(type.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(new[] { "ListeId", "DersId" }));
        Assert.True(index.IsUnique); Assert.Equal("[IptalAni] IS NULL", index.GetFilter());
    }
}
