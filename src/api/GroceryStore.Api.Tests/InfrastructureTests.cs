using System.Net;
using System.Net.Http.Json;
using GroceryStore.Api.Data;
using GroceryStore.Api.Domain;
using GroceryStore.Api.Infrastructure;
using GroceryStore.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace GroceryStore.Api.Tests;

[Collection("pg")]
public class InfrastructureTests(PostgresFixture pg) : ApiTestBase(pg)
{
    // ---------- Định dạng lỗi chung (docs/04 mục 3-5) ----------

    [Fact]
    public async Task Unknown_route_returns_problem_json_404()
    {
        var cid = NewCorrelationId();
        var response = await Get("/api/khong-ton-tai", correlationId: cid);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var p = await Problem(response);
        Assert.Equal("NOT_FOUND", p.Code);
        Assert.Equal(404, p.Status);
        Assert.Equal("Không tìm thấy dữ liệu.", p.Detail);
        Assert.Equal("/api/khong-ton-tai", p.Instance);
        Assert.Equal(cid, p.CorrelationId);
        Assert.False(string.IsNullOrEmpty(p.TraceId));
    }

    [Fact]
    public async Task Wrong_method_returns_405_with_allow_header()
    {
        var response = await Send(HttpMethod.Post, "/health", new { }, client: "");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal("METHOD_NOT_ALLOWED", (await Problem(response)).Code);
        Assert.Contains("GET", response.Content.Headers.Allow);
    }

