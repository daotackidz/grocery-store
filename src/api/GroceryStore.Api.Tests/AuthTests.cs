using GroceryStore.Api.Data;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

// Mỗi test có database riêng (xUnit tạo lại lớp cho từng test), nên test thay đổi dữ liệu không ảnh hưởng nhau.
[Collection("pg")]
public class AuthTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private static string Claim(string jwt, string type) =>
        new JsonWebToken(jwt).Claims.FirstOrDefault(c => c.Type == type)?.Value ?? "";

    private async Task<HttpResponseMessage> Login(string username, string password = DevSeeder.Password, string client = "Web", string? cid = null) =>
        await Post("/api/auth/login", new { username, password }, client: client, correlationId: cid);

    [Fact]
    public async Task Setup_status_is_false_and_setup_is_closed_once_accounts_exist()
    {
        Assert.False((await Json(await Get("/api/auth/setup-status"))).GetProperty("needsSetup").GetBoolean());
        var response = await Post("/api/auth/setup", new
        {
            storeName = "Khác", storeCode = "KH01", fullName = "Người Khác", username = "khac", email = "khac@example.test",
            password = "Pass@1234", confirmPassword = "Pass@1234",
        });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("FORBIDDEN", (await Problem(response)).Code);
        Assert.Equal(6, await Scalar<int>("select count(*) from users"));
    }

    [Fact]
    public async Task Admin_with_two_stores_must_select_a_store_and_login_writes_one_Success_row()
    {
        var cid = NewCorrelationId();
        var body = (await (await Login("root", cid: cid)).Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.True(body.RequiresStoreSelection);
        Assert.Null(body.Store);
        Assert.Equal("SuperAdmin", body.User.Role);
        Assert.Equal("", Claim(body.AccessToken, "store_id"));
        Assert.Equal("1", Claim(body.AccessToken, "ver"));
        Assert.False(string.IsNullOrEmpty(body.RefreshToken));
        Assert.Equal(900, body.ExpiresIn);

        var rows = await AuditRowsAsync(cid);
        var row = Assert.Single(rows);
        Assert.Equal("auth.login", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal("root", row["username"]);
    }

    [Fact]
    public async Task Admin_with_one_store_and_staff_go_straight_into_their_store()
    {
        var a = await StoreIdAsync("TH01");
        var admin2 = await LoginAsync("admin2");
        Assert.False(admin2.RequiresStoreSelection);
        Assert.Equal("TH01", admin2.Store!.StoreCode);
        Assert.Equal(a.ToString(), Claim(admin2.AccessToken, "store_id"));

        var staff = await LoginAsync("nv1", client: "App");
        Assert.Equal(a.ToString(), Claim(staff.AccessToken, "store_id"));
        Assert.Equal("Staff", Claim(staff.AccessToken, "role"));
        Assert.Equal(await StoreIdAsync("TH02"), (await LoginAsync("nvb1", client: "App")).Store!.Id);
    }

    [Fact]
    public async Task Staff_cannot_log_in_on_web_but_can_on_app()
    {
        var response = await Login("nv1", client: "Web");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var p = await Problem(response);
        Assert.Equal("FORBIDDEN", p.Code);
        Assert.Equal("Tài khoản không có quyền truy cập web quản trị.", p.Detail);
        Assert.Equal(HttpStatusCode.OK, (await Login("nv1", client: "App")).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_give_the_same_401()
    {
        var wrong = await Login("admin2", "Sai@12345");
        var unknown = await Login("khong.co", "Sai@12345");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var (pw, pu) = (await Problem(wrong), await Problem(unknown));
        Assert.Equal("AUTH_INVALID", pw.Code);
        Assert.Equal(pw.Detail, pu.Detail);
        Assert.Equal("Tên đăng nhập hoặc mật khẩu không đúng.", pw.Detail);
    }

    [Fact]
    public async Task Username_is_case_insensitive_and_empty_fields_fail_validation()
    {
        Assert.Equal(HttpStatusCode.OK, (await Login("ADMIN2")).StatusCode);
        var response = await Login("", "");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var p = await Problem(response);
        Assert.Contains("username", p.Errors!.Keys);
        Assert.Contains("password", p.Errors.Keys);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_15_minutes_even_with_the_right_password()
    {
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login("nv2", "Sai@12345", "App")).StatusCode);

        var locked = await Login("nv2", DevSeeder.Password, "App");
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        Assert.Equal("ACCOUNT_LOCKED", (await Problem(locked)).Code);
        var minutes = await Scalar<double>("select extract(epoch from (lockout_until - now())) / 60 from users where username = 'nv2'");
        Assert.InRange(minutes, 14, 15.1);

        await Exec("update users set lockout_until = now() - interval '1 minute' where username = 'nv2'");
        Assert.Equal(HttpStatusCode.OK, (await Login("nv2", DevSeeder.Password, "App")).StatusCode);
        Assert.Equal(0, await Scalar<int>("select failed_login_count from users where username = 'nv2'"));
    }

    [Fact]
    public async Task Successful_login_resets_the_failure_counter()
    {
        for (var i = 0; i < 4; i++) await Login("admin2", "Sai@12345");
        Assert.Equal(4, await Scalar<int>("select failed_login_count from users where username = 'admin2'"));
        await LoginAsync("admin2");
        Assert.Equal(0, await Scalar<int>("select failed_login_count from users where username = 'admin2'"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("admin2", "Sai@12345")).StatusCode);
    }

    [Fact]
    public async Task Locked_account_and_inactive_store_are_rejected_with_specific_messages()
    {
        await Exec("update users set status = 'Locked' where username = 'admin2'");
        var locked = await Login("admin2");
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);
        var p = await Problem(locked);
        Assert.Equal("ACCOUNT_LOCKED", p.Code);
        Assert.Equal("Tài khoản đã bị khóa, liên hệ chủ cửa hàng.", p.Detail);

        await Exec("update stores set is_active = false where store_code = 'TH02'");
        var staff = await Login("nvb1", client: "App");
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
        var sp = await Problem(staff);
        Assert.Equal("STORE_INACTIVE", sp.Code);
        Assert.Equal("Cửa hàng đã ngưng hoạt động.", sp.Detail);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_rejects_reuse()
    {
        var first = await LoginAsync("admin2");
        var response = await Post("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var second = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(first.Store!.Id, second.Store!.Id);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", second.AccessToken)).StatusCode);

        var reuse = await Post("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal("REFRESH_TOKEN_INVALID", (await Problem(reuse)).Code);
        Assert.Equal(1, await Scalar<int>("select count(*) from refresh_tokens where replaced_by_id is not null"));
    }

    [Fact]
    public async Task Refresh_tokens_are_stored_only_as_sha256_hashes()
    {
        var login = await LoginAsync("admin2");
        Assert.Equal(0, await Scalar<int>("select count(*) from refresh_tokens where token_hash = @t", ("t", login.RefreshToken)));
        Assert.Equal(1, await Scalar<int>("select count(*) from refresh_tokens where length(token_hash) = 64"));
        Assert.Equal(30, Math.Round(await Scalar<double>("select extract(epoch from (expires_at - now())) / 86400 from refresh_tokens")));
    }

    [Fact]
    public async Task Parallel_refresh_with_the_same_token_lets_only_one_win()
    {
        var login = await LoginAsync("admin2");
        var tasks = Enumerable.Range(0, 6).Select(_ => Post("/api/auth/refresh", new { refreshToken = login.RefreshToken })).ToArray();
        var codes = (await Task.WhenAll(tasks)).Select(r => r.StatusCode).ToList();
        Assert.Equal(1, codes.Count(c => c == HttpStatusCode.OK));
        Assert.Equal(5, codes.Count(c => c == HttpStatusCode.Unauthorized));
    }

    [Fact]
    public async Task Expired_or_unknown_refresh_token_is_rejected_and_logged()
    {
        var login = await LoginAsync("admin2");
        await Exec("update refresh_tokens set expires_at = now() - interval '1 second'");
        var cid = NewCorrelationId();
        var expired = await Post("/api/auth/refresh", new { refreshToken = login.RefreshToken }, correlationId: cid);
        Assert.Equal("REFRESH_TOKEN_INVALID", (await Problem(expired)).Code);
        Assert.Equal("REFRESH_TOKEN_INVALID", (await Problem(await Post("/api/auth/refresh", new { refreshToken = "khong-co" }))).Code);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("Auth", row["action_group"]);
    }

    [Fact]
    public async Task Second_login_keeps_the_first_session_and_logout_ends_only_its_own()
    {
        var first = await LoginAsync("admin");
        var second = await LoginAsync("admin");
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", first.AccessToken)).StatusCode);
        var refreshed = await Post("/api/auth/refresh", new { refreshToken = first.RefreshToken });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        await Post("/api/auth/logout", new { refreshToken = second.RefreshToken }, second.AccessToken);
        var firstNow = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/refresh", new { refreshToken = firstNow.RefreshToken })).StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token_and_writes_one_Success_row()
    {
        var login = await LoginAsync("admin2");
        var cid = NewCorrelationId();
        var response = await Post("/api/auth/logout", new { refreshToken = login.RefreshToken }, login.AccessToken, correlationId: cid);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = login.RefreshToken })).StatusCode);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("auth.logout", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal("admin2", row["username"]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/logout", new { refreshToken = "x" })).StatusCode);
    }

    [Fact]
    public async Task Bumping_token_version_or_locking_invalidates_existing_access_tokens()
    {
        var login = await LoginAsync("admin2");
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", login.AccessToken)).StatusCode);

        await Exec("update users set token_version = token_version + 1 where username = 'admin2'");
        var stale = await Get("/api/me", login.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, stale.StatusCode);
        Assert.Equal("TOKEN_VERSION_MISMATCH", (await Problem(stale)).Code);

        var fresh = await LoginAsync("admin2");
        Assert.Equal("2", Claim(fresh.AccessToken, "ver"));
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", fresh.AccessToken)).StatusCode);

        await Exec("update users set status = 'Locked' where username = 'admin2'");
        Assert.Equal("TOKEN_VERSION_MISMATCH", (await Problem(await Get("/api/me", fresh.AccessToken))).Code);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = fresh.RefreshToken })).StatusCode);
    }
}

