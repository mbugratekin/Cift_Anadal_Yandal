using System.Net;
using System.Text.RegularExpressions;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Http;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    private static async Task GenelBelgeDenetimi(IServiceProvider services, IkinciSatirHatasi failure,
        HttpClient coord, HttpClient pupil, Guid actor, string vault, HashSet<string> uploaded)
    {
        async Task<HttpResponseMessage> Gonder(Guid? id = null, byte[]? version = null, bool csrf = true)
        {
            using var page = await coord.GetAsync("/Panel/Dokumanlar"); Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            var token = Regex.Match(await page.Content.ReadAsStringAsync(), "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
            using var form = new MultipartFormDataContent();
            if (csrf) form.Add(new StringContent(WebUtility.HtmlDecode(token.Groups[1].Value)), "__RequestVerificationToken");
            form.Add(new StringContent("Ders kayıt rehberi"), "tur");
            if (id.HasValue) { form.Add(new StringContent(id.Value.ToString()), "genelBelgeId"); form.Add(new StringContent(Convert.ToBase64String(version!)), "surum"); }
            var bytes = new ByteArrayContent(BelgeDenetimTestVerisi.Pdf("sentetik genel rehber")); bytes.Headers.ContentType = new("application/pdf"); form.Add(bytes, "file", "rehber.pdf");
            var response = await coord.PostAsync("/GenelBelgeYukleme/Yukle", form);
            using var scope = services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var key in await db.Belgeler.Where(x => x.Kapsam == BelgeKapsami.Genel && x.DepolamaAnahtari != null).Select(x => x.DepolamaAnahtari!).ToListAsync())
            { Assert.Matches(@"\A[a-f0-9]{32}\.pdf\z", key); uploaded.Add(Path.Combine(vault, key)); }
            return response;
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(csrf: false)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await pupil.PostAsync("/GenelBelgeYukleme/Yukle", new StringContent(""))).StatusCode);
        var files = Directory.GetFiles(vault).Order().ToArray();
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var caller = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            using var stream = new MemoryStream(BelgeDenetimTestVerisi.Pdf("dis islem"));
            var result = await scope.ServiceProvider.GetRequiredService<GenelBelgeKayitServisi>().KaydetAsync(actor, null, "Ders kayıt rehberi", null, new FormFile(stream, 0, stream.Length, "file", "rehber.pdf"));
            Assert.Equal(GenelBelgeKayitKodu.Basarisiz, result.Kod); await caller.CommitAsync();
            await using var secondCaller = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var personal = await scope.ServiceProvider.GetRequiredService<EvrakKayitServisi>().GonderAsync(actor, Guid.NewGuid(), Guid.NewGuid(), null, new FormFile(stream, 0, stream.Length, "file", "rehber.pdf"));
            Assert.Equal(EvrakKayitKodu.Basarisiz, personal.Kod); await secondCaller.CommitAsync();
        }
        Assert.Equal(files, Directory.GetFiles(vault).Order().ToArray());
        await GeriAlmaKontrolu(services, failure, "GenelBelgeSurumYuklendi", async () => Assert.Equal(HttpStatusCode.Redirect, (await Gonder()).StatusCode));
        Assert.Equal(files, Directory.GetFiles(vault).Order().ToArray());
        Assert.Equal(HttpStatusCode.Redirect, (await Gonder()).StatusCode);
        Guid definitionId; byte[] version;
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var definition = await db.GenelBelgeTanimlari.AsNoTracking().SingleAsync(x => x.Tur == "Ders kayıt rehberi");
            definitionId = definition.Id; version = definition.RowVersion;
            var audit = await db.DegisiklikGecmisi.SingleAsync(x => x.VarlikAnahtari == definitionId.ToString() && x.Islem == "GenelBelgeSurumYuklendi");
            Assert.Equal(actor, audit.YapanKullaniciId); Assert.Contains("SurumNo", audit.OncekiDeger!); Assert.Contains("BelgeId", audit.YeniDeger!);
        }
        files = Directory.GetFiles(vault).Order().ToArray();
        await GeriAlmaKontrolu(services, failure, "GenelBelgeSurumYuklendi", async () => Assert.Equal(HttpStatusCode.Redirect, (await Gonder(definitionId, version)).StatusCode));
        Assert.Equal(files, Directory.GetFiles(vault).Order().ToArray());
        Assert.Equal(HttpStatusCode.Redirect, (await Gonder(definitionId, version)).StatusCode);
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(new int?[] { 1, 2 }, await db.Belgeler.Where(x => x.GenelBelgeId == definitionId).OrderBy(x => x.SurumNo).Select(x => x.SurumNo).ToArrayAsync());
        }
        using var historical = await pupil.GetAsync($"/genel-belgeler/{definitionId}/indir?surumNo=1");
        Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        using var preview = await pupil.GetAsync($"/genel-belgeler/{definitionId}/indir?onizle=true&surumNo=2");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("sandbox; default-src 'none'", Assert.Single(preview.Headers.GetValues("Content-Security-Policy")));
        using var invalidVersion = await pupil.GetAsync($"/genel-belgeler/{definitionId}/indir?surumNo=999");
        Assert.Equal(HttpStatusCode.NotFound, invalidVersion.StatusCode);
        using var invalidNumber = await pupil.GetAsync($"/genel-belgeler/{definitionId}/indir?surumNo=0");
        Assert.Equal(HttpStatusCode.NotFound, invalidNumber.StatusCode);
    }
}
