using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Data;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class PasswordTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private const string NewPass = "Moi@5678";

    private async Task<string> ResetTokenAsync(string username, int minutes = 30)
    {
        var token = TokenService.NewRefreshToken();
        await Exec("insert into password_reset_tokens (user_id, token_hash, expires_at) select id, @h, now() + make_interval(mins => @m) from users where username = @u",
            ("h", TokenService.Hash(token)), ("m", minutes), ("u", username));
        return token;
    }

    private Task<HttpResponseMessage> Change(string? token, string current, string next, string? confirm = null, string? cid = null) =>
        Post("/api/account/change-password", new { currentPassword = current, newPassword = next, confirmPassword = confirm ?? next }, token, correlationId: cid);

    [Fact]
    public async Task Change_password_keeps_current_session_and_revokes_the_others()
    {
        var a = await LoginAsync("admin2");
        var b = await LoginAsync("admin2", client: "App");
        var cid = NewCorrelationId();
        var response = await Change(a.AccessToken, DevSeeder.Password, NewPass, cid: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var fresh = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;

        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", fresh.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", a.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", b.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = b.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/login", new { username = "admin2", password = DevSeeder.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/login", new { username = "admin2", password = NewPass })).StatusCode);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("account.change_password", row["action"]);
        Assert.Equal("Success", row["result"]);
    }

    [Fact]
    public async Task Change_password_rejects_wrong_current_same_or_weak_password_and_audits_failure()
    {
        var token = (await LoginAsync("admin2")).AccessToken;
        var cid = NewCorrelationId();
        var wrong = await Change(token, "Sai@0000", NewPass, cid: cid);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Contains("currentPassword", (await Problem(wrong)).Errors!.Keys);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("VALIDATION_FAILED", row["error_code"]);

        var same = await Change(token, DevSeeder.Password, DevSeeder.Password);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, same.StatusCode);
        Assert.Contains("newPassword", (await Problem(same)).Errors!.Keys);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Change(token, DevSeeder.Password, "abcdefgh")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Change(token, DevSeeder.Password, NewPass, "Khac@1234")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Change(null, DevSeeder.Password, NewPass)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", token)).StatusCode); // vẫn chưa đổi gì
    }

    [Fact]
    public async Task Forgot_password_replies_neutrally_and_only_creates_a_token_for_an_active_admin_email()
    {
        await CreateUserAsync("locked1", GroceryStore.Api.Domain.UserRole.Admin, null, DevSeeder.Password, GroceryStore.Api.Domain.UserStatus.Locked);
        var messages = new List<string>();
        foreach (var email in new[] { "ADMIN2@example.test", "nobody@example.test", "locked1@example.test" })
        {
            var cid = NewCorrelationId();
            var response = await Post("/api/auth/forgot-password", new { email }, correlationId: cid);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            messages.Add((await Json(response)).GetProperty("message").GetString()!);
            Assert.Equal("Success", Assert.Single(await AuditRowsAsync(cid))["result"]);
        }
        Assert.Single(messages.Distinct());
        Assert.Equal(1, await Scalar<long>("select count(*) from password_reset_tokens"));
        Assert.Equal(1, await Scalar<long>("select count(*) from password_reset_tokens t join users u on u.id = t.user_id where u.username = 'admin2'"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/auth/forgot-password", new { email = "khong-hop-le" })).StatusCode);
    }

    [Fact]
    public async Task Reset_link_works_once_then_is_rejected()
    {
        var old = await LoginAsync("admin2");
        var token = await ResetTokenAsync("admin2");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/auth/reset-password", new { token, newPassword = "abcdefgh", confirmPassword = "abcdefgh" })).StatusCode);

        var ok = await Post("/api/auth/reset-password", new { token, newPassword = NewPass, confirmPassword = NewPass });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/login", new { username = "admin2", password = NewPass })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/login", new { username = "admin2", password = DevSeeder.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = old.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", old.AccessToken)).StatusCode);

        var again = await Post("/api/auth/reset-password", new { token, newPassword = "Khac@9999", confirmPassword = "Khac@9999" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, again.StatusCode);
        Assert.Equal("RESET_TOKEN_INVALID", (await Problem(again)).Code);
    }

    [Fact]
    public async Task Reset_link_older_than_30_minutes_or_unknown_is_rejected()
    {
        var expired = await ResetTokenAsync("admin2", -1);
        var response = await Post("/api/auth/reset-password", new { token = expired, newPassword = NewPass, confirmPassword = NewPass });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("RESET_TOKEN_INVALID", (await Problem(response)).Code);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/auth/reset-password", new { token = "khong-ton-tai", newPassword = NewPass, confirmPassword = NewPass })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/login", new { username = "admin2", password = DevSeeder.Password })).StatusCode);
    }

    [Fact]
    public async Task Same_reset_link_used_twice_in_parallel_succeeds_once()
    {
        var token = await ResetTokenAsync("admin2");
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            Post("/api/auth/reset-password", new { token, newPassword = NewPass, confirmPassword = NewPass })));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
    }

    [Fact]
    public async Task A_new_forgot_request_invalidates_the_previous_link()
    {
        var first = await ResetTokenAsync("admin2");
        await Post("/api/auth/forgot-password", new { email = "admin2@example.test" });
        var response = await Post("/api/auth/reset-password", new { token = first, newPassword = NewPass, confirmPassword = NewPass });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task While_must_change_password_only_change_password_logout_refresh_and_me_are_allowed()
    {
        await Exec("update users set must_change_password = true where username = 'admin2'");
        var login = await LoginAsync("admin2");
        Assert.True(login.User.MustChangePassword);
        var blocked = await Get("/api/staff", login.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", (await Problem(blocked)).Code);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", (await Problem(await Post("/api/auth/select-store", new { storeId = 1 }, login.AccessToken))).Code);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", login.AccessToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/refresh", new { refreshToken = login.RefreshToken })).StatusCode);

        var changed = await Change(login.AccessToken, DevSeeder.Password, NewPass);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var fresh = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.False(fresh.User.MustChangePassword);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/staff", fresh.AccessToken)).StatusCode);
    }
}
