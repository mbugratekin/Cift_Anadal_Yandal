using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CapYandal.Tests;

public sealed class DersDenemeModelTests
{
    private static DersDenemeModeli Input() => new() { ProgramId = Guid.NewGuid(), DonemId = Guid.NewGuid(),
        DersSecimKalemiId = Guid.NewGuid(), Durum = DersDenemeDurumu.Alindi, Not = "AA" };
    private static bool Valid(object value) => Validator.TryValidateObject(value, new(value), new List<ValidationResult>(), true);

    [Theory]
    [InlineData(KayitOnayDurumu.OnayBekliyor, KayitOnayDurumu.Onaylandi, null, true)]
    [InlineData(KayitOnayDurumu.OnayBekliyor, KayitOnayDurumu.Reddedildi, null, false)]
    [InlineData(KayitOnayDurumu.OnayBekliyor, KayitOnayDurumu.Reddedildi, "Belge ile farklı", true)]
    [InlineData(KayitOnayDurumu.Onaylandi, KayitOnayDurumu.Reddedildi, " ", false)]
    [InlineData(KayitOnayDurumu.Onaylandi, KayitOnayDurumu.IptalEdildi, "Yanlış kayıt", true)]
    [InlineData(KayitOnayDurumu.Reddedildi, KayitOnayDurumu.Onaylandi, null, true)]
    [InlineData(KayitOnayDurumu.IptalEdildi, KayitOnayDurumu.Onaylandi, null, false)]
    [InlineData(KayitOnayDurumu.IptalEdildi, KayitOnayDurumu.Onaylandi, "İptal hatalı", true)]
    [InlineData(KayitOnayDurumu.Onaylandi, KayitOnayDurumu.Onaylandi, "Aynı karar", false)]
    [InlineData((KayitOnayDurumu)99, KayitOnayDurumu.Onaylandi, "Geçersiz", false)]
    public void OrtakKararGerekceVeDurumuDogrular(KayitOnayDurumu before, KayitOnayDurumu after, string? reason, bool expected) =>
        Assert.Equal(expected, OnayGecisKurali.KararGecerli(before, after, reason));

    [Theory]
    [InlineData(KayitOnayDurumu.OnayBekliyor, false, true)]
    [InlineData(KayitOnayDurumu.Reddedildi, false, true)]
    [InlineData(KayitOnayDurumu.Reddedildi, true, false)]
    [InlineData(KayitOnayDurumu.OnayBekliyor, true, false)]
    [InlineData(KayitOnayDurumu.Onaylandi, false, false)]
    [InlineData(KayitOnayDurumu.IptalEdildi, false, false)]
    public void OnayGecmisiOgrenciKilidiniKorur(KayitOnayDurumu state, bool locked, bool expected) =>
        Assert.Equal(expected, OnayGecisKurali.OgrenciGonderebilir(state, locked));

    [Fact]
    public void NotSonucTahminiYapilmazVeSurumDogrulanir()
    {
        var model = Input(); Assert.True(Valid(model));
        Assert.Equal(DersDenemeDurumu.Alindi, model.Durum);
        model.BeklenenSurum = 1; Assert.False(Valid(model));
        model.DenemeId = Guid.NewGuid(); Assert.True(Valid(model));
        model.BeklenenSurum = 0; Assert.False(Valid(model));
    }

    [Fact]
    public void GecilenDonemVeGecmisAktarimGerekcesiDogrulanir()
    {
        var model = Input(); model.Durum = DersDenemeDurumu.Gecti; Assert.False(Valid(model));
        model.GecilenDonemId = model.DonemId; Assert.True(Valid(model));
        model.GecmisAktarim = true; model.OnayDurumu = KayitOnayDurumu.Onaylandi; Assert.False(Valid(model));
        model.Gerekce = "İlk kurulum: eski onaylı not belgesi"; Assert.True(Valid(model));
        model.OnayDurumu = KayitOnayDurumu.OnayBekliyor; Assert.False(Valid(model));
    }

    [Fact]
    public void OnayliMuafNotuVeIntibakPuaniKorunur()
    {
        var model = Input();
        model.Durum = DersDenemeDurumu.Muaf;
        model.OnayDurumu = KayitOnayDurumu.Onaylandi;
        model.Not = "M";
        Assert.True(Valid(model));
        model.Not = "AA"; model.SayisalNot = 92;
        Assert.True(Valid(model));
        model.Not = "M"; model.Durum = DersDenemeDurumu.Kaldi;
        Assert.False(Valid(model));
    }

    [Fact]
    public void ModelSnapshotBaglaminiVeSurumTekliginiKorur()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var attempt = db.Model.FindEntityType(typeof(DersDenemesi))!;
        var snapshotFk = Assert.Single(attempt.GetForeignKeys(), x => x.PrincipalEntityType.ClrType == typeof(DersSecimKalemi));
        Assert.Equal(new[] { "DersSecimKalemiId", "ProgramId", "DonemId" }, snapshotFk.Properties.Select(x => x.Name));
        Assert.All(db.Model.GetEntityTypes().SelectMany(x => x.GetForeignKeys()), x => Assert.Equal(DeleteBehavior.Restrict, x.DeleteBehavior));
        Assert.Contains(db.Model.FindEntityType(typeof(DersDenemeSurumu))!.GetIndexes(), x => x.IsUnique && x.Properties.Select(p => p.Name).SequenceEqual(new[] { "DenemeId", "SurumNo" }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EskiSonucDegistirilemezVeyaSilinemez(bool delete)
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Integrated Security=True;TrustServerCertificate=True").Options);
        var row = new DersDenemeSurumu { Id = Guid.NewGuid(), DenemeId = Guid.NewGuid(), SurumNo = 1 };
        db.Attach(row); db.Entry(row).State = delete ? EntityState.Deleted : EntityState.Modified;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
}
