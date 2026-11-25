namespace GroceryStore.Api.Data.Migrations;

// Phần SQL thô của migration vòng 8: chỉ mục trigram theo is_live, trigger đồng bộ/duyệt (docs/02 mục 3.2, 3.5, 9b).
public partial class AddApprovalScaleImageSync
{
    private const string SqlUp = """
        drop index ix_products_name_trgm;
        create index ix_products_name_trgm on products using gin (f_unaccent(lower(name)) gin_trgm_ops) where is_live;

        create function products_catalog_touch() returns trigger language plpgsql as $$
        begin
          if new.name is distinct from old.name or new.sale_price is distinct from old.sale_price
             or new.barcode is distinct from old.barcode or new.scale_code is distinct from old.scale_code
             or new.unit_id is distinct from old.unit_id or new.approval_status is distinct from old.approval_status
             or new.is_deleted is distinct from old.is_deleted or new.image_thumb_path is distinct from old.image_thumb_path then
            new.catalog_updated_at := clock_timestamp();
          end if;
          return new;
        end $$;
        create trigger trg_products_catalog_touch before update on products
          for each row execute function products_catalog_touch();

        create function products_approval_guard() returns trigger language plpgsql as $$
        begin
          if new.approval_status is distinct from old.approval_status and old.approval_status <> 'Pending' then
            raise exception 'products.approval_status chỉ được đổi khi đang Pending';
          end if;
          return new;
        end $$;
        create trigger trg_products_approval_guard before update of approval_status on products
          for each row execute function products_approval_guard();

        create function units_touch_products() returns trigger language plpgsql as $$
        begin
          update products set catalog_updated_at = clock_timestamp() where store_id = new.store_id and unit_id = new.id;
          return null;
        end $$;
        create trigger trg_units_touch_products after update of name on units
          for each row when (new.name is distinct from old.name) execute function units_touch_products();
        """;

    private const string SqlDown = """
        drop trigger trg_units_touch_products on units;
        drop function units_touch_products();
        drop trigger trg_products_approval_guard on products;
        drop function products_approval_guard();
        drop trigger trg_products_catalog_touch on products;
        drop function products_catalog_touch();
        drop index ix_products_name_trgm;
        """;

    private const string SqlDownRestoreTrgm =
        "create index ix_products_name_trgm on products using gin (f_unaccent(lower(name)) gin_trgm_ops) where not is_deleted;";
}
