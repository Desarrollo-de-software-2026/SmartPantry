using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPantry.Migrations;

public partial class PantryItemsKeepProducts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE [AppItemsDespensa] WITH NOCHECK ADD CONSTRAINT [FK_AppItemsDespensa_AppProductos_IdProducto] FOREIGN KEY ([IdProducto]) REFERENCES [AppProductos] ([Id]) ON DELETE NO ACTION;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE [AppItemsDespensa] DROP CONSTRAINT [FK_AppItemsDespensa_AppProductos_IdProducto];");
    }
}
