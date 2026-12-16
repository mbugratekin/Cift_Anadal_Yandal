using System.Data;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Ogrenci;
using CapYandal.Web.Services.Gano;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task Toplu_AnaDal_AdDegisikligiYok_PasiflikVeEskiSurumKorunur()
    {
        await using var fixture=await Fixture.Create(UygulamaRolleri.Koordinator);
        using var scope=fixture.Factory.Services.CreateScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<AppDbContext>();
        var row=await db.KaynakAnaDallar.AsNoTracking().FirstAsync(x=>x.Tur==OgrenciProgramTuru.YanDal);
        var service=sp.GetRequiredService<CapYandal.Web.Services.Dersler.KaynakAnaDalServisi>();
        Assert.Equal(400,await service.KaydetAsync(fixture.User.Id,row.Id,row.Tur,"Yeni isim",true,Convert.ToBase64String(row.RowVersion),default));
        Assert.Equal(200,await service.KaydetAsync(fixture.User.Id,row.Id,row.Tur,row.Ad,false,Convert.ToBase64String(row.RowVersion),default));
        Assert.False(await db.KaynakAnaDallar.Where(x=>x.Id==row.Id).Select(x=>x.EtkinMi).SingleAsync());
        Assert.Equal(409,await service.KaydetAsync(fixture.User.Id,row.Id,row.Tur,row.Ad,true,Convert.ToBase64String(row.RowVersion),default));
        var current=await db.KaynakAnaDallar.AsNoTracking().SingleAsync(x=>x.Id==row.Id);
        Assert.Equal(200,await service.KaydetAsync(fixture.User.Id,row.Id,row.Tur,row.Ad,true,Convert.ToBase64String(current.RowVersion),default));
    }

    [SqlServerFact]
    public async Task Toplu_TranskriptKapisi_TurDonemSonSurumVeKarariSunucudaDogrular()
    {
        foreach(var scenario in new[]{"yok","anadal","yanlisdonem","ret","iptal","eskionaylisonret","bekleyen","onayli"})
        {
            await using var fixture=await Fixture.Create(UygulamaRolleri.Koordinator);
            var student=await DavetOgrencisiEkle(fixture);
            using var scope=fixture.Factory.Services.CreateScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<AppDbContext>();
            student=await db.Users.SingleAsync(x=>x.Id==student.Id);student.EmailConfirmed=true;
            var program=await db.OgrenciProgramlari.SingleAsync(x=>x.OgrenciId==student.Id);
            var period=new Donem{Id=Guid.NewGuid(),AkademikYilBaslangici=2025,Yariyil=AkademikYariyil.Guz,Kod="2025-1",Ad="2025 Güz"};
            var current=new Donem{Id=Guid.NewGuid(),AkademikYilBaslangici=2026,Yariyil=AkademikYariyil.Guz,Kod="2026-1",Ad="2026 Güz",IslemDonemiMi=true};
            db.Donemler.AddRange(period,current);
            var list=new DersSecimi{Id=Guid.NewGuid(),ProgramId=program.Id,DonemId=period.Id,SablonId=program.MufredatSablonId!.Value,
                GonderenKullaniciId=student.Id,GonderimAni=DateTimeOffset.UtcNow,Durum=DersSecimiDurumu.Onaylandi,OgrenciKilidi=true,
                OnaylayanKullaniciId=fixture.User.Id,OnayAni=DateTimeOffset.UtcNow};db.DersSecimleri.Add(list);
            var course=await db.SablonDersleri.SingleAsync(x=>x.SablonId==list.SablonId);
            var item=new DersSecimKalemi{Id=Guid.NewGuid(),ListeId=list.Id,ProgramId=program.Id,DonemId=period.Id,SablonId=list.SablonId,DersId=course.DersId,
                DersKoduKopyasi=course.Kod!,DersAdiKopyasi=course.Ad!,KrediKopyasi=3,AktsKopyasi=4,TurKopyasi=DersTuru.Zorunlu,MufredatYariyiliKopyasi=1,
                EkleyenKullaniciId=student.Id,EklenmeAni=DateTimeOffset.UtcNow};db.DersSecimKalemleri.Add(item);await db.SaveChangesAsync();
            if(scenario!="yok")
            {
                var documentPeriod=scenario=="yanlisdonem"?current.Id:period.Id;
                var type=scenario=="anadal"?KisiselBelgeTuru.AnaDalTranskripti:KisiselBelgeTuru.CapYanDalTranskripti;
                var series=new KisiselBelgeSerisi{Id=Guid.NewGuid(),ProgramId=program.Id,DonemId=documentPeriod,Tur=type,OlusturanKullaniciId=student.Id,OlusturulmaAni=DateTimeOffset.UtcNow};
                var submission=new EvrakGonderimi{Id=Guid.NewGuid(),ProgramId=program.Id,DonemId=documentPeriod,GonderenKullaniciId=student.Id,GonderimAni=DateTimeOffset.UtcNow};
                db.KisiselBelgeSerileri.Add(series);db.EvrakGonderimleri.Add(submission);
                for(var version=1;version<=(scenario=="eskionaylisonret"?2:1);version++)
                {
                    var state=scenario=="iptal"?BelgeOnayDurumu.IptalEdildi:scenario=="ret"||scenario=="eskionaylisonret"&&version==2?BelgeOnayDurumu.Reddedildi:
                        scenario=="onayli"||scenario=="eskionaylisonret"?BelgeOnayDurumu.Onaylandi:BelgeOnayDurumu.OnayBekliyor;
                    db.Belgeler.Add(new(){Id=Guid.NewGuid(),Kapsam=BelgeKapsami.Kisisel,Tur="Test transkripti",ProgramId=program.Id,EvrakGonderimiId=submission.Id,
                        KisiselBelgeSerisiId=series.Id,KisiselSurumNo=version,KisiselTur=type,ArsivDonemId=documentPeriod,OnayDurumu=state,
                        YukleyenKullaniciId=student.Id,YuklemeAni=DateTimeOffset.UtcNow,DosyaAdi="test.pdf",IcerikTuru="application/pdf",BoyutBayt=10,
                        DepolamaAnahtari="test/"+Guid.NewGuid().ToString("N"),Sha256=new string('A',64),
                        KararAni=state==BelgeOnayDurumu.OnayBekliyor?null:DateTimeOffset.UtcNow,
                        KararVerenKullaniciId=state==BelgeOnayDurumu.OnayBekliyor?null:fixture.User.Id,KararGerekcesi=state==BelgeOnayDurumu.OnayBekliyor?null:"Test kararı"});
                }
                await db.SaveChangesAsync();
            }
            var result=await sp.GetRequiredService<DersDenemeServisi>().KaydetAsync(student.Id,new(){ProgramId=program.Id,DonemId=period.Id,
                DersSecimKalemiId=item.Id,Not="AA",SayisalNot=95,Durum=DersDenemeDurumu.Alindi,OnayDurumu=KayitOnayDurumu.OnayBekliyor});
            Assert.True(result.Sonuc==(scenario is "bekleyen" or "onayli"?DersDenemeSonucu.Basarili:DersDenemeSonucu.TranskriptEksik),scenario+": "+result.Sonuc);
            if(scenario is not ("bekleyen" or "onayli")) Assert.False(await db.DersDenemeleri.AnyAsync());
        }
    }

    [SqlServerFact]
    public async Task Toplu_Gano_AyniDonemArdisikDortDuzeltmeVeEskiSurumKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var program = await db.OgrenciProgramlari.SingleAsync(x => x.OgrenciId == student.Id);
        var rules = scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>();
        Assert.Equal(AkademikKosulDurumu.Basarili, (await rules.KaydetAsync(fixture.User.Id,
            new(OgrenciProgramTuru.Cap, null, [new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.DusmeHakki,2.72m,2.50m,1,"Test dayanağı")]))).Durum);
        var service = scope.ServiceProvider.GetRequiredService<GanoKayitServisi>();
        Assert.Equal(GanoKayitSonucu.Basarili, await service.KaydetAsync(fixture.User.Id,
            new() { ProgramId=program.Id,Donem="2026 Güz",AnaDalGano="3.20",ProgramGano="3.10",AnaDalKaynak="Test transkripti" }));
        string? oldVersion = null;
        foreach(var value in new[]{"2.60","2.20","3.30","3.40"})
        {
            var records=await db.GanoKontrolKayitlari.AsNoTracking().Where(x=>x.ProgramId==program.Id).ToListAsync();
            var main=records.Single(x=>x.Kapsam==GanoKapsami.AnaDal); var extra=records.Single(x=>x.Kapsam==GanoKapsami.Cap);
            oldVersion ??= Convert.ToBase64String(main.RowVersion);
            Assert.Equal(GanoKayitSonucu.Basarili,await service.KaydetAsync(fixture.User.Id,new(){ProgramId=program.Id,Donem="2026 Güz",
                AnaDalGano=value,ProgramGano="3.10",AnaDalKaynak="Test transkripti",Gerekce="Maddi hata düzeltmesi",
                AnaDalSurum=Convert.ToBase64String(main.RowVersion),ProgramSurum=Convert.ToBase64String(extra.RowVersion)}));
        }
        var latest=await db.GanoKontrolKayitlari.AsNoTracking().Where(x=>x.ProgramId==program.Id).ToListAsync();
        Assert.Equal(GanoKayitSonucu.Cakisma,await service.KaydetAsync(fixture.User.Id,new(){ProgramId=program.Id,Donem="2026 Güz",AnaDalGano="2.90",
            ProgramGano="3.10",AnaDalKaynak="Test transkripti",Gerekce="Eski sekme",AnaDalSurum=oldVersion,
            ProgramSurum=Convert.ToBase64String(latest.Single(x=>x.Kapsam==GanoKapsami.Cap).RowVersion)}));
        Assert.Equal(3.40m,await db.GanoKontrolKayitlari.Where(x=>x.ProgramId==program.Id&&x.Kapsam==GanoKapsami.AnaDal).Select(x=>x.Gano).SingleAsync());
    }

    [SqlServerFact]
    public async Task Toplu_Mazeret_YalnizKoordinatorVeKapaliDonem_GeriAlRetDegildir()
        => await MazeretliKayitKontrolu(true);

    [SqlServerFact]
    public async Task Toplu_Mazeret_TanimlanmamisKapiKapaliSayilir_OgrenciyeYetkiAcmaz()
        => await MazeretliKayitKontrolu(false);

    private static async Task MazeretliKayitKontrolu(bool kapiTanimli)
    {
        await using var fixture=await Fixture.Create(UygulamaRolleri.Koordinator);
        var student=await DavetOgrencisiEkle(fixture);
        using var scope=fixture.Factory.Services.CreateScope();var sp=scope.ServiceProvider;
        var db=sp.GetRequiredService<AppDbContext>();
        student=await db.Users.SingleAsync(x=>x.Id==student.Id);student.EmailConfirmed=true;await db.SaveChangesAsync();
        var program=await db.OgrenciProgramlari.AsNoTracking().SingleAsync(x=>x.OgrenciId==student.Id);
        var period=new Donem{Id=Guid.NewGuid(),AkademikYilBaslangici=2026,Yariyil=AkademikYariyil.Guz,Kod="2026-1",Ad="2026 Güz",IslemDonemiMi=true};
        var gate=new DersKayitKapisi{DonemId=period.Id,AcikMi=false};db.Donemler.Add(period);
        if(kapiTanimli) db.DersKayitKapilari.Add(gate);
        await db.SaveChangesAsync();
        var template=await db.DersSablonlari.AsNoTracking().SingleAsync(x=>x.Id==program.MufredatSablonId);
        var course=await db.SablonDersleri.Where(x=>x.SablonId==template.Id).Select(x=>x.DersId).SingleAsync();
        var input=new DersListeKomutModel{ProgramId=program.Id,DonemId=period.Id,SablonSurum=Convert.ToBase64String(template.RowVersion),Dersler=[course],Gerekce="FYK karar tarih/sayı; test dayanağı"};
        var lists=sp.GetRequiredService<DersListeServisi>();var approvals=sp.GetRequiredService<DersOnayServisi>();
        Assert.Equal(DersListeSonucu.KayitKapali,(await lists.GonderAsync(student.Id,new(program.Id,period.Id,input.SablonSurum,[course]))).Sonuc);
        Assert.Equal(DersListeSonucu.IzinYok,(await MazeretliDersKaydi.KaydetAsync(db,lists,approvals,student.Id,input,default)).Sonuc);
        Assert.False(await db.DersSecimleri.AnyAsync());
        var result=await MazeretliDersKaydi.KaydetAsync(db,lists,approvals,fixture.User.Id,input,default);
        Assert.Equal(DersListeSonucu.Basarili,result.Sonuc);
        var list=await db.DersSecimleri.AsNoTracking().SingleAsync();Assert.True(list.MazeretliMi);Assert.True(list.OgrenciKilidi);Assert.Equal(DersSecimiDurumu.Onaylandi,list.Durum);
        Assert.Equal(DersOnaySonucu.Gecersiz,await approvals.OnaylaAsync(fixture.User.Id,new(list.Id,Convert.ToBase64String(list.RowVersion),DersSecimiDurumu.OnayBekliyor,"Düzeltme",GeriAl:true)));
        if(kapiTanimli) gate=await db.DersKayitKapilari.SingleAsync(); else db.DersKayitKapilari.Add(gate);
        gate.AcikMi=true;await db.SaveChangesAsync();
        Assert.Equal(DersOnaySonucu.Basarili,await approvals.OnaylaAsync(fixture.User.Id,new(list.Id,Convert.ToBase64String(list.RowVersion),DersSecimiDurumu.OnayBekliyor,"Koordinatör düzeltmesi",GeriAl:true)));
        list=await db.DersSecimleri.AsNoTracking().SingleAsync();Assert.Equal(DersSecimiDurumu.OnayBekliyor,list.Durum);Assert.True(list.OgrenciKilidi);
        Assert.Equal(DersListeSonucu.Cakisma,(await lists.GonderAsync(student.Id,new(program.Id,period.Id,input.SablonSurum,[course],Convert.ToBase64String(list.RowVersion)))).Sonuc);
    }
}
