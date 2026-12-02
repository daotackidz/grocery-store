using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductExpiryTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> Admin() => TokenForStoreAsync("admin", "TH01");

    private async Task<long> NewProduct(string token, object? expiry = null, bool sendExpiry = false)
    {
        var category = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'");
        var unit = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'Chai'");
        var body = new Dictionary<string, object?> { ["name"] = "Sữa HSD " + Guid.NewGuid().ToString("N")[..6], ["categoryId"] = category, ["unitId"] = unit, ["salePrice"] = 5000 };
        if (sendExpiry) body["expiryDate"] = expiry;
        var r = await Post("/api/products", body, token);
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Json(r)).GetProperty("product").GetProperty("id").GetInt64();
    }

    /// <summary>PUT dữ liệu hiện tại; expiry chỉ được gửi khi sendExpiry = true (mô phỏng app cũ không có khóa).</summary>
    private async Task<HttpResponseMessage> Put(string token, long id, object? expiry = null, bool sendExpiry = false)
    {
        var p = await Json(await Get($"/api/products/{id}", token));
        var body = new Dictionary<string, object?>
        {
            ["name"] = p.GetProperty("name").GetString(), ["categoryId"] = p.GetProperty("categoryId").GetInt64(), ["unitId"] = p.GetProperty("unitId").GetInt64(),
            ["salePrice"] = p.GetProperty("salePrice").GetDecimal(), ["barcode"] = p.GetProperty("barcode").GetString(), ["version"] = p.GetProperty("version").GetInt32(),
        };
        if (sendExpiry) body["expiryDate"] = expiry;
        return await Send(HttpMethod.Put, $"/api/products/{id}", body, token);
    }

    private async Task<string?> Expiry(string token, long id) => (await Json(await Get($"/api/products/{id}", token))).GetProperty("expiryDate").GetString();
    private Task<string?> DbExpiry(long id) => Scalar<string?>("select expiry_date::text from products where id = @i", ("i", id));

    [Fact]
    public async Task Create_without_expiry_is_null_and_with_expiry_is_stored_as_plain_date()
    {
        var a = await Admin();
        var none = await NewProduct(a);
        Assert.Null(await Expiry(a, none));
        Assert.Null(await DbExpiry(none));
        var set = await NewProduct(a, "2026-12-01", true);
        Assert.Equal("2026-12-01", await Expiry(a, set));
        Assert.Equal("2026-12-01", await DbExpiry(set));
    }

    [Fact]
    public async Task Put_missing_key_keeps_null_clears_and_sets()
    {
        var a = await Admin();
        var id = await NewProduct(a, "2026-12-01", true);
        Assert.Equal(HttpStatusCode.OK, (await Put(a, id)).StatusCode);
        Assert.Equal("2026-12-01", await DbExpiry(id));

        var changed = await Put(a, id, "2026-12-31", true);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal("2026-12-31", (await Json(changed)).GetProperty("product").GetProperty("expiryDate").GetString());
        Assert.Equal("2026-12-31", await DbExpiry(id));

        Assert.Equal(HttpStatusCode.OK, (await Put(a, id, null, true)).StatusCode);
        Assert.Null(await DbExpiry(id));
        Assert.Equal(JsonValueKind.Null, (await Json(await Get($"/api/products/{id}", a))).GetProperty("expiryDate").ValueKind);
    }

    [Theory]
    [InlineData("2026-02-31")]
    [InlineData("abc")]
    [InlineData("1999-12-31")]
    [InlineData("2100-01-01")]
    [InlineData("2026-1-5")]
    public async Task Invalid_expiry_is_422_and_db_unchanged(string value)
    {
        var a = await Admin();
        var id = await NewProduct(a, "2026-12-01", true);
        var r = await Put(a, id, value, true);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var problem = await Problem(r);
        Assert.Equal("Hạn sử dụng không hợp lệ.", problem.Errors!["expiryDate"][0]);
        Assert.Equal("2026-12-01", await DbExpiry(id));

        var before = await Scalar<long>("select count(*) from products");
        var create = await Post("/api/products", new { name = "X", categoryId = 1, unitId = 1, salePrice = 1, expiryDate = value }, a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, create.StatusCode);
        Assert.Equal(before, await Scalar<long>("select count(*) from products"));
    }

    [Fact]
    public async Task Past_dates_and_range_bounds_are_accepted()
    {
        var a = await Admin();
        Assert.Equal("2000-01-01", await Expiry(a, await NewProduct(a, "2000-01-01", true)));
        Assert.Equal("2099-12-31", await Expiry(a, await NewProduct(a, "2099-12-31", true)));
    }

    [Fact]
    public async Task Staff_with_flag_on_edits_expiry_of_approved_product_and_flag_off_is_403()
    {
        var a = await Admin();
        var id = await NewProduct(a);
        var staff = await TokenForStoreAsync("nv2", "TH01");
        Assert.Equal(HttpStatusCode.OK, (await Put(staff, id, "2026-12-01", true)).StatusCode);
        Assert.Equal("2026-12-01", await DbExpiry(id));
        Assert.Equal("Approved", await Scalar<string>("select approval_status from products where id = @i", ("i", id)));
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(await TokenForStoreAsync("nv1", "TH01"), id, "2026-12-05", true)).StatusCode);
        Assert.Equal("2026-12-01", await DbExpiry(id));
    }

    [Fact]
    public async Task Staff_created_product_keeps_expiry_and_stays_pending()
    {
        var staff = await TokenForStoreAsync("nv2", "TH01");
        var id = await NewProduct(staff, "2026-12-31", true);
        Assert.Equal("Pending", await Scalar<string>("select approval_status from products where id = @i", ("i", id)));
        Assert.Equal("2026-12-31", await DbExpiry(id));
        var mine = await Json(await Get("/api/products/mine", staff));
        Assert.Equal("2026-12-31", mine.GetProperty("items").EnumerateArray().First(x => x.GetProperty("id").GetInt64() == id).GetProperty("expiryDate").GetString());
    }

    [Fact]
    public async Task Lookup_and_catalog_sync_return_expiry_and_change_bumps_sync_marker()
    {
        var a = await Admin();
        var id = await NewProduct(a);
        var code = await Scalar<string>("select code from products where id = @i", ("i", id));
        await Task.Delay(50);
        var since = DateTime.UtcNow.ToString("O");
        await Task.Delay(50);
        Assert.Equal(HttpStatusCode.OK, (await Put(a, id, "2026-12-01", true)).StatusCode);

        var lookup = await Json(await Get($"/api/products/lookup?q={code}", a));
        Assert.Equal("2026-12-01", lookup.GetProperty("expiryDate").GetString());
        var sync = await Json(await Get($"/api/catalog/sync?since={Uri.EscapeDataString(since)}", await TokenForStoreAsync("nv1", "TH01")));
        var item = sync.GetProperty("upserts").EnumerateArray().Single(x => x.GetProperty("id").GetInt64() == id);
        Assert.Equal("2026-12-01", item.GetProperty("expiryDate").GetString());

        // Lưu lại cùng giá trị thì không đổi mốc đồng bộ (trigger).
        var marker = await Scalar<DateTime>("select catalog_updated_at from products where id = @i", ("i", id));
        await Exec("update products set expiry_date = date '2026-12-01' where id = @i", ("i", id));
        Assert.Equal(marker, await Scalar<DateTime>("select catalog_updated_at from products where id = @i", ("i", id)));
        await Exec("update products set expiry_date = null where id = @i", ("i", id));
        Assert.True(await Scalar<DateTime>("select catalog_updated_at from products where id = @i", ("i", id)) > marker);
    }

    [Fact]
    public async Task Audit_has_one_success_row_with_expiry_diff_and_cross_store_put_is_404()
    {
        var a = await Admin();
        var id = await NewProduct(a, "2026-12-01", true);
        var cid = NewCorrelationId();
        var p = await Json(await Get($"/api/products/{id}", a));
        var r = await Send(HttpMethod.Put, $"/api/products/{id}", new
        {
            name = p.GetProperty("name").GetString(), categoryId = p.GetProperty("categoryId").GetInt64(), unitId = p.GetProperty("unitId").GetInt64(),
            salePrice = 5000, version = p.GetProperty("version").GetInt32(), expiryDate = "2026-12-15",
        }, a, correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Success", row["result"]);
        Assert.Equal("2026-12-01", await Scalar<string>("select changes->'expiry_date'->>'old' from audit_logs where correlation_id = @c", ("c", cid)));
        Assert.Equal("2026-12-15", await Scalar<string>("select changes->'expiry_date'->>'new' from audit_logs where correlation_id = @c", ("c", cid)));

        var other = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var before = await DbExpiry(other);
        var cross = await Send(HttpMethod.Put, $"/api/products/{other}", new { name = "X", categoryId = 1, unitId = 1, salePrice = 1, version = 1, expiryDate = "2026-12-01" }, a);
        Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        Assert.Equal(before, await DbExpiry(other));
    }

    [Fact]
    public async Task Db_constraint_blocks_out_of_range_dates()
    {
        var a = await Admin();
        var id = await NewProduct(a);
        await Assert.ThrowsAnyAsync<Exception>(() => Exec("update products set expiry_date = date '1999-12-31' where id = @i", ("i", id)));
        await Assert.ThrowsAnyAsync<Exception>(() => Exec("update products set expiry_date = date '2100-01-01' where id = @i", ("i", id)));
    }
}
