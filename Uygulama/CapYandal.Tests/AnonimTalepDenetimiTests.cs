using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CapYandal.Tests;

public sealed class AnonimTalepDenetimiTests
{
    // Aktör istisnası — yalnız iki teknik talep anonim olabilir; iş değişikliği bu yoldan geçirilemez.
    [Theory]
    [InlineData("GuvenlikTalebi", "GirisTalebi", true)]
    [InlineData("GuvenlikTalebi", "ParolaSifirlamaTalebi", true)]
    [InlineData("GuvenlikTalebi", "BilgiDegistir", false)]
    [InlineData("DersSecimi", "DersListesiDuzelt", false)]
    [InlineData("Oturum", "OturumGiris", false)]
    [InlineData("GanoKaydi", "GanoDuzenle", false)]
    public async Task KimliksizKayitYalnizTeknikTalepteKabulEdilir(string entity, string operation, bool allowed)
    {
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=not-used.invalid;Database=NotUsed;Integrated Security=True")
            .AddInterceptors(new YazmayiBastir()).Options);
        db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = entity, Islem = operation,
            VarlikAnahtari = Guid.NewGuid().ToString(), IslemAni = DateTimeOffset.UtcNow });
        if (allowed) Assert.Equal(1, await db.SaveChangesAsync());
        else await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private sealed class YazmayiBastir : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }
}
