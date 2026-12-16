using System.Data;
using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProgramKararSqlHttpTests
{
    // Ayrı kabul veritabanı — mevcut geliştirme DB'sine dokunulmaz; sentetik kayıtlar rollback edilir.
    [SqlServerFact]
    public async Task ManuelKarar_YetkiCsrfSurumOturumVeAuditKorunur()
    {
        var name = "CapYandal_Kabul_" + Guid.NewGuid().ToString("N");
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
        string Cs(string database) => new SqlConnectionStringBuilder { DataSource = "lpc:localhost", InitialCatalog = database,
            IntegratedSecurity = true, Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10 }.ConnectionString;
        var target = Cs(name);
        await using var admin = new SqlConnection(Cs("master"));
        await admin.OpenAsync();
        var created = false;
        Guid programId = Guid.NewGuid(), coordinatorId = Guid.NewGuid();
        try
        {
            await using (var create = admin.CreateCommand())
            {
                create.CommandText = $"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Kabul hedefi mevcut',1; CREATE DATABASE [{name}];";
                await create.ExecuteNonQueryAsync(); created = true;
            }
            // Boş hedefin CHECKSUM yedeği doğrulanmadan yeni şema kurulmaz.
            await using (var backup = admin.CreateCommand())
            {
                backup.CommandTimeout = 60;
                backup.CommandText = $"DECLARE @dir nvarchar(4000)=CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath')); IF @dir IS NULL THROW 51000,N'Yedek dizini bilinmiyor',1; DECLARE @file nvarchar(4000)=@dir+CASE WHEN RIGHT(@dir,1) IN (N'\\',N'/') THEN N'' ELSE N'\\' END+N'{name}_Bos.bak'; BACKUP DATABASE [{name}] TO DISK=@file WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM;";
                await backup.ExecuteNonQueryAsync();
            }
            await using (var schema = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(target).Options))
            {
                await schema.Database.MigrateAsync();
                Assert.False(schema.Database.HasPendingModelChanges());
            }
            await using (var connection = new SqlConnection(target))
            {
                await connection.OpenAsync(); Assert.Equal(name, connection.Database);
                await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
                await using (var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                {
                    builder.UseSetting("ConnectionStrings:CapYandal", target);
                    builder.UseEnvironment("Development");
                    builder.ConfigureLogging(log => log.ClearProviders());
                    builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    { ["ConnectionStrings:CapYandal"] = target, ["EpostaGonderimi:Etkin"] = "false" }));
                    builder.ConfigureTestServices(services =>
                    {
                        services.RemoveAll<AppDbContext>();
                        foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService) &&
                            d.ImplementationType?.Namespace?.StartsWith("CapYandal.Web", StringComparison.Ordinal) == true).ToArray()) services.Remove(descriptor);
                        services.AddScoped(_ =>
                        {
                            var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
                            context.Database.UseTransaction(tx); return context;
                        });
                    });
                }))
                {
                    var password = Guid.NewGuid().ToString("N") + "aA1!";
                    var studentId = Guid.NewGuid(); var headId = Guid.NewGuid();
                    using (var scope = factory.Services.CreateScope())
                    {
                        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                        var users = scope.ServiceProvider.GetRequiredService<UserManager<UygulamaKullanicisi>>();
                        foreach (var role in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.Ogrenci, UygulamaRolleri.BolumBaskani }) Assert.True((await roles.CreateAsync(new(role))).Succeeded);
                        foreach (var (id, role, userName) in new[] { (coordinatorId, UygulamaRolleri.Koordinator, "sentetik.karar"), (studentId, UygulamaRolleri.Ogrenci, "000000010"), (headId, UygulamaRolleri.BolumBaskani, "sentetik.baskan") })
                        {
                            var user = new UygulamaKullanicisi { Id = id, UserName = userName, OgrenciNo = role == UygulamaRolleri.Ogrenci ? userName : null,
                                Ad = "Sentetik", Soyad = "Kabul", Email = id + "@test.invalid", EmailConfirmed = true, AktifMi = true };
                            Assert.True((await users.CreateAsync(user, password)).Succeeded); Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
                        }
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        db.OgrenciProgramlari.Add(new() { Id = programId, OgrenciId = studentId, Tur = OgrenciProgramTuru.Cap,
                            HedefBolum = "Bilgisayar Mühendisliği", KaynakAnaDal = "Sentetik ana dal", BaslangicTarihi = new(2026, 10, 1),
                            KabulAkademikYilBaslangici = 2026, KabulYariyili = AkademikYariyil.Guz });
                        db.SohbetMesajlari.Add(new() { Id = Guid.NewGuid(), OgrenciId = studentId, GonderenKullaniciId = coordinatorId,
                            Metin = "Kalıcı sentetik yazışma", GonderimAni = DateTimeOffset.UtcNow });
                        await db.SaveChangesAsync();
                    }
                    HttpClient Client() => factory.CreateClient(new() { BaseAddress = new("https://localhost"), AllowAutoRedirect = false, HandleCookies = true });
                    using var coord = Client(); using var student = Client(); using var head = Client();
                    async Task<HttpResponseMessage> Post(HttpClient client, string path, Dictionary<string, string> fields, string get)
                    {
                        var html = await (await client.GetAsync(get)).Content.ReadAsStringAsync();
                        var token = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
                        Assert.True(token.Success); fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
                        return await client.PostAsync(path, new FormUrlEncodedContent(fields));
                    }
                    foreach (var (client, userName) in new[] { (coord, "sentetik.karar"), (student, "000000010"), (head, "sentetik.baskan") })
                        Assert.Equal(HttpStatusCode.Redirect, (await Post(client, "/Hesap/Giris", new() { ["KullaniciAdi"] = userName, ["Parola"] = password }, "/Hesap/Giris")).StatusCode);
                    string version;
                    using (var scope = factory.Services.CreateScope()) version = Convert.ToBase64String((await scope.ServiceProvider.GetRequiredService<AppDbContext>().OgrenciProgramlari.AsNoTracking().SingleAsync(p => p.Id == programId)).RowVersion);
                    Dictionary<string, string> Fields() => new() { ["ProgramId"] = programId.ToString(), ["Karar"] = "1", ["Gerekce"] = "Sentetik <script>karar</script>", ["Surum"] = version };
                    var path = "/ProgramKarar/Kaydet"; var detail = "/Panel/OgrenciAyrintisi/" + programId;
                    foreach (var client in new[] { head, student }) Assert.Equal(HttpStatusCode.Redirect, (await client.PostAsync(path, new FormUrlEncodedContent(Fields()))).StatusCode);
                    Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync(path, new FormUrlEncodedContent(Fields()))).StatusCode);
                    Assert.Contains((await Post(coord, "/Sohbet/Sil", new(), detail)).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
                    Assert.Contains((await Post(coord, "/Evrak/Sil", new(), detail)).StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
                    var blank = Fields(); blank["Gerekce"] = " "; Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, path, blank, detail)).StatusCode);
                    var wrong = Fields(); wrong["Karar"] = "2"; Assert.Equal(HttpStatusCode.BadRequest, (await Post(coord, path, wrong, detail)).StatusCode);
                    var warning = await Post(coord, path, Fields(), detail);
                    Assert.Equal(HttpStatusCode.Conflict, warning.StatusCode);
                    Assert.Contains("tekrarGonder", await warning.Content.ReadAsStringAsync());
                    var confirmed = Fields(); confirmed["UyariSonrasiTekrar"] = "true";
                    Assert.Equal(HttpStatusCode.OK, (await Post(coord, path, confirmed, detail)).StatusCode);
                    Assert.Equal(HttpStatusCode.Conflict, (await Post(coord, path, Fields(), detail)).StatusCode);
                    Assert.Contains("/Hesap/Giris", (await student.GetAsync("/Panel/Ogrenci")).Headers.Location!.ToString());
                    var savedHtml = await (await head.GetAsync(detail)).Content.ReadAsStringAsync();
                    Assert.Contains("Mezuniyet", savedHtml); Assert.Contains("&lt;script&gt;karar&lt;/script&gt;", savedHtml);
                    Assert.DoesNotContain("/ProgramKarar/Kaydet", savedHtml);
                    using (var scope = factory.Services.CreateScope())
                    {
                        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                        var p = await db.OgrenciProgramlari.AsNoTracking().SingleAsync(p => p.Id == programId);
                        Assert.False(p.AktifMi); Assert.Equal(ProgramKararTuru.Mezuniyet, p.SonKarar);
                        Assert.Equal(coordinatorId, p.KararVerenKullaniciId); Assert.Equal(2026, p.KabulAkademikYilBaslangici);
                        var audit = Assert.Single(await db.DegisiklikGecmisi.AsNoTracking().Where(a => a.VarlikAnahtari == programId.ToString()).ToListAsync());
                        Assert.Contains("\"AktifMi\":true", audit.OncekiDeger); Assert.Contains("\"AktifMi\":false", audit.YeniDeger);
                        Assert.Equal(coordinatorId, audit.YapanKullaniciId);
                        var message = Assert.Single(await db.SohbetMesajlari.AsNoTracking().ToListAsync());
                        Assert.Equal("Kalıcı sentetik yazışma", message.Metin); Assert.Null(message.KaldirmaAni);
                        var denied = await scope.ServiceProvider.GetRequiredService<ProgramKararServisi>().KaydetAsync(headId,
                            new() { ProgramId = programId, Karar = ProgramKararTuru.KayitKapatma, Gerekce = "Yetkisiz", Surum = p.RowVersion });
                        Assert.Equal(ProgramKararSonucu.IzinYok, denied);
                    }
                }
                await tx.RollbackAsync();
                await using var absent = connection.CreateCommand();
                absent.CommandText = "SELECT (SELECT COUNT(*) FROM Kullanicilar), (SELECT COUNT(*) FROM OgrenciProgramlari), (SELECT COUNT(*) FROM DegisiklikGecmisi), (SELECT COUNT(*) FROM SohbetMesajlari)";
                await using var reader = await absent.ExecuteReaderAsync(); Assert.True(await reader.ReadAsync());
                for (var i = 0; i < 4; i++) Assert.Equal(0, reader.GetInt32(i));
            }
            // Trigger reddi ayrı işlemde sınanır; başarısız audit yazısı tüm denemeyle geri alınır.
            await using (var probe = new SqlConnection(target))
            {
                await probe.OpenAsync();
                foreach (var action in new[] { "UPDATE [DegisiklikGecmisi] SET [Islem]=N'degisti'", "DELETE FROM [DegisiklikGecmisi]" })
                {
                    await using var tx = (SqlTransaction)await probe.BeginTransactionAsync();
                    await using var seed = probe.CreateCommand(); seed.Transaction = tx;
                    seed.CommandText = "INSERT INTO Kullanicilar(Id,Ad,Soyad,AktifMi,KisiselEpostaOnayliMi,ParolaDegisikligiZorunlu,KurumsalEpostaOnayliMi,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount) VALUES(@actor,N'Sentetik',N'Denetim',1,0,0,0,0,0,0,0); INSERT INTO DegisiklikGecmisi(Id,VarlikTuru,VarlikAnahtari,Islem,YapanKullaniciId,IslemAni) VALUES(NEWID(),N'Probe',N'probe',N'eski',@actor,SYSDATETIMEOFFSET());";
                    seed.Parameters.AddWithValue("@actor", Guid.NewGuid()); await seed.ExecuteNonQueryAsync();
                    await using var mutation = probe.CreateCommand(); mutation.Transaction = tx; mutation.CommandText = action;
                    var error = await Assert.ThrowsAsync<SqlException>(() => mutation.ExecuteNonQueryAsync()); Assert.Equal(51001, error.Number);
                    await tx.RollbackAsync();
                }
                await using var check = probe.CreateCommand(); check.CommandText = "SELECT COUNT(*) FROM DegisiklikGecmisi";
                Assert.Equal(0, (int)(await check.ExecuteScalarAsync())!);
            }
        }
        finally
        {
            if (created)
            {
                Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
                await using var drop = admin.CreateCommand();
                drop.CommandText = $"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END";
                await drop.ExecuteNonQueryAsync();
            }
            await using var gone = admin.CreateCommand(); gone.CommandText = "SELECT DB_ID(@name)"; gone.Parameters.AddWithValue("@name", name);
            Assert.True(await gone.ExecuteScalarAsync() is null or DBNull);
        }
    }
}
