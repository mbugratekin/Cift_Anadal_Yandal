using CapYandal.Web.Controllers;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Sohbet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CapYandal.Tests;

public sealed class ListeKararVeBildirimTests
{
    [Fact]
    public void ListeBelgeVeNotOnayKodlariAyniSozlesmeyiKullanir()
    {
        Assert.Equal(Enum.GetValues<KayitOnayDurumu>().Select(x => (int)x), Enum.GetValues<DersSecimiDurumu>().Select(x => (int)x));
        Assert.Equal(Enum.GetValues<KayitOnayDurumu>().Select(x => (int)x), Enum.GetValues<BelgeOnayDurumu>().Select(x => (int)x));
    }

    [Theory]
    [InlineData(DersSecimiDurumu.Reddedildi)]
    [InlineData(DersSecimiDurumu.IptalEdildi)]
    public async Task GerekcesizListeKarariVeriyeErismez(DersSecimiDurumu state)
    {
        var service = new DersOnayServisi(null!, null!, null!, TimeProvider.System, NullLogger<DersOnayServisi>.Instance);
        Assert.Equal(DersOnaySonucu.Gecersiz, await service.KararVerAsync(Guid.NewGuid(), new(Guid.NewGuid(), "AAAAAAAAAAA=", state, " ")));
    }

    [Fact]
    public void KaliciListeKilidiKaldirilamaz()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var row = new DersSecimi { Id = Guid.NewGuid(), OgrenciKilidi = true }; db.Attach(row);
        row.OgrenciKilidi = false;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetVeIptalListeSurumuDegistirilemezVeyaSilinemez(bool delete)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var row = new DersListeSurumu { Id = Guid.NewGuid(), ListeId = Guid.NewGuid(), SurumNo = 1, Durum = DersSecimiDurumu.Reddedildi, KopyaJson = "{}" };
        db.Attach(row); db.Entry(row).State = delete ? EntityState.Deleted : EntityState.Modified;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task OkunduListesiSiniriVeriyeErisilmedenDogrulanir()
    {
        var service = new SohbetServisi(null!, null!, null!, TimeProvider.System, NullLogger<SohbetServisi>.Instance);
        var input = new SohbetOkunduModeli { OgrenciId = Guid.NewGuid(), Mesajlar = Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()).ToArray() };
        Assert.Equal(SohbetSonucu.Gecersiz, await service.OkunduAsync(Guid.NewGuid(), input));
        input.Mesajlar = [Guid.Empty];
        Assert.Equal(SohbetSonucu.Gecersiz, await service.OkunduAsync(Guid.NewGuid(), input));
    }

    [Fact]
    public void YeniYazmaUclariCsrfVeRolKorumasinaSahiptir()
    {
        Assert.Contains(typeof(DersDenemeController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>(),
            x => x.Roles == UygulamaRolleri.Ogrenci + "," + UygulamaRolleri.Koordinator);
        foreach(var method in new[] { typeof(DersDenemeController).GetMethod("Kaydet")!, typeof(DersController).GetMethod("Karar")!, typeof(SohbetController).GetMethod("Okundu")! })
        {
            Assert.Single(method.GetCustomAttributes(typeof(HttpPostAttribute), true));
            Assert.Single(method.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true));
        }
    }
}
