using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class LookupTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> AdminB() => TokenForStoreAsync("admin", "TH02");
    private Task<HttpResponseMessage> Lookup(string token, string q) => Get($"/api/products/lookup?q={Uri.EscapeDataString(q)}", token);

    private async Task<long> AuditCountAsync()
    {
        await FlushAuditAsync();
        return await Scalar<long>("select count(*) from audit_logs where path like '/api/products/lookup%'");
    }

    [Fact]
    public async Task Code_label_and_barcode_forms_all_find_the_product_of_the_selected_store()
    {
        var a = await AdminA();
        foreach (var q in new[] { "TH01:SP000001", "th01:sp000001", "sp000001", " SP000001 ", " TH01:SP000001 " })
        {
            var response = await Lookup(a, q);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await Json(response);
            Assert.Equal("SP000001", json.GetProperty("code").GetString());
            Assert.Equal("Nước suối 500ml", json.GetProperty("name").GetString());
        }
        var byBarcode = await Json(await Lookup(a, "8934563138164"));
        Assert.Equal("SP000002", byBarcode.GetProperty("code").GetString());
        Assert.Equal(3500, byBarcode.GetProperty("costPrice").GetDecimal());
        Assert.False((await Json(await Lookup(await TokenForStoreAsync("nv1", "TH01"), "SP000001"))).TryGetProperty("costPrice", out _));
    }


    [Fact]
    public async Task Barcode_is_tried_first_and_matched_exactly_then_code_case_insensitively()
    {
        var a = await AdminA();
        var storeId = await StoreIdAsync("TH01");
        await Exec("update products set barcode = 'SP000002' where id = (select id from products where store_id = @s and code = 'SP000001')", ("s", storeId));
        var x = await Json(await Lookup(a, "SP000002"));
        Assert.Equal("Nước suối 500ml", x.GetProperty("name").GetString());
        var other = await Json(await Lookup(a, "sp000002"));
        Assert.Equal("Mì gói", other.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Label_content_keeps_working_after_a_barcode_is_attached()
    {
        var a = await AdminA();
        Assert.Equal("SP000001", (await Json(await Lookup(a, "TH01:SP000001"))).GetProperty("code").GetString());
        await Exec("update products set barcode = '9999999999991' where store_id = (select id from stores where store_code = 'TH01') and code = 'SP000001'");
        Assert.Equal("SP000001", (await Json(await Lookup(a, "TH01:SP000001"))).GetProperty("code").GetString());
        Assert.Equal("SP000001", (await Json(await Lookup(a, "9999999999991"))).GetProperty("code").GetString());
    }
    [Fact]
    public async Task Label_of_another_store_is_reported_with_that_stores_code()
    {
        var response = await Lookup(await AdminA(), "TH02:SP000001");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await Problem(response);
        Assert.Equal("LABEL_OTHER_STORE", problem.Code);
        Assert.Equal(["TH02"], problem.Errors!["storeCode"]);
        Assert.Contains("TH02", problem.Detail);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Lookup(await AdminA(), "")).StatusCode);
    }

    [Fact]
    public async Task Lookup_never_crosses_stores()
    {
        // UC15-8: cùng barcode, token B ra sản phẩm của B.
        var b = await Json(await Lookup(await AdminB(), "8934563138164"));
        Assert.Equal("Mì gói", b.GetProperty("name").GetString());
        Assert.Equal(5000, b.GetProperty("salePrice").GetDecimal());
        Assert.Equal(await StoreIdAsync("TH02"), await Scalar<long>("select store_id from products where id = @i", ("i", b.GetProperty("id").GetInt64())));
        // UC14-5: mã chỉ có ở A tra bằng token B.
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(await AdminB(), "SP000003")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(await AdminB(), "TH02:SP000003")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Lookup(await TokenForStoreAsync("admin2", "TH02"), "SP000001")).StatusCode);
    }

    [Fact]
    public async Task Deleted_products_are_not_found_and_barcode_can_be_reused()
    {
        var a = await AdminA();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, "/api/products/2", null, a)).StatusCode);
        var missing = await Lookup(a, "SP000002");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("NOT_FOUND", (await Problem(missing)).Code);
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "8934563138164")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "SP999999")).StatusCode);
    }

    [Fact]
    public async Task Lookup_results_and_failures_write_no_audit_rows()
    {
        var before = await AuditCountAsync();
        var a = await AdminA();
        await Lookup(a, "SP000001");
        await Lookup(a, "khongco");
        await Lookup(a, "TH09:SP000001");
        await Lookup(a, "");
        Assert.Equal(before, await AuditCountAsync());
    }

    [Fact]
    public async Task Search_matches_unaccented_names_codes_and_barcodes_and_stays_in_the_store()
    {
        var a = await AdminA();
        var category = await Scalar<long>("select c.id from categories c where c.name = 'Đồ uống' and store_id = (select id from stores where store_code = 'TH01')");
        var unit = await Scalar<long>("select u.id from units u where u.name = 'Chai' and store_id = (select id from stores where store_code = 'TH01')");
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/products", new { name = "Sữa tươi", categoryId = category, unitId = unit, salePrice = 9000, barcode = "SUA123456" }, a)).StatusCode);

        async Task<List<string>> Names(string token, string search)
        {
            var json = await Json(await Get($"/api/products?search={Uri.EscapeDataString(search)}&pageSize=100", token));
            return json.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToList();
        }
        Assert.Equal(["Sữa tươi"], await Names(a, "sua"));
        Assert.Equal(["Sữa tươi"], await Names(a, "SỮA"));
        Assert.Equal(["Sữa tươi"], await Names(a, "ua tuo"));
        Assert.Equal(["Sữa tươi"], await Names(a, "sua12"));
        Assert.Equal(["Nước suối 500ml"], await Names(a, "sp000001"));
        Assert.Equal(["Mì gói"], await Names(a, "8934563138164"));
        Assert.Empty(await Names(a, "%"));
        Assert.Empty(await Names(a, "_"));
        Assert.Empty(await Names(await AdminB(), "sua"));
        Assert.Equal(["Mì gói"], await Names(await AdminB(), "mi goi"));
    }

    private Task SetBarcode(string code, string barcode) =>
        Exec("update products set barcode = @b where store_id = (select id from stores where store_code = 'TH01') and code = @c", ("b", barcode), ("c", code));

    [Fact]
    public async Task Upc_a_and_ean13_with_leading_zero_are_the_same_code_in_both_directions()
    {
        var a = await AdminA();
        await SetBarcode("SP000001", "0123456789012");
        await SetBarcode("SP000003", "987654321098");
        Assert.Equal("SP000001", (await Json(await Lookup(a, "123456789012"))).GetProperty("code").GetString());
        Assert.Equal("SP000003", (await Json(await Lookup(a, "0987654321098"))).GetProperty("code").GetString());
        Assert.Equal("Approved", (await Json(await Lookup(a, "0123456789012"))).GetProperty("approvalStatus").GetString());
    }

    [Fact]
    public async Task Thirteen_digits_without_leading_zero_are_not_truncated()
    {
        var a = await AdminA();
        await SetBarcode("SP000001", "123456789012");
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "1123456789012")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "23456789012")).StatusCode);
    }

    [Fact]
    public async Task Rejected_or_deleted_products_are_not_found_by_barcode_and_lookup_writes_no_audit()
    {
        var a = await AdminA();
        await SetBarcode("SP000005", "0123456789012");
        await Exec("update products set approval_status = 'Rejected', reviewed_by = (select id from users where username = 'admin'), reviewed_at = now(), reject_reason = 'x' where code = 'SP000005' and store_id = (select id from stores where store_code = 'TH01')");
        await SetBarcode("SP000003", "5555555555555");
        await Exec("update products set is_deleted = true, deleted_at = now() where code = 'SP000003' and store_id = (select id from stores where store_code = 'TH01')");
        var before = await AuditCountAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "123456789012")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lookup(a, "5555555555555")).StatusCode);
        Assert.Equal(before, await AuditCountAsync());
    }

    [Fact]
    public async Task Pending_product_is_found_and_reports_its_approval_status()
    {
        await SetBarcode("SP000005", "0123456789012");
        Assert.Equal("Pending", (await Json(await Lookup(await AdminA(), "123456789012"))).GetProperty("approvalStatus").GetString());
    }
}
