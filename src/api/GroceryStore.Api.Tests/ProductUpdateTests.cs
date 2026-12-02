using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductUpdateTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> AdminB() => TokenForStoreAsync("admin", "TH02");

    private async Task<JsonElement> Current(long id) => await Json(await Get($"/api/products/{id}", await AdminA()));

    /// <summary>PUT với dữ liệu hiện tại của sản phẩm, ghi đè các trường truyền vào.</summary>
    private async Task<HttpResponseMessage> Put(string token, long id, string? name = null, decimal? price = null, bool? track = null, int? stock = null,
        int? version = null, string? code = null, long? categoryId = null, string? cid = null)
    {
        var p = await Current(id);
        return await Send(HttpMethod.Put, $"/api/products/{id}", new
        {
            code,
            name = name ?? p.GetProperty("name").GetString(),
            categoryId = categoryId ?? p.GetProperty("categoryId").GetInt64(),
            unitId = p.GetProperty("unitId").GetInt64(),
            salePrice = price ?? p.GetProperty("salePrice").GetDecimal(),
            costPrice = p.TryGetProperty("costPrice", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetDecimal() : (decimal?)null,
            barcode = p.GetProperty("barcode").GetString(),
            trackStock = track,
            stockQty = stock,
            version = version ?? p.GetProperty("version").GetInt32(),
        }, token, correlationId: cid);
    }

    private async Task<long> NewProduct(string token, string name, int qty, string store = "TH01", string? barcode = null)
    {
        var category = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = 'Đồ uống'", ("s", store));
        var unit = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Chai'", ("s", store));
        var response = await Post("/api/products", new { name, categoryId = category, unitId = unit, salePrice = 5000, costPrice = 3000, stockQty = qty, barcode, trackStock = true }, token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private Task<long> Stock(long id) => Scalar<long>("select stock_qty from products where id = @i", ("i", id));

    [Fact]
    public async Task Update_changes_info_bumps_version_keeps_stock_and_audits_the_price_change()
    {
        var a = await AdminA();
        var cid = NewCorrelationId();
        var response = await Put(a, 1, name: "Nước suối 1L", price: 6000, cid: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await Json(response)).GetProperty("product");
        Assert.Equal("Nước suối 1L", body.GetProperty("name").GetString());
        Assert.Equal(6000, body.GetProperty("salePrice").GetDecimal());
        Assert.Equal(2, body.GetProperty("version").GetInt32());
        Assert.Equal(100, body.GetProperty("stockQty").GetInt32());
        Assert.Equal(3500, body.GetProperty("costPrice").GetDecimal());

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("catalog.product_update", row["action"]);
        var changes = JsonDocument.Parse((string)row["changes"]!).RootElement;
        Assert.Equal(5000, changes.GetProperty("sale_price").GetProperty("old").GetDecimal());
        Assert.Equal(6000, changes.GetProperty("sale_price").GetProperty("new").GetDecimal());
        Assert.Equal(1, await Scalar<long>("select count(*) from stock_movements where product_id = 1")); // chỉ dòng Initial của seed
    }

    [Fact]
    public async Task Stale_version_and_code_change_are_rejected()
    {
        var a = await AdminA();
        var stale = await Put(a, 1, name: "Cũ", version: 7);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("VERSION_CONFLICT", (await Problem(stale)).Code);
        var code = await Put(a, 1, name: "Đổi mã", code: "SP999999");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, code.StatusCode);
        Assert.Contains("code", (await Problem(code)).Errors!.Keys);
        Assert.Equal("Nước suối 500ml", await Scalar<string>("select name from products where id = 1"));
        Assert.Equal(HttpStatusCode.OK, (await Put(a, 1, name: "Giữ mã", code: "sp000001")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Send(HttpMethod.Put, "/api/products/1", new { name = "X", categoryId = 1, unitId = 1, salePrice = 1 }, a)).StatusCode); // thiếu version
    }

    [Fact]
    public async Task Two_parallel_puts_with_the_same_version_succeed_once()
    {
        var a = await AdminA();
        var results = await Task.WhenAll(Put(a, 2, name: "Song song 1", version: 1), Put(a, 2, name: "Song song 2", version: 1));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(2, await Scalar<long>("select version from products where id = 2"));
    }

    [Fact]
    public async Task Put_running_alongside_direct_stock_decrements_does_not_overwrite_stock()
    {
        var a = await AdminA();
        var decrements = Enumerable.Range(0, 20).Select(_ => Exec("update products set stock_qty = stock_qty - 1 where id = 1"));
        var put = Put(a, 1, name: "Song song với trừ tồn");
        await Task.WhenAll(decrements.Append(put));
        Assert.Equal(HttpStatusCode.OK, (await put).StatusCode);
        Assert.Equal(80, await Stock(1));
    }

    [Fact]
    public async Task Toggling_track_stock_writes_Adjust_rows_and_keeps_stock_equal_to_the_ledger()
    {
        var a = await AdminA();
        var id = await NewProduct(a, "Theo dõi", 7);

        var off = await Put(a, id, track: false);
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.Equal(0, await Stock(id));
        var adjust = (await RowsAsync("select * from stock_movements where product_id = @p and movement_type = 'Adjust' order by id", ("p", id))).Single();
        Assert.Equal(-7, adjust["quantity_delta"]);
        Assert.Equal(7, adjust["qty_before"]);
        Assert.Equal(0, adjust["qty_after"]);
        Assert.Equal("Tắt theo dõi tồn", adjust["reason"]);

        // Sửa khi tắt theo dõi: stockQty bị bỏ qua, không thêm dòng sổ.
        Assert.Equal(HttpStatusCode.OK, (await Put(a, id, track: false, stock: 99)).StatusCode);
        Assert.Equal(0, await Stock(id));

        Assert.Equal(HttpStatusCode.OK, (await Put(a, id, track: true, stock: 4)).StatusCode);
        Assert.Equal(4, await Stock(id));
        var on = (await RowsAsync("select * from stock_movements where product_id = @p order by id desc limit 1", ("p", id))).Single();
        Assert.Equal("Adjust", on["movement_type"]);
        Assert.Equal(4, on["quantity_delta"]);
        Assert.Equal("Bật theo dõi tồn", on["reason"]);
        Assert.Equal(3, await Scalar<long>("select count(*) from stock_movements where product_id = @p", ("p", id)));
        Assert.Equal(4, await Scalar<long>("select sum(quantity_delta) from stock_movements where product_id = @p", ("p", id)));

        // Đang theo dõi thì stockQty gửi lên không đổi tồn (Q-07); tồn 0 thì tắt/bật không có dòng sổ.
        Assert.Equal(HttpStatusCode.OK, (await Put(a, id, track: true, stock: 500)).StatusCode);
        Assert.Equal(4, await Stock(id));
        var empty = await NewProduct(a, "Tồn không", 0);
        await Put(a, empty, track: false);
        await Put(a, empty, track: true);
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id = @p", ("p", empty)));
    }

    [Fact]
    public async Task Staff_with_flag_on_can_edit_without_losing_the_cost_price()
    {
        var staff = await TokenForStoreAsync("nv2", "TH01");
        var current = await Json(await Get("/api/products/1", staff));
        Assert.False(current.TryGetProperty("costPrice", out _));
        var response = await Put(staff, 1, name: "Nhân viên sửa", price: 5500);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await Json(response)).GetProperty("product").TryGetProperty("costPrice", out _));
        Assert.Equal(3500, await Scalar<long>("select cost_price from products where id = 1"));
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(await TokenForStoreAsync("nv1", "TH01"), 1, name: "Cờ tắt")).StatusCode);
    }

    [Fact]
    public async Task Cross_store_put_and_delete_are_404_and_foreign_category_is_rejected()
    {
        var a = await AdminA();
        var bProduct = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var bBefore = await Scalar<string>("select name from products where id = @i", ("i", bProduct));
        var bBody = new { name = "Hack", categoryId = 1, unitId = 1, salePrice = 1, version = 1 };
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/api/products/{bProduct}", bBody, a, correlationId: cid)).StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/products/{bProduct}", null, a)).StatusCode);
        Assert.Equal(bBefore, await Scalar<string>("select name from products where id = @i", ("i", bProduct)));
        Assert.Equal(0, await Scalar<long>("select count(*) from products where is_deleted"));

        var foreign = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH02' limit 1");
        var response = await Put(a, 1, categoryId: foreign);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("categoryId", (await Problem(response)).Errors!.Keys);
        Assert.Equal(HttpStatusCode.Forbidden, (await Put(await TokenForStoreAsync("admin2", "TH02"), 1)).StatusCode);
    }

    [Fact]
    public async Task Delete_is_soft_admin_only_and_frees_the_barcode()
    {
        var a = await AdminA();
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, "/api/products/2", null, await TokenForStoreAsync("nv2", "TH01"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, "/api/products/2", null, a, correlationId: cid)).StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("catalog.product_delete", row["action"]);
        Assert.Equal("Success", row["result"]);

        Assert.Equal(HttpStatusCode.NotFound, (await Get("/api/products/2", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, "/api/products/2", null, a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, "/api/products/2", new { name = "X", categoryId = 1, unitId = 1, salePrice = 1, version = 1 }, a)).StatusCode);
        var list = await Json(await Get("/api/products?pageSize=100", a));
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetInt64() == 2);
        Assert.Equal(1, await Scalar<long>("select count(*) from products where id = 2 and is_deleted and deleted_by is not null and deleted_at is not null"));
        Assert.Equal(1, await Scalar<long>("select count(*) from stock_movements where product_id = 2"));

        var created = await NewProduct(a, "Mì tạo lại", 1, barcode: "8934563138164");
        Assert.True(created > 20);
    }

    [Fact]
    public async Task Admin_put_without_cost_price_keeps_it_and_explicit_null_clears_it()
    {
        var a = await AdminA();
        var absent = new { name = "Không gửi giá nhập", categoryId = 1, unitId = 1, salePrice = 5000, version = 1 };
        var first = await Send(HttpMethod.Put, "/api/products/1", absent, a);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(3500, await Scalar<long>("select cost_price from products where id = 1"));

        var cleared = await Send(HttpMethod.Put, "/api/products/1", new { name = "Xóa giá nhập", categoryId = 1, unitId = 1, salePrice = 5000, costPrice = (decimal?)null, version = 2 }, a);
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(0, await Scalar<long>("select count(*) from products where id = 1 and cost_price is not null"));

        var bad = await Send(HttpMethod.Put, "/api/products/1", new { name = "X", categoryId = 1, unitId = 1, salePrice = 5000, costPrice = -1, version = 3 }, a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, "/api/products/1", new { name = "Y", categoryId = 1, unitId = 1, salePrice = 5000, costPrice = 4000, version = 3 }, a)).StatusCode);
        Assert.Equal(4000, await Scalar<long>("select cost_price from products where id = 1"));
    }
}
