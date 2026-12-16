using System.Net;
using System.Text.Json;
using CapYandal.Web.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    // İsteğe bağlı gerçek tarayıcı kabulü; yalnız geçici GUID DB ve loopback HTTPS hostu yaşatılır.
    private static async Task EkranKabulAsync(WebApplicationFactory<Program> source, string password, string studentPassword, Guid program, Guid student)
    {
        if (Environment.GetEnvironmentVariable("CAPYANDAL_EKRAN_KABUL") != "1") return;
        var root = Environment.GetEnvironmentVariable("CAPYANDAL_EKRAN_KLASORU") ?? throw new InvalidOperationException("Kabul klasörü eksik.");
        var allowed = Path.Combine(Path.GetTempPath(), "CapYandal_Ekran_");
        root = Path.GetFullPath(root);
        Assert.StartsWith(allowed, root, StringComparison.OrdinalIgnoreCase);
        Assert.False(Directory.Exists(root)); Directory.CreateDirectory(root);
        var ready = Path.Combine(root, "hazir.json"); var done = Path.Combine(root, "tamam.txt");
        await using var web = source.WithWebHostBuilder(_ => { });
        web.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint => endpoint.UseHttps()));
        try
        {
            web.StartServer();
            using var scope = web.Services.CreateScope();
            Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database);
            var addresses = web.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
            var address = Assert.Single(addresses.Addresses); Assert.StartsWith("https://127.0.0.1:", address);
            // Yalnız bu sentetik fikstürün parolaları; gerçek kullanıcı veya kalıcı oturum dosyası yok.
            await File.WriteAllTextAsync(ready, JsonSerializer.Serialize(new { address, password, studentPassword, program, student }));
            var until = DateTimeOffset.UtcNow.AddMinutes(12);
            while (!File.Exists(done) && DateTimeOffset.UtcNow < until) await Task.Delay(500);
            Assert.True(File.Exists(done), "Gerçek tarayıcı kabulü süre içinde tamamlanmadı.");
            Assert.Equal("basarili", (await File.ReadAllTextAsync(done)).Trim());
        }
        finally
        {
            if (File.Exists(ready)) File.Delete(ready);
            if (File.Exists(done)) File.Delete(done);
            Assert.Empty(Directory.GetFileSystemEntries(root)); Directory.Delete(root);
        }
    }
}
