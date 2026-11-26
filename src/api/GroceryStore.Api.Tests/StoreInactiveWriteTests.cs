using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class StoreInactiveWriteTests(PostgresFixture pg) : ApiTestBase(pg)
{
    [Fact]
    public async Task Admin_in_an_inactive_store_can_read_but_not_write_until_it_is_reactivated()
    {
        var root = await TokenAsync("root", null);
        var b = await StoreIdAsync("TH02");
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/deactivate", null, root)).StatusCode);

        var selected = await Post("/api/auth/select-store", new { storeId = b }, (await LoginAsync("admin")).AccessToken);
        Assert.Equal(HttpStatusCode.OK, selected.StatusCode);
        var token = (await Json(selected)).GetProperty("accessToken").GetString()!;
        var before = await Scalar<long>("select count(*) from users");

        var cid = NewCorrelationId();
        var blocked = await Post("/api/staff", new { fullName = "Z", username = "nvz", password = "Tam@12345", canManageProducts = false }, token, correlationId: cid);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("STORE_INACTIVE", (await Problem(blocked)).Code);
        Assert.Equal(before, await Scalar<long>("select count(*) from users"));
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("STORE_INACTIVE", row["error_code"]);

        var staffId = await Scalar<long>("select id from users where username = 'nvb1'");
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Put, $"/api/staff/{staffId}", new { fullName = "X", canManageProducts = false }, token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/staff", token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/me", token)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/activate", null, root)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post("/api/staff", new { fullName = "Z", username = "nvz", password = "Tam@12345", canManageProducts = false }, token)).StatusCode);
    }

    [Fact]
    public async Task Super_admin_can_still_reactivate_a_store_while_it_is_selected()
    {
        var b = await StoreIdAsync("TH02");
        var token = await TokenAsync("root", b);
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/deactivate", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/activate", null, token)).StatusCode);
    }

    [Fact]
    public async Task Store_inactive_rows_follow_endpoint_group_not_security()
    {
        var root = await TokenAsync("root", null);
        var b = await StoreIdAsync("TH02");
        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/deactivate", null, root)).StatusCode);
        try
        {
            var staff = await TokenForStoreAsync("nvb1", "TH02");
            await AssertRow(HttpMethod.Get, "/api/products", null, staff, "Catalog");

            var adminB = (await Json(await Post("/api/auth/select-store", new { storeId = b }, (await LoginAsync("admin")).AccessToken)))
                .GetProperty("accessToken").GetString()!;
            await AssertRow(HttpMethod.Post, "/api/categories", new { name = "Mới" }, adminB, "Catalog");

            var cid = NewCorrelationId();
            var login = await Post("/api/auth/login", new { username = "nvb1", password = GroceryStore.Api.Data.DevSeeder.Password }, client: "App", correlationId: cid);
            Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
            var row = Assert.Single(await AuditRowsAsync(cid));
            Assert.Equal("STORE_INACTIVE", row["error_code"]);
            Assert.Equal("Auth", row["action_group"]);
        }
        finally
        {
            await Post($"/api/admin/stores/{b}/activate", null, root);
        }
    }

    private async Task AssertRow(HttpMethod method, string path, object? body, string token, string group)
    {
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(method, path, body, token, correlationId: cid)).StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("STORE_INACTIVE", row["error_code"]);
        Assert.Equal(group, row["action_group"]);
    }
}
