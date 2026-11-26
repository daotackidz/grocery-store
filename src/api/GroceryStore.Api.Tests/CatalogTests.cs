using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class CatalogTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> AdminB() => TokenForStoreAsync("admin", "TH02");
    private Task<long> CategoryId(string store, string name) =>
        Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = @s and c.name = @n", ("s", store), ("n", name));
    private Task<long> UnitId(string store, string name) =>
        Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = @s and u.name = @n", ("s", store), ("n", name));

    private Task<HttpResponseMessage> PostCategory(string token, string name, string? note = null, string? cid = null) =>
        Post("/api/categories", new { name, note }, token, correlationId: cid);

    private async Task<long> NewCategory(string token, string name) => (await Json(await PostCategory(token, name))).GetProperty("id").GetInt64();

    [Fact]
    public async Task Lists_show_product_counts_and_only_the_selected_store()
    {
        var a = await Json(await Get("/api/categories", await AdminA()));
        var items = a.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, items.Count);
        Assert.Equal(await Scalar<long>("select count(*) from products p join categories c on c.id = p.category_id where c.name = 'Đồ uống' and p.store_id = c.store_id and c.store_id = (select id from stores where store_code = 'TH01')"),
            items.Single(i => i.GetProperty("name").GetString() == "Đồ uống").GetProperty("productCount").GetInt64());
        var b = await Json(await Get("/api/categories", await AdminB()));
        Assert.Equal(["Đồ uống"], b.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()));
        var units = await Json(await Get("/api/units", await TokenForStoreAsync("nv1", "TH01")));
        Assert.Equal(4, units.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/categories", (await LoginAsync("root")).AccessToken)).StatusCode); // chưa chọn cửa hàng
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/units")).StatusCode);
    }

    [Fact]
    public async Task Cross_store_ids_are_404_names_may_repeat_across_stores_and_unassigned_token_is_403()
    {
        var bId = await CategoryId("TH02", "Đồ uống");
        var a = await AdminA();
        var put = await Send(HttpMethod.Put, $"/api/categories/{bId}", new { name = "Hack" }, a);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/categories/{bId}", null, a)).StatusCode);
        var unitB = await UnitId("TH02", "Chai");
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/api/units/{unitB}", new { name = "Hack" }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/units/{unitB}", null, a)).StatusCode);
        Assert.Equal("Đồ uống", await Scalar<string>("select name from categories where id = @i", ("i", bId)));
        Assert.Equal(0, await Scalar<long>("select count(*) from categories where is_deleted"));

        // UC08-6: cửa hàng B tạo trùng tên với A được; A trùng tên A thì không.
        Assert.Equal(HttpStatusCode.Created, (await PostCategory(await AdminB(), "Bánh kẹo")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostCategory(await AdminB(), "đồ uống")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/categories", await TokenForStoreAsync("admin2", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Duplicate_names_are_rejected_case_insensitively_after_trimming()
    {
        var a = await AdminA();
        var dup = await PostCategory(a, "  GIA VỊ ");
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("NAME_DUPLICATED", (await Problem(dup)).Code);
        Assert.Equal(HttpStatusCode.Conflict, (await Post("/api/units", new { name = "KG" }, a)).StatusCode);

        var created = await PostCategory(a, "  Rau củ  ", "Ghi chú ");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.Equal("Rau củ", body.GetProperty("name").GetString());
        Assert.Equal("Ghi chú", body.GetProperty("note").GetString());
        var id = body.GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Put, $"/api/categories/{id}", new { name = "gia vị" }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/categories/{id}", new { name = "RAU CỦ", note = (string?)null }, a)).StatusCode); // đổi hoa/thường chính nó
    }

    [Fact]
    public async Task Validation_rejects_empty_and_too_long_names()
    {
        var a = await AdminA();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PostCategory(a, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PostCategory(a, new string('x', 101))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostCategory(a, new string('y', 100))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/units", new { name = new string('x', 31) }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/units", new { name = new string('y', 30) }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/units", new { name = "" }, a)).StatusCode);
    }

    [Fact]
    public async Task Two_parallel_posts_with_the_same_name_create_exactly_one_row()
    {
        var a = await AdminA();
        var categories = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => PostCategory(a, "Song song")));
        Assert.Equal(1, categories.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, categories.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await Scalar<long>("select count(*) from categories where name = 'Song song'"));

        var units = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Post("/api/units", new { name = "songsong" }, a)));
        Assert.Equal(1, units.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(1, units.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await Scalar<long>("select count(*) from units where name = 'songsong'"));
    }

    [Fact]
    public async Task Staff_with_flag_off_cannot_write_flag_on_can_create_and_edit_but_never_delete()
    {
        var off = await TokenForStoreAsync("nv1", "TH01");
        var on = await TokenForStoreAsync("nv2", "TH01");
        Assert.Equal(HttpStatusCode.Forbidden, (await PostCategory(off, "Cờ tắt")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/api/units", new { name = "cờ tắt" }, off)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/api/categories/{await CategoryId("TH01", "Gia vị")}", new { name = "X" }, off)).StatusCode);

        var created = await PostCategory(on, "Cờ bật");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await Json(created)).GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/categories/{id}", new { name = "Cờ bật 2" }, on)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/units", new { name = "cờ bật" }, on)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/api/categories/{id}", null, on)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/api/categories/{id}", null, off)).StatusCode);
    }

    [Fact]
    public async Task Delete_is_soft_blocked_while_products_use_it_and_frees_the_name_afterwards()
    {
        var a = await AdminA();
        var inUse = await CategoryId("TH01", "Đồ uống");
        var cid = NewCorrelationId();
        var blocked = await Send(HttpMethod.Delete, $"/api/categories/{inUse}", null, a, correlationId: cid);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        var problem = await Problem(blocked);
        Assert.Equal("IN_USE", problem.Code);
        Assert.Matches(@"Còn \d+ sản phẩm", problem.Detail);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("Catalog", row["action_group"]);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(HttpMethod.Delete, $"/api/units/{await UnitId("TH01", "Chai")}", null, a)).StatusCode);

        var id = await NewCategory(a, "Tạm");
        var okCid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/categories/{id}", null, a, correlationId: okCid)).StatusCode);
        var ok = Assert.Single(await AuditRowsAsync(okCid));
        Assert.Equal("catalog.category_delete", ok["action"]);
        Assert.Equal("Success", ok["result"]);
        Assert.Equal(1, await Scalar<long>("select count(*) from categories where id = @i and is_deleted and deleted_at is not null and deleted_by is not null", ("i", id)));
        var list = await Json(await Get("/api/categories", a));
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetInt64() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/categories/{id}", null, a)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, $"/api/categories/{id}", new { name = "Sửa" }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await PostCategory(a, "Tạm")).StatusCode);

        var unit = (await Json(await Post("/api/units", new { name = "thùng" }, a))).GetProperty("id").GetInt64();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/units/{unit}", null, a)).StatusCode);
    }

    [Fact]
    public async Task Each_successful_write_produces_exactly_one_Success_audit_row_with_changes()
    {
        var a = await AdminA();
        var createCid = NewCorrelationId();
        var created = await PostCategory(a, "Kiểm toán", "cũ", createCid);
        var id = (await Json(created)).GetProperty("id").GetInt64();
        var row = Assert.Single(await AuditRowsAsync(createCid));
        Assert.Equal("catalog.category_create", row["action"]);
        Assert.Equal(id.ToString(), row["entity_id"]);

        var updateCid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Put, $"/api/categories/{id}", new { name = "Kiểm toán 2", note = "mới" }, a, correlationId: updateCid)).StatusCode);
        var update = Assert.Single(await AuditRowsAsync(updateCid));
        Assert.Equal("catalog.category_update", update["action"]);
        Assert.Contains("Kiểm toán 2", (string)update["changes"]!);

        var unitCid = NewCorrelationId();
        await Post("/api/units", new { name = "kiểm" }, a, correlationId: unitCid);
        Assert.Equal("catalog.unit_create", Assert.Single(await AuditRowsAsync(unitCid))["action"]);
    }

    [Fact]
    public async Task Admin_cannot_write_in_an_inactive_store()
    {
        var b = await StoreIdAsync("TH02");
        await Exec("update stores set is_active = false where id = @b", ("b", b));
        var response = await PostCategory(await AdminB(), "Không được");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("STORE_INACTIVE", (await Problem(response)).Code);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/categories", await AdminB())).StatusCode);
    }
}
