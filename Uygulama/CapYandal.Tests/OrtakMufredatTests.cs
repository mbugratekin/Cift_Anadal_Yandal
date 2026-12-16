using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Dersler;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed class OrtakMufredatTests
{
    [SqlServerFact]
    public async Task OrtakSurumUcBosListeOlustururPasiflestirmeKimlikleriKorur()
    {
        var name = "CapYandal_Kabul_" + Guid.NewGuid().ToString("N");
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
        string Cs(string database) => new SqlConnectionStringBuilder { DataSource = "lpc:localhost", InitialCatalog = database, IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10 }.ConnectionString;
        var created = false; string? backup = null;
        await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync();
        async Task Execute(string sql) { await using var cmd = admin.CreateCommand(); cmd.CommandTimeout = 90; cmd.CommandText = sql; if (backup is not null) cmd.Parameters.AddWithValue("@backup", backup); await cmd.ExecuteNonQueryAsync(); }
        try
        {
            await Execute($"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{name}];"); created = true;
            await using (var cmd = admin.CreateCommand()) { cmd.CommandText = "SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))"; backup = Path.Combine(Assert.IsType<string>(await cmd.ExecuteScalarAsync()), name + "_Bos.bak"); }
            await Execute($"BACKUP DATABASE [{name}] TO DISK=@backup WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM;");
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(Cs(name)));
            services.AddIdentityCore<UygulamaKullanicisi>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<AppDbContext>();
            services.AddScoped<HesapErisimi>(); services.AddSingleton(TimeProvider.System);
            services.AddScoped<MufredatYonetimiServisi>();
            await using var provider = services.BuildServiceProvider();
            await using var scope = provider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.GetService<IMigrator>().MigrateAsync("20261020171451_DersBazindaDuzeltmeTalebi");
            var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani })
                Assert.True((await roles.CreateAsync(new() { Id = Guid.NewGuid(), Name = role })).Succeeded);
            var actor = new UygulamaKullanicisi { Id = Guid.NewGuid(), UserName = "sentetik.ortak", Ad = "Sentetik", Soyad = "Koordinatör", Email = "ortak@example.invalid", EmailConfirmed = true, AktifMi = true };
            Assert.True((await users.CreateAsync(actor)).Succeeded);
            Assert.True((await users.AddToRoleAsync(actor, UygulamaRolleri.Koordinator)).Succeeded);
            var oldIds = new List<Guid>();
            foreach (var source in new[] { "Elektrik-Elektronik Mühendisliği", "Makine Mühendisliği", (string?)null })
            foreach (var old in source is null ? new[] { false } : new[] { false, true })
            {
                var id = Guid.NewGuid(); oldIds.Add(id);
                var title = source is null ? "Bilgisayar Mühendisliği Yan Dal Müfredatı" : old ? "Eski Müfredat (2023 öncesi)" : "Yeni Müfredat (2023 ve sonrası)";
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO DersSablonlari(Id,Tur,HedefBolum,KaynakAnaDal,Ad,MufredatNo,MufredatAdi,EtkinMi,OlusturanKullaniciId,OlusturulmaAni) VALUES ({id},{(source is null ? 2 : 1)},N'Bilgisayar Mühendisliği',{source},N'Sentetik liste',{(old ? 2 : 1)},{title},1,{actor.Id},{DateTimeOffset.UtcNow})");
            }
            await db.Database.MigrateAsync(); db.ChangeTracker.Clear();
            Assert.Equal(2, await db.Mufredatlar.CountAsync());
            Assert.Equal(6, await db.DersSablonlari.CountAsync());
            Assert.Equal(5, await db.DersSablonlari.CountAsync(t => oldIds.Contains(t.Id) && t.MufredatId != null));
            var service = scope.ServiceProvider.GetRequiredService<MufredatYonetimiServisi>();
            Assert.Equal(SablonKayitSonucu.Basarili, await service.EkleAsync(actor.Id, new() { Ad = "Sentetik ortak sürüm", BaslangicYili = 2027 }, default));
            var version = await db.Mufredatlar.SingleAsync(v => v.Ad == "Sentetik ortak sürüm");
            var lists = await db.DersSablonlari.Where(t => t.MufredatId == version.Id).ToListAsync();
            Assert.Equal(3, lists.Count); Assert.Equal(2, lists.Count(t => t.Tur == OgrenciProgramTuru.Cap));
            Assert.Single(lists, t => t.Tur == OgrenciProgramTuru.YanDal);
            Assert.False(await db.SablonDersleri.AnyAsync());
            var ids = lists.Select(t => t.Id).Order().ToArray();
            Assert.Equal(SablonKayitSonucu.Cakisma, await service.EkleAsync(actor.Id, new() { Ad = "Başka ad", BaslangicYili = 2027 }, default));
            var current = Convert.ToBase64String(version.RowVersion);
            Assert.Equal(SablonKayitSonucu.Cakisma, await service.DurumAsync(actor.Id, new() { Id = version.Id, Surum = "AAAAAAAAAAA=", EtkinMi = false }, default));
            Assert.Equal(SablonKayitSonucu.Basarili, await service.DurumAsync(actor.Id, new() { Id = version.Id, Surum = current, EtkinMi = false }, default));
            db.ChangeTracker.Clear();
            Assert.False((await db.Mufredatlar.SingleAsync(v => v.Id == version.Id)).EtkinMi);
            Assert.Equal(ids, (await db.DersSablonlari.Where(t => t.MufredatId == version.Id).Select(t => t.Id).ToArrayAsync()).Order().ToArray());
            Assert.True(await db.DersSablonlari.AllAsync(t => t.EtkinMi));
            actor = (await users.FindByIdAsync(actor.Id.ToString()))!;
            Assert.True((await users.RemoveFromRoleAsync(actor, UygulamaRolleri.Koordinator)).Succeeded);
            Assert.True((await users.AddToRoleAsync(actor, UygulamaRolleri.BolumBaskani)).Succeeded);
            Assert.Equal(SablonKayitSonucu.IzinYok, await service.EkleAsync(actor.Id, new() { Ad = "Yetkisiz sürüm", BaslangicYili = 2024 }, default));
        }
        finally
        {
            if (created)
            {
                try { if (backup is not null && File.Exists(backup)) await Execute($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [{name}] FROM DISK=@backup WITH REPLACE,CHECKSUM; ALTER DATABASE [{name}] SET MULTI_USER;"); }
                finally { await Execute($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}];"); if (backup is not null && File.Exists(backup)) File.Delete(backup); }
            }
        }
    }
}
