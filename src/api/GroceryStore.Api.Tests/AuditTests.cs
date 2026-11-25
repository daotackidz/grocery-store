using System.Net;
using System.Text.Json;
using GroceryStore.Api.Infrastructure.Audit;
using GroceryStore.Api.Tests.Support;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class AuditTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private async Task<Dictionary<string, object?>> SingleRowAsync(string correlationId)
    {
        var rows = await AuditRowsAsync(correlationId);
        return Assert.Single(rows);
    }

    [Fact]
    public async Task Forced_500_writes_an_Error_row_in_System_group_without_leaking()
    {
        var cid = NewCorrelationId();
        var response = await Get("/api/_test/boom", await TokenForStoreAsync("admin", "TH01"), cid);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var row = await SingleRowAsync(cid);
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("Error", row["level"]);
        Assert.Equal("System", row["action_group"]);
        Assert.Equal("INTERNAL", row["error_code"]);
        Assert.Equal((short)500, row["http_status"]);
        Assert.Equal("InvalidOperationException", row["message"]);
        Assert.DoesNotContain("secret detail", string.Join('|', row.Values));
    }

    [Fact]
    public async Task Rolled_back_transaction_still_leaves_the_failure_row()
    {
        var cid = NewCorrelationId();
        var response = await Post("/api/_test/sale-rollback", null, await TokenForStoreAsync("nv1", "TH01"), correlationId: cid);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(0, await Scalar<int>("select count(*) from categories where name = 'tmp-rollback'"));
        var row = await SingleRowAsync(cid);
        Assert.Equal("test.sale", row["action"]);
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("Error", row["level"]);
        Assert.Equal("System", row["action_group"]);
    }

    [Fact]
    public async Task Audit_write_failure_does_not_break_the_request()
    {
        var token = await TokenForStoreAsync("admin", "TH01");
        await Exec("alter table audit_logs rename to audit_logs_off");
        try
        {
            var response = await Post("/api/_test/audited", new { name = "x" }, token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await FlushAuditAsync(); // ghi lỗi, chỉ log ứng dụng
        }
        finally
        {
            await Exec("alter table audit_logs_off rename to audit_logs");
        }
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.OK, (await Post("/api/_test/audited", new { name = "x" }, token, correlationId: cid)).StatusCode);
        await SingleRowAsync(cid);
    }

    [Fact]
    public async Task Rows_never_contain_passwords_or_tokens()
    {
        var cid = NewCorrelationId();
        await Post("/api/_test/audited", new { name = "Tên hợp lệ" }, await TokenForStoreAsync("admin", "TH01"), correlationId: cid);
        var changes = (string)(await SingleRowAsync(cid))["changes"]!;
        var json = JsonDocument.Parse(changes).RootElement;
        Assert.Equal("Tên hợp lệ", json.GetProperty("name").GetString());
        Assert.False(json.TryGetProperty("password", out _));
        Assert.False(json.TryGetProperty("refreshToken", out _));
        Assert.False(json.TryGetProperty("resetLink", out _));

        var loginCid = NewCorrelationId();
        await Post("/api/auth/login", new { username = "nv1", password = "Sai.Mat.Khau.123" }, correlationId: loginCid);
        Assert.DoesNotContain("Sai.Mat.Khau.123", string.Join('|', (await SingleRowAsync(loginCid)).Values));
    }

    [Fact]
    public async Task Correlation_id_matches_the_response_header_for_success_and_failure()
    {
        var token = await TokenForStoreAsync("admin", "TH01");
        var ok = NewCorrelationId();
        var okResponse = await Post("/api/_test/audited", new { name = "x" }, token, correlationId: ok);
        Assert.Equal(ok, okResponse.Headers.GetValues("X-Correlation-Id").Single());
        Assert.Equal(ok, (await SingleRowAsync(ok))["correlation_id"]);

        var generated = (await Post("/api/_test/audited", new { name = "" }, token)).Headers.GetValues("X-Correlation-Id").Single();
        Assert.Equal(generated, (await SingleRowAsync(generated))["correlation_id"]);
    }

    [Fact]
    public async Task Successful_write_creates_exactly_one_Success_row_and_reads_create_none()
    {
        var a = await StoreIdAsync("TH01");
        var cid = NewCorrelationId();
        var response = await Post("/api/_test/categories", new { name = "Mới từ audit" }, await TokenAsync("admin", a), "App", cid);
        var id = (await Json(response)).GetProperty("id").GetInt64();

        var row = await SingleRowAsync(cid);
        Assert.Equal("test.category_create", row["action"]);
        Assert.Equal("Success", row["result"]);
        Assert.Equal("Info", row["level"]);
        Assert.Equal("Catalog", row["action_group"]);
        Assert.Equal("Tạo danh mục thử", row["action_text"]);
        Assert.Equal("Category", row["entity_type"]);
        Assert.Equal(id.ToString(), row["entity_id"]);
        Assert.Equal(a, row["store_id"]);
        Assert.Equal("admin", row["username"]);
        Assert.Equal("Admin", row["user_role"]);
        Assert.Equal("App", row["source"]);
        Assert.Equal("POST", row["http_method"]);
        Assert.Equal("/api/_test/categories", row["path"]);
        Assert.Equal((short)200, row["http_status"]);

        var readCid = NewCorrelationId();
        await Get("/api/_test/categories", await TokenAsync("admin", a), readCid);
        Assert.Empty(await AuditRowsAsync(readCid));
    }

    [Fact]
    public async Task Validation_failure_is_a_Warning_row_named_after_the_endpoint()
    {
        var cid = NewCorrelationId();
        var response = await Post("/api/_test/categories", new { name = "" }, await TokenForStoreAsync("admin", "TH01"), correlationId: cid);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var row = await SingleRowAsync(cid);
        Assert.Equal("Failure", row["result"]);
        Assert.Equal("Warning", row["level"]);
        Assert.Equal("test.category_create", row["action"]);
        Assert.Equal("Catalog", row["action_group"]);
        Assert.Equal("VALIDATION_FAILED", row["error_code"]);
    }

    [Fact]
    public async Task Unauthenticated_and_forbidden_calls_are_Security_rows()
    {
        var anon = NewCorrelationId();
        await Get("/api/_test/store", null, anon);
        var anonRow = await SingleRowAsync(anon);
        Assert.Equal("Security", anonRow["action_group"]);
        Assert.Equal("UNAUTHENTICATED", anonRow["error_code"]);
        Assert.Null(anonRow["user_id"]);
        Assert.Null(anonRow["store_id"]);

        var forbidden = NewCorrelationId();
        await Get("/api/_test/admin-only", await TokenForStoreAsync("nv1", "TH01"), forbidden);
        var row = await SingleRowAsync(forbidden);
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("Warning", row["level"]);
        Assert.Equal("FORBIDDEN", row["error_code"]);
        Assert.Equal("nv1", row["username"]);
        Assert.Equal(await StoreIdAsync("TH01"), row["store_id"]);
    }

    [Fact]
    public async Task Cross_store_lookup_returns_404_to_client_but_is_logged_as_CROSS_STORE_ACCESS_on_the_actors_store()
    {
        var a = await StoreIdAsync("TH01");
        var idB = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH02'");
        var cid = NewCorrelationId();
        var response = await Get($"/api/_test/categories/{idB}", await TokenAsync("admin", a), cid);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", (await Problem(response)).Code);
        var row = await SingleRowAsync(cid);
        Assert.Equal("CROSS_STORE_ACCESS", row["error_code"]);
        Assert.Equal("Security", row["action_group"]);
        Assert.Equal("Warning", row["level"]);
        Assert.Equal(a, row["store_id"]); // cửa hàng của người thực hiện, không phải cửa hàng bị truy cập

        var missing = NewCorrelationId();
        await Get("/api/_test/categories/999999", await TokenAsync("admin", a), missing);
        Assert.Equal("NOT_FOUND", (await SingleRowAsync(missing))["error_code"]);
    }

    [Fact]
    public async Task Wrong_login_is_logged_with_typed_username_and_store_rules()
    {
        var unknown = NewCorrelationId();
        await Post("/api/auth/login", new { username = "khong.ton.tai", password = "Pass@1234" }, correlationId: unknown);
        var u = await SingleRowAsync(unknown);
        Assert.Equal("auth.login", u["action"]);
        Assert.Equal("Failure", u["result"]);
        Assert.Equal("Warning", u["level"]);
        Assert.Equal("khong.ton.tai", u["username"]);
        Assert.Null(u["store_id"]);

        var staff = NewCorrelationId();
        await Post("/api/auth/login", new { username = "nv1", password = "Sai@12345" }, correlationId: staff);
        Assert.Null((await SingleRowAsync(staff))["store_id"]); // BR-52: kể cả Staff có thật

        var admin = NewCorrelationId();
        await Post("/api/auth/login", new { username = "admin", password = "Sai@12345" }, correlationId: admin);
        Assert.Null((await SingleRowAsync(admin))["store_id"]);
    }

    [Fact]
    public async Task Price_change_records_old_and_new_values_without_sensitive_keys()
    {
        var a = await StoreIdAsync("TH01");
        var productId = await Scalar<long>("select id from products where code = 'SP000001' and store_id = @s", ("s", a));
        var cid = NewCorrelationId();
        var response = await Send(HttpMethod.Put, $"/api/_test/products/{productId}/price", new { name = "x", qty = 6000 }, await TokenAsync("admin", a), correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var row = await SingleRowAsync(cid);
        var changes = JsonDocument.Parse((string)row["changes"]!).RootElement;
        Assert.Equal(5000m, changes.GetProperty("sale_price").GetProperty("old").GetDecimal());
        Assert.Equal(6000m, changes.GetProperty("sale_price").GetProperty("new").GetDecimal());
        Assert.False(changes.TryGetProperty("password", out _));
        Assert.Equal("Product", row["entity_type"]);
    }

    [Fact]
    public async Task Changes_are_cut_to_4KB_and_stay_valid_json()
    {
        var cid = NewCorrelationId();
        await Post("/api/_test/audited-big", null, await TokenForStoreAsync("admin", "TH01"), correlationId: cid);
        var changes = (string)(await SingleRowAsync(cid))["changes"]!;
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(changes) <= 4096 + 64);
        var json = JsonDocument.Parse(changes).RootElement;
        Assert.True(json.GetProperty("_truncated").GetBoolean());
        Assert.Equal("x", json.GetProperty("small").GetString());
    }

    [Fact]
    public async Task Partitions_for_the_next_two_months_are_created()
    {
        await App.Services.GetRequiredService<AuditPartitionService>().EnsurePartitionsAsync();
        var first = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var expected = new[] { 0, 1, 2 }.Select(i => $"audit_logs_{first.AddMonths(i):yyyy_MM}").ToList();
        var children = (await RowsAsync("select c.relname from pg_inherits i join pg_class c on c.oid = i.inhrelid where i.inhparent = 'audit_logs'::regclass"))
            .Select(r => (string)r["relname"]!).ToList();
        foreach (var name in expected) Assert.Contains(name, children);
        Assert.Contains("audit_logs_default", children);
    }

    [Fact]
    public async Task Partition_creation_moves_rows_already_in_default_for_that_month()
    {
        var service = App.Services.GetRequiredService<AuditPartitionService>();
        await service.EnsurePartitionsAsync();
        var current = $"audit_logs_{DateTime.UtcNow:yyyy_MM}";
        await Exec($"drop table {current}");
        var cid = NewCorrelationId();
        await Exec("insert into audit_logs (source, action, action_group, action_text, result, level, correlation_id) values ('Web','test.default','System','Thử','Success','Info', @c)", ("c", cid));
        Assert.Equal(cid, await Scalar<string>("select correlation_id from audit_logs_default where correlation_id = @c", ("c", cid)));

        await service.EnsurePartitionsAsync();

        Assert.Equal(cid, await Scalar<string>($"select correlation_id from {current} where correlation_id = @c", ("c", cid)));
        Assert.Equal(0, await Scalar<int>("select count(*)::int from audit_logs_default where correlation_id = @c", ("c", cid)));
    }
}
