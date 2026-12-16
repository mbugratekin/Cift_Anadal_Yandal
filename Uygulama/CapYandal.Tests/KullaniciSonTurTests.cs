using System.Data;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class KullaniciGanoSinirTests
{
    [Theory]
    [InlineData("2.72",0,GanoSonucKodu.Normal)]
    [InlineData("2.50",0,GanoSonucKodu.Istisna)]
    [InlineData("2.60",0,GanoSonucKodu.Istisna)]
    [InlineData("2.49",0,GanoSonucKodu.Ihlal)]
    [InlineData("2.60",1,GanoSonucKodu.Ihlal)]
    public void HocaninTeyitEttigiAltSinir(string value,int previous,GanoSonucKodu expected) =>
        Assert.Equal(expected,GanoEsikKontrolu.CapDevam(decimal.Parse(value,System.Globalization.CultureInfo.InvariantCulture),2.72m,2.50m,1,previous,false)!.Kod);
}

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Gano_GecmisDegisinceIlkGuncelDegerlendirmeVeSonrakiDonemlerYenilenir()
    {
        await using var fixture=await Fixture.Create(UygulamaRolleri.Koordinator,isolationLevel:IsolationLevel.Serializable);
        var student=await DavetOgrencisiEkle(fixture);
        using var scope=fixture.Factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var program=await db.OgrenciProgramlari.SingleAsync(p=>p.OgrenciId==student.Id);
        var rules=scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>();
        Assert.Equal(AkademikKosulDurumu.Basarili,(await rules.KaydetAsync(fixture.User.Id,new(OgrenciProgramTuru.Cap,null,
            [new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.DusmeHakki,2.72m,2.50m,1,"Hocanın teyit ettiği sentetik sınır")]))).Durum);
        var service=scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        Assert.Equal(GanoKayitSonucu.Basarili,await service.KaydetAsync(fixture.User.Id,new(){ProgramId=program.Id,Donem="2025 Güz",AnaDalGano="3.20",ProgramGano="3.10",AnaDalKaynak="Sentetik eski transkript"}));
        Assert.Equal(GanoKayitSonucu.Basarili,await service.KaydetAsync(fixture.User.Id,new(){ProgramId=program.Id,Donem="2026 Güz",AnaDalGano="2.60",ProgramGano="3.10",AnaDalKaynak="Sentetik güncel transkript"}));
        var oldPeriod=await db.Donemler.SingleAsync(d=>d.AkademikYilBaslangici==2025&&d.Yariyil==AkademikYariyil.Guz);
        var old=await db.GanoKontrolKayitlari.SingleAsync(g=>g.ProgramId==program.Id&&g.DonemId==oldPeriod.Id&&g.Kapsam==GanoKapsami.AnaDal);
        var cap=await db.GanoKontrolKayitlari.SingleAsync(g=>g.ProgramId==program.Id&&g.DonemId==oldPeriod.Id&&g.Kapsam==GanoKapsami.Cap);
        var stale=Convert.ToBase64String(old.RowVersion);
        var model=new CapYandal.Web.Models.GanoKaydetModeli{ProgramId=program.Id,Donem="2025 Güz",AnaDalGano="2.50",ProgramGano="3.10",AnaDalKaynak="Düzeltilmiş sentetik transkript",Gerekce="Kullanıcı turu düzeltmesi",AnaDalSurum=stale,ProgramSurum=Convert.ToBase64String(cap.RowVersion)};
        Assert.Equal(GanoKayitSonucu.Basarili,await service.KaydetAsync(fixture.User.Id,model));
        Assert.True(await db.GanoKontrolSonuclari.AnyAsync(s=>s.GanoKaydiId==old.Id));
        var oldResult = await db.GanoKontrolSonuclari.Where(s=>s.GanoKaydiId==old.Id).OrderByDescending(s=>s.RevizyonNo).FirstAsync();
        Assert.Equal(2.50m, oldResult.GanoKopyasi);
        Assert.True(await db.DegisiklikGecmisi.AnyAsync(a=>a.Islem=="GanoIlkGuncelDegerlendirme"));
        Assert.True(await db.DegisiklikGecmisi.AnyAsync(a=>a.VarlikAnahtari==old.Id.ToString()&&a.Islem=="GanoDuzenle"));
        Assert.Equal(GanoKayitSonucu.Cakisma,await service.KaydetAsync(fixture.User.Id,model));
        Assert.Equal(GanoKayitSonucu.Basarili,await service.KaydetAsync(fixture.User.Id,new(){ProgramId=program.Id,Donem="2026 Bahar",AnaDalGano="3.10",ProgramGano="3.00",AnaDalKaynak="İlk kez aktarılan sentetik geçmiş"}));
    }
}
