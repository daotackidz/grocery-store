using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StockLedgerTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");

    private async Task<long> NewProduct(string name, int qty, string store = "TH01")
    {
        var token = await TokenForStoreAsync("admin", store);
        var categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = 'Đồ uống'", ("s", store));
        var unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Chai'", ("s", store));
        var created = await Post("/api/products", new { name, categoryId, unitId, salePrice = 10000, stockQty = qty, trackStock = true }, token);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await Json(created)).GetProperty("product").GetProperty("id").GetInt64();
    }

    private async Task<JsonElement> Invoice(long productId, int qty, string staff = "nv2")
    {
        var response = await Post("/api/invoices", new
        {
            clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId, quantity = qty, unitPrice = 10000 } },
        }, await TokenForStoreAsync(staff, "TH01"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await Json(response);
    }

    private async Task<JsonElement> Ledger(string query, string? token = null)
    {
        var response = await Get("/api/stock-movements" + query, token ?? await AdminA());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    [Fact]
    public async Task Ledger_shows_initial_sale_cancel_and_adjust_newest_first_with_invoice_reference_and_user()
    {
        var id = await NewProduct("Sổ tồn A", 10);
        var invoice = await Invoice(id, 3);
        var invoiceId = invoice.GetProperty("id").GetInt64();
        var cancel = await Post($"/api/invoices/{invoiceId}/cancel", new { reason = "Khách trả" }, await AdminA());
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/products/{id}/stock-adjustments", new { newQty = 20, reason = "Kiểm kê" }, await AdminA())).StatusCode);

        var body = await Ledger($"?productId={id}");
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(4, body.GetProperty("totalItems").GetInt32());
        Assert.Equal(["Adjust", "SaleCancel", "Sale", "Initial"], items.Select(i => i.GetProperty("movementType").GetString()));

        var sale = items[2];
        Assert.Equal(-3, sale.GetProperty("quantityDelta").GetInt32());
        Assert.Equal(10, sale.GetProperty("qtyBefore").GetInt32());
        Assert.Equal(7, sale.GetProperty("qtyAfter").GetInt32());
        Assert.Equal(invoice.GetProperty("invoiceNo").GetString(), sale.GetProperty("invoiceNo").GetString());
        Assert.Equal("Invoice", sale.GetProperty("refType").GetString());
        Assert.Equal(invoiceId, sale.GetProperty("refId").GetInt64());
        Assert.Equal("Nhân viên 2", sale.GetProperty("createdByName").GetString());
        Assert.Equal("Sổ tồn A", sale.GetProperty("productName").GetString());
        Assert.False(sale.GetProperty("productDeleted").GetBoolean());
        Assert.Equal("Kiểm kê", items[0].GetProperty("reason").GetString());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("invoiceNo").ValueKind);

        // UC27-5: chuỗi liên tục và tổng thay đổi = tồn hiện tại
        var chain = Enumerable.Reverse(items).ToList();
        var running = 0;
        foreach (var m in chain)
        {
            Assert.Equal(running, m.GetProperty("qtyBefore").GetInt32());
            running = m.GetProperty("qtyAfter").GetInt32();
        }
        Assert.Equal(20, running);
        Assert.Equal(20, chain.Sum(m => m.GetProperty("quantityDelta").GetInt32()));
    }

    [Fact]
    public async Task Filters_by_type_user_invoice_no_and_search_and_paginates()
    {
        var a = await NewProduct("Lọc Alpha", 50);
        var b = await NewProduct("Lọc Beta", 50);
        var inv = await Invoice(a, 2, "nv2");
        await Invoice(b, 1, "nv1");
        var nv2Id = await Scalar<long>("select id from users where username = 'nv2'");

        var sales = await Ledger($"?type=Sale&productId={a}");
        Assert.Equal(1, sales.GetProperty("totalItems").GetInt32());

        var byUser = await Ledger($"?userId={nv2Id}&type=Sale");
        Assert.All(byUser.GetProperty("items").EnumerateArray(), i => Assert.Equal(nv2Id, i.GetProperty("createdBy").GetInt64()));
        Assert.Contains(byUser.GetProperty("items").EnumerateArray(), i => i.GetProperty("productId").GetInt64() == a);
        Assert.DoesNotContain(byUser.GetProperty("items").EnumerateArray(), i => i.GetProperty("productId").GetInt64() == b);

        var byInvoice = await Ledger($"?invoiceNo={inv.GetProperty("invoiceNo").GetString()}");
        Assert.Equal(a, Assert.Single(byInvoice.GetProperty("items").EnumerateArray()).GetProperty("productId").GetInt64());

        var bySearch = await Ledger("?search=Lọc Beta");
        Assert.All(bySearch.GetProperty("items").EnumerateArray(), i => Assert.Equal(b, i.GetProperty("productId").GetInt64()));
        Assert.Equal(2, bySearch.GetProperty("totalItems").GetInt32());

        var paged = await Ledger($"?productId={a}&pageSize=1&page=2");
        Assert.Equal(2, paged.GetProperty("totalPages").GetInt32());
        Assert.Equal("Initial", Assert.Single(paged.GetProperty("items").EnumerateArray()).GetProperty("movementType").GetString());
    }

    [Fact]
    public async Task Default_window_is_30_days_and_date_filters_use_vietnam_days()
    {
        var id = await NewProduct("Theo ngày", 10);
        var userId = await Scalar<long>("select id from users where username = 'admin'");
        var storeId = await StoreIdAsync("TH01");
        // 2026-03-10 17:30 UTC = 00:30 ngày 11 giờ Việt Nam; 2026-03-10 16:30 UTC = 23:30 ngày 10.
        foreach (var (at, delta) in new[] { ("2026-03-10T17:30:00Z", 1), ("2026-03-10T16:30:00Z", 2) })
            await Exec("""
                insert into stock_movements (store_id, product_id, movement_type, quantity_delta, qty_before, qty_after, reason, created_by, created_at)
                values (@s, @p, 'Adjust', @d, 0, @d, 'Cũ', @u, @t::timestamptz)
                """, ("s", storeId), ("p", id), ("d", delta), ("u", userId), ("t", at));

        var recent = await Ledger($"?productId={id}");
        Assert.Equal(1, recent.GetProperty("totalItems").GetInt32());

        var day11 = await Ledger($"?productId={id}&dateFrom=2026-03-11&dateTo=2026-03-11");
        Assert.Equal(1, Assert.Single(day11.GetProperty("items").EnumerateArray()).GetProperty("quantityDelta").GetInt32());
        var day10 = await Ledger($"?productId={id}&dateFrom=2026-03-10&dateTo=2026-03-10");
        Assert.Equal(2, Assert.Single(day10.GetProperty("items").EnumerateArray()).GetProperty("quantityDelta").GetInt32());
        var both = await Ledger($"?productId={id}&dateFrom=2026-03-10&dateTo=2026-03-11");
        Assert.Equal(2, both.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Deleted_product_rows_stay_and_are_labelled()
    {
        var id = await NewProduct("Sẽ xóa", 5);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/products/{id}", null, await AdminA())).StatusCode);
        var item = Assert.Single((await Ledger($"?productId={id}")).GetProperty("items").EnumerateArray());
        Assert.True(item.GetProperty("productDeleted").GetBoolean());
        Assert.Equal("Sẽ xóa", item.GetProperty("productName").GetString());
        var searched = await Ledger("?search=Sẽ xóa");
        Assert.Equal(1, searched.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Staff_is_forbidden_and_each_admin_sees_only_own_store()
    {
        var a = await NewProduct("Chỉ A", 5);
        var b = await NewProduct("Chỉ B", 5, "TH02");
        var staff = await Get("/api/stock-movements", await TokenForStoreAsync("nv2", "TH01"));
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);

        var asA = await Ledger("", await AdminA());
        var idsA = asA.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("productId").GetInt64()).ToList();
        Assert.Contains(a, idsA);
        Assert.DoesNotContain(b, idsA);
        Assert.Empty((await Ledger($"?productId={b}")).GetProperty("items").EnumerateArray());
        Assert.Single((await Ledger($"?productId={b}", await TokenForStoreAsync("admin", "TH02"))).GetProperty("items").EnumerateArray());
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?type=Nope")]
    [InlineData("?dateFrom=11/03/2026")]
    [InlineData("?dateFrom=2026-03-11&dateTo=2026-03-10")]
    public async Task Invalid_query_returns_422(string query)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/stock-movements" + query, await AdminA())).StatusCode);
    }
}
