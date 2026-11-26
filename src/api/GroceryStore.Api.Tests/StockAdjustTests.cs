using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StockAdjustTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");

    private async Task<long> NewProduct(string name, int qty = 7, string store = "TH01", bool track = true)
    {
        var token = await TokenForStoreAsync("admin", store);
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = 'Đồ uống'", ("s", store));
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Chai'", ("s", store));
        var created = await Post("/api/products", new { name, categoryId, unitId, salePrice = 10000, stockQty = qty, trackStock = track }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private Task<HttpResponseMessage> Adjust(long id, object body, string token, string? cid = null) =>
        Post($"/api/products/{id}/stock-adjustments", body, token, correlationId: cid);

    private Task<int> Stock(long id) => Scalar<int>("select stock_qty from products where id = @i", ("i", id));

    [Fact]
    public async Task Admin_adjusts_stock_up_and_writes_ledger_row_and_audit()
    {
        var id = await NewProduct("Điều chỉnh A", 7);
        var cid = NewCorrelationId();
        var response = await Adjust(id, new { newQty = 10, reason = "  Kiểm kê lại  " }, await AdminA(), cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(7, body.GetProperty("qtyBefore").GetInt32());
        Assert.Equal(10, body.GetProperty("qtyAfter").GetInt32());
        Assert.Equal(3, body.GetProperty("quantityDelta").GetInt32());

        Assert.Equal(10, await Stock(id));
        var rows = await RowsAsync("select * from stock_movements where product_id = @p and movement_type = 'Adjust'", ("p", id));
        var m = Assert.Single(rows);
        Assert.Equal(3, m["quantity_delta"]);
        Assert.Equal(7, m["qty_before"]);
        Assert.Equal(10, m["qty_after"]);
        Assert.Equal("Kiểm kê lại", m["reason"]);
        Assert.Equal(await Scalar<long>("select id from users where username = 'admin'"), m["created_by"]);

        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("stock.adjust", audit["action"]);
        Assert.Equal("Stock", audit["action_group"]);
        Assert.Equal("Success", audit["result"]);
        Assert.Equal(id.ToString(), audit["entity_id"]);
        Assert.Contains("stock_qty", (string)audit["changes"]!);
    }

    [Fact]
    public async Task Adjust_down_to_zero_is_allowed()
    {
        var id = await NewProduct("Về không", 4);
        Assert.Equal(HttpStatusCode.OK, (await Adjust(id, new { newQty = 0, reason = "Hỏng" }, await AdminA())).StatusCode);
        Assert.Equal(0, await Stock(id));
        Assert.Equal(-4, await Scalar<int>("select quantity_delta from stock_movements where product_id = @p and movement_type = 'Adjust'", ("p", id)));
    }

    [Fact]
    public async Task Same_quantity_is_rejected_without_ledger_row()
    {
        var id = await NewProduct("Không đổi", 7);
        var cid = NewCorrelationId();
        var response = await Adjust(id, new { newQty = 7, reason = "Thử" }, await AdminA(), cid);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var p = await Problem(response);
        Assert.Equal("Tồn không thay đổi.", p.Errors!["newQty"][0]);
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id = @p and movement_type = 'Adjust'", ("p", id)));
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", audit["result"]);
        Assert.Equal("stock.adjust", audit["action"]);
    }

    [Theory]
    [InlineData("{\"reason\":\"x\"}", "newQty")]
    [InlineData("{\"newQty\":-1,\"reason\":\"x\"}", "newQty")]
    [InlineData("{\"newQty\":1000000,\"reason\":\"x\"}", "newQty")]
    [InlineData("{\"newQty\":5}", "reason")]
    [InlineData("{\"newQty\":5,\"reason\":\"   \"}", "reason")]
    public async Task Invalid_bodies_are_rejected_with_422(string json, string field)
    {
        var id = await NewProduct("Sai dữ liệu", 7);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/products/{id}/stock-adjustments") { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        request.Headers.Add("X-Client", "Web");
        request.Headers.Authorization = new("Bearer", await AdminA());
        var response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.True((await Problem(response)).Errors!.ContainsKey(field));
        Assert.Equal(7, await Stock(id));
    }

    [Fact]
    public async Task Non_integer_quantity_is_a_client_error_and_changes_nothing()
    {
        var id = await NewProduct("Số lẻ", 7);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/products/{id}/stock-adjustments") { Content = new StringContent("{\"newQty\":3.5,\"reason\":\"x\"}", System.Text.Encoding.UTF8, "application/json") };
        request.Headers.Add("X-Client", "Web");
        request.Headers.Authorization = new("Bearer", await AdminA());
        var response = await Client.SendAsync(request);
        Assert.True((int)response.StatusCode is 400 or 422);
        Assert.Equal(7, await Stock(id));
    }

    [Fact]
    public async Task Staff_is_forbidden_even_with_product_permission_and_the_call_is_audited()
    {
        var id = await NewProduct("Staff cấm", 7);
        var cid = NewCorrelationId();
        var response = await Adjust(id, new { newQty = 9, reason = "x" }, await TokenForStoreAsync("nv2", "TH01"), cid);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("FORBIDDEN", (await Problem(response)).Code);
        Assert.Equal(7, await Stock(id));
        var audit = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", audit["action_group"]);
    }

    [Fact]
    public async Task Unknown_other_store_and_untracked_products_are_rejected()
    {
        var other = await NewProduct("Của B", 7, "TH02");
        var cid = NewCorrelationId();
        var cross = await Adjust(other, new { newQty = 9, reason = "x" }, await AdminA(), cid);
        Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        Assert.Equal(7, await Stock(other));
        Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);

        Assert.Equal(HttpStatusCode.NotFound, (await Adjust(999999, new { newQty = 9, reason = "x" }, await AdminA())).StatusCode);

        var untracked = await NewProduct("Không theo dõi", 0, track: false);
        var response = await Adjust(untracked, new { newQty = 5, reason = "x" }, await AdminA());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id = @p", ("p", untracked)));
    }

    [Fact]
    public async Task Adjustments_in_parallel_with_sales_keep_ledger_continuous_and_stock_equal_to_ledger()
    {
        var id = await NewProduct("Song song", 100);
        var admin = await AdminA();
        var staff = await TokenForStoreAsync("nv2", "TH01");
        var sales = Enumerable.Range(0, 20).Select(_ => Post("/api/invoices", new
        {
            clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId = id, quantity = 2, unitPrice = 10000 } },
        }, staff));
        var adjusts = Enumerable.Range(0, 10).Select(i => Adjust(id, new { newQty = 500 + i, reason = $"Kiểm kê {i}" }, admin));
        var responses = await Task.WhenAll(sales.Concat(adjusts));
        Assert.All(responses.Take(20), r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.All(responses.Skip(20), r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.UnprocessableEntity));

        var movements = await RowsAsync("select quantity_delta, qty_before, qty_after from stock_movements where product_id = @p order by id", ("p", id));
        var running = 0;
        foreach (var m in movements)
        {
            Assert.Equal(running, (int)m["qty_before"]!);
            Assert.Equal((int)m["qty_before"]! + (int)m["quantity_delta"]!, (int)m["qty_after"]!);
            running = (int)m["qty_after"]!;
        }
        Assert.Equal(running, await Stock(id));
        Assert.Equal(20, await Scalar<long>("select count(*) from stock_movements where product_id = @p and movement_type = 'Sale'", ("p", id)));
        Assert.Equal(responses.Skip(20).Count(r => r.StatusCode == HttpStatusCode.OK),
            await Scalar<long>("select count(*) from stock_movements where product_id = @p and movement_type = 'Adjust'", ("p", id)));
    }
}
