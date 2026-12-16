using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Belgeler;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace CapYandal.Tests;
public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Sadelestirme_AyniKosulYeniSurumVeyaDenetimUretmez()
    {
        await using var fixture=await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope=fixture.Factory.Services.CreateScope();
        var sp=scope.ServiceProvider; var db=sp.GetRequiredService<AppDbContext>();
        var service=sp.GetRequiredService<AkademikKosulServisi>();
        var first=await service.KaydetAsync(fixture.User.Id,new(OgrenciProgramTuru.Cap,null,
            [new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.TekEsik,2.72m,null,null,"Ana dal devam koşulu")]));
        Assert.Equal(AkademikKosulDurumu.Basarili,first.Durum);
        db.ChangeTracker.Clear();
        var current=await service.OkuAsync(fixture.User.Id,OgrenciProgramTuru.Cap);
        var versions=await db.AkademikKosulSurumleri.CountAsync();
        var audits=await db.DegisiklikGecmisi.CountAsync();
        var repeat=await service.KaydetAsync(fixture.User.Id,new(OgrenciProgramTuru.Cap,current.SurumId,current.Kurallar){SayisalKurallar=current.SayisalKurallar});
        Assert.Equal(first.SurumId,repeat.SurumId);
        Assert.Equal(versions,await db.AkademikKosulSurumleri.CountAsync());
        Assert.Equal(audits,await db.DegisiklikGecmisi.CountAsync());
    }
    [Fact]
    public void Sadelestirme_BelgeIstegiAciklamasiIstegeBagli_AmaTurVeDonemZorunlu()
    {
        var model=new EkBelgeIsteModeli{IstekId=Guid.NewGuid(),ProgramId=Guid.NewGuid(),DonemId=Guid.NewGuid(),Tur=KisiselBelgeTuru.CapYanDalTranskripti};
        Assert.True(Validator.TryValidateObject(model,new(model),[],true));
        model.Tur=null;
        Assert.False(Validator.TryValidateObject(model,new(model),[],true));
    }
}
