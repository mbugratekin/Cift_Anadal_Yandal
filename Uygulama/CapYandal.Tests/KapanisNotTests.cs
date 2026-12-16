using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;
public sealed class KapanisNotTests
{
    private static bool Valid(DersDenemeModeli model) => Validator.TryValidateObject(model,new(model),new List<ValidationResult>(),true);
    private static DersDenemeModeli Input() => new(){ ProgramId=Guid.NewGuid(),DonemId=Guid.NewGuid(),DersSecimKalemiId=Guid.NewGuid(),Not="BB",Durum=DersDenemeDurumu.Alindi };
    [Theory]
    [InlineData("BB",75,true)] [InlineData("DC",55,true)] [InlineData("M",0,true)]
    [InlineData("AA",101,false)] [InlineData("BB",-1,false)] [InlineData("75",75,false)] [InlineData("XYZ",75,false)]
    public void SayiVeHarfAyridirVeSinirlidir(string letter,int score,bool valid)
    { var m=Input();m.Not=letter;m.SayisalNot=score;Assert.Equal(valid,Valid(m)); }
    [Fact]
    public void SayiOlmadanTranskriptHarfiVeOnaySonucu()
    {
        var m=Input(); Assert.True(Valid(m)); m.OnayDurumu=KayitOnayDurumu.Onaylandi;Assert.False(Valid(m));
        m.Durum=DersDenemeDurumu.Gecti;m.GecilenDonemId=m.DonemId;Assert.True(Valid(m));
        m.SayisalNot=75.123m;Assert.False(Valid(m));
    }
    [Theory]
    [InlineData("FF",DersDenemeDurumu.Gecti,false)] [InlineData("AA",DersDenemeDurumu.Kaldi,false)]
    [InlineData("M",DersDenemeDurumu.Muaf,true)] [InlineData("DC",DersDenemeDurumu.Kaldi,true)] [InlineData("DC",DersDenemeDurumu.Gecti,true)]
    public void AcikHarfSonucCeliskisiReddedilirDcKoordinatoreBirakilir(string grade,DersDenemeDurumu state,bool valid)
    { var m=Input();m.Not=grade;m.Durum=state;m.OnayDurumu=KayitOnayDurumu.Onaylandi;m.GecilenDonemId=state==DersDenemeDurumu.Gecti?m.DonemId:null;Assert.Equal(valid,Valid(m)); }
    [Fact]
    public void MuafDersHarfVeSayisalNotOlmadanGecerlidir()
    {
        var m=Input();m.Durum=DersDenemeDurumu.Muaf;m.Not=null;m.SayisalNot=null;m.OnayDurumu=KayitOnayDurumu.Onaylandi;
        Assert.True(Valid(m));
        m.SayisalNot=60;Assert.True(Valid(m));
    }
    [Theory]
    [InlineData("75.50",true)] [InlineData("75,50",true)] [InlineData("101",false)] [InlineData("75.123",false)] [InlineData("1.000",false)]
    public async Task SayisalNotBinlikAyiriciOlmadanIkiYazimiAyniOkur(string input,bool valid)
    {
        var context=new Microsoft.AspNetCore.Mvc.ModelBinding.DefaultModelBindingContext {
            ModelMetadata=new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider().GetMetadataForType(typeof(decimal?)),
            ModelName="SayisalNot",ModelState=new(),ValueProvider=new Microsoft.AspNetCore.Mvc.ModelBinding.FormValueProvider(
                Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Form,new Microsoft.AspNetCore.Http.FormCollection(new Dictionary<string,Microsoft.Extensions.Primitives.StringValues>{{"SayisalNot",input}}),System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) };
        await new SayisalNotModelBinder().BindModelAsync(context);Assert.Equal(valid,context.Result.IsModelSet);
        if(valid)Assert.Equal(75.50m,context.Result.Model);
    }
    [Fact]
    public async Task EksikSayisalNotAlaniKoleksiyonBaglamayiSonsuzDonguyeSokmaz()
    {
        var empty=new Microsoft.AspNetCore.Mvc.ModelBinding.DefaultModelBindingContext {
            ModelMetadata=new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider().GetMetadataForType(typeof(decimal?)),
            ModelName="SayisalNot",ModelState=new(),ValueProvider=new Microsoft.AspNetCore.Mvc.ModelBinding.FormValueProvider(
                Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Form,new Microsoft.AspNetCore.Http.FormCollection(new()),System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) };
        await new SayisalNotModelBinder().BindModelAsync(empty);
        Assert.False(empty.Result.IsModelSet);
        Assert.True(empty.ModelState.IsValid);

        var services=new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        services.AddLogging();
        services.AddControllersWithViews();
        await using var provider=services.BuildServiceProvider();
        var metadataProvider=Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.IModelMetadataProvider>(provider);
        var binderFactory=Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.AspNetCore.Mvc.ModelBinding.IModelBinderFactory>(provider);
        var metadata=metadataProvider.GetMetadataForType(typeof(List<GecmisDersSatiri>));
        var binder=binderFactory.CreateBinder(new() { Metadata=metadata });
        var courseId=Guid.NewGuid();
        var periodId=Guid.NewGuid();
        var form=new Microsoft.AspNetCore.Http.FormCollection(new Dictionary<string,Microsoft.Extensions.Primitives.StringValues>
        {
            ["Satirlar[0].DersId"]=courseId.ToString(),
            ["Satirlar[0].Durum"]="3",
            ["Satirlar[0].Not"]="AA",
            ["Satirlar[0].GecilenDonemId"]=periodId.ToString()
        });
        var actionContext=new Microsoft.AspNetCore.Mvc.ActionContext { HttpContext=new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices=provider } };
        var valueProvider=new Microsoft.AspNetCore.Mvc.ModelBinding.FormValueProvider(
            Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Form,form,System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        var collectionContext=Microsoft.AspNetCore.Mvc.ModelBinding.DefaultModelBindingContext.CreateBindingContext(
            actionContext,valueProvider,metadata,bindingInfo:null,modelName:"Satirlar");
        collectionContext.ModelName="Satirlar";
        await binder.BindModelAsync(collectionContext);
        Assert.True(collectionContext.Result.IsModelSet);
        Assert.Empty(collectionContext.ModelState.SelectMany(x => x.Value!.Errors.Select(e => $"{x.Key}: {e.ErrorMessage} ({e.Exception?.Message})")));
        var rows=Assert.IsAssignableFrom<IReadOnlyList<GecmisDersSatiri>>(collectionContext.Result.Model);
        var row=Assert.Single(rows);
        Assert.Equal(courseId,row.DersId);
        Assert.Equal("AA",row.Not);
        Assert.Null(row.SayisalNot);
    }
    [Fact]
    public void EklenenDersGecmisiIlkListeyiVeTekrarOnayiEklemeSaymaz()
    {
        var old=Guid.NewGuid();var added=Guid.NewGuid();
        string Snapshot(params Guid[] ids)=>JsonSerializer.Serialize(new {Kalemler=ids.Select(id=>new {Id=id,DersKoduKopyasi=id==old?"3301156":"3301354",DersAdiKopyasi=id==old?"İlk ders":"Ek ders"})});
        var time=DateTimeOffset.UtcNow;
        var rows=new[]{new DersListeSurumu{SurumNo=1,EskiKayitKopyasi=true,KopyaJson=Snapshot(old)},
            new DersListeSurumu{SurumNo=2,KopyaJson=Snapshot(old,added),Gerekce="Protokol düzeltmesi",IslemAni=time},
            new DersListeSurumu{SurumNo=3,KopyaJson=Snapshot(old,added)}};
        var result=Assert.Single(DersEklemeGecmisi.Oku(rows));Assert.Equal("3301354",result.Kod);Assert.Equal(time,result.Ani);Assert.Equal("Protokol düzeltmesi",result.Gerekce);
    }
}
