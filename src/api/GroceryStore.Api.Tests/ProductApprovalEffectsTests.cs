using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductApprovalEffectsTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private const string PendingCode = "SP000005"; // seed: Bánh quy, nv2 tạo, Pending
    private const string RejectedCode = "SP000006"; // seed: nv2 tạo, Rejected, lý do 'Sai giá'

    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> Nv2() => TokenForStoreAsync("nv2", "TH01");
    private Task<long> IdOf(string code) => Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH01' and p.code = @c", ("c", code));

    private static IEnumerable<string> Codes(System.Text.Json.JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()!);

    [Fact]
    public async Task Rejected_product_is_invisible_to_lookup_search_list_labels_and_invoices_but_pending_is_visible()
    {
        var a = await AdminA();
        await Exec("update products set barcode = '8938888000200' where code = @c and store_id = (select id from stores where store_code = 'TH01')", ("c", RejectedCode));

        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/lookup?q={RejectedCode}", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Get("/api/products/lookup?q=8938888000200", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/lookup?q=TH01:{RejectedCode}", a)).StatusCode);
        Assert.DoesNotContain(RejectedCode, Codes(await Json(await Get("/api/products?pageSize=100", a))));
        Assert.DoesNotContain(RejectedCode, Codes(await Json(await Get($"/api/products?search={RejectedCode}", a))));

        var rejectedId = await IdOf(RejectedCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post("/api/labels", new { items = new[] { new { productId = rejectedId, copies = 1 } } }, a)).StatusCode);
        var sale = await Post("/api/invoices", new
        {
            clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId = rejectedId, quantity = 1, unitPrice = 6000 } },
        }, a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sale.StatusCode);
        Assert.Equal("PRODUCT_UNAVAILABLE", (await Problem(sale)).Code);

        Assert.Contains(PendingCode, Codes(await Json(await Get("/api/products?pageSize=100", a))));
        Assert.Equal(HttpStatusCode.OK, (await Get($"/api/products/lookup?q={PendingCode}", a)).StatusCode);
    }

    [Fact]
    public async Task Pending_product_can_be_sold_and_stock_is_deducted()
    {
        var id = await IdOf(PendingCode);
        var before = await Scalar<int>("select stock_qty from products where id = @i", ("i", id));
        var price = await Scalar<decimal>("select sale_price from products where id = @i", ("i", id));
        var sale = await Post("/api/invoices", new
        {
            clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items = new[] { new { productId = id, quantity = 3, unitPrice = price } },
        }, await Nv2());
        Assert.Equal(HttpStatusCode.Created, sale.StatusCode);
        Assert.Equal(before - 3, await Scalar<int>("select stock_qty from products where id = @i", ("i", id)));
        Assert.Equal("Pending", await Scalar<string>("select approval_status from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Labels_for_pending_is_422_with_new_code_and_after_approval_is_200()
    {
        var id = await IdOf(PendingCode);
        var a = await AdminA();
        var cid = NewCorrelationId();
        var blocked = await Post("/api/labels", new { items = new[] { new { productId = id, copies = 1 } } }, a, correlationId: cid);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        var problem = await Problem(blocked);
        Assert.Equal("PRODUCT_NOT_APPROVED", problem.Code);
        Assert.Equal("Sản phẩm chưa được duyệt", problem.Detail);
        Assert.Equal(PendingCode, problem.Errors!["code"][0]);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(cid))["result"]?.ToString());

        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/products/{id}/approve", new { }, a)).StatusCode);
        var ok = await Post("/api/labels", new { items = new[] { new { productId = id, copies = 1 } } }, a);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Mine_lists_only_own_products_including_rejected_with_reason()
    {
        var created = await Post("/api/products", new { name = "Hàng của nv2", categoryId = 1, unitId = 1, salePrice = 2000 }, await Nv2());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await Post("/api/products", new { name = "Hàng của admin", categoryId = 1, unitId = 1, salePrice = 2000 }, await AdminA());

        var response = await Get("/api/products/mine", await Nv2());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await Json(response);
        var items = page.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(await Scalar<long>("select count(*) from products where created_by = (select id from users where username = 'nv2')"), page.GetProperty("totalItems").GetInt64());
        Assert.Equal(3, items.Count);
        Assert.DoesNotContain(items, i => i.GetProperty("name").GetString() == "Hàng của admin");
        Assert.All(items, i => Assert.False(i.TryGetProperty("costPrice", out _)));
        var rejected = items.Single(i => i.GetProperty("code").GetString() == RejectedCode);
        Assert.Equal("Rejected", rejected.GetProperty("approvalStatus").GetString());
        Assert.Equal("Sai giá", rejected.GetProperty("rejectReason").GetString());
        Assert.Equal("Hàng của nv2", items[0].GetProperty("name").GetString()); // mới nhất trước
        Assert.Equal(JsonNull, items[0].GetProperty("rejectReason").ValueKind);
        var fullName = await Scalar<string>("select full_name from users where username = 'nv2'");
        Assert.All(items, i => Assert.Equal(fullName, i.GetProperty("createdByName").GetString()));

        var other = await Json(await Get("/api/products/mine", await TokenForStoreAsync("nv1", "TH01")));
        Assert.Equal(0, other.GetProperty("totalItems").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products/mine?page=0", await Nv2())).StatusCode);
    }

    private const System.Text.Json.JsonValueKind JsonNull = System.Text.Json.JsonValueKind.Null;

    [Fact]
    public async Task Pending_filter_is_admin_only_and_scoped_to_the_store()
    {
        var a = await AdminA();
        var cid = NewCorrelationId();
        var denied = await Get("/api/products?approvalStatus=Pending", await Nv2(), cid);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]?.ToString());
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/products?approvalStatus=Pending", await TokenForStoreAsync("nv1", "TH01"))).StatusCode);

        var pending = await Json(await Get("/api/products?approvalStatus=Pending", a));
        Assert.Equal(new[] { PendingCode }, Codes(pending));
        Assert.Equal("Pending", pending.GetProperty("items")[0].GetProperty("approvalStatus").GetString());
        Assert.Equal(await Scalar<string>("select full_name from users where username = 'nv2'"), pending.GetProperty("items")[0].GetProperty("createdByName").GetString());
        Assert.True(pending.GetProperty("items")[0].TryGetProperty("createdAt", out _));
        var detail = await Json(await Get($"/api/products/{pending.GetProperty("items")[0].GetProperty("id").GetInt64()}", a));
        Assert.Equal(pending.GetProperty("items")[0].GetProperty("createdByName").GetString(), detail.GetProperty("createdByName").GetString());
        Assert.True(detail.TryGetProperty("createdAt", out _));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products?approvalStatus=Rejected", a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/products?approvalStatus=abc", a)).StatusCode);

        var b = await Json(await Get("/api/products?approvalStatus=Pending", await TokenForStoreAsync("admin", "TH02")));
        Assert.Equal(0, b.GetProperty("totalItems").GetInt32());
        Assert.Equal(0, (await Json(await Get("/api/products/mine", await TokenForStoreAsync("nvb1", "TH02")))).GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Dashboard_pending_count_matches_the_database_and_is_admin_only()
    {
        var a = await AdminA();
        var sql = "select count(*) from products where store_id = (select id from stores where store_code = 'TH01') and approval_status = 'Pending' and not is_deleted";
        var first = await Json(await Get("/api/dashboard", a));
        Assert.Equal(await Scalar<long>(sql), first.GetProperty("pendingCount").GetInt64());
        Assert.Equal(1, first.GetProperty("pendingCount").GetInt32());

        await Post("/api/products", new { name = "Thêm chờ duyệt", categoryId = 1, unitId = 1, salePrice = 2000 }, await Nv2());
        Assert.Equal(2, (await Json(await Get("/api/dashboard", a))).GetProperty("pendingCount").GetInt32());
        await Post($"/api/products/{await IdOf(PendingCode)}/approve", new { }, a);
        var after = await Json(await Get("/api/dashboard", a));
        Assert.Equal(await Scalar<long>(sql), after.GetProperty("pendingCount").GetInt64());

        Assert.Equal(0, (await Json(await Get("/api/dashboard", await TokenForStoreAsync("admin", "TH02")))).GetProperty("pendingCount").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/dashboard", await Nv2())).StatusCode);
    }
}
