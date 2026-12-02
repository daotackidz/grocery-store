using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroceryStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProductExpiryDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "expiry_date",
                table: "products",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_expiry_range",
                table: "products",
                sql: "expiry_date is null or expiry_date between date '2000-01-01' and date '2099-12-31'");

            migrationBuilder.Sql(SqlUp);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlDown);

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_expiry_range",
                table: "products");

            migrationBuilder.DropColumn(
                name: "expiry_date",
                table: "products");
        }
    }
}
