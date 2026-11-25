using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GroceryStore.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalScaleImageSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_products_list",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_low_stock",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_barcode",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_code",
                table: "products");

            migrationBuilder.AddColumn<bool>(
                name: "scale_enabled",
                table: "stores",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "scale_prefix",
                table: "stores",
                type: "char(2)",
                nullable: false,
                defaultValue: "20");

            migrationBuilder.AddColumn<short>(
                name: "scale_price_unit",
                table: "stores",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<string>(
                name: "approval_status",
                table: "products",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<DateTime>(
                name: "catalog_updated_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: false,
                defaultValueSql: "clock_timestamp()");

            migrationBuilder.AddColumn<Guid>(
                name: "client_request_id",
                table: "products",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "image_path",
                table: "products",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "image_thumb_path",
                table: "products",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reject_reason",
                table: "products",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "reviewed_at",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "reviewed_by",
                table: "products",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "scale_code",
                table: "products",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_scale_item",
                table: "invoice_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_live",
                table: "products",
                type: "boolean",
                nullable: false,
                computedColumnSql: "not is_deleted and approval_status <> 'Rejected'",
                stored: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_stores_scale_prefix",
                table: "stores",
                sql: "scale_prefix ~ '^2[0-9]$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_stores_scale_price_unit",
                table: "stores",
                sql: "scale_price_unit in (1,10,100)");

            migrationBuilder.CreateIndex(
                name: "ix_products_creator",
                table: "products",
                columns: new[] { "store_id", "created_by", "created_at" },
                descending: new[] { false, false, true },
                filter: "created_by is not null");

            migrationBuilder.CreateIndex(
                name: "ix_products_list",
                table: "products",
                columns: new[] { "store_id", "category_id", "name" },
                filter: "is_live");

            migrationBuilder.CreateIndex(
                name: "ix_products_low_stock",
                table: "products",
                columns: new[] { "store_id", "stock_qty" },
                filter: "is_live and track_stock");

            migrationBuilder.CreateIndex(
                name: "ix_products_pending",
                table: "products",
                columns: new[] { "store_id", "created_at" },
                filter: "approval_status = 'Pending' and not is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_products_sync",
                table: "products",
                columns: new[] { "store_id", "catalog_updated_at", "id" });

            migrationBuilder.CreateIndex(
                name: "uq_products_store_barcode",
                table: "products",
                columns: new[] { "store_id", "barcode" },
                unique: true,
                filter: "barcode is not null and is_live");

            migrationBuilder.CreateIndex(
                name: "uq_products_store_code",
                table: "products",
                columns: new[] { "store_id", "code" },
                unique: true,
                filter: "is_live");

            migrationBuilder.CreateIndex(
                name: "uq_products_store_request",
                table: "products",
                columns: new[] { "store_id", "client_request_id" },
                unique: true,
                filter: "client_request_id is not null");

            migrationBuilder.CreateIndex(
                name: "uq_products_store_scale",
                table: "products",
                columns: new[] { "store_id", "scale_code" },
                unique: true,
                filter: "scale_code is not null and is_live");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_approval",
                table: "products",
                sql: "(approval_status = 'Pending' and reviewed_by is null and reviewed_at is null and reject_reason is null) or (approval_status = 'Approved' and reject_reason is null and (reviewed_by is null) = (reviewed_at is null)) or (approval_status = 'Rejected' and reviewed_by is not null and reviewed_at is not null and btrim(reject_reason) <> '')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_approval_status",
                table: "products",
                sql: "approval_status in ('Pending','Approved','Rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_image",
                table: "products",
                sql: "(image_path is null) = (image_thumb_path is null)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_scale_code",
                table: "products",
                sql: "scale_code ~ '^[0-9]{5}$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_products_scale_nostock",
                table: "products",
                sql: "scale_code is null or not track_stock");

            migrationBuilder.AddCheckConstraint(
                name: "ck_ii_scale_qty",
                table: "invoice_items",
                sql: "not is_scale_item or quantity = 1");

            migrationBuilder.AddForeignKey(
                name: "fk_products_users_reviewed_by",
                table: "products",
                column: "reviewed_by",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(SqlUp);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlDown);

            migrationBuilder.DropForeignKey(
                name: "fk_products_users_reviewed_by",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stores_scale_prefix",
                table: "stores");

            migrationBuilder.DropCheckConstraint(
                name: "ck_stores_scale_price_unit",
                table: "stores");

            migrationBuilder.DropIndex(
                name: "ix_products_creator",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_list",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_low_stock",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_pending",
                table: "products");

            migrationBuilder.DropIndex(
                name: "ix_products_sync",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_barcode",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_code",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_request",
                table: "products");

            migrationBuilder.DropIndex(
                name: "uq_products_store_scale",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_approval",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_approval_status",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_image",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_scale_code",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_products_scale_nostock",
                table: "products");

            migrationBuilder.DropCheckConstraint(
                name: "ck_ii_scale_qty",
                table: "invoice_items");

            migrationBuilder.DropColumn(
                name: "is_live",
                table: "products");

            migrationBuilder.DropColumn(
                name: "scale_enabled",
                table: "stores");

            migrationBuilder.DropColumn(
                name: "scale_prefix",
                table: "stores");

            migrationBuilder.DropColumn(
                name: "scale_price_unit",
                table: "stores");

            migrationBuilder.DropColumn(
                name: "approval_status",
                table: "products");

            migrationBuilder.DropColumn(
                name: "catalog_updated_at",
                table: "products");

            migrationBuilder.DropColumn(
                name: "client_request_id",
                table: "products");

            migrationBuilder.DropColumn(
                name: "image_path",
                table: "products");

            migrationBuilder.DropColumn(
                name: "image_thumb_path",
                table: "products");

            migrationBuilder.DropColumn(
                name: "reject_reason",
                table: "products");

            migrationBuilder.DropColumn(
                name: "reviewed_at",
                table: "products");

            migrationBuilder.DropColumn(
                name: "reviewed_by",
                table: "products");

            migrationBuilder.DropColumn(
                name: "scale_code",
                table: "products");

            migrationBuilder.DropColumn(
                name: "is_scale_item",
                table: "invoice_items");

            migrationBuilder.CreateIndex(
                name: "ix_products_list",
                table: "products",
                columns: new[] { "store_id", "category_id", "name" },
                filter: "not is_deleted");

            migrationBuilder.CreateIndex(
                name: "ix_products_low_stock",
                table: "products",
                columns: new[] { "store_id", "stock_qty" },
                filter: "not is_deleted and track_stock");

            migrationBuilder.CreateIndex(
                name: "uq_products_store_barcode",
                table: "products",
                columns: new[] { "store_id", "barcode" },
                unique: true,
                filter: "barcode is not null and not is_deleted");

            migrationBuilder.CreateIndex(
                name: "uq_products_store_code",
                table: "products",
                columns: new[] { "store_id", "code" },
                unique: true,
                filter: "not is_deleted");

            migrationBuilder.Sql(SqlDownRestoreTrgm);
        }
    }
}
