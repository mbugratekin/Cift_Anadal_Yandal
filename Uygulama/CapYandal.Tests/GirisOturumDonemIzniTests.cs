using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task DonemIzni_AltSinirsizKuralVeDegisenAktsSurumleriKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope = fixture.Factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.Gano.AkademikKosulServisi>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rule = new CapYandal.Web.Services.Gano.AkademikKuralGirdisi(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam,
            GanoKontrolTuru.DusmeHakki, 2.72m, null, 1, "Sentetik ilk düşük dönem hakkı");
        var first = await service.KaydetAsync(fixture.User.Id, new(OgrenciProgramTuru.Cap, null, [rule])
        { SayisalKurallar = [new(CapYandal.Web.Services.Gano.SayisalOlcut.TamamlananAkts, null, 30, null, "Sentetik eski değer")] });
        Assert.Equal(CapYandal.Web.Services.Gano.AkademikKosulDurumu.Basarili, first.Durum);
        var read = await service.OkuAsync(fixture.User.Id, OgrenciProgramTuru.Cap);
        Assert.Null(Assert.Single(read.Kurallar!).AltEsik);
        var second = await service.KaydetAsync(fixture.User.Id, new(OgrenciProgramTuru.Cap, first.SurumId, read.Kurallar)
        { SayisalKurallar = [new(CapYandal.Web.Services.Gano.SayisalOlcut.TamamlananAkts, null, 36, null, "Sentetik yeni değer")] });
        Assert.Equal(CapYandal.Web.Services.Gano.AkademikKosulDurumu.Basarili, second.Durum);
        var old = await db.AkademikKosulSurumleri.AsNoTracking().SingleAsync(x => x.Id == first.SurumId);
        Assert.Equal(30, Assert.Single(CapYandal.Web.Services.Gano.SayisalKuralKurali.Oku(old.SayisalKurallarJson)!).AltSinir);
        var latest = await service.OkuAsync(fixture.User.Id, OgrenciProgramTuru.Cap);
        Assert.Equal(36, Assert.Single(latest.SayisalKurallar).AltSinir);
    }
    [SqlServerFact]
    public async Task DonemIzni_SahiplikCakismaIptalVeGecmisKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope = fixture.Factory.Services.CreateScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var users = sp.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<UygulamaKullanicisi>>();
        var roles = sp.GetRequiredService<Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole<Guid>>>();
        Assert.True((await roles.CreateAsync(new() { Id = Guid.NewGuid(), Name = UygulamaRolleri.Ogrenci })).Succeeded);
        var student = new UygulamaKullanicisi { Id = Guid.NewGuid(), UserName = "000000061", OgrenciNo = "000000061", Email = "sentetik.izin@ogr.selcuk.edu.tr", EmailConfirmed = true };
        Assert.True((await users.CreateAsync(student)).Succeeded);
        Assert.True((await users.AddToRoleAsync(student, UygulamaRolleri.Ogrenci)).Succeeded);
        var program = new OgrenciProgrami { Id = Guid.NewGuid(), OgrenciId = student.Id, Tur = OgrenciProgramTuru.Cap,
            KaynakAnaDal = "Sentetik ana dal", HedefBolum = "Bilgisayar Mühendisliği", AktifMi = true,
            KabulAkademikYilBaslangici = 2025, KabulYariyili = AkademikYariyil.Guz };
        db.OgrenciProgramlari.Add(program); await db.SaveChangesAsync();
        var service = sp.GetRequiredService<DonemIzniServisi>();
        var input = new DonemIzniModel { ProgramId = program.Id, BaslangicYili = 2026, BaslangicYariyili = 1,
            BitisYili = 2026, BitisYariyili = 2, Tur = "Dondurma", Gerekce = "Sentetik kurul kararı" };
        var izin = new DonemIzniModel { ProgramId = program.Id, BaslangicYili = 2026, BaslangicYariyili = 1,
            BitisYili = 2026, BitisYariyili = 2, Tur = "Izin", Gerekce = "Artık kullanılmayan seçenek" };
        Assert.Equal(403, await service.KaydetAsync(student.Id, input, false));
        Assert.Equal(400, await service.KaydetAsync(fixture.User.Id, izin, false));
        Assert.Equal(200, await service.KaydetAsync(fixture.User.Id, input, false));
        Assert.Equal(409, await service.KaydetAsync(fixture.User.Id, input, false));
        var row = await db.ProgramDonemIzinleri.AsNoTracking().SingleAsync(x => x.ProgramId == program.Id);
        var cancel = new DonemIzniModel { ProgramId = program.Id, Id = row.Id, Surum = Convert.ToBase64String(row.RowVersion), Gerekce = "Sentetik erken dönüş" };
        Assert.NotNull(await service.OkuAsync(student.Id, program.Id));
        Assert.Null(await service.OkuAsync(student.Id, Guid.NewGuid()));
        Assert.Equal(200, await service.KaydetAsync(fixture.User.Id, cancel, true));
        Assert.Equal(409, await service.KaydetAsync(fixture.User.Id, cancel, true));
        Assert.Equal(200, await service.KaydetAsync(fixture.User.Id, input, false));
        Assert.Equal(2, await db.ProgramDonemIzinleri.CountAsync(x => x.ProgramId == program.Id));
        Assert.Equal(3, await db.DegisiklikGecmisi.CountAsync(x => x.VarlikTuru == nameof(ProgramDonemIzni)));
    }
    [SqlServerFact]
    public async Task DonemIzni_BaskanYazamazVeCsrfGerekir()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.BolumBaskani);
        using var scope = fixture.Factory.Services.CreateScope();
        Assert.Equal(403, await scope.ServiceProvider.GetRequiredService<DonemIzniServisi>().KaydetAsync(fixture.User.Id,
            new() { ProgramId = Guid.NewGuid(), BaslangicYili = 2026, BaslangicYariyili = 1, BitisYili = 2026, BitisYariyili = 1, Gerekce = "Sentetik" }, false));
        var response = await fixture.Client.PostAsync("/DonemYonetimi/Izin", new FormUrlEncodedContent([]));
        Assert.True(response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Redirect or System.Net.HttpStatusCode.Forbidden);
    }
}
