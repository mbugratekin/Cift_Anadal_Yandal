using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Hesap;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;
[Collection("Yalıtılmış SQL kabul")]
public sealed class PersonelDevirKapanisTests
{
    private sealed class AuditFailure : SaveChangesInterceptor
    {
        internal bool Enabled;
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,InterceptionResult<int> result,CancellationToken ct=default)
        { if(Enabled && data.Context!.ChangeTracker.Entries<DegisiklikGecmisi>().Any(e=>e.State==EntityState.Added && e.Entity.Islem=="PersonelGorevDevri"))throw new InvalidOperationException("Sentetik audit hatası");return ValueTask.FromResult(result); }
    }
    [SqlServerFact]
    public async Task BasarisizDevirGeriAlinirBasariliDevirEskiRolVeOturumuKapatir()
    {
        await using var connection=new Microsoft.Data.SqlClient.SqlConnection(YalitilmisSqlKabul.Baglanti);
        await connection.OpenAsync();
        await using var tx=(Microsoft.Data.SqlClient.SqlTransaction)await connection.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var fail=new AuditFailure();var services=new ServiceCollection();services.AddLogging();
        services.AddScoped(_=>{var d=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).AddInterceptors(fail).Options);d.Database.UseTransaction(tx);return d;});
        services.AddIdentityCore<UygulamaKullanicisi>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();
        services.AddScoped<HesapErisimi>();services.AddSingleton(TimeProvider.System);services.AddScoped<PersonelGorevAtamaServisi>();
        await using var provider=services.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();var users=scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();var roles=scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach(var role in new[]{UygulamaRolleri.Koordinator,UygulamaRolleri.BolumBaskani}) Assert.True((await roles.CreateAsync(new(){Id=Guid.NewGuid(),Name=role})).Succeeded);
        async Task<UygulamaKullanicisi> User(string name,bool active,string? role)
        {
            var u=new UygulamaKullanicisi{Id=Guid.NewGuid(),UserName="sentetik.devir."+name+Guid.NewGuid().ToString("N"),Ad="Sentetik",Soyad=name,Email=name+Guid.NewGuid().ToString("N")+"@example.invalid",EmailConfirmed=true,AktifMi=active};
            Assert.True((await users.CreateAsync(u,Guid.NewGuid().ToString("N")+"aA1!")).Succeeded);
            if(role is not null) Assert.True((await users.AddToRoleAsync(u,role)).Succeeded);return u;
        }
        var actor=await User("koordinator",true,UygulamaRolleri.Koordinator);var old=await User("eski",true,UygulamaRolleri.BolumBaskani);var target=await User("yeni",false,null);
        var stamp=old.SecurityStamp;
        Assert.True((await users.SetAuthenticationTokenAsync(target,"CapYandal","PersonelHazirlananGorev",UygulamaRolleri.BolumBaskani)).Succeeded);
        var service=scope.ServiceProvider.GetRequiredService<PersonelGorevAtamaServisi>();
        fail.Enabled=true;Assert.Equal(PersonelGorevAtamaSonucu.Basarisiz,await service.IlkGoreviAtaAsync(actor.Id,new(){KullaniciId=target.Id,Rol=UygulamaRolleri.BolumBaskani}));
        db.ChangeTracker.Clear();old=(await users.FindByIdAsync(old.Id.ToString()))!;target=(await users.FindByIdAsync(target.Id.ToString()))!;
        Assert.True(old.AktifMi);Assert.True(await users.IsInRoleAsync(old,UygulamaRolleri.BolumBaskani));Assert.False(target.AktifMi);Assert.Empty(await users.GetRolesAsync(target));
        fail.Enabled=false;Assert.Equal(PersonelGorevAtamaSonucu.Basarili,await service.IlkGoreviAtaAsync(actor.Id,new(){KullaniciId=target.Id,Rol=UygulamaRolleri.BolumBaskani}));
        db.ChangeTracker.Clear();old=(await users.FindByIdAsync(old.Id.ToString()))!;target=(await users.FindByIdAsync(target.Id.ToString()))!;
        Assert.False(old.AktifMi);Assert.Empty(await users.GetRolesAsync(old));Assert.NotEqual(stamp,old.SecurityStamp);Assert.True(target.AktifMi);Assert.True(await users.IsInRoleAsync(target,UygulamaRolleri.BolumBaskani));
        var next=await User("koordinatorYeni",false,null);Assert.True((await users.SetAuthenticationTokenAsync(next,"CapYandal","PersonelHazirlananGorev",UygulamaRolleri.Koordinator)).Succeeded);
        Assert.Equal(PersonelGorevAtamaSonucu.Basarili,await service.IlkGoreviAtaAsync(actor.Id,new(){KullaniciId=next.Id,Rol=UygulamaRolleri.Koordinator}));
        db.ChangeTracker.Clear();actor=(await users.FindByIdAsync(actor.Id.ToString()))!;Assert.False(actor.AktifMi);Assert.Empty(await users.GetRolesAsync(actor));
        Assert.Equal(PersonelGorevAtamaSonucu.IzinYok,await service.IlkGoreviAtaAsync(actor.Id,new(){KullaniciId=old.Id,Rol=UygulamaRolleri.BolumBaskani}));
        Assert.Equal(2,await db.DegisiklikGecmisi.CountAsync(a=>a.Islem=="PersonelGorevDevri"));
    }
}
