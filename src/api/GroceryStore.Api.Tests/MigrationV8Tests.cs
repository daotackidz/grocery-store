using GroceryStore.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace GroceryStore.Api.Tests;

/// <summary>Migration AddApprovalScaleImageSync, 6 ca của docs/02 mục 9b bước 8.</summary>
[Collection("pg")]
public class MigrationV8Tests(PostgresFixture pg) : ApiTestBase(pg)
{
    private const string AddProduct = """
        insert into products (store_id, code, name, category_id, unit_id, sale_price, track_stock, scale_code, approval_status, reviewed_by, reviewed_at, reject_reason)
        select s.id, @code, 'Hàng cân', (select id from categories where store_id = s.id limit 1), (select id from units where store_id = s.id and name = 'Kg'),
               1000, false, @scale, @st,
               case when @st = 'Rejected' then (select id from users where username = 'admin') end,
               case when @st = 'Rejected' then now() end,
               case when @st = 'Rejected' then 'Sai giá' end
        from stores s where s.store_code = 'TH01'
        """;

    private async Task<PostgresException> Fails(string sql, params (string, object?)[] args)
    {
        var ex = await Record.ExceptionAsync(() => Exec(sql, args));
        return Assert.IsType<PostgresException>(ex);
    }

    private Task Add(string code, string? scale, string status = "Approved") =>
        Exec(AddProduct, ("code", code), ("scale", scale), ("st", status));

    [Fact]
    public async Task Legacy_rows_become_approved_and_live_after_upgrade()
    {
        await using var db = await NewDbAsync();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261123165440_InitialCreate"); // Down về trạng thái trước vòng 8
        await Exec("""
            insert into stores (store_code, name) values ('OLD1', 'Cũ');
            insert into categories (store_id, name) select id, 'c' from stores where store_code = 'OLD1';
            insert into units (store_id, name) select id, 'u' from stores where store_code = 'OLD1';
            insert into products (store_id, code, name, category_id, unit_id, sale_price)
            select s.id, 'SP000001', 'Cũ', (select id from categories where store_id = s.id), (select id from units where store_id = s.id), 1000 from stores s where s.store_code = 'OLD1'
            """);
        await migrator.MigrateAsync();
        Assert.Equal("Approved", await Scalar<string>("select approval_status from products p join stores s on s.id = p.store_id where s.store_code = 'OLD1'"));
        Assert.True(await Scalar<bool>("select is_live from products p join stores s on s.id = p.store_id where s.store_code = 'OLD1'"));
        Assert.Equal("20", (await Scalar<string>("select scale_prefix from stores where store_code = 'OLD1'")).Trim());
        Assert.False(await Scalar<bool>("select scale_enabled from stores where store_code = 'OLD1'"));
    }

    [Fact]
    public async Task Scale_code_is_unique_only_among_live_products()
    {
        await Add("SP000901", "55555");
        Assert.Equal(PostgresErrorCodes.UniqueViolation, (await Fails(AddProduct, ("code", "SP000902"), ("scale", "55555"), ("st", "Approved"))).SqlState);
        // Hàng Rejected hoặc đã xóa mềm giải phóng mã cân.
        await Exec("update products set is_deleted = true, deleted_at = now() where code = 'SP000901'");
        await Add("SP000902", "55555");
        await Add("SP000903", "55555", "Rejected");
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Fails(AddProduct, ("code", "SP000904"), ("scale", "5555"), ("st", "Approved"))).SqlState);
    }

    [Fact]
    public async Task Approved_and_rejected_cannot_change_status()
    {
        await Add("SP000910", null, "Rejected");
        await Add("SP000911", null);
        Assert.Contains("Pending", (await Fails("update products set approval_status = 'Approved' where code = 'SP000910'")).MessageText);
        Assert.Contains("Pending", (await Fails("update products set approval_status = 'Rejected', reviewed_by = 1, reviewed_at = now(), reject_reason = 'x' where code = 'SP000911'")).MessageText);
        // Seed có sẵn SP000005 Pending: chuyển được một lần.
        await Exec("update products set approval_status = 'Approved', reviewed_by = (select id from users where username = 'admin'), reviewed_at = now() where code = 'SP000005'");
        Assert.Contains("Pending", (await Fails("update products set approval_status = 'Pending', reviewed_by = null, reviewed_at = null where code = 'SP000005'")).MessageText);
    }

    [Fact]
    public async Task Catalog_updated_at_changes_only_for_catalog_fields()
    {
        const string stamp = "select catalog_updated_at from products where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')";
        var t0 = await Scalar<DateTime>(stamp);
        await Exec("update products set stock_qty = stock_qty - 1, cost_price = 1, version = version + 1 where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.Equal(t0, await Scalar<DateTime>(stamp));
        await Exec("update products set sale_price = sale_price + 500 where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.True(await Scalar<DateTime>(stamp) > t0);
    }

    [Fact]
    public async Task Renaming_unit_touches_its_products()
    {
        const string stamp = "select catalog_updated_at from products where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')";
        var t0 = await Scalar<DateTime>(stamp);
        await Exec("update units set name = 'gói mới' where name = 'Gói' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.True(await Scalar<DateTime>(stamp) > t0);
    }

    [Fact]
    public async Task Scale_product_cannot_track_stock()
    {
        var ex = await Fails("update products set track_stock = true where code = 'SP000004' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
        Assert.Equal(PostgresErrorCodes.CheckViolation, (await Fails("""
            update products set scale_code = '12345' where code = 'SP000002' and store_id = (select id from stores where store_code = 'TH01')
            """)).SqlState);
    }
}
