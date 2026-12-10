using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPantry.Migrations
{
    /// <inheritdoc />
    public partial class CatalogoProductosPorUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppProductos_CodigoBarras",
                table: "AppProductos");

            migrationBuilder.CreateIndex(
                name: "IX_AppProductos_CodigoBarras_CreatorId",
                table: "AppProductos",
                columns: new[] { "CodigoBarras", "CreatorId" },
                unique: true,
                filter: "[CodigoBarras] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppProductos_CodigoBarras_CreatorId",
                table: "AppProductos");

            migrationBuilder.CreateIndex(
                name: "IX_AppProductos_CodigoBarras",
                table: "AppProductos",
                column: "CodigoBarras",
                unique: true,
                filter: "[CodigoBarras] IS NOT NULL");
        }
    }
}
