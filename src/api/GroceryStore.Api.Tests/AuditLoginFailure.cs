using System.Net;
using System.Text.Json;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class AuditLoginFailure(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<object?> FailedStoreId(string username)
    {
        var cid = NewCorrelationId();
        await Post("/api/auth/login", new { username, password = "Sai@12345" }, correlationId: cid);
        var rows = await AuditRowsAsync(cid);
        var row = Assert.Single(rows);
        Assert.Equal("Failure", row["result"]);
        return row["store_id"];
    }

    [Fact]
    public async Task Failed_login_never_carries_a_store_id()
    {
        Assert.Null(await FailedStoreId("nv1"));
        Assert.Null(await FailedStoreId("admin"));
        Assert.Null(await FailedStoreId("khong.ton.tai"));
        await Exec("update users set status = 'Locked' where username = 'nv1'");
        Assert.Null(await FailedStoreId("nv1"));
    }

    [Fact]
    public async Task Store_admin_cannot_see_staff_failed_login_but_super_admin_can()
    {
        await FailedStoreId("nv1");
        var admin = await Get("/api/audit-logs?username=nv1&result=Failure", await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal(0, (await Json(admin)).GetProperty("items").GetArrayLength());

        var root = await Get("/api/audit-logs?username=nv1&result=Failure", await TokenAsync("root", null));
        Assert.True((await Json(root)).GetProperty("items").GetArrayLength() >= 1);
    }
}
