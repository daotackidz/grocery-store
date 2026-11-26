using System.Net;
using System.Text.RegularExpressions;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class InvoiceCreateTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> Staff() => TokenForStoreAsync("nv2", "TH01");

    private async Task<long> NewProduct(string name, decimal price = 10000, int qty = 100, string store = "TH01", bool track = true)
    {
        var token = await TokenForStoreAsync("admin", store);
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = 'Đồ uống'", ("s", store));
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Chai'", ("s", store));
        var created = await Post("/api/products", new { name, categoryId, unitId, salePrice = price, stockQty = qty, trackStock = track }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private static object Line(long productId, int quantity, decimal price) => new { productId, quantity, unitPrice = price };

    private Task<HttpResponseMessage> Sell(string token, object[] items, string method = "Cash", decimal? cash = null, Guid? requestId = null) =>
        Post("/api/invoices", new { clientRequestId = requestId ?? Guid.NewGuid(), paymentMethod = method, cashReceived = cash, items }, token);

    private Task<int> Stock(long id) => Scalar<int>("select stock_qty from products where id = @i", ("i", id));

    private async Task AssertLedgerMatches(params long[] productIds)
    {
        foreach (var id in productIds)
        {
            var movements = await RowsAsync("select quantity_delta, qty_before, qty_after from stock_movements where product_id = @p order by id", ("p", id));
            var running = 0;
            foreach (var m in movements)
            {
                Assert.Equal(running, (int)m["qty_before"]!);
                running = (int)m["qty_after"]!;
            }
            Assert.Equal(running, await Stock(id));
        }
    }

    [Fact]
    public async Task Cash_sale_snapshots_lines_deducts_stock_and_merges_ledger_per_product()
    {
        var a = await NewProduct("Nước ép A", 29000);
        var b = await NewProduct("Nước ép B", 5000);
        var cid = NewCorrelationId();
        var response = await Post("/api/invoices", new
        {
            clientRequestId = Guid.NewGuid(), paymentMethod = "Cash", cashReceived = 50000,
            items = new[] { Line(a, 1, 29000), Line(b, 2, 5000), Line(b, 1, 5000) },
        }, await Staff(), correlationId: cid);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Matches(@"^HD\d{8}-0001$", body.GetProperty("invoiceNo").GetString()!);
        Assert.Equal(44000, body.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(6000, body.GetProperty("changeAmount").GetDecimal());
        Assert.Equal("Completed", body.GetProperty("status").GetString());
        Assert.Equal(3, body.GetProperty("items").GetArrayLength());
        Assert.Equal(await Scalar<string>("select full_name from users where username = 'nv2'"), body.GetProperty("sellerName").GetString());

        Assert.Equal(99, await Stock(a));
        Assert.Equal(97, await Stock(b));
        var sales = await RowsAsync("select * from stock_movements where movement_type = 'Sale' and product_id in (@a, @b) order by product_id", ("a", a), ("b", b));
        Assert.Equal(2, sales.Count);
        Assert.Equal(-3, sales[1]["quantity_delta"]);
        Assert.Equal(body.GetProperty("id").GetInt64(), sales[1]["ref_id"]);
        await AssertLedgerMatches(a, b);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("invoice.create", row["action"]);
    }

    [Fact]
    public async Task Transfer_sale_stores_cash_equal_to_total_and_untracked_products_have_no_movement()
    {
        var tracked = await NewProduct("Có theo dõi", 7000);
        var untracked = await NewProduct("Không theo dõi", 3000, track: false);
        var response = await Sell(await Staff(), [Line(tracked, 1, 7000), Line(untracked, 2, 3000)], "Transfer");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(13000, body.GetProperty("cashReceived").GetDecimal());
        Assert.Equal(0, body.GetProperty("changeAmount").GetDecimal());
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where product_id = @p and movement_type = 'Sale'", ("p", untracked)));
        Assert.Equal(0, await Stock(untracked));
    }

    [Fact]
    public async Task Price_mismatch_returns_new_price_and_changes_nothing()
    {
        var a = await NewProduct("Giá đổi", 12000);
        var response = await Sell(await Staff(), [Line(a, 2, 10000)], "Transfer");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("PRICE_CHANGED", problem.GetProperty("code").GetString());
        var change = problem.GetProperty("details").GetProperty("priceChanges")[0];
        Assert.Equal(a, change.GetProperty("productId").GetInt64());
        Assert.Equal(12000, change.GetProperty("newPrice").GetDecimal());
        Assert.Equal(100, await Stock(a));
        Assert.Equal(0, await Scalar<long>("select count(*) from invoices"));
    }

    [Fact]
    public async Task Failed_sale_midway_leaves_no_movement_no_invoice_and_returns_the_counter()
    {
        var a = await NewProduct("Hợp lệ", 5000);
        var otherStore = await NewProduct("Của cửa hàng khác", 5000, store: "TH02");
        var deleted = await NewProduct("Đã xóa", 5000);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/products/{deleted}", null, await TokenForStoreAsync("admin", "TH01"))).StatusCode);

        var token = await Staff();
        var response = await Sell(token, [Line(a, 1, 5000), Line(otherStore, 1, 5000), Line(deleted, 1, 5000)], "Transfer");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await Json(response);
        Assert.Equal("PRODUCT_UNAVAILABLE", problem.GetProperty("code").GetString());
        Assert.Equal(2, problem.GetProperty("errors").GetProperty("productId").GetArrayLength());
        Assert.Equal(100, await Stock(a));
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where movement_type = 'Sale'"));
        Assert.Equal(0, await Scalar<long>("select count(*) from invoices"));

        var ok = await Json(await Sell(token, [Line(a, 1, 5000)], "Transfer"));
        Assert.EndsWith("-0001", ok.GetProperty("invoiceNo").GetString());
    }

    [Fact]
    public async Task Cash_less_than_total_and_invalid_bodies_are_rejected()
    {
        var a = await NewProduct("Kiểm tra", 5000);
        var token = await Staff();
        var short_ = await Sell(token, [Line(a, 2, 5000)], "Cash", 9000);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, short_.StatusCode);
        Assert.True((await Json(short_)).GetProperty("errors").TryGetProperty("cashReceived", out _));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Sell(token, [], "Transfer")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Sell(token, [Line(a, 0, 5000)], "Transfer")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Sell(token, [Line(a, 10000, 5000)], "Transfer")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Sell("", [Line(a, 1, 5000)], "Transfer")).StatusCode);
        Assert.Equal(100, await Stock(a));
    }

    [Fact]
    public async Task Same_client_request_id_in_parallel_and_repeated_creates_one_invoice()
    {
        var a = await NewProduct("Bấm đúp", 5000);
        var token = await Staff();
        var requestId = Guid.NewGuid();
        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Sell(token, [Line(a, 2, 5000)], "Transfer", requestId: requestId)));
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        var numbers = (await Task.WhenAll(responses.Select(async r => (await Json(r)).GetProperty("invoiceNo").GetString()))).Distinct().ToList();
        Assert.Single(numbers);
        var again = await Sell(token, [Line(a, 2, 5000)], "Transfer", requestId: requestId);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(1, await Scalar<long>("select count(*) from invoices"));
        Assert.Equal(98, await Stock(a));
        await AssertLedgerMatches(a);
    }

    [Fact]
    public async Task Parallel_sales_of_one_product_keep_stock_exact_and_invoice_numbers_continuous()
    {
        var a = await NewProduct("Bán song song", 5000);
        var token = await Staff();
        const int n = 40;
        var responses = await Task.WhenAll(Enumerable.Range(0, n).Select(i => Sell(token, [Line(a, 1 + i % 3, 5000)], "Transfer")));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var sold = Enumerable.Range(0, n).Sum(i => 1 + i % 3);
        Assert.Equal(100 - sold, await Stock(a));
        var numbers = (await RowsAsync("select invoice_no from invoices")).Select(r => int.Parse(Regex.Match((string)r["invoice_no"]!, @"-(\d+)$").Groups[1].Value)).Order().ToList();
        Assert.Equal(Enumerable.Range(1, n), numbers);
        await AssertLedgerMatches(a);
    }

    [Fact]
    public async Task Carts_with_opposite_product_order_do_not_deadlock()
    {
        var a = await NewProduct("Chéo A", 5000);
        var b = await NewProduct("Chéo B", 6000);
        var token = await Staff();
        var responses = await Task.WhenAll(Enumerable.Range(0, 30).Select(i =>
            Sell(token, i % 2 == 0 ? [Line(a, 1, 5000), Line(b, 1, 6000)] : [Line(b, 1, 6000), Line(a, 1, 5000)], "Transfer")));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(70, await Stock(a));
        Assert.Equal(70, await Stock(b));
        await AssertLedgerMatches(a, b);
    }
}
