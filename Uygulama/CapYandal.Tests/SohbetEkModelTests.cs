using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Sohbet;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class SohbetEkModelTests
{
    private static AppDbContext Context() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);

    [Fact]
    public void MesajBasinaTekEkVeRestrictIliskisiKorunur()
    {
        using var db = Context(); var type = db.Model.FindEntityType(typeof(SohbetMesajEki))!;
        Assert.Contains(type.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(new[] { "SohbetMesajiId" }));
        Assert.Equal(DeleteBehavior.Restrict, Assert.Single(type.GetForeignKeys()).DeleteBehavior);
        Assert.Equal(64, type.FindProperty(nameof(SohbetMesajEki.Sha256))!.GetMaxLength());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KaliciEkDegistirilemezVeyaSilinemez(bool delete)
    {
        using var db = Context(); var row = new SohbetMesajEki { Id = Guid.NewGuid() }; db.Attach(row);
        db.Entry(row).State = delete ? EntityState.Deleted : EntityState.Modified;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task DepoYoksaEkGonderimiVeriyeErismez()
    {
        using var db = Context(); var service = new SohbetServisi(db, null!, null!, TimeProvider.System, NullLogger<SohbetServisi>.Instance);
        using var stream = new MemoryStream([1, 2, 3]);
        var input = new SohbetGonderModel { IstekId = Guid.NewGuid(), OgrenciId = Guid.NewGuid(), Metin = "",
            Ek = new FormFile(stream, 0, stream.Length, "Ek", "sentetik.pdf") };
        Assert.Equal(SohbetSonucu.Basarisiz, await service.GonderAsync(Guid.NewGuid(), input));
    }

    [Fact]
    public async Task MetinVeEkBirlikteBosOlamaz()
    {
        using var db = Context(); var service = new SohbetServisi(db, null!, null!, TimeProvider.System, NullLogger<SohbetServisi>.Instance);
        var input = new SohbetGonderModel { IstekId = Guid.NewGuid(), OgrenciId = Guid.NewGuid(), Metin = "   " };
        Assert.Equal(SohbetSonucu.Gecersiz, await service.GonderAsync(Guid.NewGuid(), input));
    }
}
