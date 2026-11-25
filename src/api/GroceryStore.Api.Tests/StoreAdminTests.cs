using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StoreAdminTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> Root() => TokenAsync("root", null);

    private Task<HttpResponseMessage> CreateStore(string token, string code, string name = "Cửa hàng mới", string? color = "#2E9191", string? cid = null) =>
        Post("/api/admin/stores", new { storeCode = code, name, address = "1 Đường A", phone = "0900000000", color }, token, correlationId: cid);

    private Task<HttpResponseMessage> NewAdmin(string token, long storeId, string username, string email, string role = "Admin") =>
        Post($"/api/admin/stores/{storeId}/admins",
            new { fullName = "QTV " + username, username, email, password = "Tam@12345", role }, token);

    [Fact]
    public async Task Only_super_admin_can_call_store_and_admin_endpoints()
    {
        var root = await Root();
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/admin/stores", root)).StatusCode);
        foreach (var user in new[] { "admin", "nv1" })
        {
            var token = await TokenForStoreAsync(user, "TH01");
            var list = await Get("/api/admin/stores", token);
            Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
            Assert.Equal("FORBIDDEN", (await Problem(list)).Code);
            Assert.Equal(HttpStatusCode.Forbidden, (await CreateStore(token, "TH77")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await NewAdmin(token, await StoreIdAsync("TH01"), "x1", "x1@example.test")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Delete, $"/api/admin/stores/{await StoreIdAsync("TH01")}/admins/1", null, token)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/admin/stores")).StatusCode);
        // Token mang cửa hàng chưa được gán vẫn bị chặn (BR-42).
        var other = await CreateStoreAsync("TH09");
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/admin/stores", await TokenAsync("root", other.Id))).StatusCode);
    }

    [Fact]
    public async Task Create_store_validates_rejects_duplicate_codes_and_audits()
    {
        var root = await Root();
        var cid = NewCorrelationId();
        var created = await CreateStore(root, "TH05", "Tạp hóa E", "#6b4d9e", cid);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.Equal("TH05", body.GetProperty("storeCode").GetString());
        Assert.Equal("#6B4D9E", body.GetProperty("color").GetString());
        Assert.Equal(0, body.GetProperty("adminCount").GetInt32());
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("store.create", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal(body.GetProperty("id").GetInt64().ToString(), row["entity_id"]);

        var list = await Json(await Get("/api/admin/stores", root));
        Assert.Contains(list.GetProperty("items").EnumerateArray(), s => s.GetProperty("storeCode").GetString() == "TH05");

        var dupCid = NewCorrelationId();
        var dup = await CreateStore(root, "TH05", cid: dupCid);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("STORE_CODE_DUPLICATED", (await Problem(dup)).Code);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(dupCid))["result"]);

        foreach (var bad in new[] { "th06", "T", "TH0000000000", "TH-1", "" })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await CreateStore(root, bad)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await CreateStore(root, "TH06", "", "#2E9191")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await CreateStore(root, "TH06", "x", "#123456")).StatusCode);
    }

    [Fact]
    public async Task Update_store_changes_fields_but_store_code_is_immutable()
    {
        var root = await Root();
        var id = await StoreIdAsync("TH02");
        var ok = await Send(HttpMethod.Put, $"/api/admin/stores/{id}", new { storeCode = "TH02", name = "Tạp hóa B2", address = "Số 2", phone = "0911", color = "#788C5D" }, root);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var updated = await Json(ok);
        Assert.Equal("Tạp hóa B2", updated.GetProperty("name").GetString());
        Assert.Equal("#788C5D", updated.GetProperty("color").GetString());

        var changeCode = await Send(HttpMethod.Put, $"/api/admin/stores/{id}", new { storeCode = "ZZ99", name = "X", color = "#788C5D" }, root);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, changeCode.StatusCode);
        Assert.Contains("storeCode", (await Problem(changeCode)).Errors!.Keys);
        Assert.Equal("TH02", await Scalar<string>("select store_code from stores where id = @i", ("i", id)));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, "/api/admin/stores/99999", new { name = "X" }, root)).StatusCode);
    }

    [Fact]
    public async Task Deactivate_blocks_staff_of_that_store_and_activate_restores_them()
    {
        var root = await Root();
        var id = await StoreIdAsync("TH02");
        var staff = await TokenForStoreAsync("nvb1", "TH02");
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{id}/deactivate", null, root, correlationId: cid)).StatusCode);
        Assert.Equal("store.deactivate", Assert.Single(await AuditRowsAsync(cid))["action"]);
        var blocked = await Get("/api/_test/store", staff);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("STORE_INACTIVE", (await Problem(blocked)).Code);
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"/api/admin/stores/{id}/deactivate", null, root)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{id}/activate", null, root)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/store", staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"/api/admin/stores/{id}/activate", null, root)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post("/api/admin/stores/99999/activate", null, root)).StatusCode);
    }

    [Fact]
    public async Task Assign_existing_admin_makes_the_store_visible_to_them()
    {
        var root = await Root();
        var b = await StoreIdAsync("TH02");
        var assigned = await Post($"/api/admin/stores/{b}/admins", new { username = "ADMIN2" }, root);
        Assert.Equal(HttpStatusCode.Created, assigned.StatusCode);
        var login = await LoginAsync("admin2");
        Assert.True(login.RequiresStoreSelection);
        var me = await Json(await Get("/api/me", login.AccessToken));
        Assert.Equal(2, me.GetProperty("stores").GetArrayLength());

        var dup = await Post($"/api/admin/stores/{b}/admins", new { username = "admin2" }, root);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/admin/stores/{b}/admins", new { username = "nv1" }, root)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/admin/stores/{b}/admins", new { username = "khongco" }, root)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/admin/stores/{b}/admins", new { }, root)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post("/api/admin/stores/99999/admins", new { username = "admin2" }, root)).StatusCode);

        var admins = await Json(await Get($"/api/admin/stores/{b}/admins", root));
        Assert.Contains(admins.GetProperty("items").EnumerateArray(), a => a.GetProperty("username").GetString() == "admin2");
    }

    [Fact]
    public async Task Create_new_admin_only_sees_the_assigned_store_and_must_change_password()
    {
        var root = await Root();
        var store = await CreateStore(root, "TH06");
        var storeId = (await Json(store)).GetProperty("id").GetInt64();
        var created = await NewAdmin(root, storeId, "qtv1", "Qtv1@Example.test");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var login = await LoginAsync("qtv1", "Tam@12345");
        Assert.False(login.RequiresStoreSelection);
        Assert.Equal("TH06", login.Store!.StoreCode);
        Assert.Equal("Admin", login.User.Role);
        Assert.True(login.User.MustChangePassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/admin/stores", login.AccessToken)).StatusCode);

        Assert.Equal("USERNAME_DUPLICATED", (await Problem(await NewAdmin(root, storeId, "QTV1", "khac@example.test"))).Code);
        Assert.Equal("EMAIL_DUPLICATED", (await Problem(await NewAdmin(root, storeId, "qtv2", "qtv1@example.test"))).Code);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await NewAdmin(root, storeId, "qtv3", "qtv3@example.test", "Staff")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/admin/stores/{storeId}/admins",
            new { fullName = "A", username = "qtv4", email = "qtv4@example.test", password = "yeu", role = "Admin" }, root)).StatusCode);

        var sa = await NewAdmin(root, storeId, "qtv5", "qtv5@example.test", "SuperAdmin");
        Assert.Equal(HttpStatusCode.Created, sa.StatusCode);
        Assert.Equal("SuperAdmin", (await LoginAsync("qtv5", "Tam@12345")).User.Role);
    }

    [Fact]
    public async Task Remove_admin_revokes_their_sessions_for_that_store_and_keeps_the_other_store()
    {
        var root = await Root();
        var a = await StoreIdAsync("TH01");
        var admin = await LoginAsync("admin");
        var adminToken = await TokenForStoreAsync("admin", "TH01");
        var adminId = admin.User.Id;
        var cid = NewCorrelationId();
        var removed = await Send(HttpMethod.Delete, $"/api/admin/stores/{a}/admins/{adminId}", null, root, correlationId: cid);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal("store.admin_remove", Assert.Single(await AuditRowsAsync(cid))["action"]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", adminToken)).StatusCode);
        var relogin = await LoginAsync("admin");
        Assert.False(relogin.RequiresStoreSelection);
        Assert.Equal("TH02", relogin.Store!.StoreCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Delete, $"/api/admin/stores/{a}/admins/{adminId}", null, root)).StatusCode);
    }

    [Fact]
    public async Task Cannot_remove_the_last_active_admin_of_a_store()
    {
        var root = await Root();
        var b = await StoreIdAsync("TH02"); // root + admin
        var rootId = await Scalar<long>("select id from users where username = 'root'");
        var adminId = await Scalar<long>("select id from users where username = 'admin'");
        Assert.Equal(HttpStatusCode.NoContent, (await Send(HttpMethod.Delete, $"/api/admin/stores/{b}/admins/{adminId}", null, root)).StatusCode);

        var cid = NewCorrelationId();
        var last = await Send(HttpMethod.Delete, $"/api/admin/stores/{b}/admins/{rootId}", null, await TokenAsync("root", null), correlationId: cid);
        Assert.Equal(HttpStatusCode.Conflict, last.StatusCode);
        Assert.Equal("LAST_ADMIN", (await Problem(last)).Code);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(cid))["result"]);
        Assert.Equal(1, await Scalar<long>("select count(*) from user_stores where store_id = @s", ("s", b)));
    }

    [Fact]
    public async Task A_locked_remaining_admin_does_not_count_as_active()
    {
        var root = await Root();
        var a = await StoreIdAsync("TH01"); // root, admin, admin2
        await Exec("update users set status = 'Locked' where username in ('admin', 'admin2')");
        var rootId = await Scalar<long>("select id from users where username = 'root'");
        var response = await Send(HttpMethod.Delete, $"/api/admin/stores/{a}/admins/{rootId}", null, root);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Two_parallel_removals_of_the_last_two_admins_succeed_only_once()
    {
        var root = await Root();
        var storeId = (await Json(await CreateStore(root, "TH07"))).GetProperty("id").GetInt64();
        var ids = new List<long>();
        foreach (var n in new[] { "par1", "par2" })
            ids.Add((await Json(await NewAdmin(root, storeId, n, $"{n}@example.test"))).GetProperty("userId").GetInt64());

        var results = await Task.WhenAll(ids.Select(id => Send(HttpMethod.Delete, $"/api/admin/stores/{storeId}/admins/{id}", null, root)));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.NoContent));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(1, await Scalar<long>("select count(*) from user_stores where store_id = @s", ("s", storeId)));
    }
}
