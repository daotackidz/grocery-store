using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class AuditGroupTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task AssertFailureRow(HttpMethod method, string path, HttpStatusCode expected, string token)
    {
        var cid = NewCorrelationId();
        var response = await Send(method, path, null, token, correlationId: cid);
        Assert.Equal(expected, response.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]);
        Assert.NotEqual("System", row["action_group"]);
        Assert.NotEqual("Yêu cầu thất bại", row["action_text"]);
        Assert.NotEqual("system.error", row["action"]);
        Assert.NotEqual("stock.error", row["action"]);
    }

    [Fact]
    public async Task Audit_logs_validation_and_405_are_not_system()
    {
        var admin = await TokenForStoreAsync("admin", "TH01");
        await AssertFailureRow(HttpMethod.Get, "/api/audit-logs?page=0", HttpStatusCode.UnprocessableEntity, admin);
        await AssertFailureRow(HttpMethod.Put, "/api/audit-logs/1", HttpStatusCode.MethodNotAllowed, admin);
    }

    [Fact]
    public async Task Catalog_sync_dashboard_and_stock_ledger_failures_are_named()
    {
        var admin = await TokenForStoreAsync("admin", "TH01");
        await AssertFailureRow(HttpMethod.Get, "/api/catalog/sync?limit=0", HttpStatusCode.UnprocessableEntity, admin);
        await AssertFailureRow(HttpMethod.Get, "/api/dashboard", HttpStatusCode.Forbidden, await TokenForStoreAsync("nv1", "TH01"));
        await AssertFailureRow(HttpMethod.Get, "/api/stock-movements?type=X", HttpStatusCode.UnprocessableEntity, admin);
    }

    [Fact]
    public async Task Unknown_route_is_not_system()
    {
        await AssertFailureRow(HttpMethod.Get, "/api/khong-ton-tai", HttpStatusCode.NotFound, await TokenForStoreAsync("admin", "TH01"));
    }

    [Fact]
    public async Task Post_dashboard_405_is_security_method_not_allowed()
    {
        var admin = await TokenForStoreAsync("admin", "TH01");
        var cid = NewCorrelationId();
        var response = await Send(HttpMethod.Post, "/api/dashboard", null, admin, correlationId: cid);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("security.method_not_allowed", row["action"]);
    }

    [Theory]
    [InlineData("/api/invoices", "Invoice")]
    [InlineData("/api/stock-movements", "Stock")]
    public async Task Store_not_selected_is_logged_under_endpoint_group(string path, string group)
    {
        var token = await TokenAsync("admin", null);
        var cid = NewCorrelationId();
        var response = await Send(HttpMethod.Get, path, null, token, correlationId: cid);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("STORE_NOT_SELECTED", row["error_code"]);
        Assert.Equal(group, row["action_group"]);
        Assert.NotEqual("Yêu cầu thất bại", row["action_text"]);
    }

    [Fact]
    public async Task Staff_reading_audit_logs_stays_security()
    {
        var cid = NewCorrelationId();
        var response = await Send(HttpMethod.Get, "/api/audit-logs", null, await TokenForStoreAsync("nv1", "TH01"), correlationId: cid);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Security", row["action_group"]);
    }

    [Fact]
    public async Task Read_endpoints_added_in_t703_name_their_failure_rows()
    {
        var root = await TokenAsync("root", null);
        var b = await StoreIdAsync("TH02");
        var admin = await TokenForStoreAsync("admin", "TH01");
        await AssertFailureRow(HttpMethod.Get, "/api/products/999999/image", HttpStatusCode.NotFound, admin);

        Assert.Equal(HttpStatusCode.OK, (await Post($"/api/admin/stores/{b}/deactivate", null, root)).StatusCode);
        try
        {
            var staff = await TokenForStoreAsync("nvb1", "TH02");
            foreach (var (path, action) in new[]
            {
                ("/api/me", "auth.me"),
                ("/api/admin/stores", "store.list"),
                ($"/api/admin/stores/{b}/admins", "store.admin_list"),
                ("/api/products/999999/image", "product.image.view"),
            })
            {
                var cid = NewCorrelationId();
                Assert.Equal(HttpStatusCode.Forbidden, (await Send(HttpMethod.Get, path, null, staff, correlationId: cid)).StatusCode);
                var row = Assert.Single(await AuditRowsAsync(cid));
                Assert.Equal(action, row["action"]);
                Assert.Equal("STORE_INACTIVE", row["error_code"]);
                Assert.NotEqual("Yêu cầu thất bại", row["action_text"]);
                Assert.NotEqual("System", row["action_group"]);
            }
        }
        finally
        {
            await Post($"/api/admin/stores/{b}/activate", null, root);
        }
    }
}
