using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CapYandal.Tests;

public sealed class BelgeArsivModelTests
{
    private static bool Valid(object model) => Validator.TryValidateObject(model, new(model), new List<ValidationResult>(), true);
    private static BelgeKararModeli Decision() => new() {ProgramId=Guid.NewGuid(),BelgeId=Guid.NewGuid(),Surum=new byte[8],Karar=BelgeOnayDurumu.Onaylandi};

    [Theory]
    [InlineData(BelgeOnayDurumu.Onaylandi, null, true)]
    [InlineData(BelgeOnayDurumu.Reddedildi, null, false)]
    [InlineData(BelgeOnayDurumu.IptalEdildi, " \t ", false)]
    [InlineData(BelgeOnayDurumu.Reddedildi, "İmzalı sayfa eksik", true)]
    [InlineData(BelgeOnayDurumu.IptalEdildi, "Yanlış dosya", true)]
    [InlineData(BelgeOnayDurumu.OnayBekliyor, "Tekrar beklet", false)]
    [InlineData((BelgeOnayDurumu)99, "Geçersiz", false)]
    public void KararVeGerekceDogrulanir(BelgeOnayDurumu karar,string? reason,bool expected)
    {var m=Decision();m.Karar=karar;m.Gerekce=reason;Assert.Equal(expected,Valid(m));}

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public void EskiVeyaGecersizSurumBicimiReddedilir(int length) {var m=Decision();m.Surum=new byte[length];Assert.False(Valid(m));}

    [Fact]
    public void KararKimligiVeMetinSiniriKorunur()
    {var m=Decision();m.BelgeId=Guid.Empty;Assert.False(Valid(m));m.BelgeId=Guid.NewGuid();m.Gerekce=new('A',2001);Assert.False(Valid(m));}

    [Theory]
    [InlineData(null, false)]
    [InlineData((KisiselBelgeTuru)0, false)]
    [InlineData((KisiselBelgeTuru)99, false)]
    [InlineData(KisiselBelgeTuru.ImzaliForm, true)]
    [InlineData(KisiselBelgeTuru.CapYanDalTranskripti, true)]
    [InlineData(KisiselBelgeTuru.AnaDalTranskripti, true)]
    [InlineData(KisiselBelgeTuru.YonetimKuruluYazisi, true)]
    [InlineData(KisiselBelgeTuru.Diger, true)]
    public void IstekteBelgeTuruAcikcaSecilir(KisiselBelgeTuru? tur,bool expected)
    {var m=new EkBelgeIsteModeli{IstekId=Guid.NewGuid(),ProgramId=Guid.NewGuid(),DonemId=Guid.NewGuid(),Tur=tur,Metin="İmzalı belgeyi gönderin."};Assert.Equal(expected,Valid(m));}

    [Fact]
    public void IstekAciklamasiMvcTarafindaDaIstegeBaglidir()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews();
        using var provider = services.BuildServiceProvider();
        var metadata = provider.GetRequiredService<IModelMetadataProvider>();
        Assert.False(metadata.GetMetadataForProperty(typeof(EkBelgeIsteModeli), nameof(EkBelgeIsteModeli.Metin)).IsRequired);
        Assert.True(Valid(new EkBelgeIsteModeli { IstekId=Guid.NewGuid(), ProgramId=Guid.NewGuid(), DonemId=Guid.NewGuid(), Tur=KisiselBelgeTuru.ImzaliForm }));
    }

    [Fact]
    public void EskiBelgeyeTurVeOnayTahminleAtanmaz()
    {var b=new Belge();Assert.Null(b.KisiselTur);Assert.Null(b.OnayDurumu);Assert.Null(b.KisiselBelgeSerisiId);Assert.Null(b.KararAni);}

    [Fact]
    public void GenelBelgelerProgramBaginaZorlanmaz()
    {
        using var db=Context();var model=db.GetService<IDesignTimeModel>().Model;
        var document=model.FindEntityType(typeof(Belge))!;
        Assert.True(document.FindProperty(nameof(Belge.ProgramId))!.IsNullable);
        Assert.True(document.FindProperty(nameof(Belge.KisiselTur))!.IsNullable);
        Assert.DoesNotContain(document.GetKeys(),key=>key.Properties.Any(p=>p.Name==nameof(Belge.ProgramId)));
        Assert.Contains(document.GetCheckConstraints(),c=>c.Name=="CK_Belge_GenelSurum");
        Assert.Contains(document.GetForeignKeys(),fk=>fk.PrincipalEntityType.ClrType==typeof(GenelBelgeTanimi));
    }

    [Fact]
    public void ArsivCevabiProgramDonemVeTurSiniriniAsamaz()
    {
        using var db=Context();var model=db.GetService<IDesignTimeModel>().Model;
        var document=model.FindEntityType(typeof(Belge))!;
        foreach(var type in new[]{typeof(KisiselBelgeSerisi),typeof(EkBelgeIstegi)})
        {
            var fk=Assert.Single(document.GetForeignKeys(),f=>f.PrincipalEntityType.ClrType==type);
            Assert.Equal(4,fk.Properties.Count);Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior);
            Assert.Contains(fk.Properties,p=>p.Name==nameof(Belge.ProgramId));Assert.Contains(fk.Properties,p=>p.Name==nameof(Belge.ArsivDonemId));
            Assert.Contains(fk.Properties,p=>p.Name==nameof(Belge.KisiselTur));
        }
        Assert.Contains(document.GetIndexes(),i=>i.IsUnique && i.Properties.Select(p=>p.Name).SequenceEqual(new[]{nameof(Belge.KisiselBelgeSerisiId),nameof(Belge.KisiselSurumNo)}));
    }

    [Fact]
    public void IstekSurumuVeKararMetniKorunur()
    {
        using var db=Context();var request=db.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(EkBelgeIstegi))!;
        Assert.True(request.FindProperty(nameof(EkBelgeIstegi.RowVersion))!.IsConcurrencyToken);
        Assert.Equal(2000,request.FindProperty(nameof(EkBelgeIstegi.IstekMetni))!.GetMaxLength());
        Assert.All(request.GetForeignKeys(),fk=>Assert.Equal(DeleteBehavior.Restrict,fk.DeleteBehavior));
    }
    private static AppDbContext Context()=>new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=invalid;Database=model;Integrated Security=True").Options);
}
