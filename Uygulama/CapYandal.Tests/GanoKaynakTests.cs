using System.ComponentModel.DataAnnotations;
using System.Reflection;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class GanoKaynakTests
{
    private static AppDbContext Context() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);

    [Fact]
    public async Task KaynakBoyutSiniriModelVeDogrudanServisteDogrulanir()
    {
        var input = new GanoKaydetModeli { ProgramId = Guid.NewGuid(), Donem = "2026 Güz", AnaDalGano = "3,00", AnaDalKaynak = new string('A', 501) };
        Assert.False(Validator.TryValidateObject(input, new(input), new List<ValidationResult>(), true));
        using var db = Context(); var service = new GanoKayitServisi(db, null!, null!, NullLogger<GanoKayitServisi>.Instance);
        Assert.Equal(GanoKayitSonucu.Gecersiz, await service.KaydetAsync(Guid.NewGuid(), input));
    }

    [Fact]
    public void YalnizKaynakDuzeltmesiSayiyiKorurVeEskiYeniAuditUretir()
    {
        using var db = Context();
        var row = new GanoKontrolKaydi { Id = Guid.NewGuid(), ProgramId = Guid.NewGuid(), DonemId = Guid.NewGuid(), Gano = 3m, Kapsam = GanoKapsami.AnaDal, Kaynak = "Önceki transkript" };
        db.Attach(row);
        var service = new GanoKayitServisi(db, null!, null!, NullLogger<GanoKayitServisi>.Instance);
        var method = typeof(GanoKayitServisi).GetMethod("DegeriKaydet", BindingFlags.NonPublic | BindingFlags.Instance)!;
        Assert.Same(row, method.Invoke(service, [row, 3m, GanoKapsami.AnaDal, row.ProgramId, row.DonemId, Guid.NewGuid(), DateTimeOffset.UtcNow, "Öğrenci işleri düzeltmesi", "Kaynak doğrulandı"]));
        Assert.Equal(3m, row.Gano); Assert.Equal("Öğrenci işleri düzeltmesi", row.Kaynak);
        var audit = Assert.Single(db.ChangeTracker.Entries<DegisiklikGecmisi>()).Entity;
        Assert.Contains("Kaynak", audit.OncekiDeger); Assert.Contains("Kaynak", audit.YeniDeger);
        using var auditData = System.Text.Json.JsonDocument.Parse(audit.YeniDeger!);
        Assert.Equal("Kaynak doğrulandı", auditData.RootElement.GetProperty("Gerekce").GetString());
        Assert.Empty(db.ChangeTracker.Entries<GanoKontrolSonucu>());
    }

    [Fact]
    public void BosKaynakBilinenDayanagiSilmez()
    {
        using var db = Context();
        var row = new GanoKontrolKaydi { Id = Guid.NewGuid(), ProgramId = Guid.NewGuid(), DonemId = Guid.NewGuid(), Gano = 3m, Kaynak = "Transkript" };
        db.Attach(row); var service = new GanoKayitServisi(db, null!, null!, NullLogger<GanoKayitServisi>.Instance);
        var method = typeof(GanoKayitServisi).GetMethod("DegeriKaydet", BindingFlags.NonPublic | BindingFlags.Instance)!;
        method.Invoke(service, [row, 3m, GanoKapsami.AnaDal, row.ProgramId, row.DonemId, Guid.NewGuid(), DateTimeOffset.UtcNow, null, null]);
        Assert.Equal("Transkript", row.Kaynak); Assert.Empty(db.ChangeTracker.Entries<DegisiklikGecmisi>());
    }
}
