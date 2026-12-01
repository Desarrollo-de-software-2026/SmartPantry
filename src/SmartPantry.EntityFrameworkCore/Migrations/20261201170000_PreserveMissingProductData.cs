using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartPantry.Migrations;

public partial class PreserveMissingProductData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE [AppProductos] SET [Marca] = NULL WHERE [Marca] = N'No disponible';");
        migrationBuilder.Sql("UPDATE [AppProductos] SET [Categoria] = NULL WHERE [Categoria] = N'No disponible';");
        migrationBuilder.Sql("UPDATE [AppProductos] SET [UrlImagen] = NULL WHERE [UrlImagen] = N'';");

        migrationBuilder.AlterColumn<string>(
            name: "Marca",
            table: "AppProductos",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50);

        migrationBuilder.AlterColumn<string>(
            name: "Categoria",
            table: "AppProductos",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50);

        migrationBuilder.AlterColumn<string>(
            name: "UrlImagen",
            table: "AppProductos",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE [AppProductos] SET [Marca] = N'No disponible' WHERE [Marca] IS NULL;");
        migrationBuilder.Sql("UPDATE [AppProductos] SET [Categoria] = N'No disponible' WHERE [Categoria] IS NULL;");
        migrationBuilder.Sql("UPDATE [AppProductos] SET [UrlImagen] = N'' WHERE [UrlImagen] IS NULL;");

        migrationBuilder.AlterColumn<string>(
            name: "Marca",
            table: "AppProductos",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "Categoria",
            table: "AppProductos",
            type: "nvarchar(50)",
            maxLength: 50,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(50)",
            oldMaxLength: 50,
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "UrlImagen",
            table: "AppProductos",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(256)",
            oldMaxLength: 256,
            oldNullable: true);
    }
}
