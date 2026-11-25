using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Features.Auth;
using GroceryStore.Api.Tests.Support;
using Microsoft.IdentityModel.JsonWebTokens;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StoreContextTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private static string Claim(string jwt, string type) => new JsonWebToken(jwt).Claims.FirstOrDefault(c => c.Type == type)?.Value ?? "";

    private Task<HttpResponseMessage> SelectStore(string token, long storeId, string? refreshToken = null, string? cid = null) =>
        Post("/api/auth/select-store", new { storeId, refreshToken }, token, correlationId: cid);

    [Fact]
    public async Task Me_lists_only_assigned_stores_with_colors_and_last_store()
    {
        var login = await LoginAsync("root");
        var me = await Json(await Get("/api/me", login.AccessToken));
        Assert.Equal("root", me.GetProperty("user").GetProperty("username").GetString());
        Assert.Equal(JsonValueKindNull, me.GetProperty("currentStoreId").ValueKind);
        Assert.Equal(JsonValueKindNull, me.GetProperty("lastStoreId").ValueKind);
        var stores = me.GetProperty("stores").EnumerateArray().ToList();
        Assert.Equal(["TH01", "TH02"], stores.Select(s => s.GetProperty("storeCode").GetString()).OrderBy(s => s));
        Assert.Equal("#D97757", stores.Single(s => s.GetProperty("storeCode").GetString() == "TH01").GetProperty("color").GetString());

        var b = await StoreIdAsync("TH02");
        var selected = (await (await SelectStore(login.AccessToken, b)).Content.ReadFromJsonAsync<AuthResponse>())!;
        var after = await Json(await Get("/api/me", selected.AccessToken));
        Assert.Equal(b, after.GetProperty("currentStoreId").GetInt64());
        Assert.Equal(b, after.GetProperty("lastStoreId").GetInt64());
    }

    private const System.Text.Json.JsonValueKind JsonValueKindNull = System.Text.Json.JsonValueKind.Null;

    [Fact]
    public async Task Admin_with_one_store_sees_only_that_store_and_staff_sees_their_own()
    {
        var admin2 = await Json(await Get("/api/me", (await LoginAsync("admin2")).AccessToken));
        Assert.Equal(["TH01"], admin2.GetProperty("stores").EnumerateArray().Select(s => s.GetProperty("storeCode").GetString()));
        var staff = await Json(await Get("/api/me", (await LoginAsync("nvb1", client: "App")).AccessToken));
        Assert.Equal(["TH02"], staff.GetProperty("stores").EnumerateArray().Select(s => s.GetProperty("storeCode").GetString()));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me")).StatusCode);
    }

    [Fact]
    public async Task Select_store_issues_a_token_for_that_store_and_writes_one_Success_row()
    {
        var login = await LoginAsync("root");
        var b = await StoreIdAsync("TH02");
        var cid = NewCorrelationId();
        var response = await SelectStore(login.AccessToken, b, login.RefreshToken, cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("TH02", body.Store!.StoreCode);
        Assert.False(body.RequiresStoreSelection);
        Assert.Equal(b.ToString(), Claim(body.AccessToken, "store_id"));

        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/require-store", body.AccessToken)).StatusCode);
        Assert.Equal(b, (await Json(await Get("/api/_test/store", body.AccessToken))).GetProperty("storeId").GetInt64());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Post("/api/auth/refresh", new { refreshToken = login.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/auth/refresh", new { refreshToken = body.RefreshToken })).StatusCode);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("auth.select_store", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal(b, row["store_id"]);
        Assert.Equal(b.ToString(), row["entity_id"]);
    }

    [Fact]
    public async Task Old_token_stays_valid_for_the_old_store_after_switching()
    {
        var a = await StoreIdAsync("TH01");
        var inA = await TokenAsync("root", a);
        await SelectStore(inA, await StoreIdAsync("TH02"));
        Assert.Equal(a, (await Json(await Get("/api/_test/store", inA))).GetProperty("storeId").GetInt64());
    }

    [Fact]
    public async Task Selecting_a_store_that_is_not_assigned_returns_403_and_a_Security_row()
    {
        var login = await LoginAsync("admin2"); // chỉ gán TH01
        var b = await StoreIdAsync("TH02");
        var cid = NewCorrelationId();
        var response = await SelectStore(login.AccessToken, b, null, cid);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", (await Problem(response)).Code);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("CROSS_STORE_ACCESS", row["error_code"]);
        Assert.Equal("Failure", row["result"]);

        Assert.Equal(HttpStatusCode.Forbidden, (await SelectStore(login.AccessToken, 987654)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SelectStore((await LoginAsync("nv1", client: "App")).AccessToken, b)).StatusCode);
    }

    [Fact]
    public async Task Token_switched_to_an_unassigned_store_gets_403_and_a_Security_audit_row()
    {
        var other = await CreateStoreAsync("TH09");
        var forged = await TokenAsync("admin2", other.Id); // chữ ký hợp lệ nhưng cửa hàng chưa được gán
        var cid = NewCorrelationId();
        var response = await Get("/api/me", forged, cid);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("CROSS_STORE_ACCESS", (await Problem(response)).Code);

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("Warning", row["level"]);
        Assert.Equal("CROSS_STORE_ACCESS", row["error_code"]);
        Assert.Equal("admin2", row["username"]);
        Assert.Equal(await StoreIdAsync("TH01"), row["store_id"]); // cửa hàng của người thực hiện

        // Staff thuộc A mang token của B và cửa hàng không tồn tại đều bị chặn.
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/_test/store", await TokenForStoreAsync("nv1", "TH02"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Get("/api/_test/store", await TokenAsync("admin", 424242))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/store", await TokenForStoreAsync("admin", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Inactive_store_blocks_staff_but_admin_can_still_select_and_view_it()
    {
        var inactive = await CreateStoreAsync("TH08", active: false);
        await CreateUserAsync("staff08", UserRole.Staff, inactive.Id);
        await CreateUserAsync("admin08", UserRole.Admin, null, DevSeeder.Password, UserStatus.Active, inactive.Id, await StoreIdAsync("TH01"));

        var staffToken = await TokenAsync("staff08", inactive.Id);
        var blocked = await Get("/api/_test/store", staffToken);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("STORE_INACTIVE", (await Problem(blocked)).Code);

        var login = await LoginAsync("admin08");
        Assert.True(login.RequiresStoreSelection);
        var me = await Json(await Get("/api/me", login.AccessToken));
        Assert.Contains(me.GetProperty("stores").EnumerateArray(), s => s.GetProperty("storeCode").GetString() == "TH08" && !s.GetProperty("isActive").GetBoolean());
        var selected = await SelectStore(login.AccessToken, inactive.Id);
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        var body = (await selected.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.False(body.Store!.IsActive);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/store", body.AccessToken)).StatusCode);
    }

    [Fact]
    public async Task Unassigning_an_admin_by_version_bump_invalidates_the_token_for_that_store()
    {
        var token = await TokenForStoreAsync("admin2", "TH01");
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", token)).StatusCode);
        await Exec("delete from user_stores where user_id = (select id from users where username = 'admin2'); update users set token_version = token_version + 1 where username = 'admin2'");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/me", token)).StatusCode);
    }
}
