namespace GroceryStore.Api.Data.Migrations;

// Trigger products_catalog_touch thêm điều kiện expiry_date để đổi hạn cập nhật mốc đồng bộ offline (docs/02 mục 3.5, 9d).
public partial class AddProductExpiryDate
{
    private const string SqlUp = """
        create or replace function products_catalog_touch() returns trigger language plpgsql as $$
        begin
          if new.name is distinct from old.name or new.sale_price is distinct from old.sale_price
             or new.barcode is distinct from old.barcode or new.scale_code is distinct from old.scale_code
             or new.unit_id is distinct from old.unit_id or new.approval_status is distinct from old.approval_status
             or new.is_deleted is distinct from old.is_deleted or new.image_thumb_path is distinct from old.image_thumb_path
             or new.expiry_date is distinct from old.expiry_date then
            new.catalog_updated_at := clock_timestamp();
          end if;
          return new;
        end $$;
        """;

    private const string SqlDown = """
        create or replace function products_catalog_touch() returns trigger language plpgsql as $$
        begin
          if new.name is distinct from old.name or new.sale_price is distinct from old.sale_price
             or new.barcode is distinct from old.barcode or new.scale_code is distinct from old.scale_code
             or new.unit_id is distinct from old.unit_id or new.approval_status is distinct from old.approval_status
             or new.is_deleted is distinct from old.is_deleted or new.image_thumb_path is distinct from old.image_thumb_path then
            new.catalog_updated_at := clock_timestamp();
          end if;
          return new;
        end $$;
        """;
}
