using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class AuditQueryTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<JsonElement> List(string query, string token)
    {
        await FlushAuditAsync();
        var response = await Get("/api/audit-logs" + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }

    private static List<JsonElement> Items(JsonElement page) => page.GetProperty("items").EnumerateArray().ToList();

    private async Task<long> InsertAudit(long? storeId, string group = "Catalog", string level = "Warning", string result = "Failure", string? entityId = "42",
        string? changes = "{\"secret_field\":1}", string username = "ghost", string? errorCode = "VALIDATION_FAILED", string source = "Web", DateTime? at = null)
    {
        return await Scalar<long>("""
            insert into audit_logs (created_at, username, store_id, source, action, action_group, action_text, entity_type, entity_id, result, level, error_code, message, changes, correlation_id, http_method, path)
            values (@t, @u, @s, @src, 'test.action', @g, 'Hành động thử', 'Product', @e, @r, @l, @c, 'Chi tiết nghiệp vụ', @ch::jsonb, @cid, 'POST', '/api/products/42')
            returning id
            """, ("t", at ?? DateTime.UtcNow), ("u", username), ("s", storeId), ("src", source), ("g", group), ("e", entityId), ("r", result), ("l", level),
            ("c", errorCode), ("ch", changes), ("cid", Guid.NewGuid().ToString()));
    }

    [Fact]
    public async Task Admin_sees_only_current_store_rows_with_details_and_staff_is_forbidden_and_audited()
    {
        var storeA = await StoreIdAsync("TH01");
        var storeB = await StoreIdAsync("TH02");
        var ownId = await InsertAudit(storeA, username: "own");
        await InsertAudit(storeB, username: "other");
        await InsertAudit(null, group: "Auth", username: "nobody");

        var tokenA = await TokenForStoreAsync("admin", "TH01");
        var page = await List("", tokenA);
        var items = Items(page);
        Assert.All(items, i => Assert.Equal(storeA, i.GetProperty("storeId").GetInt64()));
        Assert.Contains(items, i => i.GetProperty("id").GetInt64() == ownId);
        Assert.DoesNotContain(items, i => i.GetProperty("username").GetString() is "other" or "nobody");

        var detail = await Get($"/api/audit-logs/{ownId}", tokenA);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var d = await Json(detail);
        Assert.Equal(1, d.GetProperty("changes").GetProperty("secret_field").GetInt32());
        Assert.Equal("42", d.GetProperty("entityId").GetString());
        Assert.Equal("/api/products/42", d.GetProperty("path").GetString());

        var otherRow = await Scalar<long>("select id from audit_logs where username = 'other'");
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/audit-logs/{otherRow}", tokenA)).StatusCode);

        var cid = NewCorrelationId();
        var staff = await Get("/api/audit-logs", await TokenForStoreAsync("nv2", "TH01"), cid);
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("FORBIDDEN", row["error_code"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get($"/api/audit-logs/{ownId}", await TokenForStoreAsync("nv2", "TH01"))).StatusCode);
    }

    [Fact]
    public async Task Cross_store_access_row_is_visible_to_actor_store_admin_but_not_to_other_store_admin()
    {
        var productB = await Scalar<long>("select p.id from products p join stores s on s.id = p.store_id where s.store_code = 'TH02' limit 1");
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/products/{productB}", await TokenForStoreAsync("nv2", "TH01"), cid)).StatusCode);
        await FlushAuditAsync();

        var inA = Items(await List($"?group=Security&search=CROSS_STORE", await TokenForStoreAsync("admin", "TH01")));
        Assert.Single(inA);
        var inB = Items(await List($"?group=Security&search=CROSS_STORE", await TokenForStoreAsync("admin", "TH02")));
        Assert.Empty(inB);
    }

    [Fact]
    public async Task Failed_login_is_system_scope_only_for_superadmin()
    {
        var wrong = await Post("/api/auth/login", new { username = "admin", password = "sai-mat-khau" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        await Post("/api/auth/login", new { username = "khong.ton.tai", password = "x" });

        var admin = Items(await List("?username=admin", await TokenForStoreAsync("admin", "TH01")));
        Assert.DoesNotContain(admin, i => i.GetProperty("result").GetString() == "Failure" && i.GetProperty("action").GetString()!.StartsWith("auth."));
        Assert.Empty(Items(await List("?username=khong.ton.tai", await TokenForStoreAsync("admin", "TH01"))));

        var root = await TokenAsync("root", null);
        var fails = Items(await List("?group=Auth&result=Failure", root));
        Assert.Contains(fails, i => i.GetProperty("username").GetString() == "admin" && i.GetProperty("storeId").ValueKind == JsonValueKind.Null && i.GetProperty("level").GetString() == "Warning");
        Assert.Contains(fails, i => i.GetProperty("username").GetString() == "khong.ton.tai");
        Assert.DoesNotContain("sai-mat-khau", JsonSerializer.Serialize(fails));
    }

    [Fact]
    public async Task Superadmin_sees_system_events_of_unassigned_stores_without_changes_or_entity_id()
    {
        var storeC = (await CreateStoreAsync("TH03")).Id;
        var storeA = await StoreIdAsync("TH01");
        var hiddenId = await InsertAudit(storeC, group: "Security", username: "intruder", errorCode: "FORBIDDEN");
        var businessC = await InsertAudit(storeC, group: "Catalog", username: "bizc");
        var systemAssigned = await InsertAudit(storeA, group: "System", level: "Error", username: "sysa", errorCode: "INTERNAL");

        var root = await TokenForStoreAsync("root", "TH01");
        var items = Items(await List("", root));
        var hidden = items.Single(i => i.GetProperty("id").GetInt64() == hiddenId);
        Assert.Equal(JsonValueKind.Null, hidden.GetProperty("entityId").ValueKind);
        Assert.Equal("FORBIDDEN", hidden.GetProperty("errorCode").GetString());
        Assert.Equal("intruder", hidden.GetProperty("username").GetString());
        Assert.DoesNotContain(items, i => i.GetProperty("id").GetInt64() == businessC);
        Assert.Equal("42", items.Single(i => i.GetProperty("id").GetInt64() == systemAssigned).GetProperty("entityId").GetString());

        var detail = await Json(await Get($"/api/audit-logs/{hiddenId}", root));
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("changes").ValueKind);
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("entityId").ValueKind);
        Assert.DoesNotContain("secret_field", detail.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await Get($"/api/audit-logs/{businessC}", root)).StatusCode);

        // không dò được entity_id của cửa hàng không được gán bằng từ khóa
        Assert.DoesNotContain(Items(await List("?search=42", root)), i => i.GetProperty("id").GetInt64() == hiddenId);

        var assignedDetail = await Json(await Get($"/api/audit-logs/{systemAssigned}", root));
        Assert.Equal(1, assignedDetail.GetProperty("changes").GetProperty("secret_field").GetInt32());
    }

    [Fact]
    public async Task Filters_work_and_default_window_is_24_hours()
    {
        var storeA = await StoreIdAsync("TH01");
        await InsertAudit(storeA, username: "Old.User", at: DateTime.UtcNow.AddHours(-30));
        await InsertAudit(storeA, username: "New.User", group: "Invoice", level: "Info", result: "Success", errorCode: null, entityId: "HD-1", source: "App");
        await InsertAudit(storeA, username: "Other.User", group: "Stock", level: "Warning", result: "Failure", errorCode: "VERSION_CONFLICT");
        var token = await TokenForStoreAsync("admin", "TH01");

        var users = Items(await List("?username=.user", token)).Select(i => i.GetProperty("username").GetString()).ToList();
        Assert.Contains("New.User", users);
        Assert.DoesNotContain("Old.User", users);

        var from = Uri.EscapeDataString(DateTime.UtcNow.AddHours(-48).ToString("O"));
        Assert.Contains(Items(await List($"?from={from}&username=old.user", token)), i => i.GetProperty("username").GetString() == "Old.User");
        var to = Uri.EscapeDataString(DateTime.UtcNow.AddHours(-40).ToString("O"));
        Assert.Empty(Items(await List($"?from={from}&to={to}&username=old.user", token)));

        Assert.Equal("New.User", Assert.Single(Items(await List("?username=.user&group=Invoice", token))).GetProperty("username").GetString());
        Assert.Equal("New.User", Assert.Single(Items(await List("?username=.user&result=Success", token))).GetProperty("username").GetString());
        Assert.Equal("Other.User", Assert.Single(Items(await List("?username=.user&group=Stock&level=Warning", token))).GetProperty("username").GetString());
        Assert.Equal("New.User", Assert.Single(Items(await List("?username=.user&source=App", token))).GetProperty("username").GetString());
        Assert.Equal("New.User", Assert.Single(Items(await List("?username=.user&search=HD-1", token))).GetProperty("username").GetString());
        Assert.Equal("Other.User", Assert.Single(Items(await List("?username=.user&search=version_conf", token))).GetProperty("username").GetString());
        Assert.Empty(Items(await List("?username=.user&search=version%conf", token)));

        var page = await List("?username=.user&pageSize=1", token);
        Assert.Equal(1, Items(page).Count);
        Assert.Equal(2, page.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, page.GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("?group=Nope")]
    [InlineData("?result=Nope")]
    [InlineData("?level=Nope")]
    [InlineData("?source=Nope")]
    [InlineData("?from=khong-phai-ngay")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=0")]
    public async Task Invalid_query_returns_422(string query)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/audit-logs" + query, await TokenForStoreAsync("admin", "TH01"))).StatusCode);
    }

    [Fact]
    public async Task Log_cannot_be_changed_or_deleted_through_the_api()
    {
        var id = await InsertAudit(await StoreIdAsync("TH01"));
        var token = await TokenForStoreAsync("admin", "TH01");
        foreach (var path in new[] { "/api/audit-logs", $"/api/audit-logs/{id}" })
        foreach (var method in new[] { HttpMethod.Put, HttpMethod.Delete, HttpMethod.Post, HttpMethod.Patch })
        {
            var response = await Send(method, path, new { }, token);
            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            Assert.Equal("METHOD_NOT_ALLOWED", (await Problem(response)).Code);
        }
        Assert.Equal(1, await Scalar<long>("select count(*) from audit_logs where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Admin_without_selected_store_is_rejected_but_superadmin_sees_system_scope()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/audit-logs", await TokenAsync("admin", null))).StatusCode);
        await InsertAudit(null, group: "Auth", username: "lạ");
        var items = Items(await List("?username=lạ", await TokenAsync("root", null)));
        Assert.Single(items);
    }
}
