using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ScaleConfigTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private const string Path = "/api/stores/current/scale-settings";
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> AdminB() => TokenForStoreAsync("admin", "TH02");
    private Task<HttpResponseMessage> Put(string token, object body) => Send(HttpMethod.Put, Path, body, token);

    private async Task<(long Cat, long Unit)> Refs(string store) => (
        await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s limit 1", ("s", store)),
        await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Kg'", ("s", store)));

    private async Task<long> NewProduct(string token, string store, string name, int qty = 0)
    {
        var (cat, unit) = await Refs(store);
        var response = await Post("/api/products", new { name, categoryId = cat, unitId = unit, salePrice = 100000, stockQty = qty, trackStock = true }, token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private async Task<HttpResponseMessage> Update(string token, long id, string name, string? scaleCode, bool sendScale = true, string? correlationId = null)
    {
        var body = await Json(await Get($"/api/products/{id}", token));
        var dict = new Dictionary<string, object?>
        {
            ["name"] = name, ["categoryId"] = body.GetProperty("categoryId").GetInt64(), ["unitId"] = body.GetProperty("unitId").GetInt64(),
            ["salePrice"] = 100000, ["version"] = body.GetProperty("version").GetInt32(), ["trackStock"] = body.GetProperty("trackStock").GetBoolean(),
        };
        if (sendScale) dict["scaleCode"] = scaleCode;
        return await Send(HttpMethod.Put, $"/api/products/{id}", dict, token, correlationId: correlationId);
    }

    [Fact]
    public async Task Staff_cannot_read_or_change_settings_and_admin_b_only_affects_store_b()
    {
        var staff = await TokenForStoreAsync("nv2", "TH01");
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(staff, new { scaleEnabled = false, scalePrefix = "20", scalePriceUnit = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(Path, staff)).StatusCode);

        var response = await Put(await AdminB(), new { scaleEnabled = true, scalePrefix = "25", scalePriceUnit = 10 });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var read = await Json(await Get(Path, await AdminB()));
        Assert.True(read.GetProperty("scaleEnabled").GetBoolean());
        Assert.Equal("25", read.GetProperty("scalePrefix").GetString());
        Assert.Equal(10, read.GetProperty("scalePriceUnit").GetInt32());
        var a = await Json(await Get(Path, await AdminA()));
        Assert.True(a.GetProperty("scaleEnabled").GetBoolean());
        Assert.Equal("20", a.GetProperty("scalePrefix").GetString());
        Assert.Equal(1, a.GetProperty("scalePriceUnit").GetInt32());
    }

    [Theory]
    [InlineData("19", 1)]
    [InlineData("30", 1)]
    [InlineData("2", 1)]
    [InlineData("20", 5)]
    public async Task Invalid_prefix_or_unit_is_422(string prefix, int unit)
    {
        var response = await Put(await AdminA(), new { scaleEnabled = true, scalePrefix = prefix, scalePriceUnit = unit });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("20", (await Scalar<string>("select scale_prefix from stores where store_code = 'TH01'")).Trim());
    }

    [Fact]
    public async Task Config_change_is_audited_with_before_and_after()
    {
        var cid = NewCorrelationId();
        var response = await Send(HttpMethod.Put, Path, new { scaleEnabled = false, scalePrefix = "22", scalePriceUnit = 100 }, await AdminA(), correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("store.scale_config", row["action"]);
        var changes = row["changes"]!.ToString()!.Replace(" ", "");
        Assert.Contains("scale_enabled", changes);
        Assert.Contains("\"old\":\"20\"", changes);
        Assert.Contains("\"new\":\"22\"", changes);
    }

    [Theory]
    [InlineData("0012")]
    [InlineData("00a23")]
    [InlineData("001234")]
    public async Task Bad_scale_code_format_is_422(string code)
    {
        var token = await AdminA();
        var (cat, unit) = await Refs("TH01");
        var create = await Post("/api/products", new { name = "SP cân", categoryId = cat, unitId = unit, salePrice = 1000, scaleCode = code }, token);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, create.StatusCode);
        Assert.True((await Json(create)).GetProperty("errors").TryGetProperty("scaleCode", out _));
        var id = await Scalar<long>("select id from products where code = 'SP000001' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Update(token, id, "Nước suối 500ml", code)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_among_live_products_is_409_but_rejected_deleted_and_other_store_are_fine()
    {
        var token = await AdminA();
        var (cat, unit) = await Refs("TH01");
        var dup = await Post("/api/products", new { name = "Heo khác", categoryId = cat, unitId = unit, salePrice = 1000, scaleCode = "00123" }, token);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Contains("Thịt heo", (await Json(dup)).GetProperty("detail").GetString());

        // SP000006 đã Rejected nên không còn tính là live: dùng lại mã được
        await Exec("update products set track_stock = false, scale_code = '00555' where code = 'SP000006' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/products", new { name = "Cân 555", categoryId = cat, unitId = unit, salePrice = 1000, scaleCode = "00555" }, token)).StatusCode);

        var heo = await Scalar<long>("select id from products where scale_code = '00123'");
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/products/{heo}", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/products", new { name = "Heo mới", categoryId = cat, unitId = unit, salePrice = 1000, scaleCode = "00123" }, token)).StatusCode);

        var (catB, unitB) = await Refs("TH02");
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/products", new { name = "Heo B", categoryId = catB, unitId = unitB, salePrice = 1000, scaleCode = "00123" }, await AdminB())).StatusCode);
    }

    [Fact]
    public async Task Create_with_scale_code_turns_tracking_off_with_zero_stock()
    {
        var (cat, unit) = await Refs("TH01");
        var response = await Post("/api/products", new { name = "Cá hồi", categoryId = cat, unitId = unit, salePrice = 1000, stockQty = 9, trackStock = true, scaleCode = "00888" }, await AdminA());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = (await Json(response)).GetProperty("product");
        Assert.False(product.GetProperty("trackStock").GetBoolean());
        Assert.Equal(0, product.GetProperty("stockQty").GetInt32());
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id = @p", ("p", product.GetProperty("id").GetInt64())));
    }

    [Fact]
    public async Task Assigning_code_to_tracked_product_turns_tracking_off_with_adjust_to_zero()
    {
        var token = await AdminA();
        var id = await NewProduct(token, "TH01", "Cá thu", qty: 7);
        var cid = NewCorrelationId();
        var response = await Update(token, id, "Cá thu", "00777", correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var product = (await Json(response)).GetProperty("product");
        Assert.False(product.GetProperty("trackStock").GetBoolean());
        Assert.Equal("00777", product.GetProperty("scaleCode").GetString());
        Assert.Equal(0, product.GetProperty("stockQty").GetInt32());

        var moves = await RowsAsync("select quantity_delta, qty_before, qty_after, movement_type from stock_movements where product_id = @p order by id", ("p", id));
        Assert.Equal(2, moves.Count);
        Assert.Equal("Adjust", moves[1]["movement_type"]);
        Assert.Equal(-7, moves[1]["quantity_delta"]);
        Assert.Equal(0, moves.Sum(m => (int)m["quantity_delta"]!));
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Contains("scale_code", audit["changes"]!.ToString());
    }

    [Fact]
    public async Task Code_is_kept_when_not_sent_changed_with_audit_and_cleared_with_null()
    {
        var token = await AdminA();
        var id = await Scalar<long>("select id from products where scale_code = '00123'");
        Assert.Equal(HttpStatusCode.OK, (await Update(token, id, "Thịt heo 2", null, sendScale: false)).StatusCode);
        Assert.Equal("00123", await Scalar<string>("select scale_code from products where id = @i", ("i", id)));

        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.OK, (await Update(token, id, "Thịt heo 2", "00124", correlationId: cid)).StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Contains("00124", row["changes"]!.ToString());

        Assert.Equal(HttpStatusCode.OK, (await Update(token, id, "Thịt heo 2", null)).StatusCode);
        Assert.Null(await Scalar<string?>("select scale_code from products where id = @i", ("i", id)));
    }
}
