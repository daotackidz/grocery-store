using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class LabelTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");

    private Task<HttpResponseMessage> Print(string token, object[] items, string? cid = null) => Post("/api/labels", new { items }, token, correlationId: cid);

    [Fact]
    public async Task One_product_gives_a_qr_content_of_store_code_and_code_and_audits_once()
    {
        var cid = NewCorrelationId();
        var response = await Print(await AdminA(), [new { productId = 1, copies = 1 }], cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var label = (await Json(response)).GetProperty("labels")[0];
        Assert.Equal("TH01:SP000001", label.GetProperty("qrContent").GetString());
        Assert.Equal("SP000001", label.GetProperty("code").GetString());
        Assert.Equal("Nước suối 500ml", label.GetProperty("name").GetString());
        Assert.Equal(5000, label.GetProperty("salePrice").GetDecimal());
        Assert.False(label.TryGetProperty("costPrice", out _));
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("catalog.label_print", row["action"]);
        Assert.Equal("Success", row["result"]);
    }

    [Fact]
    public async Task Five_products_times_three_copies_gives_fifteen_labels_and_the_price_follows_changes()
    {
        var a = await AdminA();
        var items = new long[] { 1, 3, 7, 8, 9 }.Select(i => (object)new { productId = i, copies = 3 }).ToArray();
        var labels = (await Json(await Print(a, items))).GetProperty("labels");
        Assert.Equal(15, labels.GetArrayLength());

        await Exec("update products set sale_price = 7000 where id = 1");
        var again = (await Json(await Print(a, [new { productId = 1, copies = 2 }]))).GetProperty("labels");
        Assert.Equal(2, again.GetArrayLength());
        Assert.All(again.EnumerateArray(), l => Assert.Equal(7000, l.GetProperty("salePrice").GetDecimal()));
    }

    [Fact]
    public async Task Copies_outside_1_to_200_and_empty_requests_are_rejected_without_audit_success()
    {
        var a = await AdminA();
        foreach (var bad in new[] { 0, 201, -1 })
        {
            var cid = NewCorrelationId();
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Print(a, [new { productId = 1, copies = bad }], cid)).StatusCode);
            Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(cid))["result"]);
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Print(a, [])).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/labels", new { }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Print(a, [new { productId = 1, copies = 200 }])).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Print(a, Enumerable.Range(3, 11).Select(i => (object)new { productId = i, copies = 200 }).ToArray())).StatusCode);
    }

    [Fact]
    public async Task Other_store_or_deleted_products_are_404_and_never_a_Success_row()
    {
        var a = await AdminA();
        var bProduct = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Print(a, [new { productId = 1, copies = 1 }, new { productId = bProduct, copies = 1 }], cid)).StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("CROSS_STORE_ACCESS", row["error_code"]);

        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, "/api/products/3", null, a)).StatusCode);
        var deletedCid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Print(a, [new { productId = 3, copies = 1 }], deletedCid)).StatusCode);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(deletedCid))["result"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await Print(await TokenForStoreAsync("admin2", "TH02"), [new { productId = 1, copies = 1 }])).StatusCode);
    }


    [Fact]
    public async Task Products_with_barcode_are_rejected_as_a_whole_with_one_failure_audit()
    {
        var a = await AdminA();
        var single = await Print(a, [new { productId = 2, copies = 1 }]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, single.StatusCode);
        var problem = await Problem(single);
        Assert.Equal("LABEL_HAS_BARCODE", problem.Code);
        Assert.Equal("Sản phẩm đã có mã vạch, không cần in tem", problem.Detail);

        var cid = NewCorrelationId();
        var mixed = await Print(a, [new { productId = 1, copies = 1 }, new { productId = 2, copies = 1 }], cid);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, mixed.StatusCode);
        var body = await Json(mixed);
        Assert.False(body.TryGetProperty("labels", out _));
        Assert.Equal("2", body.GetProperty("errors").GetProperty("productId")[0].GetString());
        Assert.Equal("SP000002", body.GetProperty("errors").GetProperty("code")[0].GetString());
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("LABEL_HAS_BARCODE", row["error_code"]);

        Assert.Equal(HttpStatusCode.OK, (await Print(a, [new { productId = 1, copies = 1 }, new { productId = 3, copies = 1 }])).StatusCode);
    }

    [Fact]
    public async Task Isolation_is_checked_before_barcode()
    {
        var bProduct = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' and p.barcode is not null limit 1");
        Assert.Equal(HttpStatusCode.NotFound, (await Print(await AdminA(), [new { productId = bProduct, copies = 1 }])).StatusCode);
    }
    [Fact]
    public async Task Staff_needs_the_product_flag()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Print(await TokenForStoreAsync("nv1", "TH01"), [new { productId = 1, copies = 1 }])).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Print(await TokenForStoreAsync("nv2", "TH01"), [new { productId = 1, copies = 1 }])).StatusCode);
    }
}