[Collection("pg")]
public class AuthSetupTests(PostgresFixture pg) : ApiTestBase(pg, seed: false)
{
    private static object Valid(string suffix = "") => new
    {
        storeName = "Tạp hóa đầu tiên", storeCode = "TH01", fullName = "Chủ cửa hàng", username = "chu" + suffix,
        email = $"chu{suffix}@example.test", password = "Pass@1234", confirmPassword = "Pass@1234",
    };

    [Fact]
    public async Task Fresh_system_needs_setup_and_setup_creates_superadmin_store_and_session()
    {
        Assert.True((await Json(await Get("/api/auth/setup-status"))).GetProperty("needsSetup").GetBoolean());

        var cid = NewCorrelationId();
        var response = await Post("/api/auth/setup", Valid(), correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("SuperAdmin", body.User.Role);
        Assert.Equal("TH01", body.Store!.StoreCode);
        Assert.False(body.RequiresStoreSelection);

        Assert.Equal(1, await Scalar<int>("select count(*) from users where role = 'SuperAdmin'"));
        Assert.Equal(1, await Scalar<int>("select count(*) from stores where store_code = 'TH01'"));
        Assert.Equal(1, await Scalar<int>("select count(*) from user_stores"));
        Assert.False((await Json(await Get("/api/auth/setup-status"))).GetProperty("needsSetup").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", body.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/login", new { username = "chu", password = "Pass@1234" })).StatusCode);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("auth.setup", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal("chu", row["username"]);
        Assert.Equal(body.Store.Id, row["store_id"]);
    }

