using System.Net;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StaffTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<long> UserId(string username) => Scalar<long>("select id from users where username = @u", ("u", username));

    private async Task<HttpResponseMessage> Act(string method, string token, string username, string action, object? body = null, string? cid = null) =>
        await Send(HttpMethod.Parse(method), $"/api/staff/{await UserId(username)}{action}", body ?? (method == "POST" ? new { } : null), token, correlationId: cid);

    [Fact]
    public async Task List_returns_only_staff_of_the_selected_store_with_paging_and_search()
    {
        var a = await Json(await Get("/api/staff", await AdminA()));
        Assert.Equal(["nv1", "nv2"], a.GetProperty("items").EnumerateArray().Select(s => s.GetProperty("username").GetString()).Order());
        Assert.Equal(2, a.GetProperty("totalItems").GetInt32());
        var b = await Json(await Get("/api/staff", await TokenForStoreAsync("admin", "TH02")));
        Assert.Equal(["nvb1"], b.GetProperty("items").EnumerateArray().Select(s => s.GetProperty("username").GetString()));

        var search = await Json(await Get("/api/staff?q=NV2&pageSize=1", await AdminA()));
        Assert.Equal(["nv2"], search.GetProperty("items").EnumerateArray().Select(s => s.GetProperty("username").GetString()));
        var paged = await Json(await Get("/api/staff?pageSize=1&page=2", await AdminA()));
        Assert.Equal(2, paged.GetProperty("totalPages").GetInt32());
        Assert.Equal(1, paged.GetProperty("items").GetArrayLength());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/staff?pageSize=101", await AdminA())).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Get("/api/staff?status=abc", await AdminA())).StatusCode);
    }

    [Fact]
    public async Task Access_control_staff_role_missing_store_and_unassigned_store()
    {
        var staff = await Get("/api/staff", await TokenForStoreAsync("nv1", "TH01"));
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
        Assert.Equal("FORBIDDEN", (await Problem(staff)).Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/api/staff", new { fullName = "X", username = "xx", password = "Abcd1234" }, await TokenForStoreAsync("nv1", "TH01"))).StatusCode);

        var none = await Get("/api/staff", (await LoginAsync("root")).AccessToken);
        Assert.Equal("STORE_NOT_SELECTED", (await Problem(none)).Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await Post("/api/staff", new { fullName = "X", username = "xx", password = "Abcd1234" }, (await LoginAsync("root")).AccessToken)).StatusCode);

        var unassigned = await Get("/api/staff", await TokenForStoreAsync("admin2", "TH02"));
        Assert.Equal(HttpStatusCode.Forbidden, unassigned.StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", (await Problem(unassigned)).Code);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/staff")).StatusCode);
    }

    [Fact]
    public async Task Token_of_store_A_cannot_touch_staff_of_store_B()
    {
        var token = await AdminA();
        foreach (var (method, action, body) in new (string, string, object?)[]
                 {
                     ("PUT", "", new { fullName = "Hack", canManageProducts = true }), ("POST", "/lock", null),
                     ("POST", "/unlock", null), ("POST", "/reset-password", new { password = "Hack@1234" }),
                     ("POST", "/transfer", new { targetStoreId = await StoreIdAsync("TH02") }),
                 })
        {
            var cid = NewCorrelationId();
            var response = await Act(method, token, "nvb1", action, body, cid);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);
        }
        Assert.Equal("Active", await Scalar<string>("select status from users where username = 'nvb1'"));
        Assert.Equal(await StoreIdAsync("TH02"), await Scalar<long>("select store_id from users where username = 'nvb1'"));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(HttpMethod.Put, "/api/staff/99999", new { fullName = "X", canManageProducts = false }, token)).StatusCode);
        // Admin không phải Staff cũng không sửa được qua API này.
        Assert.Equal(HttpStatusCode.NotFound, (await Act("POST", token, "admin2", "/lock")).StatusCode);
    }

    [Fact]
    public async Task Create_staff_in_selected_store_forces_password_change_and_rejects_duplicate_usernames()
    {
        var token = await AdminA();
        var cid = NewCorrelationId();
        var created = await Post("/api/staff", new { fullName = "Nhân viên mới", username = "nvnew", password = "Tam@12345", canManageProducts = true }, token, correlationId: cid);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await Json(created);
        Assert.True(body.GetProperty("mustChangePassword").GetBoolean());
        Assert.True(body.GetProperty("canManageProducts").GetBoolean());
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("staff.create", row["action"]);
        Assert.Equal("Staff", row["action_group"]);
        Assert.Equal(await StoreIdAsync("TH01"), row["store_id"]);

        var login = await LoginAsync("nvnew", "Tam@12345", "App");
        Assert.True(login.User.MustChangePassword);
        Assert.Equal("TH01", login.Store!.StoreCode);
        var inB = await Json(await Get("/api/staff", await TokenForStoreAsync("admin", "TH02")));
        Assert.DoesNotContain(inB.GetProperty("items").EnumerateArray(), s => s.GetProperty("username").GetString() == "nvnew");

        var dup = await Post("/api/staff", new { fullName = "X", username = "NVB1", password = "Tam@12345" }, token);
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        Assert.Equal("USERNAME_DUPLICATED", (await Problem(dup)).Code);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/staff", new { fullName = "", username = "a b", password = "yeu" }, token)).StatusCode);
    }

    [Fact]
    public async Task Update_staff_changes_name_and_product_flag_only()
    {
        var token = await AdminA();
        var response = await Act("PUT", token, "nv1", "", new { fullName = "Tên mới", canManageProducts = true });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Tên mới", body.GetProperty("fullName").GetString());
        Assert.True(body.GetProperty("canManageProducts").GetBoolean());
        Assert.Equal("nv1", body.GetProperty("username").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Act("PUT", token, "nv1", "", new { fullName = "", canManageProducts = true })).StatusCode);
    }

    [Fact]
    public async Task Lock_invalidates_the_old_token_and_blocks_login_until_unlocked()
    {
        var staffLogin = await LoginAsync("nv1", client: "App");
        var oldToken = await TokenForStoreAsync("nv1", "TH01");
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", oldToken)).StatusCode);

        var cid = NewCorrelationId();
        var locked = await Act("POST", await AdminA(), "nv1", "/lock", null, cid);
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Equal("Locked", (await Json(locked)).GetProperty("status").GetString());
        Assert.Equal("staff.lock", Assert.Single(await AuditRowsAsync(cid))["action"]);

        var rejected = await Get("/api/me", oldToken);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        Assert.Equal("TOKEN_VERSION_MISMATCH", (await Problem(rejected)).Code);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = staffLogin.RefreshToken })).StatusCode);
        var login = await Post("/api/auth/login", new { username = "nv1", password = DevSeeder.Password }, client: "App");
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal("ACCOUNT_LOCKED", (await Problem(login)).Code);
        Assert.Equal(HttpStatusCode.Conflict, (await Act("POST", await AdminA(), "nv1", "/lock")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Act("POST", await AdminA(), "nv1", "/unlock")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Act("POST", await AdminA(), "nv1", "/unlock")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/login", new { username = "nv1", password = DevSeeder.Password }, client: "App")).StatusCode);
    }

    [Fact]
    public async Task Reset_password_invalidates_old_password_and_sessions_and_forces_change()
    {
        var oldToken = await TokenForStoreAsync("nv1", "TH01");
        var cid = NewCorrelationId();
        var reset = await Act("POST", await AdminA(), "nv1", "/reset-password", new { password = "Tam@98765" }, cid);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal("staff.reset_password", Assert.Single(await AuditRowsAsync(cid))["action"]);
        Assert.DoesNotContain("Tam@98765", System.Text.Json.JsonSerializer.Serialize(await RowsAsync("select * from audit_logs where correlation_id = @c", ("c", cid))));

        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", oldToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/login", new { username = "nv1", password = DevSeeder.Password }, client: "App")).StatusCode);
        Assert.True((await LoginAsync("nv1", "Tam@98765", "App")).User.MustChangePassword);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Act("POST", await AdminA(), "nv1", "/reset-password", new { password = "yeu" })).StatusCode);
    }

    [Fact]
    public async Task Transfer_moves_staff_resets_flag_revokes_sessions_and_records_history()
    {
        var oldToken = await TokenForStoreAsync("nv2", "TH01"); // nv2 có can_manage_products
        var b = await StoreIdAsync("TH02");
        var cid = NewCorrelationId();
        var moved = await Act("POST", await AdminA(), "nv2", "/transfer", new { targetStoreId = b }, cid);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.False((await Json(moved)).GetProperty("canManageProducts").GetBoolean());
        Assert.Equal("staff.transfer", Assert.Single(await AuditRowsAsync(cid))["action"]);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", oldToken)).StatusCode);
        var login = await LoginAsync("nv2", client: "App");
        Assert.Equal("TH02", login.Store!.StoreCode);
        Assert.False(login.User.CanManageProducts);
        Assert.Equal(1, await Scalar<long>("select count(*) from staff_transfers t join users u on u.id = t.user_id where u.username = 'nv2' and t.to_store_id = @b", ("b", b)));

        var inA = await Json(await Get("/api/staff", await AdminA()));
        Assert.DoesNotContain(inA.GetProperty("items").EnumerateArray(), s => s.GetProperty("username").GetString() == "nv2");
        var inB = await Json(await Get("/api/staff", await TokenForStoreAsync("admin", "TH02")));
        Assert.Contains(inB.GetProperty("items").EnumerateArray(), s => s.GetProperty("username").GetString() == "nv2");
    }

    [Fact]
    public async Task Transfer_is_rejected_for_unmanaged_inactive_or_same_target_and_for_staff()
    {
        var b = await StoreIdAsync("TH02");
        var a = await StoreIdAsync("TH01");
        // admin2 chỉ quản lý TH01: cửa hàng đích TH02 và cửa hàng không tồn tại đều 403.
        var denied = await Act("POST", await TokenForStoreAsync("admin2", "TH01"), "nv1", "/transfer", new { targetStoreId = b });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", (await Problem(denied)).Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await Act("POST", await AdminA(), "nv1", "/transfer", new { targetStoreId = 99999 })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Act("POST", await AdminA(), "nv1", "/transfer", new { targetStoreId = a })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Act("POST", await TokenForStoreAsync("nv1", "TH01"), "nv2", "/transfer", new { targetStoreId = b })).StatusCode);

        await Exec("update stores set is_active = false where id = @b", ("b", b));
        var inactive = await Act("POST", await AdminA(), "nv1", "/transfer", new { targetStoreId = b });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inactive.StatusCode);
        Assert.Equal(a, await Scalar<long>("select store_id from users where username = 'nv1'"));
        Assert.Equal(0, await Scalar<long>("select count(*) from staff_transfers"));
    }
}
