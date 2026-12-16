using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProgramKararModelTests
{
    private static ProgramKararModeli Model() => new() { ProgramId = Guid.NewGuid(), Karar = ProgramKararTuru.KayitKapatma, Gerekce = "Resmî karar", Surum = new byte[8] };
    private static bool Valid(object model) => Validator.TryValidateObject(model, new(model), new List<ValidationResult>(), true);

    [Theory]
    [InlineData(OgrenciProgramTuru.Cap, ProgramKararTuru.Mezuniyet, true)]
    [InlineData(OgrenciProgramTuru.Cap, ProgramKararTuru.Sertifika, false)]
    [InlineData(OgrenciProgramTuru.Cap, ProgramKararTuru.KayitKapatma, true)]
    [InlineData(OgrenciProgramTuru.YanDal, ProgramKararTuru.Mezuniyet, false)]
    [InlineData(OgrenciProgramTuru.YanDal, ProgramKararTuru.Sertifika, true)]
    [InlineData(OgrenciProgramTuru.YanDal, ProgramKararTuru.KayitKapatma, true)]
    [InlineData((OgrenciProgramTuru)99, ProgramKararTuru.KayitKapatma, false)]
    [InlineData(OgrenciProgramTuru.Cap, (ProgramKararTuru)99, false)]
    public void KararProgramKapsaminiAsamaz(OgrenciProgramTuru tur, ProgramKararTuru karar, bool expected) => Assert.Equal(expected, ProgramKararKurali.UygunMu(tur, karar));

    [Theory]
    [InlineData("")]
    [InlineData(" \n\t ")]
    public void BosGerekceReddedilir(string reason) { var m = Model(); m.Gerekce = reason; Assert.False(Valid(m)); }

    [Fact]
    public void UzunGerekceReddedilir() { var m = Model(); m.Gerekce = new('A', 2001); Assert.False(Valid(m)); }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(9)]
    public void GecersizSurumReddedilir(int size) { var m = Model(); m.Surum = new byte[size]; Assert.False(Valid(m)); }

    [Fact]
    public void KimlikVeKararZorunludur()
    {
        var m = Model(); Assert.True(Valid(m));
        m.ProgramId = Guid.Empty; Assert.False(Valid(m));
        m.ProgramId = Guid.NewGuid(); m.Karar = null; Assert.False(Valid(m));
        m.Karar = (ProgramKararTuru)99; Assert.False(Valid(m));
    }

    [Fact]
    public void AktorZamanVeDurumFormdanAlinmaz()
    {
        foreach (var name in new[] { "KararVerenKullaniciId", "KararAni", "AktifMi", "OgrenciId" })
            Assert.Null(typeof(ProgramKararModeli).GetProperty(name));
    }

    [Fact]
    public void UyariSonrasiTekrarModelDogrulamasiniBozmaz()
    {
        var model = Model();
        model.UyariSonrasiTekrar = true;
        Assert.True(Valid(model));
    }

    [Theory]
    [InlineData(null, AkademikYariyil.Guz, false)]
    [InlineData(2026, null, false)]
    [InlineData(0, AkademikYariyil.Guz, false)]
    [InlineData(9999, AkademikYariyil.Guz, false)]
    [InlineData(2026, (AkademikYariyil)0, false)]
    [InlineData(2026, (AkademikYariyil)99, false)]
    [InlineData(2026, AkademikYariyil.Guz, true)]
    [InlineData(2025, AkademikYariyil.Bahar, true)]
    public void KabulDonemiAcikcaGirilmelidir(int? year, AkademikYariyil? term, bool expected)
    {
        var m = new OgrenciKayitModel { OgrenciNo = "000000010", Ad = "Sentetik", Soyad = "Öğrenci", KurumsalEposta = "sentetik@selcuk.edu.tr",
            KaynakAnaDal = "Test ana dalı", Tur = OgrenciProgramTuru.Cap, MufredatSablonId = Guid.NewGuid(),
            KabulAkademikYilBaslangici = year, KabulYariyili = term };
        Assert.Equal(expected, new[] { nameof(m.KabulAkademikYilBaslangici), nameof(m.KabulYariyili) }.All(property =>
            Validator.TryValidateProperty(typeof(OgrenciKayitModel).GetProperty(property)!.GetValue(m), new ValidationContext(m) { MemberName = property }, [])));
    }

    [Fact]
    public void EskiKaydinDonemiTahminEdilmez()
    {
        var program = new OgrenciProgrami { BaslangicTarihi = new(2026,10,1) };
        Assert.Null(program.KabulAkademikYilBaslangici); Assert.Null(program.KabulYariyili); Assert.Null(program.SonKarar);
    }

    [Fact]
    public void KararModeliSurumVeIliskiKorumasinaSahiptir()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=invalid;Database=model;Integrated Security=True").Options);
        var design = db.GetService<IDesignTimeModel>().Model;
        var program = design.FindEntityType(typeof(OgrenciProgrami))!;
        Assert.True(program.FindProperty(nameof(OgrenciProgrami.RowVersion))!.IsConcurrencyToken);
        Assert.True(program.FindProperty(nameof(OgrenciProgrami.KabulYariyili))!.IsNullable);
        Assert.Contains(program.GetCheckConstraints(), c => c.Name == "CK_Program_KabulDonemi" && c.Sql.Contains("IS NOT NULL"));
        Assert.Contains(program.GetCheckConstraints(), c => c.Name == "CK_Program_Karar" && c.Sql.Contains("[AktifMi] = 0"));
        Assert.Contains(program.GetForeignKeys(), fk => fk.Properties.Any(p => p.Name == nameof(OgrenciProgrami.KararVerenKullaniciId)) && fk.DeleteBehavior == DeleteBehavior.Restrict);
        var audit = design.FindEntityType(typeof(DegisiklikGecmisi))!;
        Assert.Contains(audit.GetDeclaredTriggers(), t => t.ModelName == "TR_DegisiklikGecmisi_Degismez");
        Assert.False(audit.IsSqlOutputClauseUsed());
    }
}