    [Fact]
    public async Task Setup_validates_input_and_creates_nothing_when_invalid()
    {
        var response = await Post("/api/auth/setup", new
        {
            storeName = "", storeCode = "th1", fullName = "", username = "chu", email = "khong-phai-email",
            password = "abcdefgh", confirmPassword = "khac",
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var errors = (await Problem(response)).Errors!;
        foreach (var key in new[] { "storeName", "storeCode", "fullName", "email", "password", "confirmPassword" })
            Assert.Contains(key, errors.Keys);
        Assert.Equal("Mật khẩu phải gồm cả chữ và số.", errors["password"][0]);
        Assert.Equal(0, await Scalar<int>("select count(*) from users"));
        Assert.Equal(0, await Scalar<int>("select count(*) from stores"));
    }

    [Fact]
    public async Task Two_parallel_setup_requests_let_exactly_one_succeed()
    {
        var tasks = Enumerable.Range(0, 2).Select(i => Post("/api/auth/setup", Valid(i.ToString()))).ToArray();
        var statuses = (await Task.WhenAll(tasks)).Select(r => r.StatusCode).OrderBy(s => s).ToList();
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Forbidden], statuses);
        Assert.Equal(1, await Scalar<int>("select count(*) from users"));
        Assert.Equal(1, await Scalar<int>("select count(*) from stores"));
    }

    [Fact]
    public async Task Many_parallel_setup_requests_still_create_one_account()
    {
        var tasks = Enumerable.Range(0, 8).Select(i => Post("/api/auth/setup", Valid(i.ToString()))).ToArray();
        var statuses = (await Task.WhenAll(tasks)).Select(r => r.StatusCode).ToList();
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(7, statuses.Count(s => s == HttpStatusCode.Forbidden));
        Assert.Equal(1, await Scalar<int>("select count(*) from users"));
    }
}
