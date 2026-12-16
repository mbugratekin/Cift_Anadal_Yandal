using System.Data;
using System.Text;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class BelgeArsivSqlTests
{
    // Toplu arşiv kabulü — yalnız bu testin GUID DB/deposu; mevcut geliştirme kayıtlarına erişmez.
    [SqlServerFact]
    public async Task IstekRetYenilemeOnayVeKaliciKilitAyniArsivdeKorunur()
    {
        var name="CapYandal_Kabul_"+Guid.NewGuid().ToString("N");
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z",name);
        string Cs(string database)=>new SqlConnectionStringBuilder{DataSource="lpc:localhost",InitialCatalog=database,IntegratedSecurity=true,Encrypt=true,TrustServerCertificate=true,Pooling=false,ConnectTimeout=10}.ConnectionString;
        var root=Path.Combine(Path.GetTempPath(),name);var vault=Path.Combine(root,"belgeler");var created=false;var ownRoot=false;
        await using var admin=new SqlConnection(Cs("master"));await admin.OpenAsync();
        try
        {
            Assert.False(Directory.Exists(root));Directory.CreateDirectory(vault);ownRoot=true;
            await using(var command=admin.CreateCommand()) {command.CommandText=$"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{name}];";await command.ExecuteNonQueryAsync();created=true;}
            await using(var backup=admin.CreateCommand())
            {
                backup.CommandTimeout=60;
                backup.CommandText=$"DECLARE @dir nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')); IF @dir IS NULL THROW 51000,N'Yedek dizini bilinmiyor',1; DECLARE @file nvarchar(4000)=@dir+CASE WHEN RIGHT(@dir,1) IN (N'\\',N'/') THEN N'' ELSE N'\\' END+N'{name}_Bos.bak'; BACKUP DATABASE [{name}] TO DISK=@file WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM;";
                await backup.ExecuteNonQueryAsync();
            }
            await using(var schema=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(name)).Options)) {await schema.Database.MigrateAsync();Assert.False(schema.Database.HasPendingModelChanges());}
            await using(var connection=new SqlConnection(Cs(name)))
            {
                await connection.OpenAsync();Assert.Equal(name,connection.Database);
                var kilitliTxAcik=false;
                var scanCount=0;
                var depot=new BelgeDeposu(vault,Path.Combine(root,"webroot"),BelgeDenetimTestVerisi.Denetim(ekTarama:()=>{scanCount++;Assert.False(kilitliTxAcik);}));
                var services=new ServiceCollection();services.AddLogging();services.AddSingleton<TimeProvider>(TimeProvider.System);services.AddSingleton(depot);
                services.AddScoped(_=>{
                    var ctx=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(name)).AddInterceptors(new KilitIzleyici(v=>kilitliTxAcik=v)).Options);
                    return ctx;
                });
                services.AddIdentityCore<UygulamaKullanicisi>(o=>o.User.RequireUniqueEmail=true).AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();
                services.AddScoped<HesapErisimi>();services.AddScoped<DersListeServisi>();services.AddScoped<EvrakKayitServisi>();services.AddScoped<BelgeIncelemeServisi>();services.AddScoped<EvrakOkumaServisi>();services.AddScoped<KisiselBelgeOkumaServisi>();
                await using(var provider=services.BuildServiceProvider())
                {
                    var coordinator=Guid.NewGuid();var student=Guid.NewGuid();var other=Guid.NewGuid();var head=Guid.NewGuid();var program=Guid.NewGuid();var foreign=Guid.NewGuid();var period=Guid.NewGuid();
                    using(var scope=provider.CreateScope())
                    {
                        var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();var users=scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                        foreach(var role in new[]{UygulamaRolleri.Koordinator,UygulamaRolleri.Ogrenci,UygulamaRolleri.BolumBaskani})Assert.True((await roles.CreateAsync(new(role))).Succeeded);
                        foreach(var (id,role,login) in new[]{(coordinator,UygulamaRolleri.Koordinator,"sentetik.arsiv"),(student,UygulamaRolleri.Ogrenci,"000000010"),(other,UygulamaRolleri.Ogrenci,"000000011"),(head,UygulamaRolleri.BolumBaskani,"sentetik.baskan")})
                        {
                            var user=new UygulamaKullanicisi{Id=id,UserName=login,OgrenciNo=role==UygulamaRolleri.Ogrenci?login:null,Ad="Sentetik",Soyad="Arşiv",Email=id+"@test.invalid",EmailConfirmed=true,AktifMi=true};
                            Assert.True((await users.CreateAsync(user,Guid.NewGuid().ToString("N")+"aA1!")).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);
                        }
                        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        foreach(var (id,owner) in new[]{(program,student),(foreign,other)}) db.OgrenciProgramlari.Add(new(){Id=id,OgrenciId=owner,Tur=OgrenciProgramTuru.Cap,HedefBolum="Bilgisayar Mühendisliği",KaynakAnaDal="Sentetik",BaslangicTarihi=new(2026,10,1)});
                        db.Donemler.Add(new(){Id=period,AkademikYilBaslangici=2026,Yariyil=AkademikYariyil.Guz,Ad="2026–2027 Güz",Kod="sentetik-arsiv",IslemDonemiMi=true});
                        db.Belgeler.Add(new(){Id=Guid.NewGuid(),Kapsam=BelgeKapsami.Genel,Tur="Resmî bağlantı",ResmiBaglanti="https://example.invalid/belge",YukleyenKullaniciId=coordinator,YuklemeAni=DateTimeOffset.UtcNow});
                        await db.SaveChangesAsync();
                    }
                    var request=new EkBelgeIsteModeli{IstekId=Guid.NewGuid(),ProgramId=program,DonemId=period,Tur=KisiselBelgeTuru.CapYanDalTranskripti,Metin="Sentetik transkripti yükleyin."};
                    async Task<BelgeIncelemeSonucu> Ask(Guid actor) {using var scope=provider.CreateScope();return await scope.ServiceProvider.GetRequiredService<BelgeIncelemeServisi>().IsteAsync(actor,request);}
                    Assert.Equal(BelgeIncelemeSonucu.IzinYok,await Ask(head));Assert.Equal(BelgeIncelemeSonucu.IzinYok,await Ask(student));Assert.Equal(BelgeIncelemeSonucu.Basarili,await Ask(coordinator));Assert.Equal(BelgeIncelemeSonucu.Cakisma,await Ask(coordinator));
                    async Task<EvrakKayitCevabi> Upload(Guid actor,Guid target,string label,Guid? series=null,KisiselBelgeTuru type=KisiselBelgeTuru.CapYanDalTranskripti,string? reason=null)
                    {
                        using var scope=provider.CreateScope();using var stream=new MemoryStream(BelgeDenetimTestVerisi.Pdf(label));
                        var file=new FormFile(stream,0,stream.Length,"file",label+".pdf"){Headers=new HeaderDictionary(),ContentType="application/pdf"};
                        return await scope.ServiceProvider.GetRequiredService<EvrakKayitServisi>().GonderAsync(actor,target,period,null,file,type,series,request.IstekId,yenilemeGerekcesi:reason);
                    }
                    Assert.Equal(EvrakKayitKodu.IzinYok,(await Upload(other,program,"yabanci")).Kod);
                    Assert.Equal(EvrakKayitKodu.IzinYok,(await Upload(student,program,"yanlis-tur",type:KisiselBelgeTuru.ImzaliForm)).Kod);
                    Assert.Empty(Directory.GetFiles(vault));
                    // Liste ve eki birlikte işlendiği için dosya önce taranır; hatalı liste kalıcı kayıt bırakmaz.
                    using(var scope=provider.CreateScope())
                    using(var stream=new MemoryStream(BelgeDenetimTestVerisi.Pdf("liste-eki")))
                    {
                        var beforeScans=scanCount;
                        var file=new FormFile(stream,0,stream.Length,"file","liste-eki.pdf"){Headers=new HeaderDictionary(),ContentType="application/pdf"};
                        var rejected=await scope.ServiceProvider.GetRequiredService<EvrakKayitServisi>().ListeyleGonderAsync(student,
                            new(program,period,"AAAAAAAAAAA=",[Guid.NewGuid()]),file);
                        Assert.NotEqual(DersListeSonucu.Basarili,rejected.Sonuc);
                        Assert.Equal(beforeScans+1,scanCount);
                        Assert.Empty(Directory.GetFiles(vault));
                        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().DersSecimleri.AnyAsync());
                    }
                    var first=await Upload(student,program,"v1");Assert.Equal(EvrakKayitKodu.Basarili,first.Kod);
                    async Task<Belge> Doc(Guid id) {using var scope=provider.CreateScope();return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Belgeler.AsNoTracking().SingleAsync(b=>b.Id==id);}
                    var v1=await Doc(first.BelgeId!.Value);Assert.Equal(BelgeOnayDurumu.OnayBekliyor,v1.OnayDurumu);Assert.Equal(1,v1.KisiselSurumNo);
                    using(var scope=provider.CreateScope()) {
                        var reader=scope.ServiceProvider.GetRequiredService<KisiselBelgeOkumaServisi>();
                        var link=Assert.Single(await reader.TranskriptlerAsync(student,program));
                        Assert.Equal(v1.Id,link.Id);Assert.Equal(period,link.DonemId);Assert.True(link.Pdf);
                        Assert.Empty(await reader.TranskriptlerAsync(other,program));
                        Assert.Single(await reader.TranskriptlerAsync(coordinator,program));
                        Assert.Single(await reader.TranskriptlerAsync(head,program));
                    }
                    async Task<BelgeIncelemeSonucu> Decide(Guid actor,Belge b,BelgeOnayDurumu choice,string? reason=null)
                    {using var scope=provider.CreateScope();return await scope.ServiceProvider.GetRequiredService<BelgeIncelemeServisi>().KararVerAsync(actor,new(){ProgramId=program,BelgeId=b.Id,Surum=b.RowVersion,Karar=choice,Gerekce=reason});}
                    Assert.Equal(BelgeIncelemeSonucu.IzinYok,await Decide(head,v1,BelgeOnayDurumu.Onaylandi));
                    Assert.Equal(BelgeIncelemeSonucu.Gecersiz,await Decide(coordinator,v1,BelgeOnayDurumu.Reddedildi));
                    Assert.Equal(BelgeIncelemeSonucu.Basarili,await Decide(coordinator,v1,BelgeOnayDurumu.Reddedildi,"Eksik sayfa"));
                    var second=await Upload(student,program,"v2");Assert.Equal(EvrakKayitKodu.Basarili,second.Kod);
                    var v2=await Doc(second.BelgeId!.Value);Assert.Equal(v1.KisiselBelgeSerisiId,v2.KisiselBelgeSerisiId);Assert.Equal(2,v2.KisiselSurumNo);
                    Assert.Equal(BelgeIncelemeSonucu.Cakisma,await Decide(coordinator,v1,BelgeOnayDurumu.Onaylandi));
                    Assert.Equal(BelgeIncelemeSonucu.Basarili,await Decide(coordinator,v2,BelgeOnayDurumu.Onaylandi));
                    Assert.Equal(EvrakKayitKodu.IzinYok,(await Upload(student,program,"kilitli")).Kod);
                    Assert.Equal(EvrakKayitKodu.Gecersiz,(await Upload(coordinator,program,"gerekcesiz")).Kod);
                    var third=await Upload(coordinator,program,"v3",reason:"Belge sayfası düzeltildi");Assert.Equal(EvrakKayitKodu.Basarili,third.Kod);
                    var v3=await Doc(third.BelgeId!.Value);Assert.Equal(3,v3.KisiselSurumNo);Assert.Equal(BelgeOnayDurumu.OnayBekliyor,v3.OnayDurumu);
                    Assert.Equal(EvrakKayitKodu.IzinYok,(await Upload(student,program,"v4-denied")).Kod);
                    Assert.Equal(3,Directory.GetFiles(vault).Length);
                    using(var scope=provider.CreateScope())
                    {
                        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        Assert.True((await db.KisiselBelgeSerileri.AsNoTracking().SingleAsync()).OgrenciKilidi);
                        Assert.Equal(BelgeOnayDurumu.Reddedildi,(await Doc(v1.Id)).OnayDurumu);Assert.Equal(BelgeOnayDurumu.Onaylandi,(await Doc(v2.Id)).OnayDurumu);
                        Assert.Equal(EkBelgeIstegiDurumu.Yuklendi,(await db.EkBelgeIstekleri.AsNoTracking().SingleAsync()).Durum);
                        var reader=scope.ServiceProvider.GetRequiredService<EvrakOkumaServisi>();var own=await reader.OkuAsync(student,program,2026,1);
                        Assert.NotNull(own);var context=Assert.Single(own.Baglamlar);Assert.Equal(3,context.Dosyalar.Count);Assert.All(context.Dosyalar,d=>Assert.True(d.OgrenciKilidi));Assert.True(Assert.Single(context.Istekler).OgrenciKilidi);
                        Assert.Null(await reader.OkuAsync(other,program,2026,1));
                        var before=await scope.ServiceProvider.GetRequiredService<KisiselBelgeOkumaServisi>().OkuAsync(student,v1.Id);Assert.NotNull(before);
                        await using var bytes=await depot.AcAsync(before.Dosya);using var downloaded=new MemoryStream();await bytes.CopyToAsync(downloaded);Assert.Equal(BelgeDenetimTestVerisi.Pdf("v1"),downloaded.ToArray());
                        Assert.Null(await scope.ServiceProvider.GetRequiredService<KisiselBelgeOkumaServisi>().OkuAsync(other,v1.Id));
                        var locked=await db.KisiselBelgeSerileri.SingleAsync();locked.OgrenciKilidi=false;
                        await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
                    }
                    // İstek/seri composite FK: başka program bağının doğrudan EF girişinden geçmemesi.
                    using(var scope=provider.CreateScope())
                    {
                        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();await using var fkTx=await db.Database.BeginTransactionAsync();var submission=new EvrakGonderimi{Id=Guid.NewGuid(),ProgramId=foreign,DonemId=period,GonderenKullaniciId=other,GonderimAni=DateTimeOffset.UtcNow};db.EvrakGonderimleri.Add(submission);
                        db.Belgeler.Add(new(){Id=Guid.NewGuid(),Kapsam=BelgeKapsami.Kisisel,Tur="Kişisel evrak",ProgramId=foreign,EvrakGonderimiId=submission.Id,YukleyenKullaniciId=other,YuklemeAni=DateTimeOffset.UtcNow,
                            KisiselBelgeSerisiId=v1.KisiselBelgeSerisiId,KisiselSurumNo=9,KisiselTur=v1.KisiselTur,ArsivDonemId=period,EkBelgeIstegiId=request.IstekId,OnayDurumu=BelgeOnayDurumu.OnayBekliyor,
                            DosyaAdi="yabanci.pdf",DepolamaAnahtari=v1.DepolamaAnahtari,IcerikTuru=v1.IcerikTuru,BoyutBayt=v1.BoyutBayt,Sha256=v1.Sha256});
                        await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());await fkTx.RollbackAsync();
                    }
                }
                await connection.CloseAsync();
                await using(var restore=admin.CreateCommand())
                {
                    restore.CommandTimeout=90;
                    restore.CommandText=$"DECLARE @dir nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')); DECLARE @file nvarchar(4000)=@dir+CASE WHEN RIGHT(@dir,1) IN (N'\\',N'/') THEN N'' ELSE N'\\' END+N'{name}_Bos.bak'; ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [{name}] FROM DISK=@file WITH REPLACE,CHECKSUM; ALTER DATABASE [{name}] SET MULTI_USER;";
                    await restore.ExecuteNonQueryAsync();
                }
                await connection.OpenAsync();await using var absent=connection.CreateCommand();absent.CommandText="SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";
                Assert.Equal(0,Convert.ToInt32(await absent.ExecuteScalarAsync()));
            }
        }
        finally
        {
            if(created){Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z",name);await using var drop=admin.CreateCommand();drop.CommandText=$"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;DROP DATABASE [{name}];END";await drop.ExecuteNonQueryAsync();}
            await using var gone=admin.CreateCommand();gone.CommandText="SELECT DB_ID(@name)";gone.Parameters.AddWithValue("@name",name);Assert.True(await gone.ExecuteScalarAsync() is null or DBNull);
            if(ownRoot)
            {
                Assert.Equal(name,Path.GetFileName(root));Assert.Equal(Path.GetFullPath(Path.Combine(Path.GetTempPath(),name)),Path.GetFullPath(root));
                foreach(var file in Directory.GetFiles(vault)){Assert.Matches(@"\A[a-f0-9]{32}\.(pdf|docx)\z",Path.GetFileName(file));File.Delete(file);}
                Directory.Delete(vault,false);Directory.Delete(root,false);Assert.False(Directory.Exists(root));
            }
        }
    }

    private sealed class KilitIzleyici(Action<bool> durum) : Microsoft.EntityFrameworkCore.Diagnostics.DbTransactionInterceptor
    {
        public override System.Data.Common.DbTransaction TransactionStarted(System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData, System.Data.Common.DbTransaction result)
        { durum(true); return result; }
        public override ValueTask<System.Data.Common.DbTransaction> TransactionStartedAsync(System.Data.Common.DbConnection connection, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData, System.Data.Common.DbTransaction result, CancellationToken cancellationToken = default)
        { durum(true); return ValueTask.FromResult(result); }
        public override void TransactionCommitted(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData) => durum(false);
        public override Task TransactionCommittedAsync(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        { durum(false); return Task.CompletedTask; }
        public override void TransactionRolledBack(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData) => durum(false);
        public override Task TransactionRolledBackAsync(System.Data.Common.DbTransaction transaction, Microsoft.EntityFrameworkCore.Diagnostics.TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        { durum(false); return Task.CompletedTask; }
    }
}
