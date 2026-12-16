using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CapYandal.Tests;

public sealed class VeriModeliTests
{
    private static AppDbContext OlusturContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=CapYandalModelTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public void AkademikVarliklarVeProfilFotografiModeldeBulunur()
    {
        using var context = OlusturContext();
        var types = context.Model.GetEntityTypes().Select(e => e.ClrType).ToHashSet();

        var expected = new[]
        {
            typeof(UygulamaKullanicisi), typeof(OgrenciProgrami), typeof(Donem),
            typeof(DersSablonu), typeof(Ders), typeof(SablonDersi),
            typeof(SecmeliGerekliligi), typeof(SablonDonemDersi), typeof(DersSecimi),
            typeof(DersSecimKalemi), typeof(EvrakGonderimi), typeof(Belge),
            typeof(GanoKontrolKaydi), typeof(GanoKontrolSonucu), typeof(KosulKumesi),
            typeof(KosulDegeri), typeof(SohbetMesaji), typeof(DegisiklikGecmisi),
            typeof(EpostaGonderimKaydi), typeof(KullaniciFotografi)
        };

        Assert.All(expected, type => Assert.Contains(type, types));
    }

    [Fact]
    public void FotografKullaniciBasinaTekVeSilmeKisitlidir()
    {
        using var context = OlusturContext();
        var photo = TasarimModeli(context).FindEntityType(typeof(KullaniciFotografi))!;
        Assert.Equal(nameof(KullaniciFotografi.KullaniciId), Assert.Single(photo.FindPrimaryKey()!.Properties).Name);
        var foreignKey = Assert.Single(photo.GetForeignKeys());
        Assert.Equal(typeof(UygulamaKullanicisi), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        Assert.False(photo.FindProperty(nameof(KullaniciFotografi.OnayAni))!.IsNullable);
        Assert.False(photo.FindProperty(nameof(KullaniciFotografi.JpegIcerik))!.IsNullable);
        Assert.Equal(1048576, photo.FindProperty(nameof(KullaniciFotografi.JpegIcerik))!.GetMaxLength());
        Assert.Contains(photo.GetCheckConstraints(), constraint => constraint.Sql.Contains("DATALENGTH"));
    }

    [Fact]
    public void OgrenciNumarasiDokuzKarakterVeBenzersizdir()
    {
        using var context = OlusturContext();
        var user = TasarimModeli(context).FindEntityType(typeof(UygulamaKullanicisi))!;
        var studentNumber = user.FindProperty(nameof(UygulamaKullanicisi.OgrenciNo))!;

        Assert.Equal(9, studentNumber.GetMaxLength());
        Assert.Contains(user.GetIndexes(), index => index.IsUnique &&
            index.Properties.Any(property => property.Name == nameof(UygulamaKullanicisi.OgrenciNo)));
        Assert.Contains(user.GetCheckConstraints(), constraint =>
            constraint.Sql.Contains(nameof(UygulamaKullanicisi.OgrenciNo), StringComparison.OrdinalIgnoreCase) &&
            constraint.Sql.Contains("DATALENGTH", StringComparison.OrdinalIgnoreCase) &&
            constraint.Sql.Contains("18", StringComparison.Ordinal) &&
            constraint.Sql.Contains("%[^0-9]%", StringComparison.Ordinal));
    }

    [Fact]
    public void EnFazlaBirIslemDonemiIndeksleSinirlanir()
    {
        using var context = OlusturContext();
        var period = context.Model.FindEntityType(typeof(Donem))!;
        var index = Assert.Single(period.GetIndexes(), index => index.IsUnique &&
            index.Properties.Any(property => property.Name == nameof(Donem.IslemDonemiMi)));

        Assert.Contains("[IslemDonemiMi] = 1", index.GetFilter(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BilgisayarMuhendisligindeTekAktifProgramVeAnaDalAlaniKorunur()
    {
        using var context = OlusturContext();
        var program = TasarimModeli(context).FindEntityType(typeof(OgrenciProgrami))!;
        Assert.Contains(program.GetCheckConstraints(), constraint => constraint.Name == "CK_Program_Hedef"
            && constraint.Sql == "[HedefBolum] = N'Bilgisayar Mühendisliği'");
        var index = Assert.Single(program.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual(
                new[] { nameof(OgrenciProgrami.OgrenciId), nameof(OgrenciProgrami.HedefBolum) }));
        Assert.Equal("[AktifMi] = 1", index.GetFilter());
        var source = program.FindProperty(nameof(OgrenciProgrami.KaynakAnaDal))!;
        Assert.False(source.IsNullable);
        Assert.Equal(128, source.GetMaxLength());
    }

    [Fact]
    public void DersSecimKalemiListeVeMufredatDersiBilesikIliskileriniKorur()
    {
        using var context = OlusturContext();
        var item = context.Model.FindEntityType(typeof(DersSecimKalemi))!;

        AssertForeignKey(item, typeof(DersSecimi), nameof(DersSecimKalemi.ListeId),
            nameof(DersSecimKalemi.ProgramId), nameof(DersSecimKalemi.DonemId),
            nameof(DersSecimKalemi.SablonId));
        AssertForeignKey(item, typeof(SablonDersi), nameof(DersSecimKalemi.SablonId),
            nameof(DersSecimKalemi.DersId));
        Assert.DoesNotContain(item.GetForeignKeys(), fk => fk.PrincipalEntityType.ClrType == typeof(SablonDonemDersi));
    }

    [Fact]
    public void BelgeParentIliskileriProgramKimligiyleBilesiktir()
    {
        using var context = OlusturContext();
        var document = context.Model.FindEntityType(typeof(Belge))!;

        AssertForeignKey(document, typeof(DersSecimi), nameof(Belge.DersSecimiId), nameof(Belge.ProgramId));
        AssertForeignKey(document, typeof(EvrakGonderimi), nameof(Belge.EvrakGonderimiId), nameof(Belge.ProgramId));
    }

    [Fact]
    public void DersListesiOnayMetadataTutarliliginiDenetler()
    {
        using var context = OlusturContext();
        var selection = TasarimModeli(context).FindEntityType(typeof(DersSecimi))!;

        Assert.Contains(selection.GetCheckConstraints(), constraint =>
            constraint.Sql.Contains(nameof(DersSecimi.Durum), StringComparison.OrdinalIgnoreCase) &&
            constraint.Sql.Contains(nameof(DersSecimi.OnaylayanKullaniciId), StringComparison.OrdinalIgnoreCase) &&
            constraint.Sql.Contains(nameof(DersSecimi.OnayAni), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GanoAlaniSifirIleDortArasindaVeOndalikHassasiyetlidir()
    {
        using var context = OlusturContext();
        var record = TasarimModeli(context).FindEntityType(typeof(GanoKontrolKaydi))!;
        var gano = record.FindProperty(nameof(GanoKontrolKaydi.Gano))!;

        Assert.Equal(typeof(decimal), gano.ClrType);
        Assert.NotNull(gano.GetPrecision());
        Assert.NotNull(gano.GetScale());
        Assert.Contains(record.GetCheckConstraints(), constraint =>
            constraint.Sql.Contains(nameof(GanoKontrolKaydi.Gano), StringComparison.OrdinalIgnoreCase) &&
            constraint.Sql.Contains("0", StringComparison.Ordinal) &&
            constraint.Sql.Contains("4", StringComparison.Ordinal));
    }

    [Fact]
    public void RowVersionAlanlariSqlServerConcurrencyTokenidir()
    {
        using var context = OlusturContext();
        var versionedTypes = new[] { typeof(Donem), typeof(SablonDonemDersi), typeof(DersSecimi),
            typeof(Belge), typeof(GanoKontrolKaydi) };

        foreach (var clrType in versionedTypes)
        {
            var entity = context.Model.FindEntityType(clrType)!;
            var property = entity.FindProperty("RowVersion")!;

            Assert.True(property.IsConcurrencyToken);
            Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
            Assert.Equal("rowversion", property.GetColumnType(), ignoreCase: true);
        }
    }

    [Fact]
    public void AkademikIliskilerCascadeDeleteUretmezVeCreateScriptindeYoktur()
    {
        using var context = OlusturContext();
        var academicTypes = new[]
        {
            typeof(OgrenciProgrami), typeof(Donem), typeof(DersSablonu), typeof(Ders),
            typeof(SablonDersi), typeof(SecmeliGerekliligi), typeof(SablonDonemDersi),
            typeof(DersSecimi), typeof(DersSecimKalemi), typeof(EvrakGonderimi), typeof(Belge),
            typeof(GanoKontrolKaydi), typeof(GanoKontrolSonucu), typeof(KosulKumesi), typeof(KosulDegeri)
        };

        foreach (var clrType in academicTypes)
        {
            var entity = context.Model.FindEntityType(clrType)!;
            Assert.DoesNotContain(entity.GetForeignKeys(), foreignKey =>
                foreignKey.DeleteBehavior == DeleteBehavior.Cascade);
        }

        var createScript = context.Database.GenerateCreateScript();
        Assert.DoesNotContain("ON DELETE CASCADE", createScript, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertForeignKey(IEntityType dependent, Type principalClrType, params string[] propertyNames)
    {
        var foreignKey = Assert.Single(dependent.GetForeignKeys(), foreignKey =>
            foreignKey.PrincipalEntityType.ClrType == principalClrType &&
            foreignKey.Properties.Select(property => property.Name).SequenceEqual(propertyNames));

        Assert.NotEqual(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }

    private static IModel TasarimModeli(AppDbContext context) =>
        context.GetService<IDesignTimeModel>().Model;
}
