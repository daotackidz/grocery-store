using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StockLedgerOrder(PostgresFixture pg) : ApiTestBase(pg)
{
    private const string OutOfOrder = """
        select count(*) from (
          select qty_before, lag(qty_after) over (partition by product_id order by created_at, id) pa
          from stock_movements where product_id = @p) t
        where pa is not null and qty_before <> pa
        """;

    private async Task<long> NewProduct(int qty)
    {
        var token = await TokenForStoreAsync("admin", "TH01");
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'");
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'chai'");
        var created = await Post("/api/products", new { name = "Thứ tự sổ " + Guid.NewGuid().ToString("N")[..6], categoryId, unitId, salePrice = 10000, stockQty = qty }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private async Task<HttpResponseMessage> Sell(long productId) => await Post("/api/invoices", new
    {
        clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId, quantity = 1, unitPrice = 10000 } },
    }, await TokenForStoreAsync("nv2", "TH01"));

    private async Task AssertConsistent(long productId)
    {
        Assert.Equal(0, await Scalar<int>(OutOfOrder, ("p", productId)));
        Assert.Equal(await Scalar<int>("select stock_qty from products where id = @p", ("p", productId)),
            await Scalar<int>("select coalesce(sum(quantity_delta), 0)::int from stock_movements where product_id = @p", ("p", productId)));
    }

    [Fact]
    public async Task Parallel_sales_and_adjustments_keep_created_at_order_equal_to_chain_order()
    {
        var id = await NewProduct(500);
        var admin = await TokenForStoreAsync("admin", "TH01");
        var sales = Enumerable.Range(0, 20).Select(_ => Sell(id));
        var adjusts = Enumerable.Range(0, 20).Select(i => Post($"/api/products/{id}/stock-adjustments", new { newQty = 700 + i, reason = "Song song" }, admin));
        var responses = await Task.WhenAll(sales.Concat(adjusts));
        Assert.Equal(40, responses.Length);
        Assert.DoesNotContain(responses, r => (int)r.StatusCode >= 500);
        await AssertConsistent(id);
    }

    [Fact]
    public async Task Parallel_cancellations_keep_created_at_order_equal_to_chain_order()
    {
        var id = await NewProduct(100);
        var invoiceIds = new List<long>();
        for (var i = 0; i < 10; i++)
        {
            var r = await Sell(id);
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
            invoiceIds.Add((await Json(r)).GetProperty("id").GetInt64());
        }
        var admin = await TokenForStoreAsync("admin", "TH01");
        var responses = await Task.WhenAll(invoiceIds.Select(i => Post($"/api/invoices/{i}/cancel", new { reason = "Song song" }, admin)));
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await AssertConsistent(id);
    }
}
