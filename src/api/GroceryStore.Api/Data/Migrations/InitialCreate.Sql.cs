namespace GroceryStore.Api.Data.Migrations;

// Phần SQL thô EF không mô tả được: extension, hàm, chỉ mục dạng hàm/trigram, trigger bất biến, partition audit_logs (docs/02 mục 0, 2-4, 8b).
public partial class InitialCreate
{
    private const string SqlBeforeTables = """
        create extension if not exists unaccent;
        create extension if not exists pg_trgm;

        create function f_unaccent(text) returns text language sql immutable parallel safe strict
        as $$ select public.unaccent('public.unaccent', $1) $$;

        create function trg_append_only() returns trigger language plpgsql as $$
        begin
          raise exception '% is append-only', tg_table_name;
        end $$;

        create function trg_immutable_column() returns trigger language plpgsql as $$
        begin
          if to_jsonb(new) ->> tg_argv[0] is distinct from to_jsonb(old) ->> tg_argv[0] then
            raise exception '%.% is immutable', tg_table_name, tg_argv[0];
          end if;
          return new;
        end $$;
        """;

    private const string SqlAfterTables = """
        create unique index uq_stores_store_code on stores (lower(store_code));
        create unique index uq_users_username on users (lower(username));
        create unique index uq_users_email on users (lower(email)) where email is not null;
        create unique index uq_categories_name on categories (store_id, lower(btrim(name))) where not is_deleted;
        create unique index uq_units_name on units (store_id, lower(btrim(name))) where not is_deleted;
        create index ix_products_name_trgm on products using gin (f_unaccent(lower(name)) gin_trgm_ops) where not is_deleted;

        create trigger stores_store_code_immutable before update on stores
          for each row execute function trg_immutable_column('store_code');
        create trigger products_code_immutable before update on products
          for each row execute function trg_immutable_column('code');
        create trigger stock_movements_append_only before update or delete on stock_movements
          for each row execute function trg_append_only();

        create table audit_logs (
          id bigint generated always as identity, created_at timestamptz not null default now(),
          user_id bigint, username varchar(50), user_role varchar(20), store_id bigint,
          source varchar(5) not null check (source in ('Web','App')), ip inet, user_agent varchar(300),
          action varchar(60) not null,
          action_group varchar(15) not null check (action_group in ('Auth','Account','Staff','Store','Catalog','Invoice','Stock','Security','System')),
          action_text varchar(200) not null, entity_type varchar(40), entity_id varchar(40),
          result varchar(7) not null check (result in ('Success','Failure')),
          level varchar(7) not null check (level in ('Info','Warning','Error')),
          http_status smallint, error_code varchar(60), message varchar(500), changes jsonb,
          correlation_id varchar(64) not null, http_method varchar(10), path varchar(300), duration_ms integer,
          check (result = 'Success' or level <> 'Info'),
          primary key (id, created_at)) partition by range (created_at);
        create table audit_logs_default partition of audit_logs default;
        create trigger audit_logs_append_only before update or delete on audit_logs
          for each row execute function trg_append_only();

        create index ix_audit_store_time on audit_logs (store_id, created_at desc, id desc);
        create index ix_audit_store_group on audit_logs (store_id, action_group, created_at desc);
        create index ix_audit_store_fail on audit_logs (store_id, created_at desc) where result = 'Failure';
        create index ix_audit_user on audit_logs (lower(username), created_at desc);
        create index ix_audit_entity on audit_logs (store_id, entity_type, entity_id, created_at desc);
        create index ix_audit_sys on audit_logs (created_at desc) where store_id is null or action_group in ('Security','System');
        create index ix_audit_corr on audit_logs (correlation_id);
        """;

    private const string SqlDownBefore = "drop table if exists audit_logs;";

    private const string SqlDownAfter = """
        drop function if exists trg_immutable_column();
        drop function if exists trg_append_only();
        drop function if exists f_unaccent(text);
        """;
}
