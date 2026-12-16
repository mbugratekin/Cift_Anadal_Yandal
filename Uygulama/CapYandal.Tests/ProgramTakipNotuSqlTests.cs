using System.Data;
using System.Net;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CapYandal.Tests;

// Ortak fixture yalnız geliştirme DB'sinde transaction açar; tüm yapay kayıtları rollback eder.
public sealed partial class GirisOturumTests
{
    [SqlServerFact]
    public async Task ProgramNotu_HttpKaydetDuzenleSilGecmisVeCsrfKorunur()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator,
            isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        Assert.Equal(HttpStatusCode.Redirect, (await fixture.Login()).StatusCode);
        var detail = $"/Panel/OgrenciAyrintisi?id={program.Id}";
        var fields = new Dictionary<string, string> { ["ProgramId"] = program.Id.ToString(), ["Metin"] = "<script>sentetik</script>" };
        Assert.Equal(HttpStatusCode.BadRequest,
            (await fixture.Client.PostAsync("/ProgramTakipNotlari/Ekle", new FormUrlEncodedContent(fields))).StatusCode);
        var add = await fixture.Post("/ProgramTakipNotlari/Ekle", fields, detail);
        Assert.Equal(HttpStatusCode.OK, add.StatusCode);
        using var json = JsonDocument.Parse(await add.Content.ReadAsStringAsync());
        var note = json.RootElement.GetProperty("not");
        var id = note.GetProperty("id").GetGuid();
        var initialVersion = note.GetProperty("surum").GetString()!;
        var initialTime = note.GetProperty("olusturmaAni").GetDateTimeOffset();
        var html = await (await fixture.Client.GetAsync(detail)).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>sentetik</script>", html);
        Assert.Contains("&lt;script&gt;sentetik&lt;/script&gt;", html);
        var edit = await fixture.Post("/ProgramTakipNotlari/Duzenle", new Dictionary<string, string>
        {
            ["ProgramId"] = program.Id.ToString(), ["NotId"] = id.ToString(),
            ["Surum"] = initialVersion, ["Metin"] = "Düzeltilmiş yapay not", ["Gerekce"] = "Sentetik bilgi düzeltmesi"
        }, detail);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        using var editedJson = JsonDocument.Parse(await edit.Content.ReadAsStringAsync());
        var editedNote = editedJson.RootElement.GetProperty("not");
        Assert.Equal(initialTime, editedNote.GetProperty("olusturmaAni").GetDateTimeOffset());
        var deleteFields = new Dictionary<string, string>
        {
            ["ProgramId"] = program.Id.ToString(), ["NotId"] = id.ToString(), ["Surum"] = initialVersion, ["Gerekce"] = "Sentetik hatalı not iptali"
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await fixture.Post("/ProgramTakipNotlari/Sil", deleteFields, detail)).StatusCode);
        deleteFields["Surum"] = editedNote.GetProperty("surum").GetString()!;
        Assert.Equal(HttpStatusCode.OK,
            (await fixture.Post("/ProgramTakipNotlari/Sil", deleteFields, detail)).StatusCode);
        db.ChangeTracker.Clear();
        var deleted = await db.ProgramTakipNotlari.SingleAsync(n => n.Id == id);
        Assert.True(deleted.SilindiMi);
        Assert.Equal(fixture.User.Id, deleted.SilenKullaniciId);
        Assert.NotNull(deleted.SilmeAni);
        Assert.Equal(initialTime, deleted.OlusturmaAni);
        Assert.Equal("Düzeltilmiş yapay not", deleted.Metin);
        Assert.False(await db.ProgramTakipNotlari.AnyAsync(n => n.Id == id && !n.SilindiMi));
        Assert.Equal(1, await db.DegisiklikGecmisi.CountAsync(g => g.VarlikAnahtari == id.ToString() && g.Islem == "ProgramTakipNotuIptal"));
        Assert.DoesNotContain("Düzeltilmiş yapay not", await (await fixture.Client.GetAsync(detail)).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound,
            (await fixture.Post("/ProgramTakipNotlari/Sil", deleteFields, detail)).StatusCode);
    }

    [SqlServerFact]
    public async Task ProgramNotu_YanlisProgramVeRolDegistirmez()
    {
        await using var fixture = await Fixture.Create(UygulamaRolleri.Koordinator,
            isolationLevel: IsolationLevel.Serializable);
        var student = await DavetOgrencisiEkle(fixture);
        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<ProgramTakipNotuServisi>();
        var program = await db.OgrenciProgramlari.SingleAsync(p => p.OgrenciId == student.Id);
        Assert.Equal(ProgramTakipNotuSonucu.Basarili,
            await service.EkleAsync(fixture.User.Id, new() { ProgramId = program.Id, Metin = "Yapay kapsam notu" }));
        var note = service.SonKayit!;
        var fields = new ProgramTakipNotuSilModeli
        {
            ProgramId = Guid.NewGuid(), NotId = note.Id, Surum = Convert.FromBase64String(note.Surum), Gerekce = "Sentetik kapsam kontrolü"
        };
        Assert.Equal(ProgramTakipNotuSonucu.Bulunamadi, await service.SilAsync(fixture.User.Id, fields));
        fields.ProgramId = program.Id;
        Assert.Equal(ProgramTakipNotuSonucu.IzinYok, await service.SilAsync(student.Id, fields));
        Assert.False((await db.ProgramTakipNotlari.SingleAsync(n => n.Id == note.Id)).SilindiMi);
        Assert.False(await db.DegisiklikGecmisi.AnyAsync(g => g.VarlikAnahtari == note.Id.ToString() && g.Islem == "ProgramTakipNotuIptal"));
    }
}
