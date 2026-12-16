using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class GenelBelgeArsivSqlTests
{
    private sealed class AuditFailure : SaveChangesInterceptor
    {
        public bool Enabled;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data, InterceptionResult<int> result, CancellationToken cancellationToken=default)
        {
            if(Enabled && data.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(e=>e.State==EntityState.Added && e.Entity.Islem=="GenelBelgeArsivlendi"))throw new InvalidOperationException("Sentetik denetim hatası");
            return ValueTask.FromResult(result);
        }
    }
    [SqlServerFact]
    public async Task ArsivYetkiSurumDenetimHatasiVeGeriAlmaDosyayiKorur()
    {
        var name = "CapYandal_Kabul_" + Guid.NewGuid().ToString("N");
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
        static string Cs(string db) => new SqlConnectionStringBuilder { DataSource = "lpc:localhost", InitialCatalog = db,
            IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10 }.ConnectionString;
        await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync();
        var created = false;
        try
        {
            await using (var cmd = admin.CreateCommand())
            {
                cmd.CommandTimeout = 90;
                cmd.CommandText = $"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{name}];";
                await cmd.ExecuteNonQueryAsync(); created = true;
            }
            var failure=new AuditFailure();var services=new ServiceCollection();services.AddLogging();services.AddSingleton<TimeProvider>(TimeProvider.System);
            services.AddScoped(_=>new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(name)).AddInterceptors(failure).Options));
            services.AddIdentityCore<UygulamaKullanicisi>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();services.AddScoped<HesapErisimi>();services.AddScoped<GenelBelgeArsivServisi>();
            await using var provider=services.BuildServiceProvider();var coordinator=Guid.NewGuid();var head=Guid.NewGuid();var student=Guid.NewGuid();var documentId=Guid.NewGuid();var definition=Guid.NewGuid();
            using(var scope=provider.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.MigrateAsync();
                var users=scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                foreach(var (id,role) in new[]{(coordinator,UygulamaRolleri.Koordinator),(head,UygulamaRolleri.BolumBaskani),(student,UygulamaRolleri.Ogrenci)})
                {
                    if(!await roles.RoleExistsAsync(role))Assert.True((await roles.CreateAsync(new(role))).Succeeded);
                    var user=new UygulamaKullanicisi{Id=id,UserName=role==UygulamaRolleri.Ogrenci?"000000034":"arsiv."+id.ToString("N"),OgrenciNo=role==UygulamaRolleri.Ogrenci?"000000034":null,Ad="Sentetik",Soyad="Arşiv",Email=id+"@test.invalid",EmailConfirmed=true,AktifMi=true};
                    Assert.True((await users.CreateAsync(user,Guid.NewGuid().ToString("N")+"aA1!")).Succeeded);Assert.True((await users.AddToRoleAsync(user,role)).Succeeded);
                }
                db.GenelBelgeTanimlari.Add(new(){Id=definition,Tur="Akademik takvim"});
                db.Belgeler.Add(new(){Id=documentId,GenelBelgeId=definition,SurumNo=1,Kapsam=BelgeKapsami.Genel,Tur="Akademik takvim",DosyaAdi="sentetik.pdf",DepolamaAnahtari="sentetik.pdf",IcerikTuru="application/pdf",BoyutBayt=10,Sha256=new string('A',64),YukleyenKullaniciId=coordinator,YuklemeAni=DateTimeOffset.UtcNow});await db.SaveChangesAsync();
            }
            async Task<Belge> Read(){using var s=provider.CreateScope();return await s.ServiceProvider.GetRequiredService<AppDbContext>().Belgeler.AsNoTracking().SingleAsync(b=>b.Id==documentId);}
            async Task<GenelBelgeKayitKodu> Set(Guid actor,byte[] version,bool value){using var s=provider.CreateScope();return await s.ServiceProvider.GetRequiredService<GenelBelgeArsivServisi>().KaydetAsync(actor,documentId,version,value);}
            var before=await Read();Assert.False(before.GenelArsivdeMi);
            Assert.Equal(GenelBelgeKayitKodu.IzinYok,await Set(head,before.RowVersion,true));Assert.Equal(GenelBelgeKayitKodu.IzinYok,await Set(student,before.RowVersion,true));
            Assert.Equal(GenelBelgeKayitKodu.Gecersiz,await Set(coordinator,[],true));Assert.Equal(GenelBelgeKayitKodu.Cakisma,await Set(coordinator,new byte[8],true));
            failure.Enabled=true;Assert.Equal(GenelBelgeKayitKodu.Basarisiz,await Set(coordinator,before.RowVersion,true));failure.Enabled=false;
            Assert.False((await Read()).GenelArsivdeMi);
            using(var s=provider.CreateScope())Assert.False(await s.ServiceProvider.GetRequiredService<AppDbContext>().DegisiklikGecmisi.AnyAsync(a=>a.VarlikAnahtari==documentId.ToString()));
            Assert.Equal(GenelBelgeKayitKodu.Basarili,await Set(coordinator,before.RowVersion,true));var archived=await Read();Assert.True(archived.GenelArsivdeMi);
            Assert.Equal(before.DepolamaAnahtari,archived.DepolamaAnahtari);Assert.Equal(before.Sha256,archived.Sha256);Assert.Equal(before.SurumNo,archived.SurumNo);Assert.Equal(before.IcerikDurumu,archived.IcerikDurumu);Assert.Null(archived.OnayDurumu);
            Assert.Equal(GenelBelgeKayitKodu.Cakisma,await Set(coordinator,before.RowVersion,false));
            Assert.Equal(GenelBelgeKayitKodu.Basarili,await Set(coordinator,archived.RowVersion,false));Assert.False((await Read()).GenelArsivdeMi);
            using(var s=provider.CreateScope())
            {
                var db=s.ServiceProvider.GetRequiredService<AppDbContext>();var audits=await db.DegisiklikGecmisi.Where(a=>a.VarlikAnahtari==documentId.ToString()).ToArrayAsync();Assert.Equal(2,audits.Length);Assert.All(audits,a=>Assert.Equal(coordinator,a.YapanKullaniciId));Assert.Contains(audits,a=>a.Islem=="GenelBelgeArsivlendi");Assert.Contains(audits,a=>a.Islem=="GenelBelgeArsivdenAlindi");
                Assert.Single(await db.Belgeler.Where(b=>b.GenelBelgeId==definition).ToArrayAsync());
            }
        }
        finally
        {
            if (created)
            {
                await using var drop = admin.CreateCommand();
                drop.CommandTimeout = 90;
                drop.CommandText = $"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}];";
                await drop.ExecuteNonQueryAsync();
            }
        }
    }
}
