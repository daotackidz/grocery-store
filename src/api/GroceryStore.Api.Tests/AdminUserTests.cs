using System.Net;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class AdminUserTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<long> UserId(string username) => Scalar<long>("select id from users where username = @u", ("u", username));

    private async Task<HttpResponseMessage> Lock(string token, string username, string action = "lock", string? cid = null) =>
        await Post($"/api/admin/users/{await UserId(username)}/{action}", null, token, correlationId: cid);

    private async Task<HttpResponseMessage> Role(string token, string username, string role) =>
        await Send(HttpMethod.Put, $"/api/admin/users/{await UserId(username)}/role", new { role }, token);

    [Fact]
    public async Task Last_active_super_admin_cannot_be_locked_or_demoted()
    {
        var root = await TokenAsync("root", null);
        var cid = NewCorrelationId();
        var locked = await Lock(root, "root", cid: cid);
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Equal("LAST_SUPERADMIN", (await Problem(locked)).Code);
        Assert.Equal("Failure", Assert.Single(await AuditRowsAsync(cid))["result"]);
        Assert.Equal("LAST_SUPERADMIN", (await Problem(await Role(root, "root", "Admin"))).Code);
        Assert.Equal("SuperAdmin", await Scalar<string>("select role from users where username = 'root'"));
        Assert.Equal("Active", await Scalar<string>("select status from users where username = 'root'"));
    }

    [Fact]
    public async Task With_a_second_super_admin_lock_unlock_and_role_change_work_and_revoke_sessions()
    {
        await CreateUserAsync("sa2", UserRole.SuperAdmin, null, DevSeeder.Password, UserStatus.Active, await StoreIdAsync("TH01"));
        var root = await TokenAsync("root", null);
        var sa2 = await LoginAsync("sa2");
        var cid = NewCorrelationId();
        var locked = await Lock(root, "sa2", cid: cid);
        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);
        Assert.Equal("Locked", (await Json(locked)).GetProperty("status").GetString());
        Assert.Equal("admin_user.lock", Assert.Single(await AuditRowsAsync(cid))["action"]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", sa2.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = sa2.RefreshToken })).StatusCode);
        Assert.Equal("ACCOUNT_LOCKED", (await Problem(await Post("/api/auth/login", new { username = "sa2", password = DevSeeder.Password }))).Code);
        Assert.Equal(HttpStatusCode.Conflict, (await Lock(root, "sa2")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Lock(root, "sa2", "unlock")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Lock(root, "sa2", "unlock")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Role(root, "sa2", "Admin")).StatusCode);
        Assert.Equal("Admin", (await LoginAsync("sa2")).User.Role);
        Assert.Equal(HttpStatusCode.Conflict, (await Role(root, "sa2", "Admin")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Role(root, "sa2", "Staff")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Role(root, "sa2", "SuperAdmin")).StatusCode);
    }

    [Fact]
    public async Task Cannot_lock_the_last_active_admin_of_any_store()
    {
        var root = await TokenAsync("root", null);
        var b = await StoreIdAsync("TH02"); // root + admin
        await Exec("delete from user_stores where user_id = (select id from users where username = 'root') and store_id = @b", ("b", b));
        var response = await Lock(root, "admin");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("LAST_ADMIN", (await Problem(response)).Code);
        Assert.Equal("Active", await Scalar<string>("select status from users where username = 'admin'"));
        // admin2 chỉ thuộc TH01, nơi còn root và admin: khóa được.
        Assert.Equal(HttpStatusCode.OK, (await Lock(root, "admin2")).StatusCode);
    }

    [Fact]
    public async Task Only_super_admin_can_call_and_staff_or_unknown_ids_are_404()
    {
        var root = await TokenAsync("root", null);
        Assert.Equal(HttpStatusCode.Forbidden, (await Lock(await TokenForStoreAsync("admin", "TH01"), "admin2")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Lock(await TokenForStoreAsync("nv1", "TH01"), "admin2")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/admin/users/1/lock", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Lock(root, "nv1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post("/api/admin/users/99999/lock", null, root)).StatusCode);
    }

    [Fact]
    public async Task Two_parallel_locks_of_the_last_two_super_admins_succeed_only_once()
    {
        await CreateUserAsync("sa2", UserRole.SuperAdmin, null, DevSeeder.Password, UserStatus.Active, await StoreIdAsync("TH01"));
        var rootToken = await TokenAsync("root", null);
        var sa2Token = await TokenAsync("sa2", null);
        var results = await Task.WhenAll(Lock(rootToken, "sa2"), Lock(sa2Token, "root"));
        // Request chậm hơn bị 409 (đếm lại) hoặc 401 (token của chính tài khoản vừa bị khóa).
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, await Scalar<long>("select count(*) from users where role = 'SuperAdmin' and status = 'Active'"));
    }

    [Fact]
    public async Task Admin_list_reports_the_system_wide_count_of_active_super_admins()
    {
        var root = await TokenAsync("root", null);
        var a = await StoreIdAsync("TH01");
        Task<int> Count() => Json(Get($"/api/admin/stores/{a}/admins", root).Result).ContinueWith(t => t.Result.GetProperty("activeSuperAdminCount").GetInt32());
        Assert.Equal(1, await Count());
        await CreateUserAsync("sa2", UserRole.SuperAdmin, null, DevSeeder.Password, UserStatus.Active, await StoreIdAsync("TH02")); // chỉ gán ở cửa hàng khác
        Assert.Equal(2, await Count());
        Assert.Equal(HttpStatusCode.OK, (await Lock(root, "sa2")).StatusCode);
        Assert.Equal(1, await Count());
    }
}
