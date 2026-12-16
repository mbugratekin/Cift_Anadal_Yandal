using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CapYandal.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProtokolTanimKopyasi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TanimJson",
                table: "ProgramProtokolleri",
                type: "nvarchar(max)",
                nullable: true);

            // Sütun eklendikten sonra kısıt ayrı SQL derleme kapsamına girer.
            migrationBuilder.Sql("""
                EXEC(N'ALTER TABLE [ProgramProtokolleri] ADD CONSTRAINT [CK_ProgramProtokolleri_Tanim]
                    CHECK ([TanimJson] IS NULL OR ISJSON([TanimJson]) = 1);');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ProgramProtokolleri_Tanim",
                table: "ProgramProtokolleri");

            migrationBuilder.DropColumn(
                name: "TanimJson",
                table: "ProgramProtokolleri");
        }
    }
}
