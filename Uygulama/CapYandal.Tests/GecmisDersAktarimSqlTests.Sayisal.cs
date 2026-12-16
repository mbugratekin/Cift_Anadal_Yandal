using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Gano;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    private static async Task SayisalKurallarKabul(IServiceProvider services, IkinciSatirHatasi failure, Guid actor, Guid student,
        Guid program, Guid period, HttpClient coord, HttpClient pupil, HttpClient head,
        Func<HttpClient, string, Dictionary<string, string>, string, Task<HttpResponseMessage>> post, string source)
    {
        async Task<T> Oku<T>(Func<AppDbContext, Task<T>> query) { using var scope = services.CreateScope(); return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>()); }
        async Task<AkademikKosulKaydetSonucu> Save(Guid who, AkademikKosulGirdisi input)
        { using var scope = services.CreateScope(); return await scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>().KaydetAsync(who, input); }
        AkademikKosulOkuma old;
        using (var scope = services.CreateScope()) old = await scope.ServiceProvider.GetRequiredService<AkademikKosulServisi>().OkuAsync(actor, OgrenciProgramTuru.YanDal);
        var numeric = new SayisalKuralGirdisi[] { new(SayisalOlcut.TamamlananDers, null, 999, null, "Sentetik ders hedefi"),
            new(SayisalOlcut.TamamlananKredi, null, 0, null, "Sentetik kredi hedefi"), new(SayisalOlcut.TamamlananAkts, null, 0, null, "Sentetik AKTS hedefi"),
            new(SayisalOlcut.KabuldenSonraGecenDonem, null, null, 0, "Sentetik takvim süresi"), new(SayisalOlcut.BasvuruYariyili, null, 3, 5, "Sentetik başvuru aralığı") };
        var command = new AkademikKosulGirdisi(OgrenciProgramTuru.YanDal, old.SurumId, old.Kurallar) { SayisalKurallar = numeric };
        Assert.Equal(AkademikKosulDurumu.IzinYok, (await Save(student, command)).Durum);
        Assert.Equal(AkademikKosulDurumu.Gecersiz, (await Save(actor, command with { SayisalKurallar = [numeric[0], numeric[0]] })).Durum);
        failure.KuralAuditHatasi = true;
        try { Assert.Equal(AkademikKosulDurumu.Basarisiz, (await Save(actor, command)).Durum); }
        finally { failure.KuralAuditHatasi = false; }
        Assert.Equal(old.SurumId, await Oku(db => db.AkademikKosulSurumleri.Where(x => x.ProgramTuru == OgrenciProgramTuru.YanDal).OrderByDescending(x => x.SurumNo).Select(x => (Guid?)x.Id).FirstOrDefaultAsync()));
        using var screen = await coord.GetAsync("/Panel/AkademikKosullar"); Assert.Equal(HttpStatusCode.OK, screen.StatusCode);
        var html = await screen.Content.ReadAsStringAsync(); Assert.Contains("academic-numeric-body", html);
        var token = Regex.Match(html, "<input[^>]*name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\""); Assert.True(token.Success);
        async Task<HttpResponseMessage> SaveHttp(bool csrf)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/AkademikKosul/Kaydet") { Content = new StringContent(JsonSerializer.Serialize(command, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json") };
            if (csrf) request.Headers.Add("RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value));
            return await coord.SendAsync(request);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await SaveHttp(false)).StatusCode);
        using var saveResponse = await SaveHttp(true); Assert.Equal(HttpStatusCode.OK, saveResponse.StatusCode);
        using var saveJson = JsonDocument.Parse(await saveResponse.Content.ReadAsStringAsync());
        var saved = new AkademikKosulKaydetSonucu(AkademikKosulDurumu.Basarili, saveJson.RootElement.GetProperty("surumId").GetGuid());
        Assert.Equal(AkademikKosulDurumu.Cakisma, (await Save(actor, command)).Durum);
        var fields = new Dictionary<string, string> { ["programId"] = program.ToString(), ["donemId"] = period.ToString() };
        Assert.Equal(HttpStatusCode.Conflict, (await post(coord, "/SayisalKosul/Kontrol", fields, source)).StatusCode);
        var past = await Oku(db => db.Donemler.Where(x => x.AkademikYilBaslangici == 2024 && x.Yariyil == AkademikYariyil.Guz).Select(x => x.Id).SingleAsync());
        fields["donemId"] = past.ToString(); Assert.Equal(HttpStatusCode.Conflict, (await post(coord, "/SayisalKosul/Kontrol", fields, source)).StatusCode);
        period = await Oku(db => db.Donemler.Where(x => x.IslemDonemiMi).Select(x => x.Id).SingleAsync()); fields["donemId"] = period.ToString();
        // Yalnız GUID kabul DB'sindeki fikstüre kesin kabul dönemi verilir; başlangıç tarihinden türetilmez.
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", db.Database.GetDbConnection().Database);
            var fixture = await db.OgrenciProgramlari.SingleAsync(x => x.Id == program);
            fixture.KabulAkademikYilBaslangici = 2024; fixture.KabulYariyili = AkademikYariyil.Guz;
            await db.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await coord.PostAsync("/SayisalKosul/Kontrol", new FormUrlEncodedContent(fields.Where(x => x.Key != "__RequestVerificationToken")))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await post(pupil, "/SayisalKosul/Kontrol", fields, "/Panel/Ogrenci")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await post(head, "/SayisalKosul/Kontrol", fields, source)).StatusCode);
        failure.EkAuditIslemi = "SayisalKosulKontrolu";
        try { Assert.Equal(HttpStatusCode.ServiceUnavailable, (await post(coord, "/SayisalKosul/Kontrol", fields, source)).StatusCode); }
        finally { failure.EkAuditIslemi = null; }
        Assert.False(await Oku(db => db.DegisiklikGecmisi.AnyAsync(x => x.Islem == "SayisalKosulKontrolu")));
        using var response = await post(coord, "/SayisalKosul/Kontrol", fields, source); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await Oku(db => db.DegisiklikGecmisi.AsNoTracking().SingleAsync(x => x.Islem == "SayisalKosulKontrolu"));
        var snapshot = JsonSerializer.Deserialize<SayisalKontrolKopyasi>(row.YeniDeger!)!;
        Assert.Equal(actor, row.YapanKullaniciId); Assert.Equal(saved.SurumId, snapshot.SurumId); Assert.Equal(5, snapshot.Sonuclar.Count);
        Assert.Contains(snapshot.Sonuclar, x => x.Olcut == SayisalOlcut.BasvuruYariyili && x.Durum == "Belirsiz");
        Assert.Contains(snapshot.Sonuclar, x => x.Olcut == SayisalOlcut.KabuldenSonraGecenDonem && x.Deger > 0 && x.Durum == "Uyari");
        var courseResult = Assert.Single(snapshot.Sonuclar, x => x.Olcut == SayisalOlcut.TamamlananDers);
        Assert.Equal(courseResult.Deger is null ? "Belirsiz" : "Uyari", courseResult.Durum);
        foreach (var client in new[] { coord, pupil, head })
        {
            using var warning = await client.GetAsync($"/SayisalKosul/Oku?programId={program}&donemId={period}");
            Assert.Equal(HttpStatusCode.OK, warning.StatusCode);
            using var warningJson = JsonDocument.Parse(await warning.Content.ReadAsStringAsync());
            Assert.Contains(warningJson.RootElement.GetProperty("kontrol").GetProperty("sonuclar").EnumerateArray(),
                x => x.GetProperty("olcut").GetInt32() == 4 && x.GetProperty("durum").GetString() == "Uyari");
        }
        Assert.Equal(HttpStatusCode.Redirect, (await pupil.GetAsync("/SayisalKosul/Oku?programId=" + Guid.NewGuid())).StatusCode);
        // Eski form sayısal alan göndermediğinde bunlar kaybolmaz; yeni sürüm önceki sonucu değiştirmez.
        var next = await Save(actor, new(OgrenciProgramTuru.YanDal, saved.SurumId, old.Kurallar));
        Assert.Equal(AkademikKosulDurumu.Basarili, next.Durum);
        Assert.Equal(5, SayisalKuralKurali.Oku(await Oku(db => db.AkademikKosulSurumleri.Where(x => x.Id == next.SurumId).Select(x => x.SayisalKurallarJson).SingleAsync()))!.Count);
        var updated = await Save(actor, new(OgrenciProgramTuru.YanDal, next.SurumId, old.Kurallar) { SayisalKurallar = numeric.Select(x => x.Olcut == SayisalOlcut.TamamlananDers ? x with { AltSinir = 0 } : x).ToArray() });
        Assert.Equal(AkademikKosulDurumu.Basarili, updated.Durum);
        Assert.Equal(row.YeniDeger, await Oku(db => db.DegisiklikGecmisi.Where(x => x.Id == row.Id).Select(x => x.YeniDeger).SingleAsync()));
        using var previous = await pupil.GetAsync($"/SayisalKosul/Oku?programId={program}&donemId={period}");
        using var json = JsonDocument.Parse(await previous.Content.ReadAsStringAsync()); Assert.False(json.RootElement.GetProperty("yeniKuralVar").GetBoolean());
        Assert.Equal(updated.SurumId!.Value, json.RootElement.GetProperty("kontrol").GetProperty("surumId").GetGuid());
        // Güncel görünüm yeni kuralı anında hesaplar; GET eski audit'i değiştirmez veya yeni audit üretmez.
        Assert.Equal(1, await Oku(db => db.DegisiklikGecmisi.CountAsync(x => x.Islem == "SayisalKosulKontrolu")));
        using var repeat = await post(coord, "/SayisalKosul/Kontrol", fields, source); Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        using var repeatJson = JsonDocument.Parse(await repeat.Content.ReadAsStringAsync());
        Assert.Equal(updated.SurumId!.Value, repeatJson.RootElement.GetProperty("kontrol").GetProperty("surumId").GetGuid());
        Assert.Contains(repeatJson.RootElement.GetProperty("kontrol").GetProperty("sonuclar").EnumerateArray(), x => x.GetProperty("olcut").GetInt32() == 1 && x.GetProperty("durum").GetString() == (courseResult.Deger is null ? "Belirsiz" : "Aralikta"));
        Assert.Equal(row.YeniDeger, await Oku(db => db.DegisiklikGecmisi.Where(x => x.Id == row.Id).Select(x => x.YeniDeger).SingleAsync()));
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>(); var version = await db.AkademikKosulSurumleri.SingleAsync(x => x.Id == saved.SurumId);
            version.SayisalKurallarJson = "[]"; await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync()); db.ChangeTracker.Clear();
            await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.AkademikKosulSurumleri SET SayisalKurallarJson=N'[]' WHERE Id={saved.SurumId}"));
        }
    }
}
