using System.Net;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.Eposta;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;
using SkiaSharp;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CapYandal.Tests;

[Collection("Yalıtılmış SQL kabul")]
public sealed class KullaniciTarayiciHostTests
{
    private sealed class IlkOnayHatasi(bool enabled) : SaveChangesInterceptor
    {
        private int remaining = enabled ? 1 : 0;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(x => x.State == EntityState.Added && x.Entity.Islem == "DersListesiOnayla") &&
                Interlocked.CompareExchange(ref remaining, 0, 1) == 1) throw new InvalidOperationException("Yalıtılmış testte ilk onay audit hatası");
            return ValueTask.FromResult(result);
        }
    }
    private sealed class TestOptions:IOptions<EpostaGonderimOptions>
    { public string Address="https://localhost";public EpostaGonderimOptions Value=>new(){Etkin=true,UygulamaAdresi=Address}; }
    private sealed class Mailbox(string file):IEpostaGonderici
    {
        private readonly List<EpostaIletisi> messages=[];
        public Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi message,CancellationToken ct=default)
        {lock(messages){messages.Add(message);File.WriteAllText(file,JsonSerializer.Serialize(messages));}return Task.FromResult(EpostaGonderimSonucu.SmtpSunucusuKabulEtti);}
    }
    [SqlServerFact]
    public async Task UcRolGercekTarayici()
    {
        var root=Environment.GetEnvironmentVariable("CAPYANDAL_UI_KLASORU");
        if(root is null)return;
        root=Path.GetFullPath(root);Assert.Contains(Path.Combine("output","yerel-deneme","UI_TEST_"),root,StringComparison.OrdinalIgnoreCase);Assert.True(Directory.Exists(root));
        var ready=Path.Combine(root,"hazir.json");var done=Path.Combine(root,"tamam.txt");var mail=Path.Combine(root,"posta.json");var pdf=Path.Combine(root,"sentetik.pdf");
        Assert.False(File.Exists(ready));File.WriteAllText(mail,"[]");
        using(var output=File.Create(pdf))using(var document=SKDocument.CreatePdf(output)){
            var canvas=document.BeginPage(595,842);canvas.Clear(SKColors.White);
            using var font=new SKFont(SKTypeface.Default,18);using var paint=new SKPaint{Color=SKColors.Black};
            canvas.DrawText("SENTETIK TEST TRANSKRIPTI - RESMI DEGILDIR",30,70,font,paint);
            canvas.DrawText("Ders: 3301156   Not: BB   Donem: 2025-2026 Guz",30,110,font,paint);
            document.EndPage();document.Close();
        }
        var options=new TestOptions();var coordinator=Guid.NewGuid();var head=Guid.NewGuid();var student=Guid.NewGuid();var program=Guid.NewGuid();var period=Guid.NewGuid();var oldPeriod=Guid.NewGuid();var template=Guid.NewGuid();var course=Guid.NewGuid();var list=Guid.NewGuid();
        var courseRequestTest = Environment.GetEnvironmentVariable("CAPYANDAL_UI_DERS_BAZLI") == "1";
        var correctionTest = Environment.GetEnvironmentVariable("CAPYANDAL_UI_DUZELTME") == "1" || courseRequestTest;
        var firstApprovalFailure = new IlkOnayHatasi(Environment.GetEnvironmentVariable("CAPYANDAL_UI_DUZELTME") == "1");
        var secret=Guid.NewGuid().ToString("N")[..12]+"aA1!";
        var sampleType=Environment.GetEnvironmentVariable("CAPYANDAL_UI_CAP")=="1"?OgrenciProgramTuru.Cap:OgrenciProgramTuru.YanDal;
        await using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(builder=>{
            builder.UseSetting("ConnectionStrings:CapYandal", YalitilmisSqlKabul.Baglanti);
            builder.UseEnvironment("Development");builder.ConfigureTestServices(services=>{
                services.RemoveAll<AppDbContext>();services.AddScoped(_=>new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(YalitilmisSqlKabul.Baglanti).AddInterceptors(firstApprovalFailure).Options));
                services.RemoveAll<IEpostaGonderici>();services.AddSingleton<IEpostaGonderici>(new Mailbox(mail));services.AddSingleton<IOptions<EpostaGonderimOptions>>(options);
                services.RemoveAll<BelgeDeposu>();services.AddSingleton(new BelgeDeposu(Path.Combine(root,"vault"),Path.Combine(root,"webroot"),BelgeDenetimTestVerisi.Denetim()));
            });
        });
        try
        {
            factory.UseKestrel(k=>k.Listen(IPAddress.Loopback,0,e=>e.UseHttps()));factory.StartServer();
            using(var scope=factory.Services.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();Assert.StartsWith("CapYandal_Kabul_",db.Database.GetDbConnection().Database);
                var users=scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                foreach(var (id,role,login) in new[]{(coordinator,UygulamaRolleri.Koordinator,"sentetik.ui.koordinator"),(head,UygulamaRolleri.BolumBaskani,"sentetik.ui.baskan"),(student,UygulamaRolleri.Ogrenci,"000000034")}){
                    if(!await roles.RoleExistsAsync(role))Assert.True((await roles.CreateAsync(new(role))).Succeeded);
                    var user=new UygulamaKullanicisi{Id=id,UserName=login,OgrenciNo=role==UygulamaRolleri.Ogrenci?login:null,Email=login+"@test.invalid",EmailConfirmed=true,AktifMi=true,Ad="Sentetik",Soyad=role};
                    Assert.True((await users.CreateAsync(user,secret)).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);
                }
                db.DersSablonlari.Add(new(){Id=template,Tur=sampleType,KaynakAnaDal=sampleType==OgrenciProgramTuru.Cap?"Sentetik":null,HedefBolum="Bilgisayar Mühendisliği",Ad="Sentetik UI Müfredatı",MufredatAdi="Yeni Müfredat",MufredatNo=1,OlusturanKullaniciId=coordinator,OlusturulmaAni=DateTimeOffset.UtcNow});
                var entryYear = Environment.GetEnvironmentVariable("CAPYANDAL_UI_ESKI_DONEM") == "1" ? 2020 : 2025;
                db.OgrenciProgramlari.Add(new(){Id=program,OgrenciId=student,Tur=sampleType,HedefBolum="Bilgisayar Mühendisliği",KaynakAnaDal="Sentetik",MufredatSablonId=template,BaslangicTarihi=new(entryYear,9,1),KabulAkademikYilBaslangici=entryYear,KabulYariyili=AkademikYariyil.Guz});
                db.Donemler.AddRange(new Donem{Id=period,AkademikYilBaslangici=2026,Yariyil=AkademikYariyil.Guz,Kod="ui26g",Ad="2026–2027 Güz",IslemDonemiMi=true},new Donem{Id=oldPeriod,AkademikYilBaslangici=2025,Yariyil=AkademikYariyil.Guz,Kod="ui25g",Ad="2025–2026 Güz"});
                db.Dersler.Add(new(){Id=course,Tur=OgrenciProgramTuru.YanDal,HedefBolum="Bilgisayar Mühendisliği",Kod="3301156",Ad="BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ",Akts=4});
                db.SablonDersleri.Add(new(){SablonId=template,DersId=course,Kod="3301156",Ad="BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ",Akts=4,Kredi=3,Tur=DersTuru.Zorunlu,MufredatYariyili=1});
                if (correctionTest) {
                    var secondCourse = Guid.NewGuid();
                    db.Dersler.Add(new(){Id=secondCourse,Tur=OgrenciProgramTuru.YanDal,HedefBolum="Bilgisayar Mühendisliği",Kod="3301354",Ad="VERİ YAPILARI VE UYGULAMALARI",Akts=4});
                    db.SablonDersleri.Add(new(){SablonId=template,DersId=secondCourse,Kod="3301354",Ad="VERİ YAPILARI VE UYGULAMALARI",Akts=4,Kredi=3.5m,Tur=DersTuru.Zorunlu,MufredatYariyili=3});
                }
                if (courseRequestTest) {
                    var thirdCourse = Guid.NewGuid();
                    db.Dersler.Add(new(){Id=thirdCourse,Tur=OgrenciProgramTuru.YanDal,HedefBolum="Bilgisayar Mühendisliği",Kod="3301454",Ad="VERİ TABANI YÖNETİM SİSTEMLERİ",Akts=5});
                    db.SablonDersleri.Add(new(){SablonId=template,DersId=thirdCourse,Kod="3301454",Ad="VERİ TABANI YÖNETİM SİSTEMLERİ",Akts=5,Kredi=3.5m,Tur=DersTuru.Zorunlu,MufredatYariyili=4});
                }
                db.DersSecimleri.Add(new(){Id=list,ProgramId=program,DonemId=period,SablonId=template,GonderenKullaniciId=student,GonderimAni=DateTimeOffset.UtcNow,Durum=DersSecimiDurumu.Onaylandi,OnaylayanKullaniciId=coordinator,OnayAni=DateTimeOffset.UtcNow,OgrenciKilidi=true});
                db.DersSecimKalemleri.Add(new(){Id=Guid.NewGuid(),ListeId=list,ProgramId=program,DonemId=period,SablonId=template,DersId=course,DersKoduKopyasi="3301156",DersAdiKopyasi="BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ",AktsKopyasi=4,KrediKopyasi=3,TurKopyasi=DersTuru.Zorunlu,MufredatYariyiliKopyasi=1,EkleyenKullaniciId=student,EklenmeAni=DateTimeOffset.UtcNow});
                var oldList=Guid.NewGuid();
                db.DersSecimleri.Add(new(){Id=oldList,ProgramId=program,DonemId=oldPeriod,SablonId=template,GonderenKullaniciId=student,GonderimAni=DateTimeOffset.UtcNow,Durum=DersSecimiDurumu.Onaylandi,OnaylayanKullaniciId=coordinator,OnayAni=DateTimeOffset.UtcNow,OgrenciKilidi=true});
                db.DersSecimKalemleri.Add(new(){Id=Guid.NewGuid(),ListeId=oldList,ProgramId=program,DonemId=oldPeriod,SablonId=template,DersId=course,DersKoduKopyasi="3301156",DersAdiKopyasi="BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ",AktsKopyasi=4,KrediKopyasi=3,TurKopyasi=DersTuru.Zorunlu,MufredatYariyiliKopyasi=1,EkleyenKullaniciId=student,EklenmeAni=DateTimeOffset.UtcNow});
                await db.SaveChangesAsync();
                var selectingStudent=new UygulamaKullanicisi{Id=Guid.NewGuid(),UserName="000000035",OgrenciNo="000000035",Email="000000035@test.invalid",EmailConfirmed=true,AktifMi=true,Ad="Sentetik",Soyad="Ders Seçimi"};
                Assert.True((await users.CreateAsync(selectingStudent,secret)).Succeeded);Assert.True((await users.AddToRoleAsync(selectingStudent,UygulamaRolleri.Ogrenci)).Succeeded);
                db.OgrenciProgramlari.Add(new(){Id=Guid.NewGuid(),OgrenciId=selectingStudent.Id,Tur=OgrenciProgramTuru.YanDal,HedefBolum="Bilgisayar Mühendisliği",KaynakAnaDal="Sentetik",MufredatSablonId=template,BaslangicTarihi=new(2026,9,1),KabulAkademikYilBaslangici=2026,KabulYariyili=AkademikYariyil.Guz});
                await db.SaveChangesAsync();
                Assert.Equal(CapYandal.Web.Services.DersKaydi.KayitKapiSonucu.Basarili,await scope.ServiceProvider.GetRequiredService<CapYandal.Web.Services.DersKaydi.KayitKapisiServisi>().KaydetAsync(coordinator,new(){Yil=2026,Yariyil=1,Niyet=1,Baslangic="",Bitis=""}));
            }
            using(var scope=factory.Services.CreateScope()){var raw=Assert.Single(scope.ServiceProvider.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses);options.Address=new UriBuilder(raw){Host="localhost"}.Uri.ToString().TrimEnd('/');}
            await File.WriteAllTextAsync(ready,JsonSerializer.Serialize(new{address=options.Address,password=secret,program,student,pdf}));
            var until=DateTimeOffset.UtcNow.AddMinutes(12);while(!File.Exists(done)&&DateTimeOffset.UtcNow<until)await Task.Delay(500);
            Assert.True(File.Exists(done),"Tarayıcı denemesi tamamlanmadı");Assert.Equal("basarili",(await File.ReadAllTextAsync(done)).Trim());
        }
        finally{foreach(var file in new[]{ready,done,mail,pdf})if(File.Exists(file))File.Delete(file);}
    }
}
