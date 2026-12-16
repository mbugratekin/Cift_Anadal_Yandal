using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CapYandal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProgramProtokolu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProgramProtokolleri",
                columns: table => new
                {
                    ProgramId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProtokolSurumu = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Dayanak = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AtayanKullaniciId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AtamaAni = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProgramProtokolleri", x => x.ProgramId);
                    table.CheckConstraint("CK_ProgramProtokolleri_Dayanak", "LEN(LTRIM(RTRIM([Dayanak]))) > 0");
                    table.ForeignKey(
                        name: "FK_ProgramProtokolleri_Kullanicilar_AtayanKullaniciId",
                        column: x => x.AtayanKullaniciId,
                        principalTable: "Kullanicilar",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProgramProtokolleri_OgrenciProgramlari_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "OgrenciProgramlari",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProgramProtokolleri_AtayanKullaniciId",
                table: "ProgramProtokolleri",
                column: "AtayanKullaniciId");

            migrationBuilder.Sql("""
                EXEC(N'CREATE TRIGGER dbo.TR_ProgramProtokolleri_Koru
                ON dbo.ProgramProtokolleri AFTER UPDATE, DELETE AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS (SELECT 1 FROM deleted)
                        THROW 51000, N''Kaydedilmiş protokol bağı değiştirilemez veya silinemez.'', 1;
                END');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProgramProtokolleri");
        }
    }
}
