using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace CapYandal.Tests;

public sealed class ProgramTakipNotuModelTests
{
    [Fact]
    public void NotIliskileriMetinVeEszamanlilikModeldeKorunur()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=CapYandalModelTests;Trusted_Connection=True")
            .Options;
        using var context = new AppDbContext(options);
        // Yalniz model metaverisi okunur; baglanti acilmaz ve SQL calistirilmaz.
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(ProgramTakipNotu))!;
        Assert.Equal("ProgramTakipNotlari", entity.GetTableName());
        var metin = entity.FindProperty(nameof(ProgramTakipNotu.Metin))!;
        Assert.False(metin.IsNullable);
        Assert.Equal(2000, metin.GetMaxLength());
        Assert.Contains(entity.GetCheckConstraints(), c => c.Name == "CK_ProgramTakipNotu_Metin");
        var version = entity.FindProperty(nameof(ProgramTakipNotu.RowVersion))!;
        Assert.True(version.IsConcurrencyToken);
        Assert.Equal(ValueGenerated.OnAddOrUpdate, version.ValueGenerated);
        var foreignKeys = entity.GetForeignKeys().ToArray();
        Assert.Equal(4, foreignKeys.Length);
        Assert.Contains(entity.GetCheckConstraints(), c => c.Name == "CK_ProgramTakipNotu_Silme");
        Assert.False(foreignKeys.Single(fk => fk.Properties.Single().Name == nameof(ProgramTakipNotu.SilenKullaniciId)).IsRequired);
        Assert.All(foreignKeys, fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
        Assert.True(foreignKeys.Single(fk => fk.Properties.Single().Name == nameof(ProgramTakipNotu.ProgramId)).IsRequired);
        Assert.True(foreignKeys.Single(fk => fk.Properties.Single().Name == nameof(ProgramTakipNotu.OlusturanKullaniciId)).IsRequired);
        Assert.False(foreignKeys.Single(fk => fk.Properties.Single().Name == nameof(ProgramTakipNotu.DuzeltenKullaniciId)).IsRequired);
    }
}
