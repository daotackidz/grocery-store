using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ScaleLookupTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> Staff() => TokenForStoreAsync("nv2", "TH01");
    private Task<HttpResponseMessage> Lookup(string token, string q) => Get($"/api/products/lookup?q={q}", token);
    private Task<HttpResponseMessage> Sell(string token, object[] items) =>
        Post("/api/invoices", new { clientRequestId = Guid.NewGuid(), paymentMethod = "Transfer", items }, token);

    private async Task AssertError(HttpResponseMessage r, HttpStatusCode status, string code, string detail)
    {
        Assert.Equal(status, r.StatusCode);
        var p = await Problem(r);
        Assert.Equal(code, p.Code);
        Assert.Equal(detail, p.Detail);
    }

    [Fact]
    public async Task Valid_label_returns_product_and_amount_and_samples_fail_with_own_codes()
    {
        var ok = await Lookup(await Staff(), "2000123450001");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var json = await Json(ok);
        Assert.Equal("Thịt heo", json.GetProperty("name").GetString());
        Assert.Equal(45000, json.GetProperty("scaleAmount").GetDecimal());
        Assert.Equal("00123", json.GetProperty("scaleCode").GetString());

        await AssertError(await Lookup(await AdminA(), "2000123450009"), HttpStatusCode.UnprocessableEntity, "SCALE_INVALID", "Mã cân không hợp lệ");
        await AssertError(await Lookup(await AdminA(), "2000999450006"), HttpStatusCode.NotFound, "SCALE_PRODUCT_NOT_FOUND", "Không tìm thấy hàng cân mã 00999");
        await AssertError(await Lookup(await AdminA(), "2000123000008"), HttpStatusCode.UnprocessableEntity, "SCALE_ZERO_PRICE", "Tem cân có giá 0");
        Assert.False((await Json(await Lookup(await AdminA(), "SP000001"))).TryGetProperty("scaleAmount", out _));
    }

    [Fact]
    public async Task Price_unit_10_multiplies_value()
    {
        await Exec("update stores set scale_price_unit = 10 where store_code = 'TH01'");
        Assert.Equal(45000, (await Json(await Lookup(await AdminA(), "2000123045009"))).GetProperty("scaleAmount").GetDecimal());
    }

    [Fact]
    public async Task Disabled_store_treats_label_as_plain_barcode()
    {
        await Exec("update stores set scale_enabled = false where store_code = 'TH01'");
        await AssertError(await Lookup(await AdminA(), "2000123450001"), HttpStatusCode.NotFound, "NOT_FOUND", "Không tìm thấy sản phẩm.");
    }

    [Fact]
    public async Task Direct_barcode_match_wins_over_scale_decoding()
    {
        await Exec("update products set barcode = '2000123450001' where code = 'SP000001' and store_id = (select id from stores where store_code = 'TH01')");
        var json = await Json(await Lookup(await AdminA(), "2000123450001"));
        Assert.Equal("SP000001", json.GetProperty("code").GetString());
        Assert.False(json.TryGetProperty("scaleAmount", out _));
    }

    [Fact]
    public async Task Invoice_with_two_scale_labels_makes_two_lines_ignores_client_price_and_leaves_stock_untouched()
    {
        var heo = await Scalar<long>("select id from products where scale_code = '00123'");
        var ledgerBefore = await Scalar<long>("select count(*) from stock_movements");
        var response = await Sell(await Staff(), [new { scaleBarcode = "2000123450001", unitPrice = 1 }, new { scaleBarcode = "2000123300009", productId = 999, quantity = 5 }]);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(75000, body.GetProperty("totalAmount").GetDecimal());
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.All(items, i =>
        {
            Assert.True(i.GetProperty("isScaleItem").GetBoolean());
            Assert.Equal(1, i.GetProperty("quantity").GetInt32());
            Assert.Equal(heo, i.GetProperty("productId").GetInt64());
        });
        Assert.Equal(45000, items[0].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(30000, items[1].GetProperty("lineTotal").GetDecimal());
        Assert.Equal(ledgerBefore, await Scalar<long>("select count(*) from stock_movements"));
        Assert.Equal(0, await Scalar<int>("select stock_qty from products where id = @i", ("i", heo)));

        var again = await Json(await Get($"/api/invoices/{body.GetProperty("id").GetInt64()}", await AdminA()));
        Assert.True(again.GetProperty("items")[0].GetProperty("isScaleItem").GetBoolean());
    }

    [Fact]
    public async Task Invoice_mixes_regular_and_scale_lines_and_regular_lines_are_not_flagged()
    {
        var sp = await Scalar<long>("select id from products where code = 'SP000001' and store_id = (select id from stores where store_code = 'TH01')");
        var response = await Sell(await Staff(), [new { productId = sp, quantity = 2, unitPrice = 5000 }, new { scaleBarcode = "2000123450001" }]);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(55000, body.GetProperty("totalAmount").GetDecimal());
        Assert.False(body.GetProperty("items")[0].GetProperty("isScaleItem").GetBoolean());
        Assert.Equal(98, await Scalar<int>("select stock_qty from products where id = @i", ("i", sp)));
    }

    [Fact]
    public async Task Invoice_scale_errors_have_own_codes_and_save_nothing()
    {
        var staff = await Staff();
        await AssertError(await Sell(staff, [new { scaleBarcode = "2000123450009" }]), HttpStatusCode.UnprocessableEntity, "SCALE_INVALID", "Mã cân không hợp lệ");
        await AssertError(await Sell(staff, [new { scaleBarcode = "2000123000008" }]), HttpStatusCode.UnprocessableEntity, "SCALE_ZERO_PRICE", "Tem cân có giá 0");
        await AssertError(await Sell(staff, [new { scaleBarcode = "2000999450006" }]), HttpStatusCode.UnprocessableEntity, "SCALE_PRODUCT_NOT_FOUND", "Không tìm thấy hàng cân mã 00999");
        await Exec("update stores set scale_prefix = '21' where store_code = 'TH01'");
        await AssertError(await Sell(staff, [new { scaleBarcode = "2000123450001" }]), HttpStatusCode.Conflict, "SCALE_CONFIG_CHANGED", "Cấu hình mã cân đã thay đổi, vui lòng quét lại tem.");
        Assert.Equal(0, await Scalar<long>("select count(*) from invoices"));
    }

    [Fact]
    public async Task Other_store_cannot_use_store_a_scale_code()
    {
        await Exec("update stores set scale_enabled = true where store_code = 'TH02'");
        await AssertError(await Lookup(await TokenForStoreAsync("admin", "TH02"), "2000123450001"), HttpStatusCode.NotFound, "SCALE_PRODUCT_NOT_FOUND", "Không tìm thấy hàng cân mã 00123");
    }
}
