using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class DashboardTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<long> NewProduct(string name, int qty, bool track = true)
    {
        var token = await TokenForStoreAsync("admin", "TH01");
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'");
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'Chai'");
        var created = await Post("/api/products", new { name, categoryId, unitId, salePrice = 10000, stockQty = qty, trackStock = track }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private async Task<long> Sell(long product, int qty)
    {
        var r = await Post("/api/invoices", new { clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId = product, quantity = qty, unitPrice = 10000 } } }, await TokenForStoreAsync("nv1", "TH01"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Json(r)).GetProperty("id").GetInt64();
    }

    [Fact]
    public async Task Counts_today_invoices_completed_revenue_and_low_stock()
    {
        var a = await NewProduct("DB A", 10);
        var low = await NewProduct("DB thấp", 5);
        await NewProduct("DB không theo dõi", 0, track: false);
        await Sell(a, 1);
        var cancelled = await Sell(a, 2);
        var old = await Sell(a, 4); // tồn a còn 3 => sắp hết
        await Exec("update invoices set business_date = business_date - 1 where id = @i", ("i", old));
        var admin = await TokenForStoreAsync("admin", "TH01");
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/invoices/{cancelled}/cancel", new { reason = "Nhập nhầm" }, admin)).StatusCode);

        var d = await Json(await Get("/api/dashboard", admin));
        Assert.Equal(2, d.GetProperty("invoiceCount").GetInt32());
        Assert.Equal(10000, d.GetProperty("revenue").GetDecimal());
        var expectedLow = await Scalar<int>("select count(*)::int from products p join stores s on s.id = p.store_id where s.store_code = 'TH01' and not p.is_deleted and p.track_stock and p.stock_qty <= 5");
        Assert.Equal(expectedLow, d.GetProperty("lowStockCount").GetInt32());
        Assert.True(expectedLow >= 2);
    }

    [Fact]
    public async Task Staff_is_forbidden_and_other_store_is_isolated()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/dashboard", await TokenForStoreAsync("nv1", "TH01"))).StatusCode);
        var a = await NewProduct("DB cách ly", 1);
        await Sell(a, 1);
        var other = await Json(await Get("/api/dashboard", await TokenForStoreAsync("admin", "TH02")));
        Assert.Equal(0, other.GetProperty("invoiceCount").GetInt32());
        Assert.Equal(0, other.GetProperty("revenue").GetDecimal());
    }
}
