using System.Security.Cryptography;
using System.Text.Json;
using CapYandal.Web.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    private static async Task ButunPostKorumaDenetimi(IServiceProvider services, HttpClient[] clients)
    {
        async Task<int> Count() { using var scope = services.CreateScope(); return await scope.ServiceProvider.GetRequiredService<AppDbContext>().DegisiklikGecmisi.CountAsync(); }
        var before = await Count();
        foreach (var endpoint in MutasyonEnvanteriTests.Kapsam.Keys)
        {
            if (endpoint == "BelgeTaramaController.Sonuc")
            {
                foreach (var client in clients)
                {
                    using var json = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
                    using var rejected = await client.PostAsync("/api/ic-tarama/sonuc", json);
                    Assert.Equal(System.Net.HttpStatusCode.NotFound, rejected.StatusCode);
                }
                continue;
            }
            var path = "/" + endpoint.Replace("Controller.", "/", StringComparison.Ordinal);
            foreach (var client in clients)
            {
                using var response = await client.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string,string>()));
                // Önceki isteklerle paylaşılan sınır dolduğunda işlem CSRF denetiminden önce reddedilir.
                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
                    continue;
                }
                Assert.True(response.StatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.Redirect,
                    $"{endpoint} CSRF/rol reddi yerine {(int)response.StatusCode} döndü.");
            }
        }
        Assert.Equal(before, await Count());
    }
    private static async Task GeriAlmaKontrolu(IServiceProvider services, IkinciSatirHatasi failure, string operation, Func<Task> action)
    {
        async Task<string> Ozet()
        {
            using var scope = services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", db.Database.GetDbConnection().Database);
            var value = new
            {
                Listeler = await db.DersSecimleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                ListeSurumleri = await db.DersListeSurumleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Kalemler = await db.DersSecimKalemleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Denemeler = await db.DersDenemeleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Notlar = await db.DersDenemeSurumleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Programlar = await db.OgrenciProgramlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                OzelNotlar = await db.ProgramTakipNotlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Belgeler = await db.Belgeler.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Seriler = await db.KisiselBelgeSerileri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Istekler = await db.EkBelgeIstekleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                GenelBelgeler = await db.GenelBelgeTanimlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Evrak = await db.EvrakGonderimleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Fotograf = await db.KullaniciFotograflari.AsNoTracking().OrderBy(x => x.KullaniciId).ToArrayAsync(),
                Mesajlar = await db.SohbetMesajlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                MesajEkleri = await db.SohbetMesajEkleri.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Sablonlar = await db.DersSablonlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Dersler = await db.Dersler.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                SablonDersleri = await db.SablonDersleri.AsNoTracking().OrderBy(x => x.SablonId).ThenBy(x => x.DersId).ToArrayAsync(),
                AcilanDersler = await db.SablonDonemDersleri.AsNoTracking().OrderBy(x => x.SablonId).ThenBy(x => x.DonemId).ThenBy(x => x.DersId).ToArrayAsync(),
                GanoKayitlari = await db.GanoKontrolKayitlari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                GanoSonuclari = await db.GanoKontrolSonuclari.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Audit = await db.DegisiklikGecmisi.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(),
                Hesap = await db.Users.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.AktifMi, x.EmailConfirmed,
                    x.KisiselEposta, x.BekleyenKisiselEposta, x.ParolaDegisikligiZorunlu }).ToArrayAsync()
            };
            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
        }
        var before = await Ozet(); failure.EkAuditIslemi = operation;
        try { await action(); }
        finally { failure.EkAuditIslemi = null; }
        Assert.Equal(before, await Ozet());
    }
}
