using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace CapYandal.Tests;

public sealed class DenetimGecmisiKorumaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MevcutKayitDegistirilemez(bool varsayilan)
    {
        using var db = Baglantisiz();
        var row = Kayit();
        db.Attach(row);
        row.YeniDeger = "değiştirme girişimi";
        Assert.Throws<InvalidOperationException>(() => { if (varsayilan) db.SaveChanges(); else db.SaveChanges(false); });
    }

    [Fact]
    public void MevcutKayitSilinemez()
    {
        using var db = Baglantisiz();
        var row = Kayit();
        db.Attach(row);
        db.Remove(row);
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task AsyncKayitDegistirmeVeSilmeReddedilir(bool silme, bool varsayilan)
    {
        await using var db = Baglantisiz();
        var row = Kayit();
        db.Attach(row);
        if (silme) db.Remove(row); else row.OncekiDeger = "değiştirme girişimi";
        await Assert.ThrowsAsync<InvalidOperationException>(() => varsayilan ? db.SaveChangesAsync() : db.SaveChangesAsync(false));
    }

    [Fact]
    public async Task YeniDenetimKaydiEklemekGuardTarafindanEngellenmez()
    {
        await using var db = Baglantisiz();
        db.Add(Kayit());
        Assert.Equal(1, db.SaveChanges(false));
        Assert.Equal(1, await db.SaveChangesAsync(false));
    }

    private static DegisiklikGecmisi Kayit() => new()
    {
        Id = Guid.NewGuid(), VarlikTuru = "Sentetik", VarlikAnahtari = "Sentetik", Islem = "Kontrol",
        YapanKullaniciId = Guid.NewGuid(), IslemAni = DateTimeOffset.UtcNow, OncekiDeger = "önce", YeniDeger = "sonra"
    };

    private static AppDbContext Baglantisiz() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlServer("Server=not-used.invalid;Database=NotUsed;Integrated Security=True")
        .AddInterceptors(new KaydiBastir()).Options);

    private sealed class KaydiBastir : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
            InterceptionResult<int>.SuppressWithResult(1);

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
    }
}
