using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroceryStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductImageStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "image_storage",
                table: "products",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            // Dòng ảnh cũ nằm trên ổ đĩa (CH-43: không chuyển dữ liệu).
            migrationBuilder.Sql("update products set image_storage = 'Disk' where image_path is not null;");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_image_storage",
                table: "products",
                sql: "(image_storage in ('Disk','Azure') and image_path is not null) or (image_storage is null and image_path is null)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_products_image_storage",
                table: "products");

            migrationBuilder.DropColumn(
                name: "image_storage",
                table: "products");
        }
    }
}
