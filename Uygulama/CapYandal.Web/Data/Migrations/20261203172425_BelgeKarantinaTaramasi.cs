using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CapYandal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class BelgeKarantinaTaramasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint("CK_Denetim_Aktor", "DegisiklikGecmisi");
            migrationBuilder.AddCheckConstraint("CK_Denetim_Aktor", "DegisiklikGecmisi", "[YapanKullaniciId] IS NOT NULL OR ([VarlikTuru] = N'GuvenlikTalebi' AND [Islem] IN (N'GirisTalebi', N'ParolaSifirlamaTalebi')) OR ([VarlikTuru] = N'BelgeTaramaKaydi' AND [Islem] = N'BelgeTaramasiTamamlandi')");
            migrationBuilder.CreateTable(
                name: "BelgeTaramaKayitlari",
                columns: table => new
                {
                    Anahtar = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IcerikTuru = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Boyut = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    KayitAni = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TaramaAni = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Durum = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BelgeTaramaKayitlari", x => x.Anahtar);
                    table.CheckConstraint("CK_BelgeTarama_Durum", "([Durum] = 0 AND [TaramaAni] IS NULL) OR ([Durum] IN (1, 2) AND [TaramaAni] IS NOT NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_BelgeTaramaKayitlari_Durum_KayitAni_Anahtar",
                table: "BelgeTaramaKayitlari",
                columns: new[] { "Durum", "KayitAni", "Anahtar" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [BelgeTaramaKayitlari]) THROW 51000, N'Tarama kayıtları veri kaybı olmadan kaldırılamaz.', 1;");
            migrationBuilder.DropCheckConstraint("CK_Denetim_Aktor", "DegisiklikGecmisi");
            migrationBuilder.AddCheckConstraint("CK_Denetim_Aktor", "DegisiklikGecmisi", "[YapanKullaniciId] IS NOT NULL OR ([VarlikTuru] = N'GuvenlikTalebi' AND [Islem] IN (N'GirisTalebi', N'ParolaSifirlamaTalebi'))");
            migrationBuilder.DropTable(
                name: "BelgeTaramaKayitlari");
        }
    }
}
