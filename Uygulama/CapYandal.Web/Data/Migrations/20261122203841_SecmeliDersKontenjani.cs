using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CapYandal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class SecmeliDersKontenjani : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SecmeliKontenjanlar",
                columns: table => new
                {
                    DonemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DersKodu = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Ortak = table.Column<int>(type: "int", nullable: true),
                    Cap = table.Column<int>(type: "int", nullable: true),
                    YanDal = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecmeliKontenjanlar", x => new { x.DonemId, x.DersKodu });
                    table.CheckConstraint("CK_SecmeliKontenjan_Sinir", "([Ortak] IS NULL AND [Cap] IS NULL AND [YanDal] IS NULL) OR ([Ortak] IS NOT NULL AND [Ortak] >= 0 AND [Cap] IS NULL AND [YanDal] IS NULL) OR ([Ortak] IS NULL AND [Cap] IS NOT NULL AND [YanDal] IS NOT NULL AND [Cap] >= 0 AND [YanDal] >= 0)");
                    table.ForeignKey(
                        name: "FK_SecmeliKontenjanlar_Donemler_DonemId",
                        column: x => x.DonemId,
                        principalTable: "Donemler",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecmeliKontenjanlar");
        }
    }
}
