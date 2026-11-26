using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductQuickCreateTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");

    private Task<long> CategoryId(string store) =>
        Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = 'Đồ uống'", ("s", store));

    private Task<long> UnitId(string store) =>
        Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = 'Chai'", ("s", store));

    private async Task<HttpResponseMessage> Create(string token, Guid? requestId, string name = "Hàng tạo nhanh", string? barcode = null, string? cid = null) =>
        await Post("/api/products", new
        {
            name, categoryId = await CategoryId("TH01"), unitId = await UnitId("TH01"), salePrice = 10000, barcode, clientRequestId = requestId,
        }, token, correlationId: cid);

    private async Task<long> NewProductAsync(string token, string name = "Chưa có mã") =>
        (await Json(await Create(token, null, name))).GetProperty("product").GetProperty("id").GetInt64();

    private Task<HttpResponseMessage> Attach(string token, long id, string? barcode, string? cid = null) =>
        Post($"/api/products/{id}/barcode", new { barcode }, token, correlationId: cid);

    [Fact]
    public async Task Same_client_request_id_returns_the_same_product_even_in_parallel_and_leaves_no_gap_in_codes()
    {
        var a = await AdminA();
        var requestId = Guid.NewGuid();
        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Create(a, requestId)));
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        var bodies = await Task.WhenAll(responses.Select(Json));
        Assert.Equal(bodies[0].GetProperty("product").GetProperty("id").GetInt64(), bodies[1].GetProperty("product").GetProperty("id").GetInt64());
        Assert.Equal(bodies[0].GetProperty("product").GetProperty("code").GetString(), bodies[1].GetProperty("product").GetProperty("code").GetString());
        Assert.Equal(1, await Scalar<long>("select count(*) from products where client_request_id = @r", ("r", requestId)));

        var again = await Create(a, requestId);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(bodies[0].GetProperty("product").GetProperty("id").GetInt64(), (await Json(again)).GetProperty("product").GetProperty("id").GetInt64());

        var next = await Json(await Create(a, Guid.NewGuid(), "Hàng kế tiếp"));
        Assert.Equal("SP000022", next.GetProperty("product").GetProperty("code").GetString()); // seed 20 SP, SP000021 là hàng vừa tạo
        Assert.Equal(22, await Scalar<int>("select last_value from store_counters where store_id = (select id from stores where store_code = 'TH01') and counter_key = 'product_code'"));
    }

    [Fact]
    public async Task Attach_barcode_makes_lookup_find_the_product_bumps_version_and_audits_success()
    {
        var a = await AdminA();
        var id = await NewProductAsync(a);
        var cid = NewCorrelationId();
        var response = await Attach(a, id, " 8938888000019 ", cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("8938888000019", body.GetProperty("barcode").GetString());
        Assert.Equal(2, body.GetProperty("version").GetInt32());
        Assert.Equal(id, (await Json(await Get("/api/products/lookup?q=8938888000019", a))).GetProperty("id").GetInt64());

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("catalog.product_attach_barcode", row["action"]);
        Assert.Equal("Success", row["result"]?.ToString());
    }

    [Fact]
    public async Task Attach_to_product_that_already_has_barcode_is_409_with_its_own_code_and_audits_failure()
    {
        var a = await AdminA();
        var withBarcode = await Scalar<long>("select id from products where barcode is not null and store_id = (select id from stores where store_code = 'TH01') limit 1");
        var cid = NewCorrelationId();
        var response = await Attach(a, withBarcode, "8938888000026", cid);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("PRODUCT_HAS_BARCODE", (await Problem(response)).Code);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("PRODUCT_HAS_BARCODE", row["error_code"]);
        Assert.Equal("Failure", row["result"]?.ToString());
    }

    [Fact]
    public async Task Attach_rejects_bad_format_and_barcode_used_by_another_product()
    {
        var a = await AdminA();
        var id = await NewProductAsync(a);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Attach(a, id, "12 34")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Attach(a, id, null)).StatusCode);

        var existing = await Scalar<string>("select barcode from products where barcode ~ '^[0-9]{13}$' and store_id = (select id from stores where store_code = 'TH01') limit 1");
        var same = await Attach(a, id, existing);
        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);
        Assert.Equal("BARCODE_DUPLICATED", (await Problem(same)).Code);
        Assert.Null(await Scalar<string?>("select barcode from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Two_parallel_attaches_with_different_barcodes_let_only_one_win()
    {
        var a = await AdminA();
        var id = await NewProductAsync(a);
        var responses = await Task.WhenAll(Attach(a, id, "8938888000033"), Attach(a, id, "8938888000040"));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var loser = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        Assert.Equal("PRODUCT_HAS_BARCODE", (await Problem(loser)).Code);
        Assert.Equal(2, await Scalar<int>("select version from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Attach_requires_product_permission_and_never_crosses_stores()
    {
        var a = await AdminA();
        var id = await NewProductAsync(a);
        Assert.Equal(HttpStatusCode.Forbidden, (await Attach(await TokenForStoreAsync("nv1", "TH01"), id, "8938888000057")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Attach(await TokenForStoreAsync("nv2", "TH01"), id, "8938888000057")).StatusCode);

        var bProduct = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Attach(a, bProduct, "8938888000064", cid)).StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);
    }

    [Fact]
    public async Task Duplicate_name_warning_carries_product_id_and_whether_it_has_a_barcode()
    {
        var a = await AdminA();
        var first = await Json(await Create(a, null, "Bánh quy bơ"));
        var firstId = first.GetProperty("product").GetProperty("id").GetInt64();
        var second = await Json(await Create(a, null, "bánh quy bơ"));
        var warning = Assert.Single(second.GetProperty("warnings").EnumerateArray());
        Assert.Equal("DUPLICATE_NAME_UNIT", warning.GetProperty("code").GetString());
        Assert.Equal(firstId, warning.GetProperty("productId").GetInt64());
        Assert.False(warning.GetProperty("hasBarcode").GetBoolean());

        await Attach(a, firstId, "8938888000071");
        var third = await Json(await Create(a, null, "Bánh quy bơ"));
        Assert.True(third.GetProperty("warnings").EnumerateArray().First(w => w.GetProperty("code").GetString() == "DUPLICATE_NAME_UNIT").GetProperty("hasBarcode").GetBoolean());
    }

    [Fact]
    public async Task Create_rejects_a_barcode_that_matches_an_existing_one_in_the_other_12_13_digit_form()
    {
        var a = await AdminA();
        var first = await Create(a, null, "Mã 13 số", "0123456789012");
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var dup = await Create(a, null, "Mã 12 số", "123456789012");
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("BARCODE_DUPLICATED", (await Problem(dup)).Code);
    }
}
