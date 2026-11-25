using System.Net;
using GroceryStore.Api.Tests.Support;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class ProductApprovalTests(PostgresFixture pg) : ApiTestBase(pg)
{
    private Task<string> AdminA() => TokenForStoreAsync("admin", "TH01");
    private Task<string> Nv2() => TokenForStoreAsync("nv2", "TH01");

    private async Task<HttpResponseMessage> Create(string token, string name = "Hàng chờ duyệt", string? barcode = null, string? cid = null) =>
        await Post("/api/products", new
        {
            name,
            categoryId = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Đồ uống'"),
            unitId = await Scalar<long>("select u.id from units u join stores s on s.id = u.store_id where s.store_code = 'TH01' and u.name = 'chai'"),
            salePrice = 10000, costPrice = 6000, barcode,
        }, token, correlationId: cid);

    private async Task<long> NewPending(string name = "Hàng chờ duyệt", string? barcode = null) =>
        (await Json(await Create(await Nv2(), name, barcode))).GetProperty("product").GetProperty("id").GetInt64();

    private Task<string> StatusOf(long id) => Scalar<string>("select approval_status from products where id = @i", ("i", id));

    [Fact]
    public async Task Staff_creates_pending_and_admin_creates_approved()
    {
        var staff = await Json(await Create(await Nv2(), "Do nhân viên"));
        Assert.Equal("Pending", staff.GetProperty("product").GetProperty("approvalStatus").GetString());
        var admin = await Json(await Create(await AdminA(), "Do quản trị"));
        Assert.Equal("Approved", admin.GetProperty("product").GetProperty("approvalStatus").GetString());
        Assert.Equal("Approved", await StatusOf(admin.GetProperty("product").GetProperty("id").GetInt64()));

        var quick = await Post("/api/products", new
        {
            name = "Tạo nhanh", categoryId = 1, unitId = 1, salePrice = 5000, clientRequestId = Guid.NewGuid(),
        }, await Nv2());
        Assert.Equal("Pending", (await Json(quick)).GetProperty("product").GetProperty("approvalStatus").GetString());
    }

    [Fact]
    public async Task Approve_with_edits_applies_new_values_and_audits_creator_reviewer_and_price()
    {
        var id = await NewPending();
        var cid = NewCorrelationId();
        var categoryB = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH01' and c.name = 'Gia vị'");
        var response = await Post($"/api/products/{id}/approve", new { name = "  Tên mới ", salePrice = 12000, costPrice = 7000, categoryId = categoryB }, await AdminA(), correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal("Approved", body.GetProperty("approvalStatus").GetString());
        Assert.Equal("Tên mới", body.GetProperty("name").GetString());
        Assert.Equal(12000, body.GetProperty("salePrice").GetDecimal());
        Assert.Equal(7000, body.GetProperty("costPrice").GetDecimal());
        Assert.Equal(categoryB, body.GetProperty("categoryId").GetInt64());

        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.approve", row["action"]);
        Assert.Equal("Success", row["result"]?.ToString());
        var changes = row["changes"]!.ToString()!;
        Assert.Contains("created_by", changes);
        Assert.Contains("reviewed_by", changes);
        Assert.Contains("12000", changes);
        Assert.NotNull(await Scalar<DateTime?>("select reviewed_at from products where id = @i", ("i", id)));
    }

    [Fact]
    public async Task Approve_without_body_fields_keeps_values()
    {
        var id = await NewPending();
        var response = await Post($"/api/products/{id}/approve", new { }, await AdminA());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(10000, (await Json(response)).GetProperty("salePrice").GetDecimal());
        Assert.Equal("Approved", await StatusOf(id));
    }

    [Fact]
    public async Task Reject_requires_reason_then_frees_barcode_and_cannot_be_reapproved()
    {
        var id = await NewPending("Hàng sẽ bị từ chối", "8938888000101");
        var a = await AdminA();
        foreach (var bad in new object[] { new { }, new { reason = "   " }, new { reason = new string('x', 301) } })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/products/{id}/reject", bad, a)).StatusCode);
        Assert.Equal("Pending", await StatusOf(id));

        var cid = NewCorrelationId();
        var ok = await Post($"/api/products/{id}/reject", new { reason = " Sai giá " }, a, correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("Sai giá", await Scalar<string>("select reject_reason from products where id = @i", ("i", id)));
        Assert.Equal("Rejected", await StatusOf(id));
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("product.reject", row["action"]);
        Assert.Contains("Sai giá", row["changes"]!.ToString());

        // UC29-7: barcode tạo lại được; UC29-8: không duyệt/từ chối lại.
        Assert.Equal(HttpStatusCode.Created, (await Create(a, "Tạo lại cùng mã", "8938888000101")).StatusCode);
        var again = await Post($"/api/products/{id}/approve", new { }, a);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal("Sản phẩm không ở trạng thái chờ duyệt", (await Problem(again)).Detail);
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"/api/products/{id}/reject", new { reason = "x" }, a)).StatusCode);
    }

    [Fact]
    public async Task Approve_validates_edits_and_category_of_the_store()
    {
        var id = await NewPending();
        var a = await AdminA();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/products/{id}/approve", new { salePrice = -1 }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/products/{id}/approve", new { name = "  " }, a)).StatusCode);
        var otherStoreCategory = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH02' limit 1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post($"/api/products/{id}/approve", new { categoryId = otherStoreCategory }, a)).StatusCode);
        Assert.Equal("Pending", await StatusOf(id));
    }

    [Fact]
    public async Task Batch_approves_three_with_three_audit_rows_and_reports_failures_separately()
    {
        var ids = new[] { await NewPending("Một"), await NewPending("Hai"), await NewPending("Ba") };
        var rejected = await NewPending("Đã từ chối");
        var a = await AdminA();
        await Post($"/api/products/{rejected}/reject", new { reason = "Sai" }, a);
        var before = await Scalar<long>("select count(*) from audit_logs where action = 'product.approve'");

        var cid = NewCorrelationId();
        var response = await Post("/api/products/approve-batch", new { ids = ids.Append(rejected).Append(999999).ToArray() }, a, correlationId: cid);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await Json(response);
        Assert.Equal(ids.OrderBy(i => i), body.GetProperty("approved").EnumerateArray().Select(e => e.GetInt64()));
        var failed = body.GetProperty("failed").EnumerateArray().ToList();
        Assert.Equal(2, failed.Count);
        Assert.Equal("Sản phẩm không ở trạng thái chờ duyệt", failed.Single(f => f.GetProperty("id").GetInt64() == rejected).GetProperty("message").GetString());
        foreach (var id in ids) Assert.Equal("Approved", await StatusOf(id));

        await FlushAuditAsync();
        Assert.Equal(before + 3, await Scalar<long>("select count(*) from audit_logs where action = 'product.approve'"));
        Assert.Equal(3, await Scalar<long>("select count(*) from audit_logs where correlation_id = @c and result = 'Success'", ("c", cid)));
    }

    [Fact]
    public async Task Batch_rejects_empty_or_oversized_ids()
    {
        var a = await AdminA();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/products/approve-batch", new { ids = Array.Empty<long>() }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/products/approve-batch", new { }, a)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Post("/api/products/approve-batch", new { ids = Enumerable.Range(1, 101).Select(i => (long)i).ToArray() }, a)).StatusCode);
    }

    [Theory]
    [InlineData("nv1")]
    [InlineData("nv2")]
    public async Task Staff_is_forbidden_with_security_audit_and_nothing_changes(string staff)
    {
        var id = await NewPending();
        var token = await TokenForStoreAsync(staff, "TH01");
        foreach (var (path, body) in new (string, object)[]
        {
            ($"/api/products/{id}/approve", new { }), ($"/api/products/{id}/reject", new { reason = "x" }), ("/api/products/approve-batch", new { ids = new[] { id } }),
        })
        {
            var cid = NewCorrelationId();
            Assert.Equal(HttpStatusCode.Forbidden, (await Post(path, body, token, correlationId: cid)).StatusCode);
            var row = Assert.Single(await AuditRowsAsync(cid));
            Assert.Equal("Security", row["action_group"]?.ToString());
            Assert.Equal("FORBIDDEN", row["error_code"]);
        }
        Assert.Equal("Pending", await StatusOf(id));
    }

    [Fact]
    public async Task Two_parallel_approves_give_one_success_and_one_409()
    {
        var id = await NewPending();
        var a = await AdminA();
        var admin2 = await TokenForStoreAsync("admin2", "TH01");
        var responses = await Task.WhenAll(Post($"/api/products/{id}/approve", new { }, a), Post($"/api/products/{id}/approve", new { }, admin2));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        var loser = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
        Assert.Equal("Sản phẩm không ở trạng thái chờ duyệt", (await Problem(loser)).Detail);
        Assert.Equal(2, await Scalar<int>("select version from products where id = @i", ("i", id)));

        var rejectVsApprove = await NewPending("Đua");
        var race = await Task.WhenAll(Post($"/api/products/{rejectVsApprove}/approve", new { }, a), Post($"/api/products/{rejectVsApprove}/reject", new { reason = "x" }, admin2));
        Assert.Equal(1, race.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, race.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Other_store_admin_gets_404_with_cross_store_audit_and_unassigned_token_is_403()
    {
        var id = await NewPending();
        var adminB = await TokenForStoreAsync("admin", "TH02");
        foreach (var (path, body) in new (string, object)[] { ($"/api/products/{id}/approve", new { }), ($"/api/products/{id}/reject", new { reason = "x" }) })
        {
            var cid = NewCorrelationId();
            Assert.Equal(HttpStatusCode.NotFound, (await Post(path, body, adminB, correlationId: cid)).StatusCode);
            Assert.Equal("CROSS_STORE_ACCESS", Assert.Single(await AuditRowsAsync(cid))["error_code"]);
        }
        var batch = await Json(await Post("/api/products/approve-batch", new { ids = new[] { id } }, adminB));
        Assert.Empty(batch.GetProperty("approved").EnumerateArray());
        Assert.Single(batch.GetProperty("failed").EnumerateArray());
        Assert.Equal("Pending", await StatusOf(id));

        Assert.Equal(HttpStatusCode.Forbidden, (await Post($"/api/products/{id}/approve", new { }, await TokenForStoreAsync("admin2", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Failures_are_audited_as_failure_rows()
    {
        var id = await NewPending();
        var a = await AdminA();
        await Post($"/api/products/{id}/approve", new { }, a);
        var cid = NewCorrelationId();
        Assert.Equal(HttpStatusCode.Conflict, (await Post($"/api/products/{id}/approve", new { }, a, correlationId: cid)).StatusCode);
        var row = Assert.Single(await AuditRowsAsync(cid));
        Assert.Equal("Failure", row["result"]?.ToString());
        Assert.Equal("product.approve", row["action"]);
    }
}
