using CapYandal.Web.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CapYandal.Tests;

[CollectionDefinition("Yalıtılmış SQL kabul", DisableParallelization = true)]
public sealed class YalitilmisSqlKoleksiyonu : ICollectionFixture<YalitilmisSqlKabul> { }

// Eski transaction testleri artık geliştirme DB'sine bağlanmaz.
// Koleksiyon kendi boş DB/yedeğini oluşturur, her testin rollback'i sonrasında başlangıca döner.
public sealed class YalitilmisSqlKabul : IAsyncLifetime
{
    private readonly string name = "CapYandal_Kabul_" + Guid.NewGuid().ToString("N");
    private string? backup; private bool created;
    public static string Baglanti { get; private set; } = "";

    private static string Cs(string database) => new SqlConnectionStringBuilder
    {
        DataSource = "lpc:localhost", InitialCatalog = database, IntegratedSecurity = true,
        Encrypt = true, TrustServerCertificate = true, Pooling = false, ConnectTimeout = 10
    }.ConnectionString;

    private async Task Execute(string sql)
    {
        Assert.Matches(@"\ACapYandal_Kabul_[a-f0-9]{32}\z", name);
        await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync();
        await using var command = admin.CreateCommand(); command.CommandTimeout = 90; command.CommandText = sql;
        if (backup is not null) command.Parameters.AddWithValue("@backup", backup);
        await command.ExecuteNonQueryAsync();
    }

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("CAPYANDAL_SQL_TESTLERI") != "1") return;
        Assert.Equal("", Baglanti);
        try
        {
            await Execute($"IF DB_ID(N'{name}') IS NOT NULL THROW 51000,N'Hedef mevcut',1; CREATE DATABASE [{name}];"); created = true;
            await using (var admin = new SqlConnection(Cs("master")))
            {
                await admin.OpenAsync(); await using var command = admin.CreateCommand();
                command.CommandText = "SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))";
                var directory = Assert.IsType<string>(await command.ExecuteScalarAsync());
                backup = Path.Combine(directory, name + "_Bos.bak"); Assert.False(File.Exists(backup));
            }
            await Execute($"BACKUP DATABASE [{name}] TO DISK=@backup WITH COPY_ONLY,CHECKSUM,NOINIT; RESTORE VERIFYONLY FROM DISK=@backup WITH CHECKSUM;");
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Cs(name)).Options);
            await db.Database.MigrateAsync(); Assert.False(db.Database.HasPendingModelChanges());
            Baglanti = Cs(name);
        }
        catch { await DisposeAsync(); throw; }
    }

    public async Task DisposeAsync()
    {
        if (!created) return;
        Baglanti = "";
        try
        {
            if (backup is not null && File.Exists(backup))
            {
                await Execute($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [{name}] FROM DISK=@backup WITH REPLACE,CHECKSUM; ALTER DATABASE [{name}] SET MULTI_USER;");
                await using var empty = new SqlConnection(Cs(name)); await empty.OpenAsync(); await using var check = empty.CreateCommand();
                check.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0";
                Assert.Equal(0, Convert.ToInt32(await check.ExecuteScalarAsync()));
            }
        }
        finally
        {
            await Execute($"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}];"); created = false;
            await using var admin = new SqlConnection(Cs("master")); await admin.OpenAsync(); await using var check = admin.CreateCommand();
            check.CommandText = "SELECT DB_ID(@name)"; check.Parameters.AddWithValue("@name", name);
            Assert.Equal(DBNull.Value, await check.ExecuteScalarAsync());
            if (backup is not null && File.Exists(backup)) { File.Delete(backup); Assert.False(File.Exists(backup)); }
        }
    }
}