    [Fact]
    public async Task Missing_or_invalid_x_client_returns_400_but_health_is_exempt()
    {
        var missing = await Send(HttpMethod.Get, "/api/_test/ping", client: "");
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal("INVALID_CLIENT", (await Problem(missing)).Code);

        var wrong = await Send(HttpMethod.Get, "/api/_test/ping", client: "Desktop");
        Assert.Equal("INVALID_CLIENT", (await Problem(wrong)).Code);

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Get, "/health", client: "")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/ping")).StatusCode);
    }

    [Fact]
    public async Task Missing_token_returns_401_unauthenticated()
    {
        var response = await Get("/api/_test/store");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHENTICATED", (await Problem(response)).Code);
        Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get("/api/_test/store", "token.sai.hoan.toan")).StatusCode);
    }

    [Fact]
    public async Task Wrong_role_returns_403_forbidden()
    {
        var response = await Get("/api/_test/admin-only", await TokenForStoreAsync("nv1", "TH01"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("FORBIDDEN", (await Problem(response)).Code);
        Assert.Equal(HttpStatusCode.OK, (await Get("/api/_test/admin-only", await TokenForStoreAsync("admin", "TH01"))).StatusCode);
    }

    [Fact]
    public async Task Malformed_json_returns_400_bad_request()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/_test/validated") { Content = new StringContent("{ không phải json", System.Text.Encoding.UTF8, "application/json") };
        request.Headers.Add("X-Client", "Web");
        request.Headers.Authorization = new("Bearer", await TokenForStoreAsync("admin", "TH01"));
        var response = await Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("BAD_REQUEST", (await Problem(response)).Code);
    }

    [Fact]
    public async Task Validation_failure_returns_422_with_camel_case_errors()
    {
        var response = await Post("/api/_test/validated", new { name = "", qty = 0 }, await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var p = await Problem(response);
        Assert.Equal("VALIDATION_FAILED", p.Code);
        Assert.Equal("Tên không được để trống.", p.Errors!["name"][0]);
        Assert.Equal("Số lượng phải lớn hơn 0.", p.Errors["qty"][0]);
    }

    [Fact]
    public async Task Unhandled_exception_returns_500_without_leaking_details()
    {
        var response = await Get("/api/_test/boom", await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"code\":\"INTERNAL\"", raw);
        Assert.Contains("Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.", raw);
        Assert.DoesNotContain("secret detail", raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
        Assert.DoesNotContain("   at ", raw);
    }

    [Fact]
    public async Task Correlation_id_is_echoed_generated_or_replaced()
    {
        var sent = NewCorrelationId();
        Assert.Equal(sent, (await Get("/api/_test/ping", correlationId: sent)).Headers.GetValues("X-Correlation-Id").Single());
        Assert.True(Guid.TryParse((await Get("/api/_test/ping")).Headers.GetValues("X-Correlation-Id").Single(), out _));
        var replaced = (await Get("/api/_test/ping", correlationId: "có dấu và khoảng trắng!")).Headers.GetValues("X-Correlation-Id").Single();
        Assert.NotEqual("có dấu và khoảng trắng!", replaced);
        Assert.Equal(sent, (await Problem(await Get("/api/khong-co", correlationId: sent))).CorrelationId);
    }

    // ---------- ICurrentStore và tenant ----------

    [Fact]
    public async Task Current_store_comes_only_from_the_token_claim()
    {
        var a = await StoreIdAsync("TH01");
        var b = await StoreIdAsync("TH02");
        var token = await TokenAsync("admin", a);
        var response = await Send(HttpMethod.Get, $"/api/_test/store?store_id={b}&storeId={b}", null, token);
        Assert.Equal(a, (await Json(response)).GetProperty("storeId").GetInt64());
    }

    [Fact]
    public async Task Token_without_store_gets_403_store_not_selected_on_business_endpoints()
    {
        var response = await Get("/api/_test/require-store", await TokenAsync("root", null));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("STORE_NOT_SELECTED", (await Problem(response)).Code);
    }

    [Fact]
    public async Task Lists_do_not_mix_rows_of_other_stores()
    {
        var tokenA = await TokenForStoreAsync("admin", "TH01");
        var tokenB = await TokenForStoreAsync("admin", "TH02");
        var a = (await Json(await Get("/api/_test/categories", tokenA))).EnumerateArray().ToList();
        var b = (await Json(await Get("/api/_test/categories", tokenB))).EnumerateArray().ToList();
        Assert.Equal(3, a.Count);
        Assert.Single(b);
        var storeA = await StoreIdAsync("TH01");
        Assert.All(a, c => Assert.Equal(storeA, c.GetProperty("storeId").GetInt64()));
    }

    [Fact]
    public async Task Getting_a_row_of_another_store_returns_404()
    {
        var idB = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH02'");
        var response = await Get($"/api/_test/categories/{idB}", await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", (await Problem(response)).Code);
        Assert.Equal(HttpStatusCode.OK, (await Get($"/api/_test/categories/{idB}", await TokenForStoreAsync("admin", "TH02"))).StatusCode);
    }

    [Fact]
    public async Task Created_rows_get_store_id_from_token_never_from_body()
    {
        var a = await StoreIdAsync("TH01");
        var response = await Post("/api/_test/categories", new { name = "Danh mục mới", storeId = await StoreIdAsync("TH02") }, await TokenAsync("admin", a));
        Assert.Equal(a, (await Json(response)).GetProperty("storeId").GetInt64());
    }

    [Fact]
    public async Task Referencing_a_category_of_another_store_is_rejected_without_creating_a_row()
    {
        var idB = await Scalar<long>("select c.id from categories c join stores s on s.id = c.store_id where s.store_code = 'TH02'");
        var response = await Post($"/api/_test/product-ref/{idB}", null, await TokenForStoreAsync("admin", "TH01"));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await Scalar<int>("select count(*) from products where code = 'SP999999'"));
    }

    [Fact]
    public async Task Soft_deleted_rows_are_hidden_but_tenant_filter_stays_when_ignoring_soft_delete()
    {
        var b = await CreateStoreAsync("TH77");
        await Exec("insert into categories (store_id, name, is_deleted, deleted_at) values (@s, 'Đã xóa', true, now()), (@s, 'Còn', false, null)", ("s", b.Id));
        await CreateUserAsync("adm77", UserRole.Admin, null, DevSeeder.Password, UserStatus.Active, b.Id);
        var token = await TokenAsync("adm77", b.Id);
        Assert.Single((await Json(await Get("/api/_test/categories", token))).EnumerateArray());
        await using var scoped = ContextFor(b.Id);
        Assert.Equal(2, await scoped.Categories.IgnoreQueryFilters(["soft_delete"]).CountAsync());
        Assert.Equal(1, await scoped.Categories.CountAsync());
        // Chỉ bỏ filter tenant thì vẫn còn soft_delete: 3 (A) + 1 (B) + 1 (cửa hàng mới) chưa xóa.
        Assert.Equal(5, await scoped.Categories.IgnoreQueryFilters(["tenant"]).CountAsync());
    }

    // ---------- Chặn sai StoreId trong SaveChanges ----------

    private sealed class FixedStore(long? id) : ICurrentStore { public long? StoreId => id; }

    private AppDbContext ContextFor(long? storeId)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention().Options;
        return new AppDbContext(options, new FixedStore(storeId));
    }

    [Fact]
    public async Task SaveChanges_assigns_store_from_token_and_rejects_foreign_store_ids()
    {
        var a = await StoreIdAsync("TH01");
        var b = await StoreIdAsync("TH02");

        await using (var db = ContextFor(a))
        {
            var c = new Category { Name = "Tự gán" };
            db.Categories.Add(c);
            await db.SaveChangesAsync();
            Assert.Equal(a, c.StoreId);
        }
        await using (var db = ContextFor(a))
        {
            db.Categories.Add(new Category { StoreId = b, Name = "Sai cửa hàng" });
            var ex = await Assert.ThrowsAsync<ApiException>(() => db.SaveChangesAsync());
            Assert.Equal("CROSS_STORE_ACCESS", ex.Code);
        }
        await using (var db = ContextFor(a))
        {
            var c = await db.Categories.FirstAsync();
            c.StoreId = b; // StoreId nằm trong khóa tổng hợp nên chính EF đã chặn sửa
            await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        }
        await using (var db = ContextFor(a))
        {
            db.Categories.Remove(new Category { Id = 1, StoreId = b });
            var ex = await Assert.ThrowsAsync<ApiException>(() => db.SaveChangesAsync());
            Assert.Equal("CROSS_STORE_ACCESS", ex.Code);
        }
        await using (var db = ContextFor(null))
        {
            db.Categories.Add(new Category { Name = "Không có cửa hàng" });
            var ex = await Assert.ThrowsAsync<ApiException>(() => db.SaveChangesAsync());
            Assert.Equal("STORE_NOT_SELECTED", ex.Code);
        }
        await using (var db = ContextFor(a))
        {
            var c = await db.Categories.FirstAsync();
            c.Name = "Đổi tên hợp lệ";
            await db.SaveChangesAsync();
            Assert.True(c.UpdatedAt >= c.CreatedAt);
        }
    }

    // ---------- Test reflection (docs/02 mục 6) ----------

    [Fact]
    public void Every_IStoreOwned_entity_has_tenant_filter_and_soft_delete_entities_have_soft_delete_filter()
    {
        using var db = ContextFor(1);
        var owned = typeof(IStoreOwned).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IStoreOwned).IsAssignableFrom(t)).ToList();
        Assert.Equal(7, owned.Count);
        foreach (var type in owned)
        {
            var entity = db.Model.FindEntityType(type);
            Assert.NotNull(entity);
            Assert.Contains("tenant", entity!.GetDeclaredQueryFilters().Select(f => f.Key));
        }
        var soft = typeof(ISoftDelete).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ISoftDelete).IsAssignableFrom(t));
        foreach (var type in soft)
            Assert.Contains("soft_delete", db.Model.FindEntityType(type)!.GetDeclaredQueryFilters().Select(f => f.Key));
    }

    [Fact]
    public void Every_business_foreign_key_is_composite_with_store_id()
    {
        using var db = ContextFor(1);
        var checkedCount = 0;
        foreach (var fk in db.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
        {
            var dependentOwned = typeof(IStoreOwned).IsAssignableFrom(fk.DeclaringEntityType.ClrType);
            var principalOwned = typeof(IStoreOwned).IsAssignableFrom(fk.PrincipalEntityType.ClrType);
            if (!dependentOwned || !principalOwned) continue;
            checkedCount++;
            Assert.Equal(2, fk.Properties.Count);
            Assert.Contains(fk.Properties, p => p.Name == nameof(IStoreOwned.StoreId));
            Assert.Contains(fk.PrincipalKey.Properties, p => p.Name == nameof(IStoreOwned.StoreId));
        }
        Assert.Equal(5, checkedCount); // products->categories/units, stock_movements->products, invoice_items->invoices/products
    }

    [Fact]
    public void Source_code_never_calls_IgnoreQueryFilters_without_filter_names()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "GroceryStore.Api", "Features"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var offenders = Directory.EnumerateFiles(Path.Combine(dir!.FullName, "GroceryStore.Api"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Where(f => File.ReadAllText(f).Contains("IgnoreQueryFilters()"));
        Assert.Empty(offenders);
    }

}
