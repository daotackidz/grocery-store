using GroceryStore.Api.Tests.Support;
using Npgsql;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class MigrationTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private static readonly string[] Tables =
    [
        "stores", "users", "user_stores", "refresh_tokens", "password_reset_tokens", "staff_transfers", "categories", "units",
        "products", "stock_movements", "invoices", "invoice_items", "store_counters", "audit_logs", "audit_logs_default",
    ];

    private async Task<PostgresException> Fails(string sql)
    {
        var ex = await Record.ExceptionAsync(() => Exec(sql));
        return Assert.IsType<PostgresException>(ex);
    }

    [Fact]
    public async Task All_tables_exist()
    {
        var names = (await RowsAsync("select tablename from pg_tables where schemaname = 'public'")).Select(r => (string)r["tablename"]!).ToHashSet();
        foreach (var t in Tables) Assert.Contains(t, names);
        Assert.Equal("partitioned table", await Scalar<string>("select case relkind when 'p' then 'partitioned table' else 'x' end from pg_class where relname = 'audit_logs'"));
    }

    [Fact]
    public async Task Extensions_and_unaccent_function_exist()
    {
        Assert.Equal(2, await Scalar<int>("select count(*) from pg_extension where extname in ('unaccent','pg_trgm')"));
        Assert.Equal("do uong", await Scalar<string>("select f_unaccent(lower('Đồ uống'))"));
    }

    [Fact]
    public async Task Seed_matches_doc_02()
    {
        Assert.Equal(21, await Scalar<int>("select count(*) from products"));
        Assert.Equal(20, await Scalar<int>("select count(*) from products p join stores s on s.id = p.store_id where s.store_code = 'TH01'"));
        Assert.Equal(20, await Scalar<int>("select count(*) from stock_movements where movement_type = 'Initial'")); // SP000004 hàng cân không theo dõi tồn
        Assert.Equal(6, await Scalar<int>("select count(*) from users"));
        Assert.Equal(5, await Scalar<int>("select count(*) from user_stores"));
        Assert.Equal(4, await Scalar<int>("select count(*) from categories"));
        Assert.Equal(8, await Scalar<int>("select count(*) from units"));
        Assert.Equal(21, await Scalar<int>("select sum(last_value) from store_counters"));
        Assert.Equal(0, await Scalar<int>("select count(*) from products p where p.stock_qty <> (select sum(quantity_delta) from stock_movements m where m.product_id = p.id)"));
    }

    [Fact]
    public async Task Stock_movements_are_append_only()
    {
        Assert.Contains("append-only", (await Fails("update stock_movements set qty_after = 0")).MessageText);
        Assert.Contains("append-only", (await Fails("delete from stock_movements")).MessageText);
    }

    [Fact]
    public async Task Audit_logs_are_append_only()
    {
        await Exec("insert into audit_logs (source, action, action_group, action_text, result, level, correlation_id) values ('Web','t','System','t','Failure','Error','c1')");
        Assert.Contains("append-only", (await Fails("update audit_logs set action = 'x'")).MessageText);
        Assert.Contains("append-only", (await Fails("delete from audit_logs")).MessageText);
    }

    [Fact]
    public async Task Store_code_and_product_code_are_immutable()
    {
        Assert.Contains("immutable", (await Fails("update stores set store_code = 'ZZ99' where store_code = 'TH01'")).MessageText);
        Assert.Contains("immutable", (await Fails("update products set code = 'SP123456' where code = 'SP000002'")).MessageText);
        await Exec("update stores set name = 'Tên mới' where store_code = 'TH01'");
    }

    [Fact]
    public async Task Composite_foreign_keys_block_cross_store_references()
    {
        // Sản phẩm cửa hàng A không được trỏ danh mục của cửa hàng B.
        var ex = await Fails("""
            insert into products (store_id, code, name, category_id, unit_id, sale_price)
            select a.id, 'SP000777', 'Chéo', (select id from categories where store_id = b.id limit 1),
                   (select id from units where store_id = a.id limit 1), 1000
            from stores a, stores b where a.store_code = 'TH01' and b.store_code = 'TH02'
            """);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ex.SqlState);

        // Dòng hóa đơn cửa hàng A không được trỏ sản phẩm của cửa hàng B.
        await Exec("""
            insert into invoices (store_id, invoice_no, business_date, seller_id, seller_name, payment_method, total_amount, cash_received, change_amount, client_request_id)
            select s.id, 'HD20261123-0001', current_date, (select id from users where username = 'nv1'), 'NV1', 'Transfer', 1000, 1000, 0, gen_random_uuid()
            from stores s where s.store_code = 'TH01'
            """);
        ex = await Fails("""
            insert into invoice_items (store_id, invoice_id, product_id, product_code, product_name, unit_name, unit_price, quantity, line_total)
            select a.id, (select id from invoices limit 1), (select p.id from products p where p.store_id = b.id limit 1), 'SP000001', 'x', 'gói', 1000, 1, 1000
            from stores a, stores b where a.store_code = 'TH01' and b.store_code = 'TH02'
            """);
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ex.SqlState);
    }

    [Fact]
    public async Task Unique_and_check_constraints_follow_the_design()
    {
        Assert.Equal(PostgresErrorCodes.UniqueViolation, (await Fails(
            "insert into users (username, password_hash, full_name, role, store_id) select 'NV1', 'x', 'x', 'Staff', id from stores limit 1")).SqlState);
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Fails("insert into stores (store_code, name) values ('th03', 'x')")).SqlState);
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Fails(
            "insert into users (username, password_hash, full_name, role) values ('adm', 'x', 'x', 'Admin')")).SqlState);

        // Barcode trùng trong cùng cửa hàng bị chặn; sau khi xóa mềm thì được tạo lại (docs/02 mục 3.2).
        const string insert = """
            insert into products (store_id, code, name, category_id, unit_id, sale_price, barcode)
            select p.store_id, 'SP000900', 'Trùng', p.category_id, p.unit_id, 1000, p.barcode from products p where p.code = 'SP000002' and p.barcode is not null and p.store_id = (select id from stores where store_code = 'TH01')
            """;
        Assert.Equal(PostgresErrorCodes.UniqueViolation, (await Fails(insert)).SqlState);
        await Exec("update products set is_deleted = true, deleted_at = now() where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')");
        await Exec(insert);
    }
}
