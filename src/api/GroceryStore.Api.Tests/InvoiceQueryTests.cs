using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class InvoiceQueryTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<long> NewProduct(string name, decimal price = 10000, int qty = 100, bool track = true)
    {
        var token = await TokenForStoreAsync("admin", "TH01");
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'");
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'Chai'");
        var created = await Post("/api/products", new { name, categoryId, unitId, salePrice = price, stockQty = qty, trackStock = track }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private async Task<long> Sell(string user, params (long Product, int Qty)[] lines)
    {
        var items = lines.Select(l => new { productId = l.Product, quantity = l.Qty, unitPrice = 10000 }).ToArray();
        var r = await Post("/api/invoices", new { clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items }, await TokenForStoreAsync(user, "TH01"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await Json(r)).GetProperty("id").GetInt64();
    }

    private Task<int> Stock(long id) => Scalar<int>("select stock_qty from products where id = @i", ("i", id));

    [Fact]
    public async Task Admin_filters_by_seller_status_search_and_gets_completed_total_only()
    {
        var p = await NewProduct("Lọc A");
        var i1 = await Sell("nv1", (p, 1));
        var i2 = await Sell("nv2", (p, 2));
        var i3 = await Sell("nv2", (p, 3));
        var admin = await TokenForStoreAsync("admin", "TH01");
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/invoices/{i3}/cancel", new { reason = "Nhập nhầm" }, admin)).StatusCode);

        var all = await Json(await Get("/api/invoices", admin));
        Assert.Equal(3, all.GetProperty("totalItems").GetInt32());
        Assert.Equal(30000, all.GetProperty("completedTotal").GetDecimal());
        Assert.Equal(i3, all.GetProperty("items")[0].GetProperty("id").GetInt64());

        var nv2 = await Scalar<long>("select id from users where username = 'nv2'");
        var bySeller = await Json(await Get($"/api/invoices?sellerId={nv2}", admin));
        Assert.Equal(2, bySeller.GetProperty("totalItems").GetInt32());
        Assert.Equal(20000, bySeller.GetProperty("completedTotal").GetDecimal());

        var cancelled = await Json(await Get("/api/invoices?status=Cancelled", admin));
        Assert.Equal(1, cancelled.GetProperty("totalItems").GetInt32());
        Assert.Equal(0, cancelled.GetProperty("completedTotal").GetDecimal());

        var no = await Scalar<string>("select invoice_no from invoices where id = @i", ("i", i1));
        var found = await Json(await Get($"/api/invoices?search={no.ToLowerInvariant()}", admin));
        Assert.Equal(1, found.GetProperty("totalItems").GetInt32());

        var today = await Scalar<DateOnly>("select business_date from invoices where id = @i", ("i", i2));
        var inRange = await Json(await Get($"/api/invoices?dateFrom={today:yyyy-MM-dd}&dateTo={today:yyyy-MM-dd}", admin));
        Assert.Equal(3, inRange.GetProperty("totalItems").GetInt32());
        var past = await Json(await Get($"/api/invoices?dateTo={today.AddDays(-1):yyyy-MM-dd}", admin));
        Assert.Equal(0, past.GetProperty("totalItems").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/invoices?pageSize=500", admin)).StatusCode);
    }

    [Fact]
    public async Task Search_escapes_like_wildcards()
    {
        var p = await NewProduct("Lọc Esc");
        var id = await Sell("nv1", (p, 1));
        var admin = await TokenForStoreAsync("admin", "TH01");
        var no = await Scalar<string>("select invoice_no from invoices where id = @i", ("i", id));
        Assert.Equal(1, (await Json(await Get($"/api/invoices?search={no[^4..]}", admin))).GetProperty("totalItems").GetInt32());
        foreach (var s in new[] { "%25", "_", "%5C" })
            Assert.Equal(0, (await Json(await Get($"/api/invoices?search={s}", admin))).GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Cancelled_by_name_and_status_counts()
    {
        var p = await NewProduct("Tên người hủy");
        var i1 = await Sell("nv1", (p, 1));
        await Sell("nv1", (p, 1));
        await Sell("nv2", (p, 1));
        var i4 = await Sell("nv2", (p, 1));
        var admin = await TokenForStoreAsync("admin", "TH01");
        var cancelResp = await Post($"/api/invoices/{i4}/cancel", new { reason = "Nhập nhầm" }, admin);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var adminName = await Scalar<string>("select full_name from users where username = 'admin'");
        Assert.Equal(adminName, (await Json(cancelResp)).GetProperty("cancelledByName").GetString());

        var detail = await Json(await Get($"/api/invoices/{i4}", admin));
        Assert.Equal(adminName, detail.GetProperty("cancelledByName").GetString());
        var completed = await Json(await Get($"/api/invoices/{i1}", admin));
        Assert.Equal(System.Text.Json.JsonValueKind.Null, completed.GetProperty("cancelledByName").ValueKind);

        var page = await Json(await Get("/api/invoices?pageSize=2", admin));
        Assert.Equal(2, page.GetProperty("items").GetArrayLength());
        Assert.Equal(3, page.GetProperty("completedCount").GetInt32());
        Assert.Equal(1, page.GetProperty("cancelledCount").GetInt32());
    }

    [Fact]
    public async Task List_is_scoped_to_selected_store()
    {
        var p = await NewProduct("Cách ly");
        await Sell("nv1", (p, 1));
        var other = await Json(await Get("/api/invoices", await TokenForStoreAsync("admin", "TH02")));
        Assert.Equal(0, other.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Staff_sees_only_own_invoices_of_today()
    {
        var p = await NewProduct("Của tôi");
        var mine = await Sell("nv2", (p, 1));
        var others = await Sell("nv1", (p, 1));
        var old = await Sell("nv2", (p, 1));
        await Exec("update invoices set business_date = business_date - 1 where id = @i", ("i", old));
        var staff = await TokenForStoreAsync("nv2", "TH01");

        var list = await Json(await Get("/api/invoices?sellerId=0&dateFrom=2000-01-01", staff));
        Assert.Equal(1, list.GetProperty("totalItems").GetInt32());
        Assert.Equal(mine, list.GetProperty("items")[0].GetProperty("id").GetInt64());

        Assert.Equal(HttpStatusCode.OK, (await Get($"/api/invoices/{mine}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/invoices/{others}", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/invoices/{old}", staff)).StatusCode);
    }

    [Fact]
    public async Task Detail_returns_items_and_other_store_is_404()
    {
        var p = await NewProduct("Chi tiết");
        var id = await Sell("nv1", (p, 2));
        var detail = await Json(await Get($"/api/invoices/{id}", await TokenForStoreAsync("admin", "TH01")));
        Assert.Equal(1, detail.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/invoices/{id}", await TokenForStoreAsync("admin", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Cancel_restores_stock_writes_one_salecancel_per_product_and_rejects_second_cancel()
    {
        var a = await NewProduct("Hủy A");
        var b = await NewProduct("Hủy B");
        var id = await Sell("nv1", (a, 1), (b, 2), (b, 1));
        var admin = await TokenForStoreAsync("admin", "TH01");
        var cid = NewCorrelationId();

        var response = await Post($"/api/invoices/{id}/cancel", new { reason = "  Khách trả hàng  " }, admin, correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Cancelled", body.GetProperty("status").GetString());
        Assert.Equal("Khách trả hàng", body.GetProperty("cancelReason").GetString());
        Assert.Equal(100, await Stock(a));
        Assert.Equal(100, await Stock(b));

        var cancels = await RowsAsync("select quantity_delta, qty_before, qty_after, ref_id from stock_movements where movement_type = 'SaleCancel' and ref_id = @i order by product_id", ("i", id));
        Assert.Equal(2, cancels.Count);
        Assert.Equal(3, cancels[1]["quantity_delta"]);
        Assert.Equal(97, cancels[1]["qty_before"]);
        Assert.Equal(100, cancels[1]["qty_after"]);

        var again = await Post($"/api/invoices/{id}/cancel", new { reason = "Lần hai" }, admin);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("INVOICE_ALREADY_CANCELLED", (await Problem(again)).Code);
        Assert.Equal(100, await Stock(a));

        await FlushAuditAsync();
        var audit = await AuditRowsAsync(cid);
        Assert.Contains(audit, r => (string)r["action"]! == "invoice.cancel");
    }

    [Fact]
    public async Task Cancel_requires_reason_admin_role_and_own_store()
    {
        var p = await NewProduct("Quyền hủy");
        var id = await Sell("nv1", (p, 1));
        var admin = await TokenForStoreAsync("admin", "TH01");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/invoices/{id}/cancel", new { reason = "   " }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/invoices/{id}/cancel", new { }, admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post($"/api/invoices/{id}/cancel", new { reason = "x" }, await TokenForStoreAsync("nv1", "TH01"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post($"/api/invoices/{id}/cancel", new { reason = "x" }, await TokenForStoreAsync("admin", "TH02"))).StatusCode);
        Assert.Equal(99, await Stock(p));
    }

    [Fact]
    public async Task Cancel_skips_ledger_when_tracking_was_turned_off_after_sale()
    {
        var p = await NewProduct("Tắt theo dõi");
        var id = await Sell("nv1", (p, 1));
        await Exec("update products set track_stock = false, stock_qty = 0 where id = @i", ("i", p));
        var r = await Post($"/api/invoices/{id}/cancel", new { reason = "Hủy" }, await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(0, await Stock(p));
        Assert.Equal(0, await Scalar<long>("select count(*) from stock_movements where movement_type = 'SaleCancel' and ref_id = @i", ("i", id)));
    }

    [Fact]
    public async Task Parallel_double_cancel_restores_stock_once()
    {
        var p = await NewProduct("Hủy song song");
        var id = await Sell("nv1", (p, 4));
        var admin = await TokenForStoreAsync("admin", "TH01");
        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Post($"/api/invoices/{id}/cancel", new { reason = "Song song" }, admin)));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(100, await Stock(p));
        Assert.Equal(1, await Scalar<long>("select count(*) from stock_movements where movement_type = 'SaleCancel' and ref_id = @i", ("i", id)));
    }
}
